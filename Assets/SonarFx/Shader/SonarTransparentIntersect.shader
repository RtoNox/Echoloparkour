Shader "Custom/URP_SonarTransparentIntersect"
{
    Properties
    {
        _LineColor ("Line Color", Color) = (0.1, 0.9, 1.0, 1.0)
        _IntersectColor ("Intersection Color", Color) = (0.8, 1.0, 1.0, 1.0)
        _LineAxis ("Line Axis / Direction", Vector) = (1.0, 0.0, 0.0, 0.0)
        _LineThickness ("Line Thickness", Range(0.01, 2.0)) = 0.12
        _LineSoftness ("Line Softness", Range(0.005, 1.0)) = 0.08
        _LineIntensity ("Line Intensity", Range(0.0, 4.0)) = 1.5
        _TransparentDepthTex ("Transparent Depth Mask", 2D) = "black" {}
        _IntersectWidth ("Intersection Width", Range(0.01, 2.0)) = 0.35
        _IntersectBoost ("Intersection Boost", Range(0.0, 4.0)) = 1.5
        _FillOpacity ("Fill Opacity", Range(0.0, 1.0)) = 0.0
        _BandHalfHeight ("Band Half Height", Float) = 1.5
        _BandFeather ("Band Feather", Float) = 0.5
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+15"
            "RenderType" = "Transparent"
        }
        Pass
        {
            Name "SonarTransparentIntersect"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Driven by SonarOriginSync (xyz = player/feet origin)
            float4 _SonarWaveVector;

            TEXTURE2D(_TransparentDepthTex);
            SAMPLER(sampler_TransparentDepthTex);

            CBUFFER_START(UnityPerMaterial)
                half4  _LineColor;
                half4  _IntersectColor;
                float4 _LineAxis;
                float  _LineThickness;
                float  _LineSoftness;
                half   _LineIntensity;
                float  _IntersectWidth;
                half   _IntersectBoost;
                half   _FillOpacity;
                float  _BandHalfHeight;
                float  _BandFeather;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float4 screenPos   : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs p = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = p.positionCS;
                OUT.positionWS  = p.positionWS;
                OUT.screenPos   = ComputeScreenPos(p.positionCS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);
                half maskProx   = SAMPLE_TEXTURE2D(_TransparentDepthTex, sampler_TransparentDepthTex, screenUV).r;
                half intersect  = smoothstep(0.0, _IntersectWidth, maskProx);

                // Constant line/plane passing through the player's origin (_SonarWaveVector.xyz)
                float3 axis = normalize(_LineAxis.xyz + 1e-5);
                float3 delta = IN.positionWS - _SonarWaveVector.xyz;

                // Perpendicular distance from the line passing through _SonarWaveVector.xyz
                float3 proj = dot(delta, axis) * axis;
                float perpDist = length(delta - proj);

                float lineMask = 1.0 - smoothstep(
                    max(_LineThickness - _LineSoftness, 0.0),
                    _LineThickness + _LineSoftness,
                    perpDist
                );

                // Optional vertical band so it stays grounded without clipping out the cube
                float heightDist = abs(delta.y);
                float bandMask = 1.0 - smoothstep(
                    max(_BandHalfHeight - _BandFeather, 0.0),
                    _BandHalfHeight + _BandFeather,
                    heightDist
                );

                half baseAlpha = _FillOpacity * bandMask;
                half lineAlpha = lineMask * bandMask * _LineColor.a * _LineIntensity;
                half hitAlpha  = intersect * _IntersectColor.a * _IntersectBoost;

                half3 color = _LineColor.rgb * (baseAlpha + lineAlpha)
                            + _IntersectColor.rgb * hitAlpha;

                // Keep intersection highlights visible in front of the object
                half alpha = saturate(baseAlpha + lineAlpha + hitAlpha);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
