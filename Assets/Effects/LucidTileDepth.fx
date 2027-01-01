sampler tiles : register(s0);
sampler materials : register(s1);
float4 frame;  // target dimensions, sub-tile origin
float4 grid;   // material map dimensions, world-aligned 4x4 cell origin
float4 motion; // player displacement for stone and other materials

float4 DepthPS(float2 uv : TEXCOORD0) : COLOR0
{
    float4 original = tex2D(tiles, uv);
    float2 p = floor(uv * frame.xy) + frame.zw;
    float2 cell = floor(p / 16);
    float4 id = tex2D(materials, (cell + .5) / grid.xy);
    if (original.a < .004 || id.a < .1)
        return original;

    float2 stepUV = 1 / frame.xy;
    float2 dx = float2(stepUV.x, 0), dy = float2(0, stepUV.y);
    float edge = min(min(tex2D(tiles, uv+dx).a, tex2D(tiles, uv-dx).a),
                     min(tex2D(tiles, uv+dy).a, tex2D(tiles, uv-dy).a));
    float2 shift = id.a < .75 ? motion.xy : motion.zw;
    float2 local = p - cell * 16;
    float2 wrap = frac((local - shift) / 16) * 16;
    float2 here = cell * 16 + wrap;
    float2 src = p - shift + 64 * (floor((p + grid.zw)/64) - floor((p + grid.zw - shift)/64));
    float4 other = tex2D(materials, (floor(src/16) + .5) / grid.xy);
    float2 sampleUV = (src - frame.zw + .5) * stepUV;
    float4 farColor = tex2D(tiles, sampleUV);
    float4 nearColor = tex2D(tiles, (here - frame.zw + .5) * stepUV);
    // A narrow ledge or slope may only have a few visible pixels on this row.
    float rowX = cell.x * 16 + frac((local.x - shift.x - floor(shift.y*.5)) / 16) * 16;
    float4 row = tex2D(tiles, (float2(rowX,p.y) - frame.zw + .5) * stepUV);
    float4 source = nearColor.a >= .5 * original.a ? nearColor : row;
    if (all(abs(id - other) < .001) && all(saturate(sampleUV) == sampleUV) && farColor.a >= .5 * original.a)
        source = farColor;
    float weight = edge > .5 * original.a && source.a >= .5 * original.a ? .78 : 0;
    // Native targets are already lit. Bound the contrast of borrowed grain
    // so a sunlit surface never reveals unlit underground tiles.
    float3 grain = clamp(source.rgb * (original.a / max(.004, source.a)), original.rgb * .48, original.rgb * 1.65);
    return float4(lerp(original.rgb, grain, weight), original.a);
}

technique LucidTileDepth
{
    pass Depth { PixelShader = compile ps_3_0 DepthPS(); }
}
