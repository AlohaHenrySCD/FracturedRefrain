// S0 is the finished world, before the UI. Mirror the real tiles and players.
sampler scene : register(s0);
sampler train : register(s1);
float2 uDirection; // waterline and height of one tile
float uProgress;   // time within the visit cycle
float uOpacity;
float2 uImageOffset; // train left and width, normalized to viewport
float uIntensity;

float4 MirrorPS(float2 uv : TEXCOORD0) : COLOR0
{
    float4 original = tex2D(scene,uv);
    float d = (uv.y-uDirection.x)/max(uDirection.y,.0001);
    float t = uProgress*20;
    float swing = sin(d*5.7+t*1.68+uv.x*16)*.55 + sin(d*14.5-t*.87+uv.x*53)*.45;
    float2 drift = float2(swing*.00026*(1+d),swing*.00023*(1+.31*d));
    float2 src = float2(uv.x,2*uDirection.x-uv.y)+drift;
    float3 reflected = tex2D(scene,saturate(src)).rgb;
    float3 tint = float3(.56,.68,.82);
    float light = saturate((reflected.r-reflected.b)*2.3);
    // Reject bright open sky so its horizon doesn't repeat under the wall.
    float silhouette = 1-smoothstep(.25,.42,reflected.g);
    float coverage = max(max(silhouette,light),1-smoothstep(.7,1.2,d));
    float3 water = lerp(original.rgb,reflected*lerp(tint,1,light),coverage*.73*(1-smoothstep(5,15,d)));
    float2 pos = float2((uv.x+drift.x-uImageOffset.x)/max(.01,uImageOffset.y),.691+(d-1)*.00794+drift.y);
    float4 carriage = tex2D(train,saturate(pos));
    water = lerp(water,carriage.rgb,carriage.a*uIntensity*step(0,pos.x)*step(pos.x,1));
    return float4(lerp(original.rgb,water,step(0,d)*uOpacity),original.a);
}

technique SeaMirror
{
    pass Reflection { PixelShader = compile ps_3_0 MirrorPS(); }
}
