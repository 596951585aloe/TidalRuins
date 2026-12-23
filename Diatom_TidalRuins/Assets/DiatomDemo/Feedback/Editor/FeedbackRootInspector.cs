using UnityEditor;
using UnityEngine;

namespace DiatomDemo.Feedback.Editor
{
    [CustomEditor(typeof(FeedbackRoot))]
    public sealed class FeedbackRootInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var r = (FeedbackRoot)target;
            EditorGUILayout.HelpBox("Play Mode · 手柄测试需要激活 XR 控制器并保持游戏焦点。",MessageType.Info);
            using (new EditorGUI.DisabledScope(!Application.isPlaying || !r.Haptics))
            {
                if (GUILayout.Button("试听确认音")) r.Play(r.ui,r.transform.position);
                if (GUILayout.Button("左手 · 双脉冲")) r.Haptics.Play(r.warning,FeedbackHand.Left);
                if (GUILayout.Button("右手 · 双脉冲")) r.Haptics.Play(r.warning,FeedbackHand.Right);
            }
        }
    }
}
