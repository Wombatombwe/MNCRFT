"""The spider (Crawler in the rules): model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/spider.py [-- --draft --show=Idle:0:q,Attack_1:11:l]
"""
import math
import os
import sys

from mathutils import Quaternion, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from voxel_beast import DRAFT, SIDES, Beast, Coat, Fur, blend, limb, mirrored, mix, steps, trunk, turn  # noqa: E402
from voxel_character import VOXEL, Model  # noqa: E402

DARK, PLUM, DUSK, CREAM = (0.115, 0.075, 0.095), (0.225, 0.145, 0.165), (0.42, 0.30, 0.27), (0.80, 0.60, 0.42)
PAINTS = Coat({
    "rim": ((0.05, 0.03, 0.035), 0.10, 1),
    "amber": ((1.0, 0.47, 0.05), 0.0, 0),
    "gold": ((1.0, 0.68, 0.16), 0.0, 0),
    "spark": ((1.0, 0.95, 0.75), 0.0, 0),
    "ember": ((0.95, 0.30, 0.03), 0.0, 0),
    "pupil": ((0.07, 0.03, 0.03), 0.05, 0.6),
    "horn": ((0.74, 0.50, 0.31), 0.10, 0.85),
    "tip": ((0.92, 0.78, 0.58), 0.05, 0.85),
}, 41)

# ------------------------------------------------------------------------------------------------- bones
WAIST, THIGH, SHIN = 10, 13, 18
# Where the legs begin and where their feet stand: aside and ahead.
LEGS = ((5.5, 8, 18, 18), (6.5, 5, 21, 8), (6.5, 1, 21, -6), (5.5, -2, 16, -18))
BONES = [
    ("Root", (0, 0, 0), None), ("Thorax", (0, 11, 2), "Root"), ("Head", (0, 11, 7), "Thorax"), ("Abdomen", (0, 13, -3), "Thorax"),
    ("Mandible_L", (3, 8, 14), "Head"), ("Mandible_R", (-3, 8, 14), "Head"),
    ("Head_Socket", (0, 19, 10), "Head"), ("Mouth_Socket", (0, 7, 16), "Head"), ("Hit_Socket", (0, 4, 18), "Head"),
]
for name, s in SIDES:
    for i, (x, z, _, _) in enumerate(LEGS, 1):
        x = round(x + 0.5) * s
        BONES += [(f"Leg_{name}{i}", (x, WAIST, z), "Thorax"), (f"Shin_{name}{i}", (x, WAIST - THIGH, z), f"Leg_{name}{i}")]
AT = {bone: Vector(p) for bone, p, _ in BONES}


# ------------------------------------------------------------------------------------------------- body
def shell(c, up, t, luck):
    base = blend(DARK, PLUM, luck * 1.1)
    if up < 0.25:
        base = blend(base, DARK, 0.5)
    return blend(base, DUSK, 0.45) if t > 0.8 else base


def abdomen(m):
    def paint(c, up, t, luck):
        # Embers shine through on top: a chain of spots down the middle, smaller ones at both sides of it.
        x, z = abs(c[0] + 0.5), c[2]
        if up > 0.72:
            spots = ((0, -9, 1.8), (0, -14.5, 2.4), (0, -20.5, 1.7), (4.5, -11.5, 1.3), (5.2, -17, 1.6), (8, -14, 1.1))
            far = min(math.hypot(x - a, z + 0.5 - b) / r for a, b, r in spots)
            if far < 1:
                return "gold" if far < 0.4 else "amber" if far < 0.75 else "ember"
            if far < 1.5:
                return blend(DARK, (0.45, 0.16, 0.05), 0.6)
        if up > 0.55 and z > -7 + 3 * luck:
            return blend(DUSK, CREAM, 0.3 + 0.6 * t)
        return shell(c, up, t, luck)
    trunk(m, "Abdomen", [(-26, 14, 2, 2), (-24, 14.5, 5, 5), (-20, 15.5, 8.6, 8), (-14, 16, 10, 9.2), (-8, 15.5, 9.3, 8.6), (-4, 14.5, 6.6, 6.4), (-1, 13, 4, 4)], paint, Fur(7, 4, 1.0, 0, 2), power=2.5)
    # Spinnerets.
    mirrored(m, "Abdomen", 1, 11, -27, 3, 13, -24, DUSK)


