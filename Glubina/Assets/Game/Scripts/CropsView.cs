using System;
using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>
    /// Draws what grows in the fields: all plants of one shape in one go, in the wind and the light of their cells. The shapes were
    /// made by tools/BlenderScripts/crops.py, three of every kind at every stage. They wear the look of the trees.
    /// </summary>
    public sealed class CropsView : MonoBehaviour
    {
        const string Folder = "Crops/";
        internal const int Looks = 3;
        const int AtOnce = 256;
        /// <summary>From here on nobody can tell the plants from the ground, in metres.</summary>
        const float Seen = 96f;

        static readonly int CellsId = Shader.PropertyToID("_Cells"), StandId = Shader.PropertyToID("_Stand");

        sealed class Shape
        {
            public Mesh Mesh;
            public float Tall;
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

        readonly Dictionary<(CropKind, CropStage), Shape[]> shapes = new Dictionary<(CropKind, CropStage), Shape[]>();
        readonly Dictionary<Cell, Plant> plants = new Dictionary<Cell, Plant>();
        readonly List<Plant> all = new List<Plant>();
        readonly List<Cell> gone = new List<Cell>();
        /// <summary>Things of the fields as they are held, by the names of their models: hidden, and copied when they are wanted.</summary>
        readonly Dictionary<string, GameObject> held = new Dictionary<string, GameObject>();
        readonly Matrix4x4[] places = new Matrix4x4[AtOnce];
        readonly Vector4[] cells = new Vector4[AtOnce], stands = new Vector4[AtOnce];
        readonly Plane[] planes = new Plane[6];

        Run run;
        WorldView view;
        Material look;
        MaterialPropertyBlock properties;
        int nextLit;

        /// <summary>For tests.</summary>
        internal int Count => plants.Count;

        internal void Show(Run newRun, WorldView newView)
        {
            (run, view) = (newRun, newView);
            properties = new MaterialPropertyBlock();
            // A copy of the material in the project: without that one the build would leave out the way to draw many at once.
            look = new Material(Art.Load<Material>("M_Tree")) { name = "Crops", enableInstancing = true };
            look.SetTexture("_BaseMap", Art.Load<Texture2D>(Folder + "T_Crops"));
            look.SetTexture("_EmissionMap", Art.Load<Texture2D>(Folder + "T_Crops_Emission"));
            run.World.Follow(block => block == Block.Crop, Appear, Vanish);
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
                foreach (Shape shape in family) Destroy(shape.Mesh);
        }

        // ---- Which there are

        void Appear(Cell c, Block block)
        {
            if (this == null || plants.ContainsKey(c)) return;
            Shape[] family = Family(Crops.KindAt(run.World, c), Crops.StageAt(run.World, c));
            if (family.Length == 0) return;
            int luck = Trees.ShapeAt(c);
            Shape shape = family[luck % family.Length];
            // Only to and fro: the rows must lie on the ridges of the field.
            float turn = (c.X * 3 + c.Z & 1) * 180f;
            var plant = new Plant
            {
                Cell = c, Shape = shape, Shown = true,
                Place = Matrix4x4.TRS(new Vector3(c.X + 0.5f, c.Y, c.Z + 0.5f), Quaternion.Euler(0f, turn, 0f), Vector3.one),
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
            if (old == Block.Crop) Remove(c);
            if (now == Block.Crop) Appear(c, now);
        }

        // ---- Shapes

        Shape[] Family(CropKind kind, CropStage stage)
        {
            if (shapes.TryGetValue((kind, stage), out Shape[] family)) return family;
            string name = $"{kind}_Stage{(int)stage + 1:00}";
            GameObject model = Art.Load<GameObject>(Folder + name);
            if (!model) return shapes[(kind, stage)] = Array.Empty<Shape>();
            GameObject copy = Instantiate(model);
            copy.transform.position = Vector3.zero;
            var made = new List<Shape>();
            MeshFilter[] parts = copy.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 1; i <= Looks; i++)
            {
                MeshFilter part = Array.Find(parts, one => one.name == "Look_" + i);
                if (!part) continue;
                Mesh mesh = TreesView.Straight(part, 0f);
                // Leaves of trees thin out before the eyes. These lie at the feet, and there they must stay whole: half a leaf does.
                Color32[] colours = mesh.colors32;
                for (int k = 0; k < colours.Length; k++) colours[k].b = (byte)Mathf.Min(colours[k].b, 120);
                mesh.colors32 = colours;
                made.Add(new Shape { Mesh = mesh, Tall = mesh.bounds.max.y });
            }
            Destroy(copy);
            if (made.Count != Looks) Debug.LogError($"{name} has {made.Count} shapes, not {Looks}");
            return shapes[(kind, stage)] = made.ToArray();
        }

        // ---- In the hand

        /// <summary>Whether something is drawn with the look of the crops and must keep it.</summary>
        internal bool IsLook(Material other) => other && other == look;

        static string ModelName(Block item, bool full)
        {
            CropKind kind = Crops.FruitOf(item);
            if (kind != CropKind.None) return "Item_" + kind;
            kind = Crops.Sown(item);
            if (kind != CropKind.None) return "Seeds_" + kind;
            return item == Block.Bucket ? full ? "Item_BucketFull" : "Item_Bucket" : item == Block.Compost ? "Item_Compost" : item == Block.EtherFeed ? "Item_EtherFeed" : null;
        }

        /// <summary>A thing of the fields to hold, or null for other things. One is made for each and copied.</summary>
        internal GameObject Model(Block item)
        {
            string name = ModelName(item, run.BucketWater > 0);
            if (name == null) return null;
            if (held.TryGetValue(name, out GameObject known)) return known;
            GameObject copy = Instantiate(Art.Load<GameObject>(Folder + name));
            copy.transform.position = Vector3.zero;
            Mesh mesh = TreesView.Straight(copy.GetComponentInChildren<MeshFilter>(true), 0f);
            Destroy(copy);
            Color32[] colours = mesh.colors32;
            for (int i = 0; i < colours.Length; i++) colours[i].r = colours[i].b = 0;
            mesh.colors32 = colours;
            var made = new GameObject("Held " + name);
            made.transform.SetParent(transform, false);
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            made.AddComponent<MeshRenderer>().sharedMaterial = look;
            made.SetActive(false);
            return held[name] = made;
        }

        // ---- The picture

        void Light(Plant plant)
        {
            // Cells of plants let light through, so its own is the right one.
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
            float sight = Mathf.Min(Settings.Now.Sight, Seen);
            var wide = new Bounds(eyes, Vector3.one * (sight * 2f + 8f));
            foreach (Shape[] family in shapes.Values)
                foreach (Shape shape in family)
                {
                    int count = 0;
                    foreach (Plant plant in shape.Plants)
                    {
                        if (!plant.Shown) continue;
                        Vector3 middle = plant.Place.GetColumn(3) + new Vector4(0f, 0.5f, 0f, 0f);
                        if ((middle - eyes).sqrMagnitude > sight * sight || !IsSeen(middle)) continue;
                        (places[count], cells[count], stands[count]) = (plant.Place, plant.Light, plant.Stand);
                        if (++count < AtOnce) continue;
                        Flush(shape, count, wide);
                        count = 0;
                    }
                    Flush(shape, count, wide);
                }
        }

        /// <summary>A little more than the plant itself, for the shadow that it throws.</summary>
        bool IsSeen(Vector3 middle)
        {
            foreach (Plane plane in planes)
                if (plane.GetDistanceToPoint(middle) < -2.5f) return false;
            return true;
        }

        void Flush(Shape shape, int count, Bounds wide)
        {
            if (count == 0) return;
            properties.SetVectorArray(CellsId, cells);
            properties.SetVectorArray(StandId, stands);
            Graphics.RenderMeshInstanced(new RenderParams(look) { matProps = properties, worldBounds = wide, receiveShadows = true, shadowCastingMode = ShadowCastingMode.On }, shape.Mesh, 0, places, count);
        }
    }
}
