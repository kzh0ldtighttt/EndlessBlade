Shader "Hidden/EndlessBlade/ForgingSurfaceBlend"
{
    Properties
    {
        _MainTex ("Blade", 2D) = "white" {}
        _Progress ("Forging progress", Range(0, 1)) = 0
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

            sampler2D _MainTex;
            half _Progress;

            half4 frag(v2f_img input) : SV_Target
            {
                half4 blade = tex2D(_MainTex, input.uv);
                float2 grainCell = floor(input.uv * 180);
                half grain = frac(sin(dot(grainCell, float2(12.9898, 78.233))) * 43758.5453);
                half rock = lerp(0.42h, 0.67h, grain);
                return half4(lerp(rock.xxx, blade.rgb, _Progress), blade.a);
            }
            ENDHLSL
        }
    }
}
