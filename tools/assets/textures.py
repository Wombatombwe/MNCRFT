"""Draws the block textures, their relief, plants and cracks. Usage: textures.py OUT_DIR

A natural tile covers two by two blocks and joins itself and its relatives without a seam; a crafted one covers one block.
blocks.png: colour; alpha is 0 where the surface glows (for the side of grass: where the grass is).
relief.png: normal x and y, gloss, height."""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

SIZE, GRID = 256, 8
HALF = SIZE // 2
rng = np.random.default_rng(1207)
Y, X = np.mgrid[0:SIZE, 0:SIZE].astype(float)


def rgb(hex_colour):
    return np.array([int(hex_colour[k:k + 2], 16) for k in (0, 2, 4)], float)


def unit(a):
    return (a - a.min()) / (np.ptp(a) or 1)


def smooth(a, low, high):
    a = np.clip((a - low) / (high - low), 0, 1)
    return a * a * (3 - 2 * a)


def noise(across, down=None):
    """Tileable value noise, 0..1."""
    down = down or across
    grid = rng.random((down, across))

    def axis(n):
        p = (np.arange(SIZE) + 0.5) * n / SIZE
        i = p.astype(int)
        f = p - i
        return i, (i + 1) % n, f * f * f * (f * (f * 6 - 15) + 10)
    (i, j, f), (k, m, g) = axis(down), axis(across)
    top = grid[np.ix_(i, k)] * (1 - g) + grid[np.ix_(i, m)] * g
    low = grid[np.ix_(j, k)] * (1 - g) + grid[np.ix_(j, m)] * g
    return top * (1 - f[:, None]) + low * f[:, None]


def cloudy(across, down=None, octaves=5, fall=0.5):
    down = down or across
    total = sum(fall ** n * noise(min(across << n, SIZE), min(down << n, SIZE)) for n in range(octaves))
    return unit(total)


def warp(a, strength, cells=6):
    """Bends straight shapes, so that they look grown and not drawn."""
    dx, dy = (cloudy(cells, octaves=3) - 0.5) * strength, (cloudy(cells, octaves=3) - 0.5) * strength
    return ndimage.map_coordinates(a, [Y + dy, X + dx], order=1, mode="grid-wrap")


def cells(count, stretch=1.0):
    """Nearest and second nearest of scattered points: distances in texels and the number of the nearest."""
    side = int(np.ceil(np.sqrt(count)))
    points = [((i + rng.random()) * SIZE / side, (j + rng.random()) * SIZE / side) for i in range(side) for j in range(side)]
    d = np.stack([np.hypot((X - px + HALF) % SIZE - HALF, ((Y - py + HALF) % SIZE - HALF) * stretch) for px, py in points])
    order = np.sort(d, axis=0)
    return order[0], order[1], d.argmin(0), len(points)


def paint(value, colours):
    """Runs 0..1 smoothly through the colours."""
    stops = np.linspace(0, 1, len(colours))
    palette = np.array([rgb(c) for c in colours])
    return np.stack([np.interp(value, stops, palette[:, k]) for k in range(3)], -1)


# How many texels make one painted pixel. Small enough to keep every stone and blade, large enough to be seen up close.
PIXEL = 2


def squares(a, size=None):
    """The mean of every painted pixel."""
    size = size or PIXEL
    h, w = a.shape[0] // size, a.shape[1] // size
    return a.reshape(h, size, w, size, -1).mean((1, 3)).reshape(h, w, *a.shape[2:])


def enlarge(a, size=None):
    size = size or PIXEL
    return a.repeat(size, 0).repeat(size, 1)


def few_colours(a, count):
    """Clear colours instead of soft runs."""
    picture = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
    return np.asarray(picture.quantize(count, Image.MEDIANCUT, kmeans=3, dither=Image.NONE).convert("RGB"), float)


def tile(height, colour, gloss=0.15, glow=0.0, depth=1.0, wrap=True):
    """A detailed picture with a detailed relief, its colours laid in small clear squares like on the figures."""
    colour, light, relief = relief_of(height, colour, gloss, glow, depth, wrap)
    c = squares(colour)
    mode = "grid-wrap" if wrap else "nearest"
    # Averages are flat: give the squares their contrast back.
    c = c + (c - np.stack([ndimage.gaussian_filter(c[..., k], 1.5, mode=mode) for k in range(3)], -1)) * 0.35
    return enlarge(few_colours(c, 48)), light, relief


def relief_of(height, colour, gloss=0.15, glow=0.0, depth=1.0, wrap=True):
    """Height and colour in, everything the shader needs out. Hollows are darker, ridges a little lighter."""
    mode = "grid-wrap" if wrap else "nearest"
    hollow = height - ndimage.gaussian_filter(height, 5, mode=mode)
    fine = height - ndimage.gaussian_filter(height, 1.6, mode=mode)
    colour = colour * np.clip(1 + hollow * 1.1 + fine * 1.2, 0.45, 1.35)[..., None]
    bump = height * 9 * depth
    dx = ndimage.sobel(bump, 1, mode=mode) / 8
    dy = ndimage.sobel(bump, 0, mode=mode) / 8
    size = np.sqrt(dx * dx + dy * dy + 1)
    relief = np.stack([-dx / size * 0.5 + 0.5, dy / size * 0.5 + 0.5, np.broadcast_to(gloss, height.shape), 1 - (1 - np.clip(height, 0, 1)) * min(depth, 1)], -1)
    return colour, np.broadcast_to(np.asarray(glow, float), height.shape), relief


# ---- Ground

def rock_height():
    big = cloudy(3, octaves=6, fall=0.55)
    near, second, which, count = cells(20)
    slabs = rng.random(count)[which]
    crack = warp(smooth(second - near, 0, 5), 12)
    return unit(big * 0.55 + warp(slabs, 10) * 0.3) * (0.62 + 0.38 * crack), crack


ROCK = None


def rock():
    """The same stone lies under every ore, so they join."""
    global ROCK
    if ROCK is None:
        height, crack = rock_height()
        tone = np.clip(height * 0.75 + cloudy(5, octaves=6, fall=0.7) * 0.4 - 0.08, 0, 1)
        colour = paint(tone, ["3b3e46", "53565f", "686b74", "7d8088", "989a9f"])
        warm = smooth(cloudy(3, octaves=4), 0.5, 0.9)[..., None] * 0.22
        ROCK = height, colour * (1 - warm) + rgb("7a6d5c") * warm
    return ROCK


def stone():
    height, colour = rock()
    return tile(height, colour, 0.16 + 0.14 * height)


EARTH = None


def earth():
    global EARTH
    if EARTH is None:
        height = cloudy(6, octaves=6, fall=0.68) * 0.65
        tone = np.clip(height * 1.25 + (cloudy(20, octaves=4, fall=0.8) - 0.5) * 0.45, 0, 1)
        colour = paint(tone, ["2f2018", "452f22", "5b4030", "70503a", "8a674b"])
        near, second, which, count = cells(120)
        size = (rng.random(count) ** 3 * 9)[which]
        pebble = np.sqrt(np.clip(1 - (near / np.maximum(size, 0.1)) ** 2, 0, 1)) * (size > 3)
        grey = paint(rng.random(count)[which], ["6b5f55", "8b8075", "a39788"])
        mask = smooth(pebble, 0, 0.35)[..., None]
        EARTH = np.maximum(height, pebble * (0.45 + size / 18)), colour * (1 - mask) + grey * mask
    return EARTH


def dirt():
    height, colour = earth()
    return tile(height, colour, 0.06, depth=1.2)


def strokes(count, length, width, colours, lean=None, fat=None):
    """Blades or leaves laid one over another; later ones are higher and lighter."""
    big = 2
    colour = Image.new("RGB", (SIZE * big, SIZE * big), tuple(int(v) for v in rgb(colours[0]) * 0.55))
    height = Image.new("L", (SIZE * big, SIZE * big), 0)
    pc, ph = ImageDraw.Draw(colour), ImageDraw.Draw(height)
    for n in range(count):
        age = n / count
        x, y = rng.random(2) * SIZE
        turn = rng.random() * 2 * np.pi if lean is None else rng.normal(lean, 0.5)
        reach = rng.uniform(*length)
        dx, dy = np.cos(turn), np.sin(turn)
        w = rng.uniform(*width)
        shade = np.clip(age * 0.75 + rng.normal(0.08, 0.13), 0, 1)
        fill = tuple(int(v) for v in paint(np.array([shade]), colours)[0])
        light = tuple(int(min(255, v * 1.22)) for v in fill)
        level = int(np.clip(40 + age * 190 + rng.normal(0, 12), 0, 255))
        middle = 0.45 if fat else 0.3
        shape = [(0, 0), (middle, w), (1, 0), (middle, -w)]
        for ox in (-SIZE, 0, SIZE):
            for oy in (-SIZE, 0, SIZE):
                if not (-30 < x + ox < SIZE + 30 and -30 < y + oy < SIZE + 30):
                    continue
                at = [((x + ox + dx * a * reach - dy * b) * big, (y + oy + dy * a * reach + dx * b) * big) for a, b in shape]
                pc.polygon(at, fill=fill)
                ph.polygon(at, fill=level)
                pc.line([at[0], at[2]], fill=light, width=1)
                ph.line([at[0], at[2]], fill=min(255, level + 16), width=1)
    small = (SIZE, SIZE)
    return np.asarray(height.resize(small, Image.BOX), float) / 255, np.asarray(colour.resize(small, Image.BOX), float)


