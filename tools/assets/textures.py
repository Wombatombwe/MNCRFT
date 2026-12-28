"""Draws the 16x16 block tiles, the atlas and the crack overlay. Usage: textures.py OUT_DIR"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

SIZE, GRID = 16, 8
rng = np.random.default_rng(1207)


def noise(cells):
    """Tileable value noise, 0..1."""
    grid = rng.random((cells, cells))
    p = np.arange(SIZE) * cells / SIZE
    i = p.astype(int)
    f = p - i
    f = f * f * (3 - 2 * f)
    j = (i + 1) % cells
    top = grid[np.ix_(i, i)] * (1 - f) + grid[np.ix_(i, j)] * f
    low = grid[np.ix_(j, i)] * (1 - f) + grid[np.ix_(j, j)] * f
    return top * (1 - f[:, None]) + low * f[:, None]


def ramp(value, colours):
    """Quantises 0..1 into a small palette, which keeps the pixel-art look."""
    palette = np.array([[int(c[k:k + 2], 16) for k in (0, 2, 4)] for c in colours], float)
    value = (value - value.min()) / (np.ptp(value) or 1)
    return palette[np.minimum((value * len(colours)).astype(int), len(colours) - 1)]


def ground(colours, coarse=4, grain=0.45):
    return ramp(noise(coarse) * (1 - grain) + rng.random((SIZE, SIZE)) * grain, colours)


STONE = ["4d5058", "5b5f68", "686d76", "767b84"]
DIRT = ["4a3426", "5a3f2d", "694b35", "79583e"]
SLATE = ["28313f", "313c4c", "3b4859", "485669"]
BASALT = ["1c1a20", "26232a", "302c34", "3d3740"]


def layered(colours):
    rows = np.repeat(rng.random(SIZE // 2), 2)[:, None]
    return ramp(rows * 0.55 + noise(4) * 0.25 + rng.random((SIZE, SIZE)) * 0.2, colours)


def ore(base, colours, spots=5):
    tile = base.copy()
    palette = [np.array([int(c[k:k + 2], 16) for k in (0, 2, 4)], float) for c in colours]
    for n in range(spots):
        cx, cy = (3 + (n * 7) % 11 + rng.integers(-1, 2)), (2 + (n * 5) % 12 + rng.integers(-1, 2))
        for dx, dy, shade in ((0, 0, 1), (1, 0, 1), (0, 1, 0), (1, 1, 0), (0, -1, 2), (-1, 0, 1)):
            if (dx, dy) == (-1, 0) and rng.random() < 0.4:
                continue
            tile[(cy + dy) % SIZE, (cx + dx) % SIZE] = palette[shade]
    return tile


def pebbles(colours, count):
    y, x = np.mgrid[0:SIZE, 0:SIZE]
    points = rng.random((count, 2)) * SIZE
    shade = rng.random(count)
    d = np.stack([np.hypot((x - px + 8) % 16 - 8, (y - py + 8) % 16 - 8) for px, py in points])
    order = np.sort(d, axis=0)
    tile = ramp(shade[d.argmin(0)] * 0.8 + rng.random((SIZE, SIZE)) * 0.2, colours[1:])
    tile[order[1] - order[0] < 0.9] = [int(colours[0][k:k + 2], 16) for k in (0, 2, 4)]
    return tile


def wood(colours):
    columns = np.repeat(rng.random(SIZE // 2), 2)[None, :]
    return ramp(columns * 0.6 + noise(4) * 0.2 + rng.random((SIZE, SIZE)) * 0.2, colours)


def support():
    tile = wood(["6d4a2a", "805833", "93673d", "a6774a"])
    for edge in (0, 15):
        tile[:, edge] *= 0.6
    for row in (1, 2, 13, 14):
        tile[row] = [92, 96, 104] if row in (1, 13) else [58, 61, 68]
    tile[1:3, [3, 12]] = tile[13:15, [3, 12]] = [150, 154, 160]
    return tile


def heart():
    y, x = np.mgrid[0:SIZE, 0:SIZE] - 7.5
    glow = 1 - np.maximum(np.abs(x), np.abs(y)) / 8
    return ramp(glow * 0.8 + noise(4) * 0.35, ["5a1020", "9c1f2a", "e0452f", "ff8a3c", "ffd98a"])


def grass_side():
    tile = ground(DIRT)
    top = ground(["3d6b34", "4a7d3c", "588f45", "6aa350"])
    depth = 3 + rng.integers(0, 3, SIZE)
    for column in range(SIZE):
        tile[:depth[column], column] = top[:depth[column], column]
    return tile


def torch():
    tile = wood(["5c3d22", "6f4a2a", "835a34"])
    tile[:5] = ramp(noise(4)[:5], ["ff9a2e", "ffc34d", "fff0a8"])
    return tile


def hearth():
    """A stone bowl full of embers."""
    tile = pebbles(["26272c", "4d5058", "5b5f68", "6a6f78"], 9)
    y, x = np.mgrid[0:SIZE, 0:SIZE] - 7.5
    inside = np.maximum(np.abs(x), np.abs(y)) < 5
    embers = ramp(noise(5) * 0.6 + rng.random((SIZE, SIZE)) * 0.4, ["8a2412", "d9541e", "ff9a2e", "ffd98a"])
    tile[inside] = embers[inside]
    return tile


def chest():
    tile = wood(["5a3a1e", "6d4826", "80562f", "936638"])
    tile[[0, 15]] = tile[:, [0, 15]] = [52, 48, 46]
    tile[6] = [52, 48, 46]
    tile[5:9, 7:9] = [232, 190, 88]
    return tile


def vault(rune=True):
    """Dressed stone of the Keeper's hall, with or without a glowing rune."""
    tile = ground(["3a3546", "433d51", "4c465b", "565066"], grain=0.35)
    tile[[0, 15]] = tile[:, [0, 15]] = [32, 29, 40]
    if not rune:
        return tile
    sign = ["........", "..#..#..", "..####..", "...##...", ".######.", "...##...", "..#..#..", "........"]
    for y, row in enumerate(sign):
        for x, mark in enumerate(row):
            if mark == "#":
                tile[y + 4, x + 4] = [236, 112, 48] if (x + y) % 3 else [255, 176, 92]
    return tile


