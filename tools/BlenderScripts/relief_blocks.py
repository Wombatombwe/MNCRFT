"""Blocks of the standard 32x32 v2.2: cells of 1/32 m, one texel to a cell. Mossy masonry and slate, which go on without a seam
in the block next to them, and a crate with iron corners, which stands for itself and may have a frame.

The shape of a block is six maps, one to a side: how many cells deep it is carved there. Triangles go to what is large, such as
deep joints, stones that stand out and plates of iron. What is small is painted by relief_paint.py, with a normal map to it."""
import numpy as np

from relief_paint import Painter, blotches, lump
from voxel_block import EMPTY, SIDES, Stuff, VoxelBlock

C = 32


class ReliefBlock(VoxelBlock):
    """A block carved from six sides and painted side by side. paint: for each side colour, normal and gloss, [u, v]."""

    def __init__(self, name, seed, look):
        super().__init__(name, dict(solid=Stuff("808080 808080")), seed, look, cells=C)
        self.carved, self.paint, self.glow = np.zeros((6, C, C), int), {}, np.zeros((6, C, C), bool)
        # What takes the green of the land in the game.
        self.green = np.zeros((6, C, C), bool)

    def carve(self):
        """Makes the cells: one stays if it lies deep enough under every side."""
        self.cells[:] = 1
        for side, (normal, right, up) in enumerate(SIDES):
            axis = [k for k in range(3) if normal[k]][0]
            depth = np.arange(C).reshape([-1 if k == axis else 1 for k in range(3)])
            depth = C - 1 - depth if normal[axis] > 0 else depth
            self.cells[depth < np.expand_dims(self.carved[side], axis)] = EMPTY

    def depth(self, side):
        """How deep each texel of a side lies. Past a frame that stands out one may see none: then it is as deep as it is carved."""
        normal = SIDES[side][0]
        axis = [k for k in range(3) if normal[k]][0]
        there = np.moveaxis(self.cells != EMPTY, axis, 0)[::-1 if normal[axis] > 0 else 1]
        return np.where(there.any(0), there.argmax(0), self.carved[side])

    def colour(self, at, side, texel=(0, 0)):
        """The walls of a hollow take the picture of the side they lie in, as they do in the game, and lie in shadow."""
        def below(k):
            axis = [a for a in range(3) if SIDES[k][0][a]][0]
            return C - 1 - at[axis] if SIDES[k][0][axis] > 0 else at[axis]
        def place(k):
            return k, at[SIDES[k][1]], at[SIDES[k][2]]
        if below(side) <= self.carved[place(side)]:
            return self.paint[side][0][place(side)[1:]], bool(self.glow[place(side)])
        near = min(range(6), key=below)
        return self.paint[near][0][place(near)[1:]] * 0.72, False


# ---- Masonry
# Where the joints lie. None lies on the rim of a side, for a stone there goes on in the next block, nor so near to it that
# the joints of two sides would meet and cut the edge of the block off.
BEDS = (3, 11, 19, 27)
UPRIGHTS = ((9, 24), (3, 16), (11, 27), (5, 20))
JOINT = 2


def stones():
    """Which stone each cell of a side belongs to, 0 for a joint. The same on every side and in every look."""
    found = np.zeros((C, C), int)
    for v in range(C):
        row = sum(v > b for b in BEDS) % 4
        for u in range(C):
            if v not in BEDS and u not in UPRIGHTS[row]:
                found[u, v] = 1 + row * 2 + sum(u > j for j in UPRIGHTS[row]) % 2
    return found


def mossy_masonry(variant=0):
    """Courses of stones that stand out by one cell or by none, with deep joints and moss that hangs from them."""
    block = ReliefBlock("Block_MossyMasonry", 41, variant)
    lay = stones()
    moss = np.zeros((6, C, C), bool)
    for side in range(6):
        rng, same = np.random.default_rng([61, variant, side]), np.random.default_rng([62, side])
        # Some stones lie deeper, but none that reaches the rim: between two blocks there would be a gap to look through.
        inner = [k for k in range(1, 9) if k not in set(lay[[0, -1]].ravel()) | set(lay[:, [0, -1]].ravel())]
        carved = np.where(lay == 0, JOINT, np.isin(lay, inner[::2] if rng.random() < 0.67 else inner[1:2]))
        # A plug of moss in each bed, between two stones that stand out: without it one could look through a wall along the bed.
        for bed in BEDS:
            free = lambda wide: [u for u in range(3, C - 2 - wide) if not carved[u:u + wide, [bed - 1, bed + 1]].any()]
            wide = next(w for w in (6, 5, 4, 3) if free(w))
            u = int(rng.choice(free(wide)))
            carved[u:u + wide, bed] = 0
            moss[side, u - 1:u + wide + 1, bed - 1:bed + 2] = True
        # Corners that have broken off stones.
        for k in rng.permutation(inner)[:2]:
            us, vs = np.nonzero(lay == k)
            if us.min() < 2 or us.max() > C - 3 or vs.min() < 2 or vs.max() > C - 3:
                continue
            a, b = rng.integers(0, 2, 2)
            u, v, du, dv = (us.max(), us.min())[a], (vs.max(), vs.min())[b], (-1, 1)[a], (-1, 1)[b]
            if moss[side, min(u, u + 2 * du):max(u, u + 2 * du) + 1, min(v, v + dv):max(v, v + dv) + 1].any():
                continue
            for x, y in ((0, 0), (1, 0), (2, 0), (0, 1), (1, 1)):
                carved[u + x * du, v + y * dv] = JOINT
        block.carved[side] = carved
    block.carve()
    for side in range(6):
        depth = block.depth(side)
        block.paint[side] = paint_masonry(side, variant, lay, depth, moss[side])
    return block


