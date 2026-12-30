using System;

namespace Glubina.Core
{
    public sealed partial class Tailor
    {
        /// <summary>A layer of a hat, the same to all sides.</summary>
        void Tier(float half, float low, float high, Paint paint, float back = 0f, params Pic[] pics) => Top(-half, low, -half - back, half, high, half - back, paint, pics);

        void HatOn()
        {
            Rgb colour = Dye(Trait.HatColour), other = Dye(Trait.HatSecond);
            var felt = Of(Kind.Cloth, colour);
            var band = Of(Kind.Cloth, other);
            var hide = Of(Kind.Leather, colour);
            var plate = Of(Kind.Metal, colour);
            var trim = Of(Kind.Metal, other);
            void Lamp()
            {
                Top(-1.3f, 7.8f, 4.2f, 1.3f, 10.2f, 5.6f, Of(Kind.Metal, Rgb.Hex("5a4a34")));
                Top(-0.8f, 8.3f, 5.4f, 0.8f, 9.7f, 6f, Of(Kind.Glow, Rgb.Hex("ffe08a")));
            }
            // Over the whole head, open in front.
            void Hood(Paint paint, float low, float more, float brow)
            {
                Top(-4f - more, low, -4f - more, 4f + more, 8f + more, -2.4f, paint);
                Tops(3.2f, low, -3f, 4f + more, 8f + more, 4f, paint);
                Top(-4f - more, brow, -4f, 4f + more, 8.2f + more, 4f + more, paint);
            }
            switch (this[Trait.Hat])
            {
                case 0: return;
                case 1: // A miner's helmet with a lamp
                    Tier(4.7f, 7f, 9.4f, plate);
                    Tier(3.7f, 9.2f, 10.6f, plate);
                    Top(-5.1f, 6.7f, -5f, 5.1f, 7.5f, 5.9f, trim);
                    Lamp();
                    break;
                case 2: // One that has seen much
                    Tier(4.7f, 7f, 9.6f, new Paint(Kind.Leather, colour, 12, other));
                    Tier(3.6f, 9.4f, 10.4f, new Paint(Kind.Leather, colour, 12, other));
                    Tier(5.3f, 6.7f, 7.4f, hide.Darker());
                    Top(-0.6f, 9.6f, -4.4f, 0.6f, 11f, 4.4f, hide.Darker());
                    break;
                case 3: // A flyer's cap
                    Hood(hide, 1.6f, 0.45f, 6.6f);
                    Tops(3.8f, 1f, -1.4f, 5.1f, 4.4f, 1.6f, Of(Kind.Fur, other));
                    Top(-4.7f, 6.4f, 4.1f, 4.7f, 7.3f, 5f, Of(Kind.Fur, other));
                    break;
                case 4: // Iron
                    Hood(plate, 2.4f, 0.55f, 6.4f);
                    Top(-0.6f, 2.8f, 4f, 0.6f, 9f, 5.2f, trim);
                    Top(-0.6f, 8.4f, -4.9f, 0.6f, 9.6f, 4.9f, trim);
                    break;
                case 5: // A knight
                    Hood(plate, -0.4f, 0.6f, 6.2f);
                    Top(-4.6f, -0.4f, 3.6f, 4.6f, 4.7f, 5.4f, plate, new Pic(Face.Front, "K.K.K.K.K|.........|K.K.K.K.K", null, 3, ('K', Dark, false)));
                    Top(-0.6f, -0.2f, 5f, 0.6f, 6.4f, 6f, trim);
                    Top(-0.6f, 8.4f, -6.2f, 0.6f, 12.4f, 2f, band);
                    Top(-0.6f, 5f, -7.4f, 0.6f, 10.4f, -5f, band);
                    break;
                case 6: // From the north
                    Hood(plate, 3.4f, 0.5f, 6.6f);
                    Tier(4.8f, 6.4f, 7.4f, trim);
                    Tops(4.4f, 7.4f, -1f, 6.4f, 9f, 1f, Of(Kind.Bone, Bone));
                    Tops(5.8f, 8.2f, -0.8f, 7.4f, 11f, 0.8f, Of(Kind.Bone, Bone));
                    Tops(6.4f, 10.6f, -0.5f, 7.2f, 12.8f, 0.5f, Of(Kind.Bone, Bone));
                    break;
                case 7:
                case 8:
                {
                    bool small = this[Trait.Hat] == 8;
                    float low = small ? 7f : 8.4f, high = small ? 7.9f : 10f, half = small ? 4.5f : 4.1f;
                    Top(-half, low, half - 0.5f, half, high, half + 0.2f, plate);
                    if (!small) Top(-half, low, -half - 0.2f, half, high, -half + 0.5f, plate);
                    Tops(half - 0.5f, low, -half, half + 0.2f, high, half, plate);
                    if (small)
                    {
                        Top(-0.9f, 7.4f, 4.3f, 0.9f, 9.4f, 5f, plate);
                        Top(-0.5f, 7.8f, 4.6f, 0.5f, 8.8f, 5.3f, Of(Kind.Gem, other));
                        break;
                    }
                    foreach (float x in new[] { -3.9f, -0.6f, 2.7f })
                    {
                        Top(x, 9.8f, 3.6f, x + 1.2f, 11.8f, 4.3f, plate);
                        Top(x, 9.8f, -4.3f, x + 1.2f, 11.8f, -3.6f, plate);
                        Tops(3.6f, 9.8f, x, 4.3f, 11.8f, x + 1.2f, plate);
                    }
                    foreach (float x in new[] { -2.4f, 1.4f }) Top(x, 8.7f, 4f, x + 1f, 9.7f, 4.6f, Of(Kind.Gem, other));
                    break;
                }
                case 9:
                case 10:
                {
                    var tall = this[Trait.Hat] == 9 ? felt : new Paint(Kind.Cloth, colour, 11, Lit(other));
                    Tier(6.6f, 7f, 7.7f, felt);
                    Tier(4.5f, 7.5f, 9.6f, tall);
                    Tier(4.6f, 7.6f, 8.6f, band);
                    Tier(3.5f, 9.4f, 11.8f, tall, 0.2f);
                    Tier(2.5f, 11.6f, 14f, tall, 0.6f);
                    Tier(1.6f, 13.8f, 15.8f, tall, 1.4f);
                    Tier(0.9f, 15.4f, 16.8f, tall, 2.6f);
                    if (this[Trait.Hat] == 9) Top(-0.9f, 7.4f, 4.4f, 0.9f, 8.8f, 5f, Of(Kind.Metal, Gold));
                    else Top(-0.8f, 15.8f, -4.4f, 0.8f, 17.4f, -2.8f, Of(Kind.Glow, Lit(other)));
                    break;
                }
                case 11: // From the plains
                    Top(-5.4f, 7f, -6.4f, 5.4f, 7.7f, 6.6f, hide);
                    Tops(5f, 7.4f, -5f, 6.8f, 8.7f, 5f, hide);
                    Tier(3.9f, 7.5f, 11f, hide);
                    Tier(4f, 7.6f, 8.5f, band);
                    Tops(0.6f, 10.8f, -3.4f, 3.4f, 11.9f, 3.2f, hide);
                    break;
                case 12:
                    Tier(5.5f, 7.2f, 7.9f, felt);
                    Tier(4f, 7.7f, 13.6f, felt);
                    Tier(4.1f, 7.9f, 9.3f, band);
                    Tier(4.2f, 13.2f, 13.9f, felt);
                    break;
                case 13:
                    Tier(5.3f, 7.2f, 7.9f, felt);
                    Tier(4.3f, 7.7f, 10.4f, felt);
                    Tier(3.4f, 10.2f, 11.2f, felt);
                    Tier(4.4f, 7.8f, 8.8f, band);
                    break;
                case 50: // A stack that smokes, on a lid with rivets
                    Tier(4.5f, 7f, 8.6f, plate);
                    Tier(4.9f, 7.2f, 7.9f, trim);
                    Top(-2.2f, 8.4f, -2.6f, 0.8f, 13.6f, 0.4f, plate);
                    Top(-2.6f, 10.4f, -3f, 1.2f, 11.2f, 0.8f, trim);
                    Top(-2.6f, 13.2f, -3f, 1.2f, 14.4f, 0.8f, plate.Darker(0.6f));
                    Top(-1.6f, 14.2f, -2f, 0.2f, 14.7f, -0.2f, Of(Kind.Glow, Rgb.Hex("ff9a3c")));
                    Tops(4.3f, 7.6f, -1f, 5.2f, 8.6f, 1f, trim);
                    break;
                case 14:
                    Tier(4.4f, 7f, 8f, band);
                    Top(-5.6f, 7.8f, -4.8f, 4.8f, 9.4f, 4.8f, felt);
                    Top(-0.3f, 9.2f, -0.3f, 0.3f, 10.2f, 0.3f, felt);
                    break;
                case 15: // With flaps for the ears
                {
                    var fur = Of(Kind.Fur, other);
                    Tier(4.6f, 7.4f, 10f, hide);
                    Top(-4.9f, 6.6f, 3.8f, 4.9f, 9.6f, 5.4f, fur);
                    Tops(3.9f, 1f, -2f, 5.4f, 8.6f, 1.8f, fur);
                    Top(-4.7f, 2.6f, -5.4f, 4.7f, 8.8f, -3.8f, fur);
                    Top(-0.8f, 7.6f, 5.2f, 0.8f, 9.2f, 5.8f, Of(Kind.Metal, Gold));
                    break;
                }
                case 16:
                    Tier(4.6f, 7f, 10f, new Paint(Kind.Cloth, colour, 8, other));
                    Tier(3.6f, 9.8f, 11f, felt);
                    Tier(4.8f, 6.4f, 7.8f, band);
                    Tier(1.3f, 10.8f, 13f, Of(Kind.Fur, other));
                    break;
                case 17: // A kerchief
                    Tier(4.45f, 6.8f, 8.8f, new Paint(Kind.Cloth, colour, 6, other));
                    Top(-1f, 6.4f, -5.6f, 1f, 7.8f, -4.2f, felt);
                    Top(-1.8f, 3.4f, -5.4f, -0.4f, 6.8f, -4.8f, felt);
                    Top(0.2f, 4.2f, -5.5f, 1.6f, 6.8f, -4.9f, felt);
                    break;
                case 18: // Of a captain
                    Tier(4.4f, 7f, 10.2f, felt);
                    Top(-6.6f, 7.4f, 3.4f, 6.6f, 10.6f, 4.8f, felt, new Pic(Face.Front, Bones, null, null, ('#', White, false)));
                    Top(-5f, 10.4f, 3.4f, 5f, 11.8f, 4.7f, felt);
                    Tops(4.4f, 7.4f, -4.6f, 5.8f, 10f, 3.6f, felt);
                    Top(-5.8f, 7.4f, -5.8f, 5.8f, 10.4f, -4.4f, felt);
                    Top(-6.7f, 7.1f, 3.3f, 6.7f, 7.7f, 4.95f, trim);
                    break;
                case 19: // A hood
                    Hood(felt, -0.2f, 0.7f, 7.2f);
                    Top(-3f, 7.6f, -5.9f, 3f, 9.4f, -3f, felt);
                    Tops(3.6f, 0f, 3.7f, 4.8f, 8.4f, 4.9f, band);
                    Top(-4.8f, 7.1f, 3.7f, 4.8f, 8.8f, 4.95f, band);
                    break;
                case 20:
                {
                    var straw = new Paint(Kind.Hair, Rgb.Mix(Straw, colour, 0.25f), 4, Straw * 0.8f);
                    Tier(7f, 7.2f, 7.8f, straw);
                    Tier(4.2f, 7.6f, 10.2f, straw);
                    Tier(4.3f, 7.7f, 8.7f, band);
                    break;
                }
                case 21:
                    Tier(4.7f, 6.8f, 8.4f, Of(Kind.Fur, other));
                    Tier(4.2f, 8.2f, 10.8f, felt);
                    Tier(3.2f, 10.6f, 13f, felt);
                    Tier(2.2f, 12.8f, 14.8f, felt, 0.6f);
                    Tier(1.3f, 14.2f, 15.6f, felt, 2.4f);
                    Tier(1.1f, 12.6f, 14.8f, Of(Kind.Fur, other), 4.4f);
                    break;
                case 22:
                {
                    var white = new Paint(Kind.Cloth, Lit(colour, 0.75f), 2, Lit(colour, 0.6f));
                    Tier(4.4f, 7f, 9.8f, white);
                    Tier(5.4f, 9.6f, 13.2f, white);
                    Tier(4.2f, 13f, 14.2f, white);
                    break;
                }
                case 23:
                    Tier(3.2f, 7.8f, 11.8f, felt);
                    Top(-0.3f, 11.6f, -0.3f, 0.3f, 12.4f, 0.3f, band);
                    Top(-0.3f, 11.7f, -0.3f, 3.6f, 12.1f, 0.3f, band);
                    Top(3.1f, 8.8f, -0.5f, 3.9f, 12f, 0.5f, band);
                    break;
                case 24:
                    Hood(new Paint(Kind.Cloth, colour, 1, colour * 0.8f), 5f, 0.6f, 6.8f);
                    Tier(5f, 7.8f, 10.2f, new Paint(Kind.Cloth, colour, 1, colour * 0.8f));
                    Tier(3.6f, 10f, 11.6f, felt);
                    Top(-0.9f, 7.8f, 4.8f, 0.9f, 9.6f, 5.6f, Of(Kind.Gem, other));
                    Top(-0.4f, 9.2f, 4.6f, 0.4f, 12.8f, 5.2f, Of(Kind.Hair, White));
                    break;
                case 25:
                case 26:
                {
                    float way = this[Trait.Hat] == 25 ? 1f : -1f;
                    Tier(4.5f, 7f, 9.8f, felt);
                    Tier(3.4f, 9.6f, 10.4f, felt);
                    Top(-3.8f, 6.9f, way * 4.2f, 3.8f, 7.6f, way * 7.8f, band);
                    if (way > 0f) Top(-1.6f, 7.8f, 4.3f, 1.6f, 9.6f, 4.75f, band);
                    break;
                }
                case 27:
                {
                    var cap = new Paint(Kind.Cloth, colour, 1, other);
                    Tier(4.6f, 6.8f, 8f, Of(Kind.Cloth, White));
                    Tier(4.2f, 7.8f, 10.4f, cap);
                    Tier(3f, 10.2f, 12.2f, cap, 0.8f);
                    Top(-1.4f, 8.4f, -6.8f, 1.4f, 11.4f, -3f, cap);
                    Top(-1f, 4.6f, -7f, 1f, 8.8f, -5.2f, cap);
                    Top(-1.2f, 3f, -7.3f, 1.2f, 5f, -4.9f, Of(Kind.Fur, White));
                    break;
                }
                case 28: // A jester's
                    Top(-4.5f, 6.8f, -4.5f, 0f, 9.4f, 4.5f, felt);
                    Top(0f, 6.8f, -4.5f, 4.5f, 9.4f, 4.5f, band);
                    Top(-7.4f, 8.6f, -1.2f, -2.4f, 11f, 1.2f, band);
                    Top(2.4f, 8.6f, -1.2f, 7.4f, 11f, 1.2f, felt);
                    Top(-1.2f, 9f, -6.4f, 1.2f, 11.2f, -2f, felt);
                    Tops(6.8f, 6.2f, -0.9f, 8.4f, 9.4f, 0.9f, Of(Kind.Cloth, Lit(colour, 0.3f)));
                    Tops(6.7f, 4.8f, -0.9f, 8.5f, 6.5f, 0.9f, Of(Kind.Metal, Gold));
                    Top(-0.9f, 7.4f, -7.6f, 0.9f, 9.2f, -5.9f, Of(Kind.Metal, Gold));
                    break;
                case 29: // A bucket
                    Tier(4.7f, 5.2f, 11f, plate);
                    Tier(4.2f, 10.8f, 11.8f, plate.Darker(0.85f));
                    Tier(5f, 5f, 5.8f, trim);
                    Tops(4.6f, 6.4f, -0.5f, 5.4f, 7.6f, 0.5f, trim);
                    break;
                case 30: // A pumpkin
                {
                    var rind = new Paint(Kind.Skin, Rgb.Mix(Rgb.Hex("e07a20"), colour, 0.3f), 2, Rgb.Mix(Rgb.Hex("c05e14"), colour, 0.3f));
                    Tier(5f, -0.6f, 9.4f, rind, 0f, new Pic(Face.Front, "....................|....................|...##..........##...|..####........####..|.######......######.|.........##.........|........####........|....................|..##..##....##..##..|..################..|...##############...|.....##..##..##.....", null, 3, ('#', Rgb.Hex("ffc030"), true)));
                    Tier(0.9f, 9.2f, 11.2f, Of(Kind.Wood, Rgb.Hex("5a7a30")));
                    Top(0.8f, 9.3f, -1.4f, 4f, 9.8f, 1.4f, Of(Kind.Plain, Leaf));
                    break;
                }
                case 31: // A box
                {
                    var card = Of(Kind.Leather, Rgb.Mix(Rgb.Hex("c09a68"), colour, 0.25f));
                    Tier(5f, -0.4f, 9.8f, card, 0f, new Pic(Face.Front, "....................|....................|....................|...KKKK......KKKK...|...KKKK......KKKK...|...KKKK......KKKK...|....................|....................|....................|.......dddddd.......|......d......d......", null, 2, ('K', Dark, false), ('d', other, false)),
                        new Pic(Face.Back, "..#..|.###.|#.#.#|..#..|..#..", null, null, ('#', other, false)));
                    Top(-5f, 9.6f, -7.4f, 5f, 10f, -4.6f, card);
                    Tops(4.6f, 9.6f, -4.6f, 7.4f, 10f, 4.6f, card);
                    break;
                }
                case 32: // A pot
                    Tier(4.8f, 5.6f, 10.4f, plate);
                    Tier(5.1f, 5.4f, 6f, plate.Darker(0.8f));
                    Top(-0.6f, 6f, -10.4f, 0.6f, 7f, -4.6f, Of(Kind.Wood, Brown));
                    break;
                case 33: // A frog that lives there
                {
                    var frog = Of(Kind.Skin, colour);
                    Top(-2.6f, 8f, -2.4f, 2.6f, 10.8f, 2.6f, frog, new Pic(Face.Front, "..........|.mmmmmmmm.|..........", null, 2, ('m', colour * 0.55f, false)));
                    Tops(1f, 10.6f, 0.8f, 2.6f, 12f, 2.4f, frog, new Pic(Face.Front, "WKK|WKK", null, null, ('W', White, false), ('K', Dark, false)));
                    Tops(2.2f, 7.8f, -1.8f, 3.8f, 9.4f, 1.8f, frog.Darker(0.85f));
                    Top(-1.8f, 8.2f, 2.4f, 1.8f, 9.2f, 3f, band);
                    break;
                }
                case 34: // A wreath of flowers
                case 35: // and one of laurel
                {
                    bool flowers = this[Trait.Hat] == 34;
                    for (int i = 0; i < 16; i++)
                    {
                        float a = i * (float)Math.PI / 8f, x = Math.Max(-1f, Math.Min(1f, (float)Math.Sin(a) * 1.35f)) * 4.5f, z = Math.Max(-1f, Math.Min(1f, (float)Math.Cos(a) * 1.35f)) * 4.5f;
                        if (!flowers && z > 4.4f && Math.Abs(x) < 1.2f) continue;
                        var bloom = flowers ? Of(Kind.Plain, i % 3 == 0 ? colour : i % 3 == 1 ? other : White) : Of(Kind.Metal, i % 2 == 0 ? colour : other);
                        if (i % 2 == 0 || !flowers) Top(x - 0.9f, 7f, z - 0.9f, x + 0.9f, 8.6f + (flowers ? 0f : i % 2 * 0.6f), z + 0.9f, bloom);
                        if (flowers) Top(x - 0.6f, 7.2f, z - 0.6f, x + 0.6f, 8f, z + 0.6f, i % 2 == 0 ? Of(Kind.Glow, Gold) : Of(Kind.Fur, Leaf));
                    }
                    break;
                }
                case 36: // The head of a wolf
                case 37: // and of a bear
                {
                    bool wolf = this[Trait.Hat] == 36;
                    var fur = Of(Kind.Fur, colour);
                    Hood(fur, 0.6f, 0.8f, 6.8f);
                    Top(-4f, 8.2f, -2f, 4f, 11.2f, 4.6f, fur, new Pic(Face.Front, ".KK..........KK.|.KY..........YK.", null, 1, ('K', Dark, false), ('Y', other, true)));
                    Top(wolf ? -1.7f : -2.2f, 8f, 4.4f, wolf ? 1.7f : 2.2f, wolf ? 9.8f : 10.2f, wolf ? 7.8f : 6.6f, Of(Kind.Fur, Lit(colour, 0.25f)));
                    Top(-0.7f, 9.4f, wolf ? 7.4f : 6.2f, 0.7f, 10.3f, wolf ? 8.2f : 7f, Of(Kind.Plain, Dark));
                    foreach (float x in new[] { -1.4f, 0.8f }) Top(x, 7f, wolf ? 6.6f : 5.6f, x + 0.6f, 8.2f, wolf ? 7.2f : 6.2f, Of(Kind.Bone, White));
                    if (wolf) Tops(2f, 11f, -1.4f, 3.8f, 13.6f, 0f, fur);
                    else Tops(2.4f, 10.6f, -1.2f, 4.8f, 12.6f, 0.2f, fur);
                    Tops(3.4f, -1.4f, 1.6f, 4.8f, 1.2f, 4f, fur);
                    break;
                }
                case 38: // The skull of a dragon
                {
                    var bone = Of(Kind.Bone, Rgb.Mix(Bone, colour, 0.35f));
                    Hood(bone, 2.6f, 0.7f, 6.6f);
                    Top(-3.4f, 7.4f, 4f, 3.4f, 9.4f, 8.6f, bone);
                    Top(-2.6f, 7.2f, 8.2f, 2.6f, 8.8f, 10.4f, bone, new Pic(Face.Front, "K..K", null, 0, ('K', Dark, false)));
                    foreach (float z in new[] { 4.8f, 6.4f, 8f, 9.6f }) Tops(2f, 5.8f, z, 2.7f, 7.6f, z + 0.7f, Of(Kind.Bone, White));
                    Tops(2.6f, 8.6f, 3f, 4f, 10f, 4.8f, Of(Kind.Glow, Lit(other)));
                    Tops(2.4f, 8.6f, -6.4f, 3.8f, 10f, -2.4f, bone);
                    Tops(2.6f, 9.4f, -8.8f, 3.6f, 10.6f, -6f, bone);
                    break;
                }
                case 39: // Of a samurai
                    Hood(plate, 3.6f, 0.5f, 6.6f);
                    Tier(5.2f, 6.6f, 7.4f, trim);
                    for (int i = 0; i < 3; i++) Tops(4.2f + i * 0.35f, 5f - i * 1.5f, -4.8f - i * 0.2f, 4.9f + i * 0.45f, 6.6f - i * 1.5f, 1.4f, i % 2 == 0 ? trim : plate);
                    for (int i = 0; i < 3; i++) Top(-4.9f - i * 0.4f, 5f - i * 1.5f, -5.3f - i * 0.4f, 4.9f + i * 0.4f, 6.6f - i * 1.5f, -4.4f - i * 0.4f, i % 2 == 0 ? trim : plate);
                    Tops(0.6f, 8f, 4.4f, 2f, 10.4f, 5.2f, Of(Kind.Metal, Gold));
                    Tops(1.6f, 9.8f, 4.5f, 3f, 12.6f, 5.1f, Of(Kind.Metal, Gold));
                    Tops(2.6f, 12f, 4.5f, 3.6f, 14.2f, 5.1f, Of(Kind.Metal, Gold));
                    break;
                case 40: // A kettle
                    Tier(3.4f, 8f, 12f, plate);
                    Tier(2.8f, 11.8f, 12.6f, plate);
                    Tier(0.6f, 12.4f, 13.4f, trim);
                    Top(3.2f, 8.8f, -0.6f, 5.4f, 9.8f, 0.6f, plate);
                    Top(4.8f, 9.4f, -0.5f, 5.8f, 11.8f, 0.5f, plate);
                    Top(-5f, 9f, -0.4f, -3.2f, 9.7f, 0.4f, trim);
                    Top(-5.4f, 9f, -0.4f, -4.7f, 11.6f, 0.4f, trim);
                    Top(-5f, 11f, -0.4f, -3.2f, 11.7f, 0.4f, trim);
                    break;
                case 41: // A band
                    Tier(4.5f, 6.3f, 7.4f, new Paint(Kind.Cloth, colour, 3, other));
                    Top(-0.9f, 5.8f, -5.4f, 0.9f, 7.8f, -4.4f, felt);
                    Top(-1.5f, 2f, -5.6f, -0.3f, 6.2f, -5f, felt);
                    Top(0.3f, 3f, -5.7f, 1.5f, 6.2f, -5.1f, felt);
                    break;
                case 42: // Of a diver
                    Hood(plate, -0.6f, 1.2f, 6.6f);
                    Top(-5.2f, -0.6f, 3.6f, 5.2f, 1.8f, 5.2f, plate);
                    Tops(3.6f, 1.6f, 3.6f, 5.2f, 6.8f, 5.2f, plate);
                    Top(-4f, 1.6f, 4.8f, 4f, 2.4f, 5.8f, trim);
                    Top(-4f, 6.2f, 4.8f, 4f, 7f, 5.8f, trim);
                    Tops(3.3f, 1.6f, 4.8f, 4.1f, 7f, 5.8f, trim);
                    Top(-1f, 9f, -1f, 1f, 10.6f, 1f, trim);
                    Tops(5f, 3f, -1.4f, 5.8f, 5.6f, 1.2f, trim);
                    break;
                case 43: // A cake
                    Tier(4f, 8.2f, 10.6f, Of(Kind.Skin, Lit(colour, 0.25f)));
                    Tier(4.2f, 10.2f, 11.4f, Of(Kind.Plain, White));
                    foreach (var (x, z) in new[] { (-4.3f, 1f), (2f, 3.5f), (-1.4f, 3.6f), (3.5f, -2f), (-4.3f, -3f), (0f, -4.3f) }) Top(x, 9.2f, z, x + 0.9f, 10.6f, z + 0.8f, Of(Kind.Plain, White));
                    foreach (var (x, z) in new[] { (-2.6f, -2.6f), (1.6f, -2.6f), (-2.6f, 1.6f), (1.6f, 1.6f) }) Top(x, 11.2f, z, x + 1.1f, 12.2f, z + 1.1f, Of(Kind.Plain, other));
                    Tier(0.35f, 11.2f, 13.6f, new Paint(Kind.Plain, White, 1, colour));
                    Tier(0.45f, 13.8f, 15f, Of(Kind.Glow, Fire));
                    break;
                case 44: // Cheese
                {
                    var cheese = Of(Kind.Skin, Rgb.Mix(Rgb.Hex("f0c040"), colour, 0.2f));
                    var holes = new Pic(Face.Front, "..oo......o.|..oo..oo....|......oo..oo|.o........oo", null, null, ('o', Rgb.Hex("c08a20"), false));
                    Top(-4.4f, 8f, -3.6f, 4.4f, 10f, 4.6f, cheese, holes);
                    Top(-4.4f, 9.8f, -3.6f, 4.4f, 11.4f, 2f, cheese, holes);
                    Top(-4.4f, 11.2f, -3.6f, 4.4f, 12.8f, -0.6f, cheese, holes);
                    Top(1f, 11.4f, 0f, 2.6f, 12.8f, 2.6f, Of(Kind.Fur, other), new Pic(Face.Front, "K.K|.p.", null, null, ('K', Dark, false), ('p', Rose, false)));
                    break;
                }
                case 45: // With a propeller
                    Top(-4.5f, 7f, -4.5f, 0f, 9.8f, 4.5f, felt);
                    Top(0f, 7f, -4.5f, 4.5f, 9.8f, 4.5f, band);
                    Top(-3.6f, 6.9f, 4.2f, 3.6f, 7.5f, 7.4f, Of(Kind.Cloth, Gold));
                    Tier(0.4f, 9.6f, 11f, Of(Kind.Metal, Iron));
                    Add(Part.Spinner, -4.6f, Nape + 10.6f, -0.7f, 0f, Nape + 10.95f, 0.7f, Of(Kind.Plain, Red));
                    Add(Part.Spinner, 0f, Nape + 10.6f, -0.7f, 4.6f, Nape + 10.95f, 0.7f, Of(Kind.Plain, Gold));
                    Add(Part.Spinner, -0.5f, Nape + 10.5f, -0.5f, 0.5f, Nape + 11.3f, 0.5f, Of(Kind.Metal, Iron));
                    break;
                case 46: // Ears on a hoop
                    Top(-4.6f, 8f, -0.4f, 4.6f, 9.1f, 0.4f, Of(Kind.Plain, Dark));
                    Tops(4f, 5f, -0.4f, 4.7f, 9f, 0.4f, Of(Kind.Plain, Dark));
                    Tops(1.6f, 9f, -0.5f, 4.4f, 10.6f, 0.4f, Of(Kind.Fur, colour), new Pic(Face.Front, ".ppp.|.ppp.", null, null, ('p', other, false)));
                    Tops(2.4f, 10.4f, -0.4f, 4f, 12f, 0.3f, Of(Kind.Fur, colour));
                    break;
                case 47: // A mushroom
                {
                    var cap = new Paint(Kind.Skin, colour, 6, other);
                    Tier(6.6f, 6.8f, 9f, cap);
                    Tier(5.4f, 8.8f, 11.2f, cap);
                    Tier(3.4f, 11f, 12.4f, cap);
                    Tier(4.4f, 6f, 7f, Of(Kind.Skin, Rgb.Hex("ece0c8")));
                    break;
                }
                case 48: // A piece of the land
                    Tier(4f, 8f, 13f, new Paint(Kind.Fur, Rgb.Hex("7a5636"), 12, Rgb.Hex("5e4028")));
                    Tier(4.1f, 13f, 15.4f, Of(Kind.Fur, Rgb.Mix(Leaf, colour, 0.3f)));
                    Top(-2.6f, 15.2f, -1.6f, -2.2f, 18f, -1.2f, Of(Kind.Plain, Leaf));
                    Top(-3.2f, 17.6f, -2.2f, -1.6f, 19f, -0.6f, Of(Kind.Plain, other));
                    Top(1.4f, 15.2f, 1f, 1.8f, 17f, 1.4f, Of(Kind.Plain, Leaf));
                    Top(0.9f, 16.8f, 0.5f, 2.3f, 17.8f, 1.9f, Of(Kind.Plain, Gold));
                    break;
                case 49: // A fish. Nobody asks why
                {
                    var fish = new Paint(Kind.Scale, colour, 10, other);
                    Top(-2.2f, 8f, -4.6f, 2.2f, 12f, 5.6f, fish, new Pic(Face.Right, "WW|WK", 17, 1, ('W', White, false), ('K', Dark, false)), new Pic(Face.Left, "WW|KW", 2, 1, ('W', White, false), ('K', Dark, false)));
                    Top(-1.4f, 8.6f, 5.4f, 1.4f, 10.6f, 6.8f, fish);
                    Top(-0.4f, 7.8f, -8.4f, 0.4f, 13f, -5.4f, Of(Kind.Scale, other));
                    Top(-0.9f, 8.8f, -6f, 0.9f, 11.2f, -4.4f, fish);
                    Top(-0.3f, 11.8f, -2.6f, 0.3f, 13.8f, 1.6f, Of(Kind.Scale, other));
                    Tops(2f, 9f, 0f, 4f, 9.5f, 2.2f, Of(Kind.Scale, other));
                    break;
                }
            }
        }

