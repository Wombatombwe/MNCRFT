using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>Draws attackers, what they spit, and the flame of the Hearth.</summary>
    public sealed class SiegeView : MonoBehaviour
    {
        static readonly int LocalId = Shader.PropertyToID("_Local");

        sealed class Figure
        {
            public GameObject Root;
            public Renderer[] Parts;
            public readonly List<(Transform part, Quaternion rest, float side, bool arm)> Limbs =
                new List<(Transform, Quaternion, float, bool)>();
            public Vector3 Last;
            public float Walked, Turn, Phase;
            /// <summary>The flame on a blaster's keg.</summary>
            public GameObject Spark;
            public bool Alive;
            /// <summary>The part of a turret that turns.</summary>
            public Transform Head;
            public Quaternion HeadRest;
            public float HeadTurn;
        }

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
            Cell h = run.World.Hearth;
            fire.transform.position = new Vector3(h.X + 0.5f, h.Y + 0.95f, h.Z + 0.5f);
            view.Paint(fire, 0f, 1f, 1.6f);
            flame = fire.transform;
            flame.localScale *= 0.75f;
            flameSize = flame.localScale;
        }

        const float SiteShown = 40f, TrapShown = 60f;

        void DrawSites(Body player)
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
                if (site.Kind != SiteKind.Chest) figure.Turn = Mathf.LerpAngle(figure.Turn, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-Time.deltaTime * 6f));
                float wave = site.Kind == SiteKind.Gnome ? -130f + 25f * Mathf.Sin(Time.time * 9f) : site.Kind == SiteKind.Trader ? -28f + 5f * Mathf.Sin(Time.time * 1.7f) : 0f;
                float glow = site.Kind != SiteKind.Chest ? 0.5f : (site.State == SiteState.Fighting ? 1.6f : 1f) + 0.4f * Mathf.Sin(Time.time * (site.State == SiteState.Fighting ? 9f : 2.5f));
                Stand(figure, at, wave, site.Cell, glow);
            }
        }

        void DrawHelpers()
        {
            for (int i = 0; i < siege.Helpers.Count; i++)
            {
                if (helpers.Count <= i) helpers.Add(Make("GnomeArcher"));
                Helper helper = siege.Helpers[i];
                Figure figure = helpers[i];
                figure.Turn = Mathf.LerpAngle(figure.Turn, Mathf.Atan2(helper.FaceX, helper.FaceZ) * Mathf.Rad2Deg, 1f - Mathf.Exp(-Time.deltaTime * 10f));
                Stand(figure, new Vector3(helper.Post.X + 0.5f, helper.Post.Y, helper.Post.Z + 0.5f), siege.Attacked ? -90f : -12f, helper.Post, 0.5f);
            }
        }

        void DrawTraps(Body player)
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
                Stand(figure, at, 0f, trap.Cell, glow);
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

        /// <summary>Someone on the spot, with the right arm turned by an angle.</summary>
        void Stand(Figure figure, Vector3 at, float arm, Cell cell, float glow)
        {
            Quaternion turn = Quaternion.Euler(0f, figure.Turn, 0f);
            figure.Root.transform.SetPositionAndRotation(at, turn);
            foreach (var (part, rest, side, isArm) in figure.Limbs)
                if (isArm && side < 0f) part.rotation = turn * Quaternion.Euler(arm, 0f, 0f) * rest;
            properties.SetVector(LocalId, new Vector4(run.Light.Sky(cell) / 15f, run.Light.Lamp(cell) / 15f, glow, 0f));
            foreach (Renderer part in figure.Parts) part.SetPropertyBlock(properties);
        }

        public void Draw(float seconds, Body player)
        {
            float life = Mathf.Lerp(0.35f, 1f, siege.Hearth / Siege.MaxHearth);
            float dance = 1f + 0.16f * (Mathf.PerlinNoise(Time.time * 5f, 3f) - 0.5f);
            // The model stands on its own Z axis, as exported.
            flame.localScale = new Vector3(flameSize.x * life, flameSize.y * life, flameSize.z * life * dance);

            foreach (Figure figure in figures.Values) figure.Alive = false;
            foreach (Enemy enemy in siege.Enemies)
            {
                if (!figures.TryGetValue(enemy, out Figure figure)) figures[enemy] = figure = Make(enemy);
                figure.Alive = true;
                Pose(enemy, figure, seconds);
            }
            gone.Clear();
            foreach (var pair in figures)
                if (!pair.Value.Alive) gone.Add(pair.Key);
            foreach (Enemy enemy in gone)
            {
                Destroy(figures[enemy].Root);
                figures.Remove(enemy);
            }
            foreach (Shot shot in siege.Shots)
            {
                var at = new Vector3(shot.X, shot.Y, shot.Z);
                if (shot.Rock) view.DrawRock(at, shot.Falls);
                else view.DrawGlob(at, 0.22f);
            }
            DrawMissiles();
            DrawSites(player);
            DrawHelpers();
            DrawTraps(player);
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
                    Instantiate(Art.Load<GameObject>(bolt ? "Models/Bolt" : bomb ? "Models/BombIron" : "Models/Arrow"), shown.transform);
                    shown.transform.localScale = Vector3.one * (missile.Kind == MissileKind.Spark ? 0.5f : missile.Kind == MissileKind.Bomb ? 0.8f : missile.Kind == MissileKind.Charge ? 1.5f : 1f);
                    view.Paint(shown, missile.Kind == MissileKind.Arrow ? 0.8f : 0.4f, missile.Kind == MissileKind.FireArrow ? 2.2f : 0.7f, bolt ? 1.6f : 0.4f);
                    missiles[missile] = shown;
                }
                shown.transform.SetPositionAndRotation(new Vector3(missile.X, missile.Y, missile.Z),
                    Quaternion.LookRotation(new Vector3(missile.SpeedX, missile.SpeedY, missile.SpeedZ)));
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

        Figure Make(Enemy enemy)
        {
            Figure figure = Make(enemy.Kind.ToString());
            figure.Last = Place(enemy);
            figure.Phase = figures.Count * 1.7f;
            foreach (Renderer part in figure.Parts)
                if (part.name.Contains("_Fuse")) figure.Spark = part.gameObject;
            figure.Turn = Mathf.Atan2(enemy.FaceX, enemy.FaceZ) * Mathf.Rad2Deg;
            return figure;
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
                part.shadowCastingMode = ShadowCastingMode.Off;
                bool leg = part.name.Contains("_Leg"), arm = part.name.Contains("_Arm");
                if (leg || arm) figure.Limbs.Add((part.transform, part.transform.rotation, part.name.Contains("LegA") || part.name.Contains("ArmA") ? 1f : -1f, arm));
            }
            return figure;
        }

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

        void Pose(Enemy enemy, Figure figure, float seconds)
        {
            bool keeper = enemy == siege.Keeper;
            var (lean, armA, armB, sunk) = keeper ? KeeperPose() : (0f, 0f, 0f, 0f);
            Vector3 at = Place(enemy), moved = at - figure.Last;
            figure.Last = at;
            moved.y = 0f;
            figure.Walked += moved.magnitude;
            figure.Turn = Mathf.LerpAngle(figure.Turn, Mathf.Atan2(enemy.FaceX, enemy.FaceZ) * Mathf.Rad2Deg, 1f - Mathf.Exp(-seconds * 12f));
            float blow = Mathf.Clamp01(enemy.Swing * 3f - 2f);
            Quaternion turn = Quaternion.Euler(0f, figure.Turn, 0f);
            figure.Root.transform.SetPositionAndRotation(at + turn * Vector3.forward * (blow * 0.18f) + Vector3.down * sunk, turn * Quaternion.Euler(blow * 14f + lean + (enemy.Diving ? 28f : 0f), 0f, 0f));

            float step = Mathf.Sin(figure.Walked * 9f / enemy.Body.Height) * 32f;
            foreach (var (part, rest, side, arm) in figure.Limbs)
            {
                if (enemy.Kind == EnemyKind.Flyer)
                {
                    // Wings beat about the length of the body; on a dive they are held up and back.
                    float beat = enemy.Diving ? 48f : 8f + 38f * Mathf.Sin(Time.time * (enemy.Chill > 0f ? 9f : 19f) + figure.Phase);
                    part.rotation = figure.Root.transform.rotation * Quaternion.Euler(0f, 0f, beat * side) * rest;
                    continue;
                }
                float angle = arm ? step * side * 0.6f - blow * 80f + (side > 0f ? armA : armB) : step * side - lean;
                part.rotation = figure.Root.transform.rotation * Quaternion.Euler(angle, 0f, 0f) * rest;
            }

            Cell middle = new Cell(Mathf.FloorToInt(at.x), Mathf.FloorToInt(enemy.MiddleY), Mathf.FloorToInt(at.z));
            if (figure.Spark) figure.Spark.SetActive(enemy.Fuse.HasValue);
            // A lit blaster blinks and swells, so nobody misses it.
            float blink = enemy.Fuse.HasValue ? 0.5f + 0.5f * Mathf.Sin(Time.time * 40f) : 0f;
            if (enemy.Kind == EnemyKind.Blaster) figure.Root.transform.localScale = Vector3.one * (enemy.Fuse.HasValue ? 1f + 0.16f * (1f - enemy.Fuse.Value / Siege.BlasterFuse) : 1f);
            float flash = blink * 0.8f + (enemy.Hurt > 0f ? (keeper ? 0.35f : 1f) : 0f);
            properties.SetVector(LocalId, new Vector4(run.Light.Sky(middle) / 15f, run.Light.Lamp(middle) / 15f + flash, 1.4f + flash, enemy.Chill > 0f ? 0.75f : 0f));
            foreach (Renderer part in figure.Parts) part.SetPropertyBlock(properties);
        }
    }
}
