// M07. Local analytic waves only. No history texture or simulation pass.
// xy = centre in world XZ, z = radius or birth time, w = weight.
// _M07Params = active fields, impulses, ripple strength, foam strength.
void TidalFeedback(float2 x, float t, float2 noise, float depth, inout float2 slope, out float foam)
{
    foam = 0;
    UNITY_BRANCH if (_M07Params.x + _M07Params.y < .5 || depth < .006) return;
    UNITY_BRANCH if (any(x < _M07Area.xy) || any(x > _M07Area.zw)) return;
    float2 perturb = 0;
    [loop] for (int i = 0; i < (int)_M07Params.x; ++i)
    {
        float4 field = _M07Fields[i];
        float2 d = x - field.xy;
        float r2 = dot(d,d);
        UNITY_BRANCH if (r2 >= field.z * field.z) continue;
        float4 motion = _M07Motion[i];
        float radius = sqrt(r2);
        float weight = field.w * (1-smoothstep(.34,1,radius/field.z));
        float2 dir = motion.xy;
        bool radial = abs(motion.z) > .5;
        float2 flow = radial ? motion.z * d/max(.065,radius) : dir;
        float along = radial ? motion.z * radius : dot(d,dir);
        float across = dot(d,float2(-dir.y,dir.x));
        float travel = along - motion.w;
        float2 uv = radial ? d * 1.25 + noise.y * .15 : float2(travel * .68, across * 3.6);
        float pattern = SAMPLE_TEXTURE2D_LOD(_FoamMap,sampler_FoamMap,uv + noise * .24,0).r;
        float phase = travel * 18 + noise.x * 1.4;
        if (radial)
        {
            // Short, uneven arcs instead of a stack of equally spaced circles.
            phase += (pattern-.5)*1.8 + noise.y*2.4;
            float envelope = smoothstep(.035,.26,radius) * (.35 + .65*smoothstep(.05,.72,pattern + noise.x));
            float crest = sin(phase);
            perturb += flow * (.075 * weight * envelope * crest);
            foam = max(foam,weight * envelope * .98 * smoothstep(.42,.96,crest));
        }
        else
        {
            float wave = sin(phase);
            float strand = smoothstep(-.45,.78,sin(across * 32 + noise.y * 2.4));
            perturb += flow * weight * (.088 * wave + .032 * (pattern - .5));
            foam = max(foam,weight * (.18 + .82*smoothstep(.12,.76,pattern)) *
                strand * (.34 + .66*smoothstep(.15,.99,wave)));
        }
    }

    [loop] for (int k = 0; k < (int)_M07Params.y; ++k)
    {
        float4 ring = _M07Rings[k];
        float age = max(0,t-ring.z);
        float2 d = x - ring.xy;
        float r2 = dot(d,d);
        float2 dir = _M07Wake[k].xy;
        float segment = _M07Wake[k].z;
        if (segment > 0)
        {
            UNITY_BRANCH if (r2 > (segment+.52)*(segment+.52)) continue;
            float back = -dot(d,dir);
            float side = dot(d,float2(-dir.y,dir.x));
            float2 radial = d + dir*clamp(back,0,segment);
            float r = length(radial);
            float strength = ring.w * (1-smoothstep(.12,.66,age));
            float q = r - age*.56 + noise.x*.038;
            perturb += .076 * radial/max(r,.05) * strength * sin(29*q) * saturate(1-12*q*q);
            // Broken, narrow ribbons on either side, with no white disc at the origin.
            float wing = abs(side + noise.y*.047) - .045 - age*.15 - max(0,back)*.23;
            float v = (1-smoothstep(.018,.066,abs(wing))) * smoothstep(-.04,.045,back)
                * (1-smoothstep(segment*.63,segment+.07,back));
            // Restore small crests on the ripple itself, without filling its centre.
            float rim = (1-smoothstep(.008,.037,abs(q))) * smoothstep(.06,.16,age);
            foam = max(foam, max(v, .64*rim) * strength * _M07Wake[k].w * 2.7);
        }
        else
        {
            float radius = age * (1.72 - .27*age);
            UNITY_BRANCH if (r2 > (radius+.58)*(radius+.58)) continue;
            float r = sqrt(r2);
            float q = r-radius + dot(noise,float2(.048,.073)) * saturate(age*3);
            float band = ring.w * exp(-10*q*q-1.35*age) * (1-smoothstep(.65,1.4,age));
            float crest = sin(24*q);
            perturb += .125 * d/max(.07,r) * crest * band;
            foam = max(foam,1.22 * band * (1-smoothstep(.014,.075,abs(q + noise.y*.1))));
        }
    }
    float wet = smoothstep(.006,.07,depth);
    slope += clamp(perturb,-.24,.24) * wet * _M07Params.z;
    foam = saturate(foam * wet * _M07Params.w);
}
