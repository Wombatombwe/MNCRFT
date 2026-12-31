"""
Blocks put together from solid parts: stones, boards, bricks, plates. The game gets their shapes for what is near, and
pictures of all six sides, which lie on those shapes and, further off, on plain faces.

Usage: solid.py RESOURCES_DIR             writes the six sheets Textures/sculpt_solid*.png, their _relief.png and solid_parts.bytes (about two hours; needs OpenEXR).
                                         With PARTS=DIR what has been drawn is kept there, so that it can be stopped and go on
       solid.py --tiles RESOURCES_DIR     puts the fronts of what the stuffs are into the atlases, for stairs, fences and the like; after sculpt.py
       solid.py --look OUT_DIR [NAME,...]  pictures to look at while working; "pile" is a small building
       SINCE=NAME solid.py RESOURCES_DIR   the same, but keeps the pictures of everything before this one as they are;
                                         with UNTIL=NAME too also of that one and all after it
       solid.py --icons RESOURCES_DIR      puts these blocks into Textures/items.png, the pictures for the bag; after icons.py
"""
import bpy, bmesh, sys, math, os
import numpy as np
from mathutils import Vector
from mathutils.noise import noise
LOOK, TILES = sys.argv[1] in ("--look", "--icons"), sys.argv[1] == "--tiles"
OUT = sys.argv[2 if LOOK or TILES else 1]; ONLY = sys.argv[3].split(",") if len(sys.argv) > 3 else None
rng = np.random.default_rng(5)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

# ---- Materials: every colour is a function of the place in space, so it runs on over the edges.
def ramp(nt, colours, places=None):
    n = nt.nodes.new("ShaderNodeValToRGB"); e = n.color_ramp.elements
    while len(e) < len(colours): e.new(0.5)
    for i, c in enumerate(colours):
        e[i].position = places[i] if places else i / (len(colours) - 1)
        v = [int(c[k:k+2], 16) / 255 for k in (0, 2, 4)]
        e[i].color = [*(x ** 2.2 for x in v), 1]
    return n
# These cover whole sides as one surface, so their noise has to come round: it lies on a ring in four dimensions, see round_.
ENDLESS = "sand redsand snow ash turf plaster redcap bluecap cactus".split()
def material(name, colours, kind="rock", rough=0.85, metal=0, worn=0.5, bump=0.25, glow=0, fine=1.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; N, L = nt.nodes, nt.links
    p = N["Principled BSDF"]
    def math_(op, a, b=0.0, clamp=False):
        n = N.new("ShaderNodeMath"); n.operation = op; n.use_clamp = clamp
        for i, v in enumerate((a, b)):
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: L.new(v, n.inputs[i])
        return n.outputs[0]
    def noise_(vector, scale, detail=5, rough_=0.6):
        n = N.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = detail; n.inputs["Roughness"].default_value = rough_
        if name in ENDLESS: n.noise_dimensions = "4D"; L.new(wide.outputs["Fac"], n.inputs["W"])
        L.new(vector, n.inputs["Vector"]); return n.outputs[0]
    at = N.new("ShaderNodeAttribute"); at.attribute_name = "place"
    wide = N.new("ShaderNodeAttribute"); wide.attribute_name = "wide"
    tone = N.new("ShaderNodeAttribute"); tone.attribute_name = "tone"
    v, t = at.outputs["Vector"], tone.outputs["Fac"]
    if kind == "wood":       # the place is (along, away, away) seen from the heart of the tree
        s = N.new("ShaderNodeVectorMath"); s.operation = "MULTIPLY"; s.inputs[1].default_value = (0.12, 1, 1); L.new(v, s.inputs[0])
        bend = noise_(s.outputs[0], 5, 3)
        flat = N.new("ShaderNodeVectorMath"); flat.operation = "MULTIPLY"; flat.inputs[1].default_value = (0, 1, 1); L.new(v, flat.inputs[0])
        far = N.new("ShaderNodeVectorMath"); far.operation = "LENGTH"; L.new(flat.outputs[0], far.inputs[0])
        ring = math_("SINE", math_("ADD", math_("MULTIPLY", far.outputs["Value"], 125.0), math_("MULTIPLY", bend, 22.0)))
        fibre = noise_(s.outputs[0], 70, 3)
        g = math_("ADD", math_("MULTIPLY", ring, 0.13), math_("MULTIPLY", math_("SUBTRACT", fibre, 0.5), 0.9))
        big = noise_(v, 3, 2)
    elif kind == "bark":
        s = N.new("ShaderNodeVectorMath"); s.operation = "MULTIPLY"; s.inputs[1].default_value = (1, 1, 0.16); L.new(v, s.inputs[0])
        g = math_("MULTIPLY", math_("SUBTRACT", noise_(s.outputs[0], 38, 5, 0.7), 0.5), 1.5); big = noise_(v, 4, 3)
    elif kind == "metal":
        g = math_("MULTIPLY", math_("SUBTRACT", noise_(v, 22, 6, 0.7), 0.5), 0.7); big = noise_(v, 3, 5, 0.65)
    elif kind == "grains":   # every grain has a shade of its own
        def grains(scale):
            n = N.new("ShaderNodeTexVoronoi"); n.inputs["Scale"].default_value = scale; L.new(v, n.inputs["Vector"])
            c = N.new("ShaderNodeSeparateColor"); L.new(n.outputs["Color"], c.inputs[0]); return c.outputs[0]
        g = math_("ADD", math_("MULTIPLY", math_("SUBTRACT", grains(34 * fine), 0.5), 0.62), math_("MULTIPLY", math_("SUBTRACT", grains(75 * fine), 0.5), 0.5)); big = noise_(v, 5 * fine, 4)
    elif kind == "veins":    # dark threads run through it
        def vein(scale, sharp):
            far = N.new("ShaderNodeVectorMath"); far.operation = "ADD"; far.inputs[1].default_value = (scale, scale * 2, 7); L.new(v, far.inputs[0])
            return math_("SUBTRACT", 1.0, math_("MULTIPLY", math_("ABSOLUTE", math_("SUBTRACT", noise_(far.outputs[0], scale, 6, 0.62), 0.5)), sharp), True)
        g = math_("SUBTRACT", math_("MULTIPLY", math_("SUBTRACT", noise_(v, 16 * fine, 6), 0.5), 0.35), math_("ADD", math_("MULTIPLY", vein(2.6 * fine, 34), 0.5), math_("MULTIPLY", vein(6.5 * fine, 26), 0.2))); big = noise_(v, 4 * fine, 4)
    elif kind == "beds":     # laid down year by year
        s = N.new("ShaderNodeVectorMath"); s.operation = "MULTIPLY"; s.inputs[1].default_value = (0.1, 0.1, 1); L.new(v, s.inputs[0])
        g = math_("ADD", math_("MULTIPLY", math_("SUBTRACT", noise_(s.outputs[0], 30, 4, 0.7), 0.5), 0.9), math_("MULTIPLY", math_("SUBTRACT", noise_(v, 60, 4), 0.5), 0.4)); big = noise_(s.outputs[0], 7, 2)
    else:
        g = math_("MULTIPLY", math_("SUBTRACT", noise_(v, 26 * fine, 8, 0.72), 0.5), 0.9); big = noise_(v, 5 * fine, 4)
    # Edges struck pale, joints dark.
    b = N.new("ShaderNodeBevel"); b.samples = 8 if LOOK else 4; b.inputs["Radius"].default_value = 0.02
    geo = N.new("ShaderNodeNewGeometry")
    dot = N.new("ShaderNodeVectorMath"); dot.operation = "DOT_PRODUCT"; L.new(b.outputs[0], dot.inputs[0]); L.new(geo.outputs["Normal"], dot.inputs[1])
    edge = math_("MULTIPLY", math_("SUBTRACT", 1.0, dot.outputs["Value"]), 9.0, True)
    edge = math_("MULTIPLY", edge, math_("MULTIPLY", noise_(v, 16, 4), 1.7), True)
    ao = N.new("ShaderNodeAmbientOcclusion"); ao.inputs["Distance"].default_value = 0.09; ao.samples = 12 if LOOK else 4
    value = math_("ADD", math_("ADD", t, g), math_("ADD", math_("MULTIPLY", math_("SUBTRACT", big, 0.5), 0.55), math_("MULTIPLY", edge, worn)))
    r = ramp(nt, colours); L.new(value, r.inputs[0])
    dark = N.new("ShaderNodeMix"); dark.data_type = "RGBA"; dark.blend_type = "MULTIPLY"; dark.inputs[0].default_value = 1
    L.new(r.outputs[0], dark.inputs[6])
    k = ramp(nt, ["3a3034", "ffffff"], [0.12, 0.72]); L.new(ao.outputs["AO"], k.inputs[0]); L.new(k.outputs[0], dark.inputs[7])
    L.new(dark.outputs[2], p.inputs["Base Color"])
    p.inputs["Roughness"].default_value = rough; p.inputs["Metallic"].default_value = metal
    h = N.new("ShaderNodeBump"); h.inputs["Strength"].default_value = bump; h.inputs["Distance"].default_value = 0.02; L.new(g, h.inputs["Height"]); L.new(h.outputs[0], p.inputs["Normal"])
    # For the game each of these is a picture of its own: colour, bent normal, and gloss, light and depth.
    half = N.new("ShaderNodeVectorMath"); half.operation = "MULTIPLY_ADD"; half.inputs[1].default_value = half.inputs[2].default_value = (0.5, 0.5, 0.5); L.new(h.outputs[0], half.inputs[0])
    rest = N.new("ShaderNodeCombineXYZ"); rest.inputs[0].default_value, rest.inputs[1].default_value = 1 - rough, min(glow, 1)
    L.new(N.new("ShaderNodeCameraData").outputs["View Z Depth"], rest.inputs[2])
    m["sockets"] = [dark.name, half.name, rest.name]
    if glow:
        L.new(r.outputs[0], p.inputs["Emission Color"]); p.inputs["Emission Strength"].default_value = glow
    return m

M = {
 "stone": material("stone", ["34373f", "555964", "777c88", "9a9fa9", "c6cad0"], worn=0.35),
 "dark": material("dark", ["15161a", "24262c", "34363e"], worn=0),
 "mortar": material("mortar", ["3a332e", "5a5049", "7d7168"], worn=0, fine=2),
 "ashlar": material("ashlar", ["3d3f47", "60636e", "858994", "a7abb5", "d3d7de"], worn=0.35, bump=0.35),
 "brick": material("brick", ["4e1d14", "7c3222", "a34a31", "c06a48", "dd9a74"], worn=0.3, bump=0.4),
 "oak": material("oak", ["4a2a14", "7b4c26", "a8713c", "cb9658", "ecc48a"], "wood", 0.7, worn=0.28, bump=0.35),
 "gap": material("gap", ["1c0f08", "2c1a0f"], worn=0),
 "bark": material("bark", ["1e120b", "3c2617", "5e3f28", "83603f", "ab8760"], "bark", 0.95, worn=0.1, bump=0.8),
 "iron": material("iron", ["22262c", "444b54", "6c7680", "98a3ad", "d2dae0"], "metal", 0.42, 0.75, worn=0.45, bump=0.12),
 "brass": material("brass", ["4a2f0c", "8a5f1c", "c09036", "e6c06a", "fff0b8"], "metal", 0.35, 0.8, worn=0.4, bump=0.08),
 "earth": material("earth", ["261b13", "433021", "624a36", "84694f", "aa9070"], worn=0.15, bump=0.7, fine=1.3),
 "turf": material("turf", ["1c3d10", "356619", "579428", "86bd3e", "c0e070"], worn=0.25, bump=0.3),
 "gem": material("gem", ["0a4470", "1680b4", "36c0e4", "8aeefc", "f2ffff"], rough=0.12, worn=0.6, bump=0.03, glow=0.55, fine=0.4),
 "steel": material("steel", ["15191f", "2b323b", "465059", "69757f", "a9b5bf"], "metal", 0.45, 0.75, worn=0.5, bump=0.14),
 "copper": material("copper", ["4a1c10", "9c4526", "d87448", "f6a67c", "ffe0c8"], "metal", 0.32, 0.85, worn=0.45, bump=0.1),
 "patina": material("patina", ["1b4038", "35705f", "5a9f88", "8cc6ac", "dfa273"], "metal", 0.75, 0.3, worn=0.6, bump=0.3),
 "rust": material("rust", ["26100a", "57260f", "8f441d", "bb6b34", "8f979f"], "metal", 0.9, 0.2, worn=0.5, bump=0.5),
 "yellow": material("yellow", ["3a2a0c", "a8700e", "e2a51a", "f6c740", "8d949c"], "metal", 0.6, 0.1, worn=0.75, bump=0.15),
 "black": material("black", ["0c0d10", "17191d", "26292f", "3a3f47", "7a838d"], "metal", 0.6, 0.2, worn=0.6, bump=0.15),
 "red": material("red", ["3a0a08", "7c1610", "b92a1c", "de5638", "ffb090"], "metal", 0.45, 0.2, worn=0.4, bump=0.1),
 "enamel": material("enamel", ["a4987c", "cfc4a8", "ece4cc", "fbf6e6"], rough=0.3, worn=0.1, bump=0.03, fine=0.5),
 "marble": material("marble", ["8b847c", "b6aea2", "d6cfc1", "ebe5d8", "fffcf4"], rough=0.35, worn=0.35, bump=0.12, fine=0.6),
 "slab": material("slab", ["151b22", "26303b", "384553", "526272", "8c9caa"], rough=0.35, worn=0.4, bump=0.12, fine=0.6),
 "teal": material("teal", ["0c3a40", "17646a", "2a9298", "58bcbc", "b4ece4"], rough=0.3, worn=0.35, bump=0.08),
 "navy": material("navy", ["0d1636", "1b2c62", "2f4a92", "5474c0", "a8c0f0"], rough=0.3, worn=0.35, bump=0.08),
 "ochre": material("ochre", ["5c360a", "9a6414", "d09428", "ecc058", "ffecb0"], rough=0.35, worn=0.35, bump=0.08),
 "ember": material("ember", ["b02808", "f0560c", "ff9828", "ffd870"], rough=0.4, worn=0, bump=0.02, glow=1.5 if LOOK else 0.3, fine=0.6),
 "light": material("light", ["d8640c", "f59a24", "ffc850", "ffe89a"], rough=0.3, worn=0, bump=0.02, glow=1.3 if LOOK else 0.22, fine=0.5),

 # The nature set.
 "maplebark": material("maplebark", ["1d1614", "3d312c", "62534b", "8c7b70", "b9a99c"], "bark", 0.95, worn=0.1, bump=0.8),
 "maple": material("maple", ["6a2c14", "a2522a", "cf8048", "e9a970", "f8d3a4"], "wood", 0.6, worn=0.25, bump=0.3),
 "acaciabark": material("acaciabark", ["1f1a17", "433a34", "6b5f55", "95887a", "c0b4a2"], "bark", 0.95, worn=0.1, bump=0.9),
 "acacia": material("acacia", ["5c1f0a", "973a14", "c95c25", "e58243", "f7b27c"], "wood", 0.65, worn=0.28, bump=0.35),
 "palmbark": material("palmbark", ["2b1f12", "574429", "87704a", "b39c71", "dccba2"], "bark", 0.95, worn=0.1, bump=0.9),
 "palm": material("palm", ["6b4a22", "a17a3f", "cfa766", "e8ca90", "faebc4"], "wood", 0.7, worn=0.25, bump=0.45),
 "redbark": material("redbark", ["200c07", "471d10", "78361f", "a45636", "cd8660"], "bark", 1.0, worn=0.1, bump=1.0),
 "redwood": material("redwood", ["3a0f0a", "6b2217", "953c29", "b75e45", "d99477"], "wood", 0.65, worn=0.28, bump=0.35),
 "cane": material("cane", ["1f3a10", "456f1e", "74a534", "a5cd58", "dcf0a0"], "wood", 0.4, worn=0.3, bump=0.12),
 "drycane": material("drycane", ["6d5218", "a6842f", "d3b14f", "ecd37d", "fdf2bd"], "wood", 0.45, worn=0.3, bump=0.15),
 "rope": material("rope", ["2f1c0e", "5d3b1f", "8d6236", "b98d5a"], "bark", 0.95, worn=0.2, bump=0.5),
 "granite": material("granite", ["2c2526", "6d5450", "a9857c", "cfaea2", "f3e2d8"], "grains", 0.7, worn=0.22, bump=0.3),
 "veined": material("veined", ["5e6068", "a3a2a4", "dcd8d1", "f0ece4", "fffdf8"], "veins", 0.3, worn=0.15, bump=0.06),
 "redrock": material("redrock", ["5a2010", "8f3d1d", "bf6232", "dc8a50", "f3bc88"], "beds", 0.95, worn=0.3, bump=0.5),
 "redsand": material("redsand", ["8a3c18", "b55a28", "d27a3c", "e59a5a", "f6c18c"], rough=1.0, worn=0.1, bump=0.5, fine=2.6),
 "obsidian": material("obsidian", ["07060c", "15101f", "2a2038", "544270", "a894cc"], rough=0.08, worn=0.5, bump=0.05, fine=0.5),
 "violet": material("violet", ["1a0a34", "3c1a74", "6a34b8", "a870f0"], rough=0.5, worn=0, bump=0.05, glow=0.35 if LOOK else 0.12),
 "jade": material("jade", ["0c3a26", "1d6b47", "3b9d6c", "72c999", "c4f2d6"], "veins", 0.18, worn=0.3, bump=0.05, fine=1.4),
 "silver": material("silver", ["3e424c", "7c828e", "b4bac6", "dfe4ec", "ffffff"], "metal", 0.35, 0.6, worn=0.4, bump=0.08),
 "ruby": material("ruby", ["4a0414", "9c0c2a", "e0284a", "ff7488", "ffe0e4"], rough=0.1, worn=0.6, bump=0.03, glow=0.35, fine=0.4),
 "emerald": material("emerald", ["023a1c", "067a3c", "1cc068", "74f0a8", "e4fff0"], rough=0.1, worn=0.6, bump=0.03, glow=0.35, fine=0.4),
 "gold": material("gold", ["6a430c", "b07a1c", "e8b440", "ffdc7c", "fff6d0"], "metal", 0.28, 0.85, worn=0.4, bump=0.06),
 "redleaf": material("redleaf", ["5c0f0a", "a5231a", "dd4a22", "f58a34", "ffd070"], rough=0.8, worn=0.2, bump=0.1),
 "straw": material("straw", ["6b5a26", "a08a3c", "cdb75c", "eadb8e"], rough=0.9, worn=0.2, bump=0.1),
 # What the game began with.
 "pebble": material("pebble", ["4a3f38", "7d6b5e", "aa9280", "cfbba6", "f0e4d4"], worn=0.3, bump=0.2),
 "coal": material("coal", ["060608", "121317", "24262d", "474b57", "a2a8b8"], rough=0.3, worn=0.6, bump=0.12, fine=0.7),
 "rawiron": material("rawiron", ["5a3220", "99593a", "cf8e68", "eebd9a", "fff0e0"], "metal", 0.5, 0.35, worn=0.5, bump=0.25),
 "slate": material("slate", ["19222d", "2c3a4b", "455770", "647a94", "a0b4c8"], "beds", 0.75, worn=0.35, bump=0.35),
 "basalt": material("basalt", ["0e0e15", "1c1c28", "303042", "4a4a62", "80809c"], worn=0.35, bump=0.3),
 "deeprock": material("deeprock", ["060608", "0f0f13", "1a1a20", "2a2a32", "4a4a56"], worn=0.4, bump=0.35),
 "blood": material("blood", ["2a0406", "5e0a0c", "96181a", "cc3a30", "ff8a70"], rough=0.35, worn=0.4, bump=0.15),
 "heart": material("heart", ["c02810", "f86828", "ffb060", "fff0c8"], rough=0.25, worn=0.4, bump=0.03, glow=1.0 if LOOK else 0.3, fine=0.5),
 "flesh": material("flesh", ["191024", "33204a", "543872", "7e5c9e", "bc9cd2"], rough=0.55, worn=0.2, bump=0.35),
 "spore": material("spore", ["1a7a90", "3cc0d0", "8cf0f0", "f0ffff"], rough=0.4, worn=0.1, bump=0.03, glow=0.9 if LOOK else 0.3, fine=0.5),
 "sand": material("sand", ["a8843f", "cdab66", "e4ca8b", "f3e0b0", "fff5d8"], rough=1.0, worn=0.1, bump=0.5, fine=2.6),
 "sandrock": material("sandrock", ["8a6430", "bb9252", "dcb878", "eed49c", "fdf0cc"], "beds", 0.95, worn=0.3, bump=0.5),
 "terra": material("terra", ["561f10", "8a3a21", "b65734", "d57a50", "f2ae88"], "beds", 0.9, worn=0.3, bump=0.35),
 "pale": material("pale", ["8c6f54", "bb9877", "dbbd99", "efdabd", "fff8ea"], "beds", 0.9, worn=0.3, bump=0.35),
 "snow": material("snow", ["9ab2d6", "c6d8ee", "e4eef9", "f6fafe", "ffffff"], rough=0.8, worn=0.1, bump=0.25, fine=1.6),
 "ice": material("ice", ["3f86b8", "74b2da", "a0d2ee", "cdecfb", "ffffff"], rough=0.3, worn=0.6, bump=0.04, fine=0.45),
 "frost": material("frost", ["1c58c0", "3c90ec", "80c8ff", "d8f4ff"], rough=0.3, worn=0.5, bump=0.03, glow=0.6 if LOOK else 0.3, fine=0.4),
 "mud": material("mud", ["1a110b", "2f2118", "473428", "614b3b", "8d7663"], rough=0.6, worn=0.15, bump=0.4, fine=0.9),
 "mycel": material("mycel", ["2a2030", "4a3a52", "705c78", "9a86a2", "d0c2d6"], worn=0.15, bump=0.6, fine=1.4),
 "ash": material("ash", ["1a1a1d", "35353a", "56565c", "7d7d83", "aeaeb3"], rough=1.0, worn=0.1, bump=0.55, fine=2.4),
 "amethyst": material("amethyst", ["2c0e68", "5c28b4", "9458ec", "cca0ff", "f8ecff"], rough=0.3, worn=0.6, bump=0.03, glow=0.45, fine=0.4),
 "birchbark": material("birchbark", ["6b645c", "b4ada2", "dcd7cc", "f2efe6", "ffffff"], "bark", 0.85, worn=0.1, bump=0.25),
 "birch": material("birch", ["8a6a3c", "bc9a64", "dfc490", "f0dcb0", "fff4d8"], "wood", 0.65, worn=0.25, bump=0.3),
 "sprucebark": material("sprucebark", ["1a120d", "35261b", "553e2d", "785b43", "a08367"], "bark", 0.95, worn=0.1, bump=0.9),
 "spruce": material("spruce", ["33200f", "5a3c20", "80592f", "a67c48", "d0a872"], "wood", 0.7, worn=0.28, bump=0.35),
 "cherrybark": material("cherrybark", ["230d12", "471f28", "6d3541", "93525d", "c08088"], "bark", 0.7, worn=0.1, bump=0.5),
 "cherry": material("cherry", ["6e2c30", "a0504e", "cc7c74", "e6a698", "fad2c4"], "wood", 0.6, worn=0.25, bump=0.3),
 "stalkbark": material("stalkbark", ["7d705c", "b3a58c", "d8ccb2", "ece4d0", "fdf9ee"], "bark", 0.85, worn=0.1, bump=0.5),
 "stalk": material("stalk", ["7a8468", "a5b08e", "c8d2b0", "e0e8cc", "f8fcec"], "wood", 0.75, worn=0.25, bump=0.3),
 "charbark": material("charbark", ["080706", "151210", "26211e", "3d3633", "6e6560"], "bark", 0.95, worn=0.1, bump=0.9),
 "char": material("char", ["0e0b0a", "1e1917", "322b28", "4a413d", "786c66"], "wood", 0.8, worn=0.35, bump=0.4),
 "petal": material("petal", ["c86484", "e898b0", "f8c4d2", "ffe4ea", "ffffff"], rough=0.8, worn=0.1, bump=0.05),
 "needle": material("needle", ["0c2a20", "1a4a38", "2f6c50", "4f926e", "88c09c"], rough=0.8, worn=0.2, bump=0.1),
 "cactus": material("cactus", ["16381a", "2a6428", "459038", "6cb850", "acdf84"], rough=0.6, worn=0.25, bump=0.15, fine=0.7),
 "redcap": material("redcap", ["560a0c", "921616", "c82c22", "e8583e", "ffa080"], rough=0.45, worn=0.2, bump=0.08, fine=0.5),
 "bluecap": material("bluecap", ["0c2c6c", "1a56ac", "3488e0", "6cb8fa", "c0e8ff"], rough=0.45, worn=0.2, bump=0.08, fine=0.5),
 "cream": material("cream", ["b8a888", "dccfb2", "f0e8d2", "fdfaf0"], rough=0.8, worn=0.15, bump=0.25),
 "fruit": material("fruit", ["b85a0c", "ec9820", "ffcc54", "fff2b8"], rough=0.4, worn=0.4, bump=0.03, glow=0.5 if LOOK else 0.3, fine=0.4),
 "rune": material("rune", ["1c8c98", "44ccd4", "98f2f0", "f0ffff"], rough=0.4, worn=0.1, bump=0.02, glow=0.8 if LOOK else 0.26, fine=0.4),
 "hall": material("hall", ["17152a", "2b2845", "443f66", "655f8c", "a29cc4"], rough=0.5, worn=0.4, bump=0.2, fine=0.8),
 "olden": material("olden", ["324248", "536a72", "7a949b", "a2bac0", "d8e8ea"], rough=0.7, worn=0.4, bump=0.25),
 "thatch": material("thatch", ["6a4c16", "a07a2c", "cda848", "e8cb72", "faeab0"], "wood", 0.9, worn=0.2, bump=0.4),
 "sandash": material("sandash", ["6e4c22", "a87e44", "d2aa6a", "e9cb92", "fbeac4"], worn=0.3, bump=0.35),
 "darkash": material("darkash", ["121218", "23232d", "393946", "535364", "84849c"], worn=0.35, bump=0.35),
 "roof": material("roof", ["4a1a10", "7e3020", "aa4a32", "c86c4c", "e6a07c"], rough=0.75, worn=0.35, bump=0.3),
 "plaster": material("plaster", ["a8977a", "cfc0a2", "e6dbc2", "f3ecda", "fffdf4"], rough=0.95, worn=0.1, bump=0.3, fine=0.8),
 "redcloth": material("redcloth", ["3e0a0c", "74161a", "a62a2a", "c94c44", "e88a7a"], "bark", 1.0, worn=0.1, bump=0.4),
 "bluecloth": material("bluecloth", ["0c1a44", "18327a", "2c54aa", "4e7ccc", "90b4ec"], "bark", 1.0, worn=0.1, bump=0.4),
 "greencloth": material("greencloth", ["0c2a12", "1a5024", "2f7838", "549c54", "94cc8c"], "bark", 1.0, worn=0.1, bump=0.4),
 "whitecloth": material("whitecloth", ["9c9080", "c8beae", "e4dccf", "f4efe6", "ffffff"], "bark", 1.0, worn=0.1, bump=0.4),
 "yarn": material("yarn", ["8a5c14", "c08c28", "e4b84c", "f8dc88"], rough=0.9, worn=0.1, bump=0.3, fine=2),
 "paper": material("paper", ["a89468", "d8c89c", "f0e6c4"], rough=1.0, worn=0.1, bump=0.3),
 # Leaves, and what one sees between them.
 "leaf": material("leaf", ["1d4a14", "38771f", "5aa030", "84c348", "c2e67c"], rough=0.8, worn=0.2, bump=0.08, fine=0.8),
 "goldleaf": material("goldleaf", ["8a4a0c", "c67e18", "eeb02c", "ffd456", "fff0a0"], rough=0.8, worn=0.2, bump=0.08, fine=0.8),
 "acacialeaf": material("acacialeaf", ["46551a", "718428", "9caa3c", "c3cb5e", "e8e89c"], rough=0.8, worn=0.2, bump=0.08, fine=0.8),
 "palmleaf": material("palmleaf", ["20501a", "3c7c26", "66a434", "96c74e", "d2e98c"], rough=0.65, worn=0.25, bump=0.08, fine=0.8),
 "greenshade": material("greenshade", ["0c220a", "18380f", "285018"], worn=0),
 "goldshade": material("goldshade", ["452206", "6c3c0a", "965a12"], worn=0),
 "redshade": material("redshade", ["320806", "560f0a", "7c1c10"], worn=0),
 "needleshade": material("needleshade", ["061610", "0d261b", "163a2a"], worn=0),
 "petalshade": material("petalshade", ["42202c", "6a3448", "8c4c62"], worn=0),
 "lichen": material("lichen", ["8a5a12", "c98c20", "eebb48", "ffe69a"], worn=0.2, bump=0.6, fine=2),
}

# ---- Parts
# Sides as in Cell.Neighbours of the game, whose y is up: out, right and up of the picture, all in the axes of Blender.
SIDES = [((1, 0, 0), 1, 2), ((-1, 0, 0), 1, 2), ((0, 0, 1), 0, 1), ((0, 0, -1), 0, 1), ((0, 1, 0), 0, 2), ((0, -1, 0), 0, 2)]
SIDE_OF = [5, 0, 4, 1, 2, 3]
def seed(*words):
    """Always the same luck for the same words, whatever else has been made before."""
    import zlib
    return np.random.default_rng([zlib.crc32(str(w).encode()) for w in words])
class Now:
    """Which block is being made: its name, whose parts it shares, which of how many."""
    name, kin, v, many = "", "", 0, 1
# Blocks of one kin go over into each other: rock into the ore in it, turf into the earth below.
KIN = dict(ore="stone", coal="stone", ironore="stone", copperore="stone", silverore="stone", emeraldore="stone", mossstone="stone", dirt="grass")
def step(many):
    """How much the number of a block grows with every step along x, y and z, see Mesher.VariantAt. So each always has the same neighbours."""
    return (0, 0, 0) if many < 2 else (1, 1, 1) if many < 4 else (1, 3, 2)
def beside(v, many, o): return (v + sum(a * b for a, b in zip(step(many), o))) % many
AROUND = [(x, y, z) for x in (-1, 0, 1) for y in (-1, 0, 1) for z in (-1, 0, 1)]
# So far a picture looks over the edge of its side.
OVER = 0.115
class Part:
    def __init__(self, **all_): self.__dict__.update(all_)
def bounds(co): return co.min(0), co.max(0)
def meshed(verts, faces):
    bm = bmesh.new(); vs = [bm.verts.new(v) for v in verts]
    for f in faces:
        try: bm.faces.new([vs[k] for k in f])
        except ValueError: pass
    return bm
def trim(bm, planes, hull=False):
    """Cuts off what is beyond the planes. Hull: it bulges everywhere, so it can be closed again even where a cut goes right along an edge."""
    for point, normal in planes:
        n = Vector(normal); p = Vector(point); far = [(v.co - p).dot(n) for v in bm.verts]
        if not far or max(far) <= 1e-6: continue
        if min(far) >= -1e-6: return False
        solid = all(e.is_manifold for e in bm.edges)
        r = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=p, plane_no=n, clear_outer=True, dist=1e-5)
        e = [g for g in r["geom_cut"] if isinstance(g, bmesh.types.BMEdge)]
        if solid and e: bmesh.ops.edgeloop_fill(bm, edges=e)
        if hull and solid and not all(e.is_manifold for e in bm.edges):
            co = {tuple(round(c, 5) for c in v.co) for v in bm.verts}; bm.clear(); [bm.verts.new(c) for c in sorted(co)]
            r = bmesh.ops.convex_hull(bm, input=bm.verts[:]); bmesh.ops.delete(bm, geom=list({v for v in r["geom_interior"] + r["geom_unused"] if isinstance(v, bmesh.types.BMVert)}), context="VERTS"); tidy(bm)
    return len(bm.faces) > 0
