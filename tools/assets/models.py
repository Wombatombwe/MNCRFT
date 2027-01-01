"""Builds the hand-held and world models and the picture with their skins, and exports FBX for Unity.
Usage: models.py RESOURCES_DIR"""
import math
import sys
from pathlib import Path

import bpy

import creatures
import natives
import voxel
from voxel import model, pack


def pickaxe(name, dark, mid, light):
    wood, wood_dark = "8a5f37", "6b4828"
    boxes = [(-0.5, -0.5, 0, 0.5, 0.5, 13, wood), (-0.7, -0.7, 0, 0.7, 0.7, 3, wood_dark)]
    boxes += [(-1.2, -1, 11, 1.2, 1, 13.5, dark)]
    for side in (-1, 1):
        for a, b, z0, z1, half, colour in ((1.2, 3.5, 11.6, 13.4, 0.8, mid), (3.5, 5.5, 11, 12.8, 0.65, mid), (5.5, 7, 10, 12, 0.45, light)):
            boxes.append((min(side * a, side * b), -half, z0, max(side * a, side * b), half, z1, colour))
    return model(name, boxes)


def lamp():
    metal, dark, glass = "7c6a45", "4b4030", "ffd27a"
    boxes = [(-2.7, -2.7, 0, 2.7, 2.7, 0.5, dark), (-2.4, -2.4, 0.5, 2.4, 2.4, 1.2, metal), (-0.45, -0.45, 1.2, 0.45, 0.45, 3.4, "fff6d0"), (-1.7, -1.7, 1.2, 1.7, 1.7, 5.8, glass),
             (-2.5, -2.5, 5.8, 2.5, 2.5, 6.4, metal), (-2.8, -2.8, 6.3, 2.8, 2.8, 6.8, dark), (-1.9, -1.9, 6.8, 1.9, 1.9, 7.4, metal), (-1.2, -1.2, 7.4, 1.2, 1.2, 8, dark)]
    # Thin bars before the glass.
    for side in (-1, 1):
        boxes += [(-0.15, side * 1.85 - 0.12, 1.2, 0.15, side * 1.85 + 0.12, 5.8, dark), (side * 1.85 - 0.12, -0.15, 1.2, side * 1.85 + 0.12, 0.15, 5.8, dark),
                  (-1.8, side * 1.85 - 0.1, 3.4, 1.8, side * 1.85 + 0.1, 3.7, dark), (side * 1.85 - 0.1, -1.8, 3.4, side * 1.85 + 0.1, 1.8, 3.7, dark)]
    for x in (-1, 1):
        for y in (-1, 1):
            boxes.append((x * 2.1 - 0.3, y * 2.1 - 0.3, 1.2, x * 2.1 + 0.3, y * 2.1 + 0.3, 5.8, dark))
        boxes.append((x * 1.9 - 0.25, -0.25, 6.8, x * 1.9 + 0.25, 0.25, 10.2, dark))
    boxes.append((-2.15, -0.25, 10.2, 2.15, 0.25, 10.7, dark))
    return model("Lamp", boxes)


def torch():
    return model("Torch", [(-0.8, -0.8, 0, 0.8, 0.8, 8, "7a5230"), (-1, -1, 7.5, 1, 1, 9, "3a2a20"),
                           (-0.95, -0.95, 6.2, 0.95, 0.95, 6.7, "b59a6a"), (-0.95, -0.95, 5.2, 0.95, 0.95, 5.5, "b59a6a"), (-1.15, -1.15, 8.7, 1.15, 1.15, 9.1, "4a4d55"),
                           (-0.9, -0.9, 9, 0.9, 0.9, 10.6, "ff9a2e"), (-0.5, -0.5, 10.6, 0.5, 0.5, 11.8, "fff0a8")])


def sword(name, dark, mid, light):
    boxes = [(-0.55, -0.5, 0.2, 0.55, 0.5, 3.6, "4a2e1c")]
    boxes += [(-0.65, -0.6, z, 0.65, 0.6, z + 0.35, "7a5230") for z in (0.6, 1.3, 2.0, 2.7)]
    boxes += [(-0.9, -0.75, -1, 0.9, 0.75, 0.2, dark), (-0.5, -0.9, -0.75, 0.5, 0.9, -0.05, light),
              (-2.2, -0.6, 3.6, 2.2, 0.6, 4.4, dark), (-1.1, -0.85, 3.4, 1.1, 0.85, 4.8, dark), (-0.5, -1, 3.75, 0.5, 1, 4.45, light)]
    for side in (-1, 1):
        x = sorted((side * 2.0, side * 2.9))
        boxes.append((x[0], -0.5, 3.8, x[1], 0.5, 5.3, dark))
    # A bright blade with a darker hollow down the middle, stepping to the point.
    boxes += [(-1.3, -0.22, 4.6, 1.3, 0.22, 13, light), (-0.95, -0.22, 13, 0.95, 0.22, 14.4, light), (-0.6, -0.22, 14.4, 0.6, 0.22, 15.6, light), (-0.25, -0.22, 15.6, 0.25, 0.22, 16.6, light),
              (-0.65, -0.32, 4.6, 0.65, 0.32, 12.6, mid), (-0.25, -0.38, 4.6, 0.25, 0.38, 11.4, dark)]
    return model(name, boxes, 0.08)


def bow(name, dark, mid, light):
    """Held upright, the arrow points towards -Y."""
    boxes = [(-0.7, -0.8, 6, 0.7, 0.8, 10, "5a3a24")]
    for side in (-1, 1):
        for a, b, y, colour in ((2, 5, 0.2, mid), (5, 7.2, 1.2, mid), (7.2, 8.8, 2.6, dark), (8.8, 9.8, 3.6, light)):
            z0, z1 = sorted((8 + side * a, 8 + side * b))
            boxes.append((-0.5, y - 0.8, z0, 0.5, y + 0.8, z1, colour))
    boxes += [(-0.12, 4, -1.6, 0.12, 4.25, 17.6, "e6dfd0"), (-0.22, -4.6, 8.8, 0.22, 4.2, 9.2, "a3794e"), (-0.5, -5.8, 8.5, 0.5, -4.6, 9.5, "c9ced6")]
    return model(name, boxes)


