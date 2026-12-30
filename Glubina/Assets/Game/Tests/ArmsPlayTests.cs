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
    /// <summary>Tools and weapons: made in the bag, held in the hands, and moving each in its own way.</summary>
    public sealed partial class PlayTests
    {
        IEnumerator Armoury()
        {
            yield return Reload();
            yield return Tap(Key.Enter);
            yield return Dressed();
            game.Player.Stand(game.Player.Feet, 40f, 4f);
        }

        /// <summary>Waits until a movement has come so far.</summary>
        IEnumerator Until(float beat, int frames = 240)
        {
            for (int i = 0; i < frames && !(game.Player.Wielding.Beat >= beat); i++) yield return null;
        }

        static readonly Ore[] Made = { Ore.Iron, Ore.Copper, Ore.Gold, Ore.Crystal, Ore.Basalt, Ore.Stone };

        static Ore OreFor(ArmKind kind)
        {
            for (int i = (int)kind; ; i++)
                if (Arms.Fits(kind, Made[i % Made.Length])) return Made[i % Made.Length];
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator EveryArmHasItsOwnMovement([Values(0, 1, 2)] int part)
        {
            const float Quickly = 1f / 12f, Smoothly = 1f / 60f;
            yield return Armoury();
            for (int k = part * 13; k < Mathf.Min(Arms.Kinds, part * 13 + 13); k++)
            {
                var kind = (ArmKind)k;
                Block item = Arms.Of(kind, OreFor(kind));
                Run.Give(item, 1);
                Run.Rest(0f, 999f);
                Hold(item);
                foreach (Sight3 sight in new[] { Sight3.Eyes, Sight3.Front })
                {
                    game.Player.See(sight);
                    if (sight != Sight3.Eyes) game.Player.Look(40f, 4f);
                    Time.captureDeltaTime = Quickly;
                    for (int i = 0; i < 9; i++) yield return null;
                    Time.captureDeltaTime = Smoothly;
                    Assert.That(game.Player.Wielding.Arm?.Kind, Is.EqualTo(kind));
                    yield return Shot($"w{k:00}_{sight}_a");
                    bool tool = Arms.IsTool(item);
                    Cell ahead = game.Player.Feet + new Cell(1, 0, 2);
                    if (tool)
                    {
                        // Tools move when they dig: a wall right ahead.
                        for (int y = 0; y < 3; y++)
                            for (int x = -1; x < 2; x++) World.Set(ahead + new Cell(x, y, 0), kind == ArmKind.Spade ? Block.Dirt : kind == ArmKind.Hatchet ? Block.Planks : Block.Stone);
                        yield return null;
                    }
                    InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                    if (game.Player.Wielding.Motion.Steady) for (int i = 0; i < 30; i++) yield return null;
                    else yield return Until(0.6f);
                    yield return Shot($"w{k:00}_{sight}_b");
                    if (!game.Player.Wielding.Motion.Steady) yield return Until(1.02f);
                    yield return Shot($"w{k:00}_{sight}_c");
                    InputSystem.QueueStateEvent(mouse, new MouseState());
                    if (Arms.GroupOf(kind) == ArmGroup.Shot && !game.Player.Wielding.Motion.Steady)
                    {
                        yield return Until(1.5f);
                        yield return Shot($"w{k:00}_{sight}_d");
                    }
                    if (tool)
                        for (int y = 0; y < 3; y++)
                            for (int x = -1; x < 2; x++) World.Set(ahead + new Cell(x, y, 0), Block.Air);
                    Time.captureDeltaTime = Quickly;
                    for (int i = 0; i < 60 && (game.Player.Wielding.Busy || game.Siege.WeaponRest > 0f); i++) yield return null;
                }
            }
            Time.captureDeltaTime = 0f;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ArmsAreMadeInTheBag()
        {
            yield return Armoury();
            foreach (Block raw in new[] { Block.Iron, Block.CopperOre, Block.GoldOre, Block.Crystal, Block.Stone, Block.Basalt, Block.Timber, Block.Planks, Block.Hide, Block.Coal }) Run.Give(raw, 60);
            yield return Tap(Key.Tab);
            yield return new WaitForSeconds(0.4f);
            foreach (ArmGroup group in Enum.GetValues(typeof(ArmGroup)))
            {
                yield return Click(Hud.Bags.PointOf(group));
                foreach (Ore ore in new[] { Ore.Stone, Ore.Crystal, Ore.Iron })
                {
                    yield return Click(Hud.Bags.PointOf(ore));
                    for (int i = 0; i < 400 && Pieces.Now.Busy; i++) yield return null;
                    yield return new WaitForSeconds(0.3f);
                    yield return Shot($"arms_{group}_{ore}");
                }
                ArmKind kind = group == ArmGroup.Tool ? ArmKind.Hatchet : group == ArmGroup.Melee ? ArmKind.Halberd : ArmKind.Musket;
                Block item = Arms.Of(kind, Ore.Iron);
                int iron = Run.Count(Block.Iron);
                yield return Click(Hud.Bags.PointOf(kind));
                Assert.That((Run.Count(item), Run.Count(Block.Iron) < iron), Is.EqualTo((1, true)), kind.ToString());
            }
            InputSystem.QueueStateEvent(mouse, new MouseState { position = Hud.Bags.PointOf(Run.Bag.Find(Arms.Of(ArmKind.Halberd, Ore.Iron))) });
            yield return new WaitForSeconds(0.5f);
            yield return Shot("arms_tip");
        }
    }
}
