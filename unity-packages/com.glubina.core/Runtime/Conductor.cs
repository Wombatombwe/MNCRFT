using System;

namespace Glubina.Core
{
    public enum Tune { None, Menu, Surface, Roots, Stone, Crystal, Ember, Siege, Keeper }

    /// <summary>
    /// Decides what music sounds. Calm music plays to its end and then leaves some silence; it follows the layer, but not
    /// at every step over the border. A fight takes over at once and has a <see cref="Heat"/> that brings in its second part.
    /// </summary>
    public sealed class Conductor
    {
        public const int Takes = 2;
        public const float LayerHold = 6f, FightHold = 3f, AfterFight = 9f, AfterChange = 2.5f, LeastRest = 40f, MostRest = 75f;

        readonly Random random;
        readonly int[] played = new int[Enum.GetValues(typeof(Tune)).Length];
        Tune last;
        float held, rest = 1f;

        public Tune Now { get; private set; }
        /// <summary>Which of the versions of a layer's music plays, from 1. They take turns.</summary>
        public int Take { get; private set; } = 1;
        /// <summary>0 calm, 1 the fight is at its hottest.</summary>
        public float Heat { get; private set; }

        public Conductor(int seed)
        {
            random = new Random(seed);
            for (int i = 0; i < played.Length; i++) played[i] = random.Next(Takes);
        }

        public static bool IsFight(Tune tune) => tune == Tune.Siege || tune == Tune.Keeper;
        /// <summary>The layers have several versions, everything else has one.</summary>
        public static bool HasTakes(Tune tune) => tune >= Tune.Surface && tune <= Tune.Ember;

        /// <summary>What suits the moment.</summary>
        public static Tune Wanted(Run run, Siege siege, Body player, bool started)
        {
            if (!started) return Tune.Menu;
            // The end of a run has a sound of its own.
            if (run.State != RunState.Playing) return Tune.None;
            if (siege.Keeper != null) return Tune.Keeper;
            Layer layer = Generator.LayerAt(run.World, player.Feet.Y);
            if (siege.Ambush != null || (siege.Attacked && layer == Layer.Surface)) return Tune.Siege;
            return Tune.Surface + (int)layer;
        }

        /// <summary>How hard the fight is just now, 0 to 1.</summary>
        public static float HeatOf(Siege siege, Body player, Cell hearth)
        {
            if (siege.Keeper != null) return siege.Stage == 1 ? 0f : siege.Stage == 2 ? 0.6f : 1f;
            const float reach = 10f;
            int near = 0;
            foreach (Enemy enemy in siege.Enemies)
            {
                float x = enemy.Body.X - player.X, y = enemy.Body.Y - player.Y, z = enemy.Body.Z - player.Z;
                float hx = enemy.Body.X - hearth.X - 0.5f, hz = enemy.Body.Z - hearth.Z - 0.5f;
                if (x * x + y * y + z * z < reach * reach || (!enemy.Guard && hx * hx + hz * hz < reach * reach)) near++;
            }
            float heat = near * 0.25f;
            if (siege.Attacked) heat += 1f - siege.Hearth / Siege.MaxHearth;
            return Math.Min(1f, heat);
        }

        /// <param name="ended">The music has come to its end.</param>
        public void Tick(float seconds, Tune wanted, float heat, bool ended)
        {
            Heat = heat > Heat ? Math.Min(heat, Heat + seconds * 0.4f) : Math.Max(heat, Heat - seconds * 0.12f);
            if (ended && !IsFight(Now) && Now != Tune.None)
            {
                Now = Tune.None;
                rest = LeastRest + (float)random.NextDouble() * (MostRest - LeastRest);
            }
            if (wanted == Now || wanted == Tune.None)
            {
                held = 0f;
                if (wanted == Tune.None) Now = Tune.None;
                return;
            }
            if (IsFight(wanted))
            {
                Start(wanted);
                Heat = heat;
                return;
            }
            if (Now != Tune.None)
            {
                held += seconds;
                if (held < (IsFight(Now) ? FightHold : Now == Tune.Menu ? 0f : LayerHold)) return;
                rest = IsFight(Now) ? AfterFight : AfterChange;
                Now = Tune.None;
                held = 0f;
                return;
            }
            // A new layer does not wait for the whole silence after the music of the old one.
            if (wanted != last)
            {
                held += seconds;
                if (held >= LayerHold) rest = Math.Min(rest, AfterChange);
            }
            else
            {
                held = 0f;
            }
            rest -= seconds;
            if (rest <= 0f) Start(wanted);
        }

        void Start(Tune tune)
        {
            Now = last = tune;
            held = 0f;
            Take = HasTakes(tune) ? 1 + played[(int)tune]++ % Takes : 1;
        }
    }
}
