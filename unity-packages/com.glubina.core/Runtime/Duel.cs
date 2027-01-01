using System;

namespace Glubina.Core
{
    /// <summary>The numbers of a fight man to man, for the player and for those who attack.</summary>
    public static class Duels
    {
        public const float MaxStamina = 100f, StaminaBack = 24f, StaminaWait = 1.1f, GuardedBack = 0.25f, SprintCost = 14f;
        public const float RollLength = 4.2f, RollTime = 0.55f, RollCost = 22f, SafeFrom = 0.08f, SafeTo = 0.65f;
        public const float ParryTime = 0.22f, ParryAfter = 0.18f, ParryCost = 15f, OpenTime = 2f, OpenWeakness = 1.6f;
        /// <summary>What a raised weapon keeps off, and how much of the weight of a blow it costs to hold it up.</summary>
        public const float GuardKeeps = 0.7f, GuardCost = 0.5f, BrokenTime = 0.9f, FrontOf = 0.25f;
        /// <summary>A heavier weapon takes more strength and shakes more, by the seconds it takes from blow to blow.</summary>
        const float CostASecond = 20f, WeightASecond = 45f;
        /// <summary>A shaken enemy, and how long it remembers the blows before.</summary>
        public const float ReelTime = 0.6f, PoiseBack = 3f;
        public const float LockReach = 14f, LockLost = 17.5f, LockUnseen = 2f;
        const float WeightOfHarm = 2.5f;

        public static float Cost(Arm arm) => arm.Group == ArmGroup.Melee ? CostASecond * arm.Info.Every : 0f;
        public static float Weight(Arm arm) => WeightASecond * arm.Info.Every * (arm.Kind == ArmKind.Mace ? 1.5f : 1f);
        /// <summary>How heavy a blow of an enemy is for whoever holds it off.</summary>
        public static float Weight(float harm) => harm * WeightOfHarm;
        /// <summary>How much an enemy takes before it reels.</summary>
        public static float Poise(EnemyKind kind) => 20f + EnemyInfo.Of(kind).Health * 0.75f;

