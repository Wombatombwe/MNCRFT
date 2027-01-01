"""Makes the crops: three stages of every kind, each with looks of its own, the picture they share, and the small pictures for the bag.

python tools/BlenderScripts/crops.py [Carrot Wheat ...] [--draft=FOLDER] [--only=previews]      (with the bpy module; or blender -b --python-exit-code 1 -P ... -- [the same])

Writes Resources/Crops/Carrot_Stage01.fbx to _Stage03.fbx with Look_1 to Look_3 each, T_Crops.png and T_Crops_Emission.png, Textures/crop_items.png
for Ui.cs (8 columns; harvests in the first rows by the numbers of CropKind, seeds after them, then the bucket, the full bucket and what feeds plants) and previews.
"""
import math
import os
import random
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import trees  # noqa: E402
from trees import DRAFT, PREVIEWS, ROOT, WORDS, bpy, light, shoot
from tree_things import portrait, save
from crop_maker import CROPS, LIMIT, SIZE, Picture, Shape, crescent, grown, moon_blade, vec

VOXEL, LOOKS = 1 / 32, 3
ART = os.path.join(ROOT, "Glubina", "Assets", "_Project", "Art", "Models", "Resources", "Crops")
COLUMNS, SIDE = 8, 160
ITEMS = ("bucket", "bucket_full", "compost", "ether")


def picture(pixels, name, folder):
    image = bpy.data.images.new(name, SIZE, SIZE, alpha=True)
    image.alpha_mode = "CHANNEL_PACKED"
    if pixels.shape[2] == 3:
        pixels = np.dstack([pixels, np.ones((SIZE, SIZE))])
    image.pixels.foreach_set(pixels.astype(np.float32).ravel())
    image.filepath_raw, image.file_format = os.path.join(folder, name + ".png"), "PNG"
    image.save()
    return image


def paint(painted, folder, name="T_Crops"):
    """The same look as in the game: colour by light, holes, and glow on top."""
    colour, glow = picture(painted.colour, name, folder), picture(painted.glow, name + "_Emission", folder)
    made = bpy.data.materials.new(name.replace("T_", "M_"))
    made.use_nodes = True
    nodes, links = made.node_tree.nodes, made.node_tree.links
    nodes.clear()
    image, shine, shade, split, mix, dull, fire, both, holes, whole, end = (nodes.new("ShaderNode" + n) for n in (
        "TexImage", "TexImage", "VertexColor", "SeparateColor", "Mix", "BsdfDiffuse", "Emission", "AddShader", "BsdfTransparent", "MixShader", "OutputMaterial"))
    image.image, image.interpolation, shine.image, shine.interpolation = colour, "Closest", glow, "Closest"
    shade.layer_name = "Color"
    mix.data_type, mix.blend_type = "RGBA", "MULTIPLY"
    mix.inputs["Factor"].default_value, fire.inputs["Strength"].default_value = 1, 2.0
    for out, into in ((image.outputs["Color"], mix.inputs["A"]), (shade.outputs["Color"], split.inputs["Color"]), (split.outputs["Green"], mix.inputs["B"]), (mix.outputs["Result"], dull.inputs["Color"]),
                      (shine.outputs["Color"], fire.inputs["Color"]), (dull.outputs[0], both.inputs[0]), (fire.outputs[0], both.inputs[1]), (image.outputs["Alpha"], whole.inputs["Fac"]),
                      (holes.outputs[0], whole.inputs[1]), (both.outputs[0], whole.inputs[2]), (whole.outputs[0], end.inputs["Surface"])):
        links.new(out, into)
    return made


def thing(shape, name, look):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(c * VOXEL for c in corner) for corner in shape.corners], [], shape.faces)
    mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", np.array(shape.uvs, np.float32).ravel())
    layer = mesh.color_attributes.new("Color", "FLOAT_COLOR", "CORNER")
    layer.data.foreach_set("color", np.column_stack([np.array(shape.colours), np.ones(len(shape.colours))]).astype(np.float32).ravel())
    mesh.materials.append(look)
    made = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(made)
    return made


