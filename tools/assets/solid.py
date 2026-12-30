"""
Blocks put together from solid parts: stones, boards, bricks, plates. The game gets their shapes for what is near, and
pictures of all six sides, which lie on those shapes and, further off, on plain faces.

Usage: solid.py RESOURCES_DIR             writes Textures/sculpt_solid.png, _relief.png and solid_parts.bytes (about ten minutes; needs OpenEXR)
       solid.py --look OUT_DIR [NAME,...]  pictures to look at while working; "pile" is a small building
       solid.py --icons RESOURCES_DIR      puts these blocks into Textures/items.png, the pictures for the bag; after icons.py
"""
import bpy, bmesh, sys, math
import numpy as np
from mathutils import Vector
from mathutils.noise import noise
LOOK = sys.argv[1] in ("--look", "--icons")
OUT = sys.argv[2 if LOOK else 1]; ONLY = sys.argv[3].split(",") if len(sys.argv) > 3 else None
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
        L.new(vector, n.inputs["Vector"]); return n.outputs[0]
    at = N.new("ShaderNodeAttribute"); at.attribute_name = "place"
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
 "bark": material("bark", ["1e120b", "3c2617", "5e3f28", "83603f", "ab8760"], "bark", 0.95, worn=0.25, bump=0.8),
 "iron": material("iron", ["22262c", "444b54", "6c7680", "98a3ad", "d2dae0"], "metal", 0.42, 0.75, worn=0.45, bump=0.12),
 "brass": material("brass", ["4a2f0c", "8a5f1c", "c09036", "e6c06a", "fff0b8"], "metal", 0.35, 0.8, worn=0.4, bump=0.08),
 "earth": material("earth", ["261b13", "433021", "624a36", "84694f", "aa9070"], worn=0.15, bump=0.7, fine=1.3),
 "turf": material("turf", ["1c3d10", "356619", "579428", "86bd3e", "c0e070"], worn=0.25, bump=0.3),
 "gem": material("gem", ["0a4470", "1680b4", "36c0e4", "8aeefc", "f2ffff"], rough=0.12, worn=0.6, bump=0.03, glow=0.55, fine=0.4),
 "light": material("light", ["d8640c", "f59a24", "ffc850", "ffe89a"], rough=0.3, worn=0, bump=0.02, glow=1.3 if LOOK else 0.22, fine=0.5),
}

# ---- Parts
class Block:
    """
    Fine parts are only in the pictures, the kernel is drawn by the game itself, the others are in the shape as well.
    Soft ones have round edges, how wide the number says, but only in the pictures: the shape would get four times heavier.
    What belongs to only one side is left out where that side is hidden.
    """
    def __init__(self): self.verts, self.faces, self.mats, self.tones, self.places, self.rough, self.only = [], [], [], [], [], [], []
    def add(self, bm, mat, tone=0.45, place=None, fine=False, kernel=False, soft=0, only=None):
        if not fine and not kernel:
            bm.normal_update()
            for f in bm.faces: self.rough.append([tuple(v.co) for v in f.verts]); self.only.append(only)
        if soft: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=soft, segments=1, affect="EDGES", clamp_overlap=True)
        base = len(self.verts); bm.verts.ensure_lookup_table(); bm.verts.index_update()
        off = Vector(rng.uniform(-9, 9, 3))
        for v in bm.verts:
            self.verts.append(tuple(v.co)); self.places.append(tuple(place(v.co) if place else v.co + off)); self.tones.append(tone)
        for f in bm.faces: self.faces.append([base + v.index for v in f.verts]); self.mats.append(mat)
        bm.free()
    def build(self, name):
        me = bpy.data.meshes.new(name); me.from_pydata(self.verts, [], self.faces)
        names = sorted(set(self.mats))
        for n in names: me.materials.append(M[n])
        me.polygons.foreach_set("material_index", [names.index(n) for n in self.mats])
        a = me.attributes.new("place", "FLOAT_VECTOR", "POINT"); a.data.foreach_set("vector", np.array(self.places, float).ravel())
        a = me.attributes.new("tone", "FLOAT", "POINT"); a.data.foreach_set("value", self.tones)
        me.validate(); me.update()
        # What a neighbour or the block itself hides is not counted.
        self.count = sum(len(f) - 2 for f in self.faces)
        return me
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
def stones(b, sites, mat, gap=0.011, bevel=0.022, uneven=0.03, chips=2, tones=(0.28, 0.62), sunk=lambda c: 0.0, lid=1.0, ):
    """Stones that fill the block."""
    for i, s in enumerate(sites):
        d = rng.uniform(0, uneven, 6) + sunk(s)
        hi = 1 - d[3:]; hi[2] = min(hi[2], lid)
        if s[2] > lid: continue
        bm = box(d[:3], hi)
        for j, o in enumerate(sites):
            if i == j: continue
            n = (o - s); cut(bm, Vector((s + o) / 2 - n / np.linalg.norm(n) * gap), Vector(n))
            if not bm.faces: break
        if len(bm.faces) < 4: bm.free(); continue
        tidy(bm)
        for _ in range(chips):
            c = np.mean([v.co for v in bm.verts], 0); n = rng.normal(size=3); n /= np.linalg.norm(n)
            far = max((Vector(v.co) - Vector(c)).dot(Vector(n)) for v in bm.verts)
            cut(bm, Vector(c + n * far * 0.86), Vector(n))
        tidy(bm)
        # Whatever touches no side is never seen.
        if all(0.13 < v.co[k] < 0.87 for v in bm.verts for k in range(3)): bm.free(); continue
        b.add(bm, mat, rng.uniform(*tones), soft=bevel)
