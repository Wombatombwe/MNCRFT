"""The snail that lights the way: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/snail.py [-- --draft --show=Idle:0:q,Walk:20:l]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from many_legs import mix, pair, plus, ready, solver, wave  # noqa: E402
from voxel_beast import DRAFT, Beast, Coat, blend, mirrored, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

DIM, SKIN, PALE = (0.33, 0.27, 0.40), (0.52, 0.46, 0.60), (0.74, 0.69, 0.78)
DEEP, SHELL, LIGHT = (0.055, 0.16, 0.34), (0.11, 0.33, 0.55), (0.30, 0.60, 0.75)
PAINTS = Coat({
    "dark": ((0.05, 0.04, 0.07), 0.08, 1),
    "moss": ((0.27, 0.45, 0.17), 0.18, 1),
    "moss_light": ((0.46, 0.62, 0.24), 0.14, 1),
    "blush": ((0.78, 0.45, 0.56), 0.06, 1),
    "glow": ((0.22, 0.82, 0.95), 0.0, 0),
    "spark": ((0.80, 1.0, 1.0), 0.0, 0),
}, 239)
BONES = [("Root", (0, 0, 0), None), ("Body", (0, 2, 0), "Root"), ("Neck", (0, 3, 8), "Body"), ("Head", (0, 9, 12), "Neck"), ("Tail", (0, 1, -9), "Body"), ("Shell", (0, 6, -2), "Body")]
BONES += pair("Stalk", (3, 15, 13), "Head") + [("Head_Socket", (0, 15, 12), "Head"), ("Mouth_Socket", (0, 9, 18), "Head")]


def skin(c, up=0.5, t=0.5, luck=0.5):
    return blend(blend(SKIN, PALE, PAINTS.rough(c, 2.5) - 0.2), DIM, 0.6 * (PAINTS.rough((c[2], c[0], c[1]), 2) > 0.62))


def shell(m):
    """A round house with a spiral of light on each side."""
    for x in range(-8, 8):
        side = abs(x + 0.5)
        big = 10.5 * (1 - (side / 11.5) ** 2.6) ** 0.5
        for y in range(5, 28):
            for z in range(-14, 11):
                dy, dz = y + 0.5 - 15.5, z + 0.5 + 2
                far = (dy * dy + dz * dz) ** 0.5
                if far > big:
                    continue
                ridge = int(far * 1.1 + x % 2) % 4 == 0
                m.put("Shell", (x, y, z), blend(DEEP, SHELL, 0.35) if ridge else blend(SHELL, LIGHT, 0.25 + 0.05 * dy))
    rows = ("..ooooo..", ".o.....o.", "o..ooo..o", "o.o...o.o", "o.o.ww..o", "o.o.w..o.", "o..oooo..", ".o.......", "..oooooo.")
    for j, row in enumerate(rows):
        for i, letter in enumerate(row):
            if letter != ".":
                for s in (1, -1):
                    x = 7 if s > 0 else -8
                    for k in range(2):
                        m.put("Shell", (x + s * k, 19 - j, i - 6), "glow" if letter == "o" else "spark")
    for x0, y0, z0, x1, y1, z1, paint in ((-4, 25, -6, 3, 27, 2, "moss"), (-2, 26, -8, 4, 27, -3, "moss_light"), (1, 24, -1, 6, 26, 4, "moss"), (-6, 23, -9, -2, 25, -5, "moss_light")):
        m.box("Shell", x0, y0, z0, x1, y1, z1, paint)
    # Two small mushrooms that shine.
    for x, z, high in ((-2, -3, 31), (3, 1, 29)):
        m.box("Shell", x, 26, z, x + 1, high, z + 1, PALE)
        m.box("Shell", x - 1, high - 1, z - 1, x + 2, high + 1, z + 2, "glow")
    # The rim at the door.
    for x in range(-6, 6):
        for y in range(5, 15):
            if max(abs(x + 0.5) / 6, abs(y + 0.5 - 9) / 6) > 0.72:
                m.box("Shell", x, y, 6, x + 1, y + 1, 9, blend(SHELL, LIGHT, 1))


def snail():
    m = Model("Snail", PAINTS, 128)
    trunk(m, "Body", [(-10, 2, 4, 2), (-6, 2.5, 5.4, 2.5), (8, 2.5, 5.4, 2.5), (11, 2, 4, 2)], skin, None, power=6)
    for z in range(-9, 10, 4):
        mirrored(m, "Body", 5, 0, z, 7, 1, z + 3, PALE)
    m.box("Body", -4, 4, -5, 4, 8, 5, SKIN)
    trunk(m, "Tail", [(-19, 0.9, 1, 1), (-14, 1.2, 2.4, 1.2), (-9, 1.6, 3.8, 1.6)], skin, None, power=6)
    trunk(m, "Neck", [(2, 8, 4.4, 3.6), (6, 10, 4, 3.4), (11, 12, 3.4, 3)], skin, None, axis=1, power=4)
    # A mild face with a small smile.
    trunk(m, "Head", [(8, 11.5, 4.4, 3.6), (11, 11.5, 5.4, 4.2), (16, 11, 5.4, 4), (18, 10.5, 4.2, 3.2)], skin, None, power=4)
    m.box("Head", -2, 9, 17, 2, 10, 19, "dark")
    mirrored(m, "Head", 2, 10, 17, 3, 11, 19, "dark")
    mirrored(m, "Head", 4, 10, 16, 6, 12, 18, "blush")
    mirrored(m, "Head", 2, 7, 16, 4, 8, 19, PALE)
    for name, s in (("L", 1), ("R", -1)):
        def part(x0, y0, z0, x1, y1, z1, paint):
            m.box(f"Stalk_{name}", *((x0, y0, z0, x1, y1, z1) if s > 0 else (-x1, y0, z0, -x0, y1, z1)), paint)
        part(2, 14, 12, 4, 21, 14, blend(SKIN, PALE, 0.4))
        part(1, 20, 11, 5, 24, 15, PALE)
        part(2, 20, 14, 5, 23, 16, "dark")
        part(2, 22, 15, 3, 23, 17, "spark")
    shell(m)
    return m


P, solve = ready(BONES), solver(BONES, (), 1, 1)


def idle(f):
    t = f / 96
    return plus(P, Shell=(0.6 * wave(t), 0, 1.5 * wave(t)), Neck=(2 * wave(t), 10 * wave(t, late=0.1), 0), Head=(3 * wave(2 * t), 8 * wave(t, late=0.2), 3 * wave(t)), Stalk=(8 * wave(2 * t), 0, -8 + 6 * wave(t)), Stalk_R=(10 * wave(t, late=0.3), 6 * wave(t), 0))


def feed(f):
    t = f / 72
    return plus(P, Neck=(28, 8 * wave(t), 0), Head=(4 + 3 * wave(4 * t), 5 * wave(t), 0), Stalk=(-26 + 4 * wave(2 * t), 0, -14), Shell=(1 * wave(2 * t), 0, 0))


def glides(much):
    """A wave goes through the foot; the shell is dragged along."""
    def at(f):
        t = f / 48
        return plus(P, Neck=(6 + 4 * much * wave(t), 0, 0), Head=(-4 - 3 * much * wave(t, late=0.1), 0, 0), Stalk=(6 * wave(t, late=0.2), 0, -8), Stalk_R=(0, 8 * wave(t), 0), Shell=(-2.5 * much * wave(t, late=0.25), 0, 2 * much * wave(t, late=0.1)), Tail=(0, 5 * wave(t), 0),
                    **{"Body@": (0, 0, 0.9 * much * wave(t)), "Head@": (0, 0, 0.7 * much * wave(t, late=0.1)), "Tail@": (0, 0, 1.0 + 1.0 * much * wave(t, late=0.5))})
    return 48, at


P.update({bone + "@": (0, 0, 0) for bone in ("Body", "Neck", "Head", "Shell", "Tail")})
# Head and eyes slip in under the shell.
HIDDEN = plus(P, Neck=(-6, 0, 0), Head=(8, 0, 0), Stalk=(-60, 0, 0), Shell=(6, 0, 0), **{"Neck@": (0, -1, -6), "Head@": (0, -4, -5), "Shell@": (0, -2, 2), "Tail@": (0, 0, 5)})


def hit():
    return 20, [(0, P, "soft"), (3, mix(P, HIDDEN, 0.9), "land"), (10, HIDDEN, "soft"), (20, P, "soft")]


def die():
    tipped = {**plus(HIDDEN, Shell=(0, 10, 0)), "fall": (0, 0, 78)}
    return 26, [(0, P, "soft"), (5, HIDDEN, "land"), (10, {**HIDDEN, "fall": (0, 0, -6)}, "soft"), (17, tipped, "fall"), (20, {**tipped, "fall": (0, 0, 71)}, "land"), (23, tipped, "fall"), (26, tipped, "line")]


CLIPS = dict(Idle=lambda: (96, idle), Feed=lambda: (72, feed), Walk=lambda: glides(1.0), Hit=hit, Die=die)

if __name__ == "__main__":
    beast = Beast("Snail", BONES, snail(), solve, CLIPS, {"Idle", "Feed", "Walk"}, rolls=("Die",))
    beast.build(128, 3500, (-0.45, -0.7, -0.05), (0.45, 0.7, 1.1))
    print(f"   is {beast.wide(['Shell']):.2f} m wide")
    beast.finish("snail", [("Idle", 0, "f"), ("Idle", 30, "b"), ("Feed", 12, "l"), ("Walk", 12, "l"), ("Walk", 36, "l"), ("Hit", 3, "q"), ("Hit", 10, "q"), ("Die", 26, "q")], (0, 0, 0.42), 1.0, 54)
