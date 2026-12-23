using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Node = DiatomDemo.TidalMVP.TidalNavigationNode;

namespace DiatomDemo.TidalMVP.Editor
{
    public sealed class TidalNavigationWindow : EditorWindow
    {
        enum Mode { Edit, Place, Link, Cut }
        Mode mode;
        Node selected;
        Vector2 scroll;
        bool preview, labels=true, areas=true;
        float water;
        readonly HashSet<Node> reachable = new();
        readonly HashSet<Node> connected = new();
        List<Node> nodes = new();
        static Scene Scene => SceneManager.GetActiveScene();
        static readonly Color green = new(.28f,1,.57f), blue = new(.22f,.7f,1),
            yellow = new(1,.74f,.14f), red = new(1,.27f,.26f);
        static readonly MethodInfo intersect = typeof(HandleUtility).GetMethod("IntersectRayMesh",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        [MenuItem("Tools/Diatom/Tidal MVP/建筑通路编辑器")]
        public static void Open()
        {
            var w = GetWindow<TidalNavigationWindow>("Tidal • 通路");
            w.minSize = new Vector2(365,420);
            w.Show();
        }

        void OnEnable()
        {
            SceneView.duringSceneGui += DrawScene;
            Undo.undoRedoPerformed += Refresh;
            EditorApplication.hierarchyChanged += Refresh;
            Refresh();
        }
        void OnDisable()
        {
            SceneView.duringSceneGui -= DrawScene;
            Undo.undoRedoPerformed -= Refresh;
            EditorApplication.hierarchyChanged -= Refresh;
            SceneView.RepaintAll();
        }
        void OnInspectorUpdate() { if (Application.isPlaying) Repaint(); }
        void OnSelectionChange()
        {
            if (mode == Mode.Edit && Selection.activeGameObject)
            {
                var n = Selection.activeGameObject.GetComponent<Node>();
                if (n && n.gameObject.scene == Scene) selected = n;
            }
            Repaint();
        }
        void Refresh()
        {
            nodes = Node.InScene(Scene);
            if (!selected || !nodes.Contains(selected)) selected = null;
            Repaint();
            SceneView.RepaintAll();
        }

        // Unity's editor mesh picker also works for imported meshes with Read/Write disabled.
        static bool Hit(MeshFilter f,Ray ray,out RaycastHit hit)
        {
            hit = default;
            if (!f || !f.sharedMesh || intersect == null) return false;
            object[] args = { ray, f.sharedMesh, f.transform.localToWorldMatrix, null };
            if (!(bool)intersect.Invoke(null,args)) return false;
            hit = (RaycastHit)args[3];
            return hit.normal.normalized.y > .5f;
        }
        static bool Surface(GameObject building,Vector3 position,out Vector3 result)
        {
            float nearest = float.PositiveInfinity;
            result = position;
            foreach (var f in building.GetComponentsInChildren<MeshFilter>())
            {
                var r = f.GetComponent<Renderer>();
                if (!r || !r.enabled) continue;
                var origin = new Vector3(position.x,r.bounds.max.y+1,position.z);
                if (!Hit(f,new Ray(origin,Vector3.down),out var h)) continue;
                float d = Mathf.Abs(position.y-h.point.y);
                if (d < nearest) { nearest = d; result = h.point; }
            }
            return !float.IsInfinity(nearest);
        }
        public static Node AddAt(GameObject go, Vector3 point)
        {
            var n = Undo.AddComponent<Node>(go);
            Undo.RecordObject(n,"添加通路节点");
            int last = 0;
            foreach (var item in Node.InScene(go.scene)) if (item!=n) last=Mathf.Max(last,item.order);
            n.order = last+1;
            n.nodeName = go.name;
            n.localLanding = go.transform.InverseTransformPoint(point);
            n.spawn = n.safePoint = n.allowTideControl = last==0;
            Save(n);
            return n;
        }
        static void Save(Node n)
        {
            EditorUtility.SetDirty(n);
            PrefabUtility.RecordPrefabInstancePropertyModifications(n);
            EditorSceneManager.MarkSceneDirty(n.gameObject.scene);
        }
        public static void Link(Node a,Node b,bool add)
        {
            if (!a || !b || a==b || a.gameObject.scene!=b.gameObject.scene) return;
            Undo.RecordObjects(new Object[]{a,b},add?"连接通路":"断开通路");
            a.connections.RemoveAll(x=>!x || x==b);
            b.connections.RemoveAll(x=>!x || x==a);
            if (add) { a.connections.Add(b); b.connections.Add(a); }
            Save(a); Save(b);
        }
        void SelectNode(Node n)
        {
            if (selected && n!=selected && (mode==Mode.Link || mode==Mode.Cut))
                Link(selected,n,mode==Mode.Link);
            selected=n;
            Refresh();
        }
        void Remove(Node n)
        {
            foreach (var b in nodes) if (b && b.Linked(n)) Link(n,b,false);
            Undo.DestroyObjectImmediate(n);
            selected=null;
            Refresh();
        }
        void Status()
        {
            reachable.Clear();
            connected.Clear();
            var queue = new Queue<Node>();
            var edges = new Dictionary<Node,List<Node>>();
            foreach (var n in nodes) if (n) edges[n]=new List<Node>();
            foreach (var n in nodes)
            {
                if (!n) continue;
                if (n.spawn && n.Dry(water)) { reachable.Add(n); queue.Enqueue(n); }
                foreach (var b in n.connections)
                {
                    if (!b || !edges.ContainsKey(b) || n==b) continue;
                    connected.Add(n); connected.Add(b);
                    edges[n].Add(b); edges[b].Add(n);
                }
            }
            while (queue.Count>0)
                foreach (var b in edges[queue.Dequeue()])
                    if (b.Dry(water) && reachable.Add(b)) queue.Enqueue(b);
        }
        Color State(Node n) => !n.Dry(water) ? red : !connected.Contains(n) ? Color.white :
            !reachable.Contains(n) ? yellow : n.safePoint ? blue : green;

        void OnGUI()
        {
            if (nodes.Exists(n=>!n || n.gameObject.scene!=Scene)) Refresh();
            var game = Object.FindAnyObjectByType<TidalMvpExperience>();
            var pool = game ? game.Pool : null;
            if (!pool) { EditorGUILayout.HelpBox("请打开 TidalRuins_MVP 场景。",MessageType.Info); return; }
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("建筑通路    /    "+Scene.name,EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            preview=GUILayout.Toggle(preview,"模拟水位",GUILayout.Width(84));
            if (!preview) water=pool.Level;
            using (new EditorGUI.DisabledScope(!preview))
                water=EditorGUILayout.Slider(water,Mathf.Min(pool.Level,pool.LowLevel),Mathf.Max(pool.Level,pool.HighLevel));
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button($"低潮 {pool.LowLevel:F2}")) { preview=true; water=pool.LowLevel; }
            if (GUILayout.Button($"开局 {pool.InitialLevel:F2}")) { preview=true; water=pool.InitialLevel; }
            if (GUILayout.Button($"高潮 {pool.HighLevel:F2}")) { preview=true; water=pool.HighLevel; }
            EditorGUILayout.EndHorizontal();
            Status();
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label($"出生点可达  {reachable.Count} / {nodes.Count}");
            if (GUILayout.Button("全景",GUILayout.Width(48)) && nodes.Count>0 && SceneView.lastActiveSceneView)
            {
                var bounds=new Bounds(nodes[0].Point,Vector3.zero);
                foreach (var n in nodes) bounds.Encapsulate(n.Point);
                SceneView.lastActiveSceneView.LookAt(bounds.center,Quaternion.Euler(54,15,0),Mathf.Max(3,bounds.extents.magnitude*1.12f));
            }
            labels=GUILayout.Toggle(labels,"名称"); areas=GUILayout.Toggle(areas,"范围");
            EditorGUILayout.EndHorizontal();
            GUILayout.Label("绿 可达    红 淹没或停用    黄 路径受阻    蓝 安全    白 孤立",EditorStyles.miniLabel);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                var oldMode=mode;
                mode=(Mode)GUILayout.Toolbar((int)mode,new[]{"选择 / 移动","点面新增","连接","断开"},GUILayout.Height(26));
                if (oldMode!=mode && mode!=Mode.Edit) selected=null;
                EditorGUILayout.HelpBox(mode==Mode.Edit?"点圆球选择节点。拖中心手柄贴面移动，拖边缘方块调范围。":
                    mode==Mode.Place?"点击建筑朝上的表面放置节点，Esc 结束。":
                    "点击两个圆球操作双向连接，可连续点选。Esc 结束。",MessageType.None);
                EditorGUILayout.BeginHorizontal();
                var go=Selection.activeGameObject;
                using(new EditorGUI.DisabledScope(!go || go.scene!=Scene))
                    if (GUILayout.Button("选中建筑 → 新增节点"))
                    {
                        var r=go.GetComponentInChildren<MeshRenderer>();
                        if (r && Surface(go,r.bounds.center,out var p)) { selected=AddAt(go,p); Refresh(); }
                        else { mode=Mode.Place; ShowNotification(new GUIContent("请在 Scene 点选可行走表面")); }
                    }
                if (GUILayout.Button("保存场景",GUILayout.Width(82))) EditorSceneManager.SaveScene(Scene);
                EditorGUILayout.EndHorizontal();
                if (nodes.FindAll(n=>n && n.spawn).Count!=1) EditorGUILayout.HelpBox("请选定唯一出生点。",MessageType.Warning);
                if (selected) Details();
            }
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach (var n in nodes)
            {
                if (!n) continue;
                EditorGUILayout.BeginHorizontal();
                var c=GUI.color; GUI.color=State(n); GUILayout.Label("●",GUILayout.Width(17)); GUI.color=c;
                if (GUILayout.Button($"{n.order:00}  {(n.spawn?"★ ":"")}{n.Label}   {n.FloodHeight:F2} m",selected==n?EditorStyles.helpBox:EditorStyles.label))
                { SelectNode(n); GUIUtility.ExitGUI(); }
                if (GUILayout.Button("定位",GUILayout.Width(46)))
                {
                    selected=n; mode=Mode.Edit;
                    SceneView.lastActiveSceneView?.Frame(new Bounds(n.Point,Vector3.one*3),false);
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();
            if (EditorGUI.EndChangeCheck()) { Repaint(); SceneView.RepaintAll(); }
        }
        void Details()
        {
            using var data=new SerializedObject(selected);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            void Field(string key,string title) => EditorGUILayout.PropertyField(data.FindProperty(key),new GUIContent(title));
            Field("nodeName","节点名称");
            Field("nodeType","建筑类型");
            Field("walkableArea","活动范围 X / Z");
            Field("facing","落地朝向 Y");
            Field("safePoint","备用出生点");
            Field("allowTideControl","允许调潮");
            if (data.ApplyModifiedProperties()) SceneView.RepaintAll();
            EditorGUILayout.LabelField($"自动淹没高度  {selected.FloodHeight:F2} m    ·    连接 {selected.connections.Count}");
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(selected.spawn?"★ 出生点":"设为出生点"))
                foreach (var n in nodes) { Undo.RecordObject(n,"更换出生点"); n.spawn=n==selected; Save(n); }
            if (GUILayout.Button("选择建筑")) Selection.activeGameObject=selected.gameObject;
            if (GUILayout.Button("删除节点")) { Remove(selected); GUIUtility.ExitGUI(); }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        void DrawLabels(SceneView view)
        {
            var occupied=new List<Rect>();
            var labelsToDraw=new List<(Rect rect,string text,Color color)>();
            var style=new GUIStyle(EditorStyles.whiteBoldLabel) { fontSize=11, alignment=TextAnchor.MiddleCenter };
            foreach(var n in nodes)
            {
                if (!n || view.camera.WorldToViewportPoint(n.Point).z<=0) continue;
                float size=HandleUtility.GetHandleSize(n.Point)*.13f;
                var point=HandleUtility.WorldToGUIPoint(n.Point+Vector3.up*(size+.08f));
                occupied.Add(new Rect(point.x-7,point.y-7,14,14));
            }
            foreach(var n in nodes)
            {
                if (!n || view.camera.WorldToViewportPoint(n.Point).z<=0) continue;
                float size=HandleUtility.GetHandleSize(n.Point)*.13f;
                var point=HandleUtility.WorldToGUIPoint(n.Point+Vector3.up*(size+.08f));
                string text=$"{n.order:00}  {n.Label}";
                float width=style.CalcSize(new GUIContent(text)).x+12;
                foreach(var offset in new[]{10f,-10f-width})
                {
                    var rect=new Rect(point.x+offset,point.y-9,width,18);
                    if (rect.x<0 || rect.xMax>view.position.width || occupied.Exists(r=>r.Overlaps(rect))) continue;
                    occupied.Add(rect);
                    labelsToDraw.Add((rect,text,State(n)));
                    break;
                }
            }
            Handles.BeginGUI();
            foreach (var label in labelsToDraw)
            {
                var r=label.rect;
                EditorGUI.DrawRect(r,new Color(.025f,.075f,.10f,.9f));
                EditorGUI.DrawRect(new Rect(r.x,r.y,3,r.height),label.color);
                GUI.Label(r,label.text,style);
            }
            Handles.EndGUI();
        }

        void DrawScene(SceneView view)
        {
            var e=Event.current;
            bool edit=!EditorApplication.isPlayingOrWillChangePlaymode;
            if (e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape)
            { mode=Mode.Edit; selected=null; e.Use(); Refresh(); }
            if (edit && mode==Mode.Place && !e.alt)
            {
                HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
                if (e.type==EventType.MouseDown && e.button==0)
                {
                    var go=HandleUtility.PickGameObject(e.mousePosition,false);
                    if (go && go.scene==Scene && Hit(go.GetComponent<MeshFilter>(),HandleUtility.GUIPointToWorldRay(e.mousePosition),out var hit))
                    { selected=AddAt(go,hit.point); Refresh(); }
                    else ShowNotification(new GUIContent("请选择朝上的建筑网格表面"));
                    e.Use();
                }
            }
            Status();
            using var scope=new Handles.DrawingScope(Color.white);
            foreach(var n in nodes)
            {
                if (!n) continue;
                var p=n.Point;
                foreach(var b in n.connections)
                {
                    if (!b || (n.order>b.order && b.connections.Contains(n))) continue;
                    Handles.color=!n.CanReach(b,water)?red:reachable.Contains(n)?green:yellow;
                    var line = Handles.color;
                    Handles.color = new Color(.02f,.08f,.12f,.85f);
                    Handles.DrawAAPolyLine(8,p+Vector3.up*.08f,b.Point+Vector3.up*.08f);
                    Handles.color = line;
                    Handles.DrawAAPolyLine(4,p+Vector3.up*.08f,b.Point+Vector3.up*.08f);
                }
                Handles.color=State(n);
                if (areas || selected==n) Handles.DrawWireCube(p,new Vector3(n.walkableArea.x,.045f,n.walkableArea.y));
                float size=HandleUtility.GetHandleSize(p)*.13f;
                var dot=p+Vector3.up*(size+.08f);
                if (selected==n) Handles.DrawWireDisc(p,Vector3.up,size*1.6f);

                if (mode!=Mode.Place && Handles.Button(dot,Quaternion.identity,size,size,Handles.SphereHandleCap))
                { SelectNode(n); return; }
            }
            if (labels && e.type==EventType.Repaint) DrawLabels(view);
            if (!edit || !selected || mode!=Mode.Edit) return;
            var pos=selected.Point;
            EditorGUI.BeginChangeCheck();
            var moved=Handles.PositionHandle(pos,Quaternion.identity);
            if (EditorGUI.EndChangeCheck() && Surface(selected.gameObject,moved,out var snapped))
            {
                Undo.RecordObject(selected,"移动通路落点");
                selected.localLanding=selected.transform.InverseTransformPoint(snapped);
                Save(selected); Repaint();
            }
            foreach (var axis in new[]{Vector3.right,Vector3.forward})
            {
                var a=selected.walkableArea;
                var h=pos+axis*(axis.x==1?a.x:a.y)*.5f;
                EditorGUI.BeginChangeCheck();
                Handles.color=Color.yellow;
                var movedEdge=Handles.Slider(h,axis,HandleUtility.GetHandleSize(h)*.075f,Handles.CubeHandleCap,.05f);
                if (!EditorGUI.EndChangeCheck()) continue;
                Undo.RecordObject(selected,"调整活动范围");
                float length=Mathf.Max(.45f,2*Vector3.Dot(movedEdge-pos,axis));
                if(axis.x==1) a.x=length; else a.y=length;
                selected.walkableArea=a;
                Save(selected); Repaint();
            }
        }
    }
}
