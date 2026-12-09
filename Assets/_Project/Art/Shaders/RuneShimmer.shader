Shader "EndlessBlade/RuneShimmer"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Center ("Center (uv)", Vector) = (0.5, 0.5, 0, 0)
        _Radius ("Radius (uv)", Vector) = (0.5, 0.5, 0, 0)
        _Speed ("Cycles per second", Float) = 0.15
        _Waves ("Waves per radius", Float) = 1
        _Amp ("Amplitude", Float) = 0.3
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex; fixed4 _Color; float4 _Center, _Radius; float _Speed, _Waves, _Amp;

            v2f vert(appdata i) { v2f o; o.pos = UnityObjectToClipPos(i.vertex); o.uv = i.uv; o.color = i.color * _Color; return o; }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                // 중앙에서 바깥으로 퍼지는 물결: 거리 d가 클수록 늦게 밝아진다.
                float d = length((i.uv - _Center.xy) / _Radius.xy);
                float w = sin(6.2831853 * (d * _Waves - _Time.y * _Speed)) * 0.5 + 0.5;
                w = pow(w, 4.0);   // 좁은 고리가 천천히 퍼져 나감
                c.rgb *= 1 + _Amp * w;
                c.a = saturate(c.a * (1 + _Amp * w));
                return c;
            }
            ENDCG
        }
    }
}
