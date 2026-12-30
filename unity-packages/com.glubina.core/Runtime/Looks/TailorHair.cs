using System;

namespace Glubina.Core
{
    public sealed partial class Tailor
    {
        Rgb HairColour => Dye(Trait.HairColour);

        Paint HairPaint()
        {
            Rgb second = Dye(Trait.HairSecond);
            int mix = this[Trait.HairMix];
            // None, tips, roots, strands, halves, from one to the other, rainbow, glowing strands, one lock in front.
            int pattern = mix == 0 || mix == 8 ? 0 : mix == 4 ? 9 : mix == 5 ? Patterns.Hair + 1 : mix == 6 ? 19 : Patterns.Hair + mix;
            if (mix == 5) return new Paint(Kind.Hair, Rgb.Mix(HairColour, second, 0.5f), Patterns.Hair + 1, second);
            return new Paint(Kind.Hair, HairColour, pattern, second);
        }

        /// <summary>0 leaves the hair alone, 1 lies on top of it, 2 hides all but what hangs down.</summary>
        int Cover
        {
            get
            {
                if (Wears(Slot.Helm)) return 2;
                switch (this[Trait.Hat])
                {
                    case 0:
                    case 7:
                    case 8:
                    case 33:
                    case 34:
                    case 35:
                    case 41:
                    case 46: return 0;
                    case 3:
                    case 4:
                    case 5:
                    case 6:
                    case 15:
                    case 19:
                    case 24:
                    case 29:
                    case 30:
                    case 31:
                    case 32:
                    case 36:
                    case 37:
                    case 38:
                    case 39:
                    case 42: return 2;
                    default: return 1;
                }
            }
        }

        /// <summary>Hair on the head, counted from the nape. A hat presses it down or hides it.</summary>
        void H(float x0, float y0, float z0, float x1, float y1, float z1, Paint other = null)
        {
            int cover = Cover;
            if (cover == 2 && y1 > 3.6f)
            {
                if (y0 > 1.6f) return;
                y1 = 3.6f;
            }
            else if (cover == 1)
            {
                if (y0 > 7.2f) return;
                y1 = Math.Min(y1, 7.7f);
                x0 = Math.Max(x0, -4.7f);
                x1 = Math.Min(x1, 4.7f);
                if (y1 > 5f) (z0, z1) = (Math.Max(z0, -4.8f), Math.Min(z1, 4.6f));
                if (x1 - x0 < 0.2f || z1 - z0 < 0.2f) return;
            }
            Top(x0, y0, z0, x1, y1, z1, other ?? Strand((x0 + x1) / 2f, z0));
        }

        Paint Strand(float x, float z)
        {
            int mix = this[Trait.HairMix];
            if (mix == 4 && Math.Abs(x) > 1.2f) return new Paint(Kind.Hair, x > 0f ? Dye(Trait.HairSecond) : HairColour);
            return mix == 8 && z > 2.5f && Math.Abs(x) < 4.4f ? new Paint(Kind.Hair, Dye(Trait.HairSecond)) : hair;
        }

        void HH(float x0, float y0, float z0, float x1, float y1, float z1, Paint other = null)
        {
            H(x0, y0, z0, x1, y1, z1, other);
            H(-x1, y0, z0, -x0, y1, z1, other);
        }

        /// <summary>What swings behind the head.</summary>
        void Swing(float x0, float y0, float z0, float x1, float y1, float z1, Paint other = null)
        {
            // Under a hat that goes down to the neck there is nothing to see of it.
            switch (this[Trait.Hat])
            {
                case 5:
                case 19:
                case 30:
                case 31:
                case 36:
                case 37:
                case 42: return;
            }
            Add(Part.Mane, x0, Nape + y0, z0, x1, Nape + y1, z1, other ?? Strand((x0 + x1) / 2f, z0));
        }

        void Swings(float x0, float y0, float z0, float x1, float y1, float z1, Paint other = null)
        {
            Swing(x0, y0, z0, x1, y1, z1, other);
            Swing(-x1, y0, z0, -x0, y1, z1, other);
        }

        /// <summary>A cut by its lower edges: behind, at the sides and over the eyes; from what height nothing is there.</summary>
        void Crop(float back, float side, float fringe, float top = 8.8f)
        {
            float w = this[Trait.FaceShape] == 1 ? 4.65f : 4.3f;
            H(-w, 7.3f, -4.35f, w, top, 4.3f);
            H(-w, back, -4.45f, w, 7.6f, -3f);
            if (side < 8f) HH(w - 0.75f, side, -3.4f, w, 7.6f, 0.9f);
            if (side < 8f) HH(w - 0.7f, Math.Max(side, 5f), 0.7f, w, 7.6f, 2.6f);
            if (fringe < 8f) H(-w, fringe, 3.6f, w, 8f, 4.55f);
        }