def staff(name, claw, gem, core):
    boxes = [(-0.55, -0.55, -3, 0.55, 0.55, 12.5, "5c4030"), (-0.8, -0.8, 11.4, 0.8, 0.8, 12.6, claw),
             (-1.1, -1.1, 13.2, 1.1, 1.1, 15.6, gem), (-0.7, -0.7, 15.6, 0.7, 0.7, 16.6, core)]
    for x, y in ((-1, 0), (1, 0), (0, -1), (0, 1)):
        boxes.append((x * 1.5 - 0.35, y * 1.5 - 0.35, 12.2, x * 1.5 + 0.35, y * 1.5 + 0.35, 15, claw))
    return model(name, boxes)


def hammer(name, dark, mid, light):
    return model(name, [(-0.55, -0.55, 0, 0.55, 0.55, 14, "5a3a24"), (-0.8, -0.8, -0.8, 0.8, 0.8, 0.6, dark), (-3.6, -1.9, 11, 3.6, 1.9, 15, mid),
                        (-4.4, -2.2, 10.7, -3.2, 2.2, 15.3, dark), (3.2, -2.2, 10.7, 4.4, 2.2, 15.3, light), (-0.9, -2.1, 10.8, 0.9, 2.1, 15.2, dark)])


def crossbow(name, dark, mid, light):
    """Lies flat, the bolt points towards -Y."""
    boxes = [(-0.7, -5, 0, 0.7, 6, 1.4, "5a3a24"), (-0.6, 3, -2.4, 0.6, 4.6, 0, "4a2f1d"), (-0.9, -6, -0.2, 0.9, -4.6, 1.6, dark)]
    for side in (-1, 1):
        for a, b, y, colour in ((0.8, 3.4, -5, mid), (3.4, 5.6, -4.2, mid), (5.6, 7.2, -3.2, light)):
            boxes.append((min(side * a, side * b), y - 0.6, 0.3, max(side * a, side * b), y + 0.6, 1.2, colour))
        boxes.append((min(0, side * 7), 0.4, 0.9, max(0, side * 7), 0.65, 1.1, "e6dfd0"))
    boxes += [(-0.22, -7, 1.4, 0.22, 0.6, 1.8, "a3794e"), (-0.5, -8.2, 1.1, 0.5, -7, 2.1, "c9ced6")]
    return model(name, boxes)


def wand(name, claw, gem, core):
    return model(name, [(-0.45, -0.45, 0, 0.45, 0.45, 8, "4a3448"), (-0.7, -0.7, -0.5, 0.7, 0.7, 1.8, claw), (-0.75, -0.75, 7.4, 0.75, 0.75, 8.4, claw),
                        (-0.6, -0.6, 8.4, 0.6, 0.6, 10.6, gem), (-0.3, -0.3, 10.6, 0.3, 0.3, 11.8, core)])


def bomb(name, dark, mid, light):
    """The middle of the ball is the origin."""
    return model(name, [(-2.4, -2.4, -2.4, 2.4, 2.4, 2.4, mid), (-2.7, -1.5, -1.5, 2.7, 1.5, 1.5, mid), (-1.5, -2.7, -1.5, 1.5, 2.7, 1.5, mid),
                        (-2.55, -2.55, -0.5, 2.55, 2.55, 0.5, dark), (-0.9, -0.9, 2.4, 0.9, 0.9, 3.4, light),
                        (-0.25, -0.25, 3.4, 0.25, 0.25, 5, "c9b48a"), (-0.5, -0.5, 5, 0.5, 0.5, 6, "ffb040")], 0.35)


def arrow():
    return model("Arrow", [(-0.25, -5, -0.25, 0.25, 5, 0.25, "a3794e"), (-0.6, -6.4, -0.6, 0.6, -5, 0.6, "d8dde4"),
                           (-0.9, 3.4, -0.1, 0.9, 5.4, 0.1, "e8e2d4"), (-0.1, 3.4, -0.9, 0.1, 5.4, 0.9, "e8e2d4")], 0.05)


def bolt():
    return model("Bolt", [(-1.6, -1.6, -1.6, 1.6, 1.6, 1.6, "7fd4ff"), (-1, -2.4, -1, 1, 2.8, 1, "e6f8ff"), (-0.6, 2.8, -0.6, 0.6, 5, 0.6, "7fd4ff")], 0.4)


def flame():
    return model("Flame", [(-4, -4, 0, 4, 4, 3, "e8641e"), (-3, -3, 3, 2.4, 2.6, 6, "ff8a2a"),
                           (-1.6, -2, 6, 2, 1.4, 9, "ffb547"), (-0.8, -0.8, 9, 0.8, 0.8, 11.5, "fff0a8")], 0.3)


def cursed_chest():
    wood, dark, metal, glow = "3a2436", "24162a", "6b5a78", "b44aff"
    return [model("CursedChest", [(-7, -5, 0, 7, 5, 7, wood), (-7.3, -5.3, 0, 7.3, 5.3, 1.2, dark), (-7.3, -5.3, 7, 7.3, 5.3, 8, glow),
                                  (-7, -5, 8, 7, 5, 11, wood), (-6.4, -4, 11, 6.4, 4, 12.4, dark),
                                  *[(x - 0.8, -5.5, 0, x + 0.8, 5.5, 7, metal) for x in (-5, 5)], *[(x - 0.8, -5.5, 8, x + 0.8, 5.5, 12.6, metal) for x in (-5, 5)],
                                  (-1.8, -6, 5, 1.8, -5, 10, metal), (-0.8, -6.4, 6.4, 0.8, -6, 8.6, glow)], 0.25)]


def altar():
    """A stepped block of pale stone with cut lines that shine, and a bowl of light where the relic waits."""
    pale, mid, dark, line = "9eaeb4", "7a8a94", "4c5a64", "5ce8f4"
    boxes = [(-7.6, -7.6, 0, 7.6, 7.6, 1.6, dark), (-6.8, -6.8, 1.6, 6.8, 6.8, 2.8, mid), (-5, -5, 2.8, 5, 5, 8.4, pale), (-5.3, -5.3, 4.9, 5.3, 5.3, 5.5, line, "glow"),
             (-6, -6, 8.4, 6, 6, 9.6, mid), (-7, -7, 9.6, 7, 7, 10.8, pale), (-4.4, -4.4, 10.8, 4.4, 4.4, 11.1, line, "glow")]
    for x in (-1, 1):
        for y in (-1, 1):
            a, b = sorted((x * 7.2, x * 5)), sorted((y * 7.2, y * 5))
            boxes += [(a[0], b[0], 10.8, a[1], b[1], 13.4, mid), (a[0] + 0.5, b[0] + 0.5, 13.4, a[1] - 0.5, b[1] - 0.5, 14.2, line, "glow"),
                      (a[0] + 0.3, b[0] + 0.3, 2.8, a[1] - 0.3, b[1] - 0.3, 8.4, dark)]
    for side in (-1, 1):
        # A square spiral on every side.
        for x0, z0, x1, z1 in ((-3, 3.4, 3, 3.9), (2.5, 3.4, 3, 7.9), (-3, 7.4, 3, 7.9), (-3, 5.9, -2.5, 7.9), (-3, 5.9, 1, 6.4)):
            boxes += [(x0, min(side * 5, side * 5.15), z0, x1, max(side * 5, side * 5.15), z1, line, "glow"), (min(side * 5, side * 5.15), x0, z0, max(side * 5, side * 5.15), x1, z1, line, "glow")]
    return [model("Altar", boxes, 0.18)]


