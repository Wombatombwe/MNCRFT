"""The little frog: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/frog.py [-- --draft --show=Idle:0:q,Run:5:l]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from many_legs import SIDES, legs, mix, pair, plus, ready, solver, struck, wave  # noqa: E402
from voxel_beast import DRAFT, Beast, Coat, blend, mirrored, trunk  # noqa: E402
from voxel_character import VOXEL, Model  # noqa: E402

DARK, GREEN, LIME, CREAM = (0.09, 0.25, 0.10), (0.24, 0.50, 0.16), (0.50, 0.72, 0.24), (0.90, 0.90, 0.66)
PAINTS = Coat({
    "dark": ((0.05, 0.05, 0.04), 0.08, 1),
    "gold": ((0.97, 0.72, 0.20), 0.05, 1),
    "white": ((1.0, 1.0, 0.94), 0.0, 1),
    "blush": ((0.88, 0.50, 0.36), 0.08, 1),
    "orange": ((0.94, 0.48, 0.14), 0.08, 1),
}, 263)
THIGH, SHIN, WAIST = 5, 6, 4
ROWS = ((3, 3, 6, 6), (4, -3, 8, -2))
BONES = [("Root", (0, 0, 0), None), ("Body", (0, 4, -2), "Root"), ("Head", (0, 6, 2), "Body"), ("Throat", (0, 4, 4), "Head")]
BONES += pair("Lid", (3, 12, 3), "Head") + legs(ROWS, WAIST, THIGH, SHIN) + [("Head_Socket", (0, 12, 4), "Head"), ("Mouth_Socket", (0, 6, 9), "Head")]


def skin(c, up, t=0.5, luck=0.5):
    if up < 0.3:
        return CREAM
    return blend(DARK, GREEN, 0.3) if up > 0.55 and PAINTS.rough((c[0], c[1] // 2, c[2]), 2.2) > 0.6 else blend(LIME, GREEN, 1.3 * up - 0.3)


def frog():
    m = Model("Frog", PAINTS, 128)
    trunk(m, "Body", [(-8, 4, 2.4, 2), (-5, 4.4, 4.4, 3.2), (0, 5, 5.4, 4), (2, 5.4, 5, 4)], skin, None, power=3)
    trunk(m, "Head", [(1, 6, 5, 3.6), (4, 6, 6.2, 3.8), (7, 5.8, 5.2, 3.2), (9, 5.4, 3.6, 2.4)], lambda c, up, t, luck: CREAM if up < 0.42 else skin(c, 0.3 + 0.6 * up), None, power=3)
    # The wide smile, the cheeks and the eyes on top.
    for x0, x1, y, z in ((-3, 3, 5, 9), (3, 5, 5, 7), (5, 6, 6, 6)):
        m.box("Head", x0, y, z - 1, x1, y + 1, z, "dark")
        m.box("Head", -x1, y, z - 1, -x0, y + 1, z, "dark")
    mirrored(m, "Head", 4, 6, 6, 6, 7, 8, "blush")
    mirrored(m, "Head", 2, 8, 2, 6, 12, 6, blend(LIME, GREEN, 0.5))
    mirrored(m, "Head", 3, 9, 3, 7, 12, 7, "gold")
    mirrored(m, "Head", 4, 9, 5, 6, 11, 8, "dark")
    mirrored(m, "Head", 4, 10, 7, 5, 11, 9, "white")
    mirrored(m, "Lid_L", 2, 12, 2, 7, 13, 7, blend(LIME, GREEN, 0.7), "Lid_R")
    m.box("Throat", -4, 2, 2, 4, 4, 7, CREAM)
    for name, s in SIDES:
        for i, (x, z, _, _) in enumerate(ROWS, 1):
            def part(bone, x0, y0, z0, x1, y1, z1, paint):
                m.box(f"{bone}_{name}{i}", *((x0, y0, z0, x1, y1, z1) if s > 0 else (-x1, y0, z0, -x0, y1, z1)), paint)
            fat = i == 2
            part("Leg", x - 1 - fat, -2, z - 1 - fat, x + 1 + fat, 5, z + 1 + fat, blend(GREEN, LIME, 0.35))
            part("Shin", x - 1, -6, z - 1, x + 1, 0, z + 1, blend(GREEN, DARK, 0.3))
            part("Shin", x - 2, -7, z - 2, x + 2, -6, z + 3 + fat, "orange")
    return m


P, solve = ready(BONES, Body=(-8, 0, 0), Head=(4, 0, 0)), solver(BONES, ROWS, THIGH, SHIN)
HOP = 16.0


def idle(f):
    t = f / 72
    blink = 70 if f in (20, 21, 22, 55, 56) else 0
    return plus(P, body=(0, 0.25 * wave(3 * t), 0), Head=(2 * wave(t), 10 * wave(t), 0), Throat=(6 * max(0, wave(9 * t)), 0, 0), Lid=(blink, 0, 0), **{"Throat@": (0, -0.8 * max(0, wave(9 * t)), 0)})


def hops(frames, high, far):
    """One leap in a round: it crouches, flies with the hind legs stretched out behind it, and lands on its hands."""
    low = plus(P, body=(0, -1.4, -1), Body=(-4, 0, 0))
    push = plus(P, body=(0, 0.45 * high, 2), Body=(-26, 0, 0), Head=(14, 0, 0), l1=(-1, 0.6 * high, 0), r1=(-1, 0.6 * high, 0), l2=(-2, 1, -5), r2=(-2, 1, -5))
    air = plus(P, body=(0, high, 2), Body=(-6, 0, 0), Head=(4, 0, 0), l1=(0, high + 1, 2), r1=(0, high + 1, 2), l2=(-3, high - 1, -7), r2=(-3, high - 1, -7))
    fall = plus(P, body=(0, 0.5 * high, 1), Body=(14, 0, 0), Head=(-12, 0, 0), l1=(0, 0.2 * high, 3), r1=(0, 0.2 * high, 3), l2=(0, 0.8 * high, 0), r2=(0, 0.8 * high, 0))
    a, b, c, d = (round(frames * k) for k in (0.22, 0.38, 0.6, 0.82))
    return frames, [(0, low, "soft"), (a, push, "line"), (b, air, "soft"), (c, air, "line"), (d, fall, "line"), (frames, low, "soft")]


def die():
    up = plus(P, body=(0, 3, 0), Body=(-20, 0, 0), Lid=(70, 0, 0), l1=(1, 5, 0), r1=(1, 5, 0), l2=(1, 2, 0), r2=(1, 2, 0))
    back = {**plus(P, Head=(-8, 8, 0), Lid=(70, 0, 0), l1=(1, -2, 0), r1=(1, -3, 0), l2=(0, -2, -2), r2=(0, -1, -1)), "fall": (-170, 0, 0)}
    return 24, [(0, P, "soft"), (4, up, "land"), (11, back, "fall"), (14, {**back, "fall": (-160, 0, 0)}, "land"), (17, back, "fall"), (24, back, "line")]


P.update({"Throat@": (0, 0, 0)})
CLIPS = dict(Idle=lambda: (72, idle), Walk=lambda: hops(14, 4, HOP), Run=lambda: hops(12, 8, HOP), Hit=lambda: struck(P, Lid=(50, 0, 0)), Die=die)

if __name__ == "__main__":
    beast = Beast("Frog", BONES, frog(), solve, CLIPS, {"Idle", "Walk", "Run"}, rolls=("Die",), flies=("Walk", "Run"))
    beast.build(128, 2000, (-0.3, -0.4, -0.3), (0.3, 0.35, 0.45))
    print(f"   is {beast.wide(['Head']):.2f} m wide, a hop of {HOP * VOXEL:.2f} m")
    beast.finish("frog", [("Idle", 0, "f"), ("Idle", 21, "b"), ("Walk", 5, "l"), ("Run", 3, "l"), ("Run", 6, "q"), ("Run", 9, "l"), ("Hit", 3, "q"), ("Die", 24, "q")], (0, 0, 0.16), 0.55, 54)
