"""Building blocks made only of boxes on the 1/16 m grid, one texel to a cell (16 texels to a metre),
or two by two (32) for a block that asks for fine=2; the shape stays on the grid of 1/16 m.

A block is a cube of 16x16x16 cells. Boxes fill or carve cells; sides nobody can see are left out, the rest is joined
into as few rectangles as possible and unwrapped texel by texel, without overlaps. Only what builds and exports the
models needs Blender 4.x; without it the cells and their colours can still be used, see cube_blocks_to_game.py.
"""
import math
from collections import deque
from pathlib import Path

import numpy as np

try:
    import bpy
except ImportError:
    bpy = None

N = 16
UNIT = 1.0 / N
EMPTY = 0
# Of a block with four looks: how much the number of the look grows along x, y and up, as in Mesher.VariantAt of the game.
LOOKS_BESIDE = (1, 3, 2)
# Outward normal, then the axes that go right and up in the picture of that side.
SIDES = [((1, 0, 0), 1, 2), ((-1, 0, 0), 1, 2), ((0, 1, 0), 0, 2), ((0, -1, 0), 0, 2), ((0, 0, 1), 0, 1), ((0, 0, -1), 0, 1)]
NEXT = [((1, 0, 0)), ((-1, 0, 0)), ((0, 1, 0)), ((0, -1, 0)), ((0, 0, 1)), ((0, 0, -1))]


def rgb(colour):
    return [int(colour[k:k + 2], 16) for k in (0, 2, 4)]


class Stuff:
    """What cells are made of: shades from dark to light, how much they change from patch to patch, how much from one cell to
    the next, how the grain runs, whether it glows. Between two of the shades lie FINE - 1 more, so that nothing jumps."""
    FINE = 3

    def __init__(self, shades, patchy=0.5, rough=0.15, grain=None, glows=False, detail=None):
        """detail(rng, side): what is drawn on fine blocks, 32x32 changes of the tone, right and up."""
        given = np.array([rgb(s) for s in shades.split()], float)
        fine = np.linspace(0, len(given) - 1, (len(given) - 1) * self.FINE + 1)
        self.shades = np.stack([np.interp(fine, range(len(given)), given[:, k]) for k in range(3)], 1).round().astype(np.uint8)
        self.patchy, self.rough, self.grain, self.glows = patchy, rough, grain, glows
        self.detail = detail


def patches(own, shared, apart=4, cells=N):
    """Soft patches, -1 to 1, a value to each cell. On the edges of the block they are the same for the same number shared, so
    they go on from one look of a block into another; own is what makes this look differ inside."""
    many = cells // apart
    knots, edge = (np.random.default_rng([n, 5]).uniform(-1, 1, (many,) * 3) for n in (own, shared))
    knots[0], knots[:, 0], knots[:, :, 0] = edge[0], edge[:, 0], edge[:, :, 0]
    for axis in range(3):
        at = (np.arange(cells) + 0.5) / apart
        low, part = at.astype(int), at % 1
        part = (part * part * (3 - 2 * part)).reshape([-1 if k == axis else 1 for k in range(3)])
        knots = np.take(knots, low, axis) * (1 - part) + np.take(knots, (low + 1) % many, axis) * part
    return np.clip(knots * 1.5, -1, 1)


