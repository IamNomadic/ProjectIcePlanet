Shader "Permafrost/TitleSteelButton"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _SteelTex ("Scratched Steel", 2D) = "white" {}
        _Finish ("Finish", Float) = 0
        _PlanetOffset ("Planet Offset", Vector) = (0, 0, 0, 0)
        _PlanetFloatSpeed ("Planet Float Speed", Float) = 0.15
        _HudMode ("HUD Lighting", Float) = 0
        _SheetTiling ("Metal Sheets (columns, rows)", Vector) = (1, 1, 0, 0)
        _PlateStyle ("Rough Welded Plates", Float) = 0
        _BoltScale ("Bolt Size", Float) = 1
        _BevelDepth ("Bevel Depth", Float) = 1
        _WeldStrength ("Welded Seams", Float) = 0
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
            float4 _SheetTiling;
            float _PlateStyle, _BoltScale, _BevelDepth, _WeldStrength;
            float4 _PlanetOffset;
            float _PlanetFloatSpeed;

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
                float2 sheets = max(_SheetTiling.xy, 1.0);
                float2 sheetCell = 0.0;
                if (sheets.x > 1.0 || sheets.y > 1.0)
                {
                    sheetCell = floor(min(uv, 0.999999) * sheets);
                    uv = uv * sheets - sheetCell;
                }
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
                float scratchSeed = grainHash(scratchCell + _Finish * 17.0 + sheetCell * float2(31.0, 47.0));
                float scratchLine = abs(scratchPos.y - (0.25 + scratchSeed * 0.5 + (scratchPos.x - 0.5) * 0.3));
                float scratch = step(0.65, scratchSeed) * (1.0 - smoothstep(0.04, 0.12, scratchLine))
                              * smoothstep(0.08, 0.2, scratchPos.x) * (1.0 - smoothstep(0.7, 0.9, scratchPos.x));
                color += scratch * float3(0.05, 0.053, 0.057);
                float bevelDepth = _PlateStyle > 0.5 ? saturate(_BevelDepth) : 1.0;
                if (_PlateStyle > 0.5)
                {
                    float rough = grainHash(floor(uv * float2(700.0, 400.0)) + sheetCell * 19.0);
                    color = (0.07 + metalValue * 0.16) * float3(0.88, 0.92, 0.96)
                          * (0.7 + rough * 0.3) + scratch * float3(0.013, 0.014, 0.015);
                }

                float frame = (1.0 - smoothstep(0.06, 0.095, edges)) * bevelDepth;
                color *= lerp(1.0, 0.55, frame);
                float topBevel = 1.0 - smoothstep(0.02, 0.05, abs(uv.y - 0.96));
                float leftBevel = 1.0 - smoothstep(0.0035, 0.0085, abs(uv.x - 0.01));
                float bottomBevel = 1.0 - smoothstep(0.02, 0.05, abs(uv.y - 0.04));
                topBevel *= bevelDepth;
                leftBevel *= bevelDepth;
                bottomBevel *= bevelDepth;
                float uvXRate = length(float2(ddx(i.uv.x * sheets.x), ddy(i.uv.x * sheets.x)));
                float uvYRate = length(float2(ddx(i.uv.y * sheets.y), ddy(i.uv.y * sheets.y)));
                float panelAspect = uvYRate / max(uvXRate, 0.000001);
                if (sheets.x > 1.0 || sheets.y > 1.0 || _PlateStyle > 0.5)
                {
                    edges = min(min(uv.x, 1.0 - uv.x) * panelAspect, min(uv.y, 1.0 - uv.y));
                    color *= 0.82 + grainHash(sheetCell + 13.0) * 0.18;
                    color *= smoothstep(0.002, 0.012, edges) * 0.7 + 0.3;
                }
                float2 bolt = float2(min(uv.x, 1.0 - uv.x) * panelAspect - 0.2124,
                                     min(uv.y, 1.0 - uv.y) - 0.22);
                if (_PlateStyle > 0.5)
                    bolt = float2(min(uv.x, 1.0 - uv.x) * panelAspect - 0.025,
                                  min(uv.y, 1.0 - uv.y) - 0.025) / max(_BoltScale, 0.00001);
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
                float scale = min(1.0, aspect);
                float margin = 0.27 * scale;
                float2 orbitRadius = float2(aspect, 1.0) * 0.5 - margin;
                float2 planetCenter = float2(-cos(_Time.y * _PlanetFloatSpeed), sin(_Time.y * _PlanetFloatSpeed)) * orbitRadius;
                planetCenter += _PlanetOffset.xy * float2(aspect, 1.0);
                planetCenter = clamp(planetCenter, -orbitRadius, orbitRadius);
                float2 toPlanet = planetCenter - (screenUV - 0.5) * float2(aspect, 1.0);
                float planetDistance = length(toPlanet);
                float planetLight = 1.0 - smoothstep(0.1, 1.15, planetDistance);
                float2 lightDirection = toPlanet / max(planetDistance, 0.0001);
                float rightBevel = 1.0 - smoothstep(0.0035, 0.0085, abs(uv.x - 0.99));
                rightBevel *= bevelDepth;
                float edgeLight = leftBevel * saturate(-lightDirection.x)
                                + rightBevel * saturate(lightDirection.x)
                                + bottomBevel * saturate(-lightDirection.y)
                                + topBevel * saturate(lightDirection.y);
                float2 boltNormal = bolt * (1.0 - 2.0 * step(0.5, uv)) / max(boltDistance, 0.0001);
                float boltFacing = saturate(dot(boltNormal, lightDirection));
                float boltEdge = smoothstep(0.055, 0.075, boltDistance) * boltHead * (1.0 - slot)
                               + smoothstep(0.09, 0.102, boltDistance) * boltRim;
                edgeLight += boltEdge * boltFacing;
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
                if (sheets.x > 1.0 || sheets.y > 1.0 || _PlateStyle > 0.5)
                {
                    float jointWidth = max(0.012, max(uvXRate * panelAspect, uvYRate) * 2.0);
                    if (_PlateStyle > 0.5)
                    {
                        jointWidth = max(0.003, max(uvXRate * panelAspect, uvYRate) * 1.25);
                        float weld = 1.0 - smoothstep(jointWidth, jointWidth * 3.0, edges);
                        float beads = grainHash(floor(uv / max(float2(uvXRate, uvYRate), 0.00001) / 3.0));
                        color = lerp(color, float3(0.014, 0.016, 0.018) * (0.75 + beads * 0.5),
                                     weld * saturate(_WeldStrength));
                    }
                    float joint = 1.0 - smoothstep(0.0, jointWidth, edges);
                    color = lerp(color, float3(0.002, 0.003, 0.004), joint);
                }
                return fixed4(color * i.color.rgb, i.color.a);
            }
            ENDCG
        }
    }
}
