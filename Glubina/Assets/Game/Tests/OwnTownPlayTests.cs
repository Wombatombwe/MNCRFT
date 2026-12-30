using System;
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
    /// <summary>The player founds a settlement and has houses built, with nothing but keys and mouse.</summary>
    public sealed partial class PlayTests
    {
        IEnumerator Strike(MouseButton button)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(button));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
            yield return null;
        }

        /// <summary>Goes somewhere from where the place pointed at would do for a house.</summary>
        IEnumerator PointAtRoom(Cell near, int from)
        {
            for (int far = from; far < 50; far += 3)
            for (int k = 0; k < 16; k++)
            {
                int x = near.X + (int)(Math.Cos(k * Math.PI / 8) * far), z = near.Z + (int)(Math.Sin(k * Math.PI / 8) * far);
                if (World.Towns.Look(x, z, out Cell plot) != Obstacle.None) continue;
                foreach (var (dx, dz) in new[] { (0, -15), (15, 0), (0, 15), (-15, 0) })
                {
                    if (World.ColumnAt(x + dx >> 4, z + dz >> 4) == null) continue;
                    var stand = new Cell(x + dx, World.ColumnAt(x + dx >> 4, z + dz >> 4).Top(x + dx & 15, z + dz & 15), z + dz);
                    if (stand.Y > plot.Y + 6 || stand.Y < plot.Y - 2 || !Stands(stand)) continue;
                    Face(stand, new Vector3(x + 0.5f, plot.Y, z + 0.5f));
                    for (int i = 0; i < 4; i++) yield return null;
                    if (game.Fits) yield break;
                }
            }
            Assert.Fail("nowhere to build");
        }

        IEnumerator Later(Town town, Func<bool> done)
        {
            for (int i = 0; i < 4000 && !done(); i++)
            {
                World.Towns.Tick(0.5f, game.Player.Body, null);
                if (i % 40 == 0) yield return null;
            }
            Assert.That(done());
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ThePlayerFoundsATown()
        {
            yield return Wide(7);
            Run.Give(Block.Timber, 200);
            Run.Give(Block.Stone, 200);
            Run.Give(Block.Berries, 40);
            Run.Give(Block.Iron, 40);
            yield return Arrive();
            Cell camp = World.Land.Camp;
            yield return Tap(Key.T);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            yield return Pass0(0.5f);
            yield return Shot("own_1_found");
            yield return Tap(Key.Enter);
            Assert.That(game.Placing);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return PointAtRoom(camp, 18);
            yield return Pass(0.5f);
            yield return Shot("own_2_plan");
            yield return Tap(Key.R);
            Assert.That(game.Placing);
            yield return Strike(MouseButton.Left);
            Town town = World.Towns.Own;
            Assert.That(town, Is.Not.Null);
            Assert.That(game.Placing, Is.False);
            Assert.That(Run.Count(Block.Timber), Is.LessThan(200));
            yield return Pass(1f);
            yield return Shot("own_3_founded");
            yield return Later(town, () => town.Houses[0].Done > 0.45f);
            Face(game.Player.Feet, new Vector3(town.Site.Cell.X, town.Site.Cell.Y + 4f, town.Site.Cell.Z));
            yield return Arrive();
            yield return Shot("own_4_builds");
            yield return Later(town, () => town.Houses[0].Level == 1);
            Assert.That(World.Towns.Missing(town.Houses[0]), Is.Zero);

            // The place is taken: the drawing is red and a click does nothing.
            for (int i = 0; i < 4; i++) town.Add((Good)i, 1000f);
            yield return Tap(Key.T);
            yield return Pass0(0.4f);
            yield return Shot("own_5_main");
            yield return Tap(Key.Enter);
            yield return Pass0(0.4f);
            yield return Shot("own_6_build");
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter);
            Assert.That(game.Placing);
            Cell hall = town.Site.Cell;
            var (fx, fz) = TownSite.Front(town.Site.Turns[0]);
            Face(new Cell(hall.X + fx * 13, World.ColumnAt(hall.X + fx * 13 >> 4, hall.Z + fz * 13 >> 4).Top(hall.X + fx * 13 & 15, hall.Z + fz * 13 & 15), hall.Z + fz * 13), new Vector3(hall.X + 0.5f, hall.Y + 1f, hall.Z + 0.5f));
            yield return Pass(0.5f);
            Assert.That(game.Fits, Is.False);
            yield return Shot("own_7_taken");
            yield return Strike(MouseButton.Left);
            Assert.That(town.Houses.Count, Is.EqualTo(1));
            Assert.That(game.Placing);
            yield return PointAtRoom(hall, 17);
            yield return Strike(MouseButton.Left);
            Assert.That(town.Houses.Count, Is.EqualTo(2));
            Assert.That(town.Houses[1].Kind, Is.EqualTo(HouseKind.Farm));

            // Some more, so that there is a village to look at.
            foreach (HouseKind kind in new[] { HouseKind.Home, HouseKind.Woodyard, HouseKind.Mine, HouseKind.Barracks, HouseKind.Store })
            {
                bool set = false;
                for (int far = 17; far < 50 && !set; far += 2)
                for (int k = 0; k < 24 && !set; k++)
                {
                    int x = hall.X + (int)(Math.Cos(k * Math.PI / 12) * far), z = hall.Z + (int)(Math.Sin(k * Math.PI / 12) * far);
                    int turn = Math.Abs(hall.X - x) > Math.Abs(hall.Z - z) ? hall.X > x ? 1 : 3 : hall.Z > z ? 2 : 0;
                    if (World.Towns.Look(x, z, out Cell plot) == Obstacle.None) set = World.Towns.Order(kind, plot, turn) != null;
                }
                Assert.That(set);
                for (int i = 0; i < 4; i++) town.Add((Good)i, 1000f);
                yield return Later(town, () => town.Houses.All(h => h.Level == 1));
            }
            Cell stone = hall + new Cell(-26, 24, -30);
            World.Set(stone, Block.Stone);
            Face(stone.Up, new Vector3(hall.X, hall.Y + 2f, hall.Z));
            yield return Arrive();
            for (int i = 0; i < 900 && !game.SiegeView.Towns.Dressed; i++) yield return null;
            yield return Pass(3f);
            yield return Shot("own_8_village");

            yield return Tap(Key.T);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter);
            yield return Pass0(0.4f);
            yield return Shot("own_9_houses");
            yield return Tap(Key.Enter);
            yield return Pass0(0.4f);
            yield return Shot("own_10_house");
            yield return Tap(Key.Enter);
            Assert.That(town.Houses[0].Ordered == 2 || town.Houses[0].Target == 2);
            yield return Tap(Key.Escape);
            yield return Tap(Key.Escape);
            for (int i = 0; i < 2; i++) yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter);
            yield return Pass0(0.4f);
            int timber = Run.Count(Block.Timber);
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.LeftArrow);
            Assert.That(Run.Count(Block.Timber), Is.EqualTo(timber + 16));
            yield return Tap(Key.RightArrow);
            Assert.That(Run.Count(Block.Timber), Is.EqualTo(timber));
            yield return Shot("own_11_store");
            yield return Tap(Key.Escape);
            for (int i = 0; i < 3; i++) yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter);
            yield return Pass0(0.4f);
            yield return Shot("own_12_work");
            yield return Tap(Key.Enter);
            Assert.That(town.Zeal(HouseKind.Farm), Is.EqualTo(2));
            yield return Tap(Key.Escape);
            yield return Tap(Key.Escape);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }
    }
}
