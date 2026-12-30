using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>What is over the land: the sun, the moon, stars and rain. Clouds and fog come and go smoothly.</summary>
    public sealed class SkyView : MonoBehaviour
    {
        const float Far = 235f, DropSpeed = 22f, DropsPerSecond = 520f, RainAround = 13f, RainAbove = 9f, FlakeSpeed = 2.6f, FlakesPerSecond = 260f;
        static readonly int WayId = Shader.PropertyToID("_GlubinaSunWay"), ColourId = Shader.PropertyToID("_GlubinaSunColour");
        static readonly int SkyLightId = Shader.PropertyToID("_GlubinaSkyLight"), HazeId = Shader.PropertyToID("_GlubinaHaze");
        static readonly int OpenId = Shader.PropertyToID("_Open"), TopId = Shader.PropertyToID("_GlubinaTop");
        static readonly int LitId = Shader.PropertyToID("_GlubinaCloudLit"), DarkId = Shader.PropertyToID("_GlubinaCloudDark");
        static readonly int CloudsId = Shader.PropertyToID("_GlubinaClouds"), CloudMapId = Shader.PropertyToID("_GlubinaCloudMap"), WetId = Shader.PropertyToID("_GlubinaWet");
        const int MapSize = 256;
        const float CloudBlock = 10f;
        static readonly int TintId = Shader.PropertyToID("_Tint");

        Run run;
        Siege siege;
        /// <summary>How much further away than usual the sky hangs: behind the mountains of an endless land.</summary>
        float wide = 1f;
        Material paint, wet, dome, clouds;
        Light lamp;
        MaterialPropertyBlock tint;
        Mesh sun, moon, stars, ball;
        ParticleSystem rain, snow;
        float drops, drift;
        Texture2D cloudMap;
        Shafts shafts;
        bool begun;

        /// <summary>0 dry, 1 raining.</summary>
        public float Rain { get; private set; }
        public float Snow { get; private set; }
        float Falling => Mathf.Max(Rain, Snow);
        /// <summary>How wet the open land is. It dries slowly.</summary>
        public float Wet { get; private set; }
        /// <summary>0 clear air, 1 thick fog.</summary>
        public float Mist { get; private set; }
        /// <summary>How much of the sky is seen from where the eyes are.</summary>
        public float Open { get; private set; }
        public int Drops => rain.particleCount;

        public void Show(Run newRun, Siege newSiege)
        {
            run = newRun;
            siege = newSiege;
            if (run.World.Endless) wide = 6.5f;
            var shader = Art.Load<Shader>("Shaders/Sky");
            paint = new Material(shader);
            wet = new Material(shader) { renderQueue = 3100 };
            // The sun hangs between the blue and the clouds.
            var sky = Art.Load<Shader>("Shaders/Dome");
            dome = new Material(sky) { renderQueue = 2990 };
            clouds = new Material(sky) { renderQueue = 3010 };
            clouds.SetFloat("_Clouds", 1f);
            ball = Ball();
            cloudMap = CloudMap();
            Shader.SetGlobalTexture(CloudMapId, cloudMap);
            shafts = new Shafts();
            lamp = new GameObject("Sun").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.type = LightType.Directional;
            lamp.shadowBias = 0.02f;
            lamp.shadowNormalBias = 0.4f;
            tint = new MaterialPropertyBlock();
            sun = Squares("Sun", (0f, 0f, 30f, new Color32(255, 226, 150, 90)), (0f, 0f, 22f, new Color32(255, 244, 205, 255)));
            moon = Squares("Moon", (0f, 0f, 24f, new Color32(170, 190, 230, 45)), (0f, 0f, 17f, new Color32(214, 222, 238, 255)),
                (-3.4f, 3f, 4.4f, new Color32(176, 186, 210, 255)), (3.8f, -1.4f, 3f, new Color32(182, 192, 214, 255)), (-1.6f, -4.6f, 2.6f, new Color32(182, 192, 214, 255)));
            stars = Stars();
            rain = MakeRain(false);
            snow = MakeRain(true);
        }

        void OnDestroy()
        {
            Destroy(paint);
            Destroy(wet);
            Destroy(dome);
            Destroy(clouds);
            Destroy(ball);
            Destroy(cloudMap);
            shafts?.Drop();
            Destroy(sun);
            Destroy(moon);
            Destroy(stars);
        }

        public void Draw(Vector3 eye, Layer layer, float seconds)
        {
            Weather now = siege.Weather;
            float step = begun ? seconds * 0.2f : 1f;
            Wet = begun ? Mathf.MoveTowards(Wet, now == Weather.Rain ? 1f : 0f, seconds * (now == Weather.Rain ? 0.09f : 0.018f)) : now == Weather.Rain ? 1f : 0f;
            begun = true;
            drift += seconds * 1.8f;
            float over = run.World.WaterOver(eye.x, eye.y, eye.z);
            Shader.SetGlobalVector(WetId, new Vector4(Wet, over > 0f ? eye.y + over : -1000f, 0f, 0f));
            Rain = Mathf.MoveTowards(Rain, now == Weather.Rain ? 1f : 0f, step);
            Snow = Mathf.MoveTowards(Snow, now == Weather.Snow ? 1f : 0f, step);
            Mist = Mathf.MoveTowards(Mist, now == Weather.Fog ? 1f : 0f, step);
            var here = new Cell(Mathf.FloorToInt(eye.x), Mathf.FloorToInt(eye.y), Mathf.FloorToInt(eye.z));
            bool above = layer == Layer.Surface;
            Open = above ? Mathf.Clamp01(run.Light.Sky(here) / 9f) : 0f;

            float clear = (1f - Falling) * (1f - Mist) * Open;
            float hour = siege.Clock / Siege.DayLength % 1f, dark = (1f - siege.Sun) / 0.84f;
            Shine(layer, hour, 1f - dark);
            if (Open > 0.01f)
            {
                Matrix4x4 around = Matrix4x4.TRS(eye, Quaternion.identity, Vector3.one * ((Far + 12f) * wide));
                var bounds = new Bounds(eye, Vector3.one * (Far * wide * 3f));
                Graphics.RenderMesh(new RenderParams(dome) { worldBounds = bounds }, ball, 0, around);
                Graphics.RenderMesh(new RenderParams(clouds) { worldBounds = bounds }, ball, 0, around);
            }
            if (clear > 0.01f)
            {
                Hang(stars, eye, Quaternion.Euler(0f, 0f, (siege.Attacked ? 0.8f : hour) * 40f), clear * dark);
                if (!siege.Attacked) Cross(sun, eye, hour / 0.68f, clear, 2.2f);
                Cross(moon, eye, siege.Attacked ? 0.42f : (hour - 0.6f) / 0.42f, clear * dark, 1.4f);
            }
            Pour(eye, seconds);
        }

        /// <summary>Something that rises on one side at 0 and sets on the other at 1.</summary>
        void Cross(Mesh what, Vector3 eye, float way, float strength, float shine = 1f)
        {
            if (way <= 0f || way >= 1f) return;
            Vector3 along = Along(way);
            strength *= Risen(way);
            Hang(what, eye + along * (Far * wide), Quaternion.LookRotation(along), strength, shine);
        }

        /// <summary>Leans aside, so that it never stands right overhead, and stays a little above the land.</summary>
        static Vector3 Along(float way)
        {
            float angle = Mathf.Lerp(16f, 164f, way) * Mathf.Deg2Rad;
            return Quaternion.Euler(28f, 0f, 0f) * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        }

        static float Risen(float way) => Mathf.Clamp01(Mathf.Min(way, 1f - way) * 14f);

        /// <summary>Lights the land: by the sun or the moon with shadows, and softly by the whole sky.</summary>
        void Shine(Layer layer, float hour, float day)
        {
            float sunWay = hour / 0.68f, moonWay = siege.Attacked ? 0.42f : (hour - 0.6f) / 0.42f;
            bool bySun = !siege.Attacked && sunWay < 1f && day > 0.12f;
            float way = Mathf.Clamp01(bySun ? sunWay : moonWay);
            Vector3 along = Along(way);
            float thin = (1f - 0.9f * Falling) * (1f - 0.94f * Mist), high = Mathf.Clamp01(along.y * 1.5f - 0.3f);
            // The morning is at its brightest already; the evening goes out together with the sun.
            Color direct = bySun
                ? Color.Lerp(new Color(1.75f, 0.92f, 0.42f), new Color(1.72f, 1.52f, 1.2f), high) * Mathf.Clamp01((day - 0.12f) * 1.6f)
                : new Color(0.13f, 0.19f, 0.33f) * (Mathf.Clamp01(1f - day * 8f) * Risen(way));
            direct *= thin;
            Color wide = Color.Lerp(new Color(0.045f, 0.07f, 0.13f), new Color(0.42f, 0.54f, 0.72f), day);
            wide = Color.Lerp(wide, Color.Lerp(new Color(0.04f, 0.055f, 0.085f), new Color(0.42f, 0.47f, 0.54f), day), Mathf.Max(Falling, Mist));
            bool any = layer == Layer.Surface && direct.maxColorComponent > 0.004f;

            lamp.enabled = any;
            lamp.shadows = Settings.Now.Beauty == Beauty.Low ? LightShadows.None : LightShadows.Soft;
            lamp.transform.rotation = Quaternion.LookRotation(-along);
            Shader.SetGlobalVector(WayId, along);
            Shader.SetGlobalVector(ColourId, new Vector4(direct.r, direct.g, direct.b, any ? 1f : 0f));
            Shader.SetGlobalVector(SkyLightId, wide);
            Shader.SetGlobalVector(HazeId, direct * ((bySun ? Mathf.Lerp(0.42f, 0.1f, high) : 0.12f) * Open));

            float grey = Mathf.Max(Falling, Mist);
            Color top = Color.Lerp(new Color(0.003f, 0.006f, 0.02f), new Color(0.055f, 0.19f, 0.52f), day);
            top = Color.Lerp(top, Color.Lerp(new Color(0.006f, 0.008f, 0.013f), new Color(0.13f, 0.16f, 0.2f), day), grey);
            Shader.SetGlobalVector(TopId, new Vector4(top.r, top.g, top.b, 1f - Mist));
            // In fog there is no sky, only the colour of the air behind everything.
            dome.SetFloat(OpenId, Open * (1f - Mist));
            clouds.SetFloat(OpenId, Open * (1f - Mist));
            float tile = MapSize * CloudBlock, height = run.World.Endless ? Land.Highest + 32f : Generator.Ground(run.World) + 90f;
            Shader.SetGlobalVector(CloudsId, new Vector4(drift % tile, drift * 0.55f % tile, height, 1f - Mathf.Lerp(0.36f, 0.86f, Falling)));
            Color lit = Color.Lerp(direct * 0.62f + wide * 0.85f, wide * 0.6f, grey), shaded = Color.Lerp(direct * 0.08f + wide * 0.56f, wide * 0.26f, grey);
            Shader.SetGlobalVector(LitId, new Vector4(lit.r, lit.g, lit.b, 0.62f * (1f - grey)));
            Shader.SetGlobalVector(DarkId, shaded);
            // Low light and damp air show the rays best.
            shafts.Strength = any ? Open * (1f - Mist) * (bySun ? Mathf.Lerp(1f, 0.5f, high) : 0.8f) * (1f + 0.5f * Wet) : 0f;
        }

        void Hang(Mesh what, Vector3 at, Quaternion turn, float strength, float shine = 1f)
        {
            tint.SetColor(TintId, new Color(shine, shine, shine, strength));
            Graphics.RenderMesh(new RenderParams(paint) { matProps = tint, worldBounds = new Bounds(at, Vector3.one * (Far * wide * 3f)) }, what, 0, Matrix4x4.TRS(at, turn, Vector3.one * wide));
        }

        void Pour(Vector3 eye, float seconds)
        {
            if (Falling <= 0f || seconds <= 0f || eye.y < Generator.Ground(run.World) - 20) return;
            float light = Mathf.Lerp(0.05f, 1f, siege.Sun);
            wet.SetColor(TintId, new Color(light, light, light, 1f));
            for (drops += (Snow > Rain ? FlakesPerSecond : DropsPerSecond) * Falling * seconds; drops >= 1f; drops--)
            {
                Vector2 aside = Random.insideUnitCircle * RainAround;
                // A drop right before the eyes looks like a bar.
                if (aside.sqrMagnitude < 5f) continue;
                var from = new Vector3(eye.x + aside.x, eye.y + RainAbove + Random.value * 3f, eye.z + aside.y);
                var cell = new Cell(Mathf.FloorToInt(from.x), Mathf.FloorToInt(from.y), Mathf.FloorToInt(from.z));
                if (run.Light.Sky(cell) < LightMap.Max) continue;
                // Falls exactly to the first block below, so it is dry under a roof.
                int down = 0;
                while (down < 30 && !run.World.IsSolid(cell.Down))
                {
                    cell = cell.Down;
                    down++;
                }
                if (Snow > Rain)
                {
                    // Flakes sink slowly and drift.
                    var drift = new Vector3(Mathf.Sin(Time.time * 0.6f + from.x) * 0.5f + 0.3f, -FlakeSpeed * (0.7f + Random.value * 0.6f), Mathf.Cos(Time.time * 0.5f + from.z) * 0.5f);
                    snow.Emit(new ParticleSystem.EmitParams { position = from, velocity = drift, startLifetime = Mathf.Max(0.05f, (from.y - cell.Y) / -drift.y), startSize = 0.03f + Random.value * 0.035f }, 1);
                }
                else rain.Emit(new ParticleSystem.EmitParams { position = from, velocity = Vector3.down * DropSpeed, startLifetime = Mathf.Max(0.02f, (from.y - cell.Y) / DropSpeed) }, 1);
            }
        }

        static Mesh Squares(string title, params (float x, float y, float size, Color32 colour)[] squares)
        {
            var points = new List<Vector3>();
            var colours = new List<Color32>();
            foreach (var (x, y, size, colour) in squares) Square(points, colours, new Vector3(x, y, -points.Count * 0.05f), Vector3.right, Vector3.up, size, colour);
            return Build(title, points, colours);
        }

        static Mesh Stars()
        {
            var luck = new System.Random(7);
            var points = new List<Vector3>();
            var colours = new List<Color32>();
            for (int i = 0; i < 420; i++)
            {
                float height = (float)luck.NextDouble() * 1.1f - 0.1f, turn = (float)luck.NextDouble() * Mathf.PI * 2f, flat = Mathf.Sqrt(1f - height * height);
                Quaternion look = Quaternion.LookRotation(new Vector3(Mathf.Cos(turn) * flat, height, Mathf.Sin(turn) * flat));
                byte light = (byte)luck.Next(110, 255);
                Square(points, colours, look * Vector3.forward * (Far + 5f), look * Vector3.right, look * Vector3.up, 0.6f + 0.9f * (float)luck.NextDouble() * light / 255f, new Color32(light, light, 255, light));
            }
            return Build("Stars", points, colours);
        }

        static void Square(List<Vector3> points, List<Color32> colours, Vector3 middle, Vector3 right, Vector3 up, float size, Color32 colour)
        {
            float half = size / 2f;
            points.Add(middle - right * half - up * half);
            points.Add(middle - right * half + up * half);
            points.Add(middle + right * half + up * half);
            points.Add(middle + right * half - up * half);
            for (int i = 0; i < 4; i++) colours.Add(colour);
        }

        static Mesh Build(string title, List<Vector3> points, List<Color32> colours)
        {
            var corners = new int[points.Count];
            for (int i = 0; i < corners.Length; i++) corners[i] = i;
            var mesh = new Mesh { name = title };
            mesh.SetVertices(points);
            mesh.SetColors(colours);
            mesh.SetIndices(corners, MeshTopology.Quads, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// How thick the clouds are over each square. The map repeats without a seam, and each value is as frequent as any other,
        /// so a cover of a third really covers a third of the sky.
        /// </summary>
        static Texture2D CloudMap()
        {
            var luck = new System.Random(11);
            var thick = new float[MapSize * MapSize];
            foreach (var (cells, weight) in new[] { (12, 1f), (26, 0.62f), (54, 0.3f), (128, 0.12f) })
            {
                var knots = new float[cells * cells];
                for (int i = 0; i < knots.Length; i++) knots[i] = (float)luck.NextDouble() * weight;
                for (int y = 0; y < MapSize; y++)
                for (int x = 0; x < MapSize; x++)
                {
                    float px = (float)x * cells / MapSize, py = (float)y * cells / MapSize;
                    int ix = (int)px, iy = (int)py, jx = (ix + 1) % cells, jy = (iy + 1) % cells;
                    float fx = Mathf.SmoothStep(0f, 1f, px - ix), fy = Mathf.SmoothStep(0f, 1f, py - iy);
                    thick[y * MapSize + x] += Mathf.Lerp(Mathf.Lerp(knots[iy * cells + ix], knots[iy * cells + jx], fx), Mathf.Lerp(knots[jy * cells + ix], knots[jy * cells + jx], fx), fy);
                }
            }
            var order = new int[thick.Length];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            System.Array.Sort(thick, order);
            var values = new byte[thick.Length];
            for (int i = 0; i < order.Length; i++) values[order[i]] = (byte)(i * 256L / order.Length);
            var map = new Texture2D(MapSize, MapSize, TextureFormat.R8, false, true) { name = "Clouds", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            map.SetPixelData(values, 0);
            map.Apply(false, true);
            return map;
        }

        static Mesh Ball()
        {
            const int around = 32, rows = 16;
            var points = new List<Vector3>();
            var corners = new List<int>();
            for (int y = 0; y <= rows; y++)
            for (int x = 0; x <= around; x++)
            {
                float up = Mathf.PI * (y / (float)rows - 0.5f), turn = 2f * Mathf.PI * x / around;
                points.Add(new Vector3(Mathf.Cos(up) * Mathf.Cos(turn), Mathf.Sin(up), Mathf.Cos(up) * Mathf.Sin(turn)));
                if (y == rows || x == around) continue;
                int at = y * (around + 1) + x;
                corners.AddRange(new[] { at, at + around + 1, at + 1, at + 1, at + around + 1, at + around + 2 });
            }
            var mesh = new Mesh { name = "Sky" };
            mesh.SetVertices(points);
            mesh.SetTriangles(corners, 0);
            return mesh;
        }

        ParticleSystem MakeRain(bool flakes)
        {
            var holder = new GameObject(flakes ? "Snow" : "Rain");
            holder.transform.SetParent(transform, false);
            var system = holder.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            main.maxParticles = flakes ? 2600 : 1500;
            main.startSize = 0.028f;
            main.startColor = flakes ? new Color(1f, 1f, 1f, 0.9f) : new Color(0.72f, 0.8f, 0.92f, 0.5f);
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            var look = holder.GetComponent<ParticleSystemRenderer>();
            look.renderMode = flakes ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.Stretch;
            look.lengthScale = 24f;
            look.velocityScale = 0f;
            look.sharedMaterial = wet;
            // The shader converts vertex colours itself.
            look.applyActiveColorSpace = false;
            look.shadowCastingMode = ShadowCastingMode.Off;
            return system;
        }
    }
}
