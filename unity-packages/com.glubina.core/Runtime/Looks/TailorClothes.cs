using System;

namespace Glubina.Core
{
    public sealed partial class Tailor
    {
        static Paint Of(Kind kind, Rgb colour) => new Paint(kind, colour);
        /// <summary>A little of white in the colour, for a light.</summary>
        static Rgb Lit(Rgb colour, float by = 0.35f) => Rgb.Mix(colour, new Rgb(1f, 1f, 1f), by);

        void Clothes()
        {
            Trousers();
            Shirt();
            if (!Wears(Slot.Boots)) Boots();
            Gloves();
            Belt();
        }

        void Shirt()
        {
            var cloth = new Paint(Kind.Cloth, Dye(Trait.ShirtColour), this[Trait.ShirtPattern], Dye(Trait.ShirtSecond));
            var edge = Of(Kind.Cloth, Dye(Trait.ShirtSecond));
            float half = arm + 0.35f;
            void Cuffs(float y) => Both(y > Elbow ? Part.ArmR : Part.ForeR, armAt - half, y, -half, armAt + half, y + 0.9f, half, edge);
            void Collar(float high = 0.9f) => Add(Part.Body, -2.7f, Nape - 0.7f, -deep - 0.5f, 2.7f, Nape + high - 0.4f, deep + 0.5f, edge);
            void Buttons() => Add(Part.Body, -0.35f, 12f, deep + belly * 1.25f + 0.2f, 0.35f, 20.2f, deep + belly * 1.25f + 0.4f, edge, new Pic(Face.Front, "b||b||b||b||b||b".Replace("||", "|.|.|"), 0, 1, ('b', Lit(Dye(Trait.ShirtSecond), 0.6f), false)));
            switch (this[Trait.Shirt])
            {
                case 1:
                    Trunk(0.2f, 10.6f, 20.7f, cloth);
                    Sleeves(0.2f, 12.1f, 20.6f, cloth);
                    Cuffs(12f);
                    break;
                case 2:
                    Trunk(0.2f, 10.6f, 20.7f, cloth);
                    Sleeves(0.22f, 16.6f, 20.6f, cloth);
                    break;
                case 3: Trunk(0.2f, 10.6f, 20.7f, cloth); break;
                case 4:
                    Trunk(0.2f, 10.4f, 20.7f, cloth);
                    Sleeves(0.2f, 12.1f, 20.6f, cloth);
                    Cuffs(12f);
                    Collar();
                    Buttons();
                    break;
                case 5:
                    Trunk(0.22f, 10.6f, 20.7f, cloth);
                    Skirt(7.6f, 0.45f, cloth);
                    Skirt(7.2f, 0.55f, edge, 8f);
                    Sleeves(0.25f, 13f, 20.6f, cloth);
                    Cuffs(12.8f);
                    break;
                case 6:
                    Trunk(0.2f, 10.6f, 20.7f, cloth);
                    Sleeves(0.25f, 14.6f, 20.6f, cloth);
                    Both(Part.ForeR, armAt - half - 0.15f, 13.4f, -half - 0.15f, armAt + half + 0.15f, 14.8f, half + 0.15f, cloth.Darker(0.85f));
                    Collar();
                    break;
                case 7:
                    Trunk(0.4f, 10.4f, 20.8f, cloth);
                    Sleeves(0.4f, 12f, 20.7f, cloth);
                    Cuffs(11.9f);
                    Collar(1.3f);
                    Trunk(0.5f, 10.1f, 11f, edge);
                    break;
                case 8:
                    Trunk(0.3f, 10.4f, 20.8f, cloth, new Pic(Face.Front, "s..s|s..s|s..s|s...", null, 1, ('s', Lit(Dye(Trait.ShirtSecond), 0.4f), false)));
                    Sleeves(0.3f, 12.1f, 20.7f, cloth);
                    Cuffs(12f);
                    Add(Part.Body, -3.2f, 18.4f, -deep - 2f, 3.2f, 21f, -deep + 0.6f, cloth);
                    Add(Part.Body, -2.2f, 12f, deep + 0.2f, 2.2f, 14.4f, deep + 0.7f + belly * 1.25f, cloth.Darker(0.85f));
                    break;
                case 9:
                    Trunk(0.25f, 10.6f, 20.7f, cloth, new Pic(Face.Front, "ee....sss....ee|.ee...sss...ee.|..ee..ss...ee..|...ee.....ee...|....ee...ee....|.....ee.ee.....|......eee......|.......ee......|........ee.....", null, 0, ('e', Dye(Trait.ShirtSecond), false), ('s', skin.Colour, false)));
                    Skirt(8.6f, 0.4f, cloth);
                    Both(Part.ForeR, armAt - arm - 0.7f, 12.2f, -arm - 1f, armAt + arm + 0.7f, Elbow + 0.4f, arm + 1f, cloth);
                    Sleeves(0.4f, Elbow, 20.6f, cloth);
                    break;
                case 10:
                    Trunk(0.3f, 10.4f, 20.8f, cloth);
                    Skirt(1.4f, 0.6f, cloth);
                    Skirt(0.9f, 0.75f, edge, 2f);
                    Both(Part.ForeR, armAt - arm - 0.6f, 12.1f, -arm - 0.8f, armAt + arm + 0.6f, Elbow + 0.4f, arm + 0.8f, cloth);
                    Sleeves(0.35f, Elbow, 20.7f, cloth);
                    Add(Part.Body, -0.6f, 11f, deep + 0.3f, 0.6f, 20.4f, deep + 0.6f + belly * 1.25f, edge);
                    break;
                case 11:
                    Trunk(0.2f, 11f, 20.7f, cloth);
                    Sleeves(0.6f, 17.4f, 20.7f, cloth);
                    Skirt(5.6f, 1f, cloth);
                    Skirt(5f, 1.2f, edge, 6f);
                    break;
            }
        }

        /// <summary>Cloth around the legs down to a height. It opens with them: each half hangs on its own leg.</summary>
        void Skirt(float low, float more, Paint paint, float from = 11.6f)
        {
            // Armour on the legs wants to be seen.
            if (Wears(Slot.Legs)) return;
            float x1 = legAt + leg + more, z = leg + more + 0.2f;
            if (from > Knee) Both(Part.LegR, -0.05f, Math.Max(low, Knee - 0.8f), -z, x1, from, z, paint);
            if (low < Knee - 0.8f) Both(Part.ShinR, -0.02f, low, -z - 0.12f, x1 + 0.1f, Math.Min(from, Knee + 0.5f), z + 0.12f, paint);
        }