# Order follows the Block enum. The side of grass has the last place in the atlas.
SIDE_OF_GRASS = GRID * GRID - 1
RUNE = GRID * GRID - 2
TILES = [
    ("air", lambda: np.zeros((SIZE, SIZE, 3))),
    ("grass", lambda: ground(["3d6b34", "4a7d3c", "588f45", "6aa350"])),
    ("dirt", lambda: ground(DIRT)),
    ("stone", lambda: ground(STONE)),
    ("gravel", lambda: pebbles(["3f3a38", "6a6460", "7d7670", "928a83"], 16)),
    ("rubble", lambda: pebbles(["2c2e33", "53565e", "656972", "7a7e87"], 9)),
    ("timber", lambda: wood(["3a2a20", "4a3527", "5c4230", "6e503a"])),
    ("coal", lambda: ore(ground(STONE), ["15161a", "24262c", "4a4d56"])),
    ("iron", lambda: ore(ground(STONE), ["9a5f3f", "c98a62", "f0c09a"])),
    ("slate", lambda: layered(SLATE)),
    ("crystal", lambda: ore(layered(SLATE), ["2a9bb5", "5fd6e6", "d4fbff"], 6)),
    ("basalt", lambda: ground(BASALT, grain=0.3)),
    ("heart", heart),
    ("bedrock", lambda: pebbles(["08080a", "17171b", "222228", "303038"], 7)),
    ("support", support),
    ("torch", torch),
    ("hearth", hearth),
    ("leaves", lambda: ground(["24401f", "2f5228", "3b6631", "497a3b"], 6, 0.65)),
    ("chest", chest),
    ("vault", lambda: vault(False)),
]