GREEN = ["20371b", "315225", "446d32", "588542", "789f58"]


def grass():
    height, colour = strokes(9500, (7, 16), (0.6, 1.25), GREEN)
    dry = smooth(cloudy(4, octaves=4), 0.55, 0.95)[..., None] * 0.35
    return tile(height, colour * (1 - dry) + rgb("7f7f40") * dry, 0.1, depth=0.75)


def leaves():
    height, colour = strokes(1500, (13, 24), (3.4, 6), ["1a3216", "2a4c20", "3c672b", "528238", "71a047"], fat=True)
    return tile(height, colour, 0.28, depth=1.3)


def grass_side():
    """Blades that hang over the edge of the earth: alpha says where. The upper and the lower half are alike."""
    _, colour = strokes(9500, (7, 16), (0.6, 1.25), GREEN)
    height, hang = np.zeros((SIZE, SIZE)), np.zeros((SIZE, SIZE))
    big = 4
    mask = Image.new("L", (SIZE * big, HALF * big), 0)
    draw = ImageDraw.Draw(mask)
    lengths = 15 + 16 * unit(noise(12)[0] + 0.5 * noise(40)[0])
    for n in range(330):
        x = rng.random() * SIZE
        reach = lengths[int(x)] * rng.uniform(0.6, 1.35)
        lean, w = rng.normal(0, 3), rng.uniform(1.6, 3)
        for ox in (-SIZE, 0, SIZE):
            draw.polygon([((x + ox - w) * big, 0), ((x + ox + w) * big, 0), ((x + ox + lean) * big, reach * big)], fill=255)
    one = np.asarray(mask.resize((SIZE, HALF), Image.BOX), float) / 255
    hang[:HALF], hang[HALF:] = one, one
    colour[HALF:] = colour[:HALF]
    down = (Y % HALF) / 32
    colour = colour * (1.08 - 0.45 * np.clip(down, 0, 1))[..., None]
    height = np.asarray(colour.sum(-1)) / 500
    colour, _, relief = tile(height, colour, 0.12)
    return colour, 1 - enlarge((squares(hang) > 0.45).astype(float)), relief


def cobbles(count, colours, grout, gloss, roundness=1.0):
    near, second, which, number = cells(count)
    edge = second - near
    height = warp(np.sqrt(np.clip(edge / (SIZE / np.sqrt(count)) * 1.7, 0, 1)), 5, 10) * roundness
    rough = cloudy(12, octaves=5, fall=0.65)
    tone = np.clip(rng.random(number)[which] * 0.65 + rough * 0.45, 0, 1)
    colour = paint(tone, colours)
    between = 1 - smooth(edge, 1.5, 6)[..., None]
    return tile(np.clip(height * 0.85 + rough * 0.18, 0, 1), colour * (1 - between) + rgb(grout) * between, gloss, depth=1.3)


def timber():
    ridges = warp(np.abs(noise(26, 3) * 2 - 1), 16, 5)
    height = np.clip(ridges * 0.75 + cloudy(40, 6, 4) * 0.35, 0, 1)
    colour = paint(np.clip(height * 0.9 + cloudy(5, octaves=4) * 0.2, 0, 1), ["241811", "3b291d", "523b2a", "6b4f38", "8a6b4e"])
    moss = smooth(cloudy(4, octaves=5), 0.66, 0.9)[..., None] * 0.25
    return tile(height, colour * (1 - moss) + rgb("4c5a2c") * moss, 0.08, depth=1.4)


def timber_end():
    r = np.hypot(X - 127.5, Y - 127.5) + (cloudy(5, octaves=4) - 0.5) * 14
    rings = 0.5 + 0.5 * np.sin(r * 0.42)
    crack = np.clip(1 - np.abs((np.arctan2(Y - 127.5, X - 127.5) * 5 / np.pi + noise(6)) % 1 - 0.5) * 14, 0, 1) * smooth(r, 20, 90) * 0.5
    bark = smooth(np.maximum(np.abs(X - 127.5), np.abs(Y - 127.5)) + (noise(14) - 0.5) * 10, 106, 114)
    height = np.clip(0.55 + rings * 0.18 - crack * 0.5 + cloudy(30, octaves=3) * 0.12, 0, 1) * (1 - bark) + bark * cloudy(20, octaves=4)
    colour = paint(rings * 0.6 + cloudy(8, octaves=4) * 0.4, ["7d5836", "9c7146", "bb8f5e", "d1aa78"]) * (1 - crack[..., None] * 0.7)
    return tile(height, colour * (1 - bark[..., None]) + rgb("3b291d") * bark[..., None], 0.1, wrap=False)


SHALE = None


def shale():
    global SHALE
    if SHALE is None:
        rows = warp(noise(2, 22) * 0.6 + noise(3, 46) * 0.4, 14, 4)
        step = np.round(rows * 9) / 9
        height = unit(step * 0.75 + cloudy(5, 20, 5, 0.6) * 0.35)
        colour = paint(np.clip(step * 0.55 + cloudy(4, 14, 5, 0.7) * 0.5, 0, 1), ["1d2532", "2a3646", "394859", "4b5d70", "667b8e"])
        SHALE = height, colour
    return SHALE


def slate():
    height, colour = shale()
    return tile(height, colour, 0.3 + 0.2 * height)


