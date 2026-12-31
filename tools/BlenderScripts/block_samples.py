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

from voxel_block import EMPTY, N, SIDES, Stuff, VoxelBlock, clear_scene, export

MOSS = Stuff("24401a 356020 4b7f2a 6b9f38 93c04e", 1.1)
IRON = Stuff("1b2027 2c343d 434e59 5f6c78 8b98a4", 0.22)
BRASS = Stuff("5a3a10 8a5f1c b98a32 dfb65a f8e09a", 0.4)


def moss(block, spots, least=0.55):
    """Moss that creeps along the joints and over the stones by them. spots: (cell, reach)."""
    for at in np.ndindex(N, N, N):
        if 0 not in at and N - 1 not in at:
            continue
        for middle, reach in spots:
            far = math.sqrt(sum(min(abs(a - m), N - abs(a - m)) ** 2 for a, m in zip(at, middle)))
            joint = block.cells[at] == EMPTY
            if far < reach * (1.25 if joint else 0.8) and block.rng.random() < least + (0.3 if joint else 0):
                block.dot(at, "moss", 0.4 if at[2] == N - 1 else 0.0)


def chip(block, many):
    """Breaks single cells off the corners of stones."""
    corners = []
    for x, y, z in block.shell(False):
        open_ = sum(block.cells[(x + a) % N, (y + b) % N, (z + c) % N] == EMPTY for a, b, c in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)))
        if open_ >= 2:
            corners.append((x, y, z))
    for k in block.rng.permutation(len(corners))[:many]:
        block.dot(corners[k], None)


def stone():
    block = VoxelBlock("Block_Stone", dict(stone=Stuff("3f434c 565b66 6f7581 8a909c a9aeb8", 0.55), mortar=Stuff("25272d 30333a 3c4048", 0.6), moss=MOSS), 11)
    block.masonry([(4, (6, 13), (4, 11)), (9, (2, 10), (8, 14)), (14, (5, 12), (3, 10))], "stone", "mortar")
    chip(block, 34)
    moss(block, [((13, 0, 9), 3.2), ((6, 5, 15), 3.0), ((0, 10, 4), 3.0)])
    return block, block.seal("mortar")


def planks():
    block = VoxelBlock("Block_OakPlanks", dict(oak=Stuff("5a3518 7b4c26 9c6735 bb8449 d8a868", 0.75, grain=0), gap=Stuff("1c0f08 2a180d 3a2314", 0.5), nail=BRASS, moss=MOSS), 5)
    rows = [(2, (10,), (5, 13)), (6, (3,), (1, 9)), (10, (12,), (5, 13)), (14, (6,), (1, 9))]
    block.masonry(rows, "oak", "gap", (-0.7, 0.7))
    # Two brass nails by each end of a board, on both sides that show it lengthwise.
    for end, (cut,), _ in rows:
        for x in (cut - 2, cut + 2):
            for y in (0, N - 1):
                block.dot((x, y, end - 2), "nail", 0.0)
    moss(block, [((0, 1, 2), 2.6), ((14, 15, 2), 2.4)], 0.35)
    return block, block.seal("gap")


def turf():
    block = VoxelBlock("Block_Turf", dict(earth=Stuff("38271b 4c3626 624733 7a5b42 957457", 0.5), pebble=Stuff("5b5d63 74777e 8f939b acb0b8", 0.4), root=Stuff("8a6a44 a88658 c6a574", 0.4), turf=Stuff("2c5a18 3d7721 53942b 70b03a 95cb55", 0.8), petal=Stuff("f0c040 f8dc70 fff2b0", 0.3), white=Stuff("d8dce8 eef0f8 ffffff", 0.3)), 23)
    block.box((0, 0, 0), (N, N, N), "earth")
    rng = block.rng
    # Clods, each with a shade of its own.
    for _ in range(90):
        at, size = rng.integers(0, N, 3), rng.integers(2, 5, 3)
        block.box(at, at + size, "earth", rng.uniform(-1, 1))
    for side in range(4):
        for _ in range(3):
            u, v = rng.integers(1, 12), rng.integers(1, 8)
            block.on(side, u, v, u + rng.integers(2, 4), v + rng.integers(1, 3), 0, 2, "pebble", rng.uniform(-0.4, 0.4))
        for _ in range(5):
            u, v = rng.integers(1, 14), rng.integers(1, 10)
            block.on(side, u, v, u + rng.integers(1, 3), v + 1, 0, 1, None)
        u, v = int(rng.integers(3, 12)), 9
        for _ in range(6):
            block.on(side, u, v, u + 1, v + 1, 0, 1, "root")
            v, u = v - 1, min(max(u + int(rng.integers(-1, 2)), 1), 14)
    block.box((0, 0, 13), (N, N, N), "turf")
    # Blades hang over the edge, here and there with a shadow under them.
    for side in range(4):
        long = 2
        for u in range(N):
            long = min(max(long + int(rng.integers(-2, 3)), 0), 4)
            block.on(side, u, 13 - long, u + 1, 13, 0, 1, "turf", rng.uniform(-0.6, 0.6))
            if 0 < u < 15 and rng.random() < 0.4:
                block.on(side, u, 12 - long, u + 1, 13 - long, 0, 1, None)
    # Tufts: lawn of two heights.
    for x in range(N):
        for y in range(N):
            if rng.random() < 0.3:
                block.dot((x, y, 15), None)
            else:
                block.tone[x, y, 15] = rng.uniform(-0.5, 0.9)
    for x, y in ((3, 4), (11, 10)):
        for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            block.dot((x + a, y + b, 15), "white", 0.5)
        block.dot((x, y, 15), "petal", 0.3)
    return block, block.seal("turf")


