"""Those who stand on two legs, have hands and are no people: frogs, brutes, goblins. Turns go by the names of the bones, as in
winged.py; feet are told by where the sole stands: l and r are (left, up, ahead), lt and rt how it is (tipped, turned outwards).
"<Bone>@" moves a bone off its place, in the axes of what it hangs on."""
from mathutils import Quaternion, Vector

from four_legs import SIDES, poses, speed, wave  # noqa: F401
from voxel_beast import steps
from voxel_character import limb, turn
from winged import pair  # noqa: F401


def frame(hips, chest, head, hip, shoulder, ball=3):
    """The bones all of them have. Hip is (x, heights of hip, knee and ankle, z), shoulder is (x, heights of shoulder and elbow, z)."""
    x, a, b, c, z = hip
    made = [("Root", (0, 0, 0), None), ("Pelvis", hips, "Root"), ("Spine", chest, "Pelvis"), ("Head", head, "Spine")]
    made += pair("Leg", (x, a, z), "Pelvis") + pair("Shin", (x, b, z), "Leg_") + pair("Foot", (x, c, z), "Shin_")
    x, a, b, z = shoulder
    return made + pair("Arm", (x, a, z), "Spine") + pair("Forearm", (x, b, z), "Arm_")


def solver(bones, knees=(0.35, 0, 1), ball=3):
    """Knees is the way the left knee points."""
    at = {bone: Vector(p) for bone, p, _ in bones}

    def solve(p):
        turns, places = {"Root": Quaternion()}, {"Pelvis": Vector(p["body"])}
        for bone, _, parent in bones:
            if parent is None or "Socket" in bone or bone[:-2] in ("Leg", "Shin", "Foot"):
                continue
            stem, side = (bone[:-2], bone[-1]) if bone[-2:] in ("_L", "_R") else (bone, "L")
            x, y, z = p.get(stem, (0, 0, 0))
            if side == "R":
                more = p.get(bone, (0, 0, 0))
                x, y, z = x + more[0], -y + more[1], -z + more[2]
            turns[bone] = turns[parent] @ turn(x, y, z)
            if bone + "@" in p:
                places[bone] = turns[parent] @ Vector(p[bone + "@"])
        seat = at["Pelvis"] + places["Pelvis"]
        for (name, s), low in zip(SIDES, "lr"):
            hip, knee, ankle = (at[f"{b}_{name}"] for b in ("Leg", "Shin", "Foot"))
            tip, out = p[low + "t"]
            foot = turn(0, s * out, 0) @ turn(tip)
            fore = Vector((0, 0, ball))
            end = Vector(p[low]) + turn(0, s * out, 0) @ fore + foot @ (Vector((0, ankle.y, 0)) - fore)
            start = seat + turns["Pelvis"] @ (hip - at["Pelvis"])
            bend = turns["Pelvis"] @ Vector((s * knees[0], knees[1], knees[2]))
            turns[f"Leg_{name}"], turns[f"Shin_{name}"], _ = limb(start, end, hip.y - knee.y, knee.y - ankle.y, bend)
            turns[f"Foot_{name}"] = foot
        return turns, places
    return solve


def ready(bones, **other):
    made = dict(body=(0, 0, 0), fall=(0, 0, 0), drop=(0, 0, 0), air=(0,))
    for bone, _, parent in bones:
        if parent and "Socket" not in bone and bone[:-2] not in ("Leg", "Shin", "Foot"):
            made[bone[:-2] if bone.endswith("_L") else bone] = (0, 0, 0)
    made.update(other)
    return made


def sided(s, x0, y0, z0, x1, y1, z1):
    """A box told for the left side, as it is on side s."""
    return (x0, y0, z0, x1, y1, z1) if s > 0 else (-x1, y0, z0, -x0, y1, z1)


def strides(t, gait, high, wide, out, tips=(10, 26)):
    """Both feet at the moment t of a round of steps: wide is how far each stands from the middle, out how far it turns outwards."""
    _, stance, stroke = gait
    made = {}
    for foot, s, late in (("l", 1, 0.0), ("r", -1, 0.5)):
        ahead, up, tip = steps(t - late, stance, stroke, high, tips)
        made[foot], made[foot + "t"] = (s * wide, up, ahead), (tip, out)
    return made
