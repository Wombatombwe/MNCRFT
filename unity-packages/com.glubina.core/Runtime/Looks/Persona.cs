using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Glubina.Core
{
    /// <summary>Who the player is: a name and a number for each <see cref="Trait"/>. It changes nothing in the rules.</summary>
    public sealed class Persona
    {
        public const int LongestName = 18;
        const string Letters = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        const int CodeMaking = 1;

        readonly byte[] values = new byte[Traits.Count];
        string name = "";

        public Persona()
        {
            for (int i = 0; i < values.Length; i++)
                if (Traits.Info((Trait)i).Kind == TraitKind.Measure) values[i] = Traits.Middle;
        }

        /// <summary>Always a value that exists: too much becomes the most there is.</summary>
        public int this[Trait trait]
        {
            get => values[(int)trait];
            set => values[(int)trait] = (byte)Math.Max(0, Math.Min(Traits.Info(trait).Limit - 1, value));
        }

        /// <summary>One line without anything that would upset the interface.</summary>
        public string Name
        {
            get => name;
            set
            {
                var kept = new StringBuilder();
                foreach (char letter in value ?? "")
                    if ((char.IsLetterOrDigit(letter) || " -'.!?".IndexOf(letter) >= 0) && kept.Length < LongestName) kept.Append(letter);
                name = kept.ToString();
            }
        }

        public Persona Copy()
        {
            var copy = new Persona { name = name };
            values.CopyTo(copy.values, 0);
            return copy;
        }

        /// <summary>The same looks; the name does not count.</summary>
        public bool SameLooks(Persona other)
        {
            for (int i = 0; i < values.Length; i++)
                if (values[i] != other.values[i]) return false;
            return true;
        }

        /// <summary>From -1 to 1.</summary>
        internal float Measure(Trait trait) => (this[trait] - Traits.Middle) / (float)Traits.Middle;

        internal Rgb Colour(Trait trait)
        {
            TraitInfo info = Traits.Info(trait);
            return Palette.Of(info.Shades, info.Kind == TraitKind.MaybeColour ? Math.Max(0, this[trait] - 1) : this[trait]);
        }

        internal void Write(BinaryWriter to)
        {
            to.Write(name);
            to.Write((byte)values.Length);
            to.Write(values);
        }

        internal static Persona Read(BinaryReader from)
        {
            var read = new Persona { Name = from.ReadString() };
            int known = from.ReadByte();
            if (known > Traits.Count) throw new InvalidDataException("Unknown looks.");
            for (int i = 0; i < known; i++)
            {
                byte value = from.ReadByte();
                if (value >= Traits.Info((Trait)i).Limit) throw new InvalidDataException("Unknown looks.");
                read.values[i] = value;
            }
            return read;
        }

        // ---- A code to hand to a friend: every value in two letters, and two more to notice a slip.

        public string Code()
        {
            var code = new StringBuilder();
            void Add(int value) => code.Append(Letters[value >> 5]).Append(Letters[value & 31]);
            Add(CodeMaking);
            foreach (byte value in values) Add(value);
            Add(Check(values, values.Length));
            return code.ToString();
        }

        /// <summary>Null when this is no code. Spaces, dashes and small letters do not matter.</summary>
        public static Persona FromCode(string code)
        {
            var numbers = new List<int>();
            foreach (char given in code ?? "")
            {
                if (char.IsWhiteSpace(given) || given == '-') continue;
                char letter = char.ToUpperInvariant(given);
                int value = Letters.IndexOf(letter == 'O' ? '0' : letter == 'I' || letter == 'L' ? '1' : letter);
                if (value < 0 || numbers.Count > 2 * Traits.Count + 4) return null;
                numbers.Add(value);
            }
            int count = numbers.Count / 2 - 2;
            if (numbers.Count % 2 != 0 || count < 1 || count > Traits.Count) return null;
            int At(int i) => numbers[2 * i] * 32 + numbers[2 * i + 1];
            if (At(0) != CodeMaking) return null;
            var read = new Persona();
            var given2 = new byte[count];
            for (int i = 0; i < count; i++)
            {
                int value = At(i + 1);
                if (value >= Traits.Info((Trait)i).Limit) return null;
                given2[i] = read.values[i] = (byte)value;
            }
            return Check(given2, count) == At(count + 1) ? read : null;
        }

        static int Check(byte[] bytes, int count)
        {
            uint sum = 7;
            for (int i = 0; i < count; i++) sum = unchecked(sum * 31 + bytes[i]);
            return (int)((sum ^ sum >> 10 ^ sum >> 20) & 1023);
        }

        // ---- Chance.

        /// <summary>Someone new. On one page only when it is given; the rest stays.</summary>
        public void Shuffle(Random random, TraitPage? page = null)
        {
            for (int i = 0; i < Traits.Count; i++)
            {
                var trait = (Trait)i;
                if (page.HasValue && Traits.Info(trait).Page != page) continue;
                this[trait] = Roll(random, trait);
            }
            // Clothes go together: only two or three colours in all.
            if (page.HasValue && page != TraitPage.Clothes && page != TraitPage.Gear) return;
            int[] set = Matching(random);
            foreach (Trait trait in Dyes)
                if (!page.HasValue || Traits.Info(trait).Page == page) this[trait] = set[random.Next(set.Length)];
        }

        static readonly Trait[] Dyes =
        {
            Trait.ShirtColour, Trait.ShirtSecond, Trait.CoatColour, Trait.CoatSecond, Trait.TrousersColour, Trait.TrousersSecond, Trait.BootsColour, Trait.GlovesColour,
            Trait.BeltColour, Trait.PauldronsColour, Trait.NeckColour, Trait.HatColour, Trait.HatSecond, Trait.CloakColour, Trait.CloakSecond, Trait.BackColour
        };

        static int[] Matching(Random random)
        {
            int hue = random.Next(Palette.Across), other = (hue + new[] { 0, 1, 2, 5, 7, 9 }[random.Next(6)]) % Palette.Across;
            int Row(int row, int column) => row * Palette.Across + column;
            return new[] { Row(3, hue), Row(4, hue), Row(5, hue), Row(6, hue), Row(5, other), Row(3, other), Row(0, random.Next(4)), Row(0, 9 + random.Next(4)), Row(5, 1), Row(6, 1) };
        }

        int Roll(Random random, Trait trait)
        {
            TraitInfo info = Traits.Info(trait);
            int any = random.Next(info.Limit);
            bool Rare(int one) => random.Next(one) != 0;
            switch (trait)
            {
                case Trait.Skin: return Rare(4) ? random.Next(2 * Palette.Across) : any;
                case Trait.SkinKind: return Rare(5) ? random.Next(2) : any;
                case Trait.EyeGlow: return Rare(6) ? 0 : any;
                case Trait.OtherEye: return Rare(8) ? 0 : any;
                case Trait.BrowColour:
                case Trait.BeardColour: return Rare(7) ? 0 : any;
                case Trait.HairColour: return Rare(4) ? random.Next(2 * Palette.Across) : any;
                case Trait.HairMix: return Rare(3) ? 0 : any;
                case Trait.Eyes: return Rare(3) ? random.Next(9) : any;
                case Trait.Ears: return Rare(3) ? random.Next(4) : any;
                case Trait.Shirt: return 1 + random.Next(info.Limit - 1);
                case Trait.Tattoo:
                case Trait.FacePaint:
                case Trait.Scar:
                case Trait.Glasses:
                case Trait.Horns:
                case Trait.Tail:
                case Trait.Wings:
                case Trait.Above:
                case Trait.Pet:
                case Trait.Trail: return Rare(4) ? 0 : any;
                case Trait.Beard:
                case Trait.Moustache:
                case Trait.Hat:
                case Trait.Cloak:
                case Trait.Pauldrons:
                case Trait.Back: return random.Next(2) == 0 ? 0 : any;
                default:
                    // Most people are of middling size.
                    return info.Kind == TraitKind.Measure ? (random.Next(info.Limit) + random.Next(info.Limit) + 1) / 2 : any;
            }
        }
    }

    /// <summary>What the player has tried on: the last looks, and those put away for later.</summary>
    public sealed class Wardrobe
    {
        public const int Hangers = 12;
        const uint Magic = 0x524C4C47; // "GLLR"
        const int Version = 1;

        readonly Persona[] kept = new Persona[Hangers];
        /// <summary>The looks chosen last, or null.</summary>
        public Persona Last { get; set; }

        public Persona this[int hanger]
        {
            get => kept[hanger];
            set => kept[hanger] = value;
        }

        public byte[] ToBytes()
        {
            var content = new MemoryStream();
            using (var to = new BinaryWriter(content))
            {
                void Put(Persona looks)
                {
                    to.Write(looks != null);
                    looks?.Write(to);
                }
                Put(Last);
                to.Write(Hangers);
                foreach (Persona looks in kept) Put(looks);
            }
            return Sealed.Pack(Magic, Version, content.ToArray());
        }

        /// <summary>Throws <see cref="InvalidDataException"/> when the file is damaged or from a newer game.</summary>
        public static Wardrobe FromBytes(byte[] file)
        {
            byte[] content = Sealed.Unpack(Magic, 1, Version, file, out _);
            try
            {
                using var from = new BinaryReader(new MemoryStream(content));
                Persona Take() => from.ReadBoolean() ? Persona.Read(from) : null;
                var wardrobe = new Wardrobe { Last = Take() };
                int count = from.ReadInt32();
                if (count < 0 || count > Hangers) throw new InvalidDataException("Too many looks.");
                for (int i = 0; i < count; i++) wardrobe.kept[i] = Take();
                return wardrobe;
            }
            catch (EndOfStreamException e)
            {
                throw new InvalidDataException("The file is cut short.", e);
            }
        }
    }
}
