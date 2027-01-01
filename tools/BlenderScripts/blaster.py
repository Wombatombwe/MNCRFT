"""The blaster, a goblin with a keg of powder on its back: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/blaster.py [-- --draft --show=Idle:0:q,Attack_1:13:q]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from two_legs import falling, frame, going, idling, mix, pair, plus, poses, ready, reeling, sided, solver, speed, struck, wave  # noqa: E402
from voxel_beast import SIDES, Beast, Coat, blend, drawn, mirrored, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

DARK, SKIN, LIGHT = (0.30, 0.15, 0.07), (0.52, 0.29, 0.12), (0.68, 0.43, 0.20)
CLOTH, CLOTH_LIGHT = (0.14, 0.17, 0.24), (0.22, 0.26, 0.35)
WOOD, WOOD_DARK, WOOD_LIGHT = (0.38, 0.22, 0.10), (0.22, 0.12, 0.05), (0.50, 0.31, 0.15)
PAINTS = Coat({
    "dark": ((0.05, 0.03, 0.025), 0.10, 1),
    "mouth": ((0.33, 0.07, 0.06), 0.10, 1),
    "inner": ((0.74, 0.38, 0.25), 0.07, 1),
    "strap": ((0.24, 0.13, 0.06), 0.12, 1),
    "iron": ((0.19, 0.20, 0.23), 0.12, 1),
    "iron_light": ((0.34, 0.35, 0.39), 0.10, 1),
    "brass": ((0.70, 0.47, 0.15), 0.10, 1),
    "red": ((0.50, 0.09, 0.05), 0.12, 1),
    "bone": ((0.84, 0.78, 0.64), 0.06, 1),
    "cord": ((0.60, 0.50, 0.32), 0.08, 1),
    "flame": ((1.0, 0.36, 0.05), 0.0, 0),
    "amber": ((1.0, 0.66, 0.08), 0.0, 0),
    "spark": ((1.0, 0.94, 0.62), 0.0, 0),
}, 101)
LETTERS = {"k": "dark", "Y": "amber", "W": "spark", "r": "red", "b": "bone", "m": "mouth"}

HIP = (4, 10, 6, 3, 0)
BONES = frame((0, 9, 0), (0, 12, 0), (0, 20, 1), HIP, (7, 19, 13, 0))
BONES += [("Jaw", (0, 21, 2), "Head"), ("Tuft", (0, 34, -1), "Head"), ("Keg", (0, 14, -4), "Spine"), ("Fuse", (0, 36, -12), "Keg"), ("Flame", (-1, 41, -12), "Fuse"), ("Head_Socket", (0, 34, 0), "Head"), ("Mouth_Socket", (0, 22, 10), "Head"), ("Hit_Socket", (0, 42, -12), "Fuse")]
BONES += pair("Ear", (9, 27, 0), "Head")


def skin(c, bright=0.0):
    spot = PAINTS.rough(c, 3.0)
    return blend(blend(SKIN, DARK, (spot - 0.58) * 3) if spot > 0.58 else blend(SKIN, LIGHT, (0.45 - spot) * 2), LIGHT, bright)


def body(m):
    def wear(c, up, t, luck):
        x, y, z = c
        return skin(c, 0.3) if z > 2 and abs(x + 0.5) < 2 + (y - 11) * 0.15 else CLOTH_LIGHT if PAINTS.rough(c, 2.5) > 0.6 else CLOTH
    trunk(m, "Pelvis", [(7, 0, 5, 4.4), (10, 0, 6, 5), (13, 0, 5.6, 5)], lambda c, up, t, luck: CLOTH, None, axis=1, power=4)
    trunk(m, "Spine", [(11, 0, 5.6, 5), (15, 0, 6, 5), (20, 0, 5.4, 4.4)], wear, None, axis=1, power=4)
    m.box("Pelvis", -6, 10, -6, 6, 12, 6, "strap")
    m.box("Pelvis", -2, 9, 5, 2, 13, 7, "brass")
    m.box("Pelvis", -1, 10, 6, 1, 12, 7, "dark")
    for s in (1, -1):
        m.box("Spine", *sided(s, 3, 12, -5, 5, 21, 6), "strap")


def keg(m):
    """Almost as large as the one who carries it."""
    cy, cz = 24, -13
    for y in range(12, 36):
        r = 8.2 + 1.3 * math.sin(math.pi * (y - 11.5) / 24)
        hoop = y in (14, 15, 23, 24, 32, 33)
        for x in range(-11, 11):
            for z in range(-11, 11):
                far = ((x + 0.5) ** 2 + (z + 0.5) ** 2) ** 0.5
                if far <= r + (1.0 if hoop else 0):
                    stave = int((math.atan2(z + 0.5, x + 0.5) + math.pi) / (2 * math.pi) * 14)
                    if y in (12, 35) and far < r - 1.2:
                        continue
                    m.put("Keg", (x, y, z + cz), ("iron_light" if PAINTS.rough((x, y, z), 2.0) > 0.6 else "iron") if hoop else "red" if y in (17, 30) else blend(WOOD, WOOD_LIGHT if stave % 2 else WOOD_DARK, 0.45))
    # A skull is painted on it.
    skull = ["..bbbbbb..", ".bbbbbbbb.", "bbbbbbbbbb", "bkkbbbbkkb", "bkkkbbkkkb", "bbkbbbbkbb", ".bbbkkbbb.", "..bbbbbb..", "..bkbbkb..", "...b..b..."]
    drawn(m, "Keg", [row.replace(".", "r") for row in skull], -5, 30, cz - 10, LETTERS)
    m.box("Keg", -2, 35, cz - 1, 2, 37, cz + 3, "iron")
    for x, y, z in ((0, 37, 0), (0, 38, 0), (-1, 39, 0), (-1, 40, 1)):
        m.box("Fuse", x - 1, y, cz + z, x + 1, y + 1, cz + z + 2, "cord")
    m.box("Flame", -3, 41, cz, 1, 44, cz + 4, "flame")
    m.box("Flame", -2, 42, cz + 1, 1, 46, cz + 4, "amber")
    m.box("Flame", -2, 43, cz + 1, 0, 48, cz + 3, "spark")
    for s in (1, -1):
        m.box("Keg", *sided(s, 3, 15, -6, 5, 21, -3), "strap")


def head(m):
    # Wide and flat, with a nose like a root and a grin from ear to ear.
    trunk(m, "Head", [(21, 1, 7.5, 6.5), (24, 1, 9, 7.5), (29, 0.5, 9, 7.5), (33, 0, 7, 6)], lambda c, up, t, luck: skin(c), None, axis=1, power=3.4)
    drawn(m, "Head", ["kkk..........kkk", "kkkkk......kkkkk", "kYYYYk....kYYYYk", "kYWWYk....kYWWYk", "kYkkYk....kYkkYk", "kYkkYk....kYkkYk", ".kYYk......kYYk.", "..kk........kk.."], -8, 32, 7, LETTERS, 2)
    m.box("Head", -2, 24, 7, 2, 28, 11, blend(SKIN, LIGHT, 0.6))
    m.box("Head", -2, 23, 9, 2, 26, 13, "inner")
    drawn(m, "Head", ["kk............kk", ".kbkbkbkkbkbkbk.", "..kmmmmmmmmmmk.."], -8, 24, 7, LETTERS, 1)
    trunk(m, "Jaw", [(18, 2, 5, 5), (20, 2, 7, 6.5), (22, 2, 7.4, 7)], lambda c, up, t, luck: skin(c, 0.35), None, axis=1, power=3.4)
    m.box("Jaw", -6, 21, -2, 6, 22, 8, "mouth")
    for x in (-6, -3, 2, 5):
        m.box("Jaw", x, 21, 8, x + 1, 23, 9, "bone")
    for name, s in SIDES:
        # Ears like sails, one of them torn.
        for x0, x1, y0, y1 in ((8, 11, 24, 30), (11, 14, 25, 32), (14, 17, 27, 33), (17, 20, 30, 34), (20, 22, 32, 35)):
            m.box(f"Ear_{name}", *sided(s, x0, y0, -1, x1, y1, 1), skin((x0, y0, 0), 0.2))
            if x1 - x0 == 3 and x1 < 20:
                m.box(f"Ear_{name}", *sided(s, x0, y0 + 2, 1, x1, y1 - 1, 2), "inner")
    m.box("Ear_R", -17, 32, -1, -15, 34, 2, None)
    m.box("Ear_L", 15, 24, 0, 17, 28, 1, "brass")
    for x0, z0, x1, z1, top in ((-3, -3, 3, 4, 35), (-2, -3, 2, 2, 38), (-1, -4, 1, 0, 41)):
        m.box("Tuft", x0, 33, z0, x1, top, z1, "red")


def limbs(m):
    for name, s in SIDES:
        def part(bone, *b):
            m.box(f"{bone}_{name}", *sided(s, *b[:6]), b[6])
        part("Leg", 2, 5, -3, 7, 11, 3, CLOTH)
        part("Shin", 2, 2, -2, 6, 7, 2, skin((3, 4, s)))
        part("Shin", 2, 5, -3, 7, 6, 3, "strap")
        # Boots too large for it, with iron toes.
        part("Foot", 1, 0, -3, 7, 3, 4, "strap")
        part("Foot", 1, 0, 4, 8, 3, 8, "iron")
        part("Foot", 1, 3, -2, 6, 4, 3, blend(SKIN, DARK, 0.6))
        part("Arm", 5, 12, -2, 9, 20, 2, skin((6, 15, s)))
        part("Arm", 5, 17, -3, 10, 20, 3, CLOTH_LIGHT)
        part("Forearm", 5, 8, -2, 9, 14, 2, skin((6, 10, s), 0.2))
        part("Forearm", 4, 5, -3, 10, 10, 3, "strap")
        for z in (-3, -1, 1):
            part("Forearm", 6, 3, z, 9, 6, z + 2, "strap" if z == -1 else blend(DARK, (0.24, 0.13, 0.06), 0.6))
        part("Forearm", 4, 9, -3, 10, 10, 3, "brass")


def blaster():
    m = Model("Blaster", PAINTS, 128)
    m.deep, m.still = 3, ("Pelvis", "Spine")
    body(m)
    keg(m)
    head(m)
    limbs(m)
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = ready(BONES, body=(0, -0.6, 2), Spine=(12, 0, 0), Head=(-8, 0, 0), Arm=(-14, 0, 10), Forearm=(-70, 0, -10), l=(4.5, 0, 1), r=(-4.5, 0, -1), lt=(0, 16), rt=(0, 16))
pose, solve = poses(READY), solver(BONES, knees=(0.5, 0, 1), ball=5)
WALK, RUN = (12, 0.56, 9.0), (8, 0.40, 13.0)
SWING = dict(Ear=(2, 0.3, (0, 0, 12)), Tuft=(2, 0.3, (10, 0, 0)), Keg=(1, 0.15, (0, 0, 5)), Fuse=(2, 0.3, (6, 0, 6)))


def idle():
    """Shifts the weight of the keg, twitches an ear."""
    _, breath = idling(READY, 48, 1.2, Tuft=(2, 0.2, (6, 0, 0)), Fuse=(4, 0.0, (5, 0, 8)), Keg=(1, 0.1, (0, 0, 2)))
    return 48, lambda f: plus(breath(f), Ear=(0, 0, 14 if f in (19, 20, 27, 28) else 0), Ear_R=(0, 0, 10 if f in (23, 24) else 0))


def burning():
    """The fuse burns: it covers its ears, squeezes down and shakes the harder, the nearer the blast."""
    cower = pose(body=(0, -3, 0), Spine=(20, 0, 0), Head=(4, 0, 0), Jaw=(16, 0, 0), Arm=(-128, 0, 46), Forearm=(-76, 0, -50), Ear=(0, 0, -24), l=(6, 0, 1), r=(-6, 0, -1))
    burst = pose(body=(0, 1.4, 0), Spine=(-10, 0, 0), Head=(-18, 0, 0), Jaw=(30, 0, 0), Arm=(-150, 0, 50), Forearm=(-16, 0, 0), Ear=(0, 0, 24), l=(7, 0, 1), r=(-7, 0, -1))

    def at(f):
        k = f / 26
        p = mix(READY, cower, min(1.0, f / 5)) if f < 20 else mix(cower, burst, ((f - 20) / 6) ** 2)
        shake = (0.3 + 1.2 * k) * (1 if f % 2 else -1) * min(1.0, f / 4)
        return plus(p, body=(0.5 * shake, 0, 0), Spine=(0, 2 * shake, 2 * shake), Head=(0, 3 * shake, -3 * shake), Keg=(0, 0, 4 * shake), Fuse=(6 * shake, 0, 10 * shake))
    return 26, at


CLIPS = dict(Idle=idle, Walk=lambda: going(READY, WALK, 3, 4.5, 14, 0.7, 2, 8, 18, **SWING), Run=lambda: going(plus(READY, Spine=(4, 0, 0)), RUN, 4.5, 4.5, 12, 1.3, 4, 10, 30, sink=1.4, **SWING), Attack_1=burning,
             Hit=lambda: struck(READY, 0.9, Ear=(0, 0, -20), Keg=(0, 0, 6)), Stagger=lambda: reeling(READY, 0.8, 1.6, Ear=(0, 0, 14), Keg=(0, 0, 6)), Die=lambda: falling(READY, 5, False, 14, 26, Ear=(0, 0, -14)))

if __name__ == "__main__":
    beast = Beast("Blaster", BONES, blaster(), solve, CLIPS, {"Idle", "Walk", "Run"}, rolls=("Die",))
    beast.build(128, 4200, (-0.8, -0.8, -0.05), (0.8, 0.8, 1.6))
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {beast.wide(['Keg']):.2f} m wide")
    beast.finish("blaster", [("Idle", 0, "f"), ("Idle", 0, "b"), ("Walk", 3, "q"), ("Run", 2, "l"), ("Attack_1", 12, "q"), ("Attack_1", 26, "q"), ("Stagger", 16, "q"), ("Die", 26, "q")], (0, 0, 0.66), 1.3, 52)
