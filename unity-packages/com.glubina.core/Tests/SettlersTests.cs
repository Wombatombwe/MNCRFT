using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class SettlersTests
    {
        const float Tick = 0.05f;
        Run run;
        Siege siege;
        Body body;
        World World => run.World;

        [SetUp]
        public void Land() => Land(4);

        void Land(int seed)
        {
            World world = Generator.Create(seed, 160);
            run = new Run(world);
            siege = new Siege(run);
            body = new Body(world, Generator.SpawnCell(world));
        }

        Helper Rescue(Job job)
        {
            Assert.That(siege.Rescue(World.AllSites.First(s => s.Kind == SiteKind.Gnome && s.State != SiteState.Done)), Is.True);
            Helper helper = siege.Helpers[siege.Helpers.Count - 1];
            siege.Assign(helper, job);
            return helper;
        }

        void Pass(float seconds, Action each = null)
        {
            for (float t = 0f; t < seconds; t += Tick)
            {
                run.Rest(999f, 999f);
                run.Tick(Tick, body.Feet);
                siege.Tick(Tick, body);
                each?.Invoke();
            }
        }

        void Reload()
        {
            Save saved = Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes());
            (run, siege, body) = (saved.Run, saved.Siege, saved.Body);
        }

        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        public void AMinerDigsARealMineAndBringsOre(int seed)
        {
            Land(seed);
            Helper miner = Rescue(Job.Miner);
            var kinds = new HashSet<Doing>();
            int brought = 0;
            float jump = 0f, x = miner.X, y = miner.Y, z = miner.Z;
            Pass(660f, () =>
            {
                kinds.Add(miner.Doing);
                brought += siege.Events.Count(e => e.what == SiegeEvent.SettlerBrings);
                jump = Math.Max(jump, Math.Abs(miner.X - x) + Math.Abs(miner.Y - y) + Math.Abs(miner.Z - z));
                (x, y, z) = (miner.X, miner.Y, miner.Z);
            });
            TestContext.WriteLine($"{miner.Mine.Count} cells down to {World.Hearth.Y - miner.Mine.Min(c => c.Y)}, coal {siege.Stored(Block.Coal)} iron {siege.Stored(Block.Iron)} root {siege.Stored(Block.Timber)} stone {siege.Stored(Block.Stone)}, {brought} trips, longest step {jump:0.00}");
            Assert.That(kinds, Is.SupersetOf(new[] { Doing.Walk, Doing.Dig }));
            Assert.That(brought, Is.GreaterThan(1));
            Assert.That(World.Hearth.Y - miner.Mine.Min(c => c.Y), Is.GreaterThan(15));
            Assert.That(siege.Stored(Block.Coal) + siege.Stored(Block.Iron) + siege.Stored(Block.Timber), Is.GreaterThan(5));
            Assert.That(jump, Is.LessThan(0.6f), "he walks and never flies");
            // His torches keep the mine as it is.
            Assert.That(miner.Mine.Skip(8).Count(c => !siege.Held(c)), Is.LessThan(miner.Mine.Count / 8));

            int coal = run.Count(Block.Coal), stored = siege.Stored(Block.Coal);
            Assert.That(siege.HasGoods && siege.TakeGoods(), Is.True);
            Assert.That(run.Count(Block.Coal), Is.EqualTo(coal + stored));
            Assert.That(siege.TakeGoods(), Is.False);
        }

        [Test]
        public void AMinerLeavesWhatIsBuilt()
        {
            Helper miner = Rescue(Job.Miner);
            Cell h = World.Hearth;
            var floor = new List<Cell>();
            for (int z = -7; z <= 7; z++)
            for (int x = -7; x <= 7; x++)
            {
                Cell c = Generator.TopCell(World, h.X + x, h.Z + z).Down;
                if (World.Get(c) == Block.Hearth || World.Get(c.Up) == Block.Hearth) continue;
                World.Set(c, Block.Planks);
                floor.Add(c);
            }
            Pass(60f);
            Assert.That(floor.Count(c => World.Get(c) != Block.Planks), Is.Zero);
            Assert.That(miner.Lack, Is.EqualTo(Lack.Way));
        }

        [Test]
        public void ACookGathersAndCooks()
        {
            Rescue(Job.Cook);
            run.Give(Block.Berries, 4);
            run.Give(Block.Mushroom, 3);
            Assert.That(siege.LeaveSupplies(), Is.True);
            Assert.That(run.Count(Block.Berries), Is.Zero);
            Pass(40f);
            Assert.That(siege.Stored(Block.Stew), Is.EqualTo(2));
            // Then he goes to look for more.
            Cell bush = Generator.TopCell(World, World.Hearth.X + 9, World.Hearth.Z + 6);
            World.Set(bush.Down, Block.Grass);
            World.Set(bush, Block.BerryBush);
            Pass(60f);
            Assert.That(World.Get(bush), Is.EqualTo(Block.Bush));
            Assert.That(siege.TakeStew(), Is.True);
            Assert.That(run.Count(Block.Stew), Is.GreaterThan(1));
        }

        [Test]
        public void ALamplighterKeepsATunnelOpen()
        {
            Helper lamp = Rescue(Job.Lamplighter);
            // Steps down and a gallery, dug by the player in dry rock.
            Array.Clear(World.Damp, 0, World.Damp.Length);
            Cell c = Generator.TopCell(World, World.Hearth.X + 8, World.Hearth.Z);
            var dug = new List<Cell>();
            void Take(Cell at) { if (World.IsSolid(at)) run.Mine(at, 100f); }
            for (int i = 0; i < 46; i++)
            {
                c += new Cell(1, i < 16 ? -1 : 0, 0);
                // Firm rock, so that nothing falls in.
                if (i >= 16)
                    for (int y = -1; y <= 2; y++)
                    for (int z = -1; z <= 1; z++) World.Set(c + new Cell(0, y, z), Block.Stone);
                for (int y = i < 16 ? 2 : 1; y >= 0; y--) Take(c + new Cell(0, y, 0));
                if (!World.IsSolid(c.Down)) World.Set(c.Down, Block.Stone);
                if (i >= 16) dug.Add(c);
            }
            Pass(12f);
            Assert.That(lamp.Lack, Is.EqualTo(Lack.Torches));
            run.Give(Block.Coal, 5);
            run.Give(Block.Timber, 5);
            Assert.That(siege.LeaveSupplies(), Is.True);
            Pass(150f);
            Assert.That(dug.Count(d => !siege.Held(d)), Is.Zero);
            Assert.That(dug.Count(d => World.Get(d) == Block.Torch), Is.InRange(2, 6));
            Assert.That(lamp.Lack, Is.EqualTo(Lack.Work));
        }

        [Test]
        public void WithoutFoodTheyWorkSlowlyAndStewKeepsLonger()
        {
            Helper miner = Rescue(Job.Miner);
            int told = 0;
            Pass(250f, () => told += siege.Events.Count(e => e.what == SiegeEvent.SettlersHungry));
            Assert.That(miner.Hungry, Is.True);
            Assert.That(told, Is.EqualTo(1));
            run.Give(Block.Mushroom, 1);
            siege.LeaveSupplies();
            Pass(1f);
            Assert.That(miner.Hungry, Is.False);
            Assert.That(siege.Stored(Block.Mushroom), Is.Zero);
        }

        [Test]
        public void EveryoneRunsHomeWhenAHordeComes()
        {
            Helper miner = Rescue(Job.Miner);
            Pass(200f);
            Assert.That(miner.AtHome, Is.False);
            siege.Begin();
            int shots = 0;
            Pass(60f, () => shots += siege.Events.Count(e => e.what == SiegeEvent.HelperShoots));
            Assert.That(miner.AtHome, Is.True);
            Assert.That(shots, Is.GreaterThan(3));
        }

        [Test]
        public void ASettlementIsSavedAndMovesWithTheHearth()
        {
            Helper miner = Rescue(Job.Miner);
            Rescue(Job.Cook);
            Pass(200f);
            int mine = miner.Mine.Count, stone = siege.Stored(Block.Stone);
            Reload();
            miner = siege.Helpers[0];
            Assert.That(miner.Job, Is.EqualTo(Job.Miner));
            Assert.That(siege.Helpers[1].Job, Is.EqualTo(Job.Cook));
            Assert.That(miner.Mine.Count, Is.EqualTo(mine));
            Assert.That(siege.Stored(Block.Stone), Is.GreaterThanOrEqualTo(stone));
            Pass(120f);
            Assert.That(siege.Helpers[0].Mine.Count, Is.GreaterThan(mine), "he digs on where he stopped");

            Cell old = World.Hearth, to = Generator.TopCell(World, old.X + 25, old.Z + 10);
            World.Set(old, Block.Air);
            Pass(2f);
            Assert.That(miner.Doing, Is.EqualTo(Doing.Rest));
            run.Give(Block.Hearth, 1);
            Assert.That(run.Place(to, Block.Hearth, old), Is.True);
            Pass(2f);
            foreach (Helper helper in siege.Helpers) Assert.That(Generator.Between(helper.Post, to), Is.LessThan(8f));
            Pass(60f);
            Assert.That(miner.Mine.Count, Is.GreaterThan(3));
            Assert.That(Generator.Between(miner.Mine[0], to), Is.LessThan(8f));
        }

        [Test]
        public void ASettlerIsFoundByLookingAtHim()
        {
            Helper guard = Rescue(Job.Guard);
            Assert.That(siege.HelperAhead(guard.X - 2f, guard.Y + 0.8f, guard.Z, 1f, 0f, 0f), Is.SameAs(guard));
            Assert.That(siege.HelperAhead(guard.X - 2f, guard.Y + 0.8f, guard.Z, -1f, 0f, 0f), Is.Null);
            Assert.That(siege.HelperAhead(guard.X - 6f, guard.Y + 0.8f, guard.Z, 1f, 0f, 0f), Is.Null);
        }

        [Test]
        public void AWholeSettlementIsQuick()
        {
            foreach (Job job in new[] { Job.Miner, Job.Cook, Job.Lamplighter }) Rescue(job);
            run.Give(Block.Coal, 5);
            run.Give(Block.Timber, 5);
            siege.LeaveSupplies();
            Pass(5f);
            double worst = 0;
            var watch = new Stopwatch();
            for (int i = 0; i < 4000; i++)
            {
                run.Tick(Tick, body.Feet);
                watch.Restart();
                siege.Tick(Tick, body);
                worst = Math.Max(worst, watch.Elapsed.TotalMilliseconds);
            }
            TestContext.WriteLine($"Worst tick: {worst:0.0} ms");
            Assert.That(worst, Is.LessThan(60));
        }
    }
}
