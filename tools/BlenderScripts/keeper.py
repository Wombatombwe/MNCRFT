"""The Keeper of the Heart, a king of stone bound in brass: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/keeper.py [-- --draft --show=Idle:0:q,Attack_1:23:l]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from two_legs import falling, frame, going, idling, mix, plus, poses, ready, reeling, sided, solver, speed, struck, wave  # noqa: E402, F401
from voxel_beast import DRAFT, SIDES, Beast, Coat, blend, hewn, hull, mirrored  # noqa: E402
from voxel_character import Model  # noqa: E402

DARK, ROCK, LIGHT = (0.15, 0.13, 0.19), (0.29, 0.265, 0.35), (0.46, 0.43, 0.52)
PAINTS = Coat({
    "dark": ((0.05, 0.04, 0.055), 0.10, 1),
    "mouth": ((0.40, 0.10, 0.03), 0.10, 1),
    "brass": ((0.66, 0.43, 0.13), 0.14, 1),
    "brass_dark": ((0.36, 0.21, 0.07), 0.14, 1),
    "brass_light": ((0.87, 0.66, 0.28), 0.08, 1),
    "iron": ((0.14, 0.14, 0.165), 0.14, 1),
    "bone": ((0.80, 0.73, 0.57), 0.07, 1),
    "bone_dark": ((0.51, 0.43, 0.32), 0.08, 1),
    "ruby": ((0.95, 0.10, 0.06), 0.0, 0),
    "ember": ((0.95, 0.25, 0.03), 0.0, 0),
    "amber": ((1.0, 0.54, 0.06), 0.0, 0),
    "spark": ((1.0, 0.90, 0.52), 0.0, 0),
}, 149)

HIP = (13, 34, 19, 7, 0)
BONES = frame((0, 32, 0), (0, 42, 0), (0, 76, 12), HIP, (34, 75, 51, 0))
BONES += [("Jaw", (0, 76, 14), "Head"), ("Beard", (0, 71, 24), "Jaw"), ("Head_Socket", (0, 102, 14), "Head"), ("Mouth_Socket", (0, 76, 32), "Head"), ("Hit_Socket", (-35, 20, 10), "Forearm_R")]


def rock(c, bright=0.0):
    spot = PAINTS.rough(c, 6.0)
    base = blend(ROCK, DARK, (spot - 0.55) * 2.4) if spot > 0.55 else blend(ROCK, LIGHT, (0.5 - spot) * 2)
    return blend(base, LIGHT, bright)


def metal(c):
    return "brass_light" if PAINTS.rough(c, 2.4) > 0.68 else "brass_dark" if PAINTS.rough(c, 3.5) < 0.34 else "brass"


def stone(m, bone, stations, bright=0.0, middle=0, crack=None, paint=None, slab=8):
    """Hewn rock: slabs of a few voxels, each a box with its corners knocked off."""
    low, high = stations[0][0], stations[-1][0]
    for at in range(low, high, slab):
        top = min(high, at + slab)
        oz, w, h = (round(v) for v in hull(stations, (at + top) / 2))
        for x in range(-w, w):
            for z in range(-h, h):
                if max(x, -x - 1) >= w - 2 and max(z, -z - 1) >= h - 2:
                    continue
                for y in range(at, top):
                    c = (x + middle, y, z + oz)
                    m.put(bone, c, paint(c) if paint else ("amber" if PAINTS.rough(c, 2.4) > 0.5 else "ember") if crack and crack(c) else rock(c, bright))


def crack_at(x0, z_side):
    """A jagged seam of fire that runs down a limb."""
    return lambda c: abs((abs(c[0] + 0.5) - x0) - 4 * (((c[1] // 3) * 7) % 5 / 4 - 0.5)) < 1.1 and c[2] * z_side > 7


def body(m):
    stone(m, "Pelvis", [(26, 0, 15, 11), (30, 0, 19, 13), (40, 0, 17, 12)])
    stone(m, "Pelvis", [(38, 0, 20, 15), (43, 0, 20, 15)], paint=metal)
    m.box("Pelvis", -6, 35, 14, 6, 45, 18, "brass_light")
    m.box("Pelvis", -3, 38, 17, 3, 42, 19, "ruby")
    for x, low in ((-15, 24), (-8, 20), (1, 22), (8, 25)):
        m.box("Pelvis", x, low, 12, x + 7, 38, 15, blend(ROCK, LIGHT, 0.3))
        m.box("Pelvis", x, low, 12, x + 7, low + 2, 16, "brass_dark")
    stone(m, "Spine", [(42, 0, 18, 13), (50, 0, 25, 18), (64, -1, 29, 21), (76, -3, 28, 19), (82, -4, 20, 14)])
    # The heart behind a round grate of brass with rivets.
    for i in range(-5, 5):
        for j in range(-5, 5):
            far = ((i + 0.5) ** 2 + (j + 0.5) ** 2) ** 0.5
            if far < 5:
                x, y = i * 3, 60 + j * 3
                m.box("Spine", x, y, 14, x + 3, y + 3, 23, None)
                if far > 3.8:
                    m.box("Spine", x, y, 14, x + 3, y + 3, 23, "brass" if (i + j) % 3 else "brass_light")
                else:
                    m.box("Spine", x, y, 14, x + 3, y + 3, 16, "ember" if far > 2.6 else "amber" if far > 1.5 else "spark")
    for a, b in ((-6, 1), (4, 1)):
        m.box("Spine", a, 50, 20, a + 2, 70, 22, "iron")
    m.box("Spine", -11, 59, 19, 11, 61, 21, "iron")
    for x, y in ((-14, 59), (12, 59), (-1, 46), (-1, 72)):
        m.box("Spine", x, y, 22, x + 2, y + 2, 24, "brass_light")
    # A collar of plates, and chains that hang from the grate to the belt.
    for x in range(-24, 24, 8):
        m.box("Spine", x, 78, 12 if abs(x + 4) < 16 else 8, x + 7, 83, 20 if abs(x + 4) < 16 else 15, "brass_dark" if (x // 8) % 2 else "brass")
    for s in (1, -1):
        for i in range(5):
            m.box("Spine", *sided(s, 15 + i, 56 - 3 * i, 20 - i // 2, 17 + i + i % 2, 59 - 3 * i, 22 - i // 2), "iron" if i % 2 else "brass_dark")
    # Plates, and two chimneys for the heat of the heart.
    m.box("Spine", -18, 46, -23, 18, 74, -17, blend(ROCK, LIGHT, 0.35))
    for x in (-15, 8):
        m.box("Spine", x, 62, -30, x + 7, 90, -23, "iron")
        m.box("Spine", x - 1, 87, -31, x + 8, 92, -22, metal((x, 90, 0)))
        m.box("Spine", x + 1, 91, -29, x + 6, 93, -24, "ember")
        m.box("Spine", x - 1, 68, -31, x + 8, 71, -22, "brass_dark")
    m.box("Spine", -8, 50, -28, 8, 58, -22, "iron")
    for x in (-6, -2, 2):
        m.box("Spine", x, 51, -29, x + 3, 57, -27, "ember")


def head(m):
    stone(m, "Head", [(75, 18, 13, 12), (80, 18, 14, 13), (92, 17, 14, 13), (95, 16, 12, 11)], 0.1)
    # A weary king: heavy brow, deep eyes of fire, a broken nose.
    m.box("Head", -15, 88, 24, 15, 92, 33, blend(ROCK, LIGHT, 0.55))
    for s in (1, -1):
        m.box("Head", *sided(s, 3, 80, 30, 13, 88, 32), "dark")
        m.box("Head", *sided(s, 4, 82, 31, 11, 87, 33), "amber")
        m.box("Head", *sided(s, 5, 84, 32, 8, 87, 34), "spark")
        m.box("Head", *sided(s, 4, 82, 32, 11, 83, 34), "ember")
        m.box("Head", *sided(s, 9, 86, 30, 16, 90, 34), blend(ROCK, LIGHT, 0.4))
        # Horns bend out, up and forward.
        for x0, y0, z0, x1, y1, z1, what in ((13, 84, 10, 20, 92, 18, "bone_dark"), (18, 86, 11, 26, 93, 18, "bone_dark"), (22, 91, 12, 29, 100, 18, "bone"), (24, 99, 14, 29, 106, 20, "bone"), (24, 104, 18, 28, 109, 24, "bone"), (17, 85, 10, 19, 94, 19, "brass")):
            m.box("Head", *sided(s, x0, y0, z0, x1, y1, z1), what)
    m.box("Head", -3, 78, 30, 3, 88, 35, blend(ROCK, LIGHT, 0.4))
    m.box("Head", -12, 74, 10, 12, 76, 28, "mouth")
    # The crown: a band with two rims, a tooth in every corner and between.
    for x in range(-15, 15):
        for z in range(3, 33):
            ax = max(x, -1 - x)
            if ax > 12 or z < 5 or z > 30:
                m.box("Head", x, 93, z, x + 1, 99, z + 1, "brass_dark")
            if ax > 12 or z < 5 or z > 30:
                rim = ax == 14 or z in (3, 32)
                m.box("Head", x, 94, z, x + 1, 95, z + 1, "brass_light" if rim else "brass")
                m.box("Head", x, 95, z, x + 1, 99, z + 1, "brass")
                m.box("Head", x, 99, z, x + 1, 100, z + 1, "brass_light" if rim else "brass")
    for s in (1, -1):
        for x0, z0, x1, z1, high in ((11, 29, 15, 33, 105), (11, 3, 15, 7, 105), (12, 15, 15, 20, 107), (5, 30, 9, 33, 103), (4, 3, 8, 6, 103)):
            m.box("Head", *sided(s, x0, 99, z0, x1, high - 2, z1), "brass")
            m.box("Head", *sided(s, x0 + 1, high - 2, z0 + 1, x1 - 1, high, z1 - 1), "brass_light")
        m.box("Head", *sided(s, 14, 96, 16, 16, 98, 19), "amber")
    m.box("Head", -4, 99, 30, 4, 103, 33, "brass")
    m.box("Head", -2, 103, 30, 2, 108, 33, "brass_light")
    m.box("Head", -2, 95, 32, 2, 101, 34, "ruby")
    for s in (1, -1):
        m.box("Head", *sided(s, 8, 95, 32, 11, 98, 34), "amber")
        # Folds of a long life, and a ring of brass on every horn.
        m.box("Head", *sided(s, 3, 90, 33, 12, 91, 34), blend(ROCK, LIGHT, 0.9))
        m.box("Head", *sided(s, 21, 95, 11, 30, 98, 19), "brass")
        m.box("Head", *sided(s, 13, 78, 14, 15, 86, 24), blend(ROCK, DARK, 0.2))
    stone(m, "Jaw", [(66, 20, 11, 10), (70, 20, 14, 13), (76, 20, 15, 13.5)], 0.35)
    m.box("Jaw", -12, 75, 10, 12, 76, 30, "mouth")
    mirrored(m, "Jaw", 8, 75, 31, 12, 84, 35, "bone")
    mirrored(m, "Jaw", 9, 84, 31, 12, 88, 34, "bone")
    mirrored(m, "Jaw", 2, 75, 31, 5, 79, 34, "bone")
    for x, low, what in ((-12, 56, "brass"), (-7, 62, "brass_dark"), (-2, 65, "brass_light"), (3, 62, "brass_dark"), (8, 56, "brass")):
        m.box("Beard", x, low, 26, x + 4, 71, 31, blend(DARK, ROCK, 0.5))
        m.box("Beard", x, low, 25, x + 4, low + 3, 32, what)


def limbs(m):
    for name, s in SIDES:
        # Shoulders like towers, bound in brass.
        stone(m, f"Arm_{name}", [(64, 0, 10, 11), (70, 0, 14, 15), (82, 0, 14, 15), (87, 0, 10, 11)], 0.25, s * 35)
        m.box(f"Arm_{name}", *sided(s, 20, 76, -16, 50, 80, 16), "brass")
        for z in (-2,):
            m.box(f"Arm_{name}", *sided(s, 49, 77, z, 51, 79, z + 3), "brass_light")
        for x0, y0, z0, x1, y1, z1, what in ((31, 86, -5, 41, 92, 5, "bone_dark"), (33, 92, -3, 40, 98, 4, "bone"), (35, 98, -1, 39, 103, 3, "bone")):
            m.box(f"Arm_{name}", *sided(s, x0, y0, z0, x1, y1, z1), what)
        stone(m, f"Arm_{name}", [(48, 0, 8, 8.5), (58, 0, 9, 9), (66, 0, 9, 9)], 0, s * 34)
        stone(m, f"Forearm_{name}", [(28, 0, 12, 12), (42, 0, 13, 13), (52, 0, 10, 10)], 0.05, s * 34, crack=crack_at(34, 1))
        m.box(f"Forearm_{name}", *sided(s, 20, 40, -14, 48, 45, 14), "brass")
        for x in (32,):
            m.box(f"Forearm_{name}", *sided(s, x, 41, 13, x + 3, 44, 15), "brass_light")
        stone(m, f"Forearm_{name}", [(12, 1, 12, 12), (17, 1, 15, 15), (28, 1, 14.5, 14.5)], 0.3, s * 35)
        for i, z in enumerate((-11, -2, 7)):
            m.box(f"Forearm_{name}", *sided(s, 23, 7, z, 48, 16, z + 8), blend(ROCK, LIGHT, 0.6 if i % 2 else 0.35))
        m.box(f"Forearm_{name}", *sided(s, 18, 14, 8, 25, 24, 20), blend(ROCK, LIGHT, 0.5))
        stone(m, f"Leg_{name}", [(18, 0, 8, 9), (25, 0, 10.5, 11), (35, 0, 10.5, 11)], 0, s * 13)
        stone(m, f"Shin_{name}", [(6, 0, 10, 10), (15, 0, 10.5, 10.5), (21, 0, 8, 8)], 0.15, s * 13, crack=lambda c: 8 < c[1] < 15 and c[2] > 7 and abs(abs(c[0] + 0.5) - 13 - 3 * ((c[1] // 2) % 2)) < 1)
        m.box(f"Shin_{name}", *sided(s, 2, 15, -12, 24, 19, 12), "brass")
        m.box(f"Shin_{name}", *sided(s, 9, 14, 11, 17, 21, 14), "brass_light")
        # Rivets on every band, claws of brass on the knuckles, a boss on the knee, signs of fire on the shoulder.
        for k in (24, 33, 42):
            m.box(f"Arm_{name}", *sided(s, k, 77, 15, k + 3, 79, 17), "brass_light")
            m.box(f"Arm_{name}", *sided(s, k, 77, -17, k + 3, 79, -15), "brass_light")
        for z in (-11, 8):
            m.box(f"Arm_{name}", *sided(s, 49, 77, z, 51, 79, z + 3), "brass_light")
            m.box(f"Forearm_{name}", *sided(s, 47, 41, z, 49, 44, z + 3), "brass_light")
        for k in (23, 42):
            m.box(f"Forearm_{name}", *sided(s, k, 41, 13, k + 3, 44, 15), "brass_light")
        m.box(f"Forearm_{name}", *sided(s, 19, 26, -16, 51, 29, 16), "brass_dark")
        for i, z in enumerate((-10, -1, 8)):
            m.box(f"Forearm_{name}", *sided(s, 47, 9, z, 50, 15, z + 6), "brass")
            m.box(f"Forearm_{name}", *sided(s, 49, 10, z + 1, 52, 14, z + 5), "brass_light")
        for dy, row in enumerate(("..x..", ".x.x.", "x.x.x", ".x.x.", "..x..", "..x..")):
            for dx, mark in enumerate(row):
                if mark == "x":
                    m.box(f"Arm_{name}", *sided(s, 31 + 2 * dx, 74 - 2 * dy, 12, 33 + 2 * dx, 76 - 2 * dy, 16), "amber" if dy in (2, 3) else "ember")
        m.box(f"Leg_{name}", *sided(s, 6, 24, 10, 20, 34, 13), "brass_dark")
        m.box(f"Leg_{name}", *sided(s, 8, 26, 12, 18, 32, 14), "brass")
        m.box(f"Foot_{name}", *sided(s, 1, 0, -12, 26, 8, 14), blend(ROCK, LIGHT, 0.2))
        for x in (1, 10, 18):
            m.box(f"Foot_{name}", *sided(s, x, 0, 14, x + 7, 6, 19), blend(ROCK, LIGHT, 0.55))


def keeper():
    m = Model("Keeper", PAINTS, 512)
    m.deep, m.still = 3, ("Pelvis", "Spine")
    body(m)
    head(m)
    limbs(m)
    hewn(m, [b for b in m.cells if b not in ("Head", "Jaw", "Beard", "Spine")], 11, 9, 0.16, 0.14, 0.2)
    hewn(m, ["Spine"], 11, 9, 0.16, 0.14, 0.2, keep=lambda x, y, z: z > 10 and x < 15)
    hewn(m, ["Head", "Jaw"], 11, 9, 0, 0, keep=lambda x, y, z: z > 26)
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = ready(BONES, body=(0, -1, -1), Spine=(8, 0, 0), Head=(-4, 0, 0), Arm=(-8, 0, 10), Forearm=(-20, 0, -7), l=(14, 0, 2), r=(-14, 0, -2), lt=(0, 12), rt=(0, 12))
pose, solve = poses(READY), solver(BONES, knees=(0.4, 0, 1), ball=14)
WALK, RUN = (30, 0.62, 36.0), (14, 0.42, 44.0)
SLAM, THROW = (23, 22), (19, 20)


def slam():
    """Both fists over the crown, then down with the weight of a tower; they stay stuck for a moment."""
    wind, rest = SLAM
    high = plus(READY, body=(0, 1, -7), Pelvis=(-6, 0, 0), Spine=(-24, 0, 0), Head=(12, 0, 0), Jaw=(24, 0, 0), Beard=(-10, 0, 0), Arm=(-152, 0, 2), Forearm=(-14, 0, -12), l=(1, 0, 6), r=(-1, 0, -7))
    met = plus(READY, body=(0, -6, 18), Pelvis=(16, 0, 0), Spine=(31, 0, 0), Head=(-30, 0, 0), Jaw=(6, 0, 0), Beard=(20, 0, 0), Arm=(-97, 0, -4), Forearm=(14, 0, -4), l=(2, 0, 20), r=(-2, 0, -4), rt=(8, 0))
    stuck = plus(met, body=(0, -1, 0), Spine=(2, 0, 0), Arm=(-2, 0, 0), Head=(6, 0, 0), Beard=(-10, 0, 0))
    return wind + rest, [(0, READY, "soft"), (wind - 9, high, "soft"), (wind - 4, plus(high, Spine=(-3, 0, 0)), "soft"), (wind, met, "fall"), (wind + 3, stuck, "land"), (wind + 9, plus(stuck, Spine=(-2, 2, 2)), "soft"), (wind + 15, plus(mix(stuck, READY, 0.6), body=(0, 2, 0)), "soft"), (wind + rest, READY, "soft")]


def throw():
    """Breaks a boulder from the ground with one hand and hurls it over the shoulder."""
    wind, rest = THROW
    grip = plus(READY, body=(0, -2, 1), Pelvis=(14, 8, 0), Spine=(32, 18, 0), Head=(-26, -10, 0), Arm_R=(-72, 0, -4), Forearm_R=(2, 0, 0), Arm=(-78, 0, 18), l=(1, 0, 4), r=(-1, 0, -4))
    back = plus(READY, body=(0, 0, -6), Pelvis=(-6, -12, 0), Spine=(-20, -24, 0), Head=(6, 32, 0), Jaw=(18, 0, 0), Arm_R=(-150, 0, -6), Forearm_R=(-20, 0, 0), Arm=(-60, 0, 10), l=(1, 0, 8), r=(-1, 0, -7))
    cast = plus(READY, body=(0, -4, 14), Pelvis=(10, 10, 0), Spine=(20, 24, 0), Head=(-20, -30, 0), Jaw=(28, 0, 0), Arm_R=(-112, 0, 0), Forearm_R=(18, 0, 0), Arm=(24, 0, 14), l=(1, 0, 22), r=(-1, 0, -7), rt=(22, 0))
    return wind + rest, [(0, READY, "soft"), (7, grip, "soft"), (wind - 5, back, "soft"), (wind - 3, plus(back, Spine=(-3, -2, 0)), "soft"), (wind, cast, "fall"), (wind + 5, plus(cast, Arm_R=(8, 0, -4), Spine=(2, 4, 0)), "land"), (wind + rest, READY, "soft")]


def crouch():
    """Lowers its horns; one foot scrapes the floor."""
    low = plus(READY, body=(0, -7, -8), Pelvis=(12, 0, 0), Spine=(30, 0, 0), Head=(-10, 0, 0), Arm=(38, 0, 10), Forearm=(-24, 0, 0), Beard=(-20, 0, 0), l=(2, 0, 8), r=(-2, 0, -10), rt=(20, 0))

    def at(f):
        k = min(1.0, f / 8)
        p = mix(READY, low, k * k * (3 - 2 * k))
        scrape = max(0.0, wave((f - 8) / 8)) if f > 8 else 0.0
        return plus(p, r=(0, 3 * scrape, 9 * scrape * (1 - scrape)), Head=(3 * wave(f / 6) * k, 0, 0), body=(0, 0, 1.2 * k * wave(f / 8)))
    return 24, at


def charge():
    low = plus(READY, body=(0, -2, 4), Pelvis=(10, 0, 0), Spine=(24, 0, 0), Head=(-14, 0, 0), Arm=(50, 0, 12), Forearm=(-20, 0, 0), Beard=(20, 0, 0), Jaw=(12, 0, 0))
    return going(low, RUN, 9, 14, 10, 2.2, 6, 5, 22, (8, 12), 1.0, Beard=(2, 0.3, (10, 0, 0)))


def roar():
    """Throws its arms wide, and the heart blazes."""
    cry = plus(READY, body=(0, 0, -5), Pelvis=(-6, 0, 0), Spine=(-26, 0, 0), Head=(-20, 0, 0), Jaw=(36, 0, 0), Beard=(-10, 0, 0), Arm=(-30, 0, 58), Forearm=(-20, 0, 10), l=(3, 0, 5), r=(-3, 0, -5))

    def at(f):
        k = min(1.0, f / 8) * min(1.0, (34 - f) / 8)
        k = k * k * (3 - 2 * k)
        return plus(mix(READY, cry, k), Head=(2.5 * k * wave(f / 3), 0, 3 * k * wave(f / 8)), Jaw=(3 * k * wave(f / 2.5), 0, 0), Arm=(0, 0, 3 * k * wave(f / 4)))
    return 34, at


def rise():
    """Climbs out of the floor: first one fist, then the other, then the crown."""
    deep = plus(READY, body=(0, -108, 0), Spine=(20, 0, 0), Head=(20, 0, 0), Arm=(-150, 0, 0), Forearm=(0, 0, 0), l=(0, -108, 0), r=(0, -108, 0))
    fists = plus(READY, body=(0, -76, 0), Spine=(10, 14, 0), Head=(14, 0, 0), Arm=(-140, 0, 10), Arm_R=(40, 0, 0), Forearm=(20, 0, 0), l=(0, -76, 0), r=(0, -76, 0))
    half = plus(READY, body=(0, -38, 0), Spine=(26, 0, 0), Head=(-10, 0, 0), Jaw=(20, 0, 0), Arm=(-40, 0, 20), Forearm=(-20, 0, 0), l=(0, -38, 0), r=(0, -38, 0))
    stood = plus(READY, body=(0, -6, 0), Pelvis=(10, 0, 0), Spine=(22, 0, 0), Head=(10, 0, 0), Arm=(-10, 0, 6))
    return 53, [(0, deep, "soft"), (12, fists, "land"), (28, half, "soft"), (40, stood, "soft"), (53, READY, "soft")]


def die():
    """Sinks to its knees; the heart goes out; it falls on its face like a tower."""
    reel = plus(READY, body=(0, -1, -7), Spine=(-22, 0, 6), Head=(-14, 0, 10), Jaw=(34, 0, 0), Arm=(-40, 0, 44), Forearm=(-20, 0, 0))
    knees = plus(READY, body=(0, -16, 0), Spine=(14, 0, 3), Head=(20, 0, 6), Jaw=(18, 0, 0), Arm=(0, 0, 8), l=(1, 0, -8), r=(-1, 0, -14), lt=(50, 0), rt=(50, 0))
    down = {**plus(READY, body=(0, 1, 1), Spine=(-8, 0, 0), Head=(-26, 22, 0), Arm=(-138, 0, 24), Forearm=(0, 0, 0), l=(1, 0, -4), r=(-1, 0, -2), lt=(36, 8), rt=(30, 12)), "fall": (86, 0, 0)}
    spring = {**plus(down, Head=(-5, -4, 0)), "fall": (83, 0, 0)}
    return 64, [(0, READY, "soft"), (8, reel, "land"), (22, knees, "fall"), (32, plus(knees, Spine=(6, 0, 2), Head=(6, 0, 0)), "soft"), (42, down, "line"), (45, spring, "land"), (48, down, "fall"), (64, down, "line")]


CLIPS = dict(Idle=lambda: idling(READY, 72, 0.9, Beard=(1, 0.2, (4, 0, 2)), Jaw=(3, 0.0, (2, 0, 0))), Walk=lambda: going(READY, WALK, 8, 14, 12, 1.6, 4, 7, 18, (6, 16), 1.6, Beard=(2, 0.3, (7, 0, 4))), Run=charge,
             Attack_1=slam, Attack_2=throw, Paw=crouch, Roar=roar, Rise=rise, Hit=lambda: struck(READY, 0.5), Stagger=lambda: reeling(plus(READY, Arm=(0, 0, 8), Forearm=(-10, 0, 0)), 0.6, 5.0, Beard=(0, 0, 12)), Die=die)

if __name__ == "__main__":
    beast = Beast("Keeper", BONES, keeper(), solve, CLIPS, {"Idle", "Walk", "Run"}, rolls=("Die",), digs=("Rise",))
    beast.build(512, (-1.7, -1.2, -0.05), (1.7, 1.2, 3.6))
    far = beast.reach("Attack_1", SLAM[0])
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {beast.wide(['Spine']):.2f} m wide, slams {far:.2f} m ahead")
    beast.finish("keeper", [("Idle", 0, "f"), ("Idle", 0, "b"), ("Walk", 5, "q"), ("Run", 3, "l"), ("Attack_1", 16, "q"), ("Attack_1", 23, "l"), ("Roar", 17, "q"), ("Die", 64, "q")], (0, 0, 1.65), 3.1, 52)
