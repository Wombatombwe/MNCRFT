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
            grip = new Wielder(body);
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
                body.Hide((Part)i, from == Sight3.Eyes && (!ownBody || curled > 0f || Array.IndexOf(AboveNeck, (Part)i) >= 0), shadows);
        }

        const float Uncurl = 0.15f;
        float curled;

        void Drop()
        {
            if (held) Object.Destroy(held);
            held = null;
            grip.Give(null);
        }

        /// <summary>A tool or a weapon that follows its own movements.</summary>
        public void Give(Arm what)
        {
            Drop();
            grip.Give(what);
        }

        readonly Wielder grip;
        ArmModel arm => grip.Held;
        /// <summary>The tool or weapon outside, or null.</summary>
        internal ArmModel Held => arm;
        readonly Gleam gleam;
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
            // In a roll the eyes come down into the chest, so the body is only a shadow until it stands upright again.
            bool was = curled > 0f;
            curled = moves.Roll > 0f ? Uncurl : Mathf.Max(0f, curled - seconds);
            if (was != curled > 0f) See(from, ownBody);
            var way = Quaternion.Euler(0f, yaw, 0f);
            // From the eyes one looks down along the chest, not from inside of it.
            Vector3 stands = feet - way * Vector3.forward * (from == Sight3.Eyes ? 0.24f : 0f);
            if (moves.Roll > 0f && from != Sight3.Eyes)
            {
                // Heels over head about the middle of the body, which comes down nearer to the ground.
                float into = Mathf.Clamp01(moves.Roll / 0.15f) * Mathf.Clamp01((1f - moves.Roll) / 0.15f), middle = Mathf.Lerp(0.85f, 0.5f, into) * body.Size;
                way = Quaternion.Euler(0f, Mathf.LerpAngle(yaw, moves.RollWay, into), 0f);
                Quaternion over = way * Quaternion.Euler(360f * Mathf.SmoothStep(0f, 1f, moves.Roll), 0f, 0f);
                body.Root.SetPositionAndRotation(feet + Vector3.up * middle - over * Vector3.up * (0.85f * body.Size), over);
            }
            else body.Root.SetPositionAndRotation(stands, way);
            body.Pose(moves, seconds);
            grip.Wield(play, moves, shots, thrown, seconds);
            float both = grip.Both;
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
