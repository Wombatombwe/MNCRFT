"""Makes the parts of greenhouses: frames of steel and brass with panes of glass, their picture, and the small pictures for the bag.

blender -b --python-exit-code 1 -P tools/BlenderScripts/greenhouse.py -- [--draft=FOLDER]

Writes Resources/Greenhouse/<Part>.fbx, each with Frame and Glass, T_Greenhouse.png (the alpha of glass says how much of it is seen),
T_Greenhouse_Emission.png, Textures/greenhouse_items.png for Ui.cs (by the numbers of Pane) and previews.

Parts are written down here in the axes of the game: x, y up, z, in voxels of 1/32 m, the middle of the floor of the cell at 0. All are
made as if they stood at the side +x: walls stand there, roofs are low there and rise to -x. See Glazing.cs for how they are turned.
"""
import math
import os
import random
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import trees  # noqa: E402
import crops  # noqa: E402
from trees import DRAFT, PREVIEWS, ROOT, bpy, light, shoot
from tree_things import portrait, save
from crop_maker import Picture as CropPicture, grown, rgb

VOXEL, SIZE, PLACE, LIMIT = 1 / 32, 256, 32, 1500
ART = os.path.join(ROOT, "Glubina", "Assets", "_Project", "Art", "Models", "Resources", "Greenhouse")
SIDE, COLUMNS = 160, 8


