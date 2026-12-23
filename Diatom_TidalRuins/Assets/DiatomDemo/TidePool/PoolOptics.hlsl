#ifndef SUNCOURT_OPTICS
#define SUNCOURT_OPTICS
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
TEXTURE2D(_PoolMirror); SAMPLER(sampler_PoolMirror);
float ViewDepth(float2 uv)
{
    float2 q=ClampAndScaleUVForBilinear(UnityStereoTransformScreenSpaceTex(uv),_CameraDepthTexture_TexelSize.xy);
    float raw=SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture,sampler_PointClamp,q,0).r;
    return unity_OrthoParams.w>.5 ? LinearDepthToEyeDepth(raw) : LinearEyeDepth(raw,_ZBufferParams);
}

float3 PoolSceneHit(float2 uv,float raw)
{
    #if !UNITY_REVERSED_Z
        raw=lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
    #endif
    return ComputeWorldSpacePosition(uv,raw,UNITY_MATRIX_I_VP);
}

float2 SafeRefraction(float2 uv,float2 offset,float surfaceY,inout float depth,inout float3 receiver)
{
    float2 q=uv+offset;
    float3 hit=PoolSceneHit(q,SampleSceneDepth(q));
    float2 margin=min(q,1-q);
    float valid=smoothstep(0,.045,surfaceY-hit.y)*smoothstep(0,.025,min(margin.x,margin.y));
    depth=lerp(depth,max(0,surfaceY-hit.y),valid);
    // Do not slide the pattern through empty space across a foreground edge.
    if(valid>.5) receiver=hit;
    return lerp(uv,q,valid);
}

// A short screen trace for nearby opaque silhouettes. Misses keep the sky probe.
half3 ScreenReflection(float3 p,float3 ray,half3 sky)
{
    float prev=.045;
    [loop] for(int j=1;j<=14;j++){
        float len=.06+j*(.059+.036*j);
        float4 clip=TransformWorldToHClip(p+ray*len);
        if(clip.w<=0) break;
        float4 projected=ComputeScreenPos(clip);
        float2 uv=projected.xy/projected.w;
        float2 border=min(uv,1-uv);
        if(min(border.x,border.y)<.002) break;
        float hit=ViewDepth(uv);
        float gap=-TransformWorldToView(p+ray*len).z-hit;
        if(gap>0 && gap<.09+(len-prev)*1.1){
            float fade=smoothstep(.005,.09,min(border.x,border.y))*smoothstep(.08,.4,len);
            // The ray loop has divergent exits, so derivatives are undefined here.
            float2 q=ClampAndScaleUVForBilinear(UnityStereoTransformScreenSpaceTex(uv),_CameraOpaqueTexture_TexelSize.xy);
            half3 reflected=SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture,sampler_CameraOpaqueTexture,q,0).rgb;
            return lerp(sky,reflected,fade);
        }
        prev=len;
    }
    return sky;
}

float BubbleRing(float2 p,float time,float density,out float dots)
{
    float2 cell=floor(p);
    float seed=frac(dot(frac(cell*float2(.1031,.0973)),float2(17.31,31.29)));
    float age=frac(.55*time+seed*7);
    float2 center=.29+.42*frac(seed*float2(19.3,43.1));
    float r=length(frac(p)-center);
    float aa=max(.018,fwidth(r));
    float radius=.04+.042*frac(seed*57.7);
    float pixel=max(.005,length(fwidth(p))*.38);
    dots=(1-smoothstep(radius-pixel,radius+pixel,r))*saturate(radius/pixel)
         *smoothstep(1-density*.4,1.025,seed)*saturate(6*age*(1-age));
    return (1-smoothstep(.012,.012+aa,abs(r-.16*age)))*
           smoothstep(.56,.84,seed)*saturate(4*age*(1-age))*saturate(1-aa*2);
}

float EdgeFoam(float2 x,float gap,float noise,float time,float4 zones,float4 edgeParams,
               float pattern,float2 specks,float radius,out float dots)
{
    float flow=1-smoothstep(radius*.18,radius,min(distance(x,zones.xy),distance(x,zones.zw)));
    float wave=sin(dot(x,float2(6,3))+time*1.5+noise*2);
    float breakup=smoothstep(-.45,.5,noise+.28*wave);
    float width=edgeParams.x*(.7+.22*wave+.45*breakup+.82*flow);
    float aa=min(.05,.005+fwidth(gap)*.8);
    float edge=1-smoothstep(width*.16,width+aa,gap);
    float rim=1-smoothstep(width*.06,width*.4+aa,gap);
    float bubbles=BubbleRing(x*5.4+float2(.13,.29)*time,time,specks.x,dots);
    float froth=(1-smoothstep(width,width*2.5,gap))*flow*(bubbles*specks.y+breakup*.32);
    float s=edgeParams.z+min(.18,fwidth(pattern)*.25);
    float coverage=pattern+.72*edge+.21*noise;
    float mask=smoothstep(edgeParams.y-s,edgeParams.y+s,coverage);
    return saturate(max(rim*.92,edge*(.22+.78*mask))+froth);
}
#endif