def check(name, stages):
    """The self-test: nothing is written if one of these does not hold."""
    for stage, looks in stages.items():
        for shape in looks:
            what = f"{name} stage {stage}"
            assert 0 < shape.triangles <= LIMIT, f"{what}: {shape.triangles} triangles"
            low, high = shape.size()
            assert low[2] < 0 or name == "Glowcap", f"{what}: does not reach into the ground"
            assert max(abs(low[0]), abs(low[1]), high[0], high[1]) <= 24 and high[2] <= 48, f"{what}: leaves its frame {low} {high}"
            assert all(isinstance(c, int) for corner in shape.corners for c in corner), f"{what}: a corner is off the grid"
        places = [set(shape.corners) for shape in looks]
        assert all(len(a & b) < 0.6 * len(a) for i, a in enumerate(places) for b in places[:i]), f"{name} stage {stage}: two looks are alike"
    for a, b in ((1, 2), (2, 3)):
        # Shapes of their own: no number makes one out of the other.
        for one in stages[a]:
            for other in stages[b]:
                assert one.triangles != other.triangles, f"{name}: stage {b} has the faces of stage {a}"
        assert max(s.size()[1][2] for s in stages[a]) < min(s.size()[1][2] for s in stages[b]), f"{name}: stage {b} is no taller than stage {a}"


def write(name, stage, looks, look):
    bpy.ops.object.select_all(action="DESELECT")
    made = [thing(shape, f"Look_{i + 1}", look) for i, shape in enumerate(looks)]
    for one in made:
        one.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(ART, f"{name}_Stage{stage:02}.fbx"), use_selection=True, object_types={"MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z",
                             axis_up="Y", add_leaf_bones=False, mesh_smooth_type="FACE", colors_type="LINEAR", bake_anim=False, path_mode="STRIP")
    for one in made:
        bpy.data.objects.remove(one)


def field(at, wet):
    """A block of ploughed earth as the game draws it, under the plants."""
    from relief_ground import tilled
    name = f"Field_{wet}"
    block = tilled(0, wet)
    colour = np.array(block.paint[4][0], float).transpose(1, 0, 2)[..., :3] / 255
    made = bpy.data.materials.get(name)
    if made is None:
        n = colour.shape[0]
        image = bpy.data.images.new(name, n, n)
        image.pixels.foreach_set(np.dstack([colour, np.ones((n, n))]).astype(np.float32).ravel())
        made = bpy.data.materials.new(name)
        made.use_nodes = True
        node = made.node_tree.nodes.new("ShaderNodeTexImage")
        node.image, node.interpolation = image, "Closest"
        made.node_tree.links.new(node.outputs[0], made.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
        made.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.45 if wet else 1.0
    rows, corners, faces, uvs = np.array(block.carved[4])[0], [], [], []
    for v in range(32):
        z = -float(rows[v])
        y = v - 16
        first = len(corners)
        corners += [(-16, y, z), (16, y, z), (16, y + 1, z), (-16, y + 1, z), (-16, y + 1, -4), (16, y + 1, -4), (-16, y, -4), (16, y, -4)]
        faces += [(first, first + 1, first + 2, first + 3), (first + 3, first + 2, first + 5, first + 4), (first + 6, first + 7, first + 1, first)]
        low, high = v / 32 + 0.002, (v + 1) / 32 - 0.002
        uvs += [(0, low), (1, low), (1, high), (0, high)] + [(0, high), (1, high), (1, high), (0, high)] + [(0, low), (1, low), (1, low), (0, low)]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(c * VOXEL for c in p) for p in corners], [], faces)
    mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", np.array(uvs, np.float32).ravel())
    mesh.materials.append(made)
    one = bpy.data.objects.new(name, mesh)
    one.location = at
    bpy.context.scene.collection.objects.link(one)