def relics():
    """What the altars give; they hover above them."""
    out = []
    petals = [(-0.8, -0.8, 1, 0.8, 0.8, 4, "ffe08a", "glow")]
    for x, y in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        petals += [(min(x * 0.8, x * 3.4) - abs(y) * 1.1, min(y * 0.8, y * 3.4) - abs(x) * 1.1, 1.2, max(x * 0.8, x * 3.4) + abs(y) * 1.1, max(y * 0.8, y * 3.4) + abs(x) * 1.1, 1.9, "f79ac0"),
                   (min(x * 2.6, x * 4) - abs(y) * 0.8, min(y * 2.6, y * 4) - abs(x) * 0.8, 1.9, max(x * 2.6, x * 4) + abs(y) * 0.8, max(y * 2.6, y * 4) + abs(x) * 0.8, 3.6, "ffc4dc")]
    out.append(model("RelicPetal", petals, 0.15))
    out.append(model("RelicStoneHeart", [(-3.8, -1.5, 4.4, -0.3, 1.5, 7.4, "b0797a"), (0.3, -1.5, 4.4, 3.8, 1.5, 7.4, "b0797a"), (-3.2, -1.7, 2.8, 3.2, 1.7, 5.8, "9a6468"), (-2, -1.5, 1.4, 2, 1.5, 3, "845258"), (-0.8, -1.3, 0.4, 0.8, 1.3, 1.6, "6e4248"),
                                         *[(x, side * 1.75 - 0.05, z, x + 0.7, side * 1.75 + 0.05, z + 1.1, "ff6a4a", "glow") for side in (-1, 1) for x, z in ((-0.7, 4.7), (0, 3.8), (-0.6, 2.9))]], 0.2))
    out.append(model("RelicScarab", [(-2.4, -1.2, 1, 2.4, 1.2, 5, "2a8f86"), (-2.1, -1.5, 1.4, -0.15, 1.5, 4.7, "38b8a8"), (0.15, -1.5, 1.4, 2.1, 1.5, 4.7, "38b8a8"), (-1.5, -1.1, 5, 1.5, 1.1, 6.4, "e0b048"),
                                     (-0.8, -1, 6.4, -0.3, -0.4, 7.4, "e0b048"), (0.3, -1, 6.4, 0.8, -0.4, 7.4, "e0b048"), *[(min(s * 2.4, s * 3.8), -0.4, z, max(s * 2.4, s * 3.8), 0.4, z + 0.6, "e0b048") for s in (-1, 1) for z in (1.4, 2.8, 4.2)]], 0.15))
    out.append(model("RelicCauldron", [(-2.6, -2.6, 1.2, 2.6, 2.6, 4.6, "3a3640"), (-3, -3, 4.6, 3, 3, 5.4, "54505c"), (-2.2, -2.2, 5.4, 2.2, 2.2, 5.6, "8cf05a", "glow"), (-0.9, -1.4, 5.6, 0.1, -0.4, 6.4, "b4ff7a", "glow"),
                                       *[(x - 0.5, y - 0.5, 0, x + 0.5, y + 0.5, 1.2, "28242e") for x in (-1.9, 1.9) for y in (-1.9, 1.9)], (-3.6, -0.6, 3.4, -2.6, 0.6, 4, "54505c"), (2.6, -0.6, 3.4, 3.6, 0.6, 4, "54505c")], 0.15))
    out.append(model("RelicOldRoot", [(-0.9, -0.9, 1, 0.9, 0.9, 6, "7a5230"), (-2.8, -0.6, 0.6, -0.8, 0.6, 1.8, "8f6238"), (-3.4, -0.5, 0, -2.4, 0.5, 1, "8f6238"), (0.8, -0.7, 2, 2.6, 0.5, 3, "8f6238"), (2.2, -0.6, 0.6, 3, 0.4, 2.4, "8f6238"),
                                      (-0.5, 0.8, 1.4, 0.5, 2.8, 2.4, "8f6238"), (-0.5, -2.6, 2.6, 0.5, -0.8, 3.5, "8f6238"), (-1.9, -0.5, 5, -0.5, 0.5, 6.6, "68b84a"), (0.3, -0.5, 5.6, 2, 0.5, 7.4, "84d45c"), (-0.4, -1.1, 3.2, 0.4, -0.85, 5, "c8ff8a", "glow")], 0.15))
    out.append(model("RelicGeodeEye", [(-3, -1.2, 1.2, 3, 1.2, 5.6, "5c4a78"), (-2, -1.4, 0.6, 2, 1.4, 6.2, "6e5a8e"), (-1.6, -1.8, 1.8, 1.6, 1.8, 5, "b98cff", "glow"), (-0.7, -2, 2.4, 0.7, 2, 4.4, "f4e8ff", "glow")], 0.2))
    out.append(model("RelicColdFlame", [(-1.8, -1.8, 0.6, 1.8, 1.8, 3, "3aa0f0", "glow"), (-1.3, -1.3, 3, 1.1, 1.3, 4.8, "7accff", "glow"), (-0.5, -0.8, 4.8, 1, 0.8, 6.4, "c0ecff", "glow"), (0, -0.4, 6.4, 0.7, 0.4, 7.4, "f0fcff", "glow"),
                                        (-2.4, -0.6, 1.8, -1.6, 0.6, 3.4, "7accff", "glow"), (1.6, -0.6, 1.4, 2.3, 0.6, 2.8, "7accff", "glow")], 0.1))
    out.append(model("RelicBrand", [(-0.5, -0.5, 0, 0.5, 0.5, 5, "3c3f48"), (-0.8, -0.8, 0, 0.8, 0.8, 1.4, "6b4828"), (-2, -0.6, 5, 2, 0.6, 5.8, "3c3f48"), (-2, -0.7, 5.8, -1.2, 0.7, 7.6, "ff7a2a", "glow"), (1.2, -0.7, 5.8, 2, 0.7, 7.6, "ff7a2a", "glow"), (-0.4, -0.7, 5.8, 0.4, 0.7, 7, "ffc04a", "glow")], 0.12))
    return out


