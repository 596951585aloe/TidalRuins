using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Diatom.Tides.Editor
{
    // Explicit import only. Never run a global AssetPostprocessor on unrelated models.
    public sealed class TidalFbxImporter : EditorWindow
    {
        const string Root = "Assets/DiatomDemo/Models/TidalImports";
        const string TemplateGuid = "e20d4fd2b4569604a815d8bcecdd51f3";
        static readonly string[] Suffix = { "BaseColor", "Normal", "MetallicSmoothness", "AO" };
        static readonly string[] Property = { "_BaseMap", "_NormalMap", "_MetallicGlossMap", "_OcclusionMap" };
        static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
        [SerializeField] string source;
        [SerializeField] float fallback = .35f;
        Vector2 scroll;
        Plan preview;
        string error;
        GameObject result;

        [MenuItem("Tools/Diatom/导入 FBX 和 SP 贴图")]
        static void ShowTool()
        {
            var window = GetWindow<TidalFbxImporter>("潮间带材质导入");
            window.minSize = new Vector2(460, 420);
            window.Show();
        }

        void OnEnable()
        {
            if (!string.IsNullOrEmpty(source)) RefreshPreview();
        }

        void RefreshPreview()
        {
            error = null;
            result = null;
            preview = null;
            try { preview = Inspect(source); }
            catch (Exception e) { error = e.Message; }
        }

        void OnGUI()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("FBX  /  Substance Painter", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("选择模型文件，自动匹配同目录的 PNG。只处理选中的模型，源文件保持原样。", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("选择 FBX…", GUILayout.Height(28)))
                {
                    string path = EditorUtility.OpenFilePanel("选择 FBX", string.IsNullOrEmpty(source) ? "" : Path.GetDirectoryName(source), "fbx");
                    if (path.Length > 0) { source = path; RefreshPreview(); }
                }
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(source)))
                    if (GUILayout.Button("重新检查", GUILayout.Height(28))) RefreshPreview();
            }
            EditorGUILayout.LabelField(source ?? "", EditorStyles.wordWrappedMiniLabel);
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            if (preview == null) return;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var set in preview.sets)
            {
                EditorGUILayout.LabelField(set.name, EditorStyles.boldLabel);
                for (int i=0; i<Suffix.Length; i++)
                    EditorGUILayout.LabelField(Suffix[i], Path.GetFileName(set.files[i]) ?? "未提供，使用模板默认值");
                if (set.noAlpha)
                    EditorGUILayout.HelpBox("金属贴图缺少 Alpha。保留 R 金属度，使用下方光滑度补齐副本。", MessageType.Warning);
            }
            EditorGUILayout.EndScrollView();
            if (preview.sets.Any(x=>x.noAlpha)) fallback = EditorGUILayout.Slider("缺少 Alpha 时的光滑度", fallback, 0, 1);
            EditorGUILayout.LabelField("输出目录", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(preview.folder, EditorStyles.wordWrappedMiniLabel);
            if (Directory.Exists(preview.folder))
                EditorGUILayout.HelpBox("更新本工具的模型与贴图副本，重连材质贴图。保留湿痕参数和已有 Prefab 编辑。", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
            {
                if (GUILayout.Button("导入并定位 Prefab", GUILayout.Height(32)))
                {
                    RefreshPreview();
                    if (preview != null)
                    {
                        try
                        {
                            result = Import(source, fallback);
                            Selection.activeObject = result;
                            EditorGUIUtility.PingObject(result);
                        }
                        catch (Exception e) { error = e.Message; }
                    }
                    GUIUtility.ExitGUI();
                }
            }
            if (result) EditorGUILayout.ObjectField("可拖入场景", result, typeof(GameObject), false);
        }

        sealed class Set
        {
            public string name;
            public string[] files = new string[4];
            public bool noAlpha, legacyColor;
            public string slot;
        }

        sealed class Plan
        {
            public string model, folder, owner;
            public List<Set> sets = new List<Set>();
        }

        static Plan Inspect(string file)
        {
            if (!File.Exists(file) || !Names.Equals(Path.GetExtension(file), ".fbx"))
                throw new IOException("请选择有效的 FBX。");
            string model = Path.GetFileNameWithoutExtension(file);
            var plan = new Plan {model=model, folder=Root+"/"+model,
                owner="DiatomSP1-"+Hash128.Compute(Path.GetFullPath(file).Replace('\\','/'))};
            string dest = Path.GetFullPath(plan.folder);
            if (Path.GetFullPath(file).StartsWith(dest+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException("请选择原始文件，不能用生成目录内的副本覆盖自身。");
            if (Directory.Exists(dest) && AssetImporter.GetAtPath(plan.folder)?.userData != plan.owner)
                throw new IOException("同名目录已存在，来源不同或不属于此工具。请为新模型使用独立名称。");
            var prefix = model+"_";
            foreach (var path in Directory.EnumerateFiles(Path.GetDirectoryName(file)))
            {
                string stem = Path.GetFileNameWithoutExtension(path);
                if (!Names.Equals(Path.GetExtension(path),".png") || !stem.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)) continue;
                string tail = stem.Substring(prefix.Length);
                const string albedo = "AlbedoTransparency";
                bool legacy = Names.Equals(tail,albedo) || tail.EndsWith("_"+albedo,StringComparison.OrdinalIgnoreCase);
                if (legacy) tail=tail.Substring(0,tail.Length-albedo.Length)+Suffix[0];
                for (int i=0; i<Suffix.Length; i++)
                {
                    string suffix = Suffix[i];
                    if (!Names.Equals(tail,suffix) && !tail.EndsWith("_"+suffix,StringComparison.OrdinalIgnoreCase)) continue;
                    string key = tail.Length==suffix.Length ? model : tail.Substring(0,tail.Length-suffix.Length-1);
                    if (string.IsNullOrWhiteSpace(key) || key=="." || key=="..") throw new IOException("材质名称为空或无效。");
                    var set = plan.sets.FirstOrDefault(x=>Names.Equals(x.name,key));
                    if (set==null) { set=new Set{name=key}; plan.sets.Add(set); }
                    if (i==0 && set.files[i]!=null && legacy!=set.legacyColor)
                    {
                        if (legacy) break;
                    }
                    else if (set.files[i]!=null) throw new IOException("同一槽有多张贴图 "+path);
                    if (i==0) set.legacyColor=legacy;
                    set.files[i]=path;
                    if (i==2)
                    {
                        using var png=File.OpenRead(path);
                        png.Position=25; // PNG IHDR colour type: 4 = grey+alpha, 6 = RGBA.
                        int type=png.ReadByte();
                        if (type!=0 && type!=2 && type!=4 && type!=6) throw new IOException("请导出非索引 PNG "+path);
                        set.noAlpha=type!=4 && type!=6;
                    }
                }
            }
            if (plan.sets.Count==0) throw new IOException("没有匹配的 PNG。命名示例 "+model+"_M_Stone_BaseColor.png");
            foreach (var set in plan.sets)
            {
                if (set.files[0]==null) throw new IOException(set.name+" 缺 BaseColor 或 AlbedoTransparency。");
                if (set.files[2]==null) throw new IOException(set.name+" 缺 MetallicSmoothness。SpecularSmoothness 不能代替金属度，请用 SP 金属度工作流导出。");
            }
            return plan;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash=path.LastIndexOf('/');
            EnsureFolder(path.Substring(0,slash));
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(path.Substring(0,slash),path.Substring(slash+1))))
                throw new IOException("无法创建 "+path);
        }

        static void WriteAsset(string path, byte[] bytes)
        {
            if (File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(bytes)) return;
            File.WriteAllBytes(path,bytes);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
        }

        static byte[] WithSmoothness(byte[] bytes, float value)
        {
            var tex = new Texture2D(2,2,TextureFormat.RGBA32,false,true);
            try
            {
                if (!ImageConversion.LoadImage(tex,bytes)) throw new IOException("无法解码金属贴图。");
                var pixels=tex.GetPixels32();
                byte alpha=(byte)Mathf.RoundToInt(255*Mathf.Clamp01(value));
                for(int i=0;i<pixels.Length;i++) pixels[i].a=alpha;
                // LoadImage may have switched to RGB24. Explicitly allocate the alpha channel.
                int w=tex.width,h=tex.height;
                if (!tex.Reinitialize(w,h,TextureFormat.RGBA32,false)) throw new IOException("无法创建光滑度通道。");
                tex.SetPixels32(pixels);
                tex.Apply(false);
                return ImageConversion.EncodeToPNG(tex);
            }
            finally { DestroyImmediate(tex); }
        }

        static Texture2D Map(string folder, Set set, int i, float fallback)
        {
            var file=set.files[i];
            if (file==null) return null;
            string path=folder+"/Textures/"+Path.GetFileName(file);
            byte[] data=File.ReadAllBytes(file);
            if (i==2 && set.noAlpha) data=WithSmoothness(data,fallback);
            WriteAsset(path,data);
            var imp=AssetImporter.GetAtPath(path) as TextureImporter;
            if (!imp) throw new IOException("无法导入 "+path);
            var type=i==1 ? TextureImporterType.NormalMap : TextureImporterType.Default;
            var alpha=i==2 ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            if (imp.textureType!=type || imp.sRGBTexture!=(i==0) || imp.alphaSource!=alpha ||
                imp.alphaIsTransparency || (i==1 && imp.flipGreenChannel))
            {
                imp.textureType=type;
                imp.sRGBTexture=i==0;
                imp.alphaSource=alpha;
                imp.alphaIsTransparency=false;
                if(i==1) imp.flipGreenChannel=false;
                imp.SaveAndReimport();
            }
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!texture) throw new IOException("贴图读取失败 "+path);
            return texture;
        }

        static List<string> MaterialSlots(ModelImporter importer)
        {
            using var so=new SerializedObject(importer);
            var materials=so.FindProperty("m_Materials");
            var names=new List<string>();
            if (materials!=null)
                for(int i=0;i<materials.arraySize;i++)
                    names.Add(materials.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue);
            if (names.Count==0) throw new IOException("FBX 未检测到材质槽，请在 Blender 中为网格分配材质。");
            return names;
        }

        public static GameObject Import(string file,float fallback=.35f)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请退出播放模式。");
            file=Path.GetFullPath(file);
            var plan=Inspect(file);
            var template=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(TemplateGuid));
            if(!template || !template.shader || !Property.All(p=>template.HasProperty(p)))
                throw new IOException("找不到 Tidal SP Lit 模板或贴图属性不完整。");
            string folder=plan.folder;
            if(!AssetDatabase.IsValidFolder(folder))
            {
                EnsureFolder(folder);
                var owner=AssetImporter.GetAtPath(folder);
                owner.userData=plan.owner;
                owner.SaveAndReimport();
            }
            EnsureFolder(folder+"/Textures");
            EnsureFolder(folder+"/Materials");
            string fbx=folder+"/"+Path.GetFileName(file);
            string prefabPath=folder+"/"+plan.model+".prefab";
            WriteAsset(fbx,File.ReadAllBytes(file));
            var importer=AssetImporter.GetAtPath(fbx) as ModelImporter;
            if(!importer) throw new IOException("FBX 导入失败 "+fbx);
            var names=MaterialSlots(importer);
            var remaps=importer.GetExternalObjectMap();
            foreach(var set in plan.sets)
            {
                set.slot=names.SingleOrDefault(n=>Names.Equals(n,set.name));
                if(set.slot==null && names.Count==1 && plan.sets.Count==1 && Names.Equals(set.name,plan.model))
                    set.slot=names[0];
                if(set.slot==null) throw new IOException("贴图集 "+set.name+" 无对应材质槽。FBX 中有 "+string.Join(", ",names));
                string dest=folder+"/Materials/"+set.name+".mat";
                var old=AssetDatabase.LoadAssetAtPath<Material>(dest);
                if(File.Exists(dest) && (!old || old.shader!=template.shader || AssetImporter.GetAtPath(dest).userData!=plan.owner))
                    throw new IOException("不覆盖已有的其他材质 "+dest);
                if(remaps.TryGetValue(new AssetImporter.SourceAssetIdentifier(typeof(Material),set.slot),out var bound) && bound && bound!=old)
                    throw new IOException("该材质槽已有其他映射 "+set.slot);
            }
            bool remap=false;
            foreach(var set in plan.sets)
            {
                string dest=folder+"/Materials/"+set.name+".mat";
                var textures=Enumerable.Range(0,4).Select(i=>Map(folder,set,i,fallback)).ToArray();
                var mat=AssetDatabase.LoadAssetAtPath<Material>(dest);
                if(!mat)
                {
                    mat=new Material(template){name=set.name};
                    AssetDatabase.CreateAsset(mat,dest);
                    var meta=AssetImporter.GetAtPath(dest);
                    meta.userData=plan.owner;
                    AssetDatabase.WriteImportSettingsIfDirty(dest);
                }
                for(int i=0;i<Property.Length;i++)
                    if(mat.GetTexture(Property[i])!=textures[i])
                    {
                        mat.SetTexture(Property[i],textures[i]);
                        EditorUtility.SetDirty(mat);
                    }
                AssetDatabase.SaveAssetIfDirty(mat);
                var key=new AssetImporter.SourceAssetIdentifier(typeof(Material),set.slot);
                if(!remaps.TryGetValue(key,out var assigned) || assigned!=mat)
                {
                    importer.AddRemap(key,mat);
                    remap=true;
                }
            }
            if(remap) importer.SaveAndReimport();
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if(!model) throw new IOException("无法加载导入模型。");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if(!prefab)
            {
                if(File.Exists(prefabPath)) throw new IOException("已有同名文件 "+prefabPath);
                var stage=EditorSceneManager.NewPreviewScene();
                try
                {
                    var instance=(GameObject)PrefabUtility.InstantiatePrefab(model,stage);
                    prefab=PrefabUtility.SaveAsPrefabAsset(instance,prefabPath);
                }
                finally { EditorSceneManager.ClosePreviewScene(stage); }
            }
            if(!prefab || PrefabUtility.GetCorrespondingObjectFromSource(prefab)!=model)
                throw new IOException("Prefab 未关联当前 FBX，请检查 "+prefabPath);
            return prefab;
        }
    }
}
