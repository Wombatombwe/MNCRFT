using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    /// <summary>The trees, rocks and ores of far lands, and what is made of them.</summary>
    public class NatureTests
    {
        static IEnumerable<Block> Nature() => Enum.GetValues(typeof(Block)).Cast<Block>().Where(Blocks.IsNature);
        static IEnumerable<Stuff> Late() => Enum.GetValues(typeof(Stuff)).Cast<Stuff>().Where(s => s >= Stuff.Maple);

        [Test]
        public void EveryNumberOfACellStandsForOneBlock()
        {
            Assert.That(Nature().Count(), Is.EqualTo(17));
            Assert.That(Enum.GetValues(typeof(Stuff)).Length, Is.EqualTo(Stuffs.Count));
            var raised = new HashSet<byte>();
            for (int i = 0; i < 256; i++)
            {
                var block = (Block)i;
                Assert.That(Blocks.Plain[i], Is.EqualTo(Blocks.IsRaised((byte)i) ? Blocks.Plain[i] : block));
                if (!Blocks.HasStuff(block)) continue;
                byte high = Blocks.Raise(block);
                Assert.That((Blocks.IsRaised(high), Blocks.Plain[high], raised.Add(high)), Is.EqualTo((true, block, true)), block.ToString());
                Assert.That(Blocks.IsWork((Block)high) || Blocks.IsNature((Block)high), Is.False, block.ToString());
            }
        }

        [Test]
        public void ThingsOfTheLaterStuffsHaveNumbersOfTheirOwn()
        {
            var seen = new HashSet<Block>();
            foreach (Block shape in Stuffs.All)
            foreach (Stuff stuff in Enum.GetValues(typeof(Stuff)))
            {
                if (!Stuffs.Fits(shape, stuff) || Blocks.Of(shape, stuff) is Block thing && !Blocks.IsThing(thing)) continue;
                Assert.That((Blocks.Base(thing), Blocks.StuffOf(thing), Blocks.IsArm(thing), Blocks.IsArmour(thing)), Is.EqualTo((shape, stuff, false, false)));
                Assert.That(seen.Add(thing) && (int)thing < Blocks.Kinds, thing.ToString());
            }
            for (int pose = 0; pose < 8; pose++)
                foreach (Stuff stuff in Late()) Assert.That((Shapes.StuffOf(Shapes.Look(stuff, pose)), Shapes.Pose(Shapes.Look(stuff, pose))), Is.EqualTo((stuff, pose)));
        }

        [Test]
        public void WhatIsMadeOfThemStandsAndIsTakenBack()
        {
            var world = new World(20, 12, 20);
            for (int x = 0; x < 20; x++) for (int z = 0; z < 20; z++) world.Set(new Cell(x, 0, z), Block.Stone);
            var run = new Run(world);
            run.Give(Block.Coal, 200);
            var c = new Cell(8, 1, 8);
            foreach (Stuff stuff in Late())
            {
                StuffInfo info = Stuffs.Info(stuff);
                Assert.That(Blocks.IsNature(info.Raw), stuff.ToString());
                foreach (Block shape in Stuffs.All)
                {
                    if (!Stuffs.Fits(shape, stuff)) continue;
                    Block thing = Blocks.Of(shape, stuff);
                    run.Give(info.Raw, Stuffs.Price(shape, stuff).count);
                    Assert.That(run.Make(shape, stuff), $"{shape} {stuff}");
                    int had = run.Count(thing);
                    Assert.That(run.Place(c, thing, new Cell(19, 5, 19)), $"{shape} {stuff}");
                    Assert.That((world.Get(c), Shapes.StuffOf(world.Look(c)), world.Thing(c)), Is.EqualTo((shape, stuff, thing)));
                    for (int i = 0; i < 900 && world.Get(c) != Block.Air; i++) run.Mine(c, 0.05f);
                    Assert.That((world.Get(c), run.Count(thing)), Is.EqualTo((Block.Air, had)), $"{shape} {stuff}");
                    Assert.That(world.Get(c.Up), Is.EqualTo(Block.Air));
                }
            }
        }

        [Test]
        public void AThingThatStandsAloneKeepsItsStuff()
        {
            foreach (Stuff stuff in Late())
            {
                var world = new World(3, 3, 3);
                var c = new Cell(1, 1, 1);
                world.Set(c, Block.Cube, Shapes.Look(stuff));
                Assert.That((world.Get(c), Shapes.StuffOf(world.Look(c))), Is.EqualTo((Block.Cube, stuff)));
            }
        }

        [Test]
        public void ACaneGivesBamboo()
        {
            var world = new World(8, 12, 8);
            for (int x = 0; x < 8; x++) for (int z = 0; z < 8; z++) world.Set(new Cell(x, 0, z), Block.Dirt);
            var c = new Cell(4, 1, 4);
            world.Set(c, Block.Beam, Shapes.Cane);
            Assert.That((world.IsCane(c), world.Thing(c), world.IsSolid(c)), Is.EqualTo((true, Block.Bamboo, true)));
            Assert.That(Shapes.Draw(world, c, Block.Beam).Count, Is.EqualTo(1));
            var run = new Run(world);
            for (int i = 0; i < 100 && world.Get(c) != Block.Air; i++) run.Mine(c, 0.05f);
            Assert.That((run.Count(Block.Bamboo), run.Bag.Find(Block.Bamboo) >= 0), Is.EqualTo((1, true)));
            world.SetThing(c, Blocks.Of(Block.Beam, Stuff.Bamboo), 0);
            Assert.That(world.IsCane(c), Is.False, "a beam is no cane");
        }

        [Test]
        public void TheLandHasAllOfThem()
        {
            var land = new Land(4);
            var found = new Dictionary<Block, int>();
            int canes = 0, columns = 0;
            // A few places of every kind of land.
            var many = new Dictionary<Biome, int>();
            for (int i = 0; i < 2600 && columns < 260; i++)
            {
                int cx = i % 51 * 13 - 330, cz = i / 51 * 13 - 330;
                Biome biome = land.BiomeAt(cx * 16 + 8, cz * 16 + 8);
                many.TryGetValue(biome, out int had);
                if (had >= 28) continue;
                many[biome] = had + 1;
                columns++;
                Column column = land.Make(cx, cz);
                for (int y = 0; y < World.EndlessHeight; y++)
                for (int z = 0; z < 16; z++)
                for (int x = 0; x < 16; x++)
                {
                    Block block = column.Get(x, y, z);
                    if (Blocks.IsNature(block) || Blocks.IsItem(block)) found[block] = found.TryGetValue(block, out int n) ? n + 1 : 1;
                    if (block != Block.Tree) continue;
                    // The wood of a tree stands in it as a whole, see Trees.
                    Block wood = Trees.Info((TreeKind)column.LookAt(x, y, z)).Wood;
                    found[wood] = found.TryGetValue(wood, out int logs) ? logs + 1 : 1;
                    if (wood == Block.Bamboo) canes++;
                }
            }
            TestContext.WriteLine($"{columns} columns, canes {canes}, " + string.Join(", ", many.Select(m => $"{m.Key} {m.Value}")) + "; " + string.Join(", ", found.OrderBy(f => f.Key).Select(f => $"{f.Key} {f.Value}")));
            Assert.That(canes, Is.GreaterThan(0));
            foreach (Block block in Nature())
                if (!Blocks.IsLeaves(block)) Assert.That(found.ContainsKey(block), block.ToString());
            // Seldom met, but not never.
            foreach (Block ore in new[] { Block.SilverOre, Block.RubyOre, Block.EmeraldOre }) Assert.That(found[ore], Is.InRange(found[Block.GoldOre] / 8, found[Block.Iron]), ore.ToString());
        }
    }
}
