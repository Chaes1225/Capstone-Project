Shader "Custom/FoliageWindCutout"
{
    Properties
    {
        _Color ("Main Color", Color) = (1,1,1,1)
        _MainTex ("Base (RGB) Trans (A)", 2D) = "white" {}
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.5

        [Header(Organic Wind Motion)]
        _WindSpeed ("Wind Gust Speed", Float) = 1.4
        _WindBending ("Wind Sway Distance", Range(0, 0.02)) = 0.003
        _WindFrequency ("Wind Spatial Frequency", Float) = 0.3

        [Header(Micro Flutter)]
        _FlutterSpeed ("Leaf Tip Rustle Speed", Float) = 4.0
        _FlutterStrength ("Leaf Tip Rustle", Range(0, 0.005)) = 0.0006

        [Header(Wind Direction)]
        _WindDirectionX ("Wind Dir X", Range(-1, 1)) = 1.0
        _WindDirectionZ ("Wind Dir Z", Range(-1, 1)) = 0.5
    }

    SubShader
    {
        Tags {"Queue"="AlphaTest" "IgnoreProjector"="True" "RenderType"="TransparentCutout"}
        Cull Off

        CGPROGRAM
        #pragma surface surf Lambert vertex:vert alphatest:_Cutoff addshadow

        sampler2D _MainTex;
        fixed4 _Color;

        float _WindSpeed;
        float _WindBending;
        float _WindFrequency;

        float _FlutterSpeed;
        float _FlutterStrength;

        float _WindDirectionX;
        float _WindDirectionZ;

        struct Input
        {
            float2 uv_MainTex;
        };

        void vert(inout appdata_full v)
        {
            float3 objCenter = float3(unity_ObjectToWorld[0].w, unity_ObjectToWorld[1].w, unity_ObjectToWorld[2].w);
            float2 windDir = normalize(float2(_WindDirectionX, _WindDirectionZ));

            // Primary wind wave phase
            float phase = _Time.y * _WindSpeed + (objCenter.x + objCenter.z) * _WindFrequency;

            // Blend two out-of-phase harmonics: breaks mechanical symmetry and eliminates end pauses
            float primaryWave = sin(phase);
            float secondaryHarmonic = sin(phase * 1.618 + 0.5) * 0.35; // Golden ratio multiplier prevents repetitive stopping
            float combinedWave = primaryWave + secondaryHarmonic;

            // Asymmetric gust curve: wind pushes forward naturally, then smoothly relaxes without snapping
            float smoothSway = (combinedWave * 0.7) * _WindBending;

            // Micro-flutter for leaf edges (phase-offset by local height)
            float flutter = cos(_Time.y * _FlutterSpeed + v.vertex.y * 7.0 + v.vertex.x * 3.0) * _FlutterStrength;

            // Continuous fluid displacement along wind vector
            v.vertex.x += (smoothSway + flutter) * windDir.x;
            v.vertex.z += (smoothSway + flutter * 0.7) * windDir.y;
        }

        void surf (Input IN, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Alpha = c.a;
        }
        ENDCG
    }
    Fallback "Transparent/Cutout/VertexLit"
}