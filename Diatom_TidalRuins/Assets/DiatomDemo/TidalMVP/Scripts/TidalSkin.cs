using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;
using Page = DiatomDemo.TidalMVP.TidalInterface.Page;

namespace DiatomDemo.TidalMVP
{
    // Positions are in the 960 x 600 SVG artboard, measured from the upper left.
    internal sealed class TidalSkin
    {
        const string Art="TidalArt/";
        readonly TMP_FontAsset regular=Resources.Load<TMP_FontAsset>(Art+"IntelRegular");
        readonly TMP_FontAsset bold=Resources.Load<TMP_FontAsset>(Art+"IntelBold");
        readonly Shader glass=Resources.Load<Shader>("TidalGlass");
        readonly Dictionary<Vector4,Material> materials=new();
        readonly RectTransform panel, art;
        readonly Material overlay;
        readonly Button[] choices;
        readonly TextMeshProUGUI[] labels;
        readonly TextMeshProUGUI title,body;
        readonly System.Action<int> inspect;
        static readonly Color Blue=new Color32(22,154,215,255);
        static readonly Color Ink=new Color32(6,20,30,255);
        UniversalAdditionalCameraData camera;
        CameraOverrideOption previous;

        public TidalSkin(RectTransform panel, Material overlay,Button[] buttons,TextMeshProUGUI[] labels,
            TextMeshProUGUI title,TextMeshProUGUI body,System.Action<int> inspect)
        {
            this.panel=panel; this.overlay=overlay; choices=buttons; this.labels=labels;
            this.title=title; this.body=body; this.inspect=inspect;
            art=Child(panel,"Figma artwork");
            art.SetAsFirstSibling();
            art.sizeDelta=new Vector2(960,600);
            art.anchorMin=art.anchorMax=art.pivot=Vector2.one*.5f;
            panel.GetComponent<Image>().color=Color.clear;
            foreach(var b in buttons)
            {
                var image=b.GetComponent<Image>();
                foreach(var other in b.GetComponentsInChildren<Image>(true))
                    if (other!=image) other.enabled=false;
                image.sprite=null;
                image.color=Color.white;
                image.raycastTarget=true;
                b.targetGraphic=image;
                b.transition=Selectable.Transition.ColorTint;
                b.colors=Colors(false);
            }
        }

        public void UseCamera(Camera view)
        {
            if (camera) camera.requiresColorOption=previous;
            camera=view.GetUniversalAdditionalCameraData();
            previous=camera.requiresColorOption;
            camera.requiresColorTexture=true;
        }
        public void Dispose()
        {
            if(camera) camera.requiresColorOption=previous;
            foreach(var m in materials.Values) Object.Destroy(m);
        }

        static ColorBlock Colors(bool primary)
        {
            var c=ColorBlock.defaultColorBlock;
            c.normalColor=primary ? Blue : new Color32(15,37,50,255);
            c.highlightedColor=c.selectedColor=new Color32(16,123,178,255);
            c.pressedColor=new Color32(10,80,121,255);
            c.fadeDuration=.08f;
            return c;
        }

        Material Surface(float w,float h,float blur,float border)
        {
            Vector4 key=new(w,h,blur,border);
            if(materials.TryGetValue(key,out var m))return m;
            m=new Material(glass);
            m.SetVector("_Size",key);
            m.SetFloat("_Blur",blur);
            m.SetFloat("_Edge",border);
            return materials[key]=m;
        }

        static RectTransform Child(RectTransform parent,string name)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.gameObject.layer=5;
            r.SetParent(parent,false);
            return r;
        }
        static void Place(RectTransform r,float x,float y,float w,float h)
        {
            r.anchorMin=r.anchorMax=new Vector2(0,1);
            r.pivot=Vector2.one*.5f;
            r.sizeDelta=new Vector2(w,h);
            r.anchoredPosition=new Vector2(x+w/2,-y-h/2);
        }

