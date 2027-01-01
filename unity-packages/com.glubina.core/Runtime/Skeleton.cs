using System;

namespace Glubina.Core
{
    /// <summary>One of the blows of a swordsman: seconds to draw back and to recover, and where it hits.</summary>
    public readonly struct Stroke
    {
        /// <summary>The blow falls when Wind is over; after Recover he can do something else.</summary>
        public readonly float Wind, Recover;
        /// <summary>Force goes by the harm of his kind. Cone is the cosine of how far aside the blade still hits, Step how far he comes with it.</summary>
        public readonly float Force, Reach, Cone, Step;

        Stroke(float wind, float recover, float force, float reach, float cone, float step)
        {
            Wind = wind;
            Recover = recover;
            Force = force;
            Reach = reach;
            Cone = cone;
            Step = step;
        }

        public float Whole => Wind + Recover;

        /// <summary>A quick slash, a slash back that may follow it, and a slow one from above with both hands.</summary>
        public const int Slash = 1, Backhand = 2, Heavy = 3;
        /// <summary>Seconds before the blow when his blade flashes, and when his aim is set.</summary>
        public const float Flash = 0.28f, Aimed = 0.14f;
        // The movements have as many frames, 24 in a second: see tools/BlenderScripts/skeleton_warrior.py.
        static readonly Stroke[] All =
        {
            default,
            new Stroke(14f / 24f, 16f / 24f, 1f, 2.3f, 0.35f, 1f),
            new Stroke(12f / 24f, 22f / 24f, 0.9f, 2.3f, 0.35f, 0.8f),
            new Stroke(26f / 24f, 28f / 24f, 1.7f, 2.4f, 0.75f, 1.2f)
        };

        public static Stroke Of(int stroke) => All[stroke];
    }

    // The skeleton warrior: comes near, circles, and strikes with a rhythm that can be read, and so be parried.
    public sealed partial class Siege
    {
        const float FenceNear = 2.3f, FenceFar = 3.3f, FenceNotice = 7f, StepTime = 0.3f, FollowsAfter = 0.25f, CircleSpeed = 0.4f;

        /// <summary>What a skeleton does while it sees the player. False when it has to look for a way like everyone.</summary>
        bool Fence(Enemy enemy, Body player, bool sees, float pace, float seconds)
        {
            Body body = enemy.Body;
            float x = player.X - body.X, z = player.Z - body.Z, away = Math.Max(0.01f, (float)Math.Sqrt(x * x + z * z));
            if (enemy.Stroke != 0)
            {
                Swings(enemy, player, x, z, away, pace, seconds);
                return true;
            }
            if (!sees || away > FenceNotice || Math.Abs(player.Y - body.Y) > 1.3f) return false;
            enemy.Idle = enemy.Stuck = 0f;
            Face(enemy, x, z);
            float goX = 0f, goZ = 0f, speed = enemy.Info.Speed * pace;
            bool ready = enemy.Rest <= 0f;
            if (ready && enemy.Next == 0) enemy.Next = Chosen(enemy);
            if (ready && away <= Stroke.Of(enemy.Next).Reach - 0.2f + Stroke.Of(enemy.Next).Step)
            {
                BeginStroke(enemy, enemy.Next);
                return true;
            }
            if (ready || away > FenceFar)
            {
                goX = x / away * speed;
                goZ = z / away * speed;
            }
            else
            {
                // Round the player, a little nearer or farther as it has to be.
                enemy.Aside -= seconds;
                if (enemy.Aside <= 0f || body.Bumped)
                {
                    enemy.Turns = body.Bumped ? -enemy.Turns : random.Next(2) * 2 - 1;
                    enemy.Aside = 0.9f + 1.4f * (float)random.NextDouble();
                }
                float near = away < FenceNear ? -0.5f : 0f;
                goX = (x / away * near - z / away * enemy.Turns * CircleSpeed) * speed;
                goZ = (z / away * near + x / away * enemy.Turns * CircleSpeed) * speed;
            }
            // Nobody who can fence walks off an edge.
            if (body.Grounded && (goX != 0f || goZ != 0f))
            {
                Cell to = CellAt(body.X + Math.Sign(goX) * 0.5f, body.Y + 0.1f, body.Z + Math.Sign(goZ) * 0.5f);
                if (!world.IsSolid(to) && !world.Bears(to) && !world.Bears(to.Down))
                {
                    // Whoever circles goes back the other way; whoever comes near waits at the edge.
                    if (!ready && away <= FenceFar) enemy.Turns = -enemy.Turns;
                    goX = goZ = 0f;
                }
            }
            body.Step(goX + enemy.PushX, goZ + enemy.PushZ, body.Bumped && body.Grounded && ready, seconds);
            return true;
        }

