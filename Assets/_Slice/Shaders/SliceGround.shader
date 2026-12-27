
// 地面：明暗算法和 URP/Lit（粗糙、不反光）相同，多了「光照角度和影子角度分開」和長影子
Shader "Slice/Ground"
{
    Properties { _BaseColor ("Color", Color) = (1,1,1,1) _GetsShadow ("Receives the long shadow", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _GetsShadow;
            CBUFFER_END
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "SliceLongShadow.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };
            Varyings vert (float4 p : POSITION, float3 n : NORMAL) { Varyings o; o.positionWS = TransformObjectToWorld(p.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); o.normalWS = TransformObjectToWorldNormal(n); return o; }
            half4 frag (Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS), v = GetWorldSpaceNormalizeViewDir(i.positionWS), albedo = _BaseColor.rgb; half alpha = 1; BRDFData brdf; InitializeBRDFData(albedo, 0, 0, 0, alpha, brdf);
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS); half3 c = GlobalIllumination(brdf, (BRDFData)0, 0, SampleSH(n), 1, i.positionWS, n, v, uv);
                Light sun = GetMainLight(); if (_SliceLit.w > 0.5) { sun.direction = _SliceLit.xyz; sun.shadowAttenuation = _GetsShadow > 0.5 ? LongShadow(i.positionWS, n, i.positionCS.xy) : 1; } c += LightingPhysicallyBased(brdf, sun, n, v);
                InputData inputData = (InputData)0; inputData.positionWS = i.positionWS; inputData.normalWS = n; inputData.normalizedScreenSpaceUV = uv;
                #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                for (uint d = 0; d < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); d++) { Light dl = GetAdditionalLight(d, i.positionWS); c += LightingPhysicallyBased(brdf, dl, n, v); }
                #endif
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light al = GetAdditionalLight(lightIndex, i.positionWS); c += LightingPhysicallyBased(brdf, al, n, v);
                LIGHT_LOOP_END
                #endif
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _GetsShadow;
            CBUFFER_END
            float4 vert (float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
