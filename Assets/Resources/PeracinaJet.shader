// mlaz perača: svijetla jezgra, mekani rubovi i pruge koje jure prema naprijed
// uv.x ide duz mlaza (0 kod pistolja, 1 na tlu), uv.y preko mlaza
Shader "Peracina/Jet"
{
    Properties
    {
        _Speed ("Speed", Float) = 9
        _Streaks ("Streaks", Float) = 14
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Speed, _Streaks;

            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x),
                            lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float across = abs(i.uv.y * 2 - 1);          // 0 sredina, 1 rub
                float body = saturate(1 - across);
                float core = pow(body, 3);                    // tanka bijela nit u sredini
                float soft = smoothstep(0, 0.7, body);        // mekani rub

                // pruge koje se krecu prema naprijed (osjecaj brzine)
                float2 q = float2(i.uv.x * _Streaks - _Time.y * _Speed, i.uv.y * 3);
                float n = noise(q) * 0.6 + noise(q * 2.7 + 3.1) * 0.4;
                float streak = lerp(0.55, 1.25, n);

                // mlaz se pri kraju malo razbija u kapljice
                float breakup = lerp(1, smoothstep(0.35, 0.75, n), smoothstep(0.55, 1, i.uv.x));

                float a = i.color.a * soft * streak * breakup;
                // kratko utapanje kod mlaznice da nema tvrdog pocetka
                a *= smoothstep(0, 0.04, i.uv.x);
                float3 c = lerp(i.color.rgb, float3(1, 1, 1), core * 0.8);
                return fixed4(c, saturate(a + core * 0.35 * i.color.a));
            }
            ENDCG
        }
    }
}
