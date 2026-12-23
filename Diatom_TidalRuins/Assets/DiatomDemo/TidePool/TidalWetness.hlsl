#ifndef DIATOM_WETNESS_INCLUDED
#define DIATOM_WETNESS_INCLUDED
float4 _DiatomWetArea;    // centre XZ, half extent, surface Y
float4 _DiatomWetParams;  // height, strength, breakup, scale
float4 _DiatomWetTint, _DiatomGrowth;

float DiatomPatch(float2 uv)
{
    float2 cell=floor(uv), f=frac(uv);
    f=f*f*(3-2*f);
    float4 p=frac(dot(cell,float2(.1031,.11369))+float4(0,.1031,.11369,.21679));
    p=frac(p*(p+33.33)*(p+7.13));
    return lerp(lerp(p.x,p.y,f.x),lerp(p.z,p.w,f.x),f.y);
}

// Fragment stage. Both the global tide and artist's local mask must be active.
void DiatomWet_float(float3 WorldPos, float3 BaseColor, float Smoothness, float Mask,
                     float WetGloss, out float3 WetColor, out float WetSmoothness, out float WetMask)
{
    WetColor=BaseColor;
    WetSmoothness=Smoothness;
    WetMask=0;
    float2 dist=abs(WorldPos.xz-_DiatomWetArea.xy);
    float band=max(.01,_DiatomWetParams.x);
    float height=(WorldPos.y-_DiatomWetArea.w)/band;
    float aa=clamp(fwidth(height)*.6,.018,.14);
    if(_DiatomWetArea.z<=0 || max(dist.x,dist.y)>_DiatomWetArea.z || height>1.65) return;
    float2 uv=(WorldPos.xz+WorldPos.y*float2(.65,.48))*_DiatomWetParams.w;
    float patches=DiatomPatch(uv*3.5);
    float grain=DiatomPatch(uv*15.3);
    float h=height+(.68*patches+.32*grain-.5)*_DiatomWetParams.z*.85;
    float top=1-smoothstep(.92-aa,1+aa,h);
    float middle=1-smoothstep(.47-aa,.58+aa,h);
    float waterline=1-smoothstep(.12-aa,.25+aa,h);
    WetMask=saturate(Mask*_DiatomWetParams.y)*(.28*top+.44*middle+.28*waterline);
    float3 tint=lerp(_DiatomWetTint.rgb,_DiatomGrowth.rgb,
        waterline*_DiatomGrowth.w*(.6+.4*patches)*smoothstep(-.45,-.12,height));
    WetColor=BaseColor*lerp(float3(1,1,1),tint*(.83+.18*grain),WetMask);
}
#endif