class Block:
    """
    Fine parts are only in the pictures, the kernel is drawn by the game itself, the others are in the shape as well.
    Soft ones have round edges, how wide the number says, but only in the pictures: the shape would get four times heavier.
    Unseen ones are only in the shape: the back of a leaf.
    What belongs to only one side is left out where that side is hidden.
    A part may reach over the edge: with wrap "all" it goes on in every neighbour, and is cut off where the block ends;
    with the number of a side it goes on along that side, and is in no picture of another one.
    """
    def __init__(self): self.parts, self.v, self.many = [], Now.v, Now.many
    def add(self, bm, mat, tone=0.45, place=None, fine=False, kernel=False, soft=0, only=None, unseen=False, wrap=None, skin=None, tilt=None, about=None, slant=False, free=False):
        if place is None: off = Vector(rng.uniform(-9, 9, 3)); place = lambda v: v + off
        bm.verts.ensure_lookup_table(); bm.verts.index_update()
        co = np.array([v.co for v in bm.verts], float)
        if len(co): self.parts.append(Part(co=co, faces=[[v.index for v in f.verts] for f in bm.faces], mat=mat, tone=tone, place=place, fine=fine, kernel=kernel, soft=soft, only=only, unseen=unseen, wrap=wrap, skin=skin, tilt=tilt, about=about, slant=slant, free=free))
        bm.free()
    def planes(self, p, o, axes):
        """Where a part that goes on ends when the block does: a little deeper than its edge, and not quite straight."""
        skin = p.skin if p.skin is not None else [0.0] * 6
        for a in axes:
            for s in (0, 1):
                n = [0.0] * 3; n[a] = 2.0 * s - 1; at = [0.5] * 3 if p.about is None else [c + d for c, d in zip(p.about, o)]
                at[a] = 1 - skin[a * 2 + s] if s else skin[a * 2 + s]
                if p.tilt is not None: n[(a + 1) % 3], n[(a + 2) % 3] = p.tilt[a * 2 + s]
                yield at, n
    def images(self, all_, axis=None):
        """This block's own parts and those that come in from its neighbours."""
        lap = [-1e-6 if axis is None or k == axis else -OVER for k in range(3)]
        for o in AROUND:
            side_on = axis is None or o[axis] == 0
            for p in all_[beside(self.v, self.many, o)].parts:
                if axis is None:
                    if p.wrap is None and o != (0, 0, 0) or p.free and o != (0, 0, 0): continue
                elif p.wrap != "all" and not side_on: continue
                if isinstance(p.wrap, int):
                    a = [k for k in range(3) if SIDES[p.wrap][0][k]][0]
                    if o[a] or axis is not None and a != axis: continue
                if any(o):
                    lo, hi = bounds(p.co)
                    if any(lo[k] + o[k] >= 1 - lap[k] or hi[k] + o[k] <= lap[k] for k in range(3)): continue
                yield p, o
    def shape(self, all_):
        """What the game gets: rough holds the corners of each face, and how near to an edge they are pulled to it when the block goes on."""
        self.rough, self.only, self.weld = [], [], []
        for p, o in self.images(all_):
            if p.fine or p.kernel: continue
            co = p.co + np.array(o, float); faces = p.faces
            if p.slant: co = mitred(co, p.wrap)
            lo, hi = bounds(co)
            if p.wrap == "all" and all(lo[k] > 0.13 and hi[k] < 0.87 for k in range(3)): continue
            if p.wrap is not None and not p.free and (lo.min() < 0.05 or hi.max() > 0.95 or p.wrap == "all"):
                a = [k for k in range(3) if p.wrap == "all" or not SIDES[p.wrap][0][k]]
                bm = meshed(co, faces)
                if not trim(bm, self.planes(p, o, a), p.wrap == "all"): bm.free(); continue
                if p.wrap == "all": bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.003)
                bm.verts.index_update(); co = np.array([v.co for v in bm.verts]); faces = [[v.index for v in f.verts] for f in bm.faces]; bm.free()
            for f in faces: self.rough.append([tuple(co[k]) for k in f]); self.only.append(p.only); self.weld.append(0.05 if p.wrap == "all" or p.skin is not None else 0.013)
    def build(self, name, all_, axis=None):
        """What the pictures are taken of. With an axis: of the two sides it goes through, as if the block went on along them."""
        verts, polys, mats, tones, places = [], [], [], [], []
        keep = [((1 + OVER if s else -OVER) if k == a else 0.5 for k in range(3)) for a in range(3) for s in (0, 1)]
        for p, o in self.images(all_, axis):
            if p.unseen: continue
            co = p.co + np.array(o, float); faces = p.faces; shift = Vector(o)
            if p.kernel and axis is not None:
                if any(o): continue
                for k in range(3):
                    if k != axis: co[:, k] = np.where(co[:, k] < 0.5, -OVER, 1 + OVER)
            if p.slant and axis is None: co = mitred(co, p.wrap)
            cut_ = p.wrap is not None and not p.free and not p.kernel; bm = None
            if cut_ or p.soft or axis is not None:
                lo, hi = bounds(co); planes = []
                if p.wrap == "all": planes = list(self.planes(p, o, range(3) if axis is None else [axis]))
                elif cut_ and axis is None: planes = list(self.planes(p, o, [k for k in range(3) if not SIDES[p.wrap][0][k]]))
                out = axis is not None and any(k != axis and (lo[k] < -OVER or hi[k] > 1 + OVER) for k in range(3))
                planes = [q for q in planes if max((c - np.array(q[0])) @ np.array(q[1]) for c in co) > 1e-6] if len(co) < 200 else planes
                if planes or p.soft or out:
                    bm = meshed(co, faces)
                    if planes and not trim(bm, planes, p.wrap == "all"): bm.free(); continue
                    if p.wrap == "all" and planes: bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.004)
                    if p.soft: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=p.soft, segments=1, affect="EDGES", clamp_overlap=True)
                    if out:
                        lim = []
                        for k in range(3):
                            if k == axis: continue
                            for s in (0, 1): at = [0.5] * 3; at[k] = 1 + OVER if s else -OVER; n = [0.0] * 3; n[k] = 2.0 * s - 1; lim.append((at, n))
                        if not trim(bm, lim): bm.free(); continue
                    bm.verts.index_update(); co = np.array([v.co for v in bm.verts]); faces = [[v.index for v in f.verts] for f in bm.faces]; bm.free()
            base = len(verts)
            for c in co:
                at = tuple(p.place(Vector(c) - shift)); verts.append(tuple(c)); places.append(at if len(at) == 4 else (*at, 0.0)); tones.append(p.tone)
            for f in faces: polys.append([base + k for k in f]); mats.append(p.mat)
        me = bpy.data.meshes.new(name); me.from_pydata(verts, [], polys)
        names = sorted(set(mats))
        for n in names: me.materials.append(M[n])
        me.polygons.foreach_set("material_index", [names.index(n) for n in mats])
        places = np.array(places, float)
        a = me.attributes.new("place", "FLOAT_VECTOR", "POINT"); a.data.foreach_set("vector", places[:, :3].ravel())
        a = me.attributes.new("wide", "FLOAT", "POINT"); a.data.foreach_set("value", places[:, 3])
        a = me.attributes.new("tone", "FLOAT", "POINT"); a.data.foreach_set("value", tones)
        me.validate(); me.update(); self.count = sum(len(f) - 2 for f in polys)
        return me
def make(name, many):
    """All blocks of a kind. They have to be made together, for each goes on in the others."""
    global rng
    all_ = []
    for v in range(many):
        Now.name, Now.kin, Now.v, Now.many = name, KIN.get(name, name), v, many
        rng = seed(name, v); all_.append(BLOCKS[name]())
    for b in all_: b.shape(all_)
    return all_
def mitred(co, side):
    """Slants the ends of a part as those of a picture frame, so that nothing of it stands out on the side round the corner."""
    a = [k for k in range(3) if SIDES[side][0][k]][0]; deep = 1 - co[:, a] if SIDES[side][0][a] > 0 else co[:, a]; co = co.copy()
    for k in range(3):
        if k != a: co[:, k] = np.clip(co[:, k], deep, 1 - deep)
    return co
def box(lo, hi, bevel=0.0, jitter=0.0):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts: v.co = Vector([lo[i] + (v.co[i] + 0.5) * (hi[i] - lo[i]) + rng.uniform(-jitter, jitter) for i in range(3)])
    if bevel: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=1, affect="EDGES", profile=0.5)
    return bm
def cut(bm, point, normal):
    r = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=point, plane_no=normal, clear_outer=True)
    e = [g for g in r["geom_cut"] if isinstance(g, bmesh.types.BMEdge)]
    if e: bmesh.ops.edgeloop_fill(bm, edges=e)
def tidy(bm): bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.004); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
def core(b, mat, inset, top=None):
    """What one sees between the parts. The game draws it itself."""
    top = inset if top is None else top
    b.inset = [inset, inset, top, top, inset, inset]
    # In the pictures it lies a little deeper, so that it never shows through parts of the same height.
    i, t = inset + 0.012, top + 0.012; b.add(box((i, i, t), (1 - i, 1 - i, 1 - t)), mat, 0.4, kernel=True)
def scatter(n, least):
    """Places for so many stones in each block of a kind, none too near to another, the neighbours' included. Kin have the same."""
    key = (Now.kin, Now.many, n, least)
    if key in fields: return fields[key]
    r = seed("places", *key); p = [[] for _ in range(Now.many)]
    while least > 0.05 and min(len(q) for q in p) < n:
        for _ in range(500):
            v = min(range(Now.many), key=lambda k: len(p[k]))
            if len(p[v]) >= n: break
            q = r.uniform(0, 1, 3)
            if all(np.linalg.norm(q - o) > least for o in near_(p, v, 0.5)): p[v].append(q)
        else: least *= 0.97
    fields[key] = p; return p
fields = {}
def near_(p, v, far=0.9):
    """The places in a block and around it."""
    for o in AROUND:
        for q in p[beside(v, len(p), o)]:
            c = q + np.array(o)
            if ((c > -far) & (c < 1 + far)).all(): yield c
def stones(b, field, mat, gap=0.011, bevel=0.022, uneven=0.03, chips=2, tones=(0.28, 0.62), sunk=lambda c: 0.0, lid=1.0, lean=0.04):
    """Stones that fill the block and go on in the next one."""
    ends = list(near_(field, b.v))
    for i, s in enumerate(field[b.v]):
        r = seed("stone", Now.kin, b.many, len(field[b.v]), b.v, i); far = 0.8; bm = box(s - far, s + far)
        for o in sorted(ends, key=lambda q: np.linalg.norm(q - s))[1:40]:
            n = o - s; cut(bm, Vector((s + o) / 2 - n / np.linalg.norm(n) * gap), Vector(n))
            if not bm.faces: break
        if len(bm.faces) < 4: bm.free(); continue
        tidy(bm)
        for _ in range(chips):
            c = np.mean([v.co for v in bm.verts], 0); n = r.normal(size=3); n /= np.linalg.norm(n)
            far = max((Vector(v.co) - Vector(c)).dot(Vector(n)) for v in bm.verts); cut(bm, Vector(c + n * far * 0.86), Vector(n))
        tidy(bm); tilt = r.uniform(-lean, lean, (6, 2)); skin = r.uniform(0, uneven, 6) + lean * 0.35 + sunk(s); off = Vector(r.uniform(-9, 9, 3)); tone = r.uniform(*tones)
        if lid < 1: skin[5] = 1 - lid; tilt[5] = 0
        which = mat if isinstance(mat, str) else r.choice(list(mat), p=list(mat.values()))
        b.add(bm, str(which), tone, lambda v, off=off: v + off, soft=bevel, wrap="all", skin=skin, tilt=tilt, about=s)