def scatter(n, least):
    p = []
    for _ in range(9000):
        q = rng.uniform(0.08, 0.92, 3)
        if len(p) < n and all(np.linalg.norm(q - o) > least for o in p): p.append(q)
    return p

def stone():
    b = Block(); core(b, "dark", 0.07); stones(b, scatter(22, 0.29), "stone"); return b
def bricks(mat="ashlar"):
    b = Block(); core(b, "mortar", 0.034)
    for z in range(4):
        cuts = [0, 0.5, 1] if z % 2 == 0 else [0, 0.25, 0.75, 1]
        for i in range(len(cuts) - 1):
            for j in range(len(cuts) - 1):
                if len(cuts) == 4 and i == 1 and j == 1 and z < 3: continue
                g, d = 0.011, lambda: rng.uniform(0, 0.014)
                lo = [cuts[i] + (g if cuts[i] else d()), cuts[j] + (g if cuts[j] else d()), z / 4 + g]
                hi = [cuts[i+1] - (g if cuts[i+1] < 1 else d()), cuts[j+1] - (g if cuts[j+1] < 1 else d()), z / 4 + 0.25 - g]
                bm = box(lo, hi, 0, 0.004)
                for _ in range(2):
                    c = (Vector(lo) + Vector(hi)) / 2; n = Vector(rng.choice([-1, 1], 3) * rng.uniform(0.5, 1, 3)); n.normalize()
                    far = max((v.co - c).dot(n) for v in bm.verts); cut(bm, c + n * far * rng.uniform(0.9, 0.97), n)
                tidy(bm); b.add(bm, mat, rng.uniform(0.22, 0.66), soft=0.013)
    moss(b, 2, (0.1, 0.5)); return b
def plank(b, lo, hi, axis=0, tone=None, bevel=0.014, mat="oak"):
    c = [(lo[i] + hi[i]) / 2 for i in range(3)]
    o = [k for k in range(3) if k != axis]; shift = rng.uniform(-0.22, 0.22, 2); far = rng.uniform(0, 50)
    b.add(box(lo, hi, 0, 0.003), mat, rng.uniform(0.33, 0.6) if tone is None else tone, lambda v: Vector((v[axis] + far, v[o[0]] - c[o[0]] + shift[0], v[o[1]] - c[o[1]] + shift[1])), soft=bevel)
def nail(b, at, normal, r=0.02, mat="iron", high=0.016, sides=6):
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=sides, radius1=r, radius2=r * 0.55, depth=high)
    q = Vector((0, 0, 1)).rotation_difference(Vector(normal))
    for v in bm.verts: v.co = q @ v.co + Vector(at) + Vector(normal) * high * 0.4
    b.add(bm, mat, 0.55)