        void Trousers()
        {
            var cloth = new Paint(Kind.Cloth, Dye(Trait.TrousersColour), this[Trait.TrousersPattern], Dye(Trait.TrousersSecond));
            var second = Of(Kind.Leather, Dye(Trait.TrousersSecond));
            switch (this[Trait.Trousers])
            {
                case 0:
                    Trunk(0.12f, 10.6f, 12.4f, cloth);
                    Hose(0.12f, 8.4f, 11.5f, cloth);
                    return;
                case 1:
                    Trunk(0.15f, 10.6f, 12.9f, cloth);
                    Hose(0.15f, 0.4f, 11.5f, cloth);
                    break;
                case 2:
                    Trunk(0.3f, 10.4f, 12.9f, cloth);
                    Hose(0.55f, 0.6f, 11.5f, cloth);
                    break;
                case 3:
                    Trunk(0.08f, 10.6f, 12.9f, cloth);
                    Hose(0.06f, 0.3f, 11.5f, cloth);
                    break;
                case 4:
                    Trunk(0.15f, 10.5f, 12.9f, cloth);
                    Hose(0.4f, 6.2f, 11.5f, cloth);
                    break;
                case 5:
                    Trunk(0.15f, 10.5f, 12.9f, cloth);
                    Hose(0.45f, 5f, 11.5f, cloth);
                    Hose(0.12f, 0.3f, 5.4f, new Paint(Kind.Cloth, White, 3, Dye(Trait.TrousersSecond)));
                    break;
                case 6:
                    Trunk(0.14f, 10.5f, 12.9f, cloth);
                    Hose(0.18f, 0.4f, 11.5f, cloth);
                    Both(Part.ShinR, legAt - 1.3f, 4.4f, leg, legAt + 1.3f, 7f, leg + 0.8f, second);
                    break;
                case 7:
                    Trunk(0.14f, 10.5f, 12.9f, cloth);
                    Skirt(6f, 0.7f, cloth);
                    Skirt(5.6f, 0.75f, second, 6.2f);
                    break;
                case 8:
                    Trunk(0.14f, 10.5f, 12.9f, cloth);
                    Skirt(1.2f, 0.7f, cloth);
                    Skirt(0.8f, 0.9f, second, 1.8f);
                    break;
                case 9:
                {
                    var plate = Of(Kind.Metal, Dye(Trait.TrousersColour));
                    Trunk(0.3f, 10.4f, 12.9f, plate);
                    Hose(0.3f, 0.4f, 11.5f, plate);
                    Both(Part.LegR, legAt - 1.2f, 7f, leg, legAt + 1.2f, 10.6f, leg + 0.7f, plate);
                    Both(Part.ShinR, legAt - 1.5f, 4.8f, leg - 0.2f, legAt + 1.5f, 6.8f, leg + 0.9f, Of(Kind.Metal, Dye(Trait.TrousersSecond)));
                    break;
                }
                case 10:
                {
                    var fur = new Paint(Kind.Fur, Dye(Trait.TrousersColour), this[Trait.TrousersPattern], Dye(Trait.TrousersSecond));
                    Trunk(0.35f, 10.4f, 12.9f, fur);
                    Hose(0.5f, 0.8f, 11.5f, fur);
                    break;
                }
                case 11:
                    Trunk(0.3f, 10.4f, 12.9f, cloth);
                    Hose(1f, 2.6f, 11.4f, cloth);
                    Hose(0.2f, 1.4f, 3f, second);
                    break;
                case 12:
                    Trunk(0.25f, 10.4f, 12.9f, cloth);
                    Hose(0.3f, 0.4f, 11.5f, cloth);
                    Both(Part.LegR, legAt + leg, 6.6f, -1.3f, legAt + leg + 1f, 9.4f, 1.3f, cloth.Darker(0.85f), new Pic(Face.Right, "ddddd|.....|..b..", null, 0, ('d', Dye(Trait.TrousersColour) * 0.6f, false), ('b', Gold, false)));
                    break;
            }
        }

