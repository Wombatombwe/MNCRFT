"""People made of voxels: 32 to a metre, one texel to a voxel, one bone to a voxel.

Everything here is told in voxels in the frame of whoever stands there: X to their left, Y up, Z ahead. All bones
rest in that same frame, so a turn means the same for each of them and no axis can be mixed up.
"""
import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

VOXEL = 1.0 / 32.0
FPS = 24
SIDES = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)]


def out(v):
    """From the frame of the one who stands there to Blender, in metres. Ahead is -Y, which Unity gets as +Z."""
    return Vector((v[0] * VOXEL, -v[2] * VOXEL, v[1] * VOXEL))


class Paints:
    """Colours by name: base, how much it varies, how it shines (1 dull, 0.7 metal, 0 glows)."""

    def __init__(self, table, seed):
        self.table = table
        self.noise = np.random.RandomState(seed).rand(64, 64, 64)

    def rough(self, c, size):
        """Soft noise in blotches of some voxels."""
        p = np.array(c, float) / size
        i = np.floor(p).astype(int)
        f = p - i
        f = f * f * (3 - 2 * f)
        value = 0.0
        for k in range(8):
            o = np.array([k & 1, k >> 1 & 1, k >> 2 & 1])
            w = np.prod(np.where(o == 1, f, 1 - f))
            value += w * self.noise[tuple((i + o) % 64)]
        return value

    def at(self, name, c, side):
        base, vary, shine, *worn = self.table[name]
        colour = np.array(base, float)
        grain = self.noise[c[0] % 64, c[1] % 64, (c[2] + 7 * side) % 64] - 0.5
        colour = colour * (1 + vary * 2 * grain + 0.5 * vary * (self.rough(c, 3.0) - 0.5))
        # Rust, dirt or wear in blotches over the first colour.
        if worn:
            other, share, size = worn
            much = self.rough((c[0] + 31, c[1] + 11, c[2] + 5), size) + 0.25 * grain
            if much > 1 - share:
                colour = np.array(other, float) * (1 + 0.5 * grain)
                shine = 1.0
        return colour, shine


