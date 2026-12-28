using System.IO;

namespace Glubina.Core
{
    /// <summary>Cells in saves.</summary>
    internal static class Places
    {
        public static void Write(this BinaryWriter to, Cell c)
        {
            to.Write(c.X);
            to.Write(c.Y);
            to.Write(c.Z);
        }

        public static Cell ReadCell(this BinaryReader from) => new Cell(from.ReadInt32(), from.ReadInt32(), from.ReadInt32());

        /// <summary>A cell of the world. Before version 14, when every world had edges, it was one number.</summary>
        public static Cell ReadPlace(this BinaryReader from, World world, int version)
        {
            if (version >= 14)
            {
                Cell c = from.ReadCell();
                if (c.Y < 0 || c.Y >= world.SizeY || (!world.Endless && !world.Contains(c))) throw new InvalidDataException("Bad place.");
                return c;
            }
            int index = from.ReadInt32();
            if (index < 0 || index >= world.CellCount) throw new InvalidDataException("Bad place.");
            return world.CellAt(index);
        }
    }
}