def courses(b, rows, mat, gap=0.01, soft=0.016, tones=(0.3, 0.62), chips=2, uneven=0.014, place=None, jitter=0.004, lean=0.012, worn=(0.9, 0.97)):
    """Rows of stones or bricks. Each row: its bottom, its top, and where it is cut along x and along y; what begins behind the last cut ends in the next block."""
    for z0, z1, xs, ys, *more in rows:
        deep = more[0] if more else 0.0
        for x0, x1 in zip(xs, [*xs[1:], xs[0] + 1]):
            for y0, y1 in zip(ys, [*ys[1:], ys[0] + 1]):
                lo, hi = [x0 + gap, y0 + gap, z0 + gap], [x1 - gap, y1 - gap, z1 - gap]; bm = box(lo, hi, 0, jitter)
                for _ in range(chips):
                    c = (Vector(lo) + Vector(hi)) / 2; n = Vector(rng.choice([-1, 1], 3) * rng.uniform(0.5, 1, 3)); n.normalize(); far = max((v.co - c).dot(n) for v in bm.verts); cut(bm, c + n * far * rng.uniform(*worn), n)
                tidy(bm); skin = rng.uniform(0, uneven, 6) + lean * 0.4; skin[:4] += deep
                b.add(bm, mat, rng.uniform(*tones), place, soft=soft, wrap="all", skin=skin, tilt=rng.uniform(-lean, lean, (6, 2)), about=((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
def round_(u, w):
    """Where a place on a side is when the block comes round after the neighbours: two angles, which for two kinds run aslant."""
    if Now.many < 2: return 2 * math.pi * u, 2 * math.pi * w, 1 / (2 * math.pi)
    u += Now.v; return math.pi * (u + w), math.pi * (u - w), 1 / (math.pi * math.sqrt(2))
def endless(side):
    """The place in the noise for a side that is one surface."""
    a = [k for k in range(3) if not SIDES[side][0][k]]; off = seed("ground", Now.name, side).uniform(-9, 9, 4); v0 = Now.v, Now.many
    def place(v):
        Now.v, Now.many = v0; p, q, r = round_(v[a[0]], v[a[1]]); return (off[0] + r * math.cos(p), off[1] + r * math.sin(p), off[2] + r * math.cos(q), off[3] + r * math.sin(q))
    return place
def waves(side, turns=3, what=""):
    """Gentle heights from -1 to 1 that come round in the same way."""
    r = seed("waves", Now.name, side, what); all_ = [(k, l, r.uniform(0, 6.28), r.uniform(0.5, 1) / (1 + 0.4 * math.hypot(k, l))) for k in range(-turns, turns + 1) for l in range(0, turns + 1) if (k or l)]
    most = math.sqrt(sum(a * a for *_, a in all_)) * 1.6
    def high(u, w):
        p, q, _ = round_(u, w); return max(-1, min(1, sum(a * math.sin(k * p + l * q + f) for k, l, f, a in all_) / most))
    return high
def ground(b, lay, mat, tone, high, still, n):
    """A side that is one surface: a fine one for the pictures, which goes on over the edges, and a coarse one for the shape, whose edges lie still."""
    for shape, many, z in ((False, 4 * n, high), (True, n, still)):
        bm = bmesh.new(); grid = [[bm.verts.new((i / many, j / many, z(i, j, many))) for j in range(many + 1)] for i in range(many + 1)]
        for i in range(many):
            for j in range(many): bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
        on(b, lay, bm, mat, tone, place=endless(lay.side), fine=not shape, unseen=shape)
def cuts(many, r, least=0.2, first=None):
    """So many places along an edge, going round, none too near to another."""
    for _ in range(9000):
        c = np.sort(r.uniform(0.04, 0.96, many))
        if min(np.diff([*c, c[0] + 1])) >= least and c[0] > 0.05 and c[-1] < 0.95: return list(c)
    return [(k + 0.5) / many for k in range(many)]

def stone():
    b = Block(); core(b, "dark", 0.07); rock(b); return b
def rock(b, mat="stone"): stones(b, scatter(*ROCK), mat, 0.007, 0.02, 0.026, 1, (0.36, 0.56))
# How many stones there are in rock and how far apart: all its kin have the same.
ROCK = (15, 0.36)
def bricks(mat="ashlar"):
    b = Block(); core(b, "mortar", 0.034)
    courses(b, [(z / 4, (z + 1) / 4, *([[0.0, 0.5]] * 2 if z % 2 == 0 else [[0.25, 0.75]] * 2)) for z in range(4)], mat, 0.011, 0.013, (0.22, 0.66))
    moss(b, 2, (0.1, 0.5)); return b
def plank(b, lo, hi, axis=0, tone=None, bevel=0.014, mat="oak", **more):
    c = [(lo[i] + hi[i]) / 2 for i in range(3)]
    o = [k for k in range(3) if k != axis]; shift = rng.uniform(-0.22, 0.22, 2); far = rng.uniform(0, 50)
    b.add(box(lo, hi, 0, 0.003), mat, rng.uniform(0.33, 0.6) if tone is None else tone, lambda v: Vector((v[axis] + far, v[o[0]] - c[o[0]] + shift[0], v[o[1]] - c[o[1]] + shift[1])), soft=bevel, **more)
def nail(b, at, normal, r=0.02, mat="iron", high=0.016, sides=6):
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=sides, radius1=r, radius2=r * 0.55, depth=high)
    q = Vector((0, 0, 1)).rotation_difference(Vector(normal))
    for v in bm.verts: v.co = q @ v.co + Vector(at) + Vector(normal) * high * 0.4
    b.add(bm, mat, 0.55, wrap=[k for k, g in enumerate(SIDES) if Vector(g[0]).dot(Vector(normal)) > 0.9][0])
def planks(): return boards("oak", 4, 3)
def timber():
    b = trunk("bark", "oak", (0.17, 0.27), (1, 3)); moss(b, 3, (0.15, 0.6)); return b
def turn(bm, n):
    for v in bm.verts:
        x, y = v.co.x - 0.5, v.co.y - 0.5
        for _ in range(n): x, y = -y, x
        v.co.x, v.co.y = x + 0.5, y + 0.5
def frame(b, wide, mat, bevel=0.014, tone=(0.4, 0.55), step=None):
    """With a step there is a second, lower edge behind it as wide as that, which hides what lies deep."""
    if step:
        for axis in range(3):
            for p in (0, 1):
                for q in (0, 1):
                    lo, hi = [0.022] * 3, [0.978] * 3; o = [k for k in range(3) if k != axis]
                    for k, s in zip(o, (p, q)): lo[k], hi[k] = (0.022, step) if s == 0 else (1 - step, 0.978)
                    if axis != 2: lo[axis], hi[axis] = step * 0.98, 1 - step * 0.98
                    b.add(box(lo, hi), "black", 0.35)
    for axis in range(3):       # The beams lie half in the next block, so two that meet have one between them.
        lo, hi = [-wide] * 3, [wide] * 3; lo[axis], hi[axis] = wide * 0.96, 1 - wide * 0.96
        if axis == 2: lo[axis], hi[axis] = 0.0, 1.0
        b.add(box(lo, hi), mat, rng.uniform(*tone), soft=bevel, wrap="all", skin=np.zeros(6))
def faces():
    for axis in range(3):
        for s in (0, 1):
            n = [0, 0, 0]; n[axis] = 2 * s - 1
            yield axis, s, [k for k in range(3) if k != axis], n
def iron():
    b = Block(); core(b, "dark", 0.06); frame(b, 0.13, "iron")
    for axis, s, o, n in faces():
        for i in (0, 1):
            for j in (0, 1):
                lo, hi = [0] * 3, [0] * 3
                lo[axis], hi[axis] = (0.03 + rng.uniform(0, 0.012), 0.08) if s == 0 else (0.92, 0.97 - rng.uniform(0, 0.012))
                for k, c in zip(o, (i, j)): lo[k], hi[k] = (0.137, 0.494) if c == 0 else (0.506, 0.863)
                b.add(box(lo, hi), "iron", rng.uniform(0.3, 0.6), soft=0.012)
        for p in (0.065, 0.355, 0.645, 0.935):
            for q in (0.065, 0.935):
                for a, c in ((p, q), (q, p)):
                    if a in (0.065, 0.935) and c in (0.065, 0.935): continue
                    if a in (0.065, 0.935) and c in (0.065, 0.935) and (a, c) != (p, q): continue
                    at = [0] * 3; at[axis] = s; at[o[0]], at[o[1]] = a, c
                    nail(b, at, n, 0.026, "brass", 0.02)
    return b
def lamp():
    b = Block(); core(b, "light", 0.1); frame(b, 0.12, "iron")
    for axis, s, o, n in faces():
        for k, m in ((o[0], o[1]), (o[1], o[0])):
            lo, hi = [0] * 3, [0] * 3
            lo[axis], hi[axis] = (0.015, 0.08) if s == 0 else (0.92, 0.985)
            lo[k], hi[k], lo[m], hi[m] = 0.47, 0.53, 0.1, 0.9
            b.add(box(lo, hi), "iron", 0.45, soft=0.01)
        at = [0.5] * 3; at[axis] = s * 0.97 + 0.015; nail(b, at, n, 0.075, "brass", 0.03, 8)
        for p in (0.06, 0.94):
            for q in (0.06, 0.94): at = [0] * 3; at[axis] = s; at[o[0]], at[o[1]] = p, q; nail(b, at, n, 0.03, "brass", 0.022)
    return b
def side_of(n): return [k for k, g in enumerate(SIDES) if sum(a * c for a, c in zip(g[0], n)) > 0.9][0]
def crystal(b, at, way, long, r, mat="gem", side=None):
    bm = bmesh.new(); way = Vector(way).normalized()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=r * 0.8, radius2=r, depth=long * 0.7)
    top = [v for v in bm.verts if v.co.z > 0]
    f = [f for f in bm.faces if all(v in top for v in f.verts)][0]
    tip = bmesh.ops.poke(bm, faces=[f])["verts"][0]; tip.co = Vector((rng.uniform(-r, r) * 0.3, rng.uniform(-r, r) * 0.3, long * 0.68))
    q = Vector((0, 0, 1)).rotation_difference(way)
    for v in bm.verts: v.co = q @ (v.co + Vector((0, 0, long * 0.2))) + Vector(at)
    b.add(bm, mat, rng.uniform(0.3, 0.6), wrap=side)
def ore(): return lode("gem", 2)
def moss(b, many, heights=(0.1, 0.9), top=0, mat="turf"):
    """Cushions of moss on the sides, and on the top as many as wanted."""
    for k in range(many + top):
        over, side, a, h, size = k >= many, rng.integers(4), rng.uniform(0.2, 0.8), rng.uniform(*heights), rng.uniform(0.09, 0.17)
        def lay(x, y, z):       # x along the wall, y up, z out of it
            v = Vector((a + x, 0.5 + y, 0.965 + z)) if over else Vector((a + x, 0.035 - z, h + y))
            for _ in range(0 if over else side): v.x, v.y = 1 - v.y, v.x
            return v
        spots = [(rng.normal(0, size * 0.45), rng.normal(0, size * 0.6), rng.uniform(0.35, 0.8) * size) for _ in range(4)]
        for x, y, r in spots:
            bm = bmesh.new(); ring = [bm.verts.new(lay(x + math.cos(t) * r * 0.8 * w, y + math.sin(t) * r * w, -0.03)) for t, w in ((k * math.pi / 3, rng.uniform(0.75, 1.15)) for k in range(6))]
            inner = [bm.verts.new(lay(x + math.cos(t) * r * 0.45, y + math.sin(t) * r * 0.5, 0.012 + rng.uniform(0, 0.012))) for t in (k * math.pi / 3 for k in range(6))]
            bm.faces.new(inner)
            for k in range(6): bm.faces.new((ring[k], ring[(k + 1) % 6], inner[(k + 1) % 6], inner[k]))
            outward(bm, lay(x, y, -0.2)); b.add(bm, mat, 0.16, wrap=2 if over else SIDE_OF[side])
            for _ in range(int(900 * r)):
                t, q, w = rng.uniform(0, 6.28), math.sqrt(rng.random()) * r, rng.uniform(0, 6.28); u, v = x + math.cos(t) * q * 0.85, y + math.sin(t) * q
                out = 0.022 * (1 - (q / r) ** 3); l, n = rng.uniform(0.018, 0.034), 0.0065
                bm = bmesh.new(); p = [bm.verts.new(lay(*c)) for c in ((u - n * math.sin(w), v + n * math.cos(w), out - 0.004), (u + n * math.sin(w), v - n * math.cos(w), out - 0.004), (u + l * math.cos(w), v + l * math.sin(w), out + 0.012))]
                bm.faces.new(p); b.add(bm, mat, rng.uniform(0.2, 0.75), fine=True, wrap=2 if over else SIDE_OF[side])
def outward(bm, middle):
    bm.normal_update(); wrong = [f for f in bm.faces if f.normal.dot(f.calc_center_median() - middle) < 0]
    if wrong: bmesh.ops.reverse_faces(bm, faces=wrong)
def dirt(): return grass(False)
def grass(green=True):
    b = Block(); core(b, "earth", 0.04, 0.09 if green else None)
    if green: b.inset[3] = 0.04
    stones(b, scatter(45, 0.21), "earth", 0.001, 0.022, 0.022, 2, (0.34, 0.5), lid=0.86 if green else 1.0)
    for _ in range(9):
        a, h, side = rng.uniform(0.1, 0.9), rng.uniform(0.1, 0.55 if green else 0.9), rng.integers(4); r = rng.uniform(0.04, 0.075)
        bm = box((a - r, -0.004, h - r * 0.7), (a + r, 0.08, h + r * 0.7), 0, 0.012); turn(bm, side); b.add(bm, "stone", rng.uniform(0.35, 0.6), soft=0.022, wrap=SIDE_OF[side])
    if not green: return b
    # A soft ground that never falls below the edge of the block.
    many = 5; bm = bmesh.new(); shift = rng.uniform(0, 50, 2)
    grid = [[bm.verts.new((i / many, j / many, 0.95 if i in (0, many) or j in (0, many) else 0.965 + 0.05 * noise(Vector((i * 0.8 + shift[0], j * 0.8 + shift[1], 0)))))
             for j in range(many + 1)] for i in range(many + 1)]
    for i in range(many):
        for j in range(many): bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    outward(bm, Vector((0.5, 0.5, 0))); b.add(bm, "turf", 0.2)
    b.add(box((0.004, 0.004, 0.84), (0.996, 0.996, 0.949)), "turf", 0.2, fine=True); b.add(box((0.004, 0.004, 0.84), (0.996, 0.996, 0.949)), "turf", 0.2, unseen=True)
    def blade(x, y, z, way, long, wide, drop, tone, fine=True, only=None):
        d, s = Vector((math.cos(way), math.sin(way), 0)), Vector((-math.sin(way), math.cos(way), 0)) * wide
        o = Vector((x, y, z)); up = Vector((0, 0, 1))
        a, c = o + d * long * 0.5 + up * long * (0.42 if drop < 1 else 0.1), o + d * long * (0.95 if drop < 1 else 0.62) + up * long * (0.5 - drop)
        bm = bmesh.new(); v = [bm.verts.new(p) for p in (o - s, o + s, a + s * 0.9, a - s * 0.9, c)]
        bm.faces.new((v[0], v[1], v[2], v[3])); bm.faces.new((v[3], v[2], v[4])); outward(bm, Vector((0.5, 0.5, 0.5))); b.add(bm, "turf", tone, fine=fine, only=only, wrap="all" if only is None else only, free=not fine)
    for _ in range(620): blade(*rng.uniform(0.02, 0.98, 2), 0.94, rng.uniform(0, 6.28), rng.uniform(0.07, 0.13), 0.017, 0.25, rng.uniform(0.35, 0.75))
    for side in range(4):
        for row in range(3):
            for k in range(16):
                a = (k + rng.uniform(0.1, 0.9)) / 16; x, y = a - 0.5, -0.475
                for _ in range(side): x, y = -y, x
                blade(x + 0.5, y + 0.5, 0.952 - row * 0.035, -math.pi / 2 + side * math.pi / 2 + rng.normal(0, 0.15), rng.uniform(0.05, 0.075), 0.022, rng.uniform(1.8, 4.2), rng.uniform(0.3, 0.7), row > 0, SIDE_OF[side])
    return b

# ---- Works: what the age of oil and steam builds with. Each side is laid out by itself: x along it, y up, z out of it, so nothing rises above 0.
def sides():
    def way(k):
        def lay(v):
            x, y, z = v
            if k == 4: return Vector((x, y, 1 + z))
            if k == 5: return Vector((x, 1 - y, -z))
            v = Vector((x, -z, y))
            for _ in range(k): v.x, v.y = 1 - v.y, v.x
            return v
        lay.side = SIDE_OF[k]; return lay
    for k in range(6): yield k, way(k)
def on(b, lay, bm, mat, tone=None, **more):
    for v in bm.verts: v.co = lay(v.co)
    b.add(bm, mat, rng.uniform(0.35, 0.6) if tone is None else tone, wrap=lay.side, **more)
def slab(b, lay, x0, y0, x1, y1, z0, z1, mat, tone=None, jitter=0, **more): on(b, lay, box((x0, y0, z0), (x1, y1, z1), 0, jitter), mat, tone, **more)
def disc(b, lay, x, y, r, z0, z1, mat, tone=None, r1=None, n=12, turned=0, **more):
    """Stands on z0, and r1 is how wide it is at the end."""
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=n, radius1=r, radius2=r if r1 is None else r1, depth=z1 - z0)
    c, s = math.cos(turned), math.sin(turned)
    for v in bm.verts: v.co = Vector((x + v.co.x * c - v.co.y * s, y + v.co.x * s + v.co.y * c, (z0 + z1) / 2 + v.co.z))
    on(b, lay, bm, mat, tone, **more)
def ring(b, lay, x, y, inner, outer, z0, z1, mat, tone=None, n=16, square=False, **more):
    """With square the outer edge is one: a plate with a round hole."""
    bm = bmesh.new(); rows = []
    for k in range(n):
        a = (k + 0.5) * 2 * math.pi / n; c, s = math.cos(a), math.sin(a); far = outer / max(abs(c), abs(s)) if square else outer
        rows.append([bm.verts.new((x + c * r, y + s * r, z)) for r, z in ((far, z0), (far, z1), (inner, z1), (inner, z0))])
    if square:          # The corners belong to it as well.
        for k in range(4):
            c, s = [(1, 1), (-1, 1), (-1, -1), (1, -1)][k]; i = int((k + 0.5) * n / 4 - 0.5); v = bm.verts.new((x + c * outer, y + s * outer, z1))
            bm.faces.new((rows[i][1], v, rows[(i + 1) % n][1]))
    for k in range(n):
        p, q = rows[k], rows[(k + 1) % n]
        for i in range(1 if square else 0, 3): bm.faces.new((p[i], q[i], q[i + 1], p[i + 1]))
    on(b, lay, bm, mat, tone, **more)
def bar(b, lay, p, q, r, mat, tone=None, n=8, **more):
    """A round bar or a pipe from p to q."""
    p, q = Vector(p), Vector(q); bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=n, radius1=r, radius2=r, depth=(q - p).length)
    way = Vector((0, 0, 1)).rotation_difference((q - p).normalized())
    for v in bm.verts: v.co = way @ v.co + (p + q) / 2
    on(b, lay, bm, mat, tone, **more)
def rivet(b, lay, x, y, z=0.0, r=0.022, mat="brass"): disc(b, lay, x, y, r, z - 0.002, z + 0.012, mat, 0.55, r * 0.6, 6, fine=r < 0.02)
def strip(b, lay, x, y, long, wide, angle, z0, z1, mat, tone=None, off=0, **more):
    """A bar that begins off from a point and points somewhere."""
    c, s = math.cos(angle), math.sin(angle); bm = box((off, -wide / 2, z0), (off + long, wide / 2, z1))
    for v in bm.verts: v.co = Vector((x + v.co.x * c - v.co.y * s, y + v.co.x * s + v.co.y * c, v.co.z))
    on(b, lay, bm, mat, tone, **more)
def gear(b, lay, x, y, r, teeth, z0, z1, mat, turned=0.0):
    tone = rng.uniform(0.35, 0.55); disc(b, lay, x, y, r * 0.84, z0, z1, mat, tone, n=16, soft=0.006)
    for k in range(teeth): strip(b, lay, x, y, r * 0.24, r * 0.27, turned + k * 2 * math.pi / teeth, z0 + 0.004, z1 - 0.004, mat, tone, r * 0.78, soft=0.004)
    ring(b, lay, x, y, r * 0.62, r * 0.8, z1 - 0.004, z1 + 0.008, mat, tone + 0.1, fine=True)
    for k in range(5):
        a = turned + k * 2 * math.pi / 5; disc(b, lay, x + math.cos(a) * r * 0.42, y + math.sin(a) * r * 0.42, r * 0.13, z1 - 0.004, z1 + 0.0015, "black", 0.1, n=10, fine=True)
    disc(b, lay, x, y, r * 0.22, z1 - 0.01, z1 + 0.022, "steel" if mat != "steel" else "brass", 0.5, r * 0.16, 8)
def corners(b, lay, at=0.05, z=0.0, r=0.022, mat="brass"):
    for x in (at, 1 - at):
        for y in (at, 1 - at): rivet(b, lay, x, y, z, r, mat)

def redbricks(): return bricks("brick")
def gears():
    b = Block(); core(b, "black", 0.12); frame(b, 0.09, "steel", step=0.133)
    for k, lay in sides():
        corners(b, lay, 0.045); flip = rng.random() < 0.5
        p = [(0.385, 0.4, 0.27, 12, "brass"), (0.73, 0.73, 0.185, 8, "copper"), (0.765, 0.27, 0.15, 7, "steel")]
        for i, (x, y, r, teeth, mat) in enumerate(p):
            if flip: x, y = 1 - x, y
            z = [-0.095, -0.075, -0.11][i]; gear(b, lay, x, y, r, teeth, z, z + 0.05, mat, rng.uniform(0, 1))
        x = 0.24 if not flip else 0.76; bar(b, lay, (x, 0.79, -0.12), (x, 0.79, -0.05), 0.055, "iron"); bar(b, lay, (x, 0.79, -0.06), (x, 0.79, -0.035), 0.075, "brass", n=6)
    return b
def pipes():
    b = Block(); core(b, "steel", 0.12); frame(b, 0.065, "steel", step=0.133)
    for k, lay in sides():
        corners(b, lay, 0.034, r=0.017); flip = rng.random() < 0.5; m = lambda x: 1 - x if flip else x
        for x, r, mat in ((0.24, 0.088, "copper"), (0.79, 0.07, "brass")):
            x = m(x); z = -0.012 - r * 1.15
            bar(b, lay, (x, 0.055, z), (x, 0.945, z), r, mat, n=10)
            for y in (0.165, 0.835): bar(b, lay, (x, y - 0.025, z), (x, y + 0.025, z), r * 1.22, "iron", n=10)
        z = -0.075; bar(b, lay, (m(0.24), 0.5, z), (m(0.79), 0.5, z), 0.055, "copper", n=8)
        for x in (0.36, 0.67): bar(b, lay, (m(x) - 0.02, 0.5, z), (m(x) + 0.02, 0.5, z), 0.075, "brass", n=8)
        # A wheel to turn it off, and what has leaked for years.
        x = m(0.515); bar(b, lay, (x, 0.5, -0.05), (x, 0.5, -0.012), 0.022, "steel", n=6)
        ring(b, lay, x, 0.5, 0.085, 0.115, -0.03, -0.006, "red", 0.45, 12)
        for a in range(3): strip(b, lay, x, 0.5, 0.19, 0.022, a * math.pi / 3 + 0.3, -0.024, -0.012, "red", 0.4, -0.095)
        disc(b, lay, x, 0.5, 0.03, -0.02, 0.0, "brass", n=6)
        for y in (0.24, 0.77): slab(b, lay, 0.43, y - 0.05, 0.61, y + 0.05, -0.115, -0.09, "iron", soft=0.008); [rivet(b, lay, u, y, -0.088, 0.013) for u in (0.455, 0.585)]
        moss_on(b, lay, m(0.6), 0.17, 0.09, -0.115)
    return b
def dial(b, lay, x, y, r, z, turn_):
    ring(b, lay, x, y, r * 0.82, r, z - 0.03, z + 0.024, "brass", 0.5, 14, soft=0.004)
    disc(b, lay, x, y, r * 0.86, z - 0.03, z, "enamel", 0.62, n=14)
    for k in range(11):
        a = -0.7 + k * (math.pi + 1.4) / 10; big = k % 5 == 0
        strip(b, lay, x, y, r * (0.2 if big else 0.12), r * (0.07 if big else 0.04), a, z - 0.002, z + 0.002, "red" if k < 2 else "black", 0.3, r * 0.58, fine=True)
    strip(b, lay, x, y, r * 0.72, r * 0.08, turn_, z + 0.003, z + 0.008, "red", 0.45, -r * 0.14, fine=True)
    disc(b, lay, x, y, r * 0.13, z - 0.01, z + 0.014, "brass", 0.5, n=8)
def gauges():
    b = Block(); core(b, "black", 0.07); frame(b, 0.075, "brass", tone=(0.25, 0.4))
    for k, lay in sides():
        corners(b, lay, 0.038, mat="steel", r=0.02); slab(b, lay, 0.08, 0.08, 0.92, 0.92, -0.07, -0.035, "steel", 0.42, soft=0.01)
        for x in (0.115, 0.885):
            for y in (0.115, 0.885): rivet(b, lay, x, y, -0.034, 0.014)
        if k > 3:           # Above and below there is only what lets the heat out.
            for i in range(5): slab(b, lay, 0.2, 0.22 + i * 0.13, 0.8, 0.265 + i * 0.13, -0.05, -0.012, "iron", soft=0.008); slab(b, lay, 0.2, 0.27 + i * 0.13, 0.8, 0.3 + i * 0.13, -0.04, -0.033, "black", 0.1, fine=True)
            continue
        flip = rng.random() < 0.5; m = lambda x: 1 - x if flip else x
        dial(b, lay, m(0.345), 0.64, 0.215, -0.03, rng.uniform(0.2, 2.6)); dial(b, lay, m(0.745), 0.73, 0.135, -0.03, rng.uniform(0.2, 2.6))
        for i, mat in enumerate(("red", "light", "teal")):
            x = m(0.65 + i * 0.095); ring(b, lay, x, 0.5, 0.024, 0.038, -0.04, -0.018, "brass", 0.5, 8); disc(b, lay, x, 0.5, 0.027, -0.04, -0.008, mat, 0.6, 0.014, 8)
        for i in range(3):
            x = m(0.2 + i * 0.13); slab(b, lay, x - 0.016, 0.16, x + 0.016, 0.36, -0.036, -0.031, "black", 0.1, fine=True)
            y = rng.uniform(0.2, 0.32); slab(b, lay, x - 0.036, y - 0.022, x + 0.036, y + 0.022, -0.036, -0.004, "red" if i == 1 else "brass", 0.5, soft=0.006)
        slab(b, lay, m(0.73) - 0.13, 0.2, m(0.73) + 0.13, 0.36, -0.036, -0.022, "brass", 0.45, soft=0.006)
        for i in range(3): slab(b, lay, m(0.73) - 0.1, 0.235 + i * 0.04, m(0.73) + 0.1 - 0.05 * (i % 2), 0.248 + i * 0.04, -0.024, -0.0205, "black", 0.2, fine=True)
    return b
def steellamp():
    b = Block(); core(b, "light", 0.1)
    for k, lay in sides():
        ring(b, lay, 0.5, 0.5, 0.31, 0.5, -0.12, -0.012, "steel", 0.4, 16, True)
        ring(b, lay, 0.5, 0.5, 0.3, 0.375, -0.1, 0.0, "brass", 0.45, 16, soft=0.004)
        disc(b, lay, 0.5, 0.5, 0.305, -0.11, -0.05, "light", 0.5, 0.19, 16)
        for a in (0, 1): strip(b, lay, 0.5, 0.5, 0.64, 0.036, a * math.pi / 2 + math.pi / 4, -0.05, -0.018, "steel", 0.4, -0.32, soft=0.006)
        disc(b, lay, 0.5, 0.5, 0.06, -0.05, -0.004, "brass", 0.5, 0.045, 8)
        corners(b, lay, 0.09, -0.012, 0.03, "iron")
        for x, y in ((0.5, 0.065), (0.5, 0.935), (0.065, 0.5), (0.935, 0.5)): rivet(b, lay, x, y, -0.012, 0.018)
    return b
def tiles():
    b = Block(); core(b, "mortar", 0.03)
    for x in (0, 1):
        for y in (0, 1):
            for z in (0, 1):
                lo = [(0.0 if c == 0 else 0.507) + rng.uniform(0, 0.007) for c in (x, y, z)]; hi = [(0.493 if c == 0 else 1.0) - rng.uniform(0, 0.007) for c in (x, y, z)]
                bm = box(lo, hi, 0, 0.002); c = (Vector(lo) + Vector(hi)) / 2
                for _ in range(2):
                    n = Vector([(1 if k else -1) * rng.uniform(0.7, 1) for k in (x, y, z)]) if rng.random() < 0.6 else Vector(rng.choice([-1, 1], 3) * rng.uniform(0.6, 1, 3))
                    n.normalize(); far = max((v.co - c).dot(n) for v in bm.verts); cut(bm, c + n * far * rng.uniform(0.9, 0.96), n)
                tidy(bm); b.add(bm, "marble" if (x + y + z) % 2 else "slab", rng.uniform(0.35, 0.55), soft=0.01)
    for k, lay in sides():
        for _ in range(2):  # Moss grows out of the joints.
            a = rng.uniform(0.15, 0.85); moss_on(b, lay, *((a, 0.5) if rng.random() < 0.5 else (0.5, a)), 0.055, -0.012, 0.35)
    return b
def mosaic():
    b = Block(); core(b, "mortar", 0.03)
    n = 10
    for k, lay in sides():
        slab(b, lay, 0.0, 0.0, 1.0, 1.0, -0.05, -0.012, "mortar", 0.5)
        for i in range(n):
            for j in range(n):
                x, y = (i + 0.5) / n, (j + 0.5) / n; u, v = abs(x - 0.5), abs(y - 0.5); far, near, edge = u + v, min(u, v), max(u, v)
                mat = "navy" if edge > 0.4 else "marble" if edge > 0.3 and (i + j) % 2 else "ochre" if edge > 0.3 else "ochre" if far < 0.15 else "teal" if far < 0.36 and near < 0.11 else "marble" if far < 0.42 else "brick"
                if rng.random() < 0.025: continue
                g = 0.006; slab(b, lay, i / n + g, j / n + g, (i + 1) / n - g, (j + 1) / n - g, -0.03, -0.001 - rng.uniform(0, 0.006), mat, rng.uniform(0.3, 0.68), 0.003, fine=True, soft=0.006)
        if rng.random() < 0.7: moss_on(b, lay, rng.choice([0.12, 0.88]), rng.uniform(0.08, 0.3), 0.07, -0.02, 0.6)
    return b
def boiler():
    b = Block(); core(b, "black", 0.1)
    for k, lay in sides():
        if k > 3:
            ring(b, lay, 0.5, 0.5, 0.36, 0.5, -0.12, -0.02, "iron", 0.45, 16, True); disc(b, lay, 0.5, 0.5, 0.37, -0.12, -0.045, "copper", 0.45, n=16)
            ring(b, lay, 0.5, 0.5, 0.2, 0.27, -0.05, -0.02, "brass", 0.5, 16); disc(b, lay, 0.5, 0.5, 0.205, -0.05, -0.034, "steel", 0.4, n=16)
            for i in range(12): a = i * math.pi / 6; rivet(b, lay, 0.5 + math.cos(a) * 0.32, 0.5 + math.sin(a) * 0.32, -0.044, 0.018)
            strip(b, lay, 0.5, 0.5, 0.28, 0.05, 0.6, -0.036, -0.005, "brass", 0.5, -0.14, soft=0.008); corners(b, lay, 0.06, -0.02); continue
        # Sheets of copper round the belly, held by hoops.
        for x0, x1 in ((0.0, 0.5), (0.5, 1.0)):
            slab(b, lay, x0 + 0.003, 0.03, x1 - 0.003, 0.97, -0.12, -0.04 - rng.uniform(0, 0.008), "copper", 0.5, soft=0.008)
            for y in (0.17, 0.33, 0.67, 0.83):
                for x in (x0 + 0.05, x1 - 0.05): rivet(b, lay, x, y, -0.042, 0.016, "copper")
        for y0, y1 in ((0.022, 0.12), (0.88, 0.978)):
            slab(b, lay, 0.0, y0, 1.0, y1, -0.12, -0.012, "iron", soft=0.01)
            for i in range(6): rivet(b, lay, (i + 0.5) / 6, (y0 + y1) / 2, -0.012, 0.018)
        # The door of the fire, with slits.
        ring(b, lay, 0.5, 0.47, 0.215, 0.285, -0.06, -0.006, "steel", 0.45, 16, soft=0.005); disc(b, lay, 0.5, 0.47, 0.225, -0.06, -0.036, "ember", 0.5, n=16)
        for i in range(5): h = 0.47 + (i - 2) * 0.088; w = math.sqrt(0.215 ** 2 - (h - 0.47) ** 2); slab(b, lay, 0.5 - w, h - 0.028, 0.5 + w, h + 0.028, -0.05, -0.015, "steel", 0.35, soft=0.006)
        slab(b, lay, 0.18, 0.38, 0.26, 0.56, -0.05, 0.0, "steel", soft=0.008); slab(b, lay, 0.7, 0.44, 0.83, 0.5, -0.05, 0.0, "brass", soft=0.01)
        for i in range(8): a = (i + 0.5) * math.pi / 4; rivet(b, lay, 0.5 + math.cos(a) * 0.25, 0.47 + math.sin(a) * 0.25, -0.006, 0.014)
        moss_on(b, lay, rng.uniform(0.1, 0.9), 0.03, 0.07, -0.02, 0.5)
    return b
def fan():
    b = Block(); core(b, "black", 0.12)
    for k, lay in sides():
        ring(b, lay, 0.5, 0.5, 0.4, 0.5, -0.12, -0.012, "steel", 0.42, 16, True); ring(b, lay, 0.5, 0.5, 0.375, 0.425, -0.12, 0.0, "iron", 0.5, 16, soft=0.004); turned = rng.uniform(0, 1)
        for i in range(6):
            a = turned + i * math.pi / 3; c, s = math.cos(a), math.sin(a); bm = bmesh.new()
            # A blade: narrow at the axle, and one edge stands higher.
            flat = [(0.06, -0.03, -0.1), (0.36, -0.045, -0.115), (0.36, 0.115, -0.055), (0.06, 0.03, -0.075)]
            v = [bm.verts.new((0.5 + x * c - y * s, 0.5 + x * s + y * c, z + h)) for h in (-0.006, 0.006) for x, y, z in flat]
            for f in ((3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)): bm.faces.new([v[q] for q in f])
            on(b, lay, bm, "brass", rng.uniform(0.35, 0.5))
        disc(b, lay, 0.5, 0.5, 0.095, -0.11, -0.03, "copper", 0.45, 0.075, 10)
        # Bars, so that nobody loses a hand.
        for a in range(3): strip(b, lay, 0.5, 0.5, 0.78, 0.02, a * math.pi / 3 + 0.26, -0.028, -0.01, "steel", 0.5, -0.39)
        ring(b, lay, 0.5, 0.5, 0.235, 0.255, -0.026, -0.008, "steel", 0.5, 16); disc(b, lay, 0.5, 0.5, 0.045, -0.03, 0.0, "brass", 0.5, 0.03, 8); corners(b, lay, 0.065, -0.012, 0.026)
    return b