class VoxelBlock:
    """One building block. Its origin is the corner (0, 0, 0) and it never leaves its cubic metre."""

    def __init__(self, name, stuffs, seed, look=0, fine=1, cells=N, crisp=False):
        """cells: to a metre, 16 or 32. crisp: painted as fine blocks are, though a texel is a whole cell."""
        self.name, self.n, self.unit, self.crisp = name, cells, 1.0 / cells, crisp or fine > 1
        self.names = [None, *stuffs]
        self.stuffs = [None, *stuffs.values()]
        self.rng = np.random.default_rng([seed, look])
        self.patches = patches(seed * 100 + look, seed, cells=cells)
        self.seed, self.look, self.fine, self.details = seed, look, fine, {}
        # Tones of a side that do not belong to its cells, for a cell on an edge is seen from two sides.
        self.side_tones = {}
        self.cells = np.zeros((self.n, self.n, self.n), int)
        self.tone = np.zeros((self.n, self.n, self.n))
        self.part = np.zeros((self.n, self.n, self.n), int)
        self.parts = 0

    # ---- Building
    def box(self, lo, hi, stuff, tone=0.0):
        """Fills the cells from lo up to, not including, hi. stuff None carves them out."""
        lo, hi = np.maximum(lo, 0), np.minimum(hi, self.n)
        where = tuple(slice(int(a), int(b)) for a, b in zip(lo, hi))
        self.parts += 1
        self.cells[where] = self.names.index(stuff)
        self.tone[where] = tone
        self.part[where] = self.parts

    def dot(self, cell, stuff, tone=0.0):
        """One cell; places beyond the edge come in again on the other side, as the next block does."""
        cell = tuple(int(c) % self.n for c in cell)
        self.box(cell, tuple(c + 1 for c in cell), stuff, tone)

    def on(self, side, u0, v0, u1, v1, d0, d1, stuff, tone=0.0):
        """A box on a side: u to the right, v up, d into the block, all in cells."""
        normal, right, up = SIDES[side]
        axis = [k for k in range(3) if normal[k]][0]
        lo, hi = [0] * 3, [0] * 3
        mirrored = side in (1, 2)
        lo[right], hi[right] = (self.n - u1, self.n - u0) if mirrored else (u0, u1)
        lo[up], hi[up] = v0, v1
        lo[axis], hi[axis] = (self.n - d1, self.n - d0) if normal[axis] > 0 else (d0, d1)
        self.box(lo, hi, stuff, tone)

    def disc(self, side, u, v, r, d0, d1, stuff, tone=0.0):
        """A round plate, made of one box to a row. u and v are its middle."""
        for row in range(int(v - r), int(v + r)):
            half = math.sqrt(max(r * r - (row + 0.5 - v) ** 2, 0))
            wide = round(half)
            if wide:
                self.on(side, int(u - wide), row, int(u + wide), row + 1, d0, d1, stuff, tone)

    def rubble(self, places, variant, stuff, joint, cracked=0.75, sunk=0.0, tones=(-0.6, 0.6)):
        """Natural rock: lumps of any shape that go on in the blocks around. Only some of the seams between them are cracks, the
        share being cracked; at the others one lump just runs into the next. places: the middles of the lumps, in cells, for
        each of the looks, which stand beside each other as LOOKS_BESIDE tells. Of the
        lumps that end within a side the share sunk lies a step deeper there; one that goes on in the next block must not, or the
        joint between the two would open into a straight groove."""
        many = len(places)
        ends, own = [], []
        for x, y, z in np.ndindex(3, 3, 3):
            look = (variant + sum((c - 1) * s for c, s in zip((x, y, z), LOOKS_BESIDE))) % many
            for k, at in enumerate(places[look]):
                ends.append(np.add(at, [(c - 1) * self.n for c in (x, y, z)]))
                own.append(look * 100 + k)
        ends, own = np.array(ends, float), np.array(own)
        grid = np.stack(np.meshgrid(*[np.arange(self.n + 1)] * 3, indexing="ij"), -1)
        near = np.stack([own[((plane[..., None, :] - ends) ** 2).sum(-1).argmin(-1)] for plane in grid])
        for at in np.ndindex(self.n, self.n, self.n):
            lump, crack = int(near[at]), False
            # On the outside a crack is a line in the side: a seam that lies flat under it must not peel it off, nor darken what a sunken lump lays bare.
            flat = [k for k in range(3) if at[k] in (0, 1, self.n - 2, self.n - 1)]
            for axis in range(3):
                if axis in flat:
                    continue
                to = list(at)
                to[axis] += 1
                other = int(near[tuple(to)])
                crack |= other != lump and np.random.default_rng([min(lump, other), max(lump, other), 3]).random() < cracked
            shell = 0 in at or self.n - 1 in at
            if crack:
                self.cells[at] = EMPTY if shell else self.names.index(joint)
                self.part[at] = 0
            else:
                tone = np.random.default_rng([lump, 4]).uniform(*tones)
                self.cells[at], self.tone[at], self.part[at] = self.names.index(stuff), tone, lump + 1
        for side, (normal, right, up) in enumerate(SIDES):
            axis = [k for k in range(3) if normal[k]][0]
            where = [slice(0, self.n)] * 3
            where[axis] = self.n - 1 if normal[axis] > 0 else 0
            where = tuple(where)
            face = near[:self.n, :self.n, :self.n][where]
            on_edge = {*face[0], *face[-1], *face[:, 0], *face[:, -1]}
            for lump in {*face.ravel()} - on_edge:
                if np.random.default_rng([int(lump), side, 6]).random() < sunk:
                    self.cells[where] = np.where(face == lump, EMPTY, self.cells[where])
        self.parts = 1000

    def shell(self, empty):
        """The outermost cells, either the empty or the filled ones."""
        return [at for at in np.ndindex(self.n, self.n, self.n) if (0 in at or self.n - 1 in at) and (self.cells[at] == EMPTY) == empty]

    # ---- Joints between blocks
    def leak(self):
        """A way for light through a wall of these blocks, or None. Tried along all three axes."""
        for axis in range(3):
            reps = [3, 3, 3]
            reps[axis] = 1
            wall = np.tile(self.cells != EMPTY, reps)
            start = [tuple(c) for c in np.argwhere(~wall) if c[axis] == 0]
            back, queue = dict.fromkeys(start), deque(start)
            while queue:
                at = queue.popleft()
                if at[axis] == self.n - 1:
                    way = []
                    while at is not None:
                        way.append(tuple(c % self.n for c in at))
                        at = back[at]
                    return axis, way
                for step in NEXT:
                    to = tuple(a + s for a, s in zip(at, step))
                    if all(0 <= c < m for c, m in zip(to, wall.shape)) and not wall[to] and to not in back:
                        back[to] = at
                        queue.append(to)
        return None

    def seal(self, stuff):
        """Fills single cells of the joints until no light comes through a wall. Returns how many it took."""
        filled = 0
        while (found := self.leak()) is not None:
            axis, way = found
            self.dot(min(way, key=lambda at: abs(at[axis] - self.n / 2 + 0.5)), stuff, -0.5)
            filled += 1
        return filled

    # ---- Colour
    def colour(self, at, side, texel=(0, 0)):
        """A texel on one side of a cell: the light comes from above, joints and corners lie in shadow. texel: which, right and up."""
        if self.crisp:
            return self.fine_colour(at, side, texel)
        normal, right, up = SIDES[side]
        stuff, own = self.stuffs[self.cells[at]], self.part[at]
        axis = [k for k in range(3) if normal[k]][0]
        rng = np.random.default_rng([*at, side, 7])
        grain = (1 if axis == 0 else 0) if stuff.grain == "round" else stuff.grain
        if grain is not None and axis != grain:
            # Fibres: long lines along the grain, with a break here and there.
            across = [k for k in range(3) if k not in (grain, axis)][0]
            line = np.random.default_rng([int(at[across]), int(at[axis]), side, (int(at[grain]) + 5 * int(at[across])) % self.n // 8, int(own)])
            tone = (line.random() - 0.5) * 2 * stuff.patchy + (rng.random() - 0.5) * 2 * stuff.rough
        elif grain is not None:
            # The end of a board shows its rings.
            tone = (0.35 if (at[right] + 2 * at[up]) % 4 < 2 else -0.25) + (rng.random() - 0.5) * 2 * stuff.rough
        else:
            tone = self.patches[at] * stuff.patchy + (rng.random() - 0.5) * 2 * stuff.rough
        tone += self.tone[at]

        def around(da, db, out=0):
            to = list(at)
            to[right] += da
            to[up] += db
            to[axis] += normal[axis] * out
            beyond = out and not 0 <= to[axis] < self.n
            to = tuple(c % self.n for c in to)
            return EMPTY if beyond else self.cells[to], self.part[to]

        if not stuff.glows:
            for da, db, lift in ((0, 1, 0.55), (-1, 0, 0.25), (0, -1, -0.55), (1, 0, -0.25)):
                cell, part = around(da, db)
                if cell == EMPTY or (part != own and own):
                    tone += lift
                if around(da, db, 1)[0] != EMPTY:
                    tone -= 0.45
            # What lies deeper gets less light.
            deep = at[axis] if normal[axis] < 0 else self.n - 1 - at[axis]
            tone -= 0.5 * min(deep, 2)
        level = int(np.clip(round((len(stuff.shades) - 1) / 2 + tone * stuff.FINE), 0, len(stuff.shades) - 1))
        return stuff.shades[level], stuff.glows

    def fine_colour(self, at, side, texel):
        """As colour, for texels of half a cell: edges are lines of one texel, and the stuff has drawings of its own."""
        normal, right, up = SIDES[side]
        axis = [k for k in range(3) if normal[k]][0]
        kind, own = int(self.cells[at]), self.part[at]
        stuff = self.stuffs[kind]
        u, v = at[right] * self.fine + texel[0], at[up] * self.fine + texel[1]
        tone = self.patches[at] * stuff.patchy + self.tone[at]
        if side in self.side_tones:
            tone += self.side_tones[side][u, v]
        tone += (np.random.default_rng([u, v, at[axis], side, 7]).random() - 0.5) * 2 * stuff.rough
        if stuff.detail:
            if (kind, side) not in self.details:
                self.details[kind, side] = stuff.detail(np.random.default_rng([self.seed, self.look, kind, side]), side)
            tone += self.details[kind, side][u, v]

        def beside(da, db, out=0):
            to = list(at)
            to[right] += da
            to[up] += db
            to[axis] += normal[axis] * out
            if out and not 0 <= to[axis] < self.n:
                return EMPTY, 0
            to = tuple(c % self.n for c in to)
            return self.cells[to], self.part[to]

        for da, db, lift in ((0, 1, 1.1), (-1, 0, 0.55), (0, -1, -1.1), (1, 0, -0.55)):
            at_edge = texel[0] == (da > 0) * (self.fine - 1) if da else texel[1] == (db > 0) * (self.fine - 1)
            cell, part = beside(da, db)
            if at_edge and cell == EMPTY:
                tone += lift
            elif at_edge and part != own and own:
                tone += lift * 0.6
            if beside(da, db, 1)[0] != EMPTY:
                tone -= 1.0 if at_edge else 0.4
        deep = at[axis] if normal[axis] < 0 else self.n - 1 - at[axis]
        tone -= 0.6 * min(deep, 2)
        level = int(np.clip(round((len(stuff.shades) - 1) / 2 + tone * stuff.FINE), 0, len(stuff.shades) - 1))
        return stuff.shades[level], stuff.glows

    # ---- Mesh
    def rectangles(self, key=None):
        """What can be seen, as (side, layer, u, v, wide, high). Only cells with the same key(cell, side) are joined."""
        found = []
        for side, (normal, right, up) in enumerate(SIDES):
            axis = [k for k in range(3) if normal[k]][0]
            for layer in range(self.n):
                at = [slice(None)] * 3
                at[axis] = layer
                here = self.cells[tuple(at)] != EMPTY
                ahead = layer + normal[axis]
                if 0 <= ahead < self.n:
                    at[axis] = ahead
                    here = here & (self.cells[tuple(at)] == EMPTY)
                kinds = {}
                left = np.zeros((self.n, self.n), int)
                for u, v in np.argwhere(here):
                    cell = [0] * 3
                    cell[axis], cell[right], cell[up] = layer, int(u), int(v)
                    left[u, v] = kinds.setdefault(key(tuple(cell), side) if key else 0, len(kinds) + 1)
                ways = [self.covered(left)]
                if self.n > N:
                    # Finer cells make more triangles: the side is also cut upright and largest first, and the fewest pieces win.
                    ways += [[(u, v, w, h) for v, u, h, w in self.covered(left.T)], self.covered_largest_first(left)]
                found += [(side, layer, *r) for r in min(ways, key=len)]
        return found

    @staticmethod
    def covered(left):
        """Cuts cells of the same number into rectangles (u, v, wide, high), row by row. 0 is no cell."""
        left, found = left.copy(), []
        for v in range(left.shape[1]):
            for u in range(left.shape[0]):
                if not left[u, v]:
                    continue
                wide = 1
                kind = left[u, v]
                while u + wide < left.shape[0] and left[u + wide, v] == kind:
                    wide += 1
                high = 1
                while v + high < left.shape[1] and (left[u:u + wide, v + high] == kind).all():
                    high += 1
                left[u:u + wide, v:v + high] = 0
                found.append((u, v, wide, high))
        return found

    @staticmethod
    def covered_largest_first(left):
        """As covered, but always takes the largest rectangle that is left."""
        left, found = left.copy(), []
        while left.any():
            best = (0,)
            for u, v in np.argwhere(left):
                most, high = left.shape[1], 0
                for wide in range(1, left.shape[0] - u + 1):
                    if left[u + wide - 1, v] != left[u, v]:
                        break
                    column = left[u + wide - 1, v:v + most] == left[u, v]
                    most = high = len(column) if column.all() else int(column.argmin())
                    best = max(best, (wide * high, u, v, wide, high))
            _, u, v, wide, high = best
            left[u:u + wide, v:v + high] = 0
            found.append((u, v, wide, high))
        return found

    @staticmethod
    def packed(rects, fine=1):
        """A place in the picture for each rectangle, with a rim of one texel round it."""
        order = sorted(range(len(rects)), key=lambda k: (-rects[k][5], -rects[k][4]))
        for wide, high in ((64, 64), (128, 64), (128, 128), (256, 128), (256, 256), (512, 256)):
            places, x, y, row = {}, 0, 0, 0
            for k in order:
                w, h = rects[k][4] * fine + 2, rects[k][5] * fine + 2
                if x + w > wide:
                    x, y, row = 0, y + row, 0
                if y + h > high:
                    break
                places[k] = (x + 1, y + 1)
                x, row = x + w, max(row, h)
            else:
                return wide, high, places
        raise ValueError("the picture is too small")

    def build(self, folder, below=True):
        """Writes the pictures and returns the Blender object. below: with the sides that look down from the very bottom."""
        folder = Path(folder)
        folder.mkdir(parents=True, exist_ok=True)
        rects = [r for r in self.rectangles() if below or r[:2] != (5, 0)]
        wide, high, places = self.packed(rects, self.fine)
        paint = np.zeros((high, wide, 4), np.uint8)
        paint[..., 3] = 255
        glow = paint.copy()
        verts, faces, uvs = [], [], []
        for k, (side, layer, u, v, w, h) in enumerate(rects):
            normal, right, up = SIDES[side]
            axis = [a for a in range(3) if normal[a]][0]
            x, y = places[k]
            f = self.fine
            for i in range(-1, w * f + 1):
                for j in range(-1, h * f + 1):
                    a, b = min(max(i, 0), w * f - 1), min(max(j, 0), h * f - 1)
                    at = [0] * 3
                    at[axis], at[right], at[up] = layer, u + a // f, v + b // f
                    colour, glows = self.colour(tuple(at), side, (a % f, b % f))
                    paint[y + j, x + i, :3] = colour
                    if glows:
                        glow[y + j, x + i, :3] = colour
            corners = []
            for a, b in ((0, 0), (w, 0), (w, h), (0, h)):
                p = [0.0] * 3
                p[axis], p[right], p[up] = (layer + (normal[axis] > 0)) * self.unit, (u + a) * self.unit, (v + b) * self.unit
                corners.append((tuple(p), ((x + a * f) / wide, (y + b * f) / high)))
            e1, e2 = (np.subtract(corners[n][0], corners[0][0]) for n in (1, 3))
            if np.dot(np.cross(e1, e2), normal) < 0:
                corners.reverse()
            faces.append(tuple(range(len(verts), len(verts) + 4)))
            verts += [c[0] for c in corners]
            uvs += [c[1] for c in corners]
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata(verts, [], faces)
        layer = mesh.uv_layers.new(name="UVMap")
        for loop, uv in zip(layer.data, uvs):
            loop.uv = uv
        mesh.polygons.foreach_set("use_smooth", [False] * len(faces))
        mesh.materials.append(self.material(folder, paint, glow))
        mesh.validate()
        made = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(made)
        return made

    def picture(self, path, pixels):
        """Row 0 of pixels is the bottom one, as Blender has it."""
        image = bpy.data.images.new(path.stem, pixels.shape[1], pixels.shape[0], alpha=False)
        image.pixels.foreach_set((pixels.astype(np.float32) / 255).ravel())
        image.filepath_raw, image.file_format = str(path), "PNG"
        image.save()
        return image

    def material(self, folder, paint, glow):
        """The picture unblurred, dull, without gloss."""
        made = bpy.data.materials.new(f"M_{self.name}")
        made.use_nodes = True
        nodes, links = made.node_tree.nodes, made.node_tree.links
        shader = nodes["Principled BSDF"]
        shader.inputs["Roughness"].default_value = 0.9
        shader.inputs["Specular IOR Level"].default_value = 0.0
        pictures = [("", paint, "Base Color")]
        if glow[..., :3].any():
            pictures.append(("_Emission", glow, "Emission Color"))
            shader.inputs["Emission Strength"].default_value = 1.0
        for ending, pixels, socket in pictures:
            node = nodes.new("ShaderNodeTexImage")
            node.image = self.picture(folder / f"T_{self.name}{ending}.png", pixels)
            node.interpolation = "Closest"
            links.new(node.outputs["Color"], shader.inputs[socket])
        return made


def clear_scene():
    """Empties the scene. One unit is one metre, 24 frames a second."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system, scene.unit_settings.scale_length = "METRIC", 1.0
    scene.render.fps = 24


def export(made, folder):
    """Writes <name>.fbx for Unity."""
    bpy.ops.object.select_all(action="DESELECT")
    made.select_set(True)
    bpy.context.view_layer.objects.active = made
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    path = Path(folder) / f"{made.name}.fbx"
    bpy.ops.export_scene.fbx(
        filepath=str(path), use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", bake_anim=True, use_mesh_modifiers=True, add_leaf_bones=False,
        mesh_smooth_type="FACE", path_mode="RELATIVE")
    return path