def front(m):
    trunk(m, "Thorax", [(-4, 11, 4, 3.5), (0, 11, 6.5, 5), (6, 11.5, 7, 5.5), (8, 11.5, 6, 5)], shell, Fur(7, 6, 1.0, 0, 3))

    def face(c, up, t, luck):
        return blend(shell(c, up, 0.5, PAINTS.rough((c[0], c[1], c[2] + 9), 3.0)), DUSK, 0.35 if c[1] < 9 else 0.1)
    trunk(m, "Head", [(5, 11.5, 7, 6), (8, 12, 8, 7), (12, 12, 8, 7), (14, 11.5, 7.2, 6)], face, None, power=3.2)
    # A fringe of pale plates from the crown to the brows, each a step over the next.
    for i, (z, y, half) in enumerate(((3, 19, 5), (7, 19, 6), (11, 18, 7))):
        for x in range(-half, half):
            far = 4 - (abs(x + 0.5) % 3 > 2) - (abs(x + 0.5) > half - 1.5)
            for k in range(far + 1):
                m.put("Head", (x, y + (i < 2 and k < 3), z + k), blend(PLUM, CREAM, 0.15 + 0.6 * k / 4))
    m.box("Head", -1, 20, 8, 1, 22, 11, blend(DUSK, CREAM, 0.5))
    # Two great round eyes with a spark in each, two small ones beside them.
    for s in (1, -1):
        def spot(x, y, z, paint, s=s):
            m.put("Head", (x if s > 0 else -1 - x, y, z), paint)
        for x in range(1, 8):
            for y in range(9, 17):
                r = math.hypot(x + 0.5 - 4.5, y + 0.5 - 13)
                if r < 3.9:
                    for z in (13, 14):
                        spot(x, y, z, "rim")
                if r < 2.9:
                    spot(x, y, 15, "ember" if r > 2.3 else "gold" if y < 12 else "amber")
        for x, y in ((3, 12), (3, 13), (4, 11), (4, 12), (4, 13), (4, 14), (5, 12), (5, 13), (3, 14)):
            spot(x, y, 15, "pupil")
        spot(5, 14, 15, "spark")
        for x, y, z in ((8, 12, 10), (8, 9, 11)):
            for dy in (0, 1):
                for dz in (0, 1):
                    spot(x, y + dy, z + dz, "amber" if dy else "ember")
    # Brows come down between the eyes: sweet eyes, grim look.
    for x, y in ((0, 15), (0, 16), (1, 16), (2, 16), (3, 17), (4, 17), (5, 17), (6, 17)):
        mirrored(m, "Head", x, y, 13, x + 1, y + 1 + (x < 3), 17 if x < 6 else 16, blend(DUSK, CREAM, 0.25 + 0.08 * x))
    m.box("Head", -1, 9, 13, 1, 16, 16, DUSK)
    m.box("Head", -4, 6, 11, 4, 9, 15, PLUM)
    m.box("Head", -3, 6, 15, 3, 8, 16, "rim")
    # Crooked fangs: thick at the root, pale and pointed at the end.
    for name, s in SIDES:
        def piece(x0, y0, z0, x1, y1, z1, paint, name=name, s=s):
            m.box(f"Mandible_{name}", x0 if s > 0 else -x1, y0, z0, x1 if s > 0 else -x0, y1, z1, paint)
        piece(1, 7, 14, 5, 10, 17, blend(DUSK, CREAM, 0.35))
        piece(2, 5, 14, 6, 8, 18, "horn")
        piece(2, 3, 15, 5, 5, 18, "horn")
        piece(2, 2, 15, 4, 3, 17, "tip")


