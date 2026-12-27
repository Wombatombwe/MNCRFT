"""Builds the hand-held and world models with vertex colours and exports FBX for Unity.
Usage: models.py OUT_DIR [PREVIEW_PNG]"""
import math
import sys
from pathlib import Path

import bpy

UNIT = 1 / 16  # one voxel of a model


def linear(hex_colour):
    rgb = [int(hex_colour[k:k + 2], 16) / 255 for k in (0, 2, 4)]
    return [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb] + [1.0]


def model(name, boxes, bevel=0.12):
    """boxes: (x0, y0, z0, x1, y1, z1, colour) in voxels, Z up."""
    verts, faces, colours = [], [], []
    for x0, y0, z0, x1, y1, z1, colour in boxes:
        base = len(verts)
        verts += [(x * UNIT, y * UNIT, z * UNIT) for z in (z0, z1) for y in (y0, y1) for x in (x0, x1)]
        for f in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)):
            faces.append([base + i for i in f])
            colours.append(linear(colour))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    layer = mesh.color_attributes.new("Color", "BYTE_COLOR", "CORNER")
    for poly, colour in zip(mesh.polygons, colours):
        for i in poly.loop_indices:
            layer.data[i].color = colour
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    if bevel:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width, mod.segments, mod.limit_method = bevel * UNIT, 1, "ANGLE"
    material = bpy.data.materials.get("VertexColour") or vertex_material()
    mesh.materials.append(material)
    return obj


def vertex_material():
    material = bpy.data.materials.new("VertexColour")
    material.use_nodes = True
    nodes = material.node_tree.nodes
    shader = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Roughness"].default_value = 0.8
    colour = nodes.new("ShaderNodeVertexColor")
    colour.layer_name = "Color"
    material.node_tree.links.new(colour.outputs["Color"], shader.inputs["Base Color"])
    return material


def pickaxe(name, dark, mid, light):
    wood, wood_dark = "8a5f37", "6b4828"
    boxes = [(-0.5, -0.5, 0, 0.5, 0.5, 13, wood), (-0.7, -0.7, 0, 0.7, 0.7, 3, wood_dark)]
    boxes += [(-1.2, -1, 11, 1.2, 1, 13.5, dark)]
    for side in (-1, 1):
        for a, b, z0, z1, half, colour in ((1.2, 3.5, 11.6, 13.4, 0.8, mid), (3.5, 5.5, 11, 12.8, 0.65, mid), (5.5, 7, 10, 12, 0.45, light)):
            boxes.append((min(side * a, side * b), -half, z0, max(side * a, side * b), half, z1, colour))
    return model(name, boxes)


def lamp():
    metal, dark, glass = "7c6a45", "4b4030", "ffd27a"
    boxes = [(-2.5, -2.5, 0, 2.5, 2.5, 1.2, metal), (-1.7, -1.7, 1.2, 1.7, 1.7, 5.8, glass),
             (-2.5, -2.5, 5.8, 2.5, 2.5, 6.8, metal), (-1.4, -1.4, 6.8, 1.4, 1.4, 8, dark)]
    for x in (-1, 1):
        for y in (-1, 1):
            boxes.append((x * 2.1 - 0.3, y * 2.1 - 0.3, 1.2, x * 2.1 + 0.3, y * 2.1 + 0.3, 5.8, dark))
        boxes.append((x * 1.9 - 0.25, -0.25, 6.8, x * 1.9 + 0.25, 0.25, 10.2, dark))
    boxes.append((-2.15, -0.25, 10.2, 2.15, 0.25, 10.7, dark))
    return model("Lamp", boxes)


def torch():
    return model("Torch", [(-0.8, -0.8, 0, 0.8, 0.8, 8, "7a5230"), (-1, -1, 7.5, 1, 1, 9, "3a2a20"),
                           (-0.9, -0.9, 9, 0.9, 0.9, 10.6, "ff9a2e"), (-0.5, -0.5, 10.6, 0.5, 0.5, 11.8, "fff0a8")])


def swing(obj):
    """Pickaxe strike: wind up, hit, recover. the +X tip goes forward and down. 12 frames at 30 fps, loops while mining."""
    obj.rotation_mode = "XYZ"
    for frame, degrees in ((1, 0), (4, -28), (7, 62), (9, 48), (13, 0)):
        obj.rotation_euler = (0, math.radians(degrees), 0)
        obj.keyframe_insert("rotation_euler", frame=frame)
    obj.animation_data.action.name = "Swing"


def export(obj, path, animated):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=str(path), use_selection=True, apply_scale_options="FBX_SCALE_ALL", object_types={"MESH"},
        use_mesh_modifiers=True, colors_type="SRGB", bake_anim=animated, bake_anim_use_all_actions=False,
        bake_anim_use_nla_strips=False, axis_forward="-Z", axis_up="Y")


def preview(objects, path):
    scene = bpy.context.scene
    for i, obj in enumerate(objects):
        obj.animation_data_clear()
        obj.rotation_euler = (0, 0, math.radians(25))
        obj.location = ((i - (len(objects) - 1) / 2) * 0.95, 0, 0)
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    camera.data.type, camera.data.ortho_scale = "ORTHO", 5
    camera.location, camera.rotation_euler = (0, -6, 2.2), (math.radians(73), 0, 0)
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy, sun.rotation_euler = 3, (math.radians(45), math.radians(20), 0)
    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    next(n for n in world.node_tree.nodes if n.type == "BACKGROUND").inputs[0].default_value = (0.15, 0.17, 0.22, 1)
    for obj in (camera, sun):
        scene.collection.objects.link(obj)
    scene.world, scene.camera = world, camera
    scene.render.engine, scene.cycles.device, scene.cycles.samples = "CYCLES", "CPU", 24
    scene.render.resolution_x, scene.render.resolution_y = 1000, 360
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


def main(out, picture=None):
    out.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = 30
    bpy.context.scene.frame_start, bpy.context.scene.frame_end = 1, 13
    picks = [pickaxe("PickStone", "4d5058", "686d76", "8d929b"), pickaxe("PickIron", "7a7f88", "aab0b8", "e2e6ea"),
             pickaxe("PickCrystal", "2a7f96", "4fc4d8", "d4fbff")]
    for obj in picks:
        swing(obj)
    others = [lamp(), torch()]
    for obj in picks + others:
        export(obj, out / f"{obj.name}.fbx", obj in picks)
    if picture:
        preview(picks + others, picture)


if __name__ == "__main__":
    main(Path(sys.argv[1]), *map(Path, sys.argv[2:3]))
