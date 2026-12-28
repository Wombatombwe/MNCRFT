using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    public enum Weather { Clear, Rain, Fog, Snow }

    /// <summary>
    /// The sky over the camp. Every day has its weather, known in advance: rain puts out torches under the open sky and
    /// wets fuses, fog hides attackers and shortens everyone's sight. At night shades roam above; light burns them.
    /// </summary>
    public sealed partial class Siege
    {
        public const float FogNotice = 5f, FogReach = 0.65f;
        public const float ShadeEvery = 8f, ShadeFear = 12f, ShadeBurn = 14f;
        public const int MostShades = 3, ShadeLight = 8;
        const float DouseEvery = 2.5f, WetFuse = 0.5f;

        readonly List<Cell> torches = new List<Cell>();
        float nextShade = ShadeEvery, nextDouse = DouseEvery;

        /// <summary>The weather of a day, counted from 1. The first days and the first siege are clear.</summary>
        public Weather WeatherOn(int day)
        {
            bool siege = day % DaysPerWave == 0;
            if (day == 1 || day == DaysPerWave) return Weather.Clear;
            int luck = new Random(world.Heart.GetHashCode() * 31 + day * 7919).Next(100);
            int calm = siege ? 34 : 50;
            return luck < calm ? Weather.Clear : luck < calm + (100 - calm) / 2 ? Weather.Rain : Weather.Fog;
        }

        /// <summary>The weather where the player is: it never rains in a desert, and in a cold land it snows, which harms no fire.</summary>
        public Weather Weather => Here(WeatherOn(Day));
        /// <summary>What the next siege will bring, or the present one.</summary>
        public Weather SiegeWeather => Here(WeatherOn((Passed + 1) * DaysPerWave));
        bool dry, cold;
        Weather Here(Weather weather) => weather != Weather.Rain ? weather : dry ? Weather.Clear : cold ? Weather.Snow : weather;
        /// <summary>Dark outside, but no siege.</summary>
        public bool Night => !Attacked && Sun < 0.4f;
        /// <summary>How far turrets and gnomes see, as a part of the usual.</summary>
        float Clarity => Weather == Weather.Fog ? FogReach : 1f;

        bool Outside(Cell c) => run.Light.Sky(c) == LightMap.Max;

        void WatchTorches()
        {
            world.Follow(block => block == Block.Torch, (c, block) => torches.Add(c), gone => torches.RemoveAll(gone));
            world.Changed += (c, old, now) =>
            {
                if (old == Block.Torch) torches.Remove(c);
                if (now == Block.Torch) torches.Add(c);
            };
        }

        void PassWeather(Body player, float seconds)
        {
            if (world.Endless)
            {
                Biome land = world.Land.BiomeAt(player.Feet.X, player.Feet.Z);
                dry = land == Biome.Desert || land == Biome.Canyon;
                cold = land == Biome.Snow || land == Biome.Taiga || land == Biome.Peaks;
            }
            if (Weather == Weather.Rain)
            {
                nextDouse -= seconds;
                if (nextDouse <= 0f)
                {
                    nextDouse = DouseEvery;
                    Cell? wet = null;
                    foreach (Cell torch in torches)
                        if (Outside(torch)) wet = torch;
                    if (wet is Cell gone)
                    {
                        world.Set(gone, Block.Air);
                        run.Give(Block.Torch, 1);
                        Flooded = false;
                        Note(SiegeEvent.TorchDrowns, gone);
                    }
                }
            }

            int any = 0;
            foreach (Enemy enemy in enemies)
            {
                if (enemy.Kind != EnemyKind.Shade || enemy.Health <= 0f) continue;
                any++;
                enemy.Burnt = !Night || run.Light.Lamp(enemy.Body.Feet) >= ShadeLight || run.Light.Lamp(enemy.Body.Feet.Up) >= ShadeLight;
                if (!enemy.Burnt) continue;
                enemy.Health -= ShadeBurn * seconds;
                enemy.Hurt = 0.1f;
            }
            if (!Night || Day == 1 || Keeper != null || fighting != null) return;
            float x = player.X - world.Hearth.X - 0.5f, z = player.Z - world.Hearth.Z - 0.5f;
            if ((world.HasHearth && x * x + z * z < ShadeFear * ShadeFear) || !Outside(player.Feet)) return;
            nextShade -= seconds;
            if (nextShade > 0f) return;
            nextShade = ShadeEvery;
            if (any >= MostShades) return;
            SendShade(player);
        }

        void SendShade(Body player)
        {
            EnemyInfo info = EnemyInfo.Of(EnemyKind.Shade);
            for (int attempt = 0; attempt < 12; attempt++)
            {
                double angle = random.NextDouble() * Math.PI * 2, away = 13 + random.NextDouble() * 5;
                int x = (int)(player.X + Math.Cos(angle) * away), z = (int)(player.Z + Math.Sin(angle) * away);
                if (!world.Inside(new Cell(x, 0, z), 2)) continue;
                Cell at = Generator.TopCell(world, x, z);
                if (Math.Abs(at.Y - player.Y) > 7f || run.Light.Lamp(at) > 2) continue;
                enemies.Add(new Enemy(EnemyKind.Shade, new Body(world, at, info.HalfWidth, info.Height)) { Guard = true, Rest = 1f });
                Note(SiegeEvent.ShadeRises, at);
                return;
            }
        }
    }
}
