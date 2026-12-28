"""The enemies. They look towards -Y; units are sixteenths of a metre.
Parts named Body, Head, Jaw, Sack, Tail, Leg, Shin, Arm, Fore and Tip are joints which the game moves (SiegeView.cs).
Legs and arms on opposite sides swing in turn: letters A and B."""
import math

import numpy as np

from sculpt import Shape, ball, block, both, cracks, limb, linear, noise, path, plate, sculpt

BONE, EMBER, CORE = "bdb29c", "ff8a2a", "ffd08a"


def mirror(p, side):
    return (p[0] * side, p[1], p[2])


def one(side, *shapes):
    """Shapes are given for the side of +X."""
    out = []
    for s in shapes:
        out += s if isinstance(s, list) else [s]
    return out if side > 0 else [s.mirrored() for s in out]


def eye(x, y, z, r, colour, pupil=True):
    """An eyeball that looks forward out of a dark rim."""
    eyes = [ball((x, y, z), r, colour)]
    if pupil:
        eyes.append(ball((x * 0.96, y - r * 0.72, z), (r * 0.36, r * 0.46, r * 0.74), "0c0808"))
    return eyes


def speckled(size, amount, belly=None, seed=0):
    """Uneven hide, lighter below."""
    def paint(p, n, colour):
        spots = np.clip(noise(p / size, seed) * 3 - 0.6, 0, 1) * amount
        colour = colour * (1 - spots)[:, None] * (1 + 0.16 * noise(p / 0.7, seed + 1))[:, None]
        if belly:
            under = np.clip(-n[:, 2] * 0.7 - n[:, 1] * 0.55 - 0.15, 0, 1) * 0.8
            colour = colour + (linear(belly) - colour) * under[:, None]
        return colour
    return paint


def stone(size, seed, glow=0.0):
    """Lumps of rock with gaps between them; in the deepest gaps the fire inside shows."""
    def rough(p):
        gap = cracks(p, size, seed)
        return 0.55 * np.exp(-(gap / 0.34) ** 2) + 0.16 * noise(p / 1.5, seed) - 0.1

    def paint(p, n, colour):
        gap = cracks(p, size, seed)
        colour = colour * (1 + 0.28 * noise(p / size, seed + 3))[:, None] * (0.45 + 0.55 * np.clip(gap / 0.55, 0, 1))[:, None]
        lit = np.clip((noise(p / (size * 1.6), seed + 9) + glow - 0.12) * 5, 0, 1) * np.clip(1.35 - gap / (0.035 * size + 0.05), 0, 1)
        return colour + (linear(EMBER) - colour) * lit[:, None]
    return dict(rough=rough, paint=paint)


