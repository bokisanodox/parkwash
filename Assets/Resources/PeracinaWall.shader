// betonski zid oko parkinga + blato iz maske (Walls.Map), mokro kad se opere, sjene
// uv.x = metri uz zid / duzina, uv.y = visina / visina zida
Shader "Peracina/Wall"
{
    Properties
    {
        _Mask ("Dirt mask", 2D) = "black" {}
        _Noise ("Noise", 2D) = "gray" {}
        _Len ("Wall length, height (m)", Vector) = (220, 3, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            SamplerState my_point_clamp_sampler;

            CBUFFER_START(UnityPerMaterial)
                float4 _Len;
                float4 _Mask_ST;
                float4 _Noise_ST;
                float _WetNow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float fbm (float2 p) { return SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p * 0.25).r; }
            float fbm2 (float2 p) { return SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p * 0.25 + 0.37).g; }
            float hashT (float2 p) { return SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 256.0).a; }

            float MudAmount (float2 uv, float2 p)
            {
                // blato malo curi prema dolje
                float m = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, uv).r;
                float t = m + (fbm(float2(p.x * 7.0, p.y * 2.5)) - 0.5) * 0.4;
                return smoothstep(0.325, 0.345, t);   // ostar rub kao na tlu
            }

            half4 frag (Varyings i) : SV_Target
            {
                float2 p = i.uv * _Len.xy;          // metri: uz zid, visina

                // ---------- beton ----------
                float c = 0.6 + 0.07 * fbm(p * 1.8) + (hashT(p * 60) - 0.5) * 0.06;
                c -= step(0.8, fbm2(p * 0.9)) * 0.04;                                 // mrlje
                float joint = abs(frac(p.x / 4.0 + 0.5) - 0.5) * 4.0 < 0.03 ? 0.72 : 1.0; // spojevi panela svaka 4 m
                float hole = step(length(frac(float2(p.x / 1.0, p.y / 0.75)) - 0.5), 0.035) * step(0.3, p.y);
                c *= joint * (1 - hole * 0.35);
                c *= lerp(0.82, 1.0, saturate(p.y / 0.35));                           // prljaviji pri dnu
                float3 alb = float3(c, c * 0.995, c * 0.97);
                float gloss = 0.08;

                // ---------- mokro ----------
                float4 st = SAMPLE_TEXTURE2D(_Mask, my_point_clamp_sampler, i.uv);
                float stamp = round(st.g * 255) + round(st.b * 255) * 256;
                float age = fmod(_WetNow - stamp + 65536.0, 65536.0) * 0.1;
                float wet = saturate(1 - age / 8.0);
                wet = wet * wet * (3 - 2 * wet);
                alb *= lerp(1.0, 0.72, wet);
                gloss = lerp(gloss, 0.85, wet);

                // ---------- blato ----------
                float a = MudAmount(i.uv, p);
                float thick = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.uv).a;
                float3 mudLight = float3(0.58, 0.44, 0.26), mudDark = float3(0.33, 0.23, 0.12);
                float3 mud = lerp(mudLight, mudDark, fbm(p * 2.2));
                mud *= 0.8 + 0.4 * fbm(float2(p.x * 11.0, p.y * 4.0));
                mud = lerp(mud, mudDark * 0.55, saturate(thick * 1.4));
                float rim = saturate(a * (1 - a) * 4);
                alb = lerp(alb, mud, a);
                alb = lerp(alb, mudDark * 0.6, rim * 0.25);
                gloss = lerp(gloss, 0.3 + thick * 0.25, a);

                // ---------- svjetlo ----------
                float3 n = normalize(i.normalWS);
                alb = pow(alb, 2.2);
                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                Light L = GetMainLight(sc);
                float atten = lerp(0.45, 1.0, L.shadowAttenuation) * L.distanceAttenuation;
                float ndl = saturate(dot(n, L.direction) * 0.7 + 0.3);
                float3 amb = max(SampleSH(n), float3(0.3, 0.32, 0.36));
                float3 col = alb * (L.color * ndl * atten + amb);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 h = normalize(L.direction + v);
                float specPow = exp2(4 + gloss * 7);
                col += L.color * pow(saturate(dot(n, h)), specPow) * gloss * gloss * (specPow + 8) / 25.0 * atten * 0.3;
                col += amb * pow(1 - saturate(dot(n, v)), 5) * gloss * 0.3;
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            float4 vert (A v) : SV_POSITION
            {
                float3 pw = TransformObjectToWorld(v.positionOS.xyz);
                float3 nw = TransformObjectToWorldNormal(v.normalOS);
                float4 c = TransformWorldToHClip(ApplyShadowBias(pw, nw, _LightDirection));
                #if UNITY_REVERSED_Z
                    c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return c;
            }
            half4 frag () : SV_Target { return 0; }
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
