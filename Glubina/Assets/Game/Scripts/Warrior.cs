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
        internal const string Folder = "Characters/";
        /// <summary>How the rough copy of a body is called, and how much of the picture's height a body fills when that copy takes over. Good pictures count it double.</summary>
        const string Afar = "_Far";
        const float FarBelow = 0.08f;
        const float FramesASecond = 24f;
        static readonly string[] Names = { "Idle", "Walk", "Walk_Back", "Strafe_L", "Strafe_R", "Attack_1", "Attack_2", "Attack_3", "Hit", "Stagger", "Die", "Run", "Feed", "Paw", "Dive", "Tongue", "Sleep", "Rise", "Roar" };
        const int Idle = 0, Walk = 1, Back = 2, Left = 3, Right = 4, Blows = 4, Hit = 8, Stagger = 9, Die = 10, Run = 11, Feed = 12, Paw = 13, Dive = 14, Tongue = 15, Sleep = 16, Rise = 17, Roar = 18;

        /// <summary>What belongs to one kind: its files and the numbers that go with its movements.</summary>
        sealed class Build
        {
            /// <summary>A weapon is held in the right hand; whoever has none strikes with a part of its body.</summary>
            public string Model, Weapon;
            /// <summary>How fast the ground goes by under the feet in a movement played as it was made, in blocks per second. 0 for one it has not.</summary>
            public float Walk, Back, Aside, Run;
            /// <summary>The frame of the fall in which it hits the ground, and how deep it sinks away afterwards.</summary>
            public float Lands, Sinks;
            /// <summary>How far the head turns after the player, in degrees.</summary>
            public float Neck;
            /// <summary>One in the air goes over from hanging to flying at this speed. It strikes out of a dive, without drawing back.</summary>
            public float Flies;
            /// <summary>It digs for food while nobody disturbs it, and paws the ground before it charges.</summary>
            public bool Charges;
            /// <summary>It catches with its tongue from afar.</summary>
            public bool Licks;
            /// <summary>It spits from afar. The rules do not draw back before a shot, so the movement begins this many seconds early.</summary>
            public float Shoots;
            /// <summary>It floats: leans into its way, but never dives.</summary>
            public bool Hovers;
            /// <summary>It has a pose of its own in which it waits for somebody to come near.</summary>
            public bool Hides;
            /// <summary>It never strikes.</summary>
            public bool Tame;
            /// <summary>The Keeper: what he does is told by his act, see <see cref="Acts"/>.</summary>
            public bool Rules;
        }

        // The speeds are those that the scripts in tools/BlenderScripts print.
        static readonly Dictionary<EnemyKind, Build> Builds = new Dictionary<EnemyKind, Build>
        {
            [EnemyKind.Skeleton] = new Build { Model = "SkeletonWarrior", Weapon = "RustySword", Walk = 1.25f, Back = 0.57f, Aside = 0.5f, Lands = 20f, Sinks = 0.6f },
            [EnemyKind.Wolf] = new Build { Model = "Wolf", Walk = 1.36f, Run = 4.1f, Lands = 14f, Sinks = 0.9f, Neck = 42f },
            [EnemyKind.Crawler] = new Build { Model = "Spider", Walk = 1.48f, Run = 2.81f, Lands = 13f, Sinks = 1f, Neck = 16f },
            [EnemyKind.Boar] = new Build { Model = "Boar", Walk = 1.17f, Run = 4.19f, Lands = 16f, Sinks = 1f, Neck = 24f, Charges = true },
            [EnemyKind.Flyer] = new Build { Model = "Flyer", Flies = 2.5f, Lands = 10f, Sinks = 0.7f, Neck = 30f },
            [EnemyKind.Hornet] = new Build { Model = "Hornet", Flies = 2.5f, Lands = 10f, Sinks = 0.8f, Neck = 24f },
            [EnemyKind.Bogling] = new Build { Model = "Bogling", Walk = 0.91f, Run = 2.38f, Lands = 15f, Sinks = 1f, Neck = 24f, Licks = true },
            [EnemyKind.Spitter] = new Build { Model = "Spitter", Walk = 1.09f, Run = 2.68f, Lands = 18f, Sinks = 0.9f, Neck = 30f, Shoots = 14f / FramesASecond },
            [EnemyKind.Brute] = new Build { Model = "Brute", Walk = 0.78f, Run = 2.24f, Lands = 24f, Sinks = 1.2f, Neck = 20f },
            [EnemyKind.Golem] = new Build { Model = "Golem", Walk = 0.66f, Run = 1.44f, Lands = 20f, Sinks = 1.4f, Neck = 14f, Shoots = 24f / FramesASecond },
            [EnemyKind.Stump] = new Build { Model = "Stump", Walk = 0.68f, Run = 1.86f, Lands = 17f, Sinks = 1.1f, Neck = 10f, Hides = true },
            [EnemyKind.Scout] = new Build { Model = "Scout", Walk = 1.34f, Run = 4.41f, Lands = 14f, Sinks = 0.9f, Neck = 26f, Tame = true },
            [EnemyKind.Blaster] = new Build { Model = "Blaster", Walk = 1f, Run = 3.05f, Lands = 14f, Sinks = 1f, Neck = 26f },
            [EnemyKind.Shade] = new Build { Model = "Shade", Flies = 2f, Hovers = true, Lands = 16f, Sinks = 0.7f, Neck = 34f },
            [EnemyKind.Scorpion] = new Build { Model = "Scorpion", Walk = 1.23f, Run = 2.73f, Lands = 13f, Sinks = 0.9f, Neck = 14f, Hides = true },
            [EnemyKind.Shellback] = new Build { Model = "Shellback", Walk = 0.81f, Run = 1.57f, Lands = 13f, Sinks = 1.1f, Neck = 12f },
            [EnemyKind.Snapper] = new Build { Model = "Snapper", Walk = 1f, Lands = 17f, Sinks = 1f, Neck = 30f, Hides = true },
            [EnemyKind.Sporeling] = new Build { Model = "Sporeling", Walk = 0.73f, Run = 1.95f, Lands = 15f, Sinks = 1.1f, Neck = 18f },
            [EnemyKind.Shardling] = new Build { Model = "Shardling", Walk = 1f, Run = 2.56f, Lands = 14f, Sinks = 0.9f, Neck = 24f },
            [EnemyKind.Frostling] = new Build { Model = "Frostling", Flies = 1.6f, Hovers = true, Lands = 15f, Sinks = 0.8f, Neck = 30f, Shoots = 14f / FramesASecond },
            [EnemyKind.Emberling] = new Build { Model = "Emberling", Walk = 0.96f, Run = 2.78f, Lands = 12f, Sinks = 0.9f, Neck = 14f },
            [EnemyKind.Keeper] = new Build { Model = "Keeper", Walk = 1.45f, Run = 5.61f, Lands = 42f, Sinks = 2f, Neck = 22f, Rules = true }
        };

        public static bool Has(EnemyKind kind) => Builds.ContainsKey(kind);

        static readonly Dictionary<string, Material> skins = new Dictionary<string, Material>();

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[Names.Length];
        readonly float[] lengths = new float[Names.Length], weights = new float[Names.Length];
        float idle, steps, forward, aside;
        int lastStroke;
        Build build;
        /// <summary>The weapon, or else the fangs: what flashes before a blow.</summary>
        Transform blade, fangs, mouth, flame;
        Transform head;
        Quaternion headRest;
        float lookX, lookY;
        /// <summary>How far a bite has come, or less than 0 when there is none, and how the one who bites was at the last picture.</summary>
        float bite = -1f, lastWindup, lastSwing, held;
        bool lit;

        /// <summary>The place that a blow comes from.</summary>
        public Vector3 BladeTip => blade ? blade.position + blade.forward * 1.1f : fangs ? fangs.position : transform.position + Vector3.up * 1.8f;
        /// <summary>Where a tongue or a shot comes out.</summary>
        public Vector3 Mouth => mouth ? mouth.position : BladeTip;
        public bool Armed => build.Weapon != null;
        public float Sinks => build.Sinks;

        /// <summary>Puts the figure and what it holds under a holder that stands on the ground and looks along Z.</summary>
        public static Warrior Make(GameObject root, EnemyKind kind)
        {
            Warrior made = root.AddComponent<Warrior>();
            made.build = Builds[kind];
            string model = made.build.Model;
            GameObject body = Instantiate(Art.Load<GameObject>(Folder + model), root.transform);
            Dress(body, model);
            var skin = body.GetComponentInChildren<SkinnedMeshRenderer>();
            if (made.Armed) made.Arm(skin, made.build.Weapon);
            else made.fangs = System.Array.Find(skin.bones, bone => bone.name == "Hit_Socket");
            made.mouth = System.Array.Find(skin.bones, bone => bone.name == "Mouth_Socket");
            made.flame = System.Array.Find(skin.bones, bone => bone.name == "Flame");
            if (made.build.Neck > 0f) made.head = System.Array.Find(skin.bones, bone => bone.name == "Head");
            if (made.head) made.headRest = made.head.localRotation;
            made.Learn(body, model);
            return made;
        }

        internal static void Dress(GameObject model, string name)
        {
            Renderer near = null, far = null;
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
            {
                bool rough = part.name.EndsWith(Afar, System.StringComparison.Ordinal);
                part.sharedMaterial = Skin(rough ? name + Afar : name);
                if (part is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
                if (rough) far = part;
                else near = part;
            }
            if (!near || !far) return;
            var levels = model.AddComponent<LODGroup>();
            levels.SetLODs(new[] { new LOD(FarBelow, new[] { near }), new LOD(0f, new[] { far }) });
            levels.RecalculateBounds();
        }

        /// <summary>The paint of a model, one for all who wear it.</summary>
        internal static Material Skin(string name)
        {
            if (!skins.TryGetValue(name, out Material look) || !look)
            {
                skins[name] = look = new Material(Art.Load<Shader>("Shaders/VertexColour")) { name = name };
                look.SetTexture("_Skin", Art.Load<Texture2D>(Folder + "T_" + name));
            }
            return look;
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
                if (!clips[i].IsValid() && Needs(i)) Debug.LogError($"{model} has no movement {Names[i]}");
            graph.Play();
            weights[Idle] = 1f;
            Show();
        }

        /// <summary>Whether a figure is not whole without a movement.</summary>
        bool Needs(int clip) => clip == Walk ? build.Walk > 0f : clip == Run ? build.Run > 0f || build.Flies > 0f : clip == Rise || clip == Roar ? build.Rules : clip == Paw ? build.Charges || build.Rules : clip == Feed ? build.Charges : clip == Dive ? build.Flies > 0f && !build.Hovers : clip == Sleep ? build.Hides : clip == Blows + 1 && build.Tame ? false : clip == Tongue ? build.Licks : clip == Back ? build.Back > 0f : clip == Left || clip == Right ? build.Aside > 0f : clip <= Blows + 1 || clip >= Hit && clip <= Die || Armed;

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
            // The turn of the head comes on top of the movement and must not add up.
            if (head) head.localRotation = headRest;
            graph.Evaluate(0f);
            // A fuse burns only once it is lit.
            if (flame) flame.localScale = lit ? Vector3.one * (1f + 0.25f * Mathf.Sin(Time.time * 50f)) : Vector3.zero;
            if (!head) return;
            headRest = head.localRotation;
            head.rotation = Quaternion.AngleAxis(lookX, transform.up) * Quaternion.AngleAxis(lookY, transform.right) * head.rotation;
        }

        /// <summary>One movement takes over from all others within some seconds.</summary>
        void Over(int clip, float seconds, float within)
        {
            float part = within <= 0f ? 1f : Mathf.Clamp01(seconds / within);
            for (int i = 0; i < weights.Length; i++) weights[i] = Mathf.MoveTowards(weights[i], i == clip ? 1f : 0f, part);
        }

        /// <summary>
        /// What the Keeper does now and how far he has come with it, from 0 to 1. A slam and a throw end for the rules when
        /// they land; the movement then runs out by itself. Set before every picture.
        /// </summary>
        public (KeeperAct Act, float Part) Acts;

        /// <summary>Whether the Keeper is in a movement of his own. Walking and charging are like those of anybody else.</summary>
        bool Reigns(float seconds)
        {
            int clip;
            switch (Acts.Act)
            {
                case KeeperAct.Rise: clip = Rise; break;
                case KeeperAct.RaiseArms: clip = Blows + 1; break;
                case KeeperAct.LiftRock: clip = Blows + 2; break;
                case KeeperAct.Crouch: clip = Paw; break;
                case KeeperAct.Stunned: clip = Stagger; break;
                case KeeperAct.Roar: clip = Roar; break;
                default: clip = -1; break;
            }
            if (clip == Blows + 1 || clip == Blows + 2)
            {
                lastStroke = clip - Blows;
                bite = Acts.Part * (lastStroke == 1 ? SlamAt : ThrowAt) / FramesASecond;
            }
            else if (clip < 0 && Acts.Act == KeeperAct.Walk && bite >= 0f)
            {
                clip = Blows + lastStroke;
                bite += seconds;
                if (bite > lengths[clip] - 0.1f) bite = -1f;
            }
            else bite = -1f;
            if (clip < 0) return false;
            At(clip, clip > Blows && clip <= Blows + 2 ? bite : Acts.Part * lengths[clip]);
            // He is under the floor at first: nothing may show through.
            Over(clip, seconds, clip == Rise ? 0f : 0.1f);
            return true;
        }

        /// <summary>The frames in which the fists of the Keeper hit the floor and in which the rock leaves his hand.</summary>
        const float SlamAt = 23f, ThrowAt = 19f;

        /// <param name="moved">How far it has come since the last picture, along its own X and Z.</param>
        public void Pose(Enemy enemy, Vector3 moved, float seconds, float quick)
        {
            if (seconds <= 0f) return;
            float follow = 1f - Mathf.Exp(-seconds * 10f);
            forward = Mathf.Lerp(forward, moved.z / seconds, follow);
            aside = Mathf.Lerp(aside, moved.x / seconds, follow);
            if (!build.Rules) Bites(enemy, seconds * quick);
            if (build.Rules && Reigns(seconds * quick)) lit = false;
            else if (enemy.Reel > 0f)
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
            else if (enemy.Daze > 0f)
            {
                At(Stagger, (1f - Mathf.Clamp01(enemy.Daze / Siege.DazeTime)) * lengths[Stagger]);
                Over(Stagger, seconds, 0.05f);
            }
            else if (enemy.Paw > 0f && build.Charges)
            {
                At(Paw, (1f - Mathf.Clamp01(enemy.Paw / Siege.PawTime)) * lengths[Paw]);
                Over(Paw, seconds, 0.12f);
            }
            else if (enemy.Tongue > 0f && build.Licks)
            {
                At(Tongue, (1f - Mathf.Clamp01(enemy.Tongue / Siege.TongueTime)) * lengths[Tongue]);
                Over(Tongue, seconds, 0.06f);
            }
            else if (enemy.Fuse.HasValue && !build.Tame)
            {
                At(Blows + 1, Siege.BlasterFuse - enemy.Fuse.Value);
                Over(Blows + 1, seconds, 0.12f);
            }
            else if (enemy.Asleep && build.Hides)
            {
                idle += seconds * quick;
                At(Sleep, Mathf.Repeat(idle, lengths[Sleep]));
                Over(Sleep, seconds, 0.5f);
            }
            else if (bite >= 0f)
            {
                At(Blows + 1, bite);
                Over(Blows + 1, seconds, 0.08f);
            }
            else if (build.Flies > 0f)
            {
                idle += seconds * quick;
                float goes = Mathf.SmoothStep(0f, 1f, Mathf.Sqrt(forward * forward + aside * aside) / build.Flies);
                At(Idle, Mathf.Repeat(idle, lengths[Idle]));
                At(Run, Mathf.Repeat(idle, lengths[Run]));
                At(Dive, Mathf.Repeat(idle, lengths[Dive]));
                for (int i = 0; i < weights.Length; i++)
                    weights[i] = Mathf.MoveTowards(weights[i], i == Dive ? enemy.Diving ? 1f : 0f : enemy.Diving ? 0f : i == Idle ? 1f - goes : i == Run ? goes : 0f, seconds / 0.14f);
            }
            else if (!Armed)
            {
                idle += seconds * quick;
                // It walks and runs in one and the same step, so that the legs agree while one goes over into the other.
                float goes = Mathf.Sqrt(forward * forward + aside * aside), runs = build.Run > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(build.Walk * 1.2f, build.Run * 0.8f, goes)) : 0f, moves = Mathf.Clamp01(goes * 1.6f);
                float once = Mathf.Lerp(build.Walk * lengths[Walk], build.Run * lengths[Run], runs);
                steps = Mathf.Repeat(steps + (forward < -0.1f ? -1f : 1f) * seconds * Mathf.Min(goes, Mathf.Max(build.Walk, build.Run) * 2.2f) / Mathf.Max(0.1f, once), 1f);
                // Who feels safe digs for food.
                bool feeds = build.Charges && enemy.Asleep;
                At(Idle, Mathf.Repeat(idle, lengths[Idle]));
                if (feeds) At(Feed, Mathf.Repeat(idle, lengths[Feed]));
                At(Walk, steps * lengths[Walk]);
                At(Run, steps * lengths[Run]);
                for (int i = 0; i < weights.Length; i++)
                    weights[i] = Mathf.MoveTowards(weights[i], i == (feeds ? Feed : Idle) ? 1f - moves : i == Walk ? moves * (1f - runs) : i == Run ? moves * runs : 0f, seconds / 0.16f);
            }
            else
            {
                lastStroke = 0;
                idle += seconds * quick;
                float ahead = Mathf.Abs(forward) / (forward >= 0f ? build.Walk : build.Back), side = Mathf.Abs(aside) / build.Aside, goes = Mathf.Max(ahead, side);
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
            lit = enemy.Fuse.HasValue;
            Show();
        }

        /// <summary>
        /// Follows a bite: while it is drawn back the rules tell how far it has come, and after the blow the movement runs out
        /// by itself. What stands in the way is bitten without drawing back.
        /// </summary>
        void Bites(Enemy enemy, float seconds)
        {
            if (Armed) return;
            if (build.Shoots > 0f)
            {
                Shoots(enemy, seconds);
                return;
            }
            float wind = Duels.Wind(enemy.Kind), swing = enemy.Swing;
            if (enemy.Reel > 0f) bite = -1f;
            else if (enemy.Windup > 0f) bite = wind - enemy.Windup;
            else if (lastWindup > 0f && bite >= 0f) bite = wind;
            else if (swing > 0.9f && lastSwing < 0.5f) bite = Mathf.Max(0f, wind - 0.1f);
            else if (bite >= 0f)
            {
                bite += seconds;
                // The last of it goes over into the next step.
                if (bite > lengths[Blows + 1] - 0.1f) bite = -1f;
            }
            (lastWindup, lastSwing) = (enemy.Windup, swing);
        }

        /// <summary>
        /// Follows a shot: it gets ready in the last moments of its rest, as long as it stands still, and spits when the rest
        /// begins anew. If no shot comes, because there is nobody in sight, it soon lets go.
        /// </summary>
        void Shoots(Enemy enemy, float seconds)
        {
            float wind = build.Shoots, swing = enemy.Swing, rest = swing * enemy.Info.Every;
            bool stands = forward * forward + aside * aside < 0.2f;
            if (enemy.Reel > 0f) bite = -1f;
            else if (swing > 0.9f && lastSwing < 0.5f) bite = wind;
            else if (bite >= wind)
            {
                bite += seconds;
                if (bite > lengths[Blows + 1] - 0.1f) bite = -1f;
            }
            else if (!stands) bite = -1f;
            else if (rest > 0f && rest < wind) (bite, held) = (wind - rest, 0f);
            else if (bite >= 0f && (held += seconds) > 0.3f) bite = -1f;
            lastSwing = swing;
        }

        /// <summary>The head follows the player as far as the neck allows. Will is 0 when it has other things to do.</summary>
        public void Look(Vector3 eyes, float will, float seconds)
        {
            if (!head) return;
            Vector3 to = transform.InverseTransformPoint(eyes) - transform.InverseTransformPoint(head.position);
            float x = 0f, y = 0f;
            if (will > 0f && to.sqrMagnitude < 14f * 14f)
            {
                x = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                y = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                // Nobody looks through the back of the head.
                x = Mathf.Abs(x) > 115f ? 0f : Mathf.Clamp(x, -build.Neck, build.Neck) * will;
                y = Mathf.Clamp(y, -build.Neck * 0.6f, build.Neck * 0.6f) * will;
            }
            float follow = 1f - Mathf.Exp(-seconds * 7f);
            lookX = Mathf.Lerp(lookX, x, follow);
            lookY = Mathf.Lerp(lookY, y, follow);
        }

        /// <summary>Falls, and lies where it has fallen.</summary>
        public void Fall(float age, float seconds)
        {
            lookX = Mathf.MoveTowards(lookX, 0f, seconds * 200f);
            lookY = Mathf.MoveTowards(lookY, 0f, seconds * 200f);
            lit = false;
            At(Die, age);
            Over(Die, seconds, 0.08f);
            Show();
        }

        public float FallTime => build.Lands / FramesASecond;
    }
}
