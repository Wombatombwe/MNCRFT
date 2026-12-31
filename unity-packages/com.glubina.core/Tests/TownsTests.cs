using System;
using System.Collections.Generic;
using System.Linq;
using Glubina.Core;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class TownsTests
    {
        static IEnumerable<Town> Around(Land land, int squares)
        {
            int cx = Land.Floor(land.Camp.X, Land.TownStep), cz = Land.Floor(land.Camp.Z, Land.TownStep);
            for (int z = cz - squares; z <= cz + squares; z++)
            for (int x = cx - squares; x <= cx + squares; x++)
                if (land.SiteIn(x, z) is TownSite site && land.TownIn(site) is Town town) yield return town;
        }

        static float Away(Land land, Town town) => Generator.Between(new Cell(town.Site.Cell.X, 0, town.Site.Cell.Z), new Cell(land.Camp.X, 0, land.Camp.Z));

        [Test, Explicit]
        public void Tell()
        {
            foreach (int seed in new[] { 7, 11, 42 })
            {
                var land = new Land(seed);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                List<Town> all = Around(land, 9).ToList();
                TestContext.Out.WriteLine($"seed {seed}: {all.Count} towns, {watch.ElapsedMilliseconds} ms, sites {land.KnownSites.Count()}");
                foreach (var race in all.GroupBy(t => t.Race)) TestContext.Out.WriteLine($"  {race.Key} {race.Count()}, nearest {race.Min(t => Away(land, t)):0}");
                foreach (Town t in all.OrderBy(t => Away(land, t)).Take(6))
                    TestContext.Out.WriteLine($"  {Away(land, t):0} {t.Race} {t.Site.Biome} plots {t.Site.Order.Length} people {t.People}/{t.Room} level {t.Level} wealth {t.Wealth:0.00} houses {string.Join(" ", t.Houses.Select(h => h.Kind + "" + h.Level + (h.Target > 0 ? "+" : "")))}");
            }
            foreach (Race race in Enum.GetValues(typeof(Race)))
            {
                var land = new Land(7);
                var town = new Town(Around(land, 9).First(t => t.Race == race).Site, race, 1234);
                for (int day = 0; day <= 200; day++)
                {
                    if (day % 10 == 0) TestContext.Out.WriteLine($"{race} day {day}: people {town.People}/{town.Room} houses {town.Houses.Count} level {town.Level} sum {town.Houses.Sum(h => h.Level)} food {town.Stock(Good.Food)} wood {town.Stock(Good.Wood)} stone {town.Stock(Good.Stone)} metal {town.Stock(Good.Metal)} tools {town.Stock(Good.Tools)} lacks {town.Lacks} trouble {town.Trouble:0.0} wealth {town.Wealth:0.00}");
                    bool gone = false;
                    for (int i = 0; i < 96; i++)
                    {
                        Town.News n = town.Live(day, null);
                        if (n == Town.News.MustGo) gone = true;
                        else if (n != Town.News.None && n != Town.News.Built) TestContext.Out.WriteLine($"   {n} on {day}");
                    }
                    if (gone) { TestContext.Out.WriteLine($"   must go on {day}"); break; }
                }
            }
        }

        static readonly Race[] Races = (Race[])Enum.GetValues(typeof(Race));

        /// <summary>A world with a town of a race that has so many houses, and all of its land there.</summary>
        static (World world, Town town) Some(Race race, int houses = 8, Func<Town, bool> wish = null)
        {
            for (int seed = 7; seed < 20; seed++)
            {
                var land = new Land(seed);
                Town town = Around(land, 9).FirstOrDefault(t => t.Race == race && t.Houses.Count >= houses && (wish == null || wish(t)));
                if (town == null) continue;
                var world = new World(land);
                world.Ensure(town.Site.Cell, 5);
                world.Towns.Notice();
                return (world, town);
            }
            Assert.Fail($"No {race} anywhere.");
            return default;
        }

        static void Pass(World world, Body player, float seconds, float step = 0.5f)
        {
            for (float t = 0f; t < seconds; t += step) world.Towns.Tick(step, player, null);
        }

        static void SameAsPlan(World world, Town town, House house)
        {
            Plan plan = world.Land.PlanOf(town, house, house.Level);
            Cell c = town.Site.Plot(house.Slot);
            int wrong = 0, count = 0;
            for (int y = 0; y < Plan.High - 1; y++)
            for (int z = -Plan.Half; z <= Plan.Half; z++)
            for (int x = -Plan.Half; x <= Plan.Half; x++)
            {
                var wanted = (Block)plan.Blocks[Plan.At(x, y, z)];
                Block there = world.Get(c + new Cell(x, y, z));
                if (wanted != Block.Air) count++;
                // Grass may bring forth a bush, and a tree from beyond the fence a leaf.
                if (wanted != there && wanted != Block.Air) wrong++;
            }
            Assert.That(count, Is.GreaterThan(150), house.Kind.ToString());
            Assert.That(wrong, Is.Zero, $"{town.Race} {house.Kind} {house.Level}");
        }

        [Test]
        public void EveryPeopleLivesInItsOwnLand([Values(3, 7, 11)] int seed)
        {
            var land = new Land(seed);
            List<Town> all = Around(land, 9).ToList();
            Assert.That(all.Select(t => t.Race).Distinct().Count(), Is.EqualTo(5));
            Assert.That(all.Min(t => Away(land, t)), Is.InRange(100f, 1300f), "The first one is a walk away, and not before the door.");
            var again = new Land(seed);
            foreach (Town town in all)
            {
                Assert.That(Peoples.Likes(town.Race, land.BiomeAt(town.Site.Cell.X, town.Site.Cell.Z)), $"{town.Race} in {town.Site.Biome}");
                Assert.That(town.Houses[0].Kind, Is.EqualTo(HouseKind.Hall));
                Assert.That(town.Houses.Select(h => h.Slot).Distinct().Count(), Is.EqualTo(town.Houses.Count));
                Town same = again.TownIn(again.SiteIn(town.Site.GridX, town.Site.GridZ));
                Assert.That((same.Race, same.People, same.Number, same.Houses.Count), Is.EqualTo((town.Race, town.People, town.Number, town.Houses.Count)));
                Ruin ruin = land.NearestRuin(town.Site.Cell, r => r.Storey == 4, 2);
                if (ruin != null) Assert.That(town.Site.Near(ruin.Cell.X, ruin.Cell.Z), Is.False, "no ruin among the houses");
            }
        }

        [Test]
        public void AStretchOfLandHasNoneToTwo([Values(3, 7, 11, 42)] int seed)
        {
            var land = new Land(seed);
            List<Town> all = Around(land, 10).ToList();
            // 21 squares of 300 m each way: about one town in a square kilometre.
            Assert.That(all.Count, Is.InRange(20, 60));
            var full = all.GroupBy(t => land.PatchOf(t.Site).First).ToList();
            Assert.That(full.Max(g => g.Count()), Is.LessThanOrEqualTo(Patch.MostTowns));
            int empty = land.KnownSites.Select(s => land.PatchOf(s)).Where(p => p != null).Select(p => p.First).Distinct().Count() - full.Count;
            Assert.That(empty, Is.GreaterThan(full.Count), "Most stretches have none.");
            foreach (Town a in all)
            foreach (Town b in all)
                if (land.PatchOf(a.Site).First != land.PatchOf(b.Site).First) Assert.That(TownsAway(a, b), Is.GreaterThanOrEqualTo(Land.TownsApart));
            // The same whichever is asked for first.
            var again = new Land(seed);
            foreach (TownSite site in land.KnownSites.Reverse().ToList())
                Assert.That(again.TownIn(again.SiteIn(site.GridX, site.GridZ)) != null, Is.EqualTo(land.TownIn(site) != null));
        }

        static float TownsAway(Town a, Town b) => Generator.Between(new Cell(a.Site.Cell.X, 0, a.Site.Cell.Z), new Cell(b.Site.Cell.X, 0, b.Site.Cell.Z));

        [Test]
        public void TheLandNeverFillsUpWithTowns()
        {
            var land = new Land(7);
            var world = new World(land);
            world.Ensure(land.Camp, 2);
            Around(land, 6).ToList();
            var player = new Body(world, land.Camp);
            for (int i = 0; i < 60; i++) Pass(world, player, 240f, 2f);
            var living = world.Towns.All.Where(t => t.State != TownState.Left).ToList();
            TestContext.Out.WriteLine($"{living.Count} living, {world.Towns.All.Count} in all after 60 days");
            Assert.That(living.GroupBy(t => land.PatchOf(t.Site).First).Max(g => g.Count()), Is.LessThanOrEqualTo(Patch.MostTowns));
            Assert.That(living.Count, Is.LessThan(40));
        }

        [Test]
        public void TheirHousesStandAsPlannedAndCanBeReached([ValueSource(nameof(Races))] Race race)
        {
            var (world, town) = Some(race);
            var way = new Queue<Cell>();
            foreach (House house in town.Houses)
            {
                if (house.Level > 0 && house.Target == 0) SameAsPlan(world, town, house);
                Assert.That(world.Towns.FindWay(town.Site.Gate(town.Houses[0].Slot), town.Site.Gate(house.Slot), way), $"the road to {house.Kind} on {house.Slot}");
                if (house.Level == 0) continue;
                Cell door = world.Towns.Before(town, house);
                Assert.That(world.Towns.FindWay(town.Site.Gate(house.Slot), door, way), $"to the door of {house.Kind} {house.Level}");
            }
        }

        [Test]
        public void EveryHouseGrowsWithItsLevelAndHasItsOwnLook()
        {
            var land = new Land(7);
            var looks = new HashSet<string>();
            foreach (Race race in Races)
            {
                Town town = Around(land, 9).First(t => t.Race == race);
                foreach (HouseKind kind in Enum.GetValues(typeof(HouseKind)))
                {
                    int before = 0;
                    for (int level = 1; level <= Peoples.HighestLevel; level++)
                    {
                        Plan plan = land.PlanOf(town, new House(TownSite.Middle, kind), level);
                        int blocks = plan.Blocks.Count(b => b != 0 && b != Plan.Leave);
                        Assert.That(blocks, Is.GreaterThan(before), $"{race} {kind} {level}");
                        before = blocks;
                        Assert.That(looks.Add(Convert.ToBase64String(plan.Blocks)), $"{race} {kind} {level}");
                        Assert.That(plan.Blocks.Any(b => b == (byte)Block.Chest || b == (byte)Block.Crate || b == (byte)Block.Site), Is.False, "nothing to rob");
                    }
                }
            }
        }

        /// <summary>A half block before a door lifts one against the lintel, so nothing at all may stand there.</summary>
        [Test]
        public void NothingStandsBeforeADoor()
        {
            var land = new Land(7);
            int doors = 0;
            foreach (Race race in Races)
            foreach (HouseKind kind in Enum.GetValues(typeof(HouseKind)))
            for (int level = 1; level <= Peoples.HighestLevel; level++)
            for (int way = 0; way < 4; way++)
            {
                Plan plan = land.DrawPlan(kind, race, level, 0, way);
                Block Get(int x, int y, int z) => plan.Blocks[Plan.At(x, y, z)] is byte b && b == Plan.Leave ? Block.Air : (Block)b;
                bool Free(int x, int y, int z) => !Blocks.IsSolid(Get(x, y, z)) && !Blocks.IsSolid(Get(x, y + 1, z));
                for (int y = 0; y < Plan.High - 3; y++)
                for (int z = 1 - Plan.Half; z < Plan.Half; z++)
                for (int x = 1 - Plan.Half; x < Plan.Half; x++)
                {
                    if (Get(x, y, z) != Block.Door) continue;
                    doors++;
                    Assert.That(Free(x - 1, y, z) && Free(x + 1, y, z) || Free(x, y, z - 1) && Free(x, y, z + 1), $"{race} {kind} {level}, way {way}: the door at {x}, {y}, {z}");
                }
            }
            Assert.That(doors, Is.GreaterThan(100));
        }

        [Test]
        public void BuildersSetBlockAfterBlock([ValueSource(nameof(Races))] Race race)
        {
            var (world, town) = Some(race, 5);
            var player = new Body(world, town.Site.Cell);
            Pass(world, player, 60f);
            for (int i = 0; i < 20 && town.Work == null; i++) Pass(world, player, 60f);
            House house = town.Work;
            Assert.That(house, Is.Not.Null);
            int target = house.Target, before = house.Placed;
            Pass(world, player, 15f);
            Assert.That(house.Placed, Is.GreaterThan(before));
            for (int i = 0; i < 60 && house.Level != target; i++) Pass(world, player, 15f);
            Assert.That(house.Level, Is.EqualTo(target));
            SameAsPlan(world, town, house);
        }

        [Test]
        public void WhatWasBuiltWhileNobodyLookedIsThereAfterwards()
        {
            var (world, town) = Some(Race.Human, 5);
            var player = new Body(world, town.Site.Cell);
            for (int i = 0; i < 20 && (town.Work == null || town.Work.Placed < 60); i++) Pass(world, player, 20f);
            House house = town.Work;
            int target = house.Target;
            Column[] here = world.Columns.ToArray();
            foreach (Column column in here) world.Detach(column);
            for (int i = 0; i < 60 && house.Level != target; i++) Pass(world, player, 60f);
            Pass(world, player, 300f);
            world.Ensure(town.Site.Cell, 5);
            foreach (House each in town.Houses)
                if (each.Target == 0) SameAsPlan(world, town, each);
        }

        [Test]
        public void WhatThePlayerTookFromAHouseStaysAway()
        {
            var (world, town) = Some(Race.Human);
            House house = town.Houses[1];
            Cell c = town.Site.Plot(house.Slot);
            Cell wall = default;
            for (int x = -7; x <= 7 && wall.Equals(default(Cell)); x++)
            for (int z = -7; z <= 7; z++)
                if (world.Get(c + new Cell(x, 1, z)) == Block.Plaster) wall = c + new Cell(x, 1, z);
            world.Set(wall, Block.Air);
            foreach (Column column in world.Columns.ToArray()) world.Detach(column);
            world.Ensure(town.Site.Cell, 5);
            Assert.That(world.Get(wall), Is.EqualTo(Block.Air));
        }

        [Test]
        public void TownsLiveLongAndGrow([ValueSource(nameof(Races))] Race race)
        {
            var land = new Land(7);
            TownSite site = Around(land, 9).First(t => t.Race == race).Site;
            int great = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var town = new Town(site, race, seed * 977);
                int most = 0, days = 0;
                for (; days < 300; days++)
                {
                    bool gone = false;
                    for (int i = 0; i < 96; i++) gone |= town.Live(days, null) == Town.News.MustGo;
                    most = Math.Max(most, town.People);
                    if (gone) break;
                }
                if (most >= 20) great++;
                Assert.That(days, Is.InRange(12, 299), "No place feeds a town for ever.");
            }
            Assert.That(great, Is.GreaterThan(14));
        }

        [Test]
        public void TheyMoveAwayWhenAPlaceNoLongerFeedsThem()
        {
            var (world, town) = Some(Race.Elf);
            var player = new Body(world, town.Site.Cell);
            Pass(world, player, 2f);
            Around(world.Land, 6).ToList();
            int people = town.People;
            town.Suffer(20f);
            var heard = new List<(TownNews what, Town town, Town other)>();
            for (int i = 0; i < 400 && town.State != TownState.Left; i++)
            {
                world.Towns.Tick(0.5f, player, null);
                heard.AddRange(world.Towns.News);
                if (town.State == TownState.Leaving && i % 40 == 0) Assert.That(world.Towns.Folk.Count, Is.LessThanOrEqualTo(Towns.MostFolk));
            }
            Assert.That(town.State, Is.EqualTo(TownState.Left));
            Assert.That(heard.Any(n => n.what == TownNews.Leaves && n.town == town));
            Town next = heard.Single(n => n.what == TownNews.Moved).other;
            Assert.That((next.Race, next.People), Is.EqualTo((town.Race, people)).Or.EqualTo((town.Race, people + 1)));
            Assert.That(Generator.Between(next.Site.Cell, town.Site.Cell), Is.GreaterThan(200f));
            for (int i = 0; i < 10; i++) Pass(world, player, 240f, 1f);
            Assert.That(next.Houses.Count, Is.GreaterThan(1), "And there they build again.");
            world.Ensure(next.Site.Cell, 5);
            SameAsPlan(world, next, next.Houses[0]);
            // What they have left falls to pieces, once the land is made again.
            Cell c = town.Site.Plot(town.Houses[1].Slot);
            int Standing()
            {
                int count = 0;
                for (int y = 0; y < 14; y++)
                for (int z = -7; z <= 7; z++)
                for (int x = -7; x <= 7; x++)
                    if (world.Get(c + new Cell(x, y, z)) != Block.Air) count++;
                return count;
            }
            int whole = Standing();
            foreach (Column column in world.Columns.ToArray())
            {
                column.Changed = false;
                world.Detach(column);
            }
            world.Ensure(town.Site.Cell, 5);
            Assert.That(Standing(), Is.InRange(whole / 4, whole * 9 / 10));
        }

        [Test]
        public void GreatTownsFoundNewOnes()
        {
            var land = new Land(7);
            var world = new World(land);
            world.Ensure(land.Camp, 2);
            Around(land, 6).ToList();
            var player = new Body(world, land.Camp);
            int before = -1, founded = 0;
            for (int i = 0; i < 60 && founded == 0; i++)
            {
                Pass(world, player, 240f, 2f);
                if (before < 0) before = world.Towns.All.Count;
                founded = world.Towns.All.Count - before;
            }
            Assert.That(founded, Is.GreaterThan(0));
        }

        [Test]
        public void ASaveKeepsTheTownsWithHalfAHouse()
        {
            var (world, town) = Some(Race.Dwarf, 5);
            world.Ensure(world.Hearth, 2);
            var run = new Run(world);
            var siege = new Siege(run);
            var player = new Body(world, town.Site.Cell);
            for (int i = 0; i < 20 && (town.Work == null || town.Work.Placed < 60); i++) Pass(world, player, 20f);
            town.Goodwill = 12f;
            var save = Save.FromBytes(new Save { Run = run, Siege = siege, Body = player }.ToBytes());
            World back = save.Run.World;
            Town same = back.Towns.At(town.Site.Cell);
            Assert.That(same, Is.Not.Null);
            Assert.That((same.Race, same.People, same.Goodwill, same.Number, same.Houses.Count, same.Work.Placed), Is.EqualTo((town.Race, town.People, 12f, town.Number, town.Houses.Count, town.Work.Placed)));
            Assert.That(back.Towns.All.Count, Is.EqualTo(world.Towns.All.Count));
            Assert.That(back.Towns.Now, Is.EqualTo(world.Towns.Now));
            Cell c = town.Site.Plot(town.Work.Slot);
            for (int y = -1; y < 18; y++)
            for (int z = -7; z <= 7; z++)
            for (int x = -7; x <= 7; x++) Assert.That(back.Get(c + new Cell(x, y, z)), Is.EqualTo(world.Get(c + new Cell(x, y, z))));
        }

        [Test]
        public void ThePlayerCanHelpAndIsThanked([ValueSource(nameof(Races))] Race race)
        {
            var (world, town) = Some(race, 1);
            world.Ensure(world.Hearth, 2);
            var run = new Run(world);
            Assert.That(world.Towns.Give(town, run, Good.Wood), Is.Zero);
            run.Give(Block.Timber, 90);
            int wood = town.Stock(Good.Wood), had = run.Count(Block.Timber);
            Assert.That(world.Towns.Give(town, run, Good.Wood), Is.EqualTo(Towns.GiveAtOnce));
            Assert.That(run.Count(Block.Timber), Is.EqualTo(had - Towns.GiveAtOnce));
            Assert.That(town.Stock(Good.Wood), Is.GreaterThanOrEqualTo(wood));
            town.Goodwill = Towns.GiftAt(0);
            Assert.That(world.Towns.HasGift(town));
            var (item, count) = world.Towns.Gift(town);
            int before = run.Count(item);
            Assert.That(world.Towns.TakeGift(town, run));
            Assert.That(run.Count(item), Is.EqualTo(before + count));
            Assert.That(world.Towns.HasGift(town), Is.False);
            // Machines eat no berries, and nobody else eats coal.
            int food = world.Towns.Offer(town, run, Good.Food);
            run.Give(Block.Coal, 5);
            Assert.That(world.Towns.Offer(town, run, Good.Food), Is.EqualTo(food + (race == Race.Machine ? 5 : 0)));
        }

        [Test]
        public void PeopleWalkAboutAndWork([ValueSource(nameof(Races))] Race race)
        {
            var (world, town) = Some(race);
            var player = new Body(world, town.Site.Cell);
            Pass(world, player, 1f);
            var from = world.Towns.Folk.ToDictionary(d => d, d => (d.X, d.Z));
            Assert.That(from.Count, Is.EqualTo(Math.Min(Towns.MostFolk, town.People)));
            var moved = new HashSet<Dweller>();
            var worked = new HashSet<Dweller>();
            for (float t = 0f; t < 90f; t += 0.05f)
            {
                world.Towns.Tick(0.05f, player, null);
                foreach (Dweller d in world.Towns.Folk)
                {
                    if (from.TryGetValue(d, out var at) && Math.Abs(at.X - d.X) + Math.Abs(at.Z - d.Z) > 5f) moved.Add(d);
                    if (d.Working && d.Speed == 0f) worked.Add(d);
                    Assert.That(town.Site.Near((int)d.X, (int)d.Z), "in the town");
                }
            }
            Assert.That(moved.Count, Is.GreaterThan(from.Count * 2 / 3));
            Assert.That(worked.Count, Is.GreaterThan(from.Count / 3));
        }
    }
}
