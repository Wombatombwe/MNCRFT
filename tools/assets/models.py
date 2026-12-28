"""Builds the hand-held and world models with vertex colours and exports FBX for Unity.
Usage: models.py OUT_DIR [PREVIEW_PNG]"""
import math
import random
import sys
from pathlib import Path

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

UNIT = 1 / 16  # one voxel of a model


def linear(hex_colour):
    rgb = [int(hex_colour[k:k + 2], 16) / 255 for k in (0, 2, 4)]
    return [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb] + [1.0]


def gloss(colour):
    """Greys that are light enough are metal, saturated light colours are gems, the rest is dull."""
    r, g, b = (int(colour[k:k + 2], 16) for k in (0, 2, 4))
    high, low = max(r, g, b), min(r, g, b)
    if high - low < 26 and high > 118:
        return 0.75
    if b > r + 50 and high > 150:
        return 0.9
    return 0.1


def model(name, boxes, bevel=0.12, pivot=(0, 0, 0)):
    """boxes: (x0, y0, z0, x1, y1, z1, colour) in voxels, Z up. The model turns about the pivot.
    Every box is cut into small faces that differ a little in tone; hollows are darker and edges are worn."""
    luck = random.Random(name)
    verts, faces, tones, corners, bent = [], [], [], [], []
    for box in boxes:
        low, high, colour = box[:3], box[3:6], linear(box[6])
        shine, hot = gloss(box[6]), colour[0] > 0.78
        size = [high[k] - low[k] for k in range(3)]
        # Rounded like a pebble, thin things only a little.
        r = min(1.7, (0.4 if bevel > 0.1 else 0.22) * min(size)) if bevel else 0
        # Where the faces are cut: three times over the rounding, evenly between.
        lines = []
        for k in range(3):
            inner = size[k] - 2 * r
            parts = min(12, max(1, math.ceil(inner / 1.2)))
            lines.append(([0, r * 0.29, r] if r else [0]) + [r + inner * n / parts for n in range(1, parts)] + ([size[k] - r, size[k] - r * 0.29, size[k]] if r else [size[k]]))
        cuts = [len(line) - 1 for line in lines]
        known = {}

        def corner(place):
            if place not in known:
                known[place] = len(verts)
                p = Vector([lines[k][place[k]] for k in range(3)])
                core = Vector([min(max(p[k], r), size[k] - r) for k in range(3)])
                away = p - core
                if r and away.length > 1e-6:
                    p = core + away.normalized() * r
                    bent.append(away.normalized())
                else:
                    bent.append(None)
                if len(box) > 7:
                    # Narrower towards the top.
                    p[0] = size[0] / 2 + (p[0] - size[0] / 2) * (1 + (box[7] - 1) * p[2] / size[2])
                verts.append(tuple(low[k] + p[k] for k in range(3)))
            return known[place]
        for axis in range(3):
            u, v = (axis + 1) % 3, (axis + 2) % 3
            for end in (0, cuts[axis]):
                for i in range(cuts[u]):
                    for j in range(cuts[v]):
                        ring = []
                        for a, b in ((0, 0), (1, 0), (1, 1), (0, 1)):
                            place = [0, 0, 0]
                            place[axis], place[u], place[v] = end, i + a, j + b
                            ring.append(corner(tuple(place)))
                        if not end:
                            ring.reverse()
                        edge = r and (i in (0, 1, cuts[u] - 2, cuts[u] - 1) or j in (0, 1, cuts[v] - 2, cuts[v] - 1)) and min(size) > 1.5
                        tone = 1.0 if hot else luck.gauss(1.0, 0.03) * (1.06 if edge else 0.98)
                        faces.append(ring)
                        tones.append(([c * tone for c in colour[:3]], 1 - shine, hot))
    # How open each corner is, seen from the corner itself.
    tree = BVHTree.FromPolygons(verts, faces)
    normals = []
    for ring in faces:
        a, b, c = (Vector(verts[n]) for n in ring[:3])
        normals.append((b - a).cross(c - a).normalized())
    rays = [Vector((math.cos(n * 2.4) * math.sqrt(1 - z * z), math.sin(n * 2.4) * math.sqrt(1 - z * z), z)) for n, z in ((n, 0.12 + 0.86 * (n + 0.5) / 14) for n in range(14))]
    open_at = {}
    for ring, normal, (_, _, hot) in zip(faces, normals, tones):
        turn = Vector((0, 0, 1)).rotation_difference(normal)
        for n in ring:
            key = (n, tuple(round(c) for c in normal))
            if key not in open_at:
                start = Vector(verts[n]) + normal * 0.05
                start += (sum((Vector(verts[m]) for m in ring), Vector()) / 4 - Vector(verts[n])) * 0.08
                hits = 0.0
                for ray in rays:
                    away = tree.ray_cast(start, turn @ ray, 7)[3]
                    if away is not None:
                        hits += 1 - away / 7
                open_at[key] = 1 - 0.75 * hits / len(rays)
            corners.append(1.0 if hot else open_at[key])
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple((a - b) * UNIT for a, b in zip(v, pivot)) for v in verts], [], faces)
    layer = mesh.color_attributes.new("Color", "BYTE_COLOR", "CORNER")
    for poly, (colour, dull, _) in zip(mesh.polygons, tones):
        poly.use_smooth = True
        for i in poly.loop_indices:
            layer.data[i].color = [min(1, c * corners[i]) for c in colour] + [dull]
    # Bent where the shape is round, straight elsewhere.
    mesh.normals_split_custom_set([bent[n] or normal for ring, normal in zip(faces, normals) for n in ring])
    obj = bpy.data.objects.new(name, mesh)
    obj.location = [p * UNIT for p in pivot]
    bpy.context.collection.objects.link(obj)
    material = bpy.data.materials.get("VertexColour") or vertex_material()
    mesh.materials.append(material)
    return obj


