// The world is the front of the print. The emulsion shows through the curled back.
sampler uImage0 : register(s0);
sampler uImage1 : register(s1); // sky
sampler uImage2 : register(s2); // clouds
sampler uImage3 : register(s3); // meadow and door
float uProgress;
float uOpacity;
float2 uDirection;

float4 LucidPageTurnPS(float2 uv : TEXCOORD0) : COLOR0
{
    float4 front = tex2D(uImage0, uv);
    float distance = dot(uv, float2(0.65, 0.35)) - uProgress;

    // On the back, horizontal distance follows the arc of the roll.
    float arc = saturate(distance * 9.0);
    float2 reflected = uv - uDirection * (arc * (0.052 + 0.082 * arc));
    float3 silver = tex2D(uImage0, saturate(reflected)).rgb;
    float density = dot(silver, float3(0.299, 0.587, 0.114));
    float highlight = saturate(1.0 - abs(arc - 0.26) * 2.5);
    float3 paper = float3(1.0, 0.96, 0.87) * (0.32 + density * 0.38 + 0.36 * highlight - arc * 0.16);

    // A second exposure below the paper, from the same pixel layers as the sky.
    float3 view = tex2D(uImage1, uv).rgb;
    float4 cloud = tex2D(uImage2, float2(uv.x, uv.y * 1.72 - 0.36));
    float4 hill = tex2D(uImage3, float2(uv.x, uv.y * 1.51 - 0.51));
    view = view * (1.0 - cloud.a) + cloud.rgb;
    view = view * (1.0 - hill.a) + hill.rgb;
    float shadow = saturate(1.0 - (distance - 0.111) * 13.0);
    float3 exposed = lerp(front.rgb, view, 0.43 + shadow * 0.49) * (1.0 - shadow * 0.41);
    float3 turn = lerp(paper, exposed, saturate((distance - 0.11) * 510.0));
    return float4(lerp(front.rgb, turn, saturate(distance * 480.0) * uOpacity), front.a);
}

technique Technique1
{
    pass LucidPageTurn
    {
        PixelShader = compile ps_2_0 LucidPageTurnPS();
    }
}
