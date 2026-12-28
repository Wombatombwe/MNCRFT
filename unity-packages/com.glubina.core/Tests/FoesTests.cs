using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class FoesTests
    {
        const float Tick = 0.05f;

        World world;
        Run run;
        Siege siege;
        Body body;
        Cell hearth;

        [SetUp]
        public void SetUp()
        {
            world = Generator.Create(4, 96);
            run = new Run(world);
            siege = new Siege(run);
            hearth = world.Hearth;
            // The player waits in a closed hole far below.
            var hole = new Cell(12, 40, 12);
            world.Set(hole, Block.Air);
            world.Set(hole.Up, Block.Air);
            body = new Body(world, hole);
        }

        int Count(SiegeEvent what) => siege.Events.Count(e => e.what == what);

        Enemy Put(EnemyKind kind, Cell at)
        {
            EnemyInfo info = EnemyInfo.Of(kind);
            var enemy = new Enemy(kind, new Body(world, at, info.HalfWidth, info.Height));
            siege.Put(enemy);
            return enemy;
        }

        /// <summary>Lets time pass and counts events. Stops early when told to.</summary>
        Dictionary<SiegeEvent, int> Pass(float seconds, Func<bool> until = null)
        {
            var seen = new Dictionary<SiegeEvent, int>();
            foreach (SiegeEvent what in Enum.GetValues(typeof(SiegeEvent))) seen[what] = 0;
            for (float t = 0f; t < seconds && run.State == RunState.Playing && (until == null || !until()); t += Tick)
            {
                siege.Tick(Tick, body);
                foreach (var e in siege.Events) seen[e.what]++;
            }
            return seen;
        }

        void Ring(int radius, int height, Block block)
        {
            for (int y = 0; y < height; y++)
            for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
                if (Math.Max(Math.Abs(x), Math.Abs(z)) == radius) world.Set(hearth + new Cell(x, y, z), block);
        }

        int Solid(int radius, int height)
        {
            int count = 0;
            for (int y = 0; y < height; y++)
            for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
                if (Math.Max(Math.Abs(x), Math.Abs(z)) == radius && world.IsSolid(hearth + new Cell(x, y, z))) count++;
            return count;
        }

        [Test]
        public void NewKindsComeLaterInPlaceOfCrawlers()
        {
            int Of(int wave, EnemyKind kind) => Siege.Wave(wave).Count(k => k == kind);
            Assert.That(Of(1, EnemyKind.Flyer) + Of(1, EnemyKind.Blaster), Is.Zero);
            Assert.That((Of(2, EnemyKind.Flyer), Of(2, EnemyKind.Blaster)), Is.EqualTo((2, 0)));
            Assert.That((Of(3, EnemyKind.Flyer), Of(3, EnemyKind.Blaster)), Is.EqualTo((3, 1)));
            for (int wave = 1; wave < 12; wave++)
            {
                Assert.That(Of(wave, EnemyKind.Crawler), Is.GreaterThan(5));
                Assert.That(Siege.Wave(wave + 1).Count, Is.GreaterThan(Siege.Wave(wave).Count));
            }
        }

        [Test]
        public void AFlyerCrossesWallsAndSpikesAndDivesAtTheHearth()
        {
            Ring(4, 3, Block.Stone);
            Ring(3, 1, Block.Spikes);
            int walls = Solid(4, 3);
            Enemy flyer = Put(EnemyKind.Flyer, hearth + new Cell(25, 6, 5));
            var seen = Pass(30f, () => siege.Hearth < Siege.MaxHearth - 14f);
            Assert.That(seen[SiegeEvent.HearthHurt], Is.EqualTo(3));
            Assert.That(seen[SiegeEvent.FlyerDives], Is.GreaterThanOrEqualTo(3), "a dive before every blow");
            Assert.That(seen[SiegeEvent.Pricks], Is.Zero);
            Assert.That(Solid(4, 3), Is.EqualTo(walls));
            Assert.That(flyer.Health, Is.EqualTo(flyer.Info.Health));
        }

        [Test]
        public void ARoofHoldsAFlyerBackForAWhile()
        {
            Ring(1, 2, Block.Stone);
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++) world.Set(hearth + new Cell(x, 2, z), Block.Stone);
            Put(EnemyKind.Flyer, hearth + new Cell(8, 5, 5));
            Pass(8f);
            Assert.That(siege.Hearth, Is.EqualTo(Siege.MaxHearth));
            var seen = Pass(90f, () => siege.Hearth < Siege.MaxHearth);
            Assert.That(seen[SiegeEvent.WallBreaks], Is.GreaterThan(0));
            Assert.That(siege.Hearth, Is.LessThan(Siege.MaxHearth), "nothing holds for ever");
        }

        [Test]
        public void FlyersHarryThePlayerAndDieFromTheSword()
        {
            body = new Body(world, Generator.SpawnCell(world));
            Put(EnemyKind.Flyer, body.Feet + new Cell(6, 4, 0));
            Pass(10f, () => run.Health < run.HealthLimit);
            Assert.That(run.Health, Is.InRange(run.HealthLimit - 5f, run.HealthLimit - 3f));
            for (float t = 0f; t < 20f && siege.Enemies.Count > 0; t += Tick)
            {
                Enemy flyer = siege.Enemies[0];
                float x = flyer.Body.X - body.X, y = flyer.MiddleY - body.Y - Body.EyeHeight, z = flyer.Body.Z - body.Z, length = (float)Math.Sqrt(x * x + y * y + z * z);
                if (length < 3f) siege.Strike(body.X, body.Y + Body.EyeHeight, body.Z, x / length, y / length, z / length);
                siege.Tick(Tick, body);
            }
            Assert.That(siege.Enemies, Is.Empty);
            Assert.That(run.Health, Is.GreaterThan(60f));
        }

        [Test]
        public void TurretsShootFlyersDown()
        {
            world.Set(hearth + new Cell(2, 0, 2), Block.Turret);
            world.Set(hearth + new Cell(-2, 0, -2), Block.Turret);
            Put(EnemyKind.Flyer, hearth + new Cell(20, 6, 0));
            Pass(40f, () => siege.Enemies.Count == 0);
            Assert.That(siege.Enemies, Is.Empty);
        }

        [Test]
        public void ABlasterOpensAWallAndLeavesTheGround()
        {
            Ring(4, 3, Block.Stone);
            int before = Solid(4, 3);
            var ground = new List<Block>();
            for (int z = -9; z <= 9; z++)
            for (int x = -9; x <= 9; x++) ground.Add(world.Get(hearth + new Cell(x, -1, z)));
            Enemy blaster = Put(EnemyKind.Blaster, Generator.TopCell(world, hearth.X + 14, hearth.Z));
            bool warned = false;
            var seen = Pass(60f, () =>
            {
                warned |= blaster.Fuse > 0.5f;
                return siege.Enemies.Count == 0;
            });
            Assert.That(warned, Is.True);
            Assert.That((seen[SiegeEvent.BlasterFizzes], seen[SiegeEvent.BlasterBlows]), Is.EqualTo((1, 1)));
            Assert.That(before - Solid(4, 3), Is.InRange(5, 20), "a gap, not the whole wall");
            int i = 0;
            for (int z = -9; z <= 9; z++)
            for (int x = -9; x <= 9; x++) Assert.That(world.Get(hearth + new Cell(x, -1, z)), Is.EqualTo(ground[i++]));
            Assert.That(siege.Hearth, Is.EqualTo(Siege.MaxHearth), "the wall has taken it");
        }

        [Test]
        public void WithoutAWallABlasterReachesTheHearth()
        {
            Put(EnemyKind.Blaster, Generator.TopCell(world, hearth.X + 10, hearth.Z));
            Pass(60f, () => siege.Enemies.Count == 0);
            Assert.That(siege.Hearth, Is.EqualTo(Siege.MaxHearth - Siege.BlasterToHearth).Within(0.01f));
        }

        [Test]
        public void ShotDownInACrowdABlasterTakesItsOwnAlong()
        {
            body = new Body(world, hearth + new Cell(0, 0, -2));
            Cell at = hearth + new Cell(8, 0, 0);
            Enemy blaster = Put(EnemyKind.Blaster, at);
            Put(EnemyKind.Crawler, at + new Cell(1, 0, 1));
            Put(EnemyKind.Crawler, at + new Cell(-1, 0, 1));
            world.Set(at + new Cell(0, 0, -2), Block.Stone);
            blaster.Health = 0f;
            var seen = Pass(0.2f);
            Assert.That(seen[SiegeEvent.BlasterBlows], Is.EqualTo(1));
            Assert.That(siege.Enemies, Is.Empty);
            Assert.That(world.Get(at + new Cell(0, 0, -2)), Is.EqualTo(Block.Stone), "walls stay");
            Assert.That(run.Health, Is.EqualTo(run.HealthLimit));
        }

        [TestCase(Difficulty.Easy, 2.5f)]
        [TestCase(Difficulty.Usual, 5f)]
        [TestCase(Difficulty.Hard, 7.5f)]
        public void DifficultyChangesHowHardEnemiesHit(Difficulty difficulty, float bite)
        {
            run.Difficulty = difficulty;
            Put(EnemyKind.Flyer, hearth + new Cell(6, 4, 0));
            Pass(15f, () => siege.Hearth < Siege.MaxHearth);
            Assert.That(siege.Hearth, Is.EqualTo(Siege.MaxHearth - bite).Within(0.01f));
            body = new Body(world, Generator.SpawnCell(world));
            Pass(15f, () => run.Health < run.HealthLimit);
            Assert.That(run.HealthLimit - run.Health, Is.EqualTo(bite * 0.75f).Within(0.3f));
        }

        [Test]
        public void DifficultyChangesHowManyBlowsAnEnemyTakes()
        {
            int Blows(Difficulty difficulty)
            {
                SetUp();
                run.Difficulty = difficulty;
                body = new Body(world, hearth + new Cell(0, 0, -6));
                Enemy brute = Put(EnemyKind.Brute, body.Feet + new Cell(0, 0, -2));
                int blows = 0;
                while (brute.Health > 0f && blows < 99)
                {
                    brute.Body.MoveTo(body.Feet + new Cell(0, 0, -2));
                    if (siege.Strike(body.X, body.Y + Body.EyeHeight, body.Z, 0f, 0f, -1f)) blows++;
                    siege.Tick(Tick, body);
                    run.Rest(100f, 0f);
                }
                return blows;
            }
            Assert.That((Blows(Difficulty.Easy), Blows(Difficulty.Usual), Blows(Difficulty.Hard)), Is.EqualTo((6, 10, 14)));
        }

        [Test]
        public void NewKindsAreSaved()
        {
            siege.Begin();
            Put(EnemyKind.Flyer, hearth + new Cell(10, 6, 0));
            Put(EnemyKind.Blaster, Generator.TopCell(world, hearth.X, hearth.Z + 12));
            Siege again = Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes()).Siege;
            Assert.That(again.Enemies.Select(e => e.Kind), Is.EqualTo(new[] { EnemyKind.Flyer, EnemyKind.Blaster }));
            Assert.That(again.Enemies[0].Body.Y, Is.EqualTo(siege.Enemies[0].Body.Y));
        }

        [Test]
        public void EverySiegeComesToAnEndEvenUnderARoof([Values(1, 2, 3)] int seed)
        {
            world = Generator.Create(seed, 96);
            run = new Run(world);
            siege = new Siege(run);
            hearth = world.Hearth;
            for (int wave = 0; wave < 3; wave++)
            {
                Ring(3, 3, Block.Stone);
                for (int z = -3; z <= 3; z++)
                for (int x = -3; x <= 3; x++) world.Set(hearth + new Cell(x, 3, z), Block.Stone);
                body = new Body(world, hearth + new Cell(0, 0, -2));
                siege.Begin();
                float t = 0f;
                for (; t < 400f && siege.Attacked; t += Tick)
                {
                    run.Rest(999f, 999f);
                    siege.MendHearth();
                    foreach (Enemy enemy in siege.Enemies)
                        // Everyone near the fire gets hurt, but flyers only under the roof.
                        if (Math.Abs(enemy.Body.X - hearth.X) + Math.Abs(enemy.Body.Z - hearth.Z) < (enemy.Kind == EnemyKind.Flyer ? 4f : 14f)
                            && (enemy.Kind != EnemyKind.Flyer || enemy.Body.Y < hearth.Y + 3f)) enemy.Health -= (enemy.Kind == EnemyKind.Flyer ? 40f : 6f) * Tick;
                    siege.Tick(Tick, body);
                }
                TestContext.Progress.WriteLine($"seed {seed} wave {wave + 1}: {t:0} s");
                Assert.That(siege.Attacked, Is.False, string.Join(", ", siege.Enemies.Select(e => $"{e.Kind} {e.Body.X - hearth.X:0.0} {e.Body.Y - hearth.Y:0.0} {e.Body.Z - hearth.Z:0.0}")));
            }
        }
    }
}
