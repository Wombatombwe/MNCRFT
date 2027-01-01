"""The skeleton warrior and its sword: models, pictures, movements, previews and files for Unity.

blender -b -P tools/BlenderScripts/skeleton_warrior.py [-- --draft]
"""
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from voxel_character import FPS, VOXEL, Model, Paints, Rig, frame_of, limb, out, turn  # noqa: E402

ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
ART = os.path.join(ROOT, "Glubina", "Assets", "_Project", "Art", "Models", "Resources", "Characters")
PREVIEWS = os.path.join(ROOT, "docs", "Previews")
DRAFT = "--draft" in sys.argv
if DRAFT:
    ART = PREVIEWS = "/tmp/skeleton"
for folder in (ART, PREVIEWS):
    os.makedirs(folder, exist_ok=True)

RUST, GRIME = (0.40, 0.20, 0.10), (0.50, 0.42, 0.29)
PAINTS = Paints({
    "bone": ((0.80, 0.73, 0.58), 0.07, 1, GRIME, 0.34, 5.0),
    "joint": ((0.70, 0.61, 0.45), 0.08, 1, (0.46, 0.37, 0.25), 0.35, 4.0),
    "teeth": ((0.90, 0.85, 0.72), 0.05, 1),
    "hollow": ((0.07, 0.045, 0.04), 0.10, 1),
    "ember": ((1.0, 0.30, 0.05), 0.0, 0),
    "spark": ((1.0, 0.72, 0.25), 0.0, 0),
    "steel": ((0.33, 0.34, 0.37), 0.09, 0.72, RUST, 0.40, 4.0),
    "rim": ((0.46, 0.47, 0.50), 0.08, 0.7, RUST, 0.25, 3.0),
    "brass": ((0.72, 0.50, 0.18), 0.10, 0.7),
    "leather": ((0.34, 0.19, 0.115), 0.12, 1),
    "strap": ((0.26, 0.145, 0.09), 0.12, 1),
    "cloth": ((0.33, 0.25, 0.185), 0.13, 1, (0.20, 0.15, 0.115), 0.35, 4.0),
    "blade": ((0.55, 0.57, 0.60), 0.07, 0.68, (0.46, 0.26, 0.14), 0.26, 4.0),
    "edge": ((0.74, 0.76, 0.79), 0.05, 0.62),
    "gem": ((0.10, 0.50, 0.46), 0.05, 0.45),
}, 11)

# ------------------------------------------------------------------------------------------------- bones
HIP, KNEE, ANKLE = 29, 16, 3
SHOULDER, ELBOW, GRIP = 45, 35, 23
WIDE, STANCE = 9.0, 4.0
BONES = [
    ("Root", (0, 0, 0), None), ("Pelvis", (0, 30, 0), "Root"), ("Spine", (0, 33, 0), "Pelvis"),
    ("Head", (0, 48, 0), "Spine"), ("Jaw", (0, 51, 0), "Head"), ("Head_Socket", (0, 62, 0), "Head"), ("Back_Socket", (0, 42, -5), "Spine"),
    ("Cloth_F", (0, 30, 4), "Pelvis"), ("Cloth_B", (0, 30, -4), "Pelvis"),
]
for name, s in (("L", 1), ("R", -1)):
    BONES += [(f"Arm_{name}", (s * WIDE, SHOULDER, 0), "Spine"), (f"Forearm_{name}", (s * WIDE, ELBOW, 0), f"Arm_{name}"),
              (f"Hand_{name}_Socket", (s * WIDE, GRIP, 0), f"Forearm_{name}"),
              (f"Leg_{name}", (s * STANCE, HIP, 0), "Pelvis"), (f"Shin_{name}", (s * STANCE, KNEE, 0), f"Leg_{name}"),
              (f"Foot_{name}", (s * STANCE, ANKLE, 0), f"Shin_{name}")]


# ------------------------------------------------------------------------------------------------- body
def skull(m):
    """Big and square, as on the picture: brows, hollow eyes with embers in them, cheekbones and teeth."""
    for y in range(51, 64):
        for x in range(-8, 8):
            for z in range(-7, 7):
                cx, cz = (x + 0.5) / 7.6, (z + 0.5) / 7.3
                up = (y + 0.5 - 58) / 6.6
                if y < 54 and (z > 5 or abs(x + 0.5) > 5 or z < -5):
                    continue
                if abs(cx) ** 3.4 + abs(cz) ** 3.4 + max(0, up) ** 3.4 <= 1:
                    m.put("Head", (x, y, z), "bone")
    # The face: upper jaw, cheekbones, brows that frown.
    m.box("Head", -4, 51, 3, 4, 54, 7, "bone")
    for s in (0, 1):
        def px(a, b):
            return (a, b) if s else (-b, -a)
        x0, x1 = px(4, 7)
        m.box("Head", x0, 53, 2, x1, 55, 7, "bone")
        x0, x1 = px(1, 7)
        m.box("Head", x0, 58, 6, x1, 60, 8, "bone")
        x0, x1 = px(1, 3)
        m.box("Head", x0, 58, 7, x1, 59, 8, None)
        m.box("Head", *px(1, 2)[:1], 57, 6, px(1, 2)[1], 59, 8, "bone")
        # An eye: a deep hole with a light at its bottom.
        x0, x1 = px(2, 6)
        m.box("Head", x0, 55, 3, x1, 58, 8, None)
        m.box("Head", x0, 55, 3, x1, 58, 4, "hollow")
        m.box("Head", x0, 55, 4, x1, 58, 5, "hollow")
        x0, x1 = px(3, 5)
        m.box("Head", x0, 56, 4, x1, 58, 6, "ember")
        m.put("Head", (3 if s else -4, 56, 5), "spark")
    m.box("Head", -1, 53, 5, 1, 56, 8, None)
    m.box("Head", -1, 53, 4, 1, 56, 5, "hollow")
    m.box("Head", -4, 50, 4, 4, 51, 7, "hollow")
    for x in (-4, -2, 0, 2):
        m.box("Head", x, 50, 5, x + 1, 51, 7, "teeth")
        m.box("Head", x + 1, 50, 5, x + 2, 51, 6, "teeth")
    m.box("Head", -3, 49, -3, 3, 51, 2, "joint")
    # A crack over the left eye and a missing tooth.
    for c in ((3, 60), (3, 61), (4, 61), (4, 62), (5, 62)):
        for z in (5, 6, 7):
            if m.cells["Head"].get((*c, z)):
                m.put("Head", (*c, z), "hollow" if (*c, z + 1) not in m.cells["Head"] else "bone")
    m.put("Head", (2, 50, 6), None)
    # The lower jaw.
    m.box("Jaw", -4, 46, 3, 4, 49, 6, "bone")
    m.box("Jaw", -3, 46, 2, 3, 48, 4, None)
    m.box("Jaw", -3, 46, 6, 3, 48, 7, "bone")
    for s in (-5, 4):
        m.box("Jaw", s, 47, -2, s + 1, 49, 5, "bone")
        m.box("Jaw", s, 49, -2, s + 1, 51, 1, "bone")
    for x in (-3, -1, 1, 3):
        m.put("Jaw", (x, 49, 5), "teeth")