        void Boots()
        {
            Rgb colour = Dye(Trait.BootsColour);
            var hide = Of(Kind.Leather, colour);
            var sole = Of(Kind.Leather, colour * 0.5f);
            float half = leg + 0.3f, x0 = Math.Max(0.02f, legAt - half), x1 = legAt + half, inner = legAt - leg + 0.05f;
            void Shoe(Paint paint, float high, float toe = 1.5f)
            {
                Both(Part.ShinR, x0, 0.4f, -half, x1, high, half, paint);
                Both(Part.ShinR, x0, 0.4f, half - 0.2f, x1, 2.4f, half + toe, paint);
                Both(Part.ShinR, x0 - 0f, 0f, -half - 0.1f, x1 + 0.1f, 0.7f, half + toe + 0.1f, sole);
            }
            switch (this[Trait.Boots])
            {
                case 1: Shoe(hide, 2.8f); break;
                case 2:
                    Shoe(hide, 4.2f);
                    Both(Part.ShinR, x0, 3.6f, -half - 0.2f, x1 + 0.2f, 4.7f, half + 0.2f, hide.Darker(0.75f));
                    break;
                case 3:
                    Shoe(hide, 5.4f);
                    Both(Part.ShinR, x0, 4.6f, -half - 0.35f, x1 + 0.35f, 6.4f, half + 0.35f, hide.Darker(0.75f));
                    Both(Part.ShinR, x0, 1.9f, -half - 0.12f, x1 + 0.12f, 2.6f, half + 0.12f, Of(Kind.Leather, colour * 0.6f), new Pic(Face.Front, "yy|yy", null, null, ('y', Gold, false)));
                    break;
                case 4: Shoe(Of(Kind.Metal, colour), 1.6f, 1.2f); break;
                case 5:
                    Both(Part.ShinR, x0, 0f, -half, x1, 0.6f, half + 1.4f, hide);
                    Both(Part.ShinR, inner, 0.5f, 0.4f, legAt + leg - 0.05f, 1.3f, leg + 1.2f, skin);
                    foreach (float z in new[] { 0.9f, 2.2f }) Both(Part.ShinR, x0, 0.4f, z, x1, 1.6f, z + 0.6f, hide);
                    foreach (float y in new[] { 1.8f, 3.2f }) Both(Part.ShinR, x0 + 0.1f, y, -half + 0.1f, x1 - 0.1f, y + 0.5f, half - 0.1f, hide);
                    break;
                case 6: Shoe(Of(Kind.Fur, colour), 5.6f, 1.3f); break;
                case 7:
                {
                    var plate = Of(Kind.Metal, colour);
                    Shoe(plate, 5f);
                    foreach (float y in new[] { 1.5f, 2.9f, 4.3f }) Both(Part.ShinR, x0, y, -half - 0.15f, x1 + 0.15f, y + 0.5f, half + 0.15f, plate.Darker(0.75f));
                    Both(Part.ShinR, legAt - 0.7f, 1f, half + 1.2f, legAt + 0.7f, 1.9f, half + 2.4f, plate);
                    break;
                }
                case 8:
                    Shoe(hide, 3.8f);
                    Both(Part.ShinR, x0, 3.4f, -half - 0.6f, x1 + 0.6f, 5.4f, half + 0.6f, Of(Kind.Fur, White));
                    break;
                case 9:
                    Shoe(Of(Kind.Cloth, colour), 2.8f, 2.4f);
                    Both(Part.ShinR, legAt - 0.6f, 1.2f, half + 2f, legAt + 0.6f, 3.4f, half + 3.4f, Of(Kind.Cloth, colour));
                    Both(Part.ShinR, legAt - 0.6f, 3f, half + 1.6f, legAt + 0.6f, 4.2f, half + 2.8f, Of(Kind.Glow, Lit(Gold)));
                    break;
                case 10:
                {
                    var straw = new Paint(Kind.Hair, Rgb.Mix(Straw, colour, 0.35f), 4, Straw * 0.75f);
                    Shoe(straw, 1.8f, 1.2f);
                    Both(Part.ShinR, inner - 0.1f, 1.6f, -leg - 0.05f, legAt + leg + 0.05f, 5f, leg + 0.05f, new Paint(Kind.Cloth, White, 7, colour));
                    break;
                }
                case 11:
                    Shoe(Of(Kind.Wood, Rgb.Mix(colour, Rgb.Hex("c89a5c"), 0.5f)), 2f, 1.9f);
                    Both(Part.ShinR, legAt - 0.8f, 0.9f, half + 1.6f, legAt + 0.8f, 2f, half + 2.5f, Of(Kind.Wood, Rgb.Mix(colour, Rgb.Hex("c89a5c"), 0.5f)));
                    break;
                case 12:
                    Both(Part.ShinR, x0, 1.8f, -half - 0.2f, x1 + 0.2f, 5.2f, half + 0.3f, Of(Kind.Fur, colour));
                    Both(Part.ShinR, x0, 0f, -half + 0.4f, legAt - 0.15f, 2f, half + 1f, Of(Kind.Bone, Dark));
                    Both(Part.ShinR, legAt + 0.15f, 0f, -half + 0.4f, x1, 2f, half + 1f, Of(Kind.Bone, Dark));
                    break;
                case 13:
                {
                    var claw = Of(Kind.Scale, colour);
                    Both(Part.ShinR, inner, 0.2f, -half + 0.4f, legAt + leg - 0.1f, 4.6f, half - 0.2f, claw);
                    foreach (float x in new[] { -1.5f, -0.45f, 0.6f }) Both(Part.ShinR, legAt + x, 0f, half - 0.6f, legAt + x + 0.85f, 1f, half + 2.4f, claw);
                    foreach (float x in new[] { -1.4f, -0.35f, 0.7f }) Both(Part.ShinR, legAt + x, 0f, half + 2.2f, legAt + x + 0.65f, 0.6f, half + 3f, Of(Kind.Bone, Dark));
                    Both(Part.ShinR, legAt - 0.4f, 0f, -half - 1.2f, legAt + 0.4f, 0.8f, -half + 0.6f, claw);
                    break;
                }
                case 14:
                    Shoe(Of(Kind.Metal, colour), 4.8f);
                    Both(Part.ShinR, legAt + leg, 1f, -1.4f, legAt + leg + 1.5f, 4.6f, 0.6f, Of(Kind.Metal, Iron));
                    Both(Part.ShinR, legAt + leg + 0.2f, 0f, -1.2f, legAt + leg + 1.3f, 1.1f, 0.4f, Of(Kind.Glow, Fire));
                    Both(Part.ShinR, legAt - 0.8f, 3.4f, half - 0.1f, legAt + 0.8f, 4.2f, half + 0.3f, Of(Kind.Glow, Ice));
                    break;
                case 15:
                    Shoe(Of(Kind.Fur, colour), 2.2f, 1.8f);
                    Both(Part.ShinR, legAt - 1.5f, 1.4f, half - 0.4f, legAt + 1.5f, 3f, half + 1.9f, Of(Kind.Fur, colour), new Pic(Face.Front, "K..K|.pp.|....", null, null, ('K', Dark, false), ('p', Rose, false)));
                    Both(Part.ShinR, legAt - 1.2f, 2.8f, half - 0.2f, legAt - 0.4f, 5f, half + 0.4f, Of(Kind.Fur, colour));
                    Both(Part.ShinR, legAt + 0.4f, 2.8f, half - 0.2f, legAt + 1.2f, 5f, half + 0.4f, Of(Kind.Fur, colour));
                    break;
            }
        }

