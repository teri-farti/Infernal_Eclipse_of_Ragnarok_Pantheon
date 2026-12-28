sampler2D sky : register(s0);
sampler2D paths : register(s1);
sampler2D plasma : register(s2);
sampler2D dust : register(s3);
float aspect;
float pixelSteps;
float texelHeight;
float2 orbit;   // base rotation, phase of the shear cycle
float4 pulse;   // inner flare, relative corona gain, external displacement xy
float3 drift;
float3 twinkle;

static const float Horizon = 0.315;

float Lorentzian(float x) { return rcp(1.0 + x * x); }

float3 StarLight(float2 p, float radius)
{
    // Thin-lens equation. Opposite sides of the critical curve image
    // the same small patch of sky with opposite parity. Keep the angular
    // magnification finite as a point star crosses the optical axis.
    float falloff = 1.0 - smoothstep(0.35, 0.93, radius);
    float lens = 1.0 - 0.1246 * falloff / (radius * radius);
    float2 ray = p * lens;
    ray += float2(-p.y, p.x) * (0.036 * falloff);
    ray += pulse.zw * falloff;
    float2 axis = float2(-1, 0.42);
    float3 farStars = tex2D(sky, ray * float2(0.48491, 0.86207) + drift.x * axis + 0.5).rgb;
    float3 mid = tex2D(dust, ray * float2(0.63202, 1.12360) + drift.y * axis + 0.31).rgb;
    float3 nearStars = tex2D(dust, ray * float2(0.35828, 0.63694) + drift.z * axis + 0.83).rgb;
    float3 stars = farStars * twinkle.x + mid * twinkle.y + nearStars * twinkle.z;
    return float3(0.012, 0.014, 0.042) + stars * (1.0 + 1.5 * falloff);
}

float2 Sheet(float coord, float angle)
{
    // The lookup stores log2(r/rs) mapped from [1.25,4] to [0,1].
    float inv = exp2(-1.25 - 2.75 * coord);
    float r = rcp(inv);
    float cover = smoothstep(2.65, 3.29, r) * (1.0 - smoothstep(7.0, 14.0, r));
    float inner = 3.4 * inv;
    float speed = inner * sqrt(inner); // Keplerian angular velocity ~ r^(-3/2)
    // Cross-fade two finite lengths of shear so the gas cannot wind up
    // into aliased lines after hours in the menu. Advect slightly inward.
    float2 velocity = float2(0.034 * speed, 0.22 - speed);
    float2 uv = float2(coord, angle - orbit.x);
    float2 phase = frac(orbit.y + float2(0, 0.5)) - 0.5;
    float3 a = tex2D(plasma, uv + velocity * (0.30 * phase.x)).rgb;
    float3 b = tex2D(plasma, uv + velocity * (0.30 * phase.y)).rgb;
    float3 flow = lerp(a, b, smoothstep(0.0, 0.5, abs(phase.x)));
    float detail = 1.0 - smoothstep(0.62, 3.97, 215.0 * fwidth(coord));
    float density = lerp(flow.g, flow.r, detail);
    float heat = 0.11 + 1.66 * density * density + 0.55 * flow.b * detail;
    heat *= 1.0 + pulse.x * inner * (0.12 + flow.b);
    return float2(cover * inner * inner * heat, cover);
}