def planks():
    b = Block(); core(b, "gap", 0.05)
    for z in range(4):
        cuts = [0, 0.36, 0.7, 1] if z % 2 == 0 else [0, 0.3, 0.64, 1]
        for j in range(3):
            d = rng.uniform(0, 0.016, 4); g = 0.007
            x = [d[0], 1 - d[1]]; y0, y1 = cuts[j] + (g if j else d[2]), cuts[j+1] - (g if j < 2 else d[3])
            z0, z1 = z / 4 + (g if z else 0.004), z / 4 + 0.25 - (g if z < 3 else rng.uniform(0, 0.012))
            plank(b, (x[0], y0, z0), (x[1], y1, z1))
            if j != 1:
                for a in (0.09, 0.91): nail(b, (a, y0 if j == 0 else y1, z / 4 + 0.125), (0, -1 if j == 0 else 1, 0), 0.016)
    return b
def timber():
    b = Block(); core(b, "gap", 0.083, 0.015); b.dark = 0.075
    bm = box((0.085, 0.085, 0.0), (0.915, 0.915, 0.985), 0.02); b.add(bm, "oak", 0.62, lambda v: Vector((v[2] * 1.0, v[0] - 0.47, v[1] - 0.53)), fine=True)
    # Bark: plates of uneven length around the whole trunk, the corner ones go round the corner.
    for side in range(4):
        x = 0.0
        cuts = [0.12]; 
        while cuts[-1] < 0.72: cuts.append(cuts[-1] + rng.uniform(0.17, 0.27))
        cuts[-1] = 0.88
        for i in range(len(cuts) - 1):
            zs = [0, *sorted(rng.uniform(0.15, 0.85, rng.integers(0, 3))), 1]
            for k in range(len(zs) - 1):
                if zs[k+1] - zs[k] < 0.07: continue
                out = rng.uniform(0, 0.035); g = 0.002
                bm = box((cuts[i] + g, out, zs[k] + (g if k else 0)), (cuts[i+1] - g, 0.1, zs[k+1] - (g if zs[k+1] < 1 else 0)), 0, 0.011)
                for v in bm.verts: v.co.z = min(max(v.co.z, 0), 1); v.co.y = max(v.co.y, 0)
                turn(bm, side); b.add(bm, "bark", rng.uniform(0.25, 0.6), soft=0.026)
        zs = [0, *sorted(rng.uniform(0.2, 0.8, 2)), 1]
        for k in range(3):
            if zs[k+1] - zs[k] < 0.05: continue
            bm = box((0.0, 0.0, zs[k] + (0.008 if k else 0)), (0.112, 0.112, zs[k+1] - (0.008 if k < 2 else 0)))
            cut(bm, Vector((0.05 + rng.uniform(-0.01, 0.01), 0, 0)) , Vector((-1, -1, 0))); tidy(bm)
            turn(bm, side); b.add(bm, "bark", rng.uniform(0.25, 0.55), soft=0.014)
    moss(b, 3, (0.15, 0.6)); return b
def turn(bm, n):
    for v in bm.verts:
        x, y = v.co.x - 0.5, v.co.y - 0.5
        for _ in range(n): x, y = -y, x
        v.co.x, v.co.y = x + 0.5, y + 0.5
def frame(b, wide, mat, bevel=0.014, tone=(0.4, 0.55)):
    for axis in range(3):
        for p in (0, 1):
            for q in (0, 1):
                lo, hi = [0, 0, 0], [1, 1, 1]; o = [k for k in range(3) if k != axis]
                for k, s in zip(o, (p, q)): lo[k], hi[k] = (0, wide) if s == 0 else (1 - wide, 1)
                if axis != 2: lo[axis], hi[axis] = wide * 0.96, 1 - wide * 0.96
                b.add(box(lo, hi), mat, rng.uniform(*tone), soft=bevel)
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
def crystal(b, at, way, long, r):
    bm = bmesh.new(); way = Vector(way).normalized()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=r * 0.8, radius2=r, depth=long * 0.7)
    top = [v for v in bm.verts if v.co.z > 0]
    f = [f for f in bm.faces if all(v in top for v in f.verts)][0]
    tip = bmesh.ops.poke(bm, faces=[f])["verts"][0]; tip.co = Vector((rng.uniform(-r, r) * 0.3, rng.uniform(-r, r) * 0.3, long * 0.68))
    q = Vector((0, 0, 1)).rotation_difference(way)
    for v in bm.verts: v.co = q @ (v.co + Vector((0, 0, long * 0.2))) + Vector(at)
    b.add(bm, "gem", rng.uniform(0.3, 0.6))
