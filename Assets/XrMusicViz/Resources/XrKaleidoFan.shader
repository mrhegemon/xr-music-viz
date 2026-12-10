// Coloured glass for the Kaleidoscope Fan visual. Every pane is authored once, in a thirty degree wedge, and
// the mesh holds twelve copies of it: uv0.y says which, and the vertex stage mirrors and turns each one into
// place. The fragment stage cuts the panes off at the two mirrors, so they join up with their reflections,
// and draws a bright lead line round each pane's own edge.
Shader "XrMusicViz/KaleidoFan"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One, One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "XrCommon.cginc"

            struct appdata
            {
                float4 vertex : POSITION;    // x, y in the wedge; z is depth
                float4 color : COLOR;        // rgb: glass colour, a: how solid the pane is
                float2 pane : TEXCOORD0;     // x: 0 on the pane's edge to 1 inside, y: which of the twelve copies
                float2 lead : TEXCOORD1;     // x: strength of the edge line
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float4 data : TEXCOORD1;     // wedge x, wedge y, edge distance, edge line strength
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float index = floor(v.pane.y + 0.5);
                float sector = floor(index * 0.5);
                float flip = 1.0 - 2.0 * (index - sector * 2.0);   // odd copies are reflections
                float s, c;
                sincos(sector * 1.04719755, s, c);
                float2 m = float2(v.vertex.x, v.vertex.y * flip);
                float4 local = float4(m.x * c - m.y * s, m.x * s + m.y * c, v.vertex.z, 1.0);
                o.pos = UnityObjectToClipPos(local);
                o.color = v.color;
                o.data = float4(v.vertex.xy, v.pane.x, v.lead.x);
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                // The derivative is taken before the clip so every pixel of a 2x2 block still takes part in it.
                float edge = i.data.z;
                float edgeWidth = max(fwidth(edge), 0.00001);
                // Keep what lies between the mirrors at 0 and 30 degrees.
                clip(min(i.data.y, 0.5 * i.data.x - 0.8660254 * i.data.y));
                float lead = saturate(2.0 - edge / edgeWidth);
                float glaze = 1.0 - saturate(edge * 2.5);
                float alpha = saturate(i.color.a * (0.65 + 0.7 * glaze) + lead * i.data.w);
                float3 rgb = XrToneMap(i.color.rgb * (1.0 + lead * 0.45));
                return float4(rgb, alpha);
            }
            ENDCG
        }
    }
}
