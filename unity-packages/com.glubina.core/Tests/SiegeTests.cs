using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class SiegeTests
    {
        const float Tick = 0.05f;

        static (Run run, Siege siege, Body body) Camp(int seed = 4)
        {
            World world = Generator.Create(seed, 96);
            var run = new Run(world);
            return (run, new Siege(run), new Body(world, Generator.SpawnCell(world)));
        }

        // A body far below, so nobody notices it.
        static Body Away(World world)
        {
            var c = new Cell(4, 40, 4);
            world.Set(c, Block.Air);
            world.Set(c.Up, Block.Air);
            world.Set(c.Down, Block.Stone);
            return new Body(world, c);
        }

        static float Until(Siege siege, Body body, Func<bool> done, float limit)
        {
            float time = 0f;
            while (!done() && time < limit)
            {
                siege.Tick(Tick, body);
                time += Tick;
            }
            return time;
        }

        static void Ring(World world, int radius, int height, Block block)
        {
            for (int x = -radius; x <= radius; x++)
            for (int z = -radius; z <= radius; z++)
            for (int y = 0; y < height; y++)
                if (Math.Max(Math.Abs(x), Math.Abs(z)) == radius) world.Set(world.Hearth + new Cell(x, y, z), block);
        }

        [Test]
        public void TheSiegeComesOnTheFourthDay()
        {
            var (_, siege, body) = Camp();
            Assert.That(siege.Day, Is.EqualTo(1));
            float time = Until(siege, body, () => siege.Attacked, 2000f);
            Assert.That(time, Is.EqualTo(3 * Siege.DayLength).Within(0.5f));
            Assert.That(siege.Day, Is.EqualTo(4));
            Assert.That(siege.Left, Is.EqualTo(Siege.Wave(1).Count));
        }

        [Test]
        public void WavesGrow()
        {
            for (int i = 1; i < 10; i++) Assert.That(Siege.Wave(i + 1).Count, Is.GreaterThan(Siege.Wave(i).Count));
            Assert.That(Siege.Wave(3).Distinct().Count(), Is.EqualTo(3));
        }

        [Test]
        public void AnUndefendedHearthFalls([Range(1, 6)] int seed)
        {
            var (run, siege, _) = Camp(seed);
            siege.Begin();
            Until(siege, Away(run.World), () => run.State != RunState.Playing, 400f);
            Assert.That(run.State, Is.EqualTo(RunState.Lost), $"hearth {siege.Hearth}, left {siege.Left}");
        }

        [Test]
        public void WallsBuyTime()
        {
            float First(bool walls)
            {
                var (run, siege, _) = Camp(2);
                if (walls) Ring(run.World, 4, 3, Block.Stone);
                siege.Begin();
                return Until(siege, Away(run.World), () => siege.Hearth < Siege.MaxHearth, 400f);
            }
            float open = First(false), closed = First(true);
            Assert.That(open, Is.LessThan(60f));
            Assert.That(closed, Is.GreaterThan(open + 4f));
            Assert.That(closed, Is.LessThan(300f), "walls must not be a perfect defence");
        }

        [Test]
        public void AttackersUseTheGate()
        {
            var (run, siege, _) = Camp(2);
            Ring(run.World, 5, 3, Block.Stone);
            Cell gate = run.World.Hearth + new Cell(5, 0, 0);
            run.World.Set(gate, Block.Air);
            run.World.Set(gate.Up, Block.Air);
            int walls = 0;
            siege.Begin();
            Body away = Away(run.World);
            for (float t = 0f; t < 45f && siege.Hearth > 300f; t += Tick)
            {
                siege.Tick(Tick, away);
                walls += siege.Events.Count(e => e.what == SiegeEvent.WallBreaks);
            }
            Assert.That(siege.Hearth, Is.LessThan(Siege.MaxHearth));
            Assert.That(walls, Is.Zero);
        }

        [Test]
        public void NobodyGetsLostOnTheWay([Range(1, 12)] int seed)
        {
            // Stone walls and pits all around make the way as awkward as it gets.
            World world = Generator.Create(seed, 128);
            var random = new Random(seed);
            for (int i = 0; i < 60; i++)
            {
                Cell c = Generator.TopCell(world, world.Hearth.X + random.Next(-30, 31), world.Hearth.Z + random.Next(-30, 31));
                if (Math.Abs(c.X - world.Hearth.X) < 3 && Math.Abs(c.Z - world.Hearth.Z) < 3) continue;
                for (int y = 0; y < 3; y++)
                    if (i % 2 == 0) world.Set(c + new Cell(0, y, 0), Block.Stone);
                    else world.Set(c + new Cell(0, -1 - y, 0), Block.Air);
            }
            var siege = new Siege(new Run(world));
            Body away = Away(world);
            siege.Begin();
            var arrived = new HashSet<Enemy>();
            for (float t = 0f; t < 110f; t += Tick)
            {
                siege.MendHearth();
                siege.Tick(Tick, away);
                foreach (Enemy e in siege.Enemies)
                    if (Math.Abs(e.Body.X - world.Hearth.X) < 8f && Math.Abs(e.Body.Z - world.Hearth.Z) < 8f) arrived.Add(e);
            }
            Assert.That(siege.Enemies.Where(e => !arrived.Contains(e)).Select(e => $"{e.Kind} {e.Body.Feet}"), Is.Empty);
            Assert.That(arrived.Count, Is.EqualTo(Siege.Wave(1).Count));
        }

        [Test]
        public void AMoatDoesNotStopThem()
        {
            var (run, siege, _) = Camp(3);
            for (int depth = 1; depth <= 7; depth++)
            for (int x = -7; x <= 7; x++)
            for (int z = -7; z <= 7; z++)
                if (Math.Max(Math.Abs(x), Math.Abs(z)) >= 6) run.World.Set(run.World.Hearth + new Cell(x, -depth, z), Block.Air);
            siege.Begin();
            Until(siege, Away(run.World), () => siege.Hearth < Siege.MaxHearth, 300f);
            Assert.That(siege.Hearth, Is.LessThan(Siege.MaxHearth));
        }

        // Stands by the fire, turns to the nearest attacker and swings: a plain way to play.
        static void Fight(Run run, Siege siege, Body body, float limit)
        {
            for (float t = 0f; t < limit && siege.Attacked && run.State == RunState.Playing; t += Tick)
            {
                Enemy near = siege.Enemies.OrderBy(e => Math.Abs(e.Body.X - body.X) + Math.Abs(e.Body.Z - body.Z)).FirstOrDefault();
                float goX = 0f, goZ = 0f;
                if (near != null)
                {
                    float x = near.Body.X - body.X, y = near.MiddleY - body.Y - Body.EyeHeight, z = near.Body.Z - body.Z;
                    float flat = (float)Math.Sqrt(x * x + z * z), length = (float)Math.Sqrt(flat * flat + y * y);
                    siege.Strike(body.X, body.Y + Body.EyeHeight, body.Z, x / length, y / length, z / length);
                    if (flat < 3f) siege.Slam(body);
                    if (flat >= 16f)
                    {
                        // Too far to chase: go back and guard the fire.
                        x = run.World.Hearth.X + 0.5f - body.X;
                        z = run.World.Hearth.Z + 0.5f - body.Z;
                        flat = (float)Math.Sqrt(x * x + z * z);
                    }
                    if (flat > 2.4f)
                    {
                        goX = x / flat * 4.3f;
                        goZ = z / flat * 4.3f;
                    }
                }
                float before = body.X + body.Z;
                body.Step(goX, goZ, body.Grounded && goX != 0f && Math.Abs(body.X + body.Z - before) < 0.01f, Tick);
                siege.Tick(Tick, body);
            }
        }

        [Test]
        public void AFighterBeatsTheFirstWave([Range(1, 6)] int seed)
        {
            var (run, siege, body) = Camp(seed);
            siege.Begin();
            Fight(run, siege, body, 240f);
            Assert.That(run.State, Is.EqualTo(RunState.Playing), $"health {run.Health}, hearth {siege.Hearth}");
            Assert.That(siege.Attacked, Is.False, $"left {siege.Left}");
            Assert.That(siege.Beaten, Is.EqualTo(1));
            Assert.That(siege.Day, Is.EqualTo(5));
            Assert.That(siege.UntilSiege, Is.EqualTo(3 * Siege.DayLength).Within(0.1f));
        }

        [Test]
        public void SwordDoesNotReachThroughWalls()
        {
            var (run, siege, body) = Camp();
            siege.Begin();
            Until(siege, Away(run.World), () => siege.Enemies.Count > 0, 60f);
            Enemy enemy = siege.Enemies[0];
            Cell feet = run.World.Hearth + new Cell(0, 0, -5);
            enemy.Body.MoveTo(feet);
            body.MoveTo(feet + new Cell(0, 0, -2));
            for (int y = 0; y < 3; y++) run.World.Set(feet + new Cell(0, y, -1), Block.Stone);
            siege.Strike(body.X, body.Y + 1f, body.Z, 0f, 0f, 1f);
            Assert.That(enemy.Health, Is.EqualTo(enemy.Info.Health));
            for (int y = 0; y < 3; y++) run.World.Set(feet + new Cell(0, y, -1), Block.Air);
            Assert.That(siege.Strike(body.X, body.Y + 1f, body.Z, 0f, 0f, 1f), Is.False, "still recovering");
            siege.Slam(body);
            Until(siege, Away(run.World), () => false, 0.5f);
            enemy.Body.MoveTo(feet);
            float before = enemy.Health;
            Assert.That(siege.Strike(body.X, body.Y + 1f, body.Z, 0f, 0f, 1f), Is.True);
            Assert.That(enemy.Health, Is.EqualTo(before - Siege.SwordDamage(0)));
        }

        [Test]
        public void TheHornLeadsHomeAndBack()
        {
            var (run, siege, _) = Camp();
            Body body = Away(run.World);
            Cell deep = body.Feet;
            bool Blow(float seconds)
            {
                for (float t = 0f; t < seconds; t += Tick)
                    if (siege.Recall(body, true, Tick)) return true;
                return false;
            }
            siege.Recall(body, false, Tick);
            Assert.That(Blow(1f), Is.False);
            run.Damage(1f);
            Assert.That(Blow(2.5f), Is.False, "being hurt starts it over");
            Assert.That(Blow(1f), Is.True);
            Assert.That(body.Feet, Is.EqualTo(Generator.SpawnCell(run.World)));
            Assert.That(Blow(4f), Is.True);
            Assert.That(body.Feet, Is.EqualTo(deep));
            Assert.That(Blow(4f), Is.True);
            siege.Begin();
            Assert.That(Blow(5f), Is.False, "no leaving during a siege");
        }

        [Test]
        public void RestingByTheFireHealsAndFillsTheLamp()
        {
            var (run, siege, body) = Camp();
            run.Damage(50f);
            for (int i = 0; i < 100; i++) run.Tick(1f, body.Feet);
            for (int i = 0; i < 200; i++) siege.Tick(0.1f, body);
            Assert.That(run.Health, Is.EqualTo(Run.MaxHealth));
            Assert.That(run.Oil, Is.EqualTo(Run.MaxOil));
        }

        [Test]
        public void ChestsHoldSupplies()
        {
            World world = Generator.Create(1, 96);
            Cell chest = world.CellAt(Enumerable.Range(0, world.CellCount).First(i => world.Get(world.CellAt(i)) == Block.Chest));
            var run = new Run(world);
            int coal = run.Count(Block.Coal);
            Assert.That(run.Mine(chest, 100f), Is.True);
            Assert.That(run.Count(Block.Coal), Is.GreaterThan(coal));
            Assert.That(run.Count(Block.Chest), Is.Zero);
        }
    }
}
