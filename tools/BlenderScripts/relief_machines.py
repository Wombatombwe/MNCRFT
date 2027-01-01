"""Single blocks of the standard 32x32 v2.2 that stand for themselves: steel with pipes and a gauge, a core of ether in a cage,
a rusty vent. As those in relief_blocks.py they are six maps of depth, painted side by side."""
import numpy as np

from relief_blocks import C, ReliefBlock
from relief_paint import Painter, blotches, lump

STEEL = "1f2426 31383b 485154 626d71 7f8b8f abb5b8"
RUSTY = "171515 2a2725 413c39 5a5350 767069 9c968e"
BRASS = "241b0c 443413 67511f 8c7130 b3954c e0cb92"
COPPER = "21130e 3a2219 563528 73493a 926353 bb9080"
BRICK = "1f2527 2e3639 424c50 59656a 74828a 9aa6ac"
FIRE = "7a1c04 b03c06 dd5f0c f58a22 ffb950 ffe9b0"
RIVETS = [(u, v) for u in (1, 15, 29) for v in (1, 15, 29) if (u, v) != (15, 15)]


class Plan:
    """A side while it is laid out: how deep each cell lies, and what it is made of."""

    def __init__(self, depth=1):
        self.carved, self.kind = np.full((C, C), depth), np.full((C, C), "plate", object)
        self.round, self.nails = np.full((C, C), np.nan), []

    def put(self, u0, v0, u1, v1, depth, kind):
        self.carved[u0:u1, v0:v1], self.kind[u0:u1, v0:v1], self.round[u0:u1, v0:v1] = depth, kind, np.nan

    def pipe(self, u0, v0, u1, v1):
        """Six cells thick: its middle stands out further than its edges, and light runs along it."""
        self.put(u0, v0, u1, v1, 1, "pipe")
        upright = u1 - u0 == 6
        across = np.array([1.5, 2.8, 4.0, 3.1, 2.2, 1.0] if upright else [0.9, 1.9, 2.8, 4.0, 3.2, 1.8])
        self.round[u0:u1, v0:v1] = across[:, None] if upright else across[None, :]
        self.carved[(slice(u0 + 1, u1 - 1), slice(v0, v1)) if upright else (slice(u0, u1), slice(v0 + 1, v1 - 1))] = 0

    def collar(self, u0, v0, u1, v1):
        """A ring round a pipe, as far out as its middle."""
        light = np.nan_to_num(self.round[u0:u1, v0:v1], nan=2.0) + 0.7
        self.put(u0, v0, u1, v1, 0, "collar")
        self.round[u0:u1, v0:v1] = light

    def rivet(self, u, v):
        """A head that stands out by a cell."""
        self.carved[u:u + 2, v:v + 2] = 0
        self.nails.append((u, v))


def finish(block, plans, paint):
    for side, plan in enumerate(plans):
        block.carved[side] = plan.carved
    block.carve()
    for side, plan in enumerate(plans):
        block.paint[side] = paint(side, plan, block.depth(side), block)
    return block


def metal(p, plan, kinds, rust):
    """Plates, pipes and collars, each in its own shades. rust: how much of the plates it has eaten, 0 to 1."""
    for kind, text in kinds.items():
        mask = plan.kind == kind
        if not mask.any():
            continue
        p.iron(mask, text)
        tubes = mask & ~np.isnan(plan.round)
        p.fill(tubes, text, np.nan_to_num(plan.round) + blotches(p.rng, 40, 0.3))
    plates = plan.kind == "plate"
    eaten = plates & (lump(p.rng, 8) * 0.7 + lump(p.rng, 4) * 0.5 > 1 - 1.3 * rust)
    p.tint(eaten, "5e3423", p.rng.uniform(0.35, 0.75, (C, C)))
    p.tint(eaten & (p.rng.random((C, C)) < 0.25), "864d30", 0.6)
    p.gloss[eaten] = 0.08


def worn(p, plan, side, rust):
    """Light, then what runs down the plates and what is held by rivets."""
    p.light(sky=side < 4)
    plates = plan.kind == "plate"
    if side < 4:
        for _ in range(int(4 + 12 * rust)):
            p.streak(plates, "4f2c1e", p.rng.integers(3, 10), 0.5)
        for _ in range(4):
            p.streak(plates, "14120f", p.rng.integers(3, 9), 0.45)