def bush(name, berries):
    dark, mid, light = "2f5424", "42702f", "5c8f40"
    boxes = [(-0.8, -0.8, 0, 0.8, 0.8, 4, "5c4030"), (-5.5, -5, 2, 5, 5.5, 8, dark), (-6.5, -2.5, 3.4, -2, 3, 9.4, mid), (1.5, -4.5, 3, 6.6, 1.5, 9.8, mid),
             (-3.6, -6.2, 3.2, 2.2, -2, 8.8, light), (-3, 1.5, 3.6, 3.6, 6.4, 10.2, mid), (-3.4, -3.2, 7, 3, 2.8, 12, light)]
    if berries:
        for x, y, z in ((-2.2, -6.9, 5.6), (0.8, -6.9, 7.2), (-7.1, 0.4, 6.4), (6.2, -1.6, 7.6), (6.2, -3.6, 5), (0.6, 5.9, 7.8), (-1.6, 5.9, 5.4), (-1.8, -3.9, 10), (1.6, 0.6, 11.6), (-7.1, -1.8, 8)):
            boxes.append((x, y, z, x + 1.5, y + 1.5, z + 1.5, "d8324a"))
    return [model(name, boxes, 0.2)]


def mushroom():
    boxes = []
    for x, y, h, r in ((-2.4, 1, 6.4, 3.4), (3, -1.8, 4, 2.5), (1.6, 4, 2.4, 1.7)):
        s = r * 0.32
        boxes += [(x - s, y - s, 0, x + s, y + s, h, "d8cfc0"), (x - r, y - r, h, x + r, y + r, h + r * 0.45, "3a8fa0"),
                  (x - r * 0.68, y - r * 0.68, h + r * 0.45, x + r * 0.68, y + r * 0.68, h + r * 0.85, "4fb8c4"),
                  (x - r * 0.8, y - r - 0.12, h + 0.2, x - r * 0.3, y - r, h + 0.9, "b8fff4", "glow"), (x + r * 0.2, y - r * 0.5, h + r * 0.85, x + r * 0.55, y - r * 0.1, h + r * 0.95, "b8fff4", "glow"),
                  (x - r * 0.4, y + r * 0.1, h + r * 0.85, x - r * 0.05, y + r * 0.45, h + r * 0.95, "b8fff4", "glow")]
    return [model("Mushroom", boxes, 0.12)]


def bag():
    cloth, dark, strap = "8a6a45", "6a4f33", "4a2f1d"
    return [model("Pack", [(-5, -3.6, 0, 5, 3.6, 8.6, cloth), (-5.3, -4, 6, 5.3, 4, 9.8, dark), (-3.6, -4.9, 1.2, 3.6, -3.6, 5, dark), (-0.8, -5.2, 4, 0.8, -3.9, 7, "c9983a"),
                           (-6.4, -2.2, 1, -5, 2.2, 5.4, dark), (5, -2.2, 1, 6.4, 2.2, 5.4, dark), (-6, -1.8, 9.8, 6, 1.8, 12.8, "4f6d8a"),
                           (-3.6, -2, 9.7, -2.6, 2, 13, strap), (2.6, -2, 9.7, 3.6, 2, 13, strap)], 0.25)]


def berries():
    boxes = [(-0.4, -0.4, 3.5, 0.4, 0.4, 9.5, "5c4030"), (0.4, -1.4, 7.6, 4.6, 1.4, 8.4, "5f8f3a"), (-4, -1.2, 8.4, -0.4, 1.2, 9.2, "4f7d32")]
    for x, y, z, r, colour in ((-2.2, -0.6, 2.4, 1.9, "c0302e"), (1.9, -1.2, 1.9, 1.9, "d23c34"), (0.2, 1.7, 3.6, 1.8, "a82828"), (2.6, 0.9, 5, 1.6, "c83430"), (-1.6, -1.6, 5.4, 1.6, "d8463c")):
        boxes += [(x - r, y - r, z - r, x + r, y + r, z + r, colour, "skin"), (x - r - 0.02, y - r - 0.06, z + r - 1.1, x - r + 1, y - r + 0.3, z + r - 0.2, "ffd9d0", "plain")]
    return [model("Berries", boxes, 0.2)]


def stew():
    wood, rim, soup = "7d5533", "9a6d42", "c9702c"
    boxes = [(-3, -3, 0, 3, 3, 1, wood), (-5, -5, 1, 5, 5, 2.2, wood)]
    for a, b, c, d in ((-6, -6, 6, -5), (-6, 5, 6, 6), (-6, -5, -5, 5), (5, -5, 6, 5)):
        boxes += [(a, b, 2, c, d, 5.4, wood), (a - 0.3, b - 0.3, 5.2, c + 0.3, d + 0.3, 6.2, rim)]
    boxes += [(-5, -5, 2.2, 5, 5, 4.9, soup, "skin"), (-3.4, -2.8, 4.7, -1.2, -0.8, 5.6, "e0b48a", "skin"), (1, 1, 4.7, 3.4, 3, 5.7, "b8573a", "skin"),
              (0.6, -3.2, 4.7, 2, -1.8, 5.5, "7fa04a", "skin"), (-2.6, 1.6, 4.7, -1, 3.2, 5.5, "e8c25a", "skin"), (3, -4, 4.6, 4, -3, 9.6, rim)]
    return [model("Stew", boxes, 0.15)]


def meat():
    return [model("Meat", [(-5, -1.6, 0.6, 3.4, 1.6, 6.4, "a8483a", "leather"), (-4, -1.9, 1.6, 2.2, 1.9, 5.4, "b85a48", "leather"), (-5.6, -1.3, 1.6, -5, 1.3, 5.4, "e8cfae", "skin"),
                           (-4.4, -1.4, 6.4, 2.4, 1.4, 7, "e8cfae", "skin"), (3.4, -0.7, 2.8, 7.2, 0.7, 4.2, "efe6d2", "bone"), (6.8, -1.1, 1.9, 8.2, 1.1, 3.4, "efe6d2", "bone"), (6.8, -1.1, 3.6, 8.2, 1.1, 5.1, "efe6d2", "bone")], 0.2)]


