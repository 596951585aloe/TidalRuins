using DiatomDemo.Feedback;
using System;
using Diatom.Tides;
using DiatomDemo.L01;
using DiatomDemo.M01;
using DiatomDemo.M02;
using DiatomDemo.M03;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using UnityEngine.XR;

namespace DiatomDemo.TidalMVP
{
    /// <summary>
    /// M05/M06 integration for the Tidal Ruins MVP.
    /// TidePool remains the single water-level source. This component adds safe movement,
    /// reachable teleport destinations, a water-aware habitat box and a desktop test driver.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed partial class TidalMvpExperience : MonoBehaviour
    {
        [Header("Cameras and player")]
        [SerializeField] private TidePool tidePool;
        [SerializeField] private Camera overviewCamera;
        [SerializeField] private AudioListener overviewListener;
        [SerializeField] private Camera xrCamera;
        [SerializeField] private AudioListener xrListener;
        [SerializeField] private GameObject xrOriginRoot;
        [SerializeField] private CharacterController characterController;
        [SerializeField] private GameObject[] tideGates = Array.Empty<GameObject>();
        [SerializeField, Min(0.01f)] private float walkSpeed = 2.0f;
        [Header("M06 habitat")]
        [SerializeField] private FlockGroup flockGroup;
        [SerializeField] private FlockEnvironment flockEnvironment;
        [SerializeField] private SurfaceAttachment surfaceAttachment;
        [SerializeField] private AttachableSurface targetSurface;
        [SerializeField] private GameObject sourceEditPreview;
        [SerializeField, Tooltip("Optional basin geometry. Defaults to the M04 basin.")]
        private Transform basinGeometry;
        [SerializeField, Min(.005f)] private float agentRadius = .033f;
        [SerializeField, Min(0f)] private float bedClearance = .01f;
        private TidalHabitat habitat;
        [SerializeField] private Vector3 highHabitatCenter = new(0f, 0f, 0.75f);
        [SerializeField] private Vector3 highHabitatExtents = new(1.85f, 0.18f, 2.30f);

        [Header("Existing generic fields")]
        [SerializeField] private SpatialInfluenceField[] fields = Array.Empty<SpatialInfluenceField>();
        [SerializeField] private LevelTool[] fieldTools = Array.Empty<LevelTool>();
        [SerializeField] private Collider[] fieldGates = Array.Empty<Collider>();
        [SerializeField] private Vector3[] fieldGateCoveragePoints = Array.Empty<Vector3>();

        public TidePool Pool => tidePool;


        [Header("Final ebb")]
        [SerializeField, Min(.1f)] private float formationSeconds = 5f;
        [Tooltip("World-space target pool. Exclude the end of the slide that reaches into the spawn pool.")]
        [SerializeField] private Bounds slideCaptureRegion = new(new Vector3(1.25f, 0f, 1.75f), new Vector3(1.7f, 2f, 2.4f));
        private readonly TidalCrust crust = new();
        private int stableCount;
        private float lowestContact, highestContact;
        private bool ebbRequested;
        public bool ColonyReady => stableCount >= Mathf.Max(1, cues ? cues.stableSamples : 3);
        public bool NeedsWater => ColonyReady && !ebbRequested && TideLevel <= highestContact + .04f;
        public bool FinalEbb => ebbRequested && !Forming && !Completed;
        public bool Forming { get; private set; }
        public float Formation { get; private set; }
        public bool Completed => Formation >= 1f;

        private void OnDestroy() => crust.Dispose();

        [Header("M07 · Surface response")]
        [SerializeField] private TidalWaterFeedback waterFeedback = new();

        // Publish after TidePool.Update so the water retains all existing material overrides.
        private void LateUpdate() => waterFeedback.Draw(tidePool, fields);
        public TidalFeedbackBinder cues;
        private void OnEnable()
        {
            if (surfaceAttachment) surfaceAttachment.Attached += OnAttached;
            BindWalkBoundary();
        }

        private void OnAttached(AttachmentChange change)
        {
            if (cues && (!targetSurface || change.Surface == targetSurface)) cues.Contact(change);
        }

        private void OnDisable()
        {
            if (surfaceAttachment) surfaceAttachment.Attached -= OnAttached;
            UnbindWalkBoundary();
            waterFeedback.Clear();
            if (soundscape) soundscape.Silence();
            if (feedback) feedback.SetWater(0);
        }

        [Header("Desktop HUD")]
        [SerializeField] private bool showHud = true;
        [SerializeField] private bool useWorldUI = true;
        public TidalHintLayout hintLayout = new();
        private TidalInterface worldUI;

        public FeedbackRoot feedback;
        public TidalSoundscape soundscape;
        private Vector3 colonyCenter;
        private float levelVelocity;
        private int heldDirection;
        private float tideTarget;
        private int currentStation = -1;
        private int attachedCount;
        private int looseCount;
        private float probeTimer;
        private float verticalVelocity;
        private float desktopPitch;
        private bool desktopMode;
        private string notice = "已恢复高潮初始状态。";
        private GUIStyle hudLabel;
        private GUIStyle hudTitle;

        public float TideLevel => tidePool != null ? tidePool.Level : 0f;
        public int CurrentStation => currentStation;
        public int AttachedCount => attachedCount;

        private void Awake()
        {
            if (!tidePool)
                tidePool = FindAnyObjectByType<TidePool>();

            if (tidePool)
            {
                tidePool.gameplayLevel = tidePool.InitialLevel;
                tidePool.tideController = this;
            }
            var legacy = GetComponentInParent<SpatialFieldDesktopTool>();
            if (legacy) legacy.enabled = false;
            overviewCamera.enabled = false;
            if (overviewListener) overviewListener.enabled = false;
            if (HasDisplay()) EnterXR();
            else EnterDesktop();

            if (targetSurface && targetSurface.SurfaceCollider is MeshCollider slide)
            {
                targetSurface.CaptureRegion = slideCaptureRegion;
                crust.Bind(slide, flockGroup);
            }
            if (hintLayout.showKeyLabels) TidalKeyLabels.Install(xrOriginRoot.transform);
            if (useWorldUI)
            {
                var template = Resources.Load<GameObject>("TidalTextButton");
                if (template)
                {
                    worldUI = gameObject.AddComponent<TidalInterface>();
                    worldUI.Init(this,fields,xrOriginRoot.transform,desktopMode ? overviewCamera : xrCamera,desktopMode,template, targetSurface ? targetSurface.transform : null);
                }
            }
            controls = new TidalFieldControls(fields, transform.root, fieldGates, tideGates);
        }

        [Header("Surface controls")]
        [SerializeField, Range(.14f,.5f)] private float buoyClearance = .2f;
        [SerializeField, Tooltip("Keep the controls visible above the deck edge at low tide.")]
        private float minimumHandleY = .70f;
        [SerializeField, Range(.32f,.65f)] private float switchSpacing = .38f;
        [SerializeField, Range(2f,8f)] private float interactionDistance = 4.2f;
        private TidalFieldControls controls;
        private GameObject desktopRoot;
        private CharacterController desktopBody;
        private Transform Player => desktopMode ? desktopRoot.transform : xrOriginRoot.transform;
        private CharacterController Body => desktopMode ? desktopBody : characterController;
        private readonly List<XRDisplaySubsystem> displays = new();

        private bool HasDisplay()
        {
            SubsystemManager.GetSubsystems(displays);
            foreach (var display in displays)
                if (display.running) return true;
            return XRSettings.isDeviceActive;
        }

        private void EnterDesktop()
        {
            desktopMode = true;
            xrOriginRoot.SetActive(false);
            desktopRoot = new GameObject("Tidal Desktop Player");
            desktopBody = desktopRoot.AddComponent<CharacterController>();
            desktopBody.height = 1.75f;
            desktopBody.center = Vector3.up * .875f;
            desktopBody.radius = characterController.radius;
            desktopBody.stepOffset = characterController.stepOffset;
            desktopBody.slopeLimit = characterController.slopeLimit;
            overviewCamera.transform.SetParent(desktopRoot.transform, false);
            overviewCamera.transform.localPosition = Vector3.up * 1.6f;
            overviewCamera.nearClipPlane = .04f;
            overviewCamera.fieldOfView = 65f;
            overviewCamera.stereoTargetEye = StereoTargetEyeMask.None;
            overviewCamera.enabled = true;
            if (overviewListener) overviewListener.enabled = true;
        }

        private void EnterXR()
        {
            if (desktopRoot)
            {
                controls?.Cancel();
                desktopRoot.SetActive(false);
                xrOriginRoot.transform.SetPositionAndRotation(desktopRoot.transform.position, desktopRoot.transform.rotation);
            }
            desktopMode = false;
            xrCamera.enabled = true;
            if (xrListener) xrListener.enabled = true;
            xrOriginRoot.SetActive(true);
        }

        private void Start()
        {
            BuildNavigation();
            if (flockGroup && flockEnvironment && surfaceAttachment)
            {
                if (!basinGeometry) basinGeometry = transform.root.Find("02_Basin");
                habitat = flockGroup.gameObject.AddComponent<TidalHabitat>();
                habitat.Initialize(flockGroup.Motion, surfaceAttachment, basinGeometry,
                    highHabitatCenter.y - highHabitatExtents.y);
            }
            ResetExperience();
        }

        private void Update()
        {
            if (!tidePool || !xrOriginRoot)
                return;

            // OpenXR may finish initialization several frames after Awake.
            if (desktopMode && HasDisplay()) EnterXR();
            RecoverDeepFall();
            if (worldUI && worldUI.BeforeInput(desktopMode ? overviewCamera : xrCamera,desktopMode,currentStation))
            {
                controls.Cancel();
                if (soundscape) soundscape.Silence();
                return;
            }
            if (desktopMode)
                UpdateDesktopInput();
            else
                UpdateXrTideInput();

            UpdateTide();
            UpdateStation();
            controls.Tick(desktopMode ? overviewCamera : null, TideLevel, buoyClearance, minimumHandleY, switchSpacing, interactionDistance, cues);
            UpdateHabitat();
            UpdateAccessState();
            UpdateFieldGates();

            probeTimer -= Time.deltaTime;
            if (!Forming && !Completed && probeTimer <= 0f)
            {
                probeTimer = 0.20f;
                RefreshAttachmentCount();
                int required = Mathf.Max(1, cues ? cues.colonySize : 5);
                stableCount = attachedCount >= required ? stableCount + 1 : 0;
                if (!ColonyReady) ebbRequested = false;
                if (ebbRequested && TideLevel < lowestContact - .04f)
                {
                    Forming = true;
                    if (habitat) habitat.SealedSurface = targetSurface;
                }
                if (cues) cues.SampleColony(attachedCount, targetSurface ? targetSurface.transform : null);
            }
            if (Forming)
            {
                Formation = Mathf.MoveTowards(Formation, 1f, Time.deltaTime / Mathf.Max(.1f, formationSeconds));
                crust.Grow(Formation);
                if (Completed)
                {
                    Forming = false;
                    notice = "新岩层已形成，关卡完成。";
                    if (worldUI) worldUI.Finish();
                }
            }
            if (soundscape && soundscape.isActiveAndEnabled)
            {
                var listener = desktopMode ? overviewListener : xrListener;
                if (listener && listener.isActiveAndEnabled)
                    soundscape.Mix(listener.transform.position,TideLevel,Mathf.InverseLerp(tidePool.LowLevel,tidePool.HighLevel,TideLevel),
                        levelVelocity,attachedCount,colonyCenter,ColonyReady && !Forming && !Completed,Time.deltaTime);
                else soundscape.Silence();
            }
        }

        public void ResetExperience()
        {
            if (!tidePool || !xrOriginRoot)
                return;

            controls.Cancel();
            waterFeedback.Clear();
            crust.Clear();
            if (habitat) habitat.SealedSurface = null;
            stableCount = 0;
            probeTimer = Formation = 0;
            ebbRequested = Forming = false;
            tideTarget = tidePool.gameplayLevel = tidePool.InitialLevel;
            levelVelocity = 0;
            tidePool.Apply();
            if (worldUI) worldUI.ResetHints();
            if (feedback) feedback.ResetFeedback();
            if (fieldTools != null)
            {
                foreach (LevelTool tool in fieldTools)
                {
                    if (tool)
                        tool.ReturnHome();
                }
            }
            if (fields != null)
            {
                foreach (SpatialInfluenceField field in fields)
                {
                    if (field)
                        field.SetFieldEnabled(false);
                }
            }
            UpdateFieldGates();

            MovePlayerToStation(SpawnIndex(), true);
            UpdateHabitat();
            Physics.SyncTransforms();

            if (Application.isPlaying && flockGroup)
                flockGroup.ResetSwarm();

            if (sourceEditPreview)
                sourceEditPreview.SetActive(false);

            attachedCount = 0;
            looseCount = flockGroup ? flockGroup.Population : 0;
            if (cues) cues.ResetState(RouteDry);
            UpdateAccessState();
        }

        private void RequestTide(int direction, FeedbackHand hand = FeedbackHand.None, bool first = true)
        {
            if (Forming || Completed) return;
            if (!IsPlayerOnHighGround())
            {
                if (feedback && first) feedback.Play(feedback.warning, transform.position, hand);
                if (worldUI) worldUI.Warn();
                notice = "请移动到允许调潮的平台。";
                return;
            }

            if (direction > 0) ebbRequested = false;
            else if (first && ColonyReady && !NeedsWater) ebbRequested = true;
            float target = direction < 0 ? tidePool.LowLevel : tidePool.HighLevel;
            if ((direction < 0 && TideLevel <= target) || (direction > 0 && TideLevel >= target))
                return;

            if (feedback && !Mathf.Approximately(tideTarget, target))
                feedback.Play(feedback.ui, transform.position, hand);
            tideTarget = target;
            notice = direction < 0
                ? "退潮中，露出水面的节点将开放。"
                : "涨潮中，淹没的节点将关闭。";
        }

        private void UpdateTide()
        {
            if ((!IsPlayerOnHighGround() || tidePool.Level + tidePool.triggerSpeed * Time.deltaTime >= Station.FloodHeight) && tideTarget > tidePool.Level)
            {
                tideTarget = tidePool.Level;
                notice = "涨潮暂停，请返回可调潮的安全位置。";
            }

            // Only move toward a requested target. An authored start outside the range is valid.
            float before = tidePool.Level;
            tidePool.gameplayLevel = Mathf.MoveTowards(before, tideTarget,
                Mathf.Max(.01f, tidePool.triggerSpeed) * Time.deltaTime);
            levelVelocity = Time.deltaTime > 0 ? (tidePool.Level - before) / Time.deltaTime : 0;
            if (feedback && (!soundscape || !soundscape.isActiveAndEnabled))
                feedback.SetWater(Mathf.Approximately(before, tidePool.Level) ? 0 : 1);
            if (!Mathf.Approximately(before, tidePool.Level))
                tidePool.Apply();
        }

        private void UpdateXrTideInput()
        {
            int direction = Pressed(XRNode.RightHand) ? -1 : Pressed(XRNode.LeftHand) ? 1 : 0;
            if (direction != 0)
                RequestTide(direction, direction < 0 ? FeedbackHand.Right : FeedbackHand.Left, direction != heldDirection);
            heldDirection = direction;
        }

        private static bool Pressed(XRNode node)
        {
            UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            return device.isValid && device.TryGetFeatureValue(
                UnityEngine.XR.CommonUsages.secondaryButton, out bool pressed) && pressed;
        }

        private void UpdateDesktopInput()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (keyboard != null)
            {
                if (keyboard.qKey.wasPressedThisFrame)
                    RequestTide(-1);
                if (keyboard.eKey.wasPressedThisFrame)
                    RequestTide(1);
                NavigationKeys(keyboard);
                if (keyboard.tKey.wasPressedThisFrame)
                    ToggleAllFields();
                if (keyboard.rKey.wasPressedThisFrame)
                    ResetExperience();

                Vector2 move = Vector2.zero;
                if (keyboard.wKey.isPressed) move.y += 1f;
                if (keyboard.sKey.isPressed) move.y -= 1f;
                if (keyboard.dKey.isPressed) move.x += 1f;
                if (keyboard.aKey.isPressed) move.x -= 1f;
                MoveDesktop(move.normalized);
            }

            if (mouse != null && mouse.rightButton.isPressed && overviewCamera)
            {
                Vector2 delta = mouse.delta.ReadValue();
                Player.Rotate(0f, delta.x * 0.18f, 0f, Space.World);
                desktopPitch = Mathf.Clamp(desktopPitch - delta.y * 0.18f, -72f, 68f);
                overviewCamera.transform.localRotation = Quaternion.Euler(desktopPitch, 0f, 0f);
            }
        }

