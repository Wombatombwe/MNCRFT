"""Sculpts the blocks. Usage: sculpt.py OUT_DIR [TILE...]

Nothing here is a pattern: every stone, gem and leaf is a solid with faces of its own. From its height come the relief,
the hollows and the light on the edges, and the colour is laid along its shape as a painter would.
Lengths are in blocks. A natural tile covers two by two blocks, a crafted one a single block.
sculpt.png: colour; alpha is 0 where the surface glows (for the side of grass: where the grass is).
sculpt_relief.png: normal x and y, gloss, height. sculpt_gems.txt: what stands out of a block, as real shapes.
sculpt_plants.png: grass, flowers and what hangs from the blocks.
The numbers of the tiles are those of textures.py, whose pictures stay as they are: the player may choose them."""
import json
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage
from scipy.spatial import ConvexHull, cKDTree

SIZE, FINE, GRID = 512, 2, 8
# Rows of the second sheet, for the numbers from 64 on.
# As high as it is wide: Unity packs no sheet with smaller copies whose sides are not powers of two.
MORE = 8
N = SIZE * FINE
# The relief goes this deep, in blocks. The shader has the same number.
DEEP = 0.14
rng = np.random.default_rng(1)


def rgb(c):
    return np.array([int(c[k:k + 2], 16) for k in (0, 2, 4)], float) / 255


def smooth(a, low, high):
    a = np.clip((a - low) / (high - low), 0, 1)
    return a * a * (3 - 2 * a)


def ramp(value, colours):
    stops, palette = np.linspace(0, 1, len(colours)), np.array([rgb(c) for c in colours])
    return np.stack([np.interp(value, stops, palette[:, k]) for k in range(3)], -1)


def mix(a, b, part):
    part = np.asarray(part, float)
    return a + (b - a) * (part[..., None] if part.ndim == 2 else part)


def blur(a, blocks, span, wrap=True):
    return ndimage.gaussian_filter(a, blocks * N / span, mode="grid-wrap" if wrap else "nearest", truncate=3)


def noise(across, down=None, octaves=4, fall=0.5):
    """Joins itself on all sides; 0..1 with a middle of a half."""
    down, total, weight = down or across, np.zeros((N, N)), 0
    for n in range(octaves):
        h, w = min(down << n, N), min(across << n, N)
        grid = np.pad(rng.random((h, w)), 2, mode="wrap")
        y, x = (np.arange(N) + 0.5) * h / N + 1.5, (np.arange(N) + 0.5) * w / N + 1.5

        def axis(p):
            i = p.astype(int)
            f = p - i
            return i, f * f * (3 - 2 * f)
        (i, f), (k, g) = axis(y), axis(x)
        rows = grid[:, k] * (1 - g) + grid[:, k + 1] * g
        total += fall ** n * (rows[i] * (1 - f[:, None]) + rows[i + 1] * f[:, None])
        weight += fall ** n
    return np.clip((total / weight - 0.5) * (1 + 0.25 * octaves) + 0.5, 0, 1)


class Sheet:
    def __init__(self, span=2, height=0.0, colour="808080"):
        self.span = span
        y, x = np.mgrid[0:N, 0:N]
        self.u, self.v = (x + 0.5) * span / N, span - (y + 0.5) * span / N
        self.h = np.zeros((N, N)) + height
        self.colour = np.broadcast_to(rgb(colour) if isinstance(colour, str) else colour, (N, N, 3)).copy()
        self.glow, self.gloss, self.mask = np.zeros((N, N)), np.full((N, N), 0.2), np.zeros((N, N))
        # Where a face has been painted already and only its real height is above the block.
        self.true = np.zeros((N, N))
        self.gems = []

    def soft(self, a, blocks):
        return blur(a, blocks, self.span)


# ---- Stones

class Stones:
    """The plane parted into stones. By cells: every block is whole in itself, with a joint around it."""

    def __init__(self, sheet, count, cells=True, stretch=(1, 1), ring=0, warp=0.0, apart=0.72):
        s, span = sheet, sheet.span
        u, v = s.u, s.v
        self.edge, self.which = np.full((N, N), 9.0), np.zeros((N, N), int)
        self.x, self.y = np.zeros((N, N)), np.zeros((N, N))
        scale = np.array(stretch, float)
        total = 0
        bend_u, bend_v = (noise(4 * span, octaves=2) - 0.5) * 2 * warp, (noise(4 * span, octaves=2) - 0.5) * 2 * warp
        places = [(i, j) for i in range(span) for j in range(span)] if cells else [(0, 0)]
        wide = 1 if cells else span
        for i, j in places:
            m = n = N // span if cells else N
            area = np.s_[N - (j + 1) * m:N - j * m, i * m:(i + 1) * m] if cells else np.s_[:, :]
            lu, lv = u[area] - i, v[area] - j
            border = np.minimum(np.minimum(lu, wide - lu), np.minimum(lv, wide - lv)) if cells else np.full_like(lu, 9.0)
            fade = smooth(border, 0.0, 0.12) if cells else 1.0
            sites, least = [], apart * wide / np.sqrt(count)
            # A frame of stones around the block, and larger ones inside.
            for k in range(ring):
                t = (k + 0.5 + rng.uniform(-0.22, 0.22)) * 4 / ring
                way, a = int(t) % 4, t % 1
                e = 0.095 + rng.uniform(0, 0.02)
                sites.append([(a, e), (1 - e, a), (1 - a, 1 - e), (e, 1 - a)][way])
            tries = 0
            while len(sites) < count + ring and tries < 4000:
                p = rng.random(2) * (wide if not ring else 0.56) + (0.22 if ring else 0)
                tries += 1
                if all(np.hypot(*self.turn((p - q) * scale, wide, cells, scale)) > least * (1 - tries / 5000) for q in np.array(sites).reshape(-1, 2)):
                    sites.append(tuple(p))
            sites = np.array(sites)
            points = np.stack([(lu + bend_u[area] * fade).ravel(), (lv + bend_v[area] * fade).ravel()], -1)
            if cells:
                tree = cKDTree(sites * scale)
                points = np.clip(points, 0, 1)
            else:
                points %= wide
                tree = cKDTree(sites % wide * scale, boxsize=wide * scale)
            k = min(7, len(sites))
            _, near = tree.query(points * scale, k=k, workers=1)
            first = sites[near[:, 0]]
            mine = self.turn((points - first) * scale, wide, cells, scale)
            edge = np.full(len(points), 9.0)
            for other in range(1, k):
                step = self.turn((sites[near[:, other]] - first) * scale, wide, cells, scale)
                size = np.hypot(step[:, 0], step[:, 1]) + 1e-9
                edge = np.minimum(edge, size / 2 - (mine * step).sum(1) / size)
            shape = lu.shape
            self.edge[area] = np.minimum(edge.reshape(shape) / scale.max(), border)
            self.which[area] = near[:, 0].reshape(shape) + total
            self.x[area], self.y[area] = (mine[:, 0] / scale[0]).reshape(shape), (mine[:, 1] / scale[1]).reshape(shape)
            total += len(sites)
        self.count, self.size = total, wide / np.sqrt(count + ring) * 0.5

    @staticmethod
    def turn(step, wide, cells, scale):
        """The short way around when the plane joins itself."""
        if cells:
            return step
        whole = wide * scale
        return step - np.round(step / whole) * whole

    def each(self, low=0.0, high=1.0):
        return rng.uniform(low, high, self.count)[self.which]

    def carve(self, deep=0.07, rise=2.4, low=0.02, tilt=0.12, facets=4, cut=0.55, joint=0.006):
        """Flat tops, broken edges and corners struck off."""
        top = -self.each(0, low) + self.x * self.each(-tilt, tilt) + self.y * self.each(-tilt, tilt)
        h = np.minimum(top, -deep + np.maximum(self.edge - joint, 0) * rise)
        for _ in range(facets):
            turn, slope = self.each(0, 2 * np.pi), self.each(0.25, cut + 0.25)
            along = self.x * np.cos(turn) + self.y * np.sin(turn)
            h = np.minimum(h, top + 0.004 - slope * (along - self.size * self.each(0.35, 1.05)))
        return np.maximum(h, -deep)


def cracks(s, many, long=(0.15, 0.4), wide=0.004, deep=0.02, where=None):
    """Fine lines struck into the stone."""
    lines = []
    for _ in range(many):
        x, y, turn = rng.uniform(0, s.span), rng.uniform(0, s.span), rng.uniform(0, 2 * np.pi)
        reach, path = rng.uniform(*long), [(x, y)]
        for _ in range(5):
            turn += rng.normal(0, 0.45)
            x, y = x + np.cos(turn) * reach / 5, y + np.sin(turn) * reach / 5
            path.append((x, y))
        lines.append((path, wide * rng.uniform(0.6, 1.3)))
    m = drawn(s, lines)
    if where is not None:
        m = m * where
    s.h -= m * deep
    return m


def drawn(s, lines, taper=True):
    """Lines with a width, as a mask. They run on over the edge of the tile."""
    picture = Image.new("L", (N, N))
    draw, k = ImageDraw.Draw(picture), N / s.span
    for path, wide in lines:
        for a in range(len(path) - 1):
            w = wide * (1 - a / len(path) * 0.7 if taper else 1)
            for ox in (-s.span, 0, s.span):
                for oy in (-s.span, 0, s.span):
                    p = [((x + ox) * k, (s.span - y - oy) * k) for x, y in (path[a], path[a + 1])]
                    if max(p[0][0], p[1][0]) < -20 or min(p[0][0], p[1][0]) > N + 20 or max(p[0][1], p[1][1]) < -20 or min(p[0][1], p[1][1]) > N + 20:
                        continue
                    r = w * k
                    draw.line(p, fill=255, width=max(1, int(2 * r)))
                    for q in p:
                        draw.ellipse([q[0] - r, q[1] - r, q[0] + r, q[1] + r], fill=255)
    return np.asarray(picture, float) / 255


def tubes(s, lines, colours, rise=0.7, tone=0.0):
    """Roots and stalks lying on the block."""
    m = drawn(s, lines) > 0.5
    pad = 64
    big = np.pad(m, pad, mode="wrap")
    away = ndimage.distance_transform_edt(big)[pad:-pad, pad:-pad] * s.span / N
    base = s.soft(s.h, 0.03)
    round_ = np.sqrt(np.maximum(away, 0)) * np.sqrt(np.maximum(away.max(), 1e-6)) * rise
    grain = noise(40, octaves=3)
    s.h = np.where(m, base + round_ + 0.004, s.h)
    s.colour = np.where(m[..., None], ramp(np.clip(away / max(away.max(), 1e-6) * 0.7 + grain * 0.4 + tone, 0, 1), colours), s.colour)
    s.gloss = np.where(m, 0.25, s.gloss)
    s.glow = np.where(m, 0, s.glow)
    return m


# ---- Leaves

def leaf(s, x, y, long, wide, turn, at, lift, colours, tone, fold=0.35, veins=0.0, point=0.8, glow=0.0, mask=False, stem=0.0):
    """One leaf: it bulges, has a rib and stands off at its tip. Later ones lie on top."""
    k = N / s.span
    r = int(long * k * 0.62) + 3
    cx, cy = (x + np.cos(turn) * long / 2) * k, (s.span - y - np.sin(turn) * long / 2) * k
    ix, iy = int(cx), int(cy)
    yy, xx = np.mgrid[iy - r:iy + r + 1, ix - r:ix + r + 1]
    dx, dy = (xx + 0.5) / k - x, s.span - (yy + 0.5) / k - y
    a = (dx * np.cos(turn) + dy * np.sin(turn)) / long
    b = -dx * np.sin(turn) + dy * np.cos(turn)
    inside = (a > 0) & (a < 1)
    t = np.clip(a, 1e-4, 1)
    w = wide * 1.9 * t ** 0.62 * (1 - t) ** point + stem * (1 - t)
    inside &= np.abs(b) < w
    if not inside.any():
        return
    q = np.clip(b / np.maximum(w, 1e-6), -1, 1)
    h = at + lift * a + wide * fold * (1 - q * q) - wide * 0.25 * np.exp(-(q / 0.13) ** 2)
    rows, columns = yy % N, xx % N
    show = inside & (h > s.h[rows, columns])
    rib = np.exp(-(q / 0.1) ** 2)
    line = np.maximum(0, np.sin((a * 7 - np.abs(q) * 1.6) * 2 * np.pi)) ** 6 * veins * (1 - rib)
    value = tone + 0.22 * (a - 0.4) + 0.1 * np.where(q > 0, 1, -1) - 0.12 * q * q + rib * 0.2 + line * 0.18
    place = (rows[show], columns[show])
    s.h[place], s.colour[place] = h[show], ramp(np.clip(value, 0, 1), colours)[show]
    s.gloss[place], s.glow[place] = 0.32, glow * np.clip(value, 0, 1)[show]
    if mask:
        s.mask[place] = 1


