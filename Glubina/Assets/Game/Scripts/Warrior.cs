using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Glubina
{
    /// <summary>
    /// A figure on bones with movements made in Blender. The rules say which blow is going on and how far it has come, and
    /// the movement is set to just that moment, so what is seen and what hits never come apart.
    /// </summary>
    sealed class Warrior : MonoBehaviour
    {
        const string Folder = "Characters/";
        const float FramesASecond = 24f;
        /// <summary>How fast the ground goes by under the feet in a movement played as it was made, in blocks per second.</summary>
        const float WalkGoes = 1.25f, BackGoes = 0.57f, AsideGoes = 0.5f;
        static readonly string[] Names = { "Idle", "Walk", "Walk_Back", "Strafe_L", "Strafe_R", "Attack_1", "Attack_2", "Attack_3", "Hit", "Stagger", "Die" };
        const int Idle = 0, Walk = 1, Back = 2, Left = 3, Right = 4, Blows = 4, Hit = 8, Stagger = 9, Die = 10;

        static readonly Dictionary<string, Material> skins = new Dictionary<string, Material>();

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[Names.Length];
        readonly float[] lengths = new float[Names.Length], weights = new float[Names.Length];
        float idle, steps, forward, aside;
        int lastStroke;
        /// <summary>The point of the blade, for a flash.</summary>
        Transform blade;

        public Vector3 BladeTip => blade ? blade.position + blade.forward * 1.1f : transform.position + Vector3.up * 1.8f;

        /// <summary>Puts the figure and what it holds under a holder that stands on the ground and looks along Z.</summary>
        public static Warrior Make(GameObject root, string model, string weapon)
        {
            Warrior made = root.AddComponent<Warrior>();
            GameObject body = Instantiate(Art.Load<GameObject>(Folder + model), root.transform);
            Dress(body, model);
            var skin = body.GetComponentInChildren<SkinnedMeshRenderer>();
            skin.updateWhenOffscreen = true;
            made.Arm(skin, weapon);
            made.Learn(body, model);
            return made;
        }

        static void Dress(GameObject model, string name)
        {
            if (!skins.TryGetValue(name, out Material look) || !look)
            {
                skins[name] = look = new Material(Art.Load<Shader>("Shaders/VertexColour")) { name = name };
                look.SetTexture("_Skin", Art.Load<Texture2D>(Folder + "T_" + name));
            }
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>()) part.sharedMaterial = look;
        }

        /// <summary>
        /// A weapon is made with its grip at the nought and the blade ahead, and the hand was made round just that. So the
        /// weapon keeps the turn it has to the hand where the bones rest, whatever axes the file gave them.
        /// </summary>
        void Arm(SkinnedMeshRenderer skin, string weapon)
        {
            int hand = System.Array.FindIndex(skin.bones, bone => bone.name == "Hand_R_Socket");
            if (hand < 0)
            {
                Debug.LogError("No Hand_R_Socket in " + skin.name);
                return;
            }
            Matrix4x4 rest = transform.worldToLocalMatrix * skin.transform.localToWorldMatrix * skin.sharedMesh.bindposes[hand].inverse;
            var holder = new GameObject("Weapon").transform;
            holder.SetParent(skin.bones[hand], false);
            holder.localRotation = Quaternion.Inverse(rest.rotation);
            holder.localScale = Vector3.one / rest.lossyScale.x;
            Dress(Instantiate(Art.Load<GameObject>(Folder + weapon), holder), weapon);
            blade = holder;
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
            foreach (AnimationClip clip in Resources.LoadAll<AnimationClip>(Folder + model))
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
                if (!clips[i].IsValid()) Debug.LogError($"{model} has no movement {Names[i]}");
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
            // A movement that is missing has no say.
            for (int i = 0; i < weights.Length; i++)
                if (clips[i].IsValid()) all += weights[i];
            for (int i = 0; i < weights.Length; i++)
                if (clips[i].IsValid()) mixer.SetInputWeight(i, weights[i] / Mathf.Max(0.0001f, all));
            graph.Evaluate(0f);
        }

        /// <summary>One movement takes over from all others within some seconds.</summary>
        void Over(int clip, float seconds, float within)
        {
            float part = within <= 0f ? 1f : Mathf.Clamp01(seconds / within);
            for (int i = 0; i < weights.Length; i++) weights[i] = Mathf.MoveTowards(weights[i], i == clip ? 1f : 0f, part);
        }

        /// <param name="moved">How far it has come since the last picture, along its own X and Z.</param>
        public void Pose(Enemy enemy, Vector3 moved, float seconds, float quick)
        {
            if (seconds <= 0f) return;
            float follow = 1f - Mathf.Exp(-seconds * 10f);
            forward = Mathf.Lerp(forward, moved.z / seconds, follow);
            aside = Mathf.Lerp(aside, moved.x / seconds, follow);
            if (enemy.Reel > 0f)
            {
                int clip = enemy.Open ? Stagger : Hit;
                float whole = enemy.Open ? Duels.OpenTime : Duels.ReelTime;
                At(clip, (1f - Mathf.Clamp01(enemy.Reel / whole)) * lengths[clip]);
                Over(clip, seconds, 0.05f);
                lastStroke = 0;
            }
            else if (enemy.Stroke != 0)
            {
                At(Blows + enemy.Stroke, enemy.StrokeTime);
                Over(Blows + enemy.Stroke, seconds, lastStroke != 0 && lastStroke != enemy.Stroke ? 0.12f : 0.1f);
                lastStroke = enemy.Stroke;
            }
            else
            {
                lastStroke = 0;
                idle += seconds * quick;
                float ahead = Mathf.Abs(forward) / (forward >= 0f ? WalkGoes : BackGoes), side = Mathf.Abs(aside) / AsideGoes, goes = Mathf.Max(ahead, side);
                steps += seconds * Mathf.Min(goes, 2.6f);
                float walks = Mathf.Clamp01(goes * 1.6f), part = ahead / Mathf.Max(0.001f, ahead + side);
                At(Idle, Mathf.Repeat(idle, lengths[Idle]));
                for (int i = Walk; i <= Right; i++) At(i, Mathf.Repeat(steps, Mathf.Max(0.1f, lengths[i])));
                float change = seconds / 0.16f;
                for (int i = 0; i < weights.Length; i++)
                {
                    float wish = i == Idle ? 1f - walks : i == Walk ? forward >= 0f ? walks * part : 0f : i == Back ? forward < 0f ? walks * part : 0f
                        : i == Left ? aside < 0f ? walks * (1f - part) : 0f : i == Right ? aside >= 0f ? walks * (1f - part) : 0f : 0f;
                    weights[i] = Mathf.MoveTowards(weights[i], wish, change);
                }
            }
            Show();
        }

        /// <summary>Falls, and lies where it has fallen.</summary>
        public void Fall(float age, float seconds)
        {
            At(Die, age);
            Over(Die, seconds, 0.08f);
            Show();
        }

        public float FallTime => 20f / FramesASecond;
    }
}
