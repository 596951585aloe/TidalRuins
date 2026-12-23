using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using Node = DiatomDemo.TidalMVP.TidalNavigationNode;

namespace DiatomDemo.TidalMVP
{
    public sealed partial class TidalMvpExperience
    {
        [Header("Navigation")]
        [UnityEngine.Serialization.FormerlySerializedAs("landingHighWest")]
        [SerializeField] GameObject landingTemplate;
        [SerializeField] Material landingMaterial;
        [SerializeField, Min(1f), Tooltip("脚底低于全图最低通路多少米后触发坠落回传")]
        float fallRecoveryDepth = 5f;
        float lowestWalkway = float.PositiveInfinity;
        readonly List<Node> nodes = new();
        readonly List<GameObject> targets = new();
        readonly List<GameObject> floors = new();
        readonly List<(Node a,Node b,GameObject ramp)> paths = new();
        Transform navRoot;
        int branch = -1, branchTarget = -1;
        public string BranchName => CanUseLanding(branchTarget) ? nodes[branchTarget].Label : null;
        XRBodyTransformer xrMotion;
        Vector3 beforeMotion;
        public Node Station => currentStation >= 0 && currentStation < nodes.Count ? nodes[currentStation] : null;
        public int StationCount => nodes.Count;
        public bool RouteDry => Station && Station.Dry(TideLevel);
        public bool CanUseLanding(int i) => Station && i >= 0 && i < nodes.Count && Station.CanReach(nodes[i], TideLevel);
        bool IsPlayerOnHighGround() => RouteDry && Station.allowTideControl && Station.Contains(Feet);

        GameObject Floor(string label, Vector3 top, Quaternion rotation, Vector3 size)
        {
            var go = new GameObject(label);
            go.layer = LayerMask.NameToLayer("Ignore Raycast");
            go.transform.SetParent(navRoot,false);
            go.transform.SetPositionAndRotation(top,rotation);
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.center = Vector3.down * size.y * .5f;
            return go;
        }

        void BuildNavigation()
        {
            navRoot = new GameObject("Tidal • Walkable").transform;
            navRoot.SetParent(transform,true);
            foreach (var n in Node.InScene(gameObject.scene))
            {
                if (!n.isActiveAndEnabled) continue;
                nodes.Add(n);
                lowestWalkway = Mathf.Min(lowestWalkway, n.Point.y);
                var area = n.walkableArea;
                floors.Add(Floor(n.Label,n.Point,Quaternion.identity,new Vector3(area.x,.12f,area.y)));
                GameObject target = null;
                if (landingTemplate)
                {
                    target = Instantiate(landingTemplate,n.Point,Quaternion.Euler(0,n.facing,0),navRoot);
                    target.name = "Landing • " + n.Label;
                    var col = target.GetComponent<BoxCollider>();
                    col.size = new Vector3(Mathf.Min(1.4f,area.x),.025f,Mathf.Min(1.4f,area.y));
                    col.center = Vector3.up*.013f;
                    target.GetComponent<TeleportationAnchor>().teleportAnchorTransform = target.transform;
                    if (landingMaterial)
                    {
                        var ring = target.AddComponent<LineRenderer>();
                        ring.useWorldSpace = false;
                        ring.sharedMaterial = landingMaterial;
                        ring.loop = true;
                        ring.widthMultiplier = .045f;
                        ring.positionCount = 32;
                        float radius = Mathf.Min(.42f,area.x*.42f,area.y*.42f);
                        for (int i=0;i<ring.positionCount;i++)
                        {
                            float angle = i*Mathf.PI*2/ring.positionCount;
                            ring.SetPosition(i,new Vector3(Mathf.Cos(angle)*radius,.07f,Mathf.Sin(angle)*radius));
                        }
                    }
                    target.SetActive(false);
                }
                targets.Add(target);
            }
            // Short sloped strips give uncollided art a continuous walk surface.
            // Very steep or vertically stacked links remain teleport-only.
            var seen = new HashSet<(Node,Node)>();
            foreach (var a in nodes)
            foreach (var b in a.connections)
            {
                if (!b || a == b || !nodes.Contains(b) || seen.Contains((b,a)) || !seen.Add((a,b))) continue;
                var d = b.Point - a.Point;
                if (d.sqrMagnitude < .01f || Mathf.Abs(d.normalized.y) > .70f) continue;
                float width = Mathf.Min(1.4f,a.walkableArea.x,a.walkableArea.y,b.walkableArea.x,b.walkableArea.y);
                paths.Add((a,b,Floor(a.Label+" ↔ "+b.Label,(a.Point+b.Point)*.5f,Quaternion.LookRotation(d),
                    new Vector3(width,.1f,d.magnitude+.03f))));
            }
            if (nodes.Count == 0) Debug.LogWarning("[Tidal] 请在通路窗口添加建筑节点。",this);
        }