        const string Bones = "...###...|..#.#.#..|..#####..|#..###..#|.##...##.";

        void GlassesOn()
        {
            Rgb colour = Dye(Trait.GlassesColour);
            var frame = Of(Kind.Metal, colour);
            var dark = Of(Kind.Gem, Dark);
            // The eyes are 3 to 4.5 above the chin and 1 to 3 to the side.
            void Rim(float low, float high, float inner, float outer, Paint paint, float z = 4.6f)
            {
                Tops(inner, low, z, outer, low + 0.45f, z + 0.4f, paint);
                Tops(inner, high - 0.45f, z, outer, high, z + 0.4f, paint);
                Tops(inner, low, z, inner + 0.45f, high, z + 0.4f, paint);
                Tops(outer - 0.45f, low, z, outer, high, z + 0.4f, paint);
                Top(-inner, high - 1f, z, inner, high - 0.55f, z + 0.4f, paint);
                Temples(high, paint);
            }
            void Temples(float high, Paint paint) => Tops(3.95f, high - 0.9f, -0.6f, 4.75f, high - 0.45f, 4.7f, paint);
            void Lens(float low, float high, float inner, float outer, Paint paint) => Tops(inner, low, 4.3f, outer, high, 4.9f, paint);
            switch (this[Trait.Glasses])
            {
                case 0: return;
                case 1: Rim(2.6f, 5f, 0.7f, 3.4f, frame); break;
                case 2: Rim(2.8f, 5.1f, 0.5f, 3.9f, Of(Kind.Plain, colour)); break;
                case 3:
                    Lens(2.9f, 4.9f, 0.6f, 3.7f, dark);
                    Top(-3.9f, 4.6f, 4.3f, 3.9f, 5.1f, 5f, frame);
                    Temples(5.1f, frame);
                    break;
                case 4:
                    Rim(2.4f, 5.2f, 0.4f, 3.8f, frame, 4.4f);
                    Rim(2.4f, 5.2f, 0.4f, 3.8f, frame, 4.8f);
                    Lens(2.7f, 4.9f, 0.7f, 3.5f, Of(Kind.Gem, Rgb.Mix(Ice, colour, 0.2f)));
                    Tier(4.4f, 3.4f, 4.4f, Of(Kind.Leather, Brown));
                    break;
                case 5:
                    Tops(0.4f, 5.7f, 4.4f, 3.6f, 8f, 5.5f, frame);
                    Tops(0.9f, 6.2f, 5.3f, 3.1f, 7.5f, 5.8f, Of(Kind.Gem, Ice));
                    Tier(4.55f, 6.3f, 7.3f, Of(Kind.Leather, Brown));
                    break;
                case 6:
                    Top(0.7f, 2.6f, 4.5f, 3.4f, 3.05f, 5f, frame);
                    Top(0.7f, 4.6f, 4.5f, 3.4f, 5.05f, 5f, frame);
                    Top(0.7f, 2.6f, 4.5f, 1.15f, 5.05f, 5f, frame);
                    Top(2.95f, 2.6f, 4.5f, 3.4f, 5.05f, 5f, frame);
                    for (int i = 0; i < 4; i++) Top(3f + i * 0.25f, 2.2f - i * 0.8f, 4.5f, 3.3f + i * 0.25f, 2.8f - i * 0.8f, 4.8f, frame);
                    break;
                case 7:
                    Top(-3.5f, 2.6f, 4f, -0.6f, 5.1f, 4.6f, Of(Kind.Leather, colour));
                    Top(-4.2f, 4.9f, 4f, 0.6f, 5.5f, 4.45f, Of(Kind.Leather, colour));
                    Top(0.4f, 5.4f, 4f, 4.2f, 6f, 4.45f, Of(Kind.Leather, colour));
                    Tops(4f, 5f, -4.1f, 4.4f, 5.6f, 4.2f, Of(Kind.Leather, colour));
                    break;
                case 8: // The ones for a hard deal
                    Top(-4.2f, 4.2f, 4.3f, 4.2f, 5f, 5f, Of(Kind.Plain, Dark));
                    Tops(0.5f, 2.9f, 4.3f, 3.6f, 4.4f, 5f, Of(Kind.Plain, Dark), new Pic(Face.Front, "w.w...|.w.w..|......", null, 0, ('w', White, false)));
                    Tops(1.1f, 2.4f, 4.3f, 3f, 3f, 5f, Of(Kind.Plain, Dark));
                    Temples(5f, Of(Kind.Plain, Dark));
                    break;
                case 9:
                    Rim(2.6f, 5.1f, 0.5f, 3.8f, Of(Kind.Plain, White));
                    Top(-3.4f, 3f, 4.3f, -0.9f, 4.7f, 4.8f, Of(Kind.Glow, Rgb.Hex("e03040")));
                    Top(0.9f, 3f, 4.3f, 3.4f, 4.7f, 4.8f, Of(Kind.Glow, Rgb.Hex("30b0e0")));
                    break;
                case 10:
                case 11:
                {
                    string shape = this[Trait.Glasses] == 10 ? "...#...|...#...|#######|.#####.|..###..|.##.##." : ".##.##.|#######|#######|.#####.|..###..|...#...";
                    string[] rows = shape.Split('|');
                    for (int y = 0; y < rows.Length; y++)
                    {
                        int from = rows[y].IndexOf('#'), to = rows[y].LastIndexOf('#') + 1;
                        Tops(0.3f + from * 0.52f, 5.4f - y * 0.52f - 0.52f, 4.4f, 0.3f + to * 0.52f, 5.4f - y * 0.52f, 5f, Of(y == 0 ? Kind.Metal : Kind.Gem, colour));
                    }
                    Temples(4.9f, frame);
                    break;
                }
                case 12: // Half a mask
                    Top(-4.15f, 4.7f, 3.9f, 4.15f, 6f, 4.8f, Of(Kind.Leather, colour));
                    Top(-0.9f, 2.4f, 3.9f, 0.9f, 5f, 4.9f, Of(Kind.Leather, colour));
                    Tops(3.1f, 2.4f, 3.7f, 4.25f, 5.6f, 4.7f, Of(Kind.Leather, colour));
                    Tops(0.8f, 2.1f, 3.9f, 3.4f, 2.9f, 4.7f, Of(Kind.Leather, colour));
                    Tops(3.6f, 5.6f, 3.9f, 5.2f, 7f, 4.7f, Of(Kind.Metal, Gold));
                    break;
                case 13: // The doctor
                {
                    var hide = Of(Kind.Leather, colour);
                    Top(-4.15f, 0f, 3.8f, 4.15f, 6f, 4.6f, hide);
                    Tops(0.8f, 3f, 4.4f, 3.2f, 5.2f, 5.2f, frame.Darker(0.6f));
                    Tops(1.3f, 3.5f, 5f, 2.7f, 4.7f, 5.4f, Of(Kind.Glow, Rgb.Hex("ffb060")));
                    Top(-1.5f, 1.2f, 4.4f, 1.5f, 3.6f, 6.8f, hide);
                    Top(-1.1f, 0.8f, 6.6f, 1.1f, 2.9f, 8.8f, hide);
                    Top(-0.7f, 0.2f, 8.6f, 0.7f, 2f, 10.4f, hide);
                    break;
                }
                case 14:
                    Top(-4.2f, -0.6f, 3.7f, 4.2f, 2.7f, 4.7f, new Paint(Kind.Cloth, colour, 6, Lit(colour, 0.6f)));
                    Tops(3.8f, 0.4f, -4.2f, 4.3f, 2.7f, 4f, Of(Kind.Cloth, colour));
                    Top(-2.4f, -2f, 3.6f, 2.4f, -0.4f, 4.6f, Of(Kind.Cloth, colour));
                    break;
                case 15:
                    Top(-2.6f, -0.2f, 3.8f, 2.6f, 2.8f, 5.6f, Of(Kind.Leather, colour));
                    Tops(1.6f, -0.6f, 4.8f, 3.9f, 1.7f, 6.4f, Of(Kind.Metal, Iron), new Pic(Face.Front, "K.K|.K.|K.K", null, null, ('K', Dark, false)));
                    Tops(3.9f, 1.4f, -4f, 4.4f, 2.4f, 4f, Of(Kind.Leather, colour * 0.6f));
                    break;
                case 16: // A fox
                    Top(-4.2f, 1.4f, 3.8f, 4.2f, 8.2f, 4.7f, Of(Kind.Plain, White), new Pic(Face.Front, "cc............cc|ccc..........ccc|.cc...cccc...cc.|......cccc......|...K........K...|..KKK......KKK..|...KKK....KKK...|................|cc............cc|................|c......KK......c", null, 1, ('c', colour, false), ('K', Dark, false)));
                    Top(-1.4f, 1.2f, 4.5f, 1.4f, 3.4f, 6.2f, Of(Kind.Plain, White), new Pic(Face.Front, "KK", null, 0, ('K', Dark, false)));
                    Tops(1.8f, 8f, 3.8f, 4f, 10.4f, 4.6f, Of(Kind.Plain, White), new Pic(Face.Front, "cc|cc", null, null, ('c', colour, false)));
                    break;
                case 17:
                    Top(-4.2f, -0.2f, 3.8f, 4.2f, 7f, 4.8f, Of(Kind.Bone, Rgb.Mix(Bone, colour, 0.15f)), new Pic(Face.Front, "................|................|................|..KKKK....KKKK..|..KeKK....KKeK..|..KKKK....KKKK..|...KK..KK..KK...|......KKKK......|................|..K.K.K.K.K.K...|..KKKKKKKKKKKK..|..K.K.K.K.K.K...", null, 0, ('K', Dark, false), ('e', Lit(colour), true)));
                    break;
                case 18: // A magnifier before one eye
                    Rim(2.4f, 5.2f, 0.4f, 3.6f, frame);
                    Top(0.7f, 2.7f, 5f, 3.3f, 4.9f, 6.6f, Of(Kind.Metal, Brown));
                    Top(0.9f, 2.9f, 6.4f, 3.1f, 4.7f, 7.4f, Of(Kind.Metal, Gold));
                    Top(1.2f, 3.2f, 7.2f, 2.8f, 4.4f, 7.6f, Of(Kind.Gem, Ice));
                    break;
                case 19: // Half a machine
                    Top(0.3f, 2.2f, 3.5f, 4.35f, 8.1f, 4.4f, frame);
                    Top(3.4f, 2.2f, -2f, 4.4f, 8.1f, 4f, frame);
                    Top(0.8f, 2.8f, 4.2f, 3.4f, 5.2f, 5.2f, Of(Kind.Metal, Dark));
                    Top(1.4f, 3.3f, 5f, 2.8f, 4.7f, 5.5f, Of(Kind.Glow, Rgb.Mix(Rgb.Hex("ff4030"), colour, 0.2f)));
                    break;
                case 20:
                    Tier(4.3f, 3f, 5f, new Paint(Kind.Cloth, colour, 3, colour * 0.8f));
                    Top(-1.4f, -0.4f, -5f, -0.2f, 3.6f, -4.4f, Of(Kind.Cloth, colour));
                    Top(0.3f, 0.6f, -5.1f, 1.5f, 3.6f, -4.5f, Of(Kind.Cloth, colour));
                    break;
                case 21: // A pipe
                    Top(1f, 1.1f, 4f, 1.5f, 1.6f, 7f, Of(Kind.Wood, Rgb.Mix(Brown, colour, 0.3f)));
                    Top(0.5f, 0.9f, 6.8f, 2f, 2.9f, 8.3f, Of(Kind.Wood, Rgb.Mix(Brown, colour, 0.3f)));
                    Top(0.8f, 2.8f, 7.1f, 1.7f, 3.1f, 8f, Of(Kind.Glow, Fire));
                    break;
            }
        }

