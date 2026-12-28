using System.IO;
using System.IO.Compression;

namespace Glubina.Core
{
    /// <summary>Turns columns of land into bytes and back. Light is left out: it is worked out anew.</summary>
    internal static class ColumnPacker
    {
        /// <summary>Copies of what changes during play, so that the packing can run on another thread.</summary>
        public static Column Copy(Column column)
        {
            var copy = new Column(column.X, column.Z, column.Blocks.Length * Column.Size);
            for (int i = 0; i < column.Blocks.Length; i++)
            {
                copy.Blocks[i] = (byte[])column.Blocks[i]?.Clone();
                copy.Damp[i] = (byte[])column.Damp[i]?.Clone();
            }
            return copy;
        }

        public static byte[] Pack(Column column)
        {
            if (column.Packed != null) return column.Packed;
            var bytes = new MemoryStream();
            using (var packed = new DeflateStream(bytes, CompressionLevel.Fastest, true))
                foreach (byte[][] cubes in new[] { column.Blocks, column.Damp })
                {
                    foreach (byte[] cube in cubes) packed.WriteByte(cube == null ? (byte)0 : (byte)1);
                    foreach (byte[] cube in cubes)
                        if (cube != null) packed.Write(cube, 0, cube.Length);
                }
            return column.Packed = bytes.ToArray();
        }

        /// <summary>Throws <see cref="InvalidDataException"/> when the bytes are no column.</summary>
        public static Column Unpack(int x, int z, int height, byte[] bytes)
        {
            var column = new Column(x, z, height) { Changed = true, Packed = bytes };
            using var packed = new DeflateStream(new MemoryStream(bytes), CompressionMode.Decompress);
            foreach (byte[][] cubes in new[] { column.Blocks, column.Damp })
            {
                var there = new byte[cubes.Length];
                Fill(packed, there);
                for (int i = 0; i < cubes.Length; i++)
                {
                    if (there[i] == 0) continue;
                    cubes[i] = new byte[Column.Whole];
                    Fill(packed, cubes[i]);
                    foreach (byte value in cubes[i])
                        if (cubes == column.Blocks ? value >= Blocks.Count : (value & 15) > World.Full || value >> 4 > World.Full)
                            throw new InvalidDataException("Unknown block or bad water.");
                }
            }
            return column;
        }

        internal static void Fill(Stream from, byte[] all)
        {
            for (int done = 0; done < all.Length;)
            {
                int count = from.Read(all, done, all.Length - done);
                if (count == 0) throw new EndOfStreamException();
                done += count;
            }
        }
    }
}
