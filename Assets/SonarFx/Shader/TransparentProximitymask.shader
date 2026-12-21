Shader "Hidden/TransparentProximityMask"
{
    Properties
    {
        _MaxRange ("Max Range", Float) = 25
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Name "ProximityMask"
            Tags { "LightMode" = "UniversalForward" }

            Blend Off
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _MaxRange;

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float  eyeDepth    : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs p = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = p.positionCS;
                OUT.eyeDepth = -TransformWorldToView(p.positionWS).z;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float prox = saturate(1.0 - IN.eyeDepth / max(_MaxRange, 0.001));
                return half4(prox, prox, prox, 1.0);
            }
            ENDHLSL
        }
    }
}
