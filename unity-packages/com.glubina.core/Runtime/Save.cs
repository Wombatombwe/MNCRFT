using System;
using System.IO;
using System.IO.Compression;

namespace Glubina.Core
{
    /// <summary>Everything needed to continue a life.</summary>
    public sealed class Save
    {
        const uint Magic = 0x42554C47; // "GLUB"
        const int Version = 12, OldestVersion = 2;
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
            var damp = (byte[])world.Damp.Clone();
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
                Run.Fluids.Write(to);
            }
            byte[] rest = state.ToArray();
            return () => Pack(world, blocks, damp, rest);
        }

        public byte[] ToBytes() => Snapshot()();

        static byte[] Pack(World world, byte[] blocks, byte[] damp, byte[] rest)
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
                to.Write(damp);
                to.Write(rest);
            }

            return Sealed.Pack(Magic, Version, content.ToArray());
        }

        /// <summary>Throws <see cref="InvalidDataException"/> when the file is damaged or from a newer game.</summary>
        public static Save FromBytes(byte[] file)
        {
            byte[] content = Sealed.Unpack(Magic, OldestVersion, Version, file, out int version);
            try
            {
                using var packed = new BinaryReader(new DeflateStream(new MemoryStream(content), CompressionMode.Decompress));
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
            Fill(from, world.Raw);
            foreach (byte block in world.Raw)
                if (block >= Blocks.Count) throw new InvalidDataException($"Unknown block {block}.");
            if (version >= 11) Fill(from, world.Damp);
            foreach (byte damp in world.Damp)
                if ((damp & 15) > World.Full || damp >> 4 > World.Full) throw new InvalidDataException("Bad water.");
            // The hall of the Keeper came with version 4.
            if (version < 4) Generator.Hall(world);
            // Something to eat came with version 8.
            if (version < 8) Generator.Grow(world, world.Heart.GetHashCode());
            Run run = Run.Read(from, world, version);
            var save = new Save
            {
                Run = run,
                Body = Freed(Body.Read(from, world), world),
                Siege = Siege.Read(from, run, version),
                Yaw = from.ReadSingle(),
                Pitch = from.ReadSingle(),
                Time = from.ReadSingle(),
                Deepest = from.ReadSingle(),
                Slot = from.ReadInt32()
            };
            if (version >= 11) run.Fluids.Read(from);
            // Water and gas came with version 11. They keep away from everything that has been lived in.
            else
            {
                run.CaveIn.Still = true;
                Generator.Wet(world, world.Heart.GetHashCode(), Generator.LivedIn(world, save.Body.Feet));
                run.CaveIn.Still = false;
            }
            return save;
        }

        // The hall may have been set down on a player who stood by the Heart.
        static Body Freed(Body body, World world)
        {
            if (body.Stuck) body.MoveTo(world.Heart + new Cell(0, 0, 1 - Generator.HallRadius));
            return body;
        }

        static void Fill(BinaryReader from, byte[] all)
        {
            for (int done = 0; done < all.Length;)
            {
                int count = from.Read(all, done, all.Length - done);
                if (count == 0) throw new EndOfStreamException();
                done += count;
            }
        }

        static void Write(BinaryWriter to, Cell c)
        {
            to.Write(c.X);
            to.Write(c.Y);
            to.Write(c.Z);
        }

        static Cell ReadCell(BinaryReader from) => new Cell(from.ReadInt32(), from.ReadInt32(), from.ReadInt32());
    }
}
