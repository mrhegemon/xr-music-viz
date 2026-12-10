// Concentric gates of light, shaped on the GPU from a few numbers per ring, plus the glow at the far end,
// the wash of light between the rings and the motes hanging in them. PortalRingsVisual builds one mesh for
// all of it (one draw call):
//   uv1.x = 0, ring strip: vertex.x = angle, uv0.x = inner or outer edge (-1, 1), uv1.y = ring index
//   uv1.x = 1, mote:       vertex = (orbit radius, angle, depth), uv0 = quad corner, uv1.yz = seed, half size
//   uv1.x = 2, heart:      vertex.z = depth, uv0 = quad corner
//   uv1.x = 3, wash:       vertex.z = depth, uv0 = quad corner
// The vertex positions are not real positions, so batching must stay off.
Shader "XrMusicViz/PortalRings"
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

            #define RING_COUNT 18 // PortalRingsVisual.RingCount

            float4 _RingShape[RING_COUNT]; // radius, depth, core half width, rotation
            float4 _RingForm[RING_COUNT];  // points, how polygonal, notch depth, reach (strip half width / core half width)
            float4 _RingGlow[RING_COUNT];  // core, halo, unused, white heat
            float4 _RingTint[RING_COUNT];  // linear colour, glint on the star points
            float4 _Heart;     // half size, brightness, ray strength, ray angle
            float4 _HeartTint;
            float4 _Wash;      // half size, strength
            float4 _WashA;     // linear colour at the heart
            float4 _WashB;     // linear colour at the rim
            float4 _Mote;      // orbit angle, brightness, treble flare, which motes flare
            float4 _MoteTintA;
            float4 _MoteTintB;
            float _Clock;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 data : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 extra : TEXCOORD1; // kind, angle or ray angle, nearness to a point or ray strength, reach
                half4 tint : TEXCOORD2;  // colour; for rings, alpha is the strength of the hi-hat glint
                half4 glow : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float kind = v.data.x;
                if (kind < 0.5)
                {
                    int ring = (int)(v.data.y + 0.5);
                    float4 shape = _RingShape[ring];
                    float4 form = _RingForm[ring];
                    float4 glow = _RingGlow[ring];
                    float theta = v.vertex.x;

                    // A star polygon: a corner every wedge, alternately a point and a notch. With no notch
                    // depth the notches sit on the chords between the points: a plain regular polygon.
                    float wedge = UNITY_PI / max(form.x, 3.0);
                    float along = theta / wedge;
                    float corner = floor(along + 0.001);
                    float u = saturate(along - corner);
                    float fromNotch = fmod(corner, 2.0); // 0: this edge starts at a point, 1: at a notch
                    float pointRadius = 2.0 / (1.0 + cos(wedge));
                    float notchRadius = pointRadius * cos(wedge) - form.z;
                    float sinA, cosA, sinB, cosB;
                    sincos(corner * wedge, sinA, cosA);
                    sincos((corner + 1.0) * wedge, sinB, cosB);
                    float2 edgeStart = float2(cosA, sinA) * (fromNotch < 0.5 ? pointRadius : notchRadius);
                    float2 edgeEnd = float2(cosB, sinB) * (fromNotch < 0.5 ? notchRadius : pointRadius);

                    // Morph from a circle into the polygon.
                    float sinT, cosT;
                    sincos(theta, sinT, cosT);
                    float2 p = lerp(float2(cosT, sinT), lerp(edgeStart, edgeEnd, u), form.y);
                    float2 radial = normalize(p);
                    float2 around = float2(-radial.y, radial.x);
                    float2 edge = normalize(edgeEnd - edgeStart);

                    // Where two edges meet the strip is widened along the bisector, so the corner keeps a sharp miter.
                    // The strip is several times wider than a segment is long, so its cross-sections have to turn
                    // gradually, from the bisector at the corner to the edge's normal. Turned all at once they cross
                    // on the inside of the corner, and the overlap shows as thin bright wedges.
                    float nearCorner = saturate(1.0 - min(u, 1.0 - u) / 0.4);
                    nearCorner = nearCorner * nearCorner * (3.0 - 2.0 * nearCorner);
                    float2 interior = normalize(lerp(around, edge, form.y));
                    float2 tangent = normalize(lerp(interior, around, nearCorner));
                    float slant = dot(edge, radial) * form.y;
                    float miter = lerp(1.0, 1.0 / max(sqrt(saturate(1.0 - slant * slant)), 0.6), nearCorner);

                    float sinR, cosR;
                    sincos(shape.w, sinR, cosR);
                    float2x2 turn = float2x2(cosR, -sinR, sinR, cosR);
                    p = mul(turn, p) * shape.x;
                    radial = mul(turn, radial);
                    tangent = mul(turn, tangent);

                    // Give the strip its width across the line of sight, so a ring keeps its weight seen aslant.
                    // The strip is wider than the bright line (by the reach): the rest is the glow around it.
                    float3 world = mul(unity_ObjectToWorld, float4(p, shape.y, 1.0)).xyz;
                    float3 outward = mul((float3x3)unity_ObjectToWorld, float3(radial, 0.0));
                    float scale = length(outward);
                    float3 along3 = mul((float3x3)unity_ObjectToWorld, float3(tangent, 0.0));
                    float3 side = cross(along3, _WorldSpaceCameraPos - world);
                    float len = length(side);
                    side = len > 1e-6 ? side / len : outward / max(scale, 1e-6);
                    if (dot(side, outward) < 0.0) side = -side;
                    world += side * (v.uv.x * shape.z * form.w * miter * scale);
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));

                    float pointness = fromNotch < 0.5 ? 1.0 - u : u;
                    float arcs = 0.84 + 0.16 * cos(3.0 * theta); // three soft highlights show the rotation
                    o.uv = float2(v.uv.x, pointness); // across the strip, nearness to a star point
                    o.extra = float4(0.0, theta, pointness * form.y, form.w);
                    o.tint = _RingTint[ring];
                    o.glow = half4(glow.x * arcs, glow.y, glow.z, glow.w);
                }
                else
                {
                    float3 center = float3(0.0, 0.0, v.vertex.z);
                    float size;
                    if (kind < 1.5)
                    {
                        // Motes circle the axis; they never travel along it.
                        float seed = v.data.y;
                        float way = seed < 0.5 ? 1.0 : -1.0;
                        float angle = v.vertex.y + _Mote.x * way * (0.5 + frac(seed * 7.13));
                        float sinM, cosM;
                        sincos(angle, sinM, cosM);
                        center.xy = float2(cosM, sinM) * v.vertex.x;
                        float twinkle = 0.5 + 0.5 * sin(_Clock * (1.2 + 2.0 * frac(seed * 3.71)) + seed * 43.0);
                        float flare = _Mote.z * (frac(seed * 17.3 + _Mote.w) < 0.3 ? 1.0 : 0.0);
                        size = v.data.z * (1.0 + 0.5 * flare);
                        o.tint = half4(lerp(_MoteTintA.rgb, _MoteTintB.rgb, frac(seed * 5.3)), 0.0);
                        o.glow = half4(_Mote.y * (0.25 + 0.75 * twinkle * twinkle) + 1.2 * flare, 0.0, 0.0, 0.0);
                        o.extra = float4(1.0, 0.0, 0.0, 0.0);
                    }
                    else if (kind < 2.5)
                    {
                        size = _Heart.x;
                        o.tint = half4(_HeartTint.rgb, 0.0);
                        o.glow = half4(_Heart.y, 0.0, 0.0, 0.0);
                        o.extra = float4(2.0, _Heart.w, _Heart.z, 0.0);
                    }
                    else
                    {
                        size = _Wash.x;
                        o.tint = half4(_WashA.rgb, 0.0);
                        o.glow = half4(_Wash.y, 0.0, 0.0, 0.0);
                        o.extra = float4(3.0, 0.0, 0.0, 0.0);
                    }

                    float objectScale = length(mul((float3x3)unity_ObjectToWorld, float3(1.0, 0.0, 0.0)));
                    float3 viewPos = UnityObjectToViewPos(center);
                    viewPos.xy += v.uv * (size * objectScale);
                    o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                    o.uv = v.uv;
                }

                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                // Taken outside the branches below so the derivative is defined for every pixel.
                float across = fwidth(i.uv.x * max(i.extra.w, 1.0));

                float light;
                float opacity = 1.0; // how much of the room behind is covered, per unit of light
                float3 tint = i.tint.rgb;
                if (i.extra.x < 0.5)
                {
                    // Across the strip: a hot core, then a soft halo that spills a little more to the inside.
                    float x = i.uv.x;
                    float xc = x * max(i.extra.w, 1.0); // in core half widths
                    // Never thinner than about a pixel: a hairline that crawls across pixels shimmers.
                    float sharp = min(11.0, 0.9 / max(across * across, 1e-5));
                    float core = exp(-xc * xc * sharp) * pow(saturate(sharp / 11.0), 0.25);
                    float rim = saturate((1.0 - x * x) * 3.0);
                    float halo = exp(-x * x * 2.2) * rim * (0.5 + 0.9 * saturate(0.5 - 0.5 * x));
                    float jewel = i.extra.z * i.extra.z;
                    jewel *= jewel;
                    jewel *= jewel; // a bead of light on each polygon point
                    // The hi-hat glint sits where the star points are (or will be): tied to how polygonal the ring
                    // is, it would vanish on most onsets. Kept tight, or it fills the mitred corner like a wedge.
                    float spark = pow(saturate(i.uv.y), 8.0) * exp(-xc * xc * 6.0) * i.tint.a;
                    light = core * i.glow.x * (1.0 + 0.9 * jewel)
                        + halo * i.glow.y
                        + jewel * exp(-xc * xc * 3.2) * rim * i.glow.x * 0.5
                        + spark * 1.1;
                    tint = lerp(tint, float3(1.0, 1.0, 1.0), saturate(core * i.glow.w + spark * 0.8));
                    opacity = 1.8; // the rings must hold their own over a lit room in passthrough
                }
                else if (i.extra.x > 2.5)
                {
                    // The wash: a faint disc of light behind the rings that lights the walls of the tunnel.
                    float r2 = dot(i.uv, i.uv);
                    float fall = exp(-r2 * 2.4) * saturate((1.0 - r2) * 2.5);
                    tint = lerp(_WashA.rgb, _WashB.rgb, saturate(sqrt(r2) * 1.3));
                    light = fall * i.glow.x;
                }
                else
                {
                    float r2 = dot(i.uv, i.uv);
                    float rim = saturate((1.0 - r2) * 3.0);
                    if (i.extra.x > 1.5)
                    {
                        // The heart: a white-hot pin, a bright disc and a bloom that spills over the inner rings.
                        float pin = exp(-r2 * 130.0);
                        float disc = exp(-r2 * 17.0);
                        float bloom = exp(-r2 * 3.8);
                        float body = pin * 0.95 + disc * 0.8 + bloom * 0.34;
                        float ray = abs(cos(atan2(i.uv.y, i.uv.x + 1e-5) * 3.0 + i.extra.y));
                        body += pow(ray, 40.0) * exp(-r2 * 4.0) * i.extra.z;
                        tint = lerp(tint, float3(1.0, 1.0, 1.0), saturate(pin * 1.1 + disc * 0.3));
                        light = body * rim * i.glow.x;
                    }
                    else
                    {
                        float body = exp(-r2 * 5.0) * 0.3 + exp(-r2 * 36.0) * 0.8;
                        light = body * rim * i.glow.x;
                    }
                }

                // The blend multiplies colour by alpha, so on black the result is simply tint * light.
                float alpha = saturate(light * opacity);
                return half4(XrToneMap(tint * (light / max(alpha, 1e-4))), alpha);
            }
            ENDCG
        }
    }
}