def paint_masonry(side, variant, lay, depth, seeds):
    """Weathered stones. On the rim every look has the same, and all that reaches it goes on at the other end."""
    p = Painter(depth, [63, variant, side], wraps=True)
    own, same = p.rng, np.random.default_rng([64, side])
    near = np.minimum(np.arange(C), C - 1 - np.arange(C))
    rim = np.minimum(near[:, None], near[None, :]) < 2
    joint, flat = lay == 0, side > 3
    tone = np.where(rim, blotches(same, 80, 0.75), blotches(own, 100, 0.8))
    tone += np.where(rim, lump(same, 4), lump(own, 4)) * 0.55
    warm = np.zeros((C, C))
    for k in range(1, 9):
        tone[lay == k] += (same.permutation(8)[k - 1] - 3.5) * 0.16
        warm[lay == k] = same.uniform(-1, 1)
    p.fill(~joint, "2c3036 444950 5d636b 787e86 939aa1 b2b8bd", 2.5 + tone)
    p.tint(~joint, "807660", np.clip(warm, 0, 1) * 0.14)
    p.tint(~joint, "4f6470", np.clip(-warm, 0, 1) * 0.16)
    p.fill(joint, "191a16 24251f 32332a 434538", 1.2 + own.uniform(-0.8, 0.9, (C, C)) * ~rim)
    p.height += np.where(joint, 0, tone * 0.10)
    # A worn brow round each stone, so that light catches on it.
    brow = ~joint & p.beside(joint)
    p.height[brow] -= 0.3
    inside = ~joint & ~brow & ~rim
    for _ in range(3):
        p.crack(inside | brow & ~rim, own.integers(6, 13))
    for _ in range(11):
        p.pit(inside)
    p.light(sky=0 if flat else 1)
    # Water runs from the joints and leaves dark lines.
    if not flat:
        for _ in range(6):
            p.streak(~joint & ~rim, "2c3026", own.integers(2, 6), 0.34)

    # Moss: thick about the plugs, thin in the joints, and it hangs down over the stones below.
    grown = np.where(rim, lump(np.random.default_rng([65, side]), 8), lump(own, 8) * 0.7 + lump(own, 4) * 0.4)
    moss = seeds | joint & (grown > 0.2) & ~rim | joint & (grown > 0.42) | ~joint & (grown > (0.66 if flat else 0.74)) & ~rim
    for u, v in np.argwhere(seeds | moss & joint):
        if rim[u, v]:
            continue
        for step in range(1, 1 + int(own.integers(0, 2 if not seeds[u, v] else 5))):
            low = (u, v - step) if not flat else tuple(np.add((u, v), ((1, 0), (-1, 0), (0, 1), (0, -1))[own.integers(4)]))
            if not rim[low]:
                moss[low] = True
    p.tint(~moss & ~rim & p.beside(moss, 2), "5b6b2c", 0.3)
    p.cover(moss, "182810 284116 3f5f20 587b29 759734 98b64d")
    return p.done(gloss=0.06)


# ---- Slate
# Where the joints between the slabs lie, as boxes (u, v, wide, high). Those that reach the rim are the same in all three ways to lay
# them, so each goes with any other around it.
SLABS_RIM = ((27, 0, 1, C), (13, 0, 1, C), (4, 24, 1, 8), (4, 0, 1, 5), (28, 5, 4, 1), (0, 5, 13, 1), (28, 23, 4, 1), (0, 23, 13, 1))
SLABS = (((14, 10, 13, 1), (14, 20, 13, 1), (20, 11, 1, 9)),
         ((14, 7, 13, 1), (14, 24, 13, 1)),
         ((14, 9, 13, 1), (14, 27, 13, 1), (4, 6, 1, 17)))
