using System;
using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>One tool or weapon that can be seen, with everything on it that moves by itself: strings, chains, locks, drills.</summary>
    sealed class ArmModel
    {
        const float Unit = 1f / 32f, Hang = 14f * Unit, LinkLong = 4.6f * Unit, LashFrom = 5f * Unit, LashLong = 5f * Unit;

        public readonly GameObject Root;
        public readonly Arm Arm;
        readonly Transform[] parts = new Transform[Suit.Parts];
        readonly Motion motion;
        /// <summary>Points of a chain or a lash in the space of whoever holds it, and where they were before.</summary>
        readonly Vector3[] chain, last;
        /// <summary>The twin of it in the left hand.</summary>
        public readonly Transform Twin;
        float spin, whirl, drum, cock, shownBack = 1f;
        int turned;
        bool hung;

        ArmKind Kind => Arm.Kind;
        Transform this[Part part] => parts[(int)part];

        public ArmModel(Arm arm, Transform parent)
        {
            Arm = arm;
            motion = Motion.Of(arm.Kind);
            Root = UnityEngine.Object.Instantiate(Pieces.Now.Model(arm.Item), parent);
            Root.name = "Arm " + arm.Kind;
            Root.SetActive(true);
            foreach (Transform child in Root.GetComponentsInChildren<Transform>(true))
                if (child != Root.transform && Enum.TryParse(child.name, out Part part)) parts[(int)part] = child;
            Twin = this[Smith.Twin];
            if (Twin) Twin.SetParent(parent, false);
            int links = Kind == ArmKind.Flail ? Smith.Links : Kind == ArmKind.Whip ? Smith.Lashes : 0;
            if (links == 0) return;
            chain = new Vector3[links + 1];
            last = new Vector3[links + 1];
        }

        public void Destroy()
        {
            if (Root) UnityEngine.Object.Destroy(Root);
            if (Twin) UnityEngine.Object.Destroy(Twin.gameObject);
        }

        public void Show(bool on)
        {
            if (Root.activeSelf != on) Root.SetActive(on);
            if (Twin && Twin.gameObject.activeSelf != on) Twin.gameObject.SetActive(on);
            if (!on) hung = false;
        }

        void Place(Part part, Vector3 at, Quaternion turn)
        {
            this[part].localPosition = at;
            this[part].localRotation = turn;
        }

        void Turn(Part part, float x, float y = 0f, float z = 0f) => this[part].localRotation = Quaternion.Euler(x, y, z);

        void Stretch(Part part, Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            Transform line = this[part];
            line.localPosition = from;
            line.localRotation = Quaternion.LookRotation(way);
            line.localScale = new Vector3(1f, 1f, way.magnitude);
        }

        /// <summary>
        /// Moves the parts. <paramref name="down"/> is where things fall to and <paramref name="ahead"/> where the blow goes, both in the space of the parent.
        /// </summary>
        public void Tick(ArmPlay play, in Pose pose, int shots, bool thrown, Vector3 down, Vector3 ahead, float seconds)
        {
            float beat = play.Reloading ? -1f : play.Beat;
            bool away = beat >= 1f && beat < motion.Back;
            Transform load = this[Smith.Load];
            switch (Kind)
            {
                case ArmKind.Bow:
                case ArmKind.Longbow:
                {
                    bool longer = Kind == ArmKind.Longbow;
                    float bend = pose.Work * (longer ? 11f : 15f), draw = pose.Work * (longer ? 17f : 14f) * Unit;
                    // Right after the shot the string trembles.
                    if (beat >= 1f && beat < 1.3f) bend += Mathf.Sin((beat - 1f) * 160f) * (1.3f - beat) * 9f;
                    Turn(Smith.LimbA, -bend);
                    Turn(Smith.LimbB, bend);
                    Vector3 tip = longer ? new Vector3(0f, 28.4f, -7.2f) * Unit : new Vector3(0f, 18f, -4f) * Unit;
                    Vector3 top = this[Smith.LimbA].localPosition + this[Smith.LimbA].localRotation * tip, low = this[Smith.LimbB].localPosition + this[Smith.LimbB].localRotation * new Vector3(0f, -tip.y, tip.z);
                    var nock = new Vector3(0f, 0f, tip.z - draw);
                    Stretch(Smith.StringA, top, nock);
                    Stretch(Smith.StringB, low, nock);
                    load.gameObject.SetActive(!away);
                    load.localPosition = nock;
                    break;
                }
                case ArmKind.Crossbow:
                case ArmKind.Repeater:
                {
                    bool many = Kind == ArmKind.Repeater;
                    float bend = pose.Work * 12f, wide = many ? 10f : 14f, front = many ? 15f : 17f;
                    Turn(Smith.LimbA, 0f, bend);
                    Turn(Smith.LimbB, 0f, -bend);
                    var tip = new Vector3(wide - 0.4f, 0.2f, -4.2f) * Unit;
                    Vector3 right = this[Smith.LimbA].localPosition + this[Smith.LimbA].localRotation * tip, left = this[Smith.LimbB].localPosition + this[Smith.LimbB].localRotation * new Vector3(-tip.x, tip.y, tip.z);
                    Vector3 nock = new Vector3(0f, 3.8f, front - 4.6f - pose.Work * (many ? 5f : 8f)) * Unit;
                    Stretch(Smith.StringA, right, nock);
                    Stretch(Smith.StringB, left, nock);
                    if (many) this[Smith.Work].localPosition = new Vector3(0f, 3.2f, 6f - 3f * pose.Work) * Unit;
                    else
                    {
                        load.gameObject.SetActive(!away);
                        load.localPosition = new Vector3(0f, 4.3f, front - 12.4f) * Unit;
                    }
                    break;
                }
                case ArmKind.Sling:
                    Turn(Smith.Work, pose.Work * 360f);
                    Turn(Smith.Load, pose.Work * 360f);
                    load.gameObject.SetActive(!away);
                    break;
                case ArmKind.Knives:
                case ArmKind.Javelin:
                case ArmKind.Bomb:
                    load.gameObject.SetActive(!away);
                    break;
                case ArmKind.Boomerang:
                    load.gameObject.SetActive(!thrown && !(beat >= 1f && beat < 1.2f));
                    break;
                case ArmKind.Drill:
                    spin = Mathf.Lerp(spin, 1900f * play.Steady, 1f - Mathf.Exp(-seconds * 6f));
                    whirl = Mathf.Repeat(whirl + spin * seconds, 360f);
                    Turn(Smith.Work, 0f, 0f, whirl);
                    break;
                case ArmKind.Flamer:
                    this[Smith.Work].localScale = new Vector3(1f, 1f + 0.5f * Mathf.PerlinNoise(Time.time * 14f, 0f), 1f);
                    break;
                case ArmKind.Revolver:
                    if (play.Reloading) whirl += seconds * 900f * pose.Work;
                    else if (turned != shots)
                    {
                        turned = shots;
                        drum += 60f;
                    }
                    whirl = Mathf.MoveTowards(whirl, drum, play.Reloading ? 0f : seconds * 700f);
                    if (play.Reloading) drum = Mathf.Ceil(whirl / 60f) * 60f;
                    Place(Smith.Work, new Vector3(-3.4f * pose.Work, 3.2f - 0.8f * pose.Work, 4f) * Unit, Quaternion.Euler(0f, 0f, whirl));
                    Hammer(beat, seconds);
                    break;
                case ArmKind.Pistol:
                case ArmKind.Musket:
                case ArmKind.Blunderbuss:
                {
                    Hammer(beat, seconds);
                    float far = Kind == ArmKind.Pistol ? 9f : Kind == ArmKind.Musket ? 16f : 9f, work = Kind == ArmKind.Blunderbuss ? Mathf.Clamp01((pose.Left.z - 15f) / 9f) : pose.Work;
                    var home = Kind == ArmKind.Pistol ? new Vector3(0f, 1.4f, 13f) : new Vector3(0f, 0.6f, Kind == ArmKind.Musket ? 30f : 12f);
                    this[Smith.Ram].localPosition = (home + new Vector3(0f, 0f, far * Mathf.Clamp01(work))) * Unit;
                    break;
                }
                case ArmKind.Mortar:
                    Turn(Smith.Work, -86f * Mathf.Clamp01(pose.Work));
                    load.gameObject.SetActive(beat > 1.3f && beat < 1.74f);
                    load.localPosition = (pose.Left + new Vector3(1f, 0.6f, 0f)) * Unit;
                    break;
                case ArmKind.Staff:
                case ArmKind.Wand:
                    spin = Mathf.Lerp(spin, 70f + 900f * pose.Work, 1f - Mathf.Exp(-seconds * 5f));
                    whirl = Mathf.Repeat(whirl + spin * seconds, 360f);
                    this[Smith.Work].localRotation = Quaternion.Euler(0f, whirl, 0f);
                    this[Smith.Work].localPosition = new Vector3(0f, (Kind == ArmKind.Staff ? 30f : 14.4f) + 0.5f * Mathf.Sin(Time.time * 2.4f), 0f) * Unit;
                    this[Smith.Work].localScale = Vector3.one * (1f + 0.35f * Mathf.Clamp01(pose.Work));
                    break;
                case ArmKind.Flail:
                case ArmKind.Whip:
                    Swing(pose.Work, down, ahead, seconds);
                    break;
            }
            // What was thrown away grows out of the pocket again.
            shownBack = away ? 0f : Mathf.MoveTowards(shownBack, 1f, seconds * 9f);
            if (load && (Kind == ArmKind.Knives || Kind == ArmKind.Bomb || Kind == ArmKind.Javelin)) load.localScale = Vector3.one * Mathf.Max(0.05f, shownBack);
        }

        void Hammer(float beat, float seconds)
        {
            bool down = beat >= 0.96f && beat < (Kind == ArmKind.Revolver ? 1.3f : 1.7f);
            cock = Mathf.MoveTowards(cock, down ? 0f : 1f, seconds * (down ? 30f : 6f));
            Turn(Smith.Cock, Mathf.Lerp(Kind == ArmKind.Revolver ? 0f : 38f, -30f, cock));
        }

        /// <summary>A chain or a lash. It falls, is swung round, and flies out ahead.</summary>
        void Swing(float work, Vector3 down, Vector3 ahead, float seconds)
        {
            Transform root = Root.transform;
            float size = root.localScale.x, length = (Kind == ArmKind.Flail ? LinkLong : LashLong) * size;
            Vector3 start = root.localPosition + root.localRotation * new Vector3(0f, (Kind == ArmKind.Flail ? Hang : LashFrom) * size, 0f);
            if (!hung)
            {
                hung = true;
                for (int i = 0; i < chain.Length; i++) chain[i] = last[i] = start + down * (length * i);
            }
            bool whip = Kind == ArmKind.Whip;
            // Thrown out ahead the lash gets as long as it reaches.
            float longer = whip && work > 1f ? Mathf.Lerp(1f, 3.6f, work - 1f) : 1f;
            whirl += seconds * 1150f * Mathf.Clamp01(work);
            float left = Mathf.Min(seconds, 0.05f);
            const float step = 1f / 120f;
            for (; left > 0f; left -= step)
            {
                float part = Mathf.Min(left, step);
                chain[0] = start;
                for (int i = 1; i < chain.Length; i++)
                {
                    Vector3 pull = down * (9.8f * size * 1.6f);
                    if (whip && work > 0f) pull = work <= 1f ? Vector3.Lerp(pull, (-ahead - down * 0.5f) * 30f * size, work) : Vector3.Lerp(pull, ahead * (60f * size), work - 1f);
                    else if (!whip && work > 0f)
                    {
                        float angle = whirl * Mathf.Deg2Rad;
                        Vector3 side = Vector3.Cross(down, ahead).normalized;
                        pull = Vector3.Lerp(pull, (side * Mathf.Cos(angle) + ahead * Mathf.Sin(angle) - down * 0.3f) * (90f * size), work);
                    }
                    Vector3 was = chain[i];
                    chain[i] += (chain[i] - last[i]) * (work > 0f ? 0.9f : 0.975f) + pull * (part * part);
                    last[i] = was;
                }
                for (int turn = 0; turn < 6; turn++)
                    for (int i = 1; i < chain.Length; i++)
                    {
                        Vector3 way = chain[i] - chain[i - 1];
                        float far = way.magnitude;
                        if (far < 0.0001f) (way, far) = (down, 1f);
                        Vector3 miss = way * (length * longer / far) - (chain[i] - chain[i - 1]);
                        if (i == 1) chain[i] += miss;
                        else
                        {
                            chain[i] += miss * 0.5f;
                            chain[i - 1] -= miss * 0.5f;
                        }
                    }
            }
            // At the crack it lies straight ahead, with a wave running through it.
            float crack = whip ? Mathf.Clamp01(work - 1f) : 0f;
            for (int i = 1; crack > 0f && i < chain.Length; i++)
            {
                float far = i / (chain.Length - 1f);
                Vector3 line = start + ahead * (length * longer * i) + down * (length * (0.9f * Mathf.Sin(far * 7f - crack * 5f) * far * (1.2f - crack) + 1.4f * far));
                chain[i] = Vector3.Lerp(chain[i], line, crack * crack * (3f - 2f * crack));
                last[i] = chain[i];
            }
            Quaternion back = Quaternion.Inverse(root.localRotation);
            for (int i = 0; i + 1 < chain.Length; i++)
            {
                Transform link = this[(Part)((int)Smith.Link + i)];
                Vector3 way = chain[i + 1] - chain[i];
                link.localPosition = back * (chain[i] - root.localPosition) / size;
                // Links hang down from their point, pieces of a lash stand on it.
                Vector3 along = back * way.normalized;
                link.localRotation = Quaternion.FromToRotation(whip ? Vector3.up : Vector3.down, along);
                if (whip) link.localScale = new Vector3(1f, way.magnitude / (LashLong * size), 1f);
            }
        }

        /// <summary>Puts all of it somewhere in the space of the parent.</summary>
        public void Hold(Vector3 at, Quaternion turn, float size)
        {
            Root.transform.localPosition = at;
            Root.transform.localRotation = turn;
            Root.transform.localScale = Vector3.one * size;
        }

        public void HoldTwin(Vector3 at, Quaternion turn, float size)
        {
            Twin.localPosition = new Vector3(-at.x, at.y, at.z);
            Twin.localRotation = new Quaternion(turn.x, -turn.y, -turn.z, turn.w);
            Twin.localScale = Vector3.one * size;
        }

        /// <summary>Where a hand is on it and along what it closes, in the world.</summary>
        public (Vector3 fist, Vector3 way) Right => (Point(motion.Grip), Root.transform.TransformDirection(motion.GripWay));
        public (Vector3 fist, Vector3 way) Left(in Pose pose) => Twin ? (Twin.position, Twin.up) : (Point(pose.Left), Root.transform.TransformDirection(motion.LeftWay));

        /// <summary>A place on it, given in its small units, in the world.</summary>
        public Vector3 Point(Vector3 at) => Root.transform.TransformPoint(at * Unit);
        /// <summary>The ends of what leaves a gleam behind.</summary>
        public (Vector3 from, Vector3 to) Edge => Kind == ArmKind.Flail && chain != null
            ? (Root.transform.parent.TransformPoint(chain[Smith.Links - 1]), Root.transform.parent.TransformPoint(chain[Smith.Links])) : (Point(motion.Base), Point(motion.Tip));
        public bool Gleams => Kind == ArmKind.Flail || motion.Tip != motion.Base;
    }
}
