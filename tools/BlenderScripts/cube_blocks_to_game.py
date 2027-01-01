"""Puts the blocks in the cube style into the game, in the place of those that tools/assets/solid.py has made of the same kind.

Usage: python tools/BlenderScripts/cube_blocks_to_game.py Glubina/Assets/Game/Resources [NUMBER...]   (needs numpy and pillow, no Blender)
With numbers of blocks it makes only these.
Changes their shapes in Textures/solid_parts.bytes, their pictures on the sheets sculpt_solid*.png and nothing else.
Run it again after solid.py, which writes all blocks anew.
"""
import struct
import sys
from pathlib import Path

import numpy as np
from PIL import Image

from cube_blocks import boiler
from relief_blocks import ReliefBlock, crate, mossy_masonry, slate
from relief_ground import earth, planks, stone, tilled, turf
from relief_machines import core, steel, vent
from voxel_block import EMPTY, SIDES

# Number of the block in the game, how many looks it has there, how many cells deep its hollows are.
BLOCKS = {189: (lambda variant: boiler(), 1, 2),
          **{number: (lambda variant, design=design: (design(variant), 0), looks, deep) for number, design, looks, deep in (
              (3, stone, 4, 2), (1, turf, 3, 1), (2, earth, 3, 1), (29, planks, 2, 1),
              (81, mossy_masonry, 3, 2), (86, crate, 1, 3), (9, slate, 3, 2), (184, steel, 1, 3), (186, core, 1, 4), (190, vent, 1, 4), (254, tilled, 3, 3),
              # The same field when it is wet: Mesher.WetField.
              (256, lambda variant: tilled(variant, True), 3, 3))}}
# Blocks whose pictures have moved to the free end of the last sheet, where there is room for another look.
MOVED = {81: 1368, 9: 1386, 184: 1404, 186: 1410, 190: 1416, 2: 1422, 254: 1440, 256: 1458}
# Blocks that solid.py knows nothing of: they are added at the end.
NEW = (254, 256)
# The sides in the order of the game, whose y is up.
GAME_SIDE = [0, 1, 4, 5, 2, 3]
SHEETS = ("solid", "solid_more", "solid_old", "solid_old_more", "solid_leaves", "solid_last")
CELL, TILE, ACROSS = 256, 512, 8
# The ground that the game draws lies just behind the deepest hollow, so the two never flicker.
BEHIND = 0.008
# Of a corner, for Solids.cs: the walls of hollows lie in shadow.
SHADED = 64
GLOW, GLOSS, DEEP = 0.35, 0.1, 0.12


def seen_from(block, deep):
    """For a side of a cell: the sides of the block one can see it from, its own first."""
    def key(at, side):
        normal = SIDES[side][0]
        air = [a + n for a, n in zip(at, normal)]
        outside = not all(0 <= a < block.n for a in air)
        found = [side] if outside else []
        for s in [side, *(k for k in range(6) if k != side)]:
            way = SIDES[s][0]
            axis = [k for k in range(3) if way[k]][0]
            if s in found or (outside and axis == [k for k in range(3) if normal[k]][0]):
                continue
            # On the outside: where the next block may have a hollow and show it.
            start = at if outside else air
            depth = block.n - 1 - start[axis] if way[axis] > 0 else start[axis]
            if depth >= deep:
                continue
            if all(block.cells[tuple(a + w * k for a, w in zip(start, way))] == EMPTY for k in range(1, depth + 1)) or outside:
                found.append(s)
        return tuple(found)
    return key


def shape(block, deep):
    """The pieces of one look, as Solids.Read takes them: corners with y up, triangles still in the order of Blender."""
    pieces = {}
    key = seen_from(block, deep)
    for side, layer, u, v, w, h in block.rectangles(key):
        normal, right, up = SIDES[side]
        axis = [k for k in range(3) if normal[k]][0]
        at = [0] * 3
        at[axis], at[right], at[up] = layer, u, v
        sides = key(tuple(at), side)
        if not sides:
            continue        # nobody can see it: the ground of the game lies before it
        corners = []
        for a, b in ((0, 0), (w, 0), (w, h), (0, h)):
            p = [0.0] * 3
            p[axis], p[right], p[up] = (layer + (normal[axis] > 0)) * block.unit, (u + a) * block.unit, (v + b) * block.unit
            corners.append(p)
        if np.dot(np.cross(np.subtract(corners[1], corners[0]), np.subtract(corners[3], corners[0])), normal) < 0:
            corners.reverse()
        points, triangles = pieces.setdefault((side, sides), ([], []))
        first = len(points)
        points += corners
        triangles += [(first, first + 1, first + 2), (first, first + 2, first + 3)]
    data, count = bytearray(struct.pack("<H", len(pieces))), 0
    for (side, sides), (points, triangles) in pieces.items():
        listed = [GAME_SIDE.index(s) for s in sides]
        # The upper half of the first byte: one more than the side it faces.
        data += struct.pack("<B6B", len(listed) | GAME_SIDE.index(side) + 1 << 4, *(listed + [0] * (6 - len(listed))))
        data += struct.pack("<HH", len(points), len(triangles))
        for x, y, z in points:
            data += struct.pack("<3fB", x, z, y, SHADED if isinstance(block, ReliefBlock) else 0)
        for t in triangles:
            data += struct.pack("<3H", *t)
        count += len(triangles)
    return data, count


