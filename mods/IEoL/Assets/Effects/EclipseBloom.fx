sampler2D scene : register(s0);
float2 texel;

float4 Bloom(float2 uv : TEXCOORD0) : COLOR0
{
    float3 base = tex2D(scene, uv).rgb;
    float2 dx = float2(texel.x * 4.0, 0.0);
    float2 dy = float2(0.0, texel.y * 4.0);
    float3 halo = tex2D(scene, uv + dx).rgb + tex2D(scene, uv - dx).rgb;
    halo += tex2D(scene, uv + dy).rgb + tex2D(scene, uv - dy).rgb;
    halo += tex2D(scene, uv + dx + dy).rgb + tex2D(scene, uv - dx - dy).rgb;
    halo += tex2D(scene, uv + dx - dy).rgb + tex2D(scene, uv - dx + dy).rgb;
    float3 hdr = base + max(halo * 0.125 - 0.23, 0.0) * 0.75;
    float shade = 0.60 + 0.4 * saturate(abs(uv.x - 0.5) * 6.0);
    return float4(hdr * shade, 1.0);
}
technique Eclipse { pass P0 { PixelShader = compile ps_2_0 Bloom(); } }
