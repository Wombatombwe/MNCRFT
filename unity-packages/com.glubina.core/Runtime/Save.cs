using System;
using System.IO;
using System.Collections.Generic;
using System.IO.Compression;

namespace Glubina.Core
{
    /// <summary>Everything needed to continue a life.</summary>
    public sealed class Save
    {
        const uint Magic = 0x42554C47; // "GLUB"
        const int Version = 23, OldestVersion = 2;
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
            var land = new List<(Column column, bool stays)>();
            foreach (Column column in world.Columns)
                // What has not changed is made again.
                if (column.Changed || !world.Endless) land.Add((column.Packed != null ? column : ColumnPacker.Copy(column), world.Endless && world.MustStay(column)));
            foreach (KeyValuePair<long, byte[]> away in world.Away)
            {
                var (x, z) = World.Place(away.Key);
                land.Add((new Column(x, z, world.SizeY) { Packed = away.Value }, false));
            }
            Cell feet = Body.Feet;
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
            byte[] rest = state.ToArray(), towns = world.Towns?.ToBytes() ?? Array.Empty<byte>();
            return () => Pack(world, feet, land, rest, towns);
        }

        public byte[] ToBytes() => Snapshot()();

        static byte[] Pack(World world, Cell feet, List<(Column column, bool stays)> land, byte[] rest, byte[] towns)
        {
            var content = new MemoryStream();
            using (var packed = new DeflateStream(content, CompressionLevel.Fastest, true))
            using (var to = new BinaryWriter(packed))
            {
                to.Write(world.SizeX);
                to.Write(world.SizeY);
                to.Write(world.SizeZ);
                to.Write(world.Hearth);
                to.Write(world.Heart);
                to.Write(world.Endless ? world.Land.Seed : 0);
                to.Write(feet);
                (int x, int z)[] lived = world.Endless ? world.Land.LivedIn() : Array.Empty<(int, int)>();
                to.Write(lived.Length);
                foreach (var (x, z) in lived)
                {
                    to.Write(x);
                    to.Write(z);
                }
                to.Write(towns.Length);
                to.Write(towns);
                to.Write(rest);
            }
            using (var to = new BinaryWriter(content, System.Text.Encoding.UTF8, true))
            {
                long start = content.Position;
                // Packed already, each by itself.
                foreach (var (column, stays) in land)
                {
                    byte[] bytes = ColumnPacker.Pack(column);
                    to.Write(column.X);
                    to.Write(column.Z);
                    to.Write(stays);
                    to.Write(bytes.Length);
                    to.Write(bytes);
                }
                to.Write(start);
                to.Write(land.Count);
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
                return Read(packed, version, content);
            }
            catch (EndOfStreamException e)
            {
                throw new InvalidDataException("The save is cut short.", e);
            }
        }

