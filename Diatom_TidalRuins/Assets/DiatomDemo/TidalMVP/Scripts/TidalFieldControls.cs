using System.Collections.Generic;
using DiatomDemo.M02;
using DiatomDemo.Feedback;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DiatomDemo.TidalMVP
{
    // Scene-local adapter. Only the child controls ride the tide. Field, range and arrows stay together.
    internal sealed class TidalFieldControls
    {
        private sealed class Buoy
        {
            public readonly SpatialInfluenceField field;
            public readonly XRGrabInteractable grab;
            public readonly SpatialFieldSwitch toggle;
            public readonly Transform handle, stem;
            public readonly XRSimpleInteractable button;
            public readonly Renderer buttonRenderer, handleRenderer;
            public Transform attach;
            public Vector3 before;
            public Quaternion orientation;
            public TidalFeedbackBinder.Motion motion;
            public Vector3 grabStart, fieldStart;
            public Quaternion handStart, rotationStart;

            public Buoy(SpatialInfluenceField source, Transform markerStem)
            {
                field = source;
                stem = markerStem;
                grab = source.GetComponent<XRGrabInteractable>();
                toggle = source.GetComponentInChildren<SpatialFieldSwitch>();
                button = toggle.GetComponent<XRSimpleInteractable>();
                handle = grab.colliders[0].transform;
                handleRenderer = handle.GetComponent<Renderer>();
                buttonRenderer = toggle.GetComponent<Renderer>();
                // Keep template selection/attach policies. Project the hand delta ourselves.
                grab.trackPosition = false;
                grab.trackRotation = false;
                grab.trackScale = false;
                grab.throwOnDetach = false;
                handle.localScale = Vector3.one * .29f;
                toggle.transform.localScale = Vector3.one * .22f;
            }

            public void Float(float level, float lift, float minHeight, float spacing)
            {
                var p = field.transform.position;
                float center = p.y;
                p.y = Mathf.Max(minHeight, Mathf.Max(level, center) + lift);
                if (stem)
                {
                    float length = p.y + spacing - center;
                    stem.position = new Vector3(p.x, center + length * .5f, p.z);
                    stem.localScale = new Vector3(.018f, length * .5f, .018f);
                }
                handle.position = p;
                toggle.transform.position = p + Vector3.up * spacing;
            }

            public void TrackHand()
            {
                if (!grab.isSelected) { attach = null; return; }
                Transform hand = grab.interactorsSelecting[0].GetAttachTransform(grab);
                if (!hand) return;
                if (attach != hand)
                {
                    attach = hand;
                    grabStart = hand.position;
                    handStart = hand.rotation;
                    fieldStart = field.transform.position;
                    rotationStart = field.transform.rotation;
                }
                var delta = hand.position - grabStart;
                delta.y = 0;
                float yaw = (hand.rotation * Quaternion.Inverse(handStart)).eulerAngles.y;
                field.transform.SetPositionAndRotation(fieldStart + delta, Quaternion.AngleAxis(yaw, Vector3.up) * rotationStart);
            }
        }

        private readonly List<Buoy> items = new();
        private readonly HashSet<Collider> gates = new();
        private readonly RaycastHit[] hits = new RaycastHit[48];
        private readonly MaterialPropertyBlock tint = new();
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private Buoy drag;
        private Plane plane;
        private Vector3 offset;
        private bool rotating;

        public TidalFieldControls(SpatialInfluenceField[] fields, Transform root, Collider[] fieldGates, GameObject[] tideGates)
        {
            var markers = root.Find("05_Art/ReferenceMarkers");
            for (int i = 0; i < fields.Length; i++)
            {
                if (!fields[i]) continue;
                string prefix = $"FieldHint{i + 1:00}_";
                var oldMarker = markers ? markers.Find(prefix + "Buoy") : null;
                if (oldMarker) oldMarker.gameObject.SetActive(false);
                items.Add(new Buoy(fields[i], markers ? markers.Find(prefix + "Stem") : null));
            }
            foreach (var gate in fieldGates) gates.Add(gate);

            // Physics still blocks walking. XRI Near/Far and desktop rays skip invisible player rails.
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
            {
                if (c.name.StartsWith("SafetyRail_") || c.name.StartsWith("Rail_") ||
                    (c.transform.parent && c.transform.parent.name == "SafetyRails") ||
                    System.Array.IndexOf(tideGates, c.gameObject) >= 0)
                    c.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
            }
        }

        public void Cancel() => drag = null;

        public void Tick(Camera view, float level, float lift, float minHeight, float spacing, float reach, TidalFeedbackBinder cues)
        {
            foreach (var item in items)
            {
                item.before = item.field.transform.position;
                item.orientation = item.field.transform.rotation;
                if (!view) item.TrackHand();
                item.Float(level, lift, minHeight, spacing);
            }

            Buoy hover = null;
            bool button = false;
            var mouse = Mouse.current;
            if (view && mouse != null)
            {
                var pos = mouse.position.ReadValue();
                Ray ray = view.ScreenPointToRay(pos);
                if (view.pixelRect.Contains(pos))
                    hover = Pick(view, pos, reach, out button);

                if (mouse.leftButton.wasPressedThisFrame && hover != null)
                {
                    if (button)
                    {
                        hover.toggle.Toggle();
                        hover.toggle.GetComponent<DiatomDemo.Feedback.FeedbackEmitter>()?.Emit();
                    }
                    else
                    {
                        rotating = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
                        plane = new Plane(Vector3.up, hover.handle.position);
                        if (plane.Raycast(ray, out float t))
                        {
                            drag = hover;
                            offset = hover.field.transform.position - ray.GetPoint(t);
                        }
                    }
                }
                if (!mouse.leftButton.isPressed || !Application.isFocused) Cancel();
                if (drag != null)
                {
                    Transform tr = drag.field.transform;
                    if (rotating)
                        tr.Rotate(Vector3.up, mouse.delta.ReadValue().x * .55f, Space.World);
                    else if (plane.Raycast(ray, out float t) && t <= reach)
                    {
                        Vector3 target = ray.GetPoint(t) + offset;
                        target.y = tr.position.y;
                        if (!Blocked(view.transform.position, target + Vector3.up * (drag.handle.position.y - target.y)))
                            tr.position = target;
                    }
                }
                var focus = drag ?? hover;
                float wheel = mouse.scroll.ReadValue().y;
                if (focus != null && wheel != 0)
                {
                    Vector3 p = focus.field.transform.position;
                    p.y = Mathf.Clamp(p.y + Mathf.Sign(wheel) * .05f, -1.5f, .15f);
                    focus.field.transform.position = p;
                }
            }

            foreach (var item in items)
            {
                if (cues && cues.root && (view ? item == drag : item.grab.isSelected))
                {
                    var hand = view ? FeedbackHand.None :
                        cues.root.Haptics.Resolve(item.grab.interactorsSelecting[0].transform);
                    Transform tr = item.field.transform;
                    float angle = Vector3.SignedAngle(item.orientation * Vector3.right, tr.right, Vector3.up);
                    item.motion.Step(cues,tr.position - item.before,angle,item.handle.position,hand);
                }
                else item.motion = default;
                bool point = item == hover;
                Paint(item.buttonRenderer, (point && button) || item.button.isHovered
                    ? Color.white : item.field.FieldEnabled ? new Color(.12f, 1f, .35f) : new Color(1f, .37f, .06f));
                Paint(item.handleRenderer, (point && !button) || item == drag || item.grab.isHovered || item.grab.isSelected
                    ? Color.white : new Color(.05f, .83f, 1f));
            }
        }

        private void Paint(Renderer target, Color color)
        {
            target.GetPropertyBlock(tint);
            tint.SetColor(BaseColor, color);
            target.SetPropertyBlock(tint);
        }

        private Buoy Pick(Camera view, Vector2 mouse, float reach, out bool button)
        {
            button = false;
            Buoy best = null;
            float score = float.PositiveInfinity;
            foreach (var item in items)
            for (int i = 0; i < 2; i++)
            {
                var part = i == 0 ? item.handle : item.toggle.transform;
                var screen = view.WorldToScreenPoint(part.position);
                if (screen.z <= 0 || Vector3.Distance(view.transform.position, part.position) > reach) continue;
                float radius = Vector3.Distance(screen, view.WorldToScreenPoint(part.position + view.transform.right * .17f));
                float distance = Vector2.Distance(mouse, screen);
                if (distance > Mathf.Max(18f, radius + 6f) || distance >= score) continue;
                if (Blocked(view.transform.position, part.position)) continue;
                score = distance;
                best = item;
                button = i == 1;
            }
            return best;
        }

        private bool Blocked(Vector3 from, Vector3 to)
        {
            Vector3 line = to - from;
            int n = Physics.RaycastNonAlloc(from, line.normalized, hits, line.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c is CharacterController || gates.Contains(c) || c.GetComponentInParent<SpatialInfluenceField>()) continue;
                return true;
            }
            return false;
        }
    }
}
