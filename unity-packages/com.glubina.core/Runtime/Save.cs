using System;
using System.IO;
using System.IO.Compression;

namespace Glubina.Core
{
    /// <summary>Everything needed to continue a descent.</summary>
    public sealed class Save
    {
        const uint Magic = 0x42554C47; // "GLUB"
        const int Version = 4, OldestVersion = 2;
        const int MaxCells = 64 * 1024 * 1024;

        public Run Run;
        public Body Body;
        public Siege Siege;
        public float Yaw, Pitch, Time, Deepest;
        public int Slot;

        /// <summary>
        /// Copies everything that changes during play, which is quick. The returned function does the slow
        /// packing and may run on another thread. Layout: magic, version, checksum, length, packed content.
        /// </summary>
        public Func<byte[]> Snapshot()
        {
            World world = Run.World;
            var blocks = (byte[])world.Raw.Clone();
            var state = new MemoryStream();
            using (var to = new BinaryWriter(state))
            {
                Run.Write(to);
                Body.Write(to);
                Siege.Write(to);
                to.Write(Yaw);
                to.Write(Pitch);
                to.Write(Time);
                to.Write(Deepest);
                to.Write(Slot);
            }
            byte[] rest = state.ToArray();
            return () => Pack(world, blocks, rest);
        }

        public byte[] ToBytes() => Snapshot()();

        static byte[] Pack(World world, byte[] blocks, byte[] rest)
        {
            var content = new MemoryStream();
            using (var packed = new DeflateStream(content, CompressionLevel.Fastest, true))
            using (var to = new BinaryWriter(packed))
            {
                to.Write(world.SizeX);
                to.Write(world.SizeY);
                to.Write(world.SizeZ);
                Write(to, world.Hearth);
                Write(to, world.Heart);
                to.Write(blocks);
                to.Write(rest);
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
                if (version < OldestVersion || version > Version) throw new InvalidDataException($"Unknown save version {version}.");
                uint checksum = from.ReadUInt32();
                int length = from.ReadInt32();
                byte[] body = from.ReadBytes(Math.Max(0, length));
                if (body.Length != length || Checksum(body) != checksum) throw new InvalidDataException("The save is damaged.");
                using var packed = new BinaryReader(new DeflateStream(new MemoryStream(body), CompressionMode.Decompress));
                return Read(packed, version);
            }
            catch (EndOfStreamException e)
            {
                throw new InvalidDataException("The save is cut short.", e);
            }
        }

        static Save Read(BinaryReader from, int version)
        {
            int x = from.ReadInt32(), y = from.ReadInt32(), z = from.ReadInt32();
            if (x <= 0 || y <= 0 || z <= 0 || (long)x * y * z > MaxCells) throw new InvalidDataException("Bad world size.");
            var world = new World(x, y, z);
            world.Hearth = ReadCell(from);
            world.Heart = ReadCell(from);
            if (!world.Contains(world.Hearth) || !world.Contains(world.Heart)) throw new InvalidDataException("Bad places.");
            for (int done = 0; done < world.Raw.Length;)
            {
                int count = from.Read(world.Raw, done, world.Raw.Length - done);
                if (count == 0) throw new EndOfStreamException();
                done += count;
            }
            foreach (byte block in world.Raw)
                if (block >= Blocks.Count) throw new InvalidDataException($"Unknown block {block}.");
            // The hall of the Keeper came with version 4.
            if (version < 4) Generator.Hall(world);
            Run run = Run.Read(from, world, version);
            return new Save
            {
                Run = run,
                Body = Freed(Body.Read(from, world), world),
                Siege = Siege.Read(from, run),
                Yaw = from.ReadSingle(),
                Pitch = from.ReadSingle(),
                Time = from.ReadSingle(),
                Deepest = from.ReadSingle(),
                Slot = from.ReadInt32()
            };
        }

        // The hall may have been set down on a player who stood by the Heart.
        static Body Freed(Body body, World world)
        {
            if (body.Stuck) body.MoveTo(world.Heart + new Cell(0, 0, 1 - Generator.HallRadius));
            return body;
        }

        static void Write(BinaryWriter to, Cell c)
        {
            to.Write(c.X);
            to.Write(c.Y);
            to.Write(c.Z);
        }

        static Cell ReadCell(BinaryReader from) => new Cell(from.ReadInt32(), from.ReadInt32(), from.ReadInt32());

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

        public void Write(Save save) => Write(save.ToBytes());

        public void Write(byte[] file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(Fresh, file);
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
