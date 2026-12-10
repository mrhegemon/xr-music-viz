#ifndef XR_COMMON_INCLUDED
#define XR_COMMON_INCLUDED

// Keeps the hue of colours brighter than 1 instead of clipping them channel by channel.
inline half3 XrToneMap(half3 c)
{
    half m = max(c.r, max(c.g, c.b));
    if (m <= 1) return c;
    return lerp(c / m, half3(1, 1, 1), saturate((m - 1) * 0.22));
}

// Cross-section of a line of light (premultiplied): feathered sides, a brighter middle.
inline half4 XrStrand(half4 color, half across, half glow)
{
    half x = saturate(abs(across * 2 - 1));
    half body = saturate((1 - x * x) * 1.25);
    half core = exp(-x * x * 9);
    half a = saturate(color.a);
    return half4(XrToneMap(color.rgb * (body + core * glow)) * a, a * body * 0.85);
}

#endif
