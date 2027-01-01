"""What the world is mostly made of, in the standard 32x32 v2.2: rock, earth, turf and boards. There are thousands of these, so
little of them is carved, and the rest is painted with a normal map to it. Neighbours know each other's look, so lumps run on in them."""
import numpy as np

from relief_blocks import C, ReliefBlock
from relief_paint import Painter, blotches, lump, shades
from voxel_block import LOOKS_BESIDE, SIDES


def facets(seed, side, variant, looks, across):
    """Lumps of any shape: for each cell the number of its lump, for a rim of one cell around the side too. Their edges go in steps
    of two cells. across: how many lumps lie beside each other."""
    beside = LOOKS_BESIDE if looks > 3 else (1, 1, 1)
    _, right, up = SIDES[side]
    ends, names = [], []
    for du in (-1, 0, 1):
        for dv in (-1, 0, 1):
            look = (variant + du * beside[right] + dv * beside[up]) % looks
            at = (np.stack(np.meshgrid(range(across), range(across), indexing="ij"), -1).reshape(-1, 2) +
                  np.random.default_rng([seed, side, look]).uniform(0.1, 0.9, (across * across, 2))) * C / across
            ends.append(at + (du * C, dv * C))
            names += [look * 100 + k for k in range(across * across)]
    ends = np.concatenate(ends)
    at = np.arange(-1, C + 1) // 2 * 2 + 1
    grid = np.stack(np.meshgrid(at, at, indexing="ij"), -1)
    return np.array(names)[((grid[:, :, None] - ends) ** 2).sum(-1).argmin(-1)]


def hashed(seed, *names):
    return np.random.default_rng([seed, *(int(n) for n in names)])


def lumpy(p, near, seed, text, middle, spread, lean, cracked, rough=0.6):
    """Paints the lumps, each in a tone of its own and leaning its own way, with cracks between some of them."""
    here, tone, tilt = near[1:-1, 1:-1], np.zeros((C, C)), np.zeros((C, C, 2))
    for name in np.unique(here):
        rng = hashed(seed, name)
        tone[here == name] = rng.uniform(-spread, spread)
        tilt[here == name] = rng.uniform(-lean, lean, 2)
    # The side of a lump that leans to the light is a little lighter.
    tone += tilt[..., 1] * 1.2 - tilt[..., 0] * 0.5
    everywhere = np.ones((C, C), bool)
    p.fill(everywhere, text, middle + tone + blotches(p.rng, 110, rough) + lump(p.rng, 8) * 0.25)
    p.height += blotches(p.rng, 60, 0.25)
    crack = np.zeros((C, C), bool)
    for other, edge in ((near[2:, 1:-1], "right"), (near[1:-1, :-2], "below")):
        for a, b in {(a, b) for a, b in zip(here.ravel(), other.ravel()) if a != b}:
            if hashed(seed, min(a, b), max(a, b), 1).random() < cracked:
                crack |= (here == a) & (other == b)
    return crack, tilt


def leaning(made, tilt):
    colour, lean, gloss = made
    lean = lean + tilt
    return colour, lean * np.minimum(1, 0.75 / np.maximum(np.linalg.norm(lean, axis=-1, keepdims=True), 1e-6)), gloss


# ---- Rock
STONE = "2c3031 424748 595e5f 727776 8d918f aaadaa"