# ------------------------------------------------------------------------------------------------- the picture
class Picture:
    def __init__(self):
        self.colour, self.glow, self.at = np.zeros((SIZE, SIZE, 4)), np.zeros((SIZE, SIZE, 3)), {}
        # Metal wears along its rows; drops of oil and rust gather at the rivets.
        self.place("steel", "23282d 2f363d 3c454d 4d5862", lambda x, y: 0.5 + 0.18 * (y % 8 == 0) - 0.25 * (y % 8 == 7), rust=0.05)
        self.place("plate", "20262b 2c343b 39434b 53606b", lambda x, y: 0.95 if (x % 16 in (3, 12) and y % 10 == 5) else 0.1 if x % 16 == 0 or y % 10 == 0 else 0.5, rust=0.08)
        self.place("brass", "5e3c14 8c5e1e b98532 e3b558", lambda x, y: 0.55 + 0.35 * (y % 8 == 1) - 0.35 * (y % 8 == 6), rust=0.03)
        self.place("rivet", "b98532 e3b558 ffe29a", lambda x, y: 0.7)
        self.place("ether", "d06a10 ff9a22 ffd060", lambda x, y: 0.6, glow=1.0)
        self.place("glass", "9fd0cf b4dfdb d6f2ec", lambda x, y: 0.95 if self.streak(x, y) else 0.35, alpha=lambda x, y: 0.5 if self.streak(x, y) else 0.3 if min(x, y, 31 - x, 31 - y) < 1 else 0.17)

    @staticmethod
    def streak(x, y):
        """Light on a pane: two slanting strokes, broken into steps."""
        return (x - y) % 32 in (6, 7, 8, 11) and 5 < (x + y) % 32 < 25

    def place(self, name, tones, drawn, alpha=None, glow=0.0, rust=0.0):
        number = len(self.at)
        x0, y0 = number % (SIZE // PLACE) * PLACE, number // (SIZE // PLACE) * PLACE
        self.at[name] = (x0, y0)
        rng, tones = np.random.default_rng([127, number]), rgb(tones)
        for y in range(PLACE):
            for x in range(PLACE):
                tone = min(0.999, max(0, drawn(x, y) + (rng.random() - 0.5) * (0.1 if alpha else 0.35)))
                made = tones[int(tone * len(tones))]
                if rng.random() < rust:
                    made = np.array((0.42, 0.22, 0.10)) * (0.7 + 0.5 * rng.random())
                self.colour[y0 + y, x0 + x] = (*made, alpha(x, y) if alpha else 1)
                self.glow[y0 + y, x0 + x] = made * glow


# ------------------------------------------------------------------------------------------------- the shapes
class Shape:
    """Faces with corners on the grid, in the axes of the game."""

    def __init__(self, picture):
        self.picture, self.at, self.corners, self.faces, self.uvs, self.colours = picture, {}, [], [], [], []

    def face(self, points, name, out, shade=1.0):
        points = [np.array(p, float) for p in points]
        normal = np.cross(points[1] - points[0], points[2] - points[0])
        if np.dot(normal, out) < 0:
            points.reverse()
            normal = -normal
        normal /= np.linalg.norm(normal)
        # Pictures lie on a cell and go on in the next: along the two axes that a face shows most of.
        main = int(np.argmax(np.abs(normal) + (0, 0.01, 0)))
        across, up = ((2, 1), (0, 2), (0, 1))[main]
        x0, y0 = self.picture.at[name]
        where = np.array([(p[across], p[up]) for p in points]) + (16, 16 if up == 2 else 0)
        where -= np.floor((where.min(0) + 0.01) / PLACE) * PLACE
        found = []
        for p in points:
            # To the axes of Blender. That mirrors, so the order is turned around below.
            key = (-int(round(p[0])), -int(round(p[2])), int(round(p[1])))
            assert max(abs(a - b) for a, b in zip(key, (-p[0], -p[2], p[1]))) < 1e-4, f"{name}: a corner is off the grid {p}"
            if key not in self.at:
                self.at[key] = len(self.corners)
                self.corners.append(key)
            found.append(self.at[key])
        bright = (1.0 if normal[1] > 0.3 else 0.72 if normal[1] < -0.3 else 0.9) * shade
        for i in range(1, len(points) - 1):
            order = (0, i, i + 1)
            self.faces.append(tuple(found[k] for k in order))
            for k in order:
                u, v = np.clip(where[k], 0.04, PLACE - 0.04)
                self.uvs.append(((x0 + u) / SIZE, (y0 + v) / SIZE))
                self.colours.append((0.0, bright, 0.0))

    def box(self, x0, y0, z0, x1, y1, z1, name, skip="", shade=1.0):
        """skip: sides that nobody sees, such as 'x-' or 'y+z-'."""
        low, high = (x0, y0, z0), (x1, y1, z1)
        for axis in range(3):
            for sign, end in (("-", low), ("+", high)):
                if "xyz"[axis] + sign in skip:
                    continue
                a, b = [k for k in range(3) if k != axis]
                points = []
                for pa, pb in ((low, low), (high, low), (high, high), (low, high)):
                    p = [0, 0, 0]
                    p[axis], p[a], p[b] = end[axis], pa[a], pb[b]
                    points.append(p)
                out = [0, 0, 0]
                out[axis] = 1 if sign == "+" else -1
                self.face(points, name, out, shade)

    def prism(self, profile, z0, z1, name, skip="", shade=1.0):
        """A convex outline in x and y, drawn out along z."""
        middle = np.mean(profile, axis=0)
        for z, sign in ((z0, -1), (z1, 1)):
            if "z" + ("-" if sign < 0 else "+") not in skip:
                self.face([(x, y, z) for x, y in profile], name, (0, 0, sign), shade)
        for (ax, ay), (bx, by) in zip(profile, profile[1:] + profile[:1]):
            out = np.array((by - ay, ax - bx), float)
            if np.dot(out, np.array((ax, ay)) - middle) < 0:
                out = -out
            self.face([(ax, ay, z0), (bx, by, z0), (bx, by, z1), (ax, ay, z1)], name, (out[0], out[1], 0), shade)

    def rivet(self, x, y, z, way):
        """A stud of one voxel that sits on a face and looks along way."""
        axis = "xyz".index(way[0])
        low = [x, y, z]
        high = [x + 1, y + 1, z + 1]
        self.box(*low, *high, "rivet", skip=way[0] + ("-" if way[1] == "+" else "+"))
        return axis

    @property
    def triangles(self):
        return len(self.faces)


def turn(shape, part):
    """A part that has been made along +x, laid along +z: for corners."""
    class Turned:
        def box(self, x0, y0, z0, x1, y1, z1, name, skip="", shade=1.0):
            flip = str.maketrans("xz", "zx")
            shape.box(min(z0, z1), y0, x0, max(z0, z1), y1, x1, name, skip.translate(flip), shade)

        def face(self, points, name, out, shade=1.0):
            shape.face([(z, y, x) for x, y, z in points], name, (out[2], out[1], out[0]), shade)

        def rivet(self, x, y, z, way):
            shape.rivet(z, y, x, way.translate(str.maketrans("xz", "zx")))
    part(Turned())


def wall(frame, glass, sill, near=-16, far=16):
    """A pane from one end to another: thin bars between posts, brass at the joints."""
    low = 12 if sill else 0
    if sill:
        frame.box(9, 0, near, 16, 11, far, "plate", "y-")
        frame.box(8, 11, near, 16, 13, far, "brass")
        for z in range(-12, 13, 8):
            frame.rivet(8, 4, z, "x-")
        low = 13
    else:
        frame.box(10, 0, near, 15, 3, far, "steel", "y-")
        low = 3
    for z0, z1 in ((near, near + 3), (far - 3, far)):
        frame.box(11, low, z0, 15, 29, z1, "steel", "y-y+")
        for y in (low + 1, 27):
            frame.box(10, y, z0, 11, y + 1, z1, "brass", "x+")
            frame.box(15, y, z0, 16, y + 1, z1, "brass", "x-")
    frame.box(10, 29, near, 15, 32, far, "steel")
    for z in (-8, 7):
        for x, way in ((9, "x-"), (15, "x+")):
            frame.rivet(x, 30, z, way)
    middle = (low + 29) // 2
    frame.box(12, low, -1, 14, 29, 1, "brass", "y-y+")
    frame.box(12, middle, near + 3, 14, middle + 2, far - 3, "brass")
    frame.box(11, middle - 1, -2, 15, middle + 3, 2, "steel")
    glass.face([(13, low, near + 3), (13, low, far - 3), (13, 29, far - 3), (13, 29, near + 3)], "glass", (1, 0, 0))


def corner(frame, glass, sill):
    wall(frame, glass, sill, far=11)
    turn(frame, lambda along: turn(glass, lambda clear: wall(along, clear, sill, far=11)))
    frame.box(11, 0, 11, 16, 32, 16, "steel")
    for y in (1, 15, 29):
        frame.box(10, y, 10, 16, y + 2, 16, "brass")


def slope(x, up=0):
    """Height of a roof at x."""
    return 16 - x + up


def rafter(frame, x0, x1, z0, z1, name, up=0, thick=3):
    """A bar along the slope, from x0 down by the eaves to x1."""
    frame.prism([(x0, slope(x0, up)), (x1, slope(x1, up)), (x1, slope(x1, up + thick)), (x0, slope(x0, up + thick))], z0, z1, name)


def roof(frame, glass):
    for z0, z1 in ((-16, -13), (13, 16)):
        rafter(frame, 16, -16, z0, z1, "steel")
    rafter(frame, 16, -16, -1, 1, "brass", 1, 2)
    for x in (16, 1, -13):
        for z0, z1 in ((-13, -1), (1, 13)):
            rafter(frame, x, x - 3, z0, z1, "steel" if x != 1 else "brass", 0 if x != 1 else 1, 3 if x != 1 else 2)
    for x in (12, -12):
        for z in (-15, 14):
            frame.box(x - 1, slope(x, 3), z, x, slope(x, 5), z + 1, "rivet", "y-")
    for z0, z1 in ((-13, -1), (1, 13)):
        pane(glass, 13, -13, z0, z1)


def pane(glass, x0, x1, z0, z1):
    glass.face([(x0, slope(x0, 2), z0), (x1, slope(x1, 2), z0), (x1, slope(x1, 2), z1), (x0, slope(x0, 2), z1)], "glass", (1, 1, 0))


def gable(frame, glass):
    """The three corners under the end of a roof, at the side +z."""
    frame.box(-16, 0, 11, 13, 3, 15, "steel")
    frame.box(-16, 3, 11, -13, 29, 15, "steel", "y-")
    frame.box(-1, 3, 12, 1, 15, 14, "brass", "y-")
    frame.box(-13, 14, 12, 1, 16, 14, "brass")
    glass.face([(13, 3, 13), (-13, 3, 13), (-13, 29, 13)], "glass", (0, 0, 1))


def ridge(frame, glass):
    for z0, z1 in ((-16, -13), (13, 16), (-1, 1)):
        brass = z0 == -1
        up, thick = (1, 2) if brass else (0, 3)
        for s in (1, -1):
            frame.prism([(16 * s, up), (0, 16 + up), (0, 16 + up + thick), (16 * s, up + thick)], z0, z1, "brass" if brass else "steel")
    for s in (1, -1):
        for z0, z1 in ((-13, -1), (1, 13)):
            frame.prism([(16 * s, 0), (13 * s, 3), (13 * s, 6), (16 * s, 3)], z0, z1, "steel")
            glass.face([(13 * s, 5, z0), (2 * s, 16, z0), (2 * s, 16, z1), (13 * s, 5, z1)], "glass", (s, 1, 0))
    # The cap, and ether that burns in it by day and by night.
    frame.box(-3, 17, -16, 3, 20, 16, "brass")
    frame.box(-1, 20, -16, 1, 21, 16, "steel", "y-")
    frame.box(-2, 20, -2, 2, 23, 2, "ether", "y-")
    for z in (-3, 2):
        frame.box(-3, 20, z, 3, 24, z + 1, "steel", "y-")


def ridge_gable(frame, glass):
    frame.box(-13, 0, 11, 13, 3, 15, "steel")
    frame.box(-1, 3, 12, 1, 16, 14, "brass", "y-")
    glass.face([(13, 3, 13), (-13, 3, 13), (0, 16, 13)], "glass", (0, 0, 1))


def flat(frame, glass):
    for z0, z1 in ((-16, -13), (13, 16)):
        frame.box(-16, 0, z0, 16, 4, z1, "steel")
    for x0, x1 in ((-16, -13), (13, 16)):
        frame.box(x0, 0, -13, x1, 4, 13, "steel", "z-z+")
    frame.box(-1, 1, -13, 1, 3, 13, "brass", "z-z+")
    for x0, x1 in ((-13, -1), (1, 13)):
        frame.box(x0, 1, -1, x1, 3, 1, "brass", "x-x+")
    frame.box(-3, 0, -3, 3, 4, 3, "steel")
    for x in (-15, 14):
        for z in (-15, 14):
            frame.rivet(x, 4, z, "y+")
    glass.face([(-13, 2, -13), (13, 2, -13), (13, 2, 13), (-13, 2, 13)], "glass", (0, 1, 0))


def vent_frame(frame, glass):
    for z0, z1 in ((-16, -13), (13, 16)):
        rafter(frame, 16, -16, z0, z1, "steel")
    for x in (16, -13):
        rafter(frame, x, x - 3, -13, 13, "steel")
    # The hinge.
    frame.box(-14, 32, -10, -12, 34, 10, "brass")


def vent_leaf(frame, glass):
    for z0, z1 in ((-12, -10), (10, 12)):
        rafter(frame, 12, -12, z0, z1, "brass", 1, 3)
    for x in (12, 1, -10):
        rafter(frame, x, x - 2, -10, 10, "brass", 1, 3)
    frame.box(8, slope(8, 4), -2, 10, slope(8, 6), 2, "steel", "y-")
    pane(glass, 10, -10, -10, 10)


def door_frame(frame, glass):
    for z0, z1 in ((-16, -14), (14, 16)):
        frame.box(10, 0, z0, 16, 62, z1, "steel", "y-")
        for y in (4, 30, 56):
            frame.box(9, y, z0, 16, y + 2, z1, "brass", "x+")
    frame.box(10, 62, -16, 16, 64, 16, "steel")
    frame.box(9, 59, -3, 10, 64, 3, "brass", "x+")
    frame.box(8, 60, -2, 9, 63, 2, "ether", "x+")


def door_leaf(frame, glass):
    for z0, z1 in ((-14, -11), (11, 14)):
        frame.box(12, 1, z0, 15, 61, z1, "steel")
    for y0, y1 in ((1, 4), (18, 21), (58, 61)):
        frame.box(12, y0, -11, 15, y1, 11, "steel", "z-z+")
    frame.box(13, 4, -11, 14, 18, 11, "plate", "z-z+y-y+")
    for z in (-6, 5):
        frame.rivet(12, 11, z, "x-")
    frame.box(13, 21, -1, 14, 58, 1, "brass", "y-y+")
    for z0, z1 in ((-11, -1), (1, 11)):
        frame.box(13, 39, z0, 14, 41, z1, "brass", "z-z+")
        glass.face([(13, 21, z0), (13, 21, z1), (13, 58, z1), (13, 58, z0)], "glass", (1, 0, 0))
    for x0, x1 in ((10, 12), (15, 16)):
        frame.box(x0, 27, -13, x1, 33, -11, "brass")


PARTS = {
    "Wall": lambda f, g: wall(f, g, False), "Wall_Corner": lambda f, g: corner(f, g, False), "Sill": lambda f, g: wall(f, g, True), "Sill_Corner": lambda f, g: corner(f, g, True),
    "Door_Frame": door_frame, "Door_Leaf": door_leaf, "Roof": roof, "Roof_Gable": gable, "Ridge": ridge, "Ridge_Gable": ridge_gable, "Flat": flat, "Vent_Frame": vent_frame, "Vent_Leaf": vent_leaf}
# By the numbers of Pane: what lies in the bag, and from where it is seen.
ITEMS = {0: ("Wall",), 1: ("Sill",), 2: ("Door_Frame", "Door_Leaf"), 4: ("Roof",), 5: ("Ridge",), 6: ("Flat",), 7: ("Vent_Frame", "Vent_Leaf")}


def made(painted, name):
    frame, glass = Shape(painted), Shape(painted)
    PARTS[name](frame, glass)
    return frame, glass


def check(name, shapes):
    frame, glass = shapes
    assert 0 < frame.triangles + glass.triangles <= LIMIT, f"{name}: {frame.triangles + glass.triangles} triangles"
    corners = np.array(frame.corners + glass.corners)
    # Blender's x and y are the floor here.
    assert np.abs(corners[:, :2]).max() <= 16, f"{name}: leaves its cell sideways"
    assert corners[:, 2].min() >= 0 and corners[:, 2].max() <= (64 if name.startswith("Door") else 38), f"{name}: leaves its cell in height"
    if name in ("Wall", "Sill", "Door_Frame"):
        # What the walls of Glazing.cs stop: the last three sixteenths, and a little before.
        assert -corners[:, 0].max() >= 6, f"{name}: does not stand at +x"
    for shape in shapes:
        for f in shape.faces:
            assert len(set(f)) == 3, f"{name}: a face without area"


def write(name, shapes, look):
    bpy.ops.object.select_all(action="DESELECT")
    parts = [crops.thing(shape, title, look) for shape, title in zip(shapes, ("Frame", "Glass")) if shape.faces]
    for one in parts:
        one.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(ART, name + ".fbx"), use_selection=True, object_types={"MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z",
                             axis_up="Y", add_leaf_bones=False, mesh_smooth_type="FACE", colors_type="LINEAR", bake_anim=False, path_mode="STRIP")
    for one in parts:
        bpy.data.objects.remove(one)


def stand(parts, look, cell, side, lift=0.0):
    """Puts a part where the game would: cell and side in the axes of the game."""
    angle = {0: 0, 1: 180, 2: -90, 3: 90}[side]
    for shape in parts:
        if not shape.faces:
            continue
        one = crops.thing(shape, "Shown", look)
        # Seen from above Blender turns the other way than the game, and the floor is mirrored twice.
        one.rotation_euler = (0, 0, -math.radians(angle))
        one.location = (-cell[0], -cell[2], cell[1] + lift)


def house(shapes, look, wide=5, deep=6):
    """Walls, a door, a roof with a vent and a ridge; the same rules as in Glazing.cs."""
    after = {0: 2, 2: 1, 1: 3, 3: 0}
    half = wide // 2
    for y in range(2):
        for z in range(deep):
            for x, side in ((0, 1), (wide - 1, 0)):
                if z in (0, deep - 1):
                    other = 3 if z == 0 else 2
                    stand(shapes["Wall_Corner" if y else "Sill_Corner"], look, (x, y, z), side if after[side] == other else other)
                else:
                    stand(shapes["Wall" if y else "Sill"], look, (x, y, z), side)
        for x in range(1, wide - 1):
            for z, side in ((0, 3), (deep - 1, 2)):
                if z == 0 and x == half:
                    continue
                stand(shapes["Wall" if y else "Sill"], look, (x, y, z), side)
    for part in ("Door_Frame", "Door_Leaf"):
        stand(shapes[part], look, (half, 0, 0), 3)
    for i in range(half):
        y = 2 + i
        for z in range(deep):
            for x, side in ((i, 1), (wide - 1 - i, 0)):
                if side == 1 and i == 1 and z in (1, 2):
                    stand(shapes["Vent_Frame"], look, (x, y, z), side)
                    stand(shapes["Vent_Leaf"], look, (x, y, z), side)
                else:
                    stand(shapes["Roof"], look, (x, y, z), side)
        for z, end in ((0, 3), (deep - 1, 2)):
            # The gable is made for the end that comes after the side; the other one is its mirror.
            for x, side in ((i, 1), (wide - 1 - i, 0)):
                stand(shapes["Roof_Gable" if after[side] == end else "Roof_Gable_Mirrored"], look, (x, y, z), side)
            for x in range(i + 1, wide - 1 - i):
                stand(shapes["Wall"], look, (x, y, z), end)
    for z in range(deep):
        stand(shapes["Ridge"], look, (half, 2 + half, z), 0)
    stand(shapes["Ridge_Gable"], look, (half, 2 + half, deep - 1), 0)
    stand(shapes["Ridge_Gable"], look, (half, 2 + half, 0), 1)


def mirrored(frame, glass):
    """The gable at the side -z."""
    class Mirror:
        def __init__(self, shape):
            self.shape = shape

        def box(self, x0, y0, z0, x1, y1, z1, name, skip="", shade=1.0):
            self.shape.box(x0, y0, -z1, x1, y1, -z0, name, skip.replace("z-", "?").replace("z+", "z-").replace("?", "z+"), shade)

        def face(self, points, name, out, shade=1.0):
            self.shape.face([(x, y, -z) for x, y, z in points], name, (out[0], out[1], -out[2]), shade)
    gable(Mirror(frame), Mirror(glass))


PARTS["Roof_Gable_Mirrored"] = mirrored


if __name__ == "__main__":
    for folder in (DRAFT,) if DRAFT else (ART, PREVIEWS):
        os.makedirs(folder, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    painted = Picture()
    look = crops.paint(painted, DRAFT or ART, "T_Greenhouse")
    shapes = {name: made(painted, name) for name in PARTS}
    for name, each in shapes.items():
        check(name, each)
        if not DRAFT:
            write(name, each, look)
    print({name: sum(s.triangles for s in each) for name, each in shapes.items()}, flush=True)
    trees.SAMPLES = 10
    light()
    bpy.data.objects["Ground"].location = (0, 0, -0.12)
    house(shapes, look)
    # What grows inside, painted as crops.py does it.
    plants = CropPicture()
    green = crops.paint(plants, "/tmp", "T_Crops")
    for x in range(1, 4):
        for z in range(1, 5):
            at = (-x, -z, 0)
            crops.field(at, True)
            one = crops.thing(grown("Wheat" if z == 4 else "Tomato" if x != 2 else "Carrot", 3, (x + z) % 3, plants), "Shown", green)
            one.location = at
    out = DRAFT or PREVIEWS
    shoot(os.path.join(out, "preview_greenhouse.png"), (4.6, 10.4, 4.6), (-2.1, -2.6, 1.75), (1280, 800), 44)
    shoot(os.path.join(out, "preview_greenhouse_inside.png"), (-2.0, -0.35, 1.75), (-2.0, -5.0, 1.5), (1280, 720), 20)
    for one in [o for o in bpy.data.objects if o.name.startswith(("Field", "Shown", "Ground"))]:
        bpy.data.objects.remove(one)
    bpy.context.scene.cycles.samples = 32
    sheet = np.zeros((SIDE, COLUMNS * SIDE, 4), np.float32)
    for number, names in ITEMS.items():
        corners = []
        for name in names:
            stand(shapes[name], look, (0, 0, 0), 0)
            corners += [c for shape in shapes[name] for c in shape.corners]
        path = f"/tmp/greenhouse_item_{number}.png"
        # Walls are seen from inside, where the sill is; roofs from outside.
        portrait({"corners": corners}, path, (0.9 if number < 4 else -0.9, -0.75, 0.5))
        pixels = np.array(bpy.data.images.load(path, check_existing=False).pixels[:], np.float32).reshape(SIDE, SIDE, 4)
        sheet[:, number * SIDE:(number + 1) * SIDE] = pixels
        for one in [o for o in bpy.data.objects if o.name.startswith("Shown")]:
            bpy.data.objects.remove(one)
    save(sheet, os.path.join(DRAFT or os.path.join(ROOT, "Glubina", "Assets", "Game", "Resources", "Textures"), "greenhouse_items.png"))
    save(sheet, os.path.join(out, "preview_greenhouse_items.png"))