def legs(m):
    for name, s in SIDES:
        for i, (x, z, _, _) in enumerate(LEGS, 1):
            c = round(x + 0.5) * s
            # All eight are painted alike.
            m.frames[f"Leg_{name}{i}"] = m.frames[f"Shin_{name}{i}"] = (c, 0, z)
            leg, shin, knee = f"Leg_{name}{i}", f"Shin_{name}{i}", WAIST - THIGH

            def ring(bone, half, y0, y1, paint):
                m.box(bone, c - half, y0, z - half, c + half, y1, z + half, paint)
            # Hairy steps: thickest at the pale knee, and three to a pointed foot.
            ring(leg, 2, knee + 2, WAIST + 2, PLUM)
            ring(leg, 3, knee + 4, knee + 8, blend(DARK, PLUM, 0.6))
            ring(leg, 3, knee - 2, knee + 2, blend(DUSK, CREAM, 0.6))
            ring(shin, 2, knee - 12, knee, blend(DARK, PLUM, 0.9))
            ring(shin, 3, knee - 6, knee - 3, blend(DARK, PLUM, 0.6))
            ring(shin, 1, knee - SHIN, knee - 12, "tip")
            # The lower edge of a step is ragged: two hairs, a gap, two hairs.
            for bone, y in ((leg, knee + 4), (leg, knee - 2), (shin, knee - 6)):
                for a in range(c - 3, c + 3):
                    for d in range(z - 3, z + 3):
                        rim = a in (c - 3, c + 2) or d in (z - 3, z + 2)
                        if rim and (max(a - c, c - 1 - a) + max(d - z, z - 1 - d)) % 4 in (2, 3):
                            m.put(bone, (a, y, d), None)
            # Hairs of a paler colour where a step ends; the last one runs into the pale foot.
            for bone, low, high in ((leg, knee + 4, knee + 6), (shin, knee - 6, knee - 4), (shin, knee - 12, knee - 8)):
                for (a, b, d), _ in list(m.cells[bone].items()):
                    if low <= b < high and b - low <= (max(a - c, c - 1 - a) * 3 + (d - z) * 5) % 4 - 1:
                        m.put(bone, (a, b, d), blend(DUSK, CREAM, 0.45))


def spider():
    m = Model("Spider", PAINTS, 128)
    m.deep, m.still = 3, ("Thorax", "Head")
    abdomen(m)
    front(m)
    legs(m)
    return m


# ------------------------------------------------------------------------------------------------- movements
# A foot is told by how far it is from where it stands at rest: (away from the body, up, ahead), for l1..l4 and r1..r4.
FEET = [side + str(i) for side in "lr" for i in range(1, 5)]
READY = dict(body=(0, 0, 0), chest=(0, 0, 0), head=(4, 0, 0), jaws=(0, 0), back=(6, 0, 0), knees=(0,), fall=(0, 0, 0), drop=(0, 0, 0), air=(0,),
             **{foot: (0, 0, 0) for foot in FEET})


def pose(base=None, **other):
    made = dict(base or READY)
    for k, v in other.items():
        assert k in made and len(made[k]) == len(v), k
        made[k] = v
    return made


def solve(p):
    turns, places = {"Root": Quaternion()}, {"Thorax": Vector(p["body"])}
    chest = turns["Thorax"] = turn(*p["chest"])
    turns["Head"] = chest @ turn(*p["head"])
    turns["Abdomen"] = chest @ turn(*p["back"])
    for name, s in SIDES:
        # Fangs open sideways and swing ahead.
        turns[f"Mandible_{name}"] = turns["Head"] @ turn(-p["jaws"][1], 0, s * p["jaws"][0])
        for i, (x, z, out, ahead) in enumerate(LEGS, 1):
            leg, shin = f"Leg_{name}{i}", f"Shin_{name}{i}"
            start = AT["Thorax"] + places["Thorax"] + chest @ (AT[leg] - AT["Thorax"])
            away, up, on = p[name.lower() + str(i)]
            end = Vector((s * (out + away), up, ahead + on))
            side = Vector((s * out, 0, ahead - z)).normalized()
            # The foot is narrow, so its tip alone stands on the ground.
            turns[leg], turns[shin], _ = limb(start, end, THIGH, SHIN, chest @ Vector((side.x * 0.55, 1 - p["knees"][0], side.z * 0.55)))
    return turns, places


