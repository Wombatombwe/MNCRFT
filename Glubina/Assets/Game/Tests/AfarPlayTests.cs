using System.Collections;
using System.Linq;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    public sealed partial class PlayTests
    {
        /// <summary>Blocks are made of parts only from near. The flat pictures further off must be as rich, or the change would spring to the eye.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator BlocksLookAlikeFromAfar()
        {
            yield return Tap(Key.Enter);
            Settings.Now.graphic = (int)Beauty.High;
            Settings.Now.Apply(Camera.main);
            game.View.Adjust();
            Block[] kinds = { Block.Dirt, Block.Stone, Block.Planks, Block.Slate, Block.MossBricks, Block.Grass };
            int mask = Camera.main.cullingMask;
            Cell yard = Yard(36, 44);
            for (int x = -4; x < 32; x++) for (int z = -2; z < 42; z++) World.Set(yard + new Cell(x, -1, z), kinds[Mathf.Clamp((x + 4) / 6, 0, 5)]);
            try
            {
                foreach (Weather weather in new[] { Weather.Clear, Weather.Rain })
                {
                    int day = Enumerable.Range(2, 200).First(d => d % Siege.DaysPerWave != 0 && game.Siege.WeatherOn(d) == weather);
                    game.Siege.Skip((day - 1 + 0.2f) * Siege.DayLength);
                    Camera.main.cullingMask = 0;
                    Time.captureDeltaTime = 0.5f;
                    for (int k = 0; k < 5; k++)
                    {
                        for (int i = 0; i < 9; i++) yield return null;
                        // A horde that was skipped leaves a choice behind.
                        if (Time.timeScale == 0f) yield return new WaitForSecondsRealtime(1.5f);
                        if (Time.timeScale == 0f) yield return Tap(Key.Digit1);
                    }
                    Time.captureDeltaTime = 1f / 30f;
                    game.Player.Stand(yard + new Cell(2, 0, 0), 12f, 22f);
                    float near = 0f;
                    foreach (float parts in new[] { 28f, 0f })
                    {
                        WorldView.PartsFor = parts;
                        yield return null;
                        for (int i = 0; i < 3000 && !game.View.Refined; i++) yield return null;
                        Assert.That(game.View.Refined, Is.True);
                        Camera.main.cullingMask = mask;
                        yield return null;
                        yield return Shot($"far_{weather}_{(parts > 0f ? "parts" : "pictures")}");
                        yield return new WaitForEndOfFrame();
                        Texture2D seen = ScreenCapture.CaptureScreenshotAsTexture();
                        // The ground in the middle, between the sky and what one holds.
                        Color[] ground = seen.GetPixels(seen.width / 5, seen.height * 3 / 10, seen.width * 2 / 5, seen.height * 3 / 10);
                        Object.Destroy(seen);
                        float middle = ground.Average(c => c.grayscale), rich = Mathf.Sqrt(ground.Average(c => (c.grayscale - middle) * (c.grayscale - middle)));
                        Debug.Log($"AFAR {weather} parts within {parts} m: contrast {rich:0.000}, brightness {middle:0.000}");
                        Camera.main.cullingMask = 0;
                        if (parts > 0f) near = rich;
                        else Assert.That(rich / near, Is.InRange(0.75f, 1.3f), weather.ToString());
                    }
                }
            }
            finally
            {
                WorldView.PartsFor = null;
                Camera.main.cullingMask = mask;
            }
        }
    }
}
