using System.Collections.Generic;
using Glubina.Core;

namespace Glubina
{
    // What tools and weapons are called and what they do.
    public sealed partial class Hud
    {
        /// <summary>The gender: he, she, it, they.</summary>
        static readonly (string name, char kind, string text)[] ArmNames =
        {
            ("кирка", 'ж', "Берёт породу, руду и камень"),
            ("топорик", 'м', "Дерево рубит втрое быстрее, да и пням от него плохо"),
            ("лопата", 'ж', "Землю, песок и снег снимает втрое быстрее"),
            ("кувалда", 'ж', "Медленная, зато ломает сразу 3×3 блока"),
            ("бур", 'м', "Сверлит без остановки и очень быстро, но пьёт масло из лампы"),
            ("серп", 'м', "Срезает сразу всю зелень вокруг"),
            ("кинжал", 'м', "Частые уколы. Удар в спину или по спящему — в 2,5 раза больнее"),
            ("меч", 'м', "Три разных удара подряд, задевает всех впереди"),
            ("сабля", 'ж', "Каждый третий удар, с оборотом, — двойной"),
            ("рапира", 'ж', "Длинный быстрый укол по одному врагу. Находит щели в любом панцире"),
            ("двуручный меч", 'м', "Огромные круги: задевает всех, кто рядом"),
            ("секира", 'ж', "Два лезвия. Разбивает щиты с одного удара"),
            ("булава", 'ж', "Оглушает: враг не сразу ударит в ответ"),
            ("боевой молот", 'м', "Самый тяжёлый удар. Отбрасывает и крушит каменных врагов"),
            ("цеп", 'м', "Шар на цепи летит по дуге, и щиты с панцирями не спасают"),
            ("копьё", 'с', "Достаёт дальше всех, пока враг ещё не дотянулся"),
            ("алебарда", 'ж', "Рубит, колет и цепляет крюком. Длинная и тяжёлая"),
            ("коса", 'ж', "Косит всех кругом и возвращает немного здоровья за каждого"),
            ("когти", 'о', "По одному на руку. Чем дольше бьёшь без остановки, тем больнее"),
            ("кнут", 'м', "Щёлкает на шесть шагов и подтягивает врага к тебе"),
            ("лук", 'м', "Стреляет часто, стрела летит по дуге"),
            ("длинный лук", 'м', "Долго натягивается, зато стрела летит далеко и пробивает насквозь"),
            ("арбалет", 'м', "Сильный пробивающий выстрел, потом долго взводить"),
            ("скорострельный арбалет", 'м', "Восемь болтов подряд, потом новый короб"),
            ("праща", 'ж', "Камень сбивает врага с толку, а каменных врагов просто крошит"),
            ("метательные ножи", 'о', "Летят один за другим"),
            ("дротик", 'м', "Тяжёлый бросок, пробивает двоих"),
            ("бумеранг", 'м', "Бьёт всех на пути туда и ещё раз на пути обратно"),
            ("пистолет", 'м', "Один меткий выстрел. Громко: в глубине это слышат"),
            ("револьвер", 'м', "Шесть быстрых выстрелов, потом перезарядка"),
            ("мушкет", 'м', "Страшный выстрел издалека, пробивает троих. Очень долго заряжать"),
            ("мушкетон", 'м', "Сноп из восьми дробин. Вблизи не устоит никто"),
            ("ручная мортира", 'ж', "Снаряд летит навесом и рвётся среди врагов"),
            ("огнемёт", 'м', "Струя огня на шесть шагов. Пьёт масло из лампы и поджигает газ"),
            ("бомбы", 'о', "Рвутся среди врагов, взрыв достаёт всех рядом"),
            ("посох", 'м', "Заряды бьют всех рядом с целью и тратят немного масла"),
            ("жезл", 'м', "Быстрые искры почти без масла"),
            ("мотыга", 'ж', "ПКМ по траве или земле — вспахать. Держи, чтобы пахать дальше")
        };

        static readonly string[] OreStems = { "каменн", "медн", "золот", "железн", "кристальн", "базальтов" };

        /// <summary>What an ore gives to a weapon.</summary>
        static readonly string[] OreGifts =
        {
            "", "Каждый четвёртый удар бьёт молнией и в соседа", "Бьёт почти на треть чаще", "Отбрасывает сильнее", "Морозит: враг едва идёт", "Поджигает"
        };

        public static string Name(Ore ore) => ore switch { Ore.Stone => "Камень", Ore.Copper => "Медь", Ore.Gold => "Золото", Ore.Iron => "Железо", Ore.Crystal => "Кристалл", _ => "Базальт" };

        public static string Gift(Ore ore) => ore == Ore.Stone ? "Простой и всегда под рукой" : OreGifts[(int)ore];

        public static string Name(ArmKind kind, Ore ore)
        {
            var (name, gender, _) = ArmNames[(int)kind];
            string end = gender == 'м' ? ore == Ore.Gold ? "ой" : "ый" : gender == 'ж' ? "ая" : gender == 'с' ? "ое" : "ые", word = OreStems[(int)ore];
            return char.ToUpperInvariant(word[0]) + word.Substring(1) + end + " " + name;
        }

        /// <summary>The same without what it is made of.</summary>
        public static string Name(ArmKind kind)
        {
            string name = ArmNames[(int)kind].name;
            return char.ToUpperInvariant(name[0]) + name.Substring(1);
        }

        public static string About(ArmKind kind) => ArmNames[(int)kind].text;

        /// <summary>Everything worth knowing before it is made.</summary>
        static (string title, string text) Describe(Arm arm, Run run, Siege siege)
        {
            var lines = new List<string> { About(arm.Kind) };
            if (arm.Group == ArmGroup.Tool)
            {
                if (arm.Kind == ArmKind.Pick || arm.Kind == ArmKind.Sledge || arm.Kind == ArmKind.Drill)
                    lines.Add(Arms.Tier(arm.Ore) == 0 ? "Возьмёт камень, уголь и железо" : Arms.Tier(arm.Ore) == 1 ? "Возьмёт и сланец с кристаллами" : "Возьмёт любую породу, даже базальт");
                return (Name(arm.Kind, arm.Ore), string.Join("\n", lines));
            }
            if (OreGifts[(int)arm.Ore] != "") lines.Add(OreGifts[(int)arm.Ore]);
            if (siege != null)
            {
                string shots = arm.Kind == ArmKind.Blunderbuss ? "×8" : "", trade = Arms.TradeOf(arm.Kind) == run.Hero ? " (твоё ремесло: +20%)" : "";
                lines.Add($"Урон {siege.DamageOf(arm):0.#}{shots}{trade}");
            }
            return (Name(arm.Kind, arm.Ore), string.Join("\n", lines));
        }

        /// <summary>For what depends on perks; set when a run begins.</summary>
        internal static Siege Fights;
    }
}
