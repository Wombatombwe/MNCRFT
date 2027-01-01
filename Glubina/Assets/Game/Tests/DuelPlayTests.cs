using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    public sealed partial class PlayTests
    {
        readonly List<string> faults = new List<string>();
        void Check(bool good, string what) { TestContext.WriteLine($"DUEL {(good ? "ok" : "FAULT")}: {what}"); if (!good) faults.Add(what); }

        void Alone(Enemy one, Cell far) { foreach (Enemy e in game.Siege.Enemies) if (e != one) e.Body.MoveTo(far); }

        void Ahead(Enemy one, Cell stand, int z) => one.Body.MoveTo(stand + new Cell(0, 0, z));

        [UnityTest, Timeout(600000)]
        public IEnumerator TheDuelIsFought()
        {
            faults.Clear();
            yield return Tap(Key.Enter);
            Cell stand = Yard(24, 24) + new Cell(10, 0, 10), far = stand + new Cell(-12, 0, -12);
            game.Player.Stand(stand, 0f, 8f);
            Siege siege = game.Siege;
            yield return new WaitForSeconds(1f);
            Time.captureDeltaTime = 1f / 30f;
            yield return Tap(Key.Digit1);
            Check(Run.Arm?.Group == ArmGroup.Melee, $"a melee weapon in hand: {Run.Arm?.Kind}");

            // Rolls: with each way, from outside, one picture in the middle.
            foreach (Sight3 sight in new[] { Sight3.Eyes, Sight3.Behind })
                foreach (Key way in new[] { Key.W, Key.D, Key.None })
                {
                    game.Player.Stand(stand, 0f, 8f);
                    game.Player.See(sight);
                    for (int i = 0; i < 75; i++) yield return null;
                    float x = game.Player.Body.X, z = game.Player.Body.Z, had = siege.Stamina;
                    KeyboardState with = way == Key.None ? new KeyboardState(Key.LeftCtrl) : new KeyboardState(way, Key.LeftCtrl);
                    InputSystem.QueueStateEvent(keys, with);
                    yield return null;
                    yield return null;
                    bool rolled = siege.Rolling;
                    InputSystem.QueueStateEvent(keys, new KeyboardState());
                    for (int i = 0; i < 4; i++) yield return null;
                    yield return Shot($"d1_roll_{sight}_{way}_a");
                    for (int i = 0; i < 4; i++) yield return null;
                    yield return Shot($"d1_roll_{sight}_{way}_b");
                    while (siege.Rolling) yield return null;
                    yield return Shot($"d1_roll_{sight}_{way}_c");
                    for (int i = 0; i < 20; i++) yield return null;
                    float went = new Vector2(game.Player.Body.X - x, game.Player.Body.Z - z).magnitude;
                    Check(Mathf.Abs(went - Duels.RollLength) < 0.35f, $"a roll is {Duels.RollLength} long: {went:0.00}");
                    Vector2 wanted = way == Key.W ? Vector2.up : way == Key.D ? Vector2.right : Vector2.down;
                    Check(Vector2.Angle(wanted, new Vector2(game.Player.Body.X - x, game.Player.Body.Z - z)) < 10f, $"a roll with {way} goes the right way");
                    Check(rolled, $"roll {sight} {way}: went {game.Player.Body.X - x:0.0}, {game.Player.Body.Z - z:0.0}; stamina {had:0} to {siege.Stamina:0}");
                }

            // The weapon held across the body, from the eyes and from the front.
            foreach (Sight3 sight in new[] { Sight3.Eyes, Sight3.Front })
            {
                game.Player.Stand(stand, 0f, 8f);
                game.Player.See(sight);
                yield return Shot($"d5_rest_{sight}");
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
                for (int i = 0; i < 12; i++) yield return null;
                Check(siege.Guarding, $"guards, seen from {sight}");
                yield return Shot($"d5_guard_{sight}");
                InputSystem.QueueStateEvent(mouse, new MouseState());
                for (int i = 0; i < 12; i++) yield return null;
            }

            // Enemies: on to the wave with brutes.
            for (int wave = 0; wave < 3; wave++)
            {
                siege.Begin();
                for (int i = 0; i < 6000 && siege.Attacked && !(wave == 2 && siege.Enemies.Any(e => e.Kind == EnemyKind.Brute) && siege.Enemies.Any(e => e.Kind == EnemyKind.Crawler)); i++)
                {
                    siege.Tick(1f / 30f, game.Player.Body);
                    Run.Rest(100f, 0f);
                    if (wave == 2 || siege.Enemies.Count == 0) continue;
                    Enemy e = siege.Enemies[0];
                    siege.Strike(e.Body.X, e.MiddleY + 1f, e.Body.Z, 0f, -1f, 0f);
                }
            }
            foreach (EnemyKind kind in new[] { EnemyKind.Crawler, EnemyKind.Brute })
            {
                Enemy foe = siege.Enemies.FirstOrDefault(e => e.Kind == kind);
                Check(foe != null, $"{kind} came");
                if (foe == null) continue;
                game.Player.See(Sight3.Behind);
                foreach (string answer in new[] { "nothing", "guard", "parry", "roll" })
                {
                    if (foe.Health <= 0f) break;
                    game.Player.Stand(stand, 0f, 8f);
                    Ahead(foe, stand, 2);
                    Alone(foe, far);
                    InputSystem.QueueStateEvent(keys, new KeyboardState());
                    InputSystem.QueueStateEvent(mouse, new MouseState());
                    // Strength comes back first.
                    for (int i = 0; i < 180 && (siege.Stamina < 99f || siege.Reeling > 0f || siege.Rolling); i++)
                    {
                        Alone(foe, far); Ahead(foe, stand, 8);
                        Run.Rest(100f, 0f);
                        yield return null;
                    }
                    Ahead(foe, stand, 2);
                    foe.Rest = 0f;
                    Run.Rest(100f, 0f);
                    if (answer == "guard") InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
                    bool wound = false, drawn = false, fell = false, acted = false, guarded = false, open = false, unhurt = false;
                    float health = Run.Health, stamina = siege.Stamina, least = Run.Health;
                    for (int i = 0; i < 240 && !fell; i++)
                    {
                        Alone(foe, far);
                        float before = foe.Windup;
                        game.Player.Look(0f, 8f);
                        yield return null;
                        guarded |= siege.Guarding;
                        unhurt |= siege.Untouchable;
                        if (foe.Windup > 0f && !drawn && (!wound || foe.Windup < 0.15f)) { if (wound || Duels.Wind(kind) < 0.15f) { drawn = true; yield return Shot($"d2_{kind}_{answer}_wind"); } }
                        wound |= foe.Windup > 0f;
                        if (!acted && wound && foe.Windup > 0f && foe.Windup < 0.14f)
                        {
                            acted = true;
                            if (answer == "parry") InputSystem.QueueStateEvent(keys, new KeyboardState(Key.R));
                            if (answer == "roll") InputSystem.QueueStateEvent(keys, new KeyboardState(Key.D, Key.LeftCtrl));
                        }
                        open |= foe.Open;
                        least = Mathf.Min(least, Run.Health);
                        fell = before > 0f && foe.Windup <= 0f;
                    }
                    yield return null;
                    open |= foe.Open;
                    yield return Shot($"d2_{kind}_{answer}_after");
                    least = Mathf.Min(least, Run.Health);
                    float lost = health - least;
                    string told = $"{kind}, {answer}: drew back {wound}, blow fell {fell}, lost {lost:0.0} health, stamina {stamina:0} to {siege.Stamina:0}, guarded {guarded}, open {open}, reeling {siege.Reeling:0.0}";
                    Check(fell && (answer == "nothing" ? lost > 0f : answer == "guard" ? guarded : answer == "parry" ? open && lost <= 0f : lost <= 0f), told);
                }
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                InputSystem.QueueStateEvent(mouse, new MouseState());
                // Keeping in view: the foe goes aside and the eyes after it.
                foreach (Sight3 sight in new[] { Sight3.Eyes, Sight3.Behind })
                {
                    game.Player.Stand(stand, 0f, 8f);
                    game.Player.See(sight);
                    Ahead(foe, stand, 6);
                    for (int i = 0; i < 4; i++) { Alone(foe, far); Ahead(foe, stand, 6); yield return null; }
                    InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Middle));
                    yield return null;
                    InputSystem.QueueStateEvent(mouse, new MouseState());
                    yield return null;
                    bool kept = siege.Locked == foe;
                    for (int i = 0; i < 25; i++) { Alone(foe, far); foe.Body.MoveTo(stand + new Cell(5, 0, 2)); Run.Rest(100f, 0f); yield return null; }
                    yield return Shot($"d3_{kind}_lock_{sight}");
                    // From where the camera stands: in a fight it looks across from one side.
                    Vector3 mine = Vector3.ProjectOnPlane(Camera.main.transform.position, Vector3.up);
                    float off = Vector3.Angle(Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up), new Vector3(foe.Body.X, 0f, foe.Body.Z) - mine);
                    Check(kept && siege.Locked == foe && off < 12f, $"{kind} kept in view from {sight}: {kept}, {off:0} degrees off");
                    InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Middle));
                    yield return null;
                    InputSystem.QueueStateEvent(mouse, new MouseState());
                    yield return null;
                    Check(siege.Locked == null, "let go again");
                }
            }

            // Breaking the guard of somebody who is out of breath.
            Enemy brute = siege.Enemies.FirstOrDefault(e => e.Kind == EnemyKind.Brute && e.Health > 0f);
            if (brute != null)
            {
                game.Player.See(Sight3.Behind);
                game.Player.Stand(stand, 0f, 8f);
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
                bool broken = false;
                for (int i = 0; i < 1500 && !broken; i++)
                {
                    Alone(brute, far);
                    Run.Rest(100f, 0f);
                    if (i % 30 == 0) { game.Player.Stand(stand, 0f, 8f); if (brute.Windup <= 0f) Ahead(brute, stand, 2); }
                    yield return null;
                    broken = siege.Reeling > 0f;
                }
                yield return null;
                yield return Shot("d4_guard_broken");
                Check(broken, "a brute breaks the guard");
                InputSystem.QueueStateEvent(mouse, new MouseState());
            }

            // A block in the hand is still placed with the right button.
            foreach (Enemy e in siege.Enemies) e.Body.MoveTo(far);
            Run.Give(Block.Planks, 5);
            Hold(Block.Planks);
            game.Player.See(Sight3.Eyes);
            game.Player.Stand(stand, 0f, 45f);
            for (int i = 0; i < 40; i++) { foreach (Enemy e in siege.Enemies) e.Body.MoveTo(far); Run.Rest(100f, 0f); yield return null; }
            int count = Run.Count(Block.Planks);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
            Check(Run.Count(Block.Planks) < count && !siege.Guarding, $"planks placed: {count} to {Run.Count(Block.Planks)}");
            Time.captureDeltaTime = 0f;
            Assert.That(faults, Is.Empty, string.Join("\n", faults));
        }
    }
}