def grate():
    b = Block(); core(b, "black", 0.12); frame(b, 0.075, "steel", step=0.133)
    for k, lay in sides():
        corners(b, lay, 0.038, r=0.018)
        for i in range(5): p = 0.075 + 0.85 * (i + 1) / 6; slab(b, lay, p - 0.02, 0.07, p + 0.02, 0.93, -0.1, -0.012, "iron", soft=0.005)
        for i in range(5): p = 0.075 + 0.85 * (i + 1) / 6; slab(b, lay, 0.07, p - 0.013, 0.93, p + 0.013, -0.075, -0.024, "steel", 0.45, soft=0.004)
        moss_on(b, lay, rng.uniform(0.2, 0.8), rng.choice([0.05, 0.95]), 0.06, -0.012, 0.5)
    return b
def rustplates():
    b = Block(); core(b, "black", 0.07)
    for k, lay in sides():
        r = seed("sheets", Now.name, k); (x, u), (y, v_) = cuts(2, r, 0.38), cuts(2, r, 0.38); gone = rng.integers(6)
        for i, (x0, y0, x1, y1) in enumerate(((x, y, u, v_), (u, y, x + 1, v_), (x, v_, u, y + 1), (u, v_, x + 1, y + 1))):
            z = -rng.uniform(0.004, 0.022); g = 0.006
            if i == gone:       # A sheet has fallen off; one sees the ribs.
                for q in range(3): p = x0 + (x1 - x0) * (q + 0.5) / 3; slab(b, lay, p - 0.02, y0, p + 0.02, y1, -0.07, -0.045, "steel", 0.3)
                continue
            bm = box((x0 + g, y0 + g, -0.07), (x1 - g, y1 - g, z), 0, 0.004)
            if rng.random() < 0.5: c = Vector(((x0 + x1) / 2, (y0 + y1) / 2, 0)); n = Vector((*rng.choice([-1, 1], 2), 0)).normalized(); cut(bm, c + n * max((v.co - c).dot(n) for v in bm.verts) * 0.88, n); tidy(bm)
            on(b, lay, bm, "rust", soft=0.008)
            for p in (x0 + 0.06, x1 - 0.06):
                for q in (y0 + 0.06, y1 - 0.06):
                    if rng.random() < 0.85: rivet(b, lay, p, q, z, 0.02, "steel" if rng.random() < 0.4 else "rust")
        for _ in range(2): moss_on(b, lay, rng.uniform(0.1, 0.9), rng.uniform(0.05, 0.6), rng.uniform(0.07, 0.12), -0.022)
    return b
def stripes():
    b = Block(); core(b, "black", 0.05)
    for k, lay in sides():
        slab(b, lay, 0.004, 0.004, 0.996, 0.996, -0.06, -0.016, "black", 0.4, soft=0.008)
        for i in range(-1, 4):
            a = i * 0.5 + 0.125; bm = box((-1, -1, -0.03), (2, 2, -0.002))
            for p, n in (((a, 0, 0), (-1, -1, 0)), ((a + 0.25, 0, 0), (1, 1, 0)), ((0.006, 0, 0), (-1, 0, 0)), ((0.994, 0, 0), (1, 0, 0)), ((0, 0.006, 0), (0, -1, 0)), ((0, 0.994, 0), (0, 1, 0))):
                if bm.faces: cut(bm, Vector(p), Vector(n).normalized())
            if len(bm.faces) < 5: bm.free(); continue
            tidy(bm); on(b, lay, bm, "yellow", rng.uniform(0.42, 0.55), soft=0.006)
        corners(b, lay, 0.07, -0.004, 0.026, "steel")
    return b
def engine():
    b = Block(); core(b, "black", 0.12); frame(b, 0.07, "iron", step=0.133)
    for k, lay in sides():
        corners(b, lay, 0.036, r=0.018)
        if k > 3:
            for x in (0.3, 0.7):
                slab(b, lay, x - 0.15, 0.1, x + 0.15, 0.9, -0.12, -0.05, "red", 0.42, soft=0.014)
                for y in (0.26, 0.5, 0.74): disc(b, lay, x, y, 0.07, -0.055, -0.012, "brass", 0.5, 0.055, 8); disc(b, lay, x, y, 0.036, -0.02, -0.006, "black", 0.2, n=8)
            continue
        # The jacket with its ribs, the sump under it, pipes for the fuel.
        slab(b, lay, 0.1, 0.36, 0.9, 0.9, -0.12, -0.095, "steel", 0.35)
        for i in range(7): y = 0.4 + i * 0.077; slab(b, lay, 0.1, y - 0.017, 0.9, y + 0.017, -0.11, -0.024, "iron", 0.5, soft=0.005)
        slab(b, lay, 0.45, 0.36, 0.55, 0.92, -0.11, -0.008, "red", 0.45, soft=0.012)
        for y in (0.44, 0.64, 0.84): rivet(b, lay, 0.5, y, -0.008, 0.026)
        slab(b, lay, 0.09, 0.08, 0.91, 0.3, -0.12, -0.035, "red", 0.42, soft=0.014)
        for i in range(4): x = 0.2 + i * 0.2; disc(b, lay, x, 0.19, 0.06, -0.04, -0.012, "steel", 0.5, 0.05, 8); disc(b, lay, x, 0.19, 0.03, -0.02, -0.002, "brass", 0.5, n=6)
        bar(b, lay, (0.08, 0.33, -0.045), (0.92, 0.33, -0.045), 0.026, "copper", n=8)
        for x in (0.24, 0.76): bar(b, lay, (x, 0.33, -0.04), (x, 0.8, -0.022), 0.02, "copper", n=6); bar(b, lay, (x, 0.78, -0.05), (x, 0.84, -0.024), 0.034, "brass", n=6)
    return b
def patina():
    b = Block(); core(b, "copper", 0.05)
    for k, lay in sides():
        r = seed("sheets", Now.name, k); xs = cuts(3, r, 0.3)
        for x0, x1 in zip(xs, [*xs[1:], xs[0] + 1]):
            h = cuts(2, r, 0.35)
            for y0, y1 in zip(h, [h[1], h[0] + 1]):
                z = -rng.uniform(0.012, 0.024); mat = "copper" if rng.random() < 0.22 else "patina"
                slab(b, lay, x0 + 0.005, y0 + 0.004, x1 - 0.005, y1 - 0.004, -0.06, z, mat, None, 0.003, soft=0.008)
                for x in (x0 + 0.05, x1 - 0.05): [rivet(b, lay, x, y, z, 0.013, mat) for y in (y0 + 0.045, y1 - 0.045)]
            bar(b, lay, (x0, 0.0, -0.016), (x0, 1.0, -0.016), 0.016, "patina", n=6)
        moss_on(b, lay, rng.uniform(0.1, 0.9), rng.uniform(0.05, 0.4), 0.09, -0.02)
    return b
def coils():
    b = Block(); core(b, "black", 0.12); frame(b, 0.08, "steel", step=0.133)
    for k, lay in sides():
        corners(b, lay, 0.04)
        for i in range(9): y = 0.125 + i * 0.09375; bar(b, lay, (0.07, y, -0.065), (0.93, y, -0.065), 0.044, "copper", 0.3 + 0.2 * (i % 2) + rng.uniform(0, 0.1), n=8)
        for x in (0.3, 0.7): slab(b, lay, x - 0.04, 0.07, x + 0.04, 0.93, -0.06, -0.01, "steel", soft=0.01); [rivet(b, lay, x, y, -0.01, 0.022) for y in (0.14, 0.86)]
        ring(b, lay, 0.5, 0.5, 0.05, 0.1, -0.05, -0.004, "brass", 0.5, 12); disc(b, lay, 0.5, 0.5, 0.055, -0.05, -0.012, "ember", 0.55, 0.03, 10)
    return b
def moss_on(b, lay, x, y, size, z, flat=1.0, thick=1):
    """A cushion of moss on any side, z deep. The flatter, the less it hides."""
    for _ in range(3):
        u, v, r = x + rng.normal(0, size * 0.5), y + rng.normal(0, size * 0.35), rng.uniform(0.45, 0.9) * size
        top = min(z + 0.02 * flat, -0.004)
        disc(b, lay, u, v, r, z - 0.03, top, "turf", 0.16, r * 0.62, 7, rng.uniform(0, 1))
        for _ in range(int(800 * r * thick)):
            t, q, w = rng.uniform(0, 6.28), math.sqrt(rng.random()) * r, rng.uniform(0, 6.28); a, c, h = u + math.cos(t) * q, v + math.sin(t) * q, top - (top - z) * (q / r) ** 3
            l, n = rng.uniform(0.016, 0.03), 0.006; bm = bmesh.new()
            bm.faces.new([bm.verts.new(p) for p in ((a - n * math.sin(w), c + n * math.cos(w), h - 0.003), (a + n * math.sin(w), c - n * math.cos(w), h - 0.003), (a + l * math.cos(w), c + l * math.sin(w), h + 0.01))])
            on(b, lay, bm, "turf", rng.uniform(0.2, 0.75), fine=True)

# ---- Nature: trees, rocks and ores of far lands, and what is made of them. Something lives on most of them.
def leaf(b, lay, x, y, way, long, wide, mat, z=-0.012, tone=None, lobes=False):
    """A small leaf that lies on a side. With lobes it has the three points of a maple."""
    c, s = math.cos(way), math.sin(way); t = rng.uniform(0.3, 0.75) if tone is None else tone
    outline = [(0, 0), (0.1, 0.42), (0.02, 0.95), (0.4, 0.55), (0.62, 0.62), (1, 0), (0.62, -0.62), (0.4, -0.55), (0.02, -0.95), (0.1, -0.42)] if lobes else [(0, 0), (0.3, 0.5), (0.65, 0.42), (1, 0), (0.65, -0.42), (0.3, -0.5)]
    bm = bmesh.new(); middle = bm.verts.new((x + c * long * 0.4, y + s * long * 0.4, z + 0.004)); edge = []
    for u, v in outline: u, v = u * long, v * wide; edge.append(bm.verts.new((x + c * u - s * v, y + s * u + c * v, z + rng.uniform(-0.004, 0.006))))
    for k in range(len(edge)): bm.faces.new((middle, edge[k], edge[(k + 1) % len(edge)]))
    on(b, lay, bm, mat, t, fine=True)
def sprig(b, lay, x, y, way, long, mat, size=0.06, many=7, lobes=False, z=-0.012, stalk="oak"):
    """A twig with leaves on both sides."""
    c, s = math.cos(way), math.sin(way); strip(b, lay, x, y, long, 0.012, way, z - 0.01, z, stalk, 0.2, fine=True)
    for k in range(many):
        u = long * (k + 1) / many; turn_ = way if k == many - 1 else way + (0.9 if k % 2 else -0.9) + rng.normal(0, 0.15)
        leaf(b, lay, x + c * u, y + s * u, turn_, size * rng.uniform(0.8, 1.2), size * (0.5 if lobes else 0.6), mat, z + rng.uniform(0, 0.008), lobes=lobes)
def tuft(b, lay, x, y, long, mat="straw", many=9, z=-0.012):
    """Grass that has found a crack."""
    for _ in range(many):
        a = math.pi / 2 + rng.normal(0, 0.5); l = long * rng.uniform(0.6, 1); u = x + rng.normal(0, 0.02); c, s = math.cos(a), math.sin(a); n = 0.007
        bm = bmesh.new(); h = z + rng.uniform(0, 0.008)
        bm.faces.new([bm.verts.new(p) for p in ((u - n, y, h), (u + n, y, h), (u + c * l * 0.55 + n * 0.8, y + s * l * 0.6, h + 0.003), (u + c * l * 1.2, y + s * l, h))]); on(b, lay, bm, mat, rng.uniform(0.25, 0.8), fine=True)
def shelf(b, side, a, h, r, mat="ochre"):
    """A mushroom that grows out of a trunk."""
    bm = bmesh.new(); low, high = [], []
    for k in range(6):
        t = math.pi * k / 5; low.append(bm.verts.new((a + math.cos(t) * r * 0.8, 0.075 - math.sin(t) * 0.05, h))); high.append(bm.verts.new((a + math.cos(t) * r, 0.075 - math.sin(t) * 0.073, h + 0.025)))
    bm.faces.new(high); bm.faces.new(low)
    for k in range(5): bm.faces.new((low[k], low[k + 1], high[k + 1], high[k]))
    bm.faces.new((low[0], high[0], high[5], low[5])); turn(bm, side); outward(bm, sum((v.co for v in bm.verts), Vector()) / len(bm.verts)); b.add(bm, mat, rng.uniform(0.4, 0.6), soft=0.005, wrap=SIDE_OF[side])
def strips(wide, breaks, each=None):
    """What bark, columns and the like are made of: strips that stand side by side round the block, each broken here and there. Gives for each its two edges, bottom and top."""
    for side in range(4):
        r = seed("strips", Now.name, side); many = max(2, round(2 / sum(wide))); xs = cuts(many, r, wide[0])
        for i, (x0, x1) in enumerate(zip(xs, [*xs[1:], xs[0] + 1])):
            def broken(v): return list(np.sort(seed("breaks", Now.name, side, i, v).uniform(0.06, 0.94, seed("many", Now.name, side, i, v).integers(*breaks))))
            here = broken(Now.v); above = Now.v; k = 0
            if not here: continue
            while True:     # one without any break only carries the one from below on
                above = beside(above, Now.many, (0, 0, 1)); k += 1; there = broken(above)
                if there or k > 3: break
            here.append(k + (there[0] if there else 0.5))
            for z0, z1 in zip(here, here[1:]):
                if z1 - z0 > 0.05: yield side, x0, x1, z0, z1
def trunk(bark, wood, wide=(0.17, 0.27), breaks=(1, 3), lean=0.0, out=0.035, chamfer=0.05):
    """A log with plates of bark; what makes one kind differ from another is how wide and long they are. They go on where another log stands on it or beside it."""
    b = Block(); core(b, "gap", 0.083, 0.015)
    b.add(box((0.085, 0.085, 0.0), (0.915, 0.915, 0.985), 0.02), wood, 0.62, lambda v: Vector((v[2] * 1.0, v[0] - 0.47, v[1] - 0.53)), fine=True)
    for side, x0, x1, z0, z1 in strips(wide, (max(breaks[0], 1), max(breaks[1], 2))):
        parts = max(1, round((z1 - z0) / 0.34)) if lean else 1; deep = rng.uniform(0, out); bm = bmesh.new(); rows = []; far = rng.uniform(0, 9)
        for k in range(parts + 1):
            t = k / parts; z = z0 + 0.003 + (z1 - z0 - 0.006) * t; sway = lean * math.sin(z * 2 * math.pi)
            rows.append([bm.verts.new((x, y, z + rng.uniform(-0.006, 0.006) * (0 < k < parts))) for x, y in ((x0 + 0.003 + sway, 0.1), (x1 - 0.003 + sway, 0.1), (x1 - 0.003 + sway, deep + rng.uniform(0, 0.012)), (x0 + 0.003 + sway, deep + rng.uniform(0, 0.012)))])
        for p, q in zip(rows, rows[1:]):
            for k in range(4): bm.faces.new((p[k], p[(k + 1) % 4], q[(k + 1) % 4], q[k]))
        bm.faces.new(rows[0]); bm.faces.new(rows[-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); turn(bm, side)
        d = np.full(6, 0.0); d[:4] = rng.uniform(0.012, 0.03, 4); b.add(bm, bark, rng.uniform(0.22, 0.6), soft=min(0.022, (x1 - x0) * 0.16), wrap=SIDE_OF[side], skin=d)
    rim(b, bark); return b
def rim(b, bark):
    """The bark as one sees it at the ends of a log."""
    for _, lay in list(sides())[4:]:
        for k in range(4):
            for i in range(5):
                x0, x1 = max(i / 5 + rng.uniform(-0.02, 0.02), 0), min((i + 1) / 5 + rng.uniform(-0.02, 0.02), 1); bm = box((x0, 0.0, -0.08), (x1, 0.088 + rng.uniform(-0.01, 0.004), -rng.uniform(0.001, 0.01))); turn(bm, k); on(b, lay, bm, bark, rng.uniform(0.3, 0.55), fine=True, soft=0.01)
def walls(): return [(k, lay) for k, lay in sides() if k < 4]
def maple():
    b = trunk("maplebark", "maple", (0.14, 0.2), (1, 3), out=0.03); moss(b, 2, (0.15, 0.5))
    k = rng.integers(4); [shelf(b, k, 0.35 + 0.16 * i, 0.3 + 0.17 * i, 0.1 - 0.015 * i) for i in range(3)]
    for _, lay in walls(): sprig(b, lay, rng.uniform(0.15, 0.3), rng.uniform(0.5, 0.75), rng.uniform(-0.2, 0.7), 0.25, "redleaf", 0.095, 4, True, -0.004)
    return b
def acacia():
    b = trunk("acaciabark", "acacia", (0.2, 0.3), (0, 2), 0.04, 0.045)
    moss(b, 3, (0.2, 0.9), mat="lichen"); return b
def redwood():
    b = trunk("redbark", "redwood", (0.1, 0.15), (0, 2), 0.02, 0.05); moss(b, 3, (0.08, 0.45))
    for _, lay in walls(): sprig(b, lay, rng.uniform(0.2, 0.8), 0.02, math.pi / 2 + rng.normal(0, 0.3), 0.3, "turf", 0.1, 9, z=-0.004, stalk="turf")
    return b
def palm():
    """The rings that its old leaves have left."""
    b = Block(); core(b, "gap", 0.083, 0.015); r = seed("rings", Now.name)
    b.add(box((0.085, 0.085, 0.0), (0.915, 0.915, 0.985), 0.02), "palm", 0.62, lambda v: Vector((v[2], v[0] - 0.47, v[1] - 0.53)), fine=True)
    many = 6
    for k in range(many):
        z0, z1 = k / many, (k + 1) / many
        for side in range(4):
            xs = cuts(3, r, 0.22)
            for x0, x1 in zip(xs, [*xs[1:], xs[0] + 1]):
                o = rng.uniform(0, 0.014); g = 0.004; bm = box((x0 + g, o, z0), (x1 - g, 0.1, z1 - 0.004))
                for v in bm.verts:
                    if v.co.y < 0.05 and v.co.z < z0 + 0.01: v.co.y += 0.045
                    elif v.co.y < 0.05: v.co.z += rng.uniform(-0.02, 0.0)
                turn(bm, side); b.add(bm, "palmbark", rng.uniform(0.28, 0.58), soft=0.009, wrap=SIDE_OF[side], skin=np.array([*rng.uniform(0.01, 0.025, 4), 0, 0]))
        for _, lay in walls():
            for _ in range(5): leaf(b, lay, rng.uniform(0, 1), z1 - 0.01, -math.pi / 2 + rng.normal(0, 0.25), rng.uniform(0.05, 0.1), 0.007, "straw", -0.006)
    rim(b, "palmbark"); moss(b, 1, (0.1, 0.4)); return b
def canes(b, mat, upright=True):
    """Round canes side by side, with a knot every now and then."""
    n = 4; r = 0.5 / n
    for i in range(n):
        for j in range(n):
            if 0 < i < n - 1 and 0 < j < n - 1: continue
            x, y = (i + 0.5) / n, (j + 0.5) / n; q_ = seed("cane", Now.name, i, j); w = r * q_.uniform(0.94, 0.99); tone = q_.uniform(0.35, 0.65); far = rng.uniform(0, 9)
            def add(z0, z1, a, m, t, **more):
                bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=a / math.cos(math.pi / 8), radius2=a / math.cos(math.pi / 8), depth=z1 - z0)
                q = math.pi / 8
                for v in bm.verts: c, s = v.co.x, v.co.y; v.co = Vector((x + c * math.cos(q) - s * math.sin(q), y + c * math.sin(q) + s * math.cos(q), v.co.z + (z0 + z1) / 2))
                b.add(bm, m, t, lambda p: Vector((p[2] + far, p[0], p[1])), **more)
            knot = rng.uniform(0.2, 0.8); add(0, 1, w * 0.95, mat, tone); add(knot - 0.012, knot + 0.022, w, mat, tone + 0.22)
            add(knot - 0.03, knot - 0.013, w * 0.965, mat, 0.12, fine=True); add(0.98, 1.0005, w * 0.62, "gap", 0.3, fine=True); add(-0.0005, 0.02, w * 0.62, "gap", 0.3, fine=True)
def bamboo():
    b = Block(); core(b, "gap", 0.1, 0.03); canes(b, "cane")
    for _, lay in walls():
        for _ in range(2): sprig(b, lay, rng.uniform(0.1, 0.9), rng.uniform(0.3, 0.8), rng.uniform(0.3, 2.8), 0.14, "turf", 0.12, 4, z=-0.003, stalk="cane")
    return b
def granite():
    b = Block(); core(b, "dark", 0.07); stones(b, scatter(13, 0.36), "granite", 0.009, 0.034, 0.02, 3, (0.32, 0.62))
    moss(b, 2, (0.1, 0.5)); moss(b, 1, (0.4, 0.9), mat="lichen"); return b
def marble():
    b = Block(); core(b, "mortar", 0.06); stones(b, scatter(9, 0.42), "veined", 0.005, 0.012, 0.012, 2, (0.62, 0.82))
    lays = list(sides())
    for _, lay in walls(): tuft(b, lay, rng.uniform(0.2, 0.8), rng.uniform(0.0, 0.3), 0.12, "turf", 8, -0.004)
    moss_on(b, lays[4][1], *rng.uniform(0.2, 0.8, 2), 0.09, -0.03); return b
def redsandstone():
    b = Block(); core(b, "gap", 0.075); beds(b, "redrock", 6, 0.4, 0.035, 0.014)
    for _, lay in walls(): tuft(b, lay, rng.uniform(0.15, 0.85), rng.uniform(0.05, 0.6), 0.13)
    return b
def beds(b, mat, many, uneven, deep, soft, tones=(0.3, 0.6)):
    """Rock that was laid down bed by bed. The beds run on through all blocks; every other one is worn deeper."""
    r = seed("beds", Now.name); z = np.cumsum(r.uniform(1 - uneven, 1 + uneven, many)); z = [0.0, *(z / z[-1])]; shift = z[1] * 0.45
    courses(b, [(z[k] - shift, z[k + 1] - shift, *(cuts(2, r, 0.35) if a == k % 2 else [r.uniform(0.05, 0.95)] for a in (0, 1)), r.uniform(deep * 0.5, deep) if k % 2 else 0.0) for k in range(many)], mat, 0.0035, soft, tones, 0, 0.01, None, 0.004, 0.02)
def redsand(mat="redsand", pebble="redrock"):
    """Sand that the wind has laid in ripples."""
    b = Block(); core(b, mat, 0.035)
    for k, lay in sides():
        h, bend = waves(lay.side, 2), waves(lay.side, 1, "bend")
        ripple = lambda i, j, n: -0.013 + 0.011 * math.cos(12 * math.pi * (j / n + 0.035 * bend(i / n, j / n))) * (0.6 + 0.4 * h(i / n, j / n))
        ground(b, lay, mat, 0.5, ripple, lambda i, j, n: 0.0 if i in (0, n) and j in (0, n) else -0.004 if i in (0, n) or j in (0, n) else ripple(i, j, n), 12)
        for _ in range(3): disc(b, lay, *rng.uniform(0, 1, 2), rng.uniform(0.025, 0.05), -0.05, -0.001, pebble, None, 0.02, 7, soft=0.008)
        if k < 5: tuft(b, lay, rng.uniform(0, 1), rng.uniform(0.0, 1.0), 0.15)
    return b
def obsidian():
    b = Block(); core(b, "violet", 0.085); stones(b, scatter(13, 0.34), "obsidian", 0.01, 0.006, 0.03, 6, (0.12, 0.5)); return b
def jade():
    b = Block(); core(b, "earth", 0.07); stones(b, scatter(16, 0.32), "jade", 0.013, 0.045, 0.02, 3, (0.38, 0.68)); moss(b, 3, (0.1, 0.9), 1); return b
def lode(mat, way=0, host="stone", other=None, size=1.0):
    """Rock with something dear in it: 0 nuggets, 1 short thick crystals, 2 long thin ones. Every third may be of another kind."""
    b = Block(); core(b, "dark", 0.1); holes = []
    for axis, s, o, n in faces():
        for _ in range(2):
            for _ in range(60):
                p = [0.0] * 3; p[axis] = float(s); p[o[0]], p[o[1]] = rng.uniform(0.2, 0.8, 2)
                if all(np.linalg.norm(np.array(p) - h[0]) > 0.42 for h in holes): holes.append((np.array(p), np.array(n, float))); break
    rock(b, host)
    for p, n in holes:
        # What it lies in: a hollow with a rough edge.
        k = side_of(n); a, c = [q for q in range(3) if not n[q]]; r = 0.115; bm = bmesh.new(); at = lambda t, r, deep: Vector([p[q] - n[q] * deep + (math.cos(t) * r if q == a else math.sin(t) * r if q == c else 0) for q in range(3)])
        rows = [[bm.verts.new(at(t * math.pi / 4, r * w * f, deep)) for t, w in enumerate(uneven)] for uneven in [rng.uniform(0.75, 1.25, 8)] for f, deep in ((1.15, 0.03), (0.95, -0.001), (0.7, 0.022))]
        for q, u in zip(rows, rows[1:]):
            for t in range(8): bm.faces.new((q[t], q[(t + 1) % 8], u[(t + 1) % 8], u[t]))
        bm.faces.new(rows[2]); outward(bm, Vector(p - n * 0.4)); b.add(bm, "dark", 0.75, wrap=k)
        for i in range(7 if way != 1 else 5):
            side = rng.normal(0, 0.05, 3) * (1 - abs(n)); big = 1.25 if i == 0 else 0.85
            if way == 0:
                r = rng.uniform(0.05, 0.078) * big * size; c_ = p - n * (r * 0.75 + 0.006) + side * 1.7
                bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=1, radius=r)
                for v in bm.verts: v.co = v.co * rng.uniform(0.8, 1.15) + Vector(c_)
                b.add(bm, other if other and i % 3 == 2 else mat, rng.uniform(0.4, 0.65), soft=0.006, wrap=k)
            else: crystal(b, p - n * 0.1 + side, n * (1.3 if way == 1 else 0.7) + rng.normal(0, 0.4, 3), rng.uniform(0.16, 0.2) * big if way == 1 else rng.uniform(0.22, 0.3) * big, (rng.uniform(0.06, 0.08) if way == 1 else rng.uniform(0.032, 0.05)) * big, mat, k)
    if host == "stone": moss(b, 1, (0.1, 0.5))
    return b
