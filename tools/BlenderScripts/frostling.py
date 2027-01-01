"""The frostling, a spirit of ice that hovers and throws icicles: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/frostling.py [-- --draft --show=Idle:0:q,Attack_1:14:l]
"""
import os
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hovering import HEM, flutter, hem  # noqa: E402
from two_legs import mix, plus, sided  # noqa: E402
from voxel_beast import SIDES, Beast, Coat, blend, drawn, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402
from winged import pair, poses, ready, solver, wave  # noqa: E402

DEEP, ICE, PALE, SNOW = (0.10, 0.27, 0.43), (0.27, 0.56, 0.73), (0.60, 0.84, 0.92), (0.90, 0.96, 0.99)
PAINTS = Coat({
    "dark": ((0.03, 0.09, 0.16), 0.10, 1),
    "blue": ((0.05, 0.42, 0.95), 0.0, 0),
    "glow": ((0.40, 0.88, 1.0), 0.0, 0),
    "spark": ((0.94, 1.0, 1.0), 0.0, 0),
}, 139)
LETTERS = {"k": "dark", "b": "blue", "V": "glow", "W": "spark"}

BONES = [("Root", (0, 0, 0), None), ("Body", (0, 21, 0), "Root"), ("Spine", (0, 23, 0), "Body"), ("Head", (0, 32, 1), "Spine"), ("Beard", (0, 32, 7), "Head")]
BONES += pair("Arm", (8, 30, 0), "Spine") + pair("Forearm", (9, 21, 0), "Arm_") + [("Icicle", (-9, 11, 3), "Forearm_R")] + hem()
BONES += [("Head_Socket", (0, 42, 0), "Head"), ("Mouth_Socket", (-9, 9, 6), "Forearm_R"), ("Hit_Socket", (-9, 9, 6), "Forearm_R")]


def ice(c, bright=0.0):
    """Clear ice with pale cracks; the lower, the whiter."""
    a, b = PAINTS.rough(c, 4.0), PAINTS.rough((c[0] + 31, c[1] + 7, c[2] + 13), 4.0)
    if abs(a - b) < 0.05:
        return PALE
    return blend(blend(ICE, DEEP, (a - 0.45) * 2.2) if a > 0.45 else blend(ICE, PALE, (0.45 - a) * 1.6), SNOW, min(0.8, max(0.0, (16 - c[1]) / 20) + bright))


def spike(m, bone, x, y, z, long, wide, down=True, s=1):
    for j in range(long):
        w = max(1, round(wide * (1 - j / long) + 0.3))
        yy = y - j - 1 if down else y + j
        for a in range(-w, w):
            for b in range(-w, w):
                px = x + a
                m.put(bone, (px if s > 0 else -px - 1, yy, z + b), blend(ICE, SNOW, min(1.0, 0.1 + j / long)) if (a + b) % 3 else PALE)


