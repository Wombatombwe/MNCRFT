using System;
using System.Collections.Generic;
using Glubina.Core;

namespace Glubina
{
    static class Voices
    {
        /// <summary>The one that never says a word.</summary>
        public const int Silent = 11;
    }

    /// <summary>One line of the list on the left of the editor: what is changed together.</summary>
    sealed class Topic
    {
        public readonly string Name;
        public readonly Trait[] Traits;

        public Topic(string name, params Trait[] traits) => (Name, Traits) = (name, traits);
    }

    /// <summary>What the editor of a person calls things.</summary>
    static class PersonaWords
    {
        /// <summary>By <see cref="TraitPage"/>.</summary>
        public static readonly (string glyph, string name, Topic[] topics)[] Pages =
        {
            ("figure", "Тело", new[]
            {
                new Topic("Кожа", Trait.Skin, Trait.SkinKind, Trait.SkinSecond),
                new Topic("Сложение", Trait.Height, Trait.Bulk, Trait.Shoulders, Trait.Belly, Trait.Arms, Trait.Legs, Trait.HeadSize, Trait.Silhouette),
                new Topic("Татуировки", Trait.Tattoo, Trait.TattooColour)
            }),
            ("face", "Лицо", new[]
            {
                new Topic("Форма лица", Trait.FaceShape),
                new Topic("Глаза", Trait.Eyes, Trait.EyeColour, Trait.OtherEye, Trait.EyeGlow),
                new Topic("Брови", Trait.Brows, Trait.BrowColour),
                new Topic("Нос", Trait.Nose),
                new Topic("Рот", Trait.Mouth),
                new Topic("Уши", Trait.Ears),
                new Topic("Щёки", Trait.Cheeks),
                new Topic("Шрамы", Trait.Scar),
                new Topic("Краска на лице", Trait.FacePaint, Trait.PaintColour)
            }),
            ("hair", "Волосы", new[]
            {
                new Topic("Причёска", Trait.Hair, Trait.HairColour, Trait.HairMix, Trait.HairSecond),
                new Topic("Борода", Trait.Beard, Trait.BeardColour),
                new Topic("Усы", Trait.Moustache, Trait.BeardColour)
            }),
            ("clothes", "Одежда", new[]
            {
                new Topic("Рубаха", Trait.Shirt, Trait.ShirtPattern, Trait.ShirtColour, Trait.ShirtSecond),
                new Topic("Поверх", Trait.Coat, Trait.CoatColour, Trait.CoatSecond),
                new Topic("Штаны", Trait.Trousers, Trait.TrousersPattern, Trait.TrousersColour, Trait.TrousersSecond),
                new Topic("Обувь", Trait.Boots, Trait.BootsColour),
                new Topic("Перчатки", Trait.Gloves, Trait.GlovesColour),
                new Topic("Пояс", Trait.Belt, Trait.BeltColour),
                new Topic("Наплечники", Trait.Pauldrons, Trait.PauldronsColour),
                new Topic("На шее", Trait.Neck, Trait.NeckColour)
            }),
            ("hat", "Снаряжение", new[]
            {
                new Topic("Шапки и шлемы", Trait.Hat, Trait.HatColour, Trait.HatSecond),
                new Topic("Очки и маски", Trait.Glasses, Trait.GlassesColour),
                new Topic("Плащ", Trait.Cloak, Trait.CloakEmblem, Trait.CloakColour, Trait.CloakSecond),
                new Topic("За спиной", Trait.Back, Trait.BackColour)
            }),
            ("party", "Приколы", new[]
            {
                new Topic("Рога", Trait.Horns, Trait.HornsColour),
                new Topic("Хвост", Trait.Tail, Trait.TailColour),
                new Topic("Крылья", Trait.Wings, Trait.WingsColour),
                new Topic("Над головой", Trait.Above, Trait.AboveColour),
                new Topic("Питомец", Trait.Pet, Trait.PetColour),
                new Topic("След", Trait.Trail),
                new Topic("Голос", Trait.Voice),
                new Topic("Походка", Trait.Gait),
                new Topic("Стойка", Trait.Stance),
                new Topic("Жест (B в игре)", Trait.Gesture),
                new Topic("Огонь лампы", Trait.Flame),
                new Topic("Фон портрета", Trait.Backdrop)
            })
        };

