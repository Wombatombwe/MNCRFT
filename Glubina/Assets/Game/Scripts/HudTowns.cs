using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>Words about towns and those who live there.</summary>
    public sealed partial class Hud
    {
        static readonly Color TownColour = new Color(0.98f, 0.8f, 0.5f);

        static readonly string[][] townNames =
        {
            new[] { "Ясенка", "Дубрава", "Медовый Луг", "Старый Брод", "Берёзовка", "Ветряки", "Каменка", "Ольхово", "Синий Дол", "Житница", "Липки", "Перепутье" },
            new[] { "Элин-Тар", "Лассирель", "Ильвендар", "Сэлтарин", "Миралин", "Аэльвен", "Тиссерель", "Лориндол", "Эверинн", "Нимлад" },
            new[] { "Кхаз-Дор", "Грумбар", "Медный Зал", "Торгрим", "Дор-Барак", "Железный Порог", "Балдрун", "Кузнецкий Кряж", "Норгхольд", "Хельмдар" },
            new[] { "Гракх", "Мор-Гаш", "Кривой Клык", "Уррук", "Чёрная Топь", "Даргуул", "Костяной Стан", "Зуг-Мар", "Ражгор", "Дымная Яма" },
            new[] { "Узел-7", "Котельная-12", "Поршень", "Депо-3", "Мазутный Стан", "Клапан-9", "Станция Искра", "Шатун-5", "Горнило-4", "Цех-21" }
        };

        static readonly string[][] folkNames =
        {
            new[] { "Мирон", "Алёна", "Гаврила", "Дарья", "Ефим", "Марфа", "Тихон", "Ульяна", "Прохор", "Злата", "Савва", "Агата", "Лука", "Варвара", "Игнат", "Стеша" },
            new[] { "Аэрин", "Силвен", "Лиран", "Таэль", "Ниэль", "Фаэлан", "Иримэ", "Келрин", "Эллисар", "Мириэн", "Талион", "Сэрин", "Айвен", "Лорэль", "Нимрин", "Хэлиан" },
            new[] { "Дурин", "Брокк", "Хильда", "Торин", "Гимра", "Балин", "Норри", "Фрида", "Двалин", "Грета", "Оин", "Борги", "Рагна", "Кили", "Труди", "Харг" },
            new[] { "Грым", "Шагра", "Урзог", "Мазга", "Болг", "Гарша", "Лугдуш", "Ротга", "Азог", "Дуфа", "Мугл", "Снага", "Кырг", "Булга", "Нарзуг", "Ишка" },
            new[] { "Болт-17", "Клёпа", "Рычаг", "Мазут", "Шестерня-4", "Поршень", "Искра", "Манометр", "Гайка-8", "Дизель", "Кардан", "Форсунка", "Сальник-2", "Маховик", "Втулка", "Стартер" }
        };

        public static string Name(Town town) => townNames[(int)town.Race][(town.Number & int.MaxValue) % townNames[(int)town.Race].Length];
        public static string Name(Dweller one) => folkNames[(int)one.Town.Race][(one.Number * 5 + (one.Town.Number & 1023)) % 16];

        /// <summary>A people, as "a town of ...".</summary>
        public static string Of(Race race) => race switch
        {
            Race.Human => "людей", Race.Elf => "эльфов", Race.Dwarf => "гномов", Race.Orc => "орков", _ => "механизмов"
        };

        static string Size(Town town) => town.State == TownState.Left ? "Покинутое поселение" : town.Level >= 3 ? "Город" : town.Level == 2 ? "Посёлок" : "Деревня";

        /// <summary>What kind of place it is, as "Город гномов Кхаз-Дор".</summary>
        public static string Title(Town town) => $"{Size(town)} {Of(town.Race)} «{Name(town)}»";

        public static string Name(Race race, Calling calling)
        {
            bool machine = race == Race.Machine;
            switch (calling)
            {
                case Calling.Builder: return machine ? "сборщик" : "строитель";
                case Calling.Farmer: return machine ? "качает топливо" : race == Race.Elf ? "садовник" : "фермер";
                case Calling.Woodcutter: return machine ? "пильщик" : "лесоруб";
                case Calling.Miner: return machine ? "бурильщик" : "рудокоп";
                case Calling.Carrier: return machine ? "погрузчик" : "носильщик";
                case Calling.Smith: return machine ? "механик" : "кузнец";
                case Calling.Guard: return machine ? "караульный" : "страж";
                default: return machine ? "разливает масло" : "трактирщик";
            }
        }

        public static string Name(Race race, HouseKind kind)
        {
            bool machine = race == Race.Machine;
            switch (kind)
            {
                case HouseKind.Hall: return race == Race.Orc ? "шатёр вождя" : machine ? "главный цех" : race == Race.Elf ? "чертог" : race == Race.Dwarf ? "тронный зал" : "ратуша";
                case HouseKind.Home: return machine ? "ангар" : race == Race.Orc ? "хижина" : "дом";
                case HouseKind.Farm: return machine ? "нефтяная вышка" : race == Race.Elf ? "сад" : "ферма";
                case HouseKind.Woodyard: return machine ? "пилорама" : "двор лесорубов";
                case HouseKind.Mine: return machine ? "буровая" : "шахта";
                case HouseKind.Store: return "склад";
                case HouseKind.Yard: return machine ? "сборочный двор" : "двор строителей";
                case HouseKind.Forge: return machine ? "литейная" : "кузница";
                case HouseKind.Barracks: return machine ? "караульный пост" : "казарма";
                default: return machine ? "маслянка" : "таверна";
            }
        }

        public static string Name(Race race, Good good) => good switch
        {
            Good.Food => race == Race.Machine ? "топливо" : "еда", Good.Wood => "дерево", Good.Stone => "камень", Good.Metal => "металл", _ => "инструменты"
        };

        /// <summary>The same, as "short of ...".</summary>
        public static string Short(Race race, Good good) => good switch
        {
            Good.Food => race == Race.Machine ? "топлива" : "еды", Good.Wood => "дерева", Good.Stone => "камня", Good.Metal => "металла", _ => "инструментов"
        };

        static string Level(int level) => level == 1 ? "" : level == 2 ? ", второй уровень" : ", третий уровень";

        /// <summary>How they greet someone.</summary>
        public static string Says(Dweller one)
        {
            Town town = one.Town;
            if (town.State == TownState.Leaving) return town.Race == Race.Machine ? "«Ресурс исчерпан. Снимаемся с места.»" : "«Уходим. Здесь нам больше не прокормиться.»";
            if (town.Hungry) return town.Race == Race.Machine ? "«Баки пусты. Топливо, срочно.»" : "«В котлах пусто. Помоги едой, если есть чем.»";
            if (town.Own)
                return town.Race switch
                {
                    Race.Elf => "«Корни держат крепко. Что посадим дальше?»", Race.Dwarf => "«Кладём камень к камню, старшой. Что ещё?»", Race.Orc => "«Вождь! Говори, что делать.»",
                    Race.Machine => "«Начальник смены опознан. Жду наряд.»", _ => "«Доброго дня! Работа кипит. Что прикажешь?»"
                };
            bool friend = town.Goodwill >= 8f;
            switch (town.Race)
            {
                case Race.Elf: return friend ? "«Лес помнит твою доброту.»" : "«Ступай мягко, чужак. Здесь растёт не только трава.»";
                case Race.Dwarf: return friend ? "«А, свой! Заходи, эль ещё не остыл.»" : "«Руками ничего не трогай. А поговорить можно.»";
                case Race.Orc: return friend ? "«Ты сильный. И не жадный. Хорошо.»" : "«Чего надо? Говори быстро.»";
                case Race.Machine: return friend ? "«Опознан: союзник. Давление в норме.»" : "«Стой. Дыхание, пульс... Мягкий. Проходи.»";
                default: return friend ? "«Рады тебе, как родне!»" : "«Здравствуй, путник. Издалека?»";
            }
        }

        /// <summary>How the town is doing, in a few lines.</summary>
        public static string State(Town town)
        {
            string works = town.State == TownState.Leaving ? "Собирают вещи и скоро уйдут"
                : town.Work is House house ? $"{(house.Level == 0 ? "Строится" : "Перестраивается")}: {Name(town.Race, house.Kind)}{Level(house.Target)}, готово {Mathf.Clamp((int)(house.Done * 100f), 0, 99)}%"
                : town.Lacks is Good lack ? $"Стройка стоит: не хватает {Short(town.Race, lack)}" : "Пока ничего не строят";
            return $"Жителей: {town.People} из {town.Room}   Построек: {town.Houses.Count}\n{works}";
        }

        /// <summary>What is told of a town, or null.</summary>
        public static string Tell(TownNews what, Town town, Town other)
        {
            string title = Title(town);
            if (town.Own)
                switch (what)
                {
                    case TownNews.Built: return town.Finished is House done ? $"«{Name(town)}»: {(done.Level == 1 ? "готова новая постройка" : "улучшение закончено")} — {Name(town.Race, done.Kind)}" : null;
                    case TownNews.Grown: return $"«{Name(town)}»: новый житель, теперь их {town.People}";
                    case TownNews.Hungry: return $"«{Name(town)}»: {(town.Race == Race.Machine ? "кончилось топливо" : "голод")}. T — отдать припасы";
                    case TownNews.Raided: return $"«{Name(town)}»: набег! Часть припасов потеряна. Поможет {Name(town.Race, HouseKind.Barracks)}";
                }
            switch (what)
            {
                case TownNews.Met:
                    return town.State == TownState.Left ? title + ": здесь больше никто не живёт" : title + ": поговори с жителями, клавиша E";
                case TownNews.Raided: return title + ": набег! Часть припасов потеряна";
                case TownNews.Held: return title + ": стражи отбили набег";
                case TownNews.Hungry: return title + (town.Race == Race.Machine ? ": кончилось топливо" : ": голод");
                case TownNews.Leaves: return title + ": жители собираются и уходят искать новое место";
                case TownNews.Moved: return $"Жители «{Name(town)}» нашли новое место. Теперь это «{Name(other)}»";
                case TownNews.Founded: return $"{title}: часть жителей ушла и основала «{Name(other)}»";
                default: return null;
            }
        }

        /// <summary>Points to the nearest town the player has not been to.</summary>
        void LeadToTown(World world, Body body, float yaw)
        {
            if (world.Towns == null || body.Feet.Y < Generator.Ground(world) - 6 || world.Towns.At(body.Feet) != null) return;
            Cell feet = body.Feet;
            Town town = world.Towns.Nearest(feet, t => t.State != TownState.Left && Mathf.Abs(t.Site.Cell.X - feet.X) < TownFelt && Mathf.Abs(t.Site.Cell.Z - feet.Z) < TownFelt);
            if (town == null) return;
            Ui.Draw(siteMark, "town");
            siteMark.enabled = nearby.enabled = true;
            siteMark.color = nearby.color = TownColour;
            Lead(town.Met ? Name(town) : "Дым над крышами", town.Site.Cell, body, yaw);
        }

        /// <summary>Towns are rare, so their smoke is seen from far away.</summary>
        const float TownFelt = 900f;
    }
}
