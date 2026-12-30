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
                copy.Looks[i] = (byte[])column.Looks[i]?.Clone();
            }
            return copy;
        }

        public static byte[] Pack(Column column)
        {
            if (column.Packed != null) return column.Packed;
            var bytes = new MemoryStream();
            using (var packed = new DeflateStream(bytes, CompressionLevel.Fastest, true))
                foreach (byte[][] cubes in new[] { column.Blocks, column.Damp, column.Looks })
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
            foreach (byte[][] cubes in new[] { column.Blocks, column.Damp, column.Looks })
            {
                var there = new byte[cubes.Length];
                // Before there were shapes, nothing was written about them.
                if (cubes == column.Looks && !Begins(packed, there)) break;
                if (cubes != column.Looks) Fill(packed, there);
                for (int i = 0; i < cubes.Length; i++)
                {
                    if (there[i] == 0) continue;
                    cubes[i] = new byte[Column.Whole];
                    Fill(packed, cubes[i]);
                    for (int at = 0; at < Column.Whole; at++)
                    {
                        byte value = cubes[i][at];
                        if (cubes == column.Blocks ? Blocks.IsKnown(value) : cubes == column.Damp ? (value & 15) <= World.Full && value >> 4 <= World.Full
                            : (value & 31 | (column.Blocks[i] != null && Blocks.IsRaised(column.Blocks[i][at]) ? 32 : 0)) < Stuffs.Count) continue;
                        throw new InvalidDataException("Unknown block or bad water.");
                    }
                }
            }
            return column;
        }

        static bool Begins(Stream from, byte[] all)
        {
            int first = from.ReadByte();
            if (first < 0) return false;
            all[0] = (byte)first;
            var rest = new byte[all.Length - 1];
            Fill(from, rest);
            rest.CopyTo(all, 1);
            return true;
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
