using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class NativesTests
    {
        const float Step = 0.05f;
        static readonly EnemyKind[] All = Enum.GetValues(typeof(EnemyKind)).Cast<EnemyKind>().Where(Siege.IsNative).ToArray();

        static (Run run, Siege siege, Body body) Start(int seed, int reach = 5)
        {
            var world = new World(new Land(seed));
            world.Ensure(world.Hearth, reach);
            var run = new Run(world);
            return (run, new Siege(run), new Body(world, Generator.SpawnCell(world)));
        }

        /// <summary>A lawn of planks high in the air: nobody else is there on the first day.</summary>
        static (Run run, Siege siege, Body body, Cell flat) Lawn()
        {
            var (run, siege, body) = Start(12, 2);
            Cell flat = run.World.Hearth + new Cell(0, 30, 0);
            for (int z = -26; z <= 26; z++)
            for (int x = -26; x <= 26; x++)
            for (int y = 0; y < 8; y++) run.World.Set(flat + new Cell(x, y, z), y == 0 ? Block.Planks : Block.Air);
            body.MoveTo(flat.Up);
            return (run, siege, body, flat.Up);
        }

        static HashSet<SiegeEvent> Go(Run run, Siege siege, Body body, float seconds, bool heal = false, Func<bool> until = null)
        {
            var seen = new HashSet<SiegeEvent>();
            for (float t = 0f; t < seconds && (until == null || !until()); t += Step)
            {
                if (heal) run.Rest(99f, 99f);
                body.Step(0f, 0f, false, Step);
                siege.Tick(Step, body);
                foreach (var e in siege.Events) seen.Add(e.what);
            }
            return seen;
        }

        static float Away(Enemy enemy, Body body) => (float)Math.Sqrt((enemy.Body.X - body.X) * (enemy.Body.X - body.X) + (enemy.Body.Z - body.Z) * (enemy.Body.Z - body.Z));

        [Test]
        public void EveryLandHasEnemiesAndEveryEnemyALand()
        {
            var used = new HashSet<EnemyKind>();
            foreach (Biome land in Enum.GetValues(typeof(Biome)))
            {
                EnemyKind[] here = Siege.Haunts(land);
                Assert.That(here.Length, land == Biome.Rock ? Is.Zero : Is.Positive, land.ToString());
                used.UnionWith(here);
            }
            Assert.That(used, Is.EquivalentTo(All));
            foreach (EnemyKind kind in All) Assert.That(Siege.Spoils(kind).many, Is.Positive, kind.ToString());
        }

        [Test]
        public void EachOneFindsThePlayerAndHarms([ValueSource(nameof(All))] EnemyKind kind)
        {
            var (run, siege, body, flat) = Lawn();
            Enemy enemy = siege.Settle(kind, flat + new Cell(kind == EnemyKind.Snapper ? 2 : 4, 0, 1));
            Assert.That(enemy, Is.Not.Null);
            Assert.That(enemy.Asleep);
            float health = run.Health;
            HashSet<SiegeEvent> seen = Go(run, siege, body, 14f, until: () => run.Health < health);
            Assert.That(seen, Has.Member(SiegeEvent.NativeWakes));
            Assert.That(run.Health, Is.LessThan(health));
            Assert.That(siege.Left, Is.Zero, "not a part of a horde");
        }

        [Test]
        public void EachOneCanBeBeatenAndLeavesSomething([ValueSource(nameof(All))] EnemyKind kind)
        {
            var (run, siege, body, flat) = Lawn();
            Enemy enemy = siege.Settle(kind, flat + new Cell(20, 0, 0));
            var (item, many) = Siege.Spoils(kind);
            int before = run.Count(item);
            for (int i = 0; i < 40 && enemy.Health > 0f; i++) siege.Harm(enemy, 20f, Way.Powder);
            Go(run, siege, body, 0.1f);
            Assert.That(siege.Enemies, Has.No.Member(enemy));
            Assert.That(run.Count(item), Is.EqualTo(before + many));
        }

        [Test]
        public void WhoeverGetsAwayIsLeftAlone()
        {
            var (run, siege, body, flat) = Lawn();
            Enemy wolf = siege.Settle(EnemyKind.Wolf, flat + new Cell(8, 0, 0));
            Go(run, siege, body, 2f, true);
            Assert.That(wolf.Asleep, Is.False);
            body.MoveTo(flat + new Cell(0, 60, 0));
            siege.Tick(Step, body);
            Assert.That(wolf.Asleep);
            body.MoveTo(flat + new Cell(0, 90, 0));
            siege.Tick(Step, body);
            siege.Tick(Step, body);
            Assert.That(siege.Enemies, Has.No.Member(wolf));
        }

        [Test]
        public void APackWakesTogetherAndSleepersWait()
        {
            var (run, siege, body, flat) = Lawn();
            Enemy one = siege.Settle(EnemyKind.Wolf, flat + new Cell(10, 0, 0)), two = siege.Settle(EnemyKind.Wolf, flat + new Cell(18, 0, 0));
            Enemy stump = siege.Settle(EnemyKind.Stump, flat + new Cell(-9, 0, 0));
            Go(run, siege, body, 1.2f, true);
            Assert.That(one.Asleep, Is.False);
            Assert.That(two.Asleep, Is.False);
            Assert.That(stump.Asleep);
            siege.Harm(stump, 1f, Way.Missiles);
            Assert.That(stump.Asleep, Is.False, "a blow wakes it");
        }

        [Test]
        public void NativesNeverBreakWalls([Values(EnemyKind.Boar, EnemyKind.Wolf, EnemyKind.Hornet, EnemyKind.Scorpion, EnemyKind.Stump, EnemyKind.Emberling)] EnemyKind kind)
        {
            var (run, siege, body, flat) = Lawn();
            // A window to be seen through, and otherwise closed all round.
            var walls = new List<Cell>();
            for (int y = 0; y <= 3; y++)
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++)
                if ((x != 0 || z != 0 || y > 1) && !(y == 1 && x == 1 && z == 0)) walls.Add(flat + new Cell(x, y, z));
            foreach (Cell c in walls) run.World.Set(c, Block.Planks);
            Enemy enemy = siege.Settle(kind, flat + new Cell(4, 0, 0));
            siege.Harm(enemy, 1f, Way.Missiles);
            Go(run, siege, body, 25f, true);
            Assert.That(walls.All(c => run.World.Get(c) == Block.Planks));
        }

        [Test]
        public void ABoarRunsPastWhoStepsAsideAndIsDazedByAWall()
        {
            var (run, siege, body, flat) = Lawn();
            for (int y = 0; y < 3; y++)
            for (int z = -8; z <= 8; z++) run.World.Set(flat + new Cell(-4, y, z), Block.Stone);
            Enemy boar = siege.Settle(EnemyKind.Boar, flat + new Cell(7, 0, 0));
            HashSet<SiegeEvent> seen = Go(run, siege, body, 8f, until: () => boar.Charge > 0f);
            Assert.That(seen, Has.Member(SiegeEvent.BoarPaws));
            float health = run.Health;
            body.MoveTo(flat + new Cell(0, 0, 5));
            seen = Go(run, siege, body, 2f, until: () => boar.Daze > 0f);
            Assert.That(seen, Has.Member(SiegeEvent.BoarCrashes));
            Assert.That(run.Health, Is.EqualTo(health));
            float before = boar.Health;
            siege.Harm(boar, 10f, Way.Blade);
            Assert.That(before - boar.Health, Is.GreaterThan(12f), "dazed it is weak");
        }

        [Test]
        public void ARunAndADiveFlashInTimeToAnswer([Values(EnemyKind.Boar, EnemyKind.Hornet, EnemyKind.Flyer)] EnemyKind kind, [Values(4, 9)] int from)
        {
            var (run, siege, body, flat) = Lawn();
            Enemy enemy = siege.Settle(kind, flat + new Cell(from, 0, 0));
            siege.Harm(enemy, 1f, Way.Missiles);
            int flashes = 0;
            float since = 0f, health = run.Health;
            for (float t = 0f; t < 15f && run.Health >= health; t += Step)
            {
                body.Step(0f, 0f, false, Step);
                siege.Tick(Step, body);
                if (flashes > 0) since += Step;
                flashes += siege.Events.Count(e => e.what == SiegeEvent.BladeFlashes);
                if (run.Health >= health) Assert.That(enemy.Flashes, Is.EqualTo(flashes > 0));
            }
            Assert.That(run.Health, Is.LessThan(health));
            Assert.That(flashes, Is.EqualTo(1));
            Assert.That(since, Is.InRange(Stroke.Flash - 0.06f, Stroke.Flash + 0.06f));
        }

        [Test]
        public void ABoarThrowsWhomItHits()
        {
            var (run, siege, body, flat) = Lawn();
            siege.Settle(EnemyKind.Boar, flat + new Cell(7, 0, 0));
            float health = run.Health, x = body.X;
            Go(run, siege, body, 6f, until: () => run.Health < health);
            Go(run, siege, body, 0.5f);
            Assert.That(x - body.X, Is.GreaterThan(1f));
        }

        [Test]
        public void ATonguePulls()
        {
            var (run, siege, body, flat) = Lawn();
            Enemy frog = siege.Settle(EnemyKind.Bogling, flat + new Cell(7, 0, 0));
            float x = body.X;
            HashSet<SiegeEvent> seen = Go(run, siege, body, 4f, true, () => body.X > x + 2f);
            Assert.That(seen, Has.Member(SiegeEvent.TongueCatches));
            Assert.That(body.X, Is.GreaterThan(x + 2f));
            Assert.That(frog.Asleep, Is.False);
        }

        [Test]
        public void ASnapperStaysInItsPlaceAndHolds()
        {
            var (run, siege, body, flat) = Lawn();
            Enemy snapper = siege.Settle(EnemyKind.Snapper, flat + new Cell(3, 0, 0));
            float x = snapper.Body.X, health = run.Health;
            Go(run, siege, body, 4f, until: () => run.Health < health);
            Assert.That(siege.Pace, Is.LessThan(1f));
            siege.Harm(snapper, 5f, Way.Powder);
            Go(run, siege, body, 3f, true);
            Assert.That(snapper.Body.X, Is.EqualTo(x));
            body.MoveTo(flat + new Cell(-3, 0, 0));
            Go(run, siege, body, 2f, true);
            Assert.That(siege.Pace, Is.EqualTo(1f), "it lets go");
        }

        [Test]
        public void PoisonNeverKillsAndWaterPutsOutTheFire()
        {
            var (run, siege, body, flat) = Lawn();
            Enemy scorpion = siege.Settle(EnemyKind.Scorpion, flat + new Cell(2, 0, 0));
            Go(run, siege, body, 6f, until: () => siege.Poison > 0f);
            Assert.That(siege.Poison, Is.Positive);
            siege.Harm(scorpion, 999f, Way.Powder);
            run.Damage(run.Health - 10f);
            Go(run, siege, body, 6f);
            Assert.That(run.Health, Is.InRange(Siege.PoisonLeaves - 0.1f, 10f));

            run.Rest(99f, 0f);
            Enemy ember = siege.Settle(EnemyKind.Emberling, flat + new Cell(2, 0, 0));
            Go(run, siege, body, 6f, until: () => siege.Aflame > 0f);
            Assert.That(siege.Aflame, Is.Positive);
            siege.Harm(ember, 999f, Way.Powder);
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++) run.World.SetWater(body.Feet + new Cell(x, 0, z), 8);
            siege.Tick(Step, body);
            Assert.That(siege.Aflame, Is.Zero);
        }

        [Test]
        public void AShellHoldsInFrontAndNotBehind()
        {
            var (run, siege, body, flat) = Lawn();
            Enemy shell = siege.Settle(EnemyKind.Shellback, flat + new Cell(6, 0, 0));
            Go(run, siege, body, 1f, true);
            float before = shell.Health;
            siege.Harm(shell, 10f, Way.Powder);
            Assert.That(before - shell.Health, Is.EqualTo(10f).Within(0.1f), "powder does not mind");
            before = shell.Health;
            siege.Harm(shell, 10f, Way.Blade, body.X, body.Z);
            Assert.That(before - shell.Health, Is.LessThan(3f));
            before = shell.Health;
            siege.Harm(shell, 10f, Way.Blade, shell.Body.X + 3f, shell.Body.Z);
            Assert.That(before - shell.Health, Is.GreaterThan(10f));
        }

        [Test]
        public void APickIsBestAgainstStone([Values(EnemyKind.Golem, EnemyKind.Shardling)] EnemyKind kind)
        {
            var (run, siege, body, flat) = Lawn();
            Enemy enemy = siege.Settle(kind, flat + new Cell(1, 0, 0));
            run.Bag.Chosen = run.Bag.Find(Block.Pick);
            float before = enemy.Health, x = enemy.Body.X - body.X, y = enemy.MiddleY - body.Y - Body.EyeHeight, length = (float)Math.Sqrt(x * x + y * y);
            Assert.That(siege.Punch(body.X, body.Y + Body.EyeHeight, body.Z, x / length, y / length, 0f, out bool struck));
            Assert.That(struck);
            Assert.That(before - enemy.Health, Is.GreaterThan(12f));
        }

        [Test]
        public void SporesHangWhereItFellAndSplintersFly()
        {
            var (run, siege, body, flat) = Lawn();
            Enemy spore = siege.Settle(EnemyKind.Sporeling, flat + new Cell(1, 0, 0));
            siege.Harm(spore, 999f, Way.Powder);
            siege.Tick(Step, body);
            Assert.That(siege.Clouds, Has.Count.EqualTo(1));
            float health = run.Health;
            Go(run, siege, body, 1f);
            Assert.That(run.Health, Is.LessThan(health));
            Go(run, siege, body, Siege.CloudTime);
            Assert.That(siege.Clouds, Is.Empty);

            Enemy crystal = siege.Settle(EnemyKind.Shardling, flat + new Cell(6, 0, 0));
            siege.Harm(crystal, 999f, Way.Powder);
            siege.Tick(Step, body);
            Assert.That(siege.Shots.Count, Is.EqualTo(10));
            Go(run, siege, body, 3f);
            Assert.That(siege.Shots, Is.Empty, "they also land when nobody is left");
        }

        [Test]
        public void TheyComeByNightAwayFromTheCampAndLeaveTheFirstDayAlone([Values(7, 12)] int seed)
        {
            var (run, siege, body) = Start(seed, 7);
            for (int i = 0; i < 1200; i++) siege.Tick(Step, body);
            Assert.That(siege.Enemies.Count(e => e.Wild), Is.Zero);
            siege.Skip(Siege.DayLength * 1.8f);
            var met = new HashSet<Enemy>();
            for (int i = 0; i < 2400; i++)
            {
                run.Rest(99f, 99f);
                siege.Tick(Step, body);
                foreach (Enemy enemy in siege.Enemies)
                    if (enemy.Wild && met.Add(enemy)) Assert.That(Generator.Between(enemy.Body.Feet, run.World.Hearth), Is.GreaterThan(29f), enemy.Kind.ToString());
                Assert.That(siege.Enemies.Count(e => e.Wild), Is.LessThanOrEqualTo(6));
            }
            Assert.That(met.Count, Is.InRange(1, 60));
            foreach (Enemy enemy in met) Assert.That(Siege.IsNative(enemy.Kind));
        }

        [Test]
        public void TheCavernsHaveTheirOwn()
        {
            var (run, siege, body) = Start(7, 7);
            World world = run.World;
            Cell? found = null;
            for (int y = 20; y < 120 && found == null; y++)
            for (int z = -60; z <= 60 && found == null; z += 3)
            for (int x = -60; x <= 60 && found == null; x += 3)
            {
                Cell c = new Cell(world.Hearth.X + x, y, world.Hearth.Z + z);
                if (world.Land.DeepAt(c) != Biome.Rock && !world.IsSolid(c) && !world.IsSolid(c.Up) && world.IsSolid(c.Down) && world.Water(c) == 0) found = c;
            }
            Assert.That(found, Is.Not.Null);
            body.MoveTo(found.Value);
            var kinds = new HashSet<EnemyKind>();
            for (int i = 0; i < 3000; i++)
            {
                run.Rest(99f, 99f);
                siege.Tick(Step, body);
                foreach (Enemy enemy in siege.Enemies)
                    if (enemy.Wild) kinds.Add(enemy.Kind);
            }
            Assert.That(kinds, Is.Not.Empty);
            var deep = Enum.GetValues(typeof(Biome)).Cast<Biome>().Where(b => b > Biome.Rock).SelectMany(Siege.Haunts).ToHashSet();
            Assert.That(kinds, Is.SubsetOf(deep));
        }

        [Test]
        public void SomeOfALandJoinTheHordeAndASaveKeepsThem()
        {
            var (run, siege, body, flat) = Lawn();
            foreach (Biome land in Enum.GetValues(typeof(Biome)))
            {
                List<EnemyKind> wave = Siege.Wave(4);
                int crawlers = wave.Count(k => k == EnemyKind.Crawler);
                siege.Join(wave, land, 3);
                int natives = wave.Count(Siege.IsNative);
                Assert.That(natives, land == Biome.Rock || land == Biome.RootGarden ? Is.Zero : Is.Positive, land.ToString());
                Assert.That(wave, Has.No.Member(EnemyKind.Snapper));
                Assert.That(wave.Count(k => k == EnemyKind.Crawler), Is.GreaterThanOrEqualTo(crawlers / 2));
            }
            siege.Settle(EnemyKind.Boar, flat + new Cell(20, 0, 0));
            siege.Attack();
            foreach (EnemyKind kind in All.Where(k => k != EnemyKind.Snapper))
                siege.Put(new Enemy(kind, new Body(run.World, flat + new Cell(-15, 0, 3), kind.Wide(), 1f)));
            Siege again = Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes()).Siege;
            Assert.That(again.Enemies.Select(e => e.Kind), Is.EqualTo(All.Where(k => k != EnemyKind.Snapper)), "who lives around is not kept");
        }

        [Test]
        public void DeathEndsEverything()
        {
            var (run, siege, body, flat) = Lawn();
            siege.Settle(EnemyKind.Scorpion, flat + new Cell(2, 0, 0));
            Go(run, siege, body, 6f, until: () => siege.Poison > 0f);
            run.Damage(9999f);
            siege.Revive(body);
            Assert.That(siege.Poison, Is.Zero);
            Assert.That(siege.Enemies, Is.Empty);
        }

        /// <summary>In a horde they do what the others do: they find a way in.</summary>
        [Test]
        public void InAHordeTheyBreakThrough([Values(EnemyKind.Boar, EnemyKind.Wolf, EnemyKind.Stump, EnemyKind.Shellback, EnemyKind.Emberling, EnemyKind.Golem, EnemyKind.Hornet)] EnemyKind kind)
        {
            var (run, siege, body, flat) = Lawn();
            for (int y = 0; y <= 3; y++)
            for (int z = -2; z <= 2; z++)
            for (int x = -2; x <= 2; x++)
                if (Math.Max(Math.Abs(x), Math.Abs(z)) == 2 || y == 3) run.World.Set(flat + new Cell(x, y, z), Block.Planks);
            siege.Attack();
            EnemyInfo info = EnemyInfo.Of(kind);
            siege.Put(new Enemy(kind, new Body(run.World, flat + new Cell(9, 0, 1), info.HalfWidth, info.Height)));
            float health = run.Health;
            Go(run, siege, body, 90f, until: () => run.Health < health);
            Assert.That(run.Health, Is.LessThan(health));
        }
    }

    static class Wideness
    {
        public static float Wide(this EnemyKind kind) => EnemyInfo.Of(kind).HalfWidth;
    }
}