class Model:
    def __init__(self, name, paints, size):
        self.name, self.paints, self.size = name, paints, size
        self.cells = {}
        # Sides that lie so many voxels deep in others of these bones are left out. These must hardly turn against each other.
        # A loose bone slides in and out of them and keeps all its sides.
        self.deep, self.still, self.loose = 0, (), ()
        # Fewer and larger rectangles that run on under what covers them, for bodies with many small steps.
        # Where the nought of a limb is, for limbs that are all alike: painted from there, they share their part of the picture.
        self.frames = {}
        self.sparing, self.waste = False, 0.25

    def put(self, bone, c, paint):
        cells = self.cells.setdefault(bone, {})
        if paint is None:
            cells.pop(tuple(c), None)
        else:
            cells[tuple(c)] = paint

    def box(self, bone, x0, y0, z0, x1, y1, z1, paint):
        """From one corner up to, but without, the other."""
        for x in range(x0, x1):
            for y in range(y0, y1):
                for z in range(z0, z1):
                    self.put(bone, (x, y, z), paint)

    def lift(self, bones, by):
        """Moves parts up that were told in a frame of their own."""
        for bone in bones:
            self.cells[bone] = {(x, y + by, z): paint for (x, y, z), paint in self.cells[bone].items()}

    def taken(self, c):
        return any(c in cells for cells in self.cells.values())

    def rectangles(self, cells):
        """The outer sides, put together to as few rectangles as a simple search finds."""
        covers = [self.cells[bone] for bone in self.still if self.cells[bone] is not cells] if self.deep and not any(self.cells[bone] is cells for bone in self.loose) else []
        for side, n in enumerate(SIDES):
            axis = side // 2
            u, v = [a for a in range(3) if a != axis]
            layers = {}
            for c in cells:
                if (c[0] + n[0], c[1] + n[1], c[2] + n[2]) not in cells:
                    if covers and all(any((c[0] + k * n[0], c[1] + k * n[1], c[2] + k * n[2]) in other for other in covers) for k in range(1, self.deep + 1)):
                        continue
                    layers.setdefault(c[axis], set()).add((c[u], c[v]))
            for layer, faces in sorted(layers.items()):
                if self.sparing:
                    for rectangle in self.cover(cells, axis, u, v, layer, n[axis], faces):
                        yield (side, axis, u, v, layer, *rectangle)
                    continue
                while faces:
                    a, b = min(faces, key=lambda f: (f[1], f[0]))
                    w = 1
                    while (a + w, b) in faces:
                        w += 1
                    h = 1
                    while all((a + i, b + h) in faces for i in range(w)):
                        h += 1
                    for i in range(w):
                        for j in range(h):
                            faces.discard((a + i, b + j))
                    yield side, axis, u, v, layer, a, b, w, h

    def cover(self, cells, axis, u, v, layer, ahead, faces):
        """Rectangles over all faces of a layer. They may also lie where the body is solid on both sides, for nobody sees that."""
        a0, a1 = min(a for a, _ in faces), max(a for a, _ in faces) + 1
        b0, b1 = min(b for _, b in faces), max(b for _, b in faces) + 1
        may, left = np.zeros((b1 - b0, a1 - a0), bool), np.zeros((b1 - b0, a1 - a0), int)
        for b in range(b0, b1):
            for a in range(a0, a1):
                c = [0, 0, 0]
                c[axis], c[u], c[v] = layer, a, b
                inside = tuple(c) in cells
                c[axis] += ahead
                left[b - b0, a - a0] = (a, b) in faces
                may[b - b0, a - a0] = (a, b) in faces or (inside and tuple(c) in cells)
        high, wide = may.shape
        while left.any():
            y, x = np.argwhere(left)[0]
            best = None
            runs = {}
            for j in list(range(y, -1, -1)) + list(range(y + 1, high)):
                near = runs.get(j + 1 if j < y else j - 1, (0, wide))
                if near is None or not may[j, x]:
                    runs[j] = None
                    continue
                p = q = x
                while p > near[0] and may[j, p - 1]:
                    p -= 1
                while q + 1 < near[1] and may[j, q + 1]:
                    q += 1
                runs[j] = (p, q + 1)
            for top in range(y, -1, -1):
                if runs[top] is None:
                    break
                for low in range(y, high):
                    if runs[low] is None:
                        break
                    p, q = max(runs[top][0], runs[low][0]), min(runs[top][1], runs[low][1])
                    part = left[top:low + 1, p:q]
                    worth = part.sum() - self.waste * (part.size - part.sum())
                    if best is None or worth > best[0]:
                        best = (worth, top, low + 1, p, q)
            _, top, low, p, q = best
            rows, columns = np.nonzero(left[top:low, p:q])
            top, low, p, q = top + rows.min(), top + rows.max() + 1, p + columns.min(), p + columns.max() + 1
            # No two of them show in the same place.
            may[top:low, p:q] &= left[top:low, p:q] == 0
            left[top:low, p:q] = 0
            yield int(a0 + p), int(b0 + top), int(q - p), int(low - top)

    @staticmethod
    def hole(full, w, h):
        """The first place in the picture where so much is free."""
        sums = np.pad(full.cumsum(0).cumsum(1), ((1, 0), (1, 0)))
        free = np.argwhere(sums[h:, w:] - sums[:-h, w:] - sums[h:, :-w] + sums[:-h, :-w] == 0)
        return (int(free[0][1]), int(free[0][0])) if len(free) else None

    def shade(self, c, side, u, v, alone=None):
        """Dark where something stands close by, lit along upper edges."""
        n = SIDES[side]
        taken = alone.__contains__ if alone else self.taken
        front = [c[i] + n[i] for i in range(3)]
        dark = 0
        for du in (-1, 0, 1):
            for dv in (-1, 0, 1):
                if du or dv:
                    p = list(front)
                    p[u] += du
                    p[v] += dv
                    dark += taken(tuple(p)) * (1.0 if du == 0 or dv == 0 else 0.6)
        light = 1 - 0.085 * min(dark, 5)
        above = (c[0], c[1] + 1, c[2])
        if side not in (2, 3) and not taken(above):
            light *= 1.10
        return light * {2: 1.05, 3: 0.82}.get(side, 1.0)

    def build(self, bones=None):
        """The mesh, its picture and what shines in it."""
        quads = []
        for bone, cells in self.cells.items():
            quads += [(bone,) + q for q in self.rectangles(cells)]
        size = self.size
        picture, glow = np.zeros((size, size, 4)), np.zeros((size, size, 4))
        glow[..., 3] = 1
        picture[..., 3] = 1
        # What each rectangle shows; those that look alike, or alike in a mirror, share one place in the picture.
        looks, shown, like = [], {}, []
        for i, (bone, side, axis, u, v, layer, a, b, w, h) in enumerate(quads):
            cells, look = self.cells[bone], np.zeros((w, h, 4))
            for s in range(w):
                for t in range(h):
                    c = [0, 0, 0]
                    c[axis], c[u], c[v] = layer, a + s, b + t
                    colour, shine = self.paints.at(cells[tuple(c)], [p - q for p, q in zip(c, self.frames.get(bone, (0, 0, 0)))], side)
                    look[s, t, :3] = np.clip(colour * (self.shade(c, side, u, v, cells if bone in self.frames else None) if shine > 0 else 1), 0, 1)
                    look[s, t, 3] = shine
            looks.append(look)
            same, other = (w, h, np.round(look, 6).tobytes()), (w, h, np.round(look[::-1], 6).tobytes())
            if same in shown:
                like.append((shown[same], False))
            elif other in shown:
                like.append((shown[other], True))
            else:
                shown[same] = i
                like.append((i, False))
        texels = sum(looks[i].shape[0] * looks[i].shape[1] for i in shown.values())
        # Shelves, the tallest first; lying rectangles are stood up.
        order = sorted(shown.values(), key=lambda i: (-min(quads[i][8:10]), -max(quads[i][8:10])))
        x = y = shelf = 0
        places, full = {}, np.zeros((size, size), int)
        for i in order:
            w, h = quads[i][8:10]
            turned = h > w
            if turned:
                w, h = h, w
            if self.sparing:
                # Small ones fill the holes between large ones.
                x, y = self.hole(full, w, h) or (0, size)
                full[y:y + h, x:x + w] = 1
                shelf = 0
            elif x + w > size:
                x, y, shelf = 0, y + shelf, 0
            shelf = max(shelf, h)
            assert y + h <= size, f"{self.name}: the picture of {size} is too small for {texels} texels, {2 * len(quads)} triangles, { {bone: 2 * sum(q[0] == bone for q in quads) for bone in self.cells} }"
            places[i] = (x, y, turned)
            x += w
            look = looks[i].transpose(1, 0, 2) if turned else looks[i]
            picture[y:y + h, places[i][0]:x] = look.transpose(1, 0, 2)
        glow[..., :3] = np.where(picture[..., 3:] == 0, picture[..., :3], 0)
        self.used = full.mean() if self.sparing else (y + shelf) / size
        verts, faces, uvs, owners, index = [], [], [], [], {}
        for i, (bone, side, axis, u, v, layer, a, b, w, h) in enumerate(quads):
            n = SIDES[side]
            px, py, turned = places[like[i][0]]
            plane = layer + (1 if n[axis] > 0 else 0)
            corners = [(0, 0), (w, 0), (w, h), (0, h)]
            # Seen from outside the corners go round against the clock.
            e = [0, 0, 0], [0, 0, 0]
            e[0][u] = e[1][v] = 1
            if np.dot(np.cross(*e), n) < 0:
                corners.reverse()
            face = []
            for s, t in corners:
                p = [0, 0, 0]
                p[axis], p[u], p[v] = plane, a + s, b + t
                key = (bone, *p)
                if key not in index:
                    index[key] = len(verts)
                    verts.append(out(p))
                    owners.append(bone)
                face.append(index[key])
                if like[i][1]:
                    s = w - s
                q = (t, s) if turned else (s, t)
                uvs.append(((px + q[0]) / size, (py + q[1]) / size))
            faces.append(face)
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata(verts, [], faces)
        layer = mesh.uv_layers.new(name="UVMap")
        for i, uv in enumerate(uvs):
            layer.data[i].uv = uv
        mesh.update()
        thing = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(thing)
        for bone in dict.fromkeys(owners):
            if bones:
                thing.vertex_groups.new(name=bone).add([i for i, o in enumerate(owners) if o == bone], 1.0, "REPLACE")
        self.picture, self.glow, self.thing = picture, glow, thing
        self.triangles = 2 * len(faces)
        return thing

    def save(self, folder):
        """Writes both pictures and gives the thing a material that shows them here."""
        paths = []
        for data, tail in ((self.picture, ""), (self.glow, "_Emission")):
            name = f"T_{self.name}{tail}"
            image = bpy.data.images.new(name, self.size, self.size, alpha=True)
            image.alpha_mode = "CHANNEL_PACKED"
            image.pixels = data.astype(np.float32).ravel()
            image.filepath_raw = os.path.join(folder, name + ".png")
            image.file_format = "PNG"
            image.save()
            paths.append(image)
        look = bpy.data.materials.new(self.name)
        look.use_nodes = True
        nodes, links = look.node_tree.nodes, look.node_tree.links
        shader = nodes["Principled BSDF"]
        shader.inputs["Roughness"].default_value = 0.85
        for image, socket in zip(paths, ("Base Color", "Emission Color")):
            node = nodes.new("ShaderNodeTexImage")
            node.image, node.interpolation = image, "Closest"
            links.new(node.outputs["Color"], shader.inputs[socket])
        shader.inputs["Emission Strength"].default_value = 6.0
        self.thing.data.materials.append(look)

    def check(self, most, low, high):
        """Stops before anything wrong is exported."""
        mesh = self.thing.data
        mesh.calc_loop_triangles()
        count = len(mesh.loop_triangles)
        assert count <= most, f"{self.name}: {count} triangles"
        for v in mesh.vertices:
            for i in range(3):
                steps = v.co[i] / VOXEL
                assert abs(steps - round(steps)) < 1e-3, f"{self.name}: a corner off the grid, {v.co}"
                assert low[i] - 1e-4 <= v.co[i] <= high[i] + 1e-4, f"{self.name}: a corner outside, {v.co}"
        for p in mesh.polygons:
            assert not p.use_smooth
            # One texel is one voxel, on every side.
            area = p.area / VOXEL ** 2
            points = [mesh.uv_layers[0].data[i].uv * self.size for i in p.loop_indices]
            wide = (points[1] - points[0]).length * (points[2] - points[1]).length
            assert abs(area - wide) < 0.01, f"{self.name}: {wide} texels on {area} voxels"
        if self.thing.vertex_groups:
            for v in mesh.vertices:
                assert len(v.groups) == 1 and abs(v.groups[0].weight - 1) < 1e-6, f"{self.name}: a corner with {len(v.groups)} bones"
        return count


