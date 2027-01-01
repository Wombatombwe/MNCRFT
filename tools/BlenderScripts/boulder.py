"""The rock that golems, brutes and the Keeper throw: one lump of broken stone with a little moss.

blender -b -P tools/BlenderScripts/boulder.py [-- --draft]
"""
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from skeleton_warrior import export, light, shoot  # noqa: E402
from voxel_beast import ART, DRAFT, PREVIEWS, Coat, blend, hewn, most, trunk  # noqa: E402
from voxel_character import Model  # noqa: E402

DARK, ROCK, LIGHT = (0.24, 0.225, 0.22), (0.42, 0.40, 0.375), (0.60, 0.57, 0.52)
PAINTS = Coat({"dark": ((0.1, 0.1, 0.1), 0.1, 1)}, 37)


def paint(c, up, t, luck):
    if c[1] + 3 * PAINTS.rough((c[0], 0, c[2]), 2.0) > 7:
        return blend((0.17, 0.27, 0.09), (0.30, 0.42, 0.13), PAINTS.rough(c, 1.6))
    spot = PAINTS.rough(c, 4.0)
    return blend(ROCK, DARK, (spot - 0.55) * 2.4) if spot > 0.55 else blend(ROCK, LIGHT, (0.5 - spot) * 2)


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    m = Model("Boulder", PAINTS, 64)
    trunk(m, "Rock", [(-8, 0, 4, 4), (-5, 0, 7, 6), (1, 0, 8, 8), (5, 1, 7, 7), (8, 1, 4, 4)], paint, None, axis=1, power=4.0)
    hewn(m, ["Rock"], 6, 5, wild=True)
    m.sparing = True
    m.build()
    os.makedirs(ART, exist_ok=True)
    m.save(ART)
    print(f"Boulder: {m.check(most(max(m.thing.dimensions)), (-0.32,) * 3, (0.32,) * 3)} triangles")
    export([m.thing], os.path.join(ART, "Boulder.fbx"), False)
    light()
    bpy.context.scene.cycles.samples = 20
    m.thing.location.z = 0.25
    shoot(os.path.join(PREVIEWS, "preview_boulder.png"), (0.9, -1.2, 0.9), (0, 0, 0.25), (600, 470), 62)
