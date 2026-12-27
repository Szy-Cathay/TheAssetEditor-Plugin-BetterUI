// The CPU has already projected each endpoint and expanded it in viewport pixels.
// Interpolate with w = 1 so line widths are constant even for foreshortened bones.
struct BonePixel
{
    float4 position : SV_POSITION;
    float4 color : COLOR0;
    float2 offset : TEXCOORD0;
};

BonePixel ProjectBone(float3 position : POSITION0, float4 color : COLOR0, float2 offset : TEXCOORD0)
{
    BonePixel output;
    output.position = float4(position, 1.0);
    output.color = color;
    output.offset = offset;
    return output;
}

float4 ShadeBone(BonePixel input) : COLOR0
{
    // A segment has a signed offset along its normal. A joint has a radial offset.
    float radius = input.color.a * (255.0 / 16.0);
    float edge = radius - length(input.offset);
    // Keep the same silhouette. Tint only the selected rim gold so a small
    // joint stays bright even where the axis markers cross its center.
    float coverage = smoothstep(-0.65, 0.65, edge + 1.0);
    clip(coverage - 0.001);
    float fill = smoothstep(-0.65, 0.65, edge);
    float3 color = input.color.rgb * lerp(float3(0.97, 0.60, 0.0), float3(1, 1, 1), fill);
    return float4(color * coverage, coverage);
}

technique Skeleton
{
    pass Bones
    {
        VertexShader = compile vs_4_0 ProjectBone();
        PixelShader = compile ps_4_0 ShadeBone();
    }
}
