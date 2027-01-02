"""Grows a family of trees for every kind and every age of it, checks them, and writes files for Unity and previews.

python tools/BlenderScripts/trees.py [Oak Birch ...] [--age=Sapling,Young,Middle,Grown] [--many=8] [--draft=FOLDER] [--sheet] [--far]      (with the bpy module)
blender -b --python-exit-code 1 -P tools/BlenderScripts/trees.py -- [the same]

Tree_Oak.fbx holds grown oaks, Tree_Oak_Sapling, _Young and _Middle what comes before; all ages of a kind share one picture.
Without names all kinds are made, without --age all ages. --draft writes only pictures, into a folder of its own. --sheet draws only the pictures of all kinds together.
Tree_Oak_Far.fbx holds the same trees of all ages but saplings once more, rough, for who is far away; --far writes only these, and a picture of both side by side.
"""
import math
import os
import subprocess
import sys
import warnings
from concurrent.futures import ThreadPoolExecutor

import numpy as np

warnings.filterwarnings("ignore", category=DeprecationWarning)   # use_nodes: needed in Blender 4, says so in 5
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

from tree_kinds import KINDS, SMALL, STAGES, aged  # noqa: E402
from tree_maker import APART, CUT_HIGH, LIMITS, VOXEL, family, likeness  # noqa: E402
from tree_paint import SIZE, Picture  # noqa: E402

ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
ART = os.path.join(ROOT, "Glubina", "Assets", "_Project", "Art", "Models", "Resources", "Trees")
PREVIEWS = os.path.join(ROOT, "docs", "Previews")
WORDS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
OPTIONS = dict((w[2:].split("=", 1) + [""])[:2] for w in WORDS if w.startswith("--"))
FAR_LIMIT = 700
DRAFT = OPTIONS.get("draft")
MANY = int(OPTIONS.get("many", 8))
SAMPLES = int(OPTIONS.get("samples", 24))
AGES = [a.replace("Grown", "") for a in OPTIONS["age"].split(",")] if "age" in OPTIONS else list(STAGES)
# How a felled tree goes down: frame, degrees, metres forward, metres down. Trees.cs has the same numbers in seconds.
FALL = ((0, 0, 0, 0), (10, 12, 0, 0), (24, 65, 0.04, -0.06), (30, 88, 0.12, -0.18), (33, 83, 0.12, -0.15), (36, 87, 0.12, -0.18))


def picture(pixels, name, folder, data=False):
    image = bpy.data.images.new(name, SIZE, SIZE, alpha=pixels.shape[2] == 4)
    image.alpha_mode = "CHANNEL_PACKED"
    if pixels.shape[2] == 3:
        pixels = np.dstack([pixels, np.ones((SIZE, SIZE))])
    image.pixels.foreach_set(pixels.astype(np.float32).ravel())
    image.filepath_raw = os.path.join(folder, name + ".png")
    image.file_format = "PNG"
    image.save()
    return image


def material(kind, folder):
    painted = Picture(kind)
    colour, glow = picture(painted.colour, f"T_Tree_{kind.name}", folder), picture(painted.glow, f"T_Tree_{kind.name}_Emission", folder)
    made = bpy.data.materials.new(f"M_Tree_{kind.name}")
    made.use_nodes = True
    nodes, links = made.node_tree.nodes, made.node_tree.links
    nodes.clear()
    image, shine, shade, split, mix, dull, fire, both, holes, whole, end = (nodes.new("ShaderNode" + n) for n in (
        "TexImage", "TexImage", "VertexColor", "SeparateColor", "Mix", "BsdfDiffuse", "Emission", "AddShader", "BsdfTransparent", "MixShader", "OutputMaterial"))
    image.image, image.interpolation, shine.image, shine.interpolation = colour, "Closest", glow, "Closest"
    shade.layer_name = "Color"
    mix.data_type, mix.blend_type = "RGBA", "MULTIPLY"
    mix.inputs["Factor"].default_value, fire.inputs["Strength"].default_value = 1, 0.9
    for out, into in ((image.outputs["Color"], mix.inputs["A"]), (shade.outputs["Color"], split.inputs["Color"]), (split.outputs["Green"], mix.inputs["B"]), (mix.outputs["Result"], dull.inputs["Color"]),
                      (shine.outputs["Color"], fire.inputs["Color"]), (dull.outputs[0], both.inputs[0]), (fire.outputs[0], both.inputs[1]), (image.outputs["Alpha"], whole.inputs["Fac"]),
                      (holes.outputs[0], whole.inputs[1]), (both.outputs[0], whole.inputs[2]), (whole.outputs[0], end.inputs["Surface"])):
        links.new(out, into)
    return made


