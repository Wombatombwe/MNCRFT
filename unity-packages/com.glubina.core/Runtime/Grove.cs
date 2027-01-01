using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    /// <summary>What came of planting a sapling.</summary>
    public enum Planting : byte { Fine, NoSoil, TooClose }

    /// <summary>
    /// The trees the player has planted. A sapling becomes young, then middling, then grown, each after the same number of
    /// days, also while nobody is near. Trees of the land stay as old as they are.
    /// </summary>
    public sealed class Grove
    {
        /// <summary>Days of the game that a tree stays at each age before it is grown.</summary>
        public const float DaysForAnAge = 2f;

        readonly World world;
        /// <summary>When each of them is next to grow, by the clock of the siege.</summary>
        readonly Dictionary<Cell, float> due = new Dictionary<Cell, float>();
        readonly List<Cell> ready = new List<Cell>();

        internal Grove(World world) => this.world = world;

        /// <summary>How many of the planted are still growing.</summary>
        public int Count => due.Count;
        static float Wait => DaysForAnAge * Siege.DayLength;

        /// <summary>Whether a kind takes root in a block: cacti only in sand, palms in sand and earth, all others in earth. Nothing grows out of anything else.</summary>
        public static bool Suits(TreeKind kind, Block ground) => IsSand(ground) ? kind == TreeKind.Cactus || kind == TreeKind.Palm : kind != TreeKind.Cactus && IsEarth(ground);

        static bool IsSand(Block block) => block == Block.Sand || block == Block.RedSand;

        /// <summary>All kinds of earth there are. A new one is to be added here; whatever is not named is forbidden.</summary>
        static bool IsEarth(Block block) => block == Block.Grass || block == Block.Dirt || block == Block.Mud || block == Block.Mycelium || block == Block.Tilled;

        // ---- The place of a tree

        static readonly float Widest = MostOf(i => i.Wide), Tallest = MostOf(i => i.Tall);

        static float MostOf(Func<TreeInfo, float> what)
        {
            float most = 0f;
            for (int i = 1; i < Trees.Count; i++) most = Math.Max(most, what(Trees.Info((TreeKind)i)));
            return most;
        }

        /// <summary>
        /// The foot of a tree whose place reaches into the one that a sapling will need when it is grown, or null. Around every
        /// tree, planted or wild, as much is its own as its kind takes when grown.
        /// </summary>
        public static Cell? Crowding(World world, Cell c, TreeKind kind)
        {
            TreeInfo mine = Trees.Info(kind);
            int reach = (int)Math.Ceiling(mine.Wide + Widest), least = Math.Max(0, c.Y - (int)Tallest), most = c.Y + mine.Tall;
            Cell? nearest = null;
            float best = float.MaxValue;
            for (int z = -reach; z <= reach; z++)
            for (int x = -reach; x <= reach; x++)
            {
                float away = (float)Math.Sqrt(x * x + z * z);
                if (away >= mine.Wide + Widest || away >= best || !world.Contains(new Cell(c.X + x, c.Y, c.Z + z))) continue;
                for (int y = least; y < most; y++)
                {
                    var at = new Cell(c.X + x, y, c.Z + z);
                    Block block = world.Get(at);
                    if (block != Block.Tree && block != Block.Sapling) continue;
                    TreeInfo other = Trees.Info(Trees.KindOf(world.Look(at)));
                    // One in a cave far below is no neighbour.
                    if (away >= mine.Wide + other.Wide || y + other.Tall <= c.Y) continue;
                    (nearest, best) = (at, away);
                    break;
                }
            }
            return nearest;
        }

        // ---- Growing

        internal void Add(Cell c, float clock) => due[c] = clock + Wait;

        /// <summary>Lets those grow whose time has come. One that has no room, or someone in its place, waits for it.</summary>
        internal void Grow(float clock, Cell player)
        {
            if (due.Count == 0) return;
            ready.Clear();
            foreach (KeyValuePair<Cell, float> one in due)
                if (one.Value <= clock) ready.Add(one.Key);
            foreach (Cell c in ready)
                // Land that is away keeps its trees; they make up for it when it comes back.
                while (world.Contains(c) && due.TryGetValue(c, out float when) && when <= clock)
                {
                    TreeAge age = Trees.AgeAt(world, c);
                    Block block = world.Get(c);
                    if (block != Block.Sapling && block != Block.Tree || age == TreeAge.Grown)
                    {
                        due.Remove(c);
                        break;
                    }
                    if (!Step(c, Trees.KindAt(world, c), age == TreeAge.Middle ? TreeAge.Grown : age + 1, player)) break;
                    if (age == TreeAge.Middle) due.Remove(c);
                    else due[c] = when + Wait;
                }
        }

        /// <summary>Helps a planted tree on by an age, or to the end. It needs the same room as when it grows by itself.</summary>
        internal Feeding Feed(Cell c, bool whole, float clock, Cell player)
        {
            TreeAge age = Trees.AgeAt(world, c);
            if (!due.ContainsKey(c) || age == TreeAge.Grown) return Feeding.Grown;
            TreeAge next = whole || age == TreeAge.Middle ? TreeAge.Grown : age + 1;
            if (!Step(c, Trees.KindAt(world, c), next, player)) return Feeding.NoRoom;
            if (next == TreeAge.Grown) due.Remove(c);
            else due[c] = clock + Wait;
            return Feeding.Fine;
        }

        bool Step(Cell c, TreeKind kind, TreeAge next, Cell player)
        {
            foreach (var (step, _, _) in Trees.Cells(kind, next))
            {
                Cell at = c + step;
                if (!world.Contains(at)) return false;
                if (at.Equals(player) || at.Equals(player.Up)) return false;
                if (world.Get(at) != Block.Air && !Trees.Foot(world, at).Equals(c)) return false;
            }
            // Under a roof it stays as it is until the roof is gone.
            TreeInfo info = Trees.Info(kind, next);
            for (int y = 1; y < info.Tall; y++)
            {
                Cell at = c + new Cell(0, y, 0);
                Block block = world.Get(at);
                if (Blocks.IsSolid(block) && !Blocks.IsLeaves(block) && !Trees.Foot(world, at).Equals(c)) return false;
            }
            foreach (var (step, block, look) in Trees.Cells(kind, next)) world.Set(c + step, block, look);
            return true;
        }

        // ---- Saves

        internal void Write(BinaryWriter to)
        {
            to.Write(due.Count);
            foreach (KeyValuePair<Cell, float> one in due)
            {
                to.Write(one.Key);
                to.Write(one.Value);
            }
        }

        internal void Read(BinaryReader from)
        {
            int count = from.ReadInt32();
            if (count < 0) throw new InvalidDataException("Bad trees.");
            for (int i = 0; i < count; i++)
            {
                Cell c = from.ReadCell();
                due[c] = from.ReadSingle();
            }
        }
    }
}