float3 AccretionDisk(float2 p, float radius, out float opacity)
{
    float2 q = float2(0.990268 * p.x - 0.139173 * p.y, 0.139173 * p.x + 0.990268 * p.y);
    float angle = atan2(q.x * 0.115, q.y) / 6.2831853;
    float d = radius - Horizon;
    float b = sqrt(saturate(d / 1.28));
    // Both intersections of a Schwarzschild ray, packed in radix 255.
    // Linear interpolation commutes with the decode, including byte carries.
    float2 uv = (float2(b * 1023.0, abs(angle) * 2048.0) + 0.5) / float2(1024, 1025);
    float4 packed = tex2D(paths, uv);
    float2 s = packed.rb + (packed.ga - 1.0 / 255.0) / 255.0;
    float2 front = Sheet(s.x, angle);
    float2 back = Sheet(s.y, angle + 0.5);
    float side = q.x / radius;
    float beam = 1.0 - 0.52 * side;
    float heat = (front.x + 0.69 * back.x * (1.0 - front.y)) * beam * beam;

    // Scattered light has a broader lobe along the plane than above it.
    float halo = 0.115 * Lorentzian(d * 20.0) + 0.22 * Lorentzian(d * 101.0);
    float scatter = 0.094 * Lorentzian(q.y * 12.0) * (1.0 - smoothstep(0.48, 1.37, radius));
    float2 limb = (q + float2(0.50, 0)) * float2(5.5, 10.0);
    float bounce = 0.058 * Lorentzian((radius - 0.433) * 13.0) + 0.128 / (1.0 + dot(limb, limb));
    bounce *= beam * beam * (1.0 + pulse.y);
    heat += (halo + scatter) * beam * (1.0 + pulse.y) + bounce;
    float edge = 1.0 - smoothstep(1.04, 1.42, radius);
    float underText = smoothstep(0.32, 0.42, abs(p.y)) * (1.0 - smoothstep(0.21, 0.61, abs(p.x)));
    heat *= (1.0 - 0.83 * underText) * edge;
    opacity = max(max(front.y, back.y), saturate((0.34 - radius) * 50.0)) * edge;

    // A hot blue-white core peeks through the gold on the approaching limb.
    float cool = smoothstep(0.25, 0.97, -side) * smoothstep(1.05, 2.8, heat);
    // Let the densest knots approach white again instead of clipping to cyan.
    cool *= 1.0 - 0.82 * smoothstep(2.85, 5.2, heat);
    float red = smoothstep(-0.16, 0.96, side);
    float3 tone = float3(heat * 2.83, heat * sqrt(heat) * (1.68 - 1.42 * red),
                          heat * heat * (0.79 + 0.41 * red));
    float3 light = 1.0 - exp2(-tone);
    light = light * (1.0 - cool * float3(0.17, 0.067, 0)) + float3(0, 0, 0.15 * cool);

    light += bounce * edge * float3(0.022, 0.08, 0.23);

    // Keep the primary line at least one sample wide on a scaled target.
    float width = max(0.00040, texelHeight * 0.53);
    float rim = 1.12 * (1.0 - smoothstep(width * 0.5, width * 1.93, abs(d - 0.00135)));
    rim += 0.58 * Lorentzian((d - 0.0049) * 1300.0) + 0.23 * Lorentzian((d - 0.0091) * 920.0);
    return light + rim * float3(1.0, 0.92, 0.79);
}

float4 Lens(float2 uv : TEXCOORD0) : COLOR0
{
    float2 p = (uv - 0.5) * float2(aspect, 1.0);
    float radius = length(p);
    if (radius <= Horizon) return float4(0, 0, 0, 1);

    float3 field = StarLight(p, radius);
    if (radius >= 1.42) return float4(field, 1);
    float opacity;
    float3 light = AccretionDisk(p, radius, opacity);
    if (pixelSteps > 0.0) light = floor(light * pixelSteps + 0.5) / pixelSteps;
    return float4(saturate(field * (1.0 - opacity) + light), 1.0);
}
technique Lensing { pass P0 { PixelShader = compile ps_3_0 Lens(); } }

// World-space sprite. Keep the sky and terrain outside the disk transparent,
// and let the existing menu technique keep exclusive use of the menu targets.
float4 Well(float2 uv : TEXCOORD0, float4 tint : COLOR0) : COLOR0
{
    float2 p = (uv - .5) * float2(1024.0 / 360.0, 1.6);
    float radius = length(p);
    if (radius <= Horizon) return float4(0, 0, 0, tint.a);
    float opacity;
    float3 light = AccretionDisk(p, radius, opacity);
    opacity = max(opacity, max(light.r, max(light.g, light.b)));
    return float4(light, opacity) * tint * (1.0 - smoothstep(.49, .79, abs(p.y)));
}
technique Combat { pass P0 { PixelShader = compile ps_3_0 Well(); } }
