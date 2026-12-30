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
    float mask = smoothstep(1.0, 1.14, r) * (1.0 - smoothstep(2.1, 5.6, r));
    mask *= smoothstep(92, 238, length(px - observer.xy) / zoom);
    float2 border = min(px, extent - px);
    mask *= smoothstep(0, 68 * zoom, min(border.x, border.y));
    // Trace an inward image and a reversed, highly sheared secondary image
    // at the photon ring. Differential rotation winds the moving scene up.
    float inv = 1.0 / max(1.0, r);
    float wave = sin(8.0 * r - gravity.w * 5.8);
    float strength = mask * observer.w * zoom;
    float turn = inv * inv * (1.17 + .26 * wave);
    float2 shift = strength * (tangent * turn - radial * inv * (.83 + .12 * wave));
    float2 lensUV = uv + shift / extent;
    float ring = mask * (1.0 - smoothstep(1.16, 1.66, r));
    float2 mirror = px + radial * gravity.z * (2.1 - r) - tangent * strength * 1.9;
    uv = lensUV;
    float2 v = uv * extent - segment.xy;
    float2 axis = segment.zw * rsqrt(max(dot(segment.zw, segment.zw), 1.0));
    float2 normal = float2(-axis.y, axis.x);
    float along = dot(v, axis);
    float edge = saturate(min(along, length(segment.zw) - along) * 0.02);
    float d = dot(v, normal);
    float band = saturate(1.0 - abs(d) / 58.0);
    float offset = cutStrength * edge * band * band * clamp(d, -1.0, 1.0);
    uv += (axis * 9.0 + normal * 3.0) * offset / extent;
    float4 color = tex2D(scene, saturate(uv));
    if (gravity.z > 0.0) {
        float2 fringe = shift * .052 / extent;
        color.r = tex2D(scene, saturate(uv + fringe)).r;
        color.b = tex2D(scene, saturate(uv - fringe)).b;
        float3 echo = tex2D(scene, saturate(mirror / extent)).rgb;
        color.rgb = lerp(color.rgb, echo * float3(.78, .95, 1.24), .48 * ring);
    }
    return color;
}
technique Rift { pass Cut { PixelShader = compile ps_3_0 Slice(); } }
