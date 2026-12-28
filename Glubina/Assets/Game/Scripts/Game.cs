using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Glubina.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace Glubina
{
    /// <summary>Owns one run: builds it, advances it, and shows the title, pause and end screens.</summary>
    public sealed class Game : MonoBehaviour
    {
        const string Controls =
            "WASD — идти    Пробел — прыжок    Shift — бег\n" +
            "ЛКМ — копать    ПКМ — поставить    Колесо или 1–8 — выбрать\n" +
            "Tab — сделать предмет    F — лампа    Esc — пауза\n" +
            "ЛКМ по врагу — оружие    Q — особый удар    H (держать) — рог: домой и обратно";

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
        bool playing, warnedOil, warnedDark;
        bool sureAboutNew;
        float creakIn, deepest, time, saveIn = SaveEvery;
        SaveSlot slot;
        string pauseText;
        Action<int> pick;
        int marked, choices;
        float cardsShown, perkIn;

        internal int Seed { set => seed = value; }
        /// <summary>Tests point this elsewhere, so they never touch the player's own save.</summary>
        internal static string SaveFolder;
        internal Run Run => run;
        internal Siege Siege => siege;
        internal Player Player => player;

        void Start()
        {
            slot = new SaveSlot(SaveFolder ?? Application.persistentDataPath);
            Save save = slot.Read(out string problem);
            if (problem != null) Debug.LogWarning("Could not read a save. " + problem);
            if (save == null)
            {
                int used = seed != 0 ? seed : Random.Range(1, 1000000);
                run = new Run(Generator.Create(used));
                siege = new Siege(run);
            }
            else
            {
                run = save.Run;
                siege = save.Siege;
            }
            Camera eye = Camera.main;
            if (!eye)
            {
                eye = new GameObject("Camera").AddComponent<Camera>();
                eye.tag = "MainCamera";
            }
            if (!FindAnyObjectByType<AudioListener>()) eye.gameObject.AddComponent<AudioListener>();
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.nearClipPlane = 0.05f;
            eye.farClipPlane = 260f;
            eye.fieldOfView = 75f;

            view = new GameObject("World").AddComponent<WorldView>();
            sounds = new GameObject("Sounds").AddComponent<Sounds>();
            hud = new GameObject("Hud").AddComponent<Hud>();
            player = new GameObject("Player").AddComponent<Player>();
            view.Show(run);
            siegeView = new GameObject("Siege").AddComponent<SiegeView>();
            siegeView.Show(run, siege, view);
            Body body = save != null ? save.Body : new Body(run.World, Generator.SpawnCell(run.World));
            player.Begin(run, siege, view, sounds, hud, eye, body, save?.Yaw ?? 0f, save?.Pitch ?? 0f);
            deepest = save?.Deepest ?? player.Feet.Y;
            time = save?.Time ?? 0f;
            if (save != null) hud.Select(save.Slot);
            string choice = $"Enter — продолжить ({Progress()})    R — новая шахта";
            pauseText = "Три дня копай, на четвёртый защищай Горн от осады. Погаснет Горн — конец.\n" +
                "Победа — достать Сердце со дна шахты, его стережёт Хранитель. У Горна лечишься и пополняешь масло.\n\n" + Controls + "\n\n" + choice;
            Pause(true);
            if (save != null)
            {
                hud.ShowScreen("Глубина", pauseText);
                return;
            }
            string trouble = problem != null ? "Прошлое сохранение не открылось: оно от старой версии или повреждено.\n" : "";
            Offer("Глубина", trouble + "Три дня копай, на четвёртый защищай Горн от осады. Погаснет Горн — конец.\nПобеда — достать Сердце со дна шахты, его стережёт Хранитель. Выбери героя:",
                new[] { (Hud.Name(Hero.Warrior), Hud.About(Hero.Warrior)), (Hud.Name(Hero.Archer), Hud.About(Hero.Archer)), (Hud.Name(Hero.Mage), Hud.About(Hero.Mage)) },
                Controls, chosen =>
                {
                    run.Become((Hero)chosen);
                    player.Arm();
                });
        }

        /// <summary>Shows cards and waits. The game goes on after a choice.</summary>
        void Offer(string heading, string text, (string, string)[] cards, string below, Action<int> chosen)
        {
            pick = chosen;
            choices = cards.Length;
            marked = 0;
            cardsShown = Time.unscaledTime;
            hud.ShowCards(heading, text, cards, "Клавиши 1–3, мышь или стрелки и Enter\n\n" + below);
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
            hud.MarkCard(marked);
            if (chosen < 0) return;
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
            var cards = new (string, string)[perks.Count];
            for (int i = 0; i < cards.Length; i++)
            {
                var (heading, text) = Hud.Describe(perks[i]);
                int has = run.Has(perks[i]);
                cards[i] = (heading, "\n" + text + (has > 0 ? $"\n\nУже взято: {has}" : ""));
            }
            Pause(true);
            Offer("Осада отбита", "Выбери усиление до конца забега:", cards, "", chosen => run.Take(perks[chosen]));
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
            if (!on) hud.HideScreen();
        }

        void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            // A long hitch must not turn into a long jump of the simulation.
            float seconds = Mathf.Min(Time.deltaTime, 0.1f);

            if (playing)
            {
                time += seconds;
                Choose(keys);
                player.Play(seconds);
                float before = run.Health;
                run.Tick(seconds, player.Feet);
                siege.Tick(seconds, player.Body);
                if (run.Health < before - 5f) sounds.Play("hurt");
                React(seconds);
                OfferPerk(seconds);
                saveIn -= seconds;
                if (saveIn <= 0f && run.State == RunState.Playing) StoreAside();
                if (keys.escapeKey.wasPressedThisFrame && run.State == RunState.Playing)
                {
                    Pause(true);
                    pauseText = Build() + "\n\n" + Controls + "\n\n" + (Store() ? "Игра сохранена" : "Не удалось сохранить игру") +
                        "\nEnter — продолжить    R — новая шахта    Q — выйти";
                    hud.ShowScreen("Пауза", pauseText);
                }
            }
            else if (pick != null)
            {
                ChooseCard(keys);
            }
            else if (keys.rKey.wasPressedThisFrame && time > 0f)
            {
                if (run.State == RunState.Playing && !sureAboutNew)
                {
                    sureAboutNew = true;
                    hud.ShowScreen("Новая шахта?", $"Эта пропадёт: {Progress()}.\n\nR — да, начать новую    Enter — вернуться");
                    return;
                }
                Forget();
                run = null;
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            }
            else if (keys.enterKey.wasPressedThisFrame && run.State == RunState.Playing)
            {
                Pause(false);
            }
            else if (keys.qKey.wasPressedThisFrame && time > 0f)
            {
                Application.Quit();
            }

            Layer layer = Generator.LayerAt(run.World, player.Feet.Y);
            sounds.Follow(layer, siege.Attacked && layer == Layer.Surface, siege.Keeper != null);
            siegeView.Draw(playing ? seconds : 0f);
            float power = run.LampOn ? Mathf.Clamp01(0.35f + run.Oil / 40f) : 0f;
            view.Draw(player.LampPosition, power, layer, siege.Sun, Time.unscaledDeltaTime, player.Target, run.MiningProgress);
            hud.Refresh(run, siege, player.Body, player.Yaw, seconds);
        }

        void Choose(Keyboard keys)
        {
            if (keys.tabKey.wasPressedThisFrame) hud.ToggleCraft();
            for (int i = 0; i < 8; i++)
            {
                KeyControl digit = keys[(Key)((int)Key.Digit1 + i)];
                if (!digit.wasPressedThisFrame) continue;
                if (!hud.CraftOpen) hud.Select(i);
                else if (Hud.RecipeAt(i) is Recipe recipe) sounds.Play(run.Craft(recipe) ? "craft" : "deny");
            }
            float wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
            if (wheel != 0f) hud.Scroll(wheel > 0f ? -1 : 1);
        }

        void React(float seconds)
        {
            deepest = Mathf.Min(deepest, player.Feet.Y);
            ReactToSiege();

            creakIn -= seconds;
            if (run.CaveIn.CrackingCount > 0 && creakIn <= 0f)
            {
                foreach (Cell cell in run.CaveIn.Cracking)
                {
                    sounds.Play("creak", WorldView.Centre(cell));
                    break;
                }
                creakIn = 1.1f;
            }

            if (run.Falls.Count > 0)
            {
                float nearest = float.MaxValue;
                Vector3 where = Vector3.zero;
                int bursts = 0;
                foreach (Fall fall in run.Falls)
                {
                    Vector3 at = WorldView.Centre(fall.To);
                    float away = Vector3.Distance(at, player.LampPosition);
                    if (away < nearest)
                    {
                        nearest = away;
                        where = at;
                    }
                    if (++bursts <= 40) view.Burst(fall.To.Up, fall.Was, 10);
                }
                sounds.Play("collapse", where, Mathf.Clamp01(0.35f + run.Falls.Count * 0.06f));
            }

            bool lowOil = run.Oil < 30f;
            if (lowOil && !warnedOil)
            {
                sounds.Play("lamp_low");
                hud.Say(run.Oil > 0f ? "Масло кончается: добавь уголь (Tab, 3)" : "Лампа погасла");
            }
            warnedOil = lowOil;
            bool dark = run.InDark > 1f;
            if (dark && !warnedDark) hud.Say("Слишком темно. Зажги лампу или поставь факел");
            warnedDark = dark;

            if (run.State == RunState.Playing) return;
            Forget();
            bool won = run.State == RunState.Won;
            sounds.Play(won ? "win" : "lose");
            Pause(true);
            hud.ShowScreen(won ? "Сердце твоё" : siege.Hearth <= 0f ? "Горн погас" : "Шахта забрала тебя", "Итог: " + Progress() + "\n\nR — новая шахта    Q — выйти");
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
                        hud.Say(player.Feet.Y < Generator.Ground(run.World) - 6 ? "Осада началась! Держи H, чтобы вернуться к Горну" : "Осада началась! Защити Горн", 5f);
                        break;
                    case SiegeEvent.Ends:
                        sounds.Play("siege_ends");
                        hud.Say("Осада отбита! До следующей три дня", 5f);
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
                    case SiegeEvent.HearthHurt:
                        sounds.Play("hearth_hurt", at, 0.8f);
                        view.Burst(cell.Up, Block.Hearth, 8);
                        break;
                    case SiegeEvent.WallHit:
                        sounds.Play("dig_stone", at, 0.7f);
                        view.Burst(cell, run.World.Get(cell), 5);
                        break;
                    case SiegeEvent.WallBreaks:
                        sounds.Play("break", at);
                        view.Burst(cell, Block.Rubble, 18);
                        break;
                }
            }

            float left = siege.Attacked ? float.MaxValue : siege.UntilSiege;
            if (left <= 60f && lastWarning > 60f && lastWarning < float.MaxValue) hud.Say("До осады минута. Держи H, чтобы вернуться к Горну", 5f);
            lastWarning = left;
        }

        string Progress()
        {
            int ground = Generator.Ground(run.World);
            return $"осад отбито {siege.Beaten}, глубина {Mathf.Max(0f, ground - deepest):0} м, время {(int)time / 60}:{(int)time % 60:00}";
        }

        Save Current() => new Save
        {
            Run = run, Siege = siege, Body = player.Body, Yaw = player.Yaw, Pitch = player.Pitch,
            Time = time, Deepest = deepest, Slot = hud.Slot
        };

        /// <summary>Saves without holding up the game: only the copy is made here, the rest on another thread.</summary>
        void StoreAside()
        {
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
            FinishWriting();
            slot.Delete();
        }

        bool Store()
        {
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

        // Covers Alt+F4 and closing the window. A run that has not begun is not worth keeping.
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
