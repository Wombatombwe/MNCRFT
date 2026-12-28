using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    // Both are saved: append only.
    public enum SiteKind : byte { Trader, Gnome, Chest }
    public enum SiteState : byte { Waiting, Fighting, Done }

    /// <summary>What a trader may offer. Each one sells a thing once.</summary>
    public enum Deal { Secret, Healing, Supplies, Iron, Crystals }

    /// <summary>A place in the mine where something happens. Its cell holds <see cref="Block.Site"/> until it is done.</summary>
    public sealed class Site
    {
        public readonly SiteKind Kind;
        public readonly Cell Cell;
        public SiteState State { get; internal set; }
        /// <summary>The player has been near enough to hear it.</summary>
        public bool Heard { get; internal set; }
        internal int Sold;

        internal Site(SiteKind kind, Cell cell)
        {
            Kind = kind;
            Cell = cell;
        }
    }

    /// <summary>A rescued gnome who stands by the Hearth and shoots at attackers.</summary>
    public sealed class Helper
    {
        public Cell Post { get; internal set; }
        public float FaceX { get; internal set; }
        public float FaceZ { get; internal set; }
        internal float Rest;
    }

    public static partial class Generator
    {
        public const int MostSites = 12;
        const int SiteRoom = 16, SiteToHeart = 26;

        /// <summary>
        /// Spreads the sites evenly over the depth, not far from the camp. The first three are close to it and one of each
        /// kind, so every run shows all of them early. Small worlds get fewer.
        /// </summary>
        static void Sites(World world, int seed)
        {
            var random = new Random(unchecked(seed * 7919 + 17));
            int half = world.SizeX / 2, highest = Ground(world) - 10, lowest = 14;
            float far = Math.Min(60f, half - 10f);
            var kinds = new[] { SiteKind.Trader, SiteKind.Gnome, SiteKind.Chest };
            for (int i = 0; i < MostSites && highest > lowest; i++)
            {
                if (i % 3 == 0)
                    for (int k = 2; k > 0; k--)
                    {
                        int j = random.Next(k + 1);
                        (kinds[k], kinds[j]) = (kinds[j], kinds[k]);
                    }
                for (int attempt = 0; attempt < 40; attempt++)
                {
                    int y = highest - (int)((i + random.NextDouble()) / MostSites * (highest - lowest));
                    double angle = random.NextDouble() * Math.PI * 2;
                    double away = 12 + (Math.Min(i < 3 ? 34f : 60f, far) - 12) * Math.Sqrt(random.NextDouble());
                    var c = new Cell(half + (int)(Math.Cos(angle) * away), y, half + (int)(Math.Sin(angle) * away));
                    if (away < 12 || Between(c, world.Heart) < SiteToHeart || world.Sites.Exists(s => Between(s.Cell, c) < SiteRoom)) continue;
                    if (kinds[i % 3] == SiteKind.Gnome) Rubbish(world, c, random);
                    else if (kinds[i % 3] == SiteKind.Trader) Room(world, c, 2, 3, 2);
                    else Room(world, c, 3, 4, 2);
                    if (kinds[i % 3] == SiteKind.Trader)
                    {
                        world.Set(c + new Cell(-2, 0, 0), Block.Torch);
                        world.Set(c + new Cell(2, 0, 0), Block.Torch);
                    }
                    if (kinds[i % 3] == SiteKind.Chest)
                        for (int z = -1; z <= 1; z++)
                        for (int x = -1; x <= 1; x++) world.Set(c + new Cell(x, -1, z), Block.Vault);
                    world.Set(c, Block.Site);
                    world.Sites.Add(new Site(kinds[i % 3], c));
                    break;
                }
            }
        }

        internal static float Between(Cell a, Cell b)
        {
            float x = a.X - b.X, y = a.Y - b.Y, z = a.Z - b.Z;
            return (float)Math.Sqrt(x * x + y * y + z * z);
        }

        // Planks above and four pillars: nothing here falls by itself.
        static void Room(World world, Cell middle, int reach, int height, int pillar)
        {
            for (int z = -reach; z <= reach; z++)
            for (int x = -reach; x <= reach; x++)
            {
                Cell floor = middle + new Cell(x, -1, z);
                if (!world.IsSolid(floor) || world.Get(floor) == Block.Gravel || world.Get(floor) == Block.Rubble) world.Set(floor, Block.Timber);
                bool post = Math.Abs(x) == pillar && Math.Abs(z) == pillar;
                // A pillar over a cave goes on down to its bottom.
                for (Cell c = floor.Down; post && c.Y > 0 && !world.IsSolid(c); c = c.Down) world.Set(c, Block.Support);
                for (int y = 0; y < height; y++) world.Set(middle + new Cell(x, y, z), post ? Block.Support : Block.Air);
                world.Set(middle + new Cell(x, height, z), Block.Timber);
            }
        }

        static void Rubbish(World world, Cell middle, Random random)
        {
            for (int y = -2; y <= 2; y++)
            for (int z = -2; z <= 2; z++)
            for (int x = -2; x <= 2; x++)
                if (x * x + y * y + z * z <= 6) world.Set(middle + new Cell(x, y, z), random.Next(4) == 0 ? Block.Gravel : Block.Rubble);
        }
    }

    /// <summary>
    /// Meetings in the mine. A trader swaps ores for things that cannot be made. A gnome dug out of a cave-in goes to the
    /// camp and shoots during sieges. A cursed chest opens for blood, or for a fight with everyone it calls.
    /// </summary>
    public sealed partial class Siege
    {
        public const float HearReach = 28f;
        public const float BloodPrice = 45f;
        public const int MostHelpers = 8;
        public const float HelperReach = 16f, HelperEvery = 1.5f, HelperDamage = 7f;
        const float AmbushLeave = 26f;

        static readonly Cell[] Posts =
        {
            new Cell(2, 0, 2), new Cell(-2, 0, -2), new Cell(-2, 0, 2), new Cell(2, 0, -2),
            new Cell(3, 0, 0), new Cell(-3, 0, 0), new Cell(0, 0, 3), new Cell(1, 0, -3)
        };

        readonly List<Helper> helpers = new List<Helper>();
        Site fighting;

        public IReadOnlyList<Helper> Helpers => helpers;
        /// <summary>The chest whose guests are being fought, or null.</summary>
        public Site Ambush => fighting;

        /// <summary>The unfinished site in a cell, or null.</summary>
        public Site SiteAt(Cell c)
        {
            foreach (Site site in world.Sites)
                if (site.State != SiteState.Done && site.Cell.Equals(c)) return site;
            return null;
        }

        /// <summary>The nearest unfinished site the player can hear from under the ground, or null.</summary>
        public Site Nearby(Body player)
        {
            if (player.Y > Generator.Ground(world) - 3) return null;
            Site nearest = null;
            float least = HearReach;
            foreach (Site site in world.Sites)
            {
                float away = Generator.Between(site.Cell, player.Feet);
                if (site.State == SiteState.Done || away >= least) continue;
                least = away;
                nearest = site;
            }
            return nearest;
        }

        void WatchSites(Body player)
        {
            if (fighting != null && Generator.Between(fighting.Cell, player.Feet) > AmbushLeave)
            {
                // Running away saves the player, not the loot.
                enemies.RemoveAll(e => e.Ambush);
                Note(SiegeEvent.AmbushFades, fighting.Cell);
                fighting.State = SiteState.Waiting;
                fighting = null;
            }
            if (Attacked || Keeper != null || fighting != null) return;
            Site site = Nearby(player);
            if (site == null || site.Heard) return;
            site.Heard = true;
            Note(SiegeEvent.SiteHeard, site.Cell);
        }

        void Close(Site site)
        {
            site.State = SiteState.Done;
            world.Set(site.Cell, Block.Air);
        }

        bool Ready(Site site, SiteKind kind) => run.State == RunState.Playing && site.Kind == kind && site.State == SiteState.Waiting;

        // Trader.

        /// <summary>What a trader still has. The place decides it, so loading a save changes nothing.</summary>
        public List<Deal> Deals(Site site)
        {
            var goods = new List<Deal> { Deal.Healing, Deal.Supplies, Generator.LayerAt(world, site.Cell.Y) >= Layer.Stone ? Deal.Crystals : Deal.Iron };
            goods.RemoveAt(new Random(site.Cell.GetHashCode()).Next(goods.Count));
            goods.Insert(0, Deal.Secret);
            goods.RemoveAll(deal => (site.Sold & 1 << (int)deal) != 0);
            return goods;
        }

        public (Block what, int count) Price(Site site, Deal deal)
        {
            Layer layer = Generator.LayerAt(world, site.Cell.Y);
            switch (deal)
            {
                case Deal.Secret: return layer >= Layer.Crystal ? (Block.Crystal, 5) : (Block.Iron, 6);
                case Deal.Healing: return (Block.Coal, 3);
                case Deal.Supplies: return layer >= Layer.Stone ? (Block.Iron, 2) : (Block.Timber, 3);
                case Deal.Iron: return (Block.Coal, 6);
                default: return (Block.Iron, 5);
            }
        }

        public bool CanBuy(Site site, Deal deal)
        {
            var (what, count) = Price(site, deal);
            return Ready(site, SiteKind.Trader) && Deals(site).Contains(deal) && run.Count(what) >= count
                && (deal != Deal.Healing || run.Health < run.HealthLimit);
        }

        public bool Buy(Site site, Deal deal)
        {
            if (!CanBuy(site, deal)) return false;
            var (what, count) = Price(site, deal);
            run.Give(what, -count);
            switch (deal)
            {
                case Deal.Secret:
                    run.GiveBonus();
                    break;
                case Deal.Healing:
                    run.Rest(run.HealthLimit, 0f);
                    break;
                case Deal.Supplies:
                    run.Give(Block.Support, 6);
                    run.Give(Block.Torch, 8);
                    run.Rest(0f, run.OilLimit);
                    break;
                case Deal.Iron:
                    run.Give(Block.Iron, 4);
                    break;
                default:
                    run.Give(Block.Crystal, 3);
                    break;
            }
            site.Sold |= 1 << (int)deal;
            if (Deals(site).Count == 0) Close(site);
            return true;
        }

        // Gnome.

        public bool Rescue(Site site)
        {
            if (!Ready(site, SiteKind.Gnome)) return false;
            Close(site);
            AddHelper();
            return true;
        }

        void AddHelper()
        {
            if (helpers.Count >= MostHelpers) return;
            Cell side = Posts[helpers.Count], post = world.Hearth + side;
            float length = (float)Math.Sqrt(side.X * side.X + side.Z * side.Z);
            // They look outwards, with their backs to the fire.
            helpers.Add(new Helper { Post = Generator.TopCell(world, post.X, post.Z), FaceX = side.X / length, FaceZ = side.Z / length, Rest = 0.4f * helpers.Count });
        }

        void Help(float seconds)
        {
            for (int i = 0; i < helpers.Count; i++)
            {
                Helper helper = helpers[i];
                Cell post = world.Hearth + Posts[i];
                // He climbs on whatever is built or dug there.
                helper.Post = Generator.TopCell(world, post.X, post.Z);
                if (!Attacked) continue;
                helper.Rest -= seconds;
                if (helper.Rest > 0f) continue;
                float x = helper.Post.X + 0.5f, y = helper.Post.Y + 0.95f, z = helper.Post.Z + 0.5f, least = HelperReach;
                Enemy target = null;
                foreach (Enemy enemy in enemies)
                {
                    float away = Away(enemy, x, y, z);
                    if (enemy.Guard || enemy.Health <= 0f || away >= least || !Free(x, y, z, enemy.Body.X, enemy.MiddleY, enemy.Body.Z)) continue;
                    least = away;
                    target = enemy;
                }
                if (target == null) continue;
                float flight = least / ArrowSpeed;
                // Aims ahead of a running target and a little above, for the fall of the arrow.
                bool still = target.Swing > 0f;
                float dx = target.Body.X + (still ? 0f : target.FaceX * target.Info.Speed * flight) - x;
                float dz = target.Body.Z + (still ? 0f : target.FaceZ * target.Info.Speed * flight) - z;
                float dy = target.MiddleY - y + ArrowGravity / 2f * flight * flight;
                float length = Math.Max(0.1f, (float)Math.Sqrt(dx * dx + dy * dy + dz * dz));
                missiles.Add(new Missile
                {
                    Kind = MissileKind.Arrow, X = x, Y = y, Z = z, SpeedX = dx / length * ArrowSpeed, SpeedY = dy / length * ArrowSpeed,
                    SpeedZ = dz / length * ArrowSpeed, Damage = HelperDamage
                });
                float flat = Math.Max(0.1f, (float)Math.Sqrt(dx * dx + dz * dz));
                helper.FaceX = dx / flat;
                helper.FaceZ = dz / flat;
                helper.Rest = HelperEvery;
                Note(SiegeEvent.HelperShoots, x, y, z);
            }
        }

        // Chest.

        /// <summary>What a cursed chest holds. The shards are only for those who fight.</summary>
        public (int iron, int crystals, int coal, int shards) Loot(Site site)
        {
            switch (Generator.LayerAt(world, site.Cell.Y))
            {
                case Layer.Stone: return (5, 2, 4, 8);
                case Layer.Crystal: return (4, 5, 4, 10);
                case Layer.Ember: return (4, 8, 6, 12);
                default: return (4, 0, 4, 6);
            }
        }

        /// <summary>Who comes when a chest at this depth is opened by force.</summary>
        public static List<EnemyKind> Guests(Layer layer)
        {
            int deep = Math.Max(0, (int)layer - (int)Layer.Roots);
            var guests = new List<EnemyKind>();
            for (int i = 0; i < 4 + 2 * deep; i++) guests.Add(EnemyKind.Crawler);
            for (int i = 0; i < deep; i++) guests.Add(EnemyKind.Spitter);
            for (int i = 1; i < deep; i++) guests.Add(EnemyKind.Brute);
            return guests;
        }

        public bool CanBleed => run.Health > BloodPrice;

        /// <summary>Opens a cursed chest for the player's own blood: no fight, but no shards either.</summary>
        public bool Bleed(Site site)
        {
            if (!Ready(site, SiteKind.Chest) || fighting != null || !CanBleed) return false;
            run.Damage(BloodPrice);
            Empty(site, false);
            return true;
        }

        /// <summary>Opens a cursed chest by force. It gives its things when all who came are dead.</summary>
        public bool Challenge(Site site, Body player)
        {
            if (!Ready(site, SiteKind.Chest) || fighting != null) return false;
            var free = new List<Cell>();
            for (int z = -3; z <= 3; z++)
            for (int x = -3; x <= 3; x++)
            {
                Cell c = site.Cell + new Cell(x, 0, z);
                float px = c.X + 0.5f - player.X, pz = c.Z + 0.5f - player.Z;
                if (world.IsSolid(c.Down) && !world.IsSolid(c) && !world.IsSolid(c.Up) && px * px + pz * pz > 5f) free.Add(c);
            }
            foreach (EnemyKind kind in Guests(Generator.LayerAt(world, site.Cell.Y)))
            {
                EnemyInfo info = EnemyInfo.Of(kind);
                Cell at = free.Count > 0 ? free[random.Next(free.Count)] : site.Cell.Up;
                free.Remove(at);
                enemies.Add(new Enemy(kind, new Body(world, at, info.HalfWidth, info.Height)) { Guard = true, Ambush = true, Rest = 1.2f });
            }
            site.State = SiteState.Fighting;
            fighting = site;
            return true;
        }

        void CheckAmbush()
        {
            if (fighting == null || enemies.Exists(e => e.Ambush)) return;
            Site site = fighting;
            fighting = null;
            Empty(site, true);
            Note(SiegeEvent.AmbushBeaten, site.Cell);
        }

        void Empty(Site site, bool shards)
        {
            var loot = Loot(site);
            run.Give(Block.Iron, loot.iron);
            run.Give(Block.Crystal, loot.crystals);
            run.Give(Block.Coal, loot.coal);
            if (shards) run.Find(loot.shards);
            Close(site);
        }

        // A fight for a chest is not saved: after loading it is closed again.
        void WriteSites(BinaryWriter to)
        {
            to.Write(helpers.Count);
            to.Write(world.Sites.Count);
            foreach (Site site in world.Sites)
            {
                to.Write((byte)site.Kind);
                to.Write(site.Cell.X);
                to.Write(site.Cell.Y);
                to.Write(site.Cell.Z);
                to.Write(site.State == SiteState.Done);
                to.Write(site.Heard);
                to.Write(site.Sold);
            }
        }

        void ReadSites(BinaryReader from)
        {
            int saved = from.ReadInt32(), count = from.ReadInt32();
            if (saved < 0 || saved > MostHelpers || count < 0 || count > MostSaved) throw new InvalidDataException("Bad sites.");
            for (int i = 0; i < saved; i++) AddHelper();
            for (int i = 0; i < count; i++)
            {
                byte kind = from.ReadByte();
                var cell = new Cell(from.ReadInt32(), from.ReadInt32(), from.ReadInt32());
                if (kind > (byte)SiteKind.Chest || !world.Contains(cell)) throw new InvalidDataException("Bad site.");
                world.Sites.Add(new Site((SiteKind)kind, cell)
                {
                    State = from.ReadBoolean() ? SiteState.Done : SiteState.Waiting, Heard = from.ReadBoolean(), Sold = from.ReadInt32()
                });
            }
        }

        const int MostSaved = 256;
    }
}