def crawler():
    shell, hide, limbs, fire = "4a3560", "6a4a72", "2e2438", "ffb04a"
    hump = [ball((0, 4.2, 8.2), (4.6, 5.4, 4.0), shell), ball((0, -1.4, 7.8), (3.7, 3.8, 3.3), shell, 1.2), ball((0, 1.2, 6), (3.4, 6, 2.2), hide, 1.5)]
    spikes = [path([(0, y, z), (0, y + 1.2, z + h * 0.6), (0, y + 2.6, z + h)], [0.9, 0.6, 0.12], BONE, 0.2) for y, z, h in ((-2.4, 10.4, 2.0), (0.6, 11.2, 2.8), (4, 11.7, 3.0), (7, 10.8, 2.2))]

    def ridges(p):
        # Plates of the shell overlap like roof tiles.
        s = ((p[:, 1] + 0.16 * p[:, 0] ** 2 * 0.5 + 20) / 2.3) % 1
        return -0.3 * s * np.clip((p[:, 2] - 6.8) / 1.5, 0, 1)
    parts = [sculpt("Crawler_Body", hump, spikes, (0, 1, 7), 0.42, ridges, speckled(1.6, 0.45, hide, 1))]
    skull = [ball((0, -5.6, 7.4), (2.7, 2.9, 2.2), hide), ball((0, -7.6, 6.7), (1.8, 1.7, 1.3), hide, 1), both([limb((0.7, -6.8, 9), (2.6, -5.8, 9), 0.7, 0.5, shell, 0.5)])]
    looks = both([eye(1.35, -7.55, 8.1, 0.85, fire), limb((0.4, -8.2, 8.45), (2.1, -7.6, 9.1), 0.32, 0.28, shell), ball((2.35, -6.4, 7.7), 0.45, fire), ball((0.55, -7.9, 9), 0.32, fire)])
    parts.append(sculpt("Crawler_Head", skull, looks, (0, -4, 7.4), 0.36, None, speckled(1.2, 0.4, None, 2)))
    fangs = both([path([(1.2, -7, 5.6), (2.3, -8.8, 5.2), (1.5, -10.4, 4.7), (0.5, -10.9, 4.6)], [0.75, 0.62, 0.4, 0.08], BONE, 0.2)])
    parts.append(sculpt("Crawler_Jaw", [ball((0, -6.4, 5.6), (1.8, 2.2, 0.8), limbs)], fangs, (0, -4.6, 5.8), 0.33))
    for n, (y, out) in enumerate(((-3, -2.6), (1, 0.2), (5, 3))):
        for side in (-1, 1):
            letter = "AB"[(n + (side > 0)) % 2]
            hip, knee, foot = (2.8, y, 7.2), (6.4, y + out * 0.7, 9.4), (8, y + out * 1.4, 0.35)
            leg = one(side, path([hip, knee, (7.6, y + out * 1.1, 4.6), foot], [1.15, 0.9, 0.6, 0.22], limbs, 0.5), ball(knee, 1.05, shell, 0.6))
            parts.append(sculpt(f"Crawler_Leg{letter}{n * 2 + (side > 0)}", leg, (), mirror(hip, side), 0.36))
    return parts


