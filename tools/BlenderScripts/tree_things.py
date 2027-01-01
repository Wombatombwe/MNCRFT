"""What trees leave in the bag: the branch, which is the same from every tree, and one sheet of small pictures of it and of all saplings. And the cracks of a tree that is being felled.

python tools/BlenderScripts/tree_things.py [--draft=FOLDER] [--only=,Bamboo] [--cracks]      (with the bpy module; or blender -b -P ... -- [the same])

Trees/Item_Branch.fbx takes its bark and leaves from the picture of the oak. Textures/tree_items.png has the branch first and then the saplings
by the numbers of TreeKind; TreesView and Ui.cs know the sheet has 6 columns and 4 rows.
"""
import math
import os
import random

import numpy as np

import trees
from trees import ART, DRAFT, PREVIEWS, ROOT, bpy, light, material, thing
from mathutils import Vector
from tree_kinds import KINDS, aged
from tree_maker import VOXEL, Limb, Skin, Tree, family, unit, vec

COLUMNS, ROWS, SIDE = 6, 4, 160
# By the numbers of TreeKind in Trees.cs.
NUMBERS = ("", "Oak", "GoldOak", "GreatOak", "Birch", "GoldBirch", "Maple", "Cherry", "Acacia", "Willow", "Spruce", "SnowSpruce", "Redwood", "Palm", "Cactus", "DeadTree", "BurntTree", "Bamboo", "LanternTree")


def branch():
    """0.8 m of a crooked branch along Z with two twigs and a few leaves, its middle at the origin."""
    tree = Tree.__new__(Tree)
    tree.kind, tree.luck, skin = KINDS["Oak"], random.Random("branch 3"), Skin()
    main = Limb([(0.03, 0, -0.4), (-0.02, 0.02, -0.2), (0.03, 0, 0.02), (-0.01, -0.03, 0.2), (0.05, 0, 0.38)], [0.05, 0.045, 0.042, 0.036, 0.028])
    tree.bark(skin, main, 6, start="bark", end="bark")
    for foot, end in ((0.45, (0.2, 0.06, 0.2)), (0.72, (-0.17, -0.09, 0.26))):
        a, _ = main.spot(foot)
        b = vec(*end)
        tree.bark(skin, Limb([a, (a + b) / 2 + (0, 0, -0.03), b], [0.036, 0.033, 0.024]), 4, end="bark", v=40)
        for part, turn in ((1.0, 0.0), (1.0, 1.1), (1.0, -1.0), (0.75, 1.7), (0.7, -1.6), (0.45, 1.3)):
            out = unit((b - a) * (1, 1, 0.6))
            side = np.cross(out, (0, -1, 0))
            tree.leaf(skin, a + (b - a) * part, unit(out * math.cos(turn) + side * math.sin(turn) + (0, tree.luck.uniform(-0.3, 0.3), 0)), 10, 7, 0.0, 1.0)
    return skin


STAGES, CRACK = 6, 32


def cracks():
    """A blow with an axe in six stages, 32 x 32 pixels each: a gash across the trunk with splits up and down from it. Red is the
    groove, green the fresh wood beside it. The shader lays it around the trunk where it is hit."""
    sheet, luck = np.zeros((CRACK, CRACK * STAGES, 4), np.float32), random.Random("cracks 2")
    sheet[..., 3] = 1
    lines = []
    for n in range(16):
        # Two long cuts first, then splits from ever further out along them.
        across = n < 2 or n % 5 == 4
        x, y = (16, 16 - n) if n < 2 else (16 + luck.choice((-1, 1)) * luck.uniform(0, 3 + n * 0.55), 16 + luck.uniform(-2, 2))
        way, line = (1 if n == 0 else -1) if across else luck.choice((-1, 1)), []
        for _ in range(13 if n < 2 else luck.randint(6, 15)):
            line.append((int(x), int(y)))
            if across:
                x, y = x + way, y + luck.choice((0, 0, 0, 1, -1))
            else:
                x, y = x + luck.choice((0, 0, 0, 1, -1)), y + way
        lines.append(line)
    for stage in range(STAGES):
        part = (stage + 1) / STAGES
        groove = np.zeros((CRACK, CRACK), bool)
        for n, line in enumerate(lines):
            begins = 0 if n < 2 else (n - 1) / len(lines)
            for x, y in line[:int(round(len(line) * min(1, max(0, (part - begins) / 0.4))))]:
                if 0 <= x < CRACK and 0 <= y < CRACK:
                    groove[y, x] = True
        # In the middle the cut opens.
        for y in range(CRACK):
            for x in range(CRACK):
                if abs(x - 16) / (2 + 8 * part) + abs(y - 15.5) / (0.4 + 2.4 * part) < 1:
                    groove[y, x] = True
        fresh = np.zeros_like(groove)
        fresh[1:] |= groove[:-1]
        fresh[:-1] |= groove[1:]
        fresh &= ~groove & (np.random.default_rng(7).random(groove.shape) < 0.55)
        tile = sheet[:, stage * CRACK:(stage + 1) * CRACK]
        tile[..., 0], tile[..., 1] = groove, fresh
    return sheet


