"""The salamander that lives in the ash: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/salamander.py [-- --draft --show=Idle:0:q,Run:3:u]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from crawling import BONES, ROWS, RUN, SHIN, THIGH, WALK, clips, solver, speed, toes  # noqa: E402
from voxel_beast import DRAFT, Beast, Coat, blend, mirrored, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

SOOT, COAL, ASH = (0.075, 0.055, 0.065), (0.15, 0.115, 0.13), (0.33, 0.25, 0.25)
PAINTS = Coat({
    "dark": ((0.045, 0.03, 0.035), 0.08, 1),
    "belly": ((0.60, 0.27, 0.13), 0.12, 1),
    "ember": ((0.98, 0.27, 0.03), 0.0, 0),
    "amber": ((1.0, 0.56, 0.08), 0.0, 0),
    "spark": ((1.0, 0.90, 0.50), 0.0, 0),
}, 233)


def skin(c, up, t=0.5, luck=0.5):
    x, z = max(c[0], -1 - c[0]), c[2]
    if up < 0.28:
        return "belly"
    # Spots of live coal, a bright heart in each.
    far = ((x - 2.5) ** 2 + ((z + 40) % 7 - 3) ** 2) ** 0.5
    if up > 0.5 and far < 1.9:
        return "amber" if far < 1 else "ember"
    return blend(COAL, SOOT, PAINTS.rough(c, 3) * 1.4)


def salamander():
    m = Model("Salamander", PAINTS, 128)
    trunk(m, "Body", [(-9, 5, 3.4, 2.8), (-5, 5, 5.4, 3.8), (1, 5, 5.6, 4), (6, 5.4, 5, 3.6), (8, 5.6, 4, 3.2)], skin, None, power=3)
    # A round blunt head, blushing cheeks, gills like small flames.
    trunk(m, "Head", [(8, 7, 4.4, 3.4), (10, 7.2, 6.4, 4), (14, 7, 6.4, 3.8), (17, 6.5, 4.8, 2.8)], lambda c, up, t, luck: blend(COAL, SOOT, PAINTS.rough(c, 3)), None, power=3)
    mirrored(m, "Head", 3, 9, 11, 7, 13, 15, blend(COAL, ASH, 0.3))
    mirrored(m, "Head", 4, 9, 12, 8, 13, 16, "amber")
    mirrored(m, "Head", 5, 9, 13, 8, 12, 17, "dark")
    mirrored(m, "Head", 5, 11, 16, 6, 12, 17, "spark")
    mirrored(m, "Lid_L", 3, 13, 11, 8, 14, 16, blend(COAL, ASH, 0.5), "Lid_R")
    mirrored(m, "Head", 5, 6, 15, 7, 8, 17, "ember")
    for y, z, far in ((11, 8, 10), (8, 8, 11), (5, 8, 9)):
        mirrored(m, "Head", 5, y, z, far, y + 2, z + 2, "ember")
        mirrored(m, "Head", far, y, z, far + 2, y + 2, z + 2, "amber")
    m.box("Jaw", -5, 3, 9, 5, 5, 16, "belly")
    m.box("Jaw", -3, 3, 16, 3, 5, 17, "belly")
    trunk(m, "Tail1", [(-16, 4.5, 2.4, 2.6), (-8, 5, 3.6, 3)], skin, None, power=4)
    trunk(m, "Tail2", [(-22, 3.5, 1.5, 2), (-15, 4.5, 2.4, 2.6)], skin, None, power=5)
    m.box("Tail2", -1, 6, -21, 1, 8, -15, "ember")
    m.box("Tail1", -1, 7, -15, 1, 9, -9, "ember")
    # The tip burns.
    m.box("Tail3", -1, 2, -25, 1, 5, -20, SOOT)
    m.box("Tail3", -2, 2, -28, 2, 6, -24, "ember")
    m.box("Tail3", -1, 3, -31, 1, 7, -27, "amber")
    m.box("Tail3", -1, 6, -29, 1, 9, -27, "spark")
    toes(m, blend(COAL, SOOT, 0.4), ASH)
    return m


if __name__ == "__main__":
    beast = Beast("Salamander", BONES, salamander(), solver(BONES, ROWS, THIGH, SHIN), clips(), {"Idle", "Walk", "Run"}, rolls=("Die",))
    beast.build(128, 2500, (-0.5, -0.65, -0.25), (0.5, 1.05, 0.55))
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {beast.wide(['Body']):.2f} m wide")
    beast.finish("salamander", [("Idle", 0, "f"), ("Idle", 20, "b"), ("Idle", 55, "c"), ("Walk", 5, "u"), ("Run", 2, "u"), ("Run", 6, "q"), ("Hit", 3, "q"), ("Die", 26, "q")], (0, 0, 0.14), 0.9, 50)
