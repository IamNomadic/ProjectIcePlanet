Shader "Permafrost/ScrapSurface"
{
    Properties
    {
        _BaseColor ("Surface color", Color) = (0.035, 0.03, 0.025, 1)
        _Wet ("Chemical ooze", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Wet;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                Light light = GetMainLight();
                half diffuse = saturate(dot(n, light.direction));
                float grain = frac(sin(dot(floor(input.uv * 100.0), float2(12.9898, 78.233))) * 43758.5453);
                half3 color = _BaseColor.rgb * lerp(0.65, 1.25, grain);
                if (_Wet > 0.5)
                {
                    float flow = sin(input.uv.x * 9.0 + sin(input.uv.y * 8.0 - _Time.y * 0.3) * 2.0);
                    color = lerp(half3(0.03, 0.7, 0.12), half3(0.35, 0.03, 0.55), flow * 0.5 + 0.5);
                    half3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                    color += pow(saturate(dot(n, normalize(light.direction + view))), 48.0) * light.color * 0.8;
                }
                return half4(color * (SampleSH(n) + light.color * diffuse + 0.18), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
