using System;
using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>
    /// Pictures of shapes for the bag. There are hundreds of them, so each is drawn only when it is first wanted,
    /// from the mesh it has in the world, onto one big sheet.
    /// </summary>
    sealed class Things : IDisposable
    {
        const int Across = 24, Down = 20, Size = 112, AtOnce = 6;

        readonly Dictionary<Block, int> places = new Dictionary<Block, int>();
        readonly Queue<Block> wanted = new Queue<Block>();
        readonly Func<Block, Mesh, bool> shape;
        readonly Material solid, glass;
        readonly Mesh mesh;
        readonly CommandBuffer commands = new CommandBuffer { name = "Things" };
        readonly List<Vector3> corners = new List<Vector3>();
        readonly List<int> used = new List<int>();
        RenderTexture sheet;

        /// <summary>The pictures of the world that is shown now.</summary>
        public static Things Now { get; private set; }

        /// <param name="shape">Makes the mesh of a thing, and tells whether a part of it is glass.</param>
        public Things(Shader shader, Func<Block, Mesh, bool> shape)
        {
            this.shape = shape;
            solid = new Material(shader);
            glass = new Material(shader);
            glass.SetFloat("_Glass", 1f);
            mesh = new Mesh { name = "Thing" };
            Now = this;
        }

        public void Dispose()
        {
            if (Now == this) Now = null;
            commands.Release();
            if (sheet) UnityEngine.Object.Destroy(sheet);
            UnityEngine.Object.Destroy(solid);
            UnityEngine.Object.Destroy(glass);
            UnityEngine.Object.Destroy(mesh);
        }

        public Texture Sheet
        {
            get
            {
                if (!sheet) sheet = new RenderTexture(Across * Size, Down * Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Things", filterMode = FilterMode.Bilinear };
                // The graphics card may forget it, when the screen changes for one.
                if (sheet.IsCreated()) return sheet;
                sheet.Create();
                RenderTexture before = RenderTexture.active;
                RenderTexture.active = sheet;
                GL.Clear(false, true, Color.clear);
                RenderTexture.active = before;
                wanted.Clear();
                foreach (Block thing in places.Keys) wanted.Enqueue(thing);
                return sheet;
            }
        }

        public Rect Area(Block thing)
        {
            if (!places.TryGetValue(thing, out int place))
            {
                place = places.Count % (Across * Down);
                places[thing] = place;
                wanted.Enqueue(thing);
            }
            return new Rect((float)(place % Across) / Across, (float)(place / Across) / Down, 1f / Across, 1f / Down);
        }

        /// <summary>The blocks look different now.</summary>
        public void Dress(Texture colours, Texture reliefs)
        {
            foreach (Material each in new[] { solid, glass })
            {
                each.SetTexture("_Colours", colours);
                each.SetTexture("_Reliefs", reliefs);
                each.SetVector(WorldView.TurfId, Solids.Turf);
                each.SetVector(WorldView.LeavesId, Solids.Leaves);
            }
            wanted.Clear();
            foreach (Block thing in places.Keys) wanted.Enqueue(thing);
        }

        /// <summary>Draws a few of those that are waiting.</summary>
        public void Tick()
        {
            if (sheet && !sheet.IsCreated()) _ = Sheet;
            for (int i = 0; i < AtOnce && wanted.Count > 0; i++) Draw(wanted.Dequeue());
        }

        void Draw(Block thing)
        {
            bool panes = shape(thing, mesh);
            // Only what is drawn counts; things seen from their front, a little from above.
            mesh.GetVertices(corners);
            var way = new Vector3(-0.72f, 0.62f, -0.5f).normalized;
            Matrix4x4 look = Matrix4x4.TRS(Vector3.zero, Quaternion.LookRotation(-way), new Vector3(1f, 1f, -1f)).inverse;
            Vector2 least = Vector2.one * 100f, most = -least;
            for (int part = 0; part < mesh.subMeshCount; part++)
            {
                mesh.GetTriangles(used, part);
                foreach (int corner in used)
                {
                    Vector3 at = look.MultiplyPoint3x4(corners[corner]);
                    least = Vector2.Min(least, at);
                    most = Vector2.Max(most, at);
                }
            }
            if (most.x < least.x) return;
            Vector2 middle = (least + most) / 2f;
            // Small things stay smaller than a block.
            float half = Mathf.Max(most.x - least.x, most.y - least.y, 1.05f) * 0.52f;
            Matrix4x4 lens = Matrix4x4.Ortho(middle.x - half, middle.x + half, middle.y - half, middle.y + half, -10f, 10f);

            RenderTexture fine = RenderTexture.GetTemporary(new RenderTextureDescriptor(Size * 2, Size * 2, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4, sRGB = true });
            RenderTexture small = RenderTexture.GetTemporary(new RenderTextureDescriptor(Size, Size, RenderTextureFormat.ARGB32, 0) { sRGB = true });
            fine.filterMode = FilterMode.Bilinear;
            Rect area = Area(thing);
            commands.Clear();
            commands.SetRenderTarget(fine);
            commands.ClearRenderTarget(true, true, panes ? new Color(0.62f, 0.78f, 0.86f, 0f) : Color.clear);
            commands.SetViewProjectionMatrices(look, lens);
            commands.DrawMesh(mesh, Matrix4x4.identity, solid, 0);
            if (panes) commands.DrawMesh(mesh, Matrix4x4.identity, glass, 1);
            commands.Blit(fine, small);
            commands.CopyTexture(small, 0, 0, 0, 0, Size, Size, Sheet, 0, 0, Mathf.RoundToInt(area.x * Across) * Size, Mathf.RoundToInt(area.y * Down) * Size);
            Graphics.ExecuteCommandBuffer(commands);
            RenderTexture.ReleaseTemporary(fine);
            RenderTexture.ReleaseTemporary(small);
        }
    }
}
