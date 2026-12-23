using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DiatomDemo.TidalMVP
{
    [AddComponentMenu("Tidal/Tidal Navigation Node")]
    public sealed class TidalNavigationNode : MonoBehaviour
    {
        public enum Kind { Platform, HighGround, LowBridge, Stairs }
        public string nodeName;
        public Kind nodeType;
        public int order;
        public bool spawn, safePoint, allowTideControl;
        [Tooltip("落点相对建筑的局部坐标。建议在通路窗口贴面移动。")]
        public Vector3 localLanding;
        [Tooltip("世界 X、Z 方向的活动范围，单位为米")]
        public Vector2 walkableArea = new(1.6f,1.6f);
        public float facing;
        [HideInInspector] public List<TidalNavigationNode> connections = new();
        public string Label => string.IsNullOrWhiteSpace(nodeName) ? name : nodeName;
        public Vector3 Point => transform.TransformPoint(localLanding);
        public float FloodHeight => Point.y;
        public bool Dry(float water) => isActiveAndEnabled && water < FloodHeight;
        public bool Linked(TidalNavigationNode other) => other && other != this &&
            (connections.Contains(other) || other.connections.Contains(this));
        public bool CanReach(TidalNavigationNode other, float water) =>
            Linked(other) && Dry(water) && other.Dry(water);
        public bool Contains(Vector3 point)
        {
            Vector3 d = point - Point;
            return Mathf.Abs(d.x) <= walkableArea.x*.5f && Mathf.Abs(d.z) <= walkableArea.y*.5f &&
                Mathf.Abs(d.y) < .55f;
        }
        void OnValidate()
        {
            walkableArea = Vector2.Max(walkableArea,Vector2.one*.45f);
        }
        void Reset()
        {
            nodeName = name;
            var r = GetComponentInChildren<Renderer>();
            if (r) localLanding = transform.InverseTransformPoint(r.bounds.center + Vector3.up*r.bounds.extents.y);
            order = InScene(gameObject.scene).Count;
        }
        public static List<TidalNavigationNode> InScene(Scene scene)
        {
            var list = new List<TidalNavigationNode>();
            if (!scene.IsValid() || !scene.isLoaded) return list;
            foreach (var root in scene.GetRootGameObjects())
                list.AddRange(root.GetComponentsInChildren<TidalNavigationNode>(true));
            list.Sort((a,b)=>a.order.CompareTo(b.order));
            return list;
        }
    }
}
