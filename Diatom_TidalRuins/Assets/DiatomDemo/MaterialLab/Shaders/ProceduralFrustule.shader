Shader "Diatom/Procedural Frustule"
{
    Properties
    {
        [Header(Baked Structure)]
        [NoScaleOffset] _Structure ("Frustule Mask (Linear RGBA)", 2D) = "black" {}
        [MainColor] _BaseColor ("Silica Color", Color) = (0.06,0.55,0.63,1)
        _StriaColor ("Striae Color", Color) = (0.48,0.92,0.86,1)
        _PoreColor ("Pore Rim Color", Color) = (0.55,0.93,0.98,1)
        _NodeColor ("Raphe and Rosette Color", Color) = (0.86,1,0.88,1)
        _Opacity ("Opacity", Range(0,1)) = 0.86
        _CenterOpacity ("Membrane Opacity", Range(0,1)) = 0.16
        _StriaStrength ("Striae Brightness", Range(0,2)) = 1
        _PoreStrength ("Pore Rim Brightness", Range(0,2)) = 1
        _NodeStrength ("Raphe and Rosette Brightness", Range(0,2)) = 1
        _Density ("Skeleton Opacity", Range(0,1)) = 0.65

        [Header(Optics)]
        _FresnelColor ("Fresnel Color", Color) = (0.55,1,0.93,1)
        _FresnelPower ("Fresnel Power", Range(0.5,8)) = 2.5
        _FresnelIntensity ("Fresnel Intensity", Range(0,2)) = 0.94
        _AngleColor ("Grazing Tint", Color) = (0.22,0.57,0.99,1)
        _AngleShift ("View Color Shift", Range(0,1)) = 0.52
        [HDR] _EmissionColor ("Emission Color", Color) = (0.16,0.91,0.76,1)
        _EmissionIntensity ("Emission Intensity", Range(0,2)) = 0.35
        _PulseSpeed ("Pulse Speed (Hz)", Range(0,1)) = 0.11
        _PulseAmount ("Pulse Amount", Range(0,0.45)) = 0.08
        _ColorDrift ("Pulse Color Shift", Range(0,0.5)) = 0.08

        [Header(Object Space Projection)]
        [Enum(ZY,0,XY,1,XZ,2)] _Plane ("Projection", Float) = 0
        _LocalCenter ("Mesh Center XYZ", Vector) = (0,0.0007432,-0.0001107,0)
        _LocalSize ("Valve Length", Float) = 0.007462
        _Aspect ("Valve Width / Length", Range(0.1,2)) = 0.47
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "Frustule"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Structure);
            SAMPLER(sampler_Structure);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _StriaColor, _PoreColor, _NodeColor;
                float4 _FresnelColor, _AngleColor, _EmissionColor, _LocalCenter;
                float _Opacity, _CenterOpacity, _StriaStrength, _PoreStrength, _NodeStrength, _Density;
                float _FresnelPower, _FresnelIntensity, _AngleShift, _EmissionIntensity;
                float _PulseSpeed, _PulseAmount, _ColorDrift, _Plane, _LocalSize, _Aspect;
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
                float3 viewWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half2 pulse : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(input.positionOS);
                o.positionCS = TransformWorldToHClip(ws);
                o.viewWS = GetWorldSpaceViewDir(ws);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 p = (input.positionOS - _LocalCenter.xyz) / max(1e-6, _LocalSize);
                float2 valve = _Plane < 0.5 ? p.zy : (_Plane < 1.5 ? p.xy : p.xz);
                o.uv = valve * float2(rcp(max(0.01,_Aspect)),1) + 0.5;
                float wave = sin(TWO_PI * _Time.y * _PulseSpeed);
                o.pulse = half2(1 + wave * _PulseAmount, (0.5 + wave * 0.5) * _ColorDrift);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // RGB contains structural masks. A stores optical thickness, not cutout alpha.
                half4 m = SAMPLE_TEXTURE2D(_Structure,sampler_Structure,i.uv);
                half facing = saturate(abs(dot(normalize(i.normalWS),SafeNormalize(i.viewWS))));
                half angle = 1.0h - facing;
                half rim = pow(max(0.0001h,angle),_FresnelPower) * _FresnelIntensity;
                half shift = saturate(angle * (2.0h-angle) * _AngleShift + i.pulse.y);
                half3 glass = lerp(_BaseColor.rgb,_AngleColor.rgb,shift);
                half3 ribs = _StriaColor.rgb * (m.r * _StriaStrength)
                           + _PoreColor.rgb * (m.g * _PoreStrength)
                           + _NodeColor.rgb * (m.b * _NodeStrength);
                half3 color = glass * (0.46h + 0.25h*m.a) + ribs;
                color += _EmissionColor.rgb * (_EmissionIntensity * m.a * i.pulse.x);
                color += _FresnelColor.rgb * rim;
                half alpha = _Opacity * saturate(_CenterOpacity + _Density*m.a + 0.54h*rim);
                return half4(color * alpha,alpha);
            }
            ENDHLSL
        }
    }
    CustomEditor "Diatom.MaterialLab.Editor.FrustuleInspector"
    FallBack Off
}
