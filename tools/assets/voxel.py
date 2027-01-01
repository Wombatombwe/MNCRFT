"""Models out of plain boxes with painted faces. Every face gets its own piece of one common picture (skins.png),
two texels to a sixteenth of a metre, so small things are told by pixels and not by shapes."""
import math
import zlib

import bpy
import numpy as np
from PIL import Image

UNIT = 1 / 16
DENSITY = 2  # texels to a unit
WIDTH = 2048
# In the alpha of the picture: glows, shines like a gem, shines like metal, dull.
GLOWS, GEM, METAL, DULL = 0.0, 0.45, 0.7, 1.0
FACES = {"left": (0, 0), "right": (0, 1), "front": (1, 0), "back": (1, 1), "bottom": (2, 0), "top": (2, 1)}
pieces = []


def rgb(colour):
    return np.array([int(colour[k:k + 2], 16) / 255 for k in (0, 2, 4)])


def guess(colour):
    """What a thing is made of, told by its colour."""
    r, g, b = rgb(colour) * 255
    high, low = max(r, g, b), min(r, g, b)
    if r > 228 and high - low > 14 and r > b + 20:
        return "glow"
    if b > r + 50 and high > 150:
        return "gem"
    if high - low < 30:
        return "metal" if high > 100 else "iron"
    if r > g > b and r < 200 and r - b > 28:
        return "wood"
    return "cloth"


def shade(base, tone):
    """tone in steps, about -3 to 3. Shadows lean to blue, lights to yellow, as painters do it."""
    t = np.asarray(tone, float)[..., None]
    colour = base * (1 + 0.11 * t)
    return np.clip(colour + np.where(t < 0, -t * np.array([-0.004, 0, 0.012]), t * np.array([0.010, 0.006, -0.006])), 0, 1)


