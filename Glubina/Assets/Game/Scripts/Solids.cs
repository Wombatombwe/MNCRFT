using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>
    /// The parts that tools/assets/solid.py has put blocks together from: stones, boards, bricks. Here they get into the meshes of the game.
    /// Blocks in the cube style come from tools/BlenderScripts/cube_blocks_to_game.py. Their pieces are flat and know which way they face.
    /// </summary>
    static class Solids
    {
        /// <summary>Triangles that are seen from the same sides.</summary>
        sealed class Piece
        {
            /// <summary>The sides, the one that sees it best first.</summary>
            public byte[] Sides;
            public Vector3[] Corners;
            public ushort[] Triangles;
            /// <summary>Where each corner lies on the side, and in the picture, for each of the sides.</summary>
            public Vector2[][] Places;
            public Halves[][] Pictures;
            /// <summary>How freely each corner moves in the wind, packed as the last number of a normal. Only leaves have it.</summary>
            public uint[] Stirs;
            /// <summary>The sides of the block each corner is pulled to when another block lies there, one bit for each: so parts that go on in it meet without a slit.</summary>
            public byte[] Pulled;
            /// <summary>The side all its triangles face, or -1 for a piece that is lit as the side it is seen from.</summary>
            public int Facing;
            /// <summary>Whether it is darker where it is the wall of a hollow.</summary>
            public bool Shaded;
        }

        const float CellsPerBlock = 16f;
        /// <summary>The mark of a corner whose block has dark hollows, as cube_blocks_to_game.py writes it, and how much light reaches their walls.</summary>
        const byte Shaded = 64;
        const float WallsOfHollows = 0.5f;

        static SolidModel[] models;
        static Piece[][][] pieces;

        /// <summary>The first tile with grass on it, and the first after it.</summary>
        public static Vector4 Turf { get; private set; }
        /// <summary>The first tile with leaves, the first after them, and the first after those that are as green as the land.</summary>
        public static Vector4 Leaves { get; private set; }

        /// <summary>The tiles with blocks in the cube style: the first of each row of them, and the first after it. As many as Blocks.shader takes.</summary>
        public static Vector4[] Cubes()
        {
            var ranges = new List<Vector4>();
            for (int i = 0; i < Models.Length; i++)
                if (pieces[i][0].Length > 0 && pieces[i][0][0].Facing >= 0)
                    ranges.Add(new Vector4(Mesher.SolidTiles + (models[i].Picture >> 2), Mesher.SolidTiles + (models[i].Picture + models[i].Variants * 6 + 3 >> 2)));
            ranges.Sort((a, b) => a.x.CompareTo(b.x));
            var found = new Vector4[8];
            int last = -1;
            foreach (Vector4 range in ranges)
            {
                // Blocks whose pictures follow one another take one place together.
                if (last >= 0 && range.x <= found[last].y) found[last].y = Mathf.Max(found[last].y, range.y);
                else if (++last < found.Length) found[last] = range;
                else throw new InvalidOperationException("Blocks.shader takes no more blocks in the cube style");
            }
            return found;
        }

        public static SolidModel[] Models
        {
            get
            {
                if (models == null) Read();
                return models;
            }
        }

        static void Read()
        {
            var asset = Art.Load<TextAsset>("Textures/solid_parts");
            using var from = new BinaryReader(new MemoryStream(asset.bytes));
            models = new SolidModel[from.ReadInt32()];
            pieces = new Piece[models.Length][][];
            for (int i = 0; i < models.Length; i++)
            {
                var model = models[i] = new SolidModel { Block = (Block)from.ReadUInt16(), Stuff = (Stuff)from.ReadByte(), Variants = from.ReadByte(), Picture = from.ReadInt32(), Inset = new float[6] };
                for (int k = 0; k < 6; k++) model.Inset[k] = from.ReadSingle();
                if (model.Stuff != Stuff.None) model.Block = Block.Cube;
                if (model.Block == Block.Grass) Turf = new Vector4(Mesher.SolidTiles + (model.Picture >> 2), Mesher.SolidTiles + (model.Picture + model.Variants * 6 + 3 >> 2));
                bool leaves = Blocks.IsLeaves(model.Block) || model.Stuff == Stuff.Hedge;
                if (leaves)
                {
                    int first = Mesher.SolidTiles + (model.Picture >> 2), after = Mesher.SolidTiles + (model.Picture + model.Variants * 6 + 3 >> 2);
                    bool green = model.Block == Block.Leaves || model.Stuff == Stuff.Hedge;
                    Leaves = new Vector4(Leaves.x > 0f ? Mathf.Min(Leaves.x, first) : first, Mathf.Max(Leaves.y, after), green ? Mathf.Max(Leaves.z, after) : Leaves.z);
                }
                pieces[i] = new Piece[model.Variants][];
                for (int v = 0; v < model.Variants; v++)
                {
                    var all = pieces[i][v] = new Piece[from.ReadUInt16()];
                    for (int p = 0; p < all.Length; p++)
                    {
                        // In the upper half: one more than the side it faces.
                        int head = from.ReadByte(), count = head & 15, facing = (head >> 4) - 1;
                        byte[] sides = from.ReadBytes(6);
                        Array.Resize(ref sides, count);
                        var piece = all[p] = new Piece { Sides = sides, Facing = facing, Corners = new Vector3[from.ReadUInt16()], Triangles = new ushort[from.ReadUInt16() * 3] };
                        piece.Pulled = new byte[piece.Corners.Length];
                        for (int k = 0; k < piece.Corners.Length; k++)
                        {
                            piece.Corners[k] = new Vector3(from.ReadSingle(), from.ReadSingle(), from.ReadSingle());
                            piece.Pulled[k] = from.ReadByte();
                            // Not a side to be pulled to, but a mark for the whole piece.
                            if ((piece.Pulled[k] & Shaded) == 0) continue;
                            piece.Shaded = true;
                            piece.Pulled[k] = 0;
                        }
                        // Blender is right-handed, Unity is not.
                        for (int k = 0; k < piece.Triangles.Length; k += 3) (piece.Triangles[k], piece.Triangles[k + 2], piece.Triangles[k + 1]) = (from.ReadUInt16(), from.ReadUInt16(), from.ReadUInt16());
                        if (leaves) piece.Stirs = Array.ConvertAll(piece.Corners, at => Stir(sides[0], at));
                        // The wall of a hollow has the colour of the cell it belongs to, so its picture is taken a little further in: a quarter of a cell is the middle of a texel, whether a cell has one or two of them.
                        Vector3 inward = facing < 0 ? Vector3.zero : Outward[facing] * (-0.25f / CellsPerBlock);
                        piece.Places = new Vector2[count][];
                        piece.Pictures = new Halves[count][];
                        for (int k = 0; k < count; k++)
                        {
                            piece.Places[k] = Array.ConvertAll(piece.Corners, at => PlaceOn(sides[k], at + inward));
                            piece.Pictures[k] = Array.ConvertAll(piece.Places[k], at => Picture(model.Picture + v * 6 + sides[k], sides[k], at));
                        }
                    }
                }
            }
        }

        /// <summary>Four numbers of sixteen bits.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct Halves
        {
            public ushort X, Y, Z, W;
        }

        /// <summary>A corner as the graphics card gets it. Half as big as those of other blocks, for there are many.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct Corner
        {
            public Vector3 At;
            public uint Normal;
            public Halves Picture;
            public Color32 Shade;
        }

        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4)
        };
        static readonly Vector3[] Outward = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        // The same, a signed byte for each axis.
        static readonly uint[] Packed = { 0x00007F, 0x000081, 0x007F00, 0x008100, 0x7F0000, 0x810000 };

        /// <summary>A leaf is held where it grows, below the side, and moves the more the further it sticks out.</summary>
        static uint Stir(int side, Vector3 at)
        {
            float outward = (side & 1) == 0 ? at[side >> 1] - 1f : -at[side >> 1];
            return (uint)(byte)(sbyte)(-127f * Mathf.Clamp01((outward + 0.06f) / 0.1f)) << 24;
        }

        /// <summary>Along the picture and up it.</summary>
        static Vector2 PlaceOn(int side, Vector3 at) => new Vector2(Mathf.Clamp(side < 2 ? at.z : at.x, 0.003f, 0.997f), Mathf.Clamp(side >> 1 == 1 ? at.z : at.y, 0.003f, 0.997f));

        // Half a tile to a block, and nothing sinks in: the hollows are real. The quarter more tells the shader so, for the pictures from afar have to be darkened there.
        static Halves Picture(int picture, int side, Vector2 place) => new Halves
        {
            X = Mathf.FloatToHalf(((picture & 1) + place.x) * 0.5f), Y = Mathf.FloatToHalf(((picture >> 1 & 1) + place.y) * 0.5f),
            Z = Mathf.FloatToHalf(Mesher.SolidTiles + (picture >> 2) + (side >> 1) * WorldView.TilesAtMost), W = Mathf.FloatToHalf(8.75f)
        };

        /// <summary>All blocks of a chunk that are made of parts. Any thread may put one together, but only the first one may show it.</summary>
        public sealed class Parts
        {
            Corner[] corners = new Corner[1024];
            int[] triangles = new int[2048];
            int count, last;
            readonly int[] starts = new int[6];
            readonly Vector3[] shade = new Vector3[4];

            public int Count => count;

            public void Make(MeshData data)
            {
                count = last = 0;
                if (data.Solids.Count == 0) return;
                List<float> around = data.Around;
                int next = 0;
                foreach (Solid solid in data.Solids)
                {
                    var origin = new Vector3(solid.At.X, solid.At.Y, solid.At.Z);
                    int first = models[solid.Model].Picture + solid.Variant * 6;
                    for (int side = 0; side < 6; side++)
                    {
                        if ((solid.Sides >> side & 1) == 0) continue;
                        starts[side] = next;
                        next += Solid.PerSide;
                        Ground(around, models[solid.Model].Inset, origin, first, side);
                    }
                    foreach (Piece piece in pieces[solid.Model][solid.Variant])
                    {
                        int seen = 0;
                        while (seen < piece.Sides.Length && (solid.Sides >> piece.Sides[seen] & 1) == 0) seen++;
                        if (seen == piece.Sides.Length) continue;
                        int side = piece.Sides[seen], many = piece.Corners.Length;
                        uint normal = Packed[piece.Facing < 0 ? side : piece.Facing];
                        Light(around, side, piece.Shaded && piece.Facing != side ? WallsOfHollows : 1f);
                        Room(many, piece.Triangles.Length);
                        Vector2[] places = piece.Places[seen];
                        Halves[] pictures = piece.Pictures[seen];
                        for (int k = 0; k < many; k++)
                        {
                            ref Corner corner = ref corners[count + k];
                            Vector3 at = piece.Corners[k];
                            Vector2 place = places[k];
                            corner.Picture = pictures[k];
                            int pulled = piece.Pulled[k] & ~solid.Sides;
                            if (pulled != 0)
                            {
                                for (int axis = 0; axis < 3; axis++)
                                    if ((pulled >> axis * 2 & 1) != 0) at[axis] = 1f;
                                    else if ((pulled >> axis * 2 + 1 & 1) != 0) at[axis] = 0f;
                                place = PlaceOn(side, at);
                                corner.Picture = Picture(first + side, side, place);
                            }
                            corner.At.x = origin.x + at.x;
                            corner.At.y = origin.y + at.y;
                            corner.At.z = origin.z + at.z;
                            corner.Normal = piece.Stirs == null ? normal : normal | piece.Stirs[k];
                            corner.Shade = Blend(place);
                        }
                        foreach (ushort k in piece.Triangles) triangles[last++] = count + k;
                        count += many;
                    }
                }
            }

            /// <summary>Puts them into a mesh of their own.</summary>
            public void Fill(Mesh mesh)
            {
                const MeshUpdateFlags quick = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
                mesh.Clear();
                mesh.SetVertexBufferParams(count, Layout);
                mesh.SetVertexBufferData(corners, 0, 0, count, 0, quick);
                mesh.SetIndexBufferParams(last, IndexFormat.UInt32);
                mesh.SetIndexBufferData(triangles, 0, 0, last, quick);
                mesh.subMeshCount = 1;
                mesh.SetSubMesh(0, new SubMeshDescriptor(0, last), quick);
                const float size = World.ChunkSize;
                mesh.bounds = new Bounds(Vector3.one * size / 2f, Vector3.one * (size + 0.4f));
            }

            /// <summary>Puts them into the mesh of a single thing, with whatever else it is made of.</summary>
            public void AddTo(List<Vector3> positions, List<Vector3> normals, List<Vector4> uvs, List<Vector4> shades, List<int> to)
            {
                int start = positions.Count;
                for (int i = 0; i < count; i++)
                {
                    Corner c = corners[i];
                    positions.Add(c.At);
                    normals.Add(Outward[Array.IndexOf(Packed, c.Normal & 0xFFFFFF)]);
                    uvs.Add(new Vector4(Mathf.HalfToFloat(c.Picture.X), Mathf.HalfToFloat(c.Picture.Y), Mathf.HalfToFloat(c.Picture.Z), Mathf.HalfToFloat(c.Picture.W)));
                    shades.Add((Color)c.Shade);
                }
                for (int i = 0; i < last; i++) to.Add(start + triangles[i]);
            }

            void Room(int more, int moreTriangles)
            {
                if (count + more > corners.Length) Array.Resize(ref corners, Math.Max(count + more, corners.Length * 2));
                if (last + moreTriangles > triangles.Length) Array.Resize(ref triangles, Math.Max(last + moreTriangles, triangles.Length * 2));
            }

            /// <summary>What lies under the joints, and the walls that close them at the edges of the block.</summary>
            void Ground(List<float> around, float[] insets, Vector3 origin, int first, int side)
            {
                int axis = side >> 1, from = starts[side] + 12;
                bool high = (side & 1) == 0;
                float inset = insets[side], deep = high ? 1f - inset : inset;
                int sideAlong = axis == 0 ? 4 : 0, sideUp = axis == 1 ? 4 : 2;
                float left = Ends(0) ? insets[sideAlong + 1] : 0f, right = Ends(1) ? 1f - insets[sideAlong] : 1f;
                float low = Ends(2) ? insets[sideUp + 1] : 0f, top = Ends(3) ? 1f - insets[sideUp] : 1f;
                // Whether along, up and outward make a corner of the right hand, which changes with the axis and with the side.
                bool straight = axis == 2 == high;
                Light(around, side, 0.75f);
                Four(origin, first, side, Point(axis, left, low, deep), Point(axis, right, low, deep), Point(axis, right, top, deep), Point(axis, left, top, deep), !straight);
                Light(around, side, 0.3f);
                for (int edge = 0; edge < 4; edge++)
                {
                    float begins = around[from + edge];
                    if (begins < 0f && begins != Solid.Touch) continue;
                    float up = high ? 1f - begins : begins, at = edge & 1;
                    bool level = edge < 2;
                    if (begins == Solid.Touch)
                    {
                        // From the ground out to the edge itself, where the other block comes to meet it.
                        float ground = edge == 0 ? left : edge == 1 ? right : edge == 2 ? low : top, brink = high ? 1f : 0f;
                        Four(origin, first, side, level ? Point(axis, ground, 0f, deep) : Point(axis, 0f, ground, deep), level ? Point(axis, ground, 1f, deep) : Point(axis, 1f, ground, deep),
                            level ? Point(axis, at, 1f, brink) : Point(axis, 1f, at, brink), level ? Point(axis, at, 0f, brink) : Point(axis, 0f, at, brink), straight != (level == ((edge & 1) == 0)));
                        continue;
                    }
                    // From one end of the edge to the other, or there would be a hole at the foot of each corner.
                    Four(origin, first, side, level ? Point(axis, at, 0f, deep) : Point(axis, 0f, at, deep), level ? Point(axis, at, 1f, deep) : Point(axis, 1f, at, deep),
                        level ? Point(axis, at, 1f, up) : Point(axis, 1f, at, up), level ? Point(axis, at, 0f, up) : Point(axis, 0f, at, up), straight != (level == ((edge & 1) == 0)));
                }

                bool Ends(int edge) => around[from + edge] == Solid.Open || around[from + edge] == Solid.Touch;
            }

            void Four(Vector3 origin, int first, int side, Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool turned)
            {
                Room(4, 6);
                int start = count;
                One(a);
                One(b);
                One(c);
                One(d);
                Three(0, 1, 2);
                Three(0, 2, 3);

                void One(Vector3 at)
                {
                    Vector2 place = PlaceOn(side, at);
                    corners[count++] = new Corner { At = origin + at, Normal = Packed[side], Picture = Picture(first + side, side, place), Shade = Blend(place) };
                }

                void Three(int x, int y, int z)
                {
                    triangles[last++] = start + x;
                    triangles[last++] = start + (turned ? z : y);
                    triangles[last++] = start + (turned ? y : z);
                }
            }

            void Light(List<float> around, int side, float open)
            {
                int from = starts[side];
                for (int k = 0; k < 4; k++) shade[k] = new Vector3(around[from + k * 3], around[from + k * 3 + 1], around[from + k * 3 + 2] * open) * 255f;
            }

            Color32 Blend(Vector2 at)
            {
                float a = (1f - at.x) * (1f - at.y), b = at.x * (1f - at.y), c = at.x * at.y, d = (1f - at.x) * at.y;
                return new Color32((byte)(shade[0].x * a + shade[1].x * b + shade[2].x * c + shade[3].x * d + 0.5f), (byte)(shade[0].y * a + shade[1].y * b + shade[2].y * c + shade[3].y * d + 0.5f),
                    (byte)(shade[0].z * a + shade[1].z * b + shade[2].z * c + shade[3].z * d + 0.5f), 0);
            }
        }

        static Vector3 Point(int axis, float along, float up, float deep) => axis == 0 ? new Vector3(deep, up, along) : axis == 1 ? new Vector3(along, deep, up) : new Vector3(along, up, deep);
    }
}
