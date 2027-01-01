"""The snapper, a flower with teeth that is rooted to its place: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/snapper.py [-- --draft --show=Idle:0:q,Attack_1:14:l]
"""
import math
import os
import sys

from mathutils import Quaternion, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from many_legs import moving, plus  # noqa: E402
from voxel_beast import DRAFT, SIDES, Beast, Coat, blend, mix, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402
from winged import pair, poses, ready, solver as turned, wave  # noqa: E402

DARK, LEAF, LIGHT, VEIN = (0.065, 0.14, 0.05), (0.15, 0.31, 0.085), (0.28, 0.47, 0.13), (0.50, 0.66, 0.24)
WINE, RED, PINK = (0.29, 0.035, 0.09), (0.58, 0.075, 0.17), (0.82, 0.26, 0.36)
PAINTS = Coat({
    "dark": ((0.045, 0.03, 0.03), 0.10, 1),
    "gum": ((0.74, 0.20, 0.30), 0.10, 1),
    "throat": ((0.25, 0.03, 0.07), 0.10, 1),
    "tooth": ((0.92, 0.86, 0.66), 0.05, 1),
    "thorn": ((0.62, 0.44, 0.24), 0.08, 1),
    "ember": ((0.95, 0.40, 0.03), 0.0, 0),
    "amber": ((1.0, 0.70, 0.10), 0.0, 0),
    "spark": ((1.0, 0.96, 0.70), 0.0, 0),
}, 113)

# The stem in four pieces, straight up when at rest in the file; poses bend it.
PIECE = 9
BONES = [("Root", (0, 0, 0), None), ("Body", (0, 2, 0), "Root"), ("Stem_1", (0, 3, 0), "Body"), ("Stem_2", (0, 12, 0), "Stem_1"), ("Stem_3", (0, 21, 0), "Stem_2"), ("Stem_4", (0, 30, 0), "Stem_3"),
         ("Head", (0, 38, 0), "Stem_4"), ("Jaw", (0, 38, 2), "Head")]
BONES += pair("LeafFront", (4, 3, 5), "Body") + pair("LeafBack", (4, 3, -5), "Body") + pair("Frill", (7, 42, -3), "Head")
BONES += [("Crest", (0, 46, -4), "Head"), ("Head_Socket", (0, 48, 0), "Head"), ("Mouth_Socket", (0, 39, 16), "Head"), ("Hit_Socket", (0, 39, 21), "Head")]


def green(c, bright=0.0):
    spot = PAINTS.rough(c, 3.0)
    return blend(blend(LEAF, DARK, (spot - 0.5) * 2.4) if spot > 0.5 else blend(LEAF, LIGHT, (0.5 - spot) * 2), VEIN, bright)


def flesh(c, bright=0.0):
    """Deep red with pale freckles."""
    if PAINTS.rough((c[0] * 1.3, c[1] * 1.3, c[2] * 1.3), 1.7) > 0.72:
        return PINK
    spot = PAINTS.rough(c, 4.0)
    return blend(blend(RED, WINE, (spot - 0.45) * 2.6) if spot > 0.45 else RED, PINK, bright)


