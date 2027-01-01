"""The boar: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/boar.py [-- --draft --show=Idle:0:q,Attack_1:13:l]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from four_legs import leg_bones, poses, solver, speed, wave  # noqa: E402
from voxel_beast import DRAFT, SIDES, Beast, Coat, Fur, blend, mirrored, mix, steps, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

BACK, FLANK, WARM, PALE = (0.13, 0.085, 0.075), (0.30, 0.185, 0.125), (0.46, 0.285, 0.175), (0.60, 0.42, 0.29)
PAINTS = Coat({
    "dark": ((0.07, 0.05, 0.05), 0.10, 1),
    "hoof": ((0.10, 0.085, 0.085), 0.10, 0.75),
    "snout": ((0.60, 0.33, 0.29), 0.10, 1),
    "nostril": ((0.17, 0.07, 0.07), 0.08, 1),
    "gum": ((0.33, 0.10, 0.09), 0.12, 1),
    "ear": ((0.55, 0.31, 0.26), 0.10, 1),
    "tusk": ((0.92, 0.86, 0.72), 0.05, 1),
    "root": ((0.68, 0.55, 0.38), 0.08, 1),
    "amber": ((1.0, 0.44, 0.05), 0.0, 0),
    "spark": ((1.0, 0.86, 0.42), 0.0, 0),
}, 31)

FRONT, REAR, SPREAD = 8, -13, 8
BONES = [
    ("Root", (0, 0, 0), None), ("Pelvis", (0, 19, -12), "Root"), ("Spine", (0, 20, -4), "Pelvis"), ("Mane", (0, 30, 3), "Spine"),
    ("Neck", (0, 21, 10), "Spine"), ("Head", (0, 21, 14), "Neck"), ("Jaw", (0, 14, 19), "Head"),
    ("Ear_L", (6, 26, 17), "Head"), ("Ear_R", (-6, 26, 17), "Head"), ("Tail_1", (0, 23, -21), "Pelvis"),
    ("Head_Socket", (0, 29, 17), "Head"), ("Mouth_Socket", (0, 14, 32), "Head"), ("Hit_Socket", (0, 19, 33), "Head"),
] + leg_bones(SPREAD, (17, 9, 3), (18, 11, 5), FRONT, REAR)


# ------------------------------------------------------------------------------------------------- body
def coat(c, up, t, luck):
    """Nearly black along the back, rusty on the flanks; the end of a tuft is lit."""
    u = up + 0.25 * (luck - 0.5)
    base = blend(WARM, FLANK, (u - 0.1) / 0.3) if u < 0.5 else blend(FLANK, BACK, (u - 0.52) / 0.28)
    if t > 0.78:
        return blend(base, PALE, 0.22 if up > 0.5 else 0.35)
    return base


def body(m):
    fur = Fur(9, 11, 1.2, 0, 5)
    trunk(m, "Pelvis", [(-20, 18.5, 6, 6), (-16, 18, 8.5, 7.5), (-11, 18, 9.5, 8), (-5, 18.5, 9.5, 8.5), (-4.9, 18.5, 8, 7), (-3, 18.5, 8, 7)], coat, fur)
    trunk(m, "Spine", [(-5, 18.5, 9.5, 8.5), (1, 19, 10.5, 9.5), (6, 20, 11, 10.5), (10, 20, 9.5, 9.5), (10.1, 19.5, 5, 5), (12, 19.5, 5, 5)], coat, fur)
    trunk(m, "Neck", [(9, 20, 9.5, 9), (12, 20, 9.5, 9), (16, 20, 8.5, 8)], lambda c, up, t, luck: coat(c, up + 0.05, t, luck), Fur(8, 6, 1.2, 0, 3))
    # Bristles from the brow to the middle of the back, the highest over the withers.
    for z, high in ((9, 5), (5, 6), (1, 5), (-3, 4)):
        for k in range(4):
            top = 30 + high - k // 2
            half = 2 if k < 2 else 1
            m.box("Mane", -half, 27, z - k, half, top - 1, z - k + 1, blend(BACK, FLANK, 0.25 * (k == 3)))
            m.box("Mane", -half, top - 1, z - k, half, top, z - k + 1, blend(BACK, PALE, 0.55))


def head(m):
    def face(c, up, t, luck):
        x, y, z = c
        if abs(x + 0.5) < 3 and y > 20:
            return blend(BACK, FLANK, 0.35)
        return blend(FLANK, WARM, PAINTS.rough(c, 3.0)) if y > 15 else blend(WARM, PALE, 0.5)
    trunk(m, "Head", [(13, 20.5, 7, 7), (16, 20, 8, 7.2), (21, 19.5, 7.5, 6.2), (24, 18.5, 5.6, 4.8)], face, None, power=3.2)
    # Cheeks: two steps of long hair.
    for y0, y1, z in ((16, 20, 17), (12, 16, 19)):
        for k in range(4):
            mirrored(m, "Head", 6, y0 - (k > 1), z - k, 9 + (k > 0), y1 - (k > 2), z - k + 1, blend(FLANK, PALE, 0.25 + 0.15 * k))
    m.box("Head", -4, 15, 23, 4, 21, 30, blend(FLANK, WARM, 0.8))
    m.box("Head", -3, 21, 23, 3, 22, 28, blend(BACK, FLANK, 0.6))
    for z in (24, 27):
        m.box("Head", -4, 20, z, 4, 21, z + 1, blend(BACK, FLANK, 0.5))
    # The disc of the snout, tipped up a little, with two great nostrils.
    m.box("Head", -5, 15, 30, 5, 22, 32, "snout")
    m.box("Head", -4, 22, 30, 4, 23, 31, "snout")
    mirrored(m, "Head", 1, 17, 31, 3, 20, 32, "nostril")
    m.box("Head", -3, 14, 22, 3, 15, 30, "gum")
    # Eyes: small for its size, but bright, under a heavy frown.
    mirrored(m, "Head", 4, 19, 22, 9, 24, 24, "dark")
    mirrored(m, "Head", 4, 19, 23, 8, 23, 25, "amber")
    for s in (0, 1):
        m.box("Head", 5 if s else -7, 19, 24, 7 if s else -5, 22, 25, "dark")
        m.put("Head", (4 if s else -5, 22, 24), "spark")
    for x, y in ((3, 23), (4, 23), (5, 24), (6, 24), (7, 25)):
        mirrored(m, "Head", x, y, 21, x + 1, y + 2, 26, blend(BACK, FLANK, 0.2))
    m.box("Head", -2, 27, 14, 2, 30, 19, blend(BACK, FLANK, 0.3))
    m.box("Head", -1, 30, 13, 1, 31, 17, blend(BACK, PALE, 0.5))
    # The jaw carries the tusks: out to the side, then up and back.
    m.box("Jaw", -3, 11, 19, 3, 14, 29, blend(WARM, PALE, 0.5))
    m.box("Jaw", -3, 10, 18, 3, 11, 24, blend(FLANK, WARM, 0.3))
    mirrored(m, "Jaw", 3, 12, 25, 6, 14, 28, "root")
    mirrored(m, "Jaw", 5, 13, 26, 8, 17, 29, "tusk")
    mirrored(m, "Jaw", 6, 17, 27, 8, 20, 29, "tusk")
    mirrored(m, "Jaw", 6, 20, 26, 7, 22, 28, "tusk")
    for name, s in SIDES:
        for k, (a, b) in enumerate(((4, 9), (4, 10), (5, 11), (6, 11), (8, 11), (9, 11))):
            x0, x1 = (a, b) if s > 0 else (-b, -a)
            m.box(f"Ear_{name}", x0, 25 + k, 16, x1, 26 + k, 18, blend(BACK, FLANK, 0.55 if k < 4 else 0.1))
            if 0 < k < 4:
                m.box(f"Ear_{name}", x0 + 1, 25 + k, 17, x1 - 1, 26 + k, 18, "ear")


def legs(m):
    for name, s in SIDES:
        c = s * SPREAD

        def ham(p, up, t, luck):
            return blend(FLANK, WARM, 0.2 + 0.6 * PAINTS.rough((p[0], p[1] // 3, p[2] // 2), 1.0)) if p[1] > 10 + (p[2] * 2 + p[0]) % 4 else blend(BACK, FLANK, 0.4)
        trunk(m, f"FrontLeg_{name}", [(7, 8, 3, 3), (11, 8, 5, 4), (17, 7.5, 5.2, 5.5), (20, 7.5, 5, 4)], ham, None, axis=1, middle=c)
        trunk(m, f"BackLeg_{name}", [(9, -13, 3, 3.4), (13, -13, 4.1, 5), (18, -13.5, 4.3, 6), (21, -13.5, 4, 4)], ham, None, axis=1, middle=c)
        m.box(f"FrontShin_{name}", c - 2, 3, 6, c + 2, 10, 10, blend(BACK, FLANK, 0.35))
        m.box(f"BackShin_{name}", c - 2, 5, -15, c + 2, 12, -11, blend(BACK, FLANK, 0.35))
        for bone, z, top in ((f"FrontFoot_{name}", FRONT, 4), (f"BackFoot_{name}", REAR, 6)):
            m.box(bone, c - 3, 2, z - 3, c + 3, top, z + 2, blend(BACK, FLANK, 0.5))
            # Cloven: two hooves side by side, and the small ones behind.
            for x in (c - 3, c + 1):
                m.box(bone, x, 0, z - 2, x + 2, 2, z + 4, "hoof")
                m.box(bone, x, 2, z + 2, x + 2, 3, z + 3, "hoof")
            m.box(bone, c - 1, 0, z - 2, c + 1, 2, z + 2, "dark")
    m.box("Tail_1", -1, 14, -23, 1, 23, -21, blend(BACK, FLANK, 0.5))
    m.box("Tail_1", -2, 10, -24, 2, 14, -21, blend(BACK, FLANK, 0.1))


def boar():
    m = Model("Boar", PAINTS, 128)
    m.deep, m.still = 3, ("Pelvis", "Spine", "Neck", "Head")
    body(m)
    head(m)
    legs(m)
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = dict(
    body=(0, -1.2, 0), hips=(0, 0, 0), chest=(2, 0, 0), neck=(6, 2, 0), head=(2, 5, 2), jaw=(3,), mane=(0,), ears=(0, 0), tail=(6, 0), tip=(0, 0),
    fl=(7, 0, 8), fr=(-7, 0, 6), bl=(7, 0, -15), br=(-7, 0, -12), flt=(0,), frt=(0,), blt=(0,), brt=(0,), fall=(0, 0, 0), drop=(0, 0, 0), air=(0,))
pose, solve = poses(READY), solver(BONES)
WALK, RUN = (16, 0.62, 15.5), (10, 0.34, 19.0)


def idle():
    """Heavy breath, a flick of an ear, the tail swishes."""
    def at(f):
        t = f / 48
        return pose(body=(0.3 * wave(t), -1.2 - 0.3 * wave(t, late=0.25), 0), chest=(2 + 0.7 * wave(t), 0, 0), neck=(6 + 1.5 * wave(t, late=0.1), 2, 0), head=(2 - 1.5 * wave(t, late=0.2), 5 + 3 * wave(t), 2),
                    jaw=(3 + 2 * wave(2 * t),), ears=(6 * max(0, wave(3 * t)), 5 * max(0, wave(2 * t, late=0.3))), tail=(6 + 3 * wave(2 * t), 16 * wave(2 * t)))
    return 48, at


def feed():
    """Digs with its snout: down, two shoves, and up to chew."""
    def at(f):
        t = f / 48
        shove = max(0.0, wave(3 * t))
        return pose(body=(0, -1.8, 0.8 * shove), hips=(3, 0, 0), chest=(7, 0, 0), neck=(9 + 2 * shove, 6 * wave(t), 0), head=(10 - 13 * shove, 5 * wave(t, late=0.1), 4 * wave(t)), jaw=(3 + 3 * abs(wave(3 * t)),),
                    ears=(8 * shove, 4), tail=(6, 20 * wave(3 * t)), fl=(8, 0, 10), fr=(-8, 0, 7))
    return 48, at


def walk():
    frames, stance, stroke = WALK

    def at(f):
        t, p = f / frames, {}
        for foot, x, z, late in (("bl", 6.5, -13, 0.0), ("fl", 6.5, 8, 0.25), ("br", -6.5, -13, 0.5), ("fr", -6.5, 8, 0.75)):
            ahead, high, tip = steps(t - late, stance, stroke, 3)
            p[foot], p[foot + "t"] = (x, high, z + ahead), (tip,)
        return pose(body=(0.7 * wave(t, late=0.05), -1.9 + 0.35 * wave(2 * t, late=0.1), 0), hips=(1 * wave(2 * t), 2.5 * wave(t), 3 * wave(t, late=0.05)), chest=(3 + 1 * wave(2 * t, late=0.15), -2 * wave(t), -2.5 * wave(t, late=0.05)),
                    neck=(9 + 2.5 * wave(2 * t, late=0.2), 0, 0), head=(2 - 2 * wave(2 * t, late=0.25), 2 * wave(t), 0), tail=(8, 14 * wave(t, late=0.1)), ears=(4 + 4 * wave(2 * t), 4 - 4 * wave(2 * t)), **p)
    return frames, at


def run():
    """The charge: the head low with the tusks ahead, the tail straight up."""
    frames, stance, stroke = RUN

    def at(f):
        t, p = f / frames, {}
        for foot, x, z, late in (("bl", 6, -13, 0.0), ("br", -6, -11, 0.12), ("fl", 6, 9, 0.44), ("fr", -6, 7, 0.56)):
            ahead, high, tip = steps(t - late, stance, stroke, 5, (12, 28))
            p[foot], p[foot + "t"] = (x, high, z + ahead), (tip,)
        fold = wave(t, late=0.62)
        return pose(body=(0, -2.2 + 0.8 * wave(t, late=0.7), 0.8 * wave(t)), hips=(7 * fold, 0, 1.5 * wave(t)), chest=(4 - 5 * fold, 0, -1.5 * wave(t)), neck=(12 + 4 * fold, 0, 0), head=(5 - 3 * fold, 0, 0),
                    jaw=(6,), mane=(-6,), ears=(44, 44), tail=(150, 8 * wave(t)), **p)
    return frames, at


def paw():
    """Before a charge: the head goes down, and one fore foot rakes the ground twice."""
    low = pose(body=(0, -2.4, -2), hips=(-2, 0, 0), chest=(8, 0, -2), neck=(11, 0, 0), head=(4, 0, 0), jaw=(6,), mane=(-10,), ears=(40, 40), tail=(120, 0), fl=(8, 0, 10), bl=(8, 0, -17), br=(-8, 0, -14))

    def at(f):
        k = min(1.0, f / 3)
        p = mix(READY, low, k * k * (3 - 2 * k))
        if f >= 2:
            ahead, high, tip = steps((f - 2) / 8 + 0.5, 0.5, 13, 5, (20, 20))
            p = pose(p, fr=(-7, high, 7 + ahead), frt=(tip,), head=(6 - 4 * wave(f / 8), 5 * wave(f / 8), 0))
        return p
    return 18, at


GORE = (13, 14)


def gore():
    """The snout goes down and aside, then the whole weight comes up behind the tusks."""
    wind, rest = GORE
    drawn = pose(body=(0, -3.6, -6), hips=(-5, 0, 0), chest=(9, 6, 5), neck=(11, 10, 0), head=(5, 8, 14), jaw=(5,), mane=(-12,), ears=(46, 46), tail=(70, 0), fl=(8.5, 0, 9), fr=(-8.5, 0, 6), bl=(8, 0, -17), br=(-8, 0, -14))
    low = pose(drawn, body=(0, -3, 4), head=(4, 0, 4), neck=(10, 2, 0), chest=(6, 0, 0))
    met = pose(body=(0, 0.3, 14), hips=(-9, 0, 0), chest=(-10, -4, -4), neck=(-4, -5, 0), head=(-15, -6, -8), jaw=(3,), mane=(-16,), ears=(36, 36), tail=(100, 0),
               fl=(8, 4, 25), flt=(-10,), fr=(-8, 2, 21), bl=(7.5, 0, -6), blt=(26,), br=(-7.5, 0, -3), brt=(18,))
    gone = pose(body=(0, -2.5, 12), hips=(2, 0, 0), chest=(2, -3, -2), neck=(-2, -8, 0), head=(-8, -8, -8), jaw=(6,), mane=(-8,), ears=(26, 26), tail=(40, 10), fl=(8, 0, 22), fr=(-8, 0, 18), bl=(7, 0, 0), br=(-7, 0, -3))
    back = pose(mix(gone, READY, 0.55), fl=(7.5, 2, 15), br=(-7, 1.5, -8))
    return wind + rest, [(0, READY, "soft"), (wind - 5, drawn, "soft"), (wind - 3, mix(drawn, low, 0.2), "line"), (wind, met, "fall"), (wind + 3, gone, "land"), (wind + 7, mix(gone, READY, 0.1), "soft"),
                         (wind + 11, back, "soft"), (wind + rest, READY, "soft")]


def hit():
    away = pose(body=(1.2, -2.8, -3), hips=(-4, -4, -4), chest=(-2, 7, 4), neck=(0, 16, 0), head=(-10, 16, -12), jaw=(18,), ears=(40, 40), tail=(60, 20))
    return 14, [(0, READY, "soft"), (3, away, "land"), (7, mix(away, READY, 0.15), "soft"), (14, READY, "soft")]


def stagger():
    """Dazed: it sits back on its haunches and the heavy head goes round."""
    flung = pose(body=(0, -2, -5), hips=(-14, 0, 6), chest=(-16, 6, 8), neck=(-12, 12, 0), head=(-14, 12, 12), jaw=(22,), ears=(10, 40), tail=(30, 20), fl=(9, 5, 9), fr=(-9, 3, 6), bl=(8.5, 0, -15), br=(-8.5, 0, -12))

    def low(k):
        return pose(body=(1.3 * k, -3.6, -3), hips=(-9, 2 * k, 4 * k), chest=(-2, 5 * k, 5 * k), neck=(6 + 4 * k, 14 * k, 0), head=(4, 12 * k, 14 * k), jaw=(14 + 4 * k,), ears=(24, 50), tail=(4, -14 * k),
                    fl=(10, 0, 8), fr=(-10, 0, 5), bl=(9, 0, -13), br=(-9, 0, -10))
    return 48, [(0, READY, "soft"), (4, flung, "land"), (9, low(0.6), "fall"), (16, low(-1), "soft"), (24, low(0.9), "soft"), (32, low(-0.7), "soft"), (39, low(0.2), "soft"), (48, READY, "soft")]


def die():
    reel = pose(body=(0, -3, -2), hips=(-4, 0, -6), chest=(-7, 6, -8), neck=(-4, 12, 0), head=(-14, 10, -10), jaw=(22,), ears=(40, 40), tail=(40, 10), fl=(8, 2, 10), fr=(-8, 0, 5))
    down = pose(body=(0, -2, 0), chest=(3, -3, 0), neck=(6, -4, 0), head=(4, -4, 0), jaw=(16,), ears=(20, 36), tail=(20, -8), fl=(6, 3, 15), flt=(24,), fr=(-6, 1, 9), frt=(40,), bl=(6, 2, -9), blt=(20,), br=(-6, 0, -17), brt=(44,), fall=(0, 0, -84))
    half = pose(mix(reel, down, 0.45), fall=(0, 0, -32))
    spring = pose(down, fall=(0, 0, -78), head=(-4, -4, -6))
    return 28, [(0, READY, "soft"), (5, reel, "land"), (11, half, "fall"), (16, down, "line"), (19, spring, "land"), (22, down, "fall"), (28, down, "line")]


CLIPS = dict(Idle=idle, Walk=walk, Run=run, Feed=feed, Paw=paw, Attack_1=gore, Hit=hit, Stagger=stagger, Die=die)

if __name__ == "__main__":
    beast = Beast("Boar", BONES, boar(), solve, CLIPS, {"Idle", "Walk", "Run", "Feed"}, rolls=("Die",))
    beast.build(128, 4200, (-0.5, -1.0, 0), (0.5, 1.15, 1.2))
    wide, far = beast.wide(["Spine", "Neck"]), beast.reach("Attack_1", GORE[0])
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {wide:.2f} m wide, gores {far:.2f} m ahead")
    assert DRAFT or wide >= 0.65
    assert DRAFT or abs(far - 1.7) < 0.3
    beast.finish("boar", [("Idle", 0, "f"), ("Walk", 4, "l"), ("Run", 2, "l"), ("Feed", 12, "l"), ("Paw", 8, "q"), ("Attack_1", 13, "l"), ("Stagger", 16, "q"), ("Die", 28, "q")], (0, 0, 0.5), 1.15, 54)
