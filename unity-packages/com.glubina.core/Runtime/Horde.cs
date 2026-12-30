using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    /// <summary>The ways a player holds out against a horde.</summary>
    public enum Way : byte { Blade, Missiles, Powder, Spikes, Turrets, Walls, Height }

    /// <summary>
    /// A horde remembers what it suffered from and the next one comes prepared. Each way has an answer: spitters against
    /// blades, shields against arrows and bolts, a loose crowd against powder, a way round spikes, shots at turrets,
    /// more blasters against walls and flyers against towers. What is no longer used is forgotten again.
    /// The day before a horde a scout comes to look at the player.
    /// </summary>
    public sealed partial class Siege
    {
        public const int Ways = 7, KnowsAll = 3, LearnsAtOnce = 2;
        /// <summary>The part of all the harm done that makes a way worth remembering, and below which it is forgotten.</summary>
        const float Noticed = 0.35f, Forgotten = 0.14f;
        /// <summary>The same for walls, in broken blocks, and for towers, in seconds spent below, for each of the horde.</summary>
        const float WallsEach = 1f, HeightEach = 1.5f;
        const float ShieldFront = 0.35f, ThroughShield = 0.5f;
        public const float ScoutWatch = 30f, ScoutFear = 8f, ScoutStands = 18f;
        const float ScoutStays = 140f, ScoutRuns = 14f, ScoutLoot = 2f;
        const int TurretSpitWear = 8;

        readonly int[] lore = new int[Ways];
        readonly float[] harm = new float[Ways];
        readonly List<Way> learnt = new List<Way>(), forgot = new List<Way>();
        int scouted;
        float nextScout;

        /// <summary>What the last horde or scout has added to the memory, and what has gone from it.</summary>
        public IReadOnlyList<Way> Learnt => learnt;
        public IReadOnlyList<Way> Forgot => forgot;

        /// <summary>0..3: how well the next horde is prepared for a way. On easy they are slow to learn, on hard quick.</summary>
        public int Knows(Way way) => Math.Min(lore[(int)way], run.Difficulty == Difficulty.Easy ? 1 : run.Difficulty == Difficulty.Usual ? 2 : KnowsAll);

        /// <summary>For tests.</summary>
        internal void Teach(Way way, int level) => lore[(int)way] = level;
        internal void Harm(Enemy enemy, float damage, Way way, float? fromX = null, float? fromZ = null) => Hurt(enemy, damage, fromX ?? enemy.Body.X, fromZ ?? enemy.Body.Z, 0f, way);
        internal void Attack() => Attacked = true;

        void Suffer(Enemy enemy, Way? way, float damage)
        {
            if (Attacked && way is Way by && !enemy.Guard && !enemy.Prowls) harm[(int)by] += Math.Min(damage, Math.Max(0f, enemy.Health));
        }

        /// <summary>The survivors, or those who watched from afar, tell the others.</summary>
        void Learn()
        {
            learnt.Clear();
            forgot.Clear();
            int size = Wave(Beaten + 1).Count;
            float total = 0f;
            for (int i = 0; i <= (int)Way.Turrets; i++) total += harm[i];
            float Weight(int i) => i == (int)Way.Walls ? harm[i] / (size * WallsEach) : i == (int)Way.Height ? harm[i] / (size * HeightEach) : harm[i] / Math.Max(1f, total) / Noticed;
            for (int k = 0; k < LearnsAtOnce; k++)
            {
                int most = -1;
                for (int i = 0; i < Ways; i++)
                    if (!learnt.Contains((Way)i) && Weight(i) >= 1f && (most < 0 || Weight(i) > Weight(most))) most = i;
                if (most < 0) break;
                learnt.Add((Way)most);
                lore[most] = Math.Min(KnowsAll, lore[most] + 1);
            }
            for (int i = 0; i < Ways; i++)
            {
                if (total > 0f && lore[i] > 0 && Weight(i) < Forgotten / Noticed && !Stands((Way)i))
                {
                    lore[i]--;
                    forgot.Add((Way)i);
                }
                harm[i] = 0f;
            }
        }

        /// <summary>Traps that still wait for them are not forgotten, even when nobody was caught.</summary>
        bool Stands(Way way) => (way == Way.Spikes || way == Way.Turrets)
            && traps.Exists(t => t.Kind == (way == Way.Spikes ? Block.Spikes : Block.Turret) && Generator.Between(t.Cell, prey) < 20f);

        /// <summary>Changes the horde to suit. Newcomers take the places of crawlers, so it does not get longer.</summary>
        internal void Prepare(List<EnemyKind> wave)
        {
            int crawlers = wave.FindAll(kind => kind == EnemyKind.Crawler).Count;
            void Swap(EnemyKind kind, int count, int places)
            {
                for (; count > 0 && crawlers >= places + 2; count--)
                {
                    for (int i = 0; i < places; i++) wave.Remove(EnemyKind.Crawler);
                    crawlers -= places;
                    wave.Add(kind);
                }
            }
            int sixth = Math.Max(1, crawlers / 6);
            Swap(EnemyKind.Blaster, Knows(Way.Walls), 2);
            Swap(EnemyKind.Flyer, Knows(Way.Height) * sixth, 1);
            Swap(EnemyKind.Spitter, Knows(Way.Blade) * sixth, 1);
            paths.Wary = Detour;
        }

        /// <summary>How much longer a way round spikes may be, in the units of <see cref="Paths"/>.</summary>
        int Detour => Knows(Way.Spikes) == 0 ? 0 : 60 + 90 * (Knows(Way.Spikes) - 1);

        void Arm(Enemy enemy)
        {
            int shields = Knows(Way.Missiles);
            if (shields > 0 && (enemy.Kind == EnemyKind.Crawler || enemy.Kind == EnemyKind.Brute) && random.NextDouble() < 0.1 + 0.2 * shields)
                enemy.Shield = (18f + 12f * shields) * (enemy.Kind == EnemyKind.Brute ? 2f : 1f);
            enemy.Marks = enemy.Kind == EnemyKind.Spitter && random.NextDouble() * KnowsAll < Knows(Way.Turrets) + 0.5;
        }

        /// <summary>
        /// A shield stops what flies at it from the front until it breaks. Returns the damage that gets through.
        /// Whatever pierces goes through with a part of its force.
        /// </summary>
        float Parry(Enemy enemy, Missile m)
        {
            float flat = Math.Max(0.01f, (float)Math.Sqrt(m.SpeedX * m.SpeedX + m.SpeedZ * m.SpeedZ));
            if (enemy.Shield <= 0f || (m.SpeedX * enemy.FaceX + m.SpeedZ * enemy.FaceZ) / flat > -ShieldFront) return m.Damage;
            enemy.Shield -= m.Damage / run.Sturdiness;
            // Shields that were of use are not forgotten.
            if (Attacked && !enemy.Guard && !enemy.Prowls) harm[(int)(m.Helped ? Way.Turrets : Way.Missiles)] += m.Damage / run.Sturdiness;
            Note(enemy.Shield > 0f ? SiegeEvent.ShieldHit : SiegeEvent.ShieldBreaks, m.X, m.Y, m.Z);
            return m.Pierce > 0 ? m.Damage * ThroughShield : 0f;
        }

        /// <summary>Whether someone who knows about spikes has them right before the feet.</summary>
        bool Pricks(Enemy enemy, float x, float z, float away)
        {
            if (paths.Wary == 0 || away < 0.1f) return false;
            for (float ahead = 0.6f; ahead < Math.Min(away, 3f); ahead += 0.6f)
                if (world.Get(CellAt(enemy.Body.X + x / away * ahead, enemy.Body.Y + 0.2f, enemy.Body.Z + z / away * ahead)) == Block.Spikes && !Hidden(CellAt(enemy.Body.X + x / away * ahead, enemy.Body.Y + 0.2f, enemy.Body.Z + z / away * ahead))) return true;
            return false;
        }

        /// <summary>A spitter that has learnt to stops before a turret or a keg and shoots at it from afar.</summary>
        bool Snipes(Enemy enemy, float toPlayer, float reach)
        {
            if (!enemy.Marks || toPlayer < 5f) return false;
            Trap mark = null;
            float least = reach;
            foreach (Trap trap in traps)
            {
                if (trap.Kind == Block.Spikes || trap.Fuse != null) continue;
                float away = Away(enemy, trap.Cell.X + 0.5f, trap.Cell.Y, trap.Cell.Z + 0.5f);
                if (away >= least || !Clear(enemy, trap.Cell.X + 0.5f, trap.Cell.Y + 0.6f, trap.Cell.Z + 0.5f)) continue;
                least = away;
                mark = trap;
            }
            if (mark == null) return false;
            Face(enemy, mark.Cell.X + 0.5f - enemy.Body.X, mark.Cell.Z + 0.5f - enemy.Body.Z);
            enemy.Idle = 0f;
            if (enemy.Rest > 0f) return true;
            enemy.Rest = enemy.Info.Every;
            Spit(enemy, mark.Cell.X + 0.5f, mark.Cell.Y + 0.6f, mark.Cell.Z + 0.5f);
            shots[shots.Count - 1].Marked = true;
            return true;
        }

        void Splash(Shot shot, Cell c)
        {
            if (!shot.Marked || !trapAt.TryGetValue(c, out Trap trap)) return;
            if (trap.Kind == Block.Keg) Light(trap, KegFuse);
            if (trap.Kind != Block.Turret) return;
            Note(SiegeEvent.TurretHurt, c);
            trap.Wear = Math.Min(TurretUses - 1, trap.Wear + TurretSpitWear - 1);
            Use(trap);
        }

        /// <summary>Against powder they keep apart: how much more room each one wants.</summary>
        float Loose => 0.8f * Knows(Way.Powder);

        // ------------------------------------------------------------------ the scout

        public Enemy Scout => enemies.Find(e => e.Kind == EnemyKind.Scout);

        void SendScout(Body player)
        {
            if (Passed == 0 || scouted > Passed || Attacked || Keeper != null || fighting != null || UntilSiege > DayLength * 0.9f || UntilSiege < 60f) return;
            nextScout -= tick;
            if (nextScout > 0f) return;
            nextScout = 2f;
            Cell? den = Above(player) ? Lair(player, random.NextDouble() * Math.PI * 2, false) : Den(player);
            if (!(den is Cell from) || Generator.Between(from, player.Feet) < ScoutFear + 2f) return;
            scouted = Passed + 1;
            EnemyInfo info = EnemyInfo.Of(EnemyKind.Scout);
            var scout = new Enemy(EnemyKind.Scout, new Body(world, from, info.HalfWidth, info.Height)) { Prowls = true };
            enemies.Add(scout);
            Note(SiegeEvent.ScoutComes, scout.Body.Feet);
        }

        /// <summary>A cave near a player below, out of sight. Without one no scout comes for now.</summary>
        Cell? Den(Body player)
        {
            for (int attempt = 0; attempt < 60; attempt++)
            {
                double turn = random.NextDouble() * Math.PI * 2, away = 11 + random.NextDouble() * 15;
                Cell c = player.Feet + new Cell((int)(Math.Cos(turn) * away), random.Next(-5, 6), (int)(Math.Sin(turn) * away));
                if (!world.Contains(c) || world.IsSolid(c) || world.IsSolid(c.Up) || !world.Bears(c) || world.Water(c) > 0 || Generator.Between(c, world.Heart) < Generator.HallRadius + 2) continue;
                if (!Free(c.X + 0.5f, c.Y + 0.8f, c.Z + 0.5f, player.X, player.Y + 1.5f, player.Z)) return c;
            }
            return null;
        }

        void Spy(Enemy scout, Body player, float seconds)
        {
            Body body = scout.Body;
            float pace = scout.Chill > 0f ? 0.4f : 1f;
            float x = player.X - body.X, y = player.Y - body.Y, z = player.Z - body.Z;
            float flat = (float)Math.Sqrt(x * x + z * z), away = (float)Math.Sqrt(flat * flat + y * y);
            bool sees = Clear(scout, player.X, player.Y + 1f, player.Z);
            scout.Age += seconds;
            float goX = 0f, goZ = 0f, speed = scout.Info.Speed * pace;
            bool jump = false;
            if (!scout.Flees && (Attacked || away < ScoutFear || scout.Health < scout.Info.Health || scout.Age > ScoutStays))
            {
                scout.Flees = true;
                scout.Age = 0f;
                scout.Goal = null;
                Note(SiegeEvent.ScoutFlees, body.X, scout.MiddleY, body.Z);
            }
            if (scout.Flees)
            {
                if ((away > ScoutStands && !sees) || away > 36f || scout.Age > ScoutRuns)
                {
                    scout.Gone = true;
                    if (scout.Watch >= ScoutWatch) Report(player);
                    return;
                }
                if (body.Grounded && world.Bears(body.Feet)) scout.Goal = paths.Away(body.Feet, out Cell next) ? next : (Cell?)null;
                if (scout.Goal is Cell to)
                {
                    Toward(body, to, out goX, out goZ);
                    jump = to.Y > body.Feet.Y;
                }
                else
                {
                    goX = -x / Math.Max(0.1f, flat);
                    goZ = -z / Math.Max(0.1f, flat);
                    jump = Blocked(scout);
                }
                Face(scout, goX, goZ);
            }
            else if (away < ScoutStands && sees)
            {
                Face(scout, x, z);
                scout.Idle = 0f;
                scout.Watch += seconds;
                if (scout.Watch >= ScoutWatch)
                {
                    scout.Age = ScoutStays;
                    Note(SiegeEvent.ScoutHasSeen, body.X, scout.MiddleY, body.Z);
                }
            }
            else
            {
                speed *= 0.7f;
                Walk(scout, player, x, z, flat, out goX, out goZ, out jump);
                scout.Idle += seconds;
                if (scout.Idle > Patience) MoveAlong(scout, player);
            }
            body.Step(goX * speed + scout.PushX, goZ * speed + scout.PushZ, jump, seconds);
        }

        /// <summary>The scout is back with the horde: it tells of the traps, or of the weapon when there are none.</summary>
        void Report(Body player)
        {
            int spikes = 0, turrets = 0;
            foreach (Trap trap in traps)
            {
                if (Generator.Between(trap.Cell, player.Feet) > ScoutStands) continue;
                // What lies hidden a scout does not see.
                if (trap.Kind == Block.Spikes && Hidden(trap.Cell)) continue;
                if (trap.Kind == Block.Spikes) spikes++;
                else if (trap.Kind == Block.Turret) turrets++;
            }
            Way weapon = Armed.Group == ArmGroup.Melee ? Way.Blade : Armed.Kind == ArmKind.Bomb || Armed.Kind == ArmKind.Mortar ? Way.Powder : Way.Missiles;
            Way seen = turrets > 0 && Knows(Way.Turrets) < KnowsAll - 1 ? Way.Turrets : spikes > 2 && Knows(Way.Spikes) < KnowsAll - 1 ? Way.Spikes : weapon;
            learnt.Clear();
            forgot.Clear();
            learnt.Add(seen);
            lore[(int)seen] = Math.Min(KnowsAll, lore[(int)seen] + 1);
            Note(SiegeEvent.ScoutReports, player.Feet);
        }

        /// <summary>A scout who does not come back takes a lesson along.</summary>
        void ScoutDies(Enemy scout)
        {
            learnt.Clear();
            forgot.Clear();
            int most = 0;
            for (int i = 1; i < Ways; i++)
                if (lore[i] > lore[most]) most = i;
            if (lore[most] > 0)
            {
                lore[most]--;
                forgot.Add((Way)most);
            }
            run.Give(Block.Iron, (int)ScoutLoot);
            Note(SiegeEvent.ScoutDies, scout.Body.X, scout.MiddleY, scout.Body.Z);
        }

        // ------------------------------------------------------------------ the save

        void WriteHorde(BinaryWriter to)
        {
            foreach (int level in lore) to.Write((byte)level);
            foreach (float sum in harm) to.Write(sum);
            to.Write(scouted);
            foreach (Enemy enemy in enemies)
            {
                if (enemy.Guard || enemy.Prowls) continue;
                to.Write(enemy.Shield);
                to.Write(enemy.Marks);
            }
        }

        void ReadHorde(BinaryReader from)
        {
            for (int i = 0; i < Ways; i++)
            {
                lore[i] = from.ReadByte();
                if (lore[i] > KnowsAll) throw new InvalidDataException("Bad memory of the horde.");
            }
            for (int i = 0; i < Ways; i++) harm[i] = from.ReadSingle();
            scouted = from.ReadInt32();
            foreach (Enemy enemy in enemies)
            {
                enemy.Shield = from.ReadSingle();
                enemy.Marks = from.ReadBoolean();
            }
        }
    }
}
