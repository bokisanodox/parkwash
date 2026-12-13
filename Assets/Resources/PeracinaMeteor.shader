// meteor: tamni kamen (_MainTex rgb) s uzarenim pukotinama (_MainTex a), pukotine svijetle (HDR) i pulsiraju
Shader "Peracina/Meteor"
{
    Properties
    {
        _MainTex ("Rock (rgb), cracks (a)", 2D) = "gray" {}
        _Glow ("Glow", Color) = (4, 1.4, 0.3, 1)
        _Pulse ("Pulse", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Glow;
                float _Pulse;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 pw : TEXCOORD2; };
            V vert (A v)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.pw = p.positionWS;
                o.n = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float3 n = normalize(i.n);
                Light L = GetMainLight();
                float ndl = saturate(dot(n, L.direction)) * 0.8 + 0.2;
                float3 rock = pow(t.rgb, 2.2);
                float3 col = rock * (L.color * ndl + 0.15);
                col += _Glow.rgb * t.a * _Pulse;
                float3 v = normalize(GetWorldSpaceViewDir(i.pw));
                col += _Glow.rgb * pow(1 - saturate(dot(n, v)), 3) * 0.35 * _Pulse;   // uzaren rub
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
