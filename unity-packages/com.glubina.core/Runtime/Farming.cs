using System;

namespace Glubina.Core
{
    /// <summary>What came of sowing.</summary>
    public enum Sowing : byte { Fine, NoField, NotBelow }
    /// <summary>What came of feeding a plant.</summary>
    public enum Feeding : byte { Fine, NoPlant, Grown, NoRoom }

    /// <summary>What the player does in the fields: water, feed, harvest. Sowing is placing, see Put.</summary>
    public sealed partial class Run
    {
        /// <summary>So many fields can be watered from a full bucket.</summary>
        public const int BucketHolds = 10;
        public const float ArmsReach = 5f;

        /// <summary>What is left in the bucket.</summary>
        public int BucketWater { get; private set; }
        /// <summary>Why the last seeds could not be sown.</summary>
        public Sowing Unsown { get; private set; }

        internal event Action<Cell> Sowed, Watered, Renewed;
        /// <summary>Lets a planted tree grow: the foot, whether at once to the end, and where the player stands.</summary>
        internal Func<Cell, bool, Cell, Feeding> Nourish;

        /// <summary>The first water the player looks at, near enough to dip a bucket in and with nothing before it.</summary>
        public Cell? WaterAhead(float x, float y, float z, float dx, float dy, float dz)
        {
            for (float away = 0f; away < ArmsReach; away += 0.1f)
            {
                var c = new Cell((int)Math.Floor(x + dx * away), (int)Math.Floor(y + dy * away), (int)Math.Floor(z + dz * away));
                if (World.IsSolid(c)) return null;
                if (World.Water(c) >= World.Full / 2) return c;
            }
            return null;
        }

        /// <summary>Fills the bucket from water that stands in a cell.</summary>
        public bool Scoop(Cell c)
        {
            if (State != RunState.Playing || Count(Block.Bucket) == 0 || BucketWater >= BucketHolds || World.Water(c) < World.Full / 2) return false;
            BucketWater = BucketHolds;
            return true;
        }

        /// <summary>The field that is meant by a cell: itself, or the one under a plant.</summary>
        public Cell FieldOf(Cell c) => World.Get(c) == Block.Crop ? c.Down : c;

        /// <summary>Waters a field from the bucket. One that is wet already takes nothing.</summary>
        public bool Pour(Cell c)
        {
            c = FieldOf(c);
            if (State != RunState.Playing || Count(Block.Bucket) == 0 || BucketWater <= 0 || World.Get(c) != Block.Tilled || Crops.IsWet(World, c)) return false;
            BucketWater--;
            World.Set(c, Block.Tilled, 1);
            Watered?.Invoke(c);
            return true;
        }

        /// <summary>
        /// Feeds a crop or a planted tree: compost brings it to the next stage, ether to the last, whatever the season. Nothing is
        /// spent when it cannot help.
        /// </summary>
        public Feeding Feed(Cell c, Block food, Cell feet)
        {
            if (State != RunState.Playing || food != Block.Compost && food != Block.EtherFeed || Count(food) == 0) return Feeding.NoPlant;
            if (World.Get(c) == Block.Tilled) c = c.Up;
            bool ether = food == Block.EtherFeed;
            Feeding came;
            if (World.Get(c) == Block.Crop)
            {
                if (Crops.IsRipe(World, c)) return Feeding.Grown;
                World.Set(c, Block.Crop, Crops.Look(Crops.KindAt(World, c), ether ? CropStage.Mature : Crops.StageAt(World, c) + 1));
                Renewed?.Invoke(c);
                came = Feeding.Fine;
            }
            else
            {
                c = Trees.Foot(World, c);
                Block block = World.Get(c);
                if (block != Block.Tree && block != Block.Sapling) return Feeding.NoPlant;
                came = Nourish?.Invoke(c, ether, feet) ?? Feeding.Grown;
            }
            if (came == Feeding.Fine) items[(int)food]--;
            return came;
        }

        /// <summary>Takes a ripe harvest. What bears again stays and needs one more stage.</summary>
        public bool Reap(Cell c)
        {
            if (State != RunState.Playing || !Crops.IsRipe(World, c)) return false;
            CropKind kind = Crops.KindAt(World, c);
            Gather(c, kind);
            if (Crops.Info(kind).Regrows)
            {
                World.Set(c, Block.Crop, Crops.Look(kind, CropStage.Growing));
                Renewed?.Invoke(c);
            }
            else World.Set(c, Block.Air);
            return true;
        }

        void Gather(Cell c, CropKind kind)
        {
            Block fruit = Crops.Fruit(kind);
            if (Crops.Info(kind).Harvest == Harvest.Root)
            {
                items[(int)fruit] += Crops.Roots;
                return;
            }
            // The place and what has been gathered before decide, so reloading a save cannot reroll it.
            int seeds = 1 + new Random(c.GetHashCode() * 31 + Count(fruit)).Next(Crops.MostSeeds);
            items[(int)fruit] += Crops.Yield;
            items[(int)Crops.Seed(kind)] += seeds;
        }

        /// <summary>Takes a plant out of the ground: a ripe one gives its harvest, a young one what was sown.</summary>
        void Uproot(Cell c)
        {
            CropKind kind = Crops.KindAt(World, c);
            if (Crops.IsRipe(World, c)) Gather(c, kind);
            else items[(int)Crops.Seed(kind)]++;
            World.Set(c, Block.Air);
        }

        void FindSeed(Cell c, Block ground)
        {
            Block lost = Crops.Lost(c, ground);
            if (lost != Block.Air) items[(int)lost]++;
        }
    }

    public sealed partial class Siege
    {
        /// <summary>Days of the game that a season lasts. The first day is the first of spring.</summary>
        public const int DaysInSeason = 30;

        public static Seasons SeasonOn(int day) => (Seasons)(1 << (Math.Max(0, day - 1) / DaysInSeason & 3));
        public Seasons Season => SeasonOn(Day);
        /// <summary>Days until the next season, today among them.</summary>
        public int SeasonLeft => DaysInSeason - (Day - 1) % DaysInSeason;

        Fields fields;
        /// <summary>What the player has sown.</summary>
        public Fields Fields => fields ??= new Fields(world, run.Light, RainsOn);

        bool RainsOn(int day, Cell c)
        {
            if (WeatherOn(day) != Weather.Rain) return false;
            if (!world.Endless) return true;
            Biome land = world.Land.BiomeAt(c.X, c.Z);
            return !IsDry(land) && !IsCold(land);
        }

        static bool IsDry(Biome land) => land == Biome.Desert || land == Biome.Canyon;
        static bool IsCold(Biome land) => land == Biome.Snow || land == Biome.Taiga || land == Biome.Peaks;

        void WatchFields()
        {
            Fields all = Fields;
            run.Sowed += c => all.Sow(c, Clock);
            run.Watered += c => all.Water(c, Clock);
            run.Renewed += c => all.Renew(c, Clock);
            run.Nourish = (c, whole, feet) => Grove.Feed(c, whole, Clock, feet);
        }
    }
}