def spitter():
    skin, dark, glow, fire = "61753f", "3a4a2c", "cfe84a", "ffc04a"
    paint = speckled(1.5, 0.55, "8a9a5a", 11)
    warts = [ball((x, y, z), r, dark, 0.4) for x, y, z, r in ((2.4, 2.6, 15.5, 0.7), (-2.0, 3.2, 14, 0.8), (1.2, 3.6, 12.6, 0.6), (-2.9, 1.8, 11.6, 0.6), (0.2, 3.4, 16.6, 0.7))]
    trunk = [ball((0, 0.8, 11), (3.4, 3.0, 3.6), skin), ball((0, 0.2, 15.2), (3.3, 2.6, 3), skin, 2), *warts]
    parts = [sculpt("Spitter_Body", trunk, (), (0, 0.6, 9.4), 0.42, None, paint)]
    head = [ball((0, -1.6, 20), (3.9, 3.4, 2.5), skin), ball((0, -4, 19.6), (3.2, 2.2, 1.5), skin, 1.2), both([ball((2.3, -2.4, 21.9), 1.45, skin, 0.7)]),
            both([path([(2.6, 0.4, 20.6), (4.6, 1.8, 21.2), (6, 3.4, 20.6)], [1, 0.7, 0.1], dark, 0.6)]), path([(0, 0, 22), (0, 1.8, 22.6), (0, 3.6, 21.8)], [0.5, 0.9, 0.1], dark, 0.6)]
    parts.append(sculpt("Spitter_Head", head, both([eye(2.4, -3.0, 22.1, 1.15, fire), limb((1.1, -4.05, 22.35), (3.5, -3.3, 23.3), 0.5, 0.42, dark), [limb((x, -5.2 + x * 0.35, 18.8), (x, -5.4 + x * 0.35, 17.9), 0.34, 0.08, BONE) for x in (0.7, 1.6, 2.4)]]), (0, 0, 18.4), 0.4, None, paint))
    parts.append(sculpt("Spitter_Jaw", [ball((0, -3.2, 17.7), (3.1, 2.7, 1), dark), ball((0, -3.4, 18.2), (2.3, 2, 0.5), "a83a4a", 0.3)], both([limb((1.2, -5.2, 18.1), (1.2, -5.3, 19), 0.34, 0.08, BONE)]), (0, -0.4, 17.8), 0.36))
    parts.append(sculpt("Spitter_Sack", [ball((0, -2.6, 15.2), (2.5, 2.2, 2.2), glow), ball((0, -2.2, 13.4), (1.7, 1.5, 1.4), "9ac832", 1)], (), (0, -1, 15.6), 0.36))
    parts.append(sculpt("Spitter_Tail0", path([(0, 2.6, 9.6), (0, 5.4, 7.6), (0, 8, 6.4), (0, 10.4, 7.2)], [1.9, 1.3, 0.8, 0.15], skin, 1), (), (0, 2.4, 9.8), 0.36, None, paint))
    for side in (-1, 1):
        leg, arm = "AB"[side > 0], "BA"[side > 0]
        hip, knee = (2.0, 0.6, 9), (2.5, -1.4, 5)
        parts.append(sculpt(f"Spitter_Leg{leg}", one(side, limb(hip, knee, 1.7, 1.05, skin)), (), mirror(hip, side), 0.36, None, paint))
        toes = [limb((2.6, -0.4, 0.8), (2.6 + a, -2.9, 0.4), 0.6, 0.35, dark, 0.4) for a in (-1.1, 0, 1.1)]
        parts.append(sculpt(f"Spitter_Shin{leg}", one(side, path([knee, (2.6, 0.8, 2.6), (2.6, -0.2, 0.8)], [1.05, 0.7, 0.75], skin), toes), (), mirror(knee, side), 0.33, None, paint))
        shoulder, elbow, hand = (3.1, 0, 15.6), (4.9, 0.6, 12.4), (4.6, -2.2, 10)
        parts.append(sculpt(f"Spitter_Arm{arm}", one(side, limb(shoulder, elbow, 1.05, 0.7, skin)), (), mirror(shoulder, side), 0.33, None, paint))
        claws = [limb((4.6 + a * 0.5, -2.4, 9.8), (4.6 + a, -4, 9), 0.36, 0.08, BONE) for a in (-0.9, 0, 0.9)]
        parts.append(sculpt(f"Spitter_Fore{arm}", one(side, limb(elbow, hand, 0.72, 0.62, skin), ball(hand, (0.95, 0.9, 0.8), dark, 0.5)), one(side, *claws), mirror(elbow, side), 0.33, None, paint))
    return parts


