using System;

namespace Glubina.Core.Tests
{
    /// <summary>A plain fighter against the Keeper: keeps its distance or closes in, and dodges some of the blows.</summary>
    static class Duel
    {
        public const float Tick = 0.05f;

        /// <param name="care">0..1, how often a warned blow is dodged.</param>
        public static float Play(Run run, Siege siege, Body body, int seed, float care, float limit = 240f)
        {
            var random = new Random(seed);
            bool dodges = true;
            KeeperAct last = KeeperAct.Rise;
            float time = 0f, side = 1f;
            for (; time < limit && run.State == RunState.Playing && !run.HeartFree; time += Tick)
            {
                Enemy keeper = siege.Keeper;
                float goX = 0f, goZ = 0f;
                bool jump = false;
                if (keeper != null)
                {
                    if (siege.Act != last)
                    {
                        last = siege.Act;
                        dodges = random.NextDouble() < care;
                        if (random.Next(4) == 0) side = -side;
                    }
                    // Small attackers first when they are close.
                    Enemy aim = keeper;
                    foreach (Enemy e in siege.Enemies)
                        if (e != keeper && Math.Abs(e.Body.X - body.X) + Math.Abs(e.Body.Z - body.Z) < 3.5f) aim = e;
                    float x = aim.Body.X - body.X, y = aim.MiddleY - body.Y - Body.EyeHeight, z = aim.Body.Z - body.Z;
                    x += ((float)random.NextDouble() - 0.5f) * 0.8f;
                    z += ((float)random.NextDouble() - 0.5f) * 0.8f;
                    float flight = run.Hero == Hero.Sapper ? (float)Math.Sqrt(x * x + z * z) / Siege.BombSpeed : 0f;
                    y += 4.5f * flight * flight;
                    float length = (float)Math.Sqrt(x * x + y * y + z * z);
                    siege.Strike(body.X, body.Y + Body.EyeHeight, body.Z, x / length, y / length, z / length);
                    if (run.Hero == Hero.Archer || run.Hero == Hero.Sapper || length < (run.Hero == Hero.Mage ? Siege.FrostReach : 4.5f)) siege.Special(body, x / length, y / length, z / length);

                    float kx = keeper.Body.X - body.X, kz = keeper.Body.Z - body.Z, away = Math.Max(0.1f, (float)Math.Sqrt(kx * kx + kz * kz));
                    float wanted = run.Hero == Hero.Warrior ? 2.6f : run.Hero == Hero.Mage ? 6f : 7f, toward = away > wanted + 0.5f ? 1f : away < wanted - 0.5f ? -1f : 0f;
                    goX = kx / away * toward + kz / away * side * 0.8f;
                    goZ = kz / away * toward - kx / away * side * 0.8f;
                    if (dodges && siege.Act == KeeperAct.RaiseArms && siege.ActPart > 0.8f) jump = true;
                    if (dodges && (siege.Act == KeeperAct.Charge || (siege.Act == KeeperAct.Crouch && siege.ActPart > 0.7f)))
                    {
                        goX = kz / away * side * 1.4f;
                        goZ = -kx / away * side * 1.4f;
                    }
                }
                body.Step(goX * 4.3f, goZ * 4.3f, jump, Tick);
                if (body.LandingDamage > 0f) run.Damage(body.LandingDamage);
                run.Tick(Tick, body.Feet);
                siege.Tick(Tick, body);
            }
            return time;
        }
    }
}