def horn():
    bone, dark, gold = "d8c49a", "a88a5c", "c9983a"
    boxes = [(-7.4, -0.7, 8.4, -6.4, 0.7, 10, gold)]
    for x, z, r, colour in ((-5.9, 8, 0.9, dark), (-4.6, 6.8, 1.2, dark), (-3.1, 5.6, 1.5, bone), (-1.3, 4.7, 1.9, bone), (0.8, 4.5, 2.3, bone), (3, 5.2, 2.7, bone)):
        boxes.append((x - 1.1, -r, z - r, x + 1.3, r, z + r, colour, "bone"))
    boxes += [(-2, -1.9, 2.9, -1.2, 1.9, 6.8, gold), (4.2, -3.2, 2.6, 5.4, 3.2, 9, gold), (5.2, -2.4, 3.4, 5.6, 2.4, 8.2, "3a2a20")]
    return [model("Horn", boxes, 0.15)]


def lump(name, body, spots, kind):
    boxes = [(-4.4, -3.2, 0, 3.2, 3.4, 4.6, body, "rock"), (-2.6, -2.2, 4, 3.6, 2.4, 7, body, "rock"), (1.6, -3.8, 0, 5.2, 1.8, 3.6, body, "rock"), (-5.4, -1.4, 1, -3.6, 2.2, 3.4, body, "rock")]
    for x, y, z, r in ((-2.2, -3.2, 2.4, 1.1), (1.2, -2.3, 5.6, 0.9), (3.4, -3.8, 1.9, 0.9), (-0.6, -3.1, 1, 0.7), (3.4, 0.4, 5.4, 0.8), (0.2, 0.4, 6.9, 1.1), (-3.6, 1, 4.5, 0.9), (5, -1, 2.4, 0.8)):
        boxes.append((x - r, y - r * 0.6, z - r, x + r, y + r * 0.6, z + r, spots, kind))
    return [model(name, boxes, 0.2)]


def shard():
    base = [(-4, -3, 0, 4.2, 3, 1.8, "5a6470", "rock")]
    for x, y, r, low, high in ((0, 0, 1.7, 1.2, 10.5), (-2.8, -0.8, 1.2, 1, 6.6), (2.8, -0.6, 1.3, 1, 7.6), (1, 2, 1, 1, 5.4)):
        base += [(x - r, y - r, low, x + r, y + r, high - r, "4fc4d8", "gem"), (x - r * 0.62, y - r * 0.62, high - r, x + r * 0.62, y + r * 0.62, high, "8ae4f0", "gem"), (x - r * 0.25, y - r * 0.25, high, x + r * 0.25, y + r * 0.25, high + r * 0.7, "d4fbff", "gem")]
    return [model("CrystalShard", base, 0.1)]


def spikes():
    boxes = [(-7.5, -7.5, 0, 7.5, 7.5, 1, "5c4030"), (-7.5, -0.8, 0.6, 7.5, 0.8, 1.5, "3f4148"), (-0.8, -7.5, 0.6, 0.8, 7.5, 1.5, "3f4148")]
    for x in (-5, 0, 5):
        for y in (-5, 0, 5):
            boxes += [(x - 1.1, y - 1.1, 1, x + 1.1, y + 1.1, 3, "6d727b"), (x - 0.75, y - 0.75, 3, x + 0.75, y + 0.75, 5.2, "9aa0a8"), (x - 0.35, y - 0.35, 5.2, x + 0.35, y + 0.35, 7, "e2e6ea")]
    return [model("Spikes", boxes, 0.15)]


def keg():
    wood, dark, hoop = "8a4a2e", "6a3622", "3f4148"
    boxes = [(-5, -5, 0, 5, 5, 13, wood), (-6, -3.4, 0.4, 6, 3.4, 12.6, wood), (-3.4, -6, 0.4, 3.4, 6, 12.6, wood),
             (-5.6, -5.6, 5, 5.6, 5.6, 8, dark), (-2, -6.3, 5, 2, -5.6, 8, "ffb040"), (-2, 5.6, 5, 2, 6.3, 8, "ffb040"),
             (-1, -1, 13, 1, 1, 13.8, hoop), (-0.3, -0.3, 13.8, 0.3, 0.3, 15.4, "c9b48a"), (-0.6, -0.6, 15.2, 0.6, 0.6, 16, "ffb040")]
    for z in (2, 10.2):
        boxes += [(-5.3, -5.3, z, 5.3, 5.3, z + 1.2, hoop), (-6.3, -3.6, z, 6.3, 3.6, z + 1.2, hoop), (-3.6, -6.3, z, 3.6, 6.3, z + 1.2, hoop)]
    return [model("Keg", boxes, 0.25)]


def turret():
    wood, dark, iron, light = "7a5230", "4a2f1d", "6d727b", "aab0b8"
    base = [(-7, -7, 0, 7, 7, 1.6, dark), (-1.8, -1.8, 1.6, 1.8, 1.8, 7.4, wood), (-2.6, -2.6, 6.6, 2.6, 2.6, 7.8, iron)]
    for x, y in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
        base.append((x * 4 - 1.6, y * 4 - 1.6, 1.6, x * 4 + 1.6, y * 4 + 1.6, 3.4, wood))
    head = [(-1.6, -6.5, 8, 1.6, 6, 10.6, wood), (-2.2, 2, 7.8, 2.2, 5, 11.4, iron), (-0.35, -8.6, 10.6, 0.35, 2, 11.3, "a3794e"), (-0.7, -9.8, 10.3, 0.7, -8.4, 11.6, "e2e6ea")]
    for side in (-1, 1):
        for a, b, y in ((1, 4, -6), (4, 6.4, -4.8), (6.4, 7.8, -3.2)):
            head.append((min(side * a, side * b), y - 0.8, 8.6, max(side * a, side * b), y + 0.8, 10.2, light if a > 5 else iron))
        head.append((min(0, side * 7.4), 1.2, 10.4, max(0, side * 7.4), 1.55, 10.8, "e6dfd0"))
    return [model("Turret_Base", base, 0.2), model("Turret_Head", head, 0.2)]


