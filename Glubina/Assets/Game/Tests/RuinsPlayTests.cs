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
    /// <summary>Buildings and ruins as a player comes upon them.</summary>
    public sealed partial class PlayTests
    {
        bool Stands(Cell c) => World.IsSolid(c.Down) && !World.IsSolid(c) && !World.IsSolid(c.Up) && World.Water(c) == 0 && !Blocks.IsPlant(World.Get(c));

        /// <summary>How far the eye gets from a cell to a point, in parts of the way.</summary>
        float Clear(Cell from, Vector3 to)
        {
            Vector3 eye = new Vector3(from.X + 0.5f, from.Y + Body.EyeHeight, from.Z + 0.5f), way = to - eye;
            float far = way.magnitude;
            for (float at = 0.3f; at < far; at += 0.3f)
            {
                Vector3 p = eye + way * (at / far);
                if (Blocks.IsOpaque(World.Get(new Cell(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z))))) return at / far;
            }
            return 1f;
        }

        /// <summary>Where to stand outside to see most of a building.</summary>
        Cell? Before(Ruin ruin)
        {
            Cell? best = null;
            float most = 0f;
            foreach (int more in new[] { 3, 6, 10 })
            for (int k = 0; k < 24; k++)
            {
                float turn = k * Mathf.PI / 12f;
                int x = ruin.Cell.X + Mathf.RoundToInt(Mathf.Cos(turn) * (ruin.Reach + more)), z = ruin.Cell.Z + Mathf.RoundToInt(Mathf.Sin(turn) * (ruin.Reach + more));
                for (int y = ruin.Cell.Y + 12; y > ruin.Cell.Y - 9; y--)
                {
                    var c = new Cell(x, y, z);
                    if (!Stands(c)) continue;
                    float seen = 0f;
                    for (int up = 0; up < 12; up += 3)
                    for (int aside = -6; aside <= 6; aside += 3)
                        seen += Clear(c, new Vector3(ruin.Cell.X + 0.5f - Mathf.Sin(turn) * aside, ruin.Cell.Y + up, ruin.Cell.Z + 0.5f + Mathf.Cos(turn) * aside)) > 0.55f ? 1f : 0f;
                    // Rather from the front, where the way leads in.
                    var way = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn));
                    Vector2 front = ruin.Turn == 0 ? Vector2.down : ruin.Turn == 1 ? Vector2.right : ruin.Turn == 2 ? Vector2.up : Vector2.left;
                    seen *= 1.6f + Vector2.Dot(way, front);
                    if (seen <= most) continue;
                    most = seen;
                    best = c;
                }
            }
            return best;
        }

        void Face(Cell from, Vector3 to)
        {
            Vector3 way = to - new Vector3(from.X + 0.5f, from.Y + Body.EyeHeight, from.Z + 0.5f);
            Leap(from, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg);
        }

        /// <summary>A place in the building from which a cell can be seen.</summary>
        Cell? Beside(Ruin ruin, Cell what)
        {
            Cell? best = null;
            float most = float.MinValue;
            for (int y = -2; y <= 2; y++)
            for (int z = -6; z <= 6; z++)
            for (int x = -6; x <= 6; x++)
            {
                Cell c = what + new Cell(x, y, z);
                float away = Mathf.Sqrt(x * x + z * z);
                if (away < 2f || !Stands(c) || Clear(c, new Vector3(what.X + 0.5f, what.Y + 0.6f, what.Z + 0.5f)) * away < away - 0.9f) continue;
                float good = -Mathf.Abs(away - 4f) - Mathf.Abs(y);
                if (good <= most) continue;
                most = good;
                best = c;
            }
            return best;
        }

        [UnityTest, Timeout(540000)]
        public IEnumerator BuildingsStandInEveryLand([Values(0, 1, 2)] int part)
        {
            yield return Wide(7);
            var land = new Land(7);
            var missing = new List<RuinKind>();
            foreach (RuinKind kind in System.Enum.GetValues(typeof(RuinKind)).Cast<RuinKind>().Where(k => (int)k % 3 == part))
            {
                Ruin ruin = land.NearestRuin(land.Camp, r => r.Kind == kind, 12);
                if (ruin == null)
                {
                    missing.Add(kind);
                    continue;
                }
                World.Streaming.Need(ruin.Cell, 4);
                if (Before(ruin) is Cell outside)
                {
                    Face(outside, new Vector3(ruin.Cell.X + 0.5f, ruin.Cell.Y + 4f, ruin.Cell.Z + 0.5f));
                    yield return Arrive();
                    yield return Shot("ruin_" + kind);
                }
                Run.Rest(99f, 99f);
                Cell? thing = World.AllSites.Where(s => s.Kind == SiteKind.Altar && Generator.Between(s.Cell, ruin.Cell) < 24f).Select(s => (Cell?)s.Cell).FirstOrDefault();
                for (int y = -8; y < 14 && thing == null; y++)
                for (int z = -13; z <= 13; z++)
                for (int x = -13; x <= 13; x++)
                    if (World.Get(ruin.Cell + new Cell(x, y, z)) == Block.Chest) thing = ruin.Cell + new Cell(x, y, z);
                Assert.That(thing, Is.Not.Null, kind.ToString());
                Assert.That(Beside(ruin, thing.Value) is Cell, $"room before the find in {kind}");
                Face(Beside(ruin, thing.Value).Value, new Vector3(thing.Value.X + 0.5f, thing.Value.Y + 0.7f, thing.Value.Z + 0.5f));
                yield return Arrive();
                float until = Time.time + 1f;
                while (Time.time < until) yield return null;
                yield return Shot($"ruin_{kind}_in");
                Assert.That(game.Siege.RuinsSeen, Is.GreaterThan(0));
                Run.Rest(99f, 99f);
            }
            Assert.That(missing, Has.Count.LessThan(3), string.Join(", ", missing));
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AnAltarGivesItsRelic()
        {
            yield return Wide(7);
            Ruin ruin = World.Land.NearestRuin(World.Land.Camp, r => r.Great, 12);
            World.Streaming.Need(ruin.Cell, 3);
            Site altar = World.AllSites.First(s => s.Kind == SiteKind.Altar && Generator.Between(s.Cell, ruin.Cell) < 24f);
            var middle = new Vector3(altar.Cell.X + 0.5f, altar.Cell.Y + 0.5f, altar.Cell.Z + 0.5f);
            Cell near = new[] { new Cell(2, 0, 0), new Cell(-2, 0, 0), new Cell(0, 0, 2), new Cell(0, 0, -2), new Cell(2, 0, 2), new Cell(-2, 0, 2) }.Select(d => altar.Cell + d).First(Stands);
            Face(near, middle);
            yield return Arrive();
            float until = Time.time + 1f;
            while (Time.time < until) yield return null;
            yield return Shot("altar_near");
            yield return Tap(Key.E);
            Assert.That(Time.timeScale, Is.EqualTo(0f), "the altar asks first");
            yield return Shot("altar_offer");
            yield return Tap(Key.Digit1);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(altar.State, Is.EqualTo(SiteState.Fighting));
            until = Time.time + 1f;
            while (Time.time < until) yield return null;
            yield return Shot("altar_guards");
            for (int i = 0; i < 4000 && altar.State != SiteState.Done; i++)
            {
                Run.Rest(99f, 99f);
                foreach (Enemy enemy in game.Siege.Enemies.ToList()) game.Siege.Harm(enemy, 60f, Way.Powder);
                if (i % 20 == 19) yield return null;
            }
            Assert.That(altar.State, Is.EqualTo(SiteState.Done));
            Assert.That(Run.Has(ruin.Relic.Value));
            yield return null;
            yield return Shot("altar_relic");
            yield return Tap(Key.Tab);
            yield return Shot("altar_bag");
            RectTransform build = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Where(t => t.name == "Tab").OrderBy(t => t.position.x).ElementAt(2);
            yield return Click(RectTransformUtility.WorldToScreenPoint(null, build.TransformPoint(build.rect.center)));
            yield return Shot("altar_build");
            yield return Tap(Key.Tab);
        }
    }
}
