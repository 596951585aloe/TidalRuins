Shader "Diatom/Luminous Organic"
{
    Properties
    {
        [Header(Body and Transmission)]
        [MainColor] _BaseColor ("Base Color",Color) = (0.09,0.78,0.75,1)
        _Opacity ("Opacity",Range(0,1)) = 0.96
        _CenterOpacity ("Center Opacity",Range(0,1)) = 0.94
        _EdgeOpacity ("Edge Opacity",Range(0,1)) = 0.035
        _ThicknessPower ("Thickness Power",Range(0.15,3)) = 0.74
        _EdgeDissolve ("Edge Dissolve",Range(0,1)) = 0.57

        [Header(Main Directional Light)]
        _LightColor ("Light Color",Color) = (0.83,1,0.86,1)
        _ShadowColor ("Shadow Color",Color) = (0.045,0.22,0.56,1)
        _LightInfluence ("Light Influence",Range(0,1)) = 0.86
        _LightWrap ("Light Wrap",Range(0,1)) = 0.55
        _ScatteringStrength ("Scattering Strength",Range(0,1.5)) = 0.62
        _AOStrength ("AO Strength (Vertex Red)",Range(0,1)) = 0.66

        [Header(Internal Light)]
        [HDR] _EmissionColor ("Emission Color",Color) = (0.12,0.88,0.81,1)
        _InternalEmission ("Internal Emission",Range(0,2)) = 0.4
        _PulseSpeed ("Pulse Speed (Hz)",Range(0,1)) = 0.12
        _PulseAmount ("Pulse Amount",Range(0,0.5)) = 0.065

        [Header(Organic Gradient)]
        [NoScaleOffset] _Detail ("Clouds R   Grains G",2D) = "gray" {}
        _GradientStrength ("Color Gradient",Range(0,1)) = 0.58
        _NoiseScale ("Noise Scale",Range(0.1,6)) = 0.9
        _CloudStrength ("Cloud Strength",Range(0,1)) = 0.2
        _GrainIntensity ("Grain Intensity",Range(0,1)) = 0.18
        _LocalCenter ("Mesh Center XYZ",Vector) = (0,0.0007432,-0.0001107,0)
        _LocalSize ("Mesh Length",Float) = 0.007462
        [Enum(ZY,0,XY,1,XZ,2)] _Plane ("Projection",Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "LuminousOrganic"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZTest LEqual
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _ShadowColor, _LightColor, _EmissionColor, _LocalCenter;
                float _Opacity, _CenterOpacity, _EdgeOpacity, _ThicknessPower, _EdgeDissolve;
                float _LightInfluence, _LightWrap, _ScatteringStrength, _AOStrength;
                float _InternalEmission, _PulseSpeed, _PulseAmount, _GradientStrength;
                float _NoiseScale, _CloudStrength, _GrainIntensity, _LocalSize, _Plane;
            CBUFFER_END
            TEXTURE2D(_Detail);
            SAMPLER(sampler_Detail);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                float3 local : TEXCOORD2;
                half2 aoPulse : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.viewWS = GetWorldSpaceViewDir(ws);
                float3 p = (input.positionOS.xyz - _LocalCenter.xyz) / max(1e-6,_LocalSize);
                o.local = _Plane < 0.5 ? p.zyx : (_Plane < 1.5 ? p.xyz : p.xzy);
                o.aoPulse = half2(lerp(1,saturate(input.color.r),_AOStrength),
                                  1 + _PulseAmount * sin(TWO_PI * _Time.y * _PulseSpeed));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.normalWS);
                half3 v = SafeNormalize(i.viewWS);
                half facing = saturate(abs(dot(n,v)));
                float2 uv = (i.local.xy + i.local.z * float2(0.31,-0.24)) * _NoiseScale + 0.5;
                half2 detail = SAMPLE_TEXTURE2D(_Detail,sampler_Detail,uv).rg;
                half cloud = (detail.r - 0.5h) * _CloudStrength;

                // The chord of a sphere is proportional to N.V. Soften it for other shapes.
                half thickness = pow(max(0.0001h,facing),_ThicknessPower);
                half falloff = smoothstep(0.0h,0.94h,saturate(facing + cloud * 0.32h));
                half coverage = lerp(thickness,falloff*thickness,_EdgeDissolve);
                half alpha = _Opacity * lerp(_EdgeOpacity,_CenterOpacity,coverage);

                half gradient = saturate(0.48h + i.local.y * 0.87h + i.local.x * 0.4h + cloud);
                half3 base = lerp(_BaseColor.rgb,_LightColor.rgb,gradient * gradient * _GradientStrength);
                half3 diffuse = lerp(_ShadowColor.rgb,base,saturate(0.36h + 0.5h*thickness + cloud));

                Light sun = GetMainLight();
                half3 key = max(0.0h,sun.color) * sun.distanceAttenuation;
                half power = max(key.r,max(key.g,key.b));
                half influence = saturate(power) * _LightInfluence;
                half3 lightTint = key / max(0.001h,power);
                half nl = dot(n,sun.direction);
                half wrap = saturate((nl + _LightWrap)/(1.0h + _LightWrap));
                half3 lit = lerp(_ShadowColor.rgb,base,smoothstep(0.0h,0.86h,wrap));
                lit = lerp(lit,_LightColor.rgb,wrap*wrap*0.86h);
                diffuse = lerp(diffuse,lit * lightTint,influence);

                // Forward scattering through thinner areas, with a broad lobe on the lit side.
                half back = saturate(-dot(v,sun.direction));
                half scatter = (1.0h - thickness) * (0.72h*back + 0.46h*wrap);
                half3 radiance = diffuse * i.aoPulse.x;
                radiance += _LightColor.rgb * lightTint * (scatter * _ScatteringStrength * influence);
                half glow = _InternalEmission * i.aoPulse.y * (0.13h + 0.87h*coverage);
                radiance += _EmissionColor.rgb * (glow * (0.86h + cloud + 0.18h*gradient));
                radiance += _LightColor.rgb * (detail.g * _GrainIntensity);
                return half4(radiance * alpha,alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
