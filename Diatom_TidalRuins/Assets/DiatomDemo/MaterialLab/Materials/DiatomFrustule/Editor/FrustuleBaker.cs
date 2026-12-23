using System;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Diatom.MaterialLab.Editor
{
    // Geometry is evaluated only on demand in the editor. All four styles use one runtime shader.
    public enum ValveForm { CentricRadiate, Naviculoid, Sigmoid, Cymbelloid }

    [Serializable]
    public sealed class ValveRecipe
    {
        public ValveForm form;
        public int ribs, rows, petals, seed;
        public float aperture, bend, tilt, asymmetry, variation, core, taper;

        public static ValveRecipe Default(ValveForm form)
        {
            int k = (int)form;
            return new ValveRecipe
            {
                form = form, seed = 31 + 17*k, aperture = 0.26f,
                ribs = new[]{72,36,46,27}[k], rows = new[]{23,14,17,11}[k],
                petals = 9, core = new[]{0.29f,0.105f,0.075f,0.135f}[k],
                bend = new[]{0f,0.01f,0.46f,0.39f}[k],
                tilt = new[]{0.08f,0.16f,0.69f,0.41f}[k],
                asymmetry = new[]{0f,0f,0.05f,0.51f}[k],
                variation = new[]{0.27f,0.32f,0.39f,0.52f}[k],
                taper = new[]{0f,0.13f,0.05f,0.21f}[k]
            };
        }
    }

    public static class FrustuleBaker
    {
        const string Prefix = "DiatomFrustule.v1:";
        public const string ShaderName = "Diatom/Procedural Frustule";
        const float Tau = 2 * PI;
        static float Soft(float x)
        {
            x = Clamp01(x);
            return x*x*(3-2*x);
        }
        static float Peak(float distance, float halfWidth) => Soft(1-Abs(distance)/halfWidth);
        static float Cell(float x) => x-Floor(x+0.5f);
        static float Radius(float x,float y) => Sqrt(x*x+y*y);
        static float Sq(float x) => x*x;
        static float Wave(float a) => 0.5f + 0.5f * Cos(Tau*a);

        // Jointly return the rim of a pore and the open part removed from the skeleton.
        static float Pore(float u, float v, float size, out float opening)
        {
            float d = Radius(Cell(u),Cell(v));
            opening = Soft((size-d)*10);
            return Peak(d-size,0.125f);
        }

        static Vector4 Centric(ValveRecipe s,float x,float y,float drift)
        {
            float r = Radius(x,y);
            float turns = Atan2(y,x)/Tau;
            float axis = turns*s.petals;
            float flute = Cos(Tau*axis);
            float ring = r + 0.009f*flute*r + 0.012f*drift;
            float outer = Soft((0.992f-r)*38);
            float core = s.core * (1+0.05f*flute);
            float fan = Soft((ring-core)*28)*Soft((0.94f-ring)*22);
            float spoke = turns*s.ribs + s.tilt*Sin(5*r) + drift*0.29f;
            float band = ring*s.rows + 0.09f*flute;
            float ribs = Peak(Cell(spoke),0.22f);
            float arcs = Peak(Cell(band),0.19f);
            float light = 0.58f + 0.23f*flute + 0.14f*Cos(2*Tau*axis);
            float ridge = fan*(0.55f*ribs + 0.31f*arcs + 0.21f*light);
            float margin = Peak(r-0.962f,0.016f) + 0.64f*Peak(r-0.919f,0.009f);
            float pores = Pore(spoke+0.5f,band+0.5f,s.aperture*(0.83f+0.22f*r+drift*0.24f),out float hole);
            float bead = Peak(r-0.941f,0.019f)*Peak(Cell(spoke*2),0.29f);

            // A ring of hollow lancets around a small perforated central disc.
            float t = r/s.core;
            float petal = Radius(Cell(axis+0.16f*t)/0.425f,(t-0.6f)/0.365f);
            float crown = Peak(petal-1,0.22f) + 0.47f*Peak(Cell(axis+0.16f*t),0.08f)*Peak(t-0.6f,0.39f);
            float heart = Peak(t-0.205f,0.048f) + Peak(t-0.093f,0.031f);
            float bosses = Peak(ring-core,0.011f) + fan * Peak(Cell(axis),0.047f)*0.63f;
            float g = pores*fan + bead*0.9f + Peak(Cell(turns*2*s.petals),0.38f)*Peak(t-0.155f,0.07f);
            float b = crown*0.77f + heart + bosses*0.82f + margin*0.7f;
            float a = 0.12f + 0.15f*light + 0.42f*ridge + 0.38f*g + 0.53f*b - 0.24f*hole*fan;
            return new Vector4(ridge + margin*0.45f,g,b,a+drift*0.13f)*outer;
        }

        static Vector4 Pennate(ValveRecipe s,float x,float y,float drift)
        {
            float end = Abs(y);
            float span = Sqrt(Max(0.001f,1-y*y))*(1-s.taper*y*y);
            float u = x/span;
            bool sigmoid = s.form==ValveForm.Sigmoid;
            bool crescent = s.form==ValveForm.Cymbelloid;
            float track = sigmoid ? Sin(PI*y) : (crescent ? 1-1.72f*y*y : Sin(PI*2*y));
            float axis = s.bend*track + 0.021f*drift;
            float lateral = u-axis;
            float side = lateral<0 ? -1 : 1;
            float across = Abs(lateral)/Max(0.16f,1-side*axis);
            float lane = across + 0.014f*drift;
            float border = Abs(u);
            float valve = Soft((1.04f-border)*12)*Soft((1-end)*36);
            float core = s.core*(1+1.36f*Peak(y,0.135f)+0.3f*end);
            float field = Soft((lane-core)*27)*Soft((0.963f-lane)*22)*Soft((0.966f-end)*19);

            // Sweep transverse rows along the raphe, bias one flank in the crescent form.
            float incline = sigmoid ? -lateral*(0.102f+0.048f*Cos(PI*y)) :
                (crescent ? lane*(y*0.21f+0.038f*side) : lane*0.17f*y);
            float station = (y+s.tilt*incline)*s.ribs*0.5f + 0.21f*drift;
            float stride = lane*s.rows*(1 + side*s.asymmetry*0.38f);
            float secondary = sigmoid ? Peak(Cell(station + stride*0.53f),0.13f) : 0;
            float rib = Peak(Cell(station),0.205f);
            float largeRib = Peak(Cell(station/(crescent?3f:4f)),0.069f);
            float pore = Pore(stride,station+0.5f,s.aperture*(0.84f + 0.28f*lane + 0.32f*drift),out float hole);
            float wing = crescent && side<0 ? 0.58f : 1;
            float etched = field*wing*(0.54f*rib+0.35f*largeRib+0.23f*secondary+0.12f*Wave(stride));
            float girdle = Peak(border-0.928f,0.024f)+0.55f*Peak(border-0.865f,0.015f);
            float beads = Peak(border-0.895f,0.036f)*Peak(Cell(2*station),0.37f);
            float ribs = etched + 0.47f*girdle + 0.32f*Peak(lane-core,0.026f);
            float holes = field*pore*wing + beads;

            float gap = Abs(lateral);
            float slit = Peak(gap-0.025f,0.021f)*Soft((end-0.038f)*54)*Soft((0.928f-end)*40);
            float center = Radius(lateral/(1.65f*s.core),y/0.075f);
            float caps = Radius(lateral/0.15f,(end-0.914f)/0.031f);
            float nodes = 0.82f*Peak(center-1,0.27f) + Peak(center,0.45f) +
                          0.94f*Peak(caps-0.77f,0.38f) + 0.76f*Peak(caps,0.43f);
            float bridges = crescent && lateral<0 ?
                Peak(Cell(station*0.5f),0.18f) * Soft((lane-core)*23) * Soft((0.65f-lane)*5) : 0;
            float landmarks = nodes+0.86f*slit+bridges+0.27f*girdle;
            float density = 0.135f + drift*0.14f + field*(0.21f+0.11f*side*s.asymmetry-0.29f*hole)
                          + 0.52f*ribs + 0.38f*holes + 0.62f*landmarks;
            return new Vector4(ribs,holes,landmarks,density)*valve;
        }

        static Vector4 Evaluate(ValveRecipe s,float x,float y)
        {
            float phase = s.seed*0.618034f;
            float drift = s.variation*(0.53f*Sin(7*x + 11*y + phase) +
                0.32f*Cos(15*x-9*y + phase*0.47f) + 0.15f*Sin(23*y-17*x+phase*0.19f));
            return s.form==ValveForm.CentricRadiate ? Centric(s,x,y,drift) : Pennate(s,x,y,drift);
        }

        static byte Byte(float v) => (byte)(Clamp01(v)*255f+0.5f);
        static byte[] Render(ValveRecipe s)
        {
            const int h=1024;
            int w=s.form==ValveForm.CentricRadiate?h:h/2;
            var pixels=new Color32[w*h];
            Parallel.For(0,h,new ParallelOptions { MaxDegreeOfParallelism=Min(6,Environment.ProcessorCount) },y=>
            {
                for(int x=0;x<w;x++)
                {
                    Vector4 sum=Vector4.zero;
                    for(int j=0;j<2;j++)for(int k=0;k<2;k++)
                        sum+=Evaluate(s,(2*x+k+0.5f)/w-1,(2*y+j+0.5f)/h-1);
                    sum*=0.25f;
                    pixels[y*w+x]=new Color32(Byte(sum.x),Byte(sum.y),Byte(sum.z),Byte(sum.w));
                }
            });
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
            try { tex.SetPixels32(pixels); tex.Apply(false); return tex.EncodeToPNG(); }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        public static ValveRecipe Read(Texture texture)
        {
            if(!texture)return null;
            var importer=AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture));
            string meta=importer ? importer.userData : null;
            return !string.IsNullOrEmpty(meta) && meta.StartsWith(Prefix,StringComparison.Ordinal)
                ? JsonUtility.FromJson<ValveRecipe>(meta.Substring(Prefix.Length)) : null;
        }

        public static Texture2D Bake(string path,ValveRecipe s)
        {
            if(!path.StartsWith("Assets/",StringComparison.Ordinal)||path.Contains("..")||
                !path.EndsWith(".png",StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Choose a PNG under Assets.");
            if(File.Exists(path) && Read(AssetDatabase.LoadAssetAtPath<Texture2D>(path))==null)
                throw new InvalidOperationException("Choose a new filename. This texture is not a frustule mask.");
            File.WriteAllBytes(path,Render(s));
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Default;
            importer.sRGBTexture=false;
            importer.alphaSource=TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency=false;
            importer.mipmapEnabled=true;
            importer.wrapMode=TextureWrapMode.Clamp;
            importer.filterMode=FilterMode.Trilinear;
            importer.anisoLevel=2;
            importer.isReadable=false;
            importer.textureCompression=TextureImporterCompression.Compressed;
            importer.userData=Prefix+JsonUtility.ToJson(s);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