def ore():
    b = Block(); core(b, "dark", 0.12)
    holes = []
    for axis, s, o, n in faces():
        for _ in range(2):
            for _ in range(60):
                p = [0.0] * 3; p[axis] = float(s); p[o[0]], p[o[1]] = rng.uniform(0.2, 0.8, 2)
                if all(np.linalg.norm(np.array(p) - h[0]) > 0.42 for h in holes): holes.append((np.array(p), np.array(n, float))); break
    sites = [q for q in scatter(30, 0.25)]
    near = lambda c: 0.055 if any(np.linalg.norm(c - h[0]) < 0.22 for h in holes) else 0.0
    stones(b, sites, "stone", tones=(0.12, 0.42), sunk=near)
    for p, n in holes:
        for k in range(7):
            w = n * 0.9 + rng.normal(0, 0.45, 3); side = rng.normal(0, 0.075, 3) * (1 - abs(n))
            crystal(b, p - n * 0.1 + side, w, rng.uniform(0.2, 0.28) * (1.2 if k == 0 else 0.8), rng.uniform(0.04, 0.062) * (1.25 if k == 0 else 0.9))
    return b
def moss(b, many, heights=(0.1, 0.9), top=0):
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
            outward(bm, lay(x, y, -0.2)); b.add(bm, "turf", 0.16)
            for _ in range(int(900 * r)):
                t, q, w = rng.uniform(0, 6.28), math.sqrt(rng.random()) * r, rng.uniform(0, 6.28); u, v = x + math.cos(t) * q * 0.85, y + math.sin(t) * q
                out = 0.022 * (1 - (q / r) ** 3); l, n = rng.uniform(0.018, 0.034), 0.0065
                bm = bmesh.new(); p = [bm.verts.new(lay(*c)) for c in ((u - n * math.sin(w), v + n * math.cos(w), out - 0.004), (u + n * math.sin(w), v - n * math.cos(w), out - 0.004), (u + l * math.cos(w), v + l * math.sin(w), out + 0.012))]
                bm.faces.new(p); b.add(bm, "turf", rng.uniform(0.2, 0.75), fine=True)
def outward(bm, middle):
    bm.normal_update(); wrong = [f for f in bm.faces if f.normal.dot(f.calc_center_median() - middle) < 0]
    if wrong: bmesh.ops.reverse_faces(bm, faces=wrong)
