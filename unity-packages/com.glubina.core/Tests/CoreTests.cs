using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Glubina.Core.Tests
{
    public class CoreTests
    {
        static World Filled(int x, int y, int z, Block block, int solidRows)
        {
            var world = new World(x, y, z);
            for (int i = 0; i < world.CellCount; i++)
                if (world.CellAt(i).Y < solidRows) world.Set(world.CellAt(i), block);
            return world;
        }

        [Test]
        public void CellIndexRoundTrips()
        {
            var world = new World(5, 7, 3);
            for (int i = 0; i < world.CellCount; i++)
                Assert.That(world.Index(world.CellAt(i)), Is.EqualTo(i));
        }

        [Test]
        public void SameSeedGivesSameWorldAndOtherSeedDoesNot()
        {
            World a = Generator.Create(7, 64), b = Generator.Create(7, 64), c = Generator.Create(8, 64);
            int different = 0;
            for (int i = 0; i < a.CellCount; i++)
            {
                Cell cell = a.CellAt(i);
                Assert.That(b.Get(cell), Is.EqualTo(a.Get(cell)));
                if (c.Get(cell) != a.Get(cell)) different++;
            }
            Assert.That(different, Is.GreaterThan(1000));
        }

        [Test]
        public void EverySeedCanBeWon([Range(1, 12)] int seed)
        {
            World world = Generator.Create(seed, 96);
            var found = new Dictionary<(Layer, Block), int>();
            int tunnels = 0, ground = Generator.Ground(world);
            for (int i = 0; i < world.CellCount; i++)
            {
                Cell c = world.CellAt(i);
                Block block = world.Get(c);
                if (block == Block.Air && c.Y < ground) tunnels++;
                var key = (Generator.LayerAt(world, c.Y), block);
                found[key] = found.TryGetValue(key, out int n) ? n + 1 : 1;
            }
            int Has(Layer layer, Block block) => found.TryGetValue((layer, block), out int n) ? n : 0;

            Assert.That(Has(Layer.Roots, Block.Timber), Is.GreaterThan(50));
            Assert.That(Has(Layer.Roots, Block.Coal), Is.GreaterThan(50));
            Assert.That(Has(Layer.Stone, Block.Iron), Is.GreaterThan(100));
            Assert.That(Has(Layer.Crystal, Block.Crystal), Is.GreaterThan(100));
            Assert.That(Has(Layer.Ember, Block.Heart), Is.EqualTo(1));
            Assert.That(world.Get(world.Heart), Is.EqualTo(Block.Heart));
            Assert.That(world.Get(world.Hearth), Is.EqualTo(Block.Hearth));
            Assert.That(found.Where(f => f.Key.Item2 == Block.Chest).Sum(f => f.Value), Is.GreaterThan(0));
            Assert.That(tunnels, Is.InRange(5000, world.CellCount / 2));

            Cell spawn = Generator.SpawnCell(world);
            Assert.That(world.IsSolid(spawn), Is.False);
            Assert.That(world.IsSolid(spawn.Down), Is.True);
        }

        [Test]
        public void LightUpdatesMatchAFullRebuild([Values(1, 2, 3)] int seed)
        {
            var random = new Random(seed);
            World world = Filled(20, 20, 20, Block.Stone, 14);
            var light = new LightMap(world);
            Block[] choices = { Block.Air, Block.Air, Block.Air, Block.Stone, Block.Torch, Block.Crystal };
            for (int round = 0; round < 20; round++)
            {
                for (int i = 0; i < 100; i++)
                    world.Set(world.CellAt(random.Next(world.CellCount)), choices[random.Next(choices.Length)]);
                var fresh = new LightMap(world);
                for (int i = 0; i < world.CellCount; i++)
                {
                    Cell c = world.CellAt(i);
                    Assert.That(light.Sky(c), Is.EqualTo(fresh.Sky(c)), $"sky {c} round {round}");
                    Assert.That(light.Lamp(c), Is.EqualTo(fresh.Lamp(c)), $"lamp {c} round {round}");
                }
            }
        }

        [Test]
        public void TorchFadesOneLevelPerBlock()
        {
            var world = new World(20, 5, 5);
            for (int x = 0; x < 20; x++)
            for (int z = 0; z < 5; z++)
                world.Set(new Cell(x, 4, z), Block.Stone);
            var light = new LightMap(world);
            world.Set(new Cell(2, 2, 2), Block.Torch);
            Assert.That(light.Lamp(new Cell(2, 2, 2)), Is.EqualTo(14));
            Assert.That(light.Lamp(new Cell(7, 2, 2)), Is.EqualTo(9));
            world.Set(new Cell(2, 2, 2), Block.Air);
            Assert.That(light.Lamp(new Cell(7, 2, 2)), Is.Zero);
        }

        [Test]
        public void WorksAreMadeStandAndAreTakenBack()
        {
            Assert.That(Works.All.Distinct().Count(), Is.EqualTo(15));
            var world = new World(20, 12, 20);
            for (int x = 0; x < 20; x++) for (int z = 0; z < 20; z++) world.Set(new Cell(x, 0, z), Block.Stone);
            var run = new Run(world);
            int at = 0;
            foreach (Block work in Works.All)
            {
                Assert.That((Blocks.IsWork(work), Blocks.IsSolid(work), Blocks.IsOpaque(work), Blocks.IsShape(work), Blocks.IsItem(work), Blocks.IsArmour(work), Blocks.Item(work)), Is.EqualTo((true, true, true, false, false, false, work)), work.ToString());
                Assert.That(Blocks.Info(work).Hardness, Is.GreaterThan(0f));
                Assert.That(run.Build(work), Is.False, "nothing to make it of");
                var (item, count, more, moreCount, made) = Works.Price(work);
                Assert.That(Blocks.IsWork(item) || Blocks.IsWork(more), Is.False);
                run.Give(item, count);
                if (more != Block.Air) run.Give(more, moreCount);
                Assert.That(run.Build(work), Is.True, work.ToString());
                Assert.That((run.Count(work), run.Count(item), more == Block.Air ? 0 : run.Count(more)), Is.EqualTo((made, 0, 0)));
                Assert.That(run.Bag.Find(work), Is.GreaterThanOrEqualTo(0));
                var c = new Cell(2 + at % 8 * 2, 1, 2 + at / 8 * 2);
                Assert.That(run.Place(c, work, new Cell(19, 5, 19)), Is.True, work.ToString());
                Assert.That((world.Get(c), run.Count(work)), Is.EqualTo((work, made - 1)));
                for (int i = 0; i < 400 && world.Get(c) == work; i++) run.Mine(c, 0.05f);
                Assert.That((world.Get(c), run.Count(work)), Is.EqualTo((Block.Air, made)), work.ToString());
                at++;
            }
            for (int i = 0; i < 256; i++) Assert.That(Blocks.IsKnown((byte)i), Is.EqualTo(i < 255 && !(i >= 157 && i < 182)));
            Assert.That(run.Build(Block.Stone), Is.False);
        }

        [Test]
        public void WorksHaveTheirPicturesInTheOldLookToo()
        {
            try
            {
                Mesher.Use(new[] { Block.Stone, Block.Gears }.Select((b, i) => new SolidModel { Block = b, Variants = 1, Picture = i * 6, Inset = new float[6] }).ToArray(), true);
                var world = new World(16, 16, 16);
                world.Set(new Cell(4, 4, 4), Block.Stone);
                world.Set(new Cell(8, 4, 4), Block.Gears);
                var mesh = new MeshData();
                Mesher.Build(world, new LightMap(world), new Cell(0, 0, 0), mesh, true);
                Assert.That(mesh.Solids.Single().Model, Is.EqualTo(1));
                Assert.That(mesh.Tiles.Distinct(), Is.EqualTo(new[] { (int)Block.Stone }));
            }
            finally { Mesher.Use(Array.Empty<SolidModel>()); }
        }

        [Test]
        public void TheHallKeepsItsRunes()
        {
            try
            {
                Mesher.Use(new[] { new SolidModel { Block = Block.Vault, Variants = 1, Inset = new float[6] } });
                var world = new World(32, 16, 32) { Heart = new Cell(16, 4, 16) };
                Cell rune = world.Heart + new Cell(7, -1, 0), plain = world.Heart + new Cell(3, -1, 0);
                world.Set(rune, Block.Vault);
                world.Set(plain, Block.Vault);
                var found = new List<Solid>();
                int runes = 0;
                for (int x = 0; x < 2; x++)
                {
                    var mesh = new MeshData();
                    Mesher.Build(world, new LightMap(world), new Cell(x, 0, 1), mesh, true);
                    found.AddRange(mesh.Solids);
                    runes += mesh.Tiles.Count(t => t == Mesher.RuneTile);
                }
                Assert.That(found.Count, Is.EqualTo(1), "only the plain one is made of parts");
                Assert.That(runes, Is.GreaterThan(0));
            }
            finally { Mesher.Use(Array.Empty<SolidModel>()); }
        }

        [Test]
        public void BlocksOfPartsKnowTheirNeighbours()
        {
            float[] Deep(float d) => Enumerable.Repeat(d, 6).ToArray();
            Mesher.Use(new[]
            {
                new SolidModel { Block = Block.Stone, Variants = 4, Picture = 0, Inset = Deep(0.07f) },
                new SolidModel { Block = Block.Bricks, Variants = 2, Picture = 24, Inset = Deep(0.03f) }
            });
            try
            {
                // Along x: air, stone, bricks, plaster. All of them lie on plaster, open at the top.
                var world = new World(6, 5, 5);
                for (int x = 0; x < 6; x++) for (int z = 0; z < 5; z++) world.Set(new Cell(x, 0, z), Block.Plaster);
                world.Set(new Cell(1, 1, 2), Block.Stone);
                world.Set(new Cell(2, 1, 2), Block.Bricks);
                world.Set(new Cell(3, 1, 2), Block.Plaster);
                var light = new LightMap(world);
                var near = new MeshData();
                Mesher.Build(world, light, new Cell(0, 0, 0), near, true);
                Assert.That(near.Solids.Count, Is.EqualTo(2));
                Solid stone = near.Solids.Single(s => s.Model == 0), bricks = near.Solids.Single(s => s.Model == 1);
                // Seen from -x, the top and both sides, not from the bricks and not from below.
                Assert.That(stone.Sides, Is.EqualTo(0b110110));
                Assert.That(bricks.Sides, Is.EqualTo(0b110100));
                Assert.That(near.Around.Count, Is.EqualTo((4 + 3) * Solid.PerSide));
                int firstOf(Solid s) => near.Solids.IndexOf(s) == 0 ? 0 : (near.Solids[0].Sides == stone.Sides ? 4 : 3) * Solid.PerSide;
                // The top is the second side of the stone that is seen and the first one of the bricks.
                float[] Edges(int from) => near.Around.Skip(from + 12).Take(4).ToArray();
                Assert.That(Edges(firstOf(stone) + Solid.PerSide), Is.EqualTo(new[] { Solid.Open, 0.03f, Solid.Open, Solid.Open }));
                Assert.That(Edges(firstOf(bricks)), Is.EqualTo(new[] { Solid.GoesOn, 0f, Solid.Open, Solid.Open }));

                // Further off the same faces are flat, with the pictures of the same variant.
                var far = new MeshData();
                Mesher.Build(world, light, new Cell(0, 0, 0), far);
                Assert.That(far.Solids, Is.Empty);
                Assert.That(far.Tiles.Count(t => t >= Mesher.SolidTiles), Is.EqualTo((4 + 3) * 4));
                int picture = stone.Variant * 6 + 2;
                Assert.That(far.Tiles, Does.Contain(Mesher.SolidTiles + (picture >> 2)));

                // A few layers at a time give the same as all of them at once.
                foreach ((MeshData whole, bool close) in new[] { (near, true), (far, false) })
                {
                    var pieces = new MeshData();
                    for (int y = 0; y < World.ChunkSize; y += 4) Mesher.Build(world, light, new Cell(0, 0, 0), pieces, close, y, y + 4);
                    Assert.That(pieces.Positions, Is.EqualTo(whole.Positions));
                    Assert.That(pieces.Triangles, Is.EqualTo(whole.Triangles));
                    Assert.That(pieces.Tiles, Is.EqualTo(whole.Tiles));
                    Assert.That(pieces.Solids, Is.EqualTo(whole.Solids));
                    Assert.That(pieces.Around, Is.EqualTo(whole.Around));
                }
            }
            finally { Mesher.Use(Array.Empty<SolidModel>()); }
        }

        /// <summary>Stones and boards go on in the next block, so each look of a block must always have the same looks beside it.</summary>
        [Test]
        public void EveryLookHasAlwaysTheSameNeighbours([Values(1, 2, 3, 4)] int many)
        {
            var beside = new Dictionary<(int look, Cell way), int>();
            for (int x = -9; x < 9; x++) for (int y = 0; y < 9; y++) for (int z = -9; z < 9; z++)
                foreach (Cell way in Cell.Neighbours)
                {
                    var key = (Mesher.VariantAt(new Cell(x, y, z), many), way);
                    int there = Mesher.VariantAt(new Cell(x, y, z) + way, many);
                    if (beside.TryGetValue(key, out int known)) Assert.That(there, Is.EqualTo(known));
                    beside[key] = there;
                }
            Assert.That(beside.Count, Is.EqualTo(many * 6));
        }

        [Test]
        public void LeavesHaveAFormerLook()
        {
            foreach (Block block in new[] { Block.Leaves, Block.Blossom, Block.RedLeaves, Block.AcaciaLeaves, Block.PalmLeaves })
                Assert.That(Mesher.Only(new SolidModel { Block = block }), Is.False, $"{block}");
            Assert.That(Mesher.Only(new SolidModel { Block = Block.Granite }), Is.True);
        }

        [Test]
        public void NothingFallsWithoutSupports()
        {
            World world = Filled(32, 32, 32, Block.Stone, 28);
            var run = new Run(world);
            for (int x = 4; x < 28; x++)
            for (int z = 4; z < 28; z++) world.Set(new Cell(x, 8, z), Block.Air);
            for (int i = 0; i < 200; i++) run.Tick(0.05f, new Cell(16, 8, 16));
            for (int x = 4; x < 28; x++)
            for (int z = 4; z < 28; z++) Assert.That((world.Get(new Cell(x, 8, z)), world.Get(new Cell(x, 9, z))), Is.EqualTo((Block.Air, Block.Stone)));
        }

        static Run RunIn(World world) => new Run(world);
        static readonly Cell Far = new Cell(1, 30, 1);

        [Test]
        public void MiningTakesTimeAndGivesTheBlock()
        {
            Run run = RunIn(Filled(8, 32, 8, Block.Stone, 20));
            var c = new Cell(4, 19, 4);
            Assert.That(run.Mine(c, 0.5f), Is.False);
            Assert.That(run.MiningProgress, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(run.Mine(c, 0.6f), Is.True);
            Assert.That(run.Count(Block.Stone), Is.EqualTo(1));
            Assert.That(run.World.Get(c), Is.EqualTo(Block.Air));
        }

        [Test]
        public void SlateNeedsTheIronPick()
        {
            World world = Filled(8, 32, 8, Block.Slate, 20);
            for (int x = 0; x < 3; x++) world.Set(new Cell(x, 19, 0), Block.Iron);
            world.Set(new Cell(3, 19, 0), Block.Timber);
            Run run = RunIn(world);
            Assert.That(run.Mine(new Cell(5, 19, 5), 100f), Is.False);
            Assert.That(run.Craft(Recipe.IronPick), Is.False);
            for (int x = 0; x < 4; x++) Assert.That(run.Mine(new Cell(x, 19, 0), 100f), Is.True);
            Assert.That(run.Craft(Recipe.IronPick), Is.True);
            Assert.That(run.Count(Block.Iron), Is.Zero);
            Assert.That(run.Mine(new Cell(5, 19, 5), 100f), Is.True);
        }

        [Test]
        public void PlacingRespectsThePlayerAndNeedsAnAnchor()
        {
            Run run = RunIn(Filled(8, 32, 8, Block.Stone, 20));
            var feet = new Cell(4, 20, 4);
            Assert.That(run.Place(feet, Block.Support, feet), Is.False);
            Assert.That(run.Place(feet.Up, Block.Support, feet), Is.False);
            Assert.That(run.Place(new Cell(6, 25, 6), Block.Support, feet), Is.False);
            Assert.That(run.Place(new Cell(6, 20, 6), Block.Support, feet), Is.True);
            Assert.That(run.Count(Block.Support), Is.EqualTo(5));
        }

        [Test]
        public void MiningUnderATorchReturnsIt()
        {
            Run run = RunIn(Filled(8, 32, 8, Block.Stone, 20));
            var spot = new Cell(6, 20, 6);
            Assert.That(run.Place(spot, Block.Torch, Far), Is.True);
            Assert.That(run.Mine(spot.Down, 10f), Is.True);
            Assert.That(run.World.Get(spot), Is.EqualTo(Block.Air));
            Assert.That(run.Count(Block.Torch), Is.EqualTo(8));
        }

        [Test]
        public void DarknessKillsOnlyWhenTheLampIsOut()
        {
            World world = Filled(8, 32, 8, Block.Stone, 32);
            var feet = new Cell(4, 5, 4);
            world.Set(feet, Block.Air);
            world.Set(feet.Up, Block.Air);
            Run run = RunIn(world);
            for (int i = 0; i < 175; i++) run.Tick(1f, feet);
            Assert.That(run.Health, Is.EqualTo(Run.MaxHealth));
            for (int i = 0; i < 60; i++) run.Tick(1f, feet);
            Assert.That(run.LampOn, Is.False);
            Assert.That(run.State, Is.EqualTo(RunState.Lost));
        }

        [Test]
        public void TakingTheHeartWins()
        {
            World world = Filled(16, 32, 16, Block.Stone, 20);
            for (int i = 0; i < 3; i++)
            {
                world.Set(new Cell(i, 19, 0), Block.Iron);
                world.Set(new Cell(i, 19, 1), Block.Crystal);
            }
            world.Set(new Cell(3, 19, 0), Block.Timber);
            world.Set(new Cell(3, 19, 1), Block.Timber);
            var heart = new Cell(8, 19, 8);
            world.Set(heart, Block.Heart);
            Run run = RunIn(world);
            for (int i = 0; i < 4; i++) run.Mine(new Cell(i, 19, 0), 100f);
            Assert.That(run.Craft(Recipe.IronPick), Is.True);
            Assert.That(run.Mine(heart, 100f), Is.False);
            for (int i = 0; i < 4; i++) run.Mine(new Cell(i, 19, 1), 100f);
            Assert.That(run.Craft(Recipe.CrystalPick), Is.True);
            Assert.That(run.Mine(heart, 100f), Is.False, "the Keeper lives");
            run.FreeHeart();
            Assert.That(run.Mine(heart, 100f), Is.True);
            Assert.That(run.State, Is.EqualTo(RunState.Won));
        }

        static (float x, float y, float z) Corner(MeshData mesh, int triangle, Cell chunk)
        {
            int at = mesh.Triangles[triangle] * 3;
            const int size = World.ChunkSize;
            return (mesh.Positions[at] + chunk.X * size, mesh.Positions[at + 1] + chunk.Y * size, mesh.Positions[at + 2] + chunk.Z * size);
        }

        [Test]
        public void MeshFacesPointOutwardAndEdgesAreWorn()
        {
            var world = new World(16, 16, 16);
            world.Set(new Cell(8, 8, 8), Block.Grass);
            var mesh = new MeshData();
            Mesher.Build(world, new LightMap(world), new Cell(0, 0, 0), mesh);
            for (int t = 0; t < mesh.Triangles.Count; t += 3)
            {
                var (ax, ay, az) = Corner(mesh, t, default);
                var (bx, by, bz) = Corner(mesh, t + 1, default);
                var (cx, cy, cz) = Corner(mesh, t + 2, default);
                float ux = bx - ax, uy = by - ay, uz = bz - az, vx = cx - ax, vy = cy - ay, vz = cz - az;
                // Clockwise winding in Unity's left-handed space equals this cross product.
                float nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                Assert.That(nx * (ax - 8.5f) + ny * (ay - 8.5f) + nz * (az - 8.5f), Is.GreaterThan(0f), "faces out of the block");
                for (int k = 0; k < 3; k++)
                {
                    int n = mesh.Triangles[t + k] * 3;
                    Assert.That(nx * mesh.Normals[n] + ny * mesh.Normals[n + 1] + nz * mesh.Normals[n + 2], Is.GreaterThan(0f));
                }
            }
            for (int i = 0; i < mesh.VertexCount; i++)
            {
                double away = Math.Sqrt(Math.Pow(mesh.Positions[i * 3] - 8.5, 2) + Math.Pow(mesh.Positions[i * 3 + 1] - 8.5, 2) + Math.Pow(mesh.Positions[i * 3 + 2] - 8.5, 2));
                Assert.That(away, Is.InRange(0.5, 0.82), "the corner of a sharp block is at 0.87");
            }
        }

        [Test]
        public void TheGroundHasNoGaps([Values(1, 2, 3)] int seed)
        {
            // Every edge of the surface must have as many triangles on one side as on the other, over the borders of chunks too.
            var random = new Random(seed);
            var world = new World(48, 48, 48);
            Block[] kinds = { Block.Stone, Block.Dirt, Block.Support, Block.Hearth, Block.Spikes, Block.Torch };
            for (int i = 0; i < world.CellCount; i++)
            {
                Cell c = world.CellAt(i);
                bool inside = c.X > 0 && c.Y > 0 && c.Z > 0 && c.X < 47 && c.Y < 47 && c.Z < 47;
                // Loose single blocks below, plains, steps and large lumps above.
                bool fill = c.Y < 20 ? random.Next(3) == 0 : c.Y < 30 + c.X / 9 - c.Z / 13 || Math.Sin(c.X * 0.5) + Math.Sin(c.Y * 0.6) + Math.Sin(c.Z * 0.4) > 1.2;
                if (inside && fill) world.Set(c, random.Next(4) > 0 ? Block.Stone : kinds[random.Next(kinds.Length)]);
            }
            var light = new LightMap(world);
            var mesh = new MeshData();
            var edges = new Dictionary<((float, float, float), (float, float, float)), int>();
            for (int i = 0; i < 27; i++)
            {
                var chunk = new Cell(i % 3, i / 9, i / 3 % 3);
                Mesher.Build(world, light, chunk, mesh);
                for (int t = 0; t < mesh.Triangles.Count; t += 3)
                for (int k = 0; k < 3; k++)
                {
                    var a = Corner(mesh, t + k, chunk);
                    var b = Corner(mesh, t + (k + 1) % 3, chunk);
                    bool turned = a.CompareTo(b) > 0;
                    var edge = turned ? (b, a) : (a, b);
                    edges.TryGetValue(edge, out int sum);
                    edges[edge] = sum + (turned ? -1 : 1);
                }
            }
            Assert.That(edges.Count, Is.GreaterThan(50000));
            Assert.That(edges.Count(e => e.Value != 0), Is.Zero);
        }

        [Test]
        public void EveryChunkThatLooksDifferentIsMarkedDirty([Values(1, 2)] int seed)
        {
            var random = new Random(seed);
            World world = Filled(48, 48, 48, Block.Stone, 40);
            for (int i = 0; i < 30000; i++) world.Set(world.CellAt(random.Next(world.CellCount)), Block.Air);
            var light = new LightMap(world);
            var chunks = new List<Cell>();
            for (int i = 0; i < 27; i++) chunks.Add(new Cell(i % 3, i / 9, i / 3 % 3));
            string Look(Cell chunk)
            {
                var mesh = new MeshData();
                Mesher.Build(world, light, chunk, mesh);
                return string.Join(",", mesh.Tiles) + "|" + string.Join(",", mesh.Shade) + "|" + string.Join(",", mesh.Positions);
            }
            Dictionary<Cell, string> before = chunks.ToDictionary(c => c, Look);
            Block[] choices = { Block.Air, Block.Stone, Block.Torch };
            for (int round = 0; round < 15; round++)
            {
                light.DirtyChunks.Clear();
                Cell c = world.CellAt(random.Next(world.CellCount));
                world.Set(c, choices[round % 3]);
                foreach (Cell chunk in chunks)
                {
                    string now = Look(chunk);
                    if (now != before[chunk]) Assert.That(light.DirtyChunks, Does.Contain(chunk), $"edit {c}");
                    before[chunk] = now;
                }
            }
        }

        [Test]
        public void BodyStandsWalksAndStopsAtWalls()
        {
            World world = Filled(16, 32, 16, Block.Stone, 10);
            world.Set(new Cell(8, 10, 5), Block.Stone);
            world.Set(new Cell(8, 11, 5), Block.Stone);
            var body = new Body(world, new Cell(5, 10, 5));
            for (int i = 0; i < 120; i++) body.Step(4f, 0f, false, 1f / 60f);
            Assert.That(body.Grounded, Is.True);
            Assert.That(body.Y, Is.EqualTo(10f).Within(0.001f));
            Assert.That(body.X, Is.InRange(7.6f, 7.7f));
        }

        [Test]
        public void JumpClearsOneBlockButNotTwo([Values(1, 2)] int wall, [Values(30, 60, 144)] int fps)
        {
            World world = Filled(16, 32, 16, Block.Stone, 10);
            for (int z = 0; z < 16; z++)
            for (int h = 0; h < wall; h++)
                world.Set(new Cell(8, 10 + h, z), Block.Stone);
            var body = new Body(world, new Cell(6, 10, 5));
            float highest = 0f;
            for (int i = 0; i < fps * 2; i++)
            {
                body.Step(3f, 0f, true, 1f / fps);
                highest = Math.Max(highest, body.X);
            }
            Assert.That(highest > 8.5f, Is.EqualTo(wall == 1));
        }

        [Test]
        public void OnlyLongFallsHurt([Values(3, 10)] int drop)
        {
            World world = Filled(8, 40, 8, Block.Stone, 10);
            var body = new Body(world, new Cell(4, 10 + drop, 4));
            float damage = 0f;
            for (int i = 0; i < 300; i++)
            {
                body.Step(0f, 0f, false, 1f / 30f);
                damage += body.LandingDamage;
            }
            Assert.That(body.Y, Is.EqualTo(10f).Within(0.001f));
            Assert.That(damage, Is.EqualTo(drop == 3 ? 0f : 54f).Within(0.01f));
        }

        [Test]
        public void BodyClimbsOutFromUnderAFallenBlock()
        {
            World world = Filled(8, 32, 8, Block.Stone, 10);
            var body = new Body(world, new Cell(4, 10, 4));
            world.Set(new Cell(4, 10, 4), Block.Rubble);
            body.Step(0f, 0f, false, 0.02f);
            Assert.That(body.Feet, Is.EqualTo(new Cell(4, 11, 4)));
        }

        [Test]
        public void SightFindsTheBlockAndTheCellInFront()
        {
            World world = Filled(16, 32, 16, Block.Stone, 10);
            Assert.That(Sight.Find(world, 5.5f, 12.5f, 5.5f, 0f, -1f, 0f, 5f, out Cell hit, out Cell before), Is.True);
            Assert.That(hit, Is.EqualTo(new Cell(5, 9, 5)));
            Assert.That(before, Is.EqualTo(new Cell(5, 10, 5)));
            Assert.That(Sight.Find(world, 5.5f, 12.5f, 5.5f, 0f, -1f, 0f, 2f, out _, out _), Is.False);
            Assert.That(Sight.Find(world, 5.5f, 12.5f, 5.5f, 1f, -1f, 0.3f, 8f, out hit, out before), Is.True);
            Assert.That(Math.Abs(hit.X - before.X) + Math.Abs(hit.Y - before.Y) + Math.Abs(hit.Z - before.Z), Is.EqualTo(1));
        }

        // A run in the middle of things: dug, lit, hurt, falling, with a ceiling about to give way.
        static Save Busy()
        {
            World world = Generator.Create(3, 48, 112);
            var run = new Run(world);
            for (int x = 14; x < 27; x++)
            for (int z = 14; z < 27; z++)
                world.Set(new Cell(x, 60, z), Block.Air);
            world.Set(new Cell(15, 60, 15), Block.Torch);
            var body = new Body(world, new Cell(20, 105, 20));
            var siege = new Siege(run);
            siege.Begin();
            for (int i = 0; i < 200; i++) siege.Tick(0.05f, body);
            Assert.That(siege.Enemies, Is.Not.Empty);
            for (int i = 0; i < 5; i++)
            {
                body.Step(1f, 0f, false, 0.05f);
                run.Tick(0.05f, body.Feet);
                siege.Tick(0.05f, body);
            }
            run.Damage(12.5f);
            return new Save { Run = run, Body = body, Siege = siege, Yaw = 30f, Pitch = -5f, Time = 77f, Deepest = 60f, Slot = 3 };
        }

        [Test]
        public void SaveKeepsTheWholeRun()
        {
            Save before = Busy();
            byte[] file = before.ToBytes();
            Assert.That(file.Length, Is.LessThan(200000));
            Save after = Save.FromBytes(file);
            for (int i = 0; i < before.Run.World.CellCount; i++)
            {
                Cell c = before.Run.World.CellAt(i);
                Assert.That(after.Run.World.Get(c), Is.EqualTo(before.Run.World.Get(c)));
                Assert.That(after.Run.Light.Level(c), Is.EqualTo(before.Run.Light.Level(c)));
            }
            for (int i = 0; i < Blocks.Kinds; i++)
                Assert.That(after.Run.Count((Block)i), Is.EqualTo(before.Run.Count((Block)i)));
            Assert.That(after.Run.Health, Is.EqualTo(87.5f));
            Assert.That(after.Run.Oil, Is.EqualTo(before.Run.Oil));
            Assert.That((after.Yaw, after.Pitch, after.Time, after.Deepest, after.Slot), Is.EqualTo((30f, -5f, 77f, 60f, 3)));

            Assert.That(after.Siege.Attacked, Is.True);
            Assert.That(after.Siege.Left, Is.EqualTo(before.Siege.Left));
            Assert.That((after.Siege.Passed, after.Siege.Noise, after.Run.Food, after.Run.Paid), Is.EqualTo((before.Siege.Passed, before.Siege.Noise, before.Run.Food, before.Run.Paid)));
            Assert.That(after.Siege.Enemies.Select(e => (e.Kind, e.Health, e.Body.X, e.Body.Z)),
                Is.EqualTo(before.Siege.Enemies.Select(e => (e.Kind, e.Health, e.Body.X, e.Body.Z))));

            // Both must go on the same way, including damage from the fall already begun.
            float hurtBefore = 0f, hurtAfter = 0f;
            for (int i = 0; i < 100; i++)
            {
                before.Body.Step(0f, 0f, false, 0.05f);
                after.Body.Step(0f, 0f, false, 0.05f);
                hurtBefore += before.Body.LandingDamage;
                hurtAfter += after.Body.LandingDamage;
            }
            Assert.That(after.Body.Y, Is.EqualTo(before.Body.Y));
            Assert.That(hurtAfter, Is.EqualTo(hurtBefore));
            Assert.That(hurtAfter, Is.GreaterThan(0f));
        }

        [Test]
        public void DamagedSavesAreRefused()
        {
            byte[] good = Busy().ToBytes();
            var random = new Random(9);
            for (int i = 0; i < 60; i++)
            {
                var bad = (byte[])good.Clone();
                bad[random.Next(bad.Length)] ^= 0x55;
                Assert.Throws<InvalidDataException>(() => Save.FromBytes(bad));
                Assert.Throws<InvalidDataException>(() => Save.FromBytes(good.Take(random.Next(good.Length)).ToArray()));
            }
        }

        [Test]
        public void SlotFallsBackToTheSpareAndDeletesEverything()
        {
            string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                var slot = new SaveSlot(folder);
                Assert.That(slot.Read(out string problem), Is.Null);
                Assert.That(problem, Is.Null);
                Save save = Busy();
                slot.Write(save);
                save.Time = 99f;
                slot.Write(save);
                Assert.That(slot.Read(out _).Time, Is.EqualTo(99f));
                File.WriteAllBytes(Path.Combine(folder, "mine.save"), new byte[] { 1, 2, 3 });
                Assert.That(slot.Read(out problem).Time, Is.EqualTo(77f));
                Assert.That(problem, Is.Not.Null);
                slot.Delete();
                Assert.That(Directory.GetFiles(folder), Is.Empty);
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
