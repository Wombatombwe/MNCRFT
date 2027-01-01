using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    public static partial class Generator
    {
        /// <summary>Whether a plant can live on a block.</summary>
        internal static bool IsSoil(Block block) => block == Block.Grass || block == Block.Dirt || block == Block.Timber || block == Block.Gravel || block == Block.Rubble
            || block == Block.Moss || block == Block.Mycelium || block == Block.Mud || block == Block.Tilled;

        /// <summary>Berry bushes in the meadows and glowing mushrooms in the caves.</summary>
        internal static void Grow(World world, int seed)
        {
            var random = new Random(unchecked(seed * 6101 + 5));
            int width = world.SizeX, ground = Ground(world);
            for (int i = width * width / 420; i > 0; i--)
            {
                int x = random.Next(4, width - 4), z = random.Next(4, width - 4);
                for (int k = random.Next(1, 4); k > 0; k--)
                {
                    Cell c = TopCell(world, x + random.Next(-2, 3), z + random.Next(-2, 3));
                    if (FromCamp(world, c.X, c.Z) > 7f && world.Water(c) == 0 && world.Get(c) == Block.Air && world.Get(c.Down) == Block.Grass) world.Set(c, Block.BerryBush);
                }
            }
            for (int i = width * width / 32; i > 0; i--)
            {
                var c = new Cell(random.Next(3, width - 3), random.Next(8, ground - 9), random.Next(3, width - 3));
                if (world.Get(c) != Block.Air || world.Water(c) > 0 || world.Gas(c) > 0 || Between(c, world.Heart) < HallRadius + 5) continue;
                while (!world.Bears(c)) c = c.Down;
                for (int k = random.Next(1, 4); k > 0; k--)
                {
                    Cell at = c + new Cell(random.Next(-1, 2), 0, random.Next(-1, 2));
                    Block under = world.Get(at.Down);
                    if (world.Get(at) == Block.Air && world.Water(at) == 0 && world.Gas(at) == 0 && (IsSoil(under) || under == Block.Stone || under == Block.Slate || under == Block.Basalt)) world.Set(at, Block.Mushroom);
                }
            }
        }

        /// <summary>A free place to stand near a cell, on the same floor of a house or a mine, or null.</summary>
        internal static Cell? Beside(World world, Cell middle, Cell wish, int reach)
        {
            Cell? best = null;
            float least = float.MaxValue;
            for (int y = -reach; y <= reach; y++)
            for (int z = -reach; z <= reach; z++)
            for (int x = -reach; x <= reach; x++)
            {
                Cell c = middle + new Cell(x, y, z);
                if ((x == 0 && z == 0) || !world.Contains(c) || !world.Bears(c) || world.IsSolid(c) || world.IsSolid(c.Up)) continue;
                float away = Between(c, wish) + 2f * Math.Abs(y);
                if (away >= least) continue;
                least = away;
                best = c;
            }
            return best;
        }
    }

    public sealed partial class Run
    {
        public const float MaxFood = 100f, Hungry = 20f, WellFed = 60f, FoodLasts = 900f, StarvedTo = 15f;
        const float StarveDamage = 1f, Mending = 0.8f, MendAfter = 6f;

        /// <summary>0..<see cref="MaxFood"/>. Well fed, wounds close by themselves; with nothing left health runs down.</summary>
        public float Food { get; private set; } = MaxFood;
        float unhurt;

        /// <summary>Set by the siege: the fire is near enough to cook on.</summary>
        public bool ByFire { get; internal set; }
        /// <summary>Where the things of the dead player lie, or null.</summary>
        public Cell? Pack { get; private set; }
        readonly int[] packed = new int[Blocks.Kinds];

        /// <summary>The Heart has been taken: the great aim is reached, and life goes on.</summary>
        public bool HasHeart => items[(int)Block.Heart] > 0;

        /// <summary>How much food and health a thing gives, or nothing when it cannot be eaten.</summary>
        public static (float food, float health) Meal(Block item)
        {
            switch (item)
            {
                case Block.Berries: return (9f, 0f);
                case Block.Mushroom: return (7f, 0f);
                case Block.Stew: return (55f, 30f);
                case Block.Meat: return (26f, 4f);
                default: return (Crops.Info(Crops.FruitOf(item)).Food, 0f);
            }
        }

        /// <summary>Whether there is anything to eat.</summary>
        public bool HasFood
        {
            get
            {
                for (CropKind kind = (CropKind)1; (int)kind < Crops.Count; kind++)
                    if (Crops.Info(kind).Food > 0f && Count(Crops.Fruit(kind)) > 0) return true;
                return Count(Block.Berries) + Count(Block.Mushroom) + Count(Block.Meat) + Count(Block.Stew) > 0;
            }
        }

        public bool Eat(Block item)
        {
            var (food, health) = Meal(item);
            if (State != RunState.Playing || food <= 0f || Count(item) == 0 || (Food >= MaxFood - 1f && Health >= HealthLimit)) return false;
            items[(int)item]--;
            Food = Math.Min(MaxFood, Food + food);
            Health = Math.Min(HealthLimit, Health + health);
            return true;
        }

        /// <summary>Eats what suits the moment: a stew when wounded or starving, berries otherwise. Returns what was eaten.</summary>
        public Block? Eat()
        {
            bool much = Food < 45f || Health < HealthLimit * 0.5f;
            foreach (Block item in much ? new[] { Block.Stew, Block.Meat } : new[] { Block.Berries, Block.Meat })
                if (Eat(item)) return item;
            // Of the fields: what the kitchen will not miss, never the last one that could be planted.
            for (CropKind kind = (CropKind)1; (int)kind < Crops.Count; kind++)
                if (Count(Crops.Fruit(kind)) > (Crops.Sown(Crops.Fruit(kind)) != CropKind.None ? 1 : 0) && Eat(Crops.Fruit(kind))) return Crops.Fruit(kind);
            foreach (Block item in much ? new[] { Block.Berries, Block.Mushroom } : new[] { Block.Mushroom, Block.Stew })
                if (Eat(item)) return item;
            return null;
        }

        /// <summary>Shards already paid out for this world.</summary>
        public int Paid { get; set; }

        /// <summary>Picks a ripe bush clean. It bears again after a while.</summary>
        public bool Pick(Cell c)
        {
            if (State != RunState.Playing || World.Get(c) != Block.BerryBush) return false;
            World.Set(c, Block.Bush);
            items[(int)Block.Berries] += 2 + (c.GetHashCode() & 1);
            return true;
        }

        void Live(float seconds)
        {
            unhurt += seconds;
            Food = Math.Max(0f, Food - seconds * MaxFood / FoodLasts * Less(Perk.Stomach, 0.25f) * (Has(Relic.OldRoot) ? Relics.Fast : 1f));
            if (Food <= 0f) Health = Health > StarvedTo ? Math.Max(StarvedTo, Health - StarveDamage * seconds) : Health;
            else if (Food > WellFed && unhurt > MendAfter) Health = Math.Min(HealthLimit, Health + Mending * seconds);
        }

        /// <summary>Goes on after the Heart has been taken.</summary>
        public void GoOn()
        {
            if (State == RunState.Won) State = RunState.Playing;
        }

        /// <summary>Leaves everything carried in a pack at a cell; what lay in an older pack moves there too. Tools and weapons, the Heart and the Hearth stay, and so does what is worn.</summary>
        internal void Drop(Cell at)
        {
            Pack = at;
            for (int i = 0; i < Blocks.Kinds; i++)
            {
                if (i == (int)Block.Heart || i == (int)Block.Hearth || i == (int)Block.Pick || i == (int)Block.Weapon || Blocks.IsArm((Block)i)) continue;
                packed[i] += items[i];
                items[i] = 0;
            }
        }

        internal void PickUp()
        {
            Pack = null;
            for (int i = 0; i < Blocks.Kinds; i++)
            {
                items[i] += packed[i];
                packed[i] = 0;
            }
        }

        /// <summary>As at the beginning of a day: for the next fight in an arena.</summary>
        internal void Refresh()
        {
            Wake();
            Health = HealthLimit;
            Oil = OilLimit;
            Food = Math.Max(Food, 100f);
        }

        internal void Wake()
        {
            State = RunState.Playing;
            Health = HealthLimit * 0.7f;
            Food = Math.Max(Food, 50f);
            Oil = Math.Max(Oil, OilLimit * 0.5f);
            LampOn = true;
            InDark = 0f;
            StopMining();
        }
    }

    /// <summary>
    /// Living in the land: noise that calls up those who live below, plants that grow again, death and waking up at home.
    /// </summary>
    public sealed partial class Siege
    {
        public const float SeekReach = 48f, NoiseLoud = 0.7f;
        const float NoiseFades = 1f / 500f, PlantsEvery = 4f, BushTime = 260f, SporeTime = 240f, SporeReach = 40f, Calm = 25f;
        const int Colony = 6;

        readonly List<Cell> bushes = new List<Cell>(), mushrooms = new List<Cell>();
        float plantsIn = PlantsEvery;
        Grove grove;
        /// <summary>The trees the player has planted.</summary>
        public Grove Grove => grove ??= new Grove(world);
        Cell prey;

        /// <summary>0..1. Digging and blasts make noise; when it is full, someone comes to see.</summary>
        public float Noise { get; private set; }
        /// <summary>Hordes that have come and gone, beaten or not.</summary>
        public int Passed { get; private set; }

        void MakeNoise(float amount) => Noise = Math.Min(1f, Noise + amount * (run.Suited(Mail.Hide) ? Armours.Quiet : 1f));
        /// <summary>How much of a blast gets through to the player.</summary>
        float Blunted => run.Suited(Mail.Basalt) ? Armours.Blunt : 1f;

        void WatchLand()
        {
            world.Follow(block => block == Block.Bush || block == Block.Mushroom, Plant, gone =>
            {
                bushes.RemoveAll(gone);
                mushrooms.RemoveAll(gone);
            });
            world.Changed += (c, old, now) =>
            {
                if (old == Block.Bush) bushes.Remove(c);
                if (old == Block.Mushroom) mushrooms.Remove(c);
                Plant(c, now);
            };
            run.Planted += c => Grove.Add(c, Clock);
            WatchFields();
            run.Broken += (c, block, blast) =>
            {
                MakeNoise(Blocks.Info(block).Hardness * (blast ? 0.003f : 0.006f));
                Wound(c);
            };
        }

        void Plant(Cell c, Block block)
        {
            if (block == Block.Bush) bushes.Add(c);
            else if (block == Block.Mushroom) mushrooms.Add(c);
        }

        void LiveOn(Body player, float seconds)
        {
            if (player.Grounded || world.Bears(player.Feet)) prey = player.Feet;
            run.ByFire = Near(player, WarmReach);
            if (Noise >= 1f && !Attacked && Keeper == null && fighting == null && UntilSiege > Calm) Prowl(player);
            Noise = Math.Max(0f, Noise - seconds * NoiseFades);

            plantsIn -= seconds;
            if (plantsIn > 0f) return;
            plantsIn = PlantsEvery;
            Grove.Grow(Clock, player.Feet);
            Fields.Tick(Clock);
            for (int i = bushes.Count - 1; i >= 0; i--)
                if (random.NextDouble() < PlantsEvery / BushTime) world.Set(bushes[i], Block.BerryBush);
            for (int i = mushrooms.Count - 1; i >= 0; i--)
            {
                Cell c = mushrooms[i];
                if (random.NextDouble() < PlantsEvery / SporeTime && Generator.Between(c, player.Feet) < SporeReach) Spore(c);
            }
        }

        // A colony grows on soil in the dark, until it is crowded.
        void Spore(Cell from)
        {
            Cell to = from + new Cell(random.Next(-2, 3), random.Next(-1, 2), random.Next(-2, 3));
            if (world.Get(to) != Block.Air || !Generator.IsSoil(world.Get(to.Down)) || run.Light.Sky(to) > 3 || run.Light.Lamp(to) > MushroomDark) return;
            int near = 0;
            foreach (Cell c in mushrooms)
                if (Generator.Between(c, to) < 3.5f) near++;
            if (near < Colony) world.Set(to, Block.Mushroom);
        }

        public const int MushroomDark = 8;

        /// <summary>Who comes to a noise.</summary>
        public static List<EnemyKind> Prowlers(int day, Layer layer)
        {
            var who = new List<EnemyKind>();
            for (int i = Math.Min(5, 2 + day / 4); i > 0; i--) who.Add(EnemyKind.Crawler);
            if (layer >= Layer.Crystal) who.Add(EnemyKind.Spitter);
            if (layer >= Layer.Ember) who.Add(EnemyKind.Brute);
            return who;
        }

        void Prowl(Body player)
        {
            Noise = 0.2f;
            List<EnemyKind> who = Prowlers(Day, Generator.LayerAt(world, player.Feet.Y));
            Join(who, LandOf(player), 2);
            foreach (EnemyKind kind in who)
            {
                Enemy enemy = Arrive(kind, player, random.NextDouble() * Math.PI * 2);
                enemy.Prowls = true;
            }
            Note(SiegeEvent.Prowlers, player.Feet);
        }

        /// <summary>Whether the player is out in the open or just below the ground.</summary>
        bool Above(Body player) => world.Endless ? world.Land.TopAt(player.Feet.X, player.Feet.Z) - player.Y < 5f : Generator.TopCell(world, Inside(player.Feet.X), Inside(player.Feet.Z)).Y - player.Y < 7f;

        int Inside(int at, int margin = 2) => world.Endless ? at : Math.Max(margin, Math.Min(world.SizeX - 1 - margin, at));

        /// <summary>
        /// Where someone who hunts the player starts from: over the land when the player is there, from a cave nearby
        /// when the player is below, and when there is none, right out of the rock.
        /// </summary>
        Cell Lair(Body player, double angle, bool flies)
        {
            Cell at = player.Feet;
            if (Above(player))
            {
                double away = world.Endless ? SpawnAway : Math.Min(SpawnAway, world.SizeX / 2 - 14);
                int x = Inside(at.X + (int)(Math.Cos(angle) * away)), z = Inside(at.Z + (int)(Math.Sin(angle) * away));
                // At the edge of the world they come from the other side.
                if (Math.Abs(x - at.X) + Math.Abs(z - at.Z) < away * 0.7)
                {
                    x = Inside(at.X - (int)(Math.Cos(angle) * away));
                    z = Inside(at.Z - (int)(Math.Sin(angle) * away));
                }
                Cell top = Generator.TopCell(world, x, z);
                return flies ? top + new Cell(0, 5, 0) : top;
            }
            for (int attempt = 0; attempt < 60; attempt++)
            {
                double turn = random.NextDouble() * Math.PI * 2, away = 11 + random.NextDouble() * 13;
                Cell c = at + new Cell((int)(Math.Cos(turn) * away), random.Next(-6, 7), (int)(Math.Sin(turn) * away));
                if (!world.Contains(c) || world.IsSolid(c) || world.IsSolid(c.Up) || !world.Bears(c) || Generator.Between(c, world.Heart) < Generator.HallRadius + 2 || paths.Far(c) == int.MaxValue) continue;
                if (!Free(c.X + 0.5f, c.Y + 0.8f, c.Z + 0.5f, player.X, player.Y + 1.5f, player.Z)) return c;
            }
            for (int attempt = 0; attempt < 12; attempt++, angle += 0.7)
            {
                Cell c = at + new Cell((int)(Math.Cos(angle) * 8), 0, (int)(Math.Sin(angle) * 8));
                if (!Burrow(c) || !Burrow(c.Up) || !world.Bears(c)) continue;
                world.Set(c, Block.Air);
                world.Set(c.Up, Block.Air);
                Wound(c);
                Wound(c.Up);
                Note(SiegeEvent.WallBreaks, c);
                return c;
            }
            return Generator.TopCell(world, Inside(at.X), Inside(at.Z));
        }

        bool Burrow(Cell c)
        {
            Block block = world.Get(c);
            return world.Contains(c) && block != Block.Bedrock && block != Block.Vault && block != Block.Heart && block != Block.Hearth && block != Block.Site && block != Block.Chest && !Blocks.IsTrap(block);
        }

        Enemy Arrive(EnemyKind kind, Body player, double angle)
        {
            EnemyInfo info = EnemyInfo.Of(kind);
            var enemy = new Enemy(kind, new Body(world, Lair(player, angle, Flies(kind)), info.HalfWidth, info.Height))
            {
                Turns = Flies(kind) && random.Next(2) == 0 ? -1f : 1f
            };
            enemies.Add(enemy);
            return enemy;
        }

        /// <summary>Brings a hunter who was left behind closer again. Prowlers give up instead.</summary>
        void Rejoin(Enemy enemy, Body player)
        {
            enemy.Idle = 0f;
            enemy.Goal = null;
            enemy.Nearest = int.MaxValue;
            if (enemy.Prowls) enemy.Gone = true;
            else enemy.Body.MoveTo(Lair(player, random.NextDouble() * Math.PI * 2, Flies(enemy.Kind)));
        }

        /// <summary>
        /// Wakes the dead player at home. What was carried lies in a pack at the place of death, and a horde that has
        /// won goes away without a reward.
        /// </summary>
        public void Revive(Body player)
        {
            if (run.State != RunState.Lost) return;
            Cell at = player.Feet;
            foreach (Site old in world.Sites.FindAll(s => s.Kind == SiteKind.Pack))
            {
                world.Set(old.Cell, Block.Air);
                world.Sites.Remove(old);
            }
            while (at.Y > 1 && world.Contains(at) && !world.Bears(at)) at = at.Down;
            if (!world.Contains(at) || world.Get(at) != Block.Air) at = Generator.Beside(world, player.Feet, player.Feet, 4) ?? Generator.TopCell(world, Inside(at.X), Inside(at.Z));
            run.Drop(at);
            world.Set(at, Block.Site);
            world.Sites.Add(new Site(SiteKind.Pack, at));
            enemies.RemoveAll(e => !e.Guard || e.Wild || e.Kind == EnemyKind.Shade);
            Recover();
            shots.Clear();
            Noise = 0f;
            if (Attacked)
            {
                coming.Clear();
                Learn();
                Depart(false);
            }
            run.Wake();
            world.Ensure(world.Hearth, Streaming.HomeReach);
            player.MoveTo(Generator.SpawnCell(world));
            prey = player.Feet;
        }

        /// <summary>Carts on their rails and a pack that waits for its owner are never put away with their land.</summary>
        IEnumerable<Cell> Anchors()
        {
            foreach (Cart cart in carts) yield return cart.Cell;
            foreach (Site site in world.Sites)
                if (site.Kind == SiteKind.Pack) yield return site.Cell;
        }

        public bool TakePack(Site site)
        {
            if (run.State != RunState.Playing || site.Kind != SiteKind.Pack || !world.Sites.Remove(site)) return false;
            world.Set(site.Cell, Block.Air);
            run.PickUp();
            return true;
        }
    }
}
