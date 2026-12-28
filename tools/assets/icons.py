"""Renders the pictures of the quick bar with Blender. Usage: icons.py RESOURCES_DIR (textures and models must be there)"""
import math
import sys
import tempfile
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector
from PIL import Image

SIZE, GRID = 128, 8
BLOCKS = [2, 3, 5, 6, 9, 11, 14, 16, 29]
MODELS = {15: "Torch", 21: "Spikes", 22: "Keg", 23: "Turret", 24: "Bush", 26: "Mushroom", 31: "Pump",
          32: "Door", 36: "Hatch", 38: "Lever", 40: "Plate", 42: "CordCoil", 43: "Rail", 44: "Cart"}
# The halves of a natural tile are whole blocks.
CRAFTED, TOPS = {14, 16, 29}, {6: 61}


def scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine, s.cycles.device, s.cycles.samples = "CYCLES", "CPU", 48
    s.render.resolution_x = s.render.resolution_y = SIZE
    s.render.film_transparent = True
    s.view_settings.view_transform = "Standard"
    s.world = bpy.data.worlds.new("World")
    s.world.use_nodes = True
    s.world.node_tree.nodes["Background"].inputs[0].default_value = (0.75, 0.85, 1, 1)
    s.world.node_tree.nodes["Background"].inputs[1].default_value = 0.8
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy, sun.data.color, sun.data.angle = 4, (1, 0.93, 0.8), 0.1
    sun.rotation_euler = (math.radians(38), math.radians(8), math.radians(20))
    s.collection.objects.link(sun)
    eye = bpy.data.objects.new("Eye", bpy.data.cameras.new("Eye"))
    eye.data.type = "ORTHO"
    s.collection.objects.link(eye)
    s.camera = eye
    return s


def aim(s, points, turn):
    """Fits everything into the square."""
    way = Vector((math.sin(turn) * 0.8, -math.cos(turn) * 0.8, 0.62)).normalized()
    look = (-way).to_track_quat("-Z", "Y")
    right, up = look @ Vector((1, 0, 0)), look @ Vector((0, 1, 0))
    x, y = [p.dot(right) for p in points], [p.dot(up) for p in points]
    middle = right * (min(x) + max(x)) / 2 + up * (min(y) + max(y)) / 2
    s.camera.location = middle + way * 20
    s.camera.rotation_euler = look.to_euler()
    s.camera.data.ortho_scale = max(max(x) - min(x), max(y) - min(y)) * 1.04


def material(s, tile, atlas):
    row, column = divmod(tile, GRID)
    whole = atlas.shape[1] // GRID
    side = whole if tile in CRAFTED else whole // 2
    top = (GRID - 1 - row) * whole
    part = atlas[top:top + side, column * whole:column * whole + side, :3]
    picture = bpy.data.images.new(f"Tile {tile}", side, side)
    picture.pixels[:] = (np.dstack([part, np.full((side, side), 255)])[::-1] / 255).ravel()
    m = bpy.data.materials.new(f"Tile {tile}")
    m.use_nodes = True
    node = m.node_tree.nodes.new("ShaderNodeTexImage")
    node.image, node.interpolation = picture, "Linear"
    shader = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Roughness"].default_value = 0.8
    m.node_tree.links.new(node.outputs["Color"], shader.inputs["Base Color"])
    return m


def block(s, tile, atlas):
    bpy.ops.mesh.primitive_cube_add(size=1)
    cube = bpy.context.object
    for kind in (tile, TOPS.get(tile, tile)):
        cube.data.materials.append(material(s, kind, atlas))
    uv = cube.data.uv_layers.active.data
    for face in cube.data.polygons:
        n = face.normal
        face.material_index = int(abs(n.z) > 0.5)
        for i in face.loop_indices:
            p = cube.data.vertices[cube.data.loops[i].vertex_index].co + Vector((0.5, 0.5, 0.5))
            uv[i].uv = (p.x, p.y) if abs(n.z) > 0.5 else (p.y, p.z) if abs(n.x) > 0.5 else (p.x, p.z)
    bevel = cube.modifiers.new("Round", "BEVEL")
    bevel.width, bevel.segments = 0.03, 2
    return [cube]


def painted(path, skins):
    bpy.ops.import_scene.fbx(filepath=str(path))
    parts = [o for o in bpy.context.selected_objects if o.type == "MESH"]
    m = bpy.data.materials.new("Painted")
    m.use_nodes = True
    node = m.node_tree.nodes.new("ShaderNodeTexImage")
    node.image, node.interpolation = bpy.data.images.load(str(skins)), "Closest"
    node.image.alpha_mode = "CHANNEL_PACKED"
    shader = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    m.node_tree.links.new(node.outputs["Color"], shader.inputs["Base Color"])
    for part in parts:
        part.data.materials.clear()
        part.data.materials.append(m)
    return parts


def main(root):
    shot = Path(tempfile.mkdtemp()) / "icon.png"
    # The sculpted blocks have a sheet of their own; the models are the same on both.
    old, new = (Image.new("RGBA", (SIZE * GRID, SIZE * GRID)) for _ in range(2))
    atlases = [np.asarray(Image.open(root / f"Textures/{name}.png")) for name in ("blocks", "sculpt")]
    for number, atlas, sheets in [(n, a, [s]) for a, s in zip(atlases, (old, new)) for n in BLOCKS] + [(n, None, [old, new]) for n in MODELS]:
        s = scene()
        objects = painted(root / f"Models/{MODELS[number]}.fbx", root / "Textures/skins.png") if number in MODELS else block(s, number, atlas)
        bpy.context.view_layer.update()
        aim(s, [o.matrix_world @ v.co for o in objects for v in o.data.vertices], math.radians(-32 if number in MODELS else -45))
        s.render.filepath = str(shot)
        bpy.ops.render.render(write_still=True)
        row, column = divmod(number, GRID)
        for sheet in sheets:
            sheet.paste(Image.open(str(shot)), (column * SIZE, (GRID - 1 - row) * SIZE))
    old.save(root / "Textures/icons.png", optimize=True)
    new.save(root / "Textures/sculpt_icons.png", optimize=True)


if __name__ == "__main__":
    main(Path(sys.argv[1]))