def ring(m, bone, y, wide, deep, paint, gap=0, thick=1, tilt=0, z0=0.0):
    """A hoop round the body: open in front by gap voxels on each side, its front lower by tilt."""
    for x in range(-int(wide) - 1, int(wide) + 1):
        for z in range(-int(deep) - 2, int(deep) + 2):
            a, b = (x + 0.5) / wide, (z + 0.5 - z0) / deep
            r = (abs(a) ** 2.6 + abs(b) ** 2.6) ** (1 / 2.6)
            inner = (abs((x + 0.5) / (wide - thick)) ** 2.6 + abs((z + 0.5 - z0) / (deep - thick)) ** 2.6) ** (1 / 2.6)
            if r <= 1 < inner + 1e-6:
                if b > 0 and abs(x + 0.5) < gap:
                    continue
                m.put(bone, (x, y - round(tilt * (b + 1) / 2), z), paint)


def chest(m):
    for y in range(33, 49):
        # Vertebrae: a wide one, a narrow one.
        if y % 2:
            m.box("Spine", -2, y, -4, 2, y + 1, 0, "joint")
            m.put("Spine", (-1, y, -5), "bone")
            m.put("Spine", (0, y, -5), "bone")
        else:
            m.box("Spine", -1, y, -3, 1, y + 1, 0, "bone")
    for y, wide, deep, gap in ((45, 6.5, 4, 0), (43, 7.5, 5, 0), (41, 8, 5.5, 0), (39, 7.8, 5.5, 2), (37, 7, 5, 4)):
        ring(m, "Spine", y, wide, deep, "bone", gap, tilt=2)
    m.box("Spine", -1, 38, 4, 1, 46, 6, "bone")
    m.box("Spine", -2, 43, 4, 2, 45, 6, "bone")
    for s in (0, 1):
        x = (1, 9) if s else (-9, -1)
        m.box("Spine", x[0], 46, 1, x[1], 47, 3, "bone")
        x = (4, 8) if s else (-8, -4)
        m.box("Spine", x[0], 42, -5, x[1], 47, -4, "bone")


def pelvis(m):
    m.box("Pelvis", -2, 28, -4, 2, 33, 0, "joint")
    ring(m, "Pelvis", 32, 6, 4, "bone", 2)
    ring(m, "Pelvis", 31, 6.5, 4.5, "bone")
    ring(m, "Pelvis", 29, 7, 5, "leather")
    ring(m, "Pelvis", 30, 7, 5, "leather")
    for s in (-5, 2):
        m.box("Pelvis", s, 27, -2, s + 3, 31, 2, "joint")
    # The belt: a brass buckle, studs, a tail that hangs down.
    m.box("Pelvis", -3, 28, 5, 2, 32, 6, "brass")
    m.box("Pelvis", -2, 29, 5, 1, 31, 6, "strap")
    m.put("Pelvis", (-1, 30, 6), "brass")
    for x in (-6, 4):
        m.put("Pelvis", (x, 30, 4), "brass")
    for z in (-3, 0, 3):
        m.put("Pelvis", (7, 30, z), "brass")
        m.put("Pelvis", (-8, 30, z), "brass")
    # Plates over the hips; the left one is longer.
    for x, low in ((7, 20), (-8, 23)):
        m.box("Pelvis", x, low, -3, x + 1, 29, 4, "steel")
        m.box("Pelvis", x + (1 if x > 0 else -1), low + 4, -3, x + (2 if x > 0 else 0), low + 5, 4, "rim")
        m.box("Pelvis", x, low, -3, x + 1, low + 1, 4, "rim")
        for z in (-2, 2):
            m.put("Pelvis", (x + (1 if x > 0 else -1), low + 7, z), "brass")
    luck = random.Random(5)
    for bone, z in (("Cloth_F", 4), ("Cloth_B", -5)):
        for x in range(-5, 5):
            low = 16 + abs(x + 0.5) * 0.7 + luck.choice((-3, 0, 1, 3, 4))
            for y in range(int(low), 30):
                m.put(bone, (x, y, z), "cloth")
    m.box("Cloth_F", -3, 21, 5, 2, 29, 6, "steel")
    m.box("Cloth_F", -3, 21, 5, 2, 22, 6, "rim")
    m.box("Cloth_F", 2, 19, 5, 4, 29, 6, "leather")
    m.put("Cloth_F", (2, 20, 6), "brass")


