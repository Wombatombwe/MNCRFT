using System;

namespace Glubina.Core
{
    public sealed partial class Tailor
    {
        void HornsOn()
        {
            Rgb colour = Dye(Trait.HornsColour);
            var bone = Of(Kind.Bone, colour);
            var tip = Of(Kind.Bone, colour * 0.6f);
            switch (this[Trait.Horns])
            {
                case 1:
                    Tops(1.6f, 7.8f, 1.4f, 3f, 9.6f, 2.8f, bone);
                    Tops(1.9f, 9.4f, 1.7f, 2.7f, 10.6f, 2.5f, tip);
                    break;
                case 2: // A ram
                    Tops(3.6f, 6.6f, -1.4f, 5.8f, 9f, 1f, bone);
                    Tops(4.4f, 5.6f, -4f, 6.6f, 8.4f, -1.2f, bone);
                    Tops(4.8f, 3.2f, -3.8f, 6.8f, 5.8f, -1.6f, bone);
                    Tops(5f, 2.8f, -1.8f, 6.8f, 4.6f, 0.6f, bone);
                    Tops(5.2f, 4f, 0.2f, 6.6f, 5.4f, 1.4f, tip);
                    break;
                case 3: // A goat
                    Tops(1.2f, 7.8f, -0.2f, 2.8f, 10.8f, 1.6f, bone);
                    Tops(1.3f, 10.2f, -2f, 2.7f, 12.6f, 0.2f, bone);
                    Tops(1.4f, 11.6f, -4.4f, 2.6f, 13.2f, -1.6f, bone);
                    Tops(1.6f, 11f, -5.8f, 2.4f, 12.4f, -4f, tip);
                    break;
                case 4:
                    Tops(1.8f, 7.8f, 2f, 3.4f, 9.4f, 3.6f, bone);
                    Tops(2.6f, 9.2f, 2.2f, 4f, 11f, 3.4f, bone);
                    Tops(2.6f, 10.8f, 2.4f, 3.4f, 12.4f, 3.2f, tip);
                    break;
                case 5: // A stag
                    Tops(1.6f, 7.8f, -0.6f, 2.6f, 12f, 0.4f, bone);
                    Tops(2.2f, 11.4f, -0.6f, 5.4f, 12.4f, 0.4f, bone);
                    Tops(4.8f, 11.6f, -0.6f, 5.8f, 16f, 0.4f, bone);
                    Tops(3.2f, 12.2f, -0.6f, 4f, 15f, 0.4f, bone);
                    Tops(5.6f, 13.2f, -0.6f, 7.4f, 14f, 0.4f, bone);
                    Tops(1.8f, 9.6f, 0.2f, 2.5f, 10.4f, 2.6f, bone);
                    Tops(7f, 13.8f, -0.5f, 7.7f, 15.6f, 0.3f, tip);
                    break;
                case 6: // A unicorn
                    for (int i = 0; i < 5; i++)
                    {
                        float half = 0.95f - i * 0.17f;
                        Top(-half, 6.4f + i * 1.3f, 3.6f + i * 0.9f - half, half, 8f + i * 1.3f, 4f + i * 0.9f + half, new Paint(i % 2 == 0 ? Kind.Bone : Kind.Metal, i % 2 == 0 ? Lit(colour) : colour));
                    }
                    break;
                case 7: // A bull
                    Tops(3.4f, 6.8f, 0f, 6.6f, 8.8f, 1.8f, bone);
                    Tops(6f, 7.4f, 0.2f, 7.8f, 10.2f, 1.7f, bone);
                    Tops(6.6f, 10f, 0.4f, 7.6f, 12f, 1.4f, tip);
                    break;
                case 8: // One is broken
                    Top(1.6f, 7.8f, 1f, 3.4f, 10.4f, 2.8f, bone);
                    Top(2.4f, 10.2f, 1.2f, 3.8f, 12.6f, 2.6f, bone);
                    Top(2.6f, 12.4f, 1.5f, 3.4f, 14.4f, 2.3f, tip);
                    Top(-3.4f, 7.8f, 1f, -1.6f, 9.4f, 2.8f, bone);
                    Top(-3f, 9.3f, 1.4f, -2.2f, 9.9f, 2.4f, tip);
                    break;
                case 9:
                    Tops(1.4f, 7.8f, -0.4f, 3f, 11f, 1.2f, Of(Kind.Gem, colour));
                    Tops(2.2f, 10.6f, -0.2f, 3.6f, 13.4f, 1f, Of(Kind.Gem, colour));
                    Tops(2.5f, 13.2f, 0f, 3.3f, 14.8f, 0.8f, Of(Kind.Glow, Lit(colour)));
                    break;
                case 10: // Twigs
                    Tops(1.6f, 7.8f, -0.4f, 2.4f, 12.6f, 0.4f, Of(Kind.Wood, Brown));
                    Tops(2.2f, 10f, -0.4f, 4.6f, 10.8f, 0.4f, Of(Kind.Wood, Brown));
                    Tops(4f, 10.6f, -0.4f, 4.8f, 13f, 0.4f, Of(Kind.Wood, Brown));
                    Tops(1f, 12.4f, -1f, 3f, 13.8f, 1f, Of(Kind.Fur, colour));
                    Tops(3.6f, 12.8f, -0.9f, 5.4f, 14.2f, 0.9f, Of(Kind.Fur, colour));
                    Tops(4.4f, 9.6f, -0.7f, 5.8f, 10.8f, 0.7f, Of(Kind.Fur, colour));
                    break;
                case 11: // Feelers
                    Tops(1.4f, 7.8f, 1.8f, 1.9f, 12f, 2.3f, Of(Kind.Plain, Dark));
                    Tops(1.5f, 11.6f, 2.2f, 2.1f, 12.2f, 3.8f, Of(Kind.Plain, Dark));
                    Tops(1f, 11.4f, 3.6f, 2.6f, 13f, 5.2f, Of(Kind.Glow, Lit(colour, 0.2f)));
                    break;
                case 12: // A snail
                    Tops(1.2f, 7.8f, 2f, 2.2f, 11.4f, 3f, Of(Kind.Skin, colour));
                    Tops(0.9f, 11.2f, 1.8f, 2.5f, 12.8f, 3.4f, Of(Kind.Skin, White), new Pic(Face.Front, "KK|KK", null, null, ('K', Dark, false)));
                    break;
                case 13: // A crown of them
                    for (int i = 0; i < 4; i++) Tops(0.5f + i * 1.1f, 7.8f, 3.2f - i * 1.9f, 1.4f + i * 1.1f, 11.6f - i * 0.5f, 4.1f - i * 1.9f, i % 2 == 0 ? bone : tip);
                    break;
                case 14: // Fire
                    Tops(1.4f, 7.8f, 0.4f, 3.2f, 10.2f, 2.2f, Of(Kind.Glow, colour));
                    Tops(2f, 10f, 0.7f, 3.4f, 12.4f, 1.9f, Of(Kind.Glow, Lit(colour, 0.25f)));
                    Tops(2.4f, 12.2f, 0.9f, 3.2f, 14f, 1.7f, Of(Kind.Glow, Lit(colour, 0.6f)));
                    break;
                case 15: // A rhinoceros
                    Top(-0.9f, 3.4f, 4f, 0.9f, 5.6f, 6f, bone);
                    Top(-0.6f, 4.8f, 5.4f, 0.6f, 7.6f, 6.8f, bone);
                    Top(-0.35f, 7.4f, 6f, 0.35f, 8.8f, 6.8f, tip);
                    break;
            }
        }

