sampler2D sky : register(s0);
float aspect;
float2 center;
float2 drift;

float4 Lens(float2 uv : TEXCOORD0) : COLOR0
{
    float2 p = (uv - center) * float2(aspect, 1.0);
    float dist = length(p);
    float inv = 1.0 / max(dist, 0.0001);
    float bend = min(0.18, 0.022 * inv);
    float2 ray = p * inv * float2(1.0 / max(aspect, 0.0001), 1.0);
    float2 sampleAt = uv - ray * bend;
    float3 field = tex2D(sky, sampleAt * 0.94 + 0.03 + drift).rgb;
    float rim = saturate(1.0 - abs(dist - 0.161) * 175.0);
    float corona = saturate(1.0 - abs(dist - 0.164) * 7.0);
    float3 glow = float3(0.65, 0.17, 0.08) * corona * corona + float3(1.0, 0.82, 0.48) * rim;
    return float4((field + glow) * saturate((dist - 0.152) * 175.0), 1.0);
}
technique Lensing { pass P0 { PixelShader = compile ps_2_0 Lens(); } }
