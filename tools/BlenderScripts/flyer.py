"""The flyer, a great bat: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/flyer.py [-- --draft --show=Idle:0:q,Dive:0:l]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from voxel_beast import DRAFT, SIDES, Beast, Coat, Fur, blend, mirrored, mix, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402
from winged import pair, poses, ready, solver, wave  # noqa: E402

BACK, FLANK, PALE, SKIN = (0.12, 0.075, 0.15), (0.27, 0.17, 0.31), (0.60, 0.47, 0.52), (0.50, 0.17, 0.25)
PAINTS = Coat({
    "dark": ((0.06, 0.04, 0.075), 0.10, 1),
    "bone": ((0.19, 0.11, 0.19), 0.10, 1),
    "skin": ((0.50, 0.17, 0.25), 0.12, 1),
    "ear": ((0.64, 0.30, 0.36), 0.10, 1),
    "nose": ((0.42, 0.16, 0.20), 0.08, 1),
    "gum": ((0.33, 0.06, 0.09), 0.12, 1),
    "teeth": ((0.95, 0.90, 0.80), 0.04, 1),
    "claw": ((0.80, 0.70, 0.56), 0.06, 0.75),
    "amber": ((1.0, 0.62, 0.06), 0.0, 0),
    "spark": ((1.0, 0.93, 0.58), 0.0, 0),
}, 41)

Y = 12
BONES = [("Root", (0, 0, 0), None), ("Body", (0, Y, 0), "Root"), ("Head", (0, Y + 1, 5), "Body"), ("Jaw", (0, Y - 3, 8), "Head"), ("Tail", (0, Y - 1, -8), "Body"),
         ("Head_Socket", (0, Y + 9, 8), "Head"), ("Mouth_Socket", (0, Y - 3, 15), "Head"), ("Hit_Socket", (0, Y - 4, 16), "Head")]
BONES += pair("Ear", (5, Y + 7, 9), "Head") + pair("Wing", (6, Y + 3, 2), "Body") + pair("Tip", (18, Y + 3, 2), "Wing_") + pair("Foot", (3, Y - 6, -3), "Body")


def coat(c, up, t, luck):
    u = up + 0.25 * (luck - 0.5)
    base = blend(PALE, FLANK, (u - 0.18) / 0.25) if u < 0.5 else blend(FLANK, BACK, (u - 0.5) / 0.35)
    return blend(base, PALE, 0.28) if t > 0.75 else base


def body(m):
    trunk(m, "Body", [(-9, Y, 4, 4), (-6, Y, 7, 6.5), (0, Y, 8, 7.5), (4, Y + 0.5, 8, 7.5), (6, Y + 1, 6, 6)], coat, Fur(5, 6, 1.2, 0, 3))
    # A ruff of pale wool under the chin.
    for i, (y0, y1, z) in enumerate(((Y - 5, Y + 1, 7), (Y - 7, Y - 3, 6))):
        for k in range(3):
            half = 6 - k - i
            m.box("Body", -half, y0 - k, z + 1 - k, half, y1 - k, z + 2 - k, blend(PALE, (0.78, 0.66, 0.66), 0.5 - 0.2 * k))
    m.box("Tail", -1, Y - 2, -14, 1, Y, -7, "bone")
    for k, half in enumerate((3, 4, 3, 2)):
        m.box("Tail", -half, Y - 1, -14 - k, half, Y, -13 - k, "skin")
    for name, s in SIDES:
        c = 3 * s
        m.box(f"Foot_{name}", c - 1, Y - 9, -4, c + 1, Y - 5, -2, "bone")
        for x in (-2, 0):
            m.box(f"Foot_{name}", c + x + (s > 0), Y - 10, -4, c + x + 1 + (s > 0), Y - 8, -1, "claw")


def head(m):
    def face(c, up, t, luck):
        x, y, z = c
        if y > Y + 5 or (abs(x + 0.5) < 2 and y > Y + 1):
            return blend(BACK, FLANK, 0.35)
        return blend(FLANK, PALE, 0.55 * PAINTS.rough(c, 3.0) + (0.25 if y < Y else 0))
    trunk(m, "Head", [(4, Y + 2, 7, 6), (6, Y + 2, 8.5, 7), (10, Y + 2, 8.5, 7), (13, Y + 1.5, 7, 6), (14, Y + 1.5, 6, 5)], face, None, power=3.4)
    # Tufts on the cheeks, and a parting between the ears.
    for k in range(3):
        mirrored(m, "Head", 7, Y - 3 - k, 11 - 2 * k, 10 + (k == 1), Y + 2 - k, 13 - 2 * k, blend(FLANK, PALE, 0.35 + 0.2 * k))
    m.box("Head", -2, Y + 8, 6, 2, Y + 11, 11, blend(BACK, FLANK, 0.5))
    m.box("Head", -1, Y + 11, 5, 1, Y + 12, 9, blend(FLANK, PALE, 0.5))
    # Eyes that see in the dark: great, round and bright.
    mirrored(m, "Head", 1, Y, 13, 8, Y + 7, 15, "dark")
    mirrored(m, "Head", 2, Y, 14, 7, Y + 6, 16, "amber")
    for s in (0, 1):
        for x0, x1, y0, y1, paint in ((4, 6, Y + 1, Y + 5, "dark"), (2, 3, Y + 4, Y + 6, "spark"), (6, 7, Y, Y + 1, "dark"), (2, 3, Y, Y + 1, "dark")):
            m.box("Head", *((x0, y0, 15, x1, y1, 16) if s else (-x1, y0, 15, -x0, y1, 16)), paint)
    for x, y in ((1, Y + 5), (2, Y + 5), (3, Y + 6), (4, Y + 6), (5, Y + 7), (6, Y + 7)):
        mirrored(m, "Head", x, y, 13, x + 1, y + 2, 17, blend(BACK, FLANK, 0.25))
    # A leaf for a nose, and two long fangs.
    m.box("Head", -2, Y - 2, 14, 2, Y + 1, 17, "nose")
    m.box("Head", -1, Y + 1, 15, 1, Y + 4, 17, "nose")
    mirrored(m, "Head", 1, Y - 2, 16, 2, Y - 1, 17, "dark")
    m.box("Head", -4, Y - 4, 12, 4, Y - 2, 15, blend(FLANK, PALE, 0.7))
    m.box("Head", -3, Y - 5, 9, 3, Y - 4, 14, "gum")
    mirrored(m, "Head", 2, Y - 8, 14, 3, Y - 4, 15, "teeth")
    mirrored(m, "Head", 2, Y - 6, 13, 4, Y - 4, 15, "teeth")
    m.box("Jaw", -3, Y - 6, 7, 3, Y - 5, 13, blend(FLANK, PALE, 0.5))
    m.box("Jaw", -2, Y - 5, 8, 2, Y - 4, 12, "gum")
    mirrored(m, "Jaw", 0, Y - 5, 12, 1, Y - 4, 13, "teeth")
    for name, s in SIDES:
        for k, (a, b) in enumerate(((3, 8), (3, 9), (3, 10), (3, 10), (4, 11), (5, 11), (6, 11), (7, 11), (8, 11), (9, 11))):
            x0, x1 = (a, b) if s > 0 else (-b, -a)
            y = Y + 7 + k
            m.box(f"Ear_{name}", x0, y, 8, x1, y + 1, 10, blend(BACK, FLANK, 0.5 if k < 7 else 0.1))
            if 0 < k < 8:
                m.box(f"Ear_{name}", x0 + 1, y, 9, x1 - 1, y + 1, 10, "ear")


def wings(m):
    """Skin between long fingers, hollowed out along the edge behind, with a notch or two."""
    y = Y + 3
    edge = {}
    for a, b, za, zb, deep in ((6, 12, -9, -14, 3), (12, 18, -14, -15, 4), (18, 24, -15, -13, 4), (24, 29, -13, -8, 3), (29, 34, -8, 0, 1)):
        for x in range(a, b):
            k = (x + 0.5 - a) / (b - a)
            edge[x] = round(za + (zb - za) * k + deep * 4 * k * (1 - k))
    for name, s in SIDES:
        for x in range(6, 34):
            bone = f"Wing_{name}" if x < 18 else f"Tip_{name}"
            front = 3 if x < 18 else 3 - (x - 18) // 5
            for z in range(edge[x], front):
                near = min(1.0, (z - edge[x]) / 8)
                m.put(bone, (x if s > 0 else -x - 1, y, z), blend((0.27, 0.08, 0.17), SKIN, near * 0.9 + 0.2 * PAINTS.rough((x, y, z), 3.0)))
        # The arm in front, then the fingers.
        for x in range(6, 33):
            bone = f"Wing_{name}" if x < 18 else f"Tip_{name}"
            front, thick = (3 if x < 18 else 3 - (x - 18) // 5), 2 if x < 24 else 1
            for z in range(front - thick, front + (x < 14)):
                for yy in range(y - (x < 14), y + 2):
                    m.put(bone, (x if s > 0 else -x - 1, yy, z), blend(BACK, FLANK, 0.5) if x < 14 else "bone")
        for foot, head_, bone in ((12, 16, "Wing"), (17, 17, "Wing"), (23, 19, "Tip"), (28, 20, "Tip")):
            last = edge[foot]
            for z in range(last - 1, 2):
                k = (z - last) / (2 - last)
                x = round(foot + (head_ - foot) * max(0, k))
                x = min(17, x) if bone == "Wing" else max(18, x)
                m.put(f"{bone}_{name}", (x if s > 0 else -x - 1, y + 1, z), "bone")
                m.put(f"{bone}_{name}", (x if s > 0 else -x - 1, y, z), "bone")
        x0 = 16 if s > 0 else -18
        m.box(f"Wing_{name}", x0, y, 3, x0 + 2, y + 2, 5, "claw")
        m.box(f"Wing_{name}", x0 + (s < 0), y, 5, x0 + 1 + (s < 0), y + 1, 7, "claw")


def flyer():
    m = Model("Flyer", PAINTS, 128)
    m.deep, m.still = 3, ("Body", "Head")
    body(m)
    head(m)
    wings(m)
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = ready(BONES, body=(0, 3, 0), Body=(-16, 0, 0), Head=(16, 0, 0), Jaw=(6, 0, 0), Foot=(20, 0, 0), Tail=(20, 0, 0), Wing=(0, 8, 10), Tip=(0, 6, -12))
pose, solve = poses(READY), solver(BONES)


def beat(t, far=42, rest=8):
    """Down fast, the outer half a little behind the inner one, folded on the way up."""
    return dict(Wing=(6 * wave(t, late=0.25), 6 + 6 * wave(t, late=0.5), rest + far * wave(t, late=-0.25)), Tip=(0, 8 - 8 * wave(t), -14 + far * 0.8 * wave(t, late=-0.05)))


def idle():
    """Hangs in the air with slow deep strokes, and looks about."""
    def at(f):
        t = f / 24
        return pose(body=(0.5 * wave(t), 3 + 1.3 * wave(3 * t, late=0.05), 0), Body=(-16 + 2 * wave(3 * t), 0, 2 * wave(t)), Head=(16 - 2 * wave(3 * t), 6 * wave(t), -3 * wave(t)), Jaw=(6 + 4 * wave(t), 0, 0),
                    Ear=(4 * wave(3 * t), 0, 0), Ear_R=(6 * wave(t), 0, 0), Foot=(20 + 6 * wave(3 * t, late=0.2), 0, 0), Tail=(20 + 8 * wave(3 * t, late=0.3), 6 * wave(t), 0), **beat(3 * t))
    return 24, at


def fly():
    def at(f):
        t = f / 8
        return pose(body=(0, 3 + 1.4 * wave(t, late=0.05), 0), Body=(10 + 3 * wave(t), 0, 0), Head=(-6 - 3 * wave(t), 0, 0), Jaw=(5, 0, 0), Ear=(-18 + 4 * wave(t), 0, 0), Foot=(60 + 6 * wave(t), 0, 0), Tail=(4 + 8 * wave(t, late=0.3), 0, 0), **beat(t, 48, 6))
    return 8, at


FOLD = dict(body=(0, 2, 0), Body=(38, 0, 0), Head=(-20, 0, 0), Jaw=(34, 0, 0), Ear=(-44, 0, 0), Foot=(40, 0, 0), Tail=(-10, 0, 0), Wing=(0, 34, 30), Tip=(0, 44, -18))


def dive():
    """Wings held back, the mouth open: an arrow with teeth."""
    def at(f):
        t = f / 8
        return pose(**{**FOLD, "Wing": (0, 34 + 2 * wave(t), 30 + 3 * wave(2 * t)), "Tip": (0, 44, -18 + 6 * wave(2 * t, late=0.2)), "Ear": (-44 + 4 * wave(2 * t), 0, 0), "Body": (38, 0, 3 * wave(t))})
    return 8, at


def bite():
    """Comes straight out of the dive: the jaws close, the wings brake, and it beats itself up and away."""
    met = pose(body=(0, 0, 4), Body=(14, 0, 0), Head=(14, 0, 0), Jaw=(0, 0, 0), Ear=(-40, 0, 0), Foot=(-60, 0, 0), Wing=(-20, 4, 56), Tip=(0, 6, 10))
    brake = pose(body=(0, 2, 1), Body=(-40, 0, 0), Head=(30, 0, 0), Jaw=(12, 0, 0), Foot=(-30, 0, 0), Tail=(40, 0, 0), Wing=(-24, -14, 20), Tip=(0, -8, 14))
    down = pose(brake, body=(0, 4, -2), Body=(-34, 0, 0), Wing=(0, 4, -38), Tip=(0, 4, -26))
    return 14, [(0, pose(**FOLD), "line"), (2, met, "fall"), (5, brake, "land"), (9, down, "soft"), (14, READY, "soft")]


def hit():
    away = pose(body=(1, -1, -3), Body=(-38, 12, 16), Head=(0, 14, -14), Jaw=(26, 0, 0), Ear=(-30, 0, 0), Foot=(-20, 0, 0), Wing=(0, -6, 46), Tip=(0, 0, 20))
    return 14, [(0, READY, "soft"), (3, away, "land"), (7, mix(away, READY, 0.2), "soft"), (14, READY, "soft")]


def stagger():
    """Reels just over the ground: the wings beat out of time, the head hangs."""
    def at(f):
        k = min(1.0, f / 5) * min(1.0, (48 - f) / 8)
        t = f / 12
        low = pose(body=(2 * wave(t / 2), -1 + 1.2 * wave(t), -1), Body=(-30 + 8 * wave(t), 10 * wave(t / 2), 14 * wave(t / 2, late=0.1)), Head=(34, 16 * wave(t / 2, late=0.15), 16 * wave(t / 2, late=0.2)), Jaw=(24, 0, 0), Ear=(-20, 0, 24),
                   Foot=(20 + 14 * wave(t), 0, 0), Tail=(40, 0, 0), Wing=(0, 0, 24 + 22 * wave(t)), Wing_R=(0, 0, 18 * wave(t, late=0.3)), Tip=(0, 0, -16 + 14 * wave(t)), Tip_R=(0, 0, 20 * wave(t, late=0.2)))
        return mix(READY, low, k * k * (3 - 2 * k))
    return 48, at


def die():
    """Spins down, strikes the ground on its back, and the wings fold over it."""
    spin = pose(Body=(-30, 30, 0), Head=(-10, 0, 20), Jaw=(34, 0, 0), Wing=(0, 0, 60), Tip=(0, 0, 30), fall=(0, 40, 80), air=(3,))
    down = pose(Body=(0, 0, 0), Head=(16, 12, 0), Jaw=(28, 0, 0), Ear=(-74, 0, 0), Foot=(30, 0, 0), Tail=(10, 0, 0), Wing=(0, 8, 2), Tip=(0, 10, 0), fall=(0, 60, 180))
    flop = pose(down, Wing=(0, 8, -24), Tip=(0, 10, -30), Head=(10, 6, 0))
    last = pose(down, Wing=(0, 16, -34), Tip=(0, 16, -96), Foot=(-50, 0, 0))
    return 24, [(0, pose(air=(3,)), "soft"), (5, spin, "line"), (10, down, "line"), (14, flop, "land"), (17, down, "fall"), (24, last, "soft")]


CLIPS = dict(Idle=idle, Run=fly, Dive=dive, Attack_1=bite, Hit=hit, Stagger=stagger, Die=die)

if __name__ == "__main__":
    beast = Beast("Flyer", BONES, flyer(), solve, CLIPS, {"Idle", "Run", "Dive"}, rolls=("Die",), flies=("Idle", "Run", "Dive", "Attack_1", "Hit", "Stagger"))
    beast.build(128, 4200, (-1.15, -0.65, 0), (1.15, 0.6, 1.0))
    print(f"   is {beast.wide(['Body']):.2f} m wide, {beast.wide(['Tip_L', 'Tip_R']):.2f} m from tip to tip")
    beast.finish("flyer", [("Idle", 0, "f"), ("Idle", 4, "q"), ("Run", 1, "l"), ("Run", 5, "q"), ("Dive", 0, "l"), ("Attack_1", 5, "q"), ("Stagger", 16, "q"), ("Die", 24, "q")], (0, 0, 0.45), 1.05, 46)