def silverore(): return lode("silver")
def rubyore(): return lode("ruby", 1, "slab")
def emeraldore(): return lode("emerald", 2)

def boards(mat, rows, wide, nails="iron"):
    """Boards along every wall, so many over one another, and so many side by side on the top. Each ends somewhere in the block, and the next one begins there."""
    b = Block(); core(b, "gap", 0.05); r = seed("boards", Now.name); g = 0.005
    for k, lay in sides():
        last = r.uniform(0, 1); ys = [q / rows for q in range(rows)] if k < 4 else cuts(wide, r, 0.6 / wide)
        for y0, y1 in zip(ys, [*ys[1:], ys[0] + 1]):
            end = (last + r.uniform(0.3, 0.7)) % 1; last = end; end = min(max(end, 0.08), 0.92); axis = [0, 1, 0, 1, 0, 0][k]; off = rng.uniform(-9, 9, 3)
            on(b, lay, box((end + g, y0 + g, -0.065), (end + 1 - g, y1 - g, -rng.uniform(0, 0.013)), 0, 0.002), mat, rng.uniform(0.33, 0.6), slant=True, soft=0.013, skin=np.zeros(6),
               place=lambda v, a=axis, off=off: Vector((v[a] + off[0], v[(a + 1) % 3] + off[1], v[(a + 2) % 3] + off[2])))
            if nails and k < 4:
                for x in (end + 0.05, end + 0.95): disc(b, lay, x % 1, (y0 + y1) / 2, 0.015, -0.02, 0.002, nails, 0.55, 0.008, 6, fine=True)
    return b
def mapleboards(): return boards("maple", 4, 3, "brass")
def acaciaboards(): return boards("acacia", 3, 2)
def palmboards(): return boards("palm", 6, 3, None)
def redwoodboards(): return boards("redwood", 3, 2, "steel")
def bambooboards():
    """Split canes tied together."""
    b = Block(); core(b, "gap", 0.07)
    for k, lay in sides():
        n = 6
        for i in range(n):
            y = (i + 0.5) / n; w = 0.5 / n; tone = rng.uniform(0.35, 0.65); far = rng.uniform(0, 9); knot = 0.3 + 0.4 * seed("knot", k, i).random()
            bm = bmesh.new(); ends = []
            for x in (knot, knot + 1): ends.append([bm.verts.new((x, y + math.cos(t) * w * 0.97, -0.075 + math.sin(t) * 0.07)) for t in (0, 0.8, 1.57, 2.34, 3.1415)])
            for q in range(4): bm.faces.new((ends[0][q], ends[1][q], ends[1][q + 1], ends[0][q + 1]))
            bm.faces.new(ends[0]); bm.faces.new(ends[1][::-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
            axis = [0, 1, 0, 1, 0, 0][k]; on(b, lay, bm, "drycane", tone, slant=True, place=lambda v, a=axis: Vector((v[a] + far, v[(a + 1) % 3], v[(a + 2) % 3])))
            for x in (knot, (knot + rng.uniform(0.4, 0.6)) % 1): slab(b, lay, x - 0.006, y - w * 0.8, x + 0.006, y + w * 0.8, -0.03, -0.004, "drycane", 0.16, fine=True)
        for x in (0.16, 0.84):
            slab(b, lay, x - 0.035, 0.0, x + 0.035, 1.0, -0.05, -0.001, "rope", 0.4, soft=0.01)
            for q in range(24): strip(b, lay, x - 0.035, (q + 0.1) / 24, 0.075, 0.008, 0.35, -0.004, 0.0005, "rope", 0.1, fine=True)
    return b
def granitebricks():
    b = Block(); core(b, "mortar", 0.034); courses(b, [(0, 0.5, [0.0, 0.5], [0.0, 0.5]), (0.5, 1, [0.25, 0.75], [0.25, 0.75])], "granite", 0.01, 0.02, (0.35, 0.62), 0, 0.01)
    moss(b, 2, (0.1, 0.5)); return b
def panel(b, lay, x0, y0, x1, y1, z0, z1, mat, edge=0.03, tone=None):
    """A raised field with slanted edges."""
    bm = bmesh.new(); low = [bm.verts.new((*p, z0)) for p in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))]; high = [bm.verts.new((*p, z1)) for p in ((x0 + edge, y0 + edge), (x1 - edge, y0 + edge), (x1 - edge, y1 - edge), (x0 + edge, y1 - edge))]
    bm.faces.new(high)
    for k in range(4): bm.faces.new((low[k], low[(k + 1) % 4], high[(k + 1) % 4], high[k]))
    on(b, lay, bm, mat, tone)
def marblebricks():
    b = Block(); core(b, "veined", 0.06); frame(b, 0.1, "veined", 0.012, (0.68, 0.8))
    for k, lay in sides():
        for x0, y0, x1, y1 in ((0.1, 0.1, 0.9, 0.13), (0.1, 0.87, 0.9, 0.9), (0.1, 0.13, 0.13, 0.87), (0.87, 0.13, 0.9, 0.87)): slab(b, lay, x0, y0, x1, y1, -0.06, -0.018, "gold", 0.5)
        panel(b, lay, 0.14, 0.14, 0.86, 0.86, -0.06, -0.012, "veined", 0.035, 0.76)
    return b
def redsandbricks():
    b = Block(); core(b, "gap", 0.05)
    courses(b, [(0, 0.3, [0.0, 0.5], [0.0, 0.5]), (0.3, 0.7, [0.25], [0.25], 0.028), (0.7, 1, [0.0, 0.5], [0.0, 0.5])], "redrock", 0.008, 0.014, (0.4, 0.66), 0, 0.008, lambda v: v)
    for k, lay in walls():      # a carved band
        for i in range(4):
            x = (i + 0.5) / 4; strip(b, lay, x, 0.5 - 0.088, 0.125, 0.125, math.pi / 4, -0.05, -0.014, "redrock", 0.72, soft=0.006)
        tuft(b, lay, rng.uniform(0.2, 0.8), 0.0, 0.11)
    return b
def obsidianbricks():
    b = Block(); core(b, "violet", 0.06)
    for k, lay in sides():
        for i in range(2):
            for j in range(2):
                x, y, g = i / 2, j / 2, 0.012; bm = bmesh.new(); q = [bm.verts.new(p) for p in ((x + g, y + g, -0.055), (x + 0.5 - g, y + g, -0.055), (x + 0.5 - g, y + 0.5 - g, -0.055), (x + g, y + 0.5 - g, -0.055))]; t = 0.07; z = -0.012
                e = [bm.verts.new(p) for p in ((x + g + t, y + g + t, z), (x + 0.5 - g - t, y + g + t, z), (x + 0.5 - g - t, y + 0.5 - g - t, z), (x + g + t, y + 0.5 - g - t, z))]; c = bm.verts.new((x + 0.25, y + 0.25, -0.002))
                for m in range(4): bm.faces.new((q[m], q[(m + 1) % 4], e[(m + 1) % 4], e[m])); bm.faces.new((e[m], e[(m + 1) % 4], c))
                on(b, lay, bm, "obsidian", rng.uniform(0.2, 0.45))
    frame(b, 0.014, "obsidian", 0.003, (0.28, 0.32))
    return b
def jadebricks():
    b = Block(); core(b, "jade", 0.07); frame(b, 0.12, "jade", 0.016, (0.35, 0.5))
    for k, lay in sides():
        ring(b, lay, 0.5, 0.5, 0.3, 0.38, -0.07, -0.012, "gold", 0.45, 12); disc(b, lay, 0.5, 0.5, 0.29, -0.07, -0.03, "jade", 0.68, 0.27, 12)
        for t in range(5):
            a = t * 2 * math.pi / 5 + math.pi / 2; disc(b, lay, 0.5 + math.cos(a) * 0.14, 0.5 + math.sin(a) * 0.14, 0.082, -0.05, -0.014, "jade", 0.82, 0.05, 8, fine=True)
        disc(b, lay, 0.5, 0.5, 0.05, -0.05, -0.006, "gold", 0.55, 0.035, 8)
        for x in (0.17, 0.83):
            for y in (0.17, 0.83): disc(b, lay, x, y, 0.05, -0.07, -0.02, "jade", 0.6, 0.03, 6)
    return b
def silverplates():
    b = Block(); core(b, "dark", 0.06); frame(b, 0.1, "silver", 0.012, (0.45, 0.6))
    for k, lay in sides():
        for i in (0, 1):
            for j in (0, 1): slab(b, lay, 0.106 + i * 0.4, 0.106 + j * 0.4, 0.494 + i * 0.4, 0.494 + j * 0.4, -0.07, -0.03, "silver", rng.uniform(0.35, 0.6), soft=0.012)
        ring(b, lay, 0.5, 0.5, 0.17, 0.215, -0.05, -0.01, "silver", 0.72, 12); disc(b, lay, 0.5, 0.5, 0.165, -0.05, -0.022, "steel", 0.4, n=12, soft=0.006)
        for t in range(6): leaf(b, lay, 0.5, 0.5, t * math.pi / 3, 0.15, 0.06, "silver", -0.016, 0.75)
        corners(b, lay, 0.05, 0.0, 0.022, "silver"); [rivet(b, lay, x, y, 0, 0.018, "silver") for x, y in ((0.5, 0.05), (0.5, 0.95), (0.05, 0.5), (0.95, 0.5))]
    return b
def gembricks(mat, metal):
    b = Block(); core(b, "dark", 0.075); frame(b, 0.075, metal, 0.01, (0.4, 0.55))
    for k, lay in sides():
        for i in range(2):
            for j in range(2):
                x, y = 0.29 + i * 0.42, 0.29 + j * 0.42; bm = bmesh.new(); tone = rng.uniform(0.32, 0.55); rows = []
                for r, z in ((0.2, -0.07), (0.2, -0.045), (0.115, -0.012)):
                    c = r * 0.42; rows.append([bm.verts.new((x + p, y + q, z)) for p, q in ((-r, -r + c), (-r + c, -r), (r - c, -r), (r, -r + c), (r, r - c), (r - c, r), (-r + c, r), (-r, r - c))])
                bm.faces.new(rows[2])
                for a, d in zip(rows, rows[1:]):
                    for m in range(8): bm.faces.new((a[m], a[(m + 1) % 8], d[(m + 1) % 8], d[m]))
                on(b, lay, bm, mat, tone)
        for lo, hi in (((0.485, 0.07), (0.515, 0.93)), ((0.07, 0.485), (0.93, 0.515))): slab(b, lay, *lo, *hi, -0.07, -0.025, metal, 0.45)
        disc(b, lay, 0.5, 0.5, 0.055, -0.06, -0.008, metal, 0.6, 0.035, 8); corners(b, lay, 0.0375, 0, 0.018, metal)
    return b
def rubybricks(): return gembricks("ruby", "gold")
def emeraldbricks(): return gembricks("emerald", "silver")

# ---- What the game began with: once these were pictures on plain cubes.
def drift(mat, bumps=0.012, n=6, slope=3, tone=0.5, deep=0.014):
    """Soft ground: every side is one gentle surface."""
    b = Block(); core(b, mat, 0.035)
    for k, lay in sides():
        h = waves(lay.side, slope); high = lambda i, j, m: -deep + bumps * 0.6 * h(i / m, j / m)
        ground(b, lay, mat, tone, high, lambda i, j, m: (0.0 if i in (0, m) and j in (0, m) else -0.003) if i in (0, m) or j in (0, m) else high(i, j, m), n)
    return b
def lump(b, lay, x, y, r, z, high, mat, tone=None, n=8, flat=0.6, **more):
    """A low dome."""
    bm = bmesh.new(); t0 = rng.uniform(0, 1); rows = [[bm.verts.new((x + math.cos(t0 + k * 2 * math.pi / n) * q, y + math.sin(t0 + k * 2 * math.pi / n) * q, h)) for k in range(n)] for q, h in ((r, z), (r * 0.86, z + high * flat), (r * 0.5, z + high))]
    bm.faces.new(rows[2])
    for a, c in zip(rows, rows[1:]):
        for k in range(n): bm.faces.new((a[k], a[(k + 1) % n], c[(k + 1) % n], c[k]))
    on(b, lay, bm, mat, tone, **more)
def thread(b, lay, x, y, way, mat, wide=0.012, steps=5, long=0.12, z=-0.012, fork=0.4):
    """A root or a crack that wanders over a side and splits."""
    for k in range(steps):
        way += rng.normal(0, 0.45); u, v = x + math.cos(way) * long, y + math.sin(way) * long
        strip(b, lay, x, y, long * 1.08, wide * (1 - 0.6 * k / steps), way, z - 0.012, z, mat, rng.uniform(0.4, 0.7), fine=True)
        if rng.random() < fork and steps - k > 2: thread(b, lay, u, v, way + rng.choice([-0.8, 0.8]), mat, wide * 0.6, steps - k - 2, long * 0.8, z, 0)
        x, y = u, v

def tablet(b, lay, x0, y0, x1, y1, z0, z1, mat, tone=None, **more): on(b, lay, box((x0, y0, z0), (x1, y1, z1)), mat, tone, slant=True, **more)
def gravel():
    b = Block(); core(b, "earth", 0.075); stones(b, scatter(44, 0.215), dict(pebble=0.5, stone=0.3, granite=0.2), 0.012, 0.034, 0.045, 1, (0.3, 0.65)); return b
def rubble():
    b = Block(); core(b, "earth", 0.085); stones(b, scatter(26, 0.27), "stone", 0.014, 0.045, 0.05, 4, (0.28, 0.66)); moss(b, 2, (0.1, 0.6))
    for _, lay in walls(): tuft(b, lay, rng.uniform(0.2, 0.8), rng.uniform(0.0, 0.4), 0.12, "turf", 7, -0.01)
    return b
def coal(): return lode("coal", 0, "stone", size=1.4)
def ironore(): return lode("rawiron", 0, "stone", size=1.25)
def copperore(): return lode("copper", 0, "stone", "patina", 1.25)
def goldore(): return lode("gold", 0, "slate", size=1.2)
def slate(): b = layers("slate"); moss(b, 1, (0.2, 0.7)); return b
def layers(mat, ground="dark", many=10, uneven=0.35):
    b = Block(); core(b, ground, 0.08); beds(b, mat, many, uneven, 0.035, 0.008); return b
def basalt():
    """Six-sided columns, as lava leaves them when it cools slowly."""
    b = Block(); core(b, "violet", 0.09, 0.05); at = [np.array([(i + (j % 2) * 0.5 + 0.25) / 3, (j + 0.5) / 4]) for i in range(3) for j in range(4)]
    broken = lambda q, v: seed("column", q, v).uniform(0.1, 0.9)
    for q, c in enumerate(at):
        z0, z1 = broken(q, Now.v), 1 + broken(q, beside(Now.v, Now.many, (0, 0, 1))); bm = box((c[0] - 0.4, c[1] - 0.4, z0 + 0.004), (c[0] + 0.4, c[1] + 0.4, z1 - 0.004))
        for d in at:
            for x in (-1, 0, 1):
                for y in (-1, 0, 1):
                    e = d + (x, y); n = e - c; far = np.linalg.norm(n)
                    if 1e-6 < far < 0.55 and bm.faces: cut(bm, Vector((*((c + e) / 2 - n / far * 0.011), 0)), Vector((*n, 0)))
        tidy(bm); skin = rng.uniform(0, 0.022, 6) + 0.004; b.add(bm, "basalt", rng.uniform(0.28, 0.62), soft=0.012, wrap="all", skin=skin, tilt=rng.uniform(-0.01, 0.01, (6, 2)), about=(*c, (z0 + z1) / 2))
    return b
def heart():
    b = Block(); core(b, "heart", 0.1); stones(b, scatter(14, 0.36), "blood", 0.022, 0.03, 0.03, 4, (0.3, 0.6), sunk=lambda c: 0.03 if min(np.abs(c - 0.5)) < 0.12 else 0.0)
    for k, lay in sides():
        for t in range(5):
            a = t * 2 * math.pi / 5 + 0.3 * k; disc(b, lay, 0.5 + math.cos(a) * 0.17, 0.5 + math.sin(a) * 0.17, 0.09, -0.09, -0.02, "heart", rng.uniform(0.3, 0.6), 0.03, 5, a)
        disc(b, lay, 0.5, 0.5, 0.13, -0.09, 0.0, "heart", 0.7, 0.05, 6)
    return b
def bedrock():
    b = Block(); core(b, "dark", 0.09); stones(b, scatter(12, 0.37), "deeprock", 0.012, 0.018, 0.03, 6, (0.25, 0.6)); return b
def growth():
    b = Block(); core(b, "violet", 0.075); stones(b, scatter(18, 0.3), "flesh", 0.007, 0.055, 0.02, 4, (0.3, 0.62))
    for _, lay in sides():
        for _ in range(2): thread(b, lay, *rng.uniform(0.2, 0.8, 2), rng.uniform(0, 6.3), "amethyst", 0.02, 6, 0.1, -0.006)
        for _ in range(3): lump(b, lay, *rng.uniform(0.15, 0.85, 2), rng.uniform(0.022, 0.045), -0.03, 0.027, "spore", None, 6)
    return b
def sand(): return redsand("sand", "pebble")
def sandstone():
    b = layers("sandrock", "gap", 6, 0.45)
    for _, lay in walls(): tuft(b, lay, rng.uniform(0.15, 0.85), rng.uniform(0, 0.6), 0.13); [disc(b, lay, *rng.uniform(0.1, 0.9, 2), 0.022, -0.05, -0.004, "pebble", None, 0.014, 6, soft=0.005) for _ in range(3)]
    return b
def clay(mat="terra", ground="gap"):
    """Earth that has dried and cracked."""
    b = Block(); core(b, ground, 0.07); stones(b, scatter(17, 0.31), mat, 0.007, 0.016, 0.022, 2, (0.3, 0.66))
    for _, lay in walls(): tuft(b, lay, rng.uniform(0.15, 0.85), rng.uniform(0, 0.5), 0.1, "straw", 6, -0.008)
    return b
def paleclay(): return clay("pale", "mortar")
def snow():
    b = drift("snow", 0.026, 6, 2, 0.6, 0.014)
    for k, lay in sides():
        for _ in range(2 if k < 4 else 3): lump(b, lay, *rng.uniform(0, 1, 2), rng.uniform(0.13, 0.2), -0.03, 0.018, "snow", 0.62, 12, 0.7)
        for _ in range(14): disc(b, lay, *rng.uniform(0.03, 0.97, 2), rng.uniform(0.003, 0.007), -0.02, -0.001, "ice", 0.8, 0.002, 6, fine=True)
    return b
def ice():
    b = Block(); core(b, "ice", 0.05); stones(b, scatter(8, 0.44), "ice", 0.003, 0.012, 0.014, 5, (0.42, 0.68))
    for k, lay in sides():
        for _ in range(3): thread(b, lay, *rng.uniform(0.1, 0.9, 2), rng.uniform(0, 6.3), "snow", 0.012, 5, 0.12, -0.003)
        for _ in range(2 if k != 5 else 0): lump(b, lay, *rng.uniform(0.15, 0.85, 2), rng.uniform(0.05, 0.1), -0.03, 0.027, "snow", 0.6)
    return b
def mud():
    b = Block(); core(b, "mud", 0.05); stones(b, scatter(24, 0.27), "mud", 0.003, 0.05, 0.03, 3, (0.3, 0.6))
    for k, lay in sides():
        for _ in range(2): thread(b, lay, rng.uniform(0.2, 0.8), rng.uniform(0.3, 0.9), rng.uniform(-2.2, -0.9), "bark", 0.018, 5, 0.1, -0.008)
        if k < 5: tuft(b, lay, rng.uniform(0.2, 0.8), rng.uniform(0.0, 0.6), 0.13, "turf", 7, -0.01)
    for k, lay in walls(): disc(b, lay, rng.uniform(0.2, 0.8), rng.uniform(0.2, 0.8), 0.04, -0.06, -0.004, "stone", 0.45, 0.028, 7, soft=0.01)
    return b
def mossblock():
    b = drift("turf", 0.03, 6, 3, 0.2, 0.024)
    for k, lay in sides():
        for _ in range(3): lump(b, lay, *rng.uniform(0, 1, 2), rng.uniform(0.09, 0.16), -0.045, rng.uniform(0.026, 0.036), "turf", 0.28)
        wave = waves(lay.side, 5, "blades")
        for _ in range(2600):
            x, y = rng.uniform(0, 1, 2); w = rng.uniform(0, 6.28); l, n = rng.uniform(0.018, 0.034), 0.0065; h = -0.006 + 0.004 * wave(x, y); bm = bmesh.new()
            bm.faces.new([bm.verts.new(p) for p in ((x - n * math.sin(w), y + n * math.cos(w), h - 0.004), (x + n * math.sin(w), y - n * math.cos(w), h - 0.004), (x + l * math.cos(w), y + l * math.sin(w), h + 0.012))])
            on(b, lay, bm, "turf", rng.uniform(0.18, 0.8), fine=True)
        for _ in range(3): sprig(b, lay, *rng.uniform(0.15, 0.7, 2), rng.uniform(0.2, 2.9), 0.17, "turf", 0.055, 9, z=-0.004, stalk="turf")
        if k != 5:
            for _ in range(2):
                x, y = rng.uniform(0.12, 0.88, 2)
                for t in range(5): leaf(b, lay, x, y, t * 1.257, 0.032, 0.022, "cream", -0.002, 0.8)
                disc(b, lay, x, y, 0.009, -0.01, 0.0, "yarn", 0.7, n=6, fine=True)
    return b
def mycelium():
    b = Block(); core(b, "earth", 0.045); stones(b, scatter(40, 0.22), "mycel", 0.002, 0.03, 0.028, 2, (0.24, 0.5))
    for k, lay in sides():
        for _ in range(5): thread(b, lay, *rng.uniform(0.1, 0.9, 2), rng.uniform(0, 6.3), "cream", 0.011, 7, 0.09, -0.006, 0.6)
        for _ in range(3 if k != 5 else 0):
            x, y = rng.uniform(0.12, 0.88, 2); r = rng.uniform(0.028, 0.05); lump(b, lay, x, y, r, -0.035, 0.034, "flesh", 0.62, 7)
            for t in range(3): disc(b, lay, x + math.cos(t * 2.1) * r * 0.5, y + math.sin(t * 2.1) * r * 0.5, r * 0.17, -0.02, -0.0005, "spore", 0.7, r * 0.1, 6, fine=True)
    return b
def frostblock():
    b = lode("frost", 2, "ice")
    for k, lay in sides():
        if k != 5: lump(b, lay, *rng.uniform(0.15, 0.85, 2), 0.09, -0.04, 0.036, "snow", 0.6)
    return b
def magma():
    b = Block(); core(b, "ember", 0.075); stones(b, scatter(15, 0.33), "basalt", 0.027, 0.03, 0.03, 4, (0.12, 0.42))
    for k, lay in sides():
        for _ in range(3): lump(b, lay, *rng.uniform(0.1, 0.9, 2), rng.uniform(0.015, 0.035), -0.07, 0.03, "ember", 0.75, 6, fine=True)
    return b
def ashes():
    b = drift("ash", 0.022, 6, 3, 0.42, 0.016)
    for k, lay in sides():
        for _ in range(4): strip(b, lay, *rng.uniform(0.15, 0.7, 2), rng.uniform(0.07, 0.14), 0.035, rng.uniform(0, 3), -0.04, -0.003, "charbark", soft=0.006)
        for _ in range(4): disc(b, lay, *rng.uniform(0.1, 0.9, 2), rng.uniform(0.007, 0.014), -0.03, -0.004, "ember", 0.6, 0.004, 5, fine=True)
    return b
def mossstone():
    b = Block(); core(b, "earth", 0.075); rock(b); moss(b, 9, (0.1, 0.92), 4); [moss_on(b, lay, *rng.uniform(0.1, 0.9, 2), rng.uniform(0.09, 0.15), -0.022, thick=3) for k, lay in sides() for _ in range(3)]
    for _, lay in walls(): sprig(b, lay, rng.uniform(0.2, 0.8), rng.uniform(0.1, 0.5), math.pi / 2 + rng.normal(0, 0.5), 0.2, "turf", 0.06, 8, z=-0.004, stalk="turf")
    return b
def amethyst(): return lode("amethyst", 1, "basalt")

def birch():
    b = trunk("birchbark", "birch", (0.24, 0.38), (0, 2), 0.0, 0.016, 0.055)
    for _, lay in walls():
        for _ in range(9):
            x, y, l = rng.uniform(0.09, 0.85), rng.uniform(0.04, 0.96), rng.uniform(0.05, 0.2); slab(b, lay, x, y, min(x + l, 0.92), y + rng.uniform(0.008, 0.02), -0.03, -0.003, "gap", 0.35, fine=True)
        x, y = rng.uniform(0.2, 0.7), rng.uniform(0.2, 0.8)     # bark that peels off, and an eye where a branch was
        slab(b, lay, x, y, x + 0.16, y + 0.05, -0.02, -0.001, "birch", 0.55, soft=0.006); x, y = rng.uniform(0.25, 0.75), rng.uniform(0.2, 0.8)
        disc(b, lay, x, y, 0.05, -0.04, -0.006, "birchbark", 0.3, 0.036, 8); disc(b, lay, x, y, 0.026, -0.04, -0.003, "gap", 0.4, 0.016, 8, fine=True)
        tuft(b, lay, rng.uniform(0.2, 0.8), 0.0, 0.14, "turf", 8, -0.004)
    return b
