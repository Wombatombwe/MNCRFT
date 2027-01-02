using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    public sealed partial class PlayTests
    {
        /// <summary>A river west of the origin runs out through a shaft: every skin of water has to follow it, or there are holes with straight edges.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator ARiverRunsOutWithoutHoles()
        {
            yield return Wide(1);
            FluidView view = game.View.Fluids;
            var shaft = new Cell(-1318, Land.Sea - 1, 671);
            World.Streaming.Need(shaft, 3);
            Assert.That(World.Water(shaft + new Cell(-1, 0, 0)), Is.EqualTo(World.Full), "the river is there");
            // Across the edge between two chunks, upstream: there the water sinks late.
            Vector3 eye = new Vector3(-1312, 0, 648), at = new Vector3(-1318, 0, 640);
            Leap(Generator.TopCell(World, (int)eye.x, (int)eye.z), Mathf.Atan2(at.x - eye.x, at.z - eye.z) * Mathf.Rad2Deg, 22f);
            yield return Arrive();
            yield return Shot("river_0");
            for (int down = 0; down < 6; down++) World.Set(shaft + new Cell(0, -down, 0), Block.Air);
            for (int x = 0; x < 8; x++)
            for (int z = -2; z < 3; z++)
            for (int down = 6; down < 9; down++) World.Set(shaft + new Cell(x, -down, z), Block.Air);
            Time.captureDeltaTime = 0.1f;
            int flowed = 0;
            World.Flowed += c => flowed++;
            var fresh = new WaterMesh();
            var watch = new System.Diagnostics.Stopwatch();
            int wrong = 0, seen = 0;
            for (int part = 1; part <= 3; part++)
            {
                // Nobody looks meanwhile.
                int mask = Camera.main.cullingMask;
                Camera.main.cullingMask = 0;
                for (int i = 0; i < 360; i++)
                {
                    Run.Rest(99f, 99f);
                    yield return null;
                }
                Camera.main.cullingMask = mask;
                // Nothing flows while the game waits. Then all that is drawn must be as the water is.
                Time.timeScale = 0f;
                for (int i = 0; i < 600 && view.Waiting > 0; i++) yield return null;
                Assert.That(view.Waiting, Is.Zero);
                var took = new List<double>();
                for (int z = (shaft.Z >> 4) - 3; z <= (shaft.Z >> 4) + 3; z++)
                for (int x = (shaft.X >> 4) - 3; x <= (shaft.X >> 4) + 3; x++)
                {
                    var chunk = new Cell(x, shaft.Y >> 4, z);
                    watch.Restart();
                    fresh.Build(World, Run.Light, chunk);
                    if (fresh.VertexCount > 0) took.Add(watch.Elapsed.TotalMilliseconds);
                    Mesh sheet = view.Sheet(chunk);
                    Vector3[] drawn = sheet ? sheet.vertices : new Vector3[0];
                    seen++;
                    bool same = drawn.Length == fresh.VertexCount;
                    for (int i = 0; same && i < drawn.Length; i++) same = Mathf.Abs(drawn[i].y - fresh.Positions[i * 3 + 1]) < 0.01f;
                    if (!same) wrong++;
                }
                Debug.Log($"RIVER {part}: flowed {flowed}, wrong {wrong} of {seen}, one skin takes {took.Average():0.00} ms, twelve at once {took.OrderByDescending(t => t).Take(12).Sum():0.0} ms");
                yield return Shot("river_" + part);
                Time.timeScale = 1f;
            }
            Time.captureDeltaTime = 0f;
            Assert.That(flowed, Is.GreaterThan(1000), "the river runs");
            Assert.That(wrong, Is.Zero, "skins that are not as the water is");
        }
    }
}
