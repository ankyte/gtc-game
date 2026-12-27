using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GheeTown.EditorTools
{
    public static class BuildTool
    {
        [MenuItem("Ghee Town/Build Mac App")]
        public static void Mac() => Build(BuildTarget.StandaloneOSX, "Builds/Ghee Town Chronicles GTC.app");

        [MenuItem("Ghee Town/Build Windows App")]
        public static void Windows() => Build(BuildTarget.StandaloneWindows64, "Builds/Ghee Town Chronicles GTC/Ghee Town Chronicles GTC.exe");

        static void Build(BuildTarget target, string location)
        {
            ProjectSetup.Icon(); ShaderTune.Run();
            Directory.CreateDirectory(Path.GetDirectoryName(location));
            var o = new BuildPlayerOptions { scenes = new[] { "Assets/Scenes/GheeTown.unity" }, locationPathName = location, target = target, options = BuildOptions.CompressWithLz4 };
            var r = BuildPipeline.BuildPlayer(o); Debug.Log($"BUILD {r.summary.result} {r.summary.totalSize / 1048576} MB, errors {r.summary.totalErrors}"); if (Application.isBatchMode && r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(3);
        }
    }
}
