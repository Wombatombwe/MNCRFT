using System.Collections.Generic;
using System.Linq;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>Draws attackers, what they spit, and the flame of the Hearth.</summary>
    public sealed partial class SiegeView : MonoBehaviour
    {
        static readonly int LocalId = Shader.PropertyToID("_Local");

        sealed class Figure
        {
            public GameObject Root;
            public Renderer[] Parts;
            public readonly List<Joint> Joints = new List<Joint>();
            public Joint Body, Skull;
            public Vector3 Last;
            /// <summary>Pace is 0 when standing and 1 at a run. Wind is the wind-up before a blow.</summary>
            /// <summary>0..1: how much a settler is walking, and how much he is at work.</summary>
            public float Stride, Toil;
            public string Model;
            public float Walked, Turn, Phase, Pace, Wind, LookX, LookY, Clock, Reel;
            /// <summary>The flame on a blaster's keg.</summary>
            public GameObject Spark;
            public bool Alive;
            /// <summary>The part of a turret that turns.</summary>
            public Transform Head;
            public Quaternion HeadRest;
            public float HeadTurn;
            /// <summary>The shield of someone who carries one.</summary>
            public GameObject Shield;
            /// <summary>Someone on bones, with movements of his own. All joints are empty then.</summary>
            public Warrior Warrior;
            public bool Flashed;
            /// <summary>The sound of a pump.</summary>
            public AudioSource Hum;
        }

        readonly Dictionary<Fluids.Pump, Figure> pumps = new Dictionary<Fluids.Pump, Figure>();
        readonly List<Fluids.Pump> idle = new List<Fluids.Pump>();

        enum Role { Body, Head, Jaw, Lid, Hang, Sack, Tail, Leg, Shin, Arm, Fore, Tip, Fuse }

        /// <summary>What a gnome is doing.</summary>
        enum Mood { Trade, Call, Guard, Aim, Idle, Dig, Stir }

        /// <summary>A part that turns about its own point. Turns are given in the axes of the whole figure: X nods, Y looks aside, Z leans.</summary>
        sealed class Joint
        {
            public Transform Part;
            public Role Role;
            public Joint Parent;
            /// <summary>1 or -1: legs and arms of one letter swing together.</summary>
            public float Side;
            public int Number;
            public Quaternion Rest, Turn = Quaternion.identity;
            /// <summary>Where it is when nothing moves, in the axes of the figure.</summary>
            public Vector3 Place, Size;
        }

        /// <summary>Someone beaten, on the way to the ground.</summary>
        sealed class Fallen
        {
            public Figure Figure;
            public EnemyKind Kind;
            public Vector3 At;
            public float Age, Speed, Side;
            public bool Landed;
        }

        readonly List<Fallen> fallen = new List<Fallen>();
        internal int Falling => fallen.Count;
        readonly Dictionary<Enemy, Figure> figures = new Dictionary<Enemy, Figure>();
        readonly Dictionary<Site, Figure> sites = new Dictionary<Site, Figure>();
        readonly Dictionary<Trap, Figure> traps = new Dictionary<Trap, Figure>();
        readonly HashSet<Trap> standing = new HashSet<Trap>();
        readonly List<Trap> removed = new List<Trap>();
        readonly List<Figure> helpers = new List<Figure>();
        readonly Dictionary<Missile, GameObject> missiles = new Dictionary<Missile, GameObject>();
        readonly List<Missile> landed = new List<Missile>();
        readonly HashSet<Missile> flying = new HashSet<Missile>();
        readonly List<Enemy> gone = new List<Enemy>();
        MaterialPropertyBlock properties;
        Run run;
        Siege siege;
        WorldView view;
        Transform flame;
        Vector3 flameSize;

        public void Show(Run newRun, Siege newSiege, WorldView newView)
        {
            run = newRun;
            siege = newSiege;
            view = newView;
            properties = new MaterialPropertyBlock();
            GameObject fire = Instantiate(Art.Load<GameObject>("Models/Flame"), transform);
            view.Paint(fire, 0f, 1f, 1.6f);
            flame = fire.transform;
            flame.localScale *= 0.75f;
            flameSize = flame.localScale;
        }

        readonly Dictionary<Site, GameObject> hovering = new Dictionary<Site, GameObject>();

        const float SiteShown = 40f, TrapShown = 60f;

        void DrawSites(Body player, float seconds)
        {
            foreach (Site site in run.World.AllSites)
            {
                var at = new Vector3(site.Cell.X + 0.5f, site.Cell.Y, site.Cell.Z + 0.5f);
                Vector3 to = new Vector3(player.X, player.Y, player.Z) - at;
                bool shown = site.State != SiteState.Done && to.sqrMagnitude < SiteShown * SiteShown;
                if (!sites.TryGetValue(site, out Figure figure))
                {
                    if (!shown) continue;
                    sites[site] = figure = Make(site.Kind == SiteKind.Chest ? "CursedChest" : site.Kind.ToString());
                    figure.Turn = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    // He crouches: there is no more than one block of room.
                    if (site.Kind == SiteKind.Gnome) figure.Root.transform.localScale = Vector3.one * 0.76f;
                }
                figure.Root.SetActive(shown);
                if (!shown) continue;
                // People follow the player with their eyes, a chest stays as it is.
                bool thing = site.Kind == SiteKind.Chest || site.Kind == SiteKind.Pack || site.Kind == SiteKind.Altar;
                if (!thing) figure.Turn = Mathf.LerpAngle(figure.Turn, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-Time.deltaTime * 6f));
                float glow = site.Kind != SiteKind.Chest ? 0.5f : (site.State == SiteState.Fighting ? 1.6f : 1f) + 0.4f * Mathf.Sin(Time.time * (site.State == SiteState.Fighting ? 9f : 2.5f));
                if (thing) Stand(figure, at, site.Cell, glow);
                if (site.Kind == SiteKind.Altar) Hover(site, figure, at);
                if (thing) continue;
                Live(figure, at, site.Kind == SiteKind.Trader ? Mood.Trade : Mood.Call, site.Cell, glow, seconds, player, 0f);
            }
        }

        /// <summary>The relic turns slowly over its altar.</summary>
        void Hover(Site site, Figure altar, Vector3 at)
        {
            if (!hovering.TryGetValue(site, out GameObject relic))
            {
                if (!(siege.RelicOn(site) is Relic kind)) return;
                relic = new GameObject("Relic");
                relic.transform.SetParent(altar.Root.transform, false);
                Instantiate(Art.Load<GameObject>("Models/Relic" + kind), relic.transform);
                view.Paint(relic, 0.6f, 0.9f, 1.4f);
                hovering[site] = relic;
            }
            relic.transform.SetPositionAndRotation(at + new Vector3(0f, 0.98f + 0.05f * Mathf.Sin(Time.time * 1.6f), 0f), Quaternion.Euler(0f, Time.time * 40f, 0f));
        }

        static readonly string[] Archers = { "GnomeArcher", "GnomeArcherTwo", "GnomeArcherThree" };

        void DrawHelpers(Body player, float seconds)
        {
            for (int i = 0; i < siege.Helpers.Count; i++)
            {
                Helper helper = siege.Helpers[i];
                var at = new Vector3(helper.X, helper.Y, helper.Z);
                string model = helper.Job == Job.Guard ? Archers[i % Archers.Length] : "Gnome" + helper.Job;
                if (helpers.Count <= i) helpers.Add(null);
                if (helpers[i] == null || helpers[i].Model != model)
                {
                    // A new job, new clothes.
                    if (helpers[i] != null) Destroy(helpers[i].Root);
                    helpers[i] = Make(model);
                    helpers[i].Model = model;
                    helpers[i].Phase = i * 1.9f;
                    helpers[i].Last = at;
                }
                Figure figure = helpers[i];
                bool shown = (at - new Vector3(player.X, player.Y, player.Z)).sqrMagnitude < TrapShown * TrapShown;
                figure.Root.SetActive(shown);
                if (helper.Job == Job.Cook) DrawPot(helper, player);
                if (!shown) continue;
                figure.Turn = Mathf.LerpAngle(figure.Turn, Mathf.Atan2(helper.FaceX, helper.FaceZ) * Mathf.Rad2Deg, 1f - Mathf.Exp(-Time.deltaTime * 10f));
                float recoil = helper.Doing == Doing.Shoot && helper.Job == Job.Guard ? Mathf.Clamp01((helper.Rest - Siege.HelperEvery + 0.3f) / 0.3f) : 0f;
                Vector3 moved = at - figure.Last;
                figure.Last = at;
                moved.y = 0f;
                figure.Walked += Mathf.Min(1f, moved.magnitude);
                figure.Stride = Mathf.MoveTowards(figure.Stride, helper.Doing == Doing.Walk ? 1f : 0f, seconds * 6f);
                bool works = helper.Doing == Doing.Dig || helper.Doing == Doing.Cook || helper.Doing == Doing.Farm;
                figure.Toil = Mathf.MoveTowards(figure.Toil, works ? 1f : 0f, seconds * 4f);
                Mood mood = helper.Job == Job.Guard ? helper.Doing == Doing.Shoot ? Mood.Aim : Mood.Guard
                    : helper.Doing == Doing.Shoot ? Mood.Aim : helper.Job == Job.Cook ? Mood.Stir : helper.Job == Job.Miner || works ? Mood.Dig : Mood.Idle;
                var middle = new Cell(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y + 0.5f), Mathf.FloorToInt(at.z));
                Live(figure, at, mood, middle, helper.Job == Job.Guard ? 0.7f : 1.4f, seconds, player, recoil);
            }
            if (pot != null && !siege.Helpers.Any(h => h.Job == Job.Cook)) pot.Root.SetActive(false);
        }

        TownView towns;
        internal TownView Towns => towns;
        Figure pot;

        /// <summary>The cook's pot stands between him and the fire.</summary>
        void DrawPot(Helper cook, Body player)
        {
            pot ??= Make("Cauldron");
            Cell h = run.World.Hearth;
            var place = new Vector3(cook.Post.X + 0.5f, cook.Post.Y, cook.Post.Z + 0.5f);
            Vector3 to = new Vector3(h.X + 0.5f, cook.Post.Y, h.Z + 0.5f) - place;
            Vector3 at = place + to.normalized * 0.85f;
            var cell = new Cell(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y + 0.1f), Mathf.FloorToInt(at.z));
            bool stands = run.World.HasHearth && !run.World.IsSolid(cell) && run.World.IsSolid(cell.Down) && ((at - new Vector3(player.X, player.Y, player.Z)).sqrMagnitude < SiteShown * SiteShown);
            pot.Root.SetActive(stands);
            if (stands) Stand(pot, at, cell, cook.Doing == Doing.Cook ? 1.6f + 0.3f * Mathf.Sin(Time.time * 9f) : 0.2f);
        }

        void DrawTraps(Body player, float seconds)
        {
            standing.Clear();
            foreach (Trap trap in siege.Traps)
            {
                standing.Add(trap);
                var at = new Vector3(trap.Cell.X + 0.5f, trap.Cell.Y, trap.Cell.Z + 0.5f);
                if (!traps.TryGetValue(trap, out Figure figure))
                {
                    traps[trap] = figure = Make(trap.Kind.ToString());
                    foreach (Renderer part in figure.Parts)
                        if (part.name.Contains("_Head")) figure.Head = part.transform;
                    if (figure.Head) figure.HeadRest = figure.Head.rotation;
                }
                bool shown = (at - new Vector3(player.X, player.Y, player.Z)).sqrMagnitude < TrapShown * TrapShown;
                figure.Root.SetActive(shown);
                if (!shown) continue;
                // A lit keg blinks faster than anyone can miss.
                float glow = trap.Fuse.HasValue ? 1.5f + Mathf.Sin(Time.time * 45f) : 0.4f;
                // Spikes on a cord wait under the ground with only their tips to be seen, and leap up.
                bool down = trap.Kind == Block.Spikes && siege.Hidden(trap.Cell);
                figure.Pace = Mathf.MoveTowards(figure.Pace, down ? 1f : 0f, seconds * (down ? 3f : 14f));
                Stand(figure, at + Vector3.down * (0.37f * figure.Pace), trap.Cell, glow);
                if (!figure.Head) continue;
                figure.HeadTurn = Mathf.LerpAngle(figure.HeadTurn, Mathf.Atan2(trap.FaceX, trap.FaceZ) * Mathf.Rad2Deg, 1f - Mathf.Exp(-Time.deltaTime * 14f));
                figure.Head.rotation = Quaternion.Euler(0f, figure.HeadTurn, 0f) * figure.HeadRest;
            }
            removed.Clear();
            foreach (Trap trap in traps.Keys)
                if (!standing.Contains(trap)) removed.Add(trap);
            foreach (Trap trap in removed)
            {
                Destroy(traps[trap].Root);
                traps.Remove(trap);
            }
        }

        void DrawPumps(Body player, float seconds)
        {
            idle.Clear();
            idle.AddRange(pumps.Keys);
            foreach (Fluids.Pump pump in run.Fluids.Pumps)
            {
                idle.Remove(pump);
                var at = new Vector3(pump.Cell.X + 0.5f, pump.Cell.Y, pump.Cell.Z + 0.5f);
                if (!pumps.TryGetValue(pump, out Figure figure))
                {
                    pumps[pump] = figure = Make("Pump");
                    foreach (Renderer part in figure.Parts)
                        if (part.name.Contains("_Rod")) figure.Head = part.transform;
                    figure.Turn = (pump.Cell.GetHashCode() & 3) * 90f;
                    figure.Hum = figure.Root.AddComponent<AudioSource>();
                    figure.Hum.clip = Art.Load<AudioClip>("Sounds/pump_loop");
                    figure.Hum.loop = true;
                    figure.Hum.spatialBlend = 1f;
                    figure.Hum.rolloffMode = AudioRolloffMode.Linear;
                    figure.Hum.maxDistance = 26f;
                }
                figure.Pace = Mathf.MoveTowards(figure.Pace, pump.Working ? 1f : 0f, seconds * 1.5f);
                figure.Clock += seconds * figure.Pace;
                figure.Hum.volume = figure.Pace * 0.7f * Settings.Now.effects / 100f;
                if (figure.Pace > 0f && !figure.Hum.isPlaying) figure.Hum.Play();
                else if (figure.Pace <= 0f && figure.Hum.isPlaying) figure.Hum.Stop();
                Stand(figure, at, pump.Cell, 0.3f + figure.Pace);
                // The rod goes up slowly and down with a thump.
                float beat = Mathf.Repeat(figure.Clock * 1.5f, 1f);
                if (figure.Head) figure.Head.position = at + Vector3.up * (0.2f * (beat < 0.65f ? Mathf.SmoothStep(0f, 1f, beat / 0.65f) : Mathf.SmoothStep(1f, 0f, (beat - 0.65f) / 0.35f)));
            }
            foreach (Fluids.Pump pump in idle)
            {
                Destroy(pumps[pump].Root);
                pumps.Remove(pump);
            }
        }

        /// <summary>A thing on its spot.</summary>
        void Stand(Figure figure, Vector3 at, Cell cell, float glow)
        {
            figure.Root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, figure.Turn, 0f));
            Light(figure, cell, 0f, glow, 0f);
        }

        /// <summary>A gnome on his spot: he breathes, blinks, looks about and does what his mood says.</summary>
        void Live(Figure figure, Vector3 at, Mood mood, Cell cell, float glow, float seconds, Body player, float recoil)
        {
            figure.Clock += seconds;
            float t = figure.Clock + figure.Phase, breath = Mathf.Sin(t * 2f);
            // Raised arms and a lowered weapon change over in a moment, not at once.
            figure.Pace = Mathf.MoveTowards(figure.Pace, mood == Mood.Aim ? 1f : 0f, seconds * 4f);
            float aim = Mathf.SmoothStep(0f, 1f, figure.Pace);
            Transform root = figure.Root.transform;
            root.SetPositionAndRotation(at, Quaternion.Euler(0f, figure.Turn, 0f));
            Look(figure, player, at, mood == Mood.Aim ? 0f : 1f, seconds);
            // Now and then he has something to say.
            float talk = mood == Mood.Trade || mood == Mood.Call ? Mathf.Clamp01(Mathf.Sin(t * 0.7f) * 3f) : 0f;
            float step = Mathf.Sin(figure.Walked * 7f) * figure.Stride, lift = Mathf.Cos(figure.Walked * 7f), toil = Mathf.SmoothStep(0f, 1f, figure.Toil);
            // A slow lift and a quick blow.
            float swing = Mathf.Repeat(t / 0.55f, 1f), blow = swing < 0.65f ? Mathf.SmoothStep(0f, 1f, swing / 0.65f) : 1f - (swing - 0.65f) / 0.35f;
            bool shut = Mathf.Repeat(t, 3.7f) < 0.13f || recoil > 0.6f;
            foreach (Joint joint in figure.Joints)
            {
                float side = joint.Side, outer = Mathf.Sign(joint.Place.x);
                bool right = side < 0f;
                switch (joint.Role)
                {
                    case Role.Body:
                        joint.Part.position = root.position + root.rotation * (joint.Place * root.localScale.y + Vector3.up * (breath * 0.006f + Mathf.Abs(lift) * 0.03f * figure.Stride));
                        Bend(figure, joint, 2f * aim - 7f * recoil + 5f * figure.Stride + (mood == Mood.Dig ? toil * (12f - 14f * blow) : mood == Mood.Stir ? 7f * toil : 0f), mood == Mood.Call ? 6f * Mathf.Sin(t * 4.5f) : 3f * Mathf.Sin(t * 0.8f) * (1f - aim), mood == Mood.Call ? 4f * Mathf.Sin(t * 9f) : 1.5f * Mathf.Sin(t * 0.8f));
                        break;
                    case Role.Head:
                        Bend(figure, joint, figure.LookY + breath + talk * 2.5f * Mathf.Sin(t * 8f) + 5f * aim - 8f * recoil, figure.LookX, 3f * Mathf.Sin(t * 0.6f) * (1f - aim) + 7f * aim);
                        break;
                    case Role.Jaw:
                        Bend(figure, joint, -2f - breath - talk * 5f * (1f + Mathf.Sin(t * 13f)));
                        break;
                    case Role.Lid:
                        joint.Part.gameObject.SetActive(shut);
                        break;
                    case Role.Hang:
                        // A lantern hangs straight down, whatever the hand does.
                        joint.Part.rotation = root.rotation * Quaternion.Euler(6f * Mathf.Sin(t * 2.1f), 0f, 5f * Mathf.Sin(t * 1.6f)) * joint.Rest;
                        break;
                    case Role.Arm:
                        if (mood == Mood.Call) Bend(figure, joint, -150f + 24f * Mathf.Sin(t * 9f + side), 0f, 14f * outer);
                        else if (mood == Mood.Trade) Bend(figure, joint, right ? -34f + 4f * breath : -14f - 34f * talk + 9f * talk * Mathf.Sin(t * 5f), 0f, 5f * outer);
                        else if (mood == Mood.Dig || mood == Mood.Stir || mood == Mood.Idle)
                        {
                            float rest = (mood == Mood.Idle && right ? -26f : -8f) + 2f * breath - step * side * 30f;
                            float work = mood == Mood.Stir ? (right ? -58f + 9f * Mathf.Sin(t * 3f) : -24f) : right ? -38f - 82f * blow : -34f - 62f * blow;
                            Bend(figure, joint, Mathf.Lerp(rest, work, toil), right ? 14f * toil * (mood == Mood.Stir ? Mathf.Cos(t * 3f) : 0.6f) : 0f, 4f * outer * (1f - toil));
                        }
                        else Bend(figure, joint, Mathf.Lerp(-8f + 2f * breath, right ? -88f : -66f, aim) - 12f * recoil, right ? 0f : -30f * aim * outer, 4f * outer * (1f - aim));
                        break;
                    case Role.Fore:
                        if (mood == Mood.Call) Bend(figure, joint, -18f + 18f * Mathf.Sin(t * 9f + side + 0.8f));
                        else if (mood == Mood.Trade) Bend(figure, joint, right ? -48f : -16f - 34f * talk);
                        else if (mood == Mood.Dig || mood == Mood.Stir || mood == Mood.Idle) Bend(figure, joint, Mathf.Lerp(mood == Mood.Idle && right ? -40f : -14f - 10f * figure.Stride, mood == Mood.Stir ? 14f : -30f, toil));
                        else Bend(figure, joint, Mathf.Lerp(right ? -72f : -58f, right ? -2f : -20f, aim) - 6f * recoil, right ? 0f : -24f * outer * (1f - aim));
                        break;
                    case Role.Leg:
                        Bend(figure, joint, step * side * 34f);
                        break;
                    case Role.Shin:
                        Bend(figure, joint, Mathf.Max(0f, -lift * side) * 46f * figure.Stride);
                        break;
                    default:
                        Bend(figure, joint, 0f);
                        break;
                }
            }
            Light(figure, cell, 0f, glow, 0f);
        }

        public void Draw(float seconds, Body player)
        {
            Cell h = run.World.Hearth;
            flame.position = new Vector3(h.X + 0.5f, h.Y + 0.95f, h.Z + 0.5f);
            flame.gameObject.SetActive(run.World.HasHearth);
            float dance = 1f + 0.16f * (Mathf.PerlinNoise(Time.time * 5f, 3f) - 0.5f);
            // The model stands on its own Z axis, as exported.
            flame.localScale = new Vector3(flameSize.x, flameSize.y, flameSize.z * dance);

            DrawAnimals(seconds);
            foreach (Figure figure in figures.Values) figure.Alive = false;
            foreach (Enemy enemy in siege.Enemies)
            {
                if (!figures.TryGetValue(enemy, out Figure figure)) figures[enemy] = figure = Make(enemy);
                figure.Alive = true;
                Pose(enemy, figure, seconds, player);
            }
            gone.Clear();
            foreach (var pair in figures)
                if (!pair.Value.Alive) gone.Add(pair.Key);
            foreach (Enemy enemy in gone)
            {
                Figure figure = figures[enemy];
                figures.Remove(enemy);
                // Whoever blows up or is called back leaves nothing behind.
                if (enemy.Health > 0f || enemy.Fuse.HasValue || fallen.Count >= MostFallen) Destroy(figure.Root);
                else fallen.Add(new Fallen { Figure = figure, Kind = enemy.Kind, At = Place(enemy), Side = Random.value < 0.5f ? -1f : 1f });
            }
            for (int i = fallen.Count - 1; i >= 0; i--)
            {
                if (Fall(fallen[i], seconds)) continue;
                Destroy(fallen[i].Figure.Root);
                fallen.RemoveAt(i);
            }
            foreach (Shot shot in siege.Shots)
            {
                var at = new Vector3(shot.X, shot.Y, shot.Z);
                if (shot.Boulder) view.DrawBoulder(at);
                else if (shot.Rock) view.DrawRock(at, shot.Falls);
                else if (shot.Frost || shot.Shard) view.DrawShard(at, shot.Frost);
                else view.DrawGlob(at, 0.22f);
            }
            DrawTricks(player, seconds);
            DrawMissiles();
            foreach (Enemy enemy in siege.Enemies)
                if (enemy.Burn > 0f) view.Smoulder(new Vector3(enemy.Body.X, enemy.MiddleY, enemy.Body.Z), seconds * 0.5f);
            DrawSites(player, seconds);
            DrawHelpers(player, seconds);
            towns ??= run.World.Towns != null ? new TownView(run, view, siege, transform) : null;
            towns?.Draw(player, seconds);
            DrawTraps(player, seconds);
            DrawPumps(player, seconds);
            DrawMachines(player, seconds);
        }

        void DrawMissiles()
        {
            flying.Clear();
            foreach (Missile missile in siege.Missiles)
            {
                flying.Add(missile);
                if (!missiles.TryGetValue(missile, out GameObject shown))
                {
                    bool bolt = missile.Kind == MissileKind.Bolt || missile.Kind == MissileKind.Spark;
                    bool bomb = missile.Kind == MissileKind.Bomb || missile.Kind == MissileKind.Charge;
                    shown = new GameObject(missile.Kind.ToString());
                    shown.transform.SetParent(transform, false);
                    bool made = missile.Kind >= MissileKind.Pebble || (missile.Arm != null && !bolt);
                    GameObject model = Instantiate(made ? Pieces.Now.Missile(missile.Kind, missile.Arm?.Ore ?? Ore.Iron) : Art.Load<GameObject>(bolt ? "Models/Bolt" : bomb ? "Models/BombIron" : "Models/Arrow"), shown.transform);
                    model.SetActive(true);
                    model.name = "Model";
                    shown.transform.localScale = Vector3.one * (missile.Kind == MissileKind.Spark ? 0.5f : missile.Kind == MissileKind.Bomb ? 0.8f : missile.Kind == MissileKind.Charge ? 1.5f : 1f);
                    view.Paint(shown, missile.Kind == MissileKind.Arrow ? 0.8f : 0.4f, missile.Kind == MissileKind.FireArrow ? 2.2f : 0.7f, bolt ? 1.6f : 0.4f);
                    missiles[missile] = shown;
                }
                shown.transform.SetPositionAndRotation(new Vector3(missile.X, missile.Y, missile.Z),
                    Quaternion.LookRotation(new Vector3(missile.SpeedX, missile.SpeedY, missile.SpeedZ)));
                Spin(missile.Kind, shown.transform.GetChild(0));
            }
            landed.Clear();
            foreach (Missile missile in missiles.Keys)
                if (!flying.Contains(missile)) landed.Add(missile);
            foreach (Missile missile in landed)
            {
                Destroy(missiles[missile]);
                missiles.Remove(missile);
            }
        }

        /// <summary>Some of what flies turns about itself.</summary>
        static void Spin(MissileKind kind, Transform model)
        {
            float t = Time.time;
            if (kind == MissileKind.Knife) model.localRotation = Quaternion.Euler(t * 1500f % 360f, 0f, 0f);
            else if (kind == MissileKind.Javelin) model.localRotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, t * 400f % 360f, 0f);
            else if (kind == MissileKind.Disc) model.localRotation = Quaternion.Euler(0f, -t * 1300f % 360f, 0f) * Quaternion.Euler(0f, 0f, 90f);
            else if (kind == MissileKind.Pebble) model.localRotation = Quaternion.Euler(t * 700f % 360f, t * 500f % 360f, 0f);
            else if (kind == MissileKind.Bomb && model.name == "Model") model.localRotation = Quaternion.Euler(t * 420f % 360f, 0f, 0f);
        }

        Figure Make(Enemy enemy)
        {
            Figure figure = Warrior.Has(enemy.Kind) ? MakeWarrior(enemy.Kind) : Make(enemy.Kind.ToString());
            figure.Last = Place(enemy);
            figure.Phase = figures.Count * 1.7f;
            foreach (Renderer part in figure.Parts)
                if (part.name.Contains("_Fuse")) figure.Spark = part.gameObject;
            figure.Turn = Mathf.Atan2(enemy.FaceX, enemy.FaceZ) * Mathf.Rad2Deg;
            // A warrior with a weapon has both hands full.
            if (enemy.Shield > 0f && !(figure.Warrior && figure.Warrior.Armed))
            {
                // The model stands on its own axes, as exported, so it gets a holder of its own.
                figure.Shield = new GameObject("Shield");
                figure.Shield.transform.SetParent(figure.Root.transform, false);
                Instantiate(Art.Load<GameObject>("Models/Shield"), figure.Shield.transform);
                foreach (Renderer part in figure.Shield.GetComponentsInChildren<Renderer>()) part.sharedMaterial = view.ColourMaterial;
                figure.Parts = figure.Root.GetComponentsInChildren<Renderer>();
            }
            return figure;
        }

        Figure MakeWarrior(EnemyKind kind)
        {
            var root = new GameObject(kind.ToString());
            root.transform.SetParent(transform, false);
            var figure = new Figure { Root = root, Warrior = Warrior.Make(root, kind) };
            figure.Parts = root.GetComponentsInChildren<Renderer>();
            return figure;
        }

        /// <summary>Shortly before a blow something flashes, so that it can be met in time.</summary>
        void Flash(Enemy enemy, Figure figure, Vector3 at)
        {
            if (enemy.Flashes && !figure.Flashed) view.Glint(at);
            figure.Flashed = enemy.Flashes;
        }

        /// <summary>What a figure without bones strikes with: a sting, a fist or the head.</summary>
        static Vector3 Striker(EnemyKind kind, Figure figure, Vector3 ahead, Vector3 otherwise)
        {
            Role with = kind == EnemyKind.Hornet || kind == EnemyKind.Scorpion ? Role.Tail : TwoFists(kind) ? Role.Fore : Role.Head;
            Joint last = null;
            foreach (Joint joint in figure.Joints)
                if (joint.Role == with && (last == null || joint.Number > last.Number)) last = joint;
            if (last == null || !last.Part.TryGetComponent(out Renderer part)) return otherwise;
            Bounds box = part.bounds;
            return box.center + ahead * (Mathf.Abs(ahead.x) * box.extents.x + Mathf.Abs(ahead.z) * box.extents.z + 0.1f);
        }

        /// <summary>How near to the player the fangs come in the picture, in metres.</summary>
        const float Elbow = 0.55f;

        void PoseWarrior(Enemy enemy, Figure figure, float seconds, Body player)
        {
            Vector3 at = Place(enemy), moved = at - figure.Last;
            figure.Last = at;
            moved.y = 0f;
            figure.Turn = Mathf.LerpAngle(figure.Turn, Mathf.Atan2(enemy.FaceX, enemy.FaceZ) * Mathf.Rad2Deg, 1f - Mathf.Exp(-seconds * 14f));
            Quaternion turn = Quaternion.Euler(0f, figure.Turn, 0f);
            figure.Root.transform.SetPositionAndRotation(at, turn);
            bool keeper = enemy == siege.Keeper, warns = keeper && (siege.Act == KeeperAct.RaiseArms || siege.Act == KeeperAct.LiftRock || siege.Act == KeeperAct.Crouch), roars = keeper && siege.Act == KeeperAct.Roar;
            if (keeper) figure.Warrior.Acts = (siege.Act, siege.ActPart);
            bool busy = (keeper && siege.Act != KeeperAct.Walk) || enemy.Reel > 0f || enemy.Asleep || enemy.Daze > 0f || enemy.Paw > 0f || enemy.Charge > 0f;
            figure.Warrior.Look(new Vector3(player.X, player.Y + Body.EyeHeight, player.Z), busy ? 0f : enemy.Windup > 0f ? 0.5f : 1f, seconds);
            figure.Warrior.Pose(enemy, Quaternion.Inverse(turn) * moved, seconds, enemy.Chill > 0f ? 0.45f : 1f);
            if (!figure.Warrior.Armed && !keeper)
            {
                // Whoever bites draws up before the eyes of the player and does not go through them.
                Vector3 ahead = turn * Vector3.forward, to = new Vector3(player.X - at.x, 0f, player.Z - at.z);
                float past = Vector3.Dot(figure.Warrior.BladeTip - at, ahead) + Elbow - Vector3.Dot(to, ahead);
                if (past > 0f && Mathf.Abs(Vector3.Cross(ahead, to).y) < 0.8f && Vector3.Dot(to, ahead) > 0f) figure.Root.transform.position = at - ahead * Mathf.Min(past, 0.8f);
            }
            Flash(enemy, figure, figure.Warrior.BladeTip);
            var middle = new Cell(Mathf.FloorToInt(at.x), Mathf.FloorToInt(enemy.MiddleY), Mathf.FloorToInt(at.z));
            float hurt = enemy.Hurt > 0f ? keeper ? 0.35f : 0.7f : enemy.Fuse.HasValue ? 0.4f + 0.4f * Mathf.Sin(Time.time * 40f) : 0f;
            if (!figure.Warrior.Armed && !keeper)
            {
                // What is not made of bones gives a little when it is hit.
                float soft = Mathf.Clamp01(enemy.Hurt / 0.18f);
                // Whoever is about to blow up swells.
                float swell = enemy.Fuse.HasValue ? 1f + 0.16f * (1f - enemy.Fuse.Value / Siege.BlasterFuse) : 1f;
                figure.Root.transform.localScale = swell * new Vector3(1f + soft * 0.07f, 1f - soft * 0.09f, 1f + soft * 0.07f);
            }
            if (figure.Shield)
            {
                figure.Shield.SetActive(enemy.Shield > 0f);
                // Low enough to look over it; a blow swings it aside.
                float blow = Mathf.Clamp01(enemy.Swing * 3f - 2f);
                figure.Shield.transform.localPosition = new Vector3(0f, 0.03f, 0.95f);
                figure.Shield.transform.localRotation = Quaternion.Euler(-9f, 24f * blow, 0f);
                figure.Shield.transform.localScale = Vector3.one * 0.86f;
            }
            // The fire in the eyes flares up before a blow, goes dim in whoever is open and is almost out in who sleeps.
            float glow = enemy.Asleep ? 0.3f : enemy.Open || keeper && siege.Act == KeeperAct.Stunned ? 0.35f + 0.2f * Mathf.Sin(Time.time * 14f) : 1.3f + (enemy.Windup > 0f || warns ? 0.5f : 0f) + (roars ? 1.5f * Mathf.Sin(siege.ActPart * Mathf.PI) : 0f) + (figure.Flashed ? 1.4f : 0f);
            Light(figure, middle, hurt + (figure.Flashed ? 0.25f : 0f), glow + hurt, enemy.Chill > 0f ? 0.75f : 0f);
        }

        /// <summary>Whoever is on bones has a fall of his own; he lies for a while and sinks away.</summary>
        bool FallWarrior(Fallen one, float seconds)
        {
            one.Age += seconds;
            Drop(one, seconds);
            Warrior warrior = one.Figure.Warrior;
            var cell = new Cell(Mathf.FloorToInt(one.At.x), Mathf.FloorToInt(one.At.y + 0.3f), Mathf.FloorToInt(one.At.z));
            if (one.Age >= warrior.FallTime && one.Speed <= 0f && !one.Landed)
            {
                one.Landed = true;
                bool rock = one.Kind == EnemyKind.Keeper || one.Kind == EnemyKind.Brute || one.Kind == EnemyKind.Golem;
                view.Burst(cell, rock ? Block.Rubble : Block.Dirt, one.Kind == EnemyKind.Keeper ? 60 : 12);
            }
            // The Keeper lies for longer, and there is more of him to go.
            float lies = one.Kind == EnemyKind.Keeper ? 4.5f : 3f, goes = one.Kind == EnemyKind.Keeper ? 1.6f : 0.8f;
            float sink = Mathf.SmoothStep(0f, 1f, (one.Age - lies) / goes);
            one.Figure.Root.transform.position = one.At + Vector3.down * (warrior.Sinks * sink);
            warrior.Fall(one.Age, seconds);
            Light(one.Figure, cell, 0f, 1.3f * Mathf.Clamp01(1f - one.Age), 0f);
            return one.Age < lies + goes;
        }

        /// <summary>Whoever dies in the air or on an edge drops to the ground first.</summary>
        void Drop(Fallen one, float seconds)
        {
            int x = Mathf.FloorToInt(one.At.x), z = Mathf.FloorToInt(one.At.z);
            if (run.World.IsSolid(new Cell(x, Mathf.FloorToInt(one.At.y - 0.02f), z)))
            {
                one.Speed = 0f;
                return;
            }
            one.Speed += 20f * seconds;
            one.At.y -= Mathf.Min(one.Speed * seconds, 0.45f);
            int floor = Mathf.FloorToInt(one.At.y);
            if (run.World.IsSolid(new Cell(x, floor, z))) one.At.y = floor + 1f;
        }

        Figure Make(string model)
        {
            var root = new GameObject(model);
            root.transform.SetParent(transform, false);
            Instantiate(Art.Load<GameObject>("Models/" + model), root.transform);
            var figure = new Figure { Root = root, Parts = root.GetComponentsInChildren<Renderer>() };
            foreach (Renderer part in figure.Parts)
            {
                part.sharedMaterial = view.ColourMaterial;
                part.shadowCastingMode = ShadowCastingMode.On;
                string name = part.name.Substring(part.name.IndexOf('_') + 1);
                foreach (Role role in Roles)
                {
                    string word = role.ToString();
                    if (!name.StartsWith(word)) continue;
                    string rest = name.Substring(word.Length);
                    int.TryParse(rest.TrimStart('A', 'B'), out int number);
                    var joint = new Joint
                    {
                        Part = part.transform, Role = role, Side = rest.StartsWith("A") ? 1f : -1f, Number = number,
                        Rest = part.transform.rotation, Place = part.transform.position, Size = part.transform.localScale
                    };
                    figure.Joints.Add(joint);
                    if (role == Role.Body) figure.Body = joint;
                    if (role == Role.Head) figure.Skull = joint;
                    break;
                }
            }
            // Parts hang on one another: a hand follows its elbow, an elbow its shoulder. Parents come first.
            figure.Joints.Sort((a, b) => Depth(a.Role) != Depth(b.Role) ? Depth(a.Role) - Depth(b.Role) : string.CompareOrdinal(a.Part.name, b.Part.name));
            foreach (Joint joint in figure.Joints)
            {
                Role? above = joint.Role switch
                {
                    Role.Body => null, Role.Leg => null, Role.Jaw => Role.Head, Role.Lid => Role.Head, Role.Hang => Role.Fore, Role.Shin => Role.Leg, Role.Fore => Role.Arm, Role.Tip => Role.Arm, _ => Role.Body
                };
                if (above.HasValue) joint.Parent = figure.Joints.Find(j => j.Role == above.Value && (joint.Role != Role.Shin && joint.Role != Role.Fore && joint.Role != Role.Tip && joint.Role != Role.Hang || j.Side == joint.Side));
                if (joint.Parent != null) joint.Part.SetParent(joint.Parent.Part, true);
                joint.Size = joint.Part.localScale;
            }
            return figure;
        }

        static readonly Role[] Roles = (Role[])System.Enum.GetValues(typeof(Role));
        static int Depth(Role role) => role == Role.Body || role == Role.Leg ? 0 : role == Role.Shin || role == Role.Head || role == Role.Arm || role == Role.Sack || role == Role.Tail || role == Role.Fuse ? 1 : role == Role.Hang ? 3 : 2;

        static Vector3 Place(Enemy enemy) => new Vector3(enemy.Body.X, enemy.Body.Y, enemy.Body.Z);

        /// <summary>How far the Keeper leans and raises his arms, in degrees, and how deep he stands in the ground.</summary>
        (float lean, float armA, float armB, float sunk) KeeperPose()
        {
            float part = siege.ActPart, soon = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, part * 1.6f));
            // The blow itself comes in the last moment of the warning.
            float fall = Mathf.Clamp01((part - 0.88f) / 0.12f);
            switch (siege.Act)
            {
                case KeeperAct.Rise: return (0f, 0f, 0f, 3.4f * (1f - Mathf.SmoothStep(0f, 1f, part)));
                case KeeperAct.RaiseArms: return (-10f * soon + 32f * fall, -165f * soon + 130f * fall, -165f * soon + 130f * fall, 0f);
                case KeeperAct.LiftRock: return (-8f * soon + 20f * fall, -170f * soon + 110f * fall, 0f, 0f);
                case KeeperAct.Crouch: return (30f * soon, 45f * soon, 45f * soon, 0f);
                case KeeperAct.Charge: return (34f, 50f, 50f, 0f);
                case KeeperAct.Stunned: return (22f + Mathf.Sin(Time.time * 5f) * 4f, -12f, -12f, 0f);
                case KeeperAct.Roar: return (-16f * Mathf.Sin(part * Mathf.PI), -50f * Mathf.Sin(part * Mathf.PI), -50f * Mathf.Sin(part * Mathf.PI), 0f);
                default: return (0f, 0f, 0f, 0f);
            }
        }

        const int MostFallen = 24;
        const float LookFar = 14f;

        /// <summary>Turns a part about its joint, together with everything that hangs on it.</summary>
        static void Bend(Figure figure, Joint joint, float nod, float aside = 0f, float lean = 0f)
        {
            Quaternion above = joint.Parent?.Turn ?? figure.Root.transform.rotation;
            joint.Turn = above * Quaternion.Euler(nod, aside, lean);
            joint.Part.rotation = joint.Turn * joint.Rest;
        }

        void Pose(Enemy enemy, Figure figure, float seconds, Body player)
        {
            if (figure.Warrior)
            {
                PoseWarrior(enemy, figure, seconds, player);
                return;
            }
            bool keeper = enemy == siege.Keeper;
            EnemyKind kind = enemy.Kind;
            var (lean, armA, armB, sunk) = keeper ? KeeperPose() : (0f, 0f, 0f, 0f);
            float tall = enemy.Body.Height;
            Vector3 at = Place(enemy), moved = at - figure.Last;
            figure.Last = at;
            moved.y = 0f;
            figure.Walked += moved.magnitude;
            // Frost slows the breath as well as the feet.
            float quick = enemy.Chill > 0f ? 0.45f : 1f;
            figure.Clock += seconds * quick;
            if (seconds > 0f) figure.Pace = Mathf.MoveTowards(figure.Pace, Mathf.Clamp01(moved.magnitude / seconds / (enemy.Info.Speed * 0.6f)), seconds * 5f);
            float was = figure.Turn;
            figure.Turn = Mathf.LerpAngle(figure.Turn, Mathf.Atan2(enemy.FaceX, enemy.FaceZ) * Mathf.Rad2Deg, 1f - Mathf.Exp(-seconds * 12f));
            float bank = seconds > 0f ? Mathf.Clamp(Mathf.DeltaAngle(was, figure.Turn) / seconds * -0.12f, -28f, 28f) : 0f;

            // A blow falls at once and fades; before the next one everybody visibly draws back.
            bool reels = enemy.Reel > 0f;
            float blow = reels ? 0f : Mathf.Clamp01(enemy.Swing * 3f - 2f), drawn = Duels.Wind(kind);
            // Whoever strikes by hand draws back exactly as long as the rules give the player to answer.
            float wish = reels ? 0f : drawn > 0f ? enemy.Windup > 0f ? 1f : 0f : enemy.Swing > 0f && enemy.Swing < 0.35f ? 1f - enemy.Swing / 0.35f : 0f;
            figure.Wind = blow > 0f ? 0f : Mathf.MoveTowards(figure.Wind, wish, seconds * (wish <= figure.Wind ? 2.5f : drawn > 0f ? 1.5f / drawn : 8f));
            figure.Reel = Mathf.MoveTowards(figure.Reel, reels ? enemy.Open ? 1f : 0.7f : 0f, seconds * 7f);
            float wind = Mathf.SmoothStep(0f, 1f, figure.Wind), pace = figure.Pace, t = figure.Clock + figure.Phase;
            float hurt = keeper ? 0f : Mathf.Clamp01(enemy.Hurt / 0.18f), breath = Mathf.Sin(t * 2.3f);
            float stride = figure.Walked * 9f / tall, step = Mathf.Sin(stride), lift = Mathf.Cos(stride);

            Quaternion turn = Quaternion.Euler(0f, figure.Turn, 0f);
            float lunge = blow * 0.24f - wind * 0.1f - hurt * 0.08f;
            Transform root = figure.Root.transform;
            if (Siege.IsNative(kind)) sunk = Buried(enemy, figure, seconds);
            // Whoever reels leans back and sways, one opened by a parry the most.
            Quaternion sways = figure.Reel > 0f ? Quaternion.Euler(-17f * figure.Reel, 0f, 7f * figure.Reel * Mathf.Sin(t * 6f)) : Quaternion.identity;
            root.SetPositionAndRotation(at + turn * Vector3.forward * (lunge - 0.1f * figure.Reel) + Vector3.down * sunk, turn * sways);
            Look(figure, player, at, (keeper && siege.Act != KeeperAct.Walk) || enemy.Asleep || enemy.Charge > 0f ? 0f : 1f, seconds);
            var motion = new Motion(t, pace, step, lift, wind, blow, hurt, breath, bank, seconds);

            bool lit = enemy.Fuse.HasValue;
            foreach (Joint joint in figure.Joints)
            {
                float side = joint.Side;
                if (Siege.IsNative(kind) && Bend(enemy, figure, joint, root.position, turn, motion)) continue;
                switch (joint.Role)
                {
                    case Role.Body:
                    {
                        float bob = (Mathf.Abs(lift) - 0.5f) * 0.035f * tall * pace, nod = lean + 6f * pace + blow * 24f - wind * 20f - hurt * 16f;
                        float aside = step * 5f * pace, tilt = step * 3.5f * pace;
                        if (kind == EnemyKind.Flyer) { bob = 0.05f * Mathf.Sin(t * 5f); nod = (enemy.Diving ? 42f : 10f * pace) - hurt * 20f; aside = 0f; tilt = bank; }
                        else if (Hovers(kind)) { bob = 0.09f + 0.06f * Mathf.Sin(t * 1.8f); nod = 13f * pace + blow * 18f - wind * 10f - hurt * 14f; aside = 4f * Mathf.Sin(t * 1.1f); tilt = bank * 0.6f + 2f * Mathf.Sin(t * 1.4f); }
                        else if (Crawls(kind)) { nod = blow * 14f - wind * 16f - hurt * 10f; bob *= 0.8f; aside = step * 4f * pace; tilt = step * 2f * pace; }
                        else if (lit) { aside += 5f * Mathf.Sin(t * 47f); nod += 4f * Mathf.Sin(t * 39f); }
                        joint.Part.position = root.position + turn * (joint.Place + Vector3.up * (bob + breath * 0.004f * tall));
                        Bend(figure, joint, nod, aside, tilt);
                        break;
                    }
                    case Role.Head:
                        Bend(figure, joint, figure.LookY - lean * 0.5f - blow * 10f + wind * 8f + hurt * 18f + breath * 1.5f, figure.LookX, kind == EnemyKind.Spitter ? 6f * Mathf.Sin(t * 0.9f) : 2f * Mathf.Sin(t * 0.7f));
                        break;
                    case Role.Jaw:
                    {
                        float roar = keeper && siege.Act == KeeperAct.Roar ? Mathf.Sin(siege.ActPart * Mathf.PI) : 0f;
                        Bend(figure, joint, kind == EnemyKind.Crawler ? 4f + 6f * Mathf.Sin(t * 9f) + wind * 22f - blow * 8f : 3f + 3f * breath + wind * 16f + blow * 24f + roar * 34f + hurt * 14f);
                        break;
                    }
                    case Role.Sack:
                        // The throat fills up before a shot.
                        Bend(figure, joint, 0f);
                        joint.Part.localScale = joint.Size * (1f + 0.06f * breath + 0.42f * wind - 0.28f * blow);
                        break;
                    case Role.Tail:
                        if (kind == EnemyKind.Blaster) Bend(figure, joint, 0f, 0f, step * -3f * pace);
                        else if (kind == EnemyKind.Shade) Bend(figure, joint, 20f * pace + 7f * Mathf.Sin(t * 2.6f + joint.Number * 1.3f), 0f, 7f * Mathf.Sin(t * 2.1f + joint.Number * 2.2f));
                        else Bend(figure, joint, 5f * breath - wind * 16f + hurt * 20f, (kind == EnemyKind.Flyer ? 22f : 15f) * Mathf.Sin(t * 3.1f) - step * 10f * pace);
                        break;
                    case Role.Leg:
                        if (Crawls(kind))
                        {
                            // Six legs, three at a time. They sweep to and fro and are lifted on the way forward.
                            float outer = Mathf.Sign(joint.Place.x), up = Mathf.Max(0f, -lift * side) * 20f * pace;
                            bool front = joint.Number < 2;
                            if (front) up += wind * 34f;
                            Bend(figure, joint, 0f, step * side * 17f * pace * outer, (up + 1.5f * Mathf.Sin(t * 4f + joint.Number * 2f)) * outer);
                        }
                        else Bend(figure, joint, step * side * 34f * pace);
                        break;
                    case Role.Shin:
                        Bend(figure, joint, Mathf.Max(0f, -lift * side) * 48f * pace);
                        break;
                    case Role.Arm:
                        if (kind == EnemyKind.Flyer)
                        {
                            // Wings beat about the length of the body; on a dive they are held up and back.
                            float beat = enemy.Diving ? 52f : 8f + 36f * Mathf.Sin(t * 19f);
                            Bend(figure, joint, 0f, 0f, beat * side);
                        }
                        else if (keeper) Bend(figure, joint, step * side * 18f * pace + (side > 0f ? armA : armB) + breath * 2f);
                        // Up with the spyglass while there is something to see.
                        else if (kind == EnemyKind.Scout) Bend(figure, joint, enemy.Flees ? step * side * 46f * pace : side > 0f ? -96f * (1f - pace) + 3f * breath : -14f + step * 24f * pace, side > 0f ? -16f * (1f - pace) : 0f);
                        else if (lit) Bend(figure, joint, -165f + 16f * Mathf.Sin(t * 31f + side), 0f, 10f * Mathf.Sin(t * 27f));
                        else if (kind == EnemyKind.Shade) Bend(figure, joint, -28f * pace - 14f + 7f * Mathf.Sin(t * 1.7f + side) - wind * 95f - blow * 48f);
                        else if (kind == EnemyKind.Spitter) Bend(figure, joint, step * side * 24f * pace - 8f + 4f * breath + wind * 32f - blow * 24f);
                        // A brute strikes with both fists.
                        else Bend(figure, joint, step * side * 24f * pace + 3f * breath - wind * (TwoFists(kind) ? 165f : 110f) - blow * 62f - hurt * 14f);
                        break;
                    case Role.Fore:
                        if (keeper) Bend(figure, joint, -14f - 10f * pace + (siege.Act == KeeperAct.LiftRock || siege.Act == KeeperAct.RaiseArms ? -16f : 0f));
                        else if (kind == EnemyKind.Scout) Bend(figure, joint, side > 0f && !enemy.Flees ? -12f * pace : -20f - 40f * pace);
                        else Bend(figure, joint, -10f - 16f * pace - wind * 34f + blow * 8f + (lit ? 20f * Mathf.Sin(t * 35f) : 3f * Mathf.Sin(t * 1.9f + side)));
                        break;
                    case Role.Tip:
                        // The outer wing follows the inner one a little late.
                        Bend(figure, joint, 0f, enemy.Diving ? 26f * side : 0f, (enemy.Diving ? -30f : 26f * Mathf.Sin(t * 19f - 1.1f)) * side);
                        break;
                }
            }

            Cell middle = new Cell(Mathf.FloorToInt(at.x), Mathf.FloorToInt(enemy.MiddleY), Mathf.FloorToInt(at.z));
            if (figure.Spark) figure.Spark.SetActive(lit);
            if (figure.Shield)
            {
                bool brute = kind == EnemyKind.Brute;
                figure.Shield.SetActive(enemy.Shield > 0f);
                // Low enough to look over it; a blow swings it aside.
                figure.Shield.transform.localPosition = new Vector3(brute ? -0.1f : 0f, (brute ? 0.32f : 0.03f) + Mathf.Abs(lift) * 0.03f * pace, (brute ? 0.72f : 0.9f) - 0.12f * hurt);
                figure.Shield.transform.localRotation = Quaternion.Euler(-9f - 12f * hurt, 24f * blow, step * 3f * pace);
                figure.Shield.transform.localScale = Vector3.one * (brute ? 1.5f : 0.86f);
            }
            // A lit blaster blinks and swells, so nobody misses it.
            float blink = lit ? 0.5f + 0.5f * Mathf.Sin(Time.time * 40f) : 0f;
            float swell = lit ? 1f + 0.16f * (1f - enemy.Fuse.Value / Siege.BlasterFuse) : 1f;
            // A hit squeezes for a moment.
            root.localScale = new Vector3(swell * (1f + hurt * 0.07f), swell * (1f - hurt * 0.09f), swell * (1f + hurt * 0.07f));
            if (!keeper) Flash(enemy, figure, enemy.Flashes && !figure.Flashed ? Striker(kind, figure, turn * Vector3.forward, at + turn * new Vector3(0f, tall + 0.15f, 0.25f)) : at);
            float flash = blink * 0.8f + (enemy.Hurt > 0f ? (keeper ? 0.35f : 0.8f) : 0f) + (figure.Flashed ? 0.45f : 0f);
            Light(figure, middle, flash, 1.4f + flash + wind * 0.8f, enemy.Chill > 0f ? 0.75f : 0f);
        }

        void Light(Figure figure, Cell middle, float flash, float glow, float frost)
        {
            properties.SetVector(LocalId, new Vector4(run.Light.Sky(middle) / 15f, run.Light.Lamp(middle) / 15f + flash, glow, frost));
            foreach (Renderer part in figure.Parts) part.SetPropertyBlock(properties);
        }

        /// <summary>Heads turn after the player when they are near, as far as a neck allows.</summary>
        static void Look(Figure figure, Body player, Vector3 at, float will, float seconds)
        {
            if (figure.Skull == null) return;
            Vector3 to = new Vector3(player.X, player.Y + Body.EyeHeight, player.Z) - (at + Vector3.up * figure.Skull.Place.y);
            float x = 0f, y = 0f;
            if (will > 0f && to.sqrMagnitude < LookFar * LookFar)
            {
                x = Mathf.DeltaAngle(figure.Turn, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                y = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                // Nobody looks through the back of the head.
                x = Mathf.Abs(x) > 115f ? 0f : Mathf.Clamp(x, -55f, 55f);
                y = Mathf.Clamp(y, -32f, 32f);
            }
            float follow = 1f - Mathf.Exp(-seconds * 7f);
            figure.LookX = Mathf.Lerp(figure.LookX, x, follow);
            figure.LookY = Mathf.Lerp(figure.LookY, y, follow);
        }

        /// <summary>One step of a fall. False when nothing is left to draw.</summary>
        bool Fall(Fallen one, float seconds)
        {
            Figure figure = one.Figure;
            if (figure.Warrior) return FallWarrior(one, seconds);
            one.Age += seconds;
            Transform root = figure.Root.transform;
            Quaternion turn = Quaternion.Euler(0f, figure.Turn, 0f);
            bool keeper = one.Kind == EnemyKind.Keeper, shade = Hovers(one.Kind), heavy = one.Kind == EnemyKind.Brute || one.Kind == EnemyKind.Golem;
            float down = keeper ? 1.6f : heavy ? 0.75f : 0.45f, lies = down + (keeper ? 2.5f : 0.9f), over = lies + (keeper ? 1.6f : 0.5f);
            var cell = new Cell(Mathf.FloorToInt(one.At.x), Mathf.FloorToInt(one.At.y + 0.3f), Mathf.FloorToInt(one.At.z));
            if (shade)
            {
                // Night does not fall, it blows away.
                float part = Mathf.Clamp01(one.Age / 0.7f);
                root.SetPositionAndRotation(one.At + Vector3.up * part * 0.9f, turn * Quaternion.Euler(-18f * part, 160f * part * part * one.Side, 0f));
                root.localScale = new Vector3(1f - part, 1f + part * 0.7f, 1f - part);
                Light(figure, cell, 0.3f * (1f - part), 1.4f + part * 2f, 0f);
                return part < 1f;
            }

            Drop(one, seconds);

            float fall = Mathf.Clamp01(one.Age / down);
            fall *= fall;
            // It lands, bounces a little and lies still.
            float after = Mathf.Clamp01((one.Age - down) / 0.25f), bounce = fall < 1f ? 0f : 7f * Mathf.Sin(after * Mathf.PI);
            if (fall >= 1f && !one.Landed)
            {
                one.Landed = true;
                view.Burst(cell, keeper || heavy ? Block.Rubble : Block.Dirt, keeper ? 60 : 10);
            }
            float sink = Mathf.SmoothStep(0f, 1f, (one.Age - lies) / (over - lies));
            bool flies = one.Kind == EnemyKind.Flyer || one.Kind == EnemyKind.Hornet, crawls = Crawls(one.Kind), roll = crawls || flies, aside = FourLegs(one.Kind);
            // Beetles and bats end up on their backs, the rest fall backwards, the Keeper on his face.
            Quaternion tip = roll || aside ? Quaternion.Euler(0f, 0f, ((aside ? 88f : 165f) * fall - bounce) * one.Side) : Quaternion.Euler(keeper ? 82f * fall - bounce * 0.5f : -84f * fall + bounce, 12f * fall * one.Side, 0f);
            // They turn about the feet; what lies on its back must not be under the ground.
            float raise = aside ? fall * 0.3f : roll ? fall * (crawls ? 0.75f : 0.5f) : fall * (keeper ? 0.7f : heavy ? 0.3f : 0.2f);
            root.SetPositionAndRotation(one.At + Vector3.up * (raise - sink * (keeper ? 2f : 0.5f)), turn * tip);
            root.localScale = Vector3.one * (1f - 0.75f * sink);
            foreach (Joint joint in figure.Joints)
            {
                float side = joint.Side, twitch = Mathf.Sin(one.Age * 23f + joint.Number * 2f) * (1f - after);
                switch (joint.Role)
                {
                    case Role.Body: Bend(figure, joint, 0f); break;
                    case Role.Head: Bend(figure, joint, keeper ? -14f * fall : 22f * fall, 16f * fall * one.Side); break;
                    case Role.Jaw: Bend(figure, joint, 22f * fall); break;
                    // Legs curl over the belly.
                    case Role.Leg: Bend(figure, joint, roll ? 0f : -16f * fall * (1f + side * 0.6f), 0f, crawls ? (-38f * fall + 10f * twitch) * Mathf.Sign(joint.Place.x) : 0f); break;
                    case Role.Shin: Bend(figure, joint, 30f * fall * (1f - side * 0.5f)); break;
                    case Role.Arm: Bend(figure, joint, flies || aside ? 0f : (keeper ? -150f : 12f) * fall + 12f * twitch, 0f, flies ? (-28f * fall + 20f * twitch) * side : aside ? 0f : (keeper ? 20f : 58f) * fall * Mathf.Sign(joint.Place.x)); break;
                    case Role.Fore: Bend(figure, joint, (keeper ? -22f : -6f) * fall); break;
                    case Role.Tip: Bend(figure, joint, 0f, 0f, -34f * fall * side); break;
                    default: Bend(figure, joint, 0f); break;
                }
            }
            if (figure.Spark) figure.Spark.SetActive(false);
            if (figure.Shield) figure.Shield.SetActive(false);
            // The fire inside goes out.
            Light(figure, cell, 0f, 1.4f * (1f - fall), 0f);
            return one.Age < over;
        }
    }
}
