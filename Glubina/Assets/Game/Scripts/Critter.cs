using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Glubina
{
    /// <summary>A peaceful animal on bones: it stands, feeds, walks, flees, flinches and falls with movements made for it in Blender.</summary>
    public sealed class Critter : MonoBehaviour
    {
        static readonly string[] Names = { "Idle", "Feed", "Walk", "Run", "Hit", "Die" };
        const int Idle = 0, Feed = 1, Walk = 2, Run = 3, Hit = 4, Die = 5;

        /// <summary>
        /// How fast the ground goes by under its feet when it walks and when it runs, in blocks per second, as the scripts in
        /// tools/BlenderScripts print it; for frogs, which are in the air for most of the way, what looks right. Who flies or
        /// swims has no walk: it goes over from hanging to moving at the speed told for its run.
        /// </summary>
        static readonly Dictionary<AnimalKind, (float Walk, float Run)> Paces = new Dictionary<AnimalKind, (float, float)>
        {
            [AnimalKind.Hare] = (1.25f, 4.35f),
            [AnimalKind.Deer] = (0.93f, 4.64f),
            [AnimalKind.Goat] = (0.82f, 3.71f),
            [AnimalKind.Frog] = (1.6f, 4f),
            [AnimalKind.Lizard] = (0.74f, 2.15f),
            [AnimalKind.Snail] = (0.4f, 0f),
            [AnimalKind.Moth] = (0f, 1.8f),
            [AnimalKind.Crab] = (0.81f, 2.17f),
            [AnimalKind.Salamander] = (0.74f, 2.15f),
            [AnimalKind.Fish] = (0f, 2.2f)
        };

        /// <summary>A movement is never played faster than so many times its own speed.</summary>
        const float Fastest = 2.8f;

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[Names.Length];
        readonly float[] lengths = new float[Names.Length], weights = new float[Names.Length];
        float walk, run, idle, steps, pace, feeds, hurt, flinch = -1f;

        /// <summary>Puts the animal under a holder that stands on the ground and looks along Z.</summary>
        public static Critter Make(GameObject root, AnimalKind kind)
        {
            Critter made = root.AddComponent<Critter>();
            (made.walk, made.run) = Paces[kind];
            string model = kind.ToString();
            GameObject body = Instantiate(Art.Load<GameObject>(Warrior.Folder + model), root.transform);
            Warrior.Dress(body, model);
            body.GetComponentInChildren<SkinnedMeshRenderer>().updateWhenOffscreen = true;
            made.Learn(body, model);
            // A herd does not breathe as one.
            made.idle = Random.value * 9f;
            return made;
        }

        void Learn(GameObject body, string model)
        {
            if (!body.TryGetComponent(out Animator animator)) animator = body.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create(model);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, Names.Length);
            AnimationPlayableOutput.Create(graph, model, animator).SetSourcePlayable(mixer);
            foreach (AnimationClip clip in Resources.LoadAll<AnimationClip>(Warrior.Folder + model))
            {
                // Blender puts the name of the skeleton before that of the movement.
                int at = System.Array.IndexOf(Names, clip.name.Substring(clip.name.LastIndexOf('|') + 1));
                if (at < 0 || clips[at].IsValid()) continue;
                clips[at] = AnimationClipPlayable.Create(graph, clip);
                clips[at].SetApplyFootIK(false);
                clips[at].SetSpeed(0);
                lengths[at] = clip.length;
                graph.Connect(clips[at], 0, mixer, at);
            }
            for (int i = 0; i < Names.Length; i++)
                if (!clips[i].IsValid() && (i == Walk ? walk > 0f : i == Run ? run > 0f : i != Feed)) Debug.LogError($"{model} has no movement {Names[i]}");
            graph.Play();
            weights[Idle] = 1f;
            Show();
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        void At(int clip, float time)
        {
            if (clips[clip].IsValid()) clips[clip].SetTime(Mathf.Clamp(time, 0f, lengths[clip]));
        }

        void Show()
        {
            float all = 0f;
            for (int i = 0; i < weights.Length; i++)
                if (clips[i].IsValid()) all += weights[i];
            for (int i = 0; i < weights.Length; i++)
                if (clips[i].IsValid()) mixer.SetInputWeight(i, weights[i] / Mathf.Max(0.0001f, all));
            graph.Evaluate(0f);
        }

        /// <param name="speed">How fast it goes, in blocks per second.</param>
        public void Pose(Animal animal, float speed, float seconds)
        {
            if (seconds <= 0f) return;
            pace = Mathf.Lerp(pace, speed, 1f - Mathf.Exp(-seconds * 10f));
            idle += seconds;
            float moves, runs;
            if (walk <= 0f)
            {
                moves = runs = Mathf.SmoothStep(0f, 1f, pace / run);
                steps += seconds / lengths[Run];
            }
            else
            {
                // It walks and runs in one and the same step, so that the legs agree while one goes over into the other.
                moves = Mathf.Clamp01(pace * 2.5f);
                runs = run > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(walk * 2f, Mathf.Max(walk * 2.4f, run * 0.9f), pace)) : 0f;
                float whole = Mathf.Lerp(lengths[Walk], run > 0f ? lengths[Run] : 0f, runs), fits = Mathf.Lerp(walk, run, runs);
                steps += seconds * Mathf.Min(pace / fits, Fastest) / whole;
            }
            steps = Mathf.Repeat(steps, 1f);
            // Whoever stands still for a while lowers the head to feed.
            bool hungry = animal.Still && moves < 0.2f && clips[Feed].IsValid();
            feeds = Mathf.MoveTowards(feeds, hungry ? 1f : 0f, seconds * (hungry ? 1.1f : 3f));
            float eats = Mathf.SmoothStep(0f, 1f, feeds) * (1f - moves);
            At(Idle, Mathf.Repeat(idle, lengths[Idle]));
            At(Feed, Mathf.Repeat(idle, Mathf.Max(0.1f, lengths[Feed])));
            At(Walk, steps * lengths[Walk]);
            At(Run, steps * lengths[Run]);
            if (animal.Hurt > hurt) flinch = 0f;
            hurt = animal.Hurt;
            float winces = 0f;
            if (flinch >= 0f)
            {
                // It flinches, and is already on its way before that is over.
                At(Hit, flinch);
                winces = Mathf.Min(1f, flinch / 0.05f) * Mathf.Clamp01((lengths[Hit] - flinch) / 0.25f);
                flinch += seconds;
                if (flinch >= lengths[Hit]) flinch = -1f;
            }
            float rest = 1f - winces;
            weights[Idle] = rest * (1f - moves - eats);
            weights[Feed] = rest * eats;
            weights[Walk] = rest * moves * (1f - runs);
            weights[Run] = rest * moves * runs;
            weights[Hit] = winces;
            weights[Die] = 0f;
            Show();
        }

        /// <summary>Falls, and lies where it has fallen.</summary>
        public void Fall(float age, float seconds)
        {
            At(Die, age);
            for (int i = 0; i < weights.Length; i++) weights[i] = Mathf.MoveTowards(weights[i], i == Die ? 1f : 0f, seconds / 0.08f);
            Show();
        }
    }
}
