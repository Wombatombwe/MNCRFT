using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>A bounded block of land. Outside it is open sky above and bedrock everywhere else.</summary>
    public sealed class World
    {
        public const int ChunkSize = 16;

        public readonly int SizeX, SizeY, SizeZ;
        /// <summary>One <see cref="Block"/> value per cell, in <see cref="Index"/> order.</summary>
        internal readonly byte[] Raw;

        /// <summary>Water in the low half of each byte, gas in the high one, both 0 to <see cref="Full"/>.</summary>
        internal readonly byte[] Damp;
        public const int Full = 8;

        /// <summary>The fire that makes a home. It can be taken along; then this is where it stood last.</summary>
        public Cell Hearth { get; internal set; }
        public bool HasHearth => Get(Hearth) == Block.Hearth;
        /// <summary>What the player came for, at the bottom.</summary>
        public Cell Heart { get; internal set; }

        /// <summary>Places in the mine where something happens.</summary>
        internal readonly List<Site> Sites = new List<Site>();
        public IReadOnlyList<Site> AllSites => Sites;

        /// <summary>Raised after a block changes: cell, old block, new block.</summary>
        public event Action<Cell, Block, Block> Changed;
        /// <summary>Raised after the water or the gas in a cell changes.</summary>
        public event Action<Cell> Flowed;

        public World(int sizeX, int sizeY, int sizeZ)
        {
            if (sizeX <= 0 || sizeY <= 0 || sizeZ <= 0)
                throw new ArgumentException("World size must be positive.");
            SizeX = sizeX;
            SizeY = sizeY;
            SizeZ = sizeZ;
            Raw = new byte[sizeX * sizeY * sizeZ];
            Damp = new byte[Raw.Length];
        }

        public int CellCount => Raw.Length;

        public bool Contains(Cell c) =>
            (uint)c.X < (uint)SizeX && (uint)c.Y < (uint)SizeY && (uint)c.Z < (uint)SizeZ;

        public int Index(Cell c) => c.X + SizeX * (c.Z + SizeZ * c.Y);

        public Cell CellAt(int index)
        {
            int layer = SizeX * SizeZ;
            int inLayer = index % layer;
            return new Cell(inLayer % SizeX, index / layer, inLayer / SizeX);
        }

        public Block Get(Cell c)
        {
            if (Contains(c)) return (Block)Raw[Index(c)];
            return c.Y >= SizeY ? Block.Air : Block.Bedrock;
        }

        public Block Get(int x, int y, int z) => Get(new Cell(x, y, z));
        public bool IsSolid(Cell c) => Blocks.IsSolid(Get(c));

        public int Water(Cell c) => Contains(c) ? Damp[Index(c)] & 15 : 0;
        public int Gas(Cell c) => Contains(c) ? Damp[Index(c)] >> 4 : 0;

        internal void SetWater(Cell c, int level)
        {
            // Water drives the gas out.
            SetDamp(c, level, level >= Full / 2 ? 0 : Gas(c));
        }

        internal void SetGas(Cell c, int level) => SetDamp(c, Water(c), level);

        void SetDamp(Cell c, int water, int gas)
        {
            if (!Contains(c)) return;
            int i = Index(c);
            var now = (byte)(water | gas << 4);
            if (Damp[i] == now) return;
            Damp[i] = now;
            Flowed?.Invoke(c);
        }

        /// <summary>Height of the water above a point of a cell, 0 when it is dry. Looks no higher than a few cells.</summary>
        public float WaterOver(float x, float y, float z)
        {
            var c = new Cell((int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Floor(z));
            float top = c.Y;
            for (int up = 0; up < 4; up++, c = c.Up)
            {
                int level = Water(c);
                if (level == 0) break;
                top = c.Y + (Water(c.Up) > 0 ? 1f : level * Surface / Full);
            }
            return Math.Max(0f, top - y);
        }

        /// <summary>How high the water stands in a full cell under open air.</summary>
        public const float Surface = 0.9f;

        public bool Set(Cell c, Block block)
        {
            if (!Contains(c)) return false;
            int i = Index(c);
            var old = (Block)Raw[i];
            if (old == block) return false;
            Raw[i] = (byte)block;
            if (Damp[i] != 0 && Blocks.IsSolid(block))
            {
                Damp[i] = 0;
                Flowed?.Invoke(c);
            }
            Changed?.Invoke(c, old, block);
            return true;
        }
    }
}
