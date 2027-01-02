"""Those who stand on two legs, have hands and are no people: frogs, brutes, goblins. Turns go by the names of the bones, as in
winged.py; feet are told by where the sole stands: l and r are (left, up, ahead), lt and rt how it is (tipped, turned outwards).
"<Bone>@" moves a bone off its place, in the axes of what it hangs on."""
from mathutils import Quaternion, Vector

from four_legs import SIDES, poses, speed, wave  # noqa: F401
from voxel_beast import mix, steps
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


# ------------------------------------------------------------------- movements that all of them share, grown out of how each stands
def plus(p, **more):
    """A pose with some turns added. What the body has not is passed over."""
    made = dict(p)
    for name, by in more.items():
        if name in made:
            made[name] = tuple(a + b for a, b in zip(made[name], by))
    return made


def idling(P, frames=48, much=1.0, **looks):
    """Breathes, and looks about a little. Looks are further turns, each with how often it comes round: name=(times, late, turn)."""
    def at(f):
        t = f / frames
        b, late = much * wave(t), much * wave(t, late=0.2)
        p = plus(P, body=(0.5 * b, -0.5 - 0.5 * late, 0), Spine=(1.8 * b, 0, b), Head=(-1.8 * late, 5 * late, -1.5 * b), Jaw=(1 + late, 0, 0), Arm=(2.5 * b, 0, 2 * late), Forearm=(2.5 * late, 0, 0))
        for name, (times, slip, turned) in looks.items():
            p = plus(p, **{name: tuple(v * wave(times * t, late=slip) for v in turned)})
        return p
    return frames, at


def going(P, gait, high, wide, out, bob=0.8, lean=6, sway=5, swing=20, tips=(10, 26), sink=1.0, **looks):
    def at(f):
        t = f / gait[0]
        side, turned, twice = wave(t, late=0.05), wave(t, late=0.25), wave(2 * t, late=0.2)
        p = plus(P, body=(1.3 * side, -sink + bob * wave(2 * t, late=0.08), 0), Pelvis=(0, 5 * turned, 0.5 * sway * side), Spine=(lean + 2 * twice, -9 * turned, -sway * side), Head=(-lean * 0.8 - 2 * twice, 4 * turned, 0.6 * sway * side),
                 Jaw=(3 + 2 * twice, 0, 0), Arm=(-swing * turned, 0, 0), Arm_R=(2 * swing * turned, 0, 0), Forearm=(-0.3 * swing - 0.3 * swing * turned, 0, 0), Forearm_R=(0.6 * swing * turned, 0, 0))
        for name, (times, slip, turned) in looks.items():
            p = plus(p, **{name: tuple(v * wave(times * t, late=slip) for v in turned)})
        return {**p, **strides(t, gait, high, wide, out, tips)}
    return gait[0], at


def struck(P, much=1.0, **more):
    away = plus(P, body=(0.5, -0.8, -2.6 * much), Spine=(-15 * much, 12 * much, 7 * much), Head=(-6 * much, 14 * much, -8 * much), Jaw=(16, 0, 0), Arm=(-22 * much, 0, 24 * much), Forearm=(-18, 0, 0), **more)
    return 14, [(0, P, "soft"), (3, away, "land"), (7, mix(away, P, 0.15), "soft"), (14, P, "soft")]


def reeling(P, much=1.0, sink=2.0, **more):
    """Flung back, then it sways with its guard down."""
    flung = plus(P, body=(0, -0.5, -4 * much), Pelvis=(-6, 0, 0), Spine=(-24 * much, 8, 8), Head=(-12, 12, 8), Jaw=(28, 0, 0), Arm=(-60 * much, 0, 44), Forearm=(-16, 0, 0), l=(1, 0, 1), r=(-1, 0, -2))

    def low(k):
        return plus(P, body=(1.4 * k, -sink, -2), Pelvis=(3, 0, 4 * k), Spine=(8 * much, 6 * k, 8 * k), Head=(10, 12 * k, 13 * k), Jaw=(20 + 4 * k, 0, 0), Arm=(-20, 0, 18), Forearm=(-14, 0, 0), l=(1.5, 0, 1), r=(-1.5, 0, -1), **{name: tuple(k * v for v in turned) for name, turned in more.items()})
    return 48, [(0, P, "soft"), (4, flung, "land"), (9, low(0.6), "fall"), (16, low(-1), "soft"), (24, low(0.9), "soft"), (32, low(-0.7), "soft"), (39, low(0.2), "soft"), (48, P, "soft")]


def falling(P, wide, back=True, lands=16, frames=30, **more):
    """Flat on its back with its feet in the air, or forward on its face."""
    s = -1 if back else 1
    reel = plus(P, body=(0, -0.6, s * 3), Spine=(s * 14, 6, 0), Head=(-10, 0, 8), Jaw=(24, 0, 0), Arm=(-50, 0, 44), Forearm=(-20, 0, 0))
    legs = dict(l=(wide + 2, 3, 4), r=(-wide - 2, 4, 2), lt=(-24, 26), rt=(-30, 26)) if back else dict(l=(wide + 1, 0, -2), r=(-wide - 1, 0, -1), lt=(44, 20), rt=(38, 26))
    down = {**plus(P, body=tuple(-v for v in P["body"]), Spine=tuple(-v for v in P["Spine"]), Head=(6 if back else -24, 14, 0), Jaw=(20 if back else 4, 0, 0), Arm=(-40 if back else -140, 0, 52 if back else 30), Forearm=(-10, 0, 0), **more), "fall": (s * 88, 0, 0), **legs}
    half = {**mix(reel, down, 0.4), "fall": (s * 32, 0, 0)}
    spring = plus({**down, "fall": (s * 83, 0, 0)}, Head=(-8, -4, 0), Arm=(-14, 0, -8))
    return frames, [(0, P, "soft"), (5, reel, "land"), (lands - 6, half, "fall"), (lands, down, "line"), (lands + 3, spring, "land"), (lands + 6, down, "fall"), (frames, down, "line")]
