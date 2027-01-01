using System.Collections;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    /// <summary>The hoe as the player uses it, and how a field looks.</summary>
    public sealed partial class PlayTests
    {
        void Press(bool right) => InputSystem.QueueStateEvent(mouse, right ? new MouseState().WithButton(MouseButton.Right) : new MouseState());

        /// <summary>Waits until a block is there.</summary>
        IEnumerator Turns(Cell c, Block into, float limit = 4f)
        {
            for (float t = 0f; t < limit && World.Get(c) != into; t += Time.deltaTime) yield return null;
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator AHoePloughsWithTheRightButton()
        {
            yield return Wide(7);
            yield return Dressed();
            Finest();
            // Here movements count, not edges: smoothed ones take seconds for each picture without a video card.
            Settings.Now.smoothing = 0;
            Settings.Now.Apply(Camera.main);
            World.Streaming.Need(World.Land.Camp, 4);
            Cell c = Meadow(10, 14);
            Block hoe = Arms.Of(ArmKind.Hoe, Ore.Iron);
            Run.Give(hoe, 1);
            Hold(hoe);
            // Looking down at the place two blocks ahead.
            Leap(c, 0f, 40f);
            yield return Arrive();
            Time.captureDeltaTime = 0.1f;
            yield return new WaitForSeconds(2f);
            Cell at = game.Player.Target ?? c;
            Assert.That(World.Get(at), Is.EqualTo(Block.Grass), "before the hoe");
            yield return Shot("till_0_ready");

            // A press that is let go ploughs one place, and raises no guard.
            Time.captureDeltaTime = 1f / 30f;
            Press(true);
            yield return Until(0.55f);
            Assert.That((game.Siege.Guarding, World.Get(at)), Is.EqualTo((false, Block.Grass)), "not before the blow lands");
            yield return Shot("till_1_raised");
            Press(false);
            yield return Until(1.02f);
            yield return Turns(at, Block.Tilled);
            Assert.That(World.Get(at), Is.EqualTo(Block.Tilled));
            yield return Shot("till_2_struck");
            Time.captureDeltaTime = 0.1f;
            yield return new WaitForSeconds(1f);
            yield return Shot("till_3_done");

            // Over a field there is nothing to plough, so there it guards.
            Press(true);
            yield return new WaitForSeconds(0.3f);
            Assert.That((game.Siege.Guarding, World.Get(at)), Is.EqualTo((true, Block.Tilled)));
            Press(false);
            yield return new WaitForSeconds(0.3f);

            // Held, it goes on wherever the player looks.
            Press(false);
            game.Player.Look(40f, 40f);
            yield return null;
            yield return null;
            Cell next = game.Player.Target ?? c;
            Press(true);
            yield return Turns(next, Block.Tilled);
            game.Player.Look(-40f, 40f);
            yield return null;
            yield return null;
            Cell third = game.Player.Target ?? c;
            Assert.That(third, Is.Not.EqualTo(next));
            yield return Turns(third, Block.Tilled);
            Press(false);
            Assert.That((World.Get(next), World.Get(third)), Is.EqualTo((Block.Tilled, Block.Tilled)), "held on");
            yield return new WaitForSeconds(0.8f);

            // With a sword the right button guards over grass, as before.
            Hold(Block.Weapon);
            game.Player.Look(90f, 40f);
            yield return new WaitForSeconds(0.5f);
            Cell grass = game.Player.Target ?? c;
            Press(true);
            yield return new WaitForSeconds(0.3f);
            Assert.That(World.Get(grass), Is.EqualTo(Block.Grass));
            Assert.That(game.Siege.Guarding, Is.EqualTo(Run.Arm?.Group != ArmGroup.Shot));
            Press(false);

            // In a fight the hoe guards too.
            Hold(hoe);
            EnemyInfo info = EnemyInfo.Of(EnemyKind.Crawler);
            var foe = new Enemy(EnemyKind.Crawler, new Body(World, c + new Cell(-8, 0, 8), info.HalfWidth, info.Height));
            game.Siege.Put(foe);
            yield return new WaitForSeconds(0.4f);
            Press(true);
            yield return null;
            yield return null;
            yield return null;
            Assert.That((game.Siege.Guarding, World.Get(grass)), Is.EqualTo((true, Block.Grass)), "a foe is near");
            Press(false);
            foe.Health = 0f;
            yield return new WaitForSeconds(0.5f);

            // A field among grass, earth and stone, close by, from aside and from afar, with an edge that lies open.
            for (int x = -5; x <= 5; x++) for (int z = 3; z <= 9; z++) World.Set(c + new Cell(x, -1, z), Block.Tilled);
            for (int z = 3; z <= 9; z++) World.Set(c + new Cell(6, -1, z), z < 6 ? Block.Dirt : Block.Stone);
            for (int x = -3; x <= 1; x++) World.Set(c + new Cell(x, -1, 2), Block.Air);
            World.Set(c + new Cell(0, 0, 7), Block.Planks);
            game.Player.Stand(c + new Cell(0, 0, 0), 0f, 24f);
            yield return new WaitForSeconds(2f);
            yield return Shot("till_4_field");
            game.Player.Stand(c + new Cell(5, 0, 1), -50f, 38f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("till_5_edge");
            game.Player.Stand(c + new Cell(-7, 0, 6), 90f, 20f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("till_6_along");
            game.Player.Stand(c + new Cell(0, 0, 5), 0f, 65f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("till_7_near");
            game.Player.Stand(c + new Cell(3, 0, 1), -20f, 15f);
            game.Player.See(Sight3.Front);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("till_8_person");
            game.Player.See(Sight3.Eyes);
        }
    }
}
