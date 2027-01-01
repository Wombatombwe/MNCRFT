"""Peaceful beasts on four legs: a deer, a goat and a hare stand, feed, walk, run away and fall alike, each by its own measures."""
from four_legs import leg_bones, poses, solver, speed, wave  # noqa: F401
from two_legs import plus  # noqa: F401
from voxel_beast import mix, steps


def skeleton(hips, chest, neck, head, jaw, ear, tail, more, spread, front, rear, z_front, z_rear):
    made = [("Root", (0, 0, 0), None), ("Pelvis", hips, "Root"), ("Spine", chest, "Pelvis"), ("Neck", neck, "Spine"), ("Head", head, "Neck"), ("Jaw", jaw, "Head")]
    made += [("Ear_L", ear, "Head"), ("Ear_R", (-ear[0], *ear[1:]), "Head"), ("Tail_1", tail, "Pelvis")]
    return made + more + leg_bones(spread, front, rear, z_front, z_rear)


def stands(spread, z_front, z_rear, **other):
    """Standing at ease, one foot a little before the other."""
    made = dict(body=(0, -0.6, 0), hips=(0, 0, 0), chest=(0, 0, 0), neck=(0, 0, 0), head=(0, 0, 0), jaw=(0,), mane=(0,), ears=(0, 0), tail=(0, 0), tip=(0, 0), fall=(0, 0, 0), drop=(0, 0, 0), air=(0,),
                fl=(spread, 0, z_front + 1), fr=(-spread, 0, z_front - 1), bl=(spread, 0, z_rear - 1), br=(-spread, 0, z_rear + 1), flt=(0,), frt=(0,), blt=(0,), brt=(0,))
    made.update(other)
    return made


def idle(P, much=1.0, frames=72):
    """Looks about; now one ear turns and now the other."""
    def at(f):
        t = f / frames
        return plus(P, body=(0.3 * wave(t), 0.25 * wave(2 * t), 0), chest=(0.5 * wave(2 * t), 0, 0), neck=(2 * much * wave(2 * t, late=0.1), 12 * much * wave(t), 0), head=(-1.5 * much * wave(2 * t, late=0.2), 12 * much * wave(t, late=0.06), 3 * much * wave(t)),
                    ears=(16 * max(0, wave(3 * t)), 16 * max(0, wave(2 * t, late=0.3))), tail=(4 * wave(2 * t), 14 * max(0, wave(3 * t, late=0.1)) * wave(9 * t)))
    return frames, at


def feed(P, down, frames=48):
    """The head stays down and the jaw works."""
    low = plus(P, **down)
    return frames, lambda f: plus(low, neck=(1.5 * wave(2 * f / frames), 5 * wave(f / frames), 0), head=(3 * wave(3 * f / frames), 4 * wave(f / frames, late=0.1), 0), jaw=(5 + 5 * wave(6 * f / frames),), ears=(10 * max(0, wave(2 * f / frames)), 6), tail=(0, 12 * wave(3 * f / frames)))


def walk(P, gait, spread, z_front, z_rear, high, nod=3.0):
    frames, stance, stroke = gait

    def at(f):
        t, p = f / frames, {}
        for foot, s, z, late in (("bl", 1, z_rear, 0.0), ("fl", 1, z_front, 0.25), ("br", -1, z_rear, 0.5), ("fr", -1, z_front, 0.75)):
            ahead, up, tip = steps(t - late, stance, stroke, high, (8, 18))
            p[foot], p[foot + "t"] = (s * spread * 0.85, up, z + ahead), (tip,)
        return {**plus(P, body=(0.5 * wave(t, late=0.05), -0.5 + 0.35 * wave(2 * t, late=0.1), 0), hips=(wave(2 * t), 2 * wave(t), 2.5 * wave(t, late=0.05)), chest=(wave(2 * t, late=0.15), -2 * wave(t), -2 * wave(t, late=0.05)),
                       neck=(nod * wave(2 * t, late=0.2), 0, 0), head=(-nod * wave(2 * t, late=0.25), 0, 0), ears=(5 + 4 * wave(2 * t), 5 - 4 * wave(2 * t)), tail=(2, 8 * wave(t))), **p}
    return frames, at


def run(P, gait, spread, z_front, z_rear, high, leap, arch=9.0, **looks):
    """It flees in bounds: the back bends and stretches, all four in the air for a moment."""
    frames, stance, stroke = gait
    P = plus(P, **looks)

    def at(f):
        t, p = f / frames, {}
        for foot, s, z, late in (("bl", 1, z_rear, 0.0), ("br", -1, z_rear, 0.08), ("fl", 1, z_front, 0.42), ("fr", -1, z_front, 0.5)):
            ahead, up, tip = steps(t - late, stance, stroke, high, (14, 26))
            p[foot], p[foot + "t"] = (s * spread * 0.9, up, z + ahead), (tip,)
        fold = wave(t, late=0.6)
        return {**plus(P, body=(0, -1 + leap * wave(t, late=0.05), 0.6 * wave(t)), hips=(arch * fold, 0, 0), chest=(-0.8 * arch * fold, 0, 0), neck=(-0.5 * arch * fold, 0, 0), head=(0.4 * arch * fold, 0, 0)), **p}
    return frames, at


def hit(P):
    away = plus(P, body=(0.8, -1.6, -2), hips=(-3, -4, -3), chest=(-3, 6, 3), neck=(-8, 14, 0), head=(-8, 14, -10), jaw=(14,), ears=(40, 40), tail=(30, 10))
    return 14, [(0, P, "soft"), (3, away, "land"), (7, mix(away, P, 0.15), "soft"), (14, P, "soft")]


def die(P, spread, z_front, z_rear):
    """Its knees give way and it lies down on its side."""
    reel = plus(P, body=(0, -2, -1), hips=(-3, 0, -5), chest=(-4, 5, -6), neck=(-10, 12, 0), head=(-12, 10, -8), jaw=(14,), ears=(30, 30), fl=(0, 1, 2))
    x = spread * 0.8
    down = {**plus(P, neck=(14, -4, 0), head=(6, -4, 0), jaw=(8,), ears=(24, 30)), "fl": (x, 3, z_front + 5), "flt": (20,), "fr": (-x, 1, z_front), "frt": (36,), "bl": (x, 2, z_rear + 3), "blt": (16,), "br": (-x, 0, z_rear - 3), "brt": (36,), "fall": (0, 0, -84)}
    half, spring = {**mix(reel, down, 0.45), "fall": (0, 0, -30)}, {**down, "fall": (0, 0, -78)}
    return 26, [(0, P, "soft"), (5, reel, "land"), (11, half, "fall"), (16, down, "line"), (19, spring, "land"), (22, down, "fall"), (26, down, "line")]
