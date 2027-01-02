using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    public enum EnemyKind : byte { Crawler, Spitter, Brute, Keeper, Flyer, Blaster, Shade, Scout, Boar, Stump, Hornet, Wolf, Golem, Scorpion, Bogling, Snapper, Shellback, Sporeling, Shardling, Frostling, Emberling, Skeleton }
    public enum SiegeEvent { Begins, Ends, Fades, Prowlers, EnemyHurt, EnemyDies, EnemyStrikes, Spit, WallHit, WallBreaks, Recalled, ArrowHits, BoltHits, Blast,
        KeeperWakes, KeeperWarns, KeeperSlams, KeeperRoars, KeeperSleeps, KeeperDies,
        BombHits, ChargeHits,
        SiteHeard, HelperShoots, AmbushBeaten, AmbushFades,
        Pricks, TrapBreaks, TurretBreaks, KegHisses, KegBlows,
        FlyerDives, BlasterFizzes, BlasterBlows,
        TorchDrowns, ShadeRises, ShadeDies,
        DeepStirs, DeepTurns, CaveOpens,
        SettlerDigs, SettlerBrings, SettlerCooks, SettlerLights, SettlersHungry,
        LampTurnsBlue, GasBlows, GasBehind, WaterBehind,
        ShieldHit, ShieldBreaks, TurretHurt, ScoutComes, ScoutHasSeen, ScoutFlees, ScoutReports, ScoutDies,
        LeverTurns, PlateDown, DoorOpens, DoorCloses, HatchOpens, HatchCloses, SpikesRise, SpikesHide, CartPut, CartTaken, CartStops, CartRams,
        AnimalHurt, AnimalDies,
        NativeWakes, BoarPaws, BoarCrashes, TongueCatches, SporesFly, ShellHit, ShardsFly,
        RuinFound, MapFound, RelicTaken,
        Lightning,
        Rolls, Dodges, Guards, GuardBreaks, Parries, EnemyReels, BladeFlashes, BladeFalls,
        SettlerReaps, SettlerWaters, SettlerSows }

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
            new EnemyInfo(95f, 18f, 1.8f, 1.9f, 1.6f, 4f, 0.42f, 1.9f),  // Brute
            new EnemyInfo(2800f, 0f, 2.7f, 0f, 1f, 0f, 0.85f, 3.3f),    // Keeper, see Keeper.cs for his blows
            new EnemyInfo(14f, 5f, 4.2f, 1.3f, 1.5f, 0.6f, 0.32f, 0.6f), // Flyer, see Foes.cs
            new EnemyInfo(20f, 0f, 3.7f, 1.5f, 1f, 0f, 0.3f, 1.2f),     // Blaster
            new EnemyInfo(20f, 6f, 3.6f, 1.5f, 1.1f, 0.5f, 0.3f, 1.5f),  // Shade, see Weather.cs
            new EnemyInfo(26f, 0f, 5.2f, 0f, 1f, 0.8f, 0.3f, 1.3f),     // Scout, see Horde.cs
            // The natives, see Natives.cs
            new EnemyInfo(42f, 11f, 2.8f, 1.7f, 1.4f, 1.5f, 0.42f, 1.1f),  // Boar
            new EnemyInfo(60f, 14f, 1.9f, 1.9f, 1.5f, 2f, 0.42f, 1.7f),    // Stump
            new EnemyInfo(16f, 5f, 4.8f, 1.3f, 1.4f, 0.4f, 0.32f, 0.7f),   // Hornet
            new EnemyInfo(26f, 8f, 4.8f, 1.6f, 1f, 0.8f, 0.34f, 1f),       // Wolf
            new EnemyInfo(80f, 14f, 1.6f, 14f, 3.4f, 3f, 0.46f, 1.9f),     // Golem
            new EnemyInfo(34f, 7f, 3.5f, 1.8f, 1.5f, 1f, 0.42f, 0.8f),     // Scorpion
            new EnemyInfo(36f, 9f, 2.6f, 1.6f, 1.3f, 0.8f, 0.36f, 1.2f),   // Bogling
            new EnemyInfo(48f, 11f, 0f, 3.4f, 1.8f, 0f, 0.4f, 1.6f),       // Snapper
            new EnemyInfo(50f, 10f, 2.2f, 1.7f, 1.5f, 1.5f, 0.46f, 1f),    // Shellback
            new EnemyInfo(30f, 4f, 2.4f, 1.5f, 1.6f, 0.8f, 0.32f, 1.4f),   // Sporeling
            new EnemyInfo(32f, 9f, 2.8f, 1.6f, 1.3f, 1.2f, 0.34f, 1.4f),   // Shardling
            new EnemyInfo(28f, 7f, 2.4f, 11f, 2.6f, 0.8f, 0.3f, 1.4f),     // Frostling
            new EnemyInfo(26f, 6f, 3f, 1.5f, 1.2f, 0.8f, 0.34f, 0.8f),     // Emberling
            new EnemyInfo(75f, 16f, 2.6f, 2.2f, 1.5f, 1.5f, 0.3f, 1.9f)    // Skeleton, see Skeleton.cs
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
        /// <summary>Seconds of slowness left from frost.</summary>
        public float Chill { get; internal set; }
        /// <summary>Seconds left on fire.</summary>
        public float Burn { get; internal set; }
        internal float BurnHarm;
        internal float Rest, PushX, PushZ, Stuck, LastX, LastZ, Idle, Pricked, Rammed;
        /// <summary>Belongs to the hall of the Heart: hunts the player and does not count in a siege.</summary>
        public bool Guard { get; internal set; }
        /// <summary>A flyer on its way down to strike.</summary>
        public bool Diving { get; internal set; }
        /// <summary>Seconds until a blaster goes off, or null.</summary>
        public float? Fuse { get; internal set; }
        internal bool Blown;
        /// <summary>A shade in the light: it is dying away.</summary>
        public bool Burnt { get; internal set; }
        /// <summary>Which way a flyer circles, 1 or -1.</summary>
        internal float Turns = 1f;
        /// <summary>Called by a cursed chest.</summary>
        public bool Ambush { get; internal set; }
        /// <summary>Came to a noise: not a part of a horde, and gives up when left behind.</summary>
        public bool Prowls { get; internal set; }
        internal bool Gone;
        /// <summary>Lives in its land, see Natives.cs. Asleep it has not noticed the player, or lies in wait.</summary>
        public bool Wild { get; internal set; }
        public bool Asleep { get; internal set; }
        /// <summary>Seconds left: a boar pawing the ground, running, and dazed by a wall; a tongue that has caught the player.</summary>
        public float Paw { get; internal set; }
        public float Charge { get; internal set; }
        /// <summary>A charge or a dive that is about to strike home. It stays so until the run or the dive is over.</summary>
        internal bool Coming;
        /// <summary>The last moment before a blow, drawn back or brought along at a run or from the air: now is the time to answer.</summary>
        public bool Flashes => (Windup > 0f && Windup <= Core.Stroke.Flash) || (Coming && (Diving || Paw > 0f || Charge > 0f));
        public float Daze { get; internal set; }
        public float Tongue { get; internal set; }
        internal float Wait, Calm, Lost, Mind, Aside;
        internal bool Still;
        /// <summary>What a shield can still take, 0 without one. It covers the front against arrows and bolts.</summary>
        public float Shield { get; internal set; }
        /// <summary>A spitter that shoots at turrets and kegs.</summary>
        internal bool Marks;
        /// <summary>A scout on the run, and for how long it has watched.</summary>
        public bool Flees { get; internal set; }
        public float Watch { get; internal set; }
        internal float Age;
        internal int Nearest = int.MaxValue;
        /// <summary>The step being made. It is kept until there is ground right below.</summary>
        internal Cell? Goal;

        /// <summary>Seconds until a blow that is drawn back falls.</summary>
        public float Windup { get; internal set; }
        /// <summary>Seconds left of reeling, and whether that came from a parry: then every blow counts for more.</summary>
        public float Reel { get; internal set; }
        public bool Open { get; internal set; }
        internal float Shaken, Steady;
        /// <summary>The blow of a swordsman that is going on, or 0, and the seconds since it began. See <see cref="Core.Stroke"/>.</summary>
        public int Stroke { get; internal set; }
        public float StrokeTime { get; internal set; }
        internal int Next, Last, Alike;
        internal bool Follows;

        /// <summary>1 right after a blow, falling to 0 when ready for the next.</summary>
        public float Swing => Windup > 0f ? 0f : Math.Max(0f, Math.Min(1f, Rest / (Info.Every - Duels.Wind(Kind))));
        public EnemyInfo Info => EnemyInfo.Of(Kind);
        public float MiddleY => Body.Y + Body.Height * 0.55f;

        internal Enemy(EnemyKind kind, Body body)
        {
            Kind = kind;
            Body = body;
            body.Climbs = false;
            Health = Info.Health;
        }
    }

    public sealed class Shot
    {
        public float X, Y, Z, SpeedX, SpeedY, SpeedZ, Damage, Left;
        /// <summary>A rock of the Keeper rather than spittle.</summary>
        public bool Rock;
        /// <summary>A cold stone thrown by a golem.</summary>
        public bool Boulder;
        /// <summary>A lump of ice that makes slow, or a splinter of crystal.</summary>
        public bool Frost, Shard;
        /// <summary>Drops straight down, so its place can be shown.</summary>
        public bool Falls;
        /// <summary>Meant for a turret or a keg.</summary>
        internal bool Marked;
    }

    public enum MissileKind { Arrow, FireArrow, Bolt, Spark, Bomb, Charge, Pebble, Knife, Javelin, Disc, Bullet, Pellet, Shell }

    /// <summary>Something the player has shot.</summary>
    public sealed class Missile
    {
        public MissileKind Kind;
        public float X, Y, Z, SpeedX, SpeedY, SpeedZ;
        internal float Damage, Left = 5f;
        internal int Pierce;
        /// <summary>Shot by a turret or a settler.</summary>
        internal bool Helped;
        /// <summary>What it was shot with.</summary>
        public Arm? Arm { get; internal set; }
        /// <summary>Comes back to the hand.</summary>
        public bool Returns { get; internal set; }
        internal float Push = 2.5f;
        internal readonly HashSet<Enemy> Struck = new HashSet<Enemy>();
    }

    /// <summary>The hostile side of the land: days, hordes that hunt the player wherever that is, and the player's blows.</summary>
    public sealed partial class Siege
    {
        public const float DayLength = 240f;
        public const int DaysPerWave = 4;
        public const float SwordReach = 3.1f, SwordEvery = 0.45f;
        public const float SlamReach = 4.5f, SlamDamage = 14f;
        public const float BowEvery = 0.7f, ArrowSpeed = 34f, FireReach = 3.2f;
        public const float StaffEvery = 0.56f, BoltSpeed = 20f, BoltReach = 1.7f, BoltOil = 0.5f;
        public const float HammerEvery = 1.05f, CrossbowEvery = 1.6f, BoltArrowSpeed = 48f, WandEvery = 0.26f, SparkReach = 0.9f, SparkOil = 0.2f;
        public const float BombEvery = 1.05f, BombSpeed = 19f, BombReach = 2.4f, ShellReach = 3.1f, ChargeReach = 4f, QuarryReach = 2.3f;
        // A charge never digs this close to the Hearth.
        const float SafeCamp = 6f;
        public const float FrostReach = 7f, FrostTime = 4f;
        public const float SpecialEvery = 9f;
        const float ArrowGravity = 9f, ShootAway = 45f;
        public const float RecallTime = 3f;
        const float SpawnAway = 34f, WarmReach = 4f, Notice = 8f, ShotGravity = 9f, Patience = 15f;

        readonly Run run;
        readonly World world;
        readonly Paths paths;
        readonly List<Enemy> enemies = new List<Enemy>();
        readonly List<Shot> shots = new List<Shot>();
        readonly List<Missile> missiles = new List<Missile>();
        readonly List<EnemyKind> coming = new List<EnemyKind>();
        readonly Dictionary<Cell, float> wallDamage = new Dictionary<Cell, float>();
        readonly List<(SiegeEvent what, float x, float y, float z)> events = new List<(SiegeEvent, float, float, float)>();
        Random random;
        float tick, nextSpawn, specialRest, recall, hurtBefore;
        Cell? marker;
        Biome landNow = Biome.Rock;

        public float Clock { get; private set; }
        public bool Attacked { get; private set; }
        /// <summary>Hordes beaten so far. Each one makes the next stronger.</summary>
        public int Beaten { get; private set; }
        public IReadOnlyList<Enemy> Enemies => enemies;
        public IReadOnlyList<Shot> Shots => shots;
        public IReadOnlyList<Missile> Missiles => missiles;
        /// <summary>Perks earned but not picked yet.</summary>
        public int Owed => Beaten + run.Has(Unlock.Gift) + run.Bonus - run.PerksTaken;
        public int Left
        {
            get
            {
                int left = coming.Count;
                foreach (Enemy enemy in enemies)
                    if (!enemy.Guard && !enemy.Prowls) left++;
                return left;
            }
        }
        public int Day => 1 + (int)(Clock / DayLength);
        public float UntilSiege => (Passed * DaysPerWave + DaysPerWave - 1) * DayLength - Clock;
        /// <summary>What happened during the last tick or blow, with the place. Cleared by the next tick.</summary>
        public IReadOnlyList<(SiegeEvent what, float x, float y, float z)> Events => events;
        /// <summary>Seconds until the special blow is ready.</summary>
        public float SpecialRest => specialRest;
        /// <summary>How much of the rest is over, from 0 to 1.</summary>
        public float SpecialReady => Math.Max(0f, 1f - specialRest / (SpecialEvery * run.Less(Perk.Focus, 0.2f)));
        /// <summary>0..1 while the horn is being blown.</summary>
        public float Recalling => recall / RecallTime;
        public bool CanReturn => marker.HasValue && !Attacked && world.HasHearth;

        /// <summary>1 at noon, low at night and during a siege.</summary>
        public float Sun
        {
            get
            {
                if (Attacked) return 0.16f;
                float hour = Clock / DayLength % 1f;
                float dusk = Math.Max(0f, Math.Min(1f, (hour - 0.6f) / 0.1f));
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
            world.Anchors = Anchors;
            FindTraps();
            FindRuins();
            FindMachines();
            WatchTorches();
            WatchFluids();
            WatchLand();
            prey = Generator.SpawnCell(world);
        }

        public static float WeaponDamage(int tier, Hero hero = Hero.Warrior, bool second = false)
        {
            if (second)
            {
                switch (hero)
                {
                    case Hero.Archer: return tier == 0 ? 30f : tier == 1 ? 46f : 68f;
                    case Hero.Mage: return tier == 0 ? 5f : tier == 1 ? 8.5f : 13.5f;
                    default: return tier == 0 ? 24f : tier == 1 ? 40f : 62f;
                }
            }
            switch (hero)
            {
                case Hero.Sapper: return tier == 0 ? 16f : tier == 1 ? 27f : 45f;
                case Hero.Archer: return tier == 0 ? 12f : tier == 1 ? 19f : 28f;
                case Hero.Mage: return tier == 0 ? 11f : tier == 1 ? 18f : 29f;
                default: return tier == 0 ? 10f : tier == 1 ? 17f : 27f;
            }
        }

        float Force => run.More(Perk.Strength, 0.2f) * (run.Has(Relic.Brand) ? Relics.Edge : 1f);
        float Blade => SwordReach + 0.7f * run.Has(Perk.LongBlade);

        /// <summary>Who comes in a wave, counted from 1.</summary>
        public static List<EnemyKind> Wave(int number)
        {
            var wave = new List<EnemyKind>();
            // The newcomers take the places of crawlers, so a siege gets more varied and not just longer.
            int flyers = number > 1 ? number : 0, blasters = Math.Max(0, number - 2);
            for (int i = 0; i < 4 + number * 3 - flyers - 2 * blasters; i++) wave.Add(EnemyKind.Crawler);
            for (int i = 0; i < (number - 1) * 2; i++) wave.Add(EnemyKind.Spitter);
            for (int i = 0; i < number / 2 + (number > 2 ? 1 : 0); i++) wave.Add(EnemyKind.Brute);
            for (int i = 0; i < flyers; i++) wave.Add(EnemyKind.Flyer);
            for (int i = 0; i < blasters; i++) wave.Add(EnemyKind.Blaster);
            return wave;
        }

        /// <summary>Starts the next siege now. Also what the clock does by itself.</summary>
        public void Begin()
        {
            if (Attacked) return;
            Clock = (Passed * DaysPerWave + DaysPerWave - 1) * DayLength;
            Attacked = true;
            recall = 0f;
            coming.AddRange(Wave(Beaten + 1));
            Prepare(coming);
            // The first horde is a plain one.
            if (world.Endless && Beaten > 0) Join(coming, landNow, 3);
            for (int i = coming.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (coming[i], coming[j]) = (coming[j], coming[i]);
            }
            nextSpawn = 6f;
            Note(SiegeEvent.Begins, prey);
        }

        void Finish()
        {
            Learn();
            Beaten++;
            Depart(true);
        }

        void Depart(bool beaten)
        {
            Attacked = false;
            Passed++;
            Clock = Passed * DaysPerWave * DayLength;
            wallDamage.Clear();
            shots.Clear();
            Note(beaten ? SiegeEvent.Ends : SiegeEvent.Fades, prey);
        }

        void Note(SiegeEvent what, Cell c) => Note(what, c.X + 0.5f, c.Y + 0.5f, c.Z + 0.5f);
        void Note(SiegeEvent what, float x, float y, float z) => events.Add((what, x, y, z));

        public void Tick(float seconds, Body player)
        {
            events.Clear();
            tick = seconds;
            if (run.State != RunState.Playing) return;
            RestArms(seconds);
            PassDuel(player, seconds);
            specialRest = Math.Max(0f, specialRest - seconds);
            Soar(player, seconds);
            if (Training)
            {
                prey = player.Feet;
                Ail(player, seconds);
            }
            else LiveAll(player, seconds);

            if (Training)
            {
                if (enemies.Count == 0 && shots.Count == 0) return;
            }
            else if (!Attacked)
            {
                if (Keeper == null) Clock += seconds;
                if (UntilSiege <= 0f)
                {
                    landNow = LandOf(player);
                    Begin();
                }
                SendScout(player);
                if (run.ByFire) run.Rest(4f * seconds, 25f * seconds);
                if (enemies.Count == 0 && shots.Count == 0) return;
            }
            else
            {
                nextSpawn -= seconds;
                if (coming.Count > 0 && nextSpawn <= 0f) Spawn(player);
            }
            if (enemies.Exists(e => !e.Guard)) paths.Work(prey, 1500);
            foreach (Enemy enemy in enemies)
            {
                enemy.Chill = Math.Max(0f, enemy.Chill - seconds);
                Smoulder(enemy, seconds);
                if (enemy == Keeper) Fight(enemy, player, seconds);
                else MoveOne(enemy, player, seconds);
            }
            enemies.AddRange(called);
            called.Clear();
            Separate();
            Fly(player, seconds);
            if (Keeper != null && Keeper.Health <= 0f) KeeperDies();
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                if (enemies[i].Gone)
                {
                    enemies.RemoveAt(i);
                    continue;
                }
                if (enemies[i].Health > 0f) continue;
                Enemy dead = enemies[i];
                if (dead.Kind == EnemyKind.Blaster && !dead.Blown) BlowUp(dead, player, false);
                bool shade = dead.Kind == EnemyKind.Shade;
                if (dead.Kind == EnemyKind.Scout) ScoutDies(dead);
                // Its ember is worth something, but only to whoever earned it.
                if (shade && !dead.Burnt) run.Give(Block.Coal, 1);
                Note(shade ? SiegeEvent.ShadeDies : SiegeEvent.EnemyDies, dead.Body.X, dead.MiddleY, dead.Body.Z);
                Perish(dead);
                enemies.RemoveAt(i);
            }
            CheckAmbush();
            if (Attacked && Left == 0) Finish();
        }

        /// <summary>Everything in the land that is not a fight.</summary>
        void LiveAll(Body player, float seconds)
        {
            LiveOn(player, seconds);
            LiveAround(player, seconds);
            LiveBelow(player, seconds);
            LiveNear(player, seconds);
            WatchHeart(player);
            WatchSites(player);
            WatchRuins(player, seconds);
            Help(seconds);
            Work(player, seconds);
            WorkTraps(player, seconds);
            PassWeather(player, seconds);
            PassFluids(player, seconds);
            world.Towns?.Tick(seconds, player, this);
        }

        bool Near(Body body, float reach)
        {
            if (!world.HasHearth) return false;
            float x = body.X - world.Hearth.X - 0.5f, y = body.Y - world.Hearth.Y, z = body.Z - world.Hearth.Z - 0.5f;
            return x * x + y * y + z * z < reach * reach;
        }

        void Spawn(Body player)
        {
            EnemyKind kind = coming[coming.Count - 1];
            coming.RemoveAt(coming.Count - 1);
            nextSpawn = Math.Max(0.6f, 3f - Beaten * 0.3f) * (0.6f + 0.8f * (float)random.NextDouble());
            // Each horde comes from a few sides, so walls and traps can be aimed.
            int sides = Math.Min(4, 1 + Beaten);
            Arm(Arrive(kind, player, world.Heart.GetHashCode() % 628 / 100.0 + Passed * 2.1 + random.Next(sides) * Math.PI * 2 / sides + (random.NextDouble() - 0.5) * 0.7));
        }

        const float Wedged = 0.8f;

        void MoveOne(Enemy enemy, Body player, float seconds)
        {
            if (enemy.Health <= 0f) return;
            EnemyInfo info = enemy.Info;
            Body body = enemy.Body;
            float pace = enemy.Chill > 0f ? 0.4f : 1f;
            enemy.Rest -= seconds * pace;
            enemy.Hurt = Math.Max(0f, enemy.Hurt - seconds);
            float fade = (float)Math.Exp(-seconds * 5f);
            enemy.PushX *= fade;
            enemy.PushZ *= fade;
            if (enemy.Wild && Rests(enemy, player, seconds)) return;
            if (Flies(enemy.Kind))
            {
                if (!Reels(enemy, seconds)) Swoop(enemy, player, pace, seconds);
                return;
            }
            if (enemy.Kind == EnemyKind.Scout)
            {
                Spy(enemy, player, seconds);
                return;
            }
            if (enemy.Fuse != null)
            {
                // Frost also slows the fuse.
                enemy.Fuse -= seconds * pace * (Weather == Weather.Rain && Outside(body.Feet) ? WetFuse : 1f);
                if (enemy.Fuse <= 0f) BlowUp(enemy, player, true);
                else body.Step(enemy.PushX, enemy.PushZ, false, seconds);
                return;
            }

            if (Reels(enemy, seconds) || (enemy.Kind != EnemyKind.Skeleton && Winds(enemy, player, pace, seconds))) return;

            float px = player.X - body.X, pz = player.Z - body.Z, py = player.Y - body.Y;
            float toPlayer = (float)Math.Sqrt(px * px + pz * pz);
            // Whoever has been left behind catches up by a way of its own.
            if (!enemy.Guard && px * px + pz * pz + py * py > SeekReach * SeekReach)
            {
                Rejoin(enemy, player);
                return;
            }
            bool fog = Weather == Weather.Fog && Outside(body.Feet);
            float notice = fog ? FogNotice : Notice, reach = fog && info.Reach > 5f ? info.Reach * FogReach : info.Reach;
            bool sees = toPlayer < Math.Max(notice, reach) && Math.Abs(py) < 6f && Clear(enemy, player.X, player.Y + 1f, player.Z);

            if (enemy.Kind == EnemyKind.Skeleton && Fence(enemy, player, sees, pace, seconds)) return;
            if (IsNative(enemy.Kind) && Trick(enemy, player, px, py, pz, toPlayer, sees, pace, seconds))
            {
                enemy.Idle = 0f;
                return;
            }

            float goX = 0f, goZ = 0f;
            bool jump = false;
            enemy.Idle += seconds;
            bool hunting = true;
            if (enemy.Marks && Snipes(enemy, toPlayer, info.Reach * (fog ? FogReach : 1f))) hunting = true;
            else if (sees && toPlayer < reach && (info.Reach > 5f || Math.Abs(py) < 1.8f))
            {
                Face(enemy, px, pz);
                if (enemy.Kind == EnemyKind.Blaster)
                {
                    // Wet powder does not burn.
                    if (body.Depth < 0.6f) LightFuse(enemy);
                }
                else if (enemy.Rest <= 0f)
                {
                    enemy.Rest = info.Every;
                    if (info.Reach > 5f) Spit(enemy, player.X, player.Y + 1.1f, player.Z);
                    else DrawBack(enemy);
                }
            }
            else if (enemy.Wild)
            {
                Chase(enemy, player, px, pz, toPlayer, pace, seconds);
                return;
            }
            else if (enemy.Guard || (sees && enemy.Stuck < Wedged && Math.Abs(py) < 1.5f && toPlayer < notice && !Pricks(enemy, px, pz, toPlayer)))
            {
                Face(enemy, px, pz);
                goX = px / Math.Max(0.1f, toPlayer);
                goZ = pz / Math.Max(0.1f, toPlayer);
                jump = Blocked(enemy);
            }
            else
            {
                hunting = false;
                Walk(enemy, player, px, pz, toPlayer, out goX, out goZ, out jump);
            }

            if (hunting) enemy.Idle = 0f;
            else if (enemy.Idle > Patience) MoveAlong(enemy, player);

            // Nobody stands still for long: anything solid ahead gets broken.
            bool wants = goX != 0f || goZ != 0f;
            float moved = Math.Abs(body.X - enemy.LastX) + Math.Abs(body.Z - enemy.LastZ);
            enemy.LastX = body.X;
            enemy.LastZ = body.Z;
            enemy.Stuck = wants && moved < info.Speed * pace * seconds * 0.2f ? enemy.Stuck + seconds : 0f;
            if (enemy.Stuck > 1.2f)
            {
                Cell ahead = Ahead(enemy);
                // The seat of a chair stops nobody, its back may.
                if (!Break(enemy, ahead.Up) && !Break(enemy, ahead)) Break(enemy, ahead, true);
            }
            // A low thing in the way is jumped over.
            jump |= body.Bumped && wants && body.Grounded;
            body.Step(goX * info.Speed * pace + enemy.PushX, goZ * info.Speed * pace + enemy.PushZ, jump, seconds);
        }

        void Walk(Enemy enemy, Body player, float hx, float hz, float away, out float goX, out float goZ, out bool jump)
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
            if (!body.Grounded || !world.Bears(feet))
            {
                // In the air or on the very edge: finish the step already begun, or at least get off the edge.
                Toward(body, enemy.Goal ?? feet, out goX, out goZ);
                return;
            }
            enemy.Goal = null;
            // Right below the player there is nothing left but to bring down what they stand on.
            if (Math.Abs(hx) < 1.7f && Math.Abs(hz) < 1.7f && player.Y - body.Y > 1.2f)
            {
                Face(enemy, hx, hz);
                harm[(int)Way.Height] += enemy.Kind == EnemyKind.Scout || !Attacked ? 0f : tick;
                // From the bottom up; what is out of reach is shaken loose.
                for (int y = feet.Y; y < prey.Y && y < feet.Y + 16; y++)
                    if (Break(enemy, new Cell(prey.X, y, prey.Z))) return;
            }
            if (!paths.Next(feet, out Cell next))
            {
                Face(enemy, hx, hz);
                goX = hx / Math.Max(0.01f, away);
                goZ = hz / Math.Max(0.01f, away);
                // One block is jumped over, more than that has to be broken.
                jump = Blocked(enemy) && !Break(enemy, Ahead(enemy).Up);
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

        // A horde leaves only when everyone is dead, so nobody may stay lost somewhere.
        void MoveAlong(Enemy enemy, Body player)
        {
            enemy.Idle = Patience - 1f;
            enemy.Goal = null;
            Cell from = enemy.Body.Feet;
            while (from.Y > 1 && !world.Bears(from)) from = from.Down;
            if (paths.Next(from, out Cell next))
            {
                if (!world.IsSolid(next) && !world.IsSolid(next.Up)) enemy.Body.MoveTo(next);
                return;
            }
            Rejoin(enemy, player);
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
        bool Break(Enemy enemy, Cell c, bool low = false)
        {
            if (enemy.Wild) return false;
            Block block = world.Get(c);
            if (!(low ? Blocks.IsSolid(block) : world.IsSolid(c)) || block == Block.Bedrock || block == Block.Hearth || block == Block.Site || block == Block.Heart || block == Block.Vault) return false;
            if (enemy.Kind == EnemyKind.Blaster)
            {
                LightFuse(enemy);
                return true;
            }
            if (enemy.Rest > 0f) return true;
            enemy.Rest = enemy.Info.Every;
            enemy.Idle = 0f;
            if (block == Block.Keg)
            {
                Light(trapAt[c], KegFuse);
                return true;
            }
            wallDamage.TryGetValue(c, out float done);
            // Below they are at home and dig faster.
            done += enemy.Info.Breaking * (c.Y < Generator.Ground(world) - 6 ? 2f : 1f);
            if (done < 1f + world.Hardness(c) * 4f)
            {
                wallDamage[c] = done;
                Note(SiegeEvent.WallHit, c);
                return true;
            }
            wallDamage.Remove(c);
            world.Set(c, Block.Air);
            Wound(c);
            if (Attacked) harm[(int)Way.Walls]++;
            Note(SiegeEvent.WallBreaks, c);
            return true;
        }

        /// <summary>For tests: someone at a place of choice.</summary>
        internal void Put(Enemy enemy) => enemies.Add(enemy);
        /// <summary>For tests: goes to a moment, in seconds from the start of the run.</summary>
        internal void Skip(float clock, int beaten = 0)
        {
            Clock = clock;
            Passed = Beaten = Math.Max(beaten, (int)(clock / DayLength) / DaysPerWave);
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
            if (!Sight.Find(world, x, y, z, dx, dy, dz, length, out Cell hit, out _, true)) return true;
            return hit.Equals(new Cell((int)Math.Floor(tx), (int)Math.Floor(ty), (int)Math.Floor(tz)));
        }

        void Separate()
        {
            for (int i = 0; i < enemies.Count; i++)
            for (int j = i + 1; j < enemies.Count; j++)
            {
                Enemy a = enemies[i], b = enemies[j];
                // Two flyers diving into one hole would keep each other out of it.
                if (a.Diving || b.Diving) continue;
                // Nor may two who are wedged side by side in a narrow tunnel.
                if (a.Stuck > Wedged || b.Stuck > Wedged) continue;
                float x = b.Body.X - a.Body.X, z = b.Body.Z - a.Body.Z;
                float room = a.Body.HalfWidth + b.Body.HalfWidth + 0.1f, apart = x * x + z * z;
                // Those who have learnt what powder does keep their distance on the way.
                float wide = room + (Attacked && !Flies(a.Kind) && !Flies(b.Kind) ? Loose : 0f);
                if (apart > wide * wide || Math.Abs(a.Body.Y - b.Body.Y) > 1.5f) continue;
                if (apart < 1e-4f)
                {
                    x = 0.01f * (i % 2 * 2 - 1);
                    z = 0.01f;
                    apart = x * x + z * z;
                }
                float push = (apart > room * room ? 0.35f : 0.5f) / (float)Math.Sqrt(apart);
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
                SpeedY = (y - sy) / flight + 0.5f * ShotGravity * flight, Damage = enemy.Info.Damage, Left = 4f,
                Boulder = enemy.Kind == EnemyKind.Golem, Rock = enemy.Kind == EnemyKind.Golem, Frost = enemy.Kind == EnemyKind.Frostling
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
                    float time = seconds / steps;
                    shot.SpeedY -= ShotGravity * time;
                    shot.X += shot.SpeedX * time;
                    shot.Y += shot.SpeedY * time;
                    shot.Z += shot.SpeedZ * time;
                    var cell = new Cell((int)Math.Floor(shot.X), (int)Math.Floor(shot.Y), (int)Math.Floor(shot.Z));
                    if (Math.Abs(shot.X - player.X) < 0.45f && Math.Abs(shot.Z - player.Z) < 0.45f
                        && shot.Y > player.Y && shot.Y < player.Y + player.Height)
                    {
                        // What falls from above comes from no side, so only a roll helps.
                        float part = shot.Falls ? Meet(shot.Damage, player.X, player.Z, player, null) : Meet(shot.Damage, player.X - shot.SpeedX, player.Z - shot.SpeedZ, player, null);
                        run.Damage(shot.Damage * part * run.Exposed);
                        if (shot.Frost && part >= 1f) Cold = 3f;
                        if (part > 0f) Note(SiegeEvent.EnemyStrikes, shot.X, shot.Y, shot.Z);
                        gone = true;
                    }
                    else if (world.IsSolid(cell))
                    {
                        Splash(shot, cell);
                        Note(SiegeEvent.WallHit, shot.X, shot.Y, shot.Z);
                        gone = true;
                    }
                }
                shot.Left -= seconds;
                if (gone || shot.Left <= 0f) shots.RemoveAt(i);
            }
        }

        bool InFront(Enemy enemy, float x, float y, float z, float dx, float dy, float dz, float reach, float least)
        {
            float ex = enemy.Body.X - x, ey = enemy.MiddleY - y, ez = enemy.Body.Z - z;
            float away = (float)Math.Sqrt(ex * ex + ey * ey + ez * ez);
            if (away > reach + enemy.Body.HalfWidth) return false;
            return (ex * dx + ey * dy + ez * dz) / Math.Max(0.01f, away) > least
                && Free(x, y, z, enemy.Body.X, enemy.MiddleY, enemy.Body.Z);
        }

        static bool Before(Animal animal, float x, float y, float z, float dx, float dy, float dz, float reach, float least)
        {
            float ax = animal.Body.X - x, ay = animal.MiddleY - y, az = animal.Body.Z - z, far = (float)Math.Sqrt(ax * ax + ay * ay + az * az);
            return far < reach && (ax * dx + ay * dy + az * dz) / Math.Max(0.01f, far) > least;
        }

        /// <summary>
        /// The special blow of the class: the warrior throws everyone around back, the archer shoots an arrow that
        /// bursts and lights a torch from the bag where it lands, the mage freezes everyone around, the sapper throws
        /// a charge that also digs, unless a siege is on: then it spares the walls.
        /// </summary>
        public bool Special(Body player, float dx, float dy, float dz)
        {
            if (specialRest > 0f || run.State != RunState.Playing) return false;
            if (run.Hero == Hero.Warrior && !player.Grounded) return false;
            specialRest = SpecialEvery * run.Less(Perk.Focus, 0.2f);
            if (run.Hero == Hero.Archer)
            {
                Shoot(MissileKind.FireArrow, player.X, player.Y + Body.EyeHeight, player.Z, dx, dy, dz, ArrowSpeed,
                    WeaponDamage(run.WeaponTier, Hero.Archer) * 1.8f * Force);
                return true;
            }
            if (run.Hero == Hero.Sapper)
            {
                Shoot(MissileKind.Charge, player.X, player.Y + Body.EyeHeight, player.Z, dx, dy, dz, BombSpeed * 0.8f,
                    WeaponDamage(run.WeaponTier, run.Hero) * Force * 2.2f * run.More(Perk.Quarry, 0.3f));
                return true;
            }
            bool frost = run.Hero == Hero.Mage;
            StrikeAround(player.X, player.Y, player.Z, frost ? FrostReach : SlamReach, SlamDamage);
            foreach (Enemy enemy in enemies)
            {
                float reach = frost ? FrostReach : SlamReach;
                if (Away(enemy, player.X, player.Y, player.Z) > reach) continue;
                if (frost) enemy.Chill = FrostTime;
                Hurt(enemy, (frost ? 8f : SlamDamage) * Force, player.X, player.Z, frost ? 4f : 13f, frost ? Way.Missiles : Way.Blade);
            }
            return true;
        }

        static float Away(Enemy enemy, float x, float y, float z)
        {
            x -= enemy.Body.X;
            y -= enemy.Body.Y;
            z -= enemy.Body.Z;
            return (float)Math.Sqrt(x * x + y * y + z * z);
        }

        void Shoot(MissileKind kind, float x, float y, float z, float dx, float dy, float dz, float speed, float damage, int pierce = 0, Arm? arm = null) =>
            missiles.Add(new Missile
            {
                Kind = kind, X = x, Y = y - 0.08f, Z = z, SpeedX = dx * speed, SpeedY = dy * speed, SpeedZ = dz * speed,
                Damage = damage, Pierce = kind == MissileKind.Arrow ? pierce + run.Has(Perk.Piercing) : pierce, Arm = arm, Push = arm?.Info.Push ?? 2.5f
            });

        /// <summary>Strikes whom it meets and is spent, without bursting.</summary>
        static bool Plain(MissileKind kind) => kind == MissileKind.Arrow || (kind >= MissileKind.Pebble && kind <= MissileKind.Pellet);
        static float Weight(MissileKind kind) => kind == MissileKind.Bolt || kind == MissileKind.Spark || kind == MissileKind.Disc ? 0f : kind == MissileKind.Bullet ? 0.25f : 1f;

        void Soar(Body player, float seconds)
        {
            for (int i = missiles.Count - 1; i >= 0; i--)
            {
                Missile m = missiles[i];
                m.Left -= seconds;
                if (m.Kind == MissileKind.Disc && Home(m, player, seconds))
                {
                    missiles.RemoveAt(i);
                    continue;
                }
                int steps = Math.Max(1, (int)Math.Ceiling(seconds * 150f));
                float part = seconds / steps;
                bool gone = m.Left <= 0f;
                for (int step = 0; step < steps && !gone; step++)
                {
                    float x = m.X, y = m.Y, z = m.Z;
                    m.SpeedY -= ArrowGravity * Weight(m.Kind) * part;
                    m.X += m.SpeedX * part;
                    m.Y += m.SpeedY * part;
                    m.Z += m.SpeedZ * part;
                    // On its way back nothing holds it.
                    if (!m.Returns && world.IsSolid(CellAt(m.X, m.Y, m.Z)))
                    {
                        // Land in the last free place, not inside the wall.
                        m.X = x;
                        m.Y = y;
                        m.Z = z;
                        Land(m, null, player);
                        gone = !TurnBack(m);
                        break;
                    }
                    if (!m.Helped && Meets(m.X, m.Y, m.Z) is Animal met)
                    {
                        Strike(met, m.Damage, m.X - m.SpeedX, m.Z - m.SpeedZ);
                        // What bursts goes off here, an arrow is spent.
                        if (!Plain(m.Kind)) Land(m, null, player);
                        gone = !TurnBack(m);
                        break;
                    }
                    foreach (Enemy enemy in enemies)
                    {
                        const float ease = 0.18f;
                        Body body = enemy.Body;
                        float width = body.HalfWidth + ease;
                        if (enemy.Health <= 0f || Math.Abs(m.X - body.X) > width || Math.Abs(m.Z - body.Z) > width
                            || m.Y < body.Y - ease || m.Y > body.Y + body.Height + ease || !m.Struck.Add(enemy)) continue;
                        Land(m, enemy, player);
                        gone = m.Pierce-- <= 0 && !TurnBack(m);
                        if (gone) break;
                    }
                }
                if (gone) missiles.RemoveAt(i);
            }
        }

        static Cell CellAt(float x, float y, float z) => new Cell((int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Floor(z));

        void Land(Missile m, Enemy hit, Body player)
        {
            if (Plain(m.Kind))
            {
                if (hit != null)
                {
                    float left = Parry(hit, m);
                    if (m.Kind == MissileKind.Pebble && Stony(hit.Kind)) left *= Arms.Crush * 2f;
                    if (left > 0f)
                    {
                        Hurt(hit, left, m.X - m.SpeedX, m.Z - m.SpeedZ, m.Push, m.Helped ? Way.Turrets : Way.Missiles);
                        if (m.Kind == MissileKind.Pebble) hit.Rest = Math.Max(hit.Rest, Arms.Stagger);
                        if (m.Arm is Arm arm) Touch(arm, hit, left);
                    }
                }
                else Note(SiegeEvent.ArrowHits, m.X, m.Y, m.Z);
                return;
            }
            bool fire = m.Kind == MissileKind.FireArrow;
            bool powder = m.Kind == MissileKind.Bomb || m.Kind == MissileKind.Charge || m.Kind == MissileKind.Shell;
            float reach = Reach(m.Kind), aside = powder ? 0.8f : 0.6f;
            foreach (Enemy enemy in enemies)
            {
                bool direct = enemy == hit;
                if (enemy.Health <= 0f || (!direct && (Away(enemy, m.X, m.Y - 0.5f, m.Z) > reach
                    || !Free(m.X, m.Y, m.Z, enemy.Body.X, enemy.MiddleY, enemy.Body.Z)))) continue;
                if (run.Has(Perk.Frostbite) > 0) enemy.Chill = Math.Max(enemy.Chill, 1.5f);
                float harmed = !direct ? m.Damage * aside : fire || powder ? m.Damage : Parry(enemy, m);
                if (harmed <= 0f) continue;
                Hurt(enemy, harmed, direct ? m.X - m.SpeedX : m.X, direct ? m.Z - m.SpeedZ : m.Z, fire || powder ? 6f : m.Kind == MissileKind.Spark ? 1f : 2.5f, fire || powder ? Way.Powder : Way.Missiles);
                if (m.Arm is Arm arm) Touch(arm, enemy, harmed);
            }
            Note(fire ? SiegeEvent.Blast : m.Kind == MissileKind.Bomb || m.Kind == MissileKind.Shell ? SiegeEvent.BombHits : m.Kind == MissileKind.Charge ? SiegeEvent.ChargeHits
                : SiegeEvent.BoltHits, m.X, m.Y, m.Z);
            StrikeAround(m.X, m.Y, m.Z, reach, m.Damage * aside);
            LightKegs(m.X, m.Y, m.Z, reach + 0.5f);
            run.Fluids.Ignite(m.X, m.Y, m.Z, reach);
            if (powder || fire) MakeNoise(m.Kind == MissileKind.Charge ? 0.06f : 0.02f);
            if (m.Kind == MissileKind.Charge) Quarry(CellAt(m.X, m.Y, m.Z));
            if (!fire) return;
            Cell c = CellAt(m.X, m.Y, m.Z);
            for (int down = 0; down < 12 && !world.Bears(c); down++) c = c.Down;
            run.Place(c, Block.Torch, player.Feet);
        }

        float Reach(MissileKind kind)
        {
            switch (kind)
            {
                case MissileKind.FireArrow: return FireReach;
                case MissileKind.Bomb: return BombReach * run.More(Perk.Powder, 0.25f);
                case MissileKind.Shell: return ShellReach * run.More(Perk.Powder, 0.25f);
                case MissileKind.Charge: return ChargeReach * run.More(Perk.Powder, 0.25f);
                case MissileKind.Spark: return SparkReach * run.More(Perk.WideBlast, 0.35f);
                default: return BoltReach * run.More(Perk.WideBlast, 0.35f);
            }
        }

        void Quarry(Cell middle)
        {
            if (Attacked) return;
            float reach = QuarryReach + run.Has(Perk.Quarry);
            int far = (int)Math.Ceiling(reach);
            for (int y = far; y >= -far; y--)
            for (int z = -far; z <= far; z++)
            for (int x = -far; x <= far; x++)
            {
                Cell c = middle + new Cell(x, y, z);
                float hx = c.X - world.Hearth.X, hy = c.Y - world.Hearth.Y, hz = c.Z - world.Hearth.Z;
                if (x * x + y * y + z * z <= reach * reach && (!world.HasHearth || hx * hx + hy * hy + hz * hz > SafeCamp * SafeCamp)) run.Blast(c, middle);
            }
        }

        void Hurt(Enemy enemy, float damage, float fromX, float fromZ, float push, Way? way = null, float? weight = null)
        {
            bool keeper = enemy == Keeper;
            if (keeper && Act == KeeperAct.Rise) return;
            damage /= run.Sturdiness;
            if (IsNative(enemy.Kind)) damage *= Armour(enemy, fromX, fromZ, way);
            if (enemy.Open && enemy.Daze <= 0f) damage *= Duels.OpenWeakness;
            Wake(enemy);
            Suffer(enemy, way, damage);
            enemy.Health -= keeper && Act == KeeperAct.Stunned ? damage * StunnedWeakness : damage;
            enemy.Hurt = keeper ? 0.08f : 0.18f;
            enemy.Diving = false;
            enemy.Rest = Math.Max(enemy.Rest, 0.35f);
            float x = enemy.Body.X - fromX, z = enemy.Body.Z - fromZ;
            float length = Math.Max(0.1f, (float)Math.Sqrt(x * x + z * z));
            if (enemy.Kind == EnemyKind.Brute || enemy.Kind == EnemyKind.Golem || enemy.Kind == EnemyKind.Stump) push *= 0.4f;
            if (enemy.Kind == EnemyKind.Snapper) push = 0f;
            if (keeper) push = 0f;
            enemy.PushX += x / length * push;
            enemy.PushZ += z / length * push;
            // Turrets and helpers shoot often and lightly: they hurt, but they do not make anybody reel.
            if (way != Way.Turrets) Shake(enemy, weight ?? Math.Abs(push) * 4f);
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
            if (!blowing || hurt || !world.HasHearth || run.State != RunState.Playing || (home && !CanReturn))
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
                world.Ensure(back, Streaming.HomeReach);
                if (world.IsSolid(back)) world.Set(back, Block.Air);
                if (world.IsSolid(back.Up)) world.Set(back.Up, Block.Air);
                player.MoveTo(back);
            }
            else
            {
                marker = player.Feet;
                world.Ensure(world.Hearth, Streaming.HomeReach);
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
            to.Write(Passed);
            to.Write(nextSpawn);
            to.Write(specialRest);
            to.Write(marker.HasValue);
            Cell m = marker ?? default;
            to.Write(m.X);
            to.Write(m.Y);
            to.Write(m.Z);
            to.Write(coming.Count);
            foreach (EnemyKind kind in coming) to.Write((byte)kind);
            // The Keeper, his guards and those who came to a noise are left out.
            to.Write(Left - coming.Count);
            foreach (Enemy enemy in enemies)
            {
                if (enemy.Guard || enemy.Prowls) continue;
                to.Write((byte)enemy.Kind);
                to.Write(enemy.Health);
                enemy.Body.Write(to);
            }
            WriteSites(to);
            WriteTraps(to);
            to.Write(Noise);
            WriteDeep(to);
            WriteSettlers(to);
            WriteHorde(to);
            WriteMachines(to);
            WriteRuins(to);
            Grove.Write(to);
            Fields.Write(to);
        }

        internal static Siege Read(BinaryReader from, Run run, int version)
        {
            var siege = new Siege(run) { Clock = from.ReadSingle(), Attacked = from.ReadBoolean(), Beaten = from.ReadInt32() };
            // Before version 8 the health of the Hearth stood here, and every siege that had come was beaten.
            if (version >= 8) siege.Passed = from.ReadInt32();
            else
            {
                from.ReadSingle();
                siege.Passed = siege.Beaten;
            }
            siege.nextSpawn = from.ReadSingle();
            siege.specialRest = from.ReadSingle();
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
            if (version >= 6) siege.ReadSites(from);
            if (version >= 7) siege.ReadTraps(from, version);
            if (version >= 8) siege.Noise = from.ReadSingle();
            if (version >= 9) siege.ReadDeep(from, version);
            if (version >= 10) siege.ReadSettlers(from, version);
            if (version >= 12) siege.ReadHorde(from);
            if (version >= 13) siege.ReadMachines(from, version);
            if (version >= 16) siege.ReadRuins(from);
            if (version >= 22) siege.Grove.Read(from);
            if (version >= 23) siege.Fields.Read(from);
            siege.paths.Wary = siege.Detour;
            siege.random = new Random(run.World.Heart.GetHashCode() + siege.Beaten * 31 + siege.coming.Count);
            return siege;
        }

        static EnemyKind Kind(BinaryReader from)
        {
            byte kind = from.ReadByte();
            if (kind > (byte)EnemyKind.Skeleton || kind == (byte)EnemyKind.Keeper || kind == (byte)EnemyKind.Shade || kind == (byte)EnemyKind.Scout || kind == (byte)EnemyKind.Snapper) throw new InvalidDataException($"Unknown enemy {kind}.");
            return (EnemyKind)kind;
        }
    }
}
