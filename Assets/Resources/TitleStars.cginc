#ifndef PERMAFROST_TITLE_STARS_INCLUDED
#define PERMAFROST_TITLE_STARS_INCLUDED

#include "TitlePlanetTerrain.cginc"

float titleStarHash(float2 p)
{
    return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
}

float3 titleStars(float2 starSpace)
{
    float2 starGrid = starSpace * 240.0;
    float2 starCell = floor(starGrid);
    float starSeed = titleStarHash(starCell);
    float2 starCenter = (starCell + 0.5) / 240.0;
    float densityNoise = titlePlanetNoise3(float3(starCenter * 3.0, 2.0)) * 0.7
                       + titlePlanetNoise3(float3(starCenter * 7.0, 5.0)) * 0.3;
    float density = smoothstep(0.32, 0.7, densityNoise);
    float starChance = lerp(0.0002, 0.02, density);
    float largeStar = step(0.65, density) * step(0.9, titleStarHash(starCell + float2(17, 53)));
    float starRadius = lerp(0.12, 0.32, largeStar);
    float star = step(1.0 - starChance, starSeed)
               * (1.0 - smoothstep(0.0, starRadius, length(frac(starGrid) - 0.5)));
    float starTint = titlePlanetNoise3(float3(starCenter * 2.0, 13.0));
    float3 starColor = lerp(float3(0.35, 0.6, 1.0), float3(1.0, 0.62, 0.35), starTint);
    float twinkleSeed = titleStarHash(starCell + float2(91.0, 7.0));
    float twinkle = 0.7 + 0.3 * sin(_Time.y * (0.8 + twinkleSeed * 1.2) + twinkleSeed * 6.283);
    star *= lerp(1.0, twinkle, step(0.55, twinkleSeed));
    return star * starColor;
}

#endif
