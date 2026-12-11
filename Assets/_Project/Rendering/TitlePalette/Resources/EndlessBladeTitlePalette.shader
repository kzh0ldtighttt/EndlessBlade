Shader "Hidden/EndlessBlade/TitlePalette"
{
    Properties
    {
        _Mix ("효과 혼합률", Range(0,1)) = 1
        [IntRange] _Levels ("색 단계 (256 = 기본 팔레트)", Range(2,256)) = 256
        _Dither ("디더링 강도", Range(0,32)) = 10
        [IntRange] _CellSize ("도트 크기 (픽셀)", Range(1,8)) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Mix, _Levels, _Dither, _CellSize;
            CBUFFER_END
            TEXTURE3D(_Palette);
            SAMPLER(sampler_Palette);

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float4 source = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord);
                float3 display = saturate(source.rgb);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    display = LinearToSRGB(display);
                #endif
                // Stable screen-space dither perturbs color only; geometry keeps its native resolution.
                uint2 cell = (uint2)input.positionCS.xy / (uint)max(1.0, round(_CellSize));
                float threshold = frac(0.5 * (cell.x & 1u) + 0.75 * (cell.y & 1u));
                // Deep navy shadows match the GIF while silver highlights retain their range.
                display = saturate(display - (1.0 - smoothstep(0.04, 0.38, max(display.r, max(display.g, display.b)))) * float3(0.013, 0.026, 0.013));
                if (_Levels < 255.5)
                {
                    float steps = max(1.0, round(_Levels) - 1.0);
                    display = round(display * steps) / steps;
                }
                float3 coord = (saturate(display + (threshold - 0.375) * (_Dither / 255.0)) * 63.0 + 0.5) / 64.0;
                float3 color = SAMPLE_TEXTURE3D_LOD(_Palette, sampler_Palette, coord, 0).rgb;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    color = SRGBToLinear(color);
                #endif
                return half4(lerp(source.rgb, color, _Mix), source.a);
            }
            ENDHLSL
        }
    }
}
