Shader "EndlessBlade/BurningLog"
{
    // 화로 안 장작: 색·노멀 + 갈라진 틈의 불씨(불이 셀수록 밝음). 텍스처마다 다섯 단계(생장작 → 재)가 층으로 들어 있고, _Burn(0~4) 앞뒤 두 단계를 섞는다. 형태는 블렌드 셰이프(BurnStages).
    // _Fire·_Burn은 ForgeLogs가 장작마다 MaterialPropertyBlock으로 준다.
    Properties
    {
        [NoScaleOffset] _BurnColor ("Color (5 stages)", 2DArray) = "white" {}
        [NoScaleOffset] _BurnNormal ("Normal (5 stages)", 2DArray) = "bump" {}
        [NoScaleOffset] _BurnEmber ("Ember cracks (5 stages)", 2DArray) = "black" {}
        _Smoothness ("Smoothness", Range(0, 1)) = 0.12
        [HDR] _EmberColor ("Ember", Color) = (3, 0.75, 0.12, 1)
        _Fire ("Fire level", Range(0, 1)) = 1
        _Burn ("Burn stage", Range(0, 4)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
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

            TEXTURE2D_ARRAY(_BurnColor); SAMPLER(sampler_BurnColor);
            TEXTURE2D_ARRAY(_BurnNormal);
            TEXTURE2D_ARRAY(_BurnEmber);

            CBUFFER_START(UnityPerMaterial)
                half4 _EmberColor;
                half _Smoothness, _Fire, _Burn;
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
                o.uv = v.uv;
                o.normal = n.normalWS;
                o.tangent = half4(n.tangentWS, v.tangent.w * GetOddNegativeScale());
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half from = min(floor(_Burn), 3), blend = _Burn - from;
                #define STAGES(map) lerp(SAMPLE_TEXTURE2D_ARRAY(map, sampler_BurnColor, i.uv, from), SAMPLE_TEXTURE2D_ARRAY(map, sampler_BurnColor, i.uv, from + 1), blend)
                half3 color = STAGES(_BurnColor).rgb;
                half glow = STAGES(_BurnEmber).r * _Fire;
                half3 tangentNormal = lerp(UnpackNormal(SAMPLE_TEXTURE2D_ARRAY(_BurnNormal, sampler_BurnColor, i.uv, from)), UnpackNormal(SAMPLE_TEXTURE2D_ARRAY(_BurnNormal, sampler_BurnColor, i.uv, from + 1)), blend);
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
