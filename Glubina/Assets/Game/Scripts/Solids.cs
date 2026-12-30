using System.Collections.Generic;
using System.IO;
using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>
    /// The parts that tools/assets/solid.py has put blocks together from: stones, boards, bricks. Here they get into the mesh of a chunk.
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
        }

        static SolidModel[] models;
        static Piece[][][] pieces;

        /// <summary>The first tile with grass on it, and the first after it.</summary>
        public static Vector4 Turf { get; private set; }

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
                pieces[i] = new Piece[model.Variants][];
                for (int v = 0; v < model.Variants; v++)
                {
                    var all = pieces[i][v] = new Piece[from.ReadUInt16()];
                    for (int p = 0; p < all.Length; p++)
                    {
                        int count = from.ReadByte();
                        byte[] sides = from.ReadBytes(6);
                        System.Array.Resize(ref sides, count);
                        var piece = all[p] = new Piece { Sides = sides, Corners = new Vector3[from.ReadUInt16()], Triangles = new ushort[from.ReadUInt16() * 3] };
                        for (int k = 0; k < piece.Corners.Length; k++) piece.Corners[k] = new Vector3(from.ReadSingle(), from.ReadSingle(), from.ReadSingle());
                        // Blender is right-handed, Unity is not.
                        for (int k = 0; k < piece.Triangles.Length; k += 3) (piece.Triangles[k], piece.Triangles[k + 2], piece.Triangles[k + 1]) = (from.ReadUInt16(), from.ReadUInt16(), from.ReadUInt16());
                    }
                }
            }
        }

        /// <summary>The most milliseconds that one chunk has taken, for tests.</summary>
        public static float Longest { get; private set; }

        static readonly Vector3[] Outward = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        /// <summary>Puts all blocks of the chunk that are made of parts into its mesh.</summary>
        public static void Set(MeshData data, List<Vector3> positions, List<Vector3> normals, List<Vector4> uvs, List<Vector4> shades, List<int> triangles)
        {
            if (data.Solids.Count == 0) return;
            _ = Models;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var starts = new int[6];
            var shade = new Vector4[4];
            List<float> around = data.Around;
            int next = 0;
            foreach (Solid solid in data.Solids)
            {
                var corner = new Vector3(solid.At.X, solid.At.Y, solid.At.Z);
                SolidModel model = models[solid.Model];
                int first = model.Picture + solid.Variant * 6;
                for (int side = 0; side < 6; side++)
                {
                    if ((solid.Sides >> side & 1) == 0) continue;
                    starts[side] = next;
                    next += Solid.PerSide;
                    Ground(side);
                }
                foreach (Piece piece in pieces[solid.Model][solid.Variant])
                {
                    int side = -1;
                    foreach (byte each in piece.Sides)
                        if ((solid.Sides >> each & 1) != 0)
                        {
                            side = each;
                            break;
                        }
                    if (side < 0) continue;
                    Light(side, 1f);
                    int start = positions.Count;
                    foreach (Vector3 at in piece.Corners) Add(side, at);
                    foreach (ushort k in piece.Triangles) triangles.Add(start + k);
                }

                // What lies under the joints, and the walls that close them at the edges of the block.
                void Ground(int side)
                {
                    int axis = side >> 1, from = starts[side] + 12;
                    bool high = (side & 1) == 0;
                    float inset = model.Inset[side], deep = high ? 1f - inset : inset;
                    int sideAlong = axis == 0 ? 4 : 0, sideUp = axis == 1 ? 4 : 2;
                    float left = around[from] == Solid.Open ? model.Inset[sideAlong + 1] : 0f, right = around[from + 1] == Solid.Open ? 1f - model.Inset[sideAlong] : 1f;
                    float low = around[from + 2] == Solid.Open ? model.Inset[sideUp + 1] : 0f, top = around[from + 3] == Solid.Open ? 1f - model.Inset[sideUp] : 1f;
                    Light(side, 0.75f);
                    int start = positions.Count;
                    Add(side, Point(axis, left, low, deep));
                    Add(side, Point(axis, right, low, deep));
                    Add(side, Point(axis, right, top, deep));
                    Add(side, Point(axis, left, top, deep));
                    // Along, up and outward make a left-handed corner or a right-handed one, by the axis and by the side.
                    bool turned = axis == 1 == high;
                    Four(start, !turned);
                    Light(side, 0.3f);
                    for (int edge = 0; edge < 4; edge++)
                    {
                        float begins = around[from + edge];
                        if (begins < 0f) continue;
                        float up = high ? 1f - begins : begins, at = edge & 1;
                        start = positions.Count;
                        bool level = edge < 2;
                        Add(side, level ? Point(axis, at, low, deep) : Point(axis, left, at, deep));
                        Add(side, level ? Point(axis, at, top, deep) : Point(axis, right, at, deep));
                        Add(side, level ? Point(axis, at, top, up) : Point(axis, right, at, up));
                        Add(side, level ? Point(axis, at, low, up) : Point(axis, left, at, up));
                        Four(start, turned ^ level ^ (edge & 1) == 0);
                    }
                }

                void Four(int start, bool turned)
                {
                    triangles.Add(start);
                    triangles.Add(start + (turned ? 2 : 1));
                    triangles.Add(start + (turned ? 1 : 2));
                    triangles.Add(start);
                    triangles.Add(start + (turned ? 3 : 2));
                    triangles.Add(start + (turned ? 2 : 3));
                }

                void Light(int side, float open)
                {
                    int from = starts[side];
                    for (int k = 0; k < 4; k++) shade[k] = new Vector4(around[from + k * 3], around[from + k * 3 + 1], around[from + k * 3 + 2] * open);
                }

                void Add(int side, Vector3 at)
                {
                    int axis = side >> 1, picture = first + side;
                    float along = Mathf.Clamp(axis == 0 ? at.z : at.x, 0.003f, 0.997f), up = Mathf.Clamp(axis == 1 ? at.z : at.y, 0.003f, 0.997f);
                    positions.Add(corner + at);
                    normals.Add(Outward[side]);
                    // Half a tile to a block, and nothing sinks in: the hollows are real.
                    uvs.Add(new Vector4(((picture & 1) + along) * 0.5f, ((picture >> 1 & 1) + up) * 0.5f, Mesher.SolidTiles + (picture >> 2) + axis * WorldView.TilesAtMost, 8.5f));
                    shades.Add((shade[0] * (1f - along) + shade[1] * along) * (1f - up) + (shade[3] * (1f - along) + shade[2] * along) * up);
                }
            }
            Longest = Mathf.Max(Longest, (float)watch.Elapsed.TotalMilliseconds);
        }

        static Vector3 Point(int axis, float along, float up, float deep) => axis == 0 ? new Vector3(deep, up, along) : axis == 1 ? new Vector3(along, deep, up) : new Vector3(along, up, deep);
    }
}
