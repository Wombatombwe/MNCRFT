using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>The bright arc that a blade leaves in the air for a moment.</summary>
    sealed class Gleam
    {
        const float Life = 0.13f;

        struct Cut
        {
            public Vector3 From, To;
            public float Age;
        }

        readonly List<Cut> cuts = new List<Cut>();
        readonly Mesh mesh = new Mesh { name = "Gleam" };
        readonly List<Vector3> corners = new List<Vector3>();
        readonly List<Color> colours = new List<Color>();
        readonly List<int> triangles = new List<int>();
        readonly Transform place;
        readonly Material look;

        /// <summary>It stays where it is in the space of the parent.</summary>
        public Gleam(Transform parent)
        {
            mesh.MarkDynamic();
            look = new Material(Art.Load<Shader>("Shaders/Gleam"));
            place = new GameObject("Gleam").transform;
            place.SetParent(parent, false);
            place.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var shown = place.gameObject.AddComponent<MeshRenderer>();
            shown.sharedMaterial = look;
            shown.shadowCastingMode = ShadowCastingMode.Off;
        }

        public void Destroy()
        {
            Object.Destroy(mesh);
            Object.Destroy(look);
            if (place) Object.Destroy(place.gameObject);
        }

        public static Color Of(Ore ore)
        {
            switch (ore)
            {
                case Ore.Copper: return new Color(1f, 0.72f, 0.5f);
                case Ore.Gold: return new Color(1f, 0.88f, 0.45f);
                case Ore.Crystal: return new Color(0.45f, 0.9f, 1f);
                case Ore.Basalt: return new Color(1f, 0.45f, 0.12f);
                case Ore.Iron: return new Color(0.88f, 0.94f, 1f);
                default: return new Color(0.9f, 0.88f, 0.82f);
            }
        }

        public void Tick(bool cuts, (Vector3 from, Vector3 to) edge, Color colour, float seconds)
        {
            for (int i = this.cuts.Count - 1; i >= 0; i--)
            {
                Cut old = this.cuts[i];
                old.Age += seconds;
                if (old.Age > Life) this.cuts.RemoveAt(i);
                else this.cuts[i] = old;
            }
            if (cuts) this.cuts.Add(new Cut { From = place.InverseTransformPoint(edge.from), To = place.InverseTransformPoint(edge.to) });
            mesh.Clear();
            if (this.cuts.Count < 2) return;
            corners.Clear();
            colours.Clear();
            triangles.Clear();
            for (int i = 0; i < this.cuts.Count; i++)
            {
                Cut cut = this.cuts[i];
                float bright = (1f - cut.Age / Life) * 0.5f;
                corners.Add(cut.From);
                corners.Add(cut.To);
                colours.Add(new Color(colour.r, colour.g, colour.b, 0f));
                colours.Add(new Color(colour.r, colour.g, colour.b, bright));
                if (i == 0) continue;
                int at = 2 * i;
                foreach (int k in new[] { at - 2, at - 1, at + 1, at - 2, at + 1, at }) triangles.Add(k);
            }
            mesh.SetVertices(corners);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
        }
    }
}
