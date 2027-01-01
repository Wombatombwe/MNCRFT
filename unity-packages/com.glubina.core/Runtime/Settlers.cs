using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    // Saved: append only.
    public enum Job : byte { Guard, Miner, Cook, Lamplighter, Farmer }
    public enum Doing { Rest, Walk, Dig, Cook, Shoot, Farm }
    /// <summary>Why someone does not work.</summary>
    public enum Lack { Nothing, Food, Torches, Way, Work, Water, Seeds, Fields }

    /// <summary>A rescued gnome who lives by the Hearth. Everyone has a job, and everyone shoots when a horde comes to the house.</summary>
    public sealed class Helper
    {
        internal enum Errand { None, Face, Spot, Home }

        /// <summary>Tells the settlers apart; also picks a name.</summary>
        public int Number { get; internal set; }
        public Job Job { get; internal set; }
        public Doing Doing { get; internal set; }
        public Lack Lack { get; internal set; }
        /// <summary>Nobody has brought food for a while: everything takes twice as long.</summary>
        public bool Hungry => Fed <= 0f;
        /// <summary>His own place by the fire.</summary>
        public Cell Post { get; internal set; }
        public float X { get; internal set; }
        public float Y { get; internal set; }
        public float Z { get; internal set; }
        public float FaceX { get; internal set; }
        public float FaceZ { get; internal set; }
        /// <summary>Seconds until the next shot; HelperEvery right after one.</summary>
        public float Rest { get; internal set; }
        public bool AtHome => At.Equals(Post) && Route.Count == 0;
        /// <summary>The cells of his mine, from the entrance to the face.</summary>
        public IReadOnlyList<Cell> Mine => Dug;

        internal Cell At;
        internal Errand Task;
        internal float Fed = Siege.DayLength, Wait, Along, Worked, Struck, LookForPost;
        internal int Way, Since;
        /// <summary>A farmer: so many beds he can still water.</summary>
        internal int Can;
        internal readonly List<Cell> Dug = new List<Cell>(), Todo = new List<Cell>();
        internal readonly Queue<Cell> Route = new Queue<Cell>();
        internal Cell? Next;
        internal readonly int[] Load = new int[Blocks.Kinds];

        internal void Stand(Cell c)
        {
            At = c;
            X = c.X + 0.5f;
            Y = c.Y;
            Z = c.Z + 0.5f;
            Along = 0f;
        }

        internal void Drop()
        {
            Route.Clear();
            Todo.Clear();
            Next = null;
            Along = Worked = 0f;
            Stand(At);
        }
    }

    /// <summary>
    /// Life in the settlement. A miner digs a real mine of his own, a cook gathers and cooks, a lamplighter puts torches
    /// where the player's tunnels would grow over, a guard watches the house. What they get lies in the store by the Hearth.
    /// </summary>
    public sealed partial class Siege
    {
        public const int StewFrom = 3, MostStew = 12, MostStored = 200;
        public const float RawFeeds = 120f, StewFeeds = 480f;
        const int MostDug = 200, FullLoad = 8, LongShift = 30, TorchEvery = 6, MinePlaces = 9000;
        const float GnomePace = 2.6f, CookTime = 12f;

        static readonly Cell[] Posts =
        {
            new Cell(2, 0, 2), new Cell(-2, 0, -2), new Cell(-2, 0, 2), new Cell(2, 0, -2),
            new Cell(3, 0, 0), new Cell(-3, 0, 0), new Cell(0, 0, 3), new Cell(1, 0, -3)
        };

        readonly List<Helper> helpers = new List<Helper>();
        readonly int[] store = new int[Blocks.Kinds];
        readonly Dictionary<Cell, Cell> cameFrom = new Dictionary<Cell, Cell>();
        readonly Queue<Cell> open = new Queue<Cell>();
        readonly int[] kept = new int[Blocks.Kinds];
        Cell home;
        float hungerTold;

        public IReadOnlyList<Helper> Helpers => helpers;

        // The store.

        public int Stored(Block item) => store[(int)item];
        void Keep(Block item, int count) => store[(int)item] = Math.Min(MostStored, store[(int)item] + count);

        static bool IsFood(Block item) => item == Block.Berries || item == Block.Mushroom || item == Block.Stew;

        /// <summary>What a lamplighter needs stays with him, and a farmer keeps seeds.</summary>
        int Reserve(Block item) => Crops.Sown(item) != CropKind.None && HasFarmer ? SeedsKept : (item == Block.Coal || item == Block.Timber || item == Block.Torch) && helpers.Exists(h => h.Job == Job.Lamplighter) ? 3 : 0;

        public bool HasGoods
        {
            get
            {
                for (int i = 0; i < store.Length; i++)
                    if (!IsFood((Block)i) && store[i] > Reserve((Block)i)) return true;
                return false;
            }
        }

        /// <summary>The player takes everything that has been dug. False when there is nothing.</summary>
        public bool TakeGoods()
        {
            if (!HasGoods) return false;
            for (int i = 0; i < store.Length; i++)
            {
                int spare = store[i] - Reserve((Block)i);
                if (IsFood((Block)i) || spare <= 0) continue;
                run.Give((Block)i, spare);
                store[i] -= spare;
            }
            return true;
        }

        public bool TakeStew()
        {
            int stew = Stored(Block.Stew);
            run.Give(Block.Stew, stew);
            store[(int)Block.Stew] = 0;
            return stew > 0;
        }

        /// <summary>How much of a thing the player would leave: all raw food, and a little for torches.</summary>
        public int Spare(Block item) => item == Block.Berries || item == Block.Mushroom ? Math.Min(run.Count(item), MostStored - Stored(item))
            : Crops.Sown(item) != CropKind.None ? HasFarmer ? Math.Min(run.Count(item), Math.Max(0, SeedsKept - Stored(item))) : 0
            : item == Block.Coal || item == Block.Timber ? Math.Min(run.Count(item), Math.Max(0, 5 - Stored(item))) : 0;

        /// <summary>What settlers can use: food, what torches are made of, and seeds.</summary>
        public static readonly IReadOnlyList<Block> Supplies = MakeSupplies();

        static List<Block> MakeSupplies()
        {
            var all = new List<Block> { Block.Berries, Block.Mushroom, Block.Coal, Block.Timber };
            for (int i = 1; i < Crops.Count; i++) all.Add(Crops.Seed((CropKind)i));
            return all;
        }

        public bool LeaveSupplies()
        {
            bool any = false;
            foreach (Block item in Supplies)
            {
                int spare = Spare(item);
                run.Give(item, -spare);
                Keep(item, spare);
                any |= spare > 0;
            }
            return any;
        }

        // The settlers.

        public void Assign(Helper helper, Job job)
        {
            if (helper.Job == job) return;
            helper.Job = job;
            helper.Drop();
            helper.Task = Helper.Errand.None;
            helper.Lack = Lack.Nothing;
            helper.Wait = 0.5f;
            Unload(helper);
            helper.LookForPost = 0f;
        }

        /// <summary>The settler someone looks at from close by, or null.</summary>
        public Helper HelperAhead(float x, float y, float z, float dx, float dy, float dz)
        {
            Helper best = null;
            float least = 0.93f;
            foreach (Helper helper in helpers)
            {
                float hx = helper.X - x, hy = helper.Y + 0.8f - y, hz = helper.Z - z;
                float away = (float)Math.Sqrt(hx * hx + hy * hy + hz * hz);
                if (away > 3.4f || away < 0.01f) continue;
                float straight = (hx * dx + hy * dy + hz * dz) / away;
                if (straight <= least || !Free(x, y, z, helper.X, helper.Y + 0.8f, helper.Z)) continue;
                least = straight;
                best = helper;
            }
            return best;
        }

        internal void AddHelper()
        {
            if (helpers.Count >= MostHelpers) return;
            if (helpers.Count == 0) home = world.Hearth;
            Cell side = Posts[helpers.Count];
            float length = (float)Math.Sqrt(side.X * side.X + side.Z * side.Z);
            // They look outwards, with their backs to the fire.
            var helper = new Helper { Number = helpers.Count, FaceX = side.X / length, FaceZ = side.Z / length, Rest = 0.4f * helpers.Count };
            helpers.Add(helper);
            FindPost(helper);
            helper.Stand(helper.Post);
        }

        // A guard climbs on whatever is built there, the others stay on the floor of the house.
        void FindPost(Helper helper)
        {
            Cell wish = world.Hearth + Posts[helper.Number];
            Cell top = Generator.TopCell(world, Inside(wish.X), Inside(wish.Z));
            bool near = Math.Abs(top.Y - wish.Y) <= 6;
            Cell? floor = helper.Job == Job.Guard && near ? null : Generator.Beside(world, world.Hearth, wish, 3);
            bool stays = helper.AtHome;
            helper.Post = floor ?? top;
            helper.LookForPost = 1f;
            if (stays && helper.Task == Helper.Errand.None) helper.Stand(helper.Post);
        }

        void Help(float seconds)
        {
            if (helpers.Count == 0) return;
            hungerTold -= seconds;
            if (!home.Equals(world.Hearth) && world.HasHearth)
            {
                // The house has moved, and they with it.
                home = world.Hearth;
                foreach (Helper helper in helpers)
                {
                    Unload(helper);
                    helper.Drop();
                    helper.Dug.Clear();
                    helper.Task = Helper.Errand.None;
                    FindPost(helper);
                    helper.Stand(helper.Post);
                }
            }
            foreach (Helper helper in helpers)
            {
                if ((helper.LookForPost -= seconds) <= 0f && world.HasHearth) FindPost(helper);
                EatFromStore(helper, seconds);
                helper.Rest = Math.Max(0f, helper.Rest - seconds);
                float pace = seconds * (helper.Hungry ? 0.5f : 1f);
                if (!world.HasHearth) helper.Doing = Doing.Rest;
                else if (Attacked || (helper.Job == Job.Guard && enemies.Exists(e => !e.Asleep))) Defend(helper, pace);
                else Work(helper, pace);
            }
        }

        void EatFromStore(Helper helper, float seconds)
        {
            helper.Fed = Math.Max(0f, helper.Fed - seconds);
            if (helper.Fed > 0f) return;
            foreach (Block item in new[] { Block.Berries, Block.Mushroom, Block.Stew })
            {
                if (Stored(item) == 0) continue;
                store[(int)item]--;
                helper.Fed = item == Block.Stew ? StewFeeds : RawFeeds;
                return;
            }
            // What the fields gave comes last, and corn is for the mill.
            for (int i = 1; i < Crops.Count; i++)
            {
                Block fruit = Crops.Fruit((CropKind)i);
                if (Crops.Info((CropKind)i).Food <= 0f || (Crops.Info((CropKind)i).Use & CropUse.Flour) != 0 || Stored(fruit) <= Reserve(fruit)) continue;
                store[(int)fruit]--;
                helper.Fed = RawFeeds;
                return;
            }
            if (hungerTold > 0f) return;
            hungerTold = DayLength;
            Note(SiegeEvent.SettlersHungry, helper.At);
        }

        void Defend(Helper helper, float seconds)
        {
            if (!helper.AtHome)
            {
                if (helper.Task != Helper.Errand.Home) GoHome(helper);
                Follow(helper, seconds);
                return;
            }
            Arrive(helper);
            helper.Doing = Doing.Shoot;
            if (helper.Rest > 0f) return;
            if (!Snipe(helper.X, helper.Y + 0.95f, helper.Z, 0f, HelperReach * Clarity, HelperDamage, false, out float faceX, out float faceZ)) return;
            helper.FaceX = faceX;
            helper.FaceZ = faceZ;
            // Whoever is not a guard is a slower shot.
            helper.Rest = HelperEvery * (helper.Job == Job.Guard ? 1f : 2f) * (helper.Hungry ? 2f : 1f);
            Note(SiegeEvent.HelperShoots, helper.X, helper.Y + 0.95f, helper.Z);
        }

        void Arrive(Helper helper)
        {
            if (helper.Task == Helper.Errand.None) return;
            helper.Task = Helper.Errand.None;
            helper.Since = 0;
            Unload(helper);
        }

        void Unload(Helper helper)
        {
            bool any = false;
            for (int i = 0; i < store.Length; i++)
            {
                if (helper.Load[i] == 0) continue;
                Keep((Block)i, helper.Load[i]);
                helper.Load[i] = 0;
                any = true;
            }
            if (any) Note(SiegeEvent.SettlerBrings, helper.At);
        }

        void Work(Helper helper, float seconds)
        {
            if (helper.Route.Count > 0)
            {
                Follow(helper, seconds);
                return;
            }
            if (helper.Task == Helper.Errand.Home)
            {
                if (helper.AtHome) Arrive(helper);
                else GoHome(helper);
                return;
            }
            helper.Doing = Doing.Rest;
            if ((helper.Wait -= seconds) > 0f) return;
            helper.Wait = 0f;
            switch (helper.Job)
            {
                case Job.Miner:
                    if (helper.Task == Helper.Errand.Face) DigOn(helper, seconds);
                    else GoDown(helper);
                    break;
                case Job.Cook:
                    CookOrGather(helper, seconds);
                    break;
                case Job.Lamplighter:
                    LightUp(helper);
                    break;
                case Job.Farmer:
                    Farm(helper, seconds);
                    break;
                default:
                    if (!helper.AtHome) GoHome(helper);
                    break;
            }
        }

        // Walking.

        /// <summary>While set, rock that has closed a tunnel does not count.</summary>
        bool reopens;

        bool Passes(Cell c)
        {
            Block block = world.Get(c);
            return !world.IsSolid(c) || block == Block.Gate || block == Block.Growth || block == Block.Door || block == Block.DoorTop || block == Block.Glazing && Glazing.IsDoor(Glazing.PartOf(world.Look(c))) || (reopens && scars.Contains(c) && May(c));
        }

        /// <summary>The way on foot to the nearest cell that will do, without the first cell, or null.</summary>
        List<Cell> WayTo(Cell from, Func<Cell, bool> goal, int places)
        {
            cameFrom.Clear();
            open.Clear();
            open.Enqueue(from);
            cameFrom[from] = from;
            while (open.Count > 0)
            {
                Cell c = open.Dequeue();
                if (goal(c))
                {
                    var way = new List<Cell>();
                    for (; !c.Equals(from); c = cameFrom[c]) way.Add(c);
                    way.Reverse();
                    return way;
                }
                if (cameFrom.Count > places) continue;
                foreach (Cell side in Cell.Sideways)
                {
                    Cell n = c + side;
                    if (!world.Inside(n, 1) || !Passes(n.Up)) continue;
                    if (!Passes(n))
                    {
                        if (!Passes(n.Up.Up) || !Passes(c.Up.Up)) continue;
                        n = n.Up;
                    }
                    else
                    {
                        // A step down may have grown over: then there are two ways to go on.
                        if (Passes(n.Down) && world.IsSolid(n.Down.Down)) Visit(n.Down, c);
                        if (!world.Bears(n)) continue;
                    }
                    Visit(n, c);
                }
            }
            return null;

            void Visit(Cell n, Cell before)
            {
                if (cameFrom.ContainsKey(n) || world.Water(n.Up) > 2) return;
                cameFrom[n] = before;
                open.Enqueue(n);
            }
        }

        static void Send(Helper helper, IEnumerable<Cell> way, Helper.Errand task)
        {
            helper.Drop();
            foreach (Cell c in way) helper.Route.Enqueue(c);
            helper.Task = task;
        }

        void GoHome(Helper helper)
        {
            var way = new List<Cell>();
            Cell from = helper.At;
            // Out of his own mine a miner knows the way, even when something has fallen into it.
            int place = helper.Dug.LastIndexOf(from);
            for (int i = place - 1; i >= 0; i--) way.Add(from = helper.Dug[i]);
            List<Cell> rest = WayTo(from, c => c.Equals(helper.Post), MinePlaces);
            if (rest == null)
            {
                // Someone has walled up the way. Gnomes always find another one.
                helper.Drop();
                helper.Task = Helper.Errand.Home;
                helper.Stand(helper.Post);
                return;
            }
            way.AddRange(rest);
            Send(helper, way, Helper.Errand.Home);
        }

        void Follow(Helper helper, float seconds)
        {
            if (helper.Route.Count == 0) return;
            Cell next = helper.Route.Peek(), from = helper.At;
            foreach (Cell c in new[] { next, next.Up, (next.Y < from.Y ? next : from).Up.Up })
            {
                if (Blocks.IsDoor(world.Get(c)) || Blocks.IsGate(world.Get(c)) || world.Get(c) == Block.Glazing) LetThrough(c);
                if (!world.IsSolid(c) || (c.Equals(from.Up.Up) && next.Y <= from.Y)) continue;
                if (May(c)) Hack(helper, c, seconds);
                else GiveUp(helper);
                return;
            }
            if (!world.Bears(next))
            {
                if (!helper.Dug.Contains(next) || !Bridge(next.Down))
                {
                    GiveUp(helper);
                    return;
                }
            }
            helper.Doing = Doing.Walk;
            float x = next.X - from.X, z = next.Z - from.Z;
            helper.FaceX = x;
            helper.FaceZ = z;
            helper.Along += seconds * GnomePace;
            if (helper.Along >= 1f)
            {
                helper.Stand(helper.Route.Dequeue());
                return;
            }
            float part = helper.Along, rise = next.Y - from.Y;
            helper.X = from.X + 0.5f + x * part;
            helper.Z = from.Z + 0.5f + z * part;
            // Up before the edge of a step, down after it.
            float climb = rise > 0f ? part * 2.2f : part * 2.2f - 1.2f;
            helper.Y = from.Y + rise * Math.Max(0f, Math.Min(1f, climb));
        }

        void GiveUp(Helper helper)
        {
            bool homewards = helper.Task == Helper.Errand.Home;
            Cell floor = helper.At;
            while (floor.Y > 1 && !world.Bears(floor)) floor = floor.Down;
            helper.At = floor;
            helper.Drop();
            helper.Task = Helper.Errand.Home;
            if (homewards) helper.Stand(helper.Post);
        }

        // Digging.

        /// <summary>Whether a settler may take a block: only rock and earth the player's own pickaxe could take, never what somebody has built.</summary>
        bool May(Cell c)
        {
            Block block = world.Get(c);
            return world.Inside(c, 4) && c.Y > 5 && !Kept(block) && !Blocks.IsMachine(world.Get(c.Up)) && run.CanMine(block)
                && Generator.Between(c, world.Heart) > Generator.HallRadius + 6;
        }

        static bool IsOre(Block block) => block == Block.Coal || block == Block.Iron || block == Block.Crystal || block == Block.CopperOre || block == Block.GoldOre || block == Block.Timber || block >= Block.SilverOre && block <= Block.EmeraldOre;

        /// <summary>Works on a block. True when it is gone.</summary>
        bool Hack(Helper helper, Cell c, float seconds)
        {
            helper.Doing = Doing.Dig;
            float x = c.X - helper.At.X, z = c.Z - helper.At.Z, length = (float)Math.Sqrt(x * x + z * z);
            if (length > 0.1f)
            {
                helper.FaceX = x / length;
                helper.FaceZ = z / length;
            }
            Block block = world.Get(c);
            if ((helper.Struck -= seconds) <= 0f)
            {
                helper.Struck = 0.55f;
                Note(SiegeEvent.SettlerDigs, c);
            }
            helper.Worked += seconds;
            if (helper.Worked < 0.5f + Blocks.Info(block).Hardness * 2.2f / (1f + 0.6f * run.PickTier)) return false;
            helper.Worked = 0f;
            Block above = world.Get(c.Up);
            if (Blocks.NeedsFloor(above))
            {
                if (above == Block.Sapling || above == Block.Crop) above = world.Thing(c.Up);
                world.Set(c.Up, Block.Air);
                helper.Load[(int)(above == Block.BerryBush ? Block.Bush : above)]++;
            }
            world.Set(c, Block.Air);
            if (scars.Remove(c)) Wound(c);
            if (IsOre(block) || block == Block.Stone || block == Block.Slate || block == Block.Basalt) helper.Load[(int)block]++;
            return true;
        }

        bool Bridge(Cell c) => world.Contains(c) && !world.IsSolid(c) && (world.Get(c) == Block.Air || Blocks.IsPlant(world.Get(c))) && world.Set(c, Block.Planks);

        void GoDown(Helper helper)
        {
            if (helper.Dug.Count == 0 && !BeginMine(helper))
            {
                helper.Lack = Lack.Way;
                helper.Wait = 6f;
                return;
            }
            List<Cell> way = WayTo(helper.At, c => c.Equals(helper.Dug[0]), 2500);
            if (way == null)
            {
                // The entrance is closed: he begins somewhere else.
                helper.Dug.Clear();
                helper.Way++;
                helper.Wait = 2f;
                return;
            }
            helper.Lack = Lack.Nothing;
            for (int i = 1; i < helper.Dug.Count; i++) way.Add(helper.Dug[i]);
            Send(helper, way, Helper.Errand.Face);
        }

        bool BeginMine(Helper helper)
        {
            for (int turn = 0; turn < 4; turn++, helper.Way++)
            {
                Cell side = Cell.Sideways[Order[(helper.Way + helper.Number) & 3]];
                // Close to the fire, so that it is already below the walls of the house when it gets there.
                Cell? found = null;
                WayTo(helper.At, c =>
                {
                    Cell to = c + new Cell(-home.X, -home.Y, -home.Z);
                    int along = to.X * side.X + to.Z * side.Z, across = Math.Abs(to.X * side.Z) + Math.Abs(to.Z * side.X);
                    if (along < 2 || along > 4 || across > 1 || Math.Abs(to.Y) > 3 || helpers.Exists(h => h.Dug.Contains(c)) || !Steps(c + side, true)) return false;
                    found = c;
                    return true;
                }, 500);
                if (!found.HasValue) continue;
                helper.Dug.Clear();
                helper.Dug.Add(found.Value);
                return true;
            }
            return false;
        }

        // First one way, then the opposite one.
        static readonly int[] Order = { 0, 2, 1, 3 };

        /// <summary>Whether the mine may go on into a cell on this level, or one lower.</summary>
        bool Steps(Cell c, bool down)
        {
            if (down) c = c.Down;
            for (int y = 0; y < (down ? 3 : 2); y++)
            {
                Cell at = c + new Cell(0, y, 0);
                if (world.IsSolid(at) && !May(at)) return false;
                if (!May(at) && !world.Contains(at)) return false;
                // They smell water and gas through the wall, and turn aside.
                if (!Dry(at)) return false;
            }
            if (!world.Inside(c, 5) || c.Y < 8) return false;
            Block floor = world.Get(c.Down);
            return (Blocks.IsSolid(floor) || floor == Block.Air || Blocks.IsPlant(floor)) && Generator.Between(c, world.Heart) > Generator.HallRadius + 8;
        }

        void DigOn(Helper helper, float seconds)
        {
            if (helper.Todo.Count > 0)
            {
                Cell c = helper.Todo[0];
                if (!world.IsSolid(c) || !May(c) || Hack(helper, c, seconds)) helper.Todo.RemoveAt(0);
                return;
            }
            if (helper.Next.HasValue)
            {
                Cell next = helper.Next.Value;
                helper.Next = null;
                if (!world.Bears(next)) Bridge(next.Down);
                helper.Dug.Add(next);
                helper.Route.Enqueue(next);
                helper.Since++;
                foreach (Cell place in new[] { next, next.Up })
                foreach (Cell side in Cell.Neighbours)
                    if (side.Y >= 0 && IsOre(world.Get(place + side)) && May(place + side) && Dry(place + side)) helper.Todo.Add(place + side);
                return;
            }
            if (helper.Dug.Count % TorchEvery == 3) Niche(helper);
            int ore = 0;
            foreach (Block item in new[] { Block.Coal, Block.Iron, Block.Crystal, Block.Timber }) ore += helper.Load[(int)item];
            if (ore >= FullLoad || helper.Since >= LongShift)
            {
                GoHome(helper);
                return;
            }
            if (helper.Dug.Count < MostDug && Onwards(helper)) return;
            // Worked out: next time a new one.
            GoHome(helper);
            helper.Dug.Clear();
            helper.Way++;
        }

        /// <summary>Plans the next cell: down while the pickaxe can take it, else straight on, else round a corner.</summary>
        bool Onwards(Helper helper)
        {
            Cell last = helper.Dug[helper.Dug.Count - 1];
            Cell ahead = Cell.Sideways[Order[(helper.Way + helper.Number) & 3]];
            if (helper.Dug.Count > 1)
            {
                Cell before = helper.Dug[helper.Dug.Count - 2];
                ahead = new Cell(last.X - before.X, 0, last.Z - before.Z);
            }
            var sides = new List<Cell> { ahead, new Cell(ahead.Z, 0, -ahead.X), new Cell(-ahead.Z, 0, ahead.X) };
            // The long gallery at the bottom winds a little, to see more rock.
            if (helper.Dug.Count % 24 == 0) (sides[0], sides[1]) = (sides[1], sides[0]);
            foreach (Cell side in sides)
            foreach (bool down in new[] { true, false })
            {
                Cell c = last + side;
                if (!Steps(c, down)) continue;
                if (down) c = c.Down;
                if (helpers.Exists(h => h.Dug.Exists(d => Generator.Between(d, c) < (h == helper ? 1f : 3f)))) continue;
                helper.Next = c;
                for (int y = down ? 2 : 1; y >= 0; y--) helper.Todo.Add(c + new Cell(0, y, 0));
                return true;
            }
            return false;
        }

        // A torch in the wall beside him, out of the way. It also keeps the deep from closing the mine.
        void Niche(Helper helper)
        {
            Cell at = helper.At;
            Cell before = helper.Dug[helper.Dug.Count - 2];
            var side = new Cell(at.Z - before.Z, 0, before.X - at.X);
            foreach (int way in new[] { 1, -1 })
            {
                Cell c = at.Up + new Cell(side.X * way, 0, side.Z * way);
                if (world.Get(c) == Block.Torch) return;
                if (!world.IsSolid(c) || !May(c) || !world.Bears(c) || !world.IsSolid(c.Up) || !Dry(c)) continue;
                world.Set(c, Block.Torch);
                return;
            }
            if (world.Get(at) == Block.Air && world.Bears(at) && Lightable(at)) world.Set(at, Block.Torch);
        }

        // The kitchen.

        void CookOrGather(Helper helper, float seconds)
        {
            int raw = Stored(Block.Berries) + Stored(Block.Mushroom);
            if (helper.AtHome && raw >= StewFrom && Stored(Block.Stew) < MostStew)
            {
                helper.Lack = Lack.Nothing;
                helper.Doing = Doing.Cook;
                // He turns to the fire, his pot stands before him.
                float x = home.X - helper.At.X, z = home.Z - helper.At.Z, length = Math.Max(0.1f, (float)Math.Sqrt(x * x + z * z));
                helper.FaceX = x / length;
                helper.FaceZ = z / length;
                helper.Worked += seconds;
                if (helper.Worked < CookTime) return;
                helper.Worked = 0f;
                for (int i = 0; i < StewFrom; i++) store[(int)(Stored(Block.Berries) >= Stored(Block.Mushroom) ? Block.Berries : Block.Mushroom)]--;
                Keep(Block.Stew, 1);
                Note(SiegeEvent.SettlerCooks, helper.At);
                return;
            }
            helper.Worked = 0f;
            if (helper.Task == Helper.Errand.Spot)
            {
                Gather(helper);
                helper.Since++;
            }
            if (Stored(Block.Stew) >= MostStew)
            {
                helper.Lack = Lack.Work;
                helper.Wait = 5f;
                if (!helper.AtHome) GoHome(helper);
                return;
            }
            List<Cell> way = helper.Since < 3 ? WayTo(helper.At, Ripe, 6000) : null;
            if (way != null)
            {
                helper.Lack = Lack.Nothing;
                Send(helper, way, Helper.Errand.Spot);
                return;
            }
            if (!helper.AtHome)
            {
                GoHome(helper);
                return;
            }
            helper.Since = 0;
            helper.Lack = Lack.Food;
            helper.Wait = 8f;
        }

        // The last mushroom of a colony is left to grow.
        bool Ripe(Cell c)
        {
            Block block = world.Get(c);
            return block == Block.BerryBush || (block == Block.Mushroom && mushrooms.Exists(m => !m.Equals(c) && Generator.Between(m, c) < 4f));
        }

        void Gather(Helper helper)
        {
            Cell c = helper.At;
            if (!Ripe(c)) return;
            bool berries = world.Get(c) == Block.BerryBush;
            helper.Load[(int)(berries ? Block.Berries : Block.Mushroom)] += berries ? 2 + (c.GetHashCode() & 1) : 1;
            world.Set(c, berries ? Block.Bush : Block.Air);
        }

        // The lights.

        void LightUp(Helper helper)
        {
            if (helper.Task == Helper.Errand.Spot && world.Get(helper.At) == Block.Air && world.Bears(helper.At) && Lightable(helper.At) && Stored(Block.Torch) > 0)
            {
                store[(int)Block.Torch]--;
                world.Set(helper.At, Block.Torch);
                Note(SiegeEvent.SettlerLights, helper.At);
                helper.Task = Helper.Errand.Face;
                helper.Wait = 0.8f;
                return;
            }
            if (Stored(Block.Torch) == 0 && Stored(Block.Timber) > 0 && Stored(Block.Coal) > 0)
            {
                store[(int)Block.Timber]--;
                store[(int)Block.Coal]--;
                Keep(Block.Torch, 4);
            }
            List<Cell> way = null;
            if (Stored(Block.Torch) == 0) helper.Lack = Lack.Torches;
            else
            {
                int left = 12;
                reopens = true;
                way = WayTo(helper.At, c => left > 0 && Darkens(c, ref left), MinePlaces);
                reopens = false;
                helper.Lack = way == null ? Lack.Work : Lack.Nothing;
            }
            if (way != null) Send(helper, way, Helper.Errand.Spot);
            else if (!helper.AtHome) GoHome(helper);
            else helper.Wait = 10f;
        }

        /// <summary>Whether a dug place is about to grow over. Looking closely takes time, so only a few are looked at.</summary>
        bool Darkens(Cell c, ref int left)
        {
            if (!wounds.Contains(c) || !world.Bears(c)) return false;
            Block block = world.Get(c);
            if ((block != Block.Air && block != Block.Growth) || !Lightable(c)) return false;
            foreach (Cell torch in torches)
                if (Generator.Between(torch, c) <= MostHold) return false;
            if (HeldByPlace(c)) return false;
            left--;
            return !Held(c);
        }

        void WriteSettlers(BinaryWriter to)
        {
            foreach (Helper helper in helpers)
            {
                to.Write((byte)helper.Job);
                to.Write(helper.Fed);
                to.Write(helper.Way);
                to.Write(helper.Dug.Count);
                foreach (Cell c in helper.Dug) to.Write(c);
            }
            // What someone carries is already counted as brought.
            for (int i = 0; i < store.Length; i++)
            {
                int count = store[i];
                foreach (Helper helper in helpers) count += helper.Load[i];
                kept[i] = Math.Min(MostStored, count);
            }
            to.Write(kept.Length);
            foreach (int count in kept) to.Write(count);
        }

        void ReadSettlers(BinaryReader from, int version)
        {
            foreach (Helper helper in helpers)
            {
                byte job = from.ReadByte();
                if (job > (byte)Job.Farmer) throw new InvalidDataException("Unknown job.");
                helper.Job = (Job)job;
                helper.Fed = from.ReadSingle();
                helper.Way = from.ReadInt32() & 0xffff;
                int cells = from.ReadInt32();
                if (cells < 0 || cells > MostDug) throw new InvalidDataException("Bad mine.");
                for (; cells > 0; cells--) helper.Dug.Add(from.ReadPlace(world, version));
                FindPost(helper);
                helper.Stand(helper.Post);
            }
            int known = from.ReadInt32();
            if (known < 0 || known > store.Length) throw new InvalidDataException("Unknown stores.");
            for (int i = 0; i < known; i++) store[i] = Math.Max(0, Math.Min(MostStored, from.ReadInt32()));
        }
    }
}
