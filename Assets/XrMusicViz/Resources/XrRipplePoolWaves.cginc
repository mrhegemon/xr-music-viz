#ifndef XR_RIPPLE_POOL_WAVES_INCLUDED
#define XR_RIPPLE_POOL_WAVES_INCLUDED

// The water of the Ripple Pool, shared by its two shaders. Metres in the pool's own space: a shallow bowl
// over the xz plane. The radius and the counts match RipplePoolVisual.cs.
#define XR_POOL_RADIUS 1.5
#define XR_POOL_RIPPLES 12
#define XR_POOL_PROFILE 32
#define XR_POOL_RAMP 8
#define XR_POOL_DROPLETS 28
#define XR_POOL_TAU 6.2831853

#define XR_POOL_STANDING_NUMBER 33.5103   // tau / 0.1875 m: a standing ridge on every other grid ring
#define XR_POOL_STANDING_HEIGHT 0.034
#define XR_POOL_CHOP 0.12                 // how far the water is drawn toward each crest
#define XR_POOL_DISH 0.15                 // the rim stands this far above the middle: a bowl hanging toward the viewer
#define XR_POOL_PUSH 0.15                 // a kick pushes the middle this much further out, toward the viewer
#define XR_POOL_SHOCK_SPEED 2.7           // how fast a kick's ring runs out to the rim, metres a second
#define XR_POOL_SHOCK_HEIGHT 0.05
#define XR_POOL_LIFT 0.65                 // a viewer standing under the pool sees it this much higher (XrPoolLift)

float4 _PoolRippleA[XR_POOL_RIPPLES];   // centre x, centre z, age in seconds, height (already faded)
float4 _PoolRippleB[XR_POOL_RIPPLES];   // wave number, speed, light, splash
float4 _PoolRippleC[XR_POOL_RIPPLES];   // colour (linear), how much of an early fade-out is left
float4 _PoolRamp[XR_POOL_RAMP];         // palette from the middle to the rim, linear
float _PoolProfile[XR_POOL_PROFILE];    // spectrum by radius: lows in the middle, highs at the rim
float _PoolBreath;                      // phase of the standing rings
float4 _PoolKick;                       // age and strength of the last kick, then of the one before
float _PoolPush;                        // how far the last kick has pushed the middle out, 0..1

// How much higher the pool hangs for this viewer. The framing box lowers the pool's middle (CenterY) so the flat
// screen can fill itself with the pool; hung overhead from a headset that would put it on the viewer's head, so it
// rises again as the viewer looks up steeper than the flat camera does (a viewer under the water's plane, not beside it).
float XrPoolLift()
{
#if defined(USING_STEREO_MATRICES)
    float3 head = 0.5 * (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]);   // between the eyes, so both see the same height
#else
    float3 head = _WorldSpaceCameraPos;
#endif
    float3 eye = mul(unity_WorldToObject, float4(head, 1)).xyz;     // the viewer, in the pool's own space
    float under = -eye.y / max(length(eye), 0.001);                 // sine of the angle under the plane
    return XR_POOL_LIFT * smoothstep(0.74, 0.88, under);            // none below 48 degrees, all of it above 62
}

float3 XrPoolRamp(float r)
{
    float x = saturate(r / XR_POOL_RADIUS) * (XR_POOL_RAMP - 1);
    int k = (int)min(floor(x), XR_POOL_RAMP - 2);
    return lerp(_PoolRamp[k].rgb, _PoolRamp[k + 1].rgb, x - k);
}

float XrPoolLevel(float r)
{
    float x = saturate(r / XR_POOL_RADIUS) * (XR_POOL_PROFILE - 1);
    int k = (int)min(floor(x), XR_POOL_PROFILE - 2);
    return lerp(_PoolProfile[k], _PoolProfile[k + 1], x - k);
}

// The resting shape without any wave on it: the bowl, with its middle pushed out by the last kick.
float XrPoolBase(float r)
{
    float q2 = r * r / (XR_POOL_RADIUS * XR_POOL_RADIUS);
    float rest = 1 - q2;
    return XR_POOL_DISH * q2 - XR_POOL_PUSH * _PoolPush * rest * rest + XrPoolLift();
}

