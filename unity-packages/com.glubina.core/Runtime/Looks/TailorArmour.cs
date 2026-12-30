using System;

namespace Glubina.Core
{
    /// <summary>Armour over the clothes. It takes the place of the hat, the coat, the pauldrons and the boots while it is worn.</summary>
    public sealed partial class Tailor
    {
        static readonly Rgb Pelt = Rgb.Hex("7a5636"), PaleFur = Rgb.Hex("cdb489"), Copper = Rgb.Hex("c8733f"), Patina = Rgb.Hex("5fae98"), Basalt = Rgb.Hex("3a3640"), Shard = Rgb.Hex("58c8ee");

        /// <summary>By <see cref="Slot"/>.</summary>
        readonly Block[] worn = new Block[Armours.Slots];

        bool Wears(Slot slot) => worn[(int)slot] != Block.Air;

        /// <summary>One piece of armour by itself, or a hide, for its picture and for the hand.</summary>
        public static Suit Piece(Block piece)
        {
            // Boots stand a little apart.
            var tailor = new Tailor(new Persona(), Blocks.IsArmour(piece) && Armours.SlotOf(piece) == Slot.Boots ? 1.1f : 0f);
            if (Blocks.IsArmour(piece)) tailor.PutOn(piece);
            else tailor.Fell();
            return Canvas.Paint(tailor.boxes, tailor.Point, part => 1f, 1f);
        }

        void ArmourOn()
        {
            foreach (Block piece in worn)
                if (piece != Block.Air) PutOn(piece);
        }

        void PutOn(Block piece)
        {
            Mail mail = Armours.MailOf(piece);
            switch (Armours.SlotOf(piece))
            {
                case Slot.Helm: Helm(mail); break;
                case Slot.Chest: Cuirass(mail); break;
                case Slot.Legs: Greaves(mail); break;
                default: Sabatons(mail); break;
            }
        }

        static Paint Stock(Mail mail)
        {
            switch (mail)
            {
                case Mail.Hide: return Of(Kind.Leather, Pelt);
                case Mail.Copper: return Of(Kind.Metal, Copper);
                case Mail.Gold: return Of(Kind.Metal, Gold);
                case Mail.Iron: return Of(Kind.Metal, Rgb.Hex("7c838e"));
                case Mail.Crystal: return Of(Kind.Gem, Shard);
                default: return Of(Kind.Rock, Basalt);
            }
        }

        static Paint Trim(Mail mail)
        {
            switch (mail)
            {
                case Mail.Hide: return Of(Kind.Fur, PaleFur);
                case Mail.Copper: return Of(Kind.Metal, Patina);
                case Mail.Gold: return Of(Kind.Cloth, Red);
                case Mail.Iron: return Of(Kind.Metal, Rgb.Hex("aeb6c2"));
                case Mail.Crystal: return Of(Kind.Metal, Rgb.Hex("e4eef6"));
                default: return Of(Kind.Metal, Rgb.Hex("6a5a56"));
            }
        }

        static readonly Rgb Ember = Rgb.Hex("ff8a2a");

        /// <summary>A shell around the head that leaves the face free from the chin to the brow.</summary>
        void Shell(Paint paint, float low, float more, float brow)
        {
            Top(-4f - more, low, -4f - more, 4f + more, 8f + more, -2.4f, paint);
            Tops(3.2f, low, -3f, 4f + more, 8f + more, 4.2f, paint);
            Top(-4f - more, brow, -4f, 4f + more, 8.2f + more, 4f + more, paint);
        }