def stem(m):
    trunk(m, "Body", [(0, 0, 7.5, 7.5), (2, 0, 6.6, 6.6), (5, 0, 4, 4)], lambda c, up, t, luck: green(c), None, axis=1, power=2.6)
    for i, (r, y0) in enumerate(((4.2, 2), (3.8, 11), (3.4, 20), (3.2, 29)), 1):
        trunk(m, f"Stem_{i}", [(y0, 0, r, r), (y0 + PIECE + 1, 0, r - 0.3, r - 0.3)], lambda c, up, t, luck: VEIN if (c[0] + c[1] // 2) % 6 == 0 else green(c), None, axis=1, power=3)
        # A thin core reaches into the next piece, so that no gap shows when the stem is drawn out.
        m.box(f"Stem_{i}", -2, y0 + PIECE, -2, 2, y0 + PIECE + 9, 2, LEAF)
        for k, (x, z) in enumerate((((3, -1), (-5, 0), (-1, -5)), ((-5, -2), (0, 3), (3, 0)))[i % 2]):
            m.box(f"Stem_{i}", x, y0 + 2 + 3 * k, z, x + 2, y0 + 4 + 3 * k, z + 2, "thorn")


def leaf(m, bone, x0, z0, dx, dz, long, wide):
    """A broad leaf that lies on the ground and lifts its tip."""
    norm = math.hypot(dx, dz)
    dx, dz = dx / norm, dz / norm
    for x in range(-30, 30):
        for z in range(-30, 30):
            a, b = x // 2 * 2 + 1 - x0, z // 2 * 2 + 1 - z0
            along, side = a * dx + b * dz, abs(a * -dz + b * dx)
            if not 0 <= along <= long:
                continue
            k = along / long
            if side > wide * math.sin(math.pi * min(1.0, 0.12 + 0.88 * k)) ** 0.7:
                continue
            y = 2 + round(2.4 * math.sin(k * 2.6))
            rib = side < 1.1 or (along - side * 0.8) % 5 < 1
            m.put(bone, (x, y, z), VEIN if rib else green((x, y, z)))
            if side < 2:
                m.put(bone, (x, y - 1, z), DARK)


def head(m):
    """Two halves like a trap: freckled red above and below, pale gums, long teeth; two eyes that shine on its brow."""
    for x in range(-13, 13):
        for z in range(-9, 20):
            for y in range(27, 50):
                a, d = (x + 0.5) / 12.4, (z + 0.5 - 5) / 13.4
                b = (y + 0.5 - 39) / 10.5
                far = abs(a) ** 2.9 + abs(d) ** 2.9 + abs(b) ** 2.9
                inner = abs((x + 0.5) / 10) ** 4 + abs((z + 0.5 - 6) / 11.5) ** 4 + abs((y + 0.5 - 39) / 6.0) ** 4
                if far > 1 or (inner < 1 and z > -5 and y > 33):
                    continue
                if y >= 39:
                    m.put("Head", (x, y, z), "gum" if inner < 1.45 and y < 46 and z > -5 else "gum" if y == 39 else green((x, y, z), 0.15) if z < -5 else flesh((x, y, z)))
                elif y >= 30:
                    m.put("Jaw", (x, y, z), "gum" if y == 38 or inner < 1.4 and y > 32 else green((x, y, z), 0.15) if z < -4 else flesh((x, y, z), 0.12))
    m.box("Jaw", -3, 33, 0, 3, 35, 14, PINK)
    # Teeth all round the rim, those ahead the longest.
    for x, z, long in ((-10, 5, 3), (-9, 11, 5), (-6, 15, 6), (-1, 17, 4), (4, 15, 6), (7, 11, 5), (8, 5, 3)):
        m.box("Head", x, 39 - long + 1, z, x + 2, 40, z + 2, "tooth")
        m.box("Head", x + (x < 0), 39 - long, z, x + 1 + (x < 0), 39 - long + 1, z + 1, "tooth")
    for x, z, long in ((-10, 8, 3), (-7, 13, 4), (-4, 16, 5), (2, 16, 5), (5, 13, 4), (8, 8, 3)):
        m.box("Jaw", x, 37, z, x + 2, 38 + long - 1, z + 2, "tooth")
        m.box("Jaw", x + (x < 0), 38 + long - 1, z, x + 1 + (x < 0), 38 + long, z + 1, "tooth")
    for name, s in SIDES:
        def block(x0, y0, z0, x1, y1, z1, paint, s=s):
            m.box("Head", x0 if s > 0 else -x1, y0, z0, x1 if s > 0 else -x0, y1, z1, paint)
        # Eyes like dewdrops, each below a small leaf.
        block(2, 44, 9, 9, 50, 16, "dark")
        block(3, 44, 10, 8, 49, 17, "amber")
        block(4, 44, 16, 7, 47, 18, "dark")
        m.box("Head", 3 if s > 0 else -5, 47, 16, 5 if s > 0 else -3, 49, 18, "spark")
        block(2, 49, 8, 10, 51, 18, LIGHT)
        block(3, 51, 8, 9, 52, 14, LEAF)
        # A frill of petals behind the head.
        for k, (x0, y0, x1, y1) in enumerate(((7, 41, 15, 47), (9, 45, 19, 50), (6, 33, 14, 38))):
            m.box(f"Frill_{name}", x0 if s > 0 else -x1, y0, -7 + k, x1 if s > 0 else -x0, y1, -4 + k, flesh((x0, y0, 0), 0.3 * (k == 1)) if k != 2 else LIGHT)
        m.box(f"Frill_{name}", 17 if s > 0 else -20, 47, -6, 20 if s > 0 else -17, 51, -4, PINK)
    for x0, x1, y1, z0, z1, paint in ((-3, 3, 54, -6, -2, LIGHT), (-2, 2, 58, -8, -4, LEAF), (-1, 1, 62, -10, -6, VEIN)):
        m.box("Crest", x0, 46, z0, x1, y1, z1, paint)


def snapper():
    m = Model("Snapper", PAINTS, 256)
    stem(m)
    leaf(m, "LeafFront_L", 4, 4, 1, 0.8, 21, 6)
    leaf(m, "LeafFront_R", -4, 4, -1, 0.8, 21, 6)
    leaf(m, "LeafBack_L", 4, -4, 1, -0.7, 18, 5)
    leaf(m, "LeafBack_R", -4, -4, -1, -0.7, 18, 5)
    head(m)
    return m


# ------------------------------------------------------------------------------------------------- movements
# The stem stands in an S: back, then forward.
READY = ready(BONES, Stem_1=(-14, 0, 0), Stem_2=(-16, 0, 0), Stem_3=(30, 0, 0), Stem_4=(26, 0, 0), Head=(-20, 0, 0), Jaw=(12, 0, 0), stretch=(0,))
pose, turned_ = poses(READY), turned(BONES)


def solve(p):
    """Stretch draws the pieces of the stem apart, as if it grew for a moment."""
    turns, places = turned_(p)
    for i, parent in ((2, "Stem_1"), (3, "Stem_2"), (4, "Stem_3")):
        places[f"Stem_{i}"] = turns[parent] @ Vector((0, p["stretch"][0], 0))
    places["Head"] = turns["Stem_4"] @ Vector((0, p["stretch"][0], 0))
    return turns, places


SWAY = dict(Stem_1=(1, 0.0, (2, 0, 4)), Stem_2=(1, 0.15, (3, 0, 5)), Stem_3=(1, 0.3, (3, 0, 5)), Stem_4=(1, 0.4, (3, 4, 4)), Head=(1, 0.5, (4, 6, 5)), Jaw=(2, 0.2, (6, 0, 0)), Frill=(2, 0.1, (0, 8, 0)), Crest=(2, 0.3, (7, 0, 0)), LeafFront=(1, 0.2, (0, 0, 2)), LeafBack=(1, 0.5, (0, 0, 2)))


def idle():
    return 60, lambda f: moving(READY, SWAY, f / 60)


def walk():
    """It never goes anywhere, but leans after its prey."""
    return 24, lambda f: moving(READY, SWAY, f / 24)


def sleep():
    """Hangs its head like any other withered flower."""
    hang = pose(Stem_1=(-4, 0, 0), Stem_2=(6, 0, 0), Stem_3=(40, 0, 0), Stem_4=(62, 0, 0), Head=(44, 0, 6), Jaw=(0, 0, 0), Frill=(0, -24, 0), Crest=(20, 0, 0))
    return 72, lambda f: plus(hang, Stem_2=(1.5 * wave(f / 72), 0, 2 * wave(f / 72)), Stem_4=(2 * wave(f / 72, late=0.2), 0, 2 * wave(f / 72, late=0.2)), Head=(2 * wave(f / 72, late=0.3), 0, 4 * wave(f / 72, late=0.35)))


SNAP = (14, 22)


def snap():
    """Coils back like a snake with the trap wide open, darts out to the full length of its stem, and holds on."""
    wind, rest = SNAP
    drawn = pose(Stem_1=(-34, 0, 0), Stem_2=(-34, 0, 0), Stem_3=(44, 0, 0), Stem_4=(42, 0, 0), Head=(-36, 0, 0), Jaw=(56, 0, 0), Frill=(0, 24, 10), Crest=(-20, 0, 0), stretch=(-1,))
    met = pose(Stem_1=(48, 0, 0), Stem_2=(26, 0, 0), Stem_3=(2, 0, 0), Stem_4=(-12, 0, 0), Head=(-62, 0, 0), Jaw=(4, 0, 0), Frill=(0, -30, 0), Crest=(40, 0, 0), LeafBack=(0, 0, 10), stretch=(7,))
    held = plus(met, Head=(6, 0, 8), Stem_2=(3, 0, 0), stretch=(-0.5,))
    tug = plus(met, Head=(-4, 0, -9), Stem_2=(-4, 0, 0), stretch=(0.5,))
    return wind + rest, [(0, READY, "soft"), (wind - 5, drawn, "soft"), (wind - 3, plus(drawn, Head=(-3, 0, 0)), "soft"), (wind, met, "fall"), (wind + 3, held, "soft"), (wind + 6, tug, "soft"), (wind + 9, held, "soft"), (wind + 16, mix(held, READY, 0.75), "soft"), (wind + rest, READY, "soft")]


def hit():
    away = plus(READY, Stem_1=(-14, 0, 6), Stem_2=(-10, 0, 8), Head=(-14, 16, -16), Jaw=(24, 0, 0), Frill=(0, 20, 0), Crest=(-20, 0, 0))
    return 14, [(0, READY, "soft"), (3, away, "land"), (7, mix(away, READY, 0.15), "soft"), (14, READY, "soft")]


def stagger():
    flung = plus(READY, Stem_1=(-22, 0, 0), Stem_2=(-18, 0, 0), Stem_3=(-10, 0, 0), Head=(-24, 10, 10), Jaw=(40, 0, 0), Frill=(0, 24, 0))

    def low(k):
        return pose(Stem_1=(6, 0, 8 * k), Stem_2=(20, 0, 10 * k), Stem_3=(34, 0, 10 * k), Stem_4=(30, 0, 8 * k), Head=(-20, 10 * k, 16 * k), Jaw=(36 + 5 * k, 0, 0), Frill=(0, -14, 0), Crest=(16, 0, 10 * k))
    return 48, [(0, READY, "soft"), (4, flung, "land"), (11, low(0.6), "fall"), (18, low(-1), "soft"), (25, low(0.9), "soft"), (32, low(-0.7), "soft"), (39, low(0.2), "soft"), (48, READY, "soft")]


def die():
    """Stands up in one last cry, withers and falls aside its full length."""
    cry = pose(Stem_1=(-8, 0, 0), Stem_2=(-8, 0, 0), Stem_3=(4, 0, 0), Stem_4=(4, 0, 0), Head=(-40, 0, 10), Jaw=(54, 0, 0), Frill=(0, 24, 0), stretch=(1.5,))
    down = pose(Stem_1=(12, 20, -26), Stem_2=(10, 0, -24), Stem_3=(4, 0, -18), Stem_4=(0, 0, -20), Head=(-16, 20, 10), Jaw=(20, 0, 0), Frill=(0, -20, 0), Crest=(30, 0, 0))
    half = mix(cry, down, 0.4)
    return 30, [(0, READY, "soft"), (7, cry, "land"), (12, half, "fall"), (17, down, "line"), (20, plus(down, Stem_1=(0, 0, 4), Head=(-6, 0, -8)), "land"), (23, down, "fall"), (30, plus(down, Jaw=(-10, 0, 0)), "soft")]


CLIPS = dict(Idle=idle, Walk=walk, Attack_1=snap, Sleep=sleep, Hit=hit, Stagger=stagger, Die=die)

if __name__ == "__main__":
    beast = Beast("Snapper", BONES, snapper(), solve, CLIPS, {"Idle", "Walk", "Sleep"}, digs=("Die",))
    beast.build(256, 4200, (-0.8, -0.8, -0.05), (0.8, 0.8, 2.0))
    far = beast.reach("Attack_1", SNAP[0])
    print(f"   head is {beast.wide(['Head']):.2f} m wide, snaps {far:.2f} m ahead, lies at {min(c[:, 1].min() for c in beast.corners(*beast.pose('Die', die()[1][-1][1])).values()) / 32:.2f} m")
    beast.finish("snapper", [("Idle", 0, "f"), ("Sleep", 0, "q"), ("Attack_1", 9, "l"), ("Attack_1", 9, "q"), ("Attack_1", 14, "l"), ("Attack_1", 14, "q"), ("Stagger", 18, "q"), ("Die", 30, "q")], (0, 0, 0.75), 1.6, 50)
