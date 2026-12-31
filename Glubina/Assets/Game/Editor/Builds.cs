using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Glubina.Editor
{
    /// <summary>Unity -batchmode -quit -projectPath Glubina -executeMethod Glubina.Editor.Builds.Windows</summary>
    public static class Builds
    {
        [MenuItem("Glubina/Build for Windows")]
        public static void Windows()
        {
            SheetsMatch();
            string folder = Path.GetFullPath("Builds/Windows");
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Mine.unity" },
                locationPathName = Path.Combine(folder, "Glubina.exe"),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone
            });
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Build failed: " + report.summary.totalErrors + " errors");
            File.Copy("CREDITS.txt", Path.Combine(folder, "CREDITS.txt"), true);
        }

        /// <summary>The tiles of two sheets go into one stack, and that fails without a word when they are packed differently: they stay white.</summary>
        static void SheetsMatch()
        {
            foreach (var (first, second) in new[] { ("sculpt", "sculpt_more"), ("sculpt_relief", "sculpt_more_relief"), ("sculpt", "sculpt_solid"), ("sculpt_relief", "sculpt_solid_relief"), ("sculpt", "sculpt_solid_more"), ("sculpt_relief", "sculpt_solid_more_relief"), ("sculpt", "sculpt_solid_old"), ("sculpt_relief", "sculpt_solid_old_relief"), ("sculpt", "sculpt_solid_old_more"), ("sculpt_relief", "sculpt_solid_old_more_relief"), ("sculpt", "sculpt_solid_leaves"), ("sculpt_relief", "sculpt_solid_leaves_relief"), ("sculpt", "sculpt_solid_last"), ("sculpt_relief", "sculpt_solid_last_relief"), ("blocks", "blocks_more"), ("relief", "more_relief") })
            {
                var a = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Game/Resources/Textures/{first}.png");
                var b = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Game/Resources/Textures/{second}.png");
                if (a.format != b.format || a.width != b.width) throw new Exception($"{first} is {a.format} {a.width}, {second} is {b.format} {b.width}");
                Debug.Log($"Sheets {first} and {second}: {a.format} {a.width}x{a.height}, {b.width}x{b.height}");
            }
        }
    }
}
