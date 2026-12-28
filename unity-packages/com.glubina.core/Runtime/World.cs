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

        public World(int sizeX, int sizeY, int sizeZ)
        {
            if (sizeX <= 0 || sizeY <= 0 || sizeZ <= 0)
                throw new ArgumentException("World size must be positive.");
            SizeX = sizeX;
            SizeY = sizeY;
            SizeZ = sizeZ;
            Raw = new byte[sizeX * sizeY * sizeZ];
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

        public bool Set(Cell c, Block block)
        {
            if (!Contains(c)) return false;
            int i = Index(c);
            var old = (Block)Raw[i];
            if (old == block) return false;
            Raw[i] = (byte)block;
            Changed?.Invoke(c, old, block);
            return true;
        }
    }
}
