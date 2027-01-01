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
    """A blow with an axe in six stages, 32 x 32 pixels each: a notch of fresh wood with a dark rim, which opens, and splits up and down
    from it. Red is dark, green fresh wood. The shader lays it around the trunk where it is hit."""
    sheet, luck = np.zeros((CRACK, CRACK * STAGES, 4), np.float32), random.Random("cracks 4")
    sheet[..., 3] = 1
    splits = []
    for n in range(8):
        x, y, way = 16 + (n % 4 - 1.5) * 4.5 + luck.uniform(-1, 1), 16.0, 1 if n in (1, 2, 4, 7) else -1
        line = []
        for _ in range(luck.randint(9, 15)):
            line.append((int(x), int(y)))
            x, y = x + luck.choice((0, 0, 0, 1, -1)), y + way
        splits.append(line)
    ragged = [luck.uniform(-0.8, 0.8) for _ in range(CRACK * 2)]
    for stage in range(STAGES):
        part = (stage + 1) / STAGES
        dark, fresh = np.zeros((CRACK, CRACK), bool), np.zeros((CRACK, CRACK), bool)
        for n, line in enumerate(splits):
            for x, y in line[:int(round(len(line) * min(1, max(0, (part - n * 0.09) / 0.45))))]:
                if 0 <= x < CRACK and 0 <= y < CRACK:
                    dark[y, x] = True
        for x in range(CRACK):
            open_to = 1 - abs(x - 15.5) / (3.5 + 8.5 * part)
            if open_to <= 0:
                continue
            # It slopes in from above and is flat below, as an axe cuts.
            top, low = 16 + (0.6 + 4.6 * part) * open_to ** 0.7 + ragged[x] * part, 15 - (0.3 + 2.2 * part) * open_to ** 0.5 + ragged[x + CRACK] * part * 0.6
            for y in range(CRACK):
                if low - 1 <= y <= top + 1:
                    fresh[y, x] = low <= y <= top
                    dark[y, x] = not fresh[y, x]
            if part > 0.3 and open_to > 0.25:
                dark[15, x], fresh[15, x] = True, False
        tile = sheet[:, stage * CRACK:(stage + 1) * CRACK]
        tile[..., 0], tile[..., 1] = dark, fresh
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
