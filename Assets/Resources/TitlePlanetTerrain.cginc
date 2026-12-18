#ifndef TITLE_PLANET_TERRAIN_INCLUDED
#define TITLE_PLANET_TERRAIN_INCLUDED

float titlePlanetHash3(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

float titlePlanetNoise3(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = lerp(lerp(titlePlanetHash3(i), titlePlanetHash3(i + float3(1, 0, 0)), f.x),
                   lerp(titlePlanetHash3(i + float3(0, 1, 0)), titlePlanetHash3(i + float3(1, 1, 0)), f.x), f.y);
    float b = lerp(lerp(titlePlanetHash3(i + float3(0, 0, 1)), titlePlanetHash3(i + float3(1, 0, 1)), f.x),
                   lerp(titlePlanetHash3(i + float3(0, 1, 1)), titlePlanetHash3(i + float3(1, 1, 1)), f.x), f.y);
    return lerp(a, b, f.z);
}

float titlePlanetMountainRegion(float3 ground)
{
    return smoothstep(0.52, 0.68, titlePlanetNoise3(ground * 3.2 + 11.0));
}

float titlePlanetMountainHeight(float3 ground)
{
    float rangeMask = titlePlanetMountainRegion(ground);
    float ridge = 1.0 - abs(titlePlanetNoise3(ground * 11.0 + 4.0) * 2.0 - 1.0);
    float detail = 1.0 - abs(titlePlanetNoise3(ground * 28.0 + 13.0) * 2.0 - 1.0);
    return rangeMask * (ridge * ridge * 0.8 + detail * detail * 0.2);
}

float titlePlanetRadiusScale(float2 direction, float spin)
{
    float s = sin(spin);
    float c = cos(spin);
    float3 horizon = float3(c * direction.x, direction.y, -s * direction.x);
    return 1.0 + titlePlanetMountainHeight(horizon) * 0.025;
}

#endif
