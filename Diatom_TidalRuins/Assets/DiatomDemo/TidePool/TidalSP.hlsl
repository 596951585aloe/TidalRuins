#ifndef DIATOM_SP_INCLUDED
#define DIATOM_SP_INCLUDED
// Substance Painter Unity metallic workflow. UV0, tangent-space normal.
void DiatomSP_float(float2 UV, UnityTexture2D BaseMap, UnityTexture2D NormalMap,
                    UnityTexture2D MetallicGlossMap, UnityTexture2D OcclusionMap,
                    out float3 Albedo, out float3 NormalTS, out float Metallic,
                    out float Smoothness, out float Occlusion)
{
    Albedo=SAMPLE_TEXTURE2D(BaseMap.tex,BaseMap.samplerstate,UV).rgb;
    NormalTS=UnpackNormal(SAMPLE_TEXTURE2D(NormalMap.tex,NormalMap.samplerstate,UV));
    float4 metal=SAMPLE_TEXTURE2D(MetallicGlossMap.tex,MetallicGlossMap.samplerstate,UV);
    Metallic=metal.r;
    Smoothness=metal.a;
    Occlusion=SAMPLE_TEXTURE2D(OcclusionMap.tex,OcclusionMap.samplerstate,UV).g;
}
#endif