        /// <summary>The heading of a part of the editor.</summary>
        public static string Name(Trait trait)
        {
            switch (trait)
            {
                case Trait.Skin: return "Цвет кожи";
                case Trait.SkinKind: return "Из чего";
                case Trait.SkinSecond: return "Второй цвет";
                case Trait.Height: return "Рост";
                case Trait.Silhouette: return "Фигура";
                case Trait.Bulk: return "Мощь";
                case Trait.Shoulders: return "Плечи";
                case Trait.Belly: return "Живот";
                case Trait.Arms: return "Руки";
                case Trait.Legs: return "Ноги";
                case Trait.HeadSize: return "Голова";
                case Trait.OtherEye: return "Другой глаз";
                case Trait.EyeGlow: return "Сияние";
                case Trait.EyeColour: return "Цвет глаз";
                case Trait.HairMix: return "Окраска";
                case Trait.ShirtPattern:
                case Trait.TrousersPattern: return "Узор";
                case Trait.CloakEmblem: return "Знак";
                case Trait.HairSecond:
                case Trait.ShirtSecond:
                case Trait.CoatSecond:
                case Trait.TrousersSecond:
                case Trait.HatSecond:
                case Trait.CloakSecond: return "Второй цвет";
            }
            TraitInfo info = Traits.Info(trait);
            if (info.Kind != TraitKind.Choice) return "Цвет";
            foreach (var page in Pages)
                foreach (Topic topic in page.topics)
                    if (topic.Traits[0] == trait) return topic.Name;
            return "";
        }

        /// <summary>What a colour is when none is chosen.</summary>
        public static string Same(Trait trait) => trait == Trait.OtherEye ? "Как первый" : "Как волосы";

