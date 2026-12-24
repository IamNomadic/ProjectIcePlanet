#ifndef PERMAFROST_TITLE_STARS_INCLUDED
#define PERMAFROST_TITLE_STARS_INCLUDED

#include "TitlePlanetTerrain.cginc"

float _GalaxyIntensity;
float _AuroraIntensity;
float _AuroraWidth;
float _AuroraColorPhase;

float titleStarHash(float2 p)
{
    return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
}

float titleAuroraCurtain(float longitude, float latitude, float center, float span, float altitude, float seed)
{
    float local = atan2(sin(longitude - center), cos(longitude - center));
    float window = 1.0 - smoothstep(span * 0.62, span, abs(local));
    float time = _Time.y * 0.018;
    float fold = local * 19.0 + sin(local * 8.0 + seed + time) * 1.8;
    float arc = altitude + local * local * 0.085 + sin(fold) * 0.008
              + sin(fold * 2.17 + seed) * 0.0025 + sin(local * 3.0 + time) * 0.012;
    float height = latitude - arc;
    float width = max(0.0005, _AuroraWidth);
    float core = exp(-abs(height) / width)
               * (1.0 - smoothstep(width * 2.0, width * 3.0, abs(height)));
    float rays = pow(0.5 + 0.5 * sin(local * 135.0 + sin(fold) * 3.0 - time), 3.0);
    float curtainLength = width * (3.0 + rays * 4.0);
    float curtain = exp(-max(height, 0.0) / (width * 2.0))
                  * smoothstep(0.0, width, height)
                  * (1.0 - smoothstep(curtainLength * 0.7, curtainLength, height));
    return window * (core * 0.72 + curtain * rays * 0.24);
}

float3 titleStars(float2 starSpace)
{
    // Wrap longitude so the galaxy and ribbon meet at the skybox seam.
    float longitude = starSpace.x * 3.14159265;
    float3 skyPoint = float3(cos(longitude), sin(longitude), starSpace.y * 2.5);
    float cloud = titlePlanetNoise3(skyPoint * 2.2 + float3(0, 0, 9));
    float detail = titlePlanetNoise3(skyPoint * 6.0 + float3(3, 7, 1));
    float galaxyCenter = 0.15 + sin(longitude * 2.0 + 0.5) * 0.16;
    float galaxyBand = exp(-pow((starSpace.y - galaxyCenter) * 4.5, 2.0));
    float dust = smoothstep(0.25, 0.85, cloud * 0.7 + detail * 0.3);
    float galaxyDensity = saturate(galaxyBand * dust * _GalaxyIntensity);
    float ribbon = titleAuroraCurtain(longitude, starSpace.y, -1.2, 0.45, 0.15, 1.7)
                 + titleAuroraCurtain(longitude, starSpace.y, 0.2, 0.5, 0.22, 4.1)
                 + titleAuroraCurtain(longitude, starSpace.y, 2.0, 0.58, 0.12, 7.3);
    float gradient = 0.5 + 0.5 * sin(longitude * 2.0 + _Time.y * 0.012 + _AuroraColorPhase);
    float3 auroraTint = lerp(float3(0.05, 0.8, 0.4), float3(0.05, 0.55, 0.85),
                            smoothstep(0.0, 0.5, gradient));
    auroraTint = lerp(auroraTint, float3(0.3, 0.08, 0.85), smoothstep(0.5, 1.0, gradient));
    float3 aurora = auroraTint * ribbon * 0.55 * _AuroraIntensity;
    float2 starGrid = starSpace * 240.0;
    float2 starCell = floor(starGrid);
    float starSeed = titleStarHash(starCell);
    float2 starCenter = (starCell + 0.5) / 240.0;
    float densityNoise = titlePlanetNoise3(float3(starCenter * 3.0, 2.0)) * 0.7
                       + titlePlanetNoise3(float3(starCenter * 7.0, 5.0)) * 0.3;
    float density = smoothstep(0.32, 0.7, densityNoise);
    float starChance = lerp(0.0002, 0.02, density) + galaxyDensity * 0.025;
    float largeStar = step(0.65, density) * step(0.9, titleStarHash(starCell + float2(17, 53)));
    float starRadius = lerp(0.12, 0.32, largeStar);
    float star = step(1.0 - starChance, starSeed)
               * (1.0 - smoothstep(0.0, starRadius, length(frac(starGrid) - 0.5)));
    float starTint = titlePlanetNoise3(float3(starCenter * 2.0, 13.0));
    float3 starColor = lerp(float3(0.35, 0.6, 1.0), float3(1.0, 0.62, 0.35), starTint);
    starColor = lerp(starColor, float3(0.55, 0.7, 1.0), galaxyDensity * 0.7);
    float twinkleSeed = titleStarHash(starCell + float2(91.0, 7.0));
    float twinkle = 0.7 + 0.3 * sin(_Time.y * (0.8 + twinkleSeed * 1.2) + twinkleSeed * 6.283);
    star *= lerp(1.0, twinkle, step(0.55, twinkleSeed));
    return aurora + star * starColor;
}

#endif
