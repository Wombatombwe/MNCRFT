using System;

namespace Glubina.Core
{
    /// <summary>Which set of colours is offered.</summary>
    public enum Shades : byte { Skin, Hair, Cloth }

    public readonly struct Rgb
    {
        public readonly float R, G, B;

        public Rgb(float r, float g, float b) => (R, G, B) = (r, g, b);

        internal static Rgb Hex(string hex) => new Rgb(Convert.ToInt32(hex.Substring(0, 2), 16) / 255f, Convert.ToInt32(hex.Substring(2, 2), 16) / 255f, Convert.ToInt32(hex.Substring(4, 2), 16) / 255f);

        internal static Rgb Mix(Rgb a, Rgb b, float t) => new Rgb(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
        public static Rgb operator *(Rgb a, float k) => new Rgb(a.R * k, a.G * k, a.B * k);
        internal float Light => 0.3f * R + 0.59f * G + 0.11f * B;

        /// <summary>Hue 0..1, strength and light 0..1.</summary>
        internal static Rgb Hue(float hue, float strength, float light)
        {
            float Part(float shift)
            {
                float t = Math.Abs((hue + shift) % 1f * 6f - 3f) - 1f;
                return light * (1f - strength + strength * Math.Min(1f, Math.Max(0f, t)));
            }
            return new Rgb(Part(1f), Part(2f / 3f), Part(1f / 3f));
        }
    }

    public static class Palette
    {
        /// <summary>Colours stand in rows of so many.</summary>
        public const int Across = 14;

        static readonly Rgb[][] all = { Skins(), Hairs(), Cloths() };

        public static int Count(Shades shades) => all[(int)shades].Length;
        public static Rgb Of(Shades shades, int number) => all[(int)shades][number];

        static Rgb[] List(params string[] rows)
        {
            string[] names = string.Join(" ", rows).Split(' ');
            return Array.ConvertAll(names, Rgb.Hex);
        }

        // Two rows as people are, two as they are not.
        static Rgb[] Skins() => List(
            "fbe3d3 f6d3bd f0c4a4 e8b48e dfa479 d29468 c48458 b3744a a0653e 8c5634 78482c 643b25 50301f 3e261a",
            "fff0e8 ffdccb f3c9b4 e9bfa0 dcab84 cd9a78 b98262 a87258 94604a 7d503c 6b4434 58382c 473026 33231d",
            "9cc46a 7aa84a 5c8a3e 4a7a52 6ab8a0 4f9ab8 6a8ad0 7a6ac0 a07ac8 c87ab0 d86a6a c04a40 e0905a e8c860",
            "f4f4f0 d0d6dc a4acb6 7a828e 555c68 363c48 20222c c8e8f0 a0e0d8 b0f0b0 e0b8f0 f8b8c8 c8a070 6a5a48");

        static Rgb[] Hairs() => List(
            "17141c 241d20 33261f 47321f 5c4028 74502e 8f6538 a87a42 c0924e d6ac62 e8c67e f2dca2 f8ecc8 fbf7ee",
            "3a1812 5a2415 7a3018 983e1c b54e22 cc6428 dd7e36 e89a4c 8a8580 a8a49e c4c0ba dcd8d2 6a6a72 4a4a54",
            "c02838 e04858 f078a0 f8a8c8 b050c0 8048c8 5048c0 3868d0 38a0d8 40c8c8 38b080 58b048 a0d048 f0d838");

        static Rgb[] Cloths()
        {
            Rgb[] leathers = List("2e2018 3e2a1c 4a3222 5a3c28 6a4a30 7a5434 8a5f3c 9c6f48 b0845a c49a70 d8b48c 6a3a28 8a4a30 a86038");
            var colours = new Rgb[Across * 8];
            for (int i = 0; i < Across; i++)
            {
                // From white over warm greys to black.
                float t = i / (Across - 1f);
                colours[i] = new Rgb(0.97f - 0.9f * t, 0.96f - 0.9f * t, 0.94f - 0.87f * t);
                float hue = i * (1f / Across);
                colours[Across + i] = Rgb.Hue(hue, 0.28f, 0.94f);
                colours[2 * Across + i] = Rgb.Hue(hue, 0.55f, 0.92f);
                colours[3 * Across + i] = Rgb.Hue(hue, 0.72f, 0.8f);
                colours[7 * Across + i] = leathers[i];
                colours[4 * Across + i] = Rgb.Hue(hue, 0.55f, 0.6f);
                colours[5 * Across + i] = Rgb.Hue(hue, 0.6f, 0.4f);
                colours[6 * Across + i] = Rgb.Hue(hue, 0.55f, 0.24f);
            }
            return colours;
        }

        /// <summary>The one of these colours nearest to this.</summary>
        internal static int Near(Shades shades, string hex)
        {
            Rgb wanted = Rgb.Hex(hex);
            int best = 0;
            float least = float.MaxValue;
            for (int i = 0; i < all[(int)shades].Length; i++)
            {
                Rgb c = all[(int)shades][i];
                float r = c.R - wanted.R, g = c.G - wanted.G, b = c.B - wanted.B, far = 0.3f * r * r + 0.59f * g * g + 0.3f * b * b;
                if (far < least) (least, best) = (far, i);
            }
            return best;
        }
    }
}
