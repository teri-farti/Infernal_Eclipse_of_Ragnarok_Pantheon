sampler2D turbulence : register(s0);
float aspect;
float2 center;
float time;

float4 Disk(float2 uv : TEXCOORD0) : COLOR0
{
    float2 q = (uv - center) * float2(aspect, 1.0);
    float2 p = float2(0.9848 * q.x - 0.17365 * q.y, 0.17365 * q.x + 0.9848 * q.y);
    float dist = length(p);
    float inv = 1.0 / max(dist, 0.0001);
    // Inclined near sheet and the far side projected above the photon ring.
    float2 sheet = float2(p.x, (p.y - 0.024) * 6.2);
    float r = length(sheet);
    float front = saturate((p.y - 0.012) * 180.0 + (dist - 0.16) * 30.0);
    float arc = length(p * float2(0.8, 1.0));
    float lensed = saturate(1.0 - abs(arc - 0.18) * 32.0) * saturate(-p.y * 28.0);
    float disk = saturate((0.55 - r) * 3.2) * saturate((r - 0.155) * 52.0) * front;
    float a = p.x * inv;
    float2 stream = float2(a * 0.24 + time, lerp(r, arc * 4.0, lensed));
    float noise = tex2D(turbulence, stream * float2(1.0, 1.7)).r;
    float grain = tex2D(turbulence, stream * float2(2.0, 7.1) - time).g;
    float light = (disk + lensed) * (0.26 + 0.82 * noise + 0.66 * grain) * (1.05 - a * 0.35);
    float3 fire = lerp(float3(0.95, 0.20, 0.08), float3(1.0, 0.91, 0.63), saturate(light * 0.83));
    return float4(fire * light, 1.0);
}
technique Accretion { pass P0 { PixelShader = compile ps_3_0 Disk(); } }
