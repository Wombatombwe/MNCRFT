using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class LivingTests
    {
        const float Tick = 0.1f;

        static (Run run, Siege siege, Body body) Land(int seed = 4, int width = 128)
        {
            World world = Generator.Create(seed, width);
            var run = new Run(world);
            return (run, new Siege(run), new Body(world, Generator.SpawnCell(world)));
        }

        static void Pass(Run run, Siege siege, Body body, float seconds, Action each = null)
        {
            for (float t = 0f; t < seconds; t += Tick)
            {
                run.Rest(999f, 999f);
                siege.Tick(Tick, body);
                each?.Invoke();
            }
        }

        /// <summary>A straight tunnel in solid stone, dug by hand.</summary>
        static List<Cell> Tunnel(Run run, int length = 24)
        {
            World world = run.World;
            var from = new Cell(20, Generator.Ground(world) - 40, 20);
            for (int y = -9; y <= 10; y++)
            for (int z = -9; z <= 9; z++)
            for (int x = -9; x <= length + 9; x++)
                world.Set(from + new Cell(x, y, z), Block.Stone);
            var dug = new List<Cell>();
            for (int x = 0; x < length; x++)
            for (int y = 0; y < 2; y++)
            {
                Cell c = from + new Cell(x, y, 0);
                Assert.That(run.Mine(c, 100f), Is.True);
                dug.Add(c);
            }
            return dug;
        }

        [Test]
        public void ATunnelLeftAloneGrowsOverAndTurnsToRockAgain()
        {
            var (run, siege, body) = Land();
            List<Cell> dug = Tunnel(run);
            Assert.That(siege.Wounds, Is.EqualTo(dug.Count));
            Pass(run, siege, body, 300f);
            int grown = dug.Count(c => run.World.Get(c) == Block.Growth);
            Assert.That(grown, Is.GreaterThan(dug.Count / 5));
            // Hordes stop the healing, so they are passed over.
            for (int day = 1; day < 8; day++)
            {
                siege.Skip((day * 4 + 0.1f) * Siege.DayLength);
                Pass(run, siege, body, 300f);
            }
            Assert.That(dug.Count(c => run.World.IsSolid(c) && run.World.Get(c) != Block.Growth), Is.GreaterThan(dug.Count * 2 / 3));
        }

        [TestCase(Block.Torch, 6)]
        [TestCase(Block.Support, 4)]
        public void LightAndPropsHoldATunnel(Block holder, int every)
        {
            var (run, siege, body) = Land();
            List<Cell> dug = Tunnel(run);
            for (int i = 0; i < dug.Count; i += every * 2) run.World.Set(dug[i], holder);
            Pass(run, siege, body, 660f);
            Assert.That(siege.Turns, Is.GreaterThan(2));
            Assert.That(dug.All(c => run.World.Get(c) == Block.Air || run.World.Get(c) == holder), Is.True);
        }

        [Test]
        public void NothingChangesCloseToThePlayer()
        {
            var (run, siege, body) = Land(3);
            List<Cell> dug = Tunnel(run);
            body.MoveTo(dug[20]);
            World world = run.World;
            float nearest = float.MaxValue;
            world.Changed += (c, old, now) => { if (!Blocks.IsPlant(old) && !Blocks.IsPlant(now)) nearest = Math.Min(nearest, Generator.Between(c, body.Feet)); };
            Pass(run, siege, body, 660f);
            Assert.That(siege.Turns, Is.GreaterThan(2));
            Assert.That(nearest, Is.InRange(Siege.LeftAlone, 60f));
        }

        [Test]
        public void EveryTurnOpensACaveWithOreNearby([Range(1, 5)] int seed)
        {
            var (run, siege, body) = Land(seed, 192);
            World world = run.World;
            body.MoveTo(new Cell(96, Generator.Ground(world) - 45, 70));
            world.Set(body.Feet, Block.Air);
            world.Set(body.Feet.Up, Block.Air);
            int opened = 0, warned = 0;
            var ores = new List<int>();
            double worst = 0;
            var watch = new Stopwatch();
            for (float t = 0f; t < 660f; t += Tick)
            {
                run.Rest(999f, 999f);
                watch.Restart();
                siege.Tick(Tick, body);
                worst = Math.Max(worst, watch.Elapsed.TotalMilliseconds);
                warned += siege.Events.Count(e => e.what == SiegeEvent.DeepStirs);
                foreach (var e in siege.Events.Where(e => e.what == SiegeEvent.CaveOpens))
                {
                    opened++;
                    Cell m = siege.Fresh.Value;
                    Assert.That(world.IsSolid(m), Is.False);
                    Assert.That(Generator.Between(m, body.Feet), Is.LessThan(46f));
                    int ore = 0;
                    for (int y = -7; y <= 7; y++)
                    for (int z = -7; z <= 7; z++)
                    for (int x = -7; x <= 7; x++)
                        if (world.Get(m + new Cell(x, y, z)) is Block b && (b == Block.Iron || b == Block.Crystal || b == Block.Coal)) ore++;
                    ores.Add(ore);
                }
            }
            TestContext.Progress.WriteLine($"opened {opened} of {siege.Turns}, ore {string.Join(" ", ores)}, worst tick {worst:0.0} ms");
            Assert.That(siege.Turns, Is.InRange(3, 4));
            Assert.That(warned, Is.InRange(siege.Turns, siege.Turns + 1));
            Assert.That(opened, Is.GreaterThanOrEqualTo(siege.Turns - 1));
            Assert.That(ores.Min(), Is.GreaterThanOrEqualTo(8));
        }

        [Test]
        public void TheDeepKeepsItsShareOfCavesAndTouchesNoTreasures()
        {
            var (run, siege, body) = Land(2);
            World world = run.World;
            var kept = new[] { Block.Chest, Block.Site, Block.Heart, Block.Vault, Block.Support, Block.Torch, Block.Hearth, Block.Bedrock };
            int[] Before() => kept.Select(b => world.Blocks().Count(r => r == b)).ToArray();
            int Air() => Enumerable.Range(0, world.SizeX * world.SizeZ * (Generator.Ground(world) - 12)).Count(i => world.Get(world.CellAt(i)) == Block.Air);
            int[] before = Before();
            int air = Air();
            body.MoveTo(new Cell(64, Generator.Ground(world), 100));
            var random = new Random(1);
            for (int i = 0; i < 150; i++) siege.Reshape(new Cell(random.Next(12, 116), random.Next(12, 110), random.Next(12, 116)), false, body);
            Assert.That(Before(), Is.EqualTo(before));
            Assert.That(Air(), Is.InRange(air / 2, air * 3 / 2));
            for (int i = 0; i < world.CellCount; i++)
                if (Blocks.NeedsFloor(world.Get(world.CellAt(i)))) Assert.That(world.IsSolid(world.CellAt(i).Down), Is.True);
        }

        [Test]
        public void TheDeepWaitsWhileAHordeIsAbout()
        {
            var (run, siege, body) = Land();
            List<Cell> dug = Tunnel(run);
            siege.Begin();
            float left = siege.TurnIn;
            for (int i = 0; i < 100; i++) siege.Tick(Tick, body);
            Assert.That(siege.TurnIn, Is.EqualTo(left));
            Assert.That(dug.All(c => run.World.Get(c) == Block.Air), Is.True);
        }

        [Test]
        public void GrowthGivesSomeWoodAndIsQuicklyCut()
        {
            var (run, _, _) = Land();
            var from = new Cell(20, 60, 20);
            int cut = 0;
            for (int i = 0; i < 40; i++)
            {
                run.World.Set(from + new Cell(i, 0, 0), Block.Growth);
                if (run.Mine(from + new Cell(i, 0, 0), 0.4f)) cut++;
            }
            Assert.That(cut, Is.EqualTo(40));
            Assert.That(run.Count(Block.Growth), Is.Zero);
            Assert.That(run.Count(Block.Timber), Is.InRange(4, 20));
        }

        [Test]
        public void WoundsAndTurnsAreSaved()
        {
            var (run, siege, body) = Land();
            Tunnel(run);
            Pass(run, siege, body, 200f);
            Save back = Save.FromBytes(new Save { Run = run, Body = body, Siege = siege }.ToBytes());
            Assert.That((back.Siege.Turns, back.Siege.TurnIn, back.Siege.Wounds), Is.EqualTo((siege.Turns, siege.TurnIn, siege.Wounds)));
        }
    }
}
