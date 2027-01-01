// Coordinates are normalized to the full viewport. The same ray samples the
// cloud bank above and below the horizon. Distortion increases towards us.
sampler grain : register(s0);
sampler day : register(s1);
sampler dusk : register(s2);
sampler first : register(s3);
sampler blue : register(s4);
float4 weights;
float4 phase; // cycle, wind time, first light, local paintings enabled
float4 view;  // aspect, foot of seawall, horizontal parallax, night

float noise(float2 p)
{
    return tex2D(grain, frac(p / 256.0)).r;
}

float stars(float2 p, float size, float t)
{
    float2 grid = p * size;
    float2 seed = tex2D(grain, frac((floor(grid) + .5) / 256.0)).gb;
    float2 d = frac(grid) - .5 + (seed.yx - float2(.5,.95)) * float2(.61,6);
    float glint = saturate(1 - dot(d,d) * 170);
    return glint * glint * smoothstep(.902,.999,seed.x) * (.76 + .24 * sin(seed.y * 97 + t));
}

float4 HorizonPS(float2 uv : TEXCOORD0) : COLOR0
{
    const float horizon = .6514;
    float aspect = view.x;
    float depth = saturate((uv.y - horizon) / (1 - horizon));
    float wet = step(horizon, uv.y);
    float t = phase.y;
    float2 p = float2((uv.x - .5)*aspect + view.z, uv.y);
    float2 sea = float2(p.x * 14, sqrt(depth + .003) * 111);
    float wave = noise(sea + t*float2(.19,-.49)) - .5;
    float ripple = noise(sea * 2.7 - t * float2(.27,.58)) - .5;
    float swell = wave + .39*ripple;
    float2 ray = p;
    ray.y -= depth * .93;
    ray += depth * float2(.015*wave, .035*swell);
    float alt = saturate(1 - ray.y/horizon);
    float2 st = float2(.5+ray.x/1.778,ray.y);
    float2 wind = float2(.036,-.008)*t;
    float2 air = float2(ray.x,ray.y-.74)/(.65+.66*alt);
    float mass = noise(air*5-wind*.36);
    float lift = noise(air*12-wind);
    float detail = noise(air*31-wind*2.36);
    float density = .55*mass+.31*lift+.14*detail;
    float high = smoothstep(.07,.58,alt);
    float2 q = float2(.5 + .87*(st.x-.5), .01 + st.y*.805);

    q.y += high*((.5-density)*.048+.006*(detail-.5));
    q.x += high*(lift-.5)*.017;
    q.x -= (frac((phase.x+17)/120)-.54)*(.006+.116*alt+.056*high);
    q.x = 1 - abs(1-abs(q.x));
    // Only use sky. The horizon haze hides the lower edge of local skies.
    q.y = saturate(q.y);
    float3 color;
    if (phase.w > .5)
    {
        color = tex2D(day,q).rgb*weights.x + tex2D(dusk,q).rgb*weights.y
              + tex2D(first,q).rgb*weights.z + tex2D(blue,q).rgb*weights.w;
    }
    else
    {
        float billow = smoothstep(.42,.59, density+.15*noise(air*2)-.1*alt);
        float3 clear = float3(.16,.6,.91)*weights.x + float3(.37,.35,.67)*weights.y
                     + float3(.115,.256,.56)*weights.z + float3(.06,.14,.37)*weights.w;
        float3 cloud = float3(.91,.94,1)*weights.x + float3(1,.59,.54)*weights.y
                     + float3(.66,.49,.65)*weights.z + float3(.29,.32,.53)*weights.w;
        color = lerp(clear,cloud*(.68+.38*detail),billow);
    }
    float3 mist = weights.x*float3(.74,.89,.95)+weights.y*float3(1,.73,.65)
                + weights.z*float3(.91,.61,.63)+weights.w*float3(.42,.47,.67);
    color *= 1 + (density-.5)*.12*high;
    color = lerp(color,mist,.54*(1-smoothstep(0,.28,alt)));
    color += view.w*lerp(float3(.048,.088,.205),float3(.009,.019,.072),alt);
    color += phase.z*float3(.47,.203,.108)*saturate(1-abs(st.x-.73)*2.1-alt*2.7);
    float points = stars(ray,54,t*.71)+.49*stars(ray+1.14,89,t*.43);
    float clearNight = saturate(view.w+weights.w*.67+weights.z*.16);
    color += points * clearNight * float3(.78,.89,1) * smoothstep(.03,.22,alt);
    float3 water = color * lerp(float3(.77,.86,.92),float3(.54,.69,.85),depth);
    water += float3(.038,.068,.093)*(1-.88*view.w) + .049*swell*(.24+.76*depth);
    water += stars(p+float2(.74,swell*.002),42,t*.8)*clearNight*.57;
    // Isolated low swells. Break the crest into hairlines and let it dissolve.
    float front = frac(t/10.7);
    float band = depth - .17 - front*.89 - .031*noise(float2(p.x*4,t*.18));
    float foam = saturate(1-abs(band)*335)*saturate(2.5*wave+.53);
    water += foam*.18*smoothstep(0,.21,front)*(1-smoothstep(.68,1,front));
    water += .047*exp(-depth*84)*(1-.92*view.w);
    water = lerp(color*.91,water,smoothstep(0,.07,depth));
    water = lerp(water, mist * float3(.57,.68,.83), .18 * depth * (1-view.w));
    return float4(lerp(color,water,wet),1);
}

technique SeaHorizon
{
    pass Sky { PixelShader = compile ps_3_0 HorizonPS(); }
}
