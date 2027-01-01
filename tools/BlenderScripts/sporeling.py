"""The sporeling, a mushroom that waddles and dusts everything with spores: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/sporeling.py [-- --draft --show=Idle:0:q,Attack_1:13:l]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from two_legs import falling, frame, going, idling, mix, plus, poses, ready, reeling, sided, solver, speed, struck  # noqa: E402
from voxel_beast import DRAFT, SIDES, Beast, Coat, blend, drawn, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

DARK, STEM, PALE = (0.45, 0.37, 0.28), (0.74, 0.66, 0.52), (0.90, 0.85, 0.73)
NIGHT, CAP, LILAC = (0.13, 0.055, 0.22), (0.29, 0.12, 0.46), (0.52, 0.29, 0.70)
PAINTS = Coat({
    "dark": ((0.06, 0.03, 0.09), 0.10, 1),
    "gill": ((0.60, 0.42, 0.68), 0.06, 1),
    "gill_dark": ((0.30, 0.17, 0.40), 0.08, 1),
    "violet": ((0.50, 0.14, 0.90), 0.0, 0),
    "glow": ((0.80, 0.46, 1.0), 0.0, 0),
    "spark": ((0.98, 0.88, 1.0), 0.0, 0),
}, 127)
LETTERS = {"k": "dark", "v": "violet", "V": "glow", "W": "spark"}

HIP = (5, 8, 5, 2, 0)
BONES = frame((0, 7, 0), (0, 11, 0), (0, 20, 0), HIP, (8, 19, 14, 0))
BONES += [("Cap", (0, 30, 0), "Head"), ("Sprout", (9, 37, 5), "Cap"), ("Head_Socket", (0, 43, 0), "Cap"), ("Mouth_Socket", (0, 23, 9), "Head"), ("Hit_Socket", (-10, 8, 2), "Forearm_R")]
SPOTS = ((12, 33, 7, 2.6), (3, 34, 12, 3.0), (-8, 33, 11, 2.3), (-13, 34, 0, 2.8), (-4, 40, 6, 2.6), (6, 40, -2, 3.0), (-6, 40, -6, 2.2), (0, 33, -13, 3.0), (10, 34, -10, 2.4), (-11, 33, -9, 2.2), (1, 43, 1, 1.8))


def flesh(c, bright=0.0):
    fold = PAINTS.rough((c[0] * 1.6, c[1] * 0.5, c[2] * 1.6), 3.0)
    return blend(blend(STEM, DARK, (fold - 0.55) * 2.2) if fold > 0.55 else blend(STEM, PALE, (0.5 - fold) * 1.6), PALE, bright)


def sporeling():
    m = Model("Sporeling", PAINTS, 128)
    m.deep, m.still = 3, ("Pelvis", "Spine")
    trunk(m, "Pelvis", [(5, 0, 7, 6.4), (8, 0, 9, 8), (12, 0, 8.4, 7.6)], lambda c, up, t, luck: flesh(c), None, axis=1, power=2.7)
    trunk(m, "Spine", [(11, 0, 8.4, 7.6), (16, 0, 7.4, 6.6), (21, 0, 7, 6)], lambda c, up, t, luck: flesh(c), None, axis=1, power=2.7)
    # A torn ring round the neck.
    for x in range(-11, 11):
        for z in range(-10, 10):
            far = math.hypot((x + 0.5) / 10.4, (z + 0.5) / 9.4)
            if far < 1:
                low = 17 + (x * 5 + z * 3) % 4 // 2 if far > 0.8 else 19
                for y in range(low, 21):
                    m.put("Spine", (x, y, z), blend(PALE, STEM, 0.5 * (y == low)))
    trunk(m, "Head", [(20, 0, 7.4, 6.6), (25, 0, 8, 7.2), (31, 0, 7.4, 6.6)], lambda c, up, t, luck: flesh(c, 0.25), None, axis=1, power=2.9)
    # Round dark eyes with light in them, a small mouth that gapes.
    drawn(m, "Head", [".VVVV....VVVV.", "VVWWV....VWWVV", "VVWkV....VkWVV", "VVkkV....VkkVV", "vVkkv....vkkVv", ".vvv......vvv.", ".....kkkk.....", "....kkvvkk....", ".....kkkk....."], -7, 30, 6, LETTERS, 2)
    for s in (1, -1):
        m.box("Head", *sided(s, 1, 29, 6, 7, 31, 9), blend(STEM, DARK, 0.6))
    # The cap, far too large for it; gills below, and spots that shine.
    for x in range(-17, 17):
        for z in range(-17, 17):
            far = math.hypot(x + 0.5, z + 0.5) / 15.4
            if far > 1:
                continue
            top = 30 + round(12.5 * (1 - far ** 2.6) ** 0.5)
            low = 30 if far > 0.9 else 31
            for y in range(min(low, top - 1), top + 1):
                if y <= 31 and far < 0.94:
                    paint = "gill" if int((math.atan2(z + 0.5, x + 0.5) + math.pi) * 8) % 2 else "gill_dark"
                else:
                    near = min((x + 0.5 - a) ** 2 + (y + 0.5 - b) ** 2 + (z + 0.5 - d) ** 2 - r * r for a, b, d, r in SPOTS)
                    spot = PAINTS.rough((x, y, z), 4.0)
                    paint = ("glow" if near < -3 else "violet") if near < 0 else blend(CAP, NIGHT, (spot - 0.45) * 2) if spot > 0.45 else blend(CAP, LILAC, (0.45 - spot) * 1.6)
                    if y == low and far > 0.9:
                        paint = LILAC
                m.put("Cap", (x, y, z), paint)
    # Two small ones have grown on it.
    m.box("Sprout", 8, 37, 4, 10, 44, 6, PALE)
    m.box("Sprout", 5, 43, 1, 13, 46, 9, CAP)
    m.box("Sprout", 7, 46, 3, 11, 47, 7, "violet")
    m.box("Cap", -10, 37, -8, -8, 41, -6, PALE)
    m.box("Cap", -12, 41, -10, -6, 43, -4, LILAC)
    for name, s in SIDES:
        trunk(m, f"Leg_{name}", [(4, 0, 3.6, 3.8), (9, 0, 4, 4.2)], lambda c, up, t, luck: flesh(c), None, axis=1, power=3, middle=s * 5)
        m.box(f"Shin_{name}", *sided(s, 2, 2, -3, 8, 6, 3), blend(STEM, DARK, 0.5))
        m.box(f"Foot_{name}", *sided(s, 1, 0, -4, 9, 3, 6), blend(STEM, DARK, 0.3))
        m.box(f"Foot_{name}", *sided(s, 2, 0, 6, 8, 2, 8), PALE)
        # Short arms that end in soft glowing paws.
        trunk(m, f"Arm_{name}", [(13, 0, 2.6, 2.6), (20, 0, 2.6, 2.6)], lambda c, up, t, luck: flesh(c), None, axis=1, power=3, middle=s * 9)
        trunk(m, f"Forearm_{name}", [(7, 0, 3.4, 3.4), (10, 0, 4, 4), (15, 0, 2.8, 2.8)], lambda c, up, t, luck: blend(CAP, LILAC, 0.9) if c[1] < 11 else flesh(c), None, axis=1, power=2.8, middle=s * 10)
        for z in (-3, 0, 2):
            m.box(f"Forearm_{name}", *sided(s, 9, 5, z, 11, 8, z + 2), "violet")
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = ready(BONES, body=(0, -0.5, 0), Spine=(4, 0, 0), Head=(-2, 0, 0), Arm=(-14, 0, 26), Forearm=(-34, 0, -14), l=(5.5, 0, 1), r=(-5.5, 0, -1), lt=(0, 18), rt=(0, 18))
pose, solve = poses(READY), solver(BONES, knees=(0.6, 0, 1), ball=5)
WALK, RUN = (16, 0.58, 9.0), (11, 0.42, 12.0)
SWING = dict(Cap=(1, 0.28, (0, 0, 7)), Sprout=(2, 0.3, (8, 0, 8)))
SLAP = (13, 16)


def slap():
    """Leans back until the cap nearly pulls it over, then claps both paws together and bows with all its spores."""
    wind, rest = SLAP
    back = plus(READY, body=(0, 0.3, -4), Pelvis=(-8, 0, 0), Spine=(-20, 0, 0), Head=(-4, 0, 0), Cap=(-10, 0, 0), Arm=(-70, 0, 34), Forearm=(20, 0, 0), Sprout=(-20, 0, 0), l=(1, 0, 3), r=(-1, 0, -3))
    met = plus(READY, body=(0, -1.5, 14), Pelvis=(12, 0, 0), Spine=(26, 0, 0), Head=(-6, 0, 0), Cap=(12, 0, 0), Arm=(-96, 0, -26), Forearm=(24, 0, 4), Sprout=(30, 0, 0), l=(1, 0, 14), r=(-1, 0, 5), rt=(20, 0))
    after = plus(met, Cap=(10, 0, 0), Spine=(4, 0, 0), Arm=(24, 0, 0))
    return wind + rest, [(0, READY, "soft"), (wind - 4, back, "soft"), (wind - 3, plus(back, Spine=(-2, 0, 0)), "soft"), (wind, met, "fall"), (wind + 3, after, "land"), (wind + 7, mix(after, READY, 0.15), "soft"), (wind + rest, READY, "soft")]


CLIPS = dict(Idle=lambda: idling(READY, 48, 1.2, Cap=(1, 0.3, (3, 0, 3)), Sprout=(2, 0.1, (6, 0, 6))), Walk=lambda: going(READY, WALK, 3, 5.5, 18, 0.9, 3, 14, 20, (8, 20), **SWING), Run=lambda: going(READY, RUN, 4, 5.5, 18, 1.5, 9, 15, 34, (8, 20), 1.4, **SWING), Attack_1=slap,
             Hit=lambda: struck(READY, 1, Cap=(-12, 0, 10), Sprout=(-20, 0, 0)), Stagger=lambda: reeling(READY, 0.9, 1.6, Cap=(0, 0, 12), Sprout=(0, 0, 20)), Die=lambda: falling(READY, 5.5, True, 15, 28, Cap=(-6, 0, 10)))

if __name__ == "__main__":
    beast = Beast("Sporeling", BONES, sporeling(), solve, CLIPS, {"Idle", "Walk", "Run"}, rolls=("Die",))
    beast.build(128, 4200, (-0.6, -0.6, -0.05), (0.6, 0.6, 1.5))
    far = beast.reach("Attack_1", SLAP[0])
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {beast.wide(['Cap']):.2f} m wide, slaps {far:.2f} m ahead")
    assert DRAFT or abs(far - 1.5) < 0.4
    beast.finish("sporeling", [("Idle", 0, "f"), ("Walk", 4, "q"), ("Run", 3, "l"), ("Attack_1", 9, "q"), ("Attack_1", 13, "l"), ("Hit", 3, "q"), ("Stagger", 16, "q"), ("Die", 28, "q")], (0, 0, 0.66), 1.25, 52)
