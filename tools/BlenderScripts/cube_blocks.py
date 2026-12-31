"""The blocks in the strict cube style: what cells they are made of. Each returns the block and how many cells of its
joints had to be filled so that no light comes through a wall. variant: which of its looks, 0 is the sample."""
import math

import numpy as np

from voxel_block import EMPTY, LOOKS_BESIDE, N, NEXT, SIDES, Stuff, VoxelBlock, patches

# Texels to a side on fine blocks.
F = 2 * N


def drawn(marks):
    """A drawing for Stuff.detail. marks(rng, side, put) calls put(u, v, change); what leaves the side is left out, for the next
    block does not go on with it."""
    def detail(rng, side):
        tones = np.zeros((F, F))

        def put(u, v, change):
            if 0 <= u < F and 0 <= v < F:
                tones[int(u), int(v)] = change
        marks(rng, side, put)
        return tones
    return detail


@drawn
def rock(rng, side, put):
    """Hair cracks with a lit lower lip, pits, and chips that catch the light."""
    for _ in range(26):
        u, v, long = *rng.integers(0, F, 2), rng.integers(1, 4)
        for k in range(long):
            put(u + k, v, 0.7)
    for _ in range(20):
        u, v = rng.integers(0, F, 2)
        put(u, v, -1.1)
        put(u, v - 1, 0.6)
    for _ in range(4):
        (u, v), way = rng.integers(3, F - 3, 2), rng.choice((-1, 1))
        for _ in range(rng.integers(5, 12)):
            put(u, v, -1.7)
            put(u + 1, v - 1, 0.8)
            if rng.random() < 0.6:
                u += way
            else:
                v -= 1


@drawn
def blades(rng, side, put):
    """Single blades of grass: from above they lie every way, on the sides they hang."""
    for _ in range(150 if side > 3 else 110):
        u, v = rng.integers(-1, F + 1, 2)
        a, b = ((1, 0), (0, 1), (1, 1), (1, -1))[rng.integers(4)] if side > 3 else (0, -1)
        long, light = rng.integers(2, 5), rng.uniform(-0.2, 0.7)
        put(u - a, v - b, -1.0)
        for k in range(long):
            put(u + a * k, v + b * k, light + 0.5 * k / long)


@drawn
def crumbs(rng, side, put):
    """Crumbs of earth, each with a lit top and a shadow below, and dark pores."""
    for _ in range(30):
        u, v = rng.integers(0, F, 2)
        put(u, v, -1.0)
    for _ in range(26):
        u, v, wide = *rng.integers(0, F, 2), rng.integers(1, 4)
        light = rng.uniform(0.5, 1.1)
        for k in range(wide):
            put(u + k, v, light)
            put(u + k, v - 1, -0.8)


@drawn
def pads(rng, side, put):
    """Small cushions of moss."""
    for _ in range(190):
        u, v = rng.integers(0, F, 2)
        put(u, v, 0.9)
        put(u + 1, v - 1, -0.9)


# Muted, and near to one another: the shapes and their shadows are what one should see, not single cells.
MOSS = Stuff("3c5629 4b6932 5c7c3d 6f904b", 0.5)
FINE_MOSS = Stuff("2a4019 425f29 5b7f38 7c9f4c 9dbb62", 0.4, 0.1, detail=pads)
IRON = Stuff("343b43 434b55 535c67 66707b 7c8691", 0.3, 0.08)
BRASS = Stuff("6d5429 876a35 a28246 bb9a5b d0b377", 0.3, 0.08)


def moss(block, spots):
    """Moss that creeps out of the joints, in patches with a ragged edge that thin out downwards. spots: (cell, reach)."""
    for at in np.ndindex(N, N, N):
        if 0 not in at and N - 1 not in at:
            continue
        joint = block.cells[at] == EMPTY
        by = any(block.cells[tuple((a + s) % N for a, s in zip(at, step))] == EMPTY for step in NEXT)
        for middle, reach in spots:
            away = [min(abs(a - m), N - abs(a - m)) for a, m in zip(at, middle)]
            far = math.sqrt(away[0] ** 2 + away[1] ** 2 + (away[2] * 0.7) ** 2) + 1.6 * block.patches[at] + block.rng.uniform(-0.6, 0.6)
            if far < reach * (1.2 if joint or by else 0.75):
                block.dot(at, "moss", 0.4 if at[2] == N - 1 else 0.0)
                block.part[at] = 3000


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
    block = VoxelBlock("Block_Stone", dict(stone=Stuff("3a3f48 555b66 707783 8c94a0 b0b7c1", 0.35, 0.12, detail=rock), mortar=Stuff("24272d 33373f 454a53", 0.3), moss=FINE_MOSS), 11, variant, fine=2)
    block.rubble(lumps(4, 5), variant, "stone", "mortar", sunk=0.7)
    chip(block, 6)
    moss(block, ([((12, 0, 8), 2.3), ((5, 9, 15), 2.3), ((15, 9, 6), 2.0)], [], [((3, 15, 4), 2.0), ((11, 11, 15), 2.3)], [((15, 4, 9), 2.0)])[variant])
    return block, block.seal("mortar")


