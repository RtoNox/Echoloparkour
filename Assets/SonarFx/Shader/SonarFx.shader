
Shader "Hidden/SonarFX_Transparent"
{
    Properties
    {
        _SonarBaseColor  ("Base Color",  Color)  = (0.1, 0.1, 0.1, 0.25)
        _SonarWaveColor  ("Wave Color",  Color)  = (1.0, 0.1, 0.1, 0.9)
        _SonarWaveParams ("Wave Params", Vector) = (1, 20, 20, 10)
        _SonarWaveVector ("Wave Vector", Vector) = (0, 0, 1, 0)
        _SonarAddColor   ("Add Color",   Color)  = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        CGPROGRAM
        #pragma surface surf Lambert alpha:fade
        #pragma multi_compile SONAR_DIRECTIONAL SONAR_SPHERICAL

        struct Input
        {
            float3 worldPos;
        };

        fixed4 _SonarBaseColor;
        fixed4 _SonarWaveColor;
        float4 _SonarWaveParams; // Amp, Exp, Interval, Speed
        float3 _SonarWaveVector;
        fixed4 _SonarAddColor;

        void surf(Input IN, inout SurfaceOutput o)
        {
#ifdef SONAR_DIRECTIONAL
            float w = dot(IN.worldPos, _SonarWaveVector);
#else
            float w = length(IN.worldPos - _SonarWaveVector);
#endif

            w -= _Time.y * _SonarWaveParams.w;
            w /= _SonarWaveParams.z;
            w = w - floor(w);

            float p = _SonarWaveParams.y;
            w = (pow(w, p) + pow(1 - w, p * 4)) * 0.5;
            w *= _SonarWaveParams.x;

            float waveMask = saturate(w);

            o.Albedo = _SonarBaseColor.rgb;
            o.Emission = _SonarWaveColor.rgb * w + _SonarAddColor.rgb;
            o.Alpha = saturate(_SonarBaseColor.a + waveMask * _SonarWaveColor.a + _SonarAddColor.a);
        }
        ENDCG
    }
    Fallback "Transparent/Diffuse"
}
