"""The scout, a lean lizard in a hood with a spyglass: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/scout.py [-- --draft --show=Idle:0:q,Run:3:l]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from two_legs import falling, frame, going, idling, mix, pair, plus, poses, ready, reeling, sided, solver, speed, struck, wave  # noqa: E402, F401
from voxel_beast import SIDES, Beast, Coat, blend, drawn, mirrored, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

DARK, SKIN, LIGHT, BELLY = (0.16, 0.20, 0.08), (0.33, 0.41, 0.15), (0.50, 0.57, 0.24), (0.72, 0.68, 0.42)
CLOTH, CLOTH_LIGHT, CLOTH_DARK = (0.12, 0.20, 0.17), (0.20, 0.31, 0.25), (0.07, 0.12, 0.10)
PAINTS = Coat({
    "dark": ((0.05, 0.05, 0.035), 0.10, 1),
    "mouth": ((0.42, 0.12, 0.11), 0.10, 1),
    "strap": ((0.25, 0.14, 0.07), 0.12, 1),
    "brass": ((0.70, 0.47, 0.15), 0.10, 1),
    "brass_dark": ((0.40, 0.25, 0.09), 0.10, 1),
    "paper": ((0.82, 0.75, 0.57), 0.06, 1),
    "claw": ((0.75, 0.68, 0.50), 0.06, 1),
    "amber": ((1.0, 0.60, 0.06), 0.0, 0),
    "spark": ((1.0, 0.92, 0.56), 0.0, 0),
}, 97)
LETTERS = {"k": "dark", "Y": "amber", "W": "spark", "b": "brass", "d": "brass_dark"}

HIP = (4, 13, 8, 3, -1)
BONES = frame((0, 12, -1), (0, 16, -1), (0, 26, 0), HIP, (8, 24, 17, 0))
BONES += [("Jaw", (0, 27, 2), "Head"), ("Hood", (0, 36, -8), "Head"), ("Cape", (0, 25, -5), "Spine"), ("Tail_1", (0, 13, -5), "Pelvis"), ("Tail_2", (0, 11, -13), "Tail_1"), ("Head_Socket", (0, 39, 0), "Head"), ("Mouth_Socket", (0, 27, 14), "Head"), ("Hit_Socket", (-8, 9, 1), "Forearm_R")]


def skin(c, bright=0.0):
    spot = PAINTS.rough(c, 3.0)
    return blend(blend(SKIN, DARK, (spot - 0.55) * 3) if spot > 0.55 else blend(SKIN, LIGHT, (0.45 - spot) * 2), LIGHT, bright)


def cloth(c):
    """Patches in the colours of leaves."""
    spot = PAINTS.rough(c, 3.4)
    return CLOTH_LIGHT if spot > 0.58 else CLOTH_DARK if spot < 0.38 else CLOTH


def body(m):
    wear = lambda c, up, t, luck: cloth(c)  # noqa: E731
    trunk(m, "Pelvis", [(10, -1, 6, 4.5), (13, -1, 6.4, 5), (16, -1, 6, 4.5)], wear, None, axis=1, power=4)
    trunk(m, "Spine", [(15, -1, 6, 4.5), (20, -1, 7, 5), (25, -1, 6.5, 4.5)], wear, None, axis=1, power=4)
    m.box("Pelvis", -7, 13, -7, 7, 15, 5, "strap")
    m.box("Pelvis", -2, 12, 4, 2, 16, 6, "brass")
    m.box("Pelvis", -1, 13, 5, 1, 15, 6, "dark")
    # The strap of the satchel goes across the chest.
    for i in range(10):
        m.box("Spine", -6 + i, 24 - i, 3, -4 + i, 26 - i, 5, "strap")
    m.box("Pelvis", 6, 8, -4, 10, 15, 3, "strap")
    m.box("Pelvis", 7, 13, -5, 11, 15, 4, "brass_dark")
    for x, z, top, what in ((7, -3, 20, "paper"), (8, 0, 18, "paper")):
        m.box("Pelvis", x, 13, z, x + 2, top, z + 2, what)
    # A collar of cloth, torn at its edge, and a short cape.
    trunk(m, "Spine", [(23, -1, 9, 6.5), (25, -1, 8.5, 6), (28, -1, 6, 5)], lambda c, up, t, luck: blend(cloth(c), CLOTH_LIGHT, 0.5), None, axis=1, power=3.5)
    for x, low in ((-8, 20), (-4, 22), (0, 19), (4, 21)):
        m.box("Spine", x, low, 4, x + 3, 24, 6, CLOTH_LIGHT)
    for k, (x, low) in enumerate(((-7, 10), (-4, 7), (-1, 9), (2, 6), (5, 11))):
        for y in range(low, 26):
            for i in range(3 if x < 5 else 2):
                m.put("Cape", (x + i, y, -7 - (k % 2)), cloth((x + i, y, 0)))


def head(m):
    # A broad flat snout, cheeks, and very large eyes that look out of the hood.
    trunk(m, "Head", [(26, 2, 6, 6), (28, 2, 8, 8), (34, 1, 8, 7), (37, 0, 7, 6)], lambda c, up, t, luck: skin(c), None, axis=1, power=3.5)
    trunk(m, "Head", [(5, 29, 6, 2.6), (10, 29, 5.4, 2.6), (15, 28.5, 4, 2)], lambda c, up, t, luck: skin(c, 0.35), None, power=3.5)
    mirrored(m, "Head", 1, 30, 14, 2, 31, 15, "dark")
    m.box("Head", -5, 27, 5, 5, 28, 14, "mouth")
    for x, z in ((4, 9), (3, 12), (1, 13)):
        mirrored(m, "Head", x, 26, z, x + 1, 27, z + 1, "claw")
    trunk(m, "Jaw", [(0, 25.5, 6, 2), (8, 25.5, 5, 1.8), (13, 26, 3.4, 1.4)], lambda c, up, t, luck: BELLY, None, power=3.5)
    for x0, rows in ((1, ["kkkkkkk", "kYYYYYk", "kYWWYYk", "kYkkkYk", "kYkkkYk", "kYYYYYk", "kkkkkkk"]), (-8, ["kkkkkkk", "kYYYYYk", "kYWWYYk", "kYkkkYk", "kYkkkYk", "kYYYYYk", "kkkkkkk"])):
        m.box("Head", x0, 30, 5, x0 + 7, 37, 10, skin((x0, 33, 9)))
        drawn(m, "Head", rows, x0, 37, 9, LETTERS, 2)
    # The hood, with its edge standing forward like a brow.
    trunk(m, "Head", [(28, -3, 9, 6.5), (33, -2.5, 9.6, 7.5), (38, -2.5, 9, 7.5), (41, -3, 6.5, 5.5)], lambda c, up, t, luck: cloth(c), None, axis=1, power=3.5)
    m.box("Head", -9, 37, 4, 9, 40, 10, CLOTH)
    m.box("Head", -6, 40, 2, 6, 41, 8, CLOTH_LIGHT)
    mirrored(m, "Head", 8, 28, 2, 10, 38, 6, CLOTH_LIGHT)
    # Its tip hangs behind.
    for y0, y1, z0, z1, w in ((34, 40, -13, -8, 5), (30, 36, -16, -12, 3), (26, 31, -17, -14, 2)):
        m.box("Hood", -w, y0, z0, w, y1, z1, CLOTH if w != 3 else CLOTH_DARK)
    # Goggles pushed up on the hood.
    m.box("Head", -10, 39, -3, 10, 41, 0, "strap")


def limbs(m):
    for name, s in SIDES:
        def part(bone, *b):
            m.box(f"{bone}_{name}", *sided(s, *b[:6]), b[6])
        x = HIP[0]
        trunk(m, f"Leg_{name}", [(7, -1, 3, 3.4), (11, -1, 3.4, 4), (14, -1, 3, 3.4)], lambda c, up, t, luck: cloth(c), None, axis=1, power=4, middle=s * x)
        part("Shin", x - 2, 2, -3, x + 2, 9, 1, SKIN)
        part("Shin", x - 2, 5, -4, x + 2, 7, 2, "strap")
        part("Foot", x - 2, 0, -3, x + 3, 3, 3, SKIN)
        for toe in (x - 3, x, x + 3):
            part("Foot", toe, 0, 2, toe + 2, 2, 6, LIGHT)
            part("Foot", toe, 0, 6, toe + 2, 1, 7, "claw")
        trunk(m, f"Arm_{name}", [(16, 0, 2.5, 2.5), (22, 0, 3, 3), (25, 0, 3, 3)], lambda c, up, t, luck: cloth(c), None, axis=1, power=4, middle=s * 8)
        part("Forearm", 6, 11, -2, 10, 18, 2, SKIN)
        part("Forearm", 6, 13, -3, 11, 16, 3, "strap")
        part("Forearm", 6, 8, -2, 10, 12, 3, LIGHT)
        for z in (-2, 0, 2):
            part("Forearm", 7, 6, z, 9, 9, z + 1, LIGHT)
    # The spyglass lies along the forearm, so a raised arm brings it to the eye.
    for y0, y1, r, what in ((10, 15, 2, "strap"), (4, 10, 2, "brass"), (-2, 4, 3, "brass_dark"), (-4, -2, 4, "brass")):
        m.box("Forearm_R", -8 - r, y0, 3, -8 + r, y1, 3 + 2 * r, what)
    m.box("Forearm_R", -10, -5, 5, -6, -4, 9, "spark")


def tail(m):
    for bone, stations in (("Tail_1", [(-14, 11, 2.6, 2.6), (-4, 13, 3.6, 3.4)]), ("Tail_2", [(-25, 10, 1.2, 1.2), (-12, 11, 2.4, 2.4)])):
        trunk(m, bone, stations, lambda c, up, t, luck: DARK if c[2] % 6 < 2 else BELLY if up < 0.25 else skin(c), None, power=3)


def scout():
    m = Model("Scout", PAINTS, 128)
    m.deep, m.still = 3, ("Pelvis", "Spine")
    body(m)
    head(m)
    limbs(m)
    tail(m)
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = ready(BONES, body=(0, -1, -1), Spine=(14, 0, 0), Head=(-12, 0, 0), Arm=(-8, 0, 12), Forearm=(-60, 0, -8), Forearm_R=(-20, 0, 0), Tail_1=(4, 0, 0), Tail_2=(-8, 0, 0), l=(5, 0, 2), r=(-5, 0, -2), lt=(0, 14), rt=(0, 14))
pose, solve = poses(READY), solver(BONES, knees=(0.4, 0, 1), ball=4)
WALK, RUN = (14, 0.56, 14.0), (10, 0.34, 20.0)


def idle():
    """Brings the spyglass to its eye and looks along the walls; the tail never rests."""
    spy = pose(body=(0, -0.6, 0), Spine=(6, 8, 0), Head=(0, -6, -6), Arm_R=(-116, 0, -4), Forearm_R=(98, 0, 0), Arm=(-14, 0, 16), Jaw=(4, 0, 0))

    def at(f):
        t = f / 96
        up = min(1.0, max(0.0, (f - 14) / 8)) * min(1.0, max(0.0, (84 - f) / 8))
        up = up * up * (3 - 2 * up)
        p = mix(READY, spy, up)
        return plus(p, body=(0, 0.4 * wave(3 * t), 0), Spine=(0, 12 * up * wave(2 * (t - 0.2)), 0), Head=(0, 12 * (1 - up) * wave(2 * t), 0), Tail_1=(0, 12 * wave(3 * t), 0), Tail_2=(0, 18 * wave(3 * t, late=0.2), 0), Hood=(3 * wave(3 * t), 0, 4 * wave(2 * t)), Cape=(-4 + 3 * wave(2 * t), 0, 0))
    return 96, at


SWING = dict(Tail_1=(1, 0.1, (0, 14, 0)), Tail_2=(1, 0.3, (0, 22, 0)), Hood=(2, 0.3, (8, 0, 0)), Cape=(2, 0.3, (6, 0, 0)))


def run():
    """Bent low, the tail stretched out behind, the cape flying."""
    low = plus(READY, Spine=(12, 0, 0), Head=(-10, 0, 0), Tail_1=(-8, 0, 0), Tail_2=(4, 0, 0), Cape=(-44, 0, 0), Hood=(-30, 0, 0), Arm=(10, 0, 4), Forearm_R=(-46, 0, 0))
    return going(low, RUN, 6, 4.5, 8, 1.6, 6, 6, 40, sink=2.0, **SWING)


CLIPS = dict(Idle=idle, Walk=lambda: going(plus(READY, Cape=(-14, 0, 0)), WALK, 3.5, 4.5, 8, 0.8, 4, 4, 22, **SWING), Run=run,
             Hit=lambda: struck(READY, 1, Tail_1=(16, 0, 0), Cape=(-20, 0, 0)), Stagger=lambda: reeling(READY, 0.9, 2.0, Tail_1=(0, 14, 0), Tail_2=(0, 20, 0)), Die=lambda: falling(READY, 5, False, 14, 26, Cape=(4, 0, 0), Hood=(20, 0, 0)))

if __name__ == "__main__":
    beast = Beast("Scout", BONES, scout(), solve, CLIPS, {"Idle", "Walk", "Run"}, rolls=("Die",))
    beast.build(128, 4200, (-0.5, -0.6, -0.2), (0.5, 0.85, 1.45))
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {beast.wide(['Spine']):.2f} m wide")
    beast.finish("scout", [("Idle", 0, "f"), ("Idle", 48, "q"), ("Idle", 48, "l"), ("Walk", 4, "q"), ("Run", 3, "l"), ("Hit", 3, "q"), ("Stagger", 16, "q"), ("Die", 26, "q")], (0, 0, 0.62), 1.2, 52)
