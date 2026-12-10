Shader "XrMusicViz/WireTerrain"
{
    Properties
    {
        [NoScaleOffset] _Heights ("Heights", 2D) = "black" {}
        _Level ("Brightness", Range(0, 1)) = 1
    }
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

            // Parts (uv0.w): 0 ridge, 1 skirt under a ridge, 2 line running away, 3 treble glint.
            // uv0.z = row (age order), uv1 = (column, column / 63, seed).
            sampler2D _Heights; // 64 across x 52 rows, row 0 = now
            float _Level;
            float4 _Clock;      // time
            float4 _Audio;      // bass, mid, treble, treble hit
            float4 _Grid;       // scroll between rows, span x, span z, floor
            float4 _Flash[13];  // kick light carried by each row
            float4 _Hand[2];    // x, z, lift

            float Height(float column, float row)
            {
                return tex2Dlod(_Heights, float4((column + 0.5) / 64.0, (row + 0.5) / 52.0, 0.0, 0.0)).r;
            }

            float Lift(float2 p)
            {
                float lift = 0.0;
                for (int h = 0; h < 2; h++)
                {
                    if (_Hand[h].z <= 0.0) continue;
                    float fall = saturate(1.0 - length(p - _Hand[h].xy) / 0.9);
                    lift += fall * fall * _Hand[h].z;
                }
                return lift;
            }

            float3 Point(float column, float row)
            {
                float x = (column / 63.0 - 0.5) * _Grid.y;
                float z = -0.5 * _Grid.z + (row + _Grid.x) * (_Grid.z / 52.0);
                return float3(x, _Grid.w + Height(column, row) + Lift(float2(x, z)), z);
            }

            TnVaryings vert(TnAttributes v)
            {
                TnVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(TnVaryings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                int part = (int)(v.uv0.w + 0.5);
                float row = v.uv0.z;
                float column = v.uv1.x;
                float cover = 0.0;
                float3 white = float3(1.0, 1.0, 1.0);

                float3 p = Point(column, row);
                float level = saturate((p.y - _Grid.w) / 0.56);
                float3 hue = TnRamp(0.12 + 0.84 * level);
                int at = (int)(row + 0.5);
                int group = at / 4;
                float flash = _Flash[group][at - group * 4];
                float age = (row + _Grid.x) / 52.0;
                float fade = (1.0 - 0.86 * age * age) * smoothstep(0.0, 0.015, age + 0.004);
                // The columns at the sides fade, so the sheet has no hard edge.
                float edge = 1.0 - smoothstep(0.8, 1.0, abs(column / 31.5 - 1.0)) * 0.55;
                fade *= edge * _Level;

                if (part == 0)
                {
                    float3 a = Point(max(column - 1.0, 0.0), row);
                    float3 b = Point(min(column + 1.0, 63.0), row);
                    float3 colour = lerp(hue, white, saturate(flash * 0.6 + max(0.0, level - 0.78) * 2.2));
                    float light = (0.34 + 0.7 * level * level + 0.3 * level + 0.95 * flash) * fade;
                    o.pos = TnStrand(p, b - a, v.uv0.y, 0.0033 * (1.0 + 0.9 * flash + 0.5 * level), cover);
                    o.color = float4(colour * (light * cover), saturate(light) * 0.85 * cover);
                    o.shape = float4(v.uv0.y, 0.0, 0.0, 0.35);
                }
                else if (part == 1)
                {
                    float drop = min(p.y - _Grid.w, 0.11);
                    float low = v.uv0.y * 0.5 + 0.5;
                    float3 q = p - float3(0.0, drop * low, 0.0);
                    o.pos = mul(UNITY_MATRIX_VP, float4(TnToWorld(q), 1.0));
                    float dark = (1.0 - low) * saturate(fade * 1.2);
                    o.color = float4(hue * (0.09 * level + 0.1 * flash) * dark, 0.7 * dark);
                    o.shape = float4(0.0, 0.0, 0.0, 0.0);
                }
                else if (part == 2)
                {
                    float3 a = Point(column, max(row - 1.0, 0.0));
                    float3 b = Point(column, min(row + 1.0, 51.0));
                    float light = (0.07 + 0.3 * _Audio.y + 0.3 * level) * fade;
                    o.pos = TnStrand(p, b - a, v.uv0.y, 0.0017, cover);
                    o.color = float4(hue * (light * cover), saturate(light) * 0.5 * cover);
                    o.shape = float4(v.uv0.y, 0.0, 0.0, 0.2);
                }
                else
                {
                    float spark = _Audio.w * step(0.45, TnHash(v.uv1.z * 91.7));
                    float light = (0.12 * _Audio.z + 1.5 * spark) * fade;
                    o.pos = TnDot(p + float3(0.0, 0.006, 0.0), v.uv0.xy, 0.006 + 0.012 * spark, cover);
                    o.color = float4(lerp(hue, white, 0.6) * (light * cover), saturate(light) * 0.2 * cover);
                    o.shape = float4(v.uv0.xy, 1.0, 1.0);
                }

                return o;
            }
            ENDCG
        }
    }
}
