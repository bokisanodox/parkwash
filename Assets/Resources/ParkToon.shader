// modeli iz ParkModels.bytes: boja iz tocaka mesha (vec sa sjenom u udubljenjima), alfa = koliko svijetli sama.
// uv.x = sjaj (0 mat, 1 lak/staklo). svjetlo: sunce scene + ambijent scene + odsjaj neba + rub, magla scene
Shader "Peracina/ParkToon"
{
    Properties { _Flash ("Bljesak kad ga pogodi mlaz", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        CBUFFER_START(UnityPerMaterial)
        float _Flash;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct V { float4 positionCS : SV_POSITION; float4 color : COLOR; float3 n : TEXCOORD0; float3 pw : TEXCOORD1; float gloss : TEXCOORD2; float fog : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pw = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.pw);
                o.n = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.gloss = v.uv.x;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                float3 n = normalize(i.n);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.pw));
                float3 L = sun.direction;
                float nl = saturate(dot(n, L)) * sun.shadowAttenuation;
                // malo mekse sjencanje (crtani izgled): rub sjene nije tvrd
                nl = smoothstep(0.0, 0.85, nl);
                float3 amb = SampleSH(n);
                float3 col = i.color.rgb * (amb * 1.15 + sun.color * nl);
                float3 v = _WorldSpaceCameraPos - i.pw;
                float d = length(v);
                v /= max(d, 1e-3);
                float3 h = normalize(L + v);
                float gl = saturate(i.gloss);
                float sp = pow(max(dot(n, h), 1e-4), 30.0 + 90.0 * gl) * gl * 1.1 * step(0.001, nl);
                float fr = 1.0 - saturate(dot(n, v));
                fr = fr * fr * fr * fr;
                col += sun.color * sp;
                col += SampleSH(reflect(-v, n)) * (0.10 * gl + fr * (0.18 + 0.55 * gl));
                // svijetli sam: neon, farovi, izlozi (bloom ga uhvati)
                col = lerp(col, i.color.rgb * 3.0, i.color.a);
                col = lerp(col, float3(1, 0.95, 0.85), _Flash * 0.45);
                col = MixFog(col, i.fog * (1.0 - i.color.a * 0.6));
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
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert (A v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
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
            #pragma multi_compile_instancing
            float4 vert (A v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformWorldToHClip(TransformObjectToWorld(v.positionOS.xyz)); }
            half frag () : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
