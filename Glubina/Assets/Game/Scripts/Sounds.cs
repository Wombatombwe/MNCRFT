using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>One-shot sounds with small variations, and an ambience that follows the layer.</summary>
    public sealed class Sounds : MonoBehaviour
    {
        const int Voices = 16;

        readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();
        readonly AudioSource[] voices = new AudioSource[Voices];
        readonly AudioSource[] ambience = new AudioSource[2];
        readonly float[] fades = new float[2];
        AudioSource rain;
        int nextVoice, activeAmbience;
        string scene;

        void Awake()
        {
            for (int i = 0; i < Voices; i++)
            {
                var voice = new GameObject("Voice").AddComponent<AudioSource>();
                voice.transform.SetParent(transform, false);
                voice.playOnAwake = false;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.maxDistance = 28f;
                voices[i] = voice;
            }
            for (int i = 0; i < 2; i++)
            {
                ambience[i] = gameObject.AddComponent<AudioSource>();
                ambience[i].loop = true;
                ambience[i].volume = 0f;
            }
        }

        /// <summary>The noise of rain, 0 to 1.</summary>
        public void Pour(float strength)
        {
            if (!rain)
            {
                rain = gameObject.AddComponent<AudioSource>();
                rain.clip = Art.Load<AudioClip>("Sounds/rain_loop");
                rain.loop = true;
                rain.volume = 0f;
            }
            rain.volume = Mathf.MoveTowards(rain.volume, strength * 0.55f * Settings.Now.ambience / 100f, Time.unscaledDeltaTime * 0.4f);
            if (rain.volume > 0f && !rain.isPlaying) rain.Play();
            else if (rain.volume <= 0f && rain.isPlaying) rain.Stop();
        }

        /// <summary>Plays "name" or one of "name_1", "name_2"... At a place, or flat when none is given.</summary>
        public void Play(string sound, Vector3? at = null, float volume = 1f)
        {
            AudioClip[] options = Options(sound);
            if (options.Length == 0) return;
            AudioSource voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % Voices;
            voice.clip = options[Random.Range(0, options.Length)];
            voice.volume = volume * Random.Range(0.9f, 1f) * Settings.Now.effects / 100f;
            voice.pitch = Random.Range(0.94f, 1.06f);
            voice.spatialBlend = at.HasValue ? 1f : 0f;
            if (at.HasValue) voice.transform.position = at.Value;
            voice.Play();
        }

        AudioClip[] Options(string sound)
        {
            if (clips.TryGetValue(sound, out AudioClip[] known)) return known;
            var found = new List<AudioClip>();
            var single = Resources.Load<AudioClip>("Sounds/" + sound);
            if (single) found.Add(single);
            for (int i = 1; ; i++)
            {
                var clip = Resources.Load<AudioClip>($"Sounds/{sound}_{i}");
                if (!clip) break;
                found.Add(clip);
            }
            if (found.Count == 0) Debug.LogError($"No sound called {sound}");
            return clips[sound] = found.ToArray();
        }

        /// <summary>Fades to the ambience of a place.</summary>
        public void Follow(string now)
        {
            if (scene != now)
            {
                scene = now;
                activeAmbience = 1 - activeAmbience;
                ambience[activeAmbience].clip = Art.Load<AudioClip>("Sounds/ambience_" + now);
                ambience[activeAmbience].Play();
            }
            for (int i = 0; i < 2; i++)
            {
                fades[i] = Mathf.MoveTowards(fades[i], i == activeAmbience ? 0.7f : 0f, Time.unscaledDeltaTime * 0.35f);
                ambience[i].volume = fades[i] * Settings.Now.ambience / 100f;
            }
        }

        /// <summary>Which family of dig and step sounds a block uses.</summary>
        public static string Material(Block block)
        {
            if (Blocks.IsSapling(block) || block == Block.Crop || Crops.IsItem(block)) return "soft";
            if (block == Block.Glazing || Glazing.IsItem(block)) return "crystal";
            if (Blocks.IsThing(block))
                switch (Stuffs.Info(Blocks.StuffOf(block)).Kind)
                {
                    case StuffKind.Wood: return "wood";
                    case StuffKind.Straw:
                    case StuffKind.Cloth:
                    case StuffKind.Hedge: return "soft";
                    case StuffKind.Crystal:
                    case StuffKind.Glass: return "crystal";
                    case StuffKind.Metal: return "metal";
                    default: return "stone";
                }
            if (Blocks.IsTrunk(block)) return "wood";
            if (Blocks.IsLeaves(block)) return "soft";
            if (Blocks.IsWork(block)) return block == Block.RedBricks || block == Block.Tiles || block == Block.Mosaic ? "stone" : "metal";
            switch (block)
            {
                case Block.Grass:
                case Block.Dirt:
                case Block.Tilled:
                case Block.Leaves:
                case Block.Growth:
                case Block.Bush:
                case Block.BerryBush:
                case Block.Sapling:
                case Block.Mushroom:
                case Block.Sand:
                case Block.RedSand:
                case Block.Clay:
                case Block.Snow:
                case Block.Mud:
                case Block.Moss:
                case Block.Thatch:
                case Block.Cloth:
                case Block.GoldLeaves:
                case Block.Needles:
                case Block.Blossom:
                case Block.Mycelium:
                case Block.RedCap:
                case Block.BlueCap:
                case Block.Ash:
                case Block.Lightfruit:
                case Block.Gravel: return "soft";
                case Block.Timber:
                case Block.Support:
                case Block.Planks:
                case Block.Chest:
                case Block.Keg:
                case Block.Turret:
                case Block.Door:
                case Block.DoorTop:
                case Block.OpenDoor:
                case Block.OpenDoorTop:
                case Block.Hatch:
                case Block.OpenHatch:
                case Block.Rail:
                case Block.Birch:
                case Block.Spruce:
                case Block.Cherry:
                case Block.Cactus:
                case Block.Stalk:
                case Block.Charwood:
                case Block.Shelf:
                case Block.Crate:
                case Block.Torch: return "wood";
                case Block.Amethyst:
                case Block.Obsidian:
                case Block.RubyOre:
                case Block.EmeraldOre:
                case Block.Lamp:
                case Block.Ice:
                case Block.Frost:
                case Block.Crystal:
                case Block.Heart: return "crystal";
                default: return "stone";
            }
        }
    }
}
