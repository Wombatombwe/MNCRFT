using System;
using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Glubina
{
    /// <summary>The editor of a person: a live figure in the middle, what to change on the left, how on the right.</summary>
    public sealed class Dresser : MonoBehaviour
    {
        public enum Outcome { None, Done, Left }

        const float Inside = 566f, ThumbStep = 113f, SwatchStep = 40.4f, ViewHigh = 800f;
        const int ReadyPage = 6, HangerPage = 7, PagesInAll = 8, Remembered = 60;
        static readonly Color Ink = new Color(0.13f, 0.11f, 0.1f);

        /// <summary>Something to click.</summary>
        sealed class Spot
        {
            public RectTransform Area;
            public Action Click, RightClick;
            public Func<bool> Chosen;
            public Action<float> Drag;
            public Image Light, Frame;
            public Text Words;
            public RawImage Picture;
            public string Hint;
            /// <summary>Whose name shows the hint while the mouse is here.</summary>
            public Section On;
            public bool Scrolls, Grows;
            public float Lit, Marked;
        }

        sealed class Section
        {
            public Trait Trait;
            public Text Name;
            public Func<string> Now;
        }

        /// <summary>A picture on the right that waits to be drawn.</summary>
        sealed class Thumb
        {
            public int Cell;
            public Func<Persona> Looks;
            public Sitting From;
            public Moves Moves;
            public float At;
        }

        static readonly (string name, Moves moves)[] acts =
        {
            ("как в игре", default), ("идёт", new Moves { Speed = 4f, Along = 1f }), ("бежит", new Moves { Speed = 6.2f, Along = 1f }), ("бьёт", default), ("прыгает", new Moves { InAir = true }),
            ("плывёт", new Moves { Swimming = true, Speed = 2f }), ("сидит", new Moves { Riding = true }), ("жест", default)
        };

        Sounds sounds;
        RectTransform cover, stage, view, content, list, bar;
        CanvasGroup group;
        RawImage picture;
        RenderTexture shot;
        Text heading, listNote, nameText, actText, note;
        Image nameBack;
        Portrait portrait;
        Samples samples;
        Figure figure;
        Trail trail;
        readonly Sewing sewing = new Sewing();
        readonly List<Spot> fixedSpots = new List<Spot>(), listSpots = new List<Spot>(), spots = new List<Spot>();
        readonly List<Section> sections = new List<Section>();
        readonly List<Thumb> thumbs = new List<Thumb>();
        readonly List<Persona> past = new List<Persona>(), future = new List<Persona>();
        readonly int[] topics = new int[PagesInAll];
        readonly System.Random random = new System.Random();
        Persona looks = new Persona(), drawn;
        Wardrobe wardrobe;
        Sitting from, wanted;
        TraitView seenFrom;
        Spot dragged;
        int page, act, hanger;
        float scroll, scrolled, high, turned, zoom = 1f, time, changedAt, lastPush, walked, pop, strikeAt, gestureAt, backspaceAt;
        bool turning, typing, stale, autoName;
        string pushedFor, shownList;
        Outcome outcome;

        public bool IsOpen => gameObject.activeSelf;
        public Persona Looks => looks;
        internal bool Ready => figure != null && !sewing.Busy && !samples.Busy && !stale && time > 0.5f;
        internal int Page => page;

        public void Begin(Sounds given)
        {
            sounds = given;
            cover = (RectTransform)transform;
            Ui.Spread(cover);
            group = Ui.Group(cover);
            picture = Ui.Spread(Ui.Node(cover, "Picture", Ui.Half, Vector2.zero, Vector2.zero)).gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            stage = Ui.Node(cover, "Stage", Ui.Half, Vector2.zero, new Vector2(1920f, 1080f));

            // On the left: pages and what is on them.
            Image left = Ui.Picture(stage, "Left", "panel", Ui.Left, new Vector2(24f, 0f), new Vector2(400f, 1010f), Color.white);
            heading = Ui.Words(left.transform, "Heading", Ui.Top, new Vector2(38f, -26f), new Vector2(300f, 46f), Ui.Heading - 6, TextAnchor.MiddleCenter, Ui.Gold, "Title");
            Ui.Picture(left.transform, "Line", "line", Ui.Top, new Vector2(38f, -72f), new Vector2(270f, 18f), Color.white);
            for (int i = 0; i < PagesInAll; i++)
            {
                int which = i;
                string glyph = i < ReadyPage ? PersonaWords.Pages[i].glyph : i == ReadyPage ? "masks" : "hanger";
                Spot tab = Button(left.transform, new Vector2(20f, -30f - i * 72f), new Vector2(64f, 64f), "tile", null, fixedSpots);
                Ui.Glyph(tab.Area, glyph, Ui.Half, Vector2.zero, 40f, Ui.Gold);
                tab.Chosen = () => page == which;
                tab.Click = () => Open(which, topics[which]);
                tab.Hint = i < ReadyPage ? PersonaWords.Pages[i].name : i == ReadyPage ? "Готовые образы" : "Гардероб";
            }
            list = Ui.Node(left.transform, "List", Ui.TopLeft, new Vector2(98f, -100f), new Vector2(284f, 660f));
            listNote = Ui.Words(list, "Note", Ui.TopLeft, new Vector2(4f, 0f), new Vector2(276f, 500f), Ui.Small, TextAnchor.UpperLeft, Ui.Bright);
            listNote.lineSpacing = 1.15f;
            string[] keys = { "R", "T", "Z", "X", "P" }, names = { "Случайный образ", "Случайно эту страницу", "Шаг назад", "Шаг вперёд", "" };
            Action[] does = { () => Shuffle(null), ShufflePage, Undo, Redo, NextAct };
            for (int i = 0; i < keys.Length; i++)
            {
                Spot press = Button(left.transform, new Vector2(20f, -694f - i * 58f), new Vector2(360f, 52f), "button", names[i], fixedSpots, keys[i]);
                press.Click = does[i];
                if (i == 4) actText = press.Words;
            }

            // On the right: the options.
            Image right = Ui.Picture(stage, "Right", "panel", Ui.Right, new Vector2(-24f, 0f), new Vector2(640f, 1010f), Color.white);
            view = Ui.Node(right.transform, "View", Ui.Top, new Vector2(0f, -30f), new Vector2(Inside + 14f, ViewHigh));
            view.gameObject.AddComponent<RectMask2D>();
            content = Ui.Node(view, "Content", Ui.Top, Vector2.zero, new Vector2(Inside, 0f));
            bar = Ui.Picture(right.transform, "Bar", null, Ui.TopRight, Vector2.zero, new Vector2(5f, 100f), new Color(Ui.Gold.r, Ui.Gold.g, Ui.Gold.b, 0.7f)).rectTransform;
            Spot done = Button(right.transform, new Vector2(30f, -916f), new Vector2(370f, 62f), "button", "Готово", fixedSpots, "Enter");
            done.Words.color = Ui.Gold;
            done.Click = () => outcome = Outcome.Done;
            Spot leave = Button(right.transform, new Vector2(412f, -916f), new Vector2(198f, 62f), "button", "Отмена", fixedSpots, "Esc");
            leave.Click = () => outcome = Outcome.Left;
            note = Ui.Words(right.transform, "Note", Ui.Top, new Vector2(0f, -842f), new Vector2(580f, 60f), Ui.Small - 1, TextAnchor.MiddleCenter, Ui.Soft);

            // In the middle: the name.
            nameBack = Ui.Picture(stage, "Name", "button", Ui.Bottom, new Vector2(-120f, 44f), new Vector2(470f, 58f), Color.white);
            nameText = Ui.Words(nameBack.transform, "Words", Ui.Half, new Vector2(-14f, 0f), new Vector2(380f, 44f), Ui.Large - 2, TextAnchor.MiddleCenter, Ui.Bright, "Title");
            var plate = new Spot { Area = nameBack.rectTransform, Click = () => Type(true), Hint = "Имя: щёлкни и пиши" };
            plate.Light = Ui.Picture(nameBack.transform, "Light", "button_on", Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
            plate.Light.transform.SetAsFirstSibling();
            Ui.Spread(plate.Light.rectTransform);
            Spot dice = Button(nameBack.transform, new Vector2(418f, -7f), new Vector2(44f, 44f), null, null, fixedSpots);
            Ui.Glyph(dice.Area, "dice", Ui.Half, Vector2.zero, 34f, Ui.Gold);
            dice.Click = () => Rename(PersonaWords.AnyName(random));
            dice.Hint = "Случайное имя";
            fixedSpots.Add(plate);
            new KeyLine(stage, "Help", Ui.Bottom, new Vector2(-120f, 8f), Ui.Tiny + 1, TextAnchor.MiddleCenter).Set("Мышь — повернуть    Колесо — ближе и дальше    1–8 — страницы");
            gameObject.SetActive(false);
        }

        void OnDestroy() => Release();

        /// <param name="kept">Where looks are put away for later.</param>
        public void Open(Persona start, Wardrobe kept)
        {
            wardrobe = kept;
            looks = start.Copy();
            autoName = looks.Name == "";
            if (autoName) looks.Name = PersonaWords.AnyName(random);
            past.Clear();
            future.Clear();
            gameObject.SetActive(true);
            outcome = Outcome.None;
            time = 0f;
            act = 0;
            hanger = -1;
            typing = false;
            portrait ??= new Portrait();
            samples ??= new Samples(portrait, null);
            var shader = Art.Load<Shader>("Shaders/VertexColour");
            if (figure == null)
            {
                figure = new Figure("Dressed", null, shader);
                figure.Unseen();
            }
            trail ??= new Trail(Art.Load<Shader>("Shaders/Trail"));
            Array.Clear(topics, 0, topics.Length);
            Open(0, 0);
            from = wanted;
            Changed();
            Say("");
        }

        /// <summary>Gives back all the memory of pictures.</summary>
        public void Close()
        {
            Release();
            gameObject.SetActive(false);
        }

        void Release()
        {
            Type(false);
            samples?.Dispose();
            portrait?.Dispose();
            figure?.Destroy();
            trail?.Destroy();
            if (shot) Destroy(shot);
            (samples, portrait, figure, trail, shot, drawn) = (null, null, null, null, null, null);
        }

        public void Say(string text) => said = text;

        /// <summary>For tests: where to click for something with this name.</summary>
        internal Vector2 PointOf(string name)
        {
            foreach (List<Spot> all in new[] { spots, listSpots, fixedSpots })
                foreach (Spot spot in all)
                    if (spot.Hint == name || spot.Words && spot.Words.text == name) return RectTransformUtility.WorldToScreenPoint(null, spot.Area.TransformPoint(spot.Area.rect.center));
            throw new ArgumentException("Nothing is called " + name);
        }

        Topic Topic => page < ReadyPage ? PersonaWords.Pages[page].topics[topics[page]] : null;

        // ---- Changing.

        /// <summary>Keeps the looks as they are, to come back to. A slider that is dragged counts once.</summary>
        void Remember(string what = null)
        {
            bool same = what != null && what == pushedFor && Time.unscaledTime - lastPush < 1.2f;
            (pushedFor, lastPush) = (what, Time.unscaledTime);
            if (same) return;
            past.Add(looks.Copy());
            if (past.Count > Remembered) past.RemoveAt(0);
            future.Clear();
        }

        internal void Set(Trait trait, int value, string what = null)
        {
            if (looks[trait] == value) return;
            Remember(what);
            looks[trait] = value;
            if (trait == Trait.Voice) Hear();
            Changed();
        }

        void Hear()
        {
            if (looks[Trait.Voice] != Voices.Silent) sounds.Play($"voice_{looks[Trait.Voice]}_hi");
        }

        void Become(Persona other)
        {
            string name = looks.Name;
            looks = other.Copy();
            if (looks.Name == "") looks.Name = name;
            Changed();
        }

        void Shuffle(TraitPage? only)
        {
            Remember();
            looks.Shuffle(random, only);
            if (!only.HasValue && autoName) looks.Name = PersonaWords.AnyName(random);
            sounds.Play("craft", null, 0.4f);
            Changed();
        }

        void ShufflePage()
        {
            if (page < ReadyPage) Shuffle((TraitPage)page);
            else if (page == ReadyPage) Wear(ReadyLooks.Of(random.Next(ReadyLooks.Count)));
        }

        void Wear(Persona other)
        {
            Remember();
            Become(other);
        }

        void Undo() => Step(past, future);
        void Redo() => Step(future, past);

        void Step(List<Persona> back, List<Persona> ahead)
        {
            if (back.Count == 0)
            {
                sounds.Play("deny", null, 0.4f);
                return;
            }
            ahead.Add(looks.Copy());
            looks = back[back.Count - 1].Copy();
            back.RemoveAt(back.Count - 1);
            pushedFor = null;
            Changed();
        }

        void NextAct() => Act((act + 1) % acts.Length);

        internal void Act(int which)
        {
            act = which;
            actText.text = "Показать: " + acts[act].name;
            gestureAt = 0f;
            Look();
        }

        void Changed()
        {
            changedAt = time;
            stale = true;
            pop = 1f;
            nameText.text = looks.Name;
            Persona shown = Bare(looks.Copy(), Topic?.Traits[0]);
            if (drawn == null || !drawn.SameLooks(shown))
            {
                drawn = shown;
                sewing.Order(shown);
            }
            // Colours of a hat come and go with the hat.
            if (Listed() != shownList) Build(false);
            foreach (Section section in sections) section.Name.text = section.Now();
        }

        void Rename(string name)
        {
            autoName = true;
            looks.Name = name;
            nameText.text = looks.Name;
            Type(false);
        }

        /// <summary>Takes off what would hide the thing that is being chosen.</summary>
        static Persona Bare(Persona person, Trait? choosing)
        {
            void Off(params Trait[] traits)
            {
                foreach (Trait trait in traits) person[trait] = 0;
            }
            bool closed = Array.IndexOf(new[] { 5, 19, 29, 30, 31, 32, 33, 36, 37, 38, 42 }, person[Trait.Hat]) >= 0;
            switch (choosing)
            {
                case Trait.Tattoo: Off(Trait.Shirt, Trait.Coat, Trait.Cloak, Trait.Pauldrons, Trait.Neck, Trait.Gloves); break;
                case Trait.Shirt:
                case Trait.ShirtPattern: Off(Trait.Coat, Trait.Cloak, Trait.Pauldrons, Trait.Neck); break;
                case Trait.Trousers:
                case Trait.TrousersPattern:
                case Trait.Boots:
                    if (person[Trait.Coat] >= 3 && person[Trait.Coat] != 8 && person[Trait.Coat] != 15) Off(Trait.Coat);
                    if (person[Trait.Shirt] >= 9) person[Trait.Shirt] = 1;
                    break;
                case Trait.Hair:
                case Trait.Ears: Off(Trait.Hat); break;
                case Trait.Horns:
                    if (closed) Off(Trait.Hat);
                    break;
                case Trait.FaceShape:
                case Trait.Eyes:
                case Trait.Brows:
                case Trait.Nose:
                case Trait.Mouth:
                case Trait.Cheeks:
                case Trait.Scar:
                case Trait.FacePaint:
                    Off(Trait.Glasses);
                    if (closed) Off(Trait.Hat);
                    break;
                case Trait.Beard:
                case Trait.Moustache:
                    Off(Trait.Glasses, Trait.Neck);
                    if (closed) Off(Trait.Hat);
                    break;
                case Trait.Glasses:
                    if (closed) Off(Trait.Hat);
                    break;
                case Trait.Cloak: Off(Trait.Back, Trait.Wings); break;
                case Trait.Wings: Off(Trait.Back, Trait.Cloak); break;
                case Trait.Back:
                case Trait.Tail: Off(Trait.Cloak, Trait.Wings); break;
            }
            return person;
        }

        // ---- The page.

        internal void Open(int newPage, int topic)
        {
            page = newPage;
            topics[page] = topic;
            act = 0;
            Act(0);
            turned = 0f;
            zoom = 1f;
            Clear(listSpots);
            bool plain = page >= ReadyPage;
            heading.text = plain ? page == ReadyPage ? "Образы" : "Гардероб" : PersonaWords.Pages[page].name;
            listNote.text = page == ReadyPage ? "Готовые герои. Выбери любого и переделай, как хочется.\n\nИмя останется твоим." :
                page == HangerPage ? "Щёлкни по пустой вешалке, чтобы повесить на неё свой образ. По занятой — чтобы надеть.\n\nПравая кнопка мыши освобождает вешалку.\n\nВешалки общие для всех миров." : "";
            if (!plain)
                for (int i = 0; i < PersonaWords.Pages[page].topics.Length; i++)
                {
                    int which = i;
                    Spot line = Button(list, new Vector2(0f, -i * 48f), new Vector2(284f, 44f), "button", PersonaWords.Pages[page].topics[i].Name, listSpots);
                    line.Chosen = () => topics[page] == which;
                    line.Click = () => Open(page, which);
                }
            if (page == HangerPage)
            {
                Spot copy = Button(list, new Vector2(0f, -400f), new Vector2(284f, 50f), "button", "Скопировать код", listSpots, "C");
                copy.Click = Copy;
                Spot paste = Button(list, new Vector2(0f, -456f), new Vector2(284f, 50f), "button", "Вставить код", listSpots, "V");
                paste.Click = Paste;
            }
            Look();
            Build(true);
            Changed();
        }

        /// <summary>From where the thing that is being chosen is seen best.</summary>
        void Look()
        {
            seenFrom = Topic != null ? Traits.Info(Topic.Traits[0]).View : TraitView.Whole;
            if (act > 0) seenFrom = TraitView.Whole;
            wanted = Sitting.Of(seenFrom);
            if (Topic?.Traits[0] == Trait.Hat || Topic?.Traits[0] == Trait.Above || Topic?.Traits[0] == Trait.Horns) (wanted.Middle, wanted.Span) = (1.66f, 1.95f);
            else if (seenFrom == TraitView.Head || seenFrom == TraitView.BackHead) (wanted.Middle, wanted.Span) = (1.5f, 1.6f);
            else if (seenFrom == TraitView.Chest) (wanted.Middle, wanted.Span) = (1.1f, 2.05f);
            else if (seenFrom == TraitView.Legs) (wanted.Middle, wanted.Span) = (0.4f, 1.65f);
            else wanted.Span *= 1.12f;
        }

        void Clear(List<Spot> from)
        {
            foreach (Spot spot in from) Destroy(spot.Area.gameObject);
            if (from.Contains(dragged)) dragged = null;
            from.Clear();
        }

        string Listed()
        {
            string listed = page + "/" + topics[page];
            if (Topic != null)
                foreach (Trait trait in Topic.Traits)
                    if (Traits.Matters(trait, looks)) listed += "/" + trait;
            return listed;
        }

        void Build(bool anew)
        {
            shownList = Listed();
            spots.Clear();
            sections.Clear();
            thumbs.Clear();
            dragged = null;
            samples.Drop();
            if (anew) samples.Clear();
            for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
            float y = -4f;
            if (page == ReadyPage) y = Heroes(y);
            else if (page == HangerPage) y = Hangers(y);
            else
                foreach (Trait trait in Topic.Traits)
                    if (Traits.Matters(trait, looks)) y = Options(trait, y);
            high = -y;
            content.sizeDelta = new Vector2(Inside, high);
            if (anew) scroll = scrolled = 0f;
            scroll = Mathf.Clamp(scroll, 0f, Mathf.Max(0f, high - ViewHigh));
            stale = true;
        }

        Section Head(Trait trait, float y, Func<string> now)
        {
            var section = new Section { Trait = trait, Now = now };
            Text words = Ui.Words(content, "Head", Ui.TopLeft, new Vector2(4f, y), new Vector2(300f, 34f), Ui.Usual + 1, TextAnchor.MiddleLeft, Ui.Gold, "Strong");
            words.text = PersonaWords.Name(trait);
            section.Name = Ui.Words(content, "Now", Ui.TopRight, new Vector2(-4f, y), new Vector2(330f, 34f), Ui.Small + 1, TextAnchor.MiddleRight, Ui.Bright);
            section.Name.text = now();
            sections.Add(section);
            return section;
        }

        float Options(Trait trait, float y)
        {
            TraitInfo info = Traits.Info(trait);
            if (info.Kind == TraitKind.Measure) return Slider(trait, y);
            if (info.Kind != TraitKind.Choice) return Colours(trait, info, y);
            IReadOnlyList<string> names = PersonaWords.Options(trait);
            Section section = Head(trait, y, () => names[looks[trait]]);
            y -= 40f;
            bool worded = trait == Trait.Voice || trait == Trait.EyeGlow || trait == Trait.Trail || trait == Trait.Flame || trait == Trait.Gait || trait == Trait.Stance || trait == Trait.Gesture;
            if (worded)
            {
                for (int i = 0; i < info.Limit; i++)
                {
                    int value = i;
                    Spot line = Button(content, new Vector2(i % 2 * (Inside / 2f + 2f), y - i / 2 * 52f), new Vector2(Inside / 2f - 4f, 48f), "button", names[i], spots);
                    line.Scrolls = true;
                    line.Chosen = () => looks[trait] == value;
                    line.Click = () =>
                    {
                        if (trait == Trait.Voice && looks[trait] == value) Hear();
                        gestureAt = 0f;
                        Set(trait, value);
                    };
                    if (trait == Trait.Flame || trait == Trait.Trail)
                    {
                        var (shape, colour) = trait == Trait.Trail ? Trail.Sample(i) : (null, FlameColour(i));
                        RawImage dot = Ui.Node(line.Area, "Dot", Ui.Right, new Vector2(-16f, 0f), Vector2.one * 26f).gameObject.AddComponent<RawImage>();
                        dot.texture = shape;
                        dot.color = colour;
                        dot.raycastTarget = false;
                    }
                }
                return y - (info.Limit + 1) / 2 * 52f - 14f;
            }
            for (int i = 0; i < info.Limit; i++)
            {
                int value = i;
                Spot tile = Tile(new Vector2(i % 5 * ThumbStep, y - i / 5 * ThumbStep), ThumbStep - 7f);
                tile.On = section;
                tile.Hint = names[i];
                tile.Chosen = () => looks[trait] == value;
                tile.Click = () => Set(trait, value);
                if (trait == Trait.Backdrop)
                {
                    tile.Picture.texture = portrait.Wall(i);
                    tile.Picture.uvRect = new Rect(0.22f, 0f, 0.5625f, 1f);
                    continue;
                }
                Sitting place = Sitting.Of(info.View);
                if (info.Page == TraitPage.Face) (place.Middle, place.Span) = (1.6f, 0.86f);
                if (trait == Trait.Hat || trait == Trait.Horns) (place.Middle, place.Span) = (1.76f, 1.45f);
                if (trait == Trait.Above) (place.Middle, place.Span) = (1.95f, 1.7f);
                if (trait == Trait.Pet) (place.Middle, place.Span) = (1.4f, 1.3f);
                if (trait == Trait.Boots) (place.Middle, place.Span) = (0.24f, 0.85f);
                if (trait == Trait.Tattoo) (place.Middle, place.Span) = (0.95f, 0.95f);
                if (trait == Trait.SkinKind) (place.Middle, place.Span) = (1.35f, 1.6f);
                Picture(tile, () => Bare(With(trait, value), trait), place, trait == Trait.Pet ? new Moves { Aside = 0f } : default);
            }
            return y - Mathf.Ceil(info.Limit / 5f) * ThumbStep - 14f;
        }

        Persona With(Trait trait, int value)
        {
            Persona other = looks.Copy();
            other[trait] = value;
            return other;
        }

        static Color FlameColour(int number)
        {
            Color c = PersonaWords.Flame(number, 2f) * new Color(1f, 0.74f, 0.42f);
            float most = Mathf.Max(c.r, c.g, c.b);
            return new Color(c.r / most, c.g / most, c.b / most);
        }

        void Picture(Spot tile, Func<Persona> who, Sitting place, Moves moves)
        {
            int cell = thumbs.Count;
            thumbs.Add(new Thumb { Cell = cell, Looks = who, From = place, Moves = moves, At = 1.4f });
            tile.Picture.texture = samples.Sheet;
            tile.Picture.uvRect = Samples.Area(cell);
        }

        float Slider(Trait trait, float y)
        {
            int most = 2 * Traits.Middle;
            Section section = Head(trait, y, () => looks[trait] == Traits.Middle ? "обычно" : (looks[trait] > Traits.Middle ? "+" : "−") + Mathf.Abs(looks[trait] - Traits.Middle));
            RectTransform track = Ui.Node(content, "Track", Ui.TopLeft, new Vector2(4f, y - 36f), new Vector2(Inside - 8f, 34f));
            Ui.Picture(track, "Rail", null, Ui.Half, Vector2.zero, new Vector2(Inside - 40f, 5f), new Color(0f, 0f, 0f, 0.6f));
            float Place(float share) => (share - 0.5f) * (Inside - 40f);
            for (int i = 0; i <= most; i++) Ui.Picture(track, "Notch", null, Ui.Half, new Vector2(Place((float)i / most), 0f), new Vector2(3f, i == Traits.Middle ? 20f : 11f), new Color(1f, 1f, 1f, 0.28f));
            Image knob = Ui.Picture(track, "Knob", "key", Ui.Half, Vector2.zero, new Vector2(24f, 32f), Color.white);
            var spot = new Spot { Area = track, On = section, Scrolls = true };
            spot.Drag = share => Set(trait, Mathf.RoundToInt(Mathf.Clamp01((share - 0.5f) * (Inside - 8f) / (Inside - 40f) + 0.5f) * most), trait.ToString());
            spots.Add(spot);
            section.Now = Wrap(section.Now, () => knob.rectTransform.anchoredPosition = new Vector2(Place((float)looks[trait] / most), 0f));
            section.Now();
            return y - 78f;
        }

        static Func<string> Wrap(Func<string> words, Action also) => () =>
        {
            also();
            return words();
        };

        float Colours(Trait trait, TraitInfo info, float y)
        {
            bool maybe = info.Kind == TraitKind.MaybeColour;
            Section section = Head(trait, y, () => "");
            y -= 40f;
            if (maybe)
            {
                Spot none = Button(content, new Vector2(0f, y), new Vector2(200f, 40f), "button", PersonaWords.Same(trait), spots);
                none.Scrolls = true;
                none.Chosen = () => looks[trait] == 0;
                none.Click = () => Set(trait, 0);
                y -= 46f;
            }
            int first = maybe ? 1 : 0, count = info.Limit - first;
            for (int i = 0; i < count; i++)
            {
                int value = i + first;
                var spot = new Spot { Scrolls = true, On = section, Grows = true, Chosen = () => looks[trait] == value, Click = () => Set(trait, value) };
                spot.Area = Ui.Node(content, "Swatch", Ui.TopLeft, new Vector2(i % Palette.Across * SwatchStep, y - i / Palette.Across * SwatchStep), Vector2.one * (SwatchStep - 4f));
                spot.Frame = Ui.Picture(spot.Area, "Frame", null, Ui.Half, Vector2.zero, Vector2.one * (SwatchStep + 2f), Color.clear);
                Rgb c = Palette.Of(info.Shades, i);
                Ui.Picture(spot.Area, "Edge", null, Ui.Half, Vector2.zero, Vector2.one * (SwatchStep - 4f), new Color(0f, 0f, 0f, 0.65f));
                Ui.Picture(spot.Area, "Colour", null, Ui.Half, Vector2.zero, Vector2.one * (SwatchStep - 8f), new Color(c.R, c.G, c.B));
                spots.Add(spot);
            }
            return y - Mathf.Ceil((float)count / Palette.Across) * SwatchStep - 16f;
        }

        float Heroes(float y)
        {
            const float wide = Inside / 4f;
            for (int i = 0; i < ReadyLooks.Count; i++)
            {
                int which = i;
                Spot tile = Tile(new Vector2(i % 4 * wide, y - i / 4 * (wide + 34f)), wide - 8f);
                tile.Click = () => Wear(ReadyLooks.Of(which));
                tile.Chosen = () => looks.SameLooks(ReadyLooks.Of(which));
                Under(tile, PersonaWords.Ready(i));
                Picture(tile, () => ReadyLooks.Of(which), Sitting.Of(TraitView.Whole), default);
            }
            return y - Mathf.Ceil(ReadyLooks.Count / 4f) * (wide + 34f) - 10f;
        }

        float Hangers(float y)
        {
            const float wide = Inside / 4f;
            for (int i = 0; i < Wardrobe.Hangers; i++)
            {
                int which = i;
                Spot tile = Tile(new Vector2(i % 4 * wide, y - i / 4 * (wide + 34f)), wide - 8f);
                Persona kept = wardrobe[which];
                Under(tile, kept != null ? kept.Name : "Пусто");
                if (kept != null) Picture(tile, () => wardrobe[which] ?? looks, Sitting.Of(TraitView.Whole), default);
                else
                {
                    tile.Picture.enabled = false;
                    Ui.Glyph(tile.Area, "hanger", Ui.Half, Vector2.zero, 60f, Ui.Faint);
                }
                tile.Chosen = () => wardrobe[which] != null && looks.SameLooks(wardrobe[which]);
                tile.Click = () =>
                {
                    if (wardrobe[which] is Persona there)
                    {
                        Wear(there);
                        Say($"Надето: {there.Name}");
                        return;
                    }
                    wardrobe[which] = looks.Copy();
                    Say($"«{looks.Name}» висит в гардеробе");
                    Build(false);
                };
                tile.RightClick = () =>
                {
                    if (wardrobe[which] == null) return;
                    wardrobe[which] = null;
                    Say("Вешалка свободна");
                    Build(true);
                };
            }
            return y - Mathf.Ceil(Wardrobe.Hangers / 4f) * (wide + 34f) - 10f;
        }

        void Under(Spot tile, string words)
        {
            Text name = Ui.Words(tile.Area, "Name", Ui.Bottom, new Vector2(0f, -30f), new Vector2(tile.Area.sizeDelta.x + 6f, 28f), Ui.Tiny, TextAnchor.MiddleCenter, Ui.Bright);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 12;
            name.resizeTextMaxSize = Ui.Tiny;
            name.verticalOverflow = VerticalWrapMode.Truncate;
            name.text = words;
        }

        void Copy()
        {
            GUIUtility.systemCopyBuffer = looks.Code();
            Say("Код образа скопирован: отправь его другу");
        }

        void Paste()
        {
            Persona read = Persona.FromCode(GUIUtility.systemCopyBuffer);
            if (read == null)
            {
                sounds.Play("deny", null, 0.5f);
                Say("В буфере обмена нет кода образа");
                return;
            }
            Wear(read);
            Say("Образ из кода надет");
        }

        // ---- Parts.

        Spot Button(Transform parent, Vector2 at, Vector2 size, string back, string words, List<Spot> into, string key = null)
        {
            var spot = new Spot { Area = Ui.Node(parent, "Button", Ui.TopLeft, at, size) };
            if (back != null) Ui.Spread(Ui.Picture(spot.Area, "Back", back, Ui.Half, Vector2.zero, Vector2.zero, Color.white).rectTransform);
            spot.Light = Ui.Picture(spot.Area, "Light", back == "tile" ? "rise" : "button_on", Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
            Ui.Spread(spot.Light.rectTransform, back == "tile" ? -5f : 0f);
            if (back == "tile")
            {
                spot.Frame = Ui.Picture(spot.Area, "Frame", "chosen", Ui.Half, Vector2.zero, Vector2.zero, Color.clear);
                Ui.Spread(spot.Frame.rectTransform, 10f);
            }
            if (words != null)
            {
                spot.Words = Ui.Words(spot.Area, "Words", Ui.Left, new Vector2(18f, 0f), new Vector2(size.x - (key != null ? 90f : 30f), size.y), Ui.Small + 1, TextAnchor.MiddleLeft, Ui.Bright, "Strong");
                spot.Words.text = words;
            }
            if (key != null)
            {
                Image cap = Ui.Picture(spot.Area, "Key", "key", Ui.Right, new Vector2(-14f, 0f), Vector2.one * 32f, Color.white);
                Text name = Ui.Words(cap.transform, "Name", Ui.Half, new Vector2(0f, 2f), new Vector2(120f, 32f), Ui.Tiny, TextAnchor.MiddleCenter, Ink, "Strong");
                Destroy(name.GetComponent<Shadow>());
                name.text = key;
                cap.rectTransform.sizeDelta = new Vector2(Mathf.Max(32f, name.preferredWidth + 18f), 32f);
            }
            into.Add(spot);
            return spot;
        }

        Spot Tile(Vector2 at, float size)
        {
            Spot spot = Button(content, at, Vector2.one * size, "tile", null, spots);
            spot.Scrolls = true;
            spot.Picture = Ui.Node(spot.Area, "Picture", Ui.Half, Vector2.zero, Vector2.one * (size - 8f)).gameObject.AddComponent<RawImage>();
            spot.Picture.raycastTarget = false;
            spot.Frame.transform.SetAsLastSibling();
            return spot;
        }

        // ---- Input.

        void Type(bool on)
        {
            if (typing == on) return;
            typing = on;
            if (Keyboard.current != null)
            {
                Keyboard.current.onTextInput -= Letter;
                if (on) Keyboard.current.onTextInput += Letter;
            }
            if (on)
            {
                if (autoName) looks.Name = "";
                autoName = false;
            }
            else if (looks.Name.Trim() == "") looks.Name = PersonaWords.AnyName(random);
            if (nameText) nameText.text = looks.Name;
        }

        void Letter(char letter)
        {
            if (!char.IsControl(letter)) looks.Name += letter;
        }

        public Outcome Use(Keyboard keys, Mouse mouse)
        {
            outcome = Outcome.None;
            if (typing)
            {
                if (keys.backspaceKey.wasPressedThisFrame || keys.backspaceKey.isPressed && Time.unscaledTime > backspaceAt)
                {
                    backspaceAt = Time.unscaledTime + (keys.backspaceKey.wasPressedThisFrame ? 0.4f : 0.06f);
                    if (looks.Name.Length > 0) looks.Name = looks.Name.Substring(0, looks.Name.Length - 1);
                }
                nameText.text = looks.Name + (Time.unscaledTime % 1f < 0.5f ? "|" : " ");
                if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame) Type(false);
            }
            else Shortcuts(keys);
            if (mouse != null) Point(mouse);
            return outcome;
        }

        void Shortcuts(Keyboard keys)
        {
            if (keys.enterKey.wasPressedThisFrame) outcome = Outcome.Done;
            if (keys.escapeKey.wasPressedThisFrame) outcome = Outcome.Left;
            if (keys.rKey.wasPressedThisFrame) Shuffle(null);
            if (keys.tKey.wasPressedThisFrame) ShufflePage();
            if (keys.zKey.wasPressedThisFrame) Undo();
            if (keys.xKey.wasPressedThisFrame) Redo();
            if (keys.pKey.wasPressedThisFrame) NextAct();
            if (page == HangerPage && keys.cKey.wasPressedThisFrame) Copy();
            if (page == HangerPage && keys.vKey.wasPressedThisFrame) Paste();
            for (int i = 0; i < PagesInAll; i++)
                if (keys[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) Open(i, topics[i]);
            if (page >= ReadyPage) return;
            int count = PersonaWords.Pages[page].topics.Length, by = (keys.downArrowKey.wasPressedThisFrame ? 1 : 0) - (keys.upArrowKey.wasPressedThisFrame ? 1 : 0);
            if (by != 0) Open(page, (topics[page] + by + count) % count);
            by = (keys.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (keys.leftArrowKey.wasPressedThisFrame ? 1 : 0);
            if (by == 0) return;
            Trait trait = Topic.Traits[0];
            int limit = Traits.Info(trait).Limit;
            Set(trait, (looks[trait] + by + limit) % limit);
        }

        void Point(Mouse mouse)
        {
            Vector2 point = mouse.position.ReadValue(), moved = mouse.delta.ReadValue();
            bool inView = Ui.Over(view, point);
            Spot under = null;
            foreach (List<Spot> all in new[] { fixedSpots, listSpots, spots })
                foreach (Spot spot in all)
                {
                    bool over = under == null && (!spot.Scrolls || inView) && Ui.Over(spot.Area, point);
                    if (over) under = spot;
                }
            float seconds = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            foreach (List<Spot> all in new[] { fixedSpots, listSpots, spots })
                foreach (Spot spot in all) Tick(spot, spot == under, seconds);
            foreach (Section section in sections)
                if (section.Trait == under?.On?.Trait && under.Hint != null) section.Name.text = under.Hint;
                else section.Name.text = section.Now();
            if (under?.Hint != null && under.On == null) hinted = under.Hint;
            else hinted = null;

            bool overPanel = false;
            foreach (RectTransform side in new[] { (RectTransform)view.parent, (RectTransform)list.parent, nameBack.rectTransform }) overPanel |= Ui.Over(side, point);
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f)
            {
                if (Ui.Over((RectTransform)view.parent, point)) scroll = Mathf.Clamp(scroll - Mathf.Sign(wheel) * 130f, 0f, Mathf.Max(0f, high - ViewHigh));
                else if (!overPanel) zoom = Mathf.Clamp(zoom * (wheel > 0f ? 0.88f : 1.13f), 0.45f, 1.5f);
            }
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (typing && under?.Area != nameBack.rectTransform) Type(false);
                if (under?.Drag != null) dragged = under;
                else if (under?.Click != null)
                {
                    sounds.Play("place", null, 0.35f);
                    under.Click();
                }
                else if (!overPanel) turning = true;
            }
            if (mouse.rightButton.wasPressedThisFrame) under?.RightClick?.Invoke();
            if (!mouse.leftButton.isPressed)
            {
                turning = false;
                dragged = null;
            }
            if (turning) turned -= moved.x * 0.45f;
            if (dragged != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(dragged.Area, point, null, out Vector2 local))
                dragged.Drag(Mathf.InverseLerp(dragged.Area.rect.xMin, dragged.Area.rect.xMax, local.x));
            // The head follows the mouse.
            gaze = new Vector2(Mathf.Clamp((point.x / Screen.width - 0.43f) * 90f, -40f, 40f), Mathf.Clamp((0.66f - point.y / Screen.height) * 60f, -24f, 24f));
        }

        Vector2 gaze;
        string hinted, said;

        static void Tick(Spot spot, bool under, float seconds)
        {
            if (!spot.Area) return;
            bool chosen = spot.Chosen != null && spot.Chosen();
            spot.Lit = Ui.Near(spot.Lit, under ? 1f : 0f, seconds, 20f);
            spot.Marked = Ui.Near(spot.Marked, chosen ? 1f : 0f, seconds, 20f);
            if (spot.Light)
                spot.Light.color = spot.Frame ? new Color(1f, 0.72f, 0.32f, 0.16f * spot.Lit + 0.4f * spot.Marked) : new Color(1f, 1f, 1f, Mathf.Max(spot.Lit * 0.6f, spot.Marked));
            if (spot.Frame) spot.Frame.color = spot.Grows ? new Color(1f, 0.93f, 0.75f, Mathf.Max(spot.Lit * 0.5f, spot.Marked)) : new Color(1f, 1f, 1f, Mathf.Max(spot.Lit * 0.35f, spot.Marked));
            if (spot.Grows)
            {
                spot.Area.localScale = Vector3.one * (1f + 0.12f * spot.Marked);
                if (under || chosen) spot.Area.SetAsLastSibling();
            }
            if (spot.Picture) spot.Picture.rectTransform.localScale = Vector3.one * (1f + 0.07f * spot.Lit);
        }

        // ---- The picture.

        void Update()
        {
            float seconds = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            time += seconds;
            group.alpha = Ui.Ease(time / 0.2f);
            float room = cover.rect.width;
            stage.localScale = Vector3.one * Mathf.Min(1f, room / 1780f);
            scrolled = Ui.Near(scrolled, scroll, seconds, 18f);
            content.anchoredPosition = new Vector2(0f, scrolled);
            bar.gameObject.SetActive(high > ViewHigh);
            if (high > ViewHigh)
            {
                bar.sizeDelta = new Vector2(5f, ViewHigh * ViewHigh / high);
                bar.anchoredPosition = new Vector2(-22f, -30f - scrolled / high * ViewHigh);
            }
            note.text = hinted ?? said;

            if (sewing.Ready(out Persona worn, out Suit suit)) figure.Wear(worn, suit);
            // Small pictures come when nothing has changed for a moment.
            if (stale && time - changedAt > 0.12f)
            {
                stale = false;
                foreach (Thumb thumb in thumbs) samples.Want(thumb.Cell, thumb.Looks(), thumb.From, thumb.Moves, thumb.At);
            }
            samples.Tick();
            Move(seconds);
            Shoot(seconds);
        }

        void Move(float seconds)
        {
            Moves moves = acts[act].moves;
            Trait first = Topic?.Traits[0] ?? Trait.Skin;
            if (act == 0 && (first == Trait.Gait || first == Trait.Trail)) moves = acts[1].moves;
            if (act == 3)
            {
                strikeAt = (strikeAt + seconds) % 1.1f;
                moves.Strike = Mathf.Clamp01(1f - strikeAt / 0.42f);
            }
            if (act == 7 || act == 0 && first == Trait.Gesture)
            {
                gestureAt = (gestureAt + seconds) % (Figure.GestureSeconds + 0.6f);
                moves.Gesturing = Mathf.Max(0f, Figure.GestureSeconds - gestureAt);
                moves.Gesture = looks[Trait.Gesture];
            }
            bool facing = Mathf.Abs(Mathf.DeltaAngle(from.Yaw + turned, 0f)) < 80f && act == 0;
            if (facing) (moves.Aside, moves.Down) = (Mathf.Clamp(-gaze.x - Mathf.DeltaAngle(0f, from.Yaw + turned) * 0.3f, -45f, 45f), gaze.y);
            figure.Pose(moves, seconds);
            walked = Mathf.Clamp01(moves.Speed / 2f);
            Vector3 way = Quaternion.Euler(0f, 180f + from.Yaw + turned, 0f) * Vector3.forward;
            trail.Tick(looks[Trait.Trail], Vector3.zero, way, walked, 0.9f, seconds);
            if (walked > 0f) trail.Drift(-way * moves.Speed * 0.35f * seconds);
        }

        void Shoot(float seconds)
        {
            pop = Mathf.MoveTowards(pop, 0f, seconds * 4f);
            from.Middle = Ui.Near(from.Middle, wanted.Middle, seconds, 7f);
            from.Span = Ui.Near(from.Span, wanted.Span * zoom, seconds, 7f);
            from.Yaw += Mathf.DeltaAngle(from.Yaw, wanted.Yaw) * (1f - Mathf.Exp(-seconds * 6f));
            from.Pitch = Ui.Near(from.Pitch, wanted.Pitch, seconds, 7f);
            from.Aside = -0.115f * stage.localScale.x * 1080f / Mathf.Max(1f, cover.rect.height);
            int high = Mathf.Clamp(Screen.height, 360, 1440), wide = Mathf.Max(1, high * Screen.width / Mathf.Max(1, Screen.height));
            if (!shot || shot.width != wide || shot.height != high)
            {
                if (shot) Destroy(shot);
                shot = new RenderTexture(wide, high, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Dresser", antiAliasing = 4 };
                picture.texture = shot;
            }
            Sitting now = from;
            now.Yaw += turned;
            now.Span *= 1f - 0.02f * Mathf.Sin(pop * Mathf.PI);
            portrait.Take(figure, now, shot, looks[Trait.Backdrop], trail);
        }
    }
}