def arm(m, name, s):
    c = int(s * WIDE)
    upper, lower, hand = f"Arm_{name}", f"Forearm_{name}", f"Hand_{name}_Socket"

    def box(bone, x0, y0, z0, x1, y1, z1, paint):
        """X is told from the middle of the limb outwards."""
        a, b = (c + x0, c + x1) if s > 0 else (c - x1, c - x0)
        m.box(bone, a, y0, z0, b, y1, z1, paint)
    box(upper, -2, 43, -2, 2, 47, 2, "joint")
    box(upper, -1, 36, -1, 1, 44, 1, "bone")
    box(upper, -2, 34, -2, 2, 37, 1, "joint")
    box(lower, -1, 33, -1, 1, 35, 1, "joint")
    box(lower, -2, 26, -1, -1, 34, 1, "bone")
    box(lower, 1, 26, -1, 2, 34, 1, "bone")
    box(lower, -1, 26, -1, 1, 28, 1, "joint")
    # A bracer: plates outside and before, straps round the rest.
    box(lower, 2, 26, -2, 3, 33, 2, "steel")
    box(lower, -1, 27, 1, 3, 33, 2, "steel")
    box(lower, 2, 33, -2, 3, 34, 3, "rim")
    box(lower, 2, 26, -2, 3, 27, 3, "rim")
    for y in (28, 31):
        box(lower, -3, y, -2, 3, y + 1, -1, "leather")
        box(lower, -3, y, -2, -2, y + 1, 2, "leather")
    box(lower, 3, 29, 0, 4, 30, 1, "brass")
    # A fist round a handle that points ahead.
    box(hand, -2, 23, -2, 2, 26, 2, "joint")
    for z in (-2, 0):
        box(hand, -2, 21, z, 2, 23, z + 1, "bone")
    box(hand, -2, 21, 1, 2, 23, 2, "bone")
    box(hand, -3, 22, 0, -2, 25, 2, "bone")
    if name == "L":
        box(hand, 2, 23, -2, 3, 26, 2, "steel")


def pauldron(m):
    """Three rusty plates on the left shoulder, a ridge towards the neck, rivets and a rag below."""
    m.box("Arm_L", 6, 47, -4, 13, 49, 4, "steel")
    m.box("Arm_L", 5, 47, -5, 6, 52, 5, "rim")
    m.box("Arm_L", 6, 49, -3, 11, 50, 3, "steel")
    m.box("Arm_L", 12, 44, -5, 14, 48, 5, "steel")
    m.box("Arm_L", 11, 43, -5, 15, 44, 5, "rim")
    m.box("Arm_L", 11, 44, -4, 12, 47, 4, None)
    m.box("Arm_L", 13, 40, -4, 15, 43, 4, "steel")
    m.box("Arm_L", 13, 39, -4, 16, 40, 4, "rim")
    for z in (-5, 4):
        m.box("Arm_L", 6, 44, z, 12, 47, z + 1, "steel")
        m.box("Arm_L", 6, 43, z, 12, 44, z + 1, "rim")
    for c in ((8, 50, 0), (8, 45, 5), (8, 45, -6), (14, 46, -3), (14, 46, 2), (15, 41, 0)):
        m.put("Arm_L", c, "brass")
    for z, low in ((-3, 37), (-2, 35), (-1, 38), (0, 36), (1, 34), (2, 37), (3, 39)):
        for y in range(low, 42):
            m.put("Arm_L", (12, y, z), "cloth")


def leg(m, name, s):
    c = int(s * STANCE)
    upper, lower, foot = f"Leg_{name}", f"Shin_{name}", f"Foot_{name}"
    m.box(upper, c - 2, 27, -2, c + 2, 30, 2, "joint")
    m.box(upper, c - 1, 18, -1, c + 1, 28, 1, "bone")
    m.box(upper, c - 2, 16, -2, c + 2, 19, 2, "joint")
    m.box(lower, c - 2, 14, -2, c + 2, 16, 2, "joint")
    m.box(lower, c - 1, 3, -1, c + 1, 14, 1, "bone")
    m.box(lower, c - 2, 3, -1, c - 1, 12, 0, "joint")
    # A greave: shin, knee plate and the strap behind.
    m.box(lower, c - 2, 4, 1, c + 2, 14, 2, "steel")
    m.box(lower, c - 1, 5, 2, c + 1, 13, 3, "steel")
    m.box(lower, c - 3, 4, 1, c - 2, 12, 2, "rim")
    m.box(lower, c + 2, 4, 1, c + 3, 12, 2, "rim")
    m.box(lower, c - 3, 13, 1, c + 3, 17, 3, "steel")
    m.box(lower, c - 3, 16, 2, c + 3, 17, 4, "rim")
    m.box(lower, c - 3, 4, 1, c + 3, 5, 3, "rim")
    m.put(lower, (c, 15, 3), "brass")
    for y in (6, 10):
        m.box(lower, c - 3, y, -2, c + 3, y + 1, -1, "leather")
        for x in (c - 3, c + 2):
            m.box(lower, x, y, -2, x + 1, y + 1, 1, "leather")
    # The foot: heel, arch and toes.
    m.box(foot, c - 2, 0, -3, c + 2, 3, 1, "joint")
    m.box(foot, c - 2, 0, 1, c + 2, 2, 5, "bone")
    m.box(foot, c - 1, 2, 1, c + 1, 3, 3, "bone")
    for i, x in enumerate((c - 2, c, c + 2) if s > 0 else (c - 3, c - 1, c + 1)):
        m.box(foot, x, 0, 5, x + 1, 1, 8 - (i == (2 if s > 0 else 0)), "bone")


