using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>What is over the land: the sun, the moon, stars and rain. Clouds and fog come and go smoothly.</summary>
    public sealed class SkyView : MonoBehaviour
    {
        const float Far = 235f, DropSpeed = 22f, DropsPerSecond = 520f, RainAround = 13f, RainAbove = 9f;
        static readonly int TintId = Shader.PropertyToID("_Tint");

        Run run;
        Siege siege;
        Material paint, wet;
        MaterialPropertyBlock tint;
        Mesh sun, moon, stars;
        ParticleSystem rain;
        float drops;
        bool begun;

        /// <summary>0 dry, 1 raining.</summary>
        public float Rain { get; private set; }
        /// <summary>0 clear air, 1 thick fog.</summary>
        public float Mist { get; private set; }
        /// <summary>How much of the sky is seen from where the eyes are.</summary>
        public float Open { get; private set; }
        public int Drops => rain.particleCount;

        public void Show(Run newRun, Siege newSiege)
        {
            run = newRun;
            siege = newSiege;
            var shader = Art.Load<Shader>("Shaders/Sky");
            paint = new Material(shader);
            wet = new Material(shader);
            tint = new MaterialPropertyBlock();
            sun = Squares("Sun", (0f, 0f, 30f, new Color32(255, 226, 150, 90)), (0f, 0f, 22f, new Color32(255, 244, 205, 255)));
            moon = Squares("Moon", (0f, 0f, 24f, new Color32(170, 190, 230, 45)), (0f, 0f, 17f, new Color32(214, 222, 238, 255)),
                (-3.4f, 3f, 4.4f, new Color32(176, 186, 210, 255)), (3.8f, -1.4f, 3f, new Color32(182, 192, 214, 255)), (-1.6f, -4.6f, 2.6f, new Color32(182, 192, 214, 255)));
            stars = Stars();
            rain = MakeRain();
        }

        void OnDestroy()
        {
            Destroy(paint);
            Destroy(wet);
            Destroy(sun);
            Destroy(moon);
            Destroy(stars);
        }

        public void Draw(Vector3 eye, float seconds)
        {
            Weather now = siege.Weather;
            float step = begun ? seconds * 0.2f : 1f;
            begun = true;
            Rain = Mathf.MoveTowards(Rain, now == Weather.Rain ? 1f : 0f, step);
            Mist = Mathf.MoveTowards(Mist, now == Weather.Fog ? 1f : 0f, step);
            var here = new Cell(Mathf.FloorToInt(eye.x), Mathf.FloorToInt(eye.y), Mathf.FloorToInt(eye.z));
            bool above = Generator.LayerAt(run.World, here.Y) == Layer.Surface;
            Open = above ? Mathf.Clamp01(run.Light.Sky(here) / 9f) : 0f;

            float clear = (1f - Rain) * (1f - Mist) * Open;
            if (clear > 0.01f)
            {
                float hour = siege.Clock / Siege.DayLength % 1f, dark = (1f - siege.Sun) / 0.84f;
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
            // Leans aside, so that it never stands right overhead.
            Vector3 along = Quaternion.Euler(28f, 0f, 0f) * new Vector3(Mathf.Cos(way * Mathf.PI), Mathf.Sin(way * Mathf.PI), 0f);
            Hang(what, eye + along * Far, Quaternion.LookRotation(along), strength, shine);
        }

        void Hang(Mesh what, Vector3 at, Quaternion turn, float strength, float shine = 1f)
        {
            tint.SetColor(TintId, new Color(shine, shine, shine, strength));
            Graphics.RenderMesh(new RenderParams(paint) { matProps = tint, worldBounds = new Bounds(at, Vector3.one * Far * 3f) }, what, 0, Matrix4x4.TRS(at, turn, Vector3.one));
        }

        void Pour(Vector3 eye, float seconds)
        {
            if (Rain <= 0f || seconds <= 0f || eye.y < Generator.Ground(run.World) - 20) return;
            float light = Mathf.Lerp(0.05f, 1f, siege.Sun);
            wet.SetColor(TintId, new Color(light, light, light, 1f));
            for (drops += DropsPerSecond * Rain * seconds; drops >= 1f; drops--)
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
                rain.Emit(new ParticleSystem.EmitParams { position = from, velocity = Vector3.down * DropSpeed, startLifetime = Mathf.Max(0.02f, (from.y - cell.Y) / DropSpeed) }, 1);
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

        ParticleSystem MakeRain()
        {
            var holder = new GameObject("Rain");
            holder.transform.SetParent(transform, false);
            var system = holder.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            main.maxParticles = 1500;
            main.startSize = 0.028f;
            main.startColor = new Color(0.72f, 0.8f, 0.92f, 0.5f);
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            var look = holder.GetComponent<ParticleSystemRenderer>();
            look.renderMode = ParticleSystemRenderMode.Stretch;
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
