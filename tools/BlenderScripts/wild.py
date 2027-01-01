"""Makes bushes, bushes with berries and mushrooms, the picture they share, their small pictures for the bag, and previews.

python tools/BlenderScripts/wild.py [--draft=FOLDER]      (with the bpy module; or blender -b --python-exit-code 1 -P tools/BlenderScripts/wild.py -- [the same])

Writes Resources/Wild/Bush.fbx, BerryBush.fbx and Mushroom.fbx with Look_1 to Look_6 each, and Far_1 to Far_6 in those of the bushes: the same, rough, for
who is far away. T_Wild.png and T_Wild_Emission.png, and Textures/wild_items.png for Ui.cs: bush, bush with berries, mushroom.
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import trees  # noqa: E402
from trees import DRAFT, PREVIEWS, ROOT, bpy, light, shoot
from tree_things import portrait, save
from crops import paint
from wild_maker import LOOKS, Picture, bushes, check, joined, mushrooms

ART = os.path.join(ROOT, "Glubina", "Assets", "_Project", "Art", "Models", "Resources", "Wild")
ITEMS, SIDE = ("Bush", "BerryBush", "Mushroom"), 160


def thing(parts, name, look):
    corners, faces, uvs, colours = parts
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(c / 32 for c in corner) for corner in corners], [], faces)
    mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", np.array(uvs, np.float32).ravel())
    layer = mesh.color_attributes.new("Color", "FLOAT_COLOR", "CORNER")
    layer.data.foreach_set("color", np.column_stack([np.array(colours), np.ones(len(colours))]).astype(np.float32).ravel())
    mesh.materials.append(look)
    made = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(made)
    return made


def write(name, looks, rough, look):
    made = [thing(parts, f"{kind}_{i + 1}", look) for kind, some in (("Look", looks), ("Far", rough)) for i, parts in enumerate(some)]
    bpy.ops.object.select_all(action="DESELECT")
    for one in made:
        one.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(ART, name + ".fbx"), use_selection=True, object_types={"MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z",
                             axis_up="Y", add_leaf_bones=False, mesh_smooth_type="FACE", colors_type="LINEAR", bake_anim=False, path_mode="STRIP")
    for one in made:
        bpy.data.objects.remove(one)


if __name__ == "__main__":
    for folder in (DRAFT,) if DRAFT else (ART, PREVIEWS):
        os.makedirs(folder, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    painted = Picture()
    look = paint(painted, DRAFT or ART, "T_Wild")
    grown = bushes()
    skins = {"Bush": [b.parts(b.upper) for b in grown], "BerryBush": [joined(b.parts(b.upper), b.parts(b.berries)) for b in grown],
             "Mushroom": [(s.corners, s.faces, s.uvs, s.colours) for s in mushrooms(painted)]}
    rough = {"Bush": [b.parts(b.far) for b in grown], "BerryBush": [joined(b.parts(b.far), b.parts(b.far_berries)) for b in grown], "Mushroom": []}
    for name in skins:
        check(name, skins[name])
        if rough[name]:
            check(name + "_Far", rough[name])
        print(name, [len(p[1]) for p in skins[name]], "far", [len(p[1]) for p in rough[name]], flush=True)
        if not DRAFT:
            write(name, skins[name], rough[name], look)

    trees.SAMPLES = 24
    light()
    shown = []
    for row, name in enumerate(("Bush", "BerryBush")):
        for i in range(4):
            shown.append(thing(skins[name][i], "Shown", look))
            shown[-1].location = ((i - 1.5) * 1.5, -row * 1.6, 0)
    shoot(os.path.join(DRAFT or PREVIEWS, "preview_bushes.png"), (0.6, -9.6, 3.9), (0, -0.8, 0.3), (1600, 900), 50)
    for one in shown:
        bpy.data.objects.remove(one)
    shown = [thing(skins["Mushroom"][i], "Shown", look) for i in range(LOOKS)]
    for i, one in enumerate(shown):
        one.location = ((i % 3 - 1) * 1.15 + (i // 3) * 0.3 - 0.15, -(i // 3) * 1.0, 0)
    shoot(os.path.join(DRAFT or PREVIEWS, "preview_mushrooms.png"), (0.3, -5.6, 1.9), (0, -0.5, 0.28), (1600, 800), 52)
    for one in shown:
        bpy.data.objects.remove(one)

    bpy.data.objects.remove(bpy.data.objects["Ground"])
    sheet = np.zeros((SIDE, SIDE * 4, 4), np.float32)
    for i, name in enumerate(ITEMS):
        made, path = thing(skins[name][0], "Item", look), f"/tmp/wild_item_{i}.png"
        portrait({"corners": skins[name][0][0]}, path, (0.35, -1, 0.45))
        sheet[:, i * SIDE:(i + 1) * SIDE] = np.array(bpy.data.images.load(path).pixels[:], np.float32).reshape(SIDE, SIDE, 4)
        bpy.data.objects.remove(made)
    save(sheet, os.path.join(DRAFT or os.path.join(ROOT, "Glubina", "Assets", "Game", "Resources", "Textures"), "wild_items.png"))
