Shader "XrMusicViz/TonandiGrove"
{
    Properties
    {
        _Glow ("Lantern (palette, brightness, radius)", Vector) = (0.5, 0, 0.05, 0)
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

            // The grove's own light. Parts (uv0.w): 0 conductor ring (uv0.z = which of the last kicks),
            // 1 lantern: one small quad per renderer, its colour an instanced property.
            UNITY_INSTANCING_BUFFER_START(Lantern)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Glow)
            UNITY_INSTANCING_BUFFER_END(Lantern)
            float4 _Ring[4]; // radius, brightness

            TnVaryings vert(TnAttributes v)
            {
                TnVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(TnVaryings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float cover = 0.0;
                if (v.uv0.w < 0.5)
                {
                    int k = (int)(v.uv0.z + 0.5);
                    float radius = _Ring[k].x;
                    float light = _Ring[k].y;
                    float3 p = float3(v.vertex.x * radius, 0.0, v.vertex.z * radius);
                    o.pos = TnStrand(p, float3(-v.vertex.z, 0.0, v.vertex.x), v.uv0.y, 0.03, cover);
                    float3 hue = TnRamp(0.1 + 0.8 * saturate(radius / 4.0));
                    o.color = float4(hue * (light * cover), light * 0.3 * cover);
                    o.shape = float4(v.uv0.y, 0.0, 0.0, 0.6);
                    if (light <= 0.001) o.pos = float4(0.0, 0.0, 0.0, 1.0);
                }
                else
                {
                    float4 glow = UNITY_ACCESS_INSTANCED_PROP(Lantern, _Glow);
                    float3 hue = TnRamp(glow.x);
                    o.pos = TnDot(float3(0.0, 0.0, 0.0), v.uv0.xy, glow.z, cover);
                    o.color = float4(hue * (glow.y * cover), saturate(glow.y) * 0.3 * cover);
                    o.shape = float4(v.uv0.xy, 1.0, 1.5);
                }

                return o;
            }
            ENDCG
        }
    }
}
