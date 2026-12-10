#ifndef XR_RESONANCE_ORB_FIELD_INCLUDED
#define XR_RESONANCE_ORB_FIELD_INCLUDED

// The shape of the Resonance Orb, shared by XrResonanceOrb.shader (the surface) and
// XrResonanceGlow.shader (the light around its outline), so the glow always hugs the body.

#include "XrCommon.cginc"

#define XR_ORB_SLOTS 32

float _OrbRadius;
float _NoiseScale;
float _Slots[XR_ORB_SLOTS];  // spectrum by latitude, 0 at the bottom pole
float4 _Shape;               // x: swell, y: ripple depth, z: droplet wobble, w: spectrum depth
float4 _Lobes;               // cos and sin of the three-lobe turn (xy) and the six-lobe turn (zw)
float _Petals;               // depth of the lobes the mids raise around the middle latitudes
float4x4 _FlowA;             // the ripple noise flows by turning the space it is read from
float4x4 _FlowB;
float4 _Waves[3];            // xyz: where a beat struck, w: how far its ring has run (radians)
float4 _WaveGain;            // x, y, z: strength of each ring
half4 _Ramp0, _Ramp1, _Ramp2, _Ramp3;  // the palette, bottom to top

struct XrOrbPoint
{
    float disp;    // radial offset as a fraction of the radius
    float u;       // latitude by angle, 0 bottom pole, 1 top pole
    float spec;    // spectrum level at this latitude
    float ripple;  // fine noise, about -0.75 to 0.75
    float swirl;   // the broader octave of that noise alone
    float3 rings;  // radians ahead of (+) or behind (-) each of the three beat rings
};

float XrHash31(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float XrValueNoise(float3 x)
{
    float3 i = floor(x);
    float3 f = x - i;
    f = f * f * (3.0 - 2.0 * f);
    float a = lerp(XrHash31(i), XrHash31(i + float3(1, 0, 0)), f.x);
    float b = lerp(XrHash31(i + float3(0, 1, 0)), XrHash31(i + float3(1, 1, 0)), f.x);
    float c = lerp(XrHash31(i + float3(0, 0, 1)), XrHash31(i + float3(1, 0, 1)), f.x);
    float d = lerp(XrHash31(i + float3(0, 1, 1)), XrHash31(i + float3(1, 1, 1)), f.x);
    return lerp(lerp(a, b, f.y), lerp(c, d, f.y), f.z);
}

float XrSpectrumAt(float lat01)
{
    float x = saturate(lat01) * (XR_ORB_SLOTS - 1);
    float lo = floor(x);
    float t = x - lo;
    int i = (int)lo;
    int j = min(i + 1, XR_ORB_SLOTS - 1);
    t = t * t * (3.0 - 2.0 * t);
    return lerp(_Slots[i], _Slots[j], t);
}

// How far this point is ahead of the ring that is spreading from where a beat struck (radians).
float XrAhead(float3 dir, float4 wave)
{
    return acos(clamp(dot(dir, wave.xyz), -1.0, 1.0)) - wave.w;
}

// Light of the three rings: a fine bright edge with a fainter echo following it.
float XrRingLight(float3 rings)
{
    float3 d = rings * 19.0;
    float3 echo = d + 3.2;
    return dot(exp(-d * d) + 0.4 * exp(-echo * echo), _WaveGain.xyz);
}

// dir is a unit vector in the orb's own space.
XrOrbPoint XrOrbSample(float3 dir)
{
    XrOrbPoint p;
    p.u = acos(clamp(-dir.y, -1.0, 1.0)) * 0.31830989;
    // The polar caps hold the lowest and highest bands as smooth domes instead of points.
    float lat01 = saturate((p.u - 0.1) * 1.25);
    p.spec = XrSpectrumAt(lat01);

    // Standing waves around the axis: three lobes low down, six higher up, both fading out at the poles.
    float2 a = float2(dir.x * _Lobes.x - dir.z * _Lobes.y, dir.x * _Lobes.y + dir.z * _Lobes.x);
    float2 b = float2(dir.x * _Lobes.z - dir.z * _Lobes.w, dir.x * _Lobes.w + dir.z * _Lobes.z);
    float lobe3 = a.x * (a.x * a.x - 3.0 * a.y * a.y) * rsqrt(max(dot(a, a), 1e-4));
    float2 b2 = float2(b.x * b.x - b.y * b.y, 2.0 * b.x * b.y);
    float s2 = dot(b, b);
    float lobe6 = b2.x * (b2.x * b2.x - 3.0 * b2.y * b2.y) / max(s2 * s2, 1e-3);
    float lobe = lerp(lobe3, lobe6, smoothstep(0.3, 0.75, lat01));

    float3 pa = mul(_FlowA, float4(dir, 0.0)).xyz * _NoiseScale;
    float3 pb = mul(_FlowB, float4(dir, 0.0)).xyz * (_NoiseScale * 1.8);
    p.swirl = XrValueNoise(pa) - 0.5;
    p.ripple = p.swirl + 0.5 * (XrValueNoise(pb + 17.3) - 0.5);

    p.rings = float3(XrAhead(dir, _Waves[0]), XrAhead(dir, _Waves[1]), XrAhead(dir, _Waves[2]));
    // The surface lifts in a broad crest and trough, wide enough for the mesh to carry.
    float3 broad = p.rings * 5.0;
    float lift = dot(exp(-broad * broad * 0.8) * cos(broad * 1.8), _WaveGain.xyz);

    float droplet = _Shape.z * (1.5 * dir.y * dir.y - 0.5);
    float push = p.spec * (0.17 + 0.08 * lat01) * (1.0 + 0.55 * lobe) * _Shape.w;
    float d = _Shape.x + droplet + push + lobe * _Petals + p.ripple * _Shape.y + lift * 0.05;
    // A soft ceiling (never past 0.42), so loud peaks stay rounded instead of flattening into plateaus.
    float over = max(d - 0.3, 0.0);
    p.disp = max(min(d, 0.3) + over / (1.0 + over * 8.333), -0.25);
    return p;
}

half3 XrRamp(float t)
{
    float x = saturate(t) * 3.0;
    half3 c = lerp(_Ramp0.rgb, _Ramp1.rgb, saturate(x));
    c = lerp(c, _Ramp2.rgb, saturate(x - 1.0));
    return lerp(c, _Ramp3.rgb, saturate(x - 2.0));
}

// The ramp laid over the body, reaching both end colours before the poles.
half3 XrLatitudeTint(float u)
{
    return XrRamp((u - 0.12) * 1.32);
}

// For "Blend SrcAlpha One, One OneMinusSrcAlpha": adds exactly this light to what is behind. Coverage
// runs ahead of brightness, so over passthrough the strokes dim the room a little and stay legible.
half4 XrLight(half3 light)
{
    half3 c = XrToneMap(light);
    half a = saturate(max(c.r, max(c.g, c.b)) * 1.5);
    return half4(c / max(a, 0.001), a);
}

#endif