def wave(t, far=1.0, late=0.0):
    return far * math.sin((t - late) * 2 * math.pi)


def idle():
    """Its belly breathes, the fangs work, and one foot after another feels the ground."""
    def at(f):
        t = f / 48
        p = {}
        for foot, when in (("l1", 0.1), ("r1", 0.6)):
            k = max(0.0, math.sin((t - when) / 0.25 * math.pi)) if when < t < when + 0.25 else 0.0
            p[foot] = (0, 2.2 * k, 1.2 * k)
        return pose(body=(0, 0.5 * wave(t), 0), head=(4 + 2 * wave(t, late=0.2), 4 * wave(t), 3 * wave(t, late=0.3)), jaws=(4 + 4 * wave(3 * t), 3 * wave(2 * t)), back=(6 + 2 * wave(2 * t, late=0.1), 2 * wave(t), 0), **p)
    return 48, at


WALK, RUN = (12, 0.55, 13.0), (8, 0.5, 15.0)


def speed(gait):
    frames, stance, stroke = gait
    return stroke * VOXEL / (frames / 24 * stance)


def gait(how, high, low):
    """Four legs at a time: left 1 and 3 with right 2 and 4."""
    frames, stance, stroke = how

    def at(f):
        t, p = f / frames, {}
        for side in "lr":
            for i in range(1, 5):
                ahead, up, _ = steps(t + (0.5 if (i % 2 == 0) != (side == "r") else 0), stance, stroke, high)
                # Fore feet reach on, hind feet push behind.
                p[side + str(i)] = (-0.5 * (i in (1, 4)), up, ahead + {1: -2, 4: 2}.get(i, 0))
        return pose(body=(0.5 * wave(t), low + 0.4 * wave(2 * t), 0), chest=(1.5, 2.5 * wave(t), 2 * wave(t, late=0.1)), head=(3, -2 * wave(t), 0), jaws=(5 + 3 * wave(t), 0), back=(5 + 2.5 * wave(2 * t, late=0.1), 4 * wave(t, late=0.15), 0), **p)
    return frames, at


BITE = (11, 11)


def bite():
    """It rears: fore legs high, fangs wide open, belly to the ground, then comes down with all its weight."""
    wind, rest = BITE
    drawn = pose(body=(0, 2, -5), chest=(-26, 0, 0), head=(-8, 0, 0), jaws=(30, 34), back=(30, 0, 0), l1=(3, 23, 4), r1=(3, 21, 3), l2=(1, 0, 1), r2=(1, 0, 1))
    met = pose(body=(0, 1.5, 19), chest=(6, 0, 0), head=(2, 0, 0), jaws=(2, 14), back=(-14, 0, 0), l1=(-3, 1, 18), r1=(-3, 0, 17), l2=(0, 0, 7), r2=(0, 0, 7), l3=(0, 0, 6), r3=(0, 0, 6), l4=(-1, 0, 9), r4=(-1, 0, 9))
    gone = pose(met, body=(0, 0.5, 16), chest=(11, 0, 3), head=(2, 0, 0), jaws=(-4, -10), back=(-4, 0, 0), l1=(-3, 0, 16), r1=(-3, 0, 15))
    back = pose(mix(gone, READY, 0.6), l1=(0, 3, 5), r2=(0, 2, 1))
    return wind + rest, [(0, READY, "soft"), (wind - 5, drawn, "soft"), (wind - 3, mix(drawn, met, 0.04), "line"), (wind, met, "fall"), (wind + 3, gone, "land"), (wind + 5, mix(gone, READY, 0.1), "soft"),
                         (wind + 8, back, "soft"), (wind + rest, READY, "soft")]


