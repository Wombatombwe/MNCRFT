using System.Collections;
using System.Linq;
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
            var kinds = new[] { CropKind.Carrot, CropKind.Wheat, CropKind.Tomato, CropKind.Glowcap, CropKind.MoonGrass };
            for (int x = -6; x <= 6; x++) for (int z = 2; z <= 11; z++) World.Set(c + new Cell(x, -1, z), Block.Tilled, (ushort)(x < 0 ? 1 : 0));
            for (int k = 0; k < kinds.Length; k++)
                for (int s = 0; s < 3; s++)
                    for (int x = 0; x < 4; x++)
                        for (int z = 0; z < 2; z++) World.Set(c + new Cell(s * 4 - 6 + x, 0, 2 + k * 2 + z), Block.Crop, Crops.Look(kinds[k], (CropStage)s));
            Assert.That(game.View.Sown.Count, Is.EqualTo(kinds.Length * 24));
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

        [UnityTest, Timeout(1200000)]
        public IEnumerator AFarmerLooksAfterTheFields()
        {
            yield return Tap(Key.Enter);
            Finest();
            Settings.Now.smoothing = 0;
            Settings.Now.Apply(Camera.main);
            Siege siege = game.Siege;
            siege.AddHelper();
            Helper farmer = siege.Helpers[0];
            yield return StandBeside(farmer);
            yield return Tap(Key.E);
            Assert.That(Card(4), Is.EqualTo("5. Фермер"));
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("farmer_0_talk");
            yield return Tap(Key.Digit5);
            Assert.That(farmer.Job, Is.EqualTo(Job.Farmer));

            // A flat place with fields beside the fire, and water at its end.
            Cell o = World.Hearth + new Cell(4, 0, -3);
            for (int x = -1; x <= 5; x++)
                for (int z = -1; z <= 7; z++)
                {
                    for (int y = 0; y < 4; y++) World.Set(o + new Cell(x, y, z), Block.Air);
                    World.Set(o + new Cell(x, -1, z), Block.Grass);
                    World.Set(o + new Cell(x, -2, z), Block.Dirt);
                }
            for (int x = 0; x < 4; x++) for (int z = 0; z < 5; z++) World.Set(o + new Cell(x, -1, z), Block.Tilled);
            for (int x = 0; x < 4; x++)
            {
                World.Set(o + new Cell(x, -1, 6), Block.Air);
                World.SetWater(o + new Cell(x, -1, 6), World.Full);
            }
            Run.Give(Crops.Seed(CropKind.Carrot), 8);
            Run.Give(Crops.Seed(CropKind.Wheat), 8);
            Assert.That(siege.LeaveSupplies(), Is.True);
            for (float t = 0f; t < 90f && farmer.Doing != Doing.Farm; t += 0.05f) Hurry(siege);
            Assert.That(farmer.Doing, Is.EqualTo(Doing.Farm), farmer.Lack.ToString());
            Time.captureDeltaTime = 0.05f;
            Look(o + new Cell(-1, 0, -1), new Vector3(farmer.X, farmer.Y + 0.6f, farmer.Z));
            for (int i = 0; i < 12; i++) yield return null;
            yield return Shot("farmer_1_works");
            int Grown() => Enumerable.Range(0, 20).Count(i => World.Get(o + new Cell(i % 4, 0, i / 4)) == Block.Crop && Crops.IsWet(World, o + new Cell(i % 4, -1, i / 4)));
            for (float t = 0f; t < 240f && Grown() < 16; t += 0.05f) Hurry(siege);
            Assert.That(Grown(), Is.EqualTo(16));
            for (int i = 0; i < 20; i++)
            {
                Cell c = o + new Cell(i % 4, 0, i / 4);
                if (World.Get(c) == Block.Crop) World.Set(c, Block.Crop, Crops.Look(Crops.KindAt(World, c), CropStage.Mature));
            }
            for (float t = 0f; t < 20f && farmer.Doing != Doing.Farm; t += 0.05f) Hurry(siege);
            Look(o + new Cell(-1, 0, 5), new Vector3(farmer.X, farmer.Y + 0.6f, farmer.Z));
            for (int i = 0; i < 12; i++) yield return null;
            yield return Shot("farmer_2_reaps");
            for (float t = 0f; t < 240f && siege.Stored(Crops.Fruit(CropKind.Wheat)) == 0; t += 0.05f) Hurry(siege);
            Assert.That(siege.Stored(Crops.Fruit(CropKind.Wheat)), Is.GreaterThan(0));
            game.Player.Stand(World.Hearth + new Cell(0, 0, -2), 0f, 30f);
            yield return new WaitForSeconds(0.4f);
            yield return Tap(Key.E);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("farmer_3_store");
        }
    }
}
