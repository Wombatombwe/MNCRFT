using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>Plays the movements of what is in the hand. Both the hands before the eyes and the person outside follow it.</summary>
    sealed class ArmPlay
    {
        const float Blend = 0.09f, CalmAfter = 3.5f;

        Arm? arm;
        Frame[] track;
        Pose from, now;
        float time, wind, length, blend = 1f, since = 99f, steady, shake, guard, push;
        bool landed, other;
        int frame = -1;

        public Motion Motion { get; private set; }
        public Arm? Arm => arm;
        /// <summary>How the right hand holds it.</summary>
        public Pose Now
        {
            get
            {
                if (!other) return now;
                // The other hand strikes, but the body goes along.
                Pose still = Motion.Still(Motion.Ready);
                (still.Lean, still.Twist) = (now.Lean, -now.Twist);
                return still;
            }
        }

        /// <summary>How the left hand holds the twin, seen in a mirror.</summary>
        public Pose Twin => other ? now : Motion.Still(Motion.Ready);
        /// <summary>1 when it has just been taken out, 0 when it is ready.</summary>
        public float Rise { get; private set; }
        /// <summary>1 when nothing has happened for a while and it is only carried.</summary>
        public float Calm { get; private set; }
        /// <summary>From 0 to 1 until the blow lands, and to 2 until it is over; below nought when nothing is going on.</summary>
        public float Beat { get; private set; } = -1f;
        public bool Reloading => track != null && Motion != null && track == Motion.Reload;
        public bool Busy => track != null;
        /// <summary>How much of a drill or a flame is on.</summary>
        public float Steady => steady;
        /// <summary>Whether a blade cuts through the air now.</summary>
        public bool Cuts => track != null && !Reloading && Beat > 0.62f && Beat < 1.32f;

        public void Take(Arm? next)
        {
            if (next?.Kind != arm?.Kind || next == null)
            {
                other = false;
                Motion = next is Arm it ? Motion.Of(it.Kind) : null;
                track = null;
                Beat = -1f;
                blend = 1f;
                steady = 0f;
                if (Motion != null) now = from = Motion.Still(Motion.Ready);
            }
            arm = next;
            guard = push = 0f;
            Rise = 1f;
            since = 0f;
        }

        void Begin(Frame[] next, float before, float whole)
        {
            from = now;
            blend = 0f;
            track = next;
            time = 0f;
            wind = before;
            length = Mathf.Max(whole, before + 0.05f);
            landed = false;
            since = 0f;
            Beat = 0f;
        }

        /// <summary>A blow that lands after some seconds and is over after some more.</summary>
        public void Strike(int blow, float before, float whole)
        {
            if (Motion.Steady) return;
            // Claws strike with one hand after the other.
            bool twins = arm?.Kind == ArmKind.Claws;
            Begin(Motion.Blows[(twins ? blow / 2 : blow) % Motion.Blows.Length], before, whole);
            if (!twins) return;
            other = blow % 2 == 1;
            from = Motion.Still(Motion.Ready);
        }

        public void Reload(float whole)
        {
            if (Motion?.Reload != null) Begin(Motion.Reload, whole / 2f, whole);
        }

        /// <summary>A drill or a flame is held on, or not.</summary>
        public void Keep(bool on, float seconds)
        {
            if (Motion == null || !Motion.Steady) return;
            steady = Mathf.MoveTowards(steady, on ? 1f : 0f, seconds * 7f);
            if (on) since = 0f;
        }

        /// <summary>Holds the weapon across the body, or takes it down again.</summary>
        public bool Guards { private get; set; }

        /// <summary>Pushes a blow aside.</summary>
        public void Parry()
        {
            Stop();
            push = 1f;
        }

        /// <summary>Breaks off what was begun.</summary>
        public void Stop()
        {
            if (track == null) return;
            track = null;
            other = false;
            Beat = -1f;
            from = now;
            blend = 0f;
        }

        /// <summary>True once, when the blow lands.</summary>
        public bool Lands()
        {
            if (track == null || landed || Beat < 1f) return false;
            landed = true;
            return true;
        }

        float last = -1f;

        /// <summary>True once, when a blow comes to this moment.</summary>
        public bool Passes(float beat) => track != null && last < beat && Beat >= beat;

        public void Tick(float seconds)
        {
            if (frame == UnityEngine.Time.frameCount) return;
            frame = UnityEngine.Time.frameCount;
            last = Beat;
            Rise = Mathf.MoveTowards(Rise, 0f, seconds * 3.6f);
            since += seconds;
            Calm = Mathf.MoveTowards(Calm, since > CalmAfter ? 1f : 0f, seconds * (since > CalmAfter ? 2.2f : 7f));
            if (Motion == null) return;
            Pose aim = Motion.Still(Motion.Ready);
            if (track != null)
            {
                time += seconds;
                Beat = time < wind ? time / wind : 1f + (time - wind) / (length - wind);
                if (Beat >= 2f)
                {
                    track = null;
                    Beat = -1f;
                }
                else aim = Motion.Sample(track, Beat);
            }
            if (steady > 0f)
            {
                shake += seconds;
                aim = Pose.Mix(aim, Motion.Sample(Motion.Blows[0], 1f), Mathf.SmoothStep(0f, 1f, steady));
                float jolt = 0.006f * steady;
                aim.At += new Vector3(Mathf.Sin(shake * 71f), Mathf.Sin(shake * 93f + 1f), Mathf.Sin(shake * 57f + 2f) * 1.6f) * jolt;
                aim.Turn = Quaternion.Euler(Mathf.Sin(shake * 83f) * 0.9f * steady, Mathf.Sin(shake * 67f) * 0.7f * steady, 0f) * aim.Turn;
            }
            guard = Mathf.MoveTowards(guard, Guards ? 1f : 0f, seconds * 9f);
            push = Mathf.MoveTowards(push, 0f, seconds * 2.8f);
            float across = Mathf.Max(guard, Mathf.Clamp01(push * 2.5f));
            if (across > 0f && track == null)
            {
                since = 0f;
                aim = Pose.Mix(aim, Motion.Guard, Mathf.SmoothStep(0f, 1f, across));
                float thrust = Mathf.Sin(push * push * Mathf.PI);
                aim.At += new Vector3(-0.1f, 0.06f, 0.16f) * thrust;
                aim.Twist -= 22f * thrust;
            }
            blend = Mathf.MoveTowards(blend, 1f, seconds / Blend);
            now = blend < 1f ? Pose.Mix(from, aim, Mathf.SmoothStep(0f, 1f, blend)) : aim;
        }

        /// <summary>How the person outside holds it: as in a fight, or only carried.</summary>
        public Pose Outside => Motion == null ? default : Calm <= 0f ? Now : Pose.Mix(Now, Motion.Still(Motion.Carry), Mathf.SmoothStep(0f, 1f, Calm));
        public Pose TwinOutside => Pose.Mix(Twin, Motion.Still(Motion.Carry), Mathf.SmoothStep(0f, 1f, Calm));
        /// <summary>How much the left hand holds it outside.</summary>
        public float LeftOutside => Motion?.Left == null ? 0f : Motion.Both ? 1f : 1f - Calm;
    }
}
