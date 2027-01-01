"""The scorpion, which lies buried in the sand with only its sting out: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/scorpion.py [-- --draft --show=Idle:0:q,Attack_1:13:l]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from many_legs import SIDES, falling, going, legs, mix, moving, pair, plus, poses, ready, reeling, solver, speed, struck, wave  # noqa: E402
from voxel_beast import DRAFT, Beast, Coat, blend, drawn, mirrored, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

DARK, SHELL, LIGHT, PALE = (0.20, 0.085, 0.04), (0.50, 0.24, 0.085), (0.72, 0.42, 0.17), (0.86, 0.66, 0.38)
PAINTS = Coat({
    "dark": ((0.05, 0.03, 0.025), 0.10, 1),
    "claw": ((0.90, 0.76, 0.52), 0.06, 1),
    "venom": ((0.36, 0.72, 0.06), 0.0, 0),
    "glow": ((0.70, 1.0, 0.18), 0.0, 0),
    "ember": ((0.95, 0.33, 0.03), 0.0, 0),
    "amber": ((1.0, 0.60, 0.07), 0.0, 0),
    "spark": ((1.0, 0.95, 0.68), 0.0, 0),
}, 107)
LETTERS = {"k": "dark", "r": "ember", "Y": "amber", "W": "spark"}

THIGH, SHIN, WAIST = 9, 13, 8
ROWS = ((6, 4, 15, 9), (6, 0, 17, -1), (6, -4, 15, -11))
BONES = [("Root", (0, 0, 0), None), ("Body", (0, 9, 0), "Root"), ("Head", (0, 9, 8), "Body"), ("Jaw", (0, 7, 14), "Head")]
BONES += pair("Arm", (6, 8, 10), "Body") + pair("Claw", (11, 8, 17), "Arm_") + pair("Pincer", (9, 9, 24), "Claw_")
BONES += [("Tail_1", (0, 10, -12), "Body"), ("Tail_2", (0, 16, -19), "Tail_1"), ("Tail_3", (0, 24, -19), "Tail_2"), ("Tail_4", (0, 30, -13), "Tail_3")]
BONES += legs(ROWS, WAIST, THIGH, SHIN) + [("Head_Socket", (0, 14, 10), "Head"), ("Mouth_Socket", (0, 8, 17), "Head"), ("Hit_Socket", (0, 24, -1), "Tail_4")]


def shell(c, edge=False, bright=0.0):
    spot = PAINTS.rough(c, 3.2)
    base = blend(SHELL, DARK, (spot - 0.55) * 2) if spot > 0.55 else blend(SHELL, LIGHT, (0.5 - spot) * 1.8)
    return blend(DARK if edge else base, PALE, bright)


def plates(m):
    """Plates that overlap like roof tiles, each with a dark edge."""
    for z0, z1, half, top, deep in ((-13, -8, 6, 12, 5), (-9, -3, 8, 13, 6), (-4, 2, 9, 14, 7), (1, 8, 9, 14, 7)):
        for z in range(z0, z1):
            for x in range(-half, half):
                arch = top - (abs(x + 0.5) > half - 3) - 2 * (abs(x + 0.5) > half - 1.2)
                for y in range(top - deep, arch + (1 if z < z0 + 2 and z0 > -13 else 0)):
                    m.put("Body", (x, y, z), PALE if y < top - deep + 2 else shell((x, y, z), z == z0))
        m.box("Body", -1, top, z0 + 1, 1, top + 2, z0 + 3, "claw")
    for s in (1, -1):
        m.box("Body", 5 if s > 0 else -7, 13, 3, 7 if s > 0 else -5, 15, 6, "claw")


def head(m):
    trunk(m, "Head", [(6, 10.5, 8, 4.4), (11, 10.5, 8.4, 4.8), (15, 10, 7.4, 4)], lambda c, up, t, luck: PALE if up < 0.2 else shell(c, c[2] == 6), None, power=3.5)
    # Two great eyes under sharp brows, two small ones outside.
    drawn(m, "Head", ["kkkkkk..kkkkkk", "kYYYYk..kYYYYk", "kYWYYk..kYWYYk", "kYkkYk..kYkkYk", "krkkrk..krkkrk", ".krrk....krrk."], -7, 14, 14, LETTERS, 2)
    for s in (1, -1):
        for i, (x, y) in enumerate(((1, 13), (3, 14), (5, 15))):
            m.box("Head", x if s > 0 else -x - 2, y, 12, x + 2 if s > 0 else -x, y + 1, 17, shell((x, y, 9), bright=0.35))
        m.box("Head", 8 if s > 0 else -9, 10, 10, 9 if s > 0 else -8, 12, 12, "amber")
    m.box("Head", -4, 6, 9, 4, 8, 15, "dark")
    mirrored(m, "Jaw", 1, 4, 13, 3, 8, 16, blend(SHELL, PALE, 0.4))
    mirrored(m, "Jaw", 1, 3, 14, 2, 4, 16, "claw")


def claws(m):
    for name, s in SIDES:
        def part(bone, x0, y0, z0, x1, y1, z1, paint, name=name, s=s):
            for x in range(x0, x1):
                for y in range(y0, y1):
                    for z in range(z0, z1):
                        m.put(f"{bone}_{name}", (x if s > 0 else -x - 1, y, z), paint if isinstance(paint, str) else shell((x, y, z), False, paint))
        part("Arm", 4, 6, 8, 9, 10, 13, 0.0)
        part("Arm", 7, 6, 12, 13, 11, 18, 0.15)
        # A claw as large as the head: a fat palm, a fixed finger and a moving one.
        trunk(m, f"Claw_{name}", [(16, 8.5, 3.5, 3.5), (20, 9, 5.5, 5), (26, 9, 5, 4.6), (28, 9, 4, 4)], lambda c, up, t, luck: PALE if up < 0.15 else shell(c, c[2] == 16, 0.05), None, power=3.2, middle=s * 12)
        part("Claw", 13, 6, 26, 18, 11, 32, 0.3)
        part("Claw", 14, 7, 32, 18, 10, 36, "dark")
        part("Claw", 13, 7, 29, 14, 10, 31, "claw")
        part("Pincer", 7, 7, 24, 11, 11, 31, "dark")
        part("Pincer", 8, 7, 31, 12, 10, 35, 0.3)
        part("Pincer", 11, 8, 28, 12, 10, 30, "claw")


def tail(m):
    """Beads that grow up and over the back, the last one full of venom."""
    for bone, at, half, edge in (("Tail_1", (0, 12, -15), 5, 0), ("Tail_2", (0, 20, -20), 4, 0), ("Tail_3", (0, 28, -17), 4, 0)):
        x, y, z = at
        for dx in range(-half, half):
            for dy in range(-half, half):
                for dz in range(-half, half):
                    if sum(abs(d + 0.5) > half - 1.5 for d in (dx, dy, dz)) < 2:
                        m.put(bone, (x + dx, y + dy, z + dz), shell((dx, y + dy, z + dz), dy == -half))
        m.box(bone, -1, y + half - 2, z - half - 1, 1, y + half, z - half + 1, "claw")
    m.box("Tail_1", -3, 8, -14, 3, 12, -10, DARK)
    m.box("Tail_2", -2, 13, -20, 2, 17, -16, DARK)
    m.box("Tail_3", -2, 22, -20, 2, 26, -15, DARK)
    m.box("Tail_4", -2, 28, -14, 2, 32, -9, DARK)
    for dx in range(-5, 5):
        for dy in range(-5, 5):
            for dz in range(-5, 5):
                far = (dx + 0.5) ** 2 + (dy + 0.5) ** 2 + (dz + 0.5) ** 2
                if far < 24:
                    m.put("Tail_4", (dx, 30 + dy, -7 + dz), "glow" if PAINTS.rough((dx, dy, dz), 2.2) > 0.58 else "venom")
    for x, z in ((-5, -8), (3, -8)):
        m.box("Tail_4", x, 29, z, x + 2, 34, z + 3, shell((x, 30, z)))
    m.box("Tail_4", -2, 34, -11, 2, 36, -5, shell((0, 34, -8)))
    for y0, y1, z0, z1, w in ((27, 31, -3, 0, 2), (25, 29, -1, 1, 2), (22, 26, -1, 1, 1)):
        m.box("Tail_4", -w, y0, z0, w, y1, z1, "dark")


def feet(m):
    for name, s in SIDES:
        for i, (x, z, _, _) in enumerate(ROWS, 1):
            c, leg, shin, knee = s * x, f"Leg_{name}{i}", f"Shin_{name}{i}", WAIST - THIGH
            m.frames[leg] = m.frames[shin] = (c, 0, z)
            for bone, half, y0, y1, paint in ((leg, 2, knee, WAIST + 2, SHELL), (leg, 2, knee - 2, knee + 2, DARK), (shin, 2, knee - 6, knee, LIGHT), (shin, 1, knee - 10, knee - 6, SHELL), (shin, 1, knee - SHIN, knee - 10, "dark")):
                m.box(bone, c - half, y0, z - half, c + half, y1, z + half, paint)


def scorpion():
    m = Model("Scorpion", PAINTS, 128)
    m.deep, m.still = 3, ("Body", "Head")
    plates(m)
    head(m)
    claws(m)
    tail(m)
    feet(m)
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = ready(BONES, body=(0, 0, 0), Body=(-2, 0, 0), Head=(2, 0, 0), Arm=(-4, 8, 0), Claw=(4, -22, 0), Pincer=(0, 12, 0), Tail_1=(4, 0, 0), Tail_3=(4, 0, 0))
pose, solve = poses(READY), solver(BONES, ROWS, THIGH, SHIN)
WALK, RUN = (12, 0.56, 11.0), (8, 0.48, 14.0)
SWAY = dict(Tail_1=(1, 0.1, (0, 0, 4)), Tail_2=(1, 0.2, (4, 0, 5)), Tail_3=(1, 0.3, (4, 0, 6)), Tail_4=(1, 0.4, (6, 0, 0)))


def idle():
    """Opens and shuts its claws, and the tail sways like a snake."""
    return 60, lambda f: moving(plus(READY, body=(0, 0.5 * wave(f / 60), 0), Pincer=(0, 10 * max(0.0, wave(2 * f / 60)), 0), Pincer_R=(0, -14 * max(0.0, wave(2 * f / 60, late=0.3)) + 10 * max(0.0, wave(2 * f / 60)), 0), Jaw=(6 * wave(5 * f / 60), 0, 0)), dict(SWAY, Arm=(1, 0.2, (3, 3, 0)), Head=(1, 0.1, (2, 5, 2))), f / 60)


def sleep():
    """Buried: only the sting stands out of the sand and trembles now and then."""
    lies = pose(body=(0, -15, 2), Body=(0, 0, 0), Arm=(10, -6, 0), Tail_1=(0, 0, 0), Tail_4=(-14, 0, 0), **{foot: (-2, -13, 0) for foot in ("l1", "l2", "l3", "r1", "r2", "r3")})
    return 72, lambda f: plus(lies, Tail_2=(0, 0, 4 * wave(f / 72)), Tail_3=(3 * wave(f / 72), 0, 6 * wave(f / 72, late=0.1)), Tail_4=(5 * wave(2 * f / 72), 0, 0))


STING = (13, 20)


def sting():
    """The claws open wide to both sides, so nobody looks at the tail; then it comes over the head."""
    wind, rest = STING
    drawn_ = plus(READY, body=(0, 0.5, -6), Body=(-10, 0, 0), Head=(-4, 0, 0), Arm=(-16, 26, 0), Claw=(-10, 12, 0), Pincer=(0, 22, 0), Tail_1=(-22, 0, 0), Tail_2=(-16, 0, 0), Tail_3=(-14, 0, 0), Tail_4=(-34, 0, 0), l1=(1, 0, 2), r1=(1, 0, 2))
    met = plus(READY, body=(0, 3, 25), Body=(14, 0, 0), Head=(-10, 0, 0), Arm=(-10, 26, 0), Claw=(0, 10, 0), Pincer=(0, 10, 0), Tail_1=(34, 0, 0), Tail_2=(22, 0, 0), Tail_3=(14, 0, 0), Tail_4=(-92, 0, 0), l1=(0, 0, 22), r1=(0, 0, 22), l2=(0, 0, 17), r2=(0, 0, 17), l3=(0, 0, 15), r3=(0, 0, 15))
    deep = plus(met, body=(0, -0.5, 0), Tail_1=(3, 0, 0), Tail_4=(10, 0, 0), Pincer=(0, -16, 0))
    back = plus(mix(deep, READY, 0.6), l1=(0, 3, 0), r2=(0, 2, 0))
    return wind + rest, [(0, READY, "soft"), (wind - 5, drawn_, "soft"), (wind - 3, plus(drawn_, Tail_1=(-4, 0, 0)), "soft"), (wind, met, "fall"), (wind + 3, deep, "land"), (wind + 7, mix(deep, READY, 0.1), "soft"), (wind + 13, back, "soft"), (wind + rest, READY, "soft")]


CLIPS = dict(Idle=idle, Walk=lambda: going(READY, WALK, 3.5, 0, **SWAY), Run=lambda: going(plus(READY, Tail_1=(8, 0, 0)), RUN, 4.5, -0.5, 3, **SWAY), Attack_1=sting, Sleep=sleep,
             Hit=lambda: struck(READY, Tail_1=(16, 0, 10), Tail_3=(14, 0, 10)), Stagger=lambda: reeling(READY, 3, 30, Tail_1=(-20, 0, 0), Tail_2=(-34, 0, 14), Tail_3=(-40, 0, 14), Pincer=(0, 14, 0)),
             Die=lambda: falling(READY, 5, Tail_1=(-50, 0, 0), Tail_2=(-50, 0, 0), Tail_3=(-40, 0, 10), Tail_4=(-20, 0, 0), Pincer=(0, 14, 0)))

if __name__ == "__main__":
    beast = Beast("Scorpion", BONES, scorpion(), solve, CLIPS, {"Idle", "Walk", "Run", "Sleep"}, rolls=("Die",), digs=("Sleep",))
    beast.build(128, 4200, (-0.7, -1.2, -0.5), (0.7, 0.9, 1.2))
    far = beast.reach("Attack_1", STING[0], ["Tail_4"])
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {beast.wide(['Body']):.2f} m wide, stings {far:.2f} m ahead")
    assert DRAFT or abs(far - 1.5) < 0.5
    beast.finish("scorpion", [("Idle", 0, "f"), ("Sleep", 0, "q"), ("Run", 2, "l"), ("Attack_1", 9, "q"), ("Attack_1", 9, "l"), ("Attack_1", 13, "l"), ("Stagger", 17, "q"), ("Die", 28, "q")], (0, 0, 0.42), 1.15, 48)
