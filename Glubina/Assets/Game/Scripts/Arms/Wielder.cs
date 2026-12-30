using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>Lets a figure hold a tool or a weapon that follows its own movements, with the hands on it.</summary>
    sealed class Wielder
    {
        readonly Figure body;
        ArmModel arm;
        /// <summary>How much the hands follow what they hold.</summary>
        float grasp = 1f;

        public Wielder(Figure body) => this.body = body;

        public ArmModel Held => arm;
        /// <summary>How much the left hand holds it too.</summary>
        public float Both { get; private set; }

        public void Give(Arm? what)
        {
            arm?.Destroy();
            arm = what is Arm one ? new ArmModel(one, body.Root) : null;
        }

        public void Wield(ArmPlay play, in Moves moves, int shots, bool thrown, float seconds)
        {
            if (arm == null)
            {
                Both = 0f;
                return;
            }
            Motion motion = play.Motion;
            bool free = moves.Swimming || moves.Gesturing > 0f || moves.ToMouth > 0f;
            grasp = Mathf.MoveTowards(grasp, free ? 0f : 1f, seconds * 7f);
            Both = Mathf.MoveTowards(Both, free ? 0f : arm.Twin ? 1f : play.LeftOutside, seconds * 7f);
            Pose pose = play.Outside;
            float size = body.Size, rise = play.Rise * play.Rise, step = body.Swinging * 0.0012f * play.Calm;
            Quaternion aim = Quaternion.Euler(Mathf.Clamp(moves.Down, -55f, 55f) * 0.7f * (1f - play.Calm), 0f, 0f);
            Vector3 chest = body.Root.InverseTransformPoint(body.Shoulders);
            Vector3 Put(Vector3 at) => chest + aim * at + new Vector3(0f, -0.35f * rise, step);
            Quaternion turn = aim * Quaternion.Euler(motion.Flourish * rise, 0f, 0f) * pose.Turn;
            arm.Hold(Put(pose.At), turn, 1f);
            var (fist, way) = arm.Right;
            Vector3 there = body.Reach(true, fist, way, grasp);
            Transform root = arm.Root.transform;
            if (grasp < 1f)
            {
                Transform hand = body[Part.HandR];
                root.rotation = Quaternion.Slerp(Quaternion.LookRotation(-hand.up, hand.forward), root.rotation, grasp);
                there += root.position - arm.Right.fist;
                root.position = there;
            }
            else root.position += there - fist;
            Vector3 down = body.Root.InverseTransformDirection(Vector3.down);
            arm.Tick(play, pose, shots, thrown, down, aim * Vector3.forward, seconds);
            if (arm.Twin)
            {
                Pose twin = play.TwinOutside;
                Vector3 at = Put(twin.At);
                arm.HoldTwin(at, aim * twin.Turn, 1f);
            }
            if (Both > 0f)
            {
                var (other, along) = arm.Left(pose);
                Vector3 got = body.Reach(false, other, along, Both);
                if (arm.Twin) arm.Twin.position = got;
            }
            else body.Reach(false, body[Part.HandL].position, Vector3.up, 0f);
        }
    }
}
