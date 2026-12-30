using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>Shows a house where the player would like to have it, before it is there.</summary>
    public sealed class PlanView : MonoBehaviour
    {
        static readonly int TintId = Shader.PropertyToID("_Tint"), MaskId = Shader.PropertyToID("_Mask"), DepthId = Shader.PropertyToID("_Depth");
        static readonly Color Good = new Color(0.32f, 0.75f, 1f, 0.3f), Bad = new Color(1f, 0.24f, 0.16f, 0.34f);

        static readonly (Vector3Int out_, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float shade)[] Sides =
        {
            (new Vector3Int(0, 1, 0), new Vector3(0, 1, 0), new Vector3(0, 1, 1), new Vector3(1, 1, 1), new Vector3(1, 1, 0), 1f),
            (new Vector3Int(1, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(1, 1, 1), new Vector3(1, 0, 1), 0.8f),
            (new Vector3Int(-1, 0, 0), new Vector3(0, 0, 1), new Vector3(0, 1, 1), new Vector3(0, 1, 0), new Vector3(0, 0, 0), 0.8f),
            (new Vector3Int(0, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(0, 1, 1), new Vector3(0, 0, 1), 0.65f),
            (new Vector3Int(0, 0, -1), new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 0, 0), 0.65f)
        };

        Material depth, colour;
        Mesh mesh;
        MeshRenderer drawn;
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Color> colours = new List<Color>();
        readonly List<Vector2> places = new List<Vector2>();
        readonly List<int> corners = new List<int>();

        void Awake()
        {
            var shader = Art.Load<Shader>("Shaders/Ghost");
            depth = new Material(shader) { renderQueue = 3110 };
            depth.SetFloat(MaskId, 0f);
            depth.SetFloat(DepthId, 1f);
            colour = new Material(shader) { renderQueue = 3111 };
            mesh = new Mesh { name = "Plan", indexFormat = IndexFormat.UInt32 };
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            drawn = gameObject.AddComponent<MeshRenderer>();
            drawn.sharedMaterials = new[] { depth, colour };
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.receiveShadows = false;
            gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            Destroy(depth);
            Destroy(colour);
            Destroy(mesh);
        }

        /// <summary>Takes the blocks of a house, seen from the middle of its plot. An arrow on the ground shows where the door is.</summary>
        public void Shape(List<Cell> cells, int turn)
        {
            points.Clear();
            colours.Clear();
            places.Clear();
            corners.Clear();
            var all = new HashSet<Cell>(cells);
            foreach (Cell c in cells)
                foreach (var (side, a, b, d, e, shade) in Sides)
                {
                    if (all.Contains(c + new Cell(side.x, side.y, side.z))) continue;
                    var at = new Vector3(c.X, c.Y, c.Z);
                    Face(at + a, at + b, at + d, at + e, shade, 1f);
                }
            // The plot itself, and beyond it the arrow.
            const float low = 0.07f, half = TownSite.Half;
            for (int z = -TownSite.Half; z <= TownSite.Half; z++)
                for (int x = -TownSite.Half; x <= TownSite.Half; x++)
                {
                    if (all.Contains(new Cell(x, 0, z))) continue;
                    Face(new Vector3(x, low, z), new Vector3(x, low, z + 1), new Vector3(x + 1, low, z + 1), new Vector3(x + 1, low, z), 1f, 0.7f);
                }
            var (fx, fz) = TownSite.Front(turn);
            Vector3 front = new Vector3(fx, 0f, fz), across = new Vector3(fz, 0f, -fx), middle = new Vector3(0.5f, low + 0.05f, 0.5f);
            for (int i = 0; i < 4; i++)
            {
                float near = half + 1f + i * 0.8f, wide = 2.4f - i * 0.6f;
                Face(middle + front * near - across * wide, middle + front * (near + 0.8f) - across * (wide - 0.6f), middle + front * (near + 0.8f) + across * (wide - 0.6f), middle + front * near + across * wide, 1.2f, 2.4f);
            }
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colours);
            mesh.SetUVs(0, places);
            mesh.SetTriangles(corners, 0);
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float shade, float strong)
        {
            int first = points.Count;
            points.Add(a);
            points.Add(b);
            points.Add(c);
            points.Add(d);
            for (int i = 0; i < 4; i++) colours.Add(new Color(shade, shade, shade, strong));
            places.Add(new Vector2(0f, 0f));
            places.Add(new Vector2(0f, 1f));
            places.Add(new Vector2(1f, 1f));
            places.Add(new Vector2(1f, 0f));
            foreach (int i in new[] { 0, 1, 2, 0, 2, 3 }) corners.Add(first + i);
        }

        public void Put(Cell plot, bool fits)
        {
            gameObject.SetActive(true);
            transform.position = new Vector3(plot.X, plot.Y, plot.Z);
            Color tint = fits ? Good : Bad;
            tint.a *= 0.88f + 0.12f * Mathf.Sin(Time.time * 4f);
            colour.SetColor(TintId, tint);
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
