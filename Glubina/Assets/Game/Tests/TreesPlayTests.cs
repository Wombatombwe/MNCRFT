using System;
using System.Collections;
using System.Linq;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    /// <summary>Trees as the player sees them: every kind in a row, a forest, and one that is felled.</summary>
    public sealed partial class PlayTests
    {
        /// <summary>A flat meadow high over the land, with nothing else on it.</summary>
        Cell Meadow(int wide, int deep)
        {
            Cell c = World.Land.Camp;
            int top = 0;
            for (int x = -wide; x <= wide; x += 4) for (int z = -8; z <= deep; z += 4) top = Math.Max(top, World.Top(c.X + x, c.Z + z));
            c = new Cell(c.X, Math.Min(top + 1, World.EndlessHeight - 40), c.Z);
            for (int x = -wide; x <= wide; x++)
            for (int z = -8; z <= deep; z++)
            {
                World.Set(c + new Cell(x, -1, z), Block.Grass);
                World.Set(c + new Cell(x, -2, z), Block.Dirt);
                for (int y = 0; y < 30; y++) if (World.Get(c + new Cell(x, y, z)) != Block.Air) World.Set(c + new Cell(x, y, z), Block.Air);
            }
            return c;
        }

        /// <summary>Without a video card the game takes the plainest look by itself; the shots want the best one.</summary>
        void Finest()
        {
            Settings.Now.graphic = (int)Beauty.High;
            // Smoothed edges too: they showed glowing dots around crowns once.
            Settings.Now.smoothing = 2;
            Settings.Now.Apply(Camera.main);
            game.View.Adjust();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryKindOfTreeStandsAndFalls()
        {
            yield return Wide(7);
            Finest();
            World.Streaming.Need(World.Land.Camp, 4);
            Cell stage = Meadow(40, 40);
            TreeKind[] kinds = Enum.GetValues(typeof(TreeKind)).Cast<TreeKind>().Where(k => k != TreeKind.None && k != TreeKind.Redwood).ToArray();
            foreach (TreeKind kind in Enum.GetValues(typeof(TreeKind)))
                if (kind != TreeKind.None) Assert.That(Resources.Load<Texture2D>("Trees/T_Tree_" + kind).wrapModeV, Is.EqualTo(TextureWrapMode.Repeat), kind + ": bark runs on up the trunk");
            for (int i = 0; i < kinds.Length; i++) Assert.That(Trees.Plant(World, stage + new Cell(i % 7 * 8 - 24, 0, 6 + i / 7 * 11), kinds[i]), kinds[i].ToString());
            Assert.That(Trees.Plant(World, stage + new Cell(32, 0, 34), TreeKind.Redwood));
            game.Run.Rest(99f, 99f);
            Leap(stage + new Cell(0, 0, -7), 0f, -6f);
            yield return Arrive();
            for (int i = 0; i < 20; i++) yield return null;
            Assert.That(game.View.Woods.Count, Is.GreaterThanOrEqualTo(kinds.Length + 1));
            yield return Shot("trees_kinds");

            Cell oak = stage + new Cell(-24, 0, 6);
            Leap(oak + new Cell(1, 0, -4), -12f, -18f);
            yield return Arrive();
            for (int i = 0; i < 10; i++) yield return null;
            yield return Shot("trees_oak");

            // One is felled, away from where the player stands.
            var run = game.Run;
            int wood = run.Count(Block.Timber);
            run.Facing = (0.5f, 1f);
            for (int i = 0; i < 400 && World.Get(oak) == Block.Tree; i++) run.Mine(oak, 0.05f);
            Assert.That(World.Get(oak), Is.EqualTo(Block.Stump));
            Assert.That(run.Count(Block.Timber), Is.GreaterThan(wood));
            yield return null;
            Assert.That(game.View.Woods.FallingNow, Is.EqualTo(1));
            // Slowly, or a slow machine has it on the ground within one frame.
            Time.timeScale = 0.1f;
            yield return new WaitForSeconds(0.75f);
            yield return Shot("trees_falling");
            Time.timeScale = 1f;
            yield return new WaitForSeconds(1f);
            yield return Shot("trees_fallen");
            // Nobody looks meanwhile: without a video card each of these pictures takes seconds.
            int mask = Camera.main.cullingMask;
            Camera.main.cullingMask = 0;
            yield return new WaitForSeconds(6f);
            Assert.That(game.View.Woods.FallingNow, Is.Zero, "it has gone");

            // The light of torches gets to bark and leaves, also where no sky does.
            World.Set(oak + new Cell(8, 0, -2), Block.Torch);
            for (int x = 3; x <= 13; x++) for (int z = -7; z <= 5; z++) World.Set(oak + new Cell(x, 9, z), Block.Stone);
            for (int y = 0; y < 9; y++) for (int k = -7; k <= 5; k++)
            {
                World.Set(oak + new Cell(3, y, k), Block.Stone);
                World.Set(oak + new Cell(13, y, k), Block.Stone);
                if (k + 10 <= 13 && k + 10 >= 3)
                {
                    World.Set(oak + new Cell(k + 10, y, -7), Block.Stone);
                    World.Set(oak + new Cell(k + 10, y, 5), Block.Stone);
                }
            }
            for (int y = 0; y < 9; y++) for (int x = 3; x <= 13; x++) foreach (int z in new[] { -7, 5 }) World.Set(oak + new Cell(x, y, z), Block.Stone);
            Leap(oak + new Cell(6, 0, -5), 20f, -14f);
            yield return Arrive();
            for (int i = 0; i < 90; i++) yield return null;
            Camera.main.cullingMask = mask;
            yield return null;
            yield return Shot("trees_torch");
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator ASaplingIsPlantedAndGrows()
        {
            yield return Wide(7);
            Finest();
            // Smoothed edges take seconds for each picture without a video card, and the other tests of trees look at them.
            Settings.Now.smoothing = 0;
            Settings.Now.Apply(Camera.main);
            World.Streaming.Need(World.Land.Camp, 4);
            Cell stage = Meadow(40, 40);
            var run = game.Run;
            run.Rest(99f, 99f);
            // Every kind at every age has its models, and something to hold and to show in the bag.
            TreeKind[] kinds = Enum.GetValues(typeof(TreeKind)).Cast<TreeKind>().Where(k => Trees.Seed(k) != Block.Air).ToArray();
            foreach (TreeKind kind in kinds)
            {
                foreach (string age in new[] { "", "_Sapling", "_Young", "_Middle" }) Assert.That(Resources.Load<GameObject>("Trees/Tree_" + kind + age), Is.Not.Null, kind + age);
                // It stands upright: the stem goes as deep into the ground as it was made, only the tips of hanging leaves may be lower,
                // and there is far more of it above than below. One that lies reaches as far to both sides.
                Bounds size = game.View.Woods.Model(Trees.Seed(kind)).GetComponent<MeshFilter>().sharedMesh.bounds;
                Debug.Log($"SAPLING {kind}: from {size.min} to {size.max}");
                Assert.That(size.min.y, Is.InRange(-8.1f / 32, -4.9f / 32), kind + " lies on its side");
                Assert.That(size.max.y, Is.GreaterThan(size.min.y * -2f), kind + " lies on its side");
                Assert.That(Hud.Describe(Trees.Seed(kind), run).title, Does.StartWith("Саженец "));
            }
            Assert.That(game.View.Woods.Model(Block.Branch), Is.Not.Null);

            // Four ages side by side, one row for each of some kinds.
            TreeKind[] shown = { TreeKind.Birch, TreeKind.Oak, TreeKind.Spruce, TreeKind.Palm };
            TreeAge[] ages = { TreeAge.Sapling, TreeAge.Young, TreeAge.Middle, TreeAge.Grown };
            for (int k = 0; k < shown.Length; k++)
            for (int a = 0; a < 4; a++)
            {
                Cell c = stage + new Cell(k * 14 - 27 + a * 3 + a / 2, 0, 9 + a * 2);
                if (ages[a] == TreeAge.Sapling) World.SetThing(c, Trees.Seed(shown[k]));
                else Assert.That(Trees.Plant(World, c, shown[k], ages[a]), $"{shown[k]} {ages[a]}");
            }
            Leap(stage + new Cell(0, 0, -7), 0f, -3f);
            yield return Arrive();
            for (int i = 0; i < 20; i++) yield return null;
            Assert.That(game.View.Woods.Count, Is.GreaterThanOrEqualTo(16));
            yield return Shot("trees_ages");

            // From near, over a bare floor: how saplings stand.
            Cell bare = stage + new Cell(-20, 0, -4);
            TreeKind[] small = { TreeKind.Cactus, TreeKind.Oak, TreeKind.Birch, TreeKind.Spruce, TreeKind.Palm, TreeKind.Bamboo, TreeKind.DeadTree };
            for (int x = -2; x < 16; x++) for (int z = -2; z < 5; z++) World.Set(bare + new Cell(x, -1, z), Block.Sand);
            for (int i = 0; i < small.Length; i++) World.SetThing(bare + new Cell(i * 2, 0, 2), Trees.Seed(small[i]));
            Leap(bare + new Cell(6, 0, -3), 0f, 18f);
            yield return Arrive();
            for (int i = 0; i < 10; i++) yield return null;
            yield return Shot("trees_saplings");

            // The gash of the axe lies on the bark, at every age. Drawing forgets it after one picture.
            Assert.That(Resources.Load<Texture2D>("Trees/T_Tree_Cracks").width, Is.EqualTo(192));
            for (int i = 0; i < 3; i++)
            {
                // The oaks of the first row, from the grown one to the young one, each a little further through.
                Cell oaks = stage + new Cell(-13 + new[] { 10, 7, 3 }[i], 0, 15 - i * 2);
                Leap(oaks + new Cell(0, 0, -3), 0f, i == 2 ? 20f : 4f);
                yield return Arrive();
                for (int k = 0; k < 6; k++) yield return null;
                game.View.Woods.Shake(oaks + (i == 2 ? default : new Cell(0, 1, 0)), 0.95f - i * 0.3f, Camera.main.transform.position);
                yield return Shot("trees_gash_" + i);
            }
            Leap(bare + new Cell(1, 0, -1), 0f, 30f);
            yield return Arrive();
            for (int k = 0; k < 6; k++) yield return null;
            game.View.Woods.Shake(bare + new Cell(0, 0, 2), 0.7f, Camera.main.transform.position);
            yield return Shot("trees_gash_sapling");

            // Put down by hand: first too near to another, then where there is room.
            Block seed = Trees.Seed(TreeKind.Maple);
            run.Give(seed, 2);
            run.Give(Block.Branch, 3);
            run.Give(Trees.Seed(TreeKind.Bamboo), 1);
            Cell oak = stage + new Cell(1 * 14 - 27 + 10, 0, 15), free = stage + new Cell(0, 0, -3), feet = stage + new Cell(0, 0, -7);
            Assert.That((World.Get(oak), run.Place(oak + new Cell(-2, 0, -1), seed, feet), run.Refused, run.Neighbour), Is.EqualTo((Block.Tree, false, Planting.TooClose, TreeKind.Oak)));
            Assert.That(run.Place(free, seed, feet), Is.True);
            Leap(feet, 0f, -12f);
            run.Bag.Swap(run.Bag.Find(Block.Branch), 4);
            run.Bag.Swap(run.Bag.Find(seed), 5);
            run.Bag.Chosen = 5;
            for (int i = 0; i < 12; i++) yield return null;
            yield return Shot("trees_sapling_held");
            run.Bag.Chosen = 4;
            for (int i = 0; i < 12; i++) yield return null;
            yield return Shot("trees_branch_held");
            yield return Tap(Key.Tab);
            yield return Shot("trees_bag");
            yield return Tap(Key.Tab);
            for (int age = 1; age <= 3; age++)
            {
                game.Siege.Grove.Grow(game.Siege.Clock + 2f * age * Siege.DayLength + 1f, feet);
                Assert.That(Trees.AgeAt(World, free), Is.EqualTo(ages[age]));
                for (int i = 0; i < 3; i++) yield return null;
            }

            // A young one comes down like the others.
            Cell young = stage + new Cell(-27 + 3, 0, 11);
            run.Facing = (0.5f, 1f);
            for (int i = 0; i < 400 && World.Get(young) == Block.Tree; i++) run.Mine(young, 0.05f);
            yield return null;
            Assert.That((World.Get(young), game.View.Woods.FallingNow), Is.EqualTo((Block.Stump, 1)));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator AForestIsNoRowOfCopies()
        {
            yield return Wide(7);
            Finest();
            foreach (Biome biome in new[] { Biome.Forest, Biome.Gold, Biome.Taiga, Biome.Blossom, Biome.Swamp })
            {
                var land = World.Land;
                Cell best = default;
                int most = 0, looked = 0;
                for (int i = 0; i < 2600 && looked < 24; i++)
                {
                    int cx = i % 51 * 7 - 178, cz = i / 51 * 7 - 178;
                    if (land.BiomeAt(cx * 16 + 8, cz * 16 + 8) != biome) continue;
                    looked++;
                    Column column = land.Make(cx, cz);
                    int count = 0;
                    Cell at = default;
                    for (int y = Land.Sea; y < World.EndlessHeight; y++) for (int z = 0; z < 16; z++) for (int x = 0; x < 16; x++)
                        if (column.Get(x, y, z) == Block.Tree && count++ == 0) at = new Cell(cx * 16 + x, y, cz * 16 + z);
                    if (count > most) (most, best) = (count, at);
                }
                Assert.That(most, Is.GreaterThan(0), biome.ToString());
                World.Streaming.Need(best, 3);
                yield return Arrive();
                var (cell, yaw) = Best(World, best, 14);
                Leap(cell, yaw, -6f);
                yield return Arrive();
                yield return new WaitForSeconds(1.5f);
                yield return Shot("trees_wood_" + biome);
            }
        }
    }
}
