sampler2D scene : register(s0);
float4 segment;
float2 extent;
float cutStrength;

float4 Slice(float2 uv : TEXCOORD0) : COLOR0
{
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
