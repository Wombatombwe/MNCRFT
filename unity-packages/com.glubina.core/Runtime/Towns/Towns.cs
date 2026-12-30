using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace Glubina.Core
{
    public enum TownNews { Built, Hungry, Raided, Held, Leaves, Moved, Founded, Met, Grown }

    /// <summary>
    /// All towns anybody has come near to. They grow by themselves, move away when a place no longer feeds them, and found
    /// new ones. What they build near the player is set block by block.
    /// </summary>
    public sealed partial class Towns
    {
        /// <summary>A town goes at least so far from the player to a new place, so that no one sees it appear.</summary>
        const float Unseen = 380f, FarthestMove = 1500f;
        const float PackingDays = 0.4f, NewsReach = 700f;
        const int StepsAtOnce = 40;

        readonly World world;
        readonly Land land;
        readonly List<Town> all = new List<Town>();
        readonly HashSet<Town> known = new HashSet<Town>();
        readonly List<(TownNews what, Town town, Town other)> news = new List<(TownNews, Town, Town)>();
        readonly List<Town.News> more = new List<Town.News>();
        /// <summary>When changed land was last seen: whatever has been built since then is missing in it.</summary>
        readonly Dictionary<(int x, int z), float> dates = new Dictionary<(int, int), float>();
        float beat, look;

        /// <summary>Days since the beginning.</summary>
        public float Now { get => land.Now; internal set => land.Now = value; }
        public IReadOnlyList<Town> All => all;
        /// <summary>What has happened during the last tick, wherever the player can have heard of it.</summary>
        public IReadOnlyList<(TownNews what, Town town, Town other)> News => news;

        internal Towns(World world)
        {
            this.world = world;
            land = world.Land;
            world.Came += CatchUp;
            world.Goes += (x, z) =>
            {
                if (world.IsChanged(x, z) && Touches(x, z)) dates[(x, z)] = Now;
            };
        }

        bool Touches(int cx, int cz)
        {
            foreach (Town town in all)
                if (town.Site.Near(cx * 16 + 8, cz * 16 + 8, 8)) return true;
            return false;
        }

        /// <summary>The town a place belongs to, deserted ones too, or null.</summary>
        public Town At(Cell c)
        {
            foreach (Town town in all)
                if (town.Site.Near(c.X, c.Z, -TownSite.Skirt) && Math.Abs(c.Y - town.Site.Cell.Y) < 40) return town;
            return null;
        }

        /// <summary>The nearest town that meets a wish, or null.</summary>
        public Town Nearest(Cell from, Func<Town, bool> wish)
        {
            Town best = null;
            float least = float.MaxValue;
            foreach (Town town in all)
            {
                float away = Flat(town.Site.Cell, from);
                if (away >= least || !wish(town)) continue;
                (least, best) = (away, town);
            }
            return best;
        }

        static float Flat(Cell a, Cell b)
        {
            float x = a.X - b.X, z = a.Z - b.Z;
            return (float)Math.Sqrt(x * x + z * z);
        }

        // ---- Every tick

        Cell about;
        readonly HashSet<(int x, int z)> asked = new HashSet<(int, int)>();
        /// <summary>So many squares of the grid of towns around the player are looked at ahead.</summary>
        const int SeenAhead = 3;

        internal void Tick(float seconds, Body player, Siege siege)
        {
            news.Clear();
            Now += seconds / Siege.DayLength;
            look -= seconds;
            if (look <= 0f)
            {
                look = 1f;
                about = player.Feet;
                LookAhead();
                Notice();
            }
            beat += seconds / Siege.DayLength;
            for (; beat >= Town.Beat; beat -= Town.Beat)
                for (int i = 0; i < all.Count; i++) Live(all[i], player.Feet);
            foreach (Town town in all) Build(town);
            Walk(seconds, player, siege);
            Town here = At(player.Feet);
            if (here != null && !here.Met)
            {
                here.Met = true;
                Tell(TownNews.Met, here);
            }
        }

        /// <summary>Towns are first known to the land, when it makes itself around them. From here on they live with everybody else.</summary>
        internal void Notice()
        {
            foreach (Town town in land.KnownTowns)
                if (known.Add(town)) all.Add(town);
        }

        /// <summary>Finds out aside who lives around the player and where others could go: that takes a moment, and one sees smoke from afar.</summary>
        void LookAhead()
        {
            int cx = Land.Floor(about.X, Land.TownStep), cz = Land.Floor(about.Z, Land.TownStep);
            for (int z = cz - SeenAhead; z <= cz + SeenAhead; z++)
            for (int x = cx - SeenAhead; x <= cx + SeenAhead; x++)
            {
                if (!asked.Add((x, z))) continue;
                int gx = x, gz = z;
                Task.Run(() =>
                {
                    if (land.SiteIn(gx, gz) is TownSite site) land.TownIn(site);
                });
            }
        }

        /// <summary>One from a save, or one that has just been founded.</summary>
        void Wake(Town town)
        {
            land.Settle(town);
            if (known.Add(town)) all.Add(town);
        }

        void Tell(TownNews what, Town town, Town other = null) => news.Add((what, town, other));

        void Live(Town town, Cell player)
        {
            if (town.State == TownState.Left) return;
            if (town.State == TownState.Leaving)
            {
                town.Going -= Town.Beat;
                if (town.Going <= 0f) Move(town, player);
                return;
            }
            more.Clear();
            House work = town.Work;
            int stage = work?.Stage ?? 0, placed = work?.Placed ?? 0;
            int people = town.People;
            Town.News what = town.Live(Now, more);
            if (town.Own && town.People > people) Tell(TownNews.Grown, town);
            if (work != null && work.Stage != stage)
            {
                // The last touches.
                Cell c = town.Site.Plot(work.Slot);
                PlanStep[] steps = land.StepsOf(town, work, stage & 15, stage >> 4);
                if (Here(c))
                    for (; placed < steps.Length; placed++) Do(c, steps[placed]);
                if (town.Own && (stage & 15) == 0) Pave(town, work);
            }
            Hear(what, town, player);
            foreach (Town.News each in more) Hear(each, town, player);
        }

        void Hear(Town.News what, Town town, Cell player)
        {
            // One hears of places one has been to, and of what goes on close by.
            bool heard = town.Met || Flat(town.Site.Cell, player) < NewsReach / 4f;
            switch (what)
            {
                case Town.News.Built: if (heard) Tell(TownNews.Built, town); break;
                case Town.News.Hungry: if (heard) Tell(TownNews.Hungry, town); break;
                case Town.News.Raided: if (heard) Tell(TownNews.Raided, town); break;
                case Town.News.Held: if (heard) Tell(TownNews.Held, town); break;
                case Town.News.MustGo:
                    if (FreePlace(town, player) == null) return;
                    town.State = TownState.Leaving;
                    town.Going = PackingDays;
                    if (heard) Tell(TownNews.Leaves, town);
                    break;
                case Town.News.Colony:
                    // Far from the player nobody spreads, and nobody where it is full: or there would be no end of towns.
                    if (Flat(town.Site.Cell, player) > SpreadReach || Crowd(town.Site.Cell) >= MostNeighbours) return;
                    TownSite site = FreePlace(town, player);
                    if (site == null || Flat(site.Cell, player) > SpreadReach) return;
                    Town young = Town.New(site, town, town.Colonize(), 0.35f);
                    young.Goodwill = town.Goodwill / 2f;
                    Wake(young);
                    if (heard) Tell(TownNews.Founded, town, young);
                    break;
            }
        }

        const float SpreadReach = 1000f, CrowdReach = 900f;
        const int MostNeighbours = 3;

        /// <summary>How many towns live around a place.</summary>
        int Crowd(Cell c)
        {
            int count = 0;
            foreach (Town town in all)
                if (town.State != TownState.Left && Flat(town.Site.Cell, c) < CrowdReach) count++;
            return count;
        }

        /// <summary>The best place nobody has ever lived in: near, and in land they like. Null when none is known.</summary>
        TownSite FreePlace(Town town, Cell player)
        {
            TownSite best = null;
            float least = float.MaxValue;
            foreach (TownSite site in land.KnownSites)
            {
                float away = Flat(site.Cell, town.Site.Cell);
                if (away > FarthestMove || Flat(site.Cell, player) < Unseen || !world.IsUntouched(site) || Own != null && site.Near(Own.Site.Cell.X, Own.Site.Cell.Z, TownSite.OwnReach)) continue;
                // A strange land is as bad as a long way.
                if (!Peoples.Likes(town.Race, site.Biome)) away += 450f;
                if (away >= least || land.TownIn(site) != null || !HasRoom(site, town)) continue;
                (least, best) = (away, site);
            }
            return best;
        }

        /// <summary>Those who move look for land that is not full: no stretch takes more than two towns, and they keep apart.</summary>
        bool HasRoom(TownSite site, Town mover)
        {
            Patch patch = land.PatchOf(site);
            if (patch == null) return false;
            int count = 0;
            foreach (Town town in all)
            {
                if (town.State == TownState.Left || town.Own || town == mover && town.State == TownState.Leaving) continue;
                if (Flat(town.Site.Cell, site.Cell) < Land.TownsApart) return false;
                if (land.PatchOf(town.Site)?.First == patch.First && ++count >= Patch.MostTowns) return false;
            }
            return true;
        }

        void Move(Town town, Cell player)
        {
            TownSite site = FreePlace(town, player);
            if (site == null)
            {
                town.State = TownState.Living;
                return;
            }
            Town next = Town.New(site, town, town.People, 0.6f);
            next.Goodwill = town.Goodwill;
            next.Gifts = town.Gifts;
            town.State = TownState.Left;
            Wake(next);
            if (town.Met || Flat(town.Site.Cell, player) < NewsReach / 4f) Tell(TownNews.Moved, town, next);
        }

        // ---- Building where somebody can see it

        void Build(Town town)
        {
            House house = town.State == TownState.Living ? town.Work : null;
            if (house == null) return;
            PlanStep[] steps = land.StepsOf(town, house, house.Level, house.Target);
            int wanted = (int)(steps.Length * house.Done);
            if (house.Placed >= wanted) return;
            Cell c = town.Site.Plot(house.Slot);
            if (!Here(c))
            {
                house.Placed = wanted;
                return;
            }
            for (int left = StepsAtOnce; left > 0 && house.Placed < wanted; left--)
            {
                Do(c, steps[house.Placed]);
                house.Placed++;
            }
        }

        /// <summary>Whether any land under a plot is there.</summary>
        bool Here(Cell c)
        {
            foreach (int z in new[] { -Plan.Half, Plan.Half })
            foreach (int x in new[] { -Plan.Half, Plan.Half })
                if (world.Has(c.X + x >> 4, c.Z + z >> 4)) return true;
            return false;
        }

        void Do(Cell c, PlanStep step)
        {
            Cell at = c + new Cell(step.X, step.Y, step.Z);
            Block old = world.Get(at);
            // What the player has put there stays: a chest with treasure or the fire itself.
            if (old == Block.Hearth || old == Block.Chest || old == Block.Site) return;
            world.Set(at, step.Block, step.Look);
        }

        /// <summary>Land comes back that was away while they went on building.</summary>
        void CatchUp(int cx, int cz)
        {
            float made = world.DateOf(cx, cz);
            if (dates.TryGetValue((cx, cz), out float seen))
            {
                made = seen;
                dates.Remove((cx, cz));
            }
            bool changed = world.IsChanged(cx, cz);
            foreach (Town town in all)
            {
                if (!town.Site.Near(cx * 16 + 8, cz * 16 + 8, 8)) continue;
                foreach (House house in town.Houses)
                {
                    Cell c = town.Site.Plot(house.Slot);
                    int x0 = Math.Max(cx * 16, c.X - Plan.Half), x1 = Math.Min(cx * 16 + 15, c.X + Plan.Half), z0 = Math.Max(cz * 16, c.Z - Plan.Half), z1 = Math.Min(cz * 16 + 15, c.Z + Plan.Half);
                    if (x0 > x1 || z0 > z1) continue;
                    if (house.Level > 0 && house.Dated > made)
                    {
                        Plan plan = land.PlanOf(town, house, house.Level);
                        for (int y = -1; y < Plan.High - 1; y++)
                        for (int z = z0; z <= z1; z++)
                        for (int x = x0; x <= x1; x++)
                        {
                            int at = Plan.At(x - c.X, y, z - c.Z);
                            if (plan.Blocks[at] != Plan.Leave) Do(c, new PlanStep(x - c.X, y, z - c.Z, (Block)plan.Blocks[at], plan.Looks[at]));
                        }
                    }
                    if (house.Target == 0 || town.State != TownState.Living) continue;
                    PlanStep[] steps = land.StepsOf(town, house, house.Level, house.Target);
                    for (int i = 0; i < Math.Min(house.Placed, steps.Length); i++)
                    {
                        int x = c.X + steps[i].X, z = c.Z + steps[i].Z;
                        if (x >= x0 && x <= x1 && z >= z0 && z <= z1) Do(c, steps[i]);
                    }
                }
            }
            // Nothing of the player's is in it, so it need not be kept: it can be made again.
            if (!changed) world.Forget(cx, cz);
        }

        /// <summary>Where smoke rises from the roofs of a town.</summary>
        public void Smokes(Town town, List<Cell> into)
        {
            into.Clear();
            if (town.State == TownState.Left) return;
            foreach (House house in town.Houses)
            {
                if (house.Level == 0 || house.Target > 0) continue;
                Cell plot = town.Site.Plot(house.Slot);
                foreach (Cell c in land.PlanOf(town, house, house.Level).Smokes)
                    if (world.Get(plot + c.Down) != Block.Air) into.Add(plot + c);
            }
        }

        // ---- The player and they

        /// <summary>How much of a good the player could give.</summary>
        public int Offer(Town town, Run run, Good good)
        {
            int count = 0;
            foreach (Block item in Givable)
                if (Peoples.GoodOf(town.Race, item) == good) count += run.Count(item);
            return count;
        }

        static readonly Block[] Givable =
        {
            Block.Coal, Block.Berries, Block.Mushroom, Block.Meat, Block.Stew, Block.Timber, Block.Birch, Block.Spruce, Block.Cherry, Block.Charwood, Block.Stalk,
            Block.Rubble, Block.Stone, Block.Slate, Block.Basalt, Block.Sandstone, Block.Clay, Block.PaleClay, Block.Iron, Block.CopperOre, Block.GoldOre,
            Block.Maple, Block.Acacia, Block.Palm, Block.Redwood, Block.Bamboo, Block.Granite, Block.Marble, Block.RedSandstone, Block.SilverOre
        };

        public const int GiveAtOnce = 16;

        /// <summary>Gives up to <see cref="GiveAtOnce"/> of a good. Returns how many were taken.</summary>
        public int Give(Town town, Run run, Good good)
        {
            int given = 0;
            foreach (Block item in Givable)
            {
                if (Peoples.GoodOf(town.Race, item) != good) continue;
                int some = Math.Min(run.Count(item), GiveAtOnce - given);
                // Nothing is wasted at home.
                if (town.Own) some = Math.Min(some, town.StoreRoom - town.Stock(good) - given);
                if (some <= 0) continue;
                run.Give(item, -some);
                given += some;
            }
            if (given == 0) return 0;
            town.Add(good, given * (good == Good.Food && !town.Own ? 2 : 1));
            // Help in need is worth twice as much.
            bool need = good == Good.Food ? town.Hungry : town.Lacks == good;
            town.Goodwill += given * (good == Good.Metal ? 0.5f : 0.2f) * (need ? 2f : 1f);
            return given;
        }

        /// <summary>How much goodwill the next present takes.</summary>
        public static float GiftAt(int number) => 8f * (number + 1) * (1f + 0.35f * number);

        public bool HasGift(Town town) => !town.Own && town.State == TownState.Living && town.Goodwill >= GiftAt(town.Gifts);

        /// <summary>What a grateful town gives: things of its own land.</summary>
        public (Block item, int count) Gift(Town town)
        {
            int more = 1 + town.Gifts / 2;
            switch (town.Race)
            {
                case Race.Elf: return town.Gifts % 2 == 0 ? (Block.Berries, 8 + 4 * more) : (Block.Crystal, 2 + 2 * more);
                case Race.Dwarf: return town.Gifts % 2 == 0 ? (Block.Iron, 5 + 3 * more) : (Block.Crystal, 3 + 2 * more);
                case Race.Orc: return town.Gifts % 2 == 0 ? (Block.Meat, 5 + 2 * more) : (Block.Hide, 4 + 2 * more);
                case Race.Machine: return town.Gifts % 2 == 0 ? (Block.CopperOre, 6 + 3 * more) : (Block.Coal, 12 + 4 * more);
                default: return town.Gifts % 2 == 0 ? (Block.Stew, 4 + 2 * more) : (Block.Iron, 4 + 2 * more);
            }
        }

        public bool TakeGift(Town town, Run run)
        {
            if (!HasGift(town)) return false;
            var (item, count) = Gift(town);
            run.Give(item, count);
            town.Gifts++;
            return true;
        }

        // ---- Saving

        internal byte[] ToBytes()
        {
            var content = new MemoryStream();
            using var to = new BinaryWriter(content);
            to.Write(Now);
            to.Write(land.Used.Count);
            foreach (var (x, z) in land.Used)
            {
                to.Write(x);
                to.Write(z);
            }
            to.Write(all.Count - (Own != null ? 1 : 0));
            foreach (Town town in all)
                if (!town.Own) town.Write(to);
            var seen = new Dictionary<(int x, int z), float>(dates);
            foreach (var (x, z) in world.Loaded)
                if (world.IsChanged(x, z) && Touches(x, z)) seen[(x, z)] = Now;
            to.Write(seen.Count);
            foreach (var pair in seen)
            {
                to.Write(pair.Key.x);
                to.Write(pair.Key.z);
                to.Write(pair.Value);
            }
            WriteOwn(to);
            to.Flush();
            return content.ToArray();
        }

        /// <summary>Has to be read before any land is made.</summary>
        internal void Read(byte[] bytes)
        {
            using var from = new BinaryReader(new MemoryStream(bytes));
            Now = from.ReadSingle();
            // What the land must know first.
            int used = from.ReadInt32();
            if (used < 0 || used > bytes.Length) throw new InvalidDataException("Bad towns.");
            for (int i = 0; i < used; i++) land.Used.Add((from.ReadInt32(), from.ReadInt32()));
            int count = from.ReadInt32();
            if (count < 0 || count > bytes.Length) throw new InvalidDataException("Bad towns.");
            for (int i = 0; i < count; i++)
                if (Town.Read(from, land) is Town town) Wake(town);
            int seen = from.ReadInt32();
            if (seen < 0 || seen > bytes.Length) throw new InvalidDataException("Bad towns.");
            for (int i = 0; i < seen; i++) dates[(from.ReadInt32(), from.ReadInt32())] = from.ReadSingle();
            // Before there were towns of the player it ended here.
            if (from.BaseStream.Position < from.BaseStream.Length) ReadOwn(from);
        }
    }
}