        Image Plate(RectTransform parent,float x,float y,float w,float h,bool header=false)
        {
            var r=Child(parent,header?"Header":"Frosted panel");
            Place(r,x,y,w,h);
            var image=r.gameObject.AddComponent<Image>();
            image.raycastTarget=false;
            image.color=header ? Blue : Ink;
            image.material=Surface(w,h,header?0:1,header?0:2);
            return image;
        }

        RawImage Picture(string key,float x,float y,float w,float h)
        {
            var r=Child(art,key);
            Place(r,x,y,w,h);
            var image=r.gameObject.AddComponent<RawImage>();
            image.texture=Resources.Load<Texture2D>(Art+key);
            image.material=overlay;
            image.raycastTarget=false;
            return image;
        }

        void Style(TextMeshProUGUI tmp,float pt,bool heavy,float min)
        {
            tmp.font=heavy?bold:regular;
            tmp.fontSharedMaterial=tmp.font.material;
            tmp.color=Color.white;
            tmp.fontStyle=FontStyles.Normal;
            tmp.enableAutoSizing=true;
            tmp.fontSizeMin=min;
            tmp.fontSizeMax=pt;
            tmp.fontSize=pt;
            tmp.margin=Vector4.zero;
            tmp.raycastTarget=false;
            tmp.alignment=TextAlignmentOptions.MidlineLeft;
        }
        void Label(string text,float x,float y,float w,float h,float pt,bool heavy=false)
        {
            var r=Child(art,text);
            Place(r,x,y,w,h);
            var label=r.gameObject.AddComponent<TextMeshProUGUI>();
            Style(label,pt,heavy,pt*.8f);
            label.text=text;
        }

        void ButtonAt(int i,string caption,float x,float y,float w,bool primary)
        {
            var b=choices[i];
            b.gameObject.SetActive(true);
            Place((RectTransform)b.transform,x,y,w,66);
            b.targetGraphic.material=Surface(w,66,primary?0:.7f,primary?0:1.5f);
            b.colors=Colors(primary);
            b.targetGraphic.canvasRenderer.SetColor(b.colors.normalColor);
            var label=labels[i];
            Style(label,35,true,25);
            label.text=caption;
            label.alignment=TextAlignmentOptions.Midline;
            label.rectTransform.sizeDelta=new Vector2(w-20,60);
            label.rectTransform.anchoredPosition=Vector2.zero;
        }

        public void Cue(RectTransform root,TextMeshProUGUI h,TextMeshProUGUI copy)
        {
            root.sizeDelta=new Vector2(550,174);
            if(root.TryGetComponent<Image>(out var bg)) bg.color=Color.clear;
            Plate(root,5,50,540,121).transform.SetAsFirstSibling();
            var bar=Plate(root,5,1,354,45,true);
            bar.transform.SetSiblingIndex(1);
            Place(h.rectTransform,20,1,324,45);
            Place(copy.rectTransform,22,55,505,109);
            Style(h,29,true,22);
            Style(copy,29,false,19);
        }

