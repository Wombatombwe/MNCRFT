using System;

namespace Glubina.Core
{
    public enum KeeperAct { Rise, Walk, RaiseArms, LiftRock, Crouch, Charge, Stunned, Roar }

    /// <summary>
    /// The Keeper of the Heart. He wakes when the player comes near, fights in three stages and falls asleep,
    /// healed, when the player leaves. Every blow is shown before it lands. While he is awake the days stand still.
    /// </summary>
    public sealed partial class Siege
    {
        public const float WakeReach = 6.5f, LeaveReach = 24f;
        public const float KeeperSlamReach = 5f, KeeperSlamDamage = 30f;
        const float RockDamage = 12f, ChargeDamage = 28f, ChargeSpeed = 11f;
        const float StunnedWeakness = 1.6f;

        float actLeft, actLength, rockIn, guardsIn, outside, crushIn;
        float chargeX, chargeZ;
        bool chargeHit, running;
        int blows;

        /// <summary>The Keeper while he is awake, otherwise null.</summary>
        public Enemy Keeper { get; private set; }
        public KeeperAct Act { get; private set; }
        /// <summary>0..1, how far the current act has come.</summary>
        public float ActPart => actLength <= 0f ? 1f : Math.Max(0f, Math.Min(1f, 1f - actLeft / actLength));
        /// <summary>1 to 3, by the health he has left.</summary>
        public int Stage => Keeper == null || Keeper.Health > Keeper.Info.Health * 0.66f ? 1 : Keeper.Health > Keeper.Info.Health * 0.33f ? 2 : 3;

        void Begin(KeeperAct act, float seconds)
        {
            Act = act;
            actLeft = actLength = seconds;
        }

        float FromHeart(Body player)
        {
            float x = player.X - world.Heart.X - 0.5f, y = player.Y - world.Heart.Y, z = player.Z - world.Heart.Z - 0.5f;
            return (float)Math.Sqrt(x * x + y * y + z * z);
        }

        void WatchHeart(Body player)
        {
            if (run.HeartFree) return;
            float away = FromHeart(player);
            if (Keeper != null)
            {
                if (away > LeaveReach) Sleep();
                return;
            }
            if (away > WakeReach || player.Y < world.Heart.Y - 1f || player.Y > world.Heart.Y + 4f) return;
            // Behind the Heart, as seen by the player.
            float x = world.Heart.X + 0.5f - player.X, z = world.Heart.Z + 0.5f - player.Z;
            float length = Math.Max(0.1f, (float)Math.Sqrt(x * x + z * z));
            EnemyInfo info = EnemyInfo.Of(EnemyKind.Keeper);
            var feet = new Cell(world.Heart.X + (int)Math.Round(x / length * 5f), world.Heart.Y, world.Heart.Z + (int)Math.Round(z / length * 5f));
            var body = new Body(world, feet, info.HalfWidth, info.Height);
            Crush(body, 0f, 0f);
            Keeper = new Enemy(EnemyKind.Keeper, body) { Guard = true };
            Face(Keeper, -x, -z);
            enemies.Add(Keeper);
            blows = 0;
            rockIn = 5f;
            guardsIn = 3f;
            outside = 0f;
            stageSeen = 1;
            Begin(KeeperAct.Rise, 2.2f);
            Note(SiegeEvent.KeeperWakes, body.X, body.Y + 1f, body.Z);
        }

        int stageSeen;

        void Sleep()
        {
            enemies.RemoveAll(e => e.Guard && !e.Ambush && !e.Wild);
            shots.RemoveAll(s => s.Rock);
            Keeper = null;
            Note(SiegeEvent.KeeperSleeps, world.Heart);
        }

        void KeeperDies()
        {
            Note(SiegeEvent.KeeperDies, Keeper.Body.X, Keeper.MiddleY, Keeper.Body.Z);
            Keeper = null;
            foreach (Enemy enemy in enemies)
                if (enemy.Guard && !enemy.Ambush && !enemy.Wild) enemy.Health = 0f;
            shots.RemoveAll(s => s.Rock);
            run.FreeHeart();
        }

