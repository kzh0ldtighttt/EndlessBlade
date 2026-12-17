// 바닥 평면 테스트 전용. FloorTile.glb 아틀라스의 돌판 9장을 삼각형 2개짜리 평면의 3×3 칸에 되돌려 놓는다.
// 조명·그림자는 URP Lit 그대로이고 표면 값(InitializeStandardLitSurfaceData)만 바꾼다.
// shortcut: 아래 상수는 현재 FloorTile.glb UV에서 잰 값, GLB를 다시 내보내면 새로 재야 한다.
Shader "EndlessBlade/Test/FloorTestAtlas"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map (FloorTile)", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _BumpMap("Normal Map (FloorTile)", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1
        _Smoothness("Smoothness", Range(0,1)) = 0
        _Metallic("Metallic", Range(0,1)) = 0

        // SRP Batcher: LitInput.hlsl의 상수 버퍼와 같은 속성을 모두 선언한다.
        [HideInInspector] _DetailAlbedoMap("", 2D) = "linearGrey" {}
        [HideInInspector] _SpecColor("", Color) = (0.2,0.2,0.2,1)
        [HideInInspector] _EmissionColor("", Color) = (0,0,0,1)
        [HideInInspector] _Cutoff("", Float) = 0.5
        [HideInInspector] _Parallax("", Float) = 0.005
        [HideInInspector] _OcclusionStrength("", Float) = 1
        [HideInInspector] _ClearCoatMask("", Float) = 0
        [HideInInspector] _ClearCoatSmoothness("", Float) = 0
        [HideInInspector] _DetailAlbedoMapScale("", Float) = 1
        [HideInInspector] _DetailNormalMapScale("", Float) = 1
        [HideInInspector] _Surface("", Float) = 0
        [HideInInspector] _Cull("", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment
            #define _NORMALMAP 1

            // 빠지면 이웃 타일과 명암이 달라진다(반사 프로브·환경광 경로).
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"

            // 타일 좌표 p(0~1) → 아틀라스 uv. JAC = (du/dx, du/dy, dv/dx, dv/dy)
            static const float4 JAC[9] = {
                float4(0.45592,0.00085,0.00131,-0.52425), float4(0.00148,-0.47295,-0.49806,-0.00169), float4(-0.01001,0.45436,0.52224,0.01127),
                float4(0.00720,-0.52068,-0.45317,-0.00630), float4(0.52137,0.00440,0.00457,-0.45245), float4(0.00325,0.52111,0.45185,-0.00245),
                float4(-0.45184,-0.00021,-0.00051,0.51910), float4(0.49897,0.00274,0.00260,-0.47445), float4(-0.00226,-0.49967,-0.46861,0.00210) };
            static const float2 OFS[9] = {
                float2(0.05587,0.17545), float2(0.74322,0.99257), float2(0.28169,-0.07452),
                float2(0.76361,0.39379), float2(-0.18154,0.82054), float2(0.19676,-0.29993),
                float2(0.15347,-0.17538), float2(-0.17059,1.13677), float2(0.92145,0.92248) };
            // 돌판 윗면 범위(최소 xy, 최대 xy). 이 밖은 줄눈이다.
            static const float4 RECT[9] = {
                float4(0.0078,0.0088,0.3301,0.3301), float4(0.3447,0.0088,0.6572,0.3291), float4(0.6709,0.0078,0.9941,0.3271),
                float4(0.0068,0.3477,0.3301,0.6533), float4(0.3447,0.3477,0.6553,0.6543), float4(0.6709,0.3467,0.9941,0.6523),
                float4(0.0059,0.6709,0.3281,0.9912), float4(0.3457,0.6709,0.6553,0.9922), float4(0.6709,0.6719,0.9932,0.9922) };
            static const half3 GROOVE = half3(0.017, 0.011, 0.0115);   // 원본 줄눈 안쪽 Albedo 중앙값(선형)
            static const float INSET = 0.008;
            static const float BEVEL = 0.005;                          // 돌판 모서리가 기우는 폭(타일 비율, 1cm)

            void FloorSurface(float2 p, out SurfaceData s)
            {
                int2 cell = clamp((int2)floor(p * 3.0), 0, 2);
                int i = cell.y * 3 + cell.x;
                float4 j = JAC[i], r = RECT[i];
                // 원본 돌판처럼 가장자리를 몇 mm 흔든다.
                float2 jag = 0.0022 * sin(p.yx * 47.0 + i * 1.7) + 0.0013 * sin(p.yx * 113.0 + i * 2.9);
                r.xy += jag; r.zw += jag.yx * float2(1, -1);
                // 윤곽이 들쭉날쭉한 UV 조각의 바깥 여백을 읽지 않게 조금 안쪽까지만 샘플링한다.
                float2 q = clamp(p, r.xy + INSET, r.zw - INSET);
                float2 uv = OFS[i] + float2(dot(j.xy, q), dot(j.zw, q));
                // 칸 경계에서 uv가 튀어도 밉이 깨지지 않게 이어진 p로 기울기를 구한다.
                float2 px = ddx(p), py = ddy(p);
                float2 dx = float2(dot(j.xy, px), dot(j.zw, px)), dy = float2(dot(j.xy, py), dot(j.zw, py));

                half3 albedo = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv, dx, dy).rgb;
                half3 n = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uv, dx, dy), _BumpScale);
                // 아틀라스에서 돌아가 있는 돌판의 노멀을 타일 방향으로 되돌린다.
                n.xy = n.x * normalize(j.xy) + n.y * normalize(j.zw);

                float2 outside = p - clamp(p, r.xy, r.zw);
                float groove = saturate(length(outside) / max(0.0015, 0.5 * length(abs(px) + abs(py))));
                float2 hi = saturate(1.0 - (r.zw - p) / BEVEL), lo = saturate(1.0 - (p - r.xy) / BEVEL);
                n.xy += (hi - lo) * 0.8;

                s = (SurfaceData)0;
                s.albedo = lerp(albedo, GROOVE, groove) * _BaseColor.rgb;
                s.normalTS = normalize(n);
                // 깊은 홈은 빛이 거의 닿지 않는다: 줄눈만 확산광·반사광을 끈다(금속 1 + 차폐 0).
                s.metallic = lerp(_Metallic, 1, groove);
                s.smoothness = _Smoothness;
                s.occlusion = 1 - groove;
                s.alpha = 1;
            }
            #define InitializeStandardLitSurfaceData FloorSurface
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
