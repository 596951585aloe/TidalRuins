Shader "Studio1/TideGrassGround"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+20" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Offset -1,-1
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Ground); SAMPLER(sampler_Ground);
            TEXTURE2D(_Heights); SAMPLER(sampler_Heights);
            CBUFFER_START(UnityPerMaterial)
                float4 _Field, _Limits; float _Mapped, _Exposure;
            CBUFFER_END
            struct Input {
                float3 p:POSITION;
                float3 n:NORMAL; float2 field:TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output {
                float4 pos:SV_POSITION;
                float3 ws:TEXCOORD0;
                half3 n:TEXCOORD1;
                half fog:TEXCOORD2; float2 field:TEXCOORD3; half3 sky:TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Output Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws=TransformObjectToWorld(v.p);
                o.pos=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(v.n);
                o.field=v.field; o.sky=clamp(SampleSH(o.n),0,.72h)*.68h; o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv=lerp((i.ws.xz-_Field.xy)*_Field.zw,i.field,_Mapped);
                half4 c=SAMPLE_TEXTURE2D(_Ground,sampler_Ground,uv);
                clip(c.a-.008h); if(_Mapped<.5){ float height=_Limits.x+_Limits.y*SAMPLE_TEXTURE2D(_Heights,sampler_Heights,uv).r;
                clip(min(c.a-.01,min(i.n.y-.22,_Limits.z-abs(height-i.ws.y)))); }
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 coord=ComputeScreenPos(TransformWorldToHClip(i.ws));
                #else
                    float4 coord=TransformWorldToShadowCoord(i.ws);
                #endif
                Light sun=GetMainLight(coord);
                half shadow=lerp(sun.shadowAttenuation,1,GetMainLightShadowFade(i.ws));
                c.rgb*=_Exposure*(i.sky+sun.color*(.05h+.73h*saturate(dot(i.n,sun.direction)))*shadow*sun.distanceAttenuation);
                return half4(MixFog(c.rgb,i.fog),c.a*_Limits.w);
            }
            ENDHLSL
        }
    }
}