        static readonly string[] Emblems =
        {
            "", "..#####..|.#.###.#.|#...#...#|....#....|....#....|....#....|....#....|....#....", ".##...##.|####.####|#########|#########|.#######.|..#####..|...###...|....#....",
            "..#####..|.#######.|.#..#..#.|.#..#..#.|.###.###.|..#####..|..#.#.#..|.........", "....#....|.#..#..#.|..#####..|..#####..|#########|..#####..|..#####..|.#..#..#.|....#....",
            "...####..|..###....|.###.....|.###.....|.###.....|..###....|...####..", "..#......|.###..##.|#.######.|...#####.|..####...|.####.#..|..####.##|....####.", ".....##..|....##...|...##....|..#####..|....##...|...##....|..##.....|..#......",
            "#...#...#|##.###.##|#########|#########|.#######.|.........|.#######.", "....#....|...###...|..#####..|.#######.|...###...|..#####..|.#######.|....#....|....#....", "....#....|....#....|....#....|....#....|....#....|..#####..|....#....|....#....",
            ".........|..#####..|.#..#..#.|#..###..#|.#..#..#.|..#####..|.........", "..#####..|.##.####.|####.##.#|#########|...###...|...###...|..#####..", "....#....|...###...|..##.##..|..#.###.|..#####..|..#####..|...###...|....#....",
            "...###...|...#.#...|...###...|....#....|.#######.|....#....|#...#...#|##..#..##|.#######.", "#########|.........|#########|.........|#########|.........|#########", "...###...|...###...|#########|#########|...###...|...###...|...###...|...###...",
            ".#######.|.#######.|.#######.|....#....|....#....|....#....|....#....|...###..."
        };

