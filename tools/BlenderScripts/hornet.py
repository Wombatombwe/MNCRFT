"""The hornet: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/hornet.py [-- --draft --show=Idle:0:q,Dive:0:l]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from voxel_beast import DRAFT, SIDES, Beast, Coat, Fur, blend, hull, mirrored, mix, track, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402
from winged import pair, poses, ready, solver, wave  # noqa: E402

BLACK, GOLD, WOOL, AMBER = (0.075, 0.06, 0.07), (0.80, 0.47, 0.09), (0.86, 0.66, 0.34), (0.95, 0.62, 0.16)
PAINTS = Coat({
    "black": ((0.075, 0.06, 0.07), 0.10, 0.75),
    "gold": ((0.80, 0.47, 0.09), 0.10, 1),
    "wool": ((0.86, 0.66, 0.34), 0.12, 1),
    "jaw": ((0.34, 0.16, 0.07), 0.10, 0.75),
    "vein": ((0.42, 0.33, 0.22), 0.08, 1),
    "film": ((0.84, 0.80, 0.66), 0.06, 0.75),
    "eye": ((0.95, 0.25, 0.04), 0.0, 0),
    "ember": ((1.0, 0.55, 0.08), 0.0, 0),
    "spark": ((1.0, 0.90, 0.55), 0.0, 0),
    "pupil": ((0.10, 0.03, 0.03), 0.08, 1),
}, 53)

Y = 14
BONES = [("Root", (0, 0, 0), None), ("Body", (0, Y, 0), "Root"), ("Head", (0, Y, 5), "Body"), ("Belly", (0, Y, -6), "Body"), ("Tail", (0, Y - 1, -14), "Belly"),
         ("Head_Socket", (0, Y + 7, 9), "Head"), ("Mouth_Socket", (0, Y - 5, 15), "Head"), ("Hit_Socket", (0, Y - 1, -27), "Tail")]
BONES += pair("Mandible", (3, Y - 5, 12), "Head") + pair("Feeler", (2, Y + 5, 11), "Head") + pair("Wing", (3, Y + 7, 2), "Body") + pair("WingBack", (3, Y + 6, -2), "Body")
for i, (x, z) in enumerate(((4, 3), (5, 0), (4, -3)), 1):
    BONES += pair(f"Leg{i}", (x, Y - 5, z), "Body") + pair(f"Shin{i}", (x + 4, Y - 7, z), f"Leg{i}_")


def body(m):
    def wool(c, up, t, luck):
        if up > 0.82 and abs(c[0] + 0.5) < 3:
            return blend(BLACK, GOLD, 0.15)
        return blend(blend(GOLD, WOOL, up * 0.9 + 0.3 * luck), BLACK, 0.45 if t < 0.25 else 0.0)
    trunk(m, "Body", [(-7, Y, 4, 4), (-5, Y, 7, 6.5), (0, Y + 0.5, 8.3, 7.5), (4, Y, 7, 6.5), (6, Y, 5, 5)], wool, Fur(5, 4, 1.2, 0, 2))

    def bands(c, up, t, luck):
        band = (c[2] + 40) % 6
        return "black" if up < 0.2 or band < 2 or (band == 2 and max(c[0], -1 - c[0]) % 4 < 2) else blend(GOLD, AMBER, up * 0.8)
    # The belly: rings that stand out one behind the other, and a sting with a glow at its root.
    rings = [(-16, Y - 1, 7.5, 7), (-12, Y, 7.8, 7.2), (-9, Y, 6.5, 6), (-7, Y, 3.4, 3.4), (-4, Y, 3, 3)]
    trunk(m, "Belly", rings, bands, None)
    rear = [(-24, Y - 1, 1.6, 1.6), (-21, Y - 1, 4.2, 4), (-17, Y - 1, 6.8, 6.4), (-13, Y - 1, 7, 6.6), (-12, Y - 1, 5, 5)]
    trunk(m, "Tail", rear, bands, None)
    for z in (-10, -16):
        _, w, h = hull(rings, z + 0.5)
        mirrored(m, "Belly", int(w), Y - 2, z, int(w) + 1, Y + 3, z + 2, "black")
    m.box("Tail", -2, Y - 2, -24, 2, Y + 1, -22, "ember")
    m.box("Tail", -1, Y - 2, -26, 1, Y, -24, "ember")
    m.box("Tail", 0, Y - 2, -29, 1, Y - 1, -26, "spark")
    m.box("Tail", -1, Y - 2, -28, 0, Y - 1, -26, "ember")


def head(m):
    def mask(c, up, t, luck):
        x, y, z = c
        side = abs(x + 0.5)
        return "gold" if (side < 2.6 and y > Y - 2) or y > Y + 5 else blend(GOLD, AMBER, 0.6) if y < Y - 2 else "black"
    trunk(m, "Head", [(4, Y, 5, 5), (6, Y, 8, 6.8), (10, Y, 8, 6.8), (13, Y - 0.5, 6, 5.5), (14, Y - 1, 5, 4.5)], mask, None, power=3.2)
    # Two great eyes round the sides of the head.
    for x0, x1, y0, y1, z0, z1, paint in ((3, 9, Y - 2, Y + 5, 9, 14, "eye"), (4, 8, Y - 3, Y + 6, 9, 13, "eye"), (3, 8, Y - 1, Y + 4, 14, 15, "eye"), (8, 10, Y - 1, Y + 4, 8, 12, "eye")):
        mirrored(m, "Head", x0, y0, z0, x1, y1, z1, paint)
    for s in (0, 1):
        m.box("Head", 4 if s else -6, Y, 14, 6 if s else -4, Y + 3, 15, "pupil")
        m.box("Head", 3 if s else -4, Y + 3, 14, 4 if s else -3, Y + 4, 15, "spark")
        m.box("Head", 6 if s else -8, Y - 1, 14, 8 if s else -6, Y, 15, "ember")
    # Brows, as if it frowned.
    for x, y in ((1, 3), (2, 4), (3, 4), (4, 5), (5, 5), (6, 6), (7, 6)):
        mirrored(m, "Head", x, Y + y, 10, x + 1, Y + y + 2, 16, "black")
    m.box("Head", -3, Y - 5, 12, 3, Y - 2, 15, blend(GOLD, AMBER, 0.9))
    m.box("Head", -1, Y + 1, 13, 1, Y + 5, 15, "gold")
    for name, s in SIDES:
        def part(bone, x0, y0, z0, x1, y1, z1, paint):
            m.box(f"{bone}_{name}", *((x0, y0, z0, x1, y1, z1) if s > 0 else (-x1, y0, z0, -x0, y1, z1)), paint)
        part("Mandible", 2, Y - 7, 11, 5, Y - 4, 16, "jaw")
        part("Mandible", 1, Y - 7, 15, 4, Y - 5, 18, "jaw")
        part("Mandible", 0, Y - 7, 17, 2, Y - 6, 19, "black")
        part("Feeler", 1, Y + 5, 10, 3, Y + 10, 12, "black")
        part("Feeler", 2, Y + 9, 11, 4, Y + 11, 17, "black")
        part("Feeler", 2, Y + 8, 16, 4, Y + 10, 19, "gold")


def wings(m):
    def sheet(bone, s, x0, x1, y, front, back, veins):
        for x in range(x0, x1):
            k = (x + 0.5 - x0) / (x1 - x0)
            a, b = round(front(k)), round(back(k))
            for z in range(b, a):
                rim = z == a - 1 or (z == b and k > 0.25) or x == x1 - 1
                line = rim or any(abs(z + 0.5 - (b + (a - b) * (at + lean * k))) < 0.55 for at, lean in veins) or (x - x0) in (9, 15) and z > b + 1
                m.put(bone, (x if s > 0 else -x - 1, y, z), "vein" if line else "film")
                if z >= a - 2 and k < 0.8:
                    m.put(bone, (x if s > 0 else -x - 1, y + 1, z), "jaw")
    for name, s in SIDES:
        sheet(f"Wing_{name}", s, 3, 26, Y + 7, lambda k: 4 + 1.5 * k - 5 * max(0, k - 0.7) ** 2 * 11, lambda k: 0 - 9 * min(1, k * 1.6) + 9 * max(0, k - 0.72) ** 2 * 12, ((0.62, 0.1), (0.3, 0.05)))
        sheet(f"WingBack_{name}", s, 3, 19, Y + 5, lambda k: -2 - 1.0 * k - 8 * max(0, k - 0.7) ** 2 * 8, lambda k: -4 - 8 * min(1, k * 1.7) + 7 * max(0, k - 0.7) ** 2 * 11, ((0.5, 0.1),))


def legs(m):
    for name, s in SIDES:
        for i, (x, z) in enumerate(((4, 3), (5, 0), (4, -3)), 1):
            def part(bone, x0, y0, z0, x1, y1, z1, paint):
                m.box(f"{bone}{i}_{name}", *((x0, y0, z0, x1, y1, z1) if s > 0 else (-x1, y0, z0, -x0, y1, z1)), paint)
            part("Leg", x - 1, Y - 7, z - 1, x + 5, Y - 5, z + 1, "gold")
            part("Shin", x + 3, Y - 12, z - 1, x + 5, Y - 6, z + 1, "black")
            part("Shin", x + 3, Y - 14, z, x + 4, Y - 12, z + 1, "jaw")


def hornet():
    m = Model("Hornet", PAINTS, 128)
    m.deep, m.still = 3, ("Body", "Head")
    body(m)
    head(m)
    wings(m)
    legs(m)
    return m


# ------------------------------------------------------------------------------------------------- movements
LIMBS = dict(Leg1=(0, 30, 24), Leg2=(0, 0, 20), Leg3=(0, -34, 24), Shin1=(0, 0, -30), Shin2=(0, 0, -24), Shin3=(0, 0, -34))
READY = ready(BONES, body=(0, 3, 0), Body=(-12, 0, 0), Head=(14, 0, 0), Belly=(-14, 0, 0), Tail=(-16, 0, 0), Mandible=(0, 0, 0), Wing=(0, 10, 12), WingBack=(0, 14, 4), **LIMBS)
pose, solve = poses(READY), solver(BONES)


def buzz(f, rest=14):
    """One stroke in two frames: so fast that it is only a flicker."""
    up = 1 if f % 2 else -1
    return dict(Wing=(8 * up, 10, rest + 32 * up), WingBack=(6 * up, 14, rest - 6 + 26 * up))


def idle():
    """Hangs and twitches; the belly pumps, the jaws work, a feeler tests the air."""
    def at(f):
        t = f / 48
        jerk = 1.2 * wave(3 * t) * wave(t)
        return pose(body=(jerk, 3 + 0.9 * wave(2 * t) + 0.3 * wave(8 * t), 0.5 * wave(3 * t)), Body=(-12 + 2 * wave(2 * t), 3 * wave(t), 3 * wave(3 * t)), Head=(14 - 2 * wave(2 * t), 8 * wave(t, late=0.1), 5 * wave(t)),
                    Belly=(-14 + 4 * wave(4 * t), 0, 0), Tail=(-16 + 6 * wave(4 * t, late=0.1), 0, 0), Mandible=(0, 9 * abs(wave(4 * t)), 0), Feeler=(8 * wave(3 * t), 6 * wave(2 * t), 0), Feeler_R=(-10 * wave(2 * t), 0, 0),
                    **{**LIMBS, "Leg1": (0, 30, 24 + 4 * wave(2 * t)), "Leg3": (0, -34, 24 - 4 * wave(2 * t))}, **buzz(f))
    return 48, at


def fly():
    def at(f):
        t = f / 8
        return pose(body=(0, 3 + 0.6 * wave(t), 0), Body=(10 + 1.5 * wave(t), 0, 2 * wave(t)), Head=(-6, 0, 0), Belly=(-8 + 3 * wave(t, late=0.1), 0, 0), Tail=(-12 + 4 * wave(t, late=0.2), 0, 0), Mandible=(0, 4, 0), Feeler=(-26, 0, 0),
                    **{**LIMBS, "Leg1": (0, 56, 16), "Leg2": (0, 40, 10), "Leg3": (0, 20, 14)}, **buzz(f, 8))
    return 8, at


STING = dict(body=(0, 8, 0), Body=(-36, 0, 0), Head=(32, 0, 0), Belly=(-70, 0, 0), Tail=(-58, 0, 0), Mandible=(0, 16, 0), Feeler=(-40, 0, 0), Leg1=(0, 10, 50), Leg2=(0, 20, 46), Leg3=(0, 30, 40), Shin1=(0, 0, -70), Shin2=(0, 0, -70), Shin3=(0, 0, -70))


def dive():
    """The belly is bent forwards under it, the sting ahead of all."""
    def at(f):
        t = f / 8
        return pose(**{**STING, "Body": (-36, 0, 3 * wave(t)), "Tail": (-58 + 3 * wave(2 * t), 0, 0), **buzz(f, 24)})
    return 8, at


def sting():
    """The thrust at the end of the dive, and back into the air."""
    met = pose(**{**STING, "body": (0, 9, 5), "Body": (-54, 0, 0), "Head": (46, 0, 0), "Belly": (-74, 0, 0), "Tail": (-44, 0, 0), "Mandible": (0, 24, 0)})
    after = pose(body=(0, 9, -2), Body=(-34, 0, 0), Head=(26, 0, 0), Belly=(-4, 0, 0), Tail=(10, 0, 0), Mandible=(0, 8, 0))
    keys = [(0, pose(**STING), "line"), (2, met, "fall"), (4, mix(met, pose(**STING), 0.4), "soft"), (8, after, "land"), (14, READY, "soft")]
    return 14, lambda f: {**track(keys, f), **buzz(f)}


def hit():
    away = pose(body=(1, 9, -3), Body=(-34, 12, 18), Head=(4, 14, -16), Belly=(-36, 0, 0), Tail=(-40, 0, 0), Mandible=(0, 26, 0), Feeler=(-40, 0, 0))
    keys = [(0, READY, "soft"), (3, away, "land"), (7, mix(away, READY, 0.2), "soft"), (14, READY, "soft")]
    return 14, lambda f: {**track(keys, f), **buzz(f, 30)}


def stagger():
    """Near the ground, one pair of wings out of time with the other, the belly hanging."""
    def at(f):
        k = min(1.0, f / 5) * min(1.0, (48 - f) / 8)
        t = f / 12
        low = pose(body=(2.2 * wave(t / 2), 1.6 + wave(t), -1), Body=(-18 + 8 * wave(t), 14 * wave(t / 2), 16 * wave(t / 2, late=0.1)), Head=(30, 16 * wave(t / 2, late=0.15), 18 * wave(t / 2, late=0.2)), Belly=(-4 + 6 * wave(t), 0, 0), Tail=(-8, 0, 0),
                   Mandible=(0, 20, 0), Feeler=(40, 0, 0), Leg1=(0, 30, 10), Leg2=(0, 0, 6), Leg3=(0, -34, 10), **buzz(f, 20))
        low["Wing_R"], low["WingBack_R"] = (0, 0, 24 * wave(f / 3)), (0, 0, 20 * wave(f / 3))
        made = mix(READY, low, k * k * (3 - 2 * k))
        return {**made, "Wing": low["Wing"], "WingBack": low["WingBack"]}
    return 48, at


def die():
    """A last spin, then on its back with all legs drawn in."""
    spin = pose(Body=(-20, 40, 0), Head=(0, 0, 20), Belly=(-30, 0, 0), Mandible=(0, 24, 0), fall=(0, 50, 90), air=(3,))
    down = pose(Body=(0, 0, 0), Head=(14, 10, 0), Belly=(-20, 0, 0), Tail=(-24, 0, 0), Mandible=(0, 20, 0), Feeler=(50, 0, 0), Wing=(0, 16, 2), WingBack=(0, 24, 0), Leg1=(0, 10, 60), Leg2=(0, 0, 60), Leg3=(0, -10, 60), Shin1=(0, 0, -100), Shin2=(0, 0, -100), Shin3=(0, 0, -100), fall=(0, 70, 176))
    curl = pose(down, Belly=(-44, 0, 0), Tail=(-56, 0, 0), Shin1=(0, 0, -130), Shin2=(0, 0, -124), Shin3=(0, 0, -130), Mandible=(0, 4, 0))
    twitch = pose(curl, Belly=(-30, 0, 0), Leg2=(0, 0, 40))
    keys = [(0, pose(air=(3,)), "soft"), (5, spin, "line"), (10, down, "line"), (15, curl, "soft"), (18, twitch, "land"), (24, curl, "soft")]
    return 24, lambda f: {**track(keys, f), **(buzz(f) if f < 9 else {})}


CLIPS = dict(Idle=idle, Run=fly, Dive=dive, Attack_1=sting, Hit=hit, Stagger=stagger, Die=die)

if __name__ == "__main__":
    beast = Beast("Hornet", BONES, hornet(), solve, CLIPS, {"Idle", "Run", "Dive"}, rolls=("Die",), flies=("Idle", "Run", "Dive", "Attack_1", "Hit", "Stagger"))
    beast.build(128, 4200, (-0.9, -0.65, -0.05), (0.9, 0.95, 0.9))
    print(f"   is {beast.wide(['Body']):.2f} m wide, stings {beast.measure('Attack_1', 2, 'Hit_Socket').z:.2f} m ahead")
    beast.finish("hornet", [("Idle", 0, "f"), ("Idle", 13, "q"), ("Run", 1, "l"), ("Run", 4, "q"), ("Dive", 1, "l"), ("Attack_1", 2, "q"), ("Stagger", 16, "q"), ("Die", 24, "q")], (0, 0, 0.5), 1.0, 46)
