using System;
using System.IO;

namespace Glubina.Core
{
    /// <summary>A file's content with what is needed to tell damage: magic, version, checksum, length, content.</summary>
    static class Sealed
    {
        public static byte[] Pack(uint magic, int version, byte[] content)
        {
            var file = new MemoryStream();
            using (var to = new BinaryWriter(file))
            {
                to.Write(magic);
                to.Write(version);
                to.Write(Checksum(content));
                to.Write(content.Length);
                to.Write(content);
            }
            return file.ToArray();
        }

        public static byte[] Unpack(uint magic, int oldest, int newest, byte[] file, out int version)
        {
            try
            {
                using var from = new BinaryReader(new MemoryStream(file));
                if (from.ReadUInt32() != magic) throw new InvalidDataException("Not a save file.");
                version = from.ReadInt32();
                if (version < oldest || version > newest) throw new InvalidDataException($"Unknown save version {version}.");
                uint checksum = from.ReadUInt32();
                int length = from.ReadInt32();
                byte[] content = from.ReadBytes(Math.Max(0, length));
                if (content.Length != length || Checksum(content) != checksum) throw new InvalidDataException("The save is damaged.");
                return content;
            }
            catch (EndOfStreamException e)
            {
                throw new InvalidDataException("The save is cut short.", e);
            }
        }

        static uint Checksum(byte[] bytes)
        {
            uint hash = 2166136261;
            foreach (byte b in bytes) hash = unchecked((hash ^ b) * 16777619);
            return hash;
        }
    }

    /// <summary>One file on disk. The previous one is kept as a spare in case a write is interrupted.</summary>
    public abstract class Slot<T> where T : class
    {
        readonly string path;
        string Spare => path + ".bak";
        string Fresh => path + ".tmp";

        protected Slot(string folder, string name) => path = Path.Combine(folder, name);

        protected abstract T Unpack(byte[] file);

        public void Write(byte[] file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(Fresh, file);
            if (File.Exists(path)) File.Replace(Fresh, path, Spare);
            else File.Move(Fresh, path);
        }

        /// <summary>The newest readable content, or null. Problems are described, not thrown.</summary>
        public T Read(out string problem)
        {
            problem = null;
            foreach (string file in new[] { path, Spare })
            {
                if (!File.Exists(file)) continue;
                try
                {
                    return Unpack(File.ReadAllBytes(file));
                }
                catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
                {
                    problem = $"{file}: {e.Message}";
                }
            }
            return null;
        }

        /// <summary>Puts a copy of what is there aside, for a file that could not be read and will be written anew.</summary>
        public void SetAside()
        {
            if (File.Exists(path)) File.Copy(path, path + ".broken", true);
        }

        public void Delete()
        {
            File.Delete(path);
            File.Delete(Spare);
            File.Delete(Fresh);
        }
    }

    /// <summary>The run being played.</summary>
    public sealed class SaveSlot : Slot<Save>
    {
        public SaveSlot(string folder) : base(folder, "mine.save") { }
        protected override Save Unpack(byte[] file) => Save.FromBytes(file);
        public void Write(Save save) => Write(save.ToBytes());
    }

    /// <summary>What stays between runs.</summary>
    public sealed class LegacySlot : Slot<Legacy>
    {
        public LegacySlot(string folder) : base(folder, "legacy.save") { }
        protected override Legacy Unpack(byte[] file) => Legacy.FromBytes(file);
        public void Write(Legacy legacy) => Write(legacy.ToBytes());
    }

    /// <summary>The looks tried on: they belong to the player, not to a run.</summary>
    public sealed class WardrobeSlot : Slot<Wardrobe>
    {
        public WardrobeSlot(string folder) : base(folder, "wardrobe.save") { }
        protected override Wardrobe Unpack(byte[] file) => Wardrobe.FromBytes(file);
        public void Write(Wardrobe wardrobe) => Write(wardrobe.ToBytes());
    }
}