def planks(variant=0):
    """Long boards, nailed flat round the block: whole lengths, straight seams and the grain along them."""
    block = VoxelBlock("Block_OakPlanks", dict(oak=Stuff("73502f 845e39 957045 a68052 b69262", 0.45, 0.1, grain="round"), knot=Stuff("5a3d24 6a492c 7a5735", 0.2), gap=Stuff("3a2819 473221 543d29", 0.2), nail=Stuff("3f444b 50565e 646b74", 0.1), moss=MOSS), 5, variant)
    block.box((0, 0, 0), (N, N, N), "gap")
    seams, last = (4, 9, 14), N - 1
    rng = np.random.default_rng([5, variant])
    for side in range(6):
        for k, seam in enumerate(seams):
            low = seams[k - 1] + 1
            rows = [v % N for v in range(low, low + (seam - low) % N)]
            tone = (-0.45, 0.4, -0.05)[(k + side // 4) % 3]
            for v in rows:
                if side > 3 or v < last:
                    block.on(side, 0, v, N, v + 1, 0, 1, "oak", tone)
                    # One board: without this the picture would show an edge at every row.
                    block.part[block.part == block.parts] = 1001 + k + 10 * (side // 4)
    for side in range(6):
        for seam in seams:
            block.on(side, 0, seam, N, seam + 1, 0, 1, None)
    # Few ends, one to a side, each held by two nails; knots in the boards that have none; edges worn here and there.
    for side in range(6):
        k = (side + variant) % 2
        low, high, u = seams[k] + 1, seams[k + 1], int(rng.integers(5, 11))
        block.on(side, u, low, u + 1, high, 0, 1, None)
        for x in (u - 2, u + 2):
            block.on(side, x, low + 1, x + 1, low + 2, 0, 1, "nail", 0.2)
        low, u = seams[1 - k] + 1, int(rng.integers(3, 12))
        block.on(side, u, low + 1, u + 2, low + 3, 0, 1, "knot")
        for seam in seams:
            u = int(rng.integers(1, 12))
            if rng.random() < 0.6 and seam + 1 < N - 1:
                block.on(side, u, seam + 1, u + int(rng.integers(2, 4)), seam + 2, 0, 1, None)
    if variant == 0:
        moss(block, [((2, 0, 4), 1.7)])
    return block, block.seal("gap")


def turf(variant=0):
    """Sod on earth: a lawn of two heights in soft patches, whose edge hangs over the earth in steps, with its shadow under it."""
    block = VoxelBlock("Block_Turf", dict(earth=Stuff("2f2218 48341f 67503a 826849 a58862", 0.4, 0.12, detail=crumbs), pebble=Stuff("4b4a48 686662 86847f aaa8a1", 0.2, 0.15), root=Stuff("59432b 7f6544 a58860", 0.2, 0.2), turf=Stuff("2b4a1b 41692a 5a8638 7aa64a a3c764", 0.45, 0.1, detail=blades)), 23, variant, fine=2)
    block.box((0, 0, 0), (N, N, N), "earth")
    # All of the earth is one part: its patches run on without edges.
    rng = block.rng
    for side in range(4):
        # Hollows where a clod has fallen out, stones set in the earth, a root.
        for _ in range(2):
            u, v = rng.integers(1, 11), rng.integers(1, 8)
            wide, cut = rng.integers(3, 6), rng.integers(0, 2)
            for left, right, row in ((u, u + wide, v), (u + 1, u + wide - cut, v + 1)):
                block.on(side, left, row, right, row + 1, 1, 2, "earth", 0.45)
                block.part[block.part == block.parts] = 1
                block.on(side, left, row, right, row + 1, 0, 1, None)
        for _ in range(2):
            u, v = rng.integers(1, 11), rng.integers(1, 7)
            block.on(side, u, v, u + 3, v + 2, 0, 2, "pebble", rng.uniform(-0.3, 0.3))
            block.on(side, u + 2, v + 1, u + 3, v + 2, 0, 1, None)
        u = int(rng.integers(3, 12))
        for v in range(8, 3, -1):
            block.on(side, u, v, u + 1, v + 1, 0, 1, "root")
            u = min(max(u + int(rng.integers(-1, 2)), 1), 14)
    block.box((0, 0, 13), (N, N, N), "turf")
    for side in range(4):
        # Tongues of sod, two or three cells wide, and the shade below them.
        u = 0
        while u < N:
            wide, long = int(rng.integers(2, 4)), int(rng.integers(0, 4))
            block.on(side, u, 13 - long, min(u + wide, N), 13, 0, 1, "turf", -0.12 * long)
            block.part[block.part == block.parts] = 2000
            block.on(side, max(u, 1), 12 - long, min(u + wide, N - 1), 13 - long, 0, 1, None)
            u += wide
    block.part[:, :, 13:] = 2000
    low = patches(900 + variant, 900, 4)[:, :, 0]
    for x, y in np.ndindex(N, N):
        if low[x, y] < -0.5:
            block.dot((x, y, 15), None)
            block.part[x, y, 14] = 2000
        elif rng.random() < 0.08:
            block.tone[x, y, 15] = 0.7
    return block, block.seal("turf")


def boiler():
    copper = Stuff("743f2a 8a4e34 a05f41 b47250 c78a67", 0.35, 0.08)
    block = VoxelBlock("Block_Boiler", dict(iron=IRON, copper=copper, brass=BRASS, patina=Stuff("4a6b60 5a7d70 6c9082 82a596", 0.4, 0.1), black=Stuff("23272d 2d3239 393f47", 0.2, 0.05), ember=Stuff("c8501c e0702a f09a44 f6bd68", 0.6, 0.1, glows=True), dial=Stuff("c4baa2 d6cdb6 e6dfcb", 0.1, 0.05), red=Stuff("6c2a23 86372d a04a3c b55f4e", 0.2, 0.05), moss=MOSS), 31)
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
            for v in range(2, 2 + int(np.clip(1.5 + 2 * block.patches[u, side * 4, 0], 0, 3))):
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