def vertex_material():
    material = bpy.data.materials.new("VertexColour")
    material.use_nodes = True
    nodes = material.node_tree.nodes
    shader = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Roughness"].default_value = 0.8
    colour = nodes.new("ShaderNodeVertexColor")
    colour.layer_name = "Color"
    material.node_tree.links.new(colour.outputs["Color"], shader.inputs["Base Color"])
    return material


def pickaxe(name, dark, mid, light):
    wood, wood_dark = "8a5f37", "6b4828"
    boxes = [(-0.5, -0.5, 0, 0.5, 0.5, 13, wood), (-0.7, -0.7, 0, 0.7, 0.7, 3, wood_dark)]
    boxes += [(-1.2, -1, 11, 1.2, 1, 13.5, dark)]
    for side in (-1, 1):
        for a, b, z0, z1, half, colour in ((1.2, 3.5, 11.6, 13.4, 0.8, mid), (3.5, 5.5, 11, 12.8, 0.65, mid), (5.5, 7, 10, 12, 0.45, light)):
            boxes.append((min(side * a, side * b), -half, z0, max(side * a, side * b), half, z1, colour))
    return model(name, boxes)


def lamp():
    metal, dark, glass = "7c6a45", "4b4030", "ffd27a"
    boxes = [(-2.7, -2.7, 0, 2.7, 2.7, 0.5, dark), (-2.4, -2.4, 0.5, 2.4, 2.4, 1.2, metal), (-0.45, -0.45, 1.2, 0.45, 0.45, 3.4, "fff6d0"), (-1.7, -1.7, 1.2, 1.7, 1.7, 5.8, glass),
             (-2.5, -2.5, 5.8, 2.5, 2.5, 6.4, metal), (-2.8, -2.8, 6.3, 2.8, 2.8, 6.8, dark), (-1.9, -1.9, 6.8, 1.9, 1.9, 7.4, metal), (-1.2, -1.2, 7.4, 1.2, 1.2, 8, dark)]
    # Thin bars before the glass.
    for side in (-1, 1):
        boxes += [(-0.15, side * 1.85 - 0.12, 1.2, 0.15, side * 1.85 + 0.12, 5.8, dark), (side * 1.85 - 0.12, -0.15, 1.2, side * 1.85 + 0.12, 0.15, 5.8, dark),
                  (-1.8, side * 1.85 - 0.1, 3.4, 1.8, side * 1.85 + 0.1, 3.7, dark), (side * 1.85 - 0.1, -1.8, 3.4, side * 1.85 + 0.1, 1.8, 3.7, dark)]
    for x in (-1, 1):
        for y in (-1, 1):
            boxes.append((x * 2.1 - 0.3, y * 2.1 - 0.3, 1.2, x * 2.1 + 0.3, y * 2.1 + 0.3, 5.8, dark))
        boxes.append((x * 1.9 - 0.25, -0.25, 6.8, x * 1.9 + 0.25, 0.25, 10.2, dark))
    boxes.append((-2.15, -0.25, 10.2, 2.15, 0.25, 10.7, dark))
    return model("Lamp", boxes)


def torch():
    return model("Torch", [(-0.8, -0.8, 0, 0.8, 0.8, 8, "7a5230"), (-1, -1, 7.5, 1, 1, 9, "3a2a20"),
                           (-0.95, -0.95, 6.2, 0.95, 0.95, 6.7, "b59a6a"), (-0.95, -0.95, 5.2, 0.95, 0.95, 5.5, "b59a6a"), (-1.15, -1.15, 8.7, 1.15, 1.15, 9.1, "4a4d55"),
                           (-0.9, -0.9, 9, 0.9, 0.9, 10.6, "ff9a2e"), (-0.5, -0.5, 10.6, 0.5, 0.5, 11.8, "fff0a8")])