# ------------------------------------------------------------------------------------------------- the bag
def item(name, kind, seeds, painted):
    """What lies in the bag: a harvest, its seeds, or one of the other things of the fields."""
    s = Shape(painted, random.Random(f"{name}{seeds}"), 0)
    if seeds:
        tones = {"Wheat": "ear", "Tomato": "bloom", "Glowcap": "spawn", "MoonGrass": "moon_drop"}[kind]
        # A linen bag with a few that have fallen out.
        s.stem(((0, 0, 0), (0, 0, 3), (0, 0, 9), (0, 0, 12), (0, 0, 15)), (6, 8, 7, 3.5, 5.5), "beard_bag", 8)
        s.stem(((0, 0, 11), (0, 0, 13)), (4.3, 4.3), "brass", 8)
        for x, y in ((-9, -5), (-4, -10), (3, -10), (8, -7), (11, -2)):
            s.ball((x, y, 1), (1.8, 1.4, 1.4), tones)
        if kind == "MoonGrass":
            # A mark on the linen: its seeds look much like spores.
            crescent(s, vec(2, -9, 6), 0, 5)
    elif kind == "Carrot":
        s.stem(((7, 0, -12), (4, 0, -5), (0, 0, 3), (-3, 0, 9), (-4, 0, 11)), (0.5, 2.5, 4, 4.4, 2), "carrot", 8)
        for a in (-0.9, -0.45, 0, 0.5, 1.0):
            s.leaf((-4, 0, 10), vec(-0.5 + a * 0.8, 0.25 * (a > 0) + 0.02, 1), 14, 8, "carrot_leaf", 0.4)
    elif kind == "Wheat":
        for k, x in enumerate((-6, -3, 0, 3, 6)):
            top = vec(x * 1.7, k % 2 * 2, 10 + 3 * (k % 2))
            s.stem(((x * 0.2, 0, -14), (0, 0, -4), top), (0.8, 0.8, 0.8), "straw", 4)
            s.stem((top, top + (x * 0.1, 0, 2), top + (x * 0.3, 0, 6), top + (x * 0.5, 0, 9)), (0.8, 2, 2, 0.8), "ear", 4)
            s.leaf(top + (x * 0.3, 0, 5), vec(x * 0.1 + 0.02, 0, 1), 9, 6, "beard", 0)
        s.stem(((0, 0, -5), (0, 0, -2)), (2.8, 2.8), "brass", 8)
    elif kind == "Tomato":
        s.ball((0, 0, 0), (9, 9, 8), "tomato")
        s.stem(((0, 0, 6), (1, 0, 11)), (1, 0.9), "stalk", 4)
        for k in range(5):
            s.leaf((0, 0, 7.4), vec(math.cos(k * 1.257 + 0.3), math.sin(k * 1.257 + 0.3), 0.15), 8, 5, "tomato_leaf", 0.5)
    elif kind == "Glowcap":
        for x, y, high, wide in ((0, 0, 15, 10), (-9, -2, 8, 6), (8, -4, 6, 5)):
            s.stem(((x * 0.5, y, -4), (x * 0.9, y, high * 0.5), (x, y, high)), (2.6, 1.9, 1.8), "stem", 6)
            s.dome((x, y, high - 1), wide, wide * 0.75, "cap", "gills", 8)
    elif kind == "MoonGrass":
        # A sheaf of silver blades, tied with brass.
        for k, a in enumerate((-1.25, -0.85, -0.45, -0.1, 0.25, 0.6, 1.0, 1.3)):
            way, lean = (0.25 if a > 0 else math.pi - 0.25) + (k % 3 - 1) * 0.5, abs(a)
            moon_blade(s, vec(a * 0.8, k % 2, -6), way, 24 - lean * 7, 3 + lean * 9, 4, 1.8 if k in (0, 7) else 0)
            s.leaf((a * 0.8, 0, -5), vec(-a * 0.35 + 0.02, 0.05 * (k % 2), -1), 8, 3, "moon_blade", 0, whole=False)
        s.stem(((0, 0, -7), (0, 0, -4)), (2.9, 2.9), "brass", 8)
        s.stem(((0, 0, -4), (0, 0, 16)), (1, 0.8), "moon_stalk", 4)
        crescent(s, vec(0, -1, 19), 0, 5)
    elif name.startswith("bucket"):
        s.stem(((0, 0, -9), (0, 0, -6), (0, 0, 4), (0, 0, 8)), (6.4, 7.1, 8.4, 9), "steel", 10)
        inside = "water" if name == "bucket_full" else "dark"
        ring = [vec(math.cos(k * 0.6283) * 7.6, math.sin(k * 0.6283) * 7.6, 9) for k in range(10)]
        for k in range(10):
            s.flat((vec(0, 0, 9), ring[k], ring[(k + 1) % 10]), inside)
        for z, r in ((-7, 7.6), (5, 9.2)):
            s.stem(((0, 0, z), (0, 0, z + 2)), (r, r), "brass", 10)
        for a, b in (((-9, 0, 8), (-7, 0, 16)), ((-7, 0, 16), (0, 0, 20)), ((0, 0, 20), (7, 0, 16)), ((7, 0, 16), (9, 0, 8))):
            s.stem((a, b), (1, 1), "steel", 4)
    elif name == "compost":
        for x, y, z, r in ((0, 0, 0, 8), (-7, -2, -2, 5), (7, 1, -2, 6), (1, -6, -3, 5), (1, 1, 5, 5)):
            s.ball((x, y, z), (r, r, r * 0.75), "humus")
        for k, (x, y, z) in enumerate(((-6, -7, 2), (5, -6, 4), (0, -5, 8), (9, -4, 2))):
            s.leaf((x, y, z), vec(math.cos(k * 2), math.sin(k * 2) - 0.5, 0.5), 7, 5, ("tomato_leaf", "straw_leaf")[k % 2], 0.6)
    else:
        # A flask of glowing ether in a brass frame.
        s.stem(((0, 0, -11), (0, 0, -8), (0, 0, 2), (0, 0, 6), (0, 0, 11)), (5, 7.5, 7.5, 3, 3), "ether", 8)
        for z, r in ((-10, 7), (1, 8), (6, 3.8)):
            s.stem(((0, 0, z), (0, 0, z + 2)), (r, r), "brass", 8)
        s.stem(((0, 0, 11), (0, 0, 14)), (2.4, 2.8), "stake", 6)
    s.colours = [(0, 1.0, c[2]) for c in s.colours]
    return s


