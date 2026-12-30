using System;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Glubina
{
    /// <summary>From where the player looks.</summary>
    public enum Sight3 { Eyes, Behind, Front }

    /// <summary>The player's own person in the world: the body with its shadow, the hands before the eyes, and what both of them hold.</summary>
    public sealed class PersonView
    {
        /// <summary>The hands before the eyes are as much smaller as the tools in them.</summary>
        const float Near = 0.62f;
        static readonly Part[] AboveNeck = { Part.Head, Part.Lid, Part.Jaw, Part.Mane, Part.Spinner, Part.Above, Part.Pet, Part.ArmR, Part.ForeR, Part.HandR, Part.ArmL, Part.ForeL, Part.HandL, Part.WingR, Part.WingL };
        static readonly int LocalId = Shader.PropertyToID("_Local");

        /// <summary>One arm before the eyes: a hand, and behind it the rest in a straight line.</summary>
        sealed class Limb
        {
            public readonly Transform[] Parts = new Transform[3];
            public readonly MeshRenderer[] Shown = new MeshRenderer[3];
            public float Fore = 0.28f, Upper = 0.25f;
        }

        readonly WorldView view;
        readonly Figure body;
        readonly Trail trail;
        readonly Transform trailPlace;
        readonly Limb right, left;
        readonly Sewing sewing = new Sewing();
        readonly MaterialPropertyBlock paint = new MaterialPropertyBlock();
        GameObject held, lamp;
        /// <summary>How the lamp stands upright.</summary>
        readonly Quaternion hangs;
        Sight3 from;
        bool ownBody, dressed;

        public Figure Body => body;
        internal Trail Trail => trail;
        /// <summary>False until the first suit is sewn.</summary>
        public bool Dressed => dressed && !sewing.Busy;

        public PersonView(WorldView view, Transform hands)
        {
            this.view = view;
            var shader = Art.Load<Shader>("Shaders/VertexColour");
            body = new Figure("Person", null, shader);
            body.Root.gameObject.SetActive(false);
            right = MakeArm("RightArm", hands);
            left = MakeArm("LeftArm", hands);
            gleam = new Gleam(body.Root);
            trail = new Trail(Art.Load<Shader>("Shaders/Trail"));
            trailPlace = new GameObject("Trail").transform;
            trailPlace.gameObject.AddComponent<MeshFilter>().sharedMesh = trail.Mesh;
            var look = trailPlace.gameObject.AddComponent<MeshRenderer>();
            look.sharedMaterial = trail.Look;
            look.shadowCastingMode = ShadowCastingMode.Off;
            lamp = Object.Instantiate(Art.Load<GameObject>("Models/Lamp"), body[Part.HandL]);
            lamp.transform.localScale *= 0.72f;
            hangs = lamp.transform.localRotation;
            See(Sight3.Eyes, true);
        }

        public void Destroy()
        {
            body.Destroy();
            trail.Destroy();
            gleam.Destroy();
            if (trailPlace) Object.Destroy(trailPlace.gameObject);
        }

        Limb MakeArm(string name, Transform hands)
        {
            var arm = new Limb();
            var parts = new[] { "Hand", "Fore", "Upper" };
            for (int i = 0; i < 3; i++)
            {
                arm.Parts[i] = new GameObject(name + parts[i]).transform;
                arm.Parts[i].SetParent(hands, false);
                arm.Parts[i].localScale = Vector3.one * Near;
                arm.Parts[i].gameObject.AddComponent<MeshFilter>();
                arm.Shown[i] = arm.Parts[i].gameObject.AddComponent<MeshRenderer>();
                arm.Shown[i].shadowCastingMode = ShadowCastingMode.Off;
                arm.Shown[i].sharedMaterial = body.Look;
            }
            return arm;
        }

        public void Wear(Persona looks, Block[] worn) => sewing.Order(looks, worn);

        /// <summary>Puts on what is ready.</summary>
        void Dress()
        {
            if (!sewing.Ready(out Persona looks, out Suit suit)) return;
            body.Wear(looks, suit);
            body.Root.gameObject.SetActive(true);
            dressed = true;
            foreach (var (arm, hand) in new[] { (right, Part.HandR), (left, Part.HandL) })
            {
                for (int i = 0; i < 3; i++) arm.Parts[i].GetComponent<MeshFilter>().sharedMesh = body[(Part)((int)hand - i)].GetComponent<MeshFilter>().sharedMesh;
                SuitPart a = suit[hand], b = suit[(Part)((int)hand - 1)], c = suit[(Part)((int)hand - 2)];
                if (a != null && b != null) arm.Fore = b.Y - a.Y;
                if (b != null && c != null) arm.Upper = c.Y - b.Y;
            }
            See(from, ownBody);
        }

        /// <summary>From the eyes the head and the arms of the body are not seen, but their shadow is.</summary>
        public void See(Sight3 from, bool ownBody)
        {
            this.from = from;
            this.ownBody = ownBody;
            bool shadows = Settings.Now.Beauty != Beauty.Low;
            for (int i = 0; i < Suit.Parts; i++)
                body.Hide((Part)i, from == Sight3.Eyes && (!ownBody || Array.IndexOf(AboveNeck, (Part)i) >= 0), shadows);
        }

        void Drop()
        {
            if (held) Object.Destroy(held);
            held = null;
            arm?.Destroy();
            arm = null;
        }

        /// <summary>A tool or a weapon that follows its own movements.</summary>
        public void Give(Arm what)
        {
            Drop();
            arm = new ArmModel(what, body.Root);
        }

        ArmModel arm;
        /// <summary>The tool or weapon outside, or null.</summary>
        internal ArmModel Held => arm;
        readonly Gleam gleam;
        /// <summary>How much the hands follow what they hold, and how much the left one does.</summary>
        float grasp = 1f, both;

        void Wield(ArmPlay play, in Moves moves, int shots, bool thrown, float seconds)
        {
            Motion motion = play.Motion;
            bool free = moves.Swimming || moves.Gesturing > 0f || moves.ToMouth > 0f;
            grasp = Mathf.MoveTowards(grasp, free ? 0f : 1f, seconds * 7f);
            both = Mathf.MoveTowards(both, free ? 0f : arm.Twin ? 1f : play.LeftOutside, seconds * 7f);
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
            if (both > 0f)
            {
                var (other, along) = arm.Left(pose);
                Vector3 got = body.Reach(false, other, along, both);
                if (arm.Twin) arm.Twin.position = got;
            }
            else body.Reach(false, body[Part.HandL].position, Vector3.up, 0f);
        }

        /// <summary>The same thing as before the eyes, as large as it is.</summary>
        public void Give(GameObject tool, bool piece, Vector3 grip, float size)
        {
            Drop();
            if (!tool) return;
            held = Object.Instantiate(tool);
            foreach (Animation moving in held.GetComponentsInChildren<Animation>()) moving.enabled = false;
            Transform hand = body[Part.HandR];
            held.transform.SetParent(null, false);
            held.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            held.transform.localScale = Vector3.one * size;
            Vector3 at;
            Quaternion turn;
            if (piece) (at, turn) = (Vector3.zero, Quaternion.identity);
            else
            {
                // The handle goes through the fist, and the edge looks ahead when the arm is raised.
                Transform mesh = held.GetComponentInChildren<MeshFilter>().transform;
                at = mesh.TransformPoint(grip);
                turn = Quaternion.LookRotation(mesh.TransformDirection(Vector3.forward), mesh.TransformDirection(Vector3.right));
            }
            held.transform.SetParent(hand, false);
            held.transform.localRotation = Quaternion.Inverse(turn);
            held.transform.localPosition = piece ? new Vector3(0f, -0.2f, 0.12f) : held.transform.localRotation * -at;
        }

        /// <summary>Puts a hand somewhere. All of it in the world: the way of the handle in the fist, and where the elbow should be.</summary>
        void Reach(Limb arm, Vector3 fist, Vector3 handle, Vector3 elbow, bool far)
        {
            Vector3 back = (elbow - fist).normalized, flat = (back - handle * Vector3.Dot(back, handle)).normalized, ahead = (handle - back * Vector3.Dot(back, handle)).normalized;
            arm.Parts[0].SetPositionAndRotation(fist, Quaternion.LookRotation(handle, flat));
            Quaternion along = Quaternion.LookRotation(ahead, back);
            float size = arm.Parts[0].lossyScale.x;
            // A hand far up on a barrel has an arm that goes on until it leaves the picture.
            float longer = !far ? 1f : Mathf.Clamp((elbow - fist).magnitude / ((arm.Fore + arm.Upper) * size), 1f, 2f);
            arm.Parts[1].SetPositionAndRotation(fist + back * (arm.Fore * longer * size), along);
            arm.Parts[2].SetPositionAndRotation(fist + back * ((arm.Fore + arm.Upper) * longer * size), along);
            for (int i = 1; i < 3; i++) arm.Parts[i].localScale = new Vector3(Near, Near * longer, Near);
        }

        public void ReachRight(Vector3 fist, Vector3 handle, Vector3 elbow) => Reach(right, fist, handle, elbow, false);
        public void ReachLeft(Vector3 fist, Vector3 handle, Vector3 elbow, bool far = false) => Reach(left, fist, handle, elbow, far);

        /// <summary>The hands before the eyes are there only when looking from them.</summary>
        public bool Hands
        {
            set
            {
                foreach (Limb arm in new[] { right, left })
                    foreach (MeshRenderer part in arm.Shown) part.enabled = value && dressed;
            }
        }

        internal void Place(Vector3 feet, float yaw, in Moves moves, float sky, float lamplight, bool lit, bool burning, Camera eye, float seconds, ArmPlay play = null, int shots = 0, bool thrown = false)
        {
            Dress();
            var way = Quaternion.Euler(0f, yaw, 0f);
            // From the eyes one looks down along the chest, not from inside of it.
            body.Root.SetPositionAndRotation(feet - way * Vector3.forward * (from == Sight3.Eyes ? 0.24f : 0f), way);
            body.Pose(moves, seconds);
            if (arm != null) Wield(play, moves, shots, thrown, seconds);
            else both = 0f;
            body.Paint(sky, lamplight);
            paint.SetVector(LocalId, new Vector4(sky, lamplight, 1f, 0f));
            foreach (Limb arm in new[] { right, left })
                foreach (MeshRenderer part in arm.Shown) part.SetPropertyBlock(paint);

            bool seen = from != Sight3.Eyes;
            if (held)
            {
                if (held.activeSelf != seen) held.SetActive(seen);
                if (seen) view.Paint(held, sky, lamplight, burning ? 1.2f : 0f);
            }
            if (arm != null)
            {
                arm.Show(seen);
                if (seen)
                {
                    view.Paint(arm.Root, sky, lamplight, 0f);
                    if (arm.Twin) view.Paint(arm.Twin.gameObject, sky, lamplight, 0f);
                }
                gleam.Tick(seen && play.Cuts && arm.Gleams, arm.Edge, Gleam.Of(arm.Arm.Ore), seconds);
            }
            else gleam.Tick(false, default, Color.white, seconds);
            if (lamp.activeSelf != seen) lamp.SetActive(seen);
            if (seen)
            {
                // It always hangs straight down from the hand.
                lamp.transform.rotation = way * hangs;
                Transform hand = body[Part.HandL];
                Vector3 hangsAt = hand.position - Vector3.up * (0.47f * body.Size);
                // With both hands busy it hangs on the belt.
                if (both > 0f) hangsAt = Vector3.Lerp(hangsAt, feet + way * new Vector3(-0.36f, 0.42f, 0.06f) * body.Size, Mathf.SmoothStep(0f, 1f, both));
                lamp.transform.position = hangsAt;
                view.Paint(lamp, sky, lamplight, lit ? 1.3f : 0f, view.Blue * 0.85f);
            }

            trail.Tick(dressed ? body.Looks[Trait.Trail] : 0, feet, way * Vector3.forward, Mathf.Clamp01(moves.Speed / 2f), Mathf.Clamp01(Mathf.Max(sky * 0.9f, lamplight, lit ? 0.7f : 0.15f)), seconds);
            trail.Look.SetFloat("_Plain", 0f);
            trail.Build(eye.transform.right, eye.transform.up);
            // Specks fly in the world, wherever the person goes.
            if (trail.Count > 0) trail.Mesh.RecalculateBounds();
        }
    }
}
