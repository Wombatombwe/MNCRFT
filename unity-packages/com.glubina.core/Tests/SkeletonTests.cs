using System;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    /// <summary>The skeleton warrior, and the arena in which he is fought.</summary>
    public class SkeletonTests
    {
        const float Tick = 1f / 30f;

        Run run;
        Siege siege;
        Body body;
        Enemy Foe => siege.Enemies[0];

        [SetUp]
        public void Yard()
        {
            World world = Arena.Build();
            run = new Run(world);
            siege = new Siege(run);
            siege.Train();
            body = new Body(world, Arena.Entry(world));
            siege.Challenge(EnemyKind.Skeleton, 1, body);
            body.Step(0f, 0f, false, Tick);
        }

        bool Happened(SiegeEvent what) => siege.Events.Any(e => e.what == what);

        bool Until(Func<bool> so, float limit = 20f, Action each = null)
        {
            for (float t = 0f; t < limit; t += Tick)
            {
                each?.Invoke();
                siege.Tick(Tick, body);
                body.Step(0f, 0f, false, Tick);
                if (so()) return true;
            }
            return false;
        }

        void LookAtHim(out float x, out float z)
        {
            x = Foe.Body.X - body.X;
            z = Foe.Body.Z - body.Z;
        }

        [Test]
        public void TheYardIsFlatWalledAndLit()
        {
            World world = run.World;
            Cell middle = Arena.Middle(world);
            for (int x = -Arena.Half + 1; x < Arena.Half; x++)
            for (int z = -Arena.Half + 1; z < Arena.Half; z++)
            {
                Cell c = middle + new Cell(x, 0, z);
                Assert.That(world.Bears(c) && !world.IsSolid(c) && !world.IsSolid(c.Up), $"{x} {z}");
                Assert.That(world.Top(c.X, c.Z), Is.EqualTo(c.Y), $"{x} {z}");
                Assert.That(run.LightAt(c), Is.GreaterThan(Run.DarkBelow));
            }
            for (int along = -Arena.Half; along <= Arena.Half; along++)
            for (int y = 0; y < 4; y++)
                Assert.That(world.IsSolid(middle + new Cell(along, y, Arena.Half + 1)) && world.IsSolid(middle + new Cell(-Arena.Half - 1, y, along)));
        }

        [Test]
        public void HeComesAndStrikesWithMoreThanOneRhythm()
        {
            var seen = new System.Collections.Generic.HashSet<int>();
            Assert.That(Until(() =>
            {
                seen.Add(Foe.Stroke);
                run.Refresh();
                return seen.Contains(Stroke.Slash) && seen.Contains(Stroke.Backhand) && seen.Contains(Stroke.Heavy);
            }, 60f));
            Assert.That(Stroke.Of(Stroke.Heavy).Wind, Is.GreaterThan(Stroke.Of(Stroke.Slash).Wind * 1.5f));
        }

        [Test]
        public void ABlowFallsWhenItsWindIsOver()
        {
            Assert.That(Until(() => Foe.Stroke != 0));
            float wind = Stroke.Of(Foe.Stroke).Wind, seconds = 0f, flash = 0f, health = run.Health;
            Assert.That(Until(() => run.Health < health, 2f, () =>
            {
                seconds += Tick;
                if (Happened(SiegeEvent.BladeFlashes)) flash = seconds;
            }));
            Assert.That(seconds, Is.EqualTo(wind).Within(0.1f));
            Assert.That(seconds - flash, Is.EqualTo(Stroke.Flash).Within(0.1f));
        }

        [Test]
        public void AParryOpensHim([Values(Stroke.Slash, Stroke.Heavy)] int stroke)
        {
            bool pushed = false;
            float health = run.Health;
            Assert.That(Until(() => Foe.Open, 60f, () =>
            {
                LookAtHim(out float x, out float z);
                if (Foe.Stroke == stroke && Foe.Windup > 0f && Foe.Windup < 0.12f && !pushed) pushed = siege.Parry(x, z);
                if (Foe.Stroke != stroke)
                {
                    // All others are let through without harm.
                    run.Refresh();
                    health = run.Health;
                    pushed = false;
                }
            }));
            Assert.That(run.Health, Is.EqualTo(health));
            Assert.That(Foe.Stroke, Is.Zero);
            Assert.That(Foe.Reel, Is.GreaterThan(Duels.OpenTime - 0.2f));
            float open = 0f;
            Assert.That(Until(() => Foe.Reel <= 0f, 3f, () => open += Tick));
            Assert.That(open, Is.EqualTo(Duels.OpenTime).Within(0.15f));
        }

        [Test]
        public void WhoStepsAsideLateIsNotHitByTheHeavyBlow()
        {
            bool stepped = false, struck = false;
            Assert.That(Until(() => stepped && Foe.Stroke != Stroke.Heavy, 60f, () =>
            {
                if (stepped) struck |= Happened(SiegeEvent.EnemyStrikes);
                else run.Refresh();
                if (stepped || Foe.Stroke != Stroke.Heavy || Foe.Windup <= 0f || Foe.Windup > Stroke.Aimed) return;
                stepped = true;
                body.MoveTo(body.Feet + new Cell(Math.Abs(Foe.FaceX) > 0.7f ? 0 : 2, 0, Math.Abs(Foe.FaceX) > 0.7f ? 2 : 0));
            }));
            Assert.That(struck, Is.False);
        }

        [Test]
        public void WithoutABlowHeCirclesInReachAndStaysInTheYard()
        {
            float moved = 0f, x = Foe.Body.X, z = Foe.Body.Z;
            Cell middle = Arena.Middle(run.World);
            Until(() =>
            {
                run.Refresh();
                if (Foe.Stroke == 0) moved += Math.Abs(Foe.Body.X - x) + Math.Abs(Foe.Body.Z - z);
                x = Foe.Body.X;
                z = Foe.Body.Z;
                Assert.That(Math.Abs(x - middle.X - 0.5f) < Arena.Half + 0.5f && Math.Abs(z - middle.Z - 0.5f) < Arena.Half + 0.5f);
                return false;
            }, 40f);
            Assert.That(moved, Is.GreaterThan(8f));
        }

        [Test]
        public void AFightBeginsAnewAfterDeathAndAfterVictory()
        {
            run.Lose();
            siege.Challenge(EnemyKind.Skeleton, 2, body);
            Assert.That(run.State, Is.EqualTo(RunState.Playing));
            Assert.That(run.Health, Is.EqualTo(run.HealthLimit));
            Assert.That(siege.Enemies.Count, Is.EqualTo(2));
            foreach (Enemy enemy in siege.Enemies.ToArray()) enemy.Health = 0f;
            Until(() => siege.Enemies.Count == 0, 1f);
            siege.Challenge(EnemyKind.Brute, 1, body);
            Assert.That(Foe.Kind, Is.EqualTo(EnemyKind.Brute));
            Assert.That(body.Feet, Is.EqualTo(Arena.Entry(run.World)));
        }

        [Test]
        public void EveryoneStandsInTheYardNotInItsWall()
        {
            siege.Challenge(EnemyKind.Skeleton, Arena.Most, body);
            Assert.That(siege.Enemies.Count, Is.EqualTo(Arena.Most));
            foreach (Enemy enemy in siege.Enemies)
                Assert.That(!run.World.IsSolid(enemy.Body.Feet) && !run.World.IsSolid(enemy.Body.Feet.Up) && run.World.Bears(enemy.Body.Feet), enemy.Body.Feet.ToString());
        }

        [Test]
        public void AtAnEdgeHeWaitsAndDoesNotFallIn()
        {
            // A ditch between the two, too wide to step over.
            Cell middle = Arena.Middle(run.World);
            for (int x = -Arena.Half; x <= Arena.Half; x++)
            for (int z = -1; z <= 1; z++)
            for (int y = -4; y < 0; y++) run.World.Set(middle + new Cell(x, y, z), Block.Air);
            body.MoveTo(middle + new Cell(0, 0, -3));
            Foe.Body.MoveTo(middle + new Cell(0, 0, 3));
            float ground = Foe.Body.Y;
            Foe.Rest = 0f;
            int flips = 0;
            float turns = Foe.Turns;
            Until(() =>
            {
                if (Foe.Turns != turns) flips++;
                turns = Foe.Turns;
                Assert.That(Foe.Body.Y, Is.GreaterThan(ground - 0.5f));
                return false;
            }, 4f);
            Assert.That(flips, Is.LessThan(8));
        }

        [Test]
        public void NothingElseHappensInTraining()
        {
            float clock = siege.Clock;
            siege.Challenge(EnemyKind.Skeleton, 0, body);
            Until(() => false, 30f);
            Assert.That(siege.Clock, Is.EqualTo(clock));
            Assert.That(siege.Enemies, Is.Empty);
            Assert.That(siege.Attacked, Is.False);
        }

        [Test]
        public void OthersCanBeFoughtThereToo([Values(EnemyKind.Crawler, EnemyKind.Brute, EnemyKind.Wolf, EnemyKind.Stump, EnemyKind.Shardling, EnemyKind.Skeleton)] EnemyKind kind)
        {
            siege.Challenge(kind, 1, body);
            Assert.That(Until(() => run.Health < run.HealthLimit, 20f));
        }
    }
}
