"""What grows wild and is no tree: bushes, the same bushes with berries, and mushrooms of the dark.

Needs no Blender. Bushes follow the rule of the trees (tree_maker.py) in small: stems out of one root, a faceted clump of leaves on each, sprigs that
break the outline. A bush with berries is the very same bush and something red on it, so nothing jumps when they are picked. Mushrooms are made like
the crops (crop_maker.py). All of them share the picture T_Wild, 256 x 256 at 32 pixels to the metre:

    y 256 +-----------------+
          | mushrooms, in   |
          | places of 16x16 |
      128 +--------+--------+
          | bush,  |        |   the bush has the picture of a tree: see tree_paint.py
          | 128x128|        |
        0 +--------+--------+
"""
import math
import random

import numpy as np

import crop_maker
import tree_paint
from tree_kinds import Kind
from tree_maker import DEEP, GOLDEN, LEAVES, SPHERES, FRUIT, Limb, Skin, Tree, unit, vec

SIZE, LOOKS, CROWN = 256, 6, (0, 160)
# Triangles at most: a bush, one full of berries, mushrooms; and what stands far away.
LIMITS = {"Bush": 1000, "BerryBush": 1500, "Mushroom": 400, "Bush_Far": 160, "BerryBush_Far": 260}

BUSH = Kind("Bush", "Куст", tall=(0.7, 1.05), wide=(0.85, 1.38), trunk=(0.3, 0.4), thick=(0.05, 0.06), crown="bush", ball=(0.19, 0.25), flat=0.86, leaf="round",
            leaves=("#28471b", "#3f6c27", "#5a9235", "#7db348", "#b0d96a"), accent=("#5c0c14", "#a31623", "#d8324a", "#ff8a8e"), moss=0.2)


class Picture(crop_maker.Picture):
    def __init__(self):
        self.colour, self.glow = np.zeros((SIZE, SIZE, 4)), np.zeros((SIZE, SIZE, 3))
        bush = tree_paint.Picture(BUSH)
        self.colour[:128, :128] = bush.colour
        # Sprigs of a tree are larger than these. The middle of one is cut to a ragged tuft, or it would be a square of leaves.
        rng = np.random.default_rng(5)
        for cell in range(2):
            x0, y0 = tree_paint.SPRIGS[0] + 32 * cell, tree_paint.SPRIGS[1]
            petals, turn = 5 + cell, rng.random() * 6.28
            for y in range(32):
                for x in range(32):
                    dx, dy = x - 15.5, y - 15.5
                    if math.hypot(dx, dy) > 4.6 + 2.4 * math.cos(petals * math.atan2(dy, dx) + turn) + rng.random() * 0.8:
                        self.colour[y0 + y, x0 + x, 3] = 0
        # The lower half belongs to the bush: 8 rows of 16 places.
        self.at = {("bush", i): None for i in range(128)}
        self.crown()
        self.place("lip", "4f9ea6 7cc8c6 b4ece0", glow=0.12, drawn=lambda x, y: 0.5)
        self.place("gills", "2c6d70 5cb8b0 a4f0dc", glow=0.55, drawn=lambda x, y: 0.85 if x % 3 == 0 else 0.3)
        self.place("stem", "85775f a8997c c9bc9c e2d8bd", drawn=lambda x, y: 0.3 + 0.4 * (x % 4 in (1, 2)), rough=0.5)
        self.place("skirt", "a89a7c d2c6a6 f2ead2", drawn=lambda x, y: 0.75 if x % 3 else 0.2)

    def crown(self):
        """The cap from above, 32 x 32 pixels at CROWN: round pale spots that glow on a dusky skin, lighter to the rim."""
        rng, tones = np.random.default_rng(41), crop_maker.rgb("1b4751 25606b 347a84 4a969d c4f5e8 e8fff8")
        spots = ((15, 18, 1.9), (20.5, 13.5, 1.6), (12, 12.5, 1.5), (17, 8, 1.3), (22.5, 20.5, 1.7), (9, 19.5, 1.6), (16, 25, 1.7), (26.5, 14.5, 1.2), (5.5, 14.5, 1.2), (9.5, 6.5, 1.3), (23.5, 7, 1.2), (24, 26.5, 1.1), (8.5, 26, 1.1))
        x0, y0 = CROWN
        for y in range(32):
            for x in range(32):
                away = min(math.hypot(x + 0.5 - a, y + 0.5 - b) - r for a, b, r in spots)
                tone = (5 if away < -0.9 else 4) if away < 0 else 0 if away < 0.6 else int(min(3, max(0, 0.9 + math.hypot(x - 15.5, y - 15.5) / 9 + rng.random() * 1.1)))
                self.colour[y0 + y, x0 + x] = (*tones[tone], 1)
                self.glow[y0 + y, x0 + x] = tones[tone] * (0.8 if tone > 3 else 0)


