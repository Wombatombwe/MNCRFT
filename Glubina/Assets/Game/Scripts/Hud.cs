using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Glubina
{
    /// <summary>All on-screen text and bars, built in code.</summary>
    public sealed class Hud : MonoBehaviour
    {
        static readonly Block[] Slots =
        {
            Block.Support, Block.Torch, Block.Dirt, Block.Stone, Block.Rubble, Block.Timber, Block.Slate, Block.Basalt,
            Block.Spikes, Block.Keg, Block.Turret, Block.Planks, Block.Pump, Block.Mushroom, Block.Bush, Block.Hearth,
            // The second row: machines.
            Block.Door, Block.Hatch, Block.Lever, Block.Plate, Block.Cord, Block.Rail, Block.Cart
        };
        const int FirstRow = 16, MachineRecipe = 13;

        static readonly (Recipe recipe, string text)[] Recipes =
        {
            (Recipe.Supports, "3 опоры — 1 корень"),
            (Recipe.Torches, "4 факела — 1 корень, 1 уголь"),
            (Recipe.LampOil, "Масло в лампу — 1 уголь"),
            (Recipe.IronPick, "Железная кирка — 3 железа, 1 корень"),
            (Recipe.CrystalPick, "Кристальная кирка — 3 кристалла, 1 корень"),
            (Recipe.IronWeapon, "Железный {0} — 4 железа, 1 корень"),
            (Recipe.CrystalWeapon, "Кристальный {0} — 4 кристалла, 1 корень"),
            (Recipe.Spikes, "Шипы, 3 штуки — 1 железо, 1 корень"),
            (Recipe.Kegs, "2 бочки с порохом — 3 угля, 1 корень"),
            (Recipe.Turret, "Самострел — 4 железа, 2 корня"),
            (Recipe.Planks, "4 доски — 1 корень"),
            (Recipe.Stew, "Похлёбка — 2 гриба, 2 ягоды, только у Горна"),
            (Recipe.Pump, "Насос: пьёт воду и газ — 3 железа, 2 корня"),
            (Recipe.Door, "Дверь — 2 корня"),
            (Recipe.Hatches, "2 люка — 1 железо, 2 корня"),
            (Recipe.Lever, "Рычаг — 1 камень, 1 корень"),
            (Recipe.Plates, "2 плиты — 1 железо, 2 камня"),
            (Recipe.Cord, "Шнур, 12 штук — 1 железо"),
            (Recipe.Rails, "Рельсы, 16 штук — 2 железа, 1 корень"),
            (Recipe.Cart, "Вагонетка — 4 железа, 1 корень")
        };

        static readonly Color Bright = new Color(0.96f, 0.92f, 0.84f), Dim = new Color(0.96f, 0.92f, 0.84f, 0.4f);
        static readonly Color Back = new Color(0.05f, 0.045f, 0.05f, 0.72f);

        readonly Text[] counts = new Text[Slots.Length];
        readonly Image[] frames = new Image[Slots.Length];
        readonly RawImage[] icons = new RawImage[Slots.Length];
        readonly Text[] recipeLines = new Text[MachineRecipe];
        Font font;
        const float CompassWidth = 560f, CompassAngle = 180f;
        const int MaxEnemyMarks = 24;
        const float FogMarks = 16f;
        readonly Image[] enemyMarks = new Image[MaxEnemyMarks];
        const int MaxCards = 4;
        const float CardStep = 490f, CardWidth = 460f;
        const int MaxRows = 16;
        const float ValueWidth = 260f;
        readonly Image[] rows = new Image[MaxRows];
        readonly Text[] rowTitles = new Text[MaxRows], rowTexts = new Text[MaxRows], rowValues = new Text[MaxRows];
        Text prompt, nearby, held;
        Image siteMark;
        GameObject list, lesson;
        Text lessonTitle, lessonText;
        readonly Image[] cards = new Image[MaxCards];
        readonly Text[] cardTitles = new Text[MaxCards], cardTexts = new Text[MaxCards];
        Text footer;
        Image health, food, oil, hurt, noise, hearthMark, heartMark;
        GameObject noiseBar, keeperBar, breathBar;
        Image breath, wet;
        Image keeper;
        Text keeperName;
        Text memory;
        Text day, place, goal, message, supplies, title, details;
        GameObject craft, screen, playing, row;
        Text craftTitle;
        /// <summary>0 for the first page of things to make, 1 for machines.</summary>
        int craftPage;
        int selected, lastMachine = FirstRow;
        bool machines;
        float messageLeft, lastHealth = Run.MaxHealth, hurtShown;

        public Block Selected => Slots[selected];
        public int Slot => selected;
        public bool CraftOpen => craft.activeSelf;

        void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;

            hurt = Box(transform, "Hurt", new Vector2(0, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero, new Color(0.6f, 0.05f, 0.03f, 0f));
            hurt.rectTransform.sizeDelta = Vector2.zero;
            wet = Box(transform, "Wet", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            playing = Group("Playing");
            Transform root = playing.transform;
            Middle(Box(root, "Aim", Half, Half, Vector2.zero, new Vector2(5, 5), new Color(1f, 1f, 1f, 0.8f)));

            place = Label(root, "Place", new Vector2(0, 1), new Vector2(40, -32), new Vector2(700, 46), 34, TextAnchor.UpperLeft);
            goal = Label(root, "Goal", new Vector2(0, 1), new Vector2(40, -78), new Vector2(900, 36), 24, TextAnchor.UpperLeft);
            Image lessonBack = Box(root, "Lesson", new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -140), new Vector2(560, 190), Back);
            lessonBack.rectTransform.pivot = new Vector2(0, 1);
            lesson = lessonBack.gameObject;
            lessonTitle = Label(lesson.transform, "Title", new Vector2(0, 1), new Vector2(20, -14), new Vector2(520, 34), 26, TextAnchor.UpperLeft);
            lessonText = Label(lesson.transform, "Text", new Vector2(0, 1), new Vector2(20, -54), new Vector2(520, 130), 23, TextAnchor.UpperLeft);
            lessonText.lineSpacing = 1.1f;
            lesson.SetActive(false);
            held = Label(root, "Held", new Vector2(0.5f, 0), new Vector2(0, 108), new Vector2(900, 32), 22, TextAnchor.LowerCenter);
            nearby = Label(root, "Nearby", new Vector2(0, 1), new Vector2(40, -108), new Vector2(900, 32), 22, TextAnchor.UpperLeft);
            prompt = Label(root, "Prompt", Half, new Vector2(0, -56), new Vector2(900, 40), 27, TextAnchor.MiddleCenter);
            message = Label(root, "Message", Half, new Vector2(0, -130), new Vector2(1100, 44), 28, TextAnchor.MiddleCenter);
            supplies = Label(root, "Supplies", new Vector2(1, 1), new Vector2(-40, -32), new Vector2(420, 330), 24, TextAnchor.UpperRight);
            Transform compass = Box(root, "Compass", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(CompassWidth + 20, 8), Back).transform;
            for (int i = 0; i < MaxEnemyMarks; i++) enemyMarks[i] = Mark(compass, new Vector2(7, 14), new Color(0.95f, 0.9f, 0.85f));
            siteMark = Mark(compass, new Vector2(10, 20), Color.white);
            heartMark = Mark(compass, new Vector2(10, 26), new Color(0.88f, 0.2f, 0.24f));
            hearthMark = Mark(compass, new Vector2(10, 26), new Color(0.98f, 0.66f, 0.22f));
            day = Label(root, "Day", new Vector2(0.5f, 1), new Vector2(0, -72), new Vector2(900, 40), 28, TextAnchor.UpperCenter);
            memory = Label(root, "Memory", new Vector2(0.5f, 1), new Vector2(0, -108), new Vector2(1000, 30), 21, TextAnchor.UpperCenter);
            memory.color = new Color(0.96f, 0.78f, 0.56f, 0.85f);
            Image noiseBack = Box(root, "Noise", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -148), new Vector2(260, 10), Back);
            noiseBar = noiseBack.gameObject;
            noise = Box(noiseBack.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Bright);
            Label(noiseBack.transform, "Name", new Vector2(0, 0.5f), new Vector2(-72, 0), new Vector2(64, 30), 20, TextAnchor.MiddleRight).text = "Шум";
            Image keeperBack = Box(root, "Keeper", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 190), new Vector2(900, 20), Back);
            keeperBar = keeperBack.gameObject;
            keeper = Box(keeperBack.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.86f, 0.3f, 0.12f));
            keeperName = Label(keeperBack.transform, "Name", new Vector2(0.5f, 1), new Vector2(0, 40), new Vector2(900, 36), 27, TextAnchor.MiddleCenter);
            keeperBar.SetActive(false);
            Image breathBack = Box(root, "Breath", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 160), new Vector2(360, 16), Back);
            breathBar = breathBack.gameObject;
            breath = Box(breathBack.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Bright);
            Label(breathBack.transform, "Name", new Vector2(0, 0.5f), new Vector2(-92, 0), new Vector2(84, 30), 20, TextAnchor.MiddleRight).text = "Воздух";
            breathBar.SetActive(false);
            health = Bar(root, "Здоровье", 122, new Color(0.78f, 0.25f, 0.2f));
            food = Bar(root, "Еда", 84, new Color(0.55f, 0.72f, 0.3f));
            oil = Bar(root, "Масло", 46, new Color(0.93f, 0.66f, 0.26f));

            row = Group("Machines");
            row.transform.SetParent(root, false);
            Label(row.transform, "Key", new Vector2(0.5f, 0), new Vector2(-262, 122), new Vector2(40, 32), 22, TextAnchor.MiddleCenter).text = "X";
            for (int i = 0; i < Slots.Length; i++)
            {
                bool second = i >= FirstRow;
                float x = second ? (i - FirstRow - (Slots.Length - FirstRow - 1) / 2f) * 66f : (i - (FirstRow - 1) / 2f) * 66f;
                frames[i] = Box(second ? row.transform : root, "Slot", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(x, second ? 138 : 72), new Vector2(62, 62), Back);
                icons[i] = new GameObject("Icon").AddComponent<RawImage>();
                icons[i].transform.SetParent(frames[i].transform, false);
                icons[i].uvRect = WorldView.TileArea((int)Slots[i]);
                icons[i].rectTransform.sizeDelta = new Vector2(54, 54);
                counts[i] = Label(frames[i].transform, "Count", new Vector2(1, 0), new Vector2(-4, 1), new Vector2(58, 26), 20, TextAnchor.LowerRight);
            }

            Adjust();

            craft = Box(root, "Craft", Half, Half, new Vector2(0, 60), new Vector2(760, 696), new Color(0.05f, 0.045f, 0.05f, 0.93f)).gameObject;
            craftTitle = Label(craft.transform, "Title", new Vector2(0, 1), new Vector2(30, -22), new Vector2(700, 40), 30, TextAnchor.UpperLeft);
            for (int i = 0; i < MachineRecipe; i++)
                recipeLines[i] = Label(craft.transform, "Recipe", new Vector2(0, 1), new Vector2(30, -80 - i * 46), new Vector2(700, 40), 26, TextAnchor.UpperLeft);
            craft.SetActive(false);

            Image cover = Box(transform, "Screen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.028f, 0.035f, 0.82f));
            cover.rectTransform.sizeDelta = Vector2.zero;
            screen = cover.gameObject;
            title = Label(screen.transform, "Title", Half, new Vector2(0, 210), new Vector2(1500, 130), 96, TextAnchor.MiddleCenter);
            details = Label(screen.transform, "Details", Half, new Vector2(0, -110), new Vector2(1400, 520), 30, TextAnchor.MiddleCenter);
            details.lineSpacing = 1.25f;
            for (int i = 0; i < MaxCards; i++)
            {
                cards[i] = Box(screen.transform, "Card", Half, Half, new Vector2((i - 1) * CardStep, -50), new Vector2(CardWidth, 300), Back);
                cardTitles[i] = Label(cards[i].transform, "Title", new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(420, 50), 36, TextAnchor.UpperCenter);
                cardTexts[i] = Label(cards[i].transform, "Text", new Vector2(0.5f, 1), new Vector2(0, -92), new Vector2(400, 200), 25, TextAnchor.UpperCenter);
                cardTexts[i].lineSpacing = 1.15f;
            }
            list = Group("List");
            list.transform.SetParent(screen.transform, false);
            for (int i = 0; i < MaxRows; i++)
            {
                rows[i] = Box(list.transform, "Row", Half, Half, new Vector2(0, 258 - i * 52), new Vector2(1320, 47), Back);
                rowTitles[i] = Label(rows[i].transform, "Title", new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(380, 40), 27, TextAnchor.MiddleLeft);
                rowTexts[i] = Label(rows[i].transform, "Text", new Vector2(0, 0.5f), new Vector2(400, 0), new Vector2(700, 40), 23, TextAnchor.MiddleLeft);
                rowValues[i] = Label(rows[i].transform, "Value", new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(ValueWidth, 40), 25, TextAnchor.MiddleRight);
            }
            list.SetActive(false);
            footer = Label(screen.transform, "Footer", Half, new Vector2(0, -350), new Vector2(1500, 220), 25, TextAnchor.MiddleCenter);
            footer.lineSpacing = 1.2f;
        }

        /// <summary>The blocks in the quick bar look like those in the world. Call after the settings have changed.</summary>
        public void Adjust()
        {
            Texture atlas = Art.Load<Texture2D>(Settings.Now.Sculpted ? "Textures/sculpt_icons" : "Textures/icons");
            foreach (RawImage icon in icons) icon.texture = atlas;
        }

        static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        public void ShowScreen(string heading, string text)
        {
            title.rectTransform.anchoredPosition = new Vector2(0, 210);
            details.rectTransform.anchoredPosition = new Vector2(0, -110);
            foreach (Image card in cards) card.gameObject.SetActive(false);
            list.SetActive(false);
            footer.text = "";
            Cover(heading, text);
            // A long text gets smaller letters and starts right below the heading.
            if (details.preferredHeight > 640f) details.fontSize = 25;
            details.rectTransform.anchoredPosition = new Vector2(0, Mathf.Min(-110f, 130f - details.preferredHeight / 2f));
        }

        /// <summary>A screen with a choice of cards.</summary>
        public void ShowCards(string heading, string text, IReadOnlyList<(string title, string text)> choices, string below)
        {
            title.rectTransform.anchoredPosition = new Vector2(0, 360);
            details.rectTransform.anchoredPosition = new Vector2(0, 205);
            footer.rectTransform.anchoredPosition = new Vector2(0, -375);
            list.SetActive(false);
            // Four cards have to fit where three do.
            float narrow = choices.Count > 3 ? 0.83f : 1f;
            for (int i = 0; i < MaxCards; i++)
            {
                cards[i].gameObject.SetActive(i < choices.Count);
                if (i >= choices.Count) continue;
                cards[i].rectTransform.anchoredPosition = new Vector2((i - (choices.Count - 1) / 2f) * CardStep * narrow, -50);
                cards[i].rectTransform.sizeDelta = new Vector2(CardWidth * narrow, narrow < 1f ? 330 : 300);
                cardTitles[i].rectTransform.sizeDelta = new Vector2(CardWidth * narrow - 40, 50);
                cardTexts[i].rectTransform.sizeDelta = new Vector2(CardWidth * narrow - 40, 200);
                cardTitles[i].text = $"{i + 1}. {choices[i].title}";
                cardTexts[i].text = choices[i].text;
            }
            footer.text = below;
            Cover(heading, text);
        }

        public void MarkCard(int marked)
        {
            for (int i = 0; i < MaxCards; i++) cards[i].color = i == marked ? new Color(0.62f, 0.4f, 0.13f, 0.95f) : new Color(0.12f, 0.11f, 0.125f, 0.95f);
        }

        /// <summary>The card under a point of the screen, or -1.</summary>
        public int CardAt(Vector2 point)
        {
            for (int i = 0; i < MaxCards; i++)
                if (cards[i].gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(cards[i].rectTransform, point)) return i;
            return -1;
        }

        struct Row
        {
            public string Title, Text, Value;
            public Color Colour, ValueColour;
        }

        void ShowList(string heading, string text, IReadOnlyList<Row> shown, int marked, string below)
        {
            title.rectTransform.anchoredPosition = new Vector2(0, 430);
            details.rectTransform.anchoredPosition = new Vector2(0, 325);
            footer.rectTransform.anchoredPosition = new Vector2(0, shown.Count < 13 ? -410 : shown.Count < MaxRows ? -455 : -486);
            // The longest list starts higher, where others have their text.
            list.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, shown.Count < MaxRows ? 0 : 96);
            foreach (Image card in cards) card.gameObject.SetActive(false);
            list.SetActive(true);
            for (int i = 0; i < MaxRows; i++)
            {
                rows[i].gameObject.SetActive(i < shown.Count);
                if (i >= shown.Count) continue;
                rows[i].color = i == marked ? new Color(0.62f, 0.4f, 0.13f, 0.95f) : new Color(0.12f, 0.11f, 0.125f, 0.95f);
                rowTitles[i].text = shown[i].Title;
                rowTexts[i].text = shown[i].Text;
                rowValues[i].text = shown[i].Value;
                rowTitles[i].color = rowTexts[i].color = shown[i].Colour;
                rowValues[i].color = shown[i].ValueColour;
            }
            footer.text = below;
            Cover(heading, text);
        }

        /// <summary>The list of things to buy with shards.</summary>
        public void ShowShop(Legacy legacy, int marked, string below)
        {
            var shown = new Row[Legacy.Count];
            for (int i = 0; i < shown.Length; i++)
            {
                var unlock = (Unlock)i;
                var (heading, text) = Describe(unlock);
                int? price = legacy.Price(unlock);
                shown[i] = new Row
                {
                    Title = heading + (Legacy.Limit(unlock) > 1 ? $"  {legacy.Level(unlock)}/{Legacy.Limit(unlock)}" : ""), Text = text,
                    Value = price is int cost ? Shards(cost) : "Открыто",
                    Colour = price == null || legacy.CanBuy(unlock) ? Bright : new Color(0.96f, 0.92f, 0.84f, 0.55f),
                    ValueColour = price == null ? new Color(0.62f, 0.85f, 0.5f) : legacy.CanBuy(unlock) ? new Color(1f, 0.8f, 0.4f) : Dim
                };
            }
            ShowList("Открытия", $"У тебя {Shards(legacy.Shards)}. Купленное действует во всех новых мирах", shown, marked, below);
        }

        public void ShowSettings(IReadOnlyList<(string title, string text, string value)> options, int marked, string below)
        {
            var shown = new Row[options.Count];
            for (int i = 0; i < shown.Length; i++)
                shown[i] = new Row { Title = options[i].title, Text = options[i].text, Value = options[i].value, Colour = Bright, ValueColour = new Color(1f, 0.8f, 0.4f) };
            ShowList("Настройки", "", shown, marked, below);
        }

        /// <summary>-1 on the left half of the words of a row's value, 1 on the right half, 0 elsewhere.</summary>
        public int SideOfValue(int row, Vector2 point)
        {
            RectTransform value = rowValues[row].rectTransform;
            if (!RectTransformUtility.RectangleContainsScreenPoint(value, point)) return 0;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(value, point, null, out Vector2 local);
            // The words end at the right edge, and there is some room around the small arrows.
            float width = rowValues[row].preferredWidth, fromMiddle = local.x - (value.rect.xMax - width / 2f);
            return Mathf.Abs(fromMiddle) > width / 2f + 24f ? 0 : fromMiddle < 0f ? -1 : 1;
        }

        /// <summary>The row of a list under a point of the screen, or -1.</summary>
        public int RowAt(Vector2 point)
        {
            for (int i = 0; i < rows.Length; i++)
                if (rows[i].gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rows[i].rectTransform, point)) return i;
            return -1;
        }

        /// <summary>A number of shards in words: 1 осколок, 2 осколка, 5 осколков.</summary>
        public static string Shards(int count)
        {
            int last = count % 10, teen = count % 100;
            return count + (teen > 10 && teen < 15 ? " осколков" : last == 1 ? " осколок" : last > 1 && last < 5 ? " осколка" : " осколков");
        }

        void Cover(string heading, string text)
        {
            screen.SetActive(true);
            playing.SetActive(false);
            title.text = heading;
            details.fontSize = 30;
            details.text = text;
        }

        public void HideScreen()
        {
            screen.SetActive(false);
            playing.SetActive(true);
        }

        /// <summary>Nothing is being said.</summary>
        public bool Silent => messageLeft <= 0f;

        public void Say(string text, float seconds = 2.5f)
        {
            message.text = text;
            messageLeft = seconds;
        }

        static string KeyOf(int place) => place < 10 ? ((place + 1) % 10).ToString() : place == 10 ? "-" : place == 11 ? "=" : "Backspace";

        public void ToggleCraft()
        {
            craftPage = 0;
            craft.SetActive(!CraftOpen);
        }

        public void Select(int slot)
        {
            int count = machines ? Slots.Length : FirstRow;
            selected = (slot % count + count) % count;
            if (selected >= FirstRow) lastMachine = selected;
        }

        public void Scroll(int by) => Select(selected + by);

        /// <summary>From the usual things to the machines and back: in the open list, or in the rows below.</summary>
        public void ToMachines()
        {
            if (CraftOpen) craftPage = 1 - craftPage;
            else if (machines) Select(selected >= FirstRow ? 0 : lastMachine);
        }
        public Recipe? RecipeAt(int index)
        {
            if (index < 0 || index >= MachineRecipe) return null;
            index += craftPage * MachineRecipe;
            return index < Recipes.Length ? Recipes[index].recipe : (Recipe?)null;
        }

        public static string Name(Difficulty difficulty) => difficulty == Difficulty.Easy ? "Лёгкая" : difficulty == Difficulty.Hard ? "Тяжёлая" : "Обычная";
        public static string Name(Hero hero) => hero == Hero.Archer ? "Лучник" : hero == Hero.Mage ? "Маг" : hero == Hero.Sapper ? "Сапёр" : "Воин";

        /// <summary>The weapon with a gap for its material, as it appears in the recipes.</summary>
        static string Weapon(Hero hero, bool second)
        {
            switch (hero)
            {
                case Hero.Archer: return second ? "арбалет" : "лук";
                case Hero.Mage: return second ? "жезл" : "посох";
                case Hero.Sapper: return "корпус бомб";
                default: return second ? "молот" : "меч";
            }
        }

        /// <summary>The two weapons of a class, for the choice at the start.</summary>
        public static (string title, string text)[] Weapons(Hero hero)
        {
            switch (hero)
            {
                case Hero.Archer: return new[] { ("Лук", "\nСтреляет часто, стрела летит по дуге"), Describe(Unlock.Crossbow, "\n") };
                case Hero.Mage: return new[] { ("Посох", "\nЗаряды бьют всех рядом с целью"), Describe(Unlock.Wand, "\n") };
                default: return new[] { ("Меч", "\nБыстрые удары по всем впереди"), Describe(Unlock.Hammer, "\n") };
            }
        }

        static (string, string) Describe(Unlock unlock, string before)
        {
            var (heading, text) = Describe(unlock);
            return (heading, before + text);
        }

        public static (string title, string text) Describe(Unlock unlock)
        {
            switch (unlock)
            {
                case Unlock.Sapper: return ("Сапёр", "Новый герой: кидает бомбы, а большим зарядом прорывает породу");
                case Unlock.Hammer: return ("Молот", "Для воина: бьёт реже, но больнее и далеко отбрасывает");
                case Unlock.Crossbow: return ("Арбалет", "Для лучника: редкий мощный выстрел, пробивает врага насквозь");
                case Unlock.Wand: return ("Жезл", "Для мага: частые искры точно в цель, почти без взрыва");
                case Unlock.Toughness: return ("Крепкое тело", "+10 к здоровью");
                case Unlock.Satchel: return ("Полная сумка", "+3 опоры и +4 факела в начале");
                case Unlock.DeepLamp: return ("Большая лампа", "+30 секунд масла");
                case Unlock.Pantry: return ("Запас еды", "+2 похлёбки в начале");
                case Unlock.IronPick: return ("Железная кирка", "Кирка железная с самого начала");
                case Unlock.IronWeapon: return ("Железное оружие", "Оружие железное с самого начала");
                default: return ("Наследие", "Одно усиление на выбор в начале мира");
            }
        }

        public static string SpecialName(Hero hero) => hero == Hero.Archer ? "Огненная стрела" : hero == Hero.Mage ? "Ледяная волна" : hero == Hero.Sapper ? "Большой заряд" : "Удар оземь";

        public static string About(Hero hero)
        {
            switch (hero)
            {
                case Hero.Archer: return "Бьёт издалека, быстро бегает.\n\nQ — огненная стрела: взрыв, а на месте падения встаёт факел из запаса";
                case Hero.Mage: return "Заряды бьют всех рядом с целью, но тратят масло лампы.\n\nQ — ледяная волна: враги вокруг замедляются";
                case Hero.Sapper: return "Бомбы бьют всех рядом с местом взрыва.\n\nQ — большой заряд: прорывает породу и собирает её. Когда идёт орда, стены не ломает";
                default: return "Меч задевает всех впереди. Враги ранят его на четверть слабее.\n\nQ — удар оземь: отбрасывает врагов вокруг";
            }
        }

        public static (string title, string text) Describe(Perk perk)
        {
            switch (perk)
            {
                case Perk.Vigour: return ("Закалка", "+25 к здоровью");
                case Perk.Armour: return ("Броня", "Враги ранят на 15% слабее");
                case Perk.Stomach: return ("Выносливость", "Голодаешь на 25% медленнее");
                case Perk.Strength: return ("Сила", "+20% к урону оружия и особого удара");
                case Perk.Haste: return ("Сноровка", "Оружие бьёт на 16% чаще");
                case Perk.Focus: return ("Сосредоточенность", "Особый удар готов на 20% быстрее");
                case Perk.Digger: return ("Проходчик", "Копаешь на 30% быстрее");
                case Perk.ThriftyLamp: return ("Бережливость", "Лампа тратит на 25% меньше масла");
                case Perk.LongBlade: return ("Длинный клинок", "Меч достаёт на 0,7 м дальше");
                case Perk.Bloodthirst: return ("Жажда битвы", "Каждый раненный мечом враг лечит на 1,5");
                case Perk.TwinArrows: return ("Вторая стрела", "Ещё одна стрела за выстрел, 60% урона");
                case Perk.Piercing: return ("Насквозь", "Стрела пробивает ещё одного врага");
                case Perk.WideBlast: return ("Широкий взрыв", "Заряды задевают врагов на 35% дальше");
                case Perk.Frostbite: return ("Стужа", "Заряды ненадолго замедляют врагов");
                case Perk.Powder: return ("Больше пороха", "Взрывы задевают врагов на 25% дальше");
                default: return ("Горняк", "Большой заряд роет на 1 м шире и бьёт на 30% сильнее");
            }
        }

        static readonly string[] Names = { "Брун", "Хольм", "Юкка", "Ворчун", "Медун", "Тилль", "Оскар", "Гросс" };
        public static string Name(Helper helper) => Names[helper.Number % Names.Length];
        public static string Name(Job job) => job == Job.Miner ? "Рудокоп" : job == Job.Cook ? "Повар" : job == Job.Lamplighter ? "Фонарщик" : "Страж";

        public static string About(Job job)
        {
            switch (job)
            {
                case Job.Miner: return "Роет свою шахту и носит руду, корни и камень.\nБерёт то, что под силу твоей кирке";
                case Job.Cook: return "Собирает ягоды и грибы, варит похлёбку для всех: одна из трёх";
                case Job.Lamplighter: return "Ставит факелы в твоих ходах, чтобы не зарастали.\nНужны корни и уголь из кладовой";
                default: return "Следит за домом и метко стреляет во врагов у Горна";
            }
        }

        /// <summary>What a settler says when he is spoken to.</summary>
        public static string Says(Helper helper)
        {
            if (helper.Hungry) return "«Есть хочется, руки едва двигаются. Оставь ягод или грибов в кладовой»";
            switch (helper.Lack)
            {
                case Lack.Way: return "«Негде начать шахту. Освободи место в трёх шагах от Горна»";
                case Lack.Torches: return "«Факелы кончились. Нужны корень и уголь в кладовой»";
                case Lack.Food: return "«Котёл пуст, и рядом ничего не растёт»";
                case Lack.Work: return helper.Job == Job.Cook ? "«Похлёбки полный котёл!»" : "«Во всех ходах, куда дошёл, светло»";
                default: return helper.Job == Job.Guard ? "«Пока я здесь, дом цел»" : "«Работа идёт»";
            }
        }

        /// <summary>What E does with the thing in front of the player, or nothing.</summary>
        public void Prompt(string text) => prompt.text = text;

        static Color Colour(SiteKind kind) =>
            kind == SiteKind.Trader ? new Color(0.55f, 0.9f, 0.5f) : kind == SiteKind.Gnome ? new Color(0.5f, 0.8f, 1f) : kind == SiteKind.Pack ? Color.white : new Color(0.8f, 0.5f, 1f);

        public static string Name(SiteKind kind) => kind == SiteKind.Trader ? "Торговец" : kind == SiteKind.Gnome ? "Заваленный гном" : kind == SiteKind.Pack ? "Твои вещи" : "Проклятый сундук";

        static string Name(Block block)
        {
            switch (block)
            {
                case Block.Support: return "Опора";
                case Block.Torch: return "Факел";
                case Block.Dirt: return "Земля";
                case Block.Stone: return "Камень";
                case Block.Rubble: return "Щебень";
                case Block.Timber: return "Корень";
                case Block.Slate: return "Сланец";
                case Block.Basalt: return "Базальт";
                case Block.Spikes: return "Шипы: ранят тех, кто наступит";
                case Block.Keg: return "Бочка с порохом: взорвётся рядом с врагом, отойди подальше";
                case Block.Planks: return "Доски";
                case Block.Pump: return "Насос: поставь у воды или в газу, и он их выпьет. Гудит, и это слышно внизу";
                case Block.Mushroom: return "Гриб: посади на землю в темноте, и разрастётся";
                case Block.Bush: return "Куст: посади на землю, со временем даст ягоды";
                case Block.Door: return "Дверь: E — открыть. На шнуре слушается сигнала";
                case Block.Hatch: return "Люк: крышка вровень с полом, E — открыть";
                case Block.Lever: return "Рычаг: E — подать сигнал и убрать его";
                case Block.Plate: return "Плита: подаёт сигнал, пока на ней стоят. E — только от врагов";
                case Block.Cord: return "Шнур: ведёт сигнал к дверям, люкам, ловушкам, насосам и рельсам";
                case Block.Rail: return "Рельсы: сами поворачивают и взбираются на ступеньку";
                case Block.Cart: return "Вагонетка: ставь на рельсы";
                case Block.Hearth: return "Горн: поставь там, где будет дом";
                default: return "Самострел: стреляет сам, хватает на 40 выстрелов";
            }
        }

        public static string Name(Block ore, int count)
        {
            switch (ore)
            {
                case Block.Iron: return $"{count} железа";
                case Block.Crystal: return $"{count} {Plural(count, "кристалл", "кристалла", "кристаллов")}";
                case Block.Coal: return $"{count} угля";
                case Block.Stone: return $"{count} камня";
                case Block.Slate: return $"{count} сланца";
                case Block.Basalt: return $"{count} базальта";
                case Block.Torch: return $"{count} {Plural(count, "факел", "факела", "факелов")}";
                case Block.Berries: return $"{count} {Plural(count, "ягода", "ягоды", "ягод")}";
                case Block.Mushroom: return $"{count} {Plural(count, "гриб", "гриба", "грибов")}";
                default: return $"{count} {Plural(count, "корень", "корня", "корней")}";
            }
        }

        static string Plural(int count, string one, string few, string many)
        {
            int last = count % 10, two = count % 100;
            return two >= 11 && two <= 14 ? many : last == 1 ? one : last >= 2 && last <= 4 ? few : many;
        }

        public static (string title, string text) Describe(Deal deal)
        {
            switch (deal)
            {
                case Deal.Secret: return ("Тайна мастера", "Ещё одно усиление навсегда");
                case Deal.Healing: return ("Горячая похлёбка", "Полное здоровье");
                case Deal.Supplies: return ("Припасы", "8 факелов, 6 опор и полная лампа масла");
                case Deal.Iron: return ("Железо", "4 железа");
                default: return ("Кристаллы", "3 кристалла");
            }
        }

        static string Sky(Weather weather) => weather == Weather.Rain ? ", дождь" : weather == Weather.Fog ? ", туман" : weather == Weather.Snow ? ", снег" : "";

        public static string Name(Beauty graphic) => graphic == Beauty.Low ? "Простая" : graphic == Beauty.Middle ? "Средняя" : "Высокая";

        public static string Name(Biome land)
        {
            switch (land)
            {
                case Biome.Meadow: return "Луга";
                case Biome.Forest: return "Лес";
                case Biome.Gold: return "Золотая роща";
                case Biome.Blossom: return "Вишнёвые холмы";
                case Biome.Taiga: return "Тайга";
                case Biome.Snow: return "Снега";
                case Biome.Peaks: return "Горы";
                case Biome.Desert: return "Пустыня";
                case Biome.Canyon: return "Каньоны";
                case Biome.Swamp: return "Болото";
                case Biome.RootGarden: return "Корневой сад";
                case Biome.Grotto: return "Сумрачный грот";
                case Biome.MushroomWood: return "Грибной лес";
                case Biome.MossHalls: return "Моховые чертоги";
                case Biome.Geode: return "Аметистовая жеода";
                case Biome.IceCaves: return "Ледяные пещеры";
                case Biome.EmberFields: return "Огненные поля";
                case Biome.AshWood: return "Пепельный лес";
                default: return "Камень";
            }
        }

        public static string Name(Layer layer)
        {
            switch (layer)
            {
                case Layer.Surface: return "Поверхность";
                case Layer.Roots: return "Корни";
                case Layer.Stone: return "Камень";
                case Layer.Crystal: return "Кристаллы";
                default: return "Жар";
            }
        }

        Image Mark(Transform compass, Vector2 size, Color colour)
        {
            Image mark = Box(compass, "Mark", Half, Half, Vector2.zero, size, colour);
            Middle(mark);
            return mark;
        }

        /// <summary>Marks show which way to turn; at the ends of the strip, turn further.</summary>
        static void Point(Image mark, float x, float z, float yaw)
        {
            float angle = Mathf.DeltaAngle(yaw, Mathf.Atan2(x, z) * Mathf.Rad2Deg);
            mark.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(angle / CompassAngle, -0.5f, 0.5f) * CompassWidth, 0f);
        }

        void Lead(string what, Cell to, Body body, float yaw)
        {
            float x = to.X + 0.5f - body.X, z = to.Z + 0.5f - body.Z;
            Point(siteMark, x, z, yaw);
            int up = to.Y - body.Feet.Y;
            nearby.text = $"{what}: {Mathf.Sqrt(x * x + z * z):0} м" + (up > 1 ? $", на {up} м выше" : up < -1 ? $", на {-up} м ниже" : ", на этой глубине");
        }

        void ShowSiege(Siege siege, World world, Body body, float yaw)
        {
            hearthMark.enabled = world.HasHearth;
            Point(hearthMark, world.Hearth.X + 0.5f - body.X, world.Hearth.Z + 0.5f - body.Z, yaw);
            Point(heartMark, world.Heart.X + 0.5f - body.X, world.Heart.Z + 0.5f - body.Z, yaw);
            for (int i = 0; i < MaxEnemyMarks; i++)
            {
                bool shown = i < siege.Enemies.Count;
                enemyMarks[i].enabled = shown;
                if (!shown) continue;
                enemyMarks[i].color = siege.Enemies[i].Kind == EnemyKind.Scout ? new Color(1f, 0.86f, 0.2f) : new Color(0.95f, 0.9f, 0.85f);
                float ex = siege.Enemies[i].Body.X - body.X, ez = siege.Enemies[i].Body.Z - body.Z;
                // Nobody knows who is in the fog until they come close.
                if (siege.Attacked && siege.Weather == Weather.Fog && ex * ex + ez * ez > FogMarks * FogMarks) enemyMarks[i].enabled = false;
                else Point(enemyMarks[i], ex, ez, yaw);
            }
            Site site = siege.Nearby(body);
            // Whoever has died looks for the bag first.
            foreach (Site lost in world.AllSites)
                if (lost.Kind == SiteKind.Pack) site = lost;
            siteMark.enabled = nearby.enabled = site != null;
            if (site != null)
            {
                siteMark.color = nearby.color = Colour(site.Kind);
                Lead(Name(site.Kind), site.Cell, body, yaw);
            }
            if (site == null && siege.Fresh is Cell cave && body.Feet.Y < Generator.Ground(world) - 6)
            {
                siteMark.enabled = nearby.enabled = true;
                siteMark.color = nearby.color = new Color(0.35f, 0.9f, 0.8f);
                Lead("Свежая пещера", cave, body, yaw);
            }
            keeperBar.SetActive(siege.Keeper != null);
            if (siege.Keeper != null)
            {
                Fill(keeper, siege.Keeper.Health / siege.Keeper.Info.Health);
                keeperName.text = siege.Act == KeeperAct.Stunned ? "Хранитель Сердца оглушён: бей!" : "Хранитель Сердца";
            }
            noiseBar.SetActive(!siege.Attacked && siege.Noise > 0.25f);
            Fill(noise, siege.Noise);
            breathBar.SetActive(siege.Breath < 1f);
            Fill(breath, siege.Breath);
            breath.color = siege.Breath < 0.3f ? Color.Lerp(new Color(1f, 0.35f, 0.25f), Color.white, Mathf.PingPong(Time.time * 3f, 0.5f)) : new Color(0.5f, 0.82f, 0.95f);
            wet.color = body.Submerged ? new Color(0.02f, 0.2f, 0.3f, 0.16f) : Color.clear;
            noise.color = siege.Noise > Siege.NoiseLoud ? new Color(1f, 0.42f, 0.25f) : new Color(0.85f, 0.8f, 0.7f);
            int left = Mathf.CeilToInt(siege.UntilSiege);
            day.text = siege.Attacked ? $"Орда {siege.Beaten + 1}{Sky(siege.Weather)}: осталось врагов {siege.Left}"
                : $"День {siege.Day}{(siege.Night ? ", ночь" : "")}{Sky(siege.Weather)}. Орда через {left / 60}:{left % 60:00}" + (siege.SiegeWeather == Weather.Rain ? " в дождь" : siege.SiegeWeather == Weather.Fog ? " в туман" : siege.SiegeWeather == Weather.Snow ? " в снег" : "") + (siege.Keeper != null ? " (время замерло)" : "");
            memory.text = Memory(siege);
            day.color = siege.Attacked || left < 60 ? new Color(1f, 0.5f, 0.32f) : Bright;
        }

        /// <summary>What the horde has learnt, in short.</summary>
        static string Memory(Siege siege)
        {
            string known = "";
            for (int i = 0; i < Siege.Ways; i++)
            {
                int level = siege.Knows((Way)i);
                if (level > 0) known += (known == "" ? "" : ", ") + Name((Way)i) + " " + new string('I', level);
            }
            return known == "" ? "" : "Орда помнит: " + known;
        }

        /// <summary>What a horde remembers, as "remembers ...".</summary>
        public static string Name(Way way) => way switch
        {
            Way.Blade => "ближний бой", Way.Missiles => "выстрелы", Way.Powder => "взрывы", Way.Spikes => "шипы",
            Way.Turrets => "самострелы", Way.Walls => "стены", _ => "высоту"
        };

        /// <summary>How it answers, and what helps against that.</summary>
        public static string Answer(Way way) => way switch
        {
            Way.Blade => "больше плевунов, они бьют издалека",
            Way.Missiles => "часть придёт со щитами: бей сзади, вблизи или взрывом",
            Way.Powder => "идут врассыпную",
            Way.Spikes => "обходят шипы, если есть щель",
            Way.Turrets => "плевуны издали бьют по самострелам и бочкам",
            Way.Walls => "больше подрывников",
            _ => "больше летунов"
        };

        /// <summary>The hint for a new player in the corner, or nothing.</summary>
        public void ShowLesson(Lessons lessons, Hero hero)
        {
            Lesson? now = lessons?.Now;
            lesson.SetActive(now.HasValue);
            if (!now.HasValue) return;
            var (heading, text) = Describe(now.Value, hero);
            var (done, goal) = lessons.Progress(now.Value);
            bool praised = lessons.Praised;
            lessonTitle.text = praised ? heading + " — готово" : heading + (goal > 0 ? $"  {done}/{goal}" : "");
            lessonTitle.color = praised ? new Color(0.62f, 0.85f, 0.5f) : new Color(1f, 0.8f, 0.4f);
            lessonText.text = text;
            lessonText.color = praised ? Dim : Bright;
            lesson.GetComponent<Image>().rectTransform.sizeDelta = new Vector2(560, 72 + lessonText.preferredHeight);
        }

        public static (string title, string text) Describe(Lesson lesson, Hero hero)
        {
            switch (lesson)
            {
                case Lesson.Walk: return ("Осмотрись", "Мышь — смотреть, WASD — идти, Пробел — прыжок, Shift — бег.\nПодсказки можно выключить: Esc, затем N.");
                case Lesson.Dig: return ("Копай", "Наведи прицел на землю и держи левую кнопку мыши. Всё выкопанное попадает в сумку.");
                case Lesson.Food: return ("Найди еду", "На лугу растут кусты с красными ягодами. Держи левую кнопку, чтобы собрать, и нажми G, когда проголодаешься. Куст потом даст новые.\nСытый герой понемногу лечится сам.");
                case Lesson.Torch: return ("Поставь факел", "Нажми 2 и щёлкни правой кнопкой по земле. Факелы светят всегда, а масло в лампе кончается. Ещё факелы: Tab, затем 2 — нужны корень и уголь.");
                case Lesson.Descend: return ("Спускайся", "Копай вниз ступеньками, а не колодцем: по ним легко вернуться, и не упадёшь в пещеру.");
                case Lesson.Support: return ("Укрепи потолок", "Широкий потолок без опоры трескается и падает. Нажми 1 и поставь опору под потолок правой кнопкой. Увидел красные трещины — отойди.\nГлубина живая: ходы без факелов и опор со временем зарастают.");
                case Lesson.Iron: return ("Найди железо", "Рыжие точки в камне, глубже 20 м. Ещё нужен корень: он темнее земли и похож на дерево.\nПещеры и старые шахты сберегут время.");
                case Lesson.Pick: return ("Сделай железную кирку", "Tab — открыть список, 4 — железная кирка. Ею можно копать сланец и кристаллы.");
                case Lesson.Horn: return ("Вернись по рогу", "Держи H три секунды: рог перенесёт к Горну. Там лечишься и пополняешь масло. Ещё раз H у Горна — обратно в шахту.");
                case Lesson.Wall: return ("Построй укрытие", "На четвёртый день за тобой придёт орда, где бы ты ни был. Поставь у Горна стены: 3 — земля, 4 — камень, есть и доски. Стена врагов задержит.\nЛовушки: Tab, затем 8, 9 или 0. Они работают сами.");
                case Lesson.Siege: return ("Отбейся от орды", "Они идут за тобой, а не к дому. Выбери место и держись. Левая кнопка по врагу — оружие, Q — " + SpecialName(hero).ToLowerInvariant() + ". Белые метки вверху показывают, откуда идут враги.\nПока орды нет, копай дальше: из железа делается оружие.");
                default: return ("Дальше сам", "Кристаллы дадут кирку и оружие получше. Сердце лежит на самом дне, его стережёт Хранитель. Горн можно выкопать и поставить в новом месте. За орды и глубину дают осколки: на них открывают новое.");
            }
        }

        public void Refresh(Run run, Siege siege, Body body, float yaw, float seconds, Biome land = Biome.Rock)
        {
            Cell feet = body.Feet;
            ShowSiege(siege, run.World, body, yaw);
            int ground = Generator.Ground(run.World);
            place.text = $"{(land == Biome.Rock ? Name(Generator.LayerAt(run.World, feet.Y)) : Name(land))}   {Mathf.Max(0, ground - feet.Y)} м";
            int left = Mathf.Max(0, feet.Y - run.World.Heart.Y);
            float dx = run.World.Heart.X + 0.5f - body.X, dz = run.World.Heart.Z + 0.5f - body.Z;
            goal.text = run.HasHeart ? "Сердце у тебя" : run.HeartFree ? "Хранитель повержен: забери Сердце" : $"Сердце: {left} м вниз и {Mathf.Sqrt(dx * dx + dz * dz):0} м по красной метке";
            string slam = SpecialName(run.Hero).ToLowerInvariant() + (siege.SpecialRest > 0f ? $" ({Mathf.CeilToInt(siege.SpecialRest)} с)" : "");
            string horn = siege.CanReturn ? "рог: домой и обратно" : "рог: домой";
            supplies.text = $"Уголь  {run.Count(Block.Coal)}\nЖелезо  {run.Count(Block.Iron)}\nКристаллы  {run.Count(Block.Crystal)}\nЯгоды  {run.Count(Block.Berries)}\nМясо  {run.Count(Block.Meat)}\nПохлёбка  {run.Count(Block.Stew)}\n<color=#f5ebd699>G — поесть\nTab — сделать\nQ — {slam}\nH — {horn}</color>";
            Fill(health, run.Health / run.HealthLimit);
            Fill(food, run.Food / Run.MaxFood);
            Fill(oil, run.Oil / run.OilLimit);
            machines = false;
            for (int i = FirstRow; i < Slots.Length; i++) machines |= run.Count(Slots[i]) > 0;
            row.SetActive(machines);
            if (!machines && selected >= FirstRow) selected = 0;
            float above = machines ? 66f : 0f;
            held.rectTransform.anchoredPosition = new Vector2(0, 108 + above * 1.06f);
            ((RectTransform)breathBar.transform).anchoredPosition = new Vector2(0, 160 + above);
            ((RectTransform)keeperBar.transform).anchoredPosition = new Vector2(0, 190 + above);
            for (int i = 0; i < Slots.Length; i++)
            {
                int count = run.Count(Slots[i]);
                counts[i].text = count.ToString();
                icons[i].color = count > 0 ? Color.white : new Color(1f, 1f, 1f, 0.4f);
                frames[i].color = i == selected ? new Color(0.93f, 0.66f, 0.26f, 0.9f) : new Color(0.05f, 0.045f, 0.05f, 0.85f);
            }
            held.text = $"{(selected < 12 ? "«" + KeyOf(selected) + "» — " : "")}{Name(Slots[selected])}";
            craftTitle.text = craftPage == 0 ? "Сделать<size=22>      X — механизмы, Tab — закрыть</size>" : "Механизмы<size=22>      X — остальное, Tab — закрыть</size>";
            for (int i = 0; i < MachineRecipe; i++)
            {
                int which = i + craftPage * MachineRecipe;
                recipeLines[i].gameObject.SetActive(which < Recipes.Length);
                if (which >= Recipes.Length) continue;
                recipeLines[i].text = $"{KeyOf(i)}.  {string.Format(Recipes[which].text, Weapon(run.Hero, run.Second))}";
                recipeLines[i].color = run.CanCraft(Recipes[which].recipe) ? Bright : Dim;
            }

            if (run.Health < lastHealth) hurtShown = Mathf.Min(1f, hurtShown + (lastHealth - run.Health) * 0.05f);
            lastHealth = run.Health;
            hurtShown = Mathf.MoveTowards(hurtShown, 0f, seconds * 1.5f);
            hurt.color = new Color(0.6f, 0.05f, 0.03f, hurtShown * 0.45f);

            messageLeft -= seconds;
            message.color = new Color(Bright.r, Bright.g, Bright.b, CraftOpen ? 0f : Mathf.Clamp01(messageLeft * 2f));
        }

        static void Fill(Image bar, float part) => bar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(part), 1f);

        GameObject Group(string label)
        {
            var group = new GameObject(label, typeof(RectTransform));
            var area = (RectTransform)group.transform;
            area.SetParent(transform, false);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.sizeDelta = Vector2.zero;
            return group;
        }

        Image Bar(Transform root, string label, float y, Color colour)
        {
            Image back = Box(root, label, Vector2.zero, Vector2.zero, new Vector2(170, y), new Vector2(260, 22), Back);
            back.rectTransform.pivot = new Vector2(0, 0.5f);
            Text text = Label(root, label, Vector2.zero, new Vector2(40, y - 16), new Vector2(130, 32), 22, TextAnchor.MiddleLeft);
            text.text = label;
            Image fill = Box(back.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, colour);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            return fill;
        }

        static void Middle(Graphic graphic) => graphic.rectTransform.pivot = Half;

        static Image Box(Transform parent, string label, Vector2 min, Vector2 max, Vector2 at, Vector2 size, Color colour)
        {
            var image = new GameObject(label).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = colour;
            image.raycastTarget = false;
            image.rectTransform.anchorMin = min;
            image.rectTransform.anchorMax = max;
            image.rectTransform.anchoredPosition = at;
            image.rectTransform.sizeDelta = size;
            return image;
        }

        Text Label(Transform parent, string label, Vector2 corner, Vector2 at, Vector2 size, int fontSize, TextAnchor align)
        {
            var text = new GameObject(label).AddComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = align;
            text.color = Bright;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = text.rectTransform.pivot = corner;
            text.rectTransform.anchoredPosition = at;
            text.rectTransform.sizeDelta = size;
            // Letters stay readable over a bright sky.
            var under = text.gameObject.AddComponent<Shadow>();
            under.effectColor = new Color(0f, 0f, 0f, 0.75f);
            under.effectDistance = new Vector2(1.6f, -1.6f);
            return text;
        }
    }
}
