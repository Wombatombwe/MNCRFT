"""What crops are made of: one picture for all of them, and a shape of its own for every stage of every kind.

Needs no Blender. One unit is a voxel of 1/32 m, Z is up; every corner lies on that grid, and a pixel is as large as a voxel. All kinds
share the picture T_Crops (256 x 256), cut into places of 16 x 16. A new kind is a function here with the decorator @crop, and a row in Crops.cs.
"""
import math
import random

import numpy as np

SIZE, PLACE, LIMIT = 256, 16, 800
# The rows of a field where its crests are, seen from its middle: see tilled() in relief_ground.py.
ROWS = (-12, -4, 4, 12)
CROPS = {}


def rgb(text):
    return np.array([[int(t[i:i + 2], 16) / 255 for i in (0, 2, 4)] for t in text.split()])


# ------------------------------------------------------------------------------------------------- the picture
class Picture:
    def __init__(self):
        self.colour, self.glow, self.at = np.zeros((SIZE, SIZE, 4)), np.zeros((SIZE, SIZE, 3)), {}
        paint_all(self)

    def place(self, name, tones, glow=0.0, drawn=None, rough=0.9):
        """A place filled from dark to light tones. drawn(x, y) gives a tone from 0 to 1, or None where there is a hole."""
        number = len(self.at)
        x0, y0 = number % (SIZE // PLACE) * PLACE, number // (SIZE // PLACE) * PLACE
        self.at[name] = (x0, y0)
        rng, tones = np.random.default_rng([77, number]), rgb(tones)
        for y in range(PLACE):
            for x in range(PLACE):
                tone = 0.55 if drawn is None else drawn(x, y)
                # Under a hole lies the colour of the leaf, so that no edge shows another.
                self.colour[y0 + y, x0 + x, 3] = tone is not None
                tone = min(0.999, max(0, (0.4 if tone is None else tone) + (rng.random() - 0.5) * rough * 0.5))
                made = tones[int(tone * len(tones))]
                self.colour[y0 + y, x0 + x, :3] = made
                self.glow[y0 + y, x0 + x] = made * glow * max(0.0, tone - 0.2)


def frond(width):
    """Feathers on both sides of a rib."""
    def drawn(x, y):
        off, wide = abs(x - 7.5), width(y)
        if off < 0.6:
            return 0.35
        if off > wide or (y + int(off)) % 3 == 0 and off > 1:
            return None
        return 0.5 + 0.4 * off / 8
    return drawn


def blade(width, notch=0):
    """A whole leaf with a light rib and darker rims."""
    def drawn(x, y):
        off, wide = abs(x - 7.5), width(y)
        if off > wide - (notch if y % 4 == 0 else 0):
            return None
        return 0.9 if off < 1 else 0.25 if off > wide - 1.2 else 0.6 - 0.25 * ((y + int(off)) % 4 == 0)
    return drawn


def paint_all(p):
    p.place("stalk", "2f5a22 3f7a2b 57983a 74b04a", drawn=lambda x, y: 0.3 + 0.5 * (x % 4 in (1, 2)))
    p.place("sprout", "4f8f2c 6bb03a 8cc94e b2de6c")
    p.place("carrot_leaf", "2c6a24 3f8a2e 5aa63c 82c455", drawn=frond(lambda y: 2.2 + 5.4 * math.sin(min(1, (y + 1) / 13) * math.pi * 0.62 + 0.25) * (1 if y < 13 else 0.5)))
    p.place("carrot", "a8420f cf5a14 ee7a1e ff9c3a", drawn=lambda x, y: 0.25 if y % 5 == 0 and x % 7 < 4 else 0.65)
    p.place("carrot_top", "3c5a1c 7a6a20 c0661c")
    p.place("straw", "8a6420 b08530 d0a645 e8c76a", drawn=lambda x, y: 0.3 + 0.5 * (x % 4 in (1, 2)))
    p.place("ear", "8f5f18 bb8428 dfab3c f8d468", drawn=lambda x, y: 0.15 if (y + (x // 4 % 2) * 2) % 4 == 0 or x % 4 == 0 else 0.55 + 0.35 * ((y + (x // 4 % 2) * 2) % 4 == 2))
    p.place("beard", "b88a30 dcb450 f4da86", drawn=lambda x, y: 0.6 if x % 4 == (1 if y < 9 else 2) else None)
    p.place("green_ear", "3c6d26 5b9434 84b94c a9d46c", drawn=lambda x, y: 0.15 if (y + (x // 4 % 2) * 2) % 4 == 0 or x % 4 == 0 else 0.65)
    p.place("grass", "326322 47852e 63a33f 8cc25a", drawn=lambda x, y: 0.75 if x % 4 == 1 else 0.45)
    p.place("tomato_leaf", "1f4d22 2f6a2c 438638 62a54a", drawn=blade(lambda y: 7.4 * math.sin(min(1, (y + 1.5) / 16) * math.pi) ** 0.8, 2))
    p.place("tomato", "8d1512 b82217 dd3a22 f4664a", drawn=lambda x, y: 0.55 + 0.35 * ((x + y) % 9 == 0))
    p.place("tomato_green", "4f8128 74a636 9cc64c bddb72")
    p.place("bloom", "d89a10 f4c420 ffe65a")
    p.place("stake", "4a3018 684522 86602f a47c42", drawn=lambda x, y: 0.2 + 0.5 * (x % 5 > 0))
    p.place("brass", "6a4416 a06c20 d09c38 f4cc6c", drawn=lambda x, y: 0.9 if y % 4 == 2 else 0.45)
    p.place("cap", "0c4f78 1283ac 24b8d4 7ff0f4", glow=0.5, drawn=lambda x, y: 0.97 if (x * 5 + y * 3) % 17 < 2 else 0.5)
    p.place("gills", "1aa0b8 48dce0 b0fcf4", glow=0.95, drawn=lambda x, y: 0.9 if x % 3 == 0 else 0.35)
    p.place("stem", "5f7f8c 87a8b0 b4d0d2 dceeea", glow=0.05, drawn=lambda x, y: 0.35 + 0.4 * (x % 4 in (1, 2)))
    p.place("spawn", "3c8a98 6cc4c8 c4f4ec", glow=0.35)
    p.place("moon_blade", "34465f 587291 86a2be c6dcec", glow=0.16, drawn=lambda x, y: 0.95 if x % 4 == 1 and y % 5 else 0.62 if x % 4 == 2 else 0.3)
    p.place("moon_stalk", "4a5f63 6c868c 97b0b6", drawn=lambda x, y: 0.3 + 0.5 * (x % 4 in (1, 2)))
    p.place("moon_drop", "4f78c8 7aa6ea a9ccfa", glow=0.5, drawn=lambda x, y: 0.55 + 0.3 * ((x + 2 * y) % 5 == 0))


# ------------------------------------------------------------------------------------------------- the shapes
ICO = (1 + math.sqrt(5)) / 2
POINTS = np.array([(-1, ICO, 0), (1, ICO, 0), (-1, -ICO, 0), (1, -ICO, 0), (0, -1, ICO), (0, 1, ICO), (0, -1, -ICO), (0, 1, -ICO), (ICO, 0, -1), (ICO, 0, 1), (-ICO, 0, -1), (-ICO, 0, 1)]) / math.sqrt(1 + ICO * ICO)
FACES = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
         (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]


def vec(*v):
    return np.array(v, float)


def unit(v):
    return v / max(1e-9, np.linalg.norm(v))


class Shape:
    def __init__(self, picture, luck, sway):
        self.picture, self.luck, self.sway = picture, luck, sway
        self.at, self.corners, self.faces, self.uvs, self.colours = {}, [], [], [], []

    def corner(self, p):
        key = tuple(int(round(c)) for c in p)
        if key not in self.at:
            self.at[key] = len(self.corners)
            self.corners.append(key)
        return self.at[key]

    def face(self, points, uvs, name, leaf=0.0, light=None):
        """Counter-clockwise. uvs in pixels of the place called name; they are pulled into it."""
        x0, y0 = self.picture.at[name]
        found = [self.corner(p) for p in points]
        for i in range(1, len(points) - 1):
            three = (0, i, i + 1)
            f = tuple(found[k] for k in three)
            a, b, c = (np.array(self.corners[k], float) for k in f)
            if len(set(f)) < 3 or np.linalg.norm(np.cross(b - a, c - a)) < 0.5:
                continue
            self.faces.append(f)
            for k in three:
                u, v = (min(PLACE - 0.04, max(0.04, t)) for t in uvs[k])
                high = max(0.0, points[k][2])
                self.uvs.append(((x0 + u) / SIZE, (y0 + v) / SIZE))
                # Darker at the ground; the higher, the more the wind has of it.
                self.colours.append(((high / 32) ** 1.5 * self.sway, light if light is not None else 0.62 + 0.38 * min(1, high / 9), leaf))

    def stem(self, line, radii, name, sides=4):
        """A bent stalk; its picture goes on around it and starts again with each piece."""
        turn, rings = self.luck.random() * 6.28, []
        for p, r in zip(line, radii):
            rings.append([np.array(p, float) + (math.cos(turn + 6.283 * s / sides) * r, math.sin(turn + 6.283 * s / sides) * r, 0) for s in range(sides)])
        for low, high in zip(rings, rings[1:]):
            long = np.linalg.norm(np.array(high[0]) - low[0])
            for s in range(sides):
                n = (s + 1) % sides
                wide = max(1.0, np.linalg.norm(low[n] - low[s]))
                self.face((low[s], low[n], high[n], high[s]), ((s * 4, 0), (s * 4 + wide, 0), (s * 4 + wide, long), (s * 4, long)), name)
        if radii[-1] >= 0.75:
            self.face(rings[-1], [(8 + p[0] - line[-1][0], 8 + p[1] - line[-1][1]) for p in rings[-1]], name)

    def leaf(self, foot, way, long, wide, name, droop=0.0, part=1.0, whole=True):
        """A leaf in two bent pieces. whole: its picture is a leaf from rim to rim, otherwise only a strip of it."""
        foot, flat = np.array(foot, float), unit(vec(way[0], way[1], 0))
        side = vec(-flat[1], flat[0], 0) * wide / 2
        ahead = unit(np.array(way, float))
        middle = foot + ahead * long * 0.55
        end = middle + unit(ahead + (0, 0, -droop)) * long * 0.45
        u = (0, 8, 16) if whole else (0, wide / 2, wide)
        v = (0, 16 * part * 0.55, 16 * part) if whole else (0, min(16, long) * 0.55, min(16, long))
        narrow = 1.0 if whole else 0.5
        light = 0.72 + 0.28 * min(1, max(0, end[2]) / 10)
        self.face((foot + side * narrow, foot - side * narrow, middle - side, middle + side), ((u[0], v[0]), (u[2], v[0]), (u[2], v[1]), (u[0], v[1])), name, 0.45, light)
        self.face((middle + side, middle - side, end - side * (1.0 if whole else 0.15), end + side * (1.0 if whole else 0.15)), ((u[0], v[1]), (u[2], v[1]), (u[2], v[2]), (u[0], v[2])), name, 0.45, light)

    def ball(self, middle, size, name):
        size, turn = np.broadcast_to(np.array(size, float), 3), self.luck.random() * 6.28
        c, s = math.cos(turn), math.sin(turn)
        placed = [np.array(middle, float) + vec(p[0] * c - p[1] * s, p[0] * s + p[1] * c, p[2]) * size for p in POINTS]
        for f in FACES:
            a, b, c_ = (placed[i] for i in f)
            self.flat((a, b, c_), name)

    def flat(self, points, name):
        """Lays the picture flat on a face at its true size."""
        a, b, c = points[:3]
        normal = unit(np.cross(b - a, c - a))
        up = vec(0, 0, 1) - normal * normal[2]
        up = unit(up) if np.linalg.norm(up) > 0.25 else unit(np.cross(normal, vec(1, 0, 0)))
        across = np.cross(up, normal)
        flat = np.array([(p @ across, p @ up) for p in points])
        flat -= flat.min(0)
        room = np.maximum(0, PLACE - flat.max(0))
        flat += (self.luck.uniform(0, room[0]), self.luck.uniform(0, room[1]))
        self.face(points, flat, name)

    def dome(self, middle, radius, high, name, under, sides=7):
        """The cap of a mushroom: a top, a shoulder, a rim, and what is seen from below."""
        m, turn = np.array(middle, float), self.luck.random() * 6.28
        ring = [vec(math.cos(turn + 6.283 * i / sides), math.sin(turn + 6.283 * i / sides), 0) for i in range(sides)]
        top, below = m + (0, 0, high), m + (0, 0, max(1, high * 0.25))
        for i in range(sides):
            a, b = ring[i], ring[(i + 1) % sides]
            shoulder = [m + r * radius * 0.68 + (0, 0, high * 0.72) for r in (a, b)]
            rim = [m + r * radius for r in (a, b)]
            self.flat((top, shoulder[0], shoulder[1]), name)
            self.flat((shoulder[0], rim[0], rim[1], shoulder[1]), name)
            self.flat((below, rim[1], rim[0]), under)

    @property
    def triangles(self):
        return len(self.faces)

    def size(self):
        at = np.array(self.corners)
        return at.min(0), at.max(0)


def crop(name, sway=0.35):
    def known(grow):
        CROPS[name] = (grow, sway)
        return grow
    return known


def grown(name, stage, look, picture):
    """One look of a stage: 1 planted, 2 growing, 3 mature."""
    grow, sway = CROPS[name]
    shape = Shape(picture, random.Random(f"{name} {stage} {look}"), sway)
    grow(shape, stage, shape.luck)
    return shape


def turned(angle, rise=0.0):
    return vec(math.cos(angle) * math.cos(rise), math.sin(angle) * math.cos(rise), math.sin(rise))


def around(luck, many, start=None):
    start = luck.random() * 6.28 if start is None else start
    return [start + 6.283 * (i + luck.uniform(-0.2, 0.2)) / many for i in range(many)]


@crop("Carrot")
def carrot(s, stage, luck):
    for row in ROWS:
        for x in (-11, 0, 11) if stage < 3 else (-10, 1, 11) if row in ROWS[::2] else (-5, 6):
            foot = vec(x + luck.randint(-1, 1), row, 0)
            if stage == 1:
                # Two seed leaves.
                turn = luck.random() * 6.28
                s.stem((foot - (0, 0, 2), foot + (0, 0, 2)), (0.7, 0.7), "sprout", 3)
                for way in (turn, turn + math.pi):
                    s.leaf(foot + (0, 0, 2), turned(way, 0.9), 4, 2, "sprout", 1.2, whole=False)
            elif stage == 2:
                for way in around(luck, 4):
                    s.leaf(foot - (0, 0, 1), turned(way, luck.uniform(1.0, 1.25)), luck.uniform(7, 9), 5, "carrot_leaf", 0.8)
            else:
                # The root has pushed its shoulder out of the ground.
                s.stem((foot - (0, 0, 3), foot + (0, 0, 1), foot + (0, 0, 3)), (2.1, 2.6, 1.3), "carrot", 6)
                for way in around(luck, 6):
                    s.leaf(foot + (0, 0, 2), turned(way, luck.uniform(0.85, 1.3)), luck.uniform(13, 17), 8, "carrot_leaf", 1.1)


@crop("Wheat", 0.6)
def wheat(s, stage, luck):
    for row in ROWS:
        for x in (-12, -6, 0, 6, 12):
            foot = vec(x + luck.randint(-1, 1), row + luck.randint(-1, 1), 0)
            if stage == 1:
                for way in around(luck, 3):
                    s.leaf(foot - (0, 0, 1), turned(way, luck.uniform(1.15, 1.4)), luck.uniform(5, 8), 2, "grass", 0.7, whole=False)
                continue
            high, lean = (luck.uniform(16, 20) if stage == 2 else luck.uniform(20, 25)), turned(luck.random() * 6.28)
            name = "stalk" if stage == 2 else "straw"
            top = foot + lean * (1.5 if stage == 2 else 2.5) + (0, 0, high)
            s.stem((foot - (0, 0, 2), top), (0.65, 0.6), name, 3)
            for k, way in enumerate(around(luck, 2 if stage == 2 else 1)):
                s.leaf(foot + (top - foot) * (0.25 + 0.25 * k), turned(way, 0.95), luck.uniform(7, 10), 2, "grass" if stage == 2 else "straw", 1.6, whole=False)
            if stage == 2:
                if luck.random() < 0.55:
                    s.stem((top, top + (0, 0, 2), top + (0, 0, 6)), (0.7, 1.2, 0.5), "green_ear", 4)
            else:
                # Heavy ears lean over a little, with a beard of bristles.
                end = top + lean * 2 + (0, 0, 9)
                s.stem((top - (0, 0, 1), top + (0, 0, 2), top + lean + (0, 0, 6), end), (0.6, 1.8, 1.7, 0.7), "ear", 4)
                s.leaf(end - (0, 0, 3), unit(lean * 0.3 + (0, 0, 1)), 7, 4, "beard", 0)


@crop("Tomato", 0.25)
def tomato(s, stage, luck):
    for middle in ((-8, -8), (8, 8)) if stage > 1 else ((-8, -4), (8, 4), (-4, 12), (5, -12)):
        foot = vec(*middle, 0)
        if stage == 1:
            s.stem((foot - (0, 0, 2), foot + (0, 0, 4)), (0.7, 0.7), "sprout", 3)
            for k, way in enumerate(around(luck, 4)):
                s.leaf(foot + (0, 0, 2 + k % 2 * 2), turned(way, 0.5), 5, 4, "tomato_leaf", 0.9)
            continue
        # A stake with a brass ring holds it up.
        high = 17 if stage == 2 else 27
        stake = foot + (1, 1, 0)
        s.stem((stake - (0, 0, 3), stake + (0, 0, high + 3)), (1, 1), "stake", 4)
        bend = [foot + (luck.uniform(-1.5, 1.5), luck.uniform(-1.5, 1.5), high * t) for t in (0, 0.35, 0.7, 1)]
        bend[0] = foot - (0, 0, 2)
        s.stem(bend, (1.2, 1, 1, 0.7), "stalk", 4)
        ring = foot + (0.5, 0.5, high * 0.62)
        s.stem((ring, ring + (0, 0, 2)), (2.1, 2.1), "brass", 6)
        many = 7 if stage == 2 else 11
        for k, way in enumerate(around(luck, many)):
            up = 0.12 + 0.86 * ((k * 5) % many) / many
            s.leaf(foot + (0, 0, high * up), turned(way, luck.uniform(0.1, 0.5)), luck.uniform(8, 10) if stage == 2 else luck.uniform(9, 12), 8 if stage == 2 else 9, "tomato_leaf", 1.3)
        for k, way in enumerate(around(luck, 4 if stage == 2 else 6)):
            out, z = turned(way) * luck.uniform(4.5, 6), high * (0.35 + 0.5 * ((k * 2) % 5) / 5)
            if stage == 2:
                if k % 2:
                    s.ball(foot + out + (0, 0, z), 1.5, "tomato_green")
                else:
                    s.ball(foot + out + (0, 0, z + 3), (1.6, 1.6, 1), "bloom")
            else:
                s.ball(foot + out + (0, 0, z), luck.choice((2.5, 2.8, 3.0)), "tomato" if k else "tomato_green")


@crop("Glowcap", 0.06)
def glowcap(s, stage, luck):
    if stage == 1:
        # Threads of spawn and the first buttons.
        for x, y in ((-10, -9), (-2, -3), (8, -11), (-9, 7), (3, 6), (11, 2), (4, 13)):
            at = vec(x + luck.randint(-1, 1), y + luck.randint(-1, 1), 0)
            s.ball(at + (0, 0, 1), (luck.choice((1.6, 2.2)),) * 2 + (1.6,), "spawn")
        return
    places = ((-8, -8, 10), (7, -5, 13), (-4, 8, 12), (9, 9, 8)) if stage == 2 else ((-7, -6, 22), (8, -8, 15), (6, 7, 18), (-9, 9, 12), (0, -12, 7), (-13, 0, 6))
    for x, y, high in places:
        foot = vec(x + luck.randint(-1, 1), y + luck.randint(-1, 1), 0)
        high += luck.randint(-1, 1)
        top = foot + turned(luck.random() * 6.28) * (high * 0.1) + (0, 0, high)
        if stage == 2:
            # Closed yet, like a finger with a hood.
            s.stem((foot - (0, 0, 2), foot + (0, 0, high * 0.4), top), (1.6, 1.2, 1.2), "stem", 5)
            s.ball(top, (2.6, 2.6, 3.6), "cap")
            continue
        s.stem((foot - (0, 0, 2), foot + (0, 0, high * 0.25), top - (0, 0, high * 0.3), top + (0, 0, 1)), (high * 0.13 + 0.6, high * 0.08 + 0.5, high * 0.07 + 0.5, high * 0.07 + 0.5), "stem", 6)
        s.dome(top, 2.5 + high * 0.27, 2 + high * 0.2, "cap", "gills", 8 if high > 14 else 6)
    for _ in range(4):
        s.ball((luck.randint(-13, 13), luck.randint(-13, 13), 1), 1.5, "spawn")


def moon_blade(s, foot, way, high, reach, wide, drop=0):
    """A silver blade that rises, bends over like a crescent and hangs its tip, with a drop of light on it."""
    flat = vec(math.cos(way), math.sin(way), 0)
    side = vec(-flat[1], flat[0], 0)
    line = [foot + flat * reach * out + (0, 0, high * up) for out, up in ((0, 0), (0.22, 0.62), (0.58, 1.0), (1.0, 0.72))]
    line[0] = foot - (0, 0, 1)
    widths, run = (wide * 0.35, wide * 0.5, wide * 0.5, wide * 0.1), 0.0
    for i in range(3):
        a, b, long = line[i], line[i + 1], np.linalg.norm(line[i + 1] - line[i])
        v, light = (run % 8, run % 8 + min(8, long)), 0.75 + 0.25 * i / 2
        s.face((a + side * widths[i], a - side * widths[i], b - side * widths[i + 1], b + side * widths[i + 1]), ((0, v[0]), (wide, v[0]), (wide, v[1]), (0, v[1])), "moon_blade", 0.45, light)
        run += long
    if drop:
        s.ball(line[3] - (0, 0, drop), (drop * 0.8, drop * 0.8, drop * 1.3), "moon_drop")


@crop("MoonGrass", 0.5)
def moongrass(s, stage, luck):
    if stage == 1:
        for row in ROWS:
            for x in (-10, 0, 10) if row in ROWS[::2] else (-5, 6):
                foot = vec(x + luck.randint(-1, 1), row, 0)
                for way in around(luck, 3):
                    moon_blade(s, foot, way, luck.uniform(4, 6), luck.uniform(2.5, 4), 2)
        return
    tufts = ((-9, -9), (8, -10), (0, 0), (-9, 9), (10, 8)) if stage == 2 else ((-9, -8), (9, -9), (1, 1), (-8, 10), (10, 9))
    for n, (x, y) in enumerate(tufts):
        foot = vec(x + luck.randint(-1, 1), y + luck.randint(-1, 1), 0)
        many, tall = (6, 12) if stage == 2 else (8, 21 if n == 2 else 18)
        for k, way in enumerate(around(luck, many)):
            high = tall * luck.uniform(0.7, 1.05)
            moon_blade(s, foot, way, high, high * luck.uniform(0.4, 0.55), 3 if stage == 2 else 4, 1.5 if stage == 3 and k % 4 == 0 else 0)
        # In the middle stands a stalk; on the ripe one a small moon has opened.
        top = foot + turned(luck.random() * 6.28) * 1.5 + (0, 0, tall * (0.9 if stage == 2 else 1.3))
        s.stem((foot - (0, 0, 2), top), (0.9, 0.6), "moon_stalk", 3)
        if stage == 2:
            s.ball(top, (1.1, 1.1, 2), "moon_blade")
        else:
            crescent(s, top + (0, 0, 2.5), luck.random() * 6.28, 3.4)


def crescent(s, middle, way, size):
    """A flat sickle with two faces and an edge, its horns to one side."""
    flat = vec(math.cos(way), math.sin(way), 0)
    thick = vec(-flat[1], flat[0], 0) * max(0.5, size * 0.16)
    outer, inner = [], []
    for k in range(6):
        t = math.radians(-215 + 50 * k)
        outer.append(middle + flat * math.cos(t) * size + (0, 0, math.sin(t) * size))
        inner.append(middle + flat * (math.cos(t) * size * 0.78) + (0, 0, math.sin(t) * size * 0.5 + size * 0.28))
    inner[0], inner[-1] = outer[0], outer[-1]
    for k in range(5):
        for half, turn in ((thick, 1), (-thick, -1)):
            face = [outer[k] + half, outer[k + 1] + half, inner[k + 1] + half, inner[k] + half]
            s.flat(face[::-turn], "moon_drop")
        s.flat([outer[k] + thick, outer[k] - thick, outer[k + 1] - thick, outer[k + 1] + thick], "moon_drop")
