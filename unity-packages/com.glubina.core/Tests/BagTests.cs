using System;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class BagTests
    {
        static Run Start() => new Run(Generator.Create(3, 64));

        [Test]
        public void TheToolsLieInTheBagLikeEverythingElse()
        {
            Run run = Start();
            Assert.That(Enumerable.Range(0, 5).Select(run.Bag.At), Is.EqualTo(new[] { Block.Weapon, Block.Pick, Block.Torch, Block.Support, Block.Air }));
            Assert.That(run.Bag.Held, Is.EqualTo(Block.Pick));
            run.Bag.Swap(1, 20);
            Assert.That((run.Bag.At(20), run.Bag.Held), Is.EqualTo((Block.Pick, Block.Air)));
            run.Bag.Chosen = -1;
            Assert.That(run.Bag.Chosen, Is.EqualTo(Bag.Quick - 1));
        }

        [Test]
        public void ThereIsAPlaceForEverythingThatCanBeCarried()
        {
            Run run = Start();
            foreach (Block item in Enum.GetValues(typeof(Block)).Cast<Block>().Where(b => b != Block.Air).Select(Blocks.Item).Distinct()) run.Give(item, 3);
            for (int i = 1; i < Blocks.Kinds; i++) Assert.That(run.Bag.Find((Block)i) >= 0, Is.EqualTo(run.Count((Block)i) > 0), ((Block)i).ToString());
            run.Bag.Sort();
            for (int i = 1; i < Blocks.Kinds; i++) Assert.That(run.Bag.Find((Block)i) >= 0, Is.EqualTo(run.Count((Block)i) > 0), ((Block)i).ToString());
        }

        [Test]
        public void WhatRunsOutComesBackToItsPlace()
        {
            Run run = Start();
            run.Bag.Swap(2, 7);
            run.Give(Block.Torch, -8);
            Assert.That(run.Bag.At(7), Is.EqualTo(Block.Air));
            run.Give(Block.Dirt, 1);
            Assert.That(run.Bag.Find(Block.Dirt), Is.EqualTo(2), "the first free place");
            run.Give(Block.Iron, 1);
            Assert.That(run.Bag.Find(Block.Iron), Is.GreaterThanOrEqualTo(Bag.Quick), "raw stuff stays out of the way");
            int gained = 0;
            run.Bag.Gained += (item, count) => gained += item == Block.Torch ? count : 100;
            run.Give(Block.Torch, 3);
            Assert.That((run.Bag.At(7), gained), Is.EqualTo((Block.Torch, 3)));
        }

        [Test]
        public void WithoutThePickaxeOnlySoftThingsGiveWay()
        {
            Run run = Start();
            Cell c = Generator.TopCell(run.World, 20, 20).Down;
            run.World.Set(c, Block.Stone);
            run.Bag.Chosen = 2;
            Assert.That((run.CanBreak(Block.Stone), run.CanBreak(Block.Slate)), Is.EqualTo((true, false)));
            Assert.That(run.Mine(c, 1.1f), Is.False, "slower than with the pickaxe");
            Assert.That(run.Mine(c, 1.6f), Is.True);
            run.World.Set(c, Block.Stone);
            run.Bag.Chosen = 1;
            Assert.That(run.Mine(c, 1.01f), Is.True);
        }

        [Test]
        public void DeathLeavesTheToolsAndTheBagIsFoundAgainAsItWas()
        {
            Run run = Start();
            run.Give(Block.Iron, 5);
            Block[] before = Enumerable.Range(0, Bag.Least).Select(run.Bag.At).ToArray();
            run.Drop(new Cell(5, 90, 5));
            Assert.That(Enumerable.Range(0, Bag.Least).Select(run.Bag.At).Where(b => b != Block.Air), Is.EqualTo(new[] { Block.Weapon, Block.Pick }));
            run.PickUp();
            Assert.That(Enumerable.Range(0, Bag.Least).Select(run.Bag.At), Is.EqualTo(before));
        }

        [Test]
        public void ASaveKeepsWhereEverythingLies()
        {
            Run run = Start();
            run.Give(Block.Rail, 7);
            run.Bag.Swap(0, 30);
            run.Bag.Swap(run.Bag.Find(Block.Rail), 5);
            run.Bag.Chosen = 5;
            var save = new Save { Run = run, Body = new Body(run.World, Generator.SpawnCell(run.World)), Siege = new Siege(run), Slot = run.Bag.Chosen };
            Bag after = Save.FromBytes(save.ToBytes()).Run.Bag;
            Assert.That(Enumerable.Range(0, Bag.Least).Select(after.At), Is.EqualTo(Enumerable.Range(0, Bag.Least).Select(run.Bag.At)));
            Assert.That(after.Held, Is.EqualTo(Block.Rail));
        }

        [Test]
        public void APunchIsWeakAndASwordIsNot()
        {
            Run run = Start();
            var siege = new Siege(run);
            Cell at = Generator.TopCell(run.World, 20, 20);
            for (int z = 0; z < 4; z++)
            for (int y = 0; y < 3; y++) run.World.Set(at + new Cell(0, y, z), Block.Air);
            var enemy = new Enemy(EnemyKind.Brute, new Body(run.World, at + new Cell(0, 0, 2), 0.45f, 2.2f));
            siege.Put(enemy);
            float x = at.X + 0.5f, y0 = enemy.MiddleY, z0 = at.Z + 0.5f, full = enemy.Health;
            Assert.That(siege.Punch(x, y0, z0, 0f, 0f, -1f, out _), Is.False, "nobody there");
            Assert.That(siege.Punch(x, y0, z0, 0f, 0f, 1f, out bool struck) && struck, Is.True);
            float lost = full - enemy.Health;
            Assert.That(siege.Punch(x, y0, z0, 0f, 0f, 1f, out struck) && !struck, Is.True, "the arm rests");
            Assert.That(lost, Is.InRange(0.1f, Siege.WeaponDamage(0) * 0.7f));
        }
    }
}
