"""The golem, boulders held together by blue light: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/golem.py [-- --draft --show=Idle:0:q,Attack_1:24:q]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from two_legs import falling, frame, going, idling, poses, ready, reeling, sided, solver, speed, struck  # noqa: E402
from voxel_beast import SIDES, Beast, Coat, blend, drawn, hewn, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

DARK, ROCK, LIGHT = (0.33, 0.31, 0.29), (0.53, 0.50, 0.45), (0.70, 0.67, 0.60)
LICHEN, LICHEN_LIGHT = (0.38, 0.42, 0.17), (0.58, 0.58, 0.26)
PAINTS = Coat({
    "dark": ((0.10, 0.11, 0.13), 0.10, 1),
    "deep": ((0.03, 0.16, 0.34), 0.0, 0),
    "rune": ((0.06, 0.50, 0.95), 0.0, 0),
    "glow": ((0.25, 0.80, 1.0), 0.0, 0),
    "spark": ((0.86, 0.98, 1.0), 0.0, 0),
}, 83)
LETTERS = {"k": "dark", "B": "rune", "C": "glow", "W": "spark"}

HIP = (8, 17, 10, 4, 0)
BONES = frame((0, 16, 0), (0, 23, 0), (0, 44, 6), HIP, (20, 44, 30, 0))
BONES += [("Head_Socket", (0, 58, 8), "Head"), ("Mouth_Socket", (-19, 10, 8), "Forearm_R"), ("Hit_Socket", (-19, 10, 8), "Forearm_R")]


def rock(c, bright=0.0):
    spot = PAINTS.rough(c, 5.0)
    base = blend(ROCK, DARK, (spot - 0.55) * 2.2) if spot > 0.55 else blend(ROCK, LIGHT, (0.5 - spot) * 2)
    # Layers, as in a cliff.
    return blend(blend(base, DARK, 0.35 if (c[1] + int(3 * PAINTS.rough(c, 9.0))) % 7 == 0 else 0.0), LIGHT, bright)


def stone(m, bone, stations, bright=0.0, middle=0.0, power=7.0, lichen=99):
    def paint(c, up, t, luck):
        if c[1] + 4 * PAINTS.rough((c[0], 0, c[2]), 2.5) > lichen + 2:
            return blend(LICHEN, LICHEN_LIGHT, PAINTS.rough(c, 1.6))
        return rock(c, bright)
    trunk(m, bone, stations, paint, None, axis=1, power=power, middle=middle)


def crystal(m, bone, x, y, z, tall, thick):
    m.box(bone, x, y, z, x + thick, y + tall - 2, z + thick, "rune")
    m.box(bone, x + 1, y + tall - 2, z + 1, x + thick, y + tall, z + thick, "glow")
    m.box(bone, x, y + 1, z + thick - 1, x + 1, y + tall - 3, z + thick, "spark")


def golem():
    m = Model("Golem", PAINTS, 256)
    stone(m, "Pelvis", [(13, 0, 9, 7), (16, 0, 11, 8), (21, 0, 9, 7)], -0.2)
    # Light shows between the boulders.
    m.box("Pelvis", -5, 20, -4, 5, 25, 4, "rune")
    stone(m, "Spine", [(24, 0, 11, 8), (28, 0, 15, 11), (38, 0, 18, 13), (45, 0, 17, 12), (49, 0, 13, 10)], lichen=46, power=14.0)
    # A rune is cut into the chest.
    m.box("Spine", -8, 26, 9, 8, 42, 14, None)
    m.box("Spine", -8, 26, 8, 8, 42, 12, blend(ROCK, LIGHT, 0.5))
    drawn(m, "Spine", ["..kkkkkkkk..", ".kkCCCCCCkk.", "kkCCkkkkCCkk", "kCCkkBBkkCCk", "kCCkBWWBkCCk", "kCCkBWWBkCCk", "kkCCkBBkCCkk", ".kkCCkkCCkk.", "..kkCCCCkk..", "...kkCCkk...", "....kCCk....", "....kkkk...."], -6, 40, 12, LETTERS)
    m.box("Spine", -10, 30, -16, 8, 42, -10, blend(ROCK, DARK, 0.5))
    for x, y, tall, thick in ((-6, 40, 12, 4), (-1, 43, 8, 3), (3, 39, 9, 4)):
        crystal(m, "Spine", x, y, -14, tall, thick)
    # A small square head, sunk between the shoulders.
    stone(m, "Head", [(41, 8, 7, 7), (44, 8, 8, 8), (54, 7, 8, 8), (56, 7, 6.5, 6.5)], 0.2, power=8.0, lichen=53)
    m.box("Head", -8, 51, 12, 8, 54, 18, blend(ROCK, LIGHT, 0.7))
    drawn(m, "Head", ["kkkkkk..kkkkkk", "kWCCCk..kCCCWk", "kCCkCk..kCkCCk", "kkkkkk..kkkkkk", "......kk......", "..............", "..kkkkkkkkkk.."], -7, 51, 15, LETTERS, 2)
    m.box("Head", -6, 40, 9, 6, 44, 17, blend(ROCK, DARK, 0.3))
    for name, s in SIDES:
        x = 20
        stone(m, f"Arm_{name}", [(36, 0, 6, 7), (40, 0, 8, 8.5), (48, 0, 8.5, 9), (51, 0, 6, 7)], 0.15, s * 21, 14.0, lichen=48)
        m.box(f"Arm_{name}", *sided(s, x - 3, 30, -3, x + 3, 37, 3), blend(ROCK, DARK, 0.6))
        m.box(f"Arm_{name}", *sided(s, x - 2, 27, -2, x + 2, 31, 2), "rune")
        # Forearms like pillars, with a ring of blue crystal, and blunt hands.
        stone(m, f"Forearm_{name}", [(11, 0, 8, 8), (18, 0, 8.6, 8.6), (28, 0, 7, 7)], 0.1, s * x, 9.0)
        for z0, z1, x0, x1 in ((-9, 9, 11, 29),):
            m.box(f"Forearm_{name}", *sided(s, x0, 20, z0, x1, 22, z1), "dark")
            for k in range(-7, 7, 4):
                m.box(f"Forearm_{name}", *sided(s, x + k, 19, z1 - 1, x + k + 2, 23, z1 + 1), "glow")
                m.box(f"Forearm_{name}", *sided(s, x1 - 1, 19, k, x1 + 1, 23, k + 2), "glow")
        m.box(f"Forearm_{name}", *sided(s, x - 7, 7, -6, x + 7, 12, 7), blend(ROCK, DARK, 0.45))
        for k in (-7, -2, 3):
            m.box(f"Forearm_{name}", *sided(s, x + k, 4, 2, x + k + 4, 11, 9), blend(ROCK, LIGHT, 0.45))
        stone(m, f"Leg_{name}", [(9, 0, 5.4, 6), (18, 0, 6, 6.5)], 0, s * 8, 12.0)
        stone(m, f"Shin_{name}", [(4, 0, 6, 6.2), (11, 0, 5.4, 5.4)], 0.2, s * 8, 12.0)
        m.box(f"Foot_{name}", *sided(s, 1, 0, -7, 16, 4, 9), blend(ROCK, DARK, 0.3))
        m.box(f"Foot_{name}", *sided(s, 3, 0, 9, 14, 3, 11), blend(ROCK, LIGHT, 0.4))
    hewn(m, [b for b in m.cells if b not in ("Head", "Spine")], 8, 7, wild=True)
    hewn(m, ["Spine"], 8, 7, keep=lambda x, y, z: z > 6 and x < 9, wild=True)
    hewn(m, ["Head"], 8, 7, 0, 0, keep=lambda x, y, z: z > 11, wild=True)
    crystal(m, "Arm_L", 20, 50, -3, 13, 5)
    crystal(m, "Arm_L", 26, 49, 0, 8, 3)
    crystal(m, "Arm_L", 17, 50, 2, 6, 3)
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = ready(BONES, body=(0, -0.5, -1), Spine=(7, 0, 0), Head=(-5, 0, 0), Arm=(-5, 0, 9), Forearm=(-14, 0, -7), l=(9, 0, 1), r=(-9, 0, -1), lt=(0, 12), rt=(0, 12))
pose, solve = poses(READY), solver(BONES, knees=(0.4, 0, 1), ball=8)
WALK, RUN = (30, 0.64, 17.0), (20, 0.52, 20.0)
THROW = (24, 20)


def throw():
    """Tears a boulder out of the ground with both hands, heaves it over its head and throws."""
    wind, rest = THROW
    grip = pose(body=(0, -2, 3), Pelvis=(12, 0, 0), Spine=(36, 0, 0), Head=(-28, 0, 0), Arm=(-72, 0, 2), Forearm=(-8, 0, -14), l=(11, 0, 3), r=(-11, 0, -3))
    high = pose(body=(0, 0, -4), Pelvis=(-6, 0, 0), Spine=(-20, 0, 0), Head=(8, 0, 0), Arm=(-160, 0, 2), Forearm=(-26, 0, -16), l=(10, 0, 4), r=(-10, 0, -5))
    thrown = pose(body=(0, -2, 7), Pelvis=(8, 0, 0), Spine=(20, 0, 0), Head=(-18, 0, 0), Arm=(-118, 0, 4), Forearm=(0, 0, -8), l=(10, 0, 10), r=(-10, 0, -7), rt=(24, 12))
    low = pose(thrown, Arm=(-70, 0, 8), Spine=(28, 0, 0))
    return wind + rest, [(0, READY, "soft"), (8, grip, "soft"), (10, pose(grip, body=(0, -2.4, 3)), "soft"), (18, high, "soft"), (21, pose(high, Spine=(-23, 0, 0)), "soft"), (wind, thrown, "fall"), (wind + 4, low, "land"), (wind + rest, READY, "soft")]


CLIPS = dict(Idle=lambda: idling(READY, 72, 0.8), Walk=lambda: going(READY, WALK, 4, 9, 11, 0.7, 6, 7, 13, (6, 16)), Run=lambda: going(READY, RUN, 5, 9, 11, 0.8, 12, 8, 22, (6, 12), 1.2), Attack_1=throw,
             Hit=lambda: struck(READY, 0.6), Stagger=lambda: reeling(READY, 0.7, 3.0), Die=lambda: falling(READY, 9, True, 20, 34))

if __name__ == "__main__":
    beast = Beast("Golem", BONES, golem(), solve, CLIPS, {"Idle", "Walk", "Run"}, rolls=("Die",), heavy=True)
    beast.build(256, (-1.05, -0.6, -0.05), (1.05, 0.75, 2.1))
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {beast.wide(['Spine']):.2f} m wide")
    beast.finish("golem", [("Idle", 0, "f"), ("Walk", 5, "q"), ("Run", 4, "l"), ("Attack_1", 9, "l"), ("Attack_1", 18, "q"), ("Attack_1", 24, "l"), ("Stagger", 16, "q"), ("Die", 34, "q")], (0, 0, 0.92), 1.75, 52)
