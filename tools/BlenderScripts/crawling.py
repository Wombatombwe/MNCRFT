"""Those who run low on four short legs: the lizard of the desert and the salamander of the ash. One skeleton and one way to move, two looks."""
from many_legs import SIDES, going, legs, mix, moving, pair, plus, poses, ready, solver, speed, struck, wave  # noqa: F401
from voxel_beast import blend, trunk  # noqa: F401

THIGH, SHIN, WAIST = 5, 6, 5
ROWS = ((3, 5, 8, 7), (3, -5, 8, -6))
BONES = [("Root", (0, 0, 0), None), ("Body", (0, 5, 0), "Root"), ("Head", (0, 6, 8), "Body"), ("Jaw", (0, 4, 9), "Head"),
         ("Tail1", (0, 5, -8), "Body"), ("Tail2", (0, 4, -15), "Tail1"), ("Tail3", (0, 3, -21), "Tail2")]
BONES += pair("Lid", (3, 10, 12), "Head") + legs(ROWS, WAIST, THIGH, SHIN) + [("Head_Socket", (0, 11, 11), "Head"), ("Mouth_Socket", (0, 5, 17), "Head")]
READY = ready(BONES, body=(0, 0, 0), Tail1=(4, 8, 0), Tail2=(-2, 12, 0), Tail3=(-4, 14, 0))
WALK, RUN = (14, 0.58, 8.0), (8, 0.48, 11.0)


def toes(m, skin, pale):
    """Four legs that stand out to the sides, each with three toes."""
    for name, s in SIDES:
        for i, (x, z, _, _) in enumerate(ROWS, 1):
            def part(bone, x0, y0, z0, x1, y1, z1, paint):
                m.box(f"{bone}_{name}{i}", *((x0, y0, z0, x1, y1, z1) if s > 0 else (-x1, y0, z0, -x0, y1, z1)), paint)
            part("Leg", x - 1, 0, z - 2, x + 2, 6, z + 2, skin)
            part("Shin", x - 1, -4, z - 1, x + 1, 1, z + 1, blend(skin, pale, 0.4))
            part("Shin", x - 2, -6, z - 2, x + 2, -4, z + 2, pale)


def clips():
    def idle(f):
        t = f / 72
        blink = 50 if f in (30, 31, 32, 50, 51) else 0
        # Two quick nods now and then, as lizards do.
        nod = 9 * max(0, wave(f / 6)) if 52 <= f < 64 else 0
        return plus(READY, body=(0, 0.2 * wave(2 * t), 0), Head=(-4 - nod, 14 * wave(t), 3 * wave(t)), Lid=(blink, 0, 0), Tail1=(0, 6 * wave(t, late=0.1), 0), Tail2=(0, 10 * wave(t, late=0.25), 0), Tail3=(0, 16 * wave(t, late=0.4), 0))

    def swing(much):
        return dict(Head=(1, 0.0, (0, -0.9 * much, 0)), Tail1=(1, 0.1, (0, -1.5 * much, 0)), Tail2=(1, 0.25, (0, -2 * much, 0)), Tail3=(1, 0.4, (0, -2.5 * much, 0)))
    straight = plus(READY, Tail1=(0, -8, 0), Tail2=(0, -12, 0), Tail3=(0, -14, 0))

    def die():
        jump = plus(READY, body=(0, 4, 0), Body=(-12, 0, -16), Head=(-16, 0, 0), Jaw=(24, 0, 0), l1=(1, 7, 0), r1=(1, 6, 0), l2=(1, 4, 0), r2=(1, 4, 0))
        curled = dict(l1=(-4, -4, 1), r1=(-4, -3, -1), l2=(-4, -3, -1), r2=(-4, -4, 1))
        back = plus(READY, Head=(-10, 12, 0), Jaw=(16, 0, 0), Lid=(50, 0, 0), Tail1=(-4, 10, 0), Tail2=(2, 14, 0), Tail3=(4, 16, 0), **curled)
        back["fall"] = (0, 0, 180)
        half = {**mix(jump, back, 0.6), "fall": (0, 0, 100)}
        return 26, [(0, READY, "soft"), (4, jump, "land"), (9, half, "line"), (13, back, "fall"), (16, {**back, "fall": (0, 0, 170)}, "land"), (19, back, "fall"), (26, back, "line")]
    return dict(Idle=lambda: (72, idle), Walk=lambda: going(straight, WALK, 2, 0, 7, **swing(7)), Run=lambda: going(straight, RUN, 3.5, 0.6, 12, **swing(11)),
                Hit=lambda: struck(READY, Jaw=(20, 0, 0), Tail1=(0, 20, 0), Tail2=(0, 20, 0)), Die=die)
