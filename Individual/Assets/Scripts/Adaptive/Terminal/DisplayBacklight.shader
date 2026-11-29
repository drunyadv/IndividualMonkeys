Shader "Ship/Display Backlight"
{
    Properties
    {
        _Gain ("Display Brightness", Range(1, 4)) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Overlay" "RenderType"="Transparent" }
        Pass
        {
            // Multiply the finished face of the instrument before camera exposure.
            Blend DstColor Zero
            ColorMask RGB
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Gain;
            CBUFFER_END

            float4 Vert(float3 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS);
            }

            half4 Frag() : SV_Target
            {
                return half4(_Gain, _Gain, _Gain, 1);
            }
            ENDHLSL
        }
    }
}
