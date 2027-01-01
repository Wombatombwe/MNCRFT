using System;

namespace Glubina.Core
{
    /// <summary>A walled yard for trying out a fight: a small world of its own in which nothing else happens.</summary>
    public static class Arena
    {
        const int Width = 96, Height = 160, Wall = 5;
        /// <summary>From the middle to the wall.</summary>
        public const int Half = 11;
        /// <summary>How far the two stand from each other at the start.</summary>
        const int Apart = 5;

        /// <summary>The air cell over the middle of the yard.</summary>
        public static Cell Middle(World world) => new Cell(world.SizeX / 2, Generator.Ground(world) + 1, Half + 6);
        public static Cell Entry(World world) => Middle(world) + new Cell(0, 0, -Apart);

        /// <summary>Yard, walls and torches stand ready.</summary>
        public static World Build(int seed = 5)
        {
            World world = Generator.Create(seed, Width, Height);
            Cell middle = Middle(world);
            int edge = Half + 2;
            world.Sites.RemoveAll(s => Math.Abs(s.Cell.X - middle.X) <= edge && Math.Abs(s.Cell.Z - middle.Z) <= edge);
            for (int x = -edge; x <= edge; x++)
            for (int z = -edge; z <= edge; z++)
            {
                int far = Math.Max(Math.Abs(x), Math.Abs(z));
                bool wall = far > Half;
                // A tooth every second block, and a tower in every corner.
                bool corner = Math.Abs(x) > Half - 1 && Math.Abs(z) > Half - 1;
                int top = !wall && !corner ? 0 : corner ? Wall + 3 : far == edge ? Wall + 1 - (x + z & 1) : Wall;
                for (int y = -4; y < Height - 1 - middle.Y; y++)
                {
                    Block block = y >= top ? Block.Air : y >= 0 ? (y == 0 || y == top - 1 ? Block.Slate : Block.Bricks)
                        : y == -1 ? Floor(x, z) : Block.Stone;
                    Cell c = middle + new Cell(x, y, z);
                    if (world.Get(c) != block) world.Set(c, block);
                }
            }
            for (int along = -8; along <= 8; along += 4)
                foreach (Cell side in new[] { new Cell(along, 0, Half), new Cell(along, 0, -Half), new Cell(Half, 0, along), new Cell(-Half, 0, along) })
                    world.Set(middle + side, Block.Torch);
            return world;
        }

        /// <summary>Weapons of different weight to try, besides the hero's own, which is held.</summary>
        public static void Equip(Run run)
        {
            foreach (ArmKind kind in new[] { ArmKind.Sword, ArmKind.Spear, ArmKind.Mace, ArmKind.Greatsword })
                if (run.Count(Arms.Of(kind, Ore.Iron)) == 0) run.Give(Arms.Of(kind, Ore.Iron), 1);
            run.Bag.Chosen = Math.Max(0, run.Bag.Find(Block.Weapon));
        }

        /// <summary>Rings on the ground tell how far away somebody is.</summary>
        static Block Floor(int x, int z)
        {
            int ring = (int)Math.Round(Math.Sqrt(x * x + z * z));
            return ring == 4 || ring == 9 ? Block.Slate : Block.Stone;
        }

        internal const int InARow = 7;
        /// <summary>So many find room between the walls.</summary>
        public const int Most = 3 * InARow;
        public static int Distance => Apart * 2;
    }

    public sealed partial class Siege
    {
        /// <summary>Only the fight itself goes on: no hordes, no clock, no life around.</summary>
        public bool Training { get; private set; }

        /// <summary>Turns this land into a place for training, for good.</summary>
        public void Train()
        {
            Training = true;
            Clock = DayLength * 0.3f;
        }

        /// <summary>Begins a fight anew: both sides fresh and in their places.</summary>
        public void Challenge(EnemyKind kind, int count, Body player)
        {
            if (!Training) throw new InvalidOperationException("Only in an arena.");
            if (count < 0 || count > Arena.Most) throw new ArgumentOutOfRangeException(nameof(count));
            enemies.Clear();
            called.Clear();
            shots.Clear();
            missiles.Clear();
            Recover();
            run.Refresh();
            specialRest = 0f;
            Cell entry = Arena.Entry(world);
            player.MoveTo(entry);
            EnemyInfo info = EnemyInfo.Of(kind);
            for (int i = 0; i < count; i++)
            {
                // Seven stand side by side, the next ones behind them.
                int place = i % Arena.InARow;
                Cell at = entry + new Cell((place + 1) / 2 * (place % 2 == 0 ? 3 : -3), 0, Arena.Distance + i / Arena.InARow * 2);
                enemies.Add(new Enemy(kind, new Body(world, at, info.HalfWidth, info.Height)) { Guard = true, FaceX = 0f, FaceZ = -1f, Rest = 0.8f + i * 1.2f });
            }
        }
    }
}
