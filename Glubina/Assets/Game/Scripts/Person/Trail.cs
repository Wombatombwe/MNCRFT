using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>Small things that fly off a person who walks, see <see cref="Trait.Trail"/>.</summary>
    sealed class Trail
    {
        const int AtMost = 200;

        struct Speck
        {
            public Vector3 At, Way;
            public float Age, Life, Size, Turn, Spin;
            public Color32 Colour;
        }

        readonly struct Kind
        {
            public readonly string Shape;
            public readonly float Size, Life, Fall, Rise, Glow, Often;
            public readonly bool Upright;
            public readonly string[] Colours;

            public Kind(string shape, float size, float life, float fall, float rise, float glow, float often, bool upright, params string[] colours) =>
                (Shape, Size, Life, Fall, Rise, Glow, Often, Upright, Colours) = (shape, size, life, fall, rise, glow, often, upright, colours);
        }

        const string Square = "####/####/####/####", Leaf = "...##/..###/.####/####./#.+..", Heart = ".##.##./#+#####/#######/.#####./..###../...#...", Ring = "..##../.#..#./#+...#/#....#/.#..#./..##..",
            Coin = ".###./##+##/#+#+#/##+##/.###.", Note = "..####/..#..#/..#..#/..#..#/###.##/###.##", Star = "...#.../..###../#######/.#####./.##.##./.#...#.", Cloud = ".##../####./#+###/.####/..##.",
            Bat = "#.....#/##.#.##/#######/.#####./..#.#..", Feather = "....##/..+###/.+##+./.##+../#.+.../#.....", Bone = ".#..../###.../.###../..###./...###/....#.", Flake = "..#../#.#.#/.###./#.#.#/..#..", Bolt = "..##/.##./####/..#./.#..";

        static readonly Kind[] kinds =
        {
            default,
            new Kind(Square, 0.045f, 0.8f, 0.6f, 1.1f, 0.8f, 26f, false, "ffd050", "ff9030", "ff6020"),
            new Kind(Leaf, 0.1f, 1.7f, 0.5f, 0.7f, 0f, 9f, false, "6aa840", "8ac04a", "c0a040", "4a8a3a"),
            new Kind(Flake, 0.075f, 1.7f, 0.35f, 0.5f, 0.15f, 16f, false, "ffffff", "d8f0ff", "b8e0ff"),
            new Kind(Heart, 0.12f, 1.4f, -0.5f, 0.5f, 0.15f, 7f, true, "f04868", "ff80a0", "d83058"),
            new Kind(Ring, 0.11f, 1.7f, -0.7f, 0.4f, 0.1f, 9f, true, "a0e0ff", "c8f0ff", "80c8f0"),
            new Kind(Coin, 0.1f, 0.9f, 5f, 2.4f, 0.2f, 7f, true, "ffd040", "f0b020"),
            new Kind(Square, 0.07f, 1.2f, 0.1f, 0.35f, 0.25f, 130f, true, "f04040", "f0a030", "f0e040", "50d050", "40a0f0", "a050e0"),
            new Kind(Note, 0.12f, 1.6f, -0.5f, 0.6f, 0f, 6f, true, "3a3a52", "8040c0", "d04080", "3080c0"),
            new Kind(Cloud, 0.17f, 1.3f, -0.35f, 0.4f, 0f, 11f, true, "908c88", "b0aca8", "706c6a"),
            new Kind(Star, 0.11f, 1.2f, 0.1f, 0.6f, 0.6f, 10f, true, "ffe860", "fff4b0", "ffd030"),
            new Kind(Square, 0.055f, 1.8f, -0.6f, 0.3f, 0.9f, 14f, false, "50b0ff", "80e0ff", "4070ff"),
            new Kind(Square, 0.06f, 1.5f, -0.4f, 0.5f, 0.7f, 20f, false, "a040f0", "d070ff", "6020b0"),
            new Kind(Bat, 0.17f, 1.3f, -1.4f, 0.8f, 0f, 6f, true, "2a2230", "40304a"),
            new Kind(Feather, 0.13f, 2.1f, 0.35f, 0.7f, 0f, 6f, false, "ffffff", "e8e0f0", "d8e8f8"),
            new Kind(Bone, 0.11f, 1.4f, -0.1f, 0.8f, 0.45f, 7f, false, "a0f0b0", "e8f0d0", "60d080")
        };

        readonly List<Speck> specks = new List<Speck>();
        readonly Mesh mesh = new Mesh { name = "Trail" };
        readonly List<Vector3> corners = new List<Vector3>();
        readonly List<Vector2> places = new List<Vector2>();
        readonly List<Color32> colours = new List<Color32>();
        readonly List<int> triangles = new List<int>();
        static readonly int[] quad = { 0, 1, 2, 0, 2, 3 };
        int kind = -1, next;
        float owed;
        Texture2D shape;

        public static int Kinds => kinds.Length;
        public Material Look { get; }
        public Mesh Mesh => mesh;
        public int Count => specks.Count;

        public Trail(Shader shader)
        {
            Look = new Material(shader);
            mesh.MarkDynamic();
        }

        public void Destroy()
        {
            Object.Destroy(mesh);
            Object.Destroy(Look);
            if (shape) Object.Destroy(shape);
        }

        /// <param name="wanted">How many kinds of trails there are is told by <see cref="Trait.Trail"/>.</param>
        /// <param name="going">0 when nobody walks: then only a few come.</param>
        /// <param name="light">0 to 1, for those that do not shine themselves.</param>
        public void Tick(int wanted, Vector3 feet, Vector3 way, float going, float light, float seconds)
        {
            if (wanted != kind) Change(wanted);
            Kind of = kinds[kind];
            for (int i = specks.Count - 1; i >= 0; i--)
            {
                Speck speck = specks[i];
                speck.Age += seconds;
                if (speck.Age >= speck.Life)
                {
                    specks[i] = specks[specks.Count - 1];
                    specks.RemoveAt(specks.Count - 1);
                    continue;
                }
                speck.Way.y -= of.Fall * seconds;
                speck.Way *= Mathf.Exp(-seconds * 0.8f);
                speck.At += speck.Way * seconds;
                speck.Turn += speck.Spin * seconds;
                specks[i] = speck;
            }
            if (kind == 0) return;
            for (owed += seconds * of.Often * Mathf.Lerp(0.18f, 1f, going); owed >= 1f; owed--)
            {
                if (specks.Count >= AtMost) continue;
                // The rainbow comes in stripes, one above the other.
                float high = kind == 7 ? 0.25f + 0.1f * (next % 6) : Random.Range(0.05f, going > 0f ? 0.8f : 1.5f);
                Color colour = Of(of.Colours[kind == 7 ? 5 - next++ % 6 : Random.Range(0, of.Colours.Length)]);
                colour = Color.Lerp(colour * Mathf.Lerp(0.12f, 1f, light), colour, of.Glow * 2f);
                colour.a = Mathf.Max(0f, of.Glow - 0.3f);
                Vector2 aside = kind == 7 ? Vector2.zero : Random.insideUnitCircle * (going > 0f ? 0.28f : 0.5f);
                specks.Add(new Speck
                {
                    At = feet - way * 0.2f + new Vector3(aside.x, high, aside.y),
                    Way = kind == 7 ? Vector3.zero : new Vector3(Random.Range(-0.35f, 0.35f), of.Rise * Random.Range(0.5f, 1.1f), Random.Range(-0.35f, 0.35f)),
                    Life = of.Life * Random.Range(0.75f, 1.15f), Size = of.Size * (kind == 7 ? 1.4f : Random.Range(0.75f, 1.2f)), Turn = of.Upright ? Random.Range(-0.25f, 0.25f) * (kind == 7 ? 0f : 1f) : Random.Range(0f, 6f),
                    Spin = of.Upright ? 0f : Random.Range(-3f, 3f), Colour = colour
                });
            }
        }

        /// <summary>Moves all of them, for a person who walks on the spot.</summary>
        public void Drift(Vector3 by)
        {
            for (int i = 0; i < specks.Count; i++)
            {
                Speck speck = specks[i];
                speck.At += by;
                specks[i] = speck;
            }
        }

        /// <summary>Turns all of them to whoever looks.</summary>
        public void Build(Vector3 right, Vector3 up)
        {
            corners.Clear();
            places.Clear();
            colours.Clear();
            triangles.Clear();
            foreach (Speck speck in specks)
            {
                float t = speck.Age / speck.Life, size = speck.Size * Mathf.Min(1f, t * 8f) * (t > 0.6f ? (1f - t) / 0.4f : 1f) * 0.5f, cos = Mathf.Cos(speck.Turn) * size, sin = Mathf.Sin(speck.Turn) * size;
                Vector3 x = right * cos + up * sin, y = up * cos - right * sin;
                int first = corners.Count;
                corners.Add(speck.At - x - y);
                corners.Add(speck.At - x + y);
                corners.Add(speck.At + x + y);
                corners.Add(speck.At + x - y);
                places.Add(Vector2.zero);
                places.Add(Vector2.up);
                places.Add(Vector2.one);
                places.Add(Vector2.right);
                for (int i = 0; i < 4; i++) colours.Add(speck.Colour);
                foreach (int i in quad) triangles.Add(first + i);
            }
            mesh.Clear();
            mesh.SetVertices(corners);
            mesh.SetUVs(0, places);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
        }

        static Color Of(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out Color colour) ? colour : Color.white;

        /// <summary>For the button in the editor: the picture and the first colour.</summary>
        public static (Texture2D shape, Color colour) Sample(int kind) => kind == 0 ? (null, Color.clear) : (Draw(kinds[kind].Shape), Of(kinds[kind].Colours[0]));

        void Change(int wanted)
        {
            kind = wanted;
            specks.Clear();
            if (shape) Object.Destroy(shape);
            shape = null;
            if (kind == 0) return;
            shape = Draw(kinds[kind].Shape);
            Look.SetTexture("_Shape", shape);
        }

        // Rows from the top: # is full, + a little darker.
        static Texture2D Draw(string rows)
        {
            string[] lines = rows.Split('/');
            int size = Mathf.Max(lines.Length, lines[0].Length);
            var made = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            int left = (size - lines[0].Length) / 2, below = (size - lines.Length) / 2;
            for (int y = 0; y < lines.Length; y++)
                for (int x = 0; x < lines[y].Length; x++)
                    if (lines[y][x] != '.') pixels[(size - 1 - y - below) * size + x + left] = lines[y][x] == '#' ? new Color32(255, 255, 255, 255) : new Color32(180, 180, 180, 255);
            made.SetPixels32(pixels);
            made.Apply(false, false);
            return made;
        }
    }
}
