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
            Block.Support, Block.Torch, Block.Dirt, Block.Stone, Block.Rubble, Block.Timber, Block.Slate, Block.Basalt
        };

        static readonly (Recipe recipe, string text)[] Recipes =
        {
            (Recipe.Supports, "3 опоры — 1 корень"),
            (Recipe.Torches, "4 факела — 1 корень, 1 уголь"),
            (Recipe.LampOil, "Масло в лампу — 1 уголь"),
            (Recipe.IronPick, "Железная кирка — 3 железа, 1 корень"),
            (Recipe.CrystalPick, "Кристальная кирка — 3 кристалла, 1 корень"),
            (Recipe.IronSword, "Железный меч — 4 железа, 1 корень"),
            (Recipe.CrystalSword, "Кристальный меч — 4 кристалла, 1 корень")
        };

        static readonly Color Bright = new Color(0.96f, 0.92f, 0.84f), Dim = new Color(0.96f, 0.92f, 0.84f, 0.4f);
        static readonly Color Back = new Color(0.05f, 0.045f, 0.05f, 0.72f);

        readonly Text[] counts = new Text[Slots.Length];
        readonly Image[] frames = new Image[Slots.Length];
        readonly RawImage[] icons = new RawImage[Slots.Length];
        readonly Text[] recipeLines = new Text[Recipes.Length];
        Font font;
        const float CompassWidth = 560f, CompassAngle = 180f;
        const int MaxEnemyMarks = 24;
        readonly Image[] enemyMarks = new Image[MaxEnemyMarks];
        Image health, oil, hurt, hearth, hearthMark, heartMark;
        GameObject hearthBar;
        Text day, place, goal, message, supplies, title, details;
        GameObject craft, screen, playing;
        int selected;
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
            playing = Group("Playing");
            Transform root = playing.transform;
            Middle(Box(root, "Aim", Half, Half, Vector2.zero, new Vector2(5, 5), new Color(1f, 1f, 1f, 0.8f)));

            place = Label(root, "Place", new Vector2(0, 1), new Vector2(40, -32), new Vector2(700, 46), 34, TextAnchor.UpperLeft);
            goal = Label(root, "Goal", new Vector2(0, 1), new Vector2(40, -78), new Vector2(900, 36), 24, TextAnchor.UpperLeft);
            message = Label(root, "Message", Half, new Vector2(0, -130), new Vector2(1100, 44), 28, TextAnchor.MiddleCenter);
            supplies = Label(root, "Supplies", new Vector2(1, 1), new Vector2(-40, -32), new Vector2(420, 240), 24, TextAnchor.UpperRight);
            Transform compass = Box(root, "Compass", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(CompassWidth + 20, 8), Back).transform;
            for (int i = 0; i < MaxEnemyMarks; i++) enemyMarks[i] = Mark(compass, new Vector2(7, 14), new Color(0.95f, 0.9f, 0.85f));
            heartMark = Mark(compass, new Vector2(10, 26), new Color(0.88f, 0.2f, 0.24f));
            hearthMark = Mark(compass, new Vector2(10, 26), new Color(0.98f, 0.66f, 0.22f));
            day = Label(root, "Day", new Vector2(0.5f, 1), new Vector2(0, -72), new Vector2(900, 40), 28, TextAnchor.UpperCenter);
            Image hearthBack = Box(root, "Hearth", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -124), new Vector2(420, 14), Back);
            hearthBar = hearthBack.gameObject;
            hearth = Box(hearthBack.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.98f, 0.55f, 0.18f));
            health = Bar(root, "Здоровье", 92, new Color(0.78f, 0.25f, 0.2f));
            oil = Bar(root, "Масло", 46, new Color(0.93f, 0.66f, 0.26f));

            Texture atlas = Art.Load<Texture2D>("Textures/blocks");
            for (int i = 0; i < Slots.Length; i++)
            {
                float x = (i - (Slots.Length - 1) / 2f) * 84f;
                frames[i] = Box(root, "Slot", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(x, 78), new Vector2(76, 76), Back);
                icons[i] = new GameObject("Icon").AddComponent<RawImage>();
                icons[i].transform.SetParent(frames[i].transform, false);
                icons[i].texture = atlas;
                icons[i].uvRect = WorldView.TileArea((int)Slots[i]);
                icons[i].rectTransform.sizeDelta = new Vector2(52, 52);
                counts[i] = Label(frames[i].transform, "Count", new Vector2(1, 0), new Vector2(-5, 2), new Vector2(70, 28), 22, TextAnchor.LowerRight);
            }

            craft = Box(root, "Craft", Half, Half, new Vector2(0, 60), new Vector2(760, 422), new Color(0.05f, 0.045f, 0.05f, 0.93f)).gameObject;
            Label(craft.transform, "Title", new Vector2(0, 1), new Vector2(30, -22), new Vector2(700, 40), 30, TextAnchor.UpperLeft).text = "Сделать";
            for (int i = 0; i < Recipes.Length; i++)
                recipeLines[i] = Label(craft.transform, "Recipe", new Vector2(0, 1), new Vector2(30, -80 - i * 46), new Vector2(700, 40), 26, TextAnchor.UpperLeft);
            craft.SetActive(false);

            Image cover = Box(transform, "Screen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.028f, 0.035f, 0.82f));
            cover.rectTransform.sizeDelta = Vector2.zero;
            screen = cover.gameObject;
            title = Label(screen.transform, "Title", Half, new Vector2(0, 210), new Vector2(1500, 130), 96, TextAnchor.MiddleCenter);
            details = Label(screen.transform, "Details", Half, new Vector2(0, -110), new Vector2(1400, 520), 30, TextAnchor.MiddleCenter);
            details.lineSpacing = 1.25f;
        }

        static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        public void ShowScreen(string heading, string text)
        {
            screen.SetActive(true);
            playing.SetActive(false);
            title.text = heading;
            details.text = text;
        }

        public void HideScreen()
        {
            screen.SetActive(false);
            playing.SetActive(true);
        }

        public void Say(string text, float seconds = 2.5f)
        {
            message.text = text;
            messageLeft = seconds;
        }

        public void ToggleCraft() => craft.SetActive(!craft.activeSelf);
        public void Select(int slot) => selected = (slot % Slots.Length + Slots.Length) % Slots.Length;
        public void Scroll(int by) => Select(selected + by);
        public static Recipe? RecipeAt(int index) => index >= 0 && index < Recipes.Length ? Recipes[index].recipe : (Recipe?)null;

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

        void ShowSiege(Siege siege, World world, Body body, float yaw)
        {
            Point(hearthMark, world.Hearth.X + 0.5f - body.X, world.Hearth.Z + 0.5f - body.Z, yaw);
            Point(heartMark, world.Heart.X + 0.5f - body.X, world.Heart.Z + 0.5f - body.Z, yaw);
            for (int i = 0; i < MaxEnemyMarks; i++)
            {
                bool shown = i < siege.Enemies.Count;
                enemyMarks[i].enabled = shown;
                if (shown) Point(enemyMarks[i], siege.Enemies[i].Body.X - body.X, siege.Enemies[i].Body.Z - body.Z, yaw);
            }
            hearthBar.SetActive(siege.Attacked || siege.Hearth < Siege.MaxHearth);
            Fill(hearth, siege.Hearth / Siege.MaxHearth);
            int left = Mathf.CeilToInt(siege.UntilSiege);
            day.text = siege.Attacked ? $"Осада {siege.Beaten + 1}: осталось врагов {siege.Left}" : $"День {siege.Day}, осада через {left / 60}:{left % 60:00}";
            day.color = siege.Attacked || left < 60 ? new Color(1f, 0.5f, 0.32f) : Bright;
        }

        public void Refresh(Run run, Siege siege, Body body, float yaw, float seconds)
        {
            Cell feet = body.Feet;
            ShowSiege(siege, run.World, body, yaw);
            int ground = Generator.Ground(run.World);
            place.text = $"{Name(Generator.LayerAt(run.World, feet.Y))}   {Mathf.Max(0, ground - feet.Y)} м";
            int left = Mathf.Max(0, feet.Y - run.World.Heart.Y);
            float dx = run.World.Heart.X + 0.5f - body.X, dz = run.World.Heart.Z + 0.5f - body.Z;
            goal.text = $"Сердце: {left} м вниз и {Mathf.Sqrt(dx * dx + dz * dz):0} м по красной метке";
            string slam = siege.SlamRest > 0f ? $"удар оземь ({Mathf.CeilToInt(siege.SlamRest)} с)" : "удар оземь";
            string horn = siege.CanReturn ? "рог: домой и обратно" : "рог: домой";
            supplies.text = $"Уголь  {run.Count(Block.Coal)}\nЖелезо  {run.Count(Block.Iron)}\nКристаллы  {run.Count(Block.Crystal)}\n<color=#f5ebd699>Tab — сделать\nQ — {slam}\nH — {horn}</color>";
            Fill(health, run.Health / Run.MaxHealth);
            Fill(oil, run.Oil / Run.MaxOil);
            for (int i = 0; i < Slots.Length; i++)
            {
                int count = run.Count(Slots[i]);
                counts[i].text = count.ToString();
                icons[i].color = count > 0 ? Color.white : new Color(1f, 1f, 1f, 0.25f);
                frames[i].color = i == selected ? new Color(0.93f, 0.66f, 0.26f, 0.9f) : Back;
            }
            for (int i = 0; i < Recipes.Length; i++)
            {
                recipeLines[i].text = $"{i + 1}.  {Recipes[i].text}";
                recipeLines[i].color = run.CanCraft(Recipes[i].recipe) ? Bright : Dim;
            }

            if (run.Health < lastHealth) hurtShown = Mathf.Min(1f, hurtShown + (lastHealth - run.Health) * 0.05f);
            lastHealth = run.Health;
            hurtShown = Mathf.MoveTowards(hurtShown, 0f, seconds * 1.5f);
            hurt.color = new Color(0.6f, 0.05f, 0.03f, hurtShown * 0.45f);

            messageLeft -= seconds;
            message.color = new Color(Bright.r, Bright.g, Bright.b, Mathf.Clamp01(messageLeft * 2f));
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
            Image back = Box(root, label, Vector2.zero, Vector2.zero, new Vector2(170, y), new Vector2(300, 22), Back);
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
            return text;
        }
    }
}
