using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
namespace DiatomDemo.TidalMVP.Editor
{
    public static class TidalType
    {
        const string Path = "Assets/DiatomDemo/TidalMVP/";
        [MenuItem("Tools/Tidal/Build missing UI fonts")]
        public static void Build()
        {
            foreach (var style in new[]{"Regular","Bold"})
            {
                var dst=Path+"Resources/TidalArt/Intel"+style+".asset";
                if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(dst)) continue;
                var font=AssetDatabase.LoadAssetAtPath<Font>(Path+"Fonts/IntelOneMono-"+style+".otf");
                var a=TMP_FontAsset.CreateFontAsset(font,80,8,GlyphRenderMode.SDFAA,1024,1024);
                a.name="Intel"+style;
                string chars="°–—’";
                for(int i=32;i<127;i++) chars+=(char)i;
                a.TryAddCharacters(chars);
                a.atlasPopulationMode=AtlasPopulationMode.Static;
                a.material.shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/TextMesh Pro/Shaders/TMP_SDF-Mobile Overlay.shader");
                a.material.renderQueue=4000;
                AssetDatabase.CreateAsset(a,dst);
                AssetDatabase.AddObjectToAsset(a.material,a);
                foreach (var atlas in a.atlasTextures) AssetDatabase.AddObjectToAsset(atlas,a);
                EditorUtility.SetDirty(a);
                AssetDatabase.SaveAssetIfDirty(a);
            }
        }
    }
}