def sword(name, dark, mid, light):
    boxes = [(-0.55, -0.5, 0.2, 0.55, 0.5, 3.6, "4a2e1c")]
    boxes += [(-0.65, -0.6, z, 0.65, 0.6, z + 0.35, "7a5230") for z in (0.6, 1.3, 2.0, 2.7)]
    boxes += [(-0.9, -0.75, -1, 0.9, 0.75, 0.2, dark), (-0.5, -0.9, -0.75, 0.5, 0.9, -0.05, light),
              (-2.2, -0.6, 3.6, 2.2, 0.6, 4.4, dark), (-1.1, -0.85, 3.4, 1.1, 0.85, 4.8, dark), (-0.5, -1, 3.75, 0.5, 1, 4.45, light)]
    for side in (-1, 1):
        x = sorted((side * 2.0, side * 2.9))
        boxes.append((x[0], -0.5, 3.8, x[1], 0.5, 5.3, dark))
    # A bright blade with a darker hollow down the middle, both ending in one point.
    boxes += [(-1.2, -0.14, 4.6, 1.2, 0.14, 12.2, light), (-1.2, -0.14, 12.1, 1.2, 0.14, 16.2, light, 0.06),
              (-0.72, -0.24, 4.6, 0.72, 0.24, 12.2, mid), (-0.72, -0.24, 12.1, 0.72, 0.24, 15, mid, 0.06), (-0.2, -0.31, 4.6, 0.2, 0.31, 11, dark)]
    return model(name, boxes, 0.08)


def bow(name, dark, mid, light):
    """Held upright, the arrow points towards -Y."""
    boxes = [(-0.7, -0.8, 6, 0.7, 0.8, 10, "5a3a24")]
    for side in (-1, 1):
        for a, b, y, colour in ((2, 5, 0.2, mid), (5, 7.2, 1.2, mid), (7.2, 8.8, 2.6, dark), (8.8, 9.8, 3.6, light)):
            z0, z1 = sorted((8 + side * a, 8 + side * b))
            boxes.append((-0.5, y - 0.8, z0, 0.5, y + 0.8, z1, colour))
    boxes += [(-0.12, 4, -1.6, 0.12, 4.25, 17.6, "e6dfd0"), (-0.22, -4.6, 8.8, 0.22, 4.2, 9.2, "a3794e"), (-0.5, -5.8, 8.5, 0.5, -4.6, 9.5, "c9ced6")]
    return model(name, boxes)


def staff(name, claw, gem, core):
    boxes = [(-0.55, -0.55, -3, 0.55, 0.55, 12.5, "5c4030"), (-0.8, -0.8, 11.4, 0.8, 0.8, 12.6, claw),
             (-1.1, -1.1, 13.2, 1.1, 1.1, 15.6, gem), (-0.7, -0.7, 15.6, 0.7, 0.7, 16.6, core)]
    for x, y in ((-1, 0), (1, 0), (0, -1), (0, 1)):
        boxes.append((x * 1.5 - 0.35, y * 1.5 - 0.35, 12.2, x * 1.5 + 0.35, y * 1.5 + 0.35, 15, claw))
    return model(name, boxes)


def hammer(name, dark, mid, light):
    return model(name, [(-0.55, -0.55, 0, 0.55, 0.55, 14, "5a3a24"), (-0.8, -0.8, -0.8, 0.8, 0.8, 0.6, dark), (-3.6, -1.9, 11, 3.6, 1.9, 15, mid),
                        (-4.4, -2.2, 10.7, -3.2, 2.2, 15.3, dark), (3.2, -2.2, 10.7, 4.4, 2.2, 15.3, light), (-0.9, -2.1, 10.8, 0.9, 2.1, 15.2, dark)])


def crossbow(name, dark, mid, light):
    """Lies flat, the bolt points towards -Y."""
    boxes = [(-0.7, -5, 0, 0.7, 6, 1.4, "5a3a24"), (-0.6, 3, -2.4, 0.6, 4.6, 0, "4a2f1d"), (-0.9, -6, -0.2, 0.9, -4.6, 1.6, dark)]
    for side in (-1, 1):
        for a, b, y, colour in ((0.8, 3.4, -5, mid), (3.4, 5.6, -4.2, mid), (5.6, 7.2, -3.2, light)):
            boxes.append((min(side * a, side * b), y - 0.6, 0.3, max(side * a, side * b), y + 0.6, 1.2, colour))
        boxes.append((min(0, side * 7), 0.4, 0.9, max(0, side * 7), 0.65, 1.1, "e6dfd0"))
    boxes += [(-0.22, -7, 1.4, 0.22, 0.6, 1.8, "a3794e"), (-0.5, -8.2, 1.1, 0.5, -7, 2.1, "c9ced6")]
    return model(name, boxes)


def wand(name, claw, gem, core):
    return model(name, [(-0.45, -0.45, 0, 0.45, 0.45, 8, "4a3448"), (-0.7, -0.7, -0.5, 0.7, 0.7, 1.8, claw), (-0.75, -0.75, 7.4, 0.75, 0.75, 8.4, claw),
                        (-0.6, -0.6, 8.4, 0.6, 0.6, 10.6, gem), (-0.3, -0.3, 10.6, 0.3, 0.3, 11.8, core)])


def bomb(name, dark, mid, light):
    """The middle of the ball is the origin."""
    return model(name, [(-2.4, -2.4, -2.4, 2.4, 2.4, 2.4, mid), (-2.7, -1.5, -1.5, 2.7, 1.5, 1.5, mid), (-1.5, -2.7, -1.5, 1.5, 2.7, 1.5, mid),
                        (-2.55, -2.55, -0.5, 2.55, 2.55, 0.5, dark), (-0.9, -0.9, 2.4, 0.9, 0.9, 3.4, light),
                        (-0.25, -0.25, 3.4, 0.25, 0.25, 5, "c9b48a"), (-0.5, -0.5, 5, 0.5, 0.5, 6, "ffb040")], 0.35)


