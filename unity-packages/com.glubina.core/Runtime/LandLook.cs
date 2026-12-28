namespace Glubina.Core
{
    /// <summary>What the land looks like from far away, without making any of it.</summary>
    public sealed partial class Land
    {
        /// <summary>One place of the land as it is seen from afar.</summary>
        public struct Sight
        {
            public int Top;
            public Block Skin;
            public Biome Biome;
            /// <summary>Metres of tree over the land, 0 where none stands, and what is on it.</summary>
            public int Tree;
            public Block Leaves;
        }

        /// <summary>The middle of a square of the land with sides of the given width.</summary>
        public Sight Far(int x, int z, int wide)
        {
            Place place = Top(x, z), aside = Top(x + 3, z + 3);
            var seen = new Sight { Top = place.Top, Biome = place.Biome, Skin = Block.Air };
            if (place.Top < Sea)
            {
                seen.Top = Sea;
                seen.Skin = place.Cold ? Block.Ice : Block.Air;
                return seen;
            }
            seen.Skin = Skin(place, x, place.Top - 1, z, System.Math.Abs(aside.Top - place.Top));
            if (seen.Skin == Block.Air) seen.Skin = Block.Stone;
            float thick = Rise(Grain(Seed + 210, x / 38f, z / 38f), -0.3f, 0.35f), often;
            switch (place.Biome)
            {
                case Biome.Forest: often = 0.55f + 0.45f * thick; seen.Leaves = Block.Leaves; break;
                case Biome.Gold: often = 0.5f + 0.4f * thick; seen.Leaves = Block.GoldLeaves; break;
                case Biome.Blossom: often = 0.3f + 0.4f * thick; seen.Leaves = Block.Blossom; break;
                case Biome.Taiga: often = 0.45f + 0.5f * thick; seen.Leaves = Block.Needles; break;
                case Biome.Swamp: often = 0.4f + 0.3f * thick; seen.Leaves = Block.Leaves; break;
                case Biome.Snow: often = 0.15f * thick; seen.Leaves = Block.Needles; break;
                case Biome.Meadow: often = 0.12f * thick; seen.Leaves = Block.Leaves; break;
                default: return seen;
            }
            if (Luck(190, x, 0, z) < often) seen.Tree = 5 + (int)(Luck(191, x, 0, z) * 5f);
            return seen;
        }
    }
}