def body():
    m = Model("SkeletonWarrior", PAINTS, 128)
    skull(m)
    chest(m)
    pelvis(m)
    for name, s in (("L", 1), ("R", -1)):
        arm(m, name, s)
        leg(m, name, s)
    pauldron(m)
    return m


def sword():
    """Held at the nought; the blade points ahead, its edges up and down. Notched and rusty."""
    m = Model("RustySword", PAINTS, 64)
    m.box("Sword", -1, -1, -5, 1, 1, 3, "leather")
    for z in (-4, -2, 0, 2):
        m.box("Sword", -1, -1, z, 1, 1, z + 1, "strap")
    m.box("Sword", -2, -2, -7, 2, 2, -5, "brass")
    m.box("Sword", -1, -6, 3, 1, 6, 5, "brass")
    m.box("Sword", -2, -2, 3, 2, 2, 5, "brass")
    for y in (-7, 5):
        m.box("Sword", -1, y, 3, 1, y + 2, 6, "brass")
    m.put("Sword", (1, 0, 5), "gem")
    m.put("Sword", (-2, 0, 5), "gem")
    notches = {(1, 13), (1, 14), (-1, 20), (1, 25), (1, 26), (-1, 31), (-1, 9), (1, 19)}
    for z in range(5, 39):
        half = 3 if z < 20 else 2 if z < 36 else 1
        for y in range(-half, half):
            edge = y in (-half, half - 1)
            if edge and ((1 if y > 0 else -1), z) in notches:
                continue
            m.put("Sword", (-1, y, z), "edge" if edge else "blade")
            if not edge:
                m.put("Sword", (0, y, z), "blade")
    return m


# ------------------------------------------------------------------------------------------------- movements
def mix(a, b, t):
    if isinstance(a, dict):
        return {k: mix(a[k], b[k], t) for k in a}
    if isinstance(a, (tuple, list)):
        return tuple(mix(x, y, t) for x, y in zip(a, b))
    return a + (b - a) * t


EASE = {
    "soft": lambda t: t * t * (3 - 2 * t),
    "fall": lambda t: t ** 2.2,             # slow, then faster and faster: a blow
    "land": lambda t: 1 - (1 - t) ** 2.4,   # fast, then it settles
    "line": lambda t: t,
}

# Where everything is when it stands ready. Places in voxels, turns in degrees. Hands are told from between the
# shoulders, in the frame of the chest; a blade is the way it points: (left, up, ahead).
READY = dict(
    pelvis=(0, -2.5, 0), hips=(4, 18, 0), chest=(8, 12, 0), head=(2, -24, 0), jaw=(4, 0, 0),
    foot_l=(5.5, 0, 7), turn_l=(0, 8, 0), foot_r=(-6, 0, -7), turn_r=(0, -38, 0),
    hand_r=(-14, -15, 6), blade=(-0.45, -0.12, 1.0), hand_l=(13, -14, 7), palm_l=(-0.3, -0.5, 1.0),
    elbow_r=(-1, -0.4, -0.8), elbow_l=(1, -0.5, -0.8), cloth=(0, 0, 0), both=(0,), root=(0, 0, 0), fall=(0, 0, 0))


def pose(base=None, **other):
    made = dict(base or READY)
    for k, v in other.items():
        assert k in made, k
        made[k] = v
    return made


NECK = Vector((0, SHOULDER, 0))
PLACES = {bone: Vector(at) for bone, at, _ in BONES}


def solve(p):
    """Turns of all bones in the frame of the whole figure, and how far the pelvis is moved."""
    turns, places = {}, {}
    fallen = turn(*p["fall"])
    turns["Root"] = Quaternion()
    hips = fallen @ turn(*p["hips"])
    chest = fallen @ turn(*p["chest"])
    turns["Pelvis"], turns["Spine"] = hips, chest
    turns["Head"] = chest @ turn(*p["head"])
    turns["Jaw"] = turns["Head"] @ turn(p["jaw"][0])
    shift = Vector(p["pelvis"]) + Vector(p["root"])
    places["Pelvis"] = shift
    # Where a joint comes: bone after bone from the pelvis.
    seat = PLACES["Pelvis"] + shift
    waist = seat + hips @ (PLACES["Spine"] - PLACES["Pelvis"])
    between = waist + chest @ (NECK - PLACES["Spine"])
    for name, s in (("R", -1), ("L", 1)):
        low = name.lower()
        hip = seat + hips @ (PLACES[f"Leg_{name}"] - PLACES["Pelvis"])
        foot = turn(*p[f"turn_{low}"])
        flat = Vector(p[f"foot_{low}"]) + Vector(p["root"])
        # The ankle stands over the sole, which turns about the ball of the foot when the heel goes up.
        ball = Vector((0, 0, 4))
        ankle = flat + ball + foot @ (Vector((0, ANKLE, 0)) - ball)
        knee = foot @ Vector((0, 0, 1))
        knee.y = 0.25
        a, b, end = limb(hip, ankle, HIP - KNEE, KNEE - ANKLE, hips @ Vector((s * 0.15, 0, 0.5)) + knee)
        turns[f"Leg_{name}"], turns[f"Shin_{name}"], turns[f"Foot_{name}"] = a, b, foot
        shoulder = between + chest @ Vector((s * WIDE, 0, 0))
        hand = between + chest @ Vector(p[f"hand_{low}"])
        ahead = chest @ Vector(p["blade"] if name == "R" else p["palm_l"])
        if name == "R":
            grip, way = hand, ahead.normalized()
        elif p["both"][0] > 0:
            # The left hand comes to the end of the same handle.
            hand = hand.lerp(grip - way * 4.5, p["both"][0])
            ahead = ahead.normalized().lerp(way, p["both"][0])
        a, b, end = limb(shoulder, hand, SHOULDER - ELBOW, ELBOW - GRIP, chest @ Vector(p[f"elbow_{low}"]), -1)
        turns[f"Arm_{name}"], turns[f"Forearm_{name}"] = a, b
        turns[f"Hand_{name}_Socket"] = frame_of(ahead, b @ Vector((0, 1, 0)))
    for bone in ("Cloth_F", "Cloth_B"):
        # Cloth hangs down, whatever the hips do, but not through the legs.
        level = Quaternion((0, 1, 0), math.radians(p["hips"][1]))
        legs = [turns["Leg_L"], turns["Leg_R"]]
        ways = [(level.inverted() @ (q @ Vector((0, -1, 0)))) for q in legs]
        swing = [math.degrees(math.atan2(w.z, max(0.2, -w.y))) for w in ways]
        push = max(0, max(swing)) * 0.8 if bone == "Cloth_F" else min(0, min(swing)) * 0.6
        hang = fallen @ level @ turn(-push - (p["cloth"][0] if bone == "Cloth_F" else -p["cloth"][0]))
        # Lying down it stays on the hips instead (the second number).
        turns[bone] = hang.slerp(hips, p["cloth"][1])
    return turns, places


