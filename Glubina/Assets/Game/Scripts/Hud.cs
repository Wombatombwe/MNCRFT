using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Glubina
{
    /// <summary>All that is drawn over the game. Built in code; the words are in HudWords, the menus in HudMenus.</summary>
    public sealed partial class Hud : MonoBehaviour
    {
        const float CompassWidth = 640f, CompassAngle = 180f, FogMarks = 16f;
        const int MaxEnemyMarks = 24, CompassStep = 15, MaxGains = 6;
        const float TileSize = 72f, TileStep = 77f;

        static readonly string[] Winds = { "С", "СВ", "В", "ЮВ", "Ю", "ЮЗ", "З", "СЗ" };

        /// <summary>A round power with its key.</summary>
        sealed class Power
        {
            readonly Image full, glow;
            readonly RawImage glyph;
            readonly Text rest;
            float flash;
            bool ready = true;

            public Power(Transform parent, string name, string picture, Vector2 at)
            {
                Image back = Ui.Picture(parent, name, "lozenge", Ui.Bottom, at, Vector2.one * 92f, Color.white);
                full = Ui.Picture(back.transform, "Full", "lozenge_full", Ui.Half, Vector2.zero, Vector2.one * 92f, Color.clear);
                full.type = Image.Type.Filled;
                full.fillMethod = Image.FillMethod.Vertical;
                full.fillOrigin = 0;
                glyph = Ui.Glyph(back.transform, picture, Ui.Half, Vector2.zero, 38f, Ui.Bright);
                glow = Ui.Picture(back.transform, "Glow", "lozenge_glow", Ui.Half, Vector2.zero, Vector2.one * 92f, Color.clear);
                rest = Ui.Words(back.transform, "Rest", Ui.Half, Vector2.zero, new Vector2(90f, 40f), Ui.Large, TextAnchor.MiddleCenter, Ui.Bright, "Strong");
                Image key = Ui.Picture(back.transform, "Key", "key", Ui.Bottom, new Vector2(0f, -10f), Vector2.one * 28f, Color.white);
                Text letter = Ui.Words(key.transform, "Name", Ui.Half, new Vector2(0f, 1.5f), Vector2.one * 28f, Ui.Tiny, TextAnchor.MiddleCenter, new Color(0.13f, 0.11f, 0.1f), "Strong");
                Destroy(letter.GetComponent<Shadow>());
                letter.text = name;
            }

            public string Picture { set => Ui.Draw(glyph, value); }

            /// <summary>share: how full it is; wait: the seconds written over it.</summary>
            public void Show(float share, float wait, Color colour, bool lit, bool dim, float seconds)
            {
                bool now = share >= 1f && wait <= 0f;
                if (now && !ready) flash = 1f;
                ready = now;
                flash = Mathf.MoveTowards(flash, 0f, seconds * 1.6f);
                full.fillAmount = share;
                full.color = new Color(colour.r, colour.g, colour.b, now ? lit ? 0.34f : 0f : 0.3f);
                rest.text = wait > 0f ? Mathf.CeilToInt(wait).ToString() : "";
                glyph.color = wait > 0f || dim ? new Color(1f, 1f, 1f, wait > 0f ? 0.16f : 0.34f) : lit ? Color.Lerp(colour, Color.white, 0.55f) : Ui.Bright;
                glow.color = new Color(1f, 1f, 1f, Mathf.Max(flash, lit ? 0.75f : 0f));
                glow.rectTransform.localScale = Vector3.one * (1f + 0.35f * (flash > 0f ? 1f - flash : 0f));
            }
        }

        /// <summary>Something that has just come into the bag.</summary>
        sealed class Gain
        {
            public RectTransform Area;
            public CanvasGroup Group;
            public RawImage Icon;
            public Text Words;
            public Block Item;
            public int Count;
            public float Left, Shown, Pop, Y;
        }

        Run run;
        GameObject playing;
        CanvasGroup playingGroup;

        RawImage[] enemyMarks;
        RawImage siteMark, heartMark, hearthMark;
        Image[] ticks;
        Text[] winds;
        /// <summary>The health bar takes on the colour of poison, fire and frost.</summary>
        Color blood = Ui.Blood;
        Text day, memory, place, depth, goal, nearby, message, held, healthWords, ailment, keeperName, lessonTitle, lessonText;
        RawImage weatherGlyph;
        string shownWeather;
        Bar health, food, oil, breath, noise, keeper, stamina, foe;
        /// <summary>Over the enemy that is kept in view.</summary>
        RectTransform foeMark;
        Enemy foeShown;
        RawImage foodGlyph, oilGlyph;
        GameObject noiseBar, keeperBar, breathBar;
        Image hurt, wet, messageBack, promptBack, heldBack;
        KeyLine prompt;
        CanvasGroup promptGroup, messageGroup, heldGroup, lessonGroup;
        RectTransform lesson;
        Power special, horn, lamp, meal;
        readonly Tile[] tiles = new Tile[Bag.Quick];
        readonly List<Gain> gains = new List<Gain>();
        float messageLeft, messageFor, heldLeft, lastHealth = Run.MaxHealth, hurtShown, lessonShown;
        Block lastHeld = Block.Air;
        Text rounds;
        string lastLesson;

        /// <summary>The bag and all that is done in it.</summary>
        public BagScreen Bags { get; private set; }
        /// <summary>The editor of the player's person.</summary>
        public Dresser Dresser { get; private set; }

        void Awake()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;

            wet = Ui.Picture(transform, "Wet", null, Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
            Ui.Spread(wet.rectTransform);
            hurt = Ui.Picture(transform, "Hurt", "vignette", Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
            Ui.Spread(hurt.rectTransform);
            RectTransform root = Ui.Spread(Ui.Node(transform, "Playing", Ui.Half, Vector2.zero, Vector2.zero));
            playing = root.gameObject;
            playingGroup = Ui.Group(root);

            // A dark rim keeps the dot in sight on snow.
            Ui.Picture(root, "AimRim", null, Ui.Half, Vector2.zero, Vector2.one * 7f, new Color(0f, 0f, 0f, 0.4f));
            Ui.Picture(root, "Aim", null, Ui.Half, Vector2.zero, Vector2.one * 4f, new Color(1f, 1f, 1f, 0.95f));
            rounds = Ui.Words(root, "Rounds", Ui.Half, new Vector2(0f, -34f), new Vector2(400f, 30f), Ui.Small, TextAnchor.MiddleCenter, Ui.Bright, "Strong");
            var rim = rounds.gameObject.AddComponent<Outline>();
            (rim.effectColor, rim.effectDistance) = (new Color(0f, 0f, 0f, 0.75f), new Vector2(1.5f, -1.5f));
            MakeCompass(root);
            MakeCorner(root);
            MakeFoot(root);

            RectTransform line = Ui.Node(root, "PromptLine", Ui.Half, new Vector2(0f, -64f), new Vector2(0f, 40f));
            promptGroup = Ui.Group(line);
            promptBack = Ui.Picture(line, "Back", "shade", Ui.Half, Vector2.zero, new Vector2(300f, 40f), new Color(0.02f, 0.02f, 0.025f, 0.6f));
            prompt = new KeyLine(line, "Prompt", Ui.Half, Vector2.zero, Ui.Usual + 1, TextAnchor.MiddleCenter);
            messageBack = Ui.Picture(root, "MessageBack", "shade", Ui.Half, new Vector2(0f, -170f), new Vector2(1200f, 62f), new Color(0.02f, 0.02f, 0.025f, 0.68f));
            messageGroup = Ui.Group(messageBack);
            Ui.Picture(messageBack.transform, "Above", "line", Ui.Top, new Vector2(0f, 10f), new Vector2(560f, 20f), Color.white);
            message = Ui.Words(messageBack.transform, "Message", Ui.Half, Vector2.zero, new Vector2(1000f, 60f), Ui.Large - 3, TextAnchor.MiddleCenter, Ui.Bright);

            Bags = new GameObject("Bag").AddComponent<BagScreen>();
            Bags.Build(transform);
            MakeMenus();
            Dresser = new GameObject("Dresser", typeof(RectTransform)).AddComponent<Dresser>();
            Dresser.transform.SetParent(transform, false);
        }

        void MakeCompass(Transform root)
        {
            RectTransform strip = Ui.Picture(root, "Compass", "shade", Ui.Top, new Vector2(0f, -22f), new Vector2(CompassWidth + 160f, 46f), new Color(0.02f, 0.02f, 0.025f, 0.6f)).rectTransform;
            Ui.Picture(strip, "Under", "line", Ui.Bottom, new Vector2(0f, -10f), new Vector2(CompassWidth, 20f), Color.white);
            ticks = new Image[360 / CompassStep];
            winds = new Text[Winds.Length];
            for (int i = 0; i < ticks.Length; i++) ticks[i] = Ui.Picture(strip, "Tick", null, Ui.Half, Vector2.zero, new Vector2(2f, i % 3 == 0 ? 0f : 9f), Ui.Soft);
            for (int i = 0; i < winds.Length; i++)
            {
                winds[i] = Ui.Words(strip, "Wind", Ui.Half, Vector2.zero, new Vector2(60f, 40f), i % 2 == 0 ? Ui.Usual + 2 : Ui.Tiny, TextAnchor.MiddleCenter, i % 2 == 0 ? Ui.Bright : Ui.Soft, "Strong");
                winds[i].text = Winds[i];
            }
            enemyMarks = new RawImage[MaxEnemyMarks];
            for (int i = 0; i < MaxEnemyMarks; i++) enemyMarks[i] = Ui.Glyph(strip, "enemy", Ui.Half, Vector2.zero, 26f, Ui.Bad);
            siteMark = Ui.Glyph(strip, "trader", Ui.Half, Vector2.zero, 32f, Color.white);
            heartMark = Ui.Glyph(strip, "heart", Ui.Half, Vector2.zero, 30f, new Color(1f, 0.3f, 0.34f));
            hearthMark = Ui.Glyph(strip, "home", Ui.Half, Vector2.zero, 30f, new Color(1f, 0.7f, 0.28f));
            foreach (RawImage mark in new List<RawImage>(enemyMarks) { siteMark, heartMark, hearthMark }) Rim(mark);

            Ui.Picture(root, "DayBack", "shade", Ui.Top, new Vector2(0f, -82f), new Vector2(620f, 38f), new Color(0.02f, 0.02f, 0.025f, 0.5f));
            day = Ui.Words(root, "Day", Ui.Top, new Vector2(16f, -84f), new Vector2(900f, 34f), Ui.Usual + 1, TextAnchor.MiddleCenter, Ui.Bright, "Strong");
            weatherGlyph = Ui.Glyph(root, "sun", Ui.Top, new Vector2(0f, -86f), 30f, Ui.Gold);
            memory = Ui.Words(root, "Memory", Ui.Top, new Vector2(0f, -118f), new Vector2(1000f, 28f), Ui.Small, TextAnchor.MiddleCenter, new Color(0.96f, 0.78f, 0.56f));
            noise = new Bar(root, "Noise", Ui.Top, new Vector2(14f, -156f), new Vector2(230f, 14f), Ui.Soft);
            noiseBar = noise.Area.gameObject;
            Ui.Glyph(noise.Area, "noise", Ui.Left, new Vector2(-36f, 0f), 28f, Ui.Soft);
            keeper = new Bar(root, "Keeper", Ui.Top, new Vector2(0f, -198f), new Vector2(760f, 26f), new Color(0.86f, 0.3f, 0.12f));
            keeperBar = keeper.Area.gameObject;
            keeperName = Ui.Words(keeper.Area, "Name", Ui.Top, new Vector2(0f, 40f), new Vector2(900f, 38f), Ui.Large + 1, TextAnchor.MiddleCenter, Ui.Gold, "Title");
        }

        /// <summary>Keeps a small picture in sight over anything.</summary>
        static void Rim(RawImage picture)
        {
            var rim = picture.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(0f, 0f, 0f, 0.7f);
            rim.effectDistance = new Vector2(1.5f, 1.5f);
        }

        void MakeCorner(Transform root)
        {
            Image back = Ui.Picture(root, "Corner", "shade_left", Ui.TopLeft, new Vector2(0f, -22f), new Vector2(620f, 128f), new Color(0.02f, 0.02f, 0.025f, 0.6f));
            place = Ui.Words(back.transform, "Place", Ui.TopLeft, new Vector2(36f, -6f), new Vector2(560f, 48f), Ui.Heading - 4, TextAnchor.UpperLeft, Ui.Gold, "Title");
            place.horizontalOverflow = HorizontalWrapMode.Overflow;
            depth = Ui.Words(back.transform, "Depth", Ui.TopLeft, new Vector2(36f, -15f), new Vector2(200f, 40f), Ui.Large - 3, TextAnchor.UpperLeft, Ui.Bright, "Strong");
            Ui.Glyph(back.transform, "heart", Ui.TopLeft, new Vector2(36f, -60f), 22f, new Color(1f, 0.36f, 0.38f));
            goal = Ui.Words(back.transform, "Goal", Ui.TopLeft, new Vector2(66f, -58f), new Vector2(540f, 28f), Ui.Small, TextAnchor.UpperLeft, Ui.Bright);
            nearby = Ui.Words(back.transform, "Nearby", Ui.TopLeft, new Vector2(36f, -90f), new Vector2(560f, 28f), Ui.Small, TextAnchor.UpperLeft, Ui.Bright);

            lesson = Ui.Picture(root, "Lesson", "shade_left", Ui.TopLeft, new Vector2(0f, -176f), new Vector2(640f, 190f), new Color(0.02f, 0.02f, 0.025f, 0.78f)).rectTransform;
            lessonGroup = Ui.Group(lesson);
            Image edge = Ui.Picture(lesson, "Edge", null, Ui.TopLeft, Vector2.zero, new Vector2(4f, 0f), Ui.Gold);
            edge.rectTransform.anchorMin = Vector2.zero;
            Ui.Glyph(lesson, "quest", Ui.TopLeft, new Vector2(32f, -14f), 30f, Ui.Gold);
            lessonTitle = Ui.Words(lesson, "Title", Ui.TopLeft, new Vector2(72f, -13f), new Vector2(470f, 34f), Ui.Large - 4, TextAnchor.UpperLeft, Ui.Gold, "Strong");
            lessonText = Ui.Words(lesson, "Text", Ui.TopLeft, new Vector2(36f, -54f), new Vector2(500f, 130f), Ui.Small + 1, TextAnchor.UpperLeft, Ui.Bright);
            lessonText.lineSpacing = 1.12f;
            lesson.gameObject.SetActive(false);

            for (int i = 0; i < MaxGains; i++)
            {
                RectTransform row = Ui.Picture(root, "Gain", "shade_left", Ui.Right, Vector2.zero, new Vector2(320f, 50f), new Color(0.02f, 0.02f, 0.025f, 0.72f)).rectTransform;
                // The dark end lies at the edge of the screen.
                row.localScale = new Vector3(-1f, 1f, 1f);
                var gain = new Gain { Area = row, Group = Ui.Group(row) };
                gain.Icon = Ui.Node(row, "Icon", Ui.Left, new Vector2(62f, 0f), Vector2.one * 46f).gameObject.AddComponent<RawImage>();
                gain.Icon.rectTransform.pivot = Ui.Half;
                gain.Icon.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
                gain.Words = Ui.Words(row, "Words", Ui.Left, new Vector2(98f, 0f), new Vector2(300f, 40f), Ui.Usual, TextAnchor.MiddleRight, Ui.Bright, "Strong");
                gain.Words.rectTransform.pivot = new Vector2(1f, 0.5f);
                gain.Words.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
                row.gameObject.SetActive(false);
                gains.Add(gain);
            }
        }

        void MakeFoot(Transform root)
        {
            for (int i = 0; i < tiles.Length; i++) tiles[i] = new Tile(root, "Slot", Ui.Bottom, new Vector2((i - (Bag.Quick - 1) / 2f) * TileStep, 26f), TileSize, (i + 1).ToString());
            float wide = TileStep * Bag.Quick - 4f;
            Ui.Picture(root, "FootBack", "shade", Ui.Bottom, new Vector2(0f, 14f), new Vector2(wide + 700f, 172f), new Color(0.02f, 0.02f, 0.025f, 0.5f)).transform.SetAsFirstSibling();
            food = new Bar(root, "Food", Ui.Bottom, new Vector2(-wide / 4f - 2f, 116f), new Vector2(wide / 2f - 8f, 14f), Ui.Leaf);
            oil = new Bar(root, "Oil", Ui.Bottom, new Vector2(wide / 4f + 2f, 116f), new Vector2(wide / 2f - 8f, 14f), Ui.Flame);
            foodGlyph = Ui.Glyph(food.Area, "food", Ui.Left, new Vector2(-32f, 0f), 28f, Ui.Leaf);
            oilGlyph = Ui.Glyph(oil.Area, "oil", Ui.Right, new Vector2(32f, 0f), 28f, Ui.Flame);
            health = new Bar(root, "Health", Ui.Bottom, new Vector2(0f, 136f), new Vector2(wide, 28f), Ui.Blood);
            healthWords = Ui.Words(health.Area, "Words", Ui.Half, new Vector2(0f, 0.5f), new Vector2(200f, 28f), Ui.Small - 1, TextAnchor.MiddleCenter, Ui.Bright, "Strong");
            ailment = Ui.Words(health.Area, "Ailment", Ui.Left, new Vector2(12f, 0f), new Vector2(360f, 28f), Ui.Small - 1, TextAnchor.MiddleLeft, Ui.Bright, "Strong");
            Rim(foodGlyph);
            Rim(oilGlyph);
            Ui.Glyph(health.Area, "health", Ui.Left, new Vector2(-36f, 0f), 30f, new Color(0.95f, 0.36f, 0.3f));
            stamina = new Bar(root, "Stamina", Ui.Bottom, new Vector2(0f, 167f), new Vector2(wide, 12f), Strength);
            foeMark = Ui.Node(root, "Foe", Vector2.zero, Vector2.zero, new Vector2(110f, 34f));
            foeMark.pivot = Ui.Half;
            MakeFoe();
            breath = new Bar(root, "Breath", Ui.Bottom, new Vector2(0f, 183f), new Vector2(360f, 16f), Ui.Water);
            breathBar = breath.Area.gameObject;
            Ui.Glyph(breath.Area, "breath", Ui.Left, new Vector2(-34f, 0f), 28f, Ui.Water);
            heldBack = Ui.Picture(root, "HeldBack", "shade", Ui.Bottom, new Vector2(0f, 204f), new Vector2(300f, 36f), new Color(0.02f, 0.02f, 0.025f, 0.6f));
            held = Ui.Words(heldBack.transform, "Held", Ui.Half, Vector2.zero, new Vector2(900f, 32f), Ui.Usual, TextAnchor.MiddleCenter, Ui.Bright, "Strong");
            heldGroup = Ui.Group(heldBack);
            special = new Power(root, "Q", "slam", new Vector2(-wide / 2f - 72f, 28f));
            horn = new Power(root, "H", "horn", new Vector2(-wide / 2f - 166f, 28f));
            lamp = new Power(root, "F", "lamp", new Vector2(wide / 2f + 72f, 28f));
            meal = new Power(root, "G", "food", new Vector2(wide / 2f + 166f, 28f));
        }

        static readonly Color Strength = new Color(0.84f, 0.72f, 0.42f);

        void MakeFoe()
        {
            foe = new Bar(foeMark, "FoeHealth", Ui.Half, new Vector2(0f, 10f), new Vector2(110f, 12f), Ui.Blood);
            Rim(Ui.Glyph(foeMark, "enemy", Ui.Half, new Vector2(0f, -10f), 22f, Ui.Bright));
            foeMark.gameObject.SetActive(false);
        }

        /// <summary>Marks the enemy that is kept in view. The place is a share of the screen; null when it is not to be seen.</summary>
        public void Watch(Enemy enemy, Vector2? at, float seconds)
        {
            bool seen = enemy != null && at.HasValue;
            if (foeMark.gameObject.activeSelf != seen) foeMark.gameObject.SetActive(seen);
            if (!seen) return;
            foeMark.anchorMin = foeMark.anchorMax = at.Value;
            foeMark.anchoredPosition = new Vector2(0f, 20f);
            // Nothing trails behind when the eyes go to another.
            foe.Set(enemy.Health / enemy.Info.Health, enemy == foeShown ? seconds : 99f);
            foeShown = enemy;
        }

        /// <summary>Shows this run from now on.</summary>
        public void Show(Run shown, Sounds sounds)
        {
            run = shown;
            run.Bag.Gained += OnGained;
            Bags.Show(run, sounds);
            Adjust();
        }

        void OnDestroy()
        {
            if (run != null) run.Bag.Gained -= OnGained;
        }

        /// <summary>The things in the bag look like those in the world. Call after the settings have changed.</summary>
        public void Adjust()
        {
            foreach (Tile tile in tiles) tile.Redraw();
            foreach (Gain gain in gains) Pictures.Put(gain.Icon, Pictures.Of(gain.Item, run));
            Bags.Redraw();
        }

        bool toldHide;

        void OnGained(Block item, int count)
        {
            if (!playing.activeSelf || item == Block.Air) return;
            if (item == Block.Hide && !toldHide && run.Guard == 0)
            {
                toldHide = true;
                Say("Шкура! Из неё шьют броню: Tab, вкладка «Броня»", 6f);
            }
            Gain gain = gains.Find(g => g.Left > 0f && g.Item == item);
            if (gain == null)
            {
                gain = gains.Find(g => g.Left <= 0f) ?? gains[gains.Count - 1];
                gains.Remove(gain);
                gains.Insert(0, gain);
                gain.Item = item;
                gain.Count = 0;
                gain.Shown = 0f;
                gain.Y = 0f;
                Pictures.Put(gain.Icon, Pictures.Of(item, run));
            }
            gain.Count += count;
            gain.Left = 3.2f;
            gain.Pop = 1f;
            gain.Words.text = $"{Describe(item, run).title}  <color=#edc275>+{gain.Count}</color>";
        }

        void ShowGains(float seconds)
        {
            int row = 0;
            foreach (Gain gain in gains)
            {
                gain.Left -= seconds;
                gain.Area.gameObject.SetActive(gain.Left > 0f);
                if (gain.Left <= 0f) continue;
                gain.Shown = Mathf.MoveTowards(gain.Shown, 1f, seconds * 5f);
                gain.Pop = Mathf.MoveTowards(gain.Pop, 0f, seconds * 4f);
                gain.Y = Ui.Near(gain.Y, row * 56f, seconds, 14f);
                float there = Ui.Ease(gain.Shown);
                gain.Group.alpha = there * Mathf.Clamp01(gain.Left * 2.5f);
                gain.Icon.rectTransform.localScale = new Vector3(-1f, 1f, 1f) * (1f + 0.25f * Mathf.Sin(gain.Pop * Mathf.PI));
                // Mirrored, so the pivot is on the outer side.
                gain.Area.pivot = new Vector2(0f, 0.5f);
                gain.Area.anchoredPosition = new Vector2(60f * (1f - there), -40f + gain.Y);
                row++;
            }
        }

        /// <summary>Nothing is being said.</summary>
        public bool Silent => messageLeft <= 0f;

        public void Say(string text, float seconds = 2.5f)
        {
            if (messageLeft <= 0f || message.text != text) messageFor = 0f;
            message.text = text;
            messageLeft = seconds;
            float high = message.preferredHeight;
            messageBack.rectTransform.sizeDelta = new Vector2(Mathf.Clamp(message.preferredWidth + 320f, 700f, 1300f), high + 28f);
        }

        /// <summary>What E does with the thing in front of the player, or nothing.</summary>
        public void Prompt(string text)
        {
            if (text != "")
            {
                prompt.Set(text);
                promptBack.rectTransform.sizeDelta = new Vector2(prompt.Width + 180f, 40f);
            }
            asked = text;
        }

        string asked = "";
        /// <summary>For tests: the invitation shown now.</summary>
        internal string Asked => asked;

        /// <summary>Marks show which way to turn; at the ends of the strip, turn further.</summary>
        static void Point(RawImage mark, float x, float z, float yaw)
        {
            float share = Mathf.DeltaAngle(yaw, Mathf.Atan2(x, z) * Mathf.Rad2Deg) / CompassAngle;
            mark.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(share, -0.5f, 0.5f) * CompassWidth, 0f);
            mark.rectTransform.localScale = Vector3.one * (Mathf.Abs(share) >= 0.5f ? 0.72f : 1f);
        }

        void TurnCompass(float yaw)
        {
            for (int i = 0; i < ticks.Length; i++)
            {
                float share = Mathf.DeltaAngle(yaw, i * CompassStep) / CompassAngle;
                bool seen = Mathf.Abs(share) < 0.5f;
                float clear = Mathf.Clamp01((0.5f - Mathf.Abs(share)) * 6f);
                var at = new Vector2(share * CompassWidth, 0f);
                ticks[i].enabled = seen && i % 3 != 0;
                ticks[i].rectTransform.anchoredPosition = at;
                ticks[i].color = new Color(Ui.Soft.r, Ui.Soft.g, Ui.Soft.b, 0.55f * clear);
                if (i % 3 != 0) continue;
                Text wind = winds[i / 3];
                wind.enabled = seen;
                wind.rectTransform.anchoredPosition = at;
                Color colour = i % 6 == 0 ? Ui.Bright : Ui.Soft;
                wind.color = new Color(colour.r, colour.g, colour.b, clear);
            }
        }

        void Lead(string what, Cell to, Body body, float yaw)
        {
            float x = to.X + 0.5f - body.X, z = to.Z + 0.5f - body.Z;
            Point(siteMark, x, z, yaw);
            int up = to.Y - body.Feet.Y;
            nearby.text = $"{what}: {Mathf.Sqrt(x * x + z * z):0} м" + (up > 1 ? $", на {up} м выше" : up < -1 ? $", на {-up} м ниже" : ", на этой глубине");
        }

        void ShowSiege(Siege siege, World world, Body body, float yaw, float seconds)
        {
            TurnCompass(yaw);
            hearthMark.enabled = world.HasHearth;
            Point(hearthMark, world.Hearth.X + 0.5f - body.X, world.Hearth.Z + 0.5f - body.Z, yaw);
            Point(heartMark, world.Heart.X + 0.5f - body.X, world.Heart.Z + 0.5f - body.Z, yaw);
            for (int i = 0; i < MaxEnemyMarks; i++)
            {
                // Whoever has not noticed the player is not on the compass either.
                bool shown = i < siege.Enemies.Count && !siege.Enemies[i].Asleep;
                enemyMarks[i].enabled = shown;
                if (!shown) continue;
                bool scout = siege.Enemies[i].Kind == EnemyKind.Scout;
                Ui.Draw(enemyMarks[i], scout ? "scout" : "enemy");
                enemyMarks[i].color = scout ? new Color(1f, 0.86f, 0.2f) : Ui.Bad;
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
                Ui.Draw(siteMark, Glyph(site.Kind));
                siteMark.color = nearby.color = Colour(site.Kind);
                Lead(Name(site.Kind), site.Cell, body, yaw);
            }
            Ruin ruin = siege.Trail ?? siege.Felt;
            bool led = site == null && ruin != null && siege.Visited != ruin;
            if (led)
            {
                Ui.Draw(siteMark, "ruin");
                siteMark.enabled = nearby.enabled = true;
                siteMark.color = nearby.color = ruin.Great ? RelicColour : new Color(0.95f, 0.82f, 0.55f);
                Lead(Name(ruin.Kind), ruin.Cell, body, yaw);
            }
            if (site == null && !led && siege.Fresh is Cell cave && body.Feet.Y < Generator.Ground(world) - 6)
            {
                Ui.Draw(siteMark, "cave");
                siteMark.enabled = nearby.enabled = true;
                siteMark.color = nearby.color = new Color(0.35f, 0.9f, 0.8f);
                Lead("Свежая пещера", cave, body, yaw);
            }
            if (!siteMark.enabled) LeadToTown(world, body, yaw);
            keeperBar.SetActive(siege.Keeper != null);
            if (siege.Keeper != null)
            {
                keeper.Set(siege.Keeper.Health / siege.Keeper.Info.Health, seconds);
                keeperName.text = siege.Act == KeeperAct.Stunned ? "Хранитель Сердца оглушён: бей!" : "Хранитель Сердца";
            }
            noiseBar.SetActive(!siege.Attacked && siege.Noise > 0.25f);
            noise.Set(siege.Noise, seconds);
            noise.Colour = siege.Noise > Siege.NoiseLoud ? new Color(1f, 0.42f, 0.25f) : new Color(0.85f, 0.8f, 0.7f);
            breathBar.SetActive(siege.Breath < 1f);
            breath.Set(siege.Breath, seconds);
            breath.Colour = siege.Breath < 0.3f ? Color.Lerp(new Color(1f, 0.35f, 0.25f), Color.white, Mathf.PingPong(Time.time * 3f, 0.5f)) : Ui.Water;
            ailment.text = Ailment(siege);
            blood = siege.Aflame > 0f ? new Color(0.92f, 0.45f, 0.1f) : siege.Poison > 0f ? new Color(0.42f, 0.62f, 0.16f) : siege.Cold > 0f ? new Color(0.3f, 0.6f, 0.82f) : Ui.Blood;
            wet.color = body.Submerged ? new Color(0.02f, 0.2f, 0.3f, 0.16f) : Color.clear;
            int left = Mathf.CeilToInt(siege.UntilSiege);
            day.text = siege.Attacked ? $"Орда {siege.Beaten + 1}{Sky(siege.Weather)}: осталось врагов {siege.Left}"
                : $"День {siege.Day}{(siege.Night ? ", ночь" : "")}{Sky(siege.Weather)}. Орда через {left / 60}:{left % 60:00}" + (siege.SiegeWeather == Weather.Rain ? " в дождь" : siege.SiegeWeather == Weather.Fog ? " в туман" : siege.SiegeWeather == Weather.Snow ? " в снег" : "") + (siege.Keeper != null ? " (время замерло)" : "");
            if (siege.Training) day.text = "Арена";
            memory.text = Memory(siege);
            day.color = siege.Attacked || left < 60 ? Ui.Bad : Ui.Bright;
            string sky = siege.Attacked ? "horde" : siege.Weather == Weather.Rain ? "rain" : siege.Weather == Weather.Fog ? "fog" : siege.Weather == Weather.Snow ? "snow" : siege.Night ? "moon" : "sun";
            if (sky != shownWeather) Ui.Draw(weatherGlyph, shownWeather = sky);
            weatherGlyph.color = siege.Attacked ? Ui.Bad : sky == "sun" ? Ui.Gold : new Color(0.75f, 0.84f, 0.96f);
            weatherGlyph.rectTransform.anchoredPosition = new Vector2(-day.preferredWidth / 2f - 6f, -86f);
        }

        /// <summary>The hint for a new player in the corner, or nothing.</summary>
        public void ShowLesson(Lessons lessons, Hero hero)
        {
            Lesson? now = lessons?.Now;
            lesson.gameObject.SetActive(now.HasValue);
            if (!now.HasValue) return;
            var (heading, text) = Describe(now.Value, hero, run.Bag);
            var (done, goalOf) = lessons.Progress(now.Value);
            bool praised = lessons.Praised;
            if (heading != lastLesson)
            {
                lastLesson = heading;
                lessonShown = 0f;
            }
            lessonShown += Time.unscaledDeltaTime;
            float there = Ui.Ease(lessonShown / 0.35f);
            lessonGroup.alpha = there;
            lesson.anchoredPosition = new Vector2(-40f * (1f - there), -176f);
            lessonTitle.text = praised ? heading + " — готово" : heading + (goalOf > 0 ? $"  {done}/{goalOf}" : "");
            lessonTitle.color = praised ? Ui.Good : Ui.Gold;
            lessonText.text = text;
            lessonText.color = praised ? Ui.Faint : Ui.Bright;
            lesson.sizeDelta = new Vector2(640f, 74f + lessonText.preferredHeight);
        }

        public void Refresh(Run run, Siege siege, Body body, float yaw, float seconds, Biome land = Biome.Rock)
        {
            Cell feet = body.Feet;
            ShowSiege(siege, run.World, body, yaw, seconds);
            int ground = Generator.Ground(run.World);
            place.text = land == Biome.Rock ? Name(Generator.LayerAt(run.World, feet.Y)) : Name(land);
            depth.text = $"{Mathf.Max(0, ground - feet.Y)} м";
            depth.rectTransform.anchoredPosition = new Vector2(52f + place.preferredWidth, -15f);
            int left = Mathf.Max(0, feet.Y - run.World.Heart.Y);
            float dx = run.World.Heart.X + 0.5f - body.X, dz = run.World.Heart.Z + 0.5f - body.Z;
            goal.text = run.HasHeart ? "Сердце у тебя" : run.HeartFree ? "Хранитель повержен: забери Сердце" : $"Сердце: {left} м вниз и {Mathf.Sqrt(dx * dx + dz * dz):0} м в сторону";

            health.Set(run.Health / run.HealthLimit, seconds);
            healthWords.text = $"{Mathf.CeilToInt(run.Health)} / {run.HealthLimit:0}";
            stamina.Set(siege.Stamina / Duels.MaxStamina, seconds);
            stamina.Colour = siege.Stamina <= 0f || siege.Reeling > 0f ? Color.Lerp(Strength, Ui.Bad, 0.5f + 0.5f * Mathf.Sin(Time.time * 14f)) : Strength;
            food.Set(run.Food / Run.MaxFood, seconds);
            oil.Set(run.Oil / run.OilLimit, seconds);
            float beat = 0.55f + 0.45f * Mathf.Sin(Time.time * 6f);
            bool weak = run.Health < run.HealthLimit * 0.3f;
            health.Colour = weak ? Color.Lerp(blood, new Color(1f, 0.45f, 0.35f), beat) : blood;
            foodGlyph.color = run.Food < Run.Hungry ? Color.Lerp(Ui.Bad, Ui.Bright, beat) : Ui.Leaf;
            oilGlyph.color = run.Oil < 30f ? Color.Lerp(Ui.Bad, Ui.Bright, beat) : Ui.Flame;

            special.Picture = PowerGlyph(run.Hero);
            special.Show(siege.SpecialReady, siege.SpecialRest, Ui.Gold, false, false, seconds);
            horn.Show(siege.Recalling > 0f ? siege.Recalling : 1f, 0f, Ui.Gold, siege.Recalling > 0f, false, seconds);
            lamp.Show(1f, 0f, Ui.Flame, run.LampOn, run.Oil <= 0f, seconds);
            bool meals = run.Count(Block.Berries) + run.Count(Block.Mushroom) + run.Count(Block.Meat) + run.Count(Block.Stew) > 0;
            meal.Show(1f, 0f, Ui.Leaf, meals && run.Food < Run.Hungry, !meals, seconds);

            Arm? arm = run.Arm;
            int most = arm?.Info.Rounds ?? 0;
            rounds.enabled = most > 0;
            if (most > 0)
            {
                rounds.text = siege.Reloading ? "перезарядка" : $"{siege.Rounds} / {most}";
                rounds.color = siege.Reloading ? Ui.Soft : siege.Rounds == 1 ? Ui.Bad : Ui.Bright;
            }
            Block now = run.Bag.Held;
            if (now != lastHeld)
            {
                lastHeld = now;
                held.text = now == Block.Air ? "" : Describe(now, run).title;
                heldBack.enabled = held.text != "";
                heldBack.rectTransform.sizeDelta = new Vector2(held.preferredWidth + 180f, 36f);
                heldLeft = 2.4f;
            }
            heldLeft -= seconds;
            heldGroup.alpha = Mathf.Clamp01(heldLeft * 2f);
            for (int i = 0; i < tiles.Length; i++)
            {
                tiles[i].Show(run.Bag.At(i), run);
                tiles[i].Tick(seconds, false, i == run.Bag.Chosen, 8f);
            }
            ShowGains(seconds);

            if (run.Health < lastHealth) hurtShown = Mathf.Min(1f, hurtShown + (lastHealth - run.Health) * 0.05f);
            lastHealth = run.Health;
            hurtShown = Mathf.MoveTowards(hurtShown, 0f, seconds * 1.5f);
            hurt.color = new Color(0.62f, 0.04f, 0.03f, Mathf.Max(hurtShown * 0.8f, weak ? 0.22f + 0.1f * beat : 0f));

            messageLeft -= seconds;
            messageFor += seconds;
            float said = Ui.Ease(messageFor / 0.25f);
            messageGroup.alpha = said * Mathf.Clamp01(messageLeft * 2f);
            messageBack.rectTransform.anchoredPosition = new Vector2(0f, -170f - 14f * (1f - said));
            promptGroup.alpha = Ui.Near(promptGroup.alpha, asked != "" ? 1f : 0f, seconds, 20f);

            // The bag covers the middle; what matters around it stays.
            playingGroup.alpha = Ui.Near(playingGroup.alpha, Bags.IsOpen ? 0f : 1f, Time.unscaledDeltaTime, 16f);
        }
    }
}
