using System;
using System.Collections;
using System.IO;
using System.Linq;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    /// <summary>The player's own person: the editor, the hands and the look from outside.</summary>
    public sealed partial class PlayTests
    {
        Dresser Dresser => game.Dresser;

        IEnumerator Drawn()
        {
            float end = Time.realtimeSinceStartup + 40f;
            yield return null;
            while (!Dresser.Ready && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(Dresser.Ready, "The pictures of the editor never came.");
        }

        IEnumerator Dressed()
        {
            float end = Time.realtimeSinceStartup + 20f;
            while (!game.Player.Person.Dressed && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(game.Player.Person.Dressed, "Nobody has sewn a suit.");
        }

        IEnumerator OpenEditor()
        {
            dressing = true;
            yield return Reload();
            yield return Tap(Key.Enter);
            Assert.That(Dresser.IsOpen, "A new run begins with the editor.");
            yield return Drawn();
        }

        [UnityTest]
        public IEnumerator TheEditorOffersEverything()
        {
            yield return OpenEditor();
            int n = 0;
            for (int page = 0; page < PersonaWords.Pages.Length; page++)
                for (int topic = 0; topic < PersonaWords.Pages[page].topics.Length; topic++)
                {
                    Dresser.Open(page, topic);
                    yield return Drawn();
                    foreach (Trait trait in PersonaWords.Pages[page].topics[topic].Traits)
                    {
                        TraitInfo info = Traits.Info(trait);
                        if (info.Kind == TraitKind.Choice) Assert.That(PersonaWords.Options(trait).Count, Is.EqualTo(info.Limit), "names of " + trait);
                    }
                    yield return Shot($"ed_{++n:00}_{PersonaWords.Pages[page].topics[topic].Traits[0]}");
                }
            var offered = PersonaWords.Pages.SelectMany(p => p.topics).SelectMany(t => t.Traits).Distinct().Count();
            Assert.That(offered, Is.EqualTo(Traits.Count), "Every trait can be changed somewhere.");
            Dresser.Open(6, 0);
            yield return Drawn();
            yield return Shot("ed_90_ready");
            Dresser.Open(7, 0);
            yield return Drawn();
            yield return Shot("ed_91_hangers");
        }

        [UnityTest]
        public IEnumerator APersonIsMadeWithMouseAndKeys()
        {
            yield return OpenEditor();
            Persona before = Dresser.Looks.Copy();
            Assert.That(before.SameLooks(ReadyLooks.Of(Hero.Warrior)), "The hero's own looks come first.");

            yield return Click(Dresser.PointOf("Снаряжение"));
            Assert.That(Dresser.Page, Is.EqualTo((int)TraitPage.Gear));
            yield return Click(Dresser.PointOf("Корона"));
            Assert.That(Dresser.Looks[Trait.Hat], Is.EqualTo(7));
            yield return Tap(Key.Z);
            Assert.That(Dresser.Looks.SameLooks(before), "One step back.");
            yield return Tap(Key.X);
            Assert.That(Dresser.Looks[Trait.Hat], Is.EqualTo(7), "And forward again.");
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.RightArrow);
            Assert.That(Dresser.Looks[Trait.Glasses], Is.Not.EqualTo(before[Trait.Glasses]));

            yield return Tap(Key.Digit7);
            yield return Click(Dresser.PointOf("Случайный образ"));
            Assert.That(Dresser.Looks.SameLooks(before), Is.False);
            yield return Drawn();
            yield return Shot("ed_95_random");

            // Put away, changed, and put on again.
            Persona random = Dresser.Looks.Copy();
            yield return Tap(Key.Digit8);
            Dresser.Looks.Name = "Лампа";
            yield return Click(Dresser.PointOf("Скопировать код"));
            Assert.That(Persona.FromCode(GUIUtility.systemCopyBuffer).SameLooks(random));
            yield return Click(Dresser.PointOf("Имя: щёлкни и пиши"));
            foreach (char letter in " Рой")
            {
                InputSystem.QueueTextEvent(keys, letter);
                yield return null;
            }
            yield return Tap(Key.Enter);
            Assert.That(Dresser.IsOpen, "The first Enter ends the name only.");
            Assert.That(Dresser.Looks.Name, Does.EndWith("Рой"));
            yield return Tap(Key.Enter);
            Assert.That(Dresser.IsOpen, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "The run goes on.");
            Assert.That(Run.Looks.SameLooks(random));
            yield return Dressed();
            Assert.That(game.Player.Person.Body.Looks.SameLooks(random));

            // From the pause, and nothing changes when it is left.
            yield return Tap(Key.Escape);
            yield return Shot("ed_96_pause");
            yield return Tap(Key.C);
            Assert.That(Dresser.IsOpen);
            yield return Tap(Key.R);
            yield return Tap(Key.Escape);
            Assert.That(Dresser.IsOpen, Is.False);
            Assert.That(Run.Looks.SameLooks(random));
            yield return Tap(Key.Enter);

            // From the bag.
            yield return Tap(Key.Tab);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("ed_97_bag");
            yield return Tap(Key.Tab);
            yield return Tap(Key.Escape);
            yield return Reload();
            Assert.That(Run.Looks.SameLooks(random), "The looks are saved.");
            Assert.That(Run.Looks.Name, Does.EndWith("Рой"));
            Assert.That(File.Exists(Path.Combine(saves, "wardrobe.save")));
        }

        [UnityTest]
        public IEnumerator HandsHoldEverything()
        {
            var rich = new Legacy();
            rich.Earn(9000);
            foreach (Unlock unlock in new[] { Unlock.Sapper, Unlock.Hammer, Unlock.Crossbow, Unlock.Wand }) rich.Buy(unlock);
            foreach (Hero hero in Enum.GetValues(typeof(Hero)))
                foreach (bool second in new[] { false, true })
                {
                    if (hero == Hero.Sapper && second) continue;
                    yield return Reload();
                    yield return Tap(Key.Enter);
                    Run.Begin(hero, second, rich);
                    Run.Looks = ReadyLooks.Of(hero);
                    game.Player.Dress();
                    yield return null;
                    yield return Dressed();
                    Cell at = game.Player.Feet;
                    game.Player.Stand(at, 40f, 4f);
                    foreach (Block item in hero == Hero.Warrior && !second ? new[] { Block.Pick, Block.Weapon, Block.Torch, Block.Stone, Block.Berries, Block.Door, Block.Air } : new[] { Block.Weapon })
                    {
                        if (item != Block.Air && item != Block.Pick && item != Block.Weapon) Run.Give(item, 3);
                        if (item != Block.Air) Hold(item);
                        else Run.Bag.Chosen = Enumerable.Range(0, Bag.Quick).First(i => Run.Bag.At(i) == Block.Air);
                        yield return new WaitForSeconds(0.4f);
                        yield return Shot($"hand_{hero}{(second ? 2 : 1)}_{item}");
                        if (item != Block.Pick && item != Block.Weapon) continue;
                        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                        yield return new WaitForSeconds(0.13f);
                        yield return Shot($"hand_{hero}{(second ? 2 : 1)}_{item}_b");
                        InputSystem.QueueStateEvent(mouse, new MouseState());
                    }
                    game.Player.See(Sight3.Behind);
                    yield return new WaitForSeconds(0.8f);
                    yield return Shot($"out_{hero}{(second ? 2 : 1)}_behind");
                    game.Player.See(Sight3.Front);
                    yield return new WaitForSeconds(0.8f);
                    yield return Shot($"out_{hero}{(second ? 2 : 1)}_front");
                }
        }

        [UnityTest]
        public IEnumerator ThePersonIsSeenFromOutside()
        {
            yield return Wide(7);
            yield return Arrive();
            Persona looks = ReadyLooks.Of(5);
            (looks[Trait.Cloak], looks[Trait.Trail]) = (0, 4);
            Run.Looks = looks;
            game.Player.Dress();
            yield return Dressed();
            game.Player.Look(30f, 82f);
            yield return new WaitForSeconds(0.4f);
            yield return Shot("own_1_down");
            game.Player.Look(30f, 6f);
            Vector3 eyes = Camera.main.transform.position;
            yield return Tap(Key.V);
            Assert.That(game.Player.Sight, Is.EqualTo(Sight3.Behind));
            yield return new WaitForSeconds(0.8f);
            Assert.That(Vector3.Distance(Camera.main.transform.position, eyes), Is.GreaterThan(1f));
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.W));
            yield return new WaitForSeconds(0.9f);
            yield return Shot("own_2_walks");
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.W, Key.LeftShift));
            yield return new WaitForSeconds(0.7f);
            yield return Shot("own_3_runs");
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.W, Key.Space));
            yield return new WaitForSeconds(0.25f);
            yield return Shot("own_4_jumps");
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return new WaitForSeconds(0.6f);
            yield return Tap(Key.B);
            Assert.That(game.Player.Sight, Is.EqualTo(Sight3.Behind), "A gesture does not turn a camera that already shows the person.");
            yield return new WaitForSeconds(0.8f);
            yield return Shot("own_5_waves");
            yield return Tap(Key.V);
            yield return new WaitForSeconds(0.8f);
            yield return Shot("own_6_front");
            yield return Tap(Key.V);
            Assert.That(game.Player.Sight, Is.EqualTo(Sight3.Eyes));
            yield return null;
            Assert.That(Vector3.Distance(Camera.main.transform.position, new Vector3(game.Player.Body.X, game.Player.Body.Y + Body.EyeHeight, game.Player.Body.Z)), Is.LessThan(0.4f));
        }
    }
}
