using NUnit.Framework;

namespace Glubina.Core.Tests
{
    /// <summary>The hoe, and the field it makes of earth.</summary>
    public class TillingTests
    {
        static readonly Cell Ground = new Cell(8, 2, 8);
        World world;
        Run run;

        [SetUp]
        public void Meadow()
        {
            world = new World(16, 12, 16);
            for (int x = 0; x < 16; x++)
            for (int z = 0; z < 16; z++)
            for (int y = 0; y < 3; y++) world.Set(new Cell(x, y, z), y < 2 ? Block.Dirt : Block.Grass);
            run = new Run(world);
        }

        void Hold(Block item)
        {
            if (run.Count(item) == 0) run.Give(item, 1);
            int place = run.Bag.Find(item);
            if (place >= Bag.Quick) run.Bag.Swap(place, place = 0);
            run.Bag.Chosen = place;
        }

        void HoldHoe() => Hold(Arms.Of(ArmKind.Hoe, Ore.Stone));

        [Test]
        public void AHoeIsAToolThatAnybodyCanMake([Values] Ore ore)
        {
            Block hoe = Arms.Of(ArmKind.Hoe, ore);
            Assert.That((Arms.IsTool(hoe), Arms.IsWeapon(hoe), Arms.Fits(ArmKind.Hoe, ore)), Is.EqualTo((true, false, true)));
            Assert.That(run.Smith(hoe), Is.False);
            foreach (var (item, count) in Arms.Cost(hoe)) run.Give(item, count);
            Assert.That((run.Smith(hoe), run.Count(hoe)), Is.EqualTo((true, 1)));
        }

        [Test]
        public void GrassAndEarthBecomeAFieldAndNothingElseDoes()
        {
            HoldHoe();
            foreach (Block block in System.Enum.GetValues(typeof(Block)))
            {
                if ((int)block > 255 || !Blocks.IsKnown((byte)block) || Blocks.IsTree(block) || block == Block.Sapling) continue;
                world.Set(Ground, block);
                bool earth = block == Block.Grass || block == Block.Dirt;
                Assert.That(run.Till(Ground), Is.EqualTo(earth), block.ToString());
                if (earth) Assert.That(world.Get(Ground), Is.EqualTo(Block.Tilled));
                else Assert.That(world.Get(Ground), Is.EqualTo(block));
            }
        }

        [Test]
        public void OnlyAHoeDoesIt()
        {
            foreach (Block item in new[] { Block.Pick, Block.Weapon, Block.Torch, Arms.Of(ArmKind.Spade, Ore.Iron), Arms.Of(ArmKind.Sickle, Ore.Iron) })
            {
                Hold(item);
                Assert.That(run.Till(Ground), Is.False, item.ToString());
            }
            Assert.That(world.Get(Ground), Is.EqualTo(Block.Grass));
        }

        [Test]
        public void WhatIsCoveredIsNotPloughed()
        {
            HoldHoe();
            foreach (Block over in new[] { Block.Stone, Block.Torch, Block.BerryBush, Block.Slab })
            {
                world.Set(Ground.Up, over);
                Assert.That(run.Till(Ground), Is.False, over.ToString());
            }
            world.Set(Ground.Up, Block.Air);
            world.SetWater(Ground.Up, World.Full);
            Assert.That(run.Till(Ground), Is.False, "under water");
            world.SetWater(Ground.Up, 0);
            Assert.That(run.Till(Ground), Is.True);
        }

        [Test]
        public void AFieldIsSolidGroundThatGivesEarthAndBearsPlants()
        {
            Assert.That((Blocks.IsSolid(Block.Tilled), Blocks.IsOpaque(Block.Tilled), Generator.IsSoil(Block.Tilled), Grove.Suits(TreeKind.Oak, Block.Tilled), Grove.Suits(TreeKind.Cactus, Block.Tilled)),
                Is.EqualTo((true, true, true, true, false)));
            HoldHoe();
            run.Till(Ground);
            run.Give(Block.Bush, 1);
            Assert.That(run.Place(Ground.Up, Block.Bush, new Cell(2, 3, 2)), Is.True);
            Assert.That(world.Get(Ground), Is.EqualTo(Block.Tilled), "a plant leaves the field as it is");
            world.Set(Ground.Up, Block.Air);
            int had = run.Count(Block.Dirt);
            for (float t = 0f; t < 9f && world.Get(Ground) != Block.Air; t += 0.05f) run.Mine(Ground, 0.05f);
            Assert.That((world.Get(Ground), run.Count(Block.Dirt)), Is.EqualTo((Block.Air, had + 1)));
        }

        [Test]
        public void UnderABlockItIsEarthAgain()
        {
            HoldHoe();
            run.Till(Ground);
            run.Give(Block.Stone, 1);
            Assert.That(run.Place(Ground.Up, Block.Stone, new Cell(2, 3, 2)), Is.True);
            Assert.That(world.Get(Ground), Is.EqualTo(Block.Dirt));
        }

        [Test]
        public void AFieldAndAHoeAreSaved()
        {
            HoldHoe();
            run.Till(Ground);
            var save = new Save { Run = run, Body = new Body(world, new Cell(2, 3, 2)), Siege = new Siege(run), Slot = run.Bag.Chosen };
            Run after = Save.FromBytes(save.ToBytes()).Run;
            Assert.That((after.World.Get(Ground), after.Arm?.Kind), Is.EqualTo((Block.Tilled, (ArmKind?)ArmKind.Hoe)));
        }
    }
}