def frostling():
    m = Model("Frostling", PAINTS, 128)
    m.deep, m.still = 3, ("Body", "Spine")
    clear = lambda c, up, t, luck: ice(c)  # noqa: E731
    trunk(m, "Body", [(17, 0, 7.4, 6), (21, 0, 6.6, 5.2), (25, 0, 6, 5)], clear, None, axis=1, power=3.4)
    trunk(m, "Spine", [(23, 0, 6, 5), (28, 0, 7.6, 6), (32, 0, 7, 5.4)], clear, None, axis=1, power=3.4)
    # Its heart shines through the ice.
    drawn(m, "Spine", ["..bb..", ".bVVb.", "bVWWVb", "bVWWVb", ".bVVb.", "..bb.."], -3, 29, 5, LETTERS, 2)
    # A collar of snow.
    for x in range(-11, 11):
        for z in range(-9, 9):
            far = ((x + 0.5) / 10.4) ** 2 + ((z + 0.5) / 8.4) ** 2
            if far < 1:
                for y in range(29 - (x * 5 + z * 7) % 4 // 2 * (far > 0.6), 33 + (far < 0.7)):
                    m.put("Spine", (x, y, z), SNOW if PAINTS.rough((x, y, z), 2.0) < 0.62 else PALE)
    for stem, at, deep, lows in (("Front", 4, 5, (10, 0)), ("Side", 8, 0, (12, 3)), ("Back", 4, -5, (9, 1))):
        for name, s in SIDES:
            shift = 0 if s > 0 else 2
            spike(m, f"{stem}_{name}", at, 22, deep, 12, 3, s=s)
            m.box(f"{stem}_{name}", *sided(s, at - 2, 10, deep - 1, at + 1, 14, deep + 1), PALE)
            spike(m, f"{stem}End_{name}", at, 12, deep, 11 - lows[1] - shift, 2, s=s)
    # A large smooth head, sad and sly, and a crown of icicles.
    trunk(m, "Head", [(31, 0.5, 7, 6.2), (34, 0.5, 8.4, 7.4), (39, 0.5, 8.4, 7.4), (42, 0, 7, 6)], clear, None, axis=1, power=3.4)
    drawn(m, "Head", ["..kkk....kkk..", ".kVVVk..kVVVk.", "kVVWWk..kWWVVk", "kVVWWk..kWWVVk", "kbVVVk..kVVVbk", ".kbbk....kbbk.", "..kk......kk.."], -7, 41, 7, LETTERS, 2)
    for s in (1, -1):
        for i in range(4):
            m.box("Head", *sided(s, 1 + 2 * i, 41 - i // 2, 7, 3 + 2 * i, 43 - i // 2, 10), SNOW)
    m.box("Head", -3, 32, 7, 3, 34, 9, "dark")
    for x in (-3, 0, 2):
        m.box("Head", x, 32, 8, x + 1, 34, 10, SNOW)
    trunk(m, "Head", [(41, 0, 9, 8), (44, 0, 8.4, 7.4)], lambda c, up, t, luck: SNOW if PAINTS.rough(c, 2.0) < 0.6 else PALE, None, axis=1, power=3)
    for x, z, tall, w in ((0, 4, 11, 2), (-5, 4, 8, 2), (5, 4, 9, 2), (-7, -1, 6, 2), (7, -1, 6, 2), (-4, -5, 5, 2), (4, -5, 6, 2)):
        spike(m, "Head", x, 43, z, tall, w, False)
    for x, long in ((-3, 5), (-1, 8), (1, 7), (3, 4)):
        m.box("Beard", x - 1, 32 - long, 6, x + 1, 33, 8, SNOW if x % 4 else PALE)
    for name, s in SIDES:
        spike(m, f"Arm_{name}", 11, 31, 0, 7, 2, False, s)
        trunk(m, f"Arm_{name}", [(20, 0, 2.4, 2.4), (26, 0, 2.8, 2.8), (32, 0, 3.4, 3.4)], clear, None, axis=1, power=3.4, middle=s * 9)
        trunk(m, f"Forearm_{name}", [(12, 0, 3.6, 3.8), (17, 0, 3.4, 3.4), (22, 0, 2.6, 2.6)], lambda c, up, t, luck: ice(c, 0.1), None, axis=1, power=3.4, middle=s * 9)
        trunk(m, f"Forearm_{name}", [(17, 0, 4.6, 4.6), (20, 0, 4.2, 4.2)], lambda c, up, t, luck: SNOW if (c[0] + c[2]) % 3 else PALE, None, axis=1, power=3, middle=s * 9)
        for x, z, low in ((6, 1, 6), (9, 2, 4), (12, 1, 6), (9, -3, 7)):
            m.box(f"Forearm_{name}", *sided(s, x - 1, low + 3, z, x + 1, 13, z + 2), PALE)
            m.box(f"Forearm_{name}", *sided(s, x - 1, low, z, x, low + 3, z + 1), SNOW)
    # The icicle that grows in its hand before it throws.
    spike(m, "Icicle", 9, 11, 3, 13, 2, True, -1)
    spike(m, "Icicle", 9, 11, 3, 4, 2, False, -1)
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = ready(BONES, body=(0, 1.5, 0), Spine=(4, 0, 0), Head=(-2, 0, 0), Arm=(-16, 0, 18), Forearm=(-46, 0, -12), **HEM, **{"Icicle@": (0, 9, -3)})
pose, solve_ = poses(READY), solver(BONES)
OUT = {"Icicle@": (0, -9, 3)}


def solve(p):
    """The icicle lies hidden in the forearm while the hand is empty."""
    turns, places = solve_(p)
    places["Icicle"] = turns["Forearm_R"] @ Vector(p["Icicle@"])
    return turns, places


def idle():
    def at(f):
        t = f / 48
        return flutter(plus(READY, body=(0.6 * wave(t), 1.3 * wave(t, late=0.1), 0), Spine=(1.5 * wave(t), 3 * wave(t, late=0.3), 1.5 * wave(t)), Head=(-2 * wave(t, late=0.2), 6 * wave(t, late=0.1), -3 * wave(t)), Arm=(4 * wave(t, late=0.2), 0, 4 * wave(t)), Forearm=(6 * wave(t, late=0.4), 0, 0), Beard=(5 * wave(2 * t), 0, 4 * wave(t))), t, 0.45, 2)
    return 48, at


def run():
    lean = plus(READY, body=(0, 1, 0), Body=(14, 0, 0), Spine=(6, 0, 0), Head=(-16, 0, 0), Arm=(34, 0, 10), Forearm=(20, 0, 0), Front=(20, 0, 0), Side=(22, 0, 0), Back=(16, 0, 0), FrontEnd=(12, 0, 0), SideEnd=(12, 0, 0), BackEnd=(10, 0, 0), Beard=(20, 0, 0))

    def at(f):
        t = f / 20
        return flutter(plus(lean, body=(0, 0.9 * wave(t), 0), Spine=(0, 4 * wave(t, late=0.2), 0), Arm=(6 * wave(t), 0, 3 * wave(t)), Beard=(6 * wave(2 * t), 0, 0)), t, 0.5)
    return 20, at


THROW = (14, 14)


def throw():
    """Ice grows in its palm; then the arm comes round like a whip."""
    wind, rest = THROW
    hold = plus(READY, body=(0, 1, -1), Body=(-4, -10, 0), Spine=(-4, -12, 0), Head=(0, 20, 0), Arm=(-20, 0, 8), Arm_R=(-40, 0, 0), Forearm_R=(-50, 0, 0), **OUT)
    back = plus(READY, body=(0, 2, -4), Body=(-10, -20, 0), Spine=(-12, -28, 0), Head=(4, 44, 0), Arm=(-50, 0, 10), Arm_R=(-60, 0, -20), Forearm_R=(-30, 0, 0), **OUT)
    cast = plus(READY, body=(0, 0, 8), Body=(16, 14, 0), Spine=(16, 26, 0), Head=(-20, -36, 0), Arm=(36, 0, 20), Arm_R=(-130, 0, 0), Forearm_R=(46, 0, 0), Front=(26, 0, 0), Side=(26, 0, 0), Back=(20, 0, 0))
    after = plus(cast, Arm_R=(70, 20, 0), Spine=(6, 8, 0))
    return wind + rest, [(0, READY, "soft"), (6, hold, "soft"), (wind - 4, back, "soft"), (wind - 3, plus(back, Spine=(-2, -2, 0)), "soft"), (wind, cast, "fall"), (wind + 4, after, "land"), (wind + rest, READY, "soft")]


def hit():
    away = plus(READY, body=(0.6, 1, -5), Body=(-10, 0, 0), Spine=(-14, 14, 8), Head=(-8, 16, -12), Arm=(-30, 0, 40), Front=(18, 0, 0), Side=(14, 0, 0), Back=(18, 0, 0), Beard=(-20, 0, 0))
    return 14, [(0, READY, "soft"), (3, away, "land"), (7, mix(away, READY, 0.15), "soft"), (14, READY, "soft")]


def stagger():
    flung = plus(READY, body=(0, 2, -6), Body=(-14, 0, 0), Spine=(-20, 10, 8), Head=(-14, 14, 8), Arm=(-60, 0, 50), Forearm=(20, 0, 0), Front=(22, 0, 0), Back=(18, 0, 0))

    def low(k):
        return flutter(plus(READY, body=(1.4 * k, -0.5, -3), Spine=(16, 8 * k, 10 * k), Head=(14, 12 * k, 14 * k), Arm=(10, 0, 20), Forearm=(20, 0, 0), Beard=(10, 0, 14 * k)), k * 0.3, 0.8)
    return 48, [(0, READY, "soft"), (4, flung, "land"), (10, low(0.6), "fall"), (17, low(-1), "soft"), (24, low(0.9), "soft"), (32, low(-0.7), "soft"), (39, low(0.2), "soft"), (48, READY, "soft")]


def die():
    """It loses its hold on the air and breaks on the ground."""
    cry = plus(READY, body=(0, 4, -3), Body=(-8, 0, 0), Spine=(-18, 0, 0), Head=(-22, 0, 10), Arm=(-110, 0, 40), Forearm=(30, 0, 0))
    heap = plus(READY, Body=(0, 0, 0), Spine=(70, 14, 0), Head=(24, 20, 10), Arm=(-70, 0, 56), Forearm=(20, 0, 0), Front=(-84, 0, 14), Side=(0, 0, 72), Back=(74, 0, 0), FrontEnd=(-10, 0, 20), SideEnd=(0, 0, 8), BackEnd=(0, 0, -10), Beard=(-20, 0, 0))
    return 26, [(0, READY, "soft"), (6, cry, "land"), (10, mix(cry, heap, 0.35), "fall"), (15, heap, "line"), (18, plus(heap, Spine=(-8, 0, 0), Arm=(-8, 0, -6)), "land"), (21, heap, "fall"), (26, heap, "line")]


CLIPS = dict(Idle=idle, Run=run, Attack_1=throw, Hit=hit, Stagger=stagger, Die=die)

if __name__ == "__main__":
    beast = Beast("Frostling", BONES, frostling(), solve, CLIPS, {"Idle", "Run"}, rolls=("Die",), flies=("Idle", "Run", "Attack_1", "Hit", "Stagger"))
    beast.build(128, 4200, (-0.6, -0.5, -0.1), (0.6, 0.5, 1.8))
    print(f"   is {beast.wide(['Spine']):.2f} m wide")
    beast.finish("frostling", [("Idle", 0, "f"), ("Idle", 12, "b"), ("Run", 3, "l"), ("Attack_1", 6, "q"), ("Attack_1", 11, "q"), ("Attack_1", 14, "l"), ("Stagger", 17, "q"), ("Die", 26, "q")], (0, 0, 0.78), 1.35, 52)