        void TailOn()
        {
            Rgb colour = Dye(Trait.TailColour);
            float z = -deep;
            void Bend(Kind kind, float a, float b, float c, Rgb? end = null)
            {
                Add(Part.Tail0, -a, 10.6f - a * 0.5f, z - 4.8f, a, 11.4f + a * 0.5f, z + 0.4f, Of(kind, colour));
                Add(Part.Tail1, -b, 10.4f - b, z - 8.9f, b, 10.4f + b, z - 4.2f, Of(kind, colour));
                Add(Part.Tail2, -c, 10.4f - c, z - 12.6f, c, 10.4f + c, z - 8.3f, Of(kind, end ?? colour));
            }
            switch (this[Trait.Tail])
            {
                case 1: Bend(Kind.Fur, 0.7f, 0.7f, 0.75f, colour * 0.5f); break;
                case 2: Bend(Kind.Fur, 1f, 1.9f, 1.6f, White); break;
                case 3:
                    Bend(Kind.Fur, 1.1f, 1.6f, 1.2f, colour * 0.6f);
                    break;
                case 4: // A dragon
                    Bend(Kind.Scale, 1.7f, 1.3f, 0.8f);
                    for (int i = 0; i < 3; i++) Add((Part)((int)Part.Tail0 + i), -0.35f, i == 0 ? 11.8f : 10.8f, z - 3.4f - i * 4.1f, 0.35f, 13.4f - i * 0.6f, z - 1.6f - i * 4.1f, Of(Kind.Bone, Lit(colour)));
                    Both(Part.Tail2, 0.3f, 10f, z - 12.6f, 1.8f, 10.8f, z - 11f, Of(Kind.Bone, Lit(colour)));
                    break;
                case 5: // An imp
                    Bend(Kind.Skin, 0.45f, 0.4f, 0.4f);
                    Both(Part.Tail2, 0f, 10f, z - 12.4f, 1.5f, 10.8f, z - 11f, Of(Kind.Skin, colour * 0.6f));
                    Add(Part.Tail2, -0.8f, 10f, z - 14f, 0.8f, 10.8f, z - 12.2f, Of(Kind.Skin, colour * 0.6f));
                    break;
                case 6: Bend(Kind.Scale, 1.5f, 1.1f, 0.6f, colour * 0.75f); break;
                case 7: Add(Part.Tail0, -1.4f, 10.2f, z - 2.6f, 1.4f, 13f, z + 0.2f, Of(Kind.Fur, colour)); break;
                case 8:
                    Add(Part.Tail0, -0.9f, 10.6f, z - 1.8f, 0.9f, 13.2f, z + 0.2f, Of(Kind.Fur, colour));
                    Add(Part.Tail0, -0.7f, 10.2f, z - 1.5f, 0.7f, 11.6f, z, Of(Kind.Fur, White));
                    break;
                case 9: // A peacock
                    for (int i = -3; i <= 3; i++)
                    {
                        float x = i * 2.6f, up = 23f - Math.Abs(i) * 2.2f;
                        for (int k = 0; k < 4; k++) Add(Part.Tail0, x * (0.25f + k * 0.25f) - 0.5f - k * 0.16f, 11.4f + (up - 11.4f) * k * 0.25f, z - 1.2f - k * 0.2f, x * (0.25f + k * 0.25f) + 0.5f + k * 0.16f, 11.8f + (up - 11.4f) * (k + 1) * 0.25f, z - 0.8f - k * 0.2f, Of(Kind.Fur, colour * (0.7f + 0.1f * k)));
                        Add(Part.Tail0, x - 0.9f, up - 1.4f, z - 2.1f, x + 0.9f, up + 0.4f, z - 1.5f, Of(Kind.Gem, Rgb.Hex("2a5ad0")));
                        Add(Part.Tail0, x - 0.4f, up - 0.9f, z - 2.3f, x + 0.4f, up - 0.1f, z - 1.4f, Of(Kind.Glow, Gold));
                    }
                    break;
                case 10: // A fish
                    Bend(Kind.Scale, 1.2f, 0.9f, 0.5f);
                    Both(Part.Tail2, 0.3f, 10.1f, z - 13.4f, 2f, 10.7f, z - 10.8f, Of(Kind.Scale, Lit(colour)));
                    Both(Part.Tail2, 1.6f, 10.1f, z - 14.6f, 3.2f, 10.7f, z - 12.4f, Of(Kind.Scale, Lit(colour)));
                    break;
                case 11: Bend(Kind.Skin, 0.5f, 0.4f, 0.25f); break;
                case 12: // A scorpion
                    Bend(Kind.Scale, 1.1f, 1f, 0.9f);
                    Add(Part.Tail2, -1.2f, 9.6f, z - 14f, 1.2f, 11.6f, z - 11.6f, Of(Kind.Scale, colour * 0.75f));
                    Add(Part.Tail2, -0.4f, 10.8f, z - 14.4f, 0.4f, 13.6f, z - 13.4f, Of(Kind.Bone, Dark));
                    break;
                case 13: // A machine
                    for (int i = 0; i < 6; i++) Add((Part)((int)Part.Tail0 + i / 2), -0.9f + i * 0.08f, 9.7f + (i < 2 ? 0.5f : 0f) + i * 0.08f, z - 1.9f - i * 2.1f, 0.9f - i * 0.08f, 11.3f + (i < 2 ? 0.5f : 0f) - i * 0.08f, z - i * 2.1f, Of(Kind.Metal, i % 2 == 0 ? colour : colour * 0.65f));
                    Add(Part.Tail2, -0.6f, 9.8f, z - 14f, 0.6f, 11f, z - 12.4f, Of(Kind.Glow, Ice));
                    break;
                case 14: // With a flame at its end
                    Bend(Kind.Skin, 1f, 0.8f, 0.6f);
                    Add(Part.Tail2, -1.2f, 10f, z - 14.4f, 1.2f, 12.4f, z - 12f, Of(Kind.Glow, Fire));
                    Add(Part.Tail2, -0.7f, 12.2f, z - 13.9f, 0.7f, 14.2f, z - 12.5f, Of(Kind.Glow, Rgb.Hex("ffe48a")));
                    break;
                case 15: // A lion
                    Bend(Kind.Fur, 0.55f, 0.5f, 0.5f);
                    Add(Part.Tail2, -1.2f, 9.2f, z - 14.2f, 1.2f, 11.6f, z - 11.6f, Of(Kind.Fur, colour * 0.5f));
                    break;
                case 16: // Three of a fox
                    foreach (float x in new[] { -2.6f, 0f, 2.6f })
                    {
                        float up = x == 0f ? 1.4f : 0f;
                        Add(Part.Tail0, x * 0.5f - 0.8f, 10.4f + up * 0.5f, z - 4.8f, x * 0.5f + 0.8f, 12f + up * 0.5f, z + 0.3f, Of(Kind.Fur, colour));
                        Add(Part.Tail1, x - 1.4f, 9.4f + up, z - 9f, x + 1.4f, 12f + up, z - 4.2f, Of(Kind.Fur, colour));
                        Add(Part.Tail2, x * 1.3f - 1.1f, 9.6f + up, z - 12.6f, x * 1.3f + 1.1f, 11.8f + up, z - 8.4f, Of(Kind.Fur, White));
                    }
                    break;
                case 17: // A horse
                    Add(Part.Tail0, -0.9f, 9.6f, z - 2.2f, 0.9f, 12.4f, z + 0.3f, Of(Kind.Hair, colour));
                    Add(Part.Tail0, -1.2f, 4f, z - 3f, 1.2f, 10.6f, z - 0.8f, Of(Kind.Hair, colour));
                    Add(Part.Tail0, -0.8f, 1.8f, z - 2.6f, 0.8f, 4.4f, z - 1.2f, Of(Kind.Hair, colour));
                    break;
                case 18: // A ribbon with a bow
                    Both(Part.Tail0, 0.4f, 10.4f, z - 1.4f, 3.4f, 13.4f, z - 0.4f, Of(Kind.Cloth, colour));
                    Add(Part.Tail0, -0.8f, 11f, z - 1.7f, 0.8f, 12.8f, z - 0.2f, Of(Kind.Cloth, colour * 0.75f));
                    Both(Part.Tail0, 0.2f, 5f, z - 1.2f, 1.6f, 11.4f, z - 0.6f, Of(Kind.Cloth, colour));
                    break;
            }
        }

