using System.Collections.Generic;
using System.Text.RegularExpressions;
using Glubina.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Glubina
{
    /// <summary>The colours, letters and pictures of the interface, and the building of its parts.</summary>
    static class Ui
    {
        public static readonly Color Bright = new Color(0.95f, 0.92f, 0.86f), Soft = new Color(0.76f, 0.72f, 0.65f), Faint = new Color(0.56f, 0.53f, 0.49f);
        public static readonly Color Gold = new Color(0.93f, 0.76f, 0.46f), Good = new Color(0.65f, 0.86f, 0.5f), Bad = new Color(1f, 0.5f, 0.36f), Dark = new Color(0.03f, 0.028f, 0.032f);
        public static readonly Color Blood = new Color(0.8f, 0.2f, 0.17f), Leaf = new Color(0.55f, 0.74f, 0.3f), Flame = new Color(0.95f, 0.63f, 0.22f), Water = new Color(0.45f, 0.78f, 0.95f);
        /// <summary>The sizes of letters.</summary>
        public const int Tiny = 17, Small = 20, Usual = 23, Large = 29, Heading = 40, Huge = 96;

        public static readonly Vector2 Half = new Vector2(0.5f, 0.5f), TopLeft = new Vector2(0f, 1f), Top = new Vector2(0.5f, 1f), TopRight = Vector2.one,
            Left = new Vector2(0f, 0.5f), Right = new Vector2(1f, 0.5f), Bottom = new Vector2(0.5f, 0f), BottomRight = new Vector2(1f, 0f);

        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        static readonly Dictionary<string, int> glyphs = new Dictionary<string, int>();

        /// <summary>What stays as it is when a picture is stretched: left, bottom, right, top.</summary>
        static Vector4 Border(string name)
        {
            switch (name)
            {
                case "panel": return Vector4.one * 64f;
                case "tile": return Vector4.one * 20f;
                case "chosen": return Vector4.one * 40f;
                case "bar":
                case "bar_mask": return new Vector4(20f, 0f, 20f, 0f);
                case "button":
                case "button_on": return new Vector4(28f, 14f, 28f, 14f);
                case "key": return Vector4.one * 12f;
                default: return Vector4.zero;
            }
        }

        public static Sprite Sprite(string name)
        {
            if (sprites.TryGetValue(name, out Sprite found) && found) return found;
            var picture = Art.Load<Texture2D>("Textures/ui/" + name);
            return sprites[name] = UnityEngine.Sprite.Create(picture, new Rect(0, 0, picture.width, picture.height), Half, 100f, 0, SpriteMeshType.FullRect, Border(name));
        }

        public static Font Font(string name) => fonts.TryGetValue(name, out Font found) && found ? found : fonts[name] = Art.Load<Font>("Fonts/" + name);

        public static RectTransform Node(Transform parent, string name, Vector2 anchor, Vector2 at, Vector2 size)
        {
            var node = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            node.SetParent(parent, false);
            Put(node, anchor, at, size);
            return node;
        }

        /// <summary>Everything hangs by the point of its parent it belongs to.</summary>
        public static void Put(RectTransform node, Vector2 anchor, Vector2 at, Vector2 size)
        {
            node.anchorMin = node.anchorMax = node.pivot = anchor;
            node.anchoredPosition = at;
            node.sizeDelta = size;
        }

        /// <summary>Fills the parent, a little less or more on all sides.</summary>
        public static RectTransform Spread(RectTransform node, float more = 0f)
        {
            node.anchorMin = Vector2.zero;
            node.anchorMax = Vector2.one;
            node.pivot = Half;
            node.anchoredPosition = Vector2.zero;
            node.sizeDelta = Vector2.one * (2f * more);
            return node;
        }

        /// <summary>A picture by its name, or a plain area when the name is null.</summary>
        public static Image Picture(Transform parent, string name, string picture, Vector2 anchor, Vector2 at, Vector2 size, Color colour)
        {
            var image = Node(parent, name, anchor, at, size).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = colour;
            if (picture == null) return image;
            image.sprite = Sprite(picture);
            if (Border(picture) != Vector4.zero) image.type = Image.Type.Sliced;
            return image;
        }

        public static RawImage Glyph(Transform parent, string glyph, Vector2 anchor, Vector2 at, float size, Color colour)
        {
            var image = Node(parent, "Glyph", anchor, at, Vector2.one * size).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.texture = Art.Load<Texture2D>("Textures/ui/glyphs");
            image.color = colour;
            Draw(image, glyph);
            return image;
        }

        /// <summary>Shows another glyph. An empty name hides the picture.</summary>
        public static void Draw(RawImage image, string glyph)
        {
            image.enabled = !string.IsNullOrEmpty(glyph);
            if (!image.enabled) return;
            if (glyphs.Count == 0)
                foreach (string name in Art.Load<TextAsset>("Textures/ui/glyphs").text.Split('\n'))
                    if (name.Trim() != "") glyphs[name.Trim()] = glyphs.Count;
            if (!glyphs.TryGetValue(glyph, out int n)) Debug.LogError("There is no glyph " + glyph);
            float rows = Mathf.Ceil(glyphs.Count / 8f);
            image.uvRect = new Rect(n % 8 / 8f, 1f - (n / 8 + 1) / rows, 1f / 8f, 1f / rows);
        }

        public static Text Words(Transform parent, string name, Vector2 anchor, Vector2 at, Vector2 size, int letters, TextAnchor align, Color colour, string font = "Text")
        {
            var text = Node(parent, name, anchor, at, size).gameObject.AddComponent<Text>();
            text.font = Font(font);
            text.fontSize = letters;
            text.alignment = align;
            text.color = colour;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.lineSpacing = 1.05f;
            // Letters stay readable over a bright sky.
            var under = text.gameObject.AddComponent<Shadow>();
            under.effectColor = new Color(0f, 0f, 0f, 0.8f);
            under.effectDistance = new Vector2(1.4f, -1.4f);
            return text;
        }

        public static CanvasGroup Group(Component node) => node.gameObject.AddComponent<CanvasGroup>();

        /// <summary>Fast at first and gentle at the end.</summary>
        public static float Ease(float t)
        {
            t = 1f - Mathf.Clamp01(t);
            return 1f - t * t * t;
        }

        public static float Near(float from, float to, float seconds, float speed) => Mathf.Lerp(from, to, 1f - Mathf.Exp(-seconds * speed));

        public static bool Over(RectTransform area, Vector2 point) => area.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(area, point);

        /// <summary>A number as it fits into a small place.</summary>
        public static string Short(int count) => count < 1000 ? count.ToString() : count / 1000 + "к";
    }

    /// <summary>The pictures of things to carry: icons.py draws them on one sheet, blocks by number and tools after them.</summary>
    static class Pictures
    {
        const int Columns = 12, Rows = 11, Tools = 96;
        public const int Lamp = Tools + 24, Horn = Tools + 25;
        /// <summary>The bucket with water in it. No thing has this number.</summary>
        public const int FullBucket = Blocks.Kinds;

        public static Texture2D Sheet => Art.Load<Texture2D>(Settings.Now.Sculpted ? "Textures/items" : "Textures/items_old");

        public static int Of(Block item, Run run, int better = 0) => item == Block.Pick ? (int)Arms.Of(ArmKind.Pick, Arms.OfTier(run.PickTier + better)) : item == Block.Weapon ? (int)Arms.Of(Arms.KindOf(run.Hero, run.Second), Arms.OfTier(run.WeaponTier + better)) : item == Block.Bucket && run.BucketWater > 0 ? FullBucket : (int)item;

        /// <summary>Shapes made of a stuff have a sheet of their own, see <see cref="Things"/>.</summary>
        public static void Put(RawImage image, int picture)
        {
            if (Glazing.IsItem((Block)picture))
            {
                // By the numbers of Pane: tools/BlenderScripts/greenhouse.py drew them.
                image.texture = Art.Load<Texture2D>("Textures/greenhouse_items");
                image.uvRect = new Rect((int)Glazing.PartOf((Block)picture) / 8f, 0f, 1f / 8f, 1f);
                return;
            }
            if (picture >= Blocks.FirstCrop)
            {
                // All of the fields: tools/BlenderScripts/crops.py drew them. Harvests by their numbers, then seeds, then tools and food for plants.
                int from = picture - Blocks.FirstCrop, cell = picture == FullBucket ? 65 : picture == (int)Block.Bucket ? 64 : from > 128 ? from - 63 : from >= 64 ? from - 32 : from;
                image.texture = Art.Load<Texture2D>("Textures/crop_items");
                image.uvRect = new Rect(cell % 8 / 8f, 1f - (cell / 8 + 1) / 9f, 1f / 8f, 1f / 9f);
                return;
            }
            if (picture >= (int)Block.Branch)
            {
                // The branch and the saplings: tools/BlenderScripts/tree_things.py drew them.
                int at = picture - (int)Block.Branch;
                image.texture = Art.Load<Texture2D>("Textures/tree_items");
                image.uvRect = new Rect(at % 6 / 6f, 1f - (at / 6 + 1) / 4f, 1f / 6f, 1f / 4f);
                return;
            }
            if (Blocks.IsPlant((Block)picture))
            {
                // tools/BlenderScripts/wild.py drew them.
                image.texture = Art.Load<Texture2D>("Textures/wild_items");
                image.uvRect = new Rect((picture == (int)Block.Bush ? 0 : picture == (int)Block.BerryBush ? 1 : 2) / 4f, 0f, 1f / 4f, 1f);
                return;
            }
            // The works and all that came later have no pictures on the sheet, so the game draws them itself.
            bool thing = (Blocks.IsThing((Block)picture) || Blocks.IsWork((Block)picture) || Blocks.IsNature((Block)picture)) && Things.Now != null, piece = Pieces.Has((Block)picture) && Pieces.Now != null;
            image.texture = piece ? Pieces.Now.Sheet((Block)picture) : thing ? Things.Now.Sheet : Sheet;
            image.uvRect = piece ? Pieces.Now.Area((Block)picture) : thing ? Things.Now.Area((Block)picture) : Area(picture);
        }

        static Rect Area(int picture) => new Rect((float)(picture % Columns) / Columns, 1f - (picture / Columns + 1f) / Rows, 1f / Columns, 1f / Rows);

        /// <summary>The model to hold, or null when the thing is a plain block.</summary>
        public static string Model(Block item)
        {
            switch (item)
            {
                case Block.Coal: return "CoalLump";
                case Block.Iron: return "IronLump";
                case Block.Crystal: return "CrystalShard";
                case Block.Cord: return "CordCoil";
                case Block.Torch:
                case Block.Spikes:
                case Block.Keg:
                case Block.Turret:
                case Block.Berries:
                case Block.Stew:
                case Block.Pump:
                case Block.Door:
                case Block.Hatch:
                case Block.Lever:
                case Block.Plate:
                case Block.Rail:
                case Block.Cart:
                case Block.Meat: return item.ToString();
                default: return null;
            }
        }

        static readonly Color[] Mails =
        {
            new Color(0.75f, 0.55f, 0.35f, 0.3f), new Color(0.95f, 0.5f, 0.25f, 0.38f), new Color(1f, 0.8f, 0.2f, 0.45f),
            new Color(0.75f, 0.8f, 0.9f, 0.4f), new Color(0.25f, 0.85f, 1f, 0.5f), new Color(1f, 0.4f, 0.12f, 0.45f)
        };

        static readonly Color[] Ores =
        {
            new Color(0.62f, 0.6f, 0.56f, 0.34f), new Color(0.95f, 0.5f, 0.25f, 0.38f), new Color(1f, 0.8f, 0.2f, 0.45f),
            new Color(0.75f, 0.8f, 0.9f, 0.4f), new Color(0.25f, 0.85f, 1f, 0.5f), new Color(1f, 0.4f, 0.12f, 0.45f)
        };

        /// <summary>The light a thing lies in, by what it is good for.</summary>
        public static Color Glow(Block item, Run run)
        {
            int tier = item == Block.Pick ? run.PickTier : item == Block.Weapon ? run.WeaponTier : -1;
            if (tier >= 0) return tier == 0 ? new Color(0.62f, 0.6f, 0.56f, 0.34f) : tier == 1 ? new Color(0.95f, 0.68f, 0.3f, 0.45f) : new Color(0.25f, 0.85f, 1f, 0.5f);
            if (Blocks.IsArm(item)) return Ores[(int)Arms.OreOf(item)];
            if (Blocks.IsArmour(item)) return Mails[(int)Armours.MailOf(item)];
            if (Run.Meal(item).food > 0f) return new Color(0.5f, 0.85f, 0.3f, 0.3f);
            if (Blocks.IsSapling(item) || Crops.Sown(item) != CropKind.None || item == Block.Compost) return new Color(0.45f, 0.85f, 0.35f, 0.26f);
            if (Glazing.IsItem(item)) return new Color(0.9f, 0.6f, 0.3f, 0.16f);
            if (item == Block.EtherFeed) return new Color(1f, 0.6f, 0.15f, 0.4f);
            if (Blocks.IsWork(item)) return new Color(0.9f, 0.6f, 0.3f, 0.16f);
            if (Blocks.IsTrap(item)) return new Color(1f, 0.34f, 0.2f, 0.32f);
            if (Blocks.IsMachine(item) && !Blocks.Opens(item) || item == Block.Pump || item == Block.Cart) return new Color(0.45f, 0.62f, 1f, 0.3f);
            if (item == Block.Torch || item == Block.Hearth) return new Color(1f, 0.7f, 0.25f, 0.34f);
            if (item == Block.Heart) return new Color(1f, 0.15f, 0.2f, 0.55f);
            if (item == Block.RubyOre) return new Color(1f, 0.2f, 0.35f, 0.35f);
            if (item == Block.EmeraldOre) return new Color(0.2f, 1f, 0.5f, 0.32f);
            if (item == Block.Iron || item == Block.Coal || item == Block.SilverOre) return new Color(0.85f, 0.75f, 0.6f, 0.2f);
            return item == Block.Crystal ? new Color(0.25f, 0.85f, 1f, 0.35f) : new Color(1f, 1f, 1f, 0.09f);
        }
    }

    /// <summary>A place for one kind of thing: in the bag, in the quick bar, in a recipe.</summary>
    sealed class Tile
    {
        public readonly RectTransform Area;
        readonly RectTransform inside;
        readonly Image rise, chosen, light;
        readonly RawImage picture;
        readonly Text count;
        readonly Vector2 home;
        int shownPicture = -1, shownCount = -1;
        float pop, hover, pick;

        public Tile(Transform parent, string name, Vector2 anchor, Vector2 at, float size, string key = null)
        {
            Area = Ui.Node(parent, name, anchor, at, Vector2.one * size);
            home = at;
            inside = Ui.Spread(Ui.Node(Area, "Inside", Ui.Half, Vector2.zero, Vector2.zero));
            Ui.Spread(Ui.Picture(inside, "Back", "tile", Ui.Half, Vector2.zero, Vector2.zero, Color.white).rectTransform);
            rise = Ui.Picture(inside, "Rise", "rise", Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
            Ui.Spread(rise.rectTransform, -5f);
            light = Ui.Picture(inside, "Light", null, Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
            Ui.Spread(light.rectTransform, -5f);
            picture = Ui.Node(inside, "Icon", Ui.Half, Vector2.zero, Vector2.one * (size * 0.8f)).gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            picture.enabled = false;
            chosen = Ui.Picture(inside, "Chosen", "chosen", Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
            Ui.Spread(chosen.rectTransform, 12f);
            count = Ui.Words(inside, "Count", Ui.BottomRight, new Vector2(-8f, 5f), new Vector2(size, 24f), Ui.Small, TextAnchor.LowerRight, Ui.Bright, "Strong");
            if (key != null) Ui.Words(inside, "Key", Ui.TopLeft, new Vector2(9f, -5f), new Vector2(30f, 20f), Ui.Tiny - 1, TextAnchor.UpperLeft, Ui.Soft, "Strong").text = key;
        }

        /// <summary>Shows a picture of the sheet, or nothing when it is 0. A count of 1 or less is not written.</summary>
        public void Show(int wanted, int number, Color glow, bool dim = false)
        {
            if (wanted > 0 && (wanted != shownPicture || number > shownCount) && shownPicture >= 0) pop = 1f;
            if (wanted != shownPicture)
            {
                picture.enabled = wanted > 0;
                Pictures.Put(picture, wanted);
            }
            if (number != shownCount) count.text = number > 1 ? Ui.Short(number) : "";
            shownPicture = wanted;
            shownCount = number;
            picture.color = dim ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
            rise.color = wanted > 0 ? glow : Color.clear;
        }

        public void Show(Block item, Run run, bool dim = false) =>
            Show(item == Block.Air ? 0 : Pictures.Of(item, run), item == Block.Air ? 0 : run.Count(item), Pictures.Glow(item, run), dim);

        /// <summary>The sheets of pictures have changed.</summary>
        public void Redraw()
        {
            if (shownPicture > 0) Pictures.Put(picture, shownPicture);
        }

        public void Tick(float seconds, bool under, bool marked, float lift = 0f)
        {
            pop = Mathf.MoveTowards(pop, 0f, seconds * 4.5f);
            hover = Ui.Near(hover, under ? 1f : 0f, seconds, 18f);
            pick = Ui.Near(pick, marked ? 1f : 0f, seconds, 18f);
            picture.rectTransform.localScale = Vector3.one * (1f + 0.22f * Mathf.Sin(pop * Mathf.PI) + 0.07f * hover);
            light.color = new Color(1f, 0.9f, 0.7f, 0.1f * hover);
            chosen.color = new Color(1f, 1f, 1f, Mathf.Max(pick, hover * 0.4f));
            Area.anchoredPosition = home + new Vector2(0f, lift * pick);
        }
    }

    /// <summary>A bar with pointed ends. What has just been lost stays pale for a moment.</summary>
    sealed class Bar
    {
        public readonly RectTransform Area;
        readonly Image fill, trail;
        readonly RectTransform track;
        float shown = -1f, lost, wait;

        public Bar(Transform parent, string name, Vector2 anchor, Vector2 at, Vector2 size, Color colour)
        {
            Image frame = Ui.Picture(parent, name, "bar", anchor, at, size, Color.white);
            Area = frame.rectTransform;
            float finer = 28f / size.y;
            frame.pixelsPerUnitMultiplier = finer;
            Image mask = Ui.Picture(Area, "Mask", "bar_mask", Ui.Half, Vector2.zero, Vector2.zero, Color.white);
            mask.pixelsPerUnitMultiplier = finer;
            Ui.Spread(mask.rectTransform);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            track = mask.rectTransform;
            trail = Ui.Picture(track, "Trail", "fill", Ui.Half, Vector2.zero, Vector2.zero, new Color(1f, 0.85f, 0.7f, 0.75f));
            fill = Ui.Picture(track, "Fill", "fill", Ui.Half, Vector2.zero, Vector2.zero, colour);
            Stretch(trail, 1f);
            Stretch(fill, 1f);
        }

        public Color Colour { set => fill.color = value; }

        static void Stretch(Image part, float share)
        {
            part.rectTransform.anchorMin = Vector2.zero;
            part.rectTransform.anchorMax = new Vector2(share, 1f);
            part.rectTransform.offsetMin = part.rectTransform.offsetMax = Vector2.zero;
        }

        public void Set(float share, float seconds)
        {
            share = Mathf.Clamp01(share);
            if (shown < 0f) shown = lost = share;
            if (share < shown - 0.004f) wait = 0.45f;
            shown = Mathf.Abs(shown - share) < 0.002f ? share : Ui.Near(shown, share, seconds, 16f);
            wait -= seconds;
            lost = Mathf.Max(shown, wait > 0f ? lost : Mathf.MoveTowards(lost, shown, seconds * 0.7f));
            Stretch(fill, shown);
            Stretch(trail, lost);
        }
    }

    /// <summary>
    /// A line of keys and what they do. In "Tab — сумка    F — лампа" the words before each dash become the picture of a key.
    /// Words that name no key stay words.
    /// </summary>
    sealed class KeyLine
    {
        static readonly Regex Key = new Regex(@"(?:^|(?<=\. )|(?<= {4}))(ЛКМ|ПКМ|СКМ|Колесо|Пробел|Мышь|WASD|Shift|Ctrl|Tab|Esc|Enter|Backspace|[A-Z]|[0-9]|1–[0-9]|A, D)( \([^)]*\))? — ");

        public readonly RectTransform Area;
        readonly TextAnchor align;
        readonly int letters;
        readonly List<(Image back, Text name)> caps = new List<(Image, Text)>();
        readonly List<Text> labels = new List<Text>();
        string shown;
        int usedCaps, usedLabels;

        public float Width { get; private set; }

        public KeyLine(Transform parent, string name, Vector2 anchor, Vector2 at, int letters, TextAnchor align)
        {
            Area = Ui.Node(parent, name, anchor, at, new Vector2(0f, 36f));
            this.letters = letters;
            this.align = align;
        }

        public string Text => shown;

        public void Set(string text)
        {
            if (text == shown) return;
            shown = text;
            usedCaps = usedLabels = 0;
            var parts = new List<(RectTransform part, float x)>();
            float x = 0f;
            int at = 0;
            foreach (Match match in Key.Matches(text))
            {
                Say(text.Substring(at, match.Index - at));
                Press(match.Groups[1].Value);
                x += 8f;
                if (match.Groups[2].Success) Say(match.Groups[2].Value.Trim() + "  ");
                at = match.Index + match.Length;
            }
            Say(text.Substring(at));
            Width = x;
            float start = align == TextAnchor.MiddleCenter ? -x / 2f : 0f;
            foreach (var (part, from) in parts) part.anchoredPosition = new Vector2(start + from, 0f);
            for (int i = usedCaps; i < caps.Count; i++) caps[i].back.gameObject.SetActive(false);
            for (int i = usedLabels; i < labels.Count; i++) labels[i].gameObject.SetActive(false);

            void Say(string words)
            {
                bool gap = words.EndsWith("    ");
                words = words.Trim();
                if (words == "") return;
                if (usedLabels == labels.Count)
                {
                    Text made = Ui.Words(Area, "Label", Ui.Left, Vector2.zero, new Vector2(100f, 36f), letters, TextAnchor.MiddleLeft, Ui.Bright);
                    made.horizontalOverflow = HorizontalWrapMode.Overflow;
                    labels.Add(made);
                }
                Text label = labels[usedLabels++];
                label.gameObject.SetActive(true);
                label.text = words;
                parts.Add((label.rectTransform, x));
                x += label.preferredWidth + (gap ? 34f : 10f);
            }

            void Press(string key)
            {
                if (usedCaps == caps.Count)
                {
                    Image back = Ui.Picture(Area, "Key", "key", Ui.Left, Vector2.zero, new Vector2(34f, 34f), Color.white);
                    Text made = Ui.Words(back.transform, "Name", Ui.Half, new Vector2(0f, 2f), new Vector2(200f, 34f), letters - 3, TextAnchor.MiddleCenter, new Color(0.13f, 0.11f, 0.1f), "Strong");
                    Object.Destroy(made.GetComponent<Shadow>());
                    caps.Add((back, made));
                }
                var (cap, name) = caps[usedCaps++];
                cap.gameObject.SetActive(true);
                name.text = key;
                float wide = Mathf.Max(34f, name.preferredWidth + 18f);
                cap.rectTransform.sizeDelta = new Vector2(wide, 34f);
                parts.Add((cap.rectTransform, x));
                x += wide;
            }
        }
    }

    /// <summary>A part of a screen that comes in after the ones before it.</summary>
    sealed class Entry
    {
        readonly RectTransform area;
        readonly CanvasGroup group;
        readonly Vector2 from;
        readonly float wait;
        Vector2 home;

        public Entry(RectTransform area, float wait, Vector2 from)
        {
            this.area = area;
            this.wait = wait;
            this.from = from;
            group = area.TryGetComponent(out CanvasGroup found) ? found : Ui.Group(area);
            home = area.anchoredPosition;
        }

        /// <summary>Puts the part where it belongs after so many seconds of the screen.</summary>
        public void Show(float time)
        {
            float t = Ui.Ease((time - wait) / 0.24f);
            group.alpha = t;
            area.anchoredPosition = home + from * (1f - t);
        }
    }
}
