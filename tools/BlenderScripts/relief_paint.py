"""Paints a side of a block, 32x32 texels: colour, and the small relief of it as a normal map of the same texels.
Index [u, v]: to the right and up. Tones are numbers between the shades of a stuff, from dark to light."""
import numpy as np

from voxel_block import rgb

C = 32


def shades(text):
    return np.array([rgb(s) for s in text.split()], float)


def blotches(rng, many, strong):
    """Spots of a few texels that run on over the rim."""
    tones = np.zeros((C, C))
    for _ in range(many):
        (u, v), wide, high = rng.integers(0, C, 2), rng.integers(1, 5), rng.integers(1, 4)
        tones[np.ix_(np.arange(u, u + wide) % C, np.arange(v, v + high) % C)] += rng.uniform(-strong, strong)
    return np.clip(tones, -1.6, 1.6)


def lump(rng, apart):
    """Soft patches, -1 to 1, that run on over the rim."""
    many = C // apart
    knots = rng.uniform(-1, 1, (many, many))
    at = (np.arange(C) + 0.5) / apart
    low, part = at.astype(int), at % 1
    part = part * part * (3 - 2 * part)
    for axis in (0, 1):
        share = part.reshape((-1, 1) if axis == 0 else (1, -1))
        knots = np.take(knots, low, axis) * (1 - share) + np.take(knots, (low + 1) % many, axis) * share
    return np.clip(knots * 1.5, -1, 1)