def cracks(stages=6):
    """Transparent strip: each stage adds to the one before."""
    strip = np.zeros((SIZE, SIZE * stages, 4), np.uint8)
    mask = np.zeros((SIZE, SIZE), bool)
    for stage in range(stages):
        for _ in range(3):
            x, y = 7.5, 7.5
            angle = rng.random() * 2 * np.pi
            for _ in range(4 + stage * 2):
                angle += rng.normal(0, 0.45)
                x, y = x + np.cos(angle), y + np.sin(angle)
                if 0 <= x < SIZE and 0 <= y < SIZE:
                    mask[int(y), int(x)] = True
        strip[:, stage * SIZE:(stage + 1) * SIZE][mask] = (10, 8, 12, 200)
    return strip


def icon(rows, colours):
    """A picture for the hotbar: one letter per pixel, nothing here is a block face."""
    tile = np.full((SIZE, SIZE, 3), 44.0)
    for y, row in enumerate(rows):
        for x, mark in enumerate(row):
            if mark in colours:
                tile[y, x] = [int(colours[mark][k:k + 2], 16) for k in (0, 2, 4)]
    return tile


ICONS = {
    21: icon(["", "", "", "..l....l....l...", "..l....l....l...", ".lm...lm...lm...", ".lm...lm...lm...", ".lmd..lmd..lmd..", ".lmd..lmd..lmd..", "llmd.llmd.llmd..",
              "llmd.llmd.llmd..", "wwwwwwwwwwwwwwww", "wWWwWWWwWWWwWWWw", "bbbbbbbbbbbbbbbb", "", ""], {"l": "eef1f4", "m": "aab0b8", "d": "6d727b", "w": "8a5f37", "W": "6b4828", "b": "3a2a20"}),
    22: icon(["........oo......", ".......yo.......", ".......r........", "....hhhhhhhh....", "...wwwWwwWwww...", "...wwwWwwWwww...", "..hhhhhhhhhhhh..", "..wwwWooooWwww..",
              "..wwwWoyyoWwww..", "..wwwWoyyoWwww..", "..wwwWooooWwww..", "..hhhhhhhhhhhh..", "...wwwWwwWwww...", "...wwwWwwWwww...", "....hhhhhhhh....", ""],
             {"w": "a05a38", "W": "7a4028", "h": "5a5e68", "o": "ff9a2e", "y": "ffe08a", "r": "c9b48a"}),
    23: icon([".......l........", "......lll.......", ".......r........", "..mm...r...mm...", ".mmsmm.r.mmsmm..", ".m.s.mmrmm.s.m..", "...s...r...s....", "....s..w..s.....", ".....s.w.s......",
              "......sws.......", ".......w........", "......www.......", "......WwW.......", ".....W.w.W......", "....WW.w.WW.....", "...WWWWWWWWW...."],
             {"l": "eef1f4", "r": "c08a56", "m": "aab0b8", "s": "e6dfd0", "w": "a3794e", "W": "7a5230"}),
}


def main(out):
    out.mkdir(parents=True, exist_ok=True)
    atlas = np.zeros((SIZE * GRID, SIZE * GRID, 3), np.uint8)
    for n, draw in [(n, draw) for n, (_, draw) in enumerate(TILES)] + [(SIDE_OF_GRASS, grass_side), (RUNE, vault)]:
        row, column = divmod(n, GRID)
        tile = np.clip(draw(), 0, 255).astype(np.uint8)
        # Tile 0 is the bottom-left one, matching texture coordinates in Unity.
        y = (GRID - 1 - row) * SIZE
        atlas[y:y + SIZE, column * SIZE:(column + 1) * SIZE] = tile
    for n, tile in ICONS.items():
        row, column = divmod(n, GRID)
        y = (GRID - 1 - row) * SIZE
        atlas[y:y + SIZE, column * SIZE:(column + 1) * SIZE] = tile.astype(np.uint8)
    Image.fromarray(atlas).save(out / "blocks.png")
    Image.fromarray(cracks()).save(out / "cracks.png")


if __name__ == "__main__":
    main(Path(sys.argv[1]))
