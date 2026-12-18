Shader "Permafrost/TitleAsteroid"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "TitlePlanetTerrain.cginc"

            float3 _PlanetLightPosition;
            float4 _PlanetViewport;
            float _PlanetDepth;
            float _PlanetSpin;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 lightDirectionWS : TEXCOORD2;
                float planetDistance : TEXCOORD3;
                float4 screenPosition : TEXCOORD4;
                float centerDepth : TEXCOORD5;
                float2 centerUV : TEXCOORD6;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionOS = input.positionOS.xyz;
                float3 centerWS = TransformObjectToWorld(float3(0, 0, 0));
                output.lightDirectionWS = _PlanetLightPosition - centerWS;
                output.planetDistance = length(output.lightDirectionWS);
                output.centerDepth = -TransformWorldToView(centerWS).z;
                output.screenPosition = ComputeScreenPos(output.positionCS);
                float4 centerScreen = ComputeScreenPos(TransformWorldToHClip(centerWS));
                output.centerUV = centerScreen.xy / centerScreen.w;
                return output;
            }

            float hashRock(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float rockNoise(float3 p)
            {
                float3 cell = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(lerp(hashRock(cell), hashRock(cell + float3(1, 0, 0)), f.x),
                               lerp(hashRock(cell + float3(0, 1, 0)), hashRock(cell + float3(1, 1, 0)), f.x), f.y);
                float b = lerp(lerp(hashRock(cell + float3(0, 0, 1)), hashRock(cell + float3(1, 0, 1)), f.x),
                               lerp(hashRock(cell + float3(0, 1, 1)), hashRock(cell + float3(1, 1, 1)), f.x), f.y);
                return lerp(a, b, f.z);
            }

            half4 frag(Varyings input) : SV_Target
            {
                if (input.centerDepth > _PlanetDepth)
                {
                    float2 screenUV = input.screenPosition.xy / input.screenPosition.w;
                    float2 fromPlanet = (screenUV - _PlanetViewport.xy) * float2(_PlanetViewport.z, 1.0);
                    float distanceToPlanet = length(fromPlanet);
                    float2 direction = fromPlanet / max(distanceToPlanet, 0.00001);
                    float radius = _PlanetViewport.w * titlePlanetRadiusScale(direction, _Time.y * 0.035 + _PlanetSpin);
                    clip(distanceToPlanet - radius);
                }
                float3 normal = normalize(input.normalWS);
                float3 lightDirection = normalize(input.lightDirectionWS);
                float proximity = 1.0 - smoothstep(0.0, 65.0, input.planetDistance);
                float2 screenOffset = (input.centerUV - _PlanetViewport.xy) * float2(_PlanetViewport.z, 1.0);
                float screenFalloff = 1.0 - smoothstep(_PlanetViewport.w, _PlanetViewport.w + 0.9, length(screenOffset));
                float diffuse = saturate(dot(normal, lightDirection) * 0.75 + 0.25);
                float lighting = (0.025 + 0.55 * diffuse) * lerp(0.2, 1.0, proximity)
                               * lerp(0.075, 1.0, screenFalloff);
                lighting += 0.035 * (1.0 - diffuse) * proximity * screenFalloff;
                float detail = rockNoise(input.positionOS * 9.0) * 0.7 + rockNoise(input.positionOS * 25.0) * 0.3;
                float3 rock = lerp(float3(0.08, 0.075, 0.07), float3(0.38, 0.35, 0.31), detail);
                return half4(rock * lighting * float3(0.72, 0.88, 1.0), 1.0);
            }
            ENDHLSL
        }
    }
}
