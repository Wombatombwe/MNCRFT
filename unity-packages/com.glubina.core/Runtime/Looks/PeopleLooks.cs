using System;

namespace Glubina.Core
{
    /// <summary>How the peoples of the land look. The same number is always the same person.</summary>
    public static class PeopleLooks
    {
        /// <summary>So many different people of each calling are sewn; more would only take room.</summary>
        public const int Faces = 3;

        static readonly string[] skins =
        {
            "f6d3bd e8b48e dfa479 c48458 a0653e 78482c",
            "fff0e8 fbe3d3 f3c9b4 ffdccb e9bfa0 fff0e8",
            "f0c4a4 e8b48e dfa479 d29468 b98262 e8b48e",
            "9cc46a 7aa84a 5c8a3e 4a7a52 7aa84a 5c8a3e",
            "c8a070 a4acb6 7a828e 6a5a48 c8a070 a4acb6"
        };

        static readonly string[] hairs =
        {
            "47321f 5c4028 8f6538 c0924e 17141c 983e1c",
            "f2dca2 fbf7ee e8c67e dcd8d2 cc6428 58b048",
            "983e1c cc6428 8f6538 5c4028 c4c0ba 17141c",
            "17141c 241d20 3a1812 17141c 6a6a72 c02838",
            "17141c 17141c 17141c 17141c 17141c 17141c"
        };

        /// <summary>Two colours of cloth each people likes, for one after another.</summary>
        static readonly string[] cloths =
        {
            "a33939/d8c090 30507a/d8d0c0 6a7a3a/d8c8a0 8a5a3a/e0d0a8 7a3a5a/d8c0a0 4a6080/c8b890",
            "3a7a4a/e8d890 5a9a7a/f0f0e0 e8e4d8/6aa070 6a5a9a/d8d0f0 3a6a5a/d8b040 b0707a/f8e8e8",
            "8a3a2a/d8a838 4a5a7a/c89a48 5a4a3a/d8a838 6a2a3a/c0a070 3a5a4a/d8a838 7a5a2a/e0c070",
            "6a3a24/a82c2c 4a3a2c/c8a070 7a2a24/2a2220 5a4a34/a82c2c 3a2a24/c04a30 6a5434/7a1a18",
            "8a5a34/40484f 5a4a40/c07a40 a86038/3a3430 40484f/c89a48 6a4030/a08050 4a5048/b06a38"
        };

        static readonly string[] bodies =
        {
            "Brows=1",
            // Tall, slender, with long ears.
            "Ears=3 Height=8 Bulk=2 Silhouette=4 Eyes=1 EyeColour=#3ab070 Brows=6 FaceShape=4 Gait=8 Stance=5 Shirt=5 Trousers=3 Boots=3 BootsColour=#5a4a30 Belt=3 BeltColour=#8a7a4a",
            // Short, broad, bearded.
            "Height=0 Bulk=10 Shoulders=9 Belly=7 Legs=2 HeadSize=7 Beard=4 Moustache=2 Brows=5 Nose=2 Cheeks=1 Gait=4 Stance=1 Shirt=6 Trousers=2 Boots=3 Belt=2 BeltColour=#4a3222",
            // Green, large, with tusks.
            "Height=8 Bulk=9 Shoulders=10 Arms=7 HeadSize=4 FaceShape=3 Ears=4 Mouth=8 Brows=3 EyeColour=#e0a030 Gait=4 Stance=3 Shirt=0 Coat=15 CoatColour=#5a3c28 Trousers=6 TrousersColour=#4a3a2c Boots=8 BootsColour=#3e2a1c Gloves=6 Belt=4",
            // Plates, rivets, a fire within. Nothing about them is new.
            "SkinKind=10 SkinSecond=#4a4038 Nose=10 Mouth=18 Ears=13 Hair=0 Brows=0 EyeColour=#ffa030 EyeGlow=2 FaceShape=3 Scar=10 Height=7 Bulk=8 Shoulders=8 HeadSize=4 Back=23 BackColour=#a86038 " +
            "Shirt=0 Coat=8 Trousers=9 Boots=7 BootsColour=#4a4038 Gloves=11 GlovesColour=#6a5a48 Gait=4 Voice=5"
        };

