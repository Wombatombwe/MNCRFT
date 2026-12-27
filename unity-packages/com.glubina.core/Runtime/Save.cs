using System;
using System.IO;
using System.IO.Compression;

namespace Glubina.Core
{
    /// <summary>Everything needed to continue a descent.</summary>
    public sealed class Save
    {
        const uint Magic = 0x42554C47; // "GLUB"
        const int Version = 1;
        const int MaxCells = 64 * 1024 * 1024;

        public Run Run;
        public Body Body;
        public float Yaw, Pitch, Time, Deepest;
        public int Slot;

        /// <summary>Layout: magic, version, checksum, length, then the compressed content.</summary>
        public byte[] ToBytes()
        {
            var content = new MemoryStream();
            using (var packed = new DeflateStream(content, CompressionLevel.Fastest, true))
            using (var to = new BinaryWriter(packed))
            {
                World world = Run.World;
                to.Write(world.SizeX);
                to.Write(world.SizeY);
                to.Write(world.SizeZ);
                var blocks = new byte[world.CellCount];
                for (int i = 0; i < blocks.Length; i++) blocks[i] = (byte)world.Get(world.CellAt(i));
                to.Write(blocks);
                Run.Write(to);
                Body.Write(to);
                to.Write(Yaw);
                to.Write(Pitch);
                to.Write(Time);
                to.Write(Deepest);
                to.Write(Slot);
            }

            byte[] body = content.ToArray();
            var file = new MemoryStream();
            using (var to = new BinaryWriter(file))
            {
                to.Write(Magic);
                to.Write(Version);
                to.Write(Checksum(body));
                to.Write(body.Length);
                to.Write(body);
            }
            return file.ToArray();
        }

        /// <summary>Throws <see cref="InvalidDataException"/> when the file is damaged or from a newer game.</summary>
        public static Save FromBytes(byte[] file)
        {
            try
            {
                using var from = new BinaryReader(new MemoryStream(file));
                if (from.ReadUInt32() != Magic) throw new InvalidDataException("Not a save file.");
                int version = from.ReadInt32();
                if (version != Version) throw new InvalidDataException($"Unknown save version {version}.");
                uint checksum = from.ReadUInt32();
                int length = from.ReadInt32();
                byte[] body = from.ReadBytes(Math.Max(0, length));
                if (body.Length != length || Checksum(body) != checksum) throw new InvalidDataException("The save is damaged.");
                using var packed = new BinaryReader(new DeflateStream(new MemoryStream(body), CompressionMode.Decompress));
                return Read(packed);
            }
            catch (EndOfStreamException e)
            {
                throw new InvalidDataException("The save is cut short.", e);
            }
        }

        static Save Read(BinaryReader from)
        {
            int x = from.ReadInt32(), y = from.ReadInt32(), z = from.ReadInt32();
            if (x <= 0 || y <= 0 || z <= 0 || (long)x * y * z > MaxCells) throw new InvalidDataException("Bad world size.");
            var world = new World(x, y, z);
            for (int i = 0; i < world.CellCount; i++)
            {
                byte block = from.ReadByte();
                if (block >= Blocks.Count) throw new InvalidDataException($"Unknown block {block}.");
                world.Set(world.CellAt(i), (Block)block);
            }
            return new Save
            {
                Run = Run.Read(from, world),
                Body = Body.Read(from, world),
                Yaw = from.ReadSingle(),
                Pitch = from.ReadSingle(),
                Time = from.ReadSingle(),
                Deepest = from.ReadSingle(),
                Slot = from.ReadInt32()
            };
        }

        static uint Checksum(byte[] bytes)
        {
            uint hash = 2166136261;
            foreach (byte b in bytes) hash = unchecked((hash ^ b) * 16777619);
            return hash;
        }
    }

    /// <summary>One save on disk. The previous one is kept as a spare in case a write is interrupted.</summary>
    public sealed class SaveSlot
    {
        readonly string path;
        string Spare => path + ".bak";
        string Fresh => path + ".tmp";

        public SaveSlot(string folder) => path = Path.Combine(folder, "mine.save");

        public void Write(Save save)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(Fresh, save.ToBytes());
            if (File.Exists(path)) File.Replace(Fresh, path, Spare);
            else File.Move(Fresh, path);
        }

        /// <summary>The newest readable save, or null. Problems are described, not thrown.</summary>
        public Save Read(out string problem)
        {
            problem = null;
            foreach (string file in new[] { path, Spare })
            {
                if (!File.Exists(file)) continue;
                try
                {
                    return Save.FromBytes(File.ReadAllBytes(file));
                }
                catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
                {
                    problem = $"{file}: {e.Message}";
                }
            }
            return null;
        }

        public void Delete()
        {
            File.Delete(path);
            File.Delete(Spare);
            File.Delete(Fresh);
        }
    }
}
