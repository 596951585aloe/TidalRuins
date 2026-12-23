using System.Collections.Generic;
using DiatomDemo.M02;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace DiatomDemo.TidalMVP
{
    public sealed class TidalInterface : MonoBehaviour
    {
        public enum Page { Home, Story, Controls, Play, Help, Rock, End, Species, Detail, VRGuide }
        TidalSkin skin;
        int species;
        public Page Current { get; private set; }
        public bool Modal => Current != Page.Play;
        [Range(1.2f,2.2f)] public float distance = 1.5f;
        Material overlay, textOverlay;
        TidalMotion motion;
        Page? pending;
        bool quitting, restart;
        string nextTitle, nextCopy;
        readonly LocalCard[] cards = new LocalCard[4];
        Transform rock;
        sealed class LocalCard
        {
            public Transform trigger, marker;
            public RectTransform rect;
            public TextMeshProUGUI copy;
            public Canvas canvas;
            public bool inside;
            public TidalMotion motion;
            public bool? fieldOn;
        }
        [Range(.8f,1.3f)] public float size = 1.1f;
        TidalMvpExperience game;
        SpatialInfluenceField[] fields;
        Transform locomotion;
        Camera view;
        Canvas canvas;
        RectTransform panel;
        TextMeshProUGUI title, body;
        readonly Button[] buttons = new Button[3];
        readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[3];
        readonly List<XRBaseInteractable> muted = new();
        int currentStation;
        bool desktop, held, locked, resumeLocomotion, placed, returning;
        float reanchor, warningUntil, introUntil;
        Quaternion anchor;
        Vector3 origin;
        string lastTip;

        string MenuKey => desktop ? "Esc" : "X";
        string Lower => desktop ? "Q" : "B";
        string Raise => desktop ? "E" : "Y";

        public void Init(TidalMvpExperience owner, SpatialInfluenceField[] sources, Transform rig, Camera cam, bool pc, GameObject template, Transform target)
        {
            game = owner;
            fields = sources;
            rock = target;
            overlay = new Material(Resources.Load<Shader>("TidalPanelOverlay"));
            textOverlay = Resources.Load<Material>("TidalOverlayText");
            locomotion = rig.Find("Locomotion");
            view = cam;
            desktop = pc;
            if (!EventSystem.current && !FindAnyObjectByType<EventSystem>())
            {
                var es = new GameObject("Tidal UI Input",typeof(EventSystem));
                es.transform.SetParent(transform,false);
                var input = es.AddComponent<XRUIInputModule>();
                input.enableBuiltinActionsAsFallback = true;
                input.enableMouseInput = input.enableXRInput = true;
            }
            panel = Rect("Tidal World Panel",transform);
            canvas = panel.gameObject.AddComponent<Canvas>();
            canvas.worldCamera = view;
            canvas.renderMode = RenderMode.WorldSpace;
            panel.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            panel.gameObject.AddComponent<GraphicRaycaster>().enabled = desktop;
            panel.gameObject.AddComponent<Image>().color = new Color(.045f,.09f,.12f,.96f);
            title = Text("Heading",50);
            body = Text("Copy",36);
            for (int i=0;i<3;i++)
            {
                int index = i;
                var go = Instantiate(template,panel);
                go.name = "Choice " + (i+1);
                buttons[i] = go.GetComponent<Button>();
                buttons[i].navigation = new Navigation { mode = Navigation.Mode.None };
                buttons[i].onClick.AddListener(()=>Choose(index));
                labels[i] = go.GetComponentInChildren<TextMeshProUGUI>(true);
                var label = labels[i];
                // The template's stencil mask is unnecessary for single-line overlay labels.
                foreach (var mask in go.GetComponentsInChildren<Mask>(true)) mask.enabled = false;
                label.enableAutoSizing = false;
                label.fontSize = 36;
                label.alignment = TextAlignmentOptions.Center;
                label.rectTransform.anchoredPosition = Vector2.zero;
                label.rectTransform.sizeDelta = new Vector2(404,74);
                var colors = buttons[i].colors;
                colors.normalColor = new Color(.08f,.29f,.38f);
                colors.highlightedColor = new Color(.13f,.43f,.53f);
                colors.pressedColor = new Color(.04f,.19f,.24f);
                buttons[i].colors = colors;
            }
            canvas.sortingOrder = 200;
            panel.GetComponent<TrackedDeviceGraphicRaycaster>().checkFor3DOcclusion = false;
            foreach (var image in panel.GetComponentsInChildren<Image>(true)) image.material = overlay;
            foreach (var label in panel.GetComponentsInChildren<TextMeshProUGUI>(true)) label.fontSharedMaterial = textOverlay;
            skin = new TidalSkin(panel,overlay,buttons,labels,title,body,index =>
            {
                if (Current!=Page.Species || pending.HasValue || !motion.Ready) return;
                species=index;
                Show(Page.Detail);
            });
            skin.UseCamera(view);
            var anchors = transform.root.Find("04_Anchors");
            if (anchors)
            {
                CreateLocal(0,anchors,"Current 1");
                CreateLocal(1,anchors,"Current 2");
                CreateLocal(2,anchors,"Attraction Field");
                CreateLocal(3,anchors,"Playground Slide");
            }
            motion = new TidalMotion(panel);
            ApplyPage(Page.Home);
        }

        void CreateLocal(int index,Transform anchors,string heading)
        {
            int station = Mathf.Min(index,2);
            var marker = index==3 ? rock : anchors.Find($"FieldHint_{index+1:00}");
            var trigger = anchors.Find($"Stand_{station+1:00}");
            if (!marker || !trigger) return;
            var r = Rect("Local - " + heading,transform);
            var c = r.gameObject.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            c.sortingOrder = 100 + index;
            var background = r.gameObject.AddComponent<Image>();
            background.color = new Color(.045f,.09f,.12f,.95f);
            background.material = overlay;
            background.raycastTarget = false;
            r.sizeDelta = new Vector2(550,174);
            var h = Text("Heading",36,r);
            h.fontSharedMaterial = textOverlay;
            h.text = heading;
            Box(h.rectTransform,510,48,49);
            var copy = Text("Copy",32,r);
            copy.fontSharedMaterial = textOverlay;
            Box(copy.rectTransform,510,100,-23);
            skin.Cue(r,h,copy);
            cards[index] = new LocalCard { marker=marker, trigger=trigger, rect=r, copy=copy, canvas=c, motion=new TidalMotion(r) };
            r.gameObject.SetActive(false);
        }

        void LocalHints(Transform eye)
        {
            var layout = game.hintLayout;
            for (int i=0;i<cards.Length;i++)
            {
                var card = cards[i];
                if (card == null) continue;
                var rect = card.rect;
                var offset = i==0 ? layout.first : i==1 ? layout.second : i==2 ? layout.attraction : layout.rock;
                Vector3 point = card.marker.position + offset;
                Vector3 delta = eye.position - card.trigger.position;
                delta.y = 0;
                float range = layout.enterRadius + (card.inside ? layout.exitMargin : 0);
                card.inside = delta.sqrMagnitude <= range*range;
                bool visible = !Modal && !pending.HasValue && card.inside;
                bool on = i==3 ? game.Completed : i<fields.Length && fields[i] && fields[i].FieldEnabled;
                bool changing = card.fieldOn.HasValue && card.fieldOn != on;
                card.motion.Step(visible && !changing,false,layout,Time.unscaledDeltaTime);
                if (card.motion.Hidden && !visible)
                {
                    if (rect.gameObject.activeSelf) rect.gameObject.SetActive(false);
                    card.fieldOn = null;
                    continue;
                }
                if (!rect.gameObject.activeSelf) rect.gameObject.SetActive(true);
                card.canvas.worldCamera = view;
                Vector3 ray = point - eye.position;
                if (ray.sqrMagnitude < .001f) continue;
                rect.SetPositionAndRotation(point,Quaternion.LookRotation(ray,Vector3.up));
                rect.localScale = Vector3.one * (.001f * card.motion.Scale * Mathf.Clamp(ray.magnitude / 1.65f,.72f,2f));
                if ((i != 3 && card.fieldOn == on) || (changing && !card.motion.Hidden)) continue;
                card.fieldOn = on;
                if (i==3) card.copy.text = game.Completed ? "A new rock layer has formed." :
                    game.Forming ? "The exposed film is drying.\nWatch the layers grow." :
                    game.FinalEbb ? "Watch the water recede." :
                    game.NeedsWater ? "Cover the colony with water." :
                    game.ColonyReady ? "Lower the tide again." : "Guide diatoms onto the slide\nuntil a colony forms.";
                else if (i==2) card.copy.text = on ? "Pull diatoms toward the slide." : "Turn on the switch\nto pull diatoms closer.";
                else card.copy.text = !on ? "Turn on the switch\nto move the diatoms." :
                    i==0 ? "Aim the flow at the channel." : "Steer the flow around the wall.";
            }
        }

        void OnDestroy()
        {
            skin?.Dispose();
            if (overlay) Destroy(overlay);
        }

        static RectTransform Rect(string name,Transform parent)
        {
            var r = (RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent,false);
            r.gameObject.layer = 5;
            return r;
        }
        TextMeshProUGUI Text(string name,int font,RectTransform parent=null)
        {
            var tmp = Rect(name,parent ? parent : panel).gameObject.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = font;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }
        static void Box(RectTransform r,float w,float h,float y)
        {
            r.sizeDelta = new Vector2(w,h);
            r.anchoredPosition = new Vector2(0,y);
        }

        void Lock(bool value)
        {
            if (locked == value) return;
            locked = value;
            if (value)
            {
                resumeLocomotion = locomotion && locomotion.gameObject.activeSelf;
                if (resumeLocomotion) locomotion.gameObject.SetActive(false);
                foreach (var item in game.transform.parent.GetComponentsInChildren<XRBaseInteractable>(true))
                    if (item.enabled) { muted.Add(item); item.enabled = false; }
            }
            else
            {
                foreach (var item in muted) if (item) item.enabled = true;
                muted.Clear();
                if (resumeLocomotion && locomotion) locomotion.gameObject.SetActive(true);
            }
        }

        void OnDisable() => Lock(false);
        void Show(Page page)
        {
            if (pending.HasValue || quitting) return;
            pending = page;
            if (page != Page.Play) Lock(true);
        }

        void ApplyPage(Page page)
        {
            Current = page;
            nextTitle = nextCopy = null;
            Lock(Modal);
            placed = false;
            lastTip = null;
            panel.gameObject.GetComponent<Image>().raycastTarget = Modal;
            panel.GetComponent<GraphicRaycaster>().enabled = desktop && Modal;
            panel.GetComponent<TrackedDeviceGraphicRaycaster>().enabled = !desktop && Modal;
            foreach (var btn in buttons) btn.gameObject.SetActive(false);
            panel.sizeDelta=Modal ? new Vector2(960,600) : new Vector2(550,174);
            skin.Layout(page,desktop,species);
            if (!Modal) Hint(currentStation);
        }

        void Choose(int i)
        {
            if (!Modal || !motion.Ready || pending.HasValue || quitting || !buttons[i].gameObject.activeSelf) return;
            if (game.feedback) game.feedback.Play(game.feedback.ui,panel.position);
            switch(Current)
            {
                case Page.Home:
                    if(i==2)
                    {
                        quitting = true;
                        return;
                    }
                    returning = i==1;
                    Show(returning ? Page.Controls : Page.Story);
                    break;
                case Page.Story: Show(i==0 ? Page.Controls : Page.Home); break;
                case Page.Controls:
                    if(i==0) StartRound();
                    else if (i==2) Show(Page.VRGuide);
                    else Show(returning ? Page.Home : Page.Story);
                    break;
                case Page.VRGuide: if(i==0) StartRound(); else Show(Page.Controls); break;
                case Page.Help: Show(i==0 ? Page.Play : Page.Home); break;
                case Page.Rock: Show(i==2 ? Page.Species : i==0 ? Page.End : Page.Play); break;
                case Page.Species: Show(i==0 ? Page.End : Page.Rock); break;
                case Page.Detail: Show(Page.Species); break;
                case Page.End: if(i==0) StartRound(); else Show(Page.Home); break;
            }
        }

        void StartRound()
        {
            restart = true;
            Show(Page.Play);
        }
        public void Finish() => Show(Page.Rock);

        public void ResetHints()
        {
            warningUntil = 0;
            introUntil = Time.unscaledTime + 5;
            placed = false;
        }
        public void Warn() => warningUntil = Time.unscaledTime+3;

        public bool BeforeInput(Camera cam,bool pc,int station)
        {
            currentStation = station;
            if(view!=cam || desktop!=pc)
            {
                view = cam;
                canvas.worldCamera = view;
                skin.UseCamera(view);
                desktop = pc;
                ApplyPage(Current);
            }
            bool down = pc ? Keyboard.current != null && Keyboard.current.escapeKey.isPressed :
                InputDevices.GetDeviceAtXRNode(XRNode.LeftHand).TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton,out bool pressed) && pressed;
            bool edge = down && !held;
            held = down;
            if (pending.HasValue || quitting) return true;
            if (edge)
            {
                if (!Modal) Show(game.Completed ? Page.Rock : Page.Help);
                else if (Current==Page.Help) Show(Page.Play);
                else if (Current==Page.Rock) Show(Page.Help);
                else if (Current==Page.Species) Show(Page.Rock);
                else if (Current==Page.Detail) Show(Page.Species);
                else if (Current==Page.VRGuide) Show(Page.Controls);
                else if (Current==Page.Controls || Current==Page.Story) Choose(1);
                else placed = false;
                return true;
            }
            if (!Modal) Hint(station);
            return Modal;
        }

        void Hint(int station)
        {
            if (Time.unscaledTime < warningUntil)
                Tip("Tide Locked","Move to a tide control point\nbefore raising the tide.");
            else if (game.Completed)
                Tip("Layer Complete","Press "+MenuKey+" to review\nyour new rock layer.");
            else if (game.Forming) Tip("Time-lapse","The film dries and sediment\nhardens into rock.");
            else if (game.FinalEbb) Tip("Falling Tide","Watch the colony emerge\nfrom the water.");
            else if (game.NeedsWater) Tip("Cover the Colony","Press "+Raise+" to submerge\nthe colony first.");
            else if (game.ColonyReady) Tip("Colony Established","Press "+Lower+" to lower the tide\nand expose the colony.");
            else if (Time.unscaledTime < introUntil)
                Tip("Your Goal","Guide the diatoms to the slide.\nPress "+MenuKey+" for controls.");
            else if (desktop && game.BranchName!=null) Tip("Enter to teleport",game.BranchName);
            else if (game.Station && game.Station.allowTideControl)
                Tip("Tide Control","Lower the tide to reveal the path.\n"+Lower+" / "+Raise+" to adjust.");
            else Tip("Follow the path",desktop ? "PgDn / PgUp to teleport.\nTab + Enter for branches." : "Aim at a connected landing.");
        }
        void Tip(string heading,string copy)
        {
            if (lastTip == heading && body.text == copy)
            {
                nextTitle = nextCopy = null;
                return;
            }
            if (lastTip != null && !motion.Hidden)
            {
                nextTitle = heading;
                nextCopy = copy;
                return;
            }
            title.text = lastTip = heading;
            body.text = copy;
            nextTitle = nextCopy = null;
        }

        bool mirrored;
        bool Occupied(Transform eye, Vector2 angles, float padding)
        {
            // Compare angular bounds in head space, independent of desktop aspect ratio.
            var inverse = Quaternion.Inverse(eye.rotation * Quaternion.Euler(-angles.y,angles.x,0));
            foreach (var card in cards)
            {
                if (card == null || !card.rect.gameObject.activeSelf) continue;
                Vector3 v = inverse * (card.rect.position - eye.position);
                if (v.z <= 0) continue;
                float width = Mathf.Atan2(Mathf.Abs(v.x),v.z) * Mathf.Rad2Deg;
                float height = Mathf.Atan2(Mathf.Abs(v.y),v.z) * Mathf.Rad2Deg;
                if (width < 23 + padding && height < 8 + padding) return true;
            }
            return false;
        }

        void LateUpdate()
        {
            if (!view || !panel) return;
            bool exiting = quitting || pending.HasValue || nextTitle != null;
            motion.Step(!exiting,Modal,game.hintLayout,Time.unscaledDeltaTime);
            if (motion.Hidden && exiting)
            {
                if (quitting)
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    return;
                }
                if (pending.HasValue)
                {
                    var page = pending.Value;
                    pending = null;
                    if (restart) { restart = false; game.ResetExperience(); }
                    ApplyPage(page);
                }
                else Tip(nextTitle,nextCopy);
            }
            var eye = view.transform;
            LocalHints(eye);
            if (!Modal)
            {
                Vector2 angles = game.hintLayout.globalAngles;
                Vector2 other = new(-angles.x,angles.y);
                if (mirrored && (!Occupied(eye,angles,4) || Occupied(eye,other,1))) mirrored = false;
                if (!mirrored && Occupied(eye,angles,1) && !Occupied(eye,other,1)) mirrored = true;
                if (mirrored) angles = other;
                Quaternion pose = eye.rotation * Quaternion.Euler(-angles.y,angles.x,0);
                panel.SetPositionAndRotation(eye.position + pose * Vector3.forward * distance,pose);
                panel.localScale = Vector3.one * (.001f * size * motion.Scale);
                return;
            }
            var forward = Quaternion.LookRotation(eye.forward,Vector3.up);
            bool lost = Quaternion.Angle(anchor,forward) > 42 ||
                        Vector3.Distance(origin,eye.position) > .55f;
            reanchor = lost ? reanchor+Time.unscaledDeltaTime : 0;
            if (!placed || reanchor > .4f)
            {
                placed = true;
                origin = eye.position;
                anchor = forward;
                reanchor = 0;
            }
            Quaternion rotation = anchor * Quaternion.Euler(desktop ? 0 : 4,0,0);
            panel.SetPositionAndRotation(origin + rotation * Vector3.forward * distance,rotation);
            panel.localScale = Vector3.one * (.001f * size * motion.Scale);
        }
    }
}
