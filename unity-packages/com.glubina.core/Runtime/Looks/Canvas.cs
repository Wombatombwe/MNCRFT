using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>What a box is made of: the same kinds as for all other models of the game, see tools/assets/voxel.py.</summary>
    enum Kind : byte { Skin, Cloth, Leather, Metal, Gem, Glow, Wood, Fur, Hair, Bone, Rock, Lava, Scale, Plain }

    enum Face : byte { Left, Right, Bottom, Top, Back, Front }

    /// <summary>Whether something is drawn here on a face. x goes to the right and y down, both from 0.</summary>
    delegate bool Ink(Face face, int x, int y, int wide, int high);

    /// <summary>How a box is painted.</summary>
    sealed class Paint
    {
        public Kind Kind;
        public Rgb Colour, Second;
        /// <summary>See <see cref="Patterns"/>.</summary>
        public int Pattern;
        /// <summary>Drawn over the rest in one colour.</summary>
        public Ink Ink;
        public Rgb InkColour;
        public bool InkGlows;

        public Paint(Kind kind, Rgb colour, int pattern = 0, Rgb second = default) => (Kind, Colour, Pattern, Second) = (kind, colour, pattern, second);
        public Paint(Kind kind, string colour) : this(kind, Rgb.Hex(colour)) { }

        public Paint With(Ink ink, Rgb colour, bool glows = false) => new Paint(Kind, Colour, Pattern, Second) { Ink = ink, InkColour = colour, InkGlows = glows };
        public Paint Darker(float by = 0.72f) => new Paint(Kind, Colour * by, Pattern, Second * by);
    }

    /// <summary>A small drawing on one face: rows of letters, each with a colour. A full stop leaves what is there.</summary>
    sealed class Pic
    {
        public Face Face;
        public string[] Rows;
        public int? Left, Top;
        public (char letter, Rgb colour, bool glows)[] Colours;

        public Pic(Face face, string rows, int? left, int? top, params (char, Rgb, bool)[] colours) => (Face, Rows, Left, Top, Colours) = (face, rows.Split('|'), left, top, colours);

        /// <summary>The same seen in a mirror.</summary>
        public Pic Turned(int wide)
        {
            var rows = new string[Rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                char[] row = Rows[i].ToCharArray();
                Array.Reverse(row);
                rows[i] = new string(row);
            }
            Face face = Face == Face.Left ? Face.Right : Face == Face.Right ? Face.Left : Face;
            return new Pic(face, "", Left.HasValue ? wide - Left.Value - Rows[0].Length : (int?)null, Top, Colours) { Rows = rows };
        }
    }

    sealed class Bit
    {
        public Part Part;
        public float X0, Y0, Z0, X1, Y1, Z1;
        public Paint Paint;
        public Pic[] Pics;

        internal float Low(int axis) => axis == 0 ? X0 : axis == 1 ? Y0 : Z0;
        internal float High(int axis) => axis == 0 ? X1 : axis == 1 ? Y1 : Z1;
        internal float Size(int axis) => High(axis) - Low(axis);
    }

    /// <summary>Paints the faces of boxes, two texels to a sixteenth of a metre, and lays them into one picture.</summary>
    static class Canvas
    {
        const int Density = 2, Width = 512, Margin = 2;
        const float Unit = 1f / 16f;
        // In the alpha of the picture.
        const float Glows = 0f, Gem = 0.45f, Metal = 0.7f, Dull = 1f;

        /// <summary>For each face: the axis it looks along, whether to the larger end, the axis that goes to the right for who looks at it and its sign, and the one that goes up.</summary>
        static readonly (int axis, bool end, int right, int sign, int up)[] Faces =
        {
            (0, false, 2, -1, 1), (0, true, 2, 1, 1), (1, false, 0, -1, 2), (1, true, 0, 1, 2), (2, false, 0, 1, 1), (2, true, 0, -1, 1)
        };

        internal static int Texels(float size) => Math.Max(1, (int)Math.Round(size * Density));

        static uint Hash(uint a, int b, int c)
        {
            uint h = unchecked((a ^ (uint)b * 374761393u) * 668265263u ^ (uint)c * 2246822519u);
            h = unchecked((h ^ h >> 15) * 2654435761u);
            return h ^ h >> 13;
        }

        internal static float Chance(uint seed, int x, int y) => (Hash(seed, x, y) & 0xFFFFFF) / 16777216f;

        /// <summary>Steps of light, about -3 to 3. Shadows lean to blue, lights to yellow.</summary>
        static Rgb Shaded(Rgb c, float tone)
        {
            float k = 1f + 0.11f * tone;
            float r = tone < 0f ? 0.004f * tone : 0.010f * tone, g = tone < 0f ? 0f : 0.006f * tone, b = tone < 0f ? -0.012f * tone : -0.006f * tone;
            return new Rgb(Limit(c.R * k + r), Limit(c.G * k + g), Limit(c.B * k + b));
        }

        static float Limit(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        sealed class Patch
        {
            public Bit Bit;
            public int Face, W, H, X, Y;
            public Rgb[] Colours;
            public float[] Made;
        }

        internal static Suit Paint(List<Bit> boxes, Func<Part, (float x, float y, float z)> point, Func<Part, float> scale, float size)
        {
            var patches = new List<Patch>(boxes.Count * 6);
            var near = new List<Bit>();
            foreach (Bit box in boxes)
                for (int face = 0; face < 6; face++)
                {
                    var patch = new Patch { Bit = box, Face = face, W = Texels(box.Size(Faces[face].right)), H = Texels(box.Size(Faces[face].up)) };
                    Draw(patch, boxes, near);
                    patches.Add(patch);
                }
            var suit = new Suit { Size = size };
            Pack(suit, patches);
            for (int part = 0; part < Suit.Parts; part++) suit.Meshes[part] = Mesh((Part)part, patches, suit, point((Part)part), scale((Part)part));
            return suit;
        }

        static void Draw(Patch patch, List<Bit> boxes, List<Bit> near)
        {
            Bit box = patch.Bit;
            var (axis, end, right, sign, up) = Faces[patch.Face];
            int w = patch.W, h = patch.H;
            Paint paint = box.Paint;
            uint seed = Hash(Hash((uint)paint.Kind * 97u + (uint)patch.Face, (int)Math.Round(box.X0 * 10f), (int)Math.Round(box.Y0 * 10f)), (int)Math.Round(box.Z0 * 10f), (int)box.Part);
            var colours = patch.Colours = new Rgb[w * h];
            var made = patch.Made = new float[w * h];
            bool side = axis != 1, upright = box.Size(up) >= box.Size(right);
            float u0 = (sign > 0 ? box.Low(right) : -box.High(right)) * Density, v0 = box.High(up) * Density;
            // Boxes of the same part that may stand in the light.
            near.Clear();
            float at = end ? box.High(axis) : box.Low(axis);
            foreach (Bit other in boxes)
            {
                if (other.Part != box.Part || other == box) continue;
                float reach = end ? other.High(axis) - at : at - other.Low(axis);
                if (reach <= 0.01f) continue;
                if (end ? other.Low(axis) > at + 4f : other.High(axis) < at - 4f) continue;
                if (other.Low(right) > box.High(right) + 4f || other.High(right) < box.Low(right) - 4f || other.Low(up) > box.High(up) + 4f || other.High(up) < box.Low(up) - 4f) continue;
                near.Add(other);
            }
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                // Patterns go on from box to box.
                int a = (int)Math.Floor(u0 + x + 0.5f), b = (int)Math.Floor(v0 - y - 0.5f);
                Rgb colour = Patterns.Dye(paint, seed, a, b, axis == 0, out bool glows);
                float tone = Tone(paint.Kind, seed, x, y, w, h, side, upright, out float alpha, ref colour);
                if (side && h > 3 && paint.Kind != Kind.Plain && paint.Kind != Kind.Glow) tone += y == 0 ? 0.9f : y == h - 1 ? -0.9f : 0f;
                else if (!side) tone += 0.3f;
                colours[i] = glows ? colour : Shaded(colour, (float)Math.Round(tone * 2f) / 2f);
                made[i] = glows ? Glows : alpha;
                if (paint.Ink == null || !paint.Ink((Face)patch.Face, x, y, w, h)) continue;
                colours[i] = paint.InkGlows ? paint.InkColour : Rgb.Mix(colours[i], paint.InkColour, 0.8f);
                if (paint.InkGlows) made[i] = Glows;
            }
            foreach (Pic pic in box.Pics)
                if ((int)pic.Face == patch.Face) Put(patch, pic);
            float strength = patch.Face == (int)Face.Top ? 1.06f : patch.Face == (int)Face.Bottom ? 0.8f : 1f;
            float r0 = box.Low(right), r1 = box.High(right), o0 = box.Low(up), o1 = box.High(up);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (made[i] == Glows) continue;
                float s = (x + 0.5f) / w, t = 1f - (y + 0.5f) / h, open = 1f;
                float pr = sign > 0 ? r0 + s * (r1 - r0) : r1 - s * (r1 - r0), pu = o0 + t * (o1 - o0);
                if (near.Count > 0)
                    open -= 0.26f * Shut(near, axis, right, up, at + (end ? 0.7f : -0.7f), pr, pu, 0.7f)
                        + 0.24f * Shut(near, axis, right, up, at + (end ? 1.8f : -1.8f), pr, pu, 1.8f)
                        + 0.2f * Shut(near, axis, right, up, at + (end ? 4f : -4f), pr, pu, 4f);
                colours[i] *= open * strength;
            }
        }

        static float Shut(List<Bit> near, int axis, int right, int up, float pa, float pr, float pu, float reach)
        {
            float best = reach * reach;
            foreach (Bit box in near)
            {
                float a = Math.Max(0f, Math.Max(box.Low(axis) - pa, pa - box.High(axis))), b = Math.Max(0f, Math.Max(box.Low(right) - pr, pr - box.High(right))),
                    c = Math.Max(0f, Math.Max(box.Low(up) - pu, pu - box.High(up)));
                float far = a * a + b * b + c * c;
                if (far < best) best = far;
                if (best <= 0f) return 1f;
            }
            return 1f - (float)Math.Sqrt(best) / reach;
        }

        static float Lump(uint seed, int x, int y, int size) =>
            Chance(seed + 5u, (y + (int)(Hash(seed + 6u, x, y) & 1)) / size, 100 + (x + (int)(Hash(seed + 7u, x, y) & 1)) / size);

        static float Tone(Kind kind, uint seed, int x, int y, int w, int h, bool side, bool upright, out float alpha, ref Rgb colour)
        {
            float dot = Chance(seed, x, y), lump = Lump(seed, x, y, 3), tone;
            alpha = Dull;
            switch (kind)
            {
                case Kind.Glow:
                    float middle = Math.Min(Math.Min(x, w - 1 - x) / (float)w, Math.Min(y, h - 1 - y) / (float)h) * 4f;
                    alpha = Glows;
                    return Math.Max(-2f, Math.Min(1.5f, (float)Math.Round((middle - 0.8f) * 1.2f + dot - 0.5f)));
                case Kind.Gem:
                    alpha = Gem;
                    return ((x + y) % 5 < 2 ? 1.4f : -0.6f) + (dot > 0.86f ? 2f : 0f) - (lump > 0.7f ? 1.2f : 0f);
                case Kind.Metal:
                    alpha = Metal;
                    return ((x + 2 * y + (int)(seed % 9)) % 11 < 3 ? 0.9f : 0f) + (dot - 0.5f) * 0.9f - (lump > 0.82f ? 1f : 0f);
                case Kind.Wood:
                {
                    int a = upright ? y : x, b = upright ? x : y;
                    if (Chance(seed + 2u, a / 4, b) > 0.86f) return -2.6f;
                    return (Chance(seed + 1u, 0, b) - 0.5f) * 3f + (dot - 0.5f) * 0.8f;
                }
                case Kind.Fur:
                    return (Chance(seed + 1u, (y + x * 7 % 3) / 3, x) - 0.45f) * 3.4f + (dot - 0.5f) * 0.8f;
                case Kind.Cloth:
                    tone = (float)Math.Sin(x * 1.3f + (seed & 63) * 0.1f) * 0.5f + ((x + y) % 2 - 0.5f) * 0.45f + (lump - 0.5f) * 1.1f;
                    if (side && h > 4) tone += y == h - 1 ? -1.6f : y == h - 2 ? 0.8f : 0f;
                    return tone;
                case Kind.Leather:
                    if (h > 5 && w > 5 && (Math.Min(x, w - 1 - x) == 1 || Math.Min(y, h - 1 - y) == 1) && (x + y) % 2 == 0) return 2.2f;
                    return (lump - 0.5f) * 1.8f + (dot - 0.5f) * 0.7f;
                case Kind.Scale:
                    return (y % 3 == 2 ? -1.5f : (x + y / 3 * 3) % 6 == 0 ? -0.9f : 0.5f) + (y % 3 == 0 ? 0.9f : 0f) + (lump - 0.5f) * 1.2f;
                case Kind.Rock:
                case Kind.Lava:
                {
                    // Stones: the nearest of points scattered one to a square of five.
                    float first = 99f, second = 99f, own = 0f;
                    for (int j = y / 5 - 1; j <= y / 5 + 1; j++)
                    for (int i = x / 5 - 1; i <= x / 5 + 1; i++)
                    {
                        float dx = (i + Chance(seed + 3u, i, j)) * 5f - x, dy = (j + Chance(seed + 4u, i, j)) * 5f - y, far = (float)Math.Sqrt(dx * dx * 0.72f + dy * dy);
                        if (far < first) (second, first, own) = (first, far, Chance(seed + 8u, i, j));
                        else if (far < second) second = far;
                    }
                    if (second - first >= 0.75f) return (own - 0.45f) * 3f + (dot - 0.5f) * 1.1f;
                    if (kind == Kind.Rock || Lump(seed + 9u, x, y, 6) < 0.3f) return -3.4f;
                    alpha = Glows;
                    colour = Rgb.Hex(dot > 0.6f ? "ffc04a" : "ff7a22");
                    return 0f;
                }
                case Kind.Bone: return (y / (float)Math.Max(h - 1, 1) - 0.4f) * -1.8f + (dot - 0.5f) * 0.9f;
                case Kind.Hair: return (Chance(seed + 1u, 0, x) - 0.45f) * 3f + ((y + x * 2) % 5 == 0 ? -0.9f : 0f) + (dot - 0.5f) * 0.7f;
                case Kind.Plain: return 0f;
                default: return (lump - 0.5f) * 1.1f + (dot - 0.5f) * 0.6f;
            }
        }

        static void Put(Patch patch, Pic pic)
        {
            int left = pic.Left ?? (patch.W - pic.Rows[0].Length) / 2, top = pic.Top ?? (patch.H - pic.Rows.Length) / 2;
            for (int j = 0; j < pic.Rows.Length; j++)
            for (int i = 0; i < pic.Rows[j].Length; i++)
            {
                int x = left + i, y = top + j;
                if (x < 0 || y < 0 || x >= patch.W || y >= patch.H) continue;
                foreach (var (letter, colour, glows) in pic.Colours)
                {
                    if (letter != pic.Rows[j][i]) continue;
                    patch.Colours[y * patch.W + x] = colour;
                    patch.Made[y * patch.W + x] = glows ? Glows : Dull;
                    break;
                }
            }
        }

        /// <summary>Sides are multiples of four with a margin of two, so two smaller copies of the picture stay clean.</summary>
        static void Pack(Suit suit, List<Patch> patches)
        {
            var order = new List<Patch>(patches);
            order.Sort((a, b) => a.H != b.H ? b.H - a.H : b.W - a.W);
            // The first corner stays empty: nought means "no skin" to the shader.
            int left = 8, top = 0, row = 8;
            foreach (Patch patch in order)
            {
                int w = (patch.W + 2 * Margin + 3) / 4 * 4, h = (patch.H + 2 * Margin + 3) / 4 * 4;
                if (left + w > Width) (left, top, row) = (0, top + row, 0);
                (patch.X, patch.Y) = (left + Margin, top + Margin);
                left += w;
                row = Math.Max(row, h);
            }
            int high = (top + row + 15) / 16 * 16;
            var pixels = new byte[Width * high * 4];
            foreach (Patch patch in order)
            {
                int w = (patch.W + 2 * Margin + 3) / 4 * 4, h = (patch.H + 2 * Margin + 3) / 4 * 4;
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int from = Math.Max(0, Math.Min(patch.H - 1, y - Margin)) * patch.W + Math.Max(0, Math.Min(patch.W - 1, x - Margin));
                    // Unity counts rows from below.
                    int to = ((high - 1 - (patch.Y - Margin + y)) * Width + patch.X - Margin + x) * 4;
                    Rgb c = patch.Colours[from];
                    pixels[to] = (byte)(Limit(c.R) * 255f + 0.5f);
                    pixels[to + 1] = (byte)(Limit(c.G) * 255f + 0.5f);
                    pixels[to + 2] = (byte)(Limit(c.B) * 255f + 0.5f);
                    pixels[to + 3] = (byte)(patch.Made[from] * 255f + 0.5f);
                }
            }
            (suit.Pixels, suit.Width, suit.High) = (pixels, Width, high);
        }

        static SuitPart Mesh(Part part, List<Patch> patches, Suit suit, (float x, float y, float z) point, float scale)
        {
            int count = 0;
            foreach (Patch patch in patches)
                if (patch.Bit.Part == part) count++;
            if (count == 0) return null;
            var mesh = new SuitPart
            {
                Part = part, X = point.x * Unit, Y = point.y * Unit, Z = point.z * Unit,
                Corners = new float[count * 48], Normals = new float[count * 48], Places = new float[count * 32], Triangles = new int[count * 54]
            };
            float[] middle = { point.x, point.y, point.z };
            int corner = 0, triangle = 0;
            var q = new float[3];
            var n = new float[3];
            foreach (Patch patch in patches)
            {
                if (patch.Bit.Part != part) continue;
                Bit box = patch.Bit;
                var (axis, end, right, sign, up) = Faces[patch.Face];
                float sr = box.Size(right), su = box.Size(up), bevel = Math.Min(0.2f, 0.22f * Math.Min(box.Size(0), Math.Min(box.Size(1), box.Size(2))));
                int start = corner;
                // Three by three: the flat middle and half of the slim edges around it.
                for (int j = 0; j < 4; j++)
                for (int i = 0; i < 4; i++)
                {
                    float s = i == 0 ? 0f : i == 1 ? bevel : i == 2 ? sr - bevel : sr, t = j == 0 ? 0f : j == 1 ? bevel : j == 2 ? su - bevel : su;
                    float ns = i == 0 ? -1f : i == 3 ? 1f : 0f, nt = j == 0 ? -1f : j == 3 ? 1f : 0f;
                    float longer = (float)Math.Sqrt(1f + ns * ns + nt * nt);
                    n[axis] = (end ? 1f : -1f) / longer;
                    n[right] = ns * sign / longer;
                    n[up] = nt / longer;
                    // The corner of a rounded edge lies a little inside.
                    float sink = bevel * (1f - 1f / longer);
                    q[axis] = end ? box.High(axis) - sink : box.Low(axis) + sink;
                    float along = i == 0 ? bevel * (1f - 1f / longer) : i == 3 ? sr - bevel * (1f - 1f / longer) : s;
                    float over = j == 0 ? bevel * (1f - 1f / longer) : j == 3 ? su - bevel * (1f - 1f / longer) : t;
                    q[right] = sign > 0 ? box.Low(right) + along : box.High(right) - along;
                    q[up] = box.Low(up) + over;
                    for (int k = 0; k < 3; k++)
                    {
                        mesh.Corners[corner * 3 + k] = (q[k] - middle[k]) * Unit * scale;
                        mesh.Normals[corner * 3 + k] = n[k];
                    }
                    mesh.Places[corner * 2] = (patch.X + s / sr * patch.W) / suit.Width;
                    mesh.Places[corner * 2 + 1] = 1f - (patch.Y + (1f - t / su) * patch.H) / suit.High;
                    corner++;
                }
                for (int j = 0; j < 3; j++)
                for (int i = 0; i < 3; i++)
                {
                    int a = start + 4 * j + i;
                    foreach (int c in new[] { a, a + 4, a + 5, a, a + 5, a + 1 }) mesh.Triangles[triangle++] = c;
                }
            }
            return mesh;
        }
    }

    /// <summary>Drawings that cover cloth and skin.</summary>
    static class Patterns
    {
        /// <summary>Those for clothes are 0 to 19; the ones for skin come after them.</summary>
        internal const int Skin = 20, Hair = 40;

        static readonly string[] Runes = { "#.#|.##|#.#|#..", "##.|#.#|##.|#.#", ".#.|###|.#.|.#.", "#..|##.|#.#|##.", "#.#|#.#|.#.|.#.", "###|..#|.#.|#.." };

        /// <param name="a">Texels to the right, <paramref name="b"/> up, both counted from the middle of the person.</param>
        internal static Rgb Dye(Paint paint, uint seed, int a, int b, bool sideways, out bool glows)
        {
            glows = false;
            Rgb one = paint.Colour, two = paint.Second;
            if (paint.Pattern == 0) return one;
            int Cycle(int v, int n) => (v % n + n) % n;
            float Noise(int size, uint more) => Canvas.Chance(more, Cycle(a, 4096) / size, Cycle(b, 4096) / size);
            bool on = false;
            switch (paint.Pattern)
            {
                case 1: on = Cycle(b, 6) < 3; break;
                case 2: on = Cycle(a, 4) < 2; break;
                case 3: on = Cycle(b, 3) == 0; break;
                case 4: on = Cycle(a, 6) < 3 != Cycle(b, 6) < 3; break;
                case 5:
                {
                    // Tartan: two bands mix, thin threads over them.
                    float mix = (Cycle(a, 8) < 3 ? 0.5f : 0f) + (Cycle(b, 8) < 3 ? 0.5f : 0f);
                    Rgb cloth = Rgb.Mix(one, two, mix);
                    return Cycle(a, 8) == 5 || Cycle(b, 8) == 5 ? Rgb.Mix(cloth, new Rgb(1f, 0.95f, 0.8f), 0.45f) : cloth;
                }
                case 6: on = Cycle(b, 4) < 2 && Cycle(a + (Cycle(b, 8) < 4 ? 0 : 3), 6) < 2; break;
                case 7: on = Math.Abs(Cycle(a, 8) - 3.5f) + Math.Abs(Cycle(b, 10) - 4.5f) * 0.8f < 3.4f; break;
                case 8: on = Cycle(b + Math.Abs(Cycle(a, 8) - 4), 6) < 3; break;
                case 9: on = !sideways && a >= 0; break;
                case 10: return Rgb.Mix(two, one, Math.Max(0f, Math.Min(1f, (float)Math.Round((b - 8) / 30f * 8f) / 8f)));
                case 11:
                {
                    int row = Cycle(b, 10), column = Cycle(a + (Cycle(b, 20) < 10 ? 0 : 5), 10);
                    on = Math.Abs(column - 3) + Math.Abs(row - 3) <= 1 || (column == 3 && row <= 5 && row >= 1) || (row == 3 && column >= 1 && column <= 5);
                    break;
                }
                case 12:
                {
                    float spot = Noise(3, 71u) * 0.6f + Noise(5, 72u) * 0.4f;
                    return spot > 0.6f ? two : spot < 0.34f ? one * 0.62f : one;
                }
                case 13:
                {
                    if (Noise(6, 73u) < 0.72f) return one;
                    bool seam = Cycle(a, 6) == 0 || Cycle(b, 6) == 0 || Cycle(a, 6) == 5 || Cycle(b, 6) == 5;
                    return seam ? (a + b) % 2 == 0 ? one * 0.45f : two * 0.9f : two;
                }
                case 14:
                {
                    int x = Cycle(a, 5), y = 5 - Cycle(b, 6);
                    string[] rune = Runes[(int)(Canvas.Chance(74u, Cycle(a, 4000) / 5, Cycle(b, 4002) / 6) * Runes.Length)].Split('|');
                    glows = x < 3 && y < 4 && rune[y][x] == '#' && Canvas.Chance(75u, Cycle(a, 4000) / 5, Cycle(b, 4002) / 6) > 0.35f;
                    return glows ? two : one;
                }
                case 15:
                    on = Cycle(b, 4) == 0 || Cycle(a + (Cycle(b, 8) < 4 ? 0 : 3), 6) == 0;
                    break;
                case 16:
                {
                    float tongue = 12f + 8f * Canvas.Chance(76u, Cycle(a, 4096) / 2, 0) + 5f * Math.Abs((float)Math.Sin(a * 0.7f));
                    float from = b > 20 ? b - 20f : b;
                    return from < tongue * 0.45f ? Rgb.Mix(two, new Rgb(1f, 0.92f, 0.5f), 0.55f) : from < tongue ? two : one;
                }
                case 17:
                {
                    int x = Cycle(a + (Cycle(b, 14) < 7 ? 0 : 4), 8), y = 6 - Cycle(b, 7);
                    string[] heart = { ".#.#.", "#####", "#####", ".###.", "..#.." };
                    on = x < 5 && y < 5 && heart[y][x] == '#';
                    break;
                }
                case 18:
                    // Bones: a spine in the middle and ribs to both sides.
                    on = sideways ? Cycle(b, 4) < 2 : a == 0 || a == -1 || (Cycle(b, 4) < 2 && Math.Abs(a + 0.5f) < 6.5f);
                    break;
                case 19: return Rgb.Hue(Cycle(b, 21) / 3 / 7f, 0.62f, 0.9f);

                case Skin + 1: on = Canvas.Chance(81u, a, b) > 0.87f; return on ? Rgb.Mix(one, two, 0.45f) : one;
                case Skin + 2: on = Noise(4, 82u) * 0.55f + Noise(7, 83u) * 0.45f > 0.56f; break;
                case Skin + 3: on = Cycle(b * 2 + (int)(3.4f * (float)Math.Sin(a * 0.55f)), 9) < 3 && Canvas.Chance(84u, a / 3, b / 4) > 0.2f; break;
                case Skin + 4:
                {
                    int x = Cycle(a + (Cycle(b, 10) < 5 ? 0 : 3), 6), y = Cycle(b, 5);
                    if (x > 3 || y > 3) return one;
                    bool ring = x == 0 || y == 0 || x == 3 || y == 3;
                    if (ring) return (x == 0 || x == 3) && (y == 0 || y == 3) || Canvas.Chance(85u, a, b) > 0.85f ? one : two;
                    return Rgb.Mix(one, two, 0.35f);
                }
                case Skin + 5: on = Cycle(b + (int)(1.6f * (float)Math.Sin(a * 0.4f)), 5) < 2; break;
                case Skin + 13:
                    glows = Canvas.Chance(86u, a, b) > 0.93f;
                    return glows ? Rgb.Mix(two, new Rgb(1f, 1f, 1f), Canvas.Chance(87u, a, b) * 0.6f) : Rgb.Mix(one, two, Noise(6, 88u) * 0.3f);
                case Skin + 14:
                {
                    // Sewn together from different pieces.
                    int x = Cycle(a, 11), y = Cycle(b, 13);
                    if (x == 5 && Cycle(b, 26) < 13 || y == 6 && Cycle(a, 22) < 11) return (a + b) % 2 == 0 ? two * 0.5f : one * 0.55f;
                    return Canvas.Chance(89u, Cycle(a + 5, 4400) / 11, Cycle(b + 6, 4420) / 13) > 0.5f ? Rgb.Mix(one, two, 0.4f) : one;
                }
                case Skin + 15:
                {
                    int x = Cycle(a, 7), y = Cycle(b, 9);
                    glows = x == 3 && y != 4 || y == 4 && Cycle(a, 14) > 3 || (x == 2 || x == 4) && y == 0;
                    return glows ? two : one;
                }
                // Hair: tips, roots, strands, strands that glow.
                case Hair + 1: on = b < 45 + (int)(Canvas.Chance(91u, a, sideways ? 1 : 0) * 4f); break;
                case Hair + 2: on = b > 53 - (int)(Canvas.Chance(92u, a, sideways ? 1 : 0) * 3f); break;
                case Hair + 3: on = Canvas.Chance(93u, Cycle(a, 4096) / 2, sideways ? 1 : 0) > 0.62f; break;
                case Hair + 7:
                    glows = Canvas.Chance(94u, a, sideways ? 1 : 0) > 0.8f;
                    return glows ? two : one;
            }
            return on ? two : one;
        }
    }
}
