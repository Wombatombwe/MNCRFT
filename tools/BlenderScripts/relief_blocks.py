"""Blocks of the standard 32x32 v2.2: cells of 1/32 m, one texel to a cell. Mossy masonry, which goes on without a seam in
the block next to it, and a crate with iron corners, which stands for itself and may have a frame."""
import numpy as np

from voxel_block import EMPTY, SIDES, Stuff, VoxelBlock, patches

C = 32
# A cell keeps its moss if more than so many of the nine cells around it have moss too.
LEAST = 4
# Masonry: where the joints lie on a side. None lies on its rim: a stone there goes on in the next block.
BEDS = (2, 10, 18, 26)
UPRIGHTS = ((8, 23), (1, 15), (11, 27), (4, 19))


def mottled(small, strong):
    """Spots of two or three texels, as weathered stone and iron have them. small: single texels, strong: spots."""
    def detail(rng, side):
        tones = rng.uniform(-small, small, (C, C))
        for _ in range(95):
            (u, v), wide, high = rng.integers(0, C - 1, 2), rng.integers(1, 5), rng.integers(1, 3)
            tones[u:u + wide, v:v + high] += rng.uniform(-strong, strong)
        return tones
    return detail


def leaves(rng, side):
    """Small leaves of moss: a lit one beside a dark gap."""
    tones = rng.uniform(-0.3, 0.3, (C, C))
    for _ in range(230):
        u, v = rng.integers(1, C - 1, 2)
        tones[u, v], tones[u, v - 1] = 1.1, -1.3
    return tones


def grain(along):
    """Fibres of wood that run along an axis: dashes of several shades. Across it one sees the end of the board."""
    def detail(rng, side):
        _, right, up = SIDES[side]
        tones = np.zeros((C, C))
        if along not in (right, up):
            return rng.uniform(-0.7, 0.3, (C, C))
        for row in range(C):
            at, line = -int(rng.integers(0, 6)), rng.uniform(-0.45, 0.45)
            while at < C:
                long, tone = int(rng.integers(3, 11)), line + rng.choice((-0.9, -0.35, 0.0, 0.3, 0.65))
                place = slice(max(at, 0), max(at + long, 0))
                if along == right:
                    tones[place, row] = tone
                else:
                    tones[row, place] = tone
                at += long
        return tones
    return detail


def layer(side, depth):
    """Index of a layer under a side; what it picks has the axes right and up of that side."""
    normal = SIDES[side][0]
    axis = [k for k in range(3) if normal[k]][0]
    where = [slice(None)] * 3
    where[axis] = C - 1 - depth if normal[axis] > 0 else depth
    return tuple(where)


def stones():
    """Which stone each cell of a side belongs to, 0 for a joint. The same on every side and in every look."""
    found = np.zeros((C, C), int)
    for v in range(C):
        if v in BEDS:
            continue
        row = sum(v > b for b in BEDS) % 4
        for u in range(C):
            if u not in UPRIGHTS[row]:
                found[u, v] = 1 + row * 2 + sum(u > j for j in UPRIGHTS[row]) % 2
    return found


def mossy_masonry(variant=0):
    block = VoxelBlock("Block_MossyMasonry", dict(
        stone=Stuff("4a4a48 62625f 7b7b77 93938e b5b5ae", 0.35, 0.0, detail=mottled(0.15, 0.8)),
        mortar=Stuff("2e2d26 403f35 535145 656254", 0.3, 0.25),
        moss=Stuff("22350f 375318 507222 6c932e 92b548", 0.3, 0.0, detail=leaves)), 41, variant, cells=C, crisp=True)
    block.box((0, 0, 0), (C, C, C), "mortar")
    # No stone touches another, and where two blocks meet no line may be drawn.
    block.part[:] = 0
    lay, rng = stones(), np.random.default_rng([42, variant])
    # The same on the rim of both looks, so a patch of moss goes on in the next block.
    # There is little of it there, for what lies on the rim comes back with every block.
    grown = 0.5 * patches(710 + 7 * variant, 700, 8, C) + 0.7 * patches(810 + 7 * variant, 800, 4, C)
    near = np.minimum(np.arange(C), C - 1 - np.arange(C))
    near = np.clip(1 - np.minimum(near[:, None], near[None, :]) / 5, 0, 1)
    for side in range(6):
        face, here = lay.copy(), layer(side, 0)
        for _ in range(2):
            # A corner broken off a stone, in two steps, or an edge that has crumbled.
            edge = [(u, v) for u in range(3, C - 4) for v in range(3, C - 4) if face[u, v] and not (face[u - 1, v] and face[u, v - 1] and face[u + 1, v] and face[u, v + 1])]
            u, v = edge[rng.integers(len(edge))]
            corner = not (face[u - 1, v] and face[u + 1, v]) and not (face[u, v - 1] and face[u, v + 1])
            if corner:
                a, b = (1 if face[u + 1, v] else -1), (1 if face[u, v + 1] else -1)
                for x, y in ((0, 0), (a, 0), (0, b), (2 * a, 0)):
                    face[u + x, v + y] = 0
            elif face[u - 1, v] and face[u + 1, v]:
                face[u:u + rng.integers(2, 4), v] = 0
        kind, tone = np.zeros((C, C), int), np.zeros((C, C))
        for k in range(1, 9):
            mine = face == k
            kind[mine], tone[mine] = block.names.index("stone"), np.random.default_rng([side, k, 9]).uniform(-0.45, 0.4)
        moss = grown[here] * near + grown[layer(side, 12)] * (1 - near) - 0.3 * near + np.where(face == 0, 0.5, 0.0) + (0.2 if side == 4 else 0.0) > 0.74
        # Lone specks go, each would cut a joint in two and cost eight triangles. The rim stays as the next block expects it.
        beside = sum(np.roll(moss, (i, j), (0, 1)) for i in (-1, 0, 1) for j in (-1, 0, 1))
        moss &= (beside > LEAST) | (near == 1)
        # On the rim it is the moss of the outermost cells, the same on both sides of an edge; inside, a look has its own.
        # In the joints moss stands up to the face of the stones, on them it is as thin as its colour.
        kind[moss], tone[moss] = block.names.index("moss"), np.where(face == 0, -0.3, 0.25)[moss]
        empty = kind == 0
        cells = block.cells[here]
        if side < 2:
            cells[:] = kind
        else:
            # Along the edges of the block two sides share a cell: where one has a joint, it is open.
            shared = np.zeros((C, C), bool)
            _, right, up = SIDES[side]
            if 0 in (right, up):
                shared[[0, -1], :] = True
            if side > 3:
                shared[:, [0, -1]] = True
            keep = shared & (cells == EMPTY)
            cells[:] = np.where(keep, EMPTY, np.where(shared & ~empty, cells, kind))
        block.side_tones[side] = tone
    return block, block.seal("mortar")