def brute():
    rock, light, moss = "5f5a55", "7a746c", "4a5a34"
    skin = stone(3.4, 4, 0.1)
    trunk = [block((0, 0, 14.5), (4.4, 3.4, 4), 2, rock), block((0, 0.4, 20.4), (6.8, 4.6, 4.2), 2.6, rock, 2), both([ball((6, 0.8, 23), (3.1, 3.4, 2.8), light, 1.2)]),
             ball((0, 3, 22.4), (5, 3, 3), light, 1.4), ball((3.4, 3, 25), (3, 2.2, 1.2), moss, 0.5), ball((-5.6, 2, 25.2), (2.2, 2, 1), moss, 0.5),
             ball((0, -4.6, 18), (1.9, 1.6, 2.2), rock, 0.6, cut=True)]
    parts = [sculpt("Brute_Body", trunk, [ball((0, -3.4, 18), (1.7, 1.2, 2), CORE)], (0, 0, 11.5), 0.5, **skin)]
    head = [block((0, -4.6, 25.4), (2.7, 2.6, 2.4), 1.3, rock), block((0, -6.9, 26.9), (2.9, 0.9, 0.8), 0.6, light, 0.5)]
    horns = both([path([(2.2, -4.4, 27), (3.8, -4.8, 28.4), (4, -6, 30.2)], [0.95, 0.7, 0.12], BONE, 0.4)])
    parts.append(sculpt("Brute_Head", head, both([ball((1.25, -7.1, 25.7), (0.75, 0.5, 0.5), EMBER)]) + horns, (0, -2.6, 24.6), 0.4, **stone(2.6, 6, -0.2)))
    parts.append(sculpt("Brute_Jaw", [block((0, -5.4, 22.9), (2.9, 2.5, 1.1), 0.8, light)], both([path([(1.9, -7.4, 23.4), (2.2, -8, 24.6), (2, -7.9, 25.6)], [0.6, 0.45, 0.08], BONE, 0.2)]), (0, -3, 23.4), 0.38, **stone(2.4, 7, -0.6)))
    for side in (-1, 1):
        leg, arm = "AB"[side > 0], "BA"[side > 0]
        hip, knee = (3.1, 0, 11.4), (3.5, -0.7, 5.8)
        parts.append(sculpt(f"Brute_Leg{leg}", one(side, limb(hip, knee, 2.5, 2, rock)), (), mirror(hip, side), 0.45, **stone(2.8, 12 + side, -0.3)))
        parts.append(sculpt(f"Brute_Shin{leg}", one(side, limb(knee, (3.6, 0, 2.2), 1.9, 2.2, rock), block((3.6, -0.7, 1.5), (2.5, 3, 1.5), 1.1, light, 0.8)), (), mirror(knee, side), 0.45, **stone(2.8, 15 + side, -0.4)))
        shoulder, elbow = (7.6, 0.4, 22), (9.6, 0.6, 14.6)
        parts.append(sculpt(f"Brute_Arm{arm}", one(side, limb(shoulder, elbow, 2.5, 1.8, rock)), (), mirror(shoulder, side), 0.45, **stone(2.8, 18 + side, -0.2)))
        fist = [block((9.4, -1.4, 6), (2.9, 2.8, 2.8), 1.5, light, 1), [ball((7.6 + n * 1.2, -4, 6.6), 0.95, light, 0.4) for n in range(4)]]
        parts.append(sculpt(f"Brute_Fore{arm}", one(side, limb(elbow, (9.5, -0.8, 8), 1.8, 2.5, rock), *fist[:1], *fist[1]), (), mirror(elbow, side), 0.45, **stone(3, 21 + side, 0.1)))
    return parts


