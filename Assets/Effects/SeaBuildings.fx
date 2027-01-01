// Premultiplied walls, tiles and furniture before the actors and UI.
sampler structures : register(s0);
float4 projection; // screen pixel at the centre of the quay, pixels per world pixel, tide phase
float2 viewport;

float4 BuildingReflection(float2 uv : TEXCOORD0) : COLOR0
{
    float2 world = (uv * viewport - projection.xy) / projection.z;
    float below = world.y - 23;
    if (below < 0) return 0;

    // Same two travelling ripples and lateral swell as the player and station.
    float x = world.x * (1672.0 / 3584.0) + 836;
    float d = below * (941.0 / 2016.0);
    float t = projection.w;
    float a = sin(.71*d + .067*x - 5*t) + .56*sin(1.21*d - .074*x - 7*t);
    float swell = sin(.17*d - 2*t + .024*x);
    float spread = smoothstep(0, 12, below);
    float drift = (1.48*a + 1.1*swell) * spread;
    float vertical = (1.4*a + .7*sin(.46*d + .029*x + 3*t)) * spread;
    float2 source = projection.xy + float2(world.x + drift, -below + vertical) * projection.z;

    float depth = smoothstep(8, 255, below);
    float2 blur = float2(.72 + 2.9*depth, .46 + depth) * projection.z;
    float4 image = tex2D(structures, source / viewport) * .4;
    image += .18 * (tex2D(structures, (source + blur) / viewport)
                  + tex2D(structures, (source - blur) / viewport));

    blur *= float2(1.65, -1);
    image += .12 * (tex2D(structures, (source + blur) / viewport)
                  + tex2D(structures, (source - blur) / viewport));

    // Let the existing sea show through. Warm lamps keep a little more colour.
    float warm = saturate(2*(image.r - image.b) + image.g - .52*image.a);
    image.rgb *= lerp(float3(.60,.70,.87), float3(1,.92,.76), warm);
    float opacity = (.51 + .065*a + .16*warm) * (1 - .7*depth) * (1 - smoothstep(260,610,below));
    return image * opacity * saturate(source.y);
}

technique SeaBuildings
{
    pass Reflection { PixelShader = compile ps_3_0 BuildingReflection(); }
}
