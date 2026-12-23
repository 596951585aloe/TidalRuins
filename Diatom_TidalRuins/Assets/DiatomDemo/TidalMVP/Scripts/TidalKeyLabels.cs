using TMPro;
using UnityEngine;

namespace DiatomDemo.TidalMVP
{
    internal static class TidalKeyLabels
    {
        // Only the Starter Assets controller has this specific mesh layout.
        public static void Install(Transform rig)
        {
            foreach (var mesh in rig.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mesh.name != "Button_A" && mesh.name != "Button_B") continue;
                var key = mesh.transform;
                if (!key.parent || key.parent.name != "XRController_Thumbstick_Buttons" ||
                    key.Find("Key legend") || !mesh.sharedMesh) continue;
                var visual = key.parent.parent ? key.parent.parent.parent : null;
                if (!visual || (visual.name != "Left Controller Visual" && visual.name != "Right Controller Visual")) continue;
                bool left = visual.name == "Left Controller Visual";
                var label = new GameObject("Key legend",typeof(TextMeshPro)).GetComponent<TextMeshPro>();
                label.gameObject.layer = mesh.gameObject.layer;
                var tr = label.rectTransform;
                tr.SetParent(key,false);
                tr.sizeDelta = Vector2.one;
                tr.localRotation = Quaternion.Euler(90,180,0);
                var bounds = mesh.sharedMesh.bounds;
                tr.localPosition = new Vector3(bounds.center.x,bounds.max.y+.00025f,bounds.center.z);
                label.fontSize = 1;
                label.text = mesh.name == "Button_A" ? (left ? "X" : "A") : (left ? "Y" : "B");
                label.alignment = TextAlignmentOptions.Midline;
                label.fontStyle = FontStyles.Bold;
                label.color = new Color(.03f,.06f,.09f);
                float height = label.font.faceInfo.capLine / label.font.faceInfo.pointSize * .1f;
                float factor = bounds.size.x * .52f / Mathf.Max(.001f,height);
                // The right-hand model has a mirrored X axis.
                tr.localScale = new Vector3(key.localToWorldMatrix.determinant < 0 ? -factor : factor,factor,factor);
            }
        }
    }
}
