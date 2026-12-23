Shader "Diatom/Slide Crust"
{
    Properties
    {
        _BaseMap ("Slide", 2D) = "white" {}
        _Living ("Stalked diatoms", 2D) = "white" {}
        _Film ("Biofilm", 2D) = "white" {}
        _Sand ("Schizothrix", 2D) = "white" {}
        _Growth ("Mineralization", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Living); SAMPLER(sampler_Living);
            TEXTURE2D(_Film); SAMPLER(sampler_Film);
            TEXTURE2D(_Sand); SAMPLER(sampler_Sand);
            CBUFFER_START(UnityPerMaterial)
                float4 _Seeds[8];
                float _Count, _Growth;
            CBUFFER_END
            struct Input
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float2 grain : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float2 grain : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Input v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(v.vertex.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.uv = v.uv;
                o.grain = v.grain;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p = i.world;
                half3 n = normalize(i.normal);
                float nearest = 100;
                [unroll] for (int j=0; j<8; j++)
                {
                    float3 d = p - _Seeds[j].xyz;
                    if (j < _Count) nearest = min(nearest, dot(d,d));
                }
                float t = _Growth;
                float wave = sin(7*p.x+3*p.z) + .45*sin(19*p.z+11*p.y) + .22*sin(43*p.x+29*p.y);
                float edge = sqrt(nearest) + .045*wave;
                float spread = .115 + 4.6*t*t;
                float cover = 1-smoothstep(spread-.07,spread+.07,edge);
                float dry = smoothstep(.04,.36,t);
                float mineral = smoothstep(.18,.52,t-.105*edge);
                // Project from three axes to preserve grain size on the rails and chute.
                half3 w = pow(abs(n),4);
                w /= max(.001h,w.x+w.y+w.z);
                float3 q = p*1.85;
                #define PROJECT(tex,samp) (w.x*SAMPLE_TEXTURE2D(tex,samp,q.zy).rgb + w.y*SAMPLE_TEXTURE2D(tex,samp,q.xz).rgb + w.z*SAMPLE_TEXTURE2D(tex,samp,q.xy).rgb)
                half3 living = PROJECT(_Living,sampler_Living);
                half3 film = PROJECT(_Film,sampler_Film);
                half3 sand = PROJECT(_Sand,sampler_Sand);
                float bands = sin(135*p.y + 2.5*wave + 4*sin(3*p.x));
                half3 stone = lerp(sand, film, .21+.15*bands+.09*wave) * (.91+.09*bands);
                half3 color = lerp(lerp(living,film,dry),stone,mineral);
                color = lerp(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb,color,cover);
                if (i.grain.x > .5)
                {
                    clip(t - .24 - i.grain.y*.25 - edge*.105);
                    color = stone * (.57 + i.grain.y*.6);
                }
                Light sun = GetMainLight();
                half3 diffuse = max(SampleSH(n),half3(.19,.19,.19)) + sun.color*saturate(dot(n,sun.direction));
                return half4(color*diffuse,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
