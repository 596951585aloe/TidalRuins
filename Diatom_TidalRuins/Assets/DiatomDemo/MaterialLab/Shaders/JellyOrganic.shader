Shader "Diatom/Jelly Organic"
{
    Properties
    {
        [Header(Gel and Film)]
        [MainColor] _BaseColor ("Core Color", Color) = (1,0.34,0.74,1)
        _MiddleColor ("Middle Color", Color) = (0.62,0.52,1,1)
        _FilmColor ("Film Color", Color) = (0.18,0.92,1,1)
        _RimColor ("Rim Color", Color) = (0.09,0.46,1,1)
        [NoScaleOffset] _Ramp ("Gradient Weights (Linear RGBA)", 2D) = "white" {}
        _Gradient ("View Color Shift", Range(0.4,1.6)) = 1
        _Opacity ("Opacity", Range(0,1)) = 0.84
        _CoreOpacity ("Center Opacity", Range(0,1)) = 0.78
        _EdgeOpacity ("Edge Opacity", Range(0,1)) = 0.19
        _Depth ("Optical Depth", Range(0.25,3)) = 1.25
        _RimPower ("Fresnel Power", Range(0.5,8)) = 2.7
        _RimIntensity ("Fresnel Intensity", Range(0,3)) = 1.36
        _FilmLight ("Inner Film Light", Range(0,1.5)) = 0.72

        [Header(Wet Surface)]
        _LightInfluence ("Main Light Influence", Range(0,1)) = 0.65
        _HighlightColor ("Highlight Color", Color) = (0.92,1,1,1)
        _Shine ("Wet Highlight", Range(0,4)) = 1.06
        _Gloss ("Gloss", Range(0,1)) = 0.68
        _Ripple ("Surface Ripple", Range(0,0.24)) = 0.09

        [Header(Inner Light)]
        [HDR] _EmissionColor ("Emission Color", Color) = (1,0.48,0.9,1)
        _Glow ("Inner Glow", Range(0,2)) = 0.36
        _PulseSpeed ("Pulse Speed (Hz)", Range(0,1)) = 0.16
        _PulseAmount ("Pulse Amount", Range(0,0.8)) = 0.16
        [Toggle(_JELLY_LITE)] _Lite ("Lite (Skip Detail and Wet Highlight)", Float) = 0
        [NoScaleOffset] _Detail ("Clouds  Grains  Ripple  Density", 2D) = "black" {}
        _NoiseScale ("Texture Scale", Range(0.1,5)) = 1.03
        _Cloud ("Cloud Strength", Range(0,1)) = 0.38
        _GrainColor ("Grain Color", Color) = (1,0.88,1,1)
        _Grains ("Grain Brightness", Range(0,5)) = 1.2
        _Flow ("Internal Flow", Range(-0.1,0.1)) = 0.016

        [Header(Bacalar Object Space)]
        _LocalCenter ("Mesh Center XYZ", Vector) = (-0.0000002812,0.0007432039,-0.00011071435,0)
        _LocalSize ("Mesh Length", Float) = 0.007461957
        [Toggle(_JELLY_CONTRACT)] _Contract ("Optional Mesh Contraction", Float) = 0
        _Squeeze ("Contraction Amount", Range(0,0.12)) = 0.035
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "JellyOrganic"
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
            #pragma multi_compile_local_vertex _ _JELLY_CONTRACT
            #pragma shader_feature_local_fragment _ _JELLY_LITE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"

            TEXTURE2D(_Ramp);
            SAMPLER(sampler_Ramp);
            TEXTURE2D(_Detail);
            SAMPLER(sampler_Detail);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _MiddleColor, _FilmColor, _RimColor;
                float4 _EmissionColor, _GrainColor, _HighlightColor, _LocalCenter;
                float _Opacity, _CoreOpacity, _EdgeOpacity, _Depth;
                float _Gradient, _FilmLight, _RimPower, _RimIntensity, _LightInfluence;
                float _Shine, _Gloss, _Ripple, _Glow;
                float _PulseSpeed, _PulseAmount, _Lite, _NoiseScale;
                float _Cloud, _Grains, _Flow, _LocalSize, _Contract, _Squeeze;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half2 gradientPulse : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Varyings o;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 offset = i.positionOS - _LocalCenter.xyz;
                float3 positionOS = i.positionOS;
                float3 p = offset / max(_LocalSize,1e-6);
                float pulse = sin(TWO_PI * _Time.y * _PulseSpeed);
                #if defined(_JELLY_CONTRACT)
                    // Stay inside the source bounds. Scale normals by the inverse transpose.
                    float2 shrink = 1 - _Squeeze * float2(0.5 + pulse*0.5,0.25 - pulse*0.25);
                    positionOS = offset * shrink.xyx + _LocalCenter.xyz;
                    i.normalOS /= shrink.xyx;
                #endif
                float3 ws = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.viewWS = GetWorldSpaceViewDir(ws);
                // Object-locked projection works on the original mesh without UVs.
                o.uv = (p.zy + p.x * float2(0.47,-0.33)) * _NoiseScale
                     + frac(_Time.y * _Flow * float2(-0.47,1.0)) + 0.5;
                o.gradientPulse = half2(p.y * 0.71 - p.z * 0.58,1 + pulse * _PulseAmount);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.normalWS);
                half3 v = SafeNormalize(i.viewWS);
                half facing = saturate(abs(dot(n,v)));
                half angle = 1.0h - facing;
                half thickness = pow(max(0.0001h,facing),_Depth);
                half rim = pow(max(0.0001h,angle),_RimPower);
                half cloud = 0;
                half grain = 0;
                half3 specular = 0;
                #if !defined(_JELLY_LITE)
                    half4 d = SAMPLE_TEXTURE2D(_Detail,sampler_Detail,i.uv);
                    cloud = (d.r - 0.5h) * _Cloud;
                    thickness = saturate(thickness * (1 + (d.a - 0.5h)*_Cloud + cloud));
                    grain = d.g * _Grains * (0.21h + 0.48h*d.a) * smoothstep(0.43h,0.86h,facing);
                    // A fixed softbox keeps a wet glint even in an unlit specimen scene.
                    Light sun = GetMainLight();
                    half key = saturate(Max3(sun.color.r,sun.color.g,sun.color.b) * sun.distanceAttenuation);
                    half3 studio = half3(-0.52h,0.74h,-0.43h);
                    half3 h = SafeNormalize(v + lerp(studio,sun.direction,key * _LightInfluence));
                    half3 ripple = half3(d.b - 0.5h, d.a - 0.5h, d.r - 0.5h);
                    half nh = saturate(dot(normalize(n + 1.85h * _Ripple * ripple), h));
                    half soft = nh*nh;
                    soft *= soft;
                    soft *= soft;
                    half glint = pow(max(0.0001h,nh),lerp(45.0h,418.0h,_Gloss));
                    specular = _HighlightColor.rgb * (_Shine * (glint*0.88h + soft*soft*0.10h));
                #endif

                // The LUT contains four mixing weights. Palette colors remain editable.
                half t = saturate(angle*_Gradient + 0.21h + i.gradientPulse.x + cloud*0.65h);
                half4 w = SAMPLE_TEXTURE2D(_Ramp,sampler_Ramp,float2(t,0.5));
                half3 dye = w.r*_BaseColor.rgb + w.g*_MiddleColor.rgb
                          + w.b*_FilmColor.rgb + w.a*_RimColor.rgb;
                half alpha = _Opacity * lerp(_EdgeOpacity,_CoreOpacity,thickness);
                half3 color = dye * (0.42h + 0.39h * thickness + cloud) * alpha;
                color += _Opacity * (_Glow * i.gradientPulse.y * thickness * (0.76h + cloud) * _EmissionColor.rgb
                       + specular + _GrainColor.rgb * grain * (0.25h + 0.75h*thickness));
                // Add light at low coverage so the border stays transparent.
                color += _Opacity * _RimIntensity * (rim * _RimColor.rgb
                       + max(0.0h,angle-rim) * 0.26h * _FilmColor.rgb);
                #if !defined(_JELLY_LITE)
                // An offset band suggests a second membrane without a second surface.
                half band = facing - (0.54h + i.gradientPulse.x*0.46h + cloud*0.29h);
                half width = max(0.059h, fwidth(band)*1.3h);
                half inner = 1 - smoothstep(0.0h,width,abs(band));
                half sheen = 1 - smoothstep(0.0h,0.25h,abs(band));
                half light = saturate(0.52h + i.gradientPulse.x*1.8h + cloud);
                color += _Opacity * _FilmLight * _FilmColor.rgb *
                         (0.82h*inner*light + 0.38h*sheen*light + 0.48h*rim);
                #endif
                return half4(color,alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
