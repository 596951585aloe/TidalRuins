using UnityEditor;
using UnityEngine;

namespace Diatom.Tides.Editor
{
    [CustomEditor(typeof(TidePool))]
    public sealed class TidePoolInspector : UnityEditor.Editor
    {
        Texture2D preview;
        bool showMap, sunlight=true;
        int hash;
        void OnDisable(){ if(preview) DestroyImmediate(preview); }
        void Map(TidePool pool)
        {
            var source=pool.bakedBasin;
            if(!source || !source.isReadable) return;
            showMap=EditorGUILayout.Foldout(showMap,"预览烘焙数据",true);
            if(!showMap) return;
            sunlight=GUILayout.Toolbar(sunlight?1:0,new[]{"地形高度","受光范围"})==1;
            int key=System.HashCode.Combine(source,source.updateCount,sunlight,pool.Level);
            if(!preview || hash!=key){
                const int size=192;
                if(!preview) preview=new Texture2D(size,size,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};
                for(int y=0;y<size;y++) for(int x=0;x<size;x++){
                    var c=source.GetPixelBilinear((x+.5f)/size,(y+.5f)/size);
                    var h=Mathf.Clamp01(.5f+(c.r-pool.Level)/6);
                    preview.SetPixel(x,y,sunlight ? Color.Lerp(Color.black,Color.white,c.g) :
                        Color.Lerp(new Color(.02f,.24f,.45f),new Color(.99f,.86f,.55f),h));
                }
                preview.Apply(); hash=key;
            }
            GUILayout.Label(preview,GUILayout.Width(192),GUILayout.Height(192));
            EditorGUILayout.LabelField(sunlight?"白色受光，黑色遮挡":"深蓝较低，浅黄较高（相对水面 ±3 米）");
            EditorGUILayout.ObjectField("烘焙文件",source,typeof(Texture2D),false);
        }

