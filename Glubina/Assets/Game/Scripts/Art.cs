using UnityEngine;

namespace Glubina
{
    static class Art
    {
        /// <summary>Loads from Resources and complains at once when something is missing.</summary>
        public static T Load<T>(string path) where T : Object
        {
            var asset = Resources.Load<T>(path);
            if (!asset) Debug.LogError($"Missing {typeof(T).Name}: Resources/{path}");
            return asset;
        }
    }
}
