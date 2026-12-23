Shader "Hidden/Diatom/SpecimenBloom"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _Threshold, _Intensity;
        CBUFFER_END

        half3 Tap(float2 uv)
        {
            return SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv).rgb;
        }

        half3 Box(float2 uv, float radius)
        {
            float2 d = _BlitTexture_TexelSize.xy * radius;
            return (Tap(uv+d) + Tap(uv-d) + Tap(uv+float2(d.x,-d.y)) + Tap(uv+float2(-d.x,d.y))) * 0.25;
        }

        half4 Extract(Varyings i) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            half3 c = Box(i.texcoord,1);
            half l = max(c.r,max(c.g,c.b));
            // Suppress neutral highlights in the plate typography.
            half chroma = saturate((max(c.g,c.b) - c.r) / max(0.001h,l));
            return half4(c * smoothstep(_Threshold * 0.33,_Threshold,l) * smoothstep(0.31h,0.68h,chroma),0);
        }

        half4 Composite(Varyings i) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            float2 d = _BlitTexture_TexelSize.xy * 1.26;
            float2 uv = i.texcoord;
            half3 crossBlur = Tap(uv+d.xy*float2(1,0)) + Tap(uv-d.xy*float2(1,0))
                            + Tap(uv+d.xy*float2(0,1)) + Tap(uv-d.xy*float2(0,1));
            half3 c = Tap(uv) * 0.16 + crossBlur * 0.12 + Box(uv,1.26) * 0.36;
            return half4(c * _Intensity,0);
        }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Extract
            ENDHLSL
        }
        Pass
        {
            Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Composite
            ENDHLSL
        }
    }
}