        static readonly Dictionary<Trait, string[]> options = new Dictionary<Trait, string[]>
        {
            [Trait.SkinKind] = Of("Обычная|Веснушки|Пятна|Тигр|Леопард|Зебра|Чешуя|Шерсть|Камень|Дерево|Металл|Желе|Лава|Звёзды|Сшитая|Микросхемы"),
            [Trait.Silhouette] = Of("Прямая|Атлет|Песочные часы|Бочонок|Тонкая|Груша|Шкаф"),
            [Trait.Tattoo] = Of("Без татуировок|Кольца|Зигзаги|Руны|Чешуя|Сердца|Якорь|Череп|Лоза|Солнце|Волны|Светящиеся руны|Крылья"),
            [Trait.FaceShape] = Of("Обычная|Широкая|Узкая|Квадратная челюсть|Острый подбородок|Длинный подбородок|Круглая|Щекастая"),
            [Trait.Eyes] = Of("Обычные|Большие|Узкие|Косятся|Сонные|Вытаращенные|Смеются|Закрыты|Злые|Кошачьи|Козьи|Точки|Круглые|Огоньки|Из темноты|Звёздочки|Сердечки|Крестики|Спирали|Один глаз|С ресницами|Уставшие|Щиток робота|Чёрные"),
            [Trait.EyeGlow] = Of("Не светятся|Светится зрачок|Светятся целиком"),
            [Trait.Brows] = Of("Без бровей|Прямые|Удивлённые|Сердитые|Густые|Очень густые|Дугой|Вразнобой|Рассечённые|Одна на двоих|Злодейские|Домиком"),
            [Trait.Nose] = Of("Обычный|Кнопка|Большой|С горбинкой|Длинный острый|Широкий|Клоунский|Пятачок|Клюв|Собачий|Без носа|С кольцом|Золотой"),
            [Trait.Mouth] = Of("Спокойный|Улыбка|Грусть|Во весь рот|Открытый|Ухмылка|Полуулыбка|Клыки|Бивни|Стиснутые зубы|Зубастый|Губы|Язык|Без зуба|Зашитый|Ой!|Недовольный|Золотой зуб|Динамик|Хохот"),
            [Trait.Ears] = Of("Обычные|Маленькие|Большие|Эльфийские|Гоблинские|Лисьи|Кошачьи|Заячьи|Медвежьи|Золотые кольца|Без ушей|С серьгой|Висячие|Механические"),
            [Trait.Cheeks] = Of("Обычные|Румянец|Веснушки|Ямочки|Мешки под глазами|Впалые|Родинка|В саже|Блёстки"),
            [Trait.Scar] = Of("Без шрамов|Через глаз|Через нос|На щеке|Когти|Крест|Швы|Ожог|Рассечённая губа|Весь в трещинах|Болты"),
            [Trait.FacePaint] = Of("Без краски|Полоса на глазах|Полосы на щеках|Линия посередине|Пол-лица|Очки енота|Стрелки|Знак на лбу|Языки пламени|Шашечки|Росчерк|Слёзы|Мим|Бабочка|Наискось|Паутина|Светящиеся линии|Череп"),
            [Trait.Hair] = Of("Лысина|Щетина|Короткая|Ёжик|Пробор набок|Каре|Длинные|Хвост|Два хвоста|Косички спереди|Коса|Пучок|Два пучка|Ирокез|Шипы|Афро|Кудри|Дреды|Выбритые виски|Самурайский узел|Тонзура|Остатки былого|Чёлка на глаз|Кок|После взрыва|Маллет|Под горшок|Волны|Герой мультфильма|Пальма|Пламя|Листва|Грибная поляна|Кристаллы|Щупальца|Корона из кос|Одна завитушка|Парик судьи|Гнездо|Облако|На один бок|До колен"),
            [Trait.HairMix] = Of("Один цвет|Кончики|Корни|Пряди|Пополам|Переход|Радуга|Светящиеся пряди|Прядь спереди"),
            [Trait.Beard] = Of("Без бороды|Щетина|Короткая|Густая|До пояса|Козлиная|Две косы|Коса с кольцом|Бакенбарды|Подковой|Вилкой|Царская|Под губой|Морская пена|Мох|Огонь|Щупальца"),
            [Trait.Moustache] = Of("Без усов|Тонкие|Густые|Вверх|Свисающие|До груди|Щёточка|Моржовые|Длинные завитые|Ниточка|Большие завитые|Кошачьи"),
            [Trait.Shirt] = Of("Без рубахи|С рукавами|Футболка|Без рукавов|На пуговицах|Туника|Закатанные рукава|Свитер|Толстовка|Кимоно|Роба|Платье"),
            [Trait.ShirtPattern] = Of(Pattern),
            [Trait.TrousersPattern] = Of(Pattern),
            [Trait.Coat] = Of("Ничего|Жилет|Кожаная куртка|Комбинезон|Фартук|Дублет|Длинное пальто|Кольчуга|Кираса|Полный доспех|Кожаный доспех|Чешуя|Шуба|Мантия мага|Пончо|Ремни|Кристальный доспех|Костяной доспех|Адмиральский мундир|Фрак"),
            [Trait.Trousers] = Of("Подштанники|Прямые|Широкие|Узкие|Шорты|Панталоны|С заплатами|Килт|Длинная юбка|Латные|Меховые|Шаровары|С карманами"),
            [Trait.Boots] = Of("Босиком|Ботинки|Сапоги|Высокие сапоги|Туфли|Сандалии|Валенки|Латные сапоги|С меховым верхом|Шутовские|Лапти|Сабо|Копыта|Когти|Ракетные|Тапочки-зайцы"),
            [Trait.Gloves] = Of("Голые руки|Перчатки|Краги|Без пальцев|Варежки|Латные|Бинты|Когти|Перстни|Наручи|Светящиеся руны|Механическая рука"),
            [Trait.Belt] = Of("Без пояса|Ремень|Широкий ремень|Кушак|Верёвка|С сумками|Чемпионский|С зельями|Цепь|С кинжалом|С черепом|Патронташ"),
            [Trait.Pauldrons] = Of("Без наплечников|Кожаные|Стальные|Огромные|С шипами|Меховые|Эполеты|Черепа|Кристаллы|Из листьев|Один слева|С рунами|Медвежьи головы"),
            [Trait.Neck] = Of("Ничего|Шарф|Длинный шарф|Платок|Галстук|Бабочка|Амулет|Клыки|Цепь с монетой|Меховой воротник|Жабо|Светящийся кулон|Ошейник с шипами|Венок|Бусы|Медаль"),
            [Trait.Hat] = Of("Без шапки|Каска шахтёра|Помятая каска|Шлем лётчика|Железный шлем|Рыцарский шлем|Викинг|Корона|Диадема|Шляпа мага|Звездочёт|Ковбойская|Цилиндр|Котелок|Берет|Ушанка|С помпоном|Бандана|Треуголка|Капюшон|Соломенная|Колпак гнома|Поварской колпак|Феска|Тюрбан|Кепка|Кепка назад|Ночной колпак|Шутовской колпак|Ведро|Тыква|Коробка|Кастрюля|Лягушка|Венок|Лавровый венец|Волк|Медведь|Череп дракона|Самурай|Чайник|Повязка|Водолазный шлем|Торт|Сыр с мышью|С пропеллером|Ушки на ободке|Гриб|Кусочек земли|Рыба|Дымовая труба"),
            [Trait.Glasses] = Of("Ничего|Круглые очки|Квадратные очки|Тёмные очки|Защитные очки|Очки на лбу|Монокль|Повязка на глаз|Крутые очки|3D-очки|Звёзды|Сердечки|Полумаска|Чумной доктор|Платок на лице|Респиратор|Маска лисы|Маска-череп|Лупа|Полуробот|Завязанные глаза|Трубка"),
            [Trait.Cloak] = Of("Без плаща|Длинный|Короткий|На одно плечо|Рваный|С мехом|С капюшоном|Из листьев|Звёздный"),
            [Trait.CloakEmblem] = Of("Без знака|Кирка|Сердце|Череп|Солнце|Луна|Дракон|Молния|Корона|Дерево|Меч|Глаз|Гриб|Кристалл|Якорь|Волны|Крест|Молот"),
            [Trait.Back] = Of("Ничего|Рюкзак|Походный мешок|Колчан|Бочка|Корзина с рудой|Сундук|Круглый щит|Рыцарский щит|Два меча|Огромный меч|Лютня|Книга|Баллоны|Ракета|Панцирь|Удочка|Барабан|Кристаллы|Заводной ключ|Три флага|Гном в корзине|Гигантская кирка|Паровой котёл"),
            [Trait.Horns] = Of("Без рогов|Маленькие|Бараньи|Козьи|Бесёнок|Оленьи|Единорог|Бычьи|Один сломан|Кристальные|Ветки|Усики|Улитка|Корона рогов|Огненные|Носорог"),
            [Trait.Tail] = Of("Без хвоста|Кошачий|Лисий|Волчий|Драконий|Бесёнка|Ящерицы|Заячий|Олений|Павлиний|Рыбий|Крысиный|Скорпиона|Механический|Огненный|Львиный|Три лисьих|Конский|Бант"),
            [Trait.Wings] = Of("Без крыльев|Ангел|Летучая мышь|Дракон|Бабочка|Фея|Стрекоза|Ворон|Механические|Из листьев|Ледяные|Огненные|Костяные|Крохотные|Бумажные"),
            [Trait.Above] = Of("Ничего|Нимб|Тёмный нимб|Звёзды|Сердечки|Тучка|Солнце|Восклицательный знак|Вопрос|Кристалл|Ноты|Парящая корона|Книги|Черепа|Огоньки|Рыбки|Глаз|Луна|Молния|Остров"),
            [Trait.Pet] = Of("Никого|Сова|Ворон|Попугай|Крыса|Кот|Лис|Дракончик|Слизень|Гномик|Паук|Краб|Гриб|Летучая мышь|Черепаха|Цыплёнок|Уголёк|Призрак|Камушек|Голем|Змея"),
            [Trait.Trail] = Of("Ничего|Искры|Листья|Снег|Сердечки|Пузыри|Монеты|Радуга|Ноты|Дымок|Звёзды|Синие огоньки|Тёмная магия|Летучие мыши|Перья|Косточки"),
            [Trait.Voice] = Of("Обычный|Бас|Весёлый|Писклявый|Из бочки|Робот|Кот|Зомби|Птица|Мягкий|Старый гном|Молчит"),
            [Trait.Gait] = Of("Обычная|Пружинистая|Строевая|Вразвалку|Тяжёлая|Крадучись|Танцуя|Зомби|Ниндзя|Вприпрыжку"),
            [Trait.Stance] = Of("Обычная|Гордая|Руки в боки|Сутулая|Скромная|Изящная|Танец|Руки на груди|К бою|Задумчивая"),
            [Trait.Gesture] = Of("Помахать|Поклон|Танец|Смех|Хлопать|Указать|Показать силу|Присесть|Рукалицо|Честь"),
            [Trait.Flame] = Of("Обычный|Алый|Золотой|Ледяной|Зелёный|Призрачный|Лиловый|Розовый|Бирюзовый|Белый|Радужный"),
            [Trait.Backdrop] = Of("Шахта|Луг|Ночной лес|Снега|Лава|Жеода|Закат у моря|Сцена")
        };

