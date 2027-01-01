"""The hare: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/hare.py [-- --draft --show=Idle:0:q,Run:3:l]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import grazers  # noqa: E402
from grazers import poses, skeleton, solver, speed, stands  # noqa: E402
from voxel_beast import DRAFT, SIDES, Beast, Coat, blend, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

BACK, FLANK, WARM, CREAM = (0.33, 0.24, 0.16), (0.53, 0.40, 0.27), (0.67, 0.53, 0.37), (0.90, 0.83, 0.70)
PAINTS = Coat({
    "dark": ((0.07, 0.045, 0.04), 0.08, 1),
    "pink": ((0.78, 0.50, 0.45), 0.08, 1),
    "iris": ((0.42, 0.22, 0.08), 0.05, 1),
    "white": ((0.97, 0.95, 0.90), 0.0, 1),
}, 227)

SPREAD, FRONT, REAR = 3, 4, -5
BONES = skeleton((0, 7, -4), (0, 8, -1), (0, 9, 4), (0, 11, 6), (0, 9, 9), (2, 17, 6), (0, 9, -9), [("Head_Socket", (0, 18, 7), "Head"), ("Mouth_Socket", (0, 9, 13), "Head")], SPREAD, (6, 4, 2), (7, 5, 3), FRONT, REAR)


def coat(c, up, t=0.5, luck=0.5):
    spot = PAINTS.rough(c, 2.5) - 0.5
    u = up + 0.3 * spot
    return blend(CREAM, WARM, u / 0.25) if u < 0.25 else blend(WARM, FLANK, (u - 0.25) / 0.25) if u < 0.5 else blend(FLANK, BACK, (u - 0.5) / 0.4)


def body(m):
    trunk(m, "Pelvis", [(-9, 7, 3.4, 4), (-7, 7.5, 5, 5), (-2, 8, 5, 5.2), (-1.9, 8, 3.4, 4), (1, 8, 3.4, 4)], coat, None, power=3.4)
    trunk(m, "Spine", [(-2, 8, 4.4, 5.2), (2, 7.5, 4.4, 4.6), (6, 7.5, 4, 4)], coat, None, power=3.4)
    m.box("Neck", -3, 6, 4, 3, 12, 8, blend(WARM, FLANK, 0.3))
    m.box("Neck", -3, 5, 6, 3, 8, 8, CREAM)
    m.box("Tail_1", -2, 7, -12, 2, 11, -9, "white")
    m.box("Tail_1", -2, 10, -11, 2, 12, -9, blend(BACK, FLANK, 0.3))


def head(m):
    trunk(m, "Head", [(4, 13, 4, 4), (6, 13, 5, 4.6), (10, 12.5, 5, 4.4), (12, 12, 3.6, 3.2)], lambda c, up, t, luck: coat(c, 0.15 + 0.6 * up), None, power=4)
    m.box("Head", -3, 9, 10, 3, 12, 14, CREAM)
    m.box("Head", -1, 11, 13, 1, 12, 15, "pink")
    m.box("Head", -2, 9, 13, 2, 10, 14, blend(CREAM, WARM, 0.5))
    m.box("Jaw", -2, 8, 8, 2, 9, 13, CREAM)
    m.box("Jaw", -1, 8, 13, 1, 9, 14, "white")
    for s in (1, -1):
        def part(x0, y0, z0, x1, y1, z1, paint):
            m.box("Head", *((x0, y0, z0, x1, y1, z1) if s > 0 else (-x1, y0, z0, -x0, y1, z1)), paint)
        part(3, 12, 8, 6, 15, 12, "dark")
        part(4, 12, 9, 6, 13, 12, "iris")
        part(3, 14, 11, 4, 15, 12, "white")
        part(3, 15, 8, 6, 16, 11, CREAM)
    for name, s in SIDES:
        x = 1 if s > 0 else -4
        m.box(f"Ear_{name}", x, 16, 5, x + 3, 27, 7, blend(FLANK, BACK, 0.25))
        m.box(f"Ear_{name}", x + 1, 18, 6, x + 2, 26, 8, None)
        m.box(f"Ear_{name}", x + 1, 18, 5, x + 2, 26, 7, "pink")
        m.box(f"Ear_{name}", x if s < 0 else x + 1, 27, 5, x + 2 if s < 0 else x + 3, 29, 7, "dark")


def legs(m):
    for name, s in SIDES:
        c = s * SPREAD
        m.box(f"FrontLeg_{name}", c - (1 if s > 0 else 2), 3, FRONT - 1, c + (2 if s > 0 else 1), 8, FRONT + 2, blend(WARM, FLANK, 0.5))
        m.box(f"FrontShin_{name}", c - 1, 2, FRONT - 1, c + 1, 4, FRONT + 1, WARM)
        m.box(f"FrontFoot_{name}", c - 1, 0, FRONT - 1, c + 1, 2, FRONT + 3, CREAM)
        # Great haunches and long hind feet.
        out = c + (1 if s > 0 else -1)
        m.box(f"BackLeg_{name}", out - 2, 4, REAR - 3, out + 2, 9, REAR + 4, blend(FLANK, WARM, 0.35))
        m.box(f"BackLeg_{name}", out - 2, 9, REAR - 2, out + 2, 11, REAR + 3, blend(FLANK, WARM, 0.1))
        m.box(f"BackShin_{name}", out - 1, 2, REAR - 2, out + 1, 6, REAR + 2, WARM)
        m.box(f"BackFoot_{name}", out - 1, 0, REAR - 2, out + 2 if s > 0 else out + 1, 2, REAR + 5, CREAM)


def hare():
    m = Model("Hare", PAINTS, 128)
    body(m)
    head(m)
    legs(m)
    return m


READY = stands(SPREAD, FRONT, REAR, body=(0, -0.4, 0), hips=(-10, 0, 0), chest=(4, 0, 0), ears=(8, 8), fl=(3, 0, 5), fr=(-3, 0, 4), bl=(3, 0, -4), br=(-3, 0, -4))
pose, solve = poses(READY), solver(BONES, ball=2)
WALK, RUN = (12, 0.40, 8.0), (8, 0.28, 13.0)
DOWN = dict(body=(0, -0.4, 0), chest=(12, 0, 0), neck=(30, 0, 0), head=(4, 0, 0))
CLIPS = dict(Idle=lambda: grazers.idle(READY, 1.2), Feed=lambda: grazers.feed(READY, DOWN), Walk=lambda: grazers.run(READY, WALK, SPREAD, FRONT, REAR, 2.5, 1.2, 7, hips=(6, 0, 0)),
             Run=lambda: grazers.run(READY, RUN, SPREAD, FRONT, REAR, 5, 3.2, 16, hips=(8, 0, 0), ears=(50, 50)), Hit=lambda: grazers.hit(READY), Die=lambda: grazers.die(READY, SPREAD, FRONT, REAR))

if __name__ == "__main__":
    beast = Beast("Hare", BONES, hare(), solve, CLIPS, {"Idle", "Walk", "Run", "Feed"}, rolls=("Die",), flies=("Walk", "Run"))
    beast.build(128, 2500, (-0.3, -0.5, -0.02), (0.3, 0.5, 1.0))
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {beast.wide(['Spine']):.2f} m wide")
    beast.finish("hare", [("Idle", 0, "f"), ("Idle", 20, "b"), ("Feed", 12, "l"), ("Walk", 5, "l"), ("Run", 2, "l"), ("Run", 6, "q"), ("Hit", 3, "q"), ("Die", 26, "q")], (0, 0, 0.36), 0.8, 54)
