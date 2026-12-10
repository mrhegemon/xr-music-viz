#ifndef XR_TONANDI_INCLUDED
#define XR_TONANDI_INCLUDED

// Shared by the Tonandi creature shaders: the palette ramp, camera-facing strands and dots, and the
// fragment shader that draws both as light. Output is premultiplied: Blend One OneMinusSrcAlpha, so
// alpha says how much of what is behind a strand is hidden (it keeps them readable on passthrough).

#include "UnityCG.cginc"
#include "XrCommon.cginc"

#ifndef TN_PROJECTION_Y
#define TN_PROJECTION_Y abs(UNITY_MATRIX_P._m11)
#endif

struct TnAttributes
{
    float4 vertex : POSITION;
    float3 normal : NORMAL;
    float4 uv0 : TEXCOORD0;
    float4 uv1 : TEXCOORD1;
    float4 uv2 : TEXCOORD2;
    float4 uv3 : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct TnVaryings
{
    float4 pos : SV_POSITION;
    float4 color : TEXCOORD0; // rgb: light added (may exceed 1), a: how much of what is behind it hides
    float4 shape : TEXCOORD1; // xy: across a strand or a dot's corner, z: 0 strand 1 dot, w: core boost
    UNITY_VERTEX_OUTPUT_STEREO
};

float4 _Ramp[12];

float3 TnRamp(float t)
{
    float x = saturate(t) * 11.0;
    float low = min(floor(x), 10.0);
    int i = (int)low;
    return lerp(_Ramp[i].rgb, _Ramp[i + 1].rgb, x - low);
}

float TnHash(float n)
{
    return frac(sin(n) * 43758.5453);
}

float3 TnToWorld(float3 p)
{
    return mul(unity_ObjectToWorld, float4(p, 1.0)).xyz;
}

float TnScale()
{
    return length(mul(unity_ObjectToWorld, float4(1.0, 0.0, 0.0, 0.0)).xyz);
}

// Half the world width of the thinnest strand worth drawing at this distance. Thinner ones are widened
// to it and dimmed to match, so they never break into crawling dashes.
float TnPixel(float range)
{
    return range * 1.4 / (TN_PROJECTION_Y * _ScreenParams.y);
}

// A strand of half-width r (object units) through c along tangent, turned to face the camera.
float4 TnStrand(float3 c, float3 tangent, float side, float r, out float cover)
{
    float3 wp = TnToWorld(c);
    float3 wt = mul(unity_ObjectToWorld, float4(tangent, 0.0)).xyz;
    float3 toCamera = _WorldSpaceCameraPos - wp;
    float3 across = cross(wt, toCamera);
    float len = length(across);
    across = len > 1e-9 ? across / len : float3(0.0, 0.0, 0.0);
    float width = r * TnScale();
    float wide = max(width, TnPixel(length(toCamera)));
    cover = width / max(wide, 1e-6);
    return mul(UNITY_MATRIX_VP, float4(wp + across * (side * wide), 1.0));
}

// A round dot of radius r (object units) at c that faces the camera.
float4 TnDot(float3 c, float2 corner, float r, out float cover)
{
    float3 wp = TnToWorld(c);
    float3 toCamera = _WorldSpaceCameraPos - wp;
    float range = length(toCamera);
    float3 forward = toCamera / max(range, 1e-5);
    float3 right = normalize(cross(forward, float3(0.0, 1.0, 0.0)) + float3(1e-4, 0.0, 0.0));
    float3 up = cross(right, forward);
    float width = r * TnScale();
    float wide = max(width, TnPixel(range) * 1.3);
    float k = width / max(wide, 1e-6);
    cover = k * k;
    return mul(UNITY_MATRIX_VP, float4(wp + (right * corner.x + up * corner.y) * wide, 1.0));
}

float4 TnFrag(TnVaryings i) : SV_Target
{
    float body;
    float core;
    if (i.shape.z < 0.5)
    {
        float x = saturate(abs(i.shape.x));
        body = saturate((1.0 - x * x) * 1.25);
        core = exp(-x * x * 9.0);
    }
    else
    {
        float r2 = dot(i.shape.xy, i.shape.xy);
        float k = saturate(1.0 - r2);
        body = k * k;
        core = exp(-r2 * 16.0);
    }
    float3 light = i.color.rgb * (body + core * i.shape.w);
    return float4(XrToneMap(light), saturate(i.color.a) * body);
}

#endif
