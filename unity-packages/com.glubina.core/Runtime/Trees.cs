using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>
    /// Every kind of tree. The numbers are saved in worlds: append only. What a kind looks like is written in
    /// tools/BlenderScripts/tree_kinds.py under the same name.
    /// </summary>
    public enum TreeKind : byte
    {
        None = 0,
        Oak = 1,
        GoldOak = 2,
        GreatOak = 3,
        Birch = 4,
        GoldBirch = 5,
        Maple = 6,
        Cherry = 7,
        Acacia = 8,
        Willow = 9,
        Spruce = 10,
        SnowSpruce = 11,
        Redwood = 12,
        Palm = 13,
        Cactus = 14,
        DeadTree = 15,
        BurntTree = 16,
        Bamboo = 17,
        LanternTree = 18,
        /// <summary>Small ones for yards and glades.</summary>
        YoungOak = 19,
        YoungCherry = 20
    }

    /// <summary>How old a tree is. Saved in worlds; a grown one is 0, as all were before they could grow.</summary>
    public enum TreeAge : byte
    {
        Grown = 0,
        Sapling = 1,
        Young = 2,
        Middle = 3
    }

    /// <summary>What a kind of tree is for the rules of the world.</summary>
    public readonly struct TreeInfo
    {
        /// <summary>What the trunk gives, and how many; a third of it stays in the stump.</summary>
        public readonly Block Wood;
        public readonly int Logs;
        /// <summary>Cells of trunk one bumps into, from the ground. Above them is only the crown.</summary>
        public readonly int High;
        /// <summary>Half the width of that trunk.</summary>
        public readonly float Half;
        /// <summary>Seconds to fell it with the first tool.</summary>
        public readonly float Tough;
        /// <summary>The tallest of the kind: nothing may be in the way up to here.</summary>
        public readonly int Tall;
        /// <summary>How far the crown of a grown one reaches. Around every tree so much is its own, and no other is planted there.</summary>
        public readonly float Wide;
        /// <summary>Fruit that comes down with it, and shines as long as it hangs.</summary>
        public readonly int Fruit;
        /// <summary>What a tree that is not grown gives instead of wood.</summary>
        public readonly int Branches;

        public TreeInfo(Block wood, int logs, int high, float half, float tough, int tall, float wide, int fruit = 0, int branches = 0)
        {
            Wood = wood;
            Logs = logs;
            High = high;
            Half = half;
            Tough = tough;
            Tall = tall;
            Wide = wide;
            Fruit = fruit;
            Branches = branches;
        }
    }

    /// <summary>A tree that has just been felled.</summary>
    public readonly struct Fall
    {
        public readonly Cell Foot;
        public readonly TreeKind Kind;
        public readonly TreeAge Age;
        /// <summary>Where to, as a direction of length 1 along the ground.</summary>
        public readonly float X, Z;
        /// <summary>The stump came out with it.</summary>
        public readonly bool Uprooted;

        public Fall(Cell foot, TreeKind kind, TreeAge age, float x, float z, bool uprooted)
        {
            Foot = foot;
            Kind = kind;
            Age = age;
            X = x;
            Z = z;
            Uprooted = uprooted;
        }
    }

    /// <summary>
    /// A tree is one thing. Its foot is a cell <see cref="Block.Tree"/> that knows the kind and the age; the cells <see cref="Block.Bole"/>
    /// over and beside it only say where the foot is. Everything above is a picture: which of the shapes of its kind it has and
    /// how it is turned follows from the place. Felled, the foot becomes a <see cref="Block.Stump"/>. It begins as a
    /// <see cref="Block.Sapling"/>, see <see cref="Grove"/>.
    /// </summary>
    public static class Trees
    {
        /// <summary>How many shapes of every kind have been grown, see trees.py.</summary>
        public const int Shapes = 8;
        /// <summary>Height of a stump, where the trunk breaks.</summary>
        public const float Cut = 0.625f;

        static readonly TreeInfo[] Infos =
        {
            new TreeInfo(Block.Timber, 1, 1, 0.5f, 0.5f, 1, 0f),           // None: what is left of a tree without a foot
            new TreeInfo(Block.Timber, 6, 3, 0.40f, 2.6f, 7, 2.8f),          // Oak
            new TreeInfo(Block.Timber, 6, 3, 0.40f, 2.6f, 7, 2.8f),          // GoldOak
            new TreeInfo(Block.Timber, 14, 4, 0.50f, 5.0f, 11, 4.1f),        // GreatOak
            new TreeInfo(Block.Birch, 6, 4, 0.28f, 2.0f, 9, 1.8f),           // Birch
            new TreeInfo(Block.Birch, 6, 4, 0.28f, 2.0f, 9, 1.8f),           // GoldBirch
            new TreeInfo(Block.Maple, 7, 3, 0.36f, 2.8f, 8, 2.6f),           // Maple
            new TreeInfo(Block.Cherry, 5, 2, 0.34f, 2.2f, 6, 2.9f),          // Cherry
            new TreeInfo(Block.Acacia, 5, 2, 0.32f, 2.2f, 7, 3.7f),          // Acacia
            new TreeInfo(Block.Spruce, 7, 3, 0.45f, 3.0f, 7, 3.2f),          // Willow
            new TreeInfo(Block.Spruce, 8, 3, 0.35f, 2.8f, 12, 2.4f),         // Spruce
            new TreeInfo(Block.Spruce, 8, 3, 0.35f, 2.8f, 12, 2.5f),         // SnowSpruce
            new TreeInfo(Block.Redwood, 24, 7, 0.88f, 9.0f, 26, 3.0f),       // Redwood
            new TreeInfo(Block.Palm, 5, 3, 0.30f, 1.8f, 10, 2.0f),           // Palm
            new TreeInfo(Block.Cactus, 2, 2, 0.34f, 0.8f, 5, 0.9f),          // Cactus
            new TreeInfo(Block.Charwood, 3, 2, 0.30f, 1.4f, 6, 1.3f),        // DeadTree
            new TreeInfo(Block.Charwood, 5, 3, 0.34f, 1.8f, 9, 1.5f),        // BurntTree
            new TreeInfo(Block.Bamboo, 8, 3, 0.45f, 1.6f, 12, 2.2f),         // Bamboo
            new TreeInfo(Block.Timber, 5, 3, 0.34f, 2.4f, 7, 3.2f, 3),       // LanternTree
            new TreeInfo(Block.Timber, 0, 2, 0.26f, 1.2f, 5, 1.5f, 0, 3),          // YoungOak
            new TreeInfo(Block.Cherry, 0, 2, 0.26f, 1.2f, 5, 1.7f, 0, 3)           // YoungCherry
        };

        static readonly TreeInfo[][] Ages = { Infos, Array.ConvertAll(Infos, i => Less(i, 0f, 0f, 0)), Array.ConvertAll(Infos, i => Less(i, Math.Min(0.45f, 7f / i.Tall), 0.5f, 3)), Array.ConvertAll(Infos, i => Less(i, 0.7f, 0.7f, 6)) };

        // The same kind before it is grown: shorter and slimmer, and no wood in it yet.
        static TreeInfo Less(TreeInfo grown, float tall, float thick, int branches) => new TreeInfo(grown.Wood, 0, Math.Max(1, (int)(grown.High * tall + 0.5f)), Math.Max(0.15f, Math.Min(0.5f, grown.Half * thick)),
            Math.Max(0.4f, grown.Tough * thick * 0.7f), (int)Math.Ceiling(Math.Max(1f, grown.Tall * tall)), grown.Wide, 0, branches);

        public static int Count => Infos.Length;
        public static TreeInfo Info(TreeKind kind, TreeAge age = TreeAge.Grown) => Ages[(int)age][(int)kind < Infos.Length ? (int)kind : 0];

        /// <summary>A young tree that never grows, for yards and glades: it gives branches like all young ones.</summary>
        public static bool IsSmall(TreeKind kind) => kind == TreeKind.YoungOak || kind == TreeKind.YoungCherry;

        // ---- In the second byte of a cell: the kind in six bits, the age above them

        const int Kinds = 64;
        internal static ushort Look(TreeKind kind, TreeAge age) => (ushort)((int)kind | (int)age * Kinds);
        public static TreeKind KindOf(ushort look) => (TreeKind)(look % Kinds);
        public static TreeAge AgeOf(ushort look) => (TreeAge)(look / Kinds & 3);
        internal static TreeInfo Info(ushort look) => Info(KindOf(look), AgeOf(look));

        // ---- Saplings in the bag

        /// <summary>The sapling of a kind, as it is carried. Small ones for ever have none.</summary>
        public static Block Seed(TreeKind kind) => kind == TreeKind.None || IsSmall(kind) ? Block.Air : (Block)((int)Block.Branch + (int)kind);
        public static TreeKind KindOf(Block sapling) => Blocks.IsSapling(sapling) ? (TreeKind)((int)sapling - (int)Block.Branch) : TreeKind.None;

        // ---- Where it is

        // Where the foot is, seen from a cell of the trunk: nine ways along the ground in the low four bits, rows down above them.
        const int MostHigh = 16;
        static ushort Way(int dx, int dy, int dz) => (ushort)(dx + 1 + 3 * (dz + 1) | dy << 4);

        /// <summary>The cells of a tree: its foot first, then the rest of the trunk.</summary>
        internal static IEnumerable<(Cell step, Block block, ushort look)> Cells(TreeKind kind, TreeAge age = TreeAge.Grown)
        {
            TreeInfo info = Info(kind, age);
            yield return (default, Block.Tree, Look(kind, age));
            for (int y = 0; y < Math.Min(info.High, MostHigh); y++)
            {
                if (y > 0) yield return (new Cell(0, y, 0), info.Fruit > 0 && y == info.High - 1 ? Block.ShiningBole : Block.Bole, Way(0, y, 0));
                if (info.Half <= 0.5f) continue;
                foreach (Cell side in Cell.Sideways) yield return (new Cell(side.X, y, side.Z), Block.Bole, Way(side.X, y, side.Z));
            }
        }

        /// <summary>The foot of the tree or the stump that a cell belongs to, or the cell itself when there is none.</summary>
        public static Cell Foot(World world, Cell c)
        {
            if (!Blocks.IsBole(world.Get(c))) return c;
            Cell foot = FootOf(c, world.Look(c));
            Block there = world.Get(foot);
            return there == Block.Tree || there == Block.Stump ? foot : c;
        }

        internal static Cell FootOf(Cell c, ushort look) => new Cell(c.X - ((look & 15) % 3 - 1), c.Y - (look >> 4), c.Z - ((look & 15) / 3 - 1));

        public static TreeKind KindAt(World world, Cell c)
        {
            Cell foot = Foot(world, c);
            Block block = world.Get(foot);
            return block == Block.Tree || block == Block.Stump || block == Block.Sapling ? KindOf(world.Look(foot)) : TreeKind.None;
        }

        public static TreeAge AgeAt(World world, Cell c)
        {
            Cell foot = Foot(world, c);
            Block block = world.Get(foot);
            return block == Block.Sapling ? TreeAge.Sapling : block == Block.Tree || block == Block.Stump ? AgeOf(world.Look(foot)) : TreeAge.Grown;
        }

        internal static TreeInfo InfoAt(World world, Cell c) => Info(KindAt(world, c), AgeAt(world, c));

        /// <summary>Sets a tree into the world. False when something is in the way of its trunk.</summary>
        public static bool Plant(World world, Cell foot, TreeKind kind, TreeAge age = TreeAge.Grown)
        {
            foreach (var (step, _, _) in Cells(kind, age))
                if (!world.Contains(foot + step) || world.Get(foot + step) != Block.Air) return false;
            foreach (var (step, block, look) in Cells(kind, age)) world.Set(foot + step, block, look);
            return true;
        }

        /// <summary>Takes away what belongs to a foot that is no more, or all that stood above its stump.</summary>
        internal static void Clear(World world, Cell foot, ushort was, bool stump)
        {
            foreach (var (step, block, look) in Cells(KindOf(was), AgeOf(was)))
            {
                Cell c = foot + step;
                if (block == Block.Tree || stump && step.Y == 0 || !Blocks.IsBole(world.Get(c)) || world.Look(c) != look) continue;
                world.Set(c, Block.Air);
            }
        }

        /// <summary>The box of a trunk or a stump within a cell.</summary>
        internal static Box Wall(World world, Cell c)
        {
            Cell foot = Foot(world, c);
            Block block = world.Get(foot);
            if (block != Block.Tree && block != Block.Stump) return new Box(c.X, c.Y, c.Z, c.X + 1, c.Y + 1, c.Z + 1);
            float half = Info(world.Look(foot)).Half, x = foot.X + 0.5f, z = foot.Z + 0.5f;
            return new Box(Math.Max(c.X, x - half), c.Y, Math.Max(c.Z, z - half), Math.Min(c.X + 1, x + half), block == Block.Stump ? c.Y + Cut : c.Y + 1, Math.Min(c.Z + 1, z + half));
        }

        // ---- What it looks like

        static uint Mix(Cell foot, uint salt)
        {
            uint h = unchecked((uint)foot.X * 374761393u + (uint)foot.Z * 668265263u + (uint)foot.Y * 2147483647u + salt * 1274126177u);
            h = unchecked((h ^ h >> 13) * 1274126177u);
            h = unchecked((h ^ h >> 16) * 2246822519u);
            return h ^ h >> 13;
        }

        /// <summary>Which of the shapes of its kind a tree has here.</summary>
        public static int ShapeAt(Cell foot) => (int)(Mix(foot, 1) % Shapes);
        /// <summary>How it is turned, in degrees.</summary>
        public static float TurnAt(Cell foot) => Mix(foot, 2) % 3600 / 10f;

        // ---- The fall

        /// <summary>
        /// Brings a tree down. The world has it lying at once: the trunk is gone and the stump stands, unless it goes too.
        /// How it falls is for the eyes, see <see cref="Lean"/>.
        /// </summary>
        public static bool Fell(World world, Cell c, float x, float z, bool uproot = false)
        {
            Cell foot = Foot(world, c);
            if (world.Get(foot) != Block.Tree) return false;
            ushort look = world.Look(foot);
            world.Set(foot, Block.Stump, look);
            if (uproot) world.Set(foot, Block.Air);
            world.Felled(Falls(foot, look, x, z, uproot));
            return true;
        }

        internal static Fall Falls(Cell foot, ushort look, float x, float z, bool uprooted)
        {
            float length = (float)Math.Sqrt(x * x + z * z);
            if (length > 1e-4f) return new Fall(foot, KindOf(look), AgeOf(look), x / length, z / length, uprooted);
            // Nobody has pushed it: it goes where it leans.
            double turn = TurnAt(foot) * Math.PI / 180;
            return new Fall(foot, KindOf(look), AgeOf(look), (float)Math.Cos(turn), (float)Math.Sin(turn), uprooted);
        }

        /// <summary>Seconds from the crack until the trunk lies still, and until it meets the ground.</summary>
        public const float FallTime = 1.5f, HitTime = 1.25f;

        // The same as the clip Fell_Fall in the models: 36 pictures, 24 a second.
        static readonly (float at, float lean)[] Leans = { (0f, 0f), (10f / 24, 12f), (24f / 24, 65f), (HitTime, 88f), (33f / 24, 83f), (FallTime, 87f) };
        const float Flat = 88f;

        /// <summary>How far a falling trunk leans after so many seconds, in degrees, when it comes to rest at an angle.</summary>
        public static float Lean(float seconds, float rest = Flat)
        {
            if (seconds <= 0f) return 0f;
            for (int i = 1; i < Leans.Length; i++)
            {
                if (seconds > Leans[i].at) continue;
                float part = (seconds - Leans[i - 1].at) / (Leans[i].at - Leans[i - 1].at);
                // Faster and faster on the way down, softly in and out of the spring at the end.
                part = i < 4 ? part * (i == 1 ? part : 0.55f + 0.45f * part) : part * part * (3f - 2f * part);
                float lean = Leans[i - 1].lean + (Leans[i].lean - Leans[i - 1].lean) * part;
                return lean * rest / Flat;
            }
            return Leans[Leans.Length - 1].lean * rest / Flat;
        }

        /// <summary>
        /// The angle at which a trunk of some length comes to rest on the land: less than level against a slope or a wall, more
        /// where the land falls away.
        /// </summary>
        public static float Rest(World world, Cell foot, float x, float z, float length)
        {
            float rest = 180f;
            for (float away = 1f; away <= length; away += 0.5f)
            {
                int cx = (int)Math.Floor(foot.X + 0.5f + x * away), cz = (int)Math.Floor(foot.Z + 0.5f + z * away);
                // From where the tip would pass down to the first thing that holds it.
                int y = foot.Y + (int)Math.Ceiling(Math.Sqrt(length * length - away * away));
                var c = new Cell(cx, y, cz);
                while (c.Y > foot.Y - length && (!world.IsSolid(c) || Blocks.IsTree(world.Get(c)) || Blocks.IsLeaves(world.Get(c)))) c = c.Down;
                float rise = c.Y + 1 - (foot.Y + Cut);
                rest = Math.Min(rest, 90f - (float)(Math.Atan2(rise, away) * 180 / Math.PI));
            }
            // The crown and the thickness of the trunk keep it a little above.
            return Math.Max(25f, Math.Min(112f, rest - 6f));
        }
    }
}