def more(painted):
    """Places that only things of the bag need."""
    painted.place("beard_bag", "6e5636 94774c b89a68 d8be8c", drawn=lambda x, y: 0.35 + 0.35 * ((x + y) % 2))
    painted.place("steel", "2c3338 47525a 66747c 95a5ac", drawn=lambda x, y: 0.9 if (x % 8, y % 8) == (4, 4) else 0.45)
    painted.place("dark", "14181b 1d2327 272e33")
    painted.place("water", "1d5a8c 2f7fb4 56a8d4 a4dcf0", drawn=lambda x, y: 0.95 if (x + 2 * y) % 11 == 0 else 0.5)
    painted.place("humus", "24170e 3a2616 523820 6e5030", drawn=lambda x, y: 0.5, rough=1.6)
    painted.place("straw_leaf", "7a4a18 a8702a cf9a44", drawn=lambda x, y: None if abs(x - 7.5) > 7 * math.sin((y + 1) / 17 * math.pi) else 0.55)
    painted.place("ether", "a84808 e07410 ffae28 ffe68a", glow=0.8, drawn=lambda x, y: 0.95 if (x * 3 + y * 5) % 13 < 2 else 0.5)


def things(painted, look, names):
    """One sheet: harvests by number, seeds by number, the rest."""
    kinds = [""] + list(CROPS)
    rows = 9
    # Room for 31 kinds: harvests in the first four rows, seeds in the next four, tools in the last one.
    sheet = np.zeros((rows * SIDE, COLUMNS * SIDE, 4), np.float32)
    jobs = [(k, n, n, False) for k, n in enumerate(kinds) if n] + [(32 + k, n, n, True) for k, n in enumerate(kinds) if n and n != "Carrot"] + [(64 + k, n, None, False) for k, n in enumerate(ITEMS)]
    for number, name, kind, seeds in jobs:
        made = thing(item(name, kind, seeds, painted), "Item", look)
        path = f"/tmp/crop_item_{number}.png"
        portrait({"corners": [tuple(v.co / VOXEL) for v in made.data.vertices]}, path, (0.35, -1, 0.45))
        image = bpy.data.images.load(path)
        pixels = np.array(image.pixels[:], np.float32).reshape(SIDE, SIDE, 4)
        top, left = (rows - 1 - number // COLUMNS) * SIDE, number % COLUMNS * SIDE
        sheet[top:top + SIDE, left:left + SIDE] = pixels
        if not DRAFT:
            made.name = ("Seeds_" if seeds else "Item_") + (kind or {"bucket": "Bucket", "bucket_full": "BucketFull", "compost": "Compost", "ether": "EtherFeed"}[name])
            bpy.ops.object.select_all(action="DESELECT")
            made.select_set(True)
            # A third of the size in the picture: as large as a hand.
            bpy.ops.export_scene.fbx(filepath=os.path.join(ART, made.name + ".fbx"), use_selection=True, object_types={"MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z",
                                     axis_up="Y", add_leaf_bones=False, mesh_smooth_type="FACE", colors_type="LINEAR", bake_anim=False, path_mode="STRIP")
        bpy.data.objects.remove(made)
    for folder, name in ((DRAFT or os.path.join(ROOT, "Glubina", "Assets", "Game", "Resources", "Textures"), "crop_items"), (DRAFT or PREVIEWS, "preview_crop_items")):
        save(sheet if name == "crop_items" else np.vstack([sheet[:SIDE], sheet[4 * SIDE:5 * SIDE], sheet[8 * SIDE:]]), os.path.join(folder, name + ".png"))


if __name__ == "__main__":
    names = [w for w in WORDS if not w.startswith("--")] or list(CROPS)
    for folder in (DRAFT,) if DRAFT else (ART, PREVIEWS):
        os.makedirs(folder, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    painted = Picture()
    more(painted)
    look = paint(painted, DRAFT or ART)
    family = {name: {stage: [grown(name, stage, i, painted) for i in range(LOOKS)] for stage in (1, 2, 3)} for name in names}
    for name, stages in family.items():
        check(name, stages)
        print(name, {stage: [s.triangles for s in looks] for stage, looks in stages.items()}, flush=True)
        if not DRAFT:
            for stage, looks in stages.items():
                write(name, stage, looks, look)
    trees.SAMPLES = 16
    light()
    bpy.data.objects["Ground"].location = (0, 0, -0.12)
    for y, name in enumerate(names):
        made = []
        for stage, looks in family[name].items():
            for i, shape in enumerate(looks[:2]):
                x = (stage - 2) * 2.3 + i - 0.5
                field((x, 0, 0), stage > 1)
                one = thing(shape, "Shown", look)
                one.location = (x, 0, 0)
                made.append(one)
        shoot(os.path.join(DRAFT or PREVIEWS, f"preview_crop_{name.lower()}.png"), (0, -10.5, 4.6), (0, 0, 0.25), (1600, 560), 50)
        for one in made + [o for o in bpy.data.objects if o.name.startswith("Field")]:
            bpy.data.objects.remove(one)
    if len(names) == len(CROPS):
        for k in range(4):
            for x in range(6):
                for y in range(2):
                    at = (x - 2.5, y + k * 2 - 3.5, 0)
                    field(at, True)
                    one = thing(family[names[k % len(names)]][3][(x + y) % LOOKS], "Shown", look)
                    one.location, one.rotation_euler = at, (0, 0, math.pi * ((x * 3 + y) % 2))
        shoot(os.path.join(DRAFT or PREVIEWS, "preview_crop_field.png"), (4.6, -9.6, 4.9), (0, -0.2, 0.1), (1600, 900), 42)
        bpy.data.objects.remove(bpy.data.objects["Ground"])
        trees.SAMPLES = 64
        bpy.context.scene.cycles.samples = 32
        for one in [o for o in bpy.data.objects if o.name.startswith(("Field", "Shown"))]:
            bpy.data.objects.remove(one)
        things(painted, look, names)
