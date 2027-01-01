"""Beasts on four legs: how a pose of theirs becomes turns of bones. A wolf, a boar, a deer and a goat differ in measures only.

A pose says where the trunk is, how its parts are turned, and where each sole stands: (left, up, ahead) and how it is tipped.
Turns are (bows, to the left, leans right). Bones that a kind does not have are left out.
"""
import math

from mathutils import Quaternion, Vector

from voxel_character import VOXEL, limb, turn

SIDES = (("L", 1), ("R", -1))


def leg_bones(spread, front, rear, z_front, z_rear):
    """Bones of four legs. Front is (shoulder, carpus, wrist) and rear (hip, knee, hock), all heights."""
    made = []
    for name, s in SIDES:
        for stem, parent, (a, b, c), z in (("Front", "Spine", front, z_front), ("Back", "Pelvis", rear, z_rear)):
            x = s * spread
            made += [(f"{stem}Leg_{name}", (x, a, z), parent), (f"{stem}Shin_{name}", (x, b, z), f"{stem}Leg_{name}"), (f"{stem}Foot_{name}", (x, c, z), f"{stem}Shin_{name}")]
    return made


def solver(bones, ball=3):
    """Ball is how far ahead of the ankle the sole turns when the heel goes up."""
    at = {bone: Vector(p) for bone, p, _ in bones}

    def solve(p):
        turns, places = {"Root": Quaternion()}, {"Pelvis": Vector(p["body"])}
        turns["Pelvis"], turns["Spine"] = turn(*p["hips"]), turn(*p["chest"])
        turns["Neck"] = turns["Spine"] @ turn(*p["neck"])
        turns["Head"] = turns["Neck"] @ turn(*p["head"])
        turns["Jaw"] = turns["Head"] @ turn(p["jaw"][0])
        if "Mane" in at:
            turns["Mane"] = turns["Spine"] @ turn(p["mane"][0])
        for name, s, k in (("L", 1, 0), ("R", -1, 1)):
            # Ears go back with a turn outwards.
            turns[f"Ear_{name}"] = turns["Head"] @ turn(-p["ears"][k], s * p["ears"][k] * 0.5, -s * p["ears"][k] * 0.3)
        turns["Tail_1"] = turns["Pelvis"] @ turn(p["tail"][0], p["tail"][1])
        if "Tail_2" in at:
            turns["Tail_2"] = turns["Tail_1"] @ turn(p["tip"][0], p["tip"][1])
        seat = at["Pelvis"] + places["Pelvis"]
        waist = seat + turns["Pelvis"] @ (at["Spine"] - at["Pelvis"])
        for name, low in (("L", "l"), ("R", "r")):
            for part, stem, bone, root in (("f", "Front", "Spine", waist), ("b", "Back", "Pelvis", seat)):
                hip, knee, ankle = (at[f"{stem}{b}_{name}"] for b in ("Leg", "Shin", "Foot"))
                foot = turn(p[f"{part}{low}t"][0])
                fore = Vector((0, 0, ball))
                end = Vector(p[part + low]) + fore + foot @ (Vector((0, ankle.y, 0)) - fore)
                start = root + turns[bone] @ (hip - at[bone])
                turns[f"{stem}Leg_{name}"], turns[f"{stem}Shin_{name}"], _ = limb(start, end, hip.y - knee.y, knee.y - ankle.y, turns[bone] @ Vector((0, 0.1, 1)))
                turns[f"{stem}Foot_{name}"] = foot
        return turns, places
    return solve


def poses(ready):
    """A way to tell a pose by what differs from standing ready, or from another pose."""
    def pose(base=None, **other):
        made = dict(base or ready)
        for k, v in other.items():
            assert k in made and len(made[k]) == len(v), k
            made[k] = v
        return made
    return pose


def wave(t, far=1.0, late=0.0):
    return far * math.sin((t - late) * 2 * math.pi)


def speed(gait):
    """Metres in a second that the ground goes by under standing feet. A gait is (frames, share of the round on the ground, stroke)."""
    frames, stance, stroke = gait
    return stroke * VOXEL / (frames / 24 * stance)