        void Helm(Mail mail)
        {
            Paint main = Stock(mail), trim = Trim(mail);
            switch (mail)
            {
                case Mail.Hide:
                    Shell(main, 0.4f, 0.65f, 6.9f);
                    Tier(5.1f, 6.7f, 8.1f, trim);
                    Tops(4.4f, 0.2f, -2.2f, 5.2f, 4.6f, 2f, trim);
                    // The ears of whoever it was.
                    Tops(2.2f, 8.4f, -1.4f, 4.2f, 10.6f, -0.2f, main, new Pic(Face.Front, "....|.pp.|.pp.", null, null, ('p', PaleFur, false)));
                    break;
                case Mail.Copper:
                    Shell(main, 1.4f, 0.6f, 6.7f);
                    Tier(5.3f, 6.5f, 7.3f, trim);
                    Tier(3.4f, 8.4f, 9.6f, main);
                    Tier(1.1f, 9.4f, 10.4f, trim);
                    // Rivets all along the brim, and a pipe to breathe through.
                    foreach (float x in new[] { -3.8f, -1.4f, 0.8f, 3.2f }) Top(x, 7.5f, 4.4f, x + 0.6f, 8.1f, 4.9f, trim);
                    Tops(4.5f, 2.2f, -1.6f, 5.6f, 4.8f, 1f, trim);
                    Tops(4.7f, 4.6f, -0.9f, 5.4f, 6.6f, 0.2f, main.Darker());
                    break;
                case Mail.Gold:
                    Shell(main, 2.2f, 0.55f, 6.6f);
                    Tier(4.9f, 6.5f, 7.5f, main.Darker(0.8f));
                    foreach (float x in new[] { -4.5f, -2.4f, 1.2f, 3.3f }) Top(x, 7.4f, 4.2f, x + 1.2f, 9.6f, 4.9f, main);
                    Top(-0.9f, 7.4f, 4.3f, 0.9f, 10.8f, 5f, main);
                    Top(-0.55f, 7.8f, 4.8f, 0.55f, 9.2f, 5.3f, Of(Kind.Gem, Red));
                    // A crest from the brow to the nape.
                    Top(-0.6f, 8.4f, -4.2f, 0.6f, 9.4f, 3.6f, main);
                    Top(-0.9f, 9.2f, -5.4f, 0.9f, 11.8f, 2.8f, Of(Kind.Hair, Red));
                    Top(-0.8f, 4.4f, -6f, 0.8f, 9.6f, -4.4f, Of(Kind.Hair, Red * 0.85f));
                    break;
                case Mail.Iron:
                    Shell(main, 0f, 0.6f, 6.5f);
                    Tier(4.95f, 6.3f, 7.1f, trim);
                    Top(-0.45f, 2.8f, 4.2f, 0.45f, 8.8f, 5f, trim);
                    Tops(2.9f, 0f, 3.6f, 4.6f, 3.6f, 4.8f, main);
                    Top(-0.5f, 8.4f, -4.4f, 0.5f, 9.8f, 4f, trim);
                    foreach (float y in new[] { 1f, 2.2f }) Tops(3.4f, y, 4.7f, 4.2f, y + 0.5f, 4.95f, Of(Kind.Plain, Dark));
                    Top(-3.4f, -0.6f, -5.2f, 3.4f, 1f, -4.2f, main.Darker(0.85f));
                    break;
                case Mail.Crystal:
                    Shell(main, 1.4f, 0.6f, 6.7f);
                    Tier(4.9f, 6.5f, 7.2f, trim);
                    Top(-0.7f, 7f, 4.4f, 0.7f, 9f, 5.3f, Of(Kind.Glow, Ice));
                    // Shards grow out of it like a crown.
                    Top(-0.8f, 8.4f, -1.2f, 0.8f, 13.2f, 0.4f, main);
                    Tops(1.6f, 8.4f, -1f, 2.8f, 11.8f, 0.2f, main);
                    Tops(3.1f, 8.2f, -1.6f, 4.2f, 10.4f, -0.5f, main);
                    Top(-0.6f, 8.2f, -3.6f, 0.6f, 11.4f, -2.4f, main);
                    Top(-0.35f, 13f, -0.8f, 0.35f, 14f, 0f, Of(Kind.Glow, Ice));
                    Tops(4.4f, 1.8f, -0.8f, 5.1f, 4.6f, 1.2f, trim);
                    break;
                default:
                    Shell(main, -0.4f, 0.9f, 6.4f);
                    Tops(2.6f, -0.4f, 3.6f, 4.9f, 3.4f, 5f, main);
                    Tier(5.2f, 6.2f, 7.3f, trim);
                    Tops(1f, 6.5f, 5.1f, 3.4f, 7f, 5.35f, Of(Kind.Glow, Ember));
                    Top(-1.4f, 8.6f, -4.6f, 1.4f, 10f, 4.4f, Of(Kind.Lava, Basalt));
                    // Horns of rock.
                    Tops(4.6f, 6.8f, -1.2f, 7f, 8.8f, 1.2f, main);
                    Tops(6f, 8.4f, -0.9f, 7.6f, 11.6f, 0.9f, main);
                    Tops(6.5f, 11.4f, -0.5f, 7.3f, 12.8f, 0.4f, Of(Kind.Glow, Ember));
                    break;
            }
        }