def stone(variant=0):
    """Living rock: lumps that run on from block to block, one on each side fallen out."""
    block, sides = ReliefBlock("Block_Stone", 11, variant), []
    for side in range(6):
        near, rng = facets(101, side, variant, 4, 3), np.random.default_rng([102, variant, side])
        here = near[1:-1, 1:-1]
        rim = {*here[:2].ravel(), *here[-2:].ravel(), *here[:, :2].ravel(), *here[:, -2:].ravel()}
        inner = [n for n in np.unique(here) if n not in rim]
        if inner:
            block.carved[side][here == inner[rng.integers(len(inner))]] = 2 if rng.random() < 0.5 else 1
        # A ledge that has split off, in two steps.
        u, v, wide, high = *rng.integers(4, 18, 2), rng.integers(6, 11), rng.integers(3, 6)
        for a, b, w, h in ((u, v, wide, high), (u + 2, v + high, wide - 3, 2)):
            block.carved[side][a:a + w, b:b + h] = np.maximum(block.carved[side][a:a + w, b:b + h], 1)
        sides.append(near)
    block.carve()
    for side, near in enumerate(sides):
        p = Painter(block.depth(side), [103, variant, side])
        crack, tilt = lumpy(p, near, 104 + side, STONE, 2.6, 0.6, 0.3, 0.42, rough=0.42)
        p.rgb[crack] = shades("25292a 303435")[p.rng.integers(0, 2, int(crack.sum()))]
        p.height[crack] = -0.9
        lit = ~crack & p.moved(crack, 0, 1)
        p.scale(lit, 1.2)
        inside = ~crack & (block.depth(side) == 0)
        for _ in range(2):
            p.crack(inside, p.rng.integers(4, 10))
        for _ in range(7):
            p.pit(inside)
        p.light(sky=side < 4)
        if (variant + side) % 4 == 1:
            # Moss sits in the cracks.
            far = np.hypot(*(np.indices((C, C)) - p.rng.integers(9, 23, 2)[:, None, None]))
            p.cover(far + lump(p.rng, 4) * 3 - 3 * p.beside(crack) < 4.5, "182810 284116 3f5f20 587b29 759734 98b64d")
        block.paint[side] = leaning(p.done(gloss=0.1), tilt)
    return block


# ---- Earth
EARTH = "2a1d13 412e1e 59412b 71553a 8a6b4b a5865f"


def lay_earth(block, side, variant, top=C):
    """Hollows where clods have fallen out, one or two of them with a stone that still sits there. Returns the stones."""
    rng, stones = np.random.default_rng([112, variant, side, top]), []
    for k, row in enumerate(rng.permutation(3)[:3 if top == C else 2]):
        high = (top - 4) // 3
        wide, tall = int(rng.integers(6, 10)), min(int(rng.integers(5, 8)), high)
        u, v = int(rng.integers(2, C - 2 - wide)), 2 + row * high + int(rng.integers(0, high - tall + 1))
        block.carved[side][u:u + wide, v:v + tall] = 1
        if k < 1 + side % 2:
            # It touches the lower edge of its hollow, and one corner of it is gone.
            w, h = int(rng.integers(3, 6)), int(rng.integers(2, 4))
            a = u + int(rng.integers(0, wide - w + 1))
            block.carved[side][a:a + w, v:v + h] = 0
            block.carved[side][a + w - 1, v + h - 1] = 1
            stones.append((a, v, w, h))
    return stones


def paint_earth(p, side, variant, looks, stones):
    crack, tilt = lumpy(p, facets(113, side, variant, looks, 4), 114 + side, EARTH, 2.5, 0.5, 0.2, 0.3)
    p.scale(crack, 0.7)
    p.height[crack] = -0.6
    for _ in range(26):
        # Crumbs with a lit top.
        u, v, wide = *p.rng.integers(1, C - 3, 2), int(p.rng.integers(1, 4))
        p.scale((slice(u, u + wide), v), 1.28)
        p.scale((slice(u, u + wide), v - 1), 0.72)
        p.height[u:u + wide, v] += 0.6
    for _ in range(10):
        p.pit(np.ones((C, C), bool))
    for u, v, w, h in stones:
        mask = np.zeros((C, C), bool)
        mask[u:u + w, v:v + h] = True
        mask[u + w - 1, v + h - 1] = False
        p.fill(mask, "302c28 48433d 625c54 7d766c 999184", 1.8 + np.where(np.arange(C) == v + h - 1, 0.8, 0) - np.where(np.arange(C) == v, 0.6, 0) + blotches(p.rng, 60, 0.4))
        tilt[mask] = 0
    return tilt


def earth(variant=0):
    block = ReliefBlock("Block_Earth", 21, variant)
    stones = [lay_earth(block, side, variant) for side in range(6)]
    block.carve()
    for side in range(6):
        p = Painter(block.depth(side), [115, variant, side])
        tilt = paint_earth(p, side, variant, 3, stones[side])
        p.light(sky=side < 4)
        block.paint[side] = leaning(p.done(gloss=0.05), tilt)
    return block


# ---- Ploughed earth
TILLED = "1d130c 33231a 4a3322 634731 7f5f43 9c7b59"
# How deep each row of cells lies, from furrow to furrow. Four go into a metre, so each runs on in the next block on every side.
FURROW = (2, 1, 0, 0, 0, 1, 2, 3)


