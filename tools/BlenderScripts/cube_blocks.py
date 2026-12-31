"""The blocks in the strict cube style: what cells they are made of. Each returns the block and how many cells of its
joints had to be filled so that no light comes through a wall. variant: which of its looks, 0 is the sample."""
import math

import numpy as np

from voxel_block import EMPTY, LOOKS_BESIDE, N, SIDES, Stuff, VoxelBlock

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


def lumps(looks, many, least=7.0):
    """Middles for so many lumps in each of the looks, none too near to another, the neighbours' included."""
    rng, places = np.random.default_rng(8), [[] for _ in range(looks)]
    while min(len(p) for p in places) < many:
        look = min(range(looks), key=lambda k: len(places[k]))
        at = rng.uniform(0, N, 3)
        around = [np.add(p, [(c - 1) * N for c in to]) for to in np.ndindex(3, 3, 3)
                  for p in places[(look + sum((c - 1) * s for c, s in zip(to, LOOKS_BESIDE))) % looks]]
        if all(np.linalg.norm(at - p) > least for p in around):
            places[look].append(at)
        else:
            least *= 0.998
    return places


def stone(variant=0):
    block = VoxelBlock("Block_Stone", dict(stone=Stuff("3f434c 565b66 6f7581 8a909c a9aeb8", 0.38), mortar=Stuff("25272d 30333a 3c4048", 0.6), moss=MOSS), 11)
    block.rubble(lumps(4, 5), variant, "stone", "mortar")
    block.rng = np.random.default_rng([11, variant])
    chip(block, 6)
    moss(block, ([((12, 0, 8), 2.6), ((5, 9, 15), 2.6), ((15, 9, 6), 2.4)], [], [((3, 15, 4), 2.4), ((11, 11, 15), 2.4)], [((15, 4, 9), 2.2)])[variant], 0.3)
    return block, block.seal("mortar")


def planks(variant=0):
    """Long boards, nailed flat round the block: whole lengths, straight seams and the grain along them."""
    block = VoxelBlock("Block_OakPlanks", dict(oak=Stuff("6a3f1d 8a572b a97040 c48b50 dcae70", 0.7, grain="round"), knot=Stuff("4a2a12 5e371a 74461f", 0.4), gap=Stuff("2a180d 3a2314 4a2e1a", 0.4), nail=Stuff("23262c 343941 4a515b", 0.3), moss=MOSS), 5)
    block.box((0, 0, 0), (N, N, N), "gap")
    seams, last = (4, 9, 14), N - 1
    rng = np.random.default_rng([5, variant])
    for side in range(6):
        for k, seam in enumerate(seams):
            low = seams[k - 1] + 1
            rows = [v % N for v in range(low, low + (seam - low) % N)]
            tone = (-0.5, 0.45, -0.05)[(k + side // 4) % 3]
            for v in rows:
                if side > 3 or v < last:
                    block.on(side, 0, v, N, v + 1, 0, 1, "oak", tone)
                    # One board: without this the picture would show an edge at every row.
                    block.part[block.part == block.parts] = 1001 + k + 10 * (side // 4)
    for side in range(6):
        for seam in seams:
            block.on(side, 0, seam, N, seam + 1, 0, 1, None)
    # Few ends, one to a side, each held by two nails; knots in the boards that have none.
    for side in range(6):
        k = (side + variant) % 2
        low, high, u = seams[k] + 1, seams[k + 1], int(rng.integers(5, 11))
        block.on(side, u, low, u + 1, high, 0, 1, None)
        for x in (u - 2, u + 2):
            block.on(side, x, low + 1, x + 1, low + 2, 0, 1, "nail", 0.3)
        low, u = seams[1 - k] + 1, int(rng.integers(3, 12))
        block.on(side, u, low + 1, u + 2, low + 3, 0, 1, "knot")
    if variant == 0:
        moss(block, [((2, 0, 4), 2.0)], 0.3)
    return block, block.seal("gap")


def turf(variant=0):
    block = VoxelBlock("Block_Turf", dict(earth=Stuff("38271b 4c3626 624733 7a5b42 957457", 0.5), pebble=Stuff("5b5d63 74777e 8f939b acb0b8", 0.4), root=Stuff("8a6a44 a88658 c6a574", 0.4), turf=Stuff("2c5a18 3d7721 53942b 70b03a 95cb55", 0.8), petal=Stuff("f0c040 f8dc70 fff2b0", 0.3), white=Stuff("d8dce8 eef0f8 ffffff", 0.3)), 23 + variant)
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
    for x, y in ([(3, 4), (11, 10)], [], [(8, 5)])[variant]:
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