        static Save Read(BinaryReader from, int version, byte[] content)
        {
            int x = from.ReadInt32(), y = from.ReadInt32(), z = from.ReadInt32();
            bool endless = version >= 14 && x == 0 && z == 0;
            if (!endless && (x <= 0 || y <= 0 || z <= 0 || (long)x * y * z > MaxCells)) throw new InvalidDataException("Bad world size.");
            Cell hearth = from.ReadCell(), heart = from.ReadCell();
            int seed = version >= 14 ? from.ReadInt32() : 0;
            World world = endless ? new World(new Land(seed)) : new World(x, y, z);
            if (version >= 14)
            {
                Cell feet = from.ReadCell();
                if (version >= 16)
                {
                    int lived = from.ReadInt32();
                    if (lived < 0 || lived > MaxCells) throw new InvalidDataException("Bad land.");
                    for (int i = 0; i < lived; i++) if (endless) world.Land.Lived.Add((from.ReadInt32(), from.ReadInt32()));
                }
                if (version >= 21)
                {
                    int length = from.ReadInt32();
                    if (length < 0 || length > MaxCells) throw new InvalidDataException("Bad towns.");
                    byte[] towns = from.ReadBytes(length);
                    if (endless) world.Towns.Read(towns);
                }
                ReadLand(new MemoryStream(content), world, feet, hearth, version);
            }
            world.Hearth = hearth;
            world.Heart = heart;
            if (!world.Contains(hearth) || (!endless && !world.Contains(heart))) throw new InvalidDataException("Bad places.");
            if (version < 14)
            {
                var all = new byte[world.CellCount];
                ColumnPacker.Fill(from.BaseStream, all);
                foreach (byte block in all)
                    if (!Blocks.IsKnown(block)) throw new InvalidDataException($"Unknown block {block}.");
                world.Load(all, false);
                if (version >= 11) ColumnPacker.Fill(from.BaseStream, all);
                foreach (byte damp in all)
                    if (version >= 11 && ((damp & 15) > World.Full || damp >> 4 > World.Full)) throw new InvalidDataException("Bad water.");
                if (version >= 11) world.Load(all, true);
            }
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
            if (version >= 15) run.Bag.Chosen = save.Slot;
            if (version >= 11) run.Fluids.Read(from, version);
            // Water and gas came with version 11. They keep away from everything that has been lived in.
            else
            {
                Generator.Wet(world, world.Heart.GetHashCode(), Generator.LivedIn(world, save.Body.Feet));
            }
            return save;
        }

        // The hall may have been set down on a player who stood by the Heart.
        static Body Freed(Body body, World world)
        {
            if (body.Stuck) body.MoveTo(world.Heart + new Cell(0, 0, 1 - Generator.HallRadius));
            return body;
        }

        // The land stands behind everything else, column after column, with its start and their number at the very end.
        static void ReadLand(MemoryStream content, World world, Cell feet, Cell hearth, int version)
        {
            using var from = new BinaryReader(content);
            if (content.Length < 12) throw new InvalidDataException("No land.");
            content.Position = content.Length - 12;
            long start = from.ReadInt64();
            int count = from.ReadInt32();
            var places = new List<(int x, int z, bool stays, byte[] bytes)>();
            if (count < 0 || start < 0 || start > content.Length) throw new InvalidDataException("Bad land.");
            content.Position = start;
            for (int i = 0; i < count; i++)
            {
                int x = from.ReadInt32(), z = from.ReadInt32();
                bool stays = from.ReadBoolean();
                int length = from.ReadInt32();
                if (length < 0 || length > content.Length - content.Position) throw new InvalidDataException("Bad land.");
                places.Add((x, z, stays, from.ReadBytes(length)));
            }
            if (!world.Endless)
            {
                world.Replace(places.ConvertAll(p => ColumnPacker.Unpack(p.x, p.z, world.SizeY, p.bytes)));
                return;
            }
            foreach (var (x, z, stays, bytes) in places) world.Keep(x, z, bytes);
            // Buildings came with version 16. Where somebody has dug or built before, none may come in between.
            if (version < 16)
            {
                foreach (var (x, z, stays, bytes) in places) world.Land.Lived.Add((x, z));
                foreach (Cell c in new[] { hearth, feet })
                    for (int z = -1; z <= 1; z++)
                    for (int x = -1; x <= 1; x++) world.Land.Lived.Add(((c.X >> 4) + x, (c.Z >> 4) + z));
            }
            // Towns came with version 21, and keep away in the same way.
            if (version < 21)
            {
                foreach (var (x, z, stays, bytes) in places) world.Land.Used.Add((x, z));
                foreach (Cell c in new[] { hearth, feet })
                    for (int z = -2; z <= 2; z++)
                    for (int x = -2; x <= 2; x++) world.Land.Used.Add(((c.X >> 4) + x, (c.Z >> 4) + z));
            }
            world.Ensure(hearth, Streaming.HomeReach);
            world.Ensure(feet, Streaming.HomeReach);
            foreach (var (x, z, stays, bytes) in places)
                if (stays) world.Ensure(new Cell(x * World.ChunkSize, 0, z * World.ChunkSize), 0);
        }
    }
}