# ---- Steel with pipes
def steel(variant=0):
    """Riveted plates; over them brass pipes that come from below, and a gauge."""
    block, plans = ReliefBlock("Block_SteelPipes", 83, variant), []
    for side in range(6):
        plan = Plan()
        if side < 4:
            plan.put(5, 5, 27, 27, 3, "plate")
        for u, v in RIVETS:
            if side == 5 and 15 in (u, v) or side < 4 and u == 15:
                continue
            plan.rivet(u, v)
        if side in (0, 1):
            for u, top in ((7, 21), (19, 15)):
                plan.put(u - 1, top - 3, u + 7, top + 4, 2, "collar")
                plan.pipe(u, 0, u + 6, top)
                plan.collar(u, top - 6, u + 6, top - 4)
                plan.collar(u, 6, u + 6, 8)
                # It bends into the wall.
                plan.round[u:u + 6, top - 2:top] -= (0.5, 1.4)
                plan.nails += [(u, top + 1), (u + 4, top + 1)]
        elif side in (2, 3):
            plan.pipe(7, 0, 13, 13)
            plan.collar(7, 6, 13, 8)
            for u, v in np.ndindex(C, C):
                far = np.hypot(u + 0.5 - 10, v + 0.5 - 17)
                if far < 5.2:
                    plan.put(u, v, u + 1, v + 1, int(far < 3.7), "dial" if far < 3.7 else "collar")
            plan.pipe(19, 8, 25, 24)
            for low in (8, 22):
                plan.collar(19, low, 25, low + 2)
            plan.collar(19, 15, 25, 17)
        plans.append(plan)

    def paint(side, plan, depth, block):
        p = Painter(depth, [84, side, variant])
        metal(p, plan, dict(plate=STEEL, pipe=BRASS, collar=BRASS), rust=0.3)
        if side < 4:
            p.groove((slice(5, 27), slice(16, 17)))
            p.groove((slice(16, 17), slice(5, 27)))
        else:
            p.groove((slice(0, C), slice(15, 16)))
            p.groove((slice(17, 18), slice(0, 15) if side == 4 else slice(16, C)))
        worn(p, plan, side, rust=0.3)
        dial = plan.kind == "dial"
        if dial.any():
            p.fill(dial, "8a8068 b5aa8c d8ceb0 f0e8d0", 2.4 + np.where(p.beside(~dial), -0.9, 0.3))
            for u, v in ((7, 17), (8, 19), (10, 20), (12, 19)):
                p.rgb[u, v] = (60, 52, 42)
            for u, v in ((9, 16), (10, 17), (11, 18)):
                p.rgb[u, v] = (190, 38, 24)
            p.gloss[dial] = 0.7
        for u, v in plan.nails:
            p.stain(u, v, 2, "4a2a18", 0.3)
            p.nail(u, v, 2, "2a2d31 474c52 6d747c 99a1aa c5ccd3", 0.5)
        return p.done(gloss=0.3)
    return finish(block, plans, paint)