class Painter:
    def __init__(self, depth, seed, wraps=False):
        self.depth, self.rng, self.wraps = depth, np.random.default_rng(seed), wraps
        self.rgb, self.height, self.gloss = np.zeros((C, C, 3)), np.zeros((C, C)), np.zeros((C, C))

    # ---- Looking about
    def moved(self, what, du, dv):
        """What lies so far to the right and up. Without a neighbour the rim goes on as it is."""
        if self.wraps:
            return np.roll(what, (-du, -dv), (0, 1))
        return what[np.clip(np.arange(C) + du, 0, C - 1)][:, np.clip(np.arange(C) + dv, 0, C - 1)]

    def beside(self, mask, far=1):
        found = np.zeros((C, C), bool)
        for du in range(-far, far + 1):
            for dv in range(-far, far + 1):
                found |= self.moved(mask, du, dv)
        return found

    # ---- Laying on
    def fill(self, mask, text, tone):
        """Colours with steps of half a shade, so that texels stay apart and nothing blurs."""
        given = shades(text)
        tone = np.round(np.clip(np.broadcast_to(tone, (C, C)), 0, len(given) - 1) * 2) / 2
        made = np.stack([np.interp(tone, range(len(given)), given[:, k]) for k in range(3)], -1)
        self.rgb[mask] = made[mask]

    def tint(self, mask, colour, share):
        share = np.broadcast_to(share, (C, C))[mask][:, None]
        self.rgb[mask] = self.rgb[mask] * (1 - share) + np.array(rgb(colour), float) * share

    def scale(self, mask, by):
        self.rgb[mask] *= by

    def crack(self, mask, long, along=None):
        """A line one texel wide that wanders, dark, with a lit lip below it."""
        places = np.argwhere(mask)
        u, v = places[self.rng.integers(len(places))]
        way = self.rng.choice((-1, 1))
        for _ in range(int(long)):
            if not (0 <= u < C and 0 <= v < C and mask[u, v]):
                break
            self.height[u, v] = -0.9
            self.scale((u, v), 0.5)
            if along == 0 or along is None and self.rng.random() < 0.55:
                u += way
            else:
                v -= 1
            if along == 0 and self.rng.random() < 0.15:
                v += self.rng.choice((-1, 1))

    def pit(self, mask):
        places = np.argwhere(mask)
        u, v = places[self.rng.integers(len(places))]
        for du in range(int(self.rng.integers(1, 3))):
            if mask[min(u + du, C - 1), v]:
                self.height[min(u + du, C - 1), v] = -0.7
                self.scale((min(u + du, C - 1), v), 0.66)

    def streak(self, mask, colour, long, share):
        """Runs down from the brow of a stone and fades."""
        places = np.argwhere(mask & ~self.moved(mask, 0, 1))
        u, v = places[self.rng.integers(len(places))]
        for k in range(int(long)):
            if v - k < 0 or not mask[u, v - k]:
                break
            one = np.zeros((C, C), bool)
            one[u, v - k] = True
            self.tint(one, colour, share * (1 - k / (long + 1)))

    def groove(self, where):
        self.height[where] = -0.6
        self.rgb[where] *= 0.62

    def fibres(self, mask, along, strong=1.0):
        """Dashes of several shades that run along a board, and the finer dark lines between them."""
        factor = np.ones((C, C))
        for row in range(C):
            at, line = -int(self.rng.integers(0, 6)), self.rng.uniform(-0.1, 0.1)
            dark = self.rng.random() < 0.22
            while at < C:
                long = int(self.rng.integers(3, 12))
                tone = 1 + line + self.rng.choice((-0.22, -0.11, 0.0, 0.08, 0.17)) - (0.16 if dark else 0.0)
                where = (slice(max(at, 0), max(at + long, 0)), row)
                factor[where if along == 0 else where[::-1]] = tone
                at += long
        factor = 1 + (factor - 1) * strong
        self.rgb[mask] *= factor[mask][:, None]
        self.height[mask] += (factor[mask] - 1) * 1.5

    def knot(self, mask):
        """Where a branch was: a dark eye, and the grain goes round it."""
        places = [(u, v) for u, v in np.argwhere(mask) if 1 < u < C - 3 and 0 < v < C - 1 and mask[u - 2:u + 4, v - 1:v + 2].all()]
        if not places:
            return
        u, v = places[self.rng.integers(len(places))]
        self.rgb[u - 1:u + 3, v - 1:v + 2] *= 0.74
        self.rgb[u:u + 2, v] *= 0.5
        self.rgb[u - 2, v] *= 1.25
        self.rgb[u + 3, v] *= 1.25
        self.height[u:u + 2, v] = -0.7

    def stain(self, u, v, n, colour, share):
        """A ring of rust or dirt round a nail, and a trail below it."""
        ring = np.zeros((C, C), bool)
        ring[max(u - 1, 0):u + n + 1, max(v - 1, 0):v + n + 1] = True
        ring &= self.depth >= self.depth[u, v]
        self.tint(ring, colour, share * 0.8)
        for k in range(2, 2 + int(self.rng.integers(1, 4))):
            if v - k >= 0 and self.depth[u, v - k] >= self.depth[u, v]:
                one = np.zeros((C, C), bool)
                one[u + int(self.rng.integers(0, n)), v - k] = True
                self.tint(one, colour, share)

    def nail(self, u, v, n, text, gloss):
        """A round head: lit from above on the left, dark on the other side, with a shadow under it."""
        given = shades(text)
        if n == 1:
            self.rgb[u, v] = given[3]
            self.rgb[u, v - 1] *= 0.6
        else:
            self.rgb[u:u + 2, v:v + 2] = [[given[2], given[4]], [given[1], given[3]]]
            self.rgb[u:u + 2, v - 1] *= 0.62
            self.height[u:u + 2, v:v + 2] = [[0.6, 0.9], [0.4, 0.6]]
        self.gloss[u:u + n, v:v + n] = gloss

    def iron(self, mask, text):
        """A forged plate: uneven, with a bright worn rim above, a dark one below, rust and scratches."""
        tone = 2.1 + blotches(self.rng, 70, 0.4) + lump(self.rng, 8) * 0.4
        up, down = mask & ~self.moved(mask, 0, 1), mask & ~self.moved(mask, 0, -1)
        left, right = mask & ~self.moved(mask, -1, 0), mask & ~self.moved(mask, 1, 0)
        rim = np.zeros((C, C), bool)
        rim[[0, -1]] = rim[:, [0, -1]] = True
        tone[up | left | mask & rim] += 1.1
        tone[down | right] -= 1.0
        for _ in range(9):
            (u, v), way = self.rng.integers(0, C, 2), self.rng.choice((-1, 1))
            for k in range(int(self.rng.integers(2, 5))):
                tone[min(u + k, C - 1), np.clip(v + way * k, 0, C - 1)] += 0.9
        self.fill(mask, text, tone)
        rust = mask & (lump(self.rng, 4) > 0.72)
        self.tint(rust, "7a4324", self.rng.uniform(0.2, 0.5, (C, C)))
        self.height[mask] = np.clip(tone - 2.1, -1, 1)[mask] * 0.25
        self.gloss[mask] = np.where(rust, 0.12, 0.42)[mask]

    def cover(self, mask, text):
        """Moss of small leaves: lit tips over dark gaps, darker towards its lower edge, and a shadow on what lies under it."""
        under = ~mask & (self.moved(mask, 0, 1) | self.moved(mask, -1, 1))
        self.scale(under, 0.55)
        tone = 2.3 + lump(self.rng, 4) * 0.5 + self.rng.choice((-1.3, -0.5, 0.2, 0.9, 1.6), (C, C), p=(0.2, 0.22, 0.26, 0.2, 0.12))
        tone += np.where(mask & ~self.moved(mask, 0, 1), 0.7, 0.0) - np.where(mask & ~self.moved(mask, 0, -1), 0.9, 0.0)
        self.fill(mask, text, tone - np.where(self.depth >= 2, 0.9, 0.0))
        self.height[mask] = np.clip((tone[mask] - 2.3) * 0.35 + 0.5, -0.4, 1.2)

    # ---- Light
    def light(self, sky):
        """Lines of light on upper edges, of shadow on lower ones, and the dark of corners. sky: 0 for a side that lies flat."""
        top = -self.depth + np.clip(self.height, -0.25, 0.25)
        dark = np.zeros((C, C))
        for du in range(-2, 3):
            for dv in range(-2, 3):
                if du or dv:
                    dark += np.clip(self.moved(top, du, dv) - top, 0, 2) / (du * du + dv * dv)
        factor = 1 - np.clip(dark * 0.075, 0, 0.5)
        drop = {way: top - self.moved(top, *way) for way in ((0, 1), (-1, 0), (0, -1), (1, 0))}
        factor += 0.24 * (drop[0, 1] > 0.6) + 0.12 * (drop[-1, 0] > 0.6) - 0.16 * (drop[0, -1] > 0.6) * (1 if sky else 0.5) - 0.06 * (drop[1, 0] > 0.6)
        # What stands out throws a shadow down.
        factor -= 0.2 * (drop[0, 1] < -0.6)
        self.rgb *= factor[..., None]

    def done(self, gloss, strong=0.42):
        """Colour 0 to 255, the normal's lean to the right and up, gloss."""
        lean = np.stack([self.moved(self.height, -1, 0) - self.moved(self.height, 1, 0), self.moved(self.height, 0, -1) - self.moved(self.height, 0, 1)], -1) * strong
        long = np.maximum(np.linalg.norm(lean, axis=-1, keepdims=True), 1e-6)
        return np.clip(self.rgb, 0, 255).round(), lean * np.minimum(1, 0.7 / long), np.where(self.gloss > 0, self.gloss, gloss)
