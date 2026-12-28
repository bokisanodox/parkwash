// asfalt s linijama + blato iz maske (DirtMap), s pravim svjetlom, sjenama, izbocinama i mokrim sjajem
// raspored redova mora odgovarat ParkingWorld.cs (parking 80 x 60 m)
Shader "Peracina/Ground"
{
    Properties
    {
        _Mask ("Dirt mask", 2D) = "black" {}
        _Noise ("Noise (r,g fbm, b fine, a random)", 2D) = "gray" {}
        _Lot ("Lot size (m)", Vector) = (80, 60, 0, 0)
        _Blocks ("Blocks of two rows", Float) = 3
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Mask);
            SAMPLER(sampler_Mask);
            TEXTURE2D(_Noise);
            SAMPLER(sampler_Noise);
            SamplerState my_point_clamp_sampler;   // za vrijeme pranja (ne smije se mijesati izmedu piksela)

            CBUFFER_START(UnityPerMaterial)
                float4 _Lot;
                float _Blocks;
                float4 _Mask_ST;
                float4 _Noise_ST;
                float _WetNow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = v.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // sum iz teksture (mipmape same rijese treperenje u daljini). 1 = jedna celija po metru
            float fbm (float2 p) { return SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p * 0.25).r; }
            float fbm2 (float2 p) { return SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p * 0.25 + 0.37).g; }
            float noise (float2 p) { return SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p * 0.0625).b; }
            float hashT (float2 p) { return SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 256.0).a; }

            // koliko blata ima na mjestu (0..1): OSTAR rub (kao Power Wash), malo nepravilan
            float MudT (float2 uv, float2 p)
            {
                float m = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, uv).r;
                return m + (fbm(p * 7.0) - 0.5) * 0.22 + (fbm2(p * 23.0) - 0.5) * 0.06;
            }
            float MudAmount (float2 uv, float2 p) { return smoothstep(0.325, 0.345, MudT(uv, p)); }

            // visina povrsine u metrima: blato je debeo sloj s grudama, asfalt ima zrnca
            float Height (float2 uv, float2 p)
            {
                float a = MudAmount(uv, p);
                float lumps = fbm(p * 4.0) * 0.7 + fbm(p * 18.0) * 0.3;
                return a * (0.012 + 0.02 * lumps) + (1 - a) * noise(p * 45.0) * 0.0015;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float2 p = i.uv * _Lot.xy;   // metri od juzno-zapadnog kuta

                // ---------- asfalt ----------
                float g = 0.44 + 0.09 * fbm(p * 2.5);
                g += (hashT(p * 70) - 0.5) * 0.12;                         // sitna zrnca
                g -= step(0.82, fbm2(p * 1.3)) * 0.05;                    // tamnije mrlje
                float3 alb = float3(g, g, g * 1.03);
                float gloss = 0.12;

                if (p.y > _Lot.y - 3)   // plocnik ispred prodavnice
                {
                    float c = 0.7 + 0.06 * fbm(p * 3);
                    float joint = (frac(p.x / 2) < 0.015 || frac(p.y / 2) < 0.015) ? 0.8 : 1;
                    alb = float3(c, c, c * 0.97) * joint;
                }

                // bijele linije: blokovi od dva reda (svaki 17 m od y = 6), mjesta 3 x 5 m, od x 4 do sirina - 4. malo izlizane
                float by = p.y - 6.0;
                float blk = floor(by / 17.0);
                float ly = by - blk * 17.0;
                float okB = (blk >= 0 && blk < _Blocks) ? 1 : 0;
                float inRow = (okB > 0 && ly > 0 && ly < 10) ? 1 : 0;
                float inX = (p.x > 3.93 && p.x < _Lot.x - 3.93) ? 1 : 0;
                float sep = (abs(frac((p.x - 4) / 3.0 + 0.5) - 0.5) * 3.0 < 0.07) ? 1 : 0;
                float mid = (okB > 0 && abs(ly - 5) < 0.07) ? 1 : 0;
                float wear = smoothstep(0.25, 0.6, fbm(p * 6));
                float white = inX * max(inRow * sep, mid) * (0.65 + 0.35 * wear);
                alb = lerp(alb, float3(0.92, 0.92, 0.88), white);

                // zute trake: juzna na 3, pa izmedju blokova na 19.5 + 17k
                float k2 = clamp(round((p.y - 19.5) / 17.0), 0, _Blocks - 1);
                float lane = min(abs(p.y - 3), abs(p.y - (19.5 + 17.0 * k2)));
                float yellow = (lane < 0.08 && frac(p.x / 2.0) < 0.5) ? 1 : 0;
                alb = lerp(alb, float3(0.95, 0.75, 0.12), yellow * (0.7 + 0.3 * wear));

                // ---------- mokro (tek oprano) ----------
                // vrijeme pranja je u g (nizi bajt) i b (visi bajt), u desetinkama sekunde
                float4 st = SAMPLE_TEXTURE2D(_Mask, my_point_clamp_sampler, i.uv);
                float stamp = round(st.g * 255) + round(st.b * 255) * 256;
                float age = fmod(_WetNow - stamp + 65536.0, 65536.0) * 0.1;
                // tek oprano: tamnije, jako sjajno, pa se polako susi (8 s, prvo rubovi)
                float dry = age / 8.0 + (fbm(p * 3.0) - 0.5) * 0.25;
                float wet = saturate(1 - dry);
                wet = wet * wet * (3 - 2 * wet);
                alb *= lerp(1.0, 0.7, wet);
                gloss = lerp(gloss, 0.95, wet);
                // pjena odmah iza mlaza: bijeli mjehurici koji se brzo raspadnu
                float foamT = saturate(1 - age / 1.3);
                float bub = smoothstep(0.52, 0.66, fbm(p * 11.0 + age * 0.4)) * smoothstep(0.35, 0.7, noise(p * 60.0));
                float foam = foamT * foamT * bub;
                alb = lerp(alb, float3(0.93, 0.95, 0.97), foam * 0.85);
                gloss = lerp(gloss, 0.55, foam);

                // ---------- blato ----------
                float mt = MudT(i.uv, p);
                float a = smoothstep(0.325, 0.345, mt);
                float thick = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.uv).a;   // vise slojeva = tamnije, mokrije blato
                // tamni mokri rub blata uz ociscenu granicu (jasna linija gdje je cisto)
                float rim = a * (1 - smoothstep(0.345, 0.43, mt));
                float3 mudLight = float3(0.62, 0.47, 0.27), mudDark = float3(0.36, 0.25, 0.13);
                float3 mud = lerp(mudLight, mudDark, fbm(p * 2.2));
                mud *= 0.8 + 0.4 * fbm(p * 11.0);
                mud = lerp(mud, mud * 0.55, step(0.93, hashT(p * 25)) * 0.7);   // kamencici
                float moist = smoothstep(0.45, 0.7, fbm2(p * 1.7));
                mud *= lerp(1.0, 0.75, moist);
                mud = lerp(mud, mudDark * 0.55, saturate(thick * 1.4));
                alb = lerp(alb, mud, a);
                alb = lerp(alb, mudDark * 0.5, rim * 0.6);
                gloss = lerp(gloss, lerp(0.2, 0.55, moist) + thick * 0.25, a);

                // ---------- normala iz visine ----------
                float e = 0.03;
                float2 du = float2(e / _Lot.x, 0), dv = float2(0, e / _Lot.y);
                float h0 = Height(i.uv, p);
                float hx = Height(i.uv + du, p + float2(e, 0));
                float hz = Height(i.uv + dv, p + float2(0, e));
                float3 n = normalize(float3((h0 - hx) / e, 1, (h0 - hz) / e));

                // ---------- svjetlo ----------
                alb = pow(alb, 2.2);   // u linearni prostor
                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                Light L = GetMainLight(sc);
                // sjena nikad potpuno crna, a svjetlo malo "omotano" da pod ne bude taman
                float atten = lerp(0.45, 1.0, L.shadowAttenuation) * L.distanceAttenuation;
                float ndl = saturate(dot(n, L.direction) * 0.75 + 0.25);
                float3 amb = max(SampleSH(n), float3(0.28, 0.3, 0.34));
                float3 col = alb * (L.color * ndl * atten + amb);

                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 h = normalize(L.direction + v);
                float specPow = exp2(4 + gloss * 7);
                float spec = pow(saturate(dot(n, h)), specPow) * gloss * gloss * (specPow + 8) / 25.0;
                col += L.color * spec * atten * 0.35;
                // nebo se odbija u mokrom
                float fres = pow(1 - saturate(dot(n, v)), 5);
                col += amb * fres * gloss * 0.35;

                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert (float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half frag () : SV_Target { return 0; }
            ENDHLSL
        }

    }
}
