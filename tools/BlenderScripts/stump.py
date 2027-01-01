"""The stump, an old tree stump that only waits to be sat upon: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/stump.py [-- --draft --show=Idle:0:q,Attack_1:19:q]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from two_legs import falling, frame, going, idling, plus, poses, ready, reeling, sided, solver, speed, struck, wave  # noqa: E402
from voxel_beast import DRAFT, SIDES, Beast, Coat, blend, drawn, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

DARK, BARK, LIGHT = (0.15, 0.095, 0.055), (0.30, 0.20, 0.115), (0.44, 0.31, 0.18)
MOSS, MOSS_LIGHT = (0.18, 0.30, 0.08), (0.34, 0.47, 0.13)
PAINTS = Coat({
    "dark": ((0.045, 0.03, 0.02), 0.10, 1),
    "wood": ((0.70, 0.52, 0.31), 0.07, 1),
    "ring": ((0.50, 0.34, 0.18), 0.07, 1),
    "cap": ((0.66, 0.13, 0.08), 0.08, 1),
    "stem": ((0.82, 0.76, 0.62), 0.05, 1),
    "leaf": ((0.36, 0.52, 0.12), 0.20, 1),
    "ember": ((0.42, 0.70, 0.08), 0.0, 0),
    "glow": ((0.72, 0.98, 0.20), 0.0, 0),
    "spark": ((0.96, 1.0, 0.72), 0.0, 0),
}, 91)
LETTERS = {"k": "dark", "g": "ember", "Y": "glow", "W": "spark"}

HIP = (7, 11, 7, 3, 0)
BONES = frame((0, 10, 0), (0, 16, 0), (0, 27, 0), HIP, (15, 33, 21, 1))
BONES += [("Lid_L", (5, 41, 12), "Head"), ("Lid_R", (-5, 41, 12), "Head"), ("Sprout", (7, 45, -7), "Head"), ("Head_Socket", (0, 46, 0), "Head"), ("Mouth_Socket", (0, 30, 13), "Head"), ("Hit_Socket", (-16, 6, 3), "Forearm_R")]


def bark(c, bright=0.0):
    """Long furrows run up and down."""
    x, y, z = c
    if PAINTS.rough((x * 3, y * 0.35, z * 3), 3.0) > 0.60:
        return DARK
    return blend(blend(BARK, LIGHT, max(0.0, 0.9 - 1.6 * PAINTS.rough((x, y * 0.5, z), 3.0))), LIGHT, bright)


def log(m, bone, stations, middle=0.0, power=2.6, moss=99, bright=0.0):
    def paint(c, up, t, luck):
        if c[1] + 5 * PAINTS.rough((c[0], 0, c[2]), 2.5) > moss + 2:
            return blend(MOSS, MOSS_LIGHT, PAINTS.rough(c, 1.6))
        return bark(c, bright)
    trunk(m, bone, stations, paint, None, axis=1, power=power, middle=middle)


def mushroom(m, bone, x, y, z, wide, tall=2):
    k = wide // 2
    m.box(bone, x - 1, y, z - 1, x + 1, y + tall, z + 1, "stem")
    m.box(bone, x - k, y + tall, z - k, x + k, y + tall + 2, z + k, "cap")
    m.box(bone, x - k + 1, y + tall + 2, z - k + 1, x + k - 1, y + tall + 3, z + k - 1, "cap")
    m.box(bone, x - k + 1, y + tall + 1, z + k - 1, x - k + 2, y + tall + 2, z + k, "stem")
    m.box(bone, x + 0, y + tall + 2, z - 1, x + 1, y + tall + 3, z, "stem")


def stump():
    m = Model("Stump", PAINTS, 256)
    m.deep, m.still = 3, ("Pelvis", "Spine")
    log(m, "Pelvis", [(8, 0, 11, 10), (12, 0, 12, 11), (17, 0, 11.5, 10.5)])
    log(m, "Spine", [(15, 0, 11.5, 10.5), (21, 0, 12, 11), (28, 0, 12, 11)], moss=99)
    log(m, "Head", [(27, 0, 12.4, 11.4), (36, 0, 12.6, 11.6), (45, 0, 13.4, 12.4)], moss=43)
    # The cut above, with the rings of its years.
    for x in range(-12, 12):
        for z in range(-11, 11):
            far = (((x + 0.5) / 1.05) ** 2 + (z + 0.5) ** 2) ** 0.5
            if far < 10.6:
                m.put("Head", (x, 44, z), "wood" if int(far) % 3 else "ring")
                m.put("Head", (x, 45, z), None)
    # The bark stands up round it like a broken crown.
    for x0, z0, x1, z1, top, what in ((-13, -5, -10, 3, 48, LIGHT), (-9, -12, -2, -9, 50, BARK), (1, -12, 8, -9, 47, LIGHT), (10, -2, 13, 6, 47, BARK), (-12, 5, -8, 9, 47, BARK)):
        m.box("Head", x0, 42, z0, x1, top, z1, what)
    # Two knotholes for eyes, a torn mouth with light inside.
    for s in (1, -1):
        m.box("Head", *sided(s, 1, 34, 10, 10, 42, 12), "dark")
    drawn(m, "Head", ["YYYYYY", "YWWYYY", "YWkkYY", "YYkkYY", "gYYYYg", ".gggg."], 2, 41, 11, LETTERS, 2)
    drawn(m, "Head", ["YYYYYY", "YWWYYY", "YYkkWY", "YYkkYY", "gYYYYg", ".gggg."], -8, 41, 11, LETTERS, 2)
    drawn(m, "Head", ["kk..................kk", ".kkk.kkkk.kkkk.kkk.kk.", "..kkkkggkkkggkkkggkkk.", "...kkgYYgkgYYgkgYYgk..", "....kkgggkkgggkkggk...", ".....k.kkk.kkk.kk.k..."], -11, 34, 11, LETTERS)
    m.box("Head", -2, 34, 11, 2, 38, 14, LIGHT)
    m.box("Head", -1, 33, 11, 1, 36, 15, BARK)
    for name, s in SIDES:
        # Heavy lids of bark.
        m.box(f"Lid_{name}", *sided(s, 1, 41, 10, 11, 46, 15), LIGHT)
        m.box(f"Lid_{name}", *sided(s, 2, 40, 11, 8, 41, 14), BARK)
        # Roots for feet, spread like toes.
        log(m, f"Leg_{name}", [(6, 0, 4, 4.5), (12, 0, 5, 5.5)], s * 7)
        log(m, f"Shin_{name}", [(2, 0, 5, 5), (8, 0, 4, 4)], s * 7)
        for x0, z0, x1, z1, high in ((3, -5, 11, 5, 3), (2, 4, 5, 10, 2), (7, 4, 10, 12, 2), (10, 1, 15, 4, 2), (5, -10, 8, -4, 2), (10, -6, 14, -3, 2)):
            m.box(f"Foot_{name}", *sided(s, x0, 0, z0, x1, high, z1), BARK if high == 3 else DARK if x0 % 2 else blend(BARK, LIGHT, 0.4))
        # Arms: branches with a knee, and a fist of roots.
        log(m, f"Arm_{name}", [(20, 1, 3, 3), (27, 1, 3.5, 3.5), (35, 1, 4, 4)], s * 15)
        log(m, f"Forearm_{name}", [(10, 1, 5.2, 5.2), (14, 1, 4.6, 4.6), (21, 1, 3.2, 3.2)], s * 15, bright=0.2)
        for x, z, low in ((10, -3, 6), (13, 3, 4), (17, 4, 5), (18, -2, 5), (14, -4, 7)):
            m.box(f"Forearm_{name}", *sided(s, x, low, z, x + 3, 12, z + 3), DARK if low == 5 else BARK)
    # It has been standing in the wood for long.
    m.box("Arm_L", 18, 30, 0, 23, 32, 2, BARK)
    m.box("Arm_L", 21, 30, -1, 25, 34, 3, "leaf")
    m.box("Arm_R", -19, 27, 0, -17, 28, 2, "stem")
    mushroom(m, "Head", -13, 35, 3, 6, 1)
    mushroom(m, "Head", -8, 44, -4, 8, 3)
    mushroom(m, "Spine", 12, 22, -4, 6, 1)
    m.box("Sprout", 6, 44, -8, 8, 51, -6, blend(MOSS_LIGHT, LIGHT, 0.4))
    m.box("Sprout", 7, 50, -9, 13, 51, -5, "leaf")
    m.box("Sprout", 1, 48, -8, 7, 49, -5, "leaf")
    for x, z, w, low in ((-12, 7, 4, 23), (5, -12, 6, 18), (-10, -12, 5, 12), (8, 8, 4, 12)):
        m.box("Spine" if low > 15 else "Pelvis", x, low, z, x + w, low + 5, z + 3, MOSS)
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = ready(BONES, body=(0, 0, -1), Spine=(4, 0, 0), Head=(-2, 0, 0), Arm=(-10, 0, 14), Forearm=(-26, 0, -6), l=(8, 0, 1), r=(-8, 0, -1), lt=(0, 16), rt=(0, 16), **{"Lid_L@": (0, 0, 0), "Lid_R@": (0, 0, 0)})
pose, solve = poses(READY), solver(BONES, knees=(0.5, 0, 1), ball=6)
WALK, RUN = (22, 0.6, 12.0), (14, 0.46, 16.0)
SLAM = (19, 22)


def lids(p, down):
    return {**p, "Lid_L@": (0, -down, 0), "Lid_R@": (0, -down, 0)}


def idle():
    """Blinks slowly, the sprout nods."""
    _, breath = idling(READY, 60, 0.9, Sprout=(2, 0.1, (5, 0, 7)))
    return 60, lambda f: lids(breath(f), 5 if f in (40, 41, 42, 43) else 3 if f in (39, 44) else 0)


def sleep():
    """Only a stump: everything drawn in, the eyes shut."""
    shut = lids(pose(body=(0, -3.6, 0), Spine=(0, 0, 0), Head=(0, 0, 0), Arm=(6, 0, 3), Forearm=(0, 0, -3), l=(8, 0, 0), r=(-8, 0, 0)), 5)
    return 72, lambda f: plus(shut, Spine=(0.6 * wave(f / 72), 0, 0), Sprout=(4 * wave(f / 72), 0, 4 * wave(f / 72, late=0.2)))


def slam():
    """Both arms up like a tree before the storm, then down upon the ground."""
    wind, rest = SLAM
    drawn_ = lids(pose(body=(0, 0.3, -4), Pelvis=(-6, 0, 0), Spine=(-14, 0, 0), Head=(2, 0, 0), Arm=(-166, 0, 18), Forearm=(-22, 0, -14), Sprout=(-20, 0, 0), l=(9, 0, 3), r=(-9, 0, -4)), -1)
    met = lids(pose(body=(0, -2.5, 10), Pelvis=(14, 0, 0), Spine=(24, 0, 0), Head=(-10, 0, 0), Arm=(-86, 0, 6), Forearm=(-6, 0, -8), Sprout=(30, 0, 0), l=(9, 0, 13), r=(-9, 0, -4), rt=(20, 16)), 2)
    stuck = plus(met, body=(0, -0.5, -1), Spine=(2, 0, 0), Sprout=(-40, 0, 0))
    return wind + rest, [(0, READY, "soft"), (wind - 7, drawn_, "soft"), (wind - 4, plus(drawn_, Spine=(-3, 0, 0)), "soft"), (wind, met, "fall"), (wind + 3, stuck, "land"), (wind + 9, plus(stuck, Spine=(-1, 2, 2), Sprout=(16, 0, 0)), "soft"), (wind + rest, READY, "soft")]


CLIPS = dict(Idle=idle, Walk=lambda: going(READY, WALK, 3, 8, 16, 0.6, 5, 9, 16, (6, 18), Sprout=(2, 0.3, (10, 0, 0))), Run=lambda: going(READY, RUN, 4.5, 8, 16, 1.0, 10, 11, 26, (6, 18), 1.4, Sprout=(2, 0.3, (14, 0, 0))), Attack_1=slam, Sleep=sleep,
             Hit=lambda: struck(READY, 0.7, Sprout=(20, 0, 10)), Stagger=lambda: reeling(READY, 0.7, 2.0, Sprout=(0, 0, 16)), Die=lambda: falling(READY, 8, True, 17, 30, **{"Lid_L@": (0, -5, 0), "Lid_R@": (0, -5, 0)}))

if __name__ == "__main__":
    beast = Beast("Stump", BONES, stump(), solve, CLIPS, {"Idle", "Walk", "Run", "Sleep"}, rolls=("Die",))
    beast.build(256, 4200, (-0.85, -0.6, -0.05), (0.85, 0.6, 1.7))
    wide, far = beast.wide(["Spine"]), beast.reach("Attack_1", SLAM[0])
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {wide:.2f} m wide, slams {far:.2f} m ahead")
    assert DRAFT or abs(far - 1.9) < 0.5
    beast.finish("stump", [("Idle", 0, "f"), ("Sleep", 0, "q"), ("Walk", 4, "q"), ("Run", 3, "l"), ("Attack_1", 14, "q"), ("Attack_1", 19, "l"), ("Stagger", 16, "q"), ("Die", 30, "q")], (0, 0, 0.75), 1.45, 52)
