using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    /// <summary>The endless world as a player gets it.</summary>
    public sealed partial class PlayTests
    {
        IEnumerator Wide(int seed)
        {
            if (Directory.Exists(saves)) Directory.Delete(saves, true);
            endless = seed;
            yield return Reload();
            game.View.Lands.Snap = true;
            yield return Tap(Key.Digit1);
            for (int i = 0; i < 20 && Time.timeScale == 0f; i++) yield return Tap(Key.Enter);
        }

        /// <summary>Waits until everything that can be seen is there.</summary>
        IEnumerator Arrive(int frames = 900)
        {
            for (int i = 0; i < 3; i++) yield return null;
            // Nobody looks meanwhile, and without a video card each picture takes long.
            Camera eye = Camera.main;
            int mask = eye.cullingMask;
            eye.cullingMask = 0;
            while (frames-- > 0 && !game.View.Ready) yield return null;
            eye.cullingMask = mask;
            Assert.That(game.View.Ready, "the land has come and is drawn");
        }

        void Leap(Cell to, float yaw, float pitch)
        {
            World.Streaming.Need(to, 3);
            game.Player.Stand(to, yaw, pitch);
        }

        [UnityTest]
        public IEnumerator TheEndlessWorldFollowsThePlayerAndIsSaved()
        {
            yield return Wide(7);
            Assert.That(World.Endless);
            yield return Arrive();
            yield return Shot("land_start");
            Assert.That(game.View.Lands.HorizonShown);
            Cell home = World.Hearth, far = home + new Cell(-700, 0, 400);
            while (World.Land.TopAt(far.X, far.Z) <= Land.Sea + 1) far += new Cell(-16, 0, 0);
            World.Streaming.Need(far, 2);
            far = Generator.TopCell(World, far.X, far.Z);
            Leap(far, 40f, 8f);
            yield return Arrive();
            Assert.That(World.Has((far.X >> 4) + 6, far.Z >> 4));
            Assert.That(World.Has((home.X >> 4) + 4, home.Z >> 4), "the home stays");
            // What is left behind goes one column at a frame.
            for (int i = 0; i < 900 && World.Has((home.X >> 4) + 7, home.Z >> 4); i++) yield return null;
            Assert.That(!World.Has((home.X >> 4) + 7, home.Z >> 4), "the land left behind goes");
            World.Set(far + new Cell(2, 0, 2), Block.Planks);
            World.Set(far + new Cell(2, 0, 3), Block.Torch);
            yield return Shot("land_far");

            // Written and read again.
            yield return Tap(Key.Escape);
            yield return Reload();
            Assert.That(World.Endless);
            Assert.That(World.Land.Seed, Is.EqualTo(7));
            yield return Tap(Key.Enter);
            yield return Arrive();
            Assert.That(World.Get(far + new Cell(2, 0, 2)), Is.EqualTo(Block.Planks));
            Assert.That(game.Player.Feet, Is.EqualTo(far));
        }

        /// <summary>A place to stand in a cavern of this kind, with room to look around, or null.</summary>
        static (Cell cell, float yaw)? Under(Land land, World world, Biome biome)
        {
            int storey = ((int)biome - (int)Biome.RootGarden) / 2, middle = new[] { 142, 104, 60, 19 }[storey];
            (Cell, float)? best = null;
            int most = 0, tried = 0;
            for (int ring = 0; ring < 60 && tried < 14; ring++)
            for (int k = 0; k < Mathf.Max(1, ring * 6) && tried < 14; k++)
            {
                float turn = k * Mathf.PI * 2f / Mathf.Max(1, ring * 6);
                var c = new Cell(land.Camp.X + (int)(Mathf.Cos(turn) * ring * 24), middle, land.Camp.Z + (int)(Mathf.Sin(turn) * ring * 24));
                if (land.DeepAt(c) != biome || land.DeepAt(c + new Cell(14, 0, 0)) != biome || land.DeepAt(c + new Cell(0, 0, -14)) != biome) continue;
                world.Streaming.Need(c, 3);
                while (c.Y > 3 && !world.IsSolid(c.Down)) c = c.Down;
                if (world.IsSolid(c) || world.IsSolid(c.Up) || world.Water(c) > 0) continue;
                tried++;
                for (int way = 0; way < 12; way++)
                {
                    float yaw = way * 30f;
                    int open = 0;
                    for (int aside = -2; aside <= 2; aside++)
                    {
                        Vector3 along = Quaternion.Euler(aside == 0 ? -4f : 0f, yaw + aside * 14f, 0f) * Vector3.forward;
                        for (int far = 1; far < 46; far++, open++)
                            if (world.IsSolid(new Cell(Mathf.FloorToInt(c.X + 0.5f + along.x * far), Mathf.FloorToInt(c.Y + 1.6f + along.y * far), Mathf.FloorToInt(c.Z + 0.5f + along.z * far)))) break;
                    }
                    if (open <= most) continue;
                    most = open;
                    best = (c, yaw);
                }
            }
            return best;
        }

        /// <summary>The trees of far lands where they grow, and the red canyon.</summary>
        [UnityTest, Timeout(1800000)]
        public IEnumerator FarTreesGrow()
        {
            yield return Wide(4);
            Settings.Now.graphic = (int)Beauty.High;
            Settings.Now.Apply(Camera.main);
            game.View.Adjust();
            Land land = World.Land;
            foreach (Block wanted in new[] { Block.Acacia, Block.Palm, Block.Redwood, Block.Bamboo })
            {
                // The column with the most of it among many.
                Cell best = default;
                int most = 0, looked = 0;
                for (int i = 0; i < 2600 && looked < 90; i++)
                {
                    int cx = i % 51 * 7 - 178, cz = i / 51 * 7 - 178;
                    Biome biome = land.BiomeAt(cx * 16 + 8, cz * 16 + 8);
                    bool fits = wanted == Block.Maple ? biome == Biome.Forest || biome == Biome.Gold : wanted == Block.Acacia ? biome == Biome.Meadow || biome == Biome.Canyon
                        : wanted == Block.Palm ? biome == Biome.Desert || biome == Biome.Meadow : wanted == Block.Redwood ? biome == Biome.Taiga
                        : wanted == Block.Bamboo ? biome == Biome.Blossom || biome == Biome.Swamp : biome == Biome.Canyon;
                    if (!fits) continue;
                    looked++;
                    Column column = land.Make(cx, cz);
                    int count = 0;
                    Cell at = default;
                    for (int y = Land.Sea; y < World.EndlessHeight; y++) for (int z = 0; z < 16; z++) for (int x = 0; x < 16; x++)
                        if (wanted == Block.Bamboo ? column.Get(x, y, z) == Block.Beam && column.LookAt(x, y, z) == Shapes.Cane : column.Get(x, y, z) == wanted)
                        {
                            if (count++ == 0) at = new Cell(cx * 16 + x, y, cz * 16 + z);
                        }
                    if (count > most) (most, best) = (count, at);
                }
                Assert.That(most, Is.GreaterThan(0), wanted + " grows somewhere");
                World.Streaming.Need(best, 3);
                yield return Arrive();
                var (cell, yaw) = Best(World, best, wanted == Block.Redwood ? 20 : 12);
                Leap(cell, yaw, wanted == Block.Redwood ? -14f : -2f);
                yield return Arrive();
                yield return new WaitForSeconds(1.5f);
                yield return Shot("240_far_" + wanted);
            }
        }

        /// <summary>Where to stand to see a place from some way off, with nothing between.</summary>
        static (Cell cell, float yaw) Best(World world, Cell to, int away)
        {
            (Cell, float) best = (Generator.TopCell(world, to.X + 4, to.Z + 4), 225f);
            int most = -1;
            for (int way = 0; way < 24; way++)
            for (int far = away - 4; far <= away + 4; far += 4)
            {
                float turn = way * Mathf.PI / 12f;
                Cell c = Generator.TopCell(world, to.X + (int)(Mathf.Cos(turn) * far), to.Z + (int)(Mathf.Sin(turn) * far));
                // On the ground, not in the crown of a tree, and with dry feet.
                while (c.Y > Land.Sea && (Blocks.IsLeaves(world.Get(c.Down)) || !world.IsSolid(c.Down))) c = c.Down;
                if (c.Y <= Land.Sea + 1 || world.IsSolid(c) || Blocks.IsTrunk(world.Get(c.Down)) || c.Y > to.Y + 7 || c.Y < to.Y - 5 || world.IsSolid(c.Up)) continue;
                Vector3 from = new Vector3(c.X + 0.5f, c.Y + 1.6f, c.Z + 0.5f), along = new Vector3(to.X + 0.5f, to.Y + 2.5f, to.Z + 0.5f) - from;
                int open = 0;
                for (float step = 0.5f; step < along.magnitude; step += 0.5f, open++)
                {
                    Vector3 p = from + along.normalized * step;
                    if (world.IsSolid(new Cell(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z)))) break;
                }
                if (open <= most) continue;
                most = open;
                best = (c, Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg);
            }
            return best;
        }

        static (Cell cell, float yaw)? Over(Land land, World world, Biome biome)
        {
            (Cell, float)? best = null;
            int most = int.MinValue, tried = 0;
            for (int ring = 0; ring < 90 && tried < 60; ring++)
            for (int k = 0; k < Mathf.Max(1, ring * 6) && tried < 60; k++)
            {
                float turn = k * Mathf.PI * 2f / Mathf.Max(1, ring * 6);
                int x = land.Camp.X + (int)(Mathf.Cos(turn) * ring * 40), z = land.Camp.Z + (int)(Mathf.Sin(turn) * ring * 40), top = land.TopAt(x, z);
                if (land.BiomeAt(x, z) != biome || top <= Land.Sea + 1) continue;
                tried++;
                for (int way = 0; way < 8; way++)
                {
                    Vector3 along = Quaternion.Euler(0f, way * 45f, 0f) * Vector3.forward;
                    // Land of its own kind ahead, a little lower than the eyes.
                    int good = 0;
                    for (int far = 8; far < 130; far += 8)
                    {
                        int px = x + (int)(along.x * far), pz = z + (int)(along.z * far), here = land.TopAt(px, pz);
                        good += (land.BiomeAt(px, pz) == biome ? 3 : 0) + (here < top + 2 ? 2 : -6) + (here < Land.Sea ? 1 : 0);
                    }
                    if (good <= most) continue;
                    most = good;
                    best = (new Cell(x, top, z), way * 45f);
                }
            }
            return best;
        }

        /// <summary>Corners of the blocks near by that are put together from parts.</summary>
        int PartsNear() => game.View.GetComponentsInChildren<MeshFilter>().Sum(part => part.sharedMesh && part.sharedMesh.name.EndsWith(" parts") ? part.sharedMesh.vertexCount : 0);

        [UnityTest, Timeout(540000)]
        public IEnumerator BlocksHaveTheirNewAndTheirFormerLook()
        {
            yield return Wide(7);
            // A show of blocks on a stage in the open, and a brow of grass before it.
            Cell stage = Generator.TopCell(World, World.Hearth.X + 24, World.Hearth.Z) + new Cell(0, 7, 0);
            for (int x = -1; x < 17; x++)
            for (int z = -7; z < 9; z++)
            {
                World.Set(stage + new Cell(x, -1, z), z < 0 ? Block.Planks : Block.Grass);
                for (Cell c = stage + new Cell(x, -2, z); !World.IsSolid(c); c = c.Down) World.Set(c, Block.Stone);
                for (int y = 0; y < 12; y++) World.Set(stage + new Cell(x, y, z), Block.Air);
            }
            Block[] shown =
            {
                Block.Grass, Block.Dirt, Block.Stone, Block.Crystal, Block.Iron, Block.Coal, Block.Slate, Block.Basalt,
                Block.Timber, Block.Leaves, Block.Sandstone, Block.Clay, Block.Sand, Block.Amethyst, Block.Frost, Block.Magma,
                Block.MossStone, Block.GoldLeaves, Block.Blossom, Block.Needles, Block.Gravel, Block.Snow, Block.Ice, Block.Cactus
            };
            for (int i = 0; i < shown.Length; i++) World.Set(stage + new Cell(i % 8 * 2, i / 8 * 2, i / 8 * 2), shown[i]);
            for (int i = 8; i < shown.Length; i++) 
                for (int y = 0; y < i / 8 * 2; y++) World.Set(stage + new Cell(i % 8 * 2, y, i / 8 * 2), Block.Stone);
            game.Run.Rest(99f, 99f);
            Leap(stage + new Cell(7, 0, -6), 0f, 2f);
            yield return Arrive();
            // By itself, a computer that draws in software takes the simple picture, which has no parts.
            Settings.Now.graphic = (int)Beauty.High;
            Settings.Now.distance = 0;
            Settings.Now.Apply(Camera.main);
            game.View.Adjust();
            yield return Arrive();
            for (int i = 0; i < 3; i++) yield return null;
            yield return Shot("blocks_new");
            Leap(stage + new Cell(6, 0, -2), 0f, 24f);
            for (int i = 0; i < 3; i++) yield return null;
            yield return Shot("blocks_near");
            Leap(stage + new Cell(1, 0, -2), 0f, 24f);
            for (int i = 0; i < 3; i++) yield return null;
            yield return Shot("blocks_near_grass");
            Assert.That(PartsNear(), Is.GreaterThan(1000), "blocks near by are put together from parts");

            yield return Tap(Key.Escape);
            yield return Tap(Key.N);
            yield return ClickValue(15, false);
            yield return Shot("blocks_setting");
            Assert.That(Settings.Now.Sculpted, Is.False);
            yield return Tap(Key.N);
            yield return Tap(Key.Enter);
            Leap(stage + new Cell(7, 0, -6), 0f, 2f);
            yield return Arrive();
            for (int i = 0; i < 3; i++) yield return null;
            yield return Shot("blocks_old");
            Assert.That(PartsNear(), Is.Zero, "the former look has plain blocks");

            yield return Tap(Key.Escape);
            yield return Tap(Key.N);
            yield return ClickValue(15, false);
            Assert.That(Settings.Now.Sculpted);
        }

        // Every land once, above and below. Which ones, and how beautiful: GLUBINA_LANDS="Peaks Desert", GLUBINA_FINE=1.
        [UnityTest, Timeout(1200000)]
        public IEnumerator EveryLandCanBeSeen()
        {
            string wanted = Environment.GetEnvironmentVariable("GLUBINA_LANDS"), fine = Environment.GetEnvironmentVariable("GLUBINA_FINE");
            yield return Wide(int.TryParse(Environment.GetEnvironmentVariable("GLUBINA_SEED"), out int seed) ? seed : 7);
            if (!string.IsNullOrEmpty(fine))
            {
                Settings.Now.graphic = (int)Beauty.High;
                Settings.Now.Apply(Camera.main);
                game.View.Adjust();
            }
            else if (string.IsNullOrEmpty(wanted)) wanted = "Peaks Desert MushroomWood Geode";
            var seen = new List<string>();
            foreach (Biome biome in Enum.GetValues(typeof(Biome)).Cast<Biome>())
            {
                if (biome == Biome.Rock || (!string.IsNullOrEmpty(wanted) && !wanted.Split(' ').Contains(biome.ToString()))) continue;
                bool under = biome > Biome.Rock;
                var place = under ? Under(World.Land, World, biome) : Over(World.Land, World, biome);
                Assert.That(place.HasValue, biome + " is nowhere");
                Cell at = place.Value.cell;
                if (!under)
                {
                    World.Streaming.Need(at, 2);
                    // On the ground, not in the crown of a tree.
                    for (int aside = 0; aside < 40 && (World.IsSolid(at) || World.IsSolid(at.Up) || World.IsSolid(at + new Cell(0, 5, 0))); aside++)
                    {
                        at += new Cell(aside % 5 == 4 ? -4 : 1, 0, aside % 5 == 4 ? 1 : 0);
                        at = new Cell(at.X, World.Land.TopAt(at.X, at.Z), at.Z);
                    }
                }
                Leap(at, place.Value.yaw, under ? -3f : 6f);
                game.Run.Rest(99f, 99f);
                yield return Arrive();
                game.Run.Rest(99f, 99f);
                // Whoever lives here, before the eyes.
                int came = 0;
                AnimalKind[] some = Siege.LivesIn(biome);
                for (int k = 0; k < 24 && came < 3; k++)
                {
                    Vector3 along = Quaternion.Euler(0f, place.Value.yaw - 26f + k * 17 % 53, 0f) * Vector3.forward * (4.5f + k * 0.3f);
                    var c = new Cell(Mathf.FloorToInt(at.X + 0.5f + along.x), at.Y + 3, Mathf.FloorToInt(at.Z + 0.5f + along.z));
                    for (int down = 0; down < 7 && !World.IsSolid(c.Down); down++) c = c.Down;
                    AnimalKind kind = some[came % some.Length];
                    if (kind == AnimalKind.Moth) c += new Cell(0, 2, 0);
                    if (World.IsSolid(c.Down) != (kind != AnimalKind.Moth) || game.Siege.Add(kind, c) == null) continue;
                    came++;
                }
                for (int i = 0; i < 6; i++) yield return null;
                Assert.That(under ? game.View.Lands.Here : game.View.Lands.Above, Is.EqualTo(biome));
                Assert.That(game.SiegeView.Beasts, Is.EqualTo(game.Siege.Animals.Count));
                yield return Shot("land_" + biome);
                seen.Add(biome.ToString());
            }
            Assert.That(seen, Is.Not.Empty);
        }
    }
}
