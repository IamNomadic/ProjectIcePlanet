Shader "IcePlanet/WakeEyes"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Opening ("Eye opening", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Attributes
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            float _Opening;

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                float2 centered = input.uv * 2 - 1;
                float aperture = _Opening * 1.7 * (1 - centered.x * centered.x * 0.35);
                float lid = smoothstep(aperture - 0.035, aperture, abs(centered.y));
                float alpha = _Opening < 0.001 ? 1 : lid;
                return fixed4(0, 0, 0, alpha);
            }
            ENDCG
        }
    }
}
