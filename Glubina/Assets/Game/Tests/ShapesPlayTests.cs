using System.Collections;
using System.Linq;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    /// <summary>Shapes and stuffs as a player sees and builds them.</summary>
    public sealed partial class PlayTests
    {
        void Set(Cell c, Block shape, Stuff stuff, int pose = 0) => World.Set(c, shape, Shapes.Look(stuff, pose));

        /// <summary>A wide floor under the open sky, with everything above it gone.</summary>
        Cell Yard(int x, int z)
        {
            Cell from = game.Player.Feet + new Cell(3, 0, 3);
            for (int i = -6; i < x + 2; i++)
            for (int k = -6; k < z + 2; k++)
            {
                for (int j = 0; j < 14; j++) World.Set(from + new Cell(i, j, k), Block.Air);
                World.Set(from + new Cell(i, -1, k), Block.Grass);
                World.Set(from + new Cell(i, -2, k), Block.Dirt);
            }
            return from;
        }

        /// <summary>Blocks put together from parts: each alone, in walls with one another and with those that are not, close by and far off.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator BlocksAreMadeOfParts()
        {
            yield return Tap(Key.Enter);
            // The machine for the tests would choose the plainest look, which has no parts.
            Settings.Now.graphic = (int)Beauty.High;
            Settings.Now.Apply(Camera.main);
            game.View.Adjust();
            Cell yard = Yard(24, 24);
            SolidModel[] models = Solids.Models.Take(9).ToArray();
            Block[] kinds = models.Select(m => m.Block).ToArray();
            Stuff[] stuffs = models.Select(m => m.Stuff).ToArray();
            void Lay(Cell c, int kind) => World.Set(c, kinds[kind], stuffs[kind] == Stuff.None ? (byte)0 : Shapes.Look(stuffs[kind], 0));
            for (int i = 0; i < kinds.Length; i++) Lay(yard + new Cell(i * 2 - 2, 0, 4), i);
            // A wall of each, side by side, with a step and a hole.
            for (int i = 0; i < kinds.Length; i++)
            for (int x = 0; x < 2; x++)
            for (int y = 0; y < 3; y++)
                if (x + y < 3) Lay(yard + new Cell(i * 2 + x - 2, y, 8 + (i & 1)), i);
            game.Player.Stand(yard + new Cell(6, 0, -1), 0f, 8f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("210_parts");
            game.Player.Stand(yard + new Cell(1, 0, 1), 0f, 22f);
            yield return new WaitForSeconds(1f);
            yield return Shot("211_parts_near");
            game.Player.Stand(yard + new Cell(12, 0, 1), 0f, 22f);
            yield return new WaitForSeconds(1f);
            yield return Shot("212_parts_near");
            // Next to old blocks, half blocks, stairs and water.
            for (int x = 0; x < 14; x++) for (int z = 0; z < 12; z++) for (int y = 0; y < 5; y++) World.Set(yard + new Cell(x - 2, y, z), Block.Air);
            var random = new System.Random(5);
            Block[] old = { Block.Plaster, Block.Slate, Block.Sand, Block.Moss, Block.Birch };
            for (int x = 0; x < 9; x++) for (int y = 0; y < 4; y++)
            {
                Cell c = yard + new Cell(x, y, 4);
                if (random.Next(3) == 0) World.Set(c, old[random.Next(old.Length)]);
                else Lay(c, random.Next(kinds.Length));
            }
            for (int x = 0; x < 9; x++) Set(yard + new Cell(x, 0, 3), x < 5 ? Block.Slab : Block.Stairs, x % 2 == 0 ? Stuff.Oak : Stuff.Stone, 0);
            for (int x = 1; x < 4; x++) World.Set(yard + new Cell(x, -1, 1), Block.Air);
            for (int x = 1; x < 4; x++) World.SetWater(yard + new Cell(x, -1, 1), World.Full);
            game.Player.Stand(yard + new Cell(3, 1, -1), 0f, 18f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("213_parts_mixed");
            game.Player.Stand(yard + new Cell(3, 0, 2), 0f, -5f);
            yield return new WaitForSeconds(1f);
            yield return Shot("214_parts_seams");
            // Turf hangs over a pond.
            for (int x = 0; x < 9; x++) for (int y = 0; y < 5; y++) for (int z = 3; z < 5; z++) World.Set(yard + new Cell(x, y, z), Block.Air);
            for (int x = 1; x < 8; x++) for (int z = 3; z < 7; z++)
            {
                World.Set(yard + new Cell(x, -1, z), Block.Air);
                World.Set(yard + new Cell(x, -2, z), Block.Air);
                World.SetWater(yard + new Cell(x, -2, z), World.Full);
            }
            game.Player.Stand(yard + new Cell(4, 0, 1), 0f, 22f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("215_parts_pond");
            // Digging draws a chunk anew within a frame. This one is a meadow with a wall on it.
            Cell chunk = new Cell(yard.X >> 4, yard.Y - 1 >> 4, yard.Z >> 4);
            var shape = new MeshData();
            var parts = new Solids.Parts();
            float cells = float.MaxValue, corners = float.MaxValue;
            for (int i = 0; i < 12; i++)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Mesher.Build(World, Run.Light, chunk, shape, true);
                cells = Mathf.Min(cells, (float)watch.Elapsed.TotalMilliseconds);
                watch.Restart();
                parts.Make(shape);
                corners = Mathf.Min(corners, (float)watch.Elapsed.TotalMilliseconds);
            }
            // What the main thread still has to do when one comes near: the corners are made by another.
            var mesh = new Mesh();
            float filling = float.MaxValue, growing = float.MaxValue;
            for (int i = 0; i < 6; i++)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                parts.Fill(mesh);
                filling = Mathf.Min(filling, (float)watch.Elapsed.TotalMilliseconds);
                watch.Restart();
                Plants.Grow(Run, chunk, true);
                growing = Mathf.Min(growing, (float)watch.Elapsed.TotalMilliseconds);
            }
            Object.Destroy(mesh);
            Debug.Log($"SOLIDS filling {filling:0.0} ms, plants {growing:0.0} ms");
            Assert.That(parts.Count, Is.GreaterThan(5000), "parts have been drawn");
            Assert.That(corners, Is.LessThan(40f), "milliseconds for one chunk");
            var meshes = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(f => f.sharedMesh && f.sharedMesh.name.StartsWith("Chunk")).Select(f => f.sharedMesh).ToArray();
            Debug.Log($"SOLIDS cells {cells:0.0} ms, parts {corners:0.0} ms, {parts.Count} corners; {meshes.Length} chunks, {meshes.Sum(m => (long)m.vertexCount)} corners, the biggest {meshes.Max(m => m.vertexCount)}, {meshes.Sum(m => (long)m.GetIndexCount(0)) / 3} triangles");
        }

        /// <summary>What a workshop makes: by itself, as a hall of machines, in the bag, in the hand and in the old look.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator WorksAreMadeAndStand()
        {
            yield return Tap(Key.Enter);
            Settings.Now.graphic = (int)Beauty.High;
            Settings.Now.Apply(Camera.main);
            game.View.Adjust();
            Assert.That(Works.All, Is.All.Matches<Block>(w => Solids.Models.Any(m => m.Block == w)), "each has a shape");
            Cell yard = Yard(24, 24);
            for (int i = 0; i < Works.All.Length; i++)
            {
                Cell c = yard + new Cell(i % 5 * 2, i / 5, 5 + i / 5 * 2);
                for (int y = 0; y < i / 5; y++) World.Set(new Cell(c.X, yard.Y + y, c.Z), Block.Stone);
                World.Set(c, Works.All[i]);
            }
            game.Player.Stand(yard + new Cell(4, 0, 0), 0f, 4f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("220_works");
            game.Player.Stand(yard + new Cell(2, 0, 3), 0f, 16f);
            yield return new WaitForSeconds(1f);
            yield return Shot("221_works_near");
            game.Player.Stand(yard + new Cell(7, 0, 3), 0f, 16f);
            yield return new WaitForSeconds(1f);
            yield return Shot("222_works_near");

            // A hall of machines: walls of brick, a floor of tiles, and everything side by side.
            for (int x = -2; x < 14; x++) for (int z = 0; z < 14; z++) for (int y = 0; y < 8; y++) World.Set(yard + new Cell(x, y, z), Block.Air);
            for (int x = 0; x < 11; x++) for (int z = 0; z < 9; z++)
            {
                World.Set(yard + new Cell(x, -1, z), x > 3 && x < 7 && z > 2 && z < 6 ? Block.Mosaic : z == 7 ? Block.Grate : Block.Tiles);
                if (x == 0 || x == 10 || z == 8)
                    for (int y = 0; y < 5; y++) World.Set(yard + new Cell(x, y, z), y == 4 ? Block.Patina : z == 8 && x % 4 == 2 && y < 3 ? Block.RustPlates : Block.RedBricks);
            }
            Block[] row = { Block.Boiler, Block.Pipes, Block.Engine, Block.Engine, Block.Gauges, Block.Gears, Block.Gears, Block.Coils, Block.Fan };
            for (int i = 0; i < row.Length; i++)
            {
                World.Set(yard + new Cell(1 + i, 0, 7), row[i]);
                World.Set(yard + new Cell(1 + i, 1, 7), row[(i + 4) % row.Length]);
                World.Set(yard + new Cell(1 + i, 2, 7), i % 4 == 0 ? Block.SteelLamp : Block.Stripes);
            }
            game.Player.Stand(yard + new Cell(5, 0, 1), 0f, 10f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("223_hall");
            game.Player.Stand(yard + new Cell(3, 0, 5), 20f, 8f);
            yield return new WaitForSeconds(1f);
            yield return Shot("224_hall_near");

            foreach (Block raw in new[] { Block.Iron, Block.CopperOre, Block.Coal, Block.Clay, Block.Slate }) Run.Give(raw, 40);
            yield return Tap(Key.Tab);
            yield return Click(Hud.Bags.PointOfWorkshop);
            int iron = Run.Count(Block.Iron);
            yield return Click(Hud.Bags.PointOfWork(Block.Gears));
            Assert.That((Run.Count(Block.Gears), Run.Count(Block.Iron)), Is.EqualTo((2, iron - 2)));
            foreach (Block work in new[] { Block.Boiler, Block.Pipes, Block.Engine, Block.RedBricks, Block.Tiles }) yield return Click(Hud.Bags.PointOfWork(work));
            yield return Click(Hud.Bags.PointOfWork(Block.Mosaic));
            Assert.That(Run.Count(Block.Mosaic), Is.Zero, "no crystal");
            yield return new WaitForSeconds(1.5f);
            yield return Shot("225_workshop");
            yield return Tap(Key.Tab);
            Hold(Block.Boiler);
            yield return new WaitForSeconds(1f);
            yield return Shot("226_in_hand");

            Settings.Now.blocks = 1;
            game.View.Adjust();
            yield return new WaitForSeconds(2f);
            Assert.That(game.View.Style, Is.EqualTo("old"));
            yield return Shot("227_old_look");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator NatureHasItsBlocksAndTheirShapes()
        {
            yield return Tap(Key.Enter);
            Settings.Now.graphic = (int)Beauty.High;
            Settings.Now.Apply(Camera.main);
            game.View.Adjust();
            Block[] all = System.Enum.GetValues(typeof(Block)).Cast<Block>().Where(b => Blocks.IsNature(b) && !Blocks.IsLeaves(b)).ToArray();
            Assert.That(all, Is.All.Matches<Block>(b => Solids.Models.Any(m => m.Block == b)), "each has a shape");
            Stuff[] late = System.Enum.GetValues(typeof(Stuff)).Cast<Stuff>().Where(s => s >= Stuff.Maple).ToArray();
            Assert.That(late, Is.All.Matches<Stuff>(s => Solids.Models.Any(m => m.Stuff == s)), "and so has all that is made of them");
            Cell yard = Yard(28, 24);
            void Clear() { for (int x = -4; x < 22; x++) for (int z = -2; z < 14; z++) for (int y = 0; y < 8; y++) World.Set(yard + new Cell(x, y, z), Block.Air); }
            for (int i = 0; i < all.Length + late.Length; i++)
            {
                Cell c = yard + new Cell(i % 7 * 2 - 1, i / 7, 4 + i / 7 * 2);
                for (int y = 0; y < i / 7; y++) World.Set(new Cell(c.X, yard.Y + y, c.Z), Block.Stone);
                if (i < all.Length) World.Set(c, all[i]);
                else World.SetThing(c, Blocks.Of(Block.Cube, late[i - all.Length]));
            }
            game.Player.Stand(yard + new Cell(5, 0, -1), 0f, -2f);
            yield return new WaitForSeconds(2f);
            yield return Shot("230_nature");
            foreach (int x in new[] { 1, 5, 9 })
            {
                game.Player.Stand(yard + new Cell(x, 1, 1), 0f, 8f);
                yield return new WaitForSeconds(1f);
                yield return Shot("231_nature_near_" + x);
            }
            Settings.Now.blocks = 1;
            game.View.Adjust();
            game.Player.Stand(yard + new Cell(5, 0, -1), 0f, -2f);
            yield return new WaitForSeconds(2f);
            yield return Shot("232_nature_old");
            Settings.Now.blocks = 0;
            game.View.Adjust();

            // A row of shapes of every stuff.
            Block[] shown = { Block.Stairs, Block.Slab, Block.Fence, Block.Pillar, Block.Window, Block.Table, Block.Lantern };
            for (int part = 0; part < 2; part++)
            {
                Clear();
                for (int i = 0; i < 7 && part * 7 + i < late.Length; i++)
                    for (int k = 0; k < shown.Length; k++)
                        if (Stuffs.Fits(shown[k], late[part * 7 + i])) Set(yard + new Cell(k * 2 - 1, i / 2, 3 + i * 2), shown[k], late[part * 7 + i], shown[k] == Block.Stairs || shown[k] == Block.Window ? 2 : 0);
                World.Set(yard + new Cell(5, 3, -2), Block.Planks);
                game.Player.Stand(yard + new Cell(5, 4, -2), 0f, 24f);
                yield return new WaitForSeconds(1.5f);
                yield return Shot("233_nature_shapes_" + part);
            }
            Clear();

            // Canes and their leaves, by hand.
            for (int i = 0; i < 9; i++)
            {
                Cell c = yard + new Cell(i % 5 * 2 - 1 + i / 5, 0, 4 + i / 5 * 3);
                World.Set(c.Down, Block.Grass);
                for (int y = 0; y < 5; y++) World.Set(c + new Cell(0, y, 0), Block.Beam, Shapes.Cane);
                World.Set(c + new Cell(0, 5, 0), Block.Leaves);
            }
            game.Player.Stand(yard + new Cell(4, 0, -1), 0f, -6f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("234_canes");

            foreach (Stuff stuff in late) Run.Give(Stuffs.Info(stuff).Raw, 20);
            Run.Give(Block.Jade, 2);
            yield return Tap(Key.Tab);
            yield return Click(Hud.Bags.PointOfWorks);
            yield return Click(Hud.Bags.PointOf(Stuff.Emerald));
            yield return new WaitForSeconds(1.5f);
            yield return Shot("235_nature_bag");
            yield return Click(Hud.Bags.PointOf(Stuff.Maple));
            yield return new WaitForSeconds(1.5f);
            yield return Shot("236_nature_bag");
            yield return Tap(Key.Tab);
            Hold(Block.Maple);
            yield return new WaitForSeconds(1f);
            yield return Shot("237_in_hand");
        }

        /// <summary>What the game began with is made of parts now as well, and the shapes made of the same stuffs look like it.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator TheFirstBlocksAreMadeOfParts()
        {
            yield return Tap(Key.Enter);
            Settings.Now.graphic = (int)Beauty.High;
            Settings.Now.Apply(Camera.main);
            game.View.Adjust();
            SolidModel[] all = Solids.Models.SkipWhile(m => m.Block != Block.Gravel).ToArray();
            for (Block block = Block.Grass; block <= Block.GoldOre; block++)
                if (Blocks.IsOpaque(block) && System.Enum.IsDefined(typeof(Block), block)) Assert.That(Solids.Models.Any(m => m.Block == block), $"{block} has parts");
            Cell yard = Yard(28, 24);
            void Clear() { for (int x = -4; x < 22; x++) for (int z = -2; z < 14; z++) for (int y = 0; y < 8; y++) World.Set(yard + new Cell(x, y, z), Block.Air); }
            for (int part = 0; part * 15 < all.Length; part++)
            {
                Clear();
                for (int i = 0; i < 15 && part * 15 + i < all.Length; i++)
                {
                    SolidModel model = all[part * 15 + i];
                    Cell c = yard + new Cell(i % 5 * 2, i / 5 * 2, 3 + i / 5 * 2);
                    for (int y = 0; y < i / 5 * 2; y++) World.Set(new Cell(c.X, yard.Y + y, c.Z), Block.Stone);
                    World.Set(c, model.Block, model.Stuff == Stuff.None ? (byte)0 : Shapes.Look(model.Stuff, 0));
                    // Two of a kind show whether they meet well.
                    World.Set(c + new Cell(1, 0, 0), model.Block, model.Stuff == Stuff.None ? (byte)0 : Shapes.Look(model.Stuff, 0));
                }
                World.Set(yard + new Cell(5, 1, -2), Block.Planks);
                game.Player.Stand(yard + new Cell(5, 2, -2), 0f, 6f);
                yield return new WaitForSeconds(1.5f);
                yield return Shot("250_first_" + part);
            }
            Stuff[] stuffs = { Stuff.Birch, Stuff.Cherry, Stuff.Stone, Stuff.Bricks, Stuff.MossBricks, Stuff.SandBricks, Stuff.Slate, Stuff.Clay, Stuff.Plaster, Stuff.Thatch, Stuff.Crystal, Stuff.Ice, Stuff.Copper, Stuff.Gold };
            Block[] shown = { Block.Stairs, Block.Slab, Block.Fence, Block.Pillar, Block.Window, Block.Table, Block.Lantern };
            for (int part = 0; part < 2; part++)
            {
                Clear();
                for (int i = 0; i < 7; i++)
                    for (int k = 0; k < shown.Length; k++)
                        if (Stuffs.Fits(shown[k], stuffs[part * 7 + i])) Set(yard + new Cell(k * 2 - 1, i / 2, 3 + i * 2), shown[k], stuffs[part * 7 + i], shown[k] == Block.Stairs || shown[k] == Block.Window ? 2 : 0);
                World.Set(yard + new Cell(5, 3, -2), Block.Planks);
                game.Player.Stand(yard + new Cell(5, 4, -2), 0f, 24f);
                yield return new WaitForSeconds(1.5f);
                yield return Shot("251_first_shapes_" + part);
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator LeavesAreMadeOfParts()
        {
            yield return Tap(Key.Enter);
            Settings.Now.graphic = (int)Beauty.High;
            Settings.Now.Apply(Camera.main);
            game.View.Adjust();
            Block[] kinds = { Block.Leaves, Block.GoldLeaves, Block.Needles, Block.Blossom, Block.RedLeaves, Block.AcaciaLeaves, Block.PalmLeaves };
            foreach (Block kind in kinds) Assert.That(Solids.Models.Any(m => m.Block == kind), $"{kind} has parts");
            Assert.That(Solids.Models.Any(m => m.Stuff == Stuff.Hedge));
            Assert.Greater(Solids.Leaves.y, Solids.Leaves.z);
            Cell yard = Yard(28, 24);
            // Ragged crowns, so that all sides, inner corners and seams are seen.
            for (int i = 0; i < 8; i++)
            {
                Cell c = yard + new Cell(i % 4 * 5, 1 + i / 4 * 4, 5 + i / 4 * 5);
                for (int x = 0; x < 3; x++) for (int y = 0; y < 3; y++) for (int z = 0; z < 3; z++)
                {
                    if ((x == 0 ? 1 : 0) + (y == 2 ? 1 : 0) + (z == 0 ? 1 : 0) > 1) continue;
                    if (i < 7) World.Set(c + new Cell(x, y, z), kinds[i]);
                    else Set(c + new Cell(x, y, z), Block.Cube, Stuff.Hedge);
                }
            }
            foreach (string look in new[] { "parts", "far", "old" })
            {
                Settings.Now.blocks = look == "old" ? 1 : 0;
                Settings.Now.graphic = (int)(look == "far" ? Beauty.Low : Beauty.High);
                Settings.Now.Apply(Camera.main);
                game.View.Adjust();
                World.Set(yard + new Cell(8, 3, -4), Block.Planks);
                game.Player.Stand(yard + new Cell(8, 4, -4), 0f, 0f);
                yield return new WaitForSeconds(3f);
                yield return Shot("260_leaves_" + look);
                if (look != "parts") continue;
                Assert.That(game.View.GetComponentsInChildren<MeshFilter>().Count(f => f.sharedMesh && f.sharedMesh.vertexCount > 0), Is.GreaterThan(0));
                for (int near = 0; near < 4; near++)
                {
                    World.Set(yard + new Cell(near * 5 + 1, 1, 1), Block.Planks);
                    game.Player.Stand(yard + new Cell(near * 5 + 1, 2, 1), 0f, -8f);
                    yield return new WaitForSeconds(1.5f);
                    yield return Shot("261_leaves_near_" + near);
                    World.Set(yard + new Cell(near * 5 + 1, 1, 1), Block.Air);
                }
            }
            Settings.Now.blocks = 0;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator EveryShapeIsSeen()
        {
            yield return Tap(Key.Enter);
            Cell yard = Yard(20, 22);
            foreach (Stuff stuff in new[] { Stuff.Cherry, Stuff.Charwood, Stuff.SandBricks, Stuff.Slate, Stuff.Crystal, Stuff.Amethyst, Stuff.Copper, Stuff.Gold })
            {
                for (int x = 0; x < 14; x++) for (int z = 0; z < 10; z++) for (int y = 0; y < 3; y++) World.Set(yard + new Cell(x, y, z), Block.Air);
                int at = 0;
                foreach (Block shape in Stuffs.All)
                {
                    if (!Stuffs.Fits(shape, stuff) || shape == Block.Door || shape == Block.Hatch) continue;
                    Cell c = yard + new Cell(at % 7 * 2, 0, at / 7 * 2);
                    bool back = shape == Block.Stairs || shape == Block.Chair || shape == Block.Bench || shape == Block.Rack || shape == Block.Panel || shape == Block.Gate || shape == Block.Window || shape == Block.Bars || shape == Block.Ladder;
                    Set(c, shape, stuff, back ? 2 : shape == Block.Beam ? 1 : 0);
                    if (shape == Block.Fence || shape == Block.Wall) Set(c + new Cell(1, 0, 0), shape, stuff);
                    at++;
                }
                Cell seat = yard + new Cell(6, 2, -4);
                World.Set(seat.Down, Block.Planks);
                game.Player.Stand(seat, 0f, 28f);
                yield return new WaitForSeconds(1f);
                yield return Shot($"200_shapes_{stuff}");
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AHouseIsBuiltOfShapes()
        {
            yield return Tap(Key.Enter);
            Cell yard = Yard(24, 20), at = yard + new Cell(8, 0, 6);
            // Walls of plaster between beams, a gable of stairs, glass, a door of cherry.
            for (int y = 0; y < 4; y++)
            for (int z = 0; z < 7; z++)
            for (int x = 0; x < 9; x++)
            {
                bool edgeX = x == 0 || x == 8, edgeZ = z == 0 || z == 6;
                if (!edgeX && !edgeZ) continue;
                Cell c = at + new Cell(x, y, z);
                if (edgeX && edgeZ) Set(c, Block.Pillar, Stuff.Spruce);
                else if (y == 0) World.Set(c, Block.Bricks);
                else if (y < 3 && (x == 2 || x == 6 || z == 3)) Set(c, Block.Window, Stuff.Spruce, edgeZ ? 2 : 0);
                else World.Set(c, Block.Plaster);
            }
            for (int k = -1; k < 5; k++)
            for (int x = -1; x < 10; x++)
            {
                if (k == 4) continue;
                Set(at + new Cell(x, 4 + k, k), Block.Stairs, Stuff.Slate, 2);
                Set(at + new Cell(x, 4 + k, 6 - k), Block.Stairs, Stuff.Slate, 3);
                if (x == 0 || x == 8) for (int z = k + 1; z < 6 - k; z++) Set(at + new Cell(x, 4 + k, z), Block.Cube, Stuff.Spruce);
            }
            for (int x = -1; x < 10; x++) Set(at + new Cell(x, 7, 3), Block.Slab, Stuff.Slate, 0);
            Cell door = at + new Cell(4, 0, 0);
            World.Set(door.Up, Block.Air);
            World.Set(door, Block.Air);
            Run.Give(Blocks.Of(Block.Door, Stuff.Cherry), 1);
            Assert.That(Run.Place(door, Blocks.Of(Block.Door, Stuff.Cherry), game.Player.Feet));
            for (int x = -4; x < 13; x++)
            {
                if (x == 4 || x == 3 || x == 5) Set(at + new Cell(x, 0, -4), Block.Gate, Stuff.Iron, 2);
                else Set(at + new Cell(x, 0, -4), x == 2 || x == 6 ? Block.Wall : Block.Fence, x == 2 || x == 6 ? Stuff.Stone : Stuff.Spruce);
            }
            Set(at + new Cell(2, 1, -4), Block.Lantern, Stuff.Copper);
            Set(at + new Cell(6, 1, -4), Block.Lantern, Stuff.Copper);
            for (int z = -3; z < 0; z++) Set(at + new Cell(4, 0, z), Block.Carpet, Stuff.Stone);
            foreach (int x in new[] { 1, 2, 6, 7 }) Set(at + new Cell(x, 0, -1), Block.Planter, Stuff.Clay);
            Set(at + new Cell(-2, 0, -1), Block.Bench, Stuff.Oak, 2);
            Set(at + new Cell(10, 0, -2), Block.Brazier, Stuff.Iron);
            Set(at + new Cell(10, 0, 0), Block.Barrel, Stuff.Oak);
            // Inside.
            for (int x = 1; x < 8; x++) for (int z = 1; z < 6; z++) World.Set(at + new Cell(x, -1, z), Block.Planks);
            Set(at + new Cell(3, 0, 3), Block.Table, Stuff.Cherry);
            Set(at + new Cell(4, 0, 3), Block.Table, Stuff.Cherry);
            Set(at + new Cell(3, 1, 3), Block.Vase, Stuff.Gold);
            Set(at + new Cell(2, 0, 3), Block.Chair, Stuff.Cherry, 1);
            Set(at + new Cell(5, 0, 3), Block.Chair, Stuff.Cherry, 0);
            Set(at + new Cell(1, 0, 5), Block.Bed, Stuff.Birch, 0);
            Set(at + new Cell(2, 0, 5), Block.BedHead, Stuff.Birch, 0);
            Set(at + new Cell(6, 1, 5), Block.Rack, Stuff.Birch, 2);
            Set(at + new Cell(7, 1, 5), Block.Rack, Stuff.Birch, 2);
            Set(at + new Cell(5, 0, 5), Block.Barrel, Stuff.Oak);
            for (int x = 3; x < 6; x++) for (int z = 1; z < 3; z++) Set(at + new Cell(x, 0, z), Block.Carpet, Stuff.Blue);
            Set(at + new Cell(4, 3, 3), Block.Lantern, Stuff.Gold);
            Set(at + new Cell(4, 4, 3), Block.Chain, Stuff.Gold);
            Set(at + new Cell(4, 2, 5), Block.Banner, Stuff.Red, 2);
            game.Player.Stand(at + new Cell(-3, 0, -9), 35f, -2f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("201_house");
            game.Player.Stand(at + new Cell(4, 0, -3), 0f, 5f);
            yield return new WaitForSeconds(0.8f);
            yield return Shot("202_door");
            Assert.That(game.Siege.Turn(door));
            game.Player.Stand(at + new Cell(6, 0, 1), -35f, 12f);
            yield return new WaitForSeconds(0.8f);
            yield return Shot("203_inside");

            // Everything in the bag, and more of it than there is room for.
            foreach (Block raw in new[] { Block.Timber, Block.Birch, Block.Spruce, Block.Cherry, Block.Stone, Block.Coal, Block.Crystal, Block.Iron, Block.CopperOre, Block.GoldOre, Block.Sand }) Run.Give(raw, 40);
            Run.Give(Block.Birch, 24);
            Stuff[] of = { Stuff.Oak, Stuff.Cherry, Stuff.Gold, Stuff.Crystal };
            foreach (Stuff stuff in of)
                foreach (Block shape in Stuffs.All.Where(s => Stuffs.Fits(s, stuff))) Run.Give(Blocks.Of(shape, stuff), 3);
            yield return Tap(Key.Tab);
            yield return Click(Hud.Bags.PointOfWorks);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("204_works");
            yield return Click(Hud.Bags.PointOf(Stuff.Birch));
            int before = Run.Count(Blocks.Of(Block.Stairs, Stuff.Birch)), birch = Run.Count(Block.Birch);
            yield return Click(Hud.Bags.PointOfShape(Block.Stairs));
            Assert.That(Run.Count(Blocks.Of(Block.Stairs, Stuff.Birch)), Is.EqualTo(before + Stuffs.Price(Block.Stairs, Stuff.Birch).made));
            Assert.That(Run.Count(Block.Birch), Is.EqualTo(birch - 1));
            yield return new WaitForSeconds(1f);
            yield return Shot("205_birch");
            Assert.That(Run.Bag.Size, Is.GreaterThan(Bag.Least));
            for (int i = 0; i < 4; i++)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = Hud.Bags.PointOf(Stuff.Gold), scroll = new Vector2(0f, -120f) });
                yield return null;
            }
            yield return Click(Hud.Bags.PointOf(Stuff.Gold));
            yield return new WaitForSeconds(1.2f);
            yield return Shot("206_gold");
            yield return Tap(Key.Tab);

            // Built by hand: a stair goes where one looks.
            Hold(Blocks.Of(Block.Stairs, Stuff.Birch));
            game.Player.Stand(yard + new Cell(2, 0, 0), 180f, 50f);
            yield return new WaitForSeconds(0.6f);
            Cell aimed = game.Player.Target.Value.Up;
            yield return Click(Vector2.zero, MouseButton.Right);
            yield return new WaitForSeconds(0.4f);
            Assert.That(World.Thing(aimed), Is.EqualTo(Blocks.Of(Block.Stairs, Stuff.Birch)));
            yield return Shot("207_stair_in_hand");
        }

        /// <summary>Corners, branches and heaps of everything that stands in a line, and a pier over water.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator WhatStandsTogetherIsOne()
        {
            yield return Tap(Key.Enter);
            Cell yard = Yard(24, 24);
            Cell seat = yard + new Cell(7, 4, -5);
            int shot = 0;
            foreach (Stuff stuff in new[] { Stuff.Oak, Stuff.Bricks, Stuff.Iron })
            {
                Clear();
                int at = 0;
                foreach (Block shape in new[] { Block.Fence, Block.Bars, Block.Window, Block.Wall, Block.Panel, Block.Bench, Block.Gate, Block.Rack })
                {
                    if (!Stuffs.Fits(shape, stuff)) continue;
                    // A frame of four by four, so that there is a corner of every kind, with a bit in the middle.
                    Cell c = yard + new Cell(at % 3 * 5, 0, at / 3 * 5);
                    at++;
                    bool leans = shape == Block.Panel || shape == Block.Bench || shape == Block.Rack;
                    for (int i = 0; i < 4; i++)
                    {
                        Put(c + new Cell(i, 0, 3), 2);
                        if (i < 3) Put(c + new Cell(0, 0, i), leans ? 1 : 0);
                        if (i < 3 && !leans) Put(c + new Cell(3, 0, i), 0);
                    }
                    if (!leans) Put(c + new Cell(1, 0, 1), 2);
                    if (!leans) Put(c + new Cell(0, 1, 3), 2);

                    void Put(Cell to, int pose) => Set(to, shape, stuff, pose);
                }
                yield return See($"210_corners_{stuff}", seat, 0f, 35f);
                yield return See($"211_near_{stuff}", yard + new Cell(6, 1, 0), stuff == Stuff.Bricks ? 60f : -10f, 18f);
            }

            // Fences with gates, doors, walls, pillars and beams.
            Clear();
            game.Player.Stand(seat, 0f, 30f);
            for (int row = 0; row < 3; row++)
            {
                Stuff stuff = row == 0 ? Stuff.Spruce : row == 1 ? Stuff.Iron : Stuff.Stone;
                Cell c = yard + new Cell(0, 0, row * 4);
                Block line = row == 2 ? Block.Wall : Block.Fence;
                for (int x = 0; x < 14; x++) Set(c + new Cell(x, 0, 0), line, stuff);
                Set(c + new Cell(2, 0, 0), Block.Gate, row == 2 ? Stuff.Oak : stuff, 2);
                Set(c + new Cell(3, 0, 0), Block.Gate, row == 2 ? Stuff.Oak : stuff, 2);
                World.Set(c + new Cell(6, 0, 0), Block.Air);
                Run.Give(Blocks.Of(Block.Door, row == 1 ? Stuff.Iron : Stuff.Oak), 1);
                Assert.That(Run.Place(c + new Cell(6, 0, 0), Blocks.Of(Block.Door, row == 1 ? Stuff.Iron : Stuff.Oak), game.Player.Feet));
                Set(c + new Cell(9, 0, 0), Block.Pillar, row == 1 ? Stuff.Stone : stuff);
                Set(c + new Cell(9, 1, 0), Block.Pillar, row == 1 ? Stuff.Stone : stuff);
                Set(c + new Cell(11, 0, 0), Block.Bars, Stuff.Oak, 2);
                Set(c + new Cell(12, 0, 0), Block.Window, Stuff.Oak, 2);
                Set(c + new Cell(13, 1, 0), line, stuff);
                Set(c + new Cell(13, 2, 0), Block.Beam, Stuff.Oak, 2);
                Set(c + new Cell(13, 2, 1), Block.Lantern, Stuff.Iron, 0);
            }
            yield return See("213_lines", seat, 0f, 30f);
            yield return See("214_doors", yard + new Cell(6, 0, -3), 0f, 5f);

            // The gable of a log house from below its roof: no sky may shine through beside the stairs.
            Clear();
            for (int x = 0; x < 12; x++)
            {
                int high = 1 + Mathf.Min(x, 11 - x);
                for (int y = 0; y < high; y++) World.Set(yard + new Cell(x, y, 6), Block.Timber);
                for (int z = 0; z < 7; z++) Set(yard + new Cell(x, high, z), Block.Stairs, Stuff.Bricks, x < 6 ? 0 : 1);
            }
            yield return See("217_under_a_roof", yard + new Cell(5, 0, 2), 0f, -40f);
            yield return See("218_under_a_roof", yard + new Cell(7, 0, 1), -25f, -35f);

            // A pier and the wall of a house over a pond.
            Clear();
            for (int z = 0; z < 12; z++)
            for (int x = 0; x < 14; x++)
            {
                World.Set(yard + new Cell(x, -1, z), Block.Air);
                World.Set(yard + new Cell(x, -2, z), Block.Air);
                World.Set(yard + new Cell(x, -3, z), Block.Sand);
                for (int side = 0; side < 6; side++)
                {
                    Cell next = yard + new Cell(x, -2, z) + Cell.Neighbours[side];
                    if ((x == 0 || x == 13 || z == 0 || z == 11) && World.Get(next) == Block.Air && side != 2 && (next.X < yard.X || next.X > yard.X + 13 || next.Z < yard.Z || next.Z > yard.Z + 11)) World.Set(next, Block.Dirt);
                }
                World.SetWater(yard + new Cell(x, -2, z), World.Full);
                World.SetWater(yard + new Cell(x, -1, z), World.Full);
            }
            for (int z = 0; z < 7; z++)
            {
                for (int x = 5; x < 8; x++) World.Set(yard + new Cell(x, 0, z), Block.Planks);
                Set(yard + new Cell(5, 1, z), Block.Fence, Stuff.Spruce);
                Set(yard + new Cell(7, 1, z), Block.Fence, Stuff.Spruce);
            }
            for (int x = 10; x < 14; x++) for (int y = 0; y < 3; y++) World.Set(yard + new Cell(x, y, 7), y == 1 ? Block.Plaster : Block.Planks);
            for (int x = 0; x < 4; x++) Set(yard + new Cell(x, 0, 5), x < 2 ? Block.Slab : Block.Stairs, Stuff.Oak);
            Set(yard + new Cell(1, 0, 8), Block.Fence, Stuff.Oak);
            Set(yard + new Cell(2, 0, 8), Block.Fence, Stuff.Oak);
            yield return new WaitForSeconds(2f);
            yield return See("215_pier", yard + new Cell(3, 1, -3), 25f, 14f);
            yield return See("216_house_over_water", yard + new Cell(11, 0, -1), 0f, 4f);

            IEnumerator See(string name, Cell from, float turn, float down)
            {
                World.Set(seat.Down, Block.Planks);
                game.Player.Stand(from, turn, down);
                yield return new WaitForSeconds(1.2f);
                yield return Shot(name);
                shot++;
            }

            void Clear()
            {
                for (int x = -1; x < 18; x++) for (int z = 0; z < 16; z++) for (int y = 0; y < 8; y++) World.Set(yard + new Cell(x, y, z), Block.Air);
            }
            Assert.That(shot, Is.EqualTo(12));
        }
    }
}