        void WingsOn()
        {
            Rgb colour = Dye(Trait.WingsColour);
            float z = -deep - 0.8f;
            // They are cut lying in one plane; the game spreads and folds them.
            void W(float x0, float y0, float x1, float y1, Paint paint, float thick = 0.35f, float more = 0f) => Both(Part.WingR, x0, y0, z - thick - more, x1, y1, z + thick - more, paint);
            void Feathers(Rgb one, Rgb two, float size)
            {
                W(1f, 17f, 1f + 9f * size, 18.8f, Of(Kind.Fur, one), 0.6f);
                for (int i = 0; i < 6; i++)
                {
                    float x = 1.2f + i * 1.55f * size, low = 17.4f - (4.4f + i * 1.5f) * size;
                    W(x, low, x + 1.6f * size, 17.6f, Of(Kind.Fur, i % 2 == 0 ? one : two), 0.3f, i * 0.05f);
                    W(x + 0.2f, low - 1.2f * size, x + 1.3f * size, low + 0.4f, Of(Kind.Fur, two), 0.25f, i * 0.05f);
                }
            }
            void Skins(Paint arm, Paint skin, float size, bool claws)
            {
                W(1f, 17f, 5f * size, 18.4f, arm, 0.5f);
                W(4.4f * size, 17.6f, 9.6f * size, 19.4f, arm, 0.5f);
                for (int i = 0; i < 4; i++)
                {
                    float x = 1.4f + i * 2.3f * size;
                    W(x, 17.6f - (6f + i * 1.2f - i * i * 0.3f) * size, x + 2f * size, 18f, skin, 0.15f);
                    W(x + 1.8f * size, 17.6f - (7.4f + i * 1.2f - i * i * 0.3f) * size, x + 2.3f * size, 18f, arm, 0.3f);
                }
                if (claws) W(9.2f * size, 19f, 10.2f * size, 21f, Of(Kind.Bone, Bone), 0.4f);
            }
            void Panes(string rows, float unit, float left, float top, Paint rim, Paint pane)
            {
                string[] lines = rows.Split('|');
                for (int y = 0; y < lines.Length; y++)
                    for (int x = 0; x < lines[y].Length; x++)
                    {
                        if (lines[y][x] == '.') continue;
                        int to = x;
                        while (to + 1 < lines[y].Length && lines[y][to + 1] == lines[y][x]) to++;
                        W(left + x * unit, top - (y + 1) * unit, left + (to + 1) * unit, top - y * unit, lines[y][x] == '#' ? rim : pane, lines[y][x] == '#' ? 0.25f : 0.15f);
                        x = to;
                    }
            }
            switch (this[Trait.Wings])
            {
                case 1: Feathers(Lit(colour, 0.5f), Lit(colour, 0.75f), 1f); break;
                case 2: Skins(Of(Kind.Fur, colour * 0.6f), Of(Kind.Leather, colour), 0.85f, false); break;
                case 3: Skins(Of(Kind.Scale, colour), Of(Kind.Leather, Lit(colour, 0.25f)), 1.2f, true); break;
                case 4:
                    Panes("...#####.|..#ooooo#|.#oowwoo#|#oowwwoo#|#ooowwoo#|.#oooooo#|..######.|..#ooo#..|.#oowoo#.|.#ooooo#.|..#ooo#..|...###...", 1.05f, 0.8f, 23f, Of(Kind.Plain, Dark), Of(Kind.Gem, colour));
                    break;
                case 5:
                    Panes("..oooo|.ooooo|oooooo|ooooo.|.ooo..|.oooo.|..ooo.", 1.05f, 0.8f, 21f, Of(Kind.Plain, White), Of(Kind.Glow, Lit(colour, 0.45f)));
                    break;
                case 6:
                    Panes("########oo|oooooooooo|.oooooooo.|..........|#######oo.|.oooooooo.|..oooooo..", 1f, 0.8f, 20.4f, Of(Kind.Plain, Dark), Of(Kind.Gem, Lit(colour, 0.3f)));
                    break;
                case 7: Feathers(colour * 0.35f, colour * 0.22f, 1.05f); break;
                case 8: // A machine
                    W(1f, 17f, 9.4f, 18.2f, Of(Kind.Metal, Gold), 0.6f);
                    for (int i = 0; i < 5; i++)
                    {
                        W(1.6f + i * 1.65f, 10f - i * 0.8f, 2.9f + i * 1.65f, 17.4f, Of(Kind.Metal, i % 2 == 0 ? colour : colour * 0.75f), 0.3f);
                        W(1.9f + i * 1.65f, 9f - i * 0.8f, 2.6f + i * 1.65f, 10.2f - i * 0.8f, Of(Kind.Metal, Steel), 0.25f);
                    }
                    W(0.9f, 16.2f, 2.8f, 19f, Of(Kind.Metal, Brown), 0.9f);
                    W(1.4f, 17f, 2.3f, 18.2f, Of(Kind.Glow, Ice), 1.1f);
                    break;
                case 9: // Leaves
                    foreach (var (x, y, w, h) in new[] { (1f, 14f, 3.4f, 4f), (3.6f, 15.4f, 3.6f, 4.4f), (6.6f, 17f, 3.4f, 4.4f), (3f, 11.6f, 3.4f, 3.8f), (6f, 13f, 3f, 3.8f) })
                    {
                        W(x, y, x + w, y + h, Of(Kind.Fur, colour), 0.25f, (x + y) % 2f * 0.3f);
                        W(x + w * 0.4f, y + 0.4f, x + w * 0.55f, y + h - 0.4f, Of(Kind.Plain, Lit(colour)), 0.4f, (x + y) % 2f * 0.3f);
                    }
                    break;
                case 10: // Ice
                    for (int i = 0; i < 6; i++)
                    {
                        float x = 1f + i * 1.7f;
                        W(x, 16.6f - i * 0.6f - (i & 1) * 2.4f, x + 1.3f, 18.4f + i * 0.8f, Of(Kind.Gem, i % 2 == 0 ? colour : Lit(colour)), 0.45f);
                        W(x + 0.3f, 15.2f - i * 0.6f - (i & 1) * 2.4f, x + 1f, 16.8f - i * 0.6f - (i & 1) * 2.4f, Of(Kind.Glow, Lit(colour, 0.6f)), 0.3f);
                    }
                    break;
                case 11: // Fire
                    for (int i = 0; i < 6; i++)
                    {
                        float x = 1f + i * 1.6f, low = 13f - i * 0.4f - (i * 5 & 3);
                        W(x, low, x + 1.7f, 18.4f + i * 0.5f, Of(Kind.Glow, colour), 0.4f);
                        W(x + 0.4f, low - 1.6f, x + 1.2f, low + 0.2f, Of(Kind.Glow, Lit(colour, 0.5f)), 0.3f);
                        W(x + 0.3f, 18.2f + i * 0.5f, x + 1.3f, 19.6f + i * 0.5f + (i * 3 & 3) * 0.4f, Of(Kind.Glow, Lit(colour, 0.5f)), 0.3f);
                    }
                    break;
                case 12: // Bones
                    W(1f, 17f, 5.4f, 18f, Of(Kind.Bone, Lit(colour)), 0.45f);
                    W(5f, 17.4f, 10f, 18.4f, Of(Kind.Bone, Lit(colour)), 0.45f);
                    for (int i = 0; i < 4; i++) W(2.6f + i * 2.2f, 10f + (i == 0 ? 2f : 0f), 3.2f + i * 2.2f, 17.6f, Of(Kind.Bone, Lit(colour)), 0.3f);
                    break;
                case 13: Feathers(Lit(colour, 0.5f), Lit(colour, 0.75f), 0.42f); break;
                case 14: // Paper
                    W(0.8f, 12f, 8.6f, 19f, new Paint(Kind.Plain, Lit(colour, 0.7f), 4, Lit(colour, 0.6f)), 0.2f);
                    W(0.6f, 18.7f, 8.9f, 19.3f, Of(Kind.Wood, Brown), 0.4f);
                    W(4.4f, 11.6f, 5f, 19.2f, Of(Kind.Wood, Brown), 0.35f);
                    break;
            }
        }

