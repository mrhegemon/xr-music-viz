// Synthwave Canopy: neon-grid mountains either side of a road that runs to a striped sun, under a canopy of
// glowing arcs and stars. The mountains remember the spectrum, newest in front, flowing away toward the horizon.
// vertex = (x, row or y, layer: 0 land, 1 sun, 2 horizon, 3 arc, 4 star).
// uv0: land (column, row, 0, 0) | sun (corner x, corner y, 0, 0) | horizon (side, 0, 0, 0)
//      | arc (side, angle, slot, 0) | star (corner x, corner y, random, random).
// Premultiplied light: colour is the light a pixel adds, alpha is how much of what is behind it is hidden.
// The faces between the grid lines only half hide it; the halos hide nothing.
Shader "XrMusicViz/SynthwaveCanopy"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend One OneMinusSrcAlpha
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

            #define LAND_KICKS 4        // kick arcs, and one ring of light on the ground for each (SynthwaveCanopyVisual.KickArcs)
            #define LAND_ARCS 8         // the kick arcs, then the standing ones (SynthwaveCanopyVisual.Arcs)
            #define LAND_COLUMNS 57     // the history texture's width (SynthwaveCanopyVisual.Columns)
            #define SUN_REACH 2.3       // the sun's quad reaches this many sun radii: room for its glow
            // The sun's glow, less what is left of it at the quad's edge, so it fades out there rather than stopping.
            #define SUN_HALO_END 0.01203        // exp(-(SUN_REACH - 1) * 3.4)
            #define SUN_HALO_SCALE 1.01218      // 1 / (1 - SUN_HALO_END)
            #define SUN_CORONA_END 0.07966      // exp(-SUN_REACH * 1.1)
            #define SUN_CORONA_SCALE 1.08655    // 1 / (1 - SUN_CORONA_END)

            sampler2D _History;             // x: column, y: age. r: height, g: beat
            float4 _Land;                   // half width, road half width, near z, depth
            float4 _Land2;                  // ground y, rows, phase between rows, mountain height
            float4 _Drive;                  // bass hit, treble sparkle, loudness, time
            float4 _Flow;                   // road dash offset, sun radius, sun z, stripe drift
            float4 _Arc[LAND_ARCS];         // radius, strength, half width of the strip, half width of the bright core
            float4 _Shock[LAND_KICKS];     // radius on the ground, strength, width, 0
            float4 _Near;
            float4 _Far;
            float4 _SunLow;
            float4 _SunHigh;
            float4 _Sky;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 a : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float4 grid : TEXCOORD1;    // land: column, row, x, z. Others: shape coordinates
                float4 data : TEXCOORD2;    // land: height 0..1, beat, 0..1 toward the horizon. Arcs: strip and core width. w: layer
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float layer = v.vertex.z;
                float ground = _Land2.x;
                float3 p = float3(0, 0, 0);
                float4 color = float4(0, 0, 0, 0);
                float4 grid = float4(0, 0, 0, 0);
                float4 data = float4(0, 0, 0, layer);

                if (layer < 0.5)
                {
                    float column = v.a.x;
                    float row = v.a.y;
                    float4 past = tex2Dlod(_History, float4((column + 0.5) / LAND_COLUMNS, (row + 0.5) / _Land2.y, 0, 0));
                    float far = (row + _Land2.z) / (_Land2.y - 1.0);
                    // New music comes in at the near edge a little lower, and grows into its full height.
                    float grown = lerp(0.55, 1.0, smoothstep(0.0, 0.2, far));
                    float height = past.r * grown;
                    p = float3(v.vertex.x, ground + height * _Land2.w, _Land.z + far * _Land.w);
                    grid = float4(column, row, p.x, p.z);
                    data = float4(height, past.g, far, 0);
                }
                else if (layer < 1.5)
                {
                    float radius = _Flow.y * SUN_REACH;
                    p = float3(v.a.x * radius, ground + v.a.y * radius, _Flow.z);
                    grid.xy = float2(v.a.x, v.a.y) * SUN_REACH;
                }
                else if (layer < 2.5)
                {
                    p = float3(v.vertex.x * _Land.x * 1.15, ground + 0.004 + v.a.x * 0.12, _Land.z + _Land.w + 0.02);
                    grid.xy = float2(v.vertex.x, v.a.x);
                    color.rgb = lerp(_SunLow.rgb, _Near.rgb, 0.3) * (0.7 + 0.9 * _Drive.x);
                    color.a = 0.5 + 0.4 * _Drive.x;
                }
                else if (layer < 3.5)
                {
                    int slot = (int)(v.a.z + 0.5);
                    float4 arc = _Arc[slot];
                    float s, c;
                    sincos(v.a.y, s, c);
                    float radius = arc.x + v.a.x * (arc.y > 0.002 ? arc.z : 0.0);
                    p = float3(c * radius, ground + s * radius, _Flow.z + 0.04 + 0.01 * v.a.z);
                    grid.xy = float2(v.a.x, s);
                    // Warm where it meets the horizon, cool overhead. A kick's arc is the sun's own light.
                    float3 standing = lerp(lerp(_SunLow.rgb, _Sky.rgb, saturate(s * 1.6)), _Near.rgb, 0.12 * (slot - LAND_KICKS));
                    float3 kick = lerp(lerp(_SunHigh.rgb, _SunLow.rgb, s), float3(1, 1, 1), 0.35);
                    color.rgb = (slot < LAND_KICKS ? kick : standing) * 1.25;
                    color.a = arc.y;
                    data = float4(arc.z, arc.w, v.a.z, layer);
                }
                else
                {
                    float seed = v.a.z;
                    float size = 0.005 + 0.011 * v.a.w * v.a.w;
                    float twinkle = 0.5 + 0.5 * sin(_Drive.w * (0.8 + 2.2 * seed) + seed * 40.0);
                    float glint = step(0.8, v.a.w) * _Drive.y;
                    float3 world = mul(unity_ObjectToWorld, float4(v.vertex.x, v.vertex.y, _Flow.z + 0.1 + 0.2 * seed, 1)).xyz;
                    float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                    float grow = (1.0 + 1.1 * glint) * size * scale * 2.0;
                    world += (UNITY_MATRIX_I_V._m00_m10_m20 * v.a.x + UNITY_MATRIX_I_V._m01_m11_m21 * v.a.y) * grow;
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                    o.color = float4(lerp(seed > 0.5 ? _Near.rgb : _Sky.rgb, 1.0, 0.4 + 0.35 * glint) * (1.0 + 0.8 * glint),
                                     saturate(0.35 + 0.45 * twinkle + glint));
                    o.grid = float4(v.a.xy, glint, 0);
                    o.data = data;
                    return o;
                }

                o.pos = UnityObjectToClipPos(float4(p, 1));
                o.color = color;
                o.grid = grid;
                o.data = data;
                return o;
            }

            // The palette from the low land (the near stop) up through the sky and sun colours to the peaks.
            float3 Ramp (float q)
            {
                float3 c = lerp(_Near.rgb, _Sky.rgb, saturate(q * 3.0));
                c = lerp(c, _Far.rgb, saturate(q * 3.0 - 1.0));
                return lerp(c, _SunHigh.rgb, saturate(q * 3.0 - 2.0));
            }

            half4 frag (v2f i) : SV_Target
            {
                float layer = i.data.w;
                float bass = _Drive.x;
                if (layer < 0.5)
                {
                    float height = i.data.x;
                    float beat = i.data.y;
                    float far = i.data.z;
                    float x = i.grid.z;
                    float z = i.grid.w;
                    float ax = abs(x);
                    float road = _Land.y;

                    // The kick sends rings of light over the ground from under the sun.
                    float away = length(float2(x, z - _Flow.z));
                    float shock = 0.0;
                    for (int k = 0; k < LAND_KICKS; k++)
                    {
                        float4 ring = _Shock[k];
                        float u = (away - ring.x) / max(ring.z, 0.001);
                        shock += ring.y * exp(-u * u);
                    }
                    shock = min(shock, 1.5);

                    // Low land is the near colour, then the sky and sun colours up the peaks: the palette's own ramp,
                    // so the blend never passes through grey. The grid under a kick's ring takes the sun's colours.
                    float ring = saturate(shock);
                    float3 hue = Ramp(saturate(height * 1.25 + far * 0.4 - 0.08));
                    hue = lerp(hue, lerp(_SunLow.rgb, _SunHigh.rgb, 0.5), 0.85 * ring);
                    float drive = 0.8 + 0.4 * height + 0.7 * beat + 0.3 * _Drive.z + 0.45 * bass + 1.5 * shock;
                    float3 glow = hue * drive;
                    float3 hot = lerp(glow, float3(1, 1, 1), (0.2 + 0.3 * saturate(beat + 0.15 * shock)) * (1.0 - 0.51 * ring));

                    // Grid lines a pixel and a half wide with a halo, both fading out where the cells get too small.
                    float2 wide = max(fwidth(i.grid.xy), 1e-4);
                    float2 gap = abs(frac(i.grid.xy - 0.5) - 0.5) / wide;
                    float2 crisp = (1.0 - saturate(gap - 0.35)) * (1.0 - smoothstep(0.3, 0.75, wide));
                    float2 halo = exp(-gap * 0.5) * (1.0 - smoothstep(0.1, 0.4, wide));
                    float onRoad = step(ax, road - 0.006);
                    float2 weight = float2(1.0 - onRoad, 1.0 - 0.75 * onRoad);
                    float strand = saturate(dot(crisp, weight));
                    float haze = saturate(dot(halo, weight));

                    float pixel = max(fwidth(x), 1e-5);
                    float kerbAway = abs(ax - road) / pixel;
                    float kerb = 1.0 - saturate(kerbAway - 0.9);
                    float kerbHalo = exp(-kerbAway * 0.4) * (1.0 - smoothstep(0.012, 0.05, pixel));
                    float along = frac((z - _Flow.x) / 0.24);
                    float dashZ = smoothstep(0.0, 0.05, along) * (1.0 - smoothstep(0.42, 0.5, along));
                    float dash = (1.0 - saturate((ax - 0.007) / pixel + 0.5)) * dashZ;
                    float dashHalo = exp(-ax / pixel * 0.45) * dashZ * (1.0 - smoothstep(0.012, 0.05, pixel));

                    // The faces between the lines: a tinted veil that brightens up the mountains.
                    float faceCover = 0.3 + 0.34 * saturate(height * 1.6) + 0.3 * ring;
                    float3 face = hue * (0.05 + 0.34 * height * height + 0.2 * beat) + hot * (0.9 * shock * (0.5 + faceCover));
                    // The sun shines back off the road.
                    face += onRoad * _SunLow.rgb * (0.3 + 0.4 * bass) * smoothstep(0.3, 1.0, far) * exp(-x * x * 70.0);

                    float3 c = face + hot * strand * 0.95 + glow * haze * 0.5;
                    float a = max(faceCover, strand * 0.9);
                    c += _Near.rgb * (kerb * (1.15 + beat + 1.2 * shock) + kerbHalo * (0.45 + 0.4 * bass + shock));
                    c += _SunHigh.rgb * (dash * (1.15 + beat + shock) + dashHalo * (0.4 + 0.3 * bass));
                    a = max(a, max(kerb, dash) * 0.9);

                    // Out of sight before the last row, whose edge steps back every time a row is pushed, and
                    // dissolving into the dark toward both sides rather than ending in a line.
                    float fade = smoothstep(0.0, 0.07, far) * (1.0 - smoothstep(0.78, 0.985, far));
                    fade *= 1.0 - smoothstep(0.7, 1.0, ax / _Land.x);
                    return half4(XrToneMap(c) * fade, a * fade);
                }

                if (layer < 1.5)
                {
                    float2 uv = i.grid.xy;
                    float r = length(uv);
                    float aa = max(fwidth(r), 1e-4);
                    float disc = 1.0 - smoothstep(1.0 - aa, 1.0 + aa, r);
                    float y = saturate(uv.y);

                    // Stripes cut into the lower part drift slowly down.
                    float bands = y * 11.0 + _Flow.w;
                    float soft = max(fwidth(y * 11.0), 1e-4);
                    float gap = lerp(0.58, 0.0, saturate(y / 0.6));
                    float stripe = saturate((frac(bands) - gap) / soft + 0.5) * saturate((1.0 - frac(bands)) / soft + 0.5);
                    disc *= gap > 0.02 ? stripe : 1.0;

                    float3 c = lerp(_SunLow.rgb, _SunHigh.rgb, smoothstep(0.05, 0.75, y)) * (1.0 + 0.3 * bass);
                    float outside = smoothstep(1.0 - aa, 1.0 + aa, r);
                    float halo = saturate((exp(-max(r - 1.0, 0.0) * 3.4) - SUN_HALO_END) * SUN_HALO_SCALE) * outside * (0.4 + 0.7 * bass);
                    float corona = saturate((exp(-r * 1.1) - SUN_CORONA_END) * SUN_CORONA_SCALE) * (0.1 + 0.12 * bass);
                    float3 warm = lerp(_SunLow.rgb, _SunHigh.rgb, 0.5);
                    float3 light = c * disc + warm * halo + lerp(warm, _Sky.rgb, 0.6) * corona;
                    return half4(XrToneMap(light), disc * 0.8);
                }

                if (layer < 2.5)
                {
                    float across = i.grid.y;
                    float ends = 1.0 - smoothstep(0.6, 1.0, abs(i.grid.x));
                    float a = (exp(-across * across * 6.0) * 0.8 + exp(-across * across * 90.0) * 0.5) * i.color.a * ends;
                    return half4(XrToneMap(i.color.rgb) * a, a * 0.5);
                }

                if (layer < 3.5)
                {
                    // A soft strip: a bright core with a glow around it, fading into the horizon at both ends.
                    float d = abs(i.grid.x) * i.data.x;
                    float core = exp(-d * d / (i.data.y * i.data.y));
                    float glow = exp(-d / (i.data.y * 4.0));
                    float ends = smoothstep(0.02, 0.35, i.grid.y);
                    float a = (core * 0.9 + glow * 0.3) * i.color.a * ends;
                    return half4(XrToneMap(i.color.rgb * (0.75 + 0.5 * core)) * a, a * 0.4);
                }

                float r2 = dot(i.grid.xy, i.grid.xy);
                float glint = i.grid.z;
                float spark = exp(-abs(i.grid.x) * 16.0) * exp(-abs(i.grid.y) * 2.0) + exp(-abs(i.grid.y) * 16.0) * exp(-abs(i.grid.x) * 2.0);
                float star = (exp(-r2 * 9.0) + exp(-r2 * 2.0) * 0.15 + spark * 0.5 * glint) * saturate((1.0 - r2) * 3.0) * i.color.a;
                return half4(XrToneMap(i.color.rgb) * star, star * 0.6);
            }
            ENDCG
        }
    }
}