def pictures(block, side, deep):
    """Colour and relief of a side, as solid.py lays them down: in the alpha what glows or is green, and how deep it lies."""
    normal, right, up = SIDES[side]
    axis = [k for k in range(3) if normal[k]][0]
    if isinstance(block, ReliefBlock):
        shade, lean, gloss = block.paint[side]
        depth = block.depth(side) * block.unit
        drawn = np.dstack([shade, 255 * (1 - np.where(block.green[side], 1, GLOW * block.glow[side]))]), np.dstack([127.5 + 127.5 * lean, 255 * gloss, 255 * (1 - np.minimum(depth / DEEP, 1))])
        return [np.round(p.transpose(1, 0, 2)[::-1]).astype(np.uint8).repeat(CELL // block.n, 0).repeat(CELL // block.n, 1) for p in drawn]
    fine = block.fine
    colour, relief = np.zeros((block.n * fine, block.n * fine, 4)), np.zeros((block.n * fine, block.n * fine, 4))
    for u, v in np.ndindex(block.n * fine, block.n * fine):
        at = [0] * 3
        at[right], at[up] = u // fine, v // fine
        depth = 0
        while True:
            at[axis] = block.n - 1 - depth if normal[axis] > 0 else depth
            if block.cells[tuple(at)] != EMPTY:
                break
            depth += 1
            if depth == block.n:
                # Beside a frame that stands out one sees past the block: the ground of the game goes on there as the wood next to it.
                depth = 0
                for k in (right, up):
                    at[k] += (at[k] < deep) - (at[k] >= block.n - deep)
        shade, glows = block.colour(tuple(at), side, (u % fine, v % fine))
        green = block.names[block.cells[tuple(at)]] == "turf"
        row = block.n * fine - 1 - v
        colour[row, u] = [*shade, 255 * (1 - (GLOW if glows else 1.0 if green else 0.0))]
        relief[row, u] = [127.5, 127.5, 255 * GLOSS, 255 * (1 - min(depth * block.unit / DEEP, 1))]
    return [np.round(p).astype(np.uint8).repeat(CELL // (block.n * fine), 0).repeat(CELL // (block.n * fine), 1) for p in (colour, relief)]


def main(resources, *only):
    blocks = {n: made for n, made in BLOCKS.items() if not only or str(n) in only}
    folder = Path(resources) / "Textures"
    old = (folder / "solid_parts.bytes").read_bytes()
    count, known = struct.unpack_from("<i", old)[0], set()
    new, at, places = bytearray(), 4, {}

    def put(number, many, picture):
        design, looks, deep = blocks[number]
        assert looks == many or number in MOVED, "the game has another number of looks"
        many, picture = looks, MOVED.get(number, picture)
        made = [design(v)[0] for v in range(many)]
        new.extend(struct.pack("<HBBi6f", number, 0, many, picture, *[deep * made[0].unit + BEHIND] * 6))
        for v, block in enumerate(made):
            data, triangles = shape(block, deep)
            new.extend(data)
            for k, side in enumerate(GAME_SIDE):
                places[picture + v * 6 + k] = pictures(block, side, deep)
            print(block.name, v, triangles, "triangles")

    for _ in range(count):
        begun = at
        number, stuff, many, picture = struct.unpack_from("<HBBi", old, at)
        at += 32
        for _ in range(many):
            pieces = struct.unpack_from("<H", old, at)[0]
            at += 2
            for _ in range(pieces):
                points, triangles = struct.unpack_from("<HH", old, at + 7)
                at += 11 + 13 * points + 6 * triangles
        known.add(number)
        if stuff or number not in blocks:
            new += old[begun:at]
            continue
        put(number, many, picture)
    assert at == len(old)
    for number in NEW:
        if number in blocks and number not in known:
            put(number, 0, 0)
            count += 1
    for k, ending in enumerate(("", "_relief")):
        for number, name in enumerate(SHEETS):
            mine = {p: both[k] for p, both in places.items() if p >> 8 == number}
            if not mine:
                continue
            path = folder / f"sculpt_{name}{ending}.png"
            sheet = np.array(Image.open(path).convert("RGBA"))
            for p, pixels in mine.items():
                row, column = divmod((p & 255) >> 2, ACROSS)
                y = (ACROSS - 1 - row) * TILE + (1 - (p >> 1 & 1)) * CELL
                x = column * TILE + (p & 1) * CELL
                sheet[y:y + CELL, x:x + CELL] = pixels
            Image.fromarray(sheet).save(path)
            print("SHEET", path.name, len(mine), "pictures")
    (folder / "solid_parts.bytes").write_bytes(struct.pack("<i", count) + new)


if __name__ == "__main__":
    main(*sys.argv[1:])
