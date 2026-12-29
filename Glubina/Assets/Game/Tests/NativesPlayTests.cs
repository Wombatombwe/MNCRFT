using System;
using System.Collections;
using System.Linq;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    /// <summary>The enemies of the lands, each where it lives.</summary>
    public sealed partial class PlayTests
    {
        static readonly (EnemyKind kind, Biome land)[][] Dens =
        {
            new[] { (EnemyKind.Boar, Biome.Meadow), (EnemyKind.Stump, Biome.Forest), (EnemyKind.Hornet, Biome.Blossom), (EnemyKind.Wolf, Biome.Snow) },
            new[] { (EnemyKind.Golem, Biome.Peaks), (EnemyKind.Scorpion, Biome.Desert), (EnemyKind.Bogling, Biome.Swamp), (EnemyKind.Snapper, Biome.RootGarden), (EnemyKind.Shellback, Biome.Grotto) },
            new[] { (EnemyKind.Sporeling, Biome.MushroomWood), (EnemyKind.Shardling, Biome.Geode), (EnemyKind.Frostling, Biome.IceCaves), (EnemyKind.Emberling, Biome.EmberFields) }
        };

        [UnityTest, Timeout(540000)]
        public IEnumerator EveryLandHasItsEnemies([Values(0, 1, 2)] int part)
        {
            yield return Wide(7);
            var land = new Land(7);
            foreach (var (kind, biome) in Dens[part])
            {
                var spot = biome < Biome.Rock ? Over(land, World, biome) : Under(land, World, biome);
                Assert.That(spot, Is.Not.Null, biome.ToString());
                World.Streaming.Need(spot.Value.cell, 3);
                Cell stand = biome < Biome.Rock ? Generator.TopCell(World, spot.Value.cell.X, spot.Value.cell.Z) : spot.Value.cell;
                // An even floor to stand on; what grows there and gets in the way goes.
                Vector3 ahead = Quaternion.Euler(0f, spot.Value.yaw, 0f) * Vector3.forward;
                Block floor = World.Get(stand.Down);
                if (!Blocks.IsSolid(floor)) floor = Block.Moss;
                for (int z = -7; z <= 7; z++)
                for (int x = -7; x <= 7; x++)
                for (int y = -1; y < 4; y++)
                    if (x * x + z * z < 52 && World.Get(stand + new Cell(x, y, z)) != Block.Bedrock) World.Set(stand + new Cell(x, y, z), y < 0 ? floor : Block.Air);
                Leap(stand, spot.Value.yaw, 12f);
                yield return Arrive();
                Run.Rest(99f, 99f);
                Enemy enemy = game.Siege.Settle(kind, stand + new Cell(Mathf.RoundToInt(ahead.x * 4f), 0, Mathf.RoundToInt(ahead.z * 4f)));
                Assert.That(enemy, Is.Not.Null, kind.ToString());
                (enemy.FaceX, enemy.FaceZ) = (-ahead.x, -ahead.z);
                enemy.Calm = 99f;
                yield return null;
                if (Siege.Hides(kind))
                {
                    for (int i = 0; i < 3; i++) yield return null;
                    yield return Shot($"native_{kind}_hidden");
                }
                enemy.Calm = 0f;
                for (int i = 0; i < 400 && enemy.Asleep; i++) yield return null;
                Assert.That(enemy.Asleep, Is.False, kind + " has noticed the player");
                float until = Time.time + 0.6f;
                while (Time.time < until && (Away(enemy) > 2.6f || Time.time < until - 0.3f)) yield return null;
                LookAt(enemy);
                yield return null;
                yield return Shot("native_" + kind);
                bool seen = false;
                until = Time.time + 6f;
                while (!seen && Time.time < until)
                {
                    // The trick of the kind, when it has one to be seen.
                    seen = enemy.Paw > 0.2f || enemy.Tongue > 0.3f && enemy.Tongue < 0.65f || game.Siege.Clouds.Count > 0 || game.Siege.Shots.Count > 0 || enemy.Swing > 0.9f;
                    yield return null;
                }
                for (int i = 0; i < 2; i++) yield return null;
                LookAt(enemy);
                yield return null;
                yield return Shot($"native_{kind}_trick");
                Run.Rest(99f, 99f);
                for (int i = 0; i < 60 && enemy.Health > 0f; i++) game.Siege.Harm(enemy, 30f, Way.Powder);
                yield return null;
                yield return null;
                Assert.That(game.Siege.Enemies, Has.No.Member(enemy));
                Assert.That(Run.State, Is.EqualTo(RunState.Playing));
            }

            float Away(Enemy enemy) => new Vector2(enemy.Body.X - game.Player.Body.X, enemy.Body.Z - game.Player.Body.Z).magnitude;
        }
    }
}