def flyer():
    """Wings are arms with a joint in the middle."""
    fur, dark, skin, fire = "5a3a50", "2f2030", "a04a60", "ffd04a"

    def shaggy(p):
        return 0.07 * noise(p * np.array([1.6, 0.8, 1.6]), 3)
    paint = speckled(0.9, 0.3, "7a5464", 21)
    parts = [sculpt("Flyer_Body", [ball((0, 0.6, 5), (2.5, 3.6, 2.4), fur), ball((0, -1.8, 5.6), (2.3, 2, 2.1), "7a5464", 1), both([path([(1.1, 1.6, 3.2), (1.3, 1, 1.4), (1.3, -0.2, 0.8)], [0.6, 0.36, 0.2], dark, 0.3)])],
                    both([limb((1.3 + a, 0.2, 1), (1.3 + a * 2, -1.1, 0.3), 0.24, 0.06, BONE) for a in (-0.4, 0.4)]), (0, 0, 5), 0.32, shaggy, paint)]
    ears = both([ear()])
    head = [ball((0, -4.6, 6.6), (2.3, 2.1, 2), fur), ball((0, -6.3, 6), (1.2, 1.1, 0.9), skin, 0.7), both([ball((0.4, -7.2, 6.3), 0.42, dark, 0.2)]), *ears]
    parts.append(sculpt("Flyer_Head", head, both([eye(1.15, -6, 7.5, 0.82, fire), limb((0.3, -6.65, 7.75), (1.9, -6.1, 8.6), 0.36, 0.3, dark), limb((0.6, -6.7, 5.4), (0.65, -6.9, 4.1), 0.28, 0.05, BONE)]), (0, -3.2, 6.2), 0.3, shaggy, paint))
    parts.append(sculpt("Flyer_Jaw", [ball((0, -5.7, 4.9), (1.1, 1.4, 0.5), dark)], (), (0, -4.6, 5.1), 0.25))
    spade = plate([(0, 8.6), (1.3, 9.6), (0, 12), (-1.3, 9.6)], lambda x, y: 5.4 + 0 * x, 0.34, skin, 0.3)
    parts.append(sculpt("Flyer_Tail0", [*path([(0, 3.4, 5), (0, 6, 4.4), (0, 9, 5.4)], [0.8, 0.4, 0.25], dark, 0.5), spade], (), (0, 3.2, 5), 0.26))
    sag = lambda x, y: 6 - 0.03 * (np.abs(x) - 2) ** 2 * 0.4 + 0.12 * np.sin(np.abs(x) * 2.1)
    for side in (-1, 1):
        name = "AB"[side > 0]
        inner = plate([(1.6, -1.6), (7.4, -2.8), (7.8, 5.6), (6.3, 4.2), (4.6, 4.9), (3, 3.6), (1.6, 3.8)], sag, 0.34, skin)
        bones = path([(1.6, -1.4, 6), (4.4, -3, 6.4), (7.4, -2.8, 6)], [0.7, 0.5, 0.5], dark, 0.3)
        parts.append(sculpt(f"Flyer_Arm{name}", one(side, inner, bones, limb((7.4, -2.8, 6), (7.8, 5.6, 5.8), 0.4, 0.15, dark, 0.3)), one(side, limb((7.3, -3, 6.2), (7.7, -4.6, 6.7), 0.36, 0.06, BONE)), (side * 1.8, 0, 6), 0.26))
        outer = plate([(7.4, -2.8), (11, -2.4), (14.6, 1.2), (12.6, 1.6), (11.6, 4.4), (9.8, 3.6), (7.8, 5.6)], sag, 0.32, skin)
        fingers = [path([(7.4, -2.8, 6), (11, -2.4, 5.8), (14.6, 1.2, 5.2)], [0.5, 0.34, 0.1], dark, 0.3), limb((7.4, -2.8, 6), (11.6, 4.4, 5.6), 0.36, 0.1, dark, 0.3)]
        parts.append(sculpt(f"Flyer_Tip{name}", one(side, outer, *fingers), (), (side * 7.5, 0, 6), 0.26))
    return parts


def ear():
    """Tall and hollow, turned a little outward."""
    outside = ball((2.0, -3.9, 9.8), (1.15, 0.6, 2.7), "5a3a50", 0.6)
    inside = ball((2.05, -4.55, 9.9), (0.7, 0.45, 1.9), "a04a60", 0.25)
    return [outside, inside]