        static string Clothes(Race race, Calling calling)
        {
            bool dwarf = race == Race.Dwarf, orc = race == Race.Orc, elf = race == Race.Elf;
            if (race == Race.Machine)
                switch (calling)
                {
                    case Calling.Builder: return "Eyes=12 Hat=1 HatColour=#d8a030 HatSecond=#4a4038 Belt=5 BeltColour=#4a3222";
                    case Calling.Farmer: return "Eyes=22 Hat=50 HatColour=#6a5a48 HatSecond=#c07a40 Coat=4 CoatColour=#4a3a2c";
                    case Calling.Woodcutter: return "Eyes=19 Hat=2 HatColour=#7a4030 HatSecond=#4a4038 Pauldrons=2 PauldronsColour=#6a5a48";
                    case Calling.Miner: return "Eyes=12 Hat=42 HatColour=#a86038 HatSecond=#4a4038 Bulk=10";
                    case Calling.Carrier: return "Eyes=22 Back=4 BackColour=#a86038 Hat=50 HatColour=#4a4038 HatSecond=#a08050";
                    case Calling.Smith: return "Eyes=19 Hat=50 HatColour=#3a3430 HatSecond=#c07a40 Coat=4 CoatColour=#5a3c28 Bulk=9";
                    case Calling.Guard: return "Eyes=22 EyeColour=#ff4020 Coat=9 Hat=4 HatColour=#6a5a48 HatSecond=#a86038 Pauldrons=4 PauldronsColour=#6a5a48 Height=9";
                    default: return "Eyes=15 Hat=13 HatColour=#2e2018 HatSecond=#a83232 Neck=5 NeckColour=#a83232";
                }
            switch (calling)
            {
                case Calling.Builder:
                    return orc ? "Belt=5 Neck=7 Hat=17 HatColour=#a82c2c" : elf ? "Belt=5 Coat=1 CoatColour=#8a7a4a Hat=17 HatColour=#6aa070" : "Coat=3 CoatColour=#5a5040 Belt=5 Hat=1 HatColour=#d8a030 HatSecond=#7a5a30";
                case Calling.Farmer:
                    return orc ? "Back=5 Hat=0" : elf ? "Hat=34 HatColour=#58a048 Back=5 BackColour=#8a7a4a" : dwarf ? "Hat=21 HatColour=#8a3a2a Coat=4 CoatColour=#6a5a40" : "Hat=20 HatColour=#d8b060 HatSecond=#a33939 Coat=3 CoatColour=#4a6080 Boots=2";
                case Calling.Woodcutter:
                    return orc ? "Pauldrons=5 PauldronsColour=#4a3222" : elf ? "Cloak=7 CloakColour=#4a8a3a Coat=10 CoatColour=#6a5434" : dwarf ? "Shirt=4 ShirtPattern=5 Hat=16 HatColour=#a33939" : "Shirt=4 ShirtPattern=5 ShirtColour=#a33939 ShirtSecond=#2a2220 Hat=15 HatColour=#6a4a30 Gloves=2";
                case Calling.Miner:
                    return (orc ? "" : "Cheeks=7 ") + "Hat=1 HatColour=#8a6a3a HatSecond=#5a4a34 Gloves=1 Belt=5";
                case Calling.Carrier:
                    return orc ? "Back=4 BackColour=#5a3c28" : elf ? "Back=2 BackColour=#8a7a4a Hat=19 HatColour=#5a8a5a" : "Back=" + (dwarf ? "6" : "2") + " BackColour=#7a5434 Hat=" + (dwarf ? "21" : "14") + " HatColour=#5a6a4a";
                case Calling.Smith:
                    return (orc ? "Coat=4" : "Shirt=6 Coat=4") + " CoatColour=#4a3222 Gloves=2 GlovesColour=#3e2a1c Glasses=" + (elf ? "0" : "5") + " Cheeks=7 Hat=0";
                case Calling.Guard:
                    switch (race)
                    {
                        case Race.Elf: return "Coat=10 CoatColour=#4a7a4a CoatSecond=#d8b040 Cloak=1 CloakColour=#2e5a3a CloakSecond=#d8b040 CloakEmblem=9 Hat=8 HatColour=#d8b040 Back=3 Brows=3";
                        case Race.Dwarf: return "Coat=9 CoatColour=#a8b0bc CoatSecond=#d8a838 Trousers=9 TrousersColour=#8a929c Hat=6 HatColour=#a8b0bc HatSecond=#d8a838 Boots=7 BootsColour=#8a929c";
                        case Race.Orc: return "Coat=17 CoatColour=#d8c8a8 CoatSecond=#3e2a1c Pauldrons=4 PauldronsColour=#5a5450 Hat=6 HatColour=#5a5450 HatSecond=#d8c8a8 FacePaint=8 PaintColour=#a82c2c";
                        default: return "Coat=7 CoatColour=#a8b0bc CoatSecond=#30407a Hat=4 HatColour=#a8b0bc HatSecond=#d8a838 Boots=3 Gloves=5 GlovesColour=#98a0ac Cloak=2 CloakColour=#30407a CloakSecond=#d8a838 CloakEmblem=8";
                    }
                default:
                    return orc ? "Hat=32 HatColour=#5a5450 Belly=9 Coat=4 CoatColour=#8a7a60" : elf ? "Coat=0 Shirt=10 Hat=35 HatColour=#d8b040" : "Coat=4 CoatColour=#f0ece4 Hat=22 HatColour=#f0ece4 Belly=8 Cheeks=1 Mouth=1";
            }
        }

