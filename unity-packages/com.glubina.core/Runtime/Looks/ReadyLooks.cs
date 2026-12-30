using System;

namespace Glubina.Core
{
    /// <summary>People made beforehand: the first four for the heroes, the rest to begin from.</summary>
    public static class ReadyLooks
    {
        /// <summary>Colours for what is not worn yet, so that nothing is plain white when it is tried on.</summary>
        internal const string Usual = "SkinSecond=#7a4a2c EyeColour=#3a6ad0 TattooColour=#2c3448 PaintColour=#a82c2c HairSecond=#c08040 ShirtColour=#8a5a3a ShirtSecond=#d8c090 CoatColour=#6a4a30 CoatSecond=#c89a48 " +
            "TrousersColour=#4a4440 TrousersSecond=#7a6a58 BootsColour=#4a3222 GlovesColour=#5a3c28 BeltColour=#4a3222 PauldronsColour=#98a0ac NeckColour=#a83232 HatColour=#8a5a34 HatSecond=#d8a838 " +
            "GlassesColour=#3a3430 CloakColour=#a02828 CloakSecond=#e0b040 BackColour=#7a5434 HornsColour=#d8c8a8 TailColour=#8a5a34 WingsColour=#c8b8e8 AboveColour=#f0d048 PetColour=#d08a40";

