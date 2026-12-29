using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace Glubina.Editor
{
    /// <summary>Unity -batchmode -quit -projectPath Glubina -executeMethod Glubina.Editor.Builds.Windows</summary>
    public static class Builds
    {
        [MenuItem("Glubina/Build for Windows")]
        public static void Windows()
        {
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
    }
}
