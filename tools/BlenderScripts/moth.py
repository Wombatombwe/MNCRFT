"""The great moth of the caverns: model, picture, movements, previews and the file for Unity.

blender -b -P tools/BlenderScripts/moth.py [-- --draft --show=Idle:0:q,Run:3:u]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from two_legs import plus  # noqa: E402
from voxel_beast import DRAFT, SIDES, Beast, Coat, blend, mirrored, mix, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402
from winged import pair, ready, solver, wave  # noqa: E402

FUR, CREAM, TAN = (0.72, 0.62, 0.44), (0.93, 0.87, 0.72), (0.43, 0.32, 0.22)
WING_DARK, WING, WING_LIGHT = (0.10, 0.27, 0.23), (0.25, 0.52, 0.40), (0.52, 0.75, 0.55)
PAINTS = Coat({
    "dark": ((0.05, 0.045, 0.05), 0.08, 1),
    "white": ((0.98, 0.97, 0.92), 0.0, 1),
    "glow": ((0.66, 0.95, 0.30), 0.0, 0),
    "spark": ((0.94, 1.0, 0.70), 0.0, 0),
}, 241)
BONES = [("Root", (0, 0, 0), None), ("Body", (0, 7, 0), "Root"), ("Head", (0, 8, 3), "Body"), ("Tail", (0, 7, -3), "Body")]
BONES += pair("Wing", (2, 9, 2), "Body") + pair("Tip", (9, 9, 2), "Wing_") + pair("Rear", (2, 8, -1), "Body") + pair("Feeler", (1, 11, 5), "Head") + pair("Leg", (1, 5, 1), "Body") + [("Head_Socket", (0, 12, 5), "Head"), ("Mouth_Socket", (0, 7, 7), "Head")]

# Seen from above, from the body outwards; the first row is the front edge.
FORE = ("..ddddddddddd...", ".dggggggggggddd.", "dggllggggllggggd", "ggllgggglddlgggd", "ggglggglddYdlggd", "gggggggldYWdlgd.", ".ggggggglddlggd.", "..gggggggllggd..", "...dggggggggd...", ".....ddddddd....")
HIND = ("ggggggg.....", "gggllggggd..", ".ggglYYlggd.", ".gggglYlggd.", "..ggggggggd.", "...ggggggd..", "....dgggd...", ".....dgd....", ".....dgd....", "......d.....")


def moth():
    m = Model("Moth", PAINTS, 128)
    letters = {"d": WING_DARK, "g": WING, "l": WING_LIGHT, "Y": "glow", "W": "spark"}
    for name, s in SIDES:
        for bone, rows, front, y in (("Wing", FORE, 6, 9), ("Rear", HIND, 0, 8)):
            for j, row in enumerate(rows):
                for i, letter in enumerate(row):
                    if letter != ".":
                        x = 2 + i
                        m.put(f"{'Tip' if bone == 'Wing' and x >= 9 else bone}_{name}", (x if s > 0 else -x - 1, y, front - j), letters[letter])
    trunk(m, "Body", [(-4, 7.5, 2.4, 2.4), (-1, 7.5, 3.2, 3), (4, 8, 3.2, 3.2)], lambda c, up, t, luck: blend(FUR, CREAM, 1.4 * PAINTS.rough(c, 2) - 0.2), None, power=3)
    # A collar like a muff.
    trunk(m, "Body", [(2, 8.5, 4, 3.6), (4, 8.5, 4.2, 3.8)], lambda c, up, t, luck: blend(CREAM, FUR, 0.5 * ((c[0] + c[1]) % 3 == 0)), None, power=3)
    trunk(m, "Tail", [(-10, 6.5, 1.4, 1.4), (-7, 7, 2.5, 2.4), (-3, 7, 2.6, 2.6)], lambda c, up, t, luck: "glow" if c[2] < -8 or c[2] % 3 == 1 and up < 0.7 else blend(FUR, TAN, 0.3), None, power=3)
    trunk(m, "Head", [(3, 9, 3, 2.8), (5, 9, 3.6, 3.2), (7, 9, 3, 2.6)], lambda c, up, t, luck: blend(FUR, CREAM, 0.5), None, power=3.4)
    mirrored(m, "Head", 2, 8, 5, 5, 12, 8, "dark")
    mirrored(m, "Head", 3, 10, 7, 4, 11, 9, "white")
    m.box("Head", -1, 6, 7, 1, 7, 9, TAN)
    for name, s in SIDES:
        def part(bone, x0, y0, z0, x1, y1, z1, paint):
            m.box(f"{bone}_{name}", *((x0, y0, z0, x1, y1, z1) if s > 0 else (-x1, y0, z0, -x0, y1, z1)), paint)
        # Feelers like combs.
        part("Feeler", 1, 11, 5, 2, 14, 6, TAN)
        part("Feeler", 2, 13, 5, 3, 16, 7, CREAM)
        part("Feeler", 3, 14, 5, 5, 18, 7, CREAM)
        part("Feeler", 5, 16, 5, 6, 19, 7, CREAM)
        for z in (-1, 1, 3):
            part("Leg", 1, 2, z, 2, 6, z + 1, TAN)
    return m


P, solve = ready(BONES, Body=(-14, 0, 0), Head=(10, 0, 0), Tail=(10, 0, 0), Leg=(24, 0, 0)), solver(BONES)


def flaps(frames, beats, far, lean):
    def at(f):
        t = f / frames
        up = wave(beats * t)
        return plus(P, body=(0.6 * wave(t), -1.2 * wave(beats * t, late=0.2) + 0.8 * wave(t), 0), Body=(lean + 3 * wave(beats * t, late=0.15), 0, 3 * wave(t)), Head=(-0.6 * lean, 6 * wave(t), 0), Tail=(6 * wave(beats * t, late=0.3), 0, 0),
                    Wing=(0, 0, 14 + far * up), Tip=(0, 0, 0.5 * far * wave(beats * t, late=0.13)), Rear=(0, -4, 10 + 0.8 * far * wave(beats * t, late=0.08)), Feeler=(6 * wave(t), 0, -4 + 3 * wave(beats * t)), Leg=(8 * wave(beats * t, late=0.2), 0, 0))
    return frames, at


def hit():
    away = plus(P, body=(0, -1, -3), Body=(-26, 10, 14), Head=(-14, 0, 0), Wing=(0, -24, 52), Tip=(0, 0, 24), Rear=(0, -20, 44), Feeler=(-40, 0, 0))
    return 12, [(0, P, "soft"), (3, away, "land"), (12, P, "soft")]


def die():
    """Flutters down in a spiral and folds its wings."""
    lost = plus(P, body=(0, 2, 0), Body=(-20, 20, 20), Wing=(0, 0, 50), Tip=(0, 0, 20), Rear=(0, 0, 40))
    drop = plus(P, body=(0, 0, 0), Body=(10, 60, -14), Wing=(0, 0, -20), Tip=(0, 0, -10), Rear=(0, 0, -14))
    down = plus(P, Body=(14, 90, 0), Head=(6, 0, 10), Tail=(-8, 0, 0), Wing=(0, 0, -6), Tip=(0, 0, -4), Rear=(0, -10, 0), Leg=(50, 0, 0), Feeler=(40, 0, 0))
    return 26, [(0, P, "soft"), (4, lost, "land"), (9, drop, "soft"), (13, mix(drop, lost, 0.5), "soft"), (18, down, "soft"), (26, down, "line")]


CLIPS = dict(Idle=lambda: flaps(48, 4, 42, 0), Run=lambda: flaps(24, 4, 56, 16), Hit=hit, Die=die)

if __name__ == "__main__":
    beast = Beast("Moth", BONES, moth(), solve, CLIPS, {"Idle", "Run"}, rolls=("Die",), flies=("Idle", "Run", "Hit"))
    beast.build(128, 2000, (-0.65, -0.35, -0.05), (0.65, 0.45, 0.7))
    beast.finish("moth", [("Idle", 0, "f"), ("Idle", 3, "q"), ("Idle", 9, "q"), ("Idle", 0, "u"), ("Run", 2, "l"), ("Run", 5, "b"), ("Hit", 3, "q"), ("Die", 26, "q")], (0, 0, 0.25), 0.9, 54)