def blaster():
    skin, dark, fire = "9a6238", "4a2f1e", "ffb040"
    wood, hoop = "8a5a32", "5c6068"
    paint = speckled(1.3, 0.35, "b88454", 31)
    trunk = [ball((0, -0.2, 7.6), (3.1, 2.6, 3), skin), ball((0, -0.4, 10.4), (2.6, 2, 2), skin, 1.2), ball((0, -0.2, 5.6), (2.9, 2.4, 1.5), dark, 0.4), both([limb((2, -1.9, 11.6), (1.6, -2.5, 6.6), 0.42, 0.42, dark, 0.15)])]
    parts = [sculpt("Blaster_Body", trunk, (), (0, 0, 5.6), 0.36, None, paint)]
    head = [ball((0, -1.8, 14.2), (3.1, 2.7, 2.5), skin), ball((0, -4.7, 13.8), (0.95, 1.5, 0.9), "b8704a", 0.7), both([path([(2.4, -1.4, 14.6), (4.8, -0.9, 15.8), (7, -0.2, 16.2)], [1.05, 0.95, 0.1], skin, 0.8), limb((0.5, -4.2, 16), (2.2, -3.6, 16.5), 0.45, 0.35, dark, 0.3)]),
            path([(0, -1, 16.4), (0, 0.4, 17.9), (0, 2.2, 18.2)], [0.9, 0.7, 0.1], dark, 0.5)]
    parts.append(sculpt("Blaster_Head", head, both([eye(1.35, -3.7, 14.8, 0.95, fire)]), (0, -0.8, 12.2), 0.34, None, paint))
    parts.append(sculpt("Blaster_Jaw", [ball((0, -2.7, 12), (2.3, 1.9, 0.8), skin), ball((0, -3.1, 12.5), (1.8, 1.5, 0.35), "5a1f1a", 0.2)], [block((x, -4.3 + abs(x) * 0.3, 12.7), (0.32, 0.25, 0.4), 0.12, BONE) for x in (-1.3, -0.45, 0.45, 1.3)], (0, -1, 12.2), 0.32, None, paint))
    barrel = Shape(lambda p: np.maximum(np.hypot(p[:, 0], p[:, 1] - 5.8) - (3.7 - 0.028 * (p[:, 2] - 10.2) ** 2), np.abs(p[:, 2] - 10.2) - 5), (-3.8, 2, 5), (3.8, 9.6, 15.4), wood)
    ring = lambda z: Shape(lambda p: np.linalg.norm(np.stack([np.hypot(p[:, 0], p[:, 1] - 5.8) - (3.62 - 0.028 * (z - 10.2) ** 2), (p[:, 2] - z) * 0.7]), axis=0) - 0.36, (-4.2, 1.6, z - 0.7), (4.2, 10, z + 0.7), hoop, shine=0.7)

    def staves(p):
        turn = np.arctan2(p[:, 1] - 5.8, p[:, 0]) * 14 / (2 * math.pi)
        return 0.22 * np.exp(-((turn % 1 - 0.5) / 0.07) ** 2)

    def grain(p, n, colour):
        turn = np.floor(np.arctan2(p[:, 1] - 5.8, p[:, 0]) * 14 / (2 * math.pi) + 0.5)
        return colour * (1 + 0.16 * np.sin(turn * 12.9) + 0.2 * noise(p * np.array([2, 2, 0.35]), 8))[:, None] * (1 - staves(p) * 2)[:, None]
    warn = [ball((0, 9.3, 10.2), (1.7, 0.45, 1.7), "d8402a"), both([ball((0.6, 9.75, 10.5), (0.36, 0.2, 0.42), "1a0c08")]), limb((-0.6, 9.75, 9.5), (0.6, 9.75, 9.5), 0.16, 0.16, "1a0c08")]
    parts.append(sculpt("Blaster_Tail0", [barrel], [*[ring(z) for z in (6.4, 8.4, 12, 14)], *warn[:1], *warn[1], warn[2], path([(0, 5.8, 15), (0.3, 5.8, 16.6), (0, 6.4, 17.8)], [0.4, 0.3, 0.3], "c9b48a")], (0, 2, 9), 0.36, staves, grain))
    parts.append(sculpt("Blaster_Fuse", [ball((0, 6.5, 18.6), 1.0, "ffb040"), limb((0, 6.5, 18.6), (0.2, 6.6, 21), 0.8, 0.05, "fff0a8", 0.4)], (), (0, 6.4, 18), 0.25))
    for side in (-1, 1):
        leg, arm = "AB"[side > 0], "BA"[side > 0]
        hip, knee = (1.7, 0, 5.6), (2.1, -0.7, 3)
        parts.append(sculpt(f"Blaster_Leg{leg}", one(side, limb(hip, knee, 1.45, 1, dark)), (), mirror(hip, side), 0.32))
        parts.append(sculpt(f"Blaster_Shin{leg}", one(side, limb(knee, (2.1, 0, 1), 0.95, 0.8, skin), ball((2.1, -1.1, 0.7), (1.2, 2.1, 0.75), skin, 0.6)), (), mirror(knee, side), 0.32, None, paint))
        shoulder, elbow, hand = (2.6, -0.4, 11), (4.3, 0, 8.8), (4.2, -1.8, 7)
        parts.append(sculpt(f"Blaster_Arm{arm}", one(side, limb(shoulder, elbow, 0.95, 0.7, skin)), (), mirror(shoulder, side), 0.32, None, paint))
        parts.append(sculpt(f"Blaster_Fore{arm}", one(side, limb(elbow, hand, 0.7, 0.75, skin), ball(hand, 1, skin, 0.4), [limb(hand, (4.2 + a, -3.1, 6.4), 0.42, 0.32, skin, 0.3) for a in (-0.7, 0, 0.7)]), (), mirror(elbow, side), 0.3, None, paint))
    return parts