def spruce():
    b = trunk("sprucebark", "spruce", (0.13, 0.2), (2, 4), 0.0, 0.035); moss(b, 3, (0.1, 0.6)); k = rng.integers(4); shelf(b, k, 0.6, 0.62, 0.09, "oak")
    for _, lay in walls():
        x, y = rng.uniform(0.25, 0.75), rng.uniform(0.3, 0.85); disc(b, lay, x, y, 0.055, -0.06, -0.004, "sprucebark", 0.35, 0.045, 7); disc(b, lay, x, y, 0.034, -0.02, -0.001, "spruce", 0.6, n=8, fine=True)
        x, y, w = rng.uniform(0.2, 0.7), rng.uniform(0.2, 0.7), rng.uniform(-0.3, 1.2)
        for t in range(26): u = 0.2 * t / 26; leaf(b, lay, x + math.cos(w) * u, y + math.sin(w) * u, w + (0.8 if t % 2 else -0.8), 0.055, 0.007, "needle", -0.004)
    return b
def cherry():
    b = trunk("cherrybark", "cherry", (0.26, 0.42), (2, 4), 0.0, 0.022, 0.055)
    for _, lay in walls():
        for _ in range(12): x, y = rng.uniform(0.04, 0.88), rng.uniform(0.04, 0.96); slab(b, lay, x, y, x + rng.uniform(0.03, 0.09), y + 0.012, -0.03, -0.001, "cherrybark", 0.85, fine=True)
        x, y, w = rng.uniform(0.12, 0.35), rng.uniform(0.25, 0.7), rng.uniform(-0.2, 0.8); strip(b, lay, x, y, 0.34, 0.016, w, -0.03, -0.006, "bark", 0.3)
        for t in (0.1, 0.21, 0.33):
            u, v = x + math.cos(w) * t, y + math.sin(w) * t + rng.uniform(-0.03, 0.03)
            for q in range(5): leaf(b, lay, u, v, q * 1.257 + t * 9, 0.047, 0.034, "petal", -0.002)
            disc(b, lay, u, v, 0.01, -0.01, 0.0, "yarn", 0.6, n=6, fine=True)
    return b
def stalk():
    b = trunk("stalkbark", "stalk", (0.08, 0.14), (0, 2), 0.03, 0.03)
    for _, lay in walls(): lump(b, lay, rng.uniform(0.2, 0.8), rng.uniform(0.15, 0.8), 0.05, -0.03, 0.028, "bluecap", 0.55); [disc(b, lay, *rng.uniform(0.1, 0.9, 2), 0.012, -0.02, -0.002, "spore", 0.6, 0.006, 6, fine=True) for _ in range(5)]
    moss(b, 1, (0.05, 0.3)); return b
def charwood():
    b = trunk("charbark", "char", (0.13, 0.22), (1, 4), 0.02, 0.04)
    b.parts[0].mat = "ember"       # it still smoulders below the bark
    for _, lay in walls():
        for _ in range(2): thread(b, lay, rng.uniform(0.15, 0.85), rng.uniform(0.05, 0.5), 1.57, "ember", 0.016, 6, 0.09, -0.004)
    return b
def cactus():
    b = Block(); core(b, "cactus", 0.1, 0.05)
    for k, lay in sides():
        if k > 3:
            lump(b, lay, 0.5, 0.5, 0.47, -0.05, 0.045, "cactus", 0.45, 12, 0.8)
            for t in range(12): a = t * math.pi / 6; strip(b, lay, 0.5, 0.5, 0.36, 0.022, a, -0.03, -0.002, "cactus", 0.7, 0.08, fine=True)
            if k == 4:
                for t in range(8): leaf(b, lay, 0.5, 0.5, t * math.pi / 4, 0.12, 0.05, "petal", -0.002, 0.25 + 0.3 * (t % 2))
                disc(b, lay, 0.5, 0.5, 0.03, -0.02, 0.0, "yarn", 0.7, 0.02, 8, fine=True)
            continue
        for i in range(4):
            x = (i + 0.5) / 4; tone = rng.uniform(0.38, 0.55); bm = bmesh.new()
            rows = [[bm.verts.new((x + u, y, z)) for u, z in ((-0.123, -0.1), (-0.07, -0.022), (0.0, -0.0), (0.07, -0.022), (0.123, -0.1))] for y in (0.0, 1.0)]
            for q in range(4): bm.faces.new((rows[0][q], rows[0][q + 1], rows[1][q + 1], rows[1][q]))
            bm.faces.new(rows[0][::-1]); bm.faces.new(rows[1]); on(b, lay, bm, "cactus", tone)
            for j in range(6):
                y = (j + 0.5) / 6 + rng.uniform(-0.02, 0.02); disc(b, lay, x, y, 0.013, -0.01, 0.0, "cream", 0.5, n=6, fine=True)
                for t in range(6): a = t * 1.05 + rng.uniform(0, 0.5); strip(b, lay, x, y, rng.uniform(0.035, 0.06), 0.005, a, -0.006, 0.0005, "cream", 0.75, fine=True)
        x, y = (rng.integers(4) + 0.5) / 4, rng.uniform(0.6, 0.85)
        for t in range(6): leaf(b, lay, x, y, t * math.pi / 3, 0.06, 0.03, "petal", 0.0, 0.3)
    return b
def cap(mat, spots):
    b = drift(mat, 0.012, 6, 2, 0.48, 0.018)
    for k, lay in sides():
        if k == 5:
            slab(b, lay, 0.0, 0.0, 1.0, 1.0, -0.03, -0.012, "cream", 0.2)
            for i in range(20): slab(b, lay, (i + 0.15) / 20, 0.0, (i + 0.72) / 20, 1.0, -0.012, -0.0005, "cream", rng.uniform(0.4, 0.7), fine=True)
            continue
        spot = []
        for _ in range(400):
            r = rng.uniform(0.045, 0.13); p = rng.uniform(r + 0.02, 0.98 - r, 2)
            if len(spot) < 6 and all(np.hypot(*(p - q)) > r + o + 0.05 for q, o in spot): spot.append((p, r))
        for p, r in spot: lump(b, lay, *p, r, -0.03, 0.03, spots, rng.uniform(0.5, 0.72), 9, 0.75)
    return b
