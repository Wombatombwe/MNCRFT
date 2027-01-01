using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>Plain vertex data, so the engine side only has to copy it into a mesh.</summary>
    public sealed class MeshData
    {
        /// <summary>x, y, z per vertex, relative to the chunk corner.</summary>
        public readonly List<float> Positions = new List<float>();
        /// <summary>x, y, z per vertex.</summary>
        public readonly List<float> Normals = new List<float>();
        /// <summary>u, v per vertex, 0..1 inside one tile; of a shape in metres, see <see cref="Shape"/>.</summary>
        public readonly List<float> Uvs = new List<float>();
        /// <summary>Atlas tile per vertex.</summary>
        public readonly List<int> Tiles = new List<int>();
        /// <summary>The side of its block a vertex belongs to, as in Cell.Neighbours. Normals bend at the edges, this does not.</summary>
        public readonly List<int> Sides = new List<int>();
        /// <summary>sky light, lamp light, ambient occlusion per vertex, each 0..1.</summary>
        public readonly List<float> Shade = new List<float>();
        public readonly List<int> Triangles = new List<int>();
        /// <summary>Those one sees through.</summary>
        public readonly List<int> Glass = new List<int>();
        /// <summary>Blocks put together from parts, whose shape the engine side knows.</summary>
        public readonly List<Solid> Solids = new List<Solid>();
        /// <summary>For each open side of each of them <see cref="Solid.PerSide"/> numbers, in the order of the sides.</summary>
        public readonly List<float> Around = new List<float>();

        /// <summary>Added to a side: part of a shape, which knows itself how its picture lies; too thin for hollows; the picture lies on its side.</summary>
        public const int Shape = 8, Thin = 16, Turned = 32;

        public int VertexCount => Tiles.Count;

        public void Clear()
        {
            Positions.Clear();
            Normals.Clear();
            Uvs.Clear();
            Tiles.Clear();
            Sides.Clear();
            Shade.Clear();
            Triangles.Clear();
            Glass.Clear();
            Solids.Clear();
            Around.Clear();
        }
    }

    /// <summary>A block put together from parts, as it stands in a chunk.</summary>
    public readonly struct Solid
    {
        /// <summary>
        /// Of each open side: sky light, lamp light and occlusion at its four corners, which go around from the lowest place;
        /// then what is beyond its four edges, low and high along the picture, low and high up it.
        /// </summary>
        public const int PerSide = 16;
        /// <summary>Beyond an edge: nothing, so the block ends there, or a block whose parts go on. Else how deep the wall begins that closes the joints.</summary>
        public const float Open = -1f, GoesOn = -2f;
        /// <summary>Beyond an edge there is nothing, but another block touches this one just there. Both are a little smaller than their cells, so a slit would stay between them.</summary>
        public const float Touch = -3f;

        public readonly Cell At;
        public readonly int Model, Variant;
        /// <summary>One bit for each side in Cell.Neighbours that is seen.</summary>
        public readonly int Sides;

        public Solid(Cell at, int model, int variant, int sides) => (At, Model, Variant, Sides) = (at, model, variant, sides);
    }

    /// <summary>A kind of block that is put together from parts, see tools/assets/solid.py.</summary>
    public sealed class SolidModel
    {
        public Block Block;
        /// <summary>Of which stuff, when the block is a <see cref="Core.Block.Cube"/>.</summary>
        public Stuff Stuff;
        public int Variants;
        /// <summary>The first of its pictures, four of which make a tile. Each variant has six.</summary>
        public int Picture;
        /// <summary>How deep the ground between the parts lies on each side.</summary>
        public float[] Inset;
    }

    public static class Mesher
    {
        /// <summary>Atlas tile for the side of a grass block; other tiles equal the block value.</summary>
        public const int GrassSideTile = 63;
        // From the second sheet of pictures.
        const int RedGillsTile = 74, BlueGillsTile = 75, SandstoneTopTile = 76, ClayTopTile = 77, PaleClayTopTile = 78;
        /// <summary>Stone of the Keeper's hall with a glowing rune.</summary>
        public const int RuneTile = 62;

        // Right and up for each direction in Cell.Neighbours, with right x up = -normal,
        // which gives clockwise front faces as Unity expects.
        static readonly Cell[] Right =
        {
            new Cell(0, 0, 1), new Cell(0, 0, -1), new Cell(1, 0, 0),
            new Cell(-1, 0, 0), new Cell(-1, 0, 0), new Cell(1, 0, 0)
        };

        static readonly Cell[] Up =
        {
            new Cell(0, 1, 0), new Cell(0, 1, 0), new Cell(0, 0, 1),
            new Cell(0, 0, 1), new Cell(0, 1, 0), new Cell(0, 1, 0)
        };

        /// <summary>The first tile with pictures of blocks that are put together from parts.</summary>
        public const int SolidTiles = 128;
        /// <summary>The tiles of the leaves of maple, acacia and palm.</summary>
        public const int LeafTiles = Stuffs.RedLeaf;

        static SolidModel[] models = Array.Empty<SolidModel>();
        /// <summary>The number of the model of a watered field. It is no block of its own: the cell says <see cref="Block.Tilled"/>, and its second byte that it is wet.</summary>
        public const Block WetField = (Block)256;
        static readonly int[] ofBlock = new int[257], ofStuff = new int[Stuffs.Most];

        /// <summary>Tells which blocks are put together from parts.</summary>
        /// <param name="old">The old look: only blocks that have no other pictures.</param>
        public static void Use(SolidModel[] all, bool old = false)
        {
            Array.Clear(ofBlock, 0, ofBlock.Length);
            Array.Clear(ofStuff, 0, ofStuff.Length);
            models = all;
            for (int i = 0; i < all.Length; i++)
                if (old && !Only(all[i])) continue;
                else if (all[i].Stuff != Stuff.None) ofStuff[(int)all[i].Stuff] = i + 1;
                else ofBlock[(int)all[i].Block] = i + 1;
        }

        /// <summary>Whether what a model shows has no other pictures: it came after the change of the look.</summary>
        public static bool Only(in SolidModel model) => Blocks.IsWork(model.Block) || model.Block == Block.Tilled || model.Block == WetField || Blocks.IsNature(model.Block) && !Blocks.IsLeaves(model.Block) || model.Stuff >= Stuff.Maple;

        /// <summary>The number of the model of a block, or -1. The runes of the hall are pictures, and so is what bears them.</summary>
        static int ModelAt(World world, Cell c, Block block) => block == Block.Vault && (Rune(world, c, 0) || Rune(world, c, 2)) ? -1 : (block == Block.Cube ? ofStuff[(int)Shapes.StuffOf(world.Look(c))] : (int)block < 256 ? ofBlock[block == Block.Tilled && (world.Look(c) & 1) != 0 && ofBlock[(int)WetField] > 0 ? (int)WetField : (int)block] : 0) - 1;

        /// <summary>
        /// Which of its looks a block has. They follow each other in a fixed order along each axis, so each has always the same
        /// neighbours, and its stones and boards go on in them. See step in tools/assets/solid.py, where the last axis is up.
        /// </summary>
        public static int VariantAt(Cell c, int many)
        {
            int v = many < 2 ? 0 : (many < 4 ? c.X + c.Y + c.Z : c.X + 2 * c.Y + 3 * c.Z) % many;
            return v < 0 ? v + many : v;
        }

        /// <summary>Along the picture and up it, for sides that look along x, y and z.</summary>
        static readonly Cell[] Along = { new Cell(0, 0, 1), new Cell(1, 0, 0), new Cell(1, 0, 0) }, Upward = { new Cell(0, 1, 0), new Cell(0, 0, 1), new Cell(0, 1, 0) };

        static bool AddSolid(World world, LightMap light, MeshData mesh, Cell local, Cell c, int model)
        {
            int sides = 0;
            for (int side = 0; side < 6; side++)
                if (!Blocks.IsOpaque(world.Get(c + Cell.Neighbours[side]))) sides |= 1 << side;
            if (sides == 0) return false;
            mesh.Solids.Add(new Solid(local, model, VariantAt(c, models[model].Variants), sides));
            for (int side = 0; side < 6; side++)
            {
                if ((sides >> side & 1) == 0) continue;
                Cell n = Cell.Neighbours[side], along = Along[side >> 1], up = Upward[side >> 1];
                Corners(world, light, c + n, side);
                bool turned = Right[side].X + Right[side].Z < 0;
                for (int corner = 0; corner < 4; corner++)
                {
                    int from = turned ? corner ^ 1 : corner;
                    for (int k = 0; k < 3; k++) mesh.Around.Add(lights[from * 3 + k]);
                }
                for (int edge = 0; edge < 4; edge++)
                {
                    Cell way = edge < 2 ? along : up, next = (edge & 1) == 0 ? c + new Cell(-way.X, -way.Y, -way.Z) : c + way;
                    Block beyond = world.Get(next);
                    if (!Blocks.IsOpaque(beyond))
                    {
                        mesh.Around.Add(Blocks.IsOpaque(world.Get(next + n)) ? Solid.Touch : Solid.Open);
                        continue;
                    }
                    int other = Blocks.IsOpaque(world.Get(next + n)) ? -1 : ModelAt(world, next, beyond);
                    float deep = other < 0 ? 0f : models[other].Inset[side];
                    mesh.Around.Add(deep >= models[model].Inset[side] ? Solid.GoesOn : deep);
                }
            }
            return true;
        }

        /// <summary>
        /// Builds visible faces of one chunk. Torches, traps and sites are drawn as models, not here.
        /// Near ones have blocks put together from parts; further off these are plain faces with a picture of the parts.
        /// Whoever has little time may have the layers from one up to another only, and the next ones added later.
        /// </summary>
        public static void Build(World world, LightMap light, Cell chunk, MeshData mesh, bool near = false, int from = 0, int to = World.ChunkSize)
        {
            if (from == 0) mesh.Clear();
            around ??= new Around();
            const int size = World.ChunkSize;
            for (int y = from; y < to; y++)
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                var local = new Cell(x, y, z);
                var c = new Cell(chunk.X * size + x, chunk.Y * size + y, chunk.Z * size + z);
                Block block = world.Get(c);
                if (!world.Contains(c)) continue;
                if (Blocks.IsShape(block) && block != Block.Cube)
                {
                    AddShape(world, light, mesh, local, c, block, false);
                    continue;
                }
                if (!Blocks.IsOpaque(block)) continue;
                int model = models.Length == 0 ? -1 : ModelAt(world, c, block);
                if (model >= 0 && near)
                {
                    AddSolid(world, light, mesh, local, c, model);
                    continue;
                }
                int picture = model < 0 ? -1 : models[model].Picture + VariantAt(c, models[model].Variants) * 6;
                bool seen = false;
                for (int side = 0; side < 6; side++)
                {
                    Cell front = c + Cell.Neighbours[side];
                    if (Blocks.IsOpaque(world.Get(front))) continue;
                    if (!seen) around.Look(world, c);
                    seen = true;
                    AddFace(world, light, mesh, local, front, side, block == Block.Vault && Rune(world, c, side) ? RuneTile : block == Block.Cube ? CubeTile(world.Look(c), side) : Tile(block, side), picture < 0 ? -1 : picture + side);
                }
            }
        }

        static int CubeTile(ushort look, int side)
        {
            StuffInfo info = Stuffs.Info(Shapes.StuffOf(look));
            return side == 2 || side == 3 ? info.Top : info.Side;
        }

        static void AddShape(World world, LightMap light, MeshData mesh, Cell local, Cell c, Block block, bool cracks) =>
            AddBoxes(world, light, mesh, local, c, Shapes.Draw(world, c, block), cracks);

        /// <summary>Boxes by themselves in full light, for a door that swings or a thing in the hand. The middle of the cell is at 0.5.</summary>
        public static void BuildBoxes(List<Box> boxes, MeshData mesh)
        {
            mesh.Clear();
            AddBoxes(null, null, mesh, new Cell(0, 0, 0), default, boxes, false);
        }

        static void AddBoxes(World world, LightMap light, MeshData mesh, Cell local, Cell c, List<Box> boxes, bool cracks)
        {
            Block block = world == null ? Block.Air : world.Get(c);
            ushort look = world == null ? (ushort)0 : world.Look(c);
            for (int k = 0; k < boxes.Count; k++)
            {
                Box b = boxes[k];
                float wide = b.X1 - b.X0, high = b.Y1 - b.Y0, deep = b.Z1 - b.Z0;
                int longest = high >= wide && high >= deep ? 1 : wide >= deep ? 0 : 2;
                for (int side = 0; side < 6; side++)
                {
                    Cell n = Cell.Neighbours[side];
                    float plane = side == 0 ? b.X1 : side == 1 ? b.X0 : side == 2 ? b.Y1 : side == 3 ? b.Y0 : side == 4 ? b.Z1 : b.Z0;
                    bool edge = plane == ((side & 1) == 0 ? 16f : 0f);
                    if (edge && world != null)
                    {
                        Cell front = c + n;
                        Block next = world.Get(front);
                        // Between the parts of a block one can see what lies against it.
                        if ((Blocks.IsOpaque(next) && (models.Length == 0 || ModelAt(world, front, next) < 0)) || (b.Glass && next == block && world.Look(front) == look)) continue;
                    }
                    if (Inside(boxes, k, side, plane)) continue;
                    int axis = side >> 1, first = mesh.VertexCount;
                    // The grain runs along the picture; a board that stands or lies across has it turned.
                    bool turned = b.Along && longest == (axis == 1 ? 2 : 1) && axis != longest;
                    int flags = side | MeshData.Shape | (b.Fine ? MeshData.Thin : 0) | (turned ? MeshData.Turned : 0);
                    float shift = 0f;
                    if (b.Along)
                    {
                        // A thin piece is cut out of the middle of one board, each out of another.
                        float low = turned ? axis == 0 ? b.Z0 : b.X0 : axis == 1 ? b.Z0 : b.Y0, size = turned ? axis == 0 ? deep : wide : axis == 1 ? deep : high;
                        if (size < 4f) shift = ((k * 5 + side) % 4 * 4f + (4f - size) * 0.5f - low) / 16f;
                    }
                    for (int corner = 0; corner < 4; corner++)
                    {
                        int cr = corner == 1 || corner == 2 ? 1 : -1, cu = corner >= 2 ? 1 : -1;
                        Cell r = Right[side], u = Up[side];
                        float x = Pick(n.X + cr * r.X + cu * u.X, b.X0, b.X1), y = Pick(n.Y + cr * r.Y + cu * u.Y, b.Y0, b.Y1), z = Pick(n.Z + cr * r.Z + cu * u.Z, b.Z0, b.Z1);
                        mesh.Positions.Add(local.X + x);
                        mesh.Positions.Add(local.Y + y);
                        mesh.Positions.Add(local.Z + z);
                        mesh.Normals.Add(n.X);
                        mesh.Normals.Add(n.Y);
                        mesh.Normals.Add(n.Z);
                        float across = axis == 0 ? z : x, up = axis == 1 ? z : y;
                        if (!cracks && !b.Along)
                        {
                            across += axis == 0 ? local.Z : local.X;
                            up += axis == 1 ? local.Z : local.Y;
                        }
                        if (turned) (across, up) = (up, across);
                        mesh.Uvs.Add(across);
                        mesh.Uvs.Add(cracks ? up : up + shift);
                        mesh.Tiles.Add(cracks ? 0 : axis == 1 ? b.Top : b.Side);
                        mesh.Sides.Add(flags);
                        if (world == null)
                        {
                            mesh.Shade.Add(1f);
                            mesh.Shade.Add(0f);
                            mesh.Shade.Add(1f);
                        }
                        else Shine(world, light, mesh, c, x, y, z, n);
                    }
                    List<int> triangles = b.Glass && !cracks ? mesh.Glass : mesh.Triangles;
                    triangles.Add(first);
                    triangles.Add(first + 2);
                    triangles.Add(first + 1);
                    triangles.Add(first);
                    triangles.Add(first + 3);
                    triangles.Add(first + 2);
                }
            }

            float Pick(int sign, float low, float high) => (sign > 0 ? high : low) / 16f;
        }

        /// <summary>Whether another box of the same shape lies flat against the whole of a side, so that nobody will ever see it.</summary>
        static bool Inside(List<Box> boxes, int k, int side, float plane)
        {
            Box b = boxes[k];
            for (int i = 0; i < boxes.Count; i++)
            {
                if (i == k) continue;
                Box o = boxes[i];
                if (o.Glass) continue;
                bool x = o.X0 <= b.X0 && o.X1 >= b.X1, y = o.Y0 <= b.Y0 && o.Y1 >= b.Y1, z = o.Z0 <= b.Z0 && o.Z1 >= b.Z1;
                bool over = side < 2 ? y && z && Holds(o.X0, o.X1) : side < 4 ? x && z && Holds(o.Y0, o.Y1) : x && y && Holds(o.Z0, o.Z1);
                if (over) return true;
            }
            return false;

            bool Holds(float low, float high) => (side & 1) == 0 ? low <= plane && high > plane : high >= plane && low < plane;
        }

        /// <summary>Light and shade at any point: what the eight cells around it have, the filled ones left out.</summary>
        static void Shine(World world, LightMap light, MeshData mesh, Cell c, float x, float y, float z, Cell n)
        {
            // A little out of the face, so that its own side counts more than what is behind it.
            x += n.X * 0.12f - 0.5f;
            y += n.Y * 0.12f - 0.5f;
            z += n.Z * 0.12f - 0.5f;
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y), iz = (int)Math.Floor(z);
            float fx = x - ix, fy = y - iy, fz = z - iz, sky = 0f, lamp = 0f, open = 0f, filled = 0f;
            for (int i = 0; i < 8; i++)
            {
                float part = ((i & 1) == 0 ? 1f - fx : fx) * ((i & 2) == 0 ? 1f - fy : fy) * ((i & 4) == 0 ? 1f - fz : fz);
                if (part <= 0f) continue;
                var at = new Cell(c.X + ix + (i & 1), c.Y + iy + (i >> 1 & 1), c.Z + iz + (i >> 2));
                if (Blocks.IsOpaque(world.Get(at)))
                {
                    filled += part;
                    continue;
                }
                sky += light.Sky(at) * part;
                lamp += light.Lamp(at) * part;
                open += part;
            }
            if (open < 0.001f)
            {
                sky = light.Sky(c);
                lamp = light.Lamp(c);
                open = 1f;
            }
            mesh.Shade.Add(sky / (open * LightMap.Max));
            mesh.Shade.Add(lamp / (open * LightMap.Max));
            mesh.Shade.Add(Math.Max(0f, 1f - filled * 1.1f));
        }

        // A ring on the floor and a belt along the wall.
        static bool Rune(World world, Cell c, int side)
        {
            int x = c.X - world.Heart.X, y = c.Y - world.Heart.Y, z = c.Z - world.Heart.Z;
            if (side == 2) return y == -1 && Math.Abs(Math.Sqrt(x * x + z * z) - 7) < 0.5;
            return side != 3 && y == 3 && (x + z) % 2 == 0;
        }

        static int Tile(Block block, int side)
        {
            if (side == 2 || side == 3)
                switch (block)
                {
                    // Beds of rock are seen from the side only.
                    case Block.Sandstone: return SandstoneTopTile;
                    case Block.Clay: return ClayTopTile;
                    case Block.PaleClay: return PaleClayTopTile;
                    case Block.RedCap: return side == 3 ? RedGillsTile : (int)block;
                    case Block.BlueCap: return side == 3 ? BlueGillsTile : (int)block;
                }
            if (block >= Block.RedLeaves && block <= Block.PalmLeaves) return Stuffs.RedLeaf + (block - Block.RedLeaves);
            if (block == Block.Shelf && (side == 2 || side == 3)) return (int)Block.Planks;
            if (block != Block.Grass || side == 2) return (int)block;
            return side == 3 ? (int)Block.Dirt : GrassSideTile;
        }

        // Moves are whole parts of 2048 and places on a face whole parts of 16. Such numbers add up without any error,
        // so two chunks, or two faces that count from different corners, get the same point to the last bit.
        // How far from an edge the rounding begins, and how much of it crafted blocks get.
        const float Round = 1f / 16f, Crisp = 0.6f, Dip = 1f / 8f;
        /// <summary>Deeper than the ground lies between the parts of any block.</summary>
        const float Skirt = 0.16f;
        // By the number of filled cells out of eight around a point: how far it moves towards them, in units of Round.
        static readonly float[] Pull = { 0f, 1.05f, 0.68f, 0.34f, 0f, -0.26f, -0.52f, -0.85f, 0f };

        static bool Natural(Block block) => Blocks.IsNature(block) || block == Block.Tilled || block == Block.CopperOre || block == Block.GoldOre || block <= Block.Bedrock && block != Block.Heart || block == Block.Leaves || block == Block.Growth || (block >= Block.Sand && block < Block.Bricks && block != Block.Cactus && block != Block.Lightfruit);

        /// <summary>
        /// The cells around the one that is being drawn. Where a point of the surface goes depends only on the place and on
        /// the cells that touch it, never on the block that asks, so neighbours always meet without a gap.
        /// </summary>
        sealed class Around
        {
            readonly bool[] filled = new bool[27], natural = new bool[27], wet = new bool[27], leant = new bool[27];
            Cell at;

            static int Index(int x, int y, int z) => (x + 1) + 3 * (z + 1) + 9 * (y + 1);

            public void Look(World world, Cell c)
            {
                at = c;
                for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                for (int x = -1; x <= 1; x++)
                {
                    Block block = world.Get(new Cell(c.X + x, c.Y + y, c.Z + z));
                    int i = Index(x, y, z);
                    filled[i] = Blocks.IsOpaque(block);
                    natural[i] = !filled[i] || Natural(block);
                    // Blocks of parts are softened by their parts and never by the edge.
                    leant[i] = Shapes.Reaches(block) || filled[i] && models.Length > 0 && ModelAt(world, new Cell(c.X + x, c.Y + y, c.Z + z), block) >= 0;
                    wet[i] = y <= 0 && !filled[i] && world.Water(new Cell(c.X + x, c.Y + y, c.Z + z)) > 0;
                }
            }

            /// <summary>
            /// A point where cells meet: each part of the sign is -1 or 1 at that side of the cell, and 0 along an edge.
            /// Gives the move of the point, the direction out of the ground, and whether the ground is flat there.
            /// </summary>
            public bool Point(int sx, int sy, int sz, out Float3 move, out Float3 outward, out bool soft)
            {
                int count = 0;
                float x = 0f, y = 0f, z = 0f;
                bool hangs = false, swims = false, rests = false, held = false;
                soft = true;
                for (int i = 0; i < 8; i++)
                {
                    int ox = (i & 1) * 2 - 1, oy = (i & 2) - 1, oz = (i & 4) / 2 - 1;
                    // Out of the corner of this cell into the eight around it; along an edge both halves are the same.
                    int cell = Index(sx == 0 ? 0 : (sx + ox) / 2, sy == 0 ? 0 : (sy + oy) / 2, sz == 0 ? 0 : (sz + oz) / 2);
                    if (!natural[cell]) soft = false;
                    if (leant[cell]) held = true;
                    if (sy != 0 && oy < 0)
                    {
                        // The cell right above this one.
                        if (filled[cell]) rests = true;
                        else if (filled[cell + 9]) hangs = true;
                        if (wet[cell]) swims = true;
                    }
                    if (!filled[cell]) continue;
                    count++;
                    x += ox;
                    y += oy;
                    z += oz;
                }
                float length = (float)Math.Sqrt(x * x + y * y + z * z);
                move = outward = default;
                if (length < 0.1f) return false;
                outward = new Float3(-x / length, -y / length, -z / length);
                bool flat = count == 4 && length > 3.9f;
                if (hangs && swims && !flat)
                {
                    // Over water the lower edge is not round, or one could see under it: it dips in.
                    if (rests) return false;
                    float level = (float)Math.Sqrt(x * x + z * z);
                    if (level > 0.1f) outward = new Float3(-x / level, 0f, -z / level);
                    move = new Float3(0f, -Dip, 0f);
                    return false;
                }
                if (held)
                {
                    // A stair or a slab lies against this edge and leaves out the side one cannot see. Were the edge
                    // round, one could look past it into the shape and out into the sky.
                    outward = default;
                    return flat;
                }
                float far = -Pull[count] * Round * (soft ? 1f : Crisp);
                move = new Float3(Exact(outward.X * far), Exact(outward.Y * far), Exact(outward.Z * far));
                return flat;
            }
        }

        readonly struct Float3
        {
            public readonly float X, Y, Z;

            public Float3(float x, float y, float z)
            {
                X = x;
                Y = y;
                Z = z;
            }
        }

        [ThreadStatic] static Around around;
        [ThreadStatic] static float[] lights;

        /// <summary>The visible faces of a single block, for example to draw cracks on it.</summary>
        public static void BuildOne(World world, LightMap light, Cell c, MeshData mesh)
        {
            mesh.Clear();
            Block block = world.Get(c);
            if (block == Block.Glazing)
            {
                var panes = new List<Box>();
                Shapes.Panes(world, c, panes);
                AddBoxes(world, light, mesh, new Cell(0, 0, 0), c, panes, true);
                return;
            }
            if (Blocks.IsShape(block) && block != Block.Cube)
            {
                AddShape(world, light, mesh, new Cell(0, 0, 0), c, block, true);
                return;
            }
            around ??= new Around();
            around.Look(world, c);
            for (int side = 0; side < 6; side++)
            {
                Cell front = c + Cell.Neighbours[side];
                if (!Blocks.IsOpaque(world.Get(front))) AddFace(world, light, mesh, new Cell(0, 0, 0), front, side, 0);
            }
        }

        /// <summary>Works out the light at the corners of a face: sky, lamp and occlusion of each, in the order of <see cref="AddFace"/>.</summary>
        static void Corners(World world, LightMap light, Cell front, int side)
        {
            Cell r = Right[side], u = Up[side];
            lights ??= new float[12];
            for (int corner = 0; corner < 4; corner++)
            {
                int cr = corner == 1 || corner == 2 ? 1 : -1;
                int cu = corner >= 2 ? 1 : -1;
                Cell a = front + new Cell(cr * r.X, cr * r.Y, cr * r.Z);
                Cell b = front + new Cell(cu * u.X, cu * u.Y, cu * u.Z);
                Cell d = a + new Cell(cu * u.X, cu * u.Y, cu * u.Z);
                bool sa = Closed(world, a), sb = Closed(world, b), sd = Closed(world, d);
                bool useD = !sd && !(sa && sb);
                int open = 1 + (sa ? 0 : 1) + (sb ? 0 : 1) + (useD ? 1 : 0);
                float sky = light.Sky(front) + (sa ? 0 : light.Sky(a)) + (sb ? 0 : light.Sky(b)) + (useD ? light.Sky(d) : 0);
                float lamp = light.Lamp(front) + (sa ? 0 : light.Lamp(a)) + (sb ? 0 : light.Lamp(b)) + (useD ? light.Lamp(d) : 0);
                lights[corner * 3] = sky / (open * LightMap.Max);
                lights[corner * 3 + 1] = lamp / (open * LightMap.Max);
                lights[corner * 3 + 2] = sa && sb ? 0f : (3 - (sa ? 1 : 0) - (sb ? 1 : 0) - (sd ? 1 : 0)) / 3f;
            }
        }

        /// <param name="picture">Which quarter of a tile has the picture of this side, for blocks put together from parts, or -1.</param>
        static void AddFace(World world, LightMap light, MeshData mesh, Cell local, Cell front, int side, int tile, int picture = -1)
        {
            Cell n = Cell.Neighbours[side], r = Right[side], u = Up[side];
            Corners(world, light, front, side);
            if (picture >= 0) tile = SolidTiles + (picture >> 2);
            bool mirrored = r.X + r.Z < 0;
            if (picture >= 0) Skirts();
            bool flat0 = true, flat1 = true, flat2 = true, flat3 = true;
            for (int corner = 0; corner < 4; corner++)
            {
                int cr = corner == 1 || corner == 2 ? 1 : -1;
                int cu = corner >= 2 ? 1 : -1;
                int sx = n.X + cr * r.X + cu * u.X, sy = n.Y + cr * r.Y + cu * u.Y, sz = n.Z + cr * r.Z + cu * u.Z;
                bool flat = around.Point(sx, sy, sz, out Float3 move, out _, out _) || picture >= 0 && move.X == 0f && move.Y == 0f && move.Z == 0f;
                if (corner == 0) flat0 = flat;
                else if (corner == 1) flat1 = flat;
                else if (corner == 2) flat2 = flat;
                else flat3 = flat;
            }

            int c0 = Add(0f, 0f), c1 = Add(1f, 0f), c2 = Add(1f, 1f), c3 = Add(0f, 1f);
            if (flat0 && flat1 && flat2 && flat3)
            {
                // Split along the brighter diagonal, otherwise corner shadows look lopsided.
                if (lights[2] + lights[8] >= lights[5] + lights[11]) Four(c0, c1, c2, c3);
                else Four(c1, c2, c3, c0);
                return;
            }
            const float near = Round, far = 1f - Round;
            int i0 = Add(near, near), i1 = Add(far, near), i2 = Add(far, far), i3 = Add(near, far);
            Four(i0, i1, i2, i3);
            // An edge between two flat corners stays one straight line: the face beyond it may be a single piece.
            Rim(c0, c1, i0, i1, flat0 && flat1, near, 0f, far, 0f);
            Rim(c1, c2, i1, i2, flat1 && flat2, 1f, near, 1f, far);
            Rim(c2, c3, i2, i3, flat2 && flat3, far, 1f, near, 1f);
            Rim(c3, c0, i3, i0, flat3 && flat0, 0f, far, 0f, near);

            // Where the next chunk is nearer and its blocks are made of parts, one looks past their joints at the side of this block.
            void Skirts()
            {
                for (int edge = 0; edge < 4; edge++)
                {
                    int sign = (edge & 1) * 2 - 1;
                    Cell way = edge < 2 ? new Cell(sign * r.X, sign * r.Y, sign * r.Z) : new Cell(sign * u.X, sign * u.Y, sign * u.Z);
                    Cell next = local + way;
                    const int size = World.ChunkSize;
                    if (next.X >= 0 && next.Y >= 0 && next.Z >= 0 && next.X < size && next.Y < size && next.Z < size) continue;
                    if (!Blocks.IsOpaque(world.Get(front + way + new Cell(-n.X, -n.Y, -n.Z))) || Blocks.IsOpaque(world.Get(front + way))) continue;
                    float at = edge & 1;
                    int a = edge < 2 ? Hem(at, 0f, 0f) : Hem(0f, at, 0f), b = edge < 2 ? Hem(at, 1f, 0f) : Hem(1f, at, 0f);
                    int c = edge < 2 ? Hem(at, 1f, Skirt) : Hem(1f, at, Skirt), d = edge < 2 ? Hem(at, 0f, Skirt) : Hem(0f, at, Skirt);
                    if (edge == 0 || edge == 3) Four(a, b, c, d);
                    else Four(b, a, d, c);
                }
            }

            int Hem(float pr, float pu, float deep)
            {
                int k = Add(pr, pu);
                mesh.Positions[k * 3] -= n.X * deep;
                mesh.Positions[k * 3 + 1] -= n.Y * deep;
                mesh.Positions[k * 3 + 2] -= n.Z * deep;
                mesh.Shade[k * 3 + 2] *= 0.3f;
                return k;
            }

            void Rim(int from, int to, int inFrom, int inTo, bool straight, float ar, float au, float br, float bu)
            {
                if (straight)
                {
                    Four(from, to, inTo, inFrom);
                    return;
                }
                int a = Add(ar, au), b = Add(br, bu);
                Three(from, a, inFrom);
                Four(a, b, inTo, inFrom);
                Three(b, to, inTo);
            }

            void Four(int a, int b, int c, int d)
            {
                Three(a, b, c);
                Three(a, c, d);
            }

            void Three(int a, int b, int c)
            {
                mesh.Triangles.Add(a);
                mesh.Triangles.Add(c);
                mesh.Triangles.Add(b);
            }

            // A point of the face; right and up go from 0 to 1.
            int Add(float pr, float pu)
            {
                float w0 = (1f - pr) * (1f - pu), w1 = pr * (1f - pu), w2 = pr * pu, w3 = (1f - pr) * pu;
                float x = 0f;
                float y = 0f;
                float z = 0f;
                float nx = n.X, ny = n.Y, nz = n.Z;
                int er = pr == 0f ? -1 : pr == 1f ? 1 : 0, eu = pu == 0f ? -1 : pu == 1f ? 1 : 0;
                if (er != 0 || eu != 0)
                {
                    around.Point(n.X + er * r.X + eu * u.X, n.Y + er * r.Y + eu * u.Y, n.Z + er * r.Z + eu * u.Z, out Float3 move, out Float3 outward, out bool soft);
                    x += move.X;
                    y += move.Y;
                    z += move.Z;
                    // Crafted blocks keep more of their faces and so look carved, not blown up.
                    float turn = soft ? 1f : 0.55f;
                    nx += (outward.X - nx) * turn;
                    ny += (outward.Y - ny) * turn;
                    nz += (outward.Z - nz) * turn;
                    float length = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    // Where nothing says which way is out, the face itself does.
                    if (length < 0.2f || nx * n.X + ny * n.Y + nz * n.Z < 0.05f)
                    {
                        nx = n.X;
                        ny = n.Y;
                        nz = n.Z;
                        length = 1f;
                    }
                    nx /= length;
                    ny /= length;
                    nz /= length;
                }
                pr -= 0.5f;
                pu -= 0.5f;
                mesh.Positions.Add(local.X + 0.5f + 0.5f * n.X + pr * r.X + pu * u.X + x);
                mesh.Positions.Add(local.Y + 0.5f + 0.5f * n.Y + pr * r.Y + pu * u.Y + y);
                mesh.Positions.Add(local.Z + 0.5f + 0.5f * n.Z + pr * r.Z + pu * u.Z + z);
                mesh.Normals.Add(nx);
                mesh.Normals.Add(ny);
                mesh.Normals.Add(nz);
                if (picture >= 0)
                {
                    // A little less than its quarter, or the one beside it would show at the edges.
                    mesh.Uvs.Add((picture & 1) + 0.5f + (mirrored ? -pr : pr) * 0.994f);
                    mesh.Uvs.Add((picture >> 1 & 1) + 0.5f + pu * 0.994f);
                }
                else
                {
                    mesh.Uvs.Add(pr + 0.5f);
                    mesh.Uvs.Add(pu + 0.5f);
                }
                mesh.Tiles.Add(tile);
                mesh.Sides.Add(picture >= 0 ? side | MeshData.Shape | MeshData.Thin : side);
                for (int k = 0; k < 3; k++) mesh.Shade.Add(lights[k] * w0 + lights[3 + k] * w1 + lights[6 + k] * w2 + lights[9 + k] * w3);
                return mesh.VertexCount - 1;
            }
        }

        /// <summary>Whether a cell throws a shade into the corners beside it.</summary>
        static bool Closed(World world, Cell c)
        {
            Block block = world.Get(c);
            return Blocks.IsSolid(block) && block != Block.Glazing && (!Blocks.IsShape(block) || block == Block.Cube);
        }

        static float Exact(float value) => (float)Math.Floor(value * 2048f + 0.5f) / 2048f;
    }
}
