using System;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    /// <summary>Strength, rolling, guarding, parrying, poise and keeping an enemy in view.</summary>
    public class DuelTests
    {
        const float Tick = 1f / 30f;

        Run run;
        Siege siege;
        Body body;
        Cell floor;

        /// <summary>An empty hall under the ground, with the player at its near end looking along Z.</summary>
        [SetUp]
        public void Hall()
        {
            World world = Generator.Create(3, 96);
            run = new Run(world);
            siege = new Siege(run);
            floor = new Cell(30, 60, 20);
            for (int x = -5; x <= 5; x++)
            for (int z = -3; z <= 26; z++)
            for (int y = -1; y <= 6; y++) world.Set(floor + new Cell(x, y, z), y < 0 ? Block.Stone : Block.Air);
            body = new Body(world, floor);
            body.Step(0f, 0f, false, Tick);
        }

        Enemy Put(EnemyKind kind, int away)
        {
            EnemyInfo info = EnemyInfo.Of(kind);
            var enemy = new Enemy(kind, new Body(run.World, floor + new Cell(0, 0, away), info.HalfWidth, info.Height)) { Guard = true };
            siege.Put(enemy);
            return enemy;
        }

        bool Happened(SiegeEvent what) => siege.Events.Any(e => e.what == what);

        /// <summary>Lets time pass until something is so; before every tick something can be done.</summary>
        bool Until(Func<bool> so, float limit = 5f, Action each = null)
        {
            for (float t = 0f; t < limit; t += Tick)
            {
                each?.Invoke();
                siege.Tick(Tick, body);
                if (so()) return true;
            }
            return false;
        }

        [Test]
        public void ABlowIsDrawnBackBeforeItFalls()
        {
            Enemy brute = Put(EnemyKind.Brute, 2);
            Assert.That(Until(() => brute.Windup > 0f));
            float seconds = 0f, health = run.Health;
            Assert.That(Until(() => run.Health < health - 5f, 2f, () => seconds += Tick));
            Assert.That(seconds, Is.EqualTo(Duels.Wind(EnemyKind.Brute)).Within(0.1f));
        }

        [Test]
        public void WhoStepsAwayInTimeIsNotHit()
        {
            Enemy brute = Put(EnemyKind.Brute, 2);
            Assert.That(Until(() => brute.Windup > 0f));
            body.MoveTo(floor + new Cell(4, 0, -2));
            Assert.That(Until(() => brute.Windup <= 0f));
            Assert.That(Happened(SiegeEvent.EnemyStrikes), Is.False);
        }

        [Test]
        public void ARollGoesItsLengthAndCostsStrength()
        {
            Assert.That(siege.Roll(body, 0f, 1f));
            Assert.That(siege.Stamina, Is.EqualTo(Duels.MaxStamina - Duels.RollCost).Within(0.01f));
            float from = body.Z;
            while (siege.Rolling)
            {
                body.Step(siege.RollX, siege.RollZ, false, Tick);
                siege.Tick(Tick, body);
            }
            Assert.That(body.Z - from, Is.EqualTo(Duels.RollLength).Within(0.3f));
        }

        [Test]
        public void NothingHitsInTheMiddleOfARoll()
        {
            Enemy brute = Put(EnemyKind.Brute, 2);
            Assert.That(Until(() => brute.Windup > 0f && brute.Windup < 0.15f));
            Assert.That(siege.Roll(body, 1f, 0f));
            float health = run.Health;
            Assert.That(Until(() => Happened(SiegeEvent.Dodges), 0.4f));
            Assert.That(run.Health, Is.GreaterThan(health - 0.5f));
        }

        [Test]
        public void DeathInARollIsTheEnd()
        {
            siege.Roll(body, 0f, 1f);
            run.Damage(1000f);
            for (int i = 0; i < 60; i++) siege.Tick(Tick, body);
            Assert.That(run.State, Is.EqualTo(RunState.Lost));
            Assert.That(siege.Roll(body, 0f, 1f), Is.False);
        }

        [Test]
        public void AGuardKeepsOffMostOfABlowFromTheFrontOnly()
        {
            float Blow(float look)
            {
                Hall();
                Put(EnemyKind.Brute, 2);
                float before = run.Health;
                Assert.That(Until(() => Happened(SiegeEvent.EnemyStrikes), 5f, () => siege.Guard(true, 0f, look)));
                return before - run.Health;
            }
            float front = Blow(1f), back = Blow(-1f);
            Assert.That(front, Is.EqualTo(back * (1f - Duels.GuardKeeps)).Within(0.5f));
        }

        [Test]
        public void WithoutStrengthTheGuardBreaks()
        {
            Put(EnemyKind.Brute, 2);
            int broken = 0;
            Until(() => false, 12f, () =>
            {
                if (Happened(SiegeEvent.GuardBreaks)) broken++;
                run.Rest(100f, 0f);
                siege.Guard(true, 0f, 1f);
            });
            Assert.That(broken, Is.GreaterThan(0));
        }

        [Test]
        public void AParryLeavesTheEnemyOpen()
        {
            Enemy brute = Put(EnemyKind.Brute, 2);
            Assert.That(Until(() => brute.Windup > 0f && brute.Windup < 0.1f));
            float health = run.Health;
            Assert.That(siege.Parry(0f, 1f));
            Assert.That(Until(() => Happened(SiegeEvent.Parries), 0.3f));
            Assert.That(run.Health, Is.GreaterThan(health - 0.5f));
            Assert.That(brute.Open);
            Assert.That(Until(() => brute.Reel <= 0f, 3f));
            Assert.That(brute.Open, Is.False);
        }

        [Test]
        public void AParryTooEarlyDoesNotHelp()
        {
            Enemy brute = Put(EnemyKind.Brute, 2);
            Assert.That(Until(() => brute.Windup > 0.5f));
            Assert.That(siege.Parry(0f, 1f));
            Assert.That(Until(() => Happened(SiegeEvent.EnemyStrikes), 1f));
        }

        [Test]
        public void EnoughBlowsMakeABruteReel()
        {
            Enemy brute = Put(EnemyKind.Brute, 2);
            int blows = 0;
            Assert.That(Until(() => brute.Reel > 0f, 8f, () =>
            {
                run.Rest(100f, 0f);
                if (siege.Strike(body.X, body.Y + Body.EyeHeight, body.Z, 0f, -0.2f, 0.98f)) blows++;
            }));
            Assert.That(blows, Is.GreaterThan(2));
            Assert.That(brute.Windup, Is.Zero);
            Assert.That(brute.Health, Is.GreaterThan(0f));
        }

        [Test]
        public void ATurretMakesNobodyReel()
        {
            Enemy brute = Put(EnemyKind.Brute, 8);
            run.World.Set(floor + new Cell(3, 0, 4), Block.Turret);
            bool reeled = false, hurt = false;
            Until(() =>
            {
                reeled |= Happened(SiegeEvent.EnemyReels);
                hurt |= Happened(SiegeEvent.BoltHits) || Happened(SiegeEvent.EnemyHurt);
                return false;
            }, 20f, () => { brute.Health = 1000f; run.Rest(100f, 0f); });
            Assert.That(hurt, "the turret shoots");
            Assert.That(reeled, Is.False);
        }

        [Test]
        public void BlowsTakeStrengthThatComesBack()
        {
            int blows = 0;
            Until(() => false, 8f, () => { if (siege.Strike(body.X, body.Y + Body.EyeHeight, body.Z, 0f, 0f, 1f)) blows++; });
            Assert.That(siege.Stamina, Is.LessThan(10f));
            Assert.That(blows, Is.InRange(10, 16));
            Until(() => false, 6f);
            Assert.That(siege.Stamina, Is.EqualTo(Duels.MaxStamina));
        }

        [Test]
        public void TheArmDoesNotRiseForABlowThatCannotFall()
        {
            Assert.That(siege.Fit);
            siege.Roll(body, 0f, 1f);
            Assert.That(siege.Fit, Is.False, "in a roll");
            Assert.That(Until(() => !siege.Rolling));
            Assert.That(siege.Fit);
            siege.Parry(0f, 1f);
            Assert.That(siege.Fit, Is.False, "in a parry");
            Assert.That(Until(() => siege.Able, 1f));
            Enemy crawler = Put(EnemyKind.Crawler, 12);
            crawler.Health = 1e6f;
            while (siege.Stamina > 0f) siege.Sprint(body, Tick);
            Assert.That(siege.Fit, Is.EqualTo(Duels.Cost(siege.Armed) <= 0f), "breathless");
        }

        [Test]
        public void RunningTiresOnlyInAFight()
        {
            Assert.That(siege.Sprint(body, 1f));
            Assert.That(siege.Stamina, Is.EqualTo(Duels.MaxStamina));
            Put(EnemyKind.Brute, 6);
            Assert.That(siege.Sprint(body, 1f));
            Assert.That(siege.Stamina, Is.EqualTo(Duels.MaxStamina - Duels.SprintCost).Within(0.01f));
        }

        [Test]
        public void TheOneInViewIsKeptUntilItDies()
        {
            Enemy brute = Put(EnemyKind.Brute, 8);
            Put(EnemyKind.Crawler, 20);
            Assert.That(siege.Lock(body.X, body.Y + Body.EyeHeight, body.Z, 0f, 0f, 1f));
            Assert.That(siege.Locked, Is.SameAs(brute));
            siege.Tick(Tick, body);
            Assert.That(siege.Locked, Is.SameAs(brute));
            brute.Health = 0f;
            siege.Tick(Tick, body);
            siege.Tick(Tick, body);
            Assert.That(siege.Locked, Is.Null);
        }

        [Test]
        public void EverybodyDrawsBackNoLongerThanItRests([Values] EnemyKind kind) =>
            Assert.That(Duels.Wind(kind), Is.LessThan(EnemyInfo.Of(kind).Every));
    }
}
