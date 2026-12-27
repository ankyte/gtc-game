using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace GheeTown.EditorTools
{
    /// <summary>World.shader draws walls, streets, people, cars and leaves. Which of them a material is stands in its KIND number. This turns the number into a keyword, so that every pixel only runs the part of the shader that it needs.</summary>
    public static class ShaderTune
    {
        /// <summary>Runs before every build and after every bake.</summary>
        [MenuItem("Ghee Town/Sort Materials By Kind")]
        public static void Run()
        {
            int n = 0; foreach (var id in AssetDatabase.FindAssets("t:Material", new[] { "Assets" })) { var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(id)); if (!m || m.shader.name != "GTC/World") continue; float k = m.GetFloat("_ClearCoatMask"); bool a = Set(m, "GTC_WALL", k is > .5f and < 1.5f), b = Set(m, "GTC_STREET", k is > 1.5f and < 2.5f); if (!a && !b) continue; EditorUtility.SetDirty(m); n++; }
            if (n > 0) AssetDatabase.SaveAssets(); Debug.Log($"materials sorted by kind: {n} changed");
        }
        static bool Set(Material m, string word, bool on) { if (m.IsKeywordEnabled(word) == on) return false; if (on) m.EnableKeyword(word); else m.DisableKeyword(word); return true; }
    }

    /// <summary>Leaves out versions of World.shader that nothing ever asks for. Each one costs seconds in the build and memory in the game.</summary>
    class ShaderSift : IPreprocessShaders
    {
        public int callbackOrder => 100; static readonly ShaderKeyword one = new("INSTANCING_ON"), many = new("DOTS_INSTANCING_ON"), punctual = new("_CASTING_PUNCTUAL_LIGHT_SHADOW");
        public void OnProcessShader(Shader s, ShaderSnippetData part, IList<ShaderCompilerData> all)
        {
            if (s.name != "GTC/World") return; var cut = new ShaderKeyword(s, "GTC_CUT"); bool pixel = part.shaderType == ShaderType.Fragment && (part.passName == "ForwardLit" || part.passName == "DepthOnly"); for (int i = all.Count - 1; i >= 0; i--)
            {
                var k = all[i].shaderKeywordSet; bool single = k.IsEnabled(one), batch = k.IsEnabled(many), hole = k.IsEnabled(cut);
                // holes only in things drawn one by one, see WorldRenderer.See and the tarpaulins; shadows of lamps only indoors, where there is no city
                if (hole && !single || (batch || single) && k.IsEnabled(punctual) || single && batch || single && !hole && pixel) all.RemoveAt(i);
            }
            if (part.passName == "ForwardLit" && pixel) { int city = 0; foreach (var d in all) if (d.shaderKeywordSet.IsEnabled(many)) city++; if (city > 0 || all.Count > 1) Debug.Log($"World.shader: {all.Count} versions kept, {city} of them for the city"); if (all.Count > 1 && city == 0) throw new BuildFailedException("World.shader has no version left that can draw the city: check the variant stripping"); }
        }
    }
}