def tilled(variant=0, wet=False):
    """A field: four ridges and furrows that run through every block the same way, with clods, stones and straw between them."""
    block, stones = ReliefBlock("Block_TilledEarth", 31, variant), {}
    rows = np.array(FURROW * (C // len(FURROW)))
    block.carved[4] = rows
    clods, straw = np.zeros((C, C), bool), []
    rng = np.random.default_rng([151, variant])
    for ridge in range(C // len(FURROW)):
        low = ridge * len(FURROW)
        # A clod has rolled into the furrow, and the crest has crumbled at another place. The rims are the same in every look.
        u, wide = int(rng.integers(3, 12)), int(rng.integers(3, 6))
        block.carved[4][u:u + wide, low + 6:low + 8] = 1
        clods[u:u + wide, low + 6:low + 8] = True
        u, wide = int(rng.integers(16, 24)), int(rng.integers(3, 6))
        block.carved[4][u:u + wide, low + 2 + int(rng.integers(0, 2)):low + 5] = 1
        straw.append((int(rng.integers(3, 25)), low + int(rng.integers(1, 5)), int(rng.integers(3, 6))))
    for side in range(4):
        stones[side] = lay_earth(block, side, variant, top=C - 4)
    stones[5] = []
    block.carve()
    for side in range(6):
        p = Painter(block.depth(side), [152, variant, side])
        if side != 4:
            tilt = paint_earth(p, side, variant, 3, stones[side])
            # Turned earth is damp, so the upper rim is as dark as the field.
            p.rgb[:, C - 6:] *= 0.84
        else:
            tilt = np.zeros((C, C, 2))
            everywhere = np.ones((C, C), bool)
            # Dry and light on the crest, damp and dark in the furrow.
            tone = 3.5 - rows[None, :] * 0.8 + clods * 1.1
            p.fill(everywhere, TILLED, tone + blotches(p.rng, 130, 0.55) + lump(p.rng, 8) * 0.25)
            p.height += blotches(p.rng, 70, 0.3)
            for _ in range(46):
                u, v, wide = *p.rng.integers(1, C - 3, 2), int(p.rng.integers(1, 4))
                p.scale((slice(u, u + wide), v), 1.25)
                p.scale((slice(u, u + wide), v - 1), 0.74)
                p.height[u:u + wide, v] += 0.6
            for _ in range(8):
                p.pit(everywhere)
            for k, (u, v, long) in enumerate(straw):
                # Old roots and straw that the hoe has turned up.
                p.rgb[u:u + long, v] = shades(("97794a", "6a6a3a", "8a6a42", "a38a58")[(k + variant) % 4]) * p.rng.uniform(0.85, 1.1, (long, 1))
                p.height[u:u + long, v] = 0.7
            u, v = int(p.rng.integers(6, 24)), 8 * int(p.rng.integers(0, 4)) + 3
            if variant == 1:
                # Somebody's machine has lost a nut here.
                p.nail(u, v, 2, "3a2416 5a3a22 8a5a30 b07a42 d09a58", 0.4)
            else:
                p.fill((np.indices((C, C))[0] // 3 == u // 3) & (np.indices((C, C))[1] // 2 == v // 2), "48433d 625c54 7d766c 999184", 1.6 + p.rng.uniform(-0.6, 0.9, (C, C)))
        if wet and side == 4:
            # Soaked through: dark, with drops that shine in the furrows.
            p.rgb *= np.array([0.5, 0.52, 0.6])
            drops = (p.rng.random((C, C)) < 0.1) & (rows[None, :] >= 2)
            p.rgb[drops] = shades("6f7f8c") * p.rng.uniform(0.8, 1.15, (int(drops.sum()), 1))
        p.light(sky=side < 4)
        block.paint[side] = leaning(p.done(gloss=0.5 if wet and side == 4 else 0.05), tilt)
    return block


# ---- Turf
GRASS = "2b4a1b 41692a 5a8638 7aa64a a3c764"
SOD = 25


def blades(p, mask, flat, tone):
    """Single blades: from above they lie every way, on the sides they hang."""
    for _ in range(190 if flat else 130):
        u, v = p.rng.integers(-1, C + 1, 2)
        a, b = ((1, 0), (0, 1), (1, 1), (1, -1))[p.rng.integers(4)] if flat else (0, -1)
        light, long = p.rng.uniform(-0.1, 0.9), int(p.rng.integers(2, 6))
        for k in range(-1, long):
            x, y = u + a * k, v + b * k
            if 0 <= x < C and 0 <= y < C:
                tone[x, y] = -0.9 if k < 0 else light + 0.5 * k / long
                p.height[x, y] = -0.4 if k < 0 else 0.3 + 0.4 * k / long
    p.fill(mask, GRASS, 2.0 + tone)


def turf(variant=0):
    """Sod on earth: a lawn with lower patches, whose edge hangs over the earth in tongues of uneven length."""
    block = ReliefBlock("Block_Turf", 23, variant)
    stones, sods = {}, np.zeros((6, C, C), bool)
    sods[4] = True
    for side in range(4):
        rng = np.random.default_rng([121, variant, side])
        stones[side] = lay_earth(block, side, variant, top=18)
        # The tongues at both ends are of one length, for they go on in the next block.
        sods[side, :, SOD:] = True
        u = 0
        while u < C:
            wide = int(rng.integers(3, 6))
            wide = C - u if C - u - wide < 3 else wide
            low = SOD - (2 if u == 0 or u + wide == C else int(rng.integers(0, 4)) * 2)
            sods[side, u:u + wide, low:] = True
            block.carved[side][max(u, 1):min(u + wide, C - 1), low - 2:low] = 1
            u += wide
    rng = np.random.default_rng([122, variant])
    for _ in range(3):
        u, v, wide, high = *rng.integers(3, 20, 2), *rng.integers(4, 9, 2)
        block.carved[4][u:u + wide, v:v + high] = 1
        block.carved[4][u + 2:u + wide + 2, v + 2:v + high - 1] = 1
    stones[5] = []
    block.carve()
    for side in range(6):
        p = Painter(block.depth(side), [123, variant, side])
        tilt = paint_earth(p, side, variant, 3, stones[side]) if side != 4 else np.zeros((C, C, 2))
        sod = sods[side]
        if sod.any():
            tilt[sod] = 0
            tone = lump(p.rng, 8) * 0.35 + p.rng.uniform(-0.2, 0.2, (C, C))
            if side < 4:
                tone += np.where(p.moved(sod, 0, -1), 0, -0.6)
            keep = p.height.copy()
            blades(p, sod, side == 4, tone)
            p.height[~sod] = keep[~sod]
        p.light(sky=side < 4)
        block.green[side] = sod
        block.paint[side] = leaning(p.done(gloss=0.05), tilt)
    return block


# ---- Boards
OAK = "332316 4d3623 694b32 866244 a27c5a bd9a76"
SEAMS = (4, 15, 26)
CLOSED = 9


def planks(variant=0):
    """Broad boards laid flat, three to a metre, with the grain along them and a nail at each end."""
    block, plans = ReliefBlock("Block_OakPlanks", 5, variant), []
    for side in range(6):
        rng = np.random.default_rng([131, variant, side])
        for seam in SEAMS:
            block.carved[side][:, seam] = 1
        # Each seam is closed at one place, or one could look through a wall along it.
        block.carved[side][CLOSED] = 0
        # One board of the two that do not reach the rim ends here.
        k, end = int(rng.integers(0, 2)), int(rng.integers(13, 26))
        block.carved[side][end, SEAMS[k] + 1:SEAMS[k + 1]] = 1
        plans.append((k, end))
    block.carve()
    for side, (k, end) in enumerate(plans):
        p = Painter(block.depth(side), [132, variant, side])
        u, v = np.indices((C, C))
        number = sum((v > s).astype(int) for s in SEAMS) % 3
        tone = np.array((-0.35, 0.3, 0.0))[(number + side // 2) % 3]
        everywhere, seam = np.ones((C, C), bool), np.isin(v, SEAMS)
        p.fill(everywhere, OAK, 2.9 + tone)
        p.fibres(everywhere, 0, strong=0.62)
        for _ in range(2):
            p.knot(~seam & (p.depth == 0) & (np.abs(u - end) > 3))
        for _ in range(4):
            p.crack(~seam & (p.depth == 0), p.rng.integers(4, 10), along=0)
        p.fill(seam | (p.depth > 0), "1a100a 291a10 3a2618", 1.0 + p.rng.uniform(-0.6, 0.6, (C, C)))
        p.light(sky=side < 4)
        for x in (end - 4, end + 3):
            y = SEAMS[k] + 5
            p.stain(x, y, 2, "24170e", 0.35)
            p.nail(x, y, 2, "24272a 363a3d 4c5154 696f72 8b9194", 0.4)
        block.paint[side] = p.done(gloss=0.1)
    return block