def pump():
    """A cask bound with iron, a rod that beats in it, a pipe down and a spout up."""
    wood, dark, iron, light, copper, shine = "7a5230", "4a2f1d", "6d727b", "aab0b8", "9a5a34", "d08a54"
    base = [(-6.5, -6.5, 0, 6.5, 6.5, 1.4, dark), (-4.4, -4.4, 1.4, 4.4, 4.4, 9.4, wood), (-5, -3, 1.6, 5, 3, 9.2, wood), (-3, -5, 1.6, 3, 5, 9.2, wood)]
    for z in (2.2, 7.4):
        base += [(-4.7, -4.7, z, 4.7, 4.7, z + 1, iron), (-5.3, -3.3, z, 5.3, 3.3, z + 1, iron), (-3.3, -5.3, z, 3.3, 5.3, z + 1, iron)]
    base += [(-3.6, -3.6, 9.4, 3.6, 3.6, 10.2, iron), (-1.6, -1.6, 10.2, 1.6, 1.6, 11, light)]
    # The pipe that drinks, over the edge and down, and a gauge.
    base += [(5, -1.2, 5, 7.6, 1.2, 7, copper), (6, -1.4, 0, 7.9, 1.4, 5.6, copper), (5.8, -1.6, 3, 8, 1.6, 3.8, shine), (-7.4, -0.9, 6.4, -5, 0.9, 8, copper), (-7.6, -1.1, 6.6, -6.4, 1.1, 10, copper), (-7.8, -1.3, 9.4, -6.2, 1.3, 10.3, shine)]
    base += [(-1.7, -6, 3.8, 1.7, -5, 7, iron), (-1.3, -6.3, 4.2, 1.3, -6, 6.6, "e6dfd0"), (-0.2, -6.5, 5.3, 0.9, -6.3, 5.7, "b8402e")]
    rod = [(-0.7, -0.7, 9, 0.7, 0.7, 14, light), (-3.4, -0.9, 12.4, 3.4, 0.9, 13.6, wood), (-3.9, -1.1, 12.2, -3, 1.1, 13.8, iron), (3, -1.1, 12.2, 3.9, 1.1, 13.8, iron)]
    return [model("Pump_Base", base, 0.2), model("Pump_Rod", rod, 0.15)]


def door():
    """Two narrow leaves in a frame. The leaves turn about the posts."""
    wood, dark, warm, iron, light = "7a5230", "4a2f1d", "8d6239", "4f545c", "9aa0a8"
    frame = [(-8, -2, 0, -7, 2, 32, dark), (7, -2, 0, 8, 2, 32, dark), (-7, -2, 31, 7, 2, 32, dark)]
    parts = [model("Door_Frame", frame, 0.1)]
    for name, side in (("Left", 1), ("Right", -1)):
        def across(a, b, y0, z0, y1, z1, colour):
            return (min(side * a, side * b), y0, z0, max(side * a, side * b), y1, z1, colour)
        leaf = [across(0.1, 2.4, -1, 0.3, 1, 30.8, wood), across(2.4, 4.7, -0.85, 0.3, 0.85, 30.8, warm), across(4.7, 6.9, -1, 0.3, 1, 30.8, wood)]
        for z in (3, 14.6, 26.4):
            leaf += [across(0.1, 6.6, -1.35, z, 1.35, z + 1.6, iron), across(1, 1.7, -1.6, z + 0.45, 1.6, z + 1.15, light), across(5.2, 5.9, -1.6, z + 0.45, 1.6, z + 1.15, light)]
        for y in (-1, 1):
            leaf.append(across(1, 1.8, min(y, y * 2.1), 17.4, max(y, y * 2.1), 20.4, light))
        parts.append(model(f"Door_{name}", leaf, 0.12, pivot=(7 * side, 0, 0)))
    return parts


def hatch():
    """A lid of two halves level with the ground. They fall open downwards."""
    wood, dark, warm, iron, light = "7a5230", "4a2f1d", "8d6239", "4f545c", "9aa0a8"
    frame = [(-8, -8, 12.5, -7, 8, 16, dark), (7, -8, 12.5, 8, 8, 16, dark), (-7, -8, 12.5, 7, -7.4, 16, dark), (-7, 7.4, 12.5, 7, 8, 16, dark)]
    parts = [model("Hatch_Frame", frame, 0.1)]
    for name, side in (("Left", 1), ("Right", -1)):
        def across(a, b, y0, z0, y1, z1, colour):
            return (min(side * a, side * b), y0, z0, max(side * a, side * b), y1, z1, colour)
        lid = [across(0.05, 6.9, y, 13.3, y + 3.6, 15.5 if i % 2 else 15.35, warm if i % 2 else wood) for i, y in enumerate((-7.3, -3.65, 0, 3.65))]
        for y in (-5.6, 3.8):
            lid += [across(0.05, 6.2, y, 13, y + 1.8, 15.8, iron), across(1, 1.8, y + 0.5, 15.8, y + 1.3, 16, light), across(4.8, 5.6, y + 0.5, 15.8, y + 1.3, 16, light)]
        lid.append(across(0.6, 1.5, -1.4, 15.3, 1.4, 15.95, light))
        parts.append(model(f"Hatch_{name}", lid, 0.12, pivot=(7 * side, 0, 14.5)))
    return parts


def lever():
    stone, pale, iron, light, wood = "686d76", "8d929b", "4f545c", "aab0b8", "8a5f37"
    base = [(-4.5, -5.5, 0, 4.5, 5.5, 1.6, stone), (-3.6, -4.6, 1.6, 3.6, 4.6, 2.4, pale), (-2.4, -3.4, 2.4, -1.1, 3.4, 4.4, iron), (1.1, -3.4, 2.4, 2.4, 3.4, 4.4, iron), (-2.7, -0.7, 2.9, 2.7, 0.7, 4.1, light)]
    arm = [(-0.7, -0.7, 2.6, 0.7, 0.7, 9, iron), (-0.95, -0.95, 7, 0.95, 0.95, 11, wood), (-1.3, -1.3, 11, 1.3, 1.3, 13.4, "c0402e"), (-0.8, -0.8, 13.4, 0.8, 0.8, 13.9, "e0705a")]
    return [model("Lever_Base", base, 0.15), model("Lever_Arm", arm, 0.12, pivot=(0, 0, 3.4))]