def arrow():
    return model("Arrow", [(-0.25, -5, -0.25, 0.25, 5, 0.25, "a3794e"), (-0.6, -6.4, -0.6, 0.6, -5, 0.6, "d8dde4"),
                           (-0.9, 3.4, -0.1, 0.9, 5.4, 0.1, "e8e2d4"), (-0.1, 3.4, -0.9, 0.1, 5.4, 0.9, "e8e2d4")], 0.05)


def bolt():
    return model("Bolt", [(-1.6, -1.6, -1.6, 1.6, 1.6, 1.6, "7fd4ff"), (-1, -2.4, -1, 1, 2.8, 1, "e6f8ff"), (-0.6, 2.8, -0.6, 0.6, 5, 0.6, "7fd4ff")], 0.4)


def flame():
    return model("Flame", [(-4, -4, 0, 4, 4, 3, "e8641e"), (-3, -3, 3, 2.4, 2.6, 6, "ff8a2a"),
                           (-1.6, -2, 6, 2, 1.4, 9, "ffb547"), (-0.8, -0.8, 9, 0.8, 0.8, 11.5, "fff0a8")], 0.3)


# Creatures look towards -Y. Parts called Leg and Arm swing about their own pivot in the game;
# A and B swing in turn.
def crawler():
    shell, belly, limb, eye = "3b2f4a", "5a4668", "2a2234", "ffb04a"
    parts = [model("Crawler_Body", [(-4, -4, 5, 4, 7, 10, shell), (-3, -2, 10, 3, 5, 12, belly), (-2.6, -8, 5.5, 2.6, -4, 10, belly),
                                    (-2.2, -8.3, 7.6, -0.8, -7.9, 9, eye), (0.8, -8.3, 7.6, 2.2, -7.9, 9, eye),
                                    (-2.2, -9.4, 5.6, -1.2, -8, 6.6, "d8cfc0"), (1.2, -9.4, 5.6, 2.2, -8, 6.6, "d8cfc0")], 0.3)]
    for n, (side, y) in enumerate(((-1, -3), (1, -3), (1, 5), (-1, 5))):
        x = side * 4.6
        parts.append(model(f"Crawler_Leg{'AB'[n % 2]}{n}", [(x - 0.9, y - 0.9, 0, x + 0.9, y + 0.9, 7, limb)], 0.2, (x, y, 7)))
    return parts


def spitter():
    skin, dark, sack, eye = "5d6b45", "3f4a30", "a8d94a", "ffc04a"
    parts = [model("Spitter_Body", [(-3, -2, 9, 3, 3, 17, skin), (-3.6, -4, 16, 3.6, 3, 22, skin), (-2.6, -4.6, 17, 2.6, -3.6, 19, dark),
                                    (-2.4, -4.4, 20, -1, -3.9, 21.4, eye), (1, -4.4, 20, 2.4, -3.9, 21.4, eye),
                                    (-2.6, 3, 10, 2.6, 7, 16, sack), (-1.6, 7, 11.5, 1.6, 8.2, 14.5, sack)], 0.3)]
    for side, name in ((-1, "A"), (1, "B")):
        x = side * 1.8
        parts.append(model(f"Spitter_Leg{name}", [(x - 1.1, -1, 0, x + 1.1, 1.4, 9, dark)], 0.2, (x, 0, 9)))
        x = side * 3.8
        parts.append(model(f"Spitter_Arm{'BA'[side > 0]}", [(x - 0.7, -0.8, 9.5, x + 0.7, 0.8, 15.5, dark)], 0.2, (x, 0, 15.5)))
    return parts


def brute():
    rock, dark, light, eye = "57534f", "3a3735", "76716b", "ff8a3a"
    parts = [model("Brute_Body", [(-6, -4, 11, 6, 4, 23, rock), (-6.8, -4.6, 19, 6.8, 4.6, 24.5, light), (-3, -6, 22, 3, 0.5, 29, rock),
                                  (-2.2, -6.4, 25.4, -0.8, -5.9, 26.8, eye), (0.8, -6.4, 25.4, 2.2, -5.9, 26.8, eye),
                                  (-1.2, -4.4, 14, 1.2, -3.9, 17, eye), (-3, -6.5, 27.4, 3, -4, 28.4, dark)], 0.4)]
    for side, name in ((-1, "A"), (1, "B")):
        x = side * 3.2
        parts.append(model(f"Brute_Leg{name}", [(x - 2.1, -2.2, 0, x + 2.1, 2.2, 11, dark)], 0.3, (x, 0, 11)))
        x = side * 8.6
        parts.append(model(f"Brute_Arm{'BA'[side > 0]}", [(x - 1.8, -2, 9, x + 1.8, 2, 22.5, rock), (x - 2.4, -2.6, 5.5, x + 2.4, 2.6, 10, light)], 0.3, (x, 0, 21.5)))
    return parts