class Rig:
    """Bones that all rest in the same frame. Places in voxels."""

    def __init__(self, name, bones):
        self.bones = {bone: (Vector(at), parent) for bone, at, parent in bones}
        data = bpy.data.armatures.new(name)
        self.thing = bpy.data.objects.new(name, data)
        bpy.context.collection.objects.link(self.thing)
        bpy.context.view_layer.objects.active = self.thing
        bpy.ops.object.mode_set(mode="EDIT")
        for bone, (at, parent) in self.bones.items():
            made = data.edit_bones.new(bone)
            made.head = out(at)
            made.tail = out(at + Vector((0, 3, 0)))
            made.roll = 0
            if parent:
                made.parent = data.edit_bones[parent]
        bpy.ops.object.mode_set(mode="OBJECT")
        for bone in self.thing.pose.bones:
            bone.rotation_mode = "QUATERNION"
            axes = data.bones[bone.name].matrix_local.to_3x3()
            for i, wanted in enumerate(((1, 0, 0), (0, 0, 1), (0, -1, 0))):
                assert (axes.col[i] - Vector(wanted)).length < 1e-5, f"{bone.name} rests askew"

    def wear(self, model):
        model.thing.parent = self.thing
        model.thing.modifiers.new("Armature", "ARMATURE").object = self.thing

    def key(self, turns, places, frame):
        """Turns and places are those of the whole frame, not of the parent."""
        for bone, (_, parent) in self.bones.items():
            pose = self.thing.pose.bones[bone]
            own = turns.get(bone)
            above = turns[parent] if parent else Quaternion()
            if own is None:
                own = turns[bone] = above.copy()
            turn = above.inverted() @ own
            if pose.rotation_quaternion.dot(turn) < 0:
                turn.negate()
            pose.rotation_quaternion = turn
            pose.keyframe_insert("rotation_quaternion", frame=frame)
            pose.location = above.inverted() @ places.get(bone, Vector()) * VOXEL
            pose.keyframe_insert("location", frame=frame)