def shade():
    """Night itself: an empty hood, long claws, a torn robe for legs."""
    cloth, deep, fire = "2c2440", "08060c", "f2c4ff"

    def folds(p):
        turn = np.arctan2(p[:, 1], p[:, 0])
        return 0.32 * np.sin(turn * 9 + p[:, 2] * 0.25) * np.clip((18 - p[:, 2]) / 9, 0, 1)

    def dusk(p, n, colour):
        # Paler to the hem, as if it dissolved into mist.
        fade = np.clip((9 - p[:, 2]) / 9, 0, 1)
        return colour * (1 + 0.25 * noise(p / 1.4, 41))[:, None] + (linear("5a4a86") - colour) * fade[:, None] * 0.6
    robe = [limb((0, 0, 17), (0, 0.6, 8), 2.3, 3.3, cloth), both([ball((2.6, 0, 17), (1.8, 1.7, 1.4), cloth, 1.2)]), ball((0, 1, 4), (4.4, 4.4, 2.6), cloth, 0.8, cut=True)]
    parts = [sculpt("Shade_Body", robe, (), (0, 0, 10), 0.4, folds, dusk)]
    for n in range(7):
        a = n * 2 * math.pi / 7 + 0.3
        x, y = math.sin(a) * 2.5, 0.6 - math.cos(a) * 2.5
        long = 3.2 + (n * 5 % 7) * 0.45
        parts.append(sculpt(f"Shade_Tail{n}", path([(x, y, 8.6), (x * 1.25, y * 1.2 + 0.3, 8.4 - long * 0.6), (x * 1.3, y * 1.2 + 1.2, 8 - long * 1.3)], [1.35, 1.0, 0.1], cloth, 0.5), (), (x, y, 8.6), 0.34, None, dusk))
    hood = [ball((0, 0.2, 20.8), (3, 3.2, 3.3), cloth), path([(0, 1.4, 22.6), (0, 3.6, 23.6), (0, 5.6, 22.4)], [1.9, 1.1, 0.1], cloth, 1), ball((0, -2.9, 20.4), (2.1, 2.4, 2.4), deep, 0.4, cut=True)]
    parts.append(sculpt("Shade_Head", hood, [ball((0, -0.5, 20.4), (2.1, 1.4, 2.3), deep), *both([limb((0.55, -1.95, 20.4), (1.45, -1.75, 21), 0.42, 0.24, fire)])], (0, 0.4, 18), 0.36, None, dusk))
    for side in (-1, 1):
        arm = "BA"[side > 0]
        shoulder, elbow, hand = (3.4, 0, 17), (5, 0.8, 12.4), (4.8, -1.8, 8.6)
        parts.append(sculpt(f"Shade_Arm{arm}", one(side, limb(shoulder, elbow, 1.2, 1.1, cloth)), (), mirror(shoulder, side), 0.36, None, dusk))
        claws = [path([(4.8 + a * 0.5, -2, 8.4), (4.8 + a, -3, 6.8), (4.8 + a * 0.9, -4.2, 5.4)], [0.36, 0.28, 0.05], "8a78a8", 0.2) for a in (-0.9, 0, 0.9)]
        parts.append(sculpt(f"Shade_Fore{arm}", one(side, limb(elbow, (4.9, -0.8, 10), 1.0, 1.5, cloth), limb((4.9, -0.8, 10), hand, 0.7, 0.6, deep, 0.3)), one(side, *[c for claw in claws for c in claw]), mirror(elbow, side), 0.34, None, dusk))
    return parts


