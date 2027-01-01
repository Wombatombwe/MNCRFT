"""The shade, an empty hood with long claws that hovers in the dark: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/shade.py [-- --draft --show=Idle:0:q,Attack_1:12:q]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hovering import HEM, flutter, hem  # noqa: E402
from two_legs import mix, plus  # noqa: E402
from voxel_beast import DRAFT, SIDES, Beast, Coat, blend, drawn, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402
from winged import pair, poses, ready, solver, wave  # noqa: E402

DEEP, CLOTH, LIGHT, PALE = (0.075, 0.05, 0.17), (0.17, 0.12, 0.34), (0.29, 0.21, 0.52), (0.44, 0.34, 0.74)
PAINTS = Coat({
    "void": ((0.012, 0.008, 0.02), 0.0, 1),
    "claw": ((0.56, 0.50, 0.70), 0.06, 1),
    "claw_dark": ((0.16, 0.12, 0.24), 0.10, 1),
    "silver": ((0.48, 0.48, 0.56), 0.10, 1),
    "violet": ((0.34, 0.07, 0.72), 0.0, 0),
    "glow": ((0.66, 0.26, 1.0), 0.0, 0),
    "spark": ((0.95, 0.80, 1.0), 0.0, 0),
}, 103)
LETTERS = {"k": "void", "v": "violet", "V": "glow", "W": "spark"}

BONES = [("Root", (0, 0, 0), None), ("Body", (0, 22, 0), "Root"), ("Spine", (0, 24, 0), "Body"), ("Head", (0, 34, 1), "Spine"), ("Tip", (0, 45, -6), "Head")]
BONES += pair("Arm", (8, 31, 0), "Spine") + pair("Forearm", (9, 23, 0), "Arm_")
BONES += hem()
BONES += [("Head_Socket", (0, 46, 0), "Head"), ("Mouth_Socket", (0, 37, 9), "Head"), ("Hit_Socket", (-9, 6, 4), "Forearm_R")]


def cloth(c, bright=0.0):
    """Folds run down; the lower, the paler, as if it were thinning away."""
    fold = PAINTS.rough((c[0] * 2.4, c[1] * 0.3, c[2] * 2.4), 3.0)
    base = blend(CLOTH, DEEP, (fold - 0.5) * 3) if fold > 0.5 else blend(CLOTH, LIGHT, (0.5 - fold) * 2.4)
    return blend(base, PALE, min(0.75, max(0.0, (20 - c[1]) / 24) + bright))


def shade():
    m = Model("Shade", PAINTS, 128)
    m.deep, m.still = 3, ("Body", "Spine")
    wear = lambda c, up, t, luck: cloth(c)  # noqa: E731
    trunk(m, "Body", [(18, 0, 8, 6), (22, 0, 7, 5.4), (26, 0, 6.4, 5)], wear, None, axis=1, power=3)
    trunk(m, "Spine", [(24, 0, 6.4, 5), (30, 0, 8, 6), (34, 0, 7, 5.4)], wear, None, axis=1, power=3)
    # A mantle with a torn hem, held by a clasp that glows.
    trunk(m, "Spine", [(28, 0, 10.4, 7.5), (31, 0, 10, 7.5), (35, 0, 7, 6)], lambda c, up, t, luck: cloth(c, 0.22), None, axis=1, power=3)
    for x, low in ((-9, 25), (-5, 27), (2, 26), (6, 24)):
        m.box("Spine", x, low, 5, x + 3, 29, 7, cloth((x, low + 9, 5), 0.15))
        m.box("Spine", x, low + 1, -7, x + 3, 29, -5, cloth((x, low + 9, 5), 0.1))
    m.box("Spine", -3, 28, 6, 3, 34, 8, "silver")
    drawn(m, "Spine", [".VV.", "VWWV", "VWWV", ".VV."], -2, 33, 8, LETTERS)
    # Strips of the robe in place of legs.
    for stem, at, deep, lows in (("Front", 4, 5, (9, 3)), ("Side", 8, 0, (11, 5)), ("Back", 4, -5, (8, 1))):
        for name, s in SIDES:
            shift = 0 if s > 0 else 2
            for bone, top, low, w in ((stem, 22, 10, 4), (stem + "End", 11, lows[1] + shift, 3)):
                for y in range(low, top):
                    wide = w if y > low + 2 else w - 1
                    for a in range(-wide, wide):
                        ragged = (a * 7 + y) % 5 == 0 and y < low + 3
                        if ragged:
                            continue
                        x = s * at + (a if stem != "Side" else 0)
                        cells = [(x, y, deep), (x, y, deep - 1)] if stem != "Side" else [(round(s * at - (s < 0)), y, a), (round(s * (at - 1) - (s < 0)), y, a)]
                        for c in cells:
                            m.put(f"{bone}_{name}", c, cloth(c))
    # The hood, and nothing in it but eyes.
    trunk(m, "Head", [(33, 0, 7, 6), (36, 0, 9, 8), (41, 0, 9.4, 8.4), (45, -1, 8, 7), (48, -2, 5, 5)], lambda c, up, t, luck: cloth(c, 0.05), None, axis=1, power=2.8)
    for x in range(-7, 7):
        for y in range(34, 46):
            if ((x + 0.5) / 7) ** 2 + ((y + 0.5 - 40) / 6.2) ** 2 < 1:
                for z in range(4, 10):
                    m.put("Head", (x, y, z), None)
                m.put("Head", (x, y, 4), "void")
    drawn(m, "Head", ["VV........VV", "VWVV....VVWV", "vVWWV..VWWVv", ".vVWV..VWVv.", "..vv....vv.."], -6, 42, 5, LETTERS)
    for a in range(0, 360, 6):
        # A pale edge round the opening.
        x, y = 7.6 * math.cos(math.radians(a)), 40 + 6.8 * math.sin(math.radians(a))
        for z in (5, 6, 7, 8):
            m.put("Head", (math.floor(x), math.floor(y), z), cloth((x, 30, z), 0.4))
    for y0, y1, z0, z1, w in ((43, 49, -11, -6, 3), (40, 46, -14, -10, 2), (36, 41, -15, -13, 1)):
        m.box("Tip", -w, y0, z0, w, y1, z1, cloth((w, y0 - 8, z0)))
    for name, s in SIDES:
        trunk(m, f"Arm_{name}", [(22, 0, 3.4, 3.4), (28, 0, 3.6, 3.8), (33, 0, 3, 3)], wear, None, axis=1, power=3, middle=s * 9)
        # Wide sleeves, and claws as long as the forearm.
        trunk(m, f"Forearm_{name}", [(13, 0, 5, 5.4), (18, 0, 4, 4.2), (24, 0, 3.2, 3.2)], lambda c, up, t, luck: cloth((c[0], c[1] + 4, c[2]), 0.1), None, axis=1, power=3, middle=s * 9)
        m.box(f"Forearm_{name}", *((6, 11, -2, 12, 14, 3) if s > 0 else (-12, 11, -2, -6, 14, 3)), "claw_dark")
        for x, z, low in ((6, 2, 4), (8, 3, 2), (10, 2, 4), (11, -1, 7)):
            x0 = x if s > 0 else -x - 1
            m.box(f"Forearm_{name}", x0, low + 3, z, x0 + 1, 12, z + 2, "claw")
            m.box(f"Forearm_{name}", x0, low, z + 1, x0 + 1, low + 4, z + 2, "claw")
    return m


# ------------------------------------------------------------------------------------------------- movements
READY = ready(BONES, body=(0, 1, 0), Spine=(6, 0, 0), Head=(-4, 0, 0), Arm=(-24, 0, 14), Forearm=(-52, 0, -10), **HEM)
pose, solve = poses(READY), solver(BONES)


def idle():
    def at(f):
        t = f / 48
        return flutter(plus(READY, body=(0.8 * wave(t), 1.4 * wave(t, late=0.1), 0), Spine=(2 * wave(t), 3 * wave(t, late=0.3), 2 * wave(t)), Head=(-2 * wave(t, late=0.2), 6 * wave(t, late=0.1), -3 * wave(t)), Arm=(5 * wave(t, late=0.2), 0, 4 * wave(t)), Forearm=(6 * wave(t, late=0.4), 0, 0), Tip=(8 * wave(t, late=0.4), 0, 6 * wave(t))), t, 1.0)
    return 48, at


def run():
    """Leans into the night, claws first, the hem streaming behind."""
    lean = plus(READY, body=(0, 1.5, 0), Body=(20, 0, 0), Spine=(8, 0, 0), Head=(-24, 0, 0), Arm=(-34, 0, 4), Forearm=(14, 0, 0), Front=(26, 0, 0), Side=(28, 0, 0), Back=(20, 0, 0), FrontEnd=(14, 0, 0), SideEnd=(16, 0, 0), BackEnd=(14, 0, 0), Tip=(-26, 0, 0))

    def at(f):
        t = f / 16
        return flutter(plus(lean, body=(0, 0.9 * wave(t), 0), Spine=(0, 5 * wave(t, late=0.2), 0), Arm=(6 * wave(t), 0, 0), Arm_R=(-12 * wave(t), 0, 0), Tip=(8 * wave(t, late=0.3), 0, 0)), t, 0.8)
    return 16, at


SLASH = (12, 16)


def slash():
    """One claw far back over the shoulder, then aslant down through everything."""
    wind, rest = SLASH
    drawn_ = plus(READY, body=(0, 3, -4), Body=(-8, -14, 0), Spine=(-10, -26, 6), Head=(4, 32, 0), Arm=(-20, 0, 20), Arm_R=(-120, 0, 10), Forearm_R=(36, 0, 0), Front=(-10, 0, 0), Back=(-8, 0, 0))
    met = plus(READY, body=(1, 0, 16), Body=(16, 16, 0), Spine=(12, 28, -6), Head=(-16, -36, 0), Arm=(30, 0, 24), Arm_R=(-118, 0, 0), Forearm_R=(44, 0, 0), Forearm=(-10, 0, 0), Front=(34, 0, 0), Side=(36, 0, 0), Back=(30, 0, 0), Tip=(-30, 0, 0))
    past = plus(met, Spine=(4, 14, 0), Arm_R=(52, 20, 0), body=(0, 1, 1))
    return wind + rest, [(0, READY, "soft"), (wind - 4, drawn_, "soft"), (wind - 2, plus(drawn_, Spine=(-3, -3, 0)), "soft"), (wind, met, "fall"), (wind + 3, past, "land"), (wind + rest, READY, "soft")]


def hit():
    away = plus(READY, body=(0.6, 1, -5), Body=(-10, 0, 0), Spine=(-16, 14, 8), Head=(-8, 16, -12), Arm=(-30, 0, 40), Front=(20, 0, 0), Side=(16, 0, 0), Back=(20, 0, 0), Tip=(24, 0, 0))
    return 14, [(0, READY, "soft"), (3, away, "land"), (7, mix(away, READY, 0.15), "soft"), (14, READY, "soft")]


def stagger():
    """Shrinks as if in the light: folded up, the claws before its eyes."""
    flung = plus(READY, body=(0, 2, -6), Body=(-14, 0, 0), Spine=(-22, 10, 8), Head=(-14, 14, 8), Arm=(-60, 0, 50), Forearm=(20, 0, 0), Front=(24, 0, 0), Back=(20, 0, 0))

    def low(k):
        return flutter(plus(READY, body=(1.4 * k, 0, -3), Spine=(26, 8 * k, 8 * k), Head=(22, 10 * k, 12 * k), Arm=(-66, 0, -6), Forearm=(-50, 0, -14), Tip=(18, 0, 10 * k)), k * 0.3, 1.2)
    return 48, [(0, READY, "soft"), (4, flung, "land"), (10, low(0.6), "fall"), (17, low(-1), "soft"), (24, low(0.9), "soft"), (32, low(-0.7), "soft"), (39, low(0.2), "soft"), (48, READY, "soft")]


def die():
    """Throws its claws up; then the cloth is empty and falls in a heap."""
    cry = plus(READY, body=(0, 4, -3), Body=(-10, 0, 0), Spine=(-20, 0, 0), Head=(-26, 0, 10), Arm=(-120, 0, 40), Forearm=(40, 0, 0), Front=(-16, 0, 0), Side=(0, 0, 24), Back=(-20, 0, 0))
    heap = plus(READY, Body=(0, 0, 0), Spine=(60, 10, 0), Head=(44, 16, 0), Arm=(-90, 0, 50), Forearm=(20, 0, 0), Front=(-86, 0, 10), Side=(0, 0, 74), Back=(76, 0, 0), FrontEnd=(-6, 0, 0), SideEnd=(0, 0, 4), BackEnd=(0, 0, 0), Tip=(30, 0, 0))
    half = mix(cry, heap, 0.35)
    return 26, [(0, READY, "soft"), (6, cry, "land"), (10, half, "fall"), (16, heap, "line"), (19, plus(heap, Spine=(-6, 0, 0), Arm=(-8, 0, -6)), "land"), (22, heap, "fall"), (26, heap, "line")]


CLIPS = dict(Idle=idle, Run=run, Attack_1=slash, Hit=hit, Stagger=stagger, Die=die)

if __name__ == "__main__":
    beast = Beast("Shade", BONES, shade(), solve, CLIPS, {"Idle", "Run"}, rolls=("Die",), flies=("Idle", "Run", "Attack_1", "Hit", "Stagger"))
    beast.build(128, 4200, (-0.6, -0.6, -0.05), (0.6, 0.5, 1.7))
    far = beast.reach("Attack_1", SLASH[0])
    print(f"   is {beast.wide(['Spine']):.2f} m wide, slashes {far:.2f} m ahead")
    assert DRAFT or abs(far - 1.5) < 0.4
    beast.finish("shade", [("Idle", 0, "f"), ("Idle", 12, "b"), ("Run", 3, "l"), ("Run", 8, "q"), ("Attack_1", 10, "q"), ("Attack_1", 12, "l"), ("Stagger", 17, "q"), ("Die", 26, "q")], (0, 0, 0.78), 1.35, 52)