# ---- Core of ether
def core(variant=0):
    """Bricks of dark stone held by brass corners; behind a brass lattice burns the ether."""
    block, plans = ReliefBlock("Block_EtherCore", 87, variant), []
    for side in range(6):
        plan = Plan()
        plan.put(7, 7, 25, 25, 4, "fire")
        for a in (11, 19):
            plan.put(a, 7, a + 2, 25, 2, "bar")
            plan.put(7, a, 25, a + 2, 2, "bar")
        for a in (11, 19):
            for b in (11, 19):
                plan.put(a, b, a + 2, b + 2, 1, "bar")
        for a in (0, 24):
            for b in (0, 24):
                plan.put(a, b, a + 8, b + 8, 0, "cap")
        plans.append(plan)

    def paint(side, plan, depth, block):
        p = Painter(depth, [88, side, variant])
        bricks, fire = plan.kind == "plate", plan.kind == "fire"
        u, v = np.meshgrid(np.arange(C), np.arange(C), indexing="ij")
        # Two bricks to a beam, three to a post.
        number = np.where((v < 7) | (v > 24), u // 16, 2 + v // 11 + 4 * (u > 15)) + 10 * (v > 24)
        p.fill(bricks, BRICK, 2.5 + blotches(p.rng, 90, 0.6) + lump(p.rng, 4) * 0.4 + p.rng.uniform(-0.5, 0.5, 20)[number])
        p.iron(plan.kind == "cap", BRASS)
        p.iron(plan.kind == "bar", BRASS)
        for line in (11, 21):
            for post in (slice(0, 7), slice(25, C)):
                p.groove((post, slice(line, line + 1)))
        for beam in (slice(0, 7), slice(25, C)):
            p.groove((slice(16, 17), beam))
        for _ in range(5):
            p.crack(bricks, p.rng.integers(2, 6))
        p.light(sky=side < 4)
        # A frame in each corner plate, and its bolt.
        for a in (0, 24):
            for b in (0, 24):
                ring = np.zeros((C, C), bool)
                ring[a + 1:a + 7, b + 1:b + 7] = True
                ring[a + 2:a + 6, b + 2:b + 6] = False
                p.scale(ring, 0.66)
                p.nail(a + 3, b + 3, 2, BRASS, 0.6)
        # The fire: brightest in the middle, in tongues. What stands near it takes its light.
        far = np.hypot(u - 15.5, v - 15.5)
        p.fill(fire, FIRE, 3.9 - far * 0.17 + lump(p.rng, 4) * 0.9 + blotches(p.rng, 120, 0.7))
        near = np.clip(1 - (far - 9) / 8, 0, 1)
        p.tint(bricks, "d0702c", near * 0.2 * p.beside(fire, 2))
        p.scale(plan.kind == "bar", 0.72)
        p.gloss[fire] = 0.5
        # Not next to the bricks: there the eye would see single bright points along their edge.
        block.glow[side] = fire & ~p.beside(bricks)
        return p.done(gloss=0.12)
    return finish(block, plans, paint)


# ---- Vent
def vent(variant=0):
    """A rusty box: louvres on two sides, pipes and a small grating on the other two, a grating on top."""
    block, plans = ReliefBlock("Block_RustyVent", 91, variant), []
    for side in range(6):
        plan = Plan()
        if side in (0, 1):
            plan.put(4, 4, 28, 28, 0, "rim")
            for k in range(6):
                for step, depth in enumerate((1, 2, 4)):
                    plan.put(7, 7 + k * 3 + step, 25, 8 + k * 3 + step, depth, ("slat", "slat", "dark")[step])
            plan.nails += [(u, v) for u in (5, 25) for v in (5, 15, 25)]
            corners = ((1, 1), (29, 1), (1, 29), (29, 29))
        elif side in (2, 3):
            plan.put(18, 5, 28, 15, 0, "rim")
            for k in range(3):
                plan.put(20, 7 + 2 * k, 26, 8 + 2 * k, 1, "slat")
                plan.put(20, 8 + 2 * k, 26, 9 + 2 * k, 3, "dark")
            plan.put(5, 11, 13, 18, 1, "collar")
            plan.pipe(6, 0, 12, 15)
            plan.collar(6, 9, 12, 11)
            plan.collar(6, 4, 12, 6)
            plan.round[6:12, 13:15] -= (0.5, 1.4)
            plan.pipe(14, 20, C, 26)
            for u in (14, 23):
                plan.collar(u, 20, u + 2, 26)
            corners = ((1, 1), (29, 1), (1, 29), (29, 29), (1, 15), (15, 29), (15, 1))
        elif side == 4:
            plan.put(5, 5, 27, 27, 2, "slat")
            for a in range(4):
                for b in range(6):
                    plan.put(5 + a * 6, 5 + b * 4, 9 + a * 6, 7 + b * 4, 4, "dark")
            corners = ((1, 1), (29, 1), (1, 29), (29, 29), (15, 1), (15, 29), (1, 15), (29, 15))
        else:
            corners = ((1, 1), (29, 1), (1, 29), (29, 29))
        for u, v in corners:
            plan.rivet(u, v)
        plans.append(plan)

    def paint(side, plan, depth, block):
        p = Painter(depth, [92, side, variant])
        metal(p, plan, dict(plate=RUSTY, rim=RUSTY, slat=RUSTY, pipe=COPPER, collar=COPPER), rust=0.5)
        p.tint(plan.kind == "rim", "5e3423", p.rng.uniform(0.0, 0.45, (C, C)))
        worn(p, plan, side, rust=0.9)
        p.fill(plan.kind == "dark", "080605 120d0b 1c1512", 0.8 + p.rng.uniform(-0.6, 0.6, (C, C)))
        for u, v in plan.nails:
            p.stain(u, v, 2, "5a2c15", 0.4)
            p.nail(u, v, 2, "2a1a14 4c3328 745243 a07c68 c9a78f", 0.3)
        return p.done(gloss=0.14)
    return finish(block, plans, paint)
