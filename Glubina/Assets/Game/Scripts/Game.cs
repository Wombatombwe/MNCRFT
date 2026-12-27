using System;
using System.IO;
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
            "Tab — сделать предмет    F — лампа    Esc — пауза";

        const float SaveEvery = 30f;

        [Tooltip("0 picks a new mine every time.")]
        [SerializeField] int seed;

        Run run;
        WorldView view;
        Sounds sounds;
        Player player;
        Hud hud;
        bool playing, warnedOil, warnedDark;
        bool sureAboutNew;
        float creakIn, deepest, time, saveIn = SaveEvery;
        SaveSlot slot;
        string pauseText;

        internal int Seed { set => seed = value; }
        /// <summary>Tests point this elsewhere, so they never touch the player's own save.</summary>
        internal static string SaveFolder;
        internal Run Run => run;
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
            }
            else
            {
                run = save.Run;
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
            eye.farClipPlane = 200f;
            eye.fieldOfView = 75f;

            view = new GameObject("World").AddComponent<WorldView>();
            sounds = new GameObject("Sounds").AddComponent<Sounds>();
            hud = new GameObject("Hud").AddComponent<Hud>();
            player = new GameObject("Player").AddComponent<Player>();
            view.Show(run);
            Body body = save != null ? save.Body : new Body(run.World, Generator.SpawnCell(run.World));
            player.Begin(run, view, sounds, hud, eye, body, save?.Yaw ?? 0f, save?.Pitch ?? 0f);
            deepest = save?.Deepest ?? player.Feet.Y;
            time = save?.Time ?? 0f;
            if (save != null) hud.Select(save.Slot);
            string choice = save == null ? "Enter — начать" : $"Enter — продолжить ({Progress()})    R — новая шахта";
            if (save == null && problem != null) choice = "Прошлое сохранение повреждено и не открылось.\n" + choice;
            pauseText = "На дне шахты бьётся Сердце. Спустись и достань его.\n" +
                "Береги масло в лампе и ставь опоры: широкий потолок не держится сам.\n\n" + Controls + "\n\n" + choice;
            hud.ShowScreen("Глубина", pauseText);
            Pause(true);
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
                if (run.Health < before - 5f) sounds.Play("hurt");
                React(seconds);
                saveIn -= seconds;
                if (saveIn <= 0f && run.State == RunState.Playing && !Store()) hud.Say("Не удалось сохранить игру");
                if (keys.escapeKey.wasPressedThisFrame && run.State == RunState.Playing)
                {
                    Pause(true);
                    pauseText = Controls + "\n\n" + (Store() ? "Игра сохранена" : "Не удалось сохранить игру") +
                        "\nEnter — продолжить    R — новая шахта    Q — выйти";
                    hud.ShowScreen("Пауза", pauseText);
                }
            }
            else if (keys.rKey.wasPressedThisFrame && time > 0f)
            {
                if (run.State == RunState.Playing && !sureAboutNew)
                {
                    sureAboutNew = true;
                    hud.ShowScreen("Новая шахта?", $"Эта пропадёт: {Progress()}.\n\nR — да, начать новую    Enter — вернуться");
                    return;
                }
                slot.Delete();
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
            sounds.Follow(layer);
            float power = run.LampOn ? Mathf.Clamp01(0.35f + run.Oil / 40f) : 0f;
            view.Draw(player.LampPosition, power, layer, Time.unscaledDeltaTime, player.Target, run.MiningProgress);
            hud.Refresh(run, player.Feet, seconds);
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
                player.Shake(Mathf.Clamp01(1f - nearest / 14f) * 0.55f);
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
            slot.Delete();
            bool won = run.State == RunState.Won;
            sounds.Play(won ? "win" : "lose");
            Pause(true);
            hud.ShowScreen(won ? "Сердце твоё" : "Шахта забрала тебя", "Итог: " + Progress() + "\n\nR — новая шахта    Q — выйти");
        }

        string Progress()
        {
            int ground = run.World.SizeY - Generator.SkyRows;
            return $"глубина {Mathf.Max(0f, ground - deepest):0} м, время {(int)time / 60}:{(int)time % 60:00}";
        }

        bool Store()
        {
            saveIn = SaveEvery;
            try
            {
                slot.Write(new Save
                {
                    Run = run, Body = player.Body, Yaw = player.Yaw, Pitch = player.Pitch,
                    Time = time, Deepest = deepest, Slot = hud.Slot
                });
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

        void OnDestroy() => Time.timeScale = 1f;
    }
}