        void Gloves()
        {
            Rgb colour = Dye(Trait.GlovesColour);
            var hide = Of(Kind.Leather, colour);
            float half = arm + 0.45f;
            void Cuff(float from, float to, float more, Paint paint) => Both(Part.ForeR, armAt - half - more, from, -half - more, armAt + half + more, to, half + more, paint);
            switch (this[Trait.Gloves])
            {
                case 1:
                    Hands(hide, 0.12f);
                    Cuff(12f, 13f, 0f, hide.Darker());
                    break;
                case 2:
                    Hands(hide, 0.12f);
                    Cuff(12f, 15f, 0f, hide);
                    Cuff(14.4f, 15.3f, 0.25f, hide.Darker());
                    break;
                case 3: // Without fingers
                {
                    float palm = Math.Min(arm, 1.75f) + 0.12f;
                    Both(Part.HandR, armAt - palm + 0.3f, 10.6f, -palm, armAt + palm, 12.4f, palm, hide);
                    Cuff(12f, 13.2f, 0f, hide.Darker());
                    break;
                }
                case 4:
                {
                    var wool = new Paint(Kind.Cloth, colour, 7, Lit(colour, 0.55f));
                    float palm = Math.Min(arm, 1.75f) + 0.35f;
                    Hands(wool, 0.15f);
                    Both(Part.HandR, armAt - palm, 9f, -palm, armAt + palm, 12.4f, palm, wool);
                    Cuff(12f, 13.2f, 0.1f, Of(Kind.Fur, White));
                    break;
                }
                case 5:
                {
                    var plate = Of(Kind.Metal, colour);
                    Hands(plate, 0.15f);
                    Cuff(12.2f, 14.6f, 0.05f, plate);
                    Cuff(14f, 15f, 0.35f, plate.Darker(0.8f));
                    Both(Part.HandR, armAt + 0.6f, 10.4f, -1.4f, armAt + arm + 0.55f, 11.8f, 1.4f, plate.Darker(0.85f));
                    break;
                }
                case 6:
                {
                    var bandage = new Paint(Kind.Cloth, Lit(colour, 0.3f), 3, colour * 0.75f);
                    float palm = Math.Min(arm, 1.75f) + 0.1f;
                    Both(Part.HandR, armAt - palm + 0.3f, 10.5f, -palm, armAt + palm, 12.4f, palm, bandage);
                    Both(Part.ForeR, armAt - arm - 0.02f, 12f, -arm - 0.02f, armAt + arm + 0.02f, 15f, arm + 0.02f, bandage);
                    break;
                }
                case 7:
                    Hands(hide, 0.1f);
                    for (int i = 0; i < 3; i++) Both(Part.HandR, armAt + 0.3f, 8f, -1.4f + i * 1.1f, armAt + 0.9f, 10f, -0.9f + i * 1.1f, Of(Kind.Metal, Steel));
                    for (int i = 0; i < 3; i++) Both(Part.HandR, armAt + 0.4f, 6.8f, -1.3f + i * 1.1f, armAt + 0.8f, 8.2f, -1f + i * 1.1f, Of(Kind.Metal, Steel));
                    Cuff(12.2f, 13.6f, 0f, hide.Darker());
                    break;
                case 8:
                {
                    float palm = Math.Min(arm, 1.75f), finger = palm / 2f - 0.02f;
                    foreach (int i in new[] { 0, 2, 3 })
                    {
                        float z = -palm + 0.05f + i * finger;
                        Both(Part.HandR, armAt - palm + 0.1f, 9.05f, z + 0.1f, armAt + palm - 0.05f, 9.7f, z + finger - 0.2f, Of(Kind.Metal, Gold));
                        Both(Part.HandR, armAt - 0.4f, 8.6f, z + 0.12f, armAt + 0.4f, 9.2f, z + finger - 0.22f, Of(Kind.Gem, colour));
                    }
                    break;
                }
                case 9:
                    Cuff(12.2f, 14.4f, 0f, Of(Kind.Metal, colour));
                    Cuff(12f, 12.6f, 0.2f, Of(Kind.Metal, Gold));
                    Cuff(14f, 14.6f, 0.2f, Of(Kind.Metal, Gold));
                    break;
                case 10:
                    Hands(new Paint(Kind.Cloth, Dark, 14, Lit(colour, 0.25f)), 0.14f);
                    Cuff(12f, 14.8f, 0f, new Paint(Kind.Cloth, Dark, 14, Lit(colour, 0.25f)));
                    Cuff(14.5f, 15f, 0.15f, Of(Kind.Glow, Lit(colour)));
                    break;
                case 11: // The right arm is a machine
                {
                    var plate = Of(Kind.Metal, colour);
                    float x = armAt;
                    Add(Part.HandR, x - 1.6f, 9f, -1.8f, x + 1.8f, 12.3f, 1.8f, plate, new Pic(Face.Bottom, "K.K.K.K", null, null, ('K', Dark, false)));
                    Add(Part.HandR, x - 1.9f, 9.3f, -1.7f, x - 1f, 11.3f, 1.7f, plate.Darker(0.8f));
                    Add(Part.HandR, x - 1.9f, 11f, 0.3f, x - 0.8f, 12f, 2.5f, plate.Darker(0.8f));
                    Add(Part.ForeR, x - half, 12.1f, -half, x + half, 15f, half, plate);
                    Add(Part.ForeR, x + half - 0.3f, 12.6f, -1f, x + half + 0.4f, 14.6f, 1f, Of(Kind.Glow, Ice));
                    Add(Part.ForeR, x - 0.6f, 12.2f, -half - 0.7f, x + 0.6f, 15.4f, -half + 0.2f, Of(Kind.Metal, Gold));
                    Add(Part.ArmR, x - half + 0.1f, Elbow - 0.2f, -half + 0.1f, x + half - 0.1f, 16.4f, half - 0.1f, Of(Kind.Metal, Iron * 0.6f));
                    Add(Part.ArmR, x - half, 16.2f, -half, x + half, 17.6f, half, plate);
                    break;
                }
            }
        }

        void Belt()
        {
            Rgb colour = Dye(Trait.BeltColour);
            var hide = Of(Kind.Leather, colour);
            // Over whatever is worn: coats stop at half a unit.
            const float more = 0.62f;
            float z = deep + more + belly * 0.9f, x = Math.Max(waist, hips) + more;
            void Buckle(float half, float low, float high, Paint paint) => Add(Part.Body, -half, low, z - 0.6f, half, high, z + 0.35f, paint, new Pic(Face.Front, "KK|KK", null, null, ('K', colour * 0.5f, false)));
            void Pouch(float at, Paint paint) => Add(Part.Body, at - 1f, 10.6f, z - 0.4f, at + 1f, 12.8f, z + 0.9f, paint, new Pic(Face.Front, "dddd|....|.yy.", null, 0, ('d', colour * 0.55f, false), ('y', Gold, false)));
            switch (this[Trait.Belt])
            {
                case 0: return;
                case 1:
                    Trunk(more, 11.8f, 12.9f, hide);
                    Buckle(1f, 11.6f, 13.1f, Of(Kind.Metal, Gold));
                    break;
                case 2:
                    Trunk(more, 11.4f, 13.6f, hide);
                    Buckle(1.6f, 11.3f, 13.7f, Of(Kind.Metal, Iron));
                    break;
                case 3:
                    Trunk(more, 11.4f, 13.6f, new Paint(Kind.Cloth, colour, 3, colour * 0.75f));
                    Add(Part.Body, 1.2f, 7.4f, z - 0.4f, 2.6f, 12.4f, z + 0.3f, Of(Kind.Cloth, colour));
                    Add(Part.Body, 0.8f, 11.4f, z - 0.4f, 2.8f, 13.4f, z + 0.7f, Of(Kind.Cloth, colour));
                    break;
                case 4:
                {
                    var rope = new Paint(Kind.Hair, Rgb.Mix(Straw, colour, 0.3f));
                    Trunk(more, 12f, 12.8f, rope);
                    Add(Part.Body, -1.6f, 8.6f, z - 0.3f, -1f, 12.4f, z + 0.3f, rope);
                    Add(Part.Body, -0.8f, 9.6f, z - 0.3f, -0.2f, 12.4f, z + 0.3f, rope);
                    break;
                }
                case 5:
                    Trunk(more, 11.8f, 12.9f, hide);
                    Buckle(0.9f, 11.6f, 13.1f, Of(Kind.Metal, Gold));
                    Pouch(-2.6f, hide.Darker(0.85f));
                    Pouch(2.6f, hide.Darker(0.85f));
                    Both(Part.Body, x - 0.4f, 10.6f, -1.2f, x + 0.9f, 12.8f, 1.2f, hide.Darker(0.85f));
                    break;
                case 6:
                    Trunk(more, 11.4f, 13.4f, hide);
                    Add(Part.Body, -2.4f, 10.8f, z - 0.4f, 2.4f, 14.2f, z + 0.4f, Of(Kind.Metal, Gold), new Pic(Face.Front, Star, null, null, ('#', Red, false)));
                    Both(Part.Body, 2.8f, 11.4f, z - 0.4f, 4f, 13.6f, z + 0.25f, Of(Kind.Metal, Gold));
                    break;
                case 7:
                {
                    Trunk(more, 11.8f, 12.9f, hide);
                    int i = 0;
                    foreach (float at in new[] { -3f, -1.2f, 0.6f, 2.4f })
                    {
                        var potion = Of(Kind.Glow, Rgb.Hue((i++ * 0.27f + 0.02f) % 1f, 0.6f, 0.95f));
                        Add(Part.Body, at - 0.5f, 10.4f, z - 0.2f, at + 0.7f, 12f, z + 0.9f, potion);
                        Add(Part.Body, at - 0.2f, 11.9f, z + 0.1f, at + 0.4f, 12.9f, z + 0.6f, Of(Kind.Wood, Brown));
                    }
                    break;
                }
                case 8:
                    Trunk(more, 12f, 12.7f, new Paint(Kind.Metal, Rgb.Mix(Iron, colour, 0.4f), 2, Dark));
                    Add(Part.Body, 2.2f, 8f, z - 0.1f, 2.8f, 12.4f, z + 0.4f, new Paint(Kind.Metal, Rgb.Mix(Iron, colour, 0.4f), 3, Dark));
                    break;
                case 9:
                    Trunk(more, 11.8f, 12.9f, hide);
                    Buckle(0.9f, 11.6f, 13.1f, Of(Kind.Metal, Iron));
                    Add(Part.Body, x - 0.1f, 7.6f, -0.8f, x + 0.6f, 12f, 0.8f, hide.Darker(0.7f));
                    Add(Part.Body, x - 0.1f, 12f, -1f, x + 0.6f, 12.6f, 1f, Of(Kind.Metal, Gold));
                    Add(Part.Body, x, 12.5f, -0.4f, x + 0.5f, 14.6f, 0.4f, Of(Kind.Wood, Brown));
                    break;
                case 10:
                    Trunk(more, 11.6f, 13.2f, hide);
                    Add(Part.Body, -1.8f, 10.8f, z - 0.5f, 1.8f, 14f, z + 0.7f, Of(Kind.Bone, Bone), new Pic(Face.Front, ".......|KK...KK|KK...KK|...K...|.K.K.K.", null, null, ('K', Dark, false)));
                    break;
                case 11:
                    Trunk(more, 11.8f, 12.9f, hide);
                    for (int i = 0; i < 8; i++)
                    {
                        float t = i / 7f, bx = -chest + 0.4f + t * 2f * (chest - 0.6f);
                        Add(Part.Body, bx, 13.4f + t * 5.6f, deep + 0.4f + (t < 0.4f ? belly : 0f), bx + 1.3f, 15.2f + t * 5.6f, deep + 1f + (t < 0.4f ? belly : 0f), hide);
                        Add(Part.Body, bx + 0.35f, 14f + t * 5.6f, deep + 0.8f + (t < 0.4f ? belly : 0f), bx + 0.95f, 15.6f + t * 5.6f, deep + 1.4f + (t < 0.4f ? belly : 0f), Of(Kind.Metal, Gold));
                    }
                    break;
            }
        }