# A column and a row where no joint is open, or one could look through a wall along it.
CLOSED = 9, 16


def slabs(way):
    """Which slab each cell belongs to, 0 for a joint. A slab on the rim goes on at the other end."""
    lay = np.full((C, C), -1)
    for u, v, wide, high in SLABS_RIM + SLABS[way]:
        lay[u:u + wide, v:v + high] = 0
    count = 0
    for start in np.argwhere(lay < 0):
        if lay[tuple(start)] >= 0:
            continue
        count += 1
        left = [tuple(start)]
        while left:
            u, v = left.pop()
            if lay[u, v] < 0:
                lay[u, v] = count
                left += [((u + 1) % C, v), (u - 1, v), (u, (v + 1) % C), (u, v - 1)]
    return lay


def slate(variant=0):
    """Dark slabs, large ones and small ones, split by thin deep joints; corners have broken off."""
    block, lays = ReliefBlock("Block_Slate", 47, variant), []
    for side in range(6):
        rng, lay = np.random.default_rng([73, variant, side]), slabs((variant + side // 2 + side) % 3)
        # Slate fills the deep, so only one upright joint and the two level ones are carved. All others are painted, to save triangles.
        carved = np.zeros((C, C), int)
        for u, v, wide, high in SLABS_RIM[:1] + SLABS_RIM[4:]:
            carved[u:u + wide, v:v + high] = JOINT
        carved[CLOSED[0]] = carved[:, CLOSED[1]] = 0
        broken = 0
        for k in rng.permutation(np.arange(1, lay.max() + 1)):
            us, vs = np.nonzero(lay == k)
            if us.min() < 2 or us.max() > C - 3 or vs.min() < 2 or vs.max() > C - 3:
                continue
            a, b = rng.integers(0, 2, 2)
            u, v, du, dv = (us.max(), us.min())[a], (vs.max(), vs.min())[b], (-1, 1)[a], (-1, 1)[b]
            if not broken and min(abs(u + k * du - CLOSED[0]) for k in range(3)) and min(abs(v + k * dv - CLOSED[1]) for k in range(2)):
                broken = 1
                for x, y in ((0, 0), (1, 0), (2, 0), (0, 1), (1, 1)):
                    carved[u + x * du, v + y * dv] = JOINT
        block.carved[side] = carved
        lays.append(lay)
    block.carve()
    for side in range(6):
        block.paint[side] = paint_slate(side, variant, lays[side], block.depth(side))
    return block


def paint_slate(side, variant, lay, depth):
    """Split stone: thin flakes across each slab, long cracks, a little lichen. The rim is the same in every look."""
    p = Painter(depth, [74, variant, side], wraps=True)
    own, same = p.rng, np.random.default_rng([75, side])
    near = np.minimum(np.arange(C), C - 1 - np.arange(C))
    rim = np.minimum(near[:, None], near[None, :]) < 2
    joint = lay == 0
    tone = np.where(rim, blotches(same, 70, 0.5), blotches(own, 90, 0.6)) + np.where(rim, lump(same, 8), lump(own, 8)) * 0.5
    for k in range(1, lay.max() + 1):
        slab = lay == k
        # One tone for a slab that other blocks go on with, told by its first cell on the rim: its number differs from look to look.
        tone[slab] += (-0.25, 0.3)[np.argwhere(slab & rim)[0].sum() % 2] * 0.5 if (slab & rim).any() else own.uniform(-0.5, 0.5)
    p.fill(~joint, "1d2222 2c3333 3d4646 515b5b 697473 8d9795", 2.5 + tone)
    p.tint(~joint & ~rim & (lump(own, 8) > 0.45), "4a4a42", 0.3)
    p.fill(joint, "0c0e0d 151817 1f2422", 1.0 + own.uniform(-0.7, 0.7, (C, C)) * ~rim)
    p.height += np.where(joint, -0.3, tone * 0.12)
    brow = ~joint & p.beside(joint)
    p.height[brow] -= 0.25
    inside = ~joint & ~rim
    for _ in range(4):
        p.crack(inside, own.integers(8, 20))
    for _ in range(8):
        p.pit(inside & ~brow)
    p.light(sky=1 if side < 4 else 0)
    # Edges of flakes: short light lines.
    for _ in range(9):
        u, v, long = *own.integers(2, C - 8, 2), int(own.integers(2, 6))
        if inside[u:u + long, v].all():
            p.scale((slice(u, u + long), v), 1.22)
    p.tint(joint & ~rim & (lump(own, 4) > 0.5), "4c5638", 0.5)
    p.tint(brow & ~rim & (lump(own, 4) > 0.75), "59643f", 0.35)
    return p.done(gloss=0.14)


# ---- Crate
WOOD = "2c1e15 443120 5f472f 7a5d3f 957550 b08f65"
IRON = "191b1f 282b30 3a3e45 50555d 6b7179 989ea6"


def crate(variant=0):
    """Boards in a frame of beams, iron on the corners. From the iron to the joints of the boards it is three steps deep."""
    block = ReliefBlock("Block_IronCrate", 57, variant)
    beam, iron, long = 6, 6, 10
    seams = (11, 16, 21)
    plans = []
    for side in range(6):
        carved = np.ones((C, C), int)
        carved[beam:C - beam, beam:C - beam] = 2
        board, across = np.zeros((C, C), int), (13, 18, 12, 19, 13, 18)[side]
        for k, (low, high) in enumerate(zip((beam,) + tuple(s + 1 for s in seams), seams + (C - beam,))):
            board[beam:C - beam, low:high] = 1 + k
        for s in seams:
            carved[beam:C - beam, s] = 3
        # One board is made of two pieces, and one has sunk in a little.
        k = 1 + side % 2
        board[across + 1:C - beam, seams[k - 1] + 1:seams[k]] = 5
        carved[across, seams[k - 1] + 1:seams[k]] = 3
        board[across, seams[k - 1] + 1:seams[k]] = 0
        nails = [(u, v, 2) for u in (beam + 2, C - beam - 4) for v in (beam + 1, C - beam - 3)]
        for u, v, n in nails:
            carved[u:u + n, v:v + n] = 1
        plate = np.zeros((C, C), bool)
        plate[:long, :iron] = plate[:iron, :long] = True
        plate |= plate[::-1] | plate[:, ::-1] | plate[::-1, ::-1]
        carved[plate] = 0
        # Beams are worn: a splinter is gone from the edge here and there. The edge lies one cell in, for iron stands out round it.
        rng = np.random.default_rng([72, side, variant])
        for rim in (1, C - 2):
            u, wide = int(rng.integers(11, 18)), int(rng.integers(2, 5))
            carved[(slice(u, u + wide), rim) if rng.random() < 0.5 else (rim, slice(u, u + wide))] = 2
        block.carved[side] = carved
        plans.append((board, nails, plate, across, seams[k - 1] + 1, seams[k]))
    block.carve()
    for side in range(6):
        block.paint[side] = paint_crate(side, variant, block.depth(side), *plans[side], beam)
    return block


def paint_crate(side, variant, depth, board, nails, plate, across, low, high, beam):
    p = Painter(depth, [71, side, variant])
    rng = p.rng
    upright = np.zeros((C, C), bool)
    upright[:beam] = upright[C - beam:] = True
    tone = np.zeros((C, C))
    for k in range(6):
        tone[board == k] += rng.uniform(-0.45, 0.4)
    p.fill(np.ones((C, C), bool), WOOD, 2.4 + tone)
    for mask, along in ((~upright, 0), (upright, 1)):
        p.fibres(mask & ~plate, along)
    seam = (depth == 3) & (board == 0)
    p.fill(seam, "120a06 1e120a 2b1a0e", 1.0)
    # Two grooves along each beam: it was planed from one piece.
    for a in (2,):
        for line in (a, C - 1 - a):
            p.groove((slice(line, line + 1), slice(10, C - 10)))
            p.groove((slice(10, C - 10), slice(line, line + 1)))
    for _ in range(2):
        p.knot((board > 0) & (depth == 2))
    for _ in range(4):
        p.crack((board > 0) & (depth == 2), rng.integers(3, 7), along=0)
    p.light(sky=1)
    # Dirt gathers by the frame.
    p.tint((board > 0) & p.beside(depth < 2, 2), "1a0f08", 0.28)
    brass = "4a3010 7a5520 a67a30 cfa24c f0cf80"
    for u, v, n in nails:
        p.stain(u, v, n, "1f130a", 0.4)
        p.nail(u, v, n, brass, 0.55)
    for u in (across - 2, across + 2):
        for v in (low + (high - low > 4), high - 1 - (high - low > 4)):
            p.nail(u, v, 1, brass, 0.5)
    p.iron(plate, IRON)
    for a in (0, 1):
        for b in (0, 1):
            for u, v in ((2, 2), (7, 2), (2, 7)):
                u, v = C - 2 - u if a else u, C - 2 - v if b else v
                p.stain(u, v, 2, "5a3420", 0.22)
                p.nail(u, v, 2, "2a1e18 4a3629 6c4f3b 926d50 b8926e", 0.4)
    return p.done(gloss=0.1)
