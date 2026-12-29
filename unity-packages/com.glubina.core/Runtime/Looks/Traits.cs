using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>Everything about the looks of a person that can be chosen. Saved by number: add new ones at the end.</summary>
    public enum Trait : byte
    {
        // Body
        Skin, SkinKind, SkinSecond, Height, Silhouette, Bulk, Shoulders, Belly, Arms, Legs, HeadSize, Tattoo, TattooColour,
        // Face
        FaceShape, Eyes, EyeColour, OtherEye, EyeGlow, Brows, BrowColour, Nose, Mouth, Ears, Cheeks, Scar, FacePaint, PaintColour,
        // Hair
        Hair, HairColour, HairMix, HairSecond, Beard, Moustache, BeardColour,
        // Clothes
        Shirt, ShirtPattern, ShirtColour, ShirtSecond, Coat, CoatColour, CoatSecond, Trousers, TrousersPattern, TrousersColour, TrousersSecond,
        Boots, BootsColour, Gloves, GlovesColour, Belt, BeltColour, Pauldrons, PauldronsColour, Neck, NeckColour,
        // Gear
        Hat, HatColour, HatSecond, Glasses, GlassesColour, Cloak, CloakEmblem, CloakColour, CloakSecond, Back, BackColour,
        // Fun
        Horns, HornsColour, Tail, TailColour, Wings, WingsColour, Above, AboveColour, Pet, PetColour, Trail, Voice, Gait, Stance, Flame, Backdrop, Gesture
    }

    public enum TraitKind : byte
    {
        /// <summary>One of several shapes.</summary>
        Choice,
        /// <summary>From little to much, the middle is usual.</summary>
        Measure,
        Colour,
        /// <summary>A colour, or 0 for the same as something else.</summary>
        MaybeColour
    }

    /// <summary>The pages of the editor.</summary>
    public enum TraitPage : byte { Body, Face, Hair, Clothes, Gear, Fun }

    /// <summary>What a person looks at while choosing.</summary>
    public enum TraitView : byte { Whole, Head, Chest, Legs, Back, BackHead }

    public readonly struct TraitInfo
    {
        public readonly TraitKind Kind;
        public readonly TraitPage Page;
        public readonly TraitView View;
        /// <summary>Values are 0 to Limit - 1.</summary>
        public readonly int Limit;
        public readonly Shades Shades;

        internal TraitInfo(TraitPage page, TraitView view, int limit) : this(page, view, limit, TraitKind.Choice, Shades.Cloth) { }

        internal TraitInfo(TraitPage page, TraitView view, int limit, TraitKind kind, Shades shades) =>
            (Page, View, Limit, Kind, Shades) = (page, view, limit, kind, shades);
    }

    public static class Traits
    {
        public const int Count = 83, Middle = 5;
        static readonly TraitInfo[] infos = new TraitInfo[Count];

        static Traits()
        {
            const TraitPage body = TraitPage.Body, face = TraitPage.Face, hair = TraitPage.Hair, clothes = TraitPage.Clothes, gear = TraitPage.Gear, fun = TraitPage.Fun;
            const TraitView whole = TraitView.Whole, head = TraitView.Head, chest = TraitView.Chest, legs = TraitView.Legs, back = TraitView.Back;
            int next = 0;
            void Pick(TraitPage page, TraitView view, int limit) => infos[next++] = new TraitInfo(page, view, limit);
            void Measure() => infos[next++] = new TraitInfo(body, whole, 2 * Middle + 1, TraitKind.Measure, Shades.Cloth);
            void Dye(TraitPage page, TraitView view, Shades shades = Shades.Cloth) => infos[next++] = new TraitInfo(page, view, Palette.Count(shades), TraitKind.Colour, shades);
            void Maybe(TraitPage page, TraitView view, Shades shades) => infos[next++] = new TraitInfo(page, view, Palette.Count(shades) + 1, TraitKind.MaybeColour, shades);

            Dye(body, whole, Shades.Skin); Pick(body, whole, 16); Dye(body, whole); Measure(); Pick(body, whole, 7);
            Measure(); Measure(); Measure(); Measure(); Measure(); Measure(); Pick(body, whole, 13); Dye(body, whole);

            Pick(face, head, 8); Pick(face, head, 24); Dye(face, head); Maybe(face, head, Shades.Cloth); Pick(face, head, 3); Pick(face, head, 12); Maybe(face, head, Shades.Hair);
            Pick(face, head, 13); Pick(face, head, 20); Pick(face, head, 14); Pick(face, head, 9); Pick(face, head, 11); Pick(face, head, 18); Dye(face, head);

            Pick(hair, head, 42); Dye(hair, head, Shades.Hair); Pick(hair, head, 9); Dye(hair, head, Shades.Hair); Pick(hair, head, 17); Pick(hair, head, 12); Maybe(hair, head, Shades.Hair);

            Pick(clothes, chest, 12); Pick(clothes, chest, 20); Dye(clothes, chest); Dye(clothes, chest); Pick(clothes, chest, 20); Dye(clothes, chest); Dye(clothes, chest);
            Pick(clothes, legs, 13); Pick(clothes, legs, 20); Dye(clothes, legs); Dye(clothes, legs);
            Pick(clothes, legs, 16); Dye(clothes, legs); Pick(clothes, chest, 12); Dye(clothes, chest); Pick(clothes, chest, 12); Dye(clothes, chest);
            Pick(clothes, chest, 13); Dye(clothes, chest); Pick(clothes, chest, 16); Dye(clothes, chest);

            Pick(gear, head, 50); Dye(gear, head); Dye(gear, head); Pick(gear, head, 22); Dye(gear, head);
            Pick(gear, back, 9); Pick(gear, back, 18); Dye(gear, back); Dye(gear, back); Pick(gear, back, 23); Dye(gear, back);

            Pick(fun, head, 16); Dye(fun, head); Pick(fun, back, 19); Dye(fun, back); Pick(fun, back, 15); Dye(fun, back);
            Pick(fun, head, 20); Dye(fun, head); Pick(fun, chest, 21); Dye(fun, chest);
            Pick(fun, whole, 16); Pick(fun, head, 12); Pick(fun, whole, 10); Pick(fun, whole, 10); Pick(fun, whole, 11); Pick(fun, whole, 8); Pick(fun, whole, 10);
            if (next != Count) throw new InvalidOperationException("Traits and their numbers do not match.");
        }

        public static TraitInfo Info(Trait trait) => infos[(int)trait];

        public static IEnumerable<Trait> On(TraitPage page)
        {
            for (int i = 0; i < Count; i++)
                if (infos[i].Page == page) yield return (Trait)i;
        }

        /// <summary>Whether this has any effect on such a person: the colour of a hat nobody wears has none.</summary>
        public static bool Matters(Trait trait, Persona person)
        {
            bool Has(Trait other) => person[other] != 0;
            switch (trait)
            {
                case Trait.SkinSecond: return Has(Trait.SkinKind);
                case Trait.TattooColour: return Has(Trait.Tattoo);
                case Trait.PaintColour: return Has(Trait.FacePaint);
                case Trait.BrowColour: return Has(Trait.Brows);
                case Trait.HairColour: return Has(Trait.Hair) || Has(Trait.Beard) || Has(Trait.Moustache) || Has(Trait.Brows);
                case Trait.HairMix: return Has(Trait.Hair);
                case Trait.HairSecond: return Has(Trait.Hair) && Has(Trait.HairMix);
                case Trait.BeardColour: return Has(Trait.Beard) || Has(Trait.Moustache);
                case Trait.ShirtPattern:
                case Trait.ShirtColour: return Has(Trait.Shirt);
                case Trait.ShirtSecond: return Has(Trait.Shirt);
                case Trait.CoatColour:
                case Trait.CoatSecond: return Has(Trait.Coat);
                case Trait.BootsColour: return Has(Trait.Boots);
                case Trait.GlovesColour: return Has(Trait.Gloves);
                case Trait.BeltColour: return Has(Trait.Belt);
                case Trait.PauldronsColour: return Has(Trait.Pauldrons);
                case Trait.NeckColour: return Has(Trait.Neck);
                case Trait.HatColour:
                case Trait.HatSecond: return Has(Trait.Hat);
                case Trait.GlassesColour: return Has(Trait.Glasses);
                case Trait.CloakEmblem:
                case Trait.CloakColour: return Has(Trait.Cloak);
                case Trait.CloakSecond: return Has(Trait.Cloak);
                case Trait.BackColour: return Has(Trait.Back);
                case Trait.HornsColour: return Has(Trait.Horns);
                case Trait.TailColour: return Has(Trait.Tail);
                case Trait.WingsColour: return Has(Trait.Wings);
                case Trait.AboveColour: return Has(Trait.Above);
                case Trait.PetColour: return Has(Trait.Pet);
                default: return true;
            }
        }
    }
}
