Shader "EndlessBlade/BurningLog"
{
    // 화로 안 장작 한 단계의 모습: 색·노멀 + 갈라진 틈의 불씨(EmberMask, 불이 셀수록 밝음). 타는 단계는 모델과 재질을 바꿔 나타낸다(BurnStages).
    // _Fire는 ForgeLogs가 장작마다 MaterialPropertyBlock으로 준다.
    Properties
    {
        _BaseMap ("Color", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        [NoScaleOffset] _EmberMask ("Ember cracks", 2D) = "black" {}
        _Smoothness ("Smoothness", Range(0, 1)) = 0.12
        [HDR] _EmberColor ("Ember", Color) = (3, 0.75, 0.12, 1)
        _Fire ("Fire level", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            TEXTURE2D(_EmberMask);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _EmberColor;
                half _Smoothness, _Fire;
            CBUFFER_END

            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half4 tangent : TEXCOORD3;
                half fog : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.position.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normal, v.tangent);
                o.position = p.positionCS;
                o.world = p.positionWS;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.normal = n.normalWS;
                o.tangent = half4(n.tangentWS, v.tangent.w * GetOddNegativeScale());
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half glow = SAMPLE_TEXTURE2D(_EmberMask, sampler_BaseMap, i.uv).r * _Fire;
                half3 tangentNormal = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, i.uv));
                half3 bitangent = i.tangent.w * cross(i.normal, i.tangent.xyz);

                InputData input = (InputData)0;
                input.positionWS = i.world;
                input.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(tangentNormal, half3x3(i.tangent.xyz, bitangent, i.normal)));
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.position);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                input.shadowCoord = float4(input.normalizedScreenSpaceUV, 0, 1);
                #else
                input.shadowCoord = TransformWorldToShadowCoord(i.world);
                #endif
                input.bakedGI = SampleSH(input.normalWS);
                input.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = color;
                surface.smoothness = _Smoothness;
                surface.normalTS = tangentNormal;
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.emission = _EmberColor.rgb * glow;
                half4 lit = UniversalFragmentPBR(input, surface);
                lit.rgb = MixFog(lit.rgb, i.fog);
                return half4(lit.rgb, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
