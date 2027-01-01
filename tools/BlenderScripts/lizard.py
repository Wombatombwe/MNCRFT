"""The lizard of the desert: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/lizard.py [-- --draft --show=Idle:0:q,Run:3:u]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from crawling import BONES, ROWS, RUN, SHIN, THIGH, WALK, clips, solver, speed, toes  # noqa: E402
from voxel_beast import DRAFT, Beast, Coat, blend, mirrored, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

RUST, SAND, GOLD, CREAM = (0.38, 0.16, 0.075), (0.72, 0.43, 0.18), (0.86, 0.62, 0.29), (0.94, 0.86, 0.66)
PAINTS = Coat({
    "dark": ((0.06, 0.045, 0.04), 0.08, 1),
    "sky": ((0.13, 0.55, 0.58), 0.10, 1),
    "sky_light": ((0.35, 0.78, 0.74), 0.08, 1),
    "iris": ((0.93, 0.62, 0.14), 0.05, 1),
    "white": ((0.98, 0.96, 0.90), 0.0, 1),
}, 229)


def scales(c, up, t=0.5, luck=0.5):
    x, y, z = max(c[0], -1 - c[0]), c[1], c[2]
    if up < 0.3:
        return CREAM
    # Saddles of rust over the back, and blue drops between them.
    if up > 0.55 and (z + x) % 6 < 2:
        return blend(RUST, SAND, 0.2 * PAINTS.rough(c, 2))
    if 0.4 < up < 0.75 and (z + 2) % 6 < 1:
        return "sky_light"
    return blend(SAND, GOLD, 1.2 - 1.2 * up)


def lizard():
    m = Model("Lizard", PAINTS, 128)
    trunk(m, "Body", [(-9, 5, 3, 2.6), (-5, 5, 4.6, 3.4), (0, 5, 5, 3.6), (6, 5.4, 4.4, 3.4), (8, 5.6, 3.4, 3)], scales, None, power=3.2)
    for z in range(-8, 8, 3):
        m.box("Body", -1, 7, z, 1, 10 - (abs(z) > 6), z + 2, "sky")
    # A wide friendly head with the eyes high on the sides.
    trunk(m, "Head", [(8, 7, 3.6, 3), (10, 7, 5.4, 3.4), (14, 7, 5.2, 3.2), (17, 6.5, 3.6, 2.4)], lambda c, up, t, luck: blend(SAND, GOLD, 0.7 if up < 0.5 else 0.25) if (c[2] + abs(c[0])) % 7 else RUST, None, power=3.6)
    mirrored(m, "Head", 3, 8, 10, 6, 12, 14, blend(SAND, GOLD, 0.5))
    mirrored(m, "Head", 4, 9, 10, 7, 12, 14, "iris")
    mirrored(m, "Head", 5, 9, 11, 7, 12, 13, "dark")
    mirrored(m, "Head", 6, 11, 13, 7, 12, 14, "white")
    mirrored(m, "Lid_L", 3, 12, 10, 7, 13, 14, blend(SAND, RUST, 0.4), "Lid_R")
    mirrored(m, "Head", 1, 7, 16, 2, 8, 18, "dark")
    m.box("Jaw", -4, 3, 9, 4, 5, 16, CREAM)
    m.box("Jaw", -3, 3, 16, 3, 5, 17, CREAM)
    trunk(m, "Tail1", [(-16, 4.5, 2, 2), (-8, 5, 3.2, 2.6)], scales, None, power=4)
    trunk(m, "Tail2", [(-22, 3.5, 1.5, 1.5), (-15, 4, 2, 2)], scales, None, power=5)
    for k, z in enumerate(range(-28, -20, 2)):
        m.box("Tail3", -1, 2, z, 1, 4, z + 2, "sky" if k % 2 else RUST)
    toes(m, blend(SAND, RUST, 0.25), GOLD)
    return m


if __name__ == "__main__":
    beast = Beast("Lizard", BONES, lizard(), solver(BONES, ROWS, THIGH, SHIN), clips(), {"Idle", "Walk", "Run"}, rolls=("Die",))
    beast.build(128, 2500, (-0.45, -0.65, -0.25), (0.45, 1.0, 0.5))
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {beast.wide(['Body']):.2f} m wide")
    beast.finish("lizard", [("Idle", 0, "f"), ("Idle", 20, "b"), ("Idle", 55, "c"), ("Walk", 5, "u"), ("Run", 2, "u"), ("Run", 6, "q"), ("Hit", 3, "q"), ("Die", 26, "q")], (0, 0, 0.14), 0.85, 50)