class Bush(Tree):
    """A bush and, on the same leaves, its berries: two skins. And both again, rough, for who is far away."""
    def __init__(self, seed):
        k = self.kind = BUSH
        self.luck, self.seed, self.spray = random.Random(f"Bush {seed}"), seed, 14
        self.upper, self.berries, self.stump = Skin(), Skin(), Skin()
        self.base, self.trunk = 0.1, None
        turn, balls, stems = self.luck.random() * 6.28, [], []
        many = self.luck.randint(5, 6)
        for i in range(many + 1):
            turn += GOLDEN + self.luck.uniform(-0.25, 0.25)
            top = i == many
            far, high = (self.luck.uniform(0, 0.06), self.draw((0.44, 0.54))) if top else (self.luck.uniform(0.15, 0.24), self.luck.uniform(0.2, 0.38))
            out = vec(math.cos(turn), math.sin(turn), 0)
            foot, end = out * self.luck.uniform(0.02, 0.07), out * far + (0, 0, high)
            stems.append(Limb([foot - (0, 0, DEEP), foot + out * far * 0.35 + (0, 0, high * 0.45), end], [0.05, 0.042, 0.03]))
            balls.append((end, self.draw(k.ball) * (1.05 if top else 1)))
        self.balls = [(c, w, w * k.flat * self.luck.uniform(0.92, 1.08)) for c, w in balls]
        self.measure(0.0, max(c[2] + h for c, _, h in self.balls), vec(0, 0, 0.35), 0.5)
        for stem in stems:
            self.bark(self.upper, stem, 5, v=self.luck.randrange(64), light=lambda p: 0.6)
        points, faces = SPHERES[True]
        clumps = []
        for centre, wide, high in self.balls:
            spin = self.luck.random() * 6.28
            c, s = math.cos(spin), math.sin(spin)
            clumps.append([self.above(centre + vec((p[0] * c - p[1] * s) * wide, (p[0] * s + p[1] * c) * wide, p[2] * high * (1 if p[2] > 0 else 0.8)) * self.luck.uniform(0.92, 1.09)) for p in points])
        spots = []
        for n, placed in enumerate(clumps):
            centre = self.balls[n][0]
            for f in faces:
                corners = [placed[i] for i in f]
                if self.hidden(n, corners):
                    continue
                normal = unit(np.cross(corners[1] - corners[0], corners[2] - corners[0]))
                self.patch(self.upper, corners, LEAVES, self.leaf_wind, self.leaf_light(normal))
                middle = sum(corners) / 3
                if self.hidden(n, [middle]):
                    continue
                if normal[2] > -0.6 and self.luck.random() < 0.2:
                    self.sprig(middle, normal)
                elif -0.55 < normal[2] < 0.8 and middle[2] > 0.2:
                    spots.append((middle, normal))
        # Berries hang in bunches of two or three, all around and not side by side.
        self.luck.shuffle(spots)
        bunches = []
        for spot, normal in spots:
            if len(bunches) < 11 and all(np.linalg.norm(spot - other) > 0.2 for other, _ in bunches):
                bunches.append((spot, normal))
        for spot, normal in bunches:
            side = unit(np.cross(normal, vec(0, 0, 1)) + (1e-6, 0, 0))
            for dx, dz in ((-0.045, 0.02), (0.045, 0.0), (0, -0.065))[:self.luck.choice((2, 3, 3))]:
                self.berry(self.berries, spot + normal * 0.06 + side * dx + (0, 0, dz), 0.054)
        self.far, self.far_berries = Skin(), Skin()
        points, faces = SPHERES[False]
        for n, placed in enumerate(clumps):
            # The first twelve corners of the fine sphere are those of the rough one. Without sprigs it must be a little larger.
            placed = [self.above(self.balls[n][0] + (p - self.balls[n][0]) * 1.14) for p in placed[:12]]
            for f in faces:
                corners = [placed[i] for i in f]
                if not self.hidden(n, corners):
                    self.patch(self.far, corners, LEAVES, self.leaf_wind, self.leaf_light(unit(np.cross(corners[1] - corners[0], corners[2] - corners[0]))))
        for spot, normal in bunches:
            self.berry(self.far_berries, spot + normal * 0.07, 0.075, True)

    def above(self, p):
        """Leaves may lie on the ground, but not in it."""
        return vec(p[0], p[1], max(p[2], 1 / 32))

    def berry(self, skin, centre, size, rough=False):
        points, faces = SPHERES[False]
        if rough:
            points, faces = np.array([(1, 0, 0), (0, 1, 0), (-1, 0, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)], float), [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (1, 0, 5), (2, 1, 5), (3, 2, 5), (0, 3, 5)]
        for f in faces:
            corners = [centre + points[i] * size for i in f]
            self.patch(skin, corners, FRUIT, self.leaf_wind(centre), 0.8 + 0.2 * max(0, unit(np.cross(corners[1] - corners[0], corners[2] - corners[0]))[2]), 0.0)

    def parts(self, skin):
        """Corners in voxels, faces, places on the shared picture, colours."""
        return skin.corners, skin.faces, [(u / 2, v / 2) for u, v in skin.uvs], skin.colours