        int SpawnIndex()
        {
            int i = nodes.FindIndex(n=>n.spawn && n.Dry(TideLevel));
            if (i < 0) i = nodes.FindIndex(n=>n.safePoint && n.Dry(TideLevel));
            return i >= 0 ? i : nodes.FindIndex(n=>n.Dry(TideLevel));
        }

        public bool TryTeleportToStation(int destination)
        {
            if (!CanUseLanding(destination)) return false;
            MovePlayerToStation(destination,false);
            UpdateAccessState();
            return true;
        }

        // A single plane under the entire route. Head motion, water and time
        // outside a node never trigger recovery on their own.
        void RecoverDeepFall()
        {
            if (nodes.Count == 0 || Feet.y >= lowestWalkway - Mathf.Max(1f, fallRecoveryDepth))
                return;

            int landing = RouteDry ? currentStation : SpawnIndex();
            if (landing < 0) return;
            if (!desktopMode)
            {
                var gravity = xrOriginRoot.GetComponentInChildren<GravityProvider>(true);
                if (gravity) gravity.ResetFallForce();
            }
            MovePlayerToStation(landing, false, preserveView: true);
            UpdateAccessState();
        }

        void MovePlayerToStation(int index,bool resetYaw,bool preserveView = false)
        {
            if (index < 0 || index >= nodes.Count || !xrOriginRoot) return;
            var n = nodes[index];
            controls?.Cancel();
            if (Body) Body.enabled = false;
            if (!preserveView && (resetYaw || desktopMode)) Player.rotation = Quaternion.Euler(0,n.facing,0);
            var offset = desktopMode ? Vector3.zero : Vector3.ProjectOnPlane(xrCamera.transform.position-Player.position,Vector3.up);
            Player.position = n.Point + Vector3.up*.035f - offset;
            if (Body) Body.enabled = true;
            verticalVelocity = 0;
            if (!preserveView) desktopPitch = 18f;
            if (!preserveView && desktopMode && overviewCamera)
                overviewCamera.transform.localRotation = Quaternion.Euler(desktopPitch,0,0);
            branch = branchTarget = -1;
            currentStation = index;
            notice = n.Label;
            Physics.SyncTransforms();
        }

        Vector3 Feet => desktopMode ? Player.position :
            new Vector3(xrCamera.transform.position.x,Player.position.y,xrCamera.transform.position.z);

        // Project only the step beyond an edge. The component parallel to the edge
        // survives, so the player can slide along a platform or a diagonal ramp.
        Vector3 LimitToWalkway(Vector3 desired)
        {
            if (!Station) return Feet;
            float margin = Body ? Mathf.Min(.12f,Body.radius) : .1f;
            float closest = float.PositiveInfinity;
            Vector3 allowed = Feet;

            void Consider(Vector3 point)
            {
                var offset = point - desired;
                if (Mathf.Abs(offset.y) > .55f) return;
                float distance = offset.x*offset.x + offset.z*offset.z;
                if (distance >= closest) return;
                closest = distance;
                allowed = point;
            }

            for (int i=0;i<nodes.Count;i++)
            {
                if (i != currentStation && !CanUseLanding(i)) continue;
                var n = nodes[i];
                var half = Vector2.Max(Vector2.zero,n.walkableArea*.5f - Vector2.one*margin);
                var c = n.Point;
                Consider(new Vector3(Mathf.Clamp(desired.x,c.x-half.x,c.x+half.x),c.y,
                    Mathf.Clamp(desired.z,c.z-half.y,c.z+half.y)));
            }
            foreach (var path in paths)
            {
                if (!path.ramp.activeSelf || (path.a != Station && path.b != Station)) continue;
                var start = path.a.Point;
                var d = path.b.Point - start;
                var side = Vector3.Cross(Vector3.up,d).normalized;
                var delta = desired - start;
                float t = Mathf.Clamp01((delta.x*d.x + delta.z*d.z)/(d.x*d.x + d.z*d.z));
                float half = Mathf.Max(0,path.ramp.GetComponent<BoxCollider>().size.x*.5f-margin);
                Consider(start + d*t + side*Mathf.Clamp(Vector3.Dot(delta,side),-half,half));
            }
            allowed.y = desired.y;
            return allowed;
        }

