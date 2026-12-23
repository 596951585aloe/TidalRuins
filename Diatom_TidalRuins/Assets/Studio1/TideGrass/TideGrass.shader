Shader "Studio1/TideGrass"
{
    Properties {
        _Ground("Ground", 2D)="white"{}
        _Leaves("Atlas", 2D)="white"{}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Leaves); SAMPLER(sampler_Leaves);
            TEXTURE2D(_Ground); SAMPLER(sampler_Ground);
            CBUFFER_START(UnityPerMaterial)
                float4 _Field, _Look, _Right;
                float _Amount, _Variation, _Mapped, _Exposure;
            CBUFFER_END
            struct Input {
                float3 root:POSITION;
                float3 n:NORMAL;
                float4 uv:TEXCOORD0;
                float4 style:TEXCOORD1; float2 field:TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output {
                float4 pos:SV_POSITION;
                float3 ws:TEXCOORD0;
                float2 uv:TEXCOORD1;
                half4 color:TEXCOORD2;
                half2 extra:TEXCOORD3; half3 sky:TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Output Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 root=TransformObjectToWorld(v.root);
                float3 n=normalize(v.n);
                // Shared head axes, never a per-root or per-eye view vector.
                float3 look=normalize(_Look.xyz);
                float3 r=normalize(_Right.xyz-look*dot(look,_Right.xyz));
                float3 cameraUp=cross(r,look);
                float top=saturate(dot(n,look));
                // Fade slope and edge constraints out as the view approaches overhead.
                float overhead=smoothstep(.35,.94,look.y);
                float3 terrainUp=n-r*dot(n,r);
                float bias=lerp(.10,.30,v.uv.w)*(1-overhead);
                float wall=1-smoothstep(.28,.7,n.y);
                float3 up=normalize(lerp(cameraUp,terrainUp,bias*(1-wall)));
                float s,c;
                sincos(v.style.z,s,c);
                float2 xy=(v.uv.xy-float2(.5,.27))*float2(1,.86);
                xy=mul(float2x2(c,-s,s,c),xy)*v.style.x;
                // Keep the cutout above the depth-writing floor at grazing contact.
                o.ws=root+n*((.012*overhead+.085*wall)*v.style.x)+r*xy.x+up*xy.y;
                o.pos=TransformWorldToHClip(o.ws);
                float id=abs(v.style.y)-1;
                float2 uv=v.uv.xy;
                if(v.style.y<0) uv.x=1-uv.x;
                o.uv=(float2(fmod(id,4),floor(id*.25))+uv)*float2(.25,.5);
                half3 col=SAMPLE_TEXTURE2D_LOD(_Ground,sampler_Ground,lerp((root.xz-_Field.xy)*_Field.zw,v.field,_Mapped),0).rgb;
                o.sky=clamp(SampleSH(n),0,.72h)*.68h;
                col*=lerp(half3(.40,.51,.48),half3(1.09,1.02,.91),smoothstep(.19,.92,uv.y));
                col*=1+v.style.w*_Variation*(1-.8*top*(1-v.uv.w));
                Light sun=GetMainLight();
                o.color=half4(col,saturate(dot(n,sun.direction)));
                o.extra=half2(saturate((_Amount-v.uv.z)/.12),ComputeFogFactor(o.pos.z));
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                clip(SAMPLE_TEXTURE2D(_Leaves,sampler_Leaves,i.uv).a-.45h);
                if(i.extra.x<1)
                {
                    // Atlas-space noise stays locked to the same leaf in both eyes.
                    float2 p=floor(i.uv*float2(512,256));
                    clip(i.extra.x-frac(52.982*frac(dot(p,float2(.06711,.00584)))));
                }
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 coord=ComputeScreenPos(TransformWorldToHClip(i.ws));
                #else
                    float4 coord=TransformWorldToShadowCoord(i.ws);
                #endif
                Light sun=GetMainLight(coord);
                half shadow=lerp(sun.shadowAttenuation,1,GetMainLightShadowFade(i.ws));
                half3 lit=i.color.rgb*_Exposure*(i.sky+sun.color*(.05h+.73h*i.color.a)*shadow*sun.distanceAttenuation);
                return half4(MixFog(lit,i.extra.y),1);
            }
            ENDHLSL
        }
    }
}