def check(skin):
    places = np.array(skin.corners, float)
    assert len(skin.faces) <= 1500, f"{len(skin.faces)} triangles"
    assert np.abs(places - np.round(places)).max() < 1e-4, "a corner is off the grid"
    assert np.ptp(places, 0).max() * VOXEL <= 1, f"larger than a block: {np.ptp(places, 0)}"
    density = np.array(skin.density)
    assert 0.75 < density[:, 1].sum() / density[:, 0].sum() < 1.3, "pixels of the wrong size"


def write(one, folder):
    bpy.ops.object.select_all(action="DESELECT")
    one.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, "Item_Branch.fbx"), use_selection=True, object_types={"MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z",
                             axis_up="Y", add_leaf_bones=False, mesh_smooth_type="FACE", colors_type="LINEAR", bake_anim=False, path_mode="STRIP")


def portrait(one, path, way=(0.45, -1, 0.35), roll=0.0):
    """One thing alone on nothing, as large as fits."""
    scene, camera = bpy.context.scene, bpy.context.scene.camera
    turn = Vector([-c for c in way]).to_track_quat("-Z", "Y").to_matrix()
    places = np.array([(turn.inverted() @ Vector(c * VOXEL for c in corner)) for corner in one["corners"]])
    low, high = places.min(0), places.max(0)
    middle = turn @ Vector((low + high) / 2)
    camera.rotation_euler, camera.location = turn.to_euler(), middle - Vector(way).normalized() * -10
    camera.data.type, camera.data.ortho_scale = "ORTHO", float(max(high[0] - low[0], high[1] - low[1]) * 1.06)
    scene.render.resolution_x = scene.render.resolution_y = SIDE
    scene.render.film_transparent = True
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def save(pixels, path):
    image = bpy.data.images.new(os.path.basename(path), pixels.shape[1], pixels.shape[0], alpha=True)
    image.pixels.foreach_set(pixels.ravel())
    image.filepath_raw, image.file_format = path, "PNG"
    image.save()


if __name__ == "__main__":
    folder = DRAFT or ART
    save(cracks(), os.path.join(folder, "T_Tree_Cracks.png"))
    if "cracks" in trees.OPTIONS:
        raise SystemExit
    trees.SAMPLES = 64
    sheet = np.zeros((ROWS * SIDE, COLUMNS * SIDE, 4), np.float32)
    for number, name in enumerate(NUMBERS):
        if "only" in trees.OPTIONS and name not in trees.OPTIONS["only"].split(","):
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        light()
        bpy.data.objects.remove(bpy.data.objects["Ground"])
        paint = material(KINDS[name or "Oak"], "/tmp")
        if name:
            # Of eight the one that says most: neither the smallest nor the widest.
            found = family(aged(KINDS[name], "Sapling"), 8)[0]
            skin = sorted(found, key=lambda t: t.size()[0])[4].upper
        else:
            skin = branch()
            check(skin)
        made = thing(skin, name or "Branch", paint)
        if not name:
            write(made, folder)
            made.rotation_euler = (0, math.radians(38), 0)
            bpy.context.view_layer.update()
            corners = [tuple(made.matrix_world @ Vector(c)) for c in skin.corners]
        else:
            corners = skin.corners
        path = f"/tmp/tree_item_{number}.png"
        portrait({"corners": corners}, path)
        image = bpy.data.images.load(path)
        pixels = np.array(image.pixels[:], np.float32).reshape(SIDE, SIDE, 4)
        top = (ROWS - 1 - number // COLUMNS) * SIDE
        sheet[top:top + SIDE, number % COLUMNS * SIDE:(number % COLUMNS + 1) * SIDE] = pixels
        print(name or "Branch", len(skin.faces), flush=True)
    for name, where in (("tree_items", DRAFT or os.path.join(ROOT, "Glubina", "Assets", "Game", "Resources", "Textures")), ("preview_tree_items", DRAFT or PREVIEWS)):
        save(sheet, os.path.join(where, name + ".png"))
