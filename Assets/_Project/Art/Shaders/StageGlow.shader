Shader "EndlessBlade/Stage/Glow"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _Speed ("Cycles per second", Float) = 0.1
        _Waves ("Waves per radius", Float) = 1
        _Amp ("Amplitude", Float) = 0.75
        _SurfaceLift ("Vertical render offset", Float) = 0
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
                float4 _MainTex_ST; half4 _Tint; float _Speed, _Waves, _Amp, _SurfaceLift;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i)
            {
                V o;
                float3 positionWS = TransformObjectToWorld(i.p.xyz);
                positionWS.y += _SurfaceLift;
                o.pos = TransformWorldToHClip(positionWS);
                o.uv = TRANSFORM_TEX(i.uv, _MainTex);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * _Tint;
                // 중앙에서 바깥으로 퍼지는 물결: 중심에서 멀수록 늦게 밝아진다.
                float d = length((i.uv - 0.5) / 0.5);
                float w = pow(sin(6.2831853 * (d * _Waves - _Time.y * _Speed)) * 0.5 + 0.5, 4.0);
                c.rgb *= 1 + _Amp * w;
                c.a = saturate(c.a * (1 + _Amp * w));
                return c;
            }
            ENDHLSL
        }
    }
}
