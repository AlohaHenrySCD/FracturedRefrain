sampler uImage0 : register(s0);
float2 uScreenResolution;
float2 uZoom;
float2 uDirection;
float uOpacity;
float uProgress;

float4 LostArcadeEchoPS(float2 uv : TEXCOORD0) : COLOR0
{
    // Keep the original pixel and alpha at every position. Add only the bright
    // side of a contour, with the two colours separating towards the perimeter.
    float4 scene = tex2D(uImage0, uv);
    float2 axis = uv - 0.5;
    float edge = saturate((dot(axis, axis) - 0.065) * 4.5);
    float2 pixel = 1.0 / max(uScreenResolution * uZoom, 1.0);
    float2 shift = pixel * (axis * (5.0 + uProgress * 3.0) + uDirection);
    float3 warm = tex2D(uImage0, saturate(uv + shift)).rgb;
    float3 cool = tex2D(uImage0, saturate(uv - shift * 0.65)).rgb;
    float3 halo = tex2D(uImage0, saturate(uv + shift * 1.8)).rgb;
    float3 echo = max(warm - scene.rgb, 0.0) * float3(0.52, 0.09, 0.15)
                + max(cool - scene.rgb, 0.0) * float3(0.15, 0.12, 0.46)
                + max(halo - scene.rgb, 0.0) * float3(0.16, 0.04, 0.09);
    float3 colour = scene.rgb * (1.0 - float3(0.10, 0.20, 0.12) * edge) + echo;
    return float4(lerp(scene.rgb, saturate(colour), edge * uOpacity), scene.a);
}

technique Technique1
{
    pass LostArcadeEcho
    {
        PixelShader = compile ps_2_0 LostArcadeEchoPS();
    }
}
