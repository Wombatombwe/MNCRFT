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
            public float Walked, Turn;
            public bool Alive;
        }

        readonly Dictionary<Enemy, Figure> figures = new Dictionary<Enemy, Figure>();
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

        public void Draw(float seconds)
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
            var root = new GameObject(enemy.Kind.ToString());
            root.transform.SetParent(transform, false);
            Instantiate(Art.Load<GameObject>("Models/" + enemy.Kind), root.transform);
            var figure = new Figure { Root = root, Parts = root.GetComponentsInChildren<Renderer>(), Last = Place(enemy) };
            foreach (Renderer part in figure.Parts)
            {
                part.sharedMaterial = view.ColourMaterial;
                part.shadowCastingMode = ShadowCastingMode.Off;
                bool leg = part.name.Contains("_Leg"), arm = part.name.Contains("_Arm");
                if (leg || arm) figure.Limbs.Add((part.transform, part.transform.rotation, part.name.Contains("LegA") || part.name.Contains("ArmA") ? 1f : -1f, arm));
            }
            figure.Turn = Mathf.Atan2(enemy.FaceX, enemy.FaceZ) * Mathf.Rad2Deg;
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
            figure.Root.transform.SetPositionAndRotation(at + turn * Vector3.forward * (blow * 0.18f) + Vector3.down * sunk, turn * Quaternion.Euler(blow * 14f + lean, 0f, 0f));

            float step = Mathf.Sin(figure.Walked * 9f / enemy.Body.Height) * 32f;
            foreach (var (part, rest, side, arm) in figure.Limbs)
            {
                float angle = arm ? step * side * 0.6f - blow * 80f + (side > 0f ? armA : armB) : step * side - lean;
                part.rotation = figure.Root.transform.rotation * Quaternion.Euler(angle, 0f, 0f) * rest;
            }

            Cell middle = new Cell(Mathf.FloorToInt(at.x), Mathf.FloorToInt(enemy.MiddleY), Mathf.FloorToInt(at.z));
            float flash = enemy.Hurt > 0f ? (keeper ? 0.35f : 1f) : 0f;
            properties.SetVector(LocalId, new Vector4(run.Light.Sky(middle) / 15f, run.Light.Lamp(middle) / 15f + flash, 1.4f + flash, enemy.Chill > 0f ? 0.75f : 0f));
            foreach (Renderer part in figure.Parts) part.SetPropertyBlock(properties);
        }
    }
}
