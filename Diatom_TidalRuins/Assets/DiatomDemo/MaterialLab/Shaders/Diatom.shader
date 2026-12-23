Shader "Diatom/Translucent"
{
    Properties
    {
        [KeywordEnum(Membrane,Shell,Optical,Painterly)] _Style ("Structure", Float) = 0
        [MainColor] _BaseColor ("Base Color", Color) = (0.08,0.68,0.62,1)
        _Opacity ("Opacity", Range(0,1)) = 0.85
        _CenterOpacity ("Center Opacity", Range(0,1)) = 0.15

        [Header(Fresnel)]
        _FresnelColor ("Fresnel Color", Color) = (0.58,1,0.93,1)
        _FresnelIntensity ("Fresnel Intensity", Range(0,3)) = 1
        _FresnelPower ("Fresnel Power", Range(0.5,8)) = 3
        _EdgeSoftness ("Edge Softness", Range(0,1)) = 0.6

        [Header(Luminescence)]
        [HDR] _EmissionColor ("Emission Color", Color) = (0.12,0.8,0.72,1)
        _EmissionIntensity ("Emission Intensity", Range(0,3)) = 0.48
        _InnerGlow ("Inner Glow", Range(0,1)) = 0.19
        _PulseSpeed ("Pulse Speed (Hz)", Range(0,2)) = 0.14
        _PulseAmount ("Pulse Amount", Range(0,0.4)) = 0.055

        [Header(Local Space Detail)]
        [NoScaleOffset] _Detail ("Clouds R   Grains G", 2D) = "gray" {}
        _TextureScale ("Texture Scale", Range(0.1,6)) = 1
        _TextureIntensity ("Texture Intensity", Range(0,1)) = 0.85
        _NoiseScale ("Noise Scale", Range(0.1,6)) = 1
        _LocalCenter ("Mesh Center XYZ", Vector) = (0,0.0007432,-0.0001107,0)
        _LocalSize ("Mesh Length", Float) = 0.007462
        [Enum(ZY,0,XY,1,XZ,2)] _Plane ("Projection", Float) = 0

        [Header(Membrane)]
        _GrainBrightness ("Grain Brightness", Range(0,8)) = 1

        [Header(Siliceous Shell)]
        [Enum(Lattice,0,Rosette,1,Pennate,2)] _ShellPattern ("Shell Pattern", Float) = 1
        [HideInInspector] [NonModifiableTextureData] [NoScaleOffset] _ValveSector ("Valve sector", 2D) = "black" {}
        _CoreRadius ("Core Radius", Range(0.08,0.72)) = 0.36
        _ValveWidth ("Valve Width", Range(0.2,1.5)) = 1
        _ValveTaper ("Tip Taper", Range(0,0.85)) = 0
        _ShellVariation ("Organic Variation", Range(0,1)) = 0.52
        _RidgeLight ("Ridge Brightness", Range(0,2)) = 1
        _PoreSize ("Pore Size", Range(0.1,0.49)) = 0.36
        _PoreDensity ("Pore Density", Range(3,80)) = 24
        _RadialDensity ("Radial Density", Range(0,64)) = 18
        _Stagger ("Row Stagger", Range(0,1)) = 1
        _Contrast ("Pattern Contrast", Range(0,2)) = 1

        [Header(Optics and Pigment)]
        _AccentColor ("Gradient Color", Color) = (0.12,0.48,0.93,1)
        _IridescenceIntensity ("Iridescence Intensity", Range(0,1)) = 0.6
        _ColorGradient ("Color Gradient", Range(0.1,3)) = 1
        _OpticalDepth ("Optical Depth", Range(0,2)) = 0.9
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "Diatom"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            Cull Back
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _STYLE_MEMBRANE _STYLE_SHELL _STYLE_OPTICAL _STYLE_PAINTERLY
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _FresnelColor, _EmissionColor, _AccentColor, _LocalCenter;
                float _Opacity, _CenterOpacity, _FresnelIntensity, _FresnelPower, _EdgeSoftness;
                float _EmissionIntensity, _InnerGlow, _PulseSpeed, _PulseAmount;
                float _TextureScale, _TextureIntensity, _NoiseScale, _LocalSize, _Plane, _GrainBrightness;
                float _PoreSize, _PoreDensity, _RadialDensity, _Stagger, _Contrast;
                float _ShellPattern, _CoreRadius, _ValveWidth, _ValveTaper, _ShellVariation, _RidgeLight;
                float _IridescenceIntensity, _ColorGradient, _OpticalDepth, _Style;
            CBUFFER_END
            TEXTURE2D(_Detail);
            SAMPLER(sampler_Detail);
            TEXTURE2D(_ValveSector);
            SAMPLER(sampler_ValveSector);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                float3 local : TEXCOORD2;
                half pulse : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.viewWS = GetWorldSpaceViewDir(ws);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 p = (input.positionOS.xyz - _LocalCenter.xyz) / max(1e-6, _LocalSize);
                o.local = _Plane < 0.5 ? p.zyx : (_Plane < 1.5 ? p.xyz : p.xzy);
                o.pulse = 1 + _PulseAmount * sin(_Time.y * TWO_PI * _PulseSpeed);
                return o;
            }

            // Fade unresolved pores towards mean coverage.
            float Pores(float2 p, out float pixel)
            {
                float2 cell = p * _PoreDensity;
                cell.y *= lerp(1,1.1547,_Stagger);
                pixel = max(length(ddx(cell)),length(ddy(cell)));
                float aa = max(0.005,0.52 * pixel);
                cell.x += frac(floor(cell.y + 0.5) * 0.5) * _Stagger;
                float d = length(frac(cell + 0.5) - 0.5);
                float bone = smoothstep(_PoreSize-aa,_PoreSize+aa,d);
                float mean = 1 - PI * _PoreSize * _PoreSize * lerp(1,1.1547,_Stagger);
                return lerp(bone,mean,smoothstep(0.27,0.85,pixel));
            }

            float Skeleton(float2 p)
            {
                float pixel;
                float bone = Pores(p,pixel);
                float r = max(length(p),0.0001);
                float rays = round(_RadialDensity);
                float theta = atan2(p.y,abs(p.x) + 1e-6) * (rays / TWO_PI) + 0.32 * r;
                float width = max(0.005,pixel * rays / (TWO_PI * r * _PoreDensity));
                float rib = 1-smoothstep(0.035,0.065 + 0.5*width,abs(frac(theta + 0.5)-0.5));
                rib *= step(0.5,rays) * (1-smoothstep(0.2,0.65,width));
                return saturate(((bone * 0.8 + rib * 0.55) - 0.5) * _Contrast + 0.5);
            }

            // Use a single mipmapped sector for both radial valves and bilateral rows.
            // x = silica coverage, y = raised edges. Coordinates stay fixed to the mesh.
            float2 Valve(float2 local, float noise, float count)
            {
                float2 q = local * 2;
                q.x /= _ValveWidth * max(0.15,1 - _ValveTaper * q.y*q.y);
                float drift = (noise - 0.5) * _ShellVariation;
                float r, u;
                float2 du;
                UNITY_BRANCH
                if (_ShellPattern < 1.5)
                {
                    r = max(length(q),0.0001);
                    float angleScale = count / PI;
                    u = atan2(q.y,q.x + 1e-6) * angleScale;
                    // Differentiate before the angle wraps so the seam isn't blurred.
                    float2 tangent = float2(-q.y,q.x) * (angleScale / max(0.001,dot(q,q)));
                    du = float2(dot(tangent,ddx(q)),dot(tangent,ddy(q)));
                }
                else
                {
                    // Paired striae follow the long axis and converge at the two poles.
                    r = abs(q.x) * rsqrt(max(0.025,1 - q.y*q.y));
                    u = (q.y * (1 - 0.095 * saturate(r)) + 1) * (0.5 * count);
                    du = float2(ddx(u),ddy(u));
                }

                float v = (r - _CoreRadius) / (1 - _CoreRadius);
                float2 sectorUV = float2(u + 0.5 + 0.32 * drift, v + 0.065 * drift);
                float2 sector = SAMPLE_TEXTURE2D_GRAD(_ValveSector,sampler_ValveSector,sectorUV,
                    float2(du.x,ddx(v)),float2(du.y,ddy(v))).rg;
                float pixel;
                float sieve = Pores(local * (_TextureScale * 3.2),pixel);
                float aa = max(0.002,0.55 * fwidth(r));
                float core = 1 - smoothstep(_CoreRadius-aa,_CoreRadius+aa,r);
                float edgeDist = abs(r - _CoreRadius);
                float ring = (1-smoothstep(0,0.013+aa,edgeDist)) * saturate(0.021/aa);
                float grad = smoothstep(0,_CoreRadius,r);
                float2 center = float2(0.065 + sieve * (0.34+0.42*grad) + grad*0.28,0.35*sieve*grad);
                float2 pattern = lerp(sector,center,core);
                pattern += ring * float2(0.36,0.83);
                pattern *= 1 + drift * 1.25;
                pattern.x = (pattern.x - 0.5) * _Contrast + 0.5;
                return saturate(pattern);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.normalWS);
                half grazing = 1 - saturate(abs(dot(n,normalize(i.viewWS))));
                half edge = pow(max(grazing,0.0001),_FresnelPower);
                edge = lerp(edge,edge * (2-edge),_EdgeSoftness);
                float2 p = i.local.xy * _TextureScale;
                float2 uv = (p + i.local.z * float2(0.27,-0.33)) * _NoiseScale + 0.5;
                half2 detail = SAMPLE_TEXTURE2D(_Detail,sampler_Detail,uv).rg;
                half cloud = (detail.r - 0.5h) * _TextureIntensity;
                half wash = saturate(0.5 + i.local.y * 0.6 + i.local.x * 0.4 + cloud);
                half3 tint = _BaseColor.rgb;
                half body = _CenterOpacity;
                half glow = _InnerGlow;
                half grainLight = 0;
                half rim = edge;
                half3 rimTint = _FresnelColor.rgb;

                #if defined(_STYLE_SHELL)
                    float count = round(_RadialDensity);
                    half2 valve = 0;
                    UNITY_BRANCH
                    if (_ShellPattern < 0.5 || count < 1)
                        valve.x = Skeleton(p);
                    else
                        valve = Valve(i.local.xy,detail.r,count);
                    half strut = lerp(0.5,valve.x,_TextureIntensity);
                    half ridge = valve.y * _TextureIntensity * _RidgeLight;
                    body = lerp(body * 0.25, 0.22 + body * 0.78, strut);
                    tint = lerp(tint,rimTint,0.36 * strut + 0.14 * wash);
                    tint += rimTint * (ridge * 1.92);
                    glow *= (0.1 + 1.35 * strut);
                    rim *= 0.62 + 0.38 * strut;
                #elif defined(_STYLE_OPTICAL)
                    half film = saturate(grazing * _ColorGradient + 0.17 * wash + cloud * 0.22);
                    half band = 4 * film * (1-film);
                    band *= band;
                    half depth = saturate(band * _OpticalDepth);
                    tint = lerp(tint,_AccentColor.rgb,band * _IridescenceIntensity);
                    rimTint = lerp(rimTint,_AccentColor.rgb,(1-film)*_IridescenceIntensity);
                    body += depth * 0.17;
                    glow *= 0.6 + depth;
                    rim += 0.055 * depth;
                    tint += _AccentColor.rgb * (0.37 * depth * _IridescenceIntensity);
                #elif defined(_STYLE_PAINTERLY)
                    half drift = SAMPLE_TEXTURE2D(_Detail,sampler_Detail,uv.yx*1.67 + cloud*0.36).r;
                    half pigment = saturate(0.5 + _ColorGradient * (cloud*1.22 + (drift-0.5)*_TextureIntensity + (wash-0.5)*0.48));
                    tint = lerp(tint,_AccentColor.rgb,pigment);
                    body *= 0.5 + 1.16*pigment;
                    glow *= 0.34 + 1.22*pigment;
                    rim *= 0.79 + 0.34*pigment;
                    rimTint = lerp(tint,rimTint,0.57 + 0.35*pigment);
                #else
                    // Fade out the original flecks below 1. Above 1 add only light, never opacity.
                    half mask = detail.g * _TextureIntensity;
                    half grain = mask * saturate(_GrainBrightness);
                    grainLight = mask * max(0, _GrainBrightness - 1) * 0.24;
                    tint = lerp(tint,_AccentColor.rgb,0.45 * wash);
                    body *= 0.77 + 0.45 * wash;
                    body += grain * 0.24;
                    glow *= 0.56 + wash + grain * 3;
                #endif

                half alpha = saturate(lerp(body,1.0h,saturate(rim * 0.88))) * _Opacity;
                half3 emission = _EmissionColor.rgb * (glow + rim * 0.32) * _EmissionIntensity;
                half3 color = tint * (0.76 - 0.34 * edge) + rimTint * (rim * _FresnelIntensity) + emission * i.pulse;
                return half4(color * alpha + _EmissionColor.rgb * (grainLight * _Opacity),alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
