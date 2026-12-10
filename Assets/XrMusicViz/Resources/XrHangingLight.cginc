// Shared by XrPendulumCrown.shader and XrHelixGlow.shader. Both scenes draw all of their light (glowing strokes,
// halos, beads, sparks) from one static mesh and let the vertex shader move it from uniform arrays, so the CPU
// sends a few hundred floats a frame instead of rebuilding a mesh.
//
// A stroke is a ribbon that turns to face the viewer. It is never thinner than a few pixels on screen: a thinner
// one is widened and dimmed instead of breaking into dashes. A sprite is a camera-facing quad holding a bead, a
// halo or a spark. Colours are linear and may exceed 1; alpha is strength. The output is premultiplied, with
// coverage kept in alpha so the light still reads over passthrough.
#ifndef XR_HANGING_LIGHT_INCLUDED
#define XR_HANGING_LIGHT_INCLUDED

#include "XrCommon.cginc"

struct GlowAppdata
{
    float4 vertex : POSITION;   // where a stroke or sprite is anchored (a scene may replace it from its arrays)
    float3 normal : NORMAL;     // direction of a stroke, or anything else a scene wants
    float4 uv0 : TEXCOORD0;     // stroke: along, across (0 or 1), kind, index.  sprite: corner x, corner y, kind, index
    float4 uv1 : TEXCOORD1;     // stroke: half width, spline step.  sprite: unused
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct GlowV2F
{
    float4 pos : SV_POSITION;
    float4 col : TEXCOORD0;     // rgb: linear colour, a: strength
    float4 shape : TEXCOORD1;   // stroke: across 0..1, along, kind, core heat.  sprite: corner x, corner y, kind, body radius
    float4 aux : TEXCOORD2;     // stroke: colour of the light passing along it, mask.  sprite: hot, body opacity, halo, unused
    UNITY_VERTEX_OUTPUT_STEREO
};

// Brightness the way the scenes think of it, as a scale on the gamma-space colour.
float GlowGamma(float k)
{
    return pow(max(k, 0.0), 2.2);
}

float GlowBell(float offset, float width)
{
    float x = offset / width;
    return exp(-x * x);
}

float GlowScale()
{
    return length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
}

float4 GlowSpriteClip(float3 world, float2 corner01, float halfSize)
{
    float3 viewPos = mul(UNITY_MATRIX_V, float4(world, 1.0)).xyz;
    viewPos.xy += (corner01 * 2.0 - 1.0) * halfSize;
    return mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
}

// How far this point is behind the middle of the sculpture as the viewer sees it: -1 in front, 1 at the back.
float GlowBehind(float3 world, float3 middleWorld, float radiusWorld)
{
    float3 forward = -UNITY_MATRIX_V[2].xyz;
    return clamp(dot(world - middleWorld, forward) / max(radiusWorld, 1e-4), -1.0, 1.0);
}

// One edge of a stroke. `across` is -1 or 1. cover is below 1 when the stroke had to be widened.
float3 GlowRibbonPoint(float3 world, float3 tangentWorld, float halfWidth, float across, float leastPixels, out float cover)
{
    float3 toEye = _WorldSpaceCameraPos - world;
    float3 side = cross(tangentWorld, toEye);
    side *= rsqrt(max(dot(side, side), 1e-16));
    float pixel = 2.0 * length(toEye) / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
    float wide = max(halfWidth, pixel * leastPixels);
    cover = halfWidth / max(wide, 1e-6);
    return world + side * (across * wide);
}

float3 GlowCatmullRom(float3 p0, float3 p1, float3 p2, float3 p3, float s)
{
    float s2 = s * s;
    float s3 = s2 * s;
    return 0.5 * ((2.0 * p1) + (p2 - p0) * s + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * s2 + (3.0 * p1 - p0 - 3.0 * p2 + p3) * s3);
}

float3 GlowCatmullRomTangent(float3 p0, float3 p1, float3 p2, float3 p3, float s)
{
    float s2 = s * s;
    return 0.5 * ((p2 - p0) + 2.0 * (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * s + 3.0 * (3.0 * p1 - p0 - 3.0 * p2 + p3) * s2);
}

// A line of light: feathered sides, a hotter middle. col.a is its strength, heat the extra brightness of the
// core, occlude how much of what is behind it is hidden (0 is pure light).
half4 GlowStrokeFrag(float4 col, float across01, float heat, float occlude)
{
    float x = saturate(abs(across01 * 2.0 - 1.0));
    float body = saturate((1.0 - x * x) * 1.25);
    float core = exp(-x * x * 9.0) * heat;
    float a = saturate(col.a);
    return half4(XrToneMap(col.rgb * (body + core)) * a, a * body * occlude);
}

// A bead (rho > 0 and opacity > 0): a self-lit orb with a hot core and a soft rim, inside a bloom. Without a body
// (opacity 0) it is only the bloom, which starts at radius rho; a small hot centre can be added with `hot`.
// fw is fwidth(length(corner * 2 - 1)), taken by the caller outside any branch.
half4 GlowSpriteFrag(float4 col, float2 corner01, float rho, float hot, float opacity, float halo, float fw)
{
    float2 p = corner01 * 2.0 - 1.0;
    float r = length(p);
    float x = saturate((r - rho) / max(1.0 - rho, 1e-3));
    float bloom = halo * (0.6 * exp(-5.0 * x) + 0.2 * exp(-1.6 * x)) * saturate(1.0 - x * x);
    float3 rgb = col.rgb * bloom;
    float a = bloom * 0.3;

    if (opacity > 0.001)
    {
        float d = r / max(rho, 1e-3);
        float w = max(fw / max(rho, 1e-3), 1e-3);
        float m = saturate((1.0 - d) / w + 0.5);
        float nz = sqrt(saturate(1.0 - d * d));
        float edge = 1.0 - nz;
        float3 body = col.rgb * (0.5 + 0.9 * nz * nz) + col.rgb * (edge * edge * 0.35);
        float3 fire = lerp(col.rgb, float3(1.0, 1.0, 1.0), 0.7) * (1.0 + hot);
        body = lerp(body, fire, hot * nz * nz * nz);
        rgb = lerp(rgb, body, m * opacity);
        a = lerp(a, opacity, m);
    }
    else
    {
        float core = exp(-r * r * 24.0) * hot * halo;
        rgb += lerp(col.rgb, float3(1.0, 1.0, 1.0), 0.6) * core;
        a += core * 0.3;
    }

    return half4(XrToneMap(rgb), saturate(a));
}

#endif