        const string Star = "...#...|...#...|#######|.#####.|..###..|.##.##.|.#...#.";

        // ---- Over the clothes.

        void Armour()
        {
            Coat();
            Pauldrons();
            Neck();
        }

        void Coat()
        {
            Rgb colour = Dye(Trait.CoatColour), other = Dye(Trait.CoatSecond);
            float front = deep + 0.45f;
            var cloth = Of(Kind.Cloth, colour);
            var edge = Of(Kind.Cloth, other);
            // Open in front: two halves and a back.
            void Open(Paint paint, float low, float more, float gap)
            {
                float w = chest + more;
                Add(Part.Body, -w, low, -deep - more, w, 20.8f, -deep + 0.6f, paint);
                Both(Part.Body, w - 0.7f, low, -deep, w, 20.8f, deep + more, paint);
                Both(Part.Body, gap, low, deep - 0.4f, w, 20.8f, deep + more + belly * 0.9f, paint);
                Both(Part.Body, gap - 0.1f, low, deep, gap + 0.7f, 20.8f, deep + more + 0.2f + belly * 0.9f, edge);
            }
            switch (this[Trait.Coat])
            {
                case 1: Open(cloth, 11.4f, 0.45f, 1.3f); break;
                case 2:
                {
                    var hide = Of(Kind.Leather, colour);
                    Open(hide, 11f, 0.5f, 0.9f);
                    Sleeves(0.45f, 12.4f, 20.8f, hide);
                    Add(Part.Body, -3.2f, 19.8f, -deep - 0.7f, 3.2f, 21.4f, -0.6f, edge);
                    break;
                }
                case 3: // Bib and braces
                    Trunk(0.4f, 10.4f, 13.4f, cloth);
                    Hose(0.35f, 1.2f, 11.6f, cloth);
                    Add(Part.Body, -2.5f, 12.6f, deep - 0.2f, 2.5f, 17.6f, front + belly * 1.25f, cloth, new Pic(Face.Front, "yy......yy|..........|..dddddd..|..d....d..|..d....d..|..dddddd..", null, 0, ('y', Gold, false), ('d', colour * 0.65f, false)));
                    Both(Part.Body, 1.6f, 17f, deep - 0.2f, 2.6f, 20.8f, front, edge);
                    Both(Part.Body, 1.6f, 20.4f, -deep - 0.3f, 2.6f, 21f, front, edge);
                    Both(Part.Body, 1.6f, 12.6f, -deep - 0.45f, 2.6f, 20.8f, -deep + 0.2f, edge);
                    break;
                case 4: // An apron
                    Add(Part.Body, -3f, 11f, deep - 0.2f, 3f, 18.4f, front + belly * 1.25f, cloth);
                    Both(Part.LegR, 0f, 6.4f, leg - 0.2f, 3.1f, 11.6f, leg + 0.7f, cloth);
                    Trunk(0.42f, 12.4f, 13.2f, edge);
                    Both(Part.Body, 1.6f, 18f, deep - 0.2f, 2.3f, 20.9f, front, edge);
                    Add(Part.Body, -1.6f, 12.8f, front + belly * 1.25f - 0.1f, 1.6f, 14.8f, front + belly * 1.25f + 0.25f, edge);
                    break;
                case 5: // A doublet
                    Trunk(0.42f, 11f, 20.8f, cloth, new Pic(Face.Front, "....y..y....|....y..y....|............|....y..y....|............|....y..y....|............|....y..y....", null, 1, ('y', Gold, false)));
                    Skirt(8.8f, 0.7f, cloth);
                    Skirt(8.4f, 0.8f, edge, 9.2f);
                    Sleeves(0.45f, 17f, 20.8f, new Paint(Kind.Cloth, colour, 2, other));
                    Add(Part.Body, -2.7f, 20f, -2.6f, 2.7f, 21.3f, 2.6f, edge);
                    break;
                case 6: // A long coat
                    Open(cloth, 10.8f, 0.5f, 0.7f);
                    Both(Part.LegR, 0.6f, 4.9f, -leg - 1f, legAt + leg + 0.9f, 11.6f, leg + 0.8f, cloth);
                    Both(Part.ShinR, 0.7f, 2.2f, -leg - 1.1f, legAt + leg + 1f, 5.4f, leg + 0.4f, cloth);
                    Sleeves(0.45f, 12.2f, 20.8f, cloth);
                    Both(Part.ForeR, armAt - arm - 0.7f, 12f, -arm - 0.7f, armAt + arm + 0.7f, 13.4f, arm + 0.7f, edge);
                    Add(Part.Body, -3.4f, 19.6f, -deep - 0.8f, 3.4f, 21.8f, -0.4f, edge);
                    break;
                case 7: // Mail
                {
                    var rings = new Paint(Kind.Scale, colour, 15, colour * 0.6f);
                    Trunk(0.4f, 10.6f, 20.8f, rings);
                    Skirt(8f, 0.6f, rings);
                    Sleeves(0.42f, 15.4f, 20.7f, rings);
                    break;
                }
                case 8: // A cuirass
                {
                    var plate = Of(Kind.Metal, colour);
                    Trunk(0.5f, 12.6f, 20.7f, plate);
                    Add(Part.Body, -chest + 0.6f, 15.2f, deep, chest - 0.6f, 19.6f, front + 0.6f, plate);
                    Add(Part.Body, -0.3f, 13f, deep, 0.3f, 19.8f, front + 0.9f + belly * 0.9f, Of(Kind.Metal, other));
                    Trunk(0.62f, 12.4f, 13.2f, Of(Kind.Metal, other));
                    break;
                }
                case 9: // Full plate
                {
                    var plate = Of(Kind.Metal, colour);
                    var trim = Of(Kind.Metal, other);
                    Trunk(0.55f, 11f, 20.8f, plate);
                    Both(Part.Body, 0.25f, 15.6f, deep, chest - 0.3f, 19.8f, front + 0.7f, plate);
                    foreach (float y in new[] { 13.2f, 14.6f }) Add(Part.Body, -waist, y, deep, waist, y + 0.5f, front + 0.4f + belly * 1.25f, trim);
                    Sleeves(0.42f, 12.6f, 20.8f, plate);
                    Both(Part.ForeR, armAt - arm - 0.7f, 14.4f, -arm - 0.7f, armAt + arm + 0.7f, 16f, arm + 0.7f, trim);
                    Both(Part.LegR, 0.3f, 8f, -leg - 0.8f, legAt + leg + 0.8f, 11.6f, leg + 0.9f, plate);
                    Add(Part.Body, -2.8f, 20.2f, -2.8f, 2.8f, 21.6f, 2.6f, trim);
                    break;
                }
                case 10: // Hardened leather
                {
                    var hide = Of(Kind.Leather, colour);
                    Trunk(0.42f, 11.4f, 20.7f, hide);
                    foreach (float y in new[] { 13.4f, 16f, 18.6f }) Trunk(0.55f, y, y + 0.7f, Of(Kind.Leather, other));
                    for (int i = 0; i < 4; i++) Add(Part.Body, -3.7f + i * 1.9f, 8.6f, deep - 0.4f, -2f + i * 1.9f, 12f, front + 0.2f, hide.Darker(0.85f), new Pic(Face.Front, "y", null, 4, ('y', Gold, false)));
                    break;
                }
                case 11: // Scales
                    Trunk(0.45f, 11f, 20.7f, Of(Kind.Scale, colour));
                    Skirt(8.6f, 0.65f, Of(Kind.Scale, colour));
                    Sleeves(0.45f, 17f, 20.7f, Of(Kind.Scale, other));
                    break;
                case 12: Open(Of(Kind.Fur, colour), 11f, 0.75f, 1.1f); break;
                case 13: // Robes of a mage
                    Open(cloth, 10.8f, 0.5f, 1.4f);
                    Both(Part.LegR, 1f, 4.9f, -leg - 1f, legAt + leg + 1f, 11.6f, leg + 0.8f, cloth);
                    Both(Part.ShinR, 1f, 0.8f, -leg - 1.1f, legAt + leg + 1.1f, 5.4f, leg + 0.8f, cloth);
                    Both(Part.ShinR, 0.9f, 0.5f, -leg - 1.2f, legAt + leg + 1.2f, 1.6f, leg + 0.9f, edge);
                    Both(Part.ForeR, armAt - arm - 0.9f, 11.6f, -arm - 1.6f, armAt + arm + 0.9f, 15.8f, arm + 1f, cloth);
                    Both(Part.ForeR, armAt - arm - 1f, 11.4f, -arm - 1.7f, armAt + arm + 1f, 12.2f, arm + 1.1f, edge);
                    Sleeves(0.5f, 15.4f, 20.8f, cloth);
                    break;
                case 14: // A poncho
                {
                    var wool = new Paint(Kind.Cloth, colour, 8, other);
                    Trunk(0.8f, 13.4f, 20.9f, wool);
                    Both(Part.ArmR, chest - 0.6f, 15.8f, -arm - 0.7f, armAt + arm + 0.7f, 21f, arm + 0.7f, wool);
                    Trunk(0.9f, 12.8f, 13.6f, edge);
                    break;
                }
                case 15: // Straps
                    for (int i = 0; i < 9; i++)
                    {
                        float t = i / 8f, x = -chest + 0.2f + t * 2f * (chest - 0.8f);
                        foreach (int side in new[] { 1, -1 })
                        {
                            float z = (side > 0 ? deep + (t < 0.4f ? belly : 0f) : -deep) + side * 0.3f;
                            Add(Part.Body, x, 12.4f + t * 7.4f, z - side * 0.4f, x + 1.4f, 14f + t * 7.4f, z, Of(Kind.Leather, colour));
                            Add(Part.Body, -x, 12.4f + t * 7.4f, z - side * 0.4f, -x - 1.4f, 14f + t * 7.4f, z - side * 0.05f, Of(Kind.Leather, other));
                        }
                    }
                    Add(Part.Body, -1.1f, 15.6f, deep, 1.1f, 17.8f, deep + 0.8f, Of(Kind.Metal, Gold));
                    break;
                case 16: // Of crystal
                {
                    var gem = Of(Kind.Gem, colour);
                    Trunk(0.45f, 12.4f, 20.7f, gem);
                    Both(Part.Body, 0.4f, 16f, deep, 2.8f, 19.4f, front + 1f, gem);
                    Add(Part.Body, -0.8f, 13.4f, deep, 0.8f, 16.4f, front + 1.2f + belly, Of(Kind.Glow, Lit(other)));
                    Sleeves(0.42f, 16.8f, 20.7f, gem);
                    break;
                }
                case 17: // Of bones
                {
                    var bone = Of(Kind.Bone, Rgb.Mix(Bone, colour, 0.25f));
                    Trunk(0.3f, 11.4f, 20.6f, Of(Kind.Leather, other * 0.6f));
                    for (int i = 0; i < 4; i++) Both(Part.Body, 0.5f, 13.6f + i * 1.7f, deep, chest + 0.2f, 14.5f + i * 1.7f, front + 0.4f + (i == 0 ? belly : 0f), bone);
                    Add(Part.Body, -0.6f, 13f, deep, 0.6f, 20.4f, front + 0.5f + belly * 0.5f, bone);
                    break;
                }
                case 18: // The coat of an admiral
                    Open(cloth, 10.8f, 0.5f, 1.2f);
                    Both(Part.LegR, 1.2f, 5f, -leg - 1f, legAt + leg + 0.9f, 11.6f, leg - 0.4f, cloth);
                    Sleeves(0.45f, 12.2f, 20.8f, cloth);
                    Both(Part.ForeR, armAt - arm - 0.7f, 12.1f, -arm - 0.7f, armAt + arm + 0.7f, 13.6f, arm + 0.7f, edge);
                    Both(Part.Body, armAt - arm - 0.2f, 20.4f, -arm - 0.4f, armAt + arm + 0.6f, 21.2f, arm + 0.4f, Of(Kind.Metal, Gold));
                    foreach (float y in new[] { 13f, 15f, 17f, 19f }) Both(Part.Body, 2.1f, y, deep, 2.9f, y + 0.7f, front + 0.4f + belly * 0.9f, Of(Kind.Metal, Gold));
                    break;
                case 19: // Evening dress
                    Trunk(0.4f, 11f, 20.7f, cloth, new Pic(Face.Front, "ooooWWWWWWoooo|ooooWWWWWWoooo|.ooooWWWWoooo.|..oooWWWWooo..|...ooWWWWoo...|....ooWWoo....|.....oooo.....", null, 0, ('W', White, false), ('o', other, false)));
                    Both(Part.LegR, 0.4f, 5.6f, -leg - 0.9f, legAt + leg + 0.4f, 11.4f, -leg + 0.3f, cloth);
                    Sleeves(0.4f, 12.6f, 20.7f, cloth);
                    Both(Part.ForeR, armAt - arm - 0.3f, 12f, -arm - 0.3f, armAt + arm + 0.3f, 12.8f, arm + 0.3f, Of(Kind.Cloth, White));
                    break;
            }
        }

