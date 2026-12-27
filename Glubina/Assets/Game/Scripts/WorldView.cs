using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>Draws the world: chunk meshes, torches, cracks, debris and the colour of the air.</summary>
    public sealed class WorldView : MonoBehaviour
    {
        const int Grid = 8;
        const int CrackStages = 6;
        const int MaxCracksDrawn = 120;

        static readonly int LampId = Shader.PropertyToID("_GlubinaLamp");
        static readonly int FogId = Shader.PropertyToID("_GlubinaFog");
        static readonly int LocalId = Shader.PropertyToID("_Local");
        static readonly int StageId = Shader.PropertyToID("_Stage");
        static readonly int TintId = Shader.PropertyToID("_Tint");

        readonly Dictionary<Cell, Mesh> chunks = new Dictionary<Cell, Mesh>();
        readonly Dictionary<Cell, GameObject> torches = new Dictionary<Cell, GameObject>();
        readonly MeshData data = new MeshData();
        readonly List<Vector3> positions = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector3> uvs = new List<Vector3>();
        readonly List<Vector3> shades = new List<Vector3>();

        Run run;
        Material blocks, colours, cracks;
        MaterialPropertyBlock crackProperties, debrisProperties;
        Mesh cube;
        ParticleSystem debris;
        GameObject torchModel;
        AudioClip torchSound;
        Color fog;
        Color32[] tileColours;

        public Material ColourMaterial => colours;

        public void Show(Run newRun)
        {
            run = newRun;
            Texture2D atlas = Art.Load<Texture2D>("Textures/blocks");
            blocks = new Material(Load("Blocks")) { mainTexture = atlas };
            blocks.SetTexture("_BaseMap", atlas);
            colours = new Material(Load("VertexColour"));
            cracks = new Material(Load("Cracks"));
            cracks.SetTexture("_BaseMap", Art.Load<Texture2D>("Textures/cracks"));
            crackProperties = new MaterialPropertyBlock();
            debrisProperties = new MaterialPropertyBlock();
            torchModel = Art.Load<GameObject>("Models/Torch");
            torchSound = Art.Load<AudioClip>("Sounds/torch_loop");
            tileColours = AverageTiles();
            cube = MakeCube();
            debris = MakeDebris();

            const int size = World.ChunkSize;
            for (int y = 0; y * size < run.World.SizeY; y++)
            for (int z = 0; z * size < run.World.SizeZ; z++)
            for (int x = 0; x * size < run.World.SizeX; x++)
                AddChunk(new Cell(x, y, z));
            for (int i = 0; i < run.World.CellCount; i++)
            {
                Cell c = run.World.CellAt(i);
                if (run.World.Get(c) == Block.Torch) AddTorch(c);
            }
            run.World.Changed += OnChanged;
        }

        static Shader Load(string shader) => Art.Load<Shader>("Shaders/" + shader);
        public static Vector3 Centre(Cell c) => new Vector3(c.X + 0.5f, c.Y + 0.5f, c.Z + 0.5f);

        void OnDestroy()
        {
            if (run != null) run.World.Changed -= OnChanged;
            foreach (Mesh mesh in chunks.Values) Destroy(mesh);
            Destroy(blocks);
            Destroy(colours);
            Destroy(cracks);
            Destroy(cube);
        }

        void AddChunk(Cell chunk)
        {
            var holder = new GameObject($"Chunk {chunk}");
            holder.transform.SetParent(transform, false);
            holder.transform.localPosition = new Vector3(chunk.X, chunk.Y, chunk.Z) * World.ChunkSize;
            var mesh = new Mesh { name = holder.name, indexFormat = IndexFormat.UInt32 };
            mesh.MarkDynamic();
            holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            var shape = holder.AddComponent<MeshRenderer>();
            shape.sharedMaterial = blocks;
            shape.shadowCastingMode = ShadowCastingMode.Off;
            chunks[chunk] = mesh;
            Rebuild(chunk, mesh);
        }

        void Rebuild(Cell chunk, Mesh mesh)
        {
            Mesher.Build(run.World, run.Light, chunk, data);
            positions.Clear();
            normals.Clear();
            uvs.Clear();
            shades.Clear();
            for (int i = 0; i < data.VertexCount; i++)
            {
                positions.Add(new Vector3(data.Positions[i * 3], data.Positions[i * 3 + 1], data.Positions[i * 3 + 2]));
                normals.Add(new Vector3(data.Normals[i * 3], data.Normals[i * 3 + 1], data.Normals[i * 3 + 2]));
                shades.Add(new Vector3(data.Shade[i * 3], data.Shade[i * 3 + 1], data.Shade[i * 3 + 2]));
                int tile = data.Tiles[i];
                Rect area = TileArea(tile);
                bool glows = tile == (int)Block.Heart || tile == (int)Block.Crystal;
                uvs.Add(new Vector3(area.x + data.Uvs[i * 2] * area.width, area.y + data.Uvs[i * 2 + 1] * area.height, glows ? 1f : 0f));
            }
            mesh.Clear();
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, shades);
            mesh.SetTriangles(data.Triangles, 0);
        }

        /// <summary>Where a tile sits in the atlas, pulled in slightly so neighbours never bleed.</summary>
        public static Rect TileArea(int tile)
        {
            const float inset = 0.0004f;
            float size = 1f / Grid;
            return new Rect(tile % Grid * size + inset, tile / Grid * size + inset, size - 2 * inset, size - 2 * inset);
        }

        void OnChanged(Cell c, Block old, Block now)
        {
            if (old == Block.Torch && torches.TryGetValue(c, out GameObject gone))
            {
                Destroy(gone);
                torches.Remove(c);
            }
            if (now == Block.Torch) AddTorch(c);
        }

        void AddTorch(Cell c)
        {
            var torch = Instantiate(torchModel, transform);
            torch.transform.position = new Vector3(c.X + 0.5f, c.Y, c.Z + 0.5f);
            Paint(torch, 0f, 0.9f, 1.4f);
            var sound = torch.AddComponent<AudioSource>();
            sound.clip = torchSound;
            sound.loop = true;
            sound.spatialBlend = 1f;
            sound.maxDistance = 10f;
            sound.rolloffMode = AudioRolloffMode.Linear;
            sound.volume = 0.5f;
            sound.time = Random.value * torchSound.length;
            sound.Play();
            torches[c] = torch;
        }

        /// <summary>Gives a vertex-coloured model our material and its light level.</summary>
        public void Paint(GameObject model, float sky, float lamp, float glow)
        {
            var properties = new MaterialPropertyBlock();
            properties.SetVector(LocalId, new Vector4(sky, lamp, glow, 0f));
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
            {
                part.sharedMaterial = colours;
                part.shadowCastingMode = ShadowCastingMode.Off;
                part.SetPropertyBlock(properties);
            }
        }

        public void Burst(Cell at, Block block, int count)
        {
            Cell air = run.World.IsSolid(at) ? at.Up : at;
            debrisProperties.SetVector(LocalId, new Vector4(run.Light.Sky(air) / 15f, run.Light.Lamp(air) / 15f, 0f, 0f));
            debris.GetComponent<ParticleSystemRenderer>().SetPropertyBlock(debrisProperties);
            Color32 colour = tileColours[(int)block];
            for (int i = 0; i < count; i++)
            {
                float shade = Random.Range(0.75f, 1.2f);
                debris.Emit(new ParticleSystem.EmitParams
                {
                    position = Centre(at) + new Vector3(Random.Range(-0.45f, 0.45f), Random.Range(-0.45f, 0.45f), Random.Range(-0.45f, 0.45f)),
                    velocity = new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(0.4f, 3f), Random.Range(-1.6f, 1.6f)),
                    startSize = Random.Range(0.04f, 0.12f),
                    startLifetime = Random.Range(0.4f, 0.9f),
                    startColor = Color.Lerp(Color.black, colour, shade)
                }, 1);
            }
        }

        public void Draw(Vector3 lampPosition, float lampPower, Layer layer, float seconds, Cell? target, float progress)
        {
            foreach (Cell chunk in run.Light.DirtyChunks)
                if (chunks.TryGetValue(chunk, out Mesh mesh)) Rebuild(chunk, mesh);
            run.Light.DirtyChunks.Clear();

            float flicker = 0.94f + 0.06f * Mathf.PerlinNoise(Time.time * 6f, 0f);
            Shader.SetGlobalVector(LampId, new Vector4(lampPosition.x, lampPosition.y, lampPosition.z, lampPower * flicker));
            fog = Color.Lerp(fog, Air(layer), 1f - Mathf.Exp(-seconds * 1.2f));
            Shader.SetGlobalVector(FogId, new Vector4(fog.r, fog.g, fog.b, fog.a));
            Camera.main.backgroundColor = new Color(fog.r, fog.g, fog.b).gamma;

            if (target.HasValue && progress > 0f)
                DrawCrack(target.Value, Mathf.Min(CrackStages - 1, (int)(progress * CrackStages)), new Color(0f, 0f, 0f, 0.85f));
            int drawn = 0;
            float pulse = 0.55f + 0.35f * Mathf.Sin(Time.time * 14f);
            foreach (Cell cell in run.CaveIn.Cracking)
            {
                if (++drawn > MaxCracksDrawn) break;
                DrawCrack(cell, 3 + drawn % 3, new Color(0.9f, 0.28f, 0.1f, pulse));
            }
        }

        // Linear colour and density: open sky, then ever thicker air.
        static Color Air(Layer layer)
        {
            switch (layer)
            {
                case Layer.Surface: return new Color(0.36f, 0.55f, 0.75f, 0.006f);
                case Layer.Roots: return new Color(0.012f, 0.010f, 0.008f, 0.035f);
                case Layer.Stone: return new Color(0.008f, 0.010f, 0.014f, 0.04f);
                case Layer.Crystal: return new Color(0.006f, 0.018f, 0.028f, 0.045f);
                default: return new Color(0.045f, 0.012f, 0.006f, 0.05f);
            }
        }

        void DrawCrack(Cell cell, int stage, Color tint)
        {
            crackProperties.Clear();
            crackProperties.SetFloat(StageId, stage);
            crackProperties.SetColor(TintId, tint);
            var parameters = new RenderParams(cracks) { matProps = crackProperties };
            Graphics.RenderMesh(parameters, cube, 0, Matrix4x4.TRS(Centre(cell), Quaternion.identity, Vector3.one * 1.004f));
        }

        static Color32[] AverageTiles()
        {
            // The atlas is not readable in a build, so shrink it on the GPU: one pixel per tile.
            Texture2D atlas = Art.Load<Texture2D>("Textures/blocks");
            var result = new Color32[Blocks.Count];
            RenderTexture small = RenderTexture.GetTemporary(Grid * 4, Grid * 4, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture before = RenderTexture.active;
            Graphics.Blit(atlas, small);
            RenderTexture.active = small;
            var read = new Texture2D(Grid * 4, Grid * 4, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, Grid * 4, Grid * 4), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(small);
            Color32[] pixels = read.GetPixels32();
            Destroy(read);
            for (int tile = 0; tile < result.Length; tile++)
            {
                Color sum = Color.clear;
                for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                    sum += pixels[(tile / Grid * 4 + y) * Grid * 4 + tile % Grid * 4 + x];
                result[tile] = sum / 16f;
            }
            return result;
        }

        static Mesh MakeCube()
        {
            var one = new World(3, 3, 3);
            one.Set(new Cell(1, 1, 1), Block.Stone);
            var shape = new MeshData();
            Mesher.Build(one, new LightMap(one), new Cell(0, 0, 0), shape);
            var vertices = new List<Vector3>();
            var coordinates = new List<Vector2>();
            for (int i = 0; i < shape.VertexCount; i++)
            {
                vertices.Add(new Vector3(shape.Positions[i * 3], shape.Positions[i * 3 + 1], shape.Positions[i * 3 + 2]) - Vector3.one * 1.5f);
                coordinates.Add(new Vector2(shape.Uvs[i * 2], shape.Uvs[i * 2 + 1]));
            }
            var mesh = new Mesh { name = "Cube" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, coordinates);
            mesh.SetTriangles(shape.Triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        ParticleSystem MakeDebris()
        {
            var holder = new GameObject("Debris");
            holder.transform.SetParent(transform, false);
            var system = holder.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1.6f;
            main.maxParticles = 1500;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            var look = holder.GetComponent<ParticleSystemRenderer>();
            look.renderMode = ParticleSystemRenderMode.Mesh;
            look.mesh = cube;
            look.sharedMaterial = colours;
            // The shader converts vertex colours itself.
            look.applyActiveColorSpace = false;
            look.shadowCastingMode = ShadowCastingMode.Off;
            return system;
        }
    }
}
