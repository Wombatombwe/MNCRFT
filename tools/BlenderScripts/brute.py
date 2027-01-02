"""The brute, a lump of mossy rock with fire in its chest: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/brute.py [-- --draft --show=Idle:0:q,Attack_1:20:q]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from two_legs import frame, poses, ready, sided, solver, speed, strides, wave  # noqa: E402
from voxel_beast import DRAFT, SIDES, Beast, Coat, blend, hewn, mirrored, mix, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

DARK, ROCK, LIGHT = (0.20, 0.19, 0.185), (0.37, 0.355, 0.335), (0.53, 0.51, 0.47)
MOSS, MOSS_LIGHT = (0.17, 0.27, 0.09), (0.30, 0.42, 0.13)
PAINTS = Coat({
    "dark": ((0.06, 0.05, 0.05), 0.10, 1),
    "mouth": ((0.35, 0.10, 0.05), 0.10, 1),
    "bone": ((0.78, 0.71, 0.55), 0.07, 1),
    "bone_dark": ((0.50, 0.42, 0.30), 0.08, 1),
    "ember": ((0.95, 0.24, 0.03), 0.0, 0),
    "amber": ((1.0, 0.52, 0.06), 0.0, 0),
    "spark": ((1.0, 0.88, 0.50), 0.0, 0),
}, 71)

HIP = (8, 19, 11, 4, 0)
BONES = frame((0, 18, 0), (0, 24, 0), (0, 43, 7), HIP, (18, 43, 29, 0))
BONES += [("Jaw", (0, 42, 8), "Head"), ("Head_Socket", (0, 57, 10), "Head"), ("Mouth_Socket", (0, 42, 20), "Head"), ("Hit_Socket", (-19, 11, 5), "Forearm_R")]


def rock(c, bright=0.0):
    """Facets of the stone: whole patches lighter or darker."""
    spot = PAINTS.rough(c, 4.5)
    base = blend(ROCK, DARK, (spot - 0.55) * 2.4) if spot > 0.55 else blend(ROCK, LIGHT, (0.5 - spot) * 2)
    return blend(base, LIGHT, bright)


def stone(m, bone, stations, bright=0.0, middle=0.0, power=12.0, moss=99, crack=None):
    """A boulder. From the height moss on, moss grows over it in tongues; crack tells where fire shows."""
    def paint(c, up, t, luck):
        if crack and crack(c):
            return "amber" if PAINTS.rough(c, 2.0) > 0.45 else "ember"
        if c[1] + 4 * PAINTS.rough((c[0], 0, c[2]), 2.0) > moss + 2:
            return blend(MOSS, MOSS_LIGHT, PAINTS.rough(c, 1.6))
        return rock(c, bright)
    trunk(m, bone, stations, paint, None, axis=1, power=power, middle=middle)


def body(m):
    stone(m, "Pelvis", [(15, 0, 9, 7), (18, 0, 11, 8), (24, 0, 10, 8)])
    for s in (1, -1):
        m.box("Pelvis", *sided(s, 2, 14, 5, 9, 20, 9), blend(ROCK, DARK, 0.5))

    def crack(c):
        x, y, z = c[0] + 0.5, c[1], c[2]
        if z < 5:
            return False
        # Cracks run from the heart into the chest.
        return any(abs(a * (x - x0) + b * (y - y0)) < 0.8 and lo <= side * x <= hi for a, b, x0, y0, side, lo, hi in ((0.9, -0.5, 6, 39, 1, 6, 9), (0.5, 0.9, -6, 30, -1, 6, 10), (-0.3, 1, 6, 30, 1, 6, 11)))
    stone(m, "Spine", [(23, 0, 11, 8.5), (28, 0, 14, 10), (38, -1, 16, 11.5), (45, -2, 16, 11), (49, -3, 12, 9)], moss=46, crack=crack)
    # The fire in its chest lies in a round frame of stone.
    for x in range(-7, 7):
        for y in range(27, 41):
            far = ((x + 0.5) ** 2 + (y - 33.5) ** 2) ** 0.5
            if far < 7.2:
                m.put("Spine", (x, y, 11), rock((x, y, 11), 0.5) if far > 5 else "ember" if far > 4 else "amber" if far > 2.3 else "spark")
            if 5 < far < 7.2:
                m.put("Spine", (x, y, 12), rock((x, y, 12), 0.7))
    # Plates on the back.
    for x0, y0, x1, y1, deep in ((-9, 38, -1, 46, 16), (1, 34, 9, 43, 16), (-7, 28, 2, 35, 14)):
        m.box("Spine", x0, y0, -deep, x1, y1, -8, blend(ROCK, LIGHT, 0.45))
    for name, s in SIDES:
        # Boulders on the shoulders, with a cushion of moss.
        stone(m, f"Arm_{name}", [(37, 0, 5, 6), (40, 0, 7, 8), (47, 0, 7.5, 8), (50, 0, 5, 6)], 0.25, s * 19, 7.0, moss=46)


def head(m):
    stone(m, "Head", [(42, 10, 8.5, 8), (46, 10, 9, 8.5), (52, 9, 9, 8.5), (55, 8, 7, 7)], 0.1, moss=53)
    # One heavy ledge of stone for a brow, eyes of fire below it.
    m.box("Head", -10, 50, 14, 10, 53, 20, blend(ROCK, LIGHT, 0.6))
    for x in (-8, 2):
        m.box("Head", x, 45, 18, x + 6, 50, 19, "dark")
        m.box("Head", x + 1, 46, 18, x + 5, 50, 20, "amber")
        m.box("Head", x + 2 + (x < 0), 46, 19, x + 4 + (x < 0), 48, 20, "dark")
        m.box("Head", x + 1, 48, 19, x + 3, 50, 20, "spark")
    m.box("Head", -2, 44, 18, 2, 48, 21, blend(ROCK, LIGHT, 0.35))
    m.box("Head", -7, 41, 5, 7, 42, 17, "mouth")
    for s in (1, -1):
        # Short thick horns.
        for x0, y0, z0, x1, y1, z1, what in ((8, 50, 6, 12, 54, 11, "bone_dark"), (11, 51, 7, 15, 55, 10, "bone_dark"), (13, 54, 7, 16, 59, 10, "bone"), (13, 59, 8, 15, 62, 10, "bone")):
            m.box("Head", *sided(s, x0, y0, z0, x1, y1, z1), what)
    # The chin stands out before the face, with two tusks.
    stone(m, "Jaw", [(36, 12, 7, 7), (38, 12, 9, 8.5), (42, 12, 9.5, 8.8)], 0.5)
    m.box("Jaw", -7, 41, 6, 7, 42, 19, "mouth")
    mirrored(m, "Jaw", 5, 41, 18, 8, 45, 21, "bone")
    mirrored(m, "Jaw", 6, 45, 18, 8, 48, 20, "bone")
    mirrored(m, "Jaw", 1, 41, 19, 3, 43, 20, "bone")


def limbs(m):
    for name, s in SIDES:
        stone(m, f"Leg_{name}", [(10, 0, 4.5, 5), (14, 0, 6, 6.5), (20, 0, 6, 6.5)], 0, s * 8)
        stone(m, f"Shin_{name}", [(3, 0, 5, 5.2), (8, 0, 5.4, 5.6), (12, 0, 4.4, 4.6)], 0.2, s * 8)
        m.box(f"Foot_{name}", *sided(s, 2, 0, -6, 15, 4, 8), blend(ROCK, LIGHT, 0.25))
        for x in (2, 7, 11):
            m.box(f"Foot_{name}", *sided(s, x, 0, 8, x + 4 - (x == 2) * 0, 3, 11), blend(ROCK, LIGHT, 0.6))
        stone(m, f"Arm_{name}", [(28, 0, 4, 4.4), (33, 0, 5, 5), (38, 0, 5, 5)], 0, s * 18)

        def crack(c, s=s):
            x, y, z = s * (c[0] + 0.5) - 18, c[1], c[2]
            return 19 <= y <= 27 and (abs(x - 2.2 * ((y // 2) % 2) + (y - 23) * 0.5) < 0.9 if abs(z) > 5 else abs(z + 1.5 - 2.4 * ((y // 2) % 2)) < 0.9 and abs(x) > 5)
        # Forearms thicker than the arms, with fire in the cracks, and fists like boulders.
        stone(m, f"Forearm_{name}", [(17, 0, 7, 7), (24, 0, 7.4, 7.4), (30, 0, 5.4, 5.4)], 0.1, s * 18, crack=crack)
        stone(m, f"Forearm_{name}", [(7, 1, 7, 7), (10, 1, 8.4, 8.4), (17, 1, 8, 8)], 0.35, s * 19)
        for i, z in enumerate((-6, -1, 4)):
            m.box(f"Forearm_{name}", *sided(s, 11, 4, z, 24, 10, z + 4), blend(ROCK, LIGHT, 0.6 if i % 2 else 0.35))
        m.box(f"Forearm_{name}", *sided(s, 9, 8, 4, 13, 14, 12), blend(ROCK, LIGHT, 0.5))


def brute():
    m = Model("Brute", PAINTS, 256)
    m.deep, m.still = 3, ("Pelvis", "Spine")
    body(m)
    head(m)
    limbs(m)
    hewn(m, [b for b in m.cells if b not in ("Head", "Jaw", "Spine")], 8, 7, wild=True)
    hewn(m, ["Spine"], 8, 7, keep=lambda x, y, z: z > 6 and x < 9, wild=True)
    hewn(m, ["Head", "Jaw"], 8, 7, 0, 0, keep=lambda x, y, z: z > 12, wild=True)
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = ready(BONES, body=(0, -1, -1), Spine=(10, 0, 0), Head=(-8, 0, 0), Arm=(-8, 0, 12), Forearm=(-22, 0, -8), l=(9, 0, 1), r=(-9, 0, -1), lt=(0, 14), rt=(0, 14))
pose, solve = poses(READY), solver(BONES, knees=(0.5, 0, 1), ball=8)
WALK, RUN = (28, 0.62, 18.0), (16, 0.46, 22.0)


def idle():
    """Breathes slowly and heavily; the jaw grinds."""
    def at(f):
        t = f / 72
        return pose(body=(0.5 * wave(t), -1.2 - 0.5 * wave(2 * t, late=0.2), -1), Spine=(10 + 2 * wave(2 * t), 0, 1.2 * wave(t)), Head=(-8 - 2 * wave(2 * t, late=0.15), 8 * wave(t, late=0.1), 0), Jaw=(3 + 3 * wave(3 * t), 0, 0),
                    Arm=(-8 + 2 * wave(2 * t, late=0.1), 0, 12 + 2 * wave(2 * t, late=0.1)), Forearm=(-22 + 3 * wave(2 * t, late=0.25), 0, -8))
    return 72, at


def going(gait, high, bob, lean, sway, swing):
    def at(f):
        t = f / gait[0]
        side, turned = wave(t, late=0.05), wave(t, late=0.25)
        return pose(body=(1.8 * side, -2 + bob * wave(2 * t, late=0.08), 0), Pelvis=(0, 6 * turned, 3 * side), Spine=(lean + 2 * wave(2 * t, late=0.2), -11 * turned, -sway * side), Head=(4 - lean - 2 * wave(2 * t, late=0.3), 5 * turned, 0.6 * sway * side),
                    Jaw=(5 + 3 * wave(2 * t), 0, 0), Arm=(-8 - swing * turned, 0, 14), Arm_R=(2 * swing * turned, 0, 0), Forearm=(-26 - 0.4 * swing * turned, 0, -8), Forearm_R=(0.8 * swing * turned, 0, 0),
                    **strides(t, gait, high, 9, 12, (8, 20)))
    return gait[0], at


def walk():
    return going(WALK, 4, 0.9, 11, 6, 20)


def run():
    return going(RUN, 6, 1.5, 20, 7, 34)


SLAM = (20, 24)


def slam():
    """Both fists high over the head, then down upon the ground; there they stick for a moment."""
    wind, rest = SLAM
    drawn = pose(body=(0, 0.2, -4), Pelvis=(-6, 0, 0), Spine=(-18, 0, 0), Head=(6, 0, 0), Jaw=(22, 0, 0), Arm=(-164, 0, 14), Forearm=(-34, 0, -24), l=(10, 0, 4), r=(-10, 0, -5))
    met = pose(body=(0, -4.2, 10), Pelvis=(14, 0, 0), Spine=(34, 0, 0), Head=(-34, 0, 0), Jaw=(6, 0, 0), Arm=(-92, 0, 4), Forearm=(-6, 0, -10), l=(11, 0, 15), r=(-11, 0, -6), rt=(18, 14))
    stuck = pose(met, body=(0, -4.5, 9), Spine=(37, 0, 0), Head=(-26, 0, 0), Jaw=(14, 0, 0))
    return wind + rest, [(0, READY, "soft"), (wind - 7, drawn, "soft"), (wind - 4, pose(drawn, Spine=(-21, 0, 0), body=(0, 0.2, -5)), "soft"), (wind, met, "fall"), (wind + 3, stuck, "land"), (wind + 10, pose(stuck, Spine=(35, 2, 2)), "soft"), (wind + rest, READY, "soft")]


def hit():
    away = pose(body=(0.5, -2, -2.5), Spine=(-2, 10, 5), Head=(-10, 14, -6), Jaw=(16, 0, 0), Arm=(-22, 0, 24), Forearm=(-36, 0, -8))
    return 14, [(0, READY, "soft"), (3, away, "land"), (7, mix(away, READY, 0.2), "soft"), (14, READY, "soft")]


def stagger():
    """Sinks upon one knee and holds itself up with a fist."""
    flung = pose(body=(0, -2, -5), Pelvis=(-6, 0, 0), Spine=(-16, 8, 6), Head=(-14, 12, 8), Jaw=(28, 0, 0), Arm=(-50, 0, 44), Forearm=(-30, 0, 0), l=(10, 0, 3), r=(-10, 0, -6))

    def low(k):
        return pose(body=(-0.6 * k, -7, -1), Pelvis=(10, 0, 2 * k), Spine=(26 + 2 * k, 8, 3 * k), Head=(10 + 3 * k, 10 * k, 8 * k), Jaw=(20 + 4 * k, 0, 0), Arm=(-52, 0, 18), Arm_R=(-14, 0, 0), Forearm=(-46, 0, -8), l=(10.5, 0, 9), r=(-10, 0, -9), rt=(40, 14))
    return 48, [(0, READY, "soft"), (4, flung, "land"), (10, low(0.6), "fall"), (17, low(-1), "soft"), (25, low(0.9), "soft"), (32, low(-0.7), "soft"), (38, low(0.3), "soft"), (48, READY, "soft")]


def die():
    """Goes down on its knees, and then forward on its face like a wall."""
    reel = pose(body=(0, -1, -4), Spine=(-14, 0, 6), Head=(-14, 0, 10), Jaw=(30, 0, 0), Arm=(-40, 0, 44), Forearm=(-30, 0, 0))
    knees = pose(body=(0, -9, 0), Spine=(16, 0, 3), Head=(14, 0, 6), Jaw=(18, 0, 0), Arm=(-14, 0, 20), Forearm=(-20, 0, 0), l=(10, 0, -4), r=(-10, 0, -8), lt=(50, 16), rt=(50, 16))
    down = pose(body=(0, 0, 0), Spine=(0, 0, 0), Head=(-26, 20, 0), Jaw=(4, 0, 0), Arm=(-150, 0, 40), Forearm=(-20, 0, -10), l=(10, 0, -2), r=(-10, 0, -1), lt=(36, 20), rt=(30, 26), fall=(86, 0, 0))
    spring = pose(down, fall=(82, 0, 0), Head=(-32, 18, 0))
    return 36, [(0, READY, "soft"), (6, reel, "land"), (14, knees, "fall"), (17, pose(knees, Spine=(20, 0, 3)), "soft"), (24, down, "line"), (27, spring, "land"), (30, down, "fall"), (36, down, "line")]


CLIPS = dict(Idle=idle, Walk=walk, Run=run, Attack_1=slam, Hit=hit, Stagger=stagger, Die=die)

if __name__ == "__main__":
    beast = Beast("Brute", BONES, brute(), solve, CLIPS, {"Idle", "Walk", "Run"}, rolls=("Die",), heavy=True)
    beast.build(256, (-0.95, -0.7, -0.05), (0.95, 0.8, 2.1))
    wide, far = beast.wide(["Spine"]), beast.reach("Attack_1", SLAM[0])
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {wide:.2f} m wide, slams {far:.2f} m ahead")
    assert DRAFT or abs(far - 1.9) < 0.4
    beast.finish("brute", [("Idle", 0, "f"), ("Walk", 4, "q"), ("Run", 3, "l"), ("Attack_1", 15, "q"), ("Attack_1", 20, "l"), ("Hit", 3, "q"), ("Stagger", 17, "q"), ("Die", 36, "q")], (0, 0, 0.92), 1.75, 52)
