"""The picture of a kind of tree: 128x128 pixels at 32 to the metre, and a second one with what glows.

    y 128 +--------+--------+
          |        | leaves |   bark goes round the trunk (x) and runs on up it without an end (y)
       64 |  bark  +--------+   leaves are seamless; sprigs and strands have holes
          |        | sprigs |
       32 |        +----+-+-+
          |        |cut |b|r|   cut: a quarter of the rings, b: brass, r: resin below, fruit above
        0 +--------+----+-+-+
"""
import math
import random

import numpy as np

SIZE = 128
BARK, LEAVES, SPRIGS, CUT, BRASS, RESIN, FRUIT = (0, 0, 64, 128), (64, 64, 64, 64), (64, 32, 64, 32), (64, 0, 32, 32), (96, 0, 16, 32), (112, 0, 16, 16), (112, 16, 16, 16)


def rgb(text):
    return np.array([int(text[i:i + 2], 16) / 255 for i in (1, 3, 5)])


def noise(rng, high, wide, step_y, step_x):
    """Soft noise that goes round at all sides."""
    rows, columns = max(1, high // step_y), max(1, wide // step_x)
    grid = rng.random((rows, columns))
    y, x = np.arange(high) * rows / high, np.arange(wide) * columns / wide
    y0, x0 = y.astype(int), x.astype(int)
    fy, fx = (y - y0)[:, None], (x - x0)[None, :]
    fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
    a, b = grid[np.ix_(y0, x0)], grid[np.ix_(y0, (x0 + 1) % columns)]
    c, d = grid[np.ix_((y0 + 1) % rows, x0)], grid[np.ix_((y0 + 1) % rows, (x0 + 1) % columns)]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


class Picture:
    def __init__(self, kind):
        self.kind, self.rng, self.luck = kind, np.random.default_rng(sum(map(ord, kind.name)) * 97), random.Random(kind.name)
        self.colour, self.glow = np.zeros((SIZE, SIZE, 4)), np.zeros((SIZE, SIZE, 3))
        self.put(BARK, self.bark())
        self.put(LEAVES, self.foliage())
        self.put(SPRIGS, self.sprigs())
        self.put(CUT, self.cut())
        self.put(BRASS, self.brass())
        self.resin()
        self.fruit()

    def put(self, place, picture):
        x, y, wide, high = place
        if picture.shape[2] == 3:
            picture = np.dstack([picture, np.ones((high, wide))])
        self.colour[y:y + high, x:x + wide] = np.clip(picture, 0, 1)

    def tones(self, level, colours):
        """Few clear tones instead of a blur."""
        found = np.array([rgb(c) for c in colours])
        return found[np.clip((level * len(found)).astype(int), 0, len(found) - 1)]

    # ---- Bark
    def bark(self):
        k, rng, wide, high = self.kind, self.rng, 64, 128
        x, y = np.meshgrid(np.arange(wide), np.arange(high))
        fine = rng.random((high, wide))
        glow = np.zeros((high, wide))
        if k.bark in ("furrows", "strips"):
            # Ridges that run up the trunk, part and meet again.
            every = 8 if k.bark == "furrows" else 6.4
            drift = (noise(rng, high, wide, 16, 16) - 0.5) * (9 if k.bark == "furrows" else 4)
            across = ((x + drift) / every) % 1
            ridge = 1 - np.abs(across * 2 - 1)
            level = 0.12 + 0.62 * np.clip(ridge * 1.7, 0, 1) + 0.16 * (across < 0.5) + 0.3 * (noise(rng, high, wide, 8, 4) - 0.5) + 0.12 * (fine - 0.5)
            row = np.floor((x + drift) / every).astype(int) % 8
            cracks = rng.integers(0, 128, (8, 9 if k.bark == "furrows" else 4))
            for r in range(8):
                for at in cracks[r]:
                    level[(row == r) & (np.abs((y - at + 64) % 128 - 64 + ((x * 3) % 5 - 2) * 0.4) < 0.9)] -= 0.34
                    level[(row == r) & ((y - at) % 128 == 127)] += 0.1
            crack = ridge < 0.16
            glow = crack * np.clip(noise(rng, high, wide, 32, 16) * 2.6 - 1.25, 0, 1)
        elif k.bark == "plates":
            level = self.scales(wide, high, 7, 10) + 0.12 * (fine - 0.5)
        elif k.bark == "birch":
            level = 0.74 + 0.3 * (noise(rng, high, wide, 4, 16) - 0.5) + 0.14 * (fine - 0.5)
            level = np.clip(level, 0.42, 0.99)
            for _ in range(46):
                # Short dark dashes, thicker in the middle.
                cx, cy, long = rng.integers(0, wide), rng.integers(0, high), rng.integers(3, 10)
                for i in range(long):
                    level[cy, (cx + i) % wide] = 0.05
                    if 0.25 < i / long < 0.7 and long > 5:
                        level[(cy + 1) % high, (cx + i) % wide] = 0.05
                    if level[(cy - 1) % high, (cx + i) % wide] > 0.3:
                        level[(cy - 1) % high, (cx + i) % wide] = 0.3
            for _ in range(5):
                # The eyes that fallen boughs have left.
                cx, cy = rng.integers(0, wide), rng.integers(0, high)
                for dy in range(-3, 4):
                    for dx in range(-5, 6):
                        d = math.hypot(dx / 5, (dy + abs(dx) * 0.35) / 2.6)
                        if d < 1:
                            level[(cy + dy) % high, (cx + dx) % wide] = 0.05 if d < 0.75 else 0.3
            foot = np.clip(1 - y / 26, 0, 1) * (0.5 * noise(rng, high, wide, 4, 2) + 0.3 * fine + 0.35)
            level = np.where(foot > 0.45, 0.05 + 0.25 * fine, level)
        elif k.bark == "bands":
            level = 0.45 + 0.5 * (noise(rng, high, wide, 2, 16) - 0.5) + 0.25 * (noise(rng, high, wide, 16, 8) - 0.5) + 0.1 * (fine - 0.5)
            for _ in range(60):
                cx, cy, long = rng.integers(0, wide), rng.integers(0, high), rng.integers(3, 8)
                for i in range(long):
                    level[cy, (cx + i) % wide] = 0.9
                    level[(cy - 1) % high, (cx + i) % wide] = 0.1
        elif k.bark == "rings":
            # What old leaves have left: a rough step all around, every eight pixels.
            step = (y + np.round(2 * np.sin(x * 2 * np.pi / 32))) % 8
            level = 0.18 + step * 0.095 + 0.25 * (noise(rng, high, wide, 8, 2) - 0.5) + 0.12 * (fine - 0.5)
            level[step == 0] = 0.04
        elif k.bark == "ribs":
            level = 0.5 + 0.22 * (noise(rng, high, wide, 16, 8) - 0.5) + 0.16 * (fine - 0.5)
        elif k.bark == "cane":
            step = y % 16
            level = 0.55 + 0.25 * (noise(rng, high, wide, 32, 2) - 0.5) + 0.08 * (fine - 0.5)
            level[step == 0], level[step == 1], level[step == 15] = 0.05, 0.95, 0.35
        picture = self.tones(np.clip(level, 0, 0.999), k.barks)
        picture *= (1 + 0.07 * (fine - 0.5))[..., None]
        if k.bark == "ribs":
            # Spines in tufts.
            for cy in range(3, high, 8):
                for cx in range(2, wide, 5):
                    picture[cy, cx] = rgb("#f4ecc8")
                    picture[cy, (cx + 1) % wide] = rgb("#c9b98a")
                    picture[cy - 1, cx] *= 0.5
        if k.moss > 0:
            # Moss climbs from the ground and sits in patches higher up.
            patch = noise(rng, high, wide, 8, 8) * 0.7 + noise(rng, high, wide, 4, 4) * 0.3
            need = 0.98 - k.moss * (0.16 + 0.42 * np.clip(1 - np.minimum(y, high - y) / 34, 0, 1))
            green = patch > need
            edge = green & ~np.roll(green, 1, 0)
            tone = np.clip(0.3 + 0.5 * fine + 0.2 * (patch - need) * 4, 0, 0.999)
            picture[green] = self.tones(tone, ("#1e3310", "#34551a", "#557d24", "#80a836"))[green]
            picture[edge] *= 0.55
        if k.ember > 0:
            hot = glow > 0.02
            fire = np.array([1.0, 0.36, 0.06]) * glow[..., None] + np.array([0, 0.4, 0.12]) * (glow[..., None] ** 2)
            picture[hot] = np.maximum(picture, fire * 0.9)[hot]
            self.glow[:high, :wide] = fire * k.ember
        return picture

    def scales(self, wide, high, across, along):
        """Plates of bark between dark cracks."""
        rng = self.rng
        points = [((i + rng.random() * 0.8) * across, (j + rng.random() * 0.8 + 0.5 * (i % 2)) * along) for i in range(round(wide / across)) for j in range(round(high / along))]
        sx, sy = wide / (round(wide / across) * across), high / (round(high / along) * along)
        x, y = np.meshgrid(np.arange(wide), np.arange(high))
        first, second, tone = np.full((high, wide), 1e9), np.full((high, wide), 1e9), np.zeros((high, wide))
        up = np.zeros((high, wide))
        for px, py in points:
            dx, dy = (x - px * sx + wide / 2) % wide - wide / 2, (y - py * sy + high / 2) % high - high / 2
            d = np.hypot(dx / across, dy / along)
            nearer = d < first
            second = np.where(nearer, first, np.minimum(second, d))
            tone, up = np.where(nearer, rng.random(), tone), np.where(nearer, dy / along, up)
            first = np.minimum(first, d)
        gap = second - first
        return np.where(gap < 0.13, 0.05, 0.4 + 0.3 * (tone - 0.5) + 0.35 * np.clip(up, -0.5, 0.6) + 0.1)

    # ---- Leaves
    def leaf(self, put, x, y, tone, way):
        """One small leaf: lit where it points up, dark at its foot."""
        luck, k = self.luck, self.kind
        last = len(k.leaves) - 1
        t = lambda d: max(0, min(last, tone + d))
        if k.leaf == "round":
            for dx, dy, d in ((0, 0, 0), (1, 0, 0), (0, 1, 1), (1, 1, 1), (-1, 0, -1), (0, -1, -1), (2, 1, 0) if way else (-1, 1, 0)):
                put(x + dx, y + dy, t(d))
        elif k.leaf == "small":
            for dx, dy, d in ((0, 0, 0), (way * 2 - 1, 1, 1), (0, 1, 0)):
                put(x + dx, y + dy, t(d))
        elif k.leaf == "star":
            for dx, dy, d in ((0, 0, 0), (0, 1, 1), (0, 2, 1), (-1, 0, 0), (1, 0, 0), (-2, 1, 1), (2, 1, 1), (0, -1, -1), (-1, -1, -1) if way else (1, -1, -1)):
                put(x + dx, y + dy, t(d))
        elif k.leaf == "bloom":
            for dx, dy, d in ((0, 1, 1), (1, 0, 0), (-1, 0, 1), (0, -1, 0)):
                put(x + dx, y + dy, t(d))
            put(x, y, last if tone < last - 1 else 1)
        elif k.leaf == "long":
            for i in range(luck.randint(4, 6)):
                put(x + (i // 2) * (1 if way else -1), y - i, t(1 if i < 2 else 0 if i < 4 else -1))
        elif k.leaf in ("needles", "frond"):
            for i in range(luck.randint(3, 5)):
                put(x + (i + 1) // 2 * (1 if way else -1), y - i, t(1 if i == 0 else 0))

    def foliage(self):
        """Leaf over leaf: deep shadow, then darker ones, then the lit ones in bunches."""
        k, luck, rng = self.kind, self.luck, self.rng
        level = np.zeros((64, 64), int)
        last = len(k.leaves) - 1
        bunch = noise(rng, 64, 64, 16, 16) * 0.65 + noise(rng, 64, 64, 8, 8) * 0.35
        many = {"small": 1500, "bloom": 1000, "star": 560, "long": 700, "needles": 900, "frond": 700}.get(k.leaf, 760)

        def put(x, y, tone):
            level[y % 64, x % 64] = tone
        for i in range(many):
            part = i / many
            x, y = luck.randrange(64), luck.randrange(64)
            thick = bunch[y, x]
            if part > 0.45 and thick < 0.42 + 0.14 * part:
                continue
            tone = 1 + (luck.random() < (0.35 if part < 0.3 else 0.65)) + (part > 0.6) * (thick > 0.56) + (part > 0.85) * (luck.random() < 0.3)
            # A little shade under every leaf keeps them apart.
            put(x, y - 2, max(0, level[(y - 2) % 64, x] - 1))
            put(x + 1, y - 2, max(0, level[(y - 2) % 64, (x + 1) % 64] - 1))
            self.leaf(put, x, y, min(last - 1, tone), luck.random() < 0.5)
        picture = np.array([rgb(c) for c in k.leaves])[level] * (1 + 0.1 * (rng.random((64, 64)) - 0.5))[..., None]
        if k.accent and k.leaf == "needles":
            # Snow lies on the bunches, in clumps.
            snow = noise(rng, 64, 64, 8, 8) * 0.6 + noise(rng, 64, 64, 16, 16) * 0.4
            lies = snow > 0.44
            tone = np.clip((snow - 0.44) * 5 + 0.25 * rng.random((64, 64)), 0, 0.999)
            picture[lies] = self.tones(tone, k.accent)[lies]
            picture[~lies & np.roll(lies, -1, 0)] *= 0.55
        return picture

    def sprigs(self):
        """Two sprigs, or a sprig and strands that hang down; holes in between."""
        k, luck = self.kind, self.luck
        level = np.full((32, 64), -1)

        def inside(x0, x1):
            def put(x, y, tone):
                if x0 <= x < x1 and 0 <= y < 32:
                    level[y, x] = tone
            return put
        if k.leaf == "frond":
            # Two halves of a frond, one above the other: the rib below, leaflets to the end of the leaf (x).
            for half in range(2):
                for x in range(0, 64):
                    long = 13 * math.sin(min(1.0, (x + 5) / 24) * math.pi / 2) * (1 - (x / 64) ** 3.5) + 1.5
                    for i in range(int(long)):
                        px, tone = x + i * 2 // 3, 3 if (x % 4) == 1 else 2 if (x % 4) == 2 else 1
                        if x % 4 == 3 or px >= 64:
                            continue
                        level[half * 16 + 1 + i, px] = min(4, tone + (i > long * 0.6))
                level[half * 16, :] = 4
                level[half * 16 + 1, ::2] = 2
        else:
            for cell in range(2):
                x0 = cell * 32
                put = inside(x0 + 2, x0 + 30)
                if cell and k.hangs:
                    continue
                for i in range(150 if k.leaf in ("small", "bloom") else 84):
                    turn, far = luck.random() * 2 * math.pi, math.sqrt(luck.random()) * (11.5 + 2.5 * math.sin(3 * i)) * (0.36 if k.crown == "arms" else 1)
                    x, y = x0 + 16 + math.cos(turn) * far, 16 + math.sin(turn) * far * 0.85
                    tone = 1 + (i > 30) + (i > 60 and math.sin(turn) > -0.3)
                    self.leaf(put, int(x), int(y), min(len(k.leaves) - 2, tone), luck.random() < 0.5)
            if k.hangs:
                # Four strands, each eight pixels wide.
                for s in range(4, 8):
                    put, x = inside(s * 8, s * 8 + 8), s * 8 + 3
                    for y in range(31, luck.randint(0, 5), -1):
                        put(x + (y // 7 % 2), y, 1)
                        if y % 3 == s % 3:
                            self.leaf(put, x + luck.choice((-1, 1, 2)), y, luck.choice((1, 2, 2, 3)), luck.random() < 0.5)
        colours = np.array([rgb(c) for c in k.leaves])
        picture = np.dstack([colours[np.maximum(level, 0)] * (1 + 0.1 * (self.rng.random((32, 64)) - 0.5))[..., None], (level >= 0).astype(float)])
        # The colour goes on under the holes, so that no dark rim shows.
        picture[level < 0, :3] = colours[min(1, len(colours) - 1)]
        return picture

    # ---- Small things
    def cut(self):
        x, y = np.meshgrid(np.arange(32) + 0.5, np.arange(32) + 0.5)
        turn = np.arctan2(y, x)
        away = np.hypot(x, y) * (1 + 0.05 * np.sin(turn * 8)) + 0.6 * np.sin(turn * 12)
        fine = self.rng.random((32, 32))
        level = 0.62 + 0.3 * (fine - 0.5)
        level[(away.astype(int) % 3) == 0] = 0.28
        level[away < 1.5] = 0.1
        level[(np.abs(turn - 0.9) < 0.05) & (away > 4)] = 0.05
        return self.tones(np.clip(level, 0, 0.999), self.kind.wood)

    def brass(self):
        """A hoop four pixels high, over and over: lit rim, rivets, a dark lower edge, and green in the corners."""
        tones = [rgb(c) for c in ("#3d2a10", "#7c5a22", "#a87e34", "#d6ac55", "#f7dd94")]
        picture = np.zeros((32, 16, 3))
        for y in range(32):
            for x in range(16):
                row, tone = y % 4, (0, 2, 2, 3)[y % 4]
                if row in (1, 2) and x % 8 in (3, 4):
                    tone = 4 if row == 2 else 1
                if self.luck.random() < 0.12:
                    tone = max(0, tone - 1)
                picture[y, x] = tones[tone]
                if self.luck.random() < 0.06:
                    picture[y, x] = rgb("#4f8a74")
        return picture

    def lump(self, place, colours, glow):
        x0, y0, wide, high = place
        soft = noise(self.rng, high, wide, 4, 4) * 0.75 + self.rng.random((high, wide)) * 0.25
        picture = self.tones(np.clip(soft * 1.1, 0, 0.999), colours)
        self.put(place, picture)
        self.glow[y0:y0 + high, x0:x0 + wide] = picture * glow

    def resin(self):
        self.lump(RESIN, ("#a83a06", "#d9600c", "#f58a1c", "#ffc04e"), 1.0)

    def fruit(self):
        if self.kind.crown in ("fronds", "bush"):
            self.lump(FRUIT, self.kind.accent, 0.0)
        else:
            self.lump(FRUIT, ("#e8891a", "#ffb53a", "#ffdb78", "#fff3c4"), 1.0)