        /// <summary>Seconds for which a blow is drawn back, for all to see, before it falls. 0 for those who do not strike by hand.</summary>
        public static float Wind(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.Crawler:
                case EnemyKind.Wolf: return 0.45f;
                case EnemyKind.Shade:
                case EnemyKind.Emberling: return 0.5f;
                case EnemyKind.Boar:
                case EnemyKind.Scorpion: return 0.55f;
                case EnemyKind.Bogling:
                case EnemyKind.Sporeling:
                case EnemyKind.Shardling: return 0.55f;
                case EnemyKind.Snapper:
                case EnemyKind.Shellback: return 0.6f;
                case EnemyKind.Stump: return 0.8f;
                case EnemyKind.Brute: return 0.85f;
                // He has blows of his own, see Skeleton.cs; this one is only for what stands in his way.
                case EnemyKind.Skeleton: return 0.6f;
                default: return 0f;
            }
        }
    }

    // A fight man to man: strength, rolling, guarding, parrying, poise, and the one who is watched.
    public sealed partial class Siege
    {
        float sinceSpent = Duels.StaminaWait, rollLeft, parryLeft, parryRest, unseen, guardX, guardZ = 1f;

        /// <summary>Strength for blows, rolls and holding off, up to <see cref="Duels.MaxStamina"/>.</summary>
        public float Stamina { get; private set; } = Duels.MaxStamina;
        public bool Rolling => rollLeft > 0f;
        /// <summary>0..1, how far the roll has come.</summary>
        public float RollPart => Rolling ? 1f - rollLeft / Duels.RollTime : 0f;
        /// <summary>The way of the roll, in blocks per second.</summary>
        public float RollX { get; private set; }
        public float RollZ { get; private set; }
        /// <summary>In the middle of a roll nothing hits.</summary>
        public bool Untouchable => Rolling && RollPart >= Duels.SafeFrom && RollPart <= Duels.SafeTo;
        public bool Guarding { get; private set; }
        public bool Parrying => parryLeft > 0f;
        /// <summary>Seconds until the player, whose guard was broken, can do anything but walk.</summary>
        public float Reeling { get; private set; }
        /// <summary>The enemy that the player keeps in view, or null.</summary>
        public Enemy Locked { get; private set; }

        bool Spend(float cost)
        {
            if (cost <= 0f) return true;
            if (Stamina <= 0f) return false;
            Stamina = Math.Max(0f, Stamina - cost);
            sinceSpent = 0f;
            return true;
        }

        /// <summary>Free to roll, guard, parry or strike.</summary>
        public bool Able => run.State == RunState.Playing && !Rolling && Reeling <= 0f && parryRest <= 0f && Riding == null;

        /// <summary>Whether a blow begun now would fall.</summary>
        public bool Fit => Able && (Stamina > 0f || Duels.Cost(Armed) <= 0f);

        /// <summary>Rolls along a direction on the ground. Whoever moves the body takes its speed from RollX and RollZ.</summary>
        public bool Roll(Body player, float x, float z)
        {
            float length = (float)Math.Sqrt(x * x + z * z);
            if (!Able || Bound > 0f || !player.Grounded || player.Swimming || length < 0.01f || !Spend(Duels.RollCost)) return false;
            Guarding = false;
            rollLeft = Duels.RollTime;
            RollX = x / length * Duels.RollLength / Duels.RollTime;
            RollZ = z / length * Duels.RollLength / Duels.RollTime;
            Note(SiegeEvent.Rolls, player.Feet);
            return true;
        }

        /// <summary>Call every frame: whether the weapon is held up, and where the player looks.</summary>
        public void Guard(bool up, float x, float z)
        {
            (guardX, guardZ) = Unit(x, z);
            Guarding = up && Able && Stamina > 0f;
        }

        /// <summary>A short push against a blow that is just falling.</summary>
        public bool Parry(float x, float z)
        {
            if (!Able || !Spend(Duels.ParryCost)) return false;
            (guardX, guardZ) = Unit(x, z);
            Guarding = false;
            parryLeft = Duels.ParryTime;
            parryRest = Duels.ParryTime + Duels.ParryAfter;
            return true;
        }

        static (float, float) Unit(float x, float z)
        {
            float length = Math.Max(0.001f, (float)Math.Sqrt(x * x + z * z));
            return (x / length, z / length);
        }

        /// <summary>Running takes strength only in a fight. False when there is none left.</summary>
        public bool Sprint(Body player, float seconds) => !Threatened(player) || Spend(Duels.SprintCost * seconds);

        /// <summary>Whether somebody near means harm.</summary>
        public bool Threatened(Body player) => enemies.Exists(e => e.Health > 0f && !e.Asleep && Away(e, player.X, player.Y, player.Z) < Duels.LockReach);

        /// <summary>
        /// What is left of a blow after rolling, parrying and guarding, from 0 to 1. By is the one who strikes with his own hand,
        /// null when something flies.
        /// </summary>
        float Meet(float harm, float fromX, float fromZ, Body player, Enemy by)
        {
            if (Untouchable)
            {
                Note(SiegeEvent.Dodges, player.X, player.Y + 1f, player.Z);
                return 0f;
            }
            float x = fromX - player.X, z = fromZ - player.Z;
            if (x * guardX + z * guardZ <= Duels.FrontOf * (float)Math.Sqrt(x * x + z * z)) return 1f;
            if (Parrying && by != Keeper)
            {
                if (by != null) Reel(by, Duels.OpenTime, true);
                Note(SiegeEvent.Parries, player.X + guardX * 0.6f, player.Y + 1.2f, player.Z + guardZ * 0.6f);
                return 0f;
            }
            if (!Guarding) return 1f;
            float weight = Duels.Weight(harm) * Duels.GuardCost;
            if (Stamina >= weight)
            {
                Spend(weight);
                Note(SiegeEvent.Guards, player.X + guardX * 0.6f, player.Y + 1.2f, player.Z + guardZ * 0.6f);
                return 1f - Duels.GuardKeeps;
            }
            Stamina = sinceSpent = 0f;
            Guarding = false;
            Reeling = Duels.BrokenTime;
            Note(SiegeEvent.GuardBreaks, player.X, player.Y + 1.2f, player.Z);
            return 1f;
        }

        /// <summary>The weight of a blow adds up until an enemy reels and whatever it was about to do comes to nothing.</summary>
        void Shake(Enemy enemy, float weight)
        {
            if (enemy == Keeper || enemy.Reel > 0f || enemy.Health <= 0f) return;
            enemy.Shaken += weight;
            enemy.Steady = Duels.PoiseBack;
            if (enemy.Shaken >= Duels.Poise(enemy.Kind)) Reel(enemy, Duels.ReelTime, false);
        }

        void Reel(Enemy enemy, float seconds, bool open)
        {
            enemy.Reel = seconds;
            enemy.Open = open;
            enemy.Shaken = enemy.Windup = enemy.Charge = enemy.Paw = enemy.Tongue = 0f;
            enemy.Diving = false;
            enemy.Stroke = enemy.Next = 0;
            enemy.StrokeTime = 0f;
            // A blow that came to nothing does not look like one that has just fallen.
            enemy.Rest = Math.Min(enemy.Rest, (enemy.Info.Every - Duels.Wind(enemy.Kind)) * 0.6f);
            Note(SiegeEvent.EnemyReels, enemy.Body.X, enemy.MiddleY, enemy.Body.Z);
        }

        /// <summary>True while an enemy reels and can do nothing.</summary>
        bool Reels(Enemy enemy, float seconds)
        {
            enemy.Steady -= seconds;
            if (enemy.Steady <= 0f) enemy.Shaken = 0f;
            if (enemy.Reel <= 0f) return false;
            enemy.Reel -= seconds;
            enemy.Idle = 0f;
            if (enemy.Reel <= 0f) enemy.Open = false;
            enemy.Body.Step(enemy.PushX, enemy.PushZ, enemy.Body.Swimming, seconds);
            return true;
        }

        /// <summary>Draws back for a blow.</summary>
        static void DrawBack(Enemy enemy)
        {
            enemy.Windup = Duels.Wind(enemy.Kind);
            enemy.Rest = enemy.Info.Every;
        }

        /// <summary>Warns once of a charge or a dive that will strike home in so many seconds.</summary>
        void Foretell(Enemy enemy, float due)
        {
            if (enemy.Coming || due > Stroke.Flash) return;
            enemy.Coming = true;
            Body body = enemy.Body;
            Note(SiegeEvent.BladeFlashes, body.X + enemy.FaceX * 0.3f, body.Y + body.Height + 0.3f, body.Z + enemy.FaceZ * 0.3f);
        }

        /// <summary>True while a blow is drawn back. Shortly before it falls its aim is set, so stepping aside late works.</summary>
        bool Winds(Enemy enemy, Body player, float pace, float seconds)
        {
            if (enemy.Windup <= 0f) return false;
            EnemyInfo info = enemy.Info;
            Body body = enemy.Body;
            enemy.Idle = 0f;
            if (enemy.Windup > Stroke.Flash && enemy.Windup - seconds * pace <= Stroke.Flash)
                Note(SiegeEvent.BladeFlashes, body.X + enemy.FaceX * 0.3f, body.Y + body.Height + 0.3f, body.Z + enemy.FaceZ * 0.3f);
            enemy.Windup -= seconds * pace;
            float x = player.X - body.X, z = player.Z - body.Z, away = (float)Math.Sqrt(x * x + z * z);
            if (enemy.Windup > 0.12f) Face(enemy, x, z);
            float speed = away > info.HalfWidth + 0.7f ? info.Speed * 0.5f * pace : 0f;
            body.Step(enemy.FaceX * speed + enemy.PushX, enemy.FaceZ * speed + enemy.PushZ, body.Swimming, seconds);
            if (enemy.Windup > 0f) return true;
            enemy.Windup = 0f;
            enemy.Rest = info.Every - Duels.Wind(enemy.Kind);
            Note(SiegeEvent.BladeFalls, body.X + enemy.FaceX * 0.6f, enemy.MiddleY, body.Z + enemy.FaceZ * 0.6f);
            bool meets = away < info.Reach + 0.25f && Math.Abs(player.Y - body.Y) < 1.8f && x * enemy.FaceX + z * enemy.FaceZ >= 0.4f * away
                && Clear(enemy, player.X, player.Y + 1f, player.Z);
            if (meets) Smite(enemy, player);
            return true;
        }

        /// <summary>Keeps the enemy in view that is nearest to where the player looks, or lets go of it. True when there is one.</summary>
        public bool Lock(float x, float y, float z, float dx, float dy, float dz)
        {
            if (Locked != null)
            {
                Locked = null;
                return false;
            }
            float best = float.MaxValue;
            foreach (Enemy enemy in enemies)
            {
                if (enemy.Health <= 0f || (enemy.Asleep && Hides(enemy.Kind)) || !InFront(enemy, x, y, z, dx, dy, dz, Duels.LockReach, 0.5f)) continue;
                float ex = enemy.Body.X - x, ey = enemy.MiddleY - y, ez = enemy.Body.Z - z, away = Math.Max(0.1f, (float)Math.Sqrt(ex * ex + ey * ey + ez * ez));
                // Aside counts more than far.
                float worth = away * (2f - (ex * dx + ey * dy + ez * dz) / away * 1.5f);
                if (worth < best) (best, Locked) = (worth, enemy);
            }
            unseen = 0f;
            return Locked != null;
        }

        void PassDuel(Body player, float seconds)
        {
            sinceSpent += seconds;
            if (sinceSpent > Duels.StaminaWait) Stamina = Math.Min(Duels.MaxStamina, Stamina + Duels.StaminaBack * (Guarding ? Duels.GuardedBack : 1f) * seconds);
            rollLeft = Riding != null ? 0f : Math.Max(0f, rollLeft - seconds);
            if (!Rolling) RollX = RollZ = 0f;
            parryLeft = Math.Max(0f, parryLeft - seconds);
            parryRest = Math.Max(0f, parryRest - seconds);
            Reeling = Math.Max(0f, Reeling - seconds);
            if (Locked == null) return;
            unseen = Free(player.X, player.Y + Body.EyeHeight, player.Z, Locked.Body.X, Locked.MiddleY, Locked.Body.Z) ? 0f : unseen + seconds;
            if (Locked.Health <= 0f || unseen > Duels.LockUnseen || !enemies.Contains(Locked) || Away(Locked, player.X, player.Y, player.Z) > Duels.LockLost) Locked = null;
        }

        void RestFromDuel()
        {
            Stamina = Duels.MaxStamina;
            rollLeft = parryLeft = parryRest = Reeling = RollX = RollZ = 0f;
            Guarding = false;
            Locked = null;
        }
    }
}
