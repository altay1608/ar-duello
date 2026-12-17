// Vücut kamerası görünümü: balıkgözü lens, sarsıntı, hareket bulanıklığı, renk ayrışması, renk tonu, kenar kararması, gren.
Shader "Hidden/Duello/Bodycam"
{
    Properties { _MainTex ("", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Distort, _CA, _Vig, _Grain, _Sat, _Contrast, _Aspect, _Rot, _T;
            float2 _Blur, _Shift;
            float3 _Tint;

            // ekrandaki nokta -> kaynak görüntüdeki nokta (C# tarafındaki Bodycam.Warp ile aynı)
            float2 warp(float2 uv)
            {
                float2 c = uv - 0.5;
                float2 a = float2(c.x * _Aspect, c.y);
                float s = sin(_Rot), co = cos(_Rot);
                a = float2(co * a.x - s * a.y, s * a.x + co * a.y);
                float r2 = dot(a, a);
                float rc2 = 0.25 * (_Aspect * _Aspect + 1.0);
                float f = (1.0 + _Distort * r2) / (1.0 + _Distort * rc2);
                a *= f;
                return 0.5 + float2(a.x / _Aspect, a.y) + _Shift;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = warp(i.uv);
                float2 d = (uv - 0.5) * _CA;
                float3 col = 0;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float2 o = _Blur * (k / 3.0 - 0.5);
                    col.r += tex2D(_MainTex, uv + o + d).r;
                    col.g += tex2D(_MainTex, uv + o).g;
                    col.b += tex2D(_MainTex, uv + o - d).b;
                }
                col *= 0.25;
                float l = dot(col, float3(0.299, 0.587, 0.114));
                col = lerp(l.xxx, col, _Sat) * _Tint;
                col = (col - 0.5) * _Contrast + 0.5;
                float2 vc = (i.uv - 0.5) * float2(_Aspect, 1.0) / (0.5 * sqrt(_Aspect * _Aspect + 1.0));
                col *= 1.0 - _Vig * smoothstep(0.3, 1.0, dot(vc, vc));
                col += (hash(floor(i.uv * _ScreenParams.xy * 0.5) + _T) - 0.5) * _Grain;
                return fixed4(saturate(col), 1);
            }
            ENDCG
        }
    }
}
