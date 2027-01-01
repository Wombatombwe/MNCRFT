using System.Collections;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    /// <summary>Greenhouses as the player builds them, and how they look.</summary>
    public sealed partial class PlayTests
    {
        /// <summary>Five wide and six deep, two high, with a roof that rises along x, a door to the front and two vents.</summary>
        void Greenhouse(Cell o)
        {
            void Put(int x, int y, int z, Pane part, int side) => World.Set(o + new Cell(x, y, z), Block.Glazing, Glazing.Look(part, side));
            for (int y = 0; y < 2; y++)
            {
                Pane wall = y == 0 ? Pane.Sill : Pane.Wall;
                for (int z = 0; z < 6; z++)
                {
                    Put(0, y, z, wall, 1);
                    Put(4, y, z, wall, 0);
                }
                for (int x = 1; x < 4; x++)
                {
                    Put(x, y, 0, x == 2 ? y == 0 ? Pane.Door : Pane.DoorTop : wall, 3);
                    Put(x, y, 5, wall, 2);
                }
            }
            foreach (int z in new[] { 0, 5 })
            {
                for (int x = 1; x < 4; x++) Put(x, 2, z, Pane.Wall, z == 0 ? 3 : 2);
                Put(2, 3, z, Pane.Wall, z == 0 ? 3 : 2);
            }
            for (int z = 0; z < 6; z++)
            {
                for (int i = 0; i < 2; i++)
                {
                    Put(i, 2 + i, z, i == 1 && (z == 2 || z == 3) ? Pane.Vent : Pane.Roof, 1);
                    Put(4 - i, 2 + i, z, Pane.Roof, 0);
                }
                Put(2, 4, z, Pane.Ridge, 0);
            }
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator AGreenhouseIsBuiltAndOpened()
        {
            yield return Wide(7);
            yield return Dressed();
            Finest();
            Settings.Now.smoothing = 0;
            Settings.Now.Apply(Camera.main);
            World.Streaming.Need(World.Land.Camp, 4);
            Cell c = Meadow(12, 16);
            Leap(c, 0f, 40f);
            yield return Arrive();
            Time.captureDeltaTime = 0.1f;
            yield return new WaitForSeconds(2f);

            // By hand: a wall on the ground stands at the far edge, and a roof on it is low there.
            Block wall = Glazing.Item(Pane.Wall);
            Run.Give(wall, 3);
            Hold(wall);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("glass_0_in_hand");
            Cell ground = game.Player.Target ?? c, at = ground.Up;
            yield return Click();
            Assert.That(World.Get(at), Is.EqualTo(Block.Glazing));
            Assert.That((Glazing.PartOf(World.Look(at)), Glazing.SideOf(World.Look(at)), Run.Count(wall)), Is.EqualTo((Pane.Wall, 2, 2)));
            Assert.That(game.View.Panes.CountOf("Wall"), Is.EqualTo(1));
            // One across at its end: both become a corner.
            World.Set(at + new Cell(1, 0, 0), Block.Glazing, Glazing.Look(Pane.Wall, 2));
            World.Set(at + new Cell(1, 0, -1), Block.Glazing, Glazing.Look(Pane.Wall, 0));
            Assert.That((game.View.Panes.CountOf("Wall"), game.View.Panes.CountOf("Wall_Corner")), Is.EqualTo((2, 1)));
            yield return new WaitForSeconds(0.5f);
            yield return Shot("glass_1_corner");
            foreach (Cell gone in new[] { at, at + new Cell(1, 0, 0), at + new Cell(1, 0, -1) }) World.Set(gone, Block.Air);
            Assert.That(game.View.Panes.Count, Is.EqualTo(0));

            // A whole one with fields in it.
            Cell o = c + new Cell(-2, 0, 4);
            var kinds = new[] { CropKind.Tomato, CropKind.Carrot, CropKind.Wheat };
            for (int x = 1; x < 4; x++)
                for (int z = 1; z < 5; z++)
                {
                    Cell bed = o + new Cell(x, 0, z);
                    World.Set(bed, Block.Air);
                    if (x == 2 && z < 3) continue;
                    World.Set(bed.Down, Block.Tilled, 1);
                    World.Set(bed, Block.Crop, Crops.Look(kinds[x - 1], CropStage.Mature));
                }
            Greenhouse(o);
            Assert.That(game.Siege.Fields.IsSheltered(o + new Cell(1, 0, 2)), Is.True);
            Assert.That((game.View.Panes.CountOf("Sill_Corner"), game.View.Panes.CountOf("Ridge"), game.View.Panes.CountOf("Ridge_Gable")), Is.EqualTo((4, 6, 2)));
            Assert.That(game.View.Panes.CountOf("Roof_Gable") + game.View.Panes.CountOf("Roof_Gable_Mirrored"), Is.EqualTo(8));
            game.Player.Stand(c + new Cell(-5, 0, 0), 35f, -8f);
            yield return new WaitForSeconds(3f);
            yield return Shot("glass_2_house");
            game.Player.Stand(c + new Cell(0, 0, 2), 0f, 0f);
            yield return new WaitForSeconds(1f);
            yield return Shot("glass_3_door");
            yield return Tap(Key.E);
            yield return new WaitForSeconds(1f);
            Assert.That(Glazing.IsOpen(World.Look(o + new Cell(2, 0, 0))) && Glazing.IsOpen(World.Look(o + new Cell(2, 1, 0))), Is.True, "both halves");
            yield return Shot("glass_4_open");
            foreach (int z in new[] { 2, 3 }) Assert.That(game.Siege.Turn(o + new Cell(1, 3, z)), Is.True);
            game.Player.Stand(o + new Cell(2, 0, 1), 0f, 0f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("glass_5_inside");
            game.Player.Stand(o + new Cell(2, 0, 1), -50f, -40f);
            yield return new WaitForSeconds(1f);
            yield return Shot("glass_6_vents");

            foreach (Pane part in new[] { Pane.Sill, Pane.Door, Pane.Roof, Pane.Ridge, Pane.Flat, Pane.Vent }) Run.Give(Glazing.Item(part), 4);
            Run.Give(Block.Sand, 20);
            Run.Give(Block.CopperOre, 5);
            yield return Tap(Key.Tab);
            yield return new WaitForSeconds(0.6f);
            yield return Click(Hud.Bags.PointOfTrade(Recipe.GlassWall));
            yield return new WaitForSeconds(0.6f);
            yield return Shot("glass_7_bag");
        }
    }
}
