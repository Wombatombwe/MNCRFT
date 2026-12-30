using System.Collections;
using System.Linq;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    /// <summary>The endless land in the best quality at different hours: light, water, clouds and rain.</summary>
    public sealed partial class PlayTests
    {
        /// <summary>A dry place at a shore from which much water is seen.</summary>
        static (Cell cell, float yaw) Shore(Land land)
        {
            (Cell, float) best = default;
            int most = 0;
            for (int ring = 1; ring < 60 && most < 9; ring++)
            for (int k = 0; k < ring * 6 && most < 9; k++)
            {
                float turn = k * Mathf.PI * 2f / (ring * 6);
                int x = land.Camp.X + (int)(Mathf.Cos(turn) * ring * 16), z = land.Camp.Z + (int)(Mathf.Sin(turn) * ring * 16), top = land.TopAt(x, z);
                if (top < Land.Sea || top > Land.Sea + 3) continue;
                for (int way = 0; way < 8; way++)
                {
                    Vector3 along = Quaternion.Euler(0f, way * 45f, 0f) * Vector3.forward;
                    int wet = 0;
                    for (int far = 3; far < 30; far += 3)
                        if (land.TopAt(x + (int)(along.x * far), z + (int)(along.z * far)) < Land.Sea - 1) wet++;
                    if (wet > most) (most, best) = (wet, (new Cell(x, top, z), way * 45f));
                }
            }
            Assert.That(most, Is.GreaterThan(4), "a shore");
            return best;
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TheLandLooksGoodAtEveryHour()
        {
            Settings.Now.graphic = (int)Beauty.High;
            Settings.Now.lesson = Lessons.Count;
            yield return Wide(7);
            Settings.Now.graphic = (int)Beauty.High;
            Settings.Now.lesson = Lessons.Count;
            Settings.Now.Apply(Camera.main);
            game.View.Adjust();
            void Size(int percent)
            {
                Settings.Now.scale = percent;
                Settings.Now.Apply(Camera.main);
            }
            // While the land arrives the picture may be small.
            IEnumerator Ripen()
            {
                Size(20);
                yield return Settle(0.3f);
                yield return Arrive(700);
            }
            IEnumerator Fine(string name)
            {
                yield return Settle(0.1f);
                Size(100);
                for (int i = 0; i < 3; i++) yield return null;
                yield return Shot(name);
                Size(20);
            }
            var look = Object.FindAnyObjectByType<Look>();
            look.Adjust();
            Object.FindAnyObjectByType<Hud>().GetComponent<UnityEngine.Canvas>().enabled = false;
            int DayOf(Weather weather) => Enumerable.Range(2, 300).First(day => day % Siege.DaysPerWave != 0 && game.Siege.WeatherOn(day) == weather);
            int clear = DayOf(Weather.Clear);
            void GoTo(int day, float part) => game.Siege.Skip((day - 1 + part) * Siege.DayLength);
            // The clock only goes forward, so the hours come one after another.
            Cell home = World.Hearth;
            Cell hill = Generator.TopCell(World, home.X + 9, home.Z - 9);
            (Cell cell, float yaw) shore = Shore(World.Land);

            GoTo(clear, 0.05f);
            Leap(hill, -45f, 2f);
            yield return Ripen();
            yield return Fine("pic_1_morning");
            game.Player.Stand(hill, 110f, 0f);
            yield return Ripen();
            yield return Fine("pic_2_to_the_sun");
            GoTo(clear, 0.33f);
            game.Player.Stand(hill, -20f, 4f);
            yield return Settle(0.5f);
            yield return Fine("pic_3_noon");
            GoTo(clear, 0.64f);
            game.Player.Stand(hill, 250f, 0f);
            yield return Settle(0.5f);
            yield return Fine("pic_4_sunset");
            GoTo(clear, 0.8f);
            game.Player.Stand(hill, -45f, 0f);
            yield return Settle(0.5f);
            yield return Fine("pic_5_night");

            int later = Enumerable.Range(clear + 1, 300).First(day => day % Siege.DaysPerWave != 0 && game.Siege.WeatherOn(day) == Weather.Clear);
            GoTo(later, 0.33f);
            Leap(shore.cell, shore.yaw, 10f);
            yield return Ripen();
            yield return Fine("pic_6_lake");
            game.Player.Stand(shore.cell, shore.yaw + 90f, 0f);
            foreach (Beauty plainer in new[] { Beauty.Middle, Beauty.Low, Beauty.High })
            {
                Settings.Now.graphic = (int)plainer;
                game.View.Adjust();
                look.Adjust();
                yield return Ripen();
                if (plainer != Beauty.High) yield return Fine("pic_6_lake_" + plainer);
            }
            GoTo(later, 0.625f);
            game.Player.Stand(shore.cell, shore.yaw, 3f);
            yield return Settle(0.5f);
            yield return Fine("pic_7_lake_evening");
            GoTo(later, 0.8f);
            yield return Settle(0.5f);
            yield return Fine("pic_8_lake_night");
            GoTo(Enumerable.Range(later + 1, 300).First(day => day % Siege.DaysPerWave != 0 && game.Siege.WeatherOn(day) == Weather.Rain), 0.3f);
            // A pier of stone, for puddles.
            Vector3 ahead = Quaternion.Euler(0f, shore.yaw, 0f) * Vector3.forward, aside = Quaternion.Euler(0f, shore.yaw, 0f) * Vector3.right;
            for (int far = 1; far < 12; far++)
            for (int side = -2; side <= 2; side++)
            {
                Vector3 at = ahead * far + aside * side;
                World.Set(new Cell(shore.cell.X + Mathf.RoundToInt(at.x), shore.cell.Y - 1, shore.cell.Z + Mathf.RoundToInt(at.z)), side == 2 || side == -2 ? Block.Planks : Block.Slate);
            }
            game.Player.Stand(shore.cell, shore.yaw, 12f);
            yield return Settle(13f);
            yield return Settle(2f);
            yield return Fine("pic_9_rain");
        }
    }
}