        /// <summary>What someone holds at work, or null. Everybody uses what their people make.</summary>
        public static Arm? ToolOf(Race race, Calling calling)
        {
            Ore ore = race == Race.Elf ? Ore.Crystal : race == Race.Orc ? Ore.Stone : race == Race.Machine ? Ore.Copper : Ore.Iron;
            switch (calling)
            {
                case Calling.Builder: return new Arm(ArmKind.Hammer, race == Race.Elf ? Ore.Gold : ore);
                case Calling.Farmer: return race == Race.Machine ? new Arm(ArmKind.Sledge, ore) : new Arm(race == Race.Dwarf ? ArmKind.Spade : ArmKind.Sickle, ore);
                case Calling.Woodcutter: return new Arm(ArmKind.Hatchet, ore);
                case Calling.Miner: return new Arm(race == Race.Machine ? ArmKind.Drill : ArmKind.Pick, ore);
                case Calling.Smith: return new Arm(ArmKind.Hammer, Ore.Iron);
                case Calling.Guard: return new Arm(race == Race.Elf ? ArmKind.Longbow : race == Race.Orc || race == Race.Human ? ArmKind.Bow : ArmKind.Crossbow, ore == Ore.Stone ? Ore.Copper : ore);
                default: return null;
            }
        }

        public static Persona Of(Race race, Calling calling, int face)
        {
            var random = new Random((int)race * 1009 + (int)calling * 131 + face * 17 + 5);
            string Any(string all, char between = ' ')
            {
                string[] some = all.Split(between);
                return some[random.Next(some.Length)];
            }
            string cloth = Any(cloths[(int)race]), first = cloth.Split('/')[0], second = cloth.Split('/')[1];
            string words = $"{ReadyLooks.Usual} Skin=#{Any(skins[(int)race])} HairColour=#{Any(hairs[(int)race])} ShirtColour=#{first} ShirtSecond=#{second} CoatColour=#{first} CoatSecond=#{second} TrousersColour=#{second} {Face(race, random)} {bodies[(int)race]} {Clothes(race, calling)}";
            if (race != Race.Orc && race != Race.Machine) words += " TrousersColour=#" + Any("4a4440 5a4a3a 3a4a5a 5a5a44");
            return ReadyLooks.Read(words);
        }

        static string Face(Race race, Random random)
        {
            string Of(string trait, params int[] all) => $" {trait}={all[random.Next(all.Length)]}";
            switch (race)
            {
                case Race.Human:
                    bool long_ = random.Next(2) == 0;
                    return Of("Height", 4, 5, 6) + Of("Bulk", 4, 5, 6) + Of("Nose", 0, 1, 3) + Of("Mouth", 0, 1, 6) + Of("Trousers", 1, 2) + " Boots=2 Belt=1 Shirt=5"
                        + (long_ ? Of("Hair", 6, 7, 10, 27, 11) + " Beard=0" : Of("Hair", 2, 4, 5, 26) + Of("Beard", 0, 1, 2, 3) + Of("Moustache", 0, 0, 2));
                case Race.Elf: return Of("Hair", 6, 9, 27, 35, 41) + Of("Mouth", 0, 6, 11) + Of("Tattoo", 0, 0, 8) + " TattooColour=#5aa070";
                case Race.Dwarf: return Of("Hair", 2, 10, 21, 0) + Of("Mouth", 0, 1, 16);
                case Race.Orc: return Of("Hair", 0, 13, 17, 18, 11) + Of("Tattoo", 0, 2, 3) + " TattooColour=#2a2220" + Of("Neck", 0, 7, 12) + Of("FacePaint", 0, 2, 4) + " PaintColour=#a82c2c";
                default: return "";
            }
        }
    }
}
