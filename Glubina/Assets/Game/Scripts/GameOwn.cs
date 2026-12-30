using System;
using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Glubina
{
    /// <summary>The settlement of the player: its screens, and the choice of a place for a new house.</summary>
    public sealed partial class Game
    {
        enum OwnPage { None, Main, Found, Build, Houses, House, Store, Work }

        const float PlaceReach = 48f, PlaceAhead = 20f, PlaceNear = 14f;

        OwnPage page;
        int line;
        House shownHouse;
        string shownNote = "";
        bool sureToRemove;
        /// <summary>What each line of the page does: to choose it, or to turn its value.</summary>
        readonly List<(Row row, Action choose, Action<int> turn)> lines = new List<(Row, Action, Action<int>)>();

        PlanView plan;
        bool placing;
        HouseKind placed;
        Race placedRace;
        int placedTurn;
        Cell placedAt;
        Obstacle obstacle;
        float lookAgain;

        /// <summary>For tests: whether a place is being chosen, and whether the one shown would do.</summary>
        internal bool Placing => placing;
        internal bool Fits => placing && obstacle == Obstacle.None;

        Towns Lands => run.World.Towns;
        Town OwnTown => run.World.Towns?.Own;

        // ---- Pages

        /// <summary>Opens what there is to decide in the own settlement, or the question who shall found it.</summary>
        void OpenOwn(string note = "")
        {
            if (Lands == null)
            {
                hud.Say("В этом старом мире поселение не основать. Нужен новый", 4f);
                return;
            }
            StopPlacing();
            Pause(true);
            line = 0;
            ShowPage(OwnTown == null ? OwnPage.Found : OwnPage.Main, note);
        }

        void ShowPage(OwnPage next, string note = "")
        {
            if (next != page)
            {
                line = 0;
                sureToRemove = false;
            }
            page = next;
            shownNote = note;
            lines.Clear();
            Town town = OwnTown;
            string title = town == null ? "Своё поселение" : Hud.Title(town), text = "", way = "Выбрать";
            switch (page)
            {
                case OwnPage.Found:
                    text = "Кого позвать? Дар ты отдаёшь сразу, а место для ратуши выберешь сам.\nЛюди придут и так, остальные — только если ты уже бывал у их народа.";
                    way = "Позвать";
                    foreach (Race race in (Race[])Enum.GetValues(typeof(Race))) FoundLine(race);
                    break;
                case OwnPage.Main:
                    text = Hud.State(town);
                    AddLine("build", "Построить", "Выбрать дом и показать, где ему стоять", $"{town.Houses.Count} из {town.MostHouses}", () => ShowPage(OwnPage.Build));
                    AddLine("town", "Постройки", "Улучшить, починить или снести", "", () => ShowPage(OwnPage.Houses));
                    AddLine("stock", "Склад", "Отдать припасы строителям или взять себе", "", () => ShowPage(OwnPage.Store));
                    AddLine("tools", "Работа", "Чем жителям заняться в первую очередь", "", () => ShowPage(OwnPage.Work));
                    break;
                case OwnPage.Build:
                    text = town.Houses.Count >= town.MostHouses ? "Больше домов пока нельзя. Сначала подними уровень: " + Hud.Name(town.Race, HouseKind.Hall) : $"На складе: {Hud.Price(town.Race, (town.Stock(Good.Wood), town.Stock(Good.Stone), town.Stock(Good.Metal)))}";
                    way = "Выбрать место";
                    foreach (HouseKind kind in (HouseKind[])Enum.GetValues(typeof(HouseKind)))
                    {
                        if (kind == HouseKind.Hall) continue;
                        HouseKind chosen = kind;
                        AddLine(Hud.Glyph(kind), Hud.Big(Hud.Name(town.Race, kind)), Hud.About(town.Race, kind), Hud.Price(town.Race, town.Price(kind, 1)), () => StartPlacing(town.Race, chosen), town.LackFor(kind, 1) == null);
                    }
                    break;
                case OwnPage.Houses:
                    text = Hud.State(town);
                    foreach (House house in town.Houses)
                    {
                        House chosen = house;
                        AddLine(Hud.Glyph(house.Kind), Hud.Big(Hud.Name(town.Race, house.Kind)), Hud.State(town, house, Lands.Missing(house)), house.Level == 0 ? "" : $"Уровень {house.Level}", () =>
                        {
                            shownHouse = chosen;
                            ShowPage(OwnPage.House, Lands.CanWalk(chosen, town.Houses[0]) || !run.World.Has(player.Feet.X >> 4, player.Feet.Z >> 4) ? "" : "Сюда нет дороги: нужен мост или ровный путь");
                        });
                    }
                    break;
                case OwnPage.House:
                    HouseLines(town, shownHouse);
                    title = Hud.Big(Hud.Name(town.Race, shownHouse.Kind));
                    text = Hud.State(town, shownHouse, Lands.Missing(shownHouse));
                    break;
                case OwnPage.Store:
                    text = $"Помещается по {town.StoreRoom}. Больше влезет, если построить {(town.Race == Race.Machine ? "ещё один склад" : "склад")}";
                    way = "Отдать 16";
                    foreach (Good good in Givable)
                    {
                        Good chosen = good;
                        int has = Lands.Offer(town, run, good);
                        AddLine(Glyph(good), Hud.Big(Hud.Name(town.Race, good)), $"На складе {town.Stock(good)}. У тебя {has}" + (town.Lacks == good || good == Good.Food && town.Hungry ? ". Сейчас нужнее всего" : ""), "‹ Взять   Отдать ›", () => Carry(chosen, 1), by => Carry(chosen, by));
                    }
                    break;
                case OwnPage.Work:
                    text = $"Жителей: {town.People}. Если рук не хватает, сначала займут места, где важнее";
                    way = "Сменить";
                    foreach (HouseKind kind in (HouseKind[])Enum.GetValues(typeof(HouseKind)))
                    {
                        int jobs = town.Jobs(kind);
                        if (jobs == 0) continue;
                        HouseKind chosen = kind;
                        AddLine(Hud.Glyph(kind), Hud.Big(Hud.Name(town.Race, kind)), $"Заняты {town.Workers(kind)} из {jobs}", $"‹ {(town.Zeal(kind) == 0 ? "Не нужны" : town.Zeal(kind) == 1 ? "Обычно" : "Важно")} ›", () => Urge(chosen, 1, true), by => Urge(chosen, by, false));
                    }
                    break;
            }
            line = Mathf.Clamp(line, 0, Mathf.Max(0, lines.Count - 1));
            Draw(title, text, way);
        }

        string drawnTitle, drawnText, drawnWay;

        void Draw(string title, string text, string way)
        {
            (drawnTitle, drawnText, drawnWay) = (title, text, way);
            var rows = new Row[lines.Count];
            for (int i = 0; i < rows.Length; i++) rows[i] = lines[i].row;
            hud.ShowRows(title, text, rows, line, shownNote, new[] { new Press(Key.Enter, "Enter", way), new Press(Key.Escape, "Esc", page == OwnPage.Main || page == OwnPage.Found ? "Закрыть" : "Назад") });
        }

        void AddLine(string glyph, string title, string text, string value, Action choose, bool open = true) => lines.Add((new Row(glyph, title, text, value, open), choose, null));
        void AddLine(string glyph, string title, string text, string value, Action choose, Action<int> turn) => lines.Add((new Row(glyph, title, text, value, true), choose, turn));

        void FoundLine(Race race)
        {
            bool known = Lands.WouldCome(race);
            string text = "";
            foreach (var (good, count) in Towns.Dowry) text += (text == "" ? "" : ", ") + $"{Hud.Name(race, good)} {Mathf.Min(count, Lands.Bring(run, race, good))}/{count}";
            bool can = Lands.CanFound(run, race);
            AddLine(Hud.Glyph(race), Hud.Big(Hud.Many(race)), known ? "Нужно: " + text : "Сначала найди их поселение", !known ? "Не знакомы" : can ? "Готовы прийти" : "Не хватает", () =>
            {
                if (can)
                {
                    StartPlacing(race, HouseKind.Hall);
                    return;
                }
                sounds.Play("deny");
                ShowPage(page, known ? "Собери дар: дерево и камень любые, а еда — ягоды, грибы или мясо" : "Дым над крышами на компасе ведёт к чужим поселениям");
            }, can);
        }

        void HouseLines(Town town, House house)
        {
            if (town.CanGrow(house))
                AddLine("build", $"Улучшить до уровня {house.Level + 1}", house.Kind == HouseKind.Hall ? "Больше домов, и они смогут расти дальше" : Hud.About(town.Race, house.Kind), Hud.Price(town.Race, town.Price(house.Kind, house.Level + 1)), () =>
                {
                    town.Grow(house);
                    sounds.Play("craft");
                    ShowPage(OwnPage.House, town.LackFor(house.Kind, house.Ordered) == null ? "Строители скоро начнут" : "Начнут, когда хватит припасов");
                });
            int missing = Lands.Missing(house);
            if (missing > 0)
            {
                int price = Towns.RepairPrice(missing);
                AddLine("tools", "Починить", $"Сломано блоков: {missing}", Hud.Price(town.Race, (price, price, 0)), () =>
                {
                    Repair done = Lands.Mend(house);
                    sounds.Play(done == Repair.Done ? "craft" : "deny");
                    ShowPage(OwnPage.House, done == Repair.Done ? "Как новый" : done == Repair.NoStock ? "На складе не хватает припасов" : "Подойди ближе к дому");
                });
            }
            if (house.Kind != HouseKind.Hall)
                AddLine("leave", house.Level == 0 && house.Target == 0 ? "Отменить стройку" : sureToRemove ? "Точно снести?" : "Снести", house.Level == 0 && house.Target == 0 ? "Место снова станет свободным" : "Половина припасов вернётся на склад", "", () =>
                {
                    if (!sureToRemove && (house.Level > 0 || house.Target > 0))
                    {
                        sureToRemove = true;
                        ShowPage(OwnPage.House, "Выбери ещё раз, чтобы снести");
                        return;
                    }
                    if (Lands.Remove(house))
                    {
                        sounds.Play("break");
                        ShowPage(OwnPage.Houses, "Готово");
                        return;
                    }
                    sounds.Play("deny");
                    ShowPage(OwnPage.House, "Подойди ближе к дому");
                });
            if (lines.Count == 0) AddLine("town", "Пока всё", house.Level == Peoples.HighestLevel ? "Лучше уже не сделать" : house.Level == 0 ? "Сначала пусть достроят" : "Улучшение уже заказано", "", () => ShowPage(OwnPage.Houses));
        }

        void Carry(Good good, int by)
        {
            int some = by > 0 ? Lands.Give(OwnTown, run, good) : Lands.Draw(run, good);
            sounds.Play(some > 0 ? "coins" : "deny");
            ShowPage(OwnPage.Store, some > 0 ? by > 0 ? $"Отдано: {some}" : $"Взято: {Hud.Name(Towns.ThingOf(OwnTown.Race, good), some)}"
                : by < 0 ? "На складе пусто" : OwnTown.Stock(good) >= OwnTown.StoreRoom ? "Больше не помещается" : "У тебя этого нет");
        }

        void Urge(HouseKind kind, int by, bool round)
        {
            int zeal = OwnTown.Zeal(kind) + by;
            OwnTown.SetZeal(kind, round && zeal > 2 ? 0 : zeal);
            sounds.Play("place", null, 0.4f);
            ShowPage(OwnPage.Work);
        }

        /// <summary>Reads the keys and the mouse while a page is open.</summary>
        void UseOwn(Keyboard keys)
        {
            if (Pressed(keys, Key.Escape) || keys.tKey.wasPressedThisFrame)
            {
                if (page == OwnPage.Main || page == OwnPage.Found || keys.tKey.wasPressedThisFrame) LeaveOwn();
                else ShowPage(page == OwnPage.House ? OwnPage.Houses : OwnPage.Main);
                return;
            }
            if (lines.Count == 0) return;
            int before = line;
            if (keys.downArrowKey.wasPressedThisFrame) line = (line + 1) % lines.Count;
            if (keys.upArrowKey.wasPressedThisFrame) line = (line + lines.Count - 1) % lines.Count;
            int by = (keys.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (keys.leftArrowKey.wasPressedThisFrame ? 1 : 0);
            bool choose = Pressed(keys, Key.Enter);
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel != 0f) line = Mathf.Clamp(line + (wheel > 0f ? -1 : 1), 0, lines.Count - 1);
                Vector2 point = mouse.position.ReadValue();
                int under = hud.RowAt(point);
                bool click = mouse.leftButton.wasPressedThisFrame;
                if (under >= 0 && (click || mouse.delta.ReadValue() != Vector2.zero)) line = under;
                if (under >= 0 && click)
                {
                    if (lines[line].turn != null) by = hud.SideOfValue(under, point);
                    else choose = true;
                }
            }
            if (choose) lines[line].choose();
            else if (by != 0 && lines[line].turn != null) lines[line].turn(by);
            else if (line != before) Draw(drawnTitle, drawnText, drawnWay);
        }

        void LeaveOwn()
        {
            page = OwnPage.None;
            Pause(false);
        }

        // ---- A place for a house

        void StartPlacing(Race race, HouseKind kind)
        {
            Town town = OwnTown;
            if (town != null && town.Houses.Count >= town.MostHouses)
            {
                sounds.Play("deny");
                ShowPage(page, "Больше домов пока нельзя. Сначала подними уровень: " + Hud.Name(town.Race, HouseKind.Hall));
                return;
            }
            if (player.Feet.Y < run.World.Land.Camp.Y - 60 || skyView.Open < 1f)
            {
                sounds.Play("deny");
                ShowPage(page, "Строить можно только под открытым небом. Выйди наружу");
                return;
            }
            LeaveOwn();
            placing = player.HandsBusy = true;
            (placedRace, placed) = (race, kind);
            // The door looks at the player at first.
            placedTurn = Facing();
            lookAgain = 0f;
            Reshape();
        }

        int Facing()
        {
            Vector3 back = Quaternion.Euler(0f, player.Yaw, 0f) * Vector3.back;
            int best = 0;
            float most = -2f;
            for (int i = 0; i < 4; i++)
            {
                var (x, z) = TownSite.Front(i);
                float like = back.x * x + back.z * z;
                if (like > most) (most, best) = (like, i);
            }
            return best;
        }

        void Reshape()
        {
            if (!plan) plan = new GameObject("Plan").AddComponent<PlanView>();
            plan.Shape(Lands.Sketch(placedRace, placed, placedTurn), placedTurn);
        }

        void StopPlacing()
        {
            if (!placing) return;
            placing = false;
            plan.Hide();
        }

        /// <summary>The click that has chosen a place must not strike or dig as well.</summary>
        void FreeHands(Mouse mouse)
        {
            if (!placing && player.HandsBusy && (mouse == null || !mouse.leftButton.isPressed && !mouse.rightButton.isPressed)) player.HandsBusy = false;
        }

        void Place(Keyboard keys, Mouse mouse, float seconds)
        {
            // What the player has pointed at, or some way ahead when that is only the sky.
            Vector3 from = Eye, along = Quaternion.Euler(player.Pitch, player.Yaw, 0f) * Vector3.forward;
            var flat = new Vector3(along.x, 0f, along.z);
            flat = flat.sqrMagnitude < 0.01f ? Vector3.forward : flat.normalized;
            Vector3 there = from + flat * PlaceAhead;
            if (Glubina.Core.Sight.Find(run.World, from.x, from.y, from.z, along.x, along.y, along.z, PlaceReach, out Aim aim)) there = new Vector3(aim.Hit.X + 0.5f, 0f, aim.Hit.Z + 0.5f);
            // Never so near that one would stand in it: then one could not see it.
            float away = new Vector2(there.x - from.x, there.z - from.z).magnitude;
            if (away < PlaceNear) there = from + flat * PlaceNear;
            var at = new Cell(Mathf.FloorToInt(there.x), 0, Mathf.FloorToInt(there.z));
            lookAgain -= seconds;
            if (at.X != placedAt.X || at.Z != placedAt.Z || lookAgain <= 0f)
            {
                obstacle = Lands.Look(at.X, at.Z, out placedAt);
                lookAgain = 0.3f;
            }
            if (obstacle != Obstacle.Edge) plan.Put(placedAt, obstacle == Obstacle.None);
            float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            if (keys.rKey.wasPressedThisFrame || wheel != 0f)
            {
                placedTurn = placedTurn + (wheel < 0f ? 3 : 1) & 3;
                Reshape();
                sounds.Play("place", null, 0.4f);
            }
            if (mouse == null) return;
            if (mouse.rightButton.wasPressedThisFrame) StopPlacing();
            else if (mouse.leftButton.wasPressedThisFrame) Settle();
        }

        void Settle()
        {
            if (obstacle != Obstacle.None)
            {
                sounds.Play("deny");
                return;
            }
            if (placed == HouseKind.Hall)
            {
                Town town = Lands.Found(run, placedRace, placedAt, placedTurn);
                if (town == null)
                {
                    sounds.Play("deny");
                    return;
                }
                sounds.Play("unlock");
                hud.Say($"Основано поселение {Hud.Of(town.Race)} «{Hud.Name(town)}». Первая постройка: {Hud.Name(town.Race, HouseKind.Hall)}. T — управлять", 8f);
            }
            else
            {
                House house = Lands.Order(placed, placedAt, placedTurn);
                if (house == null)
                {
                    sounds.Play("deny");
                    return;
                }
                sounds.Play("craft");
                hud.Say(Hud.Big(Hud.Name(placedRace, placed)) + (OwnTown.LackFor(placed, 1) is Good lack ? $": начнут, когда на складе хватит {Hud.Short(placedRace, lack)}" : ": строители скоро начнут"), 4f);
            }
            StopPlacing();
            Push();
        }

        /// <summary>Nobody is left standing in the ground that has been raised.</summary>
        void Push()
        {
            for (int i = 0; i < 12 && (run.World.IsSolid(player.Body.Feet) || run.World.IsSolid(player.Body.Feet.Up)); i++)
                player.Body.MoveTo(new Cell(player.Body.Feet.X, player.Body.Feet.Y + 1, player.Body.Feet.Z));
        }

        string PlacingWords() => (obstacle == Obstacle.None ? "ЛКМ — строить здесь" : Hud.Name(obstacle)) + "    R — повернуть    ПКМ — отмена";
    }
}
