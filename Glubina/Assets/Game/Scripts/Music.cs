using System.Collections;
using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>
    /// The music of a fight: two parts of equal length mixed sample by sample. Two sources cannot do this, because Unity
    /// may start them many milliseconds apart.
    /// </summary>
    public sealed class Blend
    {
        const float Scale = 1f / 32768f;

        // Short numbers take half the memory. Left and right take turns.
        readonly short[] low, high;
        int next;
        float level;

        /// <summary>How loud the second part is, 0 to 1. Set by the game, read by the sound thread.</summary>
        public volatile float Heat;

        public Blend(short[] low, short[] high)
        {
            this.low = low;
            this.high = high;
        }

        /// <summary>Length in samples of one ear.</summary>
        public int Length => low.Length / 2;

        /// <summary>Starts from the beginning with this heat, without a slide to it.</summary>
        public void Rewind(float heat)
        {
            Heat = level = heat;
            next = 0;
        }

        public void MoveTo(int sample) => next = sample * 2 % low.Length;

        /// <summary>Called by Unity on the sound thread.</summary>
        public void Read(float[] data)
        {
            // Slides to the new level, since a jump would click. Half a second for the whole way.
            const float step = 1f / 22050f;
            float heat = Heat;
            for (int i = 0; i + 1 < data.Length; i += 2)
            {
                level = level < heat ? Mathf.Min(heat, level + step) : Mathf.Max(heat, level - step);
                data[i] = (low[next] + high[next] * level) * Scale;
                data[i + 1] = (low[next + 1] + high[next + 1] * level) * Scale;
                next += 2;
                if (next == low.Length) next = 0;
            }
        }
    }

    /// <summary>Plays what the <see cref="Conductor"/> asks for. Two decks fade into each other.</summary>
    public sealed class Music : MonoBehaviour
    {
        const int Rate = 44100;
        const float Ducked = 0.45f;

        readonly AudioSource[] decks = new AudioSource[2];
        readonly float[] fades = new float[2];
        readonly Dictionary<Tune, Blend> blends = new Dictionary<Tune, Blend>();
        readonly Dictionary<Tune, AudioClip> fights = new Dictionary<Tune, AudioClip>();
        Tune shown;
        int active;
        float duck = 1f, endsAfter;

        public Conductor Conductor { get; private set; }
        public AudioSource Playing => decks[active];
        /// <summary>The mix of a fight, or null while it is still being read.</summary>
        public Blend BlendOf(Tune fight) => blends.TryGetValue(fight, out Blend blend) ? blend : null;

        void Awake()
        {
            Conductor = new Conductor(Random.Range(0, int.MaxValue));
            for (int i = 0; i < decks.Length; i++)
            {
                decks[i] = gameObject.AddComponent<AudioSource>();
                decks[i].playOnAwake = false;
                decks[i].volume = 0f;
                // A crowded fight may silence a footstep, never the music.
                decks[i].priority = 0;
            }
        }

        // Unpacks the fights in the background while the player is still in the menu.
        IEnumerator Start()
        {
            foreach (Tune fight in new[] { Tune.Siege, Tune.Keeper })
            {
                var parts = new short[2][];
                for (int i = 0; i < 2; i++)
                {
                    var clip = Art.Load<AudioClip>("Music/" + fight.ToString().ToLowerInvariant() + (i == 1 ? "_high" : ""));
                    clip.LoadAudioData();
                    while (clip.loadState == AudioDataLoadState.Loading) yield return null;
                    parts[i] = new short[clip.samples * 2];
                    var piece = new float[Rate * 2];
                    // A few seconds of music at a time, so that no frame has to wait for it.
                    for (int from = 0; from < clip.samples; from += Rate)
                    {
                        clip.GetData(piece, from);
                        int count = Mathf.Min(piece.Length, parts[i].Length - from * 2);
                        for (int k = 0; k < count; k++) parts[i][from * 2 + k] = (short)(Mathf.Clamp(piece[k], -1f, 1f) * short.MaxValue);
                        if (from / Rate % 4 == 3) yield return null;
                    }
                    clip.UnloadAudioData();
                }
                var blend = new Blend(parts[0], parts[1]);
                fights[fight] = AudioClip.Create(fight.ToString().ToLowerInvariant(), blend.Length, 2, Rate, true, blend.Read, blend.MoveTo);
                blends[fight] = blend;
            }
        }

        void OnDestroy()
        {
            foreach (AudioSource deck in decks) deck.Stop();
            foreach (AudioClip clip in fights.Values) Destroy(clip);
        }

        /// <param name="quiet">A menu is open over the game.</param>
        public void Follow(Tune wanted, float heat, bool quiet)
        {
            // Menus stop the game's clock, not the music.
            float seconds = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            endsAfter -= seconds;
            bool ended = shown != Tune.None && !Playing.loop && !Playing.isPlaying && endsAfter <= 0f;
            Conductor.Tick(seconds, wanted, heat, ended);
            // A fight in the first second of the game waits for its music.
            if (Conductor.Now != shown && (!Conductor.IsFight(Conductor.Now) || blends.ContainsKey(Conductor.Now))) Change();
            bool fight = Conductor.IsFight(shown);
            if (fight) blends[shown].Heat = Conductor.Heat;

            duck = Mathf.MoveTowards(duck, quiet ? Ducked : 1f, seconds * 1.5f);
            for (int i = 0; i < decks.Length; i++)
            {
                bool on = i == active && shown != Tune.None;
                fades[i] = Mathf.MoveTowards(fades[i], on ? 1f : 0f, seconds * (on ? (fight ? 2f : 0.5f) : fight ? 1.2f : 0.35f));
                decks[i].volume = fades[i] * duck * Settings.Now.music / 100f;
                if (on || fades[i] > 0f || !decks[i].clip) continue;
                decks[i].Stop();
                decks[i].clip = null;
            }
        }

        void Change()
        {
            shown = Conductor.Now;
            if (shown == Tune.None) return;
            // The same fight again while its music still fades: one mix cannot be on both decks.
            bool fight = Conductor.IsFight(shown);
            if (fight && Playing.clip == fights[shown] && Playing.isPlaying) return;
            active = 1 - active;
            fades[active] = 0f;
            Playing.Stop();
            if (fight && decks[1 - active].clip == fights[shown])
            {
                decks[1 - active].Stop();
                decks[1 - active].clip = null;
            }
            if (fight) blends[shown].Rewind(Conductor.Heat);
            Playing.clip = fight ? fights[shown] : Art.Load<AudioClip>("Music/" + shown.ToString().ToLowerInvariant() + (Conductor.HasTakes(shown) ? "_" + Conductor.Take : ""));
            Playing.loop = fight;
            Playing.Play();
            endsAfter = 1f;
        }
    }
}
