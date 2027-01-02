using System;
using System.Collections;
using System.Linq;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    /// <summary>Bushes and mushrooms as the player sees them, and the rough trees that stand in for those far away.</summary>
    public sealed partial class PlayTests
    {
        [UnityTest, Timeout(1200000)]
        public IEnumerator BushesMushroomsAndTreesFarAway()
        {
            yield return Wide(7);
            Finest();
            World.Streaming.Need(World.Land.Camp, 5);
            Cell stage = Meadow(40, 64);
            game.Run.Rest(99f, 99f);

            WildView wild = game.View.Wild;
            for (int i = 0; i < WildView.Looks; i++)
            {
                (int near, int far) bush = wild.Triangles(Block.Bush, i), berries = wild.Triangles(Block.BerryBush, i), mushroom = wild.Triangles(Block.Mushroom, i);
                Assert.That(bush.near, Is.InRange(300, 1000));
                Assert.That(berries.near, Is.InRange(bush.near + 100, 1500));
                Assert.That(mushroom.near, Is.InRange(200, 400));
                Assert.That((bush.far, berries.far), Is.EqualTo((Mathf.Clamp(bush.far, 50, 260), Mathf.Clamp(berries.far, 50, 260))));
            }
            foreach (TreeKind kind in Enum.GetValues(typeof(TreeKind)).Cast<TreeKind>().Where(k => k != TreeKind.None))
                foreach (TreeAge age in new[] { TreeAge.Young, TreeAge.Middle, TreeAge.Grown })
                    for (int i = 0; i < Trees.Shapes; i++)
                    {
                        (int near, int far) = game.View.Woods.Triangles(kind, age, i);
                        Assert.That(far, Is.InRange(50, 700), $"{kind} {age}");
                        Assert.That(far, Is.LessThan(near * 0.6f), $"{kind} {age}");
                    }

            // Two rows at the feet: bushes, and bushes with berries.
            int before = wild.Count;
            for (int i = 0; i < 6; i++)
            {
                World.Set(stage + new Cell(i * 2 - 5, 0, 0), Block.BerryBush);
                World.Set(stage + new Cell(i * 2 - 5, 0, 3), Block.Bush);
            }
            Assert.That(wild.Count, Is.EqualTo(before + 12));
            Leap(stage + new Cell(0, 0, -5), 0f, 14f);
            yield return Arrive();
            for (int i = 0; i < 20; i++) yield return null;
            yield return Shot("wild_bushes");
            // More of the land has come meanwhile, with bushes of its own.
            int standing = wild.Count;
            Cell picked = stage + new Cell(1, 0, 0);
            for (int i = 0; i < 200 && World.Get(picked) == Block.BerryBush; i++) game.Run.Mine(picked, 0.05f);
            Assert.That(World.Get(picked), Is.EqualTo(Block.Bush));
            Assert.That(wild.Count, Is.EqualTo(standing));
            yield return Shot("wild_picked");
            foreach (Block item in new[] { Block.Bush, Block.Mushroom }) Assert.That(wild.Model(item), Is.Not.Null, item.ToString());

            // Mushrooms in the dark, under a roof.
            Cell dark = stage + new Cell(20, 0, 0);
            for (int x = -5; x <= 5; x++) for (int z = -5; z <= 7; z++) for (int y = 0; y <= 4; y++)
                if (y == 4 || Math.Abs(x) == 5 || z == -5 || z == 7) World.Set(dark + new Cell(x, y, z), Block.Stone);
            for (int x = -4; x <= 4; x++) for (int z = -4; z <= 6; z++) World.Set(dark + new Cell(x, -1, z), Block.Mycelium);
            for (int i = 0; i < 8; i++) World.Set(dark + new Cell(i % 4 * 2 - 3, 0, i / 4 * 2 + i % 2), Block.Mushroom);
            World.Set(dark + new Cell(-4, 0, 4), Block.Torch);
            Leap(dark + new Cell(0, 0, -3), 0f, 20f);
            yield return Arrive();
            for (int i = 0; i < 20; i++) yield return null;
            yield return Shot("wild_mushrooms");

            // The same trees from both sides of the line: near they are whole, a few steps back they are rough.
            TreeKind[] kinds = { TreeKind.Oak, TreeKind.Birch, TreeKind.Maple, TreeKind.Cherry, TreeKind.Acacia, TreeKind.Willow, TreeKind.Spruce, TreeKind.SnowSpruce, TreeKind.Palm };
            for (int i = 0; i < kinds.Length; i++) Assert.That(Trees.Plant(World, stage + new Cell(i * 8 - 32, 0, 58), kinds[i]), kinds[i].ToString());
            foreach (int z in new[] { 26, 8, -6 })
            {
                Leap(stage + new Cell(0, 0, z), 0f, -4f);
                yield return Arrive();
                for (int i = 0; i < 20; i++) yield return null;
                yield return Shot("trees_far_" + (58 - z));
            }
        }
    }
}
