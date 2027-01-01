using System;
using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>
    /// Draws greenhouses: frames first, then the glass in them, all parts of one shape in one go. The shapes were made by
    /// tools/BlenderScripts/greenhouse.py as if they stood at the side +x. Corners and gables are chosen by what stands beside.
    /// </summary>
    public sealed class GlazingView : MonoBehaviour
    {
        const string Folder = "Greenhouse/";
        const int AtOnce = 256;
        /// <summary>How long a door or a vent takes to open, in seconds.</summary>
        const float Swing = 0.35f;
        /// <summary>By the side +x of a model: the side its +z comes to lie at, and how it is turned for that.</summary>
        static readonly int[] After = { 2, 3, 1, 0 };
        static readonly float[] Turns = { 0f, 180f, -90f, 90f };

        static readonly int CellsId = Shader.PropertyToID("_Cells"), StandId = Shader.PropertyToID("_Stand");

        sealed class Shape
        {
            public Mesh Frame, Glass;
            public readonly List<Piece> Pieces = new List<Piece>();
        }

        sealed class Piece
        {
            public Part Of;
            public Shape Shape;
            public Matrix4x4 Place;
        }

        /// <summary>One cell of glazing.</summary>
        sealed class Part
        {
            public Cell Cell;
            public readonly List<Piece> Pieces = new List<Piece>();
            public Vector4 Light;
            public Vector3 Middle;
            public bool Shown = true, Open;
            public Pane Kind;
            /// <summary>The leaf of a door or a vent, and how far it is open.</summary>
            public Piece Leaf;
            public Matrix4x4 Base;
            public float Swung;
        }

        readonly Dictionary<string, Shape> shapes = new Dictionary<string, Shape>();
        readonly Dictionary<Cell, Part> parts = new Dictionary<Cell, Part>();
        readonly List<Part> all = new List<Part>(), swinging = new List<Part>();
        readonly List<Cell> some = new List<Cell>();
        readonly Dictionary<Pane, GameObject> held = new Dictionary<Pane, GameObject>();
        readonly Matrix4x4[] places = new Matrix4x4[AtOnce];
        readonly Vector4[] cells = new Vector4[AtOnce], stands = new Vector4[AtOnce];
        readonly Plane[] planes = new Plane[6];

        Run run;
        WorldView view;
        Material look, glass;
        MaterialPropertyBlock properties;
        int nextLit;

        /// <summary>For tests.</summary>
        internal int Count => parts.Count;
        internal int CountOf(string shape) => shapes.TryGetValue(shape, out Shape found) ? found.Pieces.Count : 0;

        internal void Show(Run newRun, WorldView newView)
        {
            (run, view) = (newRun, newView);
            properties = new MaterialPropertyBlock();
            look = Dressed("M_Tree");
            glass = Dressed("M_Pane");
            // Nothing here is moved by the wind.
            for (int i = 0; i < AtOnce; i++) stands[i] = new Vector4(0f, 1f, 0f, 0f);
            run.World.Follow(block => block == Block.Glazing, (c, block) => Appear(c), Vanish);
            run.World.Came += OnCame;
            run.World.Changed += OnChanged;
        }

        /// <summary>A copy of a material in the project: without that one the build would leave out the way to draw many at once.</summary>
        static Material Dressed(string name)
        {
            var made = new Material(Art.Load<Material>(name)) { name = "Greenhouse " + name, enableInstancing = true };
            made.SetTexture("_BaseMap", Art.Load<Texture2D>(Folder + "T_Greenhouse"));
            made.SetTexture("_EmissionMap", Art.Load<Texture2D>(Folder + "T_Greenhouse_Emission"));
            return made;
        }

        void OnDestroy()
        {
            if (run != null)
            {
                run.World.Came -= OnCame;
                run.World.Changed -= OnChanged;
            }
            Destroy(look);
            Destroy(glass);
            foreach (GameObject thing in held.Values)
                if (thing) Destroy(thing);
            foreach (Shape shape in shapes.Values)
            {
                Destroy(shape.Frame);
                if (shape.Glass) Destroy(shape.Glass);
            }
        }

        // ---- Which there are

        void Appear(Cell c, float swung = -1f)
        {
            if (this == null || parts.ContainsKey(c)) return;
            World world = run.World;
            ushort state = world.Look(c);
            int side = Glazing.SideOf(state);
            var part = new Part { Cell = c, Kind = Glazing.PartOf(state), Open = Glazing.IsOpen(state), Middle = new Vector3(c.X + 0.5f, c.Y + 0.5f, c.Z + 0.5f) };
            part.Swung = swung >= 0f ? swung : part.Open ? 1f : 0f;
            part.Base = At(c, side);
            switch (part.Kind)
            {
                case Pane.Wall:
                case Pane.Sill:
                    int other = Glazing.Corner(world, c);
                    string name = part.Kind.ToString();
                    if (other < 0) Add(part, name, part.Base);
                    else Add(part, name + "_Corner", At(c, After[side] == other ? side : other));
                    break;
                case Pane.Door:
                    part.Middle += Vector3.up * 0.5f;
                    Add(part, "Door_Frame", part.Base);
                    part.Leaf = Add(part, "Door_Leaf", part.Base);
                    break;
                // Drawn with the lower half.
                case Pane.DoorTop: break;
                case Pane.Flat: Add(part, "Flat", part.Base); break;
                default:
                    if (part.Kind == Pane.Vent)
                    {
                        Add(part, "Vent_Frame", part.Base);
                        part.Leaf = Add(part, "Vent_Leaf", part.Base);
                    }
                    else Add(part, part.Kind.ToString(), part.Base);
                    bool ridge = part.Kind == Pane.Ridge;
                    int end = After[side];
                    if (Glazing.Ends(world, c, end)) Add(part, ridge ? "Ridge_Gable" : "Roof_Gable", part.Base);
                    if (Glazing.Ends(world, c, end ^ 1)) Add(part, ridge ? "Ridge_Gable" : "Roof_Gable_Mirrored", ridge ? At(c, side ^ 1) : part.Base);
                    break;
            }
            Light(part);
            parts[c] = part;
            all.Add(part);
            if (part.Leaf == null) return;
            Place(part);
            if (part.Swung != (part.Open ? 1f : 0f)) swinging.Add(part);
        }

        static Matrix4x4 At(Cell c, int side) => Matrix4x4.TRS(new Vector3(c.X + 0.5f, c.Y, c.Z + 0.5f), Quaternion.Euler(0f, Turns[side], 0f), Vector3.one);

        Piece Add(Part part, string name, Matrix4x4 place)
        {
            Shape shape = Made(name);
            var piece = new Piece { Of = part, Shape = shape, Place = place };
            shape.Pieces.Add(piece);
            part.Pieces.Add(piece);
            return piece;
        }

        void Remove(Cell c)
        {
            if (!parts.TryGetValue(c, out Part part)) return;
            parts.Remove(c);
            all.Remove(part);
            swinging.Remove(part);
            foreach (Piece piece in part.Pieces) piece.Shape.Pieces.Remove(piece);
        }

        void Vanish(Predicate<Cell> there)
        {
            if (this == null) return;
            some.Clear();
            foreach (Cell c in parts.Keys)
                if (there(c)) some.Add(c);
            foreach (Cell c in some) Remove(c);
        }

        /// <summary>Corners and gables hang on what stands beside. A leaf on its way goes on from where it is.</summary>
        void Again(Cell c)
        {
            if (!parts.TryGetValue(c, out Part part)) return;
            Pane kind = part.Kind;
            float swung = part.Swung;
            Remove(c);
            if (Glazing.IsAt(run.World, c)) Appear(c, Glazing.PartOf(run.World.Look(c)) == kind ? swung : -1f);
        }

        void OnChanged(Cell c, Block old, Block now)
        {
            if (old == Block.Glazing && now == Block.Glazing) Again(c);
            else if (old == Block.Glazing) Remove(c);
            else if (now == Block.Glazing) Appear(c);
            if (parts.Count == 0) return;
            foreach (Cell side in Cell.Sideways) Again(c + side);
        }

        void OnCame(int x, int z)
        {
            if (parts.Count == 0) return;
            some.Clear();
            foreach (Cell c in parts.Keys)
                foreach (Cell side in Cell.Sideways)
                {
                    Cell next = c + side;
                    if (next.X >> 4 != x || next.Z >> 4 != z || c.X >> 4 == x && c.Z >> 4 == z) continue;
                    some.Add(c);
                    break;
                }
            foreach (Cell c in some) Again(c);
        }

        // ---- Shapes

        Shape Made(string name)
        {
            if (shapes.TryGetValue(name, out Shape shape)) return shape;
            GameObject copy = Instantiate(Art.Load<GameObject>(Folder + name));
            copy.transform.position = Vector3.zero;
            MeshFilter[] found = copy.GetComponentsInChildren<MeshFilter>(true);
            // A file with a single mesh gives it the name of the file.
            MeshFilter frame = found.Length == 1 ? found[0] : Array.Find(found, one => one.name == "Frame"), pane = found.Length == 1 ? null : Array.Find(found, one => one.name == "Glass");
            shape = new Shape { Frame = TreesView.Straight(frame, 0f), Glass = pane ? TreesView.Straight(pane, 0f) : null };
            Destroy(copy);
            return shapes[name] = shape;
        }

        /// <summary>Doors turn about their upright edge, vents are lifted by their upper one.</summary>
        static void Place(Part part)
        {
            float far = Mathf.SmoothStep(0f, 1f, part.Swung);
            bool door = part.Kind == Pane.Door;
            Vector3 hinge = (door ? new Vector3(13f, 0f, 14f) : new Vector3(-12f, 32f, 0f)) / 32f;
            Quaternion turn = door ? Quaternion.Euler(0f, 90f * far, 0f) : Quaternion.Euler(0f, 0f, 35f * far);
            part.Leaf.Place = part.Base * Matrix4x4.Translate(hinge) * Matrix4x4.Rotate(turn) * Matrix4x4.Translate(-hinge);
        }

        // ---- In the hand

        /// <summary>Whether something is drawn with the looks of greenhouses and must keep them.</summary>
        internal bool IsLook(Material other) => other && (other == look || other == glass);

        /// <summary>A part to hold, or null for other things. One is made for each and copied.</summary>
        internal GameObject Model(Block item)
        {
            if (!Glazing.IsItem(item)) return null;
            Pane kind = Glazing.PartOf(item);
            if (held.TryGetValue(kind, out GameObject known)) return known;
            var made = new GameObject("Held " + kind);
            made.transform.SetParent(transform, false);
            string[] names = kind == Pane.Door || kind == Pane.Vent ? new[] { kind + "_Frame", kind + "_Leaf" } : new[] { kind.ToString() };
            foreach (string name in names)
            {
                Shape shape = Made(name);
                Put(made, shape.Frame, look);
                if (shape.Glass) Put(made, shape.Glass, glass);
            }
            made.SetActive(false);
            return held[kind] = made;
        }

        static void Put(GameObject parent, Mesh mesh, Material material)
        {
            var part = new GameObject("Part");
            part.transform.SetParent(parent.transform, false);
            // The pane looks at the player; roofs rise away.
            part.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        // ---- The picture

        void Light(Part part)
        {
            float sky = run.Light.Sky(part.Cell) / (float)LightMap.Max, lamp = run.Light.Lamp(part.Cell) / (float)LightMap.Max;
            part.Light = new Vector4(sky, lamp, sky, lamp);
        }

        internal void Draw(Vector3 eyes)
        {
            if (all.Count == 0) return;
            for (int i = swinging.Count - 1; i >= 0; i--)
            {
                Part part = swinging[i];
                float goal = part.Open ? 1f : 0f;
                part.Swung = Mathf.MoveTowards(part.Swung, goal, Time.deltaTime / Swing);
                Place(part);
                if (part.Swung == goal) swinging.RemoveAt(i);
            }
            // A part of them in every picture: lamps are put down and taken away.
            for (int i = Mathf.Min(all.Count, 24 + all.Count / 24); i > 0; i--)
            {
                nextLit = (nextLit + 1) % all.Count;
                Part part = all[nextLit];
                Light(part);
                part.Shown = view.Drawn(part.Cell);
            }
            GeometryUtility.CalculateFrustumPlanes(Camera.main, planes);
            float sight = Settings.Now.Sight;
            var wide = new Bounds(eyes, Vector3.one * (sight * 2f + 8f));
            foreach (Shape shape in shapes.Values)
            {
                int count = 0;
                foreach (Piece piece in shape.Pieces)
                {
                    Part part = piece.Of;
                    if (!part.Shown || (part.Middle - eyes).sqrMagnitude > sight * sight || !IsSeen(part.Middle)) continue;
                    (places[count], cells[count]) = (piece.Place, part.Light);
                    if (++count < AtOnce) continue;
                    Flush(shape, count, wide);
                    count = 0;
                }
                Flush(shape, count, wide);
            }
        }

        /// <summary>A little more than the part itself, for the shadow that it throws.</summary>
        bool IsSeen(Vector3 middle)
        {
            foreach (Plane plane in planes)
                if (plane.GetDistanceToPoint(middle) < -4f) return false;
            return true;
        }

        void Flush(Shape shape, int count, Bounds wide)
        {
            if (count == 0) return;
            properties.SetVectorArray(CellsId, cells);
            properties.SetVectorArray(StandId, stands);
            Graphics.RenderMeshInstanced(new RenderParams(look) { matProps = properties, worldBounds = wide, receiveShadows = true, shadowCastingMode = ShadowCastingMode.On }, shape.Frame, 0, places, count);
            if (shape.Glass) Graphics.RenderMeshInstanced(new RenderParams(glass) { matProps = properties, worldBounds = wide, receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off }, shape.Glass, 0, places, count);
        }
    }
}
