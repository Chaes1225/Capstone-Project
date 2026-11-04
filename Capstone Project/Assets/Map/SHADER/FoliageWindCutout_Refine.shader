Shader "Custom/FoliageWindCutout_Refine"
{
    Properties
    {
        _Color ("Main Color", Color) = (1,1,1,1)
        _MainTex ("Base (RGB) Trans (A)", 2D) = "white" {}
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.5

        [Header(Wind Direction)]
        _WindDirectionX ("Wind Dir X", Range(-1, 1)) = 1.0
        _WindDirectionZ ("Wind Dir Z", Range(-1, 1)) = 0.5

        [Header(Main Sway)]
        _WindSpeed ("Sway Speed", Float) = 1.2
        _WindBending ("Sway Distance", Range(0, 0.05)) = 0.005
        _WindFrequency ("Sway Phase Offset Between Trees", Float) = 0.3

        [Header(Travelling Gusts)]
        _GustScale ("Gust Size (smaller = bigger gusts)", Float) = 0.08
        _GustSpeed ("Gust Travel Speed", Float) = 2.0
        _GustStrength ("Gust Strength", Range(0, 2)) = 1.0

        [Header(Leaf Flutter)]
        _FlutterSpeed ("Flutter Speed", Float) = 5.0
        _FlutterStrength ("Flutter Strength", Range(0, 0.02)) = 0.0008

        [Header(Optional Mask)]
        [Toggle] _UseVertexColor ("Use Vertex Color R as Motion Mask", Float) = 0
    }

    SubShader
    {
        Tags {"Queue"="AlphaTest" "IgnoreProjector"="True" "RenderType"="TransparentCutout"}
        Cull Off

        CGPROGRAM
        #pragma surface surf Lambert vertex:vert alphatest:_Cutoff addshadow

        sampler2D _MainTex;
        fixed4 _Color;

        float _WindDirectionX;
        float _WindDirectionZ;

        float _WindSpeed;
        float _WindBending;
        float _WindFrequency;

        float _GustScale;
        float _GustSpeed;
        float _GustStrength;

        float _FlutterSpeed;
        float _FlutterStrength;

        float _UseVertexColor;

        struct Input
        {
            float2 uv_MainTex;
        };

        float hash21(float2 p)
        {
            return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
        }

        float valueNoise(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);

            float a = hash21(i);
            float b = hash21(i + float2(1, 0));
            float c = hash21(i + float2(0, 1));
            float d = hash21(i + float2(1, 1));

            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        void vert(inout appdata_full v)
        {
            float t = _Time.y;

            float2 wd = float2(_WindDirectionX, _WindDirectionZ);
            wd = wd / max(length(wd), 1e-4);

            float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
            float3 objCenter = float3(unity_ObjectToWorld[0].w, unity_ObjectToWorld[1].w, unity_ObjectToWorld[2].w);

            // Optional mask (off by default = everything moves)
            float mask = (_UseVertexColor > 0.5) ? v.color.r : 1.0;

            // Travelling gusts (scroll across the world along the wind direction)
            float2 gustUV = worldPos.xz * _GustScale - wd * (t * _GustSpeed * _GustScale);
            float gust = 0.6f;

            // Main sway: two out-of-phase harmonics
            float travel = (objCenter.x + objCenter.z) * _WindFrequency;
            float s1 = sin(t * _WindSpeed + travel);
            float s2 = sin(t * _WindSpeed * 1.618 + travel * 1.3 + 0.5);
            float sway = s1 + s2 * 0.35;

            // Forward-biased push, stronger during gusts
            float push = lerp(0.4, 1.0, saturate(gust)) + max(gust - 1.0, 0.0);
            float bend = (sway * 0.35 + 0.65) * push * _WindBending * mask;

            // Leaf flutter (phase varies per leaf and per vertex)
            float leafPhase = hash21(floor(objCenter.xz * 3.0)) * 6.2831;
            float vPhase = dot(v.vertex.xyz, float3(120.0, 90.0, 150.0));
            float fSpeed = _FlutterSpeed * (0.8 + gust * 0.6);
            float f1 = sin(t * fSpeed + vPhase + leafPhase);
            float f2 = sin(t * fSpeed * 2.37 + vPhase * 1.7 + leafPhase * 0.5);
            float flutter = (f1 + f2 * 0.4) * _FlutterStrength * (0.3 + gust) * mask;

            // Same object-space displacement as your original script
            v.vertex.xyz += v.normal * flutter;
            v.vertex.x += (bend + flutter * 0.5) * wd.x;
            v.vertex.z += (bend + flutter * 0.35) * wd.y;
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