"""The rule by which every tree grows. A Kind (tree_kinds.py) gives the proportions, a seed gives the single tree.

1. Roots and a stump, cut at 0.625 m. 2. A trunk of bent, narrowing pieces with 6 to 12 sides. 3. Boughs around it, turned by the golden
angle, so that none grows over another. 4. A crown on the boughs. 5. Brass hoops and glowing resin. 6. A look at the whole: what
leaves the frame of its kind, or looks like a brother, is thrown away and drawn anew.

Needs no Blender. Z is up, metres; every corner lies on the grid of 1/32 m.
"""
import math
import random

import numpy as np

from tree_paint import BRASS, CUT, FRUIT, LEAVES, RESIN, SPRIGS

VOXEL, CUT_HIGH, DEEP = 1 / 32, 0.625, 5 / 32
# Triangles at most, by age.
LIMITS = {"Sapling": 350, "Young": 1000, "Middle": 2500, "": 2500}
GOLDEN = math.pi * (3 - math.sqrt(5))


def unit(v):
    return v / max(1e-9, np.linalg.norm(v))


def vec(*v):
    return np.array(v, float)


def sphere(fine):
    g = (1 + math.sqrt(5)) / 2
    points = [unit(vec(*p)) for p in ((-1, g, 0), (1, g, 0), (-1, -g, 0), (1, -g, 0), (0, -1, g), (0, 1, g), (0, -1, -g), (0, 1, -g), (g, 0, -1), (g, 0, 1), (-g, 0, -1), (-g, 0, 1))]
    faces = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
             (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    if fine:
        between = {}

        def half(a, b):
            key = (min(a, b), max(a, b))
            if key not in between:
                between[key] = len(points)
                points.append(unit(points[a] + points[b]))
            return between[key]
        faces = [f for a, b, c in faces for ab, bc, ca in ((half(a, b), half(b, c), half(c, a)),) for f in ((a, ab, ca), (b, bc, ab), (c, ca, bc), (ab, bc, ca))]
    return np.array(points), faces


SPHERES = {fine: sphere(fine) for fine in (False, True)}


# Sprigs are two, side by side, a frond of a palm takes the room of both. Bark runs on without an end upwards: the picture repeats that way.
PLACES = [(x, x + w, y, y + h) for x, y, w, h in (LEAVES, CUT, BRASS, RESIN, FRUIT, (SPRIGS[0], SPRIGS[1], 32, 32), (SPRIGS[0] + 32, SPRIGS[1], 32, 32), SPRIGS)]
INSET = 0.04


def within(uvs):
    """A hair away from the sides of its place on the picture. On the very side a neighbour shows: glowing lines around sprigs."""
    u, v = sum(p[0] for p in uvs) / 3, sum(p[1] for p in uvs) / 3
    for x0, x1, y0, y1 in [(0, 64, -1e9, 1e9)] if u < 64 else PLACES:
        moved = [(min(max(a, x0 + INSET), x1 - INSET), min(max(b, y0 + INSET), y1 - INSET)) for a, b in uvs]
        if max(max(abs(a - c), abs(b - d)) for (a, b), (c, d) in zip(uvs, moved)) < 0.05:
            return moved
    raise AssertionError(f"out of its place on the picture at {u:.0f}, {v:.0f}")


class Skin:
    """Triangles with a place on the picture, the strength of the wind (red), light (green) and leafiness (blue)."""
    def __init__(self, sink=0.0):
        self.sink, self.at, self.corners, self.faces, self.uvs, self.colours, self.density = round(sink / VOXEL), {}, [], [], [], [], []

    def corner(self, p):
        key = tuple(int(round(c / VOXEL)) for c in p)
        if key not in self.at:
            self.at[key] = len(self.corners)
            self.corners.append((key[0], key[1], key[2] - self.sink))
        return self.at[key]

    def face(self, points, uvs, wind=0.0, light=1.0, leaf=0.0):
        """Corners counter-clockwise, places in pixels. wind and light are numbers or functions of a place."""
        found = [self.corner(p) for p in points]
        for i in range(1, len(points) - 1):
            a, b, c = 0, i, i + 1
            if len({found[a], found[b], found[c]}) < 3:
                continue
            pa, pb, pc = (np.array(self.corners[found[k]], float) for k in (a, b, c))
            area = np.linalg.norm(np.cross(pb - pa, pc - pa))
            if area < 0.5:
                continue
            inner = within([uvs[k] for k in (a, b, c)])
            (ua, va), (ub, vb), (uc, vc) = inner
            self.density.append((area, abs((ub - ua) * (vc - va) - (uc - ua) * (vb - va))))
            self.faces.append((found[a], found[b], found[c]))
            self.uvs += [(u / 128, v / 128) for u, v in inner]
            self.colours += [(wind(points[k]) if callable(wind) else wind, light(points[k]) if callable(light) else light, leaf) for k in (a, b, c)]


class Limb:
    """A line of centres with a radius at each, and a frame that does not twist."""
    def __init__(self, centres, radii, level=False):
        self.level = level
        self.centres, self.radii = [np.array(c, float) for c in centres], list(radii)
        self.frames, side = [], vec(1, 0, 0)
        for i in range(len(centres)):
            way = unit(self.centres[min(i + 1, len(centres) - 1)] - self.centres[max(i - 1, 0)])
            if level:
                self.frames.append((vec(1, 0, 0), vec(0, 1, 0)))
                continue
            if abs(way @ side) > 0.95:
                side = vec(0, 1, 0) if abs(way[1]) < 0.9 else vec(0, 0, 1)
            side = unit(side - way * (way @ side))
            self.frames.append((side, np.cross(way, side)))

    def spot(self, part):
        """Centre and radius at a part of the way, 0 to 1 over the numbers of its pieces."""
        x = min(max(part, 0), 1) * (len(self.centres) - 1)
        i = min(int(x), len(self.centres) - 2)
        f = x - i
        return self.centres[i] * (1 - f) + self.centres[i + 1] * f, self.radii[i] * (1 - f) + self.radii[i + 1] * f

    def at_height(self, z):
        for a, b, ra, rb in zip(self.centres, self.centres[1:], self.radii, self.radii[1:]):
            if a[2] <= z <= b[2]:
                f = (z - a[2]) / max(1e-6, b[2] - a[2])
                return a * (1 - f) + b * f, ra * (1 - f) + rb * f
        return (self.centres[0], self.radii[0]) if z < self.centres[0][2] else (self.centres[-1], self.radii[-1])


class Tree:
    def __new__(cls, *_):
        """Keeps what it is put together from, to build the rough one: see `rough`."""
        made = object.__new__(cls)
        made.limbs, made.clumps, made.tiers, made.fronds, made.cards, made.sprigs, made.lumps = [], [], [], [], [], [], []
        return made

    def __init__(self, kind, seed):
        self.kind, self.seed = kind, seed
        self.luck = random.Random(f"{kind.name} {seed}")
        # A sapling has no stump: all of it is the upper part, and that stands on the ground.
        self.base = 0.125 if kind.stage == "Sapling" else CUT_HIGH
        self.stump, self.upper = Skin(), Skin(0 if kind.stage == "Sapling" else CUT_HIGH)
        self.balls = []
        # How wide a loose sprig is, in pixels: a twig of a small tree is no smaller picture but less of it.
        self.spray = {"Sapling": 14, "Young": 20, "Middle": 28}.get(kind.stage, 32)
        self.sprout() if kind.stage == "Sapling" else self.grow()

    # ---- Numbers
    def draw(self, span):
        return self.luck.uniform(*span)

    def count(self, span):
        return self.luck.randint(*span)

    def near(self, value, part=0.12):
        return value * self.luck.uniform(1 - part, 1 + part)

    # ---- Pieces
    def bark(self, skin, limb, sides, uneven=None, start=None, end=None, wind=0.0, light=1.0, v=0.0):
        """The sides of a limb. start and end: None leaves it open, 'cut' shows the rings, 'bark' closes it."""
        self.limbs.append((skin, limb, wind, light))
        uneven = uneven or [1.0] * sides
        turns = [2 * math.pi * (s + 0.5) / sides for s in range(sides)]
        rings = [[c + (a * math.cos(t) + b * math.sin(t)) * r * uneven[s] for s, t in enumerate(turns)] for c, r, (a, b) in zip(limb.centres, limb.radii, limb.frames)]
        width = min(64, max(np.linalg.norm(ring[s] - ring[(s + 1) % sides]) for ring in rings for s in range(sides)) * 32 + 0.5)
        each = max(1, int(64 // width))
        for low, high, cl, ch in zip(rings, rings[1:], limb.centres, limb.centres[1:]):
            long = np.linalg.norm(ch - cl) * 32
            for s in range(sides):
                n = (s + 1) % sides
                middle = (s % each + 0.5) * width
                wl, wh = np.linalg.norm(low[n] - low[s]) * 16, np.linalg.norm(high[n] - high[s]) * 16
                skin.face((low[s], low[n], high[n], high[s]), ((middle - wl, v), (middle + wl, v), (middle + wh, v + long), (middle - wh, v + long)), wind, light)
            v += long
        for what, ring, centre, flip in ((start, rings[0], limb.centres[0], True), (end, rings[-1], limb.centres[-1], False)):
            if not what:
                continue
            for s in range(sides):
                n = (s + 1) % sides
                if what == "cut":
                    # Quarters of the rings, back and forth, so that they go round without a step.
                    quarter = [((t / (math.pi / 2)) % 2) for t in (turns[s], turns[s] + 2 * math.pi / sides)]
                    if quarter[1] < quarter[0]:
                        quarter[1] = 2.0
                    turned = [math.pi / 2 * (q if q <= 1 else 2 - q) for q in quarter]
                    far = [min(31.5, np.linalg.norm(ring[i] - centre) * 32) for i in (s, n)]
                    uv = [(CUT[0] + 0.02, CUT[1] + 0.02)] + [(CUT[0] + 0.02 + f * math.cos(t), CUT[1] + 0.02 + f * math.sin(t)) for f, t in zip(far, turned)]
                else:
                    wide = np.linalg.norm(ring[n] - ring[s]) * 32
                    uv = [(32, 16 + np.linalg.norm((ring[s] + ring[n]) / 2 - centre) * 32), (32 - wide / 2, 16), (32 + wide / 2, 16)]
                points = (centre, ring[s], ring[n])
                if flip:
                    points, uv = (centre, ring[n], ring[s]), (uv[0], uv[2], uv[1])
                skin.face(points, uv, wind, light)
        return rings

    def patch(self, skin, points, place, wind, light, leaf=1.0):
        """Lays the picture flat on a face at its true size, somewhere within its place."""
        x0, y0, wide, high = place
        a, b, c = points[:3]
        normal = unit(np.cross(b - a, c - a))
        up = vec(0, 0, 1) - normal * normal[2]
        up = unit(up) if np.linalg.norm(up) > 0.25 else unit(np.cross(normal, vec(1, 0, 0)))
        side = np.cross(up, normal)
        flat = np.array([(p @ side * 32, p @ up * 32) for p in points])
        flat -= flat.min(0)
        room = np.array((wide, high)) - flat.max(0) - 0.04
        if room.min() < 0:
            flat *= (np.array((wide, high)) - 0.04) / np.maximum(flat.max(0), (wide - 0.04, high - 0.04))
            room = np.maximum(room, 0)
        flat += (int(self.luck.uniform(0, room[0])) + 0.02, int(self.luck.uniform(0, room[1])) + 0.02)
        skin.face(points, [(x0 + u, y0 + v) for u, v in flat], wind, light, leaf)

    def lump(self, skin, centre, size, place, wind=0.0, flat=1.0):
        points, faces = SPHERES[False]
        turn = self.luck.random() * 6.28
        spin = np.array(((math.cos(turn), -math.sin(turn), 0), (math.sin(turn), math.cos(turn), 0), (0, 0, flat)))
        placed = [centre + spin @ p * size * self.luck.uniform(0.85, 1.15) for p in points]
        self.lumps.append((centre, size, place, wind))
        for f in faces:
            self.patch(skin, [placed[i] for i in f], place, wind, 1.0, 0.0)

    def card(self, skin, middle, across, up, wide, long, uv, wind, light):
        """A flat piece with holes, seen from both sides."""
        a, b = across * wide / 64, up * long / 64
        x, y = uv
        skin.face((middle - a - b, middle + a - b, middle + a + b, middle - a + b), ((x, y), (x + wide, y), (x + wide, y + long), (x, y + long)), wind, light, 1.0)

    def leaf(self, skin, foot, along, long, wide, wind, light):
        """One leaf by itself: a kite of some pixels from its foot on."""
        across = unit(np.cross(along, vec(0, 0, 1)) + vec(0, 0, self.luck.uniform(-0.6, 0.6)))
        x, y = LEAVES[0] + self.luck.randrange(8, LEAVES[2] - 8), LEAVES[1] + self.luck.randrange(0, LEAVES[3] - 15)
        half, middle = across * wide / 64, foot + along * long * 0.4 / 32
        skin.face((foot, middle + half, foot + along * long / 32, middle - half), ((x, y), (x + wide / 2, y + long * 0.4), (x, y + long), (x - wide / 2, y + long * 0.4)), wind, light, 1.0)

    # ---- The rule
    def grow(self):
        k = self.kind
        if k.crown == "canes":
            return self.canes()
        self.high = self.draw(k.trunk)
        foot = self.draw(k.thick)
        uneven = [self.luck.uniform(0.9, 1.1) for _ in range(k.sides)]
        if k.bark == "ribs":
            uneven = [1.12 if s % 2 else 0.84 for s in range(k.sides)]
        self.uneven = uneven
        self.stem(foot)
        self.roots(foot)
        boughs = self.boughs()
        {"balls": self.crown_of_balls, "skirts": self.crown_of_skirts, "fronds": self.crown_of_fronds, "bare": self.no_crown, "arms": self.arms}[k.crown](boughs)
        self.brass_and_resin()

    def stem(self, foot):
        k = self.kind
        self.stub = Limb([(0, 0, -DEEP), (0, 0, 0.06), (0, 0, 0.28), (0, 0, CUT_HIGH)], [foot * k.flare, foot * (1 + (k.flare - 1) * 0.62), foot * (1 + (k.flare - 1) * 0.2), foot], True)
        self.bark(self.stump, self.stub, k.sides, self.uneven, end="cut", light=lambda p: 0.62 + 0.38 * min(1, max(0, p[2]) / 0.4))
        pieces = max(3, round((self.high - CUT_HIGH) / (1.0 if self.high < 12 else 2.0)))
        way, lean = self.luck.random() * 2 * math.pi, self.draw(k.lean)
        side = vec(math.cos(way), math.sin(way), 0)
        other = vec(-side[1], side[0], 0)
        waves = [(self.luck.uniform(-1, 1), self.luck.uniform(0.6, 1.3), self.luck.random() * 6.28) for _ in range(2)]
        centres, radii = [], []
        for i in range(pieces + 1):
            t = i / pieces
            # Straight out of the stump, then it wanders.
            sway = [(a * math.sin(t * math.pi * f * 1.6 + p) - a * math.sin(p)) * min(1, t * 1.4) for a, f, p in waves]
            centres.append(vec(0, 0, CUT_HIGH + (self.high - CUT_HIGH) * t) + side * (lean * t ** 1.7 + sway[0] * k.bend * 0.6) + other * sway[1] * k.bend * 0.6)
            radii.append(foot * (1 - (1 - k.tip) * t ** 0.9))
        if k.crown == "arms":
            # A round head.
            r = radii[-1]
            centres += [centres[-1] + (0, 0, r * 0.55), centres[-1] + (0, 0, r * 0.85)]
            radii += [r * 0.72, r * 0.3]
        elif k.crown == "bare":
            centres.append(centres[-1] + unit(centres[-1] - centres[-2]) * 0.5 * k.part ** 0.5 + (self.luck.uniform(-0.15, 0.15), self.luck.uniform(-0.15, 0.15), 0))
            radii.append(0.025)
        self.trunk = Limb(centres, radii, True)
        self.bark(self.upper, self.trunk, k.sides, self.uneven, start="cut", end="bark", v=(CUT_HIGH + DEEP) * 32, light=self.trunk_light)

    def trunk_light(self, p):
        """Under a thick crown a trunk is darker."""
        if self.kind.crown in ("bare", "arms"):
            return 1.0
        t = (p[2] - CUT_HIGH) / max(0.1, self.high - CUT_HIGH)
        return 1 - 0.42 * min(1, max(0, (t - 0.25) / 0.5))

    def roots(self, foot):
        k = self.kind
        n = self.count(k.roots)
        start = self.luck.random() * 6.28
        for i in range(n):
            turn = start + (i + self.luck.uniform(-0.25, 0.25)) * 2 * math.pi / n
            far, thick = self.draw(k.root), foot * self.luck.uniform(0.36, 0.5)
            out, aside = vec(math.cos(turn), math.sin(turn), 0), vec(-math.sin(turn), math.cos(turn), 0) * self.luck.uniform(-0.3, 0.3) * far
            high = min(self.luck.uniform(0.2, 0.34) * min(1.5, foot / 0.25), CUT_HIGH - 0.05 - thick * 1.1)
            limb = Limb([out * foot * 0.6 + (0, 0, high), out * (foot * 1.05 + far * 0.35) + aside * 0.3 + (0, 0, high * 0.42), out * (foot + far) + aside + (0, 0, -thick * 0.9)], [thick, thick * 0.8, thick * 0.45])
            self.bark(self.stump, limb, 6, light=lambda p: 0.66 + 0.34 * min(1, max(0, p[2]) / 0.25), v=self.luck.randrange(128))

    def boughs(self):
        """Every bough: its line and its place on the trunk, from the lowest up."""
        k, made = self.kind, []
        if k.crown in ("fronds", "arms"):
            return made
        n, turn = self.count(k.boughs), self.luck.random() * 6.28
        for i in range(n):
            part = (i + self.luck.uniform(0.15, 0.85)) / n
            on = k.along[0] + (k.along[1] - k.along[0]) * part
            turn += GOLDEN + self.luck.uniform(-0.3, 0.3)
            shape = np.interp(part, np.linspace(0, 1, len(k.shape)), k.shape)
            long = self.draw(k.reach) * shape
            rise = math.radians(k.rise[0] + (k.rise[1] - k.rise[0]) * part + self.luck.uniform(-8, 8))
            z = CUT_HIGH + (self.high - CUT_HIGH) * on
            foot, thick = self.trunk.at_height(z)
            thick = max(0.045, thick * self.luck.uniform(0.5, 0.64))
            places, radii, here, steps = [foot], [thick], foot, 3
            for s in range(steps):
                turn_s, rise_s = turn + self.luck.uniform(-0.28, 0.28), rise + math.radians(k.curl) * (s - 0.5) / steps * 1.6
                here = here + vec(math.cos(turn_s) * math.cos(rise_s), math.sin(turn_s) * math.cos(rise_s), math.sin(rise_s)) * long / steps
                places.append(here)
                radii.append(thick * (1 - 0.72 * (s + 1) / steps))
            limb = Limb(places, radii)
            base = foot
            # As at the leaves: nothing moves at the trunk, and the end goes along with them.
            self.bark(self.upper, limb, 6, end="bark", wind=lambda p, b=base, l=long: 0.45 * min(1, np.linalg.norm(p - b) / l) ** 1.5, light=self.trunk_light, v=self.luck.randrange(128))
            made.append((limb, part, long, turn))
        return made

    # ---- A sapling
    def sprout(self):
        """A thin stem out of the ground with the crown of its kind in small. It bends under a foot and is no hindrance."""
        k = self.kind
        self.high = self.draw(k.tall) * {"skirts": 0.72, "fronds": 0.2, "arms": 0.8, "canes": 1.0, "bare": 0.8}.get(k.crown, 0.7)
        self.uneven = [1.0] * k.sides
        if k.crown == "canes":
            return self.shoots()
        if k.crown == "arms":
            r = self.luck.uniform(0.13, 0.17)
            sides = 10
            self.trunk = Limb([(0, 0, -DEEP), (0, 0, 0.06), (0, 0, self.high * 0.45), (0, 0, self.high * 0.85), (0, 0, self.high)], [r * 0.8, r * 0.9, r, r * 0.8, r * 0.3], True)
            self.bark(self.upper, self.trunk, sides, [1.12 if s % 2 else 0.84 for s in range(sides)], end="bark", v=self.luck.randrange(128))
            self.measure(0, self.high, self.trunk.centres[-1], 0.3)
            for _ in range(self.luck.randint(0, 2)):
                turn = self.luck.random() * 6.28
                self.lump(self.upper, vec(math.cos(turn) * r * 1.25, math.sin(turn) * r * 1.25, self.luck.uniform(0.08, self.high * 0.6)), self.luck.uniform(0.06, 0.09), (0, 40, 64, 64), 0.0, 1.2)
            if self.luck.random() < 0.6:
                a = self.luck.random() * 3
                self.card(self.upper, vec(0, 0, self.high + 0.08), vec(math.cos(a), math.sin(a), 0), vec(0, 0, 1), 10, 10, (SPRIGS[0] + 11, SPRIGS[1] + 11), 0.0, 1.0)
            return None
        way, off = self.luck.random() * 6.28, self.luck.uniform(0.02, 0.1) * self.high
        bow = vec(math.cos(way), math.sin(way), 0) * off
        # No thinner than the grid lets it be.
        thick = 0.05
        self.trunk = Limb([(0, 0, -DEEP), (0, 0, self.base), bow + (0, 0, max(self.base + 0.05, self.high * 0.55)), bow * 0.4 + (0, 0, max(self.base + 0.1, self.high))], [thick, thick, thick * 0.85, thick * 0.5], True)
        self.bark(self.upper, self.trunk, 4, end="bark", v=self.luck.randrange(64), wind=lambda p: 0.25 * max(0, p[2] / self.high) ** 2)
        if k.crown == "skirts":
            return self.crown_of_skirts(None)
        if k.crown == "fronds":
            return self.crown_of_fronds(None)
        twigs, turn = [], self.luck.random() * 6.28
        for i in range(self.luck.randint(3, 4) if k.crown == "bare" else self.luck.randint(2, 3)):
            turn += GOLDEN + self.luck.uniform(-0.3, 0.3)
            on, rise = self.luck.uniform(0.4, 0.9), math.radians(self.luck.uniform(25, 60))
            foot, _ = self.trunk.at_height(self.base + (self.high - self.base) * on)
            long = self.high * self.luck.uniform(0.28, 0.42)
            end = foot + vec(math.cos(turn) * math.cos(rise), math.sin(turn) * math.cos(rise), math.sin(rise)) * long
            self.bark(self.upper, Limb([foot, (foot + end) / 2 + (0, 0, 0.02), end], [0.035, 0.032, 0.025]), 4, end="bark", wind=lambda p: 0.3, v=self.luck.randrange(128))
            twigs.append(end)
        if k.crown == "bare":
            return self.measure(0, self.high, self.trunk.centres[-1], 0.5)
        # One clump of leaves at the top, smaller ones at the twigs, and sprigs between them.
        balls = [(self.trunk.centres[-1] + (0, 0, 0.03), self.luck.uniform(0.17, 0.22))] + [(end, self.luck.uniform(0.11, 0.15)) for end in twigs]
        flat = max(0.6, k.flat)
        self.balls = [(c, w, w * flat) for c, w in balls]
        self.measure(self.high * 0.35, self.high + 0.2, self.trunk.centres[-1] - (0, 0, 0.15), 0.4)
        points, faces = SPHERES[False]
        for n, (centre, wide, high) in enumerate(self.balls):
            placed = [centre + p * (wide, wide, high) * self.luck.uniform(0.85, 1.15) for p in points]
            for f in faces:
                corners = [placed[i] for i in f]
                if not self.hidden(n, corners):
                    self.patch(self.upper, corners, LEAVES, self.leaf_wind, self.leaf_light(unit(np.cross(corners[1] - corners[0], corners[2] - corners[0]))))
            for _ in range(4 if n == 0 else 2):
                turn, up = self.luck.random() * 6.28, self.luck.uniform(-0.3, 0.9)
                out = unit(vec(math.cos(turn), math.sin(turn), up))
                self.sprig(centre + out * (wide, wide, high) * 0.95, out)
            if k.hangs:
                turn = self.luck.random() * 6.28
                out = vec(math.cos(turn), math.sin(turn), 0)
                self.card(self.upper, centre + out * wide * 0.9 - (0, 0, 0.14), vec(-out[1], out[0], 0), vec(0, 0, 1), 10, 12, (SPRIGS[0] + 35 + 16 * self.luck.randrange(2), SPRIGS[1] + 20), self.leaf_wind, self.leaf_light(out * 0.5))
        return None

    def shoots(self):
        """Young canes: a few thin shoots with a leaf or two."""
        self.trunk = None
        self.measure(0, self.high, vec(0, 0, self.high * 0.6), 0.5)
        for i in range(self.luck.randint(3, 5)):
            turn = i * GOLDEN + self.luck.uniform(-0.3, 0.3)
            out, high = vec(math.cos(turn), math.sin(turn), 0), self.high * self.luck.uniform(0.55, 1.0) if i else self.high
            foot = out * (0.05 + 0.07 * i ** 0.6)
            stem = Limb([foot - (0, 0, DEEP), foot + out * 0.03 + (0, 0, high * 0.5), foot + out * 0.12 + (0, 0, high)], [0.045, 0.045, 0.03], True)
            self.bark(self.upper, stem, 4, end="bark", v=self.luck.randrange(128), wind=lambda p: 0.3 * max(0, p[2] / self.high) ** 2)
            for n in range(self.luck.randint(4, 6)):
                spot, _ = stem.spot(1.0 if n == 0 else self.luck.uniform(0.45, 1.0))
                way = self.luck.random() * 6.28
                self.leaf(self.upper, spot, unit(vec(math.cos(way), math.sin(way), self.luck.uniform(0.1, 1.1))), self.luck.uniform(9, 13), 4.5, 0.5, self.leaf_light(vec(0, 0, 0.5)))

    # ---- Crowns
    def leaf_light(self, normal):
        """Dark below and within, lit on top."""
        def light(p):
            low, high = self.crown_low, self.crown_high
            up = min(1, max(0, (p[2] - low) / max(0.1, high - low)))
            out = min(1, np.linalg.norm((p - self.heart)[:2]) / self.crown_wide)
            return min(1.0, 0.58 + 0.22 * up + 0.1 * out + 0.16 * max(-1, normal[2]))
        return light

    def leaf_wind(self, p):
        away = np.linalg.norm((p - self.heart) / (self.crown_wide, self.crown_wide, max(0.3, (self.crown_high - self.crown_low) * 0.6)))
        return 0.45 + 0.55 * min(1, away)

    def measure(self, low, high, heart, wide):
        self.crown_low, self.crown_high, self.heart, self.crown_wide = low, high, heart, max(0.3, wide)

    def crown_of_balls(self, boughs):
        k = self.kind
        balls = []

        def ball(centre, size, flat=k.flat):
            balls.append((np.array(centre, float), self.near(size, 0.06), self.near(size * flat, 0.08)))
        for limb, part, long, _ in boughs:
            size = self.draw(k.ball) * (1.05 - 0.2 * part)
            ball(limb.centres[-1] + (0, 0, size * k.flat * 0.25), size)
            if self.luck.random() < k.middle:
                centre, _ = limb.spot(0.6)
                ball(centre + (self.luck.uniform(-0.3, 0.3), self.luck.uniform(-0.3, 0.3), 0.2), size * 0.78)
        peak = self.trunk.centres[-1]
        for i in range(self.count(k.top)):
            size = self.draw(k.ball) * (1.05 if i == 0 else 0.8)
            turn = self.luck.random() * 6.28
            ball(peak + vec(math.cos(turn), math.sin(turn), 0) * (0 if i == 0 else size * 0.7) + (0, 0, size * k.flat * (0.3 if i == 0 else 0.75)), size)
        for i in range(k.core):
            centre, _ = self.trunk.at_height(self.base + (self.high - self.base) * (k.along[0] + 0.12 + (0.9 - k.along[0]) * (i + 0.5) / k.core))
            ball(centre, self.draw(k.ball) * 1.02)
        self.balls = balls
        self.measure(min(c[2] - h for c, _, h in balls), max(c[2] + h for c, _, h in balls), np.mean([c for c, _, _ in balls], 0), max(np.linalg.norm((c - np.mean([b[0] for b in balls], 0))[:2]) + w for c, w, _ in balls))
        for n, (centre, wide, high) in enumerate(balls):
            self.leaves(n, centre, wide, high)
        if k.fruit[1]:
            for i in range(self.count(k.fruit)):
                centre, wide, high = balls[i % len(balls)]
                turn = self.luck.random() * 6.28
                spot = centre + vec(math.cos(turn) * wide * 0.5, math.sin(turn) * wide * 0.5, -high * 0.72 - 0.2)
                self.lump(self.upper, spot, self.luck.uniform(0.12, 0.17), FRUIT, 0.5, 1.25)

    def hidden(self, n, points):
        """Within another ball nobody sees them."""
        for m, (centre, wide, high) in enumerate(self.balls):
            if m != n and all(np.linalg.norm((p - centre) / (wide, wide, high)) < 0.86 for p in points):
                return True
        return False

    def leaves(self, n, centre, wide, high):
        k = self.kind
        points, faces = SPHERES[wide > 0.56]
        turn = self.luck.random() * 6.28
        c, s = math.cos(turn), math.sin(turn)
        placed = []
        for p in points:
            far = self.luck.uniform(0.86, 1.13)
            # Flatter below than on top.
            placed.append(centre + vec((p[0] * c - p[1] * s) * wide, (p[0] * s + p[1] * c) * wide, p[2] * high * (1 if p[2] > 0 else 0.72)) * far)
        self.clumps.append((n, centre, placed[:12]))
        for f in faces:
            corners = [placed[i] for i in f]
            if self.hidden(n, corners):
                continue
            normal = unit(np.cross(corners[1] - corners[0], corners[2] - corners[0]))
            self.patch(self.upper, corners, LEAVES, self.leaf_wind, self.leaf_light(normal))
            area = np.linalg.norm(np.cross(corners[1] - corners[0], corners[2] - corners[0])) / 2
            if self.luck.random() < area * k.sprays * 2.6 * (0.45 if normal[2] < -0.5 else 1):
                self.sprig(sum(corners) / 3, normal)
        hang = self.count(k.strands)
        for i in range(hang):
            turn = (i + self.luck.random()) * 2 * math.pi / hang
            out = vec(math.cos(turn), math.sin(turn), 0)
            spot = centre + out * wide * self.luck.uniform(0.72, 0.98) - (0, 0, high * 0.1)
            if self.hidden(n, [spot]):
                continue
            pieces = self.luck.randint(1, 3) if k.leaf == "long" else 1
            for piece in range(pieces):
                hangs = 32 if k.part > 0.5 else 18
                middle = spot - (0, 0, hangs / 64 + piece * 0.84 * hangs / 32)
                if middle[2] < self.base + 0.3 * min(1, k.part * 2):
                    break
                self.cards.append((len(self.upper.faces), i + piece))
                self.card(self.upper, middle + out * 0.04 * piece, vec(-out[1], out[0], 0), unit(vec(-out[0] * 0.1, -out[1] * 0.1, 1)), 16, hangs, (SPRIGS[0] + 32 + 16 * self.luck.randrange(2), SPRIGS[1]), self.leaf_wind, self.leaf_light(out * 0.5))

    def sprig(self, spot, normal):
        """Stands off from the crown, so that its outline is leaves and not a polygon."""
        size, loose = self.spray, unit(normal + vec(*(self.luck.uniform(-0.55, 0.55) for _ in range(3))))
        across = unit(np.cross(loose, vec(*(self.luck.uniform(-1, 1) for _ in range(3)))))
        uv = (SPRIGS[0] + 32 * self.luck.randrange(1 if self.kind.hangs else 2) + (32 - size) // 2, SPRIGS[1] + (32 - size) // 2)
        self.sprigs.append(len(self.upper.faces))
        self.card(self.upper, spot + loose * 0.1 * size / 32, across, loose, size, size, uv, self.leaf_wind, self.leaf_light(unit(normal + (0, 0, 0.6))))

    def crown_of_skirts(self, _):
        """Needles: rings of hanging boughs, one over another."""
        k = self.kind
        n, low = self.count(k.skirts), self.base + (self.high - self.base) * (k.along[1] + self.luck.uniform(-0.03, 0.05))
        wide, top = self.draw(k.wide) / 2 * 0.78, self.high + 0.75 * k.part ** 0.5
        self.measure(low - 0.4, top, self.trunk.at_height((low + top) / 2)[0], wide)
        for i in range(n):
            t = i / n
            # Lower ones are farther apart.
            base = low + (top - low) * (1 - (1 - t) ** 1.12)
            full = math.sin(min(1, 0.55 + t * 2.2) * math.pi / 2) if k.name.startswith("Redwood") and k.part > 0.5 else 1
            reach = self.near(wide * (1 - t) ** 0.78 * full + 0.22 * k.part ** 0.5, 0.09)
            head = min(top if i == n - 1 else 99, base + max(0.75 * k.part ** 0.5, (top - low) / n * 1.75))
            centre, _ = self.trunk.at_height(min(base, self.high))
            peak, _ = self.trunk.at_height(min(head, self.high))
            peak = vec(peak[0], peak[1], head)
            points = 10 if reach > 1.2 else 8 if reach > 0.6 else 6
            start, rim, mid = self.luck.random() * 6.28, [], []
            for j in range(points * 2):
                turn = start + (j + self.luck.uniform(-0.2, 0.2)) * math.pi / points
                tip = j % 2 == 0
                far = reach * (self.luck.uniform(0.9, 1.12) if tip else self.luck.uniform(0.66, 0.78))
                drop = reach * (0.2 if tip else 0.06) * self.luck.uniform(0.8, 1.2)
                rim.append(centre + (math.cos(turn) * far, math.sin(turn) * far, -drop))
                if tip:
                    far = reach * self.luck.uniform(0.42, 0.5)
                    middle = centre * 0.55 + peak * 0.45
                    mid.append(middle + (math.cos(turn) * far, math.sin(turn) * far, 0))
            under = vec(centre[0], centre[1], base + (head - base) * 0.3)
            self.tiers.append((peak, rim, under))
            for j in range(points):
                a, b, c, d, e = rim[2 * j - 1], rim[2 * j], rim[2 * j + 1], mid[j], mid[(j + 1) % points]
                for face in ((d, e, peak), (a, b, d), (b, c, d), (d, c, e)):
                    normal = unit(np.cross(face[1] - face[0], face[2] - face[0]))
                    self.patch(self.upper, face, LEAVES, self.leaf_wind, self.leaf_light(normal))
                for face in ((b, a, under), (c, b, under)):
                    self.patch(self.upper, face, LEAVES, self.leaf_wind, lambda p: 0.36)
                if self.luck.random() < k.sprays * min(1, reach):
                    way = unit(b - peak)
                    self.sprigs.append(len(self.upper.faces))
                    self.card(self.upper, b + way * 0.1 * self.spray / 32, unit(np.cross(way, vec(0, 0, 1))), -way, self.spray, self.spray, (SPRIGS[0] + 32 * self.luck.randrange(2) + (32 - self.spray) // 2, SPRIGS[1]), self.leaf_wind, self.leaf_light(vec(0, 0, 0.6)))

    def crown_of_fronds(self, _):
        k, peak = self.kind, self.trunk.centres[-1]
        # Leaves of a small palm are the tips of large ones, in pixels of the same size.
        long = min(1.0, max(0.34, k.part ** 0.7))
        self.measure(peak[2] - 1.2, peak[2] + 1.0, peak, 2.2)
        n, turn = self.count(k.boughs), self.luck.random() * 6.28
        for layer, (many, pitch) in enumerate(((n, 4), (n - 2, 38), (4, 68))):
            for i in range(many):
                way = turn + (i + 0.5 * layer + self.luck.uniform(-0.2, 0.2)) * 2 * math.pi / many
                rise, here, steps = math.radians(pitch + self.luck.uniform(-8, 8)), peak - (0, 0, 0.05), 5
                side = vec(-math.sin(way), math.cos(way), 0)
                line, downs = [here], []
                for s in range(steps):
                    along = vec(math.cos(way) * math.cos(rise), math.sin(way) * math.cos(rise), math.sin(rise))
                    downs.append(np.cross(along, side))
                    here = here + along * 2 * long / steps
                    line.append(here)
                    rise -= math.radians(self.luck.uniform(15, 23))
                downs.append(downs[-1])
                broad = 1.0 if long == 1 else max(0.5, long)
                for half, s in ((0, 1), (1, -1)):
                    edge = [p + unit(side * s + d * 0.55 * (1 if d[2] < 0 else -1)) * 15 / 32 * broad for p, d in zip(line, downs)]
                    self.fronds.append((line, edge, half, s, layer, long, broad))
                    for j in range(steps):
                        x0, x1, y = SPRIGS[0] + 64 * (1 - long) + 64 * long * j / steps, SPRIGS[0] + 64 * (1 - long) + 64 * long * (j + 1) / steps, SPRIGS[1] + 16 * half
                        points, uv = [line[j], line[j + 1], edge[j + 1], edge[j]], [(x0, y), (x1, y), (x1, y + 15 * broad), (x0, y + 15 * broad)]
                        if s < 0:
                            points, uv = points[::-1], uv[::-1]
                        self.upper.face(points, uv, lambda p: 0.45 + 0.55 * min(1, np.linalg.norm(p - peak) / 2), lambda p, l=layer: 0.66 + 0.14 * l + 0.08 * min(1, np.linalg.norm(p - peak)), 1.0)
        for i in range(self.count(k.fruit)):
            way = self.luck.random() * 6.28
            self.lump(self.upper, peak + (math.cos(way) * 0.2, math.sin(way) * 0.2, -0.16), 0.13, FRUIT, 0.0, 1.1)

    def no_crown(self, boughs):
        """Bare boughs with twigs."""
        k = self.kind
        self.measure(self.base, self.high, self.trunk.centres[-1], 1.5)
        for limb, part, long, turn in boughs:
            for i in range(self.count(k.twigs)):
                foot, thick = limb.spot(self.luck.uniform(0.4, 0.95))
                way, rise, far = turn + self.luck.choice((-1, 1)) * self.luck.uniform(0.5, 1.1), math.radians(self.luck.uniform(15, 70)), long * self.luck.uniform(0.3, 0.55)
                one = foot + vec(math.cos(way) * math.cos(rise), math.sin(way) * math.cos(rise), math.sin(rise)) * far * 0.55
                two = one + vec(math.cos(way) * 0.5, math.sin(way) * 0.5, 0.8) * far * 0.5
                self.bark(self.upper, Limb([foot, one, two], [max(0.035, thick * 0.75), 0.032, 0.02]), 5, end="bark", wind=0.2, v=self.luck.randrange(128))

    def arms(self, _):
        """A cactus: arms go out and turn up."""
        k, turn = self.kind, self.luck.random() * 6.28
        self.measure(0, self.high, self.trunk.centres[-1], 1)
        tips = [(self.trunk.centres[-1], self.trunk.radii[0])]
        n = self.count(k.boughs)
        for i in range(n):
            z = self.base + (self.high - self.base) * self.draw(k.along)
            foot, thick = self.trunk.at_height(z)
            turn += 2 * math.pi / max(2, n) + self.luck.uniform(-0.5, 0.5)
            out, r = vec(math.cos(turn), math.sin(turn), 0), thick * self.luck.uniform(0.56, 0.7)
            far, up = self.draw(k.reach), self.luck.uniform(0.25, 0.75) * (self.high - z) + 0.3
            line = [foot, foot + out * far * 0.8 + (0, 0, 0.03), foot + out * far + (0, 0, 0.3), foot + out * far * 1.02 + (0, 0, 0.3 + up)]
            line += [line[-1] + (0, 0, r * 0.55), line[-1] + (0, 0, r * 0.85)]
            self.bark(self.upper, Limb(line, [r * 0.85, r, r, r * 0.92, r * 0.68, r * 0.28]), 10, [1.12 if s % 2 else 0.84 for s in range(10)], end="bark", v=self.luck.randrange(128))
            tips.append((line[-1], r))
        for tip, r in tips:
            if self.luck.random() < 0.6:
                for way in range(2):
                    a = self.luck.random() * 3
                    self.card(self.upper, tip + (0, 0, 0.1), vec(math.cos(a), math.sin(a), 0), vec(0, 0, 1), 12, 12, (SPRIGS[0] + 10, SPRIGS[1] + 10), 0.0, 1.0)

    def canes(self):
        """A clump: many thin trunks from one root."""
        k, n = self.kind, self.count(self.kind.boughs)
        close = k.part ** 0.5
        self.high, self.uneven = self.draw(k.trunk), [1.0] * k.sides
        self.measure(self.high * 0.35, self.high, vec(0, 0, self.high * 0.7), 1.6)
        self.trunk = self.stub = None
        for i in range(n):
            turn, far = i * GOLDEN + self.luck.uniform(-0.3, 0.3), (0.18 + 0.62 * math.sqrt(i / n)) * close
            foot, thick = vec(math.cos(turn) * far, math.sin(turn) * far, 0), self.draw(k.thick)
            high, lean = self.high * (1 - 0.35 * i / n) * self.luck.uniform(0.88, 1.0), self.draw(k.lean) + 0.35 * i / n
            out = vec(math.cos(turn + self.luck.uniform(-0.5, 0.5)), math.sin(turn + self.luck.uniform(-0.5, 0.5)), 0)
            self.bark(self.stump, Limb([foot + (0, 0, -DEEP), foot + (0, 0, self.base)], [thick * k.flare, thick], True), k.sides, end="cut", light=lambda p: 0.7 + 0.3 * min(1, max(0, p[2]) / 0.4), v=11)
            pieces = 5
            line = [foot + (0, 0, self.base + (high - self.base) * s / pieces) + out * lean * (s / pieces) ** 2 * 1.4 for s in range(pieces + 1)]
            stem = Limb(line, [thick * (1 - (1 - k.tip) * s / pieces) for s in range(pieces + 1)], True)
            self.bark(self.upper, stem, k.sides, start="cut", end="bark", wind=lambda p: 0.35 * max(0, (p[2] - self.base) / self.high) ** 2, light=lambda p: 0.7 + 0.3 * max(0, min(1, p[2] / self.high)), v=31)
            sway = lambda p: 0.35 * max(0, (p[2] - self.base) / self.high) ** 2 + 0.3
            for n_leaf in range(12 if k.part == 1 else 10 if k.part > 0.5 else 7):
                part = 1.0 if n_leaf == 0 else self.luck.uniform(0.35, 1.0)
                spot, _r = stem.spot(part)
                way = self.luck.random() * 6.28
                along = unit(vec(math.cos(way), math.sin(way), self.luck.uniform(-0.2, 0.7)))
                across = unit(np.cross(along, vec(self.luck.uniform(-0.7, 0.7), self.luck.uniform(-0.7, 0.7), 0.6)))
                self.cards.append((len(self.upper.faces), 0))
                self.card(self.upper, spot + along * 0.3 * self.spray / 32, across, unit(np.cross(across, along)), self.spray, self.spray, (SPRIGS[0] + (32 - self.spray) // 2, SPRIGS[1] + (32 - self.spray) // 2), sway, self.leaf_light(vec(0, 0, 0.5)))

    # ---- Dieselpunk
    def hoop(self, skin, centre, radius, sides, uneven):
        turns = [2 * math.pi * (s + 0.5) / sides for s in range(sides)]
        ring = lambda r, z: [vec(centre[0] + math.cos(t) * r * uneven[s], centre[1] + math.sin(t) * r * uneven[s], centre[2] + z) for s, t in enumerate(turns)]
        outer, inner = (ring(radius + 1.4 * VOXEL, z) for z in (-2 * VOXEL, 2 * VOXEL)), (ring(radius - VOXEL, z) for z in (-2 * VOXEL, 2 * VOXEL))
        (low, high), (low_in, high_in) = outer, inner
        for s in range(sides):
            n = (s + 1) % sides
            wide = min(15.9, np.linalg.norm(low[n] - low[s]) * 32)
            x0, x1, y = BRASS[0] + 8 - wide / 2, BRASS[0] + 8 + wide / 2, BRASS[1] + 4 * self.luck.randrange(8)
            skin.face((low[s], low[n], high[n], high[s]), ((x0, y), (x1, y), (x1, y + 4), (x0, y + 4)))
            skin.face((high[s], high[n], high_in[n], high_in[s]), ((x0, y + 1), (x1, y + 1), (x1, y + 3.4), (x0, y + 3.4)))
            skin.face((low[n], low[s], low_in[s], low_in[n]), ((x0, y), (x1, y), (x1, y + 1), (x0, y + 1)), 0.0, 0.5)

    def brass_and_resin(self):
        k = self.kind
        hoops, resin = self.luck.random() < k.hoops, self.luck.random() < k.resin
        if k.hoops and k.resin and not hoops and not resin:
            hoops = True    # Every tree has something of its age.
        if hoops:
            if self.luck.random() < 0.45:
                centre, r = self.stub.at_height(0.44)
                self.hoop(self.stump, vec(centre[0], centre[1], 14 * VOXEL), r, k.sides, self.uneven)
            for z in self.luck.sample((0.95, 1.3, 1.7, 2.1), self.luck.randint(1, 2)):
                if z < self.high - 0.4:
                    centre, r = self.trunk.at_height(z)
                    self.hoop(self.upper, centre, r, k.sides, self.uneven)
        if resin:
            turn, z = self.luck.random() * 6.28, self.luck.uniform(1.0, 2.4)
            for i in range(self.luck.randint(3, 5)):
                centre, r = self.trunk.at_height(min(z, self.high - 0.2))
                way = turn + self.luck.uniform(-0.35, 0.35)
                self.lump(self.upper, centre + vec(math.cos(way), math.sin(way), 0) * r * 0.96, self.luck.uniform(0.07, 0.14), RESIN, 0.0, 1.5)
                z -= self.luck.uniform(0.1, 0.2)

    # ---- For who is far away
    def rough(self):
        """The same tree with a fourth of the sides, in one piece that stands on the ground: no roots, no brass, few loose sprigs, which
        nobody can tell from so far, and every clump, bough and frond in its place."""
        k, skin = self.kind, Skin()

        def copied(first):
            """A card with holes as it is, out of the upper part."""
            lift = vec(0, 0, self.upper.sink)
            for f in range(first, min(first + 2, len(self.upper.faces))):
                found = [skin.corner((np.array(self.upper.corners[c], float) + lift) * VOXEL) for c in self.upper.faces[f]]
                skin.faces.append(tuple(found))
                skin.uvs += self.upper.uvs[f * 3:f * 3 + 3]
                skin.colours += self.upper.colours[f * 3:f * 3 + 3]
        for part, limb, wind, light in list(self.limbs):
            main = limb is self.trunk or limb is self.stub
            if part is self.stump and not main and k.crown != "canes":
                continue
            sides, pieces = (6, 4) if k.crown == "arms" else (5, 3 if self.high < 12 else 5) if main else (3, 2)
            last = len(limb.centres) - 1
            kept = sorted({round(i * last / min(pieces, last)) for i in range(min(pieces, last) + 1)})
            # Fewer sides leave less of it.
            thin = Limb([limb.centres[i] for i in kept], [limb.radii[i] * (1.2 if sides == 3 else 1.06) for i in kept], limb.level)
            self.bark(skin, thin, sides, end="bark" if k.crown == "arms" and part is self.upper else None, wind=wind, light=light)
        for n, centre, placed in self.clumps:
            placed = [centre + (p - centre) * 1.16 for p in placed]
            for f in SPHERES[False][1]:
                corners = [placed[i] for i in f]
                if not self.hidden(n, corners):
                    self.patch(skin, corners, LEAVES, self.leaf_wind, self.leaf_light(unit(np.cross(corners[1] - corners[0], corners[2] - corners[0]))))
        for peak, rim, under in self.tiers:
            tips = [p + (p - peak) * (0.03, 0.03, 0) for p in rim[::2]]
            for a, b in zip(tips, tips[1:] + tips[:1]):
                self.patch(skin, (a, b, peak), LEAVES, self.leaf_wind, self.leaf_light(unit(np.cross(b - a, peak - a))))
                self.patch(skin, (b, a, under), LEAVES, self.leaf_wind, lambda p: 0.36)
        for line, edge, half, side, layer, long, broad in self.fronds:
            for i, j in ((0, 2), (2, 5)):
                x0, x1 = (SPRIGS[0] + 64 * (1 - long) + 64 * long * n / 5 for n in (i, j))
                y = SPRIGS[1] + 16 * half
                points, uv = [line[i], line[j], edge[j], edge[i]], [(x0, y), (x1, y), (x1, y + 15 * broad), (x0, y + 15 * broad)]
                skin.face(points[::side], uv[::side], lambda p: 0.45 + 0.55 * min(1, np.linalg.norm(p - self.heart) / 2), 0.7 + 0.14 * layer, 1.0)
        for first, number in self.cards:
            if k.crown == "canes" or number % 2 == 0:
                copied(first)
        # Some of the loose sprigs, or the crowns would look shorn when one takes the place of the other.
        for first in self.sprigs[::3]:
            copied(first)
        points = [vec(*p) for p in ((1, 0, 0), (0, 1, 0), (-1, 0, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1))]
        for centre, size, place, wind in self.lumps:
            # What glows is seen from far.
            if place in (RESIN, FRUIT):
                for f in ((0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (1, 0, 5), (2, 1, 5), (3, 2, 5), (0, 3, 5)):
                    self.patch(skin, [centre + points[i] * size * 1.15 for i in f], place, wind, 1.0, 0.0)
        return skin

    # ---- The look at the whole
    def size(self):
        points = np.array(self.upper.corners) * VOXEL
        return points[:, 2].max() + (0 if self.kind.stage == "Sapling" else CUT_HIGH), max(np.ptp(points[:, 0]), np.ptp(points[:, 1]))

    @property
    def triangles(self):
        return len(self.stump.faces) + len(self.upper.faces)

    def outline(self):
        """How far it reaches, for 16 directions and 12 heights."""
        points = np.array(self.upper.corners) * VOXEL
        cells = np.zeros((16, 12))
        turn = ((np.arctan2(points[:, 1], points[:, 0]) / (2 * math.pi)) % 1 * 16).astype(int) % 16
        high = np.clip(points[:, 2] * 12 / (self.kind.tall[1]), 0, 11).astype(int)
        np.maximum.at(cells, (turn, high), np.hypot(points[:, 0], points[:, 1]))
        return cells

    def faults(self):
        k, (tall, wide) = self.kind, self.size()
        found = []
        if not k.tall[0] <= tall <= k.tall[1]:
            found.append(f"tall {tall:.1f}")
        if not k.wide[0] <= wide <= k.wide[1]:
            found.append(f"wide {wide:.1f}")
        if self.triangles > LIMITS[k.stage]:
            found.append(f"{self.triangles} triangles")
        return found


def likeness(a, b):
    """0 for the same outline, however it is turned or mirrored."""
    a, b = a.outline(), b.outline()
    return min(np.abs(a - np.roll(c, i, 0)).sum() for c in (b, b[::-1]) for i in range(16)) / max(1e-6, (a.sum() + b.sum()) / 2)


APART = 0.16


def family(kind, many, tries=400):
    """Trees of one kind: each within its frame, and no two alike."""
    found, thrown = [], {}
    for seed in range(tries):
        tree = Tree(kind, seed)
        faults = tree.faults()
        if not faults and any(likeness(tree, other) < APART for other in found):
            faults = ["alike"]
        if faults:
            for f in faults:
                thrown[f.split()[0] if f[0].isalpha() else "triangles"] = thrown.get(f.split()[0] if f[0].isalpha() else "triangles", 0) + 1
            continue
        found.append(tree)
        if len(found) == many:
            return found, seed + 1, thrown
    raise AssertionError(f"{kind.name}: only {len(found)} of {many} trees fit into the frame, thrown away for {thrown}")
