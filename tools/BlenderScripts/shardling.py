"""The shardling, a splinter man grown from a geode: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/shardling.py [-- --draft --show=Idle:0:q,Attack_1:13:l]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from two_legs import falling, frame, going, idling, mix, plus, poses, ready, reeling, sided, solver, speed, struck  # noqa: E402
from voxel_beast import DRAFT, SIDES, Beast, Coat, blend, drawn, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

ROCK_DARK, ROCK, ROCK_LIGHT = (0.13, 0.11, 0.16), (0.25, 0.22, 0.29), (0.40, 0.36, 0.44)
VIOLET, ROSE, PALE = (0.28, 0.13, 0.55), (0.62, 0.22, 0.66), (0.90, 0.62, 0.90)
PAINTS = Coat({
    "dark": ((0.05, 0.03, 0.08), 0.10, 1),
    "white": ((0.97, 0.88, 1.0), 0.03, 1),
    "deep": ((0.36, 0.06, 0.70), 0.0, 0),
    "glow": ((0.95, 0.30, 0.95), 0.0, 0),
    "spark": ((1.0, 0.88, 1.0), 0.0, 0),
}, 137)
LETTERS = {"k": "dark", "d": "deep", "V": "glow", "W": "spark"}

HIP = (5, 14, 8, 3, 0)
BONES = frame((0, 13, 0), (0, 17, 0), (0, 29, 1), HIP, (10, 27, 18, 0))
BONES += [("Jaw", (0, 29, 3), "Head"), ("Head_Socket", (0, 44, 0), "Head"), ("Mouth_Socket", (0, 29, 9), "Head"), ("Hit_Socket", (-11, 2, 0), "Forearm_R")]


def rock(c, bright=0.0):
    spot = PAINTS.rough(c, 3.4)
    return blend(blend(ROCK, ROCK_DARK, (spot - 0.5) * 2.2) if spot > 0.5 else blend(ROCK, ROCK_LIGHT, (0.5 - spot) * 1.8), ROCK_LIGHT, bright)


def gem(c, y0, y1, side=0):
    """Cut stone: deep below, pale at the tip, one facet lighter than the next."""
    k = (c[1] - y0) / max(1, y1 - y0)
    base = blend(VIOLET, ROSE, k * 2) if k < 0.5 else blend(ROSE, PALE, (k - 0.5) * 2)
    return blend(base, PALE, 0.22 if (c[0] - c[2] + side) % 5 < 2 else 0.0)


def crystal(m, bone, x, y, z, tall, wide, lean=(0, 0), down=False, s=1):
    """Grows from (x, y, z), leans by so much over its height, and ends in a point. Down it hangs."""
    for j in range(tall):
        k = j / tall
        w = wide if k < 0.62 else max(1, round(wide * (1 - (k - 0.62) / 0.42)))
        cx, cz, cy = x + lean[0] * k, z + lean[1] * k, y - j - 1 if down else y + j
        for a in range(-w, w):
            for b in range(-w, w):
                if w > 2 and a in (-w, w - 1) and b in (-w, w - 1):
                    continue
                px, pz = round(cx) + a, round(cz) + b
                m.put(bone, (px if s > 0 else -px - 1, cy, pz), gem((px, j, pz), 0, tall))


def shardling():
    m = Model("Shardling", PAINTS, 128)
    m.deep, m.still = 3, ("Pelvis", "Spine")
    stone = lambda c, up, t, luck: rock(c)  # noqa: E731
    trunk(m, "Pelvis", [(11, 0, 6, 5), (14, 0, 7, 6), (18, 0, 6, 5)], stone, None, axis=1, power=4)
    trunk(m, "Spine", [(16, 0, 6, 5), (21, 0, 8.4, 6.6), (27, 0, 9.4, 7), (30, 0, 7, 5.4)], stone, None, axis=1, power=4)
    # The geode in its chest is broken open: rings of pale stone round a hollow full of light.
    drawn(m, "Spine", ["....www.....", "..wwVVVww...", ".wVVdddVVw..", ".wVdWWddVVw.", "wVdWWWWddVw.", "wVddWWWdVVw.", ".wVVddddVw..", "..wVVVVVw...", "...wwwww...."], -6, 29, 6, {**LETTERS, "w": "white"}, 2)
    for x, y, z, tall, wide, lean in ((-4, 24, -6, 16, 2, (-5, -4)), (1, 25, -6, 20, 3, (1, -5)), (6, 23, -6, 14, 2, (5, -4)), (-2, 17, -6, 9, 2, (-2, -5))):
        crystal(m, "Spine", x, y, z, tall, wide, lean)
    # A face of rock under a crown of crystals.
    trunk(m, "Head", [(29, 1, 6.4, 5.6), (31, 1, 7.4, 6.4), (36, 1, 7.4, 6.4), (38, 0.5, 6, 5.4)], lambda c, up, t, luck: rock(c, 0.3), None, axis=1, power=4)
    drawn(m, "Head", ["kkkk......kkkk", "kVVkkk..kkkVVk", "kVWVVk..kVVWVk", ".kVWVk..kVWVk.", "..kkk....kkk.."], -7, 36, 7, LETTERS, 2)
    for s in (1, -1):
        for i in range(4):
            m.box("Head", *sided(s, 1 + 2 * i, 34 + i, 7, 3 + 2 * i, 36 + i, 10), rock((i, 34, 7), 0.6))
    for x, z, tall, wide, lean in ((0, 0, 11, 3, (0, -2)), (-5, 1, 8, 2, (-3, -1)), (5, 1, 9, 2, (3, -1)), (-2, -4, 7, 2, (-1, -3)), (3, -4, 6, 2, (2, -3))):
        crystal(m, "Head", x, 36, z, tall, wide, lean)
    trunk(m, "Jaw", [(26, 2, 4.6, 4.6), (29, 2, 6.2, 5.8)], stone, None, axis=1, power=4)
    for x in (-5, -2, 1, 4):
        m.box("Jaw", x, 28, 6, x + 1, 31, 8, "white")
    for name, s in SIDES:
        trunk(m, f"Leg_{name}", [(7, 0, 3, 3.2), (12, 0, 3.6, 4), (15, 0, 3, 3.4)], stone, None, axis=1, power=4, middle=s * 5)
        trunk(m, f"Shin_{name}", [(3, 0, 3.4, 3.4), (7, 0, 3.6, 3.8), (9, 0, 2.6, 2.6)], lambda c, up, t, luck: gem((abs(c[0]), c[1], c[2]), -2, 14), None, axis=1, power=4, middle=s * 5)
        m.box(f"Foot_{name}", *sided(s, 2, 0, -4, 8, 3, 5), rock((2, 0, s)))
        m.box(f"Foot_{name}", *sided(s, 3, 0, 5, 7, 2, 7), rock((2, 0, s), 0.6))
        # Shoulders of crystal, arms of rock, and long blades for hands.
        crystal(m, f"Arm_{name}", 11, 26, 0, 9, 3, (3, 0), s=s)
        crystal(m, f"Arm_{name}", 8, 27, -2, 6, 2, (1, -2), s=s)
        trunk(m, f"Arm_{name}", [(17, 0, 2.6, 2.6), (22, 0, 3, 3), (28, 0, 3.4, 3.4)], stone, None, axis=1, power=4, middle=s * 10)
        trunk(m, f"Forearm_{name}", [(12, 0, 3.6, 3.8), (16, 0, 3.6, 3.8), (19, 0, 2.6, 2.6)], lambda c, up, t, luck: rock(c, 0.25), None, axis=1, power=4, middle=s * 11)
        crystal(m, f"Forearm_{name}", 11, 13, 1, 12, 3, (0, 0), True, s)
        crystal(m, f"Forearm_{name}", 13, 13, -2, 7, 2, (1, -1), True, s)
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = ready(BONES, body=(0, -0.6, 0), Spine=(8, 0, 0), Head=(-6, 0, 0), Arm=(-18, 0, 20), Forearm=(-46, 0, -10), l=(5.5, 0, 2), r=(-5.5, 0, -2), lt=(0, 14), rt=(0, 14))
pose, solve = poses(READY), solver(BONES, knees=(0.4, 0, 1), ball=5)
WALK, RUN = (16, 0.56, 12.0), (11, 0.40, 15.0)
STAB = (13, 16)


def idle():
    frames, at = idling(READY, 48, 1.1)
    return frames, lambda f: at((f // 6) * 6 + min(6, (f % 6) * 2))


def stab():
    """Turns its whole body away and drives one blade forward like a spear."""
    wind, rest = STAB
    drawn_ = plus(READY, body=(0, -0.4, -4), Pelvis=(-3, -18, 0), Spine=(-8, -30, 0), Head=(4, 44, 0), Jaw=(14, 0, 0), Arm=(-44, 0, 6), Arm_R=(62, 0, -14), Forearm_R=(-56, 0, 0), l=(0, 0, 3), r=(0, 0, -4))
    met = plus(READY, body=(0, -2.6, 13), Pelvis=(6, 18, 0), Spine=(14, 32, 0), Head=(-10, -44, 0), Arm=(40, 0, 20), Arm_R=(-128, 0, -14), Forearm_R=(54, 0, 0), l=(0, 0, 18), r=(0, 0, -3), rt=(36, 0))
    held = plus(met, Spine=(2, 2, 0))
    return wind + rest, [(0, READY, "soft"), (wind - 5, drawn_, "soft"), (wind - 3, drawn_, "soft"), (wind, met, "fall"), (wind + 4, held, "land"), (wind + 7, held, "soft"), (wind + rest, READY, "soft")]


CLIPS = dict(Idle=idle, Walk=lambda: going(READY, WALK, 3.5, 5.5, 14, 0.7, 4, 6, 24, (8, 22)), Run=lambda: going(plus(READY, Arm=(30, 0, 6)), RUN, 5, 5.5, 12, 1.3, 12, 7, 24, (8, 22), 1.6), Attack_1=stab,
             Hit=lambda: struck(READY, 0.9), Stagger=lambda: reeling(plus(READY, Spine=(-8, 0, 0)), 0.9, 2.0), Die=lambda: falling(READY, 5.5, True, 14, 26))

if __name__ == "__main__":
    beast = Beast("Shardling", BONES, shardling(), solve, CLIPS, {"Idle", "Walk", "Run"}, rolls=("Die",))
    beast.build(128, 4200, (-0.7, -0.7, -0.05), (0.7, 0.5, 1.7))
    far = beast.reach("Attack_1", STAB[0])
    print(f"   walks {speed(WALK):.2f} m/s, runs {speed(RUN):.2f} m/s, is {beast.wide(['Spine', 'Arm_L', 'Arm_R']):.2f} m wide, stabs {far:.2f} m ahead")
    assert DRAFT or abs(far - 1.6) < 0.4
    beast.finish("shardling", [("Idle", 0, "f"), ("Idle", 0, "b"), ("Run", 3, "l"), ("Attack_1", 9, "q"), ("Attack_1", 13, "l"), ("Attack_1", 13, "q"), ("Stagger", 16, "q"), ("Die", 26, "q")], (0, 0, 0.72), 1.3, 52)
