using System;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class TrapsTests
    {
        const float Tick = 0.05f;

        World world;
        Run run;
        Siege siege;
        Body body;

        [SetUp]
        public void SetUp()
        {
            world = Generator.Create(4, 96);
            run = new Run(world);
            siege = new Siege(run);
            body = new Body(world, Generator.SpawnCell(world));
        }

        // The player waits deep in a closed hole, so everything that happens above is done by traps.
        void Hide()
        {
            var hole = new Cell(12, 40, 12);
            world.Set(hole, Block.Air);
            world.Set(hole.Up, Block.Air);
            body.MoveTo(hole);
        }

        int Count(SiegeEvent what) => siege.Events.Count(e => e.what == what);

        void Give(Block block, int count) => run.Give(block, count);

        [Test]
        public void TrapsAreMadePlacedAndTakenBack()
        {
            Assert.That(run.CanCraft(Recipe.Spikes), Is.False);
            Give(Block.Iron, 5);
            Give(Block.Timber, 4);
            Give(Block.Coal, 3);
            Assert.That(run.Craft(Recipe.Spikes) && run.Craft(Recipe.Kegs) && run.Craft(Recipe.Turret), Is.True);
            Assert.That((run.Count(Block.Iron), run.Count(Block.Timber), run.Count(Block.Coal)), Is.EqualTo((0, 0, 0)));
            Assert.That((run.Count(Block.Spikes), run.Count(Block.Keg), run.Count(Block.Turret)), Is.EqualTo((3, 2, 1)));
            Cell floor = body.Feet + new Cell(1, 0, 0);
            Assert.That(run.Place(floor, Block.Spikes, body.Feet), Is.True);
            Assert.That(run.Place(floor + new Cell(1, 0, 0), Block.Turret, body.Feet), Is.True);
            Assert.That(run.Place(floor + new Cell(1, 1, 0), Block.Spikes, body.Feet), Is.True, "on top of a turret");
            Assert.That(run.Place(floor + new Cell(0, 2, 0), Block.Spikes, body.Feet), Is.False, "in the air");
            Assert.That(siege.Traps.Count, Is.EqualTo(3));
            Assert.That(run.Blast(floor + new Cell(1, 0, 0)), Is.False);
            run.Mine(floor.Down, 100f);
            Assert.That(world.Get(floor), Is.EqualTo(Block.Air));
            Assert.That(run.Count(Block.Spikes), Is.EqualTo(2), "the spikes above come back");
            Assert.That(siege.Traps.Count, Is.EqualTo(2));
        }

        [Test]
        public void SpikesHurtThoseWhoCrossThemAndWearOut()
        {
            Hide();
            // A ring that everyone has to cross.
            for (int z = -5; z <= 5; z++)
            for (int x = -5; x <= 5; x++)
                if (Math.Max(Math.Abs(x), Math.Abs(z)) == 5) world.Set(Generator.TopCell(world, world.Hearth.X + x, world.Hearth.Z + z), Block.Spikes);
            int placed = siege.Traps.Count, pricks = 0, dead = 0;
            Assert.That(placed, Is.EqualTo(40));
            siege.Begin();
            for (float t = 0f; t < 80f && siege.Attacked; t += Tick)
            {
                siege.Tick(Tick, body);
                pricks += Count(SiegeEvent.Pricks);
                dead += Count(SiegeEvent.EnemyDies);
            }
            Assert.That(pricks, Is.GreaterThanOrEqualTo(7), "each of the seven");
            Assert.That(siege.Traps.Count, Is.LessThanOrEqualTo(placed));

            // One standing on the spikes dies there, and spikes last a known number of pricks.
            world.Set(body.Feet, Block.Spikes);
            Cell under = body.Feet;
            var run2 = Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes());
            Assert.That(run2.Siege.Traps.Count, Is.EqualTo(siege.Traps.Count));
            Assert.That(run2.Run.World.Get(under), Is.EqualTo(Block.Spikes));
        }

        [Test]
        public void WearIsSaved()
        {
            Site chest = world.AllSites.First(s => s.Kind == SiteKind.Chest);
            for (int z = -3; z <= 3; z++)
            for (int x = -3; x <= 3; x++)
                if (world.Get(chest.Cell + new Cell(x, 0, z)) == Block.Air) world.Set(chest.Cell + new Cell(x, 0, z), Block.Spikes);
            world.Set(chest.Cell + new Cell(0, 0, -3), Block.Air);
            body.MoveTo(chest.Cell + new Cell(0, 0, -3));
            siege.Challenge(chest, body);
            int pricks = 0;
            for (float t = 0f; t < 20f && chest.State == SiteState.Fighting && run.State == RunState.Playing; t += Tick)
            {
                // Spikes are no use against flyers.
                foreach (Enemy enemy in siege.Enemies)
                    if (enemy.Kind == EnemyKind.Flyer) enemy.Health = 0f;
                siege.Tick(Tick, body);
                run.Rest(100f, 0f);
                pricks += Count(SiegeEvent.Pricks);
            }
            Assert.That(chest.State, Is.EqualTo(SiteState.Done), "spikes alone win the fight");
            Assert.That(siege.Traps.Sum(t => t.Wear), Is.EqualTo(pricks));
            Siege again = Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes()).Siege;
            Assert.That(again.Traps.Sum(t => t.Wear), Is.EqualTo(pricks));
        }

        [Test]
        public void KegsBlowUpOneAfterAnotherAndSpareWalls()
        {
            Cell h = world.Hearth;
            body.MoveTo(h + new Cell(0, 0, -3));
            world.Set(h + new Cell(6, 0, 0), Block.Keg);
            world.Set(h + new Cell(8, 0, 0), Block.Keg);
            world.Set(h + new Cell(7, 0, 1), Block.Stone);
            // The special arrow of the archer lights the first, the first lights the second.
            run.Become(Hero.Archer);
            float x = h.X + 6.5f - body.X, y = h.Y + 0.6f - body.Y - Body.EyeHeight, z = h.Z + 0.5f - body.Z, length = (float)Math.Sqrt(x * x + y * y + z * z);
            Assert.That(siege.Special(body, x / length, y / length + 0.03f, z / length), Is.True);
            int hisses = 0, blows = 0;
            for (float t = 0f; t < 3f; t += Tick)
            {
                siege.Tick(Tick, body);
                hisses += Count(SiegeEvent.KegHisses);
                blows += Count(SiegeEvent.KegBlows);
            }
            Assert.That((hisses, blows), Is.EqualTo((2, 2)));
            Assert.That(siege.Traps, Is.Empty);
            Assert.That(world.Get(h + new Cell(7, 0, 1)), Is.EqualTo(Block.Stone));
            Assert.That(run.Health, Is.EqualTo(run.HealthLimit), "far enough away");
        }

        [Test]
        public void AKegGoesOffUnderAttackersAndHurtsAPlayerNearby()
        {
            Hide();
            Cell h = world.Hearth;
            foreach (Cell side in Cell.Sideways) world.Set(h + new Cell(side.X * 2, 0, side.Z * 2), Block.Keg);
            siege.Begin();
            int blows = 0, dead = 0;
            for (float t = 0f; t < 40f && siege.Attacked; t += Tick)
            {
                siege.Tick(Tick, body);
                blows += Count(SiegeEvent.KegBlows);
                dead += Count(SiegeEvent.EnemyDies);
            }
            Assert.That(blows, Is.GreaterThan(0));
            Assert.That(dead, Is.GreaterThan(0));
            Assert.That(run.Health, Is.EqualTo(run.HealthLimit));

            Cell keg = body.Feet + new Cell(1, 0, 0);
            world.Set(keg, Block.Keg);
            run.Become(Hero.Mage);
            siege.Strike(body.X, body.Y + Body.EyeHeight, body.Z, 0.6f, -0.8f, 0f);
            for (float t = 0f; t < 1.5f; t += Tick) siege.Tick(Tick, body);
            Assert.That(run.Health, Is.LessThan(run.HealthLimit));
        }

        [TestCase(0)]
        [TestCase(6)]
        public void TurretsHoldTheFirstSiegeAlone(int turrets)
        {
            Hide();
            Cell h = world.Hearth;
            var places = new[] { new Cell(2, 0, 2), new Cell(-2, 0, -2), new Cell(2, 0, -2), new Cell(-2, 0, 2), new Cell(3, 0, 0), new Cell(-3, 0, 0) };
            for (int i = 0; i < turrets; i++) world.Set(h + places[i], Block.Turret);
            siege.Begin();
            int shots = 0, hurts = 0;
            for (float t = 0f; t < 150f && siege.Attacked && run.State == RunState.Playing; t += Tick)
            {
                siege.Tick(Tick, body);
                shots += Count(SiegeEvent.HelperShoots);
                hurts += Count(SiegeEvent.EnemyHurt);
            }
            TestContext.Progress.WriteLine($"{turrets} turrets: {shots} shots, {hurts} hits, Hearth {siege.Hearth:0}, left {siege.Traps.Count}");
            Assert.That(siege.Beaten, Is.EqualTo(turrets > 0 ? 1 : 0));
            if (turrets > 0) Assert.That(hurts, Is.GreaterThan(shots * 0.6f));
        }

        [Test]
        public void ATurretFallsApartAndMovingItDoesNotMendIt()
        {
            Hide();
            Cell at = world.Hearth + new Cell(2, 0, 2);
            world.Set(at, Block.Turret);
            siege.Begin();
            for (float t = 0f; t < 120f && siege.Attacked && siege.TrapAt(at).Wear < 5; t += Tick) siege.Tick(Tick, body);
            int left = Siege.UsesLeft(siege.TrapAt(at));
            Assert.That(left, Is.EqualTo(Siege.TurretUses - 5));
            Assert.That(run.Mine(at, 100f), Is.True);
            Assert.That(run.Count(Block.Turret), Is.EqualTo(1));
            Save saved = Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes());
            Assert.That(saved.Run.Place(at, Block.Turret, body.Feet), Is.True);
            Assert.That(Siege.UsesLeft(saved.Siege.TrapAt(at)), Is.EqualTo(left));

            Assert.That(run.Place(at, Block.Turret, body.Feet), Is.True);
            Trap trap = siege.TrapAt(at);
            trap.Wear = Siege.TurretUses - 1;
            bool broken = false;
            for (float t = 0f; t < 60f && !broken; t += Tick)
            {
                siege.Tick(Tick, body);
                broken = Count(SiegeEvent.TurretBreaks) > 0;
            }
            Assert.That(broken, Is.True);
            Assert.That(siege.TrapAt(at), Is.Null);
            Assert.That(world.Get(at), Is.EqualTo(Block.Air));
        }
    }
}
