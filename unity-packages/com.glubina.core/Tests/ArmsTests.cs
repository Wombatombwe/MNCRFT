using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    /// <summary>Tools and weapons of every kind.</summary>
    public class ArmsTests
    {
        const float Tick = 1f / 30f;

        World world;
        Run run;
        Siege siege;
        Body body;
        Cell floor;

        /// <summary>An empty hall under the ground, with the player at its near end looking along Z.</summary>
        [SetUp]
        public void Hall()
        {
            world = Generator.Create(3, 96);
            run = new Run(world);
            siege = new Siege(run);
            floor = new Cell(30, 60, 20);
            for (int x = -5; x <= 5; x++)
            for (int z = -3; z <= 26; z++)
            for (int y = -1; y <= 6; y++) world.Set(floor + new Cell(x, y, z), y < 0 ? Block.Stone : Block.Air);
            body = new Body(world, floor);
        }

        static IEnumerable<ArmKind> Kinds(ArmGroup group) => Enumerable.Range(0, Arms.Kinds).Select(i => (ArmKind)i).Where(k => Arms.GroupOf(k) == group);

        Enemy Put(EnemyKind kind, float away)
        {
            EnemyInfo info = EnemyInfo.Of(kind);
            var enemy = new Enemy(kind, new Body(world, floor + new Cell(0, 0, (int)Math.Round(away)), info.HalfWidth, info.Height));
            siege.Put(enemy);
            return enemy;
        }

        void Hold(ArmKind kind, Ore ore = Ore.Iron)
        {
            Block item = Arms.Of(kind, ore);
            if (run.Count(item) == 0) run.Give(item, 1);
            int place = run.Bag.Find(item);
            if (place >= Bag.Quick) run.Bag.Swap(place, place = 0);
            run.Bag.Chosen = place;
        }

        bool Strike(Enemy at)
        {
            float y = body.Y + Body.EyeHeight, dx = at.Body.X - body.X, dy = at.MiddleY - y, dz = at.Body.Z - body.Z, far = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            return siege.Strike(body.X, y, body.Z, dx / far, dy / far, dz / far);
        }

        /// <summary>Strikes until something is hurt, and returns how much.</summary>
        float Harm(Enemy at, float limit = 6f)
        {
            float full = at.Health;
            for (float t = 0f; t < limit && at.Health >= full; t += Tick)
            {
                Strike(at);
                siege.Tick(Tick, body);
            }
            return full - at.Health;
        }

        [Test]
        public void EveryWeaponHurts([Values] ArmKind kind)
        {
            foreach (Ore ore in Enum.GetValues(typeof(Ore)))
            {
                if (!Arms.Fits(kind, ore)) continue;
                Hall();
                Hold(kind, ore);
                Assert.That(run.Arm, Is.EqualTo((Arm?)new Arm(kind, ore)));
                if (Arms.GroupOf(kind) == ArmGroup.Tool)
                {
                    Enemy near = Put(EnemyKind.Brute, 1.6f);
                    float full = near.Health;
                    Assert.That(siege.Punch(body.X, near.MiddleY, body.Z, 0f, 0f, 1f, out bool struck) && struck);
                    Assert.That(near.Health, Is.LessThan(full), $"{kind} {ore}");
                }
                else Assert.That(Harm(Put(EnemyKind.Brute, Arms.GroupOf(kind) == ArmGroup.Melee ? 1.8f : 4.5f)), Is.GreaterThan(0f), $"{kind} {ore}");
            }
        }

        [Test]
        public void TheyAreMadeOfWhatTheyCost()
        {
            foreach (ArmKind kind in Enum.GetValues(typeof(ArmKind)))
                foreach (Ore ore in Enum.GetValues(typeof(Ore)))
                {
                    Block item = Arms.Of(kind, ore);
                    Assert.That((Arms.KindOf(item), Arms.OreOf(item), Blocks.IsArm(item)), Is.EqualTo((kind, ore, true)));
                    var fresh = new Run(world);
                    Assert.That(fresh.CanSmith(item), Is.False);
                    foreach (var (thing, count) in Arms.Cost(item)) fresh.Give(thing, count);
                    Assert.That(fresh.Smith(item), Is.EqualTo(Arms.Fits(kind, ore)), $"{kind} {ore}");
                    if (!Arms.Fits(kind, ore)) continue;
                    Assert.That((fresh.Count(item), fresh.CanSmith(item)), Is.EqualTo((1, false)));
                }
        }

        [Test]
        public void ADaggerHurtsMostFromBehind()
        {
            Hold(ArmKind.Dagger);
            Enemy front = Put(EnemyKind.Brute, 1.8f);
            (front.FaceX, front.FaceZ) = (0f, -1f);
            float full = front.Health;
            Strike(front);
            float before = full - front.Health;
            front.Health = 0f;
            for (int i = 0; i < 30; i++) siege.Tick(Tick, body);
            Enemy back = Put(EnemyKind.Brute, 1.8f);
            (back.FaceX, back.FaceZ) = (0f, 1f);
            Strike(back);
            Assert.That(full - back.Health, Is.EqualTo(before * Arms.Behind).Within(0.01f));
        }

        [Test]
        public void AMagazineRunsOutAndIsFilled()
        {
            Hold(ArmKind.Revolver);
            Enemy far = Put(EnemyKind.Brute, 9f);
            int shots = 0;
            for (float t = 0f; t < 10f && !siege.Reloading; t += Tick)
            {
                if (Strike(far)) shots++;
                siege.Tick(Tick, body);
            }
            Assert.That(shots, Is.EqualTo(6));
            Assert.That(siege.WeaponRest, Is.GreaterThan(1.5f));
            // What is in the other hand does not wait for it.
            Hold(ArmKind.Pistol);
            Assert.That((siege.Reloading, siege.WeaponRest), Is.EqualTo((false, 0f)));
        }

        [Test]
        public void ABoomerangComesBack()
        {
            Hold(ArmKind.Boomerang);
            Enemy enemy = Put(EnemyKind.Brute, 5f);
            float full = enemy.Health;
            Assert.That(Strike(enemy));
            Assert.That(siege.Thrown);
            float once = 0f;
            for (int i = 0; i < 120 && siege.Thrown; i++)
            {
                siege.Tick(Tick, body);
                if (once == 0f) once = full - enemy.Health;
            }
            Assert.That(siege.Thrown, Is.False);
            Assert.That(full - enemy.Health, Is.GreaterThan(once * 1.9f), "there and back");
        }

        [Test]
        public void AWhipPullsAndAHammerThrows()
        {
            float Moved(ArmKind kind, float away)
            {
                Hall();
                Hold(kind);
                Enemy enemy = Put(EnemyKind.Brute, away);
                float z = enemy.Body.Z;
                Strike(enemy);
                siege.Tick(Tick, body);
                return enemy.Body.Z - z;
            }
            Assert.That(Moved(ArmKind.Whip, 5f), Is.LessThan(-0.05f));
            Assert.That(Moved(ArmKind.Hammer, 2f), Is.GreaterThan(0.05f));
        }

        [Test]
        public void CrystalChillsAndBasaltBurns()
        {
            Hold(ArmKind.Sword, Ore.Crystal);
            Enemy cold = Put(EnemyKind.Brute, 1.8f);
            Strike(cold);
            Assert.That(cold.Chill, Is.GreaterThan(0f));
            Hall();
            Hold(ArmKind.Sword, Ore.Basalt);
            Enemy hot = Put(EnemyKind.Brute, 1.8f);
            Strike(hot);
            Assert.That(hot.Burn, Is.GreaterThan(0f));
            float now = hot.Health;
            for (int i = 0; i < 20; i++) siege.Tick(Tick, body);
            Assert.That(hot.Health, Is.LessThan(now));
        }

        [Test]
        public void EachToolKnowsItsWork()
        {
            var at = floor + new Cell(0, 1, 3);
            float Time(ArmKind kind, Block what)
            {
                Hold(kind);
                world.Set(at, what);
                float time = 0f;
                for (; world.Get(at) != Block.Air && time < 60f; time += 0.02f) run.Mine(at, 0.02f);
                return time;
            }
            Assert.That(Time(ArmKind.Hatchet, Block.Timber), Is.LessThan(Time(ArmKind.Spade, Block.Timber) * 0.6f));
            Assert.That(Time(ArmKind.Spade, Block.Dirt), Is.LessThan(Time(ArmKind.Hatchet, Block.Dirt) * 0.6f));
            Assert.That(Time(ArmKind.Drill, Block.Stone), Is.LessThan(Time(ArmKind.Sledge, Block.Stone)));
        }

        [Test]
        public void ASledgeTakesNineAtOnce()
        {
            Cell wall = floor + new Cell(0, 1, 3);
            for (int x = -2; x <= 2; x++)
            for (int y = 0; y <= 3; y++)
            for (int z = 3; z <= 4; z++) world.Set(floor + new Cell(x, y, z), Block.Stone);
            Hold(ArmKind.Sledge);
            run.Mine(wall, 100f, 4);
            int gone = 0, behind = 0;
            for (int x = -2; x <= 2; x++)
            for (int y = 0; y <= 3; y++)
            {
                if (world.Get(floor + new Cell(x, y, 3)) == Block.Air) gone++;
                if (world.Get(floor + new Cell(x, y, 4)) == Block.Air) behind++;
            }
            Assert.That((gone, behind), Is.EqualTo((9, 0)));
        }

        [Test]
        public void ArmsAreSaved()
        {
            Hold(ArmKind.Halberd, Ore.Gold);
            Hold(ArmKind.Musket, Ore.Copper);
            var save = new Save { Run = run, Body = body, Siege = siege, Slot = run.Bag.Chosen };
            Run after = Save.FromBytes(save.ToBytes()).Run;
            Assert.That((after.Count(Arms.Of(ArmKind.Halberd, Ore.Gold)), after.Count(Arms.Of(ArmKind.Musket, Ore.Copper)), after.Bag.Held), Is.EqualTo((1, 1, Arms.Of(ArmKind.Musket, Ore.Copper))));
        }
    }
}
