using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Glubina
{
    /// <summary>What is done to the finished picture: glow around bright things, contrast, darker corners.</summary>
    public sealed class Look : MonoBehaviour
    {
        VolumeProfile profile;
        Bloom bloom;
        DepthOfField blur;
        float blurred;

        void Awake()
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1f);
            bloom.intensity.Override(0.45f);
            bloom.scatter.Override(0.62f);
            var colours = profile.Add<ColorAdjustments>();
            colours.postExposure.Override(0.12f);
            colours.contrast.Override(10f);
            colours.saturation.Override(8f);
            profile.Add<Vignette>().intensity.Override(0.22f);
            blur = profile.Add<DepthOfField>();
            blur.mode.Override(DepthOfFieldMode.Off);
            blur.gaussianStart.Override(0f);
            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
            Adjust();
        }

        /// <summary>Call after the settings have changed.</summary>
        public void Adjust()
        {
            bool plain = Settings.Now.Beauty == Beauty.Low;
            bloom.highQualityFiltering.Override(!plain);
            bloom.downscale.Override(plain ? BloomDownscaleMode.Quarter : BloomDownscaleMode.Half);
            bloom.maxIterations.Override(plain ? 4 : 6);
        }

        /// <summary>Behind a menu the world is out of focus. A weak machine is spared that.</summary>
        public void Blur(bool wanted, float seconds)
        {
            blurred = Mathf.MoveTowards(blurred, wanted && Settings.Now.Beauty != Beauty.Low ? 1f : 0f, seconds * 5f);
            blur.mode.Override(blurred > 0f ? DepthOfFieldMode.Gaussian : DepthOfFieldMode.Off);
            blur.gaussianEnd.Override(Mathf.Lerp(60f, 0.5f, blurred));
            blur.gaussianMaxRadius.Override(1.5f * blurred);
            blur.highQualitySampling.Override(Settings.Now.Beauty == Beauty.High);
        }

        void OnDestroy() => Destroy(profile);
    }
}
