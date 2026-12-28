using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class SurvivalTests
    {
        const float Tick = 0.05f;

        static (Run run, Siege siege, Body body) Land(int seed = 4, int width = 128)
        {
            World world = Generator.Create(seed, width);
            var run = new Run(world);
            return (run, new Siege(run), new Body(world, Generator.SpawnCell(world)));
        }

        /// <summary>A small room in the rock with the player in it.</summary>
        static Cell Room(Run run, Body body, int x, int z, int down)
        {
            World world = run.World;
            var c = new Cell(x, Generator.Ground(world) - down, z);
            for (int dy = -1; dy <= 2; dy++)
            for (int dz = -2; dz <= 2; dz++)
            for (int dx = -2; dx <= 2; dx++)
                world.Set(c + new Cell(dx, dy, dz), dy < 0 || dy > 1 || Math.Abs(dx) == 2 || Math.Abs(dz) == 2 ? Block.Stone : Block.Air);
            body.MoveTo(c);
            return c;
        }

        static void Pass(Siege siege, Body body, float seconds, Action each = null)
        {
            for (float t = 0f; t < seconds; t += Tick)
            {
                siege.Tick(Tick, body);
                each?.Invoke();
            }
        }

        [Test]
        public void TheHordeDigsDownToThePlayer([Range(1, 6)] int seed, [Values(18, 45, 80)] int down)
        {
            var (run, siege, body) = Land(seed);
            Room(run, body, 30, 90, down);
            siege.Begin();
            var arrived = new HashSet<Enemy>();
            Pass(siege, body, 100f, () =>
            {
                run.Rest(999f, 0f);
                foreach (Enemy e in siege.Enemies)
                    if (Math.Abs(e.Body.X - body.X) < 4f && Math.Abs(e.Body.Z - body.Z) < 4f && Math.Abs(e.Body.Y - body.Y) < 4f) arrived.Add(e);
            });
            Assert.That(arrived.Count, Is.GreaterThanOrEqualTo(Siege.Wave(1).Count - 1), string.Join(", ", siege.Enemies.Where(e => !arrived.Contains(e)).Select(e => $"{e.Kind} {e.Body.X - body.X:0} {e.Body.Y - body.Y:0} {e.Body.Z - body.Z:0}")));
        }

        [Test]
        public void TheHordeFollowsThePlayerAcrossTheLand()
        {
            var (run, siege, body) = Land(3, 192);
            siege.Begin();
            Pass(siege, body, 25f, () => run.Rest(999f, 0f));
            Assert.That(siege.Enemies, Is.Not.Empty);
            // Eighty metres away in a moment, as with the horn.
            body.MoveTo(Generator.TopCell(run.World, run.World.Hearth.X + 70, run.World.Hearth.Z - 40));
            int bites = 0;
            Pass(siege, body, 60f, () =>
            {
                run.Rest(999f, 0f);
                bites += siege.Events.Count(e => e.what == SiegeEvent.EnemyStrikes);
            });
            Assert.That(bites, Is.GreaterThan(3));
            foreach (Enemy enemy in siege.Enemies)
                Assert.That(Math.Abs(enemy.Body.X - body.X) + Math.Abs(enemy.Body.Z - body.Z), Is.LessThan(60f));
        }

        [Test]
        public void APillarIsNoWayOut()
        {
            var (run, siege, body) = Land(2);
            Cell foot = Generator.TopCell(run.World, run.World.Hearth.X + 6, run.World.Hearth.Z);
            for (int y = 0; y < 7; y++) run.World.Set(foot + new Cell(0, y, 0), Block.Support);
            body.MoveTo(foot + new Cell(0, 7, 0));
            siege.Begin();
            for (float t = 0f; t < 120f && body.Y > foot.Y + 5f; t += Tick)
            {
                run.Rest(999f, 0f);
                siege.Tick(Tick, body);
                body.Step(0f, 0f, false, Tick);
            }
            Assert.That(body.Y, Is.LessThan(foot.Y + 5f));
        }

        [Test]
        public void DeathLeavesAPackAndWakesThePlayerAtHome()
        {
            var (run, siege, body) = Land();
            Cell room = Room(run, body, 40, 40, 30);
            run.Give(Block.Iron, 7);
            int torches = run.Count(Block.Torch);
            siege.Begin();
            run.Damage(9999f);
            Assert.That(run.State, Is.EqualTo(RunState.Lost));
            siege.Revive(body);
            Assert.That(run.State, Is.EqualTo(RunState.Playing));
            Assert.That(body.Feet, Is.EqualTo(Generator.SpawnCell(run.World)));
            Assert.That((run.Count(Block.Iron), run.Count(Block.Torch), run.Pack), Is.EqualTo((0, 0, (Cell?)room)));
            Assert.That((siege.Attacked, siege.Beaten, siege.Passed, siege.Enemies.Count), Is.EqualTo((false, 0, 1, 0)), "a horde that has won goes away and earns nothing");
            Assert.That(siege.UntilSiege, Is.EqualTo(3 * Siege.DayLength).Within(0.1f));

            // The second time the old pack is not lost.
            run.Give(Block.Coal, 2);
            run.Damage(9999f);
            siege.Revive(body);
            Save again = Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes());
            Site pack = again.Run.World.AllSites.Single(s => s.Kind == SiteKind.Pack);
            Assert.That(pack.Cell, Is.EqualTo(again.Run.Pack));
            Assert.That(again.Siege.TakePack(pack), Is.True);
            Assert.That((again.Run.Count(Block.Iron), again.Run.Count(Block.Torch), again.Run.Count(Block.Coal), again.Run.Pack), Is.EqualTo((7, torches, 2, (Cell?)null)));
            Assert.That(again.Run.World.Get(pack.Cell), Is.EqualTo(Block.Air));
        }

        [Test]
        public void TheHearthCanBeTakenAlongAndMakesAHomeAnywhere()
        {
            var (run, siege, body) = Land();
            Cell old = run.World.Hearth;
            Assert.That(run.Mine(old, 100f), Is.True);
            Assert.That((run.Count(Block.Hearth), run.World.HasHearth), Is.EqualTo((1, false)));
            run.Damage(40f);
            Pass(siege, body, 3f);
            Assert.That(run.Health, Is.EqualTo(run.HealthLimit - 40f), "no fire, no rest");
            for (int i = 0; i < 100; i++) Assert.That(siege.Recall(body, true, Tick), Is.False);

            Cell room = Room(run, body, 30, 30, 40), at = room + new Cell(1, 0, 1);
            Assert.That(run.Place(at, Block.Hearth, body.Feet), Is.True);
            Assert.That((run.World.Hearth, run.World.HasHearth, run.Count(Block.Hearth)), Is.EqualTo((at, true, 0)));
            Pass(siege, body, 3f);
            Assert.That(run.Health, Is.GreaterThan(run.HealthLimit - 40f));

            body.MoveTo(Generator.TopCell(run.World, old.X, old.Z));
            for (int i = 0; i < 100 && !siege.Recall(body, true, Tick); i++) { }
            Assert.That(Generator.Between(body.Feet, at), Is.LessThan(3f), "the horn leads to the new home");
            Save again = Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes());
            Assert.That(again.Run.World.Hearth, Is.EqualTo(at));
        }

        [Test]
        public void HungerWeakensAndFoodHeals()
        {
            var (run, _, body) = Land();
            Assert.That(run.Eat(), Is.Null, "nothing to eat");
            run.Damage(30f);
            for (int i = 0; i < 60; i++) run.Tick(1f, body.Feet);
            Assert.That(run.Health, Is.GreaterThan(run.HealthLimit - 5f), "well fed, wounds close");
            for (int i = 0; i < 1200; i++) run.Tick(1f, body.Feet);
            Assert.That(run.Food, Is.Zero);
            Assert.That(run.Health, Is.LessThanOrEqualTo(Run.StarvedTo));
            Assert.That(run.State, Is.EqualTo(RunState.Playing), "hunger alone does not kill");

            run.Give(Block.Berries, 3);
            run.Give(Block.Mushroom, 2);
            Assert.That(run.Craft(Recipe.Stew), Is.False, "only by the fire");
            run.ByFire = true;
            Assert.That(run.Craft(Recipe.Stew), Is.True);
            Assert.That(run.Eat(), Is.EqualTo(Block.Stew));
            Assert.That((run.Food, run.Health), Is.EqualTo((55f, Run.StarvedTo + 30f)));
            Assert.That(run.Eat(), Is.EqualTo(Block.Berries));
        }

        [Test]
        public void BushesBearAgainAndCanBeMoved()
        {
            var (run, siege, body) = Land();
            World world = run.World;
            Cell bush = world.CellAt(Enumerable.Range(0, world.CellCount).First(i => world.Get(world.CellAt(i)) == Block.BerryBush));
            Assert.That(run.Mine(bush, 100f), Is.True);
            Assert.That(world.Get(bush), Is.EqualTo(Block.Bush), "only the berries come off at first");
            Assert.That(run.Count(Block.Berries), Is.InRange(2, 3));
            Assert.That(run.Mine(bush, 100f), Is.True);
            Assert.That((world.Get(bush), run.Count(Block.Bush)), Is.EqualTo((Block.Air, 1)));
            Cell bed = body.Feet + new Cell(2, 0, -2);
            world.Set(bed.Down, Block.Stone);
            Assert.That(run.Place(bed, Block.Bush, body.Feet), Is.False, "not on bare stone");
            world.Set(bed.Down, Block.Dirt);
            Assert.That(run.Place(bed, Block.Bush, body.Feet), Is.True);
            for (float t = 0f; t < 3000f && world.Get(bed) == Block.Bush; t += 0.5f)
            {
                if (siege.UntilSiege < 5f) siege.Skip(0f);
                siege.Tick(0.5f, body);
            }
            Assert.That(world.Get(bed), Is.EqualTo(Block.BerryBush));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MushroomsSpreadOnSoilInTheDark(bool lit)
        {
            var (run, siege, body) = Land();
            World world = run.World;
            Cell c = Room(run, body, 40, 90, 25);
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++) world.Set(c + new Cell(dx, -1, dz), Block.Dirt);
            world.Set(c + new Cell(1, 0, 1), Block.Mushroom);
            if (lit) world.Set(c + new Cell(-1, 0, 1), Block.Torch);
            int Count() => Enumerable.Range(0, 9).Count(i => world.Get(c + new Cell(i % 3 - 1, 0, i / 3 - 1)) == Block.Mushroom);
            for (float t = 0f; t < 12000f; t += 0.5f)
            {
                if (siege.UntilSiege < 5f) siege.Skip(0f);
                siege.Tick(0.5f, body);
            }
            Assert.That(Count(), lit ? Is.EqualTo(1) : Is.InRange(3, 6));
        }

        [Test]
        public void NoiseCallsUpVisitorsWhoGiveUp()
        {
            var (run, siege, body) = Land();
            Cell c = Room(run, body, 40, 40, 30);
            int dug = 0, came = 0;
            Cell wall = c + new Cell(2, 0, 0);
            for (; dug < 600 && came == 0; dug++)
            {
                run.World.Set(wall, Block.Stone);
                run.Mine(wall, 100f);
                siege.Tick(1f, body);
                came += siege.Events.Count(e => e.what == SiegeEvent.Prowlers);
            }
            Assert.That(dug, Is.InRange(100, 500), "minutes of digging, not seconds");
            Assert.That(siege.Enemies.Count(e => e.Prowls), Is.EqualTo(Siege.Prowlers(siege.Day, Layer.Stone).Count));
            Assert.That((siege.Attacked, siege.Left), Is.EqualTo((false, 0)), "not a horde");
            Assert.That(siege.Noise, Is.LessThan(0.5f));

            body.MoveTo(Generator.TopCell(run.World, 100, 100));
            Pass(siege, body, 2f);
            Assert.That(siege.Enemies, Is.Empty, "left behind, they go home");
            Pass(siege, body, 300f);
            Assert.That(siege.Noise, Is.Zero);
        }

        [Test]
        public void TheWorldGoesOnAfterTheHeart()
        {
            var (run, siege, body) = Land();
            run.FreeHeart();
            run.Give(Block.Crystal, 3);
            run.Give(Block.Iron, 3);
            run.Give(Block.Timber, 3);
            run.Craft(Recipe.IronPick);
            run.Craft(Recipe.CrystalPick);
            Assert.That(run.Mine(run.World.Heart, 100f), Is.True);
            Assert.That(run.State, Is.EqualTo(RunState.Won));
            run.GoOn();
            Assert.That((run.State, run.HasHeart), Is.EqualTo((RunState.Playing, true)));
            run.Damage(9999f);
            siege.Revive(body);
            Assert.That(run.HasHeart, Is.True, "it is not left behind");
        }
    }
}
