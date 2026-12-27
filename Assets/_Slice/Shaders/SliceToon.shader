// 切片共用材質：頂點色當底色，A 當自發光，UV1 的平滑法線給描邊。
// 頂點色存的是 sRGB 數值，專案是 Linear，所以先轉線性。
Shader "Slice/Toon"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Emission ("Emission (vertex alpha)", Float) = 1.5
        _StepSoftness ("Toon step softness", Range(0.02, 1)) = 0.35
        _OutlineWidth ("Outline width (px at 1080p)", Float) = 2.5
        _OutlineColor ("Outline color", Color) = (0.05,0.045,0.06,1)
        _CharDim ("Night dimming of sky light (characters only)", Range(0, 1)) = 0
        _SelfLit ("Self lit", Range(0, 1)) = 0
        _HandY ("Hand starts below (object Y)", Float) = -0.2
        _GetsShadow ("Receives the long shadow (seats only)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _OutlineColor;
            float _Emission;
            float _StepSoftness;
            float _OutlineWidth;
            float _HandY;
            float _CharDim;
            float _SelfLit;
            float _GetsShadow;
        CBUFFER_END
        float _SliceCharDim;      // 全場共用：入夜後，角色身上的環境光和月光變暗多少（火光不變）
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #include "SliceLongShadow.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; half4 color : COLOR; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                return o;
            }

            // 兩階明暗，邊界留一點柔和
            half Toon (half ndl)
            {
                half s = _StepSoftness * 0.5;
                return 0.30 * saturate(ndl) + 0.70 * smoothstep(0.35 - s, 0.35 + s, ndl);
            }

            half4 frag (Varyings i) : SV_Target
            {
                half3 albedo = SRGBToLinear(i.color.rgb) * _BaseColor.rgb;
                half3 n = normalize(i.normalWS);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half atten = _SliceLit.w > 0.5 ? (_GetsShadow > 0.5 ? LongShadow(i.positionWS, n, i.positionCS.xy) : 1) : mainLight.shadowAttenuation; float3 from = _SliceLit.w > 0.5 ? _SliceLit.xyz : mainLight.direction;
                half3 light = SampleSH(n) + mainLight.color * (Toon(dot(n, from)) * atten);

                light *= 1 - _SliceCharDim * _CharDim;

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = n;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                for (uint d = 0; d < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); d++)
                {
                    Light dl = GetAdditionalLight(d, i.positionWS);
                    light += dl.color * (Toon(dot(n, dl.direction)) * dl.distanceAttenuation);
                }
                #endif
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light al = GetAdditionalLight(lightIndex, i.positionWS);
                    light += al.color * (Toon(dot(n, al.direction)) * al.distanceAttenuation);
                LIGHT_LOOP_END
                #endif

                return half4(lerp(albedo * light, albedo * _Emission, max(i.color.a, _SelfLit)), 1);
            }
            ENDHLSL
        }

        // 描邊：沿 UV1 平滑法線外推，只給角色用（材質可關掉這個 pass）
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float2 uv1 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            float3 DecodeOct (float2 uv)
            {
                float2 e = uv * 2 - 1;
                float3 n = float3(e, 1 - abs(e.x) - abs(e.y));
                if (n.z < 0) n.xy = (1 - abs(n.yx)) * float2(n.x >= 0 ? 1 : -1, n.y >= 0 ? 1 : -1);
                return normalize(n);
            }

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(DecodeOct(v.uv1));
                float2 dir = mul((float3x3)UNITY_MATRIX_VP, nWS).xy;
                dir.x *= _ScreenParams.x / _ScreenParams.y;           // 換成像素方向，寬度才會一致
                dir = dir / max(length(dir), 1e-5);
                float2 px = dir * _OutlineWidth * (_ScreenParams.y / 1080.0);
                o.positionCS.xy += px * 2.0 / _ScreenParams.xy * o.positionCS.w;
                return o;
            }
            half4 frag () : SV_Target { return _OutlineColor; }
            ENDHLSL
        }

        // 拿牌的手：只寫 stencil，不畫顏色；牌背遇到它就讓開。只有手的材質會打開這個 pass
        Pass
        {
            Name "HandStencil"
            Tags { "LightMode"="UniversalForwardOnly" }
            ColorMask 0 ZWrite Off Cull Off Offset -1, -1
            Stencil { Ref 1 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; float y : TEXCOORD0; };
            Varyings vert (float4 p : POSITION)
            {
                Varyings o; o.positionCS = TransformObjectToHClip(p.xyz); o.y = p.y; return o;
            }
            half4 frag (Varyings i) : SV_Target { clip(_HandY - i.y); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            float4 vert (Attributes v) : SV_POSITION
            {
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, _LightDirection)));
            }
            half4 frag () : SV_Target { return 0; }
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
            float4 vert (float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
