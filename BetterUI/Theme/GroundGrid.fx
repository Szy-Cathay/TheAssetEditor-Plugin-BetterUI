// Parameter names and the Grid pass match AE's GridRenderItem in all 3D views.
float4x4 World;
float4x4 View;
float4x4 Projection;
float3 CameraPosition;
float3 GridColor;
float CameraDistance;
int IsOrthographic;

struct GroundVertex
{
    float4 position : SV_POSITION;
    float2 ground : TEXCOORD0;
};

GroundVertex ProjectGround(float3 vertex : POSITION0)
{
    GroundVertex result;
    float4 world = mul(float4(vertex, 1.0), World);
    result.position = mul(mul(world, View), Projection);
    result.ground = world.xz;
    return result;
}

// Integrate a smooth filter across both edges. Narrow lines keep their energy
// as they move between pixel centres, even when the two edge transitions overlap.
float2 Coverage(float2 pixels, float halfWidth)
{
    return smoothstep(-0.85, 0.85, halfWidth - pixels)
         - smoothstep(-0.85, 0.85, -halfWidth - pixels);
}

float GridLayer(float2 p, float2 pixelsPerUnit, float interval, float halfWidth)
{
    float2 spacing = pixelsPerUnit * interval;
    float2 nearest = abs(frac(p / interval + 0.5) - 0.5);
    // Fade each family of parallels independently when foreshortened.
    float2 lines = Coverage(nearest * spacing, halfWidth) * smoothstep(2.5, 8.0, spacing);
    return max(lines.x, lines.y);
}

float4 ShadeGround(GroundVertex input) : COLOR0
{
    float2 p = input.ground;
    float2 dx = ddx(p);
    float2 dy = ddy(p);
    // Euclidean length avoids thickening lines at diagonal viewing angles.
    float2 pixelsPerUnit = rsqrt(max(dx * dx + dy * dy, 1e-12));
    float fine = GridLayer(p, pixelsPerUnit, 1.0, 0.48);
    float major = GridLayer(p, pixelsPerUnit, 5.0, 0.64);
    float2 axes = Coverage(abs(p) * pixelsPerUnit, 0.90);

    float distanceXZ = length(p - CameraPosition.xz);
    float fade = 1.0 - smoothstep(0.7, 4.5, distanceXZ / max(CameraDistance, 0.001));
    if (!IsOrthographic)
        fade *= smoothstep(0.015, 0.14, abs(CameraPosition.y) / max(distanceXZ, 0.001));

    // AE composites a premultiplied frame. Blend the axes continuously across
    // grid intersections and attenuate RGB along with coverage at every edge.
    float4 ink = float4(GridColor, 1.0) * max(fine * 0.22, major * 0.36);
    ink = lerp(ink, float4(0.39, 0.59, 0.98, 1.0), axes.x * 0.88);
    ink = lerp(ink, float4(0.94, 0.38, 0.38, 1.0), axes.y * 0.88);
    ink *= fade;
    clip(ink.a - 0.001);
    return ink;
}

technique Grid
{
    pass Ground
    {
        VertexShader = compile vs_4_0 ProjectGround();
        PixelShader = compile ps_4_0 ShadeGround();
    }
}

// The three retarget footprints use the grid's pixel coverage filter. Each
// quad carries coordinates relative to its original circle, in units of radius.
struct RingVertex
{
    float4 position : SV_POSITION;
    float2 local : TEXCOORD0;
    float4 color : COLOR0;
};

RingVertex ProjectRing(float3 vertex : POSITION0, float4 color : COLOR0, float2 local : TEXCOORD0)
{
    RingVertex result;
    result.position = mul(mul(float4(vertex, 1.0), View), Projection);
    result.local = local;
    result.color = color;
    return result;
}

float4 ShadeRing(RingVertex input) : COLOR0
{
    float distance = length(input.local) - 1.0;
    float gradient = length(float2(ddx(distance), ddy(distance)));
    float pixels = abs(distance) / max(gradient, 1e-6);
    float coverage = Coverage(pixels.xx, 0.78).x;
    clip(coverage - 0.001);
    return input.color * (0.87 * coverage);
}

technique Retarget
{
    pass Ring
    {
        VertexShader = compile vs_4_0 ProjectRing();
        PixelShader = compile ps_4_0 ShadeRing();
    }
}
