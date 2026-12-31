using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>Puts one column of the land together: rock, tunnels, caverns and water, and then everything that grows and stands there.</summary>
    public sealed partial class Land
    {
        const int Size = World.ChunkSize, Brim = 2;

        /// <summary>One column in the making. Whatever reaches over its edge is cut off here and drawn again by the neighbour.</summary>
        sealed class Draft
        {
            public readonly Column Column;
            public readonly int X, Z;
            public readonly Place[] Places = new Place[Size * Size];
            public readonly Cave[] Caves = new Cave[Size * Size * Storeys];
            /// <summary>Buildings that reach into the column.</summary>
            public readonly List<Ruin> Ruins = new List<Ruin>();
            public readonly List<Town> Towns = new List<Town>();
            /// <summary>Where it all goes when nothing but a plan is drawn.</summary>
            readonly Action<int, int, int, Block, ushort> paper;

            public Draft(Action<int, int, int, Block, ushort> paper) => this.paper = paper;

            public Draft(int cx, int cz)
            {
                Column = new Column(cx, cz, Height);
                X = cx * Size;
                Z = cz * Size;
            }

            public bool Holds(int x, int y, int z) => paper == null && (uint)(x - X) < Size && (uint)(z - Z) < Size && (uint)y < Height;

            /// <summary>Whether something with this reach around a place touches the column.</summary>
            public bool Near(int x, int z, int reach) => x + reach >= X && z + reach >= Z && x - reach < X + Size && z - reach < Z + Size;

            public Block Get(int x, int y, int z) => Column.Get(x, y, z);

            public void Put(int x, int y, int z, Block block, ushort look = 0)
            {
                if (paper != null)
                {
                    paper(x, y, z, block, look);
                    return;
                }
                if (!Holds(x, y, z)) return;
                Column.Put(x, y, z, block, look);
                if (block != Block.Air) Column.Write(Column.Damp, x, y, z, 0);
            }

            /// <summary>Only where nothing is yet.</summary>
            public void Fill(int x, int y, int z, Block block)
            {
                if (Holds(x, y, z) && Column.Get(x, y, z) == Block.Air && Column.DampAt(x, y, z) == 0) Column.Put(x, y, z, block);
            }

            public void Wet(int x, int y, int z, bool gas = false)
            {
                if (!Holds(x, y, z)) return;
                Column.Put(x, y, z, Block.Air);
                Column.Write(Column.Damp, x, y, z, (byte)(gas ? World.Full << 4 : World.Full));
            }

            public bool Solid(int x, int y, int z) => Blocks.IsSolid(Column.Get(x, y, z));
        }

        internal Column Make(int cx, int cz)
        {
            var draft = new Draft(cx, cz);
            Shape(draft);
            // Trees keep away from buildings that stand beyond the edge too.
            draft.Ruins.AddRange(RuinsNear(draft.X + Size / 2, draft.Z + Size / 2, Size / 2 + Math.Max(GardenReach + 3, 16)));
            foreach (TownSite site in SitesOfTowns(draft.X + Size / 2, draft.Z + Size / 2, Size / 2 + 4))
                if (TownIn(site) is Town town) draft.Towns.Add(town);
            Trees(draft);
            Gardens(draft);
            Mines(draft);
            Bubbles(draft);
            Meetings(draft);
            Buildings(draft);
            TownsHere(draft);
            Keep(draft);
            Small(draft);
            return draft.Column;
        }

        void Shape(Draft draft)
        {
            const int wide = Size + 2 * Brim;
            var around = new Place[wide * wide];
            for (int z = 0; z < wide; z++)
            for (int x = 0; x < wide; x++) around[x + z * wide] = Top(draft.X + x - Brim, draft.Z + z - Brim);
            int cx = draft.Column.X, cz = draft.Column.Z;
            var bendA = new Weave(Seed + 11, cx, cz, BendAcross, BendDown);
            var bendB = new Weave(Seed + 23, cx, cz, BendAcross, BendDown);
            var vein = new Weave(Seed + 37, cx, cz, 4, 4);
            var other = new Weave(Seed + 53, cx, cz, 4, 4);
            for (int lz = 0; lz < Size; lz++)
            for (int lx = 0; lx < Size; lx++)
            {
                int x = draft.X + lx, z = draft.Z + lz, at = lx + lz * Size;
                Place place = draft.Places[at] = around[lx + Brim + (lz + Brim) * wide];
                int top = place.Top, lowest = top, steep = 0;
                for (int dz = -Brim; dz <= Brim; dz++)
                for (int dx = -Brim; dx <= Brim; dx++)
                {
                    int next = around[lx + Brim + dx + (lz + Brim + dz) * wide].Top;
                    lowest = Math.Min(lowest, next);
                    if (Math.Abs(dx) + Math.Abs(dz) == 1) steep = Math.Max(steep, Math.Abs(next - top));
                }
                for (int storey = 0; storey < Storeys; storey++) draft.Caves[at * Storeys + storey] = CaveAt(storey, x, z, top);
                bool high = top > Ground + 10;
                // Great lenses of other rock: granite where this is high, marble where it is low.
                float mass = Grain(Seed + 250, x / 42f, z / 42f), shift = Grain(Seed + 251, x / 90f, z / 90f) * 14f;
                for (int y = 0; y < top; y++)
                {
                    int storey = StoreyOf(y);
                    ref Cave cave = ref draft.Caves[at * Storeys + storey];
                    Block block;
                    if (y == 0 || (y == 1 && Luck(1, x, y, z) < 0.5f)) block = Block.Bedrock;
                    else if (cave.Open(y))
                    {
                        if (y < Lakes[storey])
                        {
                            if (storey == 3) draft.Column.Put(x, y, z, Block.Magma);
                            else if (cave.Biome == Biome.IceCaves && y == Lakes[storey] - 1 && cave.Ceiling > y + 1) draft.Column.Put(x, y, z, Block.Ice);
                            else draft.Wet(x, y, z);
                        }
                        continue;
                    }
                    else
                    {
                        float a = bendA.At(x, y, z);
                        if (a > 0.443f && a < 0.557f && Winds(a, bendB.At(x, y, z)) && MayOpen(x, y, z, top, lowest, cave, storey)) continue;
                        block = y >= top - 6 ? Skin(place, x, y, z, steep) : Block.Air;
                        if (block == Block.Air && cave.Wide > -0.05f) block = Wall(cave, storey, x, y, z);
                        if (block == Block.Air)
                        {
                            Layer layer = LayerAt(y);
                            // The inside of a mountain is stone up to its peak.
                            if (high && layer <= Layer.Roots && y > Ground - 16) layer = Layer.Stone;
                            block = Generator.Rock(layer, vein.At(x, y, z), other.At(x, y, z));
                            if (place.Biome == Biome.Canyon && y > Sea - 12 && (block == Block.Dirt || block == Block.Stone || block == Block.Gravel)) block = Band(y, x, z);
                            else if (block == Block.Stone || block == Block.Slate || block == Block.Basalt) block = Rarer(block, layer, mass, shift, y, high, vein.At(x, y, z), other.At(x, y, z));
                        }
                        else if (block == Block.Stone && place.Biome == Biome.Peaks && y >= top - 6) block = mass > 0.2f ? Block.Granite : mass < -0.3f ? Block.Marble : block;
                    }
                    draft.Column.Put(x, y, z, block);
                }
                for (int y = top; y < Sea; y++)
                    if (place.Cold && y == Sea - 1) draft.Column.Put(x, y, z, Block.Ice);
                    else draft.Wet(x, y, z);
            }
        }

        static Layer LayerAt(int y)
        {
            if (y >= Ground - 4) return Layer.Surface;
            float depth = 1f - y / (float)Ground;
            return depth < 0.18f ? Layer.Roots : depth < 0.48f ? Layer.Stone : depth < 0.76f ? Layer.Crystal : Layer.Ember;
        }

        /// <summary>What lies here in place of plain rock: a lens of granite or marble, or an ore that is seldom met.</summary>
        static Block Rarer(Block rock, Layer layer, float mass, float shift, int y, bool high, float vein, float other)
        {
            if (layer == Layer.Stone || layer == Layer.Crystal)
            {
                if (vein < 0.27f && other < 0.27f) return Block.SilverOre;
                if (other > 0.75f && vein < 0.28f && (high || layer == Layer.Crystal)) return Block.EmeraldOre;
            }
            if (layer >= Layer.Crystal && vein > 0.74f && other < 0.27f) return Block.RubyOre;
            if (layer == Layer.Ember) return rock;
            float away = Math.Abs(Mod(y + (int)shift, 36) - 18);
            return layer == Layer.Stone && mass * 46f > away + 4f ? Block.Granite : mass * 46f < -away - 9f ? Block.Marble : rock;
        }

        /// <summary>Stripes of the canyons, the same at one height for miles.</summary>
        Block Band(int y, int x, int z)
        {
            y += (int)Math.Round(Grain(Seed + 88, x / 60f, z / 60f) * 2.5f);
            float luck = Luck(2, 0, y, 0);
            return luck < 0.32f ? Block.Clay : luck < 0.56f ? Block.RedSandstone : luck < 0.74f ? Block.PaleClay : luck < 0.82f ? Block.Sandstone : luck < 0.92f ? Block.Clay : Block.RedSandstone;
        }

        /// <summary>The top of the land, a few rows deep.</summary>
        Block Skin(in Place place, int x, int y, int z, int steep)
        {
            int down = place.Top - 1 - y;
            float patch = Grain(Seed + 201, x / 11f, z / 11f) + (Luck(3, x, 0, z) - 0.5f) * 0.25f;
            if (place.Top <= Sea)
            {
                // Beds and banks.
                if (down > 2) return Block.Air;
                if (place.Biome == Biome.Swamp) return Block.Mud;
                return place.Biome == Biome.Canyon ? Block.RedSand : place.Cold || patch > 0.32f ? Block.Gravel : Block.Sand;
            }
            switch (place.Biome)
            {
                case Biome.Desert: return down < 4 ? Block.Sand : Block.Sandstone;
                case Biome.Canyon: return down < 2 && steep < 3 && (place.Top < Sea + 6 || patch > 0.05f) ? Block.RedSand : Band(y, x, z);
                case Biome.Peaks:
                {
                    float snow = place.Top + patch * 9f;
                    if (steep >= 4) return down == 0 && snow > 214f ? Block.Snow : Block.Stone;
                    if (snow > 200f || (place.Cold && snow > 180f)) return down < 2 ? Block.Snow : Block.Stone;
                    if (steep >= 3 || patch > 0.3f) return Block.Stone;
                    return down == 0 ? Block.Grass : down < 3 ? Block.Dirt : Block.Stone;
                }
            }
            if (steep >= 4) return down < 5 ? Block.Stone : Block.Air;
            // Low shores of still water.
            if (place.Top <= Sea + 1 && place.Biome != Biome.Swamp && !place.Cold && patch > -0.2f) return down < 3 ? Block.Sand : Block.Dirt;
            if (down > 0) return down < 4 ? Block.Dirt : Block.Air;
            if (place.Biome == Biome.Snow || (place.Cold && patch > -0.25f)) return Block.Snow;
            if (place.Biome == Biome.Swamp) return patch > 0.15f ? Block.Mud : Block.Grass;
            if (place.Biome == Biome.Taiga || place.Biome == Biome.Forest) return patch > (place.Biome == Biome.Taiga ? 0.12f : 0.38f) ? Block.Moss : Block.Grass;
            return Block.Grass;
        }

        /// <summary>What a great cavern is lined with, or air where plain rock goes on.</summary>
        Block Wall(in Cave cave, int storey, int x, int y, int z)
        {
            float luck = Luck(4, x, y, z);
            if (!cave.There) return Block.Air;
            int above = y - cave.Ceiling, below = cave.Floor - 1 - y;
            bool pillar = y >= cave.Floor && y < cave.Ceiling;
            bool wet = cave.Floor <= Lakes[storey];
            if (!pillar && above > 3 + (int)(luck * 2f) && y > cave.Roof + 2) return Block.Air;
            if (!pillar && above < 0 && below > 3) return Block.Air;
            bool floor = !pillar && above < 0;
            float patch = Grain(Seed + 205 + storey, x / 8f, z / 8f + y * 0.06f) + (luck - 0.5f) * 0.3f;
            switch (cave.Biome)
            {
                case Biome.RootGarden:
                    if (floor) return below > 0 ? Block.Dirt : wet ? Block.Mud : Block.Moss;
                    return patch > 0.25f ? Block.Timber : patch < -0.2f ? Block.Moss : Block.Dirt;
                case Biome.Grotto:
                    if (floor) return below > 0 ? Block.Gravel : wet ? (patch > 0f ? Block.Sand : Block.Gravel) : Block.Moss;
                    return patch > 0.05f ? Block.MossStone : patch < -0.22f ? Block.Marble : Block.Stone;
                case Biome.MushroomWood:
                    if (floor) return below > 0 ? Block.Dirt : wet ? Block.Mud : Block.Mycelium;
                    return patch > 0.2f ? Block.Mycelium : patch < -0.28f ? Block.MossStone : Block.Stone;
                case Biome.MossHalls:
                    if (floor) return below > 0 ? Block.MossStone : wet ? (patch > 0.1f ? Block.Sand : Block.MossStone) : Block.Moss;
                    return patch > 0.3f ? Block.Jade : patch > -0.05f ? Block.MossStone : patch < -0.3f ? Block.Moss : Block.Stone;
                case Biome.Geode:
                    if (patch > (floor ? 0.24f : 0.12f)) return Block.Amethyst;
                    return patch < -0.38f && !floor ? Block.Crystal : Block.Slate;
                case Biome.IceCaves:
                    if (floor) return below > 1 ? Block.Slate : wet ? Block.Gravel : Block.Snow;
                    return patch > 0.27f ? Block.Frost : above > 1 ? Block.Slate : Block.Ice;
                case Biome.EmberFields:
                    if (floor) return patch > 0.36f ? Block.Magma : patch > 0.26f || below < 2 && wet ? Block.Obsidian : patch < -0.25f && below == 0 ? Block.Ash : Block.Basalt;
                    return patch > 0.4f ? Block.Magma : patch > 0.3f ? Block.Obsidian : Block.Basalt;
                default:
                    if (floor) return patch > 0.42f ? Block.Magma : patch > 0.36f ? Block.Obsidian : below < 2 ? Block.Ash : Block.Basalt;
                    return patch > 0.3f ? Block.Ash : Block.Basalt;
            }
        }

        // ---- Trees

        const int TreeStep = 5, TreeReach = 7;

        void Trees(Draft draft)
        {
            for (int gz = Floor(draft.Z - TreeReach, TreeStep); gz * TreeStep < draft.Z + Size + TreeReach; gz++)
            for (int gx = Floor(draft.X - TreeReach, TreeStep); gx * TreeStep < draft.X + Size + TreeReach; gx++)
            {
                float luck = Luck(110, gx, 0, gz);
                // Cheap things first: most places have no tree at all.
                if (luck > 0.9f) continue;
                int x = gx * TreeStep + (int)(Luck(111, gx, 0, gz) * TreeStep), z = gz * TreeStep + (int)(Luck(112, gx, 0, gz) * TreeStep);
                if (!draft.Near(x, z, TreeReach)) continue;
                int fromX = x - Camp.X, fromZ = z - Camp.Z;
                if (fromX * fromX + fromZ * fromZ < 15 * 15 || Built(draft, x, z, SkyStorey, 2) || InTown(draft, x, z)) continue;
                Place place = Top(x, z);
                float thick = Rise(Grain(Seed + 210, x / 38f, z / 38f), -0.3f, 0.35f);
                // Kinds that keep together.
                float grove = Grain(Seed + 241, x / 64f, z / 64f);
                bool shore = !place.Cold && place.Top <= Sea + (place.Biome == Biome.Desert ? 5 : 2);
                float often;
                switch (place.Biome)
                {
                    case Biome.Meadow: often = 0.05f + 0.12f * thick + (grove > 0.1f ? 0.06f : 0f); break;
                    case Biome.Forest: often = 0.42f + 0.45f * thick; break;
                    case Biome.Gold: often = 0.36f + 0.4f * thick; break;
                    case Biome.Blossom: often = grove > 0.12f ? 0.88f : 0.18f + 0.3f * thick; break;
                    case Biome.Taiga: often = 0.35f + 0.5f * thick; break;
                    case Biome.Snow: often = 0.04f + 0.2f * thick; break;
                    case Biome.Peaks: often = place.Top < 196 ? 0.25f * thick : 0f; break;
                    case Biome.Desert: often = shore ? 0.2f : 0.055f; break;
                    case Biome.Canyon: often = 0.11f; break;
                    default: often = 0.3f + 0.25f * thick; break;
                }
                if (luck > often) continue;
                int top = place.Top;
                if (top < (place.Biome == Biome.Swamp ? Sea - 1 : Sea + 1) || TunnelAt(x, top - 1, z)) continue;
                if (Math.Abs(Top(x + 1, z).Top - top) > 2 || Math.Abs(Top(x, z + 1).Top - top) > 2) continue;
                float tall = Luck(113, x, 0, z);
                int kind = (int)(Luck(114, x, 0, z) * 100);
                if (shore && place.Biome != Biome.Swamp && place.Biome != Biome.Taiga && place.Biome != Biome.Snow && kind < 80)
                {
                    Palm(draft, x, top, z, 5 + (int)(tall * 5));
                    continue;
                }
                switch (place.Biome)
                {
                    case Biome.Gold:
                        if (grove > 0.08f ? kind < 88 : kind >= 78 && kind < 90) Maple(draft, x, top, z, 5 + (int)(tall * 4));
                        else if (kind < 78) Birch(draft, x, top, z, 6 + (int)(tall * 4));
                        else if (kind < 94) Oak(draft, x, top, z, 5 + (int)(tall * 3), Block.GoldLeaves);
                        else Boulder(draft, x, top, z, 1.4f + tall);
                        break;
                    case Biome.Blossom:
                        if (grove > 0.12f && kind < 90) Canes(draft, x, top, z, 7 + (int)(tall * 6));
                        else if (kind < 88) Cherry(draft, x, top, z, 4 + (int)(tall * 3));
                        else Boulder(draft, x, top, z, 1.3f + tall);
                        break;
                    case Biome.Taiga:
                    case Biome.Snow:
                    case Biome.Peaks:
                        if (place.Biome == Biome.Taiga && grove > 0.05f && kind < 55) Redwood(draft, x, top, z, 16 + (int)(tall * 12));
                        else if (kind < 90 || place.Biome == Biome.Peaks) Spruce(draft, x, top, z, 7 + (int)(tall * tall * 9), place.Cold || top > 188);
                        else Boulder(draft, x, top, z, 1.5f + tall * 1.4f);
                        break;
                    case Biome.Desert:
                        if (kind < 85) Cactus(draft, x, top, z, 2 + (int)(tall * 3), kind);
                        else Dead(draft, x, top, z, 3 + (int)(tall * 2), kind);
                        break;
                    case Biome.Canyon:
                        if (kind < 40) Acacia(draft, x, top, z, 3 + (int)(tall * 3));
                        else if (kind < 62) Dead(draft, x, top, z, 3 + (int)(tall * 3), kind);
                        else Cactus(draft, x, top, z, 2 + (int)(tall * 2), kind);
                        break;
                    case Biome.Swamp:
                        if (grove > 0.3f && kind < 60) Canes(draft, x, top, z, 6 + (int)(tall * 5));
                        else Willow(draft, x, top, z, 6 + (int)(tall * 3));
                        break;
                    default:
                        if (kind < 10 && place.Biome == Biome.Forest) Boulder(draft, x, top, z, 1.3f + tall * 1.2f);
                        else if (place.Biome == Biome.Forest && grove > 0.2f && kind < 80) Maple(draft, x, top, z, 5 + (int)(tall * 4));
                        else if (place.Biome == Biome.Meadow && grove > 0.1f) Acacia(draft, x, top, z, 3 + (int)(tall * 3));
                        else if (kind < 26 && place.Biome == Biome.Forest) Birch(draft, x, top, z, 6 + (int)(tall * 3), Block.Leaves);
                        else if (kind > 72) Giant(draft, x, top, z, 8 + (int)(tall * 4));
                        else Oak(draft, x, top, z, 4 + (int)(tall * 3), Block.Leaves);
                        break;
                }
            }
        }

        static void Trunk(Draft draft, int x, int y, int z, int tall, Block wood)
        {
            // Down a little, so that no trunk hangs over a dent in the land.
            for (int i = -1; i < tall; i++) draft.Put(x, y + i, z, wood);
        }

        /// <summary>A ragged ball of leaves.</summary>
        void Crown(Draft draft, int x, int y, int z, float across, float up, Block leaves)
        {
            int far = (int)Math.Ceiling(across), high = (int)Math.Ceiling(up);
            if (!draft.Near(x, z, far)) return;
            for (int dy = -high; dy <= high; dy++)
            for (int dz = -far; dz <= far; dz++)
            for (int dx = -far; dx <= far; dx++)
            {
                float away = (dx * dx + dz * dz) / (across * across) + dy * dy / (up * up);
                if (away > 1f || (away > 0.72f && Luck(115, x + dx, y + dy, z + dz) < 0.35f)) continue;
                draft.Fill(x + dx, y + dy, z + dz, leaves);
            }
        }

        void Oak(Draft draft, int x, int y, int z, int tall, Block leaves)
        {
            Trunk(draft, x, y, z, tall, Block.Timber);
            Crown(draft, x, y + tall - 1, z, 2.6f, 2.3f, leaves);
        }

        void Giant(Draft draft, int x, int y, int z, int tall)
        {
            Trunk(draft, x, y, z, tall, Block.Timber);
            foreach (Cell side in Cell.Sideways)
                if (Luck(116, x + side.X, 0, z + side.Z) < 0.7f) Trunk(draft, x + side.X, y, z + side.Z, 1, Block.Timber);
            Crown(draft, x, y + tall - 1, z, 3.6f, 2.8f, Block.Leaves);
            for (int i = 0; i < 3; i++)
            {
                double turn = (Luck(117, x, i, z) + i) * Math.PI * 2 / 3;
                int bx = x + (int)Math.Round(Math.Cos(turn) * 2.6), bz = z + (int)Math.Round(Math.Sin(turn) * 2.6), by = y + tall - 3 - i;
                draft.Put((x + bx) / 2, by - 1, (z + bz) / 2, Block.Timber);
                draft.Put(bx, by, bz, Block.Timber);
                Crown(draft, bx, by + 1, bz, 2.4f, 1.7f, Block.Leaves);
            }
        }

        void Birch(Draft draft, int x, int y, int z, int tall, Block leaves = Block.GoldLeaves)
        {
            Trunk(draft, x, y, z, tall, Block.Birch);
            Crown(draft, x, y + tall - 1, z, 2.2f, 3.2f, leaves);
        }

        void Cherry(Draft draft, int x, int y, int z, int tall)
        {
            Trunk(draft, x, y, z, tall, Block.Cherry);
            int leanX = Luck(118, x, 0, z) < 0.5f ? 1 : -1, leanZ = Luck(119, x, 0, z) < 0.5f ? 1 : -1;
            // Two boughs, and flat clouds of blossom on them.
            for (int i = 0; i < 2; i++)
            {
                int sx = i == 0 ? leanX : -leanX, sz = i == 0 ? 0 : leanZ, up = y + tall - 1 + i;
                draft.Put(x + sx, up, z + sz, Block.Cherry);
                draft.Put(x + 2 * sx, up + 1, z + 2 * sz, Block.Cherry);
                Crown(draft, x + 2 * sx, up + 2, z + 2 * sz, 3.4f, 1.8f, Block.Blossom);
            }
            Crown(draft, x, y + tall + 2, z, 3f, 2f, Block.Blossom);
        }

        void Spruce(Draft draft, int x, int y, int z, int tall, bool white)
        {
            Trunk(draft, x, y, z, tall, Block.Spruce);
            float wide = Math.Min(4.2f, 1.6f + tall * 0.2f);
            for (int up = 2; up <= tall + 1; up++)
            {
                // Skirts, each wider at its lower end.
                float part = 1f - (up - 2) / (float)(tall);
                float reach = Math.Max(0.2f, wide * part * ((tall + 1 - up) % 3 == 2 ? 1.05f : (tall + 1 - up) % 3 == 1 ? 0.72f : 0.4f));
                int far = (int)Math.Ceiling(reach);
                for (int dz = -far; dz <= far; dz++)
                for (int dx = -far; dx <= far; dx++)
                {
                    if (dx * dx + dz * dz > reach * reach + 0.3f) continue;
                    draft.Fill(x + dx, y + up, z + dz, Block.Needles);
                }
            }
            draft.Fill(x, y + tall + 1, z, Block.Needles);
            if (!white) return;
            int around = (int)Math.Ceiling(wide);
            for (int dz = -around; dz <= around; dz++)
            for (int dx = -around; dx <= around; dx++)
            {
                if (!draft.Holds(x + dx, 0, z + dz) || Luck(120, x + dx, 0, z + dz) < 0.3f) continue;
                for (int up = tall + 2; up > 2; up--)
                {
                    if (draft.Get(x + dx, y + up, z + dz) != Block.Needles) continue;
                    draft.Put(x + dx, y + up, z + dz, Block.Snow);
                    break;
                }
            }
        }

        void Willow(Draft draft, int x, int y, int z, int tall)
        {
            Trunk(draft, x, y, z, tall, Block.Spruce);
            foreach (Cell side in Cell.Sideways) Trunk(draft, x + side.X, y, z + side.Z, 1 + (int)(Luck(121, x + side.X, 0, z + side.Z) * 2.5f), Block.Spruce);
            Crown(draft, x, y + tall, z, 4f, 1.7f, Block.Leaves);
            for (int dz = -4; dz <= 4; dz++)
            for (int dx = -4; dx <= 4; dx++)
            {
                int away = dx * dx + dz * dz;
                if (away < 8 || away > 15 || Luck(122, x + dx, 0, z + dz) < 0.5f) continue;
                int down = 1 + (int)(Luck(123, x + dx, 0, z + dz) * 4f);
                for (int i = 1; i <= down; i++) draft.Fill(x + dx, y + tall - i, z + dz, Block.Leaves);
            }
        }

        void Maple(Draft draft, int x, int y, int z, int tall)
        {
            Trunk(draft, x, y, z, tall, Block.Maple);
            Crown(draft, x, y + tall, z, 3.1f, 2.6f, Block.RedLeaves);
            for (int i = 0; i < 2; i++)
            {
                double turn = (Luck(420, x, i, z) + i) * Math.PI;
                int bx = x + (int)Math.Round(Math.Cos(turn) * 2.2), bz = z + (int)Math.Round(Math.Sin(turn) * 2.2), by = y + tall - 2 - i;
                draft.Put((x + bx) / 2, by - 1, (z + bz) / 2, Block.Maple);
                draft.Put(bx, by, bz, Block.Maple);
                Crown(draft, bx, by + 1, bz, 2.2f, 1.6f, Block.RedLeaves);
            }
        }

        /// <summary>A leaning trunk that forks, with a flat roof on each arm.</summary>
        void Acacia(Draft draft, int x, int y, int z, int tall)
        {
            Trunk(draft, x, y, z, tall, Block.Acacia);
            int way = (int)(Luck(421, x, 0, z) * 4);
            Cell lean = Cell.Sideways[way], other = Cell.Sideways[(way + 2) % 4];
            for (int i = 1; i <= 3; i++) draft.Put(x + lean.X * i, y + tall - 2 + i, z + lean.Z * i, Block.Acacia);
            Crown(draft, x + lean.X * 3, y + tall + 2, z + lean.Z * 3, 3.5f, 1.2f, Block.AcaciaLeaves);
            for (int i = 1; i <= 2; i++) draft.Put(x + other.X * i, y + tall - 2 + i, z + other.Z * i, Block.Acacia);
            Crown(draft, x + other.X * 2, y + tall + 1, z + other.Z * 2, 2.6f, 1.1f, Block.AcaciaLeaves);
        }

        /// <summary>A bent trunk and long leaves that hang down at their ends.</summary>
        void Palm(Draft draft, int x, int y, int z, int tall)
        {
            int way = (int)(Luck(422, x, 0, z) * 4), bend = tall / 2 + (int)(Luck(423, x, 0, z) * 2);
            Cell lean = Cell.Sideways[way];
            for (int i = -1; i < tall; i++)
            {
                if (i == bend || i == tall - 1 && tall > 7)
                {
                    draft.Put(x, y + i, z, Block.Palm);
                    x += lean.X;
                    z += lean.Z;
                }
                draft.Put(x, y + i, z, Block.Palm);
            }
            y += tall;
            draft.Fill(x, y, z, Block.PalmLeaves);
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dz == 0) continue;
                bool slant = dx != 0 && dz != 0;
                int far = slant ? 2 : 3 + (Luck(424, x + dx, y, z + dz) < 0.5f ? 1 : 0);
                for (int k = 1; k <= far; k++) draft.Fill(x + dx * k, y + (slant ? k > 1 ? -1 : 0 : k == far ? -1 : k == 2 ? 1 : 0), z + dz * k, Block.PalmLeaves);
                if (!slant) draft.Fill(x + dx * far, y - 2, z + dz * far, Block.PalmLeaves);
            }
        }

        /// <summary>The giants of the taiga: bare for a long way, two blocks thick.</summary>
        void Redwood(Draft draft, int x, int y, int z, int tall)
        {
            tall = Math.Min(tall, Height - 6 - y);
            for (int k = 0; k < 4; k++) Trunk(draft, x + (k & 1), y, z + (k >> 1), k == 0 ? tall : tall - 2 - k, Block.Redwood);
            for (int k = 0; k < 8; k++)
            {
                // Feet of the trunk.
                int fx = k < 4 ? k / 2 * 3 - 1 : k % 2, fz = k < 4 ? k % 2 : (k - 4) / 2 * 3 - 1;
                if (Luck(425, x + fx, 0, z + fz) < 0.55f) Trunk(draft, x + fx, y, z + fz, 1 + (int)(Luck(426, x + fx, 0, z + fz) * 2.4f), Block.Redwood);
            }
            int low = tall * 2 / 5;
            for (int up = low; up <= tall + 2; up++)
            {
                float part = 1f - (up - low) / (float)(tall + 3 - low), reach = 0.8f + 3.6f * (float)Math.Sqrt(part) * ((up & 1) == 0 ? 1f : 0.62f);
                if (up == low) reach *= 0.6f;
                int far = (int)Math.Ceiling(reach) + 1;
                for (int dz = -far; dz <= far; dz++)
                for (int dx = -far; dx <= far; dx++)
                {
                    float ax = dx - 0.5f, az = dz - 0.5f, away = ax * ax + az * az;
                    if (away > reach * reach + 0.3f || away > reach * reach * 0.6f && Luck(427, x + dx, y + up, z + dz) < 0.3f) continue;
                    draft.Fill(x + dx, y + up, z + dz, Block.Needles);
                }
            }
        }

        /// <summary>A clump of bamboo. Each cane stands on the ground it finds.</summary>
        void Canes(Draft draft, int x, int y, int z, int tall)
        {
            for (int dz = -3; dz <= 3; dz++)
            for (int dx = -3; dx <= 3; dx++)
            {
                int cx = x + dx, cz = z + dz;
                if (dx * dx + dz * dz > 11 || !draft.Holds(cx, y, cz) || Luck(428, cx, 0, cz) > 0.3f || Luck(428, cx - 1, 0, cz) < 0.3f || Luck(428, cx, 0, cz - 1) < 0.3f) continue;
                int foot = y + 3;
                while (foot > y - 4 && !draft.Solid(cx, foot - 1, cz)) foot--;
                if (!Generator.IsSoil(draft.Get(cx, foot - 1, cz)) || draft.Get(cx, foot, cz) != Block.Air || draft.Column.DampAt(cx, foot, cz) != 0) continue;
                int high = tall - 2 + (int)(Luck(429, cx, 0, cz) * 5);
                for (int i = 0; i < high; i++) draft.Put(cx, foot + i, cz, Block.Beam, Shapes.Cane);
                draft.Fill(cx, foot + high, cz, Block.Leaves);
                for (int i = 0; i < 3; i++)
                {
                    Cell side = Cell.Sideways[(int)(Luck(430 + i, cx, 0, cz) * 4)];
                    draft.Fill(cx + side.X, foot + high - 1 - i * 2, cz + side.Z, Block.Leaves);
                }
            }
        }

        static void Cactus(Draft draft, int x, int y, int z, int tall, int kind)
        {
            Trunk(draft, x, y, z, tall, Block.Cactus);
            if (tall < 3 || kind % 3 == 0) return;
            int side = kind % 2 * 2 - 1;
            draft.Fill(x + side, y + 1, z, Block.Cactus);
            draft.Fill(x + side, y + 2, z, Block.Cactus);
            if (tall > 3) draft.Fill(x, y + 2, z - side, Block.Cactus);
        }

        static void Dead(Draft draft, int x, int y, int z, int tall, int kind)
        {
            Trunk(draft, x, y, z, tall, Block.Charwood);
            for (int i = 0; i < 3; i++)
            {
                Cell side = Cell.Sideways[(kind + i) % 4];
                int up = y + tall - 1 - i, far = 1 + (kind + i) % 2;
                for (int k = 1; k <= far; k++) draft.Fill(x + side.X * k, up, z + side.Z * k, Block.Charwood);
                draft.Fill(x + side.X * (far + 1), up + 1, z + side.Z * (far + 1), Block.Charwood);
            }
        }

        void Boulder(Draft draft, int x, int y, int z, float reach)
        {
            int far = (int)Math.Ceiling(reach);
            for (int dy = -1; dy <= far; dy++)
            for (int dz = -far; dz <= far; dz++)
            for (int dx = -far; dx <= far; dx++)
            {
                float rough = reach * (0.82f + 0.3f * Luck(124, x + dx, y + dy, z + dz));
                if (dx * dx + dy * dy * 1.3f + dz * dz < rough * rough) draft.Fill(x + dx, y + dy, z + dz, Luck(125, x + dx, y + dy, z + dz) < 0.6f ? Block.MossStone : Block.Stone);
            }
        }

        // ---- Life in the great caverns

        const int GardenStep = 6, GardenReach = 8;

        void Gardens(Draft draft)
        {
            for (int gz = Floor(draft.Z - GardenReach, GardenStep); gz * GardenStep < draft.Z + Size + GardenReach; gz++)
            for (int gx = Floor(draft.X - GardenReach, GardenStep); gx * GardenStep < draft.X + Size + GardenReach; gx++)
            for (int storey = 0; storey < Storeys; storey++)
            {
                float luck = Luck(130 + storey, gx, 0, gz);
                int x = gx * GardenStep + (int)(Luck(134 + storey, gx, 0, gz) * GardenStep), z = gz * GardenStep + (int)(Luck(138 + storey, gx, 0, gz) * GardenStep);
                if (!draft.Near(x, z, GardenReach) || Built(draft, x, z, storey, 3)) continue;
                // The noise of the storey first: the height of the land costs more.
                if (Cloud(20 + storey, x, z, storey == 0 ? 90f : 125f, 3) < Edge) continue;
                Cave cave = CaveAt(storey, x, z, storey == 0 ? Top(x, z).Top : Height);
                if (!cave.There || !cave.Open(cave.Floor)) continue;
                int floor = cave.Floor, room = cave.Ceiling - cave.Floor;
                bool dry = floor >= Lakes[storey];
                float size = Luck(142, x, storey, z);
                int kind = (int)(Luck(143, x, storey, z) * 100);
                switch (cave.Biome)
                {
                    case Biome.RootGarden:
                        if (luck < 0.3f && room > 5) Root(draft, x, floor, cave.Roof, z, size);
                        else if (luck < 0.62f) Hanging(draft, x, cave.Ceiling, z, Math.Min(room - 3, 1 + (int)(size * 6)), kind);
                        else if (luck < 0.78f && dry && room > 7) Umbrella(draft, x, floor, z, 3 + (int)(size * 3), 2.6f, Block.Timber, Block.Leaves);
                        break;
                    case Biome.Grotto:
                        if (luck < 0.3f) Hanging(draft, x, cave.Ceiling, z, Math.Min(room - 4, 1 + (int)(size * 4)), kind);
                        else if (luck < 0.45f && dry) Boulder(draft, x, floor, z, 1.3f + size * 1.5f);
                        break;
                    case Biome.MushroomWood:
                        if (!dry || room < 6 || luck > 0.72f) break;
                        int tall = Math.Min(room - 3, 4 + (int)(size * size * 13));
                        if (tall < 3) break;
                        Cap(draft, x, floor, z, tall, Math.Min(6.6f, 1.6f + tall * 0.36f), kind < 52 ? Block.RedCap : Block.BlueCap, kind % 3 == 0);
                        break;
                    case Biome.MossHalls:
                        if (luck < 0.3f && dry && room > 8) Umbrella(draft, x, floor, z, Math.Min(room - 5, 5 + (int)(size * 7)), 4f + size * 1.5f, Block.Spruce, Block.Needles);
                        else if (luck < 0.62f) Hanging(draft, x, cave.Ceiling, z, Math.Min(room - 4, 2 + (int)(size * 9)), kind);
                        else if (luck < 0.72f && dry) Boulder(draft, x, floor, z, 1.4f + size * 2f);
                        break;
                    case Biome.Geode:
                        if (luck < 0.5f) Spear(draft, x, floor - 1, z, 1, 4f + size * size * 13f, kind);
                        else if (luck < 0.75f) Spear(draft, x, cave.Ceiling, z, -1, 3f + size * 8f, kind);
                        break;
                    case Biome.IceCaves:
                        if (luck < 0.2f && dry) Spear(draft, x, floor - 1, z, 1, 3f + size * 6f, kind, Block.Frost);
                        else if (luck < 0.34f) Spear(draft, x, cave.Ceiling, z, -1, 3f + size * 7f, kind, Block.Frost);
                        break;
                    case Biome.EmberFields:
                        if (luck < 0.14f) Drip(draft, x, cave.Ceiling, z, 1 + (int)(size * 5));
                        break;
                    case Biome.AshWood:
                        if (luck < 0.5f && dry && room > 6) Burnt(draft, x, floor, z, Math.Min(room - 3, 4 + (int)(size * 8)), kind);
                        else if (luck < 0.58f) Drip(draft, x, cave.Ceiling, z, 1 + (int)(size * 3));
                        break;
                }
            }
        }

        /// <summary>A mighty root that comes through the roof and goes on into the floor.</summary>
        void Root(Draft draft, int x, int floor, int roof, int z, float size)
        {
            float thick = 0.7f + size * 1.3f, bend = Luck(144, x, 0, z) * 6f;
            int middle = (floor + roof) / 2;
            for (int y = floor - 2; y <= roof + 1; y++)
            {
                float wide = thick * (1f + 0.09f * Math.Abs(y - middle));
                float px = x + (float)Math.Sin(y * 0.35f + bend) * 1.3f, pz = z + (float)Math.Cos(y * 0.3f + bend) * 1.3f;
                Disc(draft, px, y, pz, wide, Block.Timber);
            }
        }

        static void Disc(Draft draft, float px, int y, float pz, float reach, Block block)
        {
            for (int z = (int)Math.Floor(pz - reach); z <= pz + reach; z++)
            for (int x = (int)Math.Floor(px - reach); x <= px + reach; x++)
            {
                float dx = x - px, dz = z - pz;
                if (dx * dx + dz * dz <= reach * reach + 0.2f) draft.Put(x, y, z, block);
            }
        }

        /// <summary>A strand from the roof with a shining fruit at its end.</summary>
        static void Hanging(Draft draft, int x, int ceiling, int z, int down, int kind)
        {
            if (down < 1) return;
            for (int i = 0; i < down; i++) draft.Fill(x, ceiling - 1 - i, z, i < down / 2 ? Block.Timber : Block.Leaves);
            if (kind < 55) draft.Fill(x, ceiling - 1 - down, z, Block.Lightfruit);
            if (kind % 2 == 0)
                foreach (Cell side in Cell.Sideways) draft.Fill(x + side.X, ceiling - 1, z + side.Z, Block.Leaves);
        }

        /// <summary>A tree of the deep: a flat roof of leaves with fruit below it.</summary>
        void Umbrella(Draft draft, int x, int y, int z, int tall, float across, Block wood, Block leaves)
        {
            if (tall < 3) return;
            Trunk(draft, x, y, z, tall, wood);
            Crown(draft, x, y + tall, z, across, 1.5f, leaves);
            for (int i = 0; i < 3; i++)
            {
                double turn = (Luck(145, x, i, z) + i) * Math.PI * 2 / 3;
                draft.Fill(x + (int)Math.Round(Math.Cos(turn) * across * 0.6), y + tall - 2, z + (int)Math.Round(Math.Sin(turn) * across * 0.6), Block.Lightfruit);
                draft.Fill(x + (int)Math.Round(Math.Cos(turn) * across * 0.6), y + tall - 1, z + (int)Math.Round(Math.Sin(turn) * across * 0.6), leaves);
            }
        }

        /// <summary>A giant mushroom, domed or flat.</summary>
        static void Cap(Draft draft, int x, int y, int z, int tall, float reach, Block cap, bool flat)
        {
            int thick = tall > 9 ? 1 : 0;
            for (int i = -1; i < tall; i++)
            {
                draft.Put(x, y + i, z, Block.Stalk);
                for (int k = 0; k < 4 && thick > 0; k++) draft.Put(x + Cell.Sideways[k].X, y + i, z + Cell.Sideways[k].Z, Block.Stalk);
            }
            int far = (int)Math.Ceiling(reach), rows = flat ? 1 : 1 + (int)(reach * 0.6f);
            for (int dz = -far; dz <= far; dz++)
            for (int dx = -far; dx <= far; dx++)
            {
                float away = (float)Math.Sqrt(dx * dx + dz * dz);
                if (away > reach) continue;
                if (flat)
                {
                    draft.Fill(x + dx, y + tall, z + dz, cap);
                    if (away > reach - 1.1f) draft.Fill(x + dx, y + tall - 1, z + dz, cap);
                    continue;
                }
                float part = away / reach;
                int up = (int)Math.Round((1f - part * part) * rows), low = part > 0.72f ? -1 : up - 1;
                for (int i = low; i <= up; i++) draft.Fill(x + dx, y + tall - 1 + i, z + dz, cap);
            }
        }

        /// <summary>A leaning crystal, thick at its foot.</summary>
        void Spear(Draft draft, int x, int y, int z, int way, float length, int kind, Block block = Block.Amethyst)
        {
            double turn = kind * 0.0628;
            float lean = 0.15f + 0.5f * Luck(146, x, y, z), foot = 0.7f + length * 0.09f;
            float sx = (float)Math.Cos(turn) * lean, sz = (float)Math.Sin(turn) * lean;
            if (length * lean + foot > GardenReach - 1) length = (GardenReach - 1 - foot) / lean;
            for (int i = 0; i < length; i++) Disc(draft, x + sx * i, y + way * i, z + sz * i, foot * (1f - i / length), block);
        }

        static void Drip(Draft draft, int x, int ceiling, int z, int down)
        {
            for (int i = 0; i < down; i++) draft.Fill(x, ceiling - 1 - i, z, i == down - 1 ? Block.Magma : Block.Basalt);
        }

        static void Burnt(Draft draft, int x, int y, int z, int tall, int kind)
        {
            Trunk(draft, x, y, z, tall, Block.Charwood);
            foreach (Cell side in Cell.Sideways) draft.Fill(x + side.X, y, z + side.Z, Block.Charwood);
            for (int i = 0; i < 4; i++)
            {
                Cell side = Cell.Sideways[(kind + i) % 4];
                int up = y + tall - 1 - i - (kind + i) % 2, far = 2 + (kind / 3 + i) % 3;
                if (up < y + 2) break;
                for (int k = 1; k <= far; k++) draft.Fill(x + side.X * k, up + k / 2, z + side.Z * k, Block.Charwood);
            }
            if (kind < 35) draft.Put(x, y + tall / 2, z, Block.Magma);
        }

        // ---- What people have left, and what is hidden in the rock

        const int MineStep = 40, MineReach = 34;

        /// <summary>Straight galleries with props, a few torches still burning, and a chest at the far end.</summary>
        void Mines(Draft draft)
        {
            for (int gz = Floor(draft.Z - MineReach, MineStep); gz * MineStep < draft.Z + Size + MineReach; gz++)
            for (int gx = Floor(draft.X - MineReach, MineStep); gx * MineStep < draft.X + Size + MineReach; gx++)
            {
                int kind = Bits(Seed + 150, gx, gz), length = 14 + kind % 17;
                Cell along = Cell.Sideways[kind / 32 % 4], across = new Cell(along.Z, 0, along.X);
                int x = gx * MineStep + kind / 200 % MineStep, z = gz * MineStep + kind / 9000 % MineStep, y = 12 + (int)(Luck(151, gx, 0, gz) * (Ground - 30));
                int endX = x + along.X * length, endZ = z + along.Z * length;
                if (Math.Max(x, endX) + 1 < draft.X || Math.Max(z, endZ) + 1 < draft.Z || Math.Min(x, endX) - 1 >= draft.X + Size || Math.Min(z, endZ) - 1 >= draft.Z + Size) continue;
                // Nobody has dug into the great caverns, nor below the rivers.
                bool good = true;
                for (int step = 0; step <= length && good; step += 3)
                {
                    int px = x + along.X * step, pz = z + along.Z * step, storey = StoreyOf(y + 1), top = Top(px, pz).Top;
                    good = y < top - 12 && CaveAt(storey, px, pz, top).Wide < -0.03f && StoreyOf(y - 1) == StoreyOf(y + 4);
                }
                if (!good || FromHeart(x, y, z) < length + Generator.HallRadius + 4) continue;
                for (int step = 0; step <= length; step++)
                for (int side = -1; side <= 1; side++)
                {
                    int px = x + along.X * step + across.X * side, pz = z + along.Z * step + across.Z * side;
                    if (!draft.Holds(px, y, pz)) continue;
                    for (int up = 0; up < 3; up++) draft.Put(px, y + up, pz, side != 0 && step % 4 == 2 ? Block.Support : Block.Air);
                    if (side != 0 && step % 4 == 2)
                        for (int down = y - 1; down > 4 && !draft.Solid(px, down, pz); down--) draft.Put(px, down, pz, Block.Support);
                    if (!draft.Solid(px, y - 1, pz)) draft.Put(px, y - 1, pz, Block.Planks);
                    if (side == 1 && step % 8 == 4 && step < length) draft.Put(px, y, pz, Block.Torch);
                    if (side != 0) continue;
                    if (step == length) draft.Put(px, y, pz, Block.Chest);
                    // Rails to the chest, with gaps where the years have taken them.
                    else if (step > 0 && kind % 2 == 0 && (step * 7 + (x & 15)) % 9 != 0) draft.Put(px, y, pz, Block.Rail);
                }
            }
        }

        float FromHeart(int x, int y, int z) => Generator.Between(new Cell(x, y, z), Heart);

        const int BubbleStep = 13;

        /// <summary>Closed hollows with water or gas in them, each in a shell of its own.</summary>
        void Bubbles(Draft draft)
        {
            const int reach = 7;
            for (int gz = Floor(draft.Z - reach, BubbleStep); gz * BubbleStep < draft.Z + Size + reach; gz++)
            for (int gx = Floor(draft.X - reach, BubbleStep); gx * BubbleStep < draft.X + Size + reach; gx++)
            for (int n = 0; n < 5; n++)
            {
                int kind = Bits(Seed + 160 + n, gx, gz);
                if (kind % 10 < 4) continue;
                int x = gx * BubbleStep + kind / 10 % BubbleStep, z = gz * BubbleStep + kind / 200 % BubbleStep;
                if (!draft.Near(x, z, reach)) continue;
                int y = 10 + (int)((n + Luck(165, x, n, z)) / 5f * (Ground - 34)), storey = StoreyOf(y);
                bool gas = LayerAt(y) >= Layer.Stone && kind / 3000 % 5 < 3;
                if (!gas && LayerAt(y) == Layer.Ember) continue;
                if (StoreyOf(y - 5) != storey || StoreyOf(y + 5) != storey || FromHeart(x, y, z) < Generator.HallRadius + 9) continue;
                if (Cloud(20 + storey, x, z, storey == 0 ? 90f : 125f, 3) - Edge > -0.09f || Top(x, z).Top < y + 14 || TunnelAt(x, y, z)) continue;
                if (Busy(x, y, z, 11) || Beside(draft, x, y, z)) continue;
                float wide = 1.8f + Luck(166, x, n, z) * (gas ? 1f : 1.6f);
                for (int dy = -5; dy <= 5; dy++)
                for (int dz = -5; dz <= 5; dz++)
                for (int dx = -5; dx <= 5; dx++)
                {
                    if (!draft.Holds(x + dx, y + dy, z + dz)) continue;
                    float rough = wide + (Luck(167, x + dx, y + dy, z + dz) - 0.5f) * 0.7f, away = dx * dx + dy * dy * 1.5f + dz * dz;
                    if (away <= rough * rough) draft.Wet(x + dx, y + dy, z + dz, gas);
                    else if (away <= (wide + 1.9f) * (wide + 1.9f) && !draft.Solid(x + dx, y + dy, z + dz)) draft.Put(x + dx, y + dy, z + dz, Plain(y));
                }
            }
        }

        static Block Plain(int y)
        {
            Layer layer = LayerAt(y);
            return layer <= Layer.Roots ? Block.Dirt : layer == Layer.Stone ? Block.Stone : layer == Layer.Crystal ? Block.Slate : Block.Basalt;
        }

        // ---- Meetings

        const int SiteStep = 46;

        /// <summary>The first three, one of each kind and close to the camp, so that everyone meets them early.</summary>
        readonly List<(SiteKind kind, Cell cell)> Early;

        List<(SiteKind, Cell)> FirstPlaces()
        {
            var random = new Random(unchecked(Seed * 7919 + 17));
            var kinds = new List<SiteKind> { SiteKind.Trader, SiteKind.Gnome, SiteKind.Chest };
            var places = new List<(SiteKind, Cell)>();
            for (int i = 0; i < 3; i++)
            {
                SiteKind kind = kinds[random.Next(kinds.Count)];
                kinds.Remove(kind);
                for (int attempt = 0; ; attempt++)
                {
                    double angle = random.NextDouble() * Math.PI * 2, away = 12 + 22 * Math.Sqrt(random.NextDouble());
                    var c = new Cell(Camp.X + (int)(Math.Cos(angle) * away), Ground - 14 - i * 9 - random.Next(8), Camp.Z + (int)(Math.Sin(angle) * away));
                    // Better in an odd place than nowhere.
                    if (places.Exists(p => Generator.Between(p.Item2, c) < 14) || (!Fits(ref c) && attempt < 60)) continue;
                    places.Add((kind, c));
                    break;
                }
            }
            return places;
        }

        /// <summary>Whether something may stand here. In a great cavern it goes down to the floor.</summary>
        bool Fits(ref Cell c)
        {
            int top = Top(c.X, c.Z).Top, storey = StoreyOf(c.Y);
            if (c.Y > top - 10) return false;
            Cave cave = CaveAt(storey, c.X, c.Z, top);
            if (cave.Wide > -0.06f)
            {
                if (!cave.There || cave.Ceiling - cave.Floor < 5 || cave.Floor <= Lakes[storey] || !cave.Open(cave.Floor + 1)) return false;
                c = new Cell(c.X, cave.Floor, c.Z);
            }
            return Generator.Between(c, Heart) > 26;
        }

        bool SiteAt(int gx, int gz, int storey, out SiteKind kind, out Cell cell)
        {
            kind = (SiteKind)(Bits(Seed + 170 + storey, gx, gz) % 3);
            cell = default;
            if (Luck(171, gx, storey, gz) > 0.62f) return false;
            int low = storey == 0 ? 130 : storey == 1 ? 86 : storey == 2 ? 42 : 12, high = storey == 0 ? 148 : storey == 1 ? 124 : storey == 2 ? 78 : 34;
            cell = new Cell(gx * SiteStep + (int)(Luck(172, gx, storey, gz) * SiteStep), low + (int)(Luck(173, gx, storey, gz) * (high - low)), gz * SiteStep + (int)(Luck(174, gx, storey, gz) * SiteStep));
            if (!Fits(ref cell)) return false;
            foreach (var (_, early) in Early)
                if (Generator.Between(early, cell) < 16) return false;
            return true;
        }

        IEnumerable<(SiteKind kind, Cell cell)> SitesNear(int x, int z, int reach)
        {
            foreach (var (kind, cell) in Early)
                if (Math.Abs(cell.X - x) <= reach && Math.Abs(cell.Z - z) <= reach) yield return (kind, cell);
            for (int gz = Floor(z - reach, SiteStep); gz * SiteStep <= z + reach; gz++)
            for (int gx = Floor(x - reach, SiteStep); gx * SiteStep <= x + reach; gx++)
            for (int storey = 0; storey < Storeys; storey++)
                if (SiteAt(gx, gz, storey, out SiteKind kind, out Cell cell) && Math.Abs(cell.X - x) <= reach && Math.Abs(cell.Z - z) <= reach) yield return (kind, cell);
        }

        bool Busy(int x, int y, int z, int reach)
        {
            foreach (var (_, cell) in SitesNear(x, z, reach))
                if (Math.Abs(cell.Y - y) < reach) return true;
            return false;
        }

        void Meetings(Draft draft)
        {
            foreach (var (kind, c) in SitesNear(draft.X + Size / 2, draft.Z + Size / 2, Size / 2 + 5))
            {
                if (kind == SiteKind.Gnome)
                {
                    for (int y = -2; y <= 2; y++)
                    for (int z = -2; z <= 2; z++)
                    for (int x = -2; x <= 2; x++)
                        if (x * x + y * y + z * z <= 6) draft.Put(c.X + x, c.Y + y, c.Z + z, Luck(175, c.X + x, c.Y + y, c.Z + z) < 0.25f ? Block.Gravel : Block.Rubble);
                }
                else Room(draft, c, kind == SiteKind.Trader ? 2 : 3, kind == SiteKind.Trader ? 3 : 4);
                if (kind == SiteKind.Trader)
                {
                    draft.Put(c.X - 2, c.Y, c.Z, Block.Torch);
                    draft.Put(c.X + 2, c.Y, c.Z, Block.Torch);
                }
                if (kind == SiteKind.Chest)
                    for (int z = -1; z <= 1; z++)
                    for (int x = -1; x <= 1; x++) draft.Put(c.X + x, c.Y - 1, c.Z + z, Block.Vault);
                draft.Put(c.X, c.Y, c.Z, Block.Site);
                if (!draft.Holds(c.X, c.Y, c.Z)) continue;
                draft.Column.Sites ??= new List<Site>();
                draft.Column.Sites.Add(new Site(kind, c));
            }
        }

        // Planks above and four pillars: nothing here falls by itself.
        static void Room(Draft draft, Cell c, int reach, int height)
        {
            for (int z = -reach; z <= reach; z++)
            for (int x = -reach; x <= reach; x++)
            {
                int px = c.X + x, pz = c.Z + z;
                if (!draft.Holds(px, c.Y, pz)) continue;
                Block floor = draft.Get(px, c.Y - 1, pz);
                if (!Blocks.IsSolid(floor) || floor == Block.Gravel || floor == Block.Rubble) draft.Put(px, c.Y - 1, pz, Block.Timber);
                bool post = Math.Abs(x) == 2 && Math.Abs(z) == 2;
                for (int down = c.Y - 2; post && down > 0 && !draft.Solid(px, down, pz); down--) draft.Put(px, down, pz, Block.Support);
                for (int y = 0; y < height; y++) draft.Put(px, c.Y + y, pz, post ? Block.Support : Block.Air);
                draft.Put(px, c.Y + height, pz, Block.Timber);
            }
        }

        /// <summary>The fire of the camp and the hall around the Heart.</summary>
        void Keep(Draft draft)
        {
            draft.Put(Camp.X, Camp.Y, Camp.Z, Block.Hearth);
            const int reach = Generator.HallRadius + 2;
            if (!draft.Near(Heart.X, Heart.Z, reach)) return;
            for (int y = 1; y <= Heart.Y + Generator.HallHeight; y++)
            for (int z = draft.Z; z < draft.Z + Size; z++)
            for (int x = draft.X; x < draft.X + Size; x++)
                if (Generator.HallAt(x - Heart.X, y - Heart.Y, z - Heart.Z) is Block block)
                {
                    draft.Put(x, y, z, block);
                    Column.Write(draft.Column.Damp, x, y, z, 0);
                }
        }

        /// <summary>Berry bushes, and mushrooms wherever it is dark and there is a floor.</summary>
        void Small(Draft draft)
        {
            for (int z = draft.Z; z < draft.Z + Size; z++)
            for (int x = draft.X; x < draft.X + Size; x++)
            {
                Place place = draft.Places[x - draft.X + (z - draft.Z) * Size];
                int top = place.Top;
                float dx = x - Camp.X, dz = z - Camp.Z;
                if ((draft.Towns.Count == 0 || !InTown(draft, x, z)) && place.Biome <= Biome.Taiga && top > Sea && dx * dx + dz * dz > 50f && Luck(180, Floor(x, 5), 0, Floor(z, 5)) < 0.16f && Luck(181, x, 0, z) < 0.3f
                    && draft.Get(x, top, z) == Block.Air && (draft.Get(x, top - 1, z) == Block.Grass || draft.Get(x, top - 1, z) == Block.Moss)) draft.Put(x, top, z, Block.BerryBush);
                for (int y = 7; y < top - 8; y++)
                {
                    Block under = draft.Get(x, y - 1, z);
                    if (under == Block.Air || draft.Get(x, y, z) != Block.Air || draft.Column.DampAt(x, y, z) != 0) continue;
                    if (!Generator.IsSoil(under) && under != Block.Stone && under != Block.Slate && under != Block.Basalt) continue;
                    float often = under == Block.Mycelium ? 0.05f : Generator.IsSoil(under) ? 0.014f : 0.006f;
                    if (Luck(182, x, y, z) < often && FromHeart(x, y, z) > Generator.HallRadius + 5) draft.Put(x, y, z, Block.Mushroom);
                    else if (under == Block.Moss && y < Ground - 8 && Luck(183, x, y, z) < 0.012f) draft.Put(x, y, z, Block.BerryBush);
                }
            }
        }
    }
}
