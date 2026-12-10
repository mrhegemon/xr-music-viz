// A floor of light: concentric rings or a square grid, fading with distance, with a ring that
// can run outward from the middle (used for bass hits). Additive, so passthrough stays visible.
Shader "XrMusicViz/Floor"
{
    Properties
    {
        _Color ("Color", Color) = (0.4, 0.5, 0.8, 1)
        _Grid ("Grid instead of rings", Range(0, 1)) = 0
        _Spacing ("Spacing", Float) = 0.6
        _Radius ("Fade radius", Float) = 5
        _Ripple ("Ripple radius", Float) = 0
        _Pulse ("Ripple strength", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent-50" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            half4 _Color;
            half _Grid;
            float _Spacing;
            float _Radius;
            float _Ripple;
            half _Pulse;

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 p : TEXCOORD0; float2 w : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 origin = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                o.p = world.xz - origin.xz;
                o.w = world.xz;   // the grid is fixed in the room, though the quad follows the viewer
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float d = length(i.p);
                float rq = d / _Spacing;
                float ring = 1 - saturate(abs(frac(rq - 0.5) - 0.5) / max(fwidth(rq), 1e-4));
                float2 gq = i.w / _Spacing;
                float2 g = abs(frac(gq - 0.5) - 0.5) / max(fwidth(gq), 1e-4);
                float grid = 1 - saturate(min(g.x, g.y));
                float lines = lerp(ring * step(0.5, rq), grid, _Grid);
                float wave = exp(-(d - _Ripple) * (d - _Ripple) * 18) * _Pulse;
                float fade = saturate(1 - d / _Radius);
                float a = (lines * 0.55 + wave * 0.8 + 0.06 * fade) * fade * fade;
                return half4(_Color.rgb, saturate(a * _Color.a));
            }
            ENDCG
        }
    }
}
