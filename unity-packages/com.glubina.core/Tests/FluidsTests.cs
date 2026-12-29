using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class FluidsTests
    {
        const float Tick = 0.05f;
        Run run;
        Siege siege;
        Body body;
        World World => run.World;

        /// <summary>Solid stone with the player's room in it, floor at 10.</summary>
        void Rock()
        {
            var world = new World(48, 40, 48);
            world.Load(Enumerable.Repeat((byte)Block.Stone, world.CellCount).ToArray(), false);
            world.Heart = new Cell(2, 2, 2);
            world.Hearth = new Cell(45, 35, 45);
            run = new Run(world);
            run.CaveIn.Still = true;
            siege = new Siege(run);
            Dig(4, 10, 20, 7, 12, 23);
            body = new Body(world, new Cell(5, 10, 21));
        }

        void Dig(int x0, int y0, int z0, int x1, int y1, int z1)
        {
            for (int y = y0; y <= y1; y++)
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++) World.Set(new Cell(x, y, z), Block.Air);
        }

        void Fill(bool gas, int x0, int y0, int z0, int x1, int y1, int z1)
        {
            Dig(x0, y0, z0, x1, y1, z1);
            for (int y = y0; y <= y1; y++)
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
                if (gas) World.SetGas(new Cell(x, y, z), World.Full);
                else World.SetWater(new Cell(x, y, z), World.Full);
        }

        int Sum(bool gas) => World.Damp().Sum(d => gas ? d >> 4 : d & 15);

        List<SiegeEvent> Pass(float seconds, Action each = null, bool rest = true)
        {
            var heard = new List<SiegeEvent>();
            for (float t = 0f; t < seconds; t += Tick)
            {
                if (rest) run.Rest(999f, 999f);
                run.Tick(Tick, body.Feet);
                siege.Tick(Tick, body);
                heard.AddRange(siege.Events.Select(e => e.what));
                each?.Invoke();
            }
            return heard;
        }

        [Test]
        public void WaterRunsDownLevelsOutAndKeepsItsAmount()
        {
            Rock();
            Fill(false, 20, 10, 20, 23, 14, 23);
            int before = Sum(false);
            // A pit with walls beside it, joined at the floor of the tank.
            Dig(24, 6, 20, 31, 14, 23);
            Pass(20f);
            Assert.That(Sum(false), Is.InRange(before - 20, before), "only drops on the ledge dry up");
            Assert.That(run.Fluids.Restless, Is.Zero, "it comes to rest");
            for (int x = 24; x <= 31; x++) Assert.That(World.Water(new Cell(x, 6, 21)), Is.EqualTo(World.Full));
            var tops = new List<float>();
            for (int z = 20; z <= 23; z++)
            for (int x = 24; x <= 31; x++)
            {
                int column = 0;
                for (int y = 6; y <= 14; y++) column += World.Water(new Cell(x, y, z));
                tops.Add(column / 8f);
            }
            Assert.That(tops.Max() - tops.Min(), Is.LessThan(0.6f), "the surface is level");
        }

        [Test]
        public void APuddleDriesUp()
        {
            Rock();
            Dig(10, 20, 10, 30, 22, 30);
            World.SetWater(new Cell(20, 20, 20), World.Full);
            Pass(40f);
            Assert.That(Sum(false), Is.Zero);
        }

        [Test]
        public void APuddleBehindABendDriesUpToo()
        {
            Rock();
            Dig(20, 20, 20, 21, 20, 20);
            Dig(21, 20, 21, 21, 20, 28);
            World.SetWater(new Cell(20, 20, 20), 2);
            World.SetWater(new Cell(21, 20, 20), 1);
            Pass(60f);
            Assert.That(Sum(false), Is.Zero);
        }

        [Test]
        public void WaterPutsOutTorchesAndGivesThemBack()
        {
            Rock();
            World.Set(new Cell(12, 10, 21), Block.Torch);
            Fill(false, 14, 10, 20, 18, 14, 23);
            int had = run.Count(Block.Torch);
            Dig(12, 10, 21, 12, 11, 21);
            World.Set(new Cell(12, 10, 21), Block.Torch);
            Dig(13, 10, 21, 13, 11, 21);
            List<SiegeEvent> heard = Pass(3f);
            Assert.That(World.Get(new Cell(12, 10, 21)), Is.EqualTo(Block.Air));
            Assert.That(run.Count(Block.Torch), Is.EqualTo(had + 1));
            Assert.That(heard, Does.Contain(SiegeEvent.TorchDrowns));
            Assert.That(siege.Flooded, Is.True);
            Assert.That(run.Place(new Cell(12, 10, 21), Block.Torch, body.Feet), Is.False, "no torch burns under water");
            Assert.That(run.Place(new Cell(12, 10, 21), Block.Support, body.Feet), Is.True);
            Assert.That(World.Water(new Cell(12, 10, 21)), Is.Zero);
        }

        [Test]
        public void ASwimmerRisesClimbsOutAndIsNotHurtByAFallIntoWater()
        {
            Rock();
            Fill(false, 20, 10, 20, 25, 13, 23);
            Dig(20, 14, 20, 25, 30, 23);
            Dig(26, 14, 20, 30, 17, 23);
            body.MoveTo(new Cell(22, 28, 21));
            for (float t = 0f; t < 3f; t += Tick)
            {
                body.Step(0f, 0f, false, Tick);
                Assert.That(body.LandingDamage, Is.Zero);
            }
            Assert.That(body.Swimming && body.Submerged, Is.True);
            for (float t = 0f; t < 2f; t += Tick) body.Step(0f, 0f, true, Tick);
            Assert.That(body.Submerged, Is.False, "the key brings the head out");
            for (float t = 0f; t < 4f; t += Tick) body.Step(4f, 0f, true, Tick);
            Assert.That(body.X, Is.GreaterThan(26.3f), "and out onto the shore");
            Assert.That(body.Y, Is.GreaterThan(13.9f));
        }

        [Test]
        public void BreathRunsOutUnderWaterAndComesBack()
        {
            Rock();
            Fill(false, 20, 10, 20, 25, 15, 23);
            body.MoveTo(new Cell(22, 10, 21));
            Pass(Siege.BreathTime - 1f, null, false);
            Assert.That(siege.Breath, Is.InRange(0.01f, 0.15f));
            float health = run.Health;
            Pass(3f, null, false);
            Assert.That(run.Health, Is.LessThan(health - 15f));
            body.MoveTo(new Cell(5, 10, 21));
            Pass(3f, null, false);
            Assert.That(siege.Breath, Is.EqualTo(1f));
        }

        [Test]
        public void GasRisesAndSpreadsUnderTheCeiling()
        {
            Rock();
            Dig(20, 10, 20, 27, 14, 25);
            for (int x = 20; x <= 23; x++) World.SetGas(new Cell(x, 10, 21), World.Full);
            Pass(6f);
            int top = 0, below = 0;
            for (int z = 20; z <= 25; z++)
            for (int x = 20; x <= 27; x++)
            {
                top += World.Gas(new Cell(x, 14, z));
                for (int y = 10; y < 14; y++) below += World.Gas(new Cell(x, y, z));
            }
            Assert.That(below, Is.Zero);
            Assert.That(top, Is.InRange(1, 32));
        }

        [Test]
        public void ATorchSetsGasOnFireAndTheBlastHurtsAndBreaksRock()
        {
            Rock();
            Fill(true, 9, 10, 20, 12, 13, 23);
            run.ToggleLamp();
            if (run.LampOn) run.ToggleLamp();
            Assert.That(Pass(5f, null, false), Has.None.EqualTo(SiegeEvent.GasBlows), "it waits behind its wall");
            Dig(8, 10, 21, 8, 11, 21);
            Assert.That(Pass(2f), Has.None.EqualTo(SiegeEvent.GasBlows), "without fire nothing happens");
            float health = run.Health;
            int stone = run.Count(Block.Stone);
            Assert.That(run.Place(new Cell(7, 10, 21), Block.Torch, body.Feet), Is.True);
            int flames = 0;
            List<SiegeEvent> heard = Pass(1f, () => flames += siege.Flames.Count, false);
            Assert.That(heard, Does.Contain(SiegeEvent.GasBlows));
            Assert.That(flames, Is.GreaterThan(30));
            Assert.That(health - run.Health, Is.InRange(20f, 65f));
            Assert.That(Sum(true), Is.LessThan(20));
            Assert.That(run.Count(Block.Stone), Is.GreaterThan(stone));
        }

        [Test]
        public void ALampWarnsBeforeItSetsGasOnFire()
        {
            Rock();
            if (!run.LampOn) run.ToggleLamp();
            for (int z = 20; z <= 23; z++)
            for (int x = 4; x <= 7; x++)
            for (int y = 11; y <= 12; y++) World.SetGas(new Cell(x, y, z), 6);
            List<SiegeEvent> heard = Pass(Siege.FumeTime - 0.6f, null, false);
            Assert.That(heard, Does.Contain(SiegeEvent.LampTurnsBlue).And.None.EqualTo(SiegeEvent.GasBlows));
            Assert.That(siege.Fumes, Is.GreaterThan(0.6f));
            run.ToggleLamp();
            Assert.That(Pass(8f, null, false), Has.None.EqualTo(SiegeEvent.GasBlows), "putting it out helps");
            run.ToggleLamp();
            Assert.That(Pass(Siege.FumeTime + 0.5f, null, false), Does.Contain(SiegeEvent.GasBlows));
        }

        [Test]
        public void APumpEmptiesAPoolThenTheAirAndIsHeard()
        {
            Rock();
            Fill(false, 9, 6, 20, 14, 9, 23);
            Dig(8, 10, 20, 14, 12, 23);
            run.Give(Block.Pump, 1);
            Assert.That(run.Place(new Cell(8, 10, 21), Block.Pump, body.Feet), Is.True);
            int before = Sum(false);
            Assert.That(before, Is.GreaterThan(600));
            Pass(5f);
            Assert.That(run.Fluids.Pumps[0].Working, Is.True);
            Assert.That(before - Sum(false), Is.InRange(100, 300));
            float noise = siege.Noise;
            Assert.That(noise, Is.GreaterThan(0f));
            Pass(40f);
            Assert.That(Sum(false), Is.LessThan(5));
            for (int x = 9; x <= 14; x++) World.SetGas(new Cell(x, 12, 21), 6);
            Pass(4f);
            Assert.That(Sum(true), Is.Zero);
            Pass(1f);
            Assert.That(run.Fluids.Pumps[0].Working, Is.False);
        }

        [Test]
        public void WhatHidesBehindTheRockIsHeard()
        {
            Rock();
            Fill(true, 9, 10, 20, 11, 12, 23);
            Assert.That(Pass(2f), Does.Contain(SiegeEvent.GasBehind));
            Rock();
            Fill(false, 9, 10, 20, 11, 12, 23);
            Assert.That(Pass(2f), Does.Contain(SiegeEvent.WaterBehind));
        }

        [Test]
        public void GasInAClosedRoomStays()
        {
            Rock();
            Dig(10, 10, 20, 23, 13, 26);
            Fill(true, 14, 10, 20, 23, 13, 26);
            int before = Sum(true);
            Pass(10f);
            Assert.That(Sum(true), Is.EqualTo(before));
            for (int x = 10; x <= 23; x++) Assert.That(World.Gas(new Cell(x, 11, 23)), Is.InRange(5, 8), $"at {x}");
            Assert.That(run.Fluids.Restless, Is.Zero);
        }

        [Test]
        public void WetPowderDoesNotBurn()
        {
            Rock();
            World.Set(new Cell(7, 10, 20), Block.Keg);
            for (int z = 20; z <= 23; z++)
            for (int x = 4; x <= 7; x++)
                if (!World.IsSolid(new Cell(x, 10, z))) World.SetWater(new Cell(x, 10, z), 8);
            World.SetGas(new Cell(6, 12, 21), 8);
            World.SetGas(new Cell(6, 12, 22), 8);
            run.Fluids.Ignite(5.5f, 11.5f, 21.5f, 2f);
            Assert.That(Pass(0.6f), Does.Contain(SiegeEvent.GasBlows).And.None.EqualTo(SiegeEvent.KegBlows));
        }

        [Test]
        public void TheLandHasPondsFloodedCavesAndGasAndLiesStill([Values(1, 2, 3, 4)] int seed)
        {
            var watch = Stopwatch.StartNew();
            World world = Generator.Create(seed);
            long made = watch.ElapsedMilliseconds;
            run = new Run(world);
            siege = new Siege(run);
            body = new Body(world, Generator.SpawnCell(world));
            int ground = Generator.Ground(world), ponds = 0, deep = 0, gas = 0, bad = 0;
            List<int> all = world.Damp();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == 0) continue;
                Cell c = world.CellAt(i);
                if (world.IsSolid(c)) bad++;
                if (world.Gas(c) > 0) gas++;
                else if (c.Y > ground - 10) ponds++;
                else deep++;
                if (world.Water(c) > 0)
                    foreach (Cell side in new[] { c.Down, c + Cell.Sideways[0], c + Cell.Sideways[1], c + Cell.Sideways[2], c + Cell.Sideways[3] })
                        if (!world.IsSolid(side) && world.Water(side) < World.Full) bad++;
            }
            TestContext.WriteLine($"seed {seed}: made in {made} ms, ponds {ponds}, flooded {deep}, gas {gas}");
            Assert.That(bad, Is.Zero, "everything is held by rock");
            Assert.That(ponds, Is.GreaterThan(150));
            Assert.That(deep, Is.GreaterThan(6000));
            Assert.That(gas, Is.GreaterThan(4000));
            Pass(5f);
            Assert.That(run.Fluids.Restless, Is.Zero);
        }

        [Test]
        public void ASaveKeepsWaterGasAndWhatIsMoving()
        {
            World world = Generator.Create(3);
            run = new Run(world);
            siege = new Siege(run);
            body = new Body(world, Generator.SpawnCell(world));
            Cell wet = world.CellAt(world.Damp().FindIndex(d => (d & 15) == 8));
            for (int x = 1; x < 9; x++) world.Set(wet + new Cell(x, 0, 0), Block.Air);
            Pass(0.3f);
            Assert.That(run.Fluids.Restless, Is.GreaterThan(0));
            Save saved = Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes());
            Assert.That(saved.Run.World.Damp(), Is.EqualTo(world.Damp()));
            Assert.That(saved.Run.Fluids.Restless, Is.EqualTo(run.Fluids.Restless));
        }

        [Test]
        public void ABurstPoolStaysQuick()
        {
            Rock();
            Fill(false, 10, 20, 10, 30, 28, 30);
            Dig(10, 5, 10, 40, 8, 40);
            Dig(20, 9, 20, 22, 19, 22);
            var watch = new Stopwatch();
            double worst = 0;
            for (int i = 0; i < 1200; i++)
            {
                watch.Restart();
                run.Tick(Tick, body.Feet);
                siege.Tick(Tick, body);
                worst = Math.Max(worst, watch.Elapsed.TotalMilliseconds);
            }
            TestContext.WriteLine($"worst {worst:0.0} ms, left {Sum(false)}, restless {run.Fluids.Restless}");
            Assert.That(worst, Is.LessThan(40));
        }
    }
}
