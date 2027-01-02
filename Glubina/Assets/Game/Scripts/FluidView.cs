using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>Draws water and shows where gas is: the skin of the water by chunks, wisps, bubbles, burning gas and the sound of a stream.</summary>
    public sealed class FluidView : MonoBehaviour
    {
        const float ListEvery = 0.1f, WispReach = 14f, StreamHeard = 16f, FlowFades = 0.7f;
        const int WispBox = 9, FlamesAtMost = 220;
        /// <summary>Time in one frame for the skins of the water. A river that runs out keeps many of them busy for minutes.</summary>
        const float BuildMilliseconds = 1.5f;
        static readonly int TintId = Shader.PropertyToID("_Tint");

        Run run;
        Material look, soft, fire;
        ParticleSystem wisps, flames;
        AudioSource stream;
        readonly Dictionary<Cell, MeshFilter> sheets = new Dictionary<Cell, MeshFilter>();
        readonly HashSet<Cell> dirty = new HashSet<Cell>();
        /// <summary>What waits to be drawn anew, the nearest last.</summary>
        readonly List<Cell> due = new List<Cell>();
        readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        readonly WaterMesh shape = new WaterMesh();
        readonly List<Vector3> positions = new List<Vector3>(), normals = new List<Vector3>();
        readonly List<Vector4> shades = new List<Vector4>();
        readonly List<(Cell cell, int gas)> near = new List<(Cell, int)>();
        Vector3 eye, flowAt;
        float flow, nextLook, nextList, wispsOwed, bubblesOwed;

        /// <summary>For tests.</summary>
        internal int Sheets => sheets.Count;
        internal int Wisps => wisps.particleCount;
        internal int Waiting => dirty.Count;
        internal Mesh Sheet(Cell chunk) => sheets.TryGetValue(chunk, out MeshFilter sheet) ? sheet.sharedMesh : null;

        public void Show(Run newRun)
        {
            run = newRun;
            look = new Material(Art.Load<Shader>("Shaders/Water")) { renderQueue = 3050 };
            var plain = Art.Load<Shader>("Shaders/Sky");
            soft = new Material(plain) { renderQueue = 3100 };
            fire = new Material(plain) { renderQueue = 3110 };
            fire.SetColor(TintId, new Color(3.2f, 3.2f, 3.2f, 1f));
            wisps = Particles("Wisps", soft, 500, new Keyframe(0f, 0.2f), new Keyframe(0.4f, 1f), new Keyframe(1f, 0f));
            flames = Particles("Flames", fire, 900, new Keyframe(0f, 0.6f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f));
            var holder = new GameObject("Stream");
            holder.transform.SetParent(transform, false);
            stream = holder.AddComponent<AudioSource>();
            stream.clip = Art.Load<AudioClip>("Sounds/water_loop");
            stream.loop = true;
            stream.spatialBlend = 1f;
            stream.rolloffMode = AudioRolloffMode.Linear;
            stream.maxDistance = 24f;
            stream.volume = 0f;
            run.World.Flowed += OnFlowed;
        }

        void OnDestroy()
        {
            if (run != null) run.World.Flowed -= OnFlowed;
            foreach (MeshFilter sheet in sheets.Values) Destroy(sheet.sharedMesh);
            Destroy(look);
            Destroy(soft);
            Destroy(fire);
        }

        void OnFlowed(Cell c)
        {
            // Shifted, not divided: west and north of the origin a division names the wrong chunk.
            for (int y = (c.Y - 1) >> 4; y <= (c.Y + 1) >> 4; y++)
            for (int z = (c.Z - 1) >> 4; z <= (c.Z + 1) >> 4; z++)
            for (int x = (c.X - 1) >> 4; x <= (c.X + 1) >> 4; x++) dirty.Add(new Cell(x, y, z));
            if (run.World.Water(c) == 0) return;
            Vector3 at = WorldView.Centre(c);
            float away = Vector3.Distance(at, eye);
            if (away > StreamHeard) return;
            flow += 0.02f * (1f - away / StreamHeard);
            flowAt = Vector3.Lerp(flowAt, at, (flowAt - eye).sqrMagnitude > StreamHeard * StreamHeard ? 1f : 0.06f);
        }

        /// <summary>The land of a chunk has been drawn anew, so its water may look different too.</summary>
        public void Touch(Cell chunk) => dirty.Add(chunk);

        public void Drop(Cell chunk)
        {
            dirty.Remove(chunk);
            if (!sheets.TryGetValue(chunk, out MeshFilter sheet)) return;
            Destroy(sheet.sharedMesh);
            Destroy(sheet.gameObject);
            sheets.Remove(chunk);
        }

        public void Draw(Vector3 from, IReadOnlyCollection<Cell> burning, HashSet<Cell> shown, float seconds)
        {
            eye = from;
            Renew(shown);
            flow = Mathf.Min(1.4f, flow * Mathf.Exp(-seconds / FlowFades));
            stream.transform.position = flowAt;
            stream.volume = Mathf.MoveTowards(stream.volume, Mathf.Clamp01(flow) * 0.8f * Settings.Now.effects / 100f, seconds * 1.2f);
            if (stream.volume > 0.01f && !stream.isPlaying) stream.Play();
            else if (stream.volume <= 0.01f && stream.isPlaying) stream.Stop();
            if (seconds <= 0f) return;
            Smoulder(seconds);
            Bubble(seconds);
            Burn(burning);
        }

        /// <summary>
        /// A few in each frame: all at once would hold up the picture. They go by lists, and a list is done before the next
        /// one begins, or water that moves all the time near by would never let what is further off have its turn.
        /// </summary>
        void Renew(HashSet<Cell> shown)
        {
            if (due.Count == 0)
            {
                if (dirty.Count == 0 || Time.unscaledTime < nextList) return;
                nextList = Time.unscaledTime + ListEvery;
                due.AddRange(dirty);
                due.Sort((a, b) => Away(b).CompareTo(Away(a)));
            }
            watch.Restart();
            do
            {
                Cell chunk = due[due.Count - 1];
                due.RemoveAt(due.Count - 1);
                // It may have been dropped in the meantime.
                if (dirty.Remove(chunk) && shown.Contains(chunk)) Build(chunk);
            }
            while (due.Count > 0 && watch.Elapsed.TotalMilliseconds < BuildMilliseconds);
        }

        float Away(Cell chunk) => (new Vector3(chunk.X + 0.5f, chunk.Y + 0.5f, chunk.Z + 0.5f) * World.ChunkSize - eye).sqrMagnitude;

        void Build(Cell chunk)
        {
            shape.Build(run.World, run.Light, chunk);
            if (shape.VertexCount == 0)
            {
                Drop(chunk);
                return;
            }
            if (!sheets.TryGetValue(chunk, out MeshFilter sheet))
            {
                var holder = new GameObject($"Water {chunk}");
                holder.transform.SetParent(transform, false);
                holder.transform.localPosition = new Vector3(chunk.X, chunk.Y, chunk.Z) * World.ChunkSize;
                sheet = holder.AddComponent<MeshFilter>();
                sheet.sharedMesh = new Mesh { name = holder.name, indexFormat = IndexFormat.UInt32 };
                sheet.sharedMesh.MarkDynamic();
                var drawn = holder.AddComponent<MeshRenderer>();
                drawn.sharedMaterial = look;
                drawn.shadowCastingMode = ShadowCastingMode.Off;
                sheets[chunk] = sheet;
            }
            positions.Clear();
            normals.Clear();
            shades.Clear();
            for (int i = 0; i < shape.VertexCount; i++)
            {
                positions.Add(new Vector3(shape.Positions[i * 3], shape.Positions[i * 3 + 1], shape.Positions[i * 3 + 2]));
                normals.Add(new Vector3(shape.Normals[i * 3], shape.Normals[i * 3 + 1], shape.Normals[i * 3 + 2]));
                shades.Add(new Vector4(shape.Shade[i * 4], shape.Shade[i * 4 + 1], shape.Shade[i * 4 + 2], shape.Shade[i * 4 + 3]));
            }
            Mesh mesh = sheet.sharedMesh;
            mesh.Clear();
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, shades);
            mesh.SetTriangles(shape.Triangles, 0);
        }

        // Gas itself is hard to see: only yellowish wisps drift where it is thick.
        void Smoulder(float seconds)
        {
            if (Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + 0.25f;
                near.Clear();
                var here = new Cell(Mathf.FloorToInt(eye.x), Mathf.FloorToInt(eye.y), Mathf.FloorToInt(eye.z));
                for (int y = -WispBox; y <= WispBox; y++)
                for (int z = -WispBox; z <= WispBox; z++)
                for (int x = -WispBox; x <= WispBox; x++)
                {
                    Cell c = here + new Cell(x, y, z);
                    int gas = run.World.Gas(c);
                    if (gas > 0) near.Add((c, gas));
                }
            }
            if (near.Count == 0) return;
            for (wispsOwed += seconds * Mathf.Min(90f, near.Count * 1.4f); wispsOwed >= 1f; wispsOwed--)
            {
                var (cell, gas) = near[Random.Range(0, near.Count)];
                if (Random.Range(0, World.Full) >= gas) continue;
                wisps.Emit(new ParticleSystem.EmitParams
                {
                    position = WorldView.Centre(cell) + new Vector3(Random.Range(-0.45f, 0.45f), Random.Range(-0.3f, 0.4f), Random.Range(-0.45f, 0.45f)),
                    velocity = new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0f, 0.12f), Random.Range(-0.15f, 0.15f)),
                    startSize = Random.Range(0.1f, 0.34f),
                    startLifetime = Random.Range(1.4f, 3f),
                    startColor = new Color(0.44f, 0.47f, 0.13f, Random.Range(0.035f, 0.09f))
                }, 1);
            }
        }

        void Bubble(float seconds)
        {
            var here = new Cell(Mathf.FloorToInt(eye.x), Mathf.FloorToInt(eye.y), Mathf.FloorToInt(eye.z));
            if (run.World.WaterOver(eye.x, eye.y, eye.z) <= 0f) return;
            for (bubblesOwed += seconds * 9f; bubblesOwed >= 1f; bubblesOwed--)
            {
                Vector3 at = eye + Random.onUnitSphere * Random.Range(0.7f, 4f);
                if (run.World.WaterOver(at.x, at.y, at.z) < 0.4f) continue;
                wisps.Emit(new ParticleSystem.EmitParams
                {
                    position = at, velocity = new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(0.3f, 0.8f), Random.Range(-0.1f, 0.1f)),
                    startSize = Random.Range(0.012f, 0.035f), startLifetime = Random.Range(0.6f, 1.4f), startColor = new Color(0.55f, 0.8f, 0.85f, 0.35f)
                }, 1);
            }
        }

        void Burn(IReadOnlyCollection<Cell> burning)
        {
            if (burning.Count == 0) return;
            float each = Mathf.Min(3f, FlamesAtMost / (float)burning.Count), owed = 0f;
            foreach (Cell cell in burning)
                for (owed += each; owed >= 1f; owed--)
                {
                    // Right before the eyes a flame would hide everything.
                    if ((WorldView.Centre(cell) - eye).sqrMagnitude < 5f) continue;
                    float heat = Random.value;
                    flames.Emit(new ParticleSystem.EmitParams
                    {
                        position = WorldView.Centre(cell) + new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.5f, 0.5f), Random.Range(-0.5f, 0.5f)),
                        velocity = Random.insideUnitSphere * 2.4f + Vector3.up * 0.8f,
                        startSize = Random.Range(0.25f, 0.8f),
                        startLifetime = Random.Range(0.25f, 0.75f),
                        startColor = Color.Lerp(new Color(0.85f, 0.22f, 0.04f, 0.75f), new Color(1f, 0.78f, 0.36f, 0.9f), heat)
                    }, 1);
                    if (heat < 0.5f) continue;
                    wisps.Emit(new ParticleSystem.EmitParams
                    {
                        position = WorldView.Centre(cell), velocity = Random.insideUnitSphere * 0.7f + Vector3.up * 0.5f,
                        startSize = Random.Range(0.3f, 0.8f), startLifetime = Random.Range(1.2f, 2.6f), startColor = new Color(0.03f, 0.028f, 0.028f, 0.4f)
                    }, 1);
                }
        }

        ParticleSystem Particles(string label, Material material, int most, params Keyframe[] size)
        {
            var holder = new GameObject(label);
            holder.transform.SetParent(transform, false);
            var system = holder.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule form = system.shape;
            form.enabled = false;
            ParticleSystem.SizeOverLifetimeModule over = system.sizeOverLifetime;
            over.enabled = true;
            over.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(size));
            var drawn = holder.GetComponent<ParticleSystemRenderer>();
            drawn.sharedMaterial = material;
            drawn.applyActiveColorSpace = false;
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            return system;
        }
    }
}
