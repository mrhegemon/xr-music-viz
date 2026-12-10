// Crystal Drops: every drop and bead of the chandelier in one mesh, hung and swung on the GPU.
// vertex/normal = unit drop or bead (flat facets), tangent = (barycentric, facet tone),
// uv0 = (hanger, fraction down it or second hanger, width, height), uv1 = (rest position of draped beads, seed),
// uv2 = (kind 0 drop, 1 strung bead, 2 draped bead; place along its garland; turn round the ring; edge light).
// Opaque cut glass: bright and dark facets, glints and flecks of the palette's other colours as it turns,
// and lit edges, with the edges of the far side showing faintly through (a second, additive pass over the back faces).
Shader "XrMusicViz/CrystalDrops"
{
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "IgnoreProjector"="True" "DisableBatching"="True" }

        CGINCLUDE
        #include "UnityCG.cginc"
        #include "XrCommon.cginc"

        #define CRYSTAL_SLOTS 40

        float4 _Hang[CRYSTAL_SLOTS];   // xyz: where the strand hangs from, w: its length now
        float4 _Down[CRYSTAL_SLOTS];   // xyz: the way it hangs now, w: brightness
        float4 _Tint[CRYSTAL_SLOTS];   // rgb: linear colour, a: flash of a pluck
        float4 _Spin;                  // x: turn of the drops, y: time, z: sin and w: cos of the turn of the whole chandelier
        float4 _Run;                   // x: head of the light running round the ring, y: its strength
        float4 _FireA;
        float4 _FireB;

        struct appdata
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float4 tangent : TANGENT;
            float4 a : TEXCOORD0;
            float4 b : TEXCOORD1;
            float4 c : TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct v2f
        {
            float4 pos : SV_POSITION;
            float4 light : TEXCOORD0;  // rgb: the facet, a: how bright its edges are
            float3 edge : TEXCOORD1;
            float3 bary : TEXCOORD2;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        // The chandelier turns here, not on its transform, so its bounds stay snug.
        float3 Yawed(float3 p)
        {
            return float3(p.x * _Spin.w + p.z * _Spin.z, p.y, p.z * _Spin.w - p.x * _Spin.z);
        }

        v2f vert (appdata v)
        {
            v2f o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_OUTPUT(v2f, o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

            float kind = v.c.x;
            int first = (int)(v.a.x + 0.5);
            float3 centre;
            float3 down;
            float3 tint;
            float glow;
            float flash;
            if (kind < 1.5)
            {
                float4 hang = _Hang[first];
                float4 dir = _Down[first];
                float4 paint = _Tint[first];
                down = dir.xyz;
                centre = hang.xyz + down * (hang.w * v.a.y);
                glow = dir.w;
                tint = paint.rgb;
                flash = paint.a;
            }
            else
            {
                int second = (int)(v.a.y + 0.5);
                float along = v.c.y;
                down = float3(0, -1, 0);
                centre = v.b.xyz;
                centre.x += 0.004 * sin(_Spin.y * 1.3 + v.b.w * 6.283);
                centre.z += 0.004 * sin(_Spin.y * 1.1 + v.b.w * 11.0);
                glow = lerp(_Down[first].w, _Down[second].w, along);
                tint = lerp(_Tint[first].rgb, _Tint[second].rgb, along);
                flash = lerp(_Tint[first].a, _Tint[second].a, along);
                float away = frac(v.c.z - _Run.x + 0.5) - 0.5;
                glow += _Run.y * exp(-away * away * 220.0);
            }

            // The drop hangs along its strand and turns slowly about it.
            float3 up = -down;
            float3 side = normalize(cross(up, float3(0, 0, 1)));
            float3 front = cross(side, up);
            float turnSin, turnCos;
            sincos(_Spin.x * (0.5 + 0.9 * v.b.w) + v.b.w * 6.283, turnSin, turnCos);
            float3 size = float3(v.a.z, v.a.w, v.a.z);
            float3 p = v.vertex.xyz * size;
            float3 n = v.normal / size;
            p.xz = float2(p.x * turnCos - p.z * turnSin, p.x * turnSin + p.z * turnCos);
            n.xz = float2(n.x * turnCos - n.z * turnSin, n.x * turnSin + n.z * turnCos);
            float3 objectPos = Yawed(centre + side * p.x + up * p.y + front * p.z);
            float3 objectNormal = Yawed(side * n.x + up * n.y + front * n.z);

            float3 world = mul(unity_ObjectToWorld, float4(objectPos, 1)).xyz;
            float3 worldNormal = UnityObjectToWorldNormal(objectNormal);
            float3 view = normalize(_WorldSpaceCameraPos - world);
            float ndv = saturate(dot(worldNormal, view));
            float3 viewNormal = mul((float3x3)UNITY_MATRIX_V, worldNormal);
            // Lights fixed to the viewer, so facets flash as the drops and the whole crown turn.
            float3 bounce = mul((float3x3)UNITY_MATRIX_V, reflect(-view, worldNormal));

            float facet = v.tangent.w;
            float key = saturate(dot(viewNormal, float3(-0.42, 0.56, 0.71)));
            float glint = pow(saturate(dot(bounce, float3(0.30, 0.81, 0.50))), 18.0)
                        + pow(saturate(dot(bounce, float3(-0.81, 0.08, 0.58))), 28.0)
                        + pow(saturate(dot(bounce, float3(0.56, -0.47, 0.68))), 28.0);
            float3 fire = lerp(_FireA.rgb, _FireB.rgb, frac(facet * 3.7 + bounce.x * 0.9 + bounce.y * 0.6));
            float fireLobe = pow(saturate(dot(bounce, float3(-0.28, -0.62, 0.73))), 3.0);

            float3 light = tint * (0.05 + 0.26 * key + 0.62 * facet * facet) * glow;
            light += fire * (fireLobe * 0.55 + 0.34 * step(0.74, facet)) * glow;
            light += tint * ndv * ndv * 0.14 * glow;
            light += (tint * 0.8 + 0.2) * pow(1.0 - ndv, 3.0) * (0.3 + 0.45 * glow);
            light += (tint * 0.25 + 0.75) * glint * (0.35 + 0.55 * glow);
            light += (tint + 0.15) * flash * 0.45;

            // Depth: the drops on the far side of the chandelier are dimmer than the ones in front, so the tiers
            // do not flatten into a picture.
            float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
            float3 hub = mul(unity_ObjectToWorld, float4(0, 0.1, 0, 1)).xyz;
            float3 ahead = _WorldSpaceCameraPos - hub;
            float facing = dot(world - hub, ahead * rsqrt(max(dot(ahead, ahead), 1e-6)));
            float nearness = lerp(0.6, 1.22, saturate(0.5 + 0.5 * facing / max(0.95 * scale, 1e-4)));

            o.pos = UnityWorldToClipPos(world);
            o.light = float4(light * nearness, v.c.w);
            o.edge = (tint * 0.65 + 0.35) * (0.2 + 0.6 * glow + 0.5 * flash) * nearness;
            o.bary = v.tangent.xyz;
            return o;
        }

        half4 frag (v2f i) : SV_Target
        {
            float3 width = max(fwidth(i.bary), 0.0001);
            float3 inside = smoothstep(float3(0, 0, 0), width * 1.6, i.bary);
            float rim = 1.0 - min(inside.x, min(inside.y, inside.z));
            float3 light = i.light.rgb + i.edge * (rim * i.light.a);
            return half4(XrToneMap(light), 1);
        }

        // The far side of a drop, seen through the near side: only its edges and a faint wash of its colour.
        half4 fragBack (v2f i) : SV_Target
        {
            float3 width = max(fwidth(i.bary), 0.0001);
            float3 inside = smoothstep(float3(0, 0, 0), width * 1.6, i.bary);
            float rim = 1.0 - min(inside.x, min(inside.y, inside.z));
            float3 light = i.edge * (rim * i.light.a * 0.55) + i.light.rgb * 0.05;
            return half4(XrToneMap(light), 1);
        }
        ENDCG

        // The glass: opaque, so it writes the depth the pass below tests against.
        Pass
        {
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            ENDCG
        }

        // The back faces, added over the glass wherever they lie behind it: the drops read as cut crystal
        // with depth to it, not as painted shapes.
        Pass
        {
            Cull Front
            Blend One One
            ZWrite Off
            ZTest Greater
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBack
            #pragma target 3.0
            #pragma multi_compile_instancing
            ENDCG
        }
    }
}