def joined(*parts):
    corners, faces, uvs, colours = [], [], [], []
    for c, f, u, k in parts:
        faces += [tuple(i + len(corners) for i in face) for face in f]
        corners += c
        uvs += u
        colours += k
    return corners, faces, uvs, colours


def bushes(many=LOOKS):
    """Each within its frame."""
    found = []
    for seed in range(200):
        bush = Bush(seed)
        places = np.array(bush.upper.corners) / 32
        tall, wide = places[:, 2].max(), np.ptp(places[:, :2], 0).max()
        if BUSH.tall[0] <= tall <= BUSH.tall[1] and BUSH.wide[0] <= wide <= BUSH.wide[1] and np.abs(places[:, :2]).max() < 0.72:
            found.append(bush)
        if len(found) == many:
            return found
    raise AssertionError(f"only {len(found)} bushes fit into their frame")


# ------------------------------------------------------------------------------------------------- mushrooms
def crown(s, points, uvs):
    """A face of a cap with its piece of the picture at CROWN."""
    first = len(s.faces)
    s.face(points, [(0, 0)] * len(points), "stem", 0.0, 1.0)
    # Which corners were kept: a fan from the first one, as in Shape.face.
    at = {s.at[tuple(int(round(c)) for c in p)]: uv for p, uv in zip(points, uvs)}
    s.uvs[first * 3:] = [((CROWN[0] + min(31.9, max(0.1, at[k][0]))) / SIZE, (CROWN[1] + min(31.9, max(0.1, at[k][1]))) / SIZE) for f in s.faces[first:] for k in f]


