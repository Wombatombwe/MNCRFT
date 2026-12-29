using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>Draws doors, hatches, levers, plates, cord, rails and carts.</summary>
    public sealed partial class SiegeView
    {
        /// <summary>A machine put together from one or more models.</summary>
        sealed class Gear
        {
            public Figure Figure;
            /// <summary>What it is and how it is joined to its neighbours. When this changes it is built anew.</summary>
            public int Shape;
            /// <summary>Parts that move, and how they stood in the model.</summary>
            public Transform First, Second;
            public Quaternion FirstRest, SecondRest;
            public Vector3 FirstPlace;
            /// <summary>0..1: open, thrown over or pressed down.</summary>
            public float Part = -1f, Way = 1f, Glow;
            public bool Seen, Built;
            public Mesh Mesh;
        }

        const float MachineShown = 44f;

        readonly Dictionary<Cell, Gear> gears = new Dictionary<Cell, Gear>();
        readonly List<Cell> spare = new List<Cell>();
        readonly Dictionary<Cart, Figure> carts = new Dictionary<Cart, Figure>();
        readonly List<Cart> lost = new List<Cart>();

        internal int MachinesShown => gears.Count;

        void DrawMachines(Body player, float seconds)
        {
            foreach (Gear gear in gears.Values) gear.Seen = false;
            var eye = new Vector3(player.X, player.Y, player.Z);
            foreach (Cell c in siege.Machines)
            {
                Block block = run.World.Get(c);
                if (block == Block.DoorTop || block == Block.OpenDoorTop || Blocks.IsGate(block)) continue;
                var at = new Vector3(c.X + 0.5f, c.Y, c.Z + 0.5f);
                if ((at - eye).sqrMagnitude > MachineShown * MachineShown) continue;
                int shape = Shape(c, block);
                if (!gears.TryGetValue(c, out Gear gear) || gear.Shape != shape)
                {
                    float part = -1f;
                    if (gear != null)
                    {
                        Destroy(gear.Mesh);
                        Destroy(gear.Figure.Root);
                        if (gear.Shape >> 16 == shape >> 16) part = gear.Part;
                    }
                    gears[c] = gear = Build(c, block, shape);
                    gear.Part = part;
                }
                gear.Seen = true;
                Move(gear, c, block, at, eye, seconds);
            }
            spare.Clear();
            foreach (var pair in gears)
                if (!pair.Value.Seen) spare.Add(pair.Key);
            foreach (Cell c in spare)
            {
                Destroy(gears[c].Mesh);
                Destroy(gears[c].Figure.Root);
                gears.Remove(c);
            }
            DrawCarts(eye, seconds);
        }

        static bool Carries(Block block) => block == Block.Cord || block == Block.Lever || block == Block.LeverOn || block == Block.Plate || block == Block.FoePlate;
        static bool Joins(Block block) => Carries(block) || Blocks.Opens(block) || Blocks.IsTrap(block) || block == Block.Pump || block == Block.Rail;

        int Shape(Cell c, Block block)
        {
            World world = run.World;
            int joins = 0;
            if (Blocks.IsDoor(block))
            {
                // It stands across the way: between walls, or in line with other doors.
                int x = Side(new Cell(1, 0, 0)) + Side(new Cell(-1, 0, 0)), z = Side(new Cell(0, 0, 1)) + Side(new Cell(0, 0, -1));
                joins = (z > x ? 1 : 0) | (int)Shapes.StuffOf(world.Look(c)) << 8;
            }
            else if (Blocks.IsHatch(block)) joins = (int)Shapes.StuffOf(world.Look(c)) << 8;
            else if (block == Block.Cord)
            {
                for (int i = 0; i < 4; i++)
                {
                    Cell to = c + Cell.Sideways[i];
                    int how = Joins(world.Get(to)) ? 1 : Joins(world.Get(to.Up)) ? 2 : Joins(world.Get(to.Down)) ? 1 : 0;
                    joins |= how << (i * 2);
                }
            }
            else if (block == Block.Rail)
            {
                Cell? climb = siege.Climb(c);
                for (int i = 0; i < 4; i++)
                {
                    Cell to = c + Cell.Sideways[i];
                    if (climb.HasValue && climb.Value.Equals(Cell.Sideways[i])) joins |= 16 << i;
                    else if (IsTrack(to) || world.Get(to.Down) == Block.Rail) joins |= 1 << i;
                }
            }
            return ((int)(block == Block.FoePlate ? block : Blocks.Item(block)) << 16) | joins;

            int Side(Cell side)
            {
                Block next = world.Get(c + side);
                return Blocks.IsDoor(next) ? 3 : Blocks.IsOpaque(next) ? 2 : Blocks.IsSolid(next) ? 1 : 0;
            }

            bool IsTrack(Cell to) => world.Get(to) == Block.Rail || Blocks.IsDoor(world.Get(to));
        }

        static float Angle(int side) => Mathf.Atan2(Cell.Sideways[side].X, Cell.Sideways[side].Z) * Mathf.Rad2Deg;

        Gear Build(Cell c, Block block, int shape)
        {
            Gear gear;
            int joins = shape & 0xffff;
            if (block == Block.Cord)
            {
                gear = new Gear { Figure = Make("CordKnot") };
                for (int i = 0; i < 4; i++)
                {
                    int how = joins >> (i * 2) & 3;
                    if (how == 0) continue;
                    Add(gear.Figure, "CordArm", Quaternion.Euler(0f, Angle(i), 0f));
                    if (how == 2) Add(gear.Figure, "CordRise", Quaternion.Euler(0f, Angle(i), 0f));
                }
            }
            else if (block == Block.Rail)
            {
                gear = new Gear { Figure = Empty("Rail") };
                int flat = joins & 15, climb = joins >> 4;
                if (climb > 0)
                {
                    int side = climb == 1 ? 0 : climb == 2 ? 1 : climb == 4 ? 2 : 3;
                    Transform ramp = Add(gear.Figure, "Rail", Quaternion.Euler(-45f, Angle(side), 0f));
                    ramp.localPosition = new Vector3(0f, 0.5f, 0f);
                    ramp.localScale = new Vector3(1f, 1f, 1.4142f);
                }
                else if (Corner(flat) is float turn) Add(gear.Figure, "RailCurve", Quaternion.Euler(0f, turn, 0f));
                else
                {
                    bool x = false, z = false;
                    for (int i = 0; i < 4; i++)
                        if ((flat & 1 << i) != 0)
                        {
                            if (Cell.Sideways[i].X != 0) x = true;
                            else z = true;
                        }
                    if (z || !x) Add(gear.Figure, "Rail", Quaternion.identity);
                    if (x) Add(gear.Figure, "Rail", Quaternion.Euler(0f, 90f, 0f));
                }
                gear.Figure.Parts = gear.Figure.Root.GetComponentsInChildren<Renderer>();
            }
            else if (joins >> 8 > (int)Stuff.Oak && (Blocks.IsDoor(block) || Blocks.IsHatch(block)))
            {
                // Of any other stuff they are put together from the same boxes as the shapes.
                gear = new Gear { Figure = Empty(block.ToString()), Built = true };
                bool door = Blocks.IsDoor(block);
                var hinge = new GameObject("Leaf");
                hinge.transform.SetParent(gear.Figure.Root.transform, false);
                hinge.transform.localPosition = new Vector3(-0.5f, door ? 0f : 0.85f, door ? 0f : -0.5f);
                gear.Mesh = view.Panel(Shapes.Leaf(door ? Block.Door : Block.Hatch, (Stuff)(joins >> 8)), hinge);
                gear.First = hinge.transform;
                gear.FirstRest = Quaternion.identity;
                gear.Figure.Turn = (joins & 1) * 90f;
                gear.Figure.Parts = gear.Figure.Root.GetComponentsInChildren<Renderer>();
            }
            else
            {
                string model = Blocks.IsDoor(block) ? "Door" : Blocks.IsHatch(block) ? "Hatch" : block == Block.Plate ? "Plate" : block == Block.FoePlate ? "FoePlate" : "Lever";
                gear = new Gear { Figure = Make(model) };
                foreach (Renderer part in gear.Figure.Parts)
                {
                    if (part.name.Contains("_Left") || part.name.Contains("_Arm") || part.name.Contains("_Top")) gear.First = part.transform;
                    if (part.name.Contains("_Right")) gear.Second = part.transform;
                }
                gear.FirstRest = gear.First.rotation;
                gear.FirstPlace = gear.First.position;
                if (gear.Second) gear.SecondRest = gear.Second.rotation;
                if (model == "Door") gear.Figure.Turn = (joins & 1) * 90f;
            }
            gear.Shape = shape;
            return gear;
        }

        /// <summary>The turn of a bend that joins exactly two sides next to each other, or null.</summary>
        static float? Corner(int sides)
        {
            int count = 0;
            var sum = Vector2.zero;
            for (int i = 0; i < 4; i++)
                if ((sides & 1 << i) != 0)
                {
                    count++;
                    sum += new Vector2(Cell.Sideways[i].X, Cell.Sideways[i].Z);
                }
            if (count != 2 || sum == Vector2.zero) return null;
            // The model joins +Z and +X.
            return Mathf.Atan2(sum.x, sum.y) * Mathf.Rad2Deg - 45f;
        }

        Figure Empty(string label)
        {
            var root = new GameObject(label);
            root.transform.SetParent(transform, false);
            return new Figure { Root = root };
        }

        Transform Add(Figure figure, string model, Quaternion turn)
        {
            var holder = new GameObject(model).transform;
            holder.SetParent(figure.Root.transform, false);
            foreach (Renderer part in Instantiate(Art.Load<GameObject>("Models/" + model), holder).GetComponentsInChildren<Renderer>()) part.sharedMaterial = view.ColourMaterial;
            holder.localRotation = turn;
            figure.Parts = figure.Root.GetComponentsInChildren<Renderer>();
            return holder;
        }

        void Move(Gear gear, Cell c, Block block, Vector3 at, Vector3 eye, float seconds)
        {
            Figure figure = gear.Figure;
            bool door = Blocks.IsDoor(block), hatch = Blocks.IsHatch(block), live = siege.IsLive(c);
            bool on = block == Block.OpenDoor || block == Block.OpenHatch || block == Block.LeverOn || siege.IsPressed(c);
            // A door opens away from whoever stands before it.
            if (door && gear.Part <= 0f) gear.Way = Vector3.Dot(Quaternion.Euler(0f, figure.Turn, 0f) * Vector3.forward, eye - at) > 0f ? -1f : 1f;
            gear.Part = gear.Part < 0f ? on ? 1f : 0f : Mathf.MoveTowards(gear.Part, on ? 1f : 0f, seconds * (door ? 4.5f : hatch ? 6f : 8f));
            gear.Glow = Mathf.MoveTowards(gear.Glow, live ? 1f : 0f, seconds * 8f);
            Quaternion turn = Quaternion.Euler(0f, figure.Turn, 0f);
            figure.Root.transform.SetPositionAndRotation(at, turn);
            float part = Mathf.SmoothStep(0f, 1f, gear.Part);
            if (door)
            {
                gear.First.rotation = turn * Quaternion.Euler(0f, -88f * part * gear.Way, 0f) * gear.FirstRest;
                if (gear.Second) gear.Second.rotation = turn * Quaternion.Euler(0f, 88f * part * gear.Way, 0f) * gear.SecondRest;
            }
            else if (hatch)
            {
                gear.First.rotation = Quaternion.Euler(0f, 0f, -88f * gear.Part * gear.Part) * gear.FirstRest;
                if (gear.Second) gear.Second.rotation = Quaternion.Euler(0f, 0f, 88f * gear.Part * gear.Part) * gear.SecondRest;
            }
            else if (block == Block.Lever || block == Block.LeverOn) gear.First.rotation = Quaternion.Euler(-38f + 76f * part, 0f, 0f) * gear.FirstRest;
            else if (gear.First) gear.First.position = at + gear.FirstPlace + Vector3.down * (0.055f * gear.Part);
            Light(figure, c, block == Block.Cord ? 0.22f * gear.Glow : 0f, block == Block.Cord ? 0.02f + 2.2f * gear.Glow : 0.3f, 0f);
        }

        void DrawCarts(Vector3 eye, float seconds)
        {
            lost.Clear();
            lost.AddRange(carts.Keys);
            foreach (Cart cart in siege.Carts)
            {
                lost.Remove(cart);
                var at = new Vector3(cart.X, cart.Y, cart.Z);
                float along = Mathf.Atan2(cart.FaceX, cart.FaceZ) * Mathf.Rad2Deg;
                if (!carts.TryGetValue(cart, out Figure figure))
                {
                    carts[cart] = figure = Make("Cart");
                    foreach (Renderer part in figure.Parts)
                        if (part.name.Contains("_Axle")) figure.Joints.Add(new Joint { Part = part.transform, Role = Role.Tip, Rest = part.transform.rotation });
                    Transform keg = Add(figure, "Keg", Quaternion.identity);
                    keg.localPosition = new Vector3(0f, 0.34f, 0f);
                    keg.localScale = Vector3.one * 0.62f;
                    figure.Shield = keg.gameObject;
                    figure.Turn = along;
                    figure.Last = at;
                    figure.Hum = figure.Root.AddComponent<AudioSource>();
                    figure.Hum.clip = Art.Load<AudioClip>("Sounds/cart_loop");
                    figure.Hum.loop = true;
                    figure.Hum.spatialBlend = 1f;
                    figure.Hum.rolloffMode = AudioRolloffMode.Linear;
                    figure.Hum.maxDistance = 30f;
                }
                bool shown = (at - eye).sqrMagnitude < TrapShown * TrapShown;
                foreach (Renderer part in figure.Parts) part.enabled = shown;
                // Both ends are alike, so it never has to turn right round.
                float turn = Mathf.DeltaAngle(figure.Turn, along);
                if (Mathf.Abs(turn) > 90f) turn -= 180f * Mathf.Sign(turn);
                figure.Turn += turn * (1f - Mathf.Exp(-seconds * 13f));
                Vector3 nose = Quaternion.Euler(0f, figure.Turn, 0f) * Vector3.forward;
                float forward = nose.x * cart.FaceX + nose.z * cart.FaceZ >= 0f ? 1f : -1f;
                figure.LookY = Mathf.Lerp(figure.LookY, -45f * cart.Slope * forward, 1f - Mathf.Exp(-seconds * 14f));
                figure.Walked += Vector3.Dot(at - figure.Last, nose) / 0.119f * Mathf.Rad2Deg;
                figure.Last = at;
                Quaternion stands = Quaternion.Euler(figure.LookY, figure.Turn, 0f);
                figure.Root.transform.SetPositionAndRotation(at, stands);
                foreach (Joint axle in figure.Joints) axle.Part.rotation = stands * Quaternion.Euler(figure.Walked, 0f, 0f) * axle.Rest;
                figure.Shield.SetActive(cart.Powder);
                figure.Pace = Mathf.MoveTowards(figure.Pace, seconds > 0f ? Mathf.Clamp01(cart.Speed / Siege.CartFastest) : 0f, Time.unscaledDeltaTime * 4f);
                figure.Hum.volume = Mathf.Sqrt(figure.Pace) * 0.7f * Settings.Now.effects / 100f;
                figure.Hum.pitch = 0.65f + 0.6f * figure.Pace;
                if (figure.Pace > 0.02f && !figure.Hum.isPlaying) figure.Hum.Play();
                else if (figure.Pace <= 0.02f && figure.Hum.isPlaying) figure.Hum.Stop();
                Light(figure, new Cell(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y + 0.5f), Mathf.FloorToInt(at.z)), 0f, cart.Fuse.HasValue ? 1.5f + Mathf.Sin(Time.time * 45f) : 0.4f, 0f);
            }
            foreach (Cart cart in lost)
            {
                Destroy(carts[cart].Root);
                carts.Remove(cart);
            }
        }
    }
}
