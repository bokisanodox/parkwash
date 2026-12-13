// neon: svijetli sam od sebe (ne ovisi o svjetlu), boja preko 1 pali bloom pa se vidi sjaj
Shader "Peracina/Neon"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.3, 2.4, 0.35, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Color;
            float4 vert (float4 v : POSITION) : SV_POSITION { return UnityObjectToClipPos(v); }
            float4 frag () : SV_Target { return _Color; }
            ENDCG
        }
    }
}
