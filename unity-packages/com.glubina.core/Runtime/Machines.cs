using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    /// <summary>
    /// Machines. Levers and plates give a signal, cord on the ground carries it, and doors, hatches, traps, pumps and rails obey it.
    /// Whatever no cord touches works by itself or by hand, as if there were no signals at all.
    /// </summary>
    public sealed partial class Siege
    {
        const float PlateHolds = 0.5f, DoorWaits = 1.5f;
        const int MostGates = 64;

        /// <summary>Levers, plates and cord that touch one another.</summary>
        sealed class Net
        {
            public readonly List<Cell> Sources = new List<Cell>();
            public bool On;
        }

        readonly HashSet<Cell> machines = new HashSet<Cell>();
        readonly Dictionary<Cell, Net> netAt = new Dictionary<Cell, Net>();
        readonly Dictionary<Cell, List<Net>> fedBy = new Dictionary<Cell, List<Net>>();
        readonly List<Net> nets = new List<Net>();
        HashSet<Cell> live = new HashSet<Cell>(), liveBefore = new HashSet<Cell>();
        readonly Dictionary<Cell, float> pressed = new Dictionary<Cell, float>();
        /// <summary>Gates that will close as soon as nobody stands in them, and in how many seconds.</summary>
        readonly Dictionary<Cell, float> closing = new Dictionary<Cell, float>();
        readonly List<Cell> touched = new List<Cell>(), some = new List<Cell>();
        /// <summary>The cord has changed. After loading, what already has a signal does not start again.</summary>
        bool rewire = true, quiet;

        /// <summary>Whether cord reaches a thing, so that it waits for a signal.</summary>
        public bool IsLinked(Cell c) => fedBy.ContainsKey(Blocks.LowerDoor(c, world.Get(c)));
        /// <summary>Whether there is a signal in this cord, lever or plate, or for this thing.</summary>
        public bool IsLive(Cell c) => netAt.TryGetValue(c, out Net net) ? net.On : live.Contains(Blocks.LowerDoor(c, world.Get(c)));
        /// <summary>Whether someone stands on a plate.</summary>
        public bool IsPressed(Cell c) => pressed.ContainsKey(c);
        /// <summary>Spikes on a cord lie hidden in the ground until the signal comes.</summary>
        public bool Hidden(Cell spikes) => fedBy.ContainsKey(spikes) && !live.Contains(spikes);
        /// <summary>All cells with cord, rails, levers, plates, doors and hatches.</summary>
        public IReadOnlyCollection<Cell> Machines => machines;

        void FindMachines()
        {
            world.Follow(Blocks.IsMachine, (c, block) => machines.Add(c), gone => machines.RemoveWhere(gone));
            paths.Hidden = Hidden;
            run.Fluids.Stopped = c => fedBy.ContainsKey(c) && !live.Contains(c);
            world.Changed += (c, old, now) =>
            {
                if (Blocks.IsMachine(old)) machines.Remove(c);
                if (Blocks.IsMachine(now)) machines.Add(c);
                if (Blocks.Item(old) == Blocks.Item(now)) return;
                if (Obeys(old) || Obeys(now) || Carries(old) || Carries(now)) rewire = true;
                if (Blocks.IsMachine(old) || !Blocks.IsSolid(now)) touched.Add(c);
            };
        }

        static bool Carries(Block block) => block == Block.Cord || block == Block.Lever || block == Block.LeverOn || block == Block.Plate || block == Block.FoePlate;
        static bool Obeys(Block block) => Blocks.Opens(block) || Blocks.IsTrap(block) || block == Block.Pump || block == Block.Rail;
        /// <summary>Things of these kinds that stand side by side act as one.</summary>
        static bool ActsTogether(Block block) => Blocks.Opens(block) || block == Block.Spikes;

        /// <summary>Where a signal gets from a cell: beside it, also one step up or down, and right above and below.</summary>
        static readonly Cell[] Reaches = MakeReaches();

        static Cell[] MakeReaches()
        {
            var all = new List<Cell> { new Cell(0, 1, 0), new Cell(0, -1, 0) };
            foreach (Cell side in Cell.Sideways)
                for (int y = -1; y <= 1; y++) all.Add(side + new Cell(0, y, 0));
            return all.ToArray();
        }

        void Work(Body player, float seconds)
        {
            DropLoose();
            if (rewire) Rewire();
            Press(player, seconds);
            foreach (Net net in nets)
            {
                net.On = false;
                foreach (Cell c in net.Sources) net.On |= pressed.ContainsKey(c) || world.Get(c) == Block.LeverOn;
            }
            (live, liveBefore) = (liveBefore, live);
            live.Clear();
            foreach (var pair in fedBy)
                if (pair.Value.Exists(n => n.On)) live.Add(pair.Key);
            some.Clear();
            foreach (Cell c in live)
                if (!liveBefore.Contains(c)) some.Add(c);
            foreach (Cell c in some)
                if (!quiet) Signal(c, true);
            some.Clear();
            foreach (Cell c in liveBefore)
                if (!live.Contains(c)) some.Add(c);
            foreach (Cell c in some) Signal(c, false);
            quiet = false;
            CloseGates(player, seconds);
            RollCarts(player, seconds);
        }

        /// <summary>What stood on ground that is gone, and half a door, comes off.</summary>
        void DropLoose()
        {
            for (int i = 0; i < touched.Count; i++)
            {
                Cell c = touched[i], up = c.Up;
                Block here = world.Get(c), above = world.Get(up), below = world.Get(c.Down);
                if (Blocks.IsMachine(above) && Blocks.NeedsFloor(above) && !world.IsSolid(c)) world.Set(up, Block.Air);
                if ((above == Block.DoorTop || above == Block.OpenDoorTop) && here != Block.Door && here != Block.OpenDoor) world.Set(up, Block.Air);
                if ((below == Block.Door || below == Block.OpenDoor) && here != Block.DoorTop && here != Block.OpenDoorTop) world.Set(c.Down, Block.Air);
            }
            touched.Clear();
        }

        void Rewire()
        {
            rewire = false;
            nets.Clear();
            netAt.Clear();
            fedBy.Clear();
            var next = new Queue<Cell>();
            foreach (Cell from in machines)
            {
                if (!Carries(world.Get(from)) || netAt.ContainsKey(from)) continue;
                var net = new Net();
                nets.Add(net);
                netAt[from] = net;
                next.Enqueue(from);
                while (next.Count > 0)
                {
                    Cell c = next.Dequeue();
                    if (world.Get(c) != Block.Cord) net.Sources.Add(c);
                    foreach (Cell step in Reaches)
                    {
                        Cell n = c + step;
                        Block block = world.Get(n);
                        if (Obeys(block)) Feed(Blocks.LowerDoor(n, block), net);
                        else if (Carries(block) && !netAt.ContainsKey(n))
                        {
                            netAt[n] = net;
                            next.Enqueue(n);
                        }
                    }
                }
            }
            paths.Forget();
        }

        void Feed(Cell thing, Net net)
        {
            foreach (Cell c in Together(thing))
            {
                if (!fedBy.TryGetValue(c, out List<Net> feeds)) fedBy[c] = feeds = new List<Net>();
                if (!feeds.Contains(net)) feeds.Add(net);
            }
        }

        /// <summary>A thing and everything of its kind that stands side by side with it. Doors are named by their lower half.</summary>
        List<Cell> Together(Cell from)
        {
            var all = new List<Cell> { from };
            Block kind = Blocks.Item(world.Get(from));
            if (!ActsTogether(kind)) return all;
            // A gate may be several blocks high.
            for (int i = 0; i < all.Count && all.Count < MostGates; i++)
                foreach (Cell side in kind == Block.Gate ? Cell.Neighbours : Cell.Sideways)
                {
                    Cell n = all[i] + side;
                    Block block = world.Get(n);
                    if (Blocks.Item(block) == kind && block != Block.DoorTop && block != Block.OpenDoorTop && !all.Contains(n)) all.Add(n);
                }
            return all;
        }

        void Press(Body player, float seconds)
        {
            some.Clear();
            some.AddRange(pressed.Keys);
            foreach (Cell c in some)
            {
                Block block = world.Get(c);
                if ((pressed[c] -= seconds) <= 0f || (block != Block.Plate && block != Block.FoePlate)) pressed.Remove(c);
            }
            Step(player.Feet, player.Y, false);
            foreach (Helper helper in helpers) Step(CellAt(helper.X, helper.Y + 0.1f, helper.Z), helper.Y, false);
            foreach (Enemy enemy in enemies)
                if (!Flies(enemy.Kind) && enemy.Health > 0f) Step(enemy.Body.Feet, enemy.Body.Y, true);
        }

        void Step(Cell feet, float y, bool foe)
        {
            Block block = world.Get(feet);
            if (y - feet.Y > 0.4f || (block != Block.FoePlate && (block != Block.Plate))) return;
            if (block == Block.FoePlate && !foe) return;
            if (!pressed.ContainsKey(feet)) Note(SiegeEvent.PlateDown, feet);
            pressed[feet] = PlateHolds;
        }

        void Signal(Cell c, bool on)
        {
            Block block = world.Get(c);
            if (Blocks.Opens(block))
            {
                if (on) Open(c);
                else closing[c] = 0f;
            }
            else if (block == Block.Spikes) Rise(c, on);
            else if (block == Block.Keg && on) Light(trapAt[c], KegFuse);
        }

        void Rise(Cell c, bool up)
        {
            Note(up ? SiegeEvent.SpikesRise : SiegeEvent.SpikesHide, c);
            if (!up) return;
            bool struck = false;
            foreach (Enemy enemy in enemies)
            {
                if (enemy.Health <= 0f || Flies(enemy.Kind) || !enemy.Body.Feet.Equals(c) || enemy.Body.Y - c.Y > 0.6f) continue;
                // They come up with force.
                Hurt(enemy, SpikeDamage * 2f, enemy.Body.X, enemy.Body.Z, 0f, Way.Spikes);
                enemy.Pricked = SpikeEvery;
                struck = true;
            }
            if (!struck) return;
            Note(SiegeEvent.Pricks, c);
            Use(trapAt[c]);
        }

        void Open(Cell gate)
        {
            closing.Remove(gate);
            Block block = world.Get(gate);
            ushort look = world.Look(gate);
            if (block == Block.Hatch) world.Set(gate, Block.OpenHatch, look);
            else if (block == Block.Gate) world.Set(gate, Block.OpenGate, look);
            else if (block == Block.Door)
            {
                world.Set(gate, Block.OpenDoor, look);
                world.Set(gate.Up, Block.OpenDoorTop, look);
            }
            else return;
            Note(block == Block.Hatch ? SiegeEvent.HatchOpens : SiegeEvent.DoorOpens, gate);
        }

        void CloseGates(Body player, float seconds)
        {
            if (closing.Count == 0) return;
            some.Clear();
            some.AddRange(closing.Keys);
            foreach (Cell c in some)
            {
                Block block = world.Get(c);
                bool pane = block == Block.Glazing && Glazing.IsOpenDoor(world.Look(c));
                if (!pane && block != Block.OpenDoor && block != Block.OpenHatch && block != Block.OpenGate)
                {
                    closing.Remove(c);
                    continue;
                }
                if ((closing[c] -= seconds) > 0f || InTheWay(player, c, pane || block == Block.OpenDoor ? 2f : 1f)) continue;
                closing.Remove(c);
                if (pane)
                {
                    TurnPane(c, null);
                    continue;
                }
                ushort look = world.Look(c);
                if (block == Block.OpenHatch) world.Set(c, Block.Hatch, look);
                else if (block == Block.OpenGate) world.Set(c, Block.Gate, look);
                else
                {
                    world.Set(c, Block.Door, look);
                    world.Set(c.Up, Block.DoorTop, look);
                }
                Note(block == Block.OpenHatch ? SiegeEvent.HatchCloses : SiegeEvent.DoorCloses, c);
            }
        }

        bool InTheWay(Body player, Cell c, float height)
        {
            if (Within(player.X, player.Y, player.Z, player.HalfWidth, player.Height)) return true;
            foreach (Enemy enemy in enemies)
                if (Within(enemy.Body.X, enemy.Body.Y, enemy.Body.Z, enemy.Body.HalfWidth, enemy.Body.Height)) return true;
            foreach (Helper helper in helpers)
                if (Within(helper.X, helper.Y, helper.Z, 0.3f, 1.4f)) return true;
            foreach (Cart cart in carts)
                if (Within(cart.X, cart.Y, cart.Z, 0.45f, 0.9f)) return true;
            return false;

            bool Within(float x, float y, float z, float half, float tall) =>
                Math.Abs(x - c.X - 0.5f) < 0.5f + half && Math.Abs(z - c.Z - 0.5f) < 0.5f + half && y < c.Y + height && y + tall > c.Y;
        }

        /// <summary>The player's hand on a lever, a door, a hatch or a plate. False when there is nothing to turn.</summary>
        public bool Turn(Cell c, Body player = null)
        {
            if (run.State != RunState.Playing) return false;
            Block block = world.Get(c);
            switch (block)
            {
                case Block.Lever:
                case Block.LeverOn:
                    world.Set(c, block == Block.Lever ? Block.LeverOn : Block.Lever);
                    Note(SiegeEvent.LeverTurns, c);
                    return true;
                case Block.Plate:
                case Block.FoePlate:
                    world.Set(c, block == Block.Plate ? Block.FoePlate : Block.Plate);
                    pressed.Remove(c);
                    Note(SiegeEvent.LeverTurns, c);
                    return true;
            }
            if (block == Block.Glazing) return TurnPane(c, player);
            if (!Blocks.Opens(block)) return false;
            Cell gate = Blocks.LowerDoor(c, block);
            bool open = block == Block.OpenDoor || block == Block.OpenDoorTop || block == Block.OpenHatch || block == Block.OpenGate;
            foreach (Cell each in Together(gate))
            {
                if (open) closing[each] = 0f;
                else Open(each);
            }
            return true;
        }

        /// <summary>A settler opens a door on his way and shuts it behind him.</summary>
        void LetThrough(Cell c)
        {
            Block block = world.Get(c);
            if (block == Block.Glazing)
            {
                ushort look = world.Look(c);
                if (!Glazing.IsDoor(Glazing.PartOf(look))) return;
                Cell low = Glazing.PartOf(look) == Pane.DoorTop ? c.Down : c;
                // One that stands open anyway is left so.
                if (!Glazing.IsOpen(look)) TurnPane(low, null);
                else if (!closing.ContainsKey(low)) return;
                closing[low] = DoorWaits;
                return;
            }
            Cell gate = Blocks.LowerDoor(c, block);
            if (Blocks.IsGate(block))
            {
                foreach (Cell each in Together(gate))
                {
                    if (block == Block.Gate) Open(each);
                    if (block == Block.Gate || closing.ContainsKey(each)) closing[each] = DoorWaits;
                }
                return;
            }
            if (block != Block.Door && block != Block.DoorTop)
            {
                if (closing.ContainsKey(gate)) closing[gate] = DoorWaits;
                return;
            }
            Open(gate);
            closing[gate] = DoorWaits;
        }

        void WriteMachines(BinaryWriter to)
        {
            to.Write(closing.Count);
            foreach (Cell c in closing.Keys) to.Write(c);
            to.Write(carts.Count);
            foreach (Cart cart in carts)
            {
                to.Write(cart.Cell);
                to.Write((byte)Array.IndexOf(Cell.Sideways, cart.Way));
                to.Write(cart.Next.HasValue);
                to.Write(cart.Next ?? cart.Cell);
                to.Write(cart.Along);
                to.Write(cart.Speed);
                to.Write(cart.Powder);
            }
            to.Write(Riding == null ? -1 : carts.IndexOf(Riding));
        }

        void ReadMachines(BinaryReader from, int version)
        {
            quiet = true;
            for (int left = from.ReadInt32(); left > 0; left--) closing[from.ReadPlace(world, version)] = DoorWaits;
            for (int left = from.ReadInt32(); left > 0; left--)
            {
                Cell at = from.ReadPlace(world, version);
                byte way = from.ReadByte();
                bool moves = from.ReadBoolean();
                Cell next = from.ReadPlace(world, version);
                if (way >= Cell.Sideways.Length || carts.Count > 9999) throw new InvalidDataException("Bad cart.");
                var cart = new Cart(at, Cell.Sideways[way]) { Next = moves ? next : (Cell?)null, Along = from.ReadSingle(), Speed = from.ReadSingle(), Powder = from.ReadBoolean() };
                Settle(cart);
                carts.Add(cart);
            }
            int ridden = from.ReadInt32();
            if (ridden >= carts.Count) throw new InvalidDataException("Bad cart.");
            if (ridden >= 0) Riding = carts[ridden];
        }
    }
}
