"""The shellback, a crab that wears a great spiral shell and holds one huge claw before its face: model, picture, movements, previews and the file.

blender -b -P tools/BlenderScripts/shellback.py [-- --draft --show=Idle:0:q,Attack_1:14:l]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from many_legs import SIDES, falling, going, legs, mix, moving, pair, plus, poses, ready, reeling, solver, speed, struck, wave  # noqa: E402
from voxel_beast import DRAFT, Beast, Coat, blend, drawn, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

MEAT_DARK, MEAT, MEAT_LIGHT, CREAM = (0.33, 0.10, 0.05), (0.66, 0.25, 0.11), (0.85, 0.45, 0.22), (0.92, 0.76, 0.55)
DEEP, SHELL, LIGHT, FOAM = (0.055, 0.14, 0.21), (0.11, 0.29, 0.38), (0.25, 0.51, 0.57), (0.58, 0.82, 0.80)
PAINTS = Coat({
    "dark": ((0.05, 0.03, 0.03), 0.10, 1),
    "bone": ((0.84, 0.80, 0.68), 0.06, 1),
    "coral": ((0.84, 0.36, 0.46), 0.10, 1),
    "weed": ((0.25, 0.44, 0.16), 0.18, 1),
    "sea": ((0.06, 0.62, 0.78), 0.0, 0),
    "amber": ((1.0, 0.62, 0.08), 0.0, 0),
    "spark": ((1.0, 0.95, 0.70), 0.0, 0),
}, 109)
LETTERS = {"k": "dark", "Y": "amber", "W": "spark"}

THIGH, SHIN, WAIST = 9, 13, 8
ROWS = ((6, 7, 16, 13), (6, 3, 18, 2), (6, -2, 16, -10))
BONES = [("Root", (0, 0, 0), None), ("Body", (0, 9, 2), "Root"), ("Head", (0, 9, 10), "Body"), ("Shell", (0, 11, -1), "Body")]
BONES += pair("Eye", (5, 13, 12), "Head") + pair("Arm", (7, 9, 11), "Body") + pair("Claw", (11, 9, 18), "Arm_") + pair("Pincer", (9, 14, 25), "Claw_")
BONES += legs(ROWS, WAIST, THIGH, SHIN) + [("Head_Socket", (0, 20, 12), "Head"), ("Mouth_Socket", (0, 8, 17), "Head"), ("Hit_Socket", (11, 11, 36), "Claw_L")]


def meat(c, bright=0.0):
    spot = PAINTS.rough(c, 3.0)
    return blend(blend(MEAT, MEAT_DARK, (spot - 0.55) * 2.4) if spot > 0.55 else blend(MEAT, MEAT_LIGHT, (0.5 - spot) * 1.8), CREAM, bright)


def house(m):
    """The shell: whorls that grow smaller towards a point behind and above, with a spiral of light on both sides."""
    whorls = ((21, -2, 12.5, 12), (27, -8, 10.5, 9), (32, -13, 7.5, 6.5), (35.5, -17, 4.6, 4))
    for n, (y0, z0, half, r) in enumerate(whorls):
        for x in range(-13, 13):
            for y in range(7, 41):
                for z in range(-22, 12):
                    a, b, d = (x + 0.5) / half, (y + 0.5 - y0) / r, (z + 0.5 - z0) / r
                    far = abs(a) ** 2.8 + (b * b + d * d) ** 1.3
                    if far > 1 or y < 9:
                        continue
                    turn_ = math.atan2(b, d) / (2 * math.pi)
                    ring = (b * b + d * d) ** 0.5
                    if abs(a) > 0.72 and n < 2:
                        # The spiral, seen from the side.
                        k = (ring * 2.4 - turn_) % 1.0
                        paint = "sea" if k < 0.16 and ring < 0.9 else FOAM if k < 0.34 else SHELL
                    else:
                        rib = (math.atan2(b, d) * r) % 5.0
                        paint = blend(DEEP, SHELL, 0.3) if rib < 1 else blend(SHELL, LIGHT, 0.2 + 0.6 * (rib > 3) + 0.3 * (PAINTS.rough((x, y, z), 3.0) - 0.5))
                    m.put("Shell", (x, y, z), paint)
    # The rim of its door, thick and pale.
    for x in range(-12, 12):
        for y in range(9, 31):
            far = (abs(x + 0.5) / 11.5) ** 3 + (abs(y + 0.5 - 19) / 11.5) ** 3
            if 0.5 < far < 1.0:
                for z in range(6, 12):
                    m.put("Shell", (x, y, z), FOAM if z > 9 else LIGHT)
            elif far <= 0.5:
                for z in range(4, 12):
                    m.put("Shell", (x, y, z), None if y < 24 or z > 9 else blend(DEEP, SHELL, 0.2))
    # Guests: barnacles, a sprig of coral, weed.
    for x, y, z, w in ((-9, 29, 2, 4), (-12, 21, 1, 3), (8, 27, -12, 3)):
        m.box("Shell", x, y, z, x + w, y + 3, z + w, "bone")
        m.box("Shell", x + 1, y + 2, z + 1, x + w - 1, y + 3, z + w - 1, "dark")
    for x, y0, y1, z in ((7, 30, 37, 1), (9, 32, 35, 2), (5, 33, 36, 0), (8, 34, 39, -1)):
        m.box("Shell", x, y0, z, x + 2, y1, z + 2, "coral")
    for x, y0, y1, z in ((-12, 20, 27, -6), (-10, 24, 29, -8), (-13, 17, 23, -4)):
        m.box("Shell", x, y0, z, x + 2, y1, z + 3, "weed")
    for x, y, z in ((-1, 33, -4), (-1, 37, -12), (-5, 31, 2), (4, 31, 2)):
        m.box("Shell", x, y, z, x + 2, y + 3, z + 2, "bone")


def crab(m):
    trunk(m, "Body", [(-6, 9, 6, 3.5), (2, 9.5, 8, 4.5), (11, 9.5, 8, 4.5)], lambda c, up, t, luck: CREAM if up < 0.25 else meat(c), None, power=3.5)
    trunk(m, "Head", [(8, 10, 7, 4), (13, 10, 7.6, 4.6), (16, 9.5, 6.4, 3.8)], lambda c, up, t, luck: blend(CREAM, MEAT, 0.3) if up < 0.3 else meat(c, 0.05), None, power=3.5)
    m.box("Head", -4, 6, 15, 4, 8, 17, "dark")
    for x in (-5, -2, 1, 4):
        m.box("Head", x, 4, 15, x + 1, 8, 18, CREAM)
    for name, s in SIDES:
        # Eyes on stalks, each with a heavy lid.
        x = 4 if s > 0 else -6
        m.box(f"Eye_{name}", x, 13, 11, x + 2, 19, 13, meat((x, 15, 12)))
        x = 3 if s > 0 else -8
        m.box(f"Eye_{name}", x, 19, 10, x + 5, 24, 14, "dark")
        drawn(m, f"Eye_{name}", ["YYYYY", "YWYYY", "YYkkY", "YYkkY", "YYYYY"] if s > 0 else ["YYYYY", "YYYWY", "YkkYY", "YkkYY", "YYYYY"], x, 24, 14, LETTERS)
        m.box(f"Eye_{name}", x - 1, 23, 10, x + 6, 25, 16, meat((x, 21, 12), 0.15))
        for k in range(3):
            m.box("Head", (4 + k) * s - (s < 0), 11 - k // 2, 16 + k, (4 + k) * s + (s > 0), 12 - k // 2, 18 + k, MEAT_LIGHT)
    for name, s, big in (("L", 1, True), ("R", -1, False)):
        def part(bone, x0, y0, z0, x1, y1, z1, paint, name=name, s=s):
            for x in range(x0, x1):
                for y in range(y0, y1):
                    for z in range(z0, z1):
                        m.put(f"{bone}_{name}", (x if s > 0 else -x - 1, y, z), meat((x, y, z), paint) if isinstance(paint, float) else paint)
        part("Arm", 5, 7, 9, 10, 11, 15, 0.0)
        part("Arm", 8, 7, 13, 13, 12, 19, 0.1)
        if big:
            # The great claw is a shield: knobs, a pale inside, teeth.
            trunk(m, "Claw_L", [(16, 11, 4, 4.5), (20, 12, 7, 8), (27, 12, 7.4, 8.6), (30, 11, 6, 6)], lambda c, up, t, luck: CREAM if up < 0.14 else meat(c, 0.25 * (PAINTS.rough((c[0], c[1], c[2] * 2), 2.0) > 0.66)), None, power=3.2, middle=10)
            part("Claw", 6, 4, 29, 14, 10, 37, 0.15)
            part("Claw", 7, 5, 37, 13, 9, 41, "dark")
            for z in (30, 33, 36):
                part("Claw", 8, 10, z, 12, 11, z + 2, CREAM)
            part("Pincer", 6, 14, 24, 15, 20, 34, 0.25)
            part("Pincer", 7, 12, 34, 13, 18, 40, 0.1)
            part("Pincer", 8, 11, 39, 12, 15, 42, "dark")
            for z in (29, 32, 35):
                part("Pincer", 8, 12, z, 12, 14, z + 2, CREAM)
            for x, y, z in ((8, 20, 20), (13, 19, 24), (16, 13, 21)):
                part("Claw", x, y, z, x + 2, y + 2, z + 2, CREAM)
        else:
            trunk(m, "Claw_R", [(17, 10, 3, 3), (21, 10.5, 4.4, 4.6), (26, 10.5, 4, 4.2)], lambda c, up, t, luck: CREAM if up < 0.16 else meat(c, 0.1), None, power=3.2, middle=-10)
            part("Claw", 7, 6, 25, 12, 10, 30, 0.2)
            part("Claw", 8, 7, 30, 11, 9, 33, "dark")
            part("Pincer", 7, 11, 24, 12, 15, 29, 0.3)
            part("Pincer", 8, 10, 29, 11, 13, 32, "dark")
    for name, s in SIDES:
        for i, (x, z, _, _) in enumerate(ROWS, 1):
            c, leg, shin, knee = s * x, f"Leg_{name}{i}", f"Shin_{name}{i}", WAIST - THIGH
            m.frames[leg] = m.frames[shin] = (c, 0, z)
            for bone, half, y0, y1, paint in ((leg, 2, knee, WAIST + 2, MEAT), (leg, 2, knee - 2, knee + 2, CREAM), (shin, 2, knee - 6, knee, MEAT_LIGHT), (shin, 1, knee - 10, knee - 6, MEAT), (shin, 1, knee - SHIN, knee - 10, "dark")):
                m.box(bone, c - half, y0, z - half, c + half, y1, z + half, paint)


def shellback():
    m = Model("Shellback", PAINTS, 256)
    m.deep, m.still = 3, ("Body", "Shell")
    house(m)
    crab(m)
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = ready(BONES, body=(0, 0.5, 0), Body=(-2, 0, 0), Arm=(-4, -6, 0), Claw=(-2, -38, 0), Arm_R=(0, 20, 0), Claw_R=(0, -10, 0), Pincer=(-8, 0, 0), Eye=(0, 0, 6))
pose, solve = poses(READY), solver(BONES, ROWS, THIGH, SHIN)
WALK, RUN = (16, 0.58, 10.0), (11, 0.52, 12.0)
SWAY = dict(Shell=(1, 0.1, (0, 0, 3.5)), Eye=(2, 0.2, (5, 0, 4)), Pincer=(1, 0.0, (5, 0, 0)))


def idle():
    """The great claw before its face, the eyes turn each for itself."""
    return 60, lambda f: moving(plus(READY, body=(0, 0.5 * wave(f / 60), 0)), dict(Shell=(1, 0.1, (1.2, 0, 1.2)), Eye=(1, 0.0, (4, 9, 4)), Eye_R=(2, 0.3, (6, 9, 0)), Pincer=(2, 0.1, (5, 0, 0)), Arm_R=(1, 0.3, (5, 6, 0)), Head=(1, 0.2, (1, 4, 0))), f / 60)


CHOP = (14, 22)


def chop():
    """The claw swings out wide and leaves the face open, then comes round with the whole weight of the shell."""
    wind, rest = CHOP
    drawn_ = plus(READY, body=(-1, 1, -6), Body=(-8, 26, -6), Head=(0, -22, 0), Shell=(0, -6, 0), Arm=(-24, 46, 0), Claw=(-10, 46, 0), Pincer=(-38, 0, 0), Eye=(-12, 0, 8), l1=(1, 0, 2), r1=(1, 0, 2))
    met = plus(READY, body=(0, 1, 19), Body=(8, -18, 4), Head=(-4, 14, 0), Shell=(0, 8, 4), Arm=(-6, 4, 0), Claw=(4, 24, 0), Pincer=(4, 0, 0), Eye=(14, 0, 0), l1=(0, 0, 17), r1=(0, 0, 17), l2=(0, 0, 11), r2=(0, 0, 11), l3=(0, 0, 9), r3=(0, 0, 9))
    past = plus(met, Body=(0, -12, 3), Claw=(0, -30, 0), Shell=(0, 6, 3))
    return wind + rest, [(0, READY, "soft"), (wind - 5, drawn_, "soft"), (wind - 3, plus(drawn_, Body=(0, 3, 0)), "soft"), (wind, met, "fall"), (wind + 3, past, "land"), (wind + 7, mix(past, READY, 0.1), "soft"), (wind + 14, plus(mix(past, READY, 0.6), l1=(0, 2, 0), r2=(0, 2, 0)), "soft"), (wind + rest, READY, "soft")]


CLIPS = dict(Idle=idle, Walk=lambda: going(READY, WALK, 3.5, 0, 2.5, **SWAY), Run=lambda: going(READY, RUN, 4.5, -0.3, 3.5, **SWAY), Attack_1=chop,
             Hit=lambda: struck(READY, Shell=(10, 0, 8), Eye=(20, 0, 10)), Stagger=lambda: reeling(READY, 4, 26, Arm_R=(0, 10, 0), Claw=(0, 50, 0), Pincer=(-20, 0, 0), Eye=(0, 0, 20)),
             Die=lambda: falling(READY, 5, Claw=(0, 30, 0), Pincer=(-24, 0, 0), Eye=(0, 0, 24)))

if __name__ == "__main__":
    beast = Beast("Shellback", BONES, shellback(), solve, CLIPS, {"Idle", "Walk", "Run"}, rolls=("Die",))
    beast.build(256, 4200, (-0.6, -1.4, -0.5), (0.7, 0.8, 1.35))
    far = beast.reach("Attack_1", CHOP[0])
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {beast.wide(['Shell']):.2f} m wide, chops {far:.2f} m ahead")
    assert DRAFT or abs(far - 1.7) < 0.4
    beast.finish("shellback", [("Idle", 0, "f"), ("Idle", 0, "b"), ("Run", 2, "l"), ("Attack_1", 10, "q"), ("Attack_1", 14, "q"), ("Attack_1", 14, "l"), ("Stagger", 17, "q"), ("Die", 28, "q")], (0, 0, 0.5), 1.2, 48)
