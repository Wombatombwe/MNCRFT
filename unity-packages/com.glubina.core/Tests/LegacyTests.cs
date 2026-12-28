using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class LegacyTests
    {
        const float Tick = 0.05f;

        static readonly Unlock[] All = (Unlock[])Enum.GetValues(typeof(Unlock));

        static (Run run, Siege siege, Body body) Camp(int seed = 4)
        {
            World world = Generator.Create(seed, 96);
            var run = new Run(world);
            return (run, new Siege(run), new Body(world, Generator.SpawnCell(world)));
        }

        static void Fly(Siege siege, Body body)
        {
            for (int i = 0; i < 200 && siege.Missiles.Count > 0; i++) siege.Tick(Tick, body);
            Assert.That(siege.Missiles, Is.Empty);
        }

        [Test]
        public void ShardsGrowWithSuccess()
        {
            Assert.That(All.Length, Is.EqualTo(Legacy.Count));
            Assert.That(Legacy.Worth(0, 0f, false, false), Is.Zero);
            Assert.That(Legacy.Worth(0, 47f, false, false), Is.EqualTo(4));
            Assert.That(Legacy.Worth(1, 0f, false, false), Is.EqualTo(10));
            Assert.That(Legacy.Worth(2, 0f, false, false), Is.EqualTo(22));
            Assert.That(Legacy.Worth(3, 120f, true, true), Is.GreaterThan(Legacy.Worth(3, 120f, true, false)));
        }

        [Test]
        public void ThingsAreBoughtOnceAndNotOnCredit()
        {
            var legacy = new Legacy();
            legacy.Finish(59, false);
            Assert.That(legacy.Buy(Unlock.Sapper), Is.False);
            Assert.That(legacy.Open(Hero.Sapper), Is.False);
            legacy.Finish(1, true);
            Assert.That(legacy.Buy(Unlock.Sapper), Is.True);
            Assert.That((legacy.Shards, legacy.Runs, legacy.Wins), Is.EqualTo((0, 2, 1)));
            Assert.That(legacy.Open(Hero.Sapper), Is.True);
            legacy.Finish(1000, false);
            Assert.That(legacy.Buy(Unlock.Sapper), Is.False);
            Assert.That(legacy.Shards, Is.EqualTo(1000));
            foreach (Unlock unlock in All)
            {
                for (int i = legacy.Level(unlock); i < Legacy.Limit(unlock); i++) Assert.That(legacy.Buy(unlock), Is.True, unlock.ToString());
                Assert.That(legacy.Price(unlock), Is.Null);
            }
        }

        [Test]
        public void ARunStartsWithWhatWasBought()
        {
            var (plain, _, _) = Camp();
            Assert.That(plain.Begin(Hero.Warrior, false, new Legacy()), Is.True);
            Assert.That((plain.Health, plain.Oil, plain.PickTier, plain.WeaponTier), Is.EqualTo((Run.MaxHealth, Run.MaxOil, 0, 0)));
            Assert.That(plain.Begin(Hero.Warrior, true, new Legacy()), Is.False);
            Assert.That(plain.Begin(Hero.Sapper, false, new Legacy()), Is.False);

            var (run, siege, body) = Camp();
            Assert.That(run.Begin(Hero.Warrior, true, Defence.Rich(All)), Is.True);
            Assert.That((run.Health, run.Oil, run.PickTier, run.WeaponTier, run.Second), Is.EqualTo((130f, 240f, 1, 1, true)));
            Assert.That(run.Count(Block.Torch), Is.EqualTo(plain.Count(Block.Torch) + 8));
            Assert.That(run.Count(Block.Support), Is.EqualTo(plain.Count(Block.Support) + 6));
            Assert.That(siege.Owed, Is.EqualTo(1), "one perk at the start");
            run.Take(Perks.Offer(run)[0]);
            Assert.That(siege.Owed, Is.Zero);

            Run after = Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes()).Run;
            Assert.That((after.HealthLimit, after.OilLimit, after.Second, after.WeaponTier), Is.EqualTo((run.HealthLimit, run.OilLimit, true, 1)));
        }

        [Test]
        public void TheFileSurvivesDamage()
        {
            string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                var slot = new LegacySlot(folder);
                Assert.That(slot.Read(out string problem), Is.Null);
                Assert.That(problem, Is.Null);
                Legacy legacy = Defence.Rich(Unlock.Sapper, Unlock.Toughness);
                slot.Write(legacy);
                legacy.Finish(7, true);
                slot.Write(legacy);
                Legacy read = slot.Read(out _);
                Assert.That((read.Shards, read.Runs, read.Wins, read.Level(Unlock.Toughness)), Is.EqualTo((legacy.Shards, 2, 1, 3)));

                string file = Path.Combine(folder, "legacy.save");
                byte[] bytes = File.ReadAllBytes(file);
                bytes[bytes.Length - 3] ^= 1;
                File.WriteAllBytes(file, bytes);
                Assert.That(slot.Read(out _).Runs, Is.EqualTo(1), "the spare");
                File.Delete(file + ".bak");
                Assert.That(slot.Read(out problem), Is.Null);
                Assert.That(problem, Is.Not.Null);
                slot.SetAside();
                slot.Write(new Legacy());
                Assert.That(File.ReadAllBytes(file + ".broken"), Is.EqualTo(bytes));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public void TheChargeDigsRockButSparesWhatHoldsTheMine([Values] bool siegeOn)
        {
            var (run, siege, body) = Camp();
            run.Begin(Hero.Sapper, false, Defence.Rich(Unlock.Sapper));
            World world = run.World;
            var feet = new Cell(20, 60, 20);
            for (int x = -5; x <= 5; x++)
            for (int y = -5; y <= 5; y++)
            for (int z = -5; z <= 12; z++) world.Set(feet + new Cell(x, y, z), Block.Stone);
            for (int z = 0; z <= 4; z++)
            for (int y = 0; y <= 2; y++) world.Set(feet + new Cell(0, y, z), Block.Air);
            Cell wall = feet + new Cell(0, 1, 5);
            world.Set(wall + new Cell(1, 0, 0), Block.Support);
            world.Set(wall + new Cell(-1, 0, 0), Block.Slate);
            world.Set(wall + new Cell(0, 0, 1), Block.Iron);
            body.MoveTo(feet);
            if (siegeOn) siege.Begin();
            Assert.That(siege.Special(body, 0f, 0f, 1f), Is.True);
            Fly(siege, body);
            Assert.That(world.Get(wall), Is.EqualTo(siegeOn ? Block.Stone : Block.Air));
            Assert.That(world.Get(wall + new Cell(1, 0, 0)), Is.EqualTo(Block.Support));
            Assert.That(world.Get(wall + new Cell(-1, 0, 0)), Is.EqualTo(Block.Slate), "needs an iron pick");
            Assert.That(run.Count(Block.Iron), Is.EqualTo(siegeOn ? 0 : 1));
            Assert.That(run.Count(Block.Stone), siegeOn ? Is.Zero : Is.GreaterThan(10));
        }

        [Test]
        public void TheChargeSparesTheCamp()
        {
            var (run, siege, body) = Camp();
            run.Begin(Hero.Sapper, false, Defence.Rich(Unlock.Sapper));
            int changed = 0;
            run.World.Changed += (c, old, now) => changed++;
            body.MoveTo(run.World.Hearth + new Cell(2, 0, 0));
            siege.Special(body, 0f, -1f, 0f);
            Fly(siege, body);
            Assert.That(changed, Is.Zero);
        }

        [Test]
        public void ABombHurtsAGroup()
        {
            var (run, siege, body) = Camp();
            run.Begin(Hero.Sapper, false, Defence.Rich(Unlock.Sapper));
            siege.Begin();
            var far = new Body(run.World, Generator.SpawnCell(run.World));
            for (int i = 0; i < 1200 && siege.Enemies.Count < 2; i++) siege.Tick(Tick, far);
            Cell feet = run.World.Hearth + new Cell(6, 0, -3);
            for (int x = -2; x <= 2; x++)
            for (int z = 0; z <= 7; z++)
            for (int y = -1; y < 3; y++) run.World.Set(feet + new Cell(x, y, z), y < 0 ? Block.Stone : Block.Air);
            body.MoveTo(feet);
            Enemy[] two = siege.Enemies.Take(2).ToArray();
            two[0].Body.MoveTo(feet + new Cell(0, 0, 5));
            two[1].Body.MoveTo(feet + new Cell(1, 0, 5));
            siege.Strike(body.X, body.Y + Body.EyeHeight, body.Z, 0f, -0.1f, 0.995f);
            Fly(siege, body);
            Assert.That(two[0].Health, Is.LessThan(two[0].Info.Health));
            Assert.That(two[1].Health, Is.LessThan(two[1].Info.Health));
        }

        [Test]
        public void SecondWeaponsAndTheSapperBeatTheFirstWave([Range(1, 3)] int seed, [Values] Hero hero)
        {
            var (run, siege, body) = Camp(seed);
            Assert.That(run.Begin(hero, hero != Hero.Sapper, Defence.Rich(Unlock.Sapper, Unlock.Hammer, Unlock.Crossbow, Unlock.Wand)), Is.True);
            siege.Begin();
            Defence.Fight(run, siege, body, 240f);
            Assert.That(run.State, Is.EqualTo(RunState.Playing), $"health {run.Health}, hearth {siege.Hearth}");
            Assert.That(siege.Beaten, Is.EqualTo(1), $"left {siege.Left}");
        }
    }
}
