using System;
using System.Collections;
using System.IO;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    /// <summary>
    /// Plays the real scene through the keyboard and mouse. Any logged error fails a test.
    /// Set GLUBINA_SHOTS to a folder to also save pictures.
    /// </summary>
    public class PlayTests
    {
        Keyboard keys;
        Mouse mouse;
        Game game;
        string saves;

        Run Run => game.Run;
        World World => game.Run.World;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Debug.developerConsoleEnabled = false;
            keys = InputSystem.AddDevice<Keyboard>("TestKeys");
            mouse = InputSystem.AddDevice<Mouse>("TestMouse");
            // Test input has to arrive even when the window is not focused.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            keys.MakeCurrent();
            mouse.MakeCurrent();
            saves = Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString("N"));
            Game.SaveFolder = saves;
            SceneManager.sceneLoaded += Seed;
            SceneManager.LoadScene("Mine");
            yield return null;
            yield return null;
            SceneManager.sceneLoaded -= Seed;
        }

        void Seed(Scene scene, LoadSceneMode mode)
        {
            game = UnityEngine.Object.FindAnyObjectByType<Game>();
            game.Seed = 5;
        }

        [TearDown]
        public void TearDown()
        {
            InputSystem.RemoveDevice(keys);
            InputSystem.RemoveDevice(mouse);
            Time.timeScale = 1f;
            Game.SaveFolder = null;
            if (Directory.Exists(saves)) Directory.Delete(saves, true);
        }

        IEnumerator Reload()
        {
            SceneManager.sceneLoaded += Seed;
            SceneManager.LoadScene("Mine");
            yield return null;
            yield return null;
            SceneManager.sceneLoaded -= Seed;
        }

        IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return null;
        }

        IEnumerator HoldMouse(MouseButton button, Func<bool> until, float limit)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(button));
            float end = Time.time + limit;
            while (!until() && Time.time < end) yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
        }

        static IEnumerator Shot(string name)
        {
            string folder = Environment.GetEnvironmentVariable("GLUBINA_SHOTS");
            if (string.IsNullOrEmpty(folder)) yield break;
            yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
            UnityEngine.Object.Destroy(picture);
        }

        void Hollow(Cell from, int x, int y, int z)
        {
            for (int i = 0; i < x; i++)
            for (int j = 0; j < y; j++)
            for (int k = 0; k < z; k++)
                World.Set(from + new Cell(i, j, k), Block.Air);
        }

        [UnityTest]
        public IEnumerator WalkDigPlaceCraftAndPause()
        {
            yield return Shot("1_title");
            yield return Tap(Key.Enter);
            Cell start = game.Player.Feet;
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.W));
            yield return new WaitForSeconds(1f);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return null;
            Assert.That(game.Player.Feet.Z, Is.GreaterThan(start.Z + 1));
            yield return Shot("2_surface");

            Cell under = game.Player.Feet.Down;
            game.Player.Stand(game.Player.Feet, 0f, 89f);
            yield return HoldMouse(MouseButton.Left, () => World.Get(under) == Block.Air, 5f);
            Assert.That(World.Get(under), Is.EqualTo(Block.Air));
            Assert.That(Run.Count(Block.Dirt), Is.GreaterThanOrEqualTo(1));

            yield return new WaitForSeconds(0.5f);
            game.Player.Stand(start, 0f, 50f);
            yield return Tap(Key.Digit2);
            yield return HoldMouse(MouseButton.Right, () => Run.Count(Block.Torch) == 7, 1f);
            Assert.That(Run.Count(Block.Torch), Is.EqualTo(7));
            yield return new WaitForSeconds(0.2f);
            yield return Shot("3_torch");

            yield return Tap(Key.Tab);
            yield return Shot("4_craft");
            yield return Tap(Key.Escape);
            Assert.That(Time.timeScale, Is.Zero);
            yield return Tap(Key.Enter);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator PausingSavesAndANewGameAsksFirst()
        {
            yield return Tap(Key.Enter);
            var cave = new Cell(20, 65, 20);
            Hollow(cave, 3, 3, 6);
            World.Set(cave + new Cell(1, 0, 4), Block.Torch);
            game.Player.Stand(cave + new Cell(1, 0, 1), 0f, 15f);
            yield return Tap(Key.Digit2);
            yield return new WaitForSeconds(0.5f);
            yield return Tap(Key.Escape);
            yield return Shot("11_pause");
            float oil = Run.Oil;
            Run first = Run;

            yield return Reload();
            Assert.That(Run, Is.Not.SameAs(first));
            Assert.That(Run.Oil, Is.EqualTo(oil));
            Assert.That(game.Player.Feet, Is.EqualTo(cave + new Cell(1, 0, 1)));
            Assert.That(World.Get(cave + new Cell(1, 0, 4)), Is.EqualTo(Block.Torch));
            yield return Shot("12_continue");
            yield return Tap(Key.Enter);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return Shot("13_continued");

            yield return Tap(Key.Escape);
            Run second = Run;
            yield return Tap(Key.R);
            Assert.That(Run, Is.SameAs(second), "one press only asks");
            yield return Shot("14_sure");
            SceneManager.sceneLoaded += Seed;
            yield return Tap(Key.R);
            yield return null;
            SceneManager.sceneLoaded -= Seed;
            Assert.That(Run, Is.Not.SameAs(second));
            Assert.That(World.IsSolid(cave), Is.True, "a new mine is untouched");
            Assert.That(Directory.GetFiles(saves), Is.Empty);
        }

        [UnityTest]
        public IEnumerator CavesAndACaveIn()
        {
            yield return Tap(Key.Enter);
            var stone = new Cell(20, 65, 20);
            Hollow(stone, 5, 3, 14);
            World.Set(stone + new Cell(1, 0, 6), Block.Torch);
            World.Set(stone + new Cell(3, 0, 12), Block.Torch);
            game.Player.Stand(stone + new Cell(2, 0, 1), 0f, 5f);
            yield return new WaitForSeconds(0.6f);
            yield return Shot("5_stone");

            var deep = new Cell(18, 35, 18);
            Hollow(deep, 11, 4, 11);
            World.Set(deep + new Cell(2, 0, 8), Block.Torch);
            game.Player.Stand(deep + new Cell(0, 0, 0), 45f, -12f);
            yield return new WaitForSeconds(0.8f);
            Assert.That(Run.CaveIn.CrackingCount, Is.GreaterThan(0));
            yield return Shot("6_cracking");
            yield return new WaitForSeconds(1.2f);
            yield return Shot("7_collapse");
            yield return new WaitForSeconds(6f);
            Assert.That(Run.CaveIn.CrackingCount, Is.Zero);
            game.Player.Stand(deep, 45f, 10f);
            yield return Shot("8_rubble");
        }

        [UnityTest]
        public IEnumerator HeartWinsAndTheGameRestarts()
        {
            yield return Tap(Key.Enter);
            Cell heart = Generator.HeartCell(World);
            game.Player.Stand(heart + new Cell(0, 0, -2), 0f, 20f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("9_heart");

            for (int i = 0; i < 3; i++)
            {
                World.Set(new Cell(i, 90, 0), Block.Iron);
                World.Set(new Cell(i, 90, 1), Block.Crystal);
            }
            World.Set(new Cell(3, 90, 0), Block.Timber);
            World.Set(new Cell(3, 90, 1), Block.Timber);
            for (int i = 0; i < 4; i++) Run.Mine(new Cell(i, 90, 0), 100f);
            Assert.That(Run.Craft(Recipe.IronPick), Is.True);
            for (int i = 0; i < 4; i++) Run.Mine(new Cell(i, 90, 1), 100f);
            Assert.That(Run.Craft(Recipe.CrystalPick), Is.True);

            yield return HoldMouse(MouseButton.Left, () => Run.State == RunState.Won, 6f);
            Assert.That(Run.State, Is.EqualTo(RunState.Won));
            yield return Shot("10_won");
            Run first = Run;
            SceneManager.sceneLoaded += Seed;
            yield return Tap(Key.R);
            yield return null;
            SceneManager.sceneLoaded -= Seed;
            Assert.That(game.Run, Is.Not.SameAs(first));
            Assert.That(game.Run.State, Is.EqualTo(RunState.Playing));
        }
    }
}