        /// <summary>A plate over each shoulder that rises with the arm.</summary>
        void Shoulderplate(float low, float high, float more, Paint paint) => Both(Part.ArmR, armAt - arm - 0.3f, low, -arm - 0.8f - more, armAt + arm + 0.8f + more, high, arm + 0.8f + more, paint);

        void Cuirass(Mail mail)
        {
            Paint main = Stock(mail), trim = Trim(mail);
            // Over any shirt, belly and belt.
            float front = deep + 0.7f, full = belly * 1.25f, half = arm + 0.6f;
            void Cuff(float low, float high, float more, Paint paint) => Both(Part.ForeR, armAt - half - more, low, -half - more, armAt + half + more, high, half + more, paint);
            void Buckle(Rgb colour) => Add(Part.Body, -1f, 11.5f, front + full * 0.9f, 1f, 13.1f, front + full * 0.9f + 0.7f, Of(Kind.Metal, colour), new Pic(Face.Front, "....|.KK.|....", null, null, ('K', Dark, false)));
            Trunk(0.7f, mail == Mail.Hide ? 11.6f : 12.6f, 20.8f, main);
            switch (mail)
            {
                case Mail.Hide:
                    Add(Part.Body, -3.6f, 19.6f, -deep - 1.1f, 3.6f, 21.4f, deep + 1f, trim);
                    Shoulderplate(18f, 21.2f, 0f, trim);
                    Sleeves(0.5f, 15.4f, 18.6f, main);
                    // A strap across with stitches beside it.
                    for (int i = 0; i < 8; i++) Add(Part.Body, -chest + 0.2f + i * (2f * chest - 1.6f) / 7f, 13f + i * 0.9f, front - 0.3f, -chest + 1.6f + i * (2f * chest - 1.6f) / 7f, 14.6f + i * 0.9f, front + 0.35f + (i < 3 ? full : 0f), Of(Kind.Leather, Pelt * 0.6f));
                    Trunk(0.85f, 11.4f, 12.8f, Of(Kind.Leather, Pelt * 0.6f));
                    Buckle(Iron);
                    Cuff(12.2f, 14.6f, 0f, main.Darker(0.8f));
                    Cuff(14.4f, 15.2f, 0.2f, trim);
                    break;
                case Mail.Copper:
                    Trunk(0.85f, 12.4f, 13.4f, trim);
                    Trunk(0.85f, 19.6f, 20.6f, trim);
                    Add(Part.Body, -2.2f, 15.6f, front, 2.2f, 19f, front + 0.5f, main.Darker(0.85f));
                    // A gauge that has seen better days.
                    Add(Part.Body, -1.3f, 16f, front + 0.4f, 1.3f, 18.6f, front + 0.9f, trim, new Pic(Face.Front, ".www.|wwKww|wwKww|wwwrw|.www.", null, null, ('w', White, false), ('K', Dark, false), ('r', Red, false)));
                    foreach (float y in new[] { 14.2f, 16.4f, 18.4f }) Both(Part.Body, chest - 0.5f, y, front - 0.2f, chest + 0.1f, y + 0.6f, front + 0.25f, trim);
                    Shoulderplate(17.8f, 21f, 0f, main);
                    Shoulderplate(17.4f, 18.2f, 0.25f, trim);
                    Cuff(12.2f, 15f, 0f, main);
                    Cuff(12.9f, 13.6f, 0.2f, trim);
                    break;
                case Mail.Gold:
                    Both(Part.Body, 0.3f, 16.4f, front - 0.2f, chest - 0.3f, 19.6f, front + 0.6f, main);
                    Add(Part.Body, -0.9f, 14f, front - 0.2f + full, 0.9f, 16.6f, front + 0.6f + full, Of(Kind.Gem, Red));
                    Trunk(0.85f, 12.4f, 13.4f, trim);
                    Buckle(Gold);
                    // Strips of red leather with golden tips.
                    for (int i = 0; i < 4; i++) Add(Part.Body, -3.8f + i * 1.95f, 9.4f, front - 0.7f, -2.2f + i * 1.95f, 12.6f, front + 0.1f, trim, new Pic(Face.Front, "yyyy", null, 5, ('y', Gold, false)));
                    Shoulderplate(18.2f, 21.2f, 0f, main);
                    Shoulderplate(17.2f, 18.6f, 0.3f, main.Darker(0.8f));
                    Both(Part.ArmR, armAt + 0.2f, 21f, -0.6f, armAt + arm + 1f, 22.4f, 0.6f, main);
                    Cuff(12.2f, 15.2f, 0f, main);
                    break;
                case Mail.Iron:
                    Both(Part.Body, 0.2f, 15.8f, front - 0.2f, chest - 0.2f, 19.8f, front + 0.6f, main);
                    Add(Part.Body, -0.35f, 13f, front - 0.2f, 0.35f, 20f, front + 0.85f + full, trim);
                    foreach (float y in new[] { 13.2f, 14.6f }) Trunk(0.85f, y, y + 0.5f, trim);
                    Add(Part.Body, -3f, 20f, -3f, 3f, 21.6f, 2.8f, trim);
                    Shoulderplate(17.8f, 21.4f, 0.3f, main);
                    Shoulderplate(16.8f, 18.2f, 0.6f, main.Darker(0.82f));
                    Shoulderplate(20.4f, 21f, 0.45f, trim);
                    Sleeves(0.5f, 15f, 17.4f, main.Darker(0.7f));
                    Cuff(12.1f, 15.4f, 0.1f, main);
                    Cuff(14.6f, 15.4f, 0.3f, trim);
                    break;
                case Mail.Crystal:
                    Both(Part.Body, 0.5f, 16.2f, front - 0.2f, 3.2f, 19.6f, front + 0.9f, main);
                    Add(Part.Body, -0.9f, 14f, front - 0.2f, 0.9f, 17f, front + 1.1f + full, Of(Kind.Glow, Ice));
                    Trunk(0.85f, 12.4f, 13.2f, trim);
                    Trunk(0.85f, 20f, 20.7f, trim);
                    Shoulderplate(18.4f, 21.2f, 0f, main);
                    Shoulderplate(18f, 18.8f, 0.2f, trim);
                    Both(Part.ArmR, armAt - 0.3f, 21f, -1.4f, armAt + 1.1f, 24.4f, 0f, main);
                    Both(Part.ArmR, armAt + 0.8f, 20.8f, 0.2f, armAt + 2f, 23f, 1.4f, main);
                    Both(Part.ArmR, armAt + 0.1f, 24.2f, -1f, armAt + 0.8f, 25f, -0.3f, Of(Kind.Glow, Ice));
                    Cuff(12.2f, 15f, 0f, main);
                    Cuff(14.6f, 15.3f, 0.2f, trim);
                    break;
                default:
                    Both(Part.Body, 0.4f, 15.6f, front - 0.2f, chest, 19.8f, front + 1f, main);
                    // Its heart still burns.
                    Add(Part.Body, -1f, 15.4f, front - 0.2f, 1f, 17.4f, front + 1.2f + full * 0.6f, Of(Kind.Glow, Ember));
                    Trunk(0.95f, 12.4f, 13.8f, trim);
                    Add(Part.Body, -3.2f, 19.8f, -3.2f, 3.2f, 21.8f, 3f, main);
                    Shoulderplate(17.2f, 21.8f, 0.7f, main);
                    Shoulderplate(16.4f, 17.8f, 1f, trim);
                    Both(Part.ArmR, armAt - 0.4f, 21.6f, -1.6f, armAt + 1.8f, 23f, 1.6f, Of(Kind.Lava, Basalt));
                    Cuff(12f, 15.4f, 0.3f, main);
                    Cuff(13.4f, 14f, 0.5f, Of(Kind.Glow, Ember));
                    break;
            }
        }

