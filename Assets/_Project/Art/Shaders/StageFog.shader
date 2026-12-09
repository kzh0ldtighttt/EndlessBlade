Shader "EndlessBlade/Stage/Fog"
{
    Properties
    {
        _MainTex ("Noise (tileable)", 2D) = "white" {}
        _Tint ("Color (a = density)", Color) = (0.6,0.72,0.9,0.3)
        _Tiling ("Tiling", Vector) = (2,2,0,0)
        _Scroll ("Scroll speed (uv/sec)", Vector) = (0.02,0.005,0,0)
        _Density ("Density (StageFogControl)", Float) = 0.45
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; half4 _Tint; float4 _Tiling; float4 _Scroll; float _Density;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.pos = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float n = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv * _Tiling.xy + _Scroll.xy * _Time.y).r;
                // 판 가장자리는 부드럽게 사라진다.
                float e = smoothstep(0, 0.3, i.uv.x) * smoothstep(0, 0.3, 1 - i.uv.x) * smoothstep(0, 0.45, i.uv.y) * smoothstep(0, 0.45, 1 - i.uv.y);
                // 덩어리(구름)가 아니라 바닥에 고르게 깔린 안개: 기본 농도 위에 노이즈로 살짝 일렁임만 준다.
                float a = lerp(0.15, saturate((n - 0.25) * 1.6), 0.6) * e * _Tint.a * _Density;
                return half4(_Tint.rgb, a);
            }
            ENDHLSL
        }
    }
}
