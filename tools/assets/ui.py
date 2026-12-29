"""Draws the frames, bars and glyphs of the interface. Usage: ui.py TEXTURES_DIR
The glyphs in glyphs.json are by Lorc, Delapouite and others, https://game-icons.net, CC BY 3.0."""
import io
import json
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter
import resvg_py

UP = 4  # drawn this much larger, then made small
GOLD, PALE, INK = (196, 158, 96), (240, 218, 168), (15, 14, 16)
GLYPH, COLUMNS = 128, 8


def sheet(w, h):
    return Image.new("RGBA", (w * UP, h * UP), (0, 0, 0, 0))


def up(*numbers):
    return [n * UP for n in numbers]


def done(image, path):
    image.resize((image.width // UP, image.height // UP), Image.LANCZOS).save(path, optimize=True)


def notched(x0, y0, x1, y1, cut):
    return [(x0 + cut, y0), (x1 - cut, y0), (x1, y0 + cut), (x1, y1 - cut), (x1 - cut, y1), (x0 + cut, y1), (x0, y1 - cut), (x0, y0 + cut)]


def outline(d, points, colour, wide):
    d.line([*points, points[0], points[1]], fill=colour, width=round(wide * UP), joint="curve")


def diamond(d, x, y, r, fill, edge=None, wide=1):
    points = [(p * UP, q * UP) for p, q in ((x, y - r), (x + r, y), (x, y + r), (x - r, y))]
    d.polygon(points, fill=fill)
    if edge:
        outline(d, points, edge, wide)


def grain(size, strength, seed):
    """Fine worn structure, the same all over, so that a frame may be stretched."""
    rng = np.random.default_rng(seed)
    noise = Image.fromarray((rng.random((size, size)) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2))
    a = np.asarray(noise, float)
    return (a - a.mean()) / a.std() * strength


def body(shape, colour, alpha, strength, seed, edge=0):
    """A dark plate; edge darkens it towards its rim."""
    w, h = shape.size
    level = np.zeros((h, w)) + 1.0
    n = np.kron(grain(max(w, h) // UP, strength, seed), np.ones((UP, UP)))[:h, :w]
    if edge:
        inner = np.asarray(shape.filter(ImageFilter.GaussianBlur(edge * UP)), float) / 255
        level = 0.55 + 0.45 * np.clip(inner * 2 - 1, 0, 1)
    rgb = np.clip(np.array(colour)[None, None] * level[..., None] + n[..., None], 0, 255)
    return Image.fromarray(np.dstack([rgb, np.asarray(shape, float) * alpha]).astype(np.uint8), "RGBA")


def mask(w, h, points):
    m = Image.new("L", (w * UP, h * UP), 0)
    ImageDraw.Draw(m).polygon([(x * UP, y * UP) for x, y in points], fill=255)
    return m


def panel(path):
    """Nine slices with a border of 64: a dark plate, a thin double line, an ornament in each corner."""
    w = 192
    im = Image.new("RGBA", (w * UP, w * UP), (0, 0, 0, 0))
    m = mask(w, w, notched(6, 6, w - 6, w - 6, 14))
    shadow = Image.new("RGBA", im.size, (0, 0, 0, 0))
    shadow.putalpha(m.filter(ImageFilter.GaussianBlur(4 * UP)).point(lambda v: int(v * 0.7)))
    im.alpha_composite(shadow)
    im.alpha_composite(body(m, (21, 19, 21), 0.94, 1.5, 3, 16))
    d = ImageDraw.Draw(im)
    outline(d, [tuple(up(*p)) for p in notched(7, 7, w - 7, w - 7, 14)], (8, 7, 8, 255), 2)
    outline(d, [tuple(up(*p)) for p in notched(9, 9, w - 9, w - 9, 13)], (*GOLD, 150), 1.1)
    outline(d, [tuple(up(*p)) for p in notched(13, 13, w - 13, w - 13, 12)], (*GOLD, 46), 0.8)
    for sx in (0, 1):
        for sy in (0, 1):
            def at(x, y):
                return ((w - x if sx else x) * UP, (w - y if sy else y) * UP)
            # Brackets that die away along the sides.
            for k in range(40):
                a = int(235 * (1 - k / 40) ** 1.3)
                d.line([at(22 + k, 9), at(23 + k, 9)], fill=(*PALE, a), width=2 * UP)
                d.line([at(9, 22 + k), at(9, 23 + k)], fill=(*PALE, a), width=2 * UP)
            d.line([at(9, 22), at(22, 9)], fill=(*PALE, 235), width=2 * UP)
            x, y = (w - 18 if sx else 18), (w - 18 if sy else 18)
            diamond(d, x, y, 4.2, (*GOLD, 255), (30, 24, 16, 255), 1)
            diamond(d, x, y, 1.7, (*PALE, 255))
    done(im, path / "panel.png")


def tile(path):
    """The place of a thing; a border of 20."""
    w = 80
    im = sheet(w, w)
    m = mask(w, w, notched(2, 2, w - 2, w - 2, 5))
    im.alpha_composite(body(m, (30, 28, 31), 0.9, 1.3, 5, 9))
    d = ImageDraw.Draw(im)
    outline(d, [tuple(up(*p)) for p in notched(2.6, 2.6, w - 2.6, w - 2.6, 5)], (7, 6, 7, 255), 1.6)
    outline(d, [tuple(up(*p)) for p in notched(4.4, 4.4, w - 4.4, w - 4.4, 4.4)], (142, 122, 92, 175), 1.1)
    done(im, path / "tile.png")
    # The same place when it is the chosen one; it reaches 12 further to every side. A border of 32.
    w = 104
    im = sheet(w, w)
    ring = Image.new("L", im.size, 0)
    outline(ImageDraw.Draw(ring), [tuple(up(*p)) for p in notched(13, 13, w - 13, w - 13, 6)], 255, 4)
    glow = Image.new("RGBA", im.size, (255, 178, 74, 0))
    glow.putalpha(ring.filter(ImageFilter.GaussianBlur(5 * UP)).point(lambda v: min(255, int(v * 2.6))))
    im.alpha_composite(glow)
    d = ImageDraw.Draw(im)
    outline(d, [tuple(up(*p)) for p in notched(13, 13, w - 13, w - 13, 6)], (255, 214, 140, 255), 2.4)
    done(im, path / "chosen.png")
    # Colour rising from the foot of a place; white, to be tinted.
    y, x = np.mgrid[0:64, 0:64] / 63
    a = np.clip(y ** 1.6 * 0.95 + 0.1 - np.hypot(x - 0.5, y - 0.4) * 0.18, 0, 1)
    Image.fromarray(np.dstack([np.full((64, 64, 3), 255), a * 255]).astype(np.uint8), "RGBA").save(path / "rise.png", optimize=True)


def lozenge(path):
    """The place of a power: a square on its corner."""
    w = 112
    im = sheet(w, w)
    shape = [(w / 2, 5), (w - 5, w / 2), (w / 2, w - 5), (5, w / 2)]
    m = mask(w, w, shape)
    shadow = Image.new("RGBA", im.size, (0, 0, 0, 0))
    shadow.putalpha(m.filter(ImageFilter.GaussianBlur(3 * UP)).point(lambda v: int(v * 0.6)))
    im.alpha_composite(shadow)
    im.alpha_composite(body(m, (28, 25, 27), 0.93, 1.4, 8, 10))
    d = ImageDraw.Draw(im)
    diamond(d, w / 2, w / 2, w / 2 - 6, None, (8, 7, 8, 255), 3)
    diamond(d, w / 2, w / 2, w / 2 - 8.5, None, (*GOLD, 235), 1.6)
    diamond(d, w / 2, w / 2, w / 2 - 13, None, (*GOLD, 70), 0.9)
    done(im, path / "lozenge.png")
    im = sheet(w, w)
    ImageDraw.Draw(im).polygon([(x * UP, y * UP) for x, y in ((w / 2, 15), (w - 15, w / 2), (w / 2, w - 15), (15, w / 2))], fill=(255, 255, 255, 255))
    done(im, path / "lozenge_full.png")
    im = sheet(w, w)
    ring = Image.new("L", im.size, 0)
    diamond(ImageDraw.Draw(ring), w / 2, w / 2, w / 2 - 12, None, 255, 3)
    glow = Image.new("RGBA", im.size, (255, 190, 90, 0))
    glow.putalpha(ring.filter(ImageFilter.GaussianBlur(4 * UP)).point(lambda v: min(255, int(v * 2.6))))
    im.alpha_composite(glow)
    done(im, path / "lozenge_glow.png")


def bars(path):
    """A frame with pointed ends (border 20) and what fills it."""
    w, h = 96, 28
    points = [(12, 2), (w - 12, 2), (w - 2, h / 2), (w - 12, h - 2), (12, h - 2), (2, h / 2)]
    im = sheet(w, h)
    im.alpha_composite(body(mask(w, h, points), (14, 12, 14), 0.9, 1, 9))
    d = ImageDraw.Draw(im)
    outline(d, [(x * UP, y * UP) for x, y in points], (6, 5, 6, 255), 3)
    outline(d, [(x * UP, y * UP) for x, y in points], (*GOLD, 220), 1.3)
    done(im, path / "bar.png")
    done(Image.composite(Image.new("RGBA", im.size, (255, 255, 255, 255)), sheet(w, h), mask(w, h, [(12.5, 4), (w - 12.5, 4), (w - 5, h / 2), (w - 12.5, h - 4), (12.5, h - 4), (5, h / 2)])), path / "bar_mask.png")
    y = np.linspace(0, 1, 32)[:, None]
    shine = 0.72 + 0.28 * np.exp(-((y - 0.3) / 0.16) ** 2) - 0.2 * np.clip((y - 0.55) / 0.45, 0, 1)
    fill = np.repeat(shine, 8, 1)
    Image.fromarray(np.dstack([fill * 255] * 3 + [np.full_like(fill, 255)]).astype(np.uint8), "RGBA").save(path / "fill.png", optimize=True)


def lines(path):
    # A dividing line with a lozenge in the middle.
    w, h = 640, 20
    im = sheet(w, h)
    d = ImageDraw.Draw(im)
    for x in range(w):
        a = int(220 * (1 - abs(x - w / 2) / (w / 2)) ** 0.9)
        if abs(x - w / 2) > 13:
            d.rectangle([x * UP, 9.4 * UP, (x + 1) * UP, 10.8 * UP], fill=(*GOLD, a))
    for x, r in ((w / 2 - 13, 2.4), (w / 2 + 13, 2.4), (w / 2, 6.5)):
        diamond(d, x, h / 2, r, (*GOLD, 255), (30, 22, 12, 255), 0.8)
    diamond(d, w / 2, h / 2, 2.6, (*PALE, 255))
    done(im, path / "line.png")
    # Darkness that fades to both sides, to one side, and away from the edges of the picture.
    x = np.linspace(-1, 1, 256)
    for name, a in (("shade", np.clip(1 - np.abs(x) ** 2.2, 0, 1)), ("shade_left", np.clip((1 - (x + 1) / 2) ** 1.3, 0, 1))):
        row = np.repeat(a[None], 8, 0)
        Image.fromarray(np.dstack([np.full((8, 256, 3), 255), row * 255]).astype(np.uint8), "RGBA").save(path / f"{name}.png", optimize=True)
    y, x = np.mgrid[0:256, 0:256] / 127.5 - 1
    rng = np.random.default_rng(2)
    a = np.clip((np.abs(x) ** 3 + np.abs(y) ** 3) ** (1 / 3) * 1.0 - 0.42, 0, 1) ** 1.6 * 1.9 + (rng.random((256, 256)) - 0.5) / 255
    Image.fromarray(np.dstack([np.full((256, 256, 3), 255), np.clip(a, 0, 1) * 255]).astype(np.uint8), "RGBA").save(path / "vignette.png", optimize=True)


def button(path):
    """A row to press, white parts to be tinted; a border of 28 left and right, 12 above and below."""
    w, h = 128, 48
    for name, colour, alpha, edge in (("button", (32, 29, 31), 0.88, (*GOLD, 90)), ("button_on", (104, 68, 24), 0.95, (255, 214, 140, 255))):
        im = sheet(w, h)
        points = notched(3, 3, w - 3, h - 3, 8)
        im.alpha_composite(body(mask(w, h, points), colour, alpha, 1.4, 12))
        if name == "button_on":
            # Lit from the left.
            light = Image.new("L", im.size, 0)
            ImageDraw.Draw(light).rectangle([0, 0, 40 * UP, h * UP], fill=90)
            light = ImageChops.multiply(light.filter(ImageFilter.GaussianBlur(14 * UP)), mask(w, h, points))
            warm = Image.new("RGBA", im.size, (255, 190, 90, 0))
            warm.putalpha(light)
            im.alpha_composite(warm)
        d = ImageDraw.Draw(im)
        outline(d, [tuple(up(*p)) for p in points], (8, 7, 8, 255), 2.4)
        outline(d, [tuple(up(*p)) for p in points], edge, 1.3)
        done(im, path / f"{name}.png")
    w = 40
    im = sheet(w, w)
    d = ImageDraw.Draw(im)
    d.rounded_rectangle(up(3, 4, w - 3, w - 2), 6 * UP, fill=(10, 9, 10, 255))
    d.rounded_rectangle(up(3, 2, w - 3, w - 5), 6 * UP, fill=(226, 212, 184, 255))
    d.rounded_rectangle(up(5, 3.5, w - 5, w - 8), 5 * UP, fill=(240, 229, 205, 255))
    done(im, path / "key.png")


def glyphs(path):
    here = json.loads((Path(__file__).parent / "glyphs.json").read_text())
    im = Image.new("RGBA", (GLYPH * COLUMNS, GLYPH * math.ceil(len(here) / COLUMNS)), (255, 255, 255, 0))
    for n, (_, drawing) in enumerate(here.values()):
        svg = f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512">{drawing.replace("currentColor", "#fff")}</svg>'
        one = Image.open(io.BytesIO(bytes(resvg_py.svg_to_bytes(svg_string=svg, width=GLYPH - 8, height=GLYPH - 8)))).convert("RGBA")
        alpha = Image.new("L", (GLYPH, GLYPH), 0)
        alpha.paste(one.getchannel("A"), (4, 4))
        white = Image.new("RGBA", (GLYPH, GLYPH), (255, 255, 255, 0))
        white.putalpha(alpha)
        im.paste(white, (n % COLUMNS * GLYPH, n // COLUMNS * GLYPH))
    im.save(path / "glyphs.png", optimize=True)
    (path / "glyphs.txt").write_text("\n".join(here) + "\n")


if __name__ == "__main__":
    out = Path(sys.argv[1]) / "ui"
    out.mkdir(parents=True, exist_ok=True)
    for make in (panel, tile, lozenge, bars, lines, button, glyphs):
        make(out)
