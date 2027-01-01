"""The wolf: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/wolf.py [-- --draft --show=Idle:0:q,Attack_1:11:l]
"""
import math
import os
import sys

from mathutils import Quaternion, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from voxel_beast import DRAFT, SIDES, Beast, Coat, Fur, blend, limb, mirrored, mix, steps, trunk, turn  # noqa: E402
from voxel_character import VOXEL, Model  # noqa: E402

BACK, FLANK, PALE, CREAM = (0.165, 0.16, 0.19), (0.33, 0.315, 0.335), (0.62, 0.54, 0.47), (0.80, 0.70, 0.59)
PAINTS = Coat({
    "nose": ((0.05, 0.045, 0.055), 0.10, 0.75),
    "dark": ((0.085, 0.075, 0.09), 0.10, 1),
    "gum": ((0.33, 0.10, 0.09), 0.12, 1),
    "tongue": ((0.62, 0.22, 0.20), 0.08, 1),
    "teeth": ((0.93, 0.88, 0.77), 0.04, 1),
    "claw": ((0.10, 0.09, 0.10), 0.10, 0.75),
    "ear": ((0.42, 0.27, 0.23), 0.10, 1),
    "amber": ((1.0, 0.50, 0.06), 0.0, 0),
    "spark": ((1.0, 0.86, 0.42), 0.0, 0),
}, 23)

# ------------------------------------------------------------------------------------------------- bones
HIP, KNEE, HOCK = 23, 14, 6
SHOULDER, CARPUS, WRIST = 21, 11, 3
# The trunk, head and tail are told as if they stood lower by this.
LIFT = 3
FRONT, REAR = 9, -12
SPREAD = 6
BONES = [
    ("Root", (0, 0, 0), None), ("Pelvis", (0, 20, -12), "Root"), ("Spine", (0, 20, -3), "Pelvis"), ("Mane", (0, 26, 11), "Spine"),
    ("Neck", (0, 21, 9), "Spine"), ("Head", (0, 24, 15), "Neck"), ("Jaw", (0, 21, 20), "Head"),
    ("Ear_L", (5, 30, 18), "Head"), ("Ear_R", (-5, 30, 18), "Head"),
    ("Tail_1", (0, 22, -17), "Pelvis"), ("Tail_2", (0, 22, -25), "Tail_1"),
    ("Head_Socket", (0, 32, 18), "Head"), ("Mouth_Socket", (0, 21, 33), "Head"), ("Hit_Socket", (0, 21, 35), "Head"),
]
for name, s in SIDES:
    BONES += [(f"FrontLeg_{name}", (s * SPREAD, SHOULDER, FRONT), "Spine"), (f"FrontShin_{name}", (s * SPREAD, CARPUS, FRONT), f"FrontLeg_{name}"),
              (f"FrontFoot_{name}", (s * SPREAD, WRIST, FRONT), f"FrontShin_{name}"),
              (f"BackLeg_{name}", (s * SPREAD, HIP, REAR), "Pelvis"), (f"BackShin_{name}", (s * SPREAD, KNEE, REAR), f"BackLeg_{name}"),
              (f"BackFoot_{name}", (s * SPREAD, HOCK, REAR), f"BackShin_{name}")]
BONES = [(bone, (x, y + (LIFT if bone != "Root" and "Front" not in bone and "Back" not in bone else 0), z), parent) for bone, (x, y, z), parent in BONES]
AT = {bone: Vector(p) for bone, p, _ in BONES}


# ------------------------------------------------------------------------------------------------- body
def coat(c, up, t, luck):
    """Dark along the back, pale below; a tuft has one colour of its own, is dark at its root and lit at its end."""
    u = up + 0.28 * (luck - 0.5)
    base = blend(PALE, FLANK, (u - 0.12) / 0.26) if u < 0.5 else blend(FLANK, BACK, (u - 0.55) / 0.3)
    if t > 0.78:
        return blend(base, CREAM, 0.30 if up > 0.5 else 0.5)
    return blend(base, (0.05, 0.05, 0.07), 0.15 if t < 0.15 else 0.0)


