using System;
using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>
    /// Where a tool is at one moment of a movement. The place is in centimetres from between the shoulders: to the right, up,
    /// ahead. Degrees: how far it leans ahead (90 points forward), where it points to the side, how the edge is turned about the
    /// handle, and how all of it leans in the picture.
    /// </summary>
    readonly struct Frame
    {
        public readonly float Time;
        public readonly Vector3 At;
        public readonly Vector4 Turn;
        /// <summary>What the moving part does: a string is drawn, a lever pulled, a sling turned round.</summary>
        public readonly float Work;
        /// <summary>Degrees the body bows, and turns to the right.</summary>
        public readonly float Lean, Twist;
        /// <summary>Where on the tool the left hand is, in its own small units, when it is not at its usual place.</summary>
        public readonly Vector3? Left;

        public Frame(float time, float x, float y, float z, float pitch, float yaw, float edge, float roll, float work, float lean, float twist, Vector3? left)
        {
            (Time, At, Turn, Work, Lean, Twist, Left) = (time, new Vector3(x, y, z) / 100f, new Vector4(pitch, yaw, edge, roll), work, lean, twist, left);
        }
    }

    /// <summary>How a tool is held now.</summary>
    struct Pose
    {
        public Vector3 At, Left;
        public Quaternion Turn;
        public float Work, Lean, Twist;

        public static Pose Mix(in Pose a, in Pose b, float t) => new Pose
        {
            At = Vector3.LerpUnclamped(a.At, b.At, t), Left = Vector3.LerpUnclamped(a.Left, b.Left, t), Turn = Quaternion.SlerpUnclamped(a.Turn, b.Turn, t),
            Work = Mathf.LerpUnclamped(a.Work, b.Work, t), Lean = Mathf.LerpUnclamped(a.Lean, b.Lean, t), Twist = Mathf.LerpUnclamped(a.Twist, b.Twist, t)
        };
    }

    /// <summary>
    /// All movements of one kind of tool or weapon: how it is held, carried, taken out, and one or more blows that follow
    /// each other. In a blow the time runs from 0 to 1 until it lands, and from 1 to 2 until the hand is ready again.
    /// </summary>
    sealed class Motion
    {
        public Frame Ready, Carry;
        public Frame[][] Blows;
        public Frame[] Reload;
        /// <summary>Where the left hand holds on, in the small units of <see cref="Smith"/>; null when it carries the lamp.</summary>
        public Vector3? Left;
        /// <summary>Along what each fist closes, and what the right one holds when it is not the middle.</summary>
        public Vector3 LeftWay = Vector3.up, Grip, GripWay = Vector3.up;
        /// <summary>Whether it is carried with both hands too.</summary>
        public bool Both;
        /// <summary>From here to here a blade leaves a gleam in the air.</summary>
        public Vector3 Base, Tip;
        /// <summary>When the next thing to throw or to shoot comes into the hand.</summary>
        public float Back = 1.6f;
        /// <summary>Degrees it is spun while it is taken out.</summary>
        public float Flourish = -55f;
        public Vector3 Muzzle;
        /// <summary>The sound of the blow, and of loading.</summary>
        public string Sound = "swing", Loading;
        public float Loud = 0.8f, LoadAt = 1.3f;
        /// <summary>Goes on as long as the button is held, without separate blows.</summary>
        public bool Steady;
        /// <summary>How much higher it is held before the eyes than outside, in metres, to be seen at all.</summary>
        public float Lift;

        static readonly Motion[] all = new Motion[Arms.Kinds];
        public static Motion Of(ArmKind kind) => all[(int)kind] ??= Make(kind);

        static Frame K(float time, float x, float y, float z, float pitch, float yaw = 0f, float edge = 0f, float roll = 0f, float work = 0f, float lean = 0f, float twist = 0f, Vector3? left = null) =>
            new Frame(time, x, y, z, pitch, yaw, edge, roll, work, lean, twist, left);
        static Vector3 U(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>From the ready pose through these and back to it.</summary>
        static Frame[] Blow(Frame ready, params Frame[] through)
        {
            var track = new Frame[through.Length + 2];
            track[0] = At(ready, 0f);
            through.CopyTo(track, 1);
            // Whole turns are not turned back.
            Frame last = through[through.Length - 1];
            Vector4 end = ready.Turn;
            for (int i = 0; i < 4; i++) end[i] += 360f * Mathf.Round((last.Turn[i] - end[i]) / 360f);
            track[track.Length - 1] = new Frame(2f, ready.At.x * 100f, ready.At.y * 100f, ready.At.z * 100f, end.x, end.y, end.z, end.w, ready.Work, 0f, ready.Twist, ready.Left);
            return track;
        }

        static Frame At(Frame key, float time) => new Frame(time, key.At.x * 100f, key.At.y * 100f, key.At.z * 100f, key.Turn.x, key.Turn.y, key.Turn.z, key.Turn.w, key.Work, key.Lean, key.Twist, key.Left);

        /// <summary>The pose at a time, with soft curves through all keys.</summary>
        public Pose Sample(Frame[] track, float time)
        {
            int i = 0;
            while (i < track.Length - 2 && track[i + 1].Time <= time) i++;
            Frame a = track[i], b = track[i + 1], before = track[Math.Max(0, i - 1)], after = track[Math.Min(track.Length - 1, i + 2)];
            float span = Mathf.Max(0.001f, b.Time - a.Time), t = Mathf.Clamp01((time - a.Time) / span);
            float Curve(float p, float q, float r, float s)
            {
                // The speed at a key is that between its neighbours, but nothing swings beyond where it should turn back.
                float m = i == 0 || (q - p) * (r - q) <= 0f ? 0f : (r - p) / Mathf.Max(0.001f, b.Time - before.Time) * span;
                float n = i + 2 >= track.Length || (r - q) * (s - r) <= 0f ? 0f : (s - q) / Mathf.Max(0.001f, after.Time - a.Time) * span;
                float limit = 3f * Mathf.Abs(r - q);
                (m, n) = (Mathf.Clamp(m, -limit, limit), Mathf.Clamp(n, -limit, limit));
                float t2 = t * t, t3 = t2 * t;
                return (2f * t3 - 3f * t2 + 1f) * q + (t3 - 2f * t2 + t) * m + (3f * t2 - 2f * t3) * r + (t3 - t2) * n;
            }
            Vector3 at = default, left = default, usual = Left ?? Vector3.zero;
            Vector4 turn = default;
            for (int k = 0; k < 3; k++) at[k] = Curve(before.At[k], a.At[k], b.At[k], after.At[k]);
            for (int k = 0; k < 3; k++) left[k] = Curve((before.Left ?? usual)[k], (a.Left ?? usual)[k], (b.Left ?? usual)[k], (after.Left ?? usual)[k]);
            for (int k = 0; k < 4; k++) turn[k] = Curve(before.Turn[k], a.Turn[k], b.Turn[k], after.Turn[k]);
            return new Pose
            {
                At = at, Left = left, Turn = Turned(turn), Work = Curve(before.Work, a.Work, b.Work, after.Work),
                Lean = Curve(before.Lean, a.Lean, b.Lean, after.Lean), Twist = Curve(before.Twist, a.Twist, b.Twist, after.Twist)
            };
        }

        /// <summary>Across the body against a blow.</summary>
        public Pose Guard => Still(Left == null ? Across : AcrossBoth);

        public Pose Still(in Frame key) => new Pose { At = key.At, Left = key.Left ?? Left ?? Vector3.zero, Turn = Turned(key.Turn), Work = key.Work, Lean = key.Lean, Twist = key.Twist };

        static Quaternion Turned(Vector4 turn) => Quaternion.Euler(0f, 0f, -turn.w) * Quaternion.Euler(0f, turn.y, 0f) * Quaternion.Euler(turn.x, 0f, 0f) * Quaternion.Euler(0f, turn.z, 0f);

        static readonly Frame Across = K(0, 22, -20, 44, 66, -74, 0, 6, 0, -3, 10), AcrossBoth = K(0, 26, -18, 42, 58, -70, 0, 6, 0, -3, 12);
        static readonly Frame OneHand = K(0, 34, -52, 24, 48, -6), Pole = K(0, 40, -34, 20, 4, 0), Gun = K(0, 14, -42, 28, -38, -48);

        static Motion Make(ArmKind kind)
        {
            var m = new Motion { Carry = OneHand };
            Frame r;
            switch (kind)
            {
                // ---- Tools
                case ArmKind.Pick:
                    m.Ready = r = K(0, 33, -36, 42, 14, -14, 0, 6);
                    m.Blows = new[]
                    {
                        Blow(r, K(.62f, 36, 4, 16, -48, 6, 0, 4, 0, -5, 12), K(1, 18, -22, 62, 78, -8, 0, 0, 0, 9, -8), K(1.18f, 19, -24, 58, 66, -8, 0, 0, 0, 8, -6)),
                        Blow(r, K(.62f, 46, -4, 18, -30, 34, -10, 18, 0, -3, 18), K(1, 16, -26, 60, 80, -20, -16, 8, 0, 8, -12), K(1.18f, 18, -27, 56, 68, -16, -12, 8, 0, 7, -9))
                    };
                    (m.Base, m.Tip) = (U(0, 21, 4), U(0, 21, 11));
                    break;
                case ArmKind.Hatchet:
                    m.Ready = r = K(0, 32, -36, 42, 16, -12, 0, 8);
                    m.Blows = new[]
                    {
                        // From the right, then from the left, as one fells a tree.
                        Blow(r, K(.6f, 54, -8, 20, 20, 70, -40, 10, 0, -2, 24), K(1, 12, -24, 60, 82, 0, -72, 0, 0, 6, -14), K(1.2f, 15, -24, 57, 74, 6, -70, 0, 0, 5, -10)),
                        Blow(r, K(.6f, -6, -2, 28, 10, -60, 50, -12, 0, -2, -22), K(1, 14, -26, 60, 84, 4, 64, 0, 0, 6, 12), K(1.2f, 12, -26, 57, 76, -4, 62, 0, 0, 5, 8))
                    };
                    (m.Base, m.Tip) = (U(0, 12, 6), U(0, 19, 7));
                    break;
                case ArmKind.Spade:
                    m.Left = U(0, 8, 0);
                    m.Ready = r = K(0, 26, -36, 26, 62, -14, 0, 0, 0, 0, 14);
                    m.Carry = Pole;
                    // Down into the earth, and up with it.
                    m.Blows = new[] { Blow(r, K(.5f, 28, -14, 14, 96, -8, 0, 0, 0, -4, 16), K(1, 16, -38, 48, 122, -4, 0, 0, 0, 16, 2), K(1.35f, 18, -42, 34, 84, -6, 0, 0, 0, 12, 4), K(1.7f, 30, -22, 30, 48, 34, 60, 0, 0, 0, 26)) };
                    (m.Sound, m.Lift) = ("stab", 0.2f);
                    break;
                case ArmKind.Sledge:
                    m.Left = U(0, -8, 0);
                    m.Ready = r = K(0, 24, -30, 36, 4, -24, 0, 14, 0, 0, 10);
                    m.Carry = K(0, 26, -20, 14, -62, 24, 0, 0);
                    m.Blows = new[] { Blow(r, K(.55f, 22, 16, 4, -70, 6, 0, 0, 0, -10, 10), K(.72f, 20, 18, 4, -76, 4, 0, 0, 0, -12, 8), K(1, 8, -26, 58, 86, -2, 0, 0, 0, 20, -4), K(1.2f, 8, -22, 54, 72, -2, 0, 0, 0, 17, -3), K(1.4f, 10, -28, 54, 80, -4, 0, 0, 0, 14, 0)) };
                    (m.Base, m.Tip, m.Sound) = (U(0, 16, 0), U(0, 23, 6), "heavy");
                    break;
                case ArmKind.Drill:
                    m.Left = U(-4.6f, 3.5f, 4.3f);
                    m.LeftWay = Vector3.right;
                    m.Ready = r = K(0, 18, -38, 32, -4, -6, 0, 0);
                    m.Carry = K(0, 18, -46, 24, 30, -30);
                    m.Blows = new[] { Blow(r, K(1, 14, -32, 48, 2, -4, 0, 0, 1, 8, -2)) };
                    (m.Steady, m.Sound, m.Loud, m.Lift) = (true, "drill", 0.55f, 0.15f);
                    break;
                case ArmKind.Sickle:
                    m.Ready = r = K(0, 32, -32, 42, 10, -30, 0, 12);
                    m.Blows = new[]
                    {
                        // Round and towards oneself.
                        Blow(r, K(.45f, 48, -22, 34, 60, 60, -80, 0, 0, 2, 20), K(1, 14, -36, 62, 84, -10, -92, 0, 0, 10, -8), K(1.35f, -12, -38, 36, 88, -80, -92, 0, 0, 8, -26)),
                        Blow(r, K(.5f, 40, 6, 24, -30, 20, 0, 0, 0, -4, 10), K(1, 20, -22, 62, 70, -4, 0, 0, 0, 10, -4), K(1.35f, 24, -44, 32, 100, -6, 0, 0, 0, 10, 4))
                    };
                    (m.Base, m.Tip) = (U(0, 12, 2), U(0, 8, 11));
                    break;

                case ArmKind.Hoe:
                    m.Left = U(0, -6, 0);
                    m.Ready = r = K(0, 26, -32, 36, 20, -18, 0, 8, 0, 0, 12);
                    m.Carry = Pole;
                    // Into the earth ahead, and towards oneself.
                    m.Blows = new[] { Blow(r, K(.55f, 26, 2, 14, -40, 8, 0, 0, 0, -6, 12), K(1, 12, -34, 58, 92, -4, 0, 0, 0, 20, -4), K(1.25f, 13, -37, 46, 94, -4, 0, 0, 0, 20, -2), K(1.5f, 16, -38, 30, 84, -6, 0, 0, 0, 14, 4)) };
                    (m.Base, m.Tip, m.Sound) = (U(0, 14, 6), U(0, 21, 6), "stab");
                    break;

                // ---- One hand
                case ArmKind.Dagger:
                    m.Ready = r = K(0, 28, -32, 42, 42, -22, 0, 12);
                    m.Blows = new[]
                    {
                        Blow(r, K(.5f, 36, -30, 18, 76, -12, 0, 0, 0, -2, 16), K(1, 8, -20, 78, 94, -4, 0, 0, 0, 12, -14)),
                        Blow(r, K(.5f, -8, -20, 36, 74, -96, 90, 0, 0, 0, -18), K(1, 14, -20, 66, 88, -4, 90, 0, 0, 8, 4), K(1.3f, 44, -24, 40, 84, 70, 90, 0, 0, 2, 22)),
                        // Turned about in the fist and down from above.
                        Blow(r, K(.55f, 30, 12, 26, 150, -10, 180, 0, 0, -6, 10), K(1, 14, -26, 60, 200, -6, 180, 0, 0, 16, -8), K(1.3f, 16, -34, 50, 210, -8, 180, 0, 0, 12, -4))
                    };
                    (m.Base, m.Tip, m.Sound, m.Flourish) = (U(0, 6, 0), U(0, 17, 0), "stab", 360f);
                    break;
                case ArmKind.Sword:
                    m.Ready = r = K(0, 32, -35, 42, 22, -10, 0, 10);
                    m.Blows = new[]
                    {
                        Blow(r, K(.6f, 52, -6, 24, 16, 64, -66, 0, 0, -3, 26), K(1, 14, -22, 64, 84, 2, -84, 0, 0, 8, -6), K(1.26f, -20, -34, 42, 96, -84, -88, 0, 0, 6, -30)),
                        Blow(r, K(.6f, -18, -14, 34, 60, -110, 84, 0, 0, 2, -28), K(1, 12, -20, 66, 84, -4, 86, 0, 0, 6, 4), K(1.26f, 48, -12, 38, 74, 78, 88, 0, 0, 0, 28)),
                        Blow(r, K(.62f, 30, 18, 14, -62, 4, 0, 0, 0, -8, 8), K(1, 14, -20, 66, 86, -3, 0, 0, 0, 16, -6), K(1.26f, 12, -46, 50, 116, -6, 0, 0, 0, 16, -4))
                    };
                    (m.Base, m.Tip) = (U(0, 8, 0), U(0, 34, 0));
                    break;
                case ArmKind.Sabre:
                    m.Ready = r = K(0, 33, -30, 44, 6, -28, 0, 16);
                    m.Blows = new[]
                    {
                        Blow(r, K(.55f, 46, 12, 22, -34, 40, -30, 0, 0, -4, 20), K(1, 12, -20, 64, 76, -6, -48, 0, 0, 10, -8), K(1.25f, -16, -44, 44, 112, -62, -50, 0, 0, 10, -28)),
                        Blow(r, K(.55f, -16, -44, 38, 112, -70, 132, 0, 0, 6, -26), K(1, 14, -18, 64, 74, 2, 130, 0, 0, 4, 2), K(1.25f, 44, 10, 32, 0, 50, 130, 0, 0, -4, 24)),
                        // A whole wheel beside the shoulder, and then the strongest cut.
                        Blow(r, K(.3f, 38, -16, 36, -110, 10, 0, 0, 0, -4, 16), K(.62f, 42, 4, 26, -290, 16, -20, 0, 0, -6, 24), K(.8f, 44, 10, 24, -390, 30, -50, 0, 0, -4, 26), K(1, 10, -22, 68, -274, -4, -70, 0, 0, 14, -12), K(1.25f, -24, -38, 44, -262, -86, -80, 0, 0, 12, -36))
                    };
                    (m.Base, m.Tip, m.Flourish) = (U(0, 8, 2), U(0, 34, -4), 360f);
                    break;
                case ArmKind.Rapier:
                    // The point always looks at the other one.
                    m.Ready = r = K(0, 30, -28, 46, 76, -8, 0, 0, 0, 0, 14);
                    m.Blows = new[]
                    {
                        Blow(r, K(.5f, 34, -26, 26, 86, -8, 0, 0, 0, -4, 26), K(1, 8, -18, 92, 91, -2, 0, 0, 0, 16, -18)),
                        Blow(r, K(.5f, 26, 0, 30, 94, -2, 90, 0, 0, -2, 22), K(1, 6, -8, 88, 96, 0, 90, 0, 0, 14, -16)),
                        Blow(r, K(.25f, 26, -34, 46, 60, 4, 0, 0, 0, 0, 16), K(.45f, 34, -36, 42, 74, 14, 0, 0, 0, 0, 18), K(.65f, 36, -24, 32, 92, 4, 0, 0, 0, -4, 24), K(1, 10, -28, 92, 86, -3, 0, 0, 0, 20, -20))
                    };
                    (m.Base, m.Tip, m.Sound) = (U(0, 26, 0), U(0, 42, 0), "stab");
                    break;
                case ArmKind.Mace:
                    m.Ready = r = K(0, 34, -34, 42, 10, -8, 0, 10);
                    m.Blows = new[]
                    {
                        Blow(r, K(.62f, 40, 12, 14, -54, 14, 0, 0, 0, -6, 18), K(1, 14, -22, 64, 84, -4, 0, 0, 0, 14, -10), K(1.14f, 16, -16, 60, 60, -4, 0, 0, 0, 12, -8), K(1.3f, 16, -26, 58, 76, -6, 0, 0, 0, 9, -5)),
                        Blow(r, K(.62f, 58, -20, 22, 66, 86, -60, 0, 0, 0, 30), K(1, 14, -24, 62, 82, 0, -80, 0, 0, 6, -12), K(1.14f, 20, -24, 58, 78, 14, -78, 0, 0, 5, -6))
                    };
                    (m.Base, m.Tip, m.Sound) = (U(0, 14, 0), U(0, 24, 0), "heavy");
                    break;
                case ArmKind.Flail:
                    m.Ready = r = K(0, 34, -30, 44, 24, -10, 0, 8);
                    m.Blows = new[]
                    {
                        // The ball is swung round over the head first.
                        Blow(r, K(.3f, 34, 6, 30, -6, 30, 0, 0, 1, -4, 14), K(.5f, 26, 12, 22, -20, -20, 0, 0, 1, -5, 4), K(.75f, 38, 12, 18, -40, 20, 0, 0, 1, -6, 18), K(1, 14, -18, 62, 72, -4, 0, 0, 0, 14, -10), K(1.3f, 8, -40, 48, 100, -24, 0, 0, 0, 12, -14)),
                        Blow(r, K(.4f, 52, -8, 22, 20, 70, -60, 0, 1, 0, 28), K(.7f, 56, -14, 18, 50, 90, -80, 0, 1, 0, 32), K(1, 12, -20, 62, 78, -10, -80, 0, 0, 6, -12), K(1.35f, -24, -28, 36, 88, -96, -80, 0, 0, 4, -34))
                    };
                    m.Sound = "chain";
                    break;
                case ArmKind.Claws:
                    m.Ready = r = K(0, 30, -30, 44, -14, -12, 0, 14);
                    m.Carry = K(0, 36, -52, 18, 36, -8);
                    m.Blows = new[]
                    {
                        Blow(r, K(.5f, 46, 2, 26, -58, 24, 20, 0, 0, 0, 18), K(1, 8, -20, 70, 8, -18, 0, 0, 0, 10, -14), K(1.35f, -8, -46, 48, 46, -44, 0, 0, 0, 8, -18)),
                        Blow(r, K(.5f, 40, -48, 22, 30, 6, 0, 0, 0, 4, 20), K(1, 10, -16, 74, -8, -6, 90, 0, 0, 6, -14), K(1.35f, 14, 0, 50, -46, -10, 90, 0, 0, 0, -8))
                    };
                    (m.Base, m.Tip) = (U(0, 0, 9), U(0, 0, 16));
                    break;
                case ArmKind.Whip:
                    m.Ready = r = K(0, 34, -34, 42, 40, -6, 0, 6);
                    m.Blows = new[]
                    {
                        Blow(r, K(.55f, 42, 18, 2, -86, 14, 0, 0, 1, -8, 22), K(1, 14, -8, 70, 84, -2, 0, 0, 2, 12, -14), K(1.25f, 18, -26, 58, 96, -4, 0, 0, 1.4f, 8, -8)),
                        Blow(r, K(.55f, 64, -2, 10, 66, 104, 0, 0, 1, 0, 34), K(1, 10, -14, 68, 86, -6, 0, 0, 2, 6, -16), K(1.25f, -14, -24, 48, 88, -50, 0, 0, 1.4f, 4, -26))
                    };
                    (m.Sound, m.Loud) = ("whip", 0.7f);
                    break;

                // ---- Two hands
                case ArmKind.Greatsword:
                    m.Left = U(0, -9, 0);
                    m.Ready = r = K(0, 20, -34, 38, 18, -22, 0, 14, 0, 0, 12);
                    m.Carry = K(0, 26, -20, 14, -66, 26, 180, 0);
                    m.Blows = new[]
                    {
                        // Great circles that the whole body goes along with.
                        Blow(r, K(.45f, 44, -20, 12, 62, 100, -80, 0, 0, 2, 40), K(.65f, 46, -18, 8, 72, 122, -86, 0, 0, 3, 46), K(1, 14, -22, 60, 86, 4, -90, 0, 0, 8, -6), K(1.25f, -24, -24, 34, 88, -98, -90, 0, 0, 5, -44)),
                        Blow(r, K(.5f, -20, -16, 24, 74, -126, 90, 0, 0, 3, -44), K(1, 12, -18, 60, 84, -2, 90, 0, 0, 6, 4), K(1.25f, 44, -14, 22, 80, 104, 90, 0, 0, 2, 44)),
                        Blow(r, K(.5f, 14, 22, 4, -78, 0, 0, 0, 0, -14, 6), K(.68f, 14, 24, 2, -88, 0, 0, 0, 0, -15, 6), K(1, 8, -18, 62, 86, 0, 0, 0, 0, 22, -2), K(1.25f, 8, -46, 52, 112, 0, 0, 0, 0, 24, 0))
                    };
                    (m.Base, m.Tip, m.Sound) = (U(0, 14, 0), U(0, 50, 0), "heavy");
                    break;
                case ArmKind.Battleaxe:
                    m.Left = U(0, -9, 0);
                    m.Ready = r = K(0, 22, -32, 36, 6, -26, 0, 18, 0, 0, 12);
                    m.Carry = K(0, 26, -20, 14, -62, 24);
                    m.Blows = new[]
                    {
                        Blow(r, K(.6f, 46, 12, 8, -46, 50, -26, 0, 0, -8, 32), K(1, 10, -20, 60, 80, -6, -38, 0, 0, 14, -10), K(1.25f, -18, -48, 40, 116, -56, -40, 0, 0, 16, -34)),
                        // It has two edges: back up along the same way.
                        Blow(r, K(.55f, -20, -50, 34, 122, -64, -40, 0, 0, 16, -36), K(1, 14, -16, 60, 72, 2, -40, 0, 0, 4, 2), K(1.25f, 46, 14, 24, -4, 56, -36, 0, 0, -6, 32))
                    };
                    (m.Base, m.Tip, m.Sound) = (U(0, 12, 6), U(0, 26, 8), "heavy");
                    break;
                case ArmKind.Hammer:
                    m.Left = U(0, -9, 0);
                    m.Ready = r = K(0, 22, -36, 36, -4, -32, 0, 20, 0, 0, 14);
                    m.Carry = K(0, 26, -20, 14, -60, 26);
                    m.Blows = new[]
                    {
                        // Far back, a moment of weight, and down to the ground.
                        Blow(r, K(.5f, 28, 18, -2, -84, 14, 0, 0, 0, -14, 16), K(.74f, 26, 20, -4, -94, 10, 0, 0, 0, -17, 14), K(1, 8, -30, 60, 92, -2, 0, 0, 0, 28, -6), K(1.12f, 8, -24, 58, 80, -2, 0, 0, 0, 25, -6), K(1.35f, 9, -32, 56, 90, -4, 0, 0, 0, 22, -4), K(1.6f, 14, -34, 46, 60, -14, 0, 0, 0, 10, 4)),
                        // Once around oneself.
                        Blow(r, K(.4f, 48, -34, 10, 84, 110, -80, 0, 0, 6, 42), K(.7f, 50, -34, 4, 92, 134, -88, 0, 0, 8, 50), K(1, 12, -26, 60, 88, 0, -90, 0, 0, 10, -10), K(1.25f, -26, -18, 34, 74, -112, -90, 0, 0, 2, -50))
                    };
                    (m.Base, m.Tip, m.Sound) = (U(0, 16, 4), U(0, 26, 8), "heavy");
                    break;
                case ArmKind.Spear:
                    m.Lift = 0.08f;
                    m.Left = U(0, 9, 0);
                    m.Ready = r = K(0, 28, -32, 16, 80, -10, 0, 0, 0, 0, 24);
                    m.Carry = Pole;
                    m.Blows = new[]
                    {
                        Blow(r, K(.5f, 34, -32, -6, 84, -8, 0, 0, 0, -4, 36), K(1, 12, -24, 52, 90, -3, 0, 0, 0, 14, -4)),
                        // Over the shoulder.
                        Blow(r, K(.55f, 34, 6, -4, 92, -6, 0, 0, 0, -6, 36), K(1, 12, -4, 54, 102, -2, 0, 0, 0, 16, -4)),
                        Blow(r, K(.5f, 40, -26, 10, 76, 60, 0, 0, 0, 0, 40), K(1, 14, -26, 40, 88, 0, 0, 0, 0, 8, 6), K(1.25f, -4, -28, 26, 88, -58, 0, 0, 0, 4, -20))
                    };
                    (m.Base, m.Tip, m.Sound) = (U(0, 26, 0), U(0, 40, 0), "stab");
                    break;
                case ArmKind.Halberd:
                    m.Left = U(0, -10, 0);
                    m.Ready = r = K(0, 24, -26, 32, 16, -18, 0, 10, 0, 0, 16);
                    m.Carry = Pole;
                    m.Blows = new[]
                    {
                        Blow(r, K(.62f, 26, 12, 8, -50, 10, 0, 0, 0, -10, 18), K(1, 10, -20, 54, 84, -4, 0, 0, 0, 20, -4), K(1.25f, 10, -44, 46, 106, -8, 0, 0, 0, 20, -4)),
                        Blow(r, K(.5f, 28, -26, -2, 86, -4, 0, 0, 0, -4, 32), K(1, 10, -20, 62, 91, -2, 0, 0, 0, 14, -8)),
                        // Hooks with the back and pulls.
                        Blow(r, K(.5f, 40, -10, 28, 60, 40, 150, 0, 0, 0, 30), K(1, 14, -22, 60, 84, -8, 200, 0, 0, 10, -6), K(1.35f, 22, -34, 20, 82, -14, 190, 0, 0, -4, 18))
                    };
                    (m.Base, m.Tip, m.Sound) = (U(0, 24, 7), U(0, 34, 8), "heavy");
                    break;
                case ArmKind.Scythe:
                    m.Left = U(0, -11, 4);
                    m.Ready = r = K(0, 24, -24, 34, -6, -40, 0, 16, 0, 0, 18);
                    m.Carry = Pole;
                    m.Blows = new[]
                    {
                        // As in a meadow: low and all the way round.
                        Blow(r, K(.55f, 46, -26, 10, 60, 112, -88, 0, 0, 8, 44), K(1, 12, -34, 54, 84, 6, -92, 0, 0, 14, -4), K(1.3f, -26, -34, 26, 84, -110, -92, 0, 0, 10, -48)),
                        Blow(r, K(.55f, -20, -18, 22, 66, -124, 88, 0, 0, 6, -44), K(1, 12, -26, 54, 82, -4, 92, 0, 0, 10, 4), K(1.3f, 44, -20, 18, 76, 104, 90, 0, 0, 4, 46)),
                        Blow(r, K(.6f, 20, 18, 4, -64, 4, 0, 0, 0, -12, 8), K(1, 8, -14, 56, 70, -2, 0, 0, 0, 20, -4), K(1.35f, 12, -36, 24, 88, -6, 0, 0, 0, 14, 6))
                    };
                    (m.Base, m.Tip, m.Sound) = (U(0, 26, 6), U(0, 24, 26), "heavy");
                    break;

                // ---- What shoots and flies
                case ArmKind.Bow:
                case ArmKind.Longbow:
                {
                    bool longer = kind == ArmKind.Longbow;
                    m.Left = U(0, 0, longer ? -8f : -3.6f);
                    m.LeftWay = Vector3.up;
                    m.Ready = r = longer ? K(0, 24, -28, 52, 0, -8, 0, 12) : K(0, 25, -30, 50, 0, -10, 0, -22);
                    m.Carry = K(0, 36, -50, 22, 62, -10);
                    float up = longer ? 4f : -14f;
                    m.Blows = new[]
                    {
                        Blow(r, K(.7f, 15, -14, 62, -2, -3, 0, up, 0.92f, -4, 26), K(.9f, 14, -13, 62, -1, -2, 0, up, 1, -5, 28), K(1, 14, -13, 62, 0, -2, 0, up, 1, -5, 28),
                            K(1.05f, 15, -14, 64, 3, -2, 0, up, 0, -3, 24, U(-4, 1, -16)), K(1.35f, 22, -26, 54, 0, -6, 0, up, 0, 0, 8, U(-13, -13, -20)), K(1.7f, 25, -30, 50, 0, -8, 0, r.Turn.w, 0, 0, 2, U(-3, -2, -10)))
                    };
                    (m.Back, m.Sound) = (1.5f, longer ? "longbow" : "bow");
                    m.Muzzle = U(0, 0, 24);
                    break;
                }
                case ArmKind.Crossbow:
                    m.Lift = 0.08f;
                    m.Left = U(-1, 1.4f, 10);
                    m.LeftWay = Vector3.forward;
                    m.Ready = r = K(0, 17, -27, 30, -1, -4, 0, 0, 1);
                    m.Carry = Gun;
                    m.Both = true;
                    m.Blows = new[]
                    {
                        Blow(r, K(1, 16, -26, 31, 0, -3, 0, 0, 1), K(1.05f, 17, -23, 21, -9, -3, 0, 3, 0, -6), K(1.2f, 17, -30, 30, 10, -6, 0, 0, 0),
                            // Down with it, and the string back.
                            K(1.35f, 20, -34, 34, 44, -20, 0, 10, 0, 10, 0, U(0, 4, 13)), K(1.6f, 20, -30, 30, 40, -20, 0, 10, 1, -4, 0, U(0, 4.6f, 4)), K(1.75f, 19, -31, 32, 24, -16, 0, 6, 1, 2, 0, U(-9, -8, 2)), K(1.87f, 18, -29, 31, 12, -10, 0, 2, 1, 2, 0, U(0, 4.6f, 9)))
                    };
                    (m.Back, m.Sound, m.Loading, m.LoadAt, m.Muzzle) = (1.8f, "twang", "ratchet", 1.35f, U(0, 3, 20));
                    break;
                case ArmKind.Repeater:
                    m.Lift = 0.05f;
                    m.Left = U(-1, 1.4f, 9);
                    m.LeftWay = Vector3.forward;
                    m.Ready = r = K(0, 20, -32, 32, -1, -6);
                    m.Carry = Gun;
                    m.Both = true;
                    m.Blows = new[] { Blow(r, K(1, 20, -31, 32, 0, -5), K(1.25f, 20, -30, 26, -5, -5, 0, 2, 1, -2), K(1.6f, 20, -32, 33, 1, -6, 0, 0, 0)) };
                    m.Reload = Blow(r, K(.3f, 18, -30, 34, -10, -30, 0, 34, 1, 0, 0, U(-2, 10, 6)), K(.6f, 18, -30, 34, -12, -32, 0, 38, 1, 0, 0, U(-16, -10, 0)), K(1, 18, -30, 34, -10, -30, 0, 34, 1, 0, 0, U(-4, 18, 6)), K(1.15f, 18, -35, 34, -4, -28, 0, 30, 0, 4, 0, U(0, 10, 6)), K(1.45f, 20, -30, 28, -6, -6, 0, 0, 1), K(1.65f, 20, -33, 33, 1, -6, 0, 0, 0));
                    (m.Sound, m.Loading, m.LoadAt, m.Muzzle) = ("twang", "ratchet", 1.1f, U(0, 3, 18));
                    break;
                case ArmKind.Sling:
                    m.Ready = r = K(0, 33, -18, 44, 6, -6, 0, 8);
                    m.Carry = K(0, 36, -40, 22, 20, -6);
                    m.Blows = new[]
                    {
                        // Twice round beside the head, and off it goes.
                        Blow(r, K(.25f, 36, 2, 34, 0, 0, 0, 0, .3f, -2, 14), K(.6f, 38, 10, 28, 0, 0, 0, 0, 1.3f, -4, 18), K(1, 18, 0, 62, 30, -2, 0, 0, 2.62f, 10, -14), K(1.4f, 22, -26, 54, 40, -8, 0, 0, 3.1f, 6, -10), K(1.7f, 32, -22, 44, 10, -8, 0, 0, 3))
                    };
                    (m.Back, m.Sound) = (1.75f, "throw");
                    break;
                case ArmKind.Knives:
                    m.Ready = r = K(0, 31, -28, 42, 14, -14, 0, 10);
                    m.Blows = new[]
                    {
                        Blow(r, K(.5f, 40, 12, 14, -58, 10, 0, 0, 0, -4, 18), K(1, 14, -8, 70, 84, -3, 0, 0, 0, 10, -14), K(1.25f, 6, -34, 56, 100, -20, 0, 0, 0, 8, -16), K(1.6f, 34, -58, 24, 20, 0)),
                        // From the hip, flat.
                        Blow(r, K(.5f, -8, -30, 30, 80, -110, 90, 0, 0, 2, -22), K(1, 16, -20, 68, 90, -2, 90, 0, 0, 8, 4), K(1.25f, 44, -20, 46, 88, 60, 90, 0, 0, 2, 20), K(1.6f, 34, -58, 24, 20, 0))
                    };
                    (m.Base, m.Tip, m.Sound, m.Flourish, m.Loud) = (U(0, 4, 0), U(0, 13, 0), "throw", 720f, 0.6f);
                    break;
                case ArmKind.Javelin:
                    m.Ready = r = K(0, 38, -6, 22, 86, -8, 0, 0, 0, 0, 16);
                    m.Carry = Pole;
                    m.Blows = new[] { Blow(r, K(.6f, 46, 2, -14, 80, -6, 0, 0, 0, -10, 40), K(1, 16, 2, 68, 90, -2, 0, 0, 0, 18, -26), K(1.2f, 6, -30, 58, 110, -14, 0, 0, 0, 18, -28), K(1.6f, 42, -58, 2, 50, 10, 0, 0, 0, 0, 24)) };
                    (m.Back, m.Sound) = (1.55f, "throw");
                    break;
                case ArmKind.Boomerang:
                    m.Grip = U(0, -5.5f, -3.4f);
                    m.Ready = r = K(0, 31, -26, 42, 8, -24, 0, 14);
                    m.Blows = new[] { Blow(r, K(.6f, 56, -8, 16, 24, 80, -40, 0, 0, 0, 36), K(1, 14, -14, 68, 76, -10, -80, 0, 0, 8, -16), K(1.2f, -14, -26, 50, 86, -60, -80, 0, 0, 6, -28), K(1.6f, 22, -20, 52, 10, -10, 0, 0, 0, 0, 0)) };
                    // Caught out of the air.
                    m.Reload = Blow(r, K(.5f, 20, -8, 62, -10, -20, 0, 0, 0, 4, -4), K(1, 26, -20, 40, -30, 10, 0, 0, 0, -3, 12));
                    (m.Back, m.Sound) = (9f, "throw");
                    break;
                case ArmKind.Pistol:
                    m.Ready = r = K(0, 28, -26, 50, -2, -5);
                    m.Carry = K(0, 36, -48, 24, 40, -4);
                    m.Blows = new[]
                    {
                        Blow(r, K(1, 26, -24, 52, -1, -4), K(1.03f, 28, -14, 40, -42, -4, 0, 6, 0, -5, 8), K(1.14f, 28, -24, 48, -6, -5, 0, 0, 0, 0, 2),
                            // Pours, rams it home, and spins it round the finger.
                            K(1.3f, 14, -34, 38, -66, -30, 0, 0, 0), K(1.4f, 14, -35, 38, -68, -30, 0, 0, 1), K(1.5f, 14, -34, 38, -68, -30, 0, 0, 0), K(1.58f, 14, -35, 38, -68, -30, 0, 0, 1), K(1.66f, 16, -34, 40, -60, -26, 0, 0, 0), K(1.92f, 27, -27, 48, -372, -6))
                    };
                    (m.Sound, m.Loading, m.LoadAt, m.Flourish, m.Muzzle) = ("pistol", "ram", 1.36f, 360f, U(0, 3.4f, 17));
                    break;
                case ArmKind.Revolver:
                    m.Ready = r = K(0, 28, -26, 50, -2, -5);
                    m.Carry = K(0, 36, -48, 24, 40, -4);
                    m.Blows = new[] { Blow(r, K(1, 26, -25, 52, -1, -4), K(1.15f, 27, -20, 44, -24, -4, 0, 4, 0, -3, 5), K(1.5f, 27, -26, 50, 0, -5)) };
                    // Tipped out to the side, filled, snapped shut, and round the finger.
                    m.Reload = Blow(r, K(.3f, 20, -26, 40, -40, -30, 0, -40, 1), K(.6f, 20, -22, 40, -74, -30, 0, -50, 1), K(.9f, 20, -30, 40, 20, -34, 0, -60, 1), K(1.25f, 20, -30, 40, 16, -34, 0, -60, 1), K(1.4f, 24, -26, 44, -8, -10, 0, 30, 0), K(1.5f, 27, -26, 48, -10, -6, 0, 0, 0), K(1.85f, 28, -26, 49, -366, -5));
                    (m.Sound, m.Loading, m.LoadAt, m.Flourish, m.Muzzle) = ("pistol", "ram", 0.9f, 720f, U(0, 4.1f, 19));
                    break;
                case ArmKind.Musket:
                    m.Left = U(-1, 1.6f, 13);
                    m.LeftWay = Vector3.forward;
                    m.Ready = r = K(0, 15, -24, 28, -1, -4);
                    m.Carry = Gun;
                    m.Both = true;
                    m.Blows = new[]
                    {
                        Blow(r, K(1, 14, -22, 30, 0, -3), K(1.03f, 16, -16, 12, -14, -3, 0, 4, 0, -12, 12), K(1.12f, 16, -24, 24, -2, -4, 0, 0, 0, -4, 6),
                            K(1.26f, 8, -56, 34, -66, -28, 0, 0, 0, 6, 0, U(-3, 4, 18)), K(1.38f, 8, -58, 34, -68, -28, 0, 0, 0, 6, 0, U(0, 1, 34)), K(1.46f, 8, -58, 34, -68, -28, 0, 0, 1, 2, 0, U(0, 1, 46)), K(1.54f, 8, -59, 34, -68, -28, 0, 0, .2f, 8, 0, U(0, 1, 36)), K(1.62f, 8, -58, 34, -68, -28, 0, 0, 1, 2, 0, U(0, 1, 46)), K(1.7f, 8, -58, 34, -66, -28, 0, 0, 0, 6, 0, U(0, 1, 34)), K(1.86f, 14, -32, 28, -16, -10, 0, 0, 0))
                    };
                    (m.Sound, m.Loading, m.LoadAt, m.Muzzle, m.Loud) = ("musket", "ram", 1.42f, U(0, 3.6f, 41), 1f);
                    break;
                case ArmKind.Blunderbuss:
                    m.Left = U(-1, 1.6f, 9);
                    m.LeftWay = Vector3.forward;
                    m.Ready = r = K(0, 22, -38, 28, -3, -6, 0, 6, 0, 0, 10);
                    m.Carry = Gun;
                    m.Both = true;
                    m.Blows = new[]
                    {
                        // Fired from the hip, and it nearly throws one over.
                        Blow(r, K(1, 20, -36, 32, 0, -5, 0, 4), K(1.04f, 28, -22, 2, -40, -2, 0, 14, 0, -20, 26), K(1.2f, 26, -34, 16, -18, -4, 0, 8, 0, -8, 18),
                            K(1.36f, 10, -48, 34, -58, -26, 0, 0, 0, 4, 0, U(-4, 8, 14)), K(1.5f, 10, -48, 34, -60, -26, 0, 0, 0, 4, 0, U(0, 4, 24)), K(1.6f, 10, -52, 34, -60, -26, 0, 0, 0, 8, 0, U(0, 4, 21)), K(1.7f, 10, -48, 34, -60, -26, 0, 0, 0, 4, 0, U(0, 4, 24)), K(1.86f, 20, -40, 28, -12, -10, 0, 4))
                    };
                    (m.Sound, m.Loading, m.LoadAt, m.Muzzle, m.Loud) = ("blunder", "ram", 1.5f, U(0, 3.6f, 22), 1f);
                    break;
                case ArmKind.Mortar:
                    m.Left = U(-2, 1f, 11);
                    m.LeftWay = Vector3.forward;
                    m.Ready = r = K(0, 20, -36, 28, -14, -6, 0, 0, 0, 0, 8);
                    m.Carry = Gun;
                    m.Both = true;
                    m.Blows = new[]
                    {
                        Blow(r, K(1, 20, -36, 30, -18, -5, 0, 0), K(1.06f, 22, -46, 12, -30, -5, 0, 0, 0, -10, 14), K(1.2f, 20, -38, 24, -8, -6, 0, 0, 0, 0, 8),
                            // The breech falls open, a new charge goes in, and shut.
                            K(1.38f, 14, -32, 34, 24, -30, 0, -14, 1, 4, 0, U(-8, -10, -6)), K(1.55f, 14, -32, 34, 26, -30, 0, -16, 1, 6, 0, U(-1, 4, -4)), K(1.68f, 14, -31, 34, 26, -30, 0, -16, 1, 6, 0, U(-1, 4, 2)), K(1.8f, 18, -34, 28, -20, -12, 0, 10, 0, -2, 4))
                    };
                    (m.Sound, m.Loading, m.LoadAt, m.Muzzle, m.Loud) = ("thump", "ratchet", 1.3f, U(0, 4.6f, 18), 1f);
                    break;
                case ArmKind.Flamer:
                    m.Left = U(-1, 2f, 9);
                    m.LeftWay = Vector3.forward;
                    m.Ready = r = K(0, 22, -38, 26, 2, -8, 0, 0, 0, 0, 12);
                    m.Carry = Gun;
                    m.Both = true;
                    m.Blows = new[] { Blow(r, K(1, 20, -34, 28, -2, -5, 0, 0, 1, 4, 8)) };
                    (m.Steady, m.Sound, m.Loud, m.Muzzle) = (true, "flame", 0.6f, U(0, 3, 22));
                    break;
                case ArmKind.Bomb:
                    m.Grip = U(0, -3.4f, 0);
                    m.GripWay = Vector3.forward;
                    m.Ready = r = K(0, 32, -24, 44, 0, -20, 0, 6);
                    m.Carry = K(0, 34, -42, 26, 0, 0);
                    m.Blows = new[] { Blow(r, K(.6f, 44, 12, -4, -70, 0, 0, 0, 0, -10, 28), K(1, 16, 6, 66, 50, 0, 0, 0, 0, 14, -18), K(1.2f, 6, -30, 58, 90, -10, 0, 0, 0, 14, -20), K(1.6f, 36, -62, 20, 0, 0)) };
                    (m.Sound, m.Back) = ("throw", 1.55f);
                    break;
                case ArmKind.Staff:
                    m.Ready = r = K(0, 34, -26, 44, 12, -6, 0, 6);
                    m.Carry = Pole;
                    m.Blows = new[]
                    {
                        Blow(r, K(.5f, 40, -14, 24, -22, 10, 0, 0, .5f, -4, 18), K(1, 16, -20, 62, 58, -4, 0, 0, 1, 8, -10)),
                        // Draws a ring in the air.
                        Blow(r, K(.3f, 20, -10, 40, 10, -40, 0, -20, .5f, -2, -10), K(.6f, 40, -6, 36, 4, 40, 0, 24, .8f, -2, 16), K(1, 16, -20, 62, 56, -2, 0, 0, 1, 8, -8))
                    };
                    (m.Sound, m.Muzzle, m.Base, m.Tip) = ("cast", U(0, 30, 0), U(0, 28, 0), U(0, 33, 0));
                    break;
                default:
                    m.Ready = r = K(0, 31, -27, 44, 34, -16, 0, 8);
                    m.Blows = new[]
                    {
                        Blow(r, K(.5f, 38, -14, 36, -10, 24, 0, 0, .5f), K(1, 18, -20, 60, 80, -6, 0, 0, 1, 4, -6)),
                        Blow(r, K(.5f, 16, -14, 40, 0, -50, 0, 0, .5f), K(1, 24, -22, 60, 78, 4, 0, 0, 1, 4, 4)),
                        Blow(r, K(.35f, 26, -30, 42, 60, -30, 0, 0, .5f), K(.65f, 26, -14, 42, 20, 10, 0, 0, .7f), K(1, 20, -18, 66, 86, -2, 0, 0, 1, 6, -4))
                    };
                    (m.Sound, m.Loud, m.Flourish, m.Muzzle, m.Base, m.Tip) = ("cast", 0.45f, 720f, U(0, 15, 0), U(0, 13, 0), U(0, 17, 0));
                    break;
            }
            return m;
        }
    }
}
