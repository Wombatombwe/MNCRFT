"""The bogling, a great toad of the swamps: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/bogling.py [-- --draft --show=Idle:0:q,Attack_1:13:q]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from two_legs import frame, pair, poses, ready, sided, solver, speed, wave  # noqa: E402
from voxel_beast import DRAFT, SIDES, Beast, Coat, blend, mirrored, mix, steps, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

DARK, SKIN, LIGHT, BELLY = (0.085, 0.14, 0.075), (0.20, 0.31, 0.145), (0.33, 0.45, 0.20), (0.62, 0.64, 0.38)
PAINTS = Coat({
    "dark": ((0.05, 0.075, 0.045), 0.10, 1),
    "mouth": ((0.40, 0.11, 0.13), 0.10, 1),
    "tongue": ((0.72, 0.25, 0.28), 0.08, 0.75),
    "weed": ((0.30, 0.47, 0.10), 0.22, 1),
    "weed_dark": ((0.15, 0.27, 0.07), 0.16, 1),
    "petal": ((0.90, 0.62, 0.74), 0.06, 1),
    "heart": ((1.0, 0.80, 0.30), 0.0, 0),
    "amber": ((1.0, 0.56, 0.06), 0.0, 0),
    "spark": ((1.0, 0.90, 0.52), 0.0, 0),
    "claw": ((0.72, 0.68, 0.48), 0.06, 1),
}, 61)

HIP = (7, 13, 7, 2, 0)
BONES = frame((0, 11, 0), (0, 15, 0), (0, 25, -1), HIP, (11, 23, 15, 1))
BONES += [("Jaw", (0, 25, -3), "Head"), ("Weed", (0, 25, -9), "Spine"), ("Flower", (0, 35, 2), "Head"), ("Head_Socket", (0, 34, 2), "Head"), ("Mouth_Socket", (0, 25, 12), "Head"), ("Hit_Socket", (-13, 5, 3), "Forearm_R")]
BONES += pair("Lid", (8, 38, 5), "Head")


def skin(c, up=0.5, t=0.5, luck=0.5):
    """Large soft blotches, warts of a lighter green, a pale belly."""
    spot = PAINTS.rough(c, 4.0)
    base = blend(SKIN, DARK, (spot - 0.52) * 3.2) if spot > 0.5 else blend(SKIN, LIGHT, (0.45 - spot) * 2)
    return base


def body(m):
    def paint(c, up, t, luck):
        x, y, z = c
        if z > 2 and abs(x + 0.5) < 9 - max(0, 13 - y) * 0.6:
            return blend(BELLY, (0.42, 0.46, 0.25), 0.7 if y % 4 == 0 else 0.25 * PAINTS.rough(c, 3.0))
        return skin(c)
    trunk(m, "Pelvis", [(8, 0, 8, 7), (10, 0, 10.5, 8.5), (14, 0, 11.5, 9.5), (15, 0, 11.5, 9.5)], paint, None, axis=1, power=2.8)
    trunk(m, "Spine", [(13, 0, 10.5, 8.5), (15, 0, 11.5, 9.5), (20, -0.5, 11.5, 9.5), (24, -1, 10.5, 8.5), (26, -1, 9, 7)], paint, None, axis=1, power=2.8)
    # Warts.
    for bone, x, y, z in (("Spine", 9, 19, -9), ("Spine", 4, 21, -11), ("Pelvis", 7, 12, -10), ("Spine", 11, 17, -3), ("Pelvis", 10, 11, 3)):
        mirrored(m, bone, x, y, z, x + 2, y + 2, z + 2, blend(LIGHT, BELLY, 0.3))
    # Weed from the swamp lies over the shoulders and hangs down its back.
    for x, z, low in ((-12, -4, 19), (-10, 1, 21), (-8, -8, 17), (5, -8, 18), (8, -6, 20), (9, -1, 19), (-5, -9, 15), (1, -10, 16)):
        m.box("Spine", x, low, z - 1, x + 3, 26, z + 2, "weed" if (x + z) % 2 else "weed_dark")
    for k, (x, low) in enumerate(((-7, 9), (-4, 6), (-1, 10), (2, 7), (5, 11))):
        m.box("Weed", x, low, -12 + k % 2, x + 2, 26, -10 + k % 2, "weed" if k % 2 else "weed_dark")
        m.box("Weed", x, low - 2, -12 + k % 2, x + 1, low, -11 + k % 2, "weed")
    m.box("Weed", -8, 23, -11, 8, 27, -8, "weed_dark")


def head(m):
    def paint(c, up, t, luck):
        return blend(skin(c), LIGHT, 0.35 if c[2] > 8 else 0.0)
    # A head far wider than it is high: most of it is mouth.
    trunk(m, "Head", [(25, 1, 13, 11), (28, 1, 13, 11), (31, 0, 11.5, 9.5), (33, -0.5, 9.5, 8)], paint, None, axis=1, power=3.0)
    m.box("Head", -12, 25, 11, 12, 26, 12, "dark")
    m.box("Head", -10, 24, -6, 10, 25, 9, "mouth")
    mirrored(m, "Head", 2, 29, 11, 4, 30, 13, "dark")
    for x in (4, 8):
        mirrored(m, "Head", x, 23, 10, x + 1, 25, 11, "claw")
    trunk(m, "Jaw", [(20, 0, 10, 8), (22, 1, 12, 10.5), (25, 1, 12.5, 11)], lambda c, up, t, luck: blend(BELLY, SKIN, 0.55 if abs(c[0] + 0.5) > 10 else 0.2 * PAINTS.rough(c, 3.0)), None, axis=1, power=3.0)
    m.box("Jaw", -9, 24, -5, 9, 25, 10, "mouth")
    m.box("Jaw", -4, 24, -2, 4, 26, 9, "tongue")
    # Eyes upon the head, each in a knob of its own.
    for x0, x1, y0, y1, z0, z1, what in ((4, 12, 32, 39, 0, 9, None), (5, 11, 38, 39, 1, 8, None)):
        for x in range(x0, x1):
            for y in range(y0, y1):
                for z in range(z0, z1):
                    m.put("Head", (x, y, z), skin((x, y, z)))
                    m.put("Head", (-x - 1, y, z), skin((x, y, z)))
    mirrored(m, "Head", 4, 32, 9, 12, 39, 10, "dark")
    mirrored(m, "Head", 5, 32, 9, 11, 38, 11, "amber")
    for s in (0, 1):
        m.box("Head", 6 if s else -10, 34, 10, 10 if s else -6, 36, 11, "dark")
        m.box("Head", 5 if s else -7, 36, 10, 7 if s else -5, 38, 11, "spark")
    for name, s in SIDES:
        # A heavy lid: it lends the toad its sulky look and comes down when it is struck.
        m.box(f"Lid_{name}", *sided(s, 3, 38, 0, 13, 40, 12), blend(SKIN, LIGHT, 0.25))
    # A cap of weed, and the flower that grew on it.
    m.box("Head", -4, 33, -6, 4, 35, 5, "weed")
    m.box("Head", -3, 35, -5, 2, 36, 3, "weed_dark")
    m.box("Flower", -1, 35, 1, 1, 41, 3, "weed_dark")
    m.box("Flower", -5, 41, 1, 5, 42, 3, "petal")
    m.box("Flower", -1, 41, -3, 1, 42, 7, "petal")
    m.box("Flower", -3, 41, -1, 3, 42, 5, "petal")
    m.box("Flower", -1, 42, 1, 1, 43, 3, "heart")
    for x, z, low in ((-12, -5, 23), (-9, -8, 21), (9, -7, 24), (11, -3, 22)):
        m.box("Head", x, low, z, x + 2, 32, z + 2, "weed" if x > 0 else "weed_dark")


def limbs(m):
    for name, s in SIDES:
        x = HIP[0]

        def part(bone, *box_and_paint):
            m.box(f"{bone}_{name}", *sided(s, *box_and_paint[:6]), box_and_paint[6])

        def blot(bone, stations, middle):
            trunk(m, f"{bone}_{name}", stations, lambda c, up, t, luck: skin(c), None, axis=1, power=2.6, middle=s * middle)
        blot("Leg", [(5, 0, 4, 4), (8, 0, 5, 5.2), (13, 0, 5.4, 6), (15, 0, 4, 4)], x + 1)
        part("Shin", x - 3, 2, -3, x + 3, 9, 3, blend(DARK, SKIN, 0.5))
        # Webbed feet, three long toes.
        part("Foot", x - 4, 0, -4, x + 4, 2, 5, SKIN)
        part("Foot", x - 3, 2, -3, x + 3, 4, 3, SKIN)
        for i, toe in enumerate((x - 5, x - 1, x + 3)):
            part("Foot", toe, 0, 3, toe + 2, 2, 9 + (i == 1), LIGHT)
            part("Foot", toe, 0, 9 + (i == 1), toe + 2, 1, 10 + (i == 1), "claw")
        part("Foot", x - 3, 0, 5, x + 3, 1, 8, blend(SKIN, BELLY, 0.4))
        blot("Arm", [(13, 1, 3.4, 3.6), (18, 1, 4, 4.4), (24, 1, 4.4, 4.6), (26, 1, 3, 3)], 13)
        blot("Forearm", [(9, 1, 4.2, 4.2), (12, 1, 4.4, 4.4), (16, 1, 3.2, 3.2)], 13)
        # Great paws to slap with.
        part("Forearm", 9, 6, -3, 17, 11, 6, blend(SKIN, LIGHT, 0.5))
        for i, finger in enumerate((8, 12, 16)):
            part("Forearm", finger, 3, -1 + i, finger + 2, 8, 2 + i, LIGHT)
            part("Forearm", finger, 2, -1 + i, finger + 2, 4, 2 + i, blend(LIGHT, BELLY, 0.6))


def bogling():
    m = Model("Bogling", PAINTS, 128)
    m.deep, m.still = 3, ("Pelvis", "Spine")
    body(m)
    head(m)
    limbs(m)
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = ready(BONES, Weed=(-4, 0, 0), body=(0, -2.5, -1), Spine=(8, 0, 0), Head=(-6, 0, 0), Jaw=(0, 0, 0), Arm=(-10, 0, 20), Forearm=(-30, 0, -14), l=(9, 0, 1), r=(-9, 0, -1), lt=(0, 26), rt=(0, 26))
pose, solve = poses(READY), solver(BONES, knees=(0.9, 0, 0.8), ball=8)
WALK, RUN = (16, 0.62, 12.0), (12, 0.42, 16.0)


def idle():
    """The cheeks fill, the throat goes, the lids drop once."""
    def at(f):
        t = f / 48
        blink = 16 if f in (30, 31, 32) else 0
        return pose(body=(0.6 * wave(t), -2.5 - 0.5 * wave(t, late=0.2), -1), Spine=(8 + 2 * wave(t), 0, 1.5 * wave(t)), Head=(-6 - 2 * wave(t, late=0.15), 6 * wave(t, late=0.1), -2 * wave(t)), Jaw=(2 + 2 * wave(4 * t), 0, 0), Lid=(blink, 0, 0),
                    Arm=(-10 + 3 * wave(t), 0, 20 + 2 * wave(t, late=0.2)), Forearm=(-30 + 3 * wave(t, late=0.3), 0, -14), Weed=(3 * wave(t), 0, 3 * wave(t, late=0.3)), Flower=(4 * wave(2 * t), 0, 6 * wave(t, late=0.2)))
    return 48, at


def going(gait, high, bob, lean, sway):
    frames, stance, stroke = gait

    def at(f):
        t, p = f / frames, {}
        for foot, s, late in (("l", 1, 0.0), ("r", -1, 0.5)):
            ahead, up, tip = steps(t - late, stance, stroke, high, (10, 26))
            p[foot], p[foot + "t"] = (s * 8.5, up, ahead), (tip, 22)
        side = wave(t, late=0.05)
        return pose(body=(1.6 * side, -3 + bob * wave(2 * t, late=0.1), 0), Pelvis=(0, 5 * wave(t, late=0.25), 5 * side), Spine=(lean + 2 * wave(2 * t, late=0.2), -8 * wave(t, late=0.25), -sway * side), Head=(-lean + 2 - 3 * wave(2 * t, late=0.3), 3 * wave(t, late=0.25), -0.3 * sway * side),
                    Jaw=(4 + 4 * wave(2 * t), 0, 0), Arm=(-8 - 22 * wave(t, late=0.25), 0, 24), Arm_R=(44 * wave(t, late=0.25), 0, 0), Forearm=(-34, 0, -12), Weed=(6 + 6 * wave(2 * t, late=0.3), 0, 6 * side), Flower=(-6 + 8 * wave(2 * t, late=0.3), 0, -8 * side), **p)
    return frames, at


def walk():
    return going(WALK, 3.5, 0.8, 8, 7)


def run():
    return going(RUN, 6, 1.6, 15, 9)


SLAP = (13, 16)


def slap():
    """Rears up with one paw high over its head, and lets it fall with all its weight."""
    wind, rest = SLAP
    drawn = pose(body=(1.5, -2.4, -4), Pelvis=(-4, 14, 0), Spine=(-12, 24, 6), Head=(4, -30, 0), Jaw=(22, 0, 0), Lid=(-6, 0, 0), Arm=(-20, 0, 30), Arm_R=(-130, 0, 16), Forearm=(-40, 0, -10), Forearm_R=(10, 0, 0), Weed=(-10, 0, 0), l=(9.5, 0, 3), r=(-9.5, 0, -3))
    met = pose(body=(-1, -4, 17), Pelvis=(10, -14, 0), Spine=(26, -24, 0), Head=(-20, 30, 0), Jaw=(4, 0, 0), Arm=(30, 0, 34), Arm_R=(-146, 0, 50), Forearm=(-20, 0, -10), Forearm_R=(14, 0, 10), Weed=(24, 0, 0), Flower=(30, 0, 0), l=(9.5, 0, 9), r=(-9, 0, 22), lt=(34, 26))
    low = pose(met, body=(-1, -4.6, 16), Spine=(26, -18, 0), Arm_R=(-100, 0, 44), Weed=(6, 0, 0), Flower=(-10, 0, 0))
    return wind + rest, [(0, READY, "soft"), (wind - 4, drawn, "soft"), (wind - 3, mix(drawn, met, 0.03), "line"), (wind, met, "fall"), (wind + 3, low, "land"), (wind + 7, mix(low, READY, 0.1), "soft"), (wind + rest, READY, "soft")]


def tongue():
    """The mouth wide open while the tongue pulls: it leans back against the weight."""
    open_ = pose(body=(0, -3.6, -3), Spine=(-4, 0, 0), Head=(-16, 0, 0), Jaw=(40, 0, 0), Lid=(-8, 0, 0), Arm=(-46, 0, 30), Forearm=(-50, 0, -20), l=(10, 0, 4), r=(-10, 0, 3))

    def at(f):
        k = min(1.0, f / 3) * min(1.0, (20 - f) / 3)
        p = mix(READY, open_, k)
        return pose(p, body=(p["body"][0], p["body"][1], p["body"][2] + 0.6 * k * wave(f / 5)), Spine=(p["Spine"][0] + 3 * k * wave(f / 5), 0, 0))
    return 20, at


def hit():
    away = pose(body=(0.8, -3.4, -4), Spine=(-14, 12, 8), Head=(-10, 14, -10), Jaw=(18, 0, 0), Lid=(18, 0, 0), Arm=(-40, 0, 44), Forearm=(-50, 0, -20), Flower=(20, 0, 20), l=(9.5, 0, 2), r=(-9.5, 0, -2))
    return 14, [(0, READY, "soft"), (3, away, "land"), (7, mix(away, READY, 0.15), "soft"), (14, READY, "soft")]


def stagger():
    flung = pose(Weed=(-22, 0, 0), body=(0, -2.5, -6), Pelvis=(-8, 0, 0), Spine=(-24, 8, 8), Head=(-16, 12, 10), Jaw=(34, 0, 0), Lid=(20, 0, 0), Arm=(-80, 0, 60), Forearm=(-30, 0, 0), l=(10, 0, 2), r=(-10, 0, -4))

    def low(k):
        return pose(body=(1.6 * k, -4.6, -3), Pelvis=(4, 0, 4 * k), Spine=(10, 6 * k, 8 * k), Head=(4, 14 * k, 14 * k), Jaw=(22 + 5 * k, 0, 0), Lid=(16, 0, 0), Arm=(-34, 0, 38), Forearm=(-30, 0, -10), Weed=(-6, 0, -8 * k), Flower=(20, 0, -14 * k), l=(10.5, 0, 2), r=(-10.5, 0, -2))
    return 48, [(0, READY, "soft"), (4, flung, "land"), (9, low(0.6), "fall"), (16, low(-1), "soft"), (24, low(0.9), "soft"), (32, low(-0.7), "soft"), (39, low(0.2), "soft"), (48, READY, "soft")]


def die():
    """Falls flat on its broad back, all four in the air."""
    reel = pose(body=(0, -2.6, -4), Spine=(-16, 6, 0), Head=(-12, 0, 8), Jaw=(28, 0, 0), Weed=(-20, 0, 0), Lid=(10, 0, 0), Arm=(-70, 0, 50), Forearm=(-30, 0, 0), r=(-9, 2, -4))
    down = pose(body=(0, 0, 0), Spine=(0, 0, 0), Head=(6, 8, 0), Jaw=(26, 0, 0), Lid=(22, 0, 0), Arm=(-60, 0, 64), Forearm=(-30, 0, -10), Weed=(0, 0, 0), l=(12, 4, 5), r=(-12, 5, 3), lt=(-24, 30), rt=(-30, 30), fall=(-88, 0, 0))
    half = pose(mix(reel, down, 0.4), fall=(-34, 0, 0))
    spring = pose(down, fall=(-82, 0, 0), Head=(-8, 6, 0), Arm=(-80, 0, 54))
    return 28, [(0, READY, "soft"), (5, reel, "land"), (10, half, "fall"), (15, down, "line"), (18, spring, "land"), (21, down, "fall"), (28, down, "line")]


CLIPS = dict(Idle=idle, Walk=walk, Run=run, Attack_1=slap, Tongue=tongue, Hit=hit, Stagger=stagger, Die=die)

if __name__ == "__main__":
    beast = Beast("Bogling", BONES, bogling(), solve, CLIPS, {"Idle", "Walk", "Run"}, rolls=("Die",))
    beast.build(128, 4200, (-0.7, -0.5, -0.05), (0.7, 0.5, 1.4))
    wide, far = beast.wide(["Spine"]), beast.reach("Attack_1", SLAP[0])
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {wide:.2f} m wide, slaps {far:.2f} m ahead")
    assert DRAFT or abs(far - 1.6) < 0.4
    beast.finish("bogling", [("Idle", 0, "f"), ("Walk", 4, "q"), ("Run", 3, "l"), ("Attack_1", 9, "q"), ("Attack_1", 13, "l"), ("Tongue", 8, "q"), ("Stagger", 16, "q"), ("Die", 28, "q")], (0, 0, 0.58), 1.2, 52)
