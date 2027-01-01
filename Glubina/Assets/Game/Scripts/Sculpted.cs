using System.Collections.Generic;
using System.Globalization;
using Glubina.Core;
using UnityEngine;

namespace Glubina
{
    /// <summary>
    /// What tools/assets/sculpt.py knows of its blocks besides their pictures: which pictures hold four different blocks,
    /// and the gems that stand out of a face as real shapes.
    /// </summary>
    static class Sculpted
    {
        /// <summary>The tile with the picture of all its gems. On its own tile a block has only the hollows they stand in.</summary>
        public static int Whole(int tile)
        {
            switch (tile)
            {
                case (int)Block.Coal: return 20;
                case (int)Block.Iron: return 21;
                case (int)Block.Crystal: return 22;
                case (int)Block.Amethyst: return 23;
                case (int)Block.Frost: return 24;
                case (int)Block.CopperOre: return 25;
                case (int)Block.GoldOre: return 26;
                default: return tile;
            }
        }

        /// <summary>By tile and by one of its four blocks: corners, three to a triangle, along the face, up and out of it.</summary>
        static Dictionary<int, List<Vector3>[]> gems;

        /// <summary>Each block in such a picture is whole in itself, so any of them may stand anywhere.</summary>
        public static bool Cells(int tile)
        {
            switch (tile)
            {
                case (int)Block.Stone:
                case (int)Block.Coal:
                case (int)Block.Iron:
                case (int)Block.Slate:
                case (int)Block.Crystal:
                case (int)Block.Bedrock:
                case (int)Block.Sandstone:
                case (int)Block.Clay:
                case (int)Block.PaleClay:
                case (int)Block.Amethyst:
                case (int)Block.Frost:
                case (int)Block.CopperOre:
                case (int)Block.GoldOre:
                case 76:
                case 77:
                case 78: return true;
                default: return false;
            }
        }

        /// <summary>Which of the four blocks stands at this place of a chunk. Blocks.shader does the same.</summary>
        static int Pick(int x, int y, int axis)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)axis * 97531u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return (int)((h ^ (h >> 16)) & 3u);
            }
        }

        /// <summary>Reads the file, which only the first thread may do.</summary>
        public static void Prepare() => Gems();

        static Dictionary<int, List<Vector3>[]> Gems()
        {
            if (gems != null) return gems;
            gems = new Dictionary<int, List<Vector3>[]>();
            foreach (string line in Art.Load<TextAsset>("Textures/sculpt_gems").text.Split('\n'))
            {
                string[] words = line.Split(' ');
                if (words.Length < 11) continue;
                int tile = int.Parse(words[0], CultureInfo.InvariantCulture), cell = int.Parse(words[1], CultureInfo.InvariantCulture);
                if (!gems.TryGetValue(tile, out List<Vector3>[] four)) gems[tile] = four = new[] { new List<Vector3>(), new List<Vector3>(), new List<Vector3>(), new List<Vector3>() };
                for (int i = 2; i + 2 < words.Length; i += 3) four[cell].Add(new Vector3(Number(words[i]), Number(words[i + 1]), Number(words[i + 2])));
            }
            return gems;
        }

        static float Number(string word) => float.Parse(word, CultureInfo.InvariantCulture);

        /// <summary>
        /// Puts the gems on every face of the chunk that has some. The first four points of a face are its corners.
        /// </summary>
        public static void Set(MeshData data, List<Vector3> positions, List<Vector3> normals, List<Vector4> uvs, List<Vector4> shades, List<int> triangles)
        {
            Dictionary<int, List<Vector3>[]> all = Gems();
            for (int i = 0; i + 3 < data.VertexCount; i++)
            {
                if (data.Sides[i] >= MeshData.Shape || data.Uvs[i * 2] != 0f || data.Uvs[i * 2 + 1] != 0f || !all.TryGetValue(data.Tiles[i], out List<Vector3>[] four)) continue;
                int side = data.Sides[i], axis = side < 2 ? 0 : side < 4 ? 1 : 2, whole = Whole(data.Tiles[i]) + axis * 128;
                Vector3 middle = (positions[i] + positions[i + 1] + positions[i + 2] + positions[i + 3]) / 4f;
                Cell facing = Cell.Neighbours[side];
                var outward = new Vector3(facing.X, facing.Y, facing.Z);
                Vector3 right = axis == 0 ? Vector3.forward : Vector3.right, up = axis == 1 ? Vector3.forward : Vector3.up;
                int x = Mathf.FloorToInt(Vector3.Dot(middle, right)), y = Mathf.FloorToInt(Vector3.Dot(middle, up));
                int cell = Pick(x, y, axis);
                Vector3 corner = right * x + up * y + outward * Mathf.Round(Vector3.Dot(middle, outward));
                bool mirrored = Vector3.Dot(Vector3.Cross(right, up), outward) < 0f;
                Vector4 shade = (shades[i] + shades[i + 1] + shades[i + 2] + shades[i + 3]) / 4f;
                List<Vector3> shape = four[cell];
                for (int k = 0; k < shape.Count; k += 3)
                {
                    int first = positions.Count;
                    for (int n = 0; n < 3; n++)
                    {
                        Vector3 p = shape[k + n];
                        positions.Add(corner + right * p.x + up * p.y + outward * p.z);
                        uvs.Add(new Vector4(((cell & 1) + p.x) * 0.5f, ((cell >> 1) + p.y) * 0.5f, whole, 4.5f));
                        shades.Add(shade);
                    }
                    Vector3 normal = Vector3.Cross(positions[first + 1] - positions[first], positions[first + 2] - positions[first]).normalized;
                    if (mirrored) normal = -normal;
                    for (int n = 0; n < 3; n++) normals.Add(normal);
                    triangles.Add(first);
                    triangles.Add(first + (mirrored ? 2 : 1));
                    triangles.Add(first + (mirrored ? 1 : 2));
                }
            }
        }
    }
}
