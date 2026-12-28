sampler2D sky : register(s0);
float aspect;
float pixelSteps;
float2 orbit;

static const float Horizon = 0.156;
static const float Photon = 0.161;

// Project a thin inclined sheet and the two images of its far edge.
// The angle advances along each streamline, never across the rings.
float3 AccretionDisk(float2 p, float radius, out float opacity)
{
    float2 q = float2(0.984808 * p.x - 0.173648 * p.y, 0.173648 * p.x + 0.984808 * p.y);
    float2 sheet = q * float2(1.0, 7.4);
    float r = length(sheet);
    float2 dir = sheet / max(r, 0.001);
    float2 twice = float2(dir.x * dir.x - dir.y * dir.y, 2.0 * dir.x * dir.y);
    float turn = dot(twice, orbit);
    float edge = 1.0 - smoothstep(0.28, 0.71, r);
    float belt = edge * smoothstep(0.156, 0.195, r);
    float phase = r * 114.0 + 1.35 * turn;
    float bands = 0.5 + 0.5 * cos(phase);
    float thread = saturate(0.5 + 0.5 * cos(phase * 1.73 - turn));
    float flow = 0.27 + 0.35 * bands + 0.28 * thread * thread + 0.10 * turn;
    float beam = 0.94 - 0.28 * dir.x;
    float heat = belt * beam * (flow + 0.55 * (1.0 - smoothstep(0.18, 0.36, r)));

    float arc = length(q * float2(0.75, 1.0));
    float back = saturate(1.0 - abs(arc - 0.193) * 29.0) * saturate(8.0 * abs(q.y));
    float image = back * back * (q.y < 0.0 ? 0.79 : 0.35);
    heat += image * (0.75 + 0.25 * sin(arc * 535.0 + turn));

    // Analytical light falloff avoids blurring adjacent stars or the silhouette.
    float d = abs(radius - Photon);
    float rim = 1.0 - smoothstep(0.0008, 0.0031, d);
    float halo = saturate(1.0 - 13.0 * d);
    float light = heat + 0.23 * halo * halo * halo + rim * 1.05;
    opacity = saturate(max(belt * 3.0, max(back * 2.0, 1.0 - smoothstep(Photon, 0.176, radius))));
    return saturate(float3(1.58 * light, light * (0.46 + 0.38 * light),
                          light * (0.135 + 0.32 * light * light)));
}

float4 Lens(float2 uv : TEXCOORD0) : COLOR0
{
    float2 p = (uv - 0.5) * float2(aspect, 1.0);
    float radius = length(p);
    if (radius <= Horizon) return float4(0, 0, 0, 1);

    float bend = saturate(1.0 - (radius - Photon) / 0.13);
    float2 ray = uv - (uv - 0.5) * (0.22 * bend * bend * step(Photon, radius));
    float3 field = tex2D(sky, ray).rgb;
    if (radius > 0.72) return float4(field, 1);
    float opacity;
    float3 light = AccretionDisk(p, radius, opacity);
    if (pixelSteps > 0.0) light = floor(light * pixelSteps + 0.5) / pixelSteps;
    return float4(saturate(field * (1.0 - opacity) + light), 1.0);
}
technique Lensing { pass P0 { PixelShader = compile ps_3_0 Lens(); } }