        void CloakOn()
        {
            int kind = this[Trait.Cloak];
            if (kind == 0) return;
            Rgb colour = Dye(Trait.CloakColour), other = Dye(Trait.CloakSecond);
            var cloth = kind == 8 ? new Paint(Kind.Cloth, colour, Patterns.Skin + 13, Lit(other)) : Of(Kind.Cloth, colour);
            var edge = Of(Kind.Cloth, other);
            float back = -deep - 1f, wide = Math.Max(4.2f, chest + 0.6f);
            string emblem = Emblems[this[Trait.CloakEmblem]];
            Pic[] sign = emblem == "" ? Plain : new[] { new Pic(Face.Back, emblem, null, 5, ('#', other, kind == 8)) };
            void Clasp()
            {
                Both(Part.Body, 1.4f, 19.4f, deep, 2.6f, 20.6f, deep + 0.9f, Of(Kind.Metal, Gold));
                Both(Part.Body, 1.6f, 20.2f, -deep - 0.8f, 3.4f, 21.2f, deep + 0.6f, cloth);
            }
            switch (kind)
            {
                case 1:
                case 5:
                case 6:
                case 8:
                    Add(Part.Cloak, -wide, 11f, back, wide, 20.4f, back + 0.6f, cloth, sign);
                    Add(Part.CloakLow, -wide - 0.3f, 2.2f, back - 0.2f, wide + 0.3f, 11.6f, back + 0.4f, cloth);
                    Add(Part.CloakLow, -wide - 0.4f, 1.8f, back - 0.3f, wide + 0.4f, 2.8f, back + 0.5f, edge);
                    Clasp();
                    if (kind == 5) Add(Part.Body, -chest - 0.4f, 19.4f, -deep - 1.4f, chest + 0.4f, 21.6f, 1f, Of(Kind.Fur, Lit(other, 0.5f)));
                    if (kind == 6)
                    {
                        Add(Part.Body, -3.6f, 18f, -deep - 2.6f, 3.6f, 21.4f, -deep - 0.4f, cloth);
                        Add(Part.Body, -2.6f, 16.6f, -deep - 2.2f, 2.6f, 18.4f, -deep - 0.8f, cloth);
                    }
                    break;
                case 2:
                    Add(Part.Cloak, -wide, 11.4f, back, wide, 20.4f, back + 0.6f, cloth, sign);
                    Add(Part.Cloak, -wide - 0.1f, 11f, back - 0.1f, wide + 0.1f, 12f, back + 0.7f, edge);
                    Clasp();
                    break;
                case 3: // Over one shoulder
                    Add(Part.Cloak, -wide - 2.6f, 10.6f, back, 1f, 20.6f, back + 0.6f, cloth, sign);
                    Add(Part.CloakLow, -wide - 2.8f, 5.4f, back - 0.2f, 0.6f, 11.2f, back + 0.4f, cloth);
                    Mirrored(Part.ArmR, armAt - arm - 0.4f, 16.6f, -arm - 0.7f, armAt + arm + 0.7f, 21.2f, arm + 0.7f, cloth);
                    Mirrored(Part.ArmR, armAt - arm - 0.5f, 16.2f, -arm - 0.8f, armAt + arm + 0.8f, 17f, arm + 0.8f, edge);
                    Add(Part.Body, -chest, 19.8f, deep, chest - 1f, 20.8f, deep + 0.8f, cloth);
                    Add(Part.Body, chest - 1.8f, 19.2f, deep, chest - 0.4f, 20.8f, deep + 1f, Of(Kind.Metal, Gold));
                    break;
                case 4: // Torn
                {
                    Add(Part.Cloak, -wide, 11f, back, wide, 20.4f, back + 0.6f, new Paint(Kind.Cloth, colour, 12, colour * 0.8f), sign);
                    float[] ends = { 4.6f, 2.4f, 6.4f, 3.4f, 7.4f, 2.8f };
                    for (int i = 0; i < 6; i++) Add(Part.CloakLow, -wide + i * wide / 3f, ends[i], back - 0.1f, -wide + (i + 1) * wide / 3f - 0.15f, 11.6f, back + 0.4f, cloth);
                    Clasp();
                    break;
                }
                case 7: // Of leaves
                    for (int i = 0; i < 6; i++)
                        Add(i < 3 ? Part.Cloak : Part.CloakLow, -wide - i * 0.15f, 17.4f - i * 3f, back - 0.1f - i % 2 * 0.3f, wide + i * 0.15f, 20.6f - i * 3f, back + 0.5f - i % 2 * 0.3f, new Paint(Kind.Fur, i % 2 == 0 ? colour : colour * 0.8f, 7, Rgb.Mix(colour, other, 0.5f)), i == 1 ? sign : Plain);
                    Both(Part.Body, 1.4f, 20f, -deep - 0.8f, 3.6f, 21.2f, deep + 0.8f, Of(Kind.Fur, colour));
                    break;
            }
        }

