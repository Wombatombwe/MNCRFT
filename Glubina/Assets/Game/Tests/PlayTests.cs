using System;
using System.Collections;
using System.IO;
using System.Linq;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Glubina.Tests
{
    /// <summary>
    /// Plays the real scene through the keyboard and mouse. Any logged error fails a test.
    /// Set GLUBINA_SHOTS to a folder to also save pictures.
    /// </summary>
    public sealed partial class PlayTests
    {
        Keyboard keys;
        Mouse mouse;
        Game game;
        string saves;

        Run Run => game.Run;
        World World => game.Run.World;

        /// <summary>The seed of an endless world, or 0 for the small one with edges that most tests need.</summary>
        int endless;

        /// <summary>Whether a new run begins with the editor of the person. Most tests do without.</summary>
        bool dressing;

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
            endless = 0;
            dressing = false;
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
            game.Seed = endless != 0 ? endless : 5;
            game.Small = endless == 0;
            Game.AsTheyAre = !dressing;
        }

        [TearDown]
        public void TearDown()
        {
            InputSystem.RemoveDevice(keys);
            InputSystem.RemoveDevice(mouse);
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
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
            // Screens come in with a movement.
            if (Time.timeScale == 0f) yield return new WaitForSecondsRealtime(1f);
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
            yield return Tap(Key.Digit3);
            yield return HoldMouse(MouseButton.Right, () => Run.Count(Block.Torch) == 7, 1f);
            Assert.That(Run.Count(Block.Torch), Is.EqualTo(7));
            yield return new WaitForSeconds(0.2f);
            yield return Shot("3_torch");

            yield return Tap(Key.Tab);
            yield return Tap(Key.Escape);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "the first press only closes the bag");
            yield return Tap(Key.Escape);
            Assert.That(Time.timeScale, Is.Zero);
            yield return Tap(Key.Enter);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator PausingSavesAndANewGameAsksFirst()
        {
            yield return Tap(Key.Enter);
            var cave = new Cell(20, 85, 20);
            Hollow(cave, 3, 3, 6);
            World.Set(cave + new Cell(1, 0, 4), Block.Torch);
            game.Player.Stand(cave + new Cell(1, 0, 1), 0f, 15f);
            yield return Tap(Key.Digit2);
            yield return new WaitForSeconds(0.5f);
            Settings.Now.Keep(saves);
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
            Assert.That(World.Get(cave + new Cell(1, 0, 4)), Is.Not.EqualTo(Block.Torch), "a new mine is untouched");
            Assert.That(Directory.GetFiles(saves).Select(Path.GetFileName), Is.EquivalentTo(new[] { "legacy.save", "settings.json" }));
        }

        [UnityTest]
        public IEnumerator WideCavesHold()
        {
            yield return Tap(Key.Enter);
            var stone = new Cell(20, 85, 20);
            Hollow(stone, 5, 3, 14);
            World.Set(stone + new Cell(1, 0, 6), Block.Torch);
            World.Set(stone + new Cell(3, 0, 12), Block.Torch);
            game.Player.Stand(stone + new Cell(2, 0, 1), 0f, 5f);
            yield return new WaitForSeconds(0.6f);
            yield return Shot("5_stone");

            var deep = new Cell(18, 45, 18);
            Hollow(deep, 11, 4, 11);
            World.Set(deep + new Cell(2, 0, 8), Block.Torch);
            game.Player.Stand(deep + new Cell(0, 0, 0), 45f, -12f);
            yield return new WaitForSeconds(0.8f);
            int air = Air();
            yield return new WaitForSeconds(5f);
            Assert.That(Air(), Is.EqualTo(air), "nothing falls");
            yield return Shot("6_cave");

            int Air()
            {
                int count = 0;
                for (int x = 0; x < 11; x++) for (int y = 0; y < 8; y++) for (int z = 0; z < 11; z++)
                    if (World.Get(deep + new Cell(x, y, z)) == Block.Air) count++;
                return count;
            }
        }

        Hud Hud => UnityEngine.Object.FindFirstObjectByType<Hud>();

        /// <summary>Takes something into the hand, from wherever it lies in the bag.</summary>
        void Hold(Block item)
        {
            int place = Run.Bag.Find(item);
            Assert.That(place, Is.GreaterThanOrEqualTo(0), "no " + item);
            if (place >= Bag.Quick) Run.Bag.Swap(place, place = Bag.Quick - 1);
            Run.Bag.Chosen = place;
        }

        IEnumerator Click(Vector2 at, MouseButton button = MouseButton.Left)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(button));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return null;
        }

        /// <summary>Makes something with the mouse. The bag has to be open.</summary>
        IEnumerator Make(Recipe recipe, int times = 1)
        {
            yield return Click(Hud.Bags.PointOfTrade(recipe));
            for (int i = 0; i < times; i++) yield return Click(Hud.Bags.PointOf(recipe));
        }

        [UnityTest]
        public IEnumerator TheBagIsSortedByHand()
        {
            yield return Tap(Key.Enter);
            Bag bag = Run.Bag;
            Assert.That((bag.Held, bag.Chosen), Is.EqualTo((Block.Pick, 1)));
            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0f, -120f) });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
            Assert.That(bag.Held, Is.EqualTo(Block.Torch), "the wheel goes on to the next");
            yield return new WaitForSeconds(0.4f);
            yield return Shot("150_torch_in_hand");
            foreach (var (item, count) in new[] { (Block.Iron, 7), (Block.Timber, 23), (Block.Coal, 12), (Block.Crystal, 3), (Block.Stone, 148), (Block.Dirt, 64), (Block.Mushroom, 4), (Block.Berries, 9),
                (Block.Slate, 31), (Block.Meat, 2), (Block.Planks, 16), (Block.Keg, 2), (Block.Spikes, 6), (Block.Hearth, 1), (Block.Lever, 2), (Block.Rail, 32), (Block.Cart, 1) }) Run.Give(item, count);
            foreach (Perk perk in new[] { Perk.Vigour, Perk.Digger, Perk.LongBlade, Perk.Armour }) Run.Take(perk);
            Run.Damage(38f);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("151_gained");
            Hold(Block.Stone);
            yield return new WaitForSeconds(0.4f);
            yield return Shot("152_stone_in_hand");
            Hold(Block.Keg);
            yield return new WaitForSeconds(0.4f);
            yield return Shot("153_keg_in_hand");

            yield return Tap(Key.Tab);
            Assert.That((Hud.Bags.IsOpen, Time.timeScale, Cursor.visible), Is.EqualTo((true, 1f, true)));
            float yaw = game.Player.Yaw;
            // Dragged from place to place, the two change over.
            int from = bag.Find(Block.Iron);
            Block other = bag.At(4);
            Vector2 start = Hud.Bags.PointOf(from), end = Hud.Bags.PointOf(4);
            for (int i = 0; i <= 6; i++)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = Vector2.Lerp(start, end, i / 6f), delta = new Vector2(9f, 0f) }.WithButton(MouseButton.Left));
                yield return null;
                if (i == 3) yield return Shot("154_dragging");
            }
            InputSystem.QueueStateEvent(mouse, new MouseState { position = end });
            yield return null;
            Assert.That((bag.At(4), bag.At(from)), Is.EqualTo((Block.Iron, other)));
            Assert.That(game.Player.Yaw, Is.EqualTo(yaw), "the mouse does not turn the head now");
            // One click takes, another puts down.
            yield return Click(end);
            yield return Click(start);
            Assert.That((bag.At(4), bag.At(from)), Is.EqualTo((other, Block.Iron)));
            // A digit over a thing sends it to that place of the bar.
            InputSystem.QueueStateEvent(mouse, new MouseState { position = start });
            yield return null;
            yield return new WaitForSeconds(0.3f);
            yield return Shot("155_tip");
            yield return Tap(Key.Digit7);
            Assert.That(bag.At(6), Is.EqualTo(Block.Iron));
            // The right button eats food and moves the rest.
            for (int i = 0; i < 40; i++) Run.Tick(5f, game.Player.Feet);
            float food = Run.Food;
            yield return Click(Hud.Bags.PointOf(bag.Find(Block.Berries)), MouseButton.Right);
            Assert.That((Run.Count(Block.Berries), Run.Food > food), Is.EqualTo((8, true)));
            yield return Click(Hud.Bags.PointOf(6), MouseButton.Right);
            Assert.That(bag.Find(Block.Iron), Is.GreaterThanOrEqualTo(Bag.Quick));
            yield return Make(Recipe.IronPick);
            Assert.That((Run.PickTier, Run.Count(Block.Iron)), Is.EqualTo((1, 4)));
            yield return new WaitForSeconds(0.3f);
            yield return Shot("156_made");
            foreach (Recipe recipe in new[] { Recipe.Stew, Recipe.Door, Recipe.Kegs, Recipe.Pump })
            {
                yield return Click(Hud.Bags.PointOfTrade(recipe));
                yield return new WaitForSeconds(0.4f);
                yield return Shot("157_" + recipe);
            }
            yield return Tap(Key.Tab);
            Assert.That(Hud.Bags.IsOpen, Is.False);

            // The weapon does not dig, and the pick is only used when it is in the hand.
            Cell under = game.Player.Feet.Down;
            game.Player.Look(0f, 89f);
            Hold(Block.Weapon);
            yield return HoldMouse(MouseButton.Left, () => false, 1.5f);
            Assert.That(World.Get(under), Is.Not.EqualTo(Block.Air));
            Assert.That(bag.Held, Is.EqualTo(Block.Weapon), "nothing changes the hand but the player");
            Hold(Block.Pick);
            yield return HoldMouse(MouseButton.Left, () => World.Get(under) == Block.Air, 3f);
            Assert.That(World.Get(under), Is.EqualTo(Block.Air));
        }

        void LookAt(Enemy enemy)
        {
            Body me = game.Player.Body;
            float x = enemy.Body.X - me.X, y = enemy.MiddleY - me.Y - Body.EyeHeight, z = enemy.Body.Z - me.Z;
            game.Player.Look(Mathf.Atan2(x, z) * Mathf.Rad2Deg, -Mathf.Atan2(y, Mathf.Sqrt(x * x + z * z)) * Mathf.Rad2Deg);
        }

        Enemy Nearest()
        {
            Enemy best = null;
            float least = float.MaxValue;
            foreach (Enemy enemy in game.Siege.Enemies)
            {
                float x = enemy.Body.X - game.Player.Body.X, z = enemy.Body.Z - game.Player.Body.Z;
                if (x * x + z * z >= least) continue;
                least = x * x + z * z;
                best = enemy;
            }
            return best;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheHornCallsHomeAndTheSwordBeatsASiege()
        {
            yield return Tap(Key.Enter);
            Cell camp = game.Player.Feet;
            game.Player.Stand(Generator.TopCell(World, World.Hearth.X - 34, World.Hearth.Z - 34), 45f, 4f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("15_hills");
            var cave = new Cell(60, 85, 60);
            Hollow(cave, 3, 3, 3);
            game.Player.Stand(cave + new Cell(1, 0, 1), 0f, 0f);
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.H));
            float end = Time.time + 6f;
            while (!game.Player.Feet.Equals(camp) && Time.time < end) yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return null;
            Assert.That(game.Player.Feet, Is.EqualTo(camp));

            // Even steps of game time, however slowly this machine draws.
            Time.captureDeltaTime = 1f / 15f;
            game.Siege.Begin();
            end = Time.time + 40f;
            while (game.Siege.Enemies.Count < 3 && Time.time < end) yield return null;
            Assert.That(game.Siege.Enemies.Count, Is.GreaterThanOrEqualTo(3));
            bool shown = false;
            yield return Tap(Key.Digit1);
            Assert.That(Run.Bag.Held, Is.EqualTo(Block.Weapon));
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            end = Time.time + 120f;
            while (game.Siege.Attacked && Run.State == RunState.Playing && Time.time < end)
            {
                Enemy near = Nearest();
                if (near != null)
                {
                    LookAt(near);
                    float x = near.Body.X - game.Player.Body.X, z = near.Body.Z - game.Player.Body.Z;
                    if (!shown && near.Hurt > 0f)
                    {
                        shown = true;
                        yield return Shot("16_fight");
                    }
                    if (x * x + z * z < 6f) InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Q));
                    else if (x * x + z * z > 9f) InputSystem.QueueStateEvent(keys, new KeyboardState(Key.W, Key.Space));
                    else InputSystem.QueueStateEvent(keys, new KeyboardState());
                }
                else
                {
                    InputSystem.QueueStateEvent(keys, new KeyboardState());
                }
                yield return null;
            }
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
            Assert.That(shown, Is.True);
            Assert.That(game.Siege.Beaten, Is.EqualTo(1), $"left {game.Siege.Left}, health {Run.Health}");
            yield return Shot("17_beaten");

            end = Time.time + 6f;
            while (Time.timeScale > 0f && Time.time < end) yield return null;
            Assert.That(Time.timeScale, Is.Zero, "a choice of perks");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("19_perks");
            Perk third = Perks.Offer(Run)[2];
            yield return Tap(Key.Digit3);
            Assert.That(Run.Has(third), Is.EqualTo(1));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator TheArcherShoots() => Shoots(Key.Digit2, Hero.Archer, "20_archer");

        [UnityTest]
        public IEnumerator TheMageCasts() => Shoots(Key.Digit3, Hero.Mage, "21_mage");

        IEnumerator Shoots(Key choice, Hero hero, string picture)
        {
            yield return Tap(choice);
            Assert.That(Run.Hero, Is.EqualTo(hero));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Hold(Block.Weapon);
            game.Siege.Begin();
            for (int i = 0; i < 900 && game.Siege.Enemies.Count < 2; i++) game.Siege.Tick(1f / 30f, game.Player.Body);
            Cell stand = World.Hearth + new Cell(4, 0, -8);
            game.Player.Stand(stand, 0f, 0f);
            Enemy first = game.Siege.Enemies[0], second = game.Siege.Enemies[1];
            first.Body.MoveTo(stand + new Cell(0, 0, 7));
            second.Body.MoveTo(stand + new Cell(2, 0, 6));
            Time.captureDeltaTime = 1f / 60f;
            LookAt(first);
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            float end = Time.time + 4f;
            while (game.Siege.Missiles.Count == 0 && Time.time < end) yield return null;
            for (int i = 0; i < 4; i++) yield return null;
            yield return Shot(picture);
            while (first.Health >= first.Info.Health && Time.time < end)
            {
                LookAt(first);
                yield return null;
            }
            InputSystem.QueueStateEvent(mouse, new MouseState());
            Assert.That(first.Health, Is.LessThan(first.Info.Health));
            yield return Tap(Key.Q);
            Assert.That(game.Siege.SpecialRest, Is.GreaterThan(0f));
            for (int i = 0; i < 12; i++) yield return null;
            yield return Shot(picture + "_special");
        }

        [UnityTest]
        public IEnumerator ANewPlayerIsTaught()
        {
            Text title = null;
            string Title() => (title ? title : title = GameObject.Find("Lesson").transform.Find("Title").GetComponent<Text>()).text;
            yield return Tap(Key.Enter);
            yield return null;
            Assert.That(Title(), Is.EqualTo("Осмотрись"));
            yield return Shot("50_walk");
            // Away from the Hearth, which stands in the way.
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.S));
            float end = Time.time + 6f;
            while (Title() == "Осмотрись" && Time.time < end) yield return null;
            Assert.That(Title(), Is.EqualTo("Осмотрись — готово"));
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            end = Time.time + 10f;
            while (Title() == "Осмотрись — готово" && Time.time < end) yield return null;
            Assert.That(Title(), Is.EqualTo("Копай  0/3"));
            game.Player.Stand(game.Player.Feet, 0f, 60f);
            yield return HoldMouse(MouseButton.Left, () => Title() == "Копай  1/3", 5f);
            Assert.That(Title(), Is.EqualTo("Копай  1/3"));
            yield return Shot("51_dig");

            // What was learned stays after a restart, and each hint fits its box.
            for (int i = 2; i < Lessons.Count; i++)
            {
                Settings.Now.lesson = i;
                Settings.Now.Keep(saves);
                yield return Reload();
                title = null;
                yield return Tap(Key.Enter);
                yield return null;
                Assert.That(Title(), Does.StartWith(Hud.Describe((Lesson)i, Hero.Warrior).title));
                yield return Shot("52_" + (Lesson)i);
            }
            yield return Tap(Key.Escape);
            yield return Tap(Key.N);
            for (int i = 0; i < 5; i++) yield return Tap(Key.UpArrow);
            yield return Shot("53_switch");
            yield return Tap(Key.RightArrow);
            yield return Tap(Key.Escape);
            yield return Tap(Key.Enter);
            yield return null;
            Assert.That(GameObject.Find("Lesson"), Is.Null, "switched off");
            yield return Reload();
            Assert.That(Settings.Now.lesson, Is.EqualTo(Lessons.Count));
        }

        [UnityTest]
        public IEnumerator LivingOffTheLandAndBelowIt()
        {
            Settings.Now.lesson = Lessons.Count;
            Settings.Now.Keep(saves);
            yield return Reload();
            yield return Tap(Key.Enter);
            Cell bush = Enumerable.Range(0, World.CellCount).Select(World.CellAt).First(c => World.Get(c) == Block.BerryBush && World.Get(c + new Cell(0, 0, -2)) == Block.Air
                && World.Get(c + new Cell(0, 0, -1)) == Block.Air && World.IsSolid(c + new Cell(0, -1, -2)) && World.IsSolid(c + new Cell(0, -1, -1)));
            game.Player.Stand(bush + new Cell(0, 0, -2), 0f, 32f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("80_bush");
            yield return HoldMouse(MouseButton.Left, () => World.Get(bush) == Block.Bush, 4f);
            int berries = Run.Count(Block.Berries);
            Assert.That(berries, Is.InRange(2, 3));
            for (int i = 0; i < 40; i++) Run.Tick(5f, game.Player.Feet);
            yield return Tap(Key.G);
            Assert.That(Run.Count(Block.Berries), Is.EqualTo(berries - 1));

            // The fire is dug out and set up anew in a cave with mushrooms.
            var room = new Cell(60, Generator.Ground(World) - 30, 60);
            for (int y = -1; y <= 4; y++)
            for (int z = -1; z <= 9; z++)
            for (int x = -1; x <= 7; x++)
                World.Set(room + new Cell(x, y, z), y < 0 ? Block.Dirt : y == 4 ? Block.Support : x < 0 || z < 0 || x == 7 || z == 9 ? Block.Stone : Block.Air);
            foreach (Cell c in new[] { new Cell(1, 0, 6), new Cell(2, 0, 7), new Cell(5, 0, 7), new Cell(0, 0, 4) }) World.Set(room + c, Block.Mushroom);
            for (int x = 0; x < 7; x++) World.Set(room + new Cell(x, 0, 8), Block.Planks);
            game.Player.Stand(World.Hearth + new Cell(0, 0, -2), 0f, 40f);
            yield return null;
            yield return HoldMouse(MouseButton.Left, () => !World.HasHearth, 6f);
            Assert.That((World.HasHearth, Run.Count(Block.Hearth)), Is.EqualTo((false, 1)));
            game.Player.Stand(room + new Cell(3, 0, 2), 0f, 42f);
            Hold(Block.Hearth);
            yield return HoldMouse(MouseButton.Right, () => World.HasHearth, 2f);
            Assert.That(World.HasHearth, Is.True);
            Run.Give(Block.Mushroom, 2);
            Run.Give(Block.Berries, 2);
            yield return new WaitForSeconds(1f);
            yield return Tap(Key.Tab);
            yield return Shot("81_recipes");
            yield return Make(Recipe.Stew);
            Assert.That(Run.Count(Block.Stew), Is.EqualTo(1));
            yield return Tap(Key.Tab);
            game.Player.Stand(room + new Cell(3, 0, 1), 0f, 8f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("82_home");

            // The horde finds the way down here.
            Time.captureDeltaTime = 0.05f;
            game.Siege.Begin();
            float end = Time.time + 90f;
            bool Close(Enemy e) => Mathf.Abs(e.Body.X - room.X - 3.5f) < 3.5f && Mathf.Abs(e.Body.Z - room.Z - 4.5f) < 4.5f && Mathf.Abs(e.Body.Y - room.Y) < 2f;
            while (Time.time < end && !game.Siege.Enemies.Any(Close))
            {
                Run.Rest(100f, 100f);
                yield return null;
            }
            Enemy guest = game.Siege.Enemies.First(Close);
            LookAt(guest);
            yield return null;
            yield return Shot("83_dug_in");

            Run.Damage(9999f);
            yield return null;
            yield return null;
            Assert.That((game.Siege.Attacked, Run.State, Time.timeScale), Is.EqualTo((false, RunState.Playing, 0f)));
            yield return Shot("84_died");
            Time.captureDeltaTime = 0f;
            yield return Tap(Key.Enter);
            Site pack = World.AllSites.First(s => s.Kind == SiteKind.Pack);
            game.Player.Stand(pack.Cell + new Cell(0, 0, 2), 180f, 24f);
            yield return new WaitForSeconds(1f);
            Assert.That(Shown("Prompt"), Is.EqualTo("E — забрать свои вещи"));
            yield return Shot("85_pack");
            yield return Tap(Key.E);
            Assert.That((Run.Count(Block.Stew), Run.Pack.HasValue), Is.EqualTo((1, false)));
        }

        [UnityTest]
        public IEnumerator TheDeepHealsAndOpensACave()
        {
            Settings.Now.lesson = Lessons.Count;
            Settings.Now.Keep(saves);
            yield return Reload();
            yield return Tap(Key.Enter);
            // A tunnel by hand: the near half has a torch, the far half has nothing.
            var from = new Cell(60, Generator.Ground(World) - 34, 60);
            for (int y = -2; y <= 5; y++)
            for (int z = -3; z <= 36; z++)
            for (int x = -4; x <= 5; x++) World.Set(from + new Cell(x, y, z), Block.Stone);
            for (int z = 0; z < 34; z++)
            for (int y = 0; y < 3; y++)
            for (int x = 0; x < 2; x++) Run.Mine(from + new Cell(x, y, z), 100f);
            foreach (int z in new[] { 3, 12 }) World.Set(from + new Cell(0, 0, z), Block.Torch);
            Cell away = from + new Cell(0, 0, -40), opened = default;
            Hollow(away, 2, 2, 2);
            game.Player.Stand(away, 0f, 0f);
            bool stirred = false, caves = false;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            double worst = 0;
            for (int i = 0; i < 20 * 420; i++)
            {
                watch.Restart();
                game.Siege.Tick(0.05f, game.Player.Body);
                worst = Math.Max(worst, watch.Elapsed.TotalMilliseconds);
                stirred |= game.Siege.Events.Any(e => e.what == SiegeEvent.DeepStirs);
                caves |= game.Siege.Events.Any(e => e.what == SiegeEvent.CaveOpens);
                opened = game.Siege.Fresh ?? opened;
                Run.Rest(100f, 100f);
                // So much digging was heard, and the deep waits while there are guests.
                foreach (Enemy guest in game.Siege.Enemies) guest.Health = 0f;
            }
            TestContext.WriteLine($"Worst tick of the deep: {worst:0.0} ms");
            Assert.That((stirred, caves), Is.EqualTo((true, true)));
            int Grown(int first, int last) => Enumerable.Range(first, last - first).Sum(z => Enumerable.Range(0, 6).Count(i => World.Get(from + new Cell(i % 2, i / 2, z)) == Block.Growth));
            Assert.That(Grown(0, 18), Is.Zero, "torches hold it");
            Assert.That(Grown(20, 34), Is.GreaterThan(20));
            game.Player.Stand(from + new Cell(0, 0, 13), 5f, 4f);
            yield return new WaitForSeconds(2f);
            yield return Shot("86_growth");
            game.Player.Stand(from + new Cell(0, 0, 17), 5f, 12f);
            yield return new WaitForSeconds(1f);
            yield return Shot("87_growth_near");

            // Another turn while the player listens.
            float end = Time.time + 200f;
            Time.captureDeltaTime = 0.1f;
            while (Time.time < end && !game.Siege.Fresh.HasValue)
            {
                Run.Rest(100f, 100f);
                yield return Settle(0f);
            }
            Assert.That(game.Siege.Fresh.HasValue, Is.True);
            opened = game.Siege.Fresh.Value;
            yield return Settle(0.5f);
            Assert.That(Shown("Nearby"), Does.StartWith("Свежая пещера"));
            yield return Shot("88_cave_opens");
            Cell floor = opened;
            while (!World.IsSolid(floor.Down)) floor = floor.Down;
            Cell stand = floor;
            for (int i = 1; i <= 3 && !World.IsSolid(floor + new Cell(0, 0, -i)) && !World.IsSolid(floor + new Cell(0, 1, -i)); i++) stand = floor + new Cell(0, 0, -i);
            game.Player.Stand(stand, 0f, 6f);
            yield return Settle(2.5f);
            yield return Shot("89_fresh_cave");
            Assert.That(game.Siege.Fresh.HasValue, Is.False, "found");
        }

        IEnumerator StandBefore(Site site)
        {
            game.Player.Stand(site.Cell + new Cell(0, 0, -2), 0f, 24f);
            yield return new WaitForSeconds(1.5f);
        }

        // The shown button of a card, by its place.
        static string Card(int i) => $"{i + 1}. " + UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None).Where(t => t.transform.parent.name == "Card" && t.name == "Title")
            .OrderBy(t => t.transform.position.x).ElementAt(i).text;

        string Shown(string label) => label == "Prompt" ? Hud.Asked : GameObject.Find(label) is GameObject found ? found.GetComponent<Text>().text : "";

        [UnityTest]
        public IEnumerator TraderGnomeAndCursedChest()
        {
            yield return Tap(Key.Enter);
            Siege siege = game.Siege;
            Site trader = World.AllSites.First(s => s.Kind == SiteKind.Trader), gnome = World.AllSites.First(s => s.Kind == SiteKind.Gnome),
                chest = World.AllSites.First(s => s.Kind == SiteKind.Chest);

            yield return StandBefore(trader);
            Assert.That(Shown("Prompt"), Is.EqualTo("E — торговать"));
            Assert.That(Shown("Nearby"), Is.EqualTo("Торговец: 2 м, на этой глубине"));
            yield return Shot("60_trader");
            var (what, count) = siege.Price(trader, Deal.Secret);
            Run.Give(what, count);
            yield return Tap(Key.E);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(Card(0), Is.EqualTo("1. Тайна мастера"));
            yield return Shot("61_deals");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Tap(Key.Digit1);
            Assert.That(Run.Count(what), Is.Zero);
            Assert.That(Card(0), Is.Not.EqualTo("1. Тайна мастера"), "sold");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Tap(Key.Digit1);
            yield return Shot("62_cannot_pay");
            Assert.That(siege.Deals(trader).Count, Is.EqualTo(2));
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Tap(Key.Escape);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            float end = Time.realtimeSinceStartup + 15f;
            while (Time.timeScale > 0f && Time.realtimeSinceStartup < end) yield return null;
            yield return Shot("63_secret");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Tap(Key.Digit1);
            Assert.That(Run.PerksTaken, Is.EqualTo(1));

            // Dig in from the side, as a player would.
            for (int z = -4; z <= -1; z++)
            for (int y = 0; y < 2; y++) World.Set(gnome.Cell + new Cell(0, y, z), Block.Air);
            World.Set(gnome.Cell + new Cell(0, -1, -2), Block.Stone);
            game.Player.Stand(gnome.Cell + new Cell(0, 0, -2), 0f, 24f);
            yield return new WaitForSeconds(0.8f);
            Assert.That(Shown("Prompt"), Is.EqualTo("E — вытащить гнома"));
            yield return Shot("64_gnome");
            yield return Tap(Key.E);
            Assert.That(siege.Helpers.Count, Is.EqualTo(1));
            Run.Rest(100f, 100f);

            game.Player.Stand(chest.Cell + new Cell(0, 0, -3), 0f, 18f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("65_chest");
            yield return Tap(Key.E);
            Assert.That(Card(1), Is.EqualTo("2. Отдать кровь"));
            yield return Shot("66_choice");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Tap(Key.Digit1);
            Hold(Block.Weapon);
            Assert.That(siege.Ambush, Is.SameAs(chest));
            Assert.That(Shown("Message"), Is.EqualTo("Печать сломана: они идут!"));
            Assert.That(siege.Enemies.Count, Is.GreaterThan(3));
            yield return new WaitForSeconds(0.5f);
            yield return Shot("67_ambush");
            end = Time.time + 40f;
            while (siege.Ambush != null && Run.State == RunState.Playing && Time.time < end)
            {
                Enemy near = siege.Enemies.OrderBy(e => Mathf.Abs(e.Body.X - game.Player.Body.X) + Mathf.Abs(e.Body.Z - game.Player.Body.Z)).FirstOrDefault();
                if (near != null)
                {
                    var to = new Vector3(near.Body.X - game.Player.Body.X, near.MiddleY - game.Player.Body.Y - Body.EyeHeight, near.Body.Z - game.Player.Body.Z);
                    game.Player.Look(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg);
                }
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                Run.Rest(5f, 0f);
                yield return null;
            }
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
            Assert.That(chest.State, Is.EqualTo(SiteState.Done));
            Assert.That(Run.Found, Is.EqualTo(siege.Loot(chest).shards));

            // The gnome waits by the fire and shoots when they come.
            foreach (Site other in World.AllSites.Where(s => s.Kind == SiteKind.Gnome).ToArray()) siege.Rescue(other);
            game.Player.Stand(World.Hearth + new Cell(1, 0, -6), -8f, 12f);
            yield return new WaitForSeconds(3f);
            yield return Shot("68_camp");
            siege.Begin();
            Time.captureDeltaTime = 0.05f;
            end = Time.time + 60f;
            while (siege.Missiles.Count == 0 && Time.time < end) yield return null;
            Assert.That(siege.Missiles, Is.Not.Empty, "a gnome has shot");
            yield return Shot("69_helpers");
        }

        [UnityTest]
        public IEnumerator SettlersHaveJobsAndWork()
        {
            yield return Tap(Key.Enter);
            Siege siege = game.Siege;
            foreach (Site other in World.AllSites.Where(s => s.Kind == SiteKind.Gnome).ToArray()) siege.Rescue(other);
            Assert.That(siege.Helpers.Count, Is.GreaterThan(2));
            Helper miner = siege.Helpers[0], cook = siege.Helpers[1], lamp = siege.Helpers[2];
            yield return StandBeside(miner);
            Assert.That(Shown("Prompt"), Does.StartWith("E — Брун, страж"));
            yield return Tap(Key.E);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(Card(1), Is.EqualTo("2. Рудокоп"));
            yield return Shot("90_talk");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Tap(Key.Escape);
            Assert.That(miner.Job, Is.EqualTo(Job.Guard), "leaving changes nothing");
            yield return Tap(Key.E);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Tap(Key.Digit2);
            Assert.That(miner.Job, Is.EqualTo(Job.Miner));
            siege.Assign(cook, Job.Cook);
            siege.Assign(lamp, Job.Lamplighter);
            Run.Give(Block.Berries, 12);
            Run.Give(Block.Mushroom, 12);
            Run.Give(Block.Coal, 5);
            Run.Give(Block.Timber, 5);

            Cell hearth = World.Hearth;
            game.Player.Stand(hearth + new Cell(0, 0, -2), 0f, 30f);
            yield return new WaitForSeconds(0.4f);
            Assert.That(Shown("Prompt"), Is.EqualTo("E — кладовая"));
            yield return Tap(Key.E);
            yield return Shot("91_store");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Tap(Key.Digit3);
            Assert.That(Run.Count(Block.Berries), Is.Zero);
            Assert.That(siege.Stored(Block.Berries), Is.GreaterThan(8));
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Tap(Key.Escape);
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            float end = Time.time + 20f;
            while (cook.Doing != Doing.Cook && Time.time < end) yield return null;
            Assert.That(cook.Doing, Is.EqualTo(Doing.Cook));
            Look(cook.Post + new Cell(3, 0, -1), new Vector3(cook.X, cook.Y + 0.6f, cook.Z));
            yield return new WaitForSeconds(1f);
            yield return Shot("92_cook");

            Time.captureDeltaTime = 0.05f;
            end = Time.time + 150f;
            // Nothing is drawn meanwhile, so it takes a moment.
            for (float t = 0f; t < 150f && (miner.Mine.Count < 9 || miner.Doing != Doing.Dig); t += 0.05f) Hurry(siege);
            Assert.That(miner.Mine.Count, Is.GreaterThan(8));
            Cell behind = miner.Mine[miner.Mine.Count - 4];
            Look(behind, new Vector3(miner.X, miner.Y + 0.8f, miner.Z));
            for (int i = 0; i < 10; i++) yield return null;
            yield return Shot("93_miner");
            Cell mouth = miner.Mine[0];
            Look(mouth + new Cell(miner.Mine[0].X - miner.Mine[1].X, 0, miner.Mine[0].Z - miner.Mine[1].Z), new Vector3(miner.Mine[3].X + 0.5f, miner.Mine[3].Y + 1f, miner.Mine[3].Z + 0.5f));
            for (int i = 0; i < 6; i++) yield return null;
            yield return Shot("94_mine");

            siege.Begin();
            end = Time.time + 60f;
            for (float t = 0f; t < 60f && !miner.AtHome; t += 0.05f) Hurry(siege);
            Assert.That(miner.AtHome, Is.True);
            Look(hearth + new Cell(-5, 0, -5), new Vector3(hearth.X + 0.5f, hearth.Y + 0.7f, hearth.Z + 0.5f));
            for (int i = 0; i < 20; i++) yield return null;
            yield return Shot("95_all_home");
        }

        [UnityTest]
        public IEnumerator WaterFloodsAndGasBlowsUp()
        {
            yield return Tap(Key.Enter);
            Siege siege = game.Siege;
            var view = UnityEngine.Object.FindAnyObjectByType<FluidView>();
            int ground = Generator.Ground(World);
            var ponds = new System.Collections.Generic.List<Cell>();
            for (int i = 0; i < World.CellCount; i++)
            {
                Cell c = World.CellAt(i);
                if (c.Y > ground - 9 && World.Water(c) > 0 && World.Get(c.Up) == Block.Air && World.Water(c.Up) == 0 && Run.Light.Sky(c) > 12) ponds.Add(c);
            }
            Assert.That(ponds, Is.Not.Empty);
            // The middle of the widest one.
            Cell pond = ponds.OrderByDescending(p => ponds.Count(q => q.Y == p.Y && Mathf.Abs(q.X - p.X) + Mathf.Abs(q.Z - p.Z) < 7)).First();
            Cell shore = Enumerable.Range(0, 32).Select(k => Quaternion.Euler(0f, k * 11.25f, 0f) * Vector3.forward).SelectMany(way => new[] { 8f, 10f, 12f, 14f }.Select(far => way * far))
                .Select(at => Generator.TopCell(World, pond.X + (int)at.x, pond.Z + (int)at.z)).Where(c => World.Water(c) == 0 && c.Y > pond.Y && c.Y < pond.Y + 7 && World.Get(c.Down) == Block.Grass)
                .OrderByDescending(c => c.Y).First();
            siege.Skip(0.2f * Siege.DayLength);
            Time.captureDeltaTime = 1f / 30f;
            Look(shore, WorldView.Centre(pond));
            yield return new WaitForSeconds(3f);
            Assert.That(view.Sheets, Is.GreaterThan(0));
            yield return Shot("96_pond");
            game.Player.Stand(pond, 30f, 14f);
            yield return new WaitForSeconds(1f);
            yield return Shot("97_wading");

            // A tank of water behind the wall of a cellar with a torch in it.
            Cell room = World.Hearth + new Cell(-30, -40, 0);
            for (int y = -3; y <= 7; y++)
            for (int z = -8; z <= 8; z++)
            for (int x = -10; x <= 20; x++)
            {
                Cell c = room + new Cell(x, y, z);
                bool cellar = x >= -8 && x <= 5 && Mathf.Abs(z) <= 3 && y >= 0 && y <= 3, tank = x >= 7 && x <= 17 && Mathf.Abs(z) <= 5 && y >= 0 && y <= 5;
                World.SetWater(c, 0);
                World.SetGas(c, 0);
                World.Set(c, cellar || tank ? Block.Air : Block.Stone);
                if (tank) World.SetWater(c, World.Full);
            }
            World.Set(room + new Cell(3, 0, -2), Block.Torch);
            World.Set(room + new Cell(-3, 0, 3), Block.Torch);
            Look(room + new Cell(-6, 0, -1), WorldView.Centre(room + new Cell(6, 1, 1)));
            yield return new WaitForSeconds(1.5f);
            Assert.That(siege.Events, Is.Not.Null);
            for (int y = 0; y < 3; y++) World.Set(room + new Cell(6, y, 1), Block.Air);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("98_burst");
            yield return new WaitForSeconds(4f);
            Assert.That(World.Get(room + new Cell(3, 0, -2)), Is.EqualTo(Block.Air), "the torch has gone out");
            yield return Shot("99_flood");

            // Under water in the tank.
            game.Player.Stand(room + new Cell(14, 0, 0), -90f, -5f);
            yield return new WaitForSeconds(2f);
            Assert.That(game.Player.Body.Submerged, Is.True);
            Assert.That(siege.Breath, Is.LessThan(0.95f));
            yield return Shot("99a_under");

            // A pump drinks it all.
            for (int y = 0; y < 2; y++) World.Set(room + new Cell(-7, y, 0), Block.Stone);
            World.Set(room + new Cell(-5, 0, 2), Block.Pump);
            Look(room + new Cell(-6, 2, 0), WorldView.Centre(room + new Cell(-5, 0, 2)));
            yield return new WaitForSeconds(1f);
            Assert.That(Run.Fluids.Pumps[0].Working, Is.True);
            yield return Shot("99b_pump");
            // It rests for a moment whenever it is dry right beside it, until more flows there.
            float spent = 0f;
            int rests = 0;
            for (; spent < 220f && World.Water(room + new Cell(2, 0, 0)) >= 2; spent += 0.05f)
            {
                Hurry(siege);
                if (!Run.Fluids.Pumps[0].Working) rests++;
            }
            TestContext.WriteLine($"Pumped dry in {spent:0} s, rested {rests} times");
            Assert.That(World.Water(room + new Cell(2, 0, 0)), Is.LessThan(2));

            // Gas under the ceiling, a lamp in it, and then the fire.
            World.Set(room + new Cell(-5, 0, 2), Block.Air);
            World.Set(room + new Cell(-3, 0, 3), Block.Air);
            for (int y = 0; y < 3; y++) World.Set(room + new Cell(6, y, 1), Block.Stone);
            if (Run.LampOn) Run.ToggleLamp();
            for (int z = -3; z <= 3; z++)
            for (int x = -4; x <= 5; x++)
            for (int y = 0; y <= 3; y++) World.SetGas(room + new Cell(x, y, z), World.Full);
            Look(room + new Cell(-7, 0, -2), WorldView.Centre(room + new Cell(2, 1, 0)));
            World.Set(room + new Cell(-7, 0, 3), Block.Air);
            Run.ToggleLamp();
            float end = Time.time + 8f;
            while (siege.Fumes < 0.45f && Time.time < end) yield return null;
            Assert.That(siege.Fumes, Is.GreaterThan(0.4f));
            Assert.That(view.Wisps, Is.GreaterThan(5));
            Assert.That(Shown("Message"), Does.StartWith("Пламя посинело"));
            yield return Shot("99c_gas");
            Run.Rest(999f, 999f);
            float health = Run.Health;
            bool blown = false;
            while (!blown && Time.time < end)
            {
                yield return null;
                blown = siege.Flames.Count > 0 || Run.Health < health - 5f;
            }
            Assert.That(blown, Is.True, $"fumes {siege.Fumes}, lamp {Run.LampOn}, gas {World.Gas(game.Player.Feet.Up)}, at {game.Player.Feet} in {room}, {Run.State}, {Time.timeScale}, {end - Time.time}");
            yield return null;
            yield return null;
            yield return Shot("99d_fire");
            Assert.That(Run.Health, Is.LessThan(health));
        }

        [UnityTest]
        public IEnumerator MachinesObeyTheLeverAndCartsRoll()
        {
            yield return Tap(Key.Enter);
            Siege siege = game.Siege;
            siege.Skip(0.25f * Siege.DayLength);
            // A level yard beside the fire.
            Cell yard = World.Hearth + new Cell(0, 0, 14);
            for (int z = -8; z <= 14; z++)
            for (int x = -14; x <= 14; x++)
            for (int y = -4; y <= 12; y++) World.Set(yard + new Cell(x, y, z), y < -1 ? Block.Dirt : y < 0 ? Block.Grass : Block.Air);
            Time.captureDeltaTime = 1f / 30f;

            foreach (Block item in new[] { Block.Iron, Block.Timber, Block.Stone }) Run.Give(item, 20);
            yield return Tap(Key.Tab);
            foreach (Recipe recipe in new[] { Recipe.Door, Recipe.Hatches, Recipe.Lever, Recipe.Plates, Recipe.Cord, Recipe.Rails, Recipe.Cart }) yield return Make(recipe);
            yield return Shot("120_machines");
            yield return Tap(Key.Tab);
            Assert.That((Run.Count(Block.Door), Run.Count(Block.Cord), Run.Count(Block.Rail), Run.Count(Block.Cart)), Is.EqualTo((1, 12, 16, 1)));
            foreach (Block item in new[] { Block.Door, Block.Hatch, Block.Lever, Block.Plate, Block.Cord, Block.Rail, Block.Cart, Block.Spikes, Block.Keg }) Run.Give(item, 60);

            // A wall with a gate of two doors, a lever behind it and hidden spikes before it.
            for (int x = -7; x <= 7; x++)
            for (int y = 0; y < 3; y++)
                if (x != 0 && x != 1 || y == 2) World.Set(yard + new Cell(x, y, 4), Mathf.Abs(x) == 7 || y == 2 ? Block.Timber : Block.Stone);
            void Lay(Block block, params (int x, int z)[] cells)
            {
                foreach (var (x, z) in cells) Assert.That(Run.Place(yard + new Cell(x, 0, z), block, game.Player.Feet), Is.True, $"{block} {x} {z}");
            }
            Lay(Block.Door, (0, 4), (1, 4));
            Lay(Block.Lever, (-3, 1));
            Lay(Block.Cord, (-2, 1), (-1, 1), (-1, 2), (-1, 3), (0, 3));
            Lay(Block.Plate, (4, 1));
            Lay(Block.Cord, (4, 2), (4, 3));
            World.Set(yard + new Cell(4, 0, 4), Block.Air);
            Lay(Block.Cord, (4, 4), (4, 5));
            Lay(Block.Spikes, (3, 6), (4, 6), (5, 6), (3, 7), (4, 7), (5, 7));
            for (int x = -6; x <= -4; x++) for (int z = -3; z <= -1; z++)
            {
                World.Set(yard + new Cell(x, -1, z), Block.Air);
                World.Set(yard + new Cell(x, -2, z), Block.Air);
                World.Set(yard + new Cell(x, -3, z), Block.Air);
                Assert.That(Run.Place(yard + new Cell(x, -1, z), Block.Hatch, game.Player.Feet), Is.True);
            }
            Look(yard + new Cell(0, 0, -4), WorldView.Centre(yard + new Cell(0, 0, 4)));
            yield return new WaitForSeconds(1f);
            yield return Shot("121_closed");
            // The lever by hand.
            Look(yard + new Cell(-3, 0, -1), WorldView.Centre(yard + new Cell(-3, 0, 1)));
            yield return null;
            yield return null;
            Assert.That(Shown("Prompt"), Is.EqualTo("E — включить"));
            yield return Tap(Key.E);
            yield return new WaitForSeconds(0.6f);
            Assert.That(World.Get(yard + new Cell(1, 1, 4)), Is.EqualTo(Block.OpenDoorTop));
            siege.Turn(yard + new Cell(-4, -1, -1));
            Look(yard + new Cell(-1, 0, -5), WorldView.Centre(yard + new Cell(0, 0, 3)));
            yield return new WaitForSeconds(0.6f);
            yield return Shot("122_open");
            game.Player.Stand(yard + new Cell(1, 0, 11), 160f, 18f);
            yield return new WaitForSeconds(0.6f);
            Assert.That(siege.Hidden(yard + new Cell(4, 0, 6)), Is.True);
            yield return Shot("123_hidden");
            Enemy brute = new Enemy(EnemyKind.Brute, new Body(World, yard + new Cell(4, 0, 6), 0.45f, 2.2f));
            siege.Put(brute);
            siege.Turn(yard + new Cell(-3, 0, 1));
            // Someone steps on the plate.
            Enemy other = new Enemy(EnemyKind.Crawler, new Body(World, yard + new Cell(4, 0, 1), 0.4f, 0.8f));
            siege.Put(other);
            float full = brute.Health;
            yield return new WaitForSeconds(0.15f);
            Assert.That(brute.Health, Is.LessThan(full));
            yield return Shot("124_spikes");
            siege.Harm(brute, 999f, Way.Blade);
            siege.Harm(other, 999f, Way.Blade);
            yield return new WaitForSeconds(2f);

            // Rails with a bend and a climb, and a ride.
            for (int x = 6; x <= 13; x++) for (int z = -7; z <= -3; z++) World.Set(yard + new Cell(x, 0, z), Block.Stone);
            for (int x = -12; x <= 5; x++) Lay(Block.Rail, (x, -6));
            for (int z = -5; z <= 2; z++) Lay(Block.Rail, (-12, z));
            for (int x = 6; x <= 12; x++) Assert.That(Run.Place(yard + new Cell(x, 1, -6), Block.Rail, game.Player.Feet), Is.True);
            game.Player.Stand(yard + new Cell(-10, 0, 1), -110f, 40f);
            Hold(Block.Rail);
            Assert.That(siege.PutCart(yard + new Cell(-12, 0, 0), 0f, -1f), Is.True);
            Look(yard + new Cell(-9, 0, -2), WorldView.Centre(yard + new Cell(-12, 0, -4)));
            yield return new WaitForSeconds(0.5f);
            yield return Shot("125_rails");
            Cart cart = siege.Carts[0];
            game.Player.Stand(yard + new Cell(-10, 0, 0), -90f, 30f);
            yield return null;
            yield return null;
            Assert.That(Shown("Prompt"), Does.StartWith("E — сесть"));
            yield return Tap(Key.E);
            Assert.That(siege.Riding, Is.EqualTo(cart));
            game.Player.Look(180f, 12f);
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.W));
            yield return new WaitForSeconds(0.7f);
            yield return Shot("126_ride");
            for (int i = 0; i < 90 && cart.X < yard.X + 1; i++)
            {
                if (cart.Z < yard.Z - 5.2f) game.Player.Look(90f, 10f);
                yield return null;
            }
            yield return Shot("127_climb");
            for (int i = 0; i < 90 && cart.X < yard.X + 10; i++) yield return null;
            Assert.That(cart.Y, Is.EqualTo(yard.Y + 1f));
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return new WaitForSeconds(2f);
            yield return Tap(Key.E);
            Assert.That(siege.Riding, Is.Null);
            Look(yard + new Cell(3, 0, -1), WorldView.Centre(yard + new Cell(6, 0, -6)));
            yield return new WaitForSeconds(0.5f);
            yield return Shot("128_ramp");

            // Powder on wheels meets a brute.
            siege.Load(cart);
            siege.Shove(cart, -1f, 0f);
            brute = new Enemy(EnemyKind.Brute, new Body(World, yard + new Cell(-2, 0, -6), 0.45f, 2.2f));
            siege.Put(brute);
            Look(yard + new Cell(0, 0, 0), WorldView.Centre(yard + new Cell(0, 0, -6)));
            for (int i = 0; i < 150 && siege.Carts.Count > 0; i++)
            {
                brute.Body.MoveTo(yard + new Cell(-2, 0, -6));
                if (i == 20) yield return Shot("129_powder");
                yield return null;
            }
            Assert.That(siege.Carts, Is.Empty);
            yield return Shot("129a_blown");
            Assert.That(UnityEngine.Object.FindAnyObjectByType<SiegeView>().MachinesShown, Is.GreaterThan(20));
        }

        [UnityTest]
        public IEnumerator TheHordeLearnsAndSendsAScout()
        {
            yield return Tap(Key.Enter);
            Siege siege = game.Siege;
            siege.Teach(Way.Missiles, 2);
            siege.Teach(Way.Spikes, 1);
            Cell field = Generator.TopCell(World, World.Hearth.X + 20, World.Hearth.Z - 6);
            for (int y = 0; y < 6; y++)
            for (int z = -3; z <= 14; z++)
            for (int x = -6; x <= 6; x++) World.Set(new Cell(field.X + x, field.Y + y, field.Z + z), Block.Air);
            for (int z = -3; z <= 14; z++)
            for (int x = -6; x <= 6; x++) for (int y = 1; y < 6; y++) World.Set(new Cell(field.X + x, field.Y - y, field.Z + z), y == 1 ? Block.Grass : Block.Stone);
            int passed = Enumerable.Range(1, 60).First(p => siege.WeatherOn(p * 4 + 3) == Weather.Clear);
            game.Player.Stand(field, 0f, 4f);
            Time.captureDeltaTime = 1f / 30f;
            // The weather has its word first.
            siege.Skip((passed * 4 + 2.01f) * Siege.DayLength, passed);
            // A perk waits for every horde beaten.
            for (int i = 0; i < 60 && siege.Owed > 0; i++) yield return Settle(1f);
            yield return Settle(0.5f);
            siege.Skip((passed * 4 + 2.02f) * Siege.DayLength, passed);
            Assert.That(siege.Scout, Is.Null);
            siege.Skip((passed * 4 + 2.12f) * Siege.DayLength, passed);
            float end = Time.time + 10f;
            while (siege.Scout == null && Time.time < end) yield return null;
            Enemy scout = siege.Scout;
            Assert.That(scout, Is.Not.Null);
            yield return null;
            Assert.That(Shown("Message"), Does.StartWith("Рядом лазутчик"));
            scout.Body.MoveTo(field + new Cell(0, 0, 9));
            game.Player.Stand(field, 0f, 4f);
            yield return new WaitForSeconds(1.5f);
            Assert.That((scout.Flees, scout.Watch > 1f), Is.EqualTo((false, true)));
            yield return Shot("a0_scout");
            // Nothing is drawn meanwhile, so it takes a moment.
            for (float t = 0f; t < 32f && !scout.Flees; t += 0.05f) Hurry(siege);
            Assert.That(scout.Flees, Is.True);
            yield return new WaitForSeconds(0.3f);
            yield return Shot("a1_scout_flees");
            int iron = Run.Count(Block.Iron);
            siege.Harm(scout, 99f, Way.Blade);
            yield return null;
            yield return null;
            Assert.That(Run.Count(Block.Iron), Is.EqualTo(iron + 2));
            Assert.That(Shown("Message"), Does.StartWith("Лазутчик не вернётся"));
            Assert.That(siege.Knows(Way.Missiles), Is.EqualTo(1));
            Assert.That(Shown("Memory"), Is.EqualTo("Орда помнит: выстрелы I, шипы I"));

            siege.Teach(Way.Missiles, 2);
            foreach (Way way in new[] { Way.Walls, Way.Blade, Way.Powder }) siege.Teach(way, 1);
            siege.Begin();
            Enemy Bring(EnemyKind kind, int x, int z, float shield)
            {
                EnemyInfo info = EnemyInfo.Of(kind);
                var enemy = new Enemy(kind, new Body(World, field + new Cell(x, 0, z), info.HalfWidth, info.Height)) { Shield = shield };
                siege.Put(enemy);
                return enemy;
            }
            Enemy crawler = Bring(EnemyKind.Crawler, -1, 8, 40f), brute = Bring(EnemyKind.Brute, 1, 7, 80f);
            game.Player.Stand(field, 0f, 8f);
            yield return new WaitForSeconds(0.9f);
            Run.Rest(100f, 100f);
            yield return Shot("a2_shields");
            Run.Become(Hero.Archer);
            float health = brute.Health;
            for (int i = 0; i < 3; i++)
            {
                siege.Tick(0.8f, game.Player.Body);
                brute.Body.MoveTo(field + new Cell(0, 0, 5));
                crawler.Body.MoveTo(field + new Cell(-3, 0, 5));
                yield return null;
                siege.Strike(game.Player.Body.X, brute.MiddleY, game.Player.Body.Z, 0f, 0f, 1f);
                yield return new WaitForSeconds(0.25f);
                Run.Rest(100f, 100f);
            }
            Assert.That(brute.Shield, Is.LessThan(80f));
            Assert.That(brute.Health, Is.EqualTo(health));
            yield return Shot("a3_shield_hit");
            yield return Tap(Key.Escape);
            yield return Shot("a4_pause");
            Assert.That(UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None).Any(t => t.text.Contains("Орда помнит:") && t.text.Contains("со щитами")));
        }

        void Hurry(Siege siege)
        {
            Run.Rest(99f, 99f);
            Run.Tick(0.05f, game.Player.Feet);
            siege.Tick(0.05f, game.Player.Body);
        }

        IEnumerator StandBeside(Helper helper)
        {
            Cell place = helper.Post + new Cell(helper.Post.X > World.Hearth.X ? 2 : -2, 0, 0);
            Look(place, new Vector3(helper.X, helper.Y + 0.8f, helper.Z));
            yield return new WaitForSeconds(0.5f);
            Look(game.Player.Feet, new Vector3(helper.X, helper.Y + 0.8f, helper.Z));
            yield return new WaitForSeconds(0.2f);
        }

        void Look(Cell from, Vector3 to)
        {
            Cell top = World.IsSolid(from) || World.IsSolid(from.Up) ? Generator.TopCell(World, from.X, from.Z) : from;
            while (!World.IsSolid(top.Down)) top = top.Down;
            Vector3 way = to - new Vector3(top.X + 0.5f, top.Y + Body.EyeHeight, top.Z + 0.5f);
            game.Player.Stand(top, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg);
        }

        [UnityTest, Timeout(360000)]
        public IEnumerator TrapsAreMadeAndWork()
        {
            yield return Tap(Key.Enter);
            Siege siege = game.Siege;
            Run.Give(Block.Iron, 20);
            Run.Give(Block.Timber, 20);
            Run.Give(Block.Coal, 9);
            yield return Tap(Key.Tab);
            yield return Shot("70_recipes");
            yield return Make(Recipe.Spikes, 4);
            yield return Make(Recipe.Kegs, 2);
            yield return Make(Recipe.Turret, 3);
            yield return Tap(Key.Tab);
            Assert.That((Run.Count(Block.Spikes), Run.Count(Block.Keg), Run.Count(Block.Turret)), Is.EqualTo((12, 4, 3)));

            // Each kind is set down with its key and the right button.
            Cell h = World.Hearth;
            game.Player.Stand(h + new Cell(0, 0, -6), 180f, 40f);
            yield return null;
            foreach (Block block in new[] { Block.Spikes, Block.Keg, Block.Turret })
            {
                int had = Run.Count(block);
                game.Player.Look(180f + (int)block * 40f, 40f);
                yield return Tap((Key)((int)Key.Digit1 + Run.Bag.Find(block)));
                yield return HoldMouse(MouseButton.Right, () => Run.Count(block) < had, 1f);
                Assert.That(Run.Count(block), Is.EqualTo(had - 1), block.ToString());
            }
            Assert.That(siege.Traps.Count, Is.EqualTo(3));
            Assert.That(Shown("Prompt"), Is.EqualTo("Самострел: осталось выстрелов 40"));
            foreach (Trap trap in siege.Traps.ToArray()) World.Set(trap.Cell, Block.Air);

            for (int x = -4; x <= 4; x++) World.Set(h + new Cell(x, 0, -4), Block.Spikes);
            World.Set(h + new Cell(-3, 0, -2), Block.Turret);
            World.Set(h + new Cell(3, 0, -2), Block.Turret);
            World.Set(h + new Cell(-2, 0, -6), Block.Keg);
            World.Set(h + new Cell(2, 0, -6), Block.Keg);
            game.Player.Stand(h + new Cell(0, 0, -9), 0f, 22f);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("71_traps");

            foreach (Cell side in Cell.Sideways)
            for (int i = -5; i <= 5; i++) World.Set(h + new Cell(side.X * 5 + side.Z * i, 0, side.Z * 5 + side.X * i), Block.Spikes);
            // The turrets of the picture would shoot everyone before the spikes, so they come back later.
            World.Set(h + new Cell(-3, 0, -2), Block.Air);
            World.Set(h + new Cell(3, 0, -2), Block.Air);
            game.Player.Stand(h + new Cell(0, 0, -2), 0f, 10f);
            siege.Begin();
            Time.captureDeltaTime = 0.05f;
            bool pricked = false, blown = false, turretShot = false;
            bool armed = false, blast = false;
            Vector3 at = Vector3.zero;
            float end = Time.time + 120f;
            while (siege.Attacked && Run.State == RunState.Playing && Time.time < end)
            {
                foreach (var (what, x, y, z) in siege.Events)
                {
                    blown |= what == SiegeEvent.KegBlows;
                    turretShot |= what == SiegeEvent.HelperShoots;
                    if (what != SiegeEvent.Pricks || pricked) continue;
                    pricked = true;
                    at = new Vector3(x, y, z);
                }
                if (pricked && !armed)
                {
                    armed = true;
                    game.Player.Look(Mathf.Atan2(at.x - game.Player.Body.X, at.z - game.Player.Body.Z) * Mathf.Rad2Deg, 14f);
                    yield return null;
                    yield return Shot("72_spikes");
                    // A keg beside the one on the spikes, and turrets around the Hearth for the rest.
                    foreach (Cell side in Cell.Sideways)
                    {
                        Cell c = new Cell(Mathf.FloorToInt(at.x), h.Y, Mathf.FloorToInt(at.z)) + side;
                        if (World.Get(c) != Block.Air || !World.IsSolid(c.Down)) continue;
                        World.Set(c, Block.Keg);
                        break;
                    }
                    for (int i = -3; i <= 3; i += 2)
                    {
                        World.Set(h + new Cell(i, 0, 3), Block.Turret);
                        World.Set(h + new Cell(-3, 0, i), Block.Turret);
                        World.Set(h + new Cell(3, 0, i), Block.Turret);
                    }
                }
                if (blown && !blast)
                {
                    blast = true;
                    yield return Shot("73_blast");
                }
                yield return null;
            }
            Assert.That(siege.Beaten, Is.EqualTo(1), "the traps have won without a single blow");
            Assert.That(pricked, Is.True, "spikes");
            Assert.That(blown, Is.True, "keg");
            Assert.That(turretShot, Is.True, "turrets");
        }

        /// <summary>Real seconds: the music does not follow the game's clock.</summary>
        IEnumerator Hear(Tune tune, float most)
        {
            float end = Time.realtimeSinceStartup + most;
            while (game.Music.Conductor.Now != tune && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(game.Music.Conductor.Now, Is.EqualTo(tune));
            yield return new WaitForSecondsRealtime(1f);
            Assert.That(game.Music.Playing.isPlaying, Is.True, tune.ToString());
            Assert.That(game.Music.Playing.clip.name, Does.StartWith(tune.ToString().ToLowerInvariant()));
            Assert.That(game.Music.Playing.volume, Is.GreaterThan(0.1f));
            Assert.That(game.Music.Playing.timeSamples, Is.GreaterThan(0), "the music goes on");
        }

        [UnityTest]
        public IEnumerator MusicFollowsTheGame()
        {
            foreach (Tune tune in Enum.GetValues(typeof(Tune)))
            {
                if (tune == Tune.None) continue;
                bool fight = Conductor.IsFight(tune);
                foreach (string end in Conductor.HasTakes(tune) ? new[] { "_1", "_2" } : fight ? new[] { "", "_high" } : new[] { "" })
                {
                    var clip = Resources.Load<AudioClip>("Music/" + tune.ToString().ToLowerInvariant() + end);
                    Assert.That(clip, Is.Not.Null, tune + end);
                    Assert.That((clip.channels, clip.frequency), Is.EqualTo((2, 44100)));
                    if (fight) Assert.That(clip.samples, Is.EqualTo(tune == Tune.Siege ? 2822400 : 2257920), "whole bars, or the loop limps");
                }
            }

            yield return Hear(Tune.Menu, 5f);
            yield return Tap(Key.Enter);
            yield return Hear(Tune.Surface, 12f);
            float late = Time.realtimeSinceStartup + 20f;
            while (game.Music.Playing.volume < 1f && Time.realtimeSinceStartup < late) yield return null;
            Assert.That(game.Music.Playing.volume, Is.EqualTo(1f));
            yield return Tap(Key.Escape);
            while (game.Music.Playing.volume > 0.451f && Time.realtimeSinceStartup < late) yield return null;
            Assert.That(game.Music.Playing.volume, Is.EqualTo(0.45f).Within(0.01f), "quieter behind the menu");
            Assert.That(game.Music.Playing.isPlaying, Is.True);
            yield return Tap(Key.N);
            yield return Down(2);
            for (int i = 0; i < 10; i++) yield return Tap(Key.LeftArrow);
            Assert.That(Settings.Now.music, Is.Zero);
            Assert.That(game.Music.Playing.volume, Is.Zero);
            yield return Shot("44_music_off");
            for (int i = 0; i < 10; i++) yield return Tap(Key.RightArrow);
            yield return Tap(Key.Escape);
            yield return Tap(Key.Enter);

            // The mix adds the second part to the first, sample by sample, and goes round without a gap.
            Blend blend = game.Music.BlendOf(Tune.Siege), other = game.Music.BlendOf(Tune.Keeper);
            Assert.That((blend.Length, other.Length), Is.EqualTo((2822400, 2257920)));
            float[] Mixed(float heat)
            {
                var data = new float[2000];
                other.Rewind(heat);
                other.MoveTo(other.Length - 500);
                other.Read(data);
                return data;
            }
            float[] calm = Mixed(0f), half = Mixed(0.5f), hot = Mixed(1f);
            Assert.That(hot, Is.Not.EqualTo(calm));
            for (int i = 0; i < calm.Length; i++) Assert.That(half[i], Is.EqualTo((calm[i] + hot[i]) / 2f).Within(0.0001f));

            game.Siege.Begin();
            yield return Hear(Tune.Siege, 2f);
            Assert.That(game.Music.Playing.loop, Is.True);
            Assert.That(blend.Heat, Is.LessThan(0.3f), "nobody is near yet");
            float until = Time.realtimeSinceStartup + 90f, loudest = 0f;
            var heard = new float[1024];
            while (blend.Heat < 1f && Time.realtimeSinceStartup < until)
            {
                Run.Rest(100f, 100f);
                AudioListener.GetOutputData(heard, 0);
                loudest = Mathf.Max(loudest, heard.Max(x => Mathf.Abs(x)));
                yield return null;
            }
            TestContext.WriteLine($"Loudest sample heard: {loudest:0.00}");
            Assert.That(blend.Heat, Is.EqualTo(1f), "the second part joins when they come close");
            Assert.That(loudest, Is.InRange(0.05f, 1f));

            game.Player.Stand(World.Heart + new Cell(0, 0, -6), 0f, 2f);
            yield return Hear(Tune.Keeper, 5f);
        }

        IEnumerator Down(int times)
        {
            for (int i = 0; i < times; i++) yield return Tap(Key.DownArrow);
        }

        [UnityTest]
        public IEnumerator SettingsWorkAtOnceAndAreKept()
        {
            yield return Tap(Key.N);
            yield return Shot("40_settings");
            yield return ClickValue(1, true);
            Assert.That(Settings.Now.effects, Is.EqualTo(90), "the left arrow of the second row");
            yield return ClickValue(1, true);
            yield return ClickValue(1, false);
            Assert.That(Settings.Now.effects, Is.EqualTo(90));
            yield return ClickValue(0, false);
            Assert.That(Settings.Now.volume, Is.EqualTo(100), "already full");
            yield return Tap(Key.LeftArrow);
            Assert.That(AudioListener.volume, Is.EqualTo(0.9f).Within(0.001f));
            yield return Down(6);
            yield return Tap(Key.RightArrow);
            Assert.That(Camera.main.fieldOfView, Is.EqualTo(80f).Within(0.01f));
            yield return Down(1);
            yield return Tap(Key.RightArrow);
            Assert.That(Settings.Now.Sight, Is.EqualTo(210f));
            yield return Down(1);
            for (int i = 0; i < 9; i++) yield return Tap(Key.LeftArrow);
            Assert.That(Settings.Now.scale, Is.EqualTo(50), "stops at the end");
            yield return ClickValue(13, false);
            Assert.That(Settings.Now.Level, Is.EqualTo(Difficulty.Hard));
            Settings.Now.graphic = (int)Beauty.Low;
            yield return ClickValue(14, false);
            Assert.That(Settings.Now.Beauty, Is.EqualTo(Beauty.Middle));
            yield return Shot("44_difficulty");
            // Back to the row marked before.
            for (int i = 0; i < 6; i++) yield return Tap(Key.UpArrow);
            yield return Tap(Key.Escape);
            yield return Shot("45_heroes_hard");
            Assert.That(Time.timeScale, Is.Zero, "back at the choice of the class");
            yield return Tap(Key.Digit2);
            Assert.That(Run.Hero, Is.EqualTo(Hero.Archer));
            yield return new WaitForSeconds(3f);
            yield return Shot("41_far_half");
            Assert.That(Run.Difficulty, Is.EqualTo(Difficulty.Hard));

            // The same movement of the mouse turns further, and the other way round.
            yield return Turn(new Vector2(100f, 20f));
            float yaw = game.Player.Yaw, pitch = game.Player.Pitch;
            yield return Turn(new Vector2(100f, 20f));
            float usualYaw = game.Player.Yaw - yaw, usualPitch = game.Player.Pitch - pitch;
            Assert.That(usualPitch, Is.LessThan(0f));
            yield return Tap(Key.Escape);
            yield return Tap(Key.N);
            yield return Tap(Key.UpArrow);
            yield return Tap(Key.UpArrow);
            yield return Tap(Key.UpArrow);
            yield return Tap(Key.RightArrow);
            Assert.That(Settings.Now.invert, Is.True);
            yield return Tap(Key.UpArrow);
            for (int i = 0; i < 10; i++) yield return Tap(Key.RightArrow);
            Assert.That(Settings.Now.mouse, Is.EqualTo(200));
            yield return Shot("42_changed");
            yield return Tap(Key.N);
            yield return Shot("43_back_to_pause");
            yield return Tap(Key.Enter);
            yaw = game.Player.Yaw;
            pitch = game.Player.Pitch;
            yield return Turn(new Vector2(100f, 20f));
            Assert.That(game.Player.Yaw - yaw, Is.EqualTo(usualYaw * 2f).Within(0.01f));
            Assert.That(game.Player.Pitch - pitch, Is.EqualTo(-usualPitch * 2f).Within(0.01f));

            yield return Tap(Key.Escape);
            yield return Reload();
            Assert.That((Settings.Now.volume, Settings.Now.view, Settings.Now.mouse, Settings.Now.invert), Is.EqualTo((90, 80, 200, true)));
            Assert.That(Camera.main.fieldOfView, Is.EqualTo(80f).Within(0.01f));
            yield return Tap(Key.N);
            yield return Tap(Key.Backspace);
            Assert.That((Settings.Now.volume, Settings.Now.view, Settings.Now.mouse), Is.EqualTo((100, 75, 100)));

            File.WriteAllText(Path.Combine(saves, "settings.json"), "{\"mouse\": 99999, \"distance\": -4}");
            yield return Reload();
            Assert.That((Settings.Now.mouse, Settings.Now.distance), Is.EqualTo((300, 0)));
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("settings"));
            File.WriteAllText(Path.Combine(saves, "settings.json"), "{ broken");
            yield return Reload();
            Assert.That(Settings.Now.mouse, Is.EqualTo(100));
        }

        IEnumerator ClickValue(int row, bool left)
        {
            Text words = UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None).Where(t => t.name == "Value")
                .OrderByDescending(t => t.transform.position.y).ElementAt(row);
            var corners = new Vector3[4];
            words.rectTransform.GetWorldCorners(corners);
            float width = words.preferredWidth * words.canvas.scaleFactor;
            var at = new Vector2(corners[2].x - (left ? width - 4f : 4f), (corners[0].y + corners[2].y) / 2f);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return null;
        }

        IEnumerator Turn(Vector2 by)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { delta = by });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
        }

        IEnumerator StartRich(int shards)
        {
            var legacy = new Legacy();
            legacy.Finish(shards, false);
            new LegacySlot(saves).Write(legacy);
            yield return Reload();
        }

        [UnityTest]
        public IEnumerator ShardsOpenTheSapperAndDeathPays()
        {
            yield return Shot("30_heroes");
            yield return Tap(Key.Digit4);
            Assert.That(Time.timeScale, Is.Zero, "the sapper is closed, so the shop opens");
            yield return Tap(Key.Enter);
            Assert.That(game.Legacy.Level(Unlock.Sapper), Is.Zero);
            yield return Shot("31_poor");

            yield return StartRich(200);
            yield return Tap(Key.O);
            yield return Tap(Key.Enter);
            Assert.That(game.Legacy.Open(Hero.Sapper), Is.True);
            for (int i = 0; i < (int)Unlock.Toughness; i++) yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter);
            Assert.That(game.Legacy.Level(Unlock.Toughness), Is.EqualTo(1));
            Assert.That(game.Legacy.Shards, Is.EqualTo(120));
            yield return Shot("32_shop");
            Assert.That(new LegacySlot(saves).Read(out _).Shards, Is.EqualTo(120), "kept on disk at once");
            yield return Tap(Key.Escape);
            yield return Tap(Key.Digit4);
            Assert.That((Run.Hero, Run.HealthLimit, Time.timeScale), Is.EqualTo((Hero.Sapper, 110f, 1f)));

            // A hall of stone deep below, and a charge into its wall.
            var feet = new Cell(60, 70, 60);
            for (int x = -6; x <= 6; x++)
            for (int y = -4; y <= 6; y++)
            for (int z = -4; z <= 12; z++)
                World.Set(feet + new Cell(x, y, z), Mathf.Abs(x) < 3 && y >= 0 && y < 4 && z > -3 && z < 6 ? Block.Air : Block.Stone);
            game.Player.Stand(feet, 0f, 0f);
            Time.captureDeltaTime = 1f / 60f;
            yield return null;
            yield return Tap(Key.Q);
            Assert.That(game.Siege.Missiles.Count, Is.EqualTo(1));
            for (int i = 0; i < 6; i++) yield return null;
            yield return Shot("33_charge");
            float end = Time.time + 3f;
            while (game.Siege.Missiles.Count > 0 && Time.time < end) yield return null;
            Assert.That(Run.Count(Block.Stone), Is.GreaterThan(10));
            for (int i = 0; i < 40; i++) yield return null;
            yield return Shot("34_dug");

            Run.Lose();
            yield return null;
            yield return null;
            yield return Shot("35_paid");
            Legacy after = new LegacySlot(saves).Read(out _);
            Assert.That(after.Shards, Is.GreaterThan(120));
            Assert.That(after.Runs, Is.EqualTo(1), "the world goes on");
            Assert.That(new SaveSlot(saves).Read(out _).Run.Pack.HasValue, Is.True, "death cannot be undone by quitting");
            Assert.That(game.Player.Feet, Is.EqualTo(Generator.SpawnCell(World)));
            yield return Tap(Key.Enter);
            Assert.That((Run.State, Time.timeScale), Is.EqualTo((RunState.Playing, 1f)));
        }

        [UnityTest]
        public IEnumerator SecondWeaponsAreChosenAndStrike()
        {
            yield return StartRich(1000);
            foreach (var (key, hero, unlock) in new[] { (Key.Digit1, Hero.Warrior, Unlock.Hammer), (Key.Digit2, Hero.Archer, Unlock.Crossbow), (Key.Digit3, Hero.Mage, Unlock.Wand) })
            {
                Legacy legacy = new LegacySlot(saves).Read(out _);
                legacy.Buy(unlock);
                legacy.Buy(Unlock.IronWeapon);
                new LegacySlot(saves).Write(legacy);
                yield return Reload();
                yield return Tap(key);
                Assert.That(Time.timeScale, Is.Zero, "now the weapon");
                if (hero == Hero.Warrior) yield return Shot("36_weapons");
                yield return Tap(Key.Digit2);
                Assert.That((Run.Hero, Run.Second, Run.WeaponTier), Is.EqualTo((hero, true, 1)));
                Hold(Block.Weapon);
                game.Siege.Begin();
                for (int i = 0; i < 900 && game.Siege.Enemies.Count < 1; i++) game.Siege.Tick(1f / 30f, game.Player.Body);
                Cell stand = World.Hearth + new Cell(4, 0, -8);
                game.Player.Stand(stand, 0f, 0f);
                Enemy enemy = game.Siege.Enemies[0];
                enemy.Body.MoveTo(stand + new Cell(0, 0, hero == Hero.Warrior ? 2 : 6));
                Time.captureDeltaTime = 1f / 60f;
                LookAt(enemy);
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                for (int i = 0; i < (hero == Hero.Warrior ? 4 : 7); i++) yield return null;
                yield return Shot("37_" + unlock);
                float end = Time.time + 3f;
                while (enemy.Health >= enemy.Info.Health && Time.time < end)
                {
                    LookAt(enemy);
                    yield return null;
                }
                InputSystem.QueueStateEvent(mouse, new MouseState());
                Assert.That(enemy.Health, Is.LessThan(enemy.Info.Health));
                yield return null;
                Time.captureDeltaTime = 0f;
            }
        }

        [UnityTest]
        public IEnumerator TheRichestPictureIsDrawn()
        {
            foreach (string name in new[] { "Blocks", "VertexColour", "Plants", "Dome", "Sky", "Cracks", "Water", "Glass", "Horizon", "Shafts" })
                Assert.That(Resources.Load<Shader>("Shaders/" + name).isSupported, Is.True, name);
            Settings.Now.graphic = (int)Beauty.High;
            Settings.Now.lesson = Lessons.Count;
            Settings.Now.Keep(saves);
            yield return Reload();
            Assert.That(Settings.Now.Beauty, Is.EqualTo(Beauty.High));
            yield return Tap(Key.Enter);
            int clear = Enumerable.Range(2, 200).First(day => day % Siege.DaysPerWave != 0 && game.Siege.WeatherOn(day) == Weather.Clear);
            void GoTo(float part) => game.Siege.Skip((clear - 1 + part) * Siege.DayLength);
            Time.captureDeltaTime = 0.2f;

            GoTo(0.2f);
            game.Player.Stand(Generator.TopCell(World, World.Hearth.X + 9, World.Hearth.Z - 9), -45f, 6f);
            yield return Settle(4f);
            Assert.That(UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Count(r => r.name == "Plants" && r.enabled), Is.GreaterThan(3));
            Light sun = UnityEngine.Object.FindAnyObjectByType<Light>();
            Assert.That((sun.enabled, sun.shadows), Is.EqualTo((true, LightShadows.Soft)));
            yield return Shot("70_morning");

            Cell field = Generator.TopCell(World, World.Hearth.X + 22, World.Hearth.Z + 4);
            GoTo(0.33f);
            game.Player.Stand(field, 60f, 12f);
            yield return Settle(4f);
            yield return Shot("71_noon");
            GoTo(0.585f);
            game.Player.Stand(field, -80f, 2f);
            yield return Settle(4f);
            yield return Shot("72_evening");

            Cell stand = Generator.TopCell(World, World.Hearth.X, World.Hearth.Z - 6);
            World.Set(Generator.TopCell(World, stand.X - 3, stand.Z + 5), Block.Torch);
            GoTo(0.8f);
            game.Player.Stand(stand, 0f, 12f);
            yield return Settle(3f);
            yield return Shot("73_night");

            // One room in each layer below, with a torch and a bit of everything on the wall.
            game.Siege.Skip(10f);
            foreach (Layer layer in new[] { Layer.Stone, Layer.Crystal, Layer.Ember })
            {
                int y = Enumerable.Range(1, World.SizeY).Select(n => World.SizeY - n).First(n => Generator.LayerAt(World, n) == layer) - 8;
                var room = new Cell(World.Hearth.X, y, World.Hearth.Z);
                // A firm roof: nothing may fall into the picture.
                for (int i = -1; i < 8; i++)
                for (int k = -1; k < 9; k++) World.Set(room + new Cell(i, 4, k), Block.Vault);
                Hollow(room, 7, 4, 8);
                Block[] shown = { Block.Coal, Block.Iron, Block.Crystal, Block.Support, Block.Timber, Block.Vault, Block.Chest };
                for (int i = 0; i < shown.Length; i++) World.Set(room + new Cell(i, i % 2, 8), shown[i]);
                World.Set(room + new Cell(2, 0, 5), Block.Torch);
                game.Player.Stand(room + new Cell(3, 0, 1), 0f, 6f);
                yield return Settle(3f);
                Assert.That(sun.enabled, Is.False, "no sun below");
                yield return Shot("74_" + layer);
                if (layer != Layer.Stone) continue;
                game.Player.Stand(room + new Cell(1, 0, 6), 0f, 20f);
                yield return Settle(1f);
                yield return Shot("75_near");
            }
        }

        [UnityTest]
        public IEnumerator EveryKindOfEnemyIsDrawn()
        {
            yield return Tap(Key.Enter);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            double worst = 0;
            var kinds = new[] { EnemyKind.Crawler, EnemyKind.Spitter, EnemyKind.Brute, EnemyKind.Blaster, EnemyKind.Flyer };
            // Skip ahead to the third wave, which has all kinds. Nothing is drawn meanwhile.
            for (int wave = 0; wave < 3; wave++)
            {
                game.Siege.Begin();
                Body me = game.Player.Body;
                bool All() => kinds.All(kind => game.Siege.Enemies.Any(e => e.Kind == kind));
                for (int i = 0; i < 6000 && game.Siege.Attacked && !(wave == 2 && All()); i++)
                {
                    watch.Restart();
                    game.Siege.Tick(1f / 30f, me);
                    worst = Math.Max(worst, watch.Elapsed.TotalMilliseconds);
                    Run.Rest(100f, 0f);
                    if (wave == 2) continue;
                    if (game.Siege.Enemies.Count == 0) continue;
                    // Strike from right above someone's head.
                    Enemy enemy = game.Siege.Enemies[0];
                    game.Siege.Strike(enemy.Body.X, enemy.MiddleY + 1f, enemy.Body.Z, 0f, -1f, 0f);
                }
            }
            TestContext.WriteLine($"Worst siege tick: {worst:0.0} ms");
            Assert.That(Run.State, Is.EqualTo(RunState.Playing), $"wave {game.Siege.Beaten}");
            Cell stand = World.Hearth + new Cell(0, 0, -8);
            int place = -2;
            foreach (EnemyKind kind in kinds)
                game.Siege.Enemies.First(e => e.Kind == kind).Body.MoveTo(stand + new Cell(place++ * 2, kind == EnemyKind.Flyer ? 1 : 0, 4));
            game.Player.Stand(stand, 0f, 8f);
            yield return null;
            yield return Shot("18_kinds");

            // One by one from close by, while the others wait far away.
            foreach (EnemyKind kind in kinds)
            {
                foreach (Enemy other in game.Siege.Enemies) other.Body.MoveTo(stand + new Cell(0, 0, -14));
                game.Siege.Enemies.First(e => e.Kind == kind).Body.MoveTo(stand + new Cell(0, kind == EnemyKind.Flyer ? 1 : 0, 3));
                game.Player.Stand(stand, 0f, 12f);
                Run.Rest(100f, 0f);
                yield return null;
                yield return null;
                yield return Shot("18_" + kind);
            }

            // Whoever is beaten falls down, lies for a moment and is gone.
            var siegeView = UnityEngine.Object.FindFirstObjectByType<SiegeView>();
            int spot = -1;
            var victims = new[] { EnemyKind.Crawler, EnemyKind.Spitter, EnemyKind.Brute }.Select(kind => game.Siege.Enemies.First(e => e.Kind == kind)).ToList();
            foreach (Enemy victim in victims)
            {
                for (int i = 0; i < 400 && game.Siege.Enemies.Contains(victim); i++)
                {
                    // Blasters go off next to others, so they are kept apart.
                    foreach (Enemy other in game.Siege.Enemies) other.Body.MoveTo(stand + new Cell(0, other.Kind == EnemyKind.Blaster ? 12 : 0, -14));
                    victim.Body.MoveTo(stand + new Cell(spot * 2, 0, 4));
                    game.Siege.Strike(victim.Body.X, victim.MiddleY + 1f, victim.Body.Z, 0f, -1f, 0f);
                    game.Siege.Tick(1f / 30f, Rested());
                }
                Assert.That(game.Siege.Enemies, Has.No.Member(victim));
                spot++;
            }
            Body Rested() { Run.Rest(100f, 0f); return game.Player.Body; }
            game.Player.Stand(stand, 0f, 12f);
            yield return null;
            // A blow may well take a neighbour along.
            int falling = siegeView.Falling;
            Assert.That(falling, Is.AtLeast(3));
            yield return Shot("18_falling");
            float until = Time.time + 1f;
            while (Time.time < until) yield return null;
            yield return Shot("18_lying");
            // Whoever is on bones lies for three seconds before he sinks. A slow picture must not hold him up.
            Time.captureDeltaTime = 0.1f;
            until = Time.time + 5f;
            while (Time.time < until && siegeView.Falling >= falling) { Run.Rest(100f, 0f); yield return null; }
            Assert.That(siegeView.Falling, Is.LessThan(falling));
        }

        [UnityTest]
        public IEnumerator FlyersDiveAndBlastersOpenWalls()
        {
            yield return Tap(Key.Enter);
            Cell h = World.Hearth;
            // Third siege: skip the first two. Nothing is drawn meanwhile.
            Body me = game.Player.Body;
            for (int wave = 0; wave < 2; wave++)
            {
                game.Siege.Begin();
                for (int i = 0; i < 9000 && game.Siege.Attacked; i++)
                {
                    game.Siege.Tick(1f / 30f, me);
                    Run.Rest(100f, 0f);
                    if (game.Siege.Enemies.Count == 0) continue;
                    Enemy enemy = game.Siege.Enemies[0];
                    game.Siege.Strike(enemy.Body.X, enemy.MiddleY + 1f, enemy.Body.Z, 0f, -1f, 0f);
                }
            }
            Assert.That(game.Siege.Beaten, Is.EqualTo(2));
            for (int y = 0; y < 2; y++)
            for (int z = -4; z <= 4; z++)
            for (int x = -4; x <= 4; x++)
                if (Math.Max(Math.Abs(x), Math.Abs(z)) == 4) World.Set(h + new Cell(x, y, z), Block.Stone);
            int Walls() => Enumerable.Range(0, 162).Count(i => World.Get(h + new Cell(i % 9 - 4, i / 81, i / 9 % 9 - 4)) == Block.Stone);
            game.Siege.Begin();
            bool Has(EnemyKind kind) => game.Siege.Enemies.Any(e => e.Kind == kind);
            for (int i = 0; i < 6000 && !(Has(EnemyKind.Flyer) && Has(EnemyKind.Blaster)); i++)
            {
                Run.Rest(100f, 0f);
                // Whoever comes first waits far away for the other.
                foreach (Enemy early in game.Siege.Enemies) early.Body.MoveTo(Generator.TopCell(World, h.X, h.Z + 30));
                game.Siege.Tick(1f / 30f, me);
            }
            Enemy blaster = game.Siege.Enemies.First(e => e.Kind == EnemyKind.Blaster), flyer = game.Siege.Enemies.First(e => e.Kind == EnemyKind.Flyer);
            foreach (Enemy other in game.Siege.Enemies.Where(e => e != blaster && e != flyer)) other.Health = 0f;
            int walls = Walls();
            game.Player.Stand(h + new Cell(0, 0, -2), 0f, 4f);
            blaster.Body.MoveTo(h + new Cell(0, 0, 14));
            flyer.Body.MoveTo(h + new Cell(2, 4, 3));
            Time.captureDeltaTime = 1f / 30f;
            bool dived = false, lit = false;
            float end = Time.time + 30f;
            while (Time.time < end && !(dived && blaster.Health <= 0f))
            {
                Run.Rest(100f, 0f);
                yield return null;
                if (flyer.Diving && !dived)
                {
                    dived = true;
                    me = game.Player.Body;
                    game.Player.Stand(game.Player.Feet, Mathf.Atan2(flyer.Body.X - me.X, flyer.Body.Z - me.Z) * Mathf.Rad2Deg,
                        -Mathf.Atan2(flyer.MiddleY - me.Y - Body.EyeHeight, Vector2.Distance(new Vector2(flyer.Body.X, flyer.Body.Z), new Vector2(me.X, me.Z))) * Mathf.Rad2Deg);
                    yield return null;
                    yield return Shot("35_flyer");
                }
                if (blaster.Fuse < 0.6f && !lit)
                {
                    lit = true;
                    float bx = blaster.Body.X, bz = blaster.Body.Z;
                    game.Player.Stand(new Cell(Mathf.FloorToInt(bx) + 2, h.Y, Mathf.FloorToInt(bz) + 2), 0f, 0f);
                    me = game.Player.Body;
                    game.Player.Stand(game.Player.Feet, Mathf.Atan2(bx - me.X, bz - me.Z) * Mathf.Rad2Deg, 18f);
                    yield return null;
                    yield return Shot("36_blaster");
                }
            }
            Assert.That((dived, lit), Is.EqualTo((true, true)));
            Assert.That(Walls(), Is.LessThan(walls - 3));
            yield return null;
            yield return Shot("37_breach");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator WeatherAndNightCome()
        {
            yield return Tap(Key.Enter);
            Cell field = Generator.TopCell(World, World.Hearth.X + 20, World.Hearth.Z - 6);
            int DayOf(Weather weather) => Enumerable.Range(2, 200).First(day => day % Siege.DaysPerWave != 0 && game.Siege.WeatherOn(day) == weather);
            void GoTo(int day, float part) => game.Siege.Skip((day - 1 + part) * Siege.DayLength);
            Time.captureDeltaTime = 1f / 30f;
            var sky = UnityEngine.Object.FindAnyObjectByType<SkyView>();

            GoTo(DayOf(Weather.Clear), 0.15f);
            game.Player.Stand(field, 90f, -28f);
            yield return Settle(6f);
            Assert.That((sky.Rain, sky.Mist, sky.Open, sky.Drops), Is.EqualTo((0f, 0f, 1f, 0)));
            yield return Shot("60_sun");

            Cell torch = Generator.TopCell(World, field.X, field.Z + 4);
            World.Set(torch, Block.Torch);
            GoTo(DayOf(Weather.Rain), 0.15f);
            game.Player.Stand(field, 0f, 4f);
            yield return Settle(6f);
            Assert.That(sky.Rain, Is.EqualTo(1f));
            Assert.That(sky.Drops, Is.GreaterThan(100));
            Assert.That(World.Get(torch), Is.EqualTo(Block.Air), "the rain has put it out");
            yield return Shot("61_rain");

            // Under a roof nothing falls on the head.
            World.Set(field.Up.Up.Up, Block.Stone);
            GoTo(DayOf(Weather.Fog), 0.15f);
            yield return Settle(6f);
            Assert.That((sky.Rain, sky.Mist), Is.EqualTo((0f, 1f)));
            yield return Shot("62_fog");
            World.Set(field.Up.Up.Up, Block.Air);

            int night = Enumerable.Range(2, 200).First(day => day % Siege.DaysPerWave != 3 && day % Siege.DaysPerWave != 0 && game.Siege.WeatherOn(day) == Weather.Clear);
            GoTo(night, 0.8f);
            game.Player.Stand(field, 0f, -52f);
            yield return Settle(6f);
            Assert.That(game.Siege.Night, Is.True);
            yield return Shot("63_moon");
            GoTo(night, 0.8f);
            float end = Time.time + 25f;
            while (Time.time < end && game.Siege.Enemies.Count == 0)
            {
                Run.Rest(100f, 100f);
                yield return Settle(0f);
            }
            Enemy shade = game.Siege.Enemies.First(e => e.Kind == EnemyKind.Shade);
            Cell near = Generator.TopCell(World, field.X, field.Z + 4);
            shade.Body.MoveTo(near);
            game.Player.Stand(field, 0f, 6f);
            yield return null;
            yield return null;
            yield return Shot("64_shade");

            // By a torch it burns.
            World.Set(Generator.TopCell(World, field.X + 1, field.Z), Block.Torch);
            end = Time.time + 12f;
            while (Time.time < end && shade.Health > 0f)
            {
                Run.Rest(100f, 100f);
                yield return Settle(0f);
            }
            Assert.That((shade.Health <= 0f, shade.Burnt), Is.EqualTo((true, true)));

            int wave = Enumerable.Range(1, 100).First(n => game.Siege.WeatherOn(n * Siege.DaysPerWave) == Weather.Fog);
            game.Siege.Skip(0f, wave - 1);
            game.Siege.Begin();
            game.Player.Stand(World.Hearth + new Cell(0, 0, -3), 0f, 0f);
            yield return Settle(6f);
            Assert.That(sky.Mist, Is.EqualTo(1f));
            yield return Shot("65_siege_in_fog");
        }

        /// <summary>Lets time pass, taking the first of whatever cards are offered: they stop the clock.</summary>
        IEnumerator Settle(float seconds)
        {
            float end = Time.time + seconds;
            for (int i = 0; i < 3000 && (Time.time < end || Time.timeScale == 0f || seconds == 0f); i++)
            {
                if (Time.timeScale == 0f) yield return Tap(Key.Digit1);
                else yield return null;
                if (seconds == 0f && Time.timeScale > 0f) break;
            }
        }

        [UnityTest]
        public IEnumerator TheHeartIsTakenAndLifeGoesOn()
        {
            yield return Tap(Key.Enter);
            Cell heart = World.Heart;
            game.Player.Stand(heart + new Cell(0, 0, -6), 0f, 2f);
            Time.captureDeltaTime = 1f / 30f;
            yield return new WaitForSeconds(0.2f);
            Assert.That(game.Siege.Keeper, Is.Not.Null);
            float end = Time.time + 60f;
            var seen = new System.Collections.Generic.HashSet<string>();
            while (!Run.HeartFree && Time.time < end)
            {
                Run.Rest(100f, 100f);
                Enemy keeper = game.Siege.Keeper;
                Body me = game.Player.Body;
                float x = keeper.Body.X - me.X, z = keeper.Body.Z - me.Z;
                game.Player.Look(Mathf.Atan2(x, z) * Mathf.Rad2Deg, 0f);
                string act = game.Siege.Act + (game.Siege.Stage == 3 ? "3" : "");
                bool rocks = game.Siege.Stage == 3 && game.Siege.Shots.Any(s => s.Falls && s.Y < heart.Y + 5);
                if (rocks) act = "Rocks";
                if ((game.Siege.ActPart > (act.StartsWith("Charge") ? 0.05f : 0.7f) || rocks) && x * x + z * z > 9f && act is "Rise" or "RaiseArms" or "LiftRock" or "Charge" or "Rocks" && seen.Add(act))
                    yield return Shot("9_" + act);
                // On to the next stage once this one has been seen; the rules tests play the whole fight.
                float whole = keeper.Info.Health;
                if (game.Siege.Stage == 1 && seen.Contains("LiftRock")) keeper.Health = whole * 0.6f;
                if (game.Siege.Stage == 2 && seen.Contains("Charge")) keeper.Health = whole * 0.3f;
                if (seen.Contains("Rocks")) keeper.Health = Mathf.Min(keeper.Health, 5f);
                game.Siege.Strike(keeper.Body.X, keeper.MiddleY, keeper.Body.Z - 2f, 0f, 0f, 1f);
                if (x * x + z * z < 20f && game.Siege.Act == KeeperAct.Walk)
                    game.Player.Stand(heart + new Cell(keeper.Body.X > heart.X ? -6 : 6, 0, keeper.Body.Z > heart.Z ? -5 : 5), 0f, 0f);
                yield return null;
            }
            Assert.That(Run.HeartFree, Is.True);
            Assert.That(seen, Is.SupersetOf(new[] { "Rise", "LiftRock", "Charge", "Rocks" }));
            Time.captureDeltaTime = 0f;
            game.Player.Stand(heart + new Cell(0, 0, -2), 0f, 20f);
            yield return new WaitForSeconds(1f);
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

            yield return HoldMouse(MouseButton.Left, () => Run.HasHeart, 6f);
            Assert.That((Run.HasHeart, Run.State, Time.timeScale), Is.EqualTo((true, RunState.Playing, 0f)));
            yield return Shot("10_won");
            Assert.That((game.Legacy.Wins, game.Legacy.Shards), Is.EqualTo((0, Legacy.Worth(0, Generator.Ground(World) - World.Heart.Y, true, true))));
            int shards = game.Legacy.Shards;
            yield return Tap(Key.Enter);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "life goes on");
            yield return Tap(Key.Escape);
            Run first = Run;
            yield return Tap(Key.R);
            SceneManager.sceneLoaded += Seed;
            yield return Tap(Key.R);
            yield return null;
            SceneManager.sceneLoaded -= Seed;
            Assert.That(game.Run, Is.Not.SameAs(first));
            Assert.That((game.Legacy.Wins, game.Legacy.Shards), Is.EqualTo((1, shards)), "nothing is paid twice");
            Assert.That(game.Run.State, Is.EqualTo(RunState.Playing));
        }
    }
}