def nuggets(base, colours, gloss, glow=0.0, spots=7, size=(9, 17), facets=True, sharp=1.0):
    """Lumps in the middle of each of the four blocks, so that no lump is ever cut."""
    height, colour = base[0].copy() * 0.8, base[1].copy()
    shine, light = np.full((SIZE, SIZE), 0.2), np.zeros((SIZE, SIZE))
    for block in range(4):
        cx, cy = HALF * (block % 2) + 64, HALF * (block // 2) + 64
        spread = [(rng.uniform(-40, 40), rng.uniform(-40, 40)) for _ in range(spots)]
        for px, py in spread:
            r = rng.uniform(*size)
            dx, dy = X - cx - px, Y - cy - py
            # A lump is the lowest of several slanted planes, which gives flat facets.
            planes = [r - (dx * np.cos(a) + dy * np.sin(a)) * rng.uniform(0.85, 1.25) for a in np.arange(6) * np.pi / 3 + rng.uniform(0, 1)]
            stack = np.stack(planes)
            rise = stack.min(0) / r
            inside = rise > 0
            face = stack.argmin(0)
            tones = rng.random(6)
            tone = np.clip(tones[face] * 0.7 + 0.15 + (cloudy(24, octaves=2) - 0.5) * 0.25 + (rise > 0.62) * 0.2, 0, 1)
            colour[inside] = paint(tone, colours)[inside]
            height[inside] = np.maximum(height, 0.55 + np.minimum(rise, 0.62) * 0.7 * sharp)[inside]
            shine[inside] = gloss
            light[inside] = glow * (0.35 + 0.65 * tone[inside])
            rim = (rise > -0.22) & ~inside
            colour[rim] *= 0.55
            height[rim] *= 0.6
    soft = lambda a: ndimage.gaussian_filter(a, (0.8, 0.8, 0) if a.ndim == 3 else 0.8, mode="grid-wrap")
    return tile(np.clip(soft(height), 0, 1), soft(colour), soft(shine), soft(light), depth=1.3)


def basalt():
    near, second, which, count = cells(26)
    edge = warp(second - near, 8)
    rough = cloudy(8, octaves=6, fall=0.62)
    height = np.clip(smooth(edge, 0, 9) * (0.5 + rng.random(count)[which] * 0.3) + rough * 0.25, 0, 1)
    colour = paint(np.clip(rough * 0.7 + rng.random(count)[which] * 0.35, 0, 1), ["131117", "211e26", "302b35", "443d49"])
    # Heat shows in some of the cracks.
    heat = (1 - smooth(edge, 0.5, 4.5)) * smooth(cloudy(4, octaves=3), 0.5, 0.72)
    return tile(height, colour * (1 - heat[..., None]) + rgb("ff6a1c") * heat[..., None], 0.4, heat * 0.55, depth=1.3)


# ---- Crafted blocks: one tile is one block

def frame(width):
    """Texels from the edge of the block, up to a width, as 0..1."""
    return np.clip(np.minimum(np.minimum(X, SIZE - 1 - X), np.minimum(Y, SIZE - 1 - Y)) / width, 0, 1)


def planks(count, colours, upright=False):
    along, across = (Y, X) if upright else (X, Y)
    size = SIZE / count
    which, place = (across // size).astype(int), across % size
    gap = np.clip(np.minimum(place, size - 1 - place) / 5, 0, 1)
    height, tone = np.zeros((SIZE, SIZE)), np.zeros((SIZE, SIZE))
    for n in range(count):
        grain = cloudy(3, 48, 4, 0.7) if not upright else cloudy(48, 3, 4, 0.7)
        grain = np.roll(warp(grain, 18, 3), int(rng.random() * SIZE), 1)
        here = which == n
        height[here], tone[here] = grain[here], (grain * 0.65 + rng.uniform(0, 0.35))[here]
    height = np.sqrt(gap) * (0.62 + height * 0.3)
    return height, paint(np.clip(tone, 0, 1), colours) * (0.35 + 0.65 * smooth(gap, 0, 0.8))[..., None]


def lay(under, mask, height, colour, gloss):
    """Puts one thing on another."""
    h, c, g = under
    m = mask[..., None]
    return h * (1 - mask) + height * mask, c * (1 - m) + colour * m, g * (1 - mask) + gloss * mask


def metal(tone="8b8f98", dark="4a4d55"):
    scratch = cloudy(4, 50, 4, 0.7) * 0.5 + cloudy(9, octaves=5) * 0.5
    rust = smooth(cloudy(7, octaves=5), 0.62, 0.8)[..., None] * 0.5
    return paint(scratch, [dark, tone, "b9bcc2"]) * (1 - rust) + rgb("7a4a2c") * rust


def bolts(places, r=8):
    d = np.min([np.hypot(X - x, Y - y) for x, y in places], 0)
    return np.sqrt(np.clip(1 - (d / r) ** 2, 0, 1))


def support():
    height, colour = planks(4, ["4f341d", "6f4c2c", "8d6540", "ad8458"], upright=True)
    whole = (height, colour, np.full((SIZE, SIZE), 0.15))
    for middle in (34, 221):
        band = smooth(np.abs(Y - middle), 21, 18)
        whole = lay(whole, band, 0.93, metal(), 0.6)
    top = bolts([(x, y) for x in (30, 95, 160, 225) for y in (34, 221)])
    whole = lay(whole, (top > 0).astype(float), 0.93 + top * 0.07, metal("a5a9b2", "6b6f78"), 0.7)
    return tile(whole[0], whole[1], whole[2], wrap=False, depth=1.2)


def masonry(rows, columns, colours, gap="201e24", shift=True):
    high, wide = SIZE / rows, SIZE / columns
    row = (Y // high).astype(int)
    x = (X + (row % 2) * wide / 2 * shift) % SIZE
    column = (x // wide).astype(int)
    px, py = x % wide, Y % high
    edge = np.minimum(np.minimum(px, wide - 1 - px), np.minimum(py, high - 1 - py)) + (cloudy(16, octaves=3) - 0.5) * 5
    rough = cloudy(9, octaves=6, fall=0.62)
    height = smooth(edge, 0, 9) * (0.72 + rough * 0.28)
    tone = np.clip(rough * 0.6 + rng.random((rows, columns))[row, column] * 0.4, 0, 1)
    mortar = 1 - smooth(edge, 1, 5)[..., None]
    return height, paint(tone, colours) * (1 - mortar) + rgb(gap) * mortar


def hearth():
    """A stone oven full of embers."""
    height, colour = masonry(4, 2, ["3a3c43", "53565e", "6d7078", "8a8c92"])
    inside = smooth(np.maximum(np.abs(X - 127.5), np.abs(Y - 127.5)) + (noise(9) - 0.5) * 12, 84, 78)
    near, second, which, count = cells(60)
    ember = np.clip(1.15 - (second - near) / 16, 0, 1)
    fire = paint(np.clip(ember * 0.75 + cloudy(5, octaves=4) * 0.45 - 0.1, 0, 1), ["2a0d08", "7a1f0c", "e0531a", "ff9a2e", "ffe08a"])
    rim = smooth(np.maximum(np.abs(X - 127.5), np.abs(Y - 127.5)), 96, 90) * (1 - inside)
    colour = colour * (1 - rim[..., None] * 0.6)
    whole = lay((height, colour, np.full((SIZE, SIZE), 0.2)), inside, smooth(second - near, 0, 9) * 0.45, fire, 0.2)
    return tile(whole[0], whole[1], whole[2], inside * smooth(fire.max(-1), 90, 240), depth=1.3, wrap=False)


def boards(colours=("6f4c2c", "8d6540", "a87d50", "c49a68")):
    height, colour = planks(4, list(colours))
    whole = (height, colour, np.full((SIZE, SIZE), 0.18))
    nails = bolts([(x, y) for x in (14, 241) for y in (32, 96, 160, 224)], 5)
    whole = lay(whole, (nails > 0).astype(float), 0.9 + nails * 0.1, metal("6f727a", "34363c"), 0.6)
    return tile(whole[0], whole[1], whole[2], wrap=False)


def growth():
    """What heals the deep: strands wound over each other, with a cold light between them."""
    global rng
    before, rng = rng, np.random.default_rng(77)
    height, tone = np.zeros((SIZE, SIZE)), np.zeros((SIZE, SIZE))
    colour = paint(cloudy(8), ["07100f", "0f1f1d", "173330"])
    glow = smooth(cloudy(4, octaves=3), 0.25, 0.7) * 0.9
    colour = colour * (1 - glow[..., None]) + rgb("3fd8bc") * glow[..., None]
    fibre = cloudy(24, 24, 3, 0.7)
    strands = 30
    for n in range(strands):
        x, y, angle, r = *rng.uniform(0, SIZE, 2), rng.uniform(0, 2 * np.pi), rng.uniform(11, 14) - 6 * n / strands
        near = np.full((SIZE, SIZE), 1e9)
        turn = 0
        for _ in range(46):
            near = np.minimum(near, np.hypot((X - x + HALF) % SIZE - HALF, (Y - y + HALF) % SIZE - HALF))
            turn = turn * 0.85 + rng.normal(0, 0.09)
            angle += turn
            x, y = x + np.cos(angle) * 5, y + np.sin(angle) * 5
        round_ = np.sqrt(np.clip(1 - (near / r) ** 2, 0, 1))
        # A strand throws a shadow on what lies under it.
        shade = 1 - 0.6 * smooth(near, r + 7, r)
        colour, glow, height = colour * shade[..., None], glow * shade, height * (0.6 + 0.4 * shade)
        inside = near < r
        look = np.clip(round_ * 0.75 + fibre * 0.35 - 0.2 + 0.2 * n / strands, 0, 1)
        colour[inside] = paint(look, rng.choice([["15120f", "2b251d", "453b2c", "655841"], ["121814", "243127", "3b4c38", "5a6d4c"]]))[inside]
        glow[inside] = 0
        height[inside] = (0.25 + 0.35 * n / strands + 0.4 * round_)[inside]
    rng = before
    return tile(np.clip(height, 0, 1), colour, 0.2, glow, depth=1.3)


def chest():
    height, colour = planks(5, ["4a2f18", "68451f", "85592f", "a87846"])
    whole = (height, colour, np.full((SIZE, SIZE), 0.25))
    iron = 1 - smooth(frame(26), 0.9, 1)
    iron = np.maximum(iron, smooth(np.abs(Y - 100), 11, 8))
    whole = lay(whole, iron, 0.92, metal("6f727a", "34363c"), 0.6)
    top = bolts([(x, y) for x in (13, 90, 165, 242) for y in (13, 242)] + [(x, y) for x in (13, 242) for y in (60, 128, 190)], 7)
    whole = lay(whole, (top > 0).astype(float), 0.93 + top * 0.07, metal(), 0.7)
    lock = smooth(np.maximum(np.abs(X - 127.5), np.abs(Y - 112) * 0.8), 27, 24)
    gold = paint(cloudy(6, octaves=5), ["8a5f1c", "c9983a", "f3d078"])
    whole = lay(whole, lock, 0.98, gold, 0.85)
    hole = np.maximum(smooth(np.hypot(X - 127.5, Y - 106), 9, 7), (np.abs(X - 127.5) < 3.5) * ((Y > 106) & (Y < 126)))
    whole = lay(whole, hole, 0.3, rgb("120d08"), 0.1)
    return tile(whole[0], whole[1], whole[2], wrap=False)


HALL = None


def hall():
    global HALL
    if HALL is None:
        height, colour = masonry(2, 1, ["2c2836", "3f394b", "554e62", "6f677b"], "15131a")
        HALL = height, colour
    return HALL


def vault():
    height, colour = hall()
    return tile(height, colour, 0.35)


def rune():
    height, colour = hall()
    lines = [((128, 44), (128, 212)), ((128, 88), (76, 52)), ((128, 88), (180, 52)), ((60, 128), (196, 128)), ((128, 168), (76, 206)), ((128, 168), (180, 206)), ((60, 128), (92, 96)), ((196, 128), (164, 96))]
    d = np.full((SIZE, SIZE), 1e9)
    for (ax, ay), (bx, by) in lines:
        vx, vy = bx - ax, by - ay
        k = np.clip(((X - ax) * vx + (Y - ay) * vy) / (vx * vx + vy * vy), 0, 1)
        d = np.minimum(d, np.hypot(X - ax - k * vx, Y - ay - k * vy))
    d += (cloudy(20, octaves=3) - 0.5) * 3
    cut = smooth(d, 9, 6)
    fire = paint(np.clip(1 - d / 8, 0, 1), ["8a2a0c", "f2701f", "ffcf7a"])
    halo = np.exp(-d / 13)[..., None] * 0.5
    colour = colour * (1 - halo) + rgb("a03c14") * halo
    m = cut[..., None]
    return tile(height * (1 - cut * 0.55), colour * (1 - m) + fire * m, 0.35, cut)


def heart():
    near, second, which, count = cells(18)
    edge = second - near
    glow = np.clip(1.15 - np.hypot(X - 127.5, Y - 127.5) / 150, 0, 1)
    tone = np.clip(glow * 0.6 + rng.random(count)[which] * 0.35 + (1 - smooth(edge, 0, 5)) * 0.35, 0, 1)
    colour = paint(tone, ["3a0814", "861526", "d8322e", "ff7a3a", "ffe0a0"])
    return tile(smooth(edge, 0, 16) * (0.6 + rng.random(count)[which] * 0.4), colour, 0.85, tone ** 1.5, wrap=False)


# Order follows the Block enum; the last places in the atlas belong to special faces.
SIDE_OF_GRASS, RUNE, END_OF_TIMBER = GRID * GRID - 1, GRID * GRID - 2, GRID * GRID - 3
COAL = ["08090b", "15161a", "2b2d33", "5a5e68"]
TILES = {
    1: grass, 2: dirt, 3: stone,
    4: lambda: cobbles(150, ["57504b", "716962", "8d847b", "aba197"], "2c2724", 0.15),
    5: lambda: cobbles(34, ["43464e", "5b5f68", "747881", "92959c"], "1d1f23", 0.18),
    6: timber,
    7: lambda: nuggets(rock(), COAL, 0.6, spots=8),
    8: lambda: nuggets(rock(), ["7a4128", "b56f48", "e0a478", "ffe0bd"], 0.8, spots=7, size=(8, 14)),
    9: slate,
    10: lambda: nuggets(shale(), ["11667f", "2aa7c4", "78e4f2", "e4fdff"], 0.95, 0.75, spots=6, size=(10, 19)),
    11: basalt, 12: heart,
    13: lambda: cobbles(22, ["0c0c10", "17171c", "25252c", "383841"], "030304", 0.35),
    14: support, 16: hearth, 17: leaves, 18: chest, 19: vault, 29: boards, 30: growth,
    SIDE_OF_GRASS: grass_side, RUNE: rune, END_OF_TIMBER: timber_end,
}


# ---- The blocks of the many lands. Drawn last, so that the pictures above stay as they are.

def sand(colours=("b99a5f", "d0b377", "dfc68c", "ecd9a8")):
    """Low ripples of the wind and single grains."""
    ripple = 0.5 + 0.5 * np.sin((Y * 9 / SIZE + warp(noise(3), 20) * 1.6) * 2 * np.pi)
    height = np.clip(0.15 + ripple * 0.2 + cloudy(6, octaves=6, fall=0.75) * 0.4, 0, 1)
    tone = np.clip(height * 0.8 + (cloudy(64, octaves=2) - 0.5) * 0.5 + 0.1, 0, 1)
    return tile(height, paint(tone, list(colours)), 0.08, depth=0.7)


def layered(colours, rows=9, gap=0.8):
    """Rock laid down in beds."""
    where = Y * rows / SIZE + (warp(noise(4, 2), 30) - 0.5) * 0.9
    bed = np.floor(where).astype(int) % rows
    inside = where % 1
    edge = np.minimum(inside, 1 - inside)
    rough = cloudy(9, 18, 5, 0.65)
    tone = np.clip(rng.random(rows)[bed] * 0.5 + rough * 0.6, 0, 1)
    height = np.clip(smooth(edge, 0, 0.16) * 0.6 + rng.random(rows)[bed] * 0.15 + rough * 0.3, 0, 1)
    colour = paint(tone, colours) * (gap + (1 - gap) * smooth(edge, 0.0, 0.1))[..., None]
    return tile(height, colour, 0.1, depth=1.2)


def baked(colours):
    """Ground that the sun has dried and split."""
    near, second, which, count = cells(24)
    crack = 1 - smooth(warp(second - near, 9), 0, 3)
    rough = cloudy(6, octaves=6, fall=0.62)
    tone = np.clip(rough * 0.75 + rng.random(count)[which] * 0.3, 0, 1)
    return tile(np.clip(0.5 + rough * 0.4 - crack * 0.25, 0, 1), paint(tone, colours) * (1 - crack * 0.28)[..., None], 0.08, depth=0.9)


def snow():
    height = np.clip(cloudy(4, octaves=5, fall=0.5) * 0.8 + cloudy(50, octaves=2) * 0.15, 0, 1)
    glint = smooth(noise(120), 0.93, 1)
    colour = paint(np.clip(height * 1.1, 0, 1), ["bccde2", "d6e2f0", "e9f1f8", "fbfdff"]) + glint[..., None] * 14
    return tile(height, colour, 0.3 + glint * 0.6, depth=0.8)


def ice(colours=("3f7fb4", "6aa9d6", "9ccdec", "d5effb"), glow=0.0):
    big = cloudy(3, octaves=5, fall=0.6)
    near, second, which, count = cells(13)
    line = warp(second - near, 14)
    vein = 1 - smooth(line, 0, 3.2)
    tone = np.clip(big * 0.7 + rng.random(count)[which] * 0.25 + vein * 0.4, 0, 1)
    light = (vein * 0.4 + smooth(big, 0.45, 0.9)) * glow
    return tile(np.clip(0.6 + big * 0.25 - vein * 0.25, 0, 1), paint(tone, list(colours)), 0.92, np.clip(light, 0, 1), depth=0.8)


def mud():
    height = np.clip(cloudy(5, octaves=5, fall=0.55) * 0.9, 0, 1)
    wet = 1 - smooth(height, 0.3, 0.5)
    return tile(height, paint(np.clip(height + (cloudy(30, octaves=3) - 0.5) * 0.3, 0, 1), ["211b14", "34291d", "4a3a28", "64503a"]), 0.12 + wet * 0.75, depth=1.1)


MOSSY = ["182b14", "2a451c", "426427", "638a35", "8fae52"]


def moss():
    """Soft cushions of short threads."""
    height, colour = strokes(9000, (3, 8), (0.8, 1.6), MOSSY)
    near, second, which, count = cells(40)
    cushion = warp(np.sqrt(np.clip((second - near) / 30, 0, 1)), 8, 8)
    colour = colour * (0.62 + 0.5 * cushion)[..., None]
    return tile(np.clip(height * 0.45 + cushion * 0.55, 0, 1), colour, 0.1, depth=1.1)


def bark(colours, ridges=26, warping=16, moss_colour=None):
    height = np.clip(warp(np.abs(noise(ridges, 3) * 2 - 1), warping, 5) * 0.75 + cloudy(40, 6, 4) * 0.35, 0, 1)
    colour = paint(np.clip(height * 0.9 + cloudy(5, octaves=4) * 0.2, 0, 1), colours)
    if moss_colour:
        some = smooth(cloudy(4, octaves=5), 0.62, 0.85)[..., None] * 0.5
        colour = colour * (1 - some) + rgb(moss_colour) * some
    return tile(height, colour, 0.08, depth=1.3)


def birch():
    """White paper with black eyes."""
    skin = cloudy(3, 20, 4, 0.6)
    height, colour = 0.7 + skin * 0.2, paint(skin, ["b9b4a6", "d8d4c8", "ece9e0", "f7f5ef"])
    for _ in range(46):
        x, y, w, h = *rng.uniform(0, SIZE, 2), rng.uniform(7, 24), rng.uniform(1.2, 3.6)
        d = (((X - x + HALF) % SIZE - HALF) / w) ** 2 + (((Y - y + HALF) % SIZE - HALF) / h) ** 2
        mark = np.clip(1.4 - d, 0, 1)
        colour = colour * (1 - mark[..., None] * 0.9) + rgb("26211e") * mark[..., None] * 0.9
        height = height - mark * 0.25
    return tile(np.clip(height, 0, 1), colour, 0.2, depth=0.9)


def crown(colours, count=1500, length=(13, 24), width=(3.4, 6), gloss=0.24):
    height, colour = strokes(count, length, width, colours, fat=True)
    return tile(height, colour, gloss, depth=1.3)


def cactus():
    """Ribs from top to bottom and thorns on them."""
    place = X * 8 / SIZE % 1
    rib = np.sin(place * np.pi)
    height = np.clip(rib * 0.8 + cloudy(20, octaves=3) * 0.15, 0, 1)
    colour = paint(np.clip(height * 0.85 + cloudy(6, octaves=4) * 0.2, 0, 1), ["17331d", "27502b", "3d7038", "619450"])
    for column in range(8):
        for row in range(8):
            cx, cy = (column + 0.5) * SIZE / 8, (row + 0.5 * (column % 2) + 0.3) * SIZE / 8
            for turn in np.linspace(0, 2 * np.pi, 7)[:-1]:
                for step in range(1, 8):
                    ix, iy = int(cx + np.cos(turn) * step) % SIZE, int(cy + np.sin(turn) * step) % SIZE
                    colour[iy, ix] = rgb("efe6bf")
    return tile(height, colour, 0.3, depth=1.1)


def mycelium():
    height, colour = earth()
    threads = np.zeros((SIZE, SIZE))
    for n in range(4):
        threads = np.maximum(threads, 1 - smooth(np.abs(warp(noise(5 + 3 * n), 24) - 0.5), 0.0, 0.035))
    felt = smooth(cloudy(7, octaves=5), 0.35, 0.7)
    colour = colour * 0.75 * (1 - felt[..., None]) + paint(cloudy(24, octaves=3), ["574a68", "77678a", "998aa8"]) * felt[..., None]
    colour = colour * (1 - threads[..., None] * 0.75) + rgb("d8cfe6") * threads[..., None] * 0.75
    dots = smooth(noise(40), 0.88, 0.97) * felt
    colour = colour * (1 - dots[..., None]) + rgb("86c8ff") * dots[..., None]
    return tile(np.clip(height * 0.7 + felt * 0.2 + threads * 0.15, 0, 1), colour, 0.15, dots * 0.7)


def cap(colours, spot, glow=0.0):
    """The skin of a giant mushroom."""
    skin = cloudy(5, octaves=5, fall=0.5)
    height, colour, light = 0.45 + skin * 0.2, paint(skin, colours), np.full((SIZE, SIZE), glow * 0.45) * skin
    near, _, which, count = cells(18)
    size = rng.uniform(5, 19, count)[which]
    dot = 1 - smooth(warp(near, 6) / size, 0.75, 1)
    colour = colour * (1 - dot[..., None]) + paint(cloudy(30, octaves=3), spot) * dot[..., None]
    return tile(np.clip(height + dot * 0.3, 0, 1), colour, 0.4, np.clip(light + dot * glow, 0, 1), depth=1.1)


def gills(colours, glow=0.0):
    fold = 0.5 + 0.5 * np.sin((X * 16 / SIZE + (warp(noise(4), 10) - 0.5) * 0.5) * 2 * np.pi)
    height = np.clip(fold * 0.8 + cloudy(20, octaves=3) * 0.15, 0, 1)
    return tile(height, paint(height, colours), 0.1, fold * glow, depth=1.4)


def crystals(colours, glow, dark):
    """Facets that catch the light, each in its own tone."""
    near, second, which, count = cells(30, 0.6)
    edge = second - near
    lean = rng.uniform(-1, 1, (count, 2))[which]
    face = np.clip(0.5 + ((X % 64 - 32) * lean[..., 0] + (Y % 64 - 32) * lean[..., 1]) / 110, 0, 1)
    tone = np.clip(rng.random(count)[which] * 0.55 + face * 0.45 + (1 - smooth(edge, 0, 4)) * 0.25, 0, 1)
    rim = 1 - smooth(edge, 0, 2.2)
    colour = paint(tone, colours) * (1 - rim * 0.35)[..., None]
    return tile(np.clip(0.35 + face * 0.5 + rng.random(count)[which] * 0.15 - rim * 0.2, 0, 1), colour, 0.95, np.clip((tone - dark) * glow, 0, 1), depth=1.3)


def magma():
    near, second, which, count = cells(22)
    edge = warp(second - near, 12)
    crust = smooth(edge, 5, 17)
    rough = cloudy(9, octaves=5, fall=0.62)
    flow = cloudy(4, octaves=5)
    hot = paint(np.clip(flow * 0.7 + (1 - smooth(edge, 0, 9)) * 0.55, 0, 1), ["b52a08", "ec5a10", "ff9a24", "ffe27a"])
    colour = hot * (1 - crust[..., None]) + paint(rough, ["160d0e", "2b1a1a", "44302c"]) * crust[..., None]
    return tile(np.clip(crust * (0.5 + rough * 0.4), 0, 1), colour, 0.3, (1 - crust) * (0.55 + flow * 0.45), depth=1.3)


def ash():
    height = np.clip(cloudy(5, octaves=6, fall=0.6) * 0.8, 0, 1)
    ember = smooth(noise(46), 0.93, 0.99)
    colour = paint(np.clip(height * 1.15 + (cloudy(50, octaves=2) - 0.5) * 0.35, 0, 1), ["3c3a40", "55535a", "716f76", "8f8d92"])
    return tile(height, colour * (1 - ember[..., None]) + rgb("ff7a2a") * ember[..., None], 0.05, ember * 0.8, depth=0.9)


def charwood():
    height = np.clip(warp(np.abs(noise(20, 5) * 2 - 1), 14, 5) * 0.8 + cloudy(30, 10, 4) * 0.3, 0, 1)
    heat = (1 - smooth(height, 0.02, 0.16)) * smooth(cloudy(4, octaves=3), 0.45, 0.75)
    colour = paint(height, ["0d0a0a", "1c1817", "322b29", "4d4441"])
    return tile(height, colour * (1 - heat[..., None]) + rgb("ff5a18") * heat[..., None], 0.2, heat * 0.8, depth=1.4)


def lightfruit():
    """A ripe skin with light under it; one picture for one block."""
    away = np.hypot(X - 127.5, Y - 127.5) / 128
    vein = 1 - smooth(np.abs(warp(noise(6), 14) - 0.5), 0.0, 0.05)
    light = np.clip(1.15 - away * 0.75 - vein * 0.4 + (cloudy(9, octaves=3) - 0.5) * 0.3, 0, 1)
    return tile(np.clip(0.8 - away * 0.25 + vein * 0.1, 0, 1), paint(light, ["a35a12", "e0952a", "ffd05a", "fff3b8"]), 0.6, light, wrap=False)


def mossy_stone():
    height, colour = rock()
    grown, green = strokes(7000, (3, 8), (0.8, 1.6), MOSSY)
    where = smooth(cloudy(4, octaves=6, fall=0.6) + (0.5 - height) * 0.35, 0.42, 0.56)
    colour = colour * 0.92 * (1 - where[..., None]) + green * where[..., None]
    return tile(np.clip(height * (1 - where) + (0.45 + grown * 0.4) * where, 0, 1), colour, 0.12, depth=1.1)


def brick_wall(rows, columns, colours, gap, moss=False):
    height, colour = masonry(rows, columns, colours, gap)
    if moss:
        grown, green = strokes(6000, (3, 8), (0.8, 1.6), MOSSY)
        where = smooth(cloudy(4, octaves=6, fall=0.6) + (0.5 - height) * 0.35, 0.44, 0.56)
        colour = colour * (1 - where[..., None]) + green * where[..., None]
        height = np.clip(height * (1 - where) + (0.45 + grown * 0.4) * where, 0, 1)
    return tile(height, colour, 0.2, depth=1.2)


def shingles():
    height, colour = masonry(8, 8, ["54221a", "7c3626", "a44e36", "c4714e"], "1c0c0a")
    slope = 1 - (SIZE - 1 - Y) % (SIZE / 8) / (SIZE / 8)
    return tile(height * (0.45 + 0.55 * slope), colour * (0.7 + 0.35 * slope)[..., None], 0.2, depth=1.4)


def thatch():
    straw, bundle = cloudy(90, 4, 3, 0.7), cloudy(10, 3, 3)
    slope = 1 - (SIZE - 1 - Y + (noise(40, 2) - 0.5) * 24) % HALF / HALF
    height = np.clip(straw * 0.5 + bundle * 0.2 + slope * 0.35, 0, 1)
    return tile(height, paint(np.clip(straw * 0.6 + slope * 0.35, 0, 1), ["6b4a18", "a67c2c", "d2a844", "f0d47a"]) * (0.55 + 0.45 * smooth(slope, 0.02, 0.15))[..., None], 0.1, depth=1.2)


def glass_lamp():
    middle = np.maximum(np.abs(X - 127.5), np.abs(Y - 127.5))
    cross = np.minimum(np.abs(X - 127.5), np.abs(Y - 127.5))
    pane = smooth(middle, 96, 92) * smooth(cross, 6, 9)
    light = np.clip(1.15 - np.hypot(X - 127.5, Y - 127.5) / 170 + (cloudy(6, octaves=4) - 0.5) * 0.3, 0, 1)
    whole = lay((np.full((SIZE, SIZE), 0.8), metal("7a6146", "3a2c20"), np.full((SIZE, SIZE), 0.6)), pane, 0.4, paint(light, ["e07a1c", "ffb23a", "ffdc78", "fffbe0"]), 0.8)
    return tile(whole[0], whole[1], whole[2], pane * (0.5 + 0.5 * light), wrap=False)


def carved():
    height, colour = masonry(1, 1, ["4a5660", "6c7c88", "8fa0a8", "b4c4c8"], "20262c")
    ways = [(64, 64), (192, 64), (192, 192), (96, 192), (96, 112), (152, 112), (152, 152)]
    d = np.full((SIZE, SIZE), 1e9)
    for (ax, ay), (bx, by) in zip(ways, ways[1:]):
        k = np.clip(((X - ax) * (bx - ax) + (Y - ay) * (by - ay)) / ((bx - ax) ** 2 + (by - ay) ** 2), 0, 1)
        d = np.minimum(d, np.maximum(np.abs(X - ax - k * (bx - ax)), np.abs(Y - ay - k * (by - ay))))
    cut = smooth(d, 9, 6)
    m = cut[..., None]
    return tile(height * (1 - cut * 0.5), colour * (1 - m) + paint(np.clip(1 - d / 9, 0, 1), ["1c9ab8", "4ce0f0", "e0ffff"]) * m, 0.3, cut * 0.8, wrap=False)


def shelf():
    height, colour = planks(4, ["5a3218", "835028", "a9703c", "c99254"])
    height, colour = height.copy(), colour.copy()
    for base in (24, 140):
        area = (X > 18) & (X < 238) & (Y > base) & (Y < base + 96)
        height[area], colour[area] = 0.05, rgb("120a06")
        x = 20
        while x < 224:
            wide, high = int(rng.uniform(14, 26)), int(rng.uniform(62, 90))
            book = (X >= x) & (X < min(x + wide - 1, 237)) & (Y > base + 96 - high) & (Y < base + 96)
            shades = [["3a1014", "b04848"], ["12283c", "4a86b4"], ["1c3018", "6c9a50"], ["4a3010", "caa040"], ["2c1a3c", "8a64ac"]][rng.integers(5)]
            bow = np.sqrt(np.clip(1 - ((X - x) / wide * 2 - 1) ** 2, 0, 1))
            look = paint(np.clip(0.2 + bow * 0.8, 0, 1), shades)
            band = np.abs(Y - (base + 96 - high * 0.75)) < 4
            look = np.where(band[..., None], rgb("e0b850"), look)
            height[book], colour[book] = (0.4 + bow * 0.4)[book], look[book]
            x += wide
    return tile(height, colour, 0.2, wrap=False)


def crate():
    height, colour = planks(6, ["7c5428", "a87a40", "cc9f5c", "e6c284"])
    whole = (height * 0.7, colour * 0.85, np.full((SIZE, SIZE), 0.15))
    wood = paint(cloudy(6, octaves=5), ["8a5f2e", "b88848", "dcb46e"])
    edge = np.minimum(np.minimum(X, SIZE - 1 - X), np.minimum(Y, SIZE - 1 - Y))
    whole = lay(whole, smooth(np.abs(X - (SIZE - 1 - Y)), 24, 20), 0.85, wood, 0.15)
    whole = lay(whole, smooth(edge, 30, 27), 0.95, wood, 0.15)
    return tile(whole[0], whole[1], whole[2], wrap=False)


def plaster():
    coat, rough = cloudy(3, octaves=6, fall=0.6), cloudy(20, octaves=4)
    return tile(np.clip(0.75 + (coat - 0.5) * 0.3 + rough * 0.1, 0, 1), paint(np.clip(coat * 0.7 + rough * 0.3, 0, 1), ["cbb892", "e2d4b4", "f0e6cc", "fbf6e8"]), 0.08)


def cloth(colours=("5a0f14", "8c1c1e", "b8322a", "d85a42"), trim=("b07a24", "ffe49a")):
    weave = 0.5 + 0.25 * np.sin(X * np.pi / 4) + 0.25 * np.sin(Y * np.pi / 4)
    colour = paint(np.clip(cloudy(4, octaves=4) * 0.6 + weave * 0.35, 0, 1), list(colours))
    strip = (np.abs(np.abs(Y - 127.5) - 92) < 9) | (np.abs(np.abs(X % 64 - 32) * 1.2 + np.abs(Y - 127.5) - 40) < 8)
    return tile(0.5 + weave * 0.3, np.where(strip[..., None], paint(weave, list(trim)), colour), 0.05, wrap=False)


def plates(colours):
    """Four plates to a block with a nail in each corner."""
    x, y = X % HALF, Y % HALF
    edge = np.minimum(np.minimum(x, HALF - 1 - x), np.minimum(y, HALF - 1 - y))
    scratch = cloudy(4, 50, 4, 0.7) * 0.5 + cloudy(9, octaves=5) * 0.5
    whole = (smooth(edge, 0, 5) * 0.6, paint(np.clip(scratch, 0, 1), colours) * (0.5 + 0.5 * smooth(edge, 0, 4))[..., None], np.full((SIZE, SIZE), 0.7))
    nails = bolts([(a, b) for a in (14, 113, 142, 241) for b in (14, 113, 142, 241)], 6)
    whole = lay(whole, (nails > 0).astype(float), 0.8 + nails * 0.2, paint(nails * 0.6 + 0.1, colours), 0.8)
    return tile(whole[0], whole[1], whole[2], wrap=False)


def gem_bricks(colours, gap):
    height, colour = masonry(4, 2, colours, gap)
    shine = smooth(cloudy(6, octaves=4), 0.6, 0.75)
    colour = np.clip(colour * (1 + shine * 0.5)[..., None], 0, 255)
    return tile(height, colour, 0.95, smooth(height, 0.6, 0.9) * 0.3, depth=1.1)


def glass():
    """How much of it is seen stands in the height, see Glass.shader."""
    across = X + Y
    seen = np.maximum(smooth(np.abs(across - 160), 16, 11), smooth(np.abs(across - 206), 7, 4) * 0.8)
    border = np.minimum(np.minimum(X, SIZE - 1 - X), np.minimum(Y, SIZE - 1 - Y))
    seen = np.maximum(seen * (border > 14), smooth(border, 9, 6) * 0.8)
    colour = paint(np.clip(0.4 + seen * 0.6, 0, 1), ["b4dce2", "d0ecee", "ffffff"])
    relief = np.stack([np.full((SIZE, SIZE), v) for v in (0.5, 0.5, 0.97)] + [seen], -1)
    return colour, np.zeros((SIZE, SIZE)), relief


MORE = {
    45: sand,
    46: lambda: layered(["9c7c48", "bd9b61", "d4b57b", "e6cd99"]),
    47: lambda: layered(["7c341c", "9d4a28", "b9633a", "cf7e50"], 11),
    48: lambda: layered(["b07a50", "cc9a6c", "ddb48a", "ecd0ac"], 8),
    49: snow, 50: ice, 51: mud, 52: moss, 53: birch,
    54: lambda: bark(["17100c", "2b1e17", "402e23", "5a4333"], 30, moss_colour="46552e"),
    55: lambda: bark(["2a1518", "452529", "61383b", "805052"], 14, 22),
    56: lambda: crown(["6e3d0c", "a5620f", "cf8c18", "ebb437", "fbdc72"]),
    57: lambda: crown(["0d241f", "16382e", "22503f", "346a52", "528970"], 4200, (9, 18), (0.9, 1.8), 0.15),
    58: lambda: crown(["a8476c", "d0739a", "ec9fbd", "f9c6d8", "fff0f5"], 1900, (9, 17), (3.2, 5.6)),
    59: cactus, 60: mycelium,
    64: lambda: cap(["6d0f10", "9e1c17", "c93425", "e35a3c"], ["d9cdb8", "f3ecdd", "fffaf0"]),
    65: lambda: cap(["0f2b5e", "174a90", "2474c4", "46a4ea"], ["7fd8ff", "c6f3ff", "ffffff"], 0.85),
    66: lambda: bark(["a3957c", "c4b79d", "ddd2bb", "efe7d6"], 22, 10),
    67: lambda: crystals(["3b1667", "6a2fae", "a05be6", "d3a0ff", "f8e6ff"], 1.1, 0.45),
    68: lambda: ice(("2160a8", "3f93dc", "82ccff", "e6fbff"), 0.6),
    69: magma, 70: ash, 71: charwood, 72: lightfruit, 73: mossy_stone,
    74: lambda: gills(["8d7458", "c0a583", "e6d3b2"]),
    75: lambda: gills(["14406f", "2f86c4", "8fdcff"], 0.6),
    80: lambda: brick_wall(6, 4, ["5c5a62", "7c7982", "9b98a0", "bab7bd"], "2c2a30"),
    81: lambda: brick_wall(6, 4, ["52544f", "70736c", "8e9188", "adb0a5"], "20261c", True),
    82: shingles, 83: glass_lamp, 84: carved, 85: shelf, 86: crate, 87: thatch,
    88: lambda: brick_wall(6, 4, ["221f28", "37333f", "4e4957", "6b6575"], "0c0b10"),
    89: lambda: brick_wall(4, 2, ["b0844c", "cda266", "e2be84", "f2d8a4"], "8a5e36"),
    90: plaster, 91: cloth,
    92: lambda: nuggets(rock(), ["12564c", "2c9a84", "5cc8a8", "e08a50"], 0.6),
    93: lambda: nuggets(rock(), ["9a6a10", "d8a020", "f6cc40", "fff0a0"], 0.9),
    94: lambda: boards(("b0946a", "cbb084", "e0caa0", "f2e2c2")),
    95: lambda: boards(("3a2416", "523622", "6c4a32", "886448")),
    96: lambda: boards(("8a3e44", "ab5a5a", "c87c76", "e2a49a")),
    97: lambda: boards(("161315", "272224", "3a3335", "524a4b")),
    98: lambda: boards(("a4b094", "bfc8ac", "d6dcc4", "ecefdc")),
    99: lambda: plates(["4e5460", "7a828f", "a2aab6", "d0d6de"]),
    100: lambda: plates(["743420", "a85632", "d07c4a", "f4b080"]),
    101: lambda: plates(["946410", "cc9824", "eec444", "fff090"]),
    102: lambda: gem_bricks(["1470a0", "2ca4cc", "6cd4ee", "ccf8ff"], "0a3450"),
    103: lambda: gem_bricks(["4a1c98", "7440c8", "a874f0", "e0c4ff"], "220c44"),
    104: lambda: cloth(("0f1f4a", "1c3a7c", "2c5cac", "5088d0"), ("a8b4c4", "ffffff")),
    105: lambda: cloth(("12301a", "20502a", "347a3c", "5aa458")),
    106: lambda: cloth(("a89c88", "cabfa8", "e4dcc8", "f8f4e6"), ("8c1c1e", "d85a42")),
    107: lambda: brick_wall(4, 2, ["6a6f79", "858b95", "a0a6af", "bcc1c8"], "3a3e46"),
    108: glass,
    76: lambda: baked(["b08e58", "cbab71", "dfc288", "ecd6a4"]),
    77: lambda: baked(["8f4022", "ab5530", "c26a40", "d58659"]),
    78: lambda: baked(["bd8a60", "d3a67a", "e2bc94", "efd6b6"]),
}


def cracks(stages=6):
    """Transparent strip: each stage adds to the one before."""
    side, big = 128, 4
    strip = np.zeros((side, side * stages, 4), np.uint8)
    mask = Image.new("L", (side * big, side * big), 0)
    draw = ImageDraw.Draw(mask)
    for stage in range(stages):
        for _ in range(3):
            x, y = 64 + rng.normal(0, 5), 64 + rng.normal(0, 5)
            angle, width = rng.random() * 2 * np.pi, 2.2 + stage * 0.25
            for step in range(12 + stage * 7):
                angle += rng.normal(0, 0.5)
                nx, ny = x + np.cos(angle) * 5, y + np.sin(angle) * 5
                draw.line([(x * big, y * big), (nx * big, ny * big)], fill=255, width=max(2, int(width * big)))
                width *= 0.955
                x, y = nx, ny
                if rng.random() < 0.12:
                    a = angle + rng.choice([-1, 1]) * 0.9
                    draw.line([(x * big, y * big), ((x + np.cos(a) * 11) * big, (y + np.sin(a) * 11) * big)], fill=255, width=max(2, int(width * big * 0.6)))
        strip[:, stage * side:(stage + 1) * side, 3] = np.asarray(mask.resize((side, side), Image.BOX)) * 0.85
    return strip


PLANT, PICTURES = 256, 16


def plants():
    """A strip of cut-out pictures: three tufts of grass, fern, three flowers, a sprig of leaves;
    then what grows in other lands: a dry bush, reeds, cave fern, glowing sprouts, crystals, a flower of embers, a pale sprig to be coloured, needles."""
    strip = np.zeros((PLANT, PLANT * PICTURES, 4), np.uint8)
    big = 3

    def blade(draw, x, reach, lean, width, colour, base=PLANT):
        left, right = [], []
        for k in np.linspace(0, 1, 9):
            px, py, w = x + lean * k * k, base - reach * k, width * (1 - k) ** 0.7
            left.append(((px - w) * big, py * big))
            right.append(((px + w) * big, py * big))
        draw.polygon(left + right[::-1], fill=tuple(int(v) for v in colour) + (255,))
        draw.line([((a[0] + b[0]) / 2, a[1]) for a, b in zip(left, right)], fill=tuple(int(min(255, v * 1.2)) for v in colour) + (255,), width=big)

    def green(low=0.25, high=1.0):
        return paint(np.array([rng.uniform(low, high)]), GREEN)[0]

    def leaf(draw, x, y, turn, reach, w, colour):
        dx, dy = np.cos(turn), np.sin(turn)
        at = [((x + dx * a * reach - dy * b * w) * big, (y + dy * a * reach + dx * b * w) * big) for a, b in ((0, 0), (0.25, 0.8), (0.55, 1), (0.85, 0.5), (1, 0), (0.85, -0.5), (0.55, -1), (0.25, -0.8))]
        draw.polygon(at, fill=tuple(int(v) for v in colour) + (255,))
        draw.line([at[0], at[4]], fill=tuple(int(min(255, v * 1.25)) for v in colour) + (255,), width=big)

    def twig(draw, x, y, turn, reach, w, colour, forks):
        nx, ny = x + np.cos(turn) * reach, y + np.sin(turn) * reach
        draw.line([(x * big, y * big), (nx * big, ny * big)], fill=tuple(int(v) for v in colour) + (255,), width=max(1, int(w * big)))
        for _ in range(forks and 3):
            twig(draw, nx, ny, turn + rng.normal(0, 0.55), reach * rng.uniform(0.55, 0.85), w * 0.65, colour * 1.08, forks - 1)
        return nx, ny

    for n in range(PICTURES):
        picture = Image.new("RGBA", (PLANT * big, PLANT * big), (70, 110, 48, 0))
        draw = ImageDraw.Draw(picture)
        if n < 3:
            for i in range((34, 26, 44)[n]):
                x = 128 + rng.normal(0, 40)
                blade(draw, x, rng.uniform(70, (215, 160, 130)[n]), (x - 128) * 0.6 + rng.normal(0, 26), rng.uniform(4, 7), green(0.15 + i / 90))
        elif n == 3:
            for i in (0, 6, 1, 5, 2, 4, 3):
                side = (i - 3) / 3
                for k in np.linspace(0.12, 1, 17):
                    x, y = 128 + side * 105 * k, 256 - (190 - abs(side) * 75) * (k * 1.5 - 0.5 * k * k) + abs(side) * 40 * k * k
                    for s in (-1, 1):
                        leaf(draw, x, y, -np.pi / 2 + side * 1.1 + s * 1.2, 26 * (1.1 - k), 3.4, green(0.1 + 0.3 * k, 0.5 + 0.4 * k))
        elif n < 7:
            for i in range(12):
                x = 128 + rng.normal(0, 30)
                blade(draw, x, rng.uniform(40, 95), rng.normal(0, 30), 5, green(0.2, 0.8))
            petals = (("b8261f", "e8503a"), ("d99a1c", "ffdf5e"), ("4a5fc0", "9db4f5"))[n - 4]
            for x, reach, lean in ((92, 165, -16), (136, 212, 10), (176, 140, 22)):
                blade(draw, x, reach, lean, 3.5, green(0.3, 0.6))
                cx, cy = x + lean, 256 - reach
                for ring, size in ((8, 30), (7, 20)):
                    for k in range(ring):
                        shade = rng.random()
                        leaf(draw, cx, cy, k * 2 * np.pi / ring + ring, size, size * 0.3, rgb(petals[0]) * (1 - shade) + rgb(petals[1]) * shade)
                draw.ellipse([(cx - 7) * big, (cy - 7) * big, (cx + 7) * big, (cy + 7) * big], fill=(94, 62, 24, 255))
        elif n == 8:
            for _ in range(6):
                twig(draw, 128 + rng.normal(0, 8), 256, -np.pi / 2 + rng.normal(0, 0.55), rng.uniform(55, 80), 5, rgb("6f5232"), 3)
        elif n == 9:
            for i in range(17):
                x = 128 + rng.normal(0, 38)
                reach, lean = rng.uniform(130, 235), rng.normal(0, 20)
                blade(draw, x, reach, lean, 4.5, paint(np.array([rng.random()]), ["3f5a2a", "6a8240", "a09a54"])[0])
                if i % 3 == 0:
                    tx, ty = x + lean, 256 - reach
                    draw.line([(tx * big, ty * big), (tx * big, (ty + 42) * big)], fill=(84, 52, 28, 255), width=11 * big)
        elif n == 10:
            for i in range(9):
                side = (i - 4) / 4
                for k in np.linspace(0.1, 1, 15):
                    x, y = 128 + side * 118 * k, 256 - (150 - abs(side) * 60) * (k * 1.7 - 0.8 * k * k)
                    for s in (-1, 1):
                        leaf(draw, x, y, -np.pi / 2 + side * 1.2 + s * 1.1, 20 * (1.15 - k), 5, paint(np.array([0.2 + 0.7 * k * rng.random()]), ["15382c", "20604a", "3f9670", "8fd6a4"])[0])
        elif n == 11:
            for i in range(9):
                x, reach, lean = 128 + rng.normal(0, 48), rng.uniform(50, 190), rng.normal(0, 22)
                blade(draw, x, reach, lean, 3.6, rgb("7fa8a0"))
                cx, cy, r = x + lean, 256 - reach, rng.uniform(10, 20)
                draw.pieslice([(cx - r * 1.3) * big, (cy - r) * big, (cx + r * 1.3) * big, (cy + r) * big], 180, 360, fill=(120, 226, 255, 255))
                draw.ellipse([(cx - r * 0.5) * big, (cy - r * 0.8) * big, (cx + r * 0.1) * big, (cy - r * 0.3) * big], fill=(236, 255, 255, 255))
        elif n == 12:
            for i in range(9):
                turn, reach, w = rng.normal(0, 0.5), rng.uniform(70, 205), rng.uniform(9, 17)
                x, dx, dy = 128 + rng.normal(0, 34), np.sin(turn), -np.cos(turn)
                at = lambda a, b: ((x + dx * a - dy * b) * big, (256 + dy * a + dx * b) * big)
                draw.polygon([at(0, -w), at(reach * 0.8, -w), at(reach, 0), at(reach * 0.8, 0), at(0, 0)], fill=(150, 88, 226, 255))
                draw.polygon([at(0, 0), at(reach * 0.8, 0), at(reach, 0), at(reach * 0.8, w), at(0, w)], fill=(224, 180, 255, 255))
        elif n == 13:
            for x, reach, lean in ((84, 105, -22), (130, 178, 6), (178, 125, 24)):
                blade(draw, x, reach, lean, 4, rgb("3a2420"))
                cx, cy = x + lean, 256 - reach
                for k in range(16):
                    leaf(draw, cx, cy, -np.pi / 2 + rng.normal(0, 0.8), rng.uniform(26, 54), 8, paint(np.array([k / 16]), ["b8280c", "f0641a", "ffb43a", "fff0a0"])[0])
        elif n == 15:
            for i in range(420):
                turn, away = rng.random() * 2 * np.pi, np.sqrt(rng.random()) * 98
                shade = np.clip(i / 420 * 0.8 + rng.normal(0.05, 0.12), 0, 1)
                leaf(draw, 128 + np.cos(turn) * away, 128 + np.sin(turn) * away, turn + rng.normal(0, 0.5), rng.uniform(18, 30), 1.9,
                     paint(np.array([shade]), ["0d241f", "16382e", "22503f", "346a52", "528970"])[0])
        else:
            for i in range(230):
                turn, away = rng.random() * 2 * np.pi, np.sqrt(rng.random()) * 100
                shade = np.clip(i / 230 * 0.8 + rng.normal(0.05, 0.12), 0, 1)
                leaf(draw, 128 + np.cos(turn) * away, 128 + np.sin(turn) * away, turn + rng.normal(0, 0.8), rng.uniform(18, 28), rng.uniform(4.5, 7),
                     paint(np.array([shade]), ["1a3216", "2a4c20", "3c672b", "528238", "71a047"] if n == 7 else ["707070", "9a9a9a", "c8c8c8", "eeeeee", "ffffff"])[0])
        # Shrinking must not mix the empty background into the edges.
        a = np.asarray(picture, float)
        weight = a[..., 3:] / 255
        small = lambda v: v.reshape(PLANT, big, PLANT, big, -1).mean((1, 3))
        alpha = small(weight)
        colour = small(a[..., :3] * weight) / np.maximum(alpha, 1e-3)
        # Give the empty part the colour of what is near, for the smaller copies of the picture.
        empty = alpha[..., 0] < 0.02
        nearest = ndimage.distance_transform_edt(empty, return_distances=False, return_indices=True)
        colour = colour[tuple(nearest)]
        strip[:, n * PLANT:(n + 1) * PLANT] = np.concatenate([colour, alpha * 255], -1)
    return strip


def pixels(strip, size, limit, colours=0):
    """Turns a cut-out picture into painted pixels: each is there or not."""
    a = strip.astype(float)
    weight = a[..., 3:] / 255
    alpha = squares(weight, size)
    colour = squares(a[..., :3] * weight + a[..., :3] * 1e-4, size) / (alpha + 1e-4)
    if colours:
        colour = few_colours(colour, colours)
    return enlarge(np.concatenate([colour, np.where(alpha > limit, a[..., 3].max(), 0)], -1), size).clip(0, 255).astype(np.uint8)


def main(out):
    global rng
    out.mkdir(parents=True, exist_ok=True)
    colours = np.zeros((SIZE * GRID, SIZE * GRID, 4), np.uint8)
    reliefs = np.zeros((SIZE * GRID, SIZE * GRID, 4), np.uint8)
    # A second sheet for the numbers from 64 on, square like the first, or Unity would not pack it.
    rows = 8
    more, bent = np.zeros((SIZE * rows, SIZE * GRID, 4), np.uint8), np.zeros((SIZE * rows, SIZE * GRID, 4), np.uint8)

    def put(n, draw):
        row, column = divmod(n, GRID)
        colour, glow, relief = draw()
        # Tile 0 is the bottom-left one, matching texture coordinates in Unity.
        first = row < GRID
        row = GRID - 1 - row if first else GRID + rows - 1 - row
        area = np.s_[row * SIZE:(row + 1) * SIZE, column * SIZE:(column + 1) * SIZE]
        (colours if first else more)[area] = np.clip(np.concatenate([colour, (1 - glow[..., None]) * 255], -1), 0, 255)
        (reliefs if first else bent)[area] = np.clip(relief * 255, 0, 255)

    for n, draw in TILES.items():
        put(n, draw)
    Image.fromarray(pixels(cracks(), 2, 0.3)).save(out / "cracks.png")
    Image.fromarray(pixels(plants(), 4, 0.4, 96)).save(out / "plants.png", optimize=True)
    for n, draw in MORE.items():
        rng = np.random.default_rng(5000 + n)
        put(n, draw)
    Image.fromarray(colours).save(out / "blocks.png", optimize=True)
    Image.fromarray(reliefs).save(out / "relief.png", optimize=True)
    Image.fromarray(more).save(out / "blocks_more.png", optimize=True)
    Image.fromarray(bent).save(out / "more_relief.png", optimize=True)


if __name__ == "__main__":
    main(Path(sys.argv[1]))