def boiler():
    copper = Stuff("5c2614 8c3f22 b95c34 dc8152 f4ab7c", 0.25)
    block = VoxelBlock("Block_Boiler", dict(iron=IRON, copper=copper, brass=BRASS, patina=Stuff("2a5a4c 3f7d69 5fa58c 8cc8ae", 0.6), black=Stuff("101216 191c22 252a32", 0.5), ember=Stuff("d8400c f4701a ffa030 ffd060", 1.0, glows=True), dial=Stuff("d8ccb0 ece2ca fbf6e6", 0.3), red=Stuff("6e120c a32318 cf3f2a ec6a4c", 0.4), moss=MOSS), 31)
    block.box((0, 0, 0), (N, N, N), "iron")
    for side in range(4):
        # The belly: sheets of copper behind an iron frame, held by a hoop.
        block.on(side, 2, 2, 14, 14, 0, 1, None)
        block.on(side, 2, 2, 8, 14, 1, 3, "copper", 0.2)
        block.on(side, 8, 2, 14, 14, 1, 3, "copper", -0.2)
        for u, v in ((2, 2), (13, 2), (2, 13), (13, 13)):
            block.on(side, u, v, u + 1, v + 1, 0, 1, "brass", 0.4)
        for u, v in ((0, 0), (15, 0), (0, 15), (15, 15), (7, 15), (8, 0)):
            block.on(side, u, v, u + 1, v + 1, 0, 1, "brass", 0.2)
        if side in (2, 3):
            # The door of the fire with its bars, a hinge and a handle.
            block.disc(side, 8, 8, 5, 0, 2, "iron", 0.3)
            block.disc(side, 8, 8, 4, 0, 2, None)
            block.disc(side, 8, 8, 4, 2, 4, "ember")
            for u in (5, 8, 10):
                high = 3 if u == 5 else 4
                block.on(side, u, 8 - high, u + 1, 8 + high, 1, 2, "black")
            block.on(side, 2, 7, 4, 9, 0, 1, "brass")
            block.on(side, 12, 7, 14, 9, 0, 1, "red")
        else:
            # A gauge, a pipe with its flanges and a red valve.
            block.disc(side, 6, 10, 3, 0, 1, "brass", 0.3)
            block.disc(side, 6, 10, 2, 0, 1, "dial", 0.4)
            block.on(side, 6, 10, 7, 11, 0, 1, "red")
            block.on(side, 7, 11, 8, 12, 0, 1, "red")
            block.on(side, 11, 2, 13, 14, 0, 2, "copper", 0.6)
            for v in (3, 11):
                block.on(side, 10, v, 14, v + 2, 0, 1, "iron", 0.5)
            block.on(side, 9, 7, 15, 8, 0, 1, "red", 0.3)
            block.on(side, 11, 6, 13, 9, 0, 1, "red")
            block.on(side, 3, 4, 8, 5, 0, 1, "black")
        # Copper turns green where water stands.
        for u in range(2, 14):
            for v in range(2, 2 + int(block.rng.integers(0, 4))):
                at = [0, 0, v]
                normal, right, _ = SIDES[side]
                axis = 0 if normal[0] else 1
                at[axis], at[right] = 14 if normal[axis] > 0 else 1, u
                if block.cells[tuple(at)] == block.names.index("copper"):
                    block.dot(at, "patina")
    for side in (4, 5):
        block.on(side, 2, 2, 14, 14, 0, 1, None)
        block.on(side, 2, 2, 14, 14, 1, 2, "black", 0.5)
        block.disc(side, 8, 8, 6, 0, 2, "copper")
        block.disc(side, 8, 8, 4, 0, 1, None)
        block.disc(side, 8, 8, 3, 0, 1, "iron", 0.4)
        block.on(side, 7, 4, 9, 12, 0, 1, "brass", 0.2)
        for u, v in ((4, 4), (11, 4), (4, 11), (11, 11)):
            block.on(side, u, v, u + 1, v + 1, 0, 1, "brass", 0.5)
        for u, v in ((0, 0), (15, 0), (0, 15), (15, 15)):
            block.on(side, u, v, u + 1, v + 1, 0, 1, "brass", 0.2)
    for at in ((3, 0, 1), (4, 0, 1), (4, 0, 0), (5, 0, 1), (15, 3, 1), (15, 4, 1), (15, 4, 0), (0, 10, 1), (0, 11, 1), (11, 15, 1), (1, 1, 15), (2, 1, 15), (1, 2, 15)):
        block.dot(at, "moss", 0.4)
    return block, block.seal("black")


def check(made):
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
        assert math.isclose(np.prod(hi - lo), p.area * 256, rel_tol=1e-4), "not 16 texels to a metre"
        taken[lo[1]:hi[1], lo[0]:hi[0]] += 1
    assert taken.max() == 1, "texels used twice"


def draw(made, folder):
    """The block alone and a small wall of it."""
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
            o = bpy.data.objects.new("Copy", made.data)
            o.location = c
            scene.collection.objects.link(o)
            copies.append(o)
        made.hide_render = True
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
    for make in (stone, planks, turf, boiler):
        block, filled = make()
        assert block.leak() is None
        made = block.build(where[0])
        check(made)
        export(made, where[0])
        print(f"BLOCK {block.name}: {sum(len(p.vertices) - 2 for p in made.data.polygons)} triangles, {filled} joint cells filled")
        if len(where) > 1:
            draw(made, where[1])
        made.hide_set(True)


main()
