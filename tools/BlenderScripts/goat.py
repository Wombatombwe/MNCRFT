"""The mountain goat: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/goat.py [-- --draft --show=Idle:0:q,Run:3:l]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import grazers  # noqa: E402
from grazers import poses, skeleton, solver, speed, stands  # noqa: E402
from voxel_beast import DRAFT, SIDES, Beast, Coat, Fur, blend, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

SHADE, WOOL, SNOW, GREY = (0.52, 0.47, 0.41), (0.76, 0.72, 0.64), (0.92, 0.90, 0.85), (0.30, 0.27, 0.26)
PAINTS = Coat({
    "dark": ((0.06, 0.05, 0.05), 0.08, 1),
    "hoof": ((0.12, 0.10, 0.10), 0.10, 0.8),
    "pink": ((0.72, 0.48, 0.43), 0.08, 1),
    "horn": ((0.33, 0.27, 0.22), 0.14, 1),
    "ring": ((0.53, 0.45, 0.35), 0.10, 1),
    "gold": ((0.90, 0.64, 0.20), 0.05, 1),
    "white": ((0.98, 0.97, 0.93), 0.0, 1),
}, 223)

SPREAD, FRONT, REAR = 5, 7, -9
BONES = skeleton((0, 19, -7), (0, 20, -2), (0, 22, 8), (0, 29, 12), (0, 25, 17), (5, 33, 12), (0, 23, -13), [("Mane", (0, 23, 18), "Jaw"), ("Head_Socket", (0, 36, 13), "Head"), ("Mouth_Socket", (0, 25, 24), "Head")],
                 SPREAD, (17, 9, 3), (18, 11, 5), FRONT, REAR)


def wool(c, up, t, luck):
    u = up + 0.3 * (luck - 0.5)
    base = blend(WOOL, SNOW, (u - 0.35) / 0.4) if u > 0.35 else blend(SHADE, WOOL, u / 0.35)
    return blend(base, SHADE, 0.3) if t < 0.2 else base


def body(m):
    trunk(m, "Pelvis", [(-14, 20, 5.5, 5.5), (-11, 19, 6.4, 7), (-2, 19, 6.4, 7), (-1.9, 19.5, 3.7, 4), (3, 19.5, 3.7, 4)], wool, Fur(7, 7, 1.1, 0, 3), power=3.6)
    trunk(m, "Spine", [(-2, 19, 6.4, 7), (4, 19.5, 6.8, 7.8), (10, 20, 6.6, 7), (11, 20, 5.4, 6)], wool, Fur(7, 7, 1.1, 0, 3), power=3.6)
    trunk(m, "Neck", [(17, 9, 4.6, 4.2), (23, 10, 5, 4.8), (30, 12, 4.4, 4)], lambda c, up, t, luck: wool(c, 0.4 + 0.5 * PAINTS.rough(c, 3), 0.5, 0.5), None, axis=1, power=4)
    # Long locks under the breast, and the tail that stands up.
    for x, low in ((-4, 15), (-2, 13), (0, 14), (2, 16)):
        m.box("Neck", x, low, 12, x + 2, 24, 15, blend(SNOW, WOOL, 0.3 if x % 4 else 0))
    m.box("Tail_1", -2, 22, -16, 2, 26, -13, "white")
    m.box("Tail_1", -1, 25, -17, 1, 29, -15, blend(SNOW, WOOL, 0.3))


def head(m):
    trunk(m, "Head", [(9, 31, 4.4, 4.4), (12, 31, 5.4, 5), (17, 30.5, 5.2, 4.6), (19, 29.5, 4.2, 3.6)], lambda c, up, t, luck: blend(SNOW, WOOL, 0.35 if up < 0.4 else 0.0), None, power=4.5)
    # A long face with a grey nose, eyes set wide that look sceptical.
    m.box("Head", -3, 26, 17, 3, 32, 23, blend(SNOW, WOOL, 0.2))
    m.box("Head", -3, 25, 21, 3, 29, 24, blend(GREY, SHADE, 0.45))
    m.box("Head", -2, 27, 23, 2, 29, 25, "pink")
    for x in (-2, 1):
        m.box("Head", x, 27, 24, x + 1, 28, 25, "dark")
    m.box("Jaw", -2, 23, 16, 2, 26, 22, blend(SNOW, WOOL, 0.5))
    m.box("Mane", -2, 19, 17, 2, 23, 20, blend(SNOW, WOOL, 0.15))
    m.box("Mane", -1, 15, 17, 1, 19, 19, "white")
    for s in (1, -1):
        def part(bone, x0, y0, z0, x1, y1, z1, paint):
            m.box(bone, *((x0, y0, z0, x1, y1, z1) if s > 0 else (-x1, y0, z0, -x0, y1, z1)), paint)
        part("Head", 3, 29, 16, 6, 33, 19, "gold")
        part("Head", 4, 30, 17, 6, 32, 20, "dark")
        part("Head", 3, 32, 18, 4, 33, 20, "white")
        part("Head", 3, 33, 15, 6, 34, 20, blend(WOOL, SHADE, 0.4))
        # Horns sweep up, back and down again, ringed.
        for i, (x0, y0, z0, x1, y1, z1) in enumerate(((1, 35, 11, 4, 38, 15), (1, 38, 9, 4, 41, 14), (2, 40, 5, 5, 43, 10), (3, 38, 2, 6, 42, 6), (4, 35, 1, 6, 38, 4))):
            part("Head", x0, y0, z0, x1, y1, z1, "horn" if i % 2 else "ring")
    for name, s in SIDES:
        m.box(f"Ear_{name}", *((5, 31, 11, 11, 34, 13) if s > 0 else (-11, 31, 11, -5, 34, 13)), blend(WOOL, SHADE, 0.3))
        m.box(f"Ear_{name}", *((6, 31, 12, 10, 33, 14) if s > 0 else (-10, 31, 12, -6, 33, 14)), "pink")


def legs(m):
    for name, s in SIDES:
        c = s * SPREAD
        # Woolly breeches over thin dark legs.
        trunk(m, f"FrontLeg_{name}", [(8, FRONT, 2.4, 2.6), (12, FRONT, 3.6, 3.4), (18, FRONT, 3.6, 3.6)], lambda p, up, t, luck: wool(p, 0.25 + 0.4 * PAINTS.rough(p, 3), 0.5, 0.5), None, axis=1, middle=c, power=5)
        trunk(m, f"BackLeg_{name}", [(10, REAR, 2.4, 2.8), (14, REAR, 3.6, 4), (20, REAR, 3.6, 4.4)], lambda p, up, t, luck: wool(p, 0.25 + 0.4 * PAINTS.rough(p, 3), 0.5, 0.5), None, axis=1, middle=c, power=5)
        m.box(f"FrontShin_{name}", c - 2, 3, FRONT - 1, c + 1, 10, FRONT + 2, GREY)
        m.box(f"BackShin_{name}", c - 2, 5, REAR - 1, c + 1, 12, REAR + 2, GREY)
        for bone, z, top in ((f"FrontFoot_{name}", FRONT, 4), (f"BackFoot_{name}", REAR, 6)):
            m.box(bone, c - 2, 2, z - 1, c + 1, top, z + 2, blend(GREY, SHADE, 0.25))
            m.box(bone, c - 2, 0, z - 1, c + 2, 2, z + 3, "hoof")


def goat():
    m = Model("Goat", PAINTS, 128)
    body(m)
    head(m)
    legs(m)
    return m


READY = stands(SPREAD, FRONT, REAR, neck=(4, 0, 0), head=(2, 0, 0))
pose, solve = poses(READY), solver(BONES)
WALK, RUN = (22, 0.62, 15.0), (12, 0.32, 19.0)
DOWN = dict(body=(0, -2, 0), hips=(-2, 0, 0), chest=(12, 0, 0), neck=(66, 0, 0), head=(-30, 0, 0), mane=(-30,), fl=(1, 0, 4), fr=(-1, 0, -2))
CLIPS = dict(Idle=lambda: grazers.idle(READY), Feed=lambda: grazers.feed(READY, DOWN), Walk=lambda: grazers.walk(READY, WALK, SPREAD, FRONT, REAR, 3),
             Run=lambda: grazers.run(READY, RUN, SPREAD, FRONT, REAR, 6, 2.2, 9, neck=(12, 0, 0), head=(-6, 0, 0), ears=(30, 30), tail=(20, 0)), Hit=lambda: grazers.hit(READY), Die=lambda: grazers.die(READY, SPREAD, FRONT, REAR))

if __name__ == "__main__":
    beast = Beast("Goat", BONES, goat(), solve, CLIPS, {"Idle", "Walk", "Run", "Feed"}, rolls=("Die",), flies=("Run",))
    beast.build(128, 3500, (-0.5, -0.9, -0.02), (0.5, 0.65, 1.45))
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {beast.wide(['Spine']):.2f} m wide")
    beast.finish("goat", [("Idle", 0, "f"), ("Idle", 20, "b"), ("Feed", 12, "l"), ("Walk", 5, "l"), ("Run", 2, "l"), ("Run", 9, "q"), ("Hit", 3, "q"), ("Die", 26, "q")], (0, 0, 0.62), 1.25, 54)