        private void MoveDesktop(Vector2 input)
        {
            if (!Body || !Body.enabled)
                return;

            if (Body.isGrounded)
                verticalVelocity = -2f;
            else
                verticalVelocity -= 9.81f * Time.deltaTime;

            Quaternion yaw = Quaternion.Euler(0f, Player.eulerAngles.y, 0f);
            Vector3 planar = yaw * new Vector3(input.x, 0f, input.y) * walkSpeed;
            var desired = Feet + planar * Time.deltaTime;
            var movement = LimitToWalkway(desired) - Feet;
            movement.y = verticalVelocity * Time.deltaTime;
            Body.Move(movement);
        }

        private void ToggleAllFields()
        {
            if (fields == null || fields.Length == 0)
                return;

            bool enable = false;
            foreach (SpatialInfluenceField field in fields)
            {
                if (field && !field.FieldEnabled)
                {
                    enable = true;
                    break;
                }
            }

            foreach (SpatialInfluenceField field in fields)
            {
                if (field)
                    field.SetFieldEnabled(enable);
            }
            notice = enable ? "已开启全部通用力场：观察群落绕墙与附着。" : "已关闭全部力场。";
        }

        private void UpdateHabitat()
        {
            if (!flockEnvironment || !tidePool)
                return;

            // The same footprint stays open. Only the swimming depth follows the tide.
            Vector3 center = highHabitatCenter;
            center.y = Mathf.Min(center.y, tidePool.Level - highHabitatExtents.y);
            flockEnvironment.transform.position = center;
            flockEnvironment.SetVolume(highHabitatExtents, agentRadius);
            if (targetSurface) targetSurface.CaptureCeiling = Mathf.Min(tidePool.HighLevel - .06f, TideLevel - .01f);
            if (habitat)
                habitat.SetWater(tidePool.Level, agentRadius, bedClearance);
        }

