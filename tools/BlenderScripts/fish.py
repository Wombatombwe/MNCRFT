"""The fish: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/fish.py [-- --draft --show=Idle:0:l,Run:3:u]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from two_legs import plus  # noqa: E402
from voxel_beast import DRAFT, SIDES, Beast, Coat, blend, mirrored, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402
from winged import pair, ready, solver, wave  # noqa: E402

DEEP, BLUE, LIGHT, SILVER = (0.06, 0.20, 0.33), (0.14, 0.40, 0.55), (0.36, 0.65, 0.72), (0.86, 0.90, 0.86)
PAINTS = Coat({
    "dark": ((0.05, 0.045, 0.05), 0.08, 1),
    "gold": ((0.95, 0.68, 0.22), 0.05, 1),
    "white": ((1.0, 1.0, 0.96), 0.0, 1),
    "fin": ((0.88, 0.40, 0.13), 0.10, 1),
    "fin_light": ((0.97, 0.66, 0.28), 0.08, 1),
}, 257)
BONES = [("Root", (0, 0, 0), None), ("Body", (0, 6, 0), "Root"), ("Head", (0, 6, 3), "Body"), ("Jaw", (0, 4, 6), "Head"), ("Tail1", (0, 6, -4), "Body"), ("Tail2", (0, 6, -9), "Tail1")]
BONES += pair("Fin", (3, 4, 3), "Body") + [("Head_Socket", (0, 11, 5), "Head"), ("Mouth_Socket", (0, 5, 10), "Head")]


def scales(c, up, t=0.5, luck=0.5):
    y, z = c[1], c[2]
    base = blend(SILVER, LIGHT, (up - 0.1) / 0.3) if up < 0.4 else blend(LIGHT, BLUE, (up - 0.4) / 0.2) if up < 0.6 else blend(BLUE, DEEP, (up - 0.6) / 0.3)
    return blend(base, DEEP, 0.35) if 0.35 < up < 0.9 and (z + (y % 2) * 2) % 4 == 0 else base


def fish():
    m = Model("Fish", PAINTS, 128)
    trunk(m, "Body", [(-5, 6, 2.4, 3.4), (-1, 6, 3.4, 4.6), (4, 6, 3.4, 4.6)], scales, None, power=2.8)
    trunk(m, "Head", [(3, 6, 3.4, 4.6), (7, 6, 3.2, 3.8), (10, 5.5, 2.2, 2.4)], lambda c, up, t, luck: blend(SILVER, LIGHT, 2 * up) if up < 0.5 else blend(BLUE, DEEP, up - 0.5), None, power=3.2)
    mirrored(m, "Head", 2, 5, 5, 4, 9, 9, "gold")
    mirrored(m, "Head", 3, 6, 6, 5, 9, 9, "dark")
    mirrored(m, "Head", 4, 8, 8, 5, 9, 9, "white")
    m.box("Jaw", -2, 2, 5, 2, 4, 10, SILVER)
    m.box("Jaw", -1, 3, 9, 1, 4, 11, "fin_light")
    trunk(m, "Tail1", [(-10, 6, 1, 1.6), (-4, 6, 2.4, 3.4)], scales, None, power=3)
    for k, (low, high) in enumerate(((4, 8), (3, 9), (2, 10), (1, 11), (0, 12), (0, 12), (-1, 13))):
        for y in range(low, high):
            if k < 4 or abs(y + 0.5 - 6) > k - 3:
                m.box("Tail2", 0 if k > 1 else -1, y, -10 - k, 1, y + 1, -9 - k, "fin" if (y + k) % 3 else "fin_light")
    for z, high in ((-4, 12), (-3, 13), (-2, 14), (-1, 14), (0, 13), (1, 13), (2, 12)):
        m.box("Body", 0, 10, z, 1, high, z + 1, "fin" if z % 2 else "fin_light")
    for name, s in SIDES:
        for k, (x0, x1) in enumerate(((3, 6), (3, 8), (3, 8), (4, 7))):
            m.box(f"Fin_{name}", x0 if s > 0 else -x1, 3, 3 - k, x1 if s > 0 else -x0, 4, 4 - k, "fin_light" if k % 2 else "fin")
    return m


P, solve = ready(BONES, body=(0, 1, 0)), solver(BONES)


def swims(frames, beats, far):
    def at(f):
        t = beats * f / frames
        return plus(P, body=(0.6 * far / 20 * wave(t), 0.4 * wave(f / frames), 0), Body=(0, -0.35 * far * wave(t), 0), Head=(0, 0.25 * far * wave(t, late=0.05), 0), Tail1=(0, 0.9 * far * wave(t, late=0.15), 0), Tail2=(0, 1.3 * far * wave(t, late=0.3), 0), Jaw=(6 + 6 * wave(2 * f / frames), 0, 0),
                    Fin=(0, 0, 14 + 16 * wave(t, late=0.1)))
    return frames, at


def hit():
    away = plus(P, Body=(0, 24, -20), Head=(0, 16, 0), Tail1=(0, 34, 0), Tail2=(0, 34, 0), Jaw=(24, 0, 0), Fin=(0, 0, 50))
    return 12, [(0, P, "soft"), (3, away, "land"), (12, P, "soft")]


def die():
    up = {**plus(P, Body=(0, 10, 0), Tail1=(0, -14, 0), Tail2=(0, -18, 0), Jaw=(18, 0, 0), Fin=(0, 0, 30)), "fall": (0, 0, 165)}
    return 24, [(0, P, "soft"), (4, plus(P, Body=(0, -30, 0), Tail1=(0, -40, 0), Tail2=(0, -40, 0), Jaw=(20, 0, 0)), "land"), (16, up, "soft"), (24, up, "line")]


CLIPS = dict(Idle=lambda: swims(48, 2, 15), Run=lambda: swims(20, 2, 26), Hit=hit, Die=die)

if __name__ == "__main__":
    beast = Beast("Fish", BONES, fish(), solve, CLIPS, {"Idle", "Run"}, rolls=("Die",), flies=("Idle", "Run", "Hit"))
    beast.build(128, 1500, (-0.3, -0.4, -0.05), (0.3, 0.6, 0.5))
    beast.finish("fish", [("Idle", 0, "f"), ("Idle", 6, "l"), ("Idle", 6, "u"), ("Run", 3, "u"), ("Run", 8, "q"), ("Idle", 20, "b"), ("Hit", 3, "q"), ("Die", 24, "q")], (0, 0, 0.2), 0.62, 54)