def leaves(s, many, long, wide, colours, layers=5, lift=0.03, low=-0.12, turn=None, veins=0.6, glow=0.0, point=0.8, fold=0.35):
    """Leaf over leaf, dark ones below."""
    least = s.span / np.sqrt(many) * 0.62
    points = []
    for n in range(many):
        part = n / many
        for _ in range(12):
            p = rng.random(2) * s.span
            d = np.abs(np.array(points[-many // layers:]).reshape(-1, 2) - p)
            if not len(d) or np.hypot(*np.minimum(d, s.span - d).T).min() > least:
                break
        points.append(p)
        size = rng.uniform(0.75, 1.15) * (0.8 + 0.3 * part)
        way = rng.uniform(0, 2 * np.pi) if turn is None else turn + rng.normal(0, 0.45)
        leaf(s, *p, long * size, wide * size, way, low * (1 - part) - 0.035, lift, colours, 0.1 + 0.62 * part + rng.uniform(-0.1, 0.13), fold, veins, point, glow)


# ---- Gems

def gem(s, x, y, long, wide, turn, lean, sides, colours, out=0.03, glow=0.45, cell=None, gloss=0.95, blunt=0.0):
    """A crystal half in the rock. The same faces are painted here and, when it stands out far enough, given to the game as a shape."""
    axis = np.array([np.cos(turn) * np.cos(lean), np.sin(turn) * np.cos(lean), np.sin(lean)])
    side = np.array([-np.sin(turn), np.cos(turn), 0.0])
    up = np.cross(axis, side)
    if up[2] < 0:
        up = -up
    points, shift = [axis * long * 0.55, -axis * long * 0.45], rng.uniform(0, 2 * np.pi)
    if blunt:
        points = [axis * long * 0.5 + side * wide * blunt * k + up * wide * blunt * m for k in (-1, 1) for m in (-0.5, 1)] + [-axis * long * 0.45]
    belly = rng.uniform(-0.05, 0.18)
    for k in range(sides):
        a = shift + k * 2 * np.pi / sides + rng.normal(0, 0.13)
        r = wide * rng.uniform(0.85, 1.12)
        points.append(axis * long * (belly + rng.normal(0, 0.07)) + side * np.cos(a) * r + up * np.sin(a) * r * 0.85)
    points = np.array(points)
    points[:, 2] += out - points[:, 2].max()
    points[:, :2] += (x, y)
    hull = ConvexHull(points)
    upward = hull.equations[:, 2] > 0.03
    planes = np.unique(np.round(hull.equations[upward], 6), axis=0)
    k = N / s.span
    low, high = points[:, :2].min(0), points[:, :2].max(0)
    yy, xx = np.mgrid[int((s.span - high[1]) * k) - 2:int((s.span - low[1]) * k) + 3, int(low[0] * k) - 2:int(high[0] * k) + 3]
    px, py = (xx + 0.5) / k, s.span - (yy + 0.5) / k
    heights = np.stack([-(a * px + b * py + d) / c for a, b, c, d in planes])
    z, face = heights.min(0), heights.argmin(0)
    second = np.partition(heights, 1, axis=0)[1] if len(planes) > 1 else z + 1
    inside = np.ones(z.shape, bool)
    for a, b, c, d in hull.equations[~upward]:
        inside &= a * px + b * py + c * z + d < 1e-6
    rows, columns = yy % N, xx % N
    show = inside & (z > s.h[rows, columns])
    if not show.any():
        return
    normal = planes[face][..., :3]
    light = normal @ np.array([-0.45, 0.6, 0.66])
    tone = 0.34 + 0.42 * light + rng.uniform(-0.13, 0.13, len(planes))[face]
    along = ((px - x) * np.cos(turn) + (py - y) * np.sin(turn)) / long
    streak = noise(26, octaves=3)[rows, columns] - 0.5
    tone = tone + 0.22 * np.exp(-((along * 2.2) ** 2 + (((px - x) * -np.sin(turn) + (py - y) * np.cos(turn)) / wide * 1.2) ** 2)) + streak * 0.16
    gap = second - z
    steep = 0.0045 * np.linalg.norm(planes[face][..., :2] / planes[face][..., 2:3], axis=-1) + 0.0035
    edge = 1 - smooth(gap / steep, 0.35, 1.0)
    tone = np.clip(tone + edge * 0.5, 0, 1)
    place = (rows[show], columns[show])
    s.h[place], s.true[place] = z[show], 1
    s.colour[place] = ramp(tone, colours)[show]
    s.glow[place], s.gloss[place] = (glow * (0.35 + 0.65 * tone))[show], gloss
    s.mask[place] = 1
    if cell is not None:
        # Triangles whose cross product points outward.
        corner, shape = np.array([cell[0], cell[1], 0.0]), []
        for simplex, equation in zip(hull.simplices, hull.equations):
            if equation[2] < -0.35:
                continue
            a, b, c = points[simplex]
            if np.dot(np.cross(b - a, c - a), equation[:3]) < 0:
                b, c = c, b
            if max(a[2], b[2], c[2]) > -0.03:
                shape.append([[round(float(w), 4) for w in p - corner] for p in (a, b, c)])
        s.gems.append({"cell": int(cell[0] + 2 * cell[1]), "faces": shape})


# ---- Light and finish

def finish(s, edge="ffffff", shine=0.55, hollow=0.75, light=0.42, sharp=0.005, wear=0.0, keep=None, sink=1.0):
    """The painter's light: from above and the left, bright on every edge, dark in every joint."""
    k = N / s.span
    soft = s.soft(s.h, 0.0022)
    gx, gy = ndimage.sobel(soft, 1, mode="grid-wrap") / 8 * k, -ndimage.sobel(soft, 0, mode="grid-wrap") / 8 * k
    size = np.sqrt(gx * gx + gy * gy + 1)
    fall = (-gx * -0.45 - gy * 0.6 + 0.66) / size
    plain = 1 - s.true
    colour = s.colour * (1 + light * (fall - 0.66) * plain)[..., None]
    bend = (s.soft(s.h, sharp * 0.6) - s.soft(s.h, sharp * 1.6)) / sharp
    ridge, valley = np.clip(bend * 2.0, 0, 1), np.clip(-bend * 2.0, 0, 1)
    if wear:
        ridge = ridge * (1 - wear * noise(14, octaves=3))
    colour = mix(colour, rgb(edge) * (0.35 + 0.65 * colour.max(-1, keepdims=True)) + colour * 0.35, ridge * shine * plain)
    closed = np.clip((s.soft(s.h, 0.035) - s.h) * 14, 0, 1)
    colour *= (1 - hollow * np.clip(closed + valley * 0.3, 0, 1) * plain)[..., None]
    # Whatever stands on the block throws a little shade around itself.
    over = np.clip((s.soft(np.maximum(s.h, -DEEP), 0.018) - s.h) * 18, 0, 1) * plain
    colour *= (1 - 0.28 * over)[..., None]
    # The relief ends at the face of the block: what is higher is a shape of its own, but keeps its slopes.
    # Thin things are not to be looked under: their hollows sink less than they are.
    height = np.clip(1 + np.minimum(s.h, 0) / DEEP * sink, 0, 1)
    strong = 0.85
    size = np.sqrt((gx * gx + gy * gy) * strong ** 2 + 1)
    relief = np.stack([-gx * strong / size * 0.5 + 0.5, -gy * strong / size * 0.5 + 0.5, s.gloss, height], -1)
    alpha = 1 - (s.mask if keep == "mask" else np.clip(s.glow, 0, 1))
    if keep == "mask":
        alpha = s.mask
    whole = np.concatenate([np.clip(colour, 0, 1), alpha[..., None]], -1)
    small = lambda a: a.reshape(SIZE, FINE, SIZE, FINE, -1).mean((1, 3))
    return small(whole), small(relief), s.gems


def halo(s, colour, reach=0.05, strong=0.9, dim=0.7):
    """Gems light the joints and the stones beside them."""
    near = np.clip(s.soft(s.mask * np.clip(s.glow * 2.5, 0, 1), reach) * 2.2, 0, 1) * (1 - s.mask)
    low = smooth(-s.h, 0.015, 0.075)
    part = np.clip(near * (0.22 + low * strong), 0, 1)
    s.colour = mix(s.colour, rgb(colour), part * 0.8)
    s.glow = np.maximum(s.glow, part * low * dim * 0.6)


# ---- Rock

def rock(colours, count=6, cells=True, stretch=(1, 1), ring=0, warp=0.03, deep=0.07, rise=2.4, low=0.025, tilt=0.12, facets=4, cut=0.5, rough=0.012, lines=14, gloss=0.22, span=2, contrast=0.4, floor=None):
    s = Sheet(span)
    p = Stones(s, count, cells, stretch, ring, warp)
    s.h = p.carve(deep, rise, low, tilt, facets, cut)
    cloud, grain = noise(5, octaves=5, fall=0.6), noise(60, octaves=3, fall=0.7)
    s.h += (cloud - 0.5) * rough + (grain - 0.5) * rough * 0.5
    line = cracks(s, lines)
    tone = 0.36 + (p.each() - 0.5) * contrast + (cloud - 0.5) * 0.35 + (grain - 0.5) * 0.12 + (p.y / p.size) * 0.07
    s.colour = ramp(np.clip(tone, 0, 1), colours) * (1 - 0.45 * line)[..., None]
    joint = 1 - smooth(p.edge, 0.004, 0.022)
    if floor:
        s.colour = mix(s.colour, rgb(floor), joint * 0.8)
    s.gloss[:] = gloss * (0.6 + cloud * 0.6)
    s.stones = p
    return s


STONE = ["3d414d", "535866", "6c7280", "878d99", "a5a9b1"]
DARK = ["1d1b26", "2b2834", "3a3642", "4b4652", "615b66"]


def stone():
    s = rock(STONE, 6, ring=0, rise=2.0, low=0.03)
    warm = smooth(noise(3, octaves=3), 0.55, 0.85)
    s.colour = mix(s.colour, s.colour * rgb("ffe2bd") * 1.12, warm * 0.6)
    return finish(s, "f2f4ff", 0.45)


def ore(colours, host, glow, lit, shapes, floor="101018", blunt=0.0, gloss=0.95, small=5, wide=(0.085, 0.12), long=(0.3, 0.46), out=(0.08, 0.16)):
    """A frame of dark stones with gems breaking out between them."""
    s = rock(host, 4, ring=13, warp=0.012, deep=0.085, rise=2.6, low=0.03, facets=3, floor=floor, lines=10, contrast=0.35)
    large = []
    for cell in ((0, 0), (1, 0), (0, 1), (1, 1)):
        taken = []

        def spot(r):
            for _ in range(200):
                p = rng.uniform(0.12 + r * 0.6, 0.88 - r * 0.6, 2)
                if all(np.hypot(*(p - q)) > r + q_r for q, q_r in taken):
                    taken.append((p, r))
                    return p + cell
            return None
        for n in range(shapes):
            reach, w = rng.uniform(*long) * (1.15 if n == 0 else 0.85), rng.uniform(*wide) * (1.2 if n == 0 else 0.9)
            p = spot(reach * 0.42)
            if p is None:
                continue
            # The rock gives way around it.
            hollow = np.hypot(s.u - p[0], s.v - p[1])
            s.h = np.minimum(s.h, -0.075 + np.maximum(hollow - reach * 0.36, 0) * 1.6 + (noise(12, octaves=2) - 0.5) * 0.03)
            large.append((*p, reach, w, rng.choice([1.1, 1.9, 0.6, 2.4]) + rng.normal(0, 0.2), rng.uniform(0.12, 0.42), rng.integers(5, 7), colours, rng.uniform(*out), glow, cell, gloss, blunt))
        for _ in range(small):
            p = spot(0.05)
            if p is not None:
                gem(s, *p, rng.uniform(0.09, 0.14), rng.uniform(0.03, 0.045), rng.uniform(0, 6.28), rng.uniform(0.2, 0.9), 5, colours, rng.uniform(-0.03, 0.01), glow, None, gloss, blunt)
    # The large ones are shapes. The rock below them has their light, but not their picture: that one lies on a tile of its own.
    bare = [a.copy() for a in (s.h, s.colour, s.glow, s.gloss, s.true, s.mask)]
    for one in large:
        gem(s, *one)
    if lit:
        halo(s, lit)
    whole = finish(s, "cfd2ea", 0.5)
    here = (s.mask > 0) & (bare[5] == 0)
    colour, glow = s.colour, s.glow
    s.h, s.colour, s.glow, s.gloss, s.true, s.mask = bare
    # Their foot fills the hollow up to the face of the block, or they would seem to float.
    s.h = np.where(here, np.maximum(s.h, -0.008), s.h)
    s.colour = np.where(here[..., None], ramp(0.12 + 0.3 * noise(9), colours), colour)
    s.glow = np.where(here, glow * 0.5, glow)
    look, relief, _ = finish(s, "cfd2ea", 0.5)
    return look, relief, s.gems, whole


def slate():
    s = rock(["20283a", "2f3950", "42506b", "5a6a88", "7d8eab"], 7, stretch=(0.42, 1.25), warp=0.015, rise=2.2, low=0.035, tilt=0.06, facets=3, gloss=0.4)
    shine = smooth(noise(3, 9, 3), 0.62, 0.8)
    s.colour = mix(s.colour, rgb("6f90c8"), shine * 0.25)
    return finish(s, "c4dcff", 0.6)


def veins(many, long=0.5, wide=0.006):
    lines = []
    for _ in range(many):
        x, y, t = *rng.random(2) * 2, rng.uniform(0, 6.28)
        path = [(x, y)]
        for _ in range(6):
            t += rng.normal(0, 0.6)
            x, y = x + np.cos(t) * long / 6, y + np.sin(t) * long / 6
            path.append((x, y))
        lines.append((path, wide))
    return lines


def basalt():
    s = rock(["100e1a", "1b182a", "29253c", "3a3552", "524c70"], 4, warp=0.0, deep=0.08, rise=1.7, low=0.045, tilt=0.3, facets=7, cut=0.8, rough=0.006, gloss=0.65, lines=6)
    line = drawn(s, veins(9)) * smooth(noise(5), 0.3, 0.6)
    joint = np.maximum((1 - smooth(s.stones.edge, 0.006, 0.03)) * smooth(noise(4, octaves=3), 0.3, 0.5), line)
    s.h -= line * 0.03
    s.colour, s.glow, s.mask = mix(s.colour, rgb("8a66ff"), joint * 0.95), joint * 0.75, joint
    halo(s, "5a3cf0", 0.025, 0.5, 0.3)
    return finish(s, "a9a2ff", 0.6)


def bedrock():
    return finish(rock(["0a0a10", "15151d", "22222c", "32323d", "474754"], 3, ring=0, deep=0.1, rise=1.8, low=0.05, tilt=0.25, facets=7, cut=0.8, gloss=0.3), "8c8ca0", 0.4)


def pebbles(colours, count, floor, deep=0.075, rise=1.9, cells=False, stretch=(1, 1)):
    s = rock(colours, count, cells=cells, stretch=stretch, deep=deep, rise=rise, low=0.035, tilt=0.35, facets=3, cut=0.9, rough=0.006, contrast=0.8, lines=0, floor=floor)
    return s


def gravel():
    s = pebbles(["574d4a", "7b6d66", "9c8c80", "b9a18e", "d2c4b4"], 120, "2c2522")
    odd = s.stones.each()
    s.colour = mix(s.colour, s.colour * rgb("ffb9a4") * 1.1, (odd > 0.75) * 0.8)
    s.colour = mix(s.colour, s.colour * rgb("9aa4b8"), (odd < 0.25) * 0.8)
    return finish(s, "fff4e6", 0.5)


def rubble():
    return finish(pebbles(["3a3e49", "535867", "6b7180", "878d9b", "a4a8b2"], 34, "17181e", deep=0.11, rise=2.0), "eef2ff", 0.45)


def grown(s, colours, where, many=900, long=0.07, wide=0.02, thick=0.03):
    """Moss lies on whatever is there; it is thickest in the joints."""
    k = N / s.span
    ground = s.soft(s.h, 0.02)
    points = rng.random((many * 6, 2)) * s.span
    chosen = points[where[((s.span - points[:, 1]) * k).astype(int) % N, (points[:, 0] * k).astype(int) % N] > rng.random(len(points)) * 0.8 + 0.15][:many]
    for n, (x, y) in enumerate(chosen):
        part = n / max(len(chosen), 1)
        at = ground[int((s.span - y) * k) % N, int(x * k) % N]
        leaf(s, x, y, long * rng.uniform(0.7, 1.2), wide * rng.uniform(0.8, 1.2), rng.uniform(0, 6.28), at + thick * (0.3 + 0.7 * part), 0.012, colours, 0.15 + 0.6 * part + rng.uniform(-0.1, 0.1), 0.4, mask=True)


MOSS = ["1e3a10", "35591a", "527d24", "7ba534", "aecb52"]


def mossy():
    s = rock(STONE, 6, rise=2.0, low=0.03)
    where = np.clip(smooth(noise(4, octaves=4), 0.45, 0.62) + smooth(-s.h, 0.04, 0.07) * 0.7, 0, 1)
    grown(s, MOSS, where, 1500)
    return finish(s, "f2f4ff", 0.4)


def growth():
    s = rock(["241d30", "372c48", "4d3f63", "685883", "8b7aa6"], 5, cells=False, warp=0.05, rise=1.4, low=0.04, facets=2, lines=0)
    lines = []
    for _ in range(16):
        x, y, t = *rng.random(2) * 2, rng.uniform(0, 6.28)
        path = [(x, y)]
        for _ in range(12):
            t += rng.normal(0, 0.35)
            x, y = x + np.cos(t) * 0.09, y + np.sin(t) * 0.09
            path.append((x, y))
        lines.append((path, rng.uniform(0.01, 0.024)))
    tubes(s, lines, ["4a3a5c", "8a74a8", "cdbce4", "f0e6ff"])
    for _ in range(26):
        gem(s, *rng.random(2) * 2, 0.07, 0.03, rng.uniform(0, 6.28), 1.2, 6, ["2f6fc0", "86c8ff", "e2f6ff"], -0.005, 0.8, None, 0.6)
    halo(s, "5fa8f0", 0.03)
    return finish(s, "e6dcff", 0.4)


def beds(colours, count, stretch, floor, waves=0.0, cells=True):
    """Rock laid down in layers; the lines run on from block to block."""
    s = rock(colours, count, cells=cells, stretch=stretch, warp=0.012, deep=0.05, rise=1.6, low=0.02, tilt=0.05, facets=2, cut=0.3, floor=floor, lines=8, contrast=0.25, gloss=0.1)
    fade = np.sin(np.pi * (s.u % 1)) ** 0.6
    where = s.v % 1 + (noise(6, 3, 3) - 0.5) * 0.12 * fade + waves * np.sin(s.u * 2 * np.pi) * fade
    levels, tones = np.sort(rng.uniform(0.02, 0.98, 9)), rng.uniform(-1, 1, 10)
    layer = np.searchsorted(levels, where)
    s.colour = np.clip(s.colour * (1 + 0.26 * tones[layer])[..., None], 0, 1)
    edge = np.min(np.abs(where[..., None] - levels), -1)
    s.h -= (1 - smooth(edge, 0.0, 0.012)) * 0.012
    s.h += tones[layer] * 0.007
    return s


def sandstone():
    s = beds(["b07b45", "cf9c60", "e3b87c", "f0cf9a", "fbe6bf"], 3, (0.3, 1.0), "8f5a34", 0.02)
    red = smooth(np.abs(s.v % 1 - 0.45), 0.13, 0.05) * smooth(noise(4, 14, 3), 0.35, 0.6)
    s.colour = mix(s.colour, rgb("b5623a") * (0.8 + 0.4 * noise(20)[..., None]), red * 0.75)
    return finish(s, "fff3d6", 0.45, 0.6)


def clay(colours, floor, white):
    s = beds(colours, 4, (0.5, 1.0), floor)
    pits = smooth(noise(46, octaves=1), 0.93, 0.99)
    s.h -= pits * 0.02
    s.colour *= (1 - pits * 0.4)[..., None]
    return finish(s, white, 0.45, 0.65)


def baked(colours, floor, white):
    s = rock(colours, 5, warp=0.03, deep=0.045, rise=1.5, low=0.012, tilt=0.04, facets=1, cut=0.2, floor=floor, contrast=0.3, gloss=0.1)
    return finish(s, white, 0.35, 0.6)


# ---- Ground

EARTH = ["24150f", "3a241a", "523527", "6d4936", "8c6248"]


def soil(count=90, colours=EARTH, stones=16):
    s = rock(colours, count, cells=False, warp=0.05, deep=0.06, rise=1.3, low=0.04, tilt=0.4, facets=3, cut=0.8, rough=0.02, contrast=0.6, lines=0, gloss=0.08)
    s.h -= 0.02
    for _ in range(stones):
        x, y = rng.random(2) * 2
        gem(s, x, y, rng.uniform(0.07, 0.15), rng.uniform(0.03, 0.055), rng.uniform(0, 6.28), rng.uniform(0, 0.5), 7, ["2e2c33", "4a4850", "6d6a72", "94919a"], rng.uniform(-0.02, 0.0), 0, None, 0.25)
    s.true[:], s.mask[:] = 0, 0
    return s


def roots(s, many, start=None, long=(0.2, 0.5), colours=("5a2f1c", "8f5233", "c07a4e", "e0a678"), down=False):
    lines = []

    def run(x, y, turn, reach, wide, forks):
        path = [(x, y)]
        for step in range(8):
            turn += rng.normal(0, 0.3)
            if down:
                turn += (-np.pi / 2 - turn) * 0.12
            x, y = x + np.cos(turn) * reach / 8, y + np.sin(turn) * reach / 8
            path.append((x, y))
            if forks and step in (2, 4, 6):
                run(x, y, turn + rng.choice([-1, 1]) * rng.uniform(0.5, 1.0), reach * 0.5, wide * 0.6, forks - 1)
        lines.append((path, wide))
    for n in range(many):
        x, y = start(n) if start else rng.random(2) * 2
        run(x, y, -np.pi / 2 + rng.normal(0, 0.5) if down else rng.uniform(0, 6.28), rng.uniform(*long), rng.uniform(0.007, 0.014), 2)
    return tubes(s, lines, list(colours))


def dirt():
    s = soil()
    roots(s, 5, long=(0.15, 0.35))
    return finish(s, "d9a47e", 0.3)


GREEN = ["17380d", "2b5c14", "478a1e", "74b52c", "b3dc52"]


def grass():
    s = Sheet(2, -0.09, "24470f")
    s.colour *= (0.7 + 0.6 * noise(8))[..., None]
    leaves(s, 2100, 0.15, 0.0155, GREEN, 6, 0.045, -0.06, veins=0, fold=0.5, point=0.9)
    # Clumps that stand a little higher.
    for _ in range(9):
        x, y = rng.random(2) * 2
        for k in range(11):
            leaf(s, x, y, rng.uniform(0.13, 0.22), 0.02, k * 0.571 + rng.normal(0, 0.15), -0.03, 0.03, GREEN, rng.uniform(0.55, 0.9), 0.45)
    s.h -= max(s.h.max(), 0)
    return finish(s, "f4ffc0", 0.3, 0.6, sink=0.35)


def grass_side():
    """The cut through a meadow: turf, earth with its roots, a seam of moss, clay and slate."""
    s = soil(100, stones=18)
    v = s.v % 1
    fade = np.sin(np.pi * (s.u % 1)) ** 0.5
    wave = v + (noise(7, octaves=3) - 0.5) * 0.2 * fade
    # A bed of clay, and below it cobbles that sit in the earth.
    part = (wave >= 0.24) & (wave < 0.37)
    bed = Stones(s, 5, True, (0.6, 2.4), 0, 0.01)
    h = np.minimum(bed.carve(0.05, 1.6, 0.02, 0.08, 3, 0.5), -0.05 + np.minimum(wave - 0.24, 0.37 - wave) * 1.8)
    tone = np.clip(0.45 + bed.each(-0.25, 0.25) + (noise(12) - 0.5) * 0.5, 0, 1)
    s.h, s.colour = np.where(part, h, s.h), np.where(part[..., None], ramp(tone, ["7a4a2c", "a06a40", "c48a58", "dba877"]), s.colour)
    for i in range(2):
        for j in range(2):
            for k in range(5):
                gem(s, i + (k + rng.uniform(0.3, 0.7)) / 5, j + rng.uniform(0.07, 0.17), rng.uniform(0.17, 0.25), rng.uniform(0.055, 0.08), rng.normal(0, 0.3), rng.uniform(0, 0.2), 8,
                    ["22242d", "3b3f4c", "585d6c", "7c8292", "a4a9b8"], rng.uniform(-0.02, 0), 0, None, 0.25, 0.3)
    s.true[:] = 0
    tops = [(i + (k + rng.uniform(0.2, 0.8)) / 3, 0.95 + j) for i in range(2) for j in range(2) for k in range(3)]
    roots(s, len(tops), lambda n: tops[n], (0.35, 0.65), down=True)
    s.mask[:] = 0
    # Moss drips over the lower beds.
    line = np.clip(smooth(wave, 0.35, 0.38) * (1 - smooth(wave, 0.40, 0.44)) * smooth(noise(7), 0.35, 0.5) + smooth(noise(9, 4, 3), 0.62, 0.72) * (wave < 0.42), 0, 1)
    grown(s, MOSS, line, 700, 0.055, 0.017, 0.02)
    # Broad blades hang over the brow. Block by block, so that they end with the block.
    for j in range(2):
        for row, (many, reach) in enumerate(((60, 0.3), (56, 0.24), (50, 0.17), (46, 0.1))):
            for k in range(many):
                x = (k + rng.uniform(-0.4, 0.4)) * 2 / many
                leaf(s, x, j + 0.999, reach * rng.uniform(0.75, 1.2), 0.021, -np.pi / 2 + rng.normal(0, 0.16), -0.045 + row * 0.011, 0.02, GREEN, 0.28 + row * 0.13 + rng.uniform(-0.12, 0.14), 0.4, mask=True, stem=0.02)
    s.h = np.minimum(s.h, 0)
    return finish(s, "ffe9c0", 0.32, keep="mask")


def sand():
    s = Sheet(2, 0)
    bend = (noise(3, octaves=3) - 0.5) * 1.5
    p = s.v * 3.5 + bend
    f = p % 1
    ripple = np.where(f < 0.75, f / 0.75, (1 - f) / 0.25)
    grain = noise(150, octaves=2, fall=0.8)
    s.h = -0.045 + ripple * 0.04 * (0.4 + 0.6 * noise(3)) + (grain - 0.5) * 0.006
    s.colour = ramp(np.clip(0.2 + ripple * 0.45 + (noise(5) - 0.5) * 0.4 + (grain - 0.5) * 0.25, 0, 1), ["c08f4e", "d9ac68", "ecc986", "f7dfa6", "fff1cc"])
    s.gloss[:] = 0.1
    for _ in range(12):
        gem(s, *rng.random(2) * 2, rng.uniform(0.03, 0.07), 0.018, rng.uniform(0, 6.28), 0.2, 6, ["7a5a3a", "b08a5c", "e0c08c"], -0.012, 0, None, 0.2)
    return finish(s, "fffbe6", 0.4, 0.5)


def snow():
    s = Sheet(2, 0)
    soft, fine = noise(4, octaves=4, fall=0.45), noise(120, octaves=2, fall=0.8)
    drift = np.sin((s.v * 1.5 + (noise(3, octaves=2) - 0.5) * 1.6) * 2 * np.pi) * 0.5 + 0.5
    s.h = -0.065 + soft * 0.035 + drift ** 2 * 0.03 + (fine - 0.5) * 0.006
    s.colour = ramp(np.clip(soft * 0.55 + drift * 0.3 + (fine - 0.5) * 0.25 + 0.15, 0, 1), ["a9c2e4", "cddff3", "e9f2fb", "ffffff"])
    s.gloss = 0.2 + 0.5 * smooth(fine, 0.75, 0.95)
    return finish(s, "ffffff", 0.5, 0.3)


def ice(colours, glow=0.0, white="ffffff"):
    s = rock(colours, 4, warp=0.0, deep=0.045, rise=1.2, low=0.02, tilt=0.12, facets=5, cut=0.35, rough=0.004, lines=22, gloss=0.95, contrast=0.35)
    s.glow = np.clip(smooth(noise(4), 0.3, 0.8) * glow, 0, 1)
    return finish(s, white, 0.75, 0.35)


def mud():
    s = rock(["2a1d14", "3e2c1f", "554030", "6d5541", "8b6f56"], 26, cells=False, warp=0.06, deep=0.04, rise=0.8, low=0.02, tilt=0.12, facets=1, lines=0, gloss=0.7)
    return finish(s, "d8c0a0", 0.3)


def moss():
    s = Sheet(2, -0.1, "1e3a10")
    leaves(s, 2600, 0.085, 0.017, MOSS, 6, 0.02, -0.05, veins=0, fold=0.5)
    s.h += (noise(5, octaves=2) - 0.6) * 0.05
    s.h -= max(s.h.max(), 0)
    return finish(s, "f0ffb0", 0.3, 0.6, sink=0.35)


def mycelium():
    s = soil(80, ["191322", "2b2138", "40324f", "5a4a6e", "7b6992"], 0)
    lines = []
    for _ in range(30):
        x, y, t = *rng.random(2) * 2, rng.uniform(0, 6.28)
        path = [(x, y)]
        for _ in range(9):
            t += rng.normal(0, 0.4)
            x, y = x + np.cos(t) * 0.07, y + np.sin(t) * 0.07
            path.append((x, y))
        lines.append((path, rng.uniform(0.004, 0.01)))
    tubes(s, lines, ["8876a8", "c9bbe0", "f4ecff"])
    for _ in range(30):
        gem(s, *rng.random(2) * 2, 0.05, 0.024, rng.uniform(0, 6.28), 1.3, 7, ["3a78c8", "8ed4ff", "f0fbff"], -0.002, 0.85, None, 0.5)
    halo(s, "4f9ae8", 0.03)
    return finish(s, "d8c8ff", 0.3)


def ash():
    s = rock(["35323a", "4d4a53", "68656e", "85828a", "a5a2a8"], 70, cells=False, warp=0.05, deep=0.05, rise=1.0, low=0.03, tilt=0.35, facets=2, lines=0, gloss=0.06, contrast=0.5)
    ember = smooth(-s.h, 0.045, 0.055) * smooth(noise(6), 0.62, 0.75)
    s.colour, s.glow = mix(s.colour, rgb("ff7a2a"), ember), ember * 0.8
    return finish(s, "e8e4ea", 0.3)


def magma():
    s = rock(["130c0f", "231619", "372427", "4e3434", "6b4a46"], 5, ring=0, warp=0.05, deep=0.1, rise=1.5, low=0.035, tilt=0.2, facets=6, cut=0.7, gloss=0.35)
    hot = smooth(-s.h, 0.045, 0.085)
    flow = noise(6, octaves=4)
    s.colour = mix(s.colour, ramp(np.clip(hot * 0.75 + flow * 0.35 - 0.1, 0, 1), ["8f1804", "e2480c", "ff9222", "ffe07a"]), smooth(hot, 0.15, 0.5))
    s.glow = smooth(hot, 0.1, 0.7) * (0.55 + 0.45 * flow)
    s.mask[:] = 0
    return finish(s, "ffb08a", 0.45, 0.35)


# ---- What grows

def crown(colours, many, long, wide, white="ffffff", back="0b1a08", **more):
    s = Sheet(2, -0.14, back)
    leaves(s, many, long, wide, colours, 5, **more)
    s.h -= max(s.h.max(), 0)
    return finish(s, white, 0.35, 0.7, sink=0.5)


def blossom():
    s = Sheet(2, -0.14, "5a1f3a")
    leaves(s, 260, 0.17, 0.045, ["35591a", "527d24", "8ab040"], 3, 0.02, -0.08)
    for n in range(420):
        x, y = rng.random(2) * 2
        part, size, turn = n / 420, rng.uniform(0.05, 0.075), rng.uniform(0, 6.28)
        for k in range(5):
            leaf(s, x, y, size, size * 0.36, turn + k * 1.2566, -0.075 + part * 0.05, 0.02, ["b04c78", "dd7fa6", "f6b3cd", "ffe0ec", "ffffff"], 0.2 + part * 0.6 + rng.uniform(-0.06, 0.08), 0.3, 0, 0.45)
        gem(s, x, y, 0.018, 0.008, 0, 1.4, 6, ["d08a1c", "ffd95a", "fff2b0"], -0.02 + part * 0.05, 0.1)
    s.h -= max(s.h.max(), 0)
    return finish(s, "ffffff", 0.3, 0.6, sink=0.5)


def bark(colours, count=5, stretch=(1.9, 0.42), floor="140c08", deep=0.085, moss=0.0, warp=0.05, knots=True, white="ffe2bd"):
    """Long plates that grow on from block to block."""
    s = rock(colours, count * 4, cells=False, stretch=stretch, warp=warp, deep=deep, rise=1.9, low=0.03, tilt=0.14, facets=3, cut=0.5, rough=0.008, floor=floor, lines=0, contrast=0.5, gloss=0.12)
    fibre = noise(70, 5, 3)
    s.h += (fibre - 0.5) * 0.014
    s.colour *= (0.8 + 0.4 * fibre)[..., None]
    if knots:
        for _ in range(3):
            x, y = rng.random(2) * 2
            a = np.hypot((s.u - x + 1) % 2 - 1, ((s.v - y + 1) % 2 - 1) * 0.72)
            inside = 1 - smooth(a, 0.085, 0.1)
            ring = 0.5 + 0.5 * np.cos(a * 230)
            s.h = s.h * (1 - inside) + (-0.03 + ring * 0.014 - (a < 0.03) * 0.03) * inside
            s.colour = mix(s.colour, ramp(np.clip(ring * 0.5 + 0.35, 0, 1), colours[1:]), inside)
    if moss:
        grown(s, MOSS, smooth(noise(4, 3, 4), 0.62 - moss * 0.2, 0.72), 800)
    return finish(s, white, 0.4)


def birch():
    s = Sheet(2, 0)
    fine, soft = noise(8, 60, 3), noise(4, octaves=4)
    s.h = -0.012 + (fine - 0.5) * 0.008
    s.colour = ramp(np.clip(soft * 0.6 + fine * 0.4, 0, 1), ["b9b0a4", "d8d1c6", "ece7de", "fbf8f2"])
    for _ in range(60):
        x, y, w, t = *rng.random(2) * 2, rng.uniform(0.05, 0.2), rng.uniform(0.008, 0.024)
        a = np.hypot(((s.u - x + 1) % 2 - 1) / w, ((s.v - y + 1) % 2 - 1 + 0.01 * np.sin(s.u * 25)) / t)
        dark = 1 - smooth(a + (fine - 0.5) * 0.5, 0.75, 1.05)
        s.h -= dark * 0.04
        s.colour = mix(s.colour, rgb("2c2620"), dark * 0.92)
    return finish(s, "ffffff", 0.4, 0.5)


def cap(colours, spot, glow=0.0):
    s = Sheet(2, 0)
    skin = noise(4, octaves=5)
    s.h = -0.05 + (skin - 0.5) * 0.03
    s.colour, s.glow, s.gloss[:] = ramp(np.clip(skin * 0.8 + 0.1, 0, 1), colours), skin * glow * 0.4, 0.5
    taken = []
    for _ in range(400):
        p, r = rng.random(2) * 2, rng.choice([0.035, 0.06, 0.1, 0.14])
        if any(np.hypot(*np.minimum(np.abs(p - q), 2 - np.abs(p - q))) < r + o + 0.03 for q, o in taken):
            continue
        taken.append((p, r))
        a = np.hypot((s.u - p[0] + 1) % 2 - 1, (s.v - p[1] + 1) % 2 - 1) / r * (1 + (noise(10, octaves=2) - 0.5) * 0.45) if len(taken) < 45 else None
        if a is None:
            break
        lump = np.sqrt(np.clip(1 - a * a, 0, 1))
        s.h = np.where(a < 1, np.maximum(s.h, -0.045 + lump * min(r * 0.6, 0.05)), s.h - 0.03 * np.exp(-((a - 1) * 7) ** 2))
        s.colour = np.where((a < 1)[..., None], ramp(np.clip(lump * 0.8 + skin * 0.3, 0, 1), spot), s.colour)
        s.glow = np.where(a < 1, glow * lump, s.glow)
    return finish(s, "ffffff", 0.35, 0.5)


def gills(colours, glow=0.0):
    s = Sheet(2, 0)
    f = np.abs(((s.u * 9 + (noise(3, 2, 2) - 0.5) * 0.5) % 1) - 0.5) * 2
    s.h, s.colour = -0.1 + f * 0.1, ramp(np.clip(f * 0.8 + noise(20) * 0.25, 0, 1), colours)
    s.glow = f * glow
    return finish(s, "ffffff", 0.3)


def cactus():
    s = Sheet(2, 0)
    f = np.abs((s.u * 5 % 1) - 0.5) * 2
    s.h = -0.09 + np.sqrt(1 - f * f) * 0.09
    s.colour = ramp(np.clip(np.sqrt(1 - f * f) * 0.7 + noise(12) * 0.3, 0, 1), ["1d4a22", "33722f", "57993e", "8cc058"])
    for i in range(10):
        for j in range(12):
            for k in range(6):
                leaf(s, (i + 0.5) / 5, (j + 0.5 * (i % 2) + 0.2) / 6, 0.055, 0.0035, k * 1.047 + rng.normal(0, 0.2), 0.0, 0.01, ["d8c890", "fff8dc"], 0.7)
    return finish(s, "f0ffd0", 0.35)


# ---- What is made by hand: one block to a tile

def carpentry(boards, colours, across=False, frame=None, iron=None):
    s = Sheet(1, 0)
    a, b = (s.v, s.u) if across else (s.u, s.v)
    n = np.minimum((a * boards).astype(int), boards - 1)
    f = a * boards - n
    grain = noise(3, 50, 4) if across else noise(50, 3, 4)
    s.h = -rng.uniform(0, 0.012, boards)[n] - (1 - smooth(np.minimum(f, 1 - f) / boards, 0.002, 0.014)) * 0.045 + (grain - 0.5) * 0.012
    s.colour = ramp(np.clip(0.4 + rng.uniform(-0.2, 0.2, boards)[n] + (grain - 0.5) * 0.5, 0, 1), colours)
    for k in range(boards):
        if rng.random() < 0.7:
            x, y = (k + 0.5) / boards, rng.uniform(0.2, 0.8)
            r = np.hypot((a - x), (b - y) * 0.6)
            ring = (r < 0.035)
            s.colour = np.where(ring[..., None], s.colour * (0.62 + 0.25 * np.cos(r * 420))[..., None], s.colour)
    border = np.minimum(np.minimum(s.u, 1 - s.u), np.minimum(s.v, 1 - s.v))
    s.h = np.minimum(s.h, -0.05 + border * 2.6)
    if frame:
        beam = border < frame
        long = noise(4, 40, 3) * (np.abs(s.v - 0.5) > np.abs(s.u - 0.5)) + noise(40, 4, 3) * (np.abs(s.v - 0.5) <= np.abs(s.u - 0.5))
        corner = np.abs(np.abs(s.u - 0.5) - np.abs(s.v - 0.5))
        s.h = np.where(beam, -0.05 + np.minimum(np.minimum(border, frame - border) * 2.6, 0.05) + (long - 0.5) * 0.01, s.h - 0.03)
        s.h -= (1 - smooth(corner, 0, 0.008)) * beam * 0.02
        s.colour = np.where(beam[..., None], ramp(np.clip(0.45 + (long - 0.5) * 0.8, 0, 1), colours) * 0.86, s.colour * 0.9)
    if iron:
        for i in (0, 1):
            for j in (0, 1):
                p, q = np.abs(s.u - i), np.abs(s.v - j)
                plate = (p < 0.2) & (q < 0.2) & (p + q < 0.3)
                s.h = np.where(plate, np.minimum(0.0, -0.05 + np.minimum(border * 3, (0.3 - p - q) * 2)), s.h)
                s.colour = np.where(plate[..., None], ramp(np.clip(noise(12) * 0.7 + 0.15, 0, 1), iron), s.colour)
                s.gloss = np.where(plate, 0.7, s.gloss)
                nail = np.hypot(p - 0.085, q - 0.085)
                s.h = np.where(nail < 0.026, np.sqrt(np.clip(0.026 ** 2 - nail ** 2, 0, 1)) * 0.6 - 0.008, s.h)
    s.sides = border
    return s


WOOD, IRON = ["5a3218", "835028", "a9703c", "c99254", "e4b87c"], ["33363f", "5a5f6b", "878d99", "bcc2cc"]


def timber_end():
    s = Sheet(1, 0)
    x, y = s.u - 0.5 + (noise(3, octaves=2) - 0.5) * 0.05, s.v - 0.5 + (noise(3, octaves=2) - 0.5) * 0.05
    border = np.minimum(np.minimum(s.u, 1 - s.u), np.minimum(s.v, 1 - s.v))
    # From round in the middle to square at the bark.
    round_, square = np.hypot(x, y), np.maximum(np.abs(x), np.abs(y))
    r = round_ + (square - round_) * smooth(square, 0.15, 0.45)
    ring = 0.5 + 0.5 * np.cos(r * 105 + (noise(4) - 0.5) * 3)
    fibre = noise(60, octaves=2)
    s.h = -0.03 + ring * 0.014 + (fibre - 0.5) * 0.006
    s.colour = ramp(np.clip(0.3 + ring * 0.35 + (0.45 - r) * 0.4 + (fibre - 0.5) * 0.25, 0, 1), ["7a4a26", "a9743f", "cf9c5e", "e8c188", "f7deb0"])
    for _ in range(7):
        t = rng.uniform(0, 6.28)
        off = np.abs(-x * np.sin(t) + y * np.cos(t))
        split = (1 - smooth(off, 0.0, 0.006 * (1 - r))) * (x * np.cos(t) + y * np.sin(t) > 0) * (r < rng.uniform(0.2, 0.42))
        s.h -= split * 0.03
    plate = Stones(s, 40, True, warp=0.01)
    rind = smooth(square, 0.415, 0.425)
    h = np.minimum(plate.carve(0.06, 2.2, 0.02, 0.2, 2), -0.06 + border * 2)
    s.h = np.where(rind > 0.5, h, s.h - 0.04 * np.exp(-((square - 0.415) / 0.012) ** 2))
    s.colour = mix(s.colour, ramp(np.clip(0.4 + plate.each(-0.3, 0.3), 0, 1), ["2c1a10", "452b1b", "654229", "85603f"]), rind)
    return finish(s, "fff0d0", 0.4)


def bricks(colours, floor, rows=3):
    s = Sheet(1, 0)
    row = np.minimum((s.v * rows).astype(int), rows - 1)
    along = s.u * 2 + 0.5 * (row % 2)
    which = row * 3 + along.astype(int)
    f, g = along % 1, s.v * rows - row
    edge = np.minimum(np.minimum(np.minimum(f, 1 - f) / 2, np.minimum(g, 1 - g) / rows), np.minimum(s.u, 1 - s.u))
    top = -rng.uniform(0, 0.02, 12)[which] + (f - 0.5) * rng.uniform(-0.03, 0.03, 12)[which]
    s.h = np.minimum(top, -0.06 + np.maximum(edge - 0.006, 0) * 2.4)
    for _ in range(3):
        t = rng.uniform(0, 6.28, 12)[which]
        s.h = np.minimum(s.h, top - 0.6 * ((f - 0.5) / 2 * np.cos(t) + (g - 0.5) / rows * np.sin(t) - 0.17))
    s.h += (noise(8, octaves=4) - 0.5) * 0.012
    s.colour = mix(ramp(np.clip(0.4 + rng.uniform(-0.2, 0.2, 12)[which] + (noise(6) - 0.5) * 0.4, 0, 1), colours), rgb(floor), 1 - smooth(edge, 0.004, 0.015))
    return s


HALL = ["1c1a2c", "2c2944", "403c5e", "58537b", "77719c"]


def spiral(s, wide=0.026):
    """The sign of the Keeper, as a groove."""
    path = [(0.5, 0.5), (0.5, 0.6), (0.62, 0.6), (0.62, 0.4), (0.38, 0.4), (0.38, 0.72), (0.74, 0.72), (0.74, 0.28), (0.26, 0.28), (0.26, 0.62)]
    m = ndimage.gaussian_filter(drawn(s, [(path, wide)], False), 2)
    return np.clip(m, 0, 1)


def vault(rune=False, stone=HALL, fire=("ff5a1a", "ffb040", "fff0a0"), around="ff7a2a", white="c8c0ff"):
    s = Sheet(1, 0)
    border = np.minimum(np.minimum(s.u, 1 - s.u), np.minimum(s.v, 1 - s.v))
    inner = border - 0.13
    s.h = np.where(inner < 0, np.minimum(-0.05 + border * 2.4, -0.055 - inner * 2.6), np.minimum(-0.055 + inner * 1.8, -0.012))
    s.h = np.minimum(s.h, 0) + (noise(7, octaves=5) - 0.5) * 0.014
    s.colour = ramp(np.clip(0.42 + (noise(5, octaves=5) - 0.5) * 0.7 + (inner < 0) * 0.08, 0, 1), stone)
    corner = np.abs(np.abs(s.u - 0.5) - np.abs(s.v - 0.5))
    s.h -= (1 - smooth(corner, 0, 0.008)) * (inner < 0) * 0.03
    cracks(s, 7)
    m = spiral(s, 0.026 if rune else 0.018)
    s.h -= m * (0.045 if rune else 0.03)
    s.gloss[:] = 0.4
    if rune:
        s.colour, s.glow, s.mask = mix(s.colour, ramp(m * 0.8 + 0.1, list(fire)), m), m, m
        halo(s, around, 0.03, 0.4, 0.3)
    return finish(s, white, 0.5)


def wall(colours, floor, rows=3, columns=2, moss=0.0, white="ffffff", sooty=0.0):
    """Masonry over two by two blocks, so that no two bricks beside each other are alike."""
    s = Sheet(2, 0)
    row = (s.v * rows).astype(int) % (2 * rows)
    along = s.u * columns + 0.5 * (row % 2)
    which = row * 2 * columns + along.astype(int) % (2 * columns)
    many = 4 * rows * columns
    f, g = along % 1, (s.v * rows) % 1
    edge = np.minimum(np.minimum(f, 1 - f) / columns, np.minimum(g, 1 - g) / rows) + (noise(24, octaves=3) - 0.5) * 0.012
    top = -rng.uniform(0, 0.022, many)[which] + (f - 0.5) * rng.uniform(-0.03, 0.03, many)[which] + (g - 0.5) * rng.uniform(-0.02, 0.02, many)[which]
    s.h = np.minimum(top, -0.062 + np.maximum(edge - 0.005, 0) * 2.4)
    for _ in range(3):
        t = rng.uniform(0, 6.28, many)[which]
        s.h = np.minimum(s.h, top - 0.6 * ((f - 0.5) / columns * np.cos(t) + (g - 0.5) / rows * np.sin(t) - 0.36 / rows * rng.uniform(0.9, 1.3, many)[which]))
    s.h += (noise(14, octaves=5) - 0.5) * 0.014
    s.colour = mix(ramp(np.clip(0.42 + rng.uniform(-0.26, 0.26, many)[which] + (noise(10, octaves=5) - 0.5) * 0.5, 0, 1), colours), rgb(floor), 1 - smooth(edge, 0.003, 0.014))
    s.colour *= (1 - sooty * smooth(noise(3), 0.45, 0.8))[..., None]
    cracks(s, 12, (0.1, 0.3), 0.003, 0.018)
    if moss:
        where = smooth(noise(5, octaves=5) + smooth(-s.h, 0.02, 0.06) * 0.22, 0.62 - moss * 0.2, 0.74 - moss * 0.2)
        grown(s, ["182b14", "2f5220", "4c7a2c", "78a83c", "a8cc5c"], where, 1500, 0.055, 0.017)
    return finish(s, white, 0.45)


def shingles():
    """Slabs of burnt clay that lie over each other like scales, their lower edges free."""
    s = Sheet(2, 0)
    rows, columns = 4, 4
    row = (s.v * rows).astype(int) % (2 * rows)
    along = s.u * columns + 0.5 * (row % 2)
    which = row * 2 * columns + along.astype(int) % (2 * columns)
    f, g = along % 1, (s.v * rows) % 1
    low = rng.uniform(0.02, 0.12, 4 * rows * columns)[which]
    side = np.minimum(f, 1 - f) / columns
    # The highest point is the lower edge; what shows below it belongs to the row under it.
    body = -0.004 - (g - low) * 0.075 - rng.uniform(0, 0.012, 4 * rows * columns)[which]
    s.h = np.where(g > low, np.minimum(body, -0.09 + np.maximum(side - 0.004, 0) * 3), -0.1)
    s.h = np.minimum(s.h, -0.1 + np.maximum(g - low, 0) / rows * 5)
    s.h += (noise(18, octaves=4) - 0.5) * 0.01
    tone = np.clip(0.45 + rng.uniform(-0.28, 0.28, 4 * rows * columns)[which] + (noise(12, 24, 4) - 0.5) * 0.4, 0, 1)
    s.colour = ramp(tone, ["4a1c16", "6e2c20", "96432e", "b86242", "d68a60"])
    s.colour = mix(s.colour, rgb("1c0c0a"), 1 - smooth(s.h, -0.095, -0.07))
    s.colour = mix(s.colour, rgb("5d6a3a"), smooth(noise(6, octaves=5), 0.68, 0.8) * 0.55)
    return finish(s, "ffd8c0", 0.5)


def thatch():
    """Bundles of straw, cut off in rows."""
    s = Sheet(2, 0)
    rows = 2
    ragged = (noise(70, 2, 3) - 0.5) * 0.18
    g = (s.v * rows + ragged) % 1
    straw = noise(150, 5, 3)
    bundle = noise(14, 3, 3)
    s.h = -0.005 - g * 0.05 + (straw - 0.5) * 0.045 + (bundle - 0.5) * 0.03 - (1 - smooth(g, 0.0, 0.05)) * 0.07
    s.colour = ramp(np.clip(0.2 + straw * 0.55 + (bundle - 0.5) * 0.4 + (1 - g) * 0.15, 0, 1), ["6b4a18", "9c7428", "c79c3c", "e6c462", "fae69a"])
    s.colour *= (0.6 + 0.4 * smooth(g, 0.0, 0.08))[..., None]
    # A cord of rushes holds each row.
    cord = smooth(np.abs(((s.v * rows) % 1) - 0.62), 0.03, 0.02)
    twist = 0.5 + 0.5 * np.sin((s.u * 24 + s.v * 40) * np.pi)
    s.h = np.where(cord > 0.5, np.maximum(s.h, -0.01 + twist * 0.01), s.h)
    s.colour = mix(s.colour, ramp(0.3 + twist * 0.5, ["4a3012", "8a6226", "b8893c"]), cord)
    return finish(s, "fff4c0", 0.4)


def plaster():
    s = Sheet(2, 0)
    coat = noise(3, octaves=6, fall=0.6)
    s.h = -0.02 + (coat - 0.5) * 0.02 + (noise(30, octaves=3) - 0.5) * 0.008
    s.colour = ramp(np.clip(0.55 + (coat - 0.5) * 0.6 + (noise(8, octaves=5) - 0.5) * 0.35, 0, 1), ["b8a27e", "d6c6a4", "ece0c4", "f8f1de", "fffdf4"])
    cracks(s, 9, (0.15, 0.5), 0.003, 0.02)
    return finish(s, "ffffff", 0.35)


def lamp():
    """An iron cage around a light that somebody has made to last."""
    s = Sheet(1, 0)
    x, y = np.abs(s.u - 0.5), np.abs(s.v - 0.5)
    border = 0.5 - np.maximum(x, y)
    pane = (border > 0.12) & (x > 0.028) & (y > 0.028)
    r = np.hypot(s.u - 0.5, s.v - 0.5)
    light = np.clip(1.1 - r * 0.9 + (noise(5, octaves=4) - 0.5) * 0.35, 0, 1)
    metal = ramp(np.clip(0.35 + (noise(14) - 0.5) * 0.7, 0, 1), ["2a231e", "4c3d30", "7a6146", "b0906a"])
    near = np.minimum(border - 0.12, np.minimum(x, y) - 0.028)
    s.h = np.where(pane, -0.07 + smooth(near, 0, 0.05) * 0.015, np.minimum(0.0, -0.05 + np.minimum(border * 3, np.maximum(0.12 - border, 0.03 - np.minimum(x, y)) * 2.5)))
    s.colour = np.where(pane[..., None], ramp(light, ["e07a1c", "ffb23a", "ffdc78", "fffbe0"]), metal)
    s.glow, s.gloss = np.where(pane, 0.55 + light * 0.45, 0), np.where(pane, 0.9, 0.65)
    for i in (0.06, 0.94):
        for j in (0.06, 0.5, 0.94):
            for a, b in ((i, j), (j, i)):
                nail = np.hypot(s.u - a, s.v - b)
                s.h = np.where(nail < 0.022, np.sqrt(np.clip(0.022 ** 2 - nail ** 2, 0, 1)) * 0.7 - 0.006, s.h)
    s.mask = pane * 1.0
    halo(s, "ffa030", 0.05, 0.8, 0.5)
    return finish(s, "ffe8c0", 0.5)


def shelf():
    """Two rows of old books, some of them leaning, some gone."""
    s = carpentry(2, WOOD, True, 0.07)
    leather = [["3a1014", "7a2028", "b04848"], ["12283c", "23507a", "4a86b4"], ["1c3018", "3c6430", "6c9a50"], ["4a3010", "8a6020", "caa040"], ["2c1a3c", "583878", "8a64ac"], ["3c342c", "74685a", "b0a48e"]]
    for base in (0.075, 0.535):
        inside = (s.u > 0.075) & (s.u < 0.925) & (s.v > base) & (s.v < base + 0.385)
        s.h, s.colour = np.where(inside, -0.13, s.h), np.where(inside[..., None], rgb("120a06"), s.colour)
        x = 0.085
        while x < 0.86:
            wide, high = rng.uniform(0.055, 0.1), rng.uniform(0.25, 0.36)
            if rng.random() < 0.13:
                x += wide
                continue
            wide = min(wide, 0.92 - x)
            lean = 0.12 if rng.random() < 0.12 else 0.0
            u, v = s.u - x - (s.v - base) * lean, s.v - base
            book = (u > 0) & (u < wide - 0.004) & (v > 0) & (v < high)
            round_ = np.sqrt(np.clip(1 - ((u / wide - 0.5) * 1.9) ** 2, 0, 1))
            look = ramp(np.clip(0.25 + round_ * 0.5 + (noise(20) - 0.5) * 0.4, 0, 1), leather[rng.integers(len(leather))])
            band = (np.abs(v - high * 0.2) < 0.008) | (np.abs(v - high * 0.8) < 0.008) | ((np.abs(v - high * 0.55) < 0.028) & (np.abs(u / wide - 0.5) < 0.28) & (rng.random() < 0.5))
            look = np.where(band[..., None], rgb("e0b850"), look)
            s.h, s.colour = np.where(book, -0.055 + round_ * 0.025 + band * 0.005, s.h), np.where(book[..., None], look, s.colour)
            x += wide + lean * 0.3
    return finish(s, "fff0d0", 0.45)


def crate():
    s = carpentry(5, ["6b4620", "9a6b34", "c2914c", "e0b670", "f4d69a"], True, 0.115)
    across = np.abs((s.u - 0.5) - (s.v - 0.5)) / np.sqrt(2)
    beam = (across < 0.06) & (s.sides > 0.115)
    long = noise(6, octaves=5)
    s.h = np.where(beam, np.minimum(-0.012, -0.05 + (0.06 - across) * 2.4) + (long - 0.5) * 0.01, s.h)
    s.colour = np.where(beam[..., None], ramp(np.clip(0.5 + (long - 0.5) * 0.8, 0, 1), ["6b4620", "9a6b34", "c2914c", "e0b670"]), s.colour)
    for a in (0.058, 0.942):
        for b in (0.058, 0.942):
            nail = np.hypot(s.u - a, s.v - b)
            s.h = np.where(nail < 0.02, 0.0, s.h)
            s.colour = np.where((nail < 0.02)[..., None], rgb("3c3f48"), s.colour)
    return finish(s, "fff0d0", 0.5, sink=0.7)


def cloth(colours=("5a0f14", "8c1c1e", "b8322a", "d85a42"), trim=("b07a24", "e6b84c", "ffe49a"), white="ffd8c8"):
    """Heavy weave with a woven border."""
    s = Sheet(1, 0)
    threads = 26
    a, b = np.sin(s.u * threads * 2 * np.pi), np.sin(s.v * threads * 2 * np.pi)
    over = (np.floor(s.u * threads * 2) + np.floor(s.v * threads * 2)) % 2
    fold = noise(3, 2, 3)
    s.h = -0.03 + (np.where(over > 0, a, b) ** 2 - 0.5) * 0.01 + (fold - 0.5) * 0.03
    s.colour = ramp(np.clip(0.4 + (fold - 0.5) * 0.7 + (noise(26, octaves=2) - 0.5) * 0.35, 0, 1), list(colours))
    strip = np.abs(s.v - 0.5)
    gold = smooth(np.abs(strip - 0.36), 0.035, 0.028)
    step = np.abs((s.u * 4) % 1 - 0.5) * 2
    diamond = smooth(np.abs(step - strip * 5), 0.24, 0.16) * (strip < 0.24)
    s.colour = mix(s.colour, ramp(np.clip(noise(26, octaves=2), 0, 1), list(trim)), np.clip(gold + diamond, 0, 1))
    s.gloss[:] = 0.08
    return finish(s, white, 0.3)


def hearth():
    s = bricks(["3c3a42", "56535c", "757179", "96929a", "b8b4ba"], "1a1416", 4)
    border = np.minimum(np.minimum(s.u, 1 - s.u), np.minimum(s.v, 1 - s.v))
    mouth = border - 0.23
    coal = Stones(s, 22, True, warp=0.02)
    h = coal.carve(0.1, 2.0, 0.03, 0.5, 3, 0.9) - 0.03
    hot = smooth(-h, 0.05, 0.11)
    inside = mouth > 0
    s.h = np.where(inside, h, np.where(mouth > -0.035, np.minimum(s.h, -0.005), s.h))
    s.colour = np.where(inside[..., None], mix(ramp(coal.each(0.1, 0.7), ["2a0e08", "5e1c0c", "a8370f"]), ramp(np.clip(hot * 0.9 + noise(8) * 0.2, 0, 1), ["e0430c", "ff9a24", "ffe88a"]), smooth(hot, 0.15, 0.6)), s.colour)
    s.glow = np.where(inside, 0.35 + hot * 0.65, 0)
    s.mask = inside * 1.0
    halo(s, "ff7a2a", 0.05, 0.5, 0.2)
    return finish(s, "fff0dc", 0.5)


def chest():
    s = carpentry(4, WOOD, True, 0.1, IRON)
    lid = np.abs(s.v - 0.64)
    s.h -= (1 - smooth(lid, 0.004, 0.014)) * 0.05 * (s.sides > 0.02)
    x, y = np.abs(s.u - 0.5), np.abs(s.v - 0.58)
    lock = (x < 0.09) & (y < 0.12)
    s.h = np.where(lock, np.minimum(0, -0.03 + np.minimum(0.09 - x, 0.12 - y) * 2.2), s.h)
    s.colour = np.where(lock[..., None], ramp(np.clip(noise(10) * 0.6 + 0.3, 0, 1), ["7a4f12", "c78c22", "f2c24a", "fff0a8"]), s.colour)
    s.gloss = np.where(lock, 0.8, s.gloss)
    key = (np.hypot(s.u - 0.5, s.v - 0.6) < 0.026) | ((x < 0.011) & (s.v < 0.6) & (s.v > 0.52))
    s.h, s.colour = np.where(key, -0.06, s.h), np.where(key[..., None], rgb("140a04"), s.colour)
    return finish(s, "fff0d0", 0.5)


def heart():
    s = Sheet(1, -0.13, "2a0608")
    s.glow[:] = 0.5
    for n, (x, y) in enumerate([(0.5, 0.5), (0.2, 0.24), (0.8, 0.22), (0.22, 0.78), (0.79, 0.79), (0.5, 0.13), (0.5, 0.88), (0.12, 0.5), (0.88, 0.52)]):
        gem(s, x, y, 0.62 if n == 0 else 0.34, 0.24 if n == 0 else 0.11, rng.uniform(0, 6.28), 0.25, 7, ["6e0a10", "c41c20", "ff4a30", "ff9a5a", "ffe6b0"], 0.0 if n == 0 else -0.03, 0.85)
    halo(s, "ff3a20", 0.05)
    return finish(s, "ffd0b0", 0.4)


def fruit():
    s = Sheet(2, 0)
    r = np.hypot((s.u % 1) - 0.5, (s.v % 1) - 0.5)
    turn = np.arctan2((s.v % 1) - 0.5, (s.u % 1) - 0.5)
    lobe = np.abs(np.sin(turn * 3.5 + r * 2))
    s.h = -0.12 + np.sqrt(np.clip(1 - (r / 0.72) ** 2, 0, 1)) * 0.12 - (1 - smooth(lobe, 0.0, 0.22)) * 0.03 * smooth(r, 0.05, 0.2)
    tone = np.clip(1.05 - r * 1.1 + lobe * 0.18 + (noise(10) - 0.5) * 0.25, 0, 1)
    s.colour, s.glow, s.gloss[:] = ramp(tone, ["9a4c0c", "e08a1e", "ffc648", "fff0a8"]), tone * 0.9, 0.7
    return finish(s, "ffffff", 0.35, 0.4)


def plates(colours, nail, dent=0.4, white="ffffff"):
    """Four hammered plates to a block, each held by its nails."""
    s = Sheet(1, 0)
    i, j = np.minimum((s.u * 2).astype(int), 1), np.minimum((s.v * 2).astype(int), 1)
    which = i + 2 * j
    f, g = s.u * 2 - i, s.v * 2 - j
    edge = np.minimum(np.minimum(f, 1 - f), np.minimum(g, 1 - g)) / 2
    beaten, brushed = noise(13, octaves=3), noise(3, 70, 4)
    top = -rng.uniform(0, 0.006, 4)[which] + (f - 0.5) * rng.uniform(-0.012, 0.012, 4)[which] + (beaten - 0.5) * 0.02 * dent
    s.h = np.minimum(top, -0.045 + np.maximum(edge - 0.004, 0) * 3.4)
    # The middle of each plate lies a little deeper than its border.
    s.h -= smooth(edge, 0.052, 0.06) * 0.012
    s.colour = ramp(np.clip(0.46 + rng.uniform(-0.1, 0.1, 4)[which] + (brushed - 0.5) * 0.35 + (beaten - 0.5) * 0.35 * dent + (g - 0.5) * 0.16, 0, 1), colours)
    s.colour = mix(s.colour, s.colour * 0.55, 1 - smooth(edge, 0.002, 0.012))
    s.gloss[:] = 0.78 - 0.25 * smooth(beaten, 0.4, 0.8)
    for a in (0.056, 0.444, 0.556, 0.944):
        for b in (0.056, 0.444, 0.556, 0.944):
            away = np.hypot(s.u - a, s.v - b)
            s.h = np.where(away < 0.019, np.sqrt(np.clip(0.019 ** 2 - away ** 2, 0, 1)) * 0.8 - 0.012, s.h)
            s.colour = np.where((away < 0.019)[..., None], rgb(nail), s.colour * (1 - 0.35 * np.exp(-((away - 0.022) / 0.007) ** 2))[..., None])
    return finish(s, white, 0.6, sink=0.7)


def cut_gems(colours, floor, glow, white):
    """Bricks sawn out of crystal: clear, with slanted faces and a light deep inside."""
    s = Sheet(1, 0)
    rows = 4
    row = np.minimum((s.v * rows).astype(int), rows - 1)
    along = s.u * 2 + 0.5 * (row % 2)
    which = row * 2 + along.astype(int) % 2
    f, g = along % 1, s.v * rows - row
    p, q = (f - 0.5) / 2, (g - 0.5) / rows
    edge = np.minimum(0.25 - np.abs(p), 0.5 / rows - np.abs(q))
    s.h = np.minimum(-0.008, -0.05 + np.maximum(edge - 0.003, 0) * 1.7)
    # Which of the slanted sides one looks at decides the tone.
    slope = edge < 0.028
    way = np.where(0.25 - np.abs(p) < 0.5 / rows - np.abs(q), np.where(p > 0, 0.1, -0.12), np.where(q > 0, 0.24, -0.22))
    inside = np.abs(noise(5, 7, 4) - 0.5)
    tone = 0.5 + rng.uniform(-0.1, 0.1, 8)[which] + np.where(slope, way, (p - q) * 0.9) - smooth(inside, 0.05, 0.0) * 0.14 + smooth(noise(9, octaves=3), 0.66, 0.8) * 0.2
    s.colour = mix(ramp(np.clip(tone, 0, 1), colours), rgb(floor), 1 - smooth(edge, 0.002, 0.007))
    s.glow = np.clip(tone, 0, 1) * smooth(edge, 0.004, 0.02) * glow
    s.gloss[:] = 0.95
    return finish(s, white, 0.6, sink=0.6)


def glass():
    """Almost nothing: a hint of blue, a few streaks. The relief tells the shader how much is to be seen."""
    s = Sheet(1, 0)
    across = (s.u + s.v) / np.sqrt(2)
    streak = np.zeros_like(s.u)
    for at, wide, strong in ((0.44, 0.045, 1.0), (0.56, 0.016, 0.8), (0.98, 0.03, 0.7)):
        streak = np.maximum(streak, smooth(np.abs(across - at), wide, wide * 0.7) * strong)
    border = np.minimum(np.minimum(s.u, 1 - s.u), np.minimum(s.v, 1 - s.v))
    rim = smooth(border, 0.035, 0.02) * 0.8
    seen = np.maximum(streak * smooth(border, 0.05, 0.09), rim)
    look = np.concatenate([mix(ramp(0.5 + (noise(3) - 0.5) * 0.4, ["a8d4dc", "c4e6ea", "def4f4"]), rgb("ffffff"), seen * 0.6), np.ones((N, N, 1))], -1)
    relief = np.stack([np.full((N, N), 0.5), np.full((N, N), 0.5), np.full((N, N), 0.97), seen], -1)
    few = lambda a: a.reshape(SIZE, FINE, SIZE, FINE, -1).mean((1, 3))
    return few(look), few(relief), []


COAL, COPPER = ["050508", "0e0f16", "1b1d29", "343a50", "7f8bb4"], ["5e2410", "a04a22", "d97b42", "ffb27a", "ffe6c4"]
CYAN, VIOLET = ["0b4a78", "1489bd", "35c3ea", "86eeff", "f0ffff"], ["35108a", "6a2bd2", "9a58ff", "cfa6ff", "fbf0ff"]

TILES = {
    1: grass, 2: dirt, 3: stone, 4: gravel, 5: rubble,
    6: lambda: bark(["2c1a10", "482c1b", "68432a", "8a603e", "b0845a"], moss=0.35),
    7: lambda: ore(COAL, STONE, 0, None, 3, blunt=0.6, small=6, long=(0.28, 0.4), wide=(0.12, 0.17), out=(0.04, 0.09), gloss=0.75),
    8: lambda: ore(COPPER, ["33343d", "494a55", "62636e", "7f808a", "9fa0a8"], 0.1, "c05a24", 3, blunt=0.5, small=7, long=(0.24, 0.36), wide=(0.085, 0.125), out=(0.04, 0.09), gloss=0.9),
    9: slate, 10: lambda: ore(CYAN, DARK, 0.5, "2ab8f0", 3),
    11: basalt, 12: heart, 13: bedrock,
    14: lambda: finish(carpentry(3, WOOD, False, 0.14, IRON), "fff0d0", 0.5, sink=0.5),
    16: hearth, 17: lambda: crown(GREEN, 800, 0.23, 0.062, "f4ffc0", veins=0.8),
    18: chest, 19: vault, 29: lambda: finish(carpentry(4, WOOD, True), "fff0d0", 0.45, sink=0.5), 30: growth,
    45: sand, 46: sandstone,
    47: lambda: clay(["7a2c18", "9c4024", "bd5832", "d4754a", "e89a6e"], "4a180c", "ffd9b8"),
    48: lambda: clay(["a8714a", "c48d62", "dbab80", "ecc8a2", "f8e2c6"], "6e4428", "fff4e0"),
    49: snow, 50: lambda: ice(["5d9fd0", "8cc4e8", "b8e0f6", "ddf3fd", "ffffff"]), 51: mud, 52: moss, 53: birch,
    54: lambda: bark(["17100d", "2b1e17", "42301f", "5c4732", "7d654a"], 7, (2.2, 0.8), moss=0.45),
    55: lambda: bark(["2a1214", "472327", "653539", "855054", "a87274"], 5, (0.7, 1.2), "160809", 0.05),
    56: lambda: crown(["7a3a08", "b86a10", "e29a20", "f8c844", "fff0a0"], 800, 0.23, 0.062, "fffbd0", "3a1c06", veins=0.8),
    57: lambda: crown(["0c241c", "17402f", "2a5f46", "478566", "86b896"], 2600, 0.17, 0.0135, "e0fff0", "0a2018", veins=0, fold=0.8, lift=0.04),
    58: blossom, 59: cactus, 60: mycelium,
    61: timber_end, 62: lambda: vault(True), 63: grass_side,
    64: lambda: cap(["6a0c10", "a01a1a", "cf3022", "ee6040"], ["cdbfa6", "f0e6d2", "fffaf0"]),
    65: lambda: cap(["0f2b6a", "1650a8", "2280d8", "50b4f4"], ["70d0ff", "c0f2ff", "ffffff"], 0.85),
    66: lambda: bark(["948468", "b8a888", "d6c9ac", "ece2ca", "fbf6e8"], 6, (2.4, 0.3), "6a5c46", 0.05, white="ffffff"),
    67: lambda: ore(VIOLET, ["1d1230", "301f4c", "46306a", "61468a", "8468ae"], 0.6, "8a3cf0", 4, floor="1c0838"),
    68: lambda: ore(["1a4fa0", "3a8be0", "74c4ff", "c0ecff", "ffffff"], ["2a5a98", "3f7cc0", "66a4e0", "98ccf4", "d4efff"], 0.55, "4aa8ff", 4, floor="123a78"),
    69: magma, 70: ash,
    71: lambda: bark(["0c0a0b", "1a1616", "2d2726", "453c3a", "655856"], 6, (1.6, 0.5), "ff5a18", white="c8bab0", knots=False),
    72: fruit, 73: mossy,
    74: lambda: gills(["7d6448", "b89a78", "e6d3b2", "fff6e4"]), 75: lambda: gills(["123a68", "2f86c4", "8fdcff", "f0fdff"], 0.6),
    76: lambda: baked(["c08a50", "d8a868", "eac488", "f6dcaa", "fff0cf"], "a06a3c", "fff8e0"),
    80: lambda: wall(["55525c", "77737e", "98949e", "b6b2ba", "d6d2d8"], "2c2a30", 3, 2),
    81: lambda: wall(["4a4e4c", "686c68", "888c84", "a6a89e", "c6c8bc"], "20261c", 3, 2, 0.55),
    82: shingles, 83: lamp,
    84: lambda: vault(True, ["3c4650", "586672", "7a8a94", "9eaeb4", "c8d4d6"], ("1c9ab8", "4ce0f0", "e0ffff"), "40c8e0", "f0ffff"),
    85: shelf, 86: crate, 87: thatch,
    88: lambda: wall(["1e1c24", "302d38", "46424f", "5e5968", "807a8a"], "0c0b10", 3, 2, 0, "c8c0d8", 0.35),
    89: lambda: wall(["b0844c", "cda266", "e2be84", "f2d8a4", "fdeccb"], "8a5e36", 2, 1, 0, "fffae8"),
    90: plaster, 91: cloth,
    92: lambda: ore(["0a3a36", "17766a", "38b898", "e88a4a", "ffd8a8"], STONE, 0.12, "2a9a80", 3, blunt=0.45, small=8, long=(0.24, 0.36), wide=(0.09, 0.13), out=(0.04, 0.09), gloss=0.8),
    93: lambda: ore(["7a4a08", "c88a14", "f6c330", "ffe678", "fffbd8"], DARK, 0.2, "e0a020", 3, blunt=0.4, small=8, long=(0.24, 0.36), wide=(0.085, 0.12), out=(0.04, 0.1), gloss=0.95),
    94: lambda: finish(carpentry(4, ["a88a5c", "c8ac7a", "e2ca9a", "f2e0b8", "fdf4da"], True), "ffffff", 0.45, sink=0.5),
    95: lambda: finish(carpentry(4, ["2c1a10", "452c1c", "5f412b", "7a5940", "9a7859"], True), "ffe8d0", 0.45, sink=0.5),
    96: lambda: finish(carpentry(4, ["7a3038", "a04c50", "c26c6a", "dc9088", "f2bcae"], True), "fff0ea", 0.45, sink=0.5),
    97: lambda: finish(carpentry(4, ["131113", "221e20", "332d2f", "484042", "655b5b"], True), "e8dcd8", 0.45, sink=0.5),
    98: lambda: finish(carpentry(4, ["9aa88c", "b8c4a4", "d0d8bc", "e6ead4", "f8faec"], True), "ffffff", 0.45, sink=0.5),
    99: lambda: plates(["4a505c", "69717f", "8d96a4", "b0b8c4", "d6dce4"], "5a616d"),
    100: lambda: plates(["6a2c18", "9a4a28", "c56c3e", "e4945e", "ffc898"], "7a3c22", 0.8, "ffe8d8"),
    101: lambda: plates(["8a5a0c", "c08a1c", "e8b838", "fbd868", "fff4b0"], "a06c10", 0.55, "ffffe0"),
    102: lambda: cut_gems(["0b4a78", "1684b4", "38b8dc", "84e4f8", "e4feff"], "062a44", 0.35, "f0ffff"),
    103: lambda: cut_gems(["35108a", "5e2ab8", "8c52e4", "c096fb", "f4e6ff"], "1c0838", 0.35, "fbf0ff"),
    104: lambda: cloth(("0f1f4a", "1c3a7c", "2c5cac", "5088d0"), ("a8b4c4", "d4dce6", "ffffff"), "d8e4ff"),
    105: lambda: cloth(("12301a", "20502a", "347a3c", "5aa458"), ("b07a24", "e6b84c", "ffe49a"), "e0ffd8"),
    106: lambda: cloth(("a89c88", "cabfa8", "e4dcc8", "f8f4e6"), ("8c1c1e", "b8322a", "d85a42"), "ffffff"),
    107: lambda: wall(["5a5f69", "777d88", "969ca6", "b2b8c0", "d2d6dc"], "343840", 2, 1),
    108: glass,
    77: lambda: baked(["8a3620", "ac4c2c", "c8643c", "dc8258", "f0a880"], "5a2010", "ffe0c8"),
    78: lambda: baked(["b47e54", "cc9a6e", "e0b48a", "f0d0ac", "fce8d0"], "84583a", "fff6e8"),
}


# ---- Cut-out pictures of what hangs and grows

PICTURE = 256


def hanging():
    """The second row of the sheet: a fringe of blades, a vine, daisies, a vine in flower, roots, and leaves of maple, acacia, palm and bamboo."""
    big = 4
    row = np.zeros((PICTURE, PICTURE * 16, 4), np.uint8)
    rgba = lambda c, a=1.0: tuple(int(np.clip(w * a, 0, 1) * 255) for w in c) + (255,)

    def shape(draw, x, y, turn, long, wide, colours, tone, blunt=0.62):
        """A leaf with a light and a dark half and a rib. Runs on over the left and right side."""
        t = np.linspace(0, 1, 9)
        w = wide * 1.9 * np.maximum(t, 1e-4) ** blunt * (1 - t) ** 0.8
        dx, dy = np.cos(turn), np.sin(turn)
        for shift in (-PICTURE, 0, PICTURE):
            at = lambda a, b: ((x + shift + dx * a * long - dy * b) * big, (y + dy * a * long + dx * b) * big)
            rib = [at(a, 0) for a in t]
            for half, more in ((-1, 0.14), (1, -0.08)):
                draw.polygon(rib + [at(a, half * b) for a, b in zip(t[::-1], w[::-1])], fill=rgba(ramp(np.clip(tone + more, 0, 1), colours)))
            draw.line(rib, fill=rgba(ramp(np.clip(tone + 0.35, 0, 1), colours)), width=big)

    def vine(draw, x, reach, flowers):
        points = [(x, -4)]
        sway = rng.uniform(0, 6)
        for k in range(1, 15):
            points.append((x + np.sin(sway + k * 0.6) * 7, reach * k / 14))
        draw.line([(a * big, b * big) for a, b in points], fill=rgba(rgb("4a3a1c")), width=3 * big, joint="curve")
        for k in range(1, 15):
            for side in (-1, 1):
                if rng.random() < 0.85:
                    size = rng.uniform(17, 29) * (1.1 - 0.4 * k / 14)
                    shape(draw, *points[k], np.pi / 2 - side * rng.uniform(0.7, 1.3), size, size * 0.3, GREEN, rng.uniform(0.3, 0.8))
        if flowers:
            for k in range(2, 14, 3):
                flower(draw, points[k][0] + rng.normal(0, 8), points[k][1], 9)

    def flower(draw, x, y, r):
        for k in range(8):
            shape(draw, x, y, k * np.pi / 4 + 0.2, r, r * 0.24, ["b8c4d8", "eef2fa", "ffffff"], rng.uniform(0.5, 0.9), 0.4)
        draw.ellipse([(x - r * 0.3) * big, (y - r * 0.3) * big, (x + r * 0.3) * big, (y + r * 0.3) * big], fill=rgba(rgb("f2b632")))

    def twig(draw, x, y, turn, long, wide, colour, bend=0.0):
        """Returns the points along it, so that leaves can sit on them."""
        points = [(x, y, turn)]
        for _ in range(12):
            turn += bend / 12
            x, y = x + np.cos(turn) * long / 12, y + np.sin(turn) * long / 12
            points.append((x, y, turn))
        for k in range(12):
            draw.line([(a * big, b * big) for a, b, _ in points[k:k + 2]], fill=rgba(rgb(colour)), width=max(1, int(wide * big * (1 - k / 16))), joint="curve")
        return points

    def star(draw, x, y, turn, size, tone):
        """A leaf of a maple."""
        outline = [(0.0, -0.05), (0.35, -0.3), (0.2, -0.75), (0.55, -0.62), (0.62, -0.95), (0.85, -0.55), (0.95, -0.3), (1.12, -0.42), (1.2, -0.2), (1.62, 0)]
        outline += [(a, -b) for a, b in outline[::-1][1:]]
        c, s = np.cos(turn), np.sin(turn)
        at = lambda a, b: ((x + (a * c - b * s) * size) * big, (y + (a * s + b * c) * size) * big)
        half = len(outline) // 2
        draw.polygon([at(a, b) for a, b in outline[:half + 1]], fill=rgba(ramp(np.clip(tone, 0, 1), MAPLE)))
        draw.polygon([at(a, b) for a, b in outline[half:]] + [at(0, 0)], fill=rgba(ramp(np.clip(tone + 0.18, 0, 1), MAPLE)))
        for a, b in ((1.5, 0), (0.6, 0.85), (0.6, -0.85), (1.05, 0.36), (1.05, -0.36)):
            draw.line([at(0.05, 0), at(a, b)], fill=rgba(ramp(np.clip(tone + 0.45, 0, 1), MAPLE)), width=max(1, big // 2))

    MAPLE = ["5e0f0c", "a8241a", "d94a22", "f28a36", "ffd27a"]
    for n in range(9):
        picture = Image.new("RGBA", (PICTURE * big, PICTURE * big), (60, 110, 30, 0))
        draw = ImageDraw.Draw(picture)
        if n == 0:
            for layer, (many, reach) in enumerate(((26, 235), (24, 185), (22, 130), (20, 80))):
                for k in range(many):
                    shape(draw, (k + rng.uniform(-0.4, 0.4)) * PICTURE / many, -14, np.pi / 2 + rng.normal(0, 0.12), reach * rng.uniform(0.7, 1.12), 8.5, GREEN, 0.25 + layer * 0.14 + rng.uniform(-0.1, 0.12), 0.3)
        elif n == 1:
            for x, reach in ((48, 170), (120, 250), (205, 205)):
                vine(draw, x, reach, False)
        elif n == 2:
            for x, reach in ((60, 90), (118, 150), (165, 115), (208, 70), (92, 55)):
                draw.line([(x * big, PICTURE * big), ((x + 6) * big, (PICTURE - reach) * big)], fill=rgba(rgb("478a1e")), width=3 * big)
                shape(draw, x + 2, PICTURE - reach * 0.4, -np.pi / 2 + rng.choice([-0.8, 0.8]), 40, 7, GREEN, 0.55)
                flower(draw, x + 6, PICTURE - reach, 24)
        elif n == 3:
            for x, reach in ((70, 235), (180, 160)):
                vine(draw, x, reach, True)
        elif n == 5:
            for k in range(5):
                points = twig(draw, 128, 236, -np.pi / 2 + (k - 2) * 0.5, 185 - abs(k - 2) * 22, 3, "5a3322", rng.normal(0, 0.35))
                for i in (3, 5, 7, 9, 11, 12):
                    star(draw, *points[i][:2], points[i][2] + (0 if i == 12 else (1 if i % 4 == 1 else -1) * 0.8), rng.uniform(20, 28), rng.uniform(0.15, 0.7))
        elif n == 6:
            for k in range(7):
                points = twig(draw, 128, 240, -np.pi / 2 + (k - 3) * 0.42, 165 - abs(k - 3) * 14, 2.4, "6b5a34", rng.normal(0, 0.5))
                for i in range(3, 13):
                    for side in (-1, 1):
                        leaflets = twig(draw, *points[i][:2], points[i][2] + side * 0.95, 27, 1, "7c8038")
                        for j in range(2, 13, 2):
                            for other in (-1, 1): shape(draw, *leaflets[j][:2], leaflets[j][2] + other * 1.1, 9.5, 2.4, ["4a5a1c", "7d8c30", "aeb850", "dcdc8a"], rng.uniform(0.2, 0.85))
        elif n == 7:
            for k, (way, bend) in enumerate(((-0.35, 1.0), (-1.1, 0.8), (-np.pi / 2, 0.15), (-2.04, -0.8), (-2.79, -1.0))):
                points = twig(draw, 128, 214 if k != 2 else 230, way, 150 if k != 2 else 190, 4, "9a8a3c", bend)
                for i in range(1, 13):
                    for part in (0, 0.5):
                        x, y, t = points[i]
                        for side in (-1, 1): shape(draw, x - np.cos(t) * part * 12, y - np.sin(t) * part * 12, t + side * (1.05 - i * 0.035), (46 - abs(i - 5) * 3.4), 3.3, ["1e4a14", "3f7a22", "74a836", "b4d060"], rng.uniform(0.2, 0.8), 0.4)
        elif n == 8:
            for k in range(6):
                points = twig(draw, 128, 60 + k * 5, np.pi / 2 + (k - 2.5) * 0.6, 95, 1.8, "7a9a3a", rng.normal(0, 0.3))
                for i in (3, 5, 7, 9, 11, 12):
                    for side in (-1, 1): shape(draw, *points[i][:2], points[i][2] + side * rng.uniform(0.25, 0.75), rng.uniform(50, 76), 5, ["2f6a18", "58962a", "8cc044", "cce882"], rng.uniform(0.15, 0.85), 0.35)
        else:
            def root(x, y, turn, reach, wide, forks):
                for step in range(9):
                    turn += rng.normal(0, 0.28) + (np.pi / 2 - turn) * 0.15
                    a, b = x + np.cos(turn) * reach / 9, y + np.sin(turn) * reach / 9
                    w = max(1, int(wide * (1 - step / 11) * big))
                    draw.line([(x * big, y * big), (a * big, b * big)], fill=rgba(rgb("8f5233")), width=w)
                    draw.line([((x - wide * 0.2) * big, y * big), ((a - wide * 0.2) * big, b * big)], fill=rgba(rgb("d09a68")), width=max(1, w // 3))
                    x, y = a, b
                    if forks and step in (2, 4, 6):
                        root(x, y, turn + rng.choice([-1, 1]) * 0.8, reach * 0.5, wide * 0.6, forks - 1)
            for x in (40, 95, 150, 210):
                root(x, -4, np.pi / 2, rng.uniform(150, 245), 7, 2)
        a = np.asarray(picture, float)
        small = lambda v: v.reshape(PICTURE, big, PICTURE, big, -1).mean((1, 3))
        alpha = small(a[..., 3:] / 255)
        colour = small(a[..., :3] * a[..., 3:] / 255) / np.maximum(alpha, 1e-3)
        nearest = ndimage.distance_transform_edt(alpha[..., 0] < 0.02, return_distances=False, return_indices=True)
        row[:, n * PICTURE:(n + 1) * PICTURE] = np.concatenate([colour[tuple(nearest)], alpha * 255], -1)
    return row


def green_sheet():
    """The plants of textures.py as they were drawn, not as pixels, and above them what hangs."""
    global rng
    import textures
    textures.rng, rng = np.random.default_rng(77), np.random.default_rng(78)
    return np.concatenate([hanging(), textures.plants()])


def make(n):
    global rng
    rng = np.random.default_rng(9000 + n)
    look, relief, gems, *whole = TILES[n]()
    whole = whole[0] if whole else (look, relief)
    look, relief, *whole = [(np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8) for a in (look, relief, *whole[:2])]
    return n, look, relief, gems, whole


def preview(done, path):
    """Blocks as they stand in the light, to look at while working."""
    side, big = 300, 256
    pictures = []
    light = np.array([0.35, 0.8, 0.5])
    light /= np.linalg.norm(light)
    for n, look, relief, *_ in done:
        out = np.full((side * 2, side * 2, 3), 0.16)
        top = {1: None, 6: 61, 63: 1, 46: 76, 47: 77, 48: 78}.get(n)
        span = 1 if n in CRAFTED else 2
        c30, s30, a = np.cos(np.pi / 6), 0.5, 270.0
        yy, xx = np.mgrid[0:side * 2, 0:side * 2]
        px, py = xx - side, yy - side
        faces = ((np.array([[c30, 0], [s30, 1]]) * a, (0, 0), (0, 0, 1), (1, 0, 0)), )
        for kind in ("left", "right", "top"):
            if kind == "left":
                u, v = 1 + px / (c30 * a), None
                v = 1 - (py - px * s30 / c30 * 1) / a
                normal, right, up = np.array([-0.0, 0, 1]), np.array([1, 0, 0]), np.array([0, 1, 0])
            elif kind == "right":
                u = px / (c30 * a)
                v = 1 - (py + px * s30 / c30) / a
                normal, right, up = np.array([1, 0, 0]), np.array([0, 0, -1]), np.array([0, 1, 0])
            else:
                p, q = px / (c30 * a), -py / (s30 * a)
                u, v = (p + q) / 2, (q - p) / 2
                normal, right, up = np.array([0, 1, 0]), np.array([1, 0, 0]), np.array([0, 0, -1])
            inside = (u >= 0) & (u < 1) & (v >= 0) & (v < 1)
            l, r = (look, relief)
            if kind == "top" and top and top in LAST:
                l, r = LAST[top]
            shift = 0 if kind == "left" else 1 if kind == "right" and span == 2 else 0
            w = SIZE // (1 if (top == 61 and kind == "top") else span)
            tx, ty = np.clip((u * w).astype(int) + shift * w, 0, SIZE - 1), np.clip(SIZE - 1 - (v * w).astype(int), 0, SIZE - 1)
            c, m = l[ty, tx] / 255, r[ty, tx] / 255
            bx, by = m[..., 0] * 2 - 1, m[..., 1] * 2 - 1
            bz = np.sqrt(np.clip(1 - bx * bx - by * by, 0, 1))
            nn = bx[..., None] * right + by[..., None] * up + bz[..., None] * normal
            fall = np.clip(nn @ light, 0, 1)
            glow = 0 if n == 63 else 1 - c[..., 3:]
            shown = c[..., :3] ** 2.2 * (0.35 + 1.05 * fall[..., None]) + c[..., :3] ** 2.2 * glow
            out = np.where(inside[..., None], np.clip(shown, 0, 1) ** (1 / 2.2), out)
        pictures.append(out.reshape(side, 2, side, 2, 3).mean((1, 3)))
    columns = 6
    while len(pictures) % columns:
        pictures.append(np.full((side, side, 3), 0.16))
    rows = [np.concatenate(pictures[k:k + columns], 1) for k in range(0, len(pictures), columns)]
    Image.fromarray((np.concatenate(rows) * 255).astype(np.uint8)).save(path)


# Tiles no block has, for the pictures with all their gems. Sculpted.Whole has the same numbers.
WHOLE = {7: 20, 8: 21, 10: 22, 67: 23, 68: 24, 92: 25, 93: 26}
CRAFTED = {12, 14, 16, 18, 19, 29, 61, 62, 83, 84, 85, 86, 91, *range(94, 107), 108}
LAST = {}


def main(out, only):
    with ProcessPoolExecutor(4) as workers:
        done = list(workers.map(make, only or sorted(TILES, key=lambda n: n not in (10, 58, 67))))
    done.sort(key=lambda d: d[0])
    if only:
        LAST.update({n: (look, relief) for n, look, relief, *_ in done})
        preview(done, out)
        return
    sheets = [np.zeros((SIZE * GRID, SIZE * GRID, 4), np.uint8) for _ in range(2)] + [np.zeros((SIZE * MORE, SIZE * GRID, 4), np.uint8) for _ in range(2)]
    gems = {}
    done += [(WHOLE[d[0]], *d[4], None, None) for d in done if d[0] in WHOLE]
    for n, look, relief, shapes, _ in done:
        row, column = divmod(n, GRID)
        # Tile 0 is the bottom-left one, matching texture coordinates in Unity.
        more = row >= GRID
        row = GRID + MORE - 1 - row if more else GRID - 1 - row
        area = np.s_[row * SIZE:(row + 1) * SIZE, column * SIZE:(column + 1) * SIZE]
        sheets[2 * more][area], sheets[2 * more + 1][area] = look, relief
        if shapes:
            gems[n] = shapes
    Image.fromarray(green_sheet()).save(out / "sculpt_plants.png")
    for sheet, name in zip(sheets, ("sculpt", "sculpt_relief", "sculpt_more", "sculpt_more_relief")):
        Image.fromarray(sheet).save(out / f"{name}.png")
    # One line a gem: tile, cell, then nine numbers to a triangle.
    lines = [" ".join([str(n), str(g["cell"])] + [f"{w:g}" for face in g["faces"] for p in face for w in p]) for n, shapes in sorted(gems.items()) for g in shapes]
    (out / "sculpt_gems.txt").write_text("\n".join(lines) + "\n")


if __name__ == "__main__":
    main(Path(sys.argv[1]), [int(n) for n in sys.argv[2:]])
