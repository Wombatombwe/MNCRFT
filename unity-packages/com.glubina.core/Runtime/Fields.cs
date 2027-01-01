using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    /// <summary>
    /// What grows in the fields of the player. Time counts for a plant only while its soil is wet and its season lasts; otherwise it
    /// stands still and loses nothing. Land that is away keeps its plants, and they make up for it day by day when it comes back.
    /// </summary>
    public sealed class Fields
    {
        /// <summary>Days of the game from one stage to the next, and how long watered soil stays wet.</summary>
        public const float DaysForAStage = 3f, DaysWet = 2f;

        struct Plant
        {
            /// <summary>Days it has grown in its stage, and until when that has been worked out.</summary>
            public float Grown, Since;
        }

        readonly World world;
        readonly LightMap light;
        /// <summary>Whether it rains on a day over a place, apart from roofs.</summary>
        readonly Func<int, Cell, bool> rains;
        readonly Greenhouses houses;
        readonly Dictionary<Cell, Plant> plants = new Dictionary<Cell, Plant>();
        /// <summary>All fields, and until when each is wet.</summary>
        readonly Dictionary<Cell, float> soils = new Dictionary<Cell, float>();
        readonly List<Cell> some = new List<Cell>();
        /// <summary>What grew last in a bed that is empty now. Not saved: it only helps the farmer to sow the same again.</summary>
        readonly Dictionary<Cell, CropKind> last = new Dictionary<Cell, CropKind>();

        internal Fields(World world, LightMap light, Func<int, Cell, bool> rains)
        {
            (this.world, this.light, this.rains) = (world, light, rains);
            houses = new Greenhouses(world, light);
            world.Changed += (c, old, now) =>
            {
                if (now == Block.Tilled && old != Block.Tilled) soils[c] = 0f;
                else if (old == Block.Tilled && now != Block.Tilled)
                {
                    soils.Remove(c);
                    last.Remove(c.Up);
                }
                if (old == Block.Crop && now != Block.Crop) plants.Remove(c);
            };
        }

        public int Count => plants.Count;

        /// <summary>The cells over all fields, and those where something grows on other ground.</summary>
        internal IEnumerable<Cell> Beds()
        {
            foreach (Cell soil in soils.Keys) yield return soil.Up;
            foreach (Cell c in plants.Keys)
                if (!soils.ContainsKey(c.Down)) yield return c;
        }

        internal CropKind LastIn(Cell bed) => last.TryGetValue(bed, out CropKind kind) ? kind : CropKind.None;

        internal void Sow(Cell c, float clock)
        {
            plants[c] = new Plant { Since = clock };
            last[c] = Crops.KindAt(world, c);
            if (world.Get(c.Down) == Block.Tilled && !soils.ContainsKey(c.Down)) soils[c.Down] = 0f;
        }

        internal void Water(Cell soil, float clock)
        {
            // What was dry until now has not grown until now.
            if (plants.ContainsKey(soil.Up)) Advance(soil.Up, clock);
            soils[soil] = Math.Max(Until(soil), clock + DaysWet * Siege.DayLength);
            Show(soil, clock);
        }

        /// <summary>A plant that has been picked or fed begins its stage anew.</summary>
        internal void Renew(Cell c, float clock) => plants[c] = new Plant { Since = clock };

        float Until(Cell soil) => soils.TryGetValue(soil, out float until) ? until : 0f;

        /// <summary>Days until a plant is ready if it lacks nothing, 0 when it is.</summary>
        public float Left(Cell c)
        {
            if (world.Get(c) != Block.Crop) return 0f;
            int stages = CropStage.Mature - Crops.StageAt(world, c);
            return stages == 0 ? 0f : Math.Max(0f, stages * DaysForAStage - (plants.TryGetValue(c, out Plant plant) ? plant.Grown : 0f));
        }

        internal void Tick(float clock)
        {
            some.Clear();
            some.AddRange(plants.Keys);
            foreach (Cell c in some)
                if (world.Contains(c)) Advance(c, clock);
            some.Clear();
            some.AddRange(soils.Keys);
            int day = DayOf(clock);
            foreach (Cell soil in some)
            {
                if (!world.Contains(soil)) continue;
                if (rains(day, soil) && Open(soil)) soils[soil] = Math.Max(soils[soil], clock + DaysWet * Siege.DayLength);
                Show(soil, clock);
            }
        }

        static int DayOf(float clock) => 1 + (int)(clock / Siege.DayLength);

        void Show(Cell soil, float clock)
        {
            if (world.Get(soil) == Block.Tilled) world.Set(soil, Block.Tilled, (ushort)(Until(soil) > clock ? 1 : 0));
        }

        /// <summary>Nothing keeps the rain off. Light says nothing here: it passes glass, which rain does not.</summary>
        bool Open(Cell soil)
        {
            for (int y = world.Top(soil.X, soil.Z) - 1; y > soil.Y; y--)
                if (world.Covers(new Cell(soil.X, y, soil.Z))) return false;
            return true;
        }

        /// <summary>Whether a plant stands in a greenhouse, where it grows in every season.</summary>
        public bool IsSheltered(Cell c) => houses.Holds(c) ?? false;

        void Advance(Cell c, float clock)
        {
            if (!plants.TryGetValue(c, out Plant plant)) return;
            Cell soil = c.Down;
            Block ground = world.Get(soil);
            CropKind kind = Crops.KindAt(world, c);
            if (kind == CropKind.None)
            {
                plants.Remove(c);
                return;
            }
            if (!Crops.Suits(kind, ground))
            {
                world.Set(c, Block.Air);
                return;
            }
            CropStage stage = Crops.StageAt(world, c);
            CropInfo info = Crops.Info(kind);
            bool? housed = info.Below || stage == CropStage.Mature ? false : houses.Holds(c);
            // It makes up for the time when all of its house is there.
            if (!housed.HasValue) return;
            bool placed = !info.Below || light.Sky(c) <= Crops.Dusk, open = Open(soil);
            float from = plant.Since;
            while (from < clock)
            {
                int day = DayOf(from);
                // So that a sliver lost in rounding cannot keep it on the same day.
                float to = Math.Min(clock, Math.Max(day * Siege.DayLength, from + 0.01f));
                if (ground == Block.Tilled && open && rains(day, soil)) soils[soil] = Math.Max(Until(soil), to + DaysWet * Siege.DayLength);
                float wet = ground == Block.Mycelium ? to : Math.Min(to, Until(soil));
                if (wet > from && placed && stage != CropStage.Mature && (info.Below || housed.Value || (info.Seasons & Siege.SeasonOn(day)) != 0)) plant.Grown += (wet - from) / Siege.DayLength;
                from = to;
            }
            plant.Since = clock;
            CropStage next = stage;
            while (next < CropStage.Mature && plant.Grown >= DaysForAStage - 1e-3f)
            {
                next++;
                plant.Grown = next == CropStage.Mature ? 0f : Math.Max(0f, plant.Grown - DaysForAStage);
            }
            plants[c] = plant;
            if (next != stage) world.Set(c, Block.Crop, Crops.Look(kind, next));
        }

        // ---- Saves

        internal void Write(BinaryWriter to)
        {
            to.Write(plants.Count);
            foreach (KeyValuePair<Cell, Plant> one in plants)
            {
                to.Write(one.Key);
                to.Write(one.Value.Grown);
                to.Write(one.Value.Since);
            }
            to.Write(soils.Count);
            foreach (KeyValuePair<Cell, float> one in soils)
            {
                to.Write(one.Key);
                to.Write(one.Value);
            }
        }

        internal void Read(BinaryReader from)
        {
            int count = from.ReadInt32();
            if (count < 0) throw new InvalidDataException("Bad fields.");
            for (int i = 0; i < count; i++)
            {
                Cell c = from.ReadCell();
                plants[c] = new Plant { Grown = from.ReadSingle(), Since = from.ReadSingle() };
            }
            count = from.ReadInt32();
            if (count < 0) throw new InvalidDataException("Bad fields.");
            for (int i = 0; i < count; i++)
            {
                Cell c = from.ReadCell();
                soils[c] = from.ReadSingle();
            }
        }
    }
}