def track(keys, frame):
    """Keys are (frame, pose, how it goes there)."""
    for (a, p, _), (b, q, how) in zip(keys, keys[1:]):
        if frame <= b:
            return mix(p, q, EASE[how](max(0, frame - a) / (b - a)))
    return keys[-1][1]


def idle():
    low = pose(pelvis=(0.5, -3.3, 0), chest=(10, 12, 0), hand_r=(-14, -15.8, 6), hand_l=(13, -14.8, 7), blade=(-0.45, -0.18, 1.0), jaw=(8, 0, 0))
    return 48, lambda f: mix(READY, low, 0.5 - 0.5 * math.cos(f / 48 * 2 * math.pi)) | {"head": (2 + 2 * math.sin(f / 48 * 2 * math.pi), -24 + 3 * math.sin(f / 48 * 2 * math.pi), 2 * math.cos(f / 48 * 2 * math.pi))}


def steps(frames, ahead, aside, high, base, sway):
    """Feet go round on the ground: half of the time standing and moving back, half of it swinging on."""
    def at(f):
        t = f / frames
        p = dict(base)
        for low, s, off in (("l", 1, 0.0), ("r", -1, 0.5)):
            u = (t + off) % 1.0
            if u < 0.55:
                k, lift = 1 - 2 * u / 0.55, 0.0
                pitch = -8 * max(0, 1 - u / 0.1) + 22 * max(0, (u - 0.42) / 0.13)
            else:
                v = (u - 0.55) / 0.45
                k, lift = -math.cos(v * math.pi), math.sin(v * math.pi)
                pitch = 22 * (1 - v) * (1 - v) - 8 * v
            stand = (s * (STANCE + 1.0), 0, 0)
            p[f"foot_{low}"] = (stand[0] + aside * k, high * lift, ahead * k - 1)
            p[f"turn_{low}"] = (pitch * (1 if ahead > 0 else 0.3), s * 10, 0)
        wave, twice = math.sin(t * 2 * math.pi), math.cos(t * 4 * math.pi)
        x, y, z = p["pelvis"]
        p["pelvis"] = (x - 0.8 * wave * (ahead != 0), y + 0.7 * twice, z)
        hips, chest = p["hips"], p["chest"]
        p["hips"] = (hips[0], hips[1] - sway * math.cos(t * 2 * math.pi), hips[2] + 2 * wave)
        p["chest"] = (chest[0] + 1.5 * twice, chest[1] + sway * 0.8 * math.cos(t * 2 * math.pi), chest[2] - 2 * wave)
        p["hand_r"] = (p["hand_r"][0], p["hand_r"][1] + 0.6 * twice, p["hand_r"][2] - 1.5 * math.cos(t * 2 * math.pi) * (ahead > 0))
        p["hand_l"] = (p["hand_l"][0], p["hand_l"][1] + 0.6 * twice, p["hand_l"][2] + 2.5 * math.cos(t * 2 * math.pi) * (ahead > 0))
        p["cloth"] = (5 + 4 * twice if ahead > 0 else 2 * twice, 0, 0)
        return p
    return frames, at


def walk():
    return steps(24, 11.0, 0, 3.5, pose(hips=(6, 0, 0), chest=(13, 0, 0), head=(-8, 0, 0), pelvis=(0, -2.4, 0), hand_r=(-14, -15, 4), blade=(-0.4, -0.05, 1.0), hand_l=(12, -14, 5)), 8)


def strafe(way):
    return steps(24, 0, 4.5 * way, 2.0, pose(pelvis=(0, -3, 0), hips=(5, 6, 0), chest=(9, 8, 0), head=(0, -14, 0)), 2)


def back():
    return steps(24, -5.0, 0, 2.0, pose(pelvis=(0, -3, -1), hips=(2, 8, 0), chest=(5, 10, 0), head=(0, -18, 0)), 4)


# How long a blow is drawn back and how long it takes to recover, in frames. Duels.Strokes has the same numbers in seconds.
SLASH, BACKHAND, HEAVY = (14, 16), (12, 22), (26, 28)


