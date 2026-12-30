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
    /// <summary>Armour: made and put on in the bag, and seen on the person.</summary>
    public sealed partial class PlayTests
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator ArmourIsMadeWornAndSeen()
        {
            yield return Reload();
            yield return Tap(Key.Enter);
            yield return Dressed();
            game.Player.Stand(game.Player.Feet, 40f, 4f);
            Run.Give(Block.Hide, 9);
            foreach (Block raw in new[] { Block.Iron, Block.CopperOre, Block.GoldOre, Block.Crystal }) Run.Give(raw, 9);
            Run.Give(Block.Basalt, 30);
            yield return new WaitForSeconds(0.6f);
            yield return Shot("arm_01_hide_found");

            yield return Tap(Key.Tab);
            yield return new WaitForSeconds(0.4f);
            yield return Shot("arm_02_nothing_worn");
            yield return Click(Hud.Bags.PointOfForge);
            foreach (Mail mail in Enum.GetValues(typeof(Mail)))
            {
                yield return Click(Hud.Bags.PointOf(mail));
                yield return new WaitForSeconds(0.4f);
                if (mail == Mail.Iron || mail == Mail.Basalt) yield return Shot("arm_03_" + mail);
            }
            yield return Click(Hud.Bags.PointOf(Mail.Iron));
            Block helm = Armours.Of(Mail.Iron, Slot.Helm), boots = Armours.Of(Mail.Iron, Slot.Boots);
            yield return Click(Hud.Bags.PointToMake(Slot.Helm));
            yield return Click(Hud.Bags.PointToMake(Slot.Boots));
            Assert.That((Run.Count(helm), Run.Count(boots), Run.Count(Block.Iron), Run.Count(Block.Hide)), Is.EqualTo((1, 1, 4, 7)));

            // The right button puts it on, a click takes it off, and it can be dragged to where it belongs.
            float exposed = Run.Exposed;
            yield return Click(Hud.Bags.PointOf(Run.Bag.Find(helm)), MouseButton.Right);
            Assert.That((Run.Worn(Slot.Helm), Run.Count(helm), Run.Exposed < exposed), Is.EqualTo((helm, 0, true)));
            yield return Click(Hud.Bags.PointOf(Slot.Helm));
            Assert.That((Run.Worn(Slot.Helm), Run.Count(helm)), Is.EqualTo((Block.Air, 1)));
            Vector2 start = Hud.Bags.PointOf(Run.Bag.Find(boots)), end = Hud.Bags.PointOf(Slot.Boots);
            for (int i = 0; i <= 6; i++)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = Vector2.Lerp(start, end, i / 6f) }.WithButton(MouseButton.Left));
                yield return null;
            }
            yield return Shot("arm_04_dragged");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = end });
            yield return null;
            Assert.That(Run.Worn(Slot.Boots), Is.EqualTo(boots));

            foreach (Slot slot in Enum.GetValues(typeof(Slot)))
            {
                Block piece = Armours.Of(Mail.Iron, slot);
                if (Run.Worn(slot) == piece) continue;
                if (Run.Count(piece) == 0) Run.Give(piece, 1);
                yield return Click(Hud.Bags.PointOf(Run.Bag.Find(piece)), MouseButton.Right);
            }
            Assert.That(Run.Suited(Mail.Iron));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = Hud.Bags.PointOf(Slot.Chest) });
            yield return Dressed();
            yield return new WaitForSeconds(0.6f);
            yield return Shot("arm_05_iron_worn");
            // The eye hides it, and it still protects.
            int changes = Run.Changes;
            yield return Click(Hud.Bags.PointOfEye);
            Assert.That((Settings.Now.armour, Run.Suited(Mail.Iron), Run.Changes), Is.EqualTo((false, true, changes)));
            yield return null;
            yield return Dressed();
            yield return new WaitForSeconds(0.4f);
            yield return Shot("arm_06_hidden");
            yield return Click(Hud.Bags.PointOfEye);
            Assert.That(Settings.Now.armour);
            yield return Tap(Key.Tab);

            // Out of the hand it is put on with the right button too.
            foreach (Mail mail in Enum.GetValues(typeof(Mail)))
            {
                foreach (Slot slot in Enum.GetValues(typeof(Slot)))
                {
                    Block piece = Armours.Of(mail, slot);
                    if (Run.Worn(slot) == piece) continue;
                    if (Run.Count(piece) == 0) Run.Give(piece, 1);
                    if (slot == Slot.Boots || slot == Slot.Helm)
                    {
                        Hold(piece);
                        yield return new WaitForSeconds(0.4f);
                        if (mail == Mail.Gold || mail == Mail.Crystal) yield return Shot($"arm_07_{mail}_{slot}_held");
                        yield return Click(new Vector2(Screen.width / 2f, Screen.height / 2f), MouseButton.Right);
                    }
                    else Run.Wear(piece);
                    Assert.That(Run.Worn(slot), Is.EqualTo(piece));
                }
                Assert.That(Run.Suited(mail));
                Hold(Block.Weapon);
                yield return null;
                yield return Dressed();
                yield return new WaitForSeconds(0.6f);
                yield return Shot($"arm_08_{mail}_eyes");
                game.Player.See(Sight3.Front);
                yield return new WaitForSeconds(0.8f);
                yield return Shot($"arm_09_{mail}_front");
                game.Player.See(Sight3.Behind);
                yield return new WaitForSeconds(0.8f);
                yield return Shot($"arm_09_{mail}_behind");
                game.Player.See(Sight3.Eyes);
            }

            // It is still there after the game has been left.
            yield return Tap(Key.Tab);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("arm_10_bag_full");
            yield return Tap(Key.Tab);
        }
    }
}
