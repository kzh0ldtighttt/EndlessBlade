Shader "EndlessBlade/BurningLog"
{
    // 화로 안 장작: _Burn 0 = 생나무 → 그을림 → 숯(갈라진 틈에 불씨) → 재가 덮이며 1에서 사라짐. 타는 순서는 BurnMask(0이 먼저).
    // _Burn·_Fire는 ForgeFire가 장작마다 MaterialPropertyBlock으로 준다.
    Properties
    {
        _BaseMap ("Fresh color", 2D) = "white" {}
        [Normal] _BumpMap ("Fresh normal", 2D) = "bump" {}
        _CharMap ("Charred color", 2D) = "black" {}
        [Normal] _CharBump ("Charred normal", 2D) = "bump" {}
        [NoScaleOffset] _BurnMask ("Burn order (0 first)", 2D) = "gray" {}
        [NoScaleOffset] _EmberMask ("Ember cracks", 2D) = "black" {}
        _Smoothness ("Smoothness", Range(0, 1)) = 0.12
        [HDR] _EmberColor ("Ember", Color) = (3, 0.75, 0.12, 1)
        _AshColor ("Ash", Color) = (0.42, 0.4, 0.38, 1)
        _AshFrom ("Ash starts at", Range(0, 1)) = 0.75
        _VanishFrom ("Vanish starts at", Range(0, 1)) = 0.95
        _Burn ("Burnt", Range(0, 1)) = 0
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
            TEXTURE2D(_CharMap);
            TEXTURE2D(_CharBump);
            TEXTURE2D(_BurnMask);
            TEXTURE2D(_EmberMask);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _EmberColor, _AshColor;
                half _Smoothness, _AshFrom, _VanishFrom, _Burn, _Fire;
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
                half order = SAMPLE_TEXTURE2D(_BurnMask, sampler_BaseMap, i.uv).r;
                half vanish = saturate((_Burn - _VanishFrom) / max(1e-3, 1 - _VanishFrom));
                clip(order - vanish * 1.02 + 0.001);

                half edge = -0.15 + _Burn * 1.31;
                half scorch = smoothstep(order - 0.15, order + 0.15, edge);
                half coal = smoothstep(order, order + 0.16, edge);
                half ash = smoothstep(_AshFrom, 1, _Burn) * (1 - order * 0.6) * coal;
                half3 fresh = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half3 color = lerp(fresh, fresh * half3(0.12, 0.08, 0.065), scorch);
                color = lerp(color, SAMPLE_TEXTURE2D(_CharMap, sampler_BaseMap, i.uv).rgb, coal);
                color = lerp(color, _AshColor.rgb, ash);
                half glow = SAMPLE_TEXTURE2D(_EmberMask, sampler_BaseMap, i.uv).r * coal * (1 - ash) * _Fire;

                half3 tangentNormal = normalize(lerp(
                    UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, i.uv)),
                    UnpackNormal(SAMPLE_TEXTURE2D(_CharBump, sampler_BaseMap, i.uv)), coal));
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
