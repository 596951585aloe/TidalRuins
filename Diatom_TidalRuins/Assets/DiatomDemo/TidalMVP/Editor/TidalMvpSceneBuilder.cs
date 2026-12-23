using System.Collections.Generic;
using DiatomDemo.TidalMVP;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using Diatom.Tides.Editor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DiatomDemo.TidalMVP.Editor
{
    // The saved scene is the source of truth. Never recreate missing art or anchors.
    public static class TidalMvpSceneBuilder
    {
        private const string ScenePath = "Assets/DiatomDemo/TidalMVP/Scenes/TidalRuins_MVP.unity";

        // Keep the public entry point safe for callers of the previous builder.
        [MenuItem("Tools/Diatom/Tidal MVP/Validate M04-M06 Layout")]
        public static void Rebuild()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[M04-M06] Open TidalRuins_MVP in Edit Mode to validate the layout.");
                return;
            }

            var controllers = new List<TidalMvpExperience>();
            foreach (var root in scene.GetRootGameObjects())
                controllers.AddRange(root.GetComponentsInChildren<TidalMvpExperience>(true));

            if (controllers.Count != 1)
            {
                Debug.LogWarning($"[M04-M06] Expected one TidalMvpExperience, found {controllers.Count}.");
                return;
            }

            var controller = controllers[0];
            TidalBuildCheck.CheckWater(controller);
            TidalBuildCheck.CheckScenes(scene, System.Array.ConvertAll(
                System.Array.FindAll(EditorBuildSettings.scenes, x => x.enabled), x => x.path));
            using var data = new SerializedObject(controller);
            var missing = new List<string>();
            foreach (var key in new[] {
                "tidePool", "xrOriginRoot", "xrCamera", "characterController",
                "landingTemplate",
                "flockGroup", "flockEnvironment", "surfaceAttachment", "targetSurface"
            })
            {
                if (!data.FindProperty(key)?.objectReferenceValue)
                    missing.Add(key);
            }

            foreach (var key in new[] { "tideGates", "fields", "fieldTools", "fieldGates" })
            {
                var array = data.FindProperty(key);
                if (array == null || !array.isArray || array.arraySize == 0)
                {
                    missing.Add(key);
                    continue;
                }
                for (int i = 0; i < array.arraySize; i++)
                    if (!array.GetArrayElementAtIndex(i).objectReferenceValue)
                        missing.Add($"{key}[{i}]");
            }

            if (missing.Count > 0)
                Debug.LogWarning("[M04-M06] Missing references: " + string.Join(", ", missing), controller);
            else
                Debug.Log("[M04-M06] Core gameplay references assigned. Layout unchanged.", controller);
        }
    }

    // Inspect the actual build list (including custom BuildPlayer calls) and the build scene copy.
    public sealed class TidalBuildCheck : BuildPlayerProcessor, IProcessSceneWithReport
    {
        public override int callbackOrder => 0;

        public override void PrepareForBuild(BuildPlayerContext context)
        {
            CheckScenes(SceneManager.GetActiveScene(), context.BuildPlayerOptions.scenes);
        }

        internal static void CheckScenes(Scene scene, string[] paths)
        {
            if (!scene.isLoaded || paths == null) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!root.GetComponentInChildren<TidalMvpExperience>(true)) continue;
                if (scene.isDirty)
                    Debug.LogWarning("[Tidal] 当前场景有未保存修改，请保存后再构建。");
                if (System.Array.IndexOf(paths, scene.path) < 0)
                    Debug.LogWarning($"[Tidal] 场景列表未包含 {scene.path}，请核对 Build Profiles 的 Scene List。");
                else if (paths[0] != scene.path)
                    Debug.LogWarning($"[Tidal] 首场景是 {paths[0]}，请确认会加载 {scene.path}。");
                break;
            }
        }

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null) return;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var game in root.GetComponentsInChildren<TidalMvpExperience>(true))
                    CheckWater(game);
        }

        internal static void CheckWater(TidalMvpExperience game)
        {
            var pool = game.Pool;
            if (!pool)
            {
                Debug.LogWarning("[Tidal] 关卡缺少 Tide Pool 引用。", game);
                return;
            }
            void Warn(string message) => Debug.LogWarning("[Tidal] " + message, pool);
            if (!pool.isActiveAndEnabled || !pool.surface || !pool.surface.GetComponent<Renderer>())
                Warn("请检查 Tide Pool 是否启用以及 Surface 和 Renderer 引用。");
            if (pool.triggerLimits.x >= pool.triggerLimits.y || pool.triggerSpeed <= 0)
                Warn("低潮 X 必须低于高潮 Y，速度必须大于零。");
            if (pool.InitialLevel < pool.LowLevel || pool.InitialLevel > pool.HighLevel)
                Warn($"初始水位 {pool.InitialLevel:F2} 超出调潮范围 [{pool.LowLevel:F2}, {pool.HighLevel:F2}]，将保留初始值。");
            var route = TidalNavigationNode.InScene(game.gameObject.scene);
            if (!route.Exists(n=>n.spawn && n.Dry(pool.InitialLevel))) Warn("缺少初始水位下可用的出生节点。");
            if (!route.Exists(n=>n.safePoint && n.Dry(pool.HighLevel))) Warn("高潮时没有可用的安全节点。");
            var sun = PoolBuilder.Sun(pool);
            if (!pool.bakedBasin || !pool.bakedSky || pool.bakedArea != pool.Area ||
                pool.bakedLayers != pool.bakeLayers.value || !sun ||
                Vector3.Angle(-sun.transform.forward, pool.bakedDirection) > .1f)
                Warn("请检查烘焙数据、范围、分辨率、图层和太阳方向，必要时重新烘焙。");
        }
    }
}
