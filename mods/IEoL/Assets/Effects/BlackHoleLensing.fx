sampler2D sky : register(s0);
sampler2D paths : register(s1);
sampler2D plasma : register(s2);
float aspect;
float pixelSteps;
float2 orbit;

static const float Horizon = 0.315;
static const float Photon = 0.319;

// LightPaths stores rs/r along null geodesics. Decode AFTER interpolation
// so the two bytes of each sample behave like one 16-bit channel.
float2 Sheet(float2 pathUV, float angle)
{
    float invR = dot(tex2D(paths, pathUV).rg, float2(256.0, 1.0) / 257.0);
    float r = rcp(max(invR, 0.04));
    float cover = smoothstep(2.65, 3.29, r) * (1.0 - smoothstep(7.0, 14.0, r));

    // Two rates of advection, with a filtered layer for thin projected arcs.
    float s = log2(r);
    float3 flow = tex2D(plasma, float2(s * 0.25, angle - orbit.x)).rgb;
    float eddies = tex2D(plasma, float2(s * 0.25, angle - orbit.y)).g;
    float detail = 1.0 - smoothstep(0.7, 3.9, 78.0 * fwidth(s));
    float heat = lerp(flow.b, flow.r + eddies, detail);
    return float2(cover * pow(abs(3.4 * invR), 1.86) * heat, cover);
}

float Lorentzian(float x) { return rcp(1.0 + x * x); }

float3 AccretionDisk(float2 p, float radius, out float opacity)
{
    float2 q = float2(0.990268 * p.x - 0.139173 * p.y, 0.139173 * p.x + 0.990268 * p.y);
    float2 dir = normalize(q * float2(1.0, 1.0 / 0.115));
    float angle = atan2(dir.x, dir.y) / 6.2831853;
    float phi = acos(0.993365 * dir.y);
    float b = sqrt(saturate((radius - Horizon) / 1.28));
    float2 pathUV = (float2(b * 1023.0, phi * (512.0 / 6.2831853)) + 0.5) / float2(1024, 513);
    // Intersect the disk twice, half an orbit apart. The near side
    // obscures the underside wherever it is optically thick.
    float2 front = Sheet(pathUV, angle);
    float2 back = Sheet(pathUV + float2(0.0, 256.0 / 513.0), angle + 0.5);
    float side = q.x / radius;
    float heat = (front.x + 0.71 * back.x * (1.0 - front.y)) * pow(abs(1.0 - 0.43 * side), 1.62);
    heat += 0.13 * Lorentzian(q.y * 11.0) * (1.0 - 0.79 * side) * (1.0 - smoothstep(0.48, 1.37, radius));

    float d = radius - Photon;
    float halo = 0.21 * Lorentzian(d * 33.0) + 0.35 * Lorentzian(d * 139.0);
    float rim = 1.60 * Lorentzian(d * 670.0);
    float edge = 1.0 - smoothstep(1.04, 1.42, radius);
    heat = (heat + (halo + rim) * (1.0 - 0.44 * side)) * edge;
    // Reduce glare under the title and theme selector.
    heat *= 1.0 - 0.73 * smoothstep(0.32, 0.42, abs(p.y)) * (1.0 - smoothstep(0.21, 0.61, abs(p.x)));
    opacity = max(max(front.y, back.y), saturate((0.34 - radius) * 50.0)) * edge;
    float3 light = float3(heat, pow(abs(heat), 1.43), pow(abs(heat), 1.85));
    return 1.0 - exp2(-light * float3(3.08, 1.94, 1.15));
}

float4 Lens(float2 uv : TEXCOORD0) : COLOR0
{
    float2 p = (uv - 0.5) * float2(aspect, 1.0);
    float radius = length(p);
    if (radius <= Horizon) return float4(0, 0, 0, 1);

    float bend = saturate(1.0 - (radius - Photon) / 0.22);
    float2 ray = uv - (uv - 0.5) * (0.24 * bend * bend * step(Photon, radius));
    float3 field = tex2D(sky, ray).rgb;
    if (radius > 1.42) return float4(field, 1);
    float opacity;
    float3 light = AccretionDisk(p, radius, opacity);
    if (pixelSteps > 0.0) light = floor(light * pixelSteps + 0.5) / pixelSteps;
    return float4(saturate(field * (1.0 - opacity) + light), 1.0);
}
technique Lensing { pass P0 { PixelShader = compile ps_3_0 Lens(); } }