def dirt(): return grass(False)
def grass(green=True):
    b = Block(); core(b, "earth", 0.04, 0.09 if green else None)
    if green: b.inset[3] = 0.04
    stones(b, [q * np.array([1, 1, 0.85 if green else 1]) for q in scatter(60, 0.19)], "earth", 0.001, 0.022, 0.03, 2, (0.3, 0.55), lid=0.86 if green else 1.0)
    for _ in range(9):
        a, h, side = rng.uniform(0.1, 0.9), rng.uniform(0.1, 0.55 if green else 0.9), rng.integers(4); r = rng.uniform(0.04, 0.075)
        bm = box((a - r, -0.004, h - r * 0.7), (a + r, 0.08, h + r * 0.7), 0, 0.012); turn(bm, side); b.add(bm, "stone", rng.uniform(0.35, 0.6), soft=0.022)
    if not green: return b
    # A soft ground that never falls below the edge of the block.
    many = 5; bm = bmesh.new(); shift = rng.uniform(0, 50, 2)
    grid = [[bm.verts.new((i / many, j / many, 0.95 if i in (0, many) or j in (0, many) else 0.965 + 0.05 * noise(Vector((i * 0.8 + shift[0], j * 0.8 + shift[1], 0)))))
             for j in range(many + 1)] for i in range(many + 1)]
    for i in range(many):
        for j in range(many): bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    outward(bm, Vector((0.5, 0.5, 0))); b.add(bm, "turf", 0.2)
    b.add(box((0.004, 0.004, 0.84), (0.996, 0.996, 0.949)), "turf", 0.2)
    def blade(x, y, z, way, long, wide, drop, tone, fine=True, only=None):
        d, s = Vector((math.cos(way), math.sin(way), 0)), Vector((-math.sin(way), math.cos(way), 0)) * wide
        o = Vector((x, y, z)); up = Vector((0, 0, 1))
        a, c = o + d * long * 0.5 + up * long * (0.42 if drop < 1 else 0.1), o + d * long * (0.95 if drop < 1 else 0.62) + up * long * (0.5 - drop)
        bm = bmesh.new(); v = [bm.verts.new(p) for p in (o - s, o + s, a + s * 0.9, a - s * 0.9, c)]
        bm.faces.new((v[0], v[1], v[2], v[3])); bm.faces.new((v[3], v[2], v[4])); outward(bm, Vector((0.5, 0.5, 0.5))); b.add(bm, "turf", tone, fine=fine, only=only)
    for _ in range(620): blade(*rng.uniform(0.02, 0.98, 2), 0.94, rng.uniform(0, 6.28), rng.uniform(0.07, 0.13), 0.017, 0.25, rng.uniform(0.35, 0.75))
    for side in range(4):
        for row in range(3):
            for k in range(16):
                a = (k + rng.uniform(0.1, 0.9)) / 16; x, y = a - 0.5, -0.475
                for _ in range(side): x, y = -y, x
                blade(x + 0.5, y + 0.5, 0.952 - row * 0.035, -math.pi / 2 + side * math.pi / 2 + rng.normal(0, 0.15), rng.uniform(0.05, 0.075), 0.022, rng.uniform(1.8, 4.2), rng.uniform(0.3, 0.7), row > 0, [5, 0, 4, 1][side])
    return b

BLOCKS = dict(stone=stone, bricks=bricks, planks=planks, timber=timber, iron=iron, lamp=lamp, ore=ore, grass=grass, dirt=dirt)

def samples():
    meshes = {}
    for n, f in BLOCKS.items():
        if ONLY and n not in ONLY and "pile" not in ONLY: continue
        b = f(); meshes[n] = b.build(n); print("TRIANGLES", n, b.count)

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
            if stuff or n == "ore": continue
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
GAME = [("stone", 3, 0, 4), ("grass", 1, 0, 3), ("dirt", 2, 0, 3), ("ore", 10, 0, 3), ("bricks", 80, 0, 2), ("planks", 29, 0, 3), ("timber", 6, 0, 3), ("iron", 0, 21, 2), ("lamp", 83, 0, 1)]
CELL, PAD, ACROSS, DEEP = 256, 32, 8, 0.12
# Sides as in Cell.Neighbours of the game, whose y is up: out, right and up of the picture, all in the axes of Blender.
SIDES = [((1, 0, 0), 1, 2), ((-1, 0, 0), 1, 2), ((0, 0, 1), 0, 1), ((0, 0, -1), 0, 1), ((0, 1, 0), 0, 2), ((0, -1, 0), 0, 2)]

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
    for f, only in zip(faces_, b.only):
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
        if only is not None: sides = [(1, only)]
        if not sides: continue
        key = tuple(s for _, s in sorted(sides, reverse=True))
        vs, ts, known = found.setdefault(key, ([], [], {}))
        at = []
        for q in f:
            k = tuple(round(c, 4) for c in q)
            if k not in known: known[k] = len(vs); vs.append(k)
            at.append(known[k])
        ts += [(at[0], at[k], at[k + 1]) for k in range(1, len(at) - 1)]
    return found

