using System;
using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>
    /// Draws bushes and mushrooms: all of one shape in one go, in the wind and the light of their cells. The shapes were made by
    /// tools/BlenderScripts/wild.py, six of each; bushes have a rough one too, for who is far away. They wear the look of the trees.
    /// </summary>
    public sealed class WildView : MonoBehaviour
    {
        const string Folder = "Wild/";
        internal const int Looks = 6;
        const int AtOnce = 256;
        /// <summary>From here on they are not drawn, and from there on bushes are rough, in metres.</summary>
        const float BushSeen = 96f, MushroomSeen = 40f, BushFar = 26f;

        static readonly int CellsId = Shader.PropertyToID("_Cells"), StandId = Shader.PropertyToID("_Stand");

        sealed class Shape
        {
            public Mesh Mesh, Far;
            public float Tall, Seen;
            public readonly List<Plant> Plants = new List<Plant>();
        }

        sealed class Plant
        {
            public Cell Cell;
            public Shape Shape;
            public Matrix4x4 Place;
            public Vector4 Light, Stand;
            /// <summary>The land it stands on is drawn.</summary>
            public bool Shown;
        }

        sealed class Batch
        {
            public readonly Matrix4x4[] Places = new Matrix4x4[AtOnce];
            public readonly Vector4[] Cells = new Vector4[AtOnce], Stands = new Vector4[AtOnce];
            public int Count;
        }

        readonly Dictionary<Block, Shape[]> shapes = new Dictionary<Block, Shape[]>();
        readonly Dictionary<Cell, Plant> plants = new Dictionary<Cell, Plant>();
        readonly List<Plant> all = new List<Plant>();
        readonly List<Cell> gone = new List<Cell>();
        /// <summary>As they are held: hidden, and copied when they are wanted.</summary>
        readonly Dictionary<Block, GameObject> held = new Dictionary<Block, GameObject>();
        readonly Batch near = new Batch(), far = new Batch();
        readonly Plane[] planes = new Plane[6];

        Run run;
        WorldView view;
        Material look;
        MaterialPropertyBlock properties;
        int nextLit;

        /// <summary>For tests.</summary>
        internal int Count => plants.Count;
        internal (int near, int far) Triangles(Block block, int shape)
        {
            Shape one = Family(block)[shape];
            return ((int)one.Mesh.GetIndexCount(0) / 3, one.Far ? (int)one.Far.GetIndexCount(0) / 3 : 0);
        }

        internal void Show(Run newRun, WorldView newView)
        {
            (run, view) = (newRun, newView);
            properties = new MaterialPropertyBlock();
            // A copy of the material in the project: without that one the build would leave out the way to draw many at once.
            look = new Material(Art.Load<Material>("M_Tree")) { name = "Wild", enableInstancing = true };
            look.SetTexture("_BaseMap", Art.Load<Texture2D>(Folder + "T_Wild"));
            look.SetTexture("_EmissionMap", Art.Load<Texture2D>(Folder + "T_Wild_Emission"));
            run.World.Follow(Blocks.IsPlant, Appear, Vanish);
            run.World.Changed += OnChanged;
        }

        void OnDestroy()
        {
            if (run != null) run.World.Changed -= OnChanged;
            Destroy(look);
            foreach (GameObject thing in held.Values)
            {
                if (!thing) continue;
                Destroy(thing.GetComponent<MeshFilter>().sharedMesh);
                Destroy(thing);
            }
            foreach (Shape[] family in shapes.Values)
                foreach (Shape shape in family)
                {
                    Destroy(shape.Mesh);
                    if (shape.Far) Destroy(shape.Far);
                }
        }

        // ---- Which there are

        void Appear(Cell c, Block block)
        {
            if (this == null || plants.ContainsKey(c)) return;
            Shape[] family = Family(block);
            if (family.Length == 0) return;
            // By its place alone: with berries and without it is the same bush.
            Shape shape = family[Mathf.Abs(c.X * 7 + c.Y * 5 + c.Z * 11 + Trees.ShapeAt(c)) % family.Length];
            var plant = new Plant
            {
                Cell = c, Shape = shape, Shown = true,
                Place = Matrix4x4.TRS(new Vector3(c.X + 0.5f, c.Y, c.Z + 0.5f), Quaternion.Euler(0f, Trees.TurnAt(c), 0f), Vector3.one),
                Stand = new Vector4(c.Y, shape.Tall, c.X * 0.37f + c.Z * 0.21f, 1f)
            };
            Light(plant);
            plants[c] = plant;
            shape.Plants.Add(plant);
            all.Add(plant);
        }

        void Remove(Cell c)
        {
            if (!plants.TryGetValue(c, out Plant plant)) return;
            plants.Remove(c);
            plant.Shape.Plants.Remove(plant);
            all.Remove(plant);
        }

        void Vanish(Predicate<Cell> there)
        {
            if (this == null) return;
            gone.Clear();
            foreach (Cell c in plants.Keys)
                if (there(c)) gone.Add(c);
            foreach (Cell c in gone) Remove(c);
        }

        void OnChanged(Cell c, Block old, Block now)
        {
            if (Blocks.IsPlant(old)) Remove(c);
            if (Blocks.IsPlant(now)) Appear(c, now);
        }

        // ---- Shapes

        Shape[] Family(Block block)
        {
            if (shapes.TryGetValue(block, out Shape[] family)) return family;
            GameObject model = Art.Load<GameObject>(Folder + block);
            if (!model) return shapes[block] = Array.Empty<Shape>();
            GameObject copy = Instantiate(model);
            copy.transform.position = Vector3.zero;
            var made = new List<Shape>();
            MeshFilter[] parts = copy.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 1; i <= Looks; i++)
            {
                Mesh mesh = Part("Look_" + i);
                if (mesh) made.Add(new Shape { Mesh = mesh, Far = Part("Far_" + i), Tall = mesh.bounds.max.y, Seen = block == Block.Mushroom ? MushroomSeen : BushSeen });
            }
            Destroy(copy);
            if (made.Count != Looks) Debug.LogError($"{block} has {made.Count} shapes, not {Looks}");
            return shapes[block] = made.ToArray();

            Mesh Part(string name)
            {
                MeshFilter part = Array.Find(parts, one => one.name == name);
                if (!part) return null;
                Mesh mesh = TreesView.Straight(part, 0f);
                // Leaves of trees thin out before the eyes. These lie at the feet, and there they must stay whole: half a leaf does.
                Color32[] colours = mesh.colors32;
                for (int k = 0; k < colours.Length; k++) colours[k].b = (byte)Mathf.Min(colours[k].b, 120);
                mesh.colors32 = colours;
                return mesh;
            }
        }

        // ---- In the hand

        /// <summary>Whether something is drawn with the look of these and must keep it.</summary>
        internal bool IsLook(Material other) => other && other == look;

        /// <summary>A bush or a mushroom to hold, or null for other things. One is made for each and copied.</summary>
        internal GameObject Model(Block item)
        {
            if (!Blocks.IsPlant(item)) return null;
            if (held.TryGetValue(item, out GameObject known)) return known;
            Shape[] family = Family(item);
            if (family.Length == 0) return null;
            Mesh mesh = Instantiate(family[0].Mesh);
            // No wind in the hand.
            Color32[] colours = mesh.colors32;
            for (int i = 0; i < colours.Length; i++) colours[i].r = colours[i].b = 0;
            mesh.colors32 = colours;
            var made = new GameObject("Held " + item);
            made.transform.SetParent(transform, false);
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            made.AddComponent<MeshRenderer>().sharedMaterial = look;
            made.SetActive(false);
            return held[item] = made;
        }

        // ---- The picture

        void Light(Plant plant)
        {
            // Their cells let light through, so its own is the right one.
            float sky = run.Light.Sky(plant.Cell) / (float)LightMap.Max, lamp = run.Light.Lamp(plant.Cell) / (float)LightMap.Max;
            plant.Light = new Vector4(sky, lamp, sky, lamp);
        }

        internal void Draw(Vector3 eyes)
        {
            if (all.Count == 0) return;
            // A part of them in every picture: lamps are put down and taken away.
            for (int i = Mathf.Min(all.Count, 24 + all.Count / 24); i > 0; i--)
            {
                nextLit = (nextLit + 1) % all.Count;
                Plant plant = all[nextLit];
                Light(plant);
                plant.Shown = view.Drawn(plant.Cell);
            }
            GeometryUtility.CalculateFrustumPlanes(Camera.main, planes);
            var wide = new Bounds(eyes, Vector3.one * (Mathf.Min(Settings.Now.Sight, BushSeen) * 2f + 8f));
            foreach (Shape[] family in shapes.Values)
                foreach (Shape shape in family)
                {
                    float sight = Mathf.Min(Settings.Now.Sight, shape.Seen);
                    foreach (Plant plant in shape.Plants)
                    {
                        if (!plant.Shown) continue;
                        Vector3 middle = plant.Place.GetColumn(3) + new Vector4(0f, 0.5f, 0f, 0f);
                        float away = (middle - eyes).sqrMagnitude;
                        if (away > sight * sight || !IsSeen(middle)) continue;
                        Batch batch = shape.Far && away > BushFar * BushFar ? far : near;
                        (batch.Places[batch.Count], batch.Cells[batch.Count], batch.Stands[batch.Count]) = (plant.Place, plant.Light, plant.Stand);
                        if (++batch.Count == AtOnce) Flush(shape, batch, wide);
                    }
                    Flush(shape, near, wide);
                    Flush(shape, far, wide);
                }
        }

        /// <summary>A little more than the plant itself, for the shadow that it throws.</summary>
        bool IsSeen(Vector3 middle)
        {
            foreach (Plane plane in planes)
                if (plane.GetDistanceToPoint(middle) < -2.5f) return false;
            return true;
        }

        void Flush(Shape shape, Batch batch, Bounds wide)
        {
            if (batch.Count == 0) return;
            properties.SetVectorArray(CellsId, batch.Cells);
            properties.SetVectorArray(StandId, batch.Stands);
            Graphics.RenderMeshInstanced(new RenderParams(look) { matProps = properties, worldBounds = wide, receiveShadows = true, shadowCastingMode = ShadowCastingMode.On },
                batch == far ? shape.Far : shape.Mesh, 0, batch.Places, batch.Count);
            batch.Count = 0;
        }
    }
}
