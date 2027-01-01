using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>
    /// The farmer among the settlers. He looks after every field the player has ploughed near the Hearth: reaps what is ripe, waters what
    /// is dry, and sows what grows now. Harvests and seeds go through the store. New land he never ploughs: where fields are, the player
    /// decides.
    /// </summary>
    public sealed partial class Siege
    {
        /// <summary>So far from the Hearth he looks after fields, in metres.</summary>
        public const int FarmReach = 48;
        /// <summary>Seeds of each kind that stay in the store for him.</summary>
        public const int SeedsKept = 8;
        const int Armful = 24, CanHolds = Run.BucketHolds;
        const float ChoreTime = 1.1f;

        enum Chore { None, Reap, Water, Sow }

        readonly Dictionary<Cell, Chore> chores = new Dictionary<Cell, Chore>();

        bool HasFarmer => helpers.Exists(h => h.Job == Job.Farmer);

        void Farm(Helper helper, float seconds)
        {
            bool thirsty = Survey(helper);
            if (Carried(helper) >= Armful)
            {
                GoHome(helper);
                return;
            }
            if (Reach(helper.At) is Cell bed)
            {
                Tend(helper, bed, seconds);
                return;
            }
            helper.Worked = 0f;
            if (thirsty && helper.Can < CanHolds && Shore(helper.At) is Cell pond)
            {
                helper.Can = CanHolds;
                helper.Doing = Doing.Farm;
                helper.Wait = ChoreTime;
                Face(helper, pond);
                Note(SiegeEvent.SettlerWaters, pond);
                return;
            }
            List<Cell> way = chores.Count > 0 ? WayTo(helper.At, c => Reach(c).HasValue, MinePlaces) : null;
            bool dry = way == null && thirsty && helper.Can == 0;
            if (dry) way = WayTo(helper.At, c => Shore(c).HasValue, MinePlaces);
            if (way != null && way.Count > 0)
            {
                helper.Lack = Lack.Nothing;
                Send(helper, way, Helper.Errand.Spot);
                return;
            }
            helper.Lack = dry ? Lack.Water : helper.Lack;
            if (!helper.AtHome || Carried(helper) > 0) GoHome(helper);
            else helper.Wait = 6f;
        }

        static int Carried(Helper helper)
        {
            int all = 0;
            foreach (int count in helper.Load) all += count;
            return all;
        }

        /// <summary>Finds what there is to do in the fields. True when something is dry, whether or not he has water for it.</summary>
        bool Survey(Helper helper)
        {
            chores.Clear();
            bool thirsty = false, any = false, unsown = false;
            foreach (Cell bed in Fields.Beds())
            {
                if (Math.Abs(bed.X - home.X) > FarmReach || Math.Abs(bed.Z - home.Z) > FarmReach || !world.Contains(bed)) continue;
                any = true;
                Chore chore = Chore.None;
                Block there = world.Get(bed);
                if (there == Block.Crop)
                {
                    if (Crops.IsRipe(world, bed)) chore = Chore.Reap;
                    else if (!Crops.IsWet(world, bed.Down) && Grows(Crops.KindAt(world, bed), bed)) chore = Chore.Water;
                }
                else if (there == Block.Air && world.Get(bed.Down) == Block.Tilled)
                {
                    if (Choose(helper, bed) != CropKind.None) chore = Chore.Sow;
                    else unsown = true;
                }
                if (chore == Chore.Water)
                {
                    thirsty = true;
                    if (helper.Can == 0) chore = Chore.None;
                }
                if (chore != Chore.None) chores[bed] = chore;
            }
            helper.Lack = !any ? Lack.Fields : chores.Count > 0 || thirsty ? Lack.Nothing : unsown ? Lack.Seeds : Lack.Work;
            return thirsty;
        }

        /// <summary>Whether a kind would grow in a place today.</summary>
        bool Grows(CropKind kind, Cell bed)
        {
            CropInfo info = Crops.Info(kind);
            return info.Below ? run.Light.Sky(bed) <= Crops.Dusk : (info.Seasons & Season) != 0 || Fields.IsSheltered(bed);
        }

        /// <summary>What to sow in an empty bed: what grew there before if he has it, else what he has most of.</summary>
        CropKind Choose(Helper helper, Cell bed)
        {
            CropKind last = Fields.LastIn(bed), best = CropKind.None;
            int most = 0;
            for (int i = 1; i < Crops.Count; i++)
            {
                var kind = (CropKind)i;
                int seeds = SeedsOf(helper, kind);
                if (seeds == 0 || !Crops.Suits(kind, world.Get(bed.Down)) || !Grows(kind, bed)) continue;
                if (kind == last) return kind;
                if (seeds > most) (best, most) = (kind, seeds);
            }
            return best;
        }

        int SeedsOf(Helper helper, CropKind kind)
        {
            int seed = (int)Crops.Seed(kind);
            return helper.Load[seed] + store[seed];
        }

        /// <summary>The bed he can see to from a cell: the one he stands in, or one beside it.</summary>
        Cell? Reach(Cell at)
        {
            if (chores.ContainsKey(at)) return at;
            foreach (Cell side in Cell.Sideways)
                if (chores.ContainsKey(at + side)) return at + side;
            return null;
        }

        /// <summary>Water to fill the can from, beside a cell or a step below it.</summary>
        Cell? Shore(Cell at)
        {
            foreach (Cell side in Cell.Sideways)
            {
                Cell c = at + side;
                if (world.Water(c) >= World.Full / 2) return c;
                if (!world.IsSolid(c) && world.Water(c.Down) >= World.Full / 2) return c.Down;
            }
            return null;
        }

        static void Face(Helper helper, Cell to)
        {
            float x = to.X - helper.At.X, z = to.Z - helper.At.Z, length = (float)Math.Sqrt(x * x + z * z);
            if (length > 0.1f) (helper.FaceX, helper.FaceZ) = (x / length, z / length);
        }

        void Tend(Helper helper, Cell bed, float seconds)
        {
            helper.Doing = Doing.Farm;
            Face(helper, bed);
            helper.Worked += seconds;
            if (helper.Worked < ChoreTime) return;
            helper.Worked = 0f;
            switch (chores[bed])
            {
                case Chore.Reap:
                    CropKind ripe = Crops.KindAt(world, bed);
                    helper.Load[(int)Crops.Fruit(ripe)] += Crops.Info(ripe).Harvest == Harvest.Root ? Crops.Roots : Crops.Yield;
                    if (Crops.Info(ripe).Harvest != Harvest.Root) helper.Load[(int)Crops.Seed(ripe)] += Crops.SeedsFrom(bed, Stored(Crops.Fruit(ripe)) + helper.Load[(int)Crops.Fruit(ripe)]);
                    if (Crops.Info(ripe).Regrows)
                    {
                        world.Set(bed, Block.Crop, Crops.Look(ripe, CropStage.Growing));
                        Fields.Renew(bed, Clock);
                    }
                    else world.Set(bed, Block.Air);
                    Note(SiegeEvent.SettlerReaps, bed);
                    break;
                case Chore.Water:
                    helper.Can--;
                    world.Set(bed.Down, Block.Tilled, 1);
                    Fields.Water(bed.Down, Clock);
                    Note(SiegeEvent.SettlerWaters, bed);
                    break;
                case Chore.Sow:
                    CropKind kind = Choose(helper, bed);
                    int seed = (int)Crops.Seed(kind);
                    if (helper.Load[seed] > 0) helper.Load[seed]--;
                    else store[seed]--;
                    world.Set(bed, Block.Crop, Crops.Look(kind, CropStage.Planted));
                    Fields.Sow(bed, Clock);
                    Note(SiegeEvent.SettlerSows, bed);
                    break;
            }
        }
    }
}
