using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class RuinsTests
    {
        const float Tick = 0.05f;

        static readonly RuinKind[] Kinds = (RuinKind[])Enum.GetValues(typeof(RuinKind));

        /// <summary>Some building of a kind, whichever world has it first.</summary>
        static (World world, Ruin ruin) Some(RuinKind kind, int from = 1)
        {
            for (int seed = from; seed < from + 12; seed++)
            {
                var land = new Land(seed);
                Ruin ruin = land.NearestRuin(land.Camp, r => r.Kind == kind, 8);
                if (ruin == null) continue;
                var world = new World(land);
                world.Ensure(ruin.Cell, 3);
                return (world, ruin);
            }
            Assert.Fail($"No {kind} anywhere.");
            return default;
        }

        static IEnumerable<Cell> Around(Ruin ruin, int more = 0)
        {
            int reach = ruin.Reach + more;
            for (int y = Math.Max(1, ruin.Cell.Y - 8); y < Math.Min(256, ruin.Cell.Y + 24); y++)
            for (int z = -reach; z <= reach; z++)
            for (int x = -reach; x <= reach; x++) yield return new Cell(ruin.Cell.X + x, y, ruin.Cell.Z + z);
        }

        [Test]
        public void EveryLandHasItsBuildings([Values] RuinKind kind)
        {
            var (world, ruin) = Some(kind);
            var blocks = Around(ruin).Select(world.Get).GroupBy(b => b).ToDictionary(g => g.Key, g => g.Count());
            Assert.That(blocks.ContainsKey(Block.Chest), "something to find");
            Assert.That(world.AllSites.Count(s => s.Kind == SiteKind.Altar && Around(ruin).Contains(s.Cell)), Is.EqualTo(ruin.Great ? 1 : 0));
            // Doors are whole.
            foreach (Cell c in Around(ruin))
            {
                if (world.Get(c) == Block.Door) Assert.That(world.Get(c.Up), Is.EqualTo(Block.DoorTop), $"door at {c}");
                if (world.Get(c) == Block.Door) foreach (Cell side in Cell.Sideways) Assert.That(world.Get(c + side), Is.Not.EqualTo(Block.Slab), $"a step before the door at {c}");
                if (world.Get(c) == Block.DoorTop) Assert.That(world.Get(c.Down), Is.EqualTo(Block.Door), $"door at {c}");
                if (Blocks.NeedsFloor(world.Get(c)) && world.Get(c) != Block.OpenDoorTop) Assert.That(world.IsSolid(c.Down), $"{world.Get(c)} at {c} hangs");
            }
        }

        /// <summary>Where a person can get to without breaking anything: a step up, any way down, through doors.</summary>
        static HashSet<Cell> Reached(World world, Ruin ruin)
        {
            bool Free(Cell c) => !world.IsSolid(c) || Blocks.Opens(world.Get(c));
            // Stairs and slabs bear whoever is in their cell.
            bool Bears(Cell c) => world.Bears(c) && !Blocks.Opens(world.Get(c.Down)) || world.Water(c.Down) > 0;
            int reach = ruin.Reach + 5;
            var seen = new HashSet<Cell>();
            var next = new Queue<Cell>();
            for (int z = -reach; z <= reach; z++)
            for (int x = -reach; x <= reach; x++)
            {
                if (Math.Abs(x) != reach && Math.Abs(z) != reach) continue;
                for (int y = -8; y <= 12; y++)
                {
                    Cell c = ruin.Cell + new Cell(x, y, z);
                    if (Free(c) && Free(c.Up) && Bears(c) && seen.Add(c)) next.Enqueue(c);
                }
            }
            while (next.Count > 0)
            {
                Cell c = next.Dequeue();
                // Up a stair one comes out a whole block higher.
                if (world.Get(c) == Block.Stairs && Free(c.Up) && Free(c.Up.Up) && seen.Add(c.Up)) next.Enqueue(c.Up);
                foreach (Cell side in Cell.Sideways)
                {
                    Cell to = c + side;
                    if (Math.Abs(to.X - ruin.Cell.X) > reach || Math.Abs(to.Z - ruin.Cell.Z) > reach) continue;
                    if (!Free(to) && Free(c.Up.Up)) to = to.Up;
                    if (!Free(to) || !Free(to.Up)) continue;
                    while (to.Y > 1 && !Bears(to)) to = to.Down;
                    if (seen.Add(to)) next.Enqueue(to);
                }
            }
            return seen;
        }

        [Test]
        public void WhatIsHiddenCanBeReached([Values] RuinKind kind, [Values(1, 20)] int from)
        {
            var (world, ruin) = Some(kind, from);
            HashSet<Cell> reached = Reached(world, ruin);
            foreach (Cell c in Around(ruin, -Ruin.Yard))
            {
                Block block = world.Get(c);
                if (block != Block.Chest && block != Block.Site) continue;
                // One lies under the sign in the middle of the circle, and that is the point.
                if (kind == RuinKind.Stones) continue;
                bool near = false;
                for (int y = -2; y <= 1; y++)
                    foreach (Cell side in Cell.Sideways) near |= reached.Contains(c + side + new Cell(0, y, 0));
                near |= reached.Contains(c.Up);
                Assert.That(near, $"{block} at ({c.X - ruin.Cell.X}, {c.Y - ruin.Cell.Y}, {c.Z - ruin.Cell.Z}) of {kind}, turned {ruin.Turn}");
            }
        }

        [Test]
        public void TheyStandOnFirmGroundAndTreesKeepAway([Values(1, 2, 3)] int seed)
        {
            var land = new Land(seed);
            var world = new World(land);
            int count = 0;
            for (int z = -3; z <= 3; z++)
            for (int x = -3; x <= 3; x++)
            {
                Ruin ruin = land.NearestRuin(land.Camp + new Cell(x * 84, 0, z * 84), r => r.Cell.Y > Land.Sea, 1);
                if (ruin == null || ruin.Kind == RuinKind.WitchHut) continue;
                count++;
                world.Ensure(ruin.Cell, 2);
                var (rx, rz, _) = Ruin.SizeOf(ruin.Kind);
                foreach (int cx in new[] { -1, 0, 1 })
                foreach (int cz in new[] { -1, 0, 1 })
                {
                    Cell c = ruin.Cell + new Cell(cx * Math.Min(rx, rz) / 2, -2, cz * Math.Min(rx, rz) / 2);
                    Assert.That(world.IsSolid(c) || world.IsSolid(c.Down) || world.IsSolid(c.Down.Down), $"{ruin.Kind} at {ruin.Cell} hangs over {c}");
                }
            }
            Assert.That(count, Is.GreaterThan(15));
        }

        [Test]
        public void PartsOfOneBuildingFitWhicheverWayTheyCome()
        {
            var (world, ruin) = Some(RuinKind.Cottage);
            var other = new World(new Land(world.Land.Seed));
            foreach (int k in new[] { 3, 1, 2, 0 }) other.Ensure(ruin.Cell + new Cell((k & 1) * 32 - 16, 0, (k >> 1) * 32 - 16), 1);
            foreach (Cell c in Around(ruin)) Assert.That(other.Get(c), Is.EqualTo(world.Get(c)));
        }

        [Test]
        public void ThereAreEnoughOfThem()
        {
            var land = new Land(3);
            var above = new HashSet<Cell>();
            var below = new HashSet<Cell>();
            for (int z = -4; z <= 4; z++)
            for (int x = -4; x <= 4; x++)
            {
                foreach (Ruin ruin in land.RuinsNear(land.Camp.X + x * 60, land.Camp.Z + z * 60, 30)) (ruin.Cell.Y > Land.Sea - 2 ? above : below).Add(ruin.Cell);
            }
            TestContext.WriteLine($"{above.Count} above, {below.Count} below in 540 by 540");
            // Towns have taken the places of some.
            Assert.That(above.Count, Is.InRange(15, 45));
            Assert.That(below.Count, Is.InRange(20, 130));
        }

        [Test]
        public void MapsAreReadQuickly()
        {
            var land = new Land(8);
            var watch = Stopwatch.StartNew();
            Ruin ruin = land.NearestRuin(land.Camp, r => r.Relic == Relic.ColdFlame);
            TestContext.WriteLine($"{watch.ElapsedMilliseconds} ms to {ruin?.Cell}");
            Assert.That(watch.ElapsedMilliseconds, Is.LessThan(6000), "it is read beside the game, but not for ever");
        }

        static (World, Run, Siege, Body, Ruin) Visit(RuinKind kind)
        {
            var (world, ruin) = Some(kind);
            world.Ensure(world.Hearth, 1);
            var run = new Run(world);
            return (world, run, new Siege(run), new Body(world, ruin.Cell), ruin);
        }

        static void Wait(Siege siege, Body body, float seconds)
        {
            for (float t = 0f; t < seconds; t += Tick) siege.Tick(Tick, body);
        }

        [Test]
        public void AnAltarGivesItsRelicToWhoeverBeatsTheGuards()
        {
            var (world, run, siege, body, ruin) = Visit(RuinKind.Observatory);
            body.MoveTo(ruin.Cell + new Cell(0, 0, -5));
            Wait(siege, body, 1f);
            Assert.That(siege.Visited, Is.SameAs(ruin));
            Assert.That(run.Found, Is.EqualTo(Siege.GreatRuinShards));
            Site altar = world.AllSites.First(s => s.Kind == SiteKind.Altar && Generator.Between(s.Cell, ruin.Cell) < 10);
            Assert.That(siege.RelicOn(altar), Is.EqualTo(Relic.GeodeEye));
            Assert.That(siege.Guardians(altar), Is.EqualTo(siege.Guardians(altar)));
            Assert.That(siege.Challenge(altar, body));
            Assert.That(siege.Enemies.Count, Is.GreaterThanOrEqualTo(3));
            Assert.That(run.Has(Relic.GeodeEye), Is.False);
            foreach (Enemy enemy in siege.Enemies) enemy.Health = 0f;
            Wait(siege, body, 0.2f);
            Assert.That(run.Has(Relic.GeodeEye));
            Assert.That(altar.State, Is.EqualTo(SiteState.Done));

            Save again = Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes());
            Assert.That(again.Run.Has(Relic.GeodeEye));
            Assert.That(again.Run.RelicsTaken, Is.EqualTo(1));
            Assert.That(again.Siege.RuinsSeen, Is.EqualTo(1));
            int found = again.Run.Found;
            Wait(again.Siege, again.Body, 1f);
            Assert.That(again.Run.Found, Is.EqualTo(found), "only the first visit pays");
        }

        [Test]
        public void AChestInASmallHouseHoldsAMap()
        {
            var (world, run, siege, body, ruin) = Visit(RuinKind.Cottage);
            Cell chest = Around(ruin).First(c => world.Get(c) == Block.Chest);
            while (!run.Mine(chest, 1f)) Assert.That(run.CanBreak(Block.Chest));
            for (int i = 0; i < 100 && siege.Trail == null; i++)
            {
                Wait(siege, body, Tick);
                System.Threading.Thread.Sleep(30);
            }
            Assert.That(siege.Trail, Is.Not.Null);
            Assert.That(siege.Trail.Great);
            Assert.That(Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes()).Siege.Trail.Cell, Is.EqualTo(siege.Trail.Cell));
        }

        [Test]
        public void ACrateHoldsSomethingAndIsGone()
        {
            var (world, run, _, _, ruin) = Visit(RuinKind.Cabin);
            Cell[] crates = Around(ruin).Where(c => world.Get(c) == Block.Crate).ToArray();
            Assert.That(crates, Is.Not.Empty);
            int before = Enumerable.Range(1, Blocks.Count - 1).Sum(i => run.Count((Block)i));
            while (!run.Mine(crates[0], 1f)) { }
            Assert.That(Enumerable.Range(1, Blocks.Count - 1).Sum(i => run.Count((Block)i)), Is.GreaterThan(before));
            Assert.That(run.Count(Block.Crate), Is.Zero);
        }

        [Test]
        public void RelicsDoWhatTheySay()
        {
            Run Fresh(params Relic[] relics)
            {
                var run = new Run(new World(new Land(1)));
                foreach (Relic relic in relics) run.Take(relic);
                return run;
            }

            Run plain = Fresh(), all = Fresh((Relic[])Enum.GetValues(typeof(Relic)));
            Assert.That(all.RelicsTaken, Is.EqualTo(Relics.Count));
            plain.Land(30f);
            all.Land(30f);
            Assert.That(plain.Health, Is.EqualTo(70f));
            Assert.That(all.Health, Is.EqualTo(100f));
            Assert.That(all.Exposed, Is.EqualTo(plain.Exposed * Relics.Guard).Within(1e-4f));
            plain.World.Ensure(plain.World.Hearth, 1);
            all.World.Ensure(all.World.Hearth, 1);
            for (int i = 0; i < 100; i++)
            {
                plain.Tick(0.1f, plain.World.Hearth.Up);
                all.Tick(0.1f, all.World.Hearth.Up);
            }
            Assert.That(all.OilLimit - all.Oil, Is.EqualTo((plain.OilLimit - plain.Oil) / 2f).Within(0.01f));
            Assert.That(Run.MaxFood - all.Food, Is.EqualTo((Run.MaxFood - plain.Food) / 2f).Within(0.01f));
        }

        [Test]
        public void NothingIsBuiltWhereSomebodyHasLived()
        {
            var (_, ruin) = Some(RuinKind.Tower);
            for (int seed = 1; seed < 12; seed++)
            {
                var land = new Land(seed);
                Ruin old = land.NearestRuin(land.Camp, r => r.Kind == RuinKind.Tower, 8);
                if (old == null) continue;
                var again = new Land(seed);
                again.Lived.Add((old.Cell.X + 9 >> 4, old.Cell.Z >> 4));
                Assert.That(again.RuinAt(old.Cell), Is.Null);
                var world = new World(again);
                var run = new Run(world);
                world.Ensure(world.Hearth, 1);
                Save loaded = Save.FromBytes(new Save { Run = run, Siege = new Siege(run), Body = new Body(world, world.Hearth.Up) }.ToBytes());
                Assert.That(loaded.Run.World.Land.RuinAt(old.Cell), Is.Null, "a save remembers it");
                return;
            }
        }
    }
}
