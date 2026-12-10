// The Spiral Galaxy's gas and dust: one flat disc that turns with the spiral pattern, rises with the spectrum
// and the bass rings, and reads a baked map. One texture read per pixel, a single layer deep.
// _HazeTex  r gas along the arms, g knots, b dust lanes (they hide light), a the smooth glow of the old disc
Shader "XrMusicViz/SpiralGalaxyHaze"
{
    Properties
    {
        _HazeTex ("Arm map", 2D) = "black" {}
        _ColorCore ("Core", Color) = (1, 0.9, 0.75, 1)
        _ColorInner ("Inner arms", Color) = (0.55, 0.8, 1, 1)
        _ColorMid ("Outer arms", Color) = (0.45, 0.5, 1, 1)
        _ColorRim ("Rim", Color) = (0.7, 0.3, 0.9, 1)
        _ColorAccent ("Gas knots", Color) = (1, 0.35, 0.65, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+4" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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

            sampler2D _HazeTex;
            float _HazeRadius;  // half the width of the map, metres

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 gas : TEXCOORD1;
                half3 knots : TEXCOORD2;
                half3 glow : TEXCOORD3;
                half3 ring : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float2 p = v.vertex.xz;
                float radius = length(p);
                float level = GalaxyLevel(radius);
                float loud = level * level;
                float wave = GalaxyWave(radius);
                float reach = 0.45 + 0.55 * smoothstep(0.1, 0.7, radius);
                float3 local = float3(p.x, loud * reach * _LiftHeight * 0.35 + wave * 0.055, p.y);
                o.pos = UnityObjectToClipPos(float4(local, 1.0));

                // The map is drawn in the pattern's own frame, so turn the lookup back by the pattern angle.
                float s;
                float c;
                sincos(_Pattern, s, c);
                float2 turned = float2(p.x * c + p.y * s, p.y * c - p.x * s);
                o.uv = turned / (2.0 * _HazeRadius) + 0.5;

                half3 ramp = GalaxyRamp(saturate(radius / 1.35));
                float edge = saturate((_HazeRadius - radius) * 3.0);
                o.gas = ramp * edge * (0.075 + 0.11 * loud + 0.05 * _Drive.y + 0.11 * wave);
                o.knots = _ColorAccent.rgb * edge * (0.05 + 0.13 * _Drive.y + 0.16 * _Drive.z + 0.1 * level);
                o.glow = lerp(_ColorCore.rgb, ramp, 0.3) * edge * (0.13 + 0.08 * _Drive.x);
                // The ring lights empty space too, so it fades early or it would draw the disc's edge as a plate.
                o.ring = lerp(ramp, half3(1, 1, 1), 0.3) * (1.0 - smoothstep(0.9, 1.4, radius)) * wave * 0.17;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                half4 map = tex2D(_HazeTex, i.uv);
                half lane = 1.0 - 0.85 * map.b;
                half3 light = (i.gas * map.r + i.knots * map.g + i.glow * map.a) * lane + i.ring * (0.55 + map.r);

                // The blend adds rgb * alpha, so this still adds exactly 'light'. The alpha is what it hides of
                // passthrough: a veil about twice as strong as the glow, so the galaxy holds up in a bright room.
                half top = max(light.r, max(light.g, light.b));
                half cover = saturate(top * 2.2);
                return half4(light / max(cover, 0.0001), cover);
            }
            ENDCG
        }
    }
}
