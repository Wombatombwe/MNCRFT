using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    // How every kind of weapon strikes.
    public sealed partial class Siege
    {
        const float PunchReach = 2.6f, PunchEvery = 0.5f, HandDamage = 2f, PickDamage = 5f, InARow = 0.7f, DiscOut = 0.6f;

        /// <summary>Seconds until a thing can strike again. Each rests by itself, so a loaded musket stays loaded.</summary>
        readonly Dictionary<Block, float> rests = new Dictionary<Block, float>();
        /// <summary>What is left in those that shoot more than once.</summary>
        readonly Dictionary<Block, int> loaded = new Dictionary<Block, int>();
        readonly List<Block> rested = new List<Block>();
        float sinceBlow;
        int hits;

        /// <summary>The weapon in the hand, or the hero's own when there is none.</summary>
        public Arm Armed => Arms.IsWeapon(run.Bag.Held) ? run.Arm.Value : run.ArmOf(Block.Weapon).Value;
        Block ArmedItem => Arms.IsWeapon(run.Bag.Held) ? run.Bag.Held : Block.Weapon;

        /// <summary>Blows struck in a row before this one.</summary>
        public int Blow { get; private set; }
        /// <summary>Seconds until the weapon in the hand strikes again.</summary>
        public float WeaponRest => Rest(ArmedItem);
        /// <summary>Whether something is being loaded that shoots more than once.</summary>
        public bool Reloading => Armed.Info.Rounds > 0 && WeaponRest > WeaponEvery;
        /// <summary>Shots left in the weapon in the hand; the same as it holds when it is loaded for every shot.</summary>
        public int Rounds => loaded.TryGetValue(ArmedItem, out int left) ? left : Armed.Info.Rounds;
        /// <summary>The disc is in the air, and the hand is empty.</summary>
        public bool Thrown => missiles.Exists(m => m.Kind == MissileKind.Disc);

        float Rest(Block item) => rests.TryGetValue(item, out float left) ? left : 0f;

        void RestArms(float seconds)
        {
            rested.Clear();
            rested.AddRange(rests.Keys);
            foreach (Block item in rested)
                if (rests[item] > seconds) rests[item] -= seconds;
                else rests.Remove(item);
            sinceBlow += seconds;
            if (Rest(ArmedItem) <= 0f && sinceBlow > InARow + Every(Armed)) Blow = 0;
        }

        /// <summary>Seconds between ordinary blows, perks included.</summary>
        public float WeaponEvery => Every(Armed);
        float Quick(Arm arm) => run.Less(Perk.Haste, 0.14f) / (arm.Ore == Ore.Gold && !arm.Own ? Arms.GoldPace : 1f);
        float Every(Arm arm) => arm.Info.Every * Quick(arm);

        /// <summary>What one blow of a weapon or tool does, perks included.</summary>
        public float DamageOf(Arm arm)
        {
            if (arm.Own) return (arm.Kind == ArmKind.Pick ? PickDamage * (1f + 0.5f * run.PickTier) : WeaponDamage(run.WeaponTier, run.Hero, run.Second)) * Force;
            return arm.Info.Damage * Arms.Might(arm.Ore) * (arm.Group != ArmGroup.Tool && Arms.TradeOf(arm.Kind) == run.Hero ? Arms.Trade : 1f) * Force;
        }

        /// <summary>
        /// A blow or a shot with the weapon in the hand from the eyes along a unit direction. False while still recovering.
        /// </summary>
        public bool Strike(float x, float y, float z, float dx, float dy, float dz)
        {
            Block item = ArmedItem;
            if (Rest(item) > 0f || run.State != RunState.Playing || Rolling || Reeling > 0f || parryRest > 0f) return false;
            Arm arm = Armed;
            if (!Spend(Duels.Cost(arm))) return false;
            Guarding = false;
            ArmInfo info = arm.Info;
            if (sinceBlow > InARow + Every(arm)) Blow = 0;
            float every = Every(arm), damage = DamageOf(arm);
            if (info.Rounds > 0)
            {
                int left = Rounds - 1;
                loaded[item] = left > 0 ? left : info.Rounds;
                if (left <= 0) every = info.Reload * Quick(arm);
            }
            // A disc has to come back first.
            rests[item] = arm.Kind == ArmKind.Boomerang ? 4f : every;
            if (arm.Group == ArmGroup.Shot) Shoot(arm, damage, x, y, z, dx, dy, dz);
            else Hew(arm, damage, x, y, z, dx, dy, dz);
            Blow++;
            sinceBlow = 0f;
            return true;
        }

        void Hew(Arm arm, float damage, float x, float y, float z, float dx, float dy, float dz)
        {
            ArmInfo info = arm.Info;
            float reach = info.Reach + 0.7f * run.Has(Perk.LongBlade);
            if (arm.Kind == ArmKind.Sabre && Blow % 3 == 2) damage *= Arms.Third;
            if (arm.Kind == ArmKind.Claws) damage *= 1f + Math.Min(Arms.MostFrenzy, Arms.Frenzy * Blow);
            // A dagger, a rapier, claws and a whip reach one at a time.
            bool one = arm.Kind == ArmKind.Dagger || arm.Kind == ArmKind.Rapier || arm.Kind == ArmKind.Claws || arm.Kind == ArmKind.Whip;
            Enemy only = one ? Nearest(x, y, z, dx, dy, dz, reach, info.Least) : null;
            foreach (Enemy enemy in enemies)
            {
                if (one ? enemy != only : enemy.Health <= 0f || !InFront(enemy, x, y, z, dx, dy, dz, reach, info.Least)) continue;
                float harm = damage, fromX = x, fromZ = z;
                switch (arm.Kind)
                {
                    case ArmKind.Dagger:
                        float ex = enemy.Body.X - x, ez = enemy.Body.Z - z;
                        if (enemy.Asleep || ex * enemy.FaceX + ez * enemy.FaceZ > 0.3f * (float)Math.Sqrt(ex * ex + ez * ez)) harm *= Arms.Behind;
                        break;
                    case ArmKind.Battleaxe:
                        if (enemy.Kind == EnemyKind.Stump) harm *= Arms.Chop;
                        if (enemy.Shield > 0f)
                        {
                            enemy.Shield = 0f;
                            Note(SiegeEvent.ShieldBreaks, enemy.Body.X, enemy.MiddleY, enemy.Body.Z);
                        }
                        break;
                    case ArmKind.Hammer:
                        if (!arm.Own && Stony(enemy.Kind)) harm *= Arms.Crush;
                        break;
                    case ArmKind.Rapier:
                    case ArmKind.Flail:
                        // A point finds the gap, and a ball on a chain comes from behind: no shell helps.
                        fromX = 2f * enemy.Body.X - x;
                        fromZ = 2f * enemy.Body.Z - z;
                        break;
                }
                float push = info.Push * (arm.Ore == Ore.Iron && !arm.Own ? Arms.IronPush : 1f);
                bool around = arm.Kind == ArmKind.Rapier || arm.Kind == ArmKind.Flail;
                Hurt(enemy, harm, fromX, fromZ, around ? -push : push, Way.Blade, Duels.Weight(arm));
                if (arm.Kind == ArmKind.Mace) enemy.Rest = Math.Max(enemy.Rest, Arms.Stagger);
                Touch(arm, enemy, harm);
                run.Rest(1.5f * run.Has(Perk.Bloodthirst) + (arm.Kind == ArmKind.Scythe ? Arms.Drain : 0f), 0f);
            }
            foreach (Animal animal in animals)
                if (Before(animal, x, y, z, dx, dy, dz, reach + 0.6f, info.Least)) Strike(animal, damage, x, z);
        }

        Enemy Nearest(float x, float y, float z, float dx, float dy, float dz, float reach, float least)
        {
            Enemy best = null;
            float near = float.MaxValue;
            foreach (Enemy enemy in enemies)
            {
                if (enemy.Health <= 0f || !InFront(enemy, x, y, z, dx, dy, dz, reach, least)) continue;
                float far = Away(enemy, x, y, z);
                if (far < near) (near, best) = (far, enemy);
            }
            return best;
        }

        void Shoot(Arm arm, float damage, float x, float y, float z, float dx, float dy, float dz)
        {
            float speed = arm.Info.Reach;
            switch (arm.Kind)
            {
                case ArmKind.Bow:
                case ArmKind.Longbow:
                case ArmKind.Crossbow:
                case ArmKind.Repeater:
                    int arrows = 1 + run.Has(Perk.TwinArrows), pierce = arm.Kind == ArmKind.Longbow || arm.Kind == ArmKind.Crossbow ? 1 : 0;
                    for (int i = 0; i < arrows; i++)
                    {
                        // Extra arrows fan out sideways and are weaker.
                        float turn = (i + 1) / 2 * (i % 2 * 2 - 1) * 0.07f, cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
                        Shoot(MissileKind.Arrow, x, y, z, dx * cos - dz * sin, dy, dx * sin + dz * cos, speed, i == 0 ? damage : damage * 0.6f, pierce, arm);
                    }
                    break;
                case ArmKind.Sling: Shoot(MissileKind.Pebble, x, y, z, dx, dy, dz, speed, damage, 0, arm); break;
                case ArmKind.Knives: Shoot(MissileKind.Knife, x, y, z, dx, dy, dz, speed, damage, 0, arm); break;
                case ArmKind.Javelin: Shoot(MissileKind.Javelin, x, y, z, dx, dy, dz, speed, damage, 1, arm); break;
                case ArmKind.Boomerang: Shoot(MissileKind.Disc, x, y, z, dx, dy, dz, speed, damage, 99, arm); break;
                case ArmKind.Pistol:
                case ArmKind.Revolver:
                case ArmKind.Musket:
                    Shoot(MissileKind.Bullet, x, y, z, dx, dy, dz, speed, damage, arm.Kind == ArmKind.Musket ? 2 : 0, arm);
                    break;
                case ArmKind.Blunderbuss:
                    for (int i = 0; i < 8; i++)
                    {
                        float a = (float)(random.NextDouble() - 0.5) * 0.24f, b = (float)(random.NextDouble() - 0.5) * 0.2f, cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
                        Shoot(MissileKind.Pellet, x, y, z, dx * cos - dz * sin, dy + b, dx * sin + dz * cos, speed, damage, 0, arm);
                    }
                    break;
                case ArmKind.Mortar: Shoot(MissileKind.Shell, x, y, z, dx, dy + 0.12f, dz, speed, damage, 0, arm); break;
                case ArmKind.Flamer: Scorch(arm, damage, x, y, z, dx, dy, dz); break;
                case ArmKind.Bomb: Shoot(MissileKind.Bomb, x, y, z, dx, dy, dz, speed, damage, 0, arm); break;
                default:
                    // Without oil the staff still sparks, but weakly.
                    bool wand = arm.Kind == ArmKind.Wand;
                    Shoot(wand ? MissileKind.Spark : MissileKind.Bolt, x, y, z, dx, dy, dz, speed, run.Burn(wand ? SparkOil : BoltOil) ? damage : damage * 0.5f, 0, arm);
                    break;
            }
            if (!Arms.IsGun(arm.Kind)) return;
            MakeNoise(arm.Kind == ArmKind.Revolver ? 0.008f : 0.02f);
            run.Fluids.Ignite(x + dx, y + dy, z + dz, 1f);
        }

        /// <summary>Fire over everyone in front. Without oil there is only a little smoke.</summary>
        void Scorch(Arm arm, float damage, float x, float y, float z, float dx, float dy, float dz)
        {
            if (!run.Burn(Arms.FlameOil)) damage *= 0.25f;
            foreach (Enemy enemy in enemies)
            {
                if (enemy.Health <= 0f || !InFront(enemy, x, y, z, dx, dy, dz, Arms.FlameReach, arm.Info.Least)) continue;
                Hurt(enemy, damage, x, z, arm.Info.Push, Way.Missiles);
                Kindle(enemy, damage * 2f);
                Touch(arm, enemy, damage);
            }
            foreach (Animal animal in animals)
                if (Before(animal, x, y, z, dx, dy, dz, Arms.FlameReach, arm.Info.Least)) Strike(animal, damage, x, z);
            run.Fluids.Ignite(x + dx * 2f, y + dy * 2f, z + dz * 2f, 2f);
        }

        /// <summary>What the ore of a weapon does on top of the blow.</summary>
        void Touch(Arm arm, Enemy enemy, float damage)
        {
            if (arm.Own) return;
            switch (arm.Ore)
            {
                case Ore.Copper:
                    // Now and then lightning jumps on to the next one.
                    if (++hits % Arms.JumpEvery != 0) return;
                    Enemy next = null;
                    float near = Arms.JumpReach;
                    foreach (Enemy other in enemies)
                    {
                        if (other == enemy || other.Health <= 0f || other.Asleep) continue;
                        float far = Away(other, enemy.Body.X, enemy.Body.Y, enemy.Body.Z);
                        if (far < near) (near, next) = (far, other);
                    }
                    Note(SiegeEvent.Lightning, enemy.Body.X, enemy.MiddleY, enemy.Body.Z);
                    if (next == null)
                    {
                        Hurt(enemy, damage * Arms.JumpPart * 0.5f, enemy.Body.X, enemy.Body.Z, 0f, Way.Missiles);
                        return;
                    }
                    Hurt(next, damage * Arms.JumpPart, enemy.Body.X, enemy.Body.Z, 1f, Way.Missiles);
                    Note(SiegeEvent.Lightning, next.Body.X, next.MiddleY, next.Body.Z);
                    break;
                case Ore.Crystal: enemy.Chill = Math.Max(enemy.Chill, Arms.ChillTime); break;
                case Ore.Basalt: Kindle(enemy, damage * Arms.BurnPart); break;
            }
        }

        static void Kindle(Enemy enemy, float harm)
        {
            if (enemy.Kind == EnemyKind.Emberling) return;
            enemy.Burn = Arms.BurnTime;
            enemy.BurnHarm = Math.Max(enemy.BurnHarm, harm);
        }

        /// <summary>Goes on burning. Water puts it out.</summary>
        void Smoulder(Enemy enemy, float seconds)
        {
            if (enemy.Burn <= 0f) return;
            enemy.Burn = enemy.Body.Depth > 0.3f ? 0f : Math.Max(0f, enemy.Burn - seconds);
            if (enemy != Keeper || Act != KeeperAct.Rise) enemy.Health -= enemy.BurnHarm * seconds / run.Sturdiness;
            if (enemy.Burn <= 0f) enemy.BurnHarm = 0f;
        }

        /// <summary>Lets a disc fly back, and strike once more everyone on the way. False for all other missiles.</summary>
        static bool TurnBack(Missile m)
        {
            if (m.Kind != MissileKind.Disc) return false;
            if (m.Returns) return true;
            m.Returns = true;
            m.Struck.Clear();
            return true;
        }

        /// <summary>Leads a disc back to the hand. True when it is there.</summary>
        bool Home(Missile m, Body player, float seconds)
        {
            if (!m.Returns)
            {
                if (m.Left < 5f - DiscOut) TurnBack(m);
                return false;
            }
            float x = player.X - m.X, y = player.Y + 1.2f - m.Y, z = player.Z - m.Z, far = (float)Math.Sqrt(x * x + y * y + z * z), speed = Arms.Info(ArmKind.Boomerang).Reach * 1.15f;
            if (far < speed * seconds + 0.7f || m.Left <= seconds)
            {
                if (m.Arm is Arm arm) rests[arm.Item] = Every(arm);
                return true;
            }
            (m.SpeedX, m.SpeedY, m.SpeedZ) = (x / far * speed, y / far * speed, z / far * speed);
            return false;
        }

        /// <summary>
        /// A blow with whatever is in the hand but a weapon: weak, and better than nothing. True while there is someone
        /// before the player to hit, also when the arm still rests.
        /// </summary>
        public bool Punch(float x, float y, float z, float dx, float dy, float dz, out bool struck)
        {
            struck = false;
            if (run.State != RunState.Playing) return false;
            Enemy enemy = enemies.Find(e => e.Health > 0f && InFront(e, x, y, z, dx, dy, dz, PunchReach, 0.85f));
            Animal animal = enemy != null ? null : animals.Find(a => a.Health > 0f && Before(a, x, y, z, dx, dy, dz, PunchReach, 0.9f));
            if (enemy == null && animal == null) return false;
            Block held = run.Bag.Held;
            if (Rest(held) > 0f) return true;
            struck = true;
            Arm? arm = run.Arm;
            rests[held] = arm is Arm it ? Every(it) : PunchEvery;
            float damage = arm is Arm tool ? DamageOf(tool) : HandDamage * Force;
            if (enemy == null)
            {
                Strike(animal, damage, x, z);
                return true;
            }
            bool rock = arm?.Kind == ArmKind.Pick || arm?.Kind == ArmKind.Sledge || arm?.Kind == ArmKind.Drill;
            damage *= rock && Stony(enemy.Kind) ? PickOnStone : arm?.Kind == ArmKind.Hatchet && enemy.Kind == EnemyKind.Stump ? Arms.Chop * 1.5f : 1f;
            Hurt(enemy, damage, x, z, arm?.Info.Push ?? 4f, Way.Blade);
            if (arm is Arm with) Touch(with, enemy, damage);
            return true;
        }
    }
}