        void HairOn()
        {
            Rgb band = Dye(Trait.HairSecond);
            var ribbon = new Paint(Kind.Cloth, this[Trait.HairMix] == 0 ? Red : band);
            switch (this[Trait.Hair])
            {
                case 0: break;
                case 1: // Stubble
                    H(-4.12f, 7.4f, -4.12f, 4.12f, 8.15f, 4.12f, new Paint(Kind.Hair, Rgb.Mix(skin.Colour, HairColour, 0.65f)));
                    H(-4.12f, 3.4f, -4.12f, 4.12f, 7.6f, -3.4f, new Paint(Kind.Hair, Rgb.Mix(skin.Colour, HairColour, 0.65f)));
                    HH(3.5f, 5f, -3.6f, 4.12f, 7.6f, 1.6f, new Paint(Kind.Hair, Rgb.Mix(skin.Colour, HairColour, 0.65f)));
                    break;
                case 2: // Short
                    Crop(3f, 4.6f, 6.6f);
                    H(-3f, 8.6f, -3.4f, 3.4f, 9.4f, 3.6f);
                    break;
                case 3: // Hedgehog
                    Crop(3.2f, 5.2f, 7.2f, 8.6f);
                    for (int x = -2; x <= 2; x++)
                    for (int z = -2; z <= 2; z++) H(x * 1.7f - 0.6f, 8.4f, z * 1.7f - 0.6f, x * 1.7f + 0.6f, 9.4f + ((x * 7 + z * 5) & 3) * 0.28f, z * 1.7f + 0.6f);
                    break;
                case 4: // Parted at the side
                    Crop(2.6f, 4.4f, 8.2f, 8.7f);
                    H(-4.4f, 8.2f, -3.8f, 1.6f, 9.6f, 4.5f);
                    H(1.4f, 8f, -3.8f, 4.5f, 9f, 4.4f);
                    H(-4.5f, 6f, 3.4f, -0.6f, 9f, 4.8f);
                    H(-0.8f, 7f, 3.5f, 1.8f, 9.1f, 4.7f);
                    break;
                case 5: // Bob
                    Crop(0.3f, 0.6f, 6.2f, 9f);
                    HH(3.7f, 0.4f, 0.6f, 4.6f, 7.6f, 3.2f);
                    H(-4.6f, 0.1f, -4.8f, 4.6f, 3f, -3.2f);
                    break;
                case 6: // Long
                    Crop(-1f, 1f, 6.8f, 9f);
                    HH(3.6f, -2.4f, -0.2f, 4.6f, 7.6f, 2.4f);
                    Swing(-4.4f, -7f, -5.2f, 4.4f, 4.6f, -4f);
                    Swing(-3.7f, -8.4f, -5.1f, 3.7f, -6.6f, -4.1f);
                    break;
                case 7: // Pony tail
                    Crop(3f, 4.6f, 7f, 8.9f);
                    Swing(-1.2f, 5.2f, -5.4f, 1.2f, 7.4f, -4.2f, ribbon);
                    Swing(-1.5f, 1.4f, -7.2f, 1.5f, 6.8f, -5.2f);
                    Swing(-1.2f, -2.6f, -7f, 1.2f, 2f, -5.4f);
                    break;
                case 8: // Two tails
                    Crop(3f, 5f, 6.4f, 8.9f);
                    HH(4.2f, 5.4f, -1.8f, 5.2f, 7.6f, 0.2f, ribbon);
                    HH(4.8f, 1f, -2.2f, 6.8f, 7.2f, 0.4f);
                    HH(5f, -2.4f, -1.9f, 6.5f, 1.4f, 0.1f);
                    break;
                case 9: // Two braids in front
                    Crop(1.4f, 2.6f, 6.8f, 8.9f);
                    for (int i = 0; i < 5; i++) HH(3.1f + (i & 1) * 0.15f, 1.4f - i * 1.5f, 2.6f, 4.9f - (i & 1) * 0.15f, 3f - i * 1.5f, 4.4f);
                    HH(3.3f, -6f, 2.8f, 4.7f, -5.2f, 4.2f, ribbon);
                    break;
                case 10: // One long braid
                    Crop(2.4f, 4f, 6.6f, 8.9f);
                    for (int i = 0; i < 7; i++) Swing(-1.5f + (i & 1) * 0.2f, 2.6f - i * 1.7f, -6f + (i & 1) * 0.2f, 1.5f - (i & 1) * 0.2f, 4.4f - i * 1.7f, -4.2f);
                    Swing(-1f, -9f, -5.7f, 1f, -7.4f, -4.5f, ribbon);
                    Swing(-1.2f, -10.4f, -5.9f, 1.2f, -8.8f, -4.4f);
                    break;
                case 11: // Bun
                    Crop(3f, 4.6f, 7.4f, 8.7f);
                    H(-1.8f, 8f, -4.4f, 1.8f, 11.2f, -0.9f);
                    H(-2f, 8.4f, -4.6f, 2f, 9.2f, -0.7f, ribbon);
                    break;
                case 12: // Two buns
                    Crop(3f, 4.6f, 6.4f, 8.8f);
                    HH(1.8f, 8f, -2.2f, 4.8f, 11f, 0.8f);
                    HH(1.6f, 8.3f, -2.4f, 5f, 9f, 1f, ribbon);
                    break;
                case 13: // Mohawk
                    H(-1f, 7.6f, -4.6f, 1f, 11.4f, 4.4f);
                    H(-1f, 3f, -5.6f, 1f, 10.4f, -3.6f);
                    H(-0.9f, 11.2f, -3.6f, 0.9f, 12.6f, 3.4f);
                    break;
                case 14: // Spikes
                    H(-1.2f, 7.6f, -4.4f, 1.2f, 8.8f, 4.3f);
                    for (int i = 0; i < 5; i++)
                    {
                        float z = -4.4f + i * 1.9f;
                        H(-0.8f, 8.4f, z, 0.8f, 11.2f, z + 1.5f);
                        H(-0.45f, 11f, z + 0.35f, 0.45f, 13.6f, z + 1.15f);
                    }
                    H(-0.8f, 4f, -6.2f, 0.8f, 5.6f, -3.8f);
                    H(-0.8f, 6.4f, -6.6f, 0.8f, 8f, -3.8f);
                    break;
                case 15: // Afro
                    H(-5.8f, 5f, -5.8f, 5.8f, 11.6f, 3.6f);
                    H(-4.8f, 11.4f, -4.8f, 4.8f, 13f, 3f);
                    H(-5f, 2.4f, -6.4f, 5f, 10.6f, -3f);
                    HH(4f, 3f, -4.6f, 6.4f, 10f, 1.8f);
                    H(-4.6f, 6.6f, 3.2f, 4.6f, 11f, 4.9f);
                    break;
                case 16: // Curls
                    Crop(1.6f, 3.4f, 7f, 8.9f);
                    for (int i = 0; i < 26; i++)
                    {
                        float a = i * 2.4f, y = 3f + i % 13 * 0.55f, r = y > 7f ? 3.4f : 4.4f, x = (float)Math.Sin(a) * r, z = (float)Math.Cos(a) * r;
                        if (z > 2f && y < 7f) z = -z;
                        H(x - 1f, y, z - 1f, x + 1f, y + 2f, z + 1f);
                    }
                    break;
                case 17: // Dreads
                    Crop(4f, 5f, 7.2f, 9f);
                    for (int i = -2; i <= 2; i++) Swing(i * 1.7f - 0.55f, -4.6f + (i & 1) * 1.6f, -5.4f, i * 1.7f + 0.55f, 5f, -4.2f);
                    for (int i = 0; i < 3; i++) HH(4.1f, -2.4f + i * 1.3f, -3.4f + i * 1.7f, 5.1f, 7f, -2.3f + i * 1.7f);
                    Swing(-3.9f, -1.2f, -5.55f, -2.9f, -0.4f, -4.05f, new Paint(Kind.Metal, Gold));
                    Swing(1.2f, -2f, -5.55f, 2.2f, -1.2f, -4.05f, new Paint(Kind.Metal, Gold));
                    break;
                case 18: // Shaved sides
                    H(-4.1f, 4f, -4.12f, 4.1f, 7.6f, -3.2f, new Paint(Kind.Hair, Rgb.Mix(skin.Colour, HairColour, 0.6f)));
                    HH(3.4f, 5f, -3.4f, 4.12f, 7.6f, 1.4f, new Paint(Kind.Hair, Rgb.Mix(skin.Colour, HairColour, 0.6f)));
                    H(-3.2f, 7.6f, -4.4f, 3.6f, 9.6f, 4.4f);
                    H(1f, 6.2f, 3.4f, 4.6f, 9.4f, 4.9f);
                    H(3.2f, 7f, -2f, 4.7f, 9.2f, 4.2f);
                    break;
                case 19: // Topknot
                    H(-4.1f, 3.4f, -4.12f, 4.1f, 7.6f, -3.2f);
                    HH(3.4f, 4.6f, -3.4f, 4.15f, 7.6f, 0.6f);
                    H(-2.4f, 7.7f, -4.2f, 2.4f, 8.5f, 0.6f);
                    H(-0.9f, 8.3f, -3.6f, 0.9f, 10.2f, -1.6f, ribbon);
                    H(-1.2f, 10f, -4f, 1.2f, 11.4f, -0.8f);
                    break;
                case 20: // Tonsure
                    H(-4.3f, 4.4f, -4.4f, 4.3f, 7.4f, -3.2f);
                    HH(3.6f, 4.8f, -3.4f, 4.35f, 7.4f, 3.6f);
                    H(-4.3f, 6.2f, 3.6f, 4.3f, 7.4f, 4.4f);
                    break;
                case 21: // Only a wreath of it is left
                    H(-4.5f, 2.8f, -4.8f, 4.5f, 5.6f, -3.4f);
                    HH(3.7f, 3.6f, -3.6f, 4.9f, 5.8f, -0.4f);
                    H(-0.3f, 7.9f, -0.6f, 0.1f, 10f, -0.2f);
                    H(0.6f, 7.9f, 0.6f, 1f, 9.4f, 1f);
                    break;
                case 22: // Over one eye
                    Crop(1f, 2.6f, 8.2f, 9f);
                    H(-0.6f, 2.8f, 3.6f, 4.6f, 9.2f, 4.9f);
                    H(-4.4f, 6.8f, 3.6f, -0.4f, 9f, 4.7f);
                    HH(3.7f, 1.2f, 0.4f, 4.7f, 7.6f, 2.8f);
                    break;
                case 23: // Pompadour
                    Crop(2.6f, 3.4f, 8.4f, 8.8f);
                    H(-3.4f, 7.8f, 0.4f, 3.4f, 11.4f, 5.6f);
                    H(-2.8f, 8.6f, 5.2f, 2.8f, 10.8f, 6.6f);
                    H(-3f, 8.6f, -3.8f, 3f, 10.4f, 0.8f);
                    HH(3.7f, 1.6f, 0.4f, 4.4f, 5f, 1.8f);
                    break;
                case 24: // After the blast
                    Crop(3f, 4f, 8.4f, 8.8f);
                    for (int i = 0; i < 18; i++)
                    {
                        float a = i * 2.4f, y = 4f + i % 6 * 1.2f, r = 5.6f - Math.Abs(y - 7f) * 0.3f, x = (float)Math.Sin(a) * r, z = (float)Math.Cos(a) * r - 1.2f;
                        if (z > 2.4f && y < 8f) continue;
                        H(x * 0.55f, y, z * 0.55f, x * 1.25f, y + 1.1f, z * 1.25f + 0.6f);
                    }
                    for (int i = 0; i < 6; i++) H(-3.8f + i * 1.4f, 8.6f, -2.6f + (i * 5 & 3), -2.8f + i * 1.4f, 11f + (i * 3 & 3) * 0.6f, -1.6f + (i * 5 & 3));
                    break;
                case 25: // Mullet
                    Crop(-0.6f, 4.8f, 6.8f, 9f);
                    H(-4.5f, -1.4f, -5.2f, 4.5f, 2.6f, -3.8f);
                    Swing(-3.6f, -3.8f, -5.3f, 3.6f, 0f, -4.2f);
                    H(-2.6f, 8.8f, -2.4f, 2.8f, 9.7f, 3.8f);
                    break;
                case 26: // Under a bowl
                    H(-4.8f, 7.4f, -4.8f, 4.8f, 9f, 4.8f);
                    H(-4.9f, 5.2f, -4.9f, 4.9f, 7.8f, -3f);
                    HH(3.7f, 5.2f, -3.4f, 4.9f, 7.8f, 3.6f);
                    H(-4.9f, 5.8f, 3.6f, 4.9f, 7.8f, 4.9f);
                    break;
                case 27: // Waves to the shoulders
                    Crop(0f, 1f, 8.2f, 9f);
                    HH(1.2f, 7f, 3.6f, 4.6f, 9.1f, 4.8f);
                    for (int i = 0; i < 4; i++) HH(3.6f + (i & 1) * 0.5f, 5f - i * 2f, -1.4f, 4.7f + (i & 1) * 0.5f, 7.1f - i * 2f, 3.4f);
                    for (int i = 0; i < 4; i++) H(-4.7f, 4.6f - i * 1.9f, -4.7f - (i & 1) * 0.6f, 4.7f, 6.6f - i * 1.9f, -3.4f);
                    break;
                case 28: // A hero of cartoons
                    Crop(2f, 4f, 7.2f, 9f);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = -3.9f + i * 2.05f;
                        H(x, 5.4f + (i & 1) * 0.9f, 3.8f, x + 1.5f, 8.8f, 5f);
                        H(x - 0.3f + i * 0.2f, 8.6f, -1f, x + 1.6f + i * 0.2f, 11.2f + (i & 1) * 1.6f, 1.6f);
                        H(x, 8.4f, -4.4f, x + 1.7f, 10.4f + ((i + 1) & 1) * 1.5f, -1.6f);
                    }
                    HH(4f, 5.6f, -3.4f, 5.8f, 7.6f, -1f);
                    HH(4f, 7.4f, -2f, 6.2f, 9f, 0.6f);
                    H(-3f, 3f, -6.4f, 3f, 5.4f, -4f);
                    H(-2f, 6f, -7f, 2f, 8.4f, -4f);
                    break;
                case 29: // Palm
                    Crop(3.4f, 5f, 7.4f, 8.7f);
                    H(-0.9f, 8.4f, -1f, 0.9f, 10.6f, 0.8f, ribbon);
                    H(-0.7f, 10.4f, -0.8f, 0.7f, 13f, 0.6f);
                    HH(0.4f, 11.8f, -0.8f, 2.8f, 12.8f, 0.6f);
                    HH(2.4f, 10.4f, -0.7f, 3.4f, 12.4f, 0.5f);
                    H(-0.7f, 11.8f, 0.4f, 0.7f, 12.8f, 3f);
                    H(-0.7f, 10.2f, 2.6f, 0.7f, 12.4f, 3.6f);
                    break;
                case 30: // Of fire
                {
                    var hot = new Paint(Kind.Glow, HairColour);
                    var core = new Paint(Kind.Glow, Rgb.Mix(HairColour, new Rgb(1f, 1f, 0.8f), 0.55f));
                    H(-4.3f, 7.4f, -4.4f, 4.3f, 9f, 4.3f, hot);
                    H(-4.3f, 3.4f, -4.7f, 4.3f, 7.8f, -3.2f, hot);
                    HH(3.7f, 5.4f, -3.4f, 4.6f, 7.8f, 1.6f, hot);
                    for (int i = 0; i < 9; i++)
                    {
                        float x = -3.6f + i % 3 * 2.6f, z = -3.6f + i / 3 * 2.6f, up = 11.2f + ((i * 5) & 3) * 0.9f;
                        H(x, 8.8f, z, x + 2f, up, z + 2f, hot);
                        H(x + 0.5f, up - 0.4f, z + 0.5f, x + 1.5f, up + 1.4f, z + 1.5f, core);
                    }
                    break;
                }
                case 31: // Leaves
                {
                    var green = new Paint(Kind.Fur, HairColour);
                    H(-4.6f, 7.2f, -4.6f, 4.6f, 9.6f, 4.4f, green);
                    H(-4.7f, 2.4f, -5f, 4.7f, 7.8f, -3.2f, green);
                    HH(3.7f, 3.4f, -3.6f, 5f, 7.8f, 2f, green);
                    H(-3.4f, 9.2f, -3.6f, 2.8f, 10.8f, 2.8f, green);
                    foreach (var (x, y, z) in new[] { (-3.4f, 9.3f, 2.4f), (2.2f, 9.3f, -1f), (4.4f, 5.6f, 0f), (-4.9f, 6.4f, -2f), (0.2f, 10.6f, -2f), (3f, 9.3f, 3f) })
                    {
                        H(x, y, z, x + 1.3f, y + 0.8f, z + 1.3f, new Paint(Kind.Plain, band));
                        H(x + 0.4f, y + 0.6f, z + 0.4f, x + 0.9f, y + 1.1f, z + 0.9f, new Paint(Kind.Plain, Gold));
                    }
                    break;
                }
                case 32: // Mushrooms
                {
                    Crop(3f, 4.8f, 7.2f, 8.6f);
                    var stalk = new Paint(Kind.Skin, "e8dcc4");
                    var cap = new Paint(Kind.Skin, band, 6, White);
                    foreach (var (x, z, up, r) in new[] { (-2f, 1f, 3f, 1.7f), (1.6f, -1.4f, 4.4f, 2.1f), (2.6f, 2.4f, 1.8f, 1.2f), (-2.6f, -2.8f, 2.2f, 1.3f) })
                    {
                        H(x - 0.5f, 8.3f, z - 0.5f, x + 0.5f, 8.4f + up, z + 0.5f, stalk);
                        H(x - r, 8.2f + up, z - r, x + r, 9f + up, z + r, cap);
                        H(x - r * 0.65f, 8.8f + up, z - r * 0.65f, x + r * 0.65f, 9.8f + up, z + r * 0.65f, cap);
                    }
                    break;
                }
                case 33: // Crystals
                {
                    var gem = new Paint(Kind.Gem, HairColour);
                    var bright = new Paint(Kind.Glow, Rgb.Mix(HairColour, new Rgb(1f, 1f, 1f), 0.4f));
                    H(-4.2f, 7.4f, -4.3f, 4.2f, 8.6f, 4f, gem);
                    H(-4.2f, 3.6f, -4.4f, 4.2f, 7.6f, -3.4f, gem);
                    foreach (var (x, z, up, r) in new[] { (-2.4f, 0.6f, 3.4f, 1f), (0f, -1f, 5.6f, 1.2f), (2.4f, 0.8f, 3f, 0.9f), (-1f, 2.6f, 2f, 0.8f), (1.6f, -3f, 4f, 1f), (-2.8f, -2.8f, 2.8f, 0.9f), (1.4f, 3f, 1.6f, 0.7f) })
                    {
                        H(x - r, 8.4f, z - r, x + r, 8.4f + up, z + r, gem);
                        H(x - r * 0.5f, 8.2f + up, z - r * 0.5f, x + r * 0.5f, 9f + up, z + r * 0.5f, bright);
                    }
                    break;
                }
                case 34: // Tentacles
                {
                    var wet = new Paint(Kind.Skin, HairColour, 6, HairColour * 0.7f);
                    H(-4.4f, 7f, -4.6f, 4.4f, 10.4f, 4.3f, wet);
                    H(-3.6f, 10.2f, -4f, 3.6f, 11.6f, 3f, wet);
                    for (int i = 0; i < 4; i++) Swing(-4.2f + i * 2.2f, -3f - (i * 3 & 3), -5.6f, -2.6f + i * 2.2f, 7.4f, -4.3f, wet);
                    HH(4f, -1.6f, -3.4f, 5.4f, 7.4f, -1.8f, wet);
                    HH(4f, 0.6f, -1f, 5.3f, 7.4f, 0.6f, wet);
                    HH(4.8f, -2.4f, -3.2f, 6.4f, -1f, -2f, wet);
                    break;
                }
                case 35: // A crown of braids
                    Crop(3f, 4.6f, 7.6f, 8.8f);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * (float)Math.PI / 6f, x = (float)Math.Sin(a) * 4f, z = (float)Math.Cos(a) * 4f, up = (i & 1) * 0.25f;
                        H(x - 1.15f, 7.8f + up, z - 1.15f, x + 1.15f, 9.8f + up, z + 1.15f);
                    }
                    break;
                case 36: // One curl
                    H(-0.6f, 7.8f, 1.6f, 0.6f, 9.4f, 2.8f);
                    H(-0.6f, 9.2f, 2.2f, 0.6f, 10.6f, 4.4f);
                    H(-0.6f, 8.2f, 3.8f, 0.6f, 9.6f, 5.2f);
                    break;
                case 37: // The wig of a judge
                {
                    var wig = new Paint(Kind.Hair, Rgb.Mix(HairColour, White, 0.15f));
                    H(-4.6f, 7.2f, -4.6f, 4.6f, 9.8f, 4.5f, wig);
                    H(-4.6f, 0f, -5f, 4.6f, 7.6f, -3f, wig);
                    for (int i = 0; i < 5; i++) HH(3.6f, 5.6f - i * 1.8f, -2.6f, 5.8f, 7.2f - i * 1.8f, 1.8f, wig);
                    for (int i = 0; i < 3; i++) H(-3.9f + i * 2.7f, 9.4f, -3f, -1.5f + i * 2.7f, 11f, 3.4f, wig);
                    break;
                }
                case 38: // A nest
                {
                    var straw = new Paint(Kind.Hair, HairColour);
                    Crop(2.8f, 4.4f, 7f, 8.8f);
                    H(-4.8f, 8.4f, -4.8f, 4.8f, 10f, -2.8f, straw);
                    H(-4.8f, 8.4f, 2.4f, 4.8f, 10f, 4.4f, straw);
                    HH(2.8f, 8.4f, -3f, 4.8f, 10.2f, 2.6f, straw);
                    foreach (var (x, z) in new[] { (-1.4f, -0.8f), (0.9f, 0.6f) }) H(x - 0.9f, 8.6f, z - 0.9f, x + 0.9f, 10.8f, z + 0.9f, new Paint(Kind.Plain, Rgb.Mix(band, White, 0.6f)));
                    H(-1f, 10f, -2.6f, 1f, 12f, -0.8f, new Paint(Kind.Fur, "f0d050"));
                    H(-0.3f, 10.8f, -0.9f, 0.3f, 11.3f, -0.2f, new Paint(Kind.Plain, "e88a30"));
                    break;
                }
                case 39: // A cloud
                {
                    var puff = new Paint(Kind.Fur, Rgb.Mix(HairColour, White, 0.35f));
                    H(-5f, 7f, -5f, 5f, 10.4f, 4.6f, puff);
                    H(-4.7f, 3.6f, -5.4f, 4.7f, 7.4f, -3.2f, puff);
                    HH(3.4f, 5.4f, -3.8f, 6f, 9f, 1.8f, puff);
                    H(-4f, 10f, -3.6f, 1.6f, 12.4f, 2.6f, puff);
                    H(0.6f, 10f, -4.4f, 4.6f, 11.6f, 1.4f, puff);
                    break;
                }
                case 40: // To one side
                    Crop(2.8f, 4.6f, 8.2f, 8.9f);
                    H(-4.4f, 6.8f, 3.5f, 4.4f, 9f, 4.7f);
                    H(3.8f, -4f, -1.6f, 5.6f, 7.4f, 2.6f);
                    H(4f, -6f, -0.9f, 5.3f, -3.6f, 1.9f);
                    H(3.6f, 0.6f, -1.8f, 5.8f, 1.6f, 2.8f, ribbon);
                    break;
                case 41: // Down to the knees
                    Crop(-1f, 0f, 6.6f, 9.2f);
                    HH(3.6f, -5f, -0.6f, 4.8f, 7.6f, 2.8f);
                    Swing(-4.8f, -9f, -5.6f, 4.8f, 4.6f, -4f);
                    Swing(-4.2f, -14.4f, -5.5f, 4.2f, -8.6f, -4.1f);
                    break;
            }
        }

        void Beard(float x0, float y0, float z0, float x1, float y1, float z1, Paint other = null) => Add(Part.Jaw, x0, Nape + y0, z0, x1, Nape + y1, z1, other ?? beard);
        void Beards(float x0, float y0, float z0, float x1, float y1, float z1, Paint other = null) => Both(Part.Jaw, x0, Nape + y0, z0, x1, Nape + y1, z1, other ?? beard);

        void BeardOn()
        {
            var ring = new Paint(Kind.Metal, Gold);
            float w = this[Trait.FaceShape] == 2 || this[Trait.FaceShape] == 4 ? 3.8f : this[Trait.FaceShape] == 1 || this[Trait.FaceShape] == 3 ? 4.55f : 4.2f;
            void Sides(float up = 4.6f) => Beards(w - 0.7f, 0f, -0.4f, w, up, 3.6f);
            switch (this[Trait.Beard])
            {
                case 0: break;
                case 1: // Stubble
                {
                    var thin = new Paint(Kind.Hair, Rgb.Mix(skin.Colour, beard.Colour, 0.5f));
                    Beard(-w + 0.1f, -0.1f, 3.4f, w - 0.1f, 0.9f, 4.12f, thin);
                    Beards(2.4f, 0.8f, 3.4f, w - 0.1f, 2f, 4.1f, thin);
                    Beards(w - 0.6f, 0f, 0f, w - 0.08f, 3.4f, 3.6f, thin);
                    break;
                }
                case 2: // Short and full
                    Sides();
                    Beard(-w, -0.7f, 2.8f, w, 0.9f, 4.7f);
                    Beards(2f, 0.7f, 3.4f, w, 2.2f, 4.6f);
                    break;
                case 3: // Full
                    Sides();
                    Beard(-w, -2f, 2.6f, w, 0.9f, 5.1f);
                    Beards(1.9f, 0.7f, 3.4f, w, 2.5f, 4.9f);
                    Beard(-3f, -3f, 2.8f, 3f, -1.8f, 4.9f);
                    break;
                case 4: // To the belt
                    Sides();
                    Beard(-w, -2.6f, 2.7f, w, 0.9f, 5.2f);
                    Beards(1.9f, 0.7f, 3.4f, w, 2.5f, 5f);
                    Beard(-3.2f, -5.6f, 2.8f, 3.2f, -2.4f, 5.1f);
                    Beard(-2.2f, -8f, 2.9f, 2.2f, -5.4f, 4.9f);
                    Beard(-1.2f, -9.4f, 3f, 1.2f, -7.8f, 4.7f);
                    break;
                case 5: // Goatee
                    Beard(-1.5f, -1.4f, 3.4f, 1.5f, 0.9f, 4.9f);
                    Beard(-0.9f, -2.6f, 3.6f, 0.9f, -1.2f, 4.8f);
                    break;
                case 6: // Two braids
                    Sides();
                    Beard(-w, -1f, 2.8f, w, 0.9f, 5f);
                    Beards(1.9f, 0.7f, 3.4f, w, 2.4f, 4.8f);
                    for (int i = 0; i < 3; i++) Beards(1f + (i & 1) * 0.1f, -2.4f - i * 1.4f, 3.2f, 2.8f - (i & 1) * 0.1f, -0.9f - i * 1.4f, 4.9f);
                    Beards(1.1f, -5.7f, 3.3f, 2.7f, -5f, 4.8f, ring);
                    break;
                case 7: // One braid with a ring
                    Sides();
                    Beard(-w, -1f, 2.8f, w, 0.9f, 5f);
                    Beards(1.9f, 0.7f, 3.4f, w, 2.4f, 4.8f);
                    for (int i = 0; i < 4; i++) Beard(-1.5f + (i & 1) * 0.2f, -2.6f - i * 1.5f, 3f, 1.5f - (i & 1) * 0.2f, -0.9f - i * 1.5f, 5f);
                    Beard(-1.5f, -4.2f, 2.9f, 1.5f, -3.5f, 5.1f, ring);
                    Beard(-0.9f, -8.6f, 3.2f, 0.9f, -7f, 4.8f);
                    break;
                case 8: // Whiskers
                    Beards(w - 0.7f, 1.2f, -0.8f, w + 0.3f, 5f, 3.2f);
                    Beards(w - 1.3f, 0.6f, 2.6f, w + 0.4f, 3f, 4.6f);
                    break;
                case 9: // Round the chin only
                    Sides(3.4f);
                    Beard(-w, -0.9f, 2.4f, w, 0.35f, 4.5f);
                    break;
                case 10: // Fork
                    Sides();
                    Beard(-w, -1.2f, 2.8f, w, 0.9f, 5f);
                    Beards(1.9f, 0.7f, 3.4f, w, 2.4f, 4.8f);
                    Beards(0.9f, -3.6f, 3f, 3.2f, -1f, 4.9f);
                    Beards(1.8f, -5.4f, 3.2f, 3.6f, -3.4f, 4.7f);
                    break;
                case 11: // Square, as kings of old had it
                    Sides();
                    Beard(-3.4f, -5f, 3f, 3.4f, 0.9f, 5.2f);
                    Beards(1.9f, 0.7f, 3.4f, w, 2.4f, 4.9f);
                    foreach (float y in new[] { -4f, -2.4f, -0.8f }) Beard(-3.5f, y, 2.9f, 3.5f, y + 0.5f, 5.3f, beard.Darker(0.6f));
                    break;
                case 12: // Under the lip
                    Beard(-0.6f, -0.2f, 3.6f, 0.6f, 0.9f, 4.5f);
                    break;
                case 13: // Sea foam: curls
                    Sides();
                    for (int i = 0; i < 11; i++) Beard(-4.1f + i % 4 * 2f + i / 4 * 0.8f, -0.6f - i / 4 * 1.7f, 3f, -2.1f + i % 4 * 2f + i / 4 * 0.8f, 1.3f - i / 4 * 1.7f, 5.2f - (i & 1) * 0.3f);
                    break;
                case 14: // Moss
                {
                    var moss = new Paint(Kind.Fur, Rgb.Mix(beard.Colour, Leaf, 0.75f));
                    Beards(w - 0.7f, 0f, -0.4f, w, 4.2f, 3.6f, moss);
                    Beard(-w, -1.6f, 2.8f, w, 0.9f, 5f, moss);
                    foreach (float x in new[] { -3.4f, -1.2f, 0.8f, 2.6f }) Beard(x, -3.8f + Math.Abs(x) * 0.4f, 3.2f, x + 1f, -1.2f, 4.7f, moss);
                    Beard(1.4f, -0.8f, 4.8f, 2.4f, 0.2f, 5.4f, new Paint(Kind.Plain, "e8a0c0"));
                    break;
                }
                case 15: // Of fire
                {
                    var hot = new Paint(Kind.Glow, beard.Colour);
                    Beards(w - 0.7f, 0f, -0.4f, w, 4.2f, 3.6f, hot);
                    Beard(-w, -1.2f, 2.8f, w, 0.9f, 5f, hot);
                    foreach (float x in new[] { -3.6f, -1.8f, 0f, 1.8f }) Beard(x, -4.4f + Math.Abs(x + 0.9f) * 0.8f, 3.2f, x + 1.8f, -1f, 4.8f, hot);
                    break;
                }
                case 16: // Tentacles
                {
                    var wet = new Paint(Kind.Skin, beard.Colour, 6, beard.Colour * 0.7f);
                    Beard(-w + 0.3f, -0.8f, 3f, w - 0.3f, 1f, 4.9f, wet);
                    foreach (float x in new[] { -3.7f, -2.2f, -0.7f, 0.8f, 2.3f }) Beard(x, -4.6f + Math.Abs(x) * 0.5f, 3.4f, x + 1.2f, -0.6f, 4.7f, wet);
                    break;
                }
            }
            void Lip(float x0, float y0, float z0, float x1, float y1, float z1) => Beards(x0, y0, z0, x1, y1, z1);
            switch (this[Trait.Moustache])
            {
                case 1: Lip(0.1f, 1.8f, 3.8f, 2f, 2.4f, 4.6f); break;
                case 2: Lip(0f, 1.6f, 3.8f, 2.8f, 2.7f, 4.9f); break;
                case 3:
                    Lip(0f, 1.8f, 3.8f, 2.6f, 2.6f, 4.8f);
                    Lip(2.4f, 2f, 3.8f, 3.4f, 3.4f, 4.7f);
                    break;
                case 4:
                    Lip(0f, 1.8f, 3.8f, 3.2f, 2.8f, 5.1f);
                    Lip(2.8f, 0.4f, 3.8f, 4.2f, 2.5f, 5f);
                    break;
                case 5:
                    Lip(0f, 1.8f, 3.8f, 2.7f, 2.5f, 4.7f);
                    Lip(2f, -2.6f, 3.9f, 2.7f, 2f, 4.6f);
                    break;
                case 6: Beard(-0.9f, 1.7f, 3.8f, 0.9f, 2.6f, 4.7f); break;
                case 7:
                    Lip(0f, 1.6f, 3.8f, 3f, 2.8f, 5.2f);
                    Lip(2.4f, 0.2f, 3.8f, 3.7f, 2.2f, 5f);
                    Lip(0.2f, 1.1f, 4f, 2.2f, 1.8f, 5f);
                    break;
                case 8:
                    Lip(0f, 1.9f, 3.8f, 3.4f, 2.4f, 4.6f);
                    Lip(3.2f, 2.1f, 3.8f, 5.6f, 2.5f, 4.4f);
                    Lip(5.3f, 2.3f, 3.8f, 5.8f, 3.4f, 4.4f);
                    break;
                case 9: Lip(0.6f, 1.9f, 3.8f, 1.9f, 2.4f, 4.5f); break;
                case 10:
                    Lip(0f, 1.7f, 3.8f, 1.6f, 2.7f, 5f);
                    Lip(1.5f, 1.4f, 3.8f, 3.1f, 2.4f, 4.8f);
                    Lip(3f, 1.8f, 3.8f, 4.2f, 2.9f, 4.7f);
                    Lip(3.6f, 2.7f, 3.8f, 4.4f, 3.7f, 4.6f);
                    break;
                case 11: // A cat's
                    foreach (float y in new[] { 1.5f, 2.2f, 2.9f }) Lip(1.6f, y, 4f, 6f, y + 0.18f, 4.25f);
                    break;
            }
        }
    }
}
