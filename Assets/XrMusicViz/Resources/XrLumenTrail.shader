Shader "XrMusicViz/LumenTrail"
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

            // How many core half-widths the quad of a ribbon reaches: past the core it only carries bloom.
            #define LT_REACH 4.4
            // The most a ribbon's quad reaches past its core, in the drawing's own units: a broad ribbon's bloom would
            // otherwise reach so far that the quad's change in reach, from one point to the next, shows as streaks.
            #define LT_CAP 0.05
            // How much nearer than the middle of the drawing glows brighter, and farther dimmer.
            #define LT_DEPTH 0.3
            // How far a ribbon's quad may reach, in radii of the turn it is in (as the eye sees the turn): past that
            // its quads would fold over each other and fan out.
            #define LT_BEND 1.2
            // The least a ribbon's quad reaches, in core half-widths: the core's soft edge needs the room.
            #define LT_ROOM 1.6
            // The widest a ribbon's core may be, in radii of the turn it is in.
            #define LT_CORE 0.5
            // How narrow the core is when the strip runs straight at the eye, as a fraction of its width broadside.
            #define LT_FACE 0.12
            // How bright light has to be before it starts to go white, and how fast it goes: a glint should brighten
            // a ribbon in its own colour, not bleach it.
            #define LT_HOT 1.2
            #define LT_BLEACH 0.35

            // Written every tick by LumenTrailSim, in the streams LumenTrailMesh lays out:
            //   vertex = point on the path, normal = tangent (from the point before to the point after),
            //   uv0 = (half width or radius, palette position, brightness, kind), kind 0 ribbon, 1 halo,
            //   2 spark or core, 3 glow along a trail; uv1.xyz = the point before.
            // Fixed when the mesh is built: uv2.xy = across (ribbon: -1 edge, 0 middle, 1 edge) or corner (dot).
            TnVaryings vert(TnAttributes v)
            {
                TnVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(TnVaryings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float4 data = v.uv0;
                float2 side = v.uv2.xy;
                int kind = (int)(data.w + 0.5);
                float cover = 0.0;
                float3 wp = TnToWorld(v.vertex.xyz);
                float3 toCamera = _WorldSpaceCameraPos - wp;
                float range = length(toCamera);
                float scale = max(TnScale(), 1e-4);

                // The middle of the drawing sits at the object's origin: what comes nearer than it shines brighter.
                float middle = distance(_WorldSpaceCameraPos, TnToWorld(float3(0.0, 0.0, 0.0)));
                float nearness = clamp((range - middle) / (0.9 * scale), -1.0, 1.0);
                float glow = data.z * (1.0 - LT_DEPTH * nearness);
                // Only what is truly hot goes white, and a lumen's own core a little always.
                float hotness = saturate((glow - LT_HOT) * LT_BLEACH) + (kind == 2 ? 0.35 : 0.0);
                float3 colour = lerp(TnRamp(data.y), float3(1.0, 1.0, 1.0), saturate(hotness));

                if (kind == 0)
                {
                    // A ribbon thinner than the thinnest worth drawing is drawn at that width and dimmed by the ratio,
                    // so it never breaks into crawling dashes. A point of zero width stays on the path with no light:
                    // moving it elsewhere would drag its neighbours.
                    float3 along = mul(unity_ObjectToWorld, float4(v.normal, 0.0)).xyz;
                    float3 across = cross(along, toCamera);
                    float reach = length(across);
                    // A strip running toward the eye has no side to widen into, so it narrows to a thread there.
                    float facing = reach / max(length(along) * range, 1e-9);
                    across = reach > 1e-9 ? across / reach : float3(0.0, 0.0, 0.0);

                    // The radius of the turn this point is in, as the eye sees it: the circle through the point and
                    // its two neighbours, flattened onto the view. The ribbon may not be wider than that, and its glow
                    // may not reach farther than a little more.
                    float3 before = TnToWorld(v.uv1.xyz);
                    float3 eye = toCamera / max(range, 1e-5);
                    float3 incoming = wp - before;
                    float3 outgoing = before + along - wp;
                    incoming -= eye * dot(incoming, eye);
                    outgoing -= eye * dot(outgoing, eye);
                    float lengthIn = length(incoming);
                    float lengthOut = length(outgoing);
                    float bend = lengthIn * lengthOut * length(incoming + outgoing) / max(2.0 * length(cross(incoming, outgoing)), 1e-9);
                    if (lengthIn < 1e-6 || lengthOut < 1e-6) bend = 1e9;

                    float core = min(data.x * scale * (LT_FACE + (1.0 - LT_FACE) * saturate(facing * 2.2)), LT_CORE * bend);
                    float drawn = max(core, TnPixel(range));
                    float keep = core / max(drawn, 1e-6);
                    float want = min(drawn * LT_REACH, drawn + LT_CAP * scale);
                    float room = max(LT_BEND * bend, LT_ROOM * drawn);
                    float spread = max(want * room / sqrt(want * want + room * room), LT_ROOM * drawn);

                    o.pos = mul(UNITY_MATRIX_VP, float4(wp + across * (side.y * spread), 1.0));
                    o.color = float4(colour * (glow * keep), saturate(glow) * keep);
                    o.shape = float4(side.y, spread / max(drawn, 1e-6), 0.0, 0.0);
                }
                else
                {
                    // A halo and a glow along a trail are light thrown round a point: soft to the edge, and the glow
                    // adds light without hiding what is behind it. A spark or a core is a small hot dot.
                    bool soft = kind == 1 || kind == 3;
                    o.pos = TnDot(v.vertex.xyz, side, data.x, cover);
                    float hide = kind == 1 ? 0.12 : (kind == 3 ? 0.0 : 0.5);
                    o.color = float4(colour * (glow * cover), saturate(glow) * hide * cover);
                    o.shape = float4(side, soft ? 2.0 : 1.0, kind == 1 ? 0.3 : (kind == 3 ? 0.0 : 1.3));
                    if (data.x <= 0.0 || glow <= 0.0) o.pos = float4(0.0, 0.0, 0.0, 1.0);
                }

                return o;
            }

            float4 frag(TnVaryings i) : SV_Target
            {
                if (i.shape.z > 1.5)
                {
                    // A glow: brightest in the middle and gone well before the edge of its quad, where a corner
                    // would show. The cube makes it smooth to the edge, the exponential makes it peak.
                    float r2 = dot(i.shape.xy, i.shape.xy);
                    float k = saturate(1.0 - r2);
                    float fall = k * k * k * exp(-1.6 * r2);
                    float spot = exp(-r2 * 20.0) * i.shape.w;
                    return float4(XrToneMap(i.color.rgb * (fall + spot)), saturate(i.color.a) * fall);
                }

                if (i.shape.z > 0.5) return TnFrag(i);
                // Across the quad: a hard bright core at the true width, a hot thread down its middle, and a soft
                // bloom that dies out well before the edge of the quad. shape.y is how many core half-widths the
                // quad reaches, so the core keeps its width where a tight turn has narrowed the quad.
                float x = saturate(abs(i.shape.x));
                float q = x * i.shape.y;
                float core = exp(-q * q * q * q);
                float spine = exp(-8.0 * q * q);
                float fade = 1.0 - x * x;
                fade *= fade;
                float bloom = 1.1 * fade / (1.0 + 1.3 * q * q);
                float3 light = i.color.rgb * (core * 1.05 + bloom) + float3(1.0, 1.0, 1.0) * (i.color.a * spine * 0.18);
                return float4(XrToneMap(light), saturate(i.color.a) * (core * 0.8 + bloom * 0.15));
            }
            ENDCG
        }
    }
}
