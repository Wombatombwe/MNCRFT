using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    public enum EnemyKind : byte { Crawler, Spitter, Brute }
    public enum SiegeEvent { Begins, Ends, EnemyHurt, EnemyDies, EnemyStrikes, Spit, HearthHurt, WallHit, WallBreaks, Recalled }

    public readonly struct EnemyInfo
    {
        public readonly float Health, Damage, Speed, Reach, Every, Breaking, HalfWidth, Height;

        public EnemyInfo(float health, float damage, float speed, float reach, float every, float breaking, float halfWidth, float height)
        {
            Health = health;
            Damage = damage;
            Speed = speed;
            Reach = reach;
            Every = every;
            Breaking = breaking;
            HalfWidth = halfWidth;
            Height = height;
        }

        static readonly EnemyInfo[] All =
        {
            new EnemyInfo(22f, 6f, 3.3f, 1.5f, 0.9f, 1f, 0.3f, 0.9f),    // Crawler
            new EnemyInfo(30f, 8f, 2.4f, 11f, 2.4f, 0.8f, 0.3f, 1.5f),   // Spitter
            new EnemyInfo(95f, 18f, 1.8f, 1.9f, 1.6f, 4f, 0.42f, 1.9f)   // Brute
        };

        public static EnemyInfo Of(EnemyKind kind) => All[(int)kind];
    }

    public sealed class Enemy
    {
        public readonly EnemyKind Kind;
        public readonly Body Body;
        public float Health { get; internal set; }
        /// <summary>Direction it looks, unit length on the ground.</summary>
        public float FaceX { get; internal set; }
        public float FaceZ { get; internal set; } = 1f;
        /// <summary>Counts down after being hit; useful for a flash.</summary>
        public float Hurt { get; internal set; }
        internal float Rest, PushX, PushZ, Stuck, LastX, LastZ, Idle;
        internal int Nearest = int.MaxValue;
        /// <summary>The step being made. It is kept until there is ground right below.</summary>
        internal Cell? Goal;

        /// <summary>1 right after a blow, falling to 0 when ready for the next.</summary>
        public float Swing => Math.Max(0f, Math.Min(1f, Rest / Info.Every));
        public EnemyInfo Info => EnemyInfo.Of(Kind);
        public float MiddleY => Body.Y + Body.Height * 0.55f;

        internal Enemy(EnemyKind kind, Body body)
        {
            Kind = kind;
            Body = body;
            Health = Info.Health;
        }
    }

    public sealed class Shot
    {
        public float X, Y, Z, SpeedX, SpeedY, SpeedZ, Damage, Left;
    }

    /// <summary>The camp's side of the run: days, waves, attackers, the Hearth and the player's blows.</summary>
    public sealed class Siege
    {
        public const float DayLength = 240f;
        public const int DaysPerWave = 4;
        public const float MaxHearth = 400f;
        public const float SwordReach = 3.1f, SwordEvery = 0.45f;
        public const float SlamReach = 4.5f, SlamEvery = 9f, SlamDamage = 14f;
        public const float RecallTime = 3f;
        const float SpawnAway = 38f, WarmReach = 4f, Notice = 8f, ShotGravity = 9f, Patience = 15f;

        readonly Run run;
        readonly World world;
        readonly Paths paths;
        readonly List<Enemy> enemies = new List<Enemy>();
        readonly List<Shot> shots = new List<Shot>();
        readonly List<EnemyKind> coming = new List<EnemyKind>();
        readonly Dictionary<Cell, float> wallDamage = new Dictionary<Cell, float>();
        readonly List<(SiegeEvent what, float x, float y, float z)> events = new List<(SiegeEvent, float, float, float)>();
        Random random;
        float nextSpawn, swordRest, slamRest, recall, hurtBefore;
        Cell? marker;

        public float Clock { get; private set; }
        public bool Attacked { get; private set; }
        /// <summary>Waves beaten so far.</summary>
        public int Beaten { get; private set; }
        public float Hearth { get; private set; } = MaxHearth;
        public IReadOnlyList<Enemy> Enemies => enemies;
        public IReadOnlyList<Shot> Shots => shots;
        public int Left => enemies.Count + coming.Count;
        public int Day => 1 + (int)(Clock / DayLength);
        public float UntilSiege => (Beaten * DaysPerWave + DaysPerWave - 1) * DayLength - Clock;
        /// <summary>What happened during the last tick or blow, with the place. Cleared by the next tick.</summary>
        public IReadOnlyList<(SiegeEvent what, float x, float y, float z)> Events => events;
        public float SlamRest => slamRest;
        /// <summary>0..1 while the horn is being blown.</summary>
        public float Recalling => recall / RecallTime;
        public bool CanReturn => marker.HasValue && !Attacked;

        /// <summary>1 at noon, low at night and during a siege.</summary>
        public float Sun
        {
            get
            {
                if (Attacked) return 0.16f;
                float hour = Clock / DayLength % 1f;
                float dusk = Math.Max(0f, Math.Min(1f, (hour - 0.72f) / 0.13f));
                float dawn = Math.Max(0f, Math.Min(1f, (1f - hour) / 0.06f));
                return 1f - 0.84f * Math.Min(dusk, UntilSiege < DayLength ? 1f : dawn);
            }
        }

        public Siege(Run run)
        {
            this.run = run;
            world = run.World;
            paths = new Paths(world);
            random = new Random(world.Heart.GetHashCode());
        }

        public static float SwordDamage(int tier) => tier == 0 ? 10f : tier == 1 ? 17f : 27f;

        /// <summary>Who comes in a wave, counted from 1.</summary>
        public static List<EnemyKind> Wave(int number)
        {
            var wave = new List<EnemyKind>();
            for (int i = 0; i < 4 + number * 3; i++) wave.Add(EnemyKind.Crawler);
            for (int i = 0; i < (number - 1) * 2; i++) wave.Add(EnemyKind.Spitter);
            for (int i = 0; i < number / 2 + (number > 2 ? 1 : 0); i++) wave.Add(EnemyKind.Brute);
            return wave;
        }

        /// <summary>Starts the next siege now. Also what the clock does by itself.</summary>
        public void Begin()
        {
            if (Attacked) return;
            Clock = (Beaten * DaysPerWave + DaysPerWave - 1) * DayLength;
            Attacked = true;
            recall = 0f;
            coming.AddRange(Wave(Beaten + 1));
            for (int i = coming.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (coming[i], coming[j]) = (coming[j], coming[i]);
            }
            nextSpawn = 6f;
            Note(SiegeEvent.Begins, world.Hearth);
        }

        void Finish()
        {
            Attacked = false;
            Beaten++;
            Clock = Beaten * DaysPerWave * DayLength;
            Hearth = Math.Min(MaxHearth, Hearth + MaxHearth * 0.4f);
            wallDamage.Clear();
            shots.Clear();
            Note(SiegeEvent.Ends, world.Hearth);
        }

        void Note(SiegeEvent what, Cell c) => Note(what, c.X + 0.5f, c.Y + 0.5f, c.Z + 0.5f);
        void Note(SiegeEvent what, float x, float y, float z) => events.Add((what, x, y, z));

        public void Tick(float seconds, Body player)
        {
            events.Clear();
            if (run.State != RunState.Playing) return;
            swordRest = Math.Max(0f, swordRest - seconds);
            slamRest = Math.Max(0f, slamRest - seconds);

            if (!Attacked)
            {
                Clock += seconds;
                if (UntilSiege <= 0f) Begin();
                else if (UntilSiege < 30f) paths.Work(1500);
                if (Near(player, WarmReach)) run.Rest(4f * seconds, 25f * seconds);
                return;
            }

            paths.Work(1200);
            nextSpawn -= seconds;
            if (coming.Count > 0 && nextSpawn <= 0f) Spawn();
            foreach (Enemy enemy in enemies) Act(enemy, player, seconds);
            Separate();
            Fly(player, seconds);
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                if (enemies[i].Health > 0f) continue;
                Enemy dead = enemies[i];
                Note(SiegeEvent.EnemyDies, dead.Body.X, dead.MiddleY, dead.Body.Z);
                enemies.RemoveAt(i);
            }
            if (Hearth <= 0f) run.Lose();
            else if (Left == 0) Finish();
        }

        bool Near(Body body, float reach)
        {
            float x = body.X - world.Hearth.X - 0.5f, y = body.Y - world.Hearth.Y, z = body.Z - world.Hearth.Z - 0.5f;
            return x * x + y * y + z * z < reach * reach;
        }

        void Spawn()
        {
            EnemyKind kind = coming[coming.Count - 1];
            coming.RemoveAt(coming.Count - 1);
            nextSpawn = Math.Max(0.6f, 3f - Beaten * 0.3f) * (0.6f + 0.8f * (float)random.NextDouble());
            // Each wave comes from a few sides, so walls and traps can be aimed.
            int sides = Math.Min(4, 1 + Beaten);
            double angle = world.Heart.GetHashCode() % 628 / 100.0 + Beaten * 2.1 + random.Next(sides) * Math.PI * 2 / sides
                + (random.NextDouble() - 0.5) * 0.7;
            double away = Math.Min(SpawnAway, world.SizeX / 2 - 4);
            int x = world.Hearth.X + (int)(Math.Cos(angle) * away), z = world.Hearth.Z + (int)(Math.Sin(angle) * away);
            EnemyInfo info = EnemyInfo.Of(kind);
            enemies.Add(new Enemy(kind, new Body(world, Generator.TopCell(world, x, z), info.HalfWidth, info.Height)));
        }

        void Act(Enemy enemy, Body player, float seconds)
        {
            if (enemy.Health <= 0f) return;
            EnemyInfo info = enemy.Info;
            Body body = enemy.Body;
            enemy.Rest -= seconds;
            enemy.Hurt = Math.Max(0f, enemy.Hurt - seconds);
            float fade = (float)Math.Exp(-seconds * 5f);
            enemy.PushX *= fade;
            enemy.PushZ *= fade;

            float px = player.X - body.X, pz = player.Z - body.Z, py = player.Y - body.Y;
            float toPlayer = (float)Math.Sqrt(px * px + pz * pz);
            float hx = world.Hearth.X + 0.5f - body.X, hz = world.Hearth.Z + 0.5f - body.Z;
            float toHearth = (float)Math.Sqrt(hx * hx + hz * hz);
            bool sees = toPlayer < Math.Max(Notice, info.Reach) && Math.Abs(py) < 6f && Clear(enemy, player.X, player.Y + 1f, player.Z);

            float goX = 0f, goZ = 0f;
            bool jump = false;
            enemy.Idle += seconds;
            bool hunting = true;
            if (sees && toPlayer < info.Reach && (info.Reach > 5f || Math.Abs(py) < 1.8f))
            {
                Face(enemy, px, pz);
                if (enemy.Rest <= 0f)
                {
                    enemy.Rest = info.Every;
                    if (info.Reach > 5f) Spit(enemy, player.X, player.Y + 1.1f, player.Z);
                    else
                    {
                        run.Damage(info.Damage);
                        Note(SiegeEvent.EnemyStrikes, player.X, player.Y + 1f, player.Z);
                    }
                }
            }
            else if (toHearth < Math.Min(info.Reach, 7f) + 0.4f && Math.Abs(world.Hearth.Y - body.Y) < 3f
                && (info.Reach < 5f || Clear(enemy, world.Hearth.X + 0.5f, world.Hearth.Y + 0.5f, world.Hearth.Z + 0.5f)))
            {
                Face(enemy, hx, hz);
                if (enemy.Rest <= 0f)
                {
                    enemy.Rest = info.Every;
                    if (info.Reach > 5f) Spit(enemy, world.Hearth.X + 0.5f, world.Hearth.Y + 0.6f, world.Hearth.Z + 0.5f);
                    else HurtHearth(info.Damage);
                }
            }
            else if (sees && Math.Abs(py) < 1.5f && toPlayer < Notice)
            {
                Face(enemy, px, pz);
                goX = px / toPlayer;
                goZ = pz / toPlayer;
                jump = Blocked(enemy);
            }
            else
            {
                hunting = false;
                Walk(enemy, hx, hz, toHearth, seconds, out goX, out goZ, out jump);
            }

            if (hunting) enemy.Idle = 0f;
            else if (enemy.Idle > Patience) MoveAlong(enemy);

            // Nobody stands still for long: anything solid ahead gets broken.
            bool wants = goX != 0f || goZ != 0f;
            float moved = Math.Abs(body.X - enemy.LastX) + Math.Abs(body.Z - enemy.LastZ);
            enemy.LastX = body.X;
            enemy.LastZ = body.Z;
            enemy.Stuck = wants && moved < info.Speed * seconds * 0.2f ? enemy.Stuck + seconds : 0f;
            if (enemy.Stuck > 1.2f)
            {
                Cell ahead = Ahead(enemy);
                if (!Break(enemy, ahead.Up)) Break(enemy, ahead);
            }
            body.Step(goX * info.Speed + enemy.PushX, goZ * info.Speed + enemy.PushZ, jump, seconds);
        }

        void Walk(Enemy enemy, float hx, float hz, float toHearth, float seconds, out float goX, out float goZ, out bool jump)
        {
            Body body = enemy.Body;
            Cell feet = body.Feet;
            goX = goZ = 0f;
            jump = false;
            int far = paths.Far(feet);
            if (far < enemy.Nearest)
            {
                enemy.Nearest = far;
                enemy.Idle = 0f;
            }
            if (!body.Grounded || !world.IsSolid(feet.Down))
            {
                // In the air or on the very edge: finish the step already begun, or at least get off the edge.
                Toward(body, enemy.Goal ?? feet, out goX, out goZ);
                return;
            }
            enemy.Goal = null;
            if (!paths.Next(feet, out Cell next))
            {
                Face(enemy, hx, hz);
                goX = hx / Math.Max(0.01f, toHearth);
                goZ = hz / Math.Max(0.01f, toHearth);
                jump = Blocked(enemy);
                return;
            }
            float x = next.X + 0.5f - body.X, z = next.Z + 0.5f - body.Z;
            Face(enemy, x, z);
            if (next.Y > feet.Y && Break(enemy, feet.Up.Up)) return;
            if (Break(enemy, next.Up) || Break(enemy, next)) return;
            enemy.Goal = next;
            Toward(body, next, out goX, out goZ);
            jump = next.Y > feet.Y;
        }

        static void Toward(Body body, Cell to, out float goX, out float goZ)
        {
            float x = to.X + 0.5f - body.X, z = to.Z + 0.5f - body.Z;
            float length = Math.Max(0.1f, (float)Math.Sqrt(x * x + z * z));
            goX = x / length;
            goZ = z / length;
        }

        // A siege ends only when everyone is dead, so nobody may stay lost somewhere.
        void MoveAlong(Enemy enemy)
        {
            enemy.Idle = Patience - 1f;
            enemy.Goal = null;
            Cell from = enemy.Body.Feet;
            while (from.Y > 1 && !world.IsSolid(from.Down)) from = from.Down;
            if (paths.Next(from, out Cell next))
            {
                if (!world.IsSolid(next) && !world.IsSolid(next.Up)) enemy.Body.MoveTo(next);
                return;
            }
            Cell h = world.Hearth;
            int x = h.X + (from.X - h.X) / 2, z = h.Z + (from.Z - h.Z) / 2;
            enemy.Body.MoveTo(Generator.TopCell(world, x, z));
        }

        Cell Ahead(Enemy enemy)
        {
            Cell feet = enemy.Body.Feet;
            return Math.Abs(enemy.FaceX) > Math.Abs(enemy.FaceZ)
                ? feet + new Cell(Math.Sign(enemy.FaceX), 0, 0)
                : feet + new Cell(0, 0, Math.Sign(enemy.FaceZ));
        }

        bool Blocked(Enemy enemy) => world.IsSolid(Ahead(enemy));

        /// <summary>Works on a block in the way. True while something is still there.</summary>
        bool Break(Enemy enemy, Cell c)
        {
            Block block = world.Get(c);
            if (!Blocks.IsSolid(block) || block == Block.Bedrock || block == Block.Hearth) return false;
            if (enemy.Rest > 0f) return true;
            enemy.Rest = enemy.Info.Every;
            enemy.Idle = 0f;
            wallDamage.TryGetValue(c, out float done);
            done += enemy.Info.Breaking;
            if (done < 1f + Blocks.Info(block).Hardness * 4f)
            {
                wallDamage[c] = done;
                Note(SiegeEvent.WallHit, c);
                return true;
            }
            wallDamage.Remove(c);
            world.Set(c, Block.Air);
            Note(SiegeEvent.WallBreaks, c);
            return true;
        }

        internal void MendHearth() => Hearth = MaxHearth;

        void HurtHearth(float damage)
        {
            Hearth = Math.Max(0f, Hearth - damage);
            Note(SiegeEvent.HearthHurt, world.Hearth);
        }

        static void Face(Enemy enemy, float x, float z)
        {
            float length = (float)Math.Sqrt(x * x + z * z);
            if (length < 0.01f) return;
            enemy.FaceX = x / length;
            enemy.FaceZ = z / length;
        }

        bool Clear(Enemy enemy, float x, float y, float z) =>
            Free(enemy.Body.X, enemy.Body.Y + enemy.Body.Height * 0.8f, enemy.Body.Z, x, y, z);

        bool Free(float x, float y, float z, float tx, float ty, float tz)
        {
            float dx = tx - x, dy = ty - y, dz = tz - z;
            float length = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (!Sight.Find(world, x, y, z, dx, dy, dz, length, out Cell hit, out _)) return true;
            return !world.IsSolid(hit) || hit.Equals(new Cell((int)Math.Floor(tx), (int)Math.Floor(ty), (int)Math.Floor(tz)));
        }

        void Separate()
        {
            for (int i = 0; i < enemies.Count; i++)
            for (int j = i + 1; j < enemies.Count; j++)
            {
                Enemy a = enemies[i], b = enemies[j];
                float x = b.Body.X - a.Body.X, z = b.Body.Z - a.Body.Z;
                float room = a.Body.HalfWidth + b.Body.HalfWidth + 0.1f, apart = x * x + z * z;
                if (apart > room * room || Math.Abs(a.Body.Y - b.Body.Y) > 1.5f) continue;
                if (apart < 1e-4f)
                {
                    x = 0.01f * (i % 2 * 2 - 1);
                    z = 0.01f;
                    apart = x * x + z * z;
                }
                float push = 0.5f / (float)Math.Sqrt(apart);
                a.PushX -= x * push;
                a.PushZ -= z * push;
                b.PushX += x * push;
                b.PushZ += z * push;
            }
        }

        void Spit(Enemy enemy, float x, float y, float z)
        {
            float sx = enemy.Body.X, sy = enemy.Body.Y + enemy.Body.Height * 0.8f, sz = enemy.Body.Z;
            float dx = x - sx, dz = z - sz, flight = Math.Max(0.25f, (float)Math.Sqrt(dx * dx + dz * dz) / 11f);
            shots.Add(new Shot
            {
                X = sx, Y = sy, Z = sz, SpeedX = dx / flight, SpeedZ = dz / flight,
                SpeedY = (y - sy) / flight + 0.5f * ShotGravity * flight, Damage = enemy.Info.Damage, Left = 4f
            });
            Note(SiegeEvent.Spit, sx, sy, sz);
        }

        void Fly(Body player, float seconds)
        {
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                Shot shot = shots[i];
                bool gone = false;
                int steps = Math.Max(1, (int)Math.Ceiling(seconds * 40f));
                for (int step = 0; step < steps && !gone; step++)
                {
                    float part = seconds / steps;
                    shot.SpeedY -= ShotGravity * part;
                    shot.X += shot.SpeedX * part;
                    shot.Y += shot.SpeedY * part;
                    shot.Z += shot.SpeedZ * part;
                    var cell = new Cell((int)Math.Floor(shot.X), (int)Math.Floor(shot.Y), (int)Math.Floor(shot.Z));
                    if (Math.Abs(shot.X - player.X) < 0.45f && Math.Abs(shot.Z - player.Z) < 0.45f
                        && shot.Y > player.Y && shot.Y < player.Y + player.Height)
                    {
                        run.Damage(shot.Damage);
                        Note(SiegeEvent.EnemyStrikes, shot.X, shot.Y, shot.Z);
                        gone = true;
                    }
                    else if (world.IsSolid(cell))
                    {
                        if (world.Get(cell) == Block.Hearth) HurtHearth(shot.Damage);
                        else Note(SiegeEvent.WallHit, shot.X, shot.Y, shot.Z);
                        gone = true;
                    }
                }
                shot.Left -= seconds;
                if (gone || shot.Left <= 0f) shots.RemoveAt(i);
            }
        }

        /// <summary>True when an attacker is close enough in front to be worth a sword blow.</summary>
        public bool InReach(float x, float y, float z, float dx, float dy, float dz)
        {
            foreach (Enemy enemy in enemies)
                if (InFront(enemy, x, y, z, dx, dy, dz)) return true;
            return false;
        }

        bool InFront(Enemy enemy, float x, float y, float z, float dx, float dy, float dz)
        {
            float ex = enemy.Body.X - x, ey = enemy.MiddleY - y, ez = enemy.Body.Z - z;
            float away = (float)Math.Sqrt(ex * ex + ey * ey + ez * ez);
            if (away > SwordReach + enemy.Body.HalfWidth) return false;
            return (ex * dx + ey * dy + ez * dz) / Math.Max(0.01f, away) > 0.62f
                && Free(x, y, z, enemy.Body.X, enemy.MiddleY, enemy.Body.Z);
        }

        /// <summary>A sword blow along a unit direction. It hits everyone in front. False while still recovering.</summary>
        public bool Strike(float x, float y, float z, float dx, float dy, float dz)
        {
            if (swordRest > 0f || run.State != RunState.Playing) return false;
            swordRest = SwordEvery;
            foreach (Enemy enemy in enemies)
                if (InFront(enemy, x, y, z, dx, dy, dz)) Hurt(enemy, SwordDamage(run.SwordTier), x, z, 5f);
            return true;
        }

        /// <summary>The warrior's own trick: a blow to the ground that throws everyone around back.</summary>
        public bool Slam(Body player)
        {
            if (slamRest > 0f || !player.Grounded || run.State != RunState.Playing) return false;
            slamRest = SlamEvery;
            foreach (Enemy enemy in enemies)
            {
                float x = enemy.Body.X - player.X, y = enemy.Body.Y - player.Y, z = enemy.Body.Z - player.Z;
                if (x * x + y * y + z * z < SlamReach * SlamReach) Hurt(enemy, SlamDamage, player.X, player.Z, 13f);
            }
            return true;
        }

        void Hurt(Enemy enemy, float damage, float fromX, float fromZ, float push)
        {
            enemy.Health -= damage;
            enemy.Hurt = 0.18f;
            enemy.Rest = Math.Max(enemy.Rest, 0.35f);
            float x = enemy.Body.X - fromX, z = enemy.Body.Z - fromZ;
            float length = Math.Max(0.1f, (float)Math.Sqrt(x * x + z * z));
            if (enemy.Kind == EnemyKind.Brute) push *= 0.4f;
            enemy.PushX += x / length * push;
            enemy.PushZ += z / length * push;
            Note(SiegeEvent.EnemyHurt, enemy.Body.X, enemy.MiddleY, enemy.Body.Z);
        }

        /// <summary>
        /// Blow the horn for a while to get home from anywhere. Blown again by the fire it leads back to
        /// where it was last used, except during a siege. Losing health breaks it off. True on arrival.
        /// </summary>
        public bool Recall(Body player, bool blowing, float seconds)
        {
            bool home = Near(player, WarmReach + 2f);
            bool hurt = run.Health < hurtBefore;
            hurtBefore = run.Health;
            if (!blowing || hurt || run.State != RunState.Playing || (home && !CanReturn))
            {
                recall = 0f;
                return false;
            }
            recall += seconds;
            if (recall < RecallTime) return false;
            recall = 0f;
            if (home)
            {
                Cell back = marker.Value;
                marker = null;
                world.Set(back, Block.Air);
                world.Set(back.Up, Block.Air);
                player.MoveTo(back);
            }
            else
            {
                marker = player.Feet;
                player.MoveTo(Generator.SpawnCell(world));
            }
            Note(SiegeEvent.Recalled, player.Feet);
            return true;
        }

        internal void Write(BinaryWriter to)
        {
            to.Write(Clock);
            to.Write(Attacked);
            to.Write(Beaten);
            to.Write(Hearth);
            to.Write(nextSpawn);
            to.Write(slamRest);
            to.Write(marker.HasValue);
            Cell m = marker ?? default;
            to.Write(m.X);
            to.Write(m.Y);
            to.Write(m.Z);
            to.Write(coming.Count);
            foreach (EnemyKind kind in coming) to.Write((byte)kind);
            to.Write(enemies.Count);
            foreach (Enemy enemy in enemies)
            {
                to.Write((byte)enemy.Kind);
                to.Write(enemy.Health);
                enemy.Body.Write(to);
            }
        }

        internal static Siege Read(BinaryReader from, Run run)
        {
            var siege = new Siege(run)
            {
                Clock = from.ReadSingle(),
                Attacked = from.ReadBoolean(),
                Beaten = from.ReadInt32(),
                Hearth = from.ReadSingle(),
                nextSpawn = from.ReadSingle(),
                slamRest = from.ReadSingle()
            };
            bool marked = from.ReadBoolean();
            var m = new Cell(from.ReadInt32(), from.ReadInt32(), from.ReadInt32());
            if (marked) siege.marker = m;
            for (int left = from.ReadInt32(); left > 0; left--) siege.coming.Add(Kind(from));
            for (int left = from.ReadInt32(); left > 0; left--)
            {
                EnemyKind kind = Kind(from);
                float health = from.ReadSingle();
                EnemyInfo info = EnemyInfo.Of(kind);
                siege.enemies.Add(new Enemy(kind, Body.Read(from, run.World, info.HalfWidth, info.Height)) { Health = health });
            }
            siege.random = new Random(run.World.Heart.GetHashCode() + siege.Beaten * 31 + siege.coming.Count);
            return siege;
        }

        static EnemyKind Kind(BinaryReader from)
        {
            byte kind = from.ReadByte();
            if (kind > (byte)EnemyKind.Brute) throw new InvalidDataException($"Unknown enemy {kind}.");
            return (EnemyKind)kind;
        }
    }
}
