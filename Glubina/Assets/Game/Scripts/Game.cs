using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Glubina.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace Glubina
{
    /// <summary>Owns one world: builds it, advances it, and shows the title, pause and end screens.</summary>
    public sealed partial class Game : MonoBehaviour
    {
        const float SaveEvery = 30f;

        [Tooltip("0 picks a new mine every time.")]
        [SerializeField] int seed;

        Run run;
        Siege siege;
        WorldView view;
        SiegeView siegeView;
        Task writing;
        float lastWarning = float.MaxValue;
        Sounds sounds;
        Player player;
        Hud hud;
        Seasons season;
        bool playing, warnedOil, warnedDark, warnedFood, toldGrowth, warnedLoud;
        bool toldGas, toldWater, toldSwim, toldShield, toldDuel, toldParry, wasUnder, warnedBreath, toldFlood;
        float strokeIn, laterIn;
        string later;
        AudioLowPassFilter muffle;
        /// <summary>New kinds of enemies already explained since the game was started.</summary>
        readonly HashSet<EnemyKind> met = new HashSet<EnemyKind>();
        const float MeetingReach = 18f;
        float nextMeeting;
        int toldDay = 1;
        bool toldNight;
        SkyView skyView;
        Look look;
        bool sureAboutNew;
        float deepest, time, saveIn = SaveEvery;
        SaveSlot slot;
        LegacySlot legacySlot;
        WardrobeSlot wardrobeSlot;
        Wardrobe wardrobe;
        /// <summary>The editor of the person is open; what comes after it.</summary>
        bool dressing;
        Action dressed, undressed;
        Legacy legacy;
        bool shopping, setting, legacyKept = true;
        int row;
        string trouble = "";
        string shownHeading, shownText;
        Press[] shownPresses;
        bool shownControls;
        /// <summary>The key whose button on the screen has just been clicked.</summary>
        Key clicked;
        /// <summary>How long new land may hold up one picture.</summary>
        const float LoadMilliseconds = 2f;
        Camera eye;
        SettingsScreen settings;
        Lessons lessons;
        string perkTitle;
        bool canLeave;
        int leaving;
        Action<int> pick;
        int marked, choices;
        float cardsShown, perkIn;

        internal int Seed { set => seed = value; }
        /// <summary>Most tests need a small world with edges, the kind that old saves hold.</summary>
        internal bool Small;
        /// <summary>Most tests have no time to dress up.</summary>
        internal static bool AsTheyAre;
        internal Dresser Dresser => hud.Dresser;
        /// <summary>Tests point this elsewhere, so they never touch the player's own save.</summary>
        internal static string SaveFolder;
        static string Folder => SaveFolder ?? Application.persistentDataPath;
        internal Run Run => run;
        internal Siege Siege => siege;
        internal Player Player => player;
        internal WorldView View => view;
        internal SiegeView SiegeView => siegeView;
        internal Music Music { get; private set; }
        internal Legacy Legacy => legacy;

        void Start()
        {
            Settings.Load(Folder);
            slot = new SaveSlot(Folder);
            ReadLegacy();
            ReadWardrobe();
            string problem = null;
            Save save = BuildArena() ? null : slot.Read(out problem);
            if (problem != null) Debug.LogWarning("Could not read a save. " + problem);
            if (save == null && run == null)
            {
                int used = seed != 0 ? seed : Random.Range(1, 1000000);
                if (Small) run = new Run(Generator.Create(used));
                else
                {
                    var world = new World(new Land(used));
                    world.Streaming.Need(world.Hearth, Streaming.HomeReach + 1);
                    run = new Run(world);
                }
                siege = new Siege(run);
                Hud.Fights = siege;
            }
            else if (save != null)
            {
                run = save.Run;
                siege = save.Siege;
            }
            eye = Camera.main;
            if (!eye)
            {
                eye = new GameObject("Camera").AddComponent<Camera>();
                eye.tag = "MainCamera";
            }
            if (!FindAnyObjectByType<AudioListener>()) eye.gameObject.AddComponent<AudioListener>();
            muffle = FindAnyObjectByType<AudioListener>().gameObject.AddComponent<AudioLowPassFilter>();
            muffle.cutoffFrequency = 650f;
            muffle.enabled = false;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.nearClipPlane = 0.05f;
            eye.farClipPlane = run.World.Endless ? 1800f : 260f;

            view = new GameObject("World").AddComponent<WorldView>();
            sounds = new GameObject("Sounds").AddComponent<Sounds>();
            Music = new GameObject("Music").AddComponent<Music>();
            hud = new GameObject("Hud").AddComponent<Hud>();
            player = new GameObject("Player").AddComponent<Player>();
            view.Sound = (sound, at, loud) => sounds.Play(sound, at, loud);
            view.Show(run);
            hud.Show(run, sounds);
            hud.Dresser.Begin(sounds);
            settings = new SettingsScreen(hud);
            Settings.Now.Apply(eye);
            Teach();
            siegeView = new GameObject("Siege").AddComponent<SiegeView>();
            siegeView.Show(run, siege, view);
            look = new GameObject("Look").AddComponent<Look>();
            skyView = new GameObject("Sky").AddComponent<SkyView>();
            skyView.Show(run, siege);
            Body body = save != null ? save.Body : new Body(run.World, Generator.SpawnCell(run.World));
            player.Begin(run, siege, view, sounds, hud, eye, body, save?.Yaw ?? 0f, save?.Pitch ?? 0f);
            hud.Bags.Person = player.Person;
            deepest = save?.Deepest ?? player.Feet.Y;
            time = save?.Time ?? 0f;
            Pause(true);
            if (InArena)
            {
                // Something has begun: nothing may be bought here any more.
                time = 1f;
                player.Dress();
                OfferRival();
                return;
            }
            if (save != null)
            {
                ShowScreen("Глубина", "Выживай: ищи еду, копай, строй дом. Каждый четвёртый день тебя находит орда.\n" +
                    "Горн — твой дом: лечит, наполняет лампу, возвращает после смерти. Его можно забрать с собой и поставить где угодно.\n\n" +
                    $"<color=#edc275>{Hud.Name(run.Hero)}: {Progress()}</color>", true, Resume, Mirror, ToArena, Anew, Tune, Leave);
                return;
            }
            if (problem != null) trouble += "Прошлое сохранение не открылось: оно от старой версии или повреждено.\n";
            OfferHero();
        }

        static readonly Press Resume = new Press(Key.Enter, "Enter", "Продолжить"), Anew = new Press(Key.R, "R", "Новый мир"), Tune = new Press(Key.N, "N", "Настройки"),
            Mirror = new Press(Key.C, "C", "Изменить внешность"), Leave = new Press(Key.Q, "Q", "Выйти из игры");

        void ReadLegacy()
        {
            legacySlot = new LegacySlot(Folder);
            legacy = legacySlot.Read(out string problem);
            if (problem != null) Debug.LogWarning("Could not read the unlocks. " + problem);
            if (legacy != null) return;
            legacy = new Legacy();
            if (problem == null) return;
            trouble = "Файл открытий не читается, осколки начинаются с нуля. Рядом с ним лежит копия.\n";
            try
            {
                legacySlot.SetAside();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not copy the unlocks. " + e.Message);
            }
        }

        bool KeepLegacy()
        {
            try
            {
                legacySlot.Write(legacy.ToBytes());
                legacyKept = true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not save the unlocks. " + e.Message);
                legacyKept = false;
            }
            return legacyKept;
        }

        void OfferHero()
        {
            Pause(true);
            var heroes = new Choice[4];
            for (int i = 0; i < heroes.Length; i++)
            {
                var hero = (Hero)i;
                heroes[i] = legacy.Open(hero) ? new Choice(Hud.Glyph(hero), Hud.Name(hero), Hud.About(hero))
                    : new Choice("locked", Hud.Name(hero), $"Закрыт: {Hud.Shards(legacy.Price(Unlock.Sapper) ?? 0)}\n\n" + Hud.Describe(Unlock.Sapper).text, true);
            }
            Offer("Глубина", trouble + "Выживай: ищи еду, копай, строй дом. Каждый четвёртый день тебя находит орда.\nНа самом дне лежит Сердце, его стережёт Хранитель. Выбери героя:",
                heroes, "", chosen =>
                {
                    var hero = (Hero)chosen;
                    if (!legacy.Open(hero)) OpenShop((int)Unlock.Sapper);
                    else if (legacy.HasSecond(hero)) OfferWeapon(hero);
                    else Begin(hero, false);
                }, presses: new[] { new Press(Key.O, "O", $"Открытия: {Hud.Shards(legacy.Shards)}"), new Press(Key.N, "N", $"Настройки, сложность: {Hud.Name(Settings.Now.Level).ToLowerInvariant()}"), ToArena }, controls: true);
        }

        void OfferWeapon(Hero hero)
        {
            Pause(true);
            var weapons = Hud.Weapons(hero);
            string second = hero == Hero.Archer ? "crossbow" : hero == Hero.Mage ? "wand" : "hammer";
            Offer(Hud.Name(hero), "Выбери оружие:", new[] { new Choice(hero == Hero.Warrior ? "longblade" : Hud.Glyph(hero), weapons[0].title, weapons[0].text), new Choice(second, weapons[1].title, weapons[1].text) }, "",
                chosen => Begin(hero, chosen == 1));
        }

        /// <summary>Before the run begins the player chooses who it is that goes down there.</summary>
        void Begin(Hero hero, bool second)
        {
            if (AsTheyAre)
            {
                run.Begin(hero, second, legacy);
                player.Dress();
                return;
            }
            Pause(true);
            DressUp(wardrobe.Last ?? ReadyLooks.Of(hero), () =>
            {
                Pause(false);
                run.Begin(hero, second, legacy);
            }, OfferHero);
            if (wardrobe.Last != null) hud.Dresser.Say($"Это твой прошлый образ. Наряд героя «{Hud.Name(hero)}» есть на странице «Образы»");
        }

        void ReadWardrobe()
        {
            wardrobeSlot = new WardrobeSlot(Folder);
            wardrobe = wardrobeSlot.Read(out string problem) ?? new Wardrobe();
            if (problem != null) Debug.LogWarning("Could not read the wardrobe. " + problem);
        }

        void DressUp(Persona from, Action done, Action left)
        {
            dressing = true;
            (dressed, undressed) = (done, left);
            hud.Dresser.Open(from, wardrobe);
            // Nobody sees the world now.
            eye.cullingMask = 0;
        }

        void Dressing(Keyboard keys, Mouse mouse)
        {
            Dresser.Outcome outcome = hud.Dresser.Use(keys, mouse);
            if (outcome == Dresser.Outcome.None) return;
            dressing = false;
            eye.cullingMask = -1;
            bool done = outcome == Dresser.Outcome.Done;
            if (done)
            {
                run.Looks = hud.Dresser.Looks.Copy();
                wardrobe.Last = run.Looks.Copy();
                player.Dress();
                sounds.Play("perk");
                player.Speak("hi");
            }
            hud.Dresser.Close();
            try
            {
                wardrobeSlot.Write(wardrobe);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not save the wardrobe. " + e.Message);
            }
            (done ? dressed : undressed)();
        }

        /// <summary>From a screen that stops the game, and back to it.</summary>
        void LookInMirror()
        {
            void Back() => hud.ShowScreen(shownHeading, shownText, shownPresses, shownControls);
            DressUp(run.Looks, () =>
            {
                Store();
                Back();
            }, Back);
        }

        void ShowScreen(string heading, string text, bool controls, params Press[] presses)
        {
            shownHeading = heading;
            shownText = text;
            shownControls = controls;
            shownPresses = presses;
            hud.ShowScreen(heading, text, presses, controls);
        }

        /// <summary>A key has been pressed, or the button on the screen that stands for it.</summary>
        bool Pressed(Keyboard keys, Key key) => keys[key].wasPressedThisFrame || clicked == key;

        void Teach()
        {
            lessons?.Close();
            lessons = !InArena && Settings.Now.lesson < Lessons.Count ? new Lessons(run, siege, Settings.Now.lesson) : null;
        }

        void Learn(float seconds)
        {
            if (lessons == null) return;
            if (lessons.Tick(seconds, player.Body)) sounds.Play("unlock", null, 0.4f);
            if (lessons.Learned == Settings.Now.lesson) return;
            Settings.Now.lesson = lessons.Learned;
            Settings.Now.Keep(Folder);
        }

        void OpenSettings()
        {
            setting = true;
            settings.Show("");
        }

        void Set(Keyboard keys)
        {
            if (keys.nKey.wasPressedThisFrame || Pressed(keys, Key.Escape))
            {
                setting = false;
                if (pick != null && !InArena) OfferHero();
                else hud.ShowScreen(shownHeading, shownText, shownPresses, shownControls);
                return;
            }
            if (!settings.Use(keys, Mouse.current, clicked == Key.Backspace)) return;
            Settings.Now.Apply(eye);
            if (Settings.Now.lesson != (lessons?.Learned ?? Lessons.Count)) Teach();
            view.Adjust();
            look.Adjust();
            hud.Adjust();
            player.Adjust();
            settings.Show(Settings.Now.Keep(Folder) ? "" : "Не удалось сохранить настройки");
            sounds.Play("place");
        }

        void OpenShop(int at)
        {
            Pause(true);
            pick = null;
            shopping = true;
            row = at;
            ShowShop("");
        }

        void ShowShop(string note) => hud.ShowShop(legacy, row, note);

        void Shop(Keyboard keys)
        {
            if (keys.oKey.wasPressedThisFrame || Pressed(keys, Key.Escape))
            {
                shopping = false;
                OfferHero();
                return;
            }
            int before = row;
            if (keys.downArrowKey.wasPressedThisFrame) row = (row + 1) % Legacy.Count;
            if (keys.upArrowKey.wasPressedThisFrame) row = (row + Legacy.Count - 1) % Legacy.Count;
            bool buy = Pressed(keys, Key.Enter);
            Mouse mouse = Mouse.current;
            int under = mouse != null ? hud.RowAt(mouse.position.ReadValue()) : -1;
            if (under >= 0 && mouse.delta.ReadValue() != Vector2.zero) row = under;
            if (under >= 0 && mouse.leftButton.wasPressedThisFrame)
            {
                row = under;
                buy = true;
            }
            if (!buy)
            {
                if (row != before) ShowShop("");
                return;
            }
            var unlock = (Unlock)row;
            if (legacy.Buy(unlock))
            {
                sounds.Play("unlock");
                ShowShop(KeepLegacy() ? $"Открыто: {Hud.Describe(unlock).title}" : "Не удалось сохранить открытия");
                return;
            }
            sounds.Play("deny");
            ShowShop(legacy.Price(unlock) is int price ? $"Не хватает: {Hud.Shards(price - legacy.Shards)}" : "Это уже открыто");
        }

        /// <summary>Shards earned in this world and not paid yet.</summary>
        int Worth() => Mathf.Max(0, Legacy.Worth(siege.Beaten, Generator.Ground(run.World) - deepest, run.HeartFree, run.HasHeart) + run.Found - run.Paid);

        /// <summary>Pays for what has been done. The world is saved right after, so nothing is paid twice.</summary>
        int Pay()
        {
            int shards = InArena ? 0 : Worth();
            if (shards == 0) return 0;
            run.Paid += shards;
            legacy.Earn(shards);
            if (KeepLegacy()) Store();
            return shards;
        }

        /// <summary>Leaves this world for good: pays for it and only then removes its save.</summary>
        void Finish()
        {
            int shards = Worth();
            run.Paid += shards;
            legacy.Finish(shards, run.HasHeart);
            KeepLegacy();
            Forget();
        }

        readonly HashSet<Biome> known = new HashSet<Biome>();
        Biome stood = Biome.Rock;
        float stoodFor;

        /// <summary>The land of an endless world around the player, or Rock where there is only a tunnel.</summary>
        Biome Around(Layer layer) => !run.World.Endless ? Biome.Rock : view.Lands.Here != Biome.Rock ? view.Lands.Here : layer == Layer.Surface ? view.Lands.Above : Biome.Rock;

        /// <summary>The first time in a land its name is said, once the player has really come and nothing else is being said.</summary>
        void Discover(Biome land, float seconds)
        {
            stoodFor = land == stood ? stoodFor + seconds : 0f;
            stood = land;
            if (land == Biome.Rock || stoodFor < 1.5f || !hud.Silent || !known.Add(land)) return;
            if (known.Count > 1) hud.Say(Hud.Name(land) + Tale(land), 5f);
        }

        static string Tale(Biome land)
        {
            switch (land)
            {
                case Biome.RootGarden: return ": под корнями светятся плоды, их можно есть";
                case Biome.Grotto: return ": тёплые озёра и огни над водой";
                case Biome.MushroomWood: return ": грибы здесь выше деревьев";
                case Biome.MossHalls: return ": тихо, и воздух чист";
                case Biome.Geode: return ": стены поют, крабы носят кристаллы на спине";
                case Biome.IceCaves: return ": лёд светится изнутри";
                case Biome.EmberFields: return ": не ступай на раскалённый камень";
                case Biome.AshWood: return ": деревья сгорели, а угли живы";
                default: return "";
            }
        }

        static string Tale(Ruin ruin) => ruin.Great ? ": где-то внутри алтарь" : ruin.Kind == RuinKind.Stones ? ": под резным камнем что-то спрятано" : ": загляни в сундук";

        /// <summary>What is to be heard there.</summary>
        string Scene(Biome land, Layer layer)
        {
            switch (land)
            {
                case Biome.Rock: return layer.ToString().ToLowerInvariant();
                case Biome.Snow:
                case Biome.Peaks:
                case Biome.Desert:
                case Biome.Canyon: return "dunes";
                case Biome.Swamp: return "swamp";
                case Biome.RootGarden:
                case Biome.MossHalls: return "garden";
                case Biome.Grotto: return "grotto";
                case Biome.MushroomWood: return "mushroom";
                case Biome.Geode: return "geode";
                case Biome.IceCaves: return "ice";
                case Biome.EmberFields:
                case Biome.AshWood: return "embers";
                default: return siege.Sun < 0.4f ? "night" : "meadow";
            }
        }

        /// <summary>Says what the sky brings, when the player is there to see it.</summary>
        void LookUp()
        {
            if (skyView.Open < 1f || siege.Attacked) return;
            if (toldDay != siege.Day)
            {
                toldDay = siege.Day;
                if (siege.Weather == Weather.Rain) hud.Say("Дождь: факелы под открытым небом гаснут", 4f);
                else if (siege.Weather == Weather.Snow) hud.Say("Снегопад", 3f);
                else if (siege.Weather == Weather.Fog) hud.Say("Туман: далеко не видно", 4f);
            }
            if (siege.Day > 1 && siege.Night && !toldNight)
            {
                toldNight = true;
                hud.Say("Ночью наверху бродят теневики. Держись у факела, у Горна или под землёй", 5f);
            }
        }

        /// <summary>Explains a new kind of enemy when it first comes near, one at a time.</summary>
        void MeetEnemies()
        {
            if (Time.time < nextMeeting) return;
            foreach (Enemy enemy in siege.Enemies)
            {
                if (Hud.Meeting(enemy.Kind) == "" || enemy.Asleep || met.Contains(enemy.Kind)) continue;
                var away = new Vector3(enemy.Body.X - player.Body.X, enemy.Body.Y - player.Body.Y, enemy.Body.Z - player.Body.Z);
                if (away.sqrMagnitude > MeetingReach * MeetingReach) continue;
                met.Add(enemy.Kind);
                nextMeeting = Time.time + 5f;
                hud.Say(Hud.Meeting(enemy.Kind), 5f);
                return;
            }
        }

        /// <summary>Shows cards and waits. The game goes on after a choice.</summary>
        void Offer(string heading, string text, Choice[] cards, string below, Action<int> chosen, bool leave = false, int away = int.MaxValue, Press[] presses = null, bool controls = false, string esc = "Ничего не менять")
        {
            leaving = away == int.MaxValue ? cards.Length - 1 : away;
            pick = chosen;
            // The last card is the way out, and so is Esc.
            canLeave = leave;
            choices = cards.Length;
            marked = 0;
            cardsShown = Time.unscaledTime;
            hud.ShowCards(heading, text, cards, below, presses ?? (leave ? new[] { new Press(Key.Escape, "Esc", away == int.MaxValue ? "Уйти" : esc) } : Array.Empty<Press>()), controls);
            hud.MarkCard(marked);
        }

        void ChooseCard(Keyboard keys)
        {
            // Keys still being pressed from the fight must not choose anything.
            if (time > 0f && Time.unscaledTime < cardsShown + 0.7f) return;
            int chosen = -1;
            for (int i = 0; i < choices; i++)
                if (keys[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) chosen = i;
            if (keys.rightArrowKey.wasPressedThisFrame) marked = (marked + 1) % choices;
            if (keys.leftArrowKey.wasPressedThisFrame) marked = (marked + choices - 1) % choices;
            Mouse mouse = Mouse.current;
            int under = mouse != null ? hud.CardAt(mouse.position.ReadValue()) : -1;
            if (under >= 0 && mouse.delta.ReadValue() != Vector2.zero) marked = under;
            if (under >= 0 && mouse.leftButton.wasPressedThisFrame) chosen = under;
            if (keys.enterKey.wasPressedThisFrame) chosen = marked;
            bool left = canLeave && Pressed(keys, Key.Escape);
            hud.MarkCard(marked);
            // Shards are spent before a run begins, never during one.
            if (time == 0f && Pressed(keys, Key.O))
            {
                OpenShop(0);
                return;
            }
            if (time == 0f && Pressed(keys, Key.N))
            {
                OpenSettings();
                return;
            }
            if (time == 0f && Pressed(keys, Key.B))
            {
                GoToArena();
                return;
            }
            if (left) chosen = leaving;
            if (chosen < 0 && !left) return;
            Action<int> done = pick;
            pick = null;
            Pause(false);
            sounds.Play("perk");
            done(chosen);
        }

        void OfferPerk(float seconds)
        {
            perkIn = siege.Owed > 0 && !siege.Attacked && run.State == RunState.Playing ? perkIn + seconds : 0f;
            if (perkIn < 2f) return;
            perkIn = 0f;
            List<Perk> perks = Perks.Offer(run);
            var cards = new Choice[perks.Count];
            for (int i = 0; i < cards.Length; i++)
            {
                var (heading, text) = Hud.Describe(perks[i]);
                int has = run.Has(perks[i]);
                cards[i] = new Choice(Hud.Glyph(perks[i]), heading, text + (has > 0 ? $"\n\n<color=#a5db80>Уже взято: {has}</color>" : ""));
            }
            Pause(true);
            string occasion = perkTitle ?? (siege.Beaten > 0 ? "Орда разбита" : "Наследие");
            perkTitle = null;
            Offer(occasion, "Выбери усиление, оно останется с тобой:", cards, "", chosen => run.Take(perks[chosen]));
        }

        /// <summary>The site the player is looking at from close by, or null.</summary>
        Site Ahead() => player.Target is Cell c && run.World.Get(c) == Block.Site ? siege.SiteAt(c) : null;

        string Invitation()
        {
            if (placing && playing) return PlacingWords();
            Site site = playing ? Ahead() : null;
            if (site == null)
            {
                Helper helper = playing ? Settler() : null;
                if (playing && siege.Riding != null) return siege.Riding.Speed > 3f ? "" : "W — разгон    S — тормоз и назад    A, D — куда свернуть    E — выйти";
                if (helper == null && Local() is Dweller local) return $"E — {Hud.Name(local)}, {Hud.Name(local.Town.Race, local.Calling)}";
                if (helper != null) return $"E — {Hud.Name(helper)}, {Hud.Name(helper.Job).ToLowerInvariant()}";
                if (playing && siege.Helpers.Count > 0 && player.Target is Cell fire && run.World.Get(fire) == Block.Hearth) return "E — кладовая";
                if (playing && Ride() is Cart cart)
                    return run.Bag.Held == Block.Keg && (cart.Powder || run.Count(Block.Keg) > 0) ? cart.Powder ? "E — забрать бочку" : "E — загрузить бочку" : cart.Powder ? "E — толкнуть. Рванёт у первого врага" : "E — сесть. Чтобы забрать, сними рельс под ней";
                if (playing && player.Target is Cell thing && About(thing) is string about) return about;
                Trap trap = playing && player.Target is Cell c ? siege.TrapAt(c) : null;
                if (trap != null && siege.IsLinked(trap.Cell) && !siege.IsLive(trap.Cell)) return trap.Kind == Block.Spikes ? "Шипы спрятаны и ждут сигнала" : trap.Kind == Block.Keg ? "Бочка ждёт сигнала" : "Самострел ждёт сигнала";
                return trap == null ? "" : trap.Kind == Block.Turret ? $"Самострел: осталось выстрелов {Siege.UsesLeft(trap)}"
                    : trap.Kind == Block.Spikes ? $"Шипы: осталось уколов {Siege.UsesLeft(trap)}" : "Бочка с порохом";
            }
            if (site.Kind == SiteKind.Pack) return "E — забрать свои вещи";
            if (site.State == SiteState.Fighting) return site.Kind == SiteKind.Altar ? "Перебей стражей, и реликвия твоя" : "Перебей всех, и он откроется";
            return site.Kind == SiteKind.Trader ? "E — торговать" : site.Kind == SiteKind.Gnome ? "E — вытащить гнома" : site.Kind == SiteKind.Altar ? "E — алтарь" : "E — проклятый сундук";
        }

        string About(Cell c)
        {
            Block block = run.World.Get(c);
            string signal = siege.IsLinked(c) ? siege.IsLive(c) ? ". Сигнал есть" : ". Ждёт сигнала" : "";
            switch (block)
            {
                case Block.Door:
                case Block.DoorTop:
                case Block.Gate:
                case Block.Hatch: return "E — открыть" + signal;
                case Block.OpenDoor:
                case Block.OpenDoorTop:
                case Block.OpenGate:
                case Block.OpenHatch: return "E — закрыть" + signal;
                case Block.Lever: return "E — включить";
                case Block.LeverOn: return "E — выключить";
                case Block.Plate: return "Чует всех. E — только врагов";
                case Block.FoePlate: return "Чует только врагов. E — всех";
                case Block.Cord: return siege.IsLive(c) ? "По шнуру идёт сигнал" : "Сигнала нет";
                case Block.Crop: return Hud.Plant(run.World, c, siege);
                case Block.Glazing:
                    ushort look = run.World.Look(c);
                    return Glazing.IsDoor(Glazing.PartOf(look)) || Glazing.PartOf(look) == Pane.Vent ? Glazing.IsOpen(look) ? "E — закрыть" : "E — открыть" : null;
                case Block.Rail: return signal == "" ? null : siege.IsLive(c) ? "Рельс гонит вагонетки" : "Рельс держит вагонетки до сигнала";
                default: return null;
            }
        }

        Cart Ride()
        {
            Vector3 from = Eye, along = Quaternion.Euler(player.Pitch, player.Yaw, 0f) * Vector3.forward;
            return siege.CartAhead(from.x, from.y, from.z, along.x, along.y, along.z);
        }

        void Use(Cart cart)
        {
            Vector3 along = Quaternion.Euler(0f, player.Yaw, 0f) * Vector3.forward;
            if (run.Bag.Held == Block.Keg && siege.Load(cart)) return;
            if (cart.Powder) siege.Shove(cart, along.x, along.z);
            else if (siege.Board(cart, player.Body)) player.Stop();
        }

        Vector3 Eye => new Vector3(player.Body.X, player.Body.Y + Body.EyeHeight, player.Body.Z);

        Helper Settler()
        {
            Vector3 from = Eye, along = Quaternion.Euler(player.Pitch, player.Yaw, 0f) * Vector3.forward;
            return siege.HelperAhead(from.x, from.y, from.z, along.x, along.y, along.z);
        }

        void TalkTo(Helper helper)
        {
            var cards = new Choice[(int)Job.Farmer + 1];
            for (int i = 0; i < cards.Length; i++) cards[i] = new Choice(Hud.Glyph((Job)i), Hud.Name((Job)i), Hud.About((Job)i) + (helper.Job == (Job)i ? "\n\n<color=#a5db80>Сейчас занят этим</color>" : ""));
            Pause(true);
            Offer(Hud.Name(helper), Hud.Says(helper) + "\nКаким делом ему заняться?", cards, "", chosen =>
            {
                if (chosen < 0 || helper.Job == (Job)chosen) return;
                siege.Assign(helper, (Job)chosen);
                sounds.Play("craft");
                hud.Say($"{Hud.Name(helper)} теперь {Hud.Name(helper.Job).ToLowerInvariant()}", 3f);
            }, true, -1);
        }

        static readonly Block[] Goods = { Block.Coal, Block.Iron, Block.Crystal, Block.Timber, Block.Stone, Block.Slate, Block.Basalt, Block.Torch };

        void OpenStore(string note)
        {
            var goods = new List<string>();
            for (CropKind kind = (CropKind)1; (int)kind < Crops.Count; kind++)
            {
                Block fruit = Crops.Fruit(kind), seed = Crops.Seed(kind);
                if (siege.Stored(fruit) > 0) goods.Add(Hud.Name(fruit, siege.Stored(fruit)));
                if (seed != fruit && siege.Stored(seed) > 0) goods.Add(Hud.Name(seed, siege.Stored(seed)));
            }
            foreach (Block item in Goods)
                if (siege.Stored(item) > 0) goods.Add(Hud.Name(item, siege.Stored(item)).Replace(' ', '\u00a0'));
            var left = new List<string>();
            foreach (Block item in Siege.Supplies)
                if (siege.Spare(item) > 0) left.Add(Hud.Name(item, siege.Spare(item)).Replace(' ', '\u00a0'));
            int stew = siege.Stored(Block.Stew);
            Pause(true);
            Offer("Кладовая", note != "" ? note : "Сюда поселенцы приносят добычу и отсюда едят", new[]
            {
                new Choice("stock", "Взять добычу", (goods.Count > 0 ? string.Join(", ", goods) : "Пока пусто")),
                new Choice("cook", "Взять похлёбку", $"Похлёбка: {stew}\nЯгоды: {siege.Stored(Block.Berries)}, грибы: {siege.Stored(Block.Mushroom)}\n\nПоселенцы едят то же самое"),
                new Choice("supplies", "Оставить припасы", (left.Count > 0 ? string.Join(", ", left) : "У тебя нет ни еды, ни угля с корнями, ни семян, которые им нужны")),
                new Choice("leave", "Уйти", "")
            }, "", chosen =>
            {
                if (chosen == 3) return;
                bool done = chosen == 0 ? siege.TakeGoods() : chosen == 1 ? siege.TakeStew() : siege.LeaveSupplies();
                sounds.Play(done ? "coins" : "deny");
                OpenStore(!done ? chosen == 0 && goods.Count > 0 ? "Это запас поселенцев: он нужен им для работы" : chosen == 2 ? "Оставить нечего" : "Здесь пусто" : chosen == 2 ? "Поселенцы благодарят!" : "Теперь это в твоей сумке");
            }, true);
        }

        void Meet(Site site)
        {
            if (siege.Riding != null)
            {
                siege.Leave(player.Body);
                player.Stop();
                return;
            }
            if (site == null)
            {
                Helper helper = Settler();
                if (helper != null) TalkTo(helper);
                else if (Local() is Dweller local) TalkTo(local);
                else if (Ride() is Cart cart) Use(cart);
                else if (player.Target is Cell ripe && player.Reap(ripe)) return;
                else if (player.Target is Cell thing && siege.Turn(thing, player.Body)) return;
                else if (siege.Helpers.Count > 0 && player.Target is Cell fire && run.World.Get(fire) == Block.Hearth) OpenStore("");
                return;
            }
            if (site.State != SiteState.Waiting) return;
            if (site.Kind == SiteKind.Trader) Trade(site, "");
            else if (site.Kind == SiteKind.Pack)
            {
                if (!siege.TakePack(site)) return;
                sounds.Play("unlock");
                hud.Say("Всё своё снова при тебе", 3f);
            }
            else if (site.Kind == SiteKind.Chest) OfferChest(site);
            else if (site.Kind == SiteKind.Altar) OfferAltar(site);
            else if (siege.Rescue(site))
            {
                sounds.Play("unlock");
                view.Burst(site.Cell, Block.Rubble, 24);
                hud.Say($"{Hud.Name(siege.Helpers[siege.Helpers.Count - 1])} спасён и ушёл к Горну. Подойди к нему и нажми E, чтобы дать дело", 7f);
            }
        }

        void Trade(Site site, string note)
        {
            List<Deal> deals = siege.Deals(site);
            var cards = new Choice[deals.Count + 1];
            for (int i = 0; i < deals.Count; i++)
            {
                var (heading, text) = Hud.Describe(deals[i]);
                var (what, count) = siege.Price(site, deals[i]);
                bool can = siege.CanBuy(site, deals[i]);
                string price = $"Цена: {Hud.Name(what, count)}\nУ тебя: {run.Count(what)}";
                cards[i] = new Choice(Hud.Glyph(deals[i]), heading, text + "\n\n" + (can ? $"<color=#edc275>{price}</color>" : $"<color=#ff8f6e>{price}</color>"));
            }
            cards[deals.Count] = new Choice("leave", "Уйти", "Торговец подождёт здесь");
            Pause(true);
            Offer("Торговец", note != "" ? note : "Каждый товар у него один. Что возьмёшь?", cards, "", chosen =>
            {
                if (chosen >= deals.Count) return;
                Deal deal = deals[chosen];
                if (!siege.CanBuy(site, deal))
                {
                    sounds.Play("deny");
                    Trade(site, deal == Deal.Healing && run.Health >= run.HealthLimit ? "Ты и так здоров" : "На это не хватает");
                    return;
                }
                siege.Buy(site, deal);
                sounds.Play("coins");
                if (deal == Deal.Secret) perkTitle = "Тайна мастера";
                if (site.State == SiteState.Done)
                {
                    view.Burst(site.Cell, Block.Rubble, 24);
                    hud.Say("Торговец всё распродал и ушёл", 4f);
                }
                else Trade(site, "По рукам! Что-нибудь ещё?");
            }, true);
        }

        void OfferAltar(Site site)
        {
            Relic? relic = siege.RelicOn(site);
            bool owned = relic is Relic had && run.Has(had);
            var (heading, text) = relic is Relic one && !owned ? Hud.Describe(one) : (Hud.Name(Block.Crystal, 8), "Эта реликвия у тебя уже есть");
            var guards = new List<string>();
            foreach (var group in siege.Guardians(site).GroupBy(kind => kind)) guards.Add($"{Hud.Name(group.Key)} ×{group.Count()}");
            var cards = new[]
            {
                new Choice(relic is Relic glyph && !owned ? Hud.Glyph(glyph) : "crystals", heading, $"{text}\n\n+{Hud.Shards(12)}\n\n<color=#ff8f6e>Стражи: {string.Join(", ", guards)}</color>"),
                new Choice("leave", "Уйти", "Реликвия подождёт здесь")
            };
            Pause(true);
            Offer("Алтарь", "Возьмёшь реликвию — проснутся стражи", cards, "", chosen =>
            {
                if (chosen == 0 && siege.Challenge(site, player.Body)) sounds.Play("ambush");
            }, true);
        }

        void OfferChest(Site site)
        {
            var (iron, crystals, coal, shards) = siege.Loot(site);
            string ores = Hud.Name(Block.Iron, iron) + (crystals > 0 ? ", " + Hud.Name(Block.Crystal, crystals) : "") + ", " + Hud.Name(Block.Coal, coal);
            int guests = Siege.Guests(Generator.LayerAt(run.World, site.Cell.Y)).Count;
            string blood = $"Без боя: {ores}\n\nЦена: {Siege.BloodPrice:0} здоровья";
            Pause(true);
            Offer("Проклятый сундук", "Он шепчет и просит плату.", new[]
            {
                new Choice("seal", "Сломать печать", $"{ores} и {Hud.Shards(shards)}\n\nНо сбегутся враги: {guests}"),
                new Choice("blood", "Отдать кровь", siege.CanBleed ? blood : $"<color=#ff8f6e>{blood}\nСейчас это убьёт</color>"),
                new Choice("leave", "Уйти", "Сундук останется здесь")
            }, "", chosen =>
            {
                if (chosen == 0 && siege.Challenge(site, player.Body))
                {
                    sounds.Play("ambush");
                    view.Burst(site.Cell, Block.Crystal, 30);
                    hud.Say("Печать сломана: они идут!", 4f);
                }
                else if (chosen == 1 && siege.Bleed(site))
                {
                    sounds.Play("hurt");
                    view.Burst(site.Cell, Block.Heart, 30);
                    hud.Say("Сундук открыт: " + ores, 4f);
                }
                else if (chosen == 1) sounds.Play("deny");
            }, true);
        }

        /// <summary>The layer of the world around the player. A deep valley under the open sky belongs to the surface too.</summary>
        Layer Around()
        {
            Layer layer = Generator.LayerAt(run.World, player.Feet.Y);
            return layer == Layer.Roots && run.World.Endless && player.Feet.Y > Land.Sea - 14 && run.Light.Sky(player.Feet.Up) > 0 ? Layer.Surface : layer;
        }

        /// <summary>The class and the perks taken so far, for the pause screen.</summary>
        string Build()
        {
            var taken = new List<string>();
            for (int i = 0; i < Perks.Count; i++)
            {
                int has = run.Has((Perk)i);
                if (has > 0) taken.Add(Hud.Describe((Perk)i).title + (has > 1 ? $" ×{has}" : ""));
            }
            for (int i = 0; i < Relics.Count; i++)
                if (run.Has((Relic)i)) taken.Add(Hud.Describe((Relic)i).title);
            return Hud.Name(run.Hero) + (taken.Count > 0 ? ": " + string.Join(", ", taken) : "");
        }

        void Pause(bool on)
        {
            playing = !on;
            sureAboutNew = false;
            Time.timeScale = on ? 0f : 1f;
            Cursor.lockState = on ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = on;
            player.ShowHands(!on);
            if (on) hud.Bags.Close();
            if (!on) hud.HideScreen();
        }

        void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            // A long hitch must not turn into a long jump of the simulation.
            float seconds = Mathf.Min(Time.deltaTime, 0.1f);
            Mouse mouse = Mouse.current;
            clicked = !playing && mouse != null && mouse.leftButton.wasPressedThisFrame ? hud.PressAt(mouse.position.ReadValue()) : Key.None;

            if (run.World.Endless)
                run.World.Streaming.Tick(player.Feet, Mathf.CeilToInt(Settings.Now.Sight / World.ChunkSize) + 1, view.Lands.Snap ? 250f : playing ? LoadMilliseconds : 3f * LoadMilliseconds);
            if (playing)
            {
                time += seconds;
                Choose(keys, mouse);
                player.Play(seconds, hud.Bags.IsOpen);
                float before = run.Health;
                run.Difficulty = Settings.Now.Level;
                run.Tick(seconds, player.Feet);
                siege.Tick(seconds, player.Body);
                if (siege.Riding != null) player.Ride();
                if (run.Health < before - 5f)
                {
                    sounds.Play("hurt");
                    player.Speak("hurt");
                }
                if (InArena) Spar(keys, seconds);
                else React(seconds);
                if (placing) Place(keys, mouse, seconds);
                else FreeHands(mouse);
                if (keys.eKey.wasPressedThisFrame && !placing && !hud.Bags.IsOpen && run.State == RunState.Playing) Meet(Ahead());
                if (!InArena && keys.tKey.wasPressedThisFrame && playing && !hud.Bags.IsOpen && siege.Riding == null && run.State == RunState.Playing) OpenOwn();
                if (placing && (hud.Bags.IsOpen || siege.Riding != null || run.State != RunState.Playing)) StopPlacing();
                Learn(seconds);
                if (!InArena) OfferPerk(seconds);
                saveIn -= seconds;
                if (saveIn <= 0f && run.State == RunState.Playing) StoreAside();
                if (keys.escapeKey.wasPressedThisFrame && run.State == RunState.Playing)
                {
                    if (hud.Bags.IsOpen) CloseBag();
                    else if (placing) StopPlacing();
                    else if (playing && InArena) PauseArena();
                    else if (playing)
                    {
                        Pause(true);
                        ShowScreen("Пауза", Build() + Memory() + "\n\n" + (Store() ? "Игра сохранена" : "Не удалось сохранить игру"), true, Resume, Mirror, ToArena, Tune, Anew, Leave);
                    }
                }
            }
            else if (dressing)
            {
                Dressing(keys, mouse);
            }
            else if (shopping)
            {
                Shop(keys);
            }
            else if (setting)
            {
                Set(keys);
            }
            else if (pick != null)
            {
                ChooseCard(keys);
                if (run == null) return;
            }
            else if (page != OwnPage.None)
            {
                UseOwn(keys);
            }
            else if (InArena && UseArena(keys))
            {
                if (run == null) return;
            }
            else if (!InArena && !sureAboutNew && Pressed(keys, Key.B) && run.State == RunState.Playing)
            {
                GoToArena();
                if (run == null) return;
            }
            else if (Pressed(keys, Key.C) && !InArena && !sureAboutNew && run.State == RunState.Playing)
            {
                LookInMirror();
            }
            else if (Pressed(keys, Key.N) && !sureAboutNew)
            {
                OpenSettings();
            }
            else if (Pressed(keys, Key.R) && !InArena && time > 0f)
            {
                if (run.State == RunState.Playing && !sureAboutNew)
                {
                    sureAboutNew = true;
                    ShowScreen("Новый мир?", $"Этот пропадёт: {Progress()}.\nЗа него получишь {Hud.Shards(Worth())}.", false, new Press(Key.Enter, "Enter", "Вернуться"), new Press(Key.R, "R", "Да, начать новый"));
                    return;
                }
                Finish();
                if (!legacyKept) KeepLegacy();
                run = null;
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            }
            else if (Pressed(keys, Key.Enter) && run.State == RunState.Playing)
            {
                Pause(false);
            }
            else if (Pressed(keys, Key.Q) && time > 0f)
            {
                Application.Quit();
            }

            look.Blur(!playing || hud.Bags.IsOpen, Time.unscaledDeltaTime);
            Layer layer = Around();
            Biome land = Around(layer);
            sounds.Follow(Scene(land, layer));
            Discover(land, playing ? seconds : 0f);
            Music.Follow(Conductor.Wanted(run, siege, player.Body, time > 0f), Conductor.HeatOf(siege, player.Body), !playing && time > 0f);
            siegeView.Draw(playing ? seconds : 0f, player.Body);
            hud.Prompt(Invitation());
            float power = run.LampOn ? Mathf.Clamp01(0.35f + run.Oil / 40f) : 0f;
            skyView.Draw(player.LampPosition, layer, playing ? seconds : 0f);
            sounds.Pour(skyView.Rain * Mathf.Max(skyView.Open, layer == Layer.Surface ? 0.35f : 0f));
            view.Draw(player.LampPosition, power, layer, siege.Sun, skyView, Time.unscaledDeltaTime, player.Target, run.MiningProgress, siege.Fumes, playing ? siege.Flames : null);
            hud.ShowLesson(lessons, run.Hero);
            hud.Refresh(run, siege, player.Body, player.Yaw, seconds, Around(layer));
        }

        void Choose(Keyboard keys, Mouse mouse)
        {
            Bag bag = run.Bag;
            if (keys.tabKey.wasPressedThisFrame || keys.iKey.wasPressedThisFrame)
            {
                if (hud.Bags.IsOpen) CloseBag();
                else
                {
                    hud.Bags.Open();
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
            }
            if (hud.Bags.IsOpen)
            {
                hud.Bags.Use(keys, mouse);
                if (hud.Bags.Tuned) Settings.Now.Keep(Folder);
                if (!hud.Bags.Mirror) return;
                Pause(true);
                DressUp(run.Looks, () =>
                {
                    Store();
                    Pause(false);
                }, () => Pause(false));
                return;
            }
            for (int i = 0; i < Bag.Quick; i++)
                if (keys[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) bag.Chosen = i;
            float wheel = mouse != null && !placing ? mouse.scroll.ReadValue().y : 0f;
            if (wheel != 0f) bag.Chosen += wheel > 0f ? -1 : 1;
        }

        void CloseBag()
        {
            hud.Bags.Close();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void React(float seconds)
        {
            deepest = Mathf.Min(deepest, player.Feet.Y);
            ReactToSiege();
            HearOfTowns();
            MeetEnemies();
            LookUp();
            Swim(seconds);
            if (later != null && (laterIn -= seconds) <= 0f)
            {
                hud.Say(later, 7f);
                later = null;
            }

            bool lowOil = run.Oil < 30f;
            if (lowOil && !warnedOil)
            {
                sounds.Play("lamp_low");
                hud.Say(run.Oil > 0f ? "Масло кончается: сделай ещё из угля (Tab)" : "Лампа погасла");
            }
            warnedOil = lowOil;
            bool dark = run.InDark > 1f;
            if (dark && !warnedDark) hud.Say("Слишком темно. Зажги лампу или поставь факел");
            warnedDark = dark;

            bool hungry = run.Food < Run.Hungry;
            if (hungry && !warnedFood) hud.Say(run.Food > 0f ? "Ты голоден. G — поесть: ягоды растут на лугах, грибы в пещерах" : "Ты умираешь от голода", 4f);
            warnedFood = hungry;
            if (season != siege.Season && season != Seasons.None) hud.Say($"{Hud.Name(siege.Season)}. Она продлится {Hud.Days(Siege.DaysInSeason)}".Replace("Лето. Она", "Лето. Оно"), 5f);
            season = siege.Season;
            if (!toldGrowth && player.Target is Cell seen && run.World.Get(seen) == Block.Growth)
            {
                toldGrowth = true;
                hud.Say("Глубина затягивает раны. Прорубись, а чтобы ход не зарастал, оставляй в нём факелы, опоры или доски", 7f);
            }
            bool loud = siege.Noise > Siege.NoiseLoud;
            if (loud && !warnedLoud && !siege.Attacked) hud.Say("Слишком шумно: внизу прислушиваются. Копай потише или жди гостей", 4f);
            warnedLoud = siege.Noise > 0.45f && (loud || warnedLoud);

            if (run.State == RunState.Playing) return;
            bool won = run.State == RunState.Won;
            sounds.Play(won ? "win" : "lose");
            string heading = won ? "Сердце твоё" : "Ты погиб", text;
            if (won)
            {
                run.GoOn();
                text = "Ты прошёл мир до самого дна. Он остаётся твоим: живи дальше, орды не кончатся.";
            }
            else
            {
                bool lost = siege.Attacked;
                siege.Revive(player.Body);
                player.Stop();
                text = "Ты очнёшься дома. Вещи остались там, где ты упал: белая метка вверху покажет дорогу.\nКирка и оружие при тебе." + (lost ? " Орда разошлась, но вернётся." + (News() != "" ? "\n" + News() : "") : "");
            }
            int earned = Pay();
            Store();
            Pause(true);
            text += "\n\nИтог: " + Progress() + (earned > 0 ? $"\n\n<color=#edc275>Добыто: {Hud.Shards(earned)}. Всего: {legacy.Shards}</color>" : "") + (legacyKept ? "" : "\nНе удалось сохранить осколки");
            ShowScreen(heading, text, false, new Press(Key.Enter, "Enter", "Жить дальше"), Anew, Tune, Leave);
        }

        /// <summary>Says something once the message before it has been read.</summary>
        void SayLater(string what, float wait)
        {
            later = what;
            laterIn = wait;
        }

        /// <summary>What the horde has just learnt or forgotten.</summary>
        string News()
        {
            var parts = new List<string>();
            foreach (Way way in siege.Learnt)
                if (siege.Knows(way) > 0) parts.Add($"Орда запомнила {Hud.Name(way)}: {Hud.Answer(way)}");
            if (siege.Forgot.Count > 0) parts.Add("Орда забывает " + string.Join(", ", siege.Forgot.Select(Hud.Name)));
            return string.Join("\n", parts);
        }

        /// <summary>For the pause screen.</summary>
        string Memory()
        {
            string text = "";
            for (int i = 0; i < Siege.Ways; i++)
                if (siege.Knows((Way)i) > 0) text += $"\n{Hud.Name((Way)i)} — {Hud.Answer((Way)i)}";
            return text == "" ? "" : "\n\n<color=#edc275>Орда помнит:</color>" + text;
        }

        void Swim(float seconds)
        {
            bool under = player.Body.Submerged;
            muffle.enabled = under;
            if (under != wasUnder) sounds.Play(under ? "splash" : "gasp", null, under ? 0.8f : siege.Breath < 0.5f ? 0.7f : 0.25f);
            wasUnder = under;
            strokeIn -= seconds;
            if (player.Body.Swimming && strokeIn <= 0f)
            {
                strokeIn = 1.1f;
                sounds.Play("wade", null, 0.4f);
            }
            if (player.Body.Swimming && !toldSwim)
            {
                toldSwim = true;
                hud.Say("Держи пробел, чтобы всплыть. Под водой следи за воздухом", 5f);
            }
            bool low = siege.Breath < 0.3f && under;
            if (low && !warnedBreath) hud.Say("Воздух кончается! Наверх!", 3f);
            warnedBreath = low;
        }

        void ReactToSiege()
        {
            foreach (var (what, x, y, z) in siege.Events)
            {
                var at = new Vector3(x, y, z);
                var cell = new Cell(Mathf.FloorToInt(x), Mathf.FloorToInt(y), Mathf.FloorToInt(z));
                switch (what)
                {
                    case SiegeEvent.Begins:
                        sounds.Play("siege_begins");
                        hud.Say(player.Feet.Y < Generator.Ground(run.World) - 6 ? "Орда идёт за тобой! Они прокопают ход и сюда" : "Орда идёт за тобой! " + (siege.Weather == Weather.Fog ? "В тумане врагов видно лишь вблизи" : siege.Weather == Weather.Rain ? "Дождь гасит факелы и мочит фитили" : "Встань за стены и ловушки"), 5f);
                        break;
                    case SiegeEvent.Ends:
                    {
                        sounds.Play("siege_ends");
                        int shards = Pay();
                        hud.Say("Орда разбита! До следующей три дня" + (shards > 0 ? $". Добыто: {Hud.Shards(shards)}" : ""), 5f);
                        if (News() != "") SayLater(News(), 5f);
                        break;
                    }
                    case SiegeEvent.Prowlers:
                        sounds.Play("ambush");
                        hud.Say("На твой шум кто-то пришёл!", 4f);
                        break;
                    case SiegeEvent.DeepStirs:
                    {
                        bool below = player.Feet.Y < Generator.Ground(run.World) - 6;
                        sounds.Play("deep_stirs", null, below ? 1f : 0.4f);
                        if (below) hud.Say(siege.Turns < 3 ? "Глубина ворочается: сейчас сдвинутся пещеры. Там, где факелы и опоры, всё останется" : "Глубина ворочается", siege.Turns < 3 ? 7f : 4f);
                        break;
                    }
                    case SiegeEvent.DeepTurns:
                    {
                        float away = Vector3.Distance(at, player.LampPosition);
                        if (away < 60f) sounds.Play("collapse", null, 0.4f * (1f - away / 60f));
                        break;
                    }
                    case SiegeEvent.CaveOpens:
                        if (player.Feet.Y >= Generator.Ground(run.World) - 6) break;
                        sounds.Play("cave_opens", null, 0.7f);
                        hud.Say("Открылась свежая пещера с рудой: иди по бирюзовой метке, пока не затянулась", 6f);
                        break;
                    case SiegeEvent.AnimalHurt:
                        sounds.Play("animal_hurt", at);
                        view.Burst(cell, Block.Heart, 4);
                        break;
                    case SiegeEvent.AnimalDies:
                        sounds.Play("animal_hurt", at);
                        view.Burst(cell, Block.Stalk, 14);
                        break;
                    case SiegeEvent.EnemyHurt:
                        sounds.Play("enemy_hurt", at);
                        view.Burst(cell, Block.Heart, 5);
                        break;
                    case SiegeEvent.EnemyDies:
                        sounds.Play("enemy_die", at);
                        view.Burst(cell, Block.Slate, 26);
                        break;
                    case SiegeEvent.EnemyStrikes:
                        sounds.Play("enemy_strike", at);
                        if (toldDuel) break;
                        toldDuel = true;
                        hud.Say("Ctrl — перекат, ПКМ с оружием — блок, R — парирование", 6f);
                        break;
                    case SiegeEvent.Rolls:
                        sounds.Play("swing", null, 0.45f);
                        sounds.Play("wear_soft", null, 0.6f);
                        break;
                    case SiegeEvent.Dodges:
                        sounds.Play("swing", at, 0.6f);
                        break;
                    case SiegeEvent.Guards:
                        sounds.Play("shield_hit", at, 0.8f);
                        break;
                    case SiegeEvent.GuardBreaks:
                        sounds.Play("shield_breaks", at, 0.8f);
                        player.Speak("hurt", 0.7f);
                        hud.Say("Блок пробит: не хватило сил", 2f);
                        break;
                    case SiegeEvent.Parries:
                        sounds.Play("shell_hit", at);
                        view.Burst(cell, Block.Crystal, 10);
                        if (toldParry) break;
                        toldParry = true;
                        hud.Say("Парировал! Бей, пока враг открыт: удары сильнее", 4f);
                        break;
                    case SiegeEvent.BladeFlashes:
                        sounds.Play("ratchet", at, 0.55f);
                        break;
                    case SiegeEvent.BladeFalls:
                        sounds.Play("swing", at, 0.9f);
                        break;
                    case SiegeEvent.EnemyReels:
                        sounds.Play("heavy", at, 0.6f);
                        break;
                    case SiegeEvent.Spit:
                        sounds.Play("spit", at);
                        break;
                    case SiegeEvent.ArrowHits:
                        sounds.Play("arrow_hit", at, 0.8f);
                        break;
                    case SiegeEvent.BoltHits:
                        sounds.Play("bolt_hit", at);
                        view.Burst(cell, Block.Crystal, 9);
                        break;
                    case SiegeEvent.Blast:
                        sounds.Play("blast", at);
                        view.Burst(cell, Block.Heart, 40);
                        break;
                    case SiegeEvent.BombHits:
                        sounds.Play("bomb", at);
                        view.Burst(cell, Block.Rubble, 14);
                        break;
                    case SiegeEvent.ChargeHits:
                        sounds.Play("charge", at);
                        view.Burst(cell, Block.Heart, 24);
                        view.Burst(cell, Block.Rubble, 50);
                        break;
                    case SiegeEvent.KeeperWakes:
                        sounds.Play("keeper_wakes");
                        view.Burst(cell, Block.Vault, 60);
                        hud.Say("Хранитель Сердца проснулся", 4f);
                        break;
                    case SiegeEvent.KeeperWarns:
                        sounds.Play("keeper_warns", at);
                        break;
                    case SiegeEvent.KeeperSlams:
                        sounds.Play("slam");
                        for (int i = 0; i < 16; i++)
                        {
                            float angle = i * Mathf.PI / 8f, away = i % 2 == 0 ? 2.5f : Siege.KeeperSlamReach;
                            view.Burst(cell + new Cell(Mathf.RoundToInt(Mathf.Cos(angle) * away), 0, Mathf.RoundToInt(Mathf.Sin(angle) * away)), Block.Vault, 6);
                        }
                        break;
                    case SiegeEvent.KeeperRoars:
                        sounds.Play("keeper_roars");
                        hud.Say(siege.Stage == 2 ? "Хранитель в ярости: берегись тарана" : "Потолок рушится: смотри под ноги", 4f);
                        break;
                    case SiegeEvent.KeeperSleeps:
                        hud.Say("Хранитель снова уснул", 4f);
                        break;
                    case SiegeEvent.KeeperDies:
                        sounds.Play("keeper_dies");
                        for (int i = 0; i < 4; i++) view.Burst(cell + new Cell(0, i - 1, 0), Block.Heart, 60);
                        hud.Say("Хранитель повержен. Сердце твоё: добудь его киркой", 6f);
                        break;
                    case SiegeEvent.WallHit:
                        sounds.Play("dig_stone", at, 0.7f);
                        view.Burst(cell, run.World.Thing(cell), 5);
                        break;
                    case SiegeEvent.SiteHeard:
                        Site site = siege.SiteAt(cell);
                        if (site == null) break;
                        sounds.Play("site_" + site.Kind.ToString().ToLowerInvariant());
                        hud.Say(site.Kind == SiteKind.Trader ? "Где-то рядом звенит колокольчик: торговец. Иди по зелёной метке"
                            : site.Kind == SiteKind.Gnome ? "Слышен стук: кого-то завалило. Иди по голубой метке" : site.Kind == SiteKind.Altar ? "Камни тихо гудят: рядом древний алтарь. Иди по бирюзовой метке" : "Слышен шёпот: проклятый сундук. Иди по лиловой метке", 6f);
                        break;
                    case SiegeEvent.HelperShoots:
                        sounds.Play("bow", at, 0.5f);
                        break;
                    case SiegeEvent.SettlerDigs:
                        if ((at - Eye).sqrMagnitude > 24f * 24f) break;
                        sounds.Play("dig_" + Sounds.Material(run.World.Thing(cell)), at, 0.5f);
                        view.Burst(cell, run.World.Thing(cell), 4);
                        break;
                    case SiegeEvent.SettlerBrings:
                        if ((at - Eye).sqrMagnitude < 24f * 24f) sounds.Play("place", at, 0.7f);
                        break;
                    case SiegeEvent.SettlerCooks:
                        if ((at - Eye).sqrMagnitude < 24f * 24f) sounds.Play("stew", at, 0.8f);
                        break;
                    case SiegeEvent.SettlerLights:
                        if ((at - Eye).sqrMagnitude < 24f * 24f) sounds.Play("place", at, 0.7f);
                        break;
                    case SiegeEvent.SettlerReaps:
                    case SiegeEvent.SettlerSows:
                        if ((at - Eye).sqrMagnitude > 24f * 24f) break;
                        sounds.Play("dig_soft", at, 0.5f);
                        view.Burst(cell, Block.Leaves, 4);
                        break;
                    case SiegeEvent.SettlerWaters:
                        if ((at - Eye).sqrMagnitude < 24f * 24f) sounds.Play("splash", at, 0.35f);
                        break;
                    case SiegeEvent.SettlersHungry:
                        hud.Say("Поселенцам нечего есть: оставь ягод или грибов в кладовой у Горна", 5f);
                        break;
                    case SiegeEvent.RuinFound:
                        Ruin ruin = siege.Visited;
                        if (ruin == null) break;
                        sounds.Play("ruin");
                        hud.Say($"{Hud.Name(ruin.Kind)}{Tale(ruin)}\n+{Hud.Shards(ruin.Great ? Siege.GreatRuinShards : Siege.RuinShards)}", 5f);
                        break;
                    case SiegeEvent.MapFound:
                        if (siege.Trail == null) break;
                        sounds.Play("map");
                        hud.Say($"В сундуке карта! На ней {Hud.Name(siege.Trail.Kind)}. Метка на компасе", 7f);
                        break;
                    case SiegeEvent.RelicTaken:
                        sounds.Play("relic");
                        view.Burst(cell, Block.Crystal, 60);
                        hud.Say(siege.Given is Relic given ? $"{Hud.Describe(given).title}!\n{Hud.Describe(given).text}" : $"Такая реликвия уже есть, но под ней лежало {Hud.Name(Block.Crystal, 8)}", 7f);
                        break;
                    case SiegeEvent.AmbushBeaten:
                        sounds.Play("unlock");
                        view.Burst(cell, Block.Crystal, 40);
                        hud.Say("Сундук открыт: руда и осколки твои", 5f);
                        break;
                    case SiegeEvent.AmbushFades:
                        hud.Say("Печать закрылась снова", 4f);
                        break;
                    case SiegeEvent.Pricks:
                        sounds.Play("spikes", at, 0.7f);
                        break;
                    case SiegeEvent.FlyerDives:
                        sounds.Play("flyer", at);
                        break;
                    case SiegeEvent.BlasterFizzes:
                        sounds.Play("blaster", at);
                        break;
                    case SiegeEvent.BlasterBlows:
                        sounds.Play("charge", at);
                        view.Burst(cell, Block.Heart, 40);
                        view.Burst(cell, Block.Rubble, 30);
                        break;
                    case SiegeEvent.TorchDrowns:
                        sounds.Play("douse", at, 0.6f);
                        if (siege.Flooded && !toldFlood)
                        {
                            toldFlood = true;
                            hud.Say("Вода залила факел");
                        }
                        break;
                    case SiegeEvent.LampTurnsBlue:
                        sounds.Play("lamp_blue");
                        hud.Say("Пламя посинело: здесь газ! F — погаси лампу, пока не рвануло", 4f);
                        break;
                    case SiegeEvent.GasBlows:
                        sounds.Play("charge", at);
                        sounds.Play("gas_burns", at);
                        break;
                    case SiegeEvent.GasBehind:
                        sounds.Play("gas_hiss", at, 0.8f);
                        if (toldGas) break;
                        toldGas = true;
                        hud.Say("За стеной шипит газ. Не ломай её с огнём: F — погасить лампу. Газ выпьет насос", 7f);
                        break;
                    case SiegeEvent.WaterBehind:
                        sounds.Play("water_behind", at, 0.9f);
                        if (toldWater) break;
                        toldWater = true;
                        hud.Say("За стеной шумит вода. Пробьёшь — хлынет сюда", 6f);
                        break;
                    case SiegeEvent.NativeWakes:
                    {
                        Enemy who = siege.Enemies.OrderBy(e => (new Vector3(e.Body.X, e.MiddleY, e.Body.Z) - at).sqrMagnitude).FirstOrDefault();
                        if (who != null) sounds.Play("wake_" + who.Kind.ToString().ToLowerInvariant(), at);
                        if (who != null && (who.Kind == EnemyKind.Scorpion || who.Kind == EnemyKind.Stump)) view.Burst(cell.Down, run.World.Get(cell.Down), 22);
                        break;
                    }
                    case SiegeEvent.BoarPaws:
                        sounds.Play("wake_boar", at);
                        view.Burst(cell.Down, run.World.Get(cell.Down), 8);
                        break;
                    case SiegeEvent.BoarCrashes:
                        sounds.Play("slam", at, 0.6f);
                        view.Burst(cell, Block.Rubble, 14);
                        break;
                    case SiegeEvent.TongueCatches:
                        sounds.Play("tongue", at);
                        break;
                    case SiegeEvent.SporesFly:
                        sounds.Play("spores", at);
                        break;
                    case SiegeEvent.ShellHit:
                        sounds.Play("shell_hit", at, 0.8f);
                        break;
                    case SiegeEvent.Lightning:
                        sounds.Play("bolt_hit", at, 0.6f);
                        view.Zap(at);
                        break;
                    case SiegeEvent.ShardsFly:
                        sounds.Play("shards", at);
                        view.Burst(cell, Block.Crystal, 24);
                        break;
                    case SiegeEvent.ShadeRises:
                        sounds.Play("shade", at);
                        break;
                    case SiegeEvent.ShadeDies:
                        sounds.Play("shade_dies", at);
                        view.Burst(cell, Block.Coal, 18);
                        break;
                    case SiegeEvent.ShieldHit:
                        sounds.Play("shield_hit", at);
                        view.Burst(cell, Block.Planks, 4);
                        if (toldShield) break;
                        toldShield = true;
                        hud.Say("Щит! Бей сзади, вблизи или взрывом. Под выстрелами он тоже сломается", 5f);
                        break;
                    case SiegeEvent.ShieldBreaks:
                        sounds.Play("shield_breaks", at);
                        view.Burst(cell, Block.Planks, 22);
                        break;
                    case SiegeEvent.TurretHurt:
                        sounds.Play("shield_hit", at, 0.7f);
                        view.Burst(cell, Block.Timber, 8);
                        break;
                    case SiegeEvent.ScoutComes:
                        sounds.Play("scout");
                        hud.Say("Рядом лазутчик орды: он высматривает твою оборону. Жёлтая метка вверху. Убей его или спугни", 7f);
                        break;
                    case SiegeEvent.ScoutHasSeen:
                        hud.Say("Лазутчик всё высмотрел! Не дай ему уйти", 4f);
                        break;
                    case SiegeEvent.ScoutFlees:
                        sounds.Play("scout_flees", at);
                        break;
                    case SiegeEvent.ScoutReports:
                        sounds.Play("deny");
                        hud.Say("Лазутчик ушёл к своим. " + News(), 7f);
                        break;
                    case SiegeEvent.ScoutDies:
                        sounds.Play("coins", at);
                        hud.Say("Лазутчик не вернётся: +2 железа" + (siege.Forgot.Count > 0 ? ". " + News() : ""), 6f);
                        break;
                    case SiegeEvent.KegHisses:
                        sounds.Play("fuse", at);
                        break;
                    case SiegeEvent.KegBlows:
                        sounds.Play("charge", at);
                        view.Burst(cell, Block.Heart, 40);
                        view.Burst(cell, Block.Rubble, 30);
                        break;
                    case SiegeEvent.TurretBreaks:
                        sounds.Play("break", at);
                        view.Burst(cell, Block.Timber, 24);
                        hud.Say("Самострел развалился");
                        break;
                    case SiegeEvent.TrapBreaks:
                    case SiegeEvent.LeverTurns:
                        sounds.Play("lever", at);
                        break;
                    case SiegeEvent.PlateDown:
                        sounds.Play("plate", at);
                        break;
                    case SiegeEvent.DoorOpens:
                        sounds.Play("door_open", at, 0.8f);
                        break;
                    case SiegeEvent.DoorCloses:
                        sounds.Play("door_close", at, 0.8f);
                        break;
                    case SiegeEvent.HatchOpens:
                        sounds.Play("hatch_open", at, 0.7f);
                        break;
                    case SiegeEvent.HatchCloses:
                        sounds.Play("hatch_close", at, 0.7f);
                        break;
                    case SiegeEvent.SpikesRise:
                        sounds.Play("spikes_up", at, 0.7f);
                        break;
                    case SiegeEvent.SpikesHide:
                        sounds.Play("plate", at, 0.6f);
                        break;
                    case SiegeEvent.CartPut:
                        sounds.Play("cart_put", at);
                        break;
                    case SiegeEvent.CartTaken:
                        sounds.Play("break", at);
                        break;
                    case SiegeEvent.CartStops:
                        sounds.Play("cart_stop", at);
                        break;
                    case SiegeEvent.CartRams:
                        sounds.Play("cart_hit", at);
                        view.Burst(cell, Block.Slate, 12);
                        break;
                    case SiegeEvent.WallBreaks:
                        sounds.Play("break", at);
                        view.Burst(cell, Block.Rubble, 18);
                        break;
                }
            }

            float left = siege.Attacked ? float.MaxValue : siege.UntilSiege;
            if (left <= 60f && lastWarning > 60f && lastWarning < float.MaxValue) hud.Say("До орды минута. Выбери, где её встретить: H — домой", 5f);
            lastWarning = left;
        }

        string Progress()
        {
            int ground = Generator.Ground(run.World);
            return $"день {siege.Day}, орд разбито {siege.Beaten}, глубина {Mathf.Max(0f, ground - deepest):0} м, время {(int)time / 60}:{(int)time % 60:00}";
        }

        Save Current() => new Save
        {
            Run = run, Siege = siege, Body = player.Body, Yaw = player.Yaw, Pitch = player.Pitch,
            Time = time, Deepest = deepest, Slot = run.Bag.Chosen
        };

        /// <summary>Saves without holding up the game: only the copy is made here, the rest on another thread.</summary>
        void StoreAside()
        {
            if (InArena) return;
            if (writing != null && !writing.IsCompleted) return;
            if (writing != null && writing.IsFaulted)
            {
                Debug.LogWarning("Could not save. " + writing.Exception.GetBaseException().Message);
                hud.Say("Не удалось сохранить игру");
            }
            saveIn = SaveEvery;
            Func<byte[]> pack = Current().Snapshot();
            SaveSlot to = slot;
            writing = Task.Run(() => to.Write(pack()));
        }

        /// <summary>Waits for a save in progress, so two never touch the files at once.</summary>
        void FinishWriting()
        {
            if (writing != null) Task.WaitAny(writing);
        }

        void Forget()
        {
            if (InArena) return;
            FinishWriting();
            slot.Delete();
        }

        bool Store()
        {
            // Nothing from the arena may take the place of the real world.
            if (InArena) return true;
            saveIn = SaveEvery;
            FinishWriting();
            try
            {
                slot.Write(Current());
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not save. " + e.Message);
                return false;
            }
        }

        // Covers Alt+F4 and closing the window. A world that has not begun is not worth keeping.
        void OnApplicationQuit()
        {
            if (run != null && run.State == RunState.Playing && time > 0f) Store();
        }

        void OnDestroy()
        {
            FinishWriting();
            Time.timeScale = 1f;
        }
    }
}