        void BindWalkBoundary()
        {
            if (!xrOriginRoot) return;
            xrMotion = xrOriginRoot.GetComponentInChildren<XRBodyTransformer>(true);
            if (!xrMotion) return;
            xrMotion.beforeApplyTransformations += BeforeXRMove;
            xrMotion.afterApplyTransformations += AfterXRMove;
        }

        void UnbindWalkBoundary()
        {
            if (!xrMotion) return;
            xrMotion.beforeApplyTransformations -= BeforeXRMove;
            xrMotion.afterApplyTransformations -= AfterXRMove;
        }

        void BeforeXRMove(XRBodyTransformer source)
        {
            if (!desktopMode) beforeMotion = Feet;
        }

        void AfterXRMove(ApplyBodyTransformationsEventArgs args)
        {
            if (desktopMode || !Station) return;
            var feet = Feet;
            var delta = Vector3.ProjectOnPlane(feet-beforeMotion,Vector3.up);
            // Do not counteract physical headset movement or move a stationary camera.
            if (delta.sqrMagnitude < 1e-10f) return;
            var correction = LimitToWalkway(feet) - feet;
            if (Vector3.Dot(correction,delta)<0)
                Player.position += Vector3.ClampMagnitude(correction,delta.magnitude);
            UpdateStation();
        }

        void UpdateStation()
        {
            Vector3 p = Feet;
            int best = currentStation;
            float score = float.MaxValue;
            for (int i=0;i<nodes.Count;i++)
            {
                var n = nodes[i];
                if (i != currentStation && !CanUseLanding(i)) continue;
                if (!n.Contains(p)) continue;
                float dist = (p-n.Point).sqrMagnitude;
                if (dist < score) { best = i; score = dist; }
            }
            if (currentStation != best) branch = branchTarget = -1;
            currentStation = best;
        }

        void UpdateAccessState()
        {
            for (int i=0;i<nodes.Count;i++)
            {
                bool open = CanUseLanding(i);
                if (targets[i] && targets[i].activeSelf != open) targets[i].SetActive(open);
                bool dry = nodes[i].Dry(TideLevel);
                if (floors[i].activeSelf != dry) floors[i].SetActive(dry);
            }
            foreach (var path in paths)
            {
                bool open = path.a.Dry(TideLevel) && path.b.Dry(TideLevel);
                if (path.ramp.activeSelf != open) path.ramp.SetActive(open);
            }
        }

        void NavigationKeys(Keyboard keyboard)
        {
            for (int i=0;i<9;i++)
                if (keyboard[(Key)((int)Key.Digit1+i)].wasPressedThisFrame) TryTeleportToStation(i);
            int direction = keyboard.pageDownKey.wasPressedThisFrame ? 1 : keyboard.pageUpKey.wasPressedThisFrame ? -1 : 0;
            if (direction != 0)
                for (int i=currentStation+direction;i>=0 && i<nodes.Count;i+=direction)
                    if (TryTeleportToStation(i)) break;
            // Traverse branches even when multiple destinations have a higher order.
            if (keyboard.tabKey.wasPressedThisFrame && Station)
            {
                int count = 0;
                for (int i=0;i<nodes.Count;i++) if (CanUseLanding(i)) count++;
                if (count>0)
                {
                    branch = (branch+1)%count;
                    int k=0;
                    for (int i=0;i<nodes.Count;i++)
                        if (CanUseLanding(i) && k++==branch) { branchTarget=i; break; }
                }
            }
            if (keyboard.enterKey.wasPressedThisFrame && branchTarget>=0)
                TryTeleportToStation(branchTarget);
            if (Mouse.current != null && Mouse.current.middleButton.wasPressedThisFrame)
            {
                var ray = overviewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
                if (Physics.Raycast(ray,out var hit,100f))
                    TryTeleportToStation(targets.IndexOf(hit.collider.gameObject));
            }
        }
    }
}
