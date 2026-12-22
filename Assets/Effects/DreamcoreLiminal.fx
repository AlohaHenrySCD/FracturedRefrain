sampler uImage0 : register(s0);
float2 uScreenResolution;
float2 uZoom;
float uOpacity;
float uTime;

float4 DreamcoreLiminalPS(float2 coords : TEXCOORD0) : COLOR0
{
    float3 lumW = float3(0.299, 0.587, 0.114);

    // 1. Stronger Y2K camcorder lens: slight wide-angle barrel curve + vivid edge red/cyan CA
    float2 centered = coords - 0.5;
    float r2 = dot(centered, centered);
    float2 lensUV = coords + centered * (r2 * (0.016 + 0.036 * uOpacity));
    float2 caOff = centered * (r2 * (0.0085 + 0.0185 * uOpacity));
    float4 origG = tex2D(uImage0, lensUV);
    float3 baseCol = float3(
        tex2D(uImage0, lensUV + caOff).r,
        origG.g,
        tex2D(uImage0, lensUV - caOff).b
    );
    float origLit = saturate((dot(baseCol, lumW) - 0.012) * 18.0);

    // 2. Lush wide soft-focus cyan-tinted halation / dream glow (pure ps_2_0)
    float2 screenPxSize = max(uScreenResolution * max(uZoom, float2(0.01, 0.01)), float2(1.0, 1.0));
    float2 d1 = (3.0 + 3.4 * uOpacity) / screenPxSize;
    float2 d2 = float2(d1.x, -d1.y);
    float3 blurCol = (
        tex2D(uImage0, lensUV + d1).rgb +
        tex2D(uImage0, lensUV - d1).rgb +
        tex2D(uImage0, lensUV + d2).rgb +
        tex2D(uImage0, lensUV - d2).rgb
    ) * 0.25;

    float glowAmt = saturate(dot(blurCol, lumW) - 0.20) * (0.42 + 0.34 * uOpacity);
    float3 dream = lerp(baseCol, blurCol, 0.15 + 0.12 * uOpacity);
    dream += (blurCol * float3(0.96, 1.08, 1.04) * glowAmt) * (1.0 - dream);

    // 3. High saturation + clean cyan Y2K color grading (no heavy dark-blue wash)
    float lumaD = dot(dream, lumW);
    dream = lerp(lumaD.xxx, dream, 1.0 + 0.38 * uOpacity)
        + float3(-0.024, 0.044, 0.035) * uOpacity;

    // 4. Crisp 90s/00s DV scanlines + gently breathing camcorder vignette
    float scan = sin(coords.y * screenPxSize.y * 1.5708);
    dream *= 1.0 + scan * (0.026 + 0.020 * uOpacity);
    float vig = 1.0 - saturate((r2 - 0.16 - 0.025 * sin(uTime * 1.6)) * 2.1) * (0.32 + 0.16 * uOpacity);
    dream = saturate(dream * vig);

    return float4(lerp(baseCol, dream, uOpacity * origLit), origG.a);
}

technique Technique1
{
    pass DreamcoreLiminal
    {
        PixelShader = compile ps_2_0 DreamcoreLiminalPS();
    }
}