def thing(skin, name, paint):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([(x * VOXEL, y * VOXEL, z * VOXEL) for x, y, z in skin.corners], [], skin.faces)
    mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", np.array(skin.uvs, np.float32).ravel())
    # As numbers, not as a colour to look at: red wind, green light, blue leaves.
    layer = mesh.color_attributes.new("Color", "FLOAT_COLOR", "CORNER")
    layer.data.foreach_set("color", np.column_stack([np.array(skin.colours), np.ones(len(skin.colours))]).astype(np.float32).ravel())
    mesh.materials.append(paint)
    made = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(made)
    return made


def check(kind, trees, made):
    """The self-test: nothing is written if one of these does not hold."""
    small = kind.stage == "Sapling"
    for tree, parts in zip(trees, made):
        upper = parts[-1]
        name = f"{kind.name} {upper.name}"
        assert not tree.faults(), f"{name}: {tree.faults()}"
        triangles = sum(len(p.vertices) - 2 for part in parts for p in part.data.polygons)
        assert triangles <= LIMITS[kind.stage], f"{name}: {triangles} triangles"
        for part in parts:
            places = np.array([v.co for v in part.data.vertices]) / VOXEL
            assert np.abs(places - np.round(places)).max() < 1e-3, f"{part.name}: a corner is off the grid"
            assert not any(p.use_smooth for p in part.data.polygons), f"{part.name}: smooth sides"
        density = np.array(tree.upper.density + tree.stump.density)
        if small:
            # On so few corners the grid itself pulls a little at the pixels.
            assert 0.75 < density[:, 1].sum() / density[:, 0].sum() < 1.3, f"{name}: pixels of the wrong size"
            assert min(v.co.z for v in upper.data.vertices) < 0, f"{name}: does not reach into the ground"
            continue
        assert abs(max(v.co.z for v in parts[0].data.vertices) - CUT_HIGH) < 0.02, f"{name}: the stump ends at the wrong height"
        big = density[density[:, 0] > 60]
        assert (0.8 if kind.stage else 0.85) < density[:, 1].sum() / density[:, 0].sum() < (1.25 if kind.stage else 1.18), f"{name}: pixels of the wrong size"
        # The slimmer a trunk, the more the grid pulls at its few sides.
        assert len(big) < 20 or np.mean(np.abs(big[:, 1] / big[:, 0] - 1) < 0.35) > (0.8 if kind.stage else 0.93), f"{name}: stretched pixels"
        wind = np.array(tree.stump.colours)[:, 0]
        assert wind.max() == 0, f"{name}: the stump sways"
    for i, a in enumerate(trees):
        for b in trees[:i]:
            assert likeness(a, b) >= APART, f"{kind.name}: two trees look alike"


def files(kind, made, folder):
    """Tree_Stump and Tree_Upper, each with all trees of the family; the upper one turns about the cut in the clip Fell_Fall. Saplings are
    whole, in Tree_Sapling, and have no clip: they are pulled out and not felled."""
    scene = bpy.context.scene
    holders = []
    small = kind.stage == "Sapling"
    for name, high in (("Tree_Sapling", 0),) if small else (("Tree_Stump", 0), ("Tree_Upper", CUT_HIGH)):
        holder = bpy.data.objects.new(name, None)
        scene.collection.objects.link(holder)
        holder.location = (0, 0, high)
        holders.append(holder)
    for parts in made:
        for part, holder in zip(parts, holders):
            part.parent, part.location = holder, (0, 0, 0)
    fall = holders[-1]
    if not small:
        fall.animation_data_create().action = bpy.data.actions.new("Fell_Fall")
    for frame, turn, ahead, down in () if small else FALL:
        # Away from the one who looks along -Y: forward in Unity.
        fall.rotation_euler, fall.location = (math.radians(turn), 0, 0), (0, -ahead, CUT_HIGH + down)
        fall.keyframe_insert("rotation_euler", frame=frame)
        fall.keyframe_insert("location", frame=frame)
    scene.frame_start, scene.frame_end = 0, 36
    scene.frame_set(0)
    bpy.ops.object.select_all(action="DESELECT")
    for one in holders + [part for pair in made for part in pair]:
        one.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, f"Tree_{kind.name}.fbx"), use_selection=True, object_types={"EMPTY", "MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", add_leaf_bones=False, mesh_smooth_type="FACE", colors_type="LINEAR", bake_anim=not small, bake_anim_use_all_actions=False,
                             bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode="STRIP")
    if small:
        return
    fall.animation_data_clear()
    fall.rotation_euler, fall.location = (0, 0, 0), (0, 0, CUT_HIGH)


