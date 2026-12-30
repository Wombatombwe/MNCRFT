using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace Glubina.Core
{
    /// <summary>
    /// Keeps the land of an endless world around the player and around the home. New columns are made on other threads
    /// and put in their places a few at a time.
    /// </summary>
    public sealed class Streaming
    {
        /// <summary>Chunks around the fire that are always there: settlers live and dig in them.</summary>
        public const int HomeReach = 4;
        const int Workers = 3;
        /// <summary>What nobody needs any more goes when it is this much further away than wanted.</summary>
        const int Spare = 2;

        readonly World world;
        readonly ConcurrentQueue<(object ticket, Column column, Exception problem)> done = new ConcurrentQueue<(object, Column, Exception)>();
        /// <summary>What is being made, each with a ticket: a result whose ticket is no longer here comes too late.</summary>
        readonly Dictionary<(int x, int z), object> making = new Dictionary<(int, int), object>();
        readonly List<(int far, int x, int z)> wanted = new List<(int, int, int)>();
        readonly Stopwatch watch = new Stopwatch();
        (int x, int z, int reach, int homeX, int homeZ) sorted;
        bool ready;

        internal Streaming(World world) => this.world = world;

        static int Square(int a, int b) => a * a + b * b;

        /// <summary>Whether everything wanted is there.</summary>
        public bool Whole => ready && making.Count == 0 && wanted.Count == 0;

        Column Make(int x, int z, byte[] kept)
        {
            float now = world.Land.Now;
            Column column = kept == null ? world.Land.Make(x, z) : ColumnPacker.Unpack(x, z, world.SizeY, kept);
            column.Dated = now;
            LightMap.First(column, world);
            World.Mark(column);
            return column;
        }

        /// <summary>Has everything within a reach of so many chunks around a place at once.</summary>
        public void Need(Cell at, int reach)
        {
            var missing = new List<(int x, int z)>();
            for (int z = (at.Z >> 4) - reach; z <= (at.Z >> 4) + reach; z++)
            for (int x = (at.X >> 4) - reach; x <= (at.X >> 4) + reach; x++)
                if (!world.Has(x, z)) missing.Add((x, z));
            var made = new Column[missing.Count];
            Parallel.For(0, missing.Count, i =>
            {
                world.TryKept(missing[i].x, missing[i].z, out byte[] kept);
                made[i] = Make(missing[i].x, missing[i].z, kept);
            });
            foreach (Column column in made)
            {
                making.Remove((column.X, column.Z));
                world.Attach(column);
            }
        }

        /// <summary>Call every frame. Looks after everything within so many chunks of the player, and works no longer than it is told.</summary>
        public void Tick(Cell player, int reach, float milliseconds)
        {
            var now = (player.X >> 4, player.Z >> 4, reach, world.Hearth.X >> 4, world.Hearth.Z >> 4);
            if (!ready || !now.Equals(sorted))
            {
                sorted = now;
                ready = true;
                Sort();
            }
            watch.Restart();
            while (done.TryDequeue(out var result))
            {
                var place = result.column == null ? default : (result.column.X, result.column.Z);
                if (result.problem != null) throw new InvalidOperationException("The land could not be made.", result.problem);
                if (making.TryGetValue(place, out object ticket) && ticket == result.ticket)
                {
                    making.Remove(place);
                    world.Attach(result.column);
                }
                if (watch.Elapsed.TotalMilliseconds > milliseconds) break;
            }
            while (making.Count < Workers * 2 && wanted.Count > 0)
            {
                var (_, x, z) = wanted[wanted.Count - 1];
                wanted.RemoveAt(wanted.Count - 1);
                if (world.Has(x, z) || making.ContainsKey((x, z))) continue;
                world.TryKept(x, z, out byte[] kept);
                var ticket = new object();
                making[(x, z)] = ticket;
                Task.Run(() =>
                {
                    try { done.Enqueue((ticket, Make(x, z, kept), null)); }
                    catch (Exception e) { done.Enqueue((ticket, null, e)); }
                });
            }
            if (watch.Elapsed.TotalMilliseconds < milliseconds) DropOne();
        }

        void Sort()
        {
            var (x, z, reach, homeX, homeZ) = sorted;
            wanted.Clear();
            for (int dz = -reach; dz <= reach; dz++)
            for (int dx = -reach; dx <= reach; dx++)
                if (Square(dx, dz) <= (reach + 0.5f) * (reach + 0.5f)) Want(x + dx, z + dz);
            for (int dz = -HomeReach; dz <= HomeReach; dz++)
            for (int dx = -HomeReach; dx <= HomeReach; dx++) Want(homeX + dx, homeZ + dz);
            // The nearest stands last and is taken first.
            wanted.Sort((a, b) => a.far != b.far ? b.far.CompareTo(a.far) : a.x != b.x ? a.x.CompareTo(b.x) : a.z.CompareTo(b.z));
            leaving.Clear();
            foreach (Column column in world.Columns)
                if (Gone(column)) leaving.Push(column);

            void Want(int cx, int cz)
            {
                if (!world.Has(cx, cz)) wanted.Add((Square(cx - x, cz - z), cx, cz));
            }
        }

        readonly Stack<Column> leaving = new Stack<Column>();

        bool Gone(Column column)
        {
            int far = sorted.reach + Spare;
            return Square(column.X - sorted.x, column.Z - sorted.z) > far * far
                && Math.Max(Math.Abs(column.X - sorted.homeX), Math.Abs(column.Z - sorted.homeZ)) > HomeReach + 1;
        }

        void DropOne()
        {
            if (leaving.Count == 0) return;
            Column column = leaving.Pop();
            if (world.ColumnAt(column.X, column.Z) == column && Gone(column) && !world.MustStay(column)) world.Detach(column);
        }
    }
}
