using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    public static partial class Generator
    {
        /// <summary>What the deep grows at a place in its given turn. A little richer in ore than the first rock was.</summary>
        internal static Block Regrown(World world, Cell c, int turn)
        {
            const float rich = 1.05f;
            int seed = SeedOf(world, turn);
            float vein = 0.5f + (Noise(seed + 37, 4f, 4f, c) - 0.5f) * rich, other = 0.5f + (Noise(seed + 53, 4f, 4f, c) - 0.5f) * rich;
            return Rock(LayerAt(world, c.Y), vein, other);
        }

        /// <summary>Whether a tunnel of the given turn runs through a place.</summary>
        internal static bool Winds(World world, Cell c, int turn)
        {
            int seed = SeedOf(world, turn);
            float a = Noise(seed + 11, 13f, 8f, c) - 0.5f, b = Noise(seed + 23, 13f, 8f, c) - 0.5f;
            return a * a + b * b < 0.0032f;
        }

        internal static float Chance(World world, Cell c, int turn) => Hash(SeedOf(world, turn), c.X, c.Y, c.Z);

        static int SeedOf(World world, int turn) => unchecked(world.Heart.GetHashCode() * 31 + turn * 9973);

        // The same noise as in a Field, for a few places only.
        static float Noise(int seed, float scale, float scaleY, Cell c)
        {
            float x = c.X / scale, y = c.Y / scaleY, z = c.Z / scale;
            int ix = (int)x, iy = (int)y, iz = (int)z;
            float fx = Smooth(x - ix), fy = Smooth(y - iy), fz = Smooth(z - iz);
            float Row(int dy, int dz) => Mix(Hash(seed, ix, iy + dy, iz + dz), Hash(seed, ix + 1, iy + dy, iz + dz), fx);
            return Mix(Mix(Row(0, 0), Row(1, 0), fy), Mix(Row(0, 1), Row(1, 1), fy), fz);
        }
    }

    /// <summary>
    /// The deep is alive. What was dug heals: first a soft growth fills it, then new rock. Every few minutes the deep
    /// turns over, moves its caves and opens a fresh one. Fire, lamps, props and planks hold what is around them,
    /// daylight does too, and nothing ever changes close to the player.
    /// </summary>
    public sealed partial class Siege
    {
        public const float LeftAlone = 16f, OvergrowTime = 300f, HardenTime = 420f;
        public const float TurnEvery = 150f, TurnWarns = 7f, FreshTime = 240f;
        public const float HearthHolds = 12f;
        const int TurnReach = 8, PlacesPerTurn = 6, MostHold = 7;
        const float SiteHolds = 5f, BetweenPlaces = 0.8f;

        readonly HashSet<int> wounds = new HashSet<int>();
        /// <summary>Tunnels that have turned to rock. A lamplighter still remembers the way.</summary>
        readonly HashSet<int> scars = new HashSet<int>();
        readonly List<int> healed = new List<int>();
        readonly Queue<(Cell middle, bool fresh)> turning = new Queue<(Cell, bool)>();
        readonly List<(Cell cell, float reach)> holders = new List<(Cell, float)>();
        float healIn = 1f, placeIn, freshLeft;
        bool stirred;
        IEnumerator<bool> reshaping;
        readonly List<(Cell cell, Block was, Block now)> changes = new List<(Cell, Block, Block)>();

        /// <summary>How often the deep has turned over.</summary>
        public int Turns { get; private set; }
        internal float TurnIn { get; private set; } = TurnEvery;
        /// <summary>A cave that has just opened, until the player finds it or it is forgotten.</summary>
        public Cell? Fresh { get; private set; }
        internal int Wounds => wounds.Count;

        /// <summary>How far around itself a block keeps the deep from changing, or 0.</summary>
        public static float Holds(Block block)
        {
            switch (block)
            {
                case Block.Torch: return MostHold;
                case Block.Support: return 5f;
                case Block.Chest:
                case Block.Turret:
                case Block.Keg:
                case Block.Pump:
                case Block.Spikes: return 4f;
                case Block.Planks: return 2f;
                default: return Blocks.IsMachine(block) ? 3f : 0f;
            }
        }

        void Wound(Cell c)
        {
            if (world.Contains(c) && c.Y > 1) wounds.Add(world.Index(c));
        }

        /// <summary>Whether something keeps this place as it is.</summary>
        public bool Held(Cell c)
        {
            if (HeldByPlace(c)) return true;
            for (int y = -MostHold; y <= MostHold; y++)
            for (int z = -MostHold; z <= MostHold; z++)
            for (int x = -MostHold; x <= MostHold; x++)
            {
                float reach = Holds(world.Get(c + new Cell(x, y, z)));
                if (reach > 0f && x * x + y * y + z * z <= reach * reach) return true;
            }
            return false;
        }

        bool HeldByPlace(Cell c)
        {
            if (run.Light.Sky(c) > 0 || Generator.Between(c, world.Heart) < Generator.HallRadius + 4) return true;
            if (world.HasHearth && Generator.Between(c, world.Hearth) <= HearthHolds) return true;
            if (marker.HasValue && Generator.Between(c, marker.Value) <= SiteHolds) return true;
            foreach (Site site in world.Sites)
                if (site.State != SiteState.Done && Generator.Between(c, site.Cell) <= SiteHolds) return true;
            return false;
        }

        void LiveBelow(Body player, float seconds)
        {
            foreach (Fall fall in run.Falls) Wound(fall.From);
            if (Fresh.HasValue && ((freshLeft -= seconds) <= 0f || Generator.Between(Fresh.Value, player.Feet) < 7f)) Fresh = null;
            // While there are enemies about, the deep holds its breath.
            if (Attacked || Keeper != null || fighting != null || enemies.Exists(e => e.Prowls)) return;
            healIn -= seconds;
            if (healIn <= 0f)
            {
                healIn += 1f;
                Heal(player);
            }
            Turn(player, seconds);
        }

        void Heal(Body player)
        {
            healed.Clear();
            foreach (int i in wounds)
            {
                bool grown = world.Raw[i] == (byte)Block.Growth;
                // Something else stands there now.
                if (!grown && world.Raw[i] != (byte)Block.Air) healed.Add(i);
                else if (random.NextDouble() < 1f / (grown ? HardenTime : OvergrowTime * 0.4f)) healed.Add(i);
            }
            foreach (int i in healed)
            {
                Cell c = world.CellAt(i);
                Block now = (Block)world.Raw[i];
                if (now != Block.Air && now != Block.Growth)
                {
                    wounds.Remove(i);
                    continue;
                }
                if (Generator.Between(c, player.Feet) < LeftAlone) continue;
                if (now == Block.Air)
                {
                    // It creeps in from the walls.
                    int walls = 0;
                    foreach (Cell side in Cell.Neighbours)
                        if (world.IsSolid(c + side)) walls++;
                    if (random.Next(5) >= walls) continue;
                }
                if (Held(c)) continue;
                Quietly(() => world.Set(c, now == Block.Air ? Block.Growth : Generator.Regrown(world, c, Turns)));
                if (now != Block.Growth) continue;
                wounds.Remove(i);
                scars.Add(i);
            }
        }

        // New rock holds as the first rock does, until someone digs there.
        void Quietly(Action change)
        {
            run.CaveIn.Still = true;
            try { change(); }
            finally { run.CaveIn.Still = false; }
        }

        void Turn(Body player, float seconds)
        {
            // A little at every step, so that no picture has to wait for it.
            if (reshaping != null)
            {
                if (!reshaping.MoveNext()) reshaping = null;
                return;
            }
            if (turning.Count > 0)
            {
                placeIn -= seconds;
                if (placeIn > 0f) return;
                placeIn = BetweenPlaces;
                var (middle, fresh) = turning.Dequeue();
                reshaping = Reshaping(middle, fresh, player);
                return;
            }
            TurnIn -= seconds;
            if (!stirred && TurnIn <= TurnWarns)
            {
                stirred = true;
                Note(SiegeEvent.DeepStirs, player.Feet);
            }
            if (TurnIn > 0f) return;
            stirred = false;
            TurnIn = TurnEvery;
            Turns++;
            int lowest = TurnReach + 4, highest = Generator.Ground(world) - TurnReach - 6;
            for (int place = 0; place < PlacesPerTurn && highest > lowest; place++)
            for (int attempt = 0; attempt < 30; attempt++)
            {
                bool fresh = place == 0;
                double angle = random.NextDouble() * Math.PI * 2, away = fresh ? 25 + random.NextDouble() * 18 : 26 + random.NextDouble() * 44;
                int y = fresh ? Math.Max(lowest, Math.Min(highest, player.Feet.Y + random.Next(-9, 10))) : random.Next(lowest, highest + 1);
                var c = new Cell(player.Feet.X + (int)(Math.Cos(angle) * away), y, player.Feet.Z + (int)(Math.Sin(angle) * away));
                if (c.X < TurnReach + 2 || c.Z < TurnReach + 2 || c.X >= world.SizeX - TurnReach - 2 || c.Z >= world.SizeZ - TurnReach - 2) continue;
                if (fresh && Held(c)) continue;
                turning.Enqueue((c, fresh));
                break;
            }
        }

        static bool Kept(Block block) => block == Block.Bedrock || block == Block.Vault || block == Block.Heart || block == Block.Hearth || block == Block.Site
            || block == Block.Chest || block == Block.Torch || block == Block.Support || block == Block.Planks || block == Block.Pump || Blocks.IsTrap(block) || Blocks.IsMachine(block);

        /// <summary>For tests: all at once.</summary>
        internal void Reshape(Cell middle, bool fresh, Body player)
        {
            for (IEnumerator<bool> work = Reshaping(middle, fresh, player); work.MoveNext();) { }
        }

        /// <summary>Moves the caves around a place. A fresh one also gets a hollow with ore in its walls and mushrooms on its floor.</summary>
        IEnumerator<bool> Reshaping(Cell middle, bool fresh, Body player)
        {
            const int far = TurnReach + MostHold, atOnce = 120;
            holders.Clear();
            changes.Clear();
            for (int y = -far; y <= far; y++)
            {
                for (int z = -far; z <= far; z++)
                for (int x = -far; x <= far; x++)
                {
                    Cell c = middle + new Cell(x, y, z);
                    float reach = Holds(world.Get(c));
                    if (reach > 0f) holders.Add((c, reach));
                }
                if (y % 6 == 0) yield return true;
            }
            for (int y = -TurnReach; y <= TurnReach; y++)
            {
                for (int z = -TurnReach; z <= TurnReach; z++)
                for (int x = -TurnReach; x <= TurnReach; x++)
                    Plan(middle, x, y, z, fresh);
                yield return true;
            }
            int changed = 0;
            for (int from = 0; from < changes.Count; from += atOnce)
            {
                int first = from;
                Quietly(() =>
                {
                    for (int i = first; i < changes.Count && i < first + atOnce; i++)
                    {
                        var (c, was, now) = changes[i];
                        // The player may have come here meanwhile.
                        if (world.Get(c) != was || Generator.Between(c, player.Feet) < LeftAlone) continue;
                        world.Set(c, now);
                        if (now == Block.Air && Blocks.NeedsFloor(world.Get(c.Up))) world.Set(c.Up, Block.Air);
                        wounds.Remove(world.Index(c));
                        changed++;
                    }
                });
                yield return true;
            }
            if (changed == 0) yield break;
            Note(SiegeEvent.DeepTurns, middle);
            if (!fresh || world.IsSolid(middle)) yield break;
            for (int y = -TurnReach; y <= TurnReach; y++)
            for (int z = -4; z <= 4; z++)
            for (int x = -4; x <= 4; x++)
            {
                Cell c = middle + new Cell(x, y, z);
                if (world.Get(c) == Block.Air && world.IsSolid(c.Down) && !Kept(world.Get(c.Down)) && Generator.Chance(world, c, Turns + 7) < 0.2f) world.Set(c, Block.Mushroom);
            }
            Fresh = middle;
            freshLeft = FreshTime;
            Note(SiegeEvent.CaveOpens, middle);
        }

        void Plan(Cell middle, int x, int y, int z, bool fresh)
        {
            Cell c = middle + new Cell(x, y, z);
            float chance = Generator.Chance(world, c, Turns);
            float edge = (float)Math.Sqrt(x * x + y * y + z * z) / TurnReach + (chance - 0.5f) * 0.3f;
            if (edge > 1f || c.Y < 5) return;
            Block was = world.Get(c);
            if (Kept(was) || HeldByPlace(c)) return;
            foreach (var (cell, reach) in holders)
                if (Generator.Between(cell, c) <= reach) return;

            float hollow = (float)Math.Sqrt(x * x + y * y * 2.6f + z * z) / TurnReach + (chance - 0.5f) * 0.12f;
            Block now = Generator.Winds(world, c, Turns) || (fresh && hollow < 0.56f) ? Block.Air : Generator.Regrown(world, c, Turns);
            if (fresh && now != Block.Air && hollow < 0.74f)
            {
                // Gravel would come down on whoever digs here first.
                if (now == Block.Gravel || now == Block.Rubble) now = Generator.LayerAt(world, c.Y) <= Layer.Roots ? Block.Dirt : Block.Stone;
                if (chance < 0.11f) now = Treasure(Generator.LayerAt(world, c.Y));
            }
            if (now != was && !(now == Block.Air && Blocks.IsPlant(was))) changes.Add((c, was, now));
        }

        static Block Treasure(Layer layer) => layer <= Layer.Roots ? Block.Coal : layer == Layer.Stone ? Block.Iron : Block.Crystal;

        void WriteDeep(BinaryWriter to)
        {
            to.Write(Turns);
            to.Write(TurnIn);
            to.Write(wounds.Count);
            foreach (int i in wounds) to.Write(i);
        }

        void ReadDeep(BinaryReader from)
        {
            Turns = from.ReadInt32();
            TurnIn = from.ReadSingle();
            for (int left = from.ReadInt32(); left > 0; left--)
            {
                int i = from.ReadInt32();
                if (i < 0 || i >= world.CellCount) throw new InvalidDataException("Bad place.");
                wounds.Add(i);
            }
        }
    }
}
