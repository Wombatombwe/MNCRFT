using System.Collections;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    /// <summary>Sowing, watering, feeding and reaping as the player does it, and how the fields look.</summary>
    public sealed partial class PlayTests
    {
        IEnumerator Click()
        {
            Press(true);
            yield return null;
            yield return null;
            Press(false);
            yield return null;
            yield return null;
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator FieldsAreSownWateredAndReaped()
        {
            yield return Wide(7);
            yield return Dressed();
            Finest();
            Settings.Now.smoothing = 0;
            Settings.Now.Apply(Camera.main);
            World.Streaming.Need(World.Land.Camp, 4);
            Cell c = Meadow(10, 14);
            // A patch of fields two blocks ahead.
            for (int x = -3; x <= 3; x++) for (int z = 2; z <= 8; z++) World.Set(c + new Cell(x, -1, z), Block.Tilled);
            Leap(c, 0f, 40f);
            yield return Arrive();
            Time.captureDeltaTime = 0.1f;
            yield return new WaitForSeconds(2f);
            Cell bed = game.Player.Target ?? c;
            Assert.That(World.Get(bed), Is.EqualTo(Block.Tilled), "before the field");

            // Sown with the right button. A carrot is food as well, and over a field it is not eaten.
            Run.Give(Crops.Seed(CropKind.Carrot), 9);
            Hold(Crops.Seed(CropKind.Carrot));
            yield return new WaitForSeconds(0.4f);
            yield return Shot("farm_0_carrot_in_hand");
            yield return Click();
            Cell plant = bed.Up;
            Assert.That(Crops.KindAt(World, plant), Is.EqualTo(CropKind.Carrot));
            Assert.That(Run.Count(Crops.Seed(CropKind.Carrot)), Is.EqualTo(8));
            yield return Click();
            Assert.That(Run.Count(Crops.Seed(CropKind.Carrot)), Is.EqualTo(8), "nothing is sown twice or eaten");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("farm_1_sown");

            // The bucket: filled from water, emptied over the field.
            Run.Give(Block.Bucket, 1);
            Hold(Block.Bucket);
            Cell pond = c + new Cell(-3, -1, 0);
            World.SetWater(pond, World.Full);
            World.Set(pond, Block.Air);
            World.SetWater(pond, World.Full);
            game.Player.Stand(c + new Cell(-1, 0, 0), -90f, 40f);
            yield return new WaitForSeconds(0.3f);
            yield return Click();
            Assert.That(Run.BucketWater, Is.EqualTo(Run.BucketHolds), "dipped");
            yield return new WaitForSeconds(0.4f);
            yield return Shot("farm_2_bucket");
            game.Player.Stand(c, 0f, 40f);
            yield return new WaitForSeconds(0.3f);
            yield return Click();
            Assert.That((Run.BucketWater, Crops.IsWet(World, bed)), Is.EqualTo((Run.BucketHolds - 1, true)));
            yield return new WaitForSeconds(0.5f);
            yield return Shot("farm_3_wet");

            // Compost for one stage, ether for the rest.
            Run.Give(Block.Compost, 1);
            Hold(Block.Compost);
            yield return new WaitForSeconds(0.3f);
            yield return Click();
            Assert.That(Crops.StageAt(World, plant), Is.EqualTo(CropStage.Growing));
            Run.Give(Block.EtherFeed, 1);
            Hold(Block.EtherFeed);
            yield return new WaitForSeconds(0.3f);
            yield return Shot("farm_4_growing");
            yield return Click();
            Assert.That(Crops.IsRipe(World, plant), Is.True);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("farm_5_ripe");
            Assert.That(game.Player.Target is Cell seen && seen.Equals(plant), Is.True, "the plant can be aimed at");
            Assert.That(game.Player.Reap(plant), Is.True);
            Assert.That((World.Get(plant), Run.Count(Crops.Fruit(CropKind.Carrot))), Is.EqualTo((Block.Air, 8 + Crops.Roots)));

            // All kinds at all stages, wet to the left and dry to the right.
            var kinds = new[] { CropKind.Carrot, CropKind.Wheat, CropKind.Tomato, CropKind.Glowcap };
            for (int x = -6; x <= 6; x++) for (int z = 2; z <= 9; z++) World.Set(c + new Cell(x, -1, z), Block.Tilled, (ushort)(x < 0 ? 1 : 0));
            for (int k = 0; k < kinds.Length; k++)
                for (int s = 0; s < 3; s++)
                    for (int x = 0; x < 4; x++)
                        for (int z = 0; z < 2; z++) World.Set(c + new Cell(s * 4 - 6 + x, 0, 2 + k * 2 + z), Block.Crop, Crops.Look(kinds[k], (CropStage)s));
            Assert.That(game.View.Sown.Count, Is.EqualTo(96));
            game.Player.Stand(c, 0f, 24f);
            yield return new WaitForSeconds(2f);
            yield return Shot("farm_6_all");
            game.Player.Stand(c + new Cell(8, 0, 5), -90f, 24f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("farm_7_aside");
            // Among the tall ones: nothing may thin out before the eyes.
            game.Player.Stand(c + new Cell(4, 0, 3), 0f, 40f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("farm_8_wheat_near");

            // The bag and the recipes.
            foreach (CropKind kind in kinds)
            {
                Run.Give(Crops.Fruit(kind), 3);
                Run.Give(Crops.Seed(kind), 2);
            }
            Run.Give(Block.Compost, 2);
            Run.Give(Block.EtherFeed, 1);
            yield return Tap(Key.Tab);
            yield return new WaitForSeconds(0.6f);
            yield return Shot("farm_9_bag");
        }
    }
}
