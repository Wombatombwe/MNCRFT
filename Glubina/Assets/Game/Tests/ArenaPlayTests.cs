using System.Collections;
using System.Collections.Generic;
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
    public sealed partial class PlayTests
    {
        /// <summary>The lowest corner of the skeleton as it is drawn, without its sword.</summary>
        static float Lowest(Transform skeleton)
        {
            var skin = skeleton.GetComponentInChildren<SkinnedMeshRenderer>();
            var baked = new Mesh();
            skin.BakeMesh(baked, true);
            float low = baked.vertices.Min(v => skin.transform.TransformPoint(v).y);
            UnityEngine.Object.Destroy(baked);
            return low;
        }

        static Transform Skeleton() => Shown(EnemyKind.Skeleton);
        static Transform Shown(EnemyKind kind) => UnityEngine.Object.FindObjectsByType<Warrior>(FindObjectsSortMode.None).FirstOrDefault(w => w.name == kind.ToString())?.transform;

        IEnumerator NewScene(Key key)
        {
            SceneManager.sceneLoaded += Seed;
            yield return Tap(key);
            yield return null;
            yield return null;
            SceneManager.sceneLoaded -= Seed;
        }

        /// <summary>A beast on bones: how it stands, goes, bites, reels and falls, and whether its feet stay on the ground and its fangs arrive.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator BeastsBite([Values(EnemyKind.Wolf, EnemyKind.Crawler)] EnemyKind kind)
        {
            faults.Clear();
            yield return Tap(Key.Enter);
            yield return new WaitForSeconds(1f);
            yield return Tap(Key.Escape);
            yield return NewScene(Key.B);
            yield return new WaitForSecondsRealtime(1f);
            yield return Shot("b0_choice");
            yield return Tap(kind == EnemyKind.Wolf ? Key.Digit4 : Key.Digit5);
            Siege siege = game.Siege;
            Check(siege.Enemies.Count == 1 && siege.Enemies[0].Kind == kind, kind + " stands there");
            Time.captureDeltaTime = 1f / 30f;
            string name = "b_" + kind;
            yield return null;
            yield return null;
            Transform figure = Shown(kind);
            Check(figure, "it is drawn");
            float ground = game.Player.Body.Y, worst = 0f, near = float.MaxValue;
            int shots = 0, flashes = 0;
            bool flashed = false, bitten = false;
            for (int i = 0; i < 900 && !(bitten && shots > 5); i++)
            {
                Run.Rest(100f, 0f);
                Enemy foe = siege.Enemies[0];
                LookAt(foe);
                float before = foe.Windup;
                yield return null;
                worst = Mathf.Max(worst, Mathf.Abs(Lowest(figure) - ground));
                if (foe.Flashes && !flashed) flashes++;
                flashed = foe.Flashes;
                if (before > 0f && foe.Windup <= 0f && foe.Reel <= 0f)
                {
                    bitten = true;
                    Vector3 to = figure.GetComponent<Warrior>().BladeTip - new Vector3(game.Player.Body.X, game.Player.Body.Y + 0.8f, game.Player.Body.Z);
                    to.y = 0f;
                    near = Mathf.Min(near, to.magnitude);
                    yield return Shot(name + "_bites");
                }
                else if (i % 25 == 10 && shots < 6) yield return Shot($"{name}_{shots++}{(foe.Windup > 0f ? "_wind" : "")}");
            }
            Check(bitten && flashes > 0, $"it bites, and flashes before it: {flashes}");
            Check(near < 1.1f, $"its fangs come close to the player: {near:0.00} m");
            Check(worst < 0.35f, $"it keeps to the ground: {worst:0.00} m off at the worst");

            bool open = false;
            for (int i = 0; i < 1500 && !open; i++)
            {
                Run.Rest(100f, 0f);
                Enemy foe = siege.Enemies[0];
                LookAt(foe);
                InputSystem.QueueStateEvent(keys, foe.Windup > 0f && foe.Windup < 0.14f ? new KeyboardState(Key.R) : new KeyboardState());
                yield return null;
                open = foe.Open;
            }
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            Check(open, "a parry opens it");
            for (int i = 0; i < 15; i++) yield return null;
            yield return Shot(name + "_stagger");

            siege.Enemies[0].Health = 0f;
            for (int i = 0; i < 45; i++) yield return null;
            figure = Shown(kind);
            Check(figure && Mathf.Abs(Lowest(figure) - ground) < 0.12f, figure ? $"it lies on the ground: {Lowest(figure) - ground:0.00}" : "it lies there");
            yield return Shot(name + "_dead");
            Assert.That(faults, Is.Empty);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheArenaIsFoughtIn()
        {
            faults.Clear();
            yield return Tap(Key.Enter);
            yield return new WaitForSeconds(1f);
            Run.Give(Block.Crystal, 7);
            int had = Run.Count(Block.Crystal);
            yield return Tap(Key.Escape);
            yield return Shot("a0_pause");
            yield return NewScene(Key.B);
            Check(game.InArena, "the arena is entered from the pause screen");
            yield return Shot("a1_choice");
            yield return new WaitForSecondsRealtime(1f);
            yield return Tap(Key.Enter);
            Siege siege = game.Siege;
            Check(siege.Enemies.Count == 1 && siege.Enemies[0].Kind == EnemyKind.Skeleton, "a skeleton stands there");
            Time.captureDeltaTime = 1f / 30f;
            game.Player.See(Sight3.Behind);
            yield return Shot("a2_start");

            // All blows: how they look before, in and after the moment, whether the feet stay on the ground and the blade arrives.
            var seen = new HashSet<int>();
            Transform figure = Skeleton();
            float ground = game.Player.Body.Y, worst = 0f;
            Check(figure, "the skeleton is drawn");
            for (int i = 0; i < 3000 && seen.Count < 3; i++)
            {
                Run.Rest(100f, 0f);
                Enemy foe = siege.Enemies[0];
                game.Player.Look(Mathf.Atan2(foe.Body.X - game.Player.Body.X, foe.Body.Z - game.Player.Body.Z) * Mathf.Rad2Deg, 6f);
                yield return null;
                worst = Mathf.Max(worst, Mathf.Abs(Lowest(figure) - ground));
                int stroke = foe.Stroke;
                if (stroke == 0 || !seen.Add(stroke)) continue;
                Stroke all = Stroke.Of(stroke);
                foreach (float at in new[] { all.Wind * 0.6f, all.Wind - 0.15f, all.Wind, all.Wind + 0.12f, all.Wind + all.Recover * 0.5f })
                {
                    while (foe.Stroke == stroke && foe.StrokeTime < at) yield return null;
                    if (foe.Stroke != stroke) break;
                    yield return Shot($"a3_stroke{stroke}_{at:0.00}");
                }
            }
            Check(seen.Count == 3, $"all three blows were seen: {string.Join(", ", seen)}");
            Check(worst < 0.12f, $"its feet are on the ground: {worst:0.00} m off at the worst");

            // A parry, and how he reels after it.
            bool open = false;
            for (int i = 0; i < 2000 && !open; i++)
            {
                Run.Rest(100f, 0f);
                Enemy foe = siege.Enemies[0];
                game.Player.Look(Mathf.Atan2(foe.Body.X - game.Player.Body.X, foe.Body.Z - game.Player.Body.Z) * Mathf.Rad2Deg, 6f);
                bool now = foe.Windup > 0f && foe.Windup < 0.14f;
                InputSystem.QueueStateEvent(keys, now ? new KeyboardState(Key.R) : new KeyboardState());
                yield return null;
                open = foe.Open;
            }
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            Check(open, "a parry opens him");
            foreach (string when in new[] { "a", "b", "c" })
            {
                yield return Shot("a4_stagger_" + when);
                for (int i = 0; i < 10; i++) yield return null;
            }

            // His end, and the next fight without a key.
            siege.Enemies[0].Health = 0f;
            for (int i = 0; i < 45; i++) yield return null;
            figure = Skeleton();
            Check(figure && Mathf.Abs(Lowest(figure) - ground) < 0.12f, figure ? $"he lies on the ground: {Lowest(figure) - ground:0.00}" : "he lies there");
            yield return Shot("a5_dead");
            for (int i = 0; i < 90 && siege.Enemies.Count == 0; i++) yield return null;
            Check(siege.Enemies.Count == 1 && game.Score.won == 1, "after a victory the next fight begins by itself");
            Run.Damage(1000f);
            yield return null;
            Check(Run.State == RunState.Lost, "the player dies");
            for (int i = 0; i < 60 && Run.State != RunState.Playing; i++) yield return null;
            Check(Run.State == RunState.Playing && Run.Health >= Run.HealthLimit && game.Score.died == 1, "after death too, with full health");

            // And home again.
            yield return Tap(Key.Escape);
            yield return Shot("a6_pause");
            yield return NewScene(Key.Q);
            Check(!game.InArena && Run.Count(Block.Crystal) == had, $"the world at home is as it was: {Run.Count(Block.Crystal)} of {had} crystals");
            yield return Shot("a7_home");
            Assert.That(faults, Is.Empty);
        }
    }
}