def body(m):
    fur = Fur(7, 8, 1.2, 0, 4)
    trunk(m, "Pelvis", [(-18, 21.5, 5, 5), (-14, 20.5, 8, 7), (-9, 20.5, 8.5, 7), (-4, 21, 7.5, 6), (-3.9, 21, 5.5, 4), (-2, 21, 5.5, 4)], coat, fur)
    trunk(m, "Spine", [(-4, 21, 7.5, 6), (1, 20.5, 8.5, 7.2), (6, 20.5, 9.5, 8), (8, 20.5, 9.5, 8), (8.1, 21, 5, 4.5), (11, 21, 5, 4.5)], coat, fur)
    # The ruff: the widest part of all.
    trunk(m, "Neck", [(7, 21, 9.5, 8), (11, 21.5, 10, 9), (15, 22.5, 9, 8.5), (18, 23.5, 6.5, 6)], lambda c, up, t, luck: coat(c, up - 0.08, t, luck), Fur(6, 7, 1.2, 0, 4))
    # Hackles along the withers.
    for i, (z, h) in enumerate(((9, 3), (4, 3), (-1, 2))):
        for k in range(5):
            half = 2 if k < 3 else 1
            m.box("Mane", -half, 25, z - k, half, 29 + (k > 1) + (k > 3) * (h > 2) - i // 2, z - k + 1, blend(BACK, CREAM, 0.35 if k > 3 else 0.06 * k))


def head(m):
    def face(c, up, t, luck):
        x, y, z = c
        side = abs(x + 0.5)
        if y > 27 or (side < 2 and y > 24):
            return blend(BACK, FLANK, 0.3 + 0.5 * (PAINTS.rough(c, 3.0) - 0.3))
        if y < 22 or side > 5:
            return blend(PALE, CREAM, PAINTS.rough(c, 3.0))
        return blend(FLANK, PALE, 0.25)
    trunk(m, "Head", [(14, 25, 5.5, 5), (16, 25, 7, 6), (20, 25, 7, 6), (23, 24.5, 6.4, 5.2), (25, 24, 5, 4)], face, None, power=3.2)
    # Cheeks stand out in three steps, each with a pointed end.
    for i, (y0, y1, z) in enumerate(((24, 27, 17), (21, 24, 18), (18, 21, 19))):
        for k in range(5):
            x = 8 if k < 2 else 9
            hang = 1 if k > 2 else 0
            mirrored(m, "Head", 5, y0 - hang, z - k, x + (k == 4), y1 - (k > 3) - hang, z - k + 1, blend(FLANK, CREAM, 0.35 + 0.15 * k))
    # The muzzle: broad enough to bite, pale below, dark along its ridge.
    m.box("Head", -4, 21, 23, 4, 25, 30, CREAM)
    m.box("Head", -3, 21, 30, 3, 24, 33, CREAM)
    m.box("Head", -3, 25, 23, 3, 26, 28, FLANK)
    m.box("Head", -2, 24, 28, 2, 25, 32, blend(FLANK, PALE, 0.4))
    m.box("Head", -2, 23, 32, 2, 26, 34, "nose")
    m.box("Head", -3, 21, 21, 3, 22, 32, "gum")
    mirrored(m, "Head", 2, 18, 30, 3, 21, 31, "teeth")
    mirrored(m, "Head", 0, 20, 32, 1, 21, 33, "teeth")
    for z in (24, 26, 28):
        mirrored(m, "Head", 3, 20, z, 4, 21, z + 1, "teeth")
    # Eyes: large and bright, under brows that frown.
    mirrored(m, "Head", 2, 24, 23, 7, 28, 25, "dark")
    mirrored(m, "Head", 3, 25, 24, 6, 28, 26, "amber")
    for s in (0, 1):
        m.box("Head", 4 if s else -5, 25, 25, 5 if s else -4, 27, 26, "dark")
        m.put("Head", (3 if s else -5, 27, 25), "spark")
    for x, y in ((1, 27), (2, 27), (3, 28), (4, 28), (5, 28)):
        mirrored(m, "Head", x, y, 23, x + 1, y + 1, 27, blend(BACK, FLANK, 0.25))
    # A tuft between the ears.
    m.box("Head", -2, 30, 17, 2, 32, 21, blend(BACK, FLANK, 0.5))
    m.box("Head", -1, 32, 16, 1, 33, 19, blend(FLANK, CREAM, 0.5))
    # The lower jaw.
    m.box("Jaw", -3, 18, 19, 3, 20, 30, PALE)
    m.box("Jaw", -2, 18, 30, 2, 20, 32, CREAM)
    m.box("Jaw", -2, 20, 20, 2, 21, 29, "tongue")
    m.box("Jaw", -3, 17, 19, 3, 18, 25, FLANK)
    mirrored(m, "Jaw", 1, 20, 31, 2, 22, 32, "teeth")
    for z in (23, 25, 27):
        mirrored(m, "Jaw", 2, 20, z, 3, 21, z + 1, "teeth")
    for name, s in SIDES:
        for y, (a, b) in zip(range(29, 37), ((2, 8), (2, 8), (3, 8), (3, 8), (4, 8), (4, 7), (5, 7), (5, 6))):
            x0, x1 = (a, b) if s > 0 else (-b, -a)
            m.box(f"Ear_{name}", x0, y, 17, x1, y + 1, 19, blend(BACK, FLANK, 0.35 if y < 34 else 0))
            if b - a > 2 and y > 29:
                m.box(f"Ear_{name}", x0 + 1, y, 18, x1 - 1, y + 1, 19, "ear")


def legs(m):
    for name, s in SIDES:
        c = s * SPREAD

        def shade(from_y):
            # Locks of the coat hang down into the pale leg.
            return lambda p, up, t, luck: blend(coat(p, 0.58, 0.5, PAINTS.rough((p[0], p[1] // 3, p[2] // 2), 1.0)), CREAM, 0.15) if p[1] > from_y + (p[2] * 2 + p[0]) % 5 else blend(PALE, CREAM, PAINTS.rough(p, 3.0))
        # Shoulder and thigh are broad and furred, below the knee there is only bone and sinew.
        fur = None
        trunk(m, f"FrontLeg_{name}", [(9, 9, 3, 3), (13, 9, 3, 3.4), (18, 8.5, 3.6, 5), (22, 8.5, 3, 4)], shade(11), fur, axis=1, middle=c)
        m.box(f"FrontShin_{name}", c - 2, 3, 7, c + 2, 12, 11, blend(PALE, CREAM, 0.5))
        m.box(f"FrontShin_{name}", c - 1, 4, 6, c + 1, 11, 7, blend(PALE, CREAM, 0.2))
        trunk(m, f"BackLeg_{name}", [(12, -12, 3, 3), (16, -12, 3, 4.5), (21, -12.5, 3.6, 5.5), (24, -12.5, 2.8, 4)], shade(13), fur, axis=1, middle=c)
        m.box(f"BackShin_{name}", c - 2, 7, -14, c + 2, 15, -10, blend(PALE, FLANK, 0.2))
        m.box(f"BackShin_{name}", c - 2, 5, -14, c + 2, 7, -11, PALE)
        for bone, z in ((f"FrontFoot_{name}", FRONT), (f"BackFoot_{name}", REAR)):
            back = "Back" in bone
            if back:
                m.box(bone, c - 3, 2, z - 3, c + 3, 7, z, PALE)
            # Great paws: three toes with dark claws.
            m.box(bone, c - 3, 0, z - 2, c + 3, 3, z + 3, CREAM)
            m.box(bone, c - 3, 3, z - 2, c + 3, 4, z + 1, blend(PALE, CREAM, 0.6))
            for i in range(3):
                x, far = c - 3 + 2 * i, z + 5 + (i == 1)
                m.box(bone, x, 0, z + 3, x + 2, 2 + (i == 1), far, CREAM)
                m.box(bone, x + (0 if i == 2 else 1), 0, far, x + (1 if i == 2 else 2), 1, far + 1, "claw")
                if i:
                    for zz in range(z + 2, far):
                        for y in (0, 1, 2):
                            if (x, y, zz) in m.cells[bone]:
                                m.put(bone, (x, y, zz), blend(PALE, FLANK, 0.55))


def tail(m):
    def brush(c, up, t, luck):
        return blend(coat(c, up + 0.1, t, luck), CREAM, 0.0 if c[2] > -29 else (-29 - c[2]) / 7)
    fur = Fur(6, 6, 1.0, 0, 3)
    trunk(m, "Tail_1", [(-26, 22, 4.2, 4.2), (-22, 22, 4, 4), (-16, 22, 2.8, 2.8)], brush, fur)
    trunk(m, "Tail_2", [(-39, 22, 1.6, 1.6), (-35, 22, 3.4, 3.4), (-29, 22, 4.4, 4.4), (-24, 22, 3, 3)], brush, fur)


def wolf():
    m = Model("Wolf", PAINTS, 128)
    m.deep, m.still = 3, ("Pelvis", "Spine", "Neck", "Head")
    body(m)
    head(m)
    legs(m)
    tail(m)
    m.lift([bone for bone in m.cells if "Front" not in bone and "Back" not in bone], LIFT)
    return m


# ------------------------------------------------------------------------------------------------- movements
# Feet are told by where the sole stands: (left, up, ahead) and how it is tipped. Turns are (bows, to the left, leans right).
READY = dict(
    body=(0, -2.0, 0), hips=(-1, 0, 0), chest=(1, 0, 0), neck=(14, 3, 0), head=(-4, 8, 3), jaw=(7,), mane=(0,), ears=(0, 0), tail=(-38, 0), tip=(14, 0),
    fl=(6, 0, 10), fr=(-6, 0, 7), bl=(6.5, 0, -17), br=(-6.5, 0, -13), flt=(0,), frt=(0,), blt=(0,), brt=(0,), fall=(0, 0, 0), drop=(0, 0, 0), air=(0,))


def pose(base=None, **other):
    made = dict(base or READY)
    for k, v in other.items():
        assert k in made and len(made[k]) == len(v), k
        made[k] = v
    return made


def solve(p):
    turns, places = {"Root": Quaternion()}, {"Pelvis": Vector(p["body"])}
    turns["Pelvis"], turns["Spine"] = turn(*p["hips"]), turn(*p["chest"])
    turns["Mane"] = turns["Spine"] @ turn(p["mane"][0])
    turns["Neck"] = turns["Spine"] @ turn(*p["neck"])
    turns["Head"] = turns["Neck"] @ turn(*p["head"])
    turns["Jaw"] = turns["Head"] @ turn(p["jaw"][0])
    for name, s, k in (("L", 1, 0), ("R", -1, 1)):
        # Ears go back with a turn outwards.
        turns[f"Ear_{name}"] = turns["Head"] @ turn(-p["ears"][k], s * p["ears"][k] * 0.5, -s * p["ears"][k] * 0.3)
    turns["Tail_1"] = turns["Pelvis"] @ turn(p["tail"][0], p["tail"][1])
    turns["Tail_2"] = turns["Tail_1"] @ turn(p["tip"][0], p["tip"][1])
    seat = AT["Pelvis"] + places["Pelvis"]
    waist = seat + turns["Pelvis"] @ (AT["Spine"] - AT["Pelvis"])
    for name, low in (("L", "l"), ("R", "r")):
        for part, first, bone, at, upper, lower, high, bend in (
                ("f", "FrontLeg", "Spine", waist, SHOULDER - CARPUS, CARPUS - WRIST, WRIST, 1), ("b", "BackLeg", "Pelvis", seat, HIP - KNEE, KNEE - HOCK, HOCK, 1)):
            stem = first[:-3]
            foot = turn(p[f"{part}{low}t"][0])
            # The sole turns about the ball of the foot when the heel goes up.
            ball = Vector((0, 0, 3))
            end = Vector(p[part + low]) + ball + foot @ (Vector((0, high, 0)) - ball)
            start = at + turns[bone] @ (AT[f"{first}_{name}"] - AT[bone])
            turns[f"{first}_{name}"], turns[f"{stem}Shin_{name}"], _ = limb(start, end, upper, lower, turns[bone] @ Vector((0, 0.1, bend)))
            turns[f"{stem}Foot_{name}"] = foot
    return turns, places


def wave(t, far=1.0, late=0.0):
    return far * math.sin((t - late) * 2 * math.pi)


def idle():
    """Breathes, the head low, an ear and the tail never quite still."""
    def at(f):
        t = f / 48
        return pose(body=(0.3 * wave(t), -2.1 - 0.35 * wave(t, late=0.25), 0), chest=(1 + 0.8 * wave(t), 0, 0), neck=(14 + 1.6 * wave(t, late=0.1), 3, 0), head=(-4 - 1.5 * wave(t, late=0.2), 8 + 3 * wave(t), 3),
                    jaw=(8 + 3 * wave(2 * t),), tail=(-38 + 2 * wave(t), 7 * wave(t, late=0.1)), tip=(14, 9 * wave(t, late=0.25)), ears=(4 + 4 * wave(t), 4 * wave(t, late=0.5)))
    return 48, at


WALK, RUN = (16, 0.62, 18.0), (12, 0.32, 21.0)


def speed(gait):
    """Metres in a second that the ground goes by under standing feet."""
    frames, stance, stroke = gait
    return stroke * VOXEL / (frames / 24 * stance)


def walk():
    frames, stance, stroke = WALK

    def at(f):
        t, p = f / frames, {}
        for foot, x, z, late in (("bl", 5.5, -14, 0.0), ("fl", 5.5, 8, 0.25), ("br", -5.5, -14, 0.5), ("fr", -5.5, 8, 0.75)):
            ahead, high, tip = steps(t - late, stance, stroke, 3.4)
            p[foot], p[foot + "t"] = (x, high, z + ahead), (tip,)
        return pose(body=(0.6 * wave(t, late=0.05), -2.9 + 0.4 * wave(2 * t, late=0.1), 0), hips=(1.2 * wave(2 * t), 3 * wave(t), 2.5 * wave(t, late=0.05)), chest=(1 + 1.2 * wave(2 * t, late=0.15), -2.5 * wave(t), -2 * wave(t, late=0.05)),
                    neck=(16 + 2.5 * wave(2 * t, late=0.2), 0, 0), head=(-5 - 2 * wave(2 * t, late=0.25), 2 * wave(t), 0), tail=(-34 + 3 * wave(2 * t), 9 * wave(t, late=0.1)), tip=(12, 12 * wave(t, late=0.25)), **p)
    return frames, at


def run():
    """A gallop: hind feet, fore feet, and a moment when all are gathered under it in the air."""
    frames, stance, stroke = RUN

    def at(f):
        t, p = f / frames, {}
        for foot, x, z, late in (("bl", 5, -14, 0.0), ("br", -5, -12, 0.12), ("fl", 5, 9, 0.42), ("fr", -5, 7, 0.54)):
            ahead, high, tip = steps(t - late, stance, stroke, 6.5, (12, 30))
            p[foot], p[foot + "t"] = (x, high, z + ahead), (tip,)
        fold = wave(t, late=0.62)
        air = max(0.0, 1.1 * math.sin((t - 0.88) / 0.12 * math.pi)) if 0.88 < t < 1 else 0.0
        return pose(p and READY, body=(0, -2.9 + 0.9 * wave(t, late=0.7), 0.8 * wave(t)), hips=(9 * fold - 1, 0, 1.5 * wave(t)), chest=(-7 * fold + 2, 0, -1.5 * wave(t)), neck=(8 + 6 * fold, 0, 0), head=(0 - 4 * fold, 0, 0),
                    jaw=(13,), mane=(-4,), ears=(28, 28), tail=(-10 - 10 * fold, 4 * wave(t)), tip=(6 - 10 * wave(t, late=0.8), 6 * wave(t, late=0.2)), air=(0,), **p)
    return frames, at


BITE = (11, 13)


def bite():
    """It sinks on its hind legs with ears laid back and hackles up, then throws itself ahead: paws and open mouth."""
    wind, rest = BITE
    drawn = pose(body=(0, -5.5, -7), hips=(-9, 0, 0), chest=(7, 0, 0), neck=(6, 0, 0), head=(-10, 0, 4), jaw=(36,), mane=(-20,), ears=(48, 48), tail=(-16, 0), tip=(-10, 0),
                 fl=(7.5, 0, 9), fr=(-7.5, 0, 6), bl=(7, 0, -17), br=(-7, 0, -14))
    met = pose(body=(0, 0.2, 9), hips=(-14, 0, 0), chest=(-9, 0, 0), neck=(16, 0, 0), head=(4, 0, 0), jaw=(6,), mane=(-14,), ears=(40, 40), tail=(-4, 0), tip=(8, 0),
               fl=(7, 13, 27), flt=(-25,), fr=(-7, 11, 25), frt=(-20,), bl=(6.5, 0, -12), blt=(34,), br=(-6.5, 0, -10), brt=(30,))
    gone = pose(body=(0, -4, 9), hips=(4, 0, 0), chest=(9, 0, -4), neck=(20, -10, 0), head=(0, -14, -12), jaw=(5,), mane=(-8,), ears=(30, 30), tail=(-22, 0), tip=(16, 0),
                fl=(7, 0, 21), fr=(-7, 0, 18), bl=(6.5, 0, -4), br=(-6.5, 0, -2))
    back = pose(mix(gone, READY, 0.55), body=(0, -3, 4), jaw=(16,), fl=(6.5, 2, 15), br=(-6.5, 1.5, -8))
    return wind + rest, [(0, READY, "soft"), (wind - 5, drawn, "soft"), (wind - 3, mix(drawn, met, 0.04), "line"), (wind, met, "fall"), (wind + 3, gone, "land"), (wind + 6, mix(gone, READY, 0.1), "soft"),
                         (wind + 10, back, "soft"), (wind + rest, READY, "soft")]


def hit():
    away = pose(body=(1.5, -4.5, -3), hips=(-6, -6, -4), chest=(-3, 10, 5), neck=(4, 22, 0), head=(-8, 22, -18), jaw=(30,), ears=(44, 44), tail=(-60, 12), tip=(-10, 10))
    return 14, [(0, READY, "soft"), (3, away, "land"), (7, mix(away, READY, 0.15), "soft"), (14, READY, "soft")]


def stagger():
    """Thrown back from its leap: it lands with its fore feet apart, the head swings near the ground, the neck is open."""
    flung = pose(body=(0, -2, -5), hips=(-16, 0, 6), chest=(-20, 8, 10), neck=(-16, 14, 0), head=(-22, 16, 14), jaw=(38,), mane=(-10,), ears=(10, 40), tail=(-30, 14), tip=(20, 10),
                 fl=(9, 7, 11), fr=(-9, 5, 7), flt=(-20,), frt=(-10,), bl=(7.5, 0, -17), br=(-7.5, 0, -14))

    def low(k):
        return pose(body=(1.2 * k, -5.5, -3), hips=(9, 2 * k, 3 * k), chest=(16, 5 * k, 5 * k), neck=(6, 14 * k, 0), head=(-2, 14 * k, 16 * k), jaw=(24 + 5 * k,), ears=(30, 52), tail=(-58, -6 * k), tip=(-8, 8 * k),
                    fl=(11, 0, 11), fr=(-11, 0, 8), bl=(7.5, 0, -18), br=(-7.5, 0, -14))
    return 48, [(0, READY, "soft"), (4, flung, "land"), (9, low(0.6), "fall"), (16, low(-1), "soft"), (24, low(0.9), "soft"), (32, low(-0.7), "soft"), (39, low(0.2), "soft"), (48, READY, "soft")]


def die():
    """The legs give way and it rolls on its side."""
    reel = pose(body=(0, -4, -2), hips=(-4, 0, -8), chest=(-8, 6, -10), neck=(-4, 16, 0), head=(-18, 14, -10), jaw=(34,), ears=(40, 40), tail=(-50, 10), fl=(7, 2, 12), fr=(-7, 0, 6))
    down = pose(body=(0, -3, 0), hips=(0, 0, 0), chest=(4, -4, 0), neck=(10, -6, 0), head=(6, -4, 0), jaw=(22,), ears=(24, 36), tail=(-24, -8), tip=(6, -10),
                fl=(5, 3, 17), flt=(24,), fr=(-5, 1, 10), frt=(40,), bl=(5, 2, -10), blt=(20,), br=(-5, 0, -19), brt=(44,), fall=(0, 0, -86))
    half = pose(mix(reel, down, 0.45), fall=(0, 0, -34))
    spring = pose(down, fall=(0, 0, -80), head=(-4, -4, -8))
    return 26, [(0, READY, "soft"), (4, reel, "land"), (9, half, "fall"), (14, down, "line"), (17, spring, "land"), (20, down, "fall"), (26, down, "line")]


CLIPS = dict(Idle=idle, Walk=walk, Run=run, Attack_1=bite, Hit=hit, Stagger=stagger, Die=die)

if __name__ == "__main__":
    beast = Beast("Wolf", BONES, wolf(), solve, CLIPS, {"Idle", "Walk", "Run"}, rolls=("Die",))
    beast.build(128, 4200, (-0.5, -1.1, 0), (0.5, 1.3, 1.25))
    wide = beast.wide(["Spine", "Neck"])
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {wide:.2f} m wide, bites {beast.reach('Attack_1', BITE[0]):.2f} m ahead")
    assert DRAFT or wide >= 0.55
    assert DRAFT or abs(beast.reach("Attack_1", BITE[0]) - 1.6) < 0.3
    beast.finish("wolf", [("Idle", 0, "f"), ("Walk", 4, "l"), ("Run", 1, "l"), ("Run", 7, "l"), ("Attack_1", 7, "q"), ("Attack_1", 11, "q"), ("Stagger", 16, "q"), ("Die", 26, "q")], (0, 0, 0.5), 1.15)