def cap(s, middle, radius, high, sides):
    """A broad cap: a low hump, a shoulder, a lip that is turned down, and gills that glow below."""
    m, turn = np.array(middle, float), s.luck.random() * 6.28
    ring = [vec(math.cos(turn + 6.283 * i / sides), math.sin(turn + 6.283 * i / sides), 0) * s.luck.uniform(0.94, 1.06) for i in range(sides)]
    tilt = vec(s.luck.uniform(-1, 1), s.luck.uniform(-1, 1), 0) * 0.12
    at = lambda r, part, z: m + r * radius * part + (0, 0, z + (r @ tilt) * radius * part)
    # The picture is laid over it from the middle, as far out as the way down the cap is long.
    profile = ((0.0, high * 1.1), (0.42, high), (0.82, high * 0.62), (1.0, high * 0.16))
    run, spin = [0.0], s.luck.random() * 6.28
    c, z = math.cos(spin), math.sin(spin)
    for (a, za), (b, zb) in zip(profile, profile[1:]):
        run.append(run[-1] + math.hypot((b - a) * radius, zb - za))

    for i in range(sides):
        a, b = ring[i], ring[(i + 1) % sides]
        levels = [[at(r, part, up) for r in (a, b)] for part, up in ((0.42, high), (0.82, high * 0.62), (1.0, high * 0.16), (0.92, -high * 0.14))]
        on = [[vec(16, 16, 0) + vec(r[0] * c - r[1] * z, r[0] * z + r[1] * c, 0) / np.linalg.norm(r) * far for r in (a, b)] for far in run[1:]]
        crown(s, (m + (0, 0, high * 1.1), *levels[0]), (vec(16, 16), *on[0]))
        for upper, lower, u, l in zip(levels, levels[1:3], on, on[1:]):
            crown(s, (upper[0], lower[0], lower[1], upper[1]), (u[0], l[0], l[1], u[1]))
        s.flat((levels[2][0], levels[3][0], levels[3][1], levels[2][1]), "lip")
        s.flat((m + (0, 0, high * 0.22), levels[3][1], levels[3][0]), "gills")


def mushroom(seed, picture):
    """A large one, a middling one and two that have just come, out of one foot."""
    luck = random.Random(f"Mushroom {seed}")
    s = crop_maker.Shape(picture, luck, 0.04)
    turn = luck.random() * 6.28
    for n, (away, high, radius, sides) in enumerate(((2.5, luck.uniform(13, 16), luck.uniform(7.6, 9), 10), (8, luck.uniform(7.5, 9.5), luck.uniform(5, 6), 7), (8.5, luck.uniform(4, 5.5), luck.uniform(3.2, 4), 6), (11, luck.uniform(2.5, 3.5), luck.uniform(2.2, 2.8), 5))):
        way = turn + n * 1.7 + luck.uniform(-0.3, 0.3)
        out = vec(math.cos(way), math.sin(way), 0)
        foot, top = out * away, out * (away + high * 0.14) + (0, 0, high)
        thick = radius * 0.24 + 0.4
        s.stem((foot - (0, 0, 2), foot + (0, 0, high * 0.22), top + (0, 0, 0.5)), (thick * 1.5, thick * 1.1, thick * 0.85), "stem", 6 if n == 0 else 5)
        if n == 0:
            # What is left of the veil it broke through.
            belt = foot + (top - foot) * 0.68
            s.stem((belt, belt + (0, 0, 2)), (thick + 1.7, thick * 0.9), "skirt", 6)
        cap(s, top, radius, radius * 0.56, sides)
    return s


def mushrooms(picture, many=LOOKS):
    return [mushroom(seed, picture) for seed in range(many)]


def check(name, parts):
    """The self-test: nothing is written if one of these does not hold."""
    for i, (corners, faces, uvs, colours) in enumerate(parts):
        what, places = f"{name} {i + 1}", np.array(corners, float)
        assert 0 < len(faces) <= LIMITS[name], f"{what}: {len(faces)} triangles"
        assert np.abs(places - np.round(places)).max() < 1e-4, f"{what}: a corner is off the grid"
        assert np.abs(places[:, :2]).max() <= 23 and places[:, 2].max() <= 34, f"{what}: leaves its frame"
        assert len(uvs) == len(colours) == 3 * len(faces) and 0 <= np.min(uvs) and np.max(uvs) <= 1, f"{what}: its picture lies wrong"
        if name.endswith("_Far"):
            continue
        assert places[:, 2].min() < 0, f"{what}: does not reach into the ground"
        # A pixel is as large as a voxel, give or take what the grid pulls.
        f, u = np.array(faces), np.array(uvs).reshape(-1, 3, 2) * SIZE
        area = np.linalg.norm(np.cross(places[f[:, 1]] - places[f[:, 0]], places[f[:, 2]] - places[f[:, 0]]), axis=1).sum()
        drawn = np.abs((u[:, 1, 0] - u[:, 0, 0]) * (u[:, 2, 1] - u[:, 0, 1]) - (u[:, 2, 0] - u[:, 0, 0]) * (u[:, 1, 1] - u[:, 0, 1])).sum()
        assert 0.8 < drawn / area < 1.2, f"{what}: pixels of the wrong size, {drawn / area:.2f}"
