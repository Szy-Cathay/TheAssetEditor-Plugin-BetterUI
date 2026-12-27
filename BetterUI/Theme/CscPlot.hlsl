// WPF post-process for the two dark, opaque drawing surfaces in CSC's light theme.
// Preserve channel hues. Raise the contrast of the ruler and keep out-of-range shading darker.
sampler2D source : register(s0);
float4 main(float2 uv : TEXCOORD) : COLOR
{
    float4 pixel = tex2D(source, uv);
    float spread = max(max(pixel.r, pixel.g), pixel.b) - min(min(pixel.r, pixel.g), pixel.b);
    float neutral = saturate((0.1 - spread) * 19);
    float value = dot(pixel.rgb, float3(0.30, 0.55, 0.15));
    float shade = min(1.108 - 1.26 * value, 0.70 + 2.3 * value);
    float3 paper = saturate(shade + float3(0.00, 0.005, 0.018));
    return float4(lerp(pixel.rgb * 0.81, paper * pixel.a, neutral), pixel.a);
}