def hit():
    away = pose(body=(0, -2.5, -4), chest=(-10, 8, -6), head=(-12, 10, -10), jaws=(22, 10), back=(16, -8, 0), l1=(-3, 3, -3), r1=(-3, 2, -4), l2=(-3, 0, -2), r2=(-3, 0, -2))
    return 14, [(0, READY, "soft"), (3, away, "land"), (7, mix(away, READY, 0.15), "soft"), (14, READY, "soft")]


def stagger():
    """Pushed back on its haunches: fore legs in the air, the soft belly open."""
    def up(k):
        return pose(body=(1.5 * k, 4, -6), chest=(-42, 4 * k, 6 * k), head=(-14, 10 * k, 12 * k), jaws=(26 + 6 * k, 20), back=(40, -4 * k, 0),
                    l1=(5, 27 + 3 * k, -2), r1=(5, 27 - 3 * k, -2), l2=(5, 15 - 4 * k, 2), r2=(5, 15 + 4 * k, 2), l3=(1, 0, 3), r3=(1, 0, 3))
    return 48, [(0, READY, "soft"), (4, up(1), "land"), (10, up(-0.6), "soft"), (17, up(0.8), "soft"), (24, up(-0.8), "soft"), (31, up(0.6), "soft"), (39, up(-0.3), "soft"), (48, READY, "soft")]


def die():
    """Over on its back, and the legs curl up."""
    jump = pose(body=(0, 3, -1), chest=(-12, 0, -14), head=(-14, 0, 0), jaws=(30, 20), l1=(2, 9, 0), r1=(2, 6, 0), l3=(2, 5, 0))
    stiff = {foot: (-3 - 2 * (foot[1] in "23"), -9, -3 * (foot[1] == "1") + 3 * (foot[1] == "4")) for foot in FEET}
    curled = {foot: (-9 - 4 * (foot[1] in "23"), -5 + (i % 3), -10 * (foot[1] == "1") + 9 * (foot[1] == "4")) for i, foot in enumerate(FEET)}
    over = pose(jump, chest=(0, 0, 0), fall=(0, 0, 110), **stiff)
    back = pose(chest=(0, 0, 0), head=(-16, 6, 0), jaws=(20, 10), back=(4, 0, 0), fall=(0, 6, 180), **stiff)
    rest = pose(back, jaws=(8, 0), **curled)
    return 28, [(0, READY, "soft"), (4, jump, "land"), (9, over, "line"), (13, back, "fall"), (16, pose(back, fall=(4, 8, 172)), "land"), (19, mix(back, rest, 0.4), "soft"), (28, rest, "soft")]


CLIPS = dict(Idle=idle, Walk=lambda: gait(WALK, 4, 0.0), Run=lambda: gait(RUN, 5, -0.8), Attack_1=bite, Hit=hit, Stagger=stagger, Die=die)

if __name__ == "__main__":
    beast = Beast("Spider", BONES, spider(), solve, CLIPS, {"Idle", "Walk", "Run"}, rolls=("Die",))
    beast.build(128, 4200, (-0.5, -0.8, -0.7), (0.5, 1.0, 0.9))
    wide = beast.wide(["Abdomen"])
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, its belly is {wide:.2f} m wide, bites {beast.reach('Attack_1', BITE[0]):.2f} m ahead")
    assert DRAFT or wide >= 0.5
    assert DRAFT or abs(beast.reach("Attack_1", BITE[0]) - 1.5) < 0.3
    beast.finish("spider", [("Idle", 0, "f"), ("Walk", 3, "q"), ("Run", 2, "l"), ("Attack_1", 7, "l"), ("Attack_1", 7, "q"), ("Attack_1", 11, "l"), ("Stagger", 17, "q"), ("Die", 28, "q")], (0, 0, 0.38), 0.95, 46)