def patches(rng, h, w, size):
    """Random numbers in soft-edged lumps of a few texels."""
    grid = rng.random((h // size + 3, w // size + 3))
    y, x = np.mgrid[0:h, 0:w]
    jitter = rng.integers(0, 2, (2, h, w))
    return grid[(y + jitter[0]) // size, (x + jitter[1]) // size]


def painted(kind, base, h, w, rng, upright, side):
    """Colour and alpha of a face, row 0 at the top. upright: the grain runs along the rows' normal."""
    y, x = np.mgrid[0:h, 0:w]
    dot, lump = rng.random((h, w)), patches(rng, h, w, 3)
    alpha = np.full((h, w), DULL)
    if kind == "glow":
        middle = np.minimum(np.minimum(x, w - 1 - x) / max(w, 1), np.minimum(y, h - 1 - y) / max(h, 1)) * 4
        tone = np.round((middle - 0.8) * 1.2 + dot - 0.5)
        return shade(base, np.clip(tone, -2, 1.5)), np.full((h, w), GLOWS)
    if kind == "gem":
        tone = np.where((x + y) % 5 < 2, 1.4, -0.6) + (dot > 0.86) * 2 - (lump > 0.7) * 1.2
        alpha[:] = GEM
    elif kind in ("metal", "iron"):
        tone = np.where((x + 2 * y + int(rng.integers(9))) % 11 < 3, 0.9, 0) + (dot - 0.5) * 0.9 - (lump > 0.82) * 1.0
        alpha[:] = METAL
    elif kind == "wood":
        a, b = (y, x) if upright else (x, y)
        line = rng.random(max(h, w) + 1)
        tone = (line[b] - 0.5) * 3 + (rng.random((h, w)) - 0.5) * 0.8
        # Short dark cracks along the grain.
        crack = rng.random((max(h, w) // 4 + 1, max(h, w) + 1))[a // 4, b] > 0.86
        tone = np.where(crack, -2.6, tone)
    elif kind == "fur":
        line = rng.random((h // 3 + 2, w))
        tone = (line[(y + (x * 7 % 3)) // 3, x] - 0.45) * 3.4 + (dot - 0.5) * 0.8
    elif kind == "cloth":
        fold = np.sin(x * 1.3 + rng.random() * 6) * 0.55
        tone = fold + ((x + y) % 2 - 0.5) * 0.45 + (lump - 0.5) * 1.1
        if side and h > 4:
            tone = np.where(y == h - 1, tone - 1.6, tone)
            tone = np.where(y == h - 2, tone + 0.8, tone)
    elif kind == "leather":
        tone = (lump - 0.5) * 1.8 + (dot - 0.5) * 0.7
        if h > 5 and w > 5:
            seam = ((np.minimum(x, w - 1 - x) == 1) | (np.minimum(y, h - 1 - y) == 1)) & ((x + y) % 2 == 0)
            tone = np.where(seam, 2.2, tone)
    elif kind == "scale":
        row = y // 3
        edge = y % 3 == 2
        tone = np.where(edge, -1.5, np.where((x + row * 3) % 6 == 0, -0.9, 0.5)) + np.where(y % 3 == 0, 0.9, 0) + (lump - 0.5) * 1.2
    elif kind in ("rock", "lava"):
        spots = rng.random((max(2, h * w // 24), 2)) * (h, w)
        d = np.hypot(y[..., None] - spots[:, 0], (x[..., None] - spots[:, 1]) * 0.85)
        order = np.sort(d, axis=-1)
        gap = order[..., 1] - order[..., 0] < 0.62
        tone = (rng.random(len(spots))[d.argmin(-1)] - 0.45) * 3 + (dot - 0.5) * 1.1
        tone = np.where(gap, -3.4, tone)
        above = np.roll(gap, 1, axis=0) & ~gap
        tone = np.where(above, tone + 1.1, tone)
        if kind == "lava":
            colour = shade(base, tone)
            hot = gap & (patches(rng, h, w, 6) > 0.45)
            colour[hot] = np.where(dot[hot][:, None] > 0.6, rgb("ffc04a"), rgb("ff7a22"))
            alpha[hot] = GLOWS
            return colour, alpha
    elif kind == "bone":
        tone = (y / max(h - 1, 1) - 0.4) * -1.8 + (dot - 0.5) * 0.9
    elif kind == "hair":
        line = rng.random(w + 1)
        tone = (line[x] - 0.45) * 3 + ((y + x * 2) % 5 == 0) * -0.9 + (dot - 0.5) * 0.7
    elif kind == "plain":
        tone = np.zeros((h, w))
    else:  # skin
        tone = (lump - 0.5) * 1.5 + (dot - 0.5) * 0.9
    # Worn light edge above, shade below.
    if side and h > 3:
        tone = tone + np.where(y == 0, 0.9, 0) - np.where(y == h - 1, 0.9, 0)
    elif not side:
        tone = tone + 0.3
    return shade(base, np.round(tone * 2) / 2), alpha


def draw(colour, alpha, picture):
    """picture: rows, legend, texels from the left and from the top (None for the middle). A star makes a colour glow."""
    rows, legend, *place = picture
    left, top = place if place else (None, None)
    h, w = alpha.shape
    left = (w - len(rows[0])) // 2 if left is None else left
    top = (h - len(rows)) // 2 if top is None else top
    for j, row in enumerate(rows):
        for i, letter in enumerate(row):
            if letter in legend and 0 <= top + j < h and 0 <= left + i < w:
                tint = legend[letter]
                colour[top + j, left + i] = rgb(tint)
                alpha[top + j, left + i] = GLOWS if tint.endswith("*") else DULL


def box(x0, y0, z0, x1, y1, z1, colour, kind=None, **pictures):
    """pictures: front=(rows, legend) and so on."""
    return min(x0, x1), min(y0, y1), min(z0, z1), max(x0, x1), max(y0, y1), max(z0, z1), colour, kind, pictures


def twin(b):
    """The same box on the other side; its pictures are turned over as well."""
    x0, y0, z0, x1, y1, z1, colour, kind, pictures = b
    other = {"left": "right", "right": "left"}
    flipped = {}
    for face, (rows, legend, *place) in pictures.items():
        wide = int(max(1, round(((y1 - y0) if face in other else (x1 - x0)) * DENSITY)))
        if place and place[0] is not None:
            place = [wide - place[0] - len(rows[0]), place[1]]
        flipped[other.get(face, face)] = ([row[::-1] for row in rows], legend, *place)
    return -x1, y0, z0, -x0, y1, z1, colour, kind, flipped


def both(*boxes):
    return [*boxes, *(twin(b) for b in boxes)]


def model(name, boxes, bevel=0.12, pivot=(0, 0, 0)):
    """Boxes in sixteenths of a metre, Z up, looking to -Y. The model turns about the pivot."""
    rng = np.random.default_rng(zlib.crc32(name.encode()))
    whole = [tuple(b) + (None, {})[len(b) - 7:] for b in boxes]
    low, high = np.array([b[:3] for b in whole], float), np.array([b[3:6] for b in whole], float)

    def clearance(p):
        best = np.full(len(p), 1e9)
        for a, b in zip(low, high):
            q = np.maximum(a - p, p - b)
            best = np.minimum(best, np.linalg.norm(np.maximum(q, 0), axis=1) + np.minimum(q.max(1), 0))
        return best

    verts, faces, normals, uvs = [], [], [], []
    for (*_, colour, kind, pictures), a, b in zip(whole, low, high):
        kind = kind or guess(colour)
        size = b - a
        longest = int(size.argmax())
        r = min(0.2, 0.22 * size.min()) if bevel else 0
        for face, (axis, end) in FACES.items():
            # u goes to the right and v up for whoever looks at the face.
            u, v = {0: (1, 2), 1: (0, 2), 2: (0, 1)}[axis]
            mirror = (axis == 0 and end == 0) or (axis == 1 and end == 1) or (axis == 2 and end == 0)
            w, h = (max(1, int(round(size[k] * DENSITY))) for k in (u, v))
            skin, alpha = painted(kind, rgb(colour), h, w, rng, longest == v, axis != 2)
            if face in pictures:
                draw(skin, alpha, pictures[face])
            # Corners between boxes and undersides are darker.
            s, t = (np.arange(w) + 0.5) / w, 1 - (np.arange(h) + 0.5) / h
            s = 1 - s if mirror else s
            p = np.empty((h, w, 3))
            p[..., axis] = b[axis] if end else a[axis]
            p[..., u], p[..., v] = a[u] + s[None, :] * size[u], a[v] + t[:, None] * size[v]
            out = np.zeros(3)
            out[axis] = 1 if end else -1
            open_ = np.ones(h * w)
            for reach, weight in ((0.7, 0.26), (1.8, 0.24), (4, 0.2)):
                open_ -= weight * np.clip(1 - clearance(p.reshape(-1, 3) + out * reach) / reach, 0, 1)
            light = open_.reshape(h, w) * (1.06 if face == "top" else 0.8 if face == "bottom" else 1)
            skin = np.where((alpha == GLOWS)[..., None], skin, skin * light[..., None])
            piece = len(pieces)
            pieces.append(np.clip(np.dstack([skin, alpha]), 0, 1))
            # Three by three: the flat middle and half of the slim edges around it.
            start = len(verts)
            for j in range(4):
                for i in range(4):
                    q = np.empty(3)
                    q[axis] = size[axis] if end else 0
                    q[u] = (0, r, size[u] - r, size[u])[i]
                    q[v] = (0, r, size[v] - r, size[v])[j]
                    core = np.clip(q, r, size - r)
                    away = q - core
                    long = np.linalg.norm(away)
                    n = away / long if long > 1e-6 else out
                    verts.append(tuple((a + (core + n * r if long > 1e-6 else q) - np.array(pivot)) * UNIT))
                    normals.append(tuple(n))
                    x = q[u] / size[u]
                    uvs.append((piece, 1 - x if mirror else x, q[v] / size[v]))
            for j in range(3):
                for i in range(3):
                    if not r and (i != 1 or j != 1):
                        continue
                    ring = [start + 4 * j + i, start + 4 * j + i + 1, start + 4 * j + i + 5, start + 4 * j + i + 4]
                    faces.append(ring[::-1] if mirror else ring)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.shade_smooth()
    layer = mesh.uv_layers.new(name="Skin")
    mesh["pieces"] = [uvs[loop.vertex_index][0] for loop in mesh.loops]
    layer.data.foreach_set("uv", np.array([uvs[loop.vertex_index][1:] for loop in mesh.loops], np.float32).ravel())
    mesh.normals_split_custom_set_from_vertices(normals)
    obj = bpy.data.objects.new(name, mesh)
    obj.location = [p * UNIT for p in pivot]
    bpy.context.collection.objects.link(obj)
    mesh.materials.append(material())
    return obj


def material():
    found = bpy.data.materials.get("Skin")
    if found:
        return found
    found = bpy.data.materials.new("Skin")
    found.use_nodes = True
    shader = next(n for n in found.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Roughness"].default_value = 0.8
    node = found.node_tree.nodes.new("ShaderNodeTexImage")
    node.interpolation = "Closest"
    found.node_tree.links.new(node.outputs["Color"], shader.inputs["Base Color"])
    return found


def add(path):
    """Lays the faces of a new model into the free foot of the picture, so that all others and their files stay as they are."""
    pack(path, np.asarray(Image.open(path)) / 255)


def pack(path, onto=None):
    """Lays all faces into one picture and points the models at their places. Sides are multiples of four with a margin
    of two or more, so two smaller copies of the picture stay clean."""
    margin = 2
    order = sorted(range(len(pieces)), key=lambda n: (-pieces[n].shape[0], -pieces[n].shape[1]))
    # The first corner stays empty: nought means "no skin" to the shader.
    x, y, row, places = 8, 0, 8, {}
    if onto is not None:
        # Glowing texels have no alpha.
        x, y = 0, (int(np.where(onto.any(axis=(1, 2)))[0].max()) + 4) // 4 * 4
    for n in order:
        h, w = ((k + 2 * margin + 3) // 4 * 4 for k in pieces[n].shape[:2])
        if x + w > WIDTH:
            x, y, row = 0, y + row, 0
        places[n] = x + margin, y + margin
        x, row = x + w, max(row, h)
    tall = (y + row + 255) // 256 * 256
    sheet = np.zeros((tall, WIDTH, 4)) if onto is None else onto.copy()
    assert sheet.shape[0] == tall, "No room left: make all models anew"
    for n, (left, top) in places.items():
        h, w = pieces[n].shape[:2]
        hh, ww = ((k + 2 * margin + 3) // 4 * 4 for k in (h, w))
        rows, columns = np.clip(np.arange(hh) - margin, 0, h - 1), np.clip(np.arange(ww) - margin, 0, w - 1)
        sheet[top - margin:top - margin + hh, left - margin:left - margin + ww] = pieces[n][np.ix_(rows, columns)]
    for mesh in bpy.data.meshes:
        if "pieces" not in mesh:
            continue
        which = np.array(mesh["pieces"])
        uv = np.empty(len(which) * 2, np.float32)
        layer = mesh.uv_layers["Skin"].data
        layer.foreach_get("uv", uv)
        uv = uv.reshape(-1, 2)
        place = np.array([places[n] for n in which], float)
        size = np.array([pieces[n].shape[1::-1] for n in which], float)
        uv[:, 0] = (place[:, 0] + uv[:, 0] * size[:, 0]) / WIDTH
        uv[:, 1] = 1 - (place[:, 1] + (1 - uv[:, 1]) * size[:, 1]) / tall
        layer.foreach_set("uv", uv.ravel())
        del mesh["pieces"]
    Image.fromarray((sheet * 255 + 0.5).astype(np.uint8)).save(path, optimize=True)
    print(f"skins: {len(pieces)} faces, {WIDTH} x {tall}")
