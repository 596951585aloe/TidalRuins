#ifndef SUNCOURT_LIGHT
#define SUNCOURT_LIGHT
TEXTURE2D(_Basin); SAMPLER(sampler_Basin);
float4 _BasinArea; // center XZ, side in metres, resolution (negative until first bake)
float2 BasinUV(float2 xz) { return (xz-_BasinArea.xy)/max(.5,_BasinArea.z)+.5; }
float4 BasinSample(float2 uv) {
    if(_BasinArea.w<0) return float4(-7,1,0,1);
    return SAMPLE_TEXTURE2D_LOD(_Basin,sampler_Basin,uv,0);
}

// Only sunlight uses the prefiltered pyramid. Keep the height in LOD 0.
float SunCoverage(float2 uv,float center,float radius)
{
    if(_BasinArea.w<0) return 1;
    float lod=log2(max(1.0,radius*_BasinArea.w/max(.5,_BasinArea.z)));
    float penumbra=SAMPLE_TEXTURE2D_LOD(_Basin,sampler_Basin,uv,lod).g;
    return lerp(penumbra,center,.09);
}
#endif