def crate(variant=0):
    """Boards in a frame of beams, iron on the corners. From the iron to the joints of the boards it is three steps deep."""
    wood = "3d2716 5a3d25 7a5535 966c45 b28758"
    block = VoxelBlock("Block_IronCrate", dict(
        x=Stuff(wood, 0.15, 0.1, detail=grain(0)), y=Stuff(wood, 0.15, 0.1, detail=grain(1)), z=Stuff(wood, 0.15, 0.1, detail=grain(2)),
        iron=Stuff("27272a 3b3c40 505256 686b70 95989e", 0.3, 0.0, detail=mottled(0.12, 0.35)),
        brass=Stuff("6a4a1a 93692a bb8c3e dcb362", 0.1), rivet=Stuff("4a2e1c 6f452b 98633f c18c62", 0.1)), 57, cells=C, crisp=True)
    beam, iron, long = 5, 6, 10
    block.box((0, 0, 0), (C, C, C), "z")
    # Beams: those that lie along x and y stand between the posts.
    block.box((beam, 0, 0), (C - beam, C, beam), "x")
    block.box((beam, 0, C - beam), (C - beam, C, C), "x")
    for z in (0, C - beam):
        block.box((0, beam, z), (beam, C - beam, z + beam), "y")
        block.box((C - beam, beam, z), (C, C - beam, z + beam), "y")
    for side in range(6):
        block.on(side, 0, 0, C, C, 0, 1, None)
    lo, hi = beam + 1, C - beam - 1
    for side in range(6):
        along = "xyz"[SIDES[side][1]]
        block.on(side, lo, lo, hi, hi, 1, 2, None)
        seams = (10, 16, 21)
        for k, (low, high) in enumerate(zip((lo,) + tuple(s + 1 for s in seams), seams + (hi,))):
            block.on(side, lo, low, hi, high, 2, 4, along, (0.1, -0.25, 0.25, -0.1)[(k + side) % 4])
        for s in seams:
            block.on(side, lo, s, hi, s + 1, 2, 3, None)
        # One board is made of two pieces; small nails hold their ends.
        k = 1 + side % 2
        low, high, u = seams[k - 1] + 1, seams[k], (13, 18, 11, 20, 12, 19)[side]
        block.on(side, u, low, u + 1, high, 2, 3, None)
        for x in (u - 2, u + 2):
            for y in (low + (high - low > 4), high - 1 - (high - low > 4)):
                block.on(side, x, y, x + 1, y + 1, 2, 3, "brass", 0.5)
        for x in (lo + 2, hi - 4):
            for y in (lo + 2, hi - 4):
                block.on(side, x, y, x + 2, y + 2, 1, 3, "brass", 0.3)
    for side in range(6):
        for a in (0, 1):
            for b in (0, 1):
                def at(u0, v0, u1, v1, d0, d1, stuff, tone=0.0):
                    us, vs = (C - u1, C - u0) if a else (u0, u1), (C - v1, C - v0) if b else (v0, v1)
                    block.on(side, us[0], vs[0], us[1], vs[1], d0, d1, stuff, tone)
                # An angle of iron; its rivets are painted, for as shapes they alone would take half of all triangles.
                at(0, 0, long, iron, 0, 2, "iron")
                at(0, 0, iron, long, 0, 2, "iron")
                for u, v in ((2, 2), (7, 2), (2, 7)):
                    at(u, v, u + 2, v + 2, 0, 1, "rivet", 0.3)
    iron_kind = block.names.index("iron")
    block.part[block.cells == iron_kind] = 5000
    return block, 0
