sampler uImage0 : register(s0);
float uOpacity;
float uTime;

float SimpleNoise(float2 uv, float t)
{
    float n = sin(dot(uv, float2(12.9898, 78.233)) + t * 19.37) * 43758.5453;
    return frac(n) - 0.5;
}

float4 FilmProjectorNoirPS(float2 coords : TEXCOORD0) : COLOR0
{
    float4 orig = tex2D(uImage0, coords);

    // 1. Subtle 18fps projector frame flicker (gentle, keeps combat crisp)
    float flicker = 1.0 + sin(uTime * 17.0) * 0.018 + sin(uTime * 43.7) * 0.010;

    // 2. Classic Noir silver-halide luminance conversion (never washes screen white)
    float luma = dot(orig.rgb, float3(0.299, 0.587, 0.114));
    float sCurve = luma * luma * (3.0 - 2.0 * luma);
    float filmLuma = lerp(luma, sCurve, 0.34);
    filmLuma = saturate((filmLuma - 0.03) * 1.07) * flicker;

    // 3. Silver-halide tint: cool charcoal blacks -> warm ivory-silver highlights
    float3 shadowTint = float3(0.055, 0.058, 0.068);
    float3 highlightTint = float3(0.955, 0.945, 0.915);
    float3 noir = lerp(shadowTint, highlightTint, filmLuma);

    // 4. Organic fine film grain (ps_2_0 safe, zero preshader bugs)
    float grainT = floor(uTime * 18.0) * 0.137;
    noir += SimpleNoise(coords * 320.0, grainT) * 0.055;

    // 5. Delicate vertical moving film scratches
    float sx1 = frac(sin(floor(uTime * 8.0) * 12.9898) * 43758.5453);
    float sMask1 = (1.0 - smoothstep(0.0, 0.0018, abs(coords.x - sx1))) * 0.11;
    noir += sMask1;

    // 6. Soft oval vintage projector lens vignette (center crystal clear)
    float2 vigUV = coords - float2(0.5, 0.5);
    float distSq = dot(vigUV * float2(1.15, 1.05), vigUV * float2(1.15, 1.05));
    float vig = 1.0 - smoothstep(0.24, 0.72, distSq) * 0.42;
    noir = saturate(noir * vig);

    return float4(lerp(orig.rgb, noir, saturate(uOpacity)), orig.a);
}

technique Technique1
{
    pass FilmProjectorNoir
    {
        PixelShader = compile ps_2_0 FilmProjectorNoirPS();
    }
}
