#ifndef XR_SPIRAL_GALAXY_INCLUDED
#define XR_SPIRAL_GALAXY_INCLUDED

// Shared by the Spiral Galaxy's star and haze shaders: what the music is doing at each radius.

#define GALAXY_BANDS 48
#define GALAXY_WAVES 4

float _Bands[GALAXY_BANDS];   // spectrum, lows first: the core reads the lows, the rim the highs
float4 _Waves[GALAXY_WAVES];  // bass rings: x radius in metres, y strength, z one over the width
float4 _Drive;                // x bass hit, y mids, z mid hit, w treble
float _Pattern;               // how far the spiral pattern has turned, radians
float _LiftHeight;            // metres a star at full level rises out of the disc

half4 _ColorCore;
half4 _ColorInner;
half4 _ColorMid;
half4 _ColorRim;
half4 _ColorAccent;

// Core at u = 0, rim at u = 1.
inline half3 GalaxyRamp(float u)
{
    half3 c = lerp(_ColorCore.rgb, _ColorInner.rgb, saturate(u / 0.26));
    c = lerp(c, _ColorMid.rgb, saturate((u - 0.26) / 0.32));
    return lerp(c, _ColorRim.rgb, saturate((u - 0.58) / 0.32));
}

inline float GalaxyLevel(float radius)
{
    float x = saturate((radius - 0.05) / 1.3) * (GALAXY_BANDS - 1);
    int i0 = (int)x;
    int i1 = min(i0 + 1, GALAXY_BANDS - 1);
    return lerp(_Bands[i0], _Bands[i1], x - i0);
}

inline float GalaxyWave(float radius)
{
    float sum = 0;
    for (int k = 0; k < GALAXY_WAVES; k++)
    {
        float q = (radius - _Waves[k].x) * _Waves[k].z;
        sum += _Waves[k].y * exp(-q * q);
    }

    return sum;
}

#endif
