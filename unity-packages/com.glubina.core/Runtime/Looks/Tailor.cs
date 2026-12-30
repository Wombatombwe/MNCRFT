using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>
    /// Makes a person out of boxes and paints them. Measures are sixteenths of a metre: X to the person's right, Y up, Z forward.
    /// Touches nothing outside itself, so it may work on any thread.
    /// </summary>
    public sealed partial class Tailor
    {
        const float Hip = 11f, Knee = 5.8f, Elbow = 15.2f, Grip = 10.7f, Shoulder = 19.2f, Nape = 20.5f, Crown = Nape + 8f;

        static readonly Rgb Dark = Rgb.Hex("1a161c"), White = Rgb.Hex("f0ece4"), Gold = Rgb.Hex("e6bc4a"), Iron = Rgb.Hex("9aa0a8"), Steel = Rgb.Hex("c9ced6"), Brown = Rgb.Hex("6b4326"),
            Bone = Rgb.Hex("e2d8be"), Red = Rgb.Hex("c0352e"), Leaf = Rgb.Hex("5f9a3c"), Fire = Rgb.Hex("ffb040"), Ice = Rgb.Hex("9fe4f8"), Rose = Rgb.Hex("e58a86"), Straw = Rgb.Hex("dcb85e");

        readonly Persona looks;
        readonly List<Bit> boxes = new List<Bit>();
        readonly Paint skin, hair, beard;
        /// <summary>Half widths and depths of this person.</summary>
        readonly float chest, waist, hips, deep, arm, leg, armAt, legAt, belly;
        static readonly Pic[] Plain = new Pic[0];

        /// <param name="worn">Armour by <see cref="Slot"/>, or null for none.</param>
        public static Suit Sew(Persona looks, Block[] worn = null)
        {
            var tailor = new Tailor(looks);
            worn?.CopyTo(tailor.worn, 0);
            tailor.Make();
            float head = 1f + 0.16f * looks.Measure(Trait.HeadSize);
            bool OnHead(Part part) => part == Part.Head || Suit.On(part) == Part.Head;
            Suit suit = Canvas.Paint(tailor.boxes, tailor.Point, part => OnHead(part) ? head : 1f, 1f + 0.07f * looks.Measure(Trait.Height));
            foreach (SuitPart part in suit.Meshes)
                if (part != null && OnHead(part.Part)) (part.X, part.Y, part.Z) = (part.X * head, Nape / 16f + (part.Y - Nape / 16f) * head, part.Z * head);
            return suit;
        }

        /// <summary>How many boxes, for tests.</summary>
        internal static List<Bit> Cut(Persona looks, Block[] worn = null)
        {
            var tailor = new Tailor(looks);
            worn?.CopyTo(tailor.worn, 0);
            tailor.Make();
            return tailor.boxes;
        }

        int this[Trait trait] => looks[trait];
        Rgb Dye(Trait trait) => looks.Colour(trait);

        Tailor(Persona persona, float apart = 0f)
        {
            looks = persona;
            float bulk = looks.Measure(Trait.Bulk);
            deep = 2.2f + 0.45f * bulk;
            arm = 1.6f + 0.35f * looks.Measure(Trait.Arms) + 0.15f * bulk;
            leg = 1.95f + 0.35f * looks.Measure(Trait.Legs) + 0.15f * bulk;
            belly = Math.Max(0f, looks.Measure(Trait.Belly)) * 2.6f;
            chest = 4.1f + 0.75f * looks.Measure(Trait.Shoulders) + 0.35f * bulk;
            // Straight, athlete, hourglass, barrel, slender, pear, block.
            waist = chest + new[] { -0.2f, -1f, -1.1f, 0.5f, -0.7f, -0.2f, 0.1f }[this[Trait.Silhouette]] + 0.35f * looks.Measure(Trait.Belly);
            chest += new[] { 0f, 0.6f, 0.1f, 0f, -0.6f, -0.5f, 0.3f }[this[Trait.Silhouette]];
            hips = Math.Max(2f * leg - 0.1f, waist - 0.4f) + new[] { 0f, 0f, 0.35f, 0.2f, 0f, 0.6f, 0.4f }[this[Trait.Silhouette]];
            legAt = Math.Max(leg, hips - leg - 0.05f) + apart;
            armAt = chest + arm - 0.05f;

            hair = HairPaint();
            beard = new Paint(Kind.Hair, this[Trait.BeardColour] > 0 ? Dye(Trait.BeardColour) : HairColour);
            skin = SkinPaint();
        }

        Paint SkinPaint()
        {
            int kind = this[Trait.SkinKind];
            // Plain, freckles, patches, tiger, leopard, zebra, scales, fur, stone, wood, metal, jelly, lava, stars, sewn, circuits.
            Kind made = kind == 6 ? Kind.Scale : kind == 7 ? Kind.Fur : kind == 8 ? Kind.Rock : kind == 9 ? Kind.Wood : kind == 10 ? Kind.Metal : kind == 11 ? Kind.Gem : kind == 12 ? Kind.Lava : Kind.Skin;
            Rgb second = Dye(Trait.SkinSecond);
            if (kind >= 6 && kind <= 12) return new Paint(made, Dye(Trait.Skin), kind == 12 ? 0 : Patterns.Skin + 2, Rgb.Mix(Dye(Trait.Skin), second, 0.45f));
            return new Paint(made, Dye(Trait.Skin), kind == 0 ? 0 : Patterns.Skin + kind, second);
        }

        (float, float, float) Point(Part part)
        {
            switch (part)
            {
                case Part.Body: return (0f, Hip, 0f);
                case Part.Head: return (0f, Nape, 0f);
                case Part.Lid: return (0f, Nape + 4f, 4f);
                case Part.Jaw: return (0f, Nape + 2f, 3f);
                case Part.Mane: return (0f, Nape + 4.5f, -4f);
                case Part.Spinner: return (0f, Nape + 10.6f, 0f);
                case Part.Above: return (0f, Nape + 12.5f, 0f);
                case Part.ArmR: return (armAt, Shoulder, 0f);
                case Part.ArmL: return (-armAt, Shoulder, 0f);
                case Part.ForeR: return (armAt, Elbow, 0f);
                case Part.ForeL: return (-armAt, Elbow, 0f);
                case Part.HandR: return (armAt, Grip, 0f);
                case Part.HandL: return (-armAt, Grip, 0f);
                case Part.LegR: return (legAt, Hip, 0f);
                case Part.LegL: return (-legAt, Hip, 0f);
                case Part.ShinR: return (legAt, Knee, 0f);
                case Part.ShinL: return (-legAt, Knee, 0f);
                case Part.Cloak: return (0f, 19.8f, -deep - 0.4f);
                case Part.CloakLow: return (0f, 11.4f, -deep - 0.8f);
                case Part.Tail0: return (0f, 11.6f, -deep);
                case Part.Tail1: return (0f, 10.4f, -deep - 4.5f);
                case Part.Tail2: return (0f, 10.4f, -deep - 8.6f);
                case Part.WingR: return (1.4f, 17f, -deep - 0.3f);
                case Part.WingL: return (-1.4f, 17f, -deep - 0.3f);
                default: return (-armAt, 20.4f, 0f);
            }
        }

        // ---- Boxes.

        Bit Add(Part part, float x0, float y0, float z0, float x1, float y1, float z1, Paint paint, params Pic[] pics)
        {
            var box = new Bit
            {
                Part = part, X0 = Math.Min(x0, x1), Y0 = Math.Min(y0, y1), Z0 = Math.Min(z0, z1), X1 = Math.Max(x0, x1), Y1 = Math.Max(y0, y1), Z1 = Math.Max(z0, z1),
                Paint = paint, Pics = pics ?? Plain
            };
            boxes.Add(box);
            return box;
        }

        /// <summary>The same box on both sides: given for the right one. Parts of limbs change sides too.</summary>
        void Both(Part part, float x0, float y0, float z0, float x1, float y1, float z1, Paint paint, params Pic[] pics)
        {
            Add(part, x0, y0, z0, x1, y1, z1, paint, pics);
            Mirrored(part, x0, y0, z0, x1, y1, z1, paint, pics);
        }

        void Mirrored(Part part, float x0, float y0, float z0, float x1, float y1, float z1, Paint paint, params Pic[] pics)
        {
            var turned = new Pic[pics.Length];
            for (int i = 0; i < pics.Length; i++)
            {
                bool side = pics[i].Face == Face.Left || pics[i].Face == Face.Right;
                turned[i] = pics[i].Turned(Canvas.Texels(Math.Abs(side ? z1 - z0 : x1 - x0)));
            }
            Add(Other(part), -x1, y0, z0, -x0, y1, z1, paint, turned);
        }

        static Part Other(Part part) => part >= Part.ArmR && part <= Part.HandR ? part + 3 : part >= Part.LegR && part <= Part.ShinR ? part + 2 : part == Part.WingR ? Part.WingL : part;

        /// <summary>On the head, counted from the nape: the head itself is 8 high and reaches 4 to each side.</summary>
        void Top(float x0, float y0, float z0, float x1, float y1, float z1, Paint paint, params Pic[] pics) => Add(Part.Head, x0, Nape + y0, z0, x1, Nape + y1, z1, paint, pics);
        void Tops(float x0, float y0, float z0, float x1, float y1, float z1, Paint paint, params Pic[] pics) => Both(Part.Head, x0, Nape + y0, z0, x1, Nape + y1, z1, paint, pics);

        /// <summary>Around the trunk between two heights, so much larger than the body.</summary>
        void Trunk(float more, float from, float to, Paint paint, params Pic[] front)
        {
            void Ring(float low, float high, float half, params Pic[] pics)
            {
                float y0 = Math.Max(low, from), y1 = Math.Min(high, to);
                if (y1 - y0 > 0.2f) Add(Part.Body, -half - more, y0, -deep - more, half + more, y1, deep + more, paint, pics);
            }
            Ring(Hip - 2f, 13f, hips, Plain);
            Ring(13f, 15.6f, waist, Plain);
            Ring(15.6f, Nape + 1f, chest, front);
            if (belly < 0.3f || from > 13f || to < 15f) return;
            Add(Part.Body, -waist + 0.7f - more, Math.Max(from, 11.8f), deep, waist - 0.7f + more, Math.Min(to, 16.4f), deep + belly + more, paint);
            Add(Part.Body, -waist + 1.4f - more, Math.Max(from, 12.6f), deep, waist - 1.4f + more, Math.Min(to, 15.6f), deep + belly * 1.25f + more, paint);
        }

        /// <summary>Around both arms between two heights; the hand ends at 9.2, the shoulder at 20.4.</summary>
        void Sleeves(float more, float from, float to, Paint paint)
        {
            float x0 = armAt - arm - more, x1 = armAt + arm + more, half = arm + more;
            if (to > Elbow + 0.2f) Both(Part.ArmR, x0, Math.Max(from, Elbow - 0.3f), -half, x1, to, half, paint);
            if (from < Elbow - 0.2f) Both(Part.ForeR, x0 + 0.08f, from, -half + 0.08f, x1 - 0.08f, Math.Min(to, Elbow + 0.35f), half - 0.08f, paint);
        }

        /// <summary>Around both legs between two heights.</summary>
        void Hose(float more, float from, float to, Paint paint)
        {
            float x0 = legAt - leg - more, x1 = legAt + leg + more, half = leg + more;
            // Between the legs there is no room for more.
            float inner = Math.Max(x0, legAt - leg - Math.Min(more, 0.05f));
            if (to > Knee + 0.2f) Both(Part.LegR, inner, Math.Max(from, Knee - 0.3f), -half, x1, to, half, paint);
            if (from < Knee - 0.2f) Both(Part.ShinR, inner + 0.05f, from, -half + 0.06f, x1 - 0.06f, Math.Min(to, Knee + 0.35f), half - 0.06f, paint);
        }

        void Make()
        {
            Flesh();
            Head();
            HairOn();
            BeardOn();
            Clothes();
            if (!Wears(Slot.Chest)) Armour();
            if (!Wears(Slot.Helm)) HatOn();
            ArmourOn();
            GlassesOn();
            CloakOn();
            BackOn();
            HornsOn();
            TailOn();
            WingsOn();
            AboveOn();
            PetOn();
        }

        // ---- The body.

        void Flesh()
        {
            int tattoo = this[Trait.Tattoo];
            Paint limbs = Inked(tattoo, true), trunk = Inked(tattoo, false);
            Trunk(0f, Hip, Nape, trunk);
            Both(Part.ArmR, armAt - arm, Elbow - 0.3f, -arm, armAt + arm, 20.3f, arm, limbs);
            Both(Part.ForeR, armAt - arm + 0.1f, 11.9f, -arm + 0.1f, armAt + arm - 0.1f, Elbow + 0.3f, arm - 0.1f, limbs);
            Hands(skin, 0f);
            Both(Part.LegR, legAt - leg, Knee - 0.3f, -leg, legAt + leg, Hip + 0.4f, leg, limbs);
            Both(Part.ShinR, legAt - leg + 0.1f, 0f, -leg + 0.1f, legAt + leg - 0.1f, Knee + 0.3f, leg - 0.1f, limbs);
            // Bare feet show their toes under trousers.
            if (this[Trait.Boots] == 0 && !Wears(Slot.Boots))
                Both(Part.ShinR, legAt - leg + 0.1f, 0f, 0f, legAt + leg - 0.1f, 1.2f, leg + 1.3f, skin, new Pic(Face.Top, "K.K.K.K", null, 0, ('K', skin.Colour * 0.55f, false)));
        }

        /// <summary>A fist around something that goes from back to front through it.</summary>
        void Hands(Paint paint, float more)
        {
            float half = Math.Min(arm, 1.75f) + more, x0 = armAt - half, x1 = armAt + half;
            Both(Part.HandR, x0 + 0.35f, 10.2f, -half + 0.05f, x1, 12.3f + more, half - 0.05f, paint);
            float finger = (2f * half - 0.1f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                float z = -half + 0.05f + i * finger;
                Both(Part.HandR, x0 + 0.3f, 9.2f - more, z + 0.05f, x1 - 0.12f, 10.5f, z + finger - 0.05f, paint);
                Both(Part.HandR, x0 - 0.15f, 9.5f - more, z + 0.05f, x0 + 0.75f, 11.1f, z + finger - 0.05f, paint);
            }
            Both(Part.HandR, x0 - 0.25f, 11f, half - 1.5f, x0 + 0.7f, 12f, half + 0.75f, paint);
        }

        static readonly string[] Heart = "##.##|#####|#####|.###.|..#..".Split('|'), Skull = ".#####.|#######|#..#..#|#..#..#|###.###|.#####.|.#.#.#.".Split('|'),
            Sun = "#..#..#|.#.#.#.|..###..|#######|..###..|.#.#.#.|#..#..#".Split('|'), Anchor = "..#..|.#.#.|..#..|#####|..#..|#.#.#|.###.".Split('|'), Moon = "..###|.##..|.##..|.##..|..###".Split('|');

        static bool Stamp(string[] rows, int x, int y) => y >= 0 && y < rows.Length && x >= 0 && x < rows[y].Length && rows[y][x] == '#';

        Paint Inked(int tattoo, bool limbs)
        {
            if (tattoo == 0) return skin;
            Ink ink = (face, x, y, w, h) => false;
            int seed = 0;
            if (limbs)
                switch (tattoo)
                {
                    case 1: ink = (f, x, y, w, h) => Upright(f) && (y == h - 4 || y == h - 6); break;
                    case 2: ink = (f, x, y, w, h) => Upright(f) && (y + Math.Abs(x % 4 - 2)) % 5 == 0; break;
                    case 3:
                    case 11: ink = (f, x, y, w, h) => Upright(f) && x >= w / 2 - 1 && x <= w / 2 + 1 && Rune(x - w / 2 + 1, y, 3); break;
                    case 4: ink = (f, x, y, w, h) => Upright(f) && ((x * 5 + y * 3) % 7 < 2 || (x * 3 + y * 7) % 11 < 2); break;
                    case 5: ink = (f, x, y, w, h) => (f == Face.Right || f == Face.Left) && Stamp(Heart, x - (w - 5) / 2, y - 2); break;
                    case 6: ink = (f, x, y, w, h) => (f == Face.Right || f == Face.Left) && Stamp(Anchor, x - (w - 5) / 2, y - 2); break;
                    case 8: ink = (f, x, y, w, h) => Upright(f) && Math.Abs((y + (int)f * 3) % 8 - 4) == x / 2 + ((x + y) % 3 == 0 ? 1 : 0); break;
                    case 10: ink = (f, x, y, w, h) => Upright(f) && (y % 6 < 1 + Math.Abs(x - w / 2) / 1.5f && y % 6 > Math.Abs(x - w / 2) - 2); break;
                    case 12: ink = (f, x, y, w, h) => Upright(f) && y % 4 == 0 && (x + y / 4) % 3 != 0; break;
                }
            else
                switch (tattoo)
                {
                    case 3:
                    case 11: ink = (f, x, y, w, h) => Upright(f) && x > 2 && x < w - 3 && y > 5 && y < 9 && (x - 3) % 4 != 3 && Rune((x - 3) % 4, y - 6, 3 + x / 4); break;
                    case 4: ink = (f, x, y, w, h) => Upright(f) && ((x * 5 + y * 3) % 7 < 2 || (x * 3 + y * 7) % 11 < 2) && Math.Abs(x - w / 2) > w / 4; break;
                    case 5: ink = (f, x, y, w, h) => f == Face.Front && h > 6 && Stamp(Heart, x - w + 7, y - 2); break;
                    case 7: ink = (f, x, y, w, h) => f == Face.Front && h > 6 && Stamp(Skull, x - (w - 7) / 2, y - 1); break;
                    case 9: ink = (f, x, y, w, h) => f == Face.Front && h > 6 && Stamp(Sun, x - (w - 7) / 2, y - 1); break;
                    case 10: ink = (f, x, y, w, h) => (f == Face.Front || f == Face.Back) && h > 6 && y > 1 && Math.Abs(x - w / 2) > y / 2 && (x + y) % 4 < 2; break;
                    case 12: ink = (f, x, y, w, h) => f == Face.Back && h > 6 && Math.Abs(x * 2 - w + 1) / 2 is int away && away > 0 && y >= 1 + away / 3 && y < 9 - away / 2 && (away + y) % 3 != 0; break;
                }
            return skin.With(ink, tattoo == 11 ? Rgb.Mix(Dye(Trait.TattooColour), new Rgb(1f, 1f, 1f), 0.2f) : Dye(Trait.TattooColour), tattoo == 11);

            bool Upright(Face f) => f != Face.Top && f != Face.Bottom;
            bool Rune(int x, int y, int from) => (y % 5) < 4 && Canvas.Chance((uint)(91 + seed), x + 7 * (y / 5 + from), y % 5) > 0.42f;
        }

        // ---- The face. The front of the head is 16 texels wide and as many high.

        static readonly string[][] EyeShapes =
        {
            new[] { "LLLL", "WIKW", "WIKW" }, new[] { "LLLL", "WHKW", "WIKW", "WIIW" }, new[] { "LLLL", "WIKW" }, new[] { ".LLL", "WIKL", ".WWL" }, new[] { "SSSS", "LLLL", "WIKW" },
            new[] { "WWWW", "WKIW", "WWWW" }, new[] { ".LL.", "L..L" }, new[] { "L..L", ".LL." }, new[] { "LLSS", "WLLL", "WIKW" }, new[] { "LLLL", "HIKI", "IIKI" }, new[] { "LLLL", "IIII", "KKKK", "IIII" },
            new[] { ".KK.", ".KK." }, new[] { ".LL.", "LIIL", "LIIL", ".LL." }, new[] { "IIII", "IIII" }, new[] { "KKKK", "KIIK", "KKKK" }, new[] { ".II.", "IHHI", ".II." }, new[] { "I..I", "IIII", ".II." },
            new[] { "K..K", ".KK.", ".KK.", "K..K" }, new[] { "WKKW", "KWWK", "KWKW", "WKWW" }, null, new[] { "L.L.", "LLLL", "WHKW", ".II." }, new[] { "LLLL", "WIKW", "PPPP" }, null, new[] { ".LLL", "KKIK", "KKKK" }
        };

        void Head()
        {
            float wide = 4f, chin = 0f, jaw = 4f;
            // Usual, broad, narrow, square jaw, pointed chin, long chin, round, with cheeks.
            int shape = this[Trait.FaceShape];
            if (shape == 1) wide = jaw = 4.35f;
            if (shape == 2) wide = jaw = 3.6f;
            if (shape == 3) jaw = 4.3f;
            if (shape == 4) jaw = 3f;
            if (shape == 5) chin = -0.8f;
            var pics = new List<Pic>();
            Eyes(pics);
            Marks(pics);
            Paint plain = skin;
            if (jaw != wide)
            {
                Top(-wide, 2.4f, -4f, wide, 8f, 4f, plain, pics.ToArray());
                Top(-jaw, chin, -3.8f, jaw, 2.5f, 3.95f, plain, Lower(pics, wide, jaw));
            }
            else Top(-wide, 0f, -4f, wide, 8f, 4f, plain, pics.ToArray());
            if (shape == 5) Top(-1.7f, -1f, 2f, 1.7f, 1.2f, 4.5f, plain);
            if (shape == 4) Top(-1.2f, -0.6f, 2.2f, 1.2f, 0.7f, 4.3f, plain);
            if (shape == 6)
            {
                Tops(3.7f, 0.8f, -2.6f, 4.35f, 5.4f, 3.2f, plain);
                Top(-2.2f, -0.3f, 0f, 2.2f, 1f, 4.25f, plain);
            }
            if (shape == 7) Tops(1.8f, 1.2f, 3.6f, 3.9f, 2.9f, 4.5f, plain);
            // A neck, seen when the head is up.
            Add(Part.Body, -2f, Nape - 0.6f, -1.9f, 2f, Nape + 0.4f, 1.9f, plain);
            if (EyeAt(out int top, out int high) && this[Trait.Eyes] != 22)
            {
                float y1 = Nape + 8f - top / 2f, y0 = y1 - high / 2f;
                if (this[Trait.Eyes] == 19) Add(Part.Lid, -1.6f, y0, 3.7f, 1.6f, y1, 4.12f, plain);
                else Both(Part.Lid, 0.95f, y0, 3.7f, 3.05f, y1, 4.12f, plain);
            }
            Nose();
            if (!Wears(Slot.Helm)) Ears();
        }

        /// <summary>What of the drawings on the face belongs on a jaw of another width.</summary>
        static Pic[] Lower(List<Pic> pics, float wide, float jaw)
        {
            int up = Canvas.Texels(5.6f), shift = Canvas.Texels(2f * wide) - Canvas.Texels(2f * jaw);
            var lower = new List<Pic>();
            foreach (Pic pic in pics)
                if (pic.Face == Face.Front) lower.Add(new Pic(pic.Face, "", pic.Left - shift / 2, pic.Top - up, pic.Colours) { Rows = pic.Rows });
            return lower.ToArray();
        }

        /// <summary>Rows of the face which the eyes take. False when there is nothing to shut.</summary>
        bool EyeAt(out int top, out int high)
        {
            int shape = this[Trait.Eyes];
            high = shape == 19 ? 6 : shape == 22 ? 3 : EyeShapes[shape].Length;
            top = shape == 19 ? 3 : high >= 4 ? 6 : 7;
            return shape != 6 && shape != 7 && shape != 11 && shape != 17;
        }

        void Eyes(List<Pic> pics)
        {
            int shape = this[Trait.Eyes], glow = this[Trait.EyeGlow];
            EyeAt(out int top, out _);
            Rgb one = Dye(Trait.EyeColour), other = this[Trait.OtherEye] > 0 ? Dye(Trait.OtherEye) : one, lash = Rgb.Mix(Dark, skin.Colour, 0.12f), shade = skin.Colour * 0.72f;
            Rgb white = glow == 2 ? Rgb.Mix(one, White, 0.5f) : White;
            (char, Rgb, bool)[] Dyed(Rgb iris) => new[]
            {
                ('W', glow == 2 ? Rgb.Mix(iris, White, 0.35f) : white, glow == 2), ('I', iris, glow > 0), ('K', Dark, false), ('L', lash, false), ('S', shade, false), ('H', new Rgb(1f, 1f, 1f), glow > 0), ('P', Rgb.Mix(Rose, iris, 0.3f), false)
            };
            // The person's right eye is on the left for who looks at them.
            int middle = this[Trait.FaceShape] == 1 ? 1 : this[Trait.FaceShape] == 2 ? -1 : 0;
            if (shape == 19) pics.Add(new Pic(Face.Front, ".LLLL.|LWWWWL|LWIIWL|LWIKWL|LWWWWL|.LLLL.", null, top, Dyed(one)));
            else if (shape == 22) pics.Add(new Pic(Face.Front, "KKKKKKKKKKKKKK|KIIIIKKKKIIIIK|KKKKKKKKKKKKKK", null, top, Dyed(one)));
            else
            {
                string rows = string.Join("|", EyeShapes[shape]);
                pics.Add(new Pic(Face.Front, rows, 2 + middle, top, Dyed(one)));
                Pic right = new Pic(Face.Front, rows, 2 + middle, top, Dyed(other)).Turned(16 + 2 * middle);
                pics.Add(right);
            }
            int brows = this[Trait.Brows];
            if (brows == 0) return;
            string[] shapes = { "", "BBBB", ".BBB|BB..", "BB..|.BBB", "BBBB|BBBB", "BBBBB|BBBBB", ".BB.|B..B", "..BB|BBB.", "BB.B", "BBBBBBB|BBBBBBB", "B...|.BBB|..BB", "BBB.|BBBB" };
            Rgb colour = this[Trait.BrowColour] > 0 ? Dye(Trait.BrowColour) : HairColour * 0.8f;
            string brow = shapes[brows];
            int tall = brow.Split('|').Length, wide = brow.Split('|')[0].Length;
            var place = new Pic(Face.Front, brow, 2 + middle - (wide > 4 && wide < 7 ? 1 : 0) + (wide == 7 ? -1 : 0), top - tall, ('B', colour, false));
            pics.Add(place);
            pics.Add(place.Turned(16 + 2 * middle));
        }

        static readonly string[] Mouths =
        {
            "MMMMMM", "M....M|.MMMM.", ".MMMM.|M....M", "MMMMMM|WWWWWW|.MMMM.", ".MMMM.|MKKKKM|.MMMM.", "...MMM", ".....M|MMMMM.", "MMMMMM|.F..F.", "F....F|MMMMMM", "MWMWMW|WMWMWM", "MMMMMMMM|WMWMWMWM|MWMWMWMW", ".PPPP.|PPMMPP|.PPPP.",
            "MMMMMM|..TT..|..TT..", "WWKWWW|MMMMMM", "M.M.M.M|MMMMMMM|.M.M.M.", "..MM..|..MM..", "MMMMMMMM|M......M", "MMGMMM|......", "BBBBBBBB|BWWWWWWB|BBBBBBBB", "M......M|MWWWWWWM|.MKKKKM.|..MMMM.."
        };

        void Marks(List<Pic> pics)
        {
            Rgb lips = Rgb.Mix(skin.Colour * 0.55f, Red, 0.25f);
            string mouth = Mouths[this[Trait.Mouth]];
            pics.Add(new Pic(Face.Front, mouth, (16 - mouth.Split('|')[0].Length) / 2, mouth.Split('|').Length > 2 ? 12 : 13,
                ('M', lips, false), ('W', White, false), ('F', White, false), ('K', Rgb.Hex("3a1016"), false), ('P', Rgb.Hex("d0405a"), false), ('T', Rgb.Hex("e0606a"), false), ('G', Gold, false), ('B', Dark, false)));

            // Blush, freckles, dimples, tired, thin, a mole, soot, glitter.
            Rgb blush = Rgb.Mix(skin.Colour, Rgb.Hex("e8503c"), 0.4f), freckle = Rgb.Mix(skin.Colour, Rgb.Hex("7a3a1a"), 0.5f);
            switch (this[Trait.Cheeks])
            {
                case 1: Twin("CCC|CCC", 1, 11, blush); break;
                case 2: Twin("C.C.C|.C.C.", 1, 10, freckle); break;
                case 3: Twin("C|C", 4, 12, skin.Colour * 0.75f); break;
                case 4: Twin("CCCC", 2, 10, Rgb.Mix(skin.Colour * 0.7f, Rgb.Hex("5a3a7a"), 0.25f)); break;
                case 5: Twin("C..|CC.|.CC", 1, 11, skin.Colour * 0.78f); break;
                case 6: pics.Add(new Pic(Face.Front, "C", 11, 12, ('C', Dark, false))); break;
                case 7:
                    Twin("C.CC|.CC.|C.C.", 0, 10, Rgb.Hex("3a3436"));
                    pics.Add(new Pic(Face.Front, "CC.C|.CCC", 8, 1, ('C', Rgb.Hex("3a3436"), false)));
                    break;
                case 8:
                    pics.Add(new Pic(Face.Front, "C...C|..C..|.C..C", 1, 10, ('C', Rgb.Hex("fff0b0"), true)));
                    pics.Add(new Pic(Face.Front, "C...C|..C..|C..C.", 10, 10, ('C', Rgb.Hex("fff0b0"), true)));
                    break;
            }

            void Twin(string rows, int left, int top, Rgb colour)
            {
                var pic = new Pic(Face.Front, rows, left, top, ('C', colour, false));
                pics.Add(pic);
                pics.Add(pic.Turned(16));
            }

            // Over an eye, across the nose, on the cheek, claws, a cross, stitches, a burn, split lip, broken all over, a bolt, a patch.
            Rgb scar = Rgb.Mix(skin.Colour * 0.92f, Rgb.Hex("d04848"), 0.45f), old = Rgb.Mix(skin.Colour * 0.55f, Rgb.Hex("701820"), 0.3f);
            string cut = null;
            int x = 0, y = 0;
            switch (this[Trait.Scar])
            {
                case 1: (cut, x, y) = ("..s|..s|.so|.s.|.s.|so.|s..", 11, 4); break;
                case 2: (cut, x, y) = ("s......|osssss.|.....os", 5, 9); break;
                case 3: (cut, x, y) = ("...s|..so|.so.|s...", 1, 10); break;
                case 4: (cut, x, y) = ("s..s..s|s..s..s|.s..s..s|.s..s..s|..s..s..", 1, 4); break;
                case 5: (cut, x, y) = ("s...s|.s.s.|..s..|.s.s.|s...s", 10, 9); break;
                case 6: (cut, x, y) = ("o.o.o.o|sssssss|o.o.o.o", 1, 1); break;
                case 7: (cut, x, y) = ("ss.s|ssss|osss|ssos|.sso|..ss", 0, 7); break;
                case 8: (cut, x, y) = ("s.|os|s.|s.", 9, 11); break;
                case 9: (cut, x, y) = ("..s......s..|.s........s.|s..........s|............|............|............|.....ss.....|....s..s....", 2, 3); break;
                case 10: (cut, x, y) = ("g......g|gg....gg", 4, 15); break;
            }
            if (cut != null) pics.Add(new Pic(Face.Front, cut, x, this[Trait.Scar] == 10 ? 14 : y, ('s', scar, false), ('o', old, false), ('g', Iron, false)));

            Rgb war = Dye(Trait.PaintColour);
            string drawn = null;
            x = 0;
            y = 0;
            switch (this[Trait.FacePaint])
            {
                case 1: (drawn, y) = ("pppppppppppppppp|pppppppppppppppp|pppppppppppppppp|pppppppppppppppp", 6); break;
                case 2: (drawn, x, y) = ("ppp......ppp|............|ppp......ppp", 2, 10); break;
                case 3: (drawn, x, y) = ("pp|pp|pp|pp|pp|pp|pp|pp|pp|pp|pp|pp|pp|pp|pp|pp", 7, 0); break;
                case 4: (drawn, x, y) = (string.Join("|", Repeat("pppppppp", 16)), 0, 0); break;
                case 5: (drawn, y) = (".pppp......pppp.|pppppp....pppppp|pppppp....pppppp|pppppp....pppppp|.pppp......pppp.", 6); break;
                case 6: (drawn, y) = ("...p.......p....|..p.........p...|.p...........p..", 10); break;
                case 7: (drawn, x, y) = ("..p..|.ppp.|ppppp|.ppp.|..p..", 5, 0); break;
                case 8: (drawn, y) = ("p..............p|pp............pp|ppp..........ppp|pppp........pppp|.pppp......pppp.|..ppp......ppp..", 10); break;
                case 9: (drawn, y) = ("p.p.p.p.p.p.p.p.|.p.p.p.p.p.p.p.p", 3); break;
                case 10: (drawn, y) = ("ppppppppp.......|.........ppppppp", 9); break;
                case 11: (drawn, y) = ("..p..........p..|..p..........p..|..p..........p..|...p........p...|..p..........p..|..p..........p..", 10); break;
                case 12: (drawn, y) = ("wwwwwwwwwwwwwwww|wwwwwwwwwwwwwwww|wwwwwwwwwwwwwwww|wwwwwwwwwwwwwwww|wpppwwwwwwwwpppw|wpppwwwwwwwwpppw|wpppwwwwwwwwpppw|wwwwwwppppwwwwww|wwwwwwppppwwwwww|wwwwwwwwwwwwwwww|wwwppwwwwwwppwww|wwwwppppppppwwww", 2); break;
                case 13: (drawn, y) = ("...pp......pp...|..pppp....pppp..|..p............p|................|...pppppppppp...", 5); break;
                case 14: (drawn, y) = ("p...............|pp..............|ppp.............|pppp............|ppppp...........|pppppp..........|ppppppp.........|pppppppp........|ppppppppp.......|pppppppppp......|ppppppppppp.....|pppppppppppp....|ppppppppppppp...|pppppppppppppp..", 2); break;
                case 15: (drawn, y) = ("......p..p......|.....pppppp.....|..p...pppp...p..|...p...pp...p...|.pp..........pp.", 9); break;
                case 16: (drawn, y) = ("gggggggggggggggg|................|gg.gg.gggg.gg.gg", 3); break;
                case 17: (drawn, y) = ("wwwwwwwwwwwwwwww|wwwwwwwwwwwwwwww|wwwwwwwwwwwwwwww|wwwwwwwwwwwwwwww|wkkkkwwwwwwkkkkw|wkkkkwwwwwwkkkkw|wkkkkwwwwwwkkkkw|wkkkwwwkkwwwkkkw|wwwwwwwkkwwwwwww|wwwwwwwwwwwwwwww|wwkkkkkkkkkkkkww|wwkwkwkwkwkwkkww|wwkkkkkkkkkkkkww|wwwwwwwwwwwwwwww", 2); break;
            }
            // Under the eyes and the mouth, over the skin.
            if (drawn != null)
                pics.Insert(0, new Pic(Face.Front, drawn, x, y, ('p', war, false), ('g', Rgb.Mix(war, White, 0.2f), true), ('w', White * 0.94f, false), ('k', Dark, false)));
        }

        static string[] Repeat(string row, int times)
        {
            var rows = new string[times];
            for (int i = 0; i < times; i++) rows[i] = row;
            return rows;
        }

        void Nose()
        {
            Paint rosy = new Paint(skin.Kind, Rgb.Mix(skin.Colour, Rgb.Hex("e07058"), 0.16f), skin.Pattern, skin.Second);
            switch (this[Trait.Nose])
            {
                case 0: Top(-0.5f, 2.6f, 3.8f, 0.5f, 4.1f, 4.7f, rosy); break;
                case 1: Top(-0.4f, 2.7f, 3.8f, 0.4f, 3.4f, 4.35f, rosy); break;
                case 2: Top(-0.9f, 2.4f, 3.8f, 0.9f, 4f, 5.3f, rosy); break;
                case 3:
                    Top(-0.5f, 2.6f, 3.8f, 0.5f, 5f, 4.8f, skin);
                    Top(-0.55f, 2.3f, 3.8f, 0.55f, 3.5f, 5.6f, rosy);
                    break;
                case 4: Top(-0.45f, 2.7f, 3.8f, 0.45f, 3.6f, 6.6f, rosy); break;
                case 5:
                    Top(-1.4f, 2.5f, 3.8f, 1.4f, 3.5f, 4.6f, rosy);
                    Top(-0.6f, 2.7f, 3.8f, 0.6f, 4.6f, 4.8f, skin);
                    break;
                case 6: Top(-0.8f, 2.5f, 3.8f, 0.8f, 4.1f, 5.4f, new Paint(Kind.Plain, Rgb.Hex("e0302c"))); break;
                case 7:
                    Top(-1.3f, 2.2f, 3.8f, 1.3f, 4f, 5.4f, new Paint(Kind.Skin, Rgb.Hex("e89a96")), new Pic(Face.Front, "K..K|K..K", null, null, ('K', Rgb.Hex("7a3a3c"), false)));
                    break;
                case 8:
                    Top(-0.8f, 2.4f, 3.8f, 0.8f, 3.6f, 5f, new Paint(Kind.Bone, Rgb.Hex("e8a030")));
                    Top(-0.5f, 2f, 4.6f, 0.5f, 3.3f, 6.2f, new Paint(Kind.Bone, Rgb.Hex("d88a20")));
                    break;
                case 9:
                    Top(-1f, 2.2f, 3.8f, 1f, 3.9f, 5.6f, skin);
                    Top(-0.6f, 3f, 5.4f, 0.6f, 4f, 6f, new Paint(Kind.Plain, Dark));
                    break;
                case 10: break;
                case 11:
                    Top(-0.6f, 2.5f, 3.8f, 0.6f, 4f, 4.9f, rosy);
                    Top(-0.7f, 2.2f, 4.5f, 0.7f, 2.6f, 5f, new Paint(Kind.Metal, Gold));
                    break;
                case 12: Top(-0.6f, 2.5f, 3.8f, 0.6f, 4.4f, 5f, new Paint(Kind.Metal, Gold)); break;
            }
        }

        void Ears()
        {
            Paint inside = new Paint(Kind.Skin, Rgb.Mix(skin.Colour, Rose, 0.5f)), fur = new Paint(Kind.Fur, HairColour);
            var hole = new Pic(Face.Right, "...|.p.|.p.", null, null, ('p', skin.Colour * 0.7f, false));
            float side = this[Trait.FaceShape] == 1 ? 4.3f : this[Trait.FaceShape] == 2 ? 3.5f : 3.9f;
            switch (this[Trait.Ears])
            {
                case 0: Tops(side, 2.7f, -0.9f, side + 0.7f, 5f, 0.7f, skin, hole); break;
                case 1: Tops(side, 3f, -0.6f, side + 0.4f, 4.4f, 0.5f, skin); break;
                case 2: Tops(side, 2.2f, -1.3f, side + 1.3f, 5.4f, 0.4f, skin, hole); break;
                case 3:
                    Tops(side, 2.8f, -0.9f, side + 0.7f, 4.8f, 0.7f, skin, hole);
                    Tops(side + 0.1f, 4.4f, -1.5f, side + 0.7f, 5.8f, 0.1f, skin);
                    Tops(side + 0.15f, 5.4f, -2f, side + 0.65f, 6.6f, -0.9f, skin);
                    break;
                case 4:
                    Tops(side, 2.8f, -0.8f, side + 1.4f, 4.8f, 0.5f, skin);
                    Tops(side + 1.2f, 3.5f, -0.9f, side + 3f, 5f, 0.1f, skin);
                    Tops(side + 2.8f, 4.3f, -1f, side + 4.6f, 5.2f, -0.3f, skin);
                    break;
                case 5:
                    Tops(1.2f, 7.8f, -0.8f, 3.7f, 9.4f, 0.4f, fur, new Pic(Face.Front, ".pp.|pppp", null, null, ('p', inside.Colour, false)));
                    Tops(1.9f, 9.2f, -0.7f, 3.5f, 10.6f, 0.3f, fur);
                    break;
                case 6:
                    Tops(1.1f, 7.8f, -0.9f, 3.9f, 10.4f, 0.4f, fur, new Pic(Face.Front, ".p..|.pp.|.pp.|.pp.", null, null, ('p', White, false)));
                    Tops(1.8f, 10.2f, -0.8f, 3.6f, 12.2f, 0.3f, fur);
                    Tops(2.4f, 12f, -0.7f, 3.4f, 13f, 0.2f, new Paint(Kind.Fur, Dark));
                    break;
                case 7:
                    Tops(0.9f, 7.8f, -0.7f, 2.5f, 13.6f, 0.3f, fur, new Pic(Face.Front, "p|p|p|p|p|p|p|p", null, null, ('p', inside.Colour, false)));
                    break;
                case 8: Tops(2.1f, 7.4f, -0.8f, 4.5f, 9.8f, 0.5f, fur, new Pic(Face.Front, "pp|pp", null, null, ('p', inside.Colour, false))); break;
                case 9:
                    for (int i = 0; i < 3; i++) Tops(side, 5.4f - i * 1.5f, -0.6f - i * 0.2f, side + 2.6f - i * 0.6f, 6f - i * 1.5f, 0.2f, new Paint(Kind.Scale, Dye(Trait.SkinSecond)));
                    Tops(side, 2f, -0.4f, side + 1.4f, 6f, 0f, new Paint(Kind.Scale, skin.Colour));
                    break;
                case 10: break;
                case 11:
                    Tops(side, 2.7f, -0.9f, side + 0.7f, 5f, 0.7f, skin, hole);
                    Tops(side + 0.1f, 1.7f, -0.4f, side + 0.6f, 2.8f, 0.3f, new Paint(Kind.Metal, Gold));
                    break;
                case 12:
                    Tops(side, 1.4f, -1.2f, side + 0.9f, 6f, 1f, fur);
                    Tops(side + 0.2f, -0.8f, -1f, side + 1.1f, 1.8f, 0.8f, fur);
                    break;
                case 13: Tops(side, 2.4f, -1.2f, side + 1f, 5.4f, 1.2f, new Paint(Kind.Metal, Iron), new Pic(Face.Right, ".kk.|kook|kook|.kk.", null, null, ('k', Dark, false), ('o', Dye(Trait.EyeColour), true))); break;
            }
        }
    }
}