        public override void OnInspectorGUI()
        {
            var pool = (TidePool)target;
            bool playing = Application.IsPlaying(pool.gameObject);
            serializedObject.Update();
            if(Group("搭建与烘焙",true)){
                Field("bakeSun","太阳（可自动查找）");
                Field("bakeSize","范围边长（米）");
                Field("bakeOffset","中心偏移 XZ");
                Field("fitSurface","水面匹配范围");
                Field("mapSize","烘焙分辨率");
                Field("bakeLayers","参与烘焙的图层");
                if(serializedObject.ApplyModifiedProperties()){ pool.Apply(); SceneView.RepaintAll(); }
                EditorGUILayout.LabelField($"青色框为烘焙范围，每格约 {pool.Area.z*100/pool.Area.w:F2} 厘米");
            }
            var reason=PoolBuilder.Check(pool);
            if(reason==null && pool.bakedBasin && (pool.bakedArea!=pool.Area ||
                pool.bakedLayers!=pool.bakeLayers.value || Vector3.Angle(-PoolBuilder.Sun(pool).transform.forward,pool.bakedDirection)>.1f))
                EditorGUILayout.HelpBox("范围、分辨率、图层或光向已变化，请重新烘焙。",MessageType.Warning);
            using (new EditorGUI.DisabledScope(reason!=null))
            {
                if(GUILayout.Button("重新烘焙当前场景的高度和日照",GUILayout.Height(28)))
                {
                    PoolBuilder.Bake();
                    hash=0;
                    GUIUtility.ExitGUI();
                }
            }
            EditorGUILayout.HelpBox(reason ?? (PoolBuilder.OwnsBake(pool)
                ? "使用本场景的独立烘焙数据。修改地形或太阳方向后再烘焙。"
                : "当前沿用已有光照。首次烘焙会创建本场景的独立数据，请随后保存场景。"),MessageType.Info);
            Map(pool);
            using (new EditorGUI.DisabledScope(!playing || !pool.isActiveAndEnabled))
            {
                if (GUILayout.Button("Test Ripple  /  测试涟漪", GUILayout.Height(32)))
                {
                    Vector2 point = pool.impactPoint;
                    pool.Disturb(new Vector3(point.x, pool.Level, point.y));
                }
            }
            if (!playing)
                EditorGUILayout.HelpBox("点击 Unity 顶部的 ▶ 进入播放模式后即可测试涟漪。", MessageType.Info);
            else if (!pool.isActiveAndEnabled)
                EditorGUILayout.HelpBox("请启用 Tide Pool 组件和所在物体。", MessageType.Info);
            else
                EditorGUILayout.LabelField("在 Game 视图观察波纹，Impact Point 控制位置。", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space();
            serializedObject.Update();
            if (Group("潮位与测试",true))
            {
                Field("waterLevel",pool.fitSurface?"保存水位（相对根节点）":"保存水位（世界高度）");
                Field("startMode", "游戏启动与重置（Tidal MVP）");
                Field("triggerLimits", "低潮 X / 高潮 Y");
                Field("triggerSpeed", "升降速度（米/秒）");
                EditorGUILayout.LabelField($"MVP 初始世界水位 {pool.InitialLevel:F2} m    当前 {pool.Level:F2} m");
                if(pool.triggerLimits.x >= pool.triggerLimits.y)
                    EditorGUILayout.HelpBox("低潮 X 应小于高潮 Y。", MessageType.Warning);
                else if(pool.InitialLevel < pool.LowLevel || pool.InitialLevel > pool.HighLevel)
                    EditorGUILayout.HelpBox("初始水位在调潮范围外。MVP 保留初始值，需向范围内调潮。", MessageType.Warning);
                EditorGUILayout.HelpBox(playing ? "播放时的修改不会保存到场景。请退出播放后调整并保存。" :
                    "MVP 使用上方设置。下方自动涨落、头显和扳机控制仅用于独立水池，MVP 由关卡控制。", MessageType.Info);
                Field("cycle", "自动涨落");
                Field("period", "周期（秒）");
                Field("limits", "最低与最高");
                Field("trackHead", "启动时启用头显追踪");
                Field("triggerTide", "扳机调潮（右降左升）");
                Field("measureTide", "松开时输出帧时间");
                if(pool.cycle && pool.triggerTide)
                    EditorGUILayout.HelpBox("自动涨落开启时，扳机调潮暂停。", MessageType.Info);
                Field("impactPoint", "测试点");
            }
            if (Group("水面碎光",true))
            {
                Field("sunGlitter", "亮光强度");
                Field("sunTint", "亮光颜色");
                Field("glintSize", "光斑大小");
                Field("glintSpread", "分布范围");
                Field("glintHardness", "边缘硬度");
                Field("ripple", "涟漪强度");
                Field("waveScale", "波纹密度");
                Field("waveSpeed", "波纹速度");
            }
            if (Group("接触泡沫与浮点",true))
            {
                Field("foam", "岸边强度");
                Field("foamTint", "泡沫颜色");
                Field("foamWidth", "水线宽度");
                Field("foamDissolve", "破碎程度");
                Field("foamSoftness", "边缘柔和");
                Field("foamScale", "纹理密度");
                Field("foamSpeed", "漂移速度");
                Field("flecks", "水面小白点");
                Field("foamWisps", "漂浮碎沫");
                Field("bubbles", "局部气泡");
                Field("foamInlet", "泡沫中心");
                Field("foamOutlet", "泡沫中心");
                Field("foamRadius", "范围（米）");
            }
            if (Group("阴影与水色",true))
            {
                Field("shadeColor", "阴影水色");
                Field("shadeClarity", "阴影透底");
                Field("shadeReflection", "阴影反射比例");
                Field("shadeSoftness", "阴影柔化");
                Field("rockShade", "暗面岩石色");
                Field("deep", "阳光下水色");
                Field("waterDensity", "整体浓度");
                Field("extinction", "RGB");
            }
            if (Group("水体染色",true))
            {
                Field("fadeStart", "染色起点（米）");
                Field("fadeDistance", "染色跨度（米）");
                Field("fadeAmount", "染色强度");
                Field("abyss", "深水底色");
            }
            if (Group("水下物体渐隐 · Depth Fade",true))
            {
                Field("objectFadeStart", "开始渐隐（米）");
                Field("objectFadeEnd", "结束渐隐（米）");
                Field("objectFadeStrength", "渐隐强度");
            }
            if (Group("岩石湿痕",true))
            {
                Field("wetBand", "湿带宽度");
                Field("wetStrength", "湿痕强度");
                Field("wetBreakup", "边缘起伏");
                Field("wetScale", "斑块密度");
                Field("wetTint", "潮痕颜色");
                Field("waterlineGrowth", "近水附着色强度");
                Field("waterlineTint", "近水附着色");
            }
            if (Group("池底焦散",true))
            {
                Field("caustics", "光纹强度");
                Field("causticScale", "光纹密度");
                Field("causticSpeed", "光纹速度");
                Field("dispersion", "色散强度");
                Field("dispersionWidth", "色散宽度");
                Field("dispersionAngle", "色散方向（度）");
                Field("shadowCaustics", "阴影焦散强度");
            }
            if (Group("反射与折射",true))
            {
                Field("skyStrength", "反射强度");
                Field("fresnelPower", "菲涅尔指数");
                Field("reflections", "反射模式");
                Field("reflectionMix", "实时反射占比");
                Field("refraction", "折射偏移");
                Field("depthContacts", "动态接触");
            }
            if (Group("场景引用",false))
            {
                Field("surface", "水面");
                Field("receivers", "接收网格");
            }
            if (serializedObject.ApplyModifiedProperties())
            {
                pool.Apply();
                SceneView.RepaintAll();
            }
        }

        bool Group(string name,bool initial)
        {
            var key="SunCourt.Inspector."+name;
            bool before=SessionState.GetBool(key,initial);
            bool open=EditorGUILayout.Foldout(before,name,true,EditorStyles.foldoutHeader);
            if(before!=open) SessionState.SetBool(key,open);
            return open;
        }

        void Field(string name,string label)
        {
            var p=serializedObject.FindProperty(name);
            EditorGUILayout.PropertyField(p,new GUIContent(label,p.displayName+"  "+p.tooltip),true);
        }
    }
}
