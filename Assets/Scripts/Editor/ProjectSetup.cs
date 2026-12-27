using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GheeTown.EditorTools
{
    public static class ProjectSetup
    {
        /// <summary>The app icon, made by Tools/branding.py.</summary>
        public static void Icon() => PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Branding/icon.png") }, IconKind.Any);

        public static void Apply()
        {
            Icon();
            PlayerSettings.productName = "Ghee Town Chronicles GTC"; PlayerSettings.companyName = "Ghee Town Chronicles GTC"; PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.gheetownchronicles.gtc");
            PlayerSettings.defaultScreenWidth = 1440; PlayerSettings.defaultScreenHeight = 900; PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow; PlayerSettings.resizableWindow = true; PlayerSettings.runInBackground = true;
            PlayerSettings.macRetinaSupport = false;      // render at point resolution: M1 stays smooth
            PlayerSettings.SplashScreen.show = false; PlayerSettings.bakeCollisionMeshes = true; PlayerSettings.gcIncremental = true;
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]); var ly = tm.FindProperty("layers");
            ly.GetArrayElementAtIndex(Layers.Vehicle).stringValue = "Vehicle"; ly.GetArrayElementAtIndex(Layers.People).stringValue = "People"; ly.GetArrayElementAtIndex(Layers.Player).stringValue = "Player"; ly.GetArrayElementAtIndex(Layers.Prop).stringValue = "Prop"; ly.GetArrayElementAtIndex(Layers.Debris).stringValue = "Debris"; ly.GetArrayElementAtIndex(Layers.Fighter).stringValue = "Fighter"; tm.ApplyModifiedProperties();
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
            {
                var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
                a.shadowDistance = 110; a.shadowCascadeCount = 3; a.supportsCameraOpaqueTexture = false; a.msaaSampleCount = 4; a.colorGradingMode = ColorGradingMode.HighDynamicRange; EditorUtility.SetDirty(a);
            }
        }
    }
}
