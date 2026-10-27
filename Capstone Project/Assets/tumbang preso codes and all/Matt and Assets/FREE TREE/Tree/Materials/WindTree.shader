Shader "Custom/WindTree"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo (RGB) Alpha (A)", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.5
        _Glossiness ("Smoothness", Range(0,1)) = 0.1
        _Metallic ("Metallic", Range(0,1)) = 0.0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull (Off=dahon, Back=katawan)", Float) = 0

        _TreeHeight ("Tree Height (object space, kusa sa script)", Float) = 1

        _LeanPerWind ("Lean (metro) bawat lakas ng hangin", Float) = 0.03
        _MaxLean ("Max Lean (metro)", Float) = 0.6
        _SwayAmount ("Sway / Uga (metro)", Float) = 0.12
        _SwaySpeed ("Sway Speed", Float) = 1.2
        _FlutterAmount ("Leaf Flutter (metro) - 0 sa katawan", Float) = 0.04
        _FlutterSpeed ("Leaf Flutter Speed", Float) = 6
    }

    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull [_Cull]

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow vertex:vert alphatest:_Cutoff
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness;
        half _Metallic;

        float _TreeHeight;
        float _LeanPerWind;
        float _MaxLean;
        float _SwayAmount;
        float _SwaySpeed;
        float _FlutterAmount;
        float _FlutterSpeed;

        // Ipinapasa ng TreeWindShader.cs (windForce.x)
        float _TreeWindX;

        struct Input
        {
            float2 uv_MainTex;
        };

        void vert(inout appdata_full v)
        {
            // Mas mataas na bahagi = mas gumagalaw. Ang paanan ay hindi gumagalaw.
            float h = saturate(v.vertex.y / max(_TreeHeight, 0.0001));
            float weight = h * h;

            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;

            float strength = abs(_TreeWindX);
            float windFactor = clamp(0.3 + strength / 10.0, 0.3, 2.0);

            // Hilig sa direksyon ng hangin
            float lean = clamp(_TreeWindX * _LeanPerWind, -_MaxLean, _MaxLean);

            // Uga-uga
            float sway = sin(_Time.y * _SwaySpeed * windFactor + wp.x * 0.2 + wp.z * 0.2) * _SwayAmount * windFactor;

            float3 disp = float3(lean + sway, 0, 0) * weight;

            // Pagkaripas ng dahon
            float fp = _Time.y * _FlutterSpeed * windFactor + wp.x * 3.0 + wp.y * 2.0 + wp.z * 3.0;
            float3 flutter = float3(sin(fp), sin(fp * 1.3 + 1.0) * 0.5, cos(fp * 0.9));
            disp += flutter * _FlutterAmount * windFactor * h;

            // Gawing object space ang paggalaw (kasama ang malaking scale ng puno)
            v.vertex.xyz += mul((float3x3)unity_WorldToObject, disp);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = c.a;
        }
        ENDCG
    }

    FallBack "Transparent/Cutout/Diffuse"
}
