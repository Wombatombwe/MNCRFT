using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>From where a person is looked at: the height of the middle and how much is seen, in metres; the turn in degrees.</summary>
    public struct Sitting
    {
        public float Middle, Span, Yaw, Pitch;
        /// <summary>The person stands so far to the right of the middle, in heights of the picture.</summary>
        public float Aside;
        /// <summary>A thing instead of a person: which point of it is in the middle, and how much it leans in the picture.</summary>
        public Vector3 Centre;
        public float Roll;

        public Quaternion Stands => Quaternion.Euler(0f, 0f, Roll) * Quaternion.Euler(0f, 180f + Yaw, 0f);

        /// <summary>The same with a thing just filling the picture.</summary>
        public Sitting Fit(Suit thing)
        {
            Sitting from = this;
            Quaternion turn = Quaternion.Euler(-Pitch, 0f, 0f) * Stands;
            Vector3 low = Vector3.one * 99f, high = Vector3.one * -99f;
            foreach (SuitPart part in thing.Meshes)
            {
                if (part == null) continue;
                for (int i = 0; i < part.Corners.Length; i += 3)
                {
                    Vector3 at = turn * new Vector3(part.X + part.Corners[i], part.Y + part.Corners[i + 1], part.Z + part.Corners[i + 2]);
                    low = Vector3.Min(low, at);
                    high = Vector3.Max(high, at);
                }
            }
            from.Centre = Quaternion.Inverse(turn) * ((low + high) / 2f);
            from.Middle = 0f;
            from.Span = Mathf.Max(high.x - low.x, high.y - low.y) * 1.1f;
            return from;
        }

        public static Sitting Of(TraitView view)
        {
            switch (view)
            {
                case TraitView.Head: return new Sitting { Middle = 1.66f, Span = 1.25f, Yaw = 24f, Pitch = 6f };
                case TraitView.Chest: return new Sitting { Middle = 1.1f, Span = 1.25f, Yaw = 24f, Pitch = 8f };
                case TraitView.Legs: return new Sitting { Middle = 0.45f, Span = 1.15f, Yaw = 28f, Pitch = 12f };
                case TraitView.Back: return new Sitting { Middle = 1.05f, Span = 2.35f, Yaw = 205f, Pitch = 8f };
                case TraitView.BackHead: return new Sitting { Middle = 1.6f, Span = 1.25f, Yaw = 200f, Pitch = 8f };
                default: return new Sitting { Middle = 1f, Span = 2.45f, Yaw = 24f, Pitch = 8f };
            }
        }
    }

    /// <summary>Takes pictures of people with a light and a stage of their own, away from the world.</summary>
    sealed class Portrait : IDisposable
    {
        const float Lens = 22f;
        const int Dark = 2048;
        static readonly int SkinId = Shader.PropertyToID("_Skin"), RimId = Shader.PropertyToID("_Rim"), ShadedId = Shader.PropertyToID("_Shaded"), DarkId = Shader.PropertyToID("_Dark"),
            SunId = Shader.PropertyToID("_Sun"), EyeId = Shader.PropertyToID("_Eye");

        readonly CommandBuffer commands = new CommandBuffer { name = "Portrait" };
        readonly Material person, stone, wall;
        readonly Mesh block = Block(), sheet = Sheet();
        readonly Texture2D[] walls = new Texture2D[Backdrops.Count], stones = new Texture2D[Backdrops.Count];
        RenderTexture dark;

        public Portrait()
        {
            Shader shader = Art.Load<Shader>("Shaders/Portrait");
            person = new Material(shader);
            stone = new Material(shader);
            wall = new Material(shader);
        }

        public void Dispose()
        {
            commands.Release();
            foreach (Material each in new[] { person, stone, wall }) UnityEngine.Object.Destroy(each);
            UnityEngine.Object.Destroy(block);
            UnityEngine.Object.Destroy(sheet);
            foreach (Texture2D each in walls) if (each) UnityEngine.Object.Destroy(each);
            foreach (Texture2D each in stones) if (each) UnityEngine.Object.Destroy(each);
            if (dark) UnityEngine.Object.Destroy(dark);
        }

        public Texture Wall(int backdrop) => walls[backdrop] ? walls[backdrop] : walls[backdrop] = Backdrops.Wall(backdrop);

        /// <summary>Draws into the picture. With a backdrop there is a wall, a stage and a shadow; without one all around stays clear.</summary>
        public void Take(Figure figure, in Sitting from, RenderTexture into, int? backdrop = null, Trail trail = null)
        {
            float size = figure.Size, aspect = (float)into.width / into.height, away = from.Span / 2f / Mathf.Tan(Lens / 2f * Mathf.Deg2Rad);
            // A tall one still fits when all of it is shown.
            float middle = from.Middle * size, span = from.Span > 1.8f ? size : 1f;
            Quaternion tilt = Quaternion.Euler(from.Pitch, 0f, 0f);
            Vector3 aim = new Vector3(-from.Aside * from.Span * span, middle, 0f), eye = aim - tilt * Vector3.forward * (away * span);
            Matrix4x4 look = Matrix4x4.TRS(eye, tilt, new Vector3(1f, 1f, -1f)).inverse, lens = Matrix4x4.Perspective(Lens, aspect, 0.2f, 60f);
            Matrix4x4 stands = Matrix4x4.TRS(Vector3.zero, from.Stands, Vector3.one * size) * Matrix4x4.Translate(-from.Centre), turned = Matrix4x4.Rotate(Quaternion.Euler(0f, 180f + from.Yaw, 0f));

            person.SetTexture(SkinId, figure.Skin);
            person.SetFloat(ShadedId, backdrop.HasValue ? 1f : 0f);
            person.SetColor(RimId, backdrop.HasValue ? Backdrops.Rim(backdrop.Value) : new Color(0.55f, 0.6f, 0.75f));
            commands.Clear();
            commands.SetGlobalVector(EyeId, eye);
            if (backdrop is int scene)
            {
                if (!dark) dark = new RenderTexture(Dark, Dark, 24, RenderTextureFormat.RFloat) { name = "Dark", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                var key = new Vector3(-0.55f, 0.85f, -0.75f).normalized;
                Matrix4x4 sun = Matrix4x4.TRS(new Vector3(0f, 0.9f, 0f) + key * 6f, Quaternion.LookRotation(-key), new Vector3(1f, 1f, -1f)).inverse, sheer = Matrix4x4.Ortho(-2.1f, 2.1f, -2.1f, 2.1f, 1f, 12f);
                commands.SetGlobalMatrix(SunId, sheer * sun);
                commands.SetRenderTarget(dark);
                commands.ClearRenderTarget(true, true, Color.white);
                commands.SetViewProjectionMatrices(sun, sheer);
                figure.Draw(commands, person, 1, stands);
                if (!stones[scene]) stones[scene] = Backdrops.Stone(scene);
                stone.SetTexture(SkinId, stones[scene]);
                stone.SetTexture(DarkId, dark);
                stone.SetFloat(ShadedId, 1f);
                stone.SetColor(RimId, Color.black);
                person.SetTexture(DarkId, dark);
                wall.SetTexture(SkinId, Wall(scene));
            }
            commands.SetRenderTarget(into);
            commands.ClearRenderTarget(true, true, Color.clear);
            if (backdrop.HasValue)
            {
                commands.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(-0.5f, 0.5f, -0.5f, 0.5f, -1f, 1f));
                // The wall covers the picture whatever its shape is.
                float wide = Mathf.Max(1f, 16f / 9f / aspect), high = Mathf.Max(1f, aspect * 9f / 16f);
                commands.DrawMesh(sheet, Matrix4x4.Scale(new Vector3(wide, high, 1f)), wall, 0, 2);
            }
            commands.SetViewProjectionMatrices(look, lens);
            if (backdrop.HasValue) commands.DrawMesh(block, turned, stone, 0, 0);
            figure.Draw(commands, person, 0, stands);
            if (trail != null && trail.Count > 0)
            {
                trail.Look.SetFloat("_Plain", 1f);
                trail.Build(Vector3.right, tilt * Vector3.up);
                commands.DrawMesh(trail.Mesh, Matrix4x4.identity, trail.Look, 0, 0);
            }
            Graphics.ExecuteCommandBuffer(commands);
        }

        static Mesh Sheet()
        {
            var mesh = new Mesh { name = "Sheet" };
            mesh.SetVertices(new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) });
            mesh.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
            mesh.SetUVs(0, new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            return mesh;
        }

        /// <summary>The stage: a slab on a broader one. The left half of its picture is for the top, the right one for the sides.</summary>
        static Mesh Block()
        {
            var corners = new List<Vector3>();
            var normals = new List<Vector3>();
            var places = new List<Vector2>();
            var triangles = new List<int>();
            void Slab(float half, float low, float high)
            {
                foreach (Vector3 face in new[] { Vector3.up, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                {
                    bool top = face == Vector3.up;
                    Vector3 up = top ? Vector3.forward : Vector3.up, right = Vector3.Cross(up, -face);
                    int first = corners.Count;
                    foreach (var (x, y) in new[] { (-1, -1), (-1, 1), (1, 1), (1, -1) })
                    {
                        Vector3 at = top ? new Vector3(x * half, high, y * half) : face * half + right * (x * half) + new Vector3(0f, y < 0 ? low : high, 0f);
                        corners.Add(at);
                        normals.Add(face);
                        float across = (x * half / 1.1f + 1f) / 2f, along = top ? (y * half / 1.1f + 1f) / 2f : y < 0 ? 0f : (high - low) / 0.36f;
                        places.Add(new Vector2((top ? 0f : 0.5f) + 0.004f + across * 0.492f, 0.004f + along * 0.992f));
                    }
                    foreach (int i in new[] { 0, 1, 2, 0, 2, 3 }) triangles.Add(first + i);
                }
            }
            Slab(0.78f, -0.18f, 0f);
            Slab(1.1f, -0.54f, -0.18f);
            var mesh = new Mesh { name = "Stage" };
            mesh.SetVertices(corners);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, places);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }
    }

    /// <summary>Small pictures of how a person would look, sewn aside and drawn one after the other onto one sheet.</summary>
    sealed class Samples : IDisposable
    {
        public const int Usual = 10, Rows = 6;
        public readonly int Across, Down, Side;
        const int Tailors = 3, AtOnce = 3;

        sealed class Order
        {
            public Persona Looks;
            /// <summary>Only this piece of armour, instead of a person.</summary>
            public Block Piece;
            public Sitting From;
            public Moves Moves;
            public float At;
            public Task<Suit> Work;
            public int Making;
        }

        readonly Order[] cells;
        readonly List<int> waiting = new List<int>();
        readonly Portrait portrait;
        readonly Figure model;
        RenderTexture sheet;

        public Samples(Portrait portrait, Transform parent, int across = Usual, int down = Rows, int side = 144)
        {
            (Across, Down, Side) = (across, down, side);
            cells = new Order[across * down];
            this.portrait = portrait;
            model = new Figure("Sample", parent, Art.Load<Shader>("Shaders/VertexColour"));
            model.Unseen();
        }

        public void Dispose()
        {
            model.Destroy();
            if (sheet) UnityEngine.Object.Destroy(sheet);
        }

        public Texture Sheet
        {
            get
            {
                if (!sheet) sheet = new RenderTexture(Across * Side, Down * Side, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Samples", filterMode = FilterMode.Bilinear };
                if (sheet.IsCreated()) return sheet;
                sheet.Create();
                Clear();
                for (int i = 0; i < cells.Length; i++)
                    if (cells[i] != null && !waiting.Contains(i)) waiting.Add(i);
                return sheet;
            }
        }

        public Rect Area(int cell) => new Rect((float)(cell % Across) / Across, (float)(cell / Across) / Down, 1f / Across, 1f / Down);
        public bool Busy => waiting.Count > 0;

        public void Clear()
        {
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = (RenderTexture)Sheet;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = before;
        }

        /// <summary>Forgets everything ordered. What has been drawn stays until it is drawn over.</summary>
        public void Drop()
        {
            waiting.Clear();
            Array.Clear(cells, 0, cells.Length);
        }

        public void Want(int cell, Persona looks, Sitting from, Moves moves = default, float at = 0f)
        {
            if (cell >= cells.Length) return;
            cells[cell] = new Order { Looks = looks, From = from, Moves = moves, At = at };
            if (!waiting.Contains(cell)) waiting.Add(cell);
        }

        /// <summary>A piece of armour by itself.</summary>
        public void Want(int cell, Block piece, Sitting from)
        {
            Want(cell, new Persona(), from);
            cells[cell].Piece = piece;
        }

        public void Tick()
        {
            _ = Sheet;
            int sewing = 0, drawn = 0;
            for (int i = 0; i < waiting.Count; i++)
            {
                Order order = cells[waiting[i]];
                if (order.Work == null)
                {
                    if (sewing++ >= Tailors) return;
                    Persona looks = order.Looks;
                    Block piece = order.Piece;
                    order.Work = Task.Run(() => Blocks.IsArm(piece) ? Smith.Picture(Arms.KindOf(piece), Arms.OreOf(piece)) : piece != Block.Air ? Tailor.Piece(piece) : Tailor.Sew(looks));
                    continue;
                }
                if (!order.Work.IsCompleted)
                {
                    sewing++;
                    continue;
                }
                if (drawn++ >= AtOnce) continue;
                Draw(waiting[i], order);
                waiting.RemoveAt(i--);
            }
        }

        void Draw(int cell, Order order)
        {
            Suit suit = order.Work.Result;
            model.Wear(order.Looks, suit);
            order.Work = null;
            bool arm = Blocks.IsArm(order.Piece);
            if (arm) model.Straighten();
            else model.Settle(order.Moves, order.At);
            RenderTexture fine = RenderTexture.GetTemporary(new RenderTextureDescriptor(Side * 2, Side * 2, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4, sRGB = true }),
                small = RenderTexture.GetTemporary(new RenderTextureDescriptor(Side, Side, RenderTextureFormat.ARGB32, 0) { sRGB = true });
            fine.filterMode = FilterMode.Bilinear;
            portrait.Take(model, arm ? order.From.Fit(suit) : order.From, fine);
            Graphics.Blit(fine, small);
            Graphics.CopyTexture(small, 0, 0, 0, 0, Side, Side, Sheet, 0, 0, cell % Across * Side, cell / Across * Side);
            RenderTexture.ReleaseTemporary(fine);
            RenderTexture.ReleaseTemporary(small);
        }
    }

    /// <summary>Painted walls behind a portrait, and the stone it stands on.</summary>
    static class Backdrops
    {
        public const int Count = 8, Wide = 192, High = 108;

        static readonly string[] rims = { "e09a50", "a8d0f0", "6a78c0", "c8e4ff", "ff7a30", "b070ff", "ffa070", "ff70b0" };
        // Top, its spots, side, its spots.
        static readonly string[] stones =
        {
            "6e6660 8a8078 544c48 3e3734", "6aa044 84bc56 7a5636 5c3f28", "4a5a4a 5e7058 3c3a40 2a282e", "e8f0f8 ffffff 8a98aa 6c7a8c",
            "3a3032 5a3a30 2a2226 e8641c", "5a4a78 9a70d0 3e3458 5ad0e0", "e0c890 f0dca8 b89868 98784c", "8a3a44 a04a52 5a2430 e0b040"
        };

        static Color Of(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out Color colour) ? colour : Color.magenta;

        public static Color Rim(int which) => Of(rims[which]).linear;

        public static Texture2D Stone(int which)
        {
            Color[] of = Array.ConvertAll(stones[which].Split(' '), Of);
            var random = new System.Random(which + 5);
            var pixels = new Color[64 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 64; x++)
                {
                    bool top = x < 32;
                    int u = x % 32;
                    bool edge = top ? u == 0 || u == 31 || y == 0 || y == 31 : y % 10 == 0 || (u + (y / 10 % 2) * 5) % 11 == 0;
                    float shade = 0.92f + 0.16f * (float)random.NextDouble();
                    Color colour = random.Next(top ? 4 : 7) == 0 ? of[top ? 1 : 3] : of[top ? 0 : 2];
                    // Grass, snow and sand hang over the edge.
                    if (!top && (which == 1 || which == 3 || which == 6) && y > 28 - random.Next(3)) (colour, edge) = (of[0], false);
                    pixels[y * 64 + x] = colour * (shade * (edge ? 0.8f : 1f));
                    pixels[y * 64 + x].a = 1f;
                }
            var made = new Texture2D(64, 32, TextureFormat.RGBA32, 3, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            made.SetPixels(pixels);
            made.Apply(true, true);
            return made;
        }

        public static Texture2D Wall(int which)
        {
            var random = new System.Random(which * 7 + 3);
            var canvas = new Color[Wide * High];
            void Dot(int x, int y, Color colour, float much = 1f)
            {
                if (x < 0 || y < 0 || x >= Wide || y >= High) return;
                canvas[y * Wide + x] = Color.Lerp(canvas[y * Wide + x], colour, much);
            }
            void Area(int x0, int y0, int x1, int y1, Color colour, float much = 1f)
            {
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++) Dot(x, y, colour, much);
            }
            // Bands of colour with a rough border between them, the lowest first.
            void Fade(params string[] hexes)
            {
                Color[] of = Array.ConvertAll(hexes, Of);
                for (int y = 0; y < High; y++)
                    for (int x = 0; x < Wide; x++)
                    {
                        float at = (float)y / High * (of.Length - 1) + ((x + y * 3) % 4 - 1.5f) * 0.03f, fine = Mathf.Round(at * 5f) / 5f;
                        int i = Mathf.Clamp((int)fine, 0, of.Length - 2);
                        canvas[y * Wide + x] = Color.Lerp(of[i], of[i + 1], Mathf.Clamp01(fine - i));
                    }
            }
            float Hill(int x, float wave, float shift) => Mathf.PerlinNoise(x / wave + shift, which * 3.7f + shift);
            void Hills(int low, int high, float wave, float shift, string body, string crest, int step = 1)
            {
                Color ground = Of(body), top = Of(crest);
                for (int x = 0; x < Wide; x++)
                {
                    int to = low + (int)(Hill(x / step * step, wave, shift) * (high - low));
                    for (int y = 0; y < to; y++) Dot(x, y, y > to - 3 ? top : ground * (0.94f + 0.08f * ((x / 2 * 7 + y / 2 * 13) % 5 / 4f)));
                }
            }
            void Glow(int cx, int cy, float reach, string hex, float much)
            {
                Color colour = Of(hex);
                for (int y = 0; y < High; y++)
                    for (int x = 0; x < Wide; x++)
                    {
                        float near = 1f - Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / reach;
                        if (near > 0f) canvas[y * Wide + x] += colour * (Mathf.Round(near * near * 7f) / 7f * much);
                    }
            }
            void Stars(int count, int from)
            {
                for (int i = 0; i < count; i++) Dot(random.Next(Wide), random.Next(from, High), Color.white, 0.35f + 0.65f * (float)random.NextDouble());
            }
            void Tree(int x, int y, int high, string leaves, string light)
            {
                Area(x - 1, y - 4, x + 1, y + 3, Of("3a2a20"));
                for (int i = 0; i < high; i++)
                {
                    int half = 1 + (high - i) * 2 / 5 + (i % 4 == 0 ? 2 : i % 4 == 1 ? 1 : 0);
                    Area(x - half, y + 2 + i, x + half, y + 3 + i, i % 4 == 3 ? Of(light) : Of(leaves));
                }
            }
            void Gem(int x, int y, int high, int lean, string body, string light)
            {
                for (int i = 0; i < high; i++)
                {
                    int half = i > high - 5 ? (high - i + 1) / 2 : 3, at = x + lean * i / 8;
                    Area(at - half, y + i, at + half, y + i + 1, Of(body));
                    Area(at - half, y + i, at - half + 2, y + i + 1, Of(light));
                }
            }
            void Bricks(string[] hexes, int across, int down)
            {
                Color[] of = Array.ConvertAll(hexes, Of);
                for (int y = 0; y < High; y++)
                    for (int x = 0; x < Wide; x++)
                    {
                        int row = y / down, u = x + row % 2 * across / 2, column = u / across;
                        bool gap = y % down == 0 || u % across == 0;
                        int hash = (row * 73 + column * 151 + row * column * 7) & 255;
                        canvas[y * Wide + x] = of[hash % of.Length] * (gap ? 0.62f : y % down == down - 1 ? 1.12f : 0.95f + 0.1f * ((x * 7 + y * 11) % 5 / 4f));
                    }
            }
            switch (which)
            {
                case 0: // the mine
                    Bricks(new[] { "3c3836", "35312f", "42403d", "383230", "3e3a34" }, 16, 12);
                    foreach (int x in new[] { 22, 150 })
                    {
                        Area(x, 0, x + 10, High, Of("5a3f28"));
                        Area(x + 1, 0, x + 3, High, Of("74542f"));
                        for (int y = 5; y < High; y += 17) Area(x, y, x + 10, y + 1, Of("3e2a1a"));
                    }
                    Area(14, 92, 170, 101, Of("65472c"));
                    Area(14, 98, 170, 100, Of("805c36"));
                    for (int i = 0; i < 26; i++)
                    {
                        int x = random.Next(40, 146), y = random.Next(20, 88);
                        Area(x, y, x + 2, y + 2, Of(i % 3 == 0 ? "50c8d8" : i % 3 == 1 ? "d89a50" : "8a5a3a"));
                    }
                    foreach (int x in new[] { 27, 155 })
                    {
                        Area(x - 2, 62, x + 3, 69, Of("ffd880"));
                        Area(x - 3, 69, x + 4, 71, Of("2a2420"));
                        Area(x - 3, 60, x + 4, 62, Of("2a2420"));
                        Glow(x, 65, 74f, "ff9a40", 0.55f);
                    }
                    break;
                case 1: // a meadow
                    Fade("d8f0f8", "a0d4f4", "68b0ec", "4a90dc");
                    for (int i = 0; i < 9; i++)
                    {
                        int x = random.Next(-8, Wide), y = random.Next(62, 100), wide = random.Next(16, 34);
                        Area(x, y, x + wide, y + 4, Color.white, 0.85f);
                        Area(x + 4, y + 4, x + wide - 6, y + 7, Color.white, 0.85f);
                        Area(x, y, x + wide, y + 1, Of("b8d4ec"), 0.8f);
                    }
                    Hills(30, 74, 40f, 1.3f, "7aa0b8", "90b4c8", 2);
                    Hills(18, 50, 26f, 5.1f, "5a9850", "74b45e", 2);
                    for (int x = 6; x < Wide; x += 11 + random.Next(16)) Tree(x, 24 + random.Next(8), 14 + random.Next(9), "35703a", "4a8a48");
                    Hills(12, 26, 18f, 9.4f, "5fa844", "84c858", 2);
                    for (int i = 0; i < 60; i++) Dot(random.Next(Wide), random.Next(1, 14), Of(new[] { "f0e060", "f07080", "ffffff", "b080f0" }[i % 4]));
                    break;
                case 2: // night in the woods
                    Fade("2c3a5e", "1c2546", "10142e", "0a0c1e");
                    Stars(110, 34);
                    Area(140, 76, 154, 90, Of("f0ecd0"));
                    Area(143, 80, 146, 83, Of("cfc8a8"));
                    Area(149, 84, 151, 86, Of("cfc8a8"));
                    Glow(147, 83, 46f, "7a86c0", 0.5f);
                    Hills(18, 52, 30f, 2.2f, "18203c", "222c4c", 2);
                    for (int x = 2; x < Wide; x += 7 + random.Next(9)) Tree(x, 14 + random.Next(10), 24 + random.Next(20), "0e1a22", "16262c");
                    Hills(6, 16, 20f, 3.8f, "0c1418", "16242a", 2);
                    foreach (int x in new[] { 18, 46, 132, 174 })
                    {
                        Area(x, 13, x + 7, 19, Of("c86a1c"));
                        Area(x + 1, 15, x + 3, 17, Of("ffe070"));
                        Area(x + 4, 15, x + 6, 17, Of("ffe070"));
                        Area(x + 3, 19, x + 4, 21, Of("4a6a2a"));
                        Glow(x + 3, 16, 17f, "ff9a30", 0.6f);
                    }
                    break;
                case 3: // snow
                    Fade("eef6fc", "c8def0", "92b8dc", "6a94c4");
                    Hills(40, 92, 34f, 4.4f, "8aa6c4", "ffffff", 2);
                    Hills(24, 62, 24f, 7.7f, "a4bdd6", "ffffff", 2);
                    for (int x = 4; x < Wide; x += 10 + random.Next(13)) Tree(x, 18 + random.Next(8), 18 + random.Next(12), "3c6470", "e8f4fc");
                    Hills(10, 24, 22f, 1.1f, "dce9f4", "ffffff", 2);
                    for (int i = 0; i < 150; i++) Dot(random.Next(Wide), random.Next(High), Color.white, 0.9f);
                    break;
                case 4: // fire below
                    Bricks(new[] { "2a2024", "241b1f", "30242a", "281e20" }, 20, 14);
                    Hills(8, 40, 14f, 6.3f, "3a1c18", "7a2a16", 2);
                    for (int x = 0; x < Wide; x++)
                        for (int y = 0; y < 13 + (x / 4 * 7 % 5); y++) Dot(x, y, Of(y > 10 ? "ffd060" : (x / 3 + y / 2) % 4 == 0 ? "ffb030" : "f0601c"));
                    foreach (int x in new[] { 34, 160 })
                        for (int y = 0; y < High; y++) Area(x + (y / 9 * 5 % 3), y, x + 6 + (y / 7 * 3 % 3), y + 1, Of((y + x) % 5 == 0 ? "ffd060" : "f07020"));
                    Glow(96, 0, 100f, "ff5010", 0.55f);
                    Glow(37, 50, 40f, "ff5010", 0.4f);
                    Glow(163, 50, 40f, "ff5010", 0.4f);
                    for (int i = 0; i < 60; i++) Dot(random.Next(Wide), random.Next(14, High), Of("ffb040"), 0.8f);
                    break;
                case 5: // a geode
                    Bricks(new[] { "2e2444", "28203c", "352a4e", "2a2240" }, 14, 14);
                    Glow(96, 54, 104f, "8040d0", 0.45f);
                    for (int i = 0; i < 30; i++)
                    {
                        int x = random.Next(Wide);
                        bool cyan = i % 3 == 0;
                        Gem(x, 0, 12 + random.Next(38) * Mathf.Abs(x - 96) / 96 + random.Next(8), random.Next(-3, 4), cyan ? "3a9ab8" : "8048c0", cyan ? "a0f0ff" : "d0a0ff");
                    }
                    for (int i = 0; i < 16; i++)
                    {
                        int x = random.Next(Wide), high = 8 + random.Next(24);
                        for (int y = 0; y < high; y++) Area(x - (high - y) / 8 - 1, High - 1 - y, x + (high - y) / 8 + 1, High - y, Of(i % 2 == 0 ? "6a3cac" : "4a80c0"));
                    }
                    Stars(40, 10);
                    break;
                case 6: // the sun goes down
                    Fade("ffd890", "ffb070", "f0788a", "a05aa8", "5a4a98");
                    Area(82, 38, 110, 66, Of("fff0b0"));
                    Area(85, 36, 107, 68, Of("fff0b0"));
                    Glow(96, 52, 70f, "ff9050", 0.4f);
                    for (int i = 0; i < 8; i++)
                    {
                        int x = random.Next(Wide), y = random.Next(66, 100);
                        Area(x, y, x + random.Next(20, 44), y + 2, Of("ffc8b0"), 0.7f);
                    }
                    Area(0, 0, Wide, 38, Of("6a5ca0"));
                    for (int i = 0; i < 130; i++)
                    {
                        int x = random.Next(Wide), y = random.Next(38), wide = random.Next(3, 12);
                        Area(x, y, x + wide, y + 1, Of(Mathf.Abs(x - 96) < 20 + (38 - y) / 2 ? "ffd8a0" : "8a78b8"), 0.8f);
                    }
                    Hills(0, 14, 24f, 8.2f, "d8b880", "f0d8a0", 2);
                    break;
                default: // a stage
                    for (int x = 0; x < Wide; x++)
                        for (int y = 0; y < High; y++) canvas[y * Wide + x] = Of("a02838") * (0.55f + 0.45f * Mathf.Round((0.5f + 0.5f * Mathf.Sin(x * 0.55f)) * 4f) / 4f);
                    for (int x = 0; x < Wide; x++)
                    {
                        int hang = 88 + (int)(6f * Mathf.Abs(Mathf.Sin(x * Mathf.PI / 32f)) * -1f);
                        for (int y = hang; y < High; y++) Dot(x, y, Of(y < hang + 2 ? "e8b840" : "7a1c2c") * (0.8f + 0.2f * (x / 2 % 3) / 2f));
                    }
                    Area(0, 0, Wide, 13, Of("6a4428"));
                    for (int x = 0; x < Wide; x += 12) Area(x, 0, x + 1, 13, Of("4a2e1a"));
                    foreach (int side in new[] { -1, 1 })
                        for (int y = 0; y < High; y++)
                        {
                            int at = 96 + side * (High - y) * -1 / 3 + side * 62 * y / High, half = 4 + (High - y) / 5;
                            Area(at - half, y, at + half, y + 1, Of("fff0b0"), 0.16f);
                        }
                    for (int i = 0; i < 90; i++)
                    {
                        int x = random.Next(Wide), y = random.Next(High);
                        Area(x, y, x + 2, y + 1, Of(new[] { "ffd040", "50d0f0", "f060a0", "80e060" }[i % 4]));
                    }
                    break;
            }
            for (int i = 0; i < canvas.Length; i++) canvas[i].a = 1f;
            var made = new Texture2D(Wide, High, TextureFormat.RGBA32, false) { name = "Wall", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            made.SetPixels(canvas);
            made.Apply(false, true);
            return made;
        }
    }
}
