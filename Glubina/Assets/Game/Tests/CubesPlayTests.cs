using System.Collections;
using System.Linq;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    public sealed partial class PlayTests
    {
        /// <summary>The blocks in the cube style: each alone, as walls, among the others, close by and from afar, and how long a chunk full of them takes.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator BlocksInTheCubeStyle()
        {
            yield return Tap(Key.Enter);
            Settings.Now.graphic = (int)Beauty.High;
            Settings.Now.Apply(Camera.main);
            game.View.Adjust();
            Block[] kinds = { Block.Stone, Block.Planks, Block.Grass, Block.Boiler, Block.MossBricks, Block.Crate, Block.Slate, Block.Pipes, Block.SteelLamp, Block.Fan, Block.Dirt };
            foreach (Block kind in kinds) Assert.That(Solids.Models.Any(m => m.Block == kind), $"{kind} has parts");
            Cell yard = Yard(37, 24);
            for (int i = 0; i < kinds.Length; i++)
            {
                World.Set(yard + new Cell(i * 3, 0, 3), kinds[i]);
                for (int x = 0; x < 3; x++) for (int y = 0; y < 3; y++) if (x + y < 4) World.Set(yard + new Cell(i * 3 + x - 1, y, 7), kinds[i]);
            }
            game.Player.Stand(yard + new Cell(4, 0, -2), 0f, 8f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("260_cubes");
            game.Player.Stand(yard + new Cell(1, 0, 1), 0f, 20f);
            yield return new WaitForSeconds(1f);
            yield return Shot("261_cubes_near");
            game.Player.Stand(yard + new Cell(7, 0, 1), 0f, 20f);
            yield return new WaitForSeconds(1f);
            yield return Shot("262_cubes_near");
            // The edge of the turf from above: nothing hangs over it but its own cubes.
            game.Player.Stand(yard + new Cell(5, 0, 2), 45f, 35f);
            yield return new WaitForSeconds(1f);
            yield return Shot("265_turf_edge");
            game.Player.Stand(yard + new Cell(1, 0, 5), 0f, 0f);
            yield return new WaitForSeconds(1f);
            yield return Shot("263_cubes_wall");
            // The blocks of the standard 32x32: from a corner, as on the picture they are made after, and as walls.
            foreach ((Cell stand, float yaw, string name) in new[] { (new Cell(14, 1, 1), -45f, "266_mossy_bricks"), (new Cell(13, 1, 1), 45f, "267_crate"),
                (new Cell(16, 1, 1), 45f, "269_slate"), (new Cell(19, 1, 1), 45f, "270_pipes"), (new Cell(22, 1, 1), 45f, "271_ether_core"), (new Cell(25, 1, 1), 45f, "272_vent"),
                (new Cell(-2, 1, 1), 45f, "274_stone"), (new Cell(1, 1, 1), 45f, "275_planks"), (new Cell(4, 1, 1), 45f, "276_turf"), (new Cell(28, 1, 1), 45f, "277_earth") })
            {
                World.Set(yard + stand + new Cell(0, -1, 0), Block.Stone);
                game.Player.Stand(yard + stand, yaw, 32f);
                yield return new WaitForSeconds(1.5f);
                yield return Shot(name);
                World.Set(yard + stand + new Cell(0, -1, 0), Block.Air);
            }
            game.Player.Stand(yard + new Cell(13, 0, 4), 0f, 0f);
            yield return new WaitForSeconds(1f);
            yield return Shot("268_relief_walls");
            game.Player.Stand(yard + new Cell(22, 0, 1), 0f, 0f);
            yield return new WaitForSeconds(1f);
            yield return Shot("273_relief_walls");
            // The land itself, which is made of rock, earth and turf.
            game.Player.Stand(yard + new Cell(4, 3, 14), 0f, 12f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("278_land");
            // Among blocks in the former style.
            var random = new System.Random(3);
            Block[] others = { Block.Dirt, Block.Bricks, Block.Timber, Block.Gears };
            for (int x = -1; x < 11; x++) for (int y = 0; y < 3; y++) World.Set(yard + new Cell(x, y, 7), random.Next(2) == 0 ? kinds[random.Next(kinds.Length)] : others[random.Next(4)]);
            game.Player.Stand(yard + new Cell(4, 0, 3), 0f, 5f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("264_cubes_mixed");
            // One kind fills a chunk with a hollow surface: the most there can be.
            foreach (Block kind in kinds)
            {
                Cell chunk = new Cell(yard.X >> 4, yard.Y >> 4, yard.Z >> 4);
                for (int x = 0; x < 12; x++) for (int z = 0; z < 12; z++) for (int y = 0; y < 4; y++) World.Set(yard + new Cell(x, y, z), (x + z & 1) == 0 && y < 1 + (x * 7 + z * 3) % 4 ? kind : Block.Air);
                var shape = new MeshData();
                var parts = new Solids.Parts();
                float cells = float.MaxValue, corners = float.MaxValue;
                for (int i = 0; i < 8; i++)
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    Mesher.Build(World, Run.Light, chunk, shape, true);
                    cells = Mathf.Min(cells, (float)watch.Elapsed.TotalMilliseconds);
                    watch.Restart();
                    parts.Make(shape);
                    corners = Mathf.Min(corners, (float)watch.Elapsed.TotalMilliseconds);
                }
                Debug.Log($"CUBES {kind}: {shape.Solids.Count} blocks, {parts.Count} corners, cells {cells:0.0} ms, parts {corners:0.0} ms");
                Assert.That(corners, Is.LessThan(40f), $"milliseconds for one chunk of {kind}");
            }
        }
    }
}
