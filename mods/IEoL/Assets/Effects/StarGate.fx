float4 timeAspect;
float3 palette;

float stroke(float d, float k) { return saturate(1.0 - abs(d) * k); }

float4 Gate(float2 uv : TEXCOORD0) : COLOR0
{
    float t = timeAspect.x;
    float fade = timeAspect.z;
    float phase = timeAspect.w;
    float2 p = (uv - float2(.5, .37)) * float2(timeAspect.y, 1);
    float r = length(p);
    float2 dir = p / max(r, .001);
    float2 spin = float2(cos(t * .17), sin(t * .17));
    float2 q = float2(dot(p, spin), dot(p, float2(-spin.y, spin.x)));
    float nova = step(4.5, phase) * saturate((t - 17.0) * .34);
    float pulse = saturate(1.0 - abs(t - 20.0) * 1.5) * step(4.5, phase);
    float seam = abs(p.x + .028 * abs(frac(p.y * 6.0) - .5) + .008 * abs(frac(p.y * 23.0) - .5));
    float fissure = stroke(seam - .021 * nova, 420) * saturate(1.0 - fade + nova + max(0, .8 - t));
    float crown = .128 + nova * .056;
    float rim = r - crown;
    float dial = stroke(r - .26, 520) + stroke(r - .269, 840) + stroke(r - .41, 500);
    float ticks = step(.87, frac(dot(dir, spin) * 36.0)) * stroke(r - .252, 92);
    float gate = stroke(length(q * float2(1, 2.2)) - .38, 580) +
                 stroke(length(q * float2(2.2, 1)) - .47, 580);
    float2 grid = p * 42.0 + float2(1.2, -t * .91);
    float h = frac(dot(floor(grid), float2(.6781, .2837)));
    float ash = step(.915, h) * stroke(length(frac(grid) - float2(h * .7, .45)), 9);
    float moon = length(p - float2(.26 * (1.0 - fade), 0.0));
    float halo = saturate(1.0 - 6.0 * abs(rim));
    float3 dusk = float3(.021, .014, .069) + palette * (.054 * max(0, p.y) + .12 * halo * halo);
    float3 light = palette * (.14 * dial + .25 * ticks + .18 * gate + .47 * ash + .4 * fissure);
    light += float3(1,.70,.28) * (.44 * stroke(rim, 180) + .26 * stroke(rim, 38));
    light += palette * .36 * stroke(r - pulse * .85, 72);
    float3 sky = lerp(float3(.012,.008,.031), dusk + light, smoothstep(crown-.004, crown, moon));
    return float4((sky + pulse * .17 * palette) * fade, fade);
}
technique Eclipse { pass Sky { PixelShader = compile ps_3_0 Gate(); } }
