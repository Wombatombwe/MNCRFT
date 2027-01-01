using System;
using Glubina.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Glubina
{
    /// <summary>
    /// The arena: a yard in a small world of its own, to try the fight in. The player's own world waits in its save; nothing
    /// that happens here is ever written down.
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>Who comes to the arena.</summary>
        sealed class Guest
        {
            public Hero Hero;
            public bool Second;
            public Persona Looks;
        }

        const float AfterDeath = 1.3f, AfterVictory = 2.6f;
        static readonly Press ToArena = new Press(Key.B, "B", "Арена: проверить бой"), Another = new Press(Key.T, "T", "Сменить противника"), Home = new Press(Key.Q, "Q", "Уйти с арены");

        /// <summary>Outlives the change of scenes, and only that.</summary>
        static Guest coming;
        Guest guest;
        (EnemyKind kind, int count) rival = (EnemyKind.Skeleton, 1);
        int won, died;
        float againIn;
        bool fought;

        internal bool InArena => guest != null;
        internal (int won, int died) Score => (won, died);

        /// <summary>Takes whoever is coming to the arena, and builds it.</summary>
        bool BuildArena()
        {
            guest = coming;
            coming = null;
            if (guest == null) return false;
            run = new Run(Arena.Build());
            siege = new Siege(run);
            siege.Train();
            Hud.Fights = siege;
            if (!run.Begin(guest.Hero, guest.Second, legacy)) run.Begin(Hero.Warrior, false, legacy);
            if (guest.Looks != null) run.Looks = guest.Looks;
            Arena.Equip(run);
            return true;
        }

        /// <summary>From any screen. The world that is going on is stored first, and is not left if that fails.</summary>
        internal void GoToArena()
        {
            if (time > 0f && !Store())
            {
                hud.Say("Не удалось сохранить мир, поэтому на арену не иду");
                return;
            }
            coming = time > 0f ? new Guest { Hero = run.Hero, Second = run.Second, Looks = run.Looks.Copy() } : new Guest { Hero = Hero.Warrior, Looks = wardrobe.Last?.Copy() };
            Reload();
        }

        void LeaveArena()
        {
            coming = null;
            Reload();
        }

        void Reload()
        {
            FinishWriting();
            run = null;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void OfferRival()
        {
            Pause(true);
            Offer("Арена", "Здесь можно сколько угодно проверять бой: после смерти и после победы он начинается заново.\nТвой мир сохранён и ждёт. Клинок блеснёт перед ударом — в этот миг и парируй (R).", new[]
            {
                new Choice("blood", Hud.Name(EnemyKind.Skeleton), "Быстрый удар, за ним иногда второй, и медленный сверху двумя руками. Ритм у каждого свой"),
                new Choice("horde", "Два скелета", "То же самое, но следить надо за обоими"),
                new Choice("toughness", Hud.Name(EnemyKind.Brute), "Бьёт редко и тяжело: блок съест почти все силы"),
                new Choice("haste", Hud.Name(EnemyKind.Wolf), "Кружит и бросается коротким прыжком"),
                new Choice("enemy", Hud.Name(EnemyKind.Crawler), "Идёт напролом, встаёт на дыбы и падает жвалами вперёд. Бьёт часто")
            }, "", chosen =>
            {
                if (chosen < 0) return;
                rival = chosen == 0 ? (EnemyKind.Skeleton, 1) : chosen == 1 ? (EnemyKind.Skeleton, 2) : chosen == 2 ? (EnemyKind.Brute, 1) : chosen == 3 ? (EnemyKind.Wolf, 1) : (EnemyKind.Crawler, 1);
                FightAgain();
            }, fought, -1, esc: "Продолжить бой");
        }

        internal void FightAgain()
        {
            fought = true;
            againIn = 0f;
            siege.Challenge(rival.kind, rival.count, player.Body);
            player.Look(0f, 4f);
            player.Stop();
        }

        /// <summary>Counts, and begins anew soon after the end of every fight.</summary>
        void Spar(Keyboard keys, float seconds)
        {
            ReactToSiege();
            if (againIn > 0f)
            {
                againIn -= seconds;
                if (againIn <= 0f || keys.enterKey.wasPressedThisFrame) FightAgain();
                return;
            }
            if (run.State == RunState.Lost)
            {
                died++;
                againIn = AfterDeath;
                sounds.Play("lose");
                hud.Say("Ты погиб. Ещё раз!" + Tally(), 2f);
            }
            else if (siege.Enemies.Count == 0)
            {
                won++;
                againIn = AfterVictory;
                sounds.Play("unlock");
                hud.Say("Победа!" + Tally(), 2.5f);
            }
            else if (keys.enterKey.wasPressedThisFrame) FightAgain();
            else if (keys.tKey.wasPressedThisFrame && !hud.Bags.IsOpen) OfferRival();
        }

        string Tally() => $"\nПобед: {won}, смертей: {died}";

        void PauseArena()
        {
            Pause(true);
            ShowScreen("Арена", $"Побед: {won}, смертей: {died}\n\nВ бою: Enter — начать заново, T — другой противник.\nВ сумке лежит оружие разного веса: меч, копьё, булава и двуручник.", true, Resume, Another, Tune, Home);
        }

        /// <summary>What the keys of the arena's own screen do. True when one has been pressed.</summary>
        bool UseArena(Keyboard keys)
        {
            if (Pressed(keys, Key.T)) OfferRival();
            else if (Pressed(keys, Key.Q)) LeaveArena();
            else return false;
            return true;
        }
    }
}
