Shader "Permafrost/TitleSteelButton"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _SteelTex ("Scratched Steel", 2D) = "white" {}
        _Finish ("Finish", Float) = 0
        _PlanetOffset ("Planet Offset", Vector) = (0, 0, 0, 0)
        _HudMode ("HUD Lighting", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _SteelTex;
            float _Finish;
            float _HudMode;
            float4 _PlanetOffset;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                float4 screenPosition : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                o.screenPosition = ComputeScreenPos(o.vertex);
                return o;
            }

            float grainHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float3 metalTexture = tex2D(_SteelTex, float2(0.335 + uv.x * 0.33, 0.125 + uv.y * 0.05)).rgb;
                float edges = min(min(uv.x, 1.0 - uv.x) * 5.9, min(uv.y, 1.0 - uv.y));
                float metalValue = dot(metalTexture, float3(0.299, 0.587, 0.114));
                float3 color = (0.06 + metalValue * 0.2) * float3(0.9, 0.95, 1.0);

                float grain = grainHash(floor(uv * float2(240.0, 41.0)));
                float ribPhase = frac(uv.x * 8.0 + uv.y * 0.65);
                float rib = smoothstep(0.08, 0.16, ribPhase) * (1.0 - smoothstep(0.32, 0.43, ribPhase));
                float ribEdge = smoothstep(0.08, 0.16, ribPhase) * (1.0 - smoothstep(0.16, 0.22, ribPhase));
                color *= 0.58 + grain * 0.16 + rib * 0.07;
                color += ribEdge * float3(0.013, 0.014, 0.016);

                float2 scratchGrid = uv * float2(12.0, 16.0);
                float2 scratchCell = floor(scratchGrid);
                float2 scratchPos = frac(scratchGrid);
                float scratchSeed = grainHash(scratchCell + _Finish * 17.0);
                float scratchLine = abs(scratchPos.y - (0.25 + scratchSeed * 0.5 + (scratchPos.x - 0.5) * 0.3));
                float scratch = step(0.65, scratchSeed) * (1.0 - smoothstep(0.04, 0.12, scratchLine))
                              * smoothstep(0.08, 0.2, scratchPos.x) * (1.0 - smoothstep(0.7, 0.9, scratchPos.x));
                color += scratch * float3(0.05, 0.053, 0.057);

                float frame = 1.0 - smoothstep(0.06, 0.095, edges);
                color *= lerp(1.0, 0.55, frame);
                float topBevel = 1.0 - smoothstep(0.02, 0.05, abs(uv.y - 0.96));
                float leftBevel = 1.0 - smoothstep(0.0035, 0.0085, abs(uv.x - 0.01));
                float bottomBevel = 1.0 - smoothstep(0.02, 0.05, abs(uv.y - 0.04));
                float uvXRate = length(float2(ddx(uv.x), ddy(uv.x)));
                float uvYRate = length(float2(ddx(uv.y), ddy(uv.y)));
                float panelAspect = uvYRate / max(uvXRate, 0.000001);
                float2 bolt = float2(min(uv.x, 1.0 - uv.x) * panelAspect - 0.2124,
                                     min(uv.y, 1.0 - uv.y) - 0.22);
                float boltDistance = length(bolt);
                float boltRim = 1.0 - smoothstep(0.102, 0.112, boltDistance);
                float boltHead = 1.0 - smoothstep(0.075, 0.085, boltDistance);
                float boltShade = saturate(0.5 - bolt.x * 3.0 + bolt.y * 2.0);
                color = lerp(color, float3(0.015, 0.016, 0.018), boltRim);
                color = lerp(color, lerp(float3(0.055, 0.06, 0.065), float3(0.19, 0.2, 0.21), boltShade), boltHead);
                float slot = (1.0 - smoothstep(0.009, 0.016, abs(bolt.y + bolt.x * 0.3)))
                           * (1.0 - smoothstep(0.044, 0.053, abs(bolt.x)));
                color = lerp(color, float3(0.02, 0.022, 0.025), slot * boltHead);
                float2 screenUV = i.screenPosition.xy / i.screenPosition.w;
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float planetY = 0.5 + (-0.10 + sin(_Time.y * 0.15) * 0.015) * min(1.0, aspect);
                float2 toPlanet = (float2(0.23, planetY) + _PlanetOffset.xy - screenUV) * float2(aspect, 1.0);
                float planetDistance = length(toPlanet);
                float planetLight = 1.0 - smoothstep(0.1, 1.15, planetDistance);
                float2 lightDirection = toPlanet / max(planetDistance, 0.0001);
                float rightBevel = 1.0 - smoothstep(0.0035, 0.0085, abs(uv.x - 0.99));
                float edgeLight = leftBevel * saturate(-lightDirection.x)
                                + rightBevel * saturate(lightDirection.x)
                                + bottomBevel * saturate(-lightDirection.y)
                                + topBevel * saturate(lightDirection.y);
                float rim = (1.0 - smoothstep(0.0, 0.04, edges)) * planetLight;
                float3 titleColor = color * (0.14 + 0.02 * planetLight)
                                  + planetLight * (edgeLight * 0.105 + rim * 0.024) * float3(0.65, 0.82, 1.0);
                float3 hudColor = color * 0.28 + (topBevel + leftBevel) * float3(0.035, 0.042, 0.05);
                color = lerp(titleColor, hudColor, saturate(_HudMode));
                if (_HudMode > 1.5)
                {
                    float band = frac(uv.y * 12.0);
                    float groove = 1.0 - smoothstep(0.03, 0.1, band);
                    float highlight = 1.0 - smoothstep(0.05, 0.28, uv.x);
                    color = (0.25 + metalValue * 0.35 + highlight * 0.16) * (1.0 - groove * 0.42);
                }
                return fixed4(color * i.color.rgb, i.color.a);
            }
            ENDCG
        }
    }
}
