"""Four sample blocks in the strict cube style: stone, oak planks, turf and a boiler.

Usage: blender -b --python-exit-code 1 -P tools/BlenderScripts/block_samples.py -- MODELS_DIR [PICTURES_DIR]
Writes <Name>.fbx and T_<Name>.png into MODELS_DIR. With PICTURES_DIR it also draws each block alone and as a wall.
"""
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import bpy
import numpy as np
from mathutils import Vector

from cube_blocks import boiler, planks, stone, turf
from voxel_block import N, clear_scene, export

def check(made, texels):
    """The rules every block has to keep."""
    co = np.array([v.co for v in made.data.vertices])
    assert np.allclose(co * N, np.round(co * N), atol=1e-6), "off the grid"
    assert co.min() >= 0 and co.max() <= 1 and np.ptp(co, axis=0).min() == 1, "does not fill its metre"
    assert not any(p.use_smooth for p in made.data.polygons), "smooth shading"
    layer, (wide, high) = made.data.uv_layers[0].data, made.data.materials[0].node_tree.nodes["Image Texture"].image.size
    taken = np.zeros((high, wide), int)
    for p in made.data.polygons:
        assert max(abs(n) for n in p.normal) > 0.9999, "not a side of a box"
        uv = np.array([layer[k].uv for k in p.loop_indices]) * (wide, high)
        lo, hi = np.round(uv.min(0)).astype(int), np.round(uv.max(0)).astype(int)
        assert np.allclose(uv, np.round(uv), atol=1e-3), "off the texels"
        assert math.isclose(np.prod(hi - lo), p.area * texels ** 2, rel_tol=1e-4), f"not {texels} texels to a metre"
        taken[lo[1]:hi[1], lo[0]:hi[0]] += 1
    assert taken.max() == 1, "texels used twice"


def draw(made, folder, looks):
    """The block alone and a small wall of it, where its looks follow each other as in the game."""
    scene = bpy.context.scene
    scene.render.engine, scene.cycles.samples, scene.cycles.use_denoising = "CYCLES", 48, False
    scene.render.film_transparent, scene.view_settings.view_transform = True, "Standard"
    scene.render.resolution_x = scene.render.resolution_y = 720
    if not scene.world:
        scene.world = bpy.data.worlds.new("World")
        scene.world.use_nodes = True
        scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.62, 0.72, 0.9, 1)
        scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.75
        sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
        sun.data.energy, sun.data.angle, sun.rotation_euler = 3.4, 0.05, (math.radians(48), 0, math.radians(28))
        scene.collection.objects.link(sun)
        scene.camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
        scene.camera.data.type = "ORTHO"
        scene.collection.objects.link(scene.camera)
    wall = [(x, 0, z) for x in range(3) for z in range(3) if (x, z) != (2, 2)] + [(2, -1, 0), (0, -1, 0)]
    for kind, cells, middle, wide in (("one", [(0, 0, 0)], (0.5, 0.5, 0.5), 1.85), ("wall", wall, (1.5, 0.2, 1.4), 4.5)):
        copies = []
        for c in cells:
            x, y, z = c
            step = x + 3 * y + 2 * z if len(looks) > 3 else x + y + z
            o = bpy.data.objects.new("Copy", looks[step % len(looks)].data)
            o.location = c
            scene.collection.objects.link(o)
            copies.append(o)
        for o in looks:
            o.hide_render = True
        camera = scene.camera
        way = Vector((0.8, -1.0, 0.75)).normalized()
        camera.location, camera.data.ortho_scale = Vector(middle) + way * 12, wide
        camera.rotation_euler = way.to_track_quat("Z", "Y").to_euler()
        scene.render.filepath = str(Path(folder).resolve() / f"{made.name}_{kind}.png")
        bpy.ops.render.render(write_still=True)
        for o in copies:
            bpy.data.objects.remove(o)


def main():
    where = sys.argv[sys.argv.index("--") + 1:]
    clear_scene()
    for make, many in ((stone, 4), (planks, 2), (turf, 3), (boiler, 1)):
        block, filled = make()
        assert block.leak() is None
        made = block.build(where[0])
        check(made, N * block.fine)
        export(made, where[0])
        print(f"BLOCK {block.name}: {sum(len(p.vertices) - 2 for p in made.data.polygons)} triangles, {filled} joint cells filled")
        if len(where) > 1:
            # The other looks are only for the picture of the wall.
            looks = [made] + [make(k)[0].build(Path(where[1]) / f"look{k}") for k in range(1, many)]
            draw(made, where[1], looks)
        made.hide_set(True)


main()