        /// <summary>
        /// A free flock may pass a water-region gate only when an active generic field's
        /// sphere actually covers that gate. This prevents random unattended transport
        /// while allowing any field arrangement that connects the route.
        /// </summary>
        private void UpdateFieldGates()
        {
            if (fieldGates == null || fieldGateCoveragePoints == null)
                return;

            int count = Mathf.Min(fieldGates.Length, fieldGateCoveragePoints.Length);
            for (int i = 0; i < count; i++)
            {
                Collider gate = fieldGates[i];
                if (!gate)
                    continue;

                bool covered = false;
                if (fields != null)
                {
                    Vector3 point = fieldGateCoveragePoints[i];
                    foreach (SpatialInfluenceField field in fields)
                    {
                        if (!field || !field.isActiveAndEnabled || !field.FieldEnabled)
                            continue;
                        if (Vector3.Distance(point, field.transform.position) <= field.Radius + 0.001f)
                        {
                            covered = true;
                            break;
                        }
                    }
                }

                bool shouldEnable = !covered;
                if (gate.enabled != shouldEnable)
                    gate.enabled = shouldEnable;
            }
        }

        private void RefreshAttachmentCount()
        {
            attachedCount = 0;
            looseCount = 0;
            colonyCenter = Vector3.zero;
            if (!surfaceAttachment || !flockGroup || !flockGroup.Motion)
                return;

            lowestContact = float.PositiveInfinity;
            highestContact = float.NegativeInfinity;
            FlockMotion motion = flockGroup.Motion;
            for (int i = 0; i < motion.Count; i++)
            {
                if (surfaceAttachment.TryGetContact(i, out AttachableSurface surface, out var contact) &&
                    (!targetSurface || surface == targetSurface))
                {
                    surface.WorldPose(contact,out var point,out _,out _);
                    lowestContact = Mathf.Min(lowestContact, point.y);
                    highestContact = Mathf.Max(highestContact, point.y);
                    crust.Place(i, point);
                    colonyCenter += point;
                    attachedCount++;
                }
                else
                {
                    crust.Remove(i);
                    looseCount++;
                }
            }
            if (attachedCount > 0) colonyCenter /= attachedCount;
            crust.ShowFilm();
        }

