// Phosphor Glass: the dark tube behind the Phosphor Scope. One static mesh, one draw call, drawn just before the lines.
// vertex = (x, y on the glass in metres, z = how far behind the front glass)
// uv0    = (x and y in graticule units, kind, depth or reach 0..1). Kinds: 0 the face at the back, 1 a wall, 2 the aura outside the rim.
// It is a smoked glass: a faint tint that takes some of the light behind it (never more than about half, so a
// passthrough room still shows through), a haze of phosphor light that follows the trace and the rose, the rings a
// kick sends across the glass, a sheen that slides as the viewer moves, and a glow around the rim.
// Premultiplied blend, like the rest of the app: alpha is the share of what is behind that is hidden, colour is added light.
Shader "XrMusicViz/PhosphorGlass"
{
    Properties
    {
        _Strength ("Strength", Range(0, 2)) = 1
    }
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

            float _Strength;
            float4 _Screen;    // half width and half height of the graticule, barrel, bulge
            float4 _Haze;      // light of the haze behind the trace and behind the rose, the trace's baseline y, the rose's centre y
            float4 _Tint;      // how much of the light behind the face it hides in the middle and at the edge, the same for the walls, light of the aura
            float4 _HazeCol;   // light colours (linear), from the palette
            float4 _RimCol;
            float4 _WaveCol;
            float4 _Wave[4];   // kick rings: radius (m) and light
            float4 _WaveC;     // centre of the rings, and two squared widths: the thin ring and its halo
            float4 _Sheen;     // strength of the sheen, how far it follows the viewer

            struct appdata
            {
                float4 vertex : POSITION;
                float4 uv0 : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;      // graticule units, kind, depth or reach
                float4 front : TEXCOORD1;   // where the line from the eye meets the front glass (metres), and that place relative to the eye
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Flat glass to curved, as for the lines: the corners are drawn in a little, and the edges fall away.
            float3 Glass (float2 p, float depth)
            {
                float2 n = p / _Screen.xy;
                float2 q = float2(p.x * (1.0 - _Screen.z * n.y * n.y), p.y * (1.0 - _Screen.z * n.x * n.x));
                return float3(q, depth + _Screen.w * dot(n, n));
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 local = Glass(v.vertex.xy, v.vertex.z);
                float3 world = mul(unity_ObjectToWorld, float4(local, 1.0)).xyz;
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                o.uv = v.uv0;

                // Where the line from the eye through this point meets the front glass. The kick rings and the sheen belong to
                // the front glass, so they are drawn at that place: the rings then line up with the lit graticule, and a
                // reflection stays where it is relative to the eye, which makes it slide over the glass when the head moves.
                float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).xyz;
                float ahead = max(-eye.z, 0.3);
                float share = ahead / (ahead + max(local.z, 0.0));
                float2 onFront = eye.xy + (v.vertex.xy - eye.xy) * share;
                o.front = float4(onFront, (onFront - eye.xy * _Sheen.y));
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float kind = i.uv.z;
                float2 uv = i.uv.xy;
                float3 rgb = float3(0.0, 0.0, 0.0);
                float alpha = 0.0;

                if (kind < 0.5)
                {
                    // The face: a tint, a faint glow of its own, a haze round the trace and the rose, rings and a sheen.
                    float2 p = uv * _Screen.xy;
                    float r = length(uv);
                    float edge = smoothstep(0.30, 1.12, r);
                    float tint = lerp(_Tint.x, _Tint.y, edge);

                    float rise = (p.y - _Haze.z) / 0.30;
                    float band = exp(-rise * rise) * (1.0 - smoothstep(0.55, 1.04, abs(uv.x)));
                    float2 q = p - float2(0.0, _Haze.w);
                    float halo = exp(-dot(q, q) / 0.20);
                    float3 light = _HazeCol.rgb * (_Haze.x * band + _Haze.y * halo + 0.012 * (1.0 - edge));

                    // The rings a kick sends out, on the front glass.
                    float d = length(i.front.xy - _WaveC.xy);
                    float rings = 0.0;
                    [unroll]
                    for (int k = 0; k < 4; k++)
                    {
                        float e = d - _Wave[k].x;
                        rings += _Wave[k].y * (exp(-e * e / _WaveC.z) + 0.30 * exp(-e * e / _WaveC.w));
                    }

                    light += _WaveCol.rgb * (rings * 0.34 * (1.0 - 0.5 * edge));

                    // Two bands of reflected light, a broad one and a thin one, slanting across the upper left.
                    float along = dot(i.front.zw, float2(0.62, -0.78));
                    float wide = (along + 0.30) / 0.34;
                    float thin = (along + 0.64) / 0.045;
                    float sheen = _Sheen.x * (0.6 * exp(-wide * wide) + 1.5 * exp(-thin * thin)) * (1.0 - smoothstep(0.55, 1.1, r));
                    light += lerp(float3(1.0, 1.0, 1.0), _RimCol.rgb, 0.45) * sheen;

                    float3 smoke = _HazeCol.rgb * 0.06;
                    rgb = smoke * tint + light;
                    alpha = tint;
                }
                else if (kind < 1.5)
                {
                    // A wall: lit where it meets the rim, dark and tinted at the back.
                    float depth = saturate(i.uv.w);
                    float near = 1.0 - depth;
                    float lit = 0.088 * near * near + 0.012;
                    float tint = _Tint.z * (0.35 + 0.65 * depth);
                    float3 smoke = _HazeCol.rgb * 0.06;
                    rgb = smoke * tint + _RimCol.rgb * (lit * (0.7 + 3.0 * _Tint.w));
                    alpha = tint;
                }
                else
                {
                    // The aura: light the bezel throws outward, fading to nothing.
                    float reach = saturate(i.uv.w);
                    float fall = (1.0 - reach) * (1.0 - reach) * exp(-reach * 2.2);
                    rgb = _RimCol.rgb * (_Tint.w * fall);
                    alpha = 0.0;
                }

                return half4((half3)(rgb * _Strength), (half)saturate(alpha));
            }
            ENDCG
        }
    }
}