        void BackOn()
        {
            Rgb colour = Dye(Trait.BackColour);
            var hide = Of(Kind.Leather, colour);
            var wood = Of(Kind.Wood, Rgb.Hex("8a5f37"));
            var iron = Of(Kind.Metal, Iron);
            var gold = Of(Kind.Metal, Gold);
            // Behind a cloak there is a little less room.
            float z = -deep - (this[Trait.Cloak] > 0 ? 1.3f : 0.4f);
            void P(float x0, float y0, float out0, float x1, float y1, float out1, Paint paint, params Pic[] pics) => Add(Part.Body, x0, y0, z - out0, x1, y1, z - out1, paint, pics);
            void PP(float x0, float y0, float out0, float x1, float y1, float out1, Paint paint, params Pic[] pics) => Both(Part.Body, x0, y0, z - out0, x1, y1, z - out1, paint, pics);
            void Straps() => PP(chest - 1.8f, 12.6f, -2f * deep - 1.2f, chest - 0.8f, 20.9f, 0f, hide.Darker());
            // Along a line from the right hip to the left shoulder.
            void Slant(float from, float to, float step, float half, float out0, float out1, Paint paint, float side = 1f)
            {
                for (float t = from; t < to - 0.01f; t += step) P(side * (4f - 8f * t) - half, 9f + 13f * t - half, out0, side * (4f - 8f * t) + half, 9f + 13f * t + half, out1, paint);
            }
            switch (this[Trait.Back])
            {
                case 0: return;
                case 1:
                    Straps();
                    P(-3.4f, 12.4f, 0f, 3.4f, 19.6f, 3f, hide);
                    P(-3.6f, 17f, -0.1f, 3.6f, 20.2f, 3.3f, hide.Darker(0.8f), new Pic(Face.Back, "yy|yy", null, 4, ('y', Gold, false)));
                    P(-2.4f, 12.8f, 2.8f, 2.4f, 16f, 4f, hide.Darker(0.88f));
                    break;
                case 2: // For a long way
                    Straps();
                    P(-4.2f, 11.6f, 0f, 4.2f, 21f, 4.2f, hide);
                    P(-4.4f, 18f, -0.1f, 4.4f, 21.8f, 4.5f, hide.Darker(0.8f));
                    P(-5.2f, 21.6f, 0.4f, 5.2f, 24.4f, 3.4f, new Paint(Kind.Cloth, Rgb.Hex("b8543c"), 2, Rgb.Hex("d8c49a")));
                    PP(4f, 12.4f, 0.8f, 5.6f, 16.2f, 3.4f, hide.Darker(0.85f));
                    P(-1.6f, 12.4f, 4f, 1.6f, 16.4f, 5f, Of(Kind.Metal, Rgb.Hex("b5733c")));
                    P(5.4f, 15.8f, 1.6f, 6f, 22f, 2.2f, wood);
                    break;
                case 3:
                    Slant(0.15f, 0.95f, 0.1f, 1.1f, 0f, 2.2f, hide);
                    foreach (float x in new[] { -4.6f, -3.6f, -2.8f })
                    {
                        P(x, 21f, 0.6f, x + 0.35f, 24.4f, 0.95f, wood);
                        P(x - 0.2f, 23.6f, 0.4f, x + 0.55f, 25.4f, 1.1f, Of(Kind.Hair, White));
                    }
                    break;
                case 4: // A barrel
                    Straps();
                    P(-3.2f, 11f, 0.2f, 3.2f, 21f, 6f, wood);
                    PP(3f, 11.6f, 1.2f, 4f, 20.4f, 5f, wood);
                    foreach (float y in new[] { 12.4f, 18.8f }) P(-4.1f, y, 0.1f, 4.1f, y + 0.9f, 6.2f, iron);
                    P(-0.5f, 13.6f, 6f, 0.5f, 14.6f, 7.2f, gold);
                    break;
                case 5: // A basket of ore
                    Straps();
                    P(-3.8f, 11.6f, 0f, 3.8f, 19.6f, 4.6f, new Paint(Kind.Wood, Rgb.Hex("8a5f37"), 4, Rgb.Hex("6b4326")));
                    P(-4f, 19.2f, -0.1f, 4f, 20.2f, 4.8f, wood.Darker());
                    P(-3f, 19.8f, 0.6f, -0.6f, 21.8f, 2.8f, Of(Kind.Rock, Rgb.Hex("6a6a70")));
                    P(-0.2f, 19.8f, 1.8f, 2f, 21.4f, 4f, Of(Kind.Rock, Rgb.Hex("b5733c")));
                    P(1.2f, 19.8f, 0.4f, 2.8f, 22.4f, 1.8f, Of(Kind.Gem, colour));
                    break;
                case 6: // A chest
                    Straps();
                    P(-4f, 12f, 0.2f, 4f, 17f, 5f, wood);
                    P(-4.1f, 16.8f, 0.1f, 4.1f, 19.8f, 5.1f, wood);
                    PP(2.4f, 11.9f, 0f, 3.4f, 20f, 5.3f, gold);
                    P(-0.9f, 15.8f, 5f, 0.9f, 17.8f, 5.6f, gold, new Pic(Face.Back, "K|K", null, null, ('K', Dark, false)));
                    break;
                case 7: // A round shield
                {
                    var face = new Paint(Kind.Wood, colour, 9, Lit(colour, 0.55f));
                    foreach (var (w, h) in new[] { (5.4f, 2.6f), (4.6f, 4.2f), (3f, 5.2f) }) P(-w, 15f - h, 0.2f + h * 0.02f, w, 15f + h, 0.9f + h * 0.02f, face);
                    P(-1.3f, 13.7f, 0.8f, 1.3f, 16.3f, 1.9f, iron);
                    break;
                }
                case 8: // One of a knight
                    P(-4.2f, 13.4f, 0.2f, 4.2f, 20.6f, 1f, Of(Kind.Metal, colour), new Pic(Face.Back, Emblems[this[Trait.CloakEmblem] == 0 ? 8 : this[Trait.CloakEmblem]], null, null, ('#', Gold, false)));
                    P(-3.2f, 11.4f, 0.2f, 3.2f, 13.6f, 1f, Of(Kind.Metal, colour));
                    P(-1.8f, 9.8f, 0.2f, 1.8f, 11.6f, 1f, Of(Kind.Metal, colour));
                    PP(3.9f, 13f, 0.1f, 4.6f, 20.8f, 1.2f, iron);
                    P(-4.6f, 20.2f, 0.1f, 4.6f, 21f, 1.2f, iron);
                    break;
                case 9: // Two swords
                    foreach (float side in new[] { 1f, -1f })
                    {
                        float at = side > 0f ? 0f : 0.7f;
                        Slant(0f, 0.86f, 0.07f, 0.65f, 0.1f + at, 0.7f + at, Of(Kind.Leather, colour), side);
                        P(side * -3.4f - 1.4f, 20.6f, at, side * -3.4f + 1.4f, 21.4f, 0.8f + at, gold);
                        P(side * -4.4f - 0.5f, 21.2f, 0.1f + at, side * -4.4f + 0.5f, 24f, 0.7f + at, wood);
                    }
                    break;
                case 10: // One very large one
                    P(-1.8f, 6.4f, 0.2f, 1.8f, 21f, 1f, Of(Kind.Metal, colour), new Pic(Face.Back, "#|#|#|#|#|#|#|#|#|#|#|#|#|#|#|#|#|#|#|#", null, 3, ('#', colour * 0.7f, false)));
                    P(-1f, 5f, 0.3f, 1f, 6.6f, 0.9f, Of(Kind.Metal, colour));
                    P(-4f, 20.8f, 0f, 4f, 22.2f, 1.2f, gold);
                    P(-0.6f, 22f, 0.2f, 0.6f, 27f, 1f, Of(Kind.Leather, Brown));
                    P(-1f, 26.8f, 0f, 1f, 28.4f, 1.2f, gold);
                    break;
                case 11: // A lute
                    P(-3f, 9.6f, 0.2f, 3f, 15.4f, 2.2f, Of(Kind.Wood, Rgb.Mix(Rgb.Hex("b87838"), colour, 0.35f)), new Pic(Face.Back, ".KKK.|KKKKK|KKKKK|.KKK.", null, null, ('K', Dark, false)));
                    P(-2.2f, 15.2f, 0.2f, 2.2f, 17f, 2f, Of(Kind.Wood, Rgb.Mix(Rgb.Hex("b87838"), colour, 0.35f)));
                    P(-0.6f, 16.8f, 0.6f, 0.6f, 25f, 1.6f, wood.Darker());
                    P(-1.1f, 24.8f, 0.5f, 1.1f, 27.4f, 1.7f, wood.Darker(0.6f));
                    PP(1f, 25.2f, 0.8f, 1.8f, 25.8f, 1.4f, gold);
                    foreach (float x in new[] { -0.35f, 0.2f }) P(x, 10.6f, 2.2f, x + 0.15f, 24.8f, 2.35f, Of(Kind.Plain, White));
                    break;
                case 12: // A book
                    PP(2.6f, 11.8f, -2f * deep - 0.9f, 3.2f, 20.8f, 0f, gold);
                    P(-3.4f, 11.6f, 0.2f, 3.4f, 20.6f, 0.8f, hide);
                    P(-3.1f, 11.9f, 0.7f, 3.2f, 20.3f, 2.4f, new Paint(Kind.Plain, White, 3, White * 0.8f));
                    P(-3.4f, 11.6f, 2.3f, 3.4f, 20.6f, 2.9f, hide, new Pic(Face.Back, Emblems[11], null, null, ('#', Gold, true)));
                    break;
                case 23: // A boiler with a fire in it and two pipes
                    Straps();
                    P(-4.2f, 10.6f, 0.2f, 4.2f, 19.4f, 4.6f, Of(Kind.Metal, colour));
                    P(-3.4f, 19.2f, 0.8f, 3.4f, 20.6f, 4f, Of(Kind.Metal, colour).Darker(0.8f));
                    foreach (float y in new[] { 11.8f, 17.6f }) P(-4.5f, y, 0.1f, 4.5f, y + 0.9f, 4.9f, iron.Darker(0.6f));
                    P(-1.7f, 13.1f, 4.4f, 1.7f, 16.1f, 5.2f, iron.Darker(0.5f));
                    P(-1.1f, 13.6f, 5f, 1.1f, 15.6f, 5.4f, Of(Kind.Glow, Rgb.Hex("ff8a30")));
                    PP(2f, 20.2f, 1.4f, 3.6f, 26.4f, 3f, iron.Darker(0.7f));
                    PP(1.7f, 25.6f, 1.1f, 3.9f, 27f, 3.3f, gold);
                    PP(4f, 12.6f, 1.2f, 5.2f, 13.8f, 2.4f, gold);
                    break;
                case 13: // Bottles of air
                    Straps();
                    PP(0.3f, 10.8f, 0.2f, 3.3f, 19.4f, 3.2f, Of(Kind.Metal, colour));
                    PP(0.9f, 19.2f, 0.8f, 2.7f, 20.4f, 2.6f, Of(Kind.Metal, colour));
                    PP(1.4f, 20.2f, 1.3f, 2.2f, 21.6f, 2.1f, gold);
                    foreach (float y in new[] { 12.6f, 16.8f }) P(-3.5f, y, 0.1f, 3.5f, y + 0.8f, 3.4f, Of(Kind.Leather, Dark));
                    break;
                case 14: // A rocket
                    Straps();
                    PP(0.8f, 11.6f, 0.2f, 3.8f, 20.6f, 3.2f, Of(Kind.Metal, colour));
                    PP(1.4f, 20.4f, 0.8f, 3.2f, 22.4f, 2.6f, Of(Kind.Metal, Red));
                    PP(1.2f, 10.4f, 0.6f, 3.4f, 11.8f, 2.8f, iron);
                    PP(1.5f, 8.8f, 0.9f, 3.1f, 10.6f, 2.5f, Of(Kind.Glow, Fire));
                    PP(3.6f, 11.6f, 1.4f, 5.4f, 14.4f, 2f, Of(Kind.Metal, Red));
                    P(-1f, 13.8f, 0.2f, 1f, 18.4f, 2f, iron, new Pic(Face.Back, "r.|.g", null, 2, ('r', Red, true), ('g', Rgb.Hex("40e060"), true)));
                    break;
                case 15: // The shell of a turtle
                {
                    var shell = new Paint(Kind.Scale, colour, 7, colour * 0.7f);
                    P(-5f, 11f, 0f, 5f, 20.4f, 1.2f, Of(Kind.Leather, Rgb.Hex("d8c48a")));
                    P(-4.6f, 11.4f, 1f, 4.6f, 20f, 2.6f, shell);
                    P(-3.4f, 12.6f, 2.4f, 3.4f, 18.8f, 3.8f, shell);
                    P(-1.8f, 14f, 3.6f, 1.8f, 17.4f, 4.6f, shell);
                    break;
                }
                case 16: // A rod
                    P(3.2f, 8f, 0.2f, 3.8f, 32f, 0.8f, wood);
                    P(2.8f, 12f, 0f, 4.2f, 13.6f, 1.4f, iron);
                    P(3.4f, 24f, 0.4f, 3.55f, 31.8f, 3.4f, Of(Kind.Plain, White));
                    P(3f, 21.6f, 2.6f, 4f, 24.2f, 3.2f, Of(Kind.Scale, colour));
                    P(2.8f, 20.6f, 2.7f, 4.2f, 21.8f, 3.1f, Of(Kind.Scale, colour * 0.8f));
                    break;
                case 17: // A drum
                    Straps();
                    P(-4f, 12f, 0.4f, 4f, 20f, 4.6f, new Paint(Kind.Wood, colour, 8, Gold));
                    P(-4.2f, 19.4f, 0.2f, 4.2f, 20.4f, 4.8f, gold);
                    P(-4.2f, 11.6f, 0.2f, 4.2f, 12.6f, 4.8f, gold);
                    P(-3.6f, 20.2f, 0.8f, 3.6f, 20.7f, 4.2f, Of(Kind.Skin, Rgb.Hex("ecdcb8")));
                    foreach (float x in new[] { -1.8f, 1f }) P(x, 20.4f, 1.6f + x * 0.2f, x + 0.5f, 25f, 2.1f + x * 0.2f, wood);
                    break;
                case 18: // Crystals that grow there
                {
                    var gem = Of(Kind.Gem, colour);
                    foreach (var (x, y, h, r) in new[] { (-2.6f, 14f, 6f, 1f), (0.4f, 12.6f, 9f, 1.3f), (2.8f, 15f, 5f, 0.9f), (-0.8f, 17f, 6.4f, 0.8f), (2f, 11.6f, 3.6f, 0.8f), (-3.4f, 12f, 3f, 0.8f) })
                    {
                        P(x - r, y, -0.4f, x + r, y + h * 0.6f, 1.6f + r, gem);
                        P(x - r * 0.7f, y + h * 0.5f, 1f, x + r * 0.7f, y + h, 2f + r * 1.4f, gem);
                        P(x - r * 0.4f, y + h - 0.2f, 1.6f, x + r * 0.4f, y + h + 0.7f, 1.6f + r, Of(Kind.Glow, Lit(colour)));
                    }
                    break;
                }
                case 19: // A key to wind them up
                    P(-0.6f, 14.4f, -0.2f, 0.6f, 15.6f, 4f, Of(Kind.Metal, colour));
                    PP(0.5f, 13f, 3.4f, 3.6f, 14f, 4.4f, Of(Kind.Metal, colour));
                    PP(0.5f, 16f, 3.4f, 3.6f, 17f, 4.4f, Of(Kind.Metal, colour));
                    PP(2.8f, 13.4f, 3.4f, 3.9f, 16.6f, 4.4f, Of(Kind.Metal, colour));
                    PP(0.4f, 13.4f, 3.4f, 1.2f, 16.6f, 4.4f, Of(Kind.Metal, colour));
                    break;
                case 20: // Three flags
                    foreach (float x in new[] { -3f, 0f, 3f })
                    {
                        float up = x == 0f ? 33f : 31f;
                        P(x - 0.25f, 14f, 0.3f, x + 0.25f, up, 0.8f, wood);
                        P(x - 0.2f, up - 6f, 0.7f, x + 0.2f, up - 0.4f, 4.6f, new Paint(Kind.Cloth, colour, 1, Lit(colour, 0.6f)));
                    }
                    P(-3.6f, 14f, 0f, 3.6f, 15f, 1f, hide);
                    break;
                case 21: // A gnome in a basket
                    Straps();
                    P(-3f, 12f, 0f, 3f, 18f, 4f, new Paint(Kind.Wood, Rgb.Hex("8a5f37"), 4, Rgb.Hex("6b4326")));
                    P(-1.9f, 17.6f, 0.6f, 1.9f, 21.4f, 3.6f, Of(Kind.Skin, Rgb.Hex("dfa479")), new Pic(Face.Back, "KK..KK|KK..KK|..pp..|bbbbbb|bbbbbb", null, 1, ('K', Dark, false), ('p', Rose, false), ('b', White, false)));
                    P(-2.2f, 21f, 0.3f, 2.2f, 22.4f, 3.9f, Of(Kind.Cloth, colour));
                    P(-1.6f, 22.2f, 0.8f, 1.6f, 24.2f, 3.3f, Of(Kind.Cloth, colour));
                    P(-0.9f, 24f, 1.4f, 0.9f, 26f, 2.8f, Of(Kind.Cloth, colour));
                    break;
                case 22: // A pickaxe as large as they are
                    Slant(0f, 1f, 0.06f, 0.55f, 0.3f, 1.2f, wood);
                    P(-7f, 20.6f, 0.2f, -1f, 22.4f, 1.4f, Of(Kind.Metal, colour));
                    P(-8.6f, 19f, 0.3f, -6.6f, 21.4f, 1.3f, Of(Kind.Metal, Lit(colour)));
                    P(-1.6f, 22f, 0.3f, 0.6f, 24.4f, 1.3f, Of(Kind.Metal, Lit(colour)));
                    break;
            }
        }
    }
}
