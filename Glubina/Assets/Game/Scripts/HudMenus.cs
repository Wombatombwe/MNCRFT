using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Glubina
{
    /// <summary>One thing to choose: a picture, a name and what it means.</summary>
    public readonly struct Choice
    {
        public readonly string Glyph, Title, Text;
        public readonly bool Closed;

        public Choice(string glyph, string title, string text, bool closed = false) => (Glyph, Title, Text, Closed) = (glyph, title, text, closed);
    }

    /// <summary>One line of a list.</summary>
    public readonly struct Row
    {
        public readonly string Glyph, Title, Text, Value;
        public readonly bool Open;

        public Row(string glyph, string title, string text, string value, bool open = true) => (Glyph, Title, Text, Value, Open) = (glyph, title, text, value, open);
    }

    /// <summary>A button that does the same as a key.</summary>
    public readonly struct Press
    {
        public readonly Key Key;
        public readonly string Name, Text;

        public Press(Key key, string name, string text) => (Key, Name, Text) = (key, name, text);
    }

    /// <summary>The screens that stop the game: title, pause, cards and lists.</summary>
    public sealed partial class Hud
    {
        const int MaxCards = 5, MaxRows = 17, MaxPresses = 6;
        const float CardWidth = 400f, CardStep = 424f, ValueWidth = 370f, RowStep = 46f;

        sealed class CardView
        {
            public RectTransform Area;
            public Image On, Chosen;
            public RawImage Glyph;
            public Text Title, Text;
            public float Mark;
        }

        sealed class RowView
        {
            public RectTransform Area;
            public Image On;
            public RawImage Glyph;
            public Text Title, Text, Value;
            public float Mark;
        }

        sealed class PressView
        {
            public RectTransform Area;
            public Image On;
            public Text Name, KeyName;
            public RectTransform KeyArea;
            public Key Key;
            public float Mark;
        }

        GameObject screen;
        RectTransform stage;
        CanvasGroup screenGroup;
        RectTransform heading, list, help;
        Text title, details, note;
        readonly CardView[] cards = new CardView[MaxCards];
        float cardSize = 1f;
        readonly RowView[] rows = new RowView[MaxRows];
        readonly PressView[] presses = new PressView[MaxPresses];
        readonly List<Entry> entries = new List<Entry>();
        int markedCard, markedRow, shownPresses;
        string shownScreen;
        float screenTime;

        void MakeMenus()
        {
            RectTransform cover = Ui.Spread(Ui.Picture(transform, "Screen", null, Ui.Half, Vector2.zero, Vector2.zero, new Color(0.025f, 0.023f, 0.028f, 0.72f)).rectTransform);
            screen = cover.gameObject;
            screenGroup = Ui.Group(cover);
            Ui.Spread(Ui.Picture(cover, "Rim", "vignette", Ui.Half, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.8f)).rectTransform);
            stage = Ui.Node(cover, "Stage", Ui.Half, Vector2.zero, new Vector2(1920f, 1080f));

            heading = Ui.Node(stage, "Heading", Ui.Half, Vector2.zero, new Vector2(1600f, 130f));
            title = Ui.Words(heading, "Title", Ui.Half, new Vector2(0f, 14f), new Vector2(1600f, 120f), Ui.Huge, TextAnchor.MiddleCenter, Ui.Gold, "Title");
            Ui.Picture(heading, "Line", "line", Ui.Bottom, new Vector2(0f, -4f), new Vector2(760f, 22f), Color.white);
            details = Ui.Words(stage, "Details", Ui.Half, Vector2.zero, new Vector2(1240f, 100f), Ui.Usual + 1, TextAnchor.UpperCenter, Ui.Bright);
            details.rectTransform.pivot = Ui.Top;
            details.lineSpacing = 1.2f;
            note = Ui.Words(stage, "Note", Ui.Half, Vector2.zero, new Vector2(1240f, 34f), Ui.Usual, TextAnchor.MiddleCenter, Ui.Gold, "Strong");

            for (int i = 0; i < MaxCards; i++)
            {
                var card = cards[i] = new CardView();
                card.Area = Ui.Picture(stage, "Card", "panel", Ui.Half, Vector2.zero, new Vector2(CardWidth, 430f), Color.white).rectTransform;
                card.On = Ui.Picture(card.Area, "On", "rise", Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
                Ui.Spread(card.On.rectTransform, -12f);
                Ui.Picture(card.Area, "Place", "lozenge", Ui.Top, new Vector2(0f, -26f), Vector2.one * 124f, Color.white);
                card.Glyph = Ui.Glyph(card.Area, "warrior", Ui.Top, new Vector2(0f, -61f), 54f, Ui.Gold);
                card.Title = Ui.Words(card.Area, "Title", Ui.Top, new Vector2(0f, -156f), new Vector2(CardWidth - 36f, 42f), Ui.Large + 4, TextAnchor.MiddleCenter, Ui.Gold, "Title");
                card.Title.resizeTextForBestFit = true;
                card.Title.resizeTextMinSize = Ui.Usual;
                card.Title.resizeTextMaxSize = Ui.Large + 4;
                card.Title.verticalOverflow = VerticalWrapMode.Truncate;
                Ui.Picture(card.Area, "Line", "line", Ui.Top, new Vector2(0f, -198f), new Vector2(CardWidth - 80f, 18f), Color.white);
                card.Text = Ui.Words(card.Area, "Text", Ui.Top, new Vector2(0f, -224f), new Vector2(CardWidth - 64f, 180f), Ui.Small + 2, TextAnchor.UpperCenter, Ui.Bright);
                card.Text.lineSpacing = 1.12f;
                card.Chosen = Ui.Picture(card.Area, "Chosen", "chosen", Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
                Ui.Spread(card.Chosen.rectTransform, 5f);
                Image key = Ui.Picture(card.Area, "Key", "key", Ui.TopLeft, new Vector2(26f, -26f), Vector2.one * 34f, Color.white);
                Text digit = Ui.Words(key.transform, "Name", Ui.Half, new Vector2(0f, 2f), Vector2.one * 34f, Ui.Small, TextAnchor.MiddleCenter, new Color(0.13f, 0.11f, 0.1f), "Strong");
                Destroy(digit.GetComponent<Shadow>());
                digit.text = (i + 1).ToString();
            }

            list = Ui.Node(stage, "List", Ui.Half, Vector2.zero, new Vector2(1320f, 760f));
            for (int i = 0; i < MaxRows; i++)
            {
                var row = rows[i] = new RowView();
                row.Area = Ui.Picture(list, "Row", "button", Ui.Top, new Vector2(0f, -i * RowStep), new Vector2(1320f, RowStep - 3f), Color.white).rectTransform;
                row.On = Ui.Picture(row.Area, "On", "button_on", Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
                Ui.Spread(row.On.rectTransform);
                row.Glyph = Ui.Glyph(row.Area, "settings", Ui.Left, new Vector2(20f, 0f), 28f, Ui.Gold);
                row.Title = Ui.Words(row.Area, "Title", Ui.Left, new Vector2(62f, 0f), new Vector2(350f, 40f), Ui.Usual + 1, TextAnchor.MiddleLeft, Ui.Bright, "Strong");
                row.Text = Ui.Words(row.Area, "Text", Ui.Left, new Vector2(400f, 0f), new Vector2(690f, 40f), Ui.Small + 1, TextAnchor.MiddleLeft, Ui.Soft);
                row.Value = Ui.Words(row.Area, "Value", Ui.Right, new Vector2(-24f, 0f), new Vector2(ValueWidth, 40f), Ui.Usual, TextAnchor.MiddleRight, Ui.Gold, "Strong");
            }

            for (int i = 0; i < MaxPresses; i++)
            {
                var press = presses[i] = new PressView();
                press.Area = Ui.Picture(stage, "Button", "button", Ui.Half, Vector2.zero, new Vector2(420f, 54f), Color.white).rectTransform;
                press.On = Ui.Picture(press.Area, "On", "button_on", Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
                Ui.Spread(press.On.rectTransform);
                press.Name = Ui.Words(press.Area, "Name", Ui.Left, new Vector2(28f, 0f), new Vector2(330f, 40f), Ui.Usual + 1, TextAnchor.MiddleLeft, Ui.Bright, "Strong");
                Image key = Ui.Picture(press.Area, "Key", "key", Ui.Right, new Vector2(-16f, 0f), Vector2.one * 32f, Color.white);
                press.KeyArea = key.rectTransform;
                press.KeyName = Ui.Words(key.transform, "Name", Ui.Half, new Vector2(0f, 2f), new Vector2(120f, 32f), Ui.Tiny, TextAnchor.MiddleCenter, new Color(0.13f, 0.11f, 0.1f), "Strong");
                Destroy(press.KeyName.GetComponent<Shadow>());
            }

            // How to play, below everything else.
            help = Ui.Picture(stage, "Help", "shade", Ui.Half, new Vector2(0f, -426f), new Vector2(1760f, 200f), new Color(0f, 0f, 0f, 0.55f)).rectTransform;
            string[] lines =
            {
                "WASD — идти    Shift — бег    Пробел — прыжок    1–9 — выбрать вещь    Колесо — перебирать вещи",
                "ЛКМ — копать или бить    ПКМ — поставить, съесть, вспахать, полить    E — говорить, открывать, собирать урожай    T — своё поселение    V — вид    B — жест",
                "Ctrl — перекат    ПКМ (держать) — блок оружием    R — парировать    СКМ — следить за врагом",
                "Q — особый удар    H (держать) — рог: домой и обратно    F — лампа    G — поесть    Tab — сумка и ремесло    Esc — пауза"
            };
            for (int i = 0; i < lines.Length; i++) new KeyLine(help, "Keys", Ui.Half, new Vector2(0f, 69f - 46f * i), Ui.Small, TextAnchor.MiddleCenter).Set(lines[i]);
            screen.SetActive(false);
        }

        /// <summary>Starts a screen: what is not asked for afterwards stays hidden.</summary>
        void Cover(string kind, string words, string text)
        {
            bool again = screen.activeSelf && shownScreen == kind + words;
            shownScreen = kind + words;
            if (!again) screenTime = screen.activeSelf ? 0.08f : 0f;
            screen.SetActive(true);
            playing.SetActive(false);
            Bags.Close();
            entries.Clear();
            title.text = words;
            details.text = text;
            details.rectTransform.sizeDelta = new Vector2(1240f, 100f);
            details.fontSize = Ui.Usual + 1;
            note.text = "";
            foreach (CardView card in cards) card.Area.gameObject.SetActive(false);
            foreach (PressView press in presses) press.Area.gameObject.SetActive(false);
            list.gameObject.SetActive(false);
            help.gameObject.SetActive(false);
            shownPresses = 0;
        }

        void Come(RectTransform part, Vector2 at, float wait, Vector2 from)
        {
            part.anchoredPosition = at;
            entries.Add(new Entry(part, wait, from));
        }

        /// <summary>Buttons in a row, or one below the other.</summary>
        void Lay(IReadOnlyList<Press> wanted, float y, bool row, float wait)
        {
            float wide = row ? 330f : 460f;
            for (int i = 0; i < MaxPresses; i++)
            {
                presses[i].Area.gameObject.SetActive(i < wanted.Count);
                if (i >= wanted.Count) continue;
                PressView press = presses[i];
                press.Key = wanted[i].Key;
                press.Name.text = wanted[i].Text;
                press.KeyName.text = wanted[i].Name;
                press.KeyArea.sizeDelta = new Vector2(Mathf.Max(32f, press.KeyName.preferredWidth + 18f), 32f);
                float broad = row ? Mathf.Max(wide, press.Name.preferredWidth + press.KeyArea.sizeDelta.x + 74f) : wide;
                press.Area.sizeDelta = new Vector2(broad, 54f);
                press.Name.rectTransform.sizeDelta = new Vector2(broad - 60f, 40f);
            }
            float all = -16f, x;
            for (int i = 0; i < wanted.Count; i++) all += presses[i].Area.sizeDelta.x + 16f;
            x = -all / 2f;
            for (int i = 0; i < wanted.Count; i++)
            {
                float broad = presses[i].Area.sizeDelta.x;
                Come(presses[i].Area, row ? new Vector2(x + broad / 2f, y) : new Vector2(0f, y - i * 62f), wait + i * 0.04f, new Vector2(0f, -14f));
                x += broad + 16f;
            }
            shownPresses = wanted.Count;
        }

        /// <summary>A heading, some words and buttons.</summary>
        public void ShowScreen(string words, string text, IReadOnlyList<Press> wanted, bool controls)
        {
            Cover("screen", words, text);
            // All of it stands in the middle of what is left above the keys.
            float high = details.preferredHeight;
            if (high > 380f)
            {
                details.fontSize = Ui.Small;
                high = details.preferredHeight;
            }
            float whole = 150f + high + 40f + wanted.Count * 62f, room = controls ? 860f : 1000f;
            float y = (controls ? 505f : 460f) - Mathf.Max(0f, room - whole) * 0.42f;
            Come(heading, new Vector2(0f, y - 65f), 0f, new Vector2(0f, 24f));
            Come(details.rectTransform, new Vector2(0f, y - 156f), 0.06f, new Vector2(0f, -14f));
            Lay(wanted, y - 156f - high - 60f, false, 0.12f);
            help.gameObject.SetActive(controls);
            if (controls) Come(help, new Vector2(0f, -440f), 0.3f, new Vector2(0f, -20f));
        }

        /// <summary>A screen with a choice of cards.</summary>
        public void ShowCards(string words, string text, IReadOnlyList<Choice> choices, string below, IReadOnlyList<Press> wanted, bool controls)
        {
            Cover("cards", words, text);
            float top = controls ? 455f : 370f;
            Come(heading, new Vector2(0f, top), 0f, new Vector2(0f, 24f));
            Come(details.rectTransform, new Vector2(0f, top - 88f), 0.05f, new Vector2(0f, -10f));
            float middle = top - 100f - details.preferredHeight - 18f - 215f;
            // Five cards are a little smaller and take the room of four.
            cardSize = Mathf.Min(1f, 4f / Mathf.Max(1, choices.Count));
            for (int i = 0; i < choices.Count && i < MaxCards; i++)
            {
                CardView card = cards[i];
                card.Area.gameObject.SetActive(true);
                Ui.Draw(card.Glyph, choices[i].Glyph);
                card.Glyph.color = choices[i].Closed ? Ui.Faint : Ui.Gold;
                card.Title.text = choices[i].Title;
                card.Title.color = choices[i].Closed ? Ui.Soft : Ui.Gold;
                card.Text.text = choices[i].Text;
                Come(card.Area, new Vector2((i - (choices.Count - 1) / 2f) * CardStep * cardSize, middle), 0.1f + i * 0.05f, new Vector2(0f, -36f));
            }
            note.text = below;
            Come(note.rectTransform, new Vector2(0f, middle - 246f), 0.3f, Vector2.zero);
            Lay(wanted, middle - (below != "" ? 300f : 262f), true, 0.3f);
            help.gameObject.SetActive(controls);
            if (controls) Come(help, new Vector2(0f, -456f), 0.35f, new Vector2(0f, -20f));
        }

        public void MarkCard(int marked) => markedCard = marked;

        /// <summary>The card under a point of the screen, or -1.</summary>
        public int CardAt(Vector2 point) => System.Array.FindIndex(cards, c => Ui.Over(c.Area, point));

        /// <summary>The row of a list under a point of the screen, or -1.</summary>
        public int RowAt(Vector2 point)
        {
            int at = System.Array.FindIndex(rows, r => r.Area.gameObject.activeSelf && Ui.Over(r.Area, point));
            return at < 0 ? -1 : at + firstRow;
        }

        /// <summary>The key whose button is under a point of the screen, or none.</summary>
        public Key PressAt(Vector2 point)
        {
            for (int i = 0; i < shownPresses; i++)
                if (Ui.Over(presses[i].Area, point)) return presses[i].Key;
            return Key.None;
        }

        void ShowRow(int i, string glyph, string words, string text, string value, Color colour, Color valueColour)
        {
            RowView row = rows[i];
            Ui.Draw(row.Glyph, glyph);
            row.Glyph.color = new Color(Ui.Gold.r, Ui.Gold.g, Ui.Gold.b, colour.a);
            row.Title.text = words;
            row.Title.color = colour;
            row.Text.text = text;
            row.Text.color = new Color(Ui.Soft.r, Ui.Soft.g, Ui.Soft.b, colour.a);
            row.Value.text = value;
            row.Value.color = valueColour;
        }

        /// <summary>The line at the top: a long list moves along with the mark.</summary>
        int firstRow;
        const int RowsSeen = 12;

        /// <summary>A list of anything. Lines that are not open now are pale.</summary>
        public void ShowRows(string words, string text, IReadOnlyList<Row> all, int marked, string said, IReadOnlyList<Press> wanted)
        {
            int count = Mathf.Min(RowsSeen, all.Count), first = shownScreen == "list" + words ? firstRow : 0;
            first = Mathf.Clamp(first, Mathf.Max(0, marked - count + 1), marked);
            first = Mathf.Clamp(first, 0, all.Count - count);
            for (int i = 0; i < count; i++)
            {
                Row row = all[first + i];
                ShowRow(i, row.Glyph, row.Title, row.Text, row.Value, row.Open ? Ui.Bright : new Color(Ui.Bright.r, Ui.Bright.g, Ui.Bright.b, 0.6f), row.Open ? Ui.Gold : Ui.Faint);
            }
            ShowList(words, text, count, marked - first, said != "" || all.Count <= count ? said : $"{first + 1}–{first + count} из {all.Count}", wanted);
            firstRow = first;
        }

        void ShowList(string words, string text, int count, int marked, string said, IReadOnlyList<Press> wanted)
        {
            Cover("list", words, text);
            firstRow = 0;
            float high = text == "" ? 0f : Mathf.Max(50f, details.preferredHeight + 22f), whole = 150f + high + count * RowStep + 40f + 60f, y = Mathf.Min(520f, whole / 2f);
            Come(heading, new Vector2(0f, y - 65f), 0f, new Vector2(0f, 24f));
            Come(details.rectTransform, new Vector2(0f, y - 146f), 0.05f, new Vector2(0f, -10f));
            y -= 150f + high;
            list.gameObject.SetActive(true);
            list.pivot = Ui.Top;
            Come(list, new Vector2(0f, y), 0.08f, new Vector2(0f, -16f));
            for (int i = 0; i < MaxRows; i++) rows[i].Area.gameObject.SetActive(i < count);
            markedRow = marked;
            y -= count * RowStep;
            note.text = said;
            note.rectTransform.anchoredPosition = new Vector2(0f, y - 14f);
            Lay(wanted, y - 62f, true, 0.16f);
        }

        /// <summary>The list of things to buy with shards.</summary>
        public void ShowShop(Legacy legacy, int marked, string said)
        {
            for (int i = 0; i < Legacy.Count; i++)
            {
                var unlock = (Unlock)i;
                var (words, text) = Describe(unlock);
                int? price = legacy.Price(unlock);
                bool open = price == null || legacy.CanBuy(unlock);
                ShowRow(i, Glyph(unlock), words + (Legacy.Limit(unlock) > 1 ? $"  {legacy.Level(unlock)}/{Legacy.Limit(unlock)}" : ""), text, price is int cost ? Shards(cost) : "Открыто",
                    open ? Ui.Bright : new Color(Ui.Bright.r, Ui.Bright.g, Ui.Bright.b, 0.6f), price == null ? Ui.Good : open ? Ui.Gold : Ui.Faint);
            }
            ShowList("Открытия", $"У тебя {Shards(legacy.Shards)}. Купленное действует во всех новых мирах", Legacy.Count, marked, said,
                new[] { new Press(Key.Enter, "Enter", "Открыть отмеченное"), new Press(Key.Escape, "Esc", "К выбору героя") });
        }

        public void ShowSettings(IReadOnlyList<(string glyph, string title, string text, string value)> options, int marked, string said)
        {
            for (int i = 0; i < options.Count; i++) ShowRow(i, options[i].glyph, options[i].title, options[i].text, options[i].value, Ui.Bright, Ui.Gold);
            ShowList("Настройки", "", options.Count, marked, said, new[] { new Press(Key.Backspace, "Backspace", "Вернуть обычные"), new Press(Key.Escape, "Esc", "Назад") });
        }

        /// <summary>-1 on the left half of the words of a row's value, 1 on the right half, 0 elsewhere.</summary>
        public int SideOfValue(int row, Vector2 point)
        {
            row -= firstRow;
            RectTransform value = rows[row].Value.rectTransform;
            if (!RectTransformUtility.RectangleContainsScreenPoint(value, point)) return 0;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(value, point, null, out Vector2 local);
            // The words end at the right edge, and there is some room around the small arrows.
            float width = rows[row].Value.preferredWidth, fromMiddle = local.x - (value.rect.xMax - width / 2f);
            return Mathf.Abs(fromMiddle) > width / 2f + 24f ? 0 : fromMiddle < 0f ? -1 : 1;
        }

        public void HideScreen()
        {
            screen.SetActive(false);
            shownScreen = null;
            playing.SetActive(true);
            playingGroup.alpha = 0f;
        }

        // Menus live on while the game stands still.
        void Update()
        {
            if (!screen.activeSelf) return;
            float seconds = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            screenTime += seconds;
            screenGroup.alpha = Ui.Ease(screenTime / 0.18f);
            // Narrow screens show the same, only smaller.
            float room = ((RectTransform)transform).rect.width;
            stage.localScale = Vector3.one * Mathf.Min(1f, room / 1780f);
            foreach (Entry entry in entries) entry.Show(screenTime);
            for (int i = 0; i < MaxCards; i++)
            {
                CardView card = cards[i];
                card.Mark = Ui.Near(card.Mark, i == markedCard ? 1f : 0f, seconds, 16f);
                card.On.color = new Color(1f, 0.62f, 0.24f, 0.3f * card.Mark);
                card.Chosen.color = new Color(1f, 1f, 1f, card.Mark);
                card.Area.localScale = Vector3.one * (cardSize * (1f + 0.03f * card.Mark));
            }
            for (int i = 0; i < MaxRows; i++)
            {
                rows[i].Mark = Ui.Near(rows[i].Mark, i == markedRow ? 1f : 0f, seconds, 22f);
                rows[i].On.color = new Color(1f, 1f, 1f, rows[i].Mark);
            }
            Vector2 point = Mouse.current != null ? Mouse.current.position.ReadValue() : new Vector2(-1f, -1f);
            for (int i = 0; i < shownPresses; i++)
            {
                presses[i].Mark = Ui.Near(presses[i].Mark, Ui.Over(presses[i].Area, point) ? 1f : 0f, seconds, 18f);
                presses[i].On.color = new Color(1f, 1f, 1f, presses[i].Mark);
            }
        }
    }
}