def turn(x=0.0, y=0.0, z=0.0):
    """Degrees: bows ahead, turns to the left, leans to the right."""
    return (Quaternion((0, 1, 0), math.radians(y)) @ Quaternion((1, 0, 0), math.radians(x)) @ Quaternion((0, 0, 1), math.radians(z)))


def frame_of(ahead, up):
    """The turn that brings Z to ahead and Y as near to up as can be."""
    z = Vector(ahead).normalized()
    y = Vector(up) - z * z.dot(Vector(up))
    if y.length < 1e-3:
        y = Vector((0, 1, 0)) - z * z.y if abs(z.y) < 0.9 else Vector((0, 0, -1)) - z * -z.z
    y.normalize()
    return Matrix((y.cross(z), y, z)).transposed().to_quaternion()


def limb(start, end, upper, lower, bend, face=1):
    """Two bones from start to end: both turns, and where the end comes. Hanging down is no turn; bend is where the joint goes,
    and face is 1 when the front of the limb looks there too, -1 when its back does."""
    way = end - start
    far = min(max(way.length, abs(upper - lower) + 0.5), (upper + lower) * 0.998)
    way = way.normalized() if way.length > 1e-4 else Vector((0, -1, 0))
    side = bend - way * way.dot(bend)
    side = side.normalized() if side.length > 1e-3 else Vector((0, 0, 1))
    along = (upper ** 2 - lower ** 2 + far ** 2) / (2 * far)
    joint = start + way * along + side * math.sqrt(max(0.0, upper ** 2 - along ** 2))
    end = start + way * far

    def hang(a, b):
        down = (b - a).normalized()
        ahead = side * face if abs(side.dot(down)) < 0.97 else way * -face
        return frame_of(ahead - down * ahead.dot(down), -down)
    return hang(start, joint), hang(joint, end), end
