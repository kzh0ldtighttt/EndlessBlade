Shader "Hidden/EndlessBlade/ForgingSurfaceBlend"
{
    // 0: 타격 진행도만큼 원석 표면 → 칼날 표면(원석 텍스처가 있으면 원석 UV로 구운 칼날, 없으면 칼날 위 회색 알갱이)
    // 1: 원석 메시를 UV0 공간에 그려 칼날 텍스처(UV1 = 가장 가까운 칼날 UV)를 원석 UV로 굽기
    // 2: 구운 결과의 빈 텍셀을 이웃 평균으로 채우기(UV 섬 경계 번짐 방지)
    // 3: 칼날 노멀 맵(UV1)을 칼날 표면 기준(UV2 법선·UV3 탄젠트) → 모델 공간 → 원석 표면 기준(NORMAL·TANGENT)으로 바꿔 원석 UV0 공간에 굽기
    // 4: 구운 노멀(3)을 진행도만큼 평평한 노멀에서 섞기(출력 = (x, y, z, 1) 인코딩, Texture2D.normalTexture와 같은 방식)
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _BladeTex ("Blade in ore UV", 2D) = "white" {}
        _Progress ("Forging progress", Range(0, 1)) = 0
        _UseOre ("Ore texture mode", Float) = 0
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _BladeTex;
            half _Progress, _UseOre;

            half4 frag(v2f_img input) : SV_Target
            {
                half4 src = tex2D(_MainTex, input.uv);
                if (_UseOre > 0.5h) return half4(lerp(src.rgb, tex2D(_BladeTex, input.uv).rgb, _Progress), 1);
                float2 grainCell = floor(input.uv * 180);
                half grain = frac(sin(dot(grainCell, float2(12.9898, 78.233))) * 43758.5453);
                half rock = lerp(0.42h, 0.67h, grain);
                return half4(lerp(rock.xxx, src.rgb, _Progress), src.a);
            }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            struct appdata { float4 vertex : POSITION; float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = float4(v.uv0 * 2 - 1, 0.5, 1);
                if (_ProjectionParams.x < 0) o.pos.y = -o.pos.y;
                o.uv = v.uv1;
                return o;
            }

            half4 frag(v2f i) : SV_Target { return half4(tex2D(_MainTex, i.uv).rgb, 1); }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            half4 frag(v2f_img input) : SV_Target
            {
                half4 c = tex2D(_MainTex, input.uv);
                if (c.a > 0.5h) return c;
                half3 sum = 0; half n = 0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        half4 s = tex2D(_MainTex, input.uv + float2(x, y) * _MainTex_TexelSize.xy);
                        if (s.a > 0.5h) { sum += s.rgb; n += 1; }
                    }
                return n > 0 ? half4(sum / n, 1) : c;
            }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; float3 bn : TEXCOORD2; float4 bt : TEXCOORD3; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 rn : TEXCOORD1; float4 rt : TEXCOORD2; float3 bn : TEXCOORD3; float4 bt : TEXCOORD4; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = float4(v.uv0 * 2 - 1, 0.5, 1);
                if (_ProjectionParams.x < 0) o.pos.y = -o.pos.y;
                o.uv = v.uv1;
                o.rn = v.normal; o.rt = v.tangent; o.bn = v.bn; o.bt = v.bt;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 bn = normalize(i.bn), bt = normalize(i.bt.xyz - bn * dot(bn, i.bt.xyz)), bb = cross(bn, bt) * (i.bt.w < 0 ? -1 : 1);
                float3 ts = UnpackNormal(tex2D(_MainTex, i.uv));
                float3 n = normalize(ts.x * bt + ts.y * bb + ts.z * bn);
                float3 rn = normalize(i.rn), rt = normalize(i.rt.xyz - rn * dot(rn, i.rt.xyz)), rb = cross(rn, rt) * (i.rt.w < 0 ? -1 : 1);
                float3 r = float3(dot(n, rt), dot(n, rb), dot(n, rn));
                r.z = max(r.z, 0.05);   // 원석 면 뒤를 향하면(다른 면 칼날 정점에 대응) 눕지 않게
                return half4(normalize(r) * 0.5 + 0.5, 1);
            }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            half _Progress;

            half4 frag(v2f_img input) : SV_Target
            {
                half4 c = tex2D(_MainTex, input.uv);
                float3 n = c.a > 0.5h ? c.rgb * 2 - 1 : float3(0, 0, 1);
                n = normalize(lerp(float3(0, 0, 1), n, _Progress));
                return half4(n * 0.5 + 0.5, 1);
            }
            ENDHLSL
        }
    }
}
