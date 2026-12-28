"""Sculpts creatures out of soft shapes that melt into each other: distance fields turned into one closed skin."""
import math

import bpy
import numpy as np

UNIT = 1 / 16
# Larger gives fewer points: a siege shows twenty creatures at once.
COARSE = 1.22


def linear(hex_colour):
    rgb = np.array([int(hex_colour[k:k + 2], 16) / 255 for k in (0, 2, 4)])
    return np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4)


class Shape:
    """distance: points (n, 3) to distances. soft: how far it melts into what was there before. cut: takes away instead."""

    def __init__(self, distance, low, high, colour, soft=1.0, cut=False, shine=0.12):
        self.distance, self.low, self.high = distance, np.array(low, float), np.array(high, float)
        self.colour, self.soft, self.cut, self.shine = linear(colour), soft, cut, shine

    def mirrored(self):
        flip = np.array([-1.0, 1, 1])
        twin = Shape.__new__(Shape)
        twin.__dict__.update(self.__dict__)
        twin.distance = lambda p: self.distance(p * flip)
        twin.low, twin.high = np.minimum(self.low * flip, self.high * flip), np.maximum(self.low * flip, self.high * flip)
        return twin


def ball(centre, radius, colour, soft=1.0, **more):
    c, r = np.array(centre, float), np.broadcast_to(np.array(radius, float), 3)

    def distance(p):
        q = (p - c) / r
        k0, k1 = np.linalg.norm(q, axis=1), np.linalg.norm(q / r, axis=1)
        return np.where(k1 < 1e-6, -r.min(), k0 * (k0 - 1) / np.maximum(k1, 1e-6))
    return Shape(distance, c - r, c + r, colour, soft, **more)


def limb(a, b, ra, rb, colour, soft=1.0, **more):
    """A rounded cone from a to b."""
    a, b = np.array(a, float), np.array(b, float)
    along = b - a

    def distance(p):
        t = np.clip((p - a) @ along / (along @ along), 0, 1)
        return np.linalg.norm(p - a - t[:, None] * along, axis=1) - (ra + (rb - ra) * t)
    r = max(ra, rb)
    return Shape(distance, np.minimum(a, b) - r, np.maximum(a, b) + r, colour, soft, **more)


def path(points, radii, colour, soft=0.6, **more):
    """A bent limb, horn or tail."""
    return [limb(a, b, ra, rb, colour, soft, **more) for a, b, ra, rb in zip(points, points[1:], radii, radii[1:])]


def block(centre, half, rounding, colour, soft=1.0, **more):
    c, h = np.array(centre, float), np.array(half, float)

    def distance(p):
        q = np.abs(p - c) - h + rounding
        return np.linalg.norm(np.maximum(q, 0), axis=1) + np.minimum(q.max(axis=1), 0) - rounding
    return Shape(distance, c - h, c + h, colour, soft, **more)


def plate(outline, height, thick, colour, soft=0.3, **more):
    """A thin skin over an outline on the ground plane; height is a function of x and y."""
    line = np.array(outline, float)

    def distance(p):
        xy, best, inside = p[:, :2], np.full(len(p), 1e9), np.zeros(len(p), bool)
        for a, b in zip(line, np.roll(line, -1, axis=0)):
            e, w = b - a, xy - a
            t = np.clip(w @ e / (e @ e), 0, 1)
            best = np.minimum(best, np.linalg.norm(w - t[:, None] * e, axis=1))
            crosses = (a[1] > xy[:, 1]) != (b[1] > xy[:, 1])
            with np.errstate(divide="ignore", invalid="ignore"):
                inside ^= crosses & (xy[:, 0] < e[0] * (xy[:, 1] - a[1]) / (e[1] or 1e-9) + a[0])
        flat = np.where(inside, -best, best)
        tall = np.abs(p[:, 2] - height(xy[:, 0], xy[:, 1])) - thick
        return np.minimum(np.maximum(flat, tall), 0) + np.hypot(np.maximum(flat, 0), np.maximum(tall, 0))
    top = height(line[:, 0], line[:, 1])
    return Shape(distance, (*line.min(axis=0), top.min() - thick - 1), (*line.max(axis=0), top.max() + thick + 1), colour, soft, **more)


