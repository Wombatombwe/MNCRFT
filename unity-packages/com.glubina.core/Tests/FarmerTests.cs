using System;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    /// <summary>The settler who looks after the fields.</summary>
    public sealed class FarmerTests
    {
        const float Tick = 0.1f;
        static readonly Cell Home = new Cell(30, 5, 30), Patch = Home + new Cell(5, 0, 0), Pond = Home + new Cell(0, -1, 9);
        static readonly Block Carrot = Crops.Seed(CropKind.Carrot);
        World world;
        Run run;
        Siege siege;
        Body body;
        Helper farmer;

        [SetUp]
        public void Meadow()
        {
            world = new World(60, 32, 60);
            for (int x = 0; x < 60; x++)
            for (int z = 0; z < 60; z++)
            for (int y = 0; y < 5; y++) world.Set(new Cell(x, y, z), y < 4 ? Block.Stone : Block.Grass);
            world.Hearth = Home;
            world.Set(Home, Block.Hearth);
            run = new Run(world);
            siege = new Siege(run);
            body = new Body(world, Home + new Cell(-8, 0, -8));
            siege.AddHelper();
            farmer = siege.Helpers[0];
            siege.Assign(farmer, Job.Farmer);
        }

        static Cell Bed(int n) => Patch + new Cell(n % 3, 0, n / 3);

        void Plough(int count)
        {
            for (int i = 0; i < count; i++) world.Set(Bed(i).Down, Block.Tilled);
        }

        void Dig() { world.Set(Pond, Block.Air); world.SetWater(Pond, World.Full); }

        bool Pass(float seconds, Func<bool> until = null)
        {
            for (float t = 0f; t < seconds; t += Tick)
            {
                run.Rest(999f, 999f);
                siege.Tick(Tick, body);
                if (until != null && until()) return true;
            }
            return until == null;
        }

        int Sown(int count) => Enumerable.Range(0, count).Count(i => world.Get(Bed(i)) == Block.Crop);
        int Wet(int count) => Enumerable.Range(0, count).Count(i => Crops.IsWet(world, Bed(i).Down));

        void Leave(Block seed, int count)
        {
            run.Give(seed, count);
            Assert.That(siege.LeaveSupplies(), Is.True);
        }

        [Test]
        public void HeSowsWatersReapsAndSowsAgain()
        {
            Plough(9);
            Dig();
            Leave(Carrot, 8);
            Assert.That(Pass(120f, () => Sown(9) == 8 && Wet(9) >= 8), Is.True, $"{Sown(9)} sown, {Wet(9)} wet, lacks {farmer.Lack}");
            Assert.That(siege.Stored(Carrot), Is.EqualTo(0));
            for (int i = 0; i < 9; i++)
                if (world.Get(Bed(i)) == Block.Crop) world.Set(Bed(i), Block.Crop, Crops.Look(CropKind.Carrot, CropStage.Mature));
            Assert.That(Pass(160f, () => Sown(9) == 9 && Wet(9) == 9 && siege.Stored(Carrot) == 8 * Crops.Roots - 9), Is.True, $"{siege.Stored(Carrot)} brought");
            int before = run.Count(Carrot);
            Assert.That(siege.TakeGoods(), Is.True);
            Assert.That((siege.Stored(Carrot), run.Count(Carrot) - before), Is.EqualTo((Siege.SeedsKept, 8 * Crops.Roots - 9 - Siege.SeedsKept)), "some seeds stay with him");
            Assert.That(Pass(30f, () => farmer.Lack == Lack.Work && farmer.AtHome), Is.True);
        }

        [Test]
        public void EachBedGetsWhatGrewThereAndATomatoStays()
        {
            Plough(3);
            Dig();
            var kinds = new[] { CropKind.Wheat, CropKind.Carrot, CropKind.Tomato };
            for (int i = 0; i < 3; i++)
            {
                world.Set(Bed(i), Block.Crop, Crops.Look(kinds[i], CropStage.Mature));
                siege.Fields.Sow(Bed(i), siege.Clock);
            }
            Assert.That(Pass(90f, () => siege.Stored(Crops.Fruit(CropKind.Wheat)) == Crops.Yield), Is.True);
            Assert.That(Enumerable.Range(0, 3).Select(i => Crops.KindAt(world, Bed(i))), Is.EqualTo(kinds));
            Assert.That(Crops.StageAt(world, Bed(2)), Is.EqualTo(CropStage.Growing), "the bush bears again");
            Assert.That(siege.Stored(Crops.Seed(CropKind.Tomato)), Is.InRange(1, Crops.MostSeeds));
        }

        [Test]
        public void HeSaysWhatHeLacks()
        {
            Assert.That(Pass(15f, () => farmer.Lack == Lack.Fields), Is.True);
            Plough(2);
            Assert.That(Pass(15f, () => farmer.Lack == Lack.Seeds), Is.True);
            // Tomatoes wait for summer.
            Leave(Crops.Seed(CropKind.Tomato), 2);
            Assert.That(Pass(15f, () => Sown(2) > 0), Is.False, "out of season");
            Assert.That(farmer.Lack, Is.EqualTo(Lack.Seeds));
            Leave(Carrot, 2);
            Assert.That(Pass(40f, () => farmer.Lack == Lack.Water && farmer.AtHome), Is.True, farmer.Lack.ToString());
            Assert.That((Sown(2), Wet(2)), Is.EqualTo((2, 0)));
            Dig();
            Assert.That(Pass(60f, () => Wet(2) == 2), Is.True);
        }

        [Test]
        public void HeGoesThroughTheGlassDoorAndItShutsBehindHim()
        {
            Cell o = Home + new Cell(6, 0, -2);
            void Put(int x, int y, int z, Pane part, int side) => world.Set(o + new Cell(x, y, z), Block.Glazing, Glazing.Look(part, side));
            for (int y = 0; y < 2; y++)
                for (int i = 0; i < 5; i++)
                {
                    if (i == 2) Put(0, y, i, y == 0 ? Pane.Door : Pane.DoorTop, 1);
                    else Put(0, y, i, Pane.Wall, 1);
                    Put(4, y, i, Pane.Wall, 0);
                    if (i == 0 || i == 4) continue;
                    Put(i, y, 0, Pane.Wall, 3);
                    Put(i, y, 4, Pane.Wall, 2);
                }
            for (int x = 0; x < 5; x++) for (int z = 0; z < 5; z++) Put(x, 2, z, Pane.Flat, 0);
            Cell bed = o + new Cell(3, 0, 3), door = o + new Cell(0, 0, 2);
            world.Set(bed.Down, Block.Tilled);
            Dig();
            Leave(Carrot, 1);
            bool opened = false;
            Assert.That(Pass(90f, () =>
            {
                opened |= Glazing.IsOpen(world.Look(door));
                return world.Get(bed) == Block.Crop && Crops.IsWet(world, bed.Down);
            }), Is.True, farmer.Lack.ToString());
            Assert.That(opened, Is.True);
            Assert.That(Pass(40f, () => farmer.AtHome && !Glazing.IsOpen(world.Look(door)) && !Glazing.IsOpen(world.Look(door.Up))), Is.True, "shut again");
            Assert.That(Enumerable.Range(0, 5).All(i => i == 2 || world.Get(o + new Cell(0, 0, i)) == Block.Glazing), Is.True, "nothing is broken");
        }

        [Test]
        public void HungrySettlersEatTheHarvestButNotTheSeeds()
        {
            Leave(Carrot, 8);
            Pass(Siege.DayLength + 5f);
            Assert.That((farmer.Hungry, siege.Stored(Carrot)), Is.EqualTo((true, 8)));
        }

        [Test]
        public void MoonGrassIsStoredAndNotEaten()
        {
            Plough(1);
            world.Set(Bed(0), Block.Crop, Crops.Look(CropKind.MoonGrass, CropStage.Mature));
            Block grass = Crops.Fruit(CropKind.MoonGrass);
            Assert.That(Pass(60f, () => siege.Stored(grass) == Crops.Yield), Is.True);
            Pass(Siege.DayLength + 5f);
            Assert.That((farmer.Hungry, siege.Stored(grass)), Is.EqualTo((true, Crops.Yield)));
        }

        [Test]
        public void HisJobIsSaved()
        {
            Save saved = Save.FromBytes(new Save { Run = run, Siege = siege, Body = body }.ToBytes());
            Assert.That(saved.Siege.Helpers[0].Job, Is.EqualTo(Job.Farmer));
        }
    }
}
