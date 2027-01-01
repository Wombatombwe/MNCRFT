using System;
using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace Glubina
{
    /// <summary>
    /// Draws the trees: all of one shape in one go, each with its own place, turn and light. Felled ones fall, lie for a while
    /// and go. The shapes were grown by tools/BlenderScripts/trees.py, eight of every kind at every age, and once more rough, for who is far away.
    /// </summary>
    public sealed class TreesView : MonoBehaviour
    {
        const string Folder = "Trees/";
        const int AtOnce = 256;
        /// <summary>Seconds a felled tree lies there, and until it has sunk away.</summary>
        const float Lies = 5f, Sinks = 1.6f;

        static readonly int CellsId = Shader.PropertyToID("_Cells"), HurtId = Shader.PropertyToID("_TreeHurt"), HurtWayId = Shader.PropertyToID("_TreeHurtWay"), StandId = Shader.PropertyToID("_Stand");

        /// <summary>One shape of a kind at one age. The upper part turns about the cut, the stump stands on the ground. A sapling has no stump.</summary>
        sealed class Shape
        {
            /// <summary>How high above the foot the upper part begins.</summary>
            public Matrix4x4 Lift;
            public Mesh Upper, Stump;
            /// <summary>The whole tree once more with a fourth of the triangles, and from how many metres on it is drawn. Saplings have none.</summary>
            public Mesh Far;
            public float FarFrom = float.PositiveInfinity;
            public float Tall, Reach;
            public Material Look;
            public readonly List<Tree> Standing = new List<Tree>(), Stumps = new List<Tree>();
        }

        sealed class Tree
        {
            public Cell Foot;
            public TreeKind Kind;
            public TreeAge Age;
            public Shape Shape;
            public bool Felled;
            public Vector3 At;
            public Quaternion Turn;
            public Vector4 Light, Stand;
            /// <summary>The land it stands on is drawn.</summary>
            public bool Shown;
        }

        sealed class Falling
        {
            public Tree Tree;
            public Vector3 Way;
            public float Time, Rest;
            public bool Cracked, Hit;
        }

        readonly Dictionary<(TreeKind, TreeAge), Shape[]> shapes = new Dictionary<(TreeKind, TreeAge), Shape[]>();
        /// <summary>All ages of a kind are painted with one picture.</summary>
        readonly Dictionary<TreeKind, Material> looks = new Dictionary<TreeKind, Material>();
        /// <summary>Saplings and the branch as they are held: hidden, and copied when they are wanted.</summary>
        readonly Dictionary<Block, GameObject> held = new Dictionary<Block, GameObject>();
        readonly Dictionary<Cell, Tree> trees = new Dictionary<Cell, Tree>();
        readonly List<Tree> all = new List<Tree>();
        readonly List<Falling> falling = new List<Falling>();
        readonly Stack<Falling> pool = new Stack<Falling>();
        readonly List<Cell> gone = new List<Cell>();

        /// <summary>Trees that are drawn in one go.</summary>
        sealed class Batch
        {
            public readonly Matrix4x4[] Places = new Matrix4x4[AtOnce];
            public readonly Vector4[] Cells = new Vector4[AtOnce], Stands = new Vector4[AtOnce];
            public int Count;
        }

        readonly Batch near = new Batch(), behind = new Batch(), far = new Batch(), farBehind = new Batch();
        MaterialPropertyBlock properties;
        readonly Plane[] planes = new Plane[6];

        Run run;
        WorldView view;
        Action<string, Vector3, float> sound;
        int nextLit;
        Cell? shaken, struck;
        /// <summary>From where the one that is being felled is hit: as long as it is the same cell, the gash stays where it is.</summary>
        float struckFrom;
        float shake;

        /// <summary>For tests.</summary>
        internal int Count => trees.Count;
        internal int FallingNow => falling.Count;
        /// <summary>Triangles of one shape as it stands near by and far away.</summary>
        internal (int near, int far) Triangles(TreeKind kind, TreeAge age, int shape)
        {
            Shape one = Family(kind, age)[shape];
            return ((int)(one.Upper.GetIndexCount(0) + (one.Stump ? one.Stump.GetIndexCount(0) : 0)) / 3, one.Far ? (int)one.Far.GetIndexCount(0) / 3 : 0);
        }

        internal void Show(Run newRun, WorldView newView, Action<string, Vector3, float> play)
        {
            (run, view, sound) = (newRun, newView, play);
            properties = new MaterialPropertyBlock();
            Shader.SetGlobalTexture("_TreeCracks", Art.Load<Texture2D>(Folder + "T_Tree_Cracks"));
            Shader.SetGlobalVector(HurtId, Vector4.zero);
            run.World.Follow(IsFoot, Appear, Vanish);
            run.World.Changed += OnChanged;
            run.World.TreeFell += OnFell;
        }

        void OnDestroy()
        {
            if (run != null)
            {
                run.World.Changed -= OnChanged;
                run.World.TreeFell -= OnFell;
            }
            foreach (Material look in looks.Values) Destroy(look);
            foreach (GameObject thing in held.Values)
            {
                if (!thing) continue;
                Destroy(thing.GetComponentInChildren<MeshFilter>(true).sharedMesh);
                Destroy(thing);
            }
            foreach (Shape[] kind in shapes.Values)
                foreach (Shape shape in kind)
                {
                    Destroy(shape.Upper);
                    if (shape.Far) Destroy(shape.Far);
                    if (shape.Stump) Destroy(shape.Stump);
                }
        }

        static bool IsFoot(Block block) => block == Block.Tree || block == Block.Stump || block == Block.Sapling;

        // ---- Which there are

        void Appear(Cell c, Block block)
        {
            if (this == null || trees.ContainsKey(c)) return;
            ushort look = run.World.Look(c);
            Tree tree = Make(c, Trees.KindOf(look), block == Block.Sapling ? TreeAge.Sapling : Trees.AgeOf(look));
            if (tree == null) return;
            tree.Felled = block == Block.Stump;
            (tree.Felled ? tree.Shape.Stumps : tree.Shape.Standing).Add(tree);
            trees[c] = tree;
            all.Add(tree);
            Light(tree);
        }

        Tree Make(Cell c, TreeKind kind, TreeAge age)
        {
            Shape[] family = Family(kind, age);
            if (family.Length == 0) return null;
            Shape shape = family[Trees.ShapeAt(c) % family.Length];
            return new Tree
            {
                Foot = c, Kind = kind, Age = age, Shape = shape, At = new Vector3(c.X + 0.5f, c.Y, c.Z + 0.5f), Turn = Quaternion.Euler(0f, Trees.TurnAt(c), 0f),
                Stand = new Vector4(c.Y, shape.Tall, Trees.TurnAt(c) * Mathf.Deg2Rad + c.X * 0.17f + c.Z * 0.11f, 1f)
            };
        }

        void Remove(Cell c)
        {
            if (!trees.TryGetValue(c, out Tree tree)) return;
            trees.Remove(c);
            (tree.Felled ? tree.Shape.Stumps : tree.Shape.Standing).Remove(tree);
            all.Remove(tree);
        }

        void Vanish(Predicate<Cell> there)
        {
            if (this == null) return;
            gone.Clear();
            foreach (Cell c in trees.Keys)
                if (there(c)) gone.Add(c);
            foreach (Cell c in gone) Remove(c);
        }

        void OnChanged(Cell c, Block old, Block now)
        {
            if (IsFoot(old)) Remove(c);
            if (IsFoot(now)) Appear(c, now);
        }

        void OnFell(Fall fall)
        {
            if (Camera.main && Vector3.Distance(Camera.main.transform.position, WorldView.Centre(fall.Foot)) > Settings.Now.Sight) return;
            Tree tree = Make(fall.Foot, fall.Kind, fall.Age);
            if (tree == null) return;
            Light(tree);
            tree.Shown = true;
            Falling one = pool.Count > 0 ? pool.Pop() : new Falling();
            one.Tree = tree;
            one.Way = new Vector3(fall.X, 0f, fall.Z);
            one.Time = 0f;
            one.Cracked = one.Hit = false;
            one.Rest = Trees.Rest(run.World, fall.Foot, fall.X, fall.Z, Mathf.Max(2f, tree.Shape.Tall * 0.75f));
            falling.Add(one);
            shaken = null;
        }

        /// <summary>A blow makes the tree tremble and leaves a gash where it is hit; the more it has had, the more.</summary>
        internal void Shake(Cell c, float progress, Vector3 from)
        {
            Cell foot = Trees.Foot(run.World, c);
            shaken = foot;
            shake = progress;
            if (!trees.TryGetValue(foot, out Tree tree)) return;
            if (!struck.HasValue || !struck.Value.Equals(c)) struckFrom = Mathf.Atan2(from.x - tree.At.x, from.z - tree.At.z);
            struck = c;
            bool sapling = tree.Age == TreeAge.Sapling;
            // A stump is low, and so is a sapling. All heights lie on the grid of the bark.
            float high = c.Y + (sapling ? 0.25f : tree.Felled ? 0.375f : 0.5f);
            Shader.SetGlobalVector(HurtId, new Vector4(tree.At.x, high, tree.At.z, progress));
            Shader.SetGlobalVector(HurtWayId, new Vector4(struckFrom, Mathf.Max(0.2f, Trees.Info(tree.Kind, tree.Age).Half), sapling ? 1f : 0f, 0f));
        }

        // ---- Shapes

        Material Look(TreeKind kind)
        {
            if (looks.TryGetValue(kind, out Material look)) return look;
            string name = "Tree_" + kind;
            // A copy of the material in the project: without that one the build would leave out the way to draw many at once.
            look = new Material(Art.Load<Material>("M_Tree")) { name = name, enableInstancing = true };
            look.SetTexture("_BaseMap", Art.Load<Texture2D>(Folder + "T_" + name));
            look.SetTexture("_EmissionMap", Art.Load<Texture2D>(Folder + "T_" + name + "_Emission"));
            return looks[kind] = look;
        }

        Shape[] Family(TreeKind kind, TreeAge age)
        {
            // Small ones for ever have only one age.
            if (Trees.IsSmall(kind)) age = TreeAge.Grown;
            if (shapes.TryGetValue((kind, age), out Shape[] family)) return family;
            string name = "Tree_" + kind + (age == TreeAge.Grown ? "" : "_" + age);
            GameObject model = Art.Load<GameObject>(Folder + name);
            if (!model) return shapes[(kind, age)] = Array.Empty<Shape>();
            Material look = Look(kind);
            bool whole = age == TreeAge.Sapling;
            float cut = whole ? 0f : Trees.Cut;
            // Whatever axes the file gave its parts: they are laid straight here, once. With a single thing in the file the turn is
            // that of the model itself, so it must stay.
            GameObject copy = Instantiate(model);
            copy.transform.position = Vector3.zero;
            var made = new List<Shape>();
            MeshFilter[] parts = copy.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 1; ; i++)
            {
                MeshFilter upper = Array.Find(parts, part => part.name == (whole ? "Sapling_" : "Upper_") + i), stump = Array.Find(parts, part => part.name == "Stump_" + i);
                if (!upper || !stump && !whole) break;
                var shape = new Shape { Look = look, Upper = Straight(upper, cut), Stump = whole ? null : Straight(stump, 0f), Lift = Matrix4x4.Translate(Vector3.up * cut) };
                Bounds bounds = shape.Upper.bounds;
                shape.Tall = bounds.max.y + cut;
                shape.Reach = Mathf.Max(shape.Tall, bounds.extents.x + Mathf.Abs(bounds.center.x), bounds.extents.z + Mathf.Abs(bounds.center.z)) * 0.5f + 1f;
                made.Add(shape);
            }
            Destroy(copy);
            if (!whole) Rough(kind, age, made);
            if (made.Count != Trees.Shapes) Debug.LogError($"{name} has {made.Count} shapes, not {Trees.Shapes}");
            return shapes[(kind, age)] = made.ToArray();
        }

        static void Rough(TreeKind kind, TreeAge age, List<Shape> family)
        {
            GameObject model = Art.Load<GameObject>($"{Folder}Tree_{kind}_Far");
            if (!model) return;
            GameObject copy = Instantiate(model);
            copy.transform.position = Vector3.zero;
            MeshFilter[] parts = copy.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < family.Count; i++)
            {
                string name = $"{age}_{i + 1}";
                MeshFilter part = Array.Find(parts, one => one.name == name);
                if (!part) continue;
                family[i].Far = Straight(part, 0f);
                // The larger it is, the longer one can tell.
                family[i].FarFrom = Mathf.Clamp(family[i].Tall * 8f, 32f, 72f);
            }
            Destroy(copy);
        }

        /// <summary>A part as it stands in its file, whatever axes that has, in a mesh of its own.</summary>
        internal static Mesh Straight(MeshFilter part, float down)
        {
            Mesh from = part.sharedMesh;
            Matrix4x4 place = Matrix4x4.Translate(Vector3.down * down) * part.transform.localToWorldMatrix;
            Vector3[] corners = from.vertices, normals = from.normals;
            for (int i = 0; i < corners.Length; i++)
            {
                corners[i] = place.MultiplyPoint3x4(corners[i]);
                normals[i] = place.MultiplyVector(normals[i]).normalized;
            }
            var mesh = new Mesh { name = from.name, indexFormat = from.indexFormat, vertices = corners, normals = normals, uv = from.uv, colors32 = from.colors32 };
            int[] triangles = from.triangles;
            if (place.determinant < 0f)
                for (int i = 0; i < triangles.Length; i += 3) (triangles[i], triangles[i + 1]) = (triangles[i + 1], triangles[i]);
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---- In the hand

        /// <summary>Whether something is drawn with the look of a tree and must keep it.</summary>
        internal bool IsLook(Material look) => look && looks.ContainsValue(look);

        /// <summary>A sapling or a branch to hold, or null for other things. One is made for each and copied.</summary>
        internal GameObject Model(Block item)
        {
            if (item != Block.Branch && !Blocks.IsSapling(item)) return null;
            if (held.TryGetValue(item, out GameObject known)) return known;
            Mesh mesh;
            TreeKind kind = TreeKind.Oak;
            if (item == Block.Branch)
            {
                // It wears the bark and the leaves of the oak, whatever it comes from.
                GameObject copy = Instantiate(Art.Load<GameObject>(Folder + "Item_Branch"));
                copy.transform.position = Vector3.zero;
                mesh = Straight(copy.GetComponentInChildren<MeshFilter>(true), 0f);
                Destroy(copy);
            }
            else
            {
                Shape[] family = Family(kind = Trees.KindOf(item), TreeAge.Sapling);
                if (family.Length == 0) return null;
                mesh = Instantiate(family[0].Upper);
            }
            // Leaves before the eyes would thin out, and there is no wind in the hand.
            Color32[] colours = mesh.colors32;
            for (int i = 0; i < colours.Length; i++) colours[i].r = colours[i].b = 0;
            mesh.colors32 = colours;
            var made = new GameObject("Held " + item);
            made.transform.SetParent(transform, false);
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            made.AddComponent<MeshRenderer>().sharedMaterial = Look(kind);
            made.SetActive(false);
            return held[item] = made;
        }

        internal static void LightUp(MaterialPropertyBlock properties, float sky, float lamp)
        {
            properties.SetVector(CellsId, new Vector4(sky, lamp, sky, lamp));
            properties.SetVector(StandId, new Vector4(0f, 1f, 0f, 0f));
        }

        // ---- Light

        void Light(Tree tree)
        {
            (float sky, float lamp) low = At(tree.Foot.Up), high = At(tree.Foot + new Cell(0, Mathf.Max(2, Mathf.RoundToInt(tree.Shape.Tall * 0.65f)), 0));
            tree.Light = new Vector4(low.sky, low.lamp, high.sky, high.lamp);

            // The brightest around the trunk: it stands in the shade of itself.
            (float, float) At(Cell c)
            {
                int sky = run.Light.Sky(c), lamp = run.Light.Lamp(c);
                foreach (Cell side in Cell.Sideways)
                {
                    sky = Mathf.Max(sky, run.Light.Sky(c + side));
                    lamp = Mathf.Max(lamp, run.Light.Lamp(c + side));
                }
                return (sky / (float)LightMap.Max, lamp / (float)LightMap.Max);
            }
        }

        // ---- The picture

        internal void Draw(Vector3 from, float seconds)
        {
            // A part of them in every picture: lamps are put down and taken away.
            for (int i = Mathf.Min(all.Count, 24 + all.Count / 24); i > 0; i--)
            {
                nextLit = (nextLit + 1) % all.Count;
                Tree tree = all[nextLit];
                Light(tree);
                tree.Shown = view.Drawn(tree.Foot);
            }
            if (!shaken.HasValue)
            {
                if (struck.HasValue) Shader.SetGlobalVector(HurtId, Vector4.zero);
                struck = null;
            }
            Camera eye = Camera.main;
            GeometryUtility.CalculateFrustumPlanes(eye, planes);
            Vector3 eyes = eye.transform.position;
            float sight = Settings.Now.Sight + 8f, shade = QualitySettings.shadowDistance;
            if (GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset pipeline) shade = pipeline.shadowDistance;
            var wide = new Bounds(eyes, Vector3.one * (sight * 2f + 60f));
            foreach (Shape[] family in shapes.Values)
                foreach (Shape shape in family)
                {
                    if (shape.Standing.Count > 0) Gather(shape, shape.Standing, true);
                    if (shape.Stumps.Count > 0) Gather(shape, shape.Stumps, false);
                }
            for (int i = falling.Count - 1; i >= 0; i--) Drop(i, seconds, wide);
            shaken = null;

            void Gather(Shape shape, List<Tree> some, bool standing)
            {
                foreach (Tree tree in some)
                {
                    if (!tree.Shown) continue;
                    float away = Vector3.Distance(tree.At, eyes);
                    if (away > sight) continue;
                    bool seen = Seen(tree.At + Vector3.up * shape.Tall * 0.5f, shape.Reach), casts = away < shade + shape.Tall;
                    if (!seen && !casts) continue;
                    bool rough = standing && away > shape.FarFrom;
                    Batch batch = seen ? rough ? far : near : rough ? farBehind : behind;
                    batch.Places[batch.Count] = Matrix4x4.TRS(tree.At, shaken.HasValue && shaken.Value.Equals(tree.Foot) ? Trembling() * tree.Turn : tree.Turn, Vector3.one);
                    batch.Cells[batch.Count] = tree.Light;
                    batch.Stands[batch.Count] = tree.Stand;
                    if (++batch.Count == AtOnce) Flush(shape, batch, standing, wide);
                }
                Flush(shape, near, standing, wide);
                Flush(shape, far, standing, wide);
                Flush(shape, behind, standing, wide);
                Flush(shape, farBehind, standing, wide);
            }
        }

        bool Seen(Vector3 middle, float reach)
        {
            foreach (Plane plane in planes)
                if (plane.GetDistanceToPoint(middle) < -reach) return false;
            return true;
        }

        Quaternion Trembling() => Quaternion.Euler(Mathf.Sin(Time.time * 41f) * (0.15f + shake * 0.7f), 0f, Mathf.Sin(Time.time * 33f) * (0.15f + shake * 0.7f));

        void Flush(Shape shape, Batch batch, bool standing, Bounds wide)
        {
            if (batch.Count == 0) return;
            properties.SetVectorArray(CellsId, batch.Cells);
            properties.SetVectorArray(StandId, batch.Stands);
            var parameters = new RenderParams(shape.Look)
            {
                matProps = properties, worldBounds = wide, receiveShadows = true,
                shadowCastingMode = batch == behind || batch == farBehind ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On
            };
            bool rough = batch == far || batch == farBehind;
            if (rough) Graphics.RenderMeshInstanced(parameters, shape.Far, 0, batch.Places, batch.Count);
            else if (shape.Stump) Graphics.RenderMeshInstanced(parameters, shape.Stump, 0, batch.Places, batch.Count);
            if (standing && !rough)
            {
                for (int i = 0; i < batch.Count; i++) batch.Places[i] *= shape.Lift;
                Graphics.RenderMeshInstanced(parameters, shape.Upper, 0, batch.Places, batch.Count);
            }
            batch.Count = 0;
        }

        // ---- The fall

        void Drop(int i, float seconds, Bounds wide)
        {
            Falling one = falling[i];
            Tree tree = one.Tree;
            one.Time += seconds;
            Vector3 cut = tree.At + Vector3.up * Trees.Cut;
            if (!one.Cracked)
            {
                one.Cracked = true;
                sound?.Invoke("break", cut, 1f);
                sound?.Invoke("creak", cut, 1f);
                view.Burst(tree.Foot, Trees.Info(tree.Kind).Wood, 20);
            }
            float lean = Trees.Lean(one.Time, one.Rest);
            Quaternion over = Quaternion.AngleAxis(lean, new Vector3(one.Way.z, 0f, -one.Way.x));
            if (!one.Hit && one.Time >= Trees.HitTime)
            {
                one.Hit = true;
                sound?.Invoke("slam", cut + over * Vector3.up * (tree.Shape.Tall * 0.5f), 1f);
                Scatter(tree, cut, over);
            }
            if (one.Time > Lies + Sinks)
            {
                one.Tree = null;
                pool.Push(one);
                falling.RemoveAt(i);
                return;
            }
            // Torn off it slides a little forward from the stump and down beside it.
            float part = Mathf.Clamp01(lean / 88f), sunk = Mathf.Clamp01((one.Time - Lies) / Sinks);
            Vector3 at = cut + one.Way * (0.12f * part) + Vector3.down * (0.18f * part * part + sunk * sunk * 2.2f);
            near.Places[0] = Matrix4x4.TRS(at, over * tree.Turn, Vector3.one);
            near.Cells[0] = tree.Light;
            Vector4 stand = tree.Stand;
            stand.w = 1f + Mathf.Clamp01(1f - Mathf.Abs(one.Time - Trees.HitTime) * 2f) * 3f;
            near.Stands[0] = stand;
            properties.SetVectorArray(CellsId, near.Cells);
            properties.SetVectorArray(StandId, near.Stands);
            Graphics.RenderMeshInstanced(new RenderParams(tree.Shape.Look) { matProps = properties, worldBounds = wide, receiveShadows = true, shadowCastingMode = ShadowCastingMode.On }, tree.Shape.Upper, 0, near.Places, 1);
        }

        /// <summary>Leaves and splinters where the crown has struck.</summary>
        void Scatter(Tree tree, Vector3 cut, Quaternion over)
        {
            Block leaves = LeavesOf(tree.Kind), wood = Trees.Info(tree.Kind).Wood;
            for (float up = 1f; up < tree.Shape.Tall - Trees.Cut; up += 0.8f)
            {
                Vector3 at = cut + over * Vector3.up * up + Random.insideUnitSphere * 0.5f;
                view.Burst(new Cell(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y), Mathf.FloorToInt(at.z)), up > tree.Shape.Tall * 0.35f && leaves != Block.Air ? leaves : wood, 9);
            }
        }

        internal static Block LeavesOf(TreeKind kind)
        {
            switch (kind)
            {
                case TreeKind.GoldOak:
                case TreeKind.GoldBirch: return Block.GoldLeaves;
                case TreeKind.Maple: return Block.RedLeaves;
                case TreeKind.Cherry:
                case TreeKind.YoungCherry: return Block.Blossom;
                case TreeKind.Acacia: return Block.AcaciaLeaves;
                case TreeKind.Spruce:
                case TreeKind.SnowSpruce:
                case TreeKind.Redwood: return Block.Needles;
                case TreeKind.Palm: return Block.PalmLeaves;
                case TreeKind.Cactus:
                case TreeKind.DeadTree:
                case TreeKind.BurntTree: return Block.Air;
                default: return Block.Leaves;
            }
        }
    }
}