def bake():
    import struct
    from pathlib import Path
    from PIL import Image
    from scipy import ndimage
    out = Path(OUT) / "Textures"
    data, objects, cell = bytearray(struct.pack("<i", len(GAME))), [], 0
    for name, block, stuff, many in GAME:
        head = None
        for v in range(many):
            b = BLOCKS[name]()
            if head is None: head = True; data += struct.pack("<HBBi6f", block, stuff, many, cell, *b.inset)
            all_ = groups(b); data += struct.pack("<H", len(all_)); per = [0] * 6
            for key, (vs, ts, _) in all_.items():
                data += struct.pack("<B6B", len(key), *(list(key) + [0] * (6 - len(key)))) + struct.pack("<HH", len(vs), len(ts))
                # Up is y in the game. That mirrors the shape, so the corners go round the other way, which is what Unity wants anyway.
                for x, y, z in vs: data += struct.pack("<3f", x, z, y)
                for t in ts: data += struct.pack("<3H", *t)
                for s in key: per[s] += len(ts)
            print("SHAPE", name, v, per, len(all_), flush=True)
            o = bpy.data.objects.new(f"{name}{v}", b.build(f"{name}{v}")); scene.collection.objects.link(o); objects.append(o)
        cell += many * 6
    scene.cycles.samples = 24; scene.cycles.use_denoising = False; scene.cycles.max_bounces = 0; scene.render.film_transparent = True
    camera = bpy.data.objects.new("bake", bpy.data.cameras.new("bake")); camera.data.type = "ORTHO"; scene.collection.objects.link(camera); scene.camera = camera
    wide = 6; rows = -(-len(objects) // wide); step = (CELL + 2 * PAD) / CELL
    scene.render.resolution_x, scene.render.resolution_y = wide * (CELL + 2 * PAD), rows * (CELL + 2 * PAD)
    camera.data.ortho_scale = max(wide, rows) * step
    scene.render.image_settings.file_format = "OPEN_EXR"; scene.render.image_settings.color_mode = "RGBA"; scene.render.image_settings.color_depth = "32"
    tiles = -(-cell // 4); height = -(-tiles // ACROSS); size = CELL * 2
    names = ("sculpt_solid", "sculpt_solid_relief")
    sheets = [np.zeros((height * size, ACROSS * size, 4), np.uint8) for _ in names]
    # Each side is drawn by a process of its own, two at a time. Blender falls over now and then, so each may try again.
    if len(sys.argv) > 2: mine = [int(sys.argv[2])]
    else:
        import subprocess, tempfile
        from concurrent.futures import ThreadPoolExecutor
        mine, parts = [], tempfile.mkdtemp()
        def draw(k): return any(subprocess.run([sys.executable, "-B", __file__, OUT, str(k), parts], stdout=subprocess.DEVNULL).returncode == 0 for _ in range(4))
        with ThreadPoolExecutor(2) as pool:
            if not all(pool.map(draw, range(6))): sys.exit("Some sides could not be drawn.")
        for k in range(6):
            for i, pair in enumerate(np.load(f"{parts}/{k}.npy")): cells[(i, k)] = pair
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
            scene.cycles.samples = 20 if k == 0 else 12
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
            if objects[i].name.startswith("grass"): shine = green(c_)
            cells[(i, s)] = (np.concatenate([c_[..., :3], 1 - shine], -1), np.concatenate([n[..., right:right + 1] * 0.5 + 0.5, n[..., up:up + 1] * 0.5 + 0.5, part(rest)[..., :1], 1 - deep[..., :1]], -1))
    if len(sys.argv) > 2:
        np.save(f"{sys.argv[3]}/{mine[0]}.npy", np.array([cells[(i, mine[0])] for i in range(len(objects))], np.float32)); return
    i = 0; at = 0
    for name, _, _, many in GAME:
        for v in range(many):
            for s in range(6):
                tile, quarter = divmod(at, 4); row, column = divmod(tile, ACROSS)
                y = (height - 1 - row) * size + (1 - (quarter >> 1)) * CELL; x = column * size + (quarter & 1) * CELL
                for sheet, picture in zip(sheets, cells[(i, s)]): sheet[y:y + CELL, x:x + CELL] = np.clip(picture * 255 + 0.5, 0, 255)
                at += 1
            i += 1
    for sheet, name in zip(sheets, names): Image.fromarray(sheet).save(out / f"{name}.png")
    (out / "solid_parts.bytes").write_bytes(data); print("TILES", tiles, "BYTES", len(data))
cells = {}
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
