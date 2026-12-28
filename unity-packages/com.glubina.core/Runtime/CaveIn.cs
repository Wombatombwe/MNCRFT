using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    public readonly struct Fall
    {
        public readonly Cell From, To;
        public readonly Block Was, Now;

        public Fall(Cell from, Cell to, Block was, Block now)
        {
            From = from;
            To = to;
            Was = was;
            Now = now;
        }
    }

    /// <summary>
    /// Ceilings hold only near something that stands on the ground. A block with nothing under it
    /// is held if, walking sideways through solid blocks, it reaches a block that is propped from
    /// below within its span. Each row that falls lets the next one reach one block further, so a
    /// cave-in closes into a dome instead of climbing to the surface.
    /// </summary>
    public sealed class CaveIn
    {
        readonly World world;
        readonly float warning;
        readonly Dictionary<Cell, (float at, int row)> cracking = new Dictionary<Cell, (float, int)>();
        readonly Dictionary<Cell, int> toCheck = new Dictionary<Cell, int>();
        readonly Queue<(Cell cell, int steps)> walk = new Queue<(Cell, int)>();
        readonly HashSet<Cell> seen = new HashSet<Cell>();
        readonly List<Cell> due = new List<Cell>();
        float now;
        int fallingRow = -1;

        /// <summary>While set, changes loosen nothing.</summary>
        internal bool Still;

        /// <param name="warning">Seconds between a ceiling starting to crack and falling.</param>
        public CaveIn(World world, float warning = 1.5f)
        {
            this.world = world;
            this.warning = warning;
            world.Changed += OnChanged;
        }

        public IEnumerable<Cell> Cracking => cracking.Keys;
        public int CrackingCount => cracking.Count;

        // Only which blocks are loose is saved; their warning starts over after loading.
        internal void Write(BinaryWriter to)
        {
            to.Write(cracking.Count + toCheck.Count);
            foreach (var pair in cracking) WriteLoose(to, pair.Key, pair.Value.row);
            foreach (var pair in toCheck) WriteLoose(to, pair.Key, pair.Value);
        }

        static void WriteLoose(BinaryWriter to, Cell c, int row)
        {
            to.Write(c.X);
            to.Write(c.Y);
            to.Write(c.Z);
            to.Write(row);
        }

        internal void Read(BinaryReader from)
        {
            for (int left = from.ReadInt32(); left > 0; left--)
                Queue(new Cell(from.ReadInt32(), from.ReadInt32(), from.ReadInt32()), from.ReadInt32());
        }

        // Gates open, so nothing rests on them.
        bool Props(Cell c)
        {
            Block block = world.Get(c);
            return Blocks.IsSolid(block) && !Blocks.IsMachine(block);
        }

        public bool IsHeld(Cell c, int extraSpan = 0)
        {
            int span = Blocks.Info(world.Get(c)).Span;
            if (span < 0 || !world.IsSolid(c) || Props(c.Down)) return true;
            span += extraSpan;

            walk.Clear();
            seen.Clear();
            walk.Enqueue((c, 0));
            seen.Add(c);
            while (walk.Count > 0)
            {
                var (cell, steps) = walk.Dequeue();
                if (steps == span) continue;
                foreach (Cell step in Cell.Sideways)
                {
                    Cell n = cell + step;
                    if (!world.IsSolid(n) || !seen.Add(n)) continue;
                    if (Props(n.Down)) return true;
                    walk.Enqueue((n, steps + 1));
                }
            }
            return world.Endless && world.Land.Vaulted(c);
        }

        void OnChanged(Cell c, Block old, Block current)
        {
            if (Still || Blocks.IsSolid(old) == Blocks.IsSolid(current)) return;
            int row = fallingRow < 0 ? 0 : fallingRow;
            const int reach = 5;
            for (int x = -reach; x <= reach; x++)
            for (int z = -reach; z <= reach; z++)
            {
                Queue(new Cell(c.X + x, c.Y, c.Z + z), row);
                Queue(new Cell(c.X + x, c.Y + 1, c.Z + z), fallingRow < 0 ? 0 : row + 1);
            }
        }

        void Queue(Cell c, int row)
        {
            if (!world.Contains(c)) return;
            if (!toCheck.TryGetValue(c, out int known) || row > known) toCheck[c] = row;
        }

        /// <summary>Advances time and appends the blocks that fell to <paramref name="falls"/>.</summary>
        public void Tick(float seconds, List<Fall> falls)
        {
            now += seconds;
            foreach (var pair in toCheck)
            {
                if (cracking.TryGetValue(pair.Key, out var known))
                {
                    if (pair.Value > known.row) cracking[pair.Key] = (known.at, pair.Value);
                }
                else if (!IsHeld(pair.Key, pair.Value))
                {
                    cracking[pair.Key] = (now + warning, pair.Value);
                }
            }
            toCheck.Clear();

            due.Clear();
            foreach (var pair in cracking)
                if (pair.Value.at <= now || IsHeld(pair.Key, pair.Value.row))
                    due.Add(pair.Key);
            // Lowest first, so a stack lands in order. X and Z only make the order repeatable.
            due.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X != b.X ? a.X.CompareTo(b.X) : a.Z.CompareTo(b.Z));

            // Decide the whole row before moving any of it.
            int kept = 0;
            for (int i = 0; i < due.Count; i++)
                if (!IsHeld(due[i], cracking[due[i]].row)) due[kept++] = due[i];
                else cracking.Remove(due[i]);
            due.RemoveRange(kept, due.Count - kept);

            foreach (Cell from in due)
            {
                int row = cracking[from].row;
                cracking.Remove(from);
                Block was = world.Get(from);
                Cell to = from;
                while (to.Y > 0 && !world.IsSolid(to.Down)) to = to.Down;
                if (to.Equals(from)) continue;
                Block landed = was == Block.Stone || was == Block.Slate || was == Block.Basalt ? Block.Rubble : was;
                fallingRow = row;
                world.Set(from, Block.Air);
                world.Set(to, landed);
                fallingRow = -1;
                falls.Add(new Fall(from, to, was, landed));
            }
        }
    }
}
