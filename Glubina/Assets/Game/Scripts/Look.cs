using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Glubina
{
    /// <summary>What is done to the finished picture: glow around bright things, contrast, darker corners.</summary>
    public sealed class Look : MonoBehaviour
    {
        VolumeProfile profile;

        void Awake()
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1f);
            bloom.intensity.Override(0.45f);
            bloom.scatter.Override(0.62f);
            var colours = profile.Add<ColorAdjustments>();
            colours.postExposure.Override(0.12f);
            colours.contrast.Override(10f);
            colours.saturation.Override(8f);
            profile.Add<Vignette>().intensity.Override(0.22f);
            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
        }

        void OnDestroy() => Destroy(profile);
    }
}