        void Pauldrons()
        {
            Rgb colour = Dye(Trait.PauldronsColour);
            float x0 = armAt - arm - 0.3f, x1 = armAt + arm + 0.8f, half = arm + 0.8f;
            var plate = Of(Kind.Metal, colour);
            // They sit on the arm and rise with it.
            void Pad(float low, float high, float more, Paint paint) => Both(Part.ArmR, x0, low, -half - more, x1 + more, high, half + more, paint);
            switch (this[Trait.Pauldrons])
            {
                case 1:
                    Pad(18f, 21f, 0f, Of(Kind.Leather, colour));
                    Pad(17.4f, 18.6f, 0.2f, Of(Kind.Leather, colour * 0.75f));
                    break;
                case 2:
                    Pad(18.2f, 21.2f, 0f, plate);
                    Pad(17.6f, 18.6f, 0.25f, plate.Darker(0.8f));
                    break;
                case 3:
                    Pad(17.6f, 21.4f, 0.4f, plate);
                    Pad(16.6f, 18f, 0.7f, plate.Darker(0.8f));
                    Both(Part.ArmR, armAt - 0.4f, 21f, -half, x1 + 0.6f, 22.8f, half, plate);
                    Pad(20.6f, 21.2f, 0.55f, Of(Kind.Metal, Gold));
                    break;
                case 4:
                    Pad(18.2f, 21.2f, 0.1f, plate);
                    foreach (float z in new[] { -1.7f, 0f, 1.7f })
                    {
                        Both(Part.ArmR, armAt + 0.1f, 21f, z - 0.45f, armAt + 1f, 22.8f, z + 0.45f, Of(Kind.Metal, Steel));
                        Both(Part.ArmR, x1, 19.4f, z - 0.4f, x1 + 1.8f, 20.2f, z + 0.4f, Of(Kind.Metal, Steel));
                    }
                    break;
                case 5:
                    Pad(17.8f, 21.4f, 0.5f, Of(Kind.Fur, colour));
                    Both(Part.ArmR, armAt - arm, 21f, -half + 0.4f, x1 - 0.2f, 22.2f, half - 0.4f, Of(Kind.Fur, Lit(colour, 0.2f)));
                    break;
                case 6:
                    Both(Part.ArmR, x0, 20.4f, -half, x1, 21.2f, half, Of(Kind.Metal, Gold));
                    for (int i = 0; i < 5; i++) Both(Part.ArmR, x1 - 0.7f, 18.6f, -half + 0.1f + i * half * 0.4f, x1, 20.6f, -half + i * half * 0.4f + half * 0.3f, Of(Kind.Cloth, colour));
                    break;
                case 7:
                    Both(Part.ArmR, armAt - 1.7f, 19.2f, -2f, armAt + 2f, 22.6f, 2.2f, Of(Kind.Bone, Rgb.Mix(Bone, colour, 0.2f)), new Pic(Face.Front, ".......|KK...KK|KK...KK|...K...|.K.K.K.", null, null, ('K', Dark, false)));
                    break;
                case 8:
                {
                    var gem = Of(Kind.Gem, colour);
                    Pad(18.6f, 21f, 0f, gem);
                    Both(Part.ArmR, armAt - 0.2f, 20.8f, -1.4f, armAt + 1.2f, 24f, 0f, gem);
                    Both(Part.ArmR, armAt + 0.8f, 20.6f, 0.2f, armAt + 1.9f, 22.8f, 1.4f, gem);
                    Both(Part.ArmR, armAt + 0.1f, 23.8f, -1.1f, armAt + 0.9f, 24.8f, -0.3f, Of(Kind.Glow, Lit(colour)));
                    break;
                }
                case 9:
                    for (int i = 0; i < 3; i++) Pad(17f + i * 1.3f, 18.6f + i * 1.3f, 0.7f - i * 0.35f, Of(Kind.Fur, colour * (0.75f + 0.15f * i)));
                    Both(Part.ArmR, armAt, 20.8f, 0.4f, armAt + 1f, 21.6f, 1.4f, Of(Kind.Plain, Rose));
                    break;
                case 10:
                    Mirrored(Part.ArmR, x0, 17.6f, -half - 0.4f, x1 + 0.4f, 21.6f, half + 0.4f, plate);
                    Mirrored(Part.ArmR, x0, 16.6f, -half - 0.6f, x1 + 0.7f, 18f, half + 0.6f, plate.Darker(0.8f));
                    Mirrored(Part.ArmR, armAt, 21.4f, -0.5f, armAt + 1f, 23.6f, 0.5f, Of(Kind.Metal, Gold));
                    break;
                case 11:
                    Pad(18.4f, 21f, 0f, Of(Kind.Metal, Dark));
                    Pad(19.2f, 19.8f, 0.2f, Of(Kind.Glow, Lit(colour)));
                    Both(Part.ArmR, armAt - 0.6f, 20.8f, -0.8f, armAt + 1f, 21.6f, 0.8f, Of(Kind.Glow, Lit(colour)));
                    break;
                case 12:
                    Both(Part.ArmR, armAt - 1.8f, 18.4f, -2.2f, armAt + 2.4f, 22.2f, 2f, Of(Kind.Fur, colour * 0.7f));
                    Both(Part.ArmR, armAt - 1.2f, 18.8f, 1.6f, armAt + 1.8f, 21.8f, 3.2f, Of(Kind.Fur, colour), new Pic(Face.Front, "K....K|......|..KK..|..ww..", null, null, ('K', Dark, false), ('w', White, false)));
                    break;
            }
        }

