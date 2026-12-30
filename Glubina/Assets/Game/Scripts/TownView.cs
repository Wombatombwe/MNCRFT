using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>Shows the people of the nearest town at work, and the smoke over its roofs.</summary>
    sealed class TownView
    {
        const float Seen = 78f, SmokeSeen = 150f;

        /// <summary>One body for whoever comes. Nobody is seen before their clothes are ready.</summary>
        sealed class Player
        {
            public Figure Body;
            public Wielder Grip;
            public readonly ArmPlay Play = new ArmPlay();
            public (Race race, Calling calling, int face)? Worn;
            public Arm? Tool;
            public float Turn, Speed, Blow, Rest;
            public int Blows;
            public bool Placed;
        }

        readonly Run run;
        readonly WorldView view;
        readonly Siege siege;
        readonly Transform holder;
        readonly Shader shader;
        readonly List<Player> players = new List<Player>();
        /// <summary>Everything that was ever sewn for a people stays, for the next one who looks so.</summary>
        readonly Dictionary<(Race, Calling, int), Suit> wardrobe = new Dictionary<(Race, Calling, int), Suit>();
        readonly Sewing sewing = new Sewing();
        (Race race, Calling calling, int face)? atWork;
        readonly List<Cell> smokes = new List<Cell>();
        Town smoking;
        float lookAgain, owed;

        public TownView(Run run, WorldView view, Siege siege, Transform parent)
        {
            (this.run, this.view, this.siege) = (run, view, siege);
            holder = new GameObject("Town").transform;
            holder.SetParent(parent, false);
            shader = Art.Load<Shader>("Shaders/VertexColour");
        }

        /// <summary>False while somebody still waits for their clothes.</summary>
        public bool Dressed { get; private set; }

        public void Draw(Body player, float seconds)
        {
            Smoke(player, seconds);
            IReadOnlyList<Dweller> folk = run.World.Towns.Folk;
            Finish();
            Dressed = true;
            for (int i = 0; i < folk.Count; i++)
            {
                if (players.Count <= i) players.Add(new Player());
                Show(players[i], folk[i], player, seconds);
            }
            for (int i = folk.Count; i < players.Count; i++) Hide(players[i]);
        }

        static void Hide(Player one)
        {
            one.Placed = false;
            if (one.Body != null && one.Body.Root.gameObject.activeSelf) one.Body.Root.gameObject.SetActive(false);
        }

        void Finish()
        {
            if (!sewing.Ready(out _, out Suit suit) || atWork == null) return;
            wardrobe[atWork.Value] = suit;
            atWork = null;
        }

        bool Dress(Player one, (Race race, Calling calling, int face) as_)
        {
            if (one.Worn == as_) return true;
            if (!wardrobe.TryGetValue(as_, out Suit suit))
            {
                Dressed = false;
                if (atWork != null) return false;
                atWork = as_;
                sewing.Order(PeopleLooks.Of(as_.race, as_.calling, as_.face));
                return false;
            }
            if (one.Body == null)
            {
                one.Body = new Figure("Dweller", holder, shader);
                one.Grip = new Wielder(one.Body);
            }
            one.Body.Wear(PeopleLooks.Of(as_.race, as_.calling, as_.face), suit);
            one.Tool = PeopleLooks.ToolOf(as_.race, as_.calling);
            one.Grip.Give(one.Tool);
            one.Play.Take(one.Tool);
            one.Worn = as_;
            return true;
        }

        void Show(Player one, Dweller who, Body player, float seconds)
        {
            var at = new Vector3(who.X, who.Y, who.Z);
            if (!Dress(one, (who.Town.Race, who.Calling, (who.Number * 7 + who.Town.Number) % PeopleLooks.Faces))
                || who.Indoors || (at - new Vector3(player.X, player.Y, player.Z)).sqrMagnitude > Seen * Seen)
            {
                Hide(one);
                return;
            }
            float turn = Mathf.Atan2(who.FaceX, who.FaceZ) * Mathf.Rad2Deg;
            if (!one.Placed)
            {
                one.Placed = true;
                one.Turn = turn;
                one.Body.Root.gameObject.SetActive(true);
            }
            one.Turn = Mathf.LerpAngle(one.Turn, turn, 1f - Mathf.Exp(-seconds * 9f));
            one.Speed = Mathf.MoveTowards(one.Speed, who.Speed, seconds * 9f);
            one.Body.Root.SetPositionAndRotation(at, Quaternion.Euler(0f, one.Turn, 0f));

            bool works = who.Working && who.Speed == 0f && who.Calling != Calling.Guard && who.Calling != Calling.Carrier && who.Calling != Calling.Host;
            bool shoots = who.Calling == Calling.Guard && who.Rest > one.Rest + 0.1f;
            one.Rest = who.Rest;
            if (one.Tool is Arm tool)
            {
                bool drill = tool.Kind == ArmKind.Drill;
                if (drill) one.Play.Keep(works, seconds);
                one.Blow -= seconds;
                if (shoots || works && !drill && one.Blow <= 0f)
                {
                    one.Play.Strike(shoots ? 0 : one.Blows++, 0.35f, 1.05f);
                    one.Blow = Random.Range(1.15f, 1.7f);
                }
                one.Play.Tick(seconds);
            }
            var moves = new Moves
            {
                Speed = one.Speed, Along = 1f, Holding = one.Tool != null,
                Lean = one.Tool != null ? one.Play.Outside.Lean : 0f, Twist = one.Tool != null ? one.Play.Outside.Twist : 0f,
                Down = works ? 18f : 0f
            };
            one.Body.Pose(moves, seconds);
            one.Grip.Wield(one.Play, moves, 1, false, seconds);

            var cell = new Cell(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y + 0.6f), Mathf.FloorToInt(at.z));
            float sky = run.Light.Sky(cell) / 15f, lamp = run.Light.Lamp(cell) / 15f;
            one.Body.Paint(sky, lamp);
            ArmModel arm = one.Grip.Held;
            if (arm == null) return;
            view.Paint(arm.Root, sky, lamp, 0f);
            if (arm.Twin) view.Paint(arm.Twin.gameObject, sky, lamp, 0f);
        }

        void Smoke(Body player, float seconds)
        {
            if ((lookAgain -= seconds) <= 0f)
            {
                lookAgain = 2f;
                smoking = run.World.Towns.Nearest(player.Feet, t => t.State != TownState.Left && Mathf.Abs(t.Site.Cell.X - player.X) < SmokeSeen && Mathf.Abs(t.Site.Cell.Z - player.Z) < SmokeSeen);
                smokes.Clear();
                if (smoking != null) run.World.Towns.Smokes(smoking, smokes);
            }
            if (smokes.Count == 0) return;
            for (owed += seconds * Mathf.Min(110f, smokes.Count * 5f); owed >= 1f; owed--)
            {
                Cell c = smokes[Random.Range(0, smokes.Count)];
                view.Puff(new Vector3(c.X + 0.5f, c.Y + 0.1f, c.Z + 0.5f), smoking.Race == Race.Machine, siege.Sun);
            }
        }
    }
}
