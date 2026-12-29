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
        const int Across = 9, Down = (Bag.Size - Bag.Quick) / Across, MostRecipes = 7, PerkPlaces = Perks.Count + Relics.Count;
        const float High = 840f;

        static readonly (string glyph, string name, Recipe[] recipes)[] Trades =
        {
            ("tools", "Снаряжение", new[] { Recipe.IronPick, Recipe.CrystalPick, Recipe.IronWeapon, Recipe.CrystalWeapon }),
            ("home", "Свет и еда", new[] { Recipe.Torches, Recipe.LampOil, Recipe.Stew }),
            ("build", "Постройки", new[] { Recipe.Supports, Recipe.Planks, Recipe.Door, Recipe.Hatches, Recipe.Bricks, Recipe.Shingles, Recipe.Lamps }),
            ("traps", "Ловушки", new[] { Recipe.Spikes, Recipe.Kegs, Recipe.Turret }),
            ("machines", "Механизмы", new[] { Recipe.Lever, Recipe.Plates, Recipe.Cord, Recipe.Rails, Recipe.Cart, Recipe.Pump })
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
        readonly Tile[] tiles = new Tile[Bag.Size];
        readonly RecipeView[] recipes = new RecipeView[MostRecipes];
        readonly RectTransform[] tabs = new RectTransform[Trades.Length];
        readonly Image[] tabLights = new Image[Trades.Length];
        readonly RawImage[] tabGlyphs = new RawImage[Trades.Length];
        readonly RectTransform[] perkAreas = new RectTransform[PerkPlaces];
        readonly RawImage[] perkGlyphs = new RawImage[PerkPlaces];
        readonly Text[] perkCounts = new Text[PerkPlaces];
        readonly Tile[] gear = new Tile[4];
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
        Texture sheet;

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
                .Set("ЛКМ — взять и положить    ПКМ — съесть или переложить    1–9 — на нижнюю полосу    Tab — закрыть");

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

        void MakeHero()
        {
            heroName = Headline(left, "");
            Ui.Picture(left, "Place", "lozenge", Ui.Top, new Vector2(0f, -92f), Vector2.one * 150f, Color.white);
            heroGlyph = Ui.Glyph(left, "warrior", Ui.Top, new Vector2(0f, -133f), 68f, Ui.Gold);
            for (int i = 0; i < gear.Length; i++) gear[i] = new Tile(left, "Gear", Ui.Top, new Vector2((i - 1.5f) * 80f, -252f), Size);
            var colours = new[] { Ui.Blood, Ui.Leaf, Ui.Flame };
            var glyphs = new[] { "health", "food", "oil" };
            for (int i = 0; i < bars.Length; i++)
            {
                bars[i] = new Bar(left, "Bar", Ui.Top, new Vector2(20f, -350f - i * 38f), new Vector2(268f, 26f), colours[i]);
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
            for (int i = Bag.Quick; i < Bag.Size; i++)
            {
                int n = i - Bag.Quick;
                tiles[i] = new Tile(middle, "Place", Ui.Top, new Vector2((n % Across - (Across - 1) / 2f) * Step, -106f - n / Across * Step), Size);
            }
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
                tabs[i] = Ui.Picture(right, "Tab", "tile", Ui.Top, new Vector2((i - (tabs.Length - 1) / 2f) * 74f, -94f), Vector2.one * 66f, Color.white).rectTransform;
                tabLights[i] = Ui.Picture(tabs[i], "On", "chosen", Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
                Ui.Spread(tabLights[i].rectTransform, 12f);
                tabGlyphs[i] = Ui.Glyph(tabs[i], Trades[i].glyph, Ui.Half, Vector2.zero, 42f, Ui.Soft);
            }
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

        internal void Show(Run shownRun, Sounds with)
        {
            run = shownRun;
            sounds = with;
        }

        internal void Redraw(Texture picture)
        {
            sheet = picture;
            foreach (Tile tile in tiles) tile.Redraw(picture);
            foreach (Tile tile in gear) tile.Redraw(picture);
            carried.texture = picture;
            foreach (RecipeView view in recipes)
            {
                view.Tile.Redraw(picture);
                foreach (RawImage icon in view.Icons) icon.texture = picture;
            }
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

        int PlaceAt(Vector2 point) => Array.FindIndex(tiles, t => Ui.Over(t.Area, point));

        static Vector2 Centre(RectTransform area)
        {
            var corners = new Vector3[4];
            area.GetWorldCorners(corners);
            return (corners[0] + corners[2]) / 2f;
        }

        /// <summary>For tests: where a place is on the screen.</summary>
        internal Vector2 PointOf(int place) => Centre(tiles[place].Area);
        internal Vector2 PointOfTrade(Recipe recipe) => Centre(tabs[Array.FindIndex(Trades, t => Array.IndexOf(t.recipes, recipe) >= 0)]);
        internal Vector2 PointOf(Recipe recipe) => Centre(recipes[Array.IndexOf(Trades[trade].recipes, recipe)].Area);

        /// <summary>Reads mouse and keys while the bag is open.</summary>
        public void Use(Keyboard keys, Mouse mouse)
        {
            Vector2 point = mouse != null ? mouse.position.ReadValue() : Vector2.one * -1f;
            int over = PlaceAt(point);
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
                if (carriedFrom >= 0) PutDown(over);
                else if (over >= 0 && shift) Move(over);
                else if (over >= 0 && run.Bag.At(over) != Block.Air)
                {
                    carriedFrom = over;
                    dragging = false;
                    takenAt = point;
                    carried.uvRect = Pictures.Area(Pictures.Of(run.Bag.At(over), run));
                    carriedArea.gameObject.SetActive(true);
                    sounds.Play("place", null, 0.35f);
                }
                else Click(point);
            }
            else if (carriedFrom >= 0)
            {
                if (mouse.leftButton.isPressed) dragging |= (point - takenAt).magnitude > DragFrom;
                else if (dragging) PutDown(over);
            }
            if (!mouse.rightButton.wasPressedThisFrame) return;
            if (carriedFrom >= 0) Drop();
            else if (over >= 0)
            {
                Block item = run.Bag.At(over);
                if (Run.Meal(item).food <= 0f) Move(over);
                else sounds.Play(run.Eat(item) ? "place" : "deny", null, 0.7f);
            }
        }

        void PutDown(int over)
        {
            if (over >= 0 && over != carriedFrom)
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

        void Click(Vector2 point)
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
            int made = RecipeAt(point);
            if (made < 0) return;
            bool done = run.Craft(Trades[trade].recipes[made]);
            if (done) recipes[made].Flash = 1f;
            sounds.Play(done ? "craft" : "deny");
        }

        int RecipeAt(Vector2 point) => Array.FindIndex(recipes, r => Ui.Over(r.Area, point));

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
                tiles[i].Show(run.Bag.At(i), run, i == carriedFrom);
                tiles[i].Tick(seconds, i == over, i == run.Bag.Chosen);
            }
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
            heroName.text = Hud.Name(run.Hero);
            Ui.Draw(heroGlyph, Hud.Glyph(run.Hero));
            gear[0].Show(Pictures.Of(Block.Weapon, run), 1, Pictures.Glow(Block.Weapon, run));
            gear[1].Show(Pictures.Of(Block.Pick, run), 1, Pictures.Glow(Block.Pick, run));
            gear[2].Show(Pictures.Lamp, 1, new Color(1f, 0.7f, 0.25f, 0.3f));
            gear[3].Show(Pictures.Horn, 1, new Color(1f, 0.85f, 0.5f, 0.25f));
            foreach (Tile tile in gear) tile.Tick(seconds, Ui.Over(tile.Area, point), false);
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
            for (int i = 0; i < recipes.Length; i++)
            {
                RecipeView view = recipes[i];
                bool there = i < Trades[trade].recipes.Length;
                view.Area.gameObject.SetActive(there);
                if (!there) continue;
                Recipe recipe = Trades[trade].recipes[i];
                var (thing, made) = Run.Made(recipe);
                bool can = run.CanCraft(recipe), useful = run.Useful(recipe);
                int better = recipe == Recipe.IronPick ? 1 - run.PickTier : recipe == Recipe.CrystalPick ? 2 - run.PickTier : recipe == Recipe.IronWeapon ? 1 - run.WeaponTier : recipe == Recipe.CrystalWeapon ? 2 - run.WeaponTier : 0;
                view.Tile.Show(recipe == Recipe.LampOil ? Pictures.Lamp : Pictures.Of(thing, run, better), made, thing == Block.Air ? new Color(1f, 0.7f, 0.25f, 0.3f) : Pictures.Glow(thing, run), !can);
                view.Tile.Tick(seconds, false, false);
                view.Name.text = Hud.Describe(recipe, run).title;
                view.Name.color = can ? Ui.Bright : Ui.Soft;
                string state = useful ? "" : recipe == Recipe.Stew ? "Встань у Горна" : recipe == Recipe.LampOil ? "Лампа полна"
                    : recipe == Recipe.CrystalPick && run.PickTier == 0 ? "Сначала сделай железную" : recipe == Recipe.CrystalWeapon && run.WeaponTier == 0 ? "Сначала: " + Hud.Weapon(run, 1).ToLowerInvariant() : "Уже сделано";
                // A stew always shows what it takes, so that the player knows what to bring.
                bool costs = useful || recipe == Recipe.Stew;
                view.State.text = state;
                view.State.rectTransform.anchoredPosition = new Vector2(costs ? 330f : 92f, -44f);
                IReadOnlyList<(Block item, int count)> cost = Run.Cost(recipe);
                for (int k = 0; k < 2; k++)
                {
                    bool needed = costs && k < cost.Count;
                    view.Icons[k].enabled = view.Counts[k].enabled = needed;
                    if (!needed) continue;
                    view.Icons[k].uvRect = Pictures.Area(Pictures.Of(cost[k].item, run));
                    int have = run.Count(cost[k].item);
                    view.Counts[k].text = $"{Ui.Short(have)} / {cost[k].count}";
                    view.Counts[k].color = have >= cost[k].count ? Ui.Good : Ui.Bad;
                }
                view.Flash = Mathf.MoveTowards(view.Flash, 0f, seconds * 3f);
                view.Mark = Ui.Near(view.Mark, Ui.Over(view.Area, point) && carriedFrom < 0 ? 1f : 0f, seconds, 18f);
                view.On.color = new Color(1f, 1f, 1f, Mathf.Max(view.Flash, view.Mark * (can ? 0.8f : 0.3f)));
                view.Group.alpha = Ui.Ease((tradeShown - i * 0.03f) / 0.18f);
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
            int made = RecipeAt(point);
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
