Shader "XrMusicViz/FilamentMeadow"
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
            #pragma fragment TnFrag
            #pragma multi_compile_instancing
            #pragma target 3.0
            #include "XrTonandi.cginc"

            // Parts (uv0.w): 0 blade, 1 tip bud, 2 pod cage, 3 pod glow, 4 pod stalk, 5 pollen, 6 kick ring,
            // 7 the glow under a hand (uv0.z = hand).
            // Blade and bud: vertex = root, uv0.z = seed, uv1 = (zone, height, lean x, lean z).
            // Pod cage: vertex = offset from the pod, normal = tangent, uv0.z = pod. Stalk: vertex = root.
            float4 _Clock;    // time, wind phase, flutter phase, twinkle counter
            float4 _Audio;    // bass, mid, treble, treble hit
            float4 _Shape;    // floor, radius, tallest blade, wave speed
            float4 _Zone[4];  // levels of the 16 rings, centre outward
            float4 _Wave[4];  // age, strength of the last kicks
            float4 _Hand[2];  // x, z, push
            float4 _Pod[12];  // position, swell

            float ZoneLevel(float zone)
            {
                int z = (int)(zone + 0.5);
                int group = z / 4;
                return _Zone[group][z - group * 4];
            }

            // The kick wave passing radius r now (crest), and the light it leaves behind (after).
            void Waves(float r, out float crest, out float after)
            {
                crest = 0.0;
                after = 0.0;
                for (int k = 0; k < 4; k++)
                {
                    float age = _Wave[k].x;
                    float strength = _Wave[k].y * exp(-age * 0.5);
                    float d = r - age * _Shape.w;
                    float q = d / 0.14;
                    crest = max(crest, exp(-q * q) * strength);
                    after = max(after, d < 0.0 ? exp(d / 0.35) * strength : 0.0);
                }
            }

            float2 Push(float2 root, out float touched)
            {
                float2 push = float2(0.0, 0.0);
                touched = 0.0;
                for (int h = 0; h < 2; h++)
                {
                    if (_Hand[h].z <= 0.0) continue;
                    float2 away = root - _Hand[h].xy;
                    float d = length(away);
                    float fall = saturate(1.0 - d / 0.5);
                    push += away / max(d, 1e-4) * (fall * fall * _Hand[h].z);
                    touched = max(touched, fall * fall);
                }
                return push;
            }

            // Must match FilamentMeadowSim.BladePoint.
            float3 Blade(float3 root, float seed, float4 genes, float t, out float3 tangent, out float level,
                out float crest, out float after, out float touched)
            {
                level = ZoneLevel(genes.x);
                float r = length(root.xz);
                Waves(r, crest, after);
                float2 push = Push(root.xz, touched);
                // Blades under a hand are pressed down as well as parted.
                float h = min(_Shape.z, genes.y * (0.38 + 0.95 * level) * (1.0 + 0.28 * crest)) * (1.0 - 0.6 * touched);
                float gust = sin(_Clock.y * 1.3 - 1.7 * root.x - 0.6 * root.z)
                    + 0.5 * sin(_Clock.y * 2.3 + 2.9 * root.z - 0.4 * root.x + 6.0 * seed);
                float sway = (0.025 + 0.07 * _Audio.x) * gust;
                float flutter = (0.006 + 0.045 * _Audio.y) * sin(_Clock.z + seed * 40.0);
                float2 bend = genes.zw * h + float2(0.8 * sway + 0.3 * flutter, 0.45 * sway + flutter);
                if (r > 1e-3) bend += root.xz / r * (crest * 0.17);
                bend += push;
                float b = length(bend);
                float most = 0.85 * h;
                if (b > most)
                {
                    bend *= most / b;
                    b = most;
                }
                float rise = sqrt(max(h * h - b * b, 0.16 * h * h));
                tangent = float3(2.0 * bend.x * t, rise * (1.15 - 0.3 * t), 2.0 * bend.y * t);
                return float3(root.x + bend.x * t * t, _Shape.x + rise * t * (1.15 - 0.15 * t), root.z + bend.y * t * t);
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

                if (part <= 1)
                {
                    float3 tangent;
                    float level, crest, after, touched;
                    float t = part == 0 ? v.uv0.x : 1.0;
                    float3 p = Blade(v.vertex.xyz, v.uv0.z, v.uv1, t, tangent, level, crest, after, touched);
                    float3 hue = TnRamp(0.04 + 0.92 * length(v.vertex.xz) / _Shape.y);
                    float hot = max(crest, after * 0.45);
                    if (part == 0)
                    {
                        float light = lerp(0.04, 0.34 + 0.46 * level, t * t) + hot * (0.12 + 0.8 * t) + touched * 0.55;
                        float3 colour = lerp(hue, white, saturate(hot * 0.5 * t + touched * 0.6 * t));
                        o.pos = TnStrand(p, tangent, v.uv0.y, lerp(0.0048, 0.0016, t) * (1.0 + 0.4 * crest), cover);
                        o.color = float4(colour * (light * cover), saturate(light * 0.85) * cover);
                        o.shape = float4(v.uv0.y, 0.0, 0.0, 0.3);
                    }
                    else
                    {
                        // A few buds flash on each treble hit; a different few every time.
                        float twinkle = TnHash(v.uv0.z * 91.7 + _Clock.w * 17.31) > 0.85 ? _Audio.w : 0.0;
                        float radius = 0.007 + 0.006 * level + 0.007 * crest + 0.012 * twinkle;
                        float light = 0.4 + 0.5 * level + 0.75 * hot + 1.2 * twinkle + touched * 0.5;
                        float3 colour = lerp(hue, white, saturate(0.05 + 0.3 * hot + 0.55 * twinkle + 0.5 * touched));
                        o.pos = TnDot(p, v.uv0.xy, radius * 1.6, cover);
                        o.color = float4(colour * (light * 0.65 * cover), saturate(light) * 0.45 * cover);
                        o.shape = float4(v.uv0.xy, 1.0, 0.8);
                    }
                }
                else if (part <= 4)
                {
                    int pod = (int)(v.uv0.z + 0.5);
                    float4 place = _Pod[pod];
                    float3 hue = TnRamp(0.08 + 0.84 * frac(pod * 0.618));
                    float swollen = place.w - 1.0;
                    if (part == 2)
                    {
                        float3 p = place.xyz + v.vertex.xyz * place.w;
                        float light = 0.5 + 0.9 * swollen;
                        o.pos = TnStrand(p, v.normal, v.uv0.y, 0.0026, cover);
                        o.color = float4(lerp(hue, white, 0.15) * (light * cover), saturate(light) * 0.8 * cover);
                        o.shape = float4(v.uv0.y, 0.0, 0.0, 0.4);
                    }
                    else if (part == 3)
                    {
                        float light = 0.3 + 0.8 * swollen;
                        o.pos = TnDot(place.xyz, v.uv0.xy, v.uv1.x * 2.3 * place.w, cover);
                        o.color = float4(hue * (light * cover), 0.12 * cover);
                        o.shape = float4(v.uv0.xy, 1.0, 0.7);
                    }
                    else
                    {
                        float t = v.uv0.x;
                        float u = 1.0 - t;
                        float3 a = float3(v.vertex.x * 0.92, _Shape.x, v.vertex.z * 0.92);
                        float3 b = float3(v.vertex.x, _Shape.x + (place.y - _Shape.x) * 0.8, v.vertex.z);
                        float3 c = place.xyz - float3(0.0, 0.04, 0.0);
                        float3 p = a * (u * u) + b * (2.0 * u * t) + c * (t * t);
                        float3 tangent = (b - a) * u + (c - b) * t;
                        float light = lerp(0.1, 0.5, t) + 0.4 * swollen;
                        o.pos = TnStrand(p, tangent, v.uv0.y, lerp(0.0065, 0.0028, t), cover);
                        o.color = float4(hue * (light * cover), saturate(light) * 0.8 * cover);
                        o.shape = float4(v.uv0.y, 0.0, 0.0, 0.2);
                    }
                }
                else if (part == 7)
                {
                    float4 hand = _Hand[(int)(v.uv0.z + 0.5)];
                    float3 p = float3(hand.x, _Shape.x + 0.22, hand.y);
                    o.pos = TnDot(p, v.uv0.xy, 0.34, cover);
                    o.color = float4(lerp(TnRamp(0.04 + 0.92 * length(hand.xy) / _Shape.y), white, 0.3) * (hand.z * 0.55 * cover), 0.04 * cover);
                    o.shape = float4(v.uv0.xy, 1.0, 0.35);
                    if (hand.z <= 0.0) o.pos = float4(0.0, 0.0, 0.0, 1.0);
                }
                else if (part == 5)
                {
                    // Pollen: hangs just above the grass and is tossed up as a kick wave passes under it.
                    float seed = v.uv0.z;
                    float r = length(v.vertex.xz);
                    float lift = 0.0;
                    float glow = 0.0;
                    for (int k = 0; k < 4; k++)
                    {
                        float since = _Wave[k].x - r / _Shape.w;
                        if (since <= 0.0) continue;
                        lift = max(lift, _Wave[k].y * (1.0 - exp(-since * 3.5)) * exp(-since * 0.8));
                        glow = max(glow, _Wave[k].y * exp(-since * 1.8));
                    }
                    float3 p = float3(
                        v.vertex.x + 0.07 * sin(_Clock.x * 0.3 + seed * 6.28),
                        _Shape.x + (0.3 + 0.3 * v.uv1.x) * v.uv1.z + 0.05 * sin(_Clock.x * 0.4 + v.uv1.x * 20.0)
                            + lift * (0.25 + 0.35 * v.uv1.y),
                        v.vertex.z + 0.07 * cos(_Clock.x * 0.2 + v.uv1.y * 6.28));
                    float light = 0.08 + 0.6 * _Audio.z * step(0.55, v.uv1.y) + 1.5 * glow;
                    float3 hue = TnRamp(0.04 + 0.92 * r / _Shape.y);
                    o.pos = TnDot(p, v.uv0.xy, 0.007 + 0.008 * glow, cover);
                    o.color = float4(lerp(hue, white, 0.35) * (light * cover), 0.15 * cover);
                    o.shape = float4(v.uv0.xy, 1.0, 0.9);
                }
                else
                {
                    // The wave itself, drawn on the ground so a kick reads even where the grass is thin.
                    int k = (int)(v.uv0.z + 0.5);
                    float radius = _Wave[k].x * _Shape.w;
                    float fade = _Wave[k].y * saturate(1.0 - radius / (_Shape.y + 0.2));
                    float3 p = float3(v.vertex.x * radius, _Shape.x + 0.012, v.vertex.z * radius);
                    float3 tangent = float3(-v.vertex.z, 0.0, v.vertex.x);
                    o.pos = TnStrand(p, tangent, v.uv0.y, 0.016, cover);
                    float3 hue = TnRamp(0.04 + 0.92 * radius / _Shape.y);
                    o.color = float4(hue * (fade * 0.9 * cover), fade * 0.3 * cover);
                    o.shape = float4(v.uv0.y, 0.0, 0.0, 0.5);
                    if (fade <= 0.0) o.pos = float4(0.0, 0.0, 0.0, 1.0);
                }

                return o;
            }
            ENDCG
        }
    }
}
