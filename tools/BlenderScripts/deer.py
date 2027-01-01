"""The deer: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/deer.py [-- --draft --show=Idle:0:q,Run:3:l]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import grazers  # noqa: E402
from grazers import poses, skeleton, solver, speed, stands  # noqa: E402
from voxel_beast import DRAFT, SIDES, Beast, Coat, blend, mirrored, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

BACK, FLANK, WARM, CREAM = (0.27, 0.145, 0.075), (0.47, 0.265, 0.13), (0.60, 0.37, 0.19), (0.84, 0.72, 0.53)
PAINTS = Coat({
    "dark": ((0.075, 0.05, 0.045), 0.08, 1),
    "hoof": ((0.13, 0.095, 0.085), 0.10, 0.8),
    "spot": ((0.90, 0.80, 0.62), 0.05, 1),
    "pink": ((0.66, 0.42, 0.34), 0.08, 1),
    "horn": ((0.62, 0.50, 0.34), 0.10, 1),
    "tine": ((0.86, 0.78, 0.60), 0.06, 1),
    "white": ((0.97, 0.95, 0.90), 0.0, 1),
    "iris": ((0.36, 0.19, 0.08), 0.05, 1),
}, 211)

SPREAD, FRONT, REAR = 5, 9, -10
BONES = skeleton((0, 28, -9), (0, 29, -2), (0, 31, 10), (0, 43, 15), (0, 39, 20), (5, 48, 14), (0, 31, -16), [("Head_Socket", (0, 52, 16), "Head"), ("Mouth_Socket", (0, 39, 28), "Head")],
                 SPREAD, (26, 14, 4), (27, 17, 8), FRONT, REAR)


def coat(c, up):
    if up < 0.24:
        return blend(CREAM, WARM, (up - 0.1) / 0.3)
    return blend(WARM, FLANK, (up - 0.24) / 0.3) if up < 0.55 else blend(FLANK, BACK, (up - 0.6) / 0.3)


def hide(c, up, t, luck):
    # Rows of spots along the back.
    x, y, z = max(c[0], -1 - c[0]), c[1], c[2]
    if 0.58 < up < 0.93 and (z + (y // 3) * 2) % 5 < 1.5 and y % 3 < 2 and x > 1:
        return "spot"
    return coat(c, up)


def body(m):
    trunk(m, "Pelvis", [(-17, 29, 4.5, 4), (-14, 28.5, 6.8, 6), (-8, 28.5, 7.3, 6.7), (-2, 28.5, 6.6, 6.2), (-1.9, 28.5, 4.6, 4.6), (3, 28.5, 4.6, 4.6)], hide, None, power=3.6)
    trunk(m, "Spine", [(-2, 28.5, 6.6, 6.2), (4, 28.5, 7.4, 7.2), (10, 28.5, 7, 7.2), (13, 29, 5, 5.4)], hide, None, power=3.6)
    trunk(m, "Neck", [(27, 10.5, 4.5, 4.6), (32, 11.5, 4.4, 4.4), (38, 13.5, 3.8, 3.8), (44, 15, 3.5, 3.4)], lambda c, up, t, luck: blend(CREAM, WARM, 0.2) if up > 0.72 and c[1] < 41 else coat(c, 0.62 if up > 0.3 else 0.85), None, axis=1, power=3.4)
    # The scut: white below, and it goes up like a flag.
    m.box("Tail_1", -2, 25, -18, 2, 32, -16, blend(FLANK, BACK, 0.5))
    m.box("Tail_1", -2, 24, -17, 2, 31, -15, "spot")
    m.box("Pelvis", -3, 24, -17, 3, 30, -16, "spot")


def head(m):
    def face(c, up, t, luck):
        return blend(CREAM, WARM, 0.25) if up < 0.25 else blend(FLANK, BACK, 0.35) if abs(c[0] + 0.5) < 2 and up > 0.7 else blend(WARM, FLANK, 0.4)
    trunk(m, "Head", [(10, 44, 4.6, 4.4), (13, 44, 6, 5.4), (19, 43.5, 6, 5.2), (21, 42.5, 4.6, 3.8)], face, None, power=4)
    m.box("Head", -3, 39, 20, 3, 44, 26, blend(WARM, CREAM, 0.25))
    m.box("Head", -2, 44, 20, 2, 45, 24, blend(FLANK, BACK, 0.3))
    m.box("Head", -3, 39, 24, 3, 42, 26, blend(CREAM, WARM, 0.1))
    m.box("Head", -2, 42, 25, 2, 44, 27, "dark")
    m.box("Jaw", -2, 37, 18, 2, 39, 25, blend(CREAM, WARM, 0.15))
    for s in (1, -1):
        def part(bone, x0, y0, z0, x1, y1, z1, paint):
            m.box(bone, *((x0, y0, z0, x1, y1, z1) if s > 0 else (-x1, y0, z0, -x0, y1, z1)), paint)
        # Great dark eyes at the sides that look ahead as well.
        part("Head", 4, 42, 18, 7, 47, 21, "dark")
        part("Head", 5, 43, 19, 7, 45, 22, "iris")
        part("Head", 5, 45, 20, 6, 46, 22, "white")
        part("Head", 4, 47, 18, 7, 48, 21, blend(WARM, CREAM, 0.5))
        # Antlers: a beam that leans back and out, with three tines.
        for x0, y0, z0, x1, y1, z1, what in ((1, 48, 14, 4, 51, 17, "horn"), (3, 50, 12, 5, 56, 14, "horn"), (4, 55, 11, 8, 57, 13, "horn"), (7, 56, 11, 9, 63, 13, "horn"), (8, 62, 12, 10, 66, 14, "tine"),
                                             (3, 52, 14, 5, 54, 19, "horn"), (3, 53, 18, 5, 57, 20, "tine"), (5, 57, 12, 7, 61, 14, "tine"), (9, 58, 12, 12, 60, 14, "tine")):
            part("Head", x0, y0, z0, x1, y1, z1, what)
    for name, s in SIDES:
        for k, (a, b) in enumerate(((5, 8), (5, 11), (6, 13), (8, 12))):
            m.box(f"Ear_{name}", *((a, 45 + k, 13, b, 46 + k, 15) if s > 0 else (-b, 45 + k, 13, -a, 46 + k, 15)), blend(FLANK, BACK, 0.4))
            if k in (1, 2):
                m.box(f"Ear_{name}", *((a + 1, 45 + k, 14, b - 1, 46 + k, 15) if s > 0 else (1 - b, 45 + k, 14, -a - 1, 46 + k, 15)), "pink")


def legs(m):
    for name, s in SIDES:
        c = s * SPREAD
        fur = lambda p, up, t, luck: coat(p, 0.42)  # noqa: E731
        trunk(m, f"FrontLeg_{name}", [(13, FRONT, 1.8, 2), (18, FRONT, 3.6, 2.8), (28, FRONT, 3.6, 3.6)], fur, None, axis=1, middle=c, power=5)
        trunk(m, f"BackLeg_{name}", [(16, REAR, 1.9, 2.4), (21, REAR, 3.6, 3.8), (30, REAR - 0.5, 3.6, 4.4)], fur, None, axis=1, middle=c, power=5)
        m.box(f"FrontShin_{name}", c - 1, 4, FRONT - 1, c + 1, 14, FRONT + 1, blend(FLANK, WARM, 0.5))
        m.box(f"BackShin_{name}", c - 1, 8, REAR - 2, c + 1, 17, REAR + 1, blend(FLANK, WARM, 0.5))
        for bone, z, top in ((f"FrontFoot_{name}", FRONT, 5), (f"BackFoot_{name}", REAR, 9)):
            m.box(bone, c - 1, 2, z - 1, c + 1, top, z + 1, blend(FLANK, BACK, 0.4))
            m.box(bone, c - 2, 2, z - 1, c + 2, 4, z + 2, "spot")
            m.box(bone, c - 2, 0, z - 1, c + 2, 2, z + 3, "hoof")


def deer():
    m = Model("Deer", PAINTS, 128)
    m.deep, m.still = 0, ()
    body(m)
    head(m)
    legs(m)
    return m


READY = stands(SPREAD, FRONT, REAR, neck=(4, 0, 0), head=(2, 0, 0))
pose, solve = poses(READY), solver(BONES)
WALK, RUN = (26, 0.62, 20.0), (14, 0.30, 26.0)
DOWN = dict(body=(0, -3, 0), hips=(-2, 0, 0), chest=(15, 0, 0), neck=(96, 0, 0), head=(-38, 0, 0), fl=(1, 0, 6), fr=(-1, 0, -3))
CLIPS = dict(Idle=lambda: grazers.idle(READY), Feed=lambda: grazers.feed(READY, DOWN), Walk=lambda: grazers.walk(READY, WALK, SPREAD, FRONT, REAR, 4),
             Run=lambda: grazers.run(READY, RUN, SPREAD, FRONT, REAR, 8, 2.4, 9, neck=(10, 0, 0), head=(-4, 0, 0), ears=(30, 30), tail=(130, 0)), Hit=lambda: grazers.hit(READY), Die=lambda: grazers.die(READY, SPREAD, FRONT, REAR))

if __name__ == "__main__":
    beast = Beast("Deer", BONES, deer(), solve, CLIPS, {"Idle", "Walk", "Run", "Feed"}, rolls=("Die",), flies=("Run",))
    beast.build(128, 3500, (-0.5, -1.0, -0.02), (0.5, 0.8, 2.2))
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {beast.wide(['Spine']):.2f} m wide")
    beast.finish("deer", [("Idle", 0, "f"), ("Idle", 20, "b"), ("Feed", 12, "l"), ("Walk", 5, "l"), ("Run", 2, "l"), ("Run", 9, "q"), ("Hit", 3, "q"), ("Die", 26, "q")], (0, 0, 0.95), 1.75, 54)
