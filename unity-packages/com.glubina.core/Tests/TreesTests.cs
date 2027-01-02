using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class TreesTests
    {
        static readonly Cell Foot = new Cell(16, 1, 16);
        static IEnumerable<TreeKind> Kinds() => Enum.GetValues(typeof(TreeKind)).Cast<TreeKind>().Where(k => k != TreeKind.None);

        static World Field()
        {
            var world = new World(32, 40, 32);
            for (int x = 0; x < 32; x++) for (int z = 0; z < 32; z++) world.Set(new Cell(x, 0, z), Block.Dirt);
            return world;
        }

        static List<Cell> Left(World world)
        {
            var left = new List<Cell>();
            world.Find(Blocks.IsTree, (c, _) => left.Add(c));
            return left;
        }

        static void Chop(Run run, Cell c)
        {
            for (int i = 0; i < 2000; i++) if (run.Mine(c, 0.05f)) return;
            Assert.Fail("It does not give way.");
        }

        [Test]
        public void EveryKindIsDescribed()
        {
            Assert.That(Kinds().Select(k => (int)k), Is.EqualTo(Enumerable.Range(1, Trees.Count - 1)));
            foreach (TreeKind kind in Kinds())
            {
                TreeInfo info = Trees.Info(kind);
                Assert.That(Blocks.IsTrunk(info.Wood) || info.Wood == Block.Cactus, kind.ToString());
                Assert.That((info.Logs > 0 != info.Branches > 0, info.High > 0 && info.High <= info.Tall, info.Half > 0f && info.Half < 1f), Is.EqualTo((true, true, true)), kind.ToString());
            }
        }

        [Test]
        public void ATreeFallsWholeAwayFromTheBlowAndLeavesAStump([ValueSource(nameof(Kinds))] TreeKind kind)
        {
            World world = Field();
            TreeInfo info = Trees.Info(kind);
            Assert.That(Trees.Plant(world, Foot, kind), Is.True);
            Assert.That(Trees.Plant(world, Foot, kind), Is.False, "two in one place");
            foreach (Cell c in Left(world)) Assert.That((Trees.Foot(world, c), Trees.KindAt(world, c)), Is.EqualTo((Foot, kind)));
            var run = new Run(world) { Facing = (3f, 4f) };
            var falls = new List<Fall>();
            world.TreeFell += falls.Add;
            // Hit anywhere on the trunk.
            Chop(run, Foot + new Cell(0, info.High - 1, 0));
            Assert.That(falls.Count, Is.EqualTo(1));
            Assert.That((falls[0].Foot, falls[0].Kind, falls[0].Uprooted), Is.EqualTo((Foot, kind, false)));
            Assert.That((falls[0].X, falls[0].Z), Is.EqualTo((0.6f, 0.8f)));
            Assert.That(world.Get(Foot), Is.EqualTo(Block.Stump));
            Assert.That(Left(world).All(c => c.Y == Foot.Y), Is.True, "nothing hangs in the air");
            Chop(run, Foot);
            Assert.That(Left(world), Is.Empty);
            Assert.That(falls.Count, Is.EqualTo(1));
            Assert.That(run.Count(Blocks.Item(info.Wood)), Is.EqualTo(info.Logs));
            Assert.That(run.Count(Block.Branch), Is.EqualTo(info.Branches));
            Assert.That(run.Count(Block.Berries), Is.EqualTo(info.Fruit));
            // Every grown tree gives its own sapling, always; the small ones of yards are young for ever.
            Assert.That((Trees.Seed(kind) == Block.Air, Saplings(run).Count), Is.EqualTo((Trees.IsSmall(kind), Trees.IsSmall(kind) ? 0 : 1)));
            if (!Trees.IsSmall(kind)) Assert.That((run.Count(Trees.Seed(kind)), Trees.KindOf(Trees.Seed(kind))), Is.EqualTo((1, kind)));
        }

        [Test]
        public void DugOutFromBelowItTakesTheStumpAlong()
        {
            World world = Field();
            Trees.Plant(world, Foot, TreeKind.Oak);
            var run = new Run(world);
            Fall? fall = null;
            world.TreeFell += f => fall = f;
            Chop(run, Foot.Down);
            Assert.That(fall?.Uprooted, Is.True);
            Assert.That(Left(world), Is.Empty);
            Assert.That(run.Count(Block.Timber), Is.EqualTo(Trees.Info(TreeKind.Oak).Logs));
        }

        [Test]
        public void ABlastThrowsItAway()
        {
            World world = Field();
            Trees.Plant(world, Foot, TreeKind.Birch);
            Fall? fall = null;
            world.TreeFell += f => fall = f;
            Assert.That(new Run(world).Blast(Foot.Up, Foot + new Cell(-2, 0, 0)), Is.True);
            // Unity counts the last digit another way than .NET does.
            Assert.That(fall?.X, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(fall?.Z, Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void WhatIsGnawedThroughComesDown()
        {
            World world = Field();
            var falls = new List<Fall>();
            world.TreeFell += falls.Add;
            Trees.Plant(world, Foot, TreeKind.Redwood);
            world.Set(Foot + new Cell(1, 2, 0), Block.Air);
            Assert.That((falls.Count, world.Get(Foot)), Is.EqualTo((1, Block.Stump)));
            Assert.That(Left(world).All(c => c.Y == Foot.Y), Is.True);
            world.Set(Foot, Block.Air);
            Assert.That((falls.Count, Left(world).Count), Is.EqualTo((1, 0)), "a stump does not fall");
            Trees.Plant(world, Foot, TreeKind.Oak);
            world.Set(Foot, Block.Air);
            Assert.That((falls.Count, falls.Last().Uprooted, Left(world).Count), Is.EqualTo((2, true, 0)));
        }

        [Test]
        public void WhoeverBuildsOverTheFootClearsTheTree()
        {
            World world = Field();
            Trees.Plant(world, Foot, TreeKind.Redwood);
            world.Set(Foot, Block.Stone);
            Assert.That(Left(world), Is.Empty);
        }

        [Test]
        public void OneBumpsIntoTheTrunkButNotIntoItsCell()
        {
            World world = Field();
            Trees.Plant(world, Foot, TreeKind.Birch);
            var body = new Body(world, new Cell(14, 1, 16));
            for (int i = 0; i < 60; i++) body.Step(3f, 0f, false, 0.05f);
            Assert.That(body.X, Is.EqualTo(16.5f - Trees.Info(TreeKind.Birch).Half - body.HalfWidth).Within(0.16f));
            // Past it at the edge of the cell.
            Assert.That(Sight.Find(world, 14f, 1.5f, 16.1f, 1f, 0f, 0f, 5f, out Aim aside), Is.False, aside.Hit.ToString());
            Assert.That(Sight.Find(world, 14f, 1.5f, 16.5f, 1f, 0f, 0f, 5f, out Aim aim), Is.True);
            Assert.That((aim.Hit, aim.Side), Is.EqualTo((Foot, 1)));
            world.Set(Foot, Block.Stump, (ushort)TreeKind.Birch);
            Assert.That(Sight.Find(world, 14f, 1.8f, 16.5f, 1f, 0f, 0f, 5f, out _), Is.False, "over the stump");
        }

        [Test]
        public void TreesDifferButStayTheSameInTheirPlace()
        {
            var seen = new HashSet<(int, int)>();
            var shapes = new int[Trees.Shapes];
            for (int x = 0; x < 40; x++)
            for (int z = 0; z < 40; z++)
            {
                var c = new Cell(x * 5, 160, z * 5);
                int shape = Trees.ShapeAt(c);
                Assert.That((Trees.ShapeAt(c), Trees.TurnAt(c)), Is.EqualTo((shape, Trees.TurnAt(c))));
                Assert.That(Trees.TurnAt(c), Is.InRange(0f, 360f));
                shapes[shape]++;
                seen.Add((shape, (int)Trees.TurnAt(c)));
            }
            Assert.That(shapes.All(n => n > 130 && n < 280), Is.True, string.Join(" ", shapes));
            Assert.That(seen.Count, Is.GreaterThan(1000));
        }

        [Test]
        public void TheFallHastensHitsAndSprings()
        {
            Assert.That((Trees.Lean(0f), Trees.Lean(Trees.HitTime), Trees.Lean(9f)), Is.EqualTo((0f, 88f, 87f)));
            for (float t = 0.05f; t <= Trees.HitTime; t += 0.05f) Assert.That(Trees.Lean(t), Is.GreaterThan(Trees.Lean(t - 0.05f)));
            Assert.That(Trees.Lean(1f) - Trees.Lean(0.5f), Is.GreaterThan(4f * Trees.Lean(0.3f)));
            Assert.That(Trees.Lean(33f / 24), Is.EqualTo(83f).Within(0.01f));
            Assert.That(Trees.Lean(Trees.HitTime, 44f), Is.EqualTo(44f).Within(0.01f));
        }

        [Test]
        public void ItLiesOnTheLandAsItIs()
        {
            World world = Field();
            Assert.That(Trees.Rest(world, Foot, 1f, 0f, 6f), Is.InRange(84f, 92f));
            for (int y = 1; y < 4; y++) for (int z = 0; z < 32; z++) for (int x = 20; x < 32; x++) world.Set(new Cell(x, y, z), Block.Stone);
            Assert.That(Trees.Rest(world, Foot, 1f, 0f, 6f), Is.InRange(40f, 70f), "against a wall");
            Assert.That(Trees.Rest(world, Foot, -1f, 0f, 6f), Is.InRange(84f, 92f));
            for (int x = 20; x < 32; x++) for (int z = 0; z < 32; z++) for (int y = 0; y < 4; y++) world.Set(new Cell(x, y, z), Block.Air);
            Assert.That(Trees.Rest(world, Foot, 1f, 0f, 3f), Is.InRange(84f, 112f));
        }

        [Test]
        public void TreesOfTheLandStandOnTheGroundWithAllOfTheirTrunk()
        {
            var land = new Land(4);
            var found = new Dictionary<TreeKind, int>();
            int hanging = 0, all = 0;
            var many = new Dictionary<Biome, int>();
            for (int i = 0, columns = 0; i < 2600 && columns < 120; i++)
            {
                int cx = i % 51 * 13 - 330, cz = i / 51 * 13 - 330;
                Biome biome = land.BiomeAt(cx * 16 + 8, cz * 16 + 8);
                many.TryGetValue(biome, out int had);
                if (had >= 12) continue;
                many[biome] = had + 1;
                columns++;
                Column column = land.Make(cx, cz);
                for (int y = 1; y < World.EndlessHeight; y++)
                for (int z = 0; z < 16; z++)
                for (int x = 0; x < 16; x++)
                {
                    Block block = column.Get(x, y, z);
                    Assert.That(Blocks.IsLeaves(block) && y > Land.Sea + 8 && land.RuinAt(new Cell(cx * 16 + x, y, cz * 16 + z)) == null, Is.False, $"{block} of an old tree");
                    if (block != Block.Tree) continue;
                    var kind = (TreeKind)column.LookAt(x, y, z);
                    found[kind] = found.TryGetValue(kind, out int n) ? n + 1 : 1;
                    all++;
                    if (!Blocks.IsSolid(column.Get(x, y - 1, z))) hanging++;
                    for (int up = 1; up < Trees.Info(kind).High; up++) Assert.That(Blocks.IsBole(column.Get(x, y + up, z)), Is.True, $"{kind} at {x} {y} {z}");
                }
            }
            TestContext.WriteLine($"{all} trees, {hanging} over a hole; " + string.Join(", ", found.OrderBy(f => f.Key).Select(f => $"{f.Key} {f.Value}")));
            Assert.That(hanging, Is.LessThanOrEqualTo(all / 50));
            foreach (TreeKind kind in Kinds()) Assert.That(found.ContainsKey(kind) || kind == TreeKind.YoungCherry, Is.True, kind.ToString());
        }

        [Test]
        public void TreesAndStumpsAreSaved()
        {
            var world = new World(new Land(4));
            world.Ensure(world.Land.Camp);
            Cell a = world.Land.Camp + new Cell(3, 30, 3), b = a + new Cell(4, 0, 0);
            Assert.That(Trees.Plant(world, a, TreeKind.Redwood) && Trees.Plant(world, b, TreeKind.LanternTree), Is.True);
            Trees.Fell(world, a, 1f, 0f);
            Column column = world.ColumnAt(a.X >> 4, a.Z >> 4);
            byte[] packed = ColumnPacker.Pack(column);
            Column back = ColumnPacker.Unpack(column.X, column.Z, World.EndlessHeight, packed);
            Assert.That((back.Get(a.X, a.Y, a.Z), (TreeKind)back.LookAt(a.X, a.Y, a.Z)), Is.EqualTo((Block.Stump, TreeKind.Redwood)));
        }

        // ---- Saplings and growing

        static IEnumerable<TreeKind> Growing() => Kinds().Where(k => !Trees.IsSmall(k));
        static List<Block> Saplings(Run run) => Kinds().Select(Trees.Seed).Where(s => s != Block.Air && run.Count(s) > 0).ToList();
        static readonly Cell Away = new Cell(1, 1, 1);

        static bool Plant(Run run, Cell c, TreeKind kind)
        {
            run.Give(Trees.Seed(kind), 1);
            bool done = run.Place(c, Trees.Seed(kind), Away);
            if (!done) run.Give(Trees.Seed(kind), -1);
            return done;
        }

        [Test]
        public void ASaplingGrowsThroughAllAgesInTwoDaysEach([ValueSource(nameof(Growing))] TreeKind kind)
        {
            World world = Field();
            var run = new Run(world);
            var grove = new Grove(world);
            run.Planted += c => grove.Add(c, 100f);
            if (kind == TreeKind.Cactus) world.Set(Foot.Down, Block.Sand);
            Assert.That(Plant(run, Foot, kind), Is.True);
            Assert.That((run.Count(Trees.Seed(kind)), world.Get(Foot), world.Thing(Foot)), Is.EqualTo((0, Block.Sapling, Trees.Seed(kind))));
            Assert.That((Trees.KindAt(world, Foot), Trees.AgeAt(world, Foot), world.IsSolid(Foot)), Is.EqualTo((kind, TreeAge.Sapling, false)));
            TreeAge[] ages = { TreeAge.Young, TreeAge.Middle, TreeAge.Grown };
            float two = 2f * Siege.DayLength;
            for (int i = 0; i < 3; i++)
            {
                grove.Grow(100f + two * (i + 1) - 1f, Away);
                Assert.That(Trees.AgeAt(world, Foot), Is.EqualTo(i == 0 ? TreeAge.Sapling : ages[i - 1]), "a little early");
                grove.Grow(100f + two * (i + 1), Away);
                Assert.That((Trees.KindAt(world, Foot), Trees.AgeAt(world, Foot), world.Get(Foot)), Is.EqualTo((kind, ages[i], Block.Tree)));
                // Of the trunk as much as belongs to the age, and nothing left of the one before.
                Assert.That(Left(world).Count, Is.EqualTo(Trees.Cells(kind, ages[i]).Count()));
                foreach (Cell c in Left(world)) Assert.That(Trees.Foot(world, c), Is.EqualTo(Foot));
            }
            Assert.That(grove.Count, Is.Zero);
            Chop(run, Foot);
            Assert.That(run.Count(Trees.Seed(kind)), Is.EqualTo(1));
        }

        [Test]
        public void OnlyBranchesFallFromYoungTrees([ValueSource(nameof(Growing))] TreeKind kind, [Values(TreeAge.Young, TreeAge.Middle)] TreeAge age, [Values] bool below)
        {
            World world = Field();
            Trees.Plant(world, Foot, kind, age);
            var run = new Run(world);
            Fall? fall = null;
            world.TreeFell += f => fall = f;
            int logs = run.Count(Blocks.Item(Trees.Info(kind).Wood));
            Chop(run, below ? Foot.Down : Foot);
            Assert.That((fall?.Kind, fall?.Age, fall?.Uprooted), Is.EqualTo(((TreeKind?)kind, (TreeAge?)age, (bool?)below)));
            if (!below) Chop(run, Foot);
            Assert.That(Left(world), Is.Empty);
            // A cactus counts as earth, and some has been dug.
            Assert.That((run.Count(Block.Branch), run.Count(Blocks.Item(Trees.Info(kind).Wood)), Saplings(run).Count, run.Count(Block.Berries)), Is.EqualTo((age == TreeAge.Young ? 3 : 6, logs + (below && kind == TreeKind.Cactus ? 1 : 0), 0, 0)));
        }

        [Test]
        public void ASaplingDugUpComesBack([Values] bool below)
        {
            World world = Field();
            var run = new Run(world);
            Plant(run, Foot, TreeKind.Birch);
            Chop(run, below ? Foot.Down : Foot);
            Assert.That((world.Get(Foot), run.Count(Trees.Seed(TreeKind.Birch)), run.Count(Block.Branch)), Is.EqualTo((Block.Air, 1, 0)));
        }

        [Test]
        public void AroundEveryTreeIsRoomForItWhenGrown()
        {
            World world = Field();
            var run = new Run(world);
            // A wild one.
            Trees.Plant(world, Foot, TreeKind.Oak);
            float oak = Trees.Info(TreeKind.Oak).Wide, birch = Trees.Info(TreeKind.Birch).Wide;
            for (int x = 1; x < 12; x++)
            {
                Cell c = Foot + new Cell(x, 0, 0);
                bool fits = x >= oak + birch;
                Assert.That(Plant(run, c, TreeKind.Birch), Is.EqualTo(fits), x.ToString());
                Assert.That(run.Refused, Is.EqualTo(fits ? Planting.Fine : Planting.TooClose));
                if (fits) break;
                Assert.That(run.Neighbour, Is.EqualTo(TreeKind.Oak));
            }
            // A sapling already needs all the room it will have, and a greater one wants more.
            Cell young = Foot + new Cell((int)Math.Ceiling(oak + birch), 0, 0);
            Assert.That(world.Get(young), Is.EqualTo(Block.Sapling));
            Assert.That(Plant(run, young + new Cell(0, 0, 3), TreeKind.Birch), Is.False);
            Assert.That(run.Neighbour, Is.EqualTo(TreeKind.Birch));
            Assert.That(Plant(run, young + new Cell(0, 0, 4), TreeKind.Redwood), Is.False);
            Assert.That(Plant(run, young + new Cell(0, 0, 4), TreeKind.Birch), Is.True);
            // What is left of a felled one takes no room.
            Trees.Fell(world, Foot, 1f, 0f);
            world.Set(Foot + new Cell(1, -1, 0), Block.Sand);
            Assert.That(Plant(run, Foot + new Cell(1, 0, 0), TreeKind.Cactus), Is.True);
        }

        [Test]
        public void ATreeOnALedgeIsANeighbourToo()
        {
            World world = Field();
            var run = new Run(world);
            for (int y = 1; y < 4; y++) world.Set(Foot + new Cell(2, y - 1, 0), Block.Dirt);
            Trees.Plant(world, Foot + new Cell(2, 3, 0), TreeKind.Birch);
            Assert.That(Plant(run, Foot, TreeKind.Oak), Is.False);
            Assert.That(run.Refused, Is.EqualTo(Planting.TooClose));
        }

        [Test]
        public void EveryKindHasItsGround([ValueSource(nameof(Growing))] TreeKind kind)
        {
            World world = Field();
            var run = new Run(world);
            void Try(bool grows, params Block[] grounds)
            {
                foreach (Block ground in grounds)
                {
                    world.Set(Foot.Down, ground);
                    Assert.That(Plant(run, Foot, kind), Is.EqualTo(grows), ground.ToString());
                    Assert.That(run.Refused, Is.EqualTo(grows ? Planting.Fine : Planting.NoSoil));
                    world.Set(Foot, Block.Air);
                }
            }
            Block[] earth = { Block.Grass, Block.Dirt, Block.Mud, Block.Mycelium, Block.Tilled }, sand = { Block.Sand, Block.RedSand };
            Try(kind != TreeKind.Cactus, earth);
            Try(kind == TreeKind.Cactus || kind == TreeKind.Palm, sand);
            // Whatever else there is to stand on.
            Try(false, Enumerable.Range(1, 255).Select(i => (Block)i).Where(b => Blocks.IsKnown((byte)b) && Blocks.IsSolid(b) && !Blocks.IsTree(b) && !earth.Contains(b) && !sand.Contains(b)).ToArray());
        }

        [Test]
        public void WhatIsInTheWayHoldsItUpOnly()
        {
            World world = Field();
            var run = new Run(world);
            var grove = new Grove(world);
            run.Planted += c => grove.Add(c, 0f);
            Plant(run, Foot, TreeKind.Oak);
            Cell roof = Foot + new Cell(0, 2, 0);
            world.Set(roof, Block.Planks);
            float six = 6f * Siege.DayLength;
            grove.Grow(six, Away);
            Assert.That((Trees.AgeAt(world, Foot), world.Get(roof)), Is.EqualTo((TreeAge.Sapling, Block.Planks)));
            world.Set(roof, Block.Air);
            // Nobody gets a trunk around him.
            grove.Grow(six, Foot);
            Assert.That(Trees.AgeAt(world, Foot), Is.EqualTo(TreeAge.Sapling));
            // All it has missed it makes up for.
            grove.Grow(six, Away);
            Assert.That((Trees.AgeAt(world, Foot), grove.Count), Is.EqualTo((TreeAge.Grown, 0)));
        }

        [Test]
        public void ThoseThatAreGoneAreForgottenAndWildOnesStayAsTheyAre()
        {
            World world = Field();
            var run = new Run(world);
            var grove = new Grove(world);
            run.Planted += c => grove.Add(c, 0f);
            Plant(run, Foot, TreeKind.Oak);
            Trees.Plant(world, new Cell(4, 1, 4), TreeKind.YoungOak);
            world.Set(Foot, Block.Air);
            grove.Grow(1e5f, Away);
            Assert.That((grove.Count, world.Get(Foot), Trees.KindAt(world, new Cell(4, 1, 4))), Is.EqualTo((0, Block.Air, TreeKind.YoungOak)));
        }

        [Test]
        public void PlantedTreesAreSavedAndGrowOn()
        {
            var world = new World(new Land(4));
            world.Ensure(world.Land.Camp);
            Cell c = world.Land.Camp + new Cell(3, 30, 3);
            world.Set(c.Down, Block.Dirt);
            var run = new Run(world);
            var siege = new Siege(run);
            Assert.That(Plant(run, c, TreeKind.Maple), Is.True);
            run.Give(Block.Branch, 2);
            Assert.That(siege.Grove.Count, Is.EqualTo(1));
            Save back = Save.FromBytes((new Save { Run = run, Body = new Body(world, world.Land.Camp), Siege = siege }).ToBytes());
            Assert.That((Trees.KindAt(back.Run.World, c), Trees.AgeAt(back.Run.World, c), back.Siege.Grove.Count, back.Run.Count(Block.Branch)), Is.EqualTo((TreeKind.Maple, TreeAge.Sapling, 1, 2)));
            back.Siege.Grove.Grow(back.Siege.Clock + 2f * Siege.DayLength, world.Land.Camp);
            Assert.That(Trees.AgeAt(back.Run.World, c), Is.EqualTo(TreeAge.Young));
        }

        [Test]
        public void TorchesAreMadeOfBranchesAsWellAsOfWood()
        {
            var run = new Run(Field());
            int had = run.Count(Block.Torch), timber = run.Count(Block.Timber);
            run.Give(Block.Coal, 2 - run.Count(Block.Coal));
            run.Give(Block.Branch, 1);
            Assert.That(run.Craft(Recipe.BranchTorches), Is.False, "one is too few");
            run.Give(Block.Branch, 2);
            Assert.That(run.Craft(Recipe.BranchTorches), Is.True);
            Assert.That((run.Count(Block.Torch) - had, run.Count(Block.Branch), run.Count(Block.Coal), run.Count(Block.Timber)), Is.EqualTo((4, 1, 1, timber)));
            // The old way stays as it was.
            run.Give(Block.Timber, 1);
            Assert.That(run.Craft(Recipe.Torches), Is.True);
            Assert.That((run.Count(Block.Torch) - had, run.Count(Block.Branch), run.Count(Block.Timber)), Is.EqualTo((8, 1, timber)));
        }
    }
}