        void Fight(Enemy keeper, Body player, float seconds)
        {
            Body body = keeper.Body;
            keeper.Hurt = Math.Max(0f, keeper.Hurt - seconds);
            // Frost works on him, but not as well as on the others.
            float pace = keeper.Chill > 0f ? 0.55f : 1f;
            float x = player.X - body.X, z = player.Z - body.Z, away = Math.Max(0.01f, (float)Math.Sqrt(x * x + z * z));
            bool sees = Clear(keeper, player.X, player.Y + 1f, player.Z);
            actLeft -= seconds * pace;
            float goX = 0f, goZ = 0f;

            // Shooting him from a hole in the wall does not pay off: out there he heals.
            float fromHeartX = player.X - world.Heart.X - 0.5f, fromHeartZ = player.Z - world.Heart.Z - 0.5f;
            bool inside = fromHeartX * fromHeartX + fromHeartZ * fromHeartZ < (Generator.HallRadius + 0.5f) * (Generator.HallRadius + 0.5f)
                && player.Y < world.Heart.Y + Generator.HallHeight;
            outside = inside ? 0f : outside + seconds;
            if (outside > 4f) keeper.Health = Math.Min(keeper.Info.Health, keeper.Health + keeper.Info.Health * 0.03f * seconds);

            if (Stage > stageSeen && Act == KeeperAct.Walk)
            {
                stageSeen = Stage;
                Begin(KeeperAct.Roar, 1.4f);
                Note(SiegeEvent.KeeperRoars, body.X, body.Y + 3f, body.Z);
            }

            switch (Act)
            {
                case KeeperAct.Walk:
                    Face(keeper, x, z);
                    if (actLeft <= 0f)
                    {
                        Choose(player, away, sees);
                        break;
                    }
                    if (away < 2.2f) break;
                    goX = x / away * keeper.Info.Speed * pace;
                    goZ = z / away * keeper.Info.Speed * pace;
                    // Around the Heart rather than into it.
                    if (keeper.Stuck > 0.25f)
                    {
                        (goX, goZ) = (goZ, -goX);
                        crushIn -= seconds;
                        if (crushIn <= 0f)
                        {
                            crushIn = 0.8f;
                            Crush(body, x / away, z / away);
                        }
                        if (keeper.Stuck > 1.2f) keeper.Stuck = 0f;
                    }
                    break;
                case KeeperAct.RaiseArms:
                    if (actLeft > 0f) break;
                    if (away < KeeperSlamReach && player.Y < body.Y + 0.55f && player.Y > body.Y - 1.5f) Punish(player, KeeperSlamDamage);
                    Crush(body, x / away, z / away);
                    Note(SiegeEvent.KeeperSlams, body.X, body.Y, body.Z);
                    Rest();
                    break;
                case KeeperAct.LiftRock:
                    Face(keeper, x, z);
                    if (actLeft > 0f) break;
                    int rocks = Stage == 1 ? 1 : 3;
                    for (int i = 0; i < rocks; i++) Throw(keeper, player, (i - rocks / 2) * 0.2f);
                    Rest();
                    break;
                case KeeperAct.Crouch:
                    // He aims until shortly before he runs, so stepping aside late works.
                    if (ActPart < 0.75f) Face(keeper, x, z);
                    if (actLeft > 0f) break;
                    chargeX = keeper.FaceX;
                    chargeZ = keeper.FaceZ;
                    chargeHit = false;
                    running = false;
                    Begin(KeeperAct.Charge, 1.9f);
                    break;
                case KeeperAct.Charge:
                    float moved = Math.Abs(body.X - keeper.LastX) + Math.Abs(body.Z - keeper.LastZ);
                    if (running && moved < ChargeSpeed * seconds * 0.3f)
                    {
                        Note(SiegeEvent.KeeperSlams, body.X + chargeX, body.Y, body.Z + chargeZ);
                        Begin(KeeperAct.Stunned, 2.6f);
                        break;
                    }
                    if (actLeft <= 0f)
                    {
                        Rest();
                        break;
                    }
                    running = true;
                    Crush(body, chargeX, chargeZ);
                    goX = chargeX * ChargeSpeed * pace;
                    goZ = chargeZ * ChargeSpeed * pace;
                    float reach = body.HalfWidth + player.HalfWidth + 0.25f;
                    if (!chargeHit && Math.Abs(x) < reach && Math.Abs(z) < reach && player.Y < body.Y + body.Height && player.Y + player.Height > body.Y)
                    {
                        chargeHit = true;
                        Punish(player, ChargeDamage);
                    }
                    break;
                default:
                    if (actLeft <= 0f) Begin(KeeperAct.Walk, 0.5f);
                    break;
            }

            float fromX = body.X, fromZ = body.Z;
            body.Step(goX, goZ, false, seconds);
            keeper.LastX = fromX;
            keeper.LastZ = fromZ;
            if (Act == KeeperAct.Walk)
            {
                float step = Math.Abs(body.X - fromX) + Math.Abs(body.Z - fromZ);
                bool wants = goX != 0f || goZ != 0f;
                keeper.Stuck = wants && (keeper.Stuck > 0.25f || step < keeper.Info.Speed * seconds * 0.4f) ? keeper.Stuck + seconds : 0f;
            }

            if (Stage < 3 || Act == KeeperAct.Rise) return;
            rockIn -= seconds;
            if (rockIn <= 0f && inside)
            {
                rockIn = 5f;
                for (int i = 0; i < 4; i++) DropRock(player, i);
            }
            guardsIn -= seconds;
            if (guardsIn <= 0f)
            {
                guardsIn = 13f;
                for (int i = 0; i < 2; i++) CallGuard();
            }
        }

