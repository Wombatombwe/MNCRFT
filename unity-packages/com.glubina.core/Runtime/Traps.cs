using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    /// <summary>Something the player has set against attackers: <see cref="Block.Spikes"/>, <see cref="Block.Keg"/> or <see cref="Block.Turret"/>.</summary>
    public sealed class Trap
    {
        public readonly Block Kind;
        public readonly Cell Cell;
        /// <summary>Where a turret looks, unit length on the ground.</summary>
        public float FaceX { get; internal set; }
        public float FaceZ { get; internal set; } = 1f;
        /// <summary>Seconds until a lit keg blows up, or null.</summary>
        public float? Fuse { get; internal set; }
        internal float Rest;
        internal int Wear;

        internal Trap(Block kind, Cell cell)
        {
            Kind = kind;
            Cell = cell;
        }
    }

    /// <summary>
    /// Traps work at any time and against anyone hostile. Spikes prick whoever walks over them until they wear out,
    /// a keg blows up when someone comes near, a turret shoots until it falls apart. Nothing here breaks walls.
    /// </summary>
    public sealed partial class Siege
    {
        public const float SpikeDamage = 9f, SpikeEvery = 0.6f;
        public const int SpikeUses = 12;
        public const float KegNotice = 1.8f, KegFuse = 0.5f, KegReach = 3.8f, KegDamage = 50f, KegToPlayer = 25f;
        public const float TurretReach = 14f, TurretEvery = 2f, TurretDamage = 5f;
        public const int TurretUses = 40;

        readonly Dictionary<Cell, Trap> trapAt = new Dictionary<Cell, Trap>();
        readonly List<Trap> traps = new List<Trap>();

        /// <summary>Wear of the traps that lie in the bag. Moving a trap does not mend it.</summary>
        readonly List<(Block kind, int wear)> worn = new List<(Block, int)>();

        public IReadOnlyList<Trap> Traps => traps;
        public Trap TrapAt(Cell c) => trapAt.TryGetValue(c, out Trap trap) ? trap : null;
        /// <summary>How many more times spikes prick or a turret shoots.</summary>
        public static int UsesLeft(Trap trap) => (trap.Kind == Block.Turret ? TurretUses : trap.Kind == Block.Spikes ? SpikeUses : 1) - trap.Wear;

        void FindTraps()
        {
            world.Follow(Blocks.IsTrap, (c, block) => AddTrap(block, c), gone =>
            {
                foreach (Trap trap in traps.FindAll(t => gone(t.Cell))) trapAt.Remove(trap.Cell);
                traps.RemoveAll(t => gone(t.Cell));
            });
            run.Taking += c =>
            {
                if (trapAt.TryGetValue(c, out Trap taken) && taken.Wear > 0) worn.Add((taken.Kind, taken.Wear));
            };
            world.Changed += (c, old, now) =>
            {
                if (Blocks.IsTrap(old) && trapAt.TryGetValue(c, out Trap gone))
                {
                    trapAt.Remove(c);
                    traps.Remove(gone);
                }
                if (!Blocks.IsTrap(now)) return;
                AddTrap(now, c);
                int used = worn.FindIndex(w => w.kind == now);
                if (used < 0) return;
                trapAt[c].Wear = worn[used].wear;
                worn.RemoveAt(used);
            };
        }

        void AddTrap(Block kind, Cell c) => traps.Add(trapAt[c] = new Trap(kind, c));

        void WorkTraps(Body player, float seconds)
        {
            // Backwards, because a trap that is used up takes itself off the list.
            for (int i = traps.Count - 1; i >= 0; i--)
            {
                Trap trap = traps[i];
                if (trap.Kind == Block.Turret)
                {
                    if (!fedBy.ContainsKey(trap.Cell) || live.Contains(trap.Cell)) Shoot(trap, seconds);
                }
                else if (trap.Kind == Block.Keg) Smoulder(trap, player, seconds);
                else if (!world.IsSolid(trap.Cell.Down)) world.Set(trap.Cell, Block.Air);
            }
            foreach (Enemy enemy in enemies)
            {
                enemy.Pricked -= seconds;
                Cell feet = enemy.Body.Feet;
                if (enemy.Pricked > 0f || enemy.Kind == EnemyKind.Flyer || enemy.Health <= 0f || enemy.Body.Y - feet.Y > 0.6f || world.Get(feet) != Block.Spikes || Hidden(feet)) continue;
                enemy.Pricked = SpikeEvery;
                Hurt(enemy, SpikeDamage, enemy.Body.X, enemy.Body.Z, 0f, Way.Spikes);
                Note(SiegeEvent.Pricks, feet);
                Use(trapAt[feet]);
            }
        }

        void Use(Trap trap)
        {
            trap.Wear++;
            if (UsesLeft(trap) > 0) return;
            world.Set(trap.Cell, Block.Air);
            Note(trap.Kind == Block.Turret ? SiegeEvent.TurretBreaks : SiegeEvent.TrapBreaks, trap.Cell);
        }

        void Shoot(Trap trap, float seconds)
        {
            trap.Rest -= seconds;
            if (trap.Rest > 0f || enemies.Count == 0) return;
            // Looking for a target takes time, so a turret without one does not do it on every tick.
            trap.Rest = 0.2f;
            if (!Snipe(trap.Cell.X + 0.5f, trap.Cell.Y + 0.6f, trap.Cell.Z + 0.5f, 0.95f, TurretReach * (Outside(trap.Cell.Up) ? Clarity : 1f), TurretDamage, true, out float faceX, out float faceZ)) return;
            trap.FaceX = faceX;
            trap.FaceZ = faceZ;
            trap.Rest = TurretEvery;
            Note(SiegeEvent.HelperShoots, trap.Cell);
            Use(trap);
        }

        /// <summary>Shoots an arrow from a point at the nearest attacker it can hit. The arrow starts a little away, outside the shooter's own block.</summary>
        bool Snipe(float x, float y, float z, float muzzle, float reach, float damage, bool guards, out float faceX, out float faceZ)
        {
            faceX = faceZ = 0f;
            Enemy target = null;
            float least = reach;
            foreach (Enemy enemy in enemies)
            {
                float ex = enemy.Body.X - x, ey = enemy.MiddleY - y, ez = enemy.Body.Z - z;
                float away = (float)Math.Sqrt(ex * ex + ey * ey + ez * ez);
                if (enemy == Keeper || (enemy.Guard && !guards) || enemy.Health <= 0f || away >= least) continue;
                float part = muzzle / Math.Max(muzzle, Math.Max(0.01f, away));
                if (world.IsSolid(CellAt(x + ex * part, y + ey * part, z + ez * part))
                    || !Free(x + ex * part, y + ey * part, z + ez * part, enemy.Body.X, enemy.MiddleY, enemy.Body.Z)) continue;
                least = away;
                target = enemy;
            }
            if (target == null) return false;
            float flight = least / ArrowSpeed;
            // Aims ahead of a running target and a little above, for the fall of the arrow.
            bool still = target.Swing > 0f;
            float dx = target.Body.X + (still ? 0f : target.FaceX * target.Info.Speed * flight) - x;
            float dz = target.Body.Z + (still ? 0f : target.FaceZ * target.Info.Speed * flight) - z;
            float dy = target.MiddleY - y + ArrowGravity / 2f * flight * flight;
            float length = Math.Max(0.1f, (float)Math.Sqrt(dx * dx + dy * dy + dz * dz));
            dx /= length;
            dy /= length;
            dz /= length;
            missiles.Add(new Missile
            {
                Kind = MissileKind.Arrow, X = x + dx * muzzle, Y = y + dy * muzzle, Z = z + dz * muzzle,
                SpeedX = dx * ArrowSpeed, SpeedY = dy * ArrowSpeed, SpeedZ = dz * ArrowSpeed, Damage = damage, Helped = true
            });
            float flat = Math.Max(0.01f, (float)Math.Sqrt(dx * dx + dz * dz));
            faceX = dx / flat;
            faceZ = dz / flat;
            return true;
        }

        void Smoulder(Trap keg, Body player, float seconds)
        {
            float x = keg.Cell.X + 0.5f, y = keg.Cell.Y + 0.5f, z = keg.Cell.Z + 0.5f;
            // Wet powder does not burn.
            foreach (Cell side in Cell.Neighbours)
                if (world.Water(keg.Cell + side) > 3)
                {
                    keg.Fuse = null;
                    return;
                }
            if (keg.Fuse == null)
            {
                // On a cord it waits for the signal.
                if (fedBy.ContainsKey(keg.Cell)) return;
                foreach (Enemy enemy in enemies)
                {
                    float ex = enemy.Body.X - x, ez = enemy.Body.Z - z, near = KegNotice + enemy.Body.HalfWidth;
                    if (enemy.Health <= 0f || ex * ex + ez * ez > near * near || Math.Abs(enemy.Body.Y - keg.Cell.Y) > 2f) continue;
                    Light(keg, KegFuse);
                    break;
                }
                return;
            }
            keg.Fuse -= seconds;
            if (keg.Fuse > 0f) return;

            world.Set(keg.Cell, Block.Air);
            Explode(x, y, z, player);
        }

        void Explode(float x, float y, float z, Body player)
        {
            Note(SiegeEvent.KegBlows, x, y, z);
            MakeNoise(0.1f);
            foreach (Enemy enemy in enemies)
            {
                float away = Away(enemy, x, y - 0.5f, z);
                if (enemy.Health <= 0f || away > KegReach + enemy.Body.HalfWidth || !Free(x, y, z, enemy.Body.X, enemy.MiddleY, enemy.Body.Z)) continue;
                Hurt(enemy, KegDamage * (1f - 0.4f * Math.Min(1f, away / KegReach)) * (enemy == Keeper ? 0.5f : 1f), x, z, 8f, Way.Powder);
            }
            float px = player.X - x, py = player.Y + 0.9f - y, pz = player.Z - z;
            if (px * px + py * py + pz * pz < KegReach * KegReach && Free(x, y, z, player.X, player.Y + 0.9f, player.Z)) run.Damage(KegToPlayer * run.Exposed);
            LightKegs(x, y, z, KegReach);
            run.Fluids.Ignite(x, y, z, KegReach);
        }

        void Light(Trap keg, float fuse)
        {
            if (keg.Fuse != null) return;
            keg.Fuse = fuse;
            Note(SiegeEvent.KegHisses, keg.Cell);
        }

        /// <summary>An explosion sets off the kegs around it, one after another.</summary>
        void LightKegs(float x, float y, float z, float reach)
        {
            foreach (Trap trap in traps)
            {
                float dx = trap.Cell.X + 0.5f - x, dy = trap.Cell.Y + 0.5f - y, dz = trap.Cell.Z + 0.5f - z;
                if (trap.Kind == Block.Keg && dx * dx + dy * dy + dz * dz < reach * reach) Light(trap, 0.15f);
            }
            foreach (Cart cart in carts)
            {
                float dx = cart.X - x, dy = cart.Y + 0.5f - y, dz = cart.Z - z;
                if (cart.Powder && !cart.Fuse.HasValue && dx * dx + dy * dy + dz * dz < reach * reach) cart.Fuse = CartFuse;
            }
        }

        void WriteTraps(BinaryWriter to)
        {
            int used = 0;
            foreach (Trap trap in traps)
                if (trap.Wear > 0) used++;
            to.Write(used);
            foreach (Trap trap in traps)
            {
                if (trap.Wear == 0) continue;
                to.Write(trap.Cell);
                to.Write(trap.Wear);
            }
            to.Write(worn.Count);
            foreach (var (kind, wear) in worn)
            {
                to.Write((byte)kind);
                to.Write(wear);
            }
        }

        void ReadTraps(BinaryReader from, int version)
        {
            for (int left = from.ReadInt32(); left > 0; left--)
            {
                Cell at = from.ReadPlace(world, version);
                int wear = from.ReadInt32();
                if (!trapAt.TryGetValue(at, out Trap trap)) throw new InvalidDataException("Bad trap.");
                trap.Wear = wear;
            }
            for (int left = from.ReadInt32(); left > 0; left--) worn.Add(((Block)from.ReadByte(), from.ReadInt32()));
        }
    }
}
