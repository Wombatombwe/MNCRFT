using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class ShapesTests
    {
        /// <summary>A floor of stone at height 4 with air above and light everywhere.</summary>
        static World Floor()
        {
            var world = new World(32, 24, 32);
            for (int z = 0; z < 32; z++)
            for (int x = 0; x < 32; x++)
            for (int y = 0; y < 4; y++) world.Set(new Cell(x, y, z), y == 0 ? Block.Bedrock : Block.Stone);
            world.Heart = new Cell(1, 1, 1);
            return world;
        }

        static IEnumerable<(Block shape, Stuff stuff)> Everything() =>
            from shape in Stuffs.All from stuff in Enum.GetValues(typeof(Stuff)).Cast<Stuff>() where Stuffs.Fits(shape, stuff) select (shape, stuff);

        static void Walk(Body body, float x, float z, float seconds, bool jump = false)
        {
            for (float t = 0f; t < seconds; t += 1f / 60f) body.Step(x, z, jump, 1f / 60f);
        }

        [Test]
        public void EveryThingCanBeMadePutDownAndTakenBack()
        {
            World world = Floor();
            var run = new Run(world);
            run.Give(Block.Iron, 3);
            run.Give(Block.Crystal, 3);
            run.Give(Block.Timber, 2);
            Assert.That(run.Craft(Recipe.IronPick) && run.Craft(Recipe.CrystalPick));
            Assert.That(Everything().Count(), Is.GreaterThan(400));
            Assert.That(Everything().Select(t => Blocks.Of(t.shape, t.stuff)).Distinct().Count(), Is.EqualTo(Everything().Count()));
            var c = new Cell(10, 4, 10);
            foreach (var (shape, stuff) in Everything())
            {
                Block thing = Blocks.Of(shape, stuff);
                var (raw, count, more, made) = Stuffs.Price(shape, stuff);
                Assert.That(run.CanMake(shape, stuff), Is.False, $"{shape} {stuff}");
                run.Give(raw, count);
                if (more != Block.Air) run.Give(more, 1);
                int before = run.Count(thing);
                Assert.That(run.Make(shape, stuff), $"{shape} {stuff}");
                Assert.That((run.Count(thing) - before, run.Raw(raw)), Is.EqualTo((made, 0)), $"{shape} {stuff}");
                Assert.That(run.Place(c, thing, new Cell(3, 4, 3)), $"{shape} {stuff}");
                Assert.That(world.Thing(c), Is.EqualTo(thing));
                for (int i = 0; i < 200 && world.Get(c) != Block.Air; i++) run.Mine(c, 0.1f);
                Assert.That((world.Get(c), run.Count(thing) - before), Is.EqualTo((Block.Air, made)), $"{shape} {stuff}");
                Assert.That(Cell.Sideways.All(s => world.Get(c + s) == Block.Air) && world.Get(c.Up) == Block.Air, $"{shape} {stuff} leaves nothing");
                run.Give(thing, -made);
            }
        }

        [Test]
        public void ABodyWalksUpStairsAndDownAgainWithoutJumping()
        {
            World world = Floor();
            for (int i = 0; i < 4; i++)
            {
                world.Set(new Cell(12 + i, 4 + i, 10), Block.Stairs, Shapes.Look(Stuff.Oak, 0));
                for (int y = 4; y < 4 + i; y++) world.Set(new Cell(12 + i, y, 10), Block.Stone);
                for (int x = 16; x < 20; x++) world.Set(new Cell(x, 4 + i, 10), Block.Stone);
            }
            var body = new Body(world, new Cell(10, 4, 10));
            Walk(body, 4f, 0f, 1.7f);
            Assert.That(body.Y, Is.EqualTo(8f).Within(0.02f));
            for (int i = 0; i < 100; i++)
            {
                body.Step(-4f, 0f, false, 1f / 60f);
                Assert.That(body.Grounded, $"at {body.X}, {body.Y}");
            }
            Assert.That(body.Y, Is.EqualTo(4f).Within(0.02f));
        }

        [Test]
        public void ABodyStandsOnHalfBlocksAndIsHeldByFences()
        {
            World world = Floor();
            world.Set(new Cell(12, 4, 10), Block.Slab, Shapes.Look(Stuff.Bricks));
            world.Set(new Cell(14, 4, 10), Block.Fence, Shapes.Look(Stuff.Oak));
            for (int z = 6; z < 15; z++) world.Set(new Cell(14, 4, z), Block.Fence, Shapes.Look(Stuff.Oak));
            var body = new Body(world, new Cell(10, 4, 10));
            Walk(body, 4f, 0f, 0.5f);
            Assert.That((body.Y, body.Feet.X), Is.EqualTo((4.5f, 12)));
            Walk(body, 4f, 0f, 2f);
            Assert.That(body.X, Is.LessThan(14.2f).And.GreaterThan(13.8f));
            Assert.That(world.Bears(new Cell(12, 4, 10)) && !world.IsSolid(new Cell(12, 4, 10)));
            // Under half a block below the ceiling there is no room to stand up in.
            world.Set(new Cell(6, 5, 10), Block.Slab, Shapes.Look(Stuff.Bricks, 1));
            world.Set(new Cell(5, 5, 10), Block.Slab, Shapes.Look(Stuff.Bricks, 1));
            body.MoveTo(new Cell(8, 4, 10));
            Walk(body, -4f, 0f, 2f);
            Assert.That(body.X, Is.EqualTo(7.3f).Within(0.1f));
        }

        [Test]
        public void ALadderIsClimbedAndNobodyFallsFromIt()
        {
            World world = Floor();
            for (int y = 4; y < 14; y++)
            {
                world.Set(new Cell(13, y, 10), Block.Stone);
                world.Set(new Cell(12, y, 10), Block.Ladder, Shapes.Look(Stuff.Iron, 0));
            }
            var body = new Body(world, new Cell(12, 4, 10));
            for (int i = 0; i < 300 && body.X < 13.2f; i++) body.Step(3f, 0f, false, 1f / 60f);
            Assert.That(body.Y, Is.InRange(14f, 14.4f), "up and over the edge");
            body.MoveTo(new Cell(12, 13, 10));
            float hurt = 0f;
            for (int i = 0; i < 600; i++)
            {
                body.Step(0f, 0f, false, 1f / 60f);
                hurt += body.LandingDamage;
            }
            Assert.That((body.Y, hurt), Is.EqualTo((4f, 0f)));
        }

        [Test]
        public void ThingsStandAsThePlayerLooks()
        {
            World world = Floor();
            var run = new Run(world);
            foreach (Block shape in new[] { Block.Stairs, Block.Slab, Block.Ladder, Block.Lantern, Block.Beam, Block.Bed }) run.Give(Blocks.Of(shape, Stuff.Birch), 9);
            world.Set(new Cell(15, 4, 10), Block.Stone);
            world.Set(new Cell(15, 5, 10), Block.Stone);
            var feet = new Cell(10, 4, 10);
            Aim See(float dx, float dy, float dz)
            {
                Assert.That(Sight.Find(world, 10.5f, 5.6f, 10.5f, dx, dy, dz, 8f, out Aim aim));
                return aim;
            }

            Aim wall = See(4.5f, -0.3f, 0f);
            Assert.That((wall.Hit, wall.Before, wall.Side), Is.EqualTo((new Cell(15, 5, 10), new Cell(14, 5, 10), 1)));
            Block Set(Aim aim, Block shape)
            {
                Assert.That(run.Build(aim, Blocks.Of(shape, Stuff.Birch), feet, 1f, 0f), shape.ToString());
                Block there = world.Get(aim.Before);
                Assert.That(there, Is.EqualTo(shape));
                return there;
            }

            int Pose(Cell c) => Shapes.Pose(world.Look(c));
            Set(wall, Block.Ladder);
            Assert.That(Pose(wall.Before), Is.EqualTo(0));
            world.Set(wall.Before, Block.Air);
            Set(wall, Block.Lantern);
            Assert.That((Pose(wall.Before), run.Light.Level(wall.Before)), Is.EqualTo((4, 15)));
            world.Set(wall.Before, Block.Air);
            Set(wall, Block.Beam);
            Assert.That(Pose(wall.Before), Is.EqualTo(1));
            world.Set(wall.Before, Block.Air);

            Aim ground = See(2f, -1.6f, 0f);
            Assert.That(ground.Side, Is.EqualTo(2));
            Set(ground, Block.Stairs);
            Assert.That(Pose(ground.Before), Is.EqualTo(0));
            world.Set(ground.Before, Block.Air);
            Set(ground, Block.Slab);
            Aim half = See(2f, -1.1f, 0f);
            Assert.That((half.Hit, half.Side), Is.EqualTo((ground.Before, 2)));
            Assert.That(run.Build(half, Blocks.Of(Block.Slab, Stuff.Birch), feet, 1f, 0f));
            Assert.That(world.Thing(ground.Before), Is.EqualTo(Blocks.Of(Block.Cube, Stuff.Birch)), "two halves are a whole");
            world.Set(ground.Before, Block.Air);
            Set(ground, Block.Bed);
            Assert.That(world.Get(ground.Before + new Cell(1, 0, 0)), Is.EqualTo(Block.BedHead));
            int beds = run.Count(Blocks.Of(Block.Bed, Stuff.Birch));
            Assert.That(run.Mine(ground.Before + new Cell(1, 0, 0), 9f));
            Assert.That((world.Get(ground.Before), run.Count(Blocks.Of(Block.Bed, Stuff.Birch))), Is.EqualTo((Block.Air, beds + 1)));
        }

        [Test]
        public void OneLooksThroughTheGapsOfAShape()
        {
            World world = Floor();
            world.Set(new Cell(13, 5, 10), Block.Slab, Shapes.Look(Stuff.Stone, 0));
            world.Set(new Cell(15, 5, 10), Block.Stone);
            Assert.That(Sight.Find(world, 10.5f, 5.8f, 10.5f, 1f, 0f, 0f, 8f, out Aim over) && over.Hit.X == 15);
            Assert.That(Sight.Find(world, 10.5f, 5.3f, 10.5f, 1f, 0f, 0f, 8f, out Aim at) && at.Hit.X == 13 && at.X == 13f);
        }

        [Test]
        public void AGateOpensAsAWholeAndKeepsItsStuff()
        {
            World world = Floor();
            var run = new Run(world);
            var siege = new Siege(run);
            var body = new Body(world, new Cell(5, 4, 5));
            for (int y = 4; y < 7; y++)
            for (int z = 10; z < 13; z++) world.Set(new Cell(12, y, z), Block.Gate, Shapes.Look(Stuff.Iron, 0));
            world.Set(new Cell(12, 4, 20), Block.Door, Shapes.Look(Stuff.Copper));
            world.Set(new Cell(12, 5, 20), Block.DoorTop, Shapes.Look(Stuff.Copper));
            Assert.That(siege.Turn(new Cell(12, 5, 11)) && siege.Turn(new Cell(12, 5, 20)));
            for (int y = 4; y < 7; y++)
            for (int z = 10; z < 13; z++) Assert.That((world.Get(12, y, z), world.IsSolid(new Cell(12, y, z))), Is.EqualTo((Block.OpenGate, false)));
            Assert.That((world.Get(12, 4, 20), world.Thing(new Cell(12, 5, 20))), Is.EqualTo((Block.OpenDoor, Blocks.Of(Block.Door, Stuff.Copper))));
            siege.Turn(new Cell(12, 4, 10));
            siege.Tick(0.1f, body);
            Assert.That(world.Thing(new Cell(12, 6, 12)), Is.EqualTo(Blocks.Of(Block.Gate, Stuff.Iron)));
            Assert.That(world.Get(12, 6, 12), Is.EqualTo(Block.Gate));
        }

        [Test]
        public void LightAndWaterMindTheShapes()
        {
            World world = Floor();
            var run = new Run(world);
            for (int z = 8; z < 15; z++)
            for (int x = 8; x < 15; x++)
            {
                world.Set(new Cell(x, 7, z), Block.Slab, Shapes.Look(Stuff.Slate));
                if (x == 8 || x == 14 || z == 8 || z == 14)
                    for (int y = 4; y < 7; y++) world.Set(new Cell(x, y, z), Block.Stone);
            }
            Assert.That(run.Light.Level(new Cell(11, 5, 11)), Is.Zero, "a roof of half blocks keeps the light out");
            Assert.That(run.Light.Level(new Cell(11, 7, 11)), Is.GreaterThan(10), "and is itself in the light");
            world.Set(new Cell(8, 5, 11), Block.Window, Shapes.Look(Stuff.Oak, 0));
            Assert.That(run.Light.Level(new Cell(9, 5, 11)), Is.GreaterThan(8), "a window lets it in");
            Assert.That((world.Dams(new Cell(8, 5, 11)), world.Dams(new Cell(11, 4, 11))), Is.EqualTo((true, false)));
            world.Set(new Cell(8, 5, 11), Block.Fence, Shapes.Look(Stuff.Oak));
            Assert.That(world.Dams(new Cell(8, 5, 11)), Is.False);
        }

        [Test]
        public void ASaveKeepsStuffAndPose()
        {
            var world = Generator.Create(7, 64);
            var run = new Run(world);
            var c = Generator.SpawnCell(world) + new Cell(3, 4, 3);
            int i = 0;
            foreach (var (shape, stuff) in Everything().Take(300))
            {
                world.SetThing(c + new Cell(i % 20, i / 400, i / 20 % 20), Blocks.Of(shape, stuff), i % 8);
                run.Give(Blocks.Of(shape, stuff), 1 + i % 5);
                i++;
            }
            var save = new Save { Run = run, Body = new Body(world, Generator.SpawnCell(world)), Siege = new Siege(run) };
            Run after = Save.FromBytes(save.ToBytes()).Run;
            for (int k = 0; k < i; k++)
            {
                Cell at = c + new Cell(k % 20, k / 400, k / 20 % 20);
                Assert.That((after.World.Get(at), after.World.Look(at)), Is.EqualTo((world.Get(at), world.Look(at))));
            }
            Assert.That(after.Bag.Size, Is.EqualTo(run.Bag.Size).And.GreaterThan(300));
            for (int item = 1; item < Blocks.Kinds; item++) Assert.That(after.Count((Block)item), Is.EqualTo(run.Count((Block)item)));
        }

        [Test]
        public void AnyWoodAndAnyRockDo()
        {
            var run = new Run(Floor());
            run.Give(Block.Birch, 1);
            run.Give(Block.Timber, 1);
            Assert.That(run.Have(Block.Timber), Is.EqualTo(2));
            Assert.That(run.Craft(Recipe.Door));
            Assert.That((run.Count(Block.Birch), run.Count(Block.Timber), run.Count(Block.Door)), Is.EqualTo((0, 0, 1)));
        }

        [Test]
        public void EveryShapeIsDrawnInsideItsCell()
        {
            World world = Floor();
            var c = new Cell(10, 4, 10);
            foreach (var (shape, stuff) in Everything())
                for (int pose = 0; pose < 8; pose++)
                {
                    Block block = Blocks.IsDoor(shape) || Blocks.IsHatch(shape) ? Block.Air : shape;
                    if (block == Block.Air) continue;
                    world.Set(c, block, Shapes.Look(stuff, pose));
                    var boxes = Shapes.Draw(world, c, block);
                    Assert.That(boxes.Count, Is.InRange(block == Block.Cube ? 0 : 1, 60), $"{shape} {stuff}");
                    foreach (Box b in boxes)
                    {
                        Assert.That(b.X0 < b.X1 && b.Y0 < b.Y1 && b.Z0 < b.Z1, $"{shape} {stuff} {pose}: a box without a size");
                        Assert.That(Math.Min(b.X0, Math.Min(b.Y0, b.Z0)), Is.GreaterThanOrEqualTo(-0.01f), $"{shape} {stuff} {pose}");
                        Assert.That(Math.Max(b.X1, Math.Max(b.Y1, b.Z1)), Is.LessThanOrEqualTo(16.01f), $"{shape} {stuff} {pose}");
                    }
                }
        }

        [Test]
        public void AHordeGetsPastFencesAndUpStairs()
        {
            World world = Floor();
            var paths = new Paths(world);
            for (int z = 0; z < 32; z++) world.Set(new Cell(15, 4, z), Block.Fence, Shapes.Look(Stuff.Oak));
            var prey = new Cell(20, 4, 16);
            for (int i = 0; i < 40; i++) paths.Work(prey, 100000);
            Assert.That(paths.Next(new Cell(14, 4, 16), out Cell next) && next.X == 15, "through it, there is no other way");
            world.Set(new Cell(14, 4, 16), Block.Stairs, Shapes.Look(Stuff.Oak, 0));
            Assert.That(world.Bears(new Cell(14, 4, 16)) && world.Bears(new Cell(14, 5, 16)));
        }

        [Test]
        public void CopperAndGoldLieInTheRock([Values(1, 2)] int seed)
        {
            var world = new World(new Land(seed));
            world.Ensure(new Cell(0, 100, 0), 2);
            int copper = 0, gold = 0, iron = 0, rock = 0;
            for (int y = 2; y < Generator.Ground(world) - 10; y++)
            for (int z = -32; z < 32; z++)
            for (int x = -32; x < 32; x++)
            {
                Block block = world.Get(new Cell(x, y, z));
                if (Blocks.IsSolid(block)) rock++;
                if (block == Block.CopperOre) copper++;
                else if (block == Block.GoldOre) gold++;
                else if (block == Block.Iron) iron++;
            }
            TestContext.WriteLine($"iron {iron}, copper {copper}, gold {gold} of {rock}");
            Assert.That(copper, Is.InRange(iron / 3, iron * 3));
            Assert.That(gold, Is.InRange(iron / 8, iron));
        }

        /// <summary>All boxes of a cell in sixteenths of the world.</summary>
        static List<Box> Boxes(World world, Cell c)
        {
            if (Blocks.IsOpaque(world.Get(c))) return new List<Box> { new Box(c.X * 16, c.Y * 16, c.Z * 16, c.X * 16 + 16, c.Y * 16 + 16, c.Z * 16 + 16) };
            return Shapes.Draw(world, c, world.Get(c)).Select(b => new Box(b.X0 + c.X * 16, b.Y0 + c.Y * 16, b.Z0 + c.Z * 16, b.X1 + c.X * 16, b.Y1 + c.Y * 16, b.Z1 + c.Z * 16)).ToList();
        }

        static bool Touch(World world, Cell a, Cell b)
        {
            const float near = 0.05f;
            List<Box> others = Boxes(world, b);
            return Boxes(world, a).Any(p => others.Any(q => p.X0 <= q.X1 + near && q.X0 <= p.X1 + near && p.Y0 <= q.Y1 + near && q.Y0 <= p.Y1 + near && p.Z0 <= q.Z1 + near && q.Z0 <= p.Z1 + near));
        }

        static readonly Stuff[] Kinds = { Stuff.Oak, Stuff.Bricks, Stuff.Iron, Stuff.Crystal };

        [Test]
        public void WhatMeetsAtACornerHoldsTogether([Values(0, 1)] int right, [Values(2, 3)] int ahead)
        {
            // A row along x, a corner, a row along z; every thing with every other, whichever way the corner itself looks.
            World world = Floor();
            var c = new Cell(10, 4, 10);
            Cell a = c + Cell.Sideways[right], b = c + Cell.Sideways[ahead];
            Block[] lines = { Block.Fence, Block.Wall, Block.Bars, Block.Window, Block.Gate, Block.Panel, Block.Beam, Block.Pillar, Block.Stone };
            Block[] corners = { Block.Fence, Block.Wall, Block.Bars, Block.Window, Block.Pillar, Block.Beam, Block.Panel };
            var open = new List<string>();
            foreach (Stuff stuff in Kinds)
            foreach (Stuff mixed in Kinds)
            foreach (Block corner in corners)
            foreach (Block first in lines)
            foreach (Block second in lines)
            foreach (int pose in new[] { 0, 1, 2, 3 })
            {
                if (corner == Block.Beam && pose > 0 || !Stuffs.Fits(corner, stuff) || !Fits(first) || !Fits(second)) continue;
                // Half blocks against a wall make a corner with their own kind only.
                if (corner == Block.Panel && (first != Block.Panel || second != Block.Panel)) continue;
                Put(a, first, mixed, first == Block.Beam ? 1 : first == Block.Panel ? 2 : 3);
                Put(b, second, mixed, second == Block.Beam ? 2 : second == Block.Panel ? 0 : 1);
                Put(c, corner, stuff, pose);
                if (corner == Block.Panel && pose != 0 && pose != 2) continue;
                bool pane = corner == Block.Window || corner == Block.Bars;
                // A window looks for others of its kind only.
                bool sees(Block other) => corner != Block.Window || other == Block.Window || other == Block.Bars;
                // Posts may stand free in front of a wall or of each other.
                bool free(Block other) => (corner == Block.Pillar || corner == Block.Beam) && (other == Block.Panel || other == Block.Pillar || other == Block.Stone);
                if (!Touch(world, c, a) && !free(first) && (!pane || pose >= 2 || sees(first) && Bends(first))) open.Add($"{stuff} {corner} {pose} x {mixed} {first}");
                if (!Touch(world, c, b) && !free(second) && (!pane || pose < 2 || sees(second) && Bends(second))) open.Add($"{stuff} {corner} {pose} z {mixed} {second}");

                void Put(Cell at, Block shape, Stuff of, int how) => world.Set(at, shape, shape == Block.Stone ? (byte)0 : Shapes.Look(of, how));
                bool Fits(Block shape) => shape == Block.Stone || Stuffs.Fits(shape, mixed);
            }
            Assert.That(open.Distinct(), Is.Empty);

            // Those a lattice turns to when they come from its side.
            bool Bends(Block other) => other == Block.Fence || other == Block.Wall || other == Block.Bars || other == Block.Window || other == Block.Gate;
        }

        [Test]
        public void ACornerOfALatticeHasNoLooseEnds()
        {
            World world = Floor();
            var c = new Cell(10, 4, 10);
            world.Set(c, Block.Bars, Shapes.Look(Stuff.Oak, 2));
            Assert.That(Boxes(world, c).Min(b => b.X0) == 160 && Boxes(world, c).Max(b => b.X1) == 176, "alone it is straight");
            world.Set(c + new Cell(-1, 0, 0), Block.Bars, Shapes.Look(Stuff.Oak, 2));
            world.Set(c + new Cell(0, 0, 1), Block.Bars, Shapes.Look(Stuff.Oak, 0));
            List<Box> corner = Boxes(world, c);
            Assert.That((corner.Min(b => b.X0), corner.Max(b => b.Z1)), Is.EqualTo((160f, 176f)));
            Assert.That(corner.Max(b => b.X1) < 170 && corner.Min(b => b.Z0) > 166, "nothing sticks out");
            // One walks around it, not through it, and not into thin air.
            var walls = new List<Box>();
            Shapes.Walls(world, c, Block.Bars, walls);
            Assert.That(walls.Max(b => b.X1), Is.LessThan(10.7f));
        }

        [Test]
        public void WhatIsPutBesideALineGoesOnInIt()
        {
            World world = Floor();
            var run = new Run(world);
            foreach (Block shape in new[] { Block.Bars, Block.Window, Block.Gate })
            {
                run.Give(Blocks.Of(shape, Stuff.Oak), 9);
                world.Set(new Cell(12, 4, 10), Block.Fence, Shapes.Look(Stuff.Oak));
                // He looks along the row and would have it across.
                Assert.That(Sight.Find(world, 15.5f, 5f, 10.5f, -1f, -0.2f, 0f, 8f, out Aim aim) && aim.Before.Equals(new Cell(13, 4, 10)));
                Assert.That(run.Build(aim, Blocks.Of(shape, Stuff.Oak), new Cell(15, 4, 10), -1f, 0f));
                Assert.That(Shapes.Pose(world.Look(aim.Before)) >> 1, Is.EqualTo(1), shape.ToString());
                Assert.That(Touch(world, aim.Before, aim.Hit));
                world.Set(aim.Before, Block.Air);
            }
        }

        [Test]
        public void WhatStandsUponAnotherHoldsTogether()
        {
            World world = Floor();
            var low = new Cell(10, 4, 10);
            var open = new List<string>();
            (Block, int)[] below = { (Block.Slab, 0), (Block.Fence, 0), (Block.Wall, 0), (Block.Pillar, 0), (Block.Beam, 0), (Block.Beam, 1), (Block.Gate, 0), (Block.Bars, 0), (Block.Window, 0) },
                above = { (Block.Fence, 0), (Block.Wall, 0), (Block.Pillar, 0), (Block.Beam, 0), (Block.Bars, 0), (Block.Window, 0), (Block.Gate, 0), (Block.Slab, 1), (Block.Stairs, 4) };
            Block[] furniture = { Block.Table, Block.Chair, Block.Bench, Block.Bed, Block.Carpet, Block.Planter, Block.Vase, Block.Brazier, Block.Barrel, Block.Lantern };
            foreach (Stuff stuff in Kinds)
            {
                foreach (var (b, how) in below)
                foreach (var (a, top) in above)
                    Try(b, how, a, top);
                foreach (Block thing in furniture) Try(Block.Slab, 0, thing, 0);
                Try(Block.Lantern, 1, Block.Beam, 1);
                Try(Block.Lantern, 1, Block.Slab, 1);

                void Try(Block b, int how, Block a, int top)
                {
                    if (!Stuffs.Fits(b, stuff) || !Stuffs.Fits(a, stuff)) return;
                    world.Set(low, b, Shapes.Look(stuff, how));
                    world.Set(low.Up, a, Shapes.Look(stuff, top));
                    // Two that leave the middle free, and a gate on a single post, have nothing to do with each other.
                    if ((b == Block.Slab || b == Block.Beam && how > 0) && (a == Block.Slab || a == Block.Stairs)) return;
                    if (a == Block.Gate && (b == Block.Fence || b == Block.Wall || b == Block.Beam)) return;
                    if (!Touch(world, low, low.Up)) open.Add($"{stuff}: {a} on {b} {how}");
                }
            }
            Assert.That(open, Is.Empty);
        }

        [Test]
        public void NoGapIsLeftBetweenABlockAndTheWaterBelow()
        {
            World world = Floor();
            for (int z = 5; z < 15; z++)
            for (int x = 5; x < 15; x++)
            {
                world.Set(new Cell(x, 3, z), Block.Air);
                world.SetWater(new Cell(x, 3, z), World.Full);
            }
            for (int x = 7; x < 11; x++) world.Set(new Cell(x, 4, 8), Block.Planks);
            world.Set(new Cell(8, 4, 12), Block.Slab, Shapes.Look(Stuff.Oak));
            var mesh = new MeshData();
            Mesher.Build(world, new LightMap(world), new Cell(0, 0, 0), mesh);
            int deep = 0, high = 0;
            for (int i = 0; i < mesh.VertexCount; i++)
            {
                float x = mesh.Positions[i * 3], y = mesh.Positions[i * 3 + 1], z = mesh.Positions[i * 3 + 2];
                if (x < 5.5f || x > 13.5f || z < 7.5f || z > 13.5f || y < 3.3f || y > 4.03f) continue;
                // Only the outline: what is under a block lies behind its dipped edge.
                bool outline(float v, float a, float b) => Math.Abs(v - a) < 0.03f || Math.Abs(v - b) < 0.03f;
                if (!outline(z, 8f, 9f) && !outline(x, 7f, 11f) && !outline(z, 12f, 13f) && !outline(x, 8f, 9f)) continue;
                if (x > 7.03f && x < 10.97f && z > 8.03f && z < 8.97f) continue;
                if (y < 3 + World.Surface) deep++;
                else
high++;
            }
            Assert.That((deep > 20, high), Is.EqualTo((true, 0)), "every lower edge is under the surface");
        }

        [Test]
        public void ARoundedBlockLeavesNoSlitBesideAShape([Values(Block.Timber, Block.Bricks, Block.Stone, Block.Planks)] Block whole)
        {
            World world = Floor();
            var light = new LightMap(world);
            var mesh = new MeshData();
            var c = new Cell(10, 8, 10);
            var open = new HashSet<string>();
            int held = 0;
            world.Set(c, whole);
            foreach (var (shape, stuff) in Everything().GroupBy(t => t.shape).Select(g => g.First()))
            {
                if (shape == Block.Cube || !Blocks.IsShape(shape)) continue;
                for (int side = 0; side < 6; side++)
                for (int pose = 0; pose < 8; pose++)
                {
                    Cell n = Cell.Neighbours[side], at = c + n;
                    world.Set(at, shape, Shapes.Look(stuff, pose));
                    // Whether what the shape does not draw comes up to the rim of the block.
                    bool rim = Shapes.Draw(world, at, shape).Any(b => (n.X > 0 ? b.X0 == 0 : n.X < 0 ? b.X1 == 16 : n.Y > 0 ? b.Y0 == 0 : n.Y < 0 ? b.Y1 == 16 : n.Z > 0 ? b.Z0 == 0 : b.Z1 == 16)
                        && (n.X == 0 && (b.X0 < 1 || b.X1 > 15) || n.Y == 0 && (b.Y0 < 1 || b.Y1 > 15) || n.Z == 0 && (b.Z0 < 1 || b.Z1 > 15)));
                    Mesher.BuildOne(world, light, c, mesh);
                    for (int i = 0; i < mesh.VertexCount && rim; i++)
                    {
                        if ((mesh.Sides[i] & 7) != side) continue;
                        held++;
                        for (int k = 0; k < 3; k++)
                        {
                            float v = mesh.Positions[i * 3 + k] * 16f;
                            if (v != 0f && v != 1f && v != 15f && v != 16f) open.Add($"{shape} {side}");
                        }
                    }
                    world.Set(at, Block.Air);
                }
            }
            Assert.That(open, Is.Empty);
            Assert.That(held, Is.GreaterThan(1000));
        }

        [Test]
        public void GatesSideBySideLeaveNoSlit()
        {
            World world = Floor();
            foreach (Stuff stuff in Kinds)
            {
                Cell a = new Cell(10, 4, 10), b = new Cell(11, 4, 10);
                world.Set(a, Block.Gate, Shapes.Look(stuff, 2));
                world.Set(b, Block.Gate, Shapes.Look(stuff, 2));
                Assert.That(Touch(world, a, b), stuff.ToString());
            }
        }
    }
}
