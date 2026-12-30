using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    /// <summary>The settlement of the player.</summary>
    public sealed class OwnTownTests
    {
        static readonly Race[] Races = (Race[])Enum.GetValues(typeof(Race));

        static (World world, Run run) Fresh(int seed = 7)
        {
            var world = new World(new Land(seed));
            world.Ensure(world.Land.Camp, 6);
            world.Towns.Notice();
            var run = new Run(world);
            run.Give(Block.Timber, 200);
            run.Give(Block.Stone, 200);
            run.Give(Block.Berries, 60);
            run.Give(Block.Coal, 60);
            return (world, run);
        }

        /// <summary>The place nearest to a cell where a house can stand.</summary>
        static Cell Spot(World world, Cell near, int from = 0)
        {
            for (int far = from; far < 60; far += 2)
            for (int k = 0; k < 24; k++)
            {
                int x = near.X + (int)(Math.Cos(k * Math.PI / 12) * far), z = near.Z + (int)(Math.Sin(k * Math.PI / 12) * far);
                if (world.Towns.Look(x, z, out Cell plot) == Obstacle.None) return plot;
            }
            Assert.Fail("No room for a house.");
            return default;
        }

        static (World world, Run run, Town town) Founded(Race race = Race.Human, int seed = 7)
        {
            var (world, run) = Fresh(seed);
            foreach (Town other in world.Towns.All) other.Met = true;
            if (!world.Towns.WouldCome(race)) Meet(world, race);
            Town town = world.Towns.Found(run, race, Spot(world, world.Land.Camp, 14), 1);
            Assert.That(town, Is.Not.Null);
            return (world, run, town);
        }

        static void Meet(World world, Race race)
        {
            for (int z = -10; z <= 10; z++)
            for (int x = -10; x <= 10; x++)
                if (world.Land.SiteIn(x, z) is TownSite site && world.Land.TownIn(site) is Town town && town.Race == race) town.Met = true;
            world.Towns.Notice();
        }

        static void Pass(World world, Body player, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.5f) world.Towns.Tick(0.5f, player, null);
        }

        /// <summary>Whether water lies between a house and the hall: there the player has to build a bridge.</summary>
        static bool River(World world, Town town, House house)
        {
            Cell a = town.Site.Plot(house.Slot), b = town.Site.Cell;
            for (int i = 0; i <= 50; i++)
            {
                int x = a.X + (b.X - a.X) * i / 50, z = a.Z + (b.Z - a.Z) * i / 50, top = world.ColumnAt(x >> 4, z >> 4).Top(x & 15, z & 15);
                if (world.Water(new Cell(x, top, z)) > 0) return true;
            }
            return false;
        }

        /// <summary>The ground of a town seen from above, for when something is wrong.</summary>
        static string Map(World world, Town town)
        {
            var text = new System.Text.StringBuilder();
            Cell c = town.Site.Cell;
            foreach (House house in town.Houses) text.AppendLine($"{house.Kind} at {town.Site.Plot(house.Slot)}, gate {town.Site.Gate(house.Slot)}");
            for (int z = c.Z - 40; z <= c.Z + 40; z++)
            {
                for (int x = c.X - 40; x <= c.X + 40; x++)
                {
                    int top = world.ColumnAt(x >> 4, z >> 4)?.Top(x & 15, z & 15) ?? 0;
                    bool gate = town.Houses.Any(h => town.Site.Gate(h.Slot).X == x && town.Site.Gate(h.Slot).Z == z);
                    text.Append(gate ? '@' : world.Water(new Cell(x, top, z)) > 0 ? '~' : (char)('a' + Math.Max(0, Math.Min(25, top - c.Y + 12))));
                }
                text.AppendLine();
            }
            return text.ToString();
        }

        static void Fill(Town town)
        {
            for (int i = 0; i < 4; i++) town.Add((Good)i, 1000f);
        }

        static void Standing(World world, House house) => Assert.That(world.Towns.Missing(house), Is.Zero, $"{house.Kind} {house.Level}");

        [Test]
        public void SettlersComeForADowryAndBuildTheirHall([ValueSource(nameof(Races))] Race race)
        {
            var (world, run) = Fresh();
            if (race != Race.Human && !world.Towns.WouldCome(race))
            {
                Assert.That(world.Towns.CanFound(run, race), Is.False, "nobody has met them");
                Meet(world, race);
            }
            Cell plot = Spot(world, world.Land.Camp, 14);
            int wood = run.Count(Block.Timber);
            Town town = world.Towns.Found(run, race, plot, 2);
            Assert.That(town, Is.Not.Null);
            Assert.That(run.Count(Block.Timber), Is.EqualTo(wood - 24));
            Assert.That(world.Towns.Found(run, race, plot, 2), Is.Null, "one is enough");
            for (int z = -7; z <= 7; z++)
            for (int x = -7; x <= 7; x++)
            {
                Assert.That(world.IsSolid(plot + new Cell(x, -1, z)));
                Assert.That(world.IsSolid(plot + new Cell(x, 0, z)), Is.False);
            }
            var player = new Body(world, world.Land.Camp);
            for (int i = 0; i < 60 && town.Level == 1 && town.Houses[0].Level == 0; i++) Pass(world, player, 10f);
            Assert.That(town.Houses[0].Level, Is.EqualTo(1));
            Standing(world, town.Houses[0]);
            Assert.That(world.Towns.Folk.Count, Is.EqualTo(5));
            Assert.That(world.Towns.HasGift(town), Is.False);
        }

        [Test]
        public void OnlyWhatIsOrderedIsBuiltAndPaid()
        {
            var (world, run, town) = Founded();
            var player = new Body(world, world.Land.Camp);
            Pass(world, player, 400f);
            Assert.That(town.Houses.Count, Is.EqualTo(1), "nobody builds unasked");
            Cell at = Spot(world, town.Site.Cell, 17);
            House farm = world.Towns.Order(HouseKind.Farm, at, 0);
            Assert.That(farm, Is.Not.Null);
            Assert.That(world.Towns.Order(HouseKind.Farm, at, 0), Is.Null, "the place is taken");
            Assert.That(world.Towns.Look(at.X, at.Z, out _), Is.EqualTo(Obstacle.House));
            town.Add(Good.Wood, -1000f);
            Pass(world, player, 5f);
            Assert.That(farm.Target, Is.Zero);
            Assert.That(town.Lacks, Is.EqualTo(Good.Wood));
            Fill(town);
            int before = town.Stock(Good.Wood);
            Pass(world, player, 5f);
            Assert.That(farm.Target, Is.EqualTo(1));
            Assert.That(town.Stock(Good.Wood), Is.LessThan(before));
            Pass(world, player, 400f);
            Assert.That(farm.Level, Is.EqualTo(1));
            Standing(world, farm);
            Assert.That(town.Workers(HouseKind.Farm), Is.GreaterThan(0));
            if (!world.Towns.CanWalk(farm, town.Houses[0])) Assert.Fail("one cannot walk to it\n" + Map(world, town));
            // The hall first, then all the others.
            Assert.That(town.Grow(farm), Is.False);
            Fill(town);
            Assert.That(town.Grow(town.Houses[0]));
            Pass(world, player, 800f);
            Assert.That(town.Level, Is.EqualTo(2));
            Standing(world, town.Houses[0]);
            Fill(town);
            Assert.That(town.Grow(farm));
            Pass(world, player, 600f);
            Assert.That(farm.Level, Is.EqualTo(2));
            Standing(world, farm);
        }

        [Test]
        public void PlacesThatAreNoGoodAreRefused()
        {
            var (world, run, town) = Founded();
            Cell c = town.Site.Cell;
            Assert.That(world.Towns.Look(c.X + 5, c.Z, out _), Is.EqualTo(Obstacle.House));
            Assert.That(world.Towns.Look(c.X + 75, c.Z, out _), Is.EqualTo(Obstacle.Far));
            Cell at = Spot(world, c, 17);
            world.Set(at + new Cell(3, 0, 2), Block.Chest);
            Assert.That(world.Towns.Look(at.X, at.Z, out _), Is.EqualTo(Obstacle.Thing));
            Assert.That(world.Get(world.Hearth), Is.EqualTo(Block.Hearth));
            Fill(town);
            var player = new Body(world, world.Land.Camp);
            for (int i = 0; i < 30 && town.Houses.Count < town.MostHouses; i++) world.Towns.Order(HouseKind.Home, Spot(world, c, 17), 0);
            Assert.That(town.Houses.Count, Is.EqualTo(town.MostHouses));
            Assert.That(world.Towns.Look(at.X, at.Z, out _), Is.EqualTo(Obstacle.Many));
            Assert.That(world.Get(world.Hearth), Is.EqualTo(Block.Hearth));
        }

        [Test]
        public void HousesAreMendedAndTakenDown()
        {
            var (world, run, town) = Founded();
            var player = new Body(world, world.Land.Camp);
            Fill(town);
            House home = world.Towns.Order(HouseKind.Home, Spot(world, town.Site.Cell, 17), 1);
            Pass(world, player, 900f);
            Assert.That(home.Level, Is.EqualTo(1));
            Assert.That(world.Towns.Mend(home), Is.EqualTo(Repair.Whole));
            Cell c = town.Site.Plot(home.Slot);
            for (int y = 0; y < 5; y++)
            for (int x = -7; x <= 7; x++)
            for (int z = -7; z < 0; z++) world.Set(c + new Cell(x, y, z), Block.Air);
            Assert.That(world.Towns.Missing(home), Is.GreaterThan(10));
            Fill(town);
            Assert.That(world.Towns.Mend(home), Is.EqualTo(Repair.Done));
            Standing(world, home);
            Cell mine = c + new Cell(-7, 12, -7);
            world.Set(mine, Block.Torch);
            int slot = home.Slot;
            town.Add(Good.Wood, -1000f);
            Assert.That(world.Towns.Remove(home));
            Assert.That(town.Stock(Good.Wood), Is.GreaterThan(0));
            Assert.That(world.Towns.Remove(town.Houses[0]), Is.False, "never the hall");
            int left = 0;
            for (int y = 0; y < 20; y++)
            for (int x = -7; x <= 7; x++)
            for (int z = -7; z <= 7; z++)
                if (world.Get(c + new Cell(x, y, z)) != Block.Air) left++;
            Assert.That(left, Is.EqualTo(1), "only the torch of the player");
            world.Set(mine, Block.Air);
            Assert.That(world.Towns.Look(c.X, c.Z, out Cell again), Is.EqualTo(Obstacle.None), $"{c} {again}");
            Assert.That(world.Towns.Order(HouseKind.Mine, c, 0).Slot, Is.EqualTo(slot));
        }

        [Test]
        public void WorkGoesOnWhileThePlayerIsAwayAndIsSeenAfterwards()
        {
            var (world, run, town) = Founded();
            var player = new Body(world, world.Land.Camp);
            Pass(world, player, 400f);
            Fill(town);
            House farm = world.Towns.Order(HouseKind.Farm, Spot(world, town.Site.Cell, 17), 3);
            Pass(world, player, 20f);
            foreach (Column column in world.Columns.ToArray()) world.Detach(column);
            Pass(world, player, 600f);
            Assert.That(farm.Level, Is.EqualTo(1));
            world.Ensure(town.Site.Cell, 6);
            Standing(world, farm);
            Standing(world, town.Houses[0]);
        }

        [Test]
        public void TheStoreGivesBackWhatIsPutIn()
        {
            var (world, run, town) = Founded();
            for (Good good = Good.Food; good <= Good.Metal; good++)
            {
                town.Add(good, -1000f);
                run.Give(Block.Iron, 40);
                Assert.That(world.Towns.Draw(run, good), Is.Zero);
                Block thing = Towns.ThingOf(town.Race, good);
                int all = world.Towns.Offer(town, run, good);
                Assert.That(world.Towns.Give(town, run, good), Is.EqualTo(16));
                Assert.That(town.Stock(good), Is.EqualTo(16), "nothing comes from nothing");
                Assert.That(world.Towns.Draw(run, good), Is.EqualTo(16));
                Assert.That(world.Towns.Offer(town, run, good), Is.EqualTo(all));
            }
            run.Give(Block.Timber, 500);
            for (int i = 0; i < 30; i++) world.Towns.Give(town, run, Good.Wood);
            int kept = run.Count(Block.Timber);
            Assert.That(town.Stock(Good.Wood), Is.EqualTo(town.StoreRoom));
            Assert.That(world.Towns.Give(town, run, Good.Wood), Is.Zero);
            Assert.That(run.Count(Block.Timber), Is.EqualTo(kept));
        }

        [Test]
        public void PeopleWorkWhereTheyAreWanted()
        {
            var (world, run, town) = Founded();
            var player = new Body(world, world.Land.Camp);
            foreach (HouseKind kind in new[] { HouseKind.Farm, HouseKind.Woodyard, HouseKind.Mine, HouseKind.Home })
            {
                Fill(town);
                world.Towns.Order(kind, Spot(world, town.Site.Cell, 17), 0);
                Pass(world, player, 600f);
            }
            Assert.That(town.People, Is.GreaterThan(5), "a home brings more people");
            Assert.That(town.Workers(HouseKind.Mine), Is.EqualTo(1));
            town.SetZeal(HouseKind.Mine, 0);
            Assert.That(town.Workers(HouseKind.Mine), Is.Zero);
            town.SetZeal(HouseKind.Mine, 2);
            Assert.That(town.Workers(HouseKind.Mine), Is.EqualTo(1));
            Assert.That(town.Jobs(HouseKind.Farm), Is.EqualTo(2));
        }

        [Test]
        public void ASaveKeepsTheTownOfThePlayer()
        {
            var (world, run, town) = Founded(Race.Dwarf);
            var player = new Body(world, world.Land.Camp);
            Fill(town);
            House farm = world.Towns.Order(HouseKind.Farm, Spot(world, town.Site.Cell, 17), 2);
            House mine = world.Towns.Order(HouseKind.Mine, Spot(world, town.Site.Cell, 17), 1);
            Pass(world, player, 200f);
            town.SetZeal(HouseKind.Farm, 2);
            Save save = Save.FromBytes(new Save { Run = run, Siege = new Siege(run), Body = player }.ToBytes());
            World back = save.Run.World;
            Town same = back.Towns.Own;
            Assert.That(same, Is.Not.Null);
            Assert.That(back.Towns.All.Count, Is.EqualTo(world.Towns.All.Count));
            Assert.That((same.Race, same.People, same.Number, same.Zeal(HouseKind.Farm), same.Stock(Good.Wood)), Is.EqualTo((town.Race, town.People, town.Number, 2, town.Stock(Good.Wood))));
            Assert.That(same.Houses.Select(h => (h.Kind, h.Level, h.Target, h.Ordered, h.Placed, same.Site.Plot(h.Slot))), Is.EqualTo(town.Houses.Select(h => (h.Kind, h.Level, h.Target, h.Ordered, h.Placed, town.Site.Plot(h.Slot)))));
            var body = new Body(back, back.Land.Camp);
            back.Ensure(same.Site.Cell, 6);
            Pass(back, body, 1500f);
            Assert.That(same.Houses.All(h => h.Level == 1));
            foreach (House house in same.Houses) Assert.That(back.Towns.Missing(house), Is.Zero);
        }

        [Test, Timeout(300000)]
        public void OneCanWalkFromEveryDoorToTheHall([Values(1, 5, 11, 23, 42, 77)] int seed)
        {
            var (world, run, town) = Founded(Race.Human, seed);
            var player = new Body(world, world.Land.Camp);
            var kinds = new[] { HouseKind.Home, HouseKind.Farm, HouseKind.Woodyard, HouseKind.Mine, HouseKind.Yard, HouseKind.Store, HouseKind.Barracks, HouseKind.Forge };
            for (int i = 0; i < kinds.Length; i++) world.Towns.Order(kinds[i], Spot(world, town.Site.Cell, 17), i & 3);
            for (int i = 0; i < 30 && town.Houses.Any(h => h.Level == 0); i++)
            {
                Fill(town);
                Pass(world, player, 240f);
            }
            Assert.That(town.Houses.Count, Is.EqualTo(9));
            string walled = string.Join(", ", town.Houses.Where(h => !world.Towns.CanWalk(h, town.Houses[0]) && !River(world, town, h)).Select(h => h.Kind));
            if (walled != "") Assert.Fail(walled + "\n" + Map(world, town));
        }

        [Test]
        public void SavesFromBeforeThereWasOneStillLoad()
        {
            var (world, _) = Fresh();
            byte[] now = world.Towns.ToBytes(), old = now.Take(now.Length - 1).ToArray();
            var back = new World(new Land(7));
            back.Towns.Read(old);
            Assert.That(back.Towns.All.Count, Is.EqualTo(world.Towns.All.Count));
            Assert.That(back.Towns.Own, Is.Null);
        }

        [Test]
        public void ItStaysWhateverComes()
        {
            var (world, run, town) = Founded(Race.Machine);
            var player = new Body(world, world.Land.Camp);
            for (int day = 0; day < 60; day++)
            for (int i = 0; i < 120; i++) world.Towns.Tick(2f, player, null);
            Assert.That(town.State, Is.EqualTo(TownState.Living));
            Assert.That(town.People, Is.GreaterThanOrEqualTo(3));
            Assert.That(world.Towns.All.Count, Is.LessThan(180), "towns do not multiply without end");
        }
    }
}
