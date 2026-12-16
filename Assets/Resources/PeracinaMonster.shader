// blatno cudoviste: mokro, kvrgavo blato (_Mud = 1) ili obicna boja s malo svjetla (oci, _Mud = 0).
// _Hit kratko posvijetli kad ga peres
Shader "Peracina/Monster"
{
    Properties
    {
        _Color ("Color", Color) = (0.32, 0.22, 0.11, 1)
        _Mud ("Mud", Float) = 1
        _Hit ("Hit", Float) = 0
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
            float _Mud, _Hit;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 wpos : TEXCOORD0; float3 wn : TEXCOORD1; float3 opos : TEXCOORD2; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.opos = v.vertex.xyz;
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
                float3 n = normalize(i.wn);
                float3 L = normalize(float3(0.35, 1, 0.25));
                float3 V = normalize(_WorldSpaceCameraPos - i.wpos);
                float diff = 0.45 + 0.55 * saturate(dot(n, L));
                float3 c = _Color.rgb;
                float spec = 0;
                if (_Mud > 0.5)
                {
                    // blato tece prema dolje: pruge + mrlje, tamnije pri dnu
                    float3 p = i.opos * 3.0 + float3(0, _Time.y * 0.15, 0);
                    float k = noise(p) * 0.6 + noise(p * 2.7) * 0.3 + noise(p * 7.0) * 0.1;
                    c = lerp(float3(0.17, 0.11, 0.05), float3(0.42, 0.3, 0.15), k);
                    c *= lerp(0.65, 1.0, saturate(i.opos.y * 1.5 + 0.3));
                    // mokri sjaj
                    float3 H = normalize(L + V);
                    spec = pow(saturate(dot(n, H)), 40) * 0.6 * (0.5 + k);
                }
                else
                {
                    float3 H = normalize(L + V);
                    spec = pow(saturate(dot(n, H)), 60) * 0.8;
                }
                c = c * diff + spec;
                c = lerp(c, float3(0.75, 0.85, 1.0), saturate(_Hit) * 0.35);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