def slash():
    """Quick: the blade goes far out to the right and comes across the body."""
    wind, rest = SLASH
    drawn = pose(pelvis=(-1.5, -4, -2), hips=(4, -18, 0), chest=(-4, -40, 6), head=(8, 38, -4), jaw=(14, 0, 0),
                 hand_r=(-17, 7, 3), blade=(-0.75, 1.0, 0.25), hand_l=(8, -10, 12), elbow_r=(-0.8, -0.8, -0.3), cloth=(6, 0, 0))
    met = pose(pelvis=(1, -5.5, 5), hips=(8, 26, 0), chest=(20, 26, -4), head=(-4, -28, 4), jaw=(22, 0, 0),
               foot_r=(-6, 0, -5), turn_r=(18, -20, 0), foot_l=(5.5, 0, 12),
               hand_r=(-3, -7, 17), blade=(0.15, -0.02, 1.0), hand_l=(14, -10, -2), cloth=(-14, 0, 0))
    gone = pose(met, pelvis=(2, -6, 5.5), chest=(20, 52, -6), head=(-2, -46, 4), hand_r=(7, -10, 13), blade=(1.0, -0.28, 0.1), elbow_r=(-1, 0.2, 0.2), cloth=(-8, 0, 0))
    step = pose(mix(READY, gone, 0.35))
    return wind + rest, [(0, READY, "soft"), (wind - 6, drawn, "soft"), (wind - 3, mix(drawn, met, 0.03), "line"), (wind, met, "fall"),
                         (wind + 3, gone, "land"), (wind + 8, mix(gone, READY, 0.08), "soft"), (wind + rest - 4, step, "soft"), (wind + rest, READY, "soft")]


def backhand():
    """Follows on a slash from where it ended: back across from the left, a little slower to recover."""
    wind, rest = BACKHAND
    drawn = pose(pelvis=(2, -4.5, 1), hips=(8, 30, 0), chest=(10, 56, -6), head=(0, -50, 4), jaw=(14, 0, 0), foot_l=(5.5, 0, 10),
                 hand_r=(9, -3, 8), blade=(0.75, 0.72, -0.65), hand_l=(12, -9, 2), elbow_r=(-0.9, 0.1, 0.4), cloth=(4, 0, 0))
    met = pose(pelvis=(-1, -5.5, 6), hips=(8, -4, 0), chest=(18, -8, 4), head=(-4, 6, 0), jaw=(22, 0, 0), foot_l=(5.5, 0, 9), foot_r=(-6, 0, 2), turn_r=(0, -20, 0),
               hand_r=(-3, -6, 17), blade=(-0.1, 0.02, 1.0), hand_l=(14, -8, -4), elbow_r=(-1, -0.3, 0), cloth=(-12, 0, 0))
    gone = pose(met, chest=(16, -46, 8), head=(-2, 40, -4), hand_r=(-17, -6, 5), blade=(-1.0, -0.1, 0.15), elbow_r=(-0.6, -0.5, -0.8), cloth=(-6, 0, 0))
    return wind + rest, [(0, mix(READY, drawn, 0.15), "soft"), (wind - 5, drawn, "soft"), (wind - 3, mix(drawn, met, 0.03), "line"), (wind, met, "fall"),
                         (wind + 3, gone, "land"), (wind + 11, mix(gone, READY, 0.10), "soft"), (wind + rest, READY, "soft")]


def heavy():
    """Slow: both hands lift the blade over the head, it hangs there for a moment, and falls."""
    wind, rest = HEAVY
    lift = pose(pelvis=(0, -1.5, -2), hips=(0, 0, 0), chest=(-8, -4, 0), head=(12, 2, 0), jaw=(10, 0, 0), both=(1,),
                hand_r=(-3, 8, 9), blade=(0.0, 1.0, 0.1), elbow_r=(-1, 0.1, 0.3), elbow_l=(1, 0.1, 0.3), cloth=(4, 0, 0))
    top = pose(lift, pelvis=(0, -0.8, -3), chest=(-17, -4, 0), head=(20, 2, 0), jaw=(26, 0, 0), hand_r=(-3, 19, 4), blade=(-0.12, 1.0, -0.25),
               foot_l=(5.5, 1.5, 6), turn_l=(-14, 8, 0), cloth=(9, 0, 0))
    met = pose(pelvis=(0, -8, 7), hips=(20, 4, 0), chest=(38, 2, 0), head=(-24, -2, 0), jaw=(28, 0, 0), both=(1,), foot_l=(5.5, 0, 13), foot_r=(-6, 0, -7), turn_r=(28, -16, 0),
               hand_r=(-2, -5, 17), blade=(0.0, 0.22, 1.0), elbow_r=(-1, -0.2, 0.1), elbow_l=(1, -0.2, 0.1), cloth=(-16, 0, 0))
    stuck = pose(met, pelvis=(0, -10, 7), chest=(50, 2, 0), head=(-34, -2, 0), hand_r=(-2, -14, 14), blade=(0.0, 0.0, 1.0), cloth=(-6, 0, 0))
    return wind + rest, [(0, READY, "soft"), (9, lift, "soft"), (15, top, "soft"), (wind - 3, pose(top, pelvis=(0, -1.2, -3.4), chest=(-20, -4, 0)), "line"), (wind, met, "fall"),
                         (wind + 3, stuck, "land"), (wind + 13, pose(stuck, chest=(47, 2, 0)), "line"), (wind + rest, READY, "soft")]


def hit():
    """A heavy blow has shaken it: short."""
    back = pose(pelvis=(0, -3, -4), hips=(-8, 18, 0), chest=(-20, 26, 8), head=(-22, -10, -14), jaw=(30, 0, 0), foot_r=(-6, 0, -10),
                hand_r=(-15, -6, 6), blade=(-0.6, 0.5, 0.8), hand_l=(15, -4, 6), cloth=(-16, 0, 0))
    return 14, [(0, READY, "soft"), (3, back, "land"), (7, mix(back, READY, 0.15), "soft"), (14, READY, "soft")]


