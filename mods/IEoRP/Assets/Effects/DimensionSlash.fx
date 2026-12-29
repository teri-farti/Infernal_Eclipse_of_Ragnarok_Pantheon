sampler2D scene : register(s0);
float4 segment;
float2 extent;
float cutStrength;
// Pixel centre, apparent radius and time in seconds. Zero radius disables lensing.
float4 gravity;
float4 observer; // protected player centre, zoom and maximum deflection in world pixels

float4 Slice(float2 uv : TEXCOORD0) : COLOR0
{
    float2 px = uv * extent;
    float zoom = max(.01, observer.z);
    float2 delta = px - gravity.xy;
    float radius = max(1.0, length(delta));
    float r = radius / max(1.0, gravity.z);
    float2 radial = delta / radius;
    float2 tangent = float2(-radial.y, radial.x);
    // Trace a bent sample into the live scene. Keep the centre, player
    // and outer screen boundary stable, including ultrawide and zoom.
    float mask = smoothstep(.96, 1.18, r) * (1.0 - smoothstep(1.4, 3.9, r));
    mask *= smoothstep(48, 128, length(px - observer.xy) / zoom);
    float2 border = min(px, extent - px);
    mask *= smoothstep(0, 68 * zoom, min(border.x, border.y));
    float drag = .37 + .15 * sin(5.5 * r - gravity.w * 3);
    float2 shift = (-radial + tangent * drag) * (mask * observer.w * zoom / max(1, r*r*.52));
    uv += shift / extent;
    float2 v = uv * extent - segment.xy;
    float2 axis = segment.zw * rsqrt(max(dot(segment.zw, segment.zw), 1.0));
    float2 normal = float2(-axis.y, axis.x);
    float along = dot(v, axis);
    float edge = saturate(min(along, length(segment.zw) - along) * 0.02);
    float d = dot(v, normal);
    float band = saturate(1.0 - abs(d) / 58.0);
    float offset = cutStrength * edge * band * band * clamp(d, -1.0, 1.0);
    return tex2D(scene, saturate(uv + (axis * 8.0 + normal * 2.0) * offset / extent));
}
technique Rift { pass Cut { PixelShader = compile ps_3_0 Slice(); } }