def flyer():
    """Wings are arms: the game flaps them about the shoulder."""
    fur, dark, skin, eye = "4a3346", "2d1f2e", "a8506a", "ffd04a"
    parts = [model("Flyer_Body", [(-2.4, -3, 2.4, 2.4, 4, 7, fur), (-2, -6, 3.6, 2, -3, 8, fur), (-1.2, -6.8, 3.8, 1.2, -6, 5.4, dark),
                                  (-1.7, -6.3, 5.8, -0.6, -5.9, 7, eye), (0.6, -6.3, 5.8, 1.7, -5.9, 7, eye),
                                  (-2.2, -4.6, 7.8, -0.9, -3.8, 11, dark), (0.9, -4.6, 7.8, 2.2, -3.8, 11, dark),
                                  (-1, 4, 3.6, 1, 7, 5, dark), (-1.6, -1, 0.8, -0.8, 0, 2.6, "d8cfc0"), (0.8, -1, 0.8, 1.6, 0, 2.6, "d8cfc0"),
                                  (-0.9, -6.7, 2.9, -0.4, -6.3, 3.9, "e8e2d4"), (0.4, -6.7, 2.9, 0.9, -6.3, 3.9, "e8e2d4")], 0.3)]
    for side, name in ((-1, "A"), (1, "B")):
        def wing(a, b, *rest):
            return (min(side * a, side * b), rest[0], rest[1], max(side * a, side * b), rest[2], rest[3], rest[4])
        parts.append(model(f"Flyer_Arm{name}", [wing(2, 12.5, -2.6, 5.6, -1.6, 6.6, dark), wing(2.2, 6, -1.8, 5.8, 4.6, 6.2, skin),
                                                wing(6, 9.2, -1.8, 5.8, 3.4, 6.2, skin), wing(9.2, 12, -1.8, 5.8, 1.8, 6.2, skin),
                                                wing(5.7, 6.3, -1.8, 5.6, 5.2, 6.4, dark), wing(9, 9.5, -1.8, 5.6, 4, 6.4, dark)], 0.12, (side * 2.2, 0, 6)))
    return parts


def blaster():
    skin, dark, wood, hoop, fire = "8a5a34", "4a2f1e", "9a6a3c", "5c6068", "ffb040"
    parts = [model("Blaster_Body", [(-2.8, -2.4, 5, 2.8, 2, 12, skin), (-2.6, -4.4, 11, 2.6, 0.4, 15.6, skin), (-2.8, -4.7, 14.6, 2.8, -2.4, 15.8, dark),
                                    (-1.9, -4.8, 13, -0.7, -4.3, 14.2, fire), (0.7, -4.8, 13, 1.9, -4.3, 14.2, fire), (-1.6, -4.7, 11.4, 1.6, -4.3, 12.1, dark),
                                    (-3.9, 2, 5.6, 3.9, 9, 15, wood), (-3.2, 1.6, 5, 3.2, 9.5, 15.6, wood),
                                    (-4.1, 1.6, 7, 4.1, 9.7, 8, hoop), (-4.1, 1.6, 12.6, 4.1, 9.7, 13.6, hoop), (-1.6, 9.4, 9, 1.6, 9.9, 11.8, "d8402a"),
                                    (-0.35, 5.2, 15.6, 0.35, 5.9, 18, "c9b48a")], 0.25)]
    parts.append(model("Blaster_Fuse", [(-0.9, 4.7, 18, 0.9, 6.4, 19.8, "ffb040"), (-0.5, 5, 19.8, 0.5, 6, 21, "fff0a8")], 0.2))
    for side, name in ((-1, "A"), (1, "B")):
        x = side * 1.7
        parts.append(model(f"Blaster_Leg{name}", [(x - 1.1, -1.2, 0, x + 1.1, 1.2, 5.4, dark)], 0.2, (x, 0, 5.4)))
        x = side * 3.6
        parts.append(model(f"Blaster_Arm{'BA'[side > 0]}", [(x - 0.8, -1, 6, x + 0.8, 1, 11.6, dark)], 0.2, (x, 0, 11.2)))
    return parts


def shade():
    """Night itself: a hood, long arms, tatters for legs."""
    dark, mid, eye = "17131f", "2a2338", "f2c4ff"
    parts = [model("Shade_Body", [(-3, -2, 7, 3, 2, 18, dark), (-3.6, -2.6, 15, 3.6, 2.6, 19, mid), (-2.8, -3, 18.6, 2.8, 2.6, 24, dark),
                                  (-3.2, -1.6, 22.6, 3.2, 3.2, 25, mid), (-1.4, 1, 25, 1.4, 4.4, 26.4, mid),
                                  (-2, -3.4, 20.6, -0.7, -2.9, 21.6, eye), (0.7, -3.4, 20.6, 2, -2.9, 21.6, eye),
                                  (-3.8, -1, 4, -2, 1.4, 9, mid), (2, -1.4, 3.4, 3.8, 1, 9, mid), (-1, 0.8, 3, 1, 2.6, 9, mid)], 0.2)]
    for side, name in ((-1, "A"), (1, "B")):
        x = side * 1.6
        parts.append(model(f"Shade_Leg{name}", [(x - 1, -1, 0, x + 1, 1, 7.4, dark)], 0.15, (x, 0, 7.4)))
        x = side * 4.4
        parts.append(model(f"Shade_Arm{'BA'[side > 0]}", [(x - 0.8, -0.8, 5, x + 0.8, 0.8, 18, dark), (x - 1.1, -1.8, 2.6, x - 0.4, 0.2, 5.4, mid), (x + 0.4, -1.8, 2.6, x + 1.1, 0.2, 5.4, mid)], 0.15, (x, 0, 17.4)))
    return parts