def stagger():
    """Its blow was pushed aside: the sword arm flies up and away, it stumbles, hangs open, and comes to itself."""
    flung = pose(pelvis=(0, -3, -6), hips=(-10, -14, 0), chest=(-26, -38, 12), head=(-24, 16, -16), jaw=(34, 0, 0), foot_l=(5.5, 3, 2), turn_l=(-18, 8, 0), foot_r=(-6, 0, -11),
                 hand_r=(-17, 7, -4), blade=(-1.0, 0.7, 0.2), hand_l=(17, 2, 6), elbow_r=(-0.3, -1, 0), elbow_l=(0.3, -1, 0), cloth=(-20, 0, 0))
    open_ = pose(pelvis=(0, -8, -7), hips=(10, -6, 0), chest=(30, -10, 6), head=(26, 8, 12), jaw=(26, 0, 0), foot_l=(6, 0, 0), foot_r=(-6, 0, -12), turn_r=(20, -24, 0),
                 hand_r=(-15, -19, 3), blade=(-0.5, -0.45, 0.8), hand_l=(13, -18, 6), elbow_r=(-1, 0, -0.5), elbow_l=(1, 0, -0.5), cloth=(6, 0, 0))

    def sway(k):
        p = dict(open_)
        p["pelvis"] = (1.5 * k, -8.3 + 0.5 * abs(k), -7)
        p["chest"] = (30 + 2 * k, -10 + 5 * k, 6 + 5 * k)
        p["head"] = (26 - 4 * k, 8 - 10 * k, 12 - 16 * k)
        return p
    return 48, [(0, READY, "soft"), (4, flung, "land"), (8, mix(flung, open_, 0.15), "soft"), (16, open_, "soft"), (23, sway(1), "soft"), (31, sway(-1), "soft"), (38, sway(0.4), "soft"), (48, READY, "soft")]


def die():
    """The knees give way, it falls on its back and stays there; the embers go out in the game."""
    reel = pose(pelvis=(0, -4, -3), hips=(-8, 10, 0), chest=(-18, 10, 8), head=(-28, -6, -14), jaw=(32, 0, 0), hand_r=(-15, -4, 7), blade=(-0.6, 0.6, 0.7), hand_l=(15, -2, 7), cloth=(-12, 0, 0))
    knees = pose(pelvis=(0, -14, -5), hips=(-16, 6, 0), chest=(-24, 6, 4), head=(-20, 0, 10), jaw=(24, 0, 0), foot_l=(6, 0, 5), foot_r=(-6, 0, 0), turn_r=(0, -14, 0),
                 hand_r=(-15, -13, 4), blade=(-0.6, -0.2, 0.9), hand_l=(15, -12, 4), cloth=(-20, 1, 0))
    # On the back: what was behind is below. The pelvis lies on the ground.
    down = pose(pelvis=(0, -24.5, -14), hips=(-88, 4, 0), chest=(-88, 4, 0), head=(4, 24, 6), jaw=(24, 0, 0), foot_l=(8, 0, 9), turn_l=(0, 20, 0), foot_r=(-7, 6, 13), turn_r=(-66, -24, 0),
                hand_r=(-19, -7, 0), blade=(-0.8, 0.5, 0.0), hand_l=(19, -4, -1), elbow_r=(-0.4, -1, 0), elbow_l=(0.4, -1, 0), cloth=(0, 1, 0))
    bounce = pose(down, pelvis=(0, -23.0, -14), chest=(-80, 4, 0), head=(20, 20, 6), hand_l=(18, -4, 2))
    return 34, [(0, READY, "soft"), (4, reel, "land"), (12, knees, "fall"), (16, pose(mix(knees, down, 0.3), pelvis=(0, -13.5, -9)), "line"), (20, down, "line"), (23, bounce, "land"), (27, down, "fall"), (34, down, "line")]


CLIPS = dict(Idle=idle, Walk=walk, Walk_Back=back, Strafe_L=lambda: strafe(1), Strafe_R=lambda: strafe(-1), Attack_1=slash, Attack_2=backhand, Attack_3=heavy, Hit=hit, Stagger=stagger, Die=die)
LOOPS = {"Idle", "Walk", "Walk_Back", "Strafe_L", "Strafe_R"}


def animate(rig):
    rig.thing.animation_data_create()
    lengths = {}
    for name, make in CLIPS.items():
        action = bpy.data.actions.new(name)
        action.use_fake_user = True
        rig.thing.animation_data.action = action
        length, how = make()
        at = how if callable(how) else (lambda f, keys=how: track(keys, f))
        for frame in range(length + 1):
            turns, places = solve(at(0 if name in LOOPS and frame == length else frame))
            rig.key(turns, places, frame)
        for curve in action.fcurves:
            for point in curve.keyframe_points:
                point.interpolation = "LINEAR"
        action.use_frame_range = True
        action.frame_start, action.frame_end = 0, length
        lengths[name] = length
    return lengths


def check_movements(rig, thing, lengths):
    """Nobody sinks into the ground or floats over it."""
    view, wrong = bpy.context.evaluated_depsgraph_get, []
    for name, length in lengths.items():
        rig.thing.animation_data.action = bpy.data.actions[name]
        for frame in range(0, length + 1, 2):
            bpy.context.scene.frame_set(frame)
            body = thing.evaluated_get(view())
            low, worst = min(((body.matrix_world @ v.co).z, v.index) for v in body.data.vertices)
            bone = thing.vertex_groups[thing.data.vertices[worst].groups[0].group].name
            if not -0.07 < low < 0.07:
                wrong.append(f"{name} {frame}: the lowest corner is {low:.3f} m, {bone}")
    print("\n".join(wrong))
    assert DRAFT or not wrong


