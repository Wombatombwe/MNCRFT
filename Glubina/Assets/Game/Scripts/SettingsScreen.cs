using System;
using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Glubina
{
    /// <summary>The list of settings: moves the mark and changes <see cref="Settings.Now"/>.</summary>
    public sealed class SettingsScreen
    {
        const float RepeatAfter = 0.4f, RepeatEvery = 0.07f;

        readonly Hud hud;
        readonly List<(string glyph, string title, string text, Func<string> value, Action<int> change)> options;
        int marked;
        float repeatAt;

        static Settings Now => Settings.Now;

        public SettingsScreen(Hud hud)
        {
            this.hud = hud;
            options = new List<(string, string, string, Func<string>, Action<int>)>
            {
                ("noise", "Громкость", "Общая", () => Now.volume + "%", by => Now.volume = Step(Now.volume, by, 10, 0, 100)),
                ("blood", "Звуки", "Удары, шаги, враги", () => Now.effects + "%", by => Now.effects = Step(Now.effects, by, 10, 0, 100)),
                ("horn", "Музыка", "", () => Now.music + "%", by => Now.music = Step(Now.music, by, 10, 0, 100)),
                ("cave", "Фон", "Ветер наверху и гул шахты", () => Now.ambience + "%", by => Now.ambience = Step(Now.ambience, by, 10, 0, 100)),
                ("haste", "Скорость мыши", "", () => Now.mouse + "%", by => Now.mouse = Step(Now.mouse, by, 10, 10, 300)),
                ("hand", "Мышь вверх-вниз", "", () => Now.invert ? "Наоборот" : "Обычно", by => Now.invert = !Now.invert),
                ("scout", "Угол обзора", "", () => Now.view + "°", by => Now.view = Step(Now.view, by, 5, 60, 100)),
                ("depth", "Дальность", "Как далеко видно землю. Ближе — быстрее", () => Now.distance == 0 ? "Близко" : Now.distance == 1 ? "Средне" : "Далеко",
                    by => Now.distance = Step(Now.distance, by, 1, 0, 2)),
                ("focus", "Чёткость", "Меньше — быстрее на слабой видеокарте", () => Now.scale + "%", by => Now.scale = Step(Now.scale, by, 10, 50, 100)),
                ("build", "Сглаживание", "Ровные края блоков", () => Now.smoothing == 0 ? "Нет" : Now.smoothing == 1 ? "2×" : "4×", by => Now.smoothing = Step(Now.smoothing, by, 1, 0, 2)),
                ("twin", "Синхронизация", "Кадры в такт монитору, без разрывов картинки", () => Now.sync ? "Да" : "Нет", by => Now.sync = !Now.sync),
                ("world", "Экран", "", () => Screen.fullScreen ? "Весь" : "Окно", by => SwitchScreen()),
                ("quest", "Подсказки", "Обучение в начале. Включить заново — с первой подсказки", () => Now.lesson < Lessons.Count ? "Да" : "Нет",
                    by => Now.lesson = Now.lesson < Lessons.Count ? Lessons.Count : 0),
                ("enemy", "Сложность", "Сила и живучесть врагов. Можно менять в любой момент", () => Hud.Name(Now.Level), by => Now.difficulty = Step(Now.difficulty, by, 1, 0, (int)Difficulty.Hard)),
                ("sun", "Графика", "Тени, вода, облака, трава. Проще — быстрее на слабой видеокарте", () => Hud.Name(Now.Beauty), by => Now.graphic = Step((int)Now.Beauty, by, 1, 0, (int)Beauty.High)),
                ("stock", "Блоки", "Новые — объёмные. Прежние — как были раньше", () => Now.Sculpted ? "Новые" : "Прежние", by => Now.blocks = 1 - Now.blocks),
                ("vigour", "Своё тело", "Видно, если посмотреть вниз. V — вид со стороны", () => Now.body ? "Видно" : "Скрыто", by => Now.body = !Now.body)
            };
        }

        static int Step(int value, int by, int step, int least, int most) => Mathf.Clamp(value + by * step, least, most);

        static void SwitchScreen()
        {
            Resolution whole = Screen.currentResolution;
            if (Screen.fullScreen) Screen.SetResolution(whole.width * 3 / 4, whole.height * 3 / 4, FullScreenMode.Windowed);
            else Screen.SetResolution(whole.width, whole.height, FullScreenMode.FullScreenWindow);
        }

        public void Show(string note)
        {
            var shown = new (string, string, string, string)[options.Count];
            for (int i = 0; i < shown.Length; i++) shown[i] = (options[i].glyph, options[i].title, options[i].text, $"‹  {options[i].value()}  ›");
            hud.ShowSettings(shown, marked, note != "" ? note : "Меняй стрелками или мышью по ‹ ›");
        }

        /// <summary>Reads input. True when a setting has changed.</summary>
        public bool Use(Keyboard keys, Mouse mouse, bool reset)
        {
            int before = marked;
            if (keys.downArrowKey.wasPressedThisFrame) marked = (marked + 1) % options.Count;
            if (keys.upArrowKey.wasPressedThisFrame) marked = (marked + options.Count - 1) % options.Count;
            int by = (Pressed(keys.rightArrowKey) ? 1 : 0) - (Pressed(keys.leftArrowKey) ? 1 : 0);
            if (mouse != null)
            {
                Vector2 point = mouse.position.ReadValue();
                int under = hud.RowAt(point);
                bool click = mouse.leftButton.wasPressedThisFrame;
                if (under >= 0 && (click || mouse.delta.ReadValue() != Vector2.zero)) marked = under;
                if (under >= 0 && click) by = hud.SideOfValue(under, point);
            }
            if (keys.backspaceKey.wasPressedThisFrame || reset)
            {
                Settings.Reset();
                return true;
            }
            if (by != 0)
            {
                options[marked].change(by);
                return true;
            }
            // Also shows a screen mode changed a moment ago or with Alt+Enter.
            if (marked != before || Time.frameCount % 15 == 0) Show("");
            return false;
        }

        // A held arrow keeps changing the value.
        bool Pressed(KeyControl key)
        {
            if (key.wasPressedThisFrame)
            {
                repeatAt = Time.unscaledTime + RepeatAfter;
                return true;
            }
            if (!key.isPressed || Time.unscaledTime < repeatAt) return false;
            repeatAt = Time.unscaledTime + RepeatEvery;
            return true;
        }
    }
}
