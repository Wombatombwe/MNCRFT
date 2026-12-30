using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>The player among the peoples of the land.</summary>
    public sealed partial class Game
    {
        static readonly Good[] Givable = { Good.Food, Good.Wood, Good.Stone, Good.Metal };

        Dweller Local()
        {
            if (run.World.Towns == null) return null;
            Vector3 from = Eye, along = Quaternion.Euler(player.Pitch, player.Yaw, 0f) * Vector3.forward;
            return run.World.Towns.Ahead(from.x, from.y, from.z, along.x, along.y, along.z);
        }

        void HearOfTowns()
        {
            if (run.World.Towns == null) return;
            foreach (var (what, town, other) in run.World.Towns.News)
            {
                // In a fight there are other things to listen to, and what is only built is seen on the spot.
                if (siege.Attacked && what != TownNews.Raided) continue;
                string told = Hud.Tell(what, town, other);
                if (what == TownNews.Built && !town.Own && run.World.Towns.At(player.Feet) == town)
                {
                    sounds.Play("craft", null, 0.6f);
                    hud.Say($"«{Hud.Name(town)}»: стройка закончена", 3f);
                }
                if (told == null) continue;
                if (what == TownNews.Raided) sounds.Play("ambush", null, 0.5f);
                hud.Say(told, 6f);
            }
        }

        void TalkTo(Dweller one, string note = "")
        {
            Town town = one.Town;
            Towns towns = run.World.Towns;
            towns.Greet(one, player.Body);
            if (town.Own)
            {
                OpenOwn($"{Hud.Name(one)}, {Hud.Name(town.Race, one.Calling)}: {Hud.Says(one)}");
                return;
            }
            string words = $"{Hud.Name(one)}, {Hud.Name(town.Race, one.Calling)}: {(note != "" ? note : Hud.Says(one))}\n{Hud.State(town)}";
            Pause(true);
            if (towns.HasGift(town) && note == "")
            {
                var (item, count) = towns.Gift(town);
                Offer(Hud.Title(town), words, new[]
                {
                    new Choice("gift", "Принять дар", $"Тебе благодарны за помощь.\n\n<color=#edc275>{Hud.Name(item, count)}</color>"),
                    new Choice("supplies", "Дать припасы", "Дар подождёт")
                }, "", chosen =>
                {
                    if (chosen == 0 && towns.TakeGift(town, run)) sounds.Play("coins");
                    if (chosen >= 0) TalkTo(one, chosen == 0 ? "«Прими, это от всех нас.»" : "«Что у тебя есть?»");
                }, true, -1, esc: "Уйти");
                return;
            }
            var cards = new Choice[Givable.Length];
            for (int i = 0; i < Givable.Length; i++)
            {
                Good good = Givable[i];
                int has = towns.Offer(town, run, good);
                bool need = good == Good.Food ? town.Hungry : town.Lacks == good;
                cards[i] = new Choice(Glyph(good), "Дать: " + Hud.Name(town.Race, good), $"На складе: {town.Stock(good)}\n<color={(has > 0 ? "#edc275" : "#ff8f6e")}>У тебя: {has}</color>" + (need ? "\n\n<color=#a5db80>Сейчас нужнее всего</color>" : ""));
            }
            Offer(Hud.Title(town), words, cards, "", chosen =>
            {
                if (chosen < 0) return;
                int given = towns.Give(town, run, Givable[chosen]);
                sounds.Play(given > 0 ? "coins" : "deny");
                TalkTo(one, given > 0 ? $"«Спасибо!» Отдано: {given}" : "«Но у тебя этого нет.»");
            }, true, -1, esc: "Уйти");
        }

        static string Glyph(Good good) => good switch { Good.Food => "food", Good.Wood => "supplies", Good.Stone => "stock", _ => "iron" };
    }
}