# ------------------------------------------------------------------------------------------------- pictures and files
def light():
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 12 if DRAFT else 48
    scene.cycles.use_denoising = False
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.20, 0.22, 0.27, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    scene.world = world
    for at, power, colour in (((2.5, -3.5, 4), 260, (1, 0.93, 0.82)), ((-3.5, -1.5, 2), 90, (0.6, 0.72, 1)), ((1, 4, 3), 160, (1, 0.7, 0.45))):
        lamp = bpy.data.objects.new("Lamp", bpy.data.lights.new("Lamp", "AREA"))
        lamp.data.energy, lamp.data.color, lamp.data.size = power, colour, 1.5
        lamp.location = at
        lamp.rotation_euler = (Vector((0, 0, 1)) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(lamp)
    ground = bpy.data.meshes.new("Ground")
    ground.from_pydata([(-200, -200, 0), (200, -200, 0), (200, 200, 0), (-200, 200, 0)], [], [(0, 1, 2, 3)])
    floor = bpy.data.objects.new("Ground", ground)
    paint = bpy.data.materials.new("Ground")
    paint.use_nodes = True
    paint.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.07, 0.07, 0.08, 1)
    ground.materials.append(paint)
    scene.collection.objects.link(floor)
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    return [floor, camera]


def shoot(path, at, target, size, lens=50):
    scene = bpy.context.scene
    camera = scene.camera
    camera.location = at
    camera.rotation_euler = (Vector(target) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
    camera.data.lens = lens
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def export(things, path, moves):
    bpy.ops.object.select_all(action="DESELECT")
    for thing in things:
        thing.select_set(True)
    bpy.context.view_layer.objects.active = things[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", add_leaf_bones=False, mesh_smooth_type="FACE", use_armature_deform_only=False, bake_anim=moves,
                             bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode="STRIP")


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS
    rig = Rig("SkeletonRig", BONES)
    warrior, blade = body(), sword()
    warrior.build(bones=True)
    blade.build()
    print(f"picture used: {warrior.used:.0%} and {blade.used:.0%}; triangles {warrior.triangles} and {blade.triangles}")
    for model in (warrior, blade):
        model.save(ART)
    warrior.check(4500, (-0.6, -0.4, 0), (0.6, 0.4, 2.05))
    blade.check(600, (-0.2, -1.3, -0.3), (0.2, 0.3, 0.3))
    rig.wear(warrior)
    from voxel_beast import from_afar
    far = from_afar(warrior, (2, 1))
    far.save(ART)
    far.thing.hide_render = True
    rig.wear(far)
    print(f"from afar: {far.triangles} triangles")
    lengths = animate(rig)
    check_movements(rig, warrior.thing, lengths)
    if not DRAFT or "--export" in sys.argv:
        bpy.context.scene.frame_set(0)
        export([blade.thing], os.path.join(ART, "RustySword.fbx"), False)
        export([rig.thing, warrior.thing, far.thing], os.path.join(ART, "SkeletonWarrior.fbx"), True)
    # Only for the pictures: the sword in the hand.
    blade.thing.parent = rig.thing
    blade.thing.parent_type = "BONE"
    blade.thing.parent_bone = "Hand_R_Socket"
    bpy.context.view_layer.update()
    hold = blade.thing.constraints.new("COPY_TRANSFORMS")
    hold.target, hold.subtarget = rig.thing, "Hand_R_Socket"
    # A bone has its length along Y; the sword was made in the frame of the world.
    fit = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, -1, 0, 0), (0, 0, 0, 1)))
    blade.thing.data.transform(fit)
    light()
    return rig, lengths


if __name__ == "__main__":
    rig, lengths = main()
    scene = bpy.context.scene

    def show(name, frame):
        rig.thing.animation_data.action = bpy.data.actions[name]
        scene.frame_set(frame)
    if DRAFT:
        wanted = [a.split("=", 1)[1] for a in sys.argv if a.startswith("--show=")]
        for item in wanted:
            name, frame, view = item.split(":")
            show(name, int(frame))
            at = {"f": (1.5, -4.2, 1.7), "r": (-4.4, -0.6, 1.3), "b": (-1.2, 4.2, 1.7), "l": (4.4, -0.6, 1.3)}[view]
            shoot(f"{ART}/{name}_{frame:0>2}_{view}.png", at, (0, 0, 0.95), (360, 440), 58)
    else:
        show("Idle", 0)
        shoot(os.path.join(PREVIEWS, "preview_skeleton_warrior.png"), (0.9, -4.3, 1.6), (-0.12, 0, 0.98), (900, 1100), 55)
        poses = [("Walk", 0), ("Attack_1", 9), ("Attack_1", 14), ("Attack_1", 18), ("Attack_2", 7), ("Attack_2", 12),
                 ("Attack_3", 22), ("Attack_3", 26), ("Attack_3", 32), ("Stagger", 4), ("Stagger", 16), ("Die", 34)]
        wide, high, across = 420, 480, 6
        sheet = np.zeros((high * 2, wide * across, 4), np.float32)
        for i, (name, frame) in enumerate(poses):
            show(name, frame)
            path = os.path.join(bpy.app.tempdir, f"{i}.png")
            shoot(path, (1.5, -4.6, 1.7), (0, 0, 1.05), (wide, high), 52)
            shot = bpy.data.images.load(path)
            x, y = i % across * wide, (1 - i // across) * high
            sheet[y:y + high, x:x + wide] = np.array(shot.pixels[:], np.float32).reshape(high, wide, 4)
        picture = bpy.data.images.new("Poses", wide * across, high * 2)
        picture.pixels.foreach_set(sheet.ravel())
        picture.filepath_raw, picture.file_format = os.path.join(PREVIEWS, "preview_skeleton_warrior_poses.png"), "PNG"
        picture.save()
