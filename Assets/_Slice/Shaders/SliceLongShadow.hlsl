// 太陽的長影子：角色著色器（只有坐墊會用到）和地面著色器共用
#ifndef SLICE_LONG_SHADOW
#define SLICE_LONG_SHADOW
float4 _SliceLit;         // xyz＝打在東西上的光從哪來，w＝1 才使用（影子的角度另外算）
float4 _SliceShadow;      // x＝腳邊模糊半徑 m，y＝末端模糊半徑 m，z＝多高的地方算末端 m，w＝末端剩多少
float _SliceShadowKept;   // 長影子還剩多少：1＝完整，0＝沒有
// 太陽的長影子，只畫在地面和坐墊。離人越遠越柔，最後三分之一變淡
half LongShadow (float3 pWS, float3 n, float2 pixel)
{
    #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    float3 L = _MainLightPosition.xyz; float4x4 M = _MainLightWorldToShadow[0]; float3 c = mul(M, float4(pWS + n * 0.012 + L * 0.004, 1)).xyz;
    if (any(c.xy < 0.002) || any(c.xy > 0.998)) return 1; float uvPerM = length(M[0].xyz), zPerM = length(M[2].xyz), turn = 6.2832 * InterleavedGradientNoise(pixel, 0), sum = 0, count = 0;
    for (int i = 0; i < 12; i++) { float a = i * 2.39996 + turn, r = sqrt((i + 0.5) / 12) * _SliceShadow.y; float d = SAMPLE_TEXTURE2D_LOD(_MainLightShadowmapTexture, sampler_PointClamp, c.xy + float2(cos(a), sin(a)) * r * uvPerM, 0).r;
    #if UNITY_REVERSED_Z
        if (d > c.z + 0.0001) { sum += d - c.z; count++; }
    #else
        if (d < c.z - 0.0001) { sum += c.z - d; count++; }
    #endif
    }
    if (count < 0.5) return 1; float high = saturate(sum / count / zPerM * L.y / _SliceShadow.z), radius = lerp(_SliceShadow.x, _SliceShadow.y, high) * uvPerM, open = 0;
    for (int k = 0; k < 24; k++) { float a = k * 2.39996 + turn, r = sqrt((k + 0.5) / 24) * radius; open += SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, float3(c.xy + float2(cos(a), sin(a)) * r, c.z)); }
    return 1 - (1 - open / 24) * lerp(1, _SliceShadow.w, smoothstep(0.66, 1, high)) * _SliceShadowKept;
    #else
    return 1;
    #endif
}
#endif