def both(shapes):
    """The shapes and their twins on the other side."""
    shapes = [one for s in shapes for one in (s if isinstance(s, list) else [s])]
    return shapes + [s.mirrored() for s in shapes]


def flat(shapes):
    return [one for s in shapes for one in (flat(s) if isinstance(s, list) else [s])]


def noise(p, seed=0):
    """Smooth value noise from -1 to 1."""
    base = np.floor(p).astype(np.int64)
    f = p - base
    f = f * f * (3 - 2 * f)
    total = np.zeros(len(p))
    for i in range(8):
        o = np.array([i & 1, i >> 1 & 1, i >> 2 & 1])
        q = base + o
        n = (q[:, 0] * 73856093 ^ q[:, 1] * 19349663 ^ q[:, 2] * 83492791 ^ seed * 2654435) & 0xffffffff
        n = ((n ^ n >> 13) * 1274126177) & 0xffffffff
        total += ((n >> 8 & 0xffff) / 32767.5 - 1) * np.prod(np.where(o, f, 1 - f), axis=1)
    return total


def cracks(p, size, seed=0):
    """Distance to the nearest border between random stones, in units of p."""
    q = p / size + 100
    base = np.floor(q).astype(np.int64)
    near = np.full((2, len(p)), 1e9)
    for x in (-1, 0, 1):
        for y in (-1, 0, 1):
            for z in (-1, 0, 1):
                c = base + (x, y, z)
                spot = []
                for k in range(3):
                    n = (c[:, 0] * 73856093 ^ c[:, 1] * 19349663 ^ c[:, 2] * 83492791 ^ (seed * 7 + k) * 40503) & 0xffffffff
                    n = ((n ^ n >> 13) * 1274126177) & 0xffffffff
                    spot.append((n >> 8 & 0xffff) / 65535)
                d = np.linalg.norm(c + np.array(spot).T - q, axis=1)
                near[1] = np.where(d < near[0], near[0], np.minimum(near[1], d))
                near[0] = np.minimum(near[0], d)
    return (near[1] - near[0]) * size / 2


def field(shapes, p, rough=None):
    """Distance, colour and shine at points."""
    d = np.full(len(p), 1e3)
    colour, shine = np.zeros((len(p), 3)), np.zeros(len(p))
    for s in shapes:
        other = s.distance(p)
        if s.cut:
            other = -other
            h = np.clip(0.5 - 0.5 * (d - other) / s.soft, 0, 1)
            d = d + (other - d) * h + s.soft * h * (1 - h)
        else:
            h = np.clip(0.5 + 0.5 * (d - other) / s.soft, 0, 1)
            d = d + (other - d) * h - s.soft * h * (1 - h)
        # The colours keep a clearer border than the shapes.
        paint = np.clip((h - 0.5) * 2.5 + 0.5, 0, 1)
        colour += (s.colour - colour) * paint[:, None]
        shine += (s.shine - shine) * paint
    if rough:
        d = d + rough(p)
    return d, colour, shine


def slope(distance, p, step=0.05):
    g = np.stack([distance(p + e) - distance(p - e) for e in np.eye(3) * step], axis=1) / (2 * step)
    return g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-6)