def redcap(): return cap("redcap", "cream")
def bluecap(): return cap("bluecap", "spore")
def lightfruit():
    b = Block(); core(b, "turf", 0.06)
    for k, lay in sides():
        for i in range(4):
            c = 0.25 + 0.5 * (i % 2), 0.25 + 0.5 * (i // 2); lump(b, lay, *c, 0.24, -0.06, 0.056, "fruit", rng.uniform(0.2, 0.42), 8, 0.7)
        for t in (0, 1): thread(b, lay, 0.5 if t else 0.03, 0.03 if t else 0.5, 1.57 * t, "turf", 0.04, 9, 0.105, -0.006, 0.2)
        sprig(b, lay, *rng.uniform(0.3, 0.7, 2), rng.uniform(0, 6.3), 0.2, "turf", 0.075, 5, z=-0.004, stalk="turf")
    return b

def braces(b, lay, r=0.13, mat="iron"):
    """Iron on the corners of a side."""
    for x in (0, 1):
        for y in (0, 1):
            m, n = (lambda u: 1 - u if x else u), (lambda u: 1 - u if y else u)
            slab(b, lay, min(m(0.012), m(r * 1.7)), min(n(0.012), n(0.075)), max(m(0.012), m(r * 1.7)), max(n(0.012), n(0.075)), -0.03, 0.0, mat, 0.5); slab(b, lay, min(m(0.012), m(0.075)), min(n(0.075), n(r * 1.7)), max(m(0.012), m(0.075)), max(n(0.075), n(r * 1.7)), -0.03, 0.0, mat, 0.5)
            for u, v in ((0.045, 0.045), (r * 1.4, 0.045), (0.045, r * 1.4)): rivet(b, lay, m(u), n(v), 0.0 - 0.012, 0.018, "brass")
def ledge(b, wide, mat, tone=(0.36, 0.58), inset=0.012):
    """A frame of beams, each with the grain along it."""
    for axis in range(3):
        for p in (0, 1):
            for q in (0, 1):
                lo, hi = [inset] * 3, [1 - inset] * 3; o = [k for k in range(3) if k != axis]
                for k, s in zip(o, (p, q)): lo[k], hi[k] = (inset, wide) if s == 0 else (1 - wide, 1 - inset)
                if axis != 2: lo[axis], hi[axis] = wide * 0.98, 1 - wide * 0.98
                else: lo[2], hi[2] = 0.0, 1.0
                plank(b, lo, hi, axis, rng.uniform(*tone), 0.012, mat)
def field(b, lay, k, x0, y0, x1, y1, z0, z1, mat, rows, tone=None, upright=False, gap=0.004):
    """Boards side by side in a part of a side."""
    axis = 2 if upright and k < 4 else (1 if upright else 0) if k > 3 else k % 2
    for i in range(rows):
        t0, t1 = i / rows, (i + 1) / rows; far = rng.uniform(0, 50); off = Vector(rng.uniform(-0.2, 0.2, 3)); a = (x0 + (x1 - x0) * t0 + gap, y0, x0 + (x1 - x0) * t1 - gap, y1) if upright else (x0, y0 + (y1 - y0) * t0 + gap, x1, y0 + (y1 - y0) * t1 - gap)
        slab(b, lay, *a, z0, z1 - rng.uniform(0, 0.006), mat, rng.uniform(0.34, 0.6) if tone is None else tone, soft=0.008, place=lambda v: Vector((v[axis] + far, v[(axis + 1) % 3] - 0.5 + off[0], v[(axis + 2) % 3] - 0.5 + off[1])))
def support():
    b = Block(); core(b, "gap", 0.09); ledge(b, 0.17, "oak")
    for k, lay in sides():
        field(b, lay, k, 0.17, 0.17, 0.83, 0.83, -0.09, -0.055, "oak", 4, upright=k < 4)
        if k < 4:
            for way in (1, -1): strip(b, lay, 0.5, 0.5, 0.86, 0.1, way * math.pi / 4, -0.06, -0.03 + 0.012 * way, "oak", rng.uniform(0.5, 0.66), -0.43, soft=0.01)
            disc(b, lay, 0.5, 0.5, 0.045, -0.03, -0.004, "iron", 0.5, 0.03, 8)
        braces(b, lay, 0.12)
    moss(b, 1, (0.05, 0.2)); return b
def hearth():
    b = Block(); core(b, "ember", 0.12)
    for k, lay in sides():
        for i in range(4):          # hewn stones round the fire
            for (x0, y0, x1, y1) in ((i / 4, 0, (i + 1) / 4, 0.17), (i / 4, 0.83, (i + 1) / 4, 1)): tablet(b, lay, x0 + (0.005 if i else 0), y0, x1 - (0.005 if i < 3 else 0), y1, -0.12, -rng.uniform(0, 0.012), "ashlar", rng.uniform(0.25, 0.58), soft=0.012)
        for i in range(3):
            y0, y1 = 0.17 + i * 0.22, 0.39 + i * 0.22
            for x0, x1 in ((0, 0.18), (0.82, 1)): tablet(b, lay, x0, y0 + 0.005, x1, y1 - 0.005, -0.12, -rng.uniform(0, 0.012), "ashlar", rng.uniform(0.25, 0.58), soft=0.012)
        for _ in range(7): disc(b, lay, rng.uniform(0.26, 0.74), rng.uniform(0.24, 0.7 if k < 4 else 0.76), rng.uniform(0.05, 0.085), -0.12, rng.uniform(-0.085, -0.06), "coal" if rng.random() < 0.55 else "ember", 0.5, 0.035, 6)
        for i in range(4): x = 0.27 + i * 0.153; bar(b, lay, (x, 0.16, -0.04), (x, 0.84, -0.04), 0.017, "iron", n=6)
        for y in (0.3, 0.7): slab(b, lay, 0.17, y - 0.017, 0.83, y + 0.017, -0.05, -0.022, "iron", 0.45, soft=0.006)
    return b
def chest():
    b = Block(); core(b, "gap", 0.07); ledge(b, 0.1, "oak", (0.25, 0.42))
    for k, lay in sides():
        if k > 3: field(b, lay, k, 0.1, 0.1, 0.9, 0.9, -0.07, -0.022, "oak", 5)
        else:
            field(b, lay, k, 0.1, 0.1, 0.9, 0.62, -0.07, -0.028, "oak", 3); field(b, lay, k, 0.1, 0.66, 0.9, 0.9, -0.07, -0.018, "oak", 1, 0.6)
            slab(b, lay, 0.1, 0.622, 0.9, 0.658, -0.07, -0.05, "gap", 0.2); slab(b, lay, 0.012, 0.63, 0.1, 0.65, -0.03, -0.003, "gap", 0.2, fine=True); slab(b, lay, 0.9, 0.63, 0.988, 0.65, -0.03, -0.003, "gap", 0.2, fine=True)
        for x in (0.25, 0.75):
            slab(b, lay, x - 0.045, 0.012, x + 0.045, 0.988, -0.05, -0.004, "iron", 0.42, soft=0.008); [rivet(b, lay, x, y, -0.012, 0.02) for y in (0.06, 0.28, 0.5, 0.78, 0.94)]
        if k < 4:
            slab(b, lay, 0.4, 0.47, 0.6, 0.75, -0.04, -0.008, "brass", 0.5, soft=0.012); disc(b, lay, 0.5, 0.63, 0.04, -0.02, -0.002, "gold", 0.6, 0.03, 10); disc(b, lay, 0.5, 0.632, 0.014, -0.004, -0.001, "gap", 0.1, n=8, fine=True); slab(b, lay, 0.49, 0.57, 0.51, 0.625, -0.009, -0.0065, "gap", 0.1, fine=True)
        corners(b, lay, 0.05, -0.012, 0.028)
    return b
def groove(b, lay, points, mat="rune", wide=0.026, z=-0.03):
    for p, q in zip(points, points[1:]): slab(b, lay, min(p[0], q[0]) - wide / 2, min(p[1], q[1]) - wide / 2, max(p[0], q[0]) + wide / 2, max(p[1], q[1]) + wide / 2, z - 0.01, z, mat, 0.6, fine=True)
def vault():
    b = Block(); core(b, "hall", 0.045)
    for k, lay in sides():
        for x0, y0, x1, y1 in ((0, 0, 0.32, 0.46), (0.36, 0, 1, 0.2), (0.36, 0.24, 0.64, 0.76), (0.68, 0.24, 1, 0.62), (0, 0.5, 0.32, 1), (0.36, 0.8, 0.64, 1), (0.68, 0.66, 1, 1)): tablet(b, lay, x0, y0, x1, y1, -0.05, -rng.uniform(0.001, 0.014), "hall", rng.uniform(0.34, 0.6), soft=0.012)
        groove(b, lay, [(0.34, 0.02), (0.34, 0.98)], "violet", 0.022, -0.035); groove(b, lay, [(0.34, 0.22), (0.98, 0.22)], "violet", 0.022, -0.035); groove(b, lay, [(0.66, 0.22), (0.66, 0.98)], "violet", 0.022, -0.035)
        disc(b, lay, 0.5, 0.5, 0.075, -0.03, -0.002, "hall", 0.7, 0.06, 6); disc(b, lay, 0.5, 0.5, 0.035, -0.02, 0.0, "amethyst", 0.6, 0.02, 6)
    return b
def runestone():
    """Only a picture: a stone of the hall with a sign that shines."""
    b = Block(); core(b, "rune", 0.05)
    for k, lay in sides():
        for x0, y0, x1, y1 in ((0, 0, 0.485, 0.485), (0.515, 0, 1, 0.485), (0, 0.515, 0.485, 1), (0.515, 0.515, 1, 1)): tablet(b, lay, x0, y0, x1, y1, -0.05, -0.02, "hall", rng.uniform(0.36, 0.56), soft=0.012)
        ring(b, lay, 0.5, 0.5, 0.33, 0.37, -0.03, -0.014, "rune", 0.6, 20); ring(b, lay, 0.5, 0.5, 0.26, 0.42, -0.03, -0.017, "hall", 0.62, 20); disc(b, lay, 0.5, 0.5, 0.25, -0.03, -0.012, "hall", 0.5, n=20)
        for t in range(3): a = t * 2 * math.pi / 3 + 0.52; strip(b, lay, 0.5, 0.5, 0.2, 0.035, a, -0.02, -0.006, "rune", 0.6); strip(b, lay, 0.5 + math.cos(a) * 0.12, 0.5 + math.sin(a) * 0.12, 0.09, 0.028, a + 1.05, -0.02, -0.006, "rune", 0.6)
        disc(b, lay, 0.5, 0.5, 0.05, -0.02, -0.004, "rune", 0.7, 0.03, 8)
    return b
def carved():
    b = Block(); core(b, "rune", 0.055); frame(b, 0.085, "olden", 0.012, (0.4, 0.58))
    for k, lay in sides():
        # Squares of stone within each other, each open on another side, and light in the furrows between them.
        for n, (low, wide) in enumerate(((0.108, 0.1), (0.236, 0.1), (0.364, 0.09))):
            high = 1 - low; open_ = (n + k) % 4; q = 0.05
            for e in range(4):
                for a, c in (((low, 0.5 - q), (0.5 + q, high - wide - 0.004)) if e == open_ else ((low, high - wide - 0.004),)):
                    rect = [(a, low, c, low + wide), (high - wide, a, high, c), (1 - c, high - wide, 1 - a, high), (low, 1 - c, low + wide, 1 - a)][e]
                    slab(b, lay, *rect, -0.06, -0.012 - rng.uniform(0, 0.008), "olden", rng.uniform(0.38, 0.62), soft=0.01)
        corners(b, lay, 0.0425, -0.008, 0.02, "olden")
    moss(b, 2, (0.05, 0.4)); return b
def bookshelf():
    b = Block(); core(b, "gap", 0.16, 0.05)
    for z in (0, 1):
        for j in range(4): plank(b, (0.0, j / 4 + (0.003 if j else 0), z * 0.93), (1.0, (j + 1) / 4 - (0.003 if j < 3 else 0), z * 0.93 + 0.07), 0)
    for x in (0, 1):
        for y in (0, 1): plank(b, (x * 0.93, y * 0.93, 0.07), (x * 0.93 + 0.07, y * 0.93 + 0.07, 0.93), 2, 0.36)
    for _, lay in walls():
        slab(b, lay, 0.07, 0.475, 0.93, 0.525, -0.16, -0.008, "oak", 0.5, soft=0.008)
        for low, top in ((0.07, 0.475), (0.525, 0.93)):
            x = 0.078
            while x < 0.9:
                w = rng.uniform(0.045, 0.085)
                if x + w > 0.925: break
                h = low + (top - low) * rng.uniform(0.68, 0.93); mat = ["redcloth", "bluecloth", "greencloth", "ochre", "blood", "navy", "bark"][int(rng.integers(7))]; z = -rng.uniform(0.025, 0.05)
                if rng.random() < 0.09: lump(b, lay, x + w / 2, low + 0.05, 0.045, -0.09, 0.05, ["gem", "gold", "emerald"][int(rng.integers(3))], 0.5, 8); x += w + 0.03; continue
                slab(b, lay, x, low, x + w - 0.004, h, -0.16, z, mat, rng.uniform(0.35, 0.62), soft=0.005)
                for y in (0.18, 0.8): slab(b, lay, x - 0.001, low + (h - low) * y, x + w - 0.003, low + (h - low) * y + 0.012, z - 0.01, z + 0.002, "yarn", 0.6, fine=True)
                x += w
    return b
def crate():
    b = Block(); core(b, "gap", 0.07); ledge(b, 0.13, "spruce", (0.5, 0.7))
    for k, lay in sides():
        field(b, lay, k, 0.13, 0.13, 0.87, 0.87, -0.07, -0.045, "birch", 5, upright=k % 2 == 0)
        strip(b, lay, 0.5, 0.5, 0.92, 0.12, math.pi / 4 * (1 if k % 2 else -1), -0.05, -0.02, "spruce", 0.62, -0.46, soft=0.01); corners(b, lay, 0.07, -0.022, 0.022, "iron")
        for t in (-0.36, 0.36): u = t * 0.707; rivet(b, lay, 0.5 + u, 0.5 + u * (1 if k % 2 else -1), -0.021, 0.02, "iron")
    return b
def thatch():
    b = Block(); core(b, "thatch", 0.075)
    for k, lay in sides():
        n = 4
        for i in range(n):          # bundles that hang over one another
            y0, y1 = i / n, (i + 1) / n; m = 7
            for j in range(m):
                x0, x1 = j / m, (j + 1) / m; bm = box((x0 + 0.002, max(y0 - (0.03 if i else 0) - rng.uniform(0, 0.02) * (i > 0), 0), -0.09), (x1 - 0.002, y1, 0))
                deep = rng.uniform(0, 0.014)
                for v in bm.verts:
                    if v.co.z > -0.01: v.co.z = -0.012 - deep if v.co.y < y0 + 0.02 else -0.055
                far = rng.uniform(0, 9); axis = 2 if k < 4 else 1; on(b, lay, bm, "thatch", rng.uniform(0.32, 0.6), slant=True, soft=0.008, place=lambda v: Vector((v[axis] + far, v[(axis + 1) % 3] * 1.5, v[(axis + 2) % 3] * 1.5)))
            for _ in range(75):
                x, l = rng.uniform(0.01, 0.99), rng.uniform(0.12, 0.24); a = -math.pi / 2 + rng.normal(0, 0.09); y = min(y1 - 0.01, y0 + l); l = min(l, y - 0.004)
                bm = bmesh.new(); w = 0.0045; q = min(max(x + math.cos(a) * l, 0), 1); bm.faces.new([bm.verts.new(p) for p in ((x - w, y, -0.05), (x + w, y, -0.05), (q + w, y - l, -0.003), (q - w, y - l, -0.003))]); on(b, lay, bm, "thatch", rng.uniform(0.35, 0.85), fine=True)
        for y in (0.3, 0.8): slab(b, lay, 0.01, y - 0.012, 0.99, y + 0.012, -0.05, -0.006, "rope", 0.4, soft=0.005)
    return b
def masonry(mat, ground="mortar", rows=3, green=4, soft=0.016, tones=(0.3, 0.62), chips=2, gap=0.01):
    """Hewn stones of different width."""
    b = Block(); core(b, ground, 0.036); r = seed("masonry", Now.name)
    courses(b, [(z / rows, (z + 1) / rows, cuts(2, r, 0.36), cuts(2, r, 0.36)) for z in range(rows)], mat, gap, soft, tones, chips)
    if green: moss(b, green, (0.08, 0.9), green // 4)
    return b
def mossbricks():
    b = masonry("ashlar", green=7); [moss_on(b, lay, *rng.uniform(0.1, 0.9, 2), rng.uniform(0.08, 0.14), -0.022, thick=3) for k, lay in sides() for _ in range(2)]
    for _, lay in walls(): sprig(b, lay, rng.uniform(0.1, 0.5), rng.uniform(0.55, 0.95), rng.uniform(-1.4, -0.4), 0.4, "turf", 0.075, 10, z=-0.003, stalk="turf")
    return b
def darkbricks():
    b = masonry("darkash", "violet", 3, 0, 0.012); [moss_on(b, lay, *rng.uniform(0.1, 0.9, 2), 0.06, -0.02) for _, lay in walls()]; return b
def sandbricks():
    b = masonry("sandash", "sandrock", 3, 0, 0.02)
    for _, lay in walls(): tuft(b, lay, rng.uniform(0.15, 0.85), rng.integers(0, 3) / 3 + 0.01, 0.12, "straw", 8, -0.006)
    return b
def hewn():
    b = masonry("ashlar", "mortar", 2, 0, 0.022, (0.36, 0.64), 0, 0.009)
    for _, lay in walls():
        for _ in range(16): x, y = rng.uniform(0.06, 0.9), rng.uniform(0.06, 0.94); strip(b, lay, x, y, rng.uniform(0.03, 0.07), 0.006, 0.9 + rng.normal(0, 0.12), -0.03, -0.009, "ashlar", 0.2, fine=True)
    moss(b, 2, (0.05, 0.5)); return b
def shingles():
    b = Block(); core(b, "gap", 0.075)
    for k, lay in sides():
        n, m = 4, 4
        for i in range(n):
            y0, y1 = i / n, (i + 1) / n; shift = 0.5 if i % 2 else 0
            for j in range(m):
                x0, x1 = (j - shift) / m, (j + 1 - shift) / m; bm = box((x0 + 0.004, y0 + (0.004 if i else 0), -0.085), (x1 - 0.004, y1, 0)); deep = rng.uniform(0, 0.014)
                for v in bm.verts:
                    if v.co.z > -0.01: v.co.z = -0.004 - deep if v.co.y < y0 + 0.02 else -0.052
                on(b, lay, bm, "roof", rng.uniform(0.24, 0.66), slant=True, soft=0.01)
        moss_on(b, lay, rng.uniform(0.1, 0.9), rng.integers(0, 4) / 4 + 0.05, 0.075, -0.026)
    return b
def plaster():
    b = drift("plaster", 0.008, 5, 3, 0.58, 0.007)
    for k, lay in sides():
        for _ in range(5): lump(b, lay, *rng.uniform(0, 1, 2), rng.uniform(0.09, 0.18), -0.03, rng.uniform(0.024, 0.0275), "plaster", rng.uniform(0.45, 0.68), 9, 0.9)
        if k > 3: continue
        thread(b, lay, rng.uniform(0.2, 0.8), rng.uniform(0.6, 0.9), rng.uniform(-2.2, -0.9), "mortar", 0.006, 4, 0.08, 0.0002, 0.7)
        sprig(b, lay, rng.uniform(0.1, 0.9), 0.0, 1.57 + rng.normal(0, 0.3), rng.uniform(0.12, 0.3), "turf", 0.05, 8, z=0.0, stalk="turf")
    return b
def cloth(mat, yarn):
    """A woven rug on every side: a border, and diamonds between two rows of teeth."""
    b = Block(); core(b, mat, 0.03); b.add(box((0.014,) * 3, (0.986,) * 3), mat, 0.45)
    for k, lay in sides():
        y = [0.075, 0.925]
        for e in y: slab(b, lay, 0.0, e - 0.022, 1.0, e + 0.022, -0.02, -0.004, yarn, 0.55, fine=True)
        for i in range(4):
            x = (i + 0.5) / 4; strip(b, lay, x, 0.5, 0.125, 0.125, math.pi / 4, -0.02, -0.004, yarn, 0.5, -0.0625, fine=True); strip(b, lay, x, 0.5, 0.07, 0.07, math.pi / 4, -0.01, -0.001, mat, 0.7, -0.035, fine=True)
            for e, s in ((0.25, 1), (0.75, -1)):
                for w in (1, -1): strip(b, lay, x, e + s * 0.055, 0.17, 0.026, -s * w * 0.72 if w > 0 else math.pi + s * 0.72, -0.02, -0.005, yarn, 0.6, fine=True)
        for i in range(48): slab(b, lay, 0.0, (i + 0.1) / 48, 1.0, (i + 0.35) / 48, -0.016, -0.0125, mat, 0.2, fine=True)
        for i in range(1, 23): slab(b, lay, (i + 0.25) / 24, 0.004, (i + 0.6) / 24, 0.045, -0.016, -0.006, yarn, rng.uniform(0.4, 0.8), fine=True); slab(b, lay, (i + 0.25) / 24, 0.955, (i + 0.6) / 24, 0.996, -0.016, -0.006, yarn, rng.uniform(0.4, 0.8), fine=True)
    return b
def redrug(): return cloth("redcloth", "yarn")
def bluerug(): return cloth("bluecloth", "whitecloth")
def greenrug(): return cloth("greencloth", "yarn")
def whiterug(): return cloth("whitecloth", "redcloth")
def birchboards(): return boards("birch", 4, 2, "iron")
def spruceboards(): return boards("spruce", 4, 3, "iron")
def cherryboards(): return boards("cherry", 5, 2, "brass")
def charboards():
    b = boards("char", 4, 2, "steel"); [thread(b, lay, rng.uniform(0.1, 0.9), rng.uniform(0.1, 0.9), 0.0, "ember", 0.01, 3, 0.08, -0.012) for _, lay in walls()]; return b
def stalkboards(): return boards("stalk", 5, 2, None)
def glassbricks(mat):
    b = Block(); core(b, "steel", 0.05)
    for k, lay in sides():
        for i in range(4):
            for x0, x1 in ((0.0, 0.5), (0.5, 1.0)) if i % 2 else ((0.25, 0.75), (0.75, 1.25)): panel(b, lay, x0 + 0.01, i / 4 + 0.01, x1 - 0.01, (i + 1) / 4 - 0.01, -0.055, -rng.uniform(0.001, 0.008), mat, 0.03, rng.uniform(0.28, 0.6))
    return b
def crystalbricks(): return glassbricks("gem")
def amethystbricks(): return glassbricks("amethyst")
def plates(mat, trim, wear=None):
    b = Block(); core(b, "dark", 0.06); frame(b, 0.11, mat, 0.012, (0.45, 0.62))
    for k, lay in sides():
        for i in (0, 1):
            for j in (0, 1): panel(b, lay, 0.116 + i * 0.389, 0.116 + j * 0.389, 0.495 + i * 0.389, 0.495 + j * 0.389, -0.06, -0.018, mat, 0.045, rng.uniform(0.45, 0.68))
        disc(b, lay, 0.5, 0.5, 0.085, -0.05, -0.002, trim, 0.5, 0.06, 8); disc(b, lay, 0.5, 0.5, 0.04, -0.01, 0.002, mat, 0.7, 0.028, 8, fine=True)
        for t in (0.055, 0.35, 0.65, 0.945):
            for e in (0.055, 0.945): rivet(b, lay, t, e, 0, 0.019, trim); rivet(b, lay, e, t, 0, 0.019, trim)
        if wear: moss_on(b, lay, rng.uniform(0.1, 0.9), 0.06, 0.05, -0.02)
    return b
def copperplates(): return plates("copper", "patina", True)
def goldplates(): return plates("gold", "brass")

# ---- Leaves. The big ones are in the shape and stick out a little, so a crown has a ragged edge and stirs in the wind; the small ones are drawn on what lies below.
def kite(b, lay, k, x, y, way, long, wide, z0, z1, mat, tone, broad=0.42, fold=0.018, back=True, rib=None):
    """A leaf of two halves, folded along its middle, that rises from z0 to z1."""
    c, s = math.cos(way), math.sin(way); only = SIDE_OF[k]
    # In the shape they may stick out a little over the edges, in the pictures they lie on the next block as well.
    def at(u, v, up=0.0): return (x + c * u * long - s * v * wide, y + s * u * long + c * v * wide, z0 + (z1 - z0) * u + up)
    foot, tip, left, right = at(0, 0), at(1, 0), at(broad, 0.5, fold), at(broad, -0.5, fold)
    for h in ((foot, tip, left), (foot, right, tip)):
        for turned in ((False, True) if back else (False,)):
            bm = bmesh.new(); bm.faces.new([bm.verts.new(lay((min(max(p[0], -0.05), 1.05), min(max(p[1], -0.05), 1.05), p[2]))) for p in (h[::-1] if turned else h)]); b.add(bm, mat, 0, only=only, unseen=True, free=True)
        bm = bmesh.new(); bm.faces.new([bm.verts.new(p) for p in h]); on(b, lay, bm, mat, tone + rng.uniform(-0.05, 0.05), fine=True)
    if rib: 
        n = 0.035; bm = bmesh.new(); bm.faces.new([bm.verts.new(p) for p in (at(0.02, n, 0.004), at(0.02, -n, 0.004), at(0.9, 0, 0.004))]); on(b, lay, bm, rib, min(tone + 0.3, 0.95), fine=True)
        for t in (0.25, 0.42, 0.58):
            for w in (1, -1):
                bm = bmesh.new(); far = 0.36 * (1 - abs(t + 0.14 - broad) * 1.1); h = 0.003 + fold * far * 2; bm.faces.new([bm.verts.new(p) for p in (at(t, 0, 0.004), at(t + 0.035, 0, 0.004), at(t + 0.17, far * w, h + 0.002))]); on(b, lay, bm, rib, min(tone + 0.18, 0.9), fine=True)
def spots(n, k, edge=0.0):
    """Places over the whole side, a little uneven."""
    return [((i + 0.5 + rng.uniform(-0.38, 0.38)) / n, (j + 0.5 + rng.uniform(-0.38, 0.38)) / n) for i in range(n) for j in range(n)]
def fall(k, spread=0.65):
    """Leaves hang down on the walls and lie any way on top."""
    return -math.pi / 2 + rng.normal(0, spread) if k < 4 else rng.uniform(0, 2 * math.pi)
def litter(b, lay, k, mat, many, size, narrow=0.5, spread=0.7, z=-0.07):
    for _ in range(many): leaf(b, lay, *rng.uniform(0.0, 1.0, 2), fall(k, spread), size * rng.uniform(0.7, 1.3), size * narrow * rng.uniform(0.8, 1.2), mat, z + rng.uniform(0, 0.03), rng.uniform(0.05, 0.6))
def broadleaves(mat, shade, long, wide, n=4, twig="bark", extra=None, deep=0.085, small=None):
    b = Block(); core(b, shade, deep)
    for k, lay in sides():
        litter(b, lay, k, mat, 150, small or long * 0.42, 0.55, z=-deep)
        for _ in range(3): x, y = rng.uniform(0.15, 0.85, 2); strip(b, lay, x, y, rng.uniform(0.2, 0.4), 0.02, rng.uniform(0, 6.3), -deep - 0.01, -deep + 0.022, twig, 0.4, fine=True)
        for x, y in spots(n, k):
            way = fall(k); l = long * rng.uniform(0.8, 1.2); x -= math.cos(way) * l * 0.45; y -= math.sin(way) * l * 0.45
            kite(b, lay, k, x, y, way, l, wide * rng.uniform(0.85, 1.15), -deep + 0.01, rng.uniform(-0.012, 0.05), mat, rng.uniform(0.32, 0.68), rib=mat)
        if extra: extra(b, lay, k)
    return b
def acorns(b, lay, k):
    if k > 3 or rng.random() < 0.45: return
    x, y = rng.uniform(0.2, 0.8, 2)
    for d in (-0.035, 0.035):
        lump(b, lay, x + d, y - 0.03, 0.03, -0.05, 0.075, "yarn", 0.35, 6, 0.8, only=SIDE_OF[k]); lump(b, lay, x + d, y, 0.034, -0.045, 0.072, "bark", 0.5, 6, 0.8, fine=True)
def ladybird(b, lay, k):
    acorns(b, lay, k)
    if k > 4 or rng.random() < 0.75: return
    x, y = rng.uniform(0.25, 0.75, 2); lump(b, lay, x, y, 0.026, -0.03, 0.055, "red", 0.6, 7, 0.8, only=SIDE_OF[k]); disc(b, lay, x, y + 0.024, 0.012, 0, 0.022, "black", 0.2, n=6, fine=True)
    for u, v in ((-0.011, 0.004), (0.011, 0.004), (0, -0.012)): disc(b, lay, x + u, y + v, 0.0055, 0, 0.0275, "black", 0.1, n=6, fine=True)
def catkins(b, lay, k):
    if k > 3 or rng.random() < 0.4: return
    x, y = rng.uniform(0.2, 0.8), rng.uniform(0.4, 0.8)
    for d in (-0.03, 0.03): slab(b, lay, x + d - 0.012, y - 0.13, x + d + 0.012, y, -0.02, 0.018, "lichen", 0.4, only=SIDE_OF[k], soft=0.006)
def oakleaves(): return broadleaves("leaf", "greenshade", 0.36, 0.23, extra=ladybird)
def goldleaves(): return broadleaves("goldleaf", "goldshade", 0.3, 0.22, 4, "birchbark", catkins)
def hedge():
    """Clipped, so nothing sticks out far."""
    b = Block(); core(b, "greenshade", 0.06)
    for k, lay in sides():
        litter(b, lay, k, "leaf", 330, 0.085, 0.6, 1.2, -0.06)
        for x, y in spots(5, k): kite(b, lay, k, x, y, rng.uniform(0, 6.28), 0.17, 0.12, -0.04, rng.uniform(-0.01, 0.012), "leaf", rng.uniform(0.3, 0.7), back=False, fold=0.01, rib="leaf")
        for _ in range(4 if k < 5 else 0):
            x, y = rng.uniform(0.12, 0.88, 2); blossom(b, lay, k, x, y, 0.035, 0.008, "cream", False)
    return b
def blossom(b, lay, k, x, y, r, z, mat="petal", shape=True):
    """A flower with five petals."""
    a, tone = rng.uniform(0, 6.28), rng.uniform(0.45, 0.75)
    for t in range(5):
        if shape: kite(b, lay, k, x, y, a + t * 1.2566, r, r * 0.8, z - 0.012, z + 0.008, mat, tone, 0.62, 0.006, False)
        else: leaf(b, lay, x, y, a + t * 1.2566, r, r * 0.8, mat, z, tone)
    disc(b, lay, x, y, r * 0.2, z - 0.01, z + 0.012, "yarn", 0.7, r * 0.14, 6, fine=True)
def blossoms():
    b = Block(); core(b, "petalshade", 0.085)
    for k, lay in sides():
        litter(b, lay, k, "petal", 170, 0.09, 0.8, 2, -0.085); litter(b, lay, k, "leaf", 14, 0.12, 0.45, 2, -0.06)
        for _ in range(2): x, y = rng.uniform(0.15, 0.85, 2); strip(b, lay, x, y, rng.uniform(0.2, 0.4), 0.02, rng.uniform(0, 6.3), -0.09, -0.05, "cherrybark", 0.4, fine=True)
        for _ in range(7): blossom(b, lay, k, *rng.uniform(0.08, 0.92, 2), rng.uniform(0.05, 0.065), -0.04, shape=False)
        for x, y in spots(3, k): blossom(b, lay, k, x, y, rng.uniform(0.13, 0.17), rng.uniform(-0.01, 0.035))
        for x, y in spots(2, k): kite(b, lay, k, x, y, fall(k, 1), 0.22, 0.1, -0.06, 0.02, "leaf", rng.uniform(0.4, 0.7), rib="leaf")
    return b
def mapleleaves():
    b = Block(); core(b, "redshade", 0.085)
    for k, lay in sides():
        for _ in range(70): leaf(b, lay, *rng.uniform(0, 1, 2), fall(k), rng.uniform(0.13, 0.2), rng.uniform(0.09, 0.13), "redleaf", rng.uniform(-0.085, -0.05), rng.uniform(0.05, 0.6), True)
        for x, y in spots(3, k) + spots(2, k):
            way = fall(k); l = rng.uniform(0.27, 0.35); x -= math.cos(way) * l * 0.4; y -= math.sin(way) * l * 0.4; top, tone = rng.uniform(-0.005, 0.05), rng.uniform(0.28, 0.7)
            for turn_, size, out in ((-0.95, 0.72, 0), (0.95, 0.72, 0), (0, 1, 0.004)): kite(b, lay, k, x, y, way + turn_, l * size, l * 0.42 * size + 0.02, -0.07 + out, top * (0.8 if turn_ else 1) + out, "redleaf", tone, 0.55, 0.012, turn_ == 0, "redleaf")
        if k < 4 and rng.random() < 0.5:        # winged seeds
            x, y = rng.uniform(0.2, 0.8, 2); [kite(b, lay, k, x, y, a, 0.12, 0.05, 0.0, 0.035, "straw", 0.6, 0.65, 0.004, False) for a in (-2.3, -0.84)]
    return b
def spray(b, lay, k, x, y, way, long, wide, z0, z1, mat, tone, pairs, lean, thin, stalk):
    """A twig with needles or leaflets on both sides; what they lie on is a kite."""
    kite(b, lay, k, x, y, way, long, wide, z0, z1, mat, tone - 0.25, 0.4, 0.01)
    c, s = math.cos(way), math.sin(way)
    def at(u, v, up): return (x + c * u - s * v, y + s * u + c * v, z0 + (z1 - z0) * min(u / long, 1) + up)
    bm = bmesh.new(); bm.faces.new([bm.verts.new(p) for p in (at(0, 0.008, 0.012), at(0, -0.008, 0.012), at(long, 0, 0.012))]); on(b, lay, bm, stalk, 0.5, fine=True)
    for i in range(pairs):
        u = long * (i + 0.3) / pairs; reach = wide * 0.62 * (0.5 + 1.2 * (i / pairs) if i < pairs * 0.4 else 1.25 - 0.95 * i / pairs)
        for w in (1, -1):
            e = (u + reach * lean, reach * w); n = thin; bm = bmesh.new(); m = ((u + e[0]) / 2, e[1] / 2)
            bm.faces.new([bm.verts.new(p) for p in (at(u, 0, 0.012), at(m[0] - n, m[1], 0.02), at(*e, 0.018), at(m[0] + n, m[1], 0.022))]); on(b, lay, bm, mat, tone + rng.uniform(-0.12, 0.2), fine=True)
def needles():
    b = Block(); core(b, "needleshade", 0.085)
    for k, lay in sides():
        for _ in range(900):
            x, y = rng.uniform(0, 1, 2); a = fall(k, 0.8); l = rng.uniform(0.04, 0.08); bm = bmesh.new(); z = rng.uniform(-0.085, -0.055); n = 0.005
            bm.faces.new([bm.verts.new(p) for p in ((x - n * math.sin(a), y + n * math.cos(a), z), (x + n * math.sin(a), y - n * math.cos(a), z), (x + l * math.cos(a), y + l * math.sin(a), z + 0.01))]); on(b, lay, bm, "needle", rng.uniform(0.1, 0.6), fine=True)
        for x, y in spots(3, k) + spots(2, k):
            way = fall(k, 0.5); l = rng.uniform(0.36, 0.5); spray(b, lay, k, x - math.cos(way) * l * 0.5, y - math.sin(way) * l * 0.5, way, l, 0.2, -0.07, rng.uniform(-0.01, 0.045), "needle", rng.uniform(0.38, 0.62), 22, 0.7, 0.006, "sprucebark")
        if k < 4 and rng.random() < 0.5:        # a cone
            x, y = rng.uniform(0.2, 0.8), rng.uniform(0.3, 0.8)
            for i, r in enumerate((0.03, 0.042, 0.044, 0.036, 0.022)): lump(b, lay, x, y - i * 0.03, r, -0.02, 0.05 + 0.006 * (i in (1, 2)), "oak", 0.3 + 0.08 * (i % 2), 6, 0.7, only=SIDE_OF[k], fine=i % 2 == 1)
    return b
def acacialeaves():
    b = Block(); core(b, "greenshade", 0.085)
    for k, lay in sides():
        litter(b, lay, k, "acacialeaf", 420, 0.055, 0.5, 1, -0.085)
        for x, y in spots(3, k) + spots(2, k):
            way = fall(k, 0.8); l = rng.uniform(0.34, 0.46); spray(b, lay, k, x - math.cos(way) * l * 0.5, y - math.sin(way) * l * 0.5, way, l, 0.2, -0.07, rng.uniform(-0.01, 0.045), "acacialeaf", rng.uniform(0.4, 0.65), 12, 0.25, 0.012, "acaciabark")
        for _ in range(rng.integers(0, 3) if k != 5 else 0):       # yellow flowers like balls of down
            x, y = rng.uniform(0.15, 0.85, 2); lump(b, lay, x, y, 0.045, -0.03, 0.075, "goldleaf", 0.55, 7, 0.75, only=SIDE_OF[k])
            for _ in range(26): a, q = rng.uniform(0, 6.28), rng.uniform(0, 0.045); disc(b, lay, x + math.cos(a) * q, y + math.sin(a) * q, 0.004, 0, 0.05 - q * 0.5, "yarn", rng.uniform(0.5, 0.9), n=5, fine=True)
    return b
def palmleaves():
    b = Block(); core(b, "greenshade", 0.085)
    for k, lay in sides():
        litter(b, lay, k, "palmleaf", 110, 0.3, 0.13, 0.4, -0.085)
        for i in range(13):
            way = fall(k, 0.3) if k < 4 else 0.6 + rng.normal(0, 0.35) + math.pi * (i % 2); l = rng.uniform(0.5, 0.75); x, y = (i + rng.uniform(0.2, 0.8)) / 13, rng.uniform(0.25, 0.8)
            if k > 3: x, y = y, x
            kite(b, lay, k, x - math.cos(way) * l * 0.5, y - math.sin(way) * l * 0.5, way, l, rng.uniform(0.085, 0.12), -0.07, rng.uniform(-0.01, 0.045), "palmleaf", rng.uniform(0.32, 0.7), 0.3, 0.018, rib="palmleaf")
        if k < 4 and rng.random() < 0.35:       # dates
            x, y = rng.uniform(0.2, 0.8), rng.uniform(0.4, 0.8)
            for u, v in ((-0.035, 0), (0.035, 0.005), (0, -0.045), (-0.03, -0.08), (0.035, -0.085)): lump(b, lay, x + u, y + v, 0.026, -0.02, 0.06, "acacia", rng.uniform(0.25, 0.45), 6, 0.75, only=SIDE_OF[k])
    return b
LEAVES = dict(leaves=oakleaves, hedge=hedge, goldleaves=goldleaves, needles=needles, blossom=blossoms, mapleleaves=mapleleaves, acacialeaves=acacialeaves, palmleaves=palmleaves)

FIRSTS = dict(gravel=gravel, rubble=rubble, coal=coal, ironore=ironore, copperore=copperore, goldore=goldore, slate=slate, basalt=basalt, heart=heart, bedrock=bedrock, growth=growth, sand=sand, sandstone=sandstone, clay=clay, paleclay=paleclay,
              snow=snow, ice=ice, mud=mud, mossblock=mossblock, mycelium=mycelium, frostblock=frostblock, magma=magma, ashes=ashes, mossstone=mossstone, amethyst=amethyst, birch=birch, spruce=spruce, cherry=cherry, stalk=stalk, charwood=charwood,
              cactus=cactus, redcap=redcap, bluecap=bluecap, lightfruit=lightfruit, support=support, hearth=hearth, chest=chest, vault=vault, runestone=runestone, carved=carved, bookshelf=bookshelf, crate=crate, thatch=thatch, mossbricks=mossbricks, darkbricks=darkbricks,
              sandbricks=sandbricks, hewn=hewn, shingles=shingles, plaster=plaster, redrug=redrug, bluerug=bluerug, greenrug=greenrug, whiterug=whiterug, birchboards=birchboards, spruceboards=spruceboards, cherryboards=cherryboards,
              charboards=charboards, stalkboards=stalkboards, crystalbricks=crystalbricks, amethystbricks=amethystbricks, copperplates=copperplates, goldplates=goldplates)

NATURE = dict(maple=maple, acacia=acacia, palm=palm, redwood=redwood, bamboo=bamboo, granite=granite, marble=marble, redsandstone=redsandstone, obsidian=obsidian, jade=jade, redsand=redsand, silverore=silverore, rubyore=rubyore, emeraldore=emeraldore)
MADE = dict(mapleboards=mapleboards, acaciaboards=acaciaboards, palmboards=palmboards, redwoodboards=redwoodboards, bambooboards=bambooboards, granitebricks=granitebricks, marblebricks=marblebricks,
            redsandbricks=redsandbricks, obsidianbricks=obsidianbricks, jadebricks=jadebricks, silverplates=silverplates, rubybricks=rubybricks, emeraldbricks=emeraldbricks)

WORKS = dict(redbricks=redbricks, gears=gears, pipes=pipes, gauges=gauges, steellamp=steellamp, tiles=tiles, mosaic=mosaic, boiler=boiler, fan=fan, grate=grate, rustplates=rustplates, stripes=stripes, engine=engine, patina=patina, coils=coils)
BLOCKS = dict(stone=stone, bricks=bricks, planks=planks, timber=timber, iron=iron, lamp=lamp, ore=ore, grass=grass, dirt=dirt, **WORKS, **NATURE, **MADE, **FIRSTS, **LEAVES)

def samples():
    meshes = {}
    for n, f in BLOCKS.items():
        if ONLY and n not in ONLY and "pile" not in ONLY: continue
        all_ = make(n, dict((g[0], g[3]) for g in GAME).get(n, 1)); b = all_[0]; meshes[n] = b.build(n, all_); print("TRIANGLES", n, b.count, "near", sum(len(q) - 2 for q in b.rough))

    # ---- Light and camera
    w = bpy.data.worlds.new("w"); scene.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.42, 0.52, 0.68, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.75
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 3.6; sun.data.angle = 0.03; sun.data.color = (1, 0.93, 0.82); sun.rotation_euler = (math.radians(42), math.radians(8), math.radians(-28)); scene.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scene.collection.objects.link(cam); scene.camera = cam
    scene.render.engine = "CYCLES"; scene.cycles.samples = 24; scene.cycles.use_denoising = True; scene.cycles.max_bounces = 4
    scene.view_settings.view_transform = "Standard"; scene.render.film_transparent = True
    def look(at, away, lens=70):
        d = Vector((0.72, -1, 0.66)).normalized(); cam.location = Vector(at) + d * away; cam.data.lens = lens
        cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    def shot(path, w_, h_):
        scene.render.resolution_x, scene.render.resolution_y = w_, h_; scene.render.filepath = path; bpy.ops.render.render(write_still=True)
    def put(n, p, turns=0):
        o = bpy.data.objects.new(n, meshes[n]); scene.collection.objects.link(o)
        o.rotation_euler = (0, 0, turns * math.pi / 2); c = [(0, 0), (1, 0), (1, 1), (0, 1)][turns % 4]
        o.location = (p[0] + c[0], p[1] + c[1], p[2]); return o
    if sys.argv[1] == "--icons":
        # As in icons.py.
        from PIL import Image
        sheet = Image.open(f"{OUT}/Textures/items.png").convert("RGBA"); cam.data.type = "ORTHO"; cam.data.ortho_scale = 1.72; scene.cycles.samples = 64
        d = Vector((-0.566, -0.566, 0.62)).normalized(); cam.location = Vector((0.5, 0.5, 0.5)) + d * 9; cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
        sun.data.angle = 0.1; sun.rotation_euler = (math.radians(38), math.radians(8), math.radians(20))
        for n, block, stuff, _ in GAME:
            # The crystal in the bag is a shard, not the ore.
            # Works have no place on this sheet: the game draws their pictures itself.
            if n not in meshes or stuff or block > 181 or n in WORKS or n in NATURE or n in ("ore", "coal", "ironore", "bedrock", "mycelium", "magma", "ashes", "mud", "cactus", "redcap", "bluecap", "lightfruit", "crate"): continue
            o = put(n, (0, 0, 0)); path = f"{bpy.app.tempdir}icon.png"; shot(path, 160, 160); bpy.data.objects.remove(o)
            sheet.paste(Image.open(path).convert("RGBA"), (block % 12 * 160, block // 12 * 160))
        sheet.save(f"{OUT}/Textures/items.png", optimize=True); return
    for n in meshes:
        if ONLY and n not in ONLY: continue
        o = put(n, (0, 0, 0)); look((0.5, 0.5, 0.47), 4.6); shot(f"{OUT}/{n}.png", 560, 560); bpy.data.objects.remove(o)
    if not ONLY or "pile" in ONLY:
        rows = [(x, y, 0, "grass") for x in range(-1, 7) for y in range(-3, 4) if y < 1] 
        rows += [(x, 1, 0, "stone") for x in range(-1, 7)]
        rows += [(0, 1, z, "timber") for z in (1, 2, 3)] + [(5, 1, z, "timber") for z in (1, 2, 3)]
        rows += [(x, 1, z, "stone" if z == 1 else "bricks") for x in (1, 2, 3, 4) for z in (1, 2, 3) if not (x == 3 and z == 2)]
        rows += [(x, 1, 4, "planks") for x in range(0, 6)] + [(3, 1, 2, "lamp")]
        rows += [(6, 0, 1, "ore"), (6, 1, 1, "ore"), (6, 1, 2, "iron"), (-1, 1, 1, "ore"), (-1, 0, 1, "stone"), (6, -1, 1, "stone"), (0, -1, 1, "planks"), (0, -1, 2, "iron")]
        for x, y, z, n in rows: put(n, (x, y, z), int(rng.integers(4)) if n not in ("planks", "bricks") else 0)
        look((2.9, 0.3, 2.0), 11.5, 50); shot(f"{OUT}/pile.png", 1200, 800)

# ---- For the game

# Name, number of the block and of its stuff in the game, how many different ones there are.
GAME = [("stone", 3, 0, 4), ("grass", 1, 0, 3), ("dirt", 2, 0, 3), ("ore", 10, 0, 4), ("bricks", 80, 0, 2), ("planks", 29, 0, 2), ("timber", 6, 0, 2), ("iron", 0, 21, 2), ("lamp", 83, 0, 1),
        ("redbricks", 182, 0, 2), ("gears", 183, 0, 2), ("pipes", 184, 0, 2), ("gauges", 185, 0, 2), ("steellamp", 186, 0, 1), ("tiles", 187, 0, 2), ("mosaic", 188, 0, 2), ("boiler", 189, 0, 1),
        ("fan", 190, 0, 1), ("grate", 191, 0, 1), ("rustplates", 221, 0, 2), ("stripes", 222, 0, 1), ("engine", 223, 0, 1), ("patina", 224, 0, 2), ("coils", 225, 0, 1),
        ("maple", 226, 0, 2), ("acacia", 227, 0, 2), ("palm", 228, 0, 2), ("redwood", 229, 0, 2), ("bamboo", 230, 0, 2), ("granite", 231, 0, 2), ("marble", 232, 0, 2), ("redsandstone", 233, 0, 2), ("obsidian", 234, 0, 2), ("jade", 235, 0, 2),
        ("redsand", 236, 0, 2), ("silverore", 237, 0, 4), ("rubyore", 238, 0, 2), ("emeraldore", 239, 0, 4),
        ("mapleboards", 0, 29, 2), ("acaciaboards", 0, 30, 2), ("palmboards", 0, 31, 2), ("redwoodboards", 0, 32, 2), ("bambooboards", 0, 33, 1), ("granitebricks", 0, 34, 2), ("marblebricks", 0, 35, 1), ("redsandbricks", 0, 36, 2),
        ("obsidianbricks", 0, 37, 1), ("jadebricks", 0, 38, 1), ("silverplates", 0, 39, 1), ("rubybricks", 0, 40, 1), ("emeraldbricks", 0, 41, 1),
        ("gravel", 4, 0, 2), ("rubble", 5, 0, 2), ("coal", 7, 0, 4), ("ironore", 8, 0, 4), ("copperore", 92, 0, 4), ("goldore", 93, 0, 2), ("slate", 9, 0, 2), ("basalt", 11, 0, 2), ("heart", 12, 0, 1), ("bedrock", 13, 0, 2), ("growth", 30, 0, 2),
        ("sand", 45, 0, 2), ("sandstone", 46, 0, 2), ("clay", 47, 0, 2), ("paleclay", 48, 0, 2), ("snow", 49, 0, 2), ("ice", 50, 0, 2), ("mud", 51, 0, 2), ("mossblock", 52, 0, 2), ("mycelium", 60, 0, 2), ("frostblock", 68, 0, 2), ("magma", 69, 0, 2),
        ("ashes", 70, 0, 2), ("mossstone", 73, 0, 4), ("amethyst", 67, 0, 2), ("birch", 53, 0, 2), ("spruce", 54, 0, 2), ("cherry", 55, 0, 2), ("stalk", 66, 0, 2), ("charwood", 71, 0, 2), ("cactus", 59, 0, 1), ("redcap", 64, 0, 2), ("bluecap", 65, 0, 2),
        ("lightfruit", 72, 0, 1), ("support", 14, 0, 1), ("hearth", 16, 0, 1), ("chest", 18, 0, 1), ("vault", 19, 0, 1), ("carved", 84, 0, 1), ("bookshelf", 85, 0, 2), ("crate", 86, 0, 1), ("thatch", 87, 0, 1), ("mossbricks", 81, 0, 2),
        ("darkbricks", 88, 0, 2), ("sandbricks", 89, 0, 2), ("shingles", 82, 0, 2), ("plaster", 90, 0, 2), ("redrug", 91, 0, 1), ("birchboards", 0, 2, 2), ("spruceboards", 0, 3, 2), ("cherryboards", 0, 4, 2), ("charboards", 0, 5, 2), ("stalkboards", 0, 6, 2),
        ("hewn", 0, 7, 2), ("crystalbricks", 0, 17, 2), ("amethystbricks", 0, 18, 2), ("copperplates", 0, 22, 1), ("goldplates", 0, 23, 1), ("bluerug", 0, 25, 1), ("greenrug", 0, 26, 1), ("whiterug", 0, 27, 1),
        ("leaves", 17, 0, 3), ("hedge", 0, 28, 2), ("goldleaves", 56, 0, 2), ("needles", 57, 0, 2), ("blossom", 58, 0, 2), ("mapleleaves", 246, 0, 2), ("acacialeaves", 247, 0, 2), ("palmleaves", 248, 0, 2)]
# Tiles of the atlas for what shapes are made of, and whether four different blocks lie on it, see Stuffs.cs and WorldView.Crafted.
OLD = dict(planks=(29, 1), birchboards=(94, 1), spruceboards=(95, 1), cherryboards=(96, 1), charboards=(97, 1), stalkboards=(98, 1), iron=(99, 1), copperplates=(100, 1), goldplates=(101, 1), crystalbricks=(102, 1), amethystbricks=(103, 1),
           redrug=(91, 1), bluerug=(104, 1), greenrug=(105, 1), whiterug=(106, 1), hewn=(107, 4), bricks=(80, 4), mossbricks=(81, 4), darkbricks=(88, 4), sandbricks=(89, 4), shingles=(82, 4), basalt=(11, 4), clay=(47, 4), plaster=(90, 4), thatch=(87, 4), ice=(50, 4), vault=(19, 1), runestone=(62, 1), hedge=(17, 4))
CELL, PAD, ACROSS, DEEP = 256, 32, 8, 0.12
QUICK = bool(os.environ.get("QUICK"))      # only two sides, small and rough, to look at
if QUICK: CELL, PAD = 128, 16
# The tile of the first of these stuffs, see Stuffs.cs.
FIRST = 109
WHOLE = GAME
if os.environ.get("NAMES"): GAME = [g for g in GAME if g[0] in os.environ["NAMES"].split(",")]        # only to look at, one kind after another
if TILES: CELL, PAD, GAME = 512, 64, [(n, b, stuff, 1) for n, b, stuff, _ in GAME if stuff >= 29] + [("bamboo", 230, 0, 1)] + [(n, 0, 0, 2 if many == 4 else 1) for n, (_, many) in OLD.items()]

def groups(b):
    """The triangles that can be seen, by the sides they are seen from, the best one first."""
    from mathutils.bvhtree import BVHTree
    faces_ = list(b.rough); i = b.inset
    lo, hi = (i[1], i[5], i[3]), (1 - i[0], 1 - i[4], 1 - i[2])
    points = [Vector((lo[0] if k & 1 else hi[0], lo[1] if k & 2 else hi[1], lo[2] if k & 4 else hi[2])) for k in range(8)]
    walls = [(0, 2, 6, 4), (1, 3, 7, 5), (0, 1, 5, 4), (2, 3, 7, 6), (0, 1, 3, 2), (4, 5, 7, 6)]
    verts, polys = [], []
    for f in [[points[k] for k in w] for w in walls] + faces_: polys.append(range(len(verts), len(verts) + len(f))); verts += [Vector(p) for p in f]
    tree = BVHTree.FromPolygons(verts, polys)
    found = {}
    for f, only, near in zip(faces_, b.only, b.weld):
        p = [Vector(q) for q in f]
        n = sum(((p[k] - p[0]).cross(p[k + 1] - p[0]) for k in range(1, len(p) - 1)), Vector())
        if n.length < 1e-6: continue
        n.normalize(); middle = sum(p, Vector()) / len(p)
        spots = [middle] + [middle.lerp(q, 0.88) for q in p] + [(p[k] + p[k - 1]) / 2 * 0.9 + middle * 0.1 for k in range(len(p))]
        sides = []
        for s, (out, _, _) in enumerate(SIDES):
            out = Vector(out); facing = n.dot(out)
            if facing < -0.02: continue
            for q in spots:
                if (q - Vector((0.5,) * 3)).dot(out) < 0.5 - 0.13: continue
                ways = [out + n * k for k in (0.15, 0.6, 1.8)] + [out * 0.6 + n * 0.3 + Vector(rng.normal(0, 0.4, 3)) for _ in range(5)]
                if any(w.dot(n) > 0.01 and w.dot(out) > 0.05 and tree.ray_cast(q + n * 0.0015, w.normalized())[0] is None for w in ways):
                    sides.append((facing, s)); break
        # What closes a part towards the next block is seen from there or not at all.
        ends = [s for s, (out, _, _) in enumerate(SIDES) if n.dot(Vector(out)) > 0.97 and all((q - Vector((0.5,) * 3)).dot(Vector(out)) > 0.5 - near for q in p)] if near else []
        if ends: sides = [q for q in sides if q[1] == ends[0]]
        if only is not None: sides = [(1, only)]
        if not sides: continue
        key = tuple(s for _, s in sorted(sides, reverse=True))
        vs, ts, known = found.setdefault(key, ([], [], {}))
        at = []
        for q in p:
            # Which edges of the block it is pulled to when the block goes on there: one bit for each side.
            pulled = sum(1 << s for s, (out, _, _) in enumerate(SIDES) if near and abs((q - Vector((0.5,) * 3)).dot(Vector(out)) - 0.5) < near)
            k = (*(round(c, 4) for c in q), pulled)
            if k not in known: known[k] = len(vs); vs.append(k)
            at.append(known[k])
        ts += [(at[0], at[k], at[k + 1]) for k in range(1, len(at) - 1)]
    return found

def bake():
    import time; begun = time.time()
    import struct
    from pathlib import Path
    from PIL import Image
    from scipy import ndimage
    out = Path(OUT) / "Textures"
    data, objects, cell = bytearray(struct.pack("<i", len(GAME))), [], 0
    only_side = None if TILES or len(sys.argv) < 3 else int(sys.argv[2]); seen = 4 if TILES else only_side; axis_ = None if seen is None else [k for k in range(3) if SIDES[seen][0][k]][0]
    since, until, kept, last, on = os.environ.get("SINCE"), os.environ.get("UNTIL"), 0, 1 << 30, not os.environ.get("SINCE")
    place = 0; mine_ = range(int(sys.argv[4]), int(sys.argv[5])) if only_side is not None else range(1 << 30)     # which of all it has to draw
    for name, block, stuff, many in GAME:
        if name == since: kept, on = cell // 6, True
        if name == until: last, on = cell // 6, False
        drawn = range(place, place + many) if on else range(0); place += len(drawn)
        if only_side is not None and not set(drawn) & set(mine_): cell += many * 6; continue
        all_ = make(name, many)
        data += struct.pack("<HBBi6f", block, stuff, many, cell, *all_[0].inset)
        for v, b in enumerate(all_):
            if axis_ is None:           # The shapes are put together once, the pictures by a process for each side.
                found = groups(b); data += struct.pack("<H", len(found)); per = [0] * 6
                for key, (vs, ts, _) in found.items():
                    data += struct.pack("<B6B", len(key), *(list(key) + [0] * (6 - len(key)))) + struct.pack("<HH", len(vs), len(ts))
                    # Up is y in the game. That mirrors the shape, so the corners go round the other way, which is what Unity wants anyway.
                    for x, y, z, pulled in vs: data += struct.pack("<3fB", x, z, y, pulled)
                    for t in ts: data += struct.pack("<3H", *t)
                    for s in key: per[s] += len(ts)
                print("SHAPE", name, v, per, len(found), flush=True); o = bpy.data.objects.new(f"{name}{v}", None)
            elif only_side is not None and drawn[v] not in mine_: continue
            else: o = bpy.data.objects.new(f"{name}{v}", b.build(f"{name}{v}", all_, axis_) if on else None)
            if on: scene.collection.objects.link(o); objects.append(o)      # the rest would only stand in the way
        cell += many * 6
    if os.environ.get("SHAPES"): (out / "solid_parts.bytes").write_bytes(data); return        # without the pictures: half a minute
    print("PARTS", round(time.time() - begun), "s", flush=True); scene.cycles.samples = 24; scene.cycles.use_denoising = False; scene.cycles.max_bounces = 0; scene.render.film_transparent = True
    camera = bpy.data.objects.new("bake", bpy.data.cameras.new("bake")); camera.data.type = "ORTHO"; scene.collection.objects.link(camera); scene.camera = camera
    wide = 6; rows = -(-len(objects) // wide); step = (CELL + 2 * PAD) / CELL
    scene.render.resolution_x, scene.render.resolution_y = wide * (CELL + 2 * PAD), rows * (CELL + 2 * PAD)
    camera.data.ortho_scale = max(wide, rows) * step
    scene.render.image_settings.file_format = "OPEN_EXR"; scene.render.image_settings.color_mode = "RGBA"; scene.render.image_settings.color_depth = "32"
    tiles = -(-cell // 4); height = -(-tiles // ACROSS); size = CELL * 2
    names = ("sculpt_solid", "sculpt_solid_relief")
    sheets = [np.zeros((height * size, ACROSS * size, 4), np.uint8) for _ in names]
    # Each side of a few dozen blocks is drawn by a process of its own, two at a time: more would not fit into the memory.
    # Blender falls over now and then, so each may try again. What is in the folder PARTS already is not drawn again.
    if TILES: mine = [4]
    elif len(sys.argv) > 2: mine = [only_side]
    else:
        import subprocess, tempfile
        from concurrent.futures import ThreadPoolExecutor
        mine, parts, few = [], Path(os.environ.get("PARTS") or tempfile.mkdtemp()), 38
        def draw(job):
            k, i = job; done = parts / f"{k}_{i}.npy"
            fine = done.exists() or any(subprocess.run([sys.executable, "-B", __file__, OUT, str(k), str(parts), str(i), str(min(i + few, len(objects)))], stdout=subprocess.DEVNULL).returncode == 0 for _ in range(4))
            print("DRAWN" if fine else "FAILED", k, i, round(time.time() - begun), "s", flush=True); return fine
        jobs = [(k, i) for i in range(0, len(objects), few) for k in ((2, 5) if QUICK else range(6))]
        with ThreadPoolExecutor(2) as pool:
            if not all(pool.map(draw, jobs)): sys.exit("Some sides could not be drawn.")
        for k, i in jobs:
            for n, pair in enumerate(np.load(parts / f"{k}_{i}.npy")): cells[(i + n, k)] = pair
    for s, (way, right, up) in enumerate(SIDES):
        if s not in mine: continue
        w = Vector(way); axis = [k for k in range(3) if way[k]][0]
        for i, o in enumerate(objects):
            at = [0.0] * 3; at[right], at[up] = (i % wide) * step, (i // wide) * step; o.location = at
        look_ = (-w).to_track_quat("-Z", "Y" if axis != 2 else "Y"); r_, u_ = look_ @ Vector((1, 0, 0)), look_ @ Vector((0, 1, 0))
        middle = [0.5] * 3; middle[right], middle[up] = (wide * step - (step - 1)) / 2, (rows * step - (step - 1)) / 2
        # Whatever the camera calls right and up, the picture is turned to the axes afterwards.
        z = Vector([0, 0, 0]); z[up] = 1; x = z.cross(w)
        from mathutils import Matrix
        camera.rotation_euler = Matrix((x, z, w)).transposed().to_euler(); camera.location = Vector(middle) + w * 5
        mirrored = x[right] < 0
        layers = {}
        for k, n in enumerate(("colour", "bent", "rest")):
            for m in M.values(): show(m, k)
            scene.cycles.samples = 5 if QUICK else 20 if k == 0 else 12
            path = f"{bpy.app.tempdir}solid_{s}_{n}.exr"; scene.render.filepath = path; bpy.ops.render.render(write_still=True)
            layers[n] = read(path)
        layers["alpha"] = layers["colour"][..., 3:]
        full = {k: (v[:, ::-1] if mirrored else v) for k, v in layers.items()}
        for i in range(len(objects)):
            # Rows from below, columns from the left.
            c, l = i % wide, i // wide; k = CELL + 2 * PAD
            area = np.s_[(rows - 1 - l) * k + PAD:(rows - l) * k - PAD, c * k + PAD:(c + 1) * k - PAD]
            colour, bent, rest, alpha = (full[n][area] for n in ("colour", "bent", "rest", "alpha"))
            # Along the edges one looks past this side at what stands far behind it. That is left out too.
            behind = rest[..., 2] / np.maximum(alpha[..., 0], 1e-3) - 4.5 > 0.17
            near = ndimage.distance_transform_edt((alpha[..., 0] < 0.98) | behind, return_distances=False, return_indices=True)
            a = np.maximum(alpha, 1e-3); part = lambda v: (v / a)[tuple(near)]
            n = part(bent)[..., :3] * 2 - 1; n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-6)
            deep = np.clip(part(rest)[..., 2:3] - 4.5, 0, DEEP) / DEEP
            c_ = np.clip(part(colour)[..., :3], 0, 1); c_ = np.where(c_ < 0.0031308, c_ * 12.92, 1.055 * c_ ** (1 / 2.4) - 0.055)
            shine = part(rest)[..., 1:2]
            if objects[i].name[:-1] in SHINY: rest = np.concatenate([np.minimum(rest[..., :1], alpha * SHINY[objects[i].name[:-1]]), rest[..., 1:]], -1)
            if objects[i].name.startswith(("grass", "leaves", "hedge")): shine = green(c_)
            cells[(i, s)] = (np.concatenate([c_[..., :3], 1 - shine], -1), np.concatenate([n[..., right:right + 1] * 0.5 + 0.5, n[..., up:up + 1] * 0.5 + 0.5, part(rest)[..., :1], 1 - deep[..., :1]], -1))
    if TILES:
        many = next((i for i, o in enumerate(objects) if o.name == "bamboo0"), -1)      # drawn in parts, a later one has none of these
        for size, *pair in () if many < 0 else ((512, "sculpt_more", "sculpt_more_relief"), (256, "blocks_more", "more_relief")):
            for k, name in enumerate(pair):
                sheet = np.array(Image.open(out / f"{name}.png").convert("RGBA"))
                extra = {many: many + 3}      # the leaves come between
                for i in range(many + 1):
                    row, column = divmod(FIRST + extra.get(i, i) - 64, ACROSS); picture = cells[(i, 4)][k].reshape(size, CELL // size, size, CELL // size, 4).mean((1, 3))
                    y = len(sheet) - (row + 1) * size; sheet[y:y + size, column * size:(column + 1) * size] = np.clip(picture * 255 + 0.5, 0, 255)
                # Leaves are those of other trees in other colours.
                first = np.array(Image.open(out / f"{dict(sculpt_more='sculpt', sculpt_more_relief='sculpt_relief', blocks_more='blocks', more_relief='relief')[name]}.png").convert("RGBA"))
                for i, (tile, colours) in enumerate(((56, "4a0c0a 9c2118 d2441f f08034 ffc868"), (17, "3a4012 667020 929a38 bcc05c e4e09a"), (57, "1c4412 3a7020 68982e a2c44c dcec94"))):
                    area = lambda n, high: np.s_[high - (n // ACROSS + 1) * size:high - n // ACROSS * size, n % ACROSS * size:(n % ACROSS + 1) * size]
                    picture = first[area(tile, len(first))].astype(float)
                    if k == 0:
                        light = picture[..., :3] @ (0.35, 0.55, 0.1); low, high = np.percentile(light, (2, 98)); light = np.clip((light - low) / (high - low), 0, 1)
                        steps = np.array([[int(c[j:j + 2], 16) for j in (0, 2, 4)] for c in colours.split()], float)
                        picture = np.concatenate([np.stack([np.interp(light, np.linspace(0, 1, 5), steps[:, j]) for j in range(3)], -1), np.full((size, size, 1), 255.0)], -1)
                    sheet[area(FIRST + many + i - 64, len(sheet))] = picture
                Image.fromarray(sheet).save(out / f"{name}.png")
        # What came before keeps its pictures in the former look.
        for k, pair in enumerate((("sculpt", "sculpt_more"), ("sculpt_relief", "sculpt_more_relief"))):
            sheets = [np.array(Image.open(out / f"{name}.png").convert("RGBA")) for name in pair]
            for i, o in enumerate(objects[many + 1:], many + 1):
                tile, four = OLD[o.name[:-1]]; v = int(o.name[-1]); sheet = sheets[tile >> 6]; wide = 512 if four == 1 else 256
                row, column = divmod(tile & 63, ACROSS); picture = cells[(i, 4)][k].reshape(wide, CELL // wide, wide, CELL // wide, 4).mean((1, 3))
                # Two kinds, set like the fields of a chessboard: each goes on in the other.
                for q in range(4):
                    if (q & 1 ^ q >> 1) != v or four == 1 and q: continue
                    y, x = len(sheet) - (row + 1) * 512 + (q >> 1) * 256, column * 512 + (q & 1) * 256
                    if four == 1: y = len(sheet) - (row + 1) * 512
                    sheet[y:y + wide, x:x + wide] = np.clip(picture * 255 + 0.5, 0, 255)
            clay_top(out, sheets[1], ("sculpt_solid", "sculpt_solid_relief")[k])
            for name, sheet in zip(pair, sheets): Image.fromarray(sheet).save(out / f"{name}.png")
        return
    if len(sys.argv) > 2:
        name = f"{sys.argv[3]}/{mine[0]}_{sys.argv[4]}"
        np.save(name + ".half.npy", np.array([cells[(i, mine[0])] for i in range(len(objects))], np.float32)); os.replace(name + ".half.npy", name + ".npy"); return
    i = 0; at = 0
    before = [stored(out, name) for name in names] if kept or until else None
    for name, _, _, many in GAME:
        for v in range(many):
            for s in range(6):
                tile, quarter = divmod(at, 4); row, column = divmod(tile, ACROSS)
                y = (height - 1 - row) * size + (1 - (quarter >> 1)) * CELL; x = column * size + (quarter & 1) * CELL
                for k, sheet in enumerate(sheets):
                    below = height * size - y
                    sheet[y:y + CELL, x:x + CELL] = before[k][len(before[k]) - below:][:CELL, x:x + CELL] if i < kept or i >= last else 0 if QUICK and s not in (2, 5) else np.clip(cells[(i - kept, s)][k] * 255 + 0.5, 0, 255)
                at += 1
            i += 1
    for sheet, name in zip(sheets, names): store(sheet, out, name)
    (out / "solid_parts.bytes").write_bytes(data); print("TILES", tiles, "BYTES", len(data))
# A smooth face turns white when the lantern stands before it, so these are kept from being as smooth as they are.
SHINY = {**dict.fromkeys("jade marble emeraldore jadebricks marblebricks rubybricks emeraldbricks".split(), 0.45), "obsidian": 0.3, "obsidianbricks": 0.3, "rubyore": 0.3, **dict.fromkeys("silverplates goldplates copperplates".split(), 0.55),
         **dict.fromkeys("ice frostblock coal heart redcap bluecap crystalbricks amethystbricks amethyst".split(), 0.4)}
cells = {}
SHEETS = ("solid", "solid_more", "solid_old", "solid_old_more", "solid_leaves", "solid_last")
def stored(out, name):
    """The sheets there are as one again, the first at the bottom."""
    from PIL import Image
    paths = [out / f"{name.replace('solid', n)}.png" for n in SHEETS]
    return np.concatenate([np.array(Image.open(p).convert("RGBA")) for p in reversed(paths) if p.exists()])
def store(sheet, out, name):
    """Unity packs only sheets whose sides are powers of two, so there are 64 tiles on each, counted from below."""
    from PIL import Image
    side = sheet.shape[1]
    if len(sheet) > side * len(SHEETS): sys.exit("Too many tiles for the sheets.")
    for k, n in enumerate(SHEETS):
        part = sheet[max(len(sheet) - (k + 1) * side, 0):len(sheet) - k * side]; full = np.zeros((side, side, 4), np.uint8)
        if len(part): full[-len(part):] = part
        Image.fromarray(full).save(out / f"{name.replace('solid', n)}.png")
def clay_top(out, sheet, name):
    """The top of the shapes of clay is that of the block: its two pictures from above, two by two."""
    all_ = stored(out, name); first = sum(g[3] for g in WHOLE[:[g[0] for g in WHOLE].index("clay")]) * 6 + 2
    row, column = divmod(77 - 64, 8); y, x = len(sheet) - (row + 1) * 512, column * 512
    for i in range(4):
        tile, quarter = divmod(first + (i & 1 ^ i >> 1) * 6, 4); r, c = divmod(tile, 8); r = len(all_) - (r + 1) * 512 + (1 - (quarter >> 1)) * 256; c = c * 512 + (quarter & 1) * 256
        sheet[y + (i >> 1) * 256:y + (i >> 1) * 256 + 256, x + (i & 1) * 256:x + (i & 1) * 256 + 256] = all_[r:r + 256, c:c + 256]
def green(c):
    """How much of a picture is grass. The game tints it as it does all that is green."""
    return np.clip((c[..., 1:2] - np.maximum(c[..., :1], c[..., 2:3])) * 9 - 0.35, 0, 1)
def read(path):
    import OpenEXR
    with OpenEXR.File(path, separate_channels=True) as f: return np.stack([next(c.pixels for n, c in f.channels().items() if n.split(".")[-1] == k) for k in "RGBA"], -1).astype(float)
def show(m, k):
    """Lets a material shine in one of the colours it has for the game."""
    N, L = m.node_tree.nodes, m.node_tree.links; e = N.get("shine")
    if not e: e = N.new("ShaderNodeEmission"); e.name = "shine"; L.new(e.outputs[0], N["Material Output"].inputs["Surface"])
    n = N[m["sockets"][k]]; L.new(n.outputs[2] if k == 0 else n.outputs[0], e.inputs["Color"])

if LOOK: samples()
else: bake()