def keeper():
    rock, dark, light = "6b6478", "4a4458", "8d8598"
    skin = stone(6.4, 51, 0.15)
    trunk = [block((0, 0, 25), (7.4, 5.4, 6), 3, dark), block((0, 0, 35), (12, 7.4, 7.4), 4, rock, 4), both([ball((11, 1, 40), (5.4, 5.6, 5), light, 2)]), ball((0, 5, 40), (9, 5, 5), light, 2),
             ball((0, -8.6, 32), (3.9, 3.4, 4.4), rock, 1, cut=True)]
    spires = both([path([(9.5, 3, 43), (11.5, 5.5, 48), (11, 8.5, 53)], [2.4, 1.5, 0.15], light, 0.8), path([(4.6, 6, 43), (5.4, 9, 47), (5, 12, 50)], [2, 1.2, 0.15], light, 0.8)])
    parts = [sculpt("Keeper_Body", trunk, [ball((0, -5.6, 32), (3.4, 2.4, 3.9), CORE), *spires], (0, 0, 20), 0.85, **skin)]
    head = [block((0, -6.5, 45.5), (4.9, 4.6, 4.2), 2.2, rock), block((0, -10.6, 47.8), (5.3, 1.6, 1.3), 1, light, 0.8), limb((0, -10.8, 47), (0, -11.6, 43.6), 0.9, 1.2, rock, 0.8)]
    horns = both([path([(4, -6, 48), (8.4, -5.6, 49.6), (10.4, -7, 53.6), (9.4, -9, 57)], [2.1, 1.7, 1.1, 0.15], BONE, 0.6), path([(1.6, -6, 49), (2, -5.6, 52), (1.8, -6.4, 54)], [1.2, 0.8, 0.1], light, 0.5)])
    parts.append(sculpt("Keeper_Head", head, both([ball((2.5, -10.8, 45.7), (1.5, 0.9, 0.9), EMBER)]) + horns, (0, -3, 42), 0.62, **stone(4.6, 53, -0.2)))
    teeth = both([path([(3.4, -10.4, 41), (4, -11.4, 43.4), (3.6, -11.2, 45)], [1, 0.75, 0.1], BONE, 0.3), limb((1.3, -11, 41.4), (1.3, -11.4, 43.2), 0.6, 0.15, BONE)])
    parts.append(sculpt("Keeper_Jaw", [block((0, -7.4, 40.2), (4.7, 4.2, 1.9), 1.4, light), []], teeth + [limb((x, -10, 39.4), (x * 0.8, -11, 35.5 - (x == 0) * 1.6), 1.2, 0.2, dark) for x in (-2.4, 0, 2.4)], (0, -4, 41), 0.6, **stone(4.2, 54, -0.5)))
    for side in (-1, 1):
        leg, arm = "AB"[side > 0], "BA"[side > 0]
        hip, knee = (5.6, 0, 20), (6.4, -1.4, 10.4)
        parts.append(sculpt(f"Keeper_Leg{leg}", one(side, limb(hip, knee, 4.6, 3.6, dark)), (), mirror(hip, side), 0.75, **stone(5, 61 + side, -0.3)))
        parts.append(sculpt(f"Keeper_Shin{leg}", one(side, limb(knee, (6.5, 0, 4), 3.5, 4.2, rock), block((6.5, -1.4, 2.6), (4.8, 5.8, 2.6), 1.8, light, 1.2)), (), mirror(knee, side), 0.75, **stone(5, 64 + side, -0.1)))
        shoulder, elbow = (13.6, 0, 39), (16.6, 1, 26.4)
        parts.append(sculpt(f"Keeper_Arm{arm}", one(side, limb(shoulder, elbow, 4.6, 3.3, rock)), (), mirror(shoulder, side), 0.75, **stone(5, 67 + side, 0)))
        fist = [limb(elbow, (16.6, -1, 16), 3.4, 4.9, rock), block((16.4, -2, 11.6), (5, 5, 4.6), 2.4, light, 1.5), *[ball((13.2 + n * 2.1, -6.6, 12.4), 1.7, light, 0.6) for n in range(4)]]
        parts.append(sculpt(f"Keeper_Fore{arm}", one(side, *fist), (), mirror(elbow, side), 0.75, **stone(5.4, 71 + side, 0.3)))
    return parts


ALL = (crawler, spitter, brute, keeper, flyer, blaster, shade)