def plate(name, colour, mark):
    """A stone that gives way underfoot, in an iron rim. The mark tells whom it minds."""
    rim = [(-7, -7, 0, 7, -6, 0.9, "4f545c"), (-7, 6, 0, 7, 7, 0.9, "4f545c"), (-7, -6, 0, -6, 6, 0.9, "4f545c"), (6, -6, 0, 7, 6, 0.9, "4f545c")]
    top = [(-5.8, -5.8, 0, 5.8, 5.8, 1.7, colour)]
    for x in (-1, 1):
        for y in (-1, 1):
            top.append((x * 4.4 - 0.6, y * 4.4 - 0.6, 1.7, x * 4.4 + 0.6, y * 4.4 + 0.6, 2, "aab0b8"))
    if mark:
        # A skull.
        top += [(-2.4, -1, 1.7, 2.4, 2.8, 2, mark), (-1.5, -2.6, 1.7, 1.5, -1, 2, mark)]
        top += [(-1.7, 0, 2, -0.5, 1.2, 2.1, "2a1512"), (0.5, 0, 2, 1.7, 1.2, 2.1, "2a1512")]
    else:
        # Two soles.
        for x, y in ((-1.7, 0.7), (1.7, -0.7)):
            top += [(x - 0.95, y - 2.6, 1.7, x + 0.95, y + 0.9, 2, "5a5f68"), (x - 0.8, y + 1.4, 1.7, x + 0.8, y + 2.7, 2, "5a5f68")]
    return [model(f"{name}_Rim", rim, 0.1), model(f"{name}_Top", top, 0.1)]


def cord():
    """Copper cord: a knot, an arm to the edge and a climb up a wall. A coil in the bag."""
    copper, shine, clasp = "9a5a34", "d08a54", "3f4148"
    knot = [(-1.7, -1.7, 0, 1.7, 1.7, 1.3, clasp), (-1, -1, 1.3, 1, 1, 1.7, "ffb14a")]
    arm = [(-0.75, -8, 0.15, 0.75, -1.4, 0.95, copper), (-0.35, -8, 0.95, 0.35, -1.4, 1.2, shine), (-1.2, -5.6, 0, 1.2, -4.6, 1.3, clasp)]
    rise = [(-0.75, -8, 0.4, 0.75, -7.2, 16.8, copper), (-0.35, -7.3, 0.4, 0.35, -7, 16.8, shine), (-1.2, -8, 4.5, 1.2, -6.9, 5.5, clasp), (-1.2, -8, 11, 1.2, -6.9, 12, clasp)]
    coil = []
    for i, z in enumerate((0.2, 1.9, 3.6)):
        r = 5.4 - 0.5 * i
        for a, b in ((copper, shine),):
            coil += [(-r + 1.6, -r, z, r - 1.6, -r + 1.6, z + 1.5, a), (-r + 1.6, r - 1.6, z, r - 1.6, r, z + 1.5, a), (-r, -r + 1.6, z, -r + 1.6, r - 1.6, z + 1.5, a), (r - 1.6, -r + 1.6, z, r, r - 1.6, z + 1.5, a),
                     (-r + 0.7, -r + 0.7, z, -r + 1.9, -r + 1.9, z + 1.5, b), (r - 1.9, r - 1.9, z, r - 0.7, r - 0.7, z + 1.5, b), (-r + 0.7, r - 1.9, z, -r + 1.9, r - 0.7, z + 1.5, b), (r - 1.9, -r + 0.7, z, r - 0.7, -r + 1.9, z + 1.5, b)]
    coil += [(-1.1, -6, 0, 1.1, -3, 5.6, clasp)]
    return [[model("CordKnot", knot, 0.1)], [model("CordArm", arm, 0.08)], [model("CordRise", rise, 0.08)], [model("CordCoil", coil, 0.12)]]


def rails():
    wood, dark, iron, shine = "6b4828", "4a2f1d", "6d727b", "c4c9cf"
    straight = [(-6.6, y - 1.3, 0, 6.6, y + 1.3, 1.1, wood if i % 2 else dark) for i, y in enumerate((-6, -2, 2, 6))]
    for x in (-4.6, 4.6):
        straight += [(x - 0.9, -8, 1.1, x + 0.9, 8, 1.5, iron), (x - 0.45, -8, 1.5, x + 0.45, 8, 2.3, iron), (x - 0.6, -8, 2.3, x + 0.6, 8, 2.8, shine)]
        straight += [(x + s * 1.1 - 0.3, y - 0.4, 1.1, x + s * 1.1 + 0.3, y + 0.4, 1.6, "3f4148") for y in (-6, -2, 2, 6) for s in (-1, 1)]
    # From the -Y edge to the -X edge, in short steps about the corner between them.
    curve = []
    for r in (3.4, 12.6):
        steps = 5 if r < 5 else 13
        for i in range(steps):
            a, b = (math.pi / 2 * k / steps for k in (i, i + 1))
            x0, x1 = sorted((-8 + r * math.cos(a), -8 + r * math.cos(b)))
            y0, y1 = sorted((-8 + r * math.sin(a), -8 + r * math.sin(b)))
            curve += [(x0 - 0.45, y0 - 0.45 if i else -8, 1.1, x1 + 0.45, y1 + 0.45, 2.3, iron), (x0 - 0.5, y0 - 0.5 if i else -8, 2.3, x1 + 0.5, y1 + 0.5, 2.8, shine)]
            if i == steps - 1:
                curve[-2:] = [(-8, y0 - 0.45, 1.1, x1 + 0.45, y1 + 0.45, 2.3, iron), (-8, y0 - 0.5, 2.3, x1 + 0.5, y1 + 0.5, 2.8, shine)]
    for x0, y0, x1, y1 in ((-6.4, -7.2, 6.8, -4.6), (-7.2, -6.4, -4.6, 6.8), (-4.2, -3.4, 5.6, -0.8), (-3.4, -0.6, -0.8, 5.4), (-0.6, -0.6, 3.6, 2)):
        curve.append((x0, y0, 0, x1, y1, 1.1, wood))
    return [[model("Rail", straight, 0.1)], [model("RailCurve", curve, 0.06)]]