def keeper():
    rock, dark, light, fire, core = "6b6478", "453f52", "8d8598", "ff7a2e", "ffd08a"
    body = [(-11, -7, 20, 11, 7, 40, rock), (-13, -8, 33, 13, 8, 43, light), (-8, -6, 17, 8, 6, 21, dark), (-6, -10, 40, 6, 2, 50, rock),
            (-6.6, -10.6, 46.5, 6.6, -8, 49, dark), (-4.6, -10.5, 43.6, -1.4, -9.6, 45.8, fire), (1.4, -10.5, 43.6, 4.6, -9.6, 45.8, fire),
            (-3, -10.4, 41, 3, -9.8, 41.8, fire), (-3.4, -8.6, 27, 3.4, -6.8, 34, fire), (-1.8, -9, 28.6, 1.8, -8.4, 32.4, core),
            (-7.6, -7.5, 23, -6.6, -6.8, 32, fire), (6.6, -7.5, 23, 7.6, -6.8, 32, fire)]
    for side in (-1, 1):
        for x0, x1, z0, z1 in ((6, 8.5, 47, 50), (8, 10, 49, 53), (9, 10.6, 52, 56)):
            body.append((min(side * x0, side * x1), -5, z0, max(side * x0, side * x1), -2.4, z1, light))
        body.append((side * 11 - 2.4, -3, 42.5, side * 11 + 2.4, 3, 46, dark))
    parts = [model("Keeper_Body", body, 0.5)]
    for side, name in ((-1, "A"), (1, "B")):
        x = side * 5.6
        parts.append(model(f"Keeper_Leg{name}", [(x - 4, -4.4, 0, x + 4, 4.4, 8, light), (x - 3.2, -3.4, 8, x + 3.2, 3.4, 20, dark)], 0.4, (x, 0, 20)))
        x = side * 16.4
        parts.append(model(f"Keeper_Arm{'BA'[side > 0]}", [(x - 3.2, -3.6, 21, x + 3.2, 3.6, 41, rock), (x - 4.6, -5, 9, x + 4.6, 5, 21, light),
                                                           (x - 4.8, -5.2, 13, x + 4.8, 5.2, 14.4, fire)], 0.4, (x, 0, 39)))
    return parts


def gnome(name, coat, coat_dark, hat, beard, extra, right=(), left=()):
    """Extra boxes belong to the body, right and left to the arms."""
    skin = "d9a07a"
    parts = [model(f"{name}_Body", [(-3.4, -2.4, 4, 3.4, 2.4, 11, coat), (-3.7, -2.7, 5.4, 3.7, 2.7, 6.6, "3a2a20"), (-0.8, -3, 5.2, 0.8, -2.6, 6.8, "e0b04a"),
                                    (-2.8, -2.8, 11, 2.8, 2.4, 15.4, skin), (-0.8, -3.8, 12.4, 0.8, -2.8, 13.8, "c98560"),
                                    (-2, -3, 13.6, -1, -2.7, 14.5, "1c1c22"), (1, -3, 13.6, 2, -2.7, 14.5, "1c1c22"),
                                    (-2.6, -3.5, 8, 2.6, -2.5, 12.4, beard), (-1.6, -3.7, 6.6, 1.6, -2.5, 8, beard),
                                    (-3.4, -3.3, 15.2, 3.4, 3, 16.6, coat_dark), (-2.6, -2.4, 16.6, 2.6, 2.4, 18.8, hat), (-1.6, -1.2, 18.8, 1.6, 2, 20.6, hat), *extra], 0.25)]
    for side, letter, held in ((-1, "A", right), (1, "B", left)):
        x = side * 1.7
        parts.append(model(f"{name}_Leg{letter}", [(x - 1.4, -1.8, 0, x + 1.4, 1.6, 4.4, "3a2a20")], 0.2, (x, 0, 4)))
        x = side * 4.4
        parts.append(model(f"{name}_Arm{'BA'[side > 0]}", [(x - 1, -1.2, 5.6, x + 1, 1.2, 10.8, coat_dark), (x - 1, -1.2, 4.2, x + 1, 1.2, 5.6, skin), *held], 0.2, (x, 0, 10.2)))
    return parts


