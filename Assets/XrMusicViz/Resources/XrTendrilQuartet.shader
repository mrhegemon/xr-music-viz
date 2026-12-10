Shader "XrMusicViz/TendrilQuartet"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma target 3.0
            #include "XrTonandi.cginc"

            // Parts (uv0.w): 0 marginal tendril, 1 oral arm, 2 bell, 3 inner glow, 4 speck of snow, 5 halo, 6 plume,
            // 7 bokeh disc.
            // Tendrils: uv0.z = creature, uv1 = (angle, seed, length factor, pull toward the clump axis), uv2.x = curl.
            // Bell: uv0 = (ring, around, creature). Halo, plume and glow: uv0.z = creature. Motes: uv0.z = seed, and the
            // vertex is where in its loop it starts.
            // What the fragment draws (shape.z): 0 ribbon, 0.25 thread with a bloom, 1 round dot, 2 soft glow, 3 bell,
            // 4 plume, 5 bokeh.
            float4 _Clock;     // time
            float4 _Audio;     // bass, mid, treble, treble hit
            float4 _Jelly[4];  // centre, bell radius
            float4 _Beat[4];   // seconds since its hit, hit strength, tendril length, swim phase
            float4 _Orient[4]; // cos and sin of tilt, cos and sin of roll
            float4 _Pull[4];   // hand position, grip
            float4 _Mood[4];   // how loud its quarter is against its own peak, and that quarter's energy

            // Jolt, Contraction, Place and Tendril must match TendrilQuartetSim.
            float Jolt(float age, float strength)
            {
                if (age <= 0.0) return 0.0;
                float k = age / 0.2;
                return strength * 0.13 * k * exp(1.0 - k);
            }

            float Contraction(float age, float strength, float phase)
            {
                float hit = age <= 0.0 ? 0.0 : strength * (age < 0.09 ? smoothstep(0.0, 0.09, age) : exp(-(age - 0.09) / 0.28));
                float swim = max(0.0, sin(phase));
                swim = 0.45 * swim * swim * swim;
                return hit + swim * (1.0 - hit);
            }

            float3 Turn(int c, float3 l)
            {
                float4 o = _Orient[c];
                float ty = l.y * o.x - l.z * o.y;
                float tz = l.y * o.y + l.z * o.x;
                return float3(l.x * o.z - ty * o.w, l.x * o.w + ty * o.z, tz);
            }

            float3 Place(int c, float3 l)
            {
                return _Jelly[c].xyz + Turn(c, l);
            }

            float3 Tendril(int c, bool oral, float theta, float seed, float reach, float pull, float curl, float s)
            {
                float4 beat = _Beat[c];
                float len = beat.z * reach;
                float phase = beat.w;
                float radius = _Jelly[c].w;
                float shut = Contraction(beat.x - 0.32 * s, beat.y, phase - 1.8 * s);
                float amp = (0.06 + 0.07 * _Audio.y) * s * sqrt(sqrt(s));
                float sway = sin(phase * 1.7 - 5.2 * s + theta * 2.0 + seed * 6.3) * amp
                    + curl * s * s * sin(s * 11.0 + seed * 30.0 + phase * 1.3);
                float swing = cos(phase * 1.2 - 3.9 * s + seed * 9.0) * amp * 0.7;
                float radial;
                float side;
                float lift;
                if (!oral)
                {
                    radial = radius * 0.99 * (1.0 - 0.22 * shut) * (1.0 - 0.35 * s) + swing + 0.12 * radius * sin(s * 3.1416);
                    side = sway;
                    lift = -len * s;
                }
                else
                {
                    radial = radius * 0.17 * (1.0 - 0.4 * shut) + 0.05 * s + swing * 0.6;
                    side = sway * 0.6 + 0.016 * sin(s * 26.0 + seed * 20.0) * s;
                    lift = 0.03 - len * 0.62 * s;
                }
                lift += Jolt(beat.x - 0.35 * s, beat.y) - Jolt(beat.x, beat.y);
                float swirl = theta + pull * smoothstep(0.0, 1.0, s);
                float ct = cos(swirl);
                float st = sin(swirl);
                float3 p = Place(c, float3(ct * radial - st * side, lift, st * radial + ct * side));
                p.y += Jolt(beat.x, beat.y);
                float grip = _Pull[c].w;
                if (grip > 0.0) p += (_Pull[c].xyz - p) * (grip * s * sqrt(s));
                return p;
            }

            // The middle of the cloud of tendrils: where the plume of light hangs.
            float3 Plume(int c, float s)
            {
                float4 beat = _Beat[c];
                float phase = beat.w;
                float amp = (0.04 + 0.05 * _Audio.y) * s * sqrt(s);
                float sx = sin(phase * 1.7 - 5.2 * s + (float)c * 1.9) * amp;
                float sz = cos(phase * 1.2 - 3.9 * s + (float)c * 2.7) * amp * 0.7;
                float lift = -beat.z * 0.92 * s + Jolt(beat.x - 0.35 * s, beat.y) - Jolt(beat.x, beat.y);
                float3 p = Place(c, float3(sx, lift, sz));
                p.y += Jolt(beat.x, beat.y);
                return p;
            }

            // A voice's hue. A dark one (the violet against a violet backdrop) is lifted toward white and made to
            // glow harder, so each of the four reads against the backdrop whatever the palette.
            float3 Voice(int c, out float boost)
            {
                float3 hue = TnRamp(0.05 + 0.3 * (float)c);
                float lum = dot(hue, float3(0.2126, 0.7152, 0.0722));
                float dark = saturate((0.26 - lum) * 1.9);
                boost = 1.0 + 0.45 * dark;
                return lerp(hue, float3(1.0, 1.0, 1.0), dark * 0.8);
            }

            // Nearer than the middle of the group glows a little more and farther a little less.
            float DepthGain(float3 local)
            {
                float away = (distance(_WorldSpaceCameraPos, TnToWorld(local))
                    - distance(_WorldSpaceCameraPos, TnToWorld(float3(0.0, 0.0, 0.0)))) / max(TnScale(), 0.2);
                return clamp(1.0 - 0.4 * away, 0.76, 1.2);
            }

            TnVaryings vert(TnAttributes v)
            {
                TnVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(TnVaryings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                int part = (int)(v.uv0.w + 0.5);
                float cover = 0.0;
                float3 white = float3(1.0, 1.0, 1.0);

                if (part == 4 || part == 7)
                {
                    float seed = v.uv0.z;
                    // 2.2 / (20 pi): a whole number of loops per wrap of the clock.
                    float rate = 0.035014 * (1.0 + floor(seed * 3.0));
                    float3 p = float3(
                        v.vertex.x + 0.06 * sin(_Clock.x * 0.5 + seed * 6.28),
                        fmod(v.vertex.y + _Clock.x * rate, 2.2) - 1.2,
                        v.vertex.z);
                    float gain = DepthGain(p);
                    float3 tint = lerp(TnRamp(seed), white, 0.4);
                    if (part == 4)
                    {
                        float light = (0.15 + 0.5 * _Audio.z * step(0.55, seed) + 0.8 * _Audio.w * step(0.82, seed))
                            * (0.8 + 0.2 * sin(_Clock.x * 1.3 + seed * 40.0)) * gain;
                        o.pos = TnDot(p, v.uv0.xy, 0.006 + 0.007 * seed, cover);
                        o.color = float4(tint * (light * cover), 0.1 * cover);
                        o.shape = float4(v.uv0.xy, 1.0, 0.7);
                    }
                    else
                    {
                        // An out-of-focus disc glows in the palette's own colour: whitened, it only greys the backdrop.
                        float light = (0.075 + 0.05 * _Audio.x) * gain;
                        o.pos = TnDot(p, v.uv0.xy, 0.05 + 0.07 * seed, cover);
                        o.color = float4(lerp(TnRamp(seed), white, 0.06) * (light * cover), 0.0);
                        o.shape = float4(v.uv0.xy, 5.0, 0.0);
                    }
                    return o;
                }

                int c = (int)(v.uv0.z + 0.5);
                float4 jelly = _Jelly[c];
                float4 beat = _Beat[c];
                float level = _Mood[c].x;
                float boost;
                float3 hue = Voice(c, boost);
                float gain = DepthGain(jelly.xyz) * boost;
                float hit = beat.y * smoothstep(0.0, 0.05, beat.x) * exp(-beat.x * 3.5);
                float shut = Contraction(beat.x, beat.y, beat.w);

                if (part == 5)
                {
                    // The soft light around the animal, which spills onto the backdrop and flares with its hit.
                    float3 p = Place(c, float3(0.0, jelly.w * 0.25, 0.0));
                    p.y += Jolt(beat.x, beat.y);
                    float light = (0.085 + 0.2 * level + 0.5 * hit) * gain;
                    o.pos = TnDot(p, v.uv0.xy, jelly.w * (2.1 + 0.5 * hit + 0.3 * level), cover);
                    o.color = float4(hue * (light * cover), 0.0);
                    o.shape = float4(v.uv0.xy, 2.0, 0.0);
                }
                else if (part == 6)
                {
                    float s = v.uv0.x;
                    float3 p = Plume(c, s);
                    float other = s < 0.97 ? s + 0.03 : s - 0.03;
                    float3 q = Plume(c, other);
                    float3 tangent = s < 0.97 ? q - p : p - q;
                    float d = (s - beat.x * 1.5) / 0.12;
                    float ripple = exp(-d * d) * beat.y * exp(-beat.x * 1.1);
                    float fade = smoothstep(0.0, 0.14, s) * pow(1.0 - s, 1.3);
                    float light = (0.06 + 0.17 * level + 0.35 * ripple) * fade * gain;
                    float width = jelly.w * (0.5 + 0.75 * sqrt(s)) * (0.9 + 0.25 * level);
                    o.pos = TnStrand(p, tangent, v.uv0.y, width, cover);
                    o.color = float4(hue * (light * cover), 0.0);
                    o.shape = float4(v.uv0.y, 0.0, 4.0, 0.0);
                }
                else if (part <= 1)
                {
                    bool oral = part == 1;
                    float s = v.uv0.x;
                    float3 p = Tendril(c, oral, v.uv1.x, v.uv1.y, v.uv1.z, v.uv1.w, v.uv2.x, s);
                    float other = s < 0.97 ? s + 0.03 : s - 0.03;
                    float3 q = Tendril(c, oral, v.uv1.x, v.uv1.y, v.uv1.z, v.uv1.w, v.uv2.x, other);
                    float3 tangent = s < 0.97 ? q - p : p - q;
                    // The hit's light runs down the tendril after the jolt.
                    float d = (s - beat.x * 1.5) / 0.09;
                    float ripple = exp(-d * d) * beat.y * exp(-beat.x * 1.1);
                    if (!oral)
                    {
                        // A thread of light with its own bloom: the quad is wider than the thread.
                        float light = lerp(0.78, 0.22, s) + ripple * 1.6;
                        float radius = lerp(0.0042, 0.0013, s) * (1.0 + 0.7 * ripple);
                        o.pos = TnStrand(p, tangent, v.uv0.y, radius * 2.6, cover);
                        o.color = float4(hue * (light * gain * cover), saturate(light) * 0.6 * cover);
                        o.shape = float4(v.uv0.y, saturate(0.3 + 0.6 * ripple), 0.25, 0.25 + 0.5 * ripple);
                    }
                    else
                    {
                        float light = lerp(0.62, 0.26, s) + ripple * 1.1;
                        float radius = lerp(0.013, 0.003, s) * (0.85 + 0.35 * sin(s * 40.0 + v.uv1.y * 10.0));
                        float3 colour = lerp(lerp(hue, white, 0.28), white, saturate(ripple * 0.55));
                        o.pos = TnStrand(p, tangent, v.uv0.y, radius, cover);
                        o.color = float4(colour * (light * gain * cover), saturate(light) * 0.6 * cover);
                        o.shape = float4(v.uv0.y, 0.0, 0.0, 0.1);
                    }
                }
                else if (part == 2)
                {
                    float ring = v.uv0.x;
                    float theta = v.uv0.y * 6.2831853;
                    float ring2 = ring * ring;
                    float a = ring * 1.45;
                    float r = jelly.w * sin(a) * (1.0 - 0.22 * shut * ring * sqrt(ring))
                        * (1.0 + 0.04 * sin(theta * 10.0 + beat.w) * ring2 * ring2 * ring2);
                    float y = jelly.w * 0.9 * (cos(a) - cos(1.45)) * (1.0 + 0.24 * shut);
                    float3 p = Place(c, float3(cos(theta) * r, y, sin(theta) * r));
                    p.y += Jolt(beat.x, beat.y);
                    float3 n = Turn(c, normalize(float3(cos(theta) * sin(a) * 0.9, cos(a) + 0.02, sin(theta) * sin(a) * 0.9)));
                    float3 wp = TnToWorld(p);
                    float3 wn = normalize(mul(unity_ObjectToWorld, float4(n, 0.0)).xyz);
                    float facing = abs(dot(wn, normalize(_WorldSpaceCameraPos - wp)));
                    o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1.0));
                    o.color = float4(hue * ((0.8 + 0.35 * level + 0.8 * hit) * gain), 1.0);
                    o.shape = float4(ring, v.uv0.y, 3.0, 1.0 - facing);
                }
                else
                {
                    // Light from inside the bell.
                    float3 p = Place(c, float3(0.0, jelly.w * 0.32, 0.0));
                    p.y += Jolt(beat.x, beat.y);
                    float light = (0.09 + 0.2 * level + 0.5 * hit) * gain;
                    o.pos = TnDot(p, v.uv0.xy, jelly.w * 0.95 * (1.0 - 0.25 * shut), cover);
                    o.color = float4(lerp(hue, white, 0.25) * (light * cover), 0.0);
                    o.shape = float4(v.uv0.xy, 2.0, 0.0);
                }

                return o;
            }

            // The bell: a thin skin lit at its edges, with a bright margin, eight canals and the four
            // horseshoe organs that make a jellyfish read as one.
            float4 Bell(TnVaryings i)
            {
                float ring = i.shape.x;
                float theta = i.shape.y * 6.2831853;
                float rim = i.shape.w;
                float margin = smoothstep(0.88, 0.97, ring);
                float scallop = 0.7 + 0.3 * abs(cos(theta * 12.0));
                float canal = pow(abs(cos(theta * 4.0)), 90.0) * smoothstep(0.45, 0.8, ring);
                float2 q = float2(cos(theta), sin(theta)) * ring;
                float organs = 0.0;
                float2 centres[4] = { float2(0.25, 0.25), float2(-0.25, 0.25), float2(-0.25, -0.25), float2(0.25, -0.25) };
                for (int k = 0; k < 4; k++)
                {
                    float2 away = q - centres[k];
                    float band = (length(away) - 0.15) / 0.035;
                    float open = smoothstep(-0.15, 0.02, dot(away, centres[k]) * 4.0 + 0.04);
                    organs += exp(-band * band) * open;
                }
                float light = 0.06 + rim * rim * 0.8 + margin * 0.75 * scallop + canal * 0.28 + organs * 0.6;
                float3 colour = i.color.rgb * light + float3(1.0, 1.0, 1.0) * (margin * 0.1 + organs * 0.12);
                float alpha = saturate(light * 0.5);
                return float4(XrToneMap(colour), alpha);
            }

            float4 frag(TnVaryings i) : SV_Target
            {
                float kind = i.shape.z;
                if (kind < 0.1 || (kind > 0.9 && kind < 1.1)) return TnFrag(i);

                if (kind < 0.5)
                {
                    // A thread: a hot core, whitened a little, in a faint bloom of its own hue.
                    float x = saturate(abs(i.shape.x));
                    float x2 = x * x;
                    float core = exp(-x2 * 9.0);
                    float bloom = (1.0 - x2) * (1.0 - x2);
                    float peak = max(i.color.r, max(i.color.g, i.color.b));
                    float3 hot = lerp(i.color.rgb, float3(peak, peak, peak), i.shape.y);
                    float3 light = hot * (core * (1.0 + i.shape.w)) + i.color.rgb * (bloom * 0.22);
                    return float4(XrToneMap(light), saturate(i.color.a) * core);
                }

                if (kind < 2.5)
                {
                    // Soft light with no edge: a bright shoulder that is gone before the corner of its quad.
                    float r2 = dot(i.shape.xy, i.shape.xy);
                    float glow = exp(-r2 * 3.2) * saturate(1.0 - r2);
                    return float4(XrToneMap(i.color.rgb * glow), saturate(i.color.a) * glow);
                }

                if (kind < 3.5) return Bell(i);

                if (kind < 4.5)
                {
                    float x2 = i.shape.x * i.shape.x;
                    float glow = exp(-x2 * 3.0) * saturate(1.0 - x2);
                    return float4(XrToneMap(i.color.rgb * glow), 0.0);
                }

                float reach = length(i.shape.xy);
                float disc = smoothstep(1.0, 0.8, reach) * (0.55 + 0.45 * smoothstep(0.35, 0.85, reach));
                return float4(XrToneMap(i.color.rgb * disc), 0.0);
            }
            ENDCG
        }
    }
}
