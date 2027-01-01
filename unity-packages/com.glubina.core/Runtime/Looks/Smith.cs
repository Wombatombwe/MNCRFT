using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>
    /// Makes tools and weapons out of small boxes, 32 to a metre. The hand holds them at nought: Y goes up along the
    /// handle or the bow, Z goes ahead to where the edge, the point or the barrel looks, X to the right.
    /// </summary>
    public sealed class Smith
    {
        const float Fine = 0.5f;

        // Parts that move by themselves, under the names of a person's. All of them hang on nothing.
        /// <summary>The upper and the lower limb of a bow, the right and the left one of a crossbow.</summary>
        public const Part LimbA = Part.ArmR, LimbB = Part.ArmL;
        /// <summary>One metre of string along Z, to be stretched.</summary>
        public const Part StringA = Part.ForeR, StringB = Part.ForeL;
        /// <summary>An arrow on the string, or whatever flies away and leaves the hand empty.</summary>
        public const Part Load = Part.HandR;
        /// <summary>What turns or works: a drill, a cylinder, a lever, the stone of a staff.</summary>
        public const Part Work = Part.HandL;
        /// <summary>The cock of a gun.</summary>
        public const Part Cock = Part.LegR;
        /// <summary>A ramrod or a cartridge.</summary>
        public const Part Ram = Part.LegL;
        /// <summary>The same for the left hand.</summary>
        public const Part Twin = Part.Pet;
        /// <summary>The first link of a chain or a lash; the others follow it, one under the other.</summary>
        public const Part Link = Part.Cloak;
        public const int Lashes = 8, Links = 3;

        static readonly Rgb Oak = Rgb.Hex("7a5432"), DarkOak = Rgb.Hex("4e3424"), Hide = Rgb.Hex("5a3a26"), Steel = Rgb.Hex("6c727c"), Gild = Rgb.Hex("e0b040"), Night = Rgb.Hex("2a2830"),
            Flame = Rgb.Hex("ff8a2a"), Ice = Rgb.Hex("b8f4ff"), Cord = Rgb.Hex("d8ccb0"), Red = Rgb.Hex("a83a30");

        readonly List<Bit> boxes = new List<Bit>();
        readonly Dictionary<Part, (float x, float y, float z)> points = new Dictionary<Part, (float, float, float)>();
        readonly Paint main, edge, trim, wood, wrap, dark, stone;
        readonly Ore ore;
        Part on = Part.Body;

        Smith(Ore ore)
        {
            this.ore = ore;
            (main, edge, trim) = Metals(ore);
            wood = new Paint(Kind.Wood, ore == Ore.Basalt || ore == Ore.Crystal ? DarkOak : ore == Ore.Gold ? Rgb.Hex("6a3426") : Oak);
            wrap = new Paint(Kind.Leather, ore == Ore.Gold ? Red : ore == Ore.Crystal ? Rgb.Hex("2e4a78") : ore == Ore.Copper ? Rgb.Hex("2f6a5c") : Hide);
            dark = new Paint(Kind.Metal, Night);
            // The jewel that every ore likes best.
            stone = new Paint(Kind.Glow, ore == Ore.Basalt ? Flame : ore == Ore.Crystal ? Ice : ore == Ore.Copper ? Rgb.Hex("7affd8") : ore == Ore.Gold ? Rgb.Hex("ff5a4a") : ore == Ore.Iron ? Rgb.Hex("6ab8ff") : Rgb.Hex("ffd27a"));
        }

        static (Paint main, Paint edge, Paint trim) Metals(Ore ore)
        {
            switch (ore)
            {
                case Ore.Copper: return (new Paint(Kind.Metal, "c06a38"), new Paint(Kind.Metal, "f0a878"), new Paint(Kind.Metal, "5fae98"));
                case Ore.Gold: return (new Paint(Kind.Metal, "e2a92e"), new Paint(Kind.Metal, "ffe88a"), new Paint(Kind.Metal, "b87a1c"));
                case Ore.Iron: return (new Paint(Kind.Metal, "868e9a"), new Paint(Kind.Metal, "c2c9d4"), new Paint(Kind.Metal, "555c68"));
                case Ore.Crystal: return (new Paint(Kind.Gem, "3fb4e6"), new Paint(Kind.Gem, "c0f4ff"), new Paint(Kind.Metal, "dfe8f2"));
                case Ore.Basalt: return (new Paint(Kind.Rock, "443e4a"), new Paint(Kind.Glow, "ff8a2a"), new Paint(Kind.Metal, "6a5a56"));
                default: return (new Paint(Kind.Rock, "85858a"), new Paint(Kind.Bone, "b4b2ac"), new Paint(Kind.Leather, "6a4a30"));
            }
        }

        public static Suit Make(ArmKind kind, Ore ore)
        {
            var smith = new Smith(ore);
            smith.Shape(kind);
            return smith.Done();
        }

        /// <summary>All of it in one piece and with nothing hanging loose, for its picture.</summary>
        public static Suit Picture(ArmKind kind, Ore ore)
        {
            var smith = new Smith(ore);
            smith.Shape(kind);
            smith.Lay(kind);
            return smith.Done();
        }

        void Lay(ArmKind kind)
        {
            boxes.RemoveAll(box => box.Part == StringA || box.Part == StringB || box.Part == Twin || (kind == ArmKind.Whip && box.Part >= Link && box.Part < Link + Lashes) || (kind == ArmKind.Mortar && box.Part == Load));
            var cord = new Paint(Kind.Cloth, Cord);
            foreach (Bit box in boxes)
            {
                float y = 0f, z = 0f;
                if (kind == ArmKind.Flail && box.Part >= Link && box.Part < Link + Links) (y, z) = (-4.6f * (box.Part - Link), 6f);
                if (box.Part == Load && kind == ArmKind.Bow) z = -4f;
                if (box.Part == Load && kind == ArmKind.Longbow) z = -7f;
                if (box.Part == Load && kind == ArmKind.Crossbow) (y, z) = (4.3f, 4.6f);
                (box.Y0, box.Y1, box.Z0, box.Z1, box.Part) = (box.Y0 + y, box.Y1 + y, box.Z0 + z, box.Z1 + z, Part.Body);
            }
            on = Part.Body;
            switch (kind)
            {
                case ArmKind.Bow: Box(-0.25f, -22.6f, -4.3f, 0.25f, 22.6f, -3.8f, cord); break;
                case ArmKind.Longbow: Box(-0.25f, -32.4f, -7.3f, 0.25f, 32.4f, -6.8f, cord); break;
                case ArmKind.Crossbow: Box(-14f, 3.4f, 12f, 14f, 3.9f, 12.5f, cord); break;
                case ArmKind.Repeater: Box(-10f, 3.4f, 10f, 10f, 3.9f, 10.5f, cord); break;
                case ArmKind.Flail: Box(-0.4f, 12.4f, 1f, 0.4f, 13.6f, 6.4f, dark); break;
                case ArmKind.Whip:
                    // Rolled up beside its handle.
                    for (int i = 0; i < 4; i++)
                    {
                        float near = 1.6f + i * 1.7f, far = 17f - i * 1.7f, low = -7f + i * 1.7f, high = 5f - i * 1.7f, half = 0.75f - i * 0.1f;
                        var leather = new Paint(Kind.Leather, i % 2 == 0 ? wrap.Colour : wrap.Colour * 0.8f);
                        if (low + 1f > high) break;
                        Box(-half, high - 1.4f, i == 0 ? 0f : near, half, high, far, leather);
                        Box(-half, low, far - 1.4f, half, high, far, leather);
                        Box(-half, low, near, half, low + 1.4f, far, leather);
                        Box(-half, low, near, half, high - 2.4f, near + 1.4f, leather);
                    }
                    break;
            }
        }

        /// <summary>What flies. It looks along Z.</summary>
        public static Suit Make(MissileKind kind, Ore ore)
        {
            var smith = new Smith(ore);
            smith.Shape(kind);
            return smith.Done();
        }

        Suit Done()
        {
            Suit suit = Canvas.Paint(boxes, part => points.TryGetValue(part, out var at) ? at : (0f, 0f, 0f), part => Fine, 1f);
            foreach (SuitPart part in suit.Meshes)
                if (part != null) (part.X, part.Y, part.Z) = (part.X * Fine, part.Y * Fine, part.Z * Fine);
            return suit;
        }

        /// <summary>From here on everything belongs to this part, which turns about this point.</summary>
        void To(Part part, float x = 0f, float y = 0f, float z = 0f)
        {
            on = part;
            if (part != Part.Body) points[part] = (x, y, z);
        }

        void Box(float x0, float y0, float z0, float x1, float y1, float z1, Paint paint, params Pic[] pics) =>
            boxes.Add(new Bit { Part = on, X0 = x0, Y0 = y0, Z0 = z0, X1 = x1, Y1 = y1, Z1 = z1, Paint = paint, Pics = pics });

        /// <summary>Upright about the hand.</summary>
        void Rod(float low, float high, float half, Paint paint) => Box(-half, low, -half, half, high, half, paint);
        /// <summary>Along Z.</summary>
        void Bar(float from, float to, float y, float half, Paint paint) => Box(-half, y - half, from, half, y + half, to, paint);

        void Handle(float low, float high, float half, float wrapLow, float wrapHigh)
        {
            Rod(low, high, half, wood);
            Rod(wrapLow, wrapHigh, half + 0.15f, wrap);
            Rod(low - 1f, low + 0.6f, half + 0.3f, trim);
        }

        (Paint paint, float half) Letter(char letter)
        {
            switch (letter)
            {
                case 'm': return (main, 0.8f);
                case 'M': return (main, 1.3f);
                case 'e': return (edge, 0.4f);
                case 'E': return (edge, 0.8f);
                case 't': return (trim, 1.3f);
                case 'T': return (trim, 0.95f);
                case 'w': return (wood, 0.9f);
                case 'W': return (wood, 1.3f);
                case 'l': return (wrap, 1f);
                case 'd': return (dark, 1f);
                case 'n': return (main.Darker(), 0.5f);
                case 'c': return (new Paint(Kind.Cloth, Cord), 0.35f);
                default: return (stone, 1f);
            }
        }

        /// <summary>
        /// A drawing cut out of the material: letters from left to right go along Z, or X when it lies across; rows go down from the top.
        /// </summary>
        void Cut(string drawing, float left, float top, bool across = false, float cell = 1f, float thick = 1f, float at = 0f)
        {
            string[] rows = drawing.Split('|');
            var taken = new HashSet<(int, int)>();
            char Of(int r, int c) => r < rows.Length && c < rows[r].Length && !taken.Contains((r, c)) ? rows[r][c] : '.';
            for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].Length; c++)
            {
                char letter = Of(r, c);
                if (letter == '.' || letter == ' ') continue;
                int wide = 1, high = 1;
                while (Of(r, c + wide) == letter) wide++;
                bool Same(int row)
                {
                    for (int i = 0; i < wide; i++)
                        if (Of(row, c + i) != letter) return false;
                    return true;
                }
                while (Same(r + high)) high++;
                for (int j = 0; j < high; j++)
                for (int i = 0; i < wide; i++) taken.Add((r + j, c + i));
                var (paint, half) = Letter(letter);
                half *= thick;
                float a0 = left + c * cell, a1 = a0 + wide * cell, y1 = top - r * cell, y0 = y1 - high * cell;
                if (across) Box(a0, y0, at - half, a1, y1, at + half, paint);
                else Box(at - half, y0, a0, at + half, y1, a1, paint);
            }
        }

        /// <summary>A straight blade that gets narrower: how wide it is before and behind the middle, from the bottom to the top.</summary>
        void Blade(float low, float high, float half, float thick)
        {
            float step = (high - low) / 12f;
            Box(-thick, low, -half + 0.7f, thick, high - step * 2f, half - 0.7f, main);
            // The groove, and the two edges.
            Box(-thick - 0.12f, low, -0.45f, thick + 0.12f, high - step * 5f, 0.45f, ore == Ore.Crystal || ore == Ore.Basalt ? stone : main.Darker(0.78f));
            foreach (int side in new[] { -1, 1 })
            {
                float a = side * (half - 0.7f), b = side * half;
                Box(-thick * 0.5f, low + 1f, Math.Min(a, b), thick * 0.5f, high - step * 2f, Math.Max(a, b), edge);
            }
            Box(-thick * 0.8f, high - step * 2f, -half * 0.62f, thick * 0.8f, high - step, half * 0.62f, edge);
            Box(-thick * 0.6f, high - step, -half * 0.3f, thick * 0.6f, high, half * 0.3f, edge);
        }

        void Feather(float z, Paint paint)
        {
            Box(-1.3f, -0.18f, z, 1.3f, 0.18f, z + 3.4f, paint);
            Box(-0.18f, -1.3f, z, 0.18f, 1.3f, z + 3.4f, paint);
        }

        /// <summary>From its notch at nought ahead.</summary>
        void Arrow(float length)
        {
            Bar(0f, length, 0f, 0.35f, wood);
            Feather(0.6f, new Paint(Kind.Cloth, ore == Ore.Basalt ? Red : ore == Ore.Crystal ? Rgb.Hex("4a78c0") : Rgb.Hex("e8e0d0")));
            Box(-0.3f, -1.1f, length - 1f, 0.3f, 1.1f, length + 0.6f, main);
            Box(-0.3f, -0.6f, length + 0.6f, 0.3f, 0.6f, length + 2.2f, edge);
        }

        void Strings()
        {
            To(StringA);
            Box(-0.22f, -0.22f, 0f, 0.22f, 0.22f, 32f, new Paint(Kind.Cloth, Cord));
            To(StringB);
            Box(-0.22f, -0.22f, 0f, 0.22f, 0.22f, 32f, new Paint(Kind.Cloth, Cord));
        }

        /// <summary>The bent grip of a gun under its lock.</summary>
        void Butt(Paint paint)
        {
            Box(-1.1f, -2f, -1.4f, 1.1f, 2.4f, 1.4f, paint);
            Box(-1.1f, -4.6f, -2.4f, 1.1f, -1.6f, 0.4f, paint);
            Box(-1.3f, -5.6f, -2.8f, 1.3f, -4.4f, 0.4f, trim);
        }

        void Trigger(float z)
        {
            Box(-0.3f, -0.6f, z + 0.4f, 0.3f, 1f, z + 0.9f, dark);
            Box(-0.4f, -1.2f, z - 0.4f, 0.4f, -0.7f, z + 2.6f, trim);
            Box(-0.4f, -1.2f, z + 2.2f, 0.4f, 1.4f, z + 2.7f, trim);
        }

        /// <summary>A flint lock: the pan stays, the cock falls onto it.</summary>
        void Lock(float y, float z)
        {
            Box(0.9f, y - 1.2f, z - 1.6f, 1.6f, y + 0.6f, z + 2.6f, trim);
            Box(1.1f, y + 0.4f, z + 1f, 2f, y + 1.9f, z + 1.7f, dark);
            To(Cock, 1.5f, y, z - 0.6f);
            Box(1.2f, y - 0.4f, z - 1f, 1.9f, y + 1.9f, z - 0.2f, dark);
            Box(1.2f, y + 1.7f, z - 0.8f, 1.9f, y + 2.5f, z + 0.7f, dark);
            Box(1.3f, y + 1.8f, z + 0.6f, 1.8f, y + 2.4f, z + 1.2f, new Paint(Kind.Rock, "8a8478"));
            To(Part.Body);
        }

        /// <summary>A stock for the shoulder.</summary>
        void Stock(float back)
        {
            Box(-1.1f, 0.4f, -5f, 1.1f, 3.4f, 3f, wood);
            Box(-1.2f, -0.8f, back + 4f, 1.2f, 3f, -4.6f, wood);
            Box(-1.3f, -2.4f, back, 1.3f, 3f, back + 4.6f, wood);
            Box(-1.4f, -2.6f, back - 0.8f, 1.4f, 3.1f, back + 0.2f, trim);
            Box(-1f, -2.6f, -1.8f, 1f, 1f, 0.6f, wrap);
        }

        void Shape(ArmKind kind)
        {
            switch (kind)
            {
                case ArmKind.Pick:
                    Handle(-7f, 21f, 0.8f, -5.5f, 1.5f);
                    Cut("......mmmmmmmmm......|...MMMMMMtttMMMMMM...|.mmMMM...ttt...MMMmm.|eemm.....ttt.....mmee|ee.................ee", -10.5f, 23.5f);
                    if (ore >= Ore.Crystal) Box(-1.5f, 20.4f, -0.8f, 1.5f, 22f, 0.8f, stone);
                    break;
                case ArmKind.Hatchet:
                    Handle(-7f, 18f, 0.8f, -5.5f, 1.5f);
                    Cut("ttt.mmme.|tttmmmmee|tttmmmmee|tttmmmmee|ttt..mmee|......me.", -1.5f, 19.5f);
                    break;
                case ArmKind.Spade:
                    Handle(-9f, 14f, 0.8f, -2.5f, 2.5f);
                    Cut("ttttttt", -3.5f, -9f, true);
                    Rod(12f, 15.5f, 1.2f, trim);
                    Cut("..eee..|.emmme.|emmmmme|emmnmme|emmnmme|emmnmme|emmnmme|mmmnmmm|mmmnmmm", -3.5f, 24f, true, 1f, 0.7f);
                    break;
                case ArmKind.Sledge:
                    Handle(-11f, 21f, 0.95f, -9f, -2f);
                    Box(-2.8f, 17f, -6f, 2.8f, 23f, 6f, main);
                    Box(-3.1f, 16.7f, -8f, 3.1f, 23.3f, -5.6f, trim);
                    Box(-3.1f, 16.7f, 5.6f, 3.1f, 23.3f, 8f, trim);
                    Box(-3f, 16.8f, -1.4f, 3f, 23.2f, 1.4f, wrap);
                    Box(-2.7f, 17.2f, 8f, 2.7f, 22.8f, 8.7f, edge);
                    break;
                case ArmKind.Drill:
                    Box(-1.1f, -5f, -1.6f, 1.1f, 1f, 1f, wrap);
                    Box(-1.3f, -6f, -1.9f, 1.3f, -4.8f, 1.3f, trim);
                    Trigger(1f);
                    Box(-2.4f, 1f, -5f, 2.4f, 6f, 7f, main);
                    Box(-2.7f, 1.6f, -3.4f, 2.7f, 5.4f, -1.4f, trim);
                    Box(-2.7f, 1.6f, 3.6f, 2.7f, 5.4f, 5.4f, trim);
                    // The oil it drinks, in a glass on top.
                    Box(-1.2f, 6f, -3.4f, 1.2f, 8.6f, 1.6f, new Paint(Kind.Glow, "ffb040"));
                    Box(-1.5f, 8.2f, -3.8f, 1.5f, 9f, 2f, dark);
                    Box(-1.6f, 5.8f, -3.8f, 1.6f, 6.6f, 2f, dark);
                    Box(-1.8f, 1.8f, 7f, 1.8f, 5.2f, 9f, dark);
                    // The other hand holds it from the side.
                    Box(-6f, 2.6f, 3.4f, -2.2f, 4.4f, 5.2f, wrap);
                    To(Work, 0f, 3.5f, 9f);
                    for (int i = 0; i < 7; i++)
                    {
                        float r = 2.1f - i * 0.27f, z = 9f + i * 1.9f, turn = i * 0.9f, a = (float)Math.Cos(turn) * 0.5f, b = (float)Math.Sin(turn) * 0.5f;
                        Box(-r * 0.7f, 3.5f - r * 0.7f, z, r * 0.7f, 3.5f + r * 0.7f, z + 2f, main);
                        Box(a - r, 3.5f + b - r * 0.55f, z + 0.4f, a + r, 3.5f + b + r * 0.55f, z + 1.2f, edge);
                        Box(a - r * 0.55f, 3.5f + b - r, z + 1f, a + r * 0.55f, 3.5f + b + r, z + 1.7f, trim);
                    }
                    Box(-0.3f, 3.2f, 22f, 0.3f, 3.8f, 24f, edge);
                    break;
                case ArmKind.Sickle:
                    Handle(-5f, 4f, 0.85f, -3.5f, 2.5f);
                    Cut("....mmmmm.....|..mmmmmmmmm...|.mmmeeeeemmmm.|.mme.....eemmm|mme........emm|mme.........em|mme..........e|ttt...........|ttt...........", -1.5f, 13f, false, 1f, 0.7f);
                    break;

                case ArmKind.Hoe:
                    Handle(-9f, 21f, 0.8f, -7f, 0f);
                    // A socket on the handle, a bent neck, and a broad blade across it that looks down.
                    Rod(17.6f, 22.4f, 1.3f, trim);
                    Box(-1.5f, 19.2f, -0.5f, 1.5f, 20.6f, 0.5f, dark);
                    Box(-0.9f, 19.6f, 1.3f, 0.9f, 21.6f, 5f, main);
                    Box(-1.4f, 18.2f, 4.4f, 1.4f, 21.9f, 6.2f, main);
                    Box(-3.2f, 16.6f, 5.2f, 3.2f, 19.2f, 6.4f, main);
                    Box(-3.9f, 13.8f, 5.7f, 3.9f, 16.8f, 6.8f, main);
                    Box(-0.6f, 14.6f, 6.6f, 0.6f, 18.6f, 7.1f, main.Darker());
                    Box(-4.2f, 12.4f, 6.1f, 4.2f, 14f, 6.9f, edge);
                    if (ore >= Ore.Crystal) Box(-1.6f, 20.9f, -0.8f, 1.6f, 22f, 0.8f, stone);
                    break;

                case ArmKind.Dagger:
                    Handle(-4.5f, 2f, 0.8f, -3.5f, 1.4f);
                    Cut("t.ttt.t|ttttttt", -3.5f, 4f);
                    Blade(4f, 17f, 1.7f, 0.5f);
                    break;
                case ArmKind.Sword:
                    Handle(-5f, 2f, 0.8f, -4f, 1.6f);
                    Rod(-7f, -5f, 1.25f, main);
                    Cut("tt.......tt|ttttttttttt", -5.5f, 4.4f);
                    Box(-1.5f, 2.6f, -0.9f, 1.5f, 4.6f, 0.9f, stone);
                    Blade(4.4f, 34f, 2f, 0.6f);
                    break;
                case ArmKind.Sabre:
                    Handle(-5f, 2f, 0.8f, -4f, 1.6f);
                    // A guard for the fingers.
                    Cut("tttttt|....tt|.....t|.....t|.....t|.....t|....tt|..ttt.", -1.5f, 3.4f, false, 1f, 0.7f);
                    Cut("mme......|mmme.....|.mmme....|.mmme....|..mmme...|..mmme...|..mmmme..|...mmme..|...mmme..|...mmmme.|....mmme.|....mmme.|....mmme.|....mmmee|....mmmee|....mmmee|....nmmee|....nmmee|....nmmee|....nmme.|....nmme.|...mnmme.|...mnmme.|...mnmme.|...mmme..|...mmme..|..mmmme..|..mmmme..|..mmme...|..mmme...|..ttt....", -5.5f, 34f, false, 1f, 0.65f);
                    break;
                case ArmKind.Rapier:
                    Handle(-5f, 2f, 0.7f, -4f, 1.6f);
                    Rod(-6.8f, -5f, 1.1f, trim);
                    Box(-2.6f, 2.4f, -2.6f, 2.6f, 3.4f, 2.6f, trim);
                    Box(-3f, 0.8f, 2.2f, 3f, 3f, 3f, trim);
                    Box(-3f, 1.4f, -3f, 3f, 3f, -2.2f, trim);
                    foreach (int side in new[] { -1, 1 }) Box(side * 2.7f - 0.4f, 1.2f, -2.6f, side * 2.7f + 0.4f, 3f, 2.6f, trim);
                    Cut("....tt|.....t|.....t|.....t|....tt|..ttt.", -1.5f, 1.4f, false, 1f, 0.5f);
                    Box(-0.5f, 3.4f, -0.8f, 0.5f, 22f, 0.8f, main);
                    Box(-0.42f, 22f, -0.6f, 0.42f, 34f, 0.6f, main);
                    Box(-0.32f, 34f, -0.4f, 0.32f, 42f, 0.4f, edge);
                    Box(-0.62f, 4f, -0.25f, 0.62f, 20f, 0.25f, main.Darker());
                    break;
                case ArmKind.Greatsword:
                    Handle(-14f, 3f, 0.9f, -12f, 2f);
                    Rod(-17f, -14.6f, 1.6f, main);
                    Box(-1.8f, -16.4f, -0.7f, 1.8f, -15.2f, 0.7f, stone);
                    Cut("tt...........tt|ttttttttttttttt|.tt..ttttt..tt.", -7.5f, 5.4f);
                    Cut("m.......m|mm.....mm|.mmmmmmm.", -4.5f, 11f, false, 1f, 0.9f);
                    Blade(5.4f, 50f, 3f, 0.75f);
                    break;
                case ArmKind.Battleaxe:
                    Handle(-14f, 25f, 0.9f, -12f, -1f);
                    Cut("e..........e|emm......mme|emmmm..mmmme|eemmmttmmmee|eemmmttmmmee|eemmmttmmmee|eemmmttmmmee|emmmm..mmmme|emm......mme|e..........e", -9f, 26f, false, 1.5f);
                    Rod(25f, 28f, 0.7f, trim);
                    Rod(28f, 30f, 0.4f, edge);
                    Box(-1.6f, 17.5f, -1f, 1.6f, 19.5f, 1f, stone);
                    break;
                case ArmKind.Mace:
                    Handle(-7f, 14f, 0.85f, -5.5f, 1.5f);
                    Rod(12.4f, 14f, 1.5f, trim);
                    Rod(14f, 22f, 1.7f, main);
                    foreach (int side in new[] { -1, 1 })
                    {
                        Box(-0.55f, 14.6f, side > 0 ? 1.6f : -4.2f, 0.55f, 21.4f, side > 0 ? 4.2f : -1.6f, main);
                        Box(-0.6f, 16.4f, side > 0 ? 4.1f : -5.1f, 0.6f, 19.6f, side > 0 ? 5.1f : -4.1f, edge);
                        Box(side > 0 ? 1.6f : -4.2f, 14.6f, -0.55f, side > 0 ? 4.2f : -1.6f, 21.4f, 0.55f, main);
                        Box(side > 0 ? 4.1f : -5.1f, 16.4f, -0.6f, side > 0 ? 5.1f : -4.1f, 19.6f, 0.6f, edge);
                        foreach (int back in new[] { -1, 1 }) Box(side * 2.1f - 0.7f, 15.4f, back * 2.1f - 0.7f, side * 2.1f + 0.7f, 20.6f, back * 2.1f + 0.7f, trim);
                    }
                    Rod(22f, 24f, 1f, trim);
                    Rod(24f, 26f, 0.5f, edge);
                    break;
                case ArmKind.Hammer:
                    Handle(-13f, 20f, 0.95f, -11f, -2f);
                    Rod(16.5f, 18.4f, 1.6f, trim);
                    Box(-3.4f, 18f, -5f, 3.4f, 26f, 5f, main);
                    Box(-3.9f, 17.4f, 4.6f, 3.9f, 26.6f, 8.6f, trim);
                    Box(-3.4f, 18f, 8.4f, 3.4f, 26f, 9.6f, edge);
                    Box(-3.9f, 17.4f, -6.4f, 3.9f, 26.6f, -4.6f, trim);
                    // Pointed at the back.
                    Box(-2.4f, 19.4f, -8.6f, 2.4f, 24.6f, -6.2f, main);
                    Box(-1.4f, 20.6f, -10.8f, 1.4f, 23.4f, -8.4f, main);
                    Box(-0.7f, 21.4f, -12.6f, 0.7f, 22.6f, -10.6f, edge);
                    Box(-3.7f, 20.4f, -1.6f, 3.7f, 23.6f, 1.6f, stone);
                    Rod(26f, 28f, 1f, trim);
                    break;
                case ArmKind.Flail:
                    Handle(-8f, 13f, 0.9f, -6.5f, 1.5f);
                    Rod(12f, 14f, 1.3f, trim);
                    for (int i = 0; i < Links - 1; i++)
                    {
                        // Hangs down from its point.
                        To((Part)((int)Link + i), 0f, 14f, 0f);
                        for (int k = 0; k < 2; k++)
                        {
                            Box(-1f, 14f - (k * 2 + 1.6f), -0.3f, 1f, 14f - (k * 2 + 0.1f), 0.3f, dark);
                            Box(-0.3f, 14f - (k * 2 + 2.4f), -1f, 0.3f, 14f - (k * 2 + 0.9f), 1f, trim);
                        }
                    }
                    To((Part)((int)Link + Links - 1), 0f, 14f, 0f);
                    Box(-2.6f, 8f, -2.6f, 2.6f, 13.2f, 2.6f, main);
                    Box(-3f, 9.4f, -1.4f, 3f, 11.8f, 1.4f, trim);
                    Box(-1.4f, 9.4f, -3f, 1.4f, 11.8f, 3f, trim);
                    Box(-0.7f, 9.9f, -5f, 0.7f, 11.3f, 5f, edge);
                    Box(-5f, 9.9f, -0.7f, 5f, 11.3f, 0.7f, edge);
                    Box(-0.7f, 5.8f, -0.7f, 0.7f, 8.4f, 0.7f, edge);
                    Box(-0.6f, 13f, -0.6f, 0.6f, 14.3f, 0.6f, dark);
                    break;
                case ArmKind.Spear:
                    Handle(-26f, 27f, 0.75f, -3f, 3f);
                    Rod(-15f, -9f, 0.9f, wrap);
                    Rod(25f, 28f, 1.2f, trim);
                    Blade(28f, 40f, 2.3f, 0.55f);
                    Cut("mm.....mm|.mmmmmmm.", -4.5f, 29.6f, false, 1f, 0.7f);
                    // A tassel, so that it can be seen from afar.
                    Box(-1.4f, 21f, -1.4f, 1.4f, 25f, 1.4f, new Paint(Kind.Hair, ore == Ore.Crystal ? Rgb.Hex("4a78c0") : ore == Ore.Copper ? Rgb.Hex("5fae98") : Red));
                    break;
                case ArmKind.Halberd:
                    Handle(-24f, 32f, 0.8f, -3f, 3f);
                    Rod(-15f, -9f, 0.95f, wrap);
                    Cut("............ee|.........mmmee|m......mmmmmee|mm....mmmmmmee|emmmttmmmmmmee|eemmttmmmmmmee|em...ttmmmmmee|.....tt..mmmee|.....tt....mee|.....tt.....e.", -6f, 33f);
                    Rod(33f, 37f, 0.8f, main);
                    Rod(37f, 42f, 0.5f, main);
                    Rod(42f, 45f, 0.3f, edge);
                    Rod(20f, 23f, 1.1f, trim);
                    break;
                case ArmKind.Scythe:
                    Handle(-24f, 28f, 0.8f, -2.5f, 2.5f);
                    Box(-0.8f, -13f, 0f, 0.8f, -11.4f, 4.6f, wood);
                    Box(-1f, -13.2f, 4f, 1f, -8.6f, 5.8f, wrap);
                    Cut("..........mmmmmmmmm..........|.....mmmmmmmmmmmmmmmmmm......|tttmmmmmmmmmmmmmmmmmmmmmm....|tttmmmmmeeeeeeeeeemmmmmmmmm..|ttteeeee...........eeemmmmmm.|ttt...................eeemmmm|.........................eeemm|............................e", -1.5f, 30f, false, 1f, 0.7f);
                    Rod(30f, 32.5f, 1f, trim);
                    break;
                case ArmKind.Claws:
                    Paw();
                    To(Twin);
                    Paw();
                    break;
                case ArmKind.Whip:
                    Handle(-6f, 4f, 0.85f, -5f, 2.6f);
                    Rod(3f, 5f, 1.2f, trim);
                    for (int i = 0; i < Lashes; i++)
                    {
                        float half = 0.75f - i * 0.065f;
                        To((Part)((int)Link + i), 0f, 5f, 0f);
                        // Stands on its point.
                        Box(-half, 5f, -half, half, 10.2f, half, new Paint(Kind.Leather, i % 2 == 0 ? wrap.Colour : wrap.Colour * 0.8f));
                        if (i % 2 == 1) Box(-half - 0.2f, 5.2f, -half - 0.2f, half + 0.2f, 6.2f, half + 0.2f, trim);
                        if (i < Lashes - 1) continue;
                        Box(-0.7f, 9.6f, -0.7f, 0.7f, 11.6f, 0.7f, main);
                        Box(-0.4f, 11.4f, -0.4f, 0.4f, 13f, 0.4f, edge);
                    }
                    break;

                case ArmKind.Bow:
                    Box(-1f, -4f, -1f, 1f, 4f, 1f, wrap);
                    Box(-1.1f, 3.6f, -1.2f, 1.1f, 5f, 1.2f, trim);
                    Box(-1.1f, -5f, -1.2f, 1.1f, -3.6f, 1.2f, trim);
                    foreach (int side in new[] { 1, -1 })
                    {
                        To(side > 0 ? LimbA : LimbB, 0f, side * 4.6f, 0f);
                        // Bent back at the tips, like the bows of riders.
                        Limb(side, new[] { (4.6f, 0f, 1.1f), (8f, -0.6f, 1f), (11.4f, -1.7f, 0.95f), (14.6f, -3.2f, 0.9f), (17.4f, -4.4f, 0.8f), (19.6f, -4.2f, 0.7f), (21.2f, -3.2f, 0.7f) });
                    }
                    Strings();
                    To(Load);
                    Arrow(23f);
                    break;
                case ArmKind.Longbow:
                    Box(-1f, -4f, -1.1f, 1f, 4f, 1.1f, wrap);
                    foreach (int side in new[] { 1, -1 })
                    {
                        To(side > 0 ? LimbA : LimbB, 0f, side * 4f, 0f);
                        Limb(side, new[] { (4f, 0f, 1.2f), (9f, -0.3f, 1.15f), (14f, -1f, 1.05f), (19f, -2.1f, 0.95f), (23.4f, -3.5f, 0.85f), (27.4f, -5.2f, 0.75f), (31f, -7f, 0.65f) });
                    }
                    Strings();
                    To(Load);
                    Arrow(27f);
                    break;
                case ArmKind.Crossbow:
                    Stock(-13f);
                    Trigger(0.6f);
                    Box(-1.2f, 0.8f, 3f, 1.2f, 3.2f, 18f, wood);
                    Box(-0.9f, 3.1f, 1f, 0.9f, 3.7f, 17.5f, trim);
                    Box(-1.6f, 0.6f, 15.6f, 1.6f, 3.9f, 18.6f, main);
                    Box(-1.8f, 1f, 5f, 1.8f, 2.6f, 7f, trim);
                    // The stirrup to put a foot into.
                    Cut("ttttt|t...t|t...t", -2.5f, 3f, true, 1f, 0.5f, 19.4f);
                    foreach (int side in new[] { 1, -1 })
                    {
                        To(side > 0 ? LimbA : LimbB, side * 1.4f, 2.2f, 17f);
                        Prod(side, 17f, 14f);
                    }
                    Strings();
                    To(Load);
                    Arrow(14f);
                    break;
                case ArmKind.Repeater:
                    Stock(-11f);
                    Trigger(0.6f);
                    Box(-1.2f, 0.8f, 3f, 1.2f, 3.2f, 16f, wood);
                    Box(-1.6f, 0.6f, 13.6f, 1.6f, 3.9f, 16.6f, main);
                    foreach (int side in new[] { 1, -1 })
                    {
                        To(side > 0 ? LimbA : LimbB, side * 1.4f, 2.2f, 15f);
                        Prod(side, 15f, 10f);
                    }
                    Strings();
                    // The box of bolts goes to and fro with the lever.
                    To(Work, 0f, 3.2f, 6f);
                    Box(-1.5f, 3.6f, 1.4f, 1.5f, 9f, 12f, wood);
                    Box(-1.8f, 3.4f, 1f, 1.8f, 4.6f, 12.4f, trim);
                    Box(-1.8f, 8.6f, 1f, 1.8f, 9.6f, 12.4f, trim);
                    Box(-1.7f, 5.4f, 5f, 1.7f, 7.6f, 8.4f, main);
                    Box(1.6f, 4f, 0f, 2.2f, 5f, 4f, dark);
                    Box(1.4f, 4f, -4f, 3.4f, 5.6f, 0.4f, wrap);
                    break;
                case ArmKind.Sling:
                    Rod(-2.4f, 2.4f, 0.75f, wrap);
                    Rod(1.6f, 2.8f, 1f, trim);
                    To(Work);
                    // Two cords and a pouch, hanging down.
                    foreach (int side in new[] { -1, 1 }) Box(-0.25f, -17f, side * 0.8f - 0.25f, 0.25f, -0.4f, side * 0.8f + 0.25f, new Paint(Kind.Leather, wrap.Colour * 1.2f));
                    Box(-1.8f, -19.6f, -2f, 1.8f, -17f, 2f, wrap);
                    To(Load, 0f, 0f, 0f);
                    Box(-1.3f, -18.8f, -1.4f, 1.3f, -16f, 1.4f, main);
                    break;
                case ArmKind.Knives:
                    To(Load);
                    Rod(-3f, 2f, 0.55f, wrap);
                    Rod(-4.4f, -3f, 0.9f, trim);
                    Blade(2f, 13f, 1.4f, 0.4f);
                    break;
                case ArmKind.Javelin:
                    To(Load);
                    Rod(-22f, 20f, 0.6f, wood);
                    Rod(-3f, 3f, 0.8f, wrap);
                    Rod(18f, 21f, 0.95f, trim);
                    Blade(21f, 30f, 1.4f, 0.45f);
                    Box(-1.8f, -21.6f, -0.2f, 1.8f, -17f, 0.2f, new Paint(Kind.Cloth, Red));
                    Box(-0.2f, -21.6f, -1.8f, 0.2f, -17f, 1.8f, new Paint(Kind.Cloth, Red));
                    break;
                case ArmKind.Boomerang:
                    To(Load);
                    Wing();
                    break;
                case ArmKind.Pistol:
                    Butt(wood);
                    Trigger(1.4f);
                    Box(-1f, 0.8f, -1.6f, 1f, 3f, 12f, wood);
                    Box(-0.9f, 2.4f, -1f, 0.9f, 4.2f, 16f, main);
                    Box(-1.2f, 2.2f, 14.6f, 1.2f, 4.5f, 16.4f, trim);
                    Box(-1.2f, 2.2f, 6f, 1.2f, 4.4f, 7f, trim);
                    Box(-0.5f, 3f, 16.3f, 0.5f, 3.8f, 16.6f, new Paint(Kind.Plain, Night));
                    Lock(3f, 0f);
                    To(Ram, 0f, 1.4f, 13f);
                    Bar(4f, 14.6f, 1.2f, 0.35f, dark);
                    break;
                case ArmKind.Revolver:
                    Butt(wrap);
                    Trigger(1.4f);
                    Box(-1f, 1f, -1.8f, 1f, 5f, 1.4f, trim);
                    Box(-0.9f, 0.8f, 1f, 0.9f, 1.8f, 7f, trim);
                    Box(-0.9f, 4.6f, 1f, 0.9f, 5.6f, 7f, trim);
                    Box(-0.9f, 1.4f, 6.4f, 0.9f, 5.4f, 8f, trim);
                    Box(-0.8f, 3.2f, 7.6f, 0.8f, 5f, 19f, main);
                    Box(-0.5f, 2f, 7.6f, 0.5f, 3.2f, 16f, trim);
                    Box(-0.25f, 5f, 17.6f, 0.25f, 5.9f, 18.6f, edge);
                    Box(-0.45f, 3.7f, 18.9f, 0.45f, 4.5f, 19.2f, new Paint(Kind.Plain, Night));
                    To(Work, 0f, 3.2f, 4f);
                    Box(-1.7f, 1.9f, 1.8f, 1.7f, 4.5f, 6.2f, main);
                    Box(-1.3f, 1.5f, 1.8f, 1.3f, 4.9f, 6.2f, main);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * (float)Math.PI / 3f, x = (float)Math.Cos(a) * 1.15f, y = 3.2f + (float)Math.Sin(a) * 1.15f;
                        Box(x - 0.35f, y - 0.35f, 1.5f, x + 0.35f, y + 0.35f, 1.9f, new Paint(Kind.Metal, Gild));
                    }
                    To(Cock, 0f, 4f, -1.4f);
                    Box(-0.4f, 3.6f, -2.4f, 0.4f, 6.4f, -1.2f, dark);
                    Box(-0.4f, 5.8f, -3.2f, 0.4f, 6.6f, -2.2f, dark);
                    break;
                case ArmKind.Musket:
                    Stock(-14f);
                    Trigger(1.4f);
                    Box(-1.1f, 1f, 2.6f, 1.1f, 3f, 30f, wood);
                    Box(-0.85f, 2.8f, 0f, 0.85f, 4.5f, 40f, main);
                    foreach (float z in new[] { 10f, 19f, 28f }) Box(-1.3f, 0.8f, z, 1.3f, 4.7f, z + 1.3f, trim);
                    Box(-1.1f, 2.5f, 38.4f, 1.1f, 4.8f, 40.2f, trim);
                    Box(-0.25f, 4.4f, 37f, 0.25f, 5.4f, 38f, edge);
                    Box(-0.5f, 3.2f, 40f, 0.5f, 4.1f, 40.4f, new Paint(Kind.Plain, Night));
                    Lock(3.2f, 0.6f);
                    To(Ram, 0f, 0.6f, 30f);
                    Bar(8f, 37f, 0.5f, 0.3f, dark);
                    break;
                case ArmKind.Blunderbuss:
                    Stock(-11f);
                    Trigger(1.4f);
                    Box(-1.2f, 0.8f, 2.6f, 1.2f, 3f, 13f, wood);
                    Box(-1.2f, 2.4f, 0f, 1.2f, 4.8f, 13f, main);
                    for (int i = 0; i < 4; i++)
                    {
                        float r = 1.5f + i * 0.55f;
                        Box(-r, 3.6f - r, 13f + i * 1.9f, r, 3.6f + r, 15.1f + i * 1.9f, i == 3 ? trim : main);
                    }
                    Box(-2.2f, 1.4f, 20.6f, 2.2f, 5.8f, 21f, new Paint(Kind.Plain, Night));
                    Box(-1.5f, 1.8f, 7f, 1.5f, 5.1f, 8.4f, trim);
                    Lock(3.4f, 0.6f);
                    To(Ram, 0f, 0.6f, 12f);
                    Bar(3f, 13.6f, 0.3f, 0.35f, dark);
                    break;
                case ArmKind.Mortar:
                    Stock(-11f);
                    Trigger(1.4f);
                    Box(-1.4f, 0.4f, 2.6f, 1.4f, 2.4f, 12f, wood);
                    Box(-3f, 1.6f, 5f, 3f, 7.6f, 17f, main);
                    Box(-3.4f, 1.2f, 15f, 3.4f, 8f, 17.4f, trim);
                    Box(-3.4f, 1.2f, 4f, 3.4f, 8f, 5.8f, trim);
                    Box(-3.2f, 1.4f, 9.6f, 3.2f, 7.8f, 10.8f, wrap);
                    Box(-2.4f, 2.2f, 17.2f, 2.4f, 7f, 17.6f, new Paint(Kind.Plain, Night));
                    Box(-0.3f, 8f, 15.6f, 0.3f, 9.4f, 16.4f, edge);
                    // The breech falls open.
                    To(Work, 0f, 1.6f, 4f);
                    Box(-2.6f, 1.8f, 1.4f, 2.6f, 7.4f, 4.2f, trim);
                    Box(-1f, 3.6f, 0.2f, 1f, 5.6f, 1.6f, stone);
                    To(Load, 0f, 4.6f, 4f);
                    Shell();
                    break;
                case ArmKind.Flamer:
                    Stock(-9f);
                    Trigger(1.4f);
                    Box(-1.6f, 1.2f, 2f, 1.6f, 4.4f, 12f, main);
                    Box(-1.9f, 0.9f, 10f, 1.9f, 4.7f, 11.6f, trim);
                    Box(-1f, 2f, 12f, 1f, 4f, 19f, dark);
                    Box(-1.7f, 1.3f, 18.4f, 1.7f, 4.7f, 21f, trim);
                    Box(-1.1f, 1.9f, 20.8f, 1.1f, 4.1f, 21.4f, new Paint(Kind.Glow, Flame));
                    // Two bottles of oil, and a pipe from them.
                    foreach (int side in new[] { -1, 1 })
                    {
                        Box(side * 2.2f - 1.8f, 4.6f, -4f, side * 2.2f + 1.8f, 8.2f, 6f, side > 0 ? main : new Paint(Kind.Metal, Red));
                        Box(side * 2.2f - 1.1f, 5.3f, 5.8f, side * 2.2f + 1.1f, 7.5f, 7.4f, trim);
                    }
                    Box(-4.3f, 4.2f, 0.4f, 4.3f, 8.5f, 1.6f, wrap);
                    Box(-0.5f, 4.4f, 6.6f, 0.5f, 6.8f, 7.6f, new Paint(Kind.Metal, Gild));
                    // A little flame that never goes out.
                    To(Work, 0f, 0.4f, 21f);
                    Box(-0.4f, 0f, 18f, 0.4f, 0.8f, 21f, dark);
                    Box(-0.5f, 0.2f, 20.8f, 0.5f, 1.6f, 21.8f, new Paint(Kind.Glow, "ffd060"));
                    break;
                case ArmKind.Bomb:
                    To(Load);
                    Ball();
                    break;
                case ArmKind.Staff:
                    Handle(-24f, 25f, 0.8f, -3f, 3f);
                    Rod(-16f, -11f, 0.95f, wrap);
                    Rod(23f, 26f, 1.4f, trim);
                    foreach (int side in new[] { -1, 1 })
                    {
                        // Four prongs around the stone.
                        Box(-0.6f, 25f, side * 2.6f - 0.8f, 0.6f, 27f, side * 2.6f + 0.8f, main);
                        Box(-0.6f, 26.6f, side * 3.9f - 0.7f, 0.6f, 32f, side * 3.9f + 0.7f, main);
                        Box(-0.5f, 31.6f, side * 3f - 0.7f, 0.5f, 34f, side * 3f + 0.7f, edge);
                        Box(side * 2.6f - 0.8f, 25f, -0.6f, side * 2.6f + 0.8f, 27f, 0.6f, main);
                        Box(side * 3.7f - 0.6f, 26.6f, -0.6f, side * 3.7f + 0.6f, 30f, 0.6f, trim);
                    }
                    To(Work, 0f, 30f, 0f);
                    Box(-1.8f, 28.2f, -1.8f, 1.8f, 31.8f, 1.8f, stone);
                    Box(-1.1f, 26.9f, -1.1f, 1.1f, 33.1f, 1.1f, stone);
                    break;
                case ArmKind.Wand:
                    Handle(-4.5f, 3f, 0.75f, -3.5f, 2f);
                    Rod(2.6f, 4f, 1.2f, trim);
                    Rod(4f, 11f, 0.6f, wood);
                    Box(-0.75f, 5.4f, -0.75f, 0.75f, 6.4f, 0.75f, main);
                    Box(-0.75f, 8.4f, -0.75f, 0.75f, 9.4f, 0.75f, main);
                    Rod(10.6f, 12.4f, 1.1f, main);
                    To(Work, 0f, 14.4f, 0f);
                    Box(-1.1f, 12.8f, -1.1f, 1.1f, 16f, 1.1f, stone);
                    Box(-0.6f, 12.2f, -0.6f, 0.6f, 17.4f, 0.6f, stone);
                    break;
            }
        }

        void Paw()
        {
            Rod(-3f, 3f, 0.7f, wrap);
            Box(-0.9f, -3.8f, -0.8f, 0.9f, -2.8f, 3.4f, trim);
            Box(-0.9f, 2.8f, -0.8f, 0.9f, 3.8f, 3.4f, trim);
            Box(-1.1f, -3.8f, 2.8f, 1.1f, 3.8f, 4.2f, main);
            foreach (float y in new[] { -2.8f, 0f, 2.8f })
            {
                Box(-0.45f, y - 0.8f, 4f, 0.45f, y + 0.8f, 10f, main);
                Box(-0.4f, y - 1f, 9.6f, 0.4f, y + 0.4f, 13.4f, main);
                Box(-0.3f, y - 1.2f, 13f, 0.3f, y - 0.2f, 16f, edge);
            }
        }

        void Limb(int side, (float y, float z, float half)[] steps)
        {
            for (int i = 0; i + 1 < steps.Length; i++)
            {
                var (y, z, half) = steps[i];
                float next = steps[i + 1].y + 0.3f;
                Box(-half, Math.Min(side * y, side * next), z - 0.8f, half, Math.Max(side * y, side * next), z + 0.8f, wood);
                Box(-half * 0.6f, Math.Min(side * y, side * next), z + 0.7f, half * 0.6f, Math.Max(side * y, side * next), z + 1.15f, main);
            }
            var (top, back, slim) = steps[steps.Length - 1];
            Box(-slim, Math.Min(side * (top - 0.6f), side * (top + 2f)), back - 0.7f, slim, Math.Max(side * (top - 0.6f), side * (top + 2f)), back + 0.7f, edge);
        }

        /// <summary>A limb of a crossbow, to the side.</summary>
        void Prod(int side, float z, float length)
        {
            const int steps = 5;
            for (int i = 0; i < steps; i++)
            {
                float a = 1.2f + i * length / steps, b = a + length / steps + 0.2f, back = i * i * 0.24f;
                Box(Math.Min(side * a, side * b), 1.3f + i * 0.08f, z - 1f - back, Math.Max(side * a, side * b), 3.2f - i * 0.08f, z + 0.6f - back, i == steps - 1 ? edge : main);
            }
        }

        void Wing()
        {
            Cut("eee........|mmme.......|mmmme......|.mmmme.....|..mmmme....|...mmmme...|....mMMme..|....mMMMe..|....gMMMe..|...mmMMme..|...mmmme...|..mmmme....|.mmmme.....|mmmme......|mmme.......|eee........", -6f, 8f, false, 1f, 0.7f);
        }

        void Ball()
        {
            Box(-3f, -2f, -3f, 3f, 4f, 3f, main);
            Box(-3.5f, -1f, -2f, 3.5f, 3f, 2f, main);
            Box(-2f, -1f, -3.5f, 2f, 3f, 3.5f, main);
            Box(-2f, -2.5f, -2f, 2f, 4.5f, 2f, main);
            Box(-3.65f, 0.5f, -2.1f, 3.65f, 1.5f, 2.1f, trim);
            Box(-2.1f, 0.5f, -3.65f, 2.1f, 1.5f, 3.65f, trim);
            Rod(4.4f, 5.6f, 1.1f, trim);
            Rod(5.6f, 7.4f, 0.4f, new Paint(Kind.Cloth, Cord));
            Rod(7.2f, 8.4f, 0.6f, new Paint(Kind.Glow, "ffc040"));
        }

        void Shell()
        {
            Box(-2f, 2.6f, 3f, 2f, 6.6f, 9f, main);
            Box(-1.4f, 3.2f, 9f, 1.4f, 6f, 11f, new Paint(Kind.Metal, Red));
            Box(-2.2f, 2.4f, 3.6f, 2.2f, 6.8f, 4.6f, new Paint(Kind.Metal, Gild));
        }

        void Shape(MissileKind kind)
        {
            switch (kind)
            {
                case MissileKind.Pebble:
                    Box(-1.4f, -1.2f, -1.4f, 1.4f, 1.2f, 1.4f, main);
                    Box(-1f, -1.6f, -1f, 1f, 1.6f, 1f, main);
                    break;
                case MissileKind.Knife: Shape(ArmKind.Knives); break;
                case MissileKind.Javelin: Shape(ArmKind.Javelin); break;
                case MissileKind.Disc: Shape(ArmKind.Boomerang); break;
                case MissileKind.Bullet:
                    Box(-0.5f, -0.5f, -7f, 0.5f, 0.5f, 1f, new Paint(Kind.Glow, "ffd890"));
                    Box(-0.8f, -0.8f, 0f, 0.8f, 0.8f, 2f, main);
                    break;
                case MissileKind.Pellet:
                    Box(-0.35f, -0.35f, -3f, 0.35f, 0.35f, 0.6f, new Paint(Kind.Glow, "ffc870"));
                    Box(-0.55f, -0.55f, 0f, 0.55f, 0.55f, 1.1f, main);
                    break;
                case MissileKind.Shell:
                    Box(-2f, -2f, -4f, 2f, 2f, 2f, main);
                    Box(-1.4f, -1.4f, 2f, 1.4f, 1.4f, 4f, new Paint(Kind.Metal, Red));
                    Box(-2.2f, -2.2f, -3.4f, 2.2f, 2.2f, -2.4f, new Paint(Kind.Metal, Gild));
                    Box(-1.2f, -1.2f, -4.6f, 1.2f, 1.2f, -3.9f, new Paint(Kind.Glow, Flame));
                    break;
                case MissileKind.Bomb:
                case MissileKind.Charge: Ball(); break;
                default: Arrow(23f); break;
            }
        }
    }
}
