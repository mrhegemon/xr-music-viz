// Beat Fireworks: every spark, shell, fountain jet and glint of the show, in one static mesh.
// BeatFireworksVisual writes a few vectors per burst; the vertex shader flies each spark along the
// closed-form path of a body under drag and gravity and stretches its streak back along that path.
//
// POSITION    launch direction (sparks), scatter (crackle, embers) or home point (fountains, glints)
// TEXCOORD0   x kind, y slot, z rank 0 to 1 (-1: the glowing head of a climbing shell), w random
// TEXCOORD1   streaks: x tail 0 (head) to 1, y side -1 or 1, z 1 on the round nose, w random
//             quads:   x and y corner -1 or 1, w random
// Kinds: 0 spark, 1 crackle glint, 2 bloom of a shell, 3 rocket streak, 4 rocket head and embers, 5 fountain
// spark, 6 sky glint, 7 lamp at a fountain's nozzle.
Shader "XrMusicViz/Fireworks"
{
    SubShader
    {
        Tags { "Queue"="Transparent+8" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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

            // Sizes shared with BeatFireworksVisual.cs.
            #define FW_BURSTS 16
            #define FW_ROCKETS 4
            #define FW_FOUNTAINS 12
            #define FW_JET_STEP 0.07

            float4 _FwOrigin[FW_BURSTS];       // xyz centre, w age in seconds (negative: free)
            float4 _FwMotion[FW_BURSTS];       // x speed, y drag, z gravity, w life
            float4 _FwShape[FW_BURSTS];        // x shape, y share of sparks, z streak seconds, w brightness
            float4 _FwSpin[FW_BURSTS];         // orientation quaternion
            float4 _FwColorA[FW_BURSTS];       // rgb, a spark half width in metres
            float4 _FwColorB[FW_BURSTS];       // rgb
            float4 _FwRocketFrom[FW_ROCKETS];  // xyz launch point, w age
            float4 _FwRocketTo[FW_ROCKETS];    // xyz apex, w seconds to rise
            float4 _FwRocketColor[FW_ROCKETS]; // rgb, a age at which it burst (1000 while climbing)
            float4 _FwRocketPath[FW_ROCKETS];  // x sideways bend, y brightness, z streak seconds
            float4 _FwFountain[FW_FOUNTAINS];  // rgb, a level now (the sparks read the history)
            float4 _FwJetPast[FW_FOUNTAINS * 3]; // twelve recent levels of each fountain, newest first
            float4 _FwDown;                    // xyz: the room's down, in local space
            float4 _FwAudio;                   // x treble level, y treble hit, z clock, w age of jet sample 1
            float4 _FwAudio2;                  // x bass level, y bass hit, z mid hit, w energy
            float4 _FwGlintA;
            float4 _FwGlintB;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 element : TEXCOORD0;
                float4 corner : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 profile : TEXCOORD0;  // xy across the element, z style
                half4 color : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 Turn(float4 q, float3 v)
            {
                return v + 2 * cross(q.xyz, cross(q.xyz, v) + q.w * v);
            }

            // A spark thrown from the centre, slowed by drag and pulled down. Depth is squashed so that
            // a round shell still fits a show about a metre deep.
            float3 SparkOffset(float3 throwVel, float t, float drag, float gravity)
            {
                float reach = (1 - exp(-drag * t)) / drag;
                float3 offset = throwVel * reach;
                offset.z *= 0.75;
                return offset + _FwDown.xyz * (gravity * (t - reach) / drag);
            }

            float3 SparkVelocity(float3 throwVel, float t, float drag, float gravity)
            {
                float left = exp(-drag * t);
                float3 velocity = throwVel * left;
                velocity.z *= 0.75;
                return velocity + _FwDown.xyz * (gravity * (1 - left) / drag);
            }

            // The same path as BeatFireworksVisual.RocketAt.
            float3 RocketAt(int r, float t)
            {
                float4 a = _FwRocketFrom[r];
                float4 b = _FwRocketTo[r];
                float u = saturate(t / b.w);
                float e = 1 - (1 - u) * (1 - u);
                float3 at = lerp(a.xyz, b.xyz, e);
                at.x += _FwRocketPath[r].x * e * (1 - e);
                float over = max(t - b.w, 0);
                return at + _FwDown.xyz * (0.15 * over * over);
            }

            // Sample k (a whole number, 0 to 11) of a fountain's history, four to a vector.
            float JetSample(int jet, float k)
            {
                float block = floor((k + 0.5) / 4);
                float4 four = _FwJetPast[jet * 3 + (int)block];
                return dot(four, saturate(1 - abs(float4(0, 1, 2, 3) - (k - block * 4))));
            }

            // The level a fountain had "ago" seconds back, which is when a spark of that age left the nozzle.
            float JetLevel(int jet, float ago)
            {
                float newest = max(_FwAudio.w, 1e-4);
                float x = ago < newest ? ago / newest : 1 + (ago - newest) / FW_JET_STEP;
                x = min(x, 10.999);
                float k = floor(x);
                return lerp(JetSample(jet, k), JetSample(jet, k + 1), x - k);
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                int kind = (int)(v.element.x + 0.5);
                int slot = (int)(v.element.y + 0.5);
                float rank = v.element.z;
                float randomA = v.element.w;
                float randomB = v.corner.w;

                // Filled in by the element's own branch. "alpha" decides whether the element shows at all, so it
                // must be the same for all of its vertices; fades along a streak go in "fade".
                float3 centre = v.vertex.xyz;
                float3 ahead = float3(0, 1, 0);    // streaks: velocity at this cross-section
                float3 leading = float3(0, 1, 0);  // streaks: velocity at the head
                float size = 0;                    // half width of a streak, half size of a quad (metres)
                float3 rgb = float3(0, 0, 0);
                float alpha = 0;
                float fade = 1;
                float style = 0;                   // 0 soft dot or streak, 1 star, 2 wide glow
                float billboard = 0;               // 1: a camera-facing quad

                if (kind == 0)
                {
                    // Burst spark.
                    float4 origin = _FwOrigin[slot];
                    float4 motion = _FwMotion[slot];
                    float4 burst = _FwShape[slot];
                    float age = origin.w;
                    float life = motion.w * (0.72 + 0.38 * frac(randomB * 5.31));
                    if (age >= 0 && age < life && rank < burst.y)
                    {
                        float3 direction = v.vertex.xyz;
                        float speed = motion.x;
                        float other = 0; // 1: wears the second colour
                        // A ring has to read as a hoop from the first frame: it starts open, with short streaks.
                        float headStart = 0.018;
                        float streak = burst.z;
                        float hoop = 0;
                        if (burst.x < 0.5)
                        {
                            // Peony, with a few slow sparks inside.
                            other = step(randomA, 0.14);
                            speed *= lerp(0.86 + 0.18 * randomB, 0.5 + 0.2 * randomB, other);
                        }
                        else if (burst.x < 1.5)
                        {
                            // Chrysanthemum with a heart of the second colour.
                            other = step(randomA, 0.22);
                            speed *= lerp(0.94 + 0.1 * randomB, 0.4 + 0.08 * randomB, other);
                        }
                        else if (burst.x < 2.5)
                        {
                            // Willow.
                            speed *= 0.45 + 0.6 * randomB;
                        }
                        else if (burst.x < 3.5)
                        {
                            // Ringed shell: some sparks are flattened into a fast outer ring.
                            other = step(randomA, 0.3);
                            if (other > 0.5)
                            {
                                direction = normalize(float3(direction.x, direction.y * 0.04, direction.z));
                                headStart = 0.05;
                                streak *= 0.4;
                            }
                            speed *= lerp(0.66 + 0.1 * randomB, 1.35, other);
                        }
                        else if (burst.x < 4.5)
                        {
                            // Ring.
                            speed *= 0.95 + 0.08 * randomB;
                            headStart = 0.07;
                            hoop = 1;
                        }
                        else
                        {
                            // Two rings.
                            other = step(randomA, 0.45);
                            speed *= lerp(0.97 + 0.06 * randomB, 0.6, other);
                            headStart = 0.07;
                            hoop = 1;
                        }

                        float3 throwVel = Turn(_FwSpin[slot], direction) * speed;
                        float u = age / life;
                        float tail = v.corner.x;
                        // Streaks draw in as the sparks burn out, ending as drifting glitter.
                        float t = max(age - streak * (1 - 0.6 * smoothstep(0.4, 0.95, u)) * tail, 0);
                        // The head start also keeps a newborn shell from piling up in one white dot.
                        centre = origin.xyz + throwVel * headStart + SparkOffset(throwVel, t, motion.y, motion.z);
                        ahead = SparkVelocity(throwVel, t, motion.y, motion.z);
                        leading = SparkVelocity(throwVel, age, motion.y, motion.z);

                        // Late in life each spark twinkles on its own clock; a treble hit flares a third of them.
                        float flicker = 0.5 + 0.5 * sin(age * (11 + 6 * randomB) + 40 * randomB);
                        float flare = step(0.7, frac(randomB * 9.7)) * _FwAudio.y;
                        float late = smoothstep(0.55, 0.95, u);
                        float burn = saturate(age / 0.04) * (1 - smoothstep(0.74, 1.0, u)) * burst.w;
                        alpha = burn * (1 - flicker * smoothstep(0.5, 0.9, u) * 0.65 + flare * 0.7);

                        // White hot at birth, then its own colour, turning toward the other one and ending as pale
                        // glitter, which stays bright on a dark purple sky where the second colour would sink.
                        float heat = exp(-age * 9);
                        float3 own = lerp(_FwColorA[slot].rgb, _FwColorB[slot].rgb, other);
                        float3 turned = lerp(_FwColorB[slot].rgb, _FwColorA[slot].rgb, other);
                        float3 glitter = lerp(own, float3(1, 1, 1), 0.5);
                        float3 body = lerp(own, turned, smoothstep(0.4, 0.8, u) * 0.5);
                        body = lerp(body, glitter, late * 0.8);
                        body = lerp(body, float3(1, 1, 1), heat * 0.5);
                        rgb = body * (1.35 + heat * 0.8 + (1 - tail) * 0.45 + flare * 0.8 + late * flicker * 0.5);

                        // Thicker than before, so a large shell still has mass; glitter is a dot rather than a streak.
                        size = _FwColorA[slot].a * (1 - 0.65 * tail) * (1 + 0.45 * late) * (1 + 0.35 * hoop);
                        fade = (1 - tail) * (1 - 0.5 * tail);
                        // Sparks go out before they reach the row of fountains, so nothing falls through the floor.
                        fade *= smoothstep(-1.0, -0.72, centre.y);
                    }
                }
                else if (kind == 1)
                {
                    // Crackle glint: a small cloud, each one popping once at its own moment.
                    float4 origin = _FwOrigin[slot];
                    float4 burst = _FwShape[slot];
                    float age = origin.w;
                    if (age >= 0 && age < _FwMotion[slot].w && rank < burst.y)
                    {
                        float spread = _FwMotion[slot].x * (0.3 + 0.7 * randomB) * (1 - exp(-5 * age));
                        centre = origin.xyz + Turn(_FwSpin[slot], v.vertex.xyz) * spread + _FwDown.xyz * (0.12 * age * age);
                        float t = age - randomA * 0.7;
                        float pop = saturate(t / 0.012) * saturate(1 - (t - 0.012) / 0.16);
                        float ember = t > 0 ? 0.3 * saturate(1 - t / 0.5) : 0.14 * saturate(age / 0.06);
                        alpha = saturate(pop + ember) * burst.w;
                        size = lerp(0.011, 0.05, pop) * (0.7 + 0.6 * rank);
                        rgb = lerp(_FwColorB[slot].rgb, float3(1, 1, 1), 0.1 + 0.5 * pop) * (1.1 + pop);
                        style = saturate(pop * 2);
                        billboard = 1;
                    }
                }
                else if (kind == 2)
                {
                    // The soft bloom of a shell opening: a coloured light on the sky that grows with the shell and
                    // lingers after the first flash. A ring has none (its own sparks glow), a crackle neither.
                    float4 origin = _FwOrigin[slot];
                    float4 motion = _FwMotion[slot];
                    float age = origin.w;
                    float shape = _FwShape[slot].x;
                    if (age >= 0 && age < 1.4 && shape < 3.5)
                    {
                        float reach = motion.x / motion.y * (1 - exp(-motion.y * age));
                        centre = origin.xyz;
                        size = 0.18 + 0.45 * reach;
                        alpha = saturate(age / 0.04) * exp(-age / 0.3) * saturate((1.4 - age) / 0.5)
                            * _FwShape[slot].w * 0.45;
                        // A white flash in the first instant, then the shell's own colour.
                        rgb = lerp(_FwColorA[slot].rgb, float3(1, 1, 1), 0.2 + 0.5 * exp(-age * 14));
                        style = 2;
                        billboard = 1;
                    }
                }
                else if (kind == 3)
                {
                    // A shell on its way up.
                    float age = _FwRocketFrom[slot].w;
                    if (age >= 0)
                    {
                        float rise = _FwRocketTo[slot].w;
                        float burstAge = _FwRocketColor[slot].a;
                        float4 path = _FwRocketPath[slot];
                        // Fades after it bursts, or fizzles out if nothing opens it. Dark by 0.65 s after a burst,
                        // when the CPU frees the slot.
                        float since = max(age - burstAge, 0);
                        float glow = age > burstAge
                            ? exp(-since / 0.2) * saturate((0.65 - since) / 0.3)
                            : saturate(1 - (age - rise - 0.1) / 0.55);
                        alpha = path.y * glow * saturate(age / 0.08);

                        float tail = v.corner.x;
                        float t = max(min(age, burstAge) - path.z * tail, 0);
                        centre = RocketAt(slot, t);
                        float u = saturate(t / rise);
                        ahead = _FwRocketTo[slot].xyz - _FwRocketFrom[slot].xyz;
                        ahead.x += path.x * (1 - 2 * u * (2 - u));
                        leading = ahead;

                        size = 0.0115 * (1 - 0.8 * tail);
                        fade = (1 - tail) * (1 - 0.5 * tail);
                        rgb = lerp(_FwRocketColor[slot].rgb, float3(1, 1, 1), 0.5 * (1 - tail)) * (1.2 + 0.5 * (1 - tail));
                    }
                }
                else if (kind == 4 && rank < 0)
                {
                    // The glowing head of a climbing shell, gone the moment it bursts.
                    float age = _FwRocketFrom[slot].w;
                    float rise = _FwRocketTo[slot].w;
                    if (age >= 0 && age < _FwRocketColor[slot].a)
                    {
                        centre = RocketAt(slot, age);
                        alpha = _FwRocketPath[slot].y * saturate(1 - (age - rise - 0.1) / 0.55) * saturate(age / 0.08);
                        size = 0.045;
                        rgb = lerp(_FwRocketColor[slot].rgb, float3(1, 1, 1), 0.55) * 1.3;
                        style = 1;
                        billboard = 1;
                    }
                }
                else if (kind == 4)
                {
                    // Embers a climbing shell sheds behind it.
                    float age = _FwRocketFrom[slot].w;
                    float born = rank * _FwRocketTo[slot].w;
                    float t = age - born;
                    if (age >= 0 && born < _FwRocketColor[slot].a && t > 0 && t < 0.6)
                    {
                        centre = RocketAt(slot, born) + v.vertex.xyz * (0.11 * t) + _FwDown.xyz * (0.35 * t * t);
                        float flicker = 0.65 + 0.35 * sin(t * 17 + randomA * 6.28);
                        alpha = (1 - t / 0.6) * flicker * _FwRocketPath[slot].y * 0.9;
                        size = 0.011 + 0.009 * randomB;
                        rgb = lerp(_FwRocketColor[slot].rgb, float3(1, 1, 1), saturate(0.5 - 2 * t)) * 1.25;
                        billboard = 1;
                    }
                }
                else if (kind == 5)
                {
                    // Fountain jet: more and higher sparks the louder its slice of the spectrum, thrown in a cone so
                    // that from below it is a blossom and from the front a plume.
                    float4 jet = _FwFountain[slot];
                    float life = 1.0;
                    float rate = 1.05 + 0.3 * randomA; // launches per second
                    float cycle = frac(_FwAudio.z * rate + rank);
                    float level = sqrt(saturate(JetLevel(slot, cycle / rate)));
                    if (randomB < 0.3 + 0.7 * level)
                    {
                        float tau = cycle * life;
                        float tail = v.corner.x;
                        float t = max(tau - 0.09 * tail, 0);
                        float lift = (0.6 + 1.5 * level) * (0.62 + 0.38 * frac(randomA * 3.71)) * (1 + 0.22 * _FwAudio2.y);
                        float around = frac(randomA * 11.9) * 6.2832;
                        float spread = (0.07 + 0.3 * frac(randomA * 5.3 + 0.37)) * (0.6 + 0.8 * level);
                        float3 throwVel = float3(cos(around) * spread, lift, sin(around) * spread * 0.9);
                        centre = v.vertex.xyz + throwVel * t + _FwDown.xyz * (1.1 * t * t);
                        ahead = throwVel + _FwDown.xyz * (2.2 * t);
                        leading = throwVel + _FwDown.xyz * (2.2 * tau);
                        alpha = (0.5 + 0.8 * level) * (1 - 0.85 * tau / life) * saturate(tau / 0.04);
                        // A weak throw is back down before its time is up. It goes out at the nozzle, or quiet
                        // jets would seem to drip well below the row.
                        float3 flown = throwVel * tau + _FwDown.xyz * (1.1 * tau * tau);
                        float height = -dot(flown, _FwDown.xyz);
                        alpha *= saturate(1 + height / 0.025);
                        size = 0.0135 * (1 - 0.55 * tail);
                        fade = 1 - 0.8 * tail;
                        rgb = lerp(jet.rgb, float3(1, 1, 1), 0.62 - 0.32 * tau / life) * 1.25;
                    }
                }
                else if (kind == 6)
                {
                    // Glints through the whole volume; hi-hats light a third of them.
                    float clock = _FwAudio.z;
                    centre += float3(sin(clock * 0.23 + randomA * 6.28), sin(clock * 0.19 + rank * 6.28), 0) * 0.05;
                    float twinkle = 0.5 + 0.5 * sin(clock * (1.5 + 3 * randomB) + randomA * 40);
                    twinkle *= twinkle;
                    twinkle *= twinkle;
                    float hat = step(rank, 0.3) * _FwAudio.y;
                    alpha = 0.05 + twinkle * (0.22 + 0.75 * _FwAudio.x) + hat * 0.65;
                    size = 0.011 + 0.015 * twinkle + 0.014 * hat;
                    rgb = lerp(_FwGlintA.rgb, _FwGlintB.rgb, randomA) * 1.2;
                    style = 1;
                    billboard = 1;
                }
                else
                {
                    // The glow at a fountain's nozzle: it swells with its slice of the spectrum and with the kick, and
                    // it is always there, so the row reads as a row of lights from any side.
                    float4 jet = _FwFountain[slot];
                    float level = jet.w;
                    centre = v.vertex.xyz;
                    size = 0.05 + 0.09 * level + 0.03 * _FwAudio2.x + 0.04 * _FwAudio2.y;
                    alpha = 0.3 + 0.5 * level + 0.15 * _FwAudio2.x + 0.2 * _FwAudio2.y;
                    rgb = lerp(jet.rgb, float3(1, 1, 1), 0.2) * 1.15;
                    style = 3;
                    billboard = 1;
                }

                // The clock starts with the first Tick: until then the uniforms are empty, so draw nothing.
                if (alpha <= 0.003 || _FwAudio.z <= 0)
                {
                    o.pos = float4(2, 2, 2, 1); // all of it outside the view: no pixels
                    return o;
                }

                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                float3 world = mul(unity_ObjectToWorld, float4(centre, 1)).xyz;
                // Nothing bright right in front of the eyes: inside about a metre a spark thins out, so a viewer under
                // the show sees no large grey cones and nothing is close enough to be uncomfortable.
                fade *= saturate((length(_WorldSpaceCameraPos - world) - 0.5) / 0.8);
                if (billboard > 0.5)
                {
                    float3 view = mul(UNITY_MATRIX_V, float4(world, 1)).xyz;
                    view.xy += v.corner.xy * (size * scale);
                    o.pos = mul(UNITY_MATRIX_P, float4(view, 1));
                    o.profile = float3(v.corner.xy, style);
                }
                else
                {
                    float3 toEye = _WorldSpaceCameraPos - world;
                    float3 velocity = mul((float3x3)unity_ObjectToWorld, ahead);
                    float3 side = cross(velocity, toEye);
                    float sideLength = length(side);
                    side = sideLength > 1e-7 ? side / sideLength : UNITY_MATRIX_V[0].xyz;
                    // One edge stays one edge all the way down the streak, even where the path doubles back.
                    if (dot(side, cross(mul((float3x3)unity_ObjectToWorld, leading), toEye)) < 0) side = -side;
                    float pace = length(velocity);
                    float3 forward = pace > 1e-6 ? velocity / pace : float3(0, 0, 0);
                    // Never much thinner than a pixel, so distant tails do not shimmer.
                    float width = max(size * scale, length(toEye) * 0.0006);
                    world += side * (v.corner.y * width) + forward * (v.corner.z * width);
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                    o.profile = float3(v.corner.y, v.corner.z, 0);
                }

                o.color = half4(rgb, saturate(alpha * fade));
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float2 q = i.profile.xy;
                float style = i.profile.z;
                float r2 = dot(q, q);
                // A hot thin core in a wider halo: light with some mass, not a hard line.
                float core = exp(-r2 * 24);
                float halo = exp(-r2 * 2.8);
                float inside = saturate(1 - r2);
                float soft = (halo * 0.5 + core * 0.7) * saturate(inside * 3);
                float star = core + exp(-abs(q.x * q.y) * 45) * inside * inside * 0.75;
                float strength = lerp(soft, star, saturate(style));
                // Style 2, the bloom, falls away from the middle so it never reads as a flat disc.
                strength = lerp(strength, exp(-r2 * 3) * inside, saturate(style - 1));
                // Style 3, a fountain's nozzle, is a hot small core in a tighter glow.
                float lamp = saturate(style - 2);
                strength = lerp(strength, (exp(-r2 * 14) * 0.85 + exp(-r2 * 3.2) * 0.3) * inside, lamp);
                float3 rgb = i.color.rgb * (1 + core * 0.5 * saturate(2 - style));
                rgb = lerp(rgb, float3(1, 1, 1), lamp * exp(-r2 * 18) * 0.55);
                return half4(XrToneMap(rgb), saturate(i.color.a * strength));
            }
            ENDCG
        }
    }
}
