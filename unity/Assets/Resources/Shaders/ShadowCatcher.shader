// Gerçek zemine düşen gölgeyi gösteren görünmez yüzey: sadece gölge kadar karartır.
Shader "Duello/ShadowCatcher"
{
    Properties { _Strength ("Koyuluk", Range(0, 1)) = 0.45 }
    SubShader
    {
        Tags { "Queue" = "AlphaTest+49" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            float _Strength;
            struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD1; SHADOW_COORDS(0) };
            v2f vert(appdata_base v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                TRANSFER_SHADOW(o); return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float a = 1.0 - SHADOW_ATTENUATION(i);
                return fixed4(0, 0, 0, a * _Strength);
            }
            ENDCG
        }
    }
    Fallback "VertexLit"
}
