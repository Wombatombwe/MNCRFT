using System;
using System.Linq;

namespace Glubina.Core.Tests
{
    /// <summary>A plain defender of the camp.</summary>
    static class Defence
    {
        const float Tick = 0.05f;

        /// <summary>A legacy with the given things bought to the full.</summary>
        public static Legacy Rich(params Unlock[] wanted)
        {
            var legacy = new Legacy();
            legacy.Finish(100000, false);
            foreach (Unlock unlock in wanted)
                while (legacy.Buy(unlock)) { }
            return legacy;
        }

        // Stands by the fire, turns to the nearest attacker and swings: a plain way to play.
        public static void Fight(Run run, Siege siege, Body body, float limit)
        {
            for (float t = 0f; t < limit && siege.Attacked && run.State == RunState.Playing; t += Tick)
            {
                Enemy near = siege.Enemies.OrderBy(e => Math.Abs(e.Body.X - body.X) + Math.Abs(e.Body.Z - body.Z)).FirstOrDefault();
                float goX = 0f, goZ = 0f;
                if (near != null)
                {
                    float x = near.Body.X - body.X, y = near.MiddleY - body.Y - Body.EyeHeight, z = near.Body.Z - body.Z;
                    float flat = (float)Math.Sqrt(x * x + z * z), length = (float)Math.Sqrt(flat * flat + y * y);
                    bool shoots = run.Hero != Hero.Warrior;
                    if (shoots)
                    {
                        // Aim a little above, for the fall of the arrow, and a little ahead.
                        bool falls = run.Hero != Hero.Mage;
                        float flight = length / (run.Hero == Hero.Sapper ? Siege.BombSpeed : run.Hero == Hero.Mage ? Siege.BoltSpeed : run.Second ? Siege.BoltArrowSpeed : Siege.ArrowSpeed);
                        float ax = x + near.FaceX * near.Info.Speed * flight * 0.8f, az = z + near.FaceZ * near.Info.Speed * flight * 0.8f;
                        float ay = y + (falls ? 4.5f * flight * flight : 0f), al = (float)Math.Sqrt(ax * ax + ay * ay + az * az);
                        if (flat < 24f)
                        {
                            siege.Strike(body.X, body.Y + Body.EyeHeight, body.Z, ax / al, ay / al, az / al);
                            if (falls || flat < 5f) siege.Special(body, ax / al, ay / al, az / al);
                        }
                    }
                    else
                    {
                        siege.Strike(body.X, body.Y + Body.EyeHeight, body.Z, x / length, y / length, z / length);
                    }
                    if (!shoots && flat < 3f) siege.Special(body, 0f, 0f, 1f);
                    if (flat >= 16f || shoots)
                    {
                        // Too far to chase: go back and guard the fire.
                        x = run.World.Hearth.X + 0.5f - body.X;
                        z = run.World.Hearth.Z + 0.5f - body.Z;
                        flat = (float)Math.Sqrt(x * x + z * z);
                    }
                    if (flat > 2.4f)
                    {
                        goX = x / flat * 4.3f;
                        goZ = z / flat * 4.3f;
                    }
                }
                float before = body.X + body.Z;
                body.Step(goX, goZ, body.Grounded && goX != 0f && Math.Abs(body.X + body.Z - before) < 0.01f, Tick);
                siege.Tick(Tick, body);
            }
        }
    }
}
