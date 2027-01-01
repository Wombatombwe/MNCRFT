"""The blocks of relief_blocks.py and relief_machines.py, after the standard 32x32 v2.2: checks, FBX and pictures for the pull request.

Usage: blender -b --python-exit-code 1 -P tools/BlenderScripts/relief_samples.py -- MODELS_DIR PREVIEWS_DIR
"""
import math
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import bpy
import numpy as np
from mathutils import Vector

from relief_blocks import C, crate, mossy_masonry, slate
from relief_ground import earth, planks, stone, tilled, turf
from relief_machines import core, steel, vent
from voxel_block import clear_scene, export

MOST = 1500


def check(made):
    """The self test of the standard, before anything is exported."""
    co = np.array([v.co for v in made.data.vertices])
    many = sum(len(p.vertices) - 2 for p in made.data.polygons)
    assert many <= MOST, f"{made.name}: {many} triangles, more than {MOST}"
    assert np.abs(co * C - np.round(co * C)).max() < 1e-4, "off the grid of 1/32 m"
    assert co.min() >= 0 and co.max() <= 1 and np.ptp(co, axis=0).min() == 1, "does not fill its metre"
    for p in made.data.polygons:
        assert not p.use_smooth and max(abs(n) for n in p.normal) > 0.9999, "not the flat side of a box"
        assert p.normal.z > -0.5 or p.center.z > 1e-4, "a side at the very bottom is left"
    wide, high = made.data.materials[0].node_tree.nodes["Image Texture"].image.size
    layer = made.data.uv_layers[0].data
    for p in made.data.polygons:
        uv = np.array([layer[k].uv for k in p.loop_indices]) * (wide, high)
        assert math.isclose(np.prod(np.ptp(uv, axis=0)), p.area * C * C, rel_tol=1e-3), "not 32 texels to a metre"
    return many


def draw_field(looks, folder):
    """A ploughed field with turf round it, as it lies in the game."""
    scene, made = bpy.context.scene, []
    around = [turf(look).build(tempfile.mkdtemp(), below=False) for look in range(3)]
    for o in around:
        o.hide_render = True
    for x in range(6):
        for y in range(5):
            field = 0 < x < 5 and 0 < y < 4 or (x, y) == (5, 2)
            o = bpy.data.objects.new("Copy", (looks if field else around)[(x + y) % 3].data)
            o.location = (x, y, 0)
            scene.collection.objects.link(o)
            made.append(o)
    way = Vector((1, -1, 0.95)).normalized()
    scene.camera.location, scene.camera.data.ortho_scale = Vector((3, 2.5, 0.5)) + way * 16, 8.2
    scene.camera.rotation_euler = way.to_track_quat("Z", "Y").to_euler()
    scene.render.filepath = str(Path(folder).resolve() / "preview_tilled_field.png")
    bpy.ops.render.render(write_still=True)
    for o in made:
        bpy.data.objects.remove(o)


def draw(looks, name, folder):
    """Three quarters from above: the block alone, and a wall of both looks beside it."""
    scene = bpy.context.scene
    wall = [(x, 0, z) for x in range(3) for z in range(3) if (x, z) != (2, 2)] + [(2, -1, 0)]
    for kind, cells, middle, wide in (("", [(0, 0, 0)], (0.5, 0.5, 0.48), 1.8), ("_wall", wall, (1.5, 0.2, 1.4), 4.5)):
        made = []
        for c in cells:
            o = bpy.data.objects.new("Copy", looks[(sum(c) if len(looks) < 4 else c[0] + 3 * c[1] + 2 * c[2]) % len(looks)].data)
            o.location = c
            scene.collection.objects.link(o)
            made.append(o)
        way = Vector((1, -1, 0.82)).normalized()
        scene.camera.location, scene.camera.data.ortho_scale = Vector(middle) + way * 12, wide
        scene.camera.rotation_euler = way.to_track_quat("Z", "Y").to_euler()
        scene.render.filepath = str(Path(folder).resolve() / f"preview_{name}{kind}.png")
        bpy.ops.render.render(write_still=True)
        for o in made:
            bpy.data.objects.remove(o)


def studio():
    scene = bpy.context.scene
    scene.render.engine, scene.cycles.samples, scene.cycles.use_denoising = "CYCLES", 48, False
    scene.view_settings.view_transform = "Standard"
    scene.render.resolution_x = scene.render.resolution_y = 720
    scene.world = bpy.data.worlds.new("World")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.14, 0.17, 0.2, 1)
    scene.world.node_tree.nodes["Background"].inputs[1].default_value = 2.2
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy, sun.data.angle, sun.rotation_euler = 3.2, 0.08, (math.radians(42), 0, math.radians(18))
    scene.collection.objects.link(sun)
    scene.camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.camera.data.type = "ORTHO"
    scene.collection.objects.link(scene.camera)


def main(models, previews, *only):
    """only: names of the blocks to make, all if there are none."""
    clear_scene()
    Path(previews).mkdir(parents=True, exist_ok=True)
    studio()
    for make, many in (one for one in ((mossy_masonry, 3), (crate, 1), (slate, 3), (steel, 1), (core, 1), (vent, 1), (stone, 4), (earth, 3), (tilled, 3), (turf, 3), (planks, 2)) if not only or one[0].__name__ in only):
        looks = []
        for look in range(many):
            block = make(look)
            block.name += "_Var" + "ABCD"[look] if many > 1 else ""
            made = block.build(models, below=False)
            print(f"BLOCK {block.name}: {check(made)} triangles")
            export(made, models)
            made.hide_render = True
            looks.append(made)
        draw(looks, make.__name__, previews)
        if make is tilled:
            draw_field(looks, previews)


main(*sys.argv[sys.argv.index("--") + 1:])
