using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>How the enemies of the lands move: each in a way of its own. What is not said here they do like everyone else.</summary>
    public sealed partial class SiegeView
    {
        /// <summary>Legs to both sides, six of them.</summary>
        static bool Crawls(EnemyKind kind) => kind == EnemyKind.Crawler || kind == EnemyKind.Scorpion || kind == EnemyKind.Shellback;
        static bool FourLegs(EnemyKind kind) => kind == EnemyKind.Boar || kind == EnemyKind.Wolf;
        static bool TwoFists(EnemyKind kind) => kind == EnemyKind.Brute || kind == EnemyKind.Golem || kind == EnemyKind.Stump;
        static bool Hovers(EnemyKind kind) => kind == EnemyKind.Shade || kind == EnemyKind.Frostling;

        /// <summary>How deep someone who lies in wait sits in the ground. Rises in a moment when it wakes.</summary>
        static float Buried(Enemy enemy, Figure figure, float seconds)
        {
            figure.Toil = Mathf.MoveTowards(figure.Toil, enemy.Asleep ? 0f : 1f, seconds * (enemy.Asleep ? 1.2f : 5f));
            float hidden = 1f - Mathf.SmoothStep(0f, 1f, figure.Toil);
            return enemy.Kind == EnemyKind.Scorpion ? 0.46f * hidden : enemy.Kind == EnemyKind.Stump ? 0.3f * hidden : 0f;
        }

        /// <summary>Turns a joint of a native. False when it moves like that of any other enemy.</summary>
        bool Bend(Enemy enemy, Figure figure, Joint joint, Vector3 at, Quaternion turn, in Motion m)
        {
            EnemyKind kind = enemy.Kind;
            float side = joint.Side, outer = Mathf.Sign(joint.Place.x), t = m.T, awake = figure.Toil;
            switch (joint.Role)
            {
                case Role.Body:
                {
                    float bob = 0f, nod = 0f, aside = 0f, tilt = 0f;
                    if (FourLegs(kind))
                    {
                        bool daze = enemy.Daze > 0f;
                        nod = m.Step * 4f * m.Pace + m.Blow * 12f - m.Wind * 11f - m.Hurt * 10f + (enemy.Paw > 0f ? 7f : 0f);
                        // It crouches before it leaps.
                        bob = Mathf.Abs(m.Lift) * 0.05f * m.Pace - 0.09f * m.Wind - (enemy.Paw > 0f ? 0.05f : 0f);
                        tilt = daze ? 7f * Mathf.Sin(t * 5f) : 0f;
                    }
                    else if (kind == EnemyKind.Hornet)
                    {
                        bob = 0.06f * Mathf.Sin(t * 4f);
                        nod = (enemy.Diving ? -24f : 8f * m.Pace) - m.Hurt * 20f;
                        tilt = m.Bank;
                    }
                    else if (kind == EnemyKind.Snapper)
                    {
                        nod = Mathf.Lerp(0f, 5f * Mathf.Sin(t * 1.3f) - m.Wind * 26f + m.Blow * 46f - m.Hurt * 14f, awake);
                        tilt = 5f * Mathf.Sin(t * 0.9f) * awake;
                    }
                    else if (kind == EnemyKind.Emberling)
                    {
                        bob = Mathf.Abs(m.Step) * 0.22f * m.Pace;
                        nod = 9f * m.Lift * m.Pace + m.Blow * 24f - m.Wind * 12f - m.Hurt * 16f;
                    }
                    else if (kind == EnemyKind.Sporeling)
                    {
                        tilt = m.Step * 9f * m.Pace + 2f * Mathf.Sin(t * 1.2f);
                        nod = m.Blow * 12f - m.Wind * 14f - m.Hurt * 14f;
                        bob = Mathf.Abs(m.Lift) * 0.04f * m.Pace;
                    }
                    else return false;
                    joint.Part.position = at + turn * (joint.Place + Vector3.up * (bob + m.Breath * 0.005f));
                    Bend(figure, joint, nod, aside, tilt);
                    return true;
                }
                case Role.Head:
                    if (kind == EnemyKind.Boar)
                    {
                        // The snout goes down to dig, and down with the tusks before a run.
                        float down = enemy.Paw > 0f || enemy.Charge > 0f ? 26f : enemy.Asleep && m.Pace < 0.1f ? 30f + 5f * Mathf.Sin(t * 5f) : 0f;
                        figure.Stride = Mathf.Lerp(figure.Stride, down, 1f - Mathf.Exp(-m.Seconds * 9f));
                        Bend(figure, joint, figure.Stride + (figure.Stride > 8f ? 0f : figure.LookY) - m.Blow * 34f + m.Wind * 14f + m.Hurt * 14f, figure.Stride > 8f ? 0f : figure.LookX, enemy.Daze > 0f ? 16f * Mathf.Sin(t * 6f) : 0f);
                        return true;
                    }
                    if (kind != EnemyKind.Snapper) return false;
                    Bend(figure, joint, Mathf.Lerp(16f, figure.LookY * 0.5f - m.Wind * 34f + m.Blow * 6f + 2f * m.Breath, awake), figure.LookX * awake, 3f * Mathf.Sin(t * 1.1f));
                    return true;
                case Role.Jaw:
                    if (kind == EnemyKind.Snapper) Bend(figure, joint, Mathf.Lerp(16f, 14f + 5f * m.Breath + m.Wind * 42f - m.Blow * 14f, awake));
                    else if (kind == EnemyKind.Bogling && enemy.Tongue > 0f) Bend(figure, joint, 34f);
                    else return false;
                    return true;
                case Role.Lid:
                    joint.Part.gameObject.SetActive(awake < 0.5f || Mathf.Repeat(t, 4.3f) < 0.12f);
                    return true;
                case Role.Tail:
                    if (kind == EnemyKind.Scorpion) Bend(figure, joint, 4f * m.Breath - m.Wind * 26f + m.Blow * 52f, 5f * Mathf.Sin(t * 1.6f));
                    else if (kind == EnemyKind.Hornet) Bend(figure, joint, enemy.Diving ? 62f : 12f + 5f * Mathf.Sin(t * 3f) + m.Blow * 40f);
                    else if (kind == EnemyKind.Wolf) Bend(figure, joint, m.Pace > 0.4f ? -26f : 8f + 4f * m.Breath, 14f * Mathf.Sin(t * (enemy.Asleep ? 2f : 5f)));
                    else if (kind == EnemyKind.Boar) Bend(figure, joint, enemy.Charge > 0f ? -70f : 0f, 26f * Mathf.Sin(t * 6f));
                    else if (kind == EnemyKind.Frostling) Bend(figure, joint, 16f * m.Pace + 4f * Mathf.Sin(t * 2f + joint.Number * 1.3f), 0f, 4f * Mathf.Sin(t * 1.7f + joint.Number * 2.2f));
                    else if (kind == EnemyKind.Emberling)
                    {
                        // Flames are never still.
                        Bend(figure, joint, 8f * Mathf.Sin(t * 7f + joint.Number * 2f) - 16f * m.Pace, 0f, 9f * Mathf.Sin(t * 9f + joint.Number * 1.7f));
                        joint.Part.localScale = joint.Size * (1f + 0.16f * Mathf.Sin(t * 13f + joint.Number * 2.4f) + 0.3f * m.Wind);
                    }
                    else if (kind == EnemyKind.Snapper) Leaf(figure, joint, 2f * Mathf.Sin(t + joint.Number * 2f), 0f);
                    else return false;
                    return true;
                case Role.Leg:
                    if (!FourLegs(kind)) return false;
                    Bend(figure, joint, m.Step * side * (kind == EnemyKind.Wolf ? 40f : 34f) * m.Pace + (kind == EnemyKind.Wolf ? 14f * m.Wind : 0f));
                    return true;
                case Role.Arm:
                    if (FourLegs(kind))
                    {
                        // A boar scrapes with one foot before it runs.
                        float paw = enemy.Paw > 0f && side > 0f ? -24f + 34f * Mathf.Sin(t * 17f) : 0f;
                        Bend(figure, joint, m.Step * side * (kind == EnemyKind.Wolf ? 40f : 34f) * m.Pace + paw - m.Blow * (kind == EnemyKind.Wolf ? 50f : 10f));
                    }
                    else if (kind == EnemyKind.Hornet) Bend(figure, joint, enemy.Diving ? -16f : 0f, 0f, (10f + 30f * Mathf.Sin(t * 41f)) * side);
                    else if (kind == EnemyKind.Snapper) Leaf(figure, joint, 0f, 3f * Mathf.Sin(t * 1.1f + side) * outer);
                    else if (kind == EnemyKind.Scorpion) Bend(figure, joint, -6f - 10f * awake - m.Wind * 16f, (10f * awake + 5f * Mathf.Sin(t * 1.7f + side) - m.Blow * 24f) * outer);
                    else if (kind == EnemyKind.Shellback) Bend(figure, joint, -8f + 3f * m.Breath - m.Wind * 40f + m.Blow * 24f, (4f * Mathf.Sin(t * 1.3f + side) - m.Blow * 12f) * outer);
                    else if (kind == EnemyKind.Frostling) Bend(figure, joint, -26f * m.Pace - 16f + 6f * Mathf.Sin(t * 1.7f + side) - m.Wind * 100f - m.Blow * 60f);
                    else if (kind == EnemyKind.Stump && awake < 1f) Bend(figure, joint, 0f, 0f, -4f * outer);
                    else if (kind == EnemyKind.Sporeling || kind == EnemyKind.Emberling) Bend(figure, joint, m.Step * side * 26f * m.Pace - m.Wind * 70f - m.Blow * 60f, 0f, (12f + 5f * Mathf.Sin(t * 2.2f + side)) * outer);
                    else return false;
                    return true;
                case Role.Fore:
                    if (kind != EnemyKind.Scorpion) return false;
                    Bend(figure, joint, 0f, (-14f * awake + 6f * Mathf.Sin(t * 2.3f + side)) * outer);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Leaves on the ground do not follow the stalk.</summary>
        static void Leaf(Figure figure, Joint joint, float nod, float lean)
        {
            joint.Turn = figure.Root.transform.rotation * Quaternion.Euler(nod, 0f, lean);
            joint.Part.SetPositionAndRotation(figure.Root.transform.position + figure.Root.transform.rotation * joint.Place, joint.Turn * joint.Rest);
        }

        /// <summary>What a figure is doing just now, for its joints.</summary>
        readonly struct Motion
        {
            public readonly float T, Pace, Step, Lift, Wind, Blow, Hurt, Breath, Bank, Seconds;

            public Motion(float t, float pace, float step, float lift, float wind, float blow, float hurt, float breath, float bank, float seconds)
            {
                T = t;
                Pace = pace;
                Step = step;
                Lift = lift;
                Wind = wind;
                Blow = blow;
                Hurt = hurt;
                Breath = breath;
                Bank = bank;
                Seconds = seconds;
            }
        }

        /// <summary>A tongue that has caught the player, spores in the air and whoever stands in them.</summary>
        void DrawTricks(Body player, float seconds)
        {
            foreach (Enemy enemy in siege.Enemies)
            {
                if (enemy.Tongue <= 0f || !figures.TryGetValue(enemy, out Figure figure) || !figure.Warrior && figure.Skull == null) continue;
                Vector3 from = figure.Warrior ? figure.Warrior.Mouth : figure.Root.transform.TransformPoint(new Vector3(0f, 0.78f, 0.3f)), to = new Vector3(player.X, player.Y + 0.85f, player.Z);
                view.DrawTongue(from, to, Mathf.Clamp01((Siege.TongueTime - enemy.Tongue) * 9f));
            }
            foreach (Cloud cloud in siege.Clouds) view.Spores(new Vector3(cloud.X, cloud.Y, cloud.Z), Mathf.Clamp01(cloud.Left), seconds);
            if (siege.Aflame > 0f) view.Smoulder(new Vector3(player.X, player.Y + 0.6f, player.Z), seconds);
        }
    }
}
