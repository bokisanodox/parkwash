// blato preko auta: isti mesh jos jednom, malo napuhan. maska je mreza celija gledana odozgo (lokalno x, z auta),
// _W2L = svijet -> lokalno auta, _Size = velicina auta u metrima (x, z)
Shader "Peracina/CarMud"
{
    Properties
    {
        _Mask ("Mask", 2D) = "black" {}
        _Size ("Size", Vector) = (1.9, 4.3, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _Mask;
            float4 _Size;
            float4x4 _W2L;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 wpos : TEXCOORD0; float3 wn : TEXCOORD1; };

            v2f vert (appdata v)
            {
                v2f o;
                float3 wn = UnityObjectToWorldNormal(v.normal);
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz + wn * 0.008;
                o.pos = UnityWorldToClipPos(wp);
                o.wpos = wp;
                o.wn = wn;
                return o;
            }

            float hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float noise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 l = mul(_W2L, float4(i.wpos, 1)).xyz;
                float2 uv = float2(l.x / _Size.x + 0.5, l.z / _Size.y + 0.5);
                float4 m = tex2D(_Mask, uv);
                if (m.r < 0.01) discard;

                // mrlje: rub celije je neravan, vise blata = vise pokriveno
                float n = noise(i.wpos * 6.0) * 0.6 + noise(i.wpos * 17.0) * 0.4;
                float cover = smoothstep(n * 0.7 + 0.15, n * 0.7 + 0.3, m.r);
                // dolje (pragovi, kotaci) uvijek malo vise blata
                cover = saturate(cover + saturate(0.9 - l.y) * 0.35 * step(0.01, m.r));
                if (cover < 0.02) discard;

                float3 dark = float3(0.22, 0.15, 0.07), light = float3(0.45, 0.33, 0.17);
                float3 c = lerp(dark, light, noise(i.wpos * 11.0 + 3.0));
                float lit = 0.5 + 0.5 * saturate(dot(normalize(i.wn), normalize(float3(0.35, 1, 0.25))));
                c *= lit * (1.0 - m.g * 0.25);
                return fixed4(c, cover * 0.95);
            }
            ENDCG
        }
    }
}
