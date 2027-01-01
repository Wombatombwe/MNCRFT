"""Animals and insects made of voxels: fur in overlapping steps, legs that stand on the ground by themselves, and the checks
and pictures that every creature needs. The voxels, colours and bones themselves are in voxel_character.py.

The frame is that of the creature: X to its left, Y up, Z ahead. Everything is told in voxels and degrees.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Quaternion, Vector

from skeleton_warrior import EASE, export, light, mix, shoot
from voxel_character import FPS, VOXEL, Model, Paints, Rig, limb, turn

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
DRAFT = "--draft" in sys.argv
ART = "/tmp/beasts" if DRAFT else os.path.join(ROOT, "Glubina", "Assets", "_Project", "Art", "Models", "Resources", "Characters")
PREVIEWS = "/tmp/beasts" if DRAFT else os.path.join(ROOT, "docs", "Previews")
SIDES = (("L", 1), ("R", -1))


# ------------------------------------------------------------------------------------------------- colours and fur
class Coat(Paints):
    """Takes a colour itself as well as the name of one: fur is mixed anew for each voxel. Left and right are alike, which
    saves half of the picture."""

    def rough(self, c, size):
        return super().rough((max(c[0], -1 - c[0]), *c[1:]), size)

    def at(self, name, c, side):
        c, side = (max(c[0], -1 - c[0]), *c[1:]), max(1, side)
        if isinstance(name, str):
            return super().at(name, c, side)
        grain = self.noise[c[0] % 64, c[1] % 64, (c[2] + 7 * side) % 64] - 0.5
        return np.array(name, float) * (1 + 0.12 * grain), 1.0


def blend(a, b, t):
    t = min(1.0, max(0.0, t))
    return tuple(x + (y - x) * t for x, y in zip(a, b))


def most(longest, heavy=False):
    """How many triangles a creature may have, by its longest side in metres. Broad ones of stone get more: they have twice the skin."""
    assert longest <= 10, "whoever is longer is put together from parts, each with a limit of its own"
    if heavy and 1.2 < longest < 3:
        return 7000
    return next(many for size, many in ((0.7, 1000), (1.2, 2000), (3, 4500), (5, 12000), (10, 25000)) if longest <= size)


def hewn(m, bones, wide=9, high=8, out=0.22, into=0.2, chips=0.3, tone=0.16, keep=None, wild=False):
    """Rough stones in the sides of smooth bodies: some stand out by a voxel, some lie deeper, corners are broken off, and dark
    joints are painted between them. Keep tells of places (by distance from the middle, height, depth) that stay as they are. Wild rock has
    broken joints that do not line up; else it was laid by masons."""
    def luck(*n):
        return math.sin(sum(v * k for v, k in zip(n, (12.9898, 78.233, 37.719, 9.131)))) * 43758.5453 % 1
    for number, bone in enumerate(bones):
        cells, out_there, gone, painted = m.cells[bone], {}, set(), {}
        for c, paint in cells.items():
            x, y, z = max(c[0], -1 - c[0]), c[1], c[2]
            if isinstance(paint, str) or keep and keep(x, y, z):
                continue
            sides = [n for n in ((1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1)) if (c[0] + n[0], y, z + n[2]) not in cells]
            if not sides:
                continue
            row, up = divmod(y + number * 3, high)
            across = {n: n[0] != 0 for n in sides}
            if len(set(across.values())) == 2 and luck(row, number, sides[0][2] + sides[-1][2], x // 6) < chips and 1 < up < 2 + high * 0.6:
                gone.add(c)
                continue
            n = sides[0]
            way = 0 if across[n] else n[2]
            column, along = divmod((z + 64 if across[n] else x) + (int(wide * luck(row, number, 5)) if wild else wide // 2 if row % 2 else 0), wide)
            chance = luck(row, column, way, number)
            if (up == 0 or along == 0) and not (wild and luck(row, column, way, up == 0, number) < 0.55):
                painted[c] = blend(paint, (0.03, 0.03, 0.04), 0.5)
                continue
            shade = (luck(column, row, number, way) - 0.5) * 2 * tone
            shade += 0.14 if up == high - 1 else 0.0
            painted[c] = blend(paint, (0.9, 0.88, 0.84) if shade > 0 else (0.03, 0.03, 0.04), abs(shade))
            if chance < out:
                beyond = (c[0] + n[0], y, z + n[2])
                if beyond not in cells and len(sides) == 1:
                    out_there[beyond] = painted[c]
            elif chance > 1 - into and (c[0] - n[0], y, z - n[2]) in cells and len(sides) == 1:
                gone.add(c)
        cells.update(painted)
        for c in gone:
            for n in ((1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1)):
                back = (c[0] + n[0], c[1], c[2] + n[2])
                if back in cells and back not in painted and not isinstance(cells[back], str):
                    cells[back] = blend(cells[c], (0.03, 0.03, 0.04), 0.2)
        for c in gone:
            del cells[c]
        for c, paint in out_there.items():
            m.put(bone, c, paint)


FAR_FROM = 2000


def from_afar(m, least=(4, 2, 1)):
    """The same body of voxels twice as large, for who is seen from far away. What shines is kept first, as it is seen furthest."""
    far = Model(m.name + "_Far", m.paints, max(64, m.size // 2))
    far.still, far.deep, far.loose, far.sparing, far.waste = m.still, (m.deep + 1) // 2, m.loose, True, 0.5
    far.frames = {bone: tuple(v // 2 for v in at) for bone, at in m.frames.items()}
    for bone, cells in m.cells.items():
        whole = {}
        for (x, y, z), paint in cells.items():
            bare = any((x + a, y + b, z + c) not in cells for a, b, c in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)))
            whole.setdefault((x // 2, y // 2, z // 2), []).append((paint, bare))
        # Thin bodies, such as wings, are kept though they fill less than half.
        made = {}
        for few in least:
            made = {c: paints for c, paints in whole.items() if len(paints) >= few}
            if len(made) * 8 > 0.6 * len(cells):
                break
        for c, paints in made.items():
            seen = [paint for paint, bare in paints if bare] or [paints[0][0]]
            shining = [p for p in seen if isinstance(p, str) and m.paints.at(p, c, 0)[1] == 0]
            seen = shining if len(shining) * 2 >= len(seen) else seen
            named = [p for p in seen if isinstance(p, str)]
            if len(named) * 2 >= len(seen):
                paint = max(set(named), key=lambda p: (named.count(p), p))
            else:
                plain = [p for p in seen if not isinstance(p, str)]
                paint = tuple(round(sum(v) / len(plain), 2) for v in zip(*plain))
            far.put(bone, c, paint)
    thing = far.build(bones=True)
    for v in thing.data.vertices:
        v.co *= 2
    thing.data.update()
    for v in thing.data.vertices:
        assert len(v.groups) == 1 and abs(v.groups[0].weight - 1) < 1e-6 and all(abs(k / VOXEL - round(k / VOXEL)) < 1e-3 for k in v.co)
    assert far.triangles < 0.6 * m.triangles, f"{far.name}: {far.triangles} triangles of {m.triangles}"
    return far


class Fur:
    """Tufts that lie over one another like tiles, each a step higher at its end, where its corners are cut off."""

    def __init__(self, wide=5.0, long=7.0, high=1.0, cut=2.0, slip=3.0):
        self.wide, self.long, self.high, self.cut, self.slip = wide, long, high, cut, slip

    def at(self, around, along):
        """How far the fur stands out there, how near the end of its tuft the place is (0 to 1), where the middle of that tuft is, and its own luck."""
        u = around / self.wide
        column = math.floor(u)
        edge = abs(u - column - 0.5) * 2
        slip = (self.slip if column % 2 else 0) + (self.cut if edge > 0.6 else 0)
        v = (along + slip) / self.long
        row = math.floor(v)
        luck = math.sin((column * 3) * 12.9898 + row * 78.233) * 43758.5453 % 1
        return (self.high if v - row > 0.45 else 0.0), v - row, (row + 0.6) * self.long - slip, luck


def hull(stations, at):
    """Middle and half sizes between the given places along the body."""
    for (a, *p), (b, *q) in zip(stations, stations[1:]):
        if a <= at <= b:
            k = (at - a) / (b - a)
            k = k * k * (3 - 2 * k)
            return [x + (y - x) * k for x, y in zip(p, q)]
    return None


def trunk(m, bone, stations, paint, fur=None, axis=2, power=3.0, flow=-1, middle=0.0, cap=True):
    """A body along Z (or a leg along Y): each station is (place, height of the middle, half width, half height).
    Paint is called with the place, the share of the height, the nearness to the end of a tuft and the luck of that tuft."""
    low, high = stations[0][0], stations[-1][0]
    for along in range(math.floor(low), math.ceil(high)):
        found = hull(stations, along + 0.5)
        cy, hw, hh = found
        reach = int(max(hw, hh)) + 5
        for a in range(-reach, reach):
            for b in range(math.floor(cy) - reach, math.ceil(cy) + reach):
                out, t, luck, (oy, w, h) = 0.0, 0.5, 0.5, found
                if fur:
                    out, t, tile, luck = fur.at(abs(math.atan2((a + 0.5) / hw, (b + 0.5 - cy) / hh)) * (hw + hh) / 2, flow * (along + 0.5))
                    # A tuft is flat: all of it is as thick as the body is under its middle.
                    oy, w, h = hull(stations, min(high, max(low, flow * tile)))
                x, y = (a + 0.5) / (w + out), (b + 0.5 - oy) / (h + out)
                if abs(x) ** power + abs(y) ** power > 1:
                    continue
                c = (round(a + middle), b, along) if axis == 2 else (round(a + middle), along, b)
                m.put(bone, c, paint(c, min(1.0, max(0.0, (y + 1) / 2)), t, luck))


def mirrored(m, bone, x0, y0, z0, x1, y1, z1, paint, other=None):
    """The same box on both sides; the other side may belong to another bone."""
    m.box(bone, x0, y0, z0, x1, y1, z1, paint)
    m.box(other or bone, -x1, y0, z0, -x0, y1, z1, paint)


# ------------------------------------------------------------------------------------------------- movements
def drawn(m, bone, rows, x0, top, z, paints, deep=1):
    """A picture on a flat side that looks ahead (or back): rows from the top down, a letter for each voxel, dots stay as they are."""
    for j, row in enumerate(rows):
        for i, letter in enumerate(row):
            if letter != ".":
                m.box(bone, x0 + i, top - j - 1, z, x0 + i + 1, top - j, z + deep, paints[letter])


def steps(t, stance, stroke, high, pitch=(8, 22)):
    """One foot in its round, t from 0 when it comes down: how far ahead it is, how high, and how it is tipped."""
    t %= 1.0
    if t < stance:
        k = t / stance
        return stroke * (0.5 - k), 0.0, pitch[1] * max(0.0, (k - 0.8) / 0.2)
    k = (t - stance) / (1 - stance)
    return -stroke * 0.5 * math.cos(k * math.pi), high * math.sin(k * math.pi), pitch[1] * (1 - k) ** 2 - pitch[0] * k * math.sin(k * math.pi)


def track(keys, frame):
    for (a, p, _), (b, q, how) in zip(keys, keys[1:]):
        if frame <= b:
            return mix(p, q, EASE[how](max(0, frame - a) / (b - a)))
    return keys[-1][1]


class Beast:
    """Bones, a model and a way to turn a pose into turns of bones. A kind of body says how in solve(pose)."""

    def __init__(self, name, bones, model, solve, clips, loops, rolls=(), flies=(), digs=(), heavy=False):
        """Clips in rolls are laid on the ground whatever the pose; those in flies need not touch it, those in digs lie in it."""
        self.name, self.bones, self.model, self.solve, self.clips, self.loops, self.rolls = name, bones, model, solve, clips, loops, rolls
        self.at = {bone: Vector(p) for bone, p, _ in bones}
        self.parent = {bone: parent for bone, _, parent in bones}
        self.lows, self.flies, self.digs, self.heavy = {}, flies, digs, heavy

    def joints(self, turns, places):
        """Where every joint comes."""
        made = {}
        for bone, parent in self.parent.items():
            if parent is None:
                made[bone] = self.at[bone] + places.get(bone, Vector())
            else:
                made[bone] = made[parent] + turns[parent] @ (self.at[bone] - self.at[parent]) + places.get(bone, Vector())
        return made

    def corners(self, turns, places):
        """Every corner of the model as posed, by bone."""
        joints = self.joints(turns, places)
        return {bone: (c - np.array(self.at[bone])) @ np.array(turns[bone].to_matrix()).T + np.array(joints[bone]) for bone, c in self.solid.items()}

    def pose(self, clip, p):
        turns, places = self.solve(p)
        # Who has no will of its own follows what it hangs on.
        for bone, parent in self.parent.items():
            if bone not in turns:
                turns[bone] = turns[parent].copy() if parent else Quaternion()
        over = Vector(p["drop"])
        if any(p["fall"]) or any(over):
            tip = turn(*p["fall"])
            first = next(b for b, q in self.parent.items() if q == "Root")
            place = tip @ (self.at[first] + places.get(first, Vector())) + over
            for bone in turns:
                if bone != "Root":
                    turns[bone] = tip @ turns[bone]
            places[first] = place - self.at[first]
        if clip in self.rolls:
            # Who rolls about lies on whatever is lowest.
            low = min(c[:, 1].min() for c in self.corners(turns, places).values())
            first = next(b for b, q in self.parent.items() if q == "Root")
            lift = p["air"][0] - low
            places[first] = places.get(first, Vector()) + Vector((0, lift, 0))
        return turns, places

    def build(self, size, low, high):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.context.scene.render.fps = FPS
        self.rig = Rig(self.name + "Rig", self.bones)
        m = self.model
        m.sparing = True
        m.build(bones=True)
        os.makedirs(ART, exist_ok=True)
        m.save(ART)
        if DRAFT:
            print(f"{self.name}: {m.triangles} triangles,", ", ".join(f"{part} {many}" for part, many in self.parts().items()))
        limit = most(max(m.thing.dimensions), self.heavy)
        count = m.check(99999 if DRAFT else limit, low, high)
        self.solid = {}
        for bone, cells in m.cells.items():
            # Outer corners only would do, but all of them are cheap.
            c = np.array(list(cells))
            if len(c):
                self.solid[bone] = np.unique(np.concatenate([c + o for o in np.ndindex(2, 2, 2)]), axis=0).astype(float)
        empty = [b for b in self.at if b != "Root" and "Socket" not in b and b not in self.solid]
        assert not empty, f"bones without a body: {empty}"
        assert len(self.bones) <= 32, f"{len(self.bones)} bones"
        print(f"{self.name}: {count} triangles of {limit}, {len(self.bones)} bones, picture used {m.used:.0%}")
        self.rig.wear(m)
        self.far = None
        if count > FAR_FROM:
            self.far = from_afar(m)
            self.far.save(ART)
            self.rig.wear(self.far)
            self.far.thing.hide_render = "--far" not in sys.argv
            m.thing.hide_render = "--far" in sys.argv
            print(f"{self.name} from afar: {self.far.triangles} triangles, picture of {self.far.size} used {self.far.used:.0%}")
        self.animate()
        self.check_bones()

    def parts(self):
        tally, mesh = {}, self.model.thing.data
        names = [g.name for g in self.model.thing.vertex_groups]
        for p in mesh.polygons:
            bone = names[mesh.vertices[p.vertices[0]].groups[0].group]
            tally[bone] = tally.get(bone, 0) + 2
        return tally

    def frames(self, clip):
        length, how = self.clips[clip]()
        at = how if callable(how) else (lambda f: track(how, f))
        for frame in range(length + 1):
            yield length, frame, at(0 if clip in self.loops and frame == length else frame)

    def animate(self):
        """Writes the movements, and looks that nobody sinks into the ground or floats over it."""
        rig, wrong = self.rig, []
        rig.thing.animation_data_create()
        for clip in self.clips:
            action = bpy.data.actions.new(clip)
            action.use_fake_user = True
            rig.thing.animation_data.action = action
            worst = (0.0, 0, "")
            for length, frame, p in self.frames(clip):
                turns, places = self.pose(clip, p)
                rig.key(turns, places, frame)
                lows = {bone: c[:, 1].min() for bone, c in self.corners(turns, places).items()}
                bone = min(lows, key=lows.get)
                off = min(0.0, lows[bone] + 3) if clip in self.flies else lows[bone] - p["air"][0]
                if clip in self.digs:
                    off = 0.0
                if abs(off) > abs(worst[0]):
                    worst = (off, frame, bone)
            for curve in action.fcurves:
                for point in curve.keyframe_points:
                    point.interpolation = "LINEAR"
            action.use_frame_range = True
            action.frame_start, action.frame_end = 0, length
            self.lows[clip] = worst
            print(f"   {clip}: {length} frames, {worst[0] * VOXEL:+.3f} m from the ground at the worst ({worst[2]}, frame {worst[1]})")
            if abs(worst[0]) * VOXEL > 0.07:
                wrong.append(f"{clip} {worst}")
        assert DRAFT or not wrong, wrong

    def check_bones(self):
        """What Blender shows is what was reckoned here."""
        clip = next(c for c in ("Attack_1", "Walk", "Run") if c in self.clips)
        frames = list(self.frames(clip))
        length, frame, p = frames[len(frames) // 2]
        self.rig.thing.animation_data.action = bpy.data.actions[clip]
        bpy.context.scene.frame_set(frame)
        joints = self.joints(*self.pose(clip, p))
        for bone, at in joints.items():
            head = self.rig.thing.matrix_world @ self.rig.thing.pose.bones[bone].head
            assert (head - Vector((at.x, -at.z, at.y)) * VOXEL).length < 1e-3, f"{bone} is elsewhere in Blender"

    def measure(self, clip, frame, bone):
        """Where a joint or socket is in a frame, in metres."""
        for _, f, p in self.frames(clip):
            if f == frame:
                return self.joints(*self.pose(clip, p))[bone] * VOXEL

    def reach(self, clip, frame, bones=None):
        """How far ahead it comes in a frame, in metres."""
        for _, f, p in self.frames(clip):
            if f == frame:
                return max(c[:, 2].max() for bone, c in self.corners(*self.pose(clip, p)).items() if not bones or bone in bones) * VOXEL

    def wide(self, bones):
        both = np.concatenate([self.solid[b] for b in bones])
        return (both[:, 0].max() - both[:, 0].min()) * VOXEL

    # --------------------------------------------------------------------------------------------- pictures and files
    def show(self, clip, frame):
        self.rig.thing.animation_data.action = bpy.data.actions[clip]
        bpy.context.scene.frame_set(frame)

    def sheet(self, path, shots, size, across, view=(1, 1), samples=None):
        """Several pictures in one. A shot is (clip, frame, eye, target, lens)."""
        wide, high = size
        down = (len(shots) + across - 1) // across
        made = np.zeros((high * down, wide * across, 4), np.float32)
        if samples:
            bpy.context.scene.cycles.samples = samples
        for i, (clip, frame, eye, target, lens) in enumerate(shots):
            self.show(clip, frame)
            name = os.path.join(bpy.app.tempdir, f"{self.name}{i}.png")
            shoot(name, eye, target, size, lens)
            shot = bpy.data.images.load(name)
            x, y = i % across * wide, (down - 1 - i // across) * high
            made[y:y + high, x:x + wide] = np.array(shot.pixels[:], np.float32).reshape(high, wide, 4)
        picture = bpy.data.images.new("Sheet", wide * across, high * down)
        picture.pixels.foreach_set(made.ravel())
        picture.filepath_raw, picture.file_format = path, "PNG"
        picture.save()

    def finish(self, preview, poses, target, far=1.0, lens=62):
        """Exports, then takes the pictures: as a draft only those asked for with --show=clip:frame:view,..."""
        eyes = {"q": (1.7, -2.3, 1.25), "f": (0, -3.2, 0.9), "l": (3.4, 0, 0.8), "r": (-3.4, 0, 0.8), "b": (-1.7, 2.6, 1.5), "u": (0.3, -1.0, 4.2), "c": (2.6, -1.3, 0.75), "s": (1.5, 0.1, 0.5)}
        eyes = {k: tuple(Vector(v) * far) for k, v in eyes.items()}
        wanted = [a.split("=", 1)[1] for a in sys.argv if a.startswith("--show=")]
        if not DRAFT or "--export" in sys.argv:
            bpy.context.scene.frame_set(0)
            export([self.rig.thing, self.model.thing] + ([self.far.thing] if self.far else []), os.path.join(ART, self.name + ".fbx"), True)
            if "--plain" in sys.argv:
                return
        light()
        for look in [*self.model.thing.data.materials, *(self.far.thing.data.materials if self.far else ())]:
            look.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 2.5
        bpy.data.objects["Lamp"].data.energy *= 0.8
        if DRAFT:
            shots = [s.split(":") for s in ",".join(wanted).split(",") if s]
            shots = [(c, int(f), eyes[v], target, 50) for c, f, v in shots]
            if shots:
                self.sheet(f"/tmp/beasts/{self.name}.png", shots, (820, 640) if "--near" in sys.argv else (420, 360), 2 if "--near" in sys.argv else min(4, len(shots)), samples=10)
            return
        bpy.context.scene.cycles.samples, bpy.context.scene.cycles.use_denoising = 20, True
        self.show("Idle", 0)
        shoot(os.path.join(PREVIEWS, f"preview_{preview}.png"), eyes["q"], target, (1200, 940), lens)
        self.sheet(os.path.join(PREVIEWS, f"preview_{preview}_poses.png"), [(c, f, eyes[v], target, 50) for c, f, v in poses], (480, 400), 4)