        void Neck()
        {
            Rgb colour = Dye(Trait.NeckColour);
            var cloth = Of(Kind.Cloth, colour);
            float z = deep + 0.75f;
            void Round(float half, float low, float high, Paint paint) => Add(Part.Body, -half, low, -half, half, high, half, paint);
            void Chain(Paint paint) // A necklace that hangs in a bow
            {
                for (int i = 0; i < 4; i++) Both(Part.Body, 0.2f + i * 0.7f, 17.2f + i * i * 0.28f + i * 0.3f, z - 0.3f, 1f + i * 0.7f, 17.9f + i * i * 0.28f + i * 0.3f, z + 0.15f, paint);
            }
            switch (this[Trait.Neck])
            {
                case 1: Round(3.5f, 19.4f, 21.4f, new Paint(Kind.Cloth, colour, 2, Lit(colour, 0.4f))); break;
                case 2:
                {
                    var wool = new Paint(Kind.Cloth, colour, 1, Lit(colour, 0.45f));
                    Round(3.5f, 19.4f, 21.4f, wool);
                    Add(Part.Body, 0.8f, 13f, z - 0.4f, 2.6f, 20.4f, z + 0.5f, wool);
                    Add(Part.Cloak, -2.6f, 10.4f, -deep - 1.6f, -0.8f, 20.4f, -deep - 0.8f, wool);
                    break;
                }
                case 3:
                    Round(3.3f, 19.6f, 21.2f, cloth);
                    Add(Part.Body, -2.2f, 18.2f, z - 0.8f, 2.2f, 20f, z + 0.4f, cloth);
                    Add(Part.Body, -1.1f, 17f, z - 0.8f, 1.1f, 18.4f, z + 0.3f, cloth);
                    break;
                case 4:
                    Round(2.7f, 20.1f, 21f, Of(Kind.Cloth, White));
                    Add(Part.Body, -0.7f, 19.4f, z - 0.6f, 0.7f, 20.6f, z + 0.4f, cloth);
                    Add(Part.Body, -0.9f, 13.6f, z - 0.6f, 0.9f, 19.6f, z + 0.25f + belly * 0.8f, new Paint(Kind.Cloth, colour, 8, Lit(colour, 0.5f)));
                    break;
                case 5:
                    Round(2.7f, 20.1f, 21f, Of(Kind.Cloth, White));
                    Both(Part.Body, 0.5f, 19f, z - 0.5f, 2.3f, 21f, z + 0.5f, cloth);
                    Add(Part.Body, -0.6f, 19.4f, z - 0.4f, 0.6f, 20.6f, z + 0.7f, cloth.Darker());
                    break;
                case 6:
                    Chain(Of(Kind.Leather, Brown));
                    Add(Part.Body, -0.9f, 15.4f, z - 0.4f, 0.9f, 17.2f, z + 0.5f, Of(Kind.Metal, Gold));
                    Add(Part.Body, -0.5f, 15.8f, z - 0.2f, 0.5f, 16.8f, z + 0.75f, Of(Kind.Gem, colour));
                    break;
                case 7:
                    Chain(Of(Kind.Leather, colour));
                    for (int i = 0; i < 4; i++) Both(Part.Body, 0.15f + i * 0.75f, 15.8f + i * i * 0.28f + i * 0.4f, z - 0.2f, 0.7f + i * 0.75f, 17.4f + i * i * 0.28f + i * 0.4f, z + 0.35f, Of(Kind.Bone, Bone));
                    break;
                case 8:
                    Chain(Of(Kind.Metal, Gold));
                    Add(Part.Body, -1.2f, 15f, z - 0.3f, 1.2f, 17.4f, z + 0.4f, Of(Kind.Metal, Gold), new Pic(Face.Front, "ccc|c..|c.c|ccc", null, null, ('c', colour, false)));
                    break;
                case 9: Add(Part.Body, -chest, 19.2f, -deep - 0.9f, chest, 21.8f, deep + 0.9f, Of(Kind.Fur, colour)); break;
                case 10:
                    for (int i = 0; i < 4; i++) Add(Part.Body, -1.8f + i * 0.2f, 19.4f - i * 1.3f, z - 0.4f, 1.8f - i * 0.2f, 20.8f - i * 1.3f, z + 1f - i * 0.2f, new Paint(Kind.Cloth, Lit(colour, 0.5f), 2, Lit(colour, 0.2f)));
                    Round(3.2f, 20f, 21.2f, Of(Kind.Cloth, Lit(colour, 0.5f)));
                    break;
                case 11:
                    Chain(Of(Kind.Metal, Iron));
                    Add(Part.Body, -1f, 15.2f, z - 0.4f, 1f, 17.2f, z + 0.5f, Of(Kind.Metal, Iron));
                    Add(Part.Body, -0.6f, 15.6f, z - 0.2f, 0.6f, 16.8f, z + 0.8f, Of(Kind.Glow, Lit(colour)));
                    break;
                case 12:
                    Round(2.8f, 19.8f, 21.2f, Of(Kind.Leather, colour));
                    foreach (float x in new[] { -2f, -0.3f, 1.4f }) Add(Part.Body, x, 20.2f, 2.6f, x + 0.6f, 20.8f, 4f, Of(Kind.Metal, Steel));
                    Both(Part.Body, 2.6f, 20.2f, -0.3f, 4f, 20.8f, 0.3f, Of(Kind.Metal, Steel));
                    break;
                case 13:
                    for (int i = 0; i < 6; i++)
                    {
                        var petal = Of(Kind.Plain, i % 2 == 0 ? colour : Lit(colour, 0.6f));
                        Both(Part.Body, i * 0.62f, 16f + i * i * 0.16f, z - 0.4f, 1.3f + i * 0.62f, 17.3f + i * i * 0.16f, z + 0.5f, petal);
                    }
                    break;
                case 14:
                    for (int i = 0; i < 5; i++) Both(Part.Body, 0.1f + i * 0.66f, 16.6f + i * i * 0.2f, z - 0.3f, 0.8f + i * 0.66f, 17.3f + i * i * 0.2f, z + 0.4f, Of(Kind.Gem, i % 2 == 0 ? colour : Lit(colour, 0.4f)));
                    break;
                case 15:
                    Both(Part.Body, 0.1f, 17.2f, z - 0.3f, 1.1f, 20.6f, z + 0.15f, cloth);
                    Add(Part.Body, -1.3f, 14.8f, z - 0.3f, 1.3f, 17.4f, z + 0.4f, Of(Kind.Metal, Gold), new Pic(Face.Front, ".o.|oo.|.o.|ooo", null, null, ('o', Brown, false)));
                    break;
            }
        }
    }
}
