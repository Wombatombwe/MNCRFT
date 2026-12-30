using System;
using System.IO;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Glubina
{
    /// <summary>
    /// How much work the graphics card gets. Low: no shadows, plants or relief in depth. High: everything.
    /// </summary>
    public enum Beauty { Low, Middle, High }

    /// <summary>
    /// What the player has chosen on the settings screen, kept in its own readable file. Whoever needs a value
    /// reads it from <see cref="Now"/>. Fullscreen is not here: Unity remembers it by itself, also after Alt+Enter.
    /// </summary>
    [Serializable]
    public sealed class Settings
    {
        static readonly float[] SightOver = { 90f, 150f, 210f };

        public static Settings Now { get; private set; } = new Settings();

        // Percent, except where noted.
        public int volume = 100, effects = 100, music = 100, ambience = 100, mouse = 100, scale = 100;
        public bool invert;
        /// <summary>Degrees, from top to bottom.</summary>
        public int view = 75;
        /// <summary>0 near, 1 middle, 2 far.</summary>
        public int distance = 1;
        /// <summary>0 off, 1 two samples, 2 four samples.</summary>
        public int smoothing = 1;
        public bool sync = true;
        /// <summary>Whether the own body is seen when looking down.</summary>
        public bool body = true;
        /// <summary>Whether armour is seen on the person. It protects either way.</summary>
        public bool armour = true;
        /// <summary>A value of <see cref="Difficulty"/>.</summary>
        public int difficulty = (int)Difficulty.Usual;
        /// <summary>A value of <see cref="Glubina.Beauty"/>, or -1 until the player chooses: then it depends on the graphics card.</summary>
        public int graphic = -1;
        /// <summary>0 sculpted, 1 as they were before: flat painted pictures.</summary>
        public int blocks;
        public bool Sculpted => blocks == 0;
        public Beauty Beauty => graphic < 0 ? Fitting : (Beauty)graphic;

        static Beauty Fitting
        {
            get
            {
                // A processor that draws by itself is slow at it.
                string card = SystemInfo.graphicsDeviceName;
                if (card.Contains("llvmpipe") || card.Contains("Basic Render")) return Beauty.Low;
                return SystemInfo.graphicsMemorySize < 3000 ? Beauty.Middle : Beauty.High;
            }
        }

        public Difficulty Level => (Difficulty)difficulty;
        /// <summary>How many lessons the player has learned. All of them: no hints.</summary>
        public int lesson;

        /// <summary>How far the land above is seen, in metres.</summary>
        public float Sight => SightOver[distance];

        static string PathIn(string folder) => Path.Combine(folder, "settings.json");

        /// <summary>Reads the file. A missing or damaged one gives the usual settings.</summary>
        public static void Load(string folder)
        {
            Now = new Settings();
            string path = PathIn(folder);
            try
            {
                if (File.Exists(path)) JsonUtility.FromJsonOverwrite(File.ReadAllText(path), Now);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                Debug.LogWarning("Could not read the settings. " + e.Message);
                Now = new Settings();
            }
            Now.Limit();
        }

        /// <summary>Back to the usual, but what was learned stays learned.</summary>
        public static void Reset() => Now = new Settings { lesson = Now.lesson };

        public bool Keep(string folder)
        {
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(PathIn(folder), JsonUtility.ToJson(this, true));
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not save the settings. " + e.Message);
                return false;
            }
        }

        // The file can be edited by hand.
        void Limit()
        {
            volume = Mathf.Clamp(volume, 0, 100);
            effects = Mathf.Clamp(effects, 0, 100);
            music = Mathf.Clamp(music, 0, 100);
            ambience = Mathf.Clamp(ambience, 0, 100);
            mouse = Mathf.Clamp(mouse, 10, 300);
            scale = Mathf.Clamp(scale, 50, 100);
            view = Mathf.Clamp(view, 60, 100);
            distance = Mathf.Clamp(distance, 0, SightOver.Length - 1);
            lesson = Mathf.Clamp(lesson, 0, Lessons.Count);
            difficulty = Mathf.Clamp(difficulty, 0, (int)Difficulty.Hard);
            smoothing = Mathf.Clamp(smoothing, 0, 2);
            blocks = Mathf.Clamp(blocks, 0, 1);
            graphic = Mathf.Clamp(graphic, -1, (int)Beauty.High);
        }

        /// <summary>Puts into effect what is not read from here every frame.</summary>
        public void Apply(Camera eye)
        {
            AudioListener.volume = volume / 100f;
            eye.fieldOfView = view;
            QualitySettings.vSyncCount = sync ? 1 : 0;
            // Without a limit the menu alone would keep the graphics card at full load.
            Application.targetFrameRate = sync ? -1 : 240;
            Shader.SetGlobalFloat("_GlubinaMirror", Beauty == Beauty.High ? 26f : Beauty == Beauty.Middle ? 0f : -1f);
            eye.GetUniversalAdditionalCameraData().antialiasing = Beauty == Beauty.High ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : Beauty == Beauty.Middle ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
#if !UNITY_EDITOR
            // In the Editor this would change the asset in the project.
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)
            {
                pipeline.msaaSampleCount = 1 << smoothing;
                pipeline.renderScale = scale / 100f;
                // For water: what lies behind it, how far, and what it mirrors.
                pipeline.supportsCameraDepthTexture = pipeline.supportsCameraOpaqueTexture = Beauty != Beauty.Low;
                pipeline.shadowDistance = Beauty == Beauty.High ? 90f : 55f;
                pipeline.mainLightShadowmapResolution = Beauty == Beauty.High ? 4096 : 2048;
                foreach (ScriptableRendererData renderer in pipeline.rendererDataList)
                foreach (ScriptableRendererFeature feature in renderer.rendererFeatures)
                    if (feature is ScreenSpaceAmbientOcclusion) feature.SetActive(Beauty != Beauty.Low);
            }
#endif
        }
    }
}
