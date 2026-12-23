Shader "Diatom/Tidal shallows"
{
 Properties {
    _Ripples("Wave normal",2D)="bump"{}
    _FoamMap("Foam pattern",2D)="black"{}
    _LightLace("Projected caustics",2D)="black"{}
    _Basin("Baked height / sunlight",2D)="white"{}
    _Sky("Sky reflection",Cube)=""{}
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Pass {
    Blend One OneMinusSrcAlpha
    ZWrite Off
    HLSLPROGRAM
    #pragma target 3.0
    #pragma vertex vert
    #pragma fragment frag
    #pragma multi_compile_instancing
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    TEXTURE2D(_Ripples); SAMPLER(sampler_Ripples);
    TEXTURE2D(_FoamMap); SAMPLER(sampler_FoamMap);
    TEXTURE2D(_LightLace); SAMPLER(sampler_LightLace);
    #include "BasinLight.hlsl"
    #include "PoolOptics.hlsl"
    TEXTURECUBE(_Sky); SAMPLER(sampler_Sky);
    CBUFFER_START(UnityPerMaterial)
    float4 _Tide, _Extinction, _Deep, _Impact, _ScreenOptions, _FoamZones;
    float4 _Prism, _Abyss, _DepthFade, _Submersion;
    float4 _Waves, _Glitter, _SunTint, _Shade, _ShadeTint, _FoamTint, _Lace, _Edge, _Specks;
    float4 _M07Params, _M07Area, _M07Fields[3], _M07Motion[3], _M07Rings[9], _M07Wake[9];
    CBUFFER_END
    #include "TidalFeedback.hlsl"
    struct A { float3 pos:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V {float4 pos:SV_POSITION; float3 ws:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
    V vert(A i){
        V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.ws=TransformObjectToWorld(i.pos); o.pos=TransformWorldToHClip(o.ws); return o;
    }
    float LaceAt(float2 uv,float t) {
      float a=SAMPLE_TEXTURE2D(_LightLace,sampler_LightLace,uv*.59+t*float2(.025,.013)).r;
      float b=SAMPLE_TEXTURE2D(_LightLace,sampler_LightLace,uv*.82-t*float2(.014,.021)).r;
      return saturate((a+b)*1.55+min(a,b)*3.1-.15);
    }
    float3 ProjectLace(float3 hit,float3 l,float3 sunColor){
        float d=_Tide.x-hit.y;
        float2 uv=(hit.xz+l.xz*d/max(l.y,.2))*_Lace.x;
        float t=_Time.y*_Lace.y;
        float mid=LaceAt(uv,t);
        float3 lace=mid.xxx;
        UNITY_BRANCH if(_Prism.z>0){
            float2 offset=_Prism.xy*lerp(.35,1.15,smoothstep(0,1.25,d));
            lace=lerp(lace,float3(LaceAt(uv+offset,t),mid,LaceAt(uv-offset,t)),_Prism.z);
        }
        float2 map=BasinUV(hit.xz);
        float visible=SunCoverage(map,BasinSample(map).g,.05*_Shade.z);
        float lit=lerp(_Prism.w,1,smoothstep(.08,.94,visible));
        float3 loss=exp(-max(.001,_Extinction.rgb)*d/max(.35,l.y));
        return lace*sunColor*loss*lit*saturate(l.y*1.6)*_Tide.z*smoothstep(.01,.12,d)*.63;
    }
    half4 frag(V i):SV_Target {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
        float2 x=i.ws.xz;
        float2 uv=BasinUV(x);
        float2 bed=BasinSample(uv).rg;
        float outer=smoothstep(.46,.5,max(abs(uv.x-.5),abs(uv.y-.5)));
        float depth=lerp(max(.001,_Tide.x-bed.x),6,outer);
        float sun=lerp(SunCoverage(uv,bed.y,.063*_Shade.z),1,outer);
        float shade=1-smoothstep(.06,.99,sun);
        float2 screen=GetNormalizedScreenSpaceUV(i.pos);
        float gap=depth;
        float visibleDepth=depth;
        float3 receiver=i.ws;
        UNITY_BRANCH if (_ScreenOptions.x>.5){
            float raw=SampleSceneDepth(screen);
            float3 hit=PoolSceneHit(screen,raw);
            float delta=TransformWorldToView(i.ws).z-TransformWorldToView(hit).z;
            if(delta>=-.01 && delta<40){
                receiver=hit;
                if(_ScreenOptions.x<1.5){
                    gap=max(0,delta);
                    visibleDepth=max(0,i.ws.y-hit.y);
                }
            }
        }
        float t=_Time.y;
        half2 a=UnpackNormal(SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,x*.18*_Waves.x+t*_Waves.y*float2(.023,.013))).xy;
        half2 b=UnpackNormal(SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,x.yx*.41*_Waves.x+t*_Waves.y*float2(-.018,.027))).yx;
        float2 slope=(a+b*.65)*(_Tide.y*4.6);
        UNITY_BRANCH if (_Impact.w>0){
            float2 delta=x-_Impact.xy;
            float r=length(delta), age=t-_Impact.z, q=r-1.7*age;
            slope+=_Impact.w*.15*delta/max(.06,r)*sin(23*q)*exp(-6*q*q-1.15*age);
        }
        float fieldFoam;
        TidalFeedback(x,t,float2(a.x,b.y),visibleDepth,slope,fieldFoam);
        float3 n=normalize(float3(slope.x,1,slope.y));
        float3 v=GetWorldSpaceNormalizeViewDir(i.ws);
        float facing=saturate(dot(n,v));
        float fres=saturate((.025+.975*pow(1-facing,_Waves.w))*_Waves.z);
        fres*=lerp(1,_Shade.y,shade*facing*(2-facing));
        float3 R=reflect(-v,n); R.y=abs(R.y);
        half3 env=SAMPLE_TEXTURECUBE_LOD(_Sky,sampler_Sky,R,1.5).rgb;
        env=min(env,half3(1.2,1.16,1.1));
        UNITY_BRANCH if (_ScreenOptions.z>1.5){
            float2 mirrorUV=screen+slope*.11*smoothstep(.01,.55,gap);
            env=lerp(env,SAMPLE_TEXTURE2D(_PoolMirror,sampler_PoolMirror,saturate(mirrorUV)).rgb,_ScreenOptions.w);
        }else if(_ScreenOptions.z>.5){
            env=lerp(env,ScreenReflection(i.ws,R,env),_ScreenOptions.w);
        }
        float3 l=GetMainLight().direction;
        float glint=saturate(dot(R,l));
        // Shape the sun lobe separately from the feathered glint threshold.
        float lobe=pow(glint,exp2(lerp(11.3,7.1,_Glitter.w)));
        float threshold=lerp(.93,.13,_Glitter.y);
        float feather=max(.015,min(.2,fwidth(lobe)*.38));
        float flash=smoothstep(threshold-feather,threshold+feather,lobe);
        float spec=(lerp(lobe,flash,_Glitter.z)+pow(glint,68)*.075)*_Glitter.x;
        float2 safe=screen;
        UNITY_BRANCH if (_ScreenOptions.y>0){
            float2 offset=slope*_ScreenOptions.y*smoothstep(.025,.56,gap);
            safe=SafeRefraction(screen,offset,i.ws.y,visibleDepth,receiver);
        }
        float path=visibleDepth*_Shade.w*lerp(1,1-.74*_Shade.x,shade)/max(.52,v.y);
        float3 trans=exp(-max(.001,_Extinction.rgb)*path);
        // Tint only the water contribution. Suppress object contrast separately.
        float tint=smoothstep(0,1,(visibleDepth-_DepthFade.x)*_DepthFade.y)*_DepthFade.z;
        float submerged=smoothstep(0,1,(visibleDepth-_Submersion.x)*_Submersion.y)*_Submersion.z;
        float through=dot(trans,float3(.25,.53,.22))*(1-submerged);
        float noise=(a.x*.65+b.y*.35)*4;
        // Measure the visible intersection before refraction. Keep the band
        // on sloping shores and vertical faces, not across horizontal steps.
        float footprint=max(.0001,length(fwidth(x)));
        float gradient=fwidth(gap)/footprint;
        float contact=smoothstep(.015,.18,gradient);
        float foamGap=gap*lerp(.92,.35,smoothstep(.12,.85,gradient));
        float drift=t*_Lace.z;
        float2 foamUV=x*_Edge.w+float2(a.y,b.x)*.18+drift*float2(.019,-.027);
        float pattern=SAMPLE_TEXTURE2D(_FoamMap,sampler_FoamMap,foamUV).r;
        float dots;
        float shore=EdgeFoam(x,foamGap,noise,drift,_FoamZones,_Edge,pattern,_Specks.xy,_Lace.w,dots);
        shore=saturate(shore*_Tide.w*1.65)*contact;
        // Modulate isolated particles with the same drifting pattern as the shore.
        float fleck=dots*lerp(.64,1.0,pattern)*(1-smoothstep(7,19,distance(x,_WorldSpaceCameraPos.xz)));
        // Uber-style panned surface mask, broken up independently of contact foam.
        float driftMask=SAMPLE_TEXTURE2D(_FoamMap,sampler_FoamMap,
            x.yx*(_Edge.w*.61)+b*.24+drift*float2(-.013,.016)).r;
        float wisps=smoothstep(.31,.85,pattern*driftMask+.085*noise)*_DepthFade.w;
        wisps*=1-smoothstep(.12,1.1,visibleDepth);
        shore=max(shore,max(fleck,wisps));
        shore=max(shore,fieldFoam * (.38 + .62*smoothstep(.08,.5,pattern + .42*driftMask + .22*noise)));
        half3 medium=lerp(_Deep.rgb*1.22,_ShadeTint.rgb,shade);
        medium=lerp(medium,_Abyss.rgb*lerp(1,.65,shade),tint);
        half3 scatter=medium*(1-trans*(1-submerged));
        half3 color=scatter*(1-fres)+env*fres+_SunTint.rgb*spec*(1-shade);
        // Fade the outer edge of the finite ocean into the skybox.
        float horizon=1-smoothstep(38,88,distance(_WorldSpaceCameraPos.xz,x));
        float transmission=through*(1-fres);
        // Add once through transmission so both ordinary Lit and stylized opaque
        // receivers work, even with refraction disabled. Ignore sky and foreground.
        float hitDepth=i.ws.y-receiver.y;
        UNITY_BRANCH if(_Tide.z>0 && hitDepth>.001 && hitDepth<12 && transmission>.001){
            color+=ProjectLace(receiver,l,GetMainLight().color)*transmission;
        }
        UNITY_BRANCH if (_ScreenOptions.y>0){
            color+=SampleSceneColor(safe)*transmission;
            transmission=0;
        }
        half3 white=_FoamTint.rgb*lerp(half3(1,1,1),half3(.63,.82,.9),shade);
        return half4(lerp(color,white,shore),1-transmission*(1-shore))*horizon;
    }
    ENDHLSL
 }
 }
}
