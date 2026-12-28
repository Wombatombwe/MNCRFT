using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class HordeTests
    {
        const float Tick = 0.05f;

        World world;
        Run run;
        Siege siege;
        Body body;
        Cell middle;

        /// <summary>A flat stone field high above the land, 41 blocks wide.</summary>
        [SetUp]
        public void SetUp() => Start(Hero.Warrior);

        void Start(Hero hero)
        {
            world = Generator.Create(4, 96);
            run = new Run(world);
            run.Become(hero);
            siege = new Siege(run);
            middle = new Cell(48, world.SizeY - 20, 48);
            for (int z = -20; z <= 20; z++)
            for (int x = -20; x <= 20; x++) world.Set(middle + new Cell(x, -1, z), Block.Stone);
            body = new Body(world, middle);
            siege.Skip(Siege.DayLength * 1.2f);
        }

        Enemy Put(EnemyKind kind, Cell at)
        {
            EnemyInfo info = EnemyInfo.Of(kind);
            var enemy = new Enemy(kind, new Body(world, at, info.HalfWidth, info.Height));
            siege.Put(enemy);
            return enemy;
        }

        Dictionary<SiegeEvent, int> Pass(float seconds, Func<bool> until = null, Action each = null)
        {
            var seen = new Dictionary<SiegeEvent, int>();
            foreach (SiegeEvent what in Enum.GetValues(typeof(SiegeEvent))) seen[what] = 0;
            for (float t = 0f; t < seconds && (until == null || !until()); t += Tick)
            {
                run.Rest(100f, 0f);
                each?.Invoke();
                siege.Tick(Tick, body);
                foreach (var e in siege.Events) seen[e.what]++;
            }
            return seen;
        }

        /// <summary>Lets a horde come and kills each one who is near with a way of choice.</summary>
        void Beat(Way way)
        {
            siege.Begin();
            Pass(200f, () => !siege.Attacked, () =>
            {
                foreach (Enemy enemy in siege.Enemies.ToArray())
                    siege.Harm(enemy, 40f, way);
            });
            Assert.That(siege.Attacked, Is.False);
        }

        [Test]
        public void TheHordeLearnsWhatHurtsItAndForgetsWhatDoesNot()
        {
            Beat(Way.Spikes);
            Assert.That(siege.Learnt, Is.EqualTo(new[] { Way.Spikes }));
            Assert.That(siege.Knows(Way.Spikes), Is.EqualTo(1));
            Beat(Way.Spikes);
            Beat(Way.Spikes);
            Assert.That(siege.Knows(Way.Spikes), Is.EqualTo(2), "no more than this on the usual difficulty");
            run.Difficulty = Difficulty.Hard;
            Assert.That(siege.Knows(Way.Spikes), Is.EqualTo(3));
            run.Difficulty = Difficulty.Easy;
            Assert.That(siege.Knows(Way.Spikes), Is.EqualTo(1));
            Beat(Way.Blade);
            Assert.That(siege.Learnt, Is.EqualTo(new[] { Way.Blade }));
            Assert.That(siege.Forgot, Is.EqualTo(new[] { Way.Spikes }));
        }

        [Test]
        public void AFallenPlayerIsRememberedToo()
        {
            siege.Begin();
            Pass(60f, () => siege.Enemies.Count > 3);
            foreach (Enemy enemy in siege.Enemies) siege.Harm(enemy, 5f, Way.Missiles);
            while (run.State == RunState.Playing) run.Damage(1000f);
            siege.Revive(body);
            Assert.That(siege.Knows(Way.Missiles), Is.EqualTo(1));
            Assert.That(siege.Learnt, Is.EqualTo(new[] { Way.Missiles }));
        }

        [Test]
        public void TheHordeComesPrepared([Values(1, 2, 5)] int number)
        {
            Dictionary<EnemyKind, int> Of(params Way[] ways)
            {
                foreach (Way way in Enum.GetValues(typeof(Way))) siege.Teach(way, ways.Contains(way) ? 2 : 0);
                List<EnemyKind> wave = Siege.Wave(number);
                int before = wave.Count;
                siege.Prepare(wave);
                Assert.That(wave.Count, Is.LessThanOrEqualTo(before));
                Assert.That(wave.Count(k => k == EnemyKind.Crawler), Is.GreaterThanOrEqualTo(2));
                return Enum.GetValues(typeof(EnemyKind)).Cast<EnemyKind>().ToDictionary(k => k, k => wave.Count(w => w == k));
            }
            var plain = Of();
            Assert.That(Of(Way.Blade)[EnemyKind.Spitter], Is.GreaterThan(plain[EnemyKind.Spitter]));
            Assert.That(Of(Way.Walls)[EnemyKind.Blaster], Is.GreaterThan(plain[EnemyKind.Blaster]));
            Assert.That(Of(Way.Height)[EnemyKind.Flyer], Is.GreaterThan(plain[EnemyKind.Flyer]));
            Of(Way.Blade, Way.Walls, Way.Height);
        }

        [Test]
        public void AShieldStopsArrowsFromTheFrontUntilItBreaks()
        {
            Start(Hero.Archer);
            Enemy enemy = Put(EnemyKind.Brute, middle + new Cell(0, 0, 9));
            enemy.Shield = 20f;
            float full = enemy.Health;
            Dictionary<SiegeEvent, int> Shot(float side)
            {
                // Always the same distance, from the front or from behind.
                enemy.Body.MoveTo(middle + new Cell(0, 0, (int)(9 * side)));
                enemy.Chill = 9f;
                enemy.FaceZ = -1f;
                enemy.FaceX = 0f;
                siege.Special(body, 0f, 1f, 0f);
                return Pass(0.9f, null, () =>
                {
                    enemy.FaceX = 0f;
                    enemy.FaceZ = -1f;
                    siege.Strike(body.X, body.Y + 1.2f, body.Z, 0f, 0.05f, side);
                });
            }
            body.MoveTo(middle);
            var seen = Shot(1f);
            Assert.That(seen[SiegeEvent.ShieldHit], Is.EqualTo(1));
            Assert.That(enemy.Health, Is.EqualTo(full));
            seen = Pass(3f, () => enemy.Shield <= 0f, () =>
            {
                enemy.Body.MoveTo(middle + new Cell(0, 0, 9));
                siege.Strike(body.X, body.Y + 1.2f, body.Z, 0f, 0.05f, 1f);
            });
            Assert.That(seen[SiegeEvent.ShieldBreaks], Is.EqualTo(1));
            Pass(2f, () => enemy.Health < full, () => siege.Strike(body.X, body.Y + 1.2f, body.Z, 0f, 0.05f, 1f));
            Assert.That(enemy.Health, Is.LessThan(full));
        }

        [Test]
        public void AShieldDoesNotHelpAgainstBombsBladesAndFromBehind()
        {
            foreach (Hero hero in new[] { Hero.Sapper, Hero.Warrior })
            {
                Start(hero);
                Enemy enemy = Put(EnemyKind.Brute, middle + new Cell(0, 0, 2));
                enemy.Shield = 20f;
                Pass(2f, () => enemy.Health < enemy.Info.Health, () => siege.Strike(body.X, body.Y + 1.2f, body.Z, 0f, 0f, 1f));
                Assert.That(enemy.Health, Is.LessThan(enemy.Info.Health), $"{hero}");
                enemy.Gone = true;
                siege.Tick(Tick, body);
            }
            // A turret behind its back, while it looks at the player.
            Enemy other = Put(EnemyKind.Brute, middle + new Cell(0, 0, 8));
            other.Shield = 20f;
            world.Set(middle + new Cell(0, 0, 14), Block.Turret);
            Pass(6f, () => other.Health < other.Info.Health);
            Assert.That(other.Health, Is.LessThan(other.Info.Health));
            Assert.That(other.Shield, Is.EqualTo(20f));
        }

        [TestCase(0, true, TestName = "UntaughtTheyRunOverSpikes")]
        [TestCase(1, false, TestName = "TaughtTheyFindTheGap")]
        public void Spikes(int level, bool pricked)
        {
            for (int x = -4; x <= 4; x++)
                foreach (int z in new[] { 4, 5 })
                    world.Set(middle + new Cell(x, 0, z), Block.Spikes);
            siege.Teach(Way.Spikes, level);
            siege.Prepare(new List<EnemyKind>());
            // The map of the ways is made while someone is about.
            Enemy early = Put(EnemyKind.Crawler, middle + new Cell(0, 0, 18));
            Pass(4f, null, () => early.Body.MoveTo(middle + new Cell(0, 0, 18)));
            early.Gone = true;
            for (int i = -1; i <= 1; i++) Put(EnemyKind.Crawler, middle + new Cell(i * 2, 0, 12));
            var seen = Pass(20f, () => siege.Enemies.All(e => Math.Abs(e.Body.X - body.X) + Math.Abs(e.Body.Z - body.Z) < 2.5f));
            Assert.That(siege.Enemies.All(e => Math.Abs(e.Body.X - body.X) + Math.Abs(e.Body.Z - body.Z) < 2.5f), "all have come");
            Assert.That(seen[SiegeEvent.Pricks] > 0, Is.EqualTo(pricked));
        }

        [Test]
        public void ARingOfSpikesWithoutAGapStillWorks()
        {
            for (int x = -4; x <= 4; x++)
            for (int z = -4; z <= 4; z++)
                if (Math.Max(Math.Abs(x), Math.Abs(z)) == 4) world.Set(middle + new Cell(x, 0, z), Block.Spikes);
            siege.Teach(Way.Spikes, 2);
            siege.Prepare(new List<EnemyKind>());
            // The map of the ways is made while someone is about.
            Enemy early = Put(EnemyKind.Crawler, middle + new Cell(0, 0, 18));
            Pass(4f, null, () => early.Body.MoveTo(middle + new Cell(0, 0, 18)));
            early.Gone = true;
            Put(EnemyKind.Crawler, middle + new Cell(0, 0, 12));
            Assert.That(Pass(20f)[SiegeEvent.Pricks], Is.GreaterThan(0));
        }

        [Test]
        public void SpittersThatHaveLearntBreakTurretsAndLightKegs()
        {
            world.Set(middle + new Cell(3, 0, 4), Block.Turret);
            world.Set(middle + new Cell(-6, 0, 4), Block.Keg);
            Enemy spitter = Put(EnemyKind.Spitter, middle + new Cell(0, 0, 13));
            var seen = Pass(40f, null, () => { spitter.Health = 30f; });
            Assert.That((seen[SiegeEvent.TurretHurt], seen[SiegeEvent.KegBlows]), Is.EqualTo((0, 0)), "one who has not learnt");
            spitter.Marks = true;
            spitter.Body.MoveTo(middle + new Cell(0, 0, 13));
            seen = Pass(60f, null, () => spitter.Health = 30f);
            Assert.That(seen[SiegeEvent.TurretBreaks], Is.EqualTo(1));
            Assert.That(seen[SiegeEvent.TurretHurt], Is.InRange(3, 5));
            Assert.That(seen[SiegeEvent.KegBlows], Is.EqualTo(1));
        }

        [Test]
        public void AfterPowderTheyKeepApart()
        {
            float Spread(int level)
            {
                siege.Teach(Way.Powder, level);
                siege.Attack();
                var crowd = new List<Enemy>();
                for (int i = 0; i < 8; i++) crowd.Add(Put(EnemyKind.Crawler, middle + new Cell(i % 4 - 2, 0, 16 + i / 4)));
                Pass(2f);
                float sum = 0f;
                foreach (Enemy a in crowd) sum += crowd.Where(b => b != a).Min(b => (float)Math.Sqrt(Math.Pow(a.Body.X - b.Body.X, 2) + Math.Pow(a.Body.Z - b.Body.Z, 2)));
                foreach (Enemy a in crowd) a.Gone = true;
                siege.Tick(Tick, body);
                return sum / crowd.Count;
            }
            float close = Spread(0), loose = Spread(2);
            TestContext.WriteLine($"{close:0.00} and {loose:0.00} apart");
            Assert.That(loose, Is.GreaterThan(close + 0.4f));
        }

        Enemy Scouted(float limit = 60f)
        {
            siege.Skip(Siege.DayLength * 6.2f, 1);
            var seen = Pass(limit, () => siege.Scout != null);
            Assert.That(seen[SiegeEvent.ScoutComes], Is.EqualTo(1));
            return siege.Scout;
        }

        [Test]
        public void AScoutComesTheDayBeforeButNotBeforeTheFirstHorde()
        {
            siege.Skip(Siege.DayLength * 2.2f);
            Assert.That(Pass(100f)[SiegeEvent.ScoutComes], Is.Zero);
            Scouted();
            siege.Scout.Gone = true;
            Assert.That(Pass(60f)[SiegeEvent.ScoutComes], Is.Zero, "only one");
        }

        [Test]
        public void AScoutLeftAloneTellsOfTheTraps()
        {
            foreach (int x in new[] { -2, 0, 2 }) world.Set(middle + new Cell(x, 0, 3), Block.Spikes);
            Enemy scout = Scouted();
            float nearest = 99f;
            var seen = Pass(130f, () => siege.Scout == null, () => nearest = Math.Min(nearest, Math.Abs(scout.Body.X - body.X) + Math.Abs(scout.Body.Z - body.Z)));
            Assert.That((seen[SiegeEvent.ScoutHasSeen], seen[SiegeEvent.ScoutFlees], seen[SiegeEvent.ScoutReports]), Is.EqualTo((1, 1, 1)));
            Assert.That(siege.Learnt, Is.EqualTo(new[] { Way.Spikes }));
            Assert.That(siege.Knows(Way.Spikes), Is.EqualTo(1));
            Assert.That(nearest, Is.GreaterThan(8f));
        }

        [Test]
        public void AScoutIsScaredOffAndTellsNothing()
        {
            Enemy scout = Scouted();
            Pass(60f, () => scout.Watch > 3f);
            Assert.That(scout.Watch, Is.GreaterThan(3f));
            body.MoveTo(new Cell((int)scout.Body.X - 5, middle.Y, (int)scout.Body.Z));
            var seen = Pass(30f, () => siege.Scout == null);
            Assert.That((seen[SiegeEvent.ScoutFlees], seen[SiegeEvent.ScoutReports]), Is.EqualTo((1, 0)));
            Assert.That(siege.Scout, Is.Null);
            Assert.That(Enum.GetValues(typeof(Way)).Cast<Way>().Sum(w => siege.Knows(w)), Is.Zero);
        }

        [Test]
        public void ADeadScoutTakesALessonAlong()
        {
            siege.Teach(Way.Walls, 2);
            siege.Teach(Way.Blade, 1);
            Enemy scout = Scouted();
            int iron = run.Count(Block.Iron);
            siege.Harm(scout, 100f, Way.Blade);
            Assert.That(Pass(0.1f)[SiegeEvent.ScoutDies], Is.EqualTo(1));
            Assert.That(siege.Knows(Way.Walls), Is.EqualTo(1));
            Assert.That(siege.Forgot, Is.EqualTo(new[] { Way.Walls }));
            Assert.That(run.Count(Block.Iron), Is.EqualTo(iron + 2));
        }

        [Test]
        public void ScoutsFindTheirWayBelow([Range(1, 4)] int seed)
        {
            world = Generator.Create(seed);
            run = new Run(world);
            siege = new Siege(run);
            Cell room = world.Hearth + new Cell(-14, -30, 6);
            for (int i = 0; i < 14; i++)
            for (int y = 0; y < 3; y++) world.Set(room + new Cell(i, y, 0), Block.Air);
            for (int i = -1; i < 15; i++) world.Set(room + new Cell(i, -1, 0), Block.Stone);
            body = new Body(world, room);
            siege.Skip(Siege.DayLength * 6.2f, 1);
            Assert.That(Pass(40f, () => siege.Scout != null)[SiegeEvent.ScoutComes], Is.EqualTo(1));
            var seen = Pass(160f, () => siege.Scout == null);
            TestContext.WriteLine($"seed {seed}: seen {seen[SiegeEvent.ScoutHasSeen]}, fled {seen[SiegeEvent.ScoutFlees]}, reports {seen[SiegeEvent.ScoutReports]}");
            Assert.That(siege.Scout, Is.Null, "it does not stay for ever");
        }

        [Test]
        public void ASaveKeepsTheMemoryAndTheShields()
        {
            siege.Teach(Way.Missiles, 2);
            siege.Teach(Way.Spikes, 1);
            siege.Begin();
            Pass(60f, () => siege.Enemies.Count(e => e.Shield > 0f) > 1);
            float[] shields = siege.Enemies.Select(e => e.Shield).ToArray();
            Assert.That(shields.Count(s => s > 0f), Is.GreaterThan(1));
            Siege again = Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes()).Siege;
            Assert.That(again.Enemies.Select(e => e.Shield), Is.EqualTo(shields));
            Assert.That((again.Knows(Way.Missiles), again.Knows(Way.Spikes), again.Knows(Way.Blade)), Is.EqualTo((2, 1, 0)));
        }

        [Test]
        public void APreparedHordeCanBeBeaten([Values(Hero.Warrior, Hero.Archer, Hero.Mage, Hero.Sapper)] Hero hero)
        {
            int won = 0, plain = 0;
            foreach (int seed in new[] { 1, 2 })
            foreach (bool taught in new[] { false, true })
            {
                World land = Generator.Create(seed, 96);
                var life = new Run(land);
                life.Become(hero);
                life.Give(Block.Iron, 40);
                life.Give(Block.Timber, 20);
                life.Craft(Recipe.IronPick);
                life.Craft(Recipe.IronWeapon);
                var horde = new Siege(life);
                var defender = new Body(land, Generator.SpawnCell(land));
                horde.Skip(Siege.DayLength * 4.1f, 1);
                if (taught)
                {
                    horde.Teach(hero == Hero.Warrior ? Way.Blade : hero == Hero.Sapper ? Way.Powder : Way.Missiles, 2);
                    horde.Teach(Way.Walls, 1);
                }
                horde.Begin();
                Defence.Fight(life, horde, defender, 400f);
                bool good = life.State == RunState.Playing && !horde.Attacked;
                TestContext.WriteLine($"{hero} seed {seed} taught {taught}: {(good ? "won" : "lost")} health {life.Health:0} left {horde.Left}");
                if (good && taught) won++;
                if (good && !taught) plain++;
            }
            TestContext.WriteLine($"{hero}: plain {plain}/2, taught {won}/2");
            Assert.That(won, Is.GreaterThan(0));
        }
    }
}
