using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>A mine cart on rails. It carries the player or a keg.</summary>
    public sealed class Cart
    {
        /// <summary>The rail it stands on or comes from, and the one it goes to.</summary>
        internal Cell Cell;
        internal Cell? Next;
        internal Cell Way;
        internal float Along;
        /// <summary>Heights of the rail where it stands, at the edge between the two cells, and where it goes to.</summary>
        internal float Start, Edge, End;
        /// <summary>Blocks per second.</summary>
        public float Speed { get; internal set; }
        /// <summary>Carries a keg that goes off at the first enemy.</summary>
        public bool Powder { get; internal set; }
        /// <summary>Seconds until a lit keg in it blows up, or null.</summary>
        public float? Fuse { get; internal set; }
        /// <summary>Middle of its floor.</summary>
        public float X { get; private set; }
        public float Y { get; private set; }
        public float Z { get; private set; }
        public float FaceX => Way.X;
        public float FaceZ => Way.Z;
        /// <summary>1 on the way up, -1 on the way down.</summary>
        public int Slope { get; private set; }
        internal bool Climbs => Next.HasValue && Next.Value.Y > Cell.Y;

        internal Cart(Cell cell, Cell way)
        {
            Cell = cell;
            Way = way;
        }

        internal void Settle()
        {
            Cell to = Next ?? Cell;
            X = Cell.X + 0.5f + (to.X - Cell.X) * Along;
            float rise = Next == null ? 0f : Along < 0.5f ? Edge - Start : End - Edge;
            Y = Along < 0.5f ? Start + rise * Along * 2f : Edge + rise * (Along * 2f - 1f);
            Slope = Math.Sign(rise);
            Z = Cell.Z + 0.5f + (to.Z - Cell.Z) * Along;
        }
    }

    /// <summary>
    /// Carts roll along rails, round corners and over steps one block high. The rider pushes where he looks; a rail with
    /// a signal drives every cart on it, and one that is on a cord without a signal stops them. A fast cart runs enemies over.
    /// </summary>
    public sealed partial class Siege
    {
        public const float CartFastest = 11f, RailSpeed = 9f, RamFrom = 2.5f, RamDamage = 4f;
        const float Pushes = 7f, Brakes = 14f, Drives = 40f, Rubs = 0.6f, Falls = 5f, CartFuse = 0.15f, CartReach = 3.2f;

        readonly List<Cart> carts = new List<Cart>();
        float wishX, wishZ;

        public IReadOnlyList<Cart> Carts => carts;
        /// <summary>The cart the player sits in, or null.</summary>
        public Cart Riding { get; private set; }

        bool IsRail(Cell c) => world.Get(c) == Block.Rail;
        /// <summary>A rail, or an open door with a rail behind it.</summary>
        bool Track(Cell c, Cell way) => (IsRail(c) || (world.Get(c) == Block.OpenDoor && IsRail(c + way))) && !world.IsSolid(c.Up);

        /// <summary>The next cell in a direction: straight, one up or one down.</summary>
        Cell? Leads(Cell from, Cell way)
        {
            Cell to = from + way;
            if (Track(to, way)) return to;
            if (!IsRail(from) && world.Get(from) != Block.OpenDoor) return null;
            if (IsRail(to.Up) && !world.IsSolid(to.Up.Up) && !world.IsSolid(from.Up.Up)) return to.Up;
            if (IsRail(to.Down) && !world.IsSolid(to) && !world.IsSolid(to.Up)) return to.Down;
            return null;
        }

        /// <summary>Where a rail climbs to: the side with a rail one block higher, or null when it lies flat.</summary>
        public Cell? Climb(Cell rail)
        {
            if (IsRail(rail) && !world.IsSolid(rail.Up.Up))
                foreach (Cell side in Cell.Sideways)
                    if (IsRail((rail + side).Up) && !world.IsSolid((rail + side).Up.Up)) return side;
            return null;
        }

        void Settle(Cart cart)
        {
            Cell to = cart.Next ?? cart.Cell;
            cart.Start = cart.Cell.Y + (Climb(cart.Cell).HasValue ? 0.5f : 0f);
            cart.End = to.Y + (Climb(to).HasValue ? 0.5f : 0f);
            cart.Edge = Math.Max(cart.Cell.Y, to.Y);
            cart.Settle();
        }

        /// <summary>Puts a cart from the bag on a rail.</summary>
        public bool PutCart(Cell rail, float lookX, float lookZ)
        {
            if (run.State != RunState.Playing || !IsRail(rail) || run.Count(Block.Cart) == 0 || world.IsSolid(rail.Up) || CartOn(rail) != null) return false;
            Cell way = Cell.Sideways[0];
            float best = float.MinValue;
            foreach (Cell side in Cell.Sideways)
            {
                float fits = side.X * lookX + side.Z * lookZ + (Leads(rail, side).HasValue ? 10f : 0f);
                if (fits <= best) continue;
                best = fits;
                way = side;
            }
            run.Give(Block.Cart, -1);
            var cart = new Cart(rail, way);
            Settle(cart);
            carts.Add(cart);
            Note(SiegeEvent.CartPut, rail);
            return true;
        }

        Cart CartOn(Cell c) => carts.Find(cart => cart.Cell.Equals(c) || (cart.Next.HasValue && cart.Next.Value.Equals(c)));

        /// <summary>The cart the player looks at from close by, or null.</summary>
        public Cart CartAhead(float x, float y, float z, float dx, float dy, float dz)
        {
            Cart best = null;
            float least = 0.9f;
            foreach (Cart cart in carts)
            {
                float cx = cart.X - x, cy = cart.Y + 0.5f - y, cz = cart.Z - z;
                float away = (float)Math.Sqrt(cx * cx + cy * cy + cz * cz);
                if (cart == Riding || away > 3.4f || away < 0.01f) continue;
                float straight = (cx * dx + cy * dy + cz * dz) / away;
                if (straight <= least || !Free(x, y, z, cart.X, cart.Y + 0.5f, cart.Z)) continue;
                least = straight;
                best = cart;
            }
            return best;
        }

        public bool Board(Cart cart, Body player)
        {
            if (run.State != RunState.Playing || cart.Powder || !carts.Contains(cart)) return false;
            Riding = cart;
            Seat(player);
            return true;
        }

        public void Leave(Body player)
        {
            if (Riding == null) return;
            Cart cart = Riding;
            Riding = null;
            Cell at = CellAt(cart.X, cart.Y + 0.5f, cart.Z);
            foreach (Cell side in new[] { new Cell(cart.Way.Z, 0, -cart.Way.X), new Cell(-cart.Way.Z, 0, cart.Way.X), new Cell(-cart.Way.X, 0, -cart.Way.Z), cart.Way })
                for (int y = 0; y <= 1; y++)
                {
                    Cell c = at + side + new Cell(0, y, 0);
                    if (world.IsSolid(c) || world.IsSolid(c.Up) || !world.IsSolid(c.Down) || CartOn(c) != null) continue;
                    player.MoveTo(c);
                    return;
                }
            player.MoveTo(at);
        }

        /// <summary>A keg from the bag into an empty cart, or back out of it.</summary>
        public bool Load(Cart cart)
        {
            if (cart == Riding || cart.Fuse.HasValue || (!cart.Powder && run.Count(Block.Keg) == 0)) return false;
            run.Give(Block.Keg, cart.Powder ? 1 : -1);
            cart.Powder = !cart.Powder;
            Note(SiegeEvent.CartPut, cart.Cell);
            return true;
        }

        /// <summary>A push by hand, for a cart nobody sits in.</summary>
        public void Shove(Cart cart, float x, float z)
        {
            if (cart == Riding || cart.Speed > 3f) return;
            if (cart.Next == null)
            {
                Cell? to = Choose(cart, x, z, true);
                if (to == null) return;
                Go(cart, to.Value);
            }
            else if (cart.Way.X * x + cart.Way.Z * z < 0f) TurnBack(cart);
            cart.Speed = 4.5f;
        }

        /// <summary>Where the rider wants to go, each frame: a direction on the ground no longer than 1.</summary>
        public void Drive(float x, float z)
        {
            wishX = x;
            wishZ = z;
        }

        void Seat(Body player) => player.Sit(Riding.X, Riding.Y + 0.22f, Riding.Z);

        void RollCarts(Body player, float seconds)
        {
            // The horn, death and the like take the rider away.
            if (Riding != null && (Math.Abs(player.X - Riding.X) > 1.2f || Math.Abs(player.Z - Riding.Z) > 1.2f || Math.Abs(player.Y - Riding.Y) > 1.8f)) Riding = null;
            foreach (Enemy enemy in enemies) enemy.Rammed -= seconds;
            for (int i = carts.Count - 1; i >= 0; i--)
            {
                Cart cart = carts[i];
                // Without its rail it goes back to the bag.
                if (!IsRail(cart.Cell) && world.Get(cart.Cell) != Block.OpenDoor)
                {
                    carts.RemoveAt(i);
                    run.Give(Block.Cart, 1);
                    if (cart.Powder) run.Give(Block.Keg, 1);
                    if (Riding == cart) Riding = null;
                    Note(SiegeEvent.CartTaken, cart.Cell);
                    continue;
                }
                Roll(cart, seconds);
                if (cart.Powder && !cart.Fuse.HasValue && enemies.Exists(e => Touches(cart, e, 0.7f))) cart.Fuse = 0f;
                if (cart.Fuse.HasValue && (cart.Fuse -= seconds) <= 0f)
                {
                    carts.RemoveAt(i);
                    Explode(cart.X, cart.Y + 0.6f, cart.Z, player);
                    continue;
                }
                Ram(cart);
            }
            if (Riding != null) Seat(player);
            wishX = wishZ = 0f;
        }

        void Roll(Cart cart, float seconds)
        {
            bool ridden = cart == Riding, linked = IsRail(cart.Cell) && fedBy.ContainsKey(cart.Cell), driven = linked && live.Contains(cart.Cell);
            float wish = ridden ? (float)Math.Sqrt(wishX * wishX + wishZ * wishZ) : 0f;
            if (cart.Next == null)
            {
                if (cart.Speed <= 0f && !driven && wish < 0.1f) return;
                if (cart.Speed > 0f && linked && !driven && wish < 0.1f)
                {
                    cart.Speed = 0f;
                    Note(SiegeEvent.CartStops, cart.Cell);
                    return;
                }
                Cell? to = Choose(cart, ridden ? wishX : 0f, ridden ? wishZ : 0f, cart.Speed <= 0f);
                if (to == null)
                {
                    if (cart.Speed > 3f) Note(SiegeEvent.CartStops, cart.Cell);
                    cart.Speed = 0f;
                    return;
                }
                Cart other = carts.Find(c => c != cart && (c.Cell.Equals(to.Value) || (c.Next.HasValue && c.Next.Value.Equals(to.Value))));
                if (other != null)
                {
                    // One pushes the other on.
                    if (other.Next == null && cart.Speed > 1f && Leads(other.Cell, cart.Way) is Cell on)
                    {
                        Go(other, on);
                        other.Speed = Math.Max(other.Speed, cart.Speed * 0.9f);
                    }
                    if (cart.Speed > 3f) Note(SiegeEvent.CartStops, cart.Cell);
                    cart.Speed = 0f;
                    return;
                }
                Go(cart, to.Value);
            }

            float push = 0f;
            if (wish > 0.1f)
            {
                float along = wishX * cart.Way.X + wishZ * cart.Way.Z;
                push = along > 0.3f ? Pushes : along < -0.3f ? -Brakes : 0f;
            }
            if (driven && cart.Speed < RailSpeed) push = Drives;
            float before = cart.Speed;
            cart.Speed += (push - Falls * cart.Slope - Rubs) * seconds;
            if (cart.Speed > CartFastest) cart.Speed = Math.Max(CartFastest, before - Brakes * seconds);
            if (cart.Speed <= 0f)
            {
                // On a slope it rolls back; on the level it stands where it is, until someone wants the other way.
                if (cart.Climbs || cart.Slope > 0 || push < 0f)
                {
                    TurnBack(cart);
                    cart.Speed = 0.05f;
                }
                else cart.Speed = 0f;
            }
            cart.Along += cart.Speed * seconds;
            // A fast cart may pass more than one cell in a tick only in a very slow game.
            if (cart.Along >= 1f)
            {
                cart.Cell = cart.Next.Value;
                cart.Next = null;
                cart.Along = 0f;
            }
            Settle(cart);
        }

        void Go(Cart cart, Cell to)
        {
            cart.Next = to;
            cart.Way = new Cell(to.X - cart.Cell.X, 0, to.Z - cart.Cell.Z);
            cart.Along = 0f;
        }

        static void TurnBack(Cart cart)
        {
            cart.Way = new Cell(-cart.Way.X, 0, -cart.Way.Z);
            if (cart.Next == null) return;
            (cart.Cell, cart.Next) = (cart.Next.Value, cart.Cell);
            cart.Along = 1f - cart.Along;
        }

        /// <summary>Which way from here: straight on if nobody wishes otherwise. Only a standing cart goes back.</summary>
        Cell? Choose(Cart cart, float x, float z, bool standing)
        {
            Cell? best = null;
            float most = float.MinValue;
            bool wished = x * x + z * z > 0.01f;
            foreach (Cell side in Cell.Sideways)
            {
                float straight = side.X * cart.Way.X + side.Z * cart.Way.Z, wish = side.X * x + side.Z * z;
                if (straight < 0f && !standing) continue;
                // Nobody climbs in to be taken the other way.
                if (standing && wished && wish < 0.3f) continue;
                float fits = straight + 3f * wish;
                if (fits <= most || !(Leads(cart.Cell, side) is Cell to)) continue;
                most = fits;
                best = to;
            }
            return best;
        }

        static bool Touches(Cart cart, Enemy enemy, float reach)
        {
            float x = enemy.Body.X - cart.X, z = enemy.Body.Z - cart.Z, y = enemy.Body.Y - cart.Y;
            reach += enemy.Body.HalfWidth;
            return enemy.Health > 0f && x * x + z * z < reach * reach && y > -1.2f - enemy.Body.Height * 0.3f && y < 1.3f;
        }

        void Ram(Cart cart)
        {
            if (cart.Speed < RamFrom) return;
            foreach (Enemy enemy in enemies)
            {
                if (enemy.Rammed > 0f || enemy == Keeper || !Touches(cart, enemy, 0.65f)) continue;
                enemy.Rammed = 0.6f;
                Hurt(enemy, cart.Speed * RamDamage, enemy.Body.X - cart.Way.X + 0.3f * cart.Way.Z, enemy.Body.Z - cart.Way.Z - 0.3f * cart.Way.X, cart.Speed);
                Note(SiegeEvent.CartRams, enemy.Body.X, enemy.MiddleY, enemy.Body.Z);
                cart.Speed *= enemy.Kind == EnemyKind.Brute ? 0.35f : 0.8f;
            }
        }
    }
}
