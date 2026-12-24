Shader "Permafrost/StarSkybox"
{
    Properties
    {
        _GalaxyIntensity ("Galaxy intensity", Range(0, 3)) = 1.2
        _AuroraIntensity ("Aurora intensity", Range(0, 3)) = 0.12
        _AuroraWidth ("Aurora width", Range(0.001, 0.08)) = 0.005
        _AuroraColorPhase ("Aurora color phase offset", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "TitleStars.cginc"

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(vertex);
                o.direction = vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 direction = normalize(i.direction);
                float2 starSpace = float2(atan2(direction.z, direction.x),
                    asin(clamp(direction.y, -1.0, 1.0))) / 3.14159265;
                return fixed4(titleStars(starSpace), 1.0);
            }
            ENDCG
        }
    }
}