        static readonly string[] looks =
        {
            // Warrior
            "Skin=#dfa479 EyeColour=#3a6ad0 Brows=1 Hair=2 HairColour=#5c4028 Beard=2 Mouth=6 Bulk=6 Shoulders=7 Shirt=1 ShirtColour=#a33939 ShirtSecond=#4a2222 Coat=8 CoatColour=#a8b0bc CoatSecond=#d8a838 Trousers=1 TrousersColour=#46444a Boots=3 BootsColour=#4a3222 Gloves=2 GlovesColour=#5a3c28 Belt=2 BeltColour=#4a3222 Pauldrons=2 PauldronsColour=#a8b0bc Cloak=1 CloakColour=#a02828 CloakSecond=#e0b040 CloakEmblem=10 Stance=1",
            // Archer
            "Skin=#f0c4a4 EyeColour=#3a9a50 Brows=1 Hair=10 HairColour=#983e1c Mouth=1 Bulk=4 Shirt=1 ShirtColour=#d8cca8 ShirtSecond=#8a7a50 Coat=10 CoatColour=#6a5030 CoatSecond=#3a5a30 Trousers=1 TrousersColour=#4a5a34 Boots=3 BootsColour=#5a4028 Gloves=3 GlovesColour=#5a4028 Belt=5 BeltColour=#5a4028 Hat=19 HatColour=#3a6a38 HatSecond=#8ab050 Cloak=2 CloakColour=#3a6a38 CloakSecond=#8ab050 CloakEmblem=9 Back=3 BackColour=#6a4a2c Ears=3",
            // Mage
            "Skin=#fbe3d3 EyeColour=#8a50d0 EyeGlow=1 Brows=5 Hair=6 HairColour=#dcd8d2 Beard=4 Moustache=2 Mouth=0 Belly=6 Shirt=10 ShirtColour=#3a3a7a ShirtSecond=#d8b040 Coat=13 CoatColour=#4a40a0 CoatSecond=#d8b040 Boots=1 BootsColour=#3a2a40 Belt=4 Neck=11 NeckColour=#80c0f0 Hat=10 HatColour=#4a40a0 HatSecond=#f0d860 Back=12 BackColour=#6a3a30",
            // Sapper
            "Skin=#d29468 EyeColour=#7a5a30 Brows=5 Hair=3 HairColour=#17141c Beard=1 Cheeks=7 Mouth=3 Shirt=6 ShirtColour=#d8d0c0 ShirtSecond=#a89878 Coat=3 CoatColour=#4a6080 CoatSecond=#7a5a38 Trousers=1 TrousersColour=#4a6080 Boots=2 BootsColour=#3a2c20 Gloves=1 GlovesColour=#6a4a30 Belt=11 BeltColour=#5a3c24 Hat=1 HatColour=#e0b030 HatSecond=#a87820 Glasses=5 GlassesColour=#7a7068 Back=1 BackColour=#7a5a38 Stance=2",
            // Digger
            "Skin=#dfa479 EyeColour=#4a6a90 Brows=5 Hair=2 HairColour=#8f6538 Beard=3 Moustache=2 Cheeks=1 Height=3 Bulk=8 Belly=7 Shirt=4 ShirtPattern=5 ShirtColour=#a03a34 ShirtSecond=#2a2a30 Coat=3 CoatColour=#4a5a7a CoatSecond=#6a4a2c Trousers=1 TrousersColour=#4a5a7a Boots=3 BootsColour=#4a3222 Gloves=1 GlovesColour=#8a6a40 Belt=5 BeltColour=#5a3c24 Hat=1 HatColour=#a8b0bc HatSecond=#6a7078 Back=5 BackColour=#60c0e0",
            // Knight
            "Skin=#f0c4a4 EyeColour=#3a6ad0 Brows=1 Hair=2 HairColour=#c0924e Bulk=6 Shoulders=8 Shirt=1 ShirtColour=#30407a Coat=9 CoatColour=#c0c8d4 CoatSecond=#d8a838 Trousers=9 TrousersColour=#c0c8d4 TrousersSecond=#d8a838 Boots=7 BootsColour=#c0c8d4 Gloves=5 GlovesColour=#c0c8d4 Pauldrons=3 PauldronsColour=#c0c8d4 Hat=5 HatColour=#c0c8d4 HatSecond=#3050a0 Cloak=1 CloakColour=#3050a0 CloakSecond=#e8d8a0 CloakEmblem=8 Stance=1 Gait=2",
            // Captain
            "Skin=#c48458 EyeColour=#6a4a2a Brows=3 Hair=9 HairColour=#17141c Beard=6 Moustache=3 Scar=1 Mouth=6 Shirt=9 ShirtColour=#e8e0d0 ShirtSecond=#c8b890 Coat=18 CoatColour=#7a2430 CoatSecond=#d8b040 Trousers=2 TrousersColour=#3a3440 Boots=3 BootsColour=#2a2018 Belt=6 BeltColour=#3a2418 Hat=18 HatColour=#2a2630 HatSecond=#d8b040 Glasses=7 GlassesColour=#2a2018 Pet=3 PetColour=#e04030 Gait=3 Voice=1",
            // Witch
            "Skin=#9cc46a EyeColour=#e0c030 EyeGlow=1 Brows=3 Nose=4 Mouth=8 Cheeks=6 Hair=6 HairColour=#6a6a72 Bulk=3 Shirt=11 ShirtColour=#3a2a4a ShirtSecond=#7a4a9a Coat=13 CoatColour=#3a2a4a CoatSecond=#7a4a9a Boots=9 BootsColour=#2a2230 Belt=7 BeltColour=#4a3222 Hat=9 HatColour=#3a2a4a HatSecond=#7a4a9a Pet=5 PetColour=#2a2a30 Trail=12 Flame=4",
            // Plague doctor
            "Skin=#f4f4f0 EyeColour=#2a2a2a Hair=0 Height=7 Bulk=3 Shirt=1 ShirtColour=#2a2a30 Coat=6 CoatColour=#34302e CoatSecond=#1e1c1c Trousers=1 TrousersColour=#2a2826 Boots=3 BootsColour=#241e1a Gloves=2 GlovesColour=#3a2a20 Belt=7 BeltColour=#4a3222 Hat=11 HatColour=#2a2624 HatSecond=#5a2a24 Glasses=13 GlassesColour=#5a4a3a Pet=2 PetColour=#24242c Trail=9 Gait=5",
            // Samurai
            "Skin=#f3c9b4 EyeColour=#3a2a20 Eyes=2 Brows=4 Hair=19 HairColour=#17141c Moustache=5 Shirt=9 ShirtColour=#3a3440 ShirtSecond=#d8d0c0 Coat=10 CoatColour=#8a2a2a CoatSecond=#d8a838 Trousers=2 TrousersPattern=7 TrousersColour=#3a3a5a TrousersSecond=#5a5a8a Boots=5 BootsColour=#c8a868 Gloves=6 GlovesColour=#8a2a2a Belt=3 BeltColour=#d8a838 Pauldrons=11 PauldronsColour=#c04030 Hat=39 HatColour=#8a2a2a HatSecond=#3a3440 Back=20 BackColour=#a02c2c Stance=1",
            // Bones
            "Skin=#f4f4f0 SkinKind=0 Eyes=13 EyeColour=#50e0a0 EyeGlow=2 Nose=10 Mouth=10 Ears=10 Hair=0 Bulk=0 Arms=2 Legs=2 Shirt=0 ShirtColour=#2a2630 Coat=17 CoatColour=#e8e0c8 CoatSecond=#3a3034 Trousers=4 TrousersColour=#4a3a3a Boots=0 Belt=10 BeltColour=#4a3222 Hat=7 HatColour=#d8a838 HatSecond=#50e0a0 Cloak=4 CloakColour=#3a3440 CloakSecond=#50e0a0 CloakEmblem=3 Trail=15 Flame=5 Gait=5",
            // Diver
            "Skin=#dfa479 EyeColour=#3090b0 Brows=2 Hair=2 HairColour=#8f6538 Beard=9 Shirt=7 ShirtColour=#c8a070 ShirtSecond=#7a5a38 Coat=2 CoatColour=#c0904c CoatSecond=#8a6030 Trousers=11 TrousersColour=#c0904c TrousersSecond=#8a6030 Boots=7 BootsColour=#6a6a70 Gloves=1 GlovesColour=#8a4a30 Belt=2 BeltColour=#5a3c24 Hat=42 HatColour=#c88a40 HatSecond=#e8c070 Back=13 BackColour=#4a7a90 Pet=11 PetColour=#e05a3a Above=15 AboveColour=#f0a040 Trail=5 Gait=4",
            // Machine
            "Skin=#a4acb6 SkinKind=10 SkinSecond=#6a7480 Eyes=22 EyeColour=#40e0f0 EyeGlow=2 Nose=10 Mouth=18 Ears=13 Hair=0 FaceShape=3 Bulk=7 Shoulders=7 Shirt=0 Coat=8 CoatColour=#d07a30 CoatSecond=#40484f Trousers=9 TrousersColour=#8a929c TrousersSecond=#d07a30 Boots=14 BootsColour=#6a7480 Gloves=5 GlovesColour=#d07a30 Tail=13 TailColour=#8a929c Back=19 BackColour=#d8b040 Horns=11 HornsColour=#40e0f0 Voice=5 Gait=4 Trail=1 Flame=3",
            // Of ice
            "Skin=#c8e8f0 EyeColour=#50b0f0 EyeGlow=1 Eyes=20 Brows=1 Mouth=11 Hair=41 HairColour=#fbf7ee HairMix=5 HairSecond=#38a0d8 Bulk=3 Silhouette=2 Shirt=11 ShirtColour=#a0d8f0 ShirtSecond=#f0f8ff Trousers=8 TrousersColour=#a0d8f0 TrousersSecond=#f0f8ff Boots=1 BootsColour=#f0f8ff Neck=14 NeckColour=#60b0f0 Hat=8 HatColour=#d0e4f0 HatSecond=#40a0f0 Cloak=8 CloakColour=#5090d0 CloakSecond=#e0f4ff CloakEmblem=13 Wings=10 WingsColour=#80c8f0 Trail=3 Flame=3 Stance=5",
            // Imp of fire
            "Skin=#c04a40 SkinKind=12 EyeColour=#ffd040 Eyes=8 EyeGlow=2 Brows=3 Mouth=9 Ears=3 Hair=30 HairColour=#e89a4c HairSecond=#f0d838 Beard=5 Height=3 Shirt=0 Coat=15 CoatColour=#3a2a28 CoatSecond=#3a2a28 Trousers=4 TrousersColour=#3a2a28 Boots=12 BootsColour=#4a2620 Gloves=9 GlovesColour=#3a2a28 Horns=4 HornsColour=#3a3030 Tail=5 TailColour=#c04038 Wings=2 WingsColour=#8a2a28 Trail=1 Flame=1 Gait=1",
            // Keeper of the woods
            "Skin=#5c8a3e SkinKind=9 SkinSecond=#4a3a20 EyeColour=#e0f070 EyeGlow=1 Brows=1 Ears=4 Hair=31 HairColour=#58b048 HairSecond=#f078a0 Beard=14 BeardColour=0 Height=8 Bulk=4 Shirt=0 Coat=0 Trousers=7 TrousersColour=#5a7a34 TrousersSecond=#7a5a30 Boots=13 BootsColour=#5a4428 Gloves=9 GlovesColour=#5a7a34 Neck=13 NeckColour=#e080b0 Horns=5 HornsColour=#8a6a44 Cloak=7 CloakColour=#4a8a3a CloakSecond=#c0d060 Pet=1 PetColour=#8a6a48 Trail=2 Gait=5",
            // Of the night
            "Skin=#d0d6dc EyeColour=#e03030 EyeGlow=2 Eyes=4 Brows=3 Mouth=7 Ears=3 Hair=23 HairColour=#17141c Bulk=4 Height=7 Shirt=4 ShirtColour=#e8e4e0 ShirtSecond=#a02028 Coat=19 CoatColour=#2a2030 CoatSecond=#7a1a28 Trousers=3 TrousersColour=#241e28 Boots=4 BootsColour=#1a1618 Neck=10 NeckColour=#a02028 Cloak=5 CloakColour=#3a1a24 CloakSecond=#7a1a28 CloakEmblem=11 Pet=13 PetColour=#3a3040 Trail=13 Flame=6 Gait=2 Stance=5",
            // Cook
            "Skin=#f6d3bd EyeColour=#5a8a40 Brows=2 Cheeks=1 Nose=2 Mouth=1 Hair=2 HairColour=#b54e22 Moustache=3 Bulk=9 Belly=9 Shirt=1 ShirtColour=#f0ece4 ShirtSecond=#c83a34 Coat=4 CoatColour=#f0ece4 CoatSecond=#c83a34 Trousers=2 TrousersPattern=4 TrousersColour=#4a4a52 TrousersSecond=#d8d8d8 Boots=11 BootsColour=#c08a50 Neck=3 NeckColour=#c83a34 Hat=22 HatColour=#f0ece4 Back=16 Pet=15 PetColour=#f0d040 Voice=2",
            // Jester
            "Skin=#fbe3d3 EyeColour=#8040c0 OtherEye=60 Eyes=20 FacePaint=12 PaintColour=#d03050 Nose=6 Mouth=19 Hair=3 HairColour=#e04858 Bulk=3 Shirt=9 ShirtPattern=9 ShirtColour=#7a3aa0 ShirtSecond=#e0b030 Coat=0 Trousers=5 TrousersPattern=9 TrousersColour=#e0b030 TrousersSecond=#7a3aa0 Boots=9 BootsColour=#7a3aa0 Neck=10 NeckColour=#e0b030 Hat=28 HatColour=#7a3aa0 HatSecond=#e0b030 Belt=6 BeltColour=#d03050 Above=10 AboveColour=#f0d050 Trail=8 Voice=3 Gait=6 Stance=6",
            // Pumpkin
            "Skin=#8c5634 EyeColour=#ffb030 Hair=0 Shirt=1 ShirtPattern=13 ShirtColour=#5a4a34 ShirtSecond=#8a7a4a Coat=1 CoatColour=#3a4a2c CoatSecond=#c06a20 Trousers=2 TrousersPattern=13 TrousersColour=#4a3a2c TrousersSecond=#7a6a3a Boots=10 BootsColour=#a87a30 Belt=4 Hat=30 HatColour=#e07a20 Neck=3 NeckColour=#c06a20 Cloak=4 CloakColour=#3a3440 CloakSecond=#e08a30 Above=14 AboveColour=#ff9a30 Pet=17 PetColour=#c0f0d0 Trail=12 Flame=1 Backdrop=2",
            // In a box
            "Skin=#e8b48e EyeColour=#4a4a4a Hair=0 Height=3 Shirt=8 ShirtColour=#5a7a4a ShirtSecond=#d8c8a0 Trousers=4 TrousersColour=#5a6a80 Boots=15 BootsColour=#e8a0b8 Hat=31 HatColour=#c09a68 HatSecond=#5a4a34 Gloves=4 GlovesColour=#e05a4a Back=21 BackColour=#c83a34 Above=8 AboveColour=#f0d860 Voice=4 Gait=1 Stance=4",
            // Cat
            "Skin=#f3c9b4 EyeColour=#50c060 Eyes=9 Nose=1 Mouth=1 Ears=6 Cheeks=1 Moustache=11 Hair=5 HairColour=#dd7e36 HairMix=3 HairSecond=#f8ecc8 Bulk=4 Silhouette=2 Shirt=8 ShirtPattern=17 ShirtColour=#e080a0 ShirtSecond=#f8e0e8 Trousers=6 TrousersColour=#4a5a80 TrousersSecond=#e8a04a Boots=15 BootsColour=#e09a50 Gloves=4 GlovesColour=#e09a50 Neck=8 NeckColour=#e05a4a Tail=1 TailColour=#e09a50 Pet=4 PetColour=#a8a8b0 Trail=4 Voice=6 Gait=1",
            // Fox of the shrine
            "Skin=#f0f0f0 EyeColour=#e0a030 EyeGlow=1 Eyes=4 Brows=0 Hair=41 HairColour=#fbf7ee Glasses=16 GlassesColour=#c83030 Bulk=3 Shirt=9 ShirtColour=#f4f0e8 ShirtSecond=#c83030 Trousers=8 TrousersColour=#c03030 TrousersSecond=#e8c050 Boots=5 BootsColour=#8a4a30 Belt=3 BeltColour=#c03030 Tail=16 TailColour=#f0e8d8 Ears=5 Above=14 AboveColour=#60a0f0 Trail=11 Flame=3 Gait=5 Stance=5",
            // King under the mountain
            "Skin=#e8b48e EyeColour=#4a7ab0 Brows=5 Nose=2 Hair=6 HairColour=#cc6428 Beard=11 Moustache=8 Height=2 Bulk=9 Belly=7 Shirt=5 ShirtColour=#5a2a5a ShirtSecond=#d8a838 Coat=9 CoatColour=#d8a838 CoatSecond=#8a2a3a Trousers=9 TrousersColour=#a07830 TrousersSecond=#d8a838 Boots=6 BootsColour=#6a5038 Gloves=8 GlovesColour=#40c080 Belt=6 BeltColour=#5a2a5a Pauldrons=5 PauldronsColour=#7a6048 Neck=15 NeckColour=#a02c2c Hat=7 HatColour=#e8b830 HatSecond=#e03040 Cloak=5 CloakColour=#8a2430 CloakSecond=#e8d8b0 CloakEmblem=8 Trail=6 Stance=1 Gait=2 Voice=1",
            // Golem
            "Skin=#7a828e SkinKind=8 SkinSecond=#5a8a40 Eyes=13 EyeColour=#60f0a0 EyeGlow=2 Nose=10 Mouth=16 Ears=10 Hair=33 HairColour=#38b080 HairSecond=#40c8c8 FaceShape=3 Height=9 Bulk=10 Shoulders=10 Arms=8 HeadSize=2 Tattoo=1 TattooColour=#60f0a0 Shirt=0 Coat=0 Trousers=0 TrousersColour=#4a5a34 Boots=0 Pauldrons=8 PauldronsColour=#40c090 Back=18 BackColour=#40c090 Pet=19 PetColour=#8a929c Voice=5 Gait=4 Flame=5",
            // From the grave
            "Skin=#7aa84a SkinKind=14 SkinSecond=#a0a860 Eyes=5 EyeColour=#d0d040 Brows=0 Scar=6 Mouth=14 Cheeks=4 Hair=21 HairColour=#47321f Shirt=2 ShirtPattern=13 ShirtColour=#5a6a5a ShirtSecond=#8a8060 Trousers=4 TrousersPattern=13 TrousersColour=#4a4a5a TrousersSecond=#6a5a48 Boots=0 Gloves=6 GlovesColour=#b0a890 Neck=4 NeckColour=#7a2a2a Above=16 AboveColour=#a0c040 Trail=9 Voice=7 Gait=3 Stance=3",
            // Musician
            "Skin=#8c5634 EyeColour=#e09a30 Brows=2 Mouth=3 Hair=17 HairColour=#241d20 HairMix=1 HairSecond=#38a0d8 Beard=5 Shirt=4 ShirtPattern=19 ShirtColour=#f0d040 ShirtSecond=#3a3a7a Coat=1 CoatColour=#7a4a2c CoatSecond=#e0a040 Trousers=2 TrousersPattern=2 TrousersColour=#3a4a8a TrousersSecond=#5a6ab0 Boots=2 BootsColour=#7a4a2c Glasses=10 GlassesColour=#f078a0 Hat=14 HatColour=#a03a34 HatSecond=#7a2a28 Neck=14 NeckColour=#40c0a0 Back=11 BackColour=#c87830 Above=10 AboveColour=#f0a0e0 Trail=8 Voice=2 Gait=6 Stance=6",
            // A bird person
            "Skin=#4f9ab8 SkinKind=7 SkinSecond=#f0d060 EyeColour=#f0a030 Eyes=1 Nose=8 Mouth=0 Ears=10 Hair=13 HairColour=#38a0d8 HairMix=1 HairSecond=#f0d838 Legs=7 Bulk=3 Shirt=3 ShirtColour=#e8e0d0 Coat=1 CoatColour=#3a6a8a CoatSecond=#f0d060 Trousers=4 TrousersColour=#6a5038 Boots=13 BootsColour=#e09a40 Wings=7 WingsColour=#50a8d0 Tail=9 TailColour=#40b0a0 Neck=1 NeckColour=#e05a4a Trail=14 Voice=8 Gait=1"
        };

        public static int Count => looks.Length;

        public static Persona Of(int number) => Read(Usual + " " + looks[number]);

        /// <summary>A person from words like "Hair=3 HairColour=#5c4028". What comes later counts.</summary>
        internal static Persona Read(string words)
        {
            var person = new Persona();
            foreach (string part in words.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] sides = part.Split('=');
                var trait = (Trait)Enum.Parse(typeof(Trait), sides[0]);
                TraitInfo info = Traits.Info(trait);
                if (sides[1][0] == '#') person[trait] = Palette.Near(info.Shades, sides[1].Substring(1)) + (info.Kind == TraitKind.MaybeColour ? 1 : 0);
                else
                {
                    int value = int.Parse(sides[1]);
                    if (value >= info.Limit) throw new InvalidOperationException($"No such {trait}: {value}.");
                    person[trait] = value;
                }
            }
            return person;
        }

        /// <summary>How this hero looks when nobody has chosen anything.</summary>
        public static Persona Of(Hero hero) => Of((int)hero);
    }
}
