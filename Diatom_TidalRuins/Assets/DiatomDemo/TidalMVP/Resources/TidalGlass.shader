Shader "Diatom/Tidal Glass"
{
    Properties
    {
        [PerRendererData] _MainTex("UI",2D)="white" {}
        _Size("Design units",Vector)=(550,174,0,0)
        _Radius("Corner radius",Float)=15
        _Blur("Blur",Float)=1
        _Edge("Edge",Float)=1.5
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            float4 _Size;
            float _Radius, _Blur, _Edge;
            struct Attributes { float4 pos:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=TransformObjectToHClip(v.pos.xyz);
                o.uv=v.uv;
                o.color=v.color;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 q=abs(i.uv-.5)*_Size.xy-.5*_Size.xy+_Radius;
                float d=length(max(q,0))+min(max(q.x,q.y),0)-_Radius;
                float aa=max(.5,fwidth(d));
                half alpha=saturate(.5-d/aa)*i.color.a;
                half3 col=i.color.rgb;
                if (_Blur>0)
                {
                    float2 uv=GetNormalizedScreenSpaceUV(i.pos.xy);
                    float2 r=_Blur*_ScaledScreenParams.y*.0035/_ScaledScreenParams.xy;
                    half3 scene=SampleSceneColor(uv)*4;
                    [unroll] for(int k=0;k<12;k++)
                    {
                        float a=k*2.39996;
                        scene+=SampleSceneColor(saturate(uv+float2(cos(a),sin(a))*sqrt(k+.5)*r));
                    }
                    col=col+scene*(.085/16);
                }
                if (_Edge>0) col=lerp(col,half3(.009,.31,.68),saturate(.5+(d+_Edge)/aa));
                return half4(col,alpha);
            }
            ENDHLSL
        }
    }
}
