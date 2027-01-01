using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>What hangs in the air where a sporeling has burst or puffed: it harms the player inside it.</summary>
    public sealed class Cloud
    {
        public float X, Y, Z, Left;
    }

    /// <summary>
    /// The enemies of the lands. Every land of an endless world, above and in the great caverns, has some of its own, and
    /// each kind has a way of its own to fight. They live around the player and mind their own business, or lie in wait,
    /// until someone comes near; whoever gets away is left alone. They break no walls. Some of a land also join the horde
    /// that passes through it, and come to a noise. Those that live around are not kept in a save: others come.
    /// </summary>
    public sealed partial class Siege
    {
        public const float NativesEvery = 5f, NativesFromHome = 34f, Eased = 0.6f, Caught = 0.4f;
        public const float CloudTime = 4.5f, CloudReach = 2.3f, CloudDamage = 5f, PoisonDamage = 2.2f, FlameDamage = 4f, PoisonLeaves = 8f;
        public const float PickOnStone = 3f, RushSpeed = 9.5f, RushTime = 1.15f, PawTime = 0.75f, DazeTime = 1.8f, TongueReach = 8.5f, TongueTime = 0.8f;
        const float NativesFrom = 28f, NativesTo = 48f, NativesLeave = 70f, LosesSight = 32f, Ear = 13f, NightEar = 17f, Ambushes = 4.6f, Pack = 11f;
        const float CampLight = 8;

        readonly List<Cloud> clouds = new List<Cloud>();
        public IReadOnlyList<Cloud> Clouds => clouds;
        float nextNative = 6f, shoveX, shoveZ;

        /// <summary>Seconds left of what a native has done to the player.</summary>
        public float Poison { get; private set; }
        public float Aflame { get; private set; }
        public float Cold { get; private set; }
        public float Bound { get; private set; }
        /// <summary>How fast the player can walk now, 1 as usual.</summary>
        public float Pace => (Cold > 0f ? Eased : 1f) * (Bound > 0f ? Caught : 1f);

        /// <summary>Who haunts a land. Common ones stand more than once.</summary>
        public static EnemyKind[] Haunts(Biome biome)
        {
            switch (biome)
            {
                case Biome.Meadow: return new[] { EnemyKind.Boar };
                case Biome.Forest: return new[] { EnemyKind.Stump, EnemyKind.Stump, EnemyKind.Wolf };
                case Biome.Gold: return new[] { EnemyKind.Stump, EnemyKind.Boar };
                case Biome.Blossom: return new[] { EnemyKind.Hornet };
                case Biome.Taiga: return new[] { EnemyKind.Wolf, EnemyKind.Wolf, EnemyKind.Stump };
                case Biome.Snow: return new[] { EnemyKind.Wolf, EnemyKind.Frostling };
                case Biome.Peaks: return new[] { EnemyKind.Golem };
                case Biome.Desert: return new[] { EnemyKind.Scorpion };
                case Biome.Canyon: return new[] { EnemyKind.Golem, EnemyKind.Scorpion };
                case Biome.Swamp: return new[] { EnemyKind.Bogling };
                case Biome.RootGarden: return new[] { EnemyKind.Snapper };
                case Biome.Grotto: return new[] { EnemyKind.Shellback, EnemyKind.Shellback, EnemyKind.Bogling };
                case Biome.MushroomWood: return new[] { EnemyKind.Sporeling };
                case Biome.MossHalls: return new[] { EnemyKind.Snapper, EnemyKind.Hornet };
                case Biome.Geode: return new[] { EnemyKind.Shardling };
                case Biome.IceCaves: return new[] { EnemyKind.Frostling };
                case Biome.EmberFields: return new[] { EnemyKind.Emberling };
                case Biome.AshWood: return new[] { EnemyKind.Emberling, EnemyKind.Stump };
                default: return Array.Empty<EnemyKind>();
            }
        }

        /// <summary>What it leaves to whoever has brought it down.</summary>
        internal static (Block item, int many) Spoils(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.Boar: return (Block.Meat, 3);
                case EnemyKind.Stump: return (Block.Timber, 4);
                case EnemyKind.Hornet: return (Block.Berries, 2);
                case EnemyKind.Wolf: return (Block.Meat, 1);
                case EnemyKind.Golem: return (Block.Iron, 2);
                case EnemyKind.Scorpion: return (Block.Meat, 1);
                case EnemyKind.Bogling: return (Block.Mushroom, 2);
                case EnemyKind.Snapper: return (Block.Berries, 4);
                case EnemyKind.Shellback: return (Block.Meat, 2);
                case EnemyKind.Sporeling: return (Block.Mushroom, 3);
                case EnemyKind.Shardling: return (Block.Crystal, 1);
                case EnemyKind.Frostling: return (Block.Iron, 1);
                case EnemyKind.Emberling: return (Block.Coal, 2);
                default: return (Block.Air, 0);
            }
        }

        public static bool IsNative(EnemyKind kind) => kind >= EnemyKind.Boar && kind <= EnemyKind.Emberling;
        internal static bool Flies(EnemyKind kind) => kind == EnemyKind.Flyer || kind == EnemyKind.Hornet;
        /// <summary>Lies in wait and looks like a part of the land.</summary>
        internal static bool Hides(EnemyKind kind) => kind == EnemyKind.Stump || kind == EnemyKind.Scorpion || kind == EnemyKind.Snapper;
        /// <summary>Made of stone: a pick is the best weapon.</summary>
        internal static bool Stony(EnemyKind kind) => kind == EnemyKind.Golem || kind == EnemyKind.Shardling;

        /// <summary>The land the player is in, below or above.</summary>
        Biome LandOf(Body player)
        {
            if (!world.Endless) return Biome.Rock;
            Biome deep = world.Land.DeepAt(player.Feet);
            return deep != Biome.Rock || !Above(player) ? deep : world.Land.BiomeAt(player.Feet.X, player.Feet.Z);
        }

        /// <summary>Some of those who live here take the places of crawlers; a heavy one takes two.</summary>
        internal void Join(List<EnemyKind> group, Biome land, int part, Random luck = null)
        {
            luck ??= random;
            EnemyKind[] here = Array.FindAll(Haunts(land), kind => kind != EnemyKind.Snapper);
            if (here.Length == 0) return;
            int crawlers = group.FindAll(kind => kind == EnemyKind.Crawler).Count;
            for (int places = (crawlers + part - 1) / part; places > 0;)
            {
                EnemyKind kind = here[luck.Next(here.Length)];
                int needs = EnemyInfo.Of(kind).Health > 40f ? 2 : 1;
                for (int i = 0; i < needs; i++) group.Remove(EnemyKind.Crawler);
                group.Add(kind);
                places -= needs;
            }
        }

        // ------------------------------------------------------------------ those who live here

        void LiveNear(Body player, float seconds)
        {
            Ail(player, seconds);
            if (!world.Endless || Attacked || Keeper != null || fighting != null) return;
            nextNative -= seconds;
            if (nextNative > 0f) return;
            nextNative = NativesEvery;
            bool deep = world.Land.DeepAt(player.Feet) != Biome.Rock;
            // The first day above is quiet, and so are the last moments before a horde.
            if ((!deep && (!Above(player) || (Day == 1 && !Night))) || UntilSiege < Calm) return;
            int here = 0;
            foreach (Enemy enemy in enemies)
                if (enemy.Wild) here++;
            int most = deep ? Math.Min(6, 4 + Day / 6) : Night ? 5 : 3;
            for (int attempt = 0; attempt < 4 && here < most; attempt++)
                if (Haunt(player, deep, most - here)) return;
        }

        /// <summary>One or a few of a kind come to a place around the player.</summary>
        bool Haunt(Body player, bool deep, int room)
        {
            double angle = random.NextDouble() * Math.PI * 2, away = NativesFrom + (NativesTo - NativesFrom) * random.NextDouble();
            var c = new Cell(player.Feet.X + (int)(Math.Cos(angle) * away), player.Feet.Y, player.Feet.Z + (int)(Math.Sin(angle) * away));
            if (!world.Contains(c)) return false;
            Biome land;
            if (deep)
            {
                land = world.Land.DeepAt(c);
                if (land == Biome.Rock) return false;
                for (int down = 0; down < 40 && !world.Bears(c); down++) c = c.Down;
            }
            else
            {
                land = world.Land.BiomeAt(c.X, c.Z);
                c = new Cell(c.X, world.Land.TopAt(c.X, c.Z), c.Z);
            }
            float hx = c.X - world.Hearth.X, hz = c.Z - world.Hearth.Z;
            if (world.HasHearth && hx * hx + hz * hz < NativesFromHome * NativesFromHome && Math.Abs(c.Y - world.Hearth.Y) < 24) return false;
            // Nobody settles down in the light of a camp, or appears before one's eyes.
            if (!deep && run.Light.Lamp(c) >= CampLight) return false;
            if (away < 40f && Free(player.X, player.Y + Body.EyeHeight, player.Z, c.X + 0.5f, c.Y + 1f, c.Z + 0.5f)) return false;
            EnemyKind[] some = Haunts(land);
            if (some.Length == 0) return false;
            EnemyKind kind = some[random.Next(some.Length)];
            int many = kind == EnemyKind.Wolf || kind == EnemyKind.Hornet ? 2 + random.Next(2) : kind == EnemyKind.Emberling || kind == EnemyKind.Sporeling ? 1 + random.Next(2) : 1;
            bool any = false;
            for (int i = 0; i < Math.Min(many, room); i++)
                any |= Settle(kind, c + new Cell(i == 0 ? 0 : random.Next(-3, 4), 0, i == 0 ? 0 : random.Next(-3, 4))) != null;
            return any;
        }

        /// <summary>Puts a native somewhere if there is room for it.</summary>
        internal Enemy Settle(EnemyKind kind, Cell c)
        {
            EnemyInfo info = EnemyInfo.Of(kind);
            for (int up = 0; up < 3 && world.IsSolid(c); up++) c = c.Up;
            for (int down = 0; down < 3 && !world.Bears(c); down++) c = c.Down;
            if (!world.Bears(c)) return null;
            if (kind == EnemyKind.Hornet) c = c.Up.Up;
            if (world.IsSolid(c) || (world.Water(c) > 0 && kind != EnemyKind.Bogling)) return null;
            var body = new Body(world, c, info.HalfWidth, info.Height);
            if (body.Stuck) return null;
            double yaw = random.NextDouble() * Math.PI * 2;
            var enemy = new Enemy(kind, body)
            {
                Guard = true, Wild = true, Asleep = true, FaceX = (float)Math.Sin(yaw), FaceZ = (float)Math.Cos(yaw), Turns = random.Next(2) * 2 - 1, Mind = (float)random.NextDouble() * 4f
            };
            enemies.Add(enemy);
            return enemy;
        }

        void Wake(Enemy enemy)
        {
            if (!enemy.Asleep) return;
            enemy.Asleep = false;
            enemy.Lost = enemy.Stuck = 0f;
            enemy.Rest = Math.Max(enemy.Rest, Hides(enemy.Kind) ? 0.45f : 0.3f);
            enemy.Wait = enemy.Kind == EnemyKind.Wolf ? 0.6f + (float)random.NextDouble() : 0.3f;
            Note(SiegeEvent.NativeWakes, enemy.Body.X, enemy.MiddleY, enemy.Body.Z);
            foreach (Enemy other in enemies)
                if (other.Asleep && other.Kind == enemy.Kind && !Hides(other.Kind) && Away(other, enemy.Body.X, enemy.Body.Y, enemy.Body.Z) < Pack) Wake(other);
        }

        /// <summary>The life of a native: true while it has nothing to do with the player.</summary>
        bool Rests(Enemy enemy, Body player, float seconds)
        {
            Body body = enemy.Body;
            float x = player.X - body.X, y = player.Y - body.Y, z = player.Z - body.Z, away = (float)Math.Sqrt(x * x + y * y + z * z);
            if (away > NativesLeave || !world.Contains(body.Feet))
            {
                enemy.Gone = true;
                return true;
            }
            enemy.Calm = Math.Max(0f, enemy.Calm - seconds);
            if (!enemy.Asleep)
            {
                bool sees = Clear(enemy, player.X, player.Y + 1f, player.Z);
                enemy.Lost = sees ? 0f : enemy.Lost + seconds;
                if (away < LosesSight && enemy.Lost < 7f) return false;
                enemy.Asleep = true;
                enemy.Calm = 5f;
                enemy.Charge = enemy.Paw = 0f;
                enemy.Diving = false;
                enemy.Still = true;
                enemy.Mind = 2f;
            }
            float ear = Hides(enemy.Kind) ? Ambushes : Night ? NightEar : Weather == Weather.Fog && Outside(body.Feet) ? FogNotice : Ear;
            if (enemy.Calm <= 0f && away < ear && Math.Abs(y) < 7f && Clear(enemy, player.X, player.Y + 1f, player.Z))
            {
                Wake(enemy);
                return false;
            }
            if (Hides(enemy.Kind)) body.Step(0f, 0f, false, seconds);
            else Loiter(enemy, seconds);
            return true;
        }

        void Loiter(Enemy enemy, float seconds)
        {
            Body body = enemy.Body;
            EnemyInfo info = enemy.Info;
            enemy.Mind -= seconds;
            if (enemy.Mind <= 0f)
            {
                enemy.Still = !enemy.Still && random.NextDouble() < 0.8;
                enemy.Mind = 1.5f + (float)random.NextDouble() * (enemy.Still ? 5f : 2.5f);
                if (!enemy.Still) Turn(enemy, (float)(random.NextDouble() - 0.5) * 2.6f);
            }
            float speed = enemy.Still ? 0f : info.Speed * 0.35f;
            if (Flies(enemy.Kind))
            {
                int under = 0;
                while (under < 6 && !world.IsSolid(body.Feet + new Cell(0, -1 - under, 0))) under++;
                float x = body.X, z = body.Z;
                speed = info.Speed * 0.3f;
                body.Float(enemy.FaceX * speed + enemy.PushX, under < 2 ? 0.8f : under > 3 ? -0.8f : 0f, enemy.FaceZ * speed + enemy.PushZ, seconds);
                if (Math.Abs(body.X - x) + Math.Abs(body.Z - z) < speed * seconds * 0.4f) Turn(enemy, 1.7f);
                return;
            }
            bool jump = false;
            if (speed > 0f)
            {
                Cell ahead = CellAt(body.X + enemy.FaceX * (info.HalfWidth + 0.45f), body.Y + 0.1f, body.Z + enemy.FaceZ * (info.HalfWidth + 0.45f));
                bool wall = world.IsSolid(ahead);
                int drop = 0;
                while (!wall && drop < 3 && !world.Bears(ahead + new Cell(0, -drop, 0))) drop++;
                if ((wall && (world.IsSolid(ahead.Up) || world.IsSolid(ahead.Up.Up))) || drop > 1 || (enemy.Kind != EnemyKind.Bogling && world.Water(ahead + new Cell(0, -drop, 0)) > 0 && body.Depth <= 0f))
                {
                    Turn(enemy, 1.3f + (float)random.NextDouble());
                    speed = 0f;
                }
                else jump = wall || body.Bumped;
            }
            body.Step(enemy.FaceX * speed + enemy.PushX, enemy.FaceZ * speed + enemy.PushZ, jump || body.Swimming, seconds);
        }

        static void Turn(Enemy enemy, float angle)
        {
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            (enemy.FaceX, enemy.FaceZ) = (enemy.FaceX * cos - enemy.FaceZ * sin, enemy.FaceX * sin + enemy.FaceZ * cos);
        }

        /// <summary>A native after the player: straight on, over single steps and round what is in the way, but never through it.</summary>
        void Chase(Enemy enemy, Body player, float px, float pz, float toPlayer, float pace, float seconds)
        {
            Body body = enemy.Body;
            EnemyInfo info = enemy.Info;
            Face(enemy, px, pz);
            float goX = px / Math.Max(0.1f, toPlayer), goZ = pz / Math.Max(0.1f, toPlayer);
            enemy.Aside = Math.Max(0f, enemy.Aside - seconds);
            if (enemy.Aside > 0f) (goX, goZ) = (goX * 0.35f - goZ * enemy.Turns, goZ * 0.35f + goX * enemy.Turns);
            // No use in pushing at someone who stands right above or below.
            if (toPlayer < 0.7f) goX = goZ = 0f;
            float fromX = body.X, fromZ = body.Z, speed = info.Speed * pace;
            Cell ahead = CellAt(body.X + goX * (info.HalfWidth + 0.45f), body.Y + 0.1f, body.Z + goZ * (info.HalfWidth + 0.45f));
            bool jump = body.Bumped || (world.IsSolid(ahead) && !world.IsSolid(ahead.Up));
            body.Step(goX * speed + enemy.PushX, goZ * speed + enemy.PushZ, jump || body.Swimming, seconds);
            float moved = Math.Abs(body.X - fromX) + Math.Abs(body.Z - fromZ);
            enemy.Stuck = speed > 0f && (goX != 0f || goZ != 0f) && moved < speed * seconds * 0.2f ? enemy.Stuck + seconds : 0f;
            if (enemy.Stuck < 0.4f) return;
            enemy.Stuck = 0f;
            enemy.Aside = 1.3f;
            enemy.Turns = -enemy.Turns;
        }

        // ------------------------------------------------------------------ their ways

        /// <summary>What a kind does besides walking up and hitting. True when that is all it does in this step.</summary>
        bool Trick(Enemy enemy, Body player, float px, float py, float pz, float toPlayer, bool sees, float pace, float seconds)
        {
            Body body = enemy.Body;
            enemy.Wait = Math.Max(0f, enemy.Wait - seconds * pace);
            switch (enemy.Kind)
            {
                case EnemyKind.Boar:
                    return Rush(enemy, player, px, py, pz, toPlayer, sees, pace, seconds);
                case EnemyKind.Wolf:
                {
                    // Circles its prey just out of reach and darts in for a bite.
                    if (!sees || toPlayer > 7f || Math.Abs(py) > 2f || enemy.Wait <= 0f) return false;
                    float x = px / Math.Max(0.1f, toPlayer), z = pz / Math.Max(0.1f, toPlayer), inward = Math.Max(-1f, Math.Min(1f, toPlayer - 4.4f));
                    float goX = x * inward - z * enemy.Turns, goZ = z * inward + x * enemy.Turns, length = Math.Max(1f, (float)Math.Sqrt(goX * goX + goZ * goZ)), speed = enemy.Info.Speed * 0.85f * pace;
                    goX /= length;
                    goZ /= length;
                    float fromX = body.X, fromZ = body.Z;
                    Cell ahead = CellAt(body.X + goX * 0.8f, body.Y + 0.1f, body.Z + goZ * 0.8f);
                    Face(enemy, goX, goZ);
                    body.Step(goX * speed + enemy.PushX, goZ * speed + enemy.PushZ, body.Swimming || (world.IsSolid(ahead) && !world.IsSolid(ahead.Up)), seconds);
                    if (Math.Abs(body.X - fromX) + Math.Abs(body.Z - fromZ) < speed * seconds * 0.2f) enemy.Turns = -enemy.Turns;
                    return true;
                }
                case EnemyKind.Bogling:
                {
                    if (enemy.Tongue > 0f)
                    {
                        enemy.Tongue = sees && toPlayer > 1.5f ? enemy.Tongue - seconds : 0f;
                        Face(enemy, px, pz);
                        if (enemy.Tongue > 0f && Riding == null) player.Drag(-px / toPlayer * 8f, -pz / toPlayer * 8f, seconds);
                        body.Step(enemy.PushX, enemy.PushZ, body.Swimming, seconds);
                        return true;
                    }
                    if (!sees || enemy.Wait > 0f || toPlayer < 2.6f || toPlayer > TongueReach || Math.Abs(py) > 3f) return false;
                    enemy.Tongue = TongueTime;
                    enemy.Wait = 5f;
                    Note(SiegeEvent.TongueCatches, player.X, player.Y + 1f, player.Z);
                    return true;
                }
                case EnemyKind.Sporeling:
                    if (toPlayer > 1.9f || Math.Abs(py) > 1.8f || enemy.Wait > 0f || !sees) return false;
                    enemy.Wait = 3.5f;
                    enemy.Rest = enemy.Info.Every;
                    Puff(body.X, enemy.MiddleY, body.Z);
                    return false;
                case EnemyKind.Snapper:
                    // It has roots.
                    enemy.PushX = enemy.PushZ = 0f;
                    return false;
                case EnemyKind.Emberling:
                    // Water is the end of it.
                    if (body.Depth <= 0.1f) return false;
                    enemy.Health -= 14f * seconds;
                    enemy.Hurt = 0.1f;
                    return false;
                default:
                    return false;
            }
        }

        const float RushReach = 1.3f;

        /// <summary>A boar paws the ground, then runs straight on. Whoever steps aside is safe; a wall leaves the boar dazed.</summary>
        bool Rush(Enemy enemy, Body player, float px, float py, float pz, float toPlayer, bool sees, float pace, float seconds)
        {
            Body body = enemy.Body;
            if (enemy.Daze > 0f)
            {
                enemy.Daze -= seconds * pace;
                body.Step(enemy.PushX, enemy.PushZ, body.Swimming, seconds);
                return true;
            }
            if (enemy.Paw > 0f)
            {
                Face(enemy, px, pz);
                enemy.Paw -= seconds * pace;
                body.Step(enemy.PushX, enemy.PushZ, body.Swimming, seconds);
                if (enemy.Paw <= 0f) enemy.Charge = RushTime;
                Foretell(enemy, (Math.Max(0f, enemy.Paw) + (toPlayer - RushReach) / RushSpeed) / Math.Max(0.1f, pace));
                return true;
            }
            if (enemy.Charge > 0f)
            {
                enemy.Charge -= seconds;
                Foretell(enemy, (toPlayer - RushReach) / (RushSpeed * Math.Max(0.1f, pace)));
                float fromX = body.X, fromZ = body.Z, speed = RushSpeed * pace;
                Cell ahead = CellAt(body.X + enemy.FaceX * 0.9f, body.Y + 0.1f, body.Z + enemy.FaceZ * 0.9f);
                body.Step(enemy.FaceX * speed, enemy.FaceZ * speed, world.IsSolid(ahead) && !world.IsSolid(ahead.Up) && !world.IsSolid(ahead.Up.Up), seconds);
                if (toPlayer < RushReach && Math.Abs(py) < 1.6f)
                {
                    enemy.Charge = 0f;
                    enemy.Rest = enemy.Info.Every;
                    if (Smite(enemy, player, 1.4f)) (shoveX, shoveZ) = (enemy.FaceX * 13f, enemy.FaceZ * 13f);
                }
                else if (Math.Abs(body.X - fromX) + Math.Abs(body.Z - fromZ) < speed * seconds * 0.25f)
                {
                    enemy.Charge = 0f;
                    enemy.Daze = DazeTime;
                    Note(SiegeEvent.BoarCrashes, body.X + enemy.FaceX * 0.6f, enemy.MiddleY, body.Z + enemy.FaceZ * 0.6f);
                }
                if (enemy.Charge <= 0f) enemy.Wait = 3.2f;
                return true;
            }
            if (!sees || enemy.Wait > 0f || toPlayer < 3.2f || toPlayer > 11f || Math.Abs(py) > 1.5f || !body.Grounded) return false;
            enemy.Paw = PawTime;
            enemy.Coming = false;
            Note(SiegeEvent.BoarPaws, body.X, enemy.MiddleY, body.Z);
            return true;
        }

        /// <summary>A blow of an enemy that has reached the player, with what this kind does besides.</summary>
        /// <returns>Whether it struck home, neither dodged nor held off.</returns>
        bool Smite(Enemy enemy, Body player, float force = 1f)
        {
            float part = Meet(enemy.Info.Damage * force, enemy.Body.X, enemy.Body.Z, player, enemy);
            if (part <= 0f) return false;
            run.Damage(enemy.Info.Damage * force * part * run.Exposed);
            Note(SiegeEvent.EnemyStrikes, player.X, player.Y + 1f, player.Z);
            if (run.Suited(Mail.Crystal)) Hurt(enemy, enemy.Info.Damage * force * Armours.Thorns, player.X, player.Z, 3f);
            if (part < 1f) return false;
            switch (enemy.Kind)
            {
                case EnemyKind.Scorpion: Poison = 5f; break;
                case EnemyKind.Hornet: Poison = Math.Max(Poison, 2.5f); break;
                case EnemyKind.Emberling:
                    if (player.Depth <= 0.3f) Aflame = 3f;
                    break;
                case EnemyKind.Frostling: Cold = 3f; break;
                case EnemyKind.Snapper: Bound = 1.3f; break;
                case EnemyKind.Stump:
                    shoveX = enemy.FaceX * 9f;
                    shoveZ = enemy.FaceZ * 9f;
                    break;
                case EnemyKind.Wolf:
                    enemy.Wait = 1.3f + (float)random.NextDouble() * 1.4f;
                    break;
            }
            return true;
        }

        void Puff(float x, float y, float z)
        {
            clouds.Add(new Cloud { X = x, Y = y, Z = z, Left = CloudTime });
            Note(SiegeEvent.SporesFly, x, y, z);
        }

        void Ail(Body player, float seconds)
        {
            Poison = run.Has(Relic.Cauldron) ? 0f : Math.Max(0f, Poison - seconds * (run.Suited(Mail.Copper) ? 3f : 1f));
            Cold = run.Has(Relic.ColdFlame) || run.Suited(Mail.Hide) ? 0f : Math.Max(0f, Cold - seconds);
            Bound = Math.Max(0f, Bound - seconds);
            Aflame = player.Depth > 0.3f || run.Has(Relic.ColdFlame) || run.Suited(Mail.Basalt) ? 0f : Math.Max(0f, Aflame - seconds);
            // Poison makes weak, but never kills by itself.
            if (Poison > 0f && run.Health > PoisonLeaves) run.Damage(Math.Min(run.Health - PoisonLeaves, PoisonDamage * seconds * run.Harshness));
            if (Aflame > 0f) run.Damage(FlameDamage * seconds * run.Harshness);
            // Nobody pushes iron about or holds it.
            if (run.Suited(Mail.Iron)) Bound = shoveX = shoveZ = 0f;
            if (shoveX != 0f || shoveZ != 0f)
            {
                if (Riding == null) player.Drag(shoveX, shoveZ, seconds);
                float fade = (float)Math.Exp(-seconds * 6f);
                shoveX *= fade;
                shoveZ *= fade;
                if (Math.Abs(shoveX) + Math.Abs(shoveZ) < 0.4f) shoveX = shoveZ = 0f;
            }
            bool inside = false;
            for (int i = clouds.Count - 1; i >= 0; i--)
            {
                Cloud cloud = clouds[i];
                cloud.Left -= seconds;
                float x = player.X - cloud.X, y = player.Y + 0.9f - cloud.Y, z = player.Z - cloud.Z;
                inside |= x * x + y * y + z * z < CloudReach * CloudReach;
                if (cloud.Left <= 0f) clouds.RemoveAt(i);
            }
            if (inside && !run.Has(Relic.Cauldron)) run.Damage(CloudDamage * seconds * run.Exposed * (run.Suited(Mail.Copper) ? Armours.Filter : 1f));
        }

        /// <summary>How much of a blow gets through to a native.</summary>
        float Armour(Enemy enemy, float fromX, float fromZ, Way? way)
        {
            if (enemy.Daze > 0f) return 1.6f;
            bool aimed = way == Way.Blade || way == Way.Missiles || way == Way.Turrets;
            if (enemy.Kind == EnemyKind.Shellback && aimed && !enemy.Asleep)
            {
                float x = fromX - enemy.Body.X, z = fromZ - enemy.Body.Z;
                if (x * enemy.FaceX + z * enemy.FaceZ < 0.25f * (float)Math.Sqrt(x * x + z * z)) return 1.25f;
                Note(SiegeEvent.ShellHit, enemy.Body.X + enemy.FaceX * 0.5f, enemy.MiddleY, enemy.Body.Z + enemy.FaceZ * 0.5f);
                return 0.25f;
            }
            if (Stony(enemy.Kind) && (way == Way.Missiles || way == Way.Turrets))
            {
                Note(SiegeEvent.ShellHit, enemy.Body.X, enemy.MiddleY, enemy.Body.Z);
                return 0.45f;
            }
            return 1f;
        }

        /// <summary>The last thing a native does.</summary>
        void Perish(Enemy enemy)
        {
            Body body = enemy.Body;
            if (enemy.Kind == EnemyKind.Sporeling) Puff(body.X, enemy.MiddleY, body.Z);
            if (enemy.Kind == EnemyKind.Shardling)
            {
                for (int i = 0; i < 10; i++)
                {
                    double angle = i * Math.PI / 5;
                    shots.Add(new Shot { X = body.X, Y = enemy.MiddleY, Z = body.Z, SpeedX = (float)Math.Cos(angle) * 8f, SpeedY = 1.5f + i % 2 * 2f, SpeedZ = (float)Math.Sin(angle) * 8f, Damage = 6f, Left = 1.6f, Shard = true });
                }
                Note(SiegeEvent.ShardsFly, body.X, enemy.MiddleY, body.Z);
            }
            if (!enemy.Wild && !enemy.Prowls) return;
            var (item, many) = Spoils(enemy.Kind);
            if (many > 0) run.Give(item, many);
            if (enemy.Kind == EnemyKind.Boar || enemy.Kind == EnemyKind.Wolf) run.Give(Block.Hide, 2);
        }

        void Recover()
        {
            Poison = Aflame = Cold = Bound = shoveX = shoveZ = 0f;
            RestFromDuel();
            clouds.Clear();
        }
    }
}
