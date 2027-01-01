using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace Glubina
{
    /// <summary>Draws the world: chunk meshes, torches, cracks, debris and the colour of the air.</summary>
    public sealed class WorldView : MonoBehaviour
    {
        const int Grid = 8;
        /// <summary>The shaders know it as well.</summary>
        public const int TilesAtMost = 512;
        const int CrackStages = 6, Fires = 12, EndOfTimber = 61, SparksAtMost = 700;

        static readonly int FlameId = Shader.PropertyToID("_GlubinaFlame");
        static readonly int LampId = Shader.PropertyToID("_GlubinaLamp");
        static readonly int FogId = Shader.PropertyToID("_GlubinaFog");
        static readonly int FiresId = Shader.PropertyToID("_GlubinaFires");
        static readonly int FlickerId = Shader.PropertyToID("_GlubinaFlicker");
        static readonly int PlantsId = Shader.PropertyToID("_GlubinaPlants");
        static readonly int DepthId = Shader.PropertyToID("_Depth");
        internal static readonly int TurfId = Shader.PropertyToID("_Turf"), LeavesId = Shader.PropertyToID("_Leaves");
        static readonly int LocalId = Shader.PropertyToID("_Local");
        static readonly int StageId = Shader.PropertyToID("_Stage");
        static readonly int TintId = Shader.PropertyToID("_Tint");

        // Chunks this close are ready before the next picture; the rest appear a few at a time.
        const float AtOnce = 26f, SeeUnder = 58f, UsualSight = 150f, TorchVolume = 0.5f;
        float BuildMilliseconds => Lands.Snap ? 250f : 3f;

        /// <summary>A null mesh marks a chunk that was looked at and has nothing to draw.</summary>
        readonly Dictionary<Cell, Mesh> chunks = new Dictionary<Cell, Mesh>();
        readonly List<(float away, Cell chunk)> wanted = new List<(float, Cell)>();
        readonly List<Cell> far = new List<Cell>();
        readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        Cell? sortedFrom;
        int nextWanted;
        readonly Dictionary<Cell, GameObject> holders = new Dictionary<Cell, GameObject>();
        readonly Dictionary<Cell, GameObject> torches = new Dictionary<Cell, GameObject>();
        const float BushSeen = 60f, MushroomSeen = 34f;
        readonly HashSet<Cell> grown = new HashSet<Cell>();
        readonly Dictionary<Cell, GameObject> greens = new Dictionary<Cell, GameObject>();
        float nextGreens;
        readonly Dictionary<Cell, MeshRenderer> plants = new Dictionary<Cell, MeshRenderer>();
        readonly List<(float away, Vector3 at)> near = new List<(float, Vector3)>();
        readonly Vector4[] fires = new Vector4[Fires];
        readonly Dictionary<Cell, Mesh> cracked = new Dictionary<Cell, Mesh>();
        readonly MeshData data = new MeshData();
        /// <summary>What a mesh is filled with. Any thread may lay it out, only the first one may put it into the mesh.</summary>
        sealed class Laid
        {
            public readonly List<Vector3> Positions = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Vector4> Uvs = new List<Vector4>(), Shades = new List<Vector4>();
            public readonly List<int> Triangles = new List<int>(), Panes = new List<int>();
        }

        readonly Laid single = new Laid(), nothing = new Laid();

        Run run;
        readonly HashSet<Cell> shown = new HashSet<Cell>();
        /// <summary>Water and gas.</summary>
        internal FluidView Fluids { get; private set; }
        bool wasUnder;
        float blue;
        /// <summary>How blue gas has turned the flame of the lamp, 0 to 1.</summary>
        public float Blue => blue;
        Material blocks, glass, colours, cracks, plantLook, sparkLook;
        /// <summary>What chunks are drawn with: without glass and with it.</summary>
        Material[] plainLook, paneLook;
        Texture2DArray tileLooks, tileReliefs;
        Beauty built;
        bool sculpted;
        float nextFires, sparksOwed, motesOwed;
        MaterialPropertyBlock crackProperties, debrisProperties, globProperties;
        Mesh cube, rock, stone, moss, ice, gem, flesh;
        ParticleSystem debris, sparks, smoke;
        GameObject torchModel;
        AudioClip torchSound;
        Color fog;
        Color32[] tileColours;
        Things things;
        Pieces pieces;

        public Material ColourMaterial => colours;

        /// <summary>The trees, each of one piece.</summary>
        internal TreesView Woods { get; private set; }
        internal CropsView Sown { get; private set; }
        internal GlazingView Panes { get; private set; }
        /// <summary>Plays a sound at a place; whoever shows the world gives it.</summary>
        internal Action<string, Vector3, float> Sound;
        /// <summary>Whether the land around a cell is there to be seen.</summary>
        internal bool Drawn(Cell c) => chunks.ContainsKey(new Cell(c.X >> 4, c.Y - 1 >> 4, c.Z >> 4));

        public void Show(Run newRun)
        {
            run = newRun;
            blocks = new Material(Load("Blocks"));
            glass = new Material(Load("Glass"));
            plainLook = new[] { blocks };
            paneLook = new[] { blocks, glass };
            plantLook = new Material(Load("Plants"));
            things = new Things(Load("Icon"), (thing, mesh) => Fill(mesh, Shaped(thing)));
            pieces = new Pieces(Load("VertexColour"));
            Dress();
            sparkLook = new Material(Load("Sky")) { renderQueue = 3100 };
            colours = new Material(Load("VertexColour"));
            colours.SetTexture("_Skin", Art.Load<Texture2D>("Textures/skins"));
            cracks = new Material(Load("Cracks"));
            cracks.SetTexture("_BaseMap", Art.Load<Texture2D>("Textures/cracks"));
            crackProperties = new MaterialPropertyBlock();
            debrisProperties = new MaterialPropertyBlock();
            globProperties = new MaterialPropertyBlock();
            globProperties.SetVector(LocalId, new Vector4(1f, 1f, 1.2f, 0f));
            torchModel = Art.Load<GameObject>("Models/Torch");
            torchSound = Art.Load<AudioClip>("Sounds/torch_loop");
            cube = MakeCube(new Color32(205, 240, 90, 255));
            rock = MakeCube(new Color32(150, 92, 70, 255));
            stone = MakeCube(new Color32(128, 120, 108, 255));
            moss = MakeCube(new Color32(112, 124, 62, 255));
            ice = MakeCube(new Color32(170, 225, 250, 255));
            gem = MakeCube(new Color32(235, 120, 215, 255));
            flesh = MakeCube(new Color32(205, 84, 110, 255));
            debris = MakeDebris();
            sparks = MakeSparks();
            smoke = MakeSmoke();
            Fluids = new GameObject("Fluids").AddComponent<FluidView>();
            Fluids.transform.SetParent(transform, false);
            Fluids.Show(run);
            Adjust();

            Lands = new GameObject("Land").AddComponent<LandView>();
            Lands.transform.SetParent(transform, false);
            Lands.Show(run, tileColours);
            run.World.Follow(block => block == Block.Torch || IsFlame(block) || Blocks.IsPlant(block), Appear, Vanish);
            Woods = new GameObject("Trees").AddComponent<TreesView>();
            Woods.transform.SetParent(transform, false);
            Woods.Show(run, this, (sound, at, loud) => Sound?.Invoke(sound, at, loud));
            Sown = new GameObject("Crops").AddComponent<CropsView>();
            Sown.transform.SetParent(transform, false);
            Sown.Show(run, this);
            Panes = new GameObject("Greenhouses").AddComponent<GlazingView>();
            Panes.transform.SetParent(transform, false);
            Panes.Show(run, this);
            run.World.Came += OnCame;
            run.World.Goes += OnGoes;
            run.World.Changed += OnChanged;
            run.World.Soaked += OnSoaked;
        }

        /// <summary>Gives the blocks and plants the look that is chosen in the settings.</summary>
        void Dress()
        {
            sculpted = Settings.Now.Sculpted;
            Destroy(tileLooks);
            Destroy(tileReliefs);
            // The former look only needs the pictures of the blocks that have no others: they are on the first two of these.
            string[] parts = sculpted ? new[] { "solid", "solid_more", "solid_old", "solid_old_more", "solid_leaves", "solid_last" } : new[] { "solid", "solid_more" };
            string[] looks = (sculpted ? new[] { "sculpt", "sculpt_more" } : new[] { "blocks", "blocks_more" }).Concat(parts.Select(part => "sculpt_" + part)).ToArray();
            string[] reliefs = (sculpted ? new[] { "sculpt_relief", "sculpt_more_relief" } : new[] { "relief", "more_relief" }).Concat(parts.Select(part => $"sculpt_{part}_relief")).ToArray();
            Texture2D[] flat = Array.ConvertAll(looks.Concat(reliefs).ToArray(), sheet => Art.Load<Texture2D>("Textures/" + sheet));
            int half = flat.Length / 2;
            tileLooks = Cut(false, flat[..half]);
            tileReliefs = Cut(true, flat[half..]);
            refining?.Wait();
            stale = true;
            Mesher.Use(Solids.Models, !sculpted);
            foreach (MeshData shape in shapes.Concat(distantShapes).Append(data).Append(refined)) (partsOf[shape], laidOf[shape]) = (new Solids.Parts(), new Laid());
            Sculpted.Prepare();
            // The land in the distance has these colours too.
            tileColours ??= new Color32[TilesAtMost];
            AverageTiles(tileColours, flat);
            foreach (Texture2D sheet in flat) Resources.UnloadAsset(sheet);
            blocks.SetTexture("_Colours", tileLooks);
            blocks.SetTexture("_Reliefs", tileReliefs);
            glass.SetTexture("_Colours", tileLooks);
            glass.SetTexture("_Reliefs", tileReliefs);
            blocks.SetVector(TurfId, Solids.Turf);
            blocks.SetVector(LeavesId, Solids.Leaves);
            Shader.SetGlobalVectorArray("_GlubinaCubes", Solids.Cubes());
            things.Dress(tileLooks, tileReliefs);
            blocks.SetFloat("_Sculpted", sculpted ? 1f : 0f);
            plantLook.SetTexture("_BaseMap", Art.Load<Texture2D>(sculpted ? "Textures/sculpt_plants" : "Textures/plants"));
        }

        /// <summary>Call after the settings have changed.</summary>
        public void Adjust()
        {
            sortedFrom = null;
            Beauty now = Settings.Now.Beauty;
            bool other = sculpted != Settings.Now.Sculpted;
            if (other) Dress();
            // The hollows of the sculpted blocks are as deep as sculpt.py has made them.
            blocks.SetFloat(DepthId, now == Beauty.Low ? 0f : sculpted ? now == Beauty.High ? 0.14f : 0.09f : now == Beauty.High ? 0.045f : 0f);
            Shader.SetGlobalVector(PlantsId, new Vector4(PlantsSeen, 1f, 0f, 0f));
            bool plain = now == Beauty.Low;
            if (plain) Shader.EnableKeyword("GLUBINA_PLAIN");
            else Shader.DisableKeyword("GLUBINA_PLAIN");
            foreach (Texture2DArray tiles in new[] { tileLooks, tileReliefs })
            {
                tiles.filterMode = plain ? FilterMode.Bilinear : FilterMode.Trilinear;
                tiles.anisoLevel = plain ? 1 : 8;
            }
            // Plants are grown together with the land.
            if (other || now != built && (now == Beauty.Low || built == Beauty.Low))
                foreach (Cell chunk in new List<Cell>(chunks.Keys)) Drop(chunk);
            built = now;
            foreach (GameObject torch in torches.Values) torch.GetComponent<AudioSource>().volume = TorchVolume * Settings.Now.effects / 100f;
        }

        static float PlantsSeen => Settings.Now.Beauty == Beauty.High ? 72f : Settings.Now.Beauty == Beauty.Middle ? 44f : 0f;

        /// <summary>Lays the tiles of an atlas on top of each other, so that each repeats without touching the others.</summary>
        static Texture2DArray Cut(bool linear, params Texture2D[] sheets)
        {
            int size = sheets[0].width / Grid, levels = Levels(sheets[0], size), count = 0, first = 0;
            foreach (Texture2D sheet in sheets)
            {
                count += sheet.height * Grid / sheet.width * Grid;
                if (sheet.format != sheets[0].format && sheet.width == sheets[0].width) Debug.LogError($"{sheet.name} is packed as {sheet.format}, not as {sheets[0].format}: its tiles would stay white.");
            }
            var tiles = new Texture2DArray(size, size, count, sheets[0].format, levels, linear)
            {
                name = sheets[0].name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8
            };
            foreach (Texture2D sheet in sheets)
            {
                int here = sheet.height * Grid / sheet.width * Grid;
                if (sheet.width != sheets[0].width)
                {
                    // The old look is coarser. What it borrows from the new one is drawn again as small as the rest.
                    var small = new RenderTexture(sheets[0].width, here / Grid * size, 0, RenderTextureFormat.ARGB32, linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
                    var unpacked = new Texture2D(small.width, small.height, TextureFormat.RGBA32, levels, linear);
                    RenderTexture before = RenderTexture.active;
                    Graphics.Blit(sheet, small);
                    RenderTexture.active = small;
                    unpacked.ReadPixels(new Rect(0, 0, small.width, small.height), 0, 0);
                    unpacked.Apply(true);
                    RenderTexture.active = before;
                    small.Release();
                    Destroy(small);
                    Lay(unpacked, here);
                    Destroy(unpacked);
                }
                else Lay(sheet, here);
                first += here;
            }
            return tiles;

            void Lay(Texture2D sheet, int here)
            {
                for (int tile = 0; tile < here; tile++)
                for (int level = 0; level < levels; level++)
                {
                    int side = size >> level;
                    Graphics.CopyTexture(sheet, 0, level, tile % Grid * side, tile / Grid * side, side, side, tiles, first + tile, level, 0, 0);
                }
            }
        }

        /// <summary>Packed pictures consist of squares of four by four, which no tile may share with another.</summary>
        static int Levels(Texture2D sheet, int size) => (int)Mathf.Log(size, 2f) + (sheet.format == TextureFormat.RGBA32 ? 1 : -1);

        static Shader Load(string shader) => Art.Load<Shader>("Shaders/" + shader);
        public static Vector3 Centre(Cell c) => new Vector3(c.X + 0.5f, c.Y + 0.5f, c.Z + 0.5f);

        void OnDestroy()
        {
            if (run != null)
            {
                run.World.Changed -= OnChanged;
                run.World.Soaked -= OnSoaked;
                run.World.Came -= OnCame;
                run.World.Goes -= OnGoes;
            }
            foreach (Mesh mesh in chunks.Values)
                if (mesh) Destroy(mesh);
            foreach (MeshRenderer green in plants.Values)
                if (green) Destroy(green.GetComponent<MeshFilter>().sharedMesh);
            DropShells();
            things?.Dispose();
            pieces?.Dispose();
            Destroy(blocks);
            Destroy(glass);
            Destroy(pieceLook);
            Destroy(pieceGlass);
            Destroy(plantLook);
            Destroy(sparkLook);
            Destroy(tileLooks);
            Destroy(tileReliefs);
            Destroy(colours);
            Destroy(cracks);
            Destroy(cube);
            Destroy(rock);
            Destroy(stone);
            Destroy(moss);
            Destroy(ice);
            Destroy(gem);
            Destroy(flesh);
        }

        void Appear(Cell c, Block block)
        {
            if (this == null) return;
            if (block == Block.Torch) AddTorch(c);
            else if (IsFlame(block)) flames.Add(c);
            else grown.Add(c);
        }

        static bool IsFlame(Block block) => block == Block.Lantern || block == Block.Brazier;
        readonly HashSet<Cell> flames = new HashSet<Cell>();

        /// <summary>The land with these cells goes away.</summary>
        void Vanish(Predicate<Cell> there)
        {
            if (this == null) return;
            gone.Clear();
            foreach (Cell c in torches.Keys)
                if (there(c)) gone.Add(c);
            foreach (Cell c in gone)
            {
                Destroy(torches[c]);
                torches.Remove(c);
            }
            grown.RemoveWhere(there);
            flames.RemoveWhere(there);
            gone.Clear();
            foreach (Cell c in greens.Keys)
                if (there(c)) gone.Add(c);
            foreach (Cell c in gone)
            {
                Destroy(greens[c]);
                greens.Remove(c);
            }
        }

        readonly List<Cell> gone = new List<Cell>();
        bool more;
        float nextSort;

        void OnCame(int x, int z) => more = true;

        /// <summary>For tests: everything in sight is there and drawn.</summary>
        internal bool Ready => !more && sortedFrom.HasValue && nextWanted >= wanted.Count && distant.Count == 0 && bare.Count == 0 && Lands.Settled && (!run.World.Endless || run.World.Streaming.Whole);

        /// <summary>Without its neighbour the edge of a chunk cannot be drawn any more.</summary>
        void OnGoes(int cx, int cz)
        {
            for (int z = cz - 1; z <= cz + 1; z++)
            for (int x = cx - 1; x <= cx + 1; x++)
            for (int y = 0; y * World.ChunkSize < run.World.SizeY; y++)
                if (chunks.ContainsKey(new Cell(x, y, z))) Drop(new Cell(x, y, z));
            more = true;
        }

        /// <summary>Builds what is near, a little of what is further, and drops what was left behind.</summary>
        void Stream(Vector3 from)
        {
            const int size = World.ChunkSize;
            var here = new Cell(Mathf.FloorToInt(from.x / size), Mathf.FloorToInt(from.y / size), Mathf.FloorToInt(from.z / size));
            if (partsWere != PartsFor) (partsWere, sortedFrom) = (PartsFor, null);
            if (!sortedFrom.HasValue || !sortedFrom.Value.Equals(here) || (more && Time.unscaledTime >= nextSort))
            {
                more = false;
                nextSort = Time.unscaledTime + 0.25f;
                sortedFrom = here;
                nextWanted = 0;
                wanted.Clear();
                far.Clear();
                foreach (Cell chunk in chunks.Keys)
                    if (Away(chunk, from) > Sight(chunk, from) + size * 2) far.Add(chunk);
                foreach (Cell chunk in far) Drop(chunk);
                Approach(from);
                bool endless = run.World.Endless;
                int reach = Mathf.CeilToInt(Settings.Now.Sight / size), rows = run.World.SizeY / size;
                int left = endless ? here.X - reach : 0, right = endless ? here.X + reach : run.World.SizeX / size - 1;
                int low = endless ? here.Z - reach : 0, high = endless ? here.Z + reach : run.World.SizeZ / size - 1;
                for (int z = low; z <= high; z++)
                for (int x = left; x <= right; x++)
                {
                    if (!run.World.HasAround(x, z)) continue;
                    for (int y = 0; y < rows; y++)
                    {
                        var chunk = new Cell(x, y, z);
                        if (chunks.ContainsKey(chunk)) continue;
                        float away = Away(chunk, from);
                        if (away >= Sight(chunk, from)) continue;
                        // The land one stands on comes first, then what is over it and what is under it.
                        wanted.Add((away, chunk));
                    }
                }
                wanted.Sort((a, b) => a.away.CompareTo(b.away));
                foreach (KeyValuePair<Cell, MeshRenderer> green in plants) green.Value.enabled = Away(green.Key, from) < PlantsSeen * 1.9f + size * 2;
            }
            watch.Restart();
            while (true)
            {
                bool due = nextWanted < wanted.Count && (Lands.Snap || wanted[nextWanted].away <= AtOnce);
                // One more of those at hand does not wait, the others share what is left of the time.
                if (watch.Elapsed.TotalMilliseconds > BuildMilliseconds && (!due || wanted[nextWanted].away > AtOnce)) break;
                if (!due && distant.Count > 0)
                {
                    Advance();
                    continue;
                }
                if (nextWanted >= wanted.Count) break;
                // A few at once, each on its own thread: nothing changes the world while this one waits.
                List<Cell> some = due ? batch : distant;
                some.Clear();
                while (some.Count < shapes.Length && nextWanted < wanted.Count)
                {
                    Cell chunk = wanted[nextWanted++].chunk;
                    if (chunks.ContainsKey(chunk) || !run.World.HasAround(chunk.X, chunk.Z)) continue;
                    if (run.World.IsEmpty(chunk)) Place(chunk, null);
                    else some.Add(chunk);
                }
                if (!due)
                {
                    (distantLayer, distantPlaced) = (0, 0);
                    continue;
                }
                if (batch.Count > 1) Parallel.For(0, batch.Count, i => Shape(batch[i], shapes[i]));
                else if (batch.Count == 1) Shape(batch[0], shapes[0]);
                for (int i = 0; i < batch.Count; i++) Place(batch[i], shapes[i]);
            }
            // At least one, or a slow machine would never have any grass.
            bool any = false;
            while (bare.Count > 0 && (!any || watch.Elapsed.TotalMilliseconds < BuildMilliseconds))
            {
                Cell chunk = bare.Dequeue();
                if (!chunks.TryGetValue(chunk, out Mesh mesh) || !mesh) continue;
                Grow(chunk);
                any = true;
            }
        }

        /// <summary>Chunks far off that are being built, a few layers of all of them at a time. Whole ones would hold up the picture.</summary>
        readonly List<Cell> distant = new List<Cell>();
        readonly MeshData[] distantShapes = { new MeshData(), new MeshData(), new MeshData(), new MeshData() };
        const int LayersAtOnce = 4;
        int distantLayer, distantPlaced;

        void Advance()
        {
            if (distantLayer < World.ChunkSize)
            {
                int from = distantLayer, to = distantLayer += LayersAtOnce;
                Parallel.For(0, distant.Count, i =>
                {
                    if (!run.World.HasAround(distant[i].X, distant[i].Z)) return;
                    Mesher.Build(run.World, run.Light, distant[i], distantShapes[i], close.Contains(distant[i]), from, to);
                    if (to == World.ChunkSize) Finish(distantShapes[i]);
                });
                return;
            }
            Cell chunk = distant[distantPlaced];
            if (!chunks.ContainsKey(chunk) && run.World.HasAround(chunk.X, chunk.Z))
            {
                Place(chunk, distantShapes[distantPlaced], false);
                bare.Enqueue(chunk);
                // It may have come near since its first layer was read.
                if (close.Contains(chunk)) later.Add(chunk);
            }
            if (++distantPlaced == distant.Count) distant.Clear();
        }

        /// <summary>Chunks whose blocks are put together from parts.</summary>
        readonly HashSet<Cell> close = new HashSet<Cell>();
        readonly HashSet<Cell> closer = new HashSet<Cell>();

        // From the middle of a chunk. Its nearest corner may be fourteen metres closer.
        static float PartsSeen => PartsFor ?? (Settings.Now.Beauty == Beauty.High ? 23f : Settings.Now.Beauty == Beauty.Middle ? 16f : 0f);
        /// <summary>Tests look at the same place with parts everywhere and with none.</summary>
        internal static float? PartsFor;
        float? partsWere;

        /// <summary>Finds out which chunks are near enough to show the parts of their blocks, and has those drawn anew that were not or no longer are.</summary>
        void Approach(Vector3 from)
        {
            const int size = World.ChunkSize;
            closer.Clear();
            float reach = sculpted ? PartsSeen : 0f;
            int far = Mathf.CeilToInt(reach / size) + 1;
            var here = new Cell(Mathf.FloorToInt(from.x / size), Mathf.FloorToInt(from.y / size), Mathf.FloorToInt(from.z / size));
            for (int y = -far; y <= far; y++)
            for (int z = -far; z <= far; z++)
            for (int x = -far; x <= far; x++)
            {
                Cell chunk = here + new Cell(x, y, z);
                // Those that are near already stay so a little longer.
                if (Away(chunk, from) < reach + (close.Contains(chunk) ? 4f : 0f)) closer.Add(chunk);
            }
            foreach (Cell chunk in closer)
                if (!close.Contains(chunk) && chunks.TryGetValue(chunk, out Mesh mesh) && mesh) later.Add(chunk);
            foreach (Cell chunk in close)
                if (!closer.Contains(chunk) && chunks.TryGetValue(chunk, out Mesh mesh) && mesh) later.Add(chunk);
            close.Clear();
            close.UnionWith(closer);
        }

        /// <summary>What only has to be drawn with more parts or with fewer, one at a time.</summary>
        readonly List<Cell> later = new List<Cell>();
        /// <summary>The one that is being put together right now. That takes too long for a single frame: its cells are read a few layers in each, then another thread makes the parts.</summary>
        readonly MeshData refined = new MeshData();
        /// <summary>A slow picture leaves more time in each frame, or blocks would stay flat for long.</summary>
        float RefineMilliseconds => Lands.Snap ? BuildMilliseconds : Mathf.Clamp(Time.unscaledDeltaTime * 60f, 1f, 4f);
        Task refining;
        Cell refinedChunk;
        /// <summary>The next layer to read, or none when it waits for the other thread or for work.</summary>
        int? layer;
        /// <summary>Something else has been drawn there in the meantime.</summary>
        bool stale;

        /// <summary>Whether all blocks near and far are drawn as they should be.</summary>
        internal bool Refined => later.Count == 0 && refining == null && !layer.HasValue;

        void Refine(Vector3 from)
        {
            if (refining != null)
            {
                if (!refining.IsCompleted) return;
                refining.GetAwaiter().GetResult();
                refining = null;
                // Grass is the same from near and from afar, and takes the longest of all.
                if (!stale) Place(refinedChunk, refined, leafy.Contains(refinedChunk));
                return;
            }
            watch.Restart();
            if (!layer.HasValue)
            {
                if (later.Count == 0) return;
                int next = 0;
                for (int i = 1; i < later.Count; i++)
                    if (Away(later[i], from) < Away(later[next], from)) next = i;
                refinedChunk = later[next];
                later.RemoveAt(next);
                layer = 0;
                stale = false;
            }
            if (stale || !chunks.TryGetValue(refinedChunk, out Mesh mesh) || !mesh || !run.World.HasAround(refinedChunk.X, refinedChunk.Z))
            {
                layer = null;
                return;
            }
            // The world may only be read here, the parts by anyone.
            int at = layer.Value;
            do Mesher.Build(run.World, run.Light, refinedChunk, refined, close.Contains(refinedChunk), at, ++at);
            while (at < World.ChunkSize && watch.Elapsed.TotalMilliseconds < RefineMilliseconds);
            layer = at;
            if (at < World.ChunkSize) return;
            layer = null;
            refining = Task.Run(() => Finish(refined));
        }

        /// <summary>Draws anew what has changed: at once when it is near, and a few at a time when it is further.</summary>
        void Refresh(Vector3 from)
        {
            HashSet<Cell> dirty = run.Light.DirtyChunks;
            if (dirty.Count == 0) return;
            far.Clear();
            far.AddRange(dirty);
            watch.Restart();
            batch.Clear();
            foreach (Cell chunk in far)
            {
                bool shown = chunks.ContainsKey(chunk);
                if (shown && Away(chunk, from) > AtOnce && watch.Elapsed.TotalMilliseconds > BuildMilliseconds) continue;
                dirty.Remove(chunk);
                // Half of it has been read already: all over again.
                if (!shown && distant.Contains(chunk)) (distantLayer, distantPlaced) = (0, 0);
                if (!shown || !run.World.HasAround(chunk.X, chunk.Z)) continue;
                batch.Add(chunk);
                if (batch.Count == shapes.Length) Together();
            }
            Together();

            // A torch changes the light in several chunks at once.
            void Together()
            {
                if (batch.Count > 1) Parallel.For(0, batch.Count, i => Shape(batch[i], shapes[i]));
                else if (batch.Count == 1) Shape(batch[0], shapes[0]);
                for (int i = 0; i < batch.Count; i++) Place(batch[i], shapes[i]);
                batch.Clear();
            }
        }

        static float Away(Cell chunk, Vector3 from) =>
            Vector3.Distance(new Vector3(chunk.X + 0.5f, chunk.Y + 0.5f, chunk.Z + 0.5f) * World.ChunkSize, from);

        // The land above is seen from afar, caves only from near.
        float Sight(Cell chunk, Vector3 from)
        {
            if (IsAbove(chunk)) return Settings.Now.Sight;
            // Great caverns are wide and not so high.
            if (!run.World.Endless || Lands.Here == Biome.Rock) return SeeUnder;
            return Mathf.Abs((chunk.Y + 0.5f) * World.ChunkSize - from.y) < 36f ? SeeWide : SeeUnder;
        }

        bool IsAbove(Cell chunk) => (chunk.Y + 1) * World.ChunkSize > Generator.Ground(run.World) - 6;

        const float SeeWide = 118f;
        readonly MeshData[] shapes = { new MeshData(), new MeshData(), new MeshData(), new MeshData() };
        readonly List<Cell> batch = new List<Cell>();
        /// <summary>The land as a whole: its colours, its horizon and its air.</summary>
        internal LandView Lands { get; private set; }

        /// <summary>The far land gives way where all the blocks over the ground are drawn.</summary>
        void Uncover(Cell chunk)
        {
            if (!run.World.Endless || !IsAbove(chunk)) return;
            for (int y = Generator.Ground(run.World) / World.ChunkSize - 1; y < run.World.SizeY / World.ChunkSize; y++)
                if (!chunks.ContainsKey(new Cell(chunk.X, y, chunk.Z))) return;
            Lands.Cover(chunk.X, chunk.Z, true);
        }

        void Drop(Cell chunk)
        {
            Mesh mesh = chunks[chunk];
            if (chunk.Equals(refinedChunk)) stale = true;
            chunks.Remove(chunk);
            shown.Remove(chunk);
            if (run.World.Endless && IsAbove(chunk)) Lands.Cover(chunk.X, chunk.Z, false);
            Fluids.Drop(chunk);
            leafy.Remove(chunk);
            if (!mesh) return;
            if (pieced.TryGetValue(chunk, out Mesh parts))
            {
                Destroy(parts);
                pieced.Remove(chunk);
            }
            if (plants.TryGetValue(chunk, out MeshRenderer green))
            {
                Destroy(green.GetComponent<MeshFilter>().sharedMesh);
                plants.Remove(chunk);
            }
            Destroy(holders[chunk]);
            holders.Remove(chunk);
            Destroy(mesh);
        }

        /// <summary>For each of the shapes the parts of its blocks, put together by the same thread.</summary>
        readonly Dictionary<MeshData, Solids.Parts> partsOf = new Dictionary<MeshData, Solids.Parts>();
        readonly Dictionary<MeshData, Laid> laidOf = new Dictionary<MeshData, Laid>();
        readonly Dictionary<Cell, Mesh> pieced = new Dictionary<Cell, Mesh>();

        void Shape(Cell chunk, MeshData shape)
        {
            Mesher.Build(run.World, run.Light, chunk, shape, close.Contains(chunk));
            Finish(shape);
        }

        void Finish(MeshData shape)
        {
            partsOf[shape].Make(shape);
            Lay(shape, laidOf[shape], true);
        }

        /// <summary>Shows the parts of the blocks of a chunk, or takes them away when there are none.</summary>
        void Piece(Cell chunk, Solids.Parts parts)
        {
            bool any = parts != null && parts.Count > 0;
            if (!pieced.TryGetValue(chunk, out Mesh mesh))
            {
                if (!any) return;
                var holder = new GameObject("Parts");
                holder.transform.SetParent(holders[chunk].transform, false);
                pieced[chunk] = mesh = new Mesh { name = $"Chunk {chunk} parts" };
                mesh.MarkDynamic();
                holder.AddComponent<MeshFilter>().sharedMesh = mesh;
                var look = holder.AddComponent<MeshRenderer>();
                look.sharedMaterial = blocks;
                look.shadowCastingMode = IsAbove(chunk) ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            if (any) parts.Fill(mesh);
            else mesh.Clear();
        }

        void Build(Cell chunk)
        {
            Shape(chunk, data);
            Place(chunk, data);
        }

        /// <summary>Puts what has been built into the scene. Null: there is nothing but air.</summary>
        /// <param name="green">What grows there has to be drawn anew too.</param>
        void Place(Cell chunk, MeshData shape, bool green = true)
        {
            if (chunk.Equals(refinedChunk)) stale = true;
            chunks.TryGetValue(chunk, out Mesh mesh);
            if (!mesh && shape != null && shape.VertexCount + shape.Solids.Count > 0) mesh = AddChunk(chunk);
            if (mesh)
            {
                bool panes = Fill(mesh, shape != null ? laidOf[shape] : nothing);
                Piece(chunk, shape != null ? partsOf[shape] : null);
                holders[chunk].GetComponent<MeshRenderer>().sharedMaterials = panes ? paneLook : plainLook;
                if (green) Grow(chunk);
            }
            bool first = !chunks.ContainsKey(chunk);
            chunks[chunk] = mesh;
            shown.Add(chunk);
            Fluids.Touch(chunk);
            if (first) Uncover(chunk);
        }

        /// <summary>Chunks with leaves: they are drawn another way from near.</summary>
        readonly HashSet<Cell> leafy = new HashSet<Cell>();
        /// <summary>Chunks that have come far off and wait for their grass.</summary>
        readonly Queue<Cell> bare = new Queue<Cell>();

        void Grow(Cell chunk)
        {
            if (Settings.Now.Beauty == Beauty.Low) return;
            bool any = Plants.Grow(run, chunk, close.Contains(chunk));
            if (Plants.Leafy) leafy.Add(chunk);
            else leafy.Remove(chunk);
            if (!plants.TryGetValue(chunk, out MeshRenderer green))
            {
                if (!any) return;
                var holder = new GameObject("Plants");
                holder.transform.SetParent(holders[chunk].transform, false);
                holder.AddComponent<MeshFilter>().sharedMesh = new Mesh { name = "Plants" };
                plants[chunk] = green = holder.AddComponent<MeshRenderer>();
                green.sharedMaterial = plantLook;
            }
            Plants.Fill(green.GetComponent<MeshFilter>().sharedMesh);
        }

        Mesh AddChunk(Cell chunk)
        {
            var holder = new GameObject($"Chunk {chunk}");
            holder.transform.SetParent(transform, false);
            holder.transform.localPosition = new Vector3(chunk.X, chunk.Y, chunk.Z) * World.ChunkSize;
            var mesh = new Mesh { name = holder.name, indexFormat = IndexFormat.UInt32 };
            mesh.MarkDynamic();
            holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            var shape = holder.AddComponent<MeshRenderer>();
            shape.sharedMaterial = blocks;
            // Nothing below the ground can shade what the sun shines on.
            shape.shadowCastingMode = IsAbove(chunk) ? ShadowCastingMode.On : ShadowCastingMode.Off;
            holders[chunk] = holder;
            return mesh;
        }

        /// <summary>True when a part of it is glass: that is a second piece of the mesh.</summary>
        bool Fill(Mesh mesh, MeshData data)
        {
            Lay(data, single, false);
            return Fill(mesh, single);
        }

        static bool Fill(Mesh mesh, Laid from)
        {
            mesh.Clear();
            mesh.SetVertices(from.Positions);
            mesh.SetNormals(from.Normals);
            mesh.SetUVs(0, from.Uvs);
            mesh.SetUVs(1, from.Shades);
            bool panes = from.Panes.Count > 0;
            mesh.subMeshCount = panes ? 2 : 1;
            mesh.SetTriangles(from.Triangles, 0);
            if (panes) mesh.SetTriangles(from.Panes, 1);
            return panes;
        }

        /// <param name="apart">The parts of blocks go into another mesh.</param>
        void Lay(MeshData data, Laid to, bool apart)
        {
            to.Positions.Clear();
            to.Normals.Clear();
            to.Uvs.Clear();
            to.Shades.Clear();
            for (int i = 0; i < data.VertexCount; i++)
            {
                var at = new Vector3(data.Positions[i * 3], data.Positions[i * 3 + 1], data.Positions[i * 3 + 2]);
                var normal = new Vector3(data.Normals[i * 3], data.Normals[i * 3 + 1], data.Normals[i * 3 + 2]);
                to.Positions.Add(at);
                to.Normals.Add(normal);
                to.Shades.Add(new Vector4(data.Shade[i * 3], data.Shade[i * 3 + 1], data.Shade[i * 3 + 2], data.Uvs[i * 2 + 1]));
                int tile = data.Tiles[i];
                int side = data.Sides[i] & 7, flags = data.Sides[i] >> 3, axis = side < 2 ? 0 : side < 4 ? 1 : 2;
                if (tile == (int)Block.Timber && axis == 1) tile = EndOfTimber;
                // The picture lies along the world, so it runs on from block to block. A chunk is an even number of blocks.
                float perMetre = Crafted(tile) ? 1f : 0.5f;
                float along = axis == 0 ? at.z : at.x, up = axis == 1 ? at.z : at.y;
                // A shape has laid its picture out itself.
                if (flags != 0) (along, up) = (data.Uvs[i * 2], data.Uvs[i * 2 + 1]);
                to.Uvs.Add(new Vector4(along * perMetre, up * perMetre, tile + axis * TilesAtMost, (sculpted && Sculpted.Cells(tile) ? perMetre + 2f : perMetre) + (flags >> 1) * 8f));
            }
            to.Triangles.Clear();
            to.Panes.Clear();
            to.Panes.AddRange(data.Glass);
            to.Triangles.AddRange(data.Triangles);
            if (sculpted) Sculpted.Set(data, to.Positions, to.Normals, to.Uvs, to.Shades, to.Triangles);
            if (!apart && data.Solids.Count > 0)
            {
                var parts = new Solids.Parts();
                parts.Make(data);
                parts.AddTo(to.Positions, to.Normals, to.Uvs, to.Shades, to.Triangles);
            }
        }

        /// <summary>One picture for one block; the others spread over two by two.</summary>
        static bool Crafted(int tile) => tile == (int)Block.Support || tile == (int)Block.Hearth || tile == (int)Block.Chest || tile == (int)Block.Vault || tile == (int)Block.Planks
            || tile == (int)Block.Heart || tile == Mesher.RuneTile || tile == EndOfTimber
            || tile == (int)Block.Lamp || tile == (int)Block.Carved || tile == (int)Block.Shelf || tile == (int)Block.Crate || tile == (int)Block.Cloth || (tile >= 94 && tile <= 106) || (tile >= 108 && tile <= 121) || tile == 125;

        /// <summary>Where a tile sits in the atlas, pulled in slightly so neighbours never bleed.</summary>
        public static Rect TileArea(int tile)
        {
            const float inset = 0.0004f;
            float size = 1f / Grid;
            return new Rect(tile % Grid * size + inset, tile / Grid * size + inset, size - 2 * inset, size - 2 * inset);
        }

        /// <summary>What stands over water dips into it, so it is drawn again when the water comes or goes.</summary>
        void OnSoaked(Cell c)
        {
            Block over = run.World.Get(c.Up);
            if (!Blocks.IsOpaque(over) && !Blocks.IsShape(over)) return;
            const int size = World.ChunkSize;
            int y = (c.Y + 1) / size;
            for (int z = (c.Z - 1) >> 4; z <= (c.Z + 1) >> 4; z++)
            for (int x = (c.X - 1) >> 4; x <= (c.X + 1) >> 4; x++) run.Light.DirtyChunks.Add(new Cell(x, y, z));
        }

        void OnChanged(Cell c, Block old, Block now)
        {
            DropShells();
            if (Blocks.IsPlant(old))
            {
                grown.Remove(c);
                if (greens.TryGetValue(c, out GameObject green)) Destroy(green);
                greens.Remove(c);
                nextGreens = 0f;
            }
            if (Blocks.IsPlant(now)) grown.Add(c);
            if (old == Block.Torch && torches.TryGetValue(c, out GameObject gone))
            {
                Destroy(gone);
                torches.Remove(c);
            }
            if (now == Block.Torch) AddTorch(c);
            if (IsFlame(now)) flames.Add(c);
            else if (IsFlame(old)) flames.Remove(c);
        }

        /// <summary>Shows the bushes and mushrooms around, with the light that falls on them.</summary>
        void Tend(Vector3 from)
        {
            if (Time.unscaledTime < nextGreens) return;
            nextGreens = Time.unscaledTime + 0.4f;
            foreach (Cell c in grown)
            {
                Block block = run.World.Get(c);
                float seen = block == Block.Mushroom ? MushroomSeen : BushSeen;
                bool shown = (Centre(c) - from).sqrMagnitude < seen * seen;
                if (!greens.TryGetValue(c, out GameObject green))
                {
                    if (!shown) continue;
                    greens[c] = green = Instantiate(Art.Load<GameObject>("Models/" + block), transform);
                    float turn = (c.GetHashCode() & 3) * 90f, size = 0.85f + ((c.GetHashCode() >> 3) & 7) * 0.03f;
                    green.transform.SetPositionAndRotation(new Vector3(c.X + 0.5f, c.Y, c.Z + 0.5f), Quaternion.Euler(0f, turn, 0f) * green.transform.rotation);
                    green.transform.localScale *= size;
                }
                else if (!shown)
                {
                    Destroy(green);
                    greens.Remove(c);
                    continue;
                }
                Paint(green, run.Light.Sky(c) / 15f, run.Light.Lamp(c) / 15f, block == Block.Mushroom ? 1.1f : 0f);
            }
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
            sound.volume = TorchVolume * Settings.Now.effects / 100f;
            sound.time = Random.value * torchSound.length;
            sound.Play();
            torches[c] = torch;
        }

        /// <summary>Gives a vertex-coloured model our material and its light level.</summary>
        /// <summary>The look the blocks have now; a piece of a block carved before a change is out of date.</summary>
        public string Style => sculpted ? "new" : "old";

        /// <summary>One block by itself, to hold in the hand.</summary>
        public void Carve(Block item, Transform parent)
        {
            if (!piece) piece = new Mesh { name = "Piece" };
            var part = new GameObject("Piece");
            part.transform.SetParent(parent, false);
            part.transform.localPosition = Vector3.one * -0.5f;
            Show(part, piece, Shaped(item));
        }

        /// <summary>A thing by itself, put together as it is known best, in a cell from 0 to 1.</summary>
        static MeshData Shaped(Block item)
        {
            var shape = new MeshData();
            Block block = Blocks.Base(item);
            Stuff stuff = Blocks.StuffOf(item);
            if (Blocks.IsDoor(block) || Blocks.IsHatch(block))
            {
                List<Box> leaf = Shapes.Leaf(block, stuff == Stuff.None ? Stuff.Oak : stuff);
                for (int i = 0; i < leaf.Count; i++)
                {
                    Box b = leaf[i];
                    (b.Z0, b.Z1) = block == Block.Door ? (b.Z0 + 8f, b.Z1 + 8f) : (b.Z0, b.Z1);
                    if (block == Block.Hatch) (b.Y0, b.Y1) = (b.Y0 + 7f, b.Y1 + 7f);
                    leaf[i] = b;
                }
                Mesher.BuildBoxes(leaf, shape);
                // Two blocks high, a door has to shrink.
                if (block == Block.Door)
                    for (int i = 0; i < shape.Positions.Count; i++) shape.Positions[i] = (shape.Positions[i] - (i % 3 == 1 ? 1f : 0.5f)) * 0.62f + 0.5f;
                return shape;
            }
            var one = new World(3, 3, 3);
            int side = block == Block.Chair || block == Block.Bench || block == Block.Rack ? 0 : block == Block.Stairs ? 2 : 0;
            one.Set(new Cell(1, 1, 1), block, stuff == Stuff.None ? (ushort)0 : Shapes.Look(stuff, side));
            if (block == Block.Fence || block == Block.Wall)
            {
                // A piece of a row says more than a lonely post.
                one.Set(new Cell(1, 1, 0), block, Shapes.Look(stuff));
                one.Set(new Cell(1, 1, 2), block, Shapes.Look(stuff));
            }
            Mesher.Build(one, new LightMap(one), new Cell(0, 0, 0), shape, true);
            Crop(shape);
            return shape;
        }

        /// <summary>Leaves only what belongs to the middle cell of three and moves it to the corner.</summary>
        static void Crop(MeshData shape)
        {
            foreach (List<int> triangles in new[] { shape.Triangles, shape.Glass })
                for (int i = triangles.Count - 3; i >= 0; i -= 3)
                {
                    float z = 0f;
                    for (int k = 0; k < 3; k++) z += shape.Positions[triangles[i + k] * 3 + 2] / 3f;
                    if (z < 0.999f || z > 2.001f) triangles.RemoveRange(i, 3);
                }
            for (int i = 0; i < shape.Positions.Count; i++) shape.Positions[i] -= 1f;
            for (int i = 0; i < shape.Solids.Count; i++)
            {
                Solid solid = shape.Solids[i];
                shape.Solids[i] = new Solid(new Cell(solid.At.X - 1, solid.At.Y - 1, solid.At.Z - 1), solid.Model, solid.Variant, solid.Sides);
            }
        }

        /// <summary>Boxes of a door or a hatch, painted like the blocks.</summary>
        internal Mesh Panel(List<Box> boxes, GameObject holder)
        {
            var shape = new MeshData();
            Mesher.BuildBoxes(boxes, shape);
            var mesh = new Mesh { name = "Panel" };
            Show(holder, mesh, shape);
            return mesh;
        }

        void Show(GameObject part, Mesh mesh, MeshData shape)
        {
            if (!pieceLook)
            {
                pieceLook = new Material(blocks);
                pieceGlass = new Material(glass);
            }
            pieceLook.CopyPropertiesFromMaterial(blocks);
            pieceGlass.CopyPropertiesFromMaterial(glass);
            pieceLook.SetFloat("_Held", 1f);
            pieceGlass.SetFloat("_Held", 1f);
            bool panes = Fill(mesh, shape);
            mesh.RecalculateBounds();
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterials = panes ? new[] { pieceLook, pieceGlass } : new[] { pieceLook };
        }

        Material pieceLook, pieceGlass;
        Mesh piece;

        public void Paint(GameObject model, float sky, float lamp, float glow, float cold = 0f)
        {
            var properties = new MaterialPropertyBlock();
            properties.SetVector(LocalId, new Vector4(sky, lamp, glow, cold));
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
            {
                if (Woods && Woods.IsLook(part.sharedMaterial) || Sown && Sown.IsLook(part.sharedMaterial) || Panes && Panes.IsLook(part.sharedMaterial)) TreesView.LightUp(properties, sky, lamp);
                else if ((part.sharedMaterial != pieceLook || !pieceLook) && !pieces.Painted(part.sharedMaterial)) part.sharedMaterial = colours;
                part.shadowCastingMode = ShadowCastingMode.Off;
                part.SetPropertyBlock(properties);
            }
        }

        public void Burst(Cell at, Block block, int count)
        {
            if (Blocks.IsSapling(block)) block = TreesView.LeavesOf(Trees.KindOf(block));
            if (block == Block.Glazing || Glazing.IsItem(block)) block = Block.Crystal;
            if (block == Block.Sapling || block == Block.Crop || Crops.IsItem(block) || block == Block.Air) block = Block.Leaves;
            // Dust of a wall is lit from where the wall is open.
            int sky = run.Light.Sky(at), lamp = run.Light.Lamp(at);
            if (Blocks.IsOpaque(run.World.Get(at)))
                foreach (Cell side in Cell.Neighbours) (sky, lamp) = (Mathf.Max(sky, run.Light.Sky(at + side)), Mathf.Max(lamp, run.Light.Lamp(at + side)));
            debrisProperties.SetVector(LocalId, new Vector4(sky / 15f, lamp / 15f, 0f, 0f));
            debris.GetComponent<ParticleSystemRenderer>().SetPropertyBlock(debrisProperties);
            Color32 colour = tileColours[Blocks.HasStuff(Blocks.Base(block)) ? Stuffs.Info(Blocks.StuffOf(block) == Stuff.None ? Stuff.Oak : Blocks.StuffOf(block)).Side : (int)block];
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

        /// <summary>A glowing drop in flight, for this frame only.</summary>
        public void DrawGlob(Vector3 at, float size) => DrawFlying(cube, at, size);

        /// <summary>A hot rock in flight; when it drops from the roof, its place on the floor is marked.</summary>
        public void DrawRock(Vector3 at, bool falls)
        {
            DrawFlying(rock, at, 0.55f);
            if (!falls) return;
            var floor = new Cell(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y), Mathf.FloorToInt(at.z));
            while (floor.Y > 0 && !run.World.IsSolid(floor)) floor = floor.Down;
            DrawCrack(floor, 5, new Color(1f, 0.35f, 0.1f, 0.95f));
        }

        /// <summary>What a golem throws: a rough boulder with some moss on it.</summary>
        public void DrawBoulder(Vector3 at)
        {
            var parameters = new RenderParams(colours) { matProps = globProperties };
            Matrix4x4 whole = Matrix4x4.TRS(at, Quaternion.Euler(Time.time * 300f, Time.time * 200f, 0f), Vector3.one * 0.5f);
            void Lump(Mesh shape, float x, float y, float z, float wide, float high, float deep) =>
                Graphics.RenderMesh(parameters, shape, 0, whole * Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.identity, new Vector3(wide, high, deep)));
            Lump(stone, 0f, 0f, 0f, 0.8f, 0.8f, 0.8f);
            Lump(stone, 0.12f, -0.08f, 0.1f, 0.86f, 0.5f, 0.62f);
            Lump(stone, -0.1f, 0.06f, -0.12f, 0.56f, 0.9f, 0.6f);
            Lump(stone, -0.06f, -0.14f, 0.06f, 0.6f, 0.42f, 0.98f);
            Lump(moss, 0.16f, 0.38f, 0.14f, 0.4f, 0.12f, 0.36f);
        }

        /// <summary>A lump of ice or a splinter of crystal in flight.</summary>
        public void DrawShard(Vector3 at, bool frost) => DrawFlying(frost ? ice : gem, at, frost ? 0.24f : 0.15f);

        /// <summary>A tongue from a mouth to whom it has caught, thicker at the end.</summary>
        public void DrawTongue(Vector3 from, Vector3 to, float part)
        {
            to = Vector3.Lerp(from, to, part);
            Vector3 along = to - from;
            if (along.sqrMagnitude < 0.01f) return;
            var parameters = new RenderParams(colours) { matProps = globProperties };
            Quaternion way = Quaternion.LookRotation(along);
            Graphics.RenderMesh(parameters, flesh, 0, Matrix4x4.TRS((from + to) / 2f, way, new Vector3(0.09f, 0.07f, along.magnitude)));
            Graphics.RenderMesh(parameters, flesh, 0, Matrix4x4.TRS(to, way, Vector3.one * 0.2f));
        }

        float sporesOwed, flamesOwed, flash;
        Vector3 flashAt;

        /// <summary>Fire and smoke from the mouth of a gun, and light all around for a moment.</summary>
        public void Flash(Vector3 at, Vector3 way, float much)
        {
            (flash, flashAt) = (0.07f, at + way * 0.5f);
            for (int i = 0; i < 5; i++)
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = at + way * (0.05f + 0.07f * i * much) + Random.insideUnitSphere * 0.03f,
                    velocity = way * 1.5f,
                    startSize = (0.24f - 0.035f * i) * Mathf.Sqrt(much),
                    startLifetime = 0.09f,
                    startColor = new Color(1f, 0.95f - 0.09f * i, 0.7f - 0.12f * i, 1f)
                }, 1);
            for (int i = 0; i < (int)(16 * much); i++)
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = at + way * Random.Range(0f, 0.12f),
                    velocity = way * Random.Range(2f, 9f) * Mathf.Sqrt(much) + Random.insideUnitSphere * 1.6f * much,
                    startSize = Random.Range(0.02f, 0.09f) * Mathf.Sqrt(much),
                    startLifetime = Random.Range(0.06f, 0.2f),
                    startColor = new Color(1f, Random.Range(0.6f, 0.92f), Random.Range(0.25f, 0.6f), 1f)
                }, 1);
            for (int i = 0; i < (int)(9 * much); i++)
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = at + way * Random.Range(0.1f, 0.4f),
                    velocity = way * Random.Range(0.4f, 1.8f) + Random.insideUnitSphere * 0.35f + Vector3.up * 0.25f,
                    startSize = Random.Range(0.08f, 0.22f) * Mathf.Sqrt(much),
                    startLifetime = Random.Range(0.5f, 1.3f),
                    startColor = new Color(0.6f, 0.58f, 0.55f, 0.16f)
                }, 1);
        }

        /// <summary>A small stroke of lightning.</summary>
        public void Zap(Vector3 at)
        {
            (flash, flashAt) = (0.06f, at);
            for (int i = 0; i < 14; i++)
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * 0.35f,
                    velocity = Random.insideUnitSphere * 4f,
                    startSize = Random.Range(0.02f, 0.07f),
                    startLifetime = Random.Range(0.08f, 0.3f),
                    startColor = new Color(Random.Range(0.45f, 0.8f), 1f, 0.95f, 1f)
                }, 1);
        }

        /// <summary>A short cold flash on something that is about to strike.</summary>
        public void Glint(Vector3 at)
        {
            (flash, flashAt) = (0.08f, at);
            for (int i = 0; i < 10; i++)
            {
                // A star of four long rays, and some dust.
                Vector3 way = i < 4 ? Quaternion.Euler(0f, 0f, i * 90f) * Vector3.up * 1.6f : Random.insideUnitSphere * 1.2f;
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = way,
                    startSize = i < 4 ? 0.1f : Random.Range(0.03f, 0.06f),
                    startLifetime = i < 4 ? 0.2f : Random.Range(0.12f, 0.28f),
                    startColor = new Color(1f, 0.96f, 0.8f, 1f)
                }, 1);
            }
        }

        /// <summary>A tongue of fire ahead, or a little smoke when there is no oil.</summary>
        public void Breathe(Vector3 at, Vector3 way, bool burns)
        {
            if (burns) (flash, flashAt) = (0.12f, at + way * 1.6f);
            for (int i = 0; i < (burns ? 24 : 2); i++)
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = at + way * Random.Range(0f, 0.3f),
                    velocity = way * Random.Range(7f, 11f) + Random.insideUnitSphere * 1.5f,
                    startSize = Random.Range(0.06f, 0.26f),
                    startLifetime = Random.Range(0.3f, 0.6f),
                    startColor = burns ? new Color(1f, Random.Range(0.3f, 0.75f), 0.1f, 0.85f) : new Color(0.5f, 0.5f, 0.5f, 0.2f)
                }, 1);
        }

        /// <summary>A cloud of glowing spores.</summary>
        public void Spores(Vector3 at, float thick, float seconds)
        {
            for (sporesOwed += seconds * 90f * thick; sporesOwed >= 1f; sporesOwed--)
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * Siege.CloudReach,
                    velocity = Random.insideUnitSphere * 0.3f + Vector3.up * 0.12f,
                    startSize = Random.Range(0.03f, 0.11f),
                    startLifetime = Random.Range(0.8f, 1.8f),
                    startColor = new Color(0.72f, Random.Range(0.35f, 0.6f), 1f, 0.75f)
                }, 1);
        }

        /// <summary>Whoever burns sees flames come up from below.</summary>
        public void Smoulder(Vector3 at, float seconds)
        {
            for (flamesOwed += seconds * 70f; flamesOwed >= 1f; flamesOwed--)
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = at + new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(-0.4f, 0.4f), Random.Range(-0.6f, 0.6f)),
                    velocity = new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(1.2f, 2.4f), Random.Range(-0.2f, 0.2f)),
                    startSize = Random.Range(0.02f, 0.07f),
                    startLifetime = Random.Range(0.3f, 0.7f),
                    startColor = new Color(1f, Random.Range(0.4f, 0.75f), 0.15f, 1f)
                }, 1);
        }

        void DrawFlying(Mesh shape, Vector3 at, float size)
        {
            var parameters = new RenderParams(colours) { matProps = globProperties };
            Graphics.RenderMesh(parameters, shape, 0, Matrix4x4.TRS(at, Quaternion.Euler(Time.time * 300f, Time.time * 200f, 0f), Vector3.one * size));
        }

        public void Draw(Vector3 lampPosition, float lampPower, Layer layer, float sun, SkyView above, float seconds, Cell? target, float progress, float fumes = 0f, IReadOnlyList<Cell> burning = null)
        {
            Vector3 eyes = Camera.main.transform.position;
            Refresh(lampPosition);
            Stream(lampPosition);
            Refine(lampPosition);
            Tend(lampPosition);
            Fluids.Draw(lampPosition, burning ?? System.Array.Empty<Cell>(), shown, Time.timeScale == 0f ? 0f : seconds);

            // In gas the flame turns blue and beats faster and faster.
            blue = Mathf.MoveTowards(blue, fumes > 0f ? 0.75f + 0.25f * fumes : 0f, seconds * 3f);
            Shader.SetGlobalVector(FlameId, Color.Lerp(PersonaWords.Flame(run.Looks[Trait.Flame], Time.time), new Color(0.2f, 0.62f, 2.3f), blue));
            float flicker = 0.94f + 0.06f * Mathf.PerlinNoise(Time.time * 6f, 0f);
            flicker *= 1f - blue * 0.45f * Mathf.PerlinNoise(Time.time * (7f + 16f * fumes), 3f);
            Shader.SetGlobalVector(LampId, new Vector4(lampPosition.x, lampPosition.y, lampPosition.z, lampPower * flicker));
            bool under = run.World.WaterOver(eyes.x, eyes.y, eyes.z) > 0f;
            Color air = under ? Murk(eyes, sun, lampPower) : Air(layer, lampPosition, sun, above);
            Lands.Draw(lampPosition, layer == Layer.Surface, above.Open, sun, above.Rain, Time.timeScale == 0f ? 0f : seconds);
            // Going under and coming up happen at once.
            fog = under != wasUnder || Lands.Snap ? air : Color.Lerp(fog, air, 1f - Mathf.Exp(-seconds * (under ? 5f : 1.2f)));
            wasUnder = under;
            things.Tick();
            pieces.Tick();
            Kindle(lampPosition, lampPower, layer, seconds);
            Shader.SetGlobalVector(FogId, new Vector4(fog.r, fog.g, fog.b, fog.a));
            Camera.main.backgroundColor = new Color(fog.r, fog.g, fog.b).gamma;

            bool tree = target.HasValue && (Blocks.IsTree(run.World.Get(target.Value)) || run.World.Get(target.Value) == Block.Sapling);
            if (tree && progress > 0f) Woods.Shake(target.Value, progress, eyes);
            Woods.Draw(eyes, Time.deltaTime);
            Sown.Draw(eyes);
            Panes.Draw(eyes);
            if (target.HasValue && progress > 0f && !tree)
                DrawCrack(target.Value, Mathf.Min(CrackStages - 1, (int)(progress * CrackStages)), new Color(0f, 0f, 0f, 0.85f));
        }

        /// <summary>Tells the shaders where the nearest flames are, and lets sparks fly from them.</summary>
        void Kindle(Vector3 from, float lampPower, Layer layer, float seconds)
        {
            if (Time.unscaledTime >= nextFires)
            {
                nextFires = Time.unscaledTime + 0.2f;
                near.Clear();
                Cell h = run.World.Hearth;
                if (run.World.HasHearth) Add(new Vector3(h.X + 0.5f, h.Y + 1.25f, h.Z + 0.5f));
                foreach (Cell c in flames) Add(new Vector3(c.X + 0.5f, c.Y + (run.World.Get(c) == Block.Brazier ? 0.9f : 0.4f), c.Z + 0.5f));
                foreach (Cell c in torches.Keys) Add(new Vector3(c.X + 0.5f, c.Y + 0.7f, c.Z + 0.5f));
                near.Sort((a, b) => a.away.CompareTo(b.away));
                for (int i = 0; i < Fires; i++) fires[i] = i < near.Count ? new Vector4(near[i].at.x, near[i].at.y, near[i].at.z, 1f) : Vector4.zero;
            }
            flash = Mathf.MoveTowards(flash, 0f, seconds);
            Vector4 kept = fires[Fires - 1];
            if (flash > 0f) fires[Fires - 1] = new Vector4(flashAt.x, flashAt.y, flashAt.z, 1f);
            Shader.SetGlobalVectorArray(FiresId, fires);
            fires[Fires - 1] = kept;
            Shader.SetGlobalFloat(FlickerId, 0.93f + 0.12f * Mathf.PerlinNoise(Time.time * 5f, 7f));

            if (Settings.Now.Beauty == Beauty.Low || Time.timeScale == 0f) return;
            int lit = Mathf.Min(near.Count, 8);
            for (sparksOwed += seconds * lit * 3f; sparksOwed >= 1f && lit > 0; sparksOwed--)
            {
                Vector3 at = near[Random.Range(0, lit)].at;
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * 0.1f,
                    velocity = new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.5f, 1.3f), Random.Range(-0.25f, 0.25f)),
                    startSize = Random.Range(0.012f, 0.028f),
                    startLifetime = Random.Range(0.5f, 1.3f),
                    startColor = new Color(1f, Random.Range(0.45f, 0.8f), 0.2f, 1f)
                }, 1);
            }
            // Dust hangs in the light of the lamp.
            if (layer == Layer.Surface || lampPower <= 0f) return;
            for (motesOwed += seconds * 14f; motesOwed >= 1f; motesOwed--)
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = from + Random.onUnitSphere * Random.Range(1f, 5f),
                    velocity = Random.insideUnitSphere * 0.12f,
                    startSize = Random.Range(0.006f, 0.014f),
                    startLifetime = Random.Range(2f, 5f),
                    startColor = new Color(0.75f, 0.62f, 0.45f, 0.4f)
                }, 1);

            void Add(Vector3 at)
            {
                float away = (at - from).sqrMagnitude;
                if (away < 40f * 40f) near.Add((away, at));
            }
        }

        /// <summary>What one sees through under water: thick and green-blue, lighter under the sky.</summary>
        Color Murk(Vector3 at, float sun, float lamp)
        {
            var c = new Cell(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y), Mathf.FloorToInt(at.z));
            float light = 0.012f + 0.5f * Mathf.Pow(run.Light.Sky(c) / 15f, 2f) * sun + 0.12f * Mathf.Pow(run.Light.Lamp(c) / 15f, 2f) + 0.02f * lamp;
            return new Color(0.16f * light, 0.62f * light, 0.78f * light, 0.17f);
        }

        // Linear colour and density: open sky, then ever thicker air.
        Color Air(Layer layer, Vector3 at, float sun, SkyView above)
        {
            if (layer != Layer.Surface && Lands.Air is Color living) return living;
            switch (layer)
            {
                case Layer.Surface:
                    // Caves inside a hill are dark even though they are high up.
                    int sky = run.Light.Sky(new Cell(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y), Mathf.FloorToInt(at.z)));
                    Color day = Color.Lerp(new Color(0.010f, 0.018f, 0.045f, 0.018f), new Color(0.36f, 0.55f, 0.75f, 0.0105f), sun);
                    // The haze hides where the land ends, wherever that is.
                    if (!run.World.Endless) day.a *= UsualSight / Settings.Now.Sight;
                    else day.a *= Mathf.Lerp(0.36f, 0.23f, sun);
                    float light = Mathf.Lerp(0.05f, 1f, (sun - 0.16f) / 0.84f);
                    day = Color.Lerp(day, new Color(0.17f * light, 0.21f * light, 0.26f * light + 0.006f, 0.019f), above.Rain);
                    day = Color.Lerp(day, new Color(0.40f * light + 0.004f, 0.45f * light + 0.006f, 0.49f * light + 0.01f, 0.065f), above.Mist);
                    return Color.Lerp(Air(Layer.Roots, at, sun, above), day, Mathf.Clamp01(sky / 9f));
                case Layer.Roots: return new Color(0.012f, 0.010f, 0.008f, 0.035f);
                case Layer.Stone: return new Color(0.008f, 0.010f, 0.014f, 0.04f);
                case Layer.Crystal: return new Color(0.006f, 0.018f, 0.028f, 0.045f);
                default: return new Color(0.045f, 0.012f, 0.006f, 0.05f);
            }
        }

        /// <summary>The skin of one block, for cracks to lie on. Kept until the ground changes.</summary>
        Mesh Shell(Cell cell)
        {
            if (cracked.TryGetValue(cell, out Mesh shell)) return shell;
            Mesher.BuildOne(run.World, run.Light, cell, data);
            var vertices = new List<Vector3>();
            var coordinates = new List<Vector2>();
            for (int i = 0; i < data.VertexCount; i++)
            {
                var outward = new Vector3(data.Normals[i * 3], data.Normals[i * 3 + 1], data.Normals[i * 3 + 2]);
                vertices.Add(new Vector3(data.Positions[i * 3], data.Positions[i * 3 + 1], data.Positions[i * 3 + 2]) + outward * 0.003f);
                coordinates.Add(new Vector2(data.Uvs[i * 2], data.Uvs[i * 2 + 1]));
            }
            shell = new Mesh { name = "Cracks" };
            shell.SetVertices(vertices);
            shell.SetUVs(0, coordinates);
            shell.SetTriangles(data.Triangles, 0);
            shell.RecalculateBounds();
            return cracked[cell] = shell;
        }

        void DropShells()
        {
            foreach (Mesh shell in cracked.Values) Destroy(shell);
            cracked.Clear();
        }

        void DrawCrack(Cell cell, int stage, Color tint)
        {
            crackProperties.Clear();
            crackProperties.SetFloat(StageId, stage);
            crackProperties.SetColor(TintId, tint);
            var parameters = new RenderParams(cracks) { matProps = crackProperties };
            Graphics.RenderMesh(parameters, Shell(cell), 0, Matrix4x4.Translate(new Vector3(cell.X, cell.Y, cell.Z)));
        }

        void AverageTiles(Color32[] result, Texture2D[] sheets)
        {
            AverageTiles(result, 0, sheets[0]);
            AverageTiles(result, Grid * Grid, sheets[1]);
            if (sculpted)
            {
                for (int tile = 1; tile < Mesher.SolidTiles; tile++) result[tile] = result[Sculpted.Whole(tile)];
            }
            // Their numbers are used by blocks too, so they are kept apart.
            var solid = new Color32[TilesAtMost];
            for (int i = 2; i < sheets.Length / 2; i++) AverageTiles(solid, Mesher.SolidTiles + (i - 2) * Grid * Grid, sheets[i]);
            foreach (SolidModel model in Solids.Models)
                if (Mesher.Only(model) && model.Block != Block.Cube || sculpted && model.Block != Block.Cube && model.Block != Block.Grass) result[(int)model.Block] = solid[Mesher.SolidTiles + (model.Picture >> 2)];
            if (!sculpted) for (int i = 0; i < 3; i++) result[(int)Block.RedLeaves + i] = result[Mesher.LeafTiles + i];
            result[(int)Block.Bush] = result[(int)Block.BerryBush] = result[(int)Block.Leaves];
            result[(int)Block.Pump] = new Color32(150, 108, 66, 255);
            for (Block block = Block.Door; block <= Block.Hatch + 1; block++) result[(int)block] = new Color32(128, 90, 56, 255);
            for (Block block = Block.Lever; block <= Block.FoePlate; block++) result[(int)block] = new Color32(126, 131, 139, 255);
            result[(int)Block.Cord] = new Color32(176, 112, 66, 255);
            result[(int)Block.Rail] = new Color32(116, 108, 102, 255);
            result[(int)Block.Mushroom] = new Color32(80, 184, 196, 255);
        }

        static void AverageTiles(Color32[] result, int first, Texture2D atlas)
        {
            // The atlas is not readable in a build, so shrink it on the GPU: one pixel per tile.
            int rows = atlas.height * Grid / atlas.width;
            RenderTexture small = RenderTexture.GetTemporary(Grid * 4, rows * 4, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture before = RenderTexture.active;
            Graphics.Blit(atlas, small);
            RenderTexture.active = small;
            var read = new Texture2D(Grid * 4, rows * 4, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, Grid * 4, rows * 4), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(small);
            Color32[] pixels = read.GetPixels32();
            Destroy(read);
            for (int tile = 0; tile < rows * Grid && first + tile < result.Length; tile++)
            {
                Color sum = Color.clear;
                for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                    sum += pixels[(tile / Grid * 4 + y) * Grid * 4 + tile % Grid * 4 + x];
                sum /= 16f;
                sum.a = 1f;
                result[first + tile] = sum;
            }
        }

        static Mesh MakeCube(Color32 colour)
        {
            var one = new World(3, 3, 3);
            one.Set(new Cell(1, 1, 1), Block.Stone);
            var shape = new MeshData();
            Mesher.Build(one, new LightMap(one), new Cell(0, 0, 0), shape);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            for (int i = 0; i < shape.VertexCount; i++)
            {
                vertices.Add(new Vector3(shape.Positions[i * 3], shape.Positions[i * 3 + 1], shape.Positions[i * 3 + 2]) - Vector3.one * 1.5f);
                normals.Add(new Vector3(shape.Normals[i * 3], shape.Normals[i * 3 + 1], shape.Normals[i * 3 + 2]));
            }
            // Without a place in the picture of skins it shows its plain colour.
            var mesh = new Mesh { name = "Cube" };
            mesh.SetVertices(vertices);
            // Globs take their colour from here.
            var colours = new List<Color32>();
            for (int i = 0; i < vertices.Count; i++) colours.Add(colour);
            mesh.SetColors(colours);
            mesh.SetTriangles(shape.Triangles, 0);
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();
            return mesh;
        }

        ParticleSystem MakeSparks()
        {
            var holder = new GameObject("Sparks");
            holder.transform.SetParent(transform, false);
            var system = holder.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = SparksAtMost;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0f)));
            var look = holder.GetComponent<ParticleSystemRenderer>();
            look.sharedMaterial = sparkLook;
            look.applyActiveColorSpace = false;
            look.shadowCastingMode = ShadowCastingMode.Off;
            return system;
        }

        /// <summary>Soft squares that grow, lean with the wind and go.</summary>
        ParticleSystem MakeSmoke()
        {
            ParticleSystem system = MakeSparks();
            system.gameObject.name = "Smoke";
            ParticleSystem.MainModule main = system.main;
            main.maxParticles = 700;
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(1f, 1f)));
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            var gone = new Gradient();
            gone.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fade.color = gone;
            ParticleSystem.RotationOverLifetimeModule turn = system.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            return system;
        }

        /// <summary>One puff out of a chimney. The lighter one is of wood, the dark one of oil and coal.</summary>
        public void Puff(Vector3 at, bool dark, float daylight)
        {
            float shade = (dark ? Random.Range(0.16f, 0.26f) : Random.Range(0.62f, 0.76f)) * Mathf.Lerp(0.18f, 1f, daylight);
            smoke.Emit(new ParticleSystem.EmitParams
            {
                position = at + new Vector3(Random.Range(-0.18f, 0.18f), 0f, Random.Range(-0.18f, 0.18f)),
                velocity = new Vector3(0.45f + Random.Range(-0.12f, 0.12f), Random.Range(0.9f, 1.3f), 0.2f + Random.Range(-0.12f, 0.12f)),
                startSize = Random.Range(0.9f, 1.6f) * (dark ? 1.25f : 1f),
                rotation = Random.Range(0f, 90f),
                startLifetime = Random.Range(3.5f, 6f),
                startColor = new Color(shade, shade * 0.97f, shade * 0.94f, dark ? 0.55f : 0.36f)
            }, 1);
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
            // Its colours are multiplied by those of the mesh.
            look.mesh = MakeCube(new Color32(255, 255, 255, 255));
            look.sharedMaterial = colours;
            // The shader converts vertex colours itself.
            look.applyActiveColorSpace = false;
            look.shadowCastingMode = ShadowCastingMode.Off;
            return system;
        }
    }
}
