"""Pictures of the cube blocks for the bag, in their places on Textures/items.png. The boiler has none there: the game draws it itself.

Usage: blender -b --python-exit-code 1 -P tools/BlenderScripts/block_icons.py -- Glubina/Assets/Game/Resources   (after tools/assets/solid.py --icons)
"""
import math
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import bpy
import numpy as np
from mathutils import Vector

from cube_blocks import planks, stone, turf
from relief_blocks import crate, mossy_masonry, slate
from voxel_block import clear_scene

SIZE, ACROSS = 160, 12
ICONS = {1: turf, 3: stone, 29: planks, 9: slate, 81: mossy_masonry, 86: crate}
RELIEF = (9, 81, 86)


def main(resources):
    clear_scene()
    scene = bpy.context.scene
    scene.render.engine, scene.cycles.samples, scene.cycles.use_denoising = "CYCLES", 64, False
    scene.render.film_transparent, scene.view_settings.view_transform = True, "Standard"
    scene.render.resolution_x = scene.render.resolution_y = SIZE
    world = scene.world = bpy.data.worlds.new("World")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.42, 0.52, 0.68, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.75
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy, sun.data.angle, sun.data.color = 3.6, 0.1, (1, 0.93, 0.82)
    sun.rotation_euler = (math.radians(38), math.radians(8), math.radians(20))
    scene.collection.objects.link(sun)
    camera = scene.camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    camera.data.type, camera.data.ortho_scale = "ORTHO", 1.72
    way = Vector((-0.566, -0.566, 0.62)).normalized()
    camera.location, camera.rotation_euler = Vector((0.5, 0.5, 0.5)) + way * 9, (-way).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(camera)

    path = Path(resources).resolve() / "Textures" / "items.png"
    sheet = bpy.data.images.load(str(path))
    # The colour of what is clear stays as it is, and nothing is reckoned over.
    sheet.alpha_mode, sheet.colorspace_settings.name = "CHANNEL_PACKED", "Non-Color"
    wide, high = sheet.size
    pixels = np.empty(wide * high * 4, np.float32)
    sheet.pixels.foreach_get(pixels)
    pixels = pixels.reshape(high, wide, 4)
    with tempfile.TemporaryDirectory() as folder:
        for number, design in ICONS.items():
            made = design()
            made = (made if number in RELIEF else made[0]).build(folder)
            scene.render.filepath = f"{folder}/icon{number}.png"
            bpy.ops.render.render(write_still=True)
            icon = bpy.data.images.load(scene.render.filepath)
            icon.alpha_mode, icon.colorspace_settings.name = "CHANNEL_PACKED", "Non-Color"
            drawn = np.empty(SIZE * SIZE * 4, np.float32)
            icon.pixels.foreach_get(drawn)
            row, column = divmod(number, ACROSS)
            top = high - (row + 1) * SIZE
            pixels[top:top + SIZE, column * SIZE:(column + 1) * SIZE] = drawn.reshape(SIZE, SIZE, 4)
            made.hide_render = True
    sheet.pixels.foreach_set(pixels.ravel())
    sheet.filepath_raw, sheet.file_format = str(path), "PNG"
    sheet.save()


main(sys.argv[sys.argv.index("--") + 1])
