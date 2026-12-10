Shader "EndlessBlade/Title Chroma Layer"
{
    Properties
    {
        _BaseMap ("Layer", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _KeyThreshold ("Green threshold", Range(0,1)) = 0.16
        _KeySoftness ("Edge softness", Range(0.01,0.5)) = 0.15
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass
        {
            Cull Off
            ZWrite On
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Tint;
                half _KeyThreshold, _KeySoftness;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half4 sampleColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half side = max(sampleColor.r, sampleColor.b);
                half green = sampleColor.g - side;
                half alpha = (1 - smoothstep(_KeyThreshold, _KeyThreshold + _KeySoftness, green)) * sampleColor.a;
                clip(alpha - 0.35);
                sampleColor.g -= max(0, green - 0.055h);
                return half4(sampleColor.rgb * _Tint.rgb, alpha * _Tint.a);
            }
            ENDHLSL
        }
    }
}
