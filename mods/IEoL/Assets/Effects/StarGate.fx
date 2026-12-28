sampler2D nebula : register(s0);
float4 timeAspect;
float3 palette;
float2 parallax;

float stroke(float d, float k) { return saturate(1.0 - abs(d) * k); }

float4 Gate(float2 uv : TEXCOORD0) : COLOR0
{
    float t = timeAspect.x, fade = timeAspect.z, phase = timeAspect.w;
    float2 p = (uv - float2(.5, .37)) * float2(timeAspect.y, 1);
    float r = length(p);
    float2 dir = p / max(r, .001);
    float2 spin = float2(cos(t * .16), sin(t * .16));
    float2 q = float2(dot(p, spin), dot(p, float2(-spin.y, spin.x)));
    float well = stroke(phase - 4.0, 1);
    float nova = step(4.5, phase) * saturate((t - 17.0) * .34);
    float pulse = saturate(1.0 - abs(t - 20.0) * 1.5) * step(4.5, phase);
    float crown = .144 + nova * .072;
    float rim = r - crown;
    float2 ray = (uv - .5) * float2(timeAspect.y, 1);
    float bend = .012 * stroke(rim, 5) + .04 * well * stroke(r, 1.6);
    float2 field = .5 + (ray - dir * bend + parallax) * float2(.45, 1) * min(.90, 2.00 / timeAspect.y);
    float3 dust = tex2D(nebula, field).rgb;
    float2 shear = float2(q.y, -q.x) * .086;
    float plume = tex2D(nebula, field + shear).b;
    float3 dusk = dust * (.57 + .62 * palette) + palette * plume * plume * .46;
    float caustic = saturate(1.0 - 4.4 * abs(rim));
    float rays = .18 + .44 * plume + .38 * dust.r;
    float dial = stroke(r - .277, 470) + stroke(r - .282, 810) + .53 * stroke(r - .412, 430);
    float gate = stroke(length(q * float2(1, 2.45)) - .41, 410)
               + stroke(length(q * float2(2.2, 1)) - .46, 490);
    float2 grid = p * 35 + float2(-t * .24, -t * .83);
    float h = frac(dot(floor(grid), float2(.6711, .2837)));
    float ash = step(.90, h) * stroke(length(frac(grid) - float2(h * .74, .45)), 7);
    float3 light = palette * (.115 * dial + .115 * gate + .53 * ash);
    float3 limb = lerp(float3(1,.60,.21), palette, .47);
    float3 corona = limb * (rays * caustic * caustic + .57 * stroke(rim, 49))
                  + float3(1,.91,.68) * stroke(rim, 245);
    float moon = length(p - float2(.26 * (1.0 - fade), 0.0));
    float cover = smoothstep(crown-.004, crown, moon);
    float3 sky = lerp(float3(.009,.005,.021), dusk + light + corona, cover);
    sky = lerp(sky, dusk + .36 * light, well);
    float seam = abs(p.x + .028 * abs(frac(p.y * 6.0) - .5) + .008 * abs(frac(p.y * 23.0) - .5));
    float crack = stroke(seam - .021 * nova, 380) * saturate(1.0 - fade + nova);
    sky += (palette + .28) * (.65 * crack + .59 * stroke(r - pulse * .85, 63) * pulse);
    return float4((sky + pulse * .19 * palette) * fade, fade);
}
technique Eclipse { pass Sky { PixelShader = compile ps_3_0 Gate(); } }