        /// <summary>Not the same blow for long, so that there is something to read.</summary>
        int Chosen(Enemy enemy)
        {
            int heavy = enemy.Last == Stroke.Heavy ? 15 : enemy.Alike > 1 ? 100 : 38;
            int next = random.Next(100) < heavy ? Stroke.Heavy : Stroke.Slash;
            enemy.Alike = next == enemy.Last ? enemy.Alike + 1 : 1;
            return enemy.Last = next;
        }

        void BeginStroke(Enemy enemy, int stroke)
        {
            enemy.Stroke = stroke;
            enemy.StrokeTime = 0f;
            enemy.Windup = Stroke.Of(stroke).Wind;
            enemy.Next = 0;
            enemy.Follows = stroke == Stroke.Slash && random.Next(100) < 55;
        }

        void Swings(Enemy enemy, Body player, float x, float z, float away, float pace, float seconds)
        {
            Stroke stroke = Stroke.Of(enemy.Stroke);
            Body body = enemy.Body;
            float before = enemy.StrokeTime, now = enemy.StrokeTime = before + seconds * pace, speed = 0f;
            enemy.Idle = enemy.Stuck = 0f;
            enemy.Windup = Math.Max(0f, stroke.Wind - now);
            if (now < stroke.Wind - Stroke.Aimed) Face(enemy, x, z);
            if (before < stroke.Wind - Stroke.Flash && now >= stroke.Wind - Stroke.Flash)
                Note(SiegeEvent.BladeFlashes, body.X + enemy.FaceX * 0.3f, body.Y + body.Height + 0.3f, body.Z + enemy.FaceZ * 0.3f);
            // He comes with the blow, but not through the player.
            if (now > stroke.Wind - StepTime && now < stroke.Wind && away > body.HalfWidth + player.HalfWidth + 0.7f) speed = stroke.Step / StepTime * pace;
            body.Step(enemy.FaceX * speed + enemy.PushX, enemy.FaceZ * speed + enemy.PushZ, false, seconds);
            if (before < stroke.Wind && now >= stroke.Wind)
            {
                Note(SiegeEvent.BladeFalls, body.X + enemy.FaceX, body.Y + 1.1f, body.Z + enemy.FaceZ);
                x = player.X - body.X;
                z = player.Z - body.Z;
                away = (float)Math.Sqrt(x * x + z * z);
                if (away < stroke.Reach && Math.Abs(player.Y - body.Y) < 1.8f && x * enemy.FaceX + z * enemy.FaceZ >= stroke.Cone * away
                    && Clear(enemy, player.X, player.Y + 1f, player.Z)) Smite(enemy, player, stroke.Force);
                // A parry has ended it all.
                if (enemy.Stroke == 0) return;
            }
            if (enemy.Follows && now >= stroke.Wind + FollowsAfter)
            {
                BeginStroke(enemy, Stroke.Backhand);
                return;
            }
            if (now < stroke.Whole) return;
            enemy.Stroke = 0;
            enemy.StrokeTime = 0f;
            enemy.Rest = 0.5f + 1.1f * (float)random.NextDouble();
        }
    }
}