def cart():
    """An iron tub on four wheels, open towards the sky, and a keg to go in it."""
    iron, dark, light, wood = "6d727b", "3f4148", "aab0b8", "7a5230"
    tub = [(-5.6, -7, 4.4, 5.6, 7, 5.4, wood), (-6.2, -7.4, 5, -5.2, 7.4, 13, iron), (5.2, -7.4, 5, 6.2, 7.4, 13, iron), (-5.2, -7.4, 5, 5.2, -6.4, 13, iron), (-5.2, 6.4, 5, 5.2, 7.4, 13, iron)]
    tub += [(-6.7, -7.9, 12.4, -4.9, 7.9, 13.6, dark), (4.9, -7.9, 12.4, 6.7, 7.9, 13.6, dark), (-4.9, -7.9, 12.4, 4.9, -6.2, 13.6, dark), (-4.9, 6.2, 12.4, 4.9, 7.9, 13.6, dark)]
    for y in (-4.6, 0, 4.6):
        for x in (-1, 1):
            tub.append((min(x * 6.2, x * 6.6), y - 0.6, 5, max(x * 6.2, x * 6.6), y + 0.6, 12.4, dark))
            tub.append((min(x * 6.6, x * 6.85), y - 0.35, 8.4, max(x * 6.6, x * 6.85), y + 0.35, 9.1, light))
    for y in (-1, 1):
        tub += [(-2, min(y * 7.4, y * 7.75), 7, 2, max(y * 7.4, y * 7.75), 10.6, light), (-1, min(y * 7.75, y * 7.95), 8, 1, max(y * 7.75, y * 7.95), 9.6, "c0402e"), (-1.1, min(y * 7, y * 8.6), 3.6, 1.1, max(y * 7, y * 8.6), 4.8, dark)]
    tub += [(-3.4, -6.6, 3.2, 3.4, 6.6, 4.4, dark)]
    parts = [model("Cart_Tub", tub, 0.15)]
    for number, y in ((1, -4.4), (2, 4.4)):
        axle = [(-5.2, -0.5, -0.5, 5.2, 0.5, 0.5, dark)]
        for x in (-4.6, 4.6):
            axle += [(x - 0.6, -1.9, -1.1, x + 0.6, 1.9, 1.1, light), (x - 0.6, -1.1, -1.9, x + 0.6, 1.1, 1.9, light), (x - 0.8, -0.7, -0.7, x + 0.8, 0.7, 0.7, dark), (x - 0.68, -1.5, -0.25, x + 0.68, 1.5, 0.25, dark)]
        axle = [(a, b + y, c + 4.7, d, e + y, f + 4.7, colour) for a, b, c, d, e, f, colour in axle]
        parts.append(model(f"Cart_Axle{number}", axle, 0.1, pivot=(0, y, 4.7)))
    return parts


def swing(obj):
    """Pickaxe strike: wind up, hit, recover. the +X tip goes forward and down. 12 frames at 30 fps, loops while mining."""
    obj.rotation_mode = "XYZ"
    for frame, degrees in ((1, 0), (4, -28), (7, 62), (9, 48), (13, 0)):
        obj.rotation_euler = (0, math.radians(degrees), 0)
        obj.keyframe_insert("rotation_euler", frame=frame)
    obj.animation_data.action.name = "Swing"


def export(objects, path, animated):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(
        filepath=str(path), use_selection=True, apply_scale_options="FBX_SCALE_ALL", object_types={"MESH"},
        use_mesh_modifiers=True, colors_type="SRGB", bake_anim=animated, bake_anim_use_all_actions=False,
        bake_anim_use_nla_strips=False, axis_forward="-Z", axis_up="Y")


def main(root):
    out = root / "Models"
    out.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = 30
    bpy.context.scene.frame_start, bpy.context.scene.frame_end = 1, 13
    picks = [pickaxe("PickStone", "4d5058", "686d76", "8d929b"), pickaxe("PickIron", "7a7f88", "aab0b8", "e2e6ea"),
             pickaxe("PickCrystal", "2a7f96", "4fc4d8", "d4fbff")]
    swords = [sword("SwordStone", "4d4038", "7d828b", "a3a8b0"), sword("SwordIron", "5c4a2e", "b4bac2", "eef1f4"),
              sword("SwordCrystal", "2b3f55", "4fc4d8", "d4fbff")]
    swords += [hammer("HammerStone", "4d5058", "6d727b", "8d929b"), hammer("HammerIron", "5c4a2e", "aab0b8", "e2e6ea"),
               hammer("HammerCrystal", "2b3f55", "3fa8c0", "d4fbff")]
    for obj in picks + swords:
        swing(obj)
    others = [lamp(), torch(), flame(), arrow(), bolt(),
              bow("BowStone", "5a3a24", "8a5f37", "a87a4a"), bow("BowIron", "5c6068", "9aa0a8", "e2e6ea"), bow("BowCrystal", "2a5f7f", "4fc4d8", "d4fbff"),
              staff("StaffStone", "6b4828", "ff9a3c", "ffe0a0"), staff("StaffIron", "9aa0a8", "ff7a5a", "ffe6d8"),
              staff("StaffCrystal", "2a7f96", "e0c8ff", "ffffff"),
              crossbow("CrossbowStone", "4d4038", "8a5f37", "a87a4a"), crossbow("CrossbowIron", "5c6068", "9aa0a8", "e2e6ea"),
              crossbow("CrossbowCrystal", "2a5f7f", "4fc4d8", "d4fbff"),
              wand("WandStone", "6b4828", "ffc23c", "fff0b0"), wand("WandIron", "9aa0a8", "ffd84a", "fff6c8"), wand("WandCrystal", "2a7f96", "8af0ff", "ffffff"),
              bomb("BombStone", "3a2a20", "4a4640", "7a7468"), bomb("BombIron", "8a5a2a", "3c4048", "aab0b8"), bomb("BombCrystal", "2b3f55", "2a7f96", "d4fbff")]
    groups = [*(make() for make in creatures.ENEMIES), *(make() for make in natives.NATIVES), *creatures.gnomes(), creatures.farmer(), cursed_chest(), altar(), *([one] for one in relics()), spikes(), keg(), turret(), bush("Bush", False), bush("BerryBush", True), mushroom(), bag(), pump(), creatures.shield(),
              *(make() for make in creatures.FAUNA), door(), hatch(), lever(), plate("Plate", "8d929b", None), plate("FoePlate", "7d7068", "c0402e"), *cord(), *rails(), cart(),
              berries(), stew(), meat(), horn(), lump("CoalLump", "2c2b30", "4a4852", "rock"), lump("IronLump", "6f6a68", "d09a6a", "metal"), shard()]
    pack(root / "Textures/skins.png")
    for obj in picks + swords + others:
        export([obj], out / f"{obj.name}.fbx", obj in picks + swords)
    for parts in groups:
        export(parts, out / f"{parts[0].name.split('_')[0]}.fbx", False)


def add(root, make):
    """One new model; what is there already keeps its place in the picture."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts = make()
    voxel.add(root / "Textures/skins.png")
    export(parts, root / "Models" / f"{parts[0].name.split('_')[0]}.fbx", False)


if __name__ == "__main__":
    # models.py Resources --add farmer
    if "--add" in sys.argv: add(Path(sys.argv[1]), getattr(creatures, sys.argv[3]))
    else: main(Path(sys.argv[1]))
