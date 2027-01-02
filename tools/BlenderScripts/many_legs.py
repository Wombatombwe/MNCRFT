"""Those who crawl on six legs: scorpions and crabs. Turns go by the names of the bones, as in winged.py. A foot is told by how far it is
from where it stands at rest: (away from the body, up, ahead), for l1..l3 and r1..r3, and "knees" by how flat the legs are bent."""
from mathutils import Quaternion, Vector

from four_legs import SIDES, poses, speed, wave  # noqa: F401
from two_legs import plus  # noqa: F401
from voxel_beast import mix, steps
from voxel_character import limb, turn
from winged import pair  # noqa: F401

FEET = [side + str(i) for side in "lr" for i in range(1, 4)]


def legs(rows, waist, thigh, shin):
    """Rows tell where each leg begins and where its foot stands: (x, z, away, ahead)."""
    made = []
    for name, s in SIDES:
        for i, (x, z, _, _) in enumerate(rows, 1):
            made += [(f"Leg_{name}{i}", (s * x, waist, z), "Body"), (f"Shin_{name}{i}", (s * x, waist - thigh, z), f"Leg_{name}{i}")]
    return made


def solver(bones, rows, thigh, shin):
    at = {bone: Vector(p) for bone, p, _ in bones}

    def solve(p):
        turns, places = {"Root": Quaternion()}, {"Body": Vector(p["body"])}
        for bone, _, parent in bones:
            if parent is None or "Socket" in bone or bone[:3] == "Leg" or bone[:4] == "Shin":
                continue
            stem, side = (bone[:-2], bone[-1]) if bone[-2:] in ("_L", "_R") else (bone, "L")
            x, y, z = p.get(stem, (0, 0, 0))
            if side == "R":
                more = p.get(bone, (0, 0, 0))
                x, y, z = x + more[0], -y + more[1], -z + more[2]
            turns[bone] = turns[parent] @ turn(x, y, z)
            if bone + "@" in p:
                places[bone] = turns[parent] @ Vector(p[bone + "@"])
        body = turns["Body"]
        for name, s in SIDES:
            for i, (x, z, out, ahead) in enumerate(rows, 1):
                leg, shank = f"Leg_{name}{i}", f"Shin_{name}{i}"
                start = at["Body"] + places["Body"] + body @ (at[leg] - at["Body"])
                away, up, on = p[name.lower() + str(i)]
                side = Vector((s * out, 0, ahead - z)).normalized()
                turns[leg], turns[shank], _ = limb(start, Vector((s * (out + away), up, ahead + on)), thigh, shin, body @ Vector((side.x * 0.55, 1 - p["knees"][0], side.z * 0.55)))
        return turns, places
    return solve


def ready(bones, **other):
    made = dict(body=(0, 0, 0), knees=(0,), fall=(0, 0, 0), drop=(0, 0, 0), air=(0,), **{foot: (0, 0, 0) for foot in FEET})
    for bone, _, parent in bones:
        if parent and "Socket" not in bone and bone[:3] != "Leg" and bone[:4] != "Shin":
            made[bone[:-2] if bone.endswith("_L") else bone] = (0, 0, 0)
    made.update(other)
    return made


def moving(p, looks, t):
    """Adds turns that come and go: name=(times, late, turn)."""
    for name, (times, late, turned) in looks.items():
        p = plus(p, **{name: tuple(v * wave(times * t, late=late) for v in turned)})
    return p


def going(P, gait, high, low=0.0, sway=2.5, **looks):
    """Three legs at a time."""
    frames, stance, stroke = gait

    def at(f):
        t = f / frames
        p = plus(P, body=(0.5 * wave(f / frames), low + 0.4 * wave(2 * f / frames), 0), Body=(0, sway * wave(t), 0.8 * sway * wave(t, late=0.1)))
        for side in "lr":
            for i in range(1, 4):
                ahead, up, _ = steps(t + (0.5 if (i % 2 == 0) != (side == "r") else 0), stance, stroke, high)
                p[side + str(i)] = (0, up, ahead)
        return moving(p, looks, t)
    return frames, at


def struck(P, **more):
    away = plus(P, body=(0, -1.6, -4), Body=(-9, 8, -6), Head=(-10, 10, -8), Arm=(-16, 14, 10), l1=(-2, 2.5, -3), r1=(-2, 2, -4), **more)
    return 14, [(0, P, "soft"), (3, away, "land"), (7, mix(away, P, 0.15), "soft"), (14, P, "soft")]


def reeling(P, rise=3.0, tip=30, **more):
    """Pushed back on its haunches, the belly open."""
    def up(k):
        return plus(P, body=(1.4 * k, rise, -5), Body=(-tip, 4 * k, 6 * k), Head=(-12, 10 * k, 12 * k), Arm=(-24, 20 + 6 * k, 14), l1=(3, 15 + 3 * k, 0), r1=(3, 15 - 3 * k, 0), **more)
    return 48, [(0, P, "soft"), (4, up(1), "land"), (10, up(-0.6), "soft"), (17, up(0.8), "soft"), (24, up(-0.8), "soft"), (31, up(0.6), "soft"), (39, up(-0.3), "soft"), (48, P, "soft")]


def falling(P, curl=6, **more):
    """Over on its back, and the legs curl up."""
    jump = plus(P, body=(0, 3, -1), Body=(-12, 0, -14), Head=(-14, 0, 0), l1=(2, 8, 0), r1=(2, 6, 0), l3=(2, 5, 0))
    stiff = {foot: (-2, -curl - 2, {"1": -2, "2": 0, "3": 2}[foot[1]]) for foot in FEET}
    curled = {foot: (-curl, -curl + i % 3, {"1": -4, "2": 0, "3": 4}[foot[1]]) for i, foot in enumerate(FEET)}
    over = {**jump, "Body": (0, 0, 0), "fall": (0, 0, 110), **stiff}
    back = {**plus(P, Head=(-14, 6, 0), **more), "body": (0, 0, 0), "Body": (0, 0, 0), "fall": (0, 6, 180), **stiff}
    rest = {**plus(back, Arm=(-20, 10, 0)), **curled}
    return 28, [(0, P, "soft"), (4, jump, "land"), (9, over, "line"), (13, back, "fall"), (16, {**back, "fall": (4, 8, 172)}, "land"), (19, mix(back, rest, 0.4), "soft"), (28, rest, "soft")]
