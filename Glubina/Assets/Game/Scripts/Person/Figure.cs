using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>What a person is doing now.</summary>
    public struct Moves
    {
        /// <summary>Metres a second over the ground, and how much of it goes ahead: 1 forward, -1 backward.</summary>
        public float Speed, Along;
        public bool InAir, Swimming, Riding, Holding, Lamp;
        /// <summary>Degrees: the head looks down, and to the side.</summary>
        public float Down, Aside;
        /// <summary>From 1 to 0 during a blow or a push of the hand; blowing the horn or eating brings the hand to the mouth.</summary>
        public float Strike, ToMouth;
        /// <summary>Which gesture and how long it goes on; 0 seconds for none.</summary>
        public int Gesture;
        public float Gesturing;
        /// <summary>Degrees the body bows and turns to the right with a blow.</summary>
        public float Lean, Twist;
        /// <summary>0..1, how far a roll has come, 0 for none, and the way it goes: degrees about the world's up.</summary>
        public float Roll, RollWay;
        /// <summary>0..1, how badly the person reels.</summary>
        public float Reel;
    }

    /// <summary>A person made of joints: wears a <see cref="Suit"/> and moves by itself.</summary>
    public sealed class Figure
    {
        public const float GestureSeconds = 3.2f;
        static readonly int SkinId = Shader.PropertyToID("_Skin"), LocalId = Shader.PropertyToID("_Local");

        public readonly Transform Root;
        readonly Transform[] joints = new Transform[Suit.Parts];
        readonly MeshRenderer[] shown = new MeshRenderer[Suit.Parts];
        readonly Mesh[] meshes = new Mesh[Suit.Parts];
        readonly Vector3[] turns = new Vector3[Suit.Parts];
        readonly Quaternion[] now = new Quaternion[Suit.Parts];
        readonly Vector3[] homes = new Vector3[Suit.Parts];
        readonly MaterialPropertyBlock paint = new MaterialPropertyBlock();
        Persona looks = new Persona();
        Texture2D skin;
        float step, clock, blinkIn = 2f, spin, wind, lift, crouch;
        bool settled;

        public Material Look { get; }
        public float Size { get; private set; } = 1f;
        public Persona Looks => looks;
        public Transform this[Part part] => joints[(int)part];
        public MeshRenderer Shown(Part part) => shown[(int)part];

        public Figure(string name, Transform parent, Shader shader)
        {
            Root = new GameObject(name).transform;
            Root.SetParent(parent, false);
            Look = new Material(shader) { name = "Person" };
            for (int i = 0; i < Suit.Parts; i++)
            {
                joints[i] = new GameObject(((Part)i).ToString()).transform;
                joints[i].gameObject.AddComponent<MeshFilter>();
                shown[i] = joints[i].gameObject.AddComponent<MeshRenderer>();
                shown[i].sharedMaterial = Look;
                now[i] = Quaternion.identity;
            }
            for (int i = 0; i < Suit.Parts; i++) joints[i].SetParent(Suit.On((Part)i) is Part on ? joints[(int)on] : Root, false);
        }

        public void Destroy()
        {
            Strip();
            Object.Destroy(Look);
            if (Root) Object.Destroy(Root.gameObject);
        }

        void Strip()
        {
            for (int i = 0; i < Suit.Parts; i++)
            {
                if (meshes[i]) Object.Destroy(meshes[i]);
                meshes[i] = null;
            }
            if (skin) Object.Destroy(skin);
        }

        public void Wear(Persona person, Suit suit)
        {
            looks = person.Copy();
            Strip();
            skin = Picture(suit);
            Look.SetTexture(SkinId, skin);
            Size = suit.Size;
            Root.localScale = Vector3.one * suit.Size;
            for (int i = 0; i < Suit.Parts; i++)
            {
                SuitPart part = suit.Meshes[i];
                meshes[i] = part != null ? Shape(part) : null;
                joints[i].GetComponent<MeshFilter>().sharedMesh = meshes[i];
                joints[i].gameObject.SetActive(part != null || Carries(suit, (Part)i));
                if (part == null)
                {
                    joints[i].localPosition = homes[i] = Vector3.zero;
                    continue;
                }
                SuitPart on = Suit.On((Part)i) is Part parent ? suit[parent] : null;
                homes[i] = new Vector3(part.X, part.Y, part.Z) - (on != null ? new Vector3(on.X, on.Y, on.Z) : Vector3.zero);
                joints[i].localPosition = homes[i];
            }
            settled = false;
        }

        /// <summary>Whether something hangs on a part that is not there itself, as a helmet without a body does.</summary>
        static bool Carries(Suit suit, Part on)
        {
            for (int i = 0; i < Suit.Parts; i++)
                if (Suit.On((Part)i) == on && (suit.Meshes[i] != null || Carries(suit, (Part)i))) return true;
            return false;
        }

        public static Texture2D Picture(Suit suit)
        {
            var made = new Texture2D(suit.Width, suit.High, TextureFormat.RGBA32, 3, false) { name = "Person", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0 };
            made.SetPixelData(suit.Pixels, 0);
            made.Apply(true, true);
            return made;
        }

        public static Mesh Shape(SuitPart part)
        {
            int count = part.Corners.Length / 3;
            var corners = new Vector3[count];
            var normals = new Vector3[count];
            var places = new Vector2[count];
            var white = new Color32[count];
            for (int i = 0; i < count; i++)
            {
                corners[i] = new Vector3(part.Corners[3 * i], part.Corners[3 * i + 1], part.Corners[3 * i + 2]);
                normals[i] = new Vector3(part.Normals[3 * i], part.Normals[3 * i + 1], part.Normals[3 * i + 2]);
                places[i] = new Vector2(part.Places[2 * i], part.Places[2 * i + 1]);
                white[i] = new Color32(255, 255, 255, 255);
            }
            var mesh = new Mesh { name = part.Part.ToString(), indexFormat = count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(corners);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, places);
            mesh.SetColors(white);
            mesh.SetTriangles(part.Triangles, 0);
            return mesh;
        }

        /// <summary>The light it stands in.</summary>
        public void Paint(float sky, float lamp)
        {
            paint.SetVector(LocalId, new Vector4(sky, lamp, 1f, 0f));
            foreach (MeshRenderer part in shown) part.SetPropertyBlock(paint);
        }

        /// <summary>Hidden parts still throw a shadow.</summary>
        public void Hide(Part part, bool hidden, bool shadows) =>
            shown[(int)part].shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

        /// <summary>Draws all of it into another picture. The part that blinks only shows while it does.</summary>
        public void Draw(CommandBuffer commands, Material with, int pass, Matrix4x4 world)
        {
            for (int i = 0; i < Suit.Parts; i++)
                if (meshes[i] && joints[i].gameObject.activeInHierarchy) commands.DrawMesh(meshes[i], world * Root.worldToLocalMatrix * joints[i].localToWorldMatrix, with, 0, pass);
        }

        public Texture Skin => skin;

        /// <summary>For pictures only: the cameras of the game do not see it.</summary>
        public void Unseen()
        {
            foreach (MeshRenderer part in shown) part.enabled = false;
        }

        // ---- Moving. Angles are in degrees; to raise an arm to the front its X goes below nought.

        void Turn(Part part, float x, float y = 0f, float z = 0f) => turns[(int)part] = new Vector3(x, y, z);
        void Add(Part part, float x, float y = 0f, float z = 0f) => turns[(int)part] += new Vector3(x, y, z);

        /// <summary>Goes straight to the pose, for pictures.</summary>
        public void Settle(in Moves moves, float at)
        {
            clock = at;
            step = at * 6f;
            blinkIn = 9f;
            Pose(moves, 0f);
            settled = false;
            Pose(moves, 0f);
        }

        /// <summary>Every joint as it was made, for things that are no persons.</summary>
        public void Straighten()
        {
            foreach (Transform joint in joints) joint.localRotation = Quaternion.identity;
            settled = false;
        }

        public void Pose(in Moves moves, float seconds)
        {
            clock += seconds;
            int gait = looks[Trait.Gait], stance = looks[Trait.Stance];
            System.Array.Clear(turns, 0, turns.Length);
            lift = crouch = 0f;
            float going = Mathf.Clamp01(moves.Speed / 1.2f), run = Mathf.Clamp01((moves.Speed - 4.6f) / 1.4f);
            step += moves.Speed * seconds * Mathf.Lerp(2.5f, 2.1f, run) * (moves.Along < -0.3f ? -1f : 1f) * (gait == 4 ? 0.8f : gait == 5 ? 1.25f : 1f) / Mathf.Max(0.8f, Size);

            Rest();
            if (going > 0f && !moves.Swimming && !moves.Riding) Walk(gait, going, run);
            else if (!moves.Riding && !moves.Swimming && !moves.InAir && moves.Gesturing <= 0f) Stand(stance);
            if (moves.Riding) Sit();
            else if (moves.Swimming) Swim(going);
            else if (moves.InAir) Fly();
            if (moves.Gesturing > 0f) Gesture(moves.Gesture, GestureSeconds - moves.Gesturing);
            Hold(moves);
            Add(Part.Body, moves.Lean, moves.Twist);
            if (moves.Reel > 0f) Add(Part.Body, -16f * moves.Reel, 0f, 7f * moves.Reel * Wave(7f));
            if (moves.Roll > 0f) Tuck(Mathf.Clamp01(Mathf.Sin(moves.Roll * Mathf.PI) * 1.8f));

            Add(Part.Head, Mathf.Clamp(moves.Down, -65f, 60f) - turns[(int)Part.Body].x, moves.Aside - turns[(int)Part.Body].y);
            Trim(moves, going, run, seconds);
            Settle(seconds);
        }

        void Settle(float seconds)
        {
            // Every joint goes softly to its place; only blows are too fast for that.
            float near = settled ? 1f - Mathf.Exp(-seconds * 20f) : 1f;
            settled = true;
            for (int i = 0; i < Suit.Parts; i++)
            {
                if (!meshes[i]) continue;
                now[i] = Quaternion.Slerp(now[i], Quaternion.Euler(turns[i]), near);
                joints[i].localRotation = now[i];
            }
            Vector3 up = new Vector3(0f, lift - crouch, 0f);
            foreach (Part part in new[] { Part.Body, Part.LegR, Part.LegL }) joints[(int)part].localPosition = Vector3.Lerp(joints[(int)part].localPosition, homes[(int)part] + up, near);
        }

        /// <summary>The middle between the shoulders, in the world.</summary>
        public Vector3 Shoulders => (joints[(int)Part.ArmR].position + joints[(int)Part.ArmL].position) / 2f;
        /// <summary>How far an arm swings with the steps, in degrees.</summary>
        public float Swinging => turns[(int)Part.ArmL].x;

        /// <summary>
        /// Bends an arm so that its fist is at a place in the world and closes along a way. The more <paramref name="much"/>, the
        /// less it does what it did before. Returns where the fist has got to.
        /// </summary>
        public Vector3 Reach(bool right, Vector3 fist, Vector3 way, float much)
        {
            int upper = (int)(right ? Part.ArmR : Part.ArmL), fore = upper + 1, hand = upper + 2;
            float a = homes[fore].magnitude * Size, b = homes[hand].magnitude * Size;
            Vector3 from = joints[upper].position, to = fist - from;
            float far = Mathf.Max(to.magnitude, 0.05f);
            Vector3 along = to / far;
            // Arms of boxes may get a little longer, and nobody will see it.
            float longer = Mathf.Lerp(1f, Mathf.Clamp(far / ((a + b) * 0.99f), 1f, 1.3f), much);
            joints[fore].localPosition = homes[fore] * longer;
            joints[hand].localPosition = homes[hand] * longer;
            if (much <= 0f) return joints[hand].position;
            (a, b) = (a * longer, b * longer);
            far = Mathf.Clamp(far, Mathf.Abs(a - b) + 0.02f, (a + b) * 0.995f);
            Vector3 aside = Root.TransformDirection(new Vector3(right ? 0.55f : -0.55f, -0.75f, -0.4f));
            aside = (aside - along * Vector3.Dot(aside, along)).normalized;
            float cos = Mathf.Clamp((a * a + far * far - b * b) / (2f * a * far), -1f, 1f), sin = Mathf.Sqrt(1f - cos * cos);
            Vector3 elbow = from + along * (a * cos) + aside * (a * sin), end = from + along * far, ahead = -aside;
            Quaternion Bone(Vector3 top, Vector3 low)
            {
                Vector3 up = (top - low).normalized, forward = (ahead - up * Vector3.Dot(ahead, up)).normalized;
                return Quaternion.LookRotation(forward, up);
            }
            Vector3 back = (elbow - end).normalized, flat = back - way * Vector3.Dot(back, way);
            if (flat.sqrMagnitude < 0.01f) flat = aside - way * Vector3.Dot(aside, way);
            void Set(int joint, Quaternion turn) => joints[joint].rotation = much >= 1f ? turn : Quaternion.Slerp(joints[joint].rotation, turn, much);
            Set(upper, Bone(from, elbow));
            Set(fore, Bone(elbow, end));
            Set(hand, Quaternion.LookRotation(way, flat));
            return joints[hand].position;
        }

        float Wave(float speed, float shift = 0f) => Mathf.Sin(clock * speed + shift);

        /// <summary>Breath, and arms that hang a little away from the body.</summary>
        void Rest()
        {
            float breath = Wave(1.9f);
            Turn(Part.ArmR, -2f + breath, 0f, 4f + breath);
            Turn(Part.ArmL, -2f + breath, 0f, -4f - breath);
            Turn(Part.ForeR, -8f);
            Turn(Part.ForeL, -8f);
            Turn(Part.Head, breath * 0.8f);
        }

        void Walk(int gait, float going, float run)
        {
            float swing = Mathf.Sin(step), other = Mathf.Cos(step), wide = Mathf.Lerp(32f, 52f, run) * going, arms = wide * 0.9f;
            float knee = Mathf.Lerp(34f, 78f, run) * going;
            float kneeR = Mathf.Max(0f, other), kneeL = Mathf.Max(0f, -other);
            float lean = Mathf.Lerp(2f, 11f, run) * going;
            lift = (Mathf.Abs(other) - 0.6f) * Mathf.Lerp(0.03f, 0.07f, run) * going;
            float legR = -swing * wide, legL = swing * wide, armR = swing * arms, armL = -swing * arms, foreR = -12f - 55f * run, foreL = foreR, apart = 5f, roll = 0f, twist = swing * 5f * going;
            switch (gait)
            {
                case 1: // springy
                    lift *= 3f;
                    apart = 12f;
                    break;
                case 2: // on parade
                    knee *= 0.6f;
                    legR *= 1.25f;
                    legL *= 1.25f;
                    armR *= 1.5f;
                    armL *= 1.5f;
                    foreR = foreL = -4f;
                    lean = -4f;
                    twist = 0f;
                    break;
                case 3: // from side to side
                    roll = swing * 11f * going;
                    apart = 16f;
                    armR *= 0.6f;
                    armL *= 0.6f;
                    break;
                case 4: // heavy
                    lean += 7f;
                    apart = 17f;
                    roll = swing * 4f;
                    lift *= 1.6f;
                    foreR = foreL = -28f;
                    break;
                case 5: // sneaking
                    lean += 16f;
                    crouch = 0.12f;
                    legR -= 26f;
                    legL -= 26f;
                    knee += 14f;
                    kneeR += 0.9f;
                    kneeL += 0.9f;
                    armR = -38f + swing * 14f;
                    armL = -38f - swing * 14f;
                    foreR = foreL = -70f;
                    break;
                case 6: // dancing on the way
                    roll = swing * 7f;
                    twist = other * 20f;
                    armR = -35f + swing * 45f;
                    armL = -35f - swing * 45f;
                    foreR = foreL = -75f;
                    apart = 24f;
                    lift *= 2.2f;
                    break;
                case 7: // from the grave
                    armR = -86f + swing * 5f;
                    armL = -80f - swing * 5f;
                    foreR = foreL = -4f;
                    knee *= 0.25f;
                    roll = swing * 8f;
                    apart = 2f;
                    lean += 5f;
                    break;
                case 8: // like a shadow in the night
                    lean = 14f + 12f * run;
                    armR = 48f + swing * 6f;
                    armL = 48f - swing * 6f;
                    foreR = foreL = -5f;
                    apart = 12f;
                    twist = 0f;
                    break;
                case 9: // hopping like a hare
                    float hop = Mathf.Abs(Mathf.Sin(step * 0.75f));
                    lift = hop * 0.22f * going;
                    legR = legL = Mathf.Lerp(-34f, 24f, hop) * going;
                    knee = Mathf.Lerp(58f, 10f, hop) * going;
                    kneeR = kneeL = 1f;
                    armR = armL = Mathf.Lerp(20f, -40f, hop);
                    foreR = foreL = -60f;
                    twist = 0f;
                    break;
            }
            Turn(Part.Body, lean, twist, roll);
            Turn(Part.LegR, legR, 0f, 0f);
            Turn(Part.LegL, legL, 0f, 0f);
            Turn(Part.ShinR, knee * kneeR);
            Turn(Part.ShinL, knee * kneeL);
            Turn(Part.ArmR, armR - lean, 0f, apart);
            Turn(Part.ArmL, armL - lean, 0f, -apart);
            Turn(Part.ForeR, foreR);
            Turn(Part.ForeL, foreL);
        }

        void Stand(int stance)
        {
            float breath = Wave(1.9f), slow = Wave(0.7f);
            switch (stance)
            {
                case 1: // proud
                    Turn(Part.Body, -5f);
                    Turn(Part.ArmR, 4f, 0f, 15f + breath);
                    Turn(Part.ArmL, 4f, 0f, -15f - breath);
                    Turn(Part.ForeR, -14f);
                    Turn(Part.ForeL, -14f);
                    Add(Part.Head, -5f);
                    Turn(Part.LegR, 0f, 8f, 6f);
                    Turn(Part.LegL, 0f, -8f, -6f);
                    break;
                case 2: // hands on hips
                    Turn(Part.ArmR, 22f, -18f, 40f + breath);
                    Turn(Part.ForeR, -40f, -30f, -74f);
                    Turn(Part.ArmL, 22f, 18f, -40f - breath);
                    Turn(Part.ForeL, -40f, 30f, 74f);
                    Turn(Part.LegR, 0f, 10f, 5f);
                    Turn(Part.LegL, 0f, -10f, -5f);
                    break;
                case 3: // slouching
                    Turn(Part.Body, 13f, 0f, slow * 2f);
                    Turn(Part.ArmR, -16f + slow * 3f, 0f, 1f);
                    Turn(Part.ArmL, -16f - slow * 3f, 0f, -1f);
                    Turn(Part.ForeR, -3f);
                    Turn(Part.ForeL, -3f);
                    Add(Part.Head, 8f);
                    break;
                case 4: // shy
                    Turn(Part.Body, 5f, slow * 7f);
                    Turn(Part.ArmR, -30f, 0f, -14f);
                    Turn(Part.ForeR, -44f, -28f, -10f);
                    Turn(Part.ArmL, -30f, 0f, 14f);
                    Turn(Part.ForeL, -44f, 28f, 10f);
                    Turn(Part.LegR, 0f, -14f, -1f);
                    Turn(Part.LegL, 0f, 14f, 1f);
                    Add(Part.Head, 10f, 10f * slow);
                    break;
                case 5: // graceful
                    Turn(Part.Body, -2f, 9f, -3f);
                    Turn(Part.ArmR, -16f, 0f, 32f + breath * 2f);
                    Turn(Part.ForeR, -58f, 0f, 26f);
                    Turn(Part.HandR, 26f);
                    Turn(Part.ArmL, 8f, 0f, -16f);
                    Turn(Part.ForeL, -18f);
                    Turn(Part.LegL, -13f, 0f, 3f);
                    Turn(Part.ShinL, 17f);
                    Add(Part.Head, -3f, -5f, 5f);
                    break;
                case 6: // dancing
                    Dance(1f);
                    break;
                case 7: // arms crossed
                    Turn(Part.Body, -4f);
                    Turn(Part.ArmR, -42f, 0f, 2f);
                    Turn(Part.ForeR, -58f, -70f + breath, 0f);
                    Turn(Part.ArmL, -48f, 0f, -2f);
                    Turn(Part.ForeL, -56f, 70f - breath, 0f);
                    Turn(Part.LegR, 0f, 8f, 4f);
                    Turn(Part.LegL, 0f, -8f, -4f);
                    break;
                case 8: // ready to fight
                    crouch = 0.05f;
                    lift = 0.012f * Wave(5f);
                    Turn(Part.Body, 9f, 24f);
                    Turn(Part.ArmR, -46f, 0f, 8f);
                    Turn(Part.ForeR, -94f + 3f * Wave(5f));
                    Turn(Part.ArmL, -62f, 0f, -6f);
                    Turn(Part.ForeL, -82f - 3f * Wave(5f));
                    Turn(Part.LegR, 16f, 22f, 6f);
                    Turn(Part.ShinR, 16f);
                    Turn(Part.LegL, -26f, 0f, -4f);
                    Turn(Part.ShinL, 26f);
                    break;
                case 9: // thinking
                    Turn(Part.Body, 5f);
                    Turn(Part.ArmR, -58f, 0f, -6f);
                    Turn(Part.ForeR, -112f + breath, -14f, -20f);
                    Turn(Part.ArmL, -32f, 0f, 2f);
                    Turn(Part.ForeL, -64f, 66f, 0f);
                    Add(Part.Head, 9f, 6f * slow, 6f);
                    break;
                default:
                    Turn(Part.Body, 0f, slow * 1.5f);
                    break;
            }
        }

        void Dance(float much)
        {
            float beat = clock * 6.4f, a = Mathf.Sin(beat), b = Mathf.Sin(beat * 0.5f), hop = Mathf.Abs(Mathf.Cos(beat * 0.5f));
            lift = 0.05f * hop * much;
            Turn(Part.Body, 0f, 22f * b, 7f * a * much);
            Turn(Part.ArmR, -70f - 60f * b, 0f, 28f);
            Turn(Part.ForeR, -50f - 30f * a);
            Turn(Part.ArmL, -70f + 60f * b, 0f, -28f);
            Turn(Part.ForeL, -50f + 30f * a);
            Turn(Part.LegR, -26f * Mathf.Max(0f, a), 12f, 5f);
            Turn(Part.ShinR, 46f * Mathf.Max(0f, a));
            Turn(Part.LegL, -26f * Mathf.Max(0f, -a), -12f, -5f);
            Turn(Part.ShinL, 46f * Mathf.Max(0f, -a));
            Turn(Part.Head, 0f, -10f * b, 8f * a);
        }

        /// <summary>Rolled up like a ball.</summary>
        void Tuck(float much)
        {
            void To(Part part, float x, float y = 0f, float z = 0f) => turns[(int)part] = Vector3.Lerp(turns[(int)part], new Vector3(x, y, z), much);
            To(Part.Body, 38f);
            To(Part.LegR, -104f, 6f);
            To(Part.LegL, -104f, -6f);
            To(Part.ShinR, 118f);
            To(Part.ShinL, 118f);
            To(Part.ArmR, -48f, 0f, 8f);
            To(Part.ArmL, -48f, 0f, -8f);
            To(Part.ForeR, -70f);
            To(Part.ForeL, -70f);
        }

        void Sit()
        {
            Turn(Part.Body, 0f);
            Turn(Part.LegR, -84f, 9f);
            Turn(Part.LegL, -84f, -9f);
            Turn(Part.ShinR, 72f);
            Turn(Part.ShinL, 72f);
            Turn(Part.ArmR, -34f, 0f, 6f);
            Turn(Part.ArmL, -34f, 0f, -6f);
            Turn(Part.ForeR, -36f);
            Turn(Part.ForeL, -36f);
        }

        void Swim(float going)
        {
            float stroke = Wave(3.4f), kick = Wave(7f);
            Turn(Part.Body, Mathf.Lerp(12f, 58f, going));
            Turn(Part.LegR, Mathf.Lerp(6f, 52f, going) + kick * 20f);
            Turn(Part.LegL, Mathf.Lerp(6f, 52f, going) - kick * 20f);
            Turn(Part.ShinR, 14f + 10f * kick);
            Turn(Part.ShinL, 14f - 10f * kick);
            Turn(Part.ArmR, -78f - 52f * stroke, 0f, 26f + 22f * Wave(3.4f, 1.6f));
            Turn(Part.ArmL, -78f - 52f * stroke, 0f, -26f - 22f * Wave(3.4f, 1.6f));
            Turn(Part.ForeR, -26f + 20f * stroke);
            Turn(Part.ForeL, -26f + 20f * stroke);
        }

        void Fly()
        {
            Turn(Part.Body, 5f);
            Turn(Part.LegR, -34f);
            Turn(Part.ShinR, 46f);
            Turn(Part.LegL, 12f);
            Turn(Part.ShinL, 24f);
            Turn(Part.ArmR, -24f, 0f, 42f);
            Turn(Part.ArmL, 14f, 0f, -42f);
            Turn(Part.ForeR, -36f);
            Turn(Part.ForeL, -36f);
        }

        // Waving, bow, dance, laughter, clapping, showing the way, strength, sitting down, a hand to the face, salute.
        void Gesture(int which, float at)
        {
            float soft = Ui.Ease(Mathf.Min(at, GestureSeconds - at) / 0.35f), fast = Wave(11f);
            switch (which)
            {
                case 0:
                    Turn(Part.ArmR, -20f, 0f, 148f * soft);
                    Turn(Part.ForeR, 0f, 0f, 22f * Wave(9f));
                    Add(Part.Head, 0f, 0f, 6f);
                    break;
                case 1:
                    Turn(Part.Body, 52f * soft);
                    Turn(Part.LegR, 0f);
                    Turn(Part.ArmR, -52f * soft, 0f, 8f);
                    Turn(Part.ForeR, -80f * soft, -46f * soft);
                    Turn(Part.ArmL, 24f * soft, 0f, -36f * soft);
                    Add(Part.Head, 40f * soft);
                    break;
                case 2:
                    Dance(1.4f);
                    break;
                case 3:
                    Turn(Part.Body, -14f * soft + 3f * fast);
                    Turn(Part.ArmR, -34f, 0f, -8f);
                    Turn(Part.ForeR, -76f, -40f);
                    Turn(Part.ArmL, -34f, 0f, 8f);
                    Turn(Part.ForeL, -76f, 40f);
                    Add(Part.Head, -14f * soft + 6f * fast);
                    Add(Part.Jaw, 14f + 10f * fast);
                    lift = 0.015f * fast;
                    break;
                case 4:
                    float clap = 0.5f + 0.5f * Mathf.Sin(clock * 15f);
                    Turn(Part.ArmR, -58f, 0f, 14f * clap);
                    Turn(Part.ForeR, -46f, -34f + 30f * clap);
                    Turn(Part.ArmL, -58f, 0f, -14f * clap);
                    Turn(Part.ForeL, -46f, 34f - 30f * clap);
                    break;
                case 5:
                    Turn(Part.Body, 0f, -16f * soft);
                    Turn(Part.ArmR, -92f * soft, 8f, 2f);
                    Turn(Part.ForeR, -2f);
                    Turn(Part.LegL, -16f * soft);
                    break;
                case 6:
                    float pump = 8f * Wave(6f);
                    Turn(Part.ArmR, 0f, 0f, 92f * soft);
                    Turn(Part.ForeR, 0f, 0f, (92f + pump) * soft);
                    Turn(Part.ArmL, 0f, 0f, -92f * soft);
                    Turn(Part.ForeL, 0f, 0f, -(92f + pump) * soft);
                    Turn(Part.Body, -6f, 10f * Wave(1.6f));
                    Turn(Part.LegR, 0f, 10f, 9f);
                    Turn(Part.LegL, 0f, -10f, -9f);
                    break;
                case 7:
                    crouch = 0.5f * soft;
                    Turn(Part.Body, 4f);
                    Turn(Part.LegR, -78f * soft, 32f * soft, 16f * soft);
                    Turn(Part.LegL, -78f * soft, -32f * soft, -16f * soft);
                    Turn(Part.ShinR, 104f * soft, 0f, -30f * soft);
                    Turn(Part.ShinL, 104f * soft, 0f, 30f * soft);
                    Turn(Part.ArmR, -30f * soft, 0f, 16f);
                    Turn(Part.ArmL, -30f * soft, 0f, -16f);
                    Turn(Part.ForeR, -34f);
                    Turn(Part.ForeL, -34f);
                    break;
                case 8:
                    Turn(Part.Body, 7f * soft);
                    Turn(Part.ArmR, -74f * soft, 0f, -8f);
                    Turn(Part.ForeR, -118f * soft, -22f, 0f);
                    Add(Part.Head, 20f * soft, 7f * Wave(4f));
                    break;
                default:
                    Turn(Part.Body, -4f);
                    Turn(Part.ArmR, -44f * soft, 0f, 66f * soft);
                    Turn(Part.ForeR, -30f * soft, -28f * soft, 112f * soft);
                    Turn(Part.LegR, 0f);
                    Turn(Part.LegL, 0f);
                    break;
            }
        }

        /// <summary>A hand with something in it is kept in front, the one with the lamp carries it aside.</summary>
        void Hold(in Moves moves)
        {
            bool free = moves.Gesturing > 0f;
            if (moves.Holding && !moves.Swimming && !free)
            {
                float swing = turns[(int)Part.ArmR].x * 0.2f;
                Turn(Part.ArmR, -14f + swing, 0f, 7f);
                Turn(Part.ForeR, -46f);
            }
            if (moves.Lamp && !free)
            {
                float swing = turns[(int)Part.ArmL].x * 0.15f;
                Turn(Part.ArmL, -26f + swing, 0f, -13f);
                Turn(Part.ForeL, -34f);
                Turn(Part.HandL, 0f);
            }
            if (moves.Strike > 0f)
            {
                // Up fast, down faster.
                float t = 1f - moves.Strike, up = t < 0.35f ? t / 0.35f : 1f - (t - 0.35f) / 0.65f, along = Mathf.Clamp(moves.Down, -50f, 50f) * 0.6f;
                Turn(Part.ArmR, Mathf.Lerp(-42f, -138f, up) + along, Mathf.Lerp(-16f, 0f, up), Mathf.Lerp(-4f, 12f, up));
                Turn(Part.ForeR, Mathf.Lerp(-16f, -66f, up));
                Add(Part.Body, Mathf.Lerp(6f, -4f, up), Mathf.Lerp(-14f, 12f, up));
            }
            if (moves.ToMouth > 0f)
            {
                Turn(Part.ArmR, -58f * moves.ToMouth, 0f, 2f);
                Turn(Part.ForeR, -106f * moves.ToMouth, -34f * moves.ToMouth);
                Add(Part.Jaw, 9f + 9f * Wave(16f));
            }
        }

        /// <summary>What hangs on a person or flies about.</summary>
        void Trim(in Moves moves, float going, float run, float seconds)
        {
            wind = Mathf.Lerp(wind, moves.Speed * (moves.Along < -0.3f ? -0.2f : 1f) + (moves.InAir ? 3f : 0f), 1f - Mathf.Exp(-seconds * 5f));
            float flutter = Wave(5f + wind) * Mathf.Min(wind, 7f) * 0.9f + Wave(1.3f) * 1.2f, back = turns[(int)Part.Body].x;
            Turn(Part.Cloak, Mathf.Min(wind * 6.5f, 48f) + flutter * 0.6f - Mathf.Clamp(back, 0f, 40f) * 0.8f + 2f);
            Turn(Part.CloakLow, Mathf.Min(wind * 3.5f, 26f) + flutter);
            if (moves.Riding) Turn(Part.CloakLow, 0f);
            Turn(Part.Mane, Mathf.Min(wind * 4f, 30f) - turns[(int)Part.Head].x * 0.5f + flutter * 0.5f, 0f, Wave(1.7f) * 2f);
            float wag = looks[Trait.Tail] == 1 || looks[Trait.Tail] == 2 || looks[Trait.Tail] == 3 ? 1f : 0.6f;
            Turn(Part.Tail0, flutter * 0.5f, 16f * Wave(2.1f + going * 3f) * wag, 0f);
            Turn(Part.Tail1, 4f * Wave(1.6f), 18f * Wave(2.1f + going * 3f, -0.8f) * wag);
            Turn(Part.Tail2, 6f * Wave(1.6f, -0.7f), 22f * Wave(2.1f + going * 3f, -1.6f) * wag);
            float flap = moves.InAir ? 34f * Wave(16f) : 4f * Wave(1.9f) + run * 5f * Wave(8f), fold = moves.InAir ? 4f : Mathf.Lerp(24f, 38f, going);
            Turn(Part.WingR, 0f, fold + flap);
            Turn(Part.WingL, 0f, -fold - flap);

            // Above the head: level, and most of it turns.
            int above = looks[Trait.Above];
            spin += seconds * 45f;
            bool turning = above != 5 && above != 7 && above != 8 && above != 16 && above != 17 && above != 18;
            if (meshes[(int)Part.Above])
            {
                Quaternion level = Quaternion.Inverse(Quaternion.Euler(turns[(int)Part.Body]) * Quaternion.Euler(turns[(int)Part.Head]));
                turns[(int)Part.Above] = (level * Quaternion.Euler(0f, turning ? spin : 8f * Wave(1.1f), turning ? 0f : 4f * Wave(1.7f))).eulerAngles;
                joints[(int)Part.Above].localPosition = homes[(int)Part.Above] + new Vector3(0f, 0.025f * Wave(2.2f), 0f);
            }
            Turn(Part.Spinner, 0f, spin * (6f + wind * 4f) % 360f);
            int pet = looks[Trait.Pet];
            bool flies = pet == 13 || pet == 16 || pet == 17;
            if (meshes[(int)Part.Pet])
            {
                Turn(Part.Pet, -back * 0.7f, 22f * Mathf.Round(Wave(0.55f) * 1.4f), 0f);
                joints[(int)Part.Pet].localPosition = homes[(int)Part.Pet] + new Vector3(0f, flies ? 0.06f + 0.05f * Wave(3f) : Mathf.Max(0f, Wave(0.9f) - 0.9f) * 0.5f + going * 0.02f * Mathf.Abs(Mathf.Cos(step)), 0f);
            }

            // Eyes shut for a moment now and then.
            blinkIn -= seconds;
            if (blinkIn < -0.13f) blinkIn = Random.Range(1.6f, 5f);
            if (meshes[(int)Part.Lid]) joints[(int)Part.Lid].gameObject.SetActive(blinkIn < 0f);
        }
    }

    /// <summary>Sews suits aside, so that the picture never stands still.</summary>
    sealed class Sewing
    {
        System.Threading.Tasks.Task<Suit> work;
        Persona sewn, next;
        Block[] over;

        /// <param name="worn">Armour over it by <see cref="Slot"/>, or null.</param>
        public void Order(Persona looks, Block[] worn = null) => (next, over) = (looks.Copy(), worn);
        public bool Busy => work != null || next != null;

        /// <summary>Gives what is ready. Only the last order counts.</summary>
        public bool Ready(out Persona looks, out Suit suit)
        {
            (looks, suit) = (sewn, null);
            if (work != null && work.IsCompleted)
            {
                suit = work.Result;
                work = null;
            }
            if (work == null && next != null)
            {
                Persona wanted = sewn = next;
                next = null;
                Block[] worn = over;
                work = System.Threading.Tasks.Task.Run(() => Tailor.Sew(wanted, worn));
            }
            return suit != null;
        }
    }
}
