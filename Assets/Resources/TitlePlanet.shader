Shader "Permafrost/TitlePlanet"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _GalaxyIntensity ("Galaxy intensity", Range(0, 3)) = 1.2
        _AuroraIntensity ("Aurora intensity", Range(0, 3)) = 0.12
        _AuroraWidth ("Aurora width", Range(0.001, 0.08)) = 0.005
        _AuroraColorPhase ("Aurora color phase offset", Float) = 0
        _PlanetOffset ("Planet Offset", Vector) = (0, 0, 0, 0)
        _PlanetFloatSpeed ("Planet Float Speed", Float) = 0.15
        _PlanetSpin ("Planet Spin", Float) = 0
        _EastCloudSpin ("East Cloud Spin", Float) = 0
        _WestCloudSpin ("West Cloud Spin", Float) = 0
        _CloudSeparation ("Cloud Separation", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "TitleStars.cginc"

            float4 _PlanetOffset;
            float _PlanetFloatSpeed;
            float _PlanetSpin;
            float _EastCloudSpin;
            float _WestCloudSpin;
            float _CloudSeparation;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float noise3(float3 p)
            {
                return titlePlanetNoise3(p);
            }

            float3 rotatePlanet(float3 p, float angle)
            {
                float s = sin(angle);
                float c = cos(angle);
                return float3(c * p.x + s * p.z, p.y, -s * p.x + c * p.z);
            }

            float terrainHeight(float3 ground)
            {
                return noise3(ground * 3.0) * 0.45
                     + noise3(ground * 8.0) * 0.3
                     + noise3(ground * 20.0) * 0.17
                     + noise3(ground * 45.0) * 0.08;
            }

            float2 ravineProfile(float3 ground)
            {
                float longitude = atan2(ground.z, ground.x);
                float latitude = asin(clamp(ground.y, -1.0, 1.0));
                float2 grid = float2(longitude * (12.0 / 6.2831853), latitude * (12.0 / 3.1415927));
                float2 cell = floor(grid);
                float2 position = frac(grid);
                float enabled = step(0.58, hash(cell + float2(13.0, 47.0)));
                float vertical = step(0.5, hash(cell + float2(79.0, 19.0)));
                float along = lerp(position.x, position.y, vertical);
                float across = lerp(position.y, position.x, vertical);
                float center = 0.5 + (hash(cell + float2(31.0, 71.0)) - 0.5) * 0.28;
                center += (noise3(ground * 15.0 + float3(12, 31, 7)) - 0.5) * 0.3;
                float distanceToLine = abs(across - center);
                float segmentLength = 0.22 + hash(cell + float2(53.0, 23.0)) * 0.13;
                float alongDistance = abs(along - 0.5);
                float core = (1.0 - smoothstep(0.025, 0.075, distanceToLine))
                           * (1.0 - smoothstep(segmentLength - 0.1, segmentLength, alongDistance));
                float basin = (1.0 - smoothstep(0.06, 0.22, distanceToLine))
                            * (1.0 - smoothstep(segmentLength - 0.03, segmentLength + 0.07, alongDistance));
                float lowlands = 1.0 - titlePlanetMountainRegion(ground);
                return float2(core, basin) * enabled * lowlands;
            }

            float cloudDensity(float3 normal)
            {
                float3 eastClouds = rotatePlanet(normal, _Time.y * 0.045 + _EastCloudSpin);
                float3 westClouds = rotatePlanet(normal, -_Time.y * 0.038 + _WestCloudSpin);
                float eastShape = noise3(eastClouds * 6.0 + float3(4, 8, 2)) * 0.65
                                + noise3(eastClouds * 15.0 + float3(1, 3, 5)) * 0.35;
                float westShape = noise3(westClouds * 7.0 + float3(9, 2, 6)) * 0.65
                                + noise3(westClouds * 17.0 + float3(3, 7, 1)) * 0.35;
                float windBands = smoothstep(-0.25, 0.25, sin(normal.y * 10.0));
                float polarWeather = smoothstep(0.58, 0.92, abs(normal.y));
                float threshold = lerp(0.61, 0.46, polarWeather);
                return smoothstep(threshold, threshold + 0.12, lerp(westShape, eastShape, windBands));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * float2(_ScreenParams.x / _ScreenParams.y, 1.0);
                float3 color = float3(0.0, 0.0, 0.0);

                float2 starSpace = p + _Time.y * float2(0.0006, 0.00016);
                color += titleStars(starSpace);

                float scale = min(1.0, _ScreenParams.x / _ScreenParams.y);
                float aspect = _ScreenParams.x / _ScreenParams.y;

                float margin = 0.27 * scale;
                float2 orbitRadius = float2(aspect, 1.0) * 0.5 - margin;
                float2 planetCenter = float2(-cos(_Time.y * _PlanetFloatSpeed), sin(_Time.y * _PlanetFloatSpeed)) * orbitRadius;
                planetCenter += _PlanetOffset.xy * float2(aspect, 1.0);
                planetCenter = clamp(planetCenter, -orbitRadius, orbitRadius);
                float2 planetPos = p - planetCenter;
                float distanceToCenter = length(planetPos);
                float2 horizonDirection = planetPos / max(distanceToCenter, 0.00001);
                float planetAngle = _Time.y * 0.035 + _PlanetSpin;
                float radius = 0.21 * scale;
                float groundRadius = radius * titlePlanetRadiusScale(horizonDirection, planetAngle);
                float atmosphereRadius = radius * 1.035;
                float edge = distanceToCenter - atmosphereRadius;
                float groundEdge = distanceToCenter - groundRadius;
                float atmosphere = exp(-abs(edge) * 160.0);
                color += atmosphere * float3(0.02, 0.07, 0.1);
                float planetGlow = exp(-max(edge, 0.0) / (0.015 * scale));
                color += planetGlow * float3(0.012, 0.025, 0.04);

                if (groundEdge < 0.0)
                {
                    float2 surface = planetPos / radius;
                    surface /= max(1.0, length(surface));
                    float depth = sqrt(saturate(1.0 - dot(surface, surface)));
                    float3 normal = float3(surface, depth);
                    float3 lightDirection = normalize(float3(-0.45, 0.8, 0.6));
                    float3 ground = rotatePlanet(normal, planetAngle);
                    float terrain = terrainHeight(ground);
                    float mountain = titlePlanetMountainHeight(ground);
                    float2 ravine = ravineProfile(ground);
                    float3 tangentX = normalize(cross(abs(normal.y) > 0.95 ? float3(1, 0, 0) : float3(0, 1, 0), normal));
                    float3 tangentY = normalize(cross(normal, tangentX));
                    float3 groundX = rotatePlanet(normalize(normal + tangentX * 0.003), planetAngle);
                    float3 groundY = rotatePlanet(normalize(normal + tangentY * 0.003), planetAngle);
                    float height = mountain - ravine.x * 0.4 - ravine.y * 0.12;
                    float2 ravineX = ravineProfile(groundX);
                    float2 ravineY = ravineProfile(groundY);
                    float heightX = titlePlanetMountainHeight(groundX) - ravineX.x * 0.4 - ravineX.y * 0.12;
                    float heightY = titlePlanetMountainHeight(groundY) - ravineY.x * 0.4 - ravineY.y * 0.12;
                    float3 reliefNormal = normalize(normal - tangentX * (heightX - height) * 8.0
                                                           - tangentY * (heightY - height) * 8.0);
                    float lighting = saturate(dot(reliefNormal, lightDirection) * 0.8 + 0.2);
                    float iceFields = smoothstep(0.37, 0.62, terrain);
                    float cracks = 1.0 - smoothstep(0.02, 0.07, abs(noise3(ground * 22.0 + 11.0) - 0.5));
                    float3 ice = lerp(float3(0.42, 0.51, 0.56), float3(0.78, 0.85, 0.87), iceFields);
                    ice = lerp(ice, float3(0.42, 0.49, 0.52), smoothstep(0.12, 0.45, mountain) * 0.6);
                    ice += smoothstep(0.35, 0.75, mountain) * float3(0.22, 0.25, 0.25);
                    ice *= 1.0 - cracks * 0.28;
                    ice *= 1.0 - ravine.y * 0.2;
                    ice = lerp(ice, ice * float3(0.08, 0.12, 0.16), ravine.x * 0.94);

                    color = ice * (0.18 + 0.82 * lighting);
                }
                float cloudRadius = radius * 1.025 + 0.035 * scale * _CloudSeparation;
                if (distanceToCenter < cloudRadius)
                {
                    float2 cloudSurface = planetPos / cloudRadius;
                    float3 cloudNormal = float3(cloudSurface, sqrt(saturate(1.0 - dot(cloudSurface, cloudSurface))));
                    float3 lightDirection = normalize(float3(-0.45, 0.8, 0.6));
                    float3 tangentLight = lightDirection - cloudNormal * dot(cloudNormal, lightDirection);
                    float polarWeather = smoothstep(0.58, 0.92, abs(cloudNormal.y));
                    float clouds = cloudDensity(cloudNormal);
                    float cloudShadow = cloudDensity(normalize(cloudNormal + tangentLight * (0.035 + _CloudSeparation * 0.12)));
                    float cloudLitEdge = cloudDensity(normalize(cloudNormal + tangentLight * 0.012));
                    float lighting = saturate(dot(cloudNormal, lightDirection) * 0.7 + 0.3);
                    float cloudLight = saturate(0.55 + (clouds - cloudLitEdge) * 0.35 + lighting * 0.25);
                    float cloudOpacity = lerp(0.5, 0.72, polarWeather);
                    float3 cloudColor = lerp(float3(0.26, 0.38, 0.46), float3(0.85, 0.93, 0.95), cloudLight);
                    if (groundEdge < 0.0)
                        color *= 1.0 - cloudShadow * 0.3;
                    color = lerp(color, cloudColor, clouds * cloudOpacity);
                }
                if (edge < 0.0 || groundEdge < 0.0)
                    color += atmosphere * float3(0.015, 0.06, 0.09);

                return fixed4(color, 1.0);
            }
            ENDCG
        }
    }
}
