using System;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    /// <summary>The parts of greenhouses, how they join, and what grows under them.</summary>
    public sealed class GreenhouseTests
    {
        const float Day = Siege.DayLength;
        static readonly Cell Far = new Cell(2, 5, 2), Corner = new Cell(15, 5, 15), Soil = Corner + new Cell(2, -1, 2), Plant = Soil.Up;
        static readonly Pane[] Items = { Pane.Wall, Pane.Sill, Pane.Door, Pane.Roof, Pane.Ridge, Pane.Flat, Pane.Vent };
        World world;
        Run run;
        Siege siege;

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
            world.Set(Soil, Block.Tilled);
        }

        void Put(int x, int y, int z, Pane part, int side, bool open = false) => world.Set(Corner + new Cell(x, y, z), Block.Glazing, Glazing.Look(part, side, open));

        /// <summary>Five by five, two high, with a roof that rises along x and a door.</summary>
        void House()
        {
            for (int y = 0; y < 2; y++)
                for (int i = 0; i < 5; i++)
                {
                    Put(0, y, i, Pane.Wall, 1);
                    Put(4, y, i, Pane.Wall, 0);
                    if (i == 0 || i == 4) continue;
                    Put(i, y, 0, Pane.Wall, 3);
                    Put(i, y, 4, Pane.Wall, 2);
                }
            Put(2, 0, 0, Pane.Door, 3);
            Put(2, 1, 0, Pane.DoorTop, 3);
            foreach (int z in new[] { 0, 4 })
            {
                for (int x = 1; x < 4; x++) Put(x, 2, z, Pane.Wall, z == 0 ? 3 : 2);
                Put(2, 3, z, Pane.Wall, z == 0 ? 3 : 2);
            }
            for (int z = 0; z < 5; z++)
            {
                for (int i = 0; i < 2; i++)
                {
                    Put(i, 2 + i, z, Pane.Roof, 1);
                    Put(4 - i, 2 + i, z, Pane.Roof, 0);
                }
                Put(2, 4, z, Pane.Ridge, 0);
            }
        }

        /// <summary>A carrot in winter, when none grows outside.</summary>
        void SowInWinter(out float clock)
        {
            clock = (3 * Siege.DaysInSeason + 5) * Day;
            world.Set(Plant, Block.Crop, Crops.Look(CropKind.Carrot, CropStage.Planted));
            siege.Fields.Sow(Plant, clock);
            siege.Fields.Water(Soil, clock);
        }

        CropStage After(float clock, float days)
        {
            for (float end = clock + days * Day; clock < end - 0.01f;)
            {
                clock = Math.Min(end, clock + Day / 4f);
                siege.Fields.Water(Soil, clock);
                siege.Fields.Tick(clock);
            }
            return Crops.StageAt(world, Plant);
        }

        [Test]
        public void EveryPartIsMadeCarriedPutDownAndTakenBack()
        {
            Recipe[] recipes = { Recipe.GlassWall, Recipe.GlassSill, Recipe.GlassDoor, Recipe.GlassRoof, Recipe.GlassRidge, Recipe.GlassFlat, Recipe.GlassVent };
            for (int i = 0; i < Items.Length; i++)
            {
                Block item = Glazing.Item(Items[i]);
                var (thing, made) = Run.Made(recipes[i]);
                Assert.That((thing, Glazing.IsItem(item), Glazing.PartOf(item), Blocks.Base(item), Crops.IsItem(item)), Is.EqualTo((item, true, Items[i], Block.Glazing, false)));
                foreach (var (cost, count) in Run.Cost(recipes[i])) run.Give(cost, count);
                Assert.That(run.Craft(recipes[i]), Is.True, Items[i].ToString());
                Cell c = Far + new Cell(i * 3, 0, 8);
                Assert.That(run.Place(c, item, Far), Is.True, Items[i].ToString());
                Assert.That((world.Get(c), Glazing.PartOf(world.Look(c)), run.Count(item)), Is.EqualTo((Block.Glazing, Items[i], made - 1)));
                for (int k = 0; k < 200 && world.Get(c) != Block.Air; k++) run.Mine(c, 0.05f);
                Assert.That((world.Get(c), world.Get(c.Up), run.Count(item)), Is.EqualTo((Block.Air, Block.Air, made)), Items[i].ToString());
            }
        }

        [Test]
        public void ADoorIsTwoHighOpensAndComesOffWhole()
        {
            Cell c = Far + new Cell(4, 0, 4);
            run.Give(Glazing.Item(Pane.Door), 1);
            Assert.That(run.Place(c, Glazing.Item(Pane.Door), Far), Is.True);
            Assert.That((world.IsSolid(c), world.IsSolid(c.Up)), Is.EqualTo((true, true)));
            Assert.That(siege.Turn(c.Up), Is.True);
            Assert.That((world.IsSolid(c), world.IsSolid(c.Up), Glazing.IsOpen(world.Look(c))), Is.EqualTo((false, false, true)));
            siege.Turn(c);
            Assert.That((world.IsSolid(c), world.IsSolid(c.Up)), Is.EqualTo((true, true)));
            for (int k = 0; k < 200 && world.Get(c.Up) != Block.Air; k++) run.Mine(c.Up, 0.05f);
            Assert.That((world.Get(c), run.Count(Glazing.Item(Pane.Door))), Is.EqualTo((Block.Air, 1)));
        }

        [Test]
        public void CarrotsGrowInWinterOnlyUnderAWholeRoof()
        {
            SowInWinter(out float clock);
            Assert.That(After(clock, 4f), Is.EqualTo(CropStage.Planted), "outside");
            House();
            Assert.That(siege.Fields.IsSheltered(Plant), Is.True);
            clock += 4f * Day;
            Assert.That(After(clock, 3.3f), Is.EqualTo(CropStage.Growing), "inside");
            clock += 3.3f * Day;
            Cell hole = Corner + new Cell(0, 1, 2);
            world.Set(hole, Block.Air);
            Assert.That(siege.Fields.IsSheltered(Plant), Is.False, "a hole");
            Assert.That(After(clock, 4f), Is.EqualTo(CropStage.Growing), "it waits and loses nothing");
            clock += 4f * Day;
            Put(0, 1, 2, Pane.Wall, 1);
            Assert.That(After(clock, 3f), Is.EqualTo(CropStage.Mature));
        }

        [Test]
        public void OpenDoorsAndVentsDoNotSpoilAHouse()
        {
            House();
            siege.Turn(Corner + new Cell(2, 0, 0));
            Put(1, 3, 2, Pane.Vent, 1, true);
            Assert.That(siege.Fields.IsSheltered(Plant), Is.True);
        }

        [Test]
        public void StoneOverheadIsNoGreenhouseAndPlainGlassIs()
        {
            House();
            world.Set(Plant + new Cell(0, 4, 0), Block.Stone);
            Assert.That(siege.Fields.IsSheltered(Plant), Is.False, "stone");
            world.SetThing(Plant + new Cell(0, 4, 0), Blocks.Of(Block.Cube, Stuff.Glass));
            Assert.That(siege.Fields.IsSheltered(Plant), Is.True, "the glass of old");
            world.Set(Plant + new Cell(0, 9, 0), Block.Stone);
            for (int x = -8; x <= 8; x++) for (int z = -8; z <= 8; z++) world.Set(Plant + new Cell(x, 9, z), Block.Stone);
            Assert.That(siege.Fields.IsSheltered(Plant), Is.EqualTo(run.Light.Sky(Plant) >= 7));
        }

        [Test]
        public void RainComesInOnlyThroughAnOpenVent()
        {
            int day = Enumerable.Range(2, 200).First(d => siege.WeatherOn(d) == Weather.Rain);
            float noon = (day - 0.5f) * Day;
            House();
            siege.Fields.Tick(noon);
            Assert.That(Crops.IsWet(world, Soil), Is.False, "under glass");
            Cell under = Soil + new Cell(-1, 0, 0);
            world.Set(under, Block.Tilled);
            Put(1, 3, 2, Pane.Vent, 1);
            siege.Fields.Tick(noon);
            Assert.That(Crops.IsWet(world, under), Is.False, "a vent that is shut");
            siege.Turn(Corner + new Cell(1, 3, 2));
            siege.Fields.Tick(noon);
            Assert.That((Crops.IsWet(world, under), Crops.IsWet(world, Soil)), Is.EqualTo((true, false)), "an open one");
        }

        [Test]
        public void WallsGoRoundACornerAndRoofsEndInGables()
        {
            House();
            Assert.That(Glazing.Corner(world, Corner), Is.EqualTo(3));
            Assert.That(Glazing.Corner(world, Corner + new Cell(4, 0, 4)), Is.EqualTo(2));
            Assert.That(Glazing.Corner(world, Corner + new Cell(0, 0, 2)), Is.EqualTo(-1));
            Cell roof = Corner + new Cell(0, 2, 0), ridge = Corner + new Cell(2, 4, 4);
            Assert.That((Glazing.Ends(world, roof, 3), Glazing.Ends(world, roof, 2)), Is.EqualTo((true, false)));
            Assert.That((Glazing.Ends(world, ridge, 2), Glazing.Ends(world, ridge, 3)), Is.EqualTo((true, false)));
        }

        static Aim At(Cell hit, float x, float y, float z, int side) => new Aim { Hit = hit, Before = hit + Cell.Neighbours[side], X = hit.X + x, Y = hit.Y + y, Z = hit.Z + z, Side = side };

        [Test]
        public void PartsGoOnWhereTheNearestEdgeIs()
        {
            Cell c = new Cell(20, 5, 20);
            // From within, looking towards +x: the wall stands at the far edge.
            Assert.That(Glazing.Fit(world, At(c.Down, 0.5f, 1f, 0.5f, 2), Pane.Wall, 1f, 0.2f), Is.EqualTo((c, 0, false)));
            world.Set(c, Block.Glazing, Glazing.Look(Pane.Wall, 0));
            Assert.That(Glazing.Fit(world, At(c, 0.85f, 0.95f, 0.5f, 1), Pane.Wall, 1f, 0f), Is.EqualTo((c.Up, 0, true)));
            Assert.That(Glazing.Fit(world, At(c, 0.85f, 0.5f, 0.9f, 1), Pane.Wall, 1f, 0f), Is.EqualTo((c + new Cell(0, 0, 1), 0, true)));
            Assert.That(Glazing.Fit(world, At(c, 0.85f, 0.3f, 0.5f, 1), Pane.Roof, 1f, 0f), Is.EqualTo((c.Up, 0, true)));
            Cell roof = c.Up;
            world.Set(roof, Block.Glazing, Glazing.Look(Pane.Roof, 0));
            Assert.That(Glazing.Fit(world, At(roof, 0.1f, 0.8f, 0.5f, 3), Pane.Roof, 1f, 0f), Is.EqualTo((roof + new Cell(-1, 1, 0), 0, true)));
            Assert.That(Glazing.Fit(world, At(roof, 0.5f, 0.4f, 0.1f, 3), Pane.Roof, 1f, 0f), Is.EqualTo((roof + new Cell(0, 0, -1), 0, true)));
            Assert.That(Glazing.Fit(world, At(roof, 0.5f, 0.4f, 0.5f, 3), Pane.Ridge, 1f, 0f), Is.EqualTo((roof + new Cell(-1, 1, 0), 0, true)));
        }

        [Test]
        public void APaneIsPutThroughTheSameDoorAsEverythingElse()
        {
            run.Give(Glazing.Item(Pane.Roof), 2);
            Cell c = new Cell(20, 5, 20);
            world.Set(c, Block.Glazing, Glazing.Look(Pane.Wall, 2));
            Assert.That(run.Build(At(c, 0.5f, 0.9f, 0.85f, 5), Glazing.Item(Pane.Roof), Far, 0f, 1f), Is.True);
            Assert.That((world.Get(c.Up), world.Look(c.Up)), Is.EqualTo((Block.Glazing, Glazing.Look(Pane.Roof, 2))));
            // The next one hangs on the first by its edge alone.
            Assert.That(run.Build(At(c.Up, 0.5f, 0.8f, 0.1f, 3), Glazing.Item(Pane.Roof), Far, 0f, 1f), Is.True);
            Assert.That(world.Look(c.Up + new Cell(0, 1, -1)), Is.EqualTo(Glazing.Look(Pane.Roof, 2)));
            Assert.That(run.Count(Glazing.Item(Pane.Roof)), Is.EqualTo(0));
        }

        [Test]
        public void ABodyIsStoppedByThePaneAndNotByItsCell()
        {
            Cell c = new Cell(20, 5, 20);
            world.Set(c, Block.Glazing, Glazing.Look(Pane.Wall, 0));
            var body = new Body(world, c + new Cell(-2, 0, 0));
            for (int i = 0; i < 200; i++) body.Step(3f, 0f, false, 0.02f);
            Assert.That(body.X + body.HalfWidth, Is.EqualTo(c.X + 13f / 16f).Within(0.07f));
        }

        [Test]
        public void GlassLetsTheDayIn()
        {
            House();
            Assert.That(run.Light.Sky(Plant), Is.EqualTo(LightMap.Max));
        }
    }
}