def gnomes():
    trader = gnome("Trader", "5a3f6e", "43305a", "c98a2e", "d8d0c4",
                   [(-4.6, 2.4, 4.6, 4.6, 7.4, 13.6, "7a5230"), (-5, 2.6, 9, 5, 7.8, 10.4, "4a2f1d"), (-4, 3, 13.6, 4, 7, 16, "8a6a44"),
                    (-6.4, 4, 13.8, -5.4, 5, 19, "4a2f1d"), (4.6, 4, 6, 6.2, 6, 8.4, "4fc4d8"), (-6, 3.6, 5.6, -4.6, 6, 8, "aab0b8")],
                   [(-5.6, -4.6, 1.4, -3.2, -2.2, 4.2, "ffd27a"), (-5.8, -4.8, 4.2, -3, -2, 4.8, "4b4030"), (-5.8, -4.8, 0.8, -3, -2, 1.4, "4b4030")])
    buried = gnome("Gnome", "8a4a34", "6b3828", "a83a2e", "c07a3a", [])
    # The crossbow lies along the arm, which the game raises to aim.
    archer = gnome("GnomeArcher", "3f6b45", "2f5236", "3f7a4a", "c07a3a", [(-2, 2.4, 6, 2, 4.4, 12, "6b4828"), (-1, 3, 12, -0.4, 3.6, 14, "e8e2d4"), (0.4, 3, 12, 1, 3.6, 14, "e8e2d4")],
                   [(-4.9, -2, -2.4, -3.9, -1, 5, "8a5f37"), (-8, -2.2, -1.6, -0.8, -1.2, -0.6, "9aa0a8"), (-4.6, -2.4, -4, -4.2, -2, 0, "d8dde4")])
    return trader, buried, archer


def cursed_chest():
    wood, dark, metal, glow = "3a2436", "24162a", "6b5a78", "b44aff"
    return [model("CursedChest", [(-7, -5, 0, 7, 5, 7, wood), (-7.3, -5.3, 0, 7.3, 5.3, 1.2, dark), (-7.3, -5.3, 7, 7.3, 5.3, 8, glow),
                                  (-7, -5, 8, 7, 5, 11, wood), (-6.4, -4, 11, 6.4, 4, 12.4, dark),
                                  *[(x - 0.8, -5.5, 0, x + 0.8, 5.5, 7, metal) for x in (-5, 5)], *[(x - 0.8, -5.5, 8, x + 0.8, 5.5, 12.6, metal) for x in (-5, 5)],
                                  (-1.8, -6, 5, 1.8, -5, 10, metal), (-0.8, -6.4, 6.4, 0.8, -6, 8.6, glow)], 0.25)]


def spikes():
    boxes = [(-7.5, -7.5, 0, 7.5, 7.5, 1, "5c4030"), (-7.5, -0.8, 0.6, 7.5, 0.8, 1.5, "3f4148"), (-0.8, -7.5, 0.6, 0.8, 7.5, 1.5, "3f4148")]
    for x in (-5, 0, 5):
        for y in (-5, 0, 5):
            boxes += [(x - 1.1, y - 1.1, 1, x + 1.1, y + 1.1, 3, "6d727b"), (x - 0.75, y - 0.75, 3, x + 0.75, y + 0.75, 5.2, "9aa0a8"), (x - 0.35, y - 0.35, 5.2, x + 0.35, y + 0.35, 7, "e2e6ea")]
    return [model("Spikes", boxes, 0.15)]


def keg():
    wood, dark, hoop = "8a4a2e", "6a3622", "3f4148"
    boxes = [(-5, -5, 0, 5, 5, 13, wood), (-6, -3.4, 0.4, 6, 3.4, 12.6, wood), (-3.4, -6, 0.4, 3.4, 6, 12.6, wood),
             (-5.6, -5.6, 5, 5.6, 5.6, 8, dark), (-2, -6.3, 5, 2, -5.6, 8, "ffb040"), (-2, 5.6, 5, 2, 6.3, 8, "ffb040"),
             (-1, -1, 13, 1, 1, 13.8, hoop), (-0.3, -0.3, 13.8, 0.3, 0.3, 15.4, "c9b48a"), (-0.6, -0.6, 15.2, 0.6, 0.6, 16, "ffb040")]
    for z in (2, 10.2):
        boxes += [(-5.3, -5.3, z, 5.3, 5.3, z + 1.2, hoop), (-6.3, -3.6, z, 6.3, 3.6, z + 1.2, hoop), (-3.6, -6.3, z, 3.6, 6.3, z + 1.2, hoop)]
    return [model("Keg", boxes, 0.25)]


def turret():
    wood, dark, iron, light = "7a5230", "4a2f1d", "6d727b", "aab0b8"
    base = [(-7, -7, 0, 7, 7, 1.6, dark), (-1.8, -1.8, 1.6, 1.8, 1.8, 7.4, wood), (-2.6, -2.6, 6.6, 2.6, 2.6, 7.8, iron)]
    for x, y in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
        base.append((x * 4 - 1.6, y * 4 - 1.6, 1.6, x * 4 + 1.6, y * 4 + 1.6, 3.4, wood))
    head = [(-1.6, -6.5, 8, 1.6, 6, 10.6, wood), (-2.2, 2, 7.8, 2.2, 5, 11.4, iron), (-0.35, -8.6, 10.6, 0.35, 2, 11.3, "a3794e"), (-0.7, -9.8, 10.3, 0.7, -8.4, 11.6, "e2e6ea")]
    for side in (-1, 1):
        for a, b, y in ((1, 4, -6), (4, 6.4, -4.8), (6.4, 7.8, -3.2)):
            head.append((min(side * a, side * b), y - 0.8, 8.6, max(side * a, side * b), y + 0.8, 10.2, light if a > 5 else iron))
        head.append((min(0, side * 7.4), 1.2, 10.4, max(0, side * 7.4), 1.55, 10.8, "e6dfd0"))
    return [model("Turret_Base", base, 0.2), model("Turret_Head", head, 0.2)]


