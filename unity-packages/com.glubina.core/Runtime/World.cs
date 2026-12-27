using System;

namespace Glubina.Core
{
    /// <summary>A bounded block of land. Outside it is open sky above and bedrock everywhere else.</summary>
    public sealed class World
    {
        public const int ChunkSize = 16;

        public readonly int SizeX, SizeY, SizeZ;
        readonly Block[] blocks;

        /// <summary>Raised after a block changes: cell, old block, new block.</summary>
        public event Action<Cell, Block, Block> Changed;

        public World(int sizeX, int sizeY, int sizeZ)
        {
            if (sizeX <= 0 || sizeY <= 0 || sizeZ <= 0)
                throw new ArgumentException("World size must be positive.");
            SizeX = sizeX;
            SizeY = sizeY;
            SizeZ = sizeZ;
            blocks = new Block[sizeX * sizeY * sizeZ];
        }

        public int CellCount => blocks.Length;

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
            if (Contains(c)) return blocks[Index(c)];
            return c.Y >= SizeY ? Block.Air : Block.Bedrock;
        }

        public Block Get(int x, int y, int z) => Get(new Cell(x, y, z));
        public bool IsSolid(Cell c) => Blocks.IsSolid(Get(c));

        public bool Set(Cell c, Block block)
        {
            if (!Contains(c)) return false;
            int i = Index(c);
            Block old = blocks[i];
            if (old == block) return false;
            blocks[i] = block;
            Changed?.Invoke(c, old, block);
            return true;
        }
    }
}
