using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    /// <summary>Towns of the five peoples as a player comes upon them.</summary>
    public sealed partial class PlayTests
    {
        /// <summary>The nearest town of a people with enough houses.</summary>
        Town Find(Race race, int houses)
        {
            Land land = World.Land;
            Town best = null;
            float least = float.MaxValue;
            for (int z = -10; z <= 10; z++)
            for (int x = -10; x <= 10; x++)
            {
                TownSite site = land.SiteIn(x, z);
                Town town = site == null ? null : land.TownIn(site);
                if (town == null || town.Race != race || town.State != TownState.Living || town.Houses.Count < houses) continue;
                float far = Generator.Between(site.Cell, land.Camp);
                if (far < least) (least, best) = (far, town);
            }
            return best;
        }

        IEnumerator Pass(float seconds)
        {
            for (float until = Time.time + seconds; Time.time < until;) yield return null;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TownsStandAndTheirPeopleWork([Values] Race race)
        {
            yield return Wide(7);
            Town town = Find(race, 10);
            Assert.That(town, Is.Not.Null);
            Cell middle = town.Site.Cell;
            World.Streaming.Need(middle, 5);
            // From above, on a stone in the air.
            Cell stone = middle + new Cell(-30, 26, -34);
            World.Set(stone, Block.Stone);
            Face(stone.Up, new Vector3(middle.X, middle.Y + 2f, middle.Z));
            yield return Arrive();
            for (int i = 0; i < 900 && (World.Towns.Folk.Count == 0 || !game.SiegeView.Towns.Dressed); i++) yield return null;
            Assert.That(game.SiegeView.Towns.Dressed);
            yield return Pass(4f);
            yield return Shot("town_" + race);
            Assert.That(World.Towns.All, Has.Member(town));

            Cell gate = town.Site.Gate(TownSite.Middle);
            House hall = town.Houses[0];
            Cell plot = town.Site.Plot(hall.Slot);
            Cell off = new Cell(Math.Sign(gate.X - plot.X) * 6, 0, Math.Sign(gate.Z - plot.Z) * 6);
            Cell street = gate + off;
            for (int y = 4; y > -6 && !Stands(street + new Cell(0, y, 0)); y--)
                if (Stands(street + new Cell(0, y - 1, 0))) { street += new Cell(0, y - 1, 0); break; }
            Face(street, new Vector3(plot.X + 0.5f, plot.Y + 4.5f, plot.Z + 0.5f));
            yield return Arrive();
            yield return Pass(1f);
            yield return Shot($"town_{race}_street");
            Assert.That(town.Met);

            Dweller one2 = null;
            for (int i = 0; i < 2; i++)
            {
                Dweller one = null;
                for (int k = 0; k < 3000 && one == null; k++)
                {
                    one = World.Towns.Folk.FirstOrDefault(d => !d.Indoors && (i == 0 ? d.Working && d.Speed == 0f && Beside(d) != null : Beside(d) != null));
                    yield return null;
                }
                Assert.That(one, Is.Not.Null, "somebody is about");
                Face(Beside(one).Value, new Vector3(one.X, one.Y + 1.1f, one.Z));
                yield return Arrive();
                if (i == 1)
                {
                    one2 = one;
                    World.Towns.Greet(one, game.Player.Body);
                    Face(game.Player.Feet, new Vector3(one.X, one.Y + 1.1f, one.Z));
                }
                yield return Pass(0.7f);
                yield return Shot($"town_{race}_{i}");
            }
            if (Time.timeScale > 0f && World.Towns.Ahead(game.Player.Body.X, game.Player.Body.Y + Body.EyeHeight, game.Player.Body.Z, Gaze.x, Gaze.y, Gaze.z) != null)
            {
                Run.Give(Block.Timber, 40);
                yield return Tap(Key.E);
                Assert.That(Time.timeScale, Is.EqualTo(0f), "they talk");
                yield return Shot($"town_{race}_talk");
                float before = town.Goodwill;
                yield return Pass0(1f);
                yield return Tap(Key.Digit2);
                Assert.That(town.Goodwill, Is.GreaterThan(before));
                yield return Pass0(1f);
                Assert.That(World.Towns.HasGift(town), Is.False);
                yield return Tap(Key.Digit2);
                yield return Pass0(1f);
                yield return Tap(Key.Escape);
                Assert.That(Time.timeScale, Is.EqualTo(1f));
                for (int i = 0; i < 6 && !World.Towns.HasGift(town); i++) World.Towns.Give(town, Run, Good.Wood);
                while (!World.Towns.HasGift(town))
                {
                    Run.Give(Block.Timber, 16);
                    World.Towns.Give(town, Run, Good.Wood);
                }
                World.Towns.Greet(one2, game.Player.Body);
                yield return null;
                yield return Tap(Key.E);
                Assert.That(Time.timeScale, Is.EqualTo(0f));
                yield return Shot($"town_{race}_gift");
                yield return Pass0(1f);
                yield return Tap(Key.Digit1);
                Assert.That(World.Towns.HasGift(town), Is.False);
                yield return Pass0(1f);
                yield return Tap(Key.Escape);
                Assert.That(Time.timeScale, Is.EqualTo(1f));
            }
            else Assert.Fail("nobody to talk to");
        }

        IEnumerator Pass0(float seconds) { yield return new WaitForSecondsRealtime(seconds); }

        Vector3 Gaze => Quaternion.Euler(game.Player.Pitch, game.Player.Yaw, 0f) * Vector3.forward;

        /// <summary>A place two steps from somebody, or null.</summary>
        Cell? Beside(Dweller one)
        {
            var at = new Cell(Mathf.FloorToInt(one.X), Mathf.FloorToInt(one.Y + 0.1f), Mathf.FloorToInt(one.Z));
            Cell? best = null;
            float most = 0f;
            for (int z = -2; z <= 2; z++)
            for (int x = -2; x <= 2; x++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != 2) continue;
                Cell c = at + new Cell(x, 0, z);
                if (!Stands(c) || Clear(c, new Vector3(one.X, one.Y + 1.1f, one.Z)) < 0.9f) continue;
                float front = 1.5f + (x * one.FaceX + z * one.FaceZ) / 2f;
                if (front > most) (most, best) = (front, c);
            }
            return best;
        }
    }
}
