// 칼날 메시에 덧그리는 좁은 빛 띠. 메시 로컬 y(칼끝 방향)가 _Head인 곳만 밝고, 나머지는 아무것도 더하지 않는다(StageGlow가 _Head를 옮김).
Shader "EndlessBlade/BladeShimmer"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1.5, 1.65, 1.85, 1)
        _Width ("Band Width (mesh y)", Range(0.005, 0.2)) = 0.045
        [HideInInspector] _Head ("Head", Float) = -10
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
                float _Head;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float along : TEXCOORD0; };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.along = positionOS.y;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float d = (i.along - _Head) / _Width;
                return half4(_Color.rgb * exp(-d * d), 0);
            }
            ENDHLSL
        }
    }
}
