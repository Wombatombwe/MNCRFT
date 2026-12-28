using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>
    /// What an endless world looks like as a whole: the colour of the grass in each land, the mountains far behind the
    /// chunks, and the air, the light and what floats in it for every land above and below.
    /// </summary>
    public sealed class LandView : MonoBehaviour
    {
        // One texel for four by four blocks. The picture repeats, so every place has its texel whatever its distance from the origin.
        const int Texels = 128, PerChunk = World.ChunkSize / 4;
        // Squares of the far land: how far they go, where they begin and how wide they are.
        const int Coarse = 16, Renew = 48;
        static readonly (int reach, int inner, int wide)[] Rings = { (128, 0, 8), (320, 128, 4), (896, 320, 16) };
        static readonly int LandId = Shader.PropertyToID("_GlubinaLand"), DeepId = Shader.PropertyToID("_GlubinaDeep"), GlowId = Shader.PropertyToID("_GlubinaGlow");

        static readonly Color Fire = new Color(1.45f, 0.82f, 0.38f);

        /// <summary>How a land looks to one who stands in it.</summary>
        readonly struct Look
        {
            /// <summary>Light that is everywhere, colour and thickness of the air, light of what grows there.</summary>
            public readonly Color Deep, Air, Glow;

            public Look(Color deep, Color air, Color glow)
            {
                Deep = deep;
                Air = air;
                Glow = glow;
            }
        }

        static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);

        static readonly Dictionary<Biome, Look> Looks = new Dictionary<Biome, Look>
        {
            { Biome.RootGarden, new Look(C(0.5f, 0.64f, 0.32f), C(0.06f, 0.095f, 0.036f, 0.0075f), C(1.3f, 0.98f, 0.42f)) },
            { Biome.Grotto, new Look(C(0.122f, 0.253f, 0.347f), C(0.017f, 0.0544f, 0.0748f, 0.0097f), C(0.75f, 1.05f, 1f)) },
            { Biome.MushroomWood, new Look(C(0.31f, 0.25f, 0.56f), C(0.0578f, 0.0374f, 0.1122f, 0.0097f), C(0.42f, 0.86f, 1.55f)) },
            { Biome.MossHalls, new Look(C(0.182f, 0.365f, 0.228f), C(0.0204f, 0.0646f, 0.0374f, 0.0075f), C(1.25f, 1.05f, 0.45f)) },
            { Biome.Geode, new Look(C(0.24f, 0.126f, 0.375f), C(0.0714f, 0.0238f, 0.119f, 0.009f), C(1.05f, 0.55f, 1.6f)) },
            { Biome.IceCaves, new Look(C(0.132f, 0.251f, 0.396f), C(0.0442f, 0.102f, 0.1785f, 0.0083f), C(0.45f, 0.85f, 1.6f)) },
            { Biome.EmberFields, new Look(C(0.324f, 0.125f, 0.062f), C(0.17f, 0.0459f, 0.0136f, 0.0097f), C(1.7f, 0.62f, 0.2f)) },
            { Biome.AshWood, new Look(C(0.306f, 0.198f, 0.173f), C(0.0884f, 0.051f, 0.0391f, 0.012f), C(1.6f, 0.62f, 0.24f)) },
        };

        Run run;
        Land land;
        Texture2D map;
        readonly Color32[] piece = new Color32[PerChunk * PerChunk];
        bool painted;
        Material far;
        GameObject horizon;
        Task<Shape> shaping;
        Vector2Int middle;
        bool placed;
        ParticleSystem motes;
        Material soft;
        float owed;
        Color deep = Color.black, glow = Fire;
        Color32[] colours;

        /// <summary>The land around the eyes. Rock where there is only a tunnel, or in a small world.</summary>
        public Biome Here { get; private set; } = Biome.Rock;
        /// <summary>The land under the open sky at this place.</summary>
        public Biome Above { get; private set; } = Biome.Rock;
        internal bool HorizonShown => horizon && horizon.activeSelf;
        internal int Motes => motes.particleCount;
        /// <summary>For tests: the light changes at once, and the land comes as fast as it can.</summary>
        internal bool Snap;

        public void Show(Run newRun, Color32[] tileColours)
        {
            run = newRun;
            land = run.World.Land;
            colours = tileColours;
            map = new Texture2D(Texels, Texels, TextureFormat.RGBA32, false, true) { name = "Land", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var white = new Color32[Texels * Texels];
            for (int i = 0; i < white.Length; i++) white[i] = new Color32(128, 128, 128, 0);
            map.SetPixels32(white);
            map.Apply(false);
            Shader.SetGlobalTexture(LandId, map);
            Shader.SetGlobalVector(DeepId, Color.black);
            Shader.SetGlobalVector(GlowId, Fire);
            soft = new Material(Art.Load<Shader>("Shaders/Sky")) { renderQueue = 3105 };
            motes = MakeMotes();
            if (land == null) return;
            far = new Material(Art.Load<Shader>("Shaders/Horizon"));
            horizon = new GameObject("Horizon");
            horizon.transform.SetParent(transform, false);
            horizon.AddComponent<MeshFilter>().sharedMesh = new Mesh { name = "Horizon", indexFormat = IndexFormat.UInt32 };
            var drawn = horizon.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = far;
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.receiveShadows = false;
            foreach (var (x, z) in run.World.Loaded) Paint(x, z);
            run.World.Came += Paint;
        }

        void OnDestroy()
        {
            if (land != null) run.World.Came -= Paint;
            Destroy(map);
            Destroy(soft);
            if (!horizon) return;
            Destroy(horizon.GetComponent<MeshFilter>().sharedMesh);
            Destroy(far);
        }

        // ---- The colour of the grass

        /// <summary>What the green of grass and leaves is multiplied with, 128 for one.</summary>
        static Vector3 Green(Biome biome)
        {
            switch (biome)
            {
                case Biome.Meadow: return new Vector3(142, 140, 104);
                case Biome.Forest: return new Vector3(98, 122, 96);
                case Biome.Gold: return new Vector3(190, 136, 70);
                case Biome.Blossom: return new Vector3(136, 152, 128);
                case Biome.Taiga: return new Vector3(98, 118, 128);
                case Biome.Snow: return new Vector3(120, 128, 140);
                case Biome.Peaks: return new Vector3(124, 128, 112);
                case Biome.Desert: return new Vector3(205, 165, 92);
                case Biome.Canyon: return new Vector3(188, 142, 76);
                case Biome.Swamp: return new Vector3(104, 106, 66);
                default: return new Vector3(128, 128, 128);
            }
        }

        Vector3 GreenAt(int x, int z)
        {
            // Lands go over into each other within a few steps.
            const int aside = 7;
            return (Green(land.BiomeAt(x, z)) * 2f + Green(land.BiomeAt(x + aside, z)) + Green(land.BiomeAt(x - aside, z)) + Green(land.BiomeAt(x, z + aside)) + Green(land.BiomeAt(x, z - aside))) / 6f;
        }

        void Paint(int cx, int cz)
        {
            for (int z = 0; z < PerChunk; z++)
            for (int x = 0; x < PerChunk; x++)
            {
                Vector3 c = GreenAt(cx * World.ChunkSize + x * 4 + 2, cz * World.ChunkSize + z * 4 + 2);
                piece[x + z * PerChunk] = new Color32((byte)c.x, (byte)c.y, (byte)c.z, 0);
            }
            Put(cx, cz);
        }

        void Put(int cx, int cz)
        {
            const int around = Texels / PerChunk;
            map.SetPixels32((cx & around - 1) * PerChunk, (cz & around - 1) * PerChunk, PerChunk, PerChunk, piece);
            painted = true;
        }

        /// <summary>Whether a part of the land is drawn with all its blocks. The far land gives way there.</summary>
        public void Cover(int cx, int cz, bool shown)
        {
            if (land == null) return;
            const int around = Texels / PerChunk;
            int left = (cx & around - 1) * PerChunk, low = (cz & around - 1) * PerChunk;
            Color[] now = map.GetPixels(left, low, PerChunk, PerChunk);
            if (now[0].a > 0.5f == shown) return;
            for (int i = 0; i < now.Length; i++) now[i].a = shown ? 1f : 0f;
            map.SetPixels(left, low, PerChunk, PerChunk, now);
            painted = true;
        }

        // ---- The far land

        sealed class Shape
        {
            public readonly List<Vector3> Points = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Color32> Colours = new List<Color32>();
            public readonly List<int> Corners = new List<int>();
            public Vector2Int Middle;

            public void Face(Vector3 a, Vector3 right, Vector3 up, Vector3 normal, Color32 colour)
            {
                int first = Points.Count;
                Points.Add(a);
                Points.Add(a + up);
                Points.Add(a + up + right);
                Points.Add(a + right);
                for (int i = 0; i < 4; i++)
                {
                    Normals.Add(normal);
                    Colours.Add(colour);
                }
                Corners.Add(first);
                Corners.Add(first + 1);
                Corners.Add(first + 2);
                Corners.Add(first);
                Corners.Add(first + 2);
                Corners.Add(first + 3);
            }
        }

        /// <summary>Works on another thread: asks the land only for what depends on the seed.</summary>
        static Shape Form(Land land, Vector2Int middle, Color32[] colours)
        {
            var shape = new Shape { Middle = middle };
            foreach (var (reach, inner, wide) in Rings) Ring(reach, inner, wide);
            return shape;

            void Ring(int reach, int inner, int wide)
            {
                int side = reach * 2 / wide, row = side + 2;
                var seen = new Land.Sight[row * row];
                Parallel.For(0, row, new ParallelOptions { MaxDegreeOfParallelism = 2 }, z =>
                {
                    for (int x = 0; x < row; x++)
                    {
                        int px = (x - 1) * wide - reach + wide / 2, pz = (z - 1) * wide - reach + wide / 2;
                        if (Math.Max(Math.Abs(px), Math.Abs(pz)) < inner - wide) continue;
                        seen[x + z * row] = land.Far(middle.x + px, middle.y + pz, wide);
                    }
                });
                for (int z = 1; z <= side; z++)
                for (int x = 1; x <= side; x++)
                {
                    int px = (x - 1) * wide - reach, pz = (z - 1) * wide - reach;
                    if (Math.Max(Math.Abs(px + wide / 2), Math.Abs(pz + wide / 2)) < inner) continue;
                    ref Land.Sight here = ref seen[x + z * row];
                    float top = High(here);
                    Color32 colour = Colour(here, true), wall = Colour(here, false);
                    var corner = new Vector3(px, top, pz);
                    shape.Face(corner, Vector3.right * wide, Vector3.forward * wide, Vector3.up, colour);
                    Wall(seen[x - 1 + z * row], corner + Vector3.forward * wide, Vector3.back * wide, Vector3.left, x == 1);
                    Wall(seen[x + 1 + z * row], corner + Vector3.right * wide, Vector3.forward * wide, Vector3.right, x == side);
                    Wall(seen[x + (z - 1) * row], corner, Vector3.right * wide, Vector3.back, z == 1);
                    Wall(seen[x + (z + 1) * row], corner + new Vector3(wide, 0f, wide), Vector3.left * wide, Vector3.forward, z == side);

                    void Wall(in Land.Sight next, Vector3 from, Vector3 along, Vector3 normal, bool last)
                    {
                        float low = last ? top - 14f : High(next);
                        if (low < top) shape.Face(from + Vector3.down * (top - low), along, Vector3.up * (top - low), normal, wall);
                    }
                }
            }

            float High(in Land.Sight here) => here.Top + here.Tree - (here.Skin == Block.Air ? 0.12f : 0f);

            Color32 Colour(in Land.Sight here, bool above)
            {
                if (here.Skin == Block.Air) return new Color32(38, 84, 104, 255);
                Block skin = here.Tree > 0 ? here.Leaves : here.Skin;
                if (!above && here.Tree == 0 && skin == Block.Grass) skin = Block.Dirt;
                Color32 c = colours[(int)skin];
                if (skin != Block.Grass && skin != Block.Leaves) return new Color32(c.r, c.g, c.b, 255);
                Vector3 green = Green(here.Biome);
                return new Color32((byte)Math.Min(255, c.r * green.x / 128), (byte)Math.Min(255, c.g * green.y / 128), (byte)Math.Min(255, c.b * green.z / 128), 255);
            }
        }

        void Stand(Vector3 eye, bool open)
        {
            var at = new Vector2Int(Mathf.RoundToInt(eye.x / Coarse) * Coarse, Mathf.RoundToInt(eye.z / Coarse) * Coarse);
            if (shaping != null && shaping.IsCompleted)
            {
                if (shaping.IsFaulted) Debug.LogException(shaping.Exception);
                else
                {
                    Shape shape = shaping.Result;
                    Mesh mesh = horizon.GetComponent<MeshFilter>().sharedMesh;
                    mesh.Clear();
                    mesh.SetVertices(shape.Points);
                    mesh.SetNormals(shape.Normals);
                    mesh.SetColors(shape.Colours);
                    mesh.SetTriangles(shape.Corners, 0);
                    horizon.transform.position = new Vector3(shape.Middle.x, 0f, shape.Middle.y);
                }
                shaping = null;
            }
            if (shaping == null && open && (!placed || Math.Max(Math.Abs(at.x - middle.x), Math.Abs(at.y - middle.y)) >= Renew))
            {
                placed = true;
                middle = at;
                Land of = land;
                Color32[] with = colours;
                shaping = Task.Run(() => Form(of, at, with));
            }
            if (horizon.activeSelf != open) horizon.SetActive(open);
        }

        /// <summary>For tests: whether nothing about the far land is still being worked out.</summary>
        internal bool Settled => land == null || (placed && shaping == null);

        // ---- The air

        /// <summary>Colour and thickness of the air here, or null where the usual one is right.</summary>
        public Color? Air => Looks.TryGetValue(Here, out Look look) ? look.Air : (Color?)null;

        public void Draw(Vector3 eye, bool above, float open, float sun, float rain, float seconds)
        {
            if (land == null) return;
            var here = new Cell(Mathf.FloorToInt(eye.x), Mathf.FloorToInt(eye.y), Mathf.FloorToInt(eye.z));
            Above = land.BiomeAt(here.X, here.Z);
            Here = above ? Biome.Rock : land.DeepAt(here);
            Stand(eye, open > 0.01f);
            if (painted)
            {
                painted = false;
                map.Apply(false);
            }
            bool there = Looks.TryGetValue(Here, out Look look);
            float step = Snap ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime * 1.3f);
            deep = Color.Lerp(deep, there ? look.Deep : Color.black, step);
            glow = Color.Lerp(glow, there ? look.Glow : Fire, step);
            Shader.SetGlobalVector(DeepId, deep);
            Shader.SetGlobalVector(GlowId, glow);
            if (seconds > 0f) Float(eye, above && open > 0.5f, sun, rain, seconds);
        }

        // ---- What floats in the air

        void Float(Vector3 eye, bool above, float sun, float rain, float seconds)
        {
            float often = Often(above, sun, rain);
            if (Settings.Now.Beauty == Beauty.Low) often *= 0.35f;
            for (owed = Mathf.Min(owed + often * seconds, 40f); owed >= 1f; owed--)
            {
                Vector3 at = eye + Vector3.Scale(UnityEngine.Random.insideUnitSphere, new Vector3(17f, 8f, 17f));
                if ((at - eye).sqrMagnitude < 3f) continue;
                var cell = new Cell(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y), Mathf.FloorToInt(at.z));
                if (run.World.IsSolid(cell) || run.World.Water(cell) > 0) continue;
                Emit(at, above, sun, run.Light.Sky(cell));
            }
        }

        float Often(bool above, float sun, float rain)
        {
            if (above)
                switch (Above)
                {
                    case Biome.Blossom: return 26f * (1f - rain * 0.6f);
                    case Biome.Gold: return 18f * (1f - rain * 0.6f);
                    case Biome.Snow: return 70f;
                    case Biome.Desert: return 16f;
                    case Biome.Swamp: return sun < 0.6f ? 16f : 5f;
                    case Biome.Forest:
                    case Biome.Meadow: return sun < 0.5f ? 9f : 4f;
                    default: return 0f;
                }
            switch (Here)
            {
                case Biome.Rock: return 0f;
                case Biome.EmberFields: return 34f;
                case Biome.AshWood: return 40f;
                case Biome.MushroomWood: return 30f;
                case Biome.IceCaves: return 26f;
                default: return 18f;
            }
        }

        static float Any(float from, float to) => UnityEngine.Random.Range(from, to);

        void Emit(Vector3 at, bool above, float sun, int sky)
        {
            float day = Mathf.Lerp(0.12f, 1f, sun);
            Vector3 wind = new Vector3(0.7f, 0f, 0.45f);
            if (above)
            {
                if (sky < 8) return;
                switch (Above)
                {
                    case Biome.Blossom: One(wind + Down(0.5f), 0.05f, 6f, Lit(1f, 0.70f, 0.82f, 0.95f)); return;
                    case Biome.Gold: One(wind * 0.8f + Down(0.7f), 0.06f, 5f, Lit(0.98f, 0.70f, 0.18f, 1f)); return;
                    case Biome.Snow: One(wind * 0.5f + Down(1.1f), 0.035f, 5f, Lit(1f, 1f, 1f, 0.9f)); return;
                    case Biome.Desert: One(wind * 4f, 0.02f, 2f, Lit(0.95f, 0.80f, 0.52f, 0.5f)); return;
                    default:
                        if (sun < 0.55f) One(UnityEngine.Random.insideUnitSphere * 0.5f, 0.035f, 4f, C(0.80f, 1f, 0.35f, 1f));
                        else One(wind * 0.3f, 0.014f, 5f, Lit(1f, 0.98f, 0.85f, 0.6f));
                        return;
                }
            }
            switch (Here)
            {
                case Biome.RootGarden: One(Drift(0.12f), 0.02f, 6f, C(0.95f, 0.90f, 0.45f, 0.8f)); return;
                case Biome.Grotto: One(Drift(0.08f), 0.018f, 6f, C(0.45f, 0.95f, 0.95f, 0.7f)); return;
                case Biome.MushroomWood: One(Drift(0.10f) + Vector3.up * 0.18f, Any(0.018f, 0.045f), 7f, Any(0f, 1f) < 0.6f ? C(0.45f, 0.85f, 1f, 0.9f) : C(0.95f, 0.55f, 0.90f, 0.8f)); return;
                case Biome.MossHalls: One(UnityEngine.Random.insideUnitSphere * 0.55f, 0.034f, 5f, C(0.78f, 1f, 0.38f, 1f)); return;
                case Biome.Geode: One(Drift(0.03f), Any(0.012f, 0.035f), 1.6f, C(0.92f, 0.72f, 1f, 1f)); return;
                case Biome.IceCaves: One(Drift(0.08f) + Down(0.25f), 0.02f, 6f, C(0.85f, 0.95f, 1f, 0.9f)); return;
                case Biome.EmberFields: One(Drift(0.25f) + Vector3.up * Any(0.4f, 1.3f), Any(0.015f, 0.04f), 3f, C(1f, Any(0.35f, 0.7f), 0.15f, 1f)); return;
                default:
                    if (Any(0f, 1f) < 0.25f) One(Drift(0.2f) + Vector3.up * 0.5f, 0.024f, 3f, C(1f, 0.5f, 0.18f, 1f));
                    else One(Drift(0.15f) + Down(0.35f), Any(0.02f, 0.045f), 7f, C(0.42f, 0.38f, 0.38f, 0.8f));
                    return;
            }

            Color Lit(float r, float g, float b, float a) => new Color(r * day, g * day, b * day, a);
            Vector3 Down(float fast) => Vector3.down * (fast * Any(0.7f, 1.3f));
            Vector3 Drift(float fast) => UnityEngine.Random.insideUnitSphere * fast;
            void One(Vector3 way, float size, float lasts, Color colour) => motes.Emit(new ParticleSystem.EmitParams
            {
                position = at, velocity = way, startSize = size * Any(0.7f, 1.3f), startLifetime = lasts * Any(0.7f, 1.2f), startColor = colour, rotation = Any(0f, 90f), angularVelocity = Any(-60f, 60f)
            }, 1);
        }

        ParticleSystem MakeMotes()
        {
            var holder = new GameObject("Motes");
            holder.transform.SetParent(transform, false);
            var system = holder.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 700;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
            var look = holder.GetComponent<ParticleSystemRenderer>();
            look.sharedMaterial = soft;
            look.applyActiveColorSpace = false;
            look.shadowCastingMode = ShadowCastingMode.Off;
            return system;
        }
    }
}
