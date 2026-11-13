// Draws a glowing outline around a mesh (the "hover highlight" look). Used by TargetOutline.cs.
// The outline is a copy of the mesh pushed outward by a fixed number of SCREEN PIXELS, drawn with only its
// back faces visible, so it always has the same thickness whatever the object's scale or distance.
// Has a URP SubShader and a Built-in SubShader.
Shader "Custom/TargetOutline"
{
    Properties
    {
        [HDR] _Color ("Outline Color", Color) = (1, 0.1, 0.1, 1)
        _Width ("Width (pixels)", Float) = 3
        _Smooth ("Blend toward direction-from-center (fixes gaps on flat-shaded models)", Range(0, 1)) = 0.6
        _ObjCenter ("Object Center (set by script)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _SrcBlend ("Src Blend", Float) = 1
        [HideInInspector] _DstBlend ("Dst Blend", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
    }

    // ---------------------------------------------------------------- URP
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+1" }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite [_ZWrite]
            ZTest LEqual
            Blend [_SrcBlend] [_DstBlend]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
                float _Smooth;
                float4 _ObjCenter;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                // Mix the surface normal with "away from the object's center" so flat-shaded (low-poly) models
                // do not split apart at their hard edges.
                float3 fromCenter = v.positionOS.xyz - _ObjCenter.xyz;
                float3 outward = fromCenter / max(length(fromCenter), 1e-5);
                float3 dirOS = lerp(normalize(v.normalOS), outward, _Smooth);
                dirOS = dirOS / max(length(dirOS), 1e-5);

                float3 dirWS = TransformObjectToWorldNormal(dirOS);
                float3 dirVS = TransformWorldToViewDir(dirWS);

                float4 positionCS = TransformObjectToHClip(v.positionOS.xyz);

                // Direction on the screen, in pixels, then push the vertex by _Width pixels.
                float2 dirNDC = float2(dirVS.x * UNITY_MATRIX_P[0][0], dirVS.y * UNITY_MATRIX_P[1][1]);
                float2 pixelDir = dirNDC * _ScreenParams.xy;
                pixelDir = pixelDir / max(length(pixelDir), 1e-5);

                positionCS.xy += pixelDir * (_Width * 2.0 / _ScreenParams.xy) * positionCS.w;

                o.positionCS = positionCS;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                return _Color;
            }
            ENDHLSL
        }
    }

    // ---------------------------------------------------------------- Built-in
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+1" }

        Pass
        {
            Name "Outline"

            Cull Front
            ZWrite [_ZWrite]
            ZTest LEqual
            Blend [_SrcBlend] [_DstBlend]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Width;
            float _Smooth;
            float4 _ObjCenter;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
            };

            v2f vert(appdata v)
            {
                v2f o;

                float3 fromCenter = v.vertex.xyz - _ObjCenter.xyz;
                float3 outward = fromCenter / max(length(fromCenter), 1e-5);
                float3 dirOS = lerp(normalize(v.normal), outward, _Smooth);
                dirOS = dirOS / max(length(dirOS), 1e-5);

                float3 dirWS = UnityObjectToWorldNormal(dirOS);
                float3 dirVS = mul((float3x3)UNITY_MATRIX_V, dirWS);

                float4 posCS = UnityObjectToClipPos(v.vertex);

                float2 dirNDC = float2(dirVS.x * UNITY_MATRIX_P[0][0], dirVS.y * UNITY_MATRIX_P[1][1]);
                float2 pixelDir = dirNDC * _ScreenParams.xy;
                pixelDir = pixelDir / max(length(pixelDir), 1e-5);

                posCS.xy += pixelDir * (_Width * 2.0 / _ScreenParams.xy) * posCS.w;

                o.pos = posCS;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return _Color;
            }
            ENDCG
        }
    }

    Fallback Off
}
