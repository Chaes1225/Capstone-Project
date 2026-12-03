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
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Color;
            half _Cutoff;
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
        CBUFFER_END


        float hash21(float2 p)
        {
            return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
        }

        void ApplyWind(inout float3 positionOS, float3 normalOS, float4 vertexColor)
        {
            float t = _Time.y;

            float2 wd = float2(_WindDirectionX, _WindDirectionZ);
            wd = wd / max(length(wd), 1e-4);

            float3 objCenter = float3(UNITY_MATRIX_M[0].w, UNITY_MATRIX_M[1].w, UNITY_MATRIX_M[2].w);

            // Optional mask (off by default = everything moves)
            float mask = (_UseVertexColor > 0.5) ? vertexColor.r : 1.0;

            // Same constant gust value as the original shader
            float gust = 0.6;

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
            float vPhase = dot(positionOS, float3(120.0, 90.0, 150.0));
            float fSpeed = _FlutterSpeed * (0.8 + gust * 0.6);
            float f1 = sin(t * fSpeed + vPhase + leafPhase);
            float f2 = sin(t * fSpeed * 2.37 + vPhase * 1.7 + leafPhase * 0.5);
            float flutter = (f1 + f2 * 0.4) * _FlutterStrength * (0.3 + gust) * mask;

            positionOS += normalOS * flutter;
            positionOS.x += (bend + flutter * 0.5) * wd.x;
            positionOS.z += (bend + flutter * 0.35) * wd.y;
        }
        ENDHLSL

        // ------------------------------------------------------------
        // Main lit pass
        // ------------------------------------------------------------
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                half   fogCoord   : TEXCOORD3;
                half3  vertexLight: TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);

                float3 positionOS = v.positionOS.xyz;
                ApplyWind(positionOS, v.normalOS, v.color);

                float3 positionWS = TransformObjectToWorld(positionOS);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);

                o.positionCS = TransformWorldToHClip(positionWS);
                o.positionWS = positionWS;
                o.normalWS = normalWS;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.fogCoord = ComputeFogFactor(o.positionCS.z);

                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    o.vertexLight = VertexLighting(positionWS, normalWS);
                #else
                    o.vertexLight = half3(0, 0, 0);
                #endif
                return o;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * _Color;
                clip(tex.a - _Cutoff);

                // Leaves are two-sided: flip the normal on the back face so both sides are lit correctly
                float3 normalWS = normalize(i.normalWS);
                normalWS *= IS_FRONT_VFACE(facing, 1.0, -1.0);

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = i.fogCoord;
                inputData.vertexLighting = i.vertexLight;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = tex.rgb;
                surfaceData.alpha = 1.0h;
                surfaceData.metallic = 0.0h;
                surfaceData.smoothness = 0.0h;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = 1.0h;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1.0h;
                return color;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------
        // Shadows (wind movement and alpha cutout included)
        // ------------------------------------------------------------
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);

                float3 positionOS = v.positionOS.xyz;
                ApplyWind(positionOS, v.normalOS, v.color);

                float3 positionWS = TransformObjectToWorld(positionOS);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif

                o.positionCS = positionCS;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 ShadowFrag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half alpha = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * _Color.a;
                clip(alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------
        // Depth (used for the depth texture and depth priming)
        // ------------------------------------------------------------
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthVert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);

                float3 positionOS = v.positionOS.xyz;
                ApplyWind(positionOS, v.normalOS, v.color);

                o.positionCS = TransformObjectToHClip(positionOS);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 DepthFrag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half alpha = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * _Color.a;
                clip(alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
