using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>What everything is called and how it is explained.</summary>
    public sealed partial class Hud
    {
        /// <summary>A number of shards in words: 1 осколок, 2 осколка, 5 осколков.</summary>
        public static string Shards(int count)
        {
            int last = count % 10, teen = count % 100;
            return count + (teen > 10 && teen < 15 ? " осколков" : last == 1 ? " осколок" : last > 1 && last < 5 ? " осколка" : " осколков");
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
                default: return second ? "боевой молот" : "меч";
            }
        }

        /// <summary>The two weapons of a class, for the choice at the start.</summary>
        public static (string title, string text)[] Weapons(Hero hero)
        {
            switch (hero)
            {
                case Hero.Archer: return new[] { ("Лук", "Стреляет часто, стрела летит по дуге"), Describe(Unlock.Crossbow) };
                case Hero.Mage: return new[] { ("Посох", "Заряды бьют всех рядом с целью"), Describe(Unlock.Wand) };
                default: return new[] { ("Меч", "Быстрые удары по всем впереди"), Describe(Unlock.Hammer) };
            }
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

        public static string Name(RuinKind kind) => kind switch
        {
            RuinKind.Cottage => "Брошенный дом",
            RuinKind.Mill => "Старая мельница",
            RuinKind.Tower => "Сторожевая башня",
            RuinKind.Stones => "Каменный круг",
            RuinKind.Cabin => "Лесная изба",
            RuinKind.Pagoda => "Пагода лепестков",
            RuinKind.Temple => "Храм на вершине",
            RuinKind.Pyramid => "Пирамида",
            RuinKind.CliffTown => "Город в скале",
            RuinKind.WitchHut => "Дом болотной ведьмы",
            RuinKind.RootShrine => "Святилище корней",
            RuinKind.Pier => "Забытая пристань",
            RuinKind.MushroomHouses => "Грибная деревня",
            RuinKind.MossTemple => "Мшистый храм",
            RuinKind.Observatory => "Кристальная обсерватория",
            RuinKind.FrozenHall => "Ледяной чертог",
            RuinKind.Forge => "Великая кузница",
            _ => "Сгоревшая застава"
        };

        public static (string title, string text) Describe(Relic relic) => relic switch
        {
            Relic.Petal => ("Лепесток ветра", "Падение больше не ранит"),
            Relic.StoneHeart => ("Каменное сердце", "Весь урон меньше на 20%"),
            Relic.Scarab => ("Скарабей", "Компас чует постройки, где ты ещё не был"),
            Relic.Cauldron => ("Котёл ведьмы", "Яд и споры не вредят"),
            Relic.OldRoot => ("Древний корень", "Еда расходуется вдвое медленнее"),
            Relic.GeodeEye => ("Око жеоды", "Масла в лампе хватает вдвое дольше"),
            Relic.ColdFlame => ("Холодное пламя", "Холод и огонь не вредят"),
            _ => ("Клеймо кузнеца", "Оружие бьёт на 25% больнее")
        };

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
        public static string Name(Job job) => job == Job.Miner ? "Рудокоп" : job == Job.Cook ? "Повар" : job == Job.Lamplighter ? "Фонарщик" : job == Job.Farmer ? "Фермер" : "Страж";

        public static string About(Job job)
        {
            switch (job)
            {
                case Job.Miner: return "Роет свою шахту и носит руду, корни и камень.\nБерёт то, что под силу твоей кирке";
                case Job.Cook: return "Собирает ягоды и грибы, варит похлёбку для всех: одна из трёх";
                case Job.Lamplighter: return "Ставит факелы в твоих ходах, чтобы не зарастали.\nНужны корни и уголь из кладовой";
                case Job.Farmer: return $"Сеет, поливает и собирает урожай на твоих грядках, не дальше {Siege.FarmReach} блоков от Горна.\nНужны семена из кладовой и вода рядом";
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
                case Lack.Water: return "«Земля сухая, а воды поблизости нет. Где бы зачерпнуть?»";
                case Lack.Seeds: return "«Грядки пустые, а сеять нечего. Оставь в кладовой семян, что растут сейчас»";
                case Lack.Fields: return $"«Грядок рядом нет. Вспаши землю мотыгой не дальше {Siege.FarmReach} блоков от Горна»";
                case Lack.Work: return helper.Job == Job.Farmer ? "«Всё посеяно и полито, ждём урожая»" : helper.Job == Job.Cook ? "«Похлёбки полный котёл!»" : "«Во всех ходах, куда дошёл, светло»";
                default: return helper.Job == Job.Guard ? "«Пока я здесь, дом цел»" : "«Работа идёт»";
            }
        }

        public static readonly Color RelicColour = new Color(0.45f, 0.95f, 1f);

        static Color Colour(SiteKind kind) =>
            kind == SiteKind.Trader ? new Color(0.55f, 0.9f, 0.5f) : kind == SiteKind.Gnome ? new Color(0.5f, 0.8f, 1f) : kind == SiteKind.Pack ? Color.white : kind == SiteKind.Altar ? RelicColour : new Color(0.8f, 0.5f, 1f);

        public static string Name(SiteKind kind) => kind == SiteKind.Trader ? "Торговец" : kind == SiteKind.Gnome ? "Заваленный гном" : kind == SiteKind.Pack ? "Твои вещи" : kind == SiteKind.Altar ? "Алтарь" : "Проклятый сундук";

        public static string Name(Block ore, int count)
        {
            if (Crops.FruitOf(ore) != CropKind.None) return $"{Name(Crops.FruitOf(ore)).ToLowerInvariant()}: {count}";
            if (Crops.Sown(ore) != CropKind.None) return $"{CropNames[(int)Crops.Sown(ore)].seeds.ToLowerInvariant()}: {count}";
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
                case Block.Meat: return $"{count} мяса";
                case Block.Hide: return $"{count} {Plural(count, "шкура", "шкуры", "шкур")}";
                case Block.Stew: return $"{count} {Plural(count, "похлёбка", "похлёбки", "похлёбок")}";
                case Block.CopperOre: return $"{count} меди";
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

        public static (string title, string text) Describe(Lesson lesson, Hero hero, Bag bag = null)
        {
            switch (lesson)
            {
                case Lesson.Walk: return ("Осмотрись", "Мышь — смотреть, WASD — идти, Пробел — прыжок, Shift — бег.\nПодсказки можно выключить: Esc, затем N.");
                case Lesson.Dig: return ("Копай", Take(Block.Pick, "кирку", bag) + ", наведи прицел на землю и держи левую кнопку мыши. Всё выкопанное попадает в сумку: Tab.");
                case Lesson.Food: return ("Найди еду", "На лугу растут кусты с красными ягодами. Держи левую кнопку, чтобы собрать, и нажми G, когда проголодаешься. Куст потом даст новые.\nСытый герой понемногу лечится сам.");
                case Lesson.Torch: return ("Поставь факел", Take(Block.Torch, "факелы", bag) + " и щёлкни правой кнопкой по земле. Факелы светят всегда, а масло в лампе кончается.\nЕщё факелы делают в сумке, раздел «Свет, еда и поле»: нужны корень и уголь.");
                case Lesson.Descend: return ("Спускайся", "Копай вниз ступеньками, а не колодцем: по ним легко вернуться, и не упадёшь в пещеру.");
                case Lesson.Support: return ("Закрепи ход", Take(Block.Support, "опоры", bag) + " и поставь одну в своём ходе правой кнопкой.\nГлубина живая: ходы без факелов, опор и досок со временем зарастают.");
                case Lesson.Iron: return ("Найди железо", "Рыжие точки в камне, глубже 20 м. Ещё нужен корень: он темнее земли и похож на дерево.\nПещеры и старые шахты сберегут время.");
                case Lesson.Pick: return ("Сделай железную кирку", "Открой сумку: Tab. Справа, в разделе «Снаряжение», щёлкни по железной кирке. Ею можно копать сланец и кристаллы.");
                case Lesson.Horn: return ("Вернись по рогу", "Держи H три секунды: рог перенесёт к Горну. Там лечишься и пополняешь масло. Ещё раз H у Горна — обратно в шахту.");
                case Lesson.Wall: return ("Построй укрытие", "На четвёртый день за тобой придёт орда, где бы ты ни был. Поставь у Горна стены из земли, камня или досок: стена врагов задержит.\nЛовушки делают в сумке: Tab. Они работают сами.");
                case Lesson.Siege: return ("Отбейся от орды", "Они идут за тобой, а не к дому. " + Take(Block.Weapon, "оружие", bag) + " и бей левой кнопкой, Q — " + SpecialName(hero).ToLowerInvariant() + ". Черепа вверху показывают, откуда идут враги.\nПока орды нет, копай дальше: из железа делается оружие.");
                default: return ("Дальше сам", "Кристаллы дадут кирку и оружие получше. Сердце лежит на самом дне, его стережёт Хранитель. Горн можно выкопать и поставить в новом месте. За орды и глубину дают осколки: на них открывают новое.");
            }
        }

        /// <summary>How to get a thing into the hand, wherever it lies now.</summary>
        static string Take(Block item, string what, Bag bag)
        {
            int place = bag?.Find(item) ?? -1;
            return place >= 0 && place < Bag.Quick ? $"Возьми {what}: клавиша {place + 1}" : $"Открой сумку (Tab), перетащи {what} на нижнюю полосу и выбери";
        }

        /// <summary>What a thing is called and what it is for.</summary>
        public static (string title, string text) Describe(Block item, Run run)
        {
            if (Blocks.IsArm(item)) return Describe(run.ArmOf(item).Value, run, Fights);
            if (Blocks.IsArmour(item)) return (PieceNames[(int)Armours.MailOf(item)][(int)Armours.SlotOf(item)], $"Защита +{Armours.Guard(item)}%\nВесь набор: {Lower(Boon(Armours.MailOf(item)))}");
            if (Blocks.IsThing(item)) return (Shape(Blocks.Base(item)).title + " " + From(Blocks.StuffOf(item)), Shape(Blocks.Base(item)).text);
            if (Blocks.IsSapling(item)) return Sapling(Trees.KindOf(item));
            if (Crops.IsItem(item)) return Field(item, run);
            if (Glazing.IsItem(item)) return PaneNames[(int)Glazing.PartOf(item)];
            switch (item)
            {
                case Block.Branch: return ("Ветка", "Остаётся от молодых деревьев, одна и та же от любого. Из веток с углём выходят факелы, с землёй компост");
                case Block.Sand: return ("Песок", "Из песка с углём выходит стекло");
                case Block.Sandstone: return ("Песчаник", "Тёплый камень пустыни. Из него делают песчаный кирпич");
                case Block.Clay: return ("Обожжённая глина", "Рыжая и крепкая");
                case Block.PaleClay: return ("Белая глина", "Из неё делают побелку");
                case Block.Maple: return ("Клён", "Тёплое медовое дерево красных рощ. Из него выходят светло-рыжие доски");
                case Block.Acacia: return ("Акация", "Крепкое дерево сухих земель. Доски из неё оранжевые");
                case Block.Palm: return ("Пальма", "Растёт у тёплой воды. Доски из неё узкие и песочные");
                case Block.Redwood: return ("Секвойя", "Великан северных лесов. Одного ствола хватит на целый дом тёмно-красных досок");
                case Block.Bamboo: return ("Бамбук", "Связка стеблей. Из него плетут лёгкие стены и мебель");
                case Block.Granite: return ("Гранит", "Пёстрый и твёрдый. Лежит в горах и глубоко под ними");
                case Block.Marble: return ("Мрамор", "Белый камень с тёмными жилами. Из него делают плиты с золотым кантом");
                case Block.RedSandstone: return ("Красный песчаник", "Слоистый камень каньонов");
                case Block.RedSand: return ("Красный песок", "Рыжая рябь каньонов");
                case Block.Obsidian: return ("Обсидиан", "Чёрное стекло, застывшее рядом с магмой. Очень крепкое");
                case Block.Jade: return ("Нефрит", "Зелёный камень моховых чертогов. Из него делают резные плиты");
                case Block.SilverOre: return ("Серебро", "Идёт на светлые листы с узором, решётки и фонари");
                case Block.RubyOre: return ("Рубин", "Красный самоцвет самых глубин. Из него делают стены, светящиеся изнутри");
                case Block.EmeraldOre: return ("Изумруд", "Зелёный самоцвет гор и кристальных пещер");
                case Block.RedLeaves: return ("Кленовая листва", "Красная, как осень");
                case Block.AcaciaLeaves: return ("Листва акации", "Мелкая и сухая");
                case Block.PalmLeaves: return ("Пальмовый лист", "Длинный и жёсткий");
                case Block.Snow: return ("Снег", "Мягкий, быстро ломается");
                case Block.Ice: return ("Лёд", "Прозрачный и хрупкий");
                case Block.Moss: return ("Мох", "Мягкий зелёный ковёр");
                case Block.Birch: return ("Берёза", "Светлое дерево. Из него выходят светлые доски");
                case Block.Spruce: return ("Ель", "Тёмное дерево. Из него выходят тёмные доски");
                case Block.Cherry: return ("Вишня", "Розовое дерево. Из него выходят розовые доски");
                case Block.Charwood: return ("Огнедрево", "Обугленное дерево Недр. Из него выходят чёрные доски");
                case Block.Stalk: return ("Ножка гриба", "Из неё выходят бледные грибные доски");
                case Block.Amethyst: return ("Аметист", "Лиловый кристалл. Идёт на кладку и мебель");
                case Block.Frost: return ("Вечный лёд", "Светится сам");
                case Block.MossStone: return ("Мшистый камень", "Из него делают мшистый кирпич");
                case Block.MossBricks: return ("Мшистый кирпич", "Старая кладка, поросшая мхом");
                case Block.CopperOre: return ("Медь", "Идёт на медные листы, решётки и фонари");
                case Block.GoldOre: return ("Золото", "Идёт на самое нарядное: золотые листы, ворота, мебель");
                case Block.Leaves: return ("Листва", "Живая зелень");
                case Block.GoldLeaves: return ("Золотая листва", "Осень круглый год");
                case Block.Needles: return ("Хвоя", "Тёмная зелень");
                case Block.Blossom: return ("Цветущая ветвь", "Розовые лепестки");
                case Block.Growth: return ("Поросль", "Ею глубина затягивает раны");
                case Block.Pick: return (Tier(run.PickTier, false) + " кирка", run.PickTier == 0 ? "Копает землю, камень, уголь и железо" : run.PickTier == 1 ? "Копает и сланец с кристаллами" : "Возьмёт любую породу, даже базальт");
                case Block.Weapon: return (Weapon(run, run.WeaponTier), "Левая кнопка — удар. " + (run.Hero == Hero.Sapper ? "Бомбы бьют всех рядом с местом взрыва" : Weapons(run.Hero)[run.Second ? 1 : 0].text.Trim().Replace("Для воина: ", "").Replace("Для лучника: ", "").Replace("Для мага: ", "")));
                case Block.Support: return ("Опора", "Ход с опорами не зарастает");
                case Block.Torch: return ("Факел", "Светит всегда и отгоняет теневиков. Ход рядом с ним не зарастает");
                case Block.Dirt: return ("Земля", "Быстро ставится, быстро ломается");
                case Block.Tilled: return ("Вспаханная земля", "Готова под посев. Пашут мотыгой, поливают из ведра. Влажная темнее сухой");
                case Block.Stone: return ("Камень", "Крепкая стена. Идёт на рычаги и плиты");
                case Block.Gravel: return ("Гравий", "Сойдёт, чтобы засыпать яму");
                case Block.Rubble: return ("Щебень", "Сойдёт, чтобы засыпать яму");
                case Block.Timber: return ("Корень", "Дерево: нужно почти для всего, что делают руками");
                case Block.Coal: return ("Уголь", "Для факелов, пороха и масла в лампу");
                case Block.Iron: return ("Железо", "Для кирки, оружия, ловушек и механизмов");
                case Block.Crystal: return ("Кристалл", "Для лучших кирки и оружия. Любим торговцами");
                case Block.Slate: return ("Сланец", "Крепче камня");
                case Block.Basalt: return ("Базальт", "Самая крепкая стена");
                case Block.Vault: return ("Плита чертога", "Из дома Хранителя");
                case Block.Heart: return ("Сердце", "То, за чем ты спускался на самое дно");
                case Block.Hearth: return ("Горн", "Твой дом: лечит, наполняет лампу, сюда возвращает рог. Поставь там, где хочешь жить");
                case Block.Planks: return ("Доски", "Для стен и мостов. Ход с досками не зарастает");
                case Block.Spikes: return ("Шипы", "Ранят тех, кто наступит");
                case Block.Keg: return ("Бочка с порохом", "Взорвётся рядом с врагом: отойди подальше");
                case Block.Turret: return ("Самострел", "Стреляет сам, хватает на 40 выстрелов");
                case Block.Pump: return ("Насос", "Выпьет воду или газ вокруг. Гудит, и это слышно внизу");
                case Block.Mushroom: return ("Гриб", "Съешь или посади на землю в темноте: разрастётся");
                case Block.Bush: return ("Куст", "Посади на землю, со временем даст ягоды");
                case Block.Berries: return ("Ягоды", "Немного еды. С грибами выйдет похлёбка");
                case Block.Bricks: return ("Кирпич", "Ровная кладка. Крепче дикого камня");
                case Block.RedBricks: return ("Красный кирпич", "Глина, обожжённая на углях. Старые стены зарастают мхом");
                case Block.Tiles: return ("Клетчатая плитка", "Тёмное и светлое через одну. Рисунок не рвётся на стыках");
                case Block.Mosaic: return ("Мозаика", "Пол для зала, которым гордятся");
                case Block.Patina: return ("Медь с патиной", "Медные листы, позеленевшие от дождей");
                case Block.RustPlates: return ("Ржавые листы", "Обшивка, которую давно не красили");
                case Block.Stripes: return ("Полосатая плита", "Жёлтое с чёрным: здесь опасно. Или просто красиво");
                case Block.Grate: return ("Решётка", "Железный настил. Под ним темно");
                case Block.SteelLamp: return ("Эфирное ядро", "Эфир горит за латунной решёткой. Светит ярче всех");
                case Block.Gears: return ("Шестерни", "Большая, средняя и малая за рамой");
                case Block.Pipes: return ("Трубы", "Латунные, на клёпаной стали, с манометром");
                case Block.Fan: return ("Вентиляция", "Ржавый короб с жалюзи и решёткой сверху");
                case Block.Coils: return ("Обмотка", "Витки меди вокруг тёплого сердечника");
                case Block.Gauges: return ("Приборная доска", "Стрелки, лампочки и рычажки. Немного светится");
                case Block.Boiler: return ("Котёл", "За заслонкой горит огонь: даёт немного света");
                case Block.Engine: return ("Дизель", "Рёбра, крышки и топливные трубки");
                case Block.Shingles: return ("Черепица", "Обожжённая глина для крыши");
                case Block.Lamp: return ("Фонарь", "Светит ярче факела, и вода его не гасит");
                case Block.Carved: return ("Резной камень", "Знаки древних ещё светятся");
                case Block.Shelf: return ("Книжная полка", "Старые книги. Ход с полкой не зарастает");
                case Block.Thatch: return ("Солома", "Лёгкая крыша");
                case Block.DarkBricks: return ("Тёмный кирпич", "Закалён в огне Недр");
                case Block.SandBricks: return ("Песчаный кирпич", "Из него строили в пустыне");
                case Block.Plaster: return ("Побелка", "Светлая стена поверх досок");
                case Block.Cloth: return ("Тканый ковёр", "Мягкий и яркий");
                case Block.Hide: return ("Шкура", "Остаётся от зайцев, оленей, коз, вепрей и волков. Идёт на броню");
                case Block.Meat: return ("Мясо", "Сытная добыча с охоты");
                case Block.Stew: return ("Похлёбка", "Очень сытно, и раны затягиваются");
                case Block.Door: return ("Дверь", "E — открыть. На шнуре слушается сигнала");
                case Block.Hatch: return ("Люк", "Крышка вровень с полом, E — открыть");
                case Block.Lever: return ("Рычаг", "E — подать сигнал и убрать его");
                case Block.Plate: return ("Нажимная плита", "Подаёт сигнал, пока на ней стоят. E — только от врагов");
                case Block.Cord: return ("Шнур", "Ведёт сигнал к дверям, люкам, ловушкам, насосам и рельсам");
                case Block.Rail: return ("Рельсы", "Сами поворачивают и взбираются на ступеньку");
                case Block.Cart: return ("Вагонетка", "Ставится на рельсы. Возит тебя или бочку");
                default: return ("", "");
            }
        }

        /// <summary>What a shape is called when it does not matter what it is made of, and what it is for.</summary>
        public static (string title, string text) Shape(Block shape)
        {
            switch (shape)
            {
                case Block.Cube: return ("Блок", "Целый блок для стен");
                case Block.Clear: return ("Прозрачный блок", "Сквозь него видно и проходит свет");
                case Block.Slab: return ("Полублок", "Пол, крыша или низкая ступень. Два сложатся в целый блок");
                case Block.Panel: return ("Половинка стены", "Тонкая стена, стоит вдоль края блока");
                case Block.Stairs: return ("Ступени", "Поднимаешься без прыжка. Из них же выходят скаты крыш, сами стыкуются на углах");
                case Block.Fence: return ("Забор", "Не перепрыгнуть. Секции соединяются сами");
                case Block.Wall: return ("Ограда", "Низкая и толстая. Секции соединяются сами");
                case Block.Gate: return ("Ворота", "E — открыть. Поставь несколько рядом и друг на друга: откроются все вместе");
                case Block.Window: return ("Окно", "Рама со стеклом. Стоит посередине стены");
                case Block.Bars: return ("Решётка", "Видно насквозь, но не пройти");
                case Block.Ladder: return ("Лестница", "Приставь к стене и лезь: вперёд — вверх");
                case Block.Pillar: return ("Колонна", "Поставь одну на другую: верх и низ украсятся сами");
                case Block.Beam: return ("Балка", "Ложится вдоль того, к чему приставлена");
                case Block.Arch: return ("Свод", "Две половинки сходятся аркой. Внизу стены — откос");
                case Block.Door: return ("Дверь", "E — открыть. На шнуре слушается сигнала");
                case Block.Hatch: return ("Люк", "Крышка вровень с полом, E — открыть");
                case Block.Table: return ("Стол", "Сдвинь несколько — выйдет один длинный");
                case Block.Chair: return ("Стул", "Смотрит на тебя, когда ставишь");
                case Block.Bench: return ("Скамья", "Для дома и для двора");
                case Block.Rack: return ("Полка", "С книгами и мелочами, вешается на стену");
                case Block.Bed: return ("Кровать", "Длиной в два блока");
                case Block.Carpet: return ("Настил", "Тонкий слой поверх пола");
                case Block.Lantern: return ("Фонарик", "Стоит на полу или висит под потолком, светит ярко");
                case Block.Chain: return ("Цепь", "Для фонарей и мостов");
                case Block.Planter: return ("Клумба", "Ящик с землёй и цветами");
                case Block.Banner: return ("Знамя", "Висит на стене");
                case Block.Vase: return ("Ваза", "Стоит на полу или на столе");
                case Block.Brazier: return ("Жаровня", "Открытый огонь в чаше, светит далеко");
                case Block.Barrel: return ("Бочка", "Для кладовой и двора");
                default: return ("", "");
            }
        }

        /// <summary>"Of" a stuff.</summary>
        static string From(Stuff stuff)
        {
            switch (stuff)
            {
                case Stuff.Red: return "из красной ткани";
                case Stuff.Blue: return "из синей ткани";
                case Stuff.Green: return "из зелёной ткани";
                case Stuff.White: return "из белой ткани";
                default: return "из " + StuffNames[(int)stuff].of;
            }
        }

        static readonly (string name, string of)[] StuffNames =
        {
            ("", ""), ("Дуб", "дуба"), ("Берёза", "берёзы"), ("Ель", "ели"), ("Вишня", "вишни"), ("Огнедрево", "огнедрева"), ("Грибное дерево", "грибного дерева"),
            ("Тёсаный камень", "тёсаного камня"), ("Кирпич", "кирпича"), ("Мшистый кирпич", "мшистого кирпича"), ("Тёмный кирпич", "тёмного кирпича"), ("Песчаный кирпич", "песчаного кирпича"),
            ("Черепица", "черепицы"), ("Базальт", "базальта"), ("Глина", "глины"), ("Побелка", "белёного камня"), ("Солома", "соломы"),
            ("Кристалл", "кристалла"), ("Аметист", "аметиста"), ("Лёд", "льда"), ("Стекло", "стекла"), ("Железо", "железа"), ("Медь", "меди"), ("Золото", "золота"),
            ("Красная ткань", ""), ("Синяя ткань", ""), ("Зелёная ткань", ""), ("Белая ткань", ""), ("Живая изгородь", "живой изгороди"),
            ("Клён", "клёна"), ("Акация", "акации"), ("Пальма", "пальмы"), ("Секвойя", "секвойи"), ("Бамбук", "бамбука"),
            ("Гранит", "гранита"), ("Мрамор", "мрамора"), ("Красный песчаник", "красного песчаника"), ("Обсидиан", "обсидиана"), ("Нефрит", "нефрита"),
            ("Серебро", "серебра"), ("Рубин", "рубина"), ("Изумруд", "изумруда")
        };

        public static string Name(Stuff stuff) => StuffNames[(int)stuff].name;

        /// <summary>What the mouse does with a thing in the hand.</summary>
        public static string Use(Block item) =>
            Glazing.IsItem(item) ? "Правая кнопка — поставить" : Arms.IsTool(item) ? "Левая кнопка — копать" : Arms.IsWeapon(item) ? "Левая кнопка — бить" : item == Block.Mushroom || Crops.Sown(item) != CropKind.None && Crops.FruitOf(item) != CropKind.None ? "Правая кнопка — посадить или съесть"
            : Crops.Sown(item) != CropKind.None ? "Правая кнопка — посеять" : item == Block.Bucket ? "Правая кнопка — зачерпнуть или полить" : item == Block.Compost || item == Block.EtherFeed ? "Правая кнопка — удобрить"
            : Blocks.IsSapling(item) ? "Правая кнопка — посадить" : Blocks.IsArmour(item) ? "Правая кнопка — надеть"
            : Run.Meal(item).food > 0f ? "Правая кнопка — съесть" : Blocks.IsItem(item) && item != Block.Cart || item == Block.Heart || item == Block.Vault ? "" : "Правая кнопка — поставить";

        public static string Kind(Block item) =>
            Arms.IsTool(item) ? "Инструмент" : Arms.IsWeapon(item) ? "Оружие" : Blocks.IsArmour(item) ? "Броня" : Run.Meal(item).food > 0f ? "Еда" : Blocks.IsTrap(item) ? "Ловушка"
            : Blocks.IsMachine(item) || item == Block.Pump || item == Block.Cart ? "Механизм" : item == Block.Hearth || item == Block.Heart ? "Особое" : Blocks.IsSapling(item) ? "Саженец" : Crops.FruitOf(item) == CropKind.None && Crops.Sown(item) != CropKind.None ? "Семена" : item == Block.Bucket ? "Инструмент" : item == Block.Compost || item == Block.EtherFeed ? "Удобрение" : Bag.IsStuff(item) ? "Припас" : "Постройка";

        static readonly string[][] PieceNames =
        {
            new[] { "Меховая шапка", "Меховая куртка", "Меховые штаны", "Меховые сапоги" },
            new[] { "Медный шлем", "Медный панцирь", "Медные поножи", "Медные сапоги" },
            new[] { "Золотой шлем", "Золотой панцирь", "Золотые поножи", "Золотые сапоги" },
            new[] { "Железный шлем", "Железный панцирь", "Железные поножи", "Железные сапоги" },
            new[] { "Кристальный шлем", "Кристальный панцирь", "Кристальные поножи", "Кристальные сапоги" },
            new[] { "Базальтовый шлем", "Базальтовый панцирь", "Базальтовые поножи", "Базальтовые сапоги" }
        };

        /// <summary>A tree by name, and its sapling after the word for it.</summary>
        static readonly (string name, string of)[] TreeNames =
        {
            ("Дерево", ""), ("Дуб", "дуба"), ("Золотой дуб", "золотого дуба"), ("Дуб-великан", "дуба-великана"), ("Берёза", "берёзы"), ("Золотая берёза", "золотой берёзы"), ("Клён", "клёна"), ("Вишня", "вишни"),
            ("Акация", "акации"), ("Ива", "ивы"), ("Ель", "ели"), ("Заснеженная ель", "заснеженной ели"), ("Секвойя", "секвойи"), ("Пальма", "пальмы"), ("Кактус", "кактуса"), ("Сухое дерево", "сухого дерева"),
            ("Обгоревшее дерево", "обгоревшего дерева"), ("Бамбук", "бамбука"), ("Фонарное дерево", "фонарного дерева"), ("Молодой дуб", ""), ("Молодая вишня", "")
        };

        public static string Name(TreeKind kind) => TreeNames[(int)kind].name;

        /// <summary>Where a sapling may be planted.</summary>
        public static string Soil(TreeKind kind) => kind == TreeKind.Cactus ? "Кактус сажают только на песок" : kind == TreeKind.Palm ? "Пальму сажают только на землю или на песок" : "Сажают только на землю: трава, земля, грязь, грибница";

        static (string title, string text) Sapling(TreeKind kind)
        {
            if ((int)kind >= TreeNames.Length) return ("", "");
            int room = Mathf.CeilToInt(Trees.Info(kind).Wide);
            return ("Саженец " + TreeNames[(int)kind].of, $"{Soil(kind)}. За {Days(Grove.DaysForAnAge * 3f)} вырастет. Взрослому нужно {room} {Plural(room, "блок", "блока", "блоков")} вокруг: другое дерево рядом не даст посадить, а под крышей он не растёт");
        }

        /// <summary>A crop by name, of it, its seeds, and a word on the plant.</summary>
        static readonly (string name, string of, string seeds, string text)[] CropNames =
        {
            ("Растение", "", "", ""),
            ("Морковь", "моркови", "", "Её сажают саму: из одной выйдет четыре"),
            ("Пшеница", "пшеницы", "Семена пшеницы", "Сырое зерно почти не насыщает, зато пригодится на кухне"),
            ("Помидор", "помидора", "Семена помидора", "Куст остаётся после сбора и плодоносит снова"),
            ("Светящийся гриб", "светящегося гриба", "Споры светящегося гриба", "Растёт только в темноте под землёй: на вспаханной земле или на грибнице, которую поливать не надо"),
            ("Лунная трава", "лунной травы", "Семена лунной травы", "Растёт только в темноте под землёй, на вспаханной и политой земле. Сырой её не едят, она пригодится для зелий")
        };

        public static string Name(CropKind kind) => CropNames[(int)kind].name;

        public static string Name(Seasons season) => season == Seasons.Spring ? "Весна" : season == Seasons.Summer ? "Лето" : season == Seasons.Autumn ? "Осень" : "Зима";

        /// <summary>When a crop grows: "весной и летом".</summary>
        public static string When(CropKind kind)
        {
            CropInfo info = Crops.Info(kind);
            if (info.Below || info.Seasons == Seasons.All) return "круглый год";
            var words = new System.Collections.Generic.List<string>();
            if ((info.Seasons & Seasons.Spring) != 0) words.Add("весной");
            if ((info.Seasons & Seasons.Summer) != 0) words.Add("летом");
            if ((info.Seasons & Seasons.Autumn) != 0) words.Add("осенью");
            if ((info.Seasons & Seasons.Winter) != 0) words.Add("зимой");
            return words.Count < 2 ? string.Concat(words) : string.Join(", ", words.GetRange(0, words.Count - 1)) + " и " + words[words.Count - 1];
        }

        const string Greenhouse = "Под закрытой стеклянной крышей всё растёт круглый год";

        /// <summary>By the numbers of <see cref="Pane"/>.</summary>
        static readonly (string title, string text)[] PaneNames =
        {
            ("Стена теплицы", "Ставь изнутри: стекло встаёт на дальний край клетки, углы соединяются сами. " + Greenhouse),
            ("Стена с цоколем", "Клёпаная сталь внизу, стекло сверху. Соединяется с обычной стеной теплицы"),
            ("Дверь теплицы", "Высотой в два блока. E — открыть. Посевы не мёрзнут, даже если забыл её закрыть"),
            ("", ""),
            ("Скат крыши", "Ставь на стену или на другой скат: крыша поднимается к середине, а торцы закрываются сами"),
            ("Конёк", "Закрывает верх, где сходятся два ската. В нём горит эфирный огонёк"),
            ("Плоская крыша", "Прозрачный потолок для низкой или широкой теплицы"),
            ("Форточка", "Встаёт вместо ската. E — открыть. Открытая пускает дождь на грядки, а тепло остаётся")
        };

        static (string title, string text) Field(Block item, Run run)
        {
            if (item == Block.Bucket) return ("Ведро", run.BucketWater > 0 ? $"Воды ещё на {run.BucketWater} {Plural(run.BucketWater, "грядку", "грядки", "грядок")}. Политая земля влажная {Days(Fields.DaysWet)}" : $"Пустое. Зачерпни воду, её хватит на {Run.BucketHolds} грядок");
            if (item == Block.Compost) return ("Компост", "Растение или посаженное дерево сразу переходит на следующую стадию, в любой сезон");
            if (item == Block.EtherFeed) return ("Эфирное удобрение", "Растение или посаженное дерево вырастает сразу целиком, в любой сезон");
            CropKind sown = Crops.Sown(item), kind = sown != CropKind.None ? sown : Crops.FruitOf(item);
            var (name, _, seeds, text) = CropNames[(int)kind];
            string sowing = $"Растёт {When(kind)}, созреет за {Days(Fields.DaysForAStage * 2f)} во влажной земле";
            if (Crops.FruitOf(item) == CropKind.None) return (seeds, sowing + ". " + text);
            return (name, sown != CropKind.None ? sowing + ". " + text : text);
        }

        /// <summary>What a plant in the field is waiting for.</summary>
        public static string Plant(World world, Cell c, Siege siege)
        {
            CropKind kind = Crops.KindAt(world, c);
            if (Crops.IsRipe(world, c)) return $"E — собрать: {Name(kind).ToLowerInvariant()}";
            string left = $"{Name(kind)}: до урожая {Days(Mathf.Ceil(siege.Fields.Left(c) * 2f) / 2f)}";
            CropInfo info = Crops.Info(kind);
            return !info.Below && (info.Seasons & siege.Season) == 0 && !siege.Fields.IsSheltered(c) ? left + $". Ждёт своего сезона: растёт {When(kind)}" : !Crops.IsWet(world, c.Down) ? left + ". Земля сухая: полей" : left;
        }

        /// <summary>Days of the game in words.</summary>
        public static string Days(float days) => days == Mathf.Round(days) ? $"{days:0} {Plural((int)days, "день", "дня", "дней")}" : $"{days:0.#} дня";

        public static string Name(Mail mail) => mail switch
        {
            Mail.Hide => "Меховая броня", Mail.Copper => "Медная броня", Mail.Gold => "Золотая броня", Mail.Iron => "Железная броня", Mail.Crystal => "Кристальная броня", _ => "Базальтовая броня"
        };

        /// <summary>What a whole suit does.</summary>
        public static string Boon(Mail mail) => mail switch
        {
            Mail.Hide => "Копаешь вдвое тише, и холод не замедляет",
            Mail.Copper => "Яд проходит втрое быстрее, споры почти не вредят",
            Mail.Gold => "Из руды иногда выходит вдвое больше",
            Mail.Iron => "Никто не собьёт с места и не удержит",
            Mail.Crystal => "Возвращает врагу половину удара",
            _ => "Не горишь, магма не жжёт, взрывы вдвое слабее"
        };

        static string Lower(string words) => char.ToLowerInvariant(words[0]) + words.Substring(1);

        public static string Name(Slot slot) => slot switch { Slot.Helm => "Голова", Slot.Chest => "Туловище", Slot.Legs => "Ноги", _ => "Ступни" };
        public static string Glyph(Slot slot) => slot switch { Slot.Helm => "helm", Slot.Chest => "mail", Slot.Legs => "legs", _ => "boots" };
        public static string WearSound(Block piece) => Armours.MailOf(piece) == Mail.Hide ? "wear_soft" : "wear_metal";

        static string Tier(int tier, bool he) => tier == 0 ? he ? "Простой" : "Простая" : tier == 1 ? he ? "Железный" : "Железная" : he ? "Кристальный" : "Кристальная";

        /// <summary>The weapon of the class, made of this or that.</summary>
        public static string Weapon(Run run, int tier) => run.Hero == Hero.Sapper ? tier == 0 ? "Простые бомбы" : tier == 1 ? "Железные бомбы" : "Кристальные бомбы" : Tier(tier, true) + " " + Weapon(run.Hero, run.Second);

        public static (string title, string text) Describe(Recipe recipe, Run run)
        {
            switch (recipe)
            {
                case Recipe.LampOil: return ("Масло в лампу", "Уголь продлевает свет лампы");
                case Recipe.IronPick: return ("Железная кирка", "Возьмёт сланец и кристаллы");
                case Recipe.CrystalPick: return ("Кристальная кирка", "Возьмёт любую породу, даже базальт");
                case Recipe.IronWeapon: return (Weapon(run, 1), "Бьёт заметно больнее");
                case Recipe.CrystalWeapon: return (Weapon(run, 2), "Лучшее, что можно сделать");
                case Recipe.Stew: return ("Похлёбка", "Варится только у Горна. Очень сытно, и раны затягиваются");
                case Recipe.Supports: return ("Опоры", "Ход с опорами не зарастает");
                case Recipe.Torches: return ("Факелы", "Светят всегда и отгоняют теневиков");
                case Recipe.BranchTorches: return ("Факелы из веток", "Такие же, как из корня. Ветки дают молодые деревья");
                case Recipe.Kegs: return ("Бочки с порохом", "Взрываются рядом с врагом: отойди подальше");
                case Recipe.Bricks: return ("Кирпич", "Обтёсанный камень для стен");
                case Recipe.Shingles: return ("Черепица", "Для крыши");
                case Recipe.Lamps: return ("Фонари", "Светят ярче факела");
                case Recipe.Hatches: return ("Люки", "Крышка вровень с полом");
                case Recipe.Plates: return ("Нажимные плиты", "Подают сигнал, пока на них стоят");
                default: return Describe(Run.Made(recipe).thing, run);
            }
        }

        public static string Name(EnemyKind kind) => kind switch
        {
            EnemyKind.Crawler => "Паук",
            EnemyKind.Spitter => "Плевун",
            EnemyKind.Brute => "Громила",
            EnemyKind.Keeper => "Хранитель",
            EnemyKind.Flyer => "Летун",
            EnemyKind.Blaster => "Подрывник",
            EnemyKind.Shade => "Теневик",
            EnemyKind.Scout => "Разведчик",
            EnemyKind.Boar => "Вепрь",
            EnemyKind.Stump => "Пнище",
            EnemyKind.Hornet => "Шершень",
            EnemyKind.Wolf => "Волк",
            EnemyKind.Golem => "Голем",
            EnemyKind.Scorpion => "Скорпион",
            EnemyKind.Bogling => "Болотник",
            EnemyKind.Snapper => "Зубастый цветок",
            EnemyKind.Shellback => "Панцирник",
            EnemyKind.Sporeling => "Споровик",
            EnemyKind.Shardling => "Осколочник",
            EnemyKind.Frostling => "Стужень",
            EnemyKind.Skeleton => "Скелет-воин",
            _ => "Тлеющий"
        };

        /// <summary>What to know about a kind of enemy when it first comes near, or nothing.</summary>
        public static string Meeting(EnemyKind kind) => kind switch
        {
            EnemyKind.Flyer => "Летун! Ему не страшны стены и шипы. Бей, когда он пикирует",
            EnemyKind.Shade => "Теневик! На свету он сгорит, а за убитого в темноте дают уголь",
            EnemyKind.Blaster => "Подрывник! Убей его подальше от стен: его бочка взорвёт и врагов",
            EnemyKind.Boar => "Вепрь! Роет землю — сейчас рванёт прямо. Отойди вбок: у стены он оглушит сам себя",
            EnemyKind.Stump => "Пнище! Стояло как обычный пень. Бьёт сильно, но ходит медленно",
            EnemyKind.Hornet => "Шершни! Жалят ядом. Бей, когда пикируют",
            EnemyKind.Wolf => "Волки! Кружат и бросаются по одному. Встань спиной к стене",
            EnemyKind.Golem => "Каменный голем! Швыряет глыбы. Стрелы ему нипочём, а кирка бьёт втрое сильнее",
            EnemyKind.Scorpion => "Скорпион! Ждал в засаде. Его яд сам не убьёт, но сильно ослабит",
            EnemyKind.Bogling => "Болотник! Хватает языком издалека. Спрячься за преградой, чтобы не достал",
            EnemyKind.Snapper => "Зубастый цветок! С места не сходит, но держит крепко. Бей издалека или обойди",
            EnemyKind.Shellback => "Панцирник! Спереди его не пробить: зайди сзади или взорви",
            EnemyKind.Sporeling => "Споровик! Вокруг него и после его гибели висят ядовитые споры. Не стой в них",
            EnemyKind.Shardling => "Осколочник! Возьми кирку. Погибая, разлетается осколками: отскочи",
            EnemyKind.Frostling => "Стужень! От его льда ноги не идут. Подбирайся из-за укрытий",
            EnemyKind.Skeleton => "Скелет-воин! Клинок блеснёт перед ударом — тогда и парируй (R)",
            EnemyKind.Emberling => "Тлеющий! Поджигает ударом. Вода потушит тебя и погубит его",
            _ => ""
        };

        /// <summary>What the player suffers from just now, or nothing.</summary>
        static string Ailment(Siege siege)
        {
            string all = "";
            void Add(string what, float left)
            {
                if (left > 0f) all += (all == "" ? "" : "  ") + $"{what} {Mathf.CeilToInt(left)} с";
            }
            Add("Горишь", siege.Aflame);
            Add("Яд", siege.Poison);
            Add("Холод", siege.Cold);
            Add("Держит", siege.Bound);
            return all;
        }

        public static string Glyph(Hero hero) => hero == Hero.Archer ? "archer" : hero == Hero.Mage ? "mage" : hero == Hero.Sapper ? "sapper" : "warrior";
        public static string PowerGlyph(Hero hero) => hero == Hero.Archer ? "firearrow" : hero == Hero.Mage ? "frost" : hero == Hero.Sapper ? "charge" : "slam";
        public static string Glyph(Job job) => job == Job.Miner ? "miner" : job == Job.Cook ? "cook" : job == Job.Lamplighter ? "lamp" : job == Job.Farmer ? "petal" : "guard";
        public static string Glyph(Unlock unlock) => unlock.ToString().ToLowerInvariant();
        public static string Glyph(Deal deal) => deal.ToString().ToLowerInvariant();
        static string Glyph(SiteKind kind) => kind == SiteKind.Trader ? "trader" : kind == SiteKind.Gnome ? "gnome" : kind == SiteKind.Pack ? "pack" : kind == SiteKind.Altar ? "altar" : "cursed";
        public static string Glyph(Relic relic) => relic.ToString().ToLowerInvariant();
        public static string Glyph(Perk perk) => perk switch
        {
            Perk.ThriftyLamp => "thrift", Perk.LongBlade => "longblade", Perk.TwinArrows => "twin", Perk.WideBlast => "wide", _ => perk.ToString().ToLowerInvariant()
        };
    }
}