def swing(obj):
    """Pickaxe strike: wind up, hit, recover. the +X tip goes forward and down. 12 frames at 30 fps, loops while mining."""
    obj.rotation_mode = "XYZ"
    for frame, degrees in ((1, 0), (4, -28), (7, 62), (9, 48), (13, 0)):
        obj.rotation_euler = (0, math.radians(degrees), 0)
        obj.keyframe_insert("rotation_euler", frame=frame)
    obj.animation_data.action.name = "Swing"


def export(objects, path, animated):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(
        filepath=str(path), use_selection=True, apply_scale_options="FBX_SCALE_ALL", object_types={"MESH"},
        use_mesh_modifiers=True, colors_type="SRGB", bake_anim=animated, bake_anim_use_all_actions=False,
        bake_anim_use_nla_strips=False, axis_forward="-Z", axis_up="Y")


def preview(objects, path):
    scene = bpy.context.scene
    for i, obj in enumerate(objects):
        obj.animation_data_clear()
        obj.rotation_euler = (0, 0, math.radians(25))
        obj.location = ((i - (len(objects) - 1) / 2) * 0.95, 0, 0)
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    camera.data.type, camera.data.ortho_scale = "ORTHO", 5
    camera.location, camera.rotation_euler = (0, -6, 2.2), (math.radians(73), 0, 0)
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy, sun.rotation_euler = 3, (math.radians(45), math.radians(20), 0)
    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    next(n for n in world.node_tree.nodes if n.type == "BACKGROUND").inputs[0].default_value = (0.15, 0.17, 0.22, 1)
    for obj in (camera, sun):
        scene.collection.objects.link(obj)
    scene.world, scene.camera = world, camera
    scene.render.engine, scene.cycles.device, scene.cycles.samples = "CYCLES", "CPU", 24
    scene.render.resolution_x, scene.render.resolution_y = 1000, 360
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


def main(out, picture=None):
    out.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = 30
    bpy.context.scene.frame_start, bpy.context.scene.frame_end = 1, 13
    picks = [pickaxe("PickStone", "4d5058", "686d76", "8d929b"), pickaxe("PickIron", "7a7f88", "aab0b8", "e2e6ea"),
             pickaxe("PickCrystal", "2a7f96", "4fc4d8", "d4fbff")]
    swords = [sword("SwordStone", "4d4038", "7d828b", "a3a8b0"), sword("SwordIron", "5c4a2e", "b4bac2", "eef1f4"),
              sword("SwordCrystal", "2b3f55", "4fc4d8", "d4fbff")]
    swords += [hammer("HammerStone", "4d5058", "6d727b", "8d929b"), hammer("HammerIron", "5c4a2e", "aab0b8", "e2e6ea"),
               hammer("HammerCrystal", "2b3f55", "3fa8c0", "d4fbff")]
    for obj in picks + swords:
        swing(obj)
    others = [lamp(), torch(), flame(), arrow(), bolt(),
              bow("BowStone", "5a3a24", "8a5f37", "a87a4a"), bow("BowIron", "5c6068", "9aa0a8", "e2e6ea"), bow("BowCrystal", "2a5f7f", "4fc4d8", "d4fbff"),
              staff("StaffStone", "6b4828", "ff9a3c", "ffe0a0"), staff("StaffIron", "9aa0a8", "ff7a5a", "ffe6d8"),
              staff("StaffCrystal", "2a7f96", "e0c8ff", "ffffff"),
              crossbow("CrossbowStone", "4d4038", "8a5f37", "a87a4a"), crossbow("CrossbowIron", "5c6068", "9aa0a8", "e2e6ea"),
              crossbow("CrossbowCrystal", "2a5f7f", "4fc4d8", "d4fbff"),
              wand("WandStone", "6b4828", "ffc23c", "fff0b0"), wand("WandIron", "9aa0a8", "ffd84a", "fff6c8"), wand("WandCrystal", "2a7f96", "8af0ff", "ffffff"),
              bomb("BombStone", "3a2a20", "4a4640", "7a7468"), bomb("BombIron", "8a5a2a", "3c4048", "aab0b8"), bomb("BombCrystal", "2b3f55", "2a7f96", "d4fbff")]
    for obj in picks + swords + others:
        export([obj], out / f"{obj.name}.fbx", obj in picks + swords)
    for parts in (crawler(), spitter(), brute(), keeper(), flyer(), blaster(), shade(), *gnomes(), cursed_chest(), spikes(), keg(), turret()):
        export(parts, out / f"{parts[0].name.split('_')[0]}.fbx", False)
    if picture:
        preview(picks + others, picture)


if __name__ == "__main__":
    main(Path(sys.argv[1]), *map(Path, sys.argv[2:3]))