        const string Pattern = "Без узора|Полосы|Вдоль|Тонкие полоски|Клетка|Шотландка|Горошек|Ромбы|Зигзаг|Пополам|Переход|Звёзды|Камуфляж|Заплаты|Светящиеся руны|Кирпичи|Пламя|Сердечки|Косточки|Радуга";

        static string[] Of(string names) => names.Split('|');

        public static IReadOnlyList<string> Options(Trait trait) => options[trait];

        static readonly string[] ready =
        {
            "Воин", "Лучник", "Маг", "Подрывник", "Старый шахтёр", "Рыцарь", "Капитан", "Ведьма", "Чумной доктор", "Самурай", "Король костей", "Водолаз", "Машина", "Снежная королева", "Огненный бес", "Хранитель леса", "Вампир",
            "Повар", "Шут", "Тыква", "Кто-то в коробке", "Кот", "Лиса из храма", "Король под горой", "Голем", "Зомби", "Музыкант", "Человек-птица"
        };

        public static string Ready(int number) => ready[number];

        static readonly string[] firsts =
        {
            "Гром", "Боб", "Руда", "Искра", "Тихон", "Кремень", "Ясна", "Уголёк", "Барсук", "Марта", "Фитиль", "Брокк", "Пыль", "Зоя", "Гвоздь", "Лада", "Топаз", "Скала", "Рыжик", "Ивейн", "Хлоя", "Грох", "Сова", "Пончик", "Дэн", "Кирка"
        };
        static readonly string[] lasts =
        {
            "Рудокоп", "Без Лампы", "Из Глубины", "Каменный Лоб", "Два Факела", "Тихий Шаг", "Гроза Гномов", "Не Сдаётся", "Сам Нашёл", "Ночной Копатель", "Держи Кирку", "Вечно Голоден", "Ни Шагу Назад", "Железный Зуб", "Семь Шахт", "Я Не Терялся"
        };

