"""The emberling, a live coal with a grin: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/emberling.py [-- --draft --show=Idle:0:q,Attack_1:12:l]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from two_legs import falling, frame, going, idling, mix, plus, poses, ready, reeling, sided, solver, speed, struck, wave  # noqa: E402, F401
from voxel_beast import DRAFT, SIDES, Beast, Coat, blend, drawn, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

DARK, COAL, ASH = (0.06, 0.045, 0.05), (0.14, 0.105, 0.11), (0.32, 0.27, 0.27)
PAINTS = Coat({
    "dark": ((0.03, 0.02, 0.02), 0.10, 1),
    "red": ((0.80, 0.12, 0.02), 0.0, 0),
    "ember": ((1.0, 0.33, 0.03), 0.0, 0),
    "amber": ((1.0, 0.62, 0.08), 0.0, 0),
    "spark": ((1.0, 0.95, 0.62), 0.0, 0),
}, 131)
LETTERS = {"k": "dark", "r": "red", "e": "ember", "Y": "amber", "W": "spark"}

HIP = (5, 6, 4, 2, 0)
BONES = frame((0, 5, 0), (0, 7, 0), (0, 13, -6), HIP, (10, 14, 9, 0))
BONES += [("Flame_1", (0, 24, 0), "Head"), ("Flame_2", (-5, 23, -3), "Head"), ("Flame_3", (5, 23, -2), "Head"), ("Flame_4", (0, 30, 0), "Flame_1")]
BONES += [("Head_Socket", (0, 25, 0), "Head"), ("Mouth_Socket", (0, 13, 11), "Spine"), ("Hit_Socket", (-12, 3, 2), "Forearm_R")]


def coal(c, bright=0.0):
    """Black facets, and fire in the seams between them."""
    x, y, z = c
    a, b = PAINTS.rough((x, y, z), 4.6), PAINTS.rough((x + 40, y + 9, z + 17), 4.6)
    if abs(a - b) < 0.035:
        return "ember" if PAINTS.rough(c, 2.0) > 0.45 else "red"
    return blend(blend(COAL, DARK, (a - 0.5) * 2) if a > 0.5 else blend(COAL, ASH, (0.5 - a) * 1.4), ASH, bright)


def emberling():
    m = Model("Emberling", PAINTS, 128)
    m.deep, m.still = 3, ("Pelvis", "Spine")
    m.box("Pelvis", -5, 4, -5, 5, 8, 5, DARK)
    rock = lambda c, up, t, luck: coal(c)  # noqa: E731
    # A round lump, cut open across: the lower half is the jaw, the upper one lifts.
    trunk(m, "Spine", [(4, 0, 7, 6.5), (7, 0, 10.4, 9.6), (12, 0, 11.4, 10.6), (14, 0, 11.4, 10.6)], rock, None, axis=1, power=3.0)
    trunk(m, "Head", [(14, 0, 11.4, 10.6), (19, 0, 11, 10.2), (23, 0, 8.4, 7.8), (25, 0, 5.6, 5)], rock, None, axis=1, power=3.0)
    for bone, y in (("Spine", 13), ("Head", 14)):
        trunk(m, bone, [(y, 0, 9.6, 8.8), (y + 1, 0, 9.6, 8.8)], lambda c, up, t, luck: "spark" if abs(c[0]) < 4 and c[2] < 4 else "amber", None, axis=1, power=3.0)
    # Teeth are splinters of coal before the fire.
    for x in (-8, -5, -2, 1, 4, 7):
        m.box("Spine", x, 13, 8 if abs(x + 0.5) > 6 else 9, x + 2, 16, 10 if abs(x + 0.5) > 6 else 11, DARK)
    for x in (-7, -3, 2, 6):
        m.box("Head", x, 12, 9, x + 1, 15, 11, ASH)
    drawn(m, "Head", ["kkk..........kkk", "kYYkk......kkYYk", "kYWYYk....kYYWYk", "kYWWYk....kYWWYk", "keYYek....keYYek", ".keek......keek."], -8, 22, 9, LETTERS, 2)
    for s in (1, -1):
        for i in range(4):
            m.box("Head", *sided(s, 2 + i * 2, 20 + i, 8, 4 + i * 2, 22 + i, 12), blend(COAL, ASH, 0.4))
    for name, s in SIDES:
        m.box(f"Leg_{name}", *sided(s, 2, 3, -3, 8, 7, 3), COAL)
        m.box(f"Shin_{name}", *sided(s, 3, 2, -2, 7, 5, 2), "ember")
        m.box(f"Foot_{name}", *sided(s, 1, 0, -4, 9, 3, 6), blend(COAL, ASH, 0.2))
        for x in (1, 4, 7):
            m.box(f"Foot_{name}", *sided(s, x, 0, 6, x + 2, 2, 8), ASH)
        m.box(f"Arm_{name}", *sided(s, 10, 8, -2, 14, 15, 2), COAL)
        m.box(f"Arm_{name}", *sided(s, 11, 7, -1, 13, 9, 1), "ember")
        trunk(m, f"Forearm_{name}", [(2, 0, 3.6, 3.8), (5, 0, 4.4, 4.6), (9, 0, 3.4, 3.4)], rock, None, axis=1, power=3.4, middle=s * 12)
        for z in (-3, 0, 3):
            m.box(f"Forearm_{name}", *sided(s, 11, 1, z - 1, 13, 4, z + 1), "amber")
    # Four tongues of flame for its hair.
    for bone, x, z, parts in (("Flame_1", 0, 0, ((24, 27, 4, "red"), (26, 30, 3, "ember"), (29, 32, 2, "amber"))), ("Flame_4", 0, 0, ((31, 34, 2, "amber"), (34, 37, 1, "spark"))),
                              ("Flame_2", -6, -3, ((22, 26, 3, "red"), (26, 29, 2, "ember"), (29, 31, 1, "amber"))), ("Flame_3", 6, -2, ((22, 25, 3, "red"), (25, 28, 2, "ember"), (28, 33, 1, "amber")))):
        for y0, y1, w, paint in parts:
            m.box(bone, x - w, y0, z - w, x + w, y1, z + w, paint)
    m.waste = 0.1
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = ready(BONES, body=(0, 0, 0), Spine=(4, 0, 0), Head=(-15, 0, 0), Arm=(-6, 0, 18), Forearm=(-24, 0, -10), l=(5.5, 0, 1), r=(-5.5, 0, -1), lt=(0, 16), rt=(0, 16))
pose, solve = poses(READY), solver(BONES, knees=(0.6, 0, 1), ball=5)
WALK, RUN = (12, 0.52, 8.0), (9, 0.36, 12.0)
BURN = dict(Flame_1=(3, 0.0, (7, 0, 9)), Flame_4=(3, 0.25, (12, 0, 16)), Flame_2=(4, 0.3, (9, 0, 12)), Flame_3=(4, 0.6, (9, 0, 12)))
SLAP = (12, 16)


def slap():
    """Blows itself up with the mouth wide open, then throws itself forward with one fist."""
    wind, rest = SLAP
    drawn_ = plus(READY, body=(0, 1, -4), Pelvis=(-8, -14, 0), Spine=(-10, -20, 0), Head=(-26, 6, 0), Arm=(-30, 0, 24), Arm_R=(-70, 0, -10), Forearm_R=(-10, 0, 0), Flame_1=(-14, 0, 0), Flame_4=(-14, 0, 0), l=(1, 0, 2), r=(-1, 0, -3))
    met = plus(READY, body=(0, 1.5, 17), Pelvis=(12, 16, 0), Spine=(14, 26, 0), Head=(0, -12, 0), Arm=(20, 0, 20), Arm_R=(-120, 0, 0), Forearm_R=(20, 0, 0), Flame_1=(-34, 0, 0), Flame_2=(-34, 0, 0), Flame_3=(-34, 0, 0), Flame_4=(-20, 0, 0), l=(1, 0, 17), r=(-1, 0, 11), rt=(30, 0))
    after = plus(met, body=(0, -1.5, 0), Spine=(6, 10, 0), Arm_R=(60, 0, 0), Flame_1=(60, 0, 0), Flame_2=(50, 0, 0), Flame_3=(50, 0, 0))
    return wind + rest, [(0, READY, "soft"), (wind - 4, drawn_, "soft"), (wind - 3, plus(drawn_, Head=(-3, 0, 0)), "soft"), (wind, met, "fall"), (wind + 3, after, "land"), (wind + 6, mix(after, READY, 0.15), "soft"), (wind + rest, READY, "soft")]


CLIPS = dict(Idle=lambda: idling(READY, 36, 1.1, Head=(2, 0.2, (-4, 0, 0)), **BURN), Walk=lambda: going(READY, WALK, 3, 5.5, 16, 1.6, 2, 9, 22, (8, 20), 0.0, Head=(2, 0.1, (-5, 0, 0)), **BURN),
             Run=lambda: going(plus(READY, Flame_1=(-24, 0, 0), Flame_2=(-24, 0, 0), Flame_3=(-24, 0, 0), Flame_4=(-14, 0, 0)), RUN, 4, 5.5, 16, 1.8, 8, 9, 34, (8, 20), 0.4, Head=(2, 0.1, (-8, 0, 0)), **BURN), Attack_1=slap,
             Hit=lambda: struck(READY, 0.9, Flame_1=(24, 0, 10), Flame_2=(24, 0, 0), Flame_3=(24, 0, 0)), Stagger=lambda: reeling(plus(READY, Flame_1=(0, 0, 0)), 0.7, 1.0, Flame_1=(0, 0, 30), Flame_2=(0, 0, 50), Flame_3=(0, 0, 50), Flame_4=(0, 0, 30)),
             Die=lambda: falling(READY, 5.5, True, 12, 24, Flame_1=(-50, 0, 0), Flame_2=(-50, 0, 20), Flame_3=(-50, 0, -20), Flame_4=(-30, 0, 0)))

if __name__ == "__main__":
    beast = Beast("Emberling", BONES, emberling(), solve, CLIPS, {"Idle", "Walk", "Run"}, rolls=("Die",))
    beast.build(128, (-0.6, -0.5, -0.05), (0.6, 0.5, 1.2))
    far = beast.reach("Attack_1", SLAP[0])
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {beast.wide(['Spine']):.2f} m wide, slaps {far:.2f} m ahead")
    assert DRAFT or abs(far - 1.3) < 0.4
    beast.finish("emberling", [("Idle", 0, "f"), ("Walk", 3, "q"), ("Run", 2, "l"), ("Attack_1", 8, "q"), ("Attack_1", 12, "l"), ("Hit", 3, "q"), ("Stagger", 16, "q"), ("Die", 24, "q")], (0, 0, 0.5), 1.0, 52)
