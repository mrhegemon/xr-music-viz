// Spectrogram Canopy: a shallow dome of light cells. Frequency runs round it (bass at the bottom, mirrored
// up both sides to the treble at the top) and time flows from the crown to the rim.
// vertex = (angle, 0, layer: 0 cell, 1 frame, 2 kick ring, 3 crown lamp).
// uv0: cell (corner x, corner y, column, ring) | frame (side, radius, is a ring, 0)
//      | kick (side, 0, slot, 0) | lamp (corner x, corner y, 0, 0).
// Premultiplied light: quiet cells are nearly clear, so passthrough shows between them.
Shader "XrMusicViz/SpectrogramCanopy"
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

            #define CANOPY_COLUMNS 32   // frequency columns of the history: one half of the dome
            #define CANOPY_SPOKES 64    // cells round the dome
            #define CANOPY_KICKS 6

            sampler2D _History;                 // x: frequency, y: age. r: level, b: onset
            float4 _Dome;                       // inner radius, outer radius, depth, rings
            float4 _Clock;                      // phase between rows, time, idle amount, loudness
            float4 _Light;                      // crown glow, frame glow, unused, unused
            float4 _Kick[CANOPY_KICKS];         // radius, strength, half width, 0
            float4 _Hue[CANOPY_COLUMNS];
            float4 _FrameColor;
            float4 _KickColor;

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
                float4 shape : TEXCOORD1;       // cell: local x, y, half width, half height (metres)
                float layer : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // The dome is a paraboloid seen from inside: its crown is away from the viewer.
            float3 CanopyPoint(float angle, float r, out float3 radial, out float3 around)
            {
                float s, c;
                sincos(angle, s, c);
                float k = r / _Dome.y;
                radial = normalize(float3(c, s, -2.0 * _Dome.z * k / _Dome.y));
                around = float3(-s, c, 0);
                return float3(c * r, s * r, _Dome.z * (0.5 - k * k));
            }

            // Light of the kick rings passing a given radius.
            float CanopyKickAt(float r)
            {
                float sum = 0.0;
                for (int n = 0; n < CANOPY_KICKS; n++)
                {
                    float q = (r - _Kick[n].x) / 0.05;
                    sum += _Kick[n].y * exp(-q * q);
                }
                return sum;
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float angle = v.vertex.x;
                float layer = v.vertex.z;
                float inner = _Dome.x;
                float outer = _Dome.y;
                float3 radial, around;
                float3 p = 0;
                float4 color = 0;
                float4 shape = 0;

                if (layer < 0.5)
                {
                    float column = v.a.z;
                    float ring = v.a.w;
                    float4 past = tex2Dlod(_History, float4((column + 0.5) / CANOPY_COLUMNS, (ring + 0.5) / _Dome.w, 0, 0));
                    float x = (ring + _Clock.x) / _Dome.w;
                    float r = lerp(inner, outer, x);

                    // Silence: a slow three-armed swirl of light drifts out from the crown.
                    float swirl = saturate(0.5 + 0.5 * sin(angle * 3.0 + x * 9.0 - _Clock.y * 1.1));
                    swirl *= swirl;
                    swirl *= swirl;
                    float level = max(past.r, _Clock.z * (0.1 + 0.4 * swirl));

                    float size = 0.5 + 0.5 * sqrt(level);
                    float2 extent = float2(r * (UNITY_PI / CANOPY_SPOKES) * 0.82, (outer - inner) / _Dome.w * 0.4) * size;
                    extent = max(extent, 0.0035);
                    float2 reach = extent + 0.007;
                    float2 local = v.a.xy * reach;
                    p = CanopyPoint(angle, r, radial, around);
                    p += cross(around, radial) * (0.07 * level);   // loud cells stand proud of the dome
                    p += around * local.x + radial * local.y;

                    float3 hue = _Hue[(int)column].rgb;
                    float kick = CanopyKickAt(r);
                    color.rgb = hue * (0.3 + 0.95 * level + 0.7 * kick);
                    color.rgb += past.b * 0.45 + saturate(level - 0.82) * 0.9;
                    float fade = 1.0 - smoothstep(0.74, 1.0, x);
                    color.a = saturate(0.24 + 0.8 * level + 0.25 * kick) * fade;
                    shape = float4(local, extent);
                }
                else if (layer < 1.5)
                {
                    float side = v.a.x;
                    float r = v.a.y;
                    p = CanopyPoint(angle, r, radial, around);
                    p -= cross(around, radial) * 0.008;
                    p += (v.a.z > 0.5 ? radial : around) * (side * (v.a.z > 0.5 ? 0.007 : 0.0042));
                    float kick = CanopyKickAt(r);
                    color.rgb = _FrameColor.rgb * (0.55 + _Light.y + 1.4 * kick);
                    color.a = saturate(0.2 + 0.2 * _Light.y + 0.5 * kick + v.a.z * 0.22);
                    if (v.a.z < 0.5) color.a *= 1.0 - 0.45 * smoothstep(0.3, 0.9, 1.0 - r / outer);
                    shape.x = side;
                }
                else if (layer < 2.5)
                {
                    float side = v.a.x;
                    float4 kick = _Kick[(int)v.a.z];
                    p = CanopyPoint(angle, max(kick.x, inner), radial, around);
                    p += cross(around, radial) * 0.055;
                    p += radial * (side * (kick.y > 0.002 ? kick.z : 0.0));
                    color.rgb = _KickColor.rgb * 1.5;
                    color.a = saturate(kick.y);
                    shape.x = side;
                }
                else
                {
                    p = float3(v.a.xy * (inner * 1.7), _Dome.z * 0.5 - 0.03);
                    color.rgb = _KickColor.rgb;
                    color.a = _Light.x;
                    shape.xy = v.a.xy;
                }

                o.pos = UnityObjectToClipPos(float4(p, 1));
                o.color = color;
                o.shape = shape;
                o.layer = layer;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                half a;
                half3 c = i.color.rgb;
                if (i.layer < 0.5)
                {
                    // A rounded tile with a crisp edge and a little light spilling past it.
                    float2 extent = i.shape.zw;
                    float corner = min(extent.x, extent.y) * 0.7;
                    float2 q = abs(i.shape.xy) - extent + corner;
                    float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - corner;
                    float body = saturate(0.5 - d / max(fwidth(d), 1e-5));
                    float spill = exp(-max(d, 0.0) * 480.0) * (1.0 - body) * 0.35;
                    a = saturate(i.color.a) * (body + spill);
                }
                else if (i.layer < 2.5)
                {
                    float x = i.shape.x;
                    float profile = saturate(1.0 - x * x);
                    a = saturate(i.color.a) * profile;
                    c += profile * profile * 0.15;
                }
                else
                {
                    float r2 = dot(i.shape.xy, i.shape.xy);
                    float ring = (sqrt(r2) - 0.6) * 16.0;
                    float glow = exp(-r2 * 24.0) + exp(-r2 * 4.0) * 0.4 + exp(-ring * ring) * 0.45;
                    a = saturate(glow * i.color.a) * saturate((1.0 - r2) * 3.0);
                    c = c * 1.5 + exp(-r2 * 26.0) * 1.1;
                }

                return half4(XrToneMap(c) * a, a * 0.75);
            }
            ENDCG
        }
    }
}
