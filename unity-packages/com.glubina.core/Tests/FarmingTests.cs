using System;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    /// <summary>Seasons, sowing, water, growth, harvest and what feeds plants.</summary>
    public class FarmingTests
    {
        const float Day = Siege.DayLength;
        static readonly Cell Soil = new Cell(20, 4, 20), Plant = Soil.Up, Feet = new Cell(30, 5, 30);
        World world;
        Run run;
        Siege siege;
        float clock;

        static CropKind[] Kinds => Enumerable.Range(1, Crops.Count - 1).Select(i => (CropKind)i).ToArray();

        [SetUp]
        public void Meadow()
        {
            world = new World(40, 32, 40);
            for (int x = 0; x < 40; x++)
            for (int z = 0; z < 40; z++)
            for (int y = 0; y < 5; y++) world.Set(new Cell(x, y, z), y < 4 ? Block.Dirt : Block.Grass);
            world.Hearth = new Cell(5, 5, 5);
            run = new Run(world);
            siege = new Siege(run);
            clock = 0f;
            world.Set(Soil, Block.Tilled);
        }

        /// <summary>Time for the fields alone: no hordes, and only the rain that the days bring.</summary>
        void Pass(float days)
        {
            for (float end = clock + days * Day; clock < end - 0.01f;)
            {
                clock = Math.Min(end, clock + Day / 8f);
                siege.Fields.Tick(clock);
            }
        }

        void Begin(int day) => clock = (day - 1) * Day;
        void Roof() => world.Set(Soil + new Cell(0, 6, 0), Block.Planks);

        void Sow(CropKind kind)
        {
            run.Give(Crops.Seed(kind), 1);
            Assert.That(run.Place(Plant, Crops.Seed(kind), Feet), Is.True);
            siege.Fields.Renew(Plant, clock);
        }

        void Wet() => siege.Fields.Water(Soil, clock);
        CropStage Stage => Crops.StageAt(world, Plant);

        /// <summary>A day of the season a kind likes.</summary>
        static int Good(CropKind kind) => Enumerable.Range(0, 4).Select(i => 1 + i * Siege.DaysInSeason).First(d => (Crops.Info(kind).Seasons & Siege.SeasonOn(d)) != 0);

        [Test]
        public void ASeasonLastsThirtyDaysAndTheYearGoesRound()
        {
            Assert.That(new[] { 1, 30, 31, 60, 61, 90, 91, 120, 121 }.Select(Siege.SeasonOn), Is.EqualTo(new[] { Seasons.Spring, Seasons.Spring, Seasons.Summer, Seasons.Summer, Seasons.Autumn, Seasons.Autumn, Seasons.Winter, Seasons.Winter, Seasons.Spring }));
            Assert.That((siege.Season, siege.SeasonLeft), Is.EqualTo((Seasons.Spring, 30)));
        }

        [Test]
        public void SeedsGoOnlyIntoAField([ValueSource(nameof(Kinds))] CropKind kind)
        {
            Block seed = Crops.Seed(kind);
            if (Crops.Info(kind).Below) Hide();
            run.Give(seed, 2);
            foreach (Block ground in new[] { Block.Grass, Block.Dirt, Block.Stone, Block.Sand, Block.Mud })
            {
                world.Set(Soil, ground);
                Assert.That((run.Place(Plant, seed, Feet), run.Unsown), Is.EqualTo((false, Sowing.NoField)), ground.ToString());
            }
            world.Set(Soil, Block.Mycelium);
            Assert.That(run.Place(Plant, seed, Feet), Is.EqualTo(kind == CropKind.Glowcap));
            world.Set(Plant, Block.Air);
            world.Set(Soil, Block.Tilled);
            int had = run.Count(seed);
            Assert.That((run.Place(Plant, seed, Feet), run.Count(seed), world.Get(Plant), Crops.KindAt(world, Plant), Stage), Is.EqualTo((true, had - 1, Block.Crop, kind, CropStage.Planted)));
            run.Give(seed, 1);
            Assert.That(run.Place(Plant, seed, Feet), Is.False, "one plant to a place");
            Assert.That(siege.Fields.Count, Is.EqualTo(1));
        }

        // Walls and a roof: no daylight.
        void Hide()
        {
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            for (int y = 1; y <= 3; y++)
                if (x != 0 || z != 0 || y == 3) world.Set(Soil + new Cell(x, y, z), Block.Stone);

        }

        [Test]
        public void WhatLikesTheDarkIsNotSownUnderTheSky([Values(CropKind.Glowcap, CropKind.MoonGrass)] CropKind kind)
        {
            run.Give(Crops.Seed(kind), 1);
            Assert.That((run.Place(Plant, Crops.Seed(kind), Feet), run.Unsown), Is.EqualTo((false, Sowing.NotBelow)));
        }

        [Test]
        public void ThreeDaysAndThreeDaysAndItIsReady([ValueSource(nameof(Kinds))] CropKind kind)
        {
            if (Crops.Info(kind).Below) Hide();
            else Roof();
            Begin(Good(kind));
            Sow(kind);
            for (int i = 0; i < 6; i++)
            {
                Assert.That(Stage, Is.EqualTo((CropStage)(i / 3)), "day " + i);
                Assert.That(siege.Fields.Left(Plant), Is.EqualTo(6f - i).Within(0.02f));
                Wet();
                Pass(1f);
            }
            Assert.That((Stage, Crops.IsRipe(world, Plant), siege.Fields.Left(Plant)), Is.EqualTo((CropStage.Mature, true, 0f)));
        }

        [Test]
        public void DrySoilStopsItAndWaterSetsItGoingAgain()
        {
            Roof();
            Sow(CropKind.Carrot);
            Pass(4f);
            Assert.That(siege.Fields.Left(Plant), Is.EqualTo(6f).Within(0.01f));
            Wet();
            Assert.That(Crops.IsWet(world, Soil), Is.True);
            Pass(5f);
            Assert.That(Crops.IsWet(world, Soil), Is.False);
            Assert.That(siege.Fields.Left(Plant), Is.EqualTo(6f - Fields.DaysWet).Within(0.02f));
            Wet();
            Pass(1.5f);
            Assert.That(Stage, Is.EqualTo(CropStage.Growing));
        }

        [Test]
        public void OutOfSeasonItWaitsAndLosesNothing()
        {
            Roof();
            Begin(58);
            Sow(CropKind.Tomato);
            for (int i = 0; i < 8; i++)
            {
                Wet();
                Pass(1f);
            }
            Assert.That(siege.Fields.Left(Plant), Is.EqualTo(3f).Within(0.02f), "three days of summer were left");
            Assert.That(Stage, Is.EqualTo(CropStage.Growing));
        }

        [Test]
        public void RainWatersWhatHasNoRoof([Values] bool roof)
        {
            int wet = Enumerable.Range(1, 30).First(d => siege.WeatherOn(d) == Weather.Rain);
            if (roof) Roof();
            Begin(wet);
            Pass(0.5f);
            Assert.That(Crops.IsWet(world, Soil), Is.EqualTo(!roof));
        }

        [Test]
        public void LongAbsenceIsMadeUpDayByDay()
        {
            Sow(CropKind.Carrot);
            var other = new World(40, 32, 40);
            // The same days in one step and in many come to the same.
            siege.Fields.Tick(20f * Day);
            float once = siege.Fields.Left(Plant);
            CropStage stage = Stage;
            Meadow();
            Sow(CropKind.Carrot);
            Pass(20f);
            Assert.That(Stage, Is.EqualTo(stage));
            Assert.That(siege.Fields.Left(Plant), Is.EqualTo(once).Within(0.05f));
        }

        void Ripen(CropKind kind) => world.Set(Plant, Block.Crop, Crops.Look(kind, CropStage.Mature));

        [Test]
        public void AHarvestIsFourRootsOrThreeAndSeeds([ValueSource(nameof(Kinds))] CropKind kind, [Values] bool dug)
        {
            Assert.That(run.Reap(Plant), Is.False);
            Ripen(kind);
            if (dug)
                for (int i = 0; i < 50 && world.Get(Plant) == Block.Crop; i++) run.Mine(Plant, 0.1f);
            else Assert.That(run.Reap(Plant), Is.True);
            bool root = Crops.Info(kind).Harvest == Harvest.Root;
            Assert.That(run.Count(Crops.Fruit(kind)), Is.EqualTo(root ? 4 : 3));
            if (!root) Assert.That(run.Count(Crops.Seed(kind)), Is.InRange(1, 2));
            bool stays = Crops.Info(kind).Regrows && !dug;
            Assert.That(world.Get(Plant), Is.EqualTo(stays ? Block.Crop : Block.Air));
            if (stays) Assert.That((Stage, run.Reap(Plant)), Is.EqualTo((CropStage.Growing, false)));
        }

        [Test]
        public void AFieldCanGrowLarger()
        {
            int seeds = 0;
            for (int i = 0; i < 40; i++)
            {
                Ripen(CropKind.Wheat);
                run.Reap(Plant);
            }
            seeds = run.Count(Crops.Seed(CropKind.Wheat));
            Assert.That(seeds, Is.InRange(48, 72));
        }

        [Test]
        public void TomatoesBearAgainAfterThreeDays()
        {
            Roof();
            Begin(31);
            Sow(CropKind.Tomato);
            Ripen(CropKind.Tomato);
            run.Reap(Plant);
            siege.Fields.Renew(Plant, clock);
            Wet();
            Pass(2f);
            Wet();
            Pass(0.8f);
            Assert.That(Stage, Is.EqualTo(CropStage.Growing));
            Pass(0.3f);
            Assert.That(Stage, Is.EqualTo(CropStage.Mature));
        }

        [Test]
        public void AYoungPlantGivesBackWhatWasSownAlsoWhenTheFieldIsDugAway([Values] bool field)
        {
            Sow(CropKind.Wheat);
            for (int i = 0; i < 50 && world.Get(Plant) == Block.Crop; i++) run.Mine(field ? Soil : Plant, 0.1f);
            Assert.That((world.Get(Plant), run.Count(Crops.Seed(CropKind.Wheat)), run.Count(Crops.Fruit(CropKind.Wheat)), siege.Fields.Count), Is.EqualTo((Block.Air, 1, 0, 0)));
        }

        [Test]
        public void ABucketIsFilledAtWaterAndWatersTenFields()
        {
            Assert.That(run.Pour(Soil), Is.False);
            run.Give(Block.Bucket, 1);
            Assert.That(run.Pour(Soil), Is.False, "empty");
            var pond = new Cell(10, 5, 10);
            Assert.That(run.Scoop(pond), Is.False, "no water");
            world.SetWater(pond, World.Full);
            Assert.That(run.WaterAhead(10.5f, 8f, 10.5f, 0f, -1f, 0f), Is.EqualTo(pond));
            Assert.That((run.Scoop(pond), run.BucketWater, run.Scoop(pond)), Is.EqualTo((true, Run.BucketHolds, false)));
            Assert.That((run.Pour(Soil), run.BucketWater, run.Pour(Soil), run.BucketWater), Is.EqualTo((true, 9, false, 9)), "wet soil takes nothing");
            Sow(CropKind.Wheat);
            world.Set(Soil, Block.Tilled);
            Assert.That(run.Pour(Plant), Is.True, "over the plant");
            Assert.That(run.Pour(new Cell(1, 4, 1)), Is.False, "only fields");
        }

        [Test]
        public void CompostIsAStageAndEtherIsTheWholeWay([ValueSource(nameof(Kinds))] CropKind kind)
        {
            Ripen(kind);
            run.Give(Block.Compost, 5);
            run.Give(Block.EtherFeed, 5);
            Assert.That((run.Feed(Plant, Block.Compost, Feet), run.Feed(Plant, Block.EtherFeed, Feet), run.Count(Block.Compost), run.Count(Block.EtherFeed)), Is.EqualTo((Feeding.Grown, Feeding.Grown, 5, 5)));
            world.Set(Plant, Block.Crop, Crops.Look(kind, CropStage.Planted));
            Assert.That((run.Feed(Plant, Block.Compost, Feet), Stage), Is.EqualTo((Feeding.Fine, CropStage.Growing)));
            Assert.That((run.Feed(Soil, Block.Compost, Feet), Stage), Is.EqualTo((Feeding.Fine, CropStage.Mature)), "the soil under it does as well");
            world.Set(Plant, Block.Crop, Crops.Look(kind, CropStage.Planted));
            Assert.That((run.Feed(Plant, Block.EtherFeed, Feet), Stage, run.Count(Block.Compost), run.Count(Block.EtherFeed)), Is.EqualTo((Feeding.Fine, CropStage.Mature, 3, 4)));
            world.Set(Plant, Block.Air);
            Assert.That(run.Feed(Plant, Block.Compost, Feet), Is.EqualTo(Feeding.NoPlant));
        }

        [Test]
        public void FedTreesGrowToo([Values] bool ether)
        {
            world.Set(Soil, Block.Grass);
            Block sapling = Trees.Seed(TreeKind.Oak);
            run.Give(sapling, 1);
            run.Give(Block.Compost, 9);
            run.Give(Block.EtherFeed, 9);
            Assert.That(run.Place(Plant, sapling, Feet), Is.True);
            var ages = ether ? new[] { TreeAge.Grown } : new[] { TreeAge.Young, TreeAge.Middle, TreeAge.Grown };
            foreach (TreeAge age in ages) Assert.That((run.Feed(Plant, ether ? Block.EtherFeed : Block.Compost, Feet), Trees.AgeAt(world, Plant)), Is.EqualTo((Feeding.Fine, age)));
            Assert.That(run.Feed(Plant, Block.EtherFeed, Feet), Is.EqualTo(Feeding.Grown));
            Assert.That((run.Count(Block.Compost), run.Count(Block.EtherFeed)), Is.EqualTo(ether ? (9, 8) : (6, 9)));
            // And it is a whole tree: all its logs and a sapling.
            TreeInfo oak = Trees.Info(TreeKind.Oak);
            for (int i = 0; i < 500 && world.Get(Plant) != Block.Air; i++) run.Mine(Plant, 0.1f);
            Assert.That((run.Count(oak.Wood), run.Count(sapling), run.Count(Block.Branch)), Is.EqualTo((oak.Logs, 1, 0)));
        }

        [Test]
        public void ATreeWithoutRoomIsNotFed([Values] bool ether, [Values] bool inTheWay)
        {
            world.Set(Soil, Block.Grass);
            Block sapling = Trees.Seed(TreeKind.Oak), food = ether ? Block.EtherFeed : Block.Compost;
            run.Give(sapling, 1);
            run.Give(food, 1);
            run.Place(Plant, sapling, Feet);
            if (!inTheWay) world.Set(Plant.Up, Block.Stone);
            Assert.That((run.Feed(Plant, food, inTheWay ? Plant : Feet), run.Count(food), Trees.AgeAt(world, Plant)), Is.EqualTo((Feeding.NoRoom, 1, TreeAge.Sapling)));
        }

        [Test]
        public void TheFirstSeedsLieInTheEarth()
        {
            var found = new int[Crops.Count];
            for (int x = 0; x < 100; x++)
            for (int z = 0; z < 100; z++)
                foreach (Block ground in new[] { Block.Grass, Block.Mycelium, Block.Moss, Block.Dirt })
                {
                    Block seed = Crops.Lost(new Cell(x, 40, z), ground, true);
                    if (ground == Block.Moss) Assert.That(Crops.Lost(new Cell(x, 40, z), ground, false), Is.EqualTo(Block.Air), "not in the woods above");
                    if (seed == Block.Air) continue;
                    Assert.That(ground, Is.EqualTo(Crops.Sown(seed) == CropKind.Glowcap ? Block.Mycelium : Crops.Sown(seed) == CropKind.MoonGrass ? Block.Moss : Block.Grass));
                    found[(int)Crops.Sown(seed)]++;
                }
            foreach (CropKind kind in Kinds) Assert.That(found[(int)kind], Is.GreaterThan(300), kind.ToString());
        }

        [Test]
        public void HarvestsAreEatenButSeedsAreNot()
        {
            foreach (CropKind kind in Kinds)
            {
                Assert.That(Run.Meal(Crops.Fruit(kind)).food > 0f, Is.EqualTo(kind != CropKind.MoonGrass));
                if (Crops.Seed(kind) != Crops.Fruit(kind)) Assert.That(Run.Meal(Crops.Seed(kind)).food, Is.Zero);
                Assert.That((Crops.FruitOf(Crops.Fruit(kind)), Crops.Sown(Crops.Seed(kind)), Blocks.Base(Crops.Seed(kind))), Is.EqualTo((kind, kind, Block.Crop)));
            }
            Assert.That(new[] { Block.Bucket, Block.Compost, Block.EtherFeed }.All(i => Crops.IsItem(i) && Blocks.IsItem(i) && !Blocks.IsSapling(i)), Is.True);
        }

        [Test]
        public void MoonGrassIsNotAMeal()
        {
            run.Give(Crops.Fruit(CropKind.MoonGrass), 3);
            Assert.That((run.HasFood, run.Eat(), run.Eat(Crops.Fruit(CropKind.MoonGrass)), run.Count(Crops.Fruit(CropKind.MoonGrass))), Is.EqualTo((false, (Block?)null, false, 3)));
            run.Give(Crops.Fruit(CropKind.Glowcap), 1);
            Assert.That(run.HasFood, Is.True);
        }

        [Test]
        public void EverythingIsSaved()
        {
            run.Give(Block.Bucket, 1);
            run.Give(Crops.Fruit(CropKind.Tomato), 7);
            world.SetWater(new Cell(10, 5, 10), World.Full);
            run.Scoop(new Cell(10, 5, 10));
            Roof();
            Sow(CropKind.Wheat);
            run.Pour(Soil);
            siege.Fields.Water(Soil, 0f);
            Pass(1f);
            Save after = Save.FromBytes(new Save { Run = run, Body = new Body(world, Feet), Siege = siege }.ToBytes());
            Assert.That((after.Run.BucketWater, after.Run.Count(Crops.Fruit(CropKind.Tomato)), after.Siege.Fields.Count, after.Siege.Fields.Left(Plant)), Is.EqualTo((9, 7, 1, siege.Fields.Left(Plant))));
            Assert.That((after.Run.World.Get(Plant), after.Run.World.Look(Plant), Crops.IsWet(after.Run.World, Soil)), Is.EqualTo((Block.Crop, world.Look(Plant), true)));
            after.Siege.Fields.Tick(2f * Day);
            after.Siege.Fields.Tick(3f * Day);
            Assert.That(Crops.IsWet(after.Run.World, Soil), Is.False, "and dries on");
            Assert.That(after.Siege.Fields.Left(Plant), Is.EqualTo(4f).Within(0.02f));
        }
    }
}