        void Greaves(Mail mail)
        {
            Paint main = Stock(mail), trim = Trim(mail);
            float half = leg + 0.45f, x1 = legAt + leg + 0.45f;
            Hose(0.45f, 1.4f, 11.6f, main);
            // The knee, and a plate that hangs over the thigh.
            void Kneeplate(float more, Paint paint) => Both(Part.ShinR, legAt - leg + 0.2f, 4.6f, half - 0.4f, legAt + leg - 0.2f, 7f, half + 0.6f + more, paint);
            void Tasset(float low, float more, Paint paint) => Both(Part.LegR, 0.3f, low, -half - more, x1 + more, 11.8f, half + more, paint);
            switch (mail)
            {
                case Mail.Hide:
                    Tasset(9.4f, 0.3f, trim);
                    Kneeplate(0f, main.Darker(0.7f));
                    break;
                case Mail.Copper:
                    Tasset(8.6f, 0.25f, main);
                    Both(Part.LegR, 0.3f, 8.2f, -half - 0.4f, x1 + 0.4f, 9f, half + 0.4f, trim);
                    Kneeplate(0.1f, trim);
                    break;
                case Mail.Gold:
                    Tasset(9f, 0.25f, main);
                    Kneeplate(0.3f, main);
                    Both(Part.ShinR, legAt - 0.6f, 5.2f, half + 0.7f, legAt + 0.6f, 6.4f, half + 1.2f, Of(Kind.Gem, Red));
                    break;
                case Mail.Iron:
                    Tasset(8.2f, 0.35f, main);
                    Both(Part.LegR, 0.3f, 9.8f, -half - 0.5f, x1 + 0.5f, 10.4f, half + 0.5f, trim);
                    Kneeplate(0.3f, trim);
                    Both(Part.ShinR, legAt - 0.35f, 1.6f, half - 0.2f, legAt + 0.35f, 4.8f, half + 0.4f, trim);
                    break;
                case Mail.Crystal:
                    Tasset(9f, 0.25f, main);
                    Both(Part.LegR, 0.3f, 8.6f, -half - 0.35f, x1 + 0.35f, 9.2f, half + 0.35f, trim);
                    Kneeplate(0.1f, main);
                    Both(Part.ShinR, legAt - 0.5f, 5.6f, half + 0.4f, legAt + 0.5f, 8f, half + 1.2f, main);
                    break;
                default:
                    Tasset(7.8f, 0.6f, main);
                    Both(Part.LegR, 0.3f, 7.6f, -half - 0.75f, x1 + 0.75f, 8.4f, half + 0.75f, trim);
                    Kneeplate(0.6f, main);
                    Both(Part.ShinR, legAt - 0.9f, 5.4f, half + 1f, legAt + 0.9f, 6.2f, half + 1.4f, Of(Kind.Glow, Ember));
                    break;
            }
        }

