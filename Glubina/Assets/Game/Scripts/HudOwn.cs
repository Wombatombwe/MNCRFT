using Glubina.Core;

namespace Glubina
{
    /// <summary>Words about the settlement of the player.</summary>
    public sealed partial class Hud
    {
        /// <summary>The same with a capital letter.</summary>
        public static string Big(string words) => words == "" ? words : char.ToUpper(words[0]) + words.Substring(1);

        public static string Many(Race race) => race switch
        {
            Race.Human => "люди", Race.Elf => "эльфы", Race.Dwarf => "гномы", Race.Orc => "орки", _ => "механизмы"
        };

        public static string Glyph(Race race) => race switch
        {
            Race.Human => "figure", Race.Elf => "archer", Race.Dwarf => "gnome", Race.Orc => "strength", _ => "machines"
        };

        public static string Glyph(HouseKind kind) => kind switch
        {
            HouseKind.Hall => "town", HouseKind.Home => "home", HouseKind.Farm => "food", HouseKind.Woodyard => "supplies", HouseKind.Mine => "miner",
            HouseKind.Store => "stock", HouseKind.Yard => "build", HouseKind.Forge => "hammer", HouseKind.Barracks => "guard", _ => "cook"
        };

        public static string About(Race race, HouseKind kind)
        {
            bool machine = race == Race.Machine;
            switch (kind)
            {
                case HouseKind.Hall: return "Сердце поселения. От неё зависит, сколько домов можно поставить";
                case HouseKind.Home: return "Место ещё для троих за каждый уровень";
                case HouseKind.Farm: return machine ? "Двое качают топливо" : "Двое растят еду";
                case HouseKind.Woodyard: return "Приносит дерево";
                case HouseKind.Mine: return "Приносит камень и металл";
                case HouseKind.Store: return "На складе помещается больше";
                case HouseKind.Yard: return "Ещё один строитель: стройка идёт быстрее";
                case HouseKind.Forge: return "Делает инструменты из металла, с ними строят быстрее";
                case HouseKind.Barracks: return "Стражи отбивают набеги и стреляют по врагам";
                default: return "Новые жители приходят охотнее";
            }
        }

        /// <summary>What something costs, as "дерево 14, камень 10".</summary>
        public static string Price(Race race, (int wood, int stone, int metal) price)
        {
            string words = $"дерево {price.wood}, камень {price.stone}";
            return price.metal > 0 ? words + $", металл {price.metal}" : words;
        }

        /// <summary>How a house is doing.</summary>
        public static string State(Town town, House house, int missing)
        {
            if (house.Target > 0) return $"{(house.Level == 0 ? "Строится" : "Перестраивается")}, готово {UnityEngine.Mathf.Clamp((int)(house.Done * 100f), 0, 99)}%";
            if (house.Ordered > 0)
                return (house.Level == 0 ? "Ждёт стройки" : $"Ждёт улучшения до уровня {house.Ordered}") + (town.LackFor(house.Kind, house.Ordered) is Good lack ? $": не хватает {Short(town.Race, lack)}" : "");
            if (missing > 0) return $"Повреждён, сломано блоков: {missing}";
            int jobs = town.Jobs(house.Kind);
            return jobs > 0 ? $"Стоит. Всего работают {town.Workers(house.Kind)} из {jobs}" : "Стоит";
        }

        public static string Name(Obstacle obstacle) => obstacle switch
        {
            Obstacle.Water => "Здесь вода", Obstacle.Steep => "Слишком крутой склон", Obstacle.House => "Слишком близко к другому дому", Obstacle.Thing => "Здесь уже что-то построено",
            Obstacle.Neighbours => "Здесь чужая земля", Obstacle.Far => "Слишком далеко от ратуши", Obstacle.Edge => "Туда не видно", Obstacle.Many => "Больше домов пока нельзя", _ => ""
        };
    }
}