        private string GuidanceText()
        {
            if (Completed) return "新叠层岩已形成，通关！按 R 重玩。";
            if (Forming) return $"硅藻干枯，沉积物正在固结成岩层… {Formation:P0}";
            if (NeedsWater) return "先涨潮淹没群落，再退潮。";
            if (FinalEbb) return "等待潮水退到群落下方。";
            if (ColonyReady) return "群落已稳定，按 Q 再次退潮，让岩面露出。";
            if (attachedCount > 0) return $"已附着 {attachedCount} 个，继续引导硅藻形成稳定群落。";

            return IsPlayerOnHighGround() ? "可调整潮汐，露出的相邻落点可以传送。" : "沿连接前往调潮平台。";
        }

        private void OnGUI()
        {
            if (worldUI || !desktopMode || !showHud || !Application.isPlaying)
                return;

            hudTitle ??= new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, wordWrap = true };
            hudLabel ??= new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };

            int enabledFields = 0;
            if (fields != null)
            {
                foreach (SpatialInfluenceField field in fields)
                {
                    if (field && field.FieldEnabled)
                        enabledFields++;
                }
            }

            string stationName = Station ? Station.Label : "边界";
            Rect box = new(16f, 16f, Mathf.Min(610f, Screen.width - 32f), 224f);
            GUI.Box(box, GUIContent.none);
            GUILayout.BeginArea(new Rect(box.x + 14f, box.y + 10f, box.width - 28f, box.height - 20f));
            GUILayout.Label($"潮汐遗迹 MVP　水位 {TideLevel:+0.00;-0.00} m　当前 {stationName}", hudTitle);
            GUILayout.Label($"当前落点露出：{(RouteDry ? "是" : "否")}　力场：{enabledFields}/{fields.Length}　自由群落：{looseCount}　目标附着：{attachedCount}", hudLabel);
            GUILayout.Label(GuidanceText(), hudLabel);
            GUILayout.Label($"提示：{notice}", hudLabel);
            GUILayout.Label("桌面：Q 退潮 / E 涨潮　PgDn/PgUp 相邻传送　WASD 走动　右键环视　点方块开关　拖圆球平移　Shift+拖动转向　滚轮调深度　R 重置　T 全场调试", hudLabel);
            GUILayout.EndArea();
        }
    }
}