        void Rest() => Begin(KeeperAct.Walk, Stage == 1 ? 1.5f : Stage == 2 ? 1.2f : 0.95f);

        void Choose(Body player, float away, bool sees)
        {
            blows++;
            if (Stage > 1 && blows % 3 == 0 && sees && Math.Abs(player.Y - Keeper.Body.Y) < 2f) Begin(KeeperAct.Crouch, 1f);
            else if (away < KeeperSlamReach - 1f && blows % 3 != 0) Begin(KeeperAct.RaiseArms, 0.95f);
            else if (sees && away > 3f) Begin(KeeperAct.LiftRock, 0.8f);
            else if (away < KeeperSlamReach) Begin(KeeperAct.RaiseArms, 0.95f);
            else
            {
                Begin(KeeperAct.Walk, 0.8f);
                return;
            }
            Note(SiegeEvent.KeeperWarns, Keeper.Body.X, Keeper.MiddleY, Keeper.Body.Z);
        }

        void Punish(Body player, float damage)
        {
            float part = Meet(damage, Keeper.Body.X, Keeper.Body.Z, player, Keeper);
            if (part <= 0f) return;
            run.Damage(damage * part * run.Exposed);
            Note(SiegeEvent.EnemyStrikes, player.X, player.Y + 1f, player.Z);
        }

        void Throw(Enemy keeper, Body player, float turn)
        {
            float x = keeper.Body.X + keeper.FaceX * 1.1f, y = keeper.Body.Y + 3f, z = keeper.Body.Z + keeper.FaceZ * 1.1f;
            float dx = player.X - x, dz = player.Z - z, cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
            (dx, dz) = (dx * cos - dz * sin, dx * sin + dz * cos);
            float flight = Math.Max(0.35f, (float)Math.Sqrt(dx * dx + dz * dz) / 12f);
            shots.Add(new Shot
            {
                X = x, Y = y, Z = z, SpeedX = dx / flight, SpeedZ = dz / flight, SpeedY = (player.Y + 1f - y) / flight + 0.5f * ShotGravity * flight,
                Damage = RockDamage, Left = 4f, Rock = true
            });
        }

        // The first falls right on the player, the others around.
        void DropRock(Body player, int i)
        {
            double angle = random.NextDouble() * Math.PI * 2, away = i == 0 ? 0 : 1.5 + random.NextDouble() * 3.5;
            float x = player.X + (float)(Math.Cos(angle) * away), z = player.Z + (float)(Math.Sin(angle) * away);
            var top = new Cell((int)Math.Floor(x), world.Heart.Y, (int)Math.Floor(z));
            if (world.IsSolid(top)) return;
            while (top.Y < world.Heart.Y + Generator.HallHeight && !world.IsSolid(top.Up)) top = top.Up;
            shots.Add(new Shot { X = x, Y = top.Y + 0.7f, Z = z, Damage = RockDamage, Left = 4f, Rock = true, Falls = true });
        }

        void CallGuard()
        {
            int guards = 0;
            foreach (Enemy enemy in enemies)
                if (enemy.Guard) guards++;
            if (guards > 4) return;
            double angle = random.NextDouble() * Math.PI * 2;
            Cell c = world.Heart + new Cell((int)(Math.Cos(angle) * (Generator.HallRadius - 2)), 0, (int)(Math.Sin(angle) * (Generator.HallRadius - 2)));
            if (world.IsSolid(c) || world.IsSolid(c.Up)) return;
            EnemyInfo info = EnemyInfo.Of(EnemyKind.Crawler);
            // Called while the list of enemies is being walked through.
            called.Add(new Enemy(EnemyKind.Crawler, new Body(world, c, info.HalfWidth, info.Height)) { Guard = true });
        }

        readonly System.Collections.Generic.List<Enemy> called = new System.Collections.Generic.List<Enemy>();

        /// <summary>Clears whatever the player has built in his way. The hall itself holds.</summary>
        void Crush(Body body, float alongX, float alongZ)
        {
            float x = body.X + alongX * 0.6f, z = body.Z + alongZ * 0.6f, half = body.HalfWidth + 0.1f;
            bool any = false;
            for (int cy = (int)Math.Floor(body.Y + 0.01f); cy <= (int)Math.Floor(body.Y + body.Height); cy++)
            for (int cz = (int)Math.Floor(z - half); cz <= (int)Math.Floor(z + half); cz++)
            for (int cx = (int)Math.Floor(x - half); cx <= (int)Math.Floor(x + half); cx++)
            {
                var c = new Cell(cx, cy, cz);
                Block block = world.Get(c);
                if (block == Block.Air || block == Block.Vault || block == Block.Heart || block == Block.Bedrock || !world.Contains(c)) continue;
                world.Set(c, Block.Air);
                any = true;
            }
            if (any) Note(SiegeEvent.WallBreaks, x, body.Y + 1.5f, z);
        }
    }
}
