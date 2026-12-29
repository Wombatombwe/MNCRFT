"""Renders the pictures of the things in the bag with Blender, in four processes. Usage: icons.py RESOURCES_DIR (textures and models must be there)"""
import math
import subprocess
import sys
import tempfile
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector
from PIL import Image

SIZE, GRID = 160, 8
# The sheet: blocks by their number, then tools. Pictures.cs knows it as well.
COLUMNS, ROWS, TOOLS, PARTS = 12, 11, 96, 4
BLOCKS = [2, 3, 4, 5, 6, 9, 11, 12, 14, 16, 17, 19, 29, 30, 45, 46, 47, 48, 49, 50, 52, 53, 54, 55, 56, 57, 58, 66, 67, 68, 71, 73, 80, 81, 82, 83, 84, 85, 86, 87, 88, 89, 90, 91, 92, 93]
MODELS = {7: "CoalLump", 8: "IronLump", 10: "CrystalShard", 15: "Torch", 21: "Spikes", 22: "Keg", 23: "Turret", 24: "Bush", 26: "Mushroom", 27: "Berries", 28: "Stew", 31: "Pump",
          32: "Door", 36: "Hatch", 38: "Lever", 40: "Plate", 42: "CordCoil", 43: "Rail", 44: "Cart", 74: "Meat"}
KINDS = ["Pick", "Sword", "Bow", "Staff", "Bomb", "Hammer", "Crossbow", "Wand"]
MODELS.update({TOOLS + 3 * k + t: kind + tier for k, kind in enumerate(KINDS) for t, tier in enumerate(("Stone", "Iron", "Crystal"))})
MODELS.update({TOOLS + 24: "Lamp", TOOLS + 25: "Horn"})
# The halves of a natural tile are whole blocks.
CRAFTED, TOPS = {14, 16, 29, 83, 84, 85, 86, 91}, {6: 61, 85: 29}


def scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine, s.cycles.device, s.cycles.samples = "CYCLES", "CPU", 32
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
    one = tile in CRAFTED
    # The numbers from 64 on have a sheet of their own.
    atlas, tile = (atlas[1], tile - GRID * GRID) if tile >= GRID * GRID else (atlas[0], tile)
    row, column = divmod(tile, GRID)
    whole = atlas.shape[1] // GRID
    side = whole if one else whole // 2
    top = atlas.shape[0] - (row + 1) * whole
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


def render(root, number, sheet, shot):
    s = scene()
    if number in MODELS:
        objects, turn = painted(root / f"Models/{MODELS[number]}.fbx", root / "Textures/skins.png"), -32
        for o in objects:
            o.animation_data_clear()
        if TOOLS <= number < TOOLS + 24:
            # Tools lie across the picture, seen from the side.
            holder = bpy.data.objects.new("Holder", None)
            s.collection.objects.link(holder)
            for o in objects:
                if not o.parent:
                    o.parent = holder
            turn = 0
            holder.rotation_euler = (0, math.radians(40), 0) if (number - TOOLS) // 3 != 4 else (0, 0, 0)
    else:
        objects, turn = block(s, number, [np.asarray(Image.open(root / f"Textures/{sheet}{more}.png")) for more in ("", "_more")]), -45
    bpy.context.view_layer.update()
    aim(s, [o.matrix_world @ v.co for o in objects for v in o.data.vertices], math.radians(turn))
    s.render.filepath = str(shot)
    bpy.ops.render.render(write_still=True)


def main(root, part=None, out=None):
    # The sculpted blocks have a sheet of their own; the models are the same on both.
    jobs = [(n, name) for name in ("sculpt", "blocks") for n in BLOCKS] + [(n, "") for n in MODELS]
    if part is not None:
        for number, sheet in jobs[int(part)::PARTS]:
            render(root, number, sheet, Path(out) / f"{number}{sheet}.png")
        return
    out = tempfile.mkdtemp()
    parts = [subprocess.Popen([sys.executable, "-B", __file__, str(root), str(k), out], stdout=subprocess.DEVNULL) for k in range(PARTS)]
    if any([p.wait() for p in parts]):
        sys.exit("Some pictures could not be made.")
    for name, file in (("sculpt", "items"), ("blocks", "items_old")):
        sheet = Image.new("RGBA", (SIZE * COLUMNS, SIZE * ROWS))
        for number, kind in jobs:
            if kind in ("", name):
                sheet.paste(Image.open(f"{out}/{number}{kind}.png"), (number % COLUMNS * SIZE, number // COLUMNS * SIZE))
        sheet.save(root / f"Textures/{file}.png", optimize=True)


if __name__ == "__main__":
    main(Path(sys.argv[1]), *sys.argv[2:])