        void Sabatons(Mail mail)
        {
            Paint main = Stock(mail), trim = Trim(mail);
            float half = leg + 0.6f, x0 = Math.Max(0.02f, legAt - half), x1 = legAt + half;
            void Shoe(float high, float toe, Paint sole)
            {
                Both(Part.ShinR, x0, 0.4f, -half, x1, high, half, main);
                Both(Part.ShinR, x0, 0.4f, half - 0.2f, x1, 2.6f, half + toe, main);
                Both(Part.ShinR, x0, 0f, -half - 0.1f, x1 + 0.1f, 0.7f, half + toe + 0.1f, sole);
            }
            void Band(float low, float high, float more, Paint paint) => Both(Part.ShinR, x0, low, -half - more, x1 + more, high, half + more, paint);
            switch (mail)
            {
                case Mail.Hide:
                    Shoe(4f, 1.4f, Of(Kind.Leather, Pelt * 0.5f));
                    Band(3.6f, 5.2f, 0.35f, trim);
                    break;
                case Mail.Copper:
                    Shoe(4.4f, 1.5f, trim);
                    Band(4f, 4.8f, 0.2f, trim);
                    Both(Part.ShinR, x0 + 0.4f, 1f, half + 1.4f, x1 - 0.4f, 2f, half + 1.8f, trim);
                    break;
                case Mail.Gold:
                    Shoe(4.4f, 1.5f, main.Darker(0.6f));
                    Band(4f, 5f, 0.25f, trim);
                    // Small wings at the ankles.
                    Both(Part.ShinR, x1, 3f, -half - 0.8f, x1 + 0.6f, 4.2f, 0.4f, Of(Kind.Hair, White));
                    Both(Part.ShinR, x1, 4f, -half - 1.6f, x1 + 0.6f, 5.2f, -0.6f, Of(Kind.Hair, White));
                    break;
                case Mail.Iron:
                    Shoe(4.8f, 1.5f, main.Darker(0.6f));
                    foreach (float y in new[] { 1.6f, 3f, 4.4f }) Band(y, y + 0.5f, 0.15f, trim);
                    Both(Part.ShinR, legAt - 0.8f, 0.8f, half + 1.2f, legAt + 0.8f, 2f, half + 2.2f, trim);
                    break;
                case Mail.Crystal:
                    Shoe(4.4f, 1.5f, trim);
                    Band(4f, 4.8f, 0.2f, trim);
                    Both(Part.ShinR, legAt - 0.6f, 1f, half + 1.2f, legAt + 0.6f, 3.4f, half + 2f, main);
                    break;
                default:
                    Shoe(5f, 1.8f, trim);
                    Band(4.4f, 5.4f, 0.3f, main);
                    Band(3f, 3.5f, 0.12f, Of(Kind.Glow, Ember));
                    Both(Part.ShinR, x0 + 0.3f, 1f, half + 1.7f, x1 - 0.3f, 2.4f, half + 2.4f, trim);
                    break;
            }
        }

        /// <summary>A hide rolled up and tied.</summary>
        void Fell()
        {
            Paint fur = Of(Kind.Fur, Pelt), inside = Of(Kind.Leather, PaleFur), cord = Of(Kind.Leather, Pelt * 0.45f);
            Add(Part.Body, -4f, 11f, -1.8f, 4f, 14.6f, 1.8f, fur);
            Add(Part.Body, -3.9f, 11.5f, -2.3f, 3.9f, 14.1f, 2.3f, fur);
            Both(Part.Body, 3.8f, 11.4f, -1.4f, 4.2f, 14.2f, 1.4f, inside, new Pic(Face.Right, "......|.####.|.#..#.|.#.##.|.#....|......", null, null, ('#', Pelt * 0.6f, false)));
            Add(Part.Body, -3.7f, 10.6f, 1.6f, 3.7f, 11.4f, 4f, inside);
            Both(Part.Body, 1.8f, 10.8f, -2.5f, 2.6f, 14.9f, 2.5f, cord);
        }
    }
}
