Shader "Diatom/Sunlit limestone"
{
 Properties {
    _Basin("Height and sun",2D)="white"{}
    _StainMap("Wet stone breakup",2D)="gray"{}
    _Sky("Sky reflection",Cube)=""{}
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass {
    HLSLPROGRAM
    #pragma target 3.0
    #pragma vertex vert
    #pragma fragment frag
    #pragma multi_compile_instancing
    #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "BasinLight.hlsl"
    TEXTURE2D(_StainMap); SAMPLER(sampler_StainMap);
    TEXTURECUBE(_Sky); SAMPLER(sampler_Sky);
    CBUFFER_START(UnityPerMaterial)
    float4 _Tide, _Extinction, _Deep, _Impact, _Shade, _RockShade;
    float4 _Stain, _WetTint, _GrowthTint;
    CBUFFER_END
    struct A {float3 pos:POSITION; float3 normal:NORMAL; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID};
    struct V {float4 pos:SV_POSITION; float3 ws:TEXCOORD0; float3 n:TEXCOORD1; half4 color:COLOR; UNITY_VERTEX_OUTPUT_STEREO};
    V vert(A i){
      V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
      o.ws=TransformObjectToWorld(i.pos); o.pos=TransformWorldToHClip(o.ws);
      o.n=TransformObjectToWorldNormal(i.normal); o.color=i.color; return o;
    }
    half4 frag(V i):SV_Target {
      UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
      Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws));
      float3 l=sun.direction, n=normalize(i.n), v=GetWorldSpaceNormalizeViewDir(i.ws);
      float d=_Tide.x-i.ws.y;
      float2 mapUV=BasinUV(i.ws.xz);
      float2 bake=BasinSample(mapUV).rg;
      float wetDepth=smoothstep(0,1.4,d);
      float visibility=SunCoverage(mapUV,bake.y,(.038+.036*wetDepth)*_Shade.z);
      float mapped=(1-smoothstep(.05,.24,abs(i.ws.y-bake.x)))*smoothstep(.04,.5,n.y);
      mapped*=all(saturate(mapUV)==mapUV) && _BasinArea.w>0 ? 1 : 0;
      float lit=lerp(sun.shadowAttenuation,visibility,mapped);
      float direct=saturate(dot(n,l))*lit;
      float2 plane=i.ws.xz+i.ws.y*float2(.65,.48);
      // Two fixed projections keep the pattern attached to the stone as tides change.
      float2 rock=i.ws.xz-i.ws.y*float2(.39,.92);
      float broad=SAMPLE_TEXTURE2D(_StainMap,sampler_StainMap,plane*_Stain.z*.47).r;
      float grain=SAMPLE_TEXTURE2D(_StainMap,sampler_StainMap,rock.yx*_Stain.z*1.84).r;
      float patches=smoothstep(.09,.57,.68*broad+.32*grain);
      float h=-d/max(.01,_Extinction.w);
      float irregular=h+(patches-.46)*_Stain.y*.64;
      float aa=clamp(fwidth(irregular)*.6,.018,.14);
      float upper=1-smoothstep(.92-aa,1+aa,irregular);
      float middle=1-smoothstep(.5-aa,.56+aa,irregular);
      float nearLine=1-smoothstep(.14-aa,.25+aa,h+(grain-.28)*_Stain.y*.46);
      float flooded=smoothstep(0,.04,d);
      float stain=_Stain.x*(1-flooded);
      float wet=stain*(.28*upper+.44*middle+.28*nearLine);
      half3 surfaceColor=lerp(half3(1,1,1),_WetTint.rgb,upper*.58);
      surfaceColor*=1-.34*middle;
      surfaceColor=lerp(surfaceColor,_GrowthTint.rgb,nearLine*_Stain.w*(.6+.4*patches));
      half3 albedo=i.color.rgb*lerp(1,.61,flooded)*lerp(half3(1,1,1),surfaceColor,stain);
      albedo*=1+wet*(patches-.5)*.28;
      half3 absorption=exp(-max(.001,_Extinction.rgb)*max(0,d)/max(.35,l.y));
      half3 fill=lerp(half3(.075,.11,.17),half3(.31,.49,.57),saturate(.4+.6*n.y));
      fill*=lerp(lerp(half3(1,1,1),_RockShade.rgb,.55+.45*flooded),half3(1,1,1),smoothstep(.02,.48,direct));
      fill*=lerp(half3(1,1,1),half3(.46,1.06,.87),flooded);
      half3 result=albedo*(fill+sun.color*absorption*(.7*direct));
      float3 refl=reflect(-v,n);
      float gloss=pow(1-saturate(dot(n,v)),4);
      half3 sky=SAMPLE_TEXTURECUBE_LOD(_Sky,sampler_Sky,refl,3).rgb;
      result+=wet*((.012+.17*gloss)*sky+pow(saturate(dot(refl,l)),94)*direct);
      return half4(result,1);
    }
    ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 }
}
