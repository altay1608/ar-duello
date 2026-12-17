// iPhone kamera görüntüsünü (ARKit, YCbCr) AR kamerasının kendi çiziminde, en arkaya basar.
// AR Foundation'ın komut tamponu yerine sıradan bir nesne olarak çizildiği için ara doku (efekt, HDR) ile de çalışır.
Shader "Duello/ArKitFeed"
{
    Properties
    {
        _textureY ("TextureY", 2D) = "black" {}
        _textureCbCr ("TextureCbCr", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "ForceNoShadowCasting" = "True" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off ZTest Always ZWrite Off Lighting Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float3 position : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            float4x4 _UnityDisplayTransform;
            sampler2D _textureY; sampler2D _textureCbCr;
            v2f vert(appdata v)
            {
                v2f o;
                // dörtgen doğrudan ekran uzayında (-1..1), en uzak derinlikte
                o.position = float4(v.position.xy, 0, 1);
                o.position.y *= _ProjectionParams.x;   // dokuya çizerken ters çevrilen projeksiyona uy
            #if UNITY_REVERSED_Z
                o.position.z = 0.000001;
            #else
                o.position.z = 0.999999;
            #endif
                o.uv = mul(float4(v.uv, 1.0f, 1.0f), _UnityDisplayTransform).xy;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float4 ycbcr = float4(tex2D(_textureY, i.uv).r, tex2D(_textureCbCr, i.uv).rg, 1.0);
                const float4x4 m = float4x4(
                    1.0,  0.0000,  1.4020, -0.7010,
                    1.0, -0.3441, -0.7141,  0.5291,
                    1.0,  1.7720,  0.0000, -0.8860,
                    0.0,  0.0000,  0.0000,  1.0000);
                float4 c = mul(m, ycbcr);
            #if !UNITY_COLORSPACE_GAMMA
                c.rgb = GammaToLinearSpace(saturate(c.rgb));
            #endif
                return fixed4(saturate(c.rgb), 1);
            }
            ENDCG
        }
    }
}
