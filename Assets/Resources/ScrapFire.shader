Shader "Permafrost/ScrapFire"
{
    Properties
    {
        _HotColor ("Hot core", Color) = (1, 0.88, 0.4, 1)
        _CoolColor ("Flame tips", Color) = (1, 0.12, 0.015, 1)
        _MiddleColor ("Chemical blue", Color) = (0.02, 0.4, 1, 1)
        _UseMiddleColor ("Chemical flame gradient", Float) = 0
        _Glow ("Glow", Range(0, 4)) = 1.6
        _FlickerSpeed ("Flame motion", Range(0, 5)) = 1.8
        _AnimationTime ("Animation time override", Float) = -1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _HotColor;
                half4 _CoolColor;
                half4 _MiddleColor;
                float _UseMiddleColor;
                float _Glow;
                float _FlickerSpeed;
                float _AnimationTime;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }
            float hash(float2 p)
            {
                float3 q = frac(float3(p.x, p.y, p.x) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float noise(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(c), hash(c + float2(1, 0)), f.x),
                    lerp(hash(c + float2(0, 1)), hash(c + 1), f.x), f.y);
            }
            float billow(float2 p)
            {
                return noise(p) * 0.57 + noise(p * 2.03 + 7.1) * 0.29 + noise(p * 4.11 + 13.7) * 0.14;
            }
            half4 frag(Varyings input) : SV_Target
            {
                float t = (_AnimationTime < 0 ? _Time.y : _AnimationTime) * _FlickerSpeed;
                float y = saturate(input.uv.y);
                float turbulence = billow(input.uv * float2(4.5, 7.0) - float2(t * 0.18, t));
                float center = sin(y * 8.0 - t * 2.1) * 0.1 * y + (turbulence - 0.5) * 0.32 * y;
                float x = abs((input.uv.x - 0.5) * 2.0 - center);
                float width = lerp(0.8, 0.025, y) * (0.68 + turbulence * 0.65);
                float softness = max(fwidth(x) * 1.5, 0.055);
                float flame = 1.0 - smoothstep(width - softness, width + softness, x);
                flame *= smoothstep(0.0, 0.06, y) * (1.0 - smoothstep(0.8, 1.0, y));
                flame *= lerp(1.0, smoothstep(0.2, 0.5, turbulence), y);
                float heat = saturate(y * 0.85 + turbulence * 0.2);
                half3 color = lerp(_HotColor.rgb, _CoolColor.rgb, heat);
                if (_UseMiddleColor > 0.5)
                    color = heat < 0.5 ? lerp(_HotColor.rgb, _MiddleColor.rgb, heat * heat * 4.0) :
                        lerp(_MiddleColor.rgb, _CoolColor.rgb, heat * 2.0 - 1.0);
                return half4(color * input.color.rgb * _Glow, flame * input.color.a);
            }
            ENDHLSL
        }
    }
}