        public void Layout(Page page,bool desktop,int selected)
        {
            foreach(Transform child in art)
            {
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }
            if(page==Page.Play)
            {
                art.sizeDelta=new Vector2(550,174);
                Cue(art,title,body);
                return;
            }
            art.sizeDelta=new Vector2(960,600);
            title.text=body.text="";
            switch(page)
            {
                case Page.Home:
                    Picture("Wordmark",276.25f,23,407.5f,198);
                    Picture("Seal",437,522,85,56);
                    ButtonAt(0,"Start",385,248,190,true);
                    ButtonAt(1,"Guide",385,330,190,false);
                    break;
                case Page.Story:
                    Plate(art,46,33,868,458);
                    Picture("Story",46,33,868,458);
                    ButtonAt(1,"Back",270,508,154,false);
                    ButtonAt(0,"Continue",506,508,230,true);
                    break;
                case Page.Controls when desktop:
                    Compact("Desktop Controls",Desktop);
                    ButtonAt(1,"Back",53,500,150,false);
                    ButtonAt(2,"VR Guide",225,500,220,false);
                    ButtonAt(0,"Start Exploring",476,500,391,true);
                    break;
                case Page.VRGuide:
                case Page.Controls:
                    Illustrated();
                    ButtonAt(1,"Back",198,512,160,false);
                    ButtonAt(0,"Start Exploring",411,512,372,true);
                    break;
                case Page.Help:
                    Compact(desktop?"Desktop Controls":"VR Controls",desktop?Desktop:
                        "Trigger to select. Grip to toggle a switch or move a buoy. Twist to steer. Left stick to walk. Right stick to turn. B lowers the tide. Y raises it.");
                    ButtonAt(0,"Resume",225,502,200,false);
                    ButtonAt(1,"Main Menu",500,502,248,true);
                    break;
                case Page.Rock:
                    Plate(art,43,52,874,393);
                    Picture("Diatoms",50,62,860,358);
                    ButtonAt(0,"Finish",56,490,166,false);
                    ButtonAt(2,"Species",247,490,205,false);
                    ButtonAt(1,"Keep Exploring",480,490,392,true);
                    break;
                case Page.Species:
                    Plate(art,35,32,890,438);
                    Picture("SpeciesHead",42,33,876,95);
                    for(int i=0;i<6;i++)
                    {
                        int index=i;
                        float x=56+(i%3)*287, y=142+(i/3)*153;
                        var tile=Plate(art,x,y,272,133);
                        tile.raycastTarget=true;
                        tile.color=Color.white;
                        var b=tile.gameObject.AddComponent<Button>();
                        b.navigation=new Navigation { mode=Navigation.Mode.None };
                        b.targetGraphic=tile; b.colors=Colors(false);
                        b.onClick.AddListener(()=>inspect(index));
                        Picture("Species"+i,x+4,y+4,264,125);
                    }
                    ButtonAt(1,"Back",223,505,172,false);
                    ButtonAt(0,"Finish",538,505,204,true);
                    break;
                case Page.Detail:
                    Plate(art,43,39,874,421);
                    Picture("Species"+selected,64,53,832,393);
                    ButtonAt(0,"Back",383,503,194,true);
                    break;
                case Page.End:
                    Compact("Colony Established","The tide fell. The film on the slide dried, trapping sediment and adding a new layer to the stromatolite.");
                    ButtonAt(0,"Play Again",185,500,254,false);
                    ButtonAt(1,"Main Menu",525,500,250,true);
                    break;
            }
        }
        const string Desktop="Click a switch to toggle a field. Drag a buoy to move it. Shift + drag to turn. Q lowers the tide. E raises it. WASD to walk. PgDn / PgUp to teleport.";
        void Compact(string heading,string copy)
        {
            Plate(art,151,84,658,346);
            Plate(art,158,91,644,66,true);
            Label(heading,181,91,600,66,38,true);
            Label(copy,180,165,600,252,26);
        }

        void Illustrated()
        {
            Plate(art,17,25,921,471);
            Picture("GuideHead",17,25,921,102);
            Picture("Buoy",39,130,142,95);
            Label("Move Buoy",188,136,290,38,25,true);
            Label("Grip to move.\nTwist to steer.",188,174,302,60,21);
            Label("Change Tide",520,137,380,36,25,true);
            Picture("Tide",510,174,94,57);
            Label("Lower",600,179,83,46,20);
            Picture("Rise",703,174,98,57);
            Label("Raise",801,179,96,46,20);
            Picture("Select",45,254,131,92);
            Label("Select",188,257,288,39,25,true);
            Label("Point and pull\nthe trigger.",188,294,302,63,21);
            Picture("Switch",497,253,140,85);
            Label("Toggle Switch",645,255,282,40,25,true);
            Label("Grip the orange cube.",645,290,277,63,21);
            Picture("Walk",42,367,142,92);
            Label("Walk",188,373,282,45,25,true);
            Label("Move the left stick.",188,414,306,50,21);
            Label("Turn 45°",520,373,245,40,25,true);
            Label("Flick the right stick\nleft or right.",520,410,255,68,20);
            Picture("Turn",770,372,150,92);
        }
    }
}
