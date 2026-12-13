// mekana tamna sjena ispod predmeta (da ne izgleda kao da lebde)
Shader "Peracina/Blob"
{
    Properties
    {
        _Color ("Color", Color) = (0, 0, 0, 0.55)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float d = length(i.uv * 2 - 1);
                float a = 1 - smoothstep(0.35, 1.0, d);
                return fixed4(_Color.rgb, _Color.a * a);
            }
            ENDCG
        }
    }
}