        /// <summary>A name by chance, never longer than a name may be.</summary>
        public static string AnyName(Random random)
        {
            for (int i = 0; i < 40; i++)
            {
                string name = firsts[random.Next(firsts.Length)] + " " + lasts[random.Next(lasts.Length)];
                if (name.Length <= Persona.LongestName) return name;
            }
            return firsts[random.Next(firsts.Length)];
        }

        static readonly (float r, float g, float b)[] flames =
        {
            (1f, 1f, 1f), (1.25f, 0.45f, 0.35f), (1.15f, 1f, 0.45f), (0.5f, 1.05f, 1.9f), (0.5f, 1.35f, 0.55f), (0.3f, 1.3f, 1.05f), (0.85f, 0.55f, 2f), (1.2f, 0.62f, 1.35f), (0.35f, 1.2f, 1.6f), (0.85f, 1.1f, 1.45f), (1f, 1f, 1f)
        };

        /// <summary>What the light of the lamp is multiplied with.</summary>
        public static UnityEngine.Color Flame(int number, float time)
        {
            if (number == 10)
            {
                UnityEngine.Color any = UnityEngine.Color.HSVToRGB(time * 0.08f % 1f, 0.65f, 1f);
                return new UnityEngine.Color(any.r * 1.2f, any.g * 1.2f, any.b * 1.7f);
            }
            var (r, g, b) = flames[number];
            return new UnityEngine.Color(r, g, b);
        }
    }
}