def far(name, folder, paint, grown):
    """The rough ones of all ages, Young_1 to Grown_8, each in one piece on the ground."""
    made, said = [], []
    for stage, found in grown.items():
        for i, tree in enumerate(found):
            skin = tree.rough()
            what, places = f"{name} {stage} far {i + 1}", np.array(skin.corners) * VOXEL
            assert len(skin.faces) <= FAR_LIMIT and len(skin.faces) < tree.triangles * 0.6, f"{what}: {len(skin.faces)} triangles instead of {tree.triangles}"
            assert all(float(c).is_integer() for corner in skin.corners for c in corner), f"{what}: a corner is off the grid"
            tall, wide = tree.size()
            assert abs(places[:, 2].max() - tall) < 1 and abs(np.ptp(places[:, :2], 0).max() - wide) < 0.3 * wide + 0.5, f"{what}: not as large as the tree it stands for"
            made.append(thing(skin, f"{stage or 'Grown'}_{i + 1}", paint))
            said.append(len(skin.faces))
    bpy.ops.object.select_all(action="DESELECT")
    for one in made:
        one.select_set(True)
    if not DRAFT:
        bpy.ops.export_scene.fbx(filepath=os.path.join(folder, f"Tree_{name}_Far.fbx"), use_selection=True, object_types={"MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z",
                                 axis_up="Y", add_leaf_bones=False, mesh_smooth_type="FACE", colors_type="LINEAR", bake_anim=False, path_mode="STRIP")
    for one in made:
        bpy.data.objects.remove(one)
    return f"{name}: far {min(said)}-{max(said)} triangles instead of {min(t.triangles for f in grown.values() for t in f)}-{max(t.triangles for f in grown.values() for t in f)}"


# ------------------------------------------------------------------------------------------------- pictures
def light():
    scene = bpy.context.scene
    scene.render.fps = 24
    scene.render.engine = "CYCLES"
    scene.cycles.samples = SAMPLES
    scene.cycles.use_denoising = False
    scene.cycles.transparent_max_bounces = 12
    scene.cycles.max_bounces = 3
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.50, 0.66, 0.86, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.75
    scene.world = world
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy, sun.data.color, sun.data.angle = 3.6, (1, 0.93, 0.80), 0.03
    sun.rotation_euler = (math.radians(46), 0, math.radians(38))
    scene.collection.objects.link(sun)
    ground = bpy.data.meshes.new("Ground")
    ground.from_pydata([(-400, -400, 0), (400, -400, 0), (400, 400, 0), (-400, 400, 0)], [], [(0, 1, 2, 3)])
    floor = bpy.data.objects.new("Ground", ground)
    paint = bpy.data.materials.new("Ground")
    paint.use_nodes = True
    paint.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.13, 0.22, 0.07, 1)
    paint.node_tree.nodes["Principled BSDF"].inputs["Specular IOR Level"].default_value = 0
    ground.materials.append(paint)
    scene.collection.objects.link(floor)
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera


def shoot(path, at, target, size, lens=50, crop=None):
    scene, camera = bpy.context.scene, bpy.context.scene.camera
    camera.location = at
    camera.rotation_euler = (Vector(target) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
    camera.data.lens, camera.data.clip_end = lens, 900
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def preview(kind, trees, made, folder):
    """The whole family in a row, and one of them felled."""
    shown = min(5, len(made))
    wide, tall = max(t.size()[1] for t in trees[:shown]) * 0.97, max(t.size()[0] for t in trees[:shown])
    for i, (stump, upper) in enumerate(made):
        x = (i - shown / 2) * wide
        for part, high in ((stump, 0), (upper, CUT_HIGH)):
            part.hide_render = i >= shown
            part.location = (x, 0, high)
    fallen = bpy.data.objects.new("Fallen", made[0][1].data)
    rest = bpy.data.objects.new("Rest", made[0][0].data)
    for one in (fallen, rest):
        bpy.context.scene.collection.objects.link(one)
    edge = shown / 2 * wide
    rest.location, fallen.location, fallen.rotation_euler = (edge, 0, 0), (edge + 0.12, 0, CUT_HIGH - 0.18), (0, math.radians(87), 0)
    full = (shown + 0.35) * wide + tall
    centre = -(shown + 1.3) / 2 * wide + full / 2
    # Everything fits: the row in width, the trees in height.
    size = (1800, max(480, int(1800 * (tall * 1.25) / (full * 1.06))))
    lens, back = 70, (full * 1.06) / 36 * 70
    shoot(os.path.join(folder, f"preview_tree_{kind.name.lower()}.png"), (centre - back * 0.12, -back, tall * 0.5 + back * 0.12), (centre, 0, tall * 0.44), size, lens)
    for one in (fallen, rest):
        bpy.data.objects.remove(one)


def growth(name, found, folder):
    """Two of every age and a grown one, all at one scale."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    light()
    paint, x, high = material(KINDS[name], folder), 0, 0
    for stage, trees in found.items():
        for tree in trees[:2 if stage else 1]:
            tall, wide = tree.size()
            stand(tree, x + wide / 2, paint)
            x += wide + 0.35 + 0.04 * wide
            high = max(high, tall)
    back = max(x * 1.04, high * 1.5) / 36 * 70
    size = (1800, int(1800 * high * 1.16 / max(x * 1.04, high * 1.5)))
    shoot(os.path.join(DRAFT or PREVIEWS, f"preview_growth_{name.lower()}.png"), (x / 2, -back, high * 0.5 + back * 0.12), (x / 2, 0, high * 0.46), size, 70)


def stand(tree, x, paint, y=0):
    if tree.stump.faces:
        thing(tree.stump, "Stump", paint).location = (x, y, 0)
    thing(tree.upper, "Upper", paint).location = (x, y, 0 if tree.kind.stage == "Sapling" else CUT_HIGH)


def only_far(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    # The pictures are there already and stay as they are.
    return far(name, DRAFT or ART, material(KINDS[name], "/tmp"), {stage: family(aged(KINDS[name], stage), MANY)[0] for stage in (STAGES[1:] if name not in SMALL else [""])})


def both(row):
    """Of every kind the whole tree and the rough one: near by, and as they are seen where one takes the place of the other."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    light()
    x, high = 0, 0
    for name in SHEET[row]:
        tree = family(KINDS[name], 2)[0][1]
        tall, wide = tree.size()
        paint = material(KINDS[name], "/tmp")
        stand(tree, x + wide / 2, paint)
        thing(tree.rough(), "Far", paint).location = (x + wide * 1.5 + 0.2, 0, 0)
        x += 2 * wide + 0.9
        high = max(high, tall)
    back = x * 1.03 / 36 * 70
    shoot(os.path.join(DRAFT or PREVIEWS, f"preview_trees_far_{row + 1}.png"), (x / 2, -back, high * 0.5 + back * 0.1), (x / 2, 0, high * 0.47), (2400, int(2400 * high * 1.12 / (x * 1.03))), 70)
    return f"far{row + 1}: done"


def work(name):
    if "far" in OPTIONS:
        return only_far(name)
    folder, said, grown = DRAFT or ART, [], {}
    for stage in AGES if name not in SMALL else [""]:
        kind = aged(KINDS[name], stage)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.context.scene.render.fps = 24
        bpy.context.scene.render.threads_mode, bpy.context.scene.render.threads = "FIXED", 1
        trees, tried, thrown = family(kind, MANY)
        grown[stage] = trees
        paint = material(KINDS[name], folder)
        made = [((thing(t.stump, f"Stump_{i + 1}", paint), thing(t.upper, f"Upper_{i + 1}", paint)) if stage != "Sapling" else (thing(t.upper, f"Sapling_{i + 1}", paint),)) for i, t in enumerate(trees)]
        check(kind, trees, made)
        if not DRAFT:
            files(kind, made, folder)
        if not stage:
            light()
            preview(kind, trees, made, DRAFT or PREVIEWS)
        triangles, sizes = [t.triangles for t in trees], np.array([t.size() for t in trees])
        said.append(f"{kind.name}: {len(trees)} trees of {tried} tried {thrown or ''}, {min(triangles)}-{max(triangles)} triangles, "
                    f"{sizes[:, 0].min():.1f}-{sizes[:, 0].max():.1f} m tall, {sizes[:, 1].min():.1f}-{sizes[:, 1].max():.1f} m wide")
    if all(stage in grown for stage in (STAGES[1:] if name not in SMALL else [""])):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        said.append(far(name, folder, material(KINDS[name], folder), {stage: trees for stage, trees in grown.items() if stage != "Sapling"}))
    if name not in SMALL:
        if "" not in grown:
            grown[""] = family(KINDS[name], 1)[0]
        growth(name, grown, folder)
    return "\n".join(said)


SHEET = (("YoungOak", "Oak", "GoldOak", "GreatOak", "Birch", "GoldBirch", "Maple", "YoungCherry", "Cherry", "Acacia", "Willow"),
         ("Redwood", "Spruce", "SnowSpruce", "Bamboo", "Palm", "BurntTree", "DeadTree", "Cactus", "LanternTree"))


# Every kind at all its ages.
AGED = (("Oak", "GoldOak", "Birch", "GoldBirch", "Maple"), ("Cherry", "Acacia", "Willow", "LanternTree", "Palm"), ("Spruce", "SnowSpruce", "Bamboo", "DeadTree", "BurntTree", "Cactus"), ("GreatOak", "Redwood"))


def ages(row):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    folder, x, high = DRAFT or "/tmp", 0, 0
    light()
    for name in AGED[row]:
        paint = material(KINDS[name], folder)
        for stage in STAGES:
            tree = family(aged(KINDS[name], stage), 2)[0][1]
            tall, wide = tree.size()
            stand(tree, x + wide / 2, paint)
            x += wide + 0.15
            high = max(high, tall)
        x += 0.9
    back = x * 1.02 / 36 * 70
    shoot(os.path.join(DRAFT or PREVIEWS, f"preview_growth_{row + 1}.png"), (x / 2 - 0.5, -back, high * 0.5 + back * 0.1), (x / 2 - 0.5, 0, high * 0.47), (2400, int(2400 * high * 1.14 / (x * 1.02))), 70)
    return f"ages{row + 1}: done"


def sheet(row):
    """One of every kind, side by side at one scale."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    folder, x, high = DRAFT or "/tmp", 0, 0
    light()
    for name in SHEET[row]:
        tree = family(KINDS[name], 2)[0][1]
        tall, wide = tree.size()
        x += wide / 2
        paint = material(KINDS[name], folder)
        thing(tree.stump, f"{name}_Stump", paint).location = (x, 0, 0)
        thing(tree.upper, f"{name}_Upper", paint).location = (x, 0, CUT_HIGH)
        x += wide / 2 + 0.5
        high = max(high, tall)
    back = x * 1.03 / 36 * 70
    shoot(os.path.join(DRAFT or PREVIEWS, f"preview_trees_{row + 1}.png"), (x / 2 - 0.25, -back, high * 0.5 + back * 0.1), (x / 2 - 0.25, 0, high * 0.47), (2000, int(2000 * high * 1.12 / (x * 1.03))), 70)
    return f"sheet{row + 1}: done"


if __name__ == "__main__":
    names = [w for w in WORDS if not w.startswith("--")] or list(KINDS)
    for folder in (DRAFT,) if DRAFT else (ART, PREVIEWS):
        os.makedirs(folder, exist_ok=True)
    if "sheet" in OPTIONS:
        names = [n for n in [f"sheet{row + 1}" for row in range(len(SHEET))] + [f"ages{row + 1}" for row in range(len(AGED))] + [f"far{row + 1}" for row in range(len(SHEET))] if len(names) > 1 or names[0] == n]
    if len(names) == 1:
        print({"s": sheet, "a": ages, "f": both}[names[0][0]](int(names[0][-1]) - 1) if "sheet" in OPTIONS else work(names[0]), flush=True)
        sys.exit()
    # Every kind in a process of its own, as many at once as there are processors.
    start = [sys.executable] if os.path.basename(sys.executable).startswith("python") and not bpy.app.binary_path else [bpy.app.binary_path, "-b", "--python-exit-code", "1", "-P"]
    after = [] if len(start) == 1 else ["--"]

    def alone(name):
        done = subprocess.run(start + [os.path.abspath(__file__)] + after + [name] + [w for w in WORDS if w.startswith("--")], capture_output=True, text=True)
        lines = [line for line in done.stdout.splitlines() if line.startswith((name + ":", name + "_"))]
        return done.returncode, "\n".join(lines) if lines and not done.returncode else f"{name}: failed\n{done.stderr[-1500:]}"
    with ThreadPoolExecutor(os.cpu_count()) as pool:
        found = []
        for code, line in pool.map(alone, names):
            print(line, flush=True)
            found.append(code)
    sys.exit(1 if any(found) else 0)