        /// <summary>What floats over the head. The game turns and rocks it.</summary>
        void AboveOn()
        {
            Rgb colour = Dye(Trait.AboveColour);
            float up = Nape + 12.5f;
            var glow = Of(Kind.Glow, Lit(colour, 0.2f));
            void A(float x0, float y0, float z0, float x1, float y1, float z1, Paint paint, params Pic[] pics) => Add(Part.Above, x0, up + y0, z0, x1, up + y1, z1, paint, pics);
            void Ring(int count, float radius, Action<float, float, int> each)
            {
                for (int i = 0; i < count; i++) each((float)Math.Sin(i * 2f * Math.PI / count) * radius, (float)Math.Cos(i * 2f * Math.PI / count) * radius, i);
            }
            void Flat(string rows, float unit, float thick, Paint paint)
            {
                string[] lines = rows.Split('|');
                for (int y = 0; y < lines.Length; y++)
                    for (int x = 0; x < lines[y].Length; x++)
                    {
                        if (lines[y][x] != '#') continue;
                        int to = x;
                        while (to + 1 < lines[y].Length && lines[y][to + 1] == '#') to++;
                        A((x - lines[y].Length / 2f) * unit, (lines.Length - 1 - y) * unit, -thick, (to + 1 - lines[y].Length / 2f) * unit, (lines.Length - y) * unit, thick, paint);
                        x = to;
                    }
            }
            switch (this[Trait.Above])
            {
                case 1:
                case 2:
                {
                    var ring = this[Trait.Above] == 1 ? glow : new Paint(Kind.Lava, colour * 0.4f);
                    A(-3.6f, 0f, 2.8f, 3.6f, 0.8f, 3.8f, ring);
                    A(-3.6f, 0f, -3.8f, 3.6f, 0.8f, -2.8f, ring);
                    A(2.8f, 0f, -3f, 3.8f, 0.8f, 3f, ring);
                    A(-3.8f, 0f, -3f, -2.8f, 0.8f, 3f, ring);
                    break;
                }
                case 3: Ring(5, 5f, (x, z, i) => { A(x - 0.4f, -0.8f, z - 0.4f, x + 0.4f, 0.8f, z + 0.4f, glow); A(x - 0.8f, -0.4f, z - 0.4f, x + 0.8f, 0.4f, z + 0.4f, glow); A(x - 0.4f, -0.4f, z - 0.8f, x + 0.4f, 0.4f, z + 0.8f, glow); }); break;
                case 4: Ring(3, 4.6f, (x, z, i) => { A(x - 1f, 0.2f, z - 0.4f, x + 1f, 1.1f, z + 0.4f, glow); A(x - 0.6f, -0.5f, z - 0.4f, x + 0.6f, 0.4f, z + 0.4f, glow); A(x - 0.25f, -1f, z - 0.4f, x + 0.25f, -0.3f, z + 0.4f, glow); A(x - 0.9f, 0.9f, z - 0.4f, x - 0.2f, 1.5f, z + 0.4f, glow); A(x + 0.2f, 0.9f, z - 0.4f, x + 0.9f, 1.5f, z + 0.4f, glow); }); break;
                case 5: // A small cloud that rains
                {
                    var puff = Of(Kind.Fur, Rgb.Mix(Rgb.Hex("8a90a0"), colour, 0.2f));
                    A(-3.8f, 0.4f, -2.4f, 3.8f, 2.6f, 2.4f, puff);
                    A(-2.4f, 2.2f, -1.8f, 1.6f, 4f, 1.6f, puff);
                    A(0.6f, 2.2f, -1.4f, 3f, 3.4f, 2f, puff);
                    foreach (var (x, y, z) in new[] { (-2.8f, -1.6f, 0.6f), (-0.8f, -2.4f, -1.2f), (1.2f, -1.2f, 1.2f), (2.6f, -2.2f, -0.6f), (0.2f, -0.6f, 0.2f) }) A(x, y, z, x + 0.35f, y + 1.1f, z + 0.35f, Of(Kind.Glow, Rgb.Hex("70b0f0")));
                    break;
                }
                case 6:
                    A(-1.6f, -1.6f, -1.6f, 1.6f, 1.6f, 1.6f, glow);
                    Ring(8, 3f, (x, z, i) => A(x - 0.35f, z - 0.35f, -0.35f, x + 0.35f, z + 0.35f, 0.35f, glow));
                    break;
                case 7: Flat("###|###|###|.#.|.#.|...|.#.|.#.", 0.85f, 0.6f, glow); break;
                case 8: Flat(".###.|##.##|...##|..##.|..##.|.....|..##.|..##.", 0.85f, 0.6f, glow); break;
                case 9:
                    A(-1.2f, 0f, -1.2f, 1.2f, 3.4f, 1.2f, Of(Kind.Gem, colour));
                    A(-0.7f, 3.2f, -0.7f, 0.7f, 4.8f, 0.7f, Of(Kind.Gem, colour));
                    A(-0.7f, -1.4f, -0.7f, 0.7f, 0.2f, 0.7f, Of(Kind.Gem, colour));
                    A(-0.4f, 0.4f, -1.4f, 0.4f, 2.8f, 1.4f, glow);
                    break;
                case 10: Ring(3, 4.6f, (x, z, i) => { A(x - 0.8f, -1f, z - 0.4f, x + 0.2f, 0f, z + 0.4f, glow); A(x - 0.1f, -0.6f, z - 0.2f, x + 0.2f, 2f, z + 0.2f, glow); A(x - 0.1f, 1.4f, z - 0.2f, x + 1.2f, 2f, z + 0.2f, glow); }); break;
                case 11: // A crown for when the head is taken
                    A(-2.6f, 0f, 2f, 2.6f, 1.2f, 2.6f, Of(Kind.Metal, colour));
                    A(-2.6f, 0f, -2.6f, 2.6f, 1.2f, -2f, Of(Kind.Metal, colour));
                    A(2f, 0f, -2.6f, 2.6f, 1.2f, 2.6f, Of(Kind.Metal, colour));
                    A(-2.6f, 0f, -2.6f, -2f, 1.2f, 2.6f, Of(Kind.Metal, colour));
                    foreach (float x in new[] { -2.6f, -0.4f, 1.8f })
                    foreach (float z in new[] { -2.6f, 2f }) A(x, 1f, z, x + 0.8f, 2.6f, z + 0.6f, Of(Kind.Metal, colour));
                    A(-0.4f, 0.2f, 2.4f, 0.4f, 1f, 2.9f, Of(Kind.Glow, Red));
                    break;
                case 12: Ring(3, 5f, (x, z, i) => { A(x - 1.2f, -1.4f, z - 0.5f, x + 1.2f, 1.6f, z + 0.5f, Of(Kind.Leather, Rgb.Hue(i * 0.33f, 0.5f, 0.6f))); A(x - 1f, -1.2f, z - 0.35f, x + 1.35f, 1.4f, z + 0.35f, Of(Kind.Plain, White)); }); break;
                case 13: Ring(3, 5f, (x, z, i) => A(x - 1.1f, -1f, z - 1.1f, x + 1.1f, 1.2f, z + 1.1f, Of(Kind.Bone, Rgb.Mix(Bone, colour, 0.2f)), new Pic(Face.Front, "....|K..K|K..K|.KK.", null, null, ('K', Dark, false)), new Pic(Face.Back, "....|K..K|K..K|.KK.", null, null, ('K', Dark, false)))); break;
                case 14: Ring(4, 5f, (x, z, i) => { A(x - 0.7f, -0.7f + i % 2, z - 0.7f, x + 0.7f, 0.7f + i % 2, z + 0.7f, glow); A(x - 0.35f, 0.6f + i % 2, z - 0.35f, x + 0.35f, 1.6f + i % 2, z + 0.35f, Of(Kind.Glow, Lit(colour, 0.7f))); }); break;
                case 15: Ring(3, 5f, (x, z, i) => { A(x - 0.4f, -0.7f, z - 1.4f, x + 0.4f, 0.7f, z + 0.9f, Of(Kind.Scale, colour)); A(x - 0.2f, -0.9f, z + 0.7f, x + 0.2f, 0.9f, z + 1.8f, Of(Kind.Scale, Lit(colour))); }); break;
                case 16: // An eye that sees all
                    A(-1.8f, -1.8f, -1.8f, 1.8f, 1.8f, 1.8f, Of(Kind.Skin, White), new Pic(Face.Front, ".IIII.|IIKKII|IIKKII|.IIII.", null, null, ('I', colour, true), ('K', Dark, false)));
                    Ring(4, 2.4f, (x, z, i) => A(x - 0.3f, z - 0.3f, -2.4f, x + 0.3f, z + 0.3f, -0.6f, Of(Kind.Skin, colour * 0.7f)));
                    break;
                case 17: Flat("..###|.##..|##...|##...|##...|.##..|..###", 0.7f, 0.5f, glow); break;
                case 18: Flat("...##|..##.|.##..|#####|..##.|.##..|##...", 0.75f, 0.5f, glow); break;
                case 19: // An island, with a tree
                    A(-2.6f, 0f, -2.2f, 2.6f, 1f, 2.2f, Of(Kind.Fur, Leaf));
                    A(-2.4f, -1f, -2f, 2.4f, 0.2f, 2f, Of(Kind.Rock, Rgb.Hex("7a5636")));
                    A(-1.4f, -2f, -1.2f, 1.6f, -0.8f, 1f, Of(Kind.Rock, Rgb.Hex("6a6a70")));
                    A(0.4f, 0.8f, -0.4f, 1.1f, 3f, 0.3f, Of(Kind.Wood, Brown));
                    A(-0.6f, 2.6f, -1.4f, 2.1f, 4.6f, 1.3f, Of(Kind.Fur, colour));
                    A(-1.8f, 0.9f, 0.6f, -0.8f, 1.9f, 1.6f, Of(Kind.Rock, Rgb.Hex("8a8a92")));
                    break;
            }
        }

