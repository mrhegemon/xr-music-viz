// Silk Waves. One mesh holds three layers: the silk strands, a thin weave stretched between them and the
// motes that lift off it. The vertex shader bends all three with the same surface, so they move as one cloth.
// vertex = (along the strand 0..1, across the strands 0..1, layer: 0 strand, 1 weave, 2 mote).
// Strands: uv0 = (edge -1 or 1), uv1 = (glint cells per strand, glint speed, glint offset, thread weight).
// Motes: uv0 = (corner x, corner y, speed seed, life seed).
// Additive light; alpha keeps the coverage, so it stays readable over passthrough.
Shader "XrMusicViz/SilkWaves"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend SrcAlpha One, One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "XrCommon.cginc"

            #define SILK_STRANDS 36
            #define SILK_SHAPE 36
            #define SILK_PULSES 4

            float4 _SilkShape[SILK_SHAPE];    // x: waveform, y: spectrum (32 control points, padded at the ends)
            float4 _SilkStrand[SILK_STRANDS]; // rgb: linear colour, a: level of the strand's own band
            float4 _SilkPulse[SILK_PULSES];   // x: how far the bass pulse has travelled, y: its strength
            float4 _SilkPhase;                // fold A, fold B, roll, gather
            float4 _SilkClock;                // ripple phase, glint clock, mote drift, mote life
            float4 _SilkDrive;                // fold depth, roll depth, ripple depth, brightness
            float4 _SilkTone;                 // glints, motes, bass hit, waveform depth
            float4 _SilkSize;                 // length, spread, strand radius, lean (radians)

            struct appdata
            {
                float4 vertex : POSITION;
                float4 a : TEXCOORD0;
                float4 b : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0; // rgb: light, a: opacity
                float4 data : TEXCOORD1;  // x: layer, y and z: strand (edge, along) or mote corner
                float3 glint : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Cubic B-spline read of the 32 control points, so the cloth never shows a kink.
            float2 SilkShape(float along)
            {
                float t = saturate(along) * 31.0;
                float cell = floor(t);
                float f = t - cell;
                float f2 = f * f;
                float f3 = f2 * f;
                int k = (int)cell;
                float2 sum = _SilkShape[k].xy * (1.0 - 3.0 * f + 3.0 * f2 - f3);
                sum += _SilkShape[k + 1].xy * (4.0 - 6.0 * f2 + 3.0 * f3);
                sum += _SilkShape[k + 2].xy * (1.0 + 3.0 * f + 3.0 * f2 - 3.0 * f3);
                sum += _SilkShape[k + 3].xy * f3;
                return sum / 6.0;
            }

            float SilkPulseAt(float along, float lane)
            {
                float sum = 0.0;
                for (int n = 0; n < SILK_PULSES; n++)
                {
                    // Sharp front, long tail, and a slight slant so it sweeps through the weave. The front is not
                    // sharper than this because it also lifts the strands, and a steeper one reads as a jolt.
                    float d = along - _SilkPulse[n].x + lane * 0.08;
                    float q = d / (d > 0.0 ? 0.05 : 0.13);
                    sum += _SilkPulse[n].y * exp(-q * q);
                }
                return sum;
            }

            // A point of the cloth in object space. The front strands hang higher than the back ones.
            float3 SilkPoint(float along, float lane)
            {
                float body = sin(saturate(along) * UNITY_PI);
                // The cloth rolls along its length and gathers in places: that is where the sheen comes from.
                float lean = _SilkSize.w + _SilkDrive.y * (0.65 * sin(along * 5.34 - _SilkPhase.z)
                                                         + 0.35 * sin(along * 10.05 + _SilkPhase.z + 1.7));
                float spread = _SilkSize.y * (0.5 + 0.5 * body) * (0.78 + 0.22 * sin(along * 7.23 - _SilkPhase.w));
                float leanSin, leanCos;
                sincos(lean, leanSin, leanCos);
                float c = lane - 0.5;
                float3 p = float3((along - 0.5) * _SilkSize.x, -c * spread * leanSin, c * spread * leanCos);

                // Big folds that roll (up and back a quarter turn apart), each strand a little out of step.
                float reach = _SilkDrive.x * (0.55 + 0.45 * body);
                float foldSin, foldCos;
                sincos(along * 7.85 - _SilkPhase.x + lane * 2.7, foldSin, foldCos);
                p.y += reach * (0.7 * foldSin + 0.3 * sin(along * 4.4 + _SilkPhase.y - lane * 3.4));
                p.z += reach * 0.7 * foldCos;

                // The waveform sweeps slantwise across the strands; the spectrum raises a ridge.
                p.y += SilkShape(along * 0.84 + lane * 0.16).x * _SilkTone.w * (0.3 + 0.7 * body);
                p.y += (SilkShape(along).y - 0.3) * (0.05 + 0.11 * lane) * body;

                // Treble: a fine ripple, stronger in drifting patches so it glitters rather than corrugates.
                float rippleSin, rippleCos;
                sincos(along * 138.0 - _SilkClock.x + lane * 19.0, rippleSin, rippleCos);
                float depthHere = _SilkDrive.z * (0.55 + 0.45 * sin(along * 19.0 - lane * 11.0 + _SilkPhase.x));
                p.y += depthHere * rippleSin;
                p.z += depthHere * 0.6 * rippleCos;

                p.y += 0.06 * SilkPulseAt(along, lane);
                return p;
            }

            float4 SilkStrandAt(float lane)
            {
                float t = saturate(lane) * (SILK_STRANDS - 1);
                int k = (int)t;
                int next = min(k + 1, SILK_STRANDS - 1);
                return lerp(_SilkStrand[k], _SilkStrand[next], t - k);
            }

            // Silk's highlight (Kajiya-Kay): a thread shines where it runs square to the half vector,
            // so bands of light slide along the strands as the folds move. All in object space.
            float SilkSatin(float3 thread, float3 viewDir)
            {
                float3 halfway = normalize(float3(-0.8, 0.6, -0.4)) + viewDir;
                // One guarded normalisation for both, so a zero vector gives 0 here and never a NaN.
                float lengthwise = dot(thread, halfway) * rsqrt(max(dot(thread, thread) * dot(halfway, halfway), 1e-20));
                return pow(saturate(1.0 - lengthwise * lengthwise), 16.0);
            }

            // Both ends dissolve instead of stopping.
            float SilkEnds(float along)
            {
                return smoothstep(0.0, 0.17, along) * (1.0 - smoothstep(0.83, 1.0, along));
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float along = v.vertex.x;
                float lane = v.vertex.y;
                float layer = v.vertex.z;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                float pixelAtOneMetre = 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float4 strand = SilkStrandAt(lane);

                if (layer > 1.5)
                {
                    float speedSeed = v.a.z;
                    float lifeSeed = v.a.w;
                    float life = frac(lifeSeed + _SilkClock.w * (0.2 + 0.3 * speedSeed));
                    float drifted = frac(along + _SilkClock.z * (0.02 + 0.04 * speedSeed));
                    float3 q = SilkPoint(drifted, lane);
                    q.x += 0.03 * sin(lifeSeed * 40.0 + life * 3.0);
                    q.y += life * (0.05 + 0.15 * speedSeed);
                    q.z += 0.03 * sin(speedSeed * 31.0 + life * 2.0);
                    float3 viewPos = UnityObjectToViewPos(q);
                    float moteRadius = (0.006 + 0.01 * lifeSeed) * scale;
                    float moteWide = max(moteRadius, length(viewPos) * pixelAtOneMetre);
                    viewPos.xy += v.a.xy * moteWide;
                    o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                    float3 moteLight = lerp(strand.rgb, float3(1, 1, 1), 0.3)
                                     * (_SilkTone.y + 1.3 * SilkPulseAt(drifted, lane));
                    // saturate(_SilkSize.x) hides the motes until the first Tick has filled the uniforms.
                    float moteAlpha = sin(life * UNITY_PI) * SilkEnds(drifted) * (moteRadius / moteWide)
                                    * saturate(_SilkSize.x);
                    o.color = float4(moteLight, moteAlpha);
                    o.data = float4(2.0, v.a.x, v.a.y, 0.0);
                    return o;
                }

                float3 p = SilkPoint(along, lane);
                float3 world = mul(unity_ObjectToWorld, float4(p, 1.0)).xyz;
                float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).xyz;
                float pulse = SilkPulseAt(along, lane);
                float depth = 1.0 - 0.15 * lane; // the far side sits back a little

                if (layer > 0.5)
                {
                    float3 du = SilkPoint(along + 0.008, lane) - p;
                    float3 dv = SilkPoint(along, lane + 0.025) - p;
                    float3 n = cross(du, dv);
                    n *= rsqrt(max(dot(n, n), 1e-14));
                    float3 viewDir = normalize(eye - p);
                    // Silk shines where it turns away from the eye and where it catches the lamp.
                    float graze = 1.0 - abs(dot(n, viewDir));
                    float satin = SilkSatin(du, viewDir);
                    float weave = (0.05 + 0.14 * graze * graze + 0.2 * satin) * _SilkDrive.w + 0.2 * pulse;
                    float hem = smoothstep(0.0, 0.1, lane) * (1.0 - smoothstep(0.9, 1.0, lane));
                    // Where the sheen is strong the sheet shifts towards the next hue of the palette instead of whitening.
                    float3 tint = lerp(strand.rgb, SilkStrandAt(saturate(lane + 0.18 * satin)).rgb, saturate(2.0 * satin));
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                    // The lane gain lifts the violet and teal half, which would otherwise carry less light than the coral half.
                    o.color = float4(tint * (1.0 + 0.4 * lane) * (1.0 + 0.4 * strand.a) + 0.08 * satin,
                                     weave * SilkEnds(along) * hem);
                    o.data = float4(1.0, 0.0, along, 0.0);
                    return o;
                }

                // A strand: turn the ribbon to face the viewer, never thinner than about two pixels.
                float3 next = SilkPoint(along + 0.004, lane);
                float3 ahead = mul(unity_ObjectToWorld, float4(next, 1.0)).xyz;
                float3 toEye = _WorldSpaceCameraPos - world;
                float satin = SilkSatin(next - p, normalize(eye - p));
                float weight = v.b.w; // some threads are heavier than others
                float3 side = cross(ahead - world, toEye);
                side *= rsqrt(max(dot(side, side), 1e-16));
                float radius = _SilkSize.z * scale * weight
                             * (0.7 + 0.5 * strand.a + 0.8 * pulse + 0.25 * _SilkTone.z);
                float wide = max(radius, length(toEye) * pixelAtOneMetre);
                // Where strands gather, each one gives less, so a crease glows in colour instead of clipping to white.
                float besideLane = lane + (lane < 0.5 ? 1.0 : -1.0) / (SILK_STRANDS - 1);
                float3 beside = mul(unity_ObjectToWorld, float4(SilkPoint(along, besideLane), 1.0)).xyz;
                float crowd = max(0.07, saturate(abs(dot(beside - world, side)) / wide * 0.25));
                world += side * (v.a.x * wide);
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                // The upper bands of the spectrum are always the quieter ones: a little extra gain towards the back strands keeps the
                // violet and teal half from sitting in the backdrop.
                float glow = _SilkDrive.w * (0.35 + 0.8 * strand.a) * (1.0 + 0.3 * _SilkTone.z) * depth * weight * (1.0 + 0.3 * lane);
                float3 light = strand.rgb * (glow * (0.8 + 0.9 * satin) + 1.7 * pulse) + 0.12 * satin * glow + 0.16 * pulse;
                o.color = float4(light, SilkEnds(along) * (radius / wide) * crowd);
                o.data = float4(0.0, v.a.x, along, 0.0);
                o.glint = v.b.xyz;
                return o;
            }

            // Adds rgb * opacity of light, but claims more coverage than that, so the cloth keeps its colour over
            // passthrough. On a black backdrop the picture is the same whatever the coverage.
            half4 SilkLight(float3 rgb, float opacity, float cover)
            {
                float shine = saturate(opacity);
                float coverage = saturate(shine * cover);
                return half4(XrToneMap(rgb) * (shine / max(coverage, 1e-4)), coverage);
            }

            half4 frag (v2f i) : SV_Target
            {
                if (i.data.x > 1.5)
                {
                    float soft = saturate(1.0 - dot(i.data.yz, i.data.yz));
                    return SilkLight(i.color.rgb, i.color.a * soft * soft, 1.5);
                }

                if (i.data.x > 0.5)
                {
                    // The sheet claims little coverage: any more and its sheen turns into dark patches over a bright room.
                    return SilkLight(i.color.rgb, i.color.a, 1.0);
                }

                float x2 = saturate(i.data.y * i.data.y);
                float core = exp(-x2 * 5.0);
                // Treble glints: short beads of light that run along the strand.
                float run = i.data.z * i.glint.x - _SilkClock.y * i.glint.y + i.glint.z;
                float cell = floor(run);
                float d = run - cell - 0.5;
                // 0.616 is 77/125: the pattern repeats every 125 cells, which is what lets the glint clock wrap.
                float chosen = step(0.55, frac(cell * 0.616 + i.glint.z * 7.31));
                float glint = exp(-d * d * 220.0) * chosen * _SilkTone.x * core;
                float3 rgb = i.color.rgb * (0.75 + 0.6 * core) + (0.5 * i.color.rgb + 0.5) * glint;
                float opacity = saturate(core * 0.7 + (1.0 - x2) * 0.22 + glint * 0.5) * i.color.a;
                return SilkLight(rgb, opacity, 2.3);
            }
            ENDCG
        }
    }
}
