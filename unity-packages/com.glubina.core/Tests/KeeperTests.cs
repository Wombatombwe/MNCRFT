using System;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class KeeperTests
    {
        const float Tick = Duel.Tick;

        static (Run run, Siege siege, Body body) Hall(int seed = 3, Hero hero = Hero.Warrior, int away = 9)
        {
            World world = Generator.Create(seed, 96);
            var run = new Run(world);
            run.Become(hero);
            return (run, new Siege(run), new Body(world, world.Heart + new Cell(0, 0, -away)));
        }

        static void Wait(Siege siege, Body body, Func<bool> done, float limit = 30f)
        {
            for (float t = 0f; t < limit && !done(); t += Tick) siege.Tick(Tick, body);
        }

        static void Wake(Siege siege, Body body, World world)
        {
            body.MoveTo(world.Heart + new Cell(0, 0, -6));
            siege.Tick(Tick, body);
            Assert.That(siege.Keeper, Is.Not.Null);
        }

        static void Outfit(Run run, int tier)
        {
            for (int i = 0; i < tier * 5; i++)
            {
                foreach (Block block in new[] { Block.Iron, Block.Crystal, Block.Timber })
                {
                    var c = new Cell(1, 60, 1);
                    run.World.Set(c, block);
                    run.Mine(c, 100f);
                }
                run.Craft(Recipe.IronPick);
                run.Craft(Recipe.IronWeapon);
            }
            if (tier < 2) return;
            for (int i = 0; i < 10; i++)
            {
                run.World.Set(new Cell(1, 60, 1), i % 2 == 0 ? Block.Crystal : Block.Timber);
                run.Mine(new Cell(1, 60, 1), 100f);
            }
            run.Craft(Recipe.CrystalPick);
            run.Craft(Recipe.CrystalWeapon);
        }

        [Test]
        public void TheHallIsClosedLitAndNeverFalls([Range(1, 4)] int seed)
        {
            var (run, siege, body) = Hall(seed);
            World world = run.World;
            for (int x = -9; x <= 9; x += 3)
            for (int z = -9; z <= 9; z += 3)
            {
                if (x * x + z * z > 90 || (x == 0 && z == 0)) continue;
                Cell c = world.Heart + new Cell(x, 0, z);
                Assert.That(world.Get(c), Is.EqualTo(Block.Air));
                Assert.That(world.Get(c.Down), Is.EqualTo(Block.Vault));
                Assert.That(run.Light.Level(c), Is.GreaterThanOrEqualTo(Run.DarkBelow));
                while (world.Get(c) == Block.Air) c = c.Up;
                Assert.That(world.Get(c), Is.EqualTo(Block.Vault), "roof");
            }
            world.Set(world.Heart + new Cell(0, Generator.HallHeight, 0), Block.Air);
            for (int i = 0; i < 100; i++) run.Tick(Tick, body.Feet);
            Assert.That(world.Get(world.Heart + new Cell(2, Generator.HallHeight, 0)), Is.EqualTo(Block.Vault));
        }

        [Test]
        public void HeWakesNearTheHeartAndSleepsWhenThePlayerLeaves()
        {
            var (run, siege, body) = Hall();
            Wait(siege, body, () => false, 1f);
            Assert.That(siege.Keeper, Is.Null);
            Wake(siege, body, run.World);
            float clock = siege.Clock;
            Wait(siege, body, () => siege.Act != KeeperAct.Rise);
            Assert.That(siege.Clock, Is.EqualTo(clock), "the days stand still");
            body.MoveTo(Generator.SpawnCell(run.World));
            siege.Tick(Tick, body);
            Assert.That(siege.Keeper, Is.Null);
            Assert.That(siege.Enemies, Is.Empty);
            siege.Tick(Tick, body);
            Assert.That(siege.Clock, Is.GreaterThan(clock));
        }

        [Test]
        public void JumpingAvoidsTheSlam([Values] bool jump)
        {
            var (run, siege, body) = Hall();
            Wake(siege, body, run.World);
            float health = run.Health;
            for (float t = 0f; t < 40f; t += Tick)
            {
                // Stay right beside him, so that he slams.
                if (siege.Act == KeeperAct.Walk) body.MoveTo(siege.Keeper.Body.Feet + new Cell(3, 0, 0));
                body.Step(0f, 0f, jump && siege.Act == KeeperAct.RaiseArms && siege.ActPart > 0.8f, Tick);
                health = run.Health;
                siege.Tick(Tick, body);
                if (siege.Events.Any(e => e.what == SiegeEvent.KeeperSlams)) break;
            }
            Assert.That(siege.Events.Any(e => e.what == SiegeEvent.KeeperSlams), Is.True);
            Assert.That(run.Health, jump ? Is.EqualTo(health) : Is.EqualTo(health - Siege.KeeperSlamDamage * run.Exposed).Within(0.01f));
        }

        [Test]
        public void FromTheSecondStageHeChargesAndAWallStunsHim([Values(3, 7)] int away)
        {
            var (run, siege, body) = Hall();
            Wake(siege, body, run.World);
            siege.Keeper.Health *= 0.6f;
            float fromX = 0f, fromZ = 0f, ran = 0f;
            for (float t = 0f; t < 40f && siege.Act != KeeperAct.Stunned; t += Tick)
            {
                run.Rest(100f, 0f);
                if (siege.Act == KeeperAct.Walk)
                {
                    int side = siege.Keeper.Body.X > run.World.Heart.X ? -1 : 1;
                    body.MoveTo(siege.Keeper.Body.Feet + new Cell(side * away, 0, 0));
                }
                if (siege.Act == KeeperAct.Crouch) (fromX, fromZ) = (siege.Keeper.Body.X, siege.Keeper.Body.Z);
                siege.Tick(Tick, body);
                if (siege.Act == KeeperAct.Charge) ran = Math.Abs(siege.Keeper.Body.X - fromX) + Math.Abs(siege.Keeper.Body.Z - fromZ);
            }
            Assert.That(ran, Is.GreaterThan(3f), "he really runs");
            Assert.That(siege.Act, Is.EqualTo(KeeperAct.Stunned));
        }

        [Test]
        public void WallsBuiltInTheHallDoNotHoldHim()
        {
            var (run, siege, body) = Hall();
            Wake(siege, body, run.World);
            Cell feet = body.Feet;
            for (int x = -2; x <= 2; x++)
            for (int z = -2; z <= 2; z++)
            for (int y = 0; y < 3; y++)
                if (Math.Max(Math.Abs(x), Math.Abs(z)) == 2) run.World.Set(feet + new Cell(x, y, z), Block.Stone);
            for (float t = 0f; t < 60f && run.Health == Run.MaxHealth; t += Tick) siege.Tick(Tick, body);
            Assert.That(run.Health, Is.LessThan(Run.MaxHealth));
        }

        [Test]
        public void EveryClassCanBeatHim([Values] Hero hero)
        {
            int won = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                var (run, siege, body) = Hall(seed, hero, 6);
                Outfit(run, 2);
                for (int i = 0; i < 4; i++) run.Take(Perks.Offer(run)[0]);
                Duel.Play(run, siege, body, seed, 0.85f);
                if (!run.HeartFree) continue;
                won++;
                Assert.That(siege.Keeper, Is.Null);
                siege.Tick(Tick, body);
                Assert.That(siege.Enemies, Is.Empty, "his guards go with him");
                Assert.That(run.Mine(run.World.Heart, 100f), Is.True);
                Assert.That(run.State, Is.EqualTo(RunState.Won));
            }
            Assert.That(won, Is.GreaterThan(0));
        }

        [Test]
        public void LoadingPutsHimToSleepButRemembersHisDeath()
        {
            var (run, siege, body) = Hall();
            Wake(siege, body, run.World);
            Save Again() => Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes());
            Save loaded = Again();
            Assert.That(loaded.Siege.Keeper, Is.Null);
            Assert.That(loaded.Siege.Enemies, Is.Empty);
            Assert.That(loaded.Run.HeartFree, Is.False);
            run.FreeHeart();
            Assert.That(Again().Run.HeartFree, Is.True);
        }

        [Test]
        public void APlayerCaughtInTheNewHallIsFreed()
        {
            var (run, siege, body) = Hall();
            body.MoveTo(run.World.Heart + new Cell(0, 0, -Generator.HallRadius - 1));
            Save loaded = Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes());
            Assert.That(loaded.Run.World.Get(loaded.Body.Feet), Is.EqualTo(Block.Air));
        }
    }
}