// A kick's ring running out from the middle: x its radius, y how wide it is, z how strong it still is.
float3 XrPoolShock(float age, float strength)
{
    return float3(0.06 + XR_POOL_SHOCK_SPEED * age, 0.06 + 0.09 * age, strength * exp(-age * 2.3));
}

struct XrPoolPoint
{
    float height;   // of the waves alone
    float base;     // of the bowl under them: its dish, the push of the last kick, and the lift of an overhead viewer
    float2 slope;   // change of the two together along x and z
    float2 shift;   // sideways pull toward the crests
    float level;    // spectrum at this radius
    float crest;    // light on the crests passing here
    float energy;   // how much wave is here, crest or trough
    float3 hue;     // colour of those waves, times energy
};

void XrPoolAddShock(float r, float2 outward, float age, float strength, inout XrPoolPoint s)
{
    float3 ring = XrPoolShock(age, strength);
    float u = (r - ring.x) / ring.y;
    float e = exp(-u * u) * ring.z;
    s.height -= XR_POOL_SHOCK_HEIGHT * e;
    s.slope += outward * (2 * XR_POOL_SHOCK_HEIGHT * u / ring.y * e);
}

// p is a point on the still water, r its distance from the middle.
XrPoolPoint XrPoolSurface(float2 p, float r)
{
    XrPoolPoint s;
    s.level = XrPoolLevel(r);

    // Standing rings: the spectrum holds the water up where its band is loud.
    float amp = XR_POOL_STANDING_HEIGHT * s.level * (0.74 + 0.26 * cos(_PoolBreath - r * 2.6));
    float ringSin, ringCos;
    sincos(r * XR_POOL_STANDING_NUMBER, ringSin, ringCos);
    float2 outward = p / max(r, 0.0001);
    s.height = amp * ringCos;
    s.slope = outward * (-amp * XR_POOL_STANDING_NUMBER * ringSin * saturate(r * 12));
    s.shift = float2(0, 0);
    s.crest = 0;
    s.energy = 0;
    s.hue = float3(0, 0, 0);

    // The bowl, and the kicks that push it and send a ring across it.
    float q = r / XR_POOL_RADIUS;
    float rest = 1 - q * q;
    s.base = XR_POOL_DISH * q * q - XR_POOL_PUSH * _PoolPush * rest * rest + XrPoolLift();
    s.slope += outward * ((2 * XR_POOL_DISH * q + 4 * XR_POOL_PUSH * _PoolPush * q * rest) / XR_POOL_RADIUS);
    XrPoolAddShock(r, outward, _PoolKick.x, _PoolKick.y, s);
    XrPoolAddShock(r, outward, _PoolKick.z, _PoolKick.w, s);

    // Dropped waves: a sharp front, a crest on it, and fainter rings trailing behind.
    for (int n = 0; n < XR_POOL_RIPPLES; n++)
    {
        float4 a = _PoolRippleA[n];
        if (a.w <= 0) continue;
        float4 b = _PoolRippleB[n];
        float2 delta = p - a.xy;
        float d = length(delta);
        float ahead = d - b.y * a.z;
        float lead = 1.7 / b.x;
        float trail = 5.7 / b.x;
        float env;
        float bend;
        if (ahead > 0)
        {
            float qa = ahead / lead;
            env = exp(-qa * qa);
            bend = -2 * qa / lead;
        }
        else
        {
            env = exp(ahead / trail);
            bend = 1 / trail;
        }

        float spread = 1 / (1 + 0.05 * b.x * d);
        float w = a.w * env * spread;
        float waveSin, waveCos;
        sincos(b.x * ahead, waveSin, waveCos);
        float2 dir = delta * (saturate(d * b.x * 0.5) / max(d, 0.0001));
        s.height += w * waveCos;
        s.slope += dir * (w * (bend * waveCos - b.x * waveSin));
        s.shift -= dir * (w * waveSin * XR_POOL_CHOP);

        float here = b.z * env * (0.35 + 0.65 * spread);
        float tip = saturate(waveCos);
        float tip2 = tip * tip;
        s.crest += here * tip2 * tip2 * tip;
        s.energy += here;
        s.hue += _PoolRippleC[n].rgb * here;
    }

    return s;
}

#endif
