using System;
using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Glubina
{
    /// <summary>
    /// The bag: who the player is, what they carry, and what can be made of it. The world goes on meanwhile.
    /// Things are dragged, or taken with one click and put down with another.
    /// </summary>
    public sealed class BagScreen : MonoBehaviour
    {
        const float Size = 72f, Step = 78f, DragFrom = 8f;
        const int Across = 9, Down = (Bag.Least - Bag.Quick) / Across, StuffsAcross = 12, ShapesAcross = 6, MostRecipes = 7, PerkPlaces = Perks.Count + Relics.Count;
        const float High = 840f;

        static readonly (string glyph, string name, Recipe[] recipes)[] Trades =
        {
            ("tools", "Снаряжение", new[] { Recipe.IronPick, Recipe.CrystalPick, Recipe.IronWeapon, Recipe.CrystalWeapon }),
            ("home", "Свет, еда и поле", new[] { Recipe.Torches, Recipe.BranchTorches, Recipe.LampOil, Recipe.Stew, Recipe.Bucket, Recipe.Compost, Recipe.EtherFeed }),
            ("build", "Постройки", new[] { Recipe.Supports, Recipe.Planks, Recipe.Door, Recipe.Hatches, Recipe.Bricks, Recipe.Shingles, Recipe.Lamps }),
            ("traps", "Ловушки", new[] { Recipe.Spikes, Recipe.Kegs, Recipe.Turret }),
            ("machines", "Механизмы", new[] { Recipe.Lever, Recipe.Plates, Recipe.Cord, Recipe.Rails, Recipe.Cart, Recipe.Pump }),
            ("petal", "Теплица", new[] { Recipe.GlassWall, Recipe.GlassSill, Recipe.GlassDoor, Recipe.GlassRoof, Recipe.GlassRidge, Recipe.GlassFlat, Recipe.GlassVent }),
            ("hammer", "Мастерская", Array.Empty<Recipe>()),
            ("ironpick", "Инструменты", Array.Empty<Recipe>()),
            ("warrior", "Ближний бой", Array.Empty<Recipe>()),
            ("crossbow", "Дальний бой", Array.Empty<Recipe>()),
            ("mail", "Броня", Array.Empty<Recipe>()),
            ("stairs", "Стройка", Array.Empty<Recipe>())
        };

        sealed class RecipeView
        {
            public RectTransform Area;
            public Image On;
            public Tile Tile;
            public Text Name, State;
            public readonly RawImage[] Icons = new RawImage[2];
            public readonly Text[] Counts = new Text[2];
            public CanvasGroup Group;
            public float Mark, Flash;
        }

        Run run;
        Sounds sounds;
        CanvasGroup group;
        RectTransform frame, left, middle, right;
        readonly Tile[] tiles = new Tile[Bag.Least];
        /// <summary>Rows of the bag that have gone up out of sight.</summary>
        int scrolled;
        Image slide;
        readonly Tile[] stuffs = new Tile[Stuffs.Count - 1], shapes = new Tile[30];
        readonly List<Block> fitting = new List<Block>();
        readonly RawImage[] priceIcons = new RawImage[2];
        readonly Text[] priceCounts = new Text[2];
        RectTransform works;
        Text stuffName, shapeName, shapeText;
        Stuff stuff = Stuff.Oak;
        int picked;
        readonly RecipeView[] recipes = new RecipeView[MostRecipes];
        readonly RectTransform[] tabs = new RectTransform[Trades.Length];
        readonly Image[] tabLights = new Image[Trades.Length];
        readonly RawImage[] tabGlyphs = new RawImage[Trades.Length];
        readonly RectTransform[] perkAreas = new RectTransform[PerkPlaces];
        readonly RawImage[] perkGlyphs = new RawImage[PerkPlaces];
        readonly Text[] perkCounts = new Text[PerkPlaces];
        readonly Tile[] gear = new Tile[4], worn = new Tile[Armours.Slots], mails = new Tile[Armours.Mails];
        readonly RawImage[] empty = new RawImage[Armours.Slots];
        /// <summary>Which armour is shown to be made.</summary>
        Mail mail = Mail.Iron;
        RectTransform forge, eye;
        Text mailName, mailText, guard;
        RawImage eyeGlyph, guardGlyph;
        /// <summary>A setting has been changed here and wants to be kept.</summary>
        public bool Tuned { get; private set; }
        readonly Bar[] bars = new Bar[3];
        readonly Text[] barWords = new Text[3];
        RawImage heroGlyph;
        Text heroName, tradeName, noPerks;
        RectTransform sort, tip;
        Image sortLight;
        Text tipTitle, tipKind, tipText, tipUse;
        CanvasGroup tipGroup;
        RawImage carried;
        RectTransform carriedArea;
        int trade, carriedFrom = -1;
        bool dragging;
        Vector2 takenAt;
        string shownTip = "";
        float shown, tipShown, tradeShown;

        public bool IsOpen { get; private set; }

        internal void Build(Transform parent)
        {
            transform.SetParent(parent, false);
            var whole = Ui.Spread(gameObject.AddComponent<RectTransform>());
            group = Ui.Group(whole);
            Ui.Spread(Ui.Picture(whole, "Cover", null, Ui.Half, Vector2.zero, Vector2.zero, new Color(0.025f, 0.023f, 0.028f, 0.5f)).rectTransform);
            Ui.Spread(Ui.Picture(whole, "Rim", "vignette", Ui.Half, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.7f)).rectTransform);
            frame = Ui.Node(whole, "Frame", Ui.Half, Vector2.zero, new Vector2(1700f, High));
            left = Panel("Hero", new Vector2(-655f, 0f), 370f);
            middle = Panel("Things", new Vector2(-76f, 0f), 768f);
            right = Panel("Trade", new Vector2(588f, 0f), 540f);
            MakeHero();
            MakeThings();
            MakeTrade();

            new KeyLine(frame, "Help", Ui.Bottom, new Vector2(0f, -56f), Ui.Small, TextAnchor.MiddleCenter)
                .Set("ЛКМ — взять и положить    ПКМ — съесть, надеть или переложить    1–9 — на нижнюю полосу    Tab — закрыть");

            carriedArea = Ui.Node(whole, "Carried", Ui.Half, Vector2.zero, Vector2.one * Size);
            carried = carriedArea.gameObject.AddComponent<RawImage>();
            carried.raycastTarget = false;
            var shade = carried.gameObject.AddComponent<Shadow>();
            shade.effectColor = new Color(0f, 0f, 0f, 0.6f);
            shade.effectDistance = new Vector2(5f, -7f);
            carriedArea.gameObject.SetActive(false);

            tip = Ui.Picture(whole, "Tip", "panel", Ui.Half, Vector2.zero, new Vector2(400f, 100f), Color.white).rectTransform;
            tip.pivot = Ui.TopLeft;
            tipGroup = Ui.Group(tip);
            tipTitle = Ui.Words(tip, "Title", Ui.TopLeft, new Vector2(28f, -22f), new Vector2(344f, 34f), Ui.Large - 3, TextAnchor.UpperLeft, Ui.Gold, "Strong");
            tipKind = Ui.Words(tip, "Kind", Ui.TopLeft, new Vector2(28f, -56f), new Vector2(344f, 26f), Ui.Tiny + 1, TextAnchor.UpperLeft, Ui.Faint);
            tipText = Ui.Words(tip, "Text", Ui.TopLeft, new Vector2(28f, -84f), new Vector2(344f, 100f), Ui.Small + 1, TextAnchor.UpperLeft, Ui.Bright);
            tipUse = Ui.Words(tip, "Use", Ui.TopLeft, Vector2.zero, new Vector2(344f, 30f), Ui.Small - 1, TextAnchor.UpperLeft, Ui.Good);
            tipGroup.alpha = 0f;
            gameObject.SetActive(false);
        }

        RectTransform Panel(string name, Vector2 at, float wide) => Ui.Picture(frame, name, "panel", Ui.Half, at, new Vector2(wide, High), Color.white).rectTransform;

        static Text Headline(Transform parent, string words)
        {
            Text text = Ui.Words(parent, "Heading", Ui.Top, new Vector2(0f, -26f), new Vector2(500f, 44f), Ui.Heading - 6, TextAnchor.MiddleCenter, Ui.Gold, "Title");
            text.text = words;
            Ui.Picture(parent, "Line", "line", Ui.Top, new Vector2(0f, -70f), new Vector2(330f, 18f), Color.white);
            return text;
        }

        /// <summary>Whose picture is in the bag.</summary>
        internal PersonView Person;
        /// <summary>The picture has been clicked: the player wants to change the looks.</summary>
        public bool Mirror { get; private set; }
        RectTransform face;
        RawImage faceShown;
        Image faceLight;
        Text faceWords;
        Portrait portrait;
        RenderTexture faceShot;

        void OnDestroy()
        {
            portrait?.Dispose();
            if (faceShot) Destroy(faceShot);
        }

        void DrawFace(Vector2 point, float seconds)
        {
            bool under = Ui.Over(face, point);
            faceLight.color = new Color(1f, 1f, 1f, Ui.Near(faceLight.color.a, under ? 1f : 0f, seconds, 18f));
            faceWords.text = under ? "Изменить внешность" : "";
            if (Person == null || !Person.Dressed) return;
            portrait ??= new Portrait();
            if (!faceShot) faceShown.texture = faceShot = new RenderTexture(400, 520, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Face", antiAliasing = 4 };
            Sitting from = Sitting.Of(TraitView.Whole);
            (from.Middle, from.Span) = (1.02f, 2.6f);
            portrait.Take(Person.Body, from, faceShot, run.Looks[Trait.Backdrop]);
            faceShown.enabled = true;
        }

        void MakeHero()
        {
            heroName = Headline(left, "");
            heroName.resizeTextForBestFit = true;
            heroName.resizeTextMinSize = Ui.Small;
            heroName.resizeTextMaxSize = Ui.Heading - 6;
            heroName.rectTransform.sizeDelta = new Vector2(330f, 44f);
            face = Ui.Picture(left, "Place", "tile", Ui.Top, new Vector2(0f, -88f), new Vector2(200f, 260f), Color.white).rectTransform;
            faceShown = Ui.Node(face, "Face", Ui.Half, Vector2.zero, new Vector2(190f, 250f)).gameObject.AddComponent<RawImage>();
            faceShown.raycastTarget = false;
            faceShown.enabled = false;
            faceLight = Ui.Picture(face, "Light", "chosen", Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
            Ui.Spread(faceLight.rectTransform, 10f);
            heroGlyph = Ui.Glyph(face, "warrior", Ui.TopLeft, new Vector2(10f, -10f), 34f, Ui.Gold);
            faceWords = Ui.Words(face, "Words", Ui.Bottom, new Vector2(0f, 6f), new Vector2(190f, 26f), Ui.Tiny, TextAnchor.MiddleCenter, Ui.Bright, "Strong");
            for (int i = 0; i < gear.Length; i++) gear[i] = new Tile(left, "Gear", Ui.Top, new Vector2(136f, -88f - i * 66f), 62f);
            for (int i = 0; i < worn.Length; i++)
            {
                worn[i] = new Tile(left, "Worn", Ui.Top, new Vector2(-136f, -88f - i * 66f), 62f);
                empty[i] = Ui.Glyph(worn[i].Area, Hud.Glyph((Slot)i), Ui.Half, Vector2.zero, 38f, new Color(1f, 1f, 1f, 0.16f));
            }
            guardGlyph = Ui.Glyph(face, "mail", Ui.TopRight, new Vector2(-62f, -10f), 28f, Ui.Gold);
            guard = Ui.Words(face, "Guard", Ui.TopRight, new Vector2(-8f, -9f), new Vector2(54f, 30f), Ui.Small, TextAnchor.MiddleRight, Ui.Bright, "Strong");
            eye = Ui.Node(face, "Eye", Ui.BottomRight, new Vector2(-4f, 30f), Vector2.one * 38f);
            eyeGlyph = Ui.Glyph(eye, "eye", Ui.Half, Vector2.zero, 28f, Ui.Soft);
            var colours = new[] { Ui.Blood, Ui.Leaf, Ui.Flame };
            var glyphs = new[] { "health", "food", "oil" };
            for (int i = 0; i < bars.Length; i++)
            {
                bars[i] = new Bar(left, "Bar", Ui.Top, new Vector2(20f, -364f - i * 36f), new Vector2(268f, 26f), colours[i]);
                Ui.Glyph(bars[i].Area, glyphs[i], Ui.Left, new Vector2(-38f, 0f), 28f, colours[i]);
                barWords[i] = Ui.Words(bars[i].Area, "Words", Ui.Half, new Vector2(0f, 0.5f), new Vector2(240f, 26f), Ui.Small - 2, TextAnchor.MiddleCenter, Ui.Bright, "Strong");
            }
            Text perksHead = Ui.Words(left, "Perks", Ui.Top, new Vector2(0f, -474f), new Vector2(320f, 30f), Ui.Usual, TextAnchor.MiddleCenter, Ui.Gold, "Strong");
            perksHead.text = "Усиления и реликвии";
            noPerks = Ui.Words(left, "None", Ui.Top, new Vector2(0f, -516f), new Vector2(290f, 80f), Ui.Small, TextAnchor.UpperCenter, Ui.Faint);
            noPerks.text = "Пока нет. Усиления дают за разбитую орду, реликвии ждут на алтарях";
            for (int i = 0; i < PerkPlaces; i++)
            {
                perkAreas[i] = Ui.Picture(left, "Perk", "tile", Ui.Top, new Vector2((i % 6 - 2.5f) * 52f, -514f - i / 6 * 54f), Vector2.one * 48f, Color.white).rectTransform;
                perkGlyphs[i] = Ui.Glyph(perkAreas[i], "vigour", Ui.Half, Vector2.zero, 32f, Ui.Gold);
                perkCounts[i] = Ui.Words(perkAreas[i], "Count", Ui.BottomRight, new Vector2(-5f, 2f), new Vector2(40f, 20f), Ui.Tiny - 1, TextAnchor.LowerRight, Ui.Bright, "Strong");
            }
        }

        void MakeThings()
        {
            Headline(middle, "Сумка");
            for (int i = Bag.Quick; i < Bag.Least; i++)
            {
                int n = i - Bag.Quick;
                tiles[i] = new Tile(middle, "Place", Ui.Top, new Vector2((n % Across - (Across - 1) / 2f) * Step, -106f - n / Across * Step), Size);
            }
            slide = Ui.Picture(middle, "Slide", null, Ui.Top, Vector2.zero, new Vector2(4f, 60f), Ui.Gold);
            float below = -106f - Down * Step;
            Text words = Ui.Words(middle, "QuickHead", Ui.Top, new Vector2(0f, below - 34f), new Vector2(600f, 30f), Ui.Usual, TextAnchor.MiddleCenter, Ui.Gold, "Strong");
            words.text = "Под рукой";
            Text hint = Ui.Words(middle, "QuickHint", Ui.Top, new Vector2(0f, below - 64f), new Vector2(680f, 28f), Ui.Small - 1, TextAnchor.MiddleCenter, Ui.Soft);
            hint.text = "Эти вещи берут в руку клавишами 1–9 или колесом мыши";
            for (int i = 0; i < Bag.Quick; i++) tiles[i] = new Tile(middle, "Place", Ui.Top, new Vector2((i - (Across - 1) / 2f) * Step, below - 104f), Size, (i + 1).ToString());
            sort = Ui.Picture(middle, "Sort", "button", Ui.Top, new Vector2(0f, below - 206f), new Vector2(260f, 46f), Color.white).rectTransform;
            sortLight = Ui.Picture(sort, "On", "button_on", Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
            Ui.Spread(sortLight.rectTransform);
            Ui.Words(sort, "Name", Ui.Half, Vector2.zero, new Vector2(260f, 40f), Ui.Usual - 1, TextAnchor.MiddleCenter, Ui.Bright, "Strong").text = "Навести порядок";
        }

        void MakeTrade()
        {
            tradeName = Headline(right, "");
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i] = Ui.Picture(right, "Tab", "tile", Ui.Top, new Vector2((i - (tabs.Length - 1) / 2f) * 41.5f, -98f), Vector2.one * 41f, Color.white).rectTransform;
                tabLights[i] = Ui.Picture(tabs[i], "On", "chosen", Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
                Ui.Spread(tabLights[i].rectTransform, 9f);
                tabGlyphs[i] = Ui.Glyph(tabs[i], Trades[i].glyph, Ui.Half, Vector2.zero, 32f, Ui.Soft);
            }
            MakeWorks();
            MakeForge();
            MakeSmithy();
            MakeWorkshop();
            for (int i = 0; i < recipes.Length; i++)
            {
                var view = recipes[i] = new RecipeView();
                view.Area = Ui.Picture(right, "Recipe", "button", Ui.Top, new Vector2(0f, -172f - i * 90f), new Vector2(480f, 86f), Color.white).rectTransform;
                view.Group = Ui.Group(view.Area);
                view.On = Ui.Picture(view.Area, "On", "button_on", Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
                Ui.Spread(view.On.rectTransform);
                view.Tile = new Tile(view.Area, "Made", Ui.Left, new Vector2(8f, 0f), 70f);
                view.Name = Ui.Words(view.Area, "Name", Ui.TopLeft, new Vector2(92f, -10f), new Vector2(380f, 32f), Ui.Usual + 1, TextAnchor.MiddleLeft, Ui.Bright, "Strong");
                view.State = Ui.Words(view.Area, "State", Ui.TopLeft, new Vector2(92f, -44f), new Vector2(380f, 32f), Ui.Small, TextAnchor.MiddleLeft, Ui.Faint);
                for (int k = 0; k < 2; k++)
                {
                    view.Icons[k] = Ui.Node(view.Area, "Cost", Ui.TopLeft, new Vector2(90f + k * 130f, -43f), Vector2.one * 36f).gameObject.AddComponent<RawImage>();
                    view.Icons[k].raycastTarget = false;
                    view.Counts[k] = Ui.Words(view.Area, "Have", Ui.TopLeft, new Vector2(130f + k * 130f, -46f), new Vector2(90f, 30f), Ui.Small + 1, TextAnchor.MiddleLeft, Ui.Bright, "Strong");
                }
            }
        }

        /// <summary>Armour: what it is made of is chosen above, the pieces are below, like recipes.</summary>
        void MakeForge()
        {
            forge = Ui.Node(right, "Forge", Ui.Top, new Vector2(0f, -172f), new Vector2(500f, 200f));
            for (int i = 0; i < mails.Length; i++) mails[i] = new Tile(forge, "Mail", Ui.Top, new Vector2((i - (mails.Length - 1) / 2f) * 80f, 0f), Size);
            mailName = Ui.Words(forge, "MailName", Ui.Top, new Vector2(0f, -86f), new Vector2(480f, 32f), Ui.Usual + 2, TextAnchor.MiddleCenter, Ui.Gold, "Strong");
            mailText = Ui.Words(forge, "MailText", Ui.Top, new Vector2(0f, -120f), new Vector2(470f, 56f), Ui.Small, TextAnchor.UpperCenter, Ui.Soft);
        }

        /// <summary>Building: a stuff is chosen above, a shape below.</summary>
        void MakeWorks()
        {
            works = Ui.Node(right, "Works", Ui.Top, new Vector2(0f, -166f), new Vector2(500f, High - 180f));
            for (int i = 0; i < stuffs.Length; i++)
                stuffs[i] = new Tile(works, "Stuff", Ui.Top, new Vector2((i % StuffsAcross - (StuffsAcross - 1) / 2f) * 41f, -i / StuffsAcross * 40f), 39f);
            stuffName = Ui.Words(works, "StuffName", Ui.Top, new Vector2(0f, -157f), new Vector2(480f, 26f), Ui.Usual, TextAnchor.MiddleCenter, Ui.Gold, "Strong");
            for (int i = 0; i < shapes.Length; i++)
                shapes[i] = new Tile(works, "Shape", Ui.Top, new Vector2((i % ShapesAcross - (ShapesAcross - 1) / 2f) * 74f, -182f - i / ShapesAcross * 74f), 70f);
            shapeName = Ui.Words(works, "ShapeName", Ui.Top, new Vector2(0f, -558f), new Vector2(480f, 30f), Ui.Usual, TextAnchor.MiddleLeft, Ui.Bright, "Strong");
            shapeText = Ui.Words(works, "ShapeText", Ui.Top, new Vector2(0f, -622f), new Vector2(480f, 28f), Ui.Small - 1, TextAnchor.MiddleLeft, Ui.Faint);
            for (int k = 0; k < 2; k++)
            {
                priceIcons[k] = Ui.Node(works, "Cost", Ui.TopLeft, new Vector2(8f + k * 130f, -586f), Vector2.one * 36f).gameObject.AddComponent<RawImage>();
                priceIcons[k].raycastTarget = false;
                priceCounts[k] = Ui.Words(works, "Have", Ui.TopLeft, new Vector2(48f + k * 130f, -589f), new Vector2(90f, 30f), Ui.Small + 1, TextAnchor.MiddleLeft, Ui.Bright, "Strong");
            }
        }

        const int KindsAcross = 5, KindsMost = 20;
        RectTransform smithy;
        readonly Tile[] ores = new Tile[Arms.Ores], kinds = new Tile[KindsMost];
        readonly RawImage[] smithIcons = new RawImage[2];
        readonly Text[] smithCounts = new Text[2];
        readonly List<ArmKind> smithing = new List<ArmKind>();
        Text oreName, kindName, kindText;
        Ore ore = Ore.Iron;
        int kindShown;

        /// <summary>Tools and weapons: what they are made of above, the kinds below, and the one under the mouse at the bottom.</summary>
        void MakeSmithy()
        {
            smithy = Ui.Node(right, "Smithy", Ui.Top, new Vector2(0f, -166f), new Vector2(500f, High - 180f));
            for (int i = 0; i < ores.Length; i++) ores[i] = new Tile(smithy, "Ore", Ui.Top, new Vector2((i - (ores.Length - 1) / 2f) * 74f, 0f), 66f);
            oreName = Ui.Words(smithy, "OreName", Ui.Top, new Vector2(0f, -72f), new Vector2(490f, 30f), Ui.Small, TextAnchor.MiddleCenter, Ui.Gold, "Strong");
            for (int i = 0; i < kinds.Length; i++) kinds[i] = new Tile(smithy, "Kind", Ui.Top, new Vector2((i % KindsAcross - (KindsAcross - 1) / 2f) * 94f, -108f - i / KindsAcross * 94f), 88f);
            kindName = Ui.Words(smithy, "KindName", Ui.Top, new Vector2(0f, -490f), new Vector2(480f, 32f), Ui.Usual + 2, TextAnchor.MiddleLeft, Ui.Bright, "Strong");
            for (int k = 0; k < 2; k++)
            {
                smithIcons[k] = Ui.Node(smithy, "Cost", Ui.TopLeft, new Vector2(8f + k * 130f, -524f), Vector2.one * 36f).gameObject.AddComponent<RawImage>();
                smithIcons[k].raycastTarget = false;
                smithCounts[k] = Ui.Words(smithy, "Have", Ui.TopLeft, new Vector2(48f + k * 130f, -527f), new Vector2(90f, 30f), Ui.Small + 1, TextAnchor.MiddleLeft, Ui.Bright, "Strong");
            }
            kindText = Ui.Words(smithy, "KindText", Ui.Top, new Vector2(0f, -566f), new Vector2(480f, 100f), Ui.Small - 1, TextAnchor.UpperLeft, Ui.Soft);
        }

        RectTransform workshop;
        readonly Tile[] goods = new Tile[Works.All.Length];
        readonly RawImage[] workIcons = new RawImage[2];
        readonly Text[] workCounts = new Text[2];
        Text workName, workText;
        int workShown;
        bool Workshop => trade == Trades.Length - 6;

        /// <summary>Whole blocks of brick and metal, and the one under the mouse at the bottom.</summary>
        void MakeWorkshop()
        {
            workshop = Ui.Node(right, "Workshop", Ui.Top, new Vector2(0f, -166f), new Vector2(500f, High - 180f));
            for (int i = 0; i < goods.Length; i++) goods[i] = new Tile(workshop, "Work", Ui.Top, new Vector2((i % KindsAcross - (KindsAcross - 1) / 2f) * 94f, -i / KindsAcross * 94f), 88f);
            float below = -((goods.Length + KindsAcross - 1) / KindsAcross) * 94f - 14f;
            workName = Ui.Words(workshop, "WorkName", Ui.Top, new Vector2(0f, below), new Vector2(480f, 32f), Ui.Usual + 2, TextAnchor.MiddleLeft, Ui.Bright, "Strong");
            for (int k = 0; k < 2; k++)
            {
                workIcons[k] = Ui.Node(workshop, "Cost", Ui.TopLeft, new Vector2(8f + k * 130f, below - 36f), Vector2.one * 36f).gameObject.AddComponent<RawImage>();
                workIcons[k].raycastTarget = false;
                workCounts[k] = Ui.Words(workshop, "Have", Ui.TopLeft, new Vector2(48f + k * 130f, below - 39f), new Vector2(90f, 30f), Ui.Small + 1, TextAnchor.MiddleLeft, Ui.Bright, "Strong");
            }
            workText = Ui.Words(workshop, "WorkText", Ui.Top, new Vector2(0f, below - 82f), new Vector2(480f, 100f), Ui.Small - 1, TextAnchor.UpperLeft, Ui.Soft);
        }

        int WorkAt(Vector2 point) => Array.FindIndex(goods, t => Ui.Over(t.Area, point));
        internal Vector2 PointOfWorkshop => Centre(tabs[Trades.Length - 6]);
        internal Vector2 PointOfWork(Block work) => Centre(goods[Array.IndexOf(Works.All, work)].Area);

        void DrawWorkshop(Vector2 point, float seconds)
        {
            int under = WorkAt(point);
            if (under >= 0) workShown = under;
            for (int i = 0; i < goods.Length; i++)
            {
                Block work = Works.All[i];
                goods[i].Show((int)work, Works.Price(work).made, Pictures.Glow(work, run), !run.CanBuild(work));
                goods[i].Tick(seconds, i == under, i == workShown);
            }
            Block chosen = Works.All[workShown];
            var (title, text) = Hud.Describe(chosen, run);
            int has = run.Count(chosen);
            workName.text = title + (has > 0 ? $"  <color=#9a9488>есть {Ui.Short(has)}</color>" : "");
            workText.text = text + "\nЩелчок — сделать    Shift — сразу десять";
            var (item, count, more, moreCount, _) = Works.Price(chosen);
            for (int k = 0; k < 2; k++)
            {
                Block cost = k == 0 ? item : more;
                workIcons[k].enabled = workCounts[k].enabled = cost != Block.Air;
                if (cost == Block.Air) continue;
                Pictures.Put(workIcons[k], Pictures.Of(cost, run));
                int have = run.Count(cost), needed = k == 0 ? count : moreCount;
                workCounts[k].text = $"{Ui.Short(have)} / {needed}";
                workCounts[k].color = have >= needed ? Ui.Good : Ui.Bad;
            }
        }

        void BuildWork(Vector2 point, bool many)
        {
            int work = WorkAt(point);
            if (work < 0) return;
            bool made = false;
            for (int i = 0; i < (many ? 10 : 1) && run.Build(Works.All[work]); i++) made = true;
            sounds.Play(made ? "craft" : "deny");
        }

        /// <summary>Which group of tools and weapons is shown, or null.</summary>
        ArmGroup? Smithing => trade >= Trades.Length - 5 && trade < Trades.Length - 2 ? (ArmGroup)(trade - Trades.Length + 5) : (ArmGroup?)null;

        /// <summary>The kinds of the group that is shown.</summary>
        void Sort()
        {
            smithing.Clear();
            for (int i = 0; i < Arms.Kinds; i++)
                if (Arms.GroupOf((ArmKind)i) == Smithing) smithing.Add((ArmKind)i);
        }

        int KindAt(Vector2 point)
        {
            Sort();
            int at = Array.FindIndex(kinds, t => Ui.Over(t.Area, point));
            return at < smithing.Count ? at : -1;
        }

        void DrawSmithy(Vector2 point, float seconds)
        {
            int under = KindAt(point);
            if (under >= 0) kindShown = under;
            kindShown = Mathf.Min(kindShown, smithing.Count - 1);
            for (int i = 0; i < ores.Length; i++)
            {
                Block sample = Arms.Of(smithing[smithing[kindShown] == ArmKind.Pick && !Arms.Fits(ArmKind.Pick, (Ore)i) ? 1 : kindShown], (Ore)i);
                ores[i].Show((int)sample, 0, Pictures.Glow(sample, run));
                ores[i].Tick(seconds, Ui.Over(ores[i].Area, point), i == (int)ore);
            }
            oreName.text = Hud.Name(ore) + ". " + (Smithing == ArmGroup.Tool ? ore == Ore.Gold ? "Копает быстрее всех" : ore >= Ore.Crystal ? "Копает быстро" : ore == Ore.Stone ? "Копает не спеша" : "Копает живее каменного" : Hud.Gift(ore));
            for (int i = 0; i < kinds.Length; i++)
            {
                bool there = i < smithing.Count;
                kinds[i].Area.gameObject.SetActive(there);
                if (!there) continue;
                Block item = Arms.Of(smithing[i], ore);
                kinds[i].Show((int)item, 1, Pictures.Glow(item, run), !run.CanSmith(item));
                kinds[i].Tick(seconds, i == under, i == kindShown);
            }
            Block chosen = Arms.Of(smithing[kindShown], ore);
            bool fits = Arms.Fits(smithing[kindShown], ore);
            kindName.text = Hud.Name(smithing[kindShown], ore) + (run.Count(chosen) > 0 ? "  <color=#9a9488>есть</color>" : "");
            kindText.text = (fits ? "" : smithing[kindShown] == ArmKind.Pick ? "Такую делают во вкладке «Снаряжение»\n" : "Из камня такое не сделать\n") + Hud.Describe(chosen, run).text;
            var cost = Arms.Cost(chosen);
            for (int k = 0; k < 2; k++)
            {
                bool needed = fits && k < cost.Count;
                smithIcons[k].enabled = smithCounts[k].enabled = needed;
                if (!needed) continue;
                Pictures.Put(smithIcons[k], Pictures.Of(cost[k].item, run));
                int have = run.Have(cost[k].item);
                smithCounts[k].text = $"{Ui.Short(have)} / {cost[k].count}";
                smithCounts[k].color = have >= cost[k].count ? Ui.Good : Ui.Bad;
            }
        }

        void Smith(Vector2 point)
        {
            int chosen = Array.FindIndex(ores, t => Ui.Over(t.Area, point)), kind = KindAt(point);
            if (chosen >= 0)
            {
                ore = (Ore)chosen;
                sounds.Play("place", null, 0.35f);
            }
            else if (kind >= 0) sounds.Play(run.Smith(Arms.Of(smithing[kind], ore)) ? "craft" : "deny");
        }

        internal Vector2 PointOf(ArmGroup group) => Centre(tabs[Trades.Length - 5 + (int)group]);
        internal Vector2 PointOf(Ore of) => Centre(ores[(int)of].Area);
        internal Vector2 PointOf(ArmKind kind)
        {
            Sort();
            return Centre(kinds[smithing.IndexOf(kind)].Area);
        }

        bool Building => trade == Trades.Length - 1;
        bool Forging => trade == Trades.Length - 2;
        Block Piece(int row) => Armours.Of(mail, (Slot)row);

        /// <summary>What shows a stuff best: the whole block.</summary>
        static Block Sample(Stuff of) => Blocks.Of(Stuffs.Fits(Block.Cube, of) || Stuffs.Info(of).Whole != Block.Air ? Block.Cube : Block.Clear, of);

        internal void Show(Run shownRun, Sounds with)
        {
            scrolled = 0;
            run = shownRun;
            sounds = with;
            Mirror = false;
        }

        internal void Redraw()
        {
            foreach (Tile tile in tiles) tile.Redraw();
            foreach (Tile tile in gear) tile.Redraw();
            foreach (Tile tile in worn) tile.Redraw();
            foreach (Tile tile in mails) tile.Redraw();
            foreach (Tile tile in stuffs) tile.Redraw();
            foreach (Tile tile in shapes) tile.Redraw();
            foreach (Tile tile in ores) tile.Redraw();
            foreach (Tile tile in kinds) tile.Redraw();
            foreach (Tile tile in goods) tile.Redraw();
            foreach (RecipeView view in recipes) view.Tile.Redraw();
        }

        public void Open()
        {
            IsOpen = true;
            shown = 0f;
            gameObject.SetActive(true);
            sounds.Play("place", null, 0.5f);
            Tick(Vector2.one * -1f, 0f);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Drop();
        }

        void Drop()
        {
            carriedFrom = -1;
            dragging = false;
            carriedArea.gameObject.SetActive(false);
        }

        int PlaceAt(Vector2 point) => PlaceOf(Array.FindIndex(tiles, t => Ui.Over(t.Area, point)));

        /// <summary>The place of the bag a tile shows now. The bar below never moves.</summary>
        int PlaceOf(int tile) => tile < Bag.Quick ? tile : tile + scrolled * Across;

        static Vector2 Centre(RectTransform area)
        {
            var corners = new Vector3[4];
            area.GetWorldCorners(corners);
            return (corners[0] + corners[2]) / 2f;
        }

        /// <summary>For tests: where a place is on the screen.</summary>
        internal Vector2 PointOf(int place)
        {
            if (place >= Bag.Quick) scrolled = Mathf.Clamp(scrolled, (place - Bag.Least) / Across + (place >= Bag.Least ? 1 : 0), (place - Bag.Quick) / Across);
            return Centre(tiles[place < Bag.Quick ? place : place - scrolled * Across].Area);
        }

        internal Vector2 PointOfWorks => Centre(tabs[tabs.Length - 1]);
        internal Vector2 PointOfForge => Centre(tabs[tabs.Length - 2]);
        internal Vector2 PointOf(Mail of) => Centre(mails[(int)of].Area);
        internal Vector2 PointToMake(Slot slot) => Centre(recipes[(int)slot].Area);
        internal Vector2 PointOf(Slot slot) => Centre(worn[(int)slot].Area);
        internal Vector2 PointOfEye => Centre(eye);
        internal Vector2 PointOf(Stuff of) => Centre(stuffs[(int)of - 1].Area);
        internal Vector2 PointOfShape(Block shape)
        {
            Fit();
            return Centre(shapes[fitting.IndexOf(shape)].Area);
        }

        internal Vector2 PointOfTrade(Recipe recipe) => Centre(tabs[Array.FindIndex(Trades, t => Array.IndexOf(t.recipes, recipe) >= 0)]);
        internal Vector2 PointOf(Recipe recipe) => Centre(recipes[Array.IndexOf(Trades[trade].recipes, recipe)].Area);

        /// <summary>Reads mouse and keys while the bag is open.</summary>
        public void Use(Keyboard keys, Mouse mouse)
        {
            Vector2 point = mouse != null ? mouse.position.ReadValue() : Vector2.one * -1f;
            int over = PlaceAt(point);
            Mirror = mouse != null && carriedFrom < 0 && mouse.leftButton.wasPressedThisFrame && Ui.Over(face, point) && !Ui.Over(eye, point);
            Tuned = false;
            float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            if (wheel != 0f) scrolled -= (int)Mathf.Sign(wheel);
            scrolled = Mathf.Clamp(scrolled, 0, (run.Bag.Size - Bag.Least) / Across);
            if (mouse != null) Handle(mouse, point, over, keys.shiftKey.isPressed);
            for (int i = 0; i < Bag.Quick; i++)
            {
                if (!keys[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) continue;
                if (over >= 0 && over != i && run.Bag.At(over) != Block.Air)
                {
                    run.Bag.Swap(over, i);
                    sounds.Play("place", null, 0.5f);
                }
                else run.Bag.Chosen = i;
            }
            // What was carried may have been used up by something else meanwhile.
            if (carriedFrom >= 0 && run.Bag.At(carriedFrom) == Block.Air) Drop();
            Tick(point, Time.unscaledDeltaTime);
        }

        void Handle(Mouse mouse, Vector2 point, int over, bool shift)
        {
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (carriedFrom >= 0) PutDown(over, point);
                else if (over >= 0 && shift && Blocks.IsArmour(run.Bag.At(over))) Wear(run.Bag.At(over));
                else if (over >= 0 && shift) Move(over);
                else if (over >= 0 && run.Bag.At(over) != Block.Air)
                {
                    carriedFrom = over;
                    dragging = false;
                    takenAt = point;
                    Pictures.Put(carried, Pictures.Of(run.Bag.At(over), run));
                    carriedArea.gameObject.SetActive(true);
                    sounds.Play("place", null, 0.35f);
                }
                else Click(point, shift);
            }
            else if (carriedFrom >= 0)
            {
                if (mouse.leftButton.isPressed) dragging |= (point - takenAt).magnitude > DragFrom;
                else if (dragging) PutDown(over, point);
            }
            if (!mouse.rightButton.wasPressedThisFrame) return;
            if (carriedFrom >= 0) Drop();
            else if (over >= 0)
            {
                Block item = run.Bag.At(over);
                if (Blocks.IsArmour(item)) Wear(item);
                else if (Run.Meal(item).food <= 0f) Move(over);
                else sounds.Play(run.Eat(item) ? "place" : "deny", null, 0.7f);
            }
            else if (WornAt(point) >= 0) TakeOff((Slot)WornAt(point));
        }

        int WornAt(Vector2 point) => Array.FindIndex(worn, t => Ui.Over(t.Area, point));

        void Wear(Block piece)
        {
            sounds.Play(run.Wear(piece) ? Hud.WearSound(piece) : "deny", null, 0.8f);
        }

        void TakeOff(Slot slot)
        {
            Block piece = run.Worn(slot);
            if (run.TakeOff(slot)) sounds.Play(Hud.WearSound(piece), null, 0.6f);
        }

        void PutDown(int over, Vector2 point)
        {
            Block carriedThing = run.Bag.At(carriedFrom);
            if (over < 0 && Blocks.IsArmour(carriedThing) && (WornAt(point) >= 0 || Ui.Over(face, point))) Wear(carriedThing);
            else if (over >= 0 && over != carriedFrom)
            {
                run.Bag.Swap(carriedFrom, over);
                sounds.Play("place", null, 0.6f);
            }
            Drop();
        }

        void Move(int from)
        {
            if (run.Bag.At(from) == Block.Air) return;
            sounds.Play(run.Bag.Move(from) ? "place" : "deny", null, 0.6f);
        }

        void Click(Vector2 point, bool many)
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                if (!Ui.Over(tabs[i], point) || trade == i) continue;
                trade = i;
                tradeShown = 0f;
                sounds.Play("place", null, 0.35f);
                return;
            }
            if (Ui.Over(sort, point))
            {
                run.Bag.Sort();
                sounds.Play("place", null, 0.6f);
                return;
            }
            if (Ui.Over(eye, point))
            {
                Settings.Now.armour = !Settings.Now.armour;
                Tuned = true;
                sounds.Play("place", null, 0.4f);
                return;
            }
            if (WornAt(point) >= 0)
            {
                TakeOff((Slot)WornAt(point));
                return;
            }
            if (Building)
            {
                Work(point, many);
                return;
            }
            if (Workshop)
            {
                BuildWork(point, many);
                return;
            }
            if (Smithing != null)
            {
                Smith(point);
                return;
            }
            int chosen = Forging ? Array.FindIndex(mails, t => Ui.Over(t.Area, point)) : -1;
            if (chosen >= 0)
            {
                mail = (Mail)chosen;
                tradeShown = 0f;
                sounds.Play("place", null, 0.35f);
                return;
            }
            int made = RecipeAt(point);
            if (made < 0) return;
            bool done = Forging ? run.Forge(Piece(made)) : run.Craft(Trades[trade].recipes[made]);
            if (done) recipes[made].Flash = 1f;
            sounds.Play(done ? "craft" : "deny");
        }

        void Work(Vector2 point, bool many)
        {
            int chosen = Array.FindIndex(stuffs, t => Ui.Over(t.Area, point));
            if (chosen >= 0)
            {
                stuff = (Stuff)(chosen + 1);
                sounds.Play("place", null, 0.35f);
                return;
            }
            int shape = ShapeAt(point);
            if (shape < 0) return;
            picked = shape;
            bool made = false;
            for (int i = 0; i < (many ? 10 : 1) && run.Make(fitting[shape], stuff); i++) made = true;
            sounds.Play(made ? "craft" : "deny");
        }

        /// <summary>The shapes that can be made of the chosen stuff.</summary>
        void Fit()
        {
            fitting.Clear();
            foreach (Block shape in Stuffs.All)
                if (Stuffs.Fits(shape, stuff)) fitting.Add(shape);
        }

        int ShapeAt(Vector2 point)
        {
            Fit();
            int at = Array.FindIndex(shapes, t => Ui.Over(t.Area, point));
            return at < fitting.Count ? at : -1;
        }

        int RecipeAt(Vector2 point) => Building ? -1 : Array.FindIndex(recipes, r => Ui.Over(r.Area, point));

        /// <summary>Draws the bag, also while it closes.</summary>
        void Tick(Vector2 point, float seconds)
        {
            shown = Mathf.MoveTowards(shown, IsOpen ? 1f : 0f, seconds * 6f);
            float there = Ui.Ease(shown);
            group.alpha = there;
            if (shown <= 0f && !IsOpen)
            {
                gameObject.SetActive(false);
                return;
            }
            float fit = Mathf.Min(1f, ((RectTransform)transform).rect.width / 1760f);
            frame.localScale = Vector3.one * fit;
            left.anchoredPosition = new Vector2(-655f - 50f * (1f - there), 0f);
            right.anchoredPosition = new Vector2(588f + 50f * (1f - there), 0f);
            middle.anchoredPosition = new Vector2(-76f, -30f * (1f - there));

            int over = PlaceAt(point);
            for (int i = 0; i < tiles.Length; i++)
            {
                int place = PlaceOf(i);
                tiles[i].Show(place < run.Bag.Size ? run.Bag.At(place) : Block.Air, run, place == carriedFrom);
                tiles[i].Tick(seconds, place == over, place == run.Bag.Chosen);
            }
            int rows = (run.Bag.Size - Bag.Quick) / Across;
            slide.enabled = rows > Down;
            slide.rectTransform.sizeDelta = new Vector2(4f, Down * Step * Down / rows - 6f);
            slide.rectTransform.anchoredPosition = new Vector2(Across * Step / 2f + 6f, -106f - scrolled * Down * Step / rows);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, point, null, out Vector2 local);
            carriedArea.anchoredPosition = local;
            carriedArea.localScale = Vector3.one * fit;
            DrawHero(point, seconds);
            DrawTrade(point, seconds);
            float lit = Ui.Near(sortLight.color.a, Ui.Over(sort, point) ? 1f : 0f, seconds, 18f);
            sortLight.color = new Color(1f, 1f, 1f, lit);
            DrawTip(point, local, over, seconds, fit);
        }

        void DrawHero(Vector2 point, float seconds)
        {
            heroName.text = run.Looks.Name != "" ? run.Looks.Name : Hud.Name(run.Hero);
            DrawFace(point, seconds);
            Ui.Draw(heroGlyph, Hud.Glyph(run.Hero));
            gear[0].Show(Pictures.Of(Block.Weapon, run), 1, Pictures.Glow(Block.Weapon, run));
            gear[1].Show(Pictures.Of(Block.Pick, run), 1, Pictures.Glow(Block.Pick, run));
            gear[2].Show(Pictures.Lamp, 1, new Color(1f, 0.7f, 0.25f, 0.3f));
            gear[3].Show(Pictures.Horn, 1, new Color(1f, 0.85f, 0.5f, 0.25f));
            foreach (Tile tile in gear) tile.Tick(seconds, Ui.Over(tile.Area, point), false);
            bool dragged = carriedFrom >= 0 && Blocks.IsArmour(run.Bag.At(carriedFrom));
            for (int i = 0; i < worn.Length; i++)
            {
                Block piece = run.Worn((Slot)i);
                worn[i].Show(piece == Block.Air ? 0 : (int)piece, 1, Pictures.Glow(piece, run));
                // Where the piece in the hand belongs, and a whole suit, stand out.
                bool fits = dragged && (int)Armours.SlotOf(run.Bag.At(carriedFrom)) == i;
                worn[i].Tick(seconds, Ui.Over(worn[i].Area, point), fits || (piece != Block.Air && run.Suited(Armours.MailOf(piece))));
                empty[i].enabled = piece == Block.Air;
            }
            guard.text = run.Guard > 0 ? run.Guard + "%" : "";
            guardGlyph.enabled = run.Guard > 0;
            eyeGlyph.enabled = run.Guard > 0;
            Ui.Draw(eyeGlyph, run.Guard > 0 ? Settings.Now.armour ? "eye" : "hidden" : "");
            eyeGlyph.color = Ui.Over(eye, point) ? Ui.Bright : Ui.Soft;
            bars[0].Set(run.Health / run.HealthLimit, seconds);
            bars[1].Set(run.Food / Run.MaxFood, seconds);
            bars[2].Set(run.Oil / run.OilLimit, seconds);
            barWords[0].text = $"{Mathf.CeilToInt(run.Health)} / {run.HealthLimit:0}";
            barWords[1].text = $"{Mathf.CeilToInt(run.Food)} / {Run.MaxFood:0}";
            barWords[2].text = $"{(int)run.Oil / 60}:{(int)run.Oil % 60:00}";
            int place = 0;
            for (int i = 0; i < Perks.Count; i++)
            {
                int has = run.Has((Perk)i);
                if (has == 0) continue;
                perkAreas[place].gameObject.SetActive(true);
                Ui.Draw(perkGlyphs[place], Hud.Glyph((Perk)i));
                perkGlyphs[place].color = Ui.Gold;
                perkCounts[place].text = has > 1 ? "×" + has : "";
                place++;
            }
            for (int i = 0; i < Relics.Count; i++)
            {
                if (!run.Has((Relic)i)) continue;
                perkAreas[place].gameObject.SetActive(true);
                Ui.Draw(perkGlyphs[place], Hud.Glyph((Relic)i));
                perkGlyphs[place].color = Hud.RelicColour;
                perkCounts[place++].text = "";
            }
            noPerks.enabled = place == 0;
            for (; place < PerkPlaces; place++) perkAreas[place].gameObject.SetActive(false);
        }

        void DrawTrade(Vector2 point, float seconds)
        {
            tradeShown += seconds;
            tradeName.text = Trades[trade].name;
            for (int i = 0; i < tabs.Length; i++)
            {
                bool under = Ui.Over(tabs[i], point);
                tabLights[i].color = new Color(1f, 1f, 1f, Ui.Near(tabLights[i].color.a, i == trade ? 1f : under ? 0.4f : 0f, seconds, 18f));
                tabGlyphs[i].color = i == trade ? Ui.Gold : under ? Ui.Bright : Ui.Soft;
            }
            works.gameObject.SetActive(Building);
            if (Building) DrawWorks(point, seconds);
            smithy.gameObject.SetActive(Smithing != null);
            if (Smithing != null) DrawSmithy(point, seconds);
            workshop.gameObject.SetActive(Workshop);
            if (Workshop) DrawWorkshop(point, seconds);
            forge.gameObject.SetActive(Forging);
            if (Forging) DrawForge(point, seconds);
            for (int i = 0; i < recipes.Length; i++)
            {
                RecipeView view = recipes[i];
                bool there = i < (Forging ? Armours.Slots : Trades[trade].recipes.Length);
                view.Area.anchoredPosition = new Vector2(0f, (Forging ? -362f : -172f) - i * 90f);
                view.Area.gameObject.SetActive(there);
                if (!there) continue;
                if (Forging)
                {
                    Block piece = Piece(i);
                    bool ready = run.CanForge(piece), on = run.Worn((Slot)i) == piece;
                    view.Tile.Show((int)piece, 1, Pictures.Glow(piece, run), !ready);
                    view.Name.text = $"{Hud.Describe(piece, run).title}  <color=#edc275>+{Armours.Guard(piece)}%</color>";
                    Fill(view, i, point, seconds, ready, on ? "Надето" : run.Count(piece) > 0 ? "Есть в сумке" : "", Armours.Cost(piece));
                    continue;
                }
                Recipe recipe = Trades[trade].recipes[i];
                var (thing, made) = Run.Made(recipe);
                bool can = run.CanCraft(recipe), useful = run.Useful(recipe);
                int better = recipe == Recipe.IronPick ? 1 - run.PickTier : recipe == Recipe.CrystalPick ? 2 - run.PickTier : recipe == Recipe.IronWeapon ? 1 - run.WeaponTier : recipe == Recipe.CrystalWeapon ? 2 - run.WeaponTier : 0;
                view.Tile.Show(recipe == Recipe.LampOil ? Pictures.Lamp : Pictures.Of(thing, run, better), made, thing == Block.Air ? new Color(1f, 0.7f, 0.25f, 0.3f) : Pictures.Glow(thing, run), !can);
                view.Name.text = Hud.Describe(recipe, run).title;
                string state = useful ? "" : recipe == Recipe.Stew ? "Встань у Горна" : recipe == Recipe.LampOil ? "Лампа полна"
                    : recipe == Recipe.CrystalPick && run.PickTier == 0 ? "Сначала сделай железную" : recipe == Recipe.CrystalWeapon && run.WeaponTier == 0 ? "Сначала: " + Hud.Weapon(run, 1).ToLowerInvariant() : "Уже сделано";
                // A stew always shows what it takes, so that the player knows what to bring.
                bool costs = useful || recipe == Recipe.Stew;
                Fill(view, i, point, seconds, can, state, costs ? Run.Cost(recipe) : null);
            }
        }

        /// <summary>What all rows have in common: the price, the state and the light under the mouse.</summary>
        void Fill(RecipeView view, int row, Vector2 point, float seconds, bool can, string state, IReadOnlyList<(Block item, int count)> cost)
        {
            view.Tile.Tick(seconds, false, false);
            view.Name.color = can ? Ui.Bright : Ui.Soft;
            view.State.text = state;
            view.State.rectTransform.anchoredPosition = new Vector2(cost != null ? 330f : 92f, -44f);
            for (int k = 0; k < 2; k++)
            {
                bool needed = cost != null && k < cost.Count;
                view.Icons[k].enabled = view.Counts[k].enabled = needed;
                if (!needed) continue;
                Pictures.Put(view.Icons[k], Pictures.Of(cost[k].item, run));
                int have = run.Have(cost[k].item);
                view.Counts[k].text = $"{Ui.Short(have)} / {cost[k].count}";
                view.Counts[k].color = have >= cost[k].count ? Ui.Good : Ui.Bad;
            }
            view.Flash = Mathf.MoveTowards(view.Flash, 0f, seconds * 3f);
            view.Mark = Ui.Near(view.Mark, Ui.Over(view.Area, point) && carriedFrom < 0 ? 1f : 0f, seconds, 18f);
            view.On.color = new Color(1f, 1f, 1f, Mathf.Max(view.Flash, view.Mark * (can ? 0.8f : 0.3f)));
            view.Group.alpha = Ui.Ease((tradeShown - row * 0.03f) / 0.18f);
        }

        void DrawForge(Vector2 point, float seconds)
        {
            int all = 0;
            for (int i = 0; i < Armours.Slots; i++) all += Armours.Guard(Piece(i));
            for (int i = 0; i < mails.Length; i++)
            {
                Block shownPiece = Armours.Of((Mail)i, Slot.Chest);
                mails[i].Show((int)shownPiece, 0, Pictures.Glow(shownPiece, run));
                mails[i].Tick(seconds, Ui.Over(mails[i].Area, point), i == (int)mail);
            }
            mailName.text = $"{Hud.Name(mail)}: защита {all}%";
            mailText.text = "Весь набор вместе:\n" + Hud.Boon(mail);
        }

        void DrawWorks(Vector2 point, float seconds)
        {
            int under = ShapeAt(point);
            for (int i = 0; i < stuffs.Length; i++)
            {
                var of = (Stuff)(i + 1);
                bool there = run.Raw(Stuffs.Info(of).Raw) > 0;
                stuffs[i].Show((int)Sample(of), 0, Color.clear, !there);
                stuffs[i].Tick(seconds, Ui.Over(stuffs[i].Area, point), of == stuff);
            }
            if (under >= 0) picked = under;
            picked = Mathf.Min(picked, fitting.Count - 1);
            for (int i = 0; i < shapes.Length; i++)
            {
                bool there = i < fitting.Count;
                shapes[i].Area.gameObject.SetActive(there);
                if (!there) continue;
                Block thing = Blocks.Of(fitting[i], stuff);
                shapes[i].Show(Pictures.Of(thing, run), Stuffs.Price(fitting[i], stuff).made, Color.clear, !run.CanMake(fitting[i], stuff));
                shapes[i].Tick(seconds, i == under, i == picked);
            }
            stuffName.text = Hud.Name(stuff);
            var (item, count, more, made) = Stuffs.Price(fitting[picked], stuff);
            shapeName.text = Hud.Shape(fitting[picked]).title + (made > 1 ? $" ×{made}" : "");
            shapeText.text = "Щелчок — сделать    Shift — сразу десять";
            for (int k = 0; k < 2; k++)
            {
                Block cost = k == 0 ? item : more;
                priceIcons[k].enabled = priceCounts[k].enabled = cost != Block.Air;
                if (cost == Block.Air) continue;
                Pictures.Put(priceIcons[k], Pictures.Of(cost, run));
                int have = k == 0 ? run.Raw(cost) : run.Have(cost), needed = k == 0 ? count : 1;
                priceCounts[k].text = $"{Ui.Short(have)} / {needed}";
                priceCounts[k].color = have >= needed ? Ui.Good : Ui.Bad;
            }
        }

        /// <summary>What is under the mouse, in words.</summary>
        (string title, string kind, string text, string use) About(Vector2 point, int over)
        {
            if (carriedFrom >= 0) return default;
            if (over >= 0 && run.Bag.At(over) is Block item && item != Block.Air)
            {
                var (title, text) = Hud.Describe(item, run);
                var (food, health) = Run.Meal(item);
                if (food > 0f) text += $"\n+{food:0} еды" + (health > 0f ? $", +{health:0} здоровья" : "");
                return (title, Hud.Kind(item) + (run.Count(item) > 1 ? $", {run.Count(item)} шт." : ""), text, Hud.Use(item));
            }
            if (Building)
            {
                int of = Array.FindIndex(stuffs, t => Ui.Over(t.Area, point)), shape = ShapeAt(point);
                if (of >= 0)
                {
                    Block raw = Stuffs.Info((Stuff)(of + 1)).Raw;
                    return (Hud.Name((Stuff)(of + 1)), "Материал", $"Делается из: {Hud.Describe(raw, run).title.ToLowerInvariant()}. У тебя: {run.Raw(raw)}", "Щёлкни, чтобы выбрать");
                }
                if (shape >= 0)
                {
                    int already = run.Count(Blocks.Of(fitting[shape], stuff));
                    return (Hud.Describe(Blocks.Of(fitting[shape], stuff), run).title, already > 0 ? $"В сумке: {already}" : "", Hud.Shape(fitting[shape]).text, "");
                }
            }
            int slot = WornAt(point);
            if (slot >= 0)
            {
                Block piece = run.Worn((Slot)slot);
                if (piece == Block.Air) return (Hud.Name((Slot)slot), "Место для брони", "Броню делают из шкур, руды и камня во вкладке «Броня», а иногда находят в сундуках", "");
                var (title, text) = Hud.Describe(piece, run);
                return (title, run.Suited(Armours.MailOf(piece)) ? "Надет весь набор" : "Надето", text, "Щёлкни, чтобы снять");
            }
            if (run.Guard > 0 && Ui.Over(eye, point)) return (Settings.Now.armour ? "Броню видно" : "Броня скрыта", "", "Защищает она в любом случае", Settings.Now.armour ? "Щёлкни, чтобы скрыть" : "Щёлкни, чтобы показать");
            int made = RecipeAt(point);
            if (Forging)
            {
                int of = Array.FindIndex(mails, t => Ui.Over(t.Area, point));
                if (of >= 0) return (Hud.Name((Mail)of), "Набор из четырёх вещей", Hud.Boon((Mail)of), of == (int)mail ? "" : "Щёлкни, чтобы выбрать");
                if (made < 0 || made >= Armours.Slots) made = -1;
                else return (Hud.Describe(Piece(made), run).title, "Броня", Hud.Describe(Piece(made), run).text, run.CanForge(Piece(made)) ? "Щёлкни, чтобы сделать" : "");
            }
            if (made >= 0)
            {
                Recipe recipe = Trades[trade].recipes[made];
                var (title, text) = Hud.Describe(recipe, run);
                int count = Run.Made(recipe).made;
                return (title, count > 1 ? $"Выйдет {count} шт." : "", text, run.CanCraft(recipe) ? "Щёлкни, чтобы сделать" : "");
            }
            for (int i = 0; i < tabs.Length; i++)
                if (i != trade && Ui.Over(tabs[i], point)) return (Trades[i].name, "", "", "");
            for (int i = 0; i < gear.Length; i++)
            {
                if (!Ui.Over(gear[i].Area, point)) continue;
                if (i < 2)
                {
                    var (title, text) = Hud.Describe(i == 0 ? Block.Weapon : Block.Pick, run);
                    return (title, Hud.Kind(i == 0 ? Block.Weapon : Block.Pick), text, "");
                }
                return i == 2 ? ("Лампа", "Всегда при тебе", "Горит, пока есть масло. F — зажечь и погасить", "") : ("Рог", "Всегда при тебе", "Держи H: перенесёт к Горну, а оттуда обратно", "");
            }
            int place = 0;
            for (int i = 0; i < Perks.Count; i++)
            {
                if (run.Has((Perk)i) == 0) continue;
                if (!Ui.Over(perkAreas[place++], point)) continue;
                var (title, text) = Hud.Describe((Perk)i);
                return (title, run.Has((Perk)i) > 1 ? $"Взято: {run.Has((Perk)i)}" : "", text, "");
            }
            for (int i = 0; i < Relics.Count; i++)
            {
                if (!run.Has((Relic)i) || !Ui.Over(perkAreas[place++], point)) continue;
                var (title, text) = Hud.Describe((Relic)i);
                return (title, "Реликвия", text, "");
            }
            return default;
        }

        void DrawTip(Vector2 point, Vector2 local, int over, float seconds, float fit)
        {
            var (title, kind, text, use) = About(point, over);
            bool wanted = !string.IsNullOrEmpty(title);
            if (wanted && shownTip != title + kind + text + use)
            {
                shownTip = title + kind + text + use;
                tipTitle.text = title;
                tipKind.text = kind;
                tipText.text = text;
                tipUse.text = use;
                float y = 24f + tipTitle.preferredHeight;
                tipKind.rectTransform.anchoredPosition = new Vector2(28f, -y);
                if (kind != "") y += 26f;
                tipText.rectTransform.anchoredPosition = new Vector2(28f, -y - 4f);
                if (text != "") y += tipText.preferredHeight + 10f;
                tipUse.rectTransform.anchoredPosition = new Vector2(28f, -y - 2f);
                if (use != "") y += tipUse.preferredHeight + 6f;
                tip.sizeDelta = new Vector2(400f, y + 22f);
            }
            tipShown = Mathf.MoveTowards(tipShown, wanted ? 1f : 0f, seconds * 9f);
            tipGroup.alpha = tipShown;
            // Beside the mouse, on the side where there is room.
            Rect whole = ((RectTransform)transform).rect;
            Vector2 size = tip.sizeDelta * fit;
            tip.localScale = Vector3.one * fit;
            float x = local.x + 26f + size.x > whole.xMax ? local.x - 20f - size.x : local.x + 26f;
            if (wanted) tip.anchoredPosition = new Vector2(x, Mathf.Clamp(local.y - 12f, whole.yMin + size.y + 8f, whole.yMax - 8f));
        }

        // Closing goes on after the keys belong to the game again.
        void LateUpdate()
        {
            if (!IsOpen) Tick(Vector2.one * -1f, Time.unscaledDeltaTime);
        }
    }
}
