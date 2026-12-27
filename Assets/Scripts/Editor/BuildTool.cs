using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GheeTown.EditorTools
{
    public static class BuildTool
    {
        [MenuItem("Ghee Town/Build Mac App")]
        public static void Mac()
        {
            ProjectSetup.Icon(); ShaderTune.Run();
            var o = new BuildPlayerOptions { scenes = new[] { "Assets/Scenes/GheeTown.unity" }, locationPathName = "Builds/Ghee Town Chronicles GTC.app", target = BuildTarget.StandaloneOSX, options = BuildOptions.CompressWithLz4 };
            Directory.CreateDirectory("Builds"); var r = BuildPipeline.BuildPlayer(o); Debug.Log($"BUILD {r.summary.result} {r.summary.totalSize / 1048576} MB, errors {r.summary.totalErrors}"); if (Application.isBatchMode && r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(3);
        }
    }
}