        /// <summary>On the left shoulder.</summary>
        void PetOn()
        {
            Rgb colour = Dye(Trait.PetColour);
            float at = -armAt - 0.7f, up = 20.4f;
            var fur = Of(Kind.Fur, colour);
            var dark = Of(Kind.Fur, colour * 0.7f);
            var light = Of(Kind.Fur, Lit(colour, 0.5f));
            void S(float x0, float y0, float z0, float x1, float y1, float z1, Paint paint, params Pic[] pics) => Add(Part.Pet, at + x0, up + y0, z0, at + x1, up + y1, z1, paint, pics);
            void SS(float x0, float y0, float z0, float x1, float y1, float z1, Paint paint, params Pic[] pics)
            {
                S(x0, y0, z0, x1, y1, z1, paint, pics);
                S(-x1, y0, z0, -x0, y1, z1, paint, pics);
            }
            Pic Eyes(string rows, int? top = 1) => new Pic(Face.Front, rows, null, top, ('K', Dark, false), ('W', White, false), ('Y', Rgb.Hex("ffd040"), false), ('p', Rose, false), ('R', Rgb.Hex("ff4030"), true));
            switch (this[Trait.Pet])
            {
                case 1: // An owl
                    S(-1.5f, 0f, -1.3f, 1.5f, 4.2f, 1.3f, fur);
                    S(-1.7f, 3.4f, -1.4f, 1.7f, 6.2f, 1.6f, fur, Eyes("YYYYYY|YKYYKY|YYYYYY"));
                    S(-0.3f, 3.8f, 1.4f, 0.3f, 4.6f, 2.1f, Of(Kind.Bone, Gold));
                    SS(1f, 6f, -0.3f, 1.8f, 7.2f, 0.5f, dark);
                    SS(1.4f, 0.4f, -1.4f, 2f, 3.8f, 0.8f, dark);
                    S(-0.9f, 0.4f, 1.1f, 0.9f, 3f, 1.6f, light);
                    break;
                case 2: // A raven
                case 3: // A parrot
                {
                    bool parrot = this[Trait.Pet] == 3;
                    S(-1.2f, 0.2f, -1.6f, 1.2f, 3.8f, 1.2f, fur);
                    S(-1.2f, 3.2f, -0.6f, 1.2f, 5.6f, 1.8f, fur, Eyes("....|K..K"));
                    SS(1.1f, 3.9f, 0.2f, 1.3f, 4.6f, 0.9f, Of(Kind.Plain, Dark));
                    S(-0.5f, 3.8f, 1.6f, 0.5f, 4.8f, parrot ? 2.8f : 3.6f, Of(Kind.Bone, parrot ? Gold : Dark));
                    if (parrot) S(-0.4f, 3.2f, 2.2f, 0.4f, 4f, 2.8f, Of(Kind.Bone, Gold));
                    SS(1.1f, 0.4f, -2.6f, 1.7f, 3.4f, 0.8f, parrot ? Of(Kind.Fur, Rgb.Hex("3a7ad0")) : dark);
                    S(-0.8f, -1.8f, -3.2f, 0.8f, 1.2f, -1.4f, parrot ? Of(Kind.Fur, Rgb.Hex("f0c030")) : dark);
                    break;
                }
                case 4: // A rat
                    S(-1.3f, 0f, -2.2f, 1.3f, 2.4f, 1.4f, fur);
                    S(-1f, 0.8f, 1.2f, 1f, 2.8f, 3.4f, fur, Eyes("K..K|.pp."));
                    SS(0.6f, 2.6f, 1.2f, 1.7f, 3.9f, 1.7f, Of(Kind.Skin, Rose));
                    S(-0.2f, 0.4f, -5.4f, 0.2f, 0.8f, -2f, Of(Kind.Skin, Rose));
                    break;
                case 5: // A cat
                case 6: // A fox
                {
                    bool fox = this[Trait.Pet] == 6;
                    S(-1.4f, 0f, -2.6f, 1.4f, 2.8f, 1.4f, fur);
                    S(-1.6f, 1.8f, 0.8f, 1.6f, 4.8f, 3.4f, fur, Eyes("Y....Y|K....K|..pp.."));
                    SS(0.5f, 4.6f, 1.4f, 1.6f, fox ? 6.6f : 6f, 2.2f, fur);
                    if (fox) S(-0.8f, 1.8f, 3.2f, 0.8f, 3f, 4.8f, light, new Pic(Face.Front, "K", null, 0, ('K', Dark, false)));
                    S(-0.6f - (fox ? 0.5f : 0f), 0.6f, -6f, 0.6f + (fox ? 0.5f : 0f), 1.8f + (fox ? 0.8f : 0f), -2.4f, fox ? fur : dark);
                    S(-0.6f - (fox ? 0.4f : 0f), 0.8f, -7.4f, 0.6f + (fox ? 0.4f : 0f), 1.8f + (fox ? 0.6f : 0f), -5.8f, light);
                    break;
                }
                case 7: // A small dragon
                {
                    var scale = Of(Kind.Scale, colour);
                    S(-1.3f, 0f, -2f, 1.3f, 2.8f, 1.2f, scale);
                    S(-0.8f, 2.4f, 0.2f, 0.8f, 4.4f, 1.6f, scale);
                    S(-1.1f, 3.8f, 0.4f, 1.1f, 5.8f, 3.2f, scale, Eyes("Y..Y", 0));
                    SS(0.5f, 5.6f, 0f, 1f, 7f, 0.6f, Of(Kind.Bone, Bone));
                    SS(1.2f, 2f, -1.6f, 3.6f, 2.5f, 0.4f, Of(Kind.Leather, Lit(colour)));
                    SS(3.2f, 2.2f, -1.4f, 5f, 2.7f, -0.2f, Of(Kind.Leather, Lit(colour)));
                    S(-0.6f, 0.2f, -5f, 0.6f, 1.2f, -1.8f, scale);
                    S(-0.3f, 0.4f, -7f, 0.3f, 1f, -4.8f, scale);
                    break;
                }
                case 8: // Jelly
                    S(-1.8f, 0f, -1.8f, 1.8f, 2.6f, 1.8f, Of(Kind.Gem, colour), Eyes("K...K|K...K|.KKK."));
                    S(-1.3f, 2.4f, -1.3f, 1.3f, 3.4f, 1.3f, Of(Kind.Gem, Lit(colour, 0.2f)));
                    break;
                case 9: // A gnome
                    S(-1.2f, 0f, -0.9f, 1.2f, 2.4f, 0.9f, Of(Kind.Cloth, colour));
                    S(-1.2f, 2.2f, -1f, 1.2f, 4.2f, 1.1f, Of(Kind.Skin, Rgb.Hex("dfa479")), Eyes("K..K|.pp."));
                    S(-1.2f, 1.4f, 0.8f, 1.2f, 2.8f, 1.5f, Of(Kind.Hair, White));
                    S(-1.4f, 4f, -1.2f, 1.4f, 5f, 1.3f, Of(Kind.Cloth, Red));
                    S(-0.8f, 4.8f, -0.8f, 0.8f, 6.6f, 0.8f, Of(Kind.Cloth, Red));
                    S(-0.4f, 6.4f, -0.4f, 0.4f, 7.6f, 0.4f, Of(Kind.Cloth, Red));
                    break;
                case 10: // A spider
                    S(-1.5f, 0.8f, -2.6f, 1.5f, 3.2f, 0.2f, fur);
                    S(-1.1f, 0.8f, 0f, 1.1f, 2.6f, 1.8f, dark, Eyes("RR.RR|.R.R."));
                    foreach (float z in new[] { -1.8f, -0.7f, 0.4f, 1.3f })
                    {
                        SS(1f, 1.8f, z, 2.8f, 2.2f, z + 0.4f, dark);
                        SS(2.5f, 0f, z, 2.9f, 2.2f, z + 0.4f, dark);
                    }
                    break;
                case 11: // A crab
                {
                    var shell = Of(Kind.Scale, colour);
                    S(-2f, 0.6f, -1.3f, 2f, 2.2f, 1.3f, shell);
                    SS(0.5f, 2f, 0.6f, 0.9f, 3.4f, 1f, shell);
                    SS(0.4f, 3.2f, 0.5f, 1f, 3.9f, 1.1f, Of(Kind.Plain, Dark));
                    SS(1.8f, 1f, 0.8f, 3.2f, 2.8f, 2.6f, shell);
                    foreach (float z in new[] { -1f, -0.1f, 0.7f }) SS(1.8f, 0f, z, 2.6f, 1f, z + 0.4f, shell.Darker());
                    break;
                }
                case 12: // A mushroom with a face
                    S(-0.9f, 0f, -0.9f, 0.9f, 2.6f, 0.9f, Of(Kind.Skin, Rgb.Hex("ece0c8")), Eyes("K..K|.KK."));
                    S(-2f, 2.4f, -2f, 2f, 3.8f, 2f, new Paint(Kind.Skin, colour, 6, White));
                    S(-1.3f, 3.6f, -1.3f, 1.3f, 4.8f, 1.3f, new Paint(Kind.Skin, colour, 6, White));
                    break;
                case 13: // A bat
                    S(-1f, 0.6f, -0.9f, 1f, 3f, 0.9f, fur);
                    S(-1.2f, 2.4f, -0.9f, 1.2f, 4.4f, 1.2f, fur, Eyes("R..R|.WW."));
                    SS(0.5f, 4.2f, -0.2f, 1.4f, 6f, 0.4f, dark);
                    SS(0.9f, 1.4f, -0.3f, 3f, 3.2f, 0.1f, Of(Kind.Leather, colour * 0.7f));
                    SS(2.8f, 0.8f, -0.3f, 4.6f, 3.4f, 0.1f, Of(Kind.Leather, colour * 0.7f));
                    break;
                case 14: // A turtle
                    S(-2f, 0.5f, -2.2f, 2f, 2f, 1.8f, Of(Kind.Scale, colour));
                    S(-1.4f, 1.8f, -1.6f, 1.4f, 3f, 1.2f, new Paint(Kind.Scale, colour, 7, colour * 0.7f));
                    S(-0.8f, 0.8f, 1.6f, 0.8f, 2.2f, 3.4f, Of(Kind.Skin, Lit(colour)), Eyes("K.K", 0));
                    SS(1.5f, 0f, 0.6f, 2.5f, 0.9f, 1.8f, Of(Kind.Skin, Lit(colour)));
                    SS(1.5f, 0f, -2f, 2.5f, 0.9f, -0.8f, Of(Kind.Skin, Lit(colour)));
                    break;
                case 15: // A chick
                    S(-1.3f, 0.4f, -1.4f, 1.3f, 2.8f, 1.2f, fur);
                    S(-1f, 2.6f, -0.6f, 1f, 4.4f, 1.4f, fur, Eyes("K..K"));
                    S(-0.4f, 2.9f, 1.2f, 0.4f, 3.5f, 2.1f, Of(Kind.Bone, Rgb.Hex("e88a30")));
                    SS(0.3f, 0f, -0.2f, 0.7f, 0.6f, 0.6f, Of(Kind.Bone, Rgb.Hex("e88a30")));
                    S(-0.3f, 4.2f, -0.2f, 0.3f, 5.2f, 0.4f, fur);
                    break;
                case 16: // An ember
                    S(-1.4f, 0.8f, -1.4f, 1.4f, 3.4f, 1.4f, Of(Kind.Lava, colour * 0.45f), Eyes("RR.RR", 2));
                    S(-0.9f, 3.2f, -0.9f, 0.9f, 4.6f, 0.9f, Of(Kind.Glow, colour));
                    S(-0.5f, 4.4f, -0.5f, 0.5f, 5.8f, 0.5f, Of(Kind.Glow, Lit(colour, 0.5f)));
                    break;
                case 17: // A ghost
                    S(-1.5f, 1.6f, -1.3f, 1.5f, 5.4f, 1.3f, Of(Kind.Glow, Lit(colour, 0.7f)), Eyes("K..K|K..K|.KK.", 2));
                    foreach (float x in new[] { -1.4f, -0.4f, 0.6f }) S(x, 0.6f + Math.Abs(x + 0.1f) * 0.5f, -1f, x + 0.8f, 1.8f, 1f, Of(Kind.Glow, Lit(colour, 0.7f)));
                    break;
                case 18: // A stone. It is faithful
                    S(-1.7f, 0f, -1.4f, 1.7f, 2.4f, 1.4f, Of(Kind.Rock, colour), Eyes("WK.WK", 1));
                    S(-1f, 2.2f, -1f, 1.2f, 3f, 0.8f, Of(Kind.Rock, colour));
                    break;
                case 19: // A golem of a hand's height
                {
                    var stone = Of(Kind.Rock, colour);
                    SS(0.2f, 0f, -0.6f, 1.2f, 1.4f, 0.6f, stone);
                    S(-1.5f, 1.2f, -0.9f, 1.5f, 3.6f, 0.9f, stone, Eyes("..RR..", 2));
                    S(-1f, 3.4f, -0.8f, 1f, 5f, 0.9f, stone, new Pic(Face.Front, "y..y", null, 1, ('y', Lit(Dye(Trait.PetColour)), true)));
                    SS(1.5f, 0.6f, -0.6f, 2.4f, 3.4f, 0.7f, stone);
                    break;
                }
                case 20: // A snake around the neck
                {
                    var scale = new Paint(Kind.Scale, colour, 7, colour * 0.6f);
                    S(-1.2f, 0f, -2.8f, 1f, 1.4f, 2.6f, scale);
                    Add(Part.Pet, at, up, -3.4f, -at, up + 1.3f, -2.2f, scale);
                    Add(Part.Pet, -at - 1.2f, up, -3f, -at + 0.4f, up + 1.2f, 1.6f, scale);
                    S(-0.7f, 0.6f, 1.6f, 0.7f, 3.6f, 2.8f, scale);
                    S(-1f, 3.2f, 1.4f, 1f, 4.8f, 4f, scale, Eyes("Y..Y", 0));
                    S(-0.15f, 3.4f, 3.8f, 0.15f, 3.6f, 5.4f, Of(Kind.Plain, Red));
                    break;
                }
            }
        }
    }
}
