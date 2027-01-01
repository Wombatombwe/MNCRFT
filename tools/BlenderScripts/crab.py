"""The crystal crab, which harms nobody: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/crab.py [-- --draft --show=Idle:0:q,Walk:4:q]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from many_legs import SIDES, falling, going, legs, moving, pair, plus, ready, solver, speed, struck, wave  # noqa: E402
from voxel_beast import DRAFT, Beast, Coat, blend, mirrored, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

DEEP, SHELL, LIGHT, PALE = (0.09, 0.12, 0.22), (0.20, 0.27, 0.43), (0.36, 0.46, 0.62), (0.68, 0.72, 0.80)
PAINTS = Coat({
    "dark": ((0.05, 0.045, 0.07), 0.08, 1),
    "gem_dark": ((0.27, 0.11, 0.47), 0.10, 0.6),
    "gem": ((0.52, 0.26, 0.78), 0.10, 0.6),
    "gem_light": ((0.80, 0.56, 0.96), 0.08, 0.6),
    "glow": ((0.86, 0.50, 1.0), 0.0, 0),
    "amber": ((1.0, 0.72, 0.22), 0.0, 0),
    "white": ((1.0, 0.98, 0.92), 0.0, 0),
}, 251)
THIGH, SHIN, WAIST = 7, 9, 7
ROWS = ((7, 4, 15, 9), (7, 0, 17, 0), (7, -4, 15, -9))
BONES = [("Root", (0, 0, 0), None), ("Body", (0, 7, 0), "Root"), ("Mouth", (0, 6, 7), "Body")]
BONES += pair("Eye", (3, 11, 6), "Body") + pair("Arm", (7, 7, 6), "Body") + pair("Claw", (10, 7, 11), "Arm_") + pair("Pincer", (10, 9, 15), "Claw_")
BONES += legs(ROWS, WAIST, THIGH, SHIN) + [("Head_Socket", (0, 13, 4), "Body"), ("Mouth_Socket", (0, 6, 9), "Body")]


def hard(c, up=0.5, t=0.5, luck=0.5):
    spot = PAINTS.rough(c, 2.6)
    return blend(PALE, LIGHT, 0.5) if up < 0.18 else blend(SHELL, LIGHT, 0.9 * up - 0.1) if spot < 0.58 else blend(SHELL, DEEP, 0.5)


def crab():
    m = Model("Crab", PAINTS, 128)
    trunk(m, "Body", [(-7, 8, 6, 2.8), (-4, 8, 8.4, 4), (3, 8, 9.4, 4.4), (6, 7.5, 8, 3.6), (7, 7.5, 7, 3)], hard, None, power=3.2)
    # A bunch of crystals that has grown on its back.
    for x, z, half, top, what in ((-2, -3, 3, 25, "gem"), (3, -1, 2, 20, "gem_light"), (-6, 0, 2, 18, "gem_dark"), (0, 3, 1, 16, "glow"), (5, -5, 2, 16, "gem"), (-5, -5, 1, 17, "glow")):
        m.box("Body", x - half, 10, z - half, x + half, top - 2, z + half, what)
        m.box("Body", x - half + (half > 1), top - 2, z - half + (half > 1), x + half - (half > 1), top, z + half - (half > 1), "gem_light" if what != "glow" else "white")
        if half == 3:
            m.box("Body", x + 1, 12, z + 2, x + 3, 21, z + 4, "gem_light")
    m.box("Mouth", -3, 4, 6, 3, 7, 8, blend(LIGHT, PALE, 0.5))
    m.box("Mouth", -2, 5, 7, 2, 6, 9, "dark")
    for name, s in SIDES:
        def part(bone, x0, y0, z0, x1, y1, z1, paint):
            m.box(f"{bone}_{name}", *((x0, y0, z0, x1, y1, z1) if s > 0 else (-x1, y0, z0, -x0, y1, z1)), paint)
        part("Eye", 2, 10, 5, 4, 14, 7, LIGHT)
        part("Eye", 1, 13, 4, 5, 17, 8, "amber")
        part("Eye", 2, 14, 7, 4, 17, 9, "dark")
        part("Eye", 2, 16, 8, 3, 17, 10, "white")
        part("Eye", 1, 17, 4, 5, 18, 7, SHELL)
        part("Arm", 7, 5, 5, 11, 9, 12, blend(SHELL, LIGHT, 0.3))
        # Blunt claws of crystal.
        part("Claw", 7, 4, 10, 13, 10, 16, "gem")
        part("Claw", 8, 3, 11, 12, 11, 15, "gem")
        part("Claw", 8, 4, 16, 12, 7, 20, "gem_dark")
        part("Claw", 9, 4, 20, 11, 6, 22, "gem_light")
        part("Pincer", 8, 8, 15, 12, 11, 20, "gem_light")
        part("Pincer", 9, 7, 19, 11, 10, 22, "gem_light")
        for i, (x, z, _, _) in enumerate(ROWS, 1):
            m.box(f"Leg_{name}{i}", *((x - 1, WAIST - THIGH - 1, z - 1, x + 2, WAIST + 2, z + 2) if s > 0 else (-x - 2, WAIST - THIGH - 1, z - 1, 1 - x, WAIST + 2, z + 2)), blend(SHELL, LIGHT, 0.4))
            low = WAIST - THIGH - SHIN
            m.box(f"Shin_{name}{i}", *((x - 1, low + 3, z - 1, x + 1, WAIST - THIGH + 1, z + 1) if s > 0 else (-x - 1, low + 3, z - 1, 1 - x, WAIST - THIGH + 1, z + 1)), SHELL)
            m.box(f"Shin_{name}{i}", *((x - 1, low, z - 1, x + 1, low + 3, z + 1) if s > 0 else (-x - 1, low, z - 1, 1 - x, low + 3, z + 1)), "gem")
    return m


P, solve = ready(BONES, Arm=(0, -16, 0), Claw=(0, -14, 0)), solver(BONES, ROWS, THIGH, SHIN)
WALK, RUN = (16, 0.58, 10.0), (9, 0.5, 13.0)
SWAY = dict(Eye=(2, 0.2, (5, 0, 4)), Pincer=(1, 0.0, (5, 0, 0)))


def idle(f):
    t = f / 72
    return moving(plus(P, body=(0, 0.4 * wave(t), 0)), dict(Eye=(1, 0, (5, 8, 5)), Eye_R=(2, 0.3, (6, 8, 0)), Pincer=(2, 0.1, (6, 0, 0)), Arm=(1, 0.1, (5, 3, 0)), Arm_R=(1, 0.6, (5, 6, 0)), Mouth=(4, 0, (5, 0, 0))), t)


def feed(f):
    """Picks from the ground, now with one claw and now with the other."""
    t = f / 48
    a, b = max(0, wave(t)), max(0, -wave(t))
    return plus(P, body=(0, -0.6, 0), Body=(5, 0, 0), Arm=(-6 + 14 * a, -6 - 14 * a, 0), Arm_R=(14 * b - 14 * a, 14 * a - 14 * b, 0), Claw=(4 * a, -20 * a, 0), Claw_R=(4 * b - 4 * a, 20 * a - 20 * b, 0), Pincer=(-14 + 12 * a, 0, 0), Mouth=(8 * wave(6 * t), 0, 0), Eye=(8, 0, 0))


CLIPS = dict(Idle=lambda: (72, idle), Feed=lambda: (48, feed), Walk=lambda: going(P, WALK, 3, 0.2, 3, **SWAY), Run=lambda: going(plus(P, Arm=(-26, 0, 0)), RUN, 4, 1, 4, **SWAY),
             Hit=lambda: struck(P, Pincer=(-20, 0, 0)), Die=lambda: falling(P, 4))

if __name__ == "__main__":
    beast = Beast("Crab", BONES, crab(), solve, CLIPS, {"Idle", "Feed", "Walk", "Run"}, rolls=("Die",))
    beast.build(128, 3000, (-0.7, -0.8, -0.35), (0.7, 0.6, 0.9))
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {beast.wide(['Body']):.2f} m wide")
    beast.finish("crab", [("Idle", 0, "f"), ("Idle", 30, "b"), ("Feed", 12, "q"), ("Walk", 4, "q"), ("Run", 2, "l"), ("Run", 6, "u"), ("Hit", 3, "q"), ("Die", 28, "q")], (0, 0, 0.3), 1.05, 54)
