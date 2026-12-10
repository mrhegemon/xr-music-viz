// The skin of the Resonance Orb (and, with other numbers, its heart): a faint translucent body drawn as
// glowing contour lines and an edge light. The mesh is a unit geosphere that the vertex shader pushes into
// shape. Additive and two-sided, so the far side shows through dimly and nothing needs sorting.
Shader "XrMusicViz/ResonanceOrb"
{
    Properties
    {
        _Ramp0 ("Bottom colour", Color) = (1, 0.55, 0.15, 1)
        _Ramp1 ("Lower colour", Color) = (1, 0.15, 0.65, 1)
        _Ramp2 ("Upper colour", Color) = (0.55, 0.2, 1, 1)
        _Ramp3 ("Top colour", Color) = (0.1, 0.85, 1, 1)
        _RimColor ("Edge colour", Color) = (0.8, 0.4, 1, 1)
        _OrbRadius ("Radius", Float) = 0.76
        _NoiseScale ("Ripple frequency", Float) = 5.5
        _Contours ("Lines, warp, drift, far side", Vector) = (24, 10, 0, 0.3)
        _Gains ("Lines, edge, skin, heart", Vector) = (0.7, 0.6, 0.01, 0)
        _Sparkle ("Ripple loops, glints, clock", Vector) = (0.1, 0.4, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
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
            #include "XrResonanceOrbField.cginc"

            half4 _RimColor;
            float4 _Contours;
            float4 _Gains;
            float4 _Sparkle;

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                float4 body : TEXCOORD2;   // latitude, contour coordinate, spectrum level, swirl
                float facing : TEXCOORD3;  // positive on the side toward the viewer
                float3 grain : TEXCOORD4;  // fixed to the skin, for the glints
                float3 rings : TEXCOORD5;  // distance to each beat ring, interpolated so its edge stays fine
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 dir = normalize(v.vertex.xyz);
                XrOrbPoint p = XrOrbSample(dir);

                // Two neighbours give the true normal of the deformed surface, for the edge light.
                float3 t1 = normalize(cross(dir, abs(dir.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0)));
                float3 t2 = cross(dir, t1);
                float3 d1 = normalize(dir + t1 * 0.03);
                float3 d2 = normalize(dir + t2 * 0.03);
                float3 q0 = dir * (1.0 + p.disp);
                float3 q1 = d1 * (1.0 + XrOrbSample(d1).disp);
                float3 q2 = d2 * (1.0 + XrOrbSample(d2).disp);
                float3 normal = normalize(cross(q1 - q0, q2 - q0));

                float4 local = float4(q0 * _OrbRadius, 1.0);
                o.pos = UnityObjectToClipPos(local);
                o.normal = UnityObjectToWorldNormal(normal);
                o.view = WorldSpaceViewDir(local);
                // Contours leave out the swell (so a kick does not shake every line at once) and the finest
                // octave of the ripple (which would kink them).
                float relief = p.disp - _Shape.x - (p.ripple - p.swirl) * _Shape.y;
                float contour = p.u * _Contours.x - _Contours.z + relief * _Contours.y;
                o.body = float4(p.u, contour, p.spec, p.swirl);
                o.facing = dot(UnityObjectToWorldNormal(dir), normalize(o.view));
                o.grain = dir * 24.0;
                o.rings = p.rings;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 v = normalize(i.view);
                half ndv = saturate(abs(dot(n, v)));
                half graze = 1.0 - ndv;
                half front = smoothstep(-0.15, 0.25, i.facing);
                half side = lerp(_Contours.w, 1.0, front);
                half spec = i.body.z;
                half3 tint = XrLatitudeTint(i.body.x);

                // Contour lines, anti-aliased in pixels so they stay fine at any distance.
                float c = i.body.y;
                float cw = max(fwidth(c), 1e-4);
                float px = abs(frac(c + 0.5) - 0.5) / cw;
                half major = fmod(abs(floor(c + 0.5)), 4.0) < 0.5 ? 1.0 : 0.0;
                half core = saturate(1.2 + 0.8 * major - px);
                half bloom = exp(-px * px * (0.09 - 0.05 * major));
                half crowd = saturate((cw - 0.2) * 5.0);  // too dense to resolve: show the average instead
                half stroke = lerp(core + bloom * 0.28, 0.16, crowd);
                half level = (0.23 + spec * (0.3 + 0.9 * spec)) * (0.75 + 0.55 * major);
                half3 light = tint * (stroke * level * _Gains.x);

                // The highs: fine loops that follow the flowing ripples (near side only) ...
                float h = i.body.w * 7.0 + 0.5;
                float hw = max(fwidth(h), 1e-4);
                half loops = saturate(1.1 - abs(frac(h + 0.5) - 0.5) / hw) * saturate(1.0 - (hw - 0.2) * 4.0);
                light += lerp(tint, half3(1, 1, 1), 0.2) * (loops * front * _Sparkle.x);

                // ... and pin-point glints scattered over the skin, each twinkling at its own pace.
                float3 cell = floor(i.grain);
                float lucky = XrHash31(cell);
                float3 jitter = frac(lucky * float3(17.31, 53.73, 91.17)) - 0.5;
                float away = length(i.grain - cell - 0.5 - jitter * 0.4);
                float soft = max(length(fwidth(i.grain)), 1e-4);  // never smaller than a pixel
                half spot = saturate(1.0 - away / max(0.26, soft)) * saturate(0.4 / soft);
                half twinkle = 0.5 + 0.5 * sin(lucky * 400.0 + _Sparkle.z * 3.0);
                spot *= spot * twinkle * twinkle * step(0.88, lucky);
                light += lerp(tint, half3(1, 1, 1), 0.7) * (spot * _Sparkle.y);

                // Faint skin, the edge light, and (for the heart) a body that is brightest face on.
                half3 edge = lerp(tint, _RimColor.rgb, 0.55);
                light += tint * (_Gains.z * (0.6 + 1.6 * spec) * (1.0 + 3.0 * graze * graze));
                light += edge * (graze * graze * graze * _Gains.y);
                light += edge * (ndv * ndv * ndv * _Gains.w);

                light += lerp(tint, half3(1, 1, 1), 0.3) * XrRingLight(i.rings);
                return XrLight(light * side);
            }
            ENDCG
        }
    }
}