def skin(shapes, cell, rough=None):
    """Points, faces and normals of the surface, by surface nets."""
    solid = [s for s in shapes if not s.cut]
    low = np.min([s.low for s in solid], axis=0) - 2 * cell - 0.4
    count = np.ceil((np.max([s.high for s in solid], axis=0) + 2 * cell + 0.4 - low) / cell).astype(int) + 1
    axes = [low[k] + cell * np.arange(count[k]) for k in range(3)]
    grid = np.stack(np.meshgrid(*axes, indexing="ij"), axis=-1).reshape(-1, 3)
    d = field(shapes, grid, rough)[0].reshape(count)
    total, hits = np.zeros((*(count - 1), 3)), np.zeros(count - 1)
    crossings = []
    for axis in range(3):
        u, v = (axis + 1) % 3, (axis + 2) % 3
        a = np.take(d, range(count[axis] - 1), axis)
        b = np.take(d, range(1, count[axis]), axis)
        at = np.argwhere((a < 0) != (b < 0))
        at = at[(at[:, u] > 0) & (at[:, v] > 0) & (at[:, u] < count[u] - 1) & (at[:, v] < count[v] - 1)]
        da, db = a[tuple(at.T)], b[tuple(at.T)]
        spot = at.astype(float)
        spot[:, axis] += da / (da - db)
        ring = []
        for du, dv in ((-1, -1), (0, -1), (0, 0), (-1, 0)):
            c = at.copy()
            c[:, u] += du
            c[:, v] += dv
            np.add.at(total, tuple(c.T), spot)
            np.add.at(hits, tuple(c.T), 1)
            ring.append(c)
        crossings.append((ring, da < 0))
    index = np.full(count - 1, -1)
    used = hits > 0
    index[used] = np.arange(used.sum())
    points = low + cell * total[used] / hits[used][:, None]
    faces = []
    for ring, out in crossings:
        quad = np.stack([index[tuple(c.T)] for c in ring], axis=1)
        faces.append(np.where(out[:, None], quad, quad[:, ::-1]))
    distance = lambda p: field(shapes, p, rough)[0]
    for _ in range(2):
        points = points - np.clip(distance(points), -cell / 2, cell / 2)[:, None] * slope(distance, points)
    return points, np.concatenate(faces), slope(distance, points)


def sculpt(name, shapes, details=(), pivot=(0, 0, 0), cell=0.5, rough=None, paint=None):
    """shapes melt together; every one of the details (eyes, teeth, claws) keeps its own fine mesh.
    rough(points) moves the surface, paint(points, normals, colour) returns another colour."""
    shapes, details = flat(shapes), flat(details)
    cell *= COARSE
    everything = lambda p: np.minimum(field(shapes, p)[0], np.min([s.distance(p) for s in details], axis=0) if details else 1e3)
    verts, faces, normals, tones, start = [], [], [], [], 0
    for group, size, own in [(shapes, cell, True)] + [([s], max(0.22, min((s.high - s.low).min() / 4.5, cell)), False) for s in details]:
        p, f, n = skin(group, size, rough if own else None)
        _, colour, shine = field(group, p)
        hot = colour[:, 0] > 0.78
        if own and paint:
            colour = paint(p, n, colour)
            hot = colour[:, 0] > 0.7
        # Hollows and the underside are darker; what glows is not.
        open_ = np.ones(len(p))
        for reach, weight in ((0.8, 0.3), (2.0, 0.3), (4.5, 0.25)):
            open_ -= weight * np.clip(1 - everything(p + n * reach) / reach, 0, 1)
        light = (0.35 + 0.65 * open_) * (0.86 + 0.14 * n[:, 2]) * (1 + 0.07 * noise(p * 0.9, 5))
        colour = np.where(hot[:, None], colour, colour * light[:, None])
        verts.append(p)
        normals.append(n)
        faces.append(f + start)
        tones.append(np.column_stack([np.clip(colour, 0, 1), 1 - shine]))
        start += len(p)
    verts, faces, normals, tones = map(np.concatenate, (verts, faces, normals, tones))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(((verts - np.array(pivot, float)) * UNIT).tolist(), [], faces.tolist())
    mesh.shade_smooth()
    layer = mesh.color_attributes.new("Color", "BYTE_COLOR", "CORNER")
    corner = np.empty(len(mesh.loops), int)
    mesh.loops.foreach_get("vertex_index", corner)
    layer.data.foreach_set("color", tones[corner].astype(np.float32).ravel())
    mesh.normals_split_custom_set_from_vertices(normals.tolist())
    obj = bpy.data.objects.new(name, mesh)
    obj.location = [p * UNIT for p in pivot]
    bpy.context.collection.objects.link(obj)
    return obj
