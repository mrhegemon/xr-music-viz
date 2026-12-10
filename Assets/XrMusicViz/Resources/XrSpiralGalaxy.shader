// The stars of the Spiral Galaxy: one mesh of billboards that carry polar coordinates instead of positions.
// POSITION  x radius (m), y angle (rad), z height above the disc (m)
// TEXCOORD0 xy quad corner (-1..1), z diameter (m), w seed (0..1)
// TEXCOORD1 x spin (rad/s), y mode (0 free, 0.5 free and lit by the arms, 1 rides the pattern),
//           z life cycles per second (0 = lives for ever), w glints per second
// TEXCOORD2 x softness (0 star, 1 cloud), y rays, z how much the spectrum and rings move it, w how much the kick does
// COLOR     r whiteness, g half the brightness, b accent colour, a how much the mids move it
Shader "XrMusicViz/SpiralGalaxy"
{
    Properties
    {
        _ColorCore ("Core", Color) = (1, 0.9, 0.75, 1)
        _ColorInner ("Inner arms", Color) = (0.55, 0.8, 1, 1)
        _ColorMid ("Outer arms", Color) = (0.45, 0.5, 1, 1)
        _ColorRim ("Rim", Color) = (0.7, 0.3, 0.9, 1)
        _ColorAccent ("Gas knots", Color) = (1, 0.35, 0.65, 1)
    }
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
            #include "XrSpiralGalaxy.cginc"

            float _GalaxyClock;  // seconds, wraps after an hour
            float _Winding;      // radians of spiral arm per e-fold of radius
            float _ArmStart;     // radius where the arms leave the bar (m)

            struct appdata
            {
                float4 vertex : POSITION;
                float4 quad : TEXCOORD0;
                float4 motion : TEXCOORD1;
                float4 look : TEXCOORD2;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 uv : TEXCOORD0;    // xy quad corner, z height of the pinpoint
                half4 tint : TEXCOORD1;   // rgb may exceed 1
                half4 shape : TEXCOORD2;  // x softness, y rays, z sharpness of the pinpoint, w falloff of the rays
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float radius = v.vertex.x;
                float theta = v.vertex.y;
                float height = v.vertex.z;
                float2 corner = v.quad.xy;
                float diameter = v.quad.z;
                float seed = v.quad.w;
                float spin = v.motion.x;
                float mode = v.motion.y;
                float lifeRate = v.motion.z;
                float glintRate = v.motion.w;
                float softness = v.look.x;
                float rays = v.look.y;
                float liftWeight = v.look.z;
                float coreWeight = v.look.w;
                float white = v.color.r;
                float gain = v.color.g * 2.0;
                float accent = v.color.b;
                float midWeight = v.color.a;

                // Free stars orbit, the inner ones faster. Riders keep their place on the turning arms, stream
                // off them at their own speed, fade, and are born there again, so the spiral never winds up.
                float rides = step(0.75, mode);
                float armLit = step(0.25, mode) - rides;
                float mortal = step(0.00001, lifeRate);
                float age = frac(_GalaxyClock * lifeRate + seed);
                float drift = mortal * spin * (age - 0.5) / max(lifeRate, 0.00001);
                float alive = lerp(1.0, saturate(age * 4.0) * saturate((1.0 - age) * 4.0), mortal);
                float angle = theta + lerp(spin * _GalaxyClock, _Pattern + drift, rides);

                // Old disc stars brighten as they pass through an arm.
                float phase = angle - _Pattern + _Winding * log(max(radius, 0.03) / _ArmStart);
                float arm = 0.5 + 0.5 * cos(2.0 * phase);
                arm *= arm;
                arm *= arm;
                gain *= lerp(1.0, 0.45 + 1.35 * arm, armLit);

                // The kick swells the core.
                float swell = 1.0 + coreWeight * _Drive.x * 0.16;
                radius *= swell;
                height *= swell;

                float level = GalaxyLevel(radius);
                float loud = level * level;
                float wave = GalaxyWave(radius);
                float reach = 0.45 + 0.55 * smoothstep(0.1, 0.7, radius);
                height += liftWeight * (loud * reach * _LiftHeight * (0.2 + 0.8 * frac(seed * 13.17)) + wave * 0.085);
                radius += liftWeight * wave * 0.03;

                // Treble: short glints among the outer stars, never in step with each other. The clouds have no
                // glint rate and must not glint: the seed alone would freeze some of them lit.
                float rimward = smoothstep(0.3, 0.8, radius / 1.4);
                float glint = saturate(sin((_Time.y * glintRate + seed * 7.13) * 6.2831853)) * step(0.001, glintRate);
                glint *= glint;
                glint *= glint;
                glint *= glint;
                float sparkle = glint * rimward * _Drive.w;

                gain *= alive;
                gain *= 1.0 + liftWeight * (loud * 1.7 + wave * 3.2);
                gain *= 1.0 + coreWeight * _Drive.x * 0.55;
                gain *= 1.0 + midWeight * (_Drive.y * 0.8 + _Drive.z * 0.95 - 0.35);
                gain *= 1.0 + sparkle * 5.0 + glint * rimward * 0.3;
                diameter *= 1.0 + liftWeight * (wave * 0.5 + loud * 0.25) + coreWeight * _Drive.x * 0.22
                    + midWeight * _Drive.z * 0.45 + sparkle * 1.1;

                half3 tint = GalaxyRamp(saturate(radius / 1.35));
                tint = lerp(tint, _ColorAccent.rgb, accent);
                tint = lerp(tint, half3(1, 1, 1), saturate(white + liftWeight * (loud * 0.2 + wave * 0.35) + sparkle * 0.6));

                float3 local = float3(cos(angle) * radius, height, sin(angle) * radius);
                float3 world = mul(unity_ObjectToWorld, float4(local, 1.0)).xyz;
                float4 view = mul(UNITY_MATRIX_V, float4(world, 1.0));
                float scale = length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                float depth = max(-view.z, 0.01);

                // Never smaller than four pixels across, or far stars shimmer; dim the enlarged ones instead.
                float pixelsPerMetre = abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5 / depth;
                float halfSize = 0.5 * diameter * scale;
                float minHalf = 2.0 / max(pixelsPerMetre, 0.000001);
                float shrink = saturate(halfSize / minHalf);
                halfSize = max(halfSize, minHalf);
                gain *= shrink;
                gain *= saturate((depth - 0.15) * 4.0);   // a star close to an eye fades away
                halfSize *= step(0.004, gain);            // and an unlit one costs no pixels

                // A dot or a ray thinner than a pixel twinkles and crawls as its star moves. On small stars
                // widen both, and lower them so they give about the same light.
                float halfPixels = halfSize * pixelsPerMetre;
                float spikes = rays * (0.3 + 0.35 * glint + _Drive.w * (0.35 + 0.9 * glint));
                float nominal = 16.0 + 44.0 * saturate(spikes * 3.0);
                float sharp = min(nominal, 1.4 * halfPixels * halfPixels);   // a sigma of 0.6 pixels or more
                float falloff = min(34.0, 1.3 * halfPixels);
                float widened = sharp / nominal;                             // 1 where nothing changed

                view.xy += corner * halfSize;
                o.pos = mul(UNITY_MATRIX_P, view);
                o.uv = float3(corner, sqrt(widened * sqrt(widened)));        // widened to the power 3/4
                o.tint = half4(tint * max(gain, 1.0), saturate(gain));
                o.shape = half4(softness, spikes * sqrt(falloff / 34.0), sharp, falloff);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float r2 = dot(i.uv.xy, i.uv.xy);
                half soft = i.shape.x;
                half pinpoint = exp(-r2 * i.shape.z) * i.uv.z;
                half star = pinpoint + exp(-r2 * 4.0) * 0.14;
                half cloud = exp(-r2 * 3.2);
                half a = lerp(star, cloud, soft) * saturate(1.0 - r2);

                float2 q = abs(i.uv.xy);
                float2 along = saturate(1.0 - q);
                along *= along;
                a += (exp(-q.x * i.shape.w) * along.y + exp(-q.y * i.shape.w) * along.x) * i.shape.y * 0.5;

                half3 light = i.tint.rgb * (1.0 + pinpoint * (1.0 - soft) * 0.6);
                return half4(XrToneMap(light), saturate(a * i.tint.a));
            }
            ENDCG
        }
    }
}
