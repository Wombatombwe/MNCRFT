"""The spitter, a lean frog with a sack of poison: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/spitter.py [-- --draft --show=Idle:0:q,Attack_1:14:l]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from two_legs import frame, pair, poses, ready, sided, solver, speed, wave  # noqa: E402
from voxel_beast import DRAFT, SIDES, Beast, Coat, blend, mirrored, mix, steps, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

DARK, SKIN, LIGHT, BELLY = (0.10, 0.20, 0.06), (0.25, 0.42, 0.13), (0.43, 0.58, 0.20), (0.68, 0.70, 0.36)
PAINTS = Coat({
    "dark": ((0.06, 0.10, 0.04), 0.10, 1),
    "mouth": ((0.42, 0.11, 0.14), 0.10, 1),
    "tongue": ((0.70, 0.24, 0.28), 0.08, 0.75),
    "horn": ((0.20, 0.22, 0.10), 0.12, 1),
    "leather": ((0.23, 0.13, 0.07), 0.12, 1),
    "brass": ((0.74, 0.53, 0.17), 0.10, 0.7),
    "sack": ((0.62, 0.82, 0.12), 0.0, 0),
    "sack_light": ((0.86, 1.0, 0.36), 0.0, 0),
    "sack_rim": ((0.42, 0.56, 0.10), 0.08, 0.75),
    "amber": ((1.0, 0.60, 0.06), 0.0, 0),
    "spark": ((1.0, 0.92, 0.55), 0.0, 0),
    "claw": ((0.84, 0.78, 0.58), 0.06, 1),
}, 67)

HIP = (5, 20, 11, 3, -1)
BONES = frame((0, 20, -1), (0, 24, -1), (0, 35, 2), HIP, (9, 34, 24, 0))
BONES += [("Jaw", (0, 37, -1), "Head"), ("Sack", (0, 33, 5), "Spine"), ("Tail_1", (0, 21, -5), "Pelvis"), ("Tail_2", (0, 20, -12), "Tail_1"),
          ("Head_Socket", (0, 46, 2), "Head"), ("Mouth_Socket", (0, 37, 14), "Head"), ("Hit_Socket", (0, 37, 14), "Head")]
BONES += pair("Frill", (9, 41, -1), "Head")


def skin(c, up=0.5, t=0.5, luck=0.5):
    spot = PAINTS.rough(c, 3.5)
    return blend(SKIN, DARK, (spot - 0.55) * 4) if spot > 0.55 else blend(SKIN, LIGHT, (0.45 - spot) * 2)


def body(m):
    def paint(c, up, t, luck):
        x, y, z = c
        if z > 1 and abs(x + 0.5) < 6:
            return blend(BELLY, (0.47, 0.50, 0.24), 0.8 if y % 3 == 0 else 0.25 * PAINTS.rough(c, 3.0))
        return skin(c)
    trunk(m, "Pelvis", [(17, -1, 6, 5), (20, -1, 7.5, 6), (24, -1, 7, 5.5)], paint, None, axis=1, power=2.8)
    trunk(m, "Spine", [(22, -1, 6, 5), (25, -1, 6.5, 5.2), (30, -1, 8, 6.4), (35, -0.5, 8, 6), (37, 0, 6, 5)], paint, None, axis=1, power=2.8)
    # The belt, its one piece of finery.
    for x in range(-8, 8):
        for z in range(-8, 7):
            if x in (-8, 7) or z in (-8, 6):
                for y in (21, 22, 23):
                    m.put("Pelvis", (x, y, z), "leather")
    m.box("Pelvis", -3, 20, 6, 3, 24, 8, "brass")
    m.box("Pelvis", -1, 21, 7, 1, 23, 8, "dark")
    # Thorns down the back.
    for y, far in ((33, 3), (29, 3), (26, 2)):
        m.box("Spine", -1, y, -8 - far, 1, y + 2, -6, "horn")
        mirrored(m, "Spine", 4, y - 1, -9, 5, y + 1, -6, "horn")
    # The sack at its throat glows with what it holds.
    trunk(m, "Sack", [(25, 3, 3, 5.6), (27, 3.5, 5, 7), (31, 3.5, 5.4, 7.4), (34, 3, 4, 6.4), (35, 3, 3, 5.6)],
          lambda c, up, t, luck: "sack_rim" if c[1] in (25, 34) or abs(c[0] + 0.5) > 4 or (PAINTS.rough(c, 2.0) > 0.62) else "sack_light" if 28 <= c[1] <= 31 and abs(c[0] + 0.5) < 3 else "sack", None, axis=1, power=2.4)
    trunk(m, "Tail_1", [(-14, 20, 2.4, 2.4), (-9, 20.5, 3.4, 3.4), (-4, 21, 4, 4)], skin, None, power=2.6)
    trunk(m, "Tail_2", [(-26, 20, 1, 1), (-20, 20, 1.8, 1.8), (-11, 20, 2.6, 2.6)], skin, None, power=2.6)
    for z in (-14, -18, -22):
        m.box("Tail_2", -1, 21, z, 1, 23, z + 2, "horn")


def head(m):
    trunk(m, "Head", [(37, 2, 9.5, 9.5), (40, 2, 10, 10), (43, 1, 9, 8.5), (45, 0, 7.5, 7)], lambda c, up, t, luck: blend(skin(c), LIGHT, 0.3 if c[2] > 8 else 0), None, axis=1, power=3.0)
    m.box("Head", -9, 37, 11, 9, 38, 12, "dark")
    m.box("Head", -8, 36, -4, 8, 37, 10, "mouth")
    mirrored(m, "Head", 2, 40, 11, 3, 41, 13, "dark")
    for x, low in ((1, 35), (4, 34), (7, 35)):
        mirrored(m, "Head", x, low, 10, x + 1, 37, 11, "claw")
    trunk(m, "Jaw", [(33, 1, 7.5, 7.5), (35, 2, 9, 9), (37, 2, 9.4, 9.4)], lambda c, up, t, luck: blend(BELLY, SKIN, 0.6 if abs(c[0] + 0.5) > 7 else 0.2 * PAINTS.rough(c, 3.0)), None, axis=1, power=3.0)
    m.box("Jaw", -7, 36, -4, 7, 37, 9, "mouth")
    m.box("Jaw", -3, 36, -1, 3, 38, 8, "tongue")
    mirrored(m, "Jaw", 7, 37, 9, 8, 39, 10, "claw")
    # Two great eyes in knobs on top, with lids that frown.
    for x in range(3, 10):
        for y in range(43, 50):
            for z in range(0, 8):
                if not (y == 49 and (x in (3, 9) or z in (0, 7))):
                    m.put("Head", (x, y, z), skin((x, y, z)))
                    m.put("Head", (-x - 1, y, z), skin((x, y, z)))
    mirrored(m, "Head", 3, 43, 8, 10, 50, 9, "dark")
    mirrored(m, "Head", 4, 43, 8, 9, 49, 10, "amber")
    for s in (0, 1):
        m.box("Head", 6 if s else -8, 44, 9, 8 if s else -6, 48, 10, "dark")
        m.box("Head", 4 if s else -5, 47, 9, 5 if s else -4, 49, 10, "spark")
    for x, y in ((3, 48), (4, 48), (5, 49), (6, 49), (7, 50), (8, 50), (9, 51)):
        mirrored(m, "Head", x, y, 2, x + 1, y + 2, 11, blend(DARK, SKIN, 0.35))
    for z, high in ((4, 47), (0, 48), (-4, 47)):
        m.box("Head", -1, 44, z - 1, 1, high, z + 1, "horn")
    for name, s in SIDES:
        # Frills for ears: two thorns with skin between.
        m.box(f"Frill_{name}", *sided(s, 8, 40, -3, 12, 42, 0), "horn")
        m.box(f"Frill_{name}", *sided(s, 11, 42, -4, 14, 45, -2), "horn")
        m.box(f"Frill_{name}", *sided(s, 13, 45, -5, 15, 48, -3), "horn")
        m.box(f"Frill_{name}", *sided(s, 8, 42, -3, 11, 45, -2), (0.56, 0.24, 0.16))
        m.box(f"Frill_{name}", *sided(s, 10, 45, -4, 13, 47, -3), (0.56, 0.24, 0.16))
        m.box(f"Frill_{name}", *sided(s, 8, 36, -3, 13, 38, -1), "horn")


def limbs(m):
    for name, s in SIDES:
        x, z = HIP[0], HIP[4]

        def part(bone, *box_and_paint):
            m.box(f"{bone}_{name}", *sided(s, *box_and_paint[:6]), box_and_paint[6])

        def blot(bone, stations, middle, paint=skin):
            trunk(m, f"{bone}_{name}", stations, paint, None, axis=1, power=2.6, middle=s * middle)
        blot("Leg", [(9, z, 3, 3), (13, z, 4, 4.2), (19, z, 4.4, 5), (22, z, 3, 3)], x)
        part("Shin", x - 2, 4, z - 3, x + 2, 12, z + 1, blend(DARK, SKIN, 0.5))
        part("Shin", x - 2, 2, z - 2, x + 2, 4, z + 2, blend(DARK, SKIN, 0.5))
        part("Foot", x - 3, 0, z - 3, x + 3, 2, z + 4, SKIN)
        part("Foot", x - 2, 2, z - 2, x + 2, 4, z + 2, SKIN)
        for i, toe in enumerate((x - 4, x - 1, x + 2)):
            part("Foot", toe, 0, z + 3, toe + 2, 2, z + 8 + (i == 1), LIGHT)
            part("Foot", toe, 0, z + 8 + (i == 1), toe + 2, 1, z + 10 + (i == 1), "claw")
        blot("Arm", [(22, 0, 2.2, 2.4), (27, 0, 2.4, 2.8), (34, 0, 3.2, 3.6), (37, 0, 2.2, 2.4)], 10)
        blot("Forearm", [(15, 0, 3.2, 3), (18, 0, 2.8, 2.8), (25, 0, 2, 2)], 10)
        part("Forearm", 8, 15, 2, 12, 17, 3, "brass")
        part("Forearm", 7, 12, -2, 13, 16, 3, blend(SKIN, LIGHT, 0.5))
        for i, finger in enumerate((7, 9, 11)):
            part("Forearm", finger, 8, 1, finger + 1 + (i == 1), 13, 3, LIGHT)
            part("Forearm", finger, 5, 1, finger + 1, 8, 2, "claw")


def spitter():
    m = Model("Spitter", PAINTS, 128)
    m.deep, m.still, m.loose = 3, ("Pelvis", "Spine"), ("Sack",)
    body(m)
    head(m)
    limbs(m)
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = ready(BONES, **{"Sack@": (0, 0, 0)}, body=(0, -2.5, -2), Pelvis=(8, 0, 0), Spine=(16, 0, 0), Head=(-22, 0, 0), Jaw=(4, 0, 0), Arm=(-22, 0, 14), Forearm=(-46, 0, -8), Tail_1=(8, 0, 0), Tail_2=(22, 0, 0),
              l=(5.5, 0, 3), r=(-5.5, 0, -3), lt=(0, 14), rt=(0, 14))
pose, solve = poses(READY), solver(BONES, knees=(0.4, 0, 1), ball=7)
WALK, RUN = (16, 0.6, 14.0), (12, 0.42, 18.0)


def idle():
    """Rocks its head from side to side, the sack trembles, the claws close and open."""
    def at(f):
        t = f / 48
        return pose(body=(0.7 * wave(t), -2.5 - 0.5 * wave(2 * t, late=0.2), -2), Spine=(16 + 2 * wave(2 * t), 3 * wave(t), 2 * wave(t)), Head=(-22 - 2 * wave(2 * t, late=0.15), 9 * wave(t, late=0.1), 9 * wave(t)), Jaw=(4 + 3 * wave(2 * t, late=0.1), 0, 0),
                    **{"Sack@": (0, 0.4 * wave(2 * t), 0.7 + 0.7 * wave(2 * t, late=0.1))}, Arm=(-22 + 3 * wave(2 * t), 0, 14 + 2 * wave(t)), Forearm=(-46 + 6 * wave(t, late=0.3), 0, -8), Frill=(0, 6 * wave(3 * t), 5 * wave(2 * t)), Tail_1=(8, 9 * wave(t), 0), Tail_2=(22, 14 * wave(t, late=0.15), 0))
    return 48, at


def going(gait, high, bob, lean, sway):
    frames, stance, stroke = gait

    def at(f):
        t, p = f / frames, {}
        for foot, s, late in (("l", 1, 0.0), ("r", -1, 0.5)):
            ahead, up, tip = steps(t - late, stance, stroke, high, (10, 30))
            p[foot], p[foot + "t"] = (s * 5, up, ahead - 1), (tip, 10)
        side = wave(t, late=0.05)
        return pose(body=(1.1 * side, -2.6 + bob * wave(2 * t, late=0.1), -1), Pelvis=(8, 7 * wave(t, late=0.25), 3 * side), Spine=(lean + 2 * wave(2 * t, late=0.2), -12 * wave(t, late=0.25), -sway * side), Head=(-lean - 4 - 3 * wave(2 * t, late=0.3), 6 * wave(t, late=0.25), 6 * side),
                    Jaw=(6 + 4 * wave(2 * t), 0, 0), **{"Sack@": (0, 0.8 * wave(2 * t, late=0.25), 0.5)}, Arm=(-18 - 26 * wave(t, late=0.25), 0, 14), Arm_R=(52 * wave(t, late=0.25), 0, 0), Forearm=(-54, 0, -6),
                    Frill=(0, 14 + 6 * wave(2 * t), 0), Tail_1=(4, -14 * wave(t, late=0.2), 0), Tail_2=(18, -16 * wave(t, late=0.35), 0), **p)
    return frames, at


def walk():
    return going(WALK, 4, 0.7, 18, 4)


def run():
    return going(RUN, 6.5, 1.4, 28, 5)


SPIT = (14, 14)


def spit():
    """The sack swells and the head goes back; then all of it is thrown ahead through an open mouth."""
    wind, rest = SPIT
    fill = pose(body=(0, -2.2, -4), Spine=(2, 0, 0), Head=(-30, 0, 0), Jaw=(0, 0, 0), **{"Sack@": (0, 1, 3.4)}, Arm=(6, 0, 34), Forearm=(-60, 0, -16), Frill=(0, 20, 16), l=(6, 0, 5), r=(-6, 0, -4))
    full = pose(fill, body=(0, -1.8, -6), Spine=(-8, 0, 0), Head=(-32, 0, 0), **{"Sack@": (0, 1.5, 4.6)}, Arm=(16, 0, 40))
    out_ = pose(body=(0, -4, 4), Pelvis=(14, 0, 0), Spine=(30, 0, 0), Head=(-36, 0, 0), Jaw=(44, 0, 0), **{"Sack@": (0, 0.5, -3)}, Arm=(40, 0, 30), Forearm=(-30, 0, -10), Frill=(0, -24, -10), Tail_1=(-16, 0, 0), l=(6, 0, 6), r=(-6, 0, -4), rt=(14, 14))
    after = pose(out_, body=(0, -3.6, 2), Jaw=(30, 0, 0), Spine=(24, 0, 0))
    return wind + rest, [(0, READY, "soft"), (7, fill, "soft"), (wind - 3, full, "soft"), (wind, out_, "fall"), (wind + 3, after, "land"), (wind + 6, mix(after, READY, 0.2), "soft"), (wind + rest, READY, "soft")]


def hit():
    away = pose(body=(0.8, -3, -5), Spine=(-6, 14, 8), Head=(-22, 16, -14), Jaw=(24, 0, 0), **{"Sack@": (0, 0, -1)}, Arm=(-50, 0, 46), Forearm=(-40, 0, -10), Frill=(0, 30, 0), Tail_1=(-14, 10, 0))
    return 14, [(0, READY, "soft"), (3, away, "land"), (7, mix(away, READY, 0.15), "soft"), (14, READY, "soft")]


def stagger():
    flung = pose(body=(0, -2, -7), Pelvis=(-4, 0, 0), Spine=(-20, 8, 8), Head=(-26, 12, 10), Jaw=(36, 0, 0), Arm=(-84, 0, 60), Forearm=(-20, 0, 0), l=(6.5, 0, 3), r=(-6.5, 0, -6))

    def low(k):
        return pose(body=(1.6 * k, -5, -3), Pelvis=(10, 0, 4 * k), Spine=(32, 6 * k, 8 * k), Head=(6, 16 * k, 16 * k), Jaw=(26 + 5 * k, 0, 0), **{"Sack@": (0.5 * k, -1, 0.5)}, Arm=(-40, 0, 22), Forearm=(-50, 0, 0), Frill=(0, 24, -14), Tail_1=(14, -8 * k, 0), l=(7, 0, 4), r=(-7, 0, -3))
    return 48, [(0, READY, "soft"), (4, flung, "land"), (9, low(0.6), "fall"), (16, low(-1), "soft"), (24, low(0.9), "soft"), (32, low(-0.7), "soft"), (39, low(0.2), "soft"), (48, READY, "soft")]


def die():
    """The knees give, and it goes over on its back with the sack gone slack."""
    reel = pose(body=(0, -4, -4), Spine=(-10, 6, 0), Head=(-24, 0, 10), Jaw=(34, 0, 0), Arm=(-80, 0, 50), Forearm=(-20, 0, 0), l=(6, 0, 4))
    down = pose(body=(0, 0, 0), Pelvis=(0, 0, 0), Spine=(0, 0, 0), Head=(-8, 24, 0), Jaw=(28, 0, 0), **{"Sack@": (0, -1, -3)}, Arm=(-14, 0, 72), Forearm=(-20, 0, -10), Frill=(0, 20, 0), Tail_1=(30, 30, 0), Tail_2=(0, 40, 0), l=(7, 2, 5), r=(-7, 0, 1), lt=(-20, 30), rt=(-10, 30), fall=(-88, 0, 0))
    half = pose(mix(reel, down, 0.35), fall=(-34, 0, 0))
    spring = pose(down, fall=(-82, 0, 0), Head=(-16, 20, 0), Arm=(-30, 0, 66))
    return 30, [(0, READY, "soft"), (6, reel, "land"), (12, half, "fall"), (18, down, "line"), (21, spring, "land"), (24, down, "fall"), (30, down, "line")]


CLIPS = dict(Idle=idle, Walk=walk, Run=run, Attack_1=spit, Hit=hit, Stagger=stagger, Die=die)

if __name__ == "__main__":
    beast = Beast("Spitter", BONES, spitter(), solve, CLIPS, {"Idle", "Walk", "Run"}, rolls=("Die",))
    beast.build(128, 4200, (-0.55, -0.55, -0.05), (0.55, 0.9, 1.7))
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {beast.wide(['Spine']):.2f} m wide, mouth {beast.measure('Attack_1', SPIT[0], 'Mouth_Socket') * 1}")
    beast.finish("spitter", [("Idle", 0, "f"), ("Walk", 4, "l"), ("Run", 3, "l"), ("Attack_1", 11, "l"), ("Attack_1", 14, "l"), ("Attack_1", 11, "q"), ("Stagger", 16, "q"), ("Die", 30, "q")], (0, 0, 0.72), 1.35, 52)
