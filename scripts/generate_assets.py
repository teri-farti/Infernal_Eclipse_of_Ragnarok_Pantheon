"""Rebuild original Eclipse pixel art and legacy FNA effects. See docs/VISUALS.md."""
import argparse
import io
import math
import os
from pathlib import Path
import random
import shutil
import subprocess
import tempfile

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageOps

ROOT = Path(__file__).resolve().parents[1]
MODS = ROOT / "mods"
RP = MODS / "IEoRP" / "Assets"
OC = MODS / "IEoOC" / "Assets"
LIGHT = MODS / "IEoL" / "Assets"
RNG = random.Random(38271)
NEAREST = Image.Resampling.NEAREST
ART = {}
INK = "#0c091b"
METAL = "#302444"
GOLD = "#ffb54d"
BONE = "#fff2bc"
FIRE = "#fa5138"
ICE = "#69eff9"
IRIS = "#c888ff"
TINTS = (GOLD, FIRE, ICE, IRIS)


def save(path, image, scale=1):
    if scale != 1:
        image = image.resize((image.width * scale, image.height * scale), NEAREST)
    buffer = io.BytesIO()
    image.save(buffer, "PNG", compress_level=9)
    ART[path.with_suffix(".png")] = buffer.getvalue()


def canvas(w, h=None):
    im = Image.new("RGBA", (w, h or w))
    return im, ImageDraw.Draw(im)


def glow(rgb):
    return Image.fromarray(np.uint8(np.clip(rgb, 0, 255)))


def disk(draw, x, y, r, color, outline=None, thickness=1):
    draw.ellipse((x-r, y-r, x+r, y+r), color, outline, width=thickness)


def gem(d, x, y, r, fill, border=INK):
    d.polygon([(x, y-r), (x+r, y), (x, y+r), (x-r, y)], fill, border)
    if r > 2:
        d.line([(x-r+2, y), (x, y-r+2), (x+1, y-1)], BONE)


def flare(d, x, y, r, color):
    d.line((x-r, y, x+r, y), color)
    d.line((x, y-r, x, y+r), color)
    if r > 3:
        gem(d, x, y, r//2, BONE, color)


def edge(im, color=INK):
    base = Image.new("RGBA", im.size, color)
    base.putalpha(im.getchannel("A").filter(ImageFilter.MaxFilter(3)))
    return Image.alpha_composite(base, im)


# Narrow engraved capitals. Each byte is one row, left aligned to the
# individual glyph width. The two faces share the same hand-cut counters.
FONT = {
    "A": (6, "0c122121213f212133"), "C": (6, "1f212020202020211e"),
    "E": (6, "3f2120223e2220213f"), "F": (6, "3f2120223e22202030"),
    "G": (6, "1e212020272121211e"), "H": (6, "332121213f21212133"),
    "I": (3, "070202020202020207"), "K": (6, "332224283028242233"),
    "L": (5, "18101010101010111f"), "N": (6, "313129292525232323"),
    "O": (6, "1e212121212121211e"), "P": (6, "3e2121213e20202030"),
    "R": (6, "3e2121213e28242233"), "S": (6, "1f2120201e0101213e"),
    "T": (5, "1f150404040404040e"), " ": (3, "000000000000000000"),
}
BRASS = ("#522537", "#a3472c", "#e98129", "#ffc457", "#fff2af", "#fffcef")
STEEL = ("#211733", "#3b3155", "#655779", "#9289a6", "#d0c8ce")
EMBER = ("#631c42", "#ad2842", "#ee4732", "#ff8e36", "#ffda65", "#fff5c3")
TIDE = ("#1e2b63", "#275094", "#338ace", "#55dbe6", "#b2fff1", "#ffffff")
ASTRAL = ("#40245d", "#70399b", "#bf67d9", "#f699dc", "#ffe4ed", "#ffffff")


def letters(word, step, space, colors):
    length = sum(FONT[c][0]*step+space for c in word)-space
    im, d = canvas(length+1, 9*step)
    x = 0
    for letter in word:
        width, rows = FONT[letter]
        for j, bits in enumerate(bytes.fromhex(rows)):
            for i in range(width):
                if not bits & (1 << (width-1-i)):
                    continue
                a, b = x+i*step, j*step
                tone = (4, 4, 3, 3, 2, 2, 2, 3, 4)[j]
                d.rectangle((a, b, a+step, b+step-1), colors[tone])
                # Join diagonal strokes at their inside corners.
                if j:
                    previous = bytes.fromhex(rows)[j-1]
                    bit = 1 << (width-1-i)
                    for dx, neighbor in ((0, bit*2), (step, bit//2)):
                        if previous & neighbor and not (previous & bit or bits & neighbor):
                            d.rectangle((a+dx-1, b-1, a+dx+1, b), colors[tone])
        x += width*step+space
    # Chisel just the exposed edges, never bevel the interior pixel joins.
    mask = im.getchannel("A")
    for x in range(im.width):
        for y in range(im.height):
            if not mask.getpixel((x, y)):
                continue
            if y == 0 or not mask.getpixel((x, y-1)):
                d.point((x, y), colors[5])
            elif step >= 3 and (x == 0 or not mask.getpixel((x-1, y))):
                d.point((x, y), colors[4])
    return im


def logo(folder, title, tint):
    im, d = canvas(376, 80)
    center = 188
    for side in (-1, 1):
        # Paired swept feathers, a diamond stop, and the two subtitle rules.
        for j, span in enumerate((84, 61, 38)):
            x, y = center+side*span, 6+j*4
            d.polygon([(center, y+1), (x, y-2), (x-side*9, y+2), (center, y+5)], BRASS[1])
            d.line((center, y+1, x, y-2), BRASS[3])
        x = center+side*175
        gem(d, x, 36, 7, BRASS[2], BRASS[0])
        gem(d, x, 36, 4, tint[3], BRASS[4])
        d.line((center+side*148, 64, x, 64), BRASS[2])
        gem(d, x, 64, 3, tint[3], BRASS[4])
    disk(d, center, 11, 10, INK, BRASS[2], 2)
    d.arc((179, 2, 197, 20), 135, 305, BRASS[4], 2)
    flare(d, 196, 6, 4, BRASS[5])
    for text, step, y, ramp in [("INFERNAL ECLIPSE", 3, 22, BRASS), (title, 2, 55, tint)]:
        word = letters(text, step, step+1, ramp)
        x = center-word.width//2
        shadow = Image.new("RGBA", word.size, ramp[0])
        shadow.putalpha(word.getchannel("A"))
        for depth in range(step, 0, -1):
            im.alpha_composite(shadow, (x, y+depth))
        im.alpha_composite(word, (x, y))
    save(folder / "Menu/Logo", edge(im), 2)


def stars(im, count, bright=False):
    d = ImageDraw.Draw(im)
    for _ in range(count):
        x, y = RNG.randrange(im.width), RNG.randrange(im.height)
        col = RNG.choice(["#9f9ecc", "#ffd6b0", "#ff9474", "#e7f2ff"])
        if RNG.random() < .045:
            flare(d, x, y, RNG.randint(1, 4), col)
        elif bright or RNG.random() < .28:
            d.point((x, y), col)
        else:
            d.point((x, y), RNG.choice(["#53516f", "#34304e", "#624456"]))


def ray_table():
    """Schwarzschild null orbits. u is Schwarzschild radius / distance.
    Start at the observer at infinity, with impact parameter b in units of
    viewport height. Resolve the steep deflection near the critical orbit
    with quadratic spacing. No numerical integration in the render loop.
    """
    b = .315 + 1.28*np.linspace(0, 1, 1024)**2
    u = np.zeros_like(b)
    velocity = (.315 * 2 / math.sqrt(27)) / b
    step = math.tau/512
    samples = [u.copy()]
    for _ in range(512):
        # Velocity Verlet for u'' + u = 3u^2/2. Stop when the ray escapes.
        velocity += .5*step*u*(1.5*u-1)
        u = np.maximum(0, u+step*velocity)
        velocity += .5*step*u*(1.5*u-1)
        samples.append(u)
    # Bake both plane crossings at the same projected azimuth. The shader
    # only needs one bilinear fetch and no inverse cosine or per-ray log.
    paths = np.array(samples)
    az = np.linspace(0, math.pi, 1025)[:, None]
    row = np.arccos(.993365*np.cos(az)) * (512/math.tau)
    j = row.astype(int)
    columns = np.arange(len(b))
    channels = []
    for offset in (0, 256):
        a = paths[j+offset, columns]
        c = paths[j+offset+1, columns]
        inv = np.maximum(.0625, a+(c-a)*(row-j))
        s = np.clip(-np.log2(inv), 1.25, 4)
        # Radix 255 with a nonzero low byte even in the PNG alpha channel.
        code = np.rint((s-1.25)/2.75*65025).astype(np.int32)
        channels.extend([code//255, 1+code%255])
    table = np.stack(channels, axis=2).astype(np.uint8)
    save(LIGHT / "Menu/LightPaths", Image.fromarray(table))
    return table


def filaments(s, a):
    """Tile in azimuth. Twist stretched cells along logarithmic spirals."""
    rng = np.random.default_rng(94261)

    def noise(x, y, radial, turns):
        # The grid repeats at a whole turn, including after domain warps.
        grid = rng.uniform(-1, 1, (turns, 256)).astype(np.float32)
        x, y = x*radial, y*turns
        i, j = np.floor(x).astype(np.int32), np.floor(y).astype(np.int32)
        x, y = x-i.astype(np.float32), y-j.astype(np.float32)
        x, y = x*x*(3-2*x), y*y*(3-2*y)
        lo = grid[j%turns, i%256]*(1-x)+grid[j%turns, (i+1)%256]*x
        hi = grid[(j+1)%turns, i%256]*(1-x)+grid[(j+1)%turns, (i+1)%256]*x
        return lo+(hi-lo)*y

    arm = a+.31*s
    spiral = np.cos(math.tau*3*arm+1.3*noise(s, a, 5, 6))
    cell = noise(s, arm, 9, 14)
    twist = noise(s+.037*cell, arm, 15, 24)
    # Opposing displacements fold the hot sheets back into cooler gaps.
    x = s+.025*cell+.011*twist+.008*spiral
    y = a-.033*twist+.012*noise(s, arm, 27, 38)
    x += .007*noise(x, y, 42, 43)
    # Narrow knots along hot magnetic filaments.
    x += .0048*noise(x, y, 55, 87) + .002*noise(x, y, 92, 175)
    y += .012*noise(x, y, 32, 54)
    clumps = noise(x, y, 18, 19)
    veins = noise(x, y, 51, 35)
    threads = noise(x, y, 115, 64)
    sparks = noise(x, y, 223, 123)
    ridge = (1-abs(veins+.3*threads))**4
    mean = .44+.071*spiral+.096*cell+.14*clumps
    hot = np.clip(.55*clumps+.52*veins+.25*spiral+.18*threads, 0, 1)**2
    fine = mean+.2*veins+.115*threads+.083*sparks+.20*(ridge-.35)+.37*hot
    return np.clip(np.stack([fine, mean, hot], axis=2), 0, 1)


def disk_sprite(paths):
    """Bake the same two images, colour shift and photon echoes for battery mode."""
    def sat(t):
        return np.clip(t, 0, 1)

    def smooth(t):
        t = sat(t)
        return t*t*(3-2*t)

    rows, cols = (np.mgrid[:1024, :1024].astype(np.float32)+.5)
    flow = filaments(1.25+2.75*cols/1024, rows/1024)
    save(LIGHT / "Menu/Plasma", glow(255*flow))

    y, x = (np.mgrid[-360:360, -1024:1024].astype(np.float32)+.5)/720
    b = np.hypot(x, y)
    u, v = x*.990268-y*.139173, y*.990268+x*.139173
    az = np.arctan2(u, v/.115)/math.tau
    col = 1023*np.sqrt(sat((b-.315)/1.28))
    row = abs(az)*2048
    i = np.minimum(col.astype(np.int32), 1022)
    j = np.minimum(row.astype(np.int32), 1023)
    dx, dy = col-i.astype(np.float32), row-j.astype(np.float32)

    def trace(offset):
        code = paths[..., offset].astype(np.float32)*255+paths[..., offset+1]-1
        a = code[j, i]*(1-dx)+code[j, i+1]*dx
        c = code[j+1, i]*(1-dx)+code[j+1, i+1]*dx
        return (a*(1-dy)+c*dy)/65025

    def sample_flow(s, a):
        # Match LinearWrap at half texels, especially along the compressed
        # underside where point sampling introduces broken, dotted streaks.
        x, y = s*1024-.5, a*1024-.5
        i = np.floor(x).astype(np.int32)
        j = np.floor(y).astype(np.int32)
        dx = (x-i.astype(np.float32))[..., None]
        dy = (y-j.astype(np.float32))[..., None]
        lo = flow[j%1024, i%1024]*(1-dx)+flow[j%1024, (i+1)%1024]*dx
        hi = flow[(j+1)%1024, i%1024]*(1-dx)+flow[(j+1)%1024, (i+1)%1024]*dx
        return lo*(1-dy)+hi*dy

    def sheet(s, side):
        r = np.exp2(1.25+2.75*s)
        envelope = smooth((r-2.65)/.64)*smooth((14-r)/7)
        gy, gx = np.gradient(s)
        detail = 1-smooth(((abs(gx)+abs(gy))*215-.62)/3.35)
        tex = sample_flow(s, az+side)
        density = tex[..., 1]+detail*(tex[..., 0]-tex[..., 1])
        energy = (.11+1.66*density*density+.55*tex[..., 2]*detail)
        return envelope * (3.4/r)**2 * energy, envelope

    primary, cover = sheet(trace(0), 0)
    secondary, back = sheet(trace(2), .5)
    side = u/b
    beam = 1-.52*side
    heat = (primary+.69*secondary*(1-cover))*beam*beam
    d = b-.315
    halo = .115/(1+(d*20)**2)+.22/(1+(d*101)**2)
    scatter = .094/(1+(v*12)**2)*smooth((1.37-b)/.89)
    heat += (halo+scatter)*beam
    bounce = (.058/(1+((b-.433)*13)**2)
              + .128/(1+(v*10)**2+((u+.50)*5.5)**2))
    heat += bounce*beam*beam
    heat *= 1-.83*smooth((abs(y)-.32)/.10)*(1-smooth((abs(x)-.21)/.4))
    edge = smooth((1.42-b)/.38)
    heat *= edge
    cool = smooth((-side-.25)/.72)*smooth((heat-1.05)/1.75)*(1-.82*smooth((heat-2.85)/2.35))
    red = smooth((side+.16)/1.12)
    tone = np.stack([heat*2.83, heat**1.5*(1.68-1.42*red),
                     heat*heat*(.79+.41*red)], axis=2)
    rgb = 1-np.exp2(-tone)
    rgb *= 1-cool[..., None]*[.17,.067,0]
    rgb[..., 2] += cool*.15
    rgb += (bounce*beam*beam*edge)[..., None]*[.022,.08,.23]
    rim = 1.1*(1-smooth((abs(d-.00135)-.00046)/.00115))
    rim += .58/(1+((d-.0049)*1300)**2)+.23/(1+((d-.0091)*920)**2)
    rgb += rim[..., None]*[1,.92,.79]
    rgb[b <= .315] = 0
    alpha = np.maximum.reduce([cover, back, sat((.34-b)*50)])*edge
    alpha = np.maximum(alpha, rgb.max(axis=2))
    disk_image = glow(255*rgb)
    disk_image.putalpha(glow(255*alpha))
    save(LIGHT / "Menu/Horizon", disk_image)


def space():
    for name, w, h, count in (("Starfield", 1280, 720, 2950), ("Stardust", 960, 540, 139)):
        sky, _ = canvas(w, h)
        stars(sky, count, name == "Stardust")
        save(LIGHT / "Menu" / name, sky)

    disk_sprite(ray_table())
    logo(LIGHT, "OF RAGNAROK PANTHEON", TIDE)


def obsidian():
    y, x = np.mgrid[:450, :800]
    r = np.hypot(x-191, y-201)
    a = np.arctan2(y-201, x-191)
    radial = np.sin(a*27) + .84*np.sin(a*77) + .48*np.sin(a*185)
    sky = [10, 8, 24] + np.exp(-((y-285)/115)**2)[..., None]*[59, 18, 30]
    sky += (np.exp(-np.abs(r-63)/(32+radial*5)))[..., None]*[216, 63, 21]
    sky += np.exp(-np.abs(r-63)/4)[..., None]*[186, 132, 60]
    im = glow(sky)
    stars(im, 950)
    d = ImageDraw.Draw(im)
    for radius in (78, 83, 106):
        d.arc((191-radius, 201-radius, 191+radius, 201+radius), 167, 368, "#aa5642")
    for n in range(12):
        t = n*math.tau/12
        gem(d, round(191+83*math.cos(t)), round(201+83*math.sin(t)), 3, GOLD)
    disk(d, 191, 201, 63, "#11091b", GOLD, 2)
    disk(d, 191, 201, 57, "#0b0816")
    d.arc((127, 137, 255, 265), 165, 310, BONE, 2)
    flare(d, 138, 165, 10, BONE)
    for layer, color in enumerate(("#592137", "#36172e", "#211329", "#110e21", "#090817")):
        path = []
        x = -5
        while x < 820:
            y = int(291+layer*33 + 18*math.sin(x*.035+layer*2) + RNG.randint(-20, 15))
            path.append((x, y))
            x += RNG.randint(6, 24)
        d.polygon([(-5, 455), *path, (825, 455)], color)
        for x, y in path:
            if RNG.random() > .54:
                h = RNG.randint(15, 58)
                d.polygon([(x-7, y+14), (x+1, y-h), (x+7, y-h+12), (x+9, y+18)], color)
                d.line((x-5, y, x+1, y-h), "#873138" if layer < 2 else "#462336")
    for _ in range(170):
        x, y = RNG.randrange(800), RNG.randint(310, 449)
        d.line((x, y, x-1, y+RNG.randint(0, 3)), RNG.choice(["#a53734", "#eb5c34", "#762630"]))
    save(RP / "Menu/Eclipse", im, 2)
    logo(RP, "OF RAGNAROK PANTHEON", BRASS)



def sentinel(tier):
    # All facets are plotted on the logical grid. No filtering before the final 2x scale.
    c = 35 if tier == 0 else 25
    im, d = canvas(2*c+1)
    p = (BRASS, EMBER, TIDE, ASTRAL)[tier]
    if tier == 0:
        for i in range(4):
            x, y = 2+3*i, 17+8*i
            pts = [(x, y-5), (x+17, y+1), (32, y-2), (25, y+15), (x+3, y+6)]
            d.polygon(pts, STEEL[0], INK)
            d.polygon([pts[0], pts[1], (x+9, y+6)], STEEL[2], INK)
            d.line([pts[0], (x+4, y+4), (23, y+12)], p[2], 2)
            d.line([(x+2, y-2), (x+6, y+3), (16+i*2, y+6)], p[4])
            gem(d, x+8, y+3, 3, EMBER[3], p[0])
        for x, y in ((5, 2), (16, 6), (27, 8)):
            d.polygon([(x, y), (x+4, y+9), (33, 25), (22, 30), (x+1, 16)], STEEL[1], INK)
            d.line([(x+1, y+4), (x+4, y+13), (25, 24)], p[3], 2)
            d.line([(x+1, y+2), (x+6, y+10), (28, 22)], BONE)
    elif tier == 1:
        # Split basalt hearth with a hot, stepped interior.
        for x, y in ((3, 13), (10, 4), (19, 1)):
            d.polygon([(x, y), (x+7, y+9), (25, 21), (18, 40), (x-2, y+19),
                       (x+1, y+9)], p[0], INK)
            d.line([(x, y+3), (x+4, y+13), (x+1, y+17), (x+8, y+24)], p[2], 3)
            d.line([(x+1, y+5), (x+5, y+13), (x+3, y+17)], p[4])
        d.polygon([(2, 27), (15, 31), (22, 45), (8, 41)], STEEL[1], INK)
        d.line([(4, 29), (10, 36), (18, 39)], p[3], 2)
    elif tier == 2:
        # A pearl set between two curling, forked fins.
        for i in range(3):
            y = 3+i*8
            d.polygon([(1, y), (12, y+6), (21, y+4), (23, 33), (9, y+13)], p[0], INK)
            d.line([(2, y+2), (11, y+8), (17, y+8)], p[3], 2)
            d.line([(5, y+3), (11, y+6), (18, y+5)], p[4])
        for j in range(3):
            d.arc((2+j*2, 25+j*2, 22-j, 47-j), 32, 235, p[2+j], 2)
        gem(d, 9, 36, 3, p[5], p[1])
        d.polygon([(25, 1), (16, 10), (25, 24)], p[3], INK)
    else:
        for j in range(3):
            d.arc((3+j*2, 4+j, 47-j*2, 46-j), 126, 234, p[j+1], 1)
        d.polygon([(25, 1), (16, 17), (1, 25), (17, 33), (25, 49)], STEEL[0], p[3])
        d.line([(25, 5), (19, 18), (6, 25), (21, 31), (25, 42)], p[4], 2)
        for x, y in ((5, 10), (8, 38), (14, 6)):
            flare(d, x, y, 4, p[3])
    # Layered breastplate. Keep the centre socket clear for the moving pupil.
    for i in range(3):
        y = 2*c - 3 - 4*i
        d.polygon([(c-14, y-13), (c, y-10), (c, y+1)], STEEL[1], INK)
        d.line((c-12, y-10, c, y), p[2], 2)
        d.line((c-10, y-9, c, y-2), p[4])
    r = 21 if not tier else 14
    for radius, color in [(r+2, INK), (r, p[1]), (r-2, STEEL[2]), (r-3, STEEL[0]),
                          (r-5, p[3]), (r-6, INK)]:
        disk(d, c, c, radius, color)
    d.arc((c-r, c-r, c+r, c+r), 163, 248, p[5], 2)
    d.arc((c-r+5, c-r+5, c+r-5, c+r-5), 97, 181, p[4])
    for angle in range(100, 261, 20):
        x = c+round((r-2)*math.cos(math.radians(angle)))
        y = c+round((r-2)*math.sin(math.radians(angle)))
        gem(d, x, y, 2, p[4], p[0])
    im.paste(ImageOps.mirror(im.crop((0, 0, c, 2*c+1))), (c+1, 0))
    gem(d, c, c-r+1, 6, p[1], INK)
    gem(d, c, c-r+1, 4, p[4], p[2])
    gem(d, c, c+r, 3, p[3])
    return edge(im)


def regalia(folder):
    # One jointed primary feather, drawn in three independently hinged pairs.
    wing, d = canvas(65, 26)
    d.polygon([(1, 17), (14, 7), (38, 9), (63, 1), (56, 12), (39, 20), (14, 23)], STEEL[0], INK)
    d.line([(3, 16), (15, 8), (38, 10), (62, 2)], BRASS[3], 2)
    d.line([(5, 17), (16, 10), (40, 12), (60, 4)], BRASS[5])
    for i in range(5):
        x, y = 12+i*9, 12-max(i-2, 0)*2
        d.polygon([(x, y), (x+10, y-1), (x+3, y+8), (x-4, y+9)], STEEL[2], INK)
        d.line([(x-2, y+8), (x+3, y+6), (x+8, y)], BRASS[2])
        d.line((x+1, y+1, x+5, y), STEEL[4])
    gem(d, 10, 16, 7, BRASS[1])
    gem(d, 10, 16, 4, EMBER[4])
    save(folder / "Feather", edge(wing), 2)
    crown, d = canvas(39, 24)
    for i in range(3):
        x, y = 2+i*8, (6, 3, 1)[i]
        d.polygon([(x, y), (x+7, 13), (19, 15), (19, 22), (x+4, 18)], BRASS[0], INK)
        d.line([(x, y), (x+5, 16), (19, 20)], BRASS[3], 2)
        d.line([(x+1, y+2), (x+6, 14), (19, 17)], BRASS[5])
    crown.paste(ImageOps.mirror(crown.crop((0, 0, 19, 24))), (20, 0))
    gem(d, 19, 12, 8, BRASS[2], INK)
    gem(d, 19, 12, 5, EMBER[2], BRASS[4])
    save(folder / "Diadem", edge(crown), 2)
    # Long enamel pinions. Hinge at (6, 14), light runs down one side of the spine.
    plume, d = canvas(110, 30)
    d.polygon([(1, 14), (22, 3), (53, 8), (76, 8), (108, 1), (93, 14), (67, 24),
               (71, 18), (44, 27), (48, 21), (26, 28), (10, 23)], STEEL[0], INK)
    for x, y, tip in ((8, 14, 29), (21, 12, 45), (34, 13, 61), (51, 13, 78), (68, 11, 92)):
        d.polygon([(x, y+5), (x+7, y-6), (tip, y-3), (x+10, y+8), (x+3, y+9)], STEEL[1], INK)
        d.line([(x+3, y+8), (x+10, y+5), (tip-1, y-3)], STEEL[3])
        d.line([(x+4, y+7), (x+8, y+3), (tip-4, y-2)], STEEL[4])
        d.line([(x+6, y+1), (x+10, y-3), (tip-3, y-3)], BRASS[2])
    d.line([(3, 14), (23, 5), (56, 10), (78, 9), (106, 2)], BRASS[2], 3)
    d.line([(4, 13), (22, 4), (54, 8), (77, 8), (107, 2)], BRASS[5])
    d.line([(20, 25), (37, 17), (76, 12), (104, 4)], BRASS[3])
    for x, y, r in ((10, 14, 8), (24, 9, 4), (54, 12, 5), (82, 9, 3)):
        gem(d, x, y, r, BRASS[3], BRASS[0])
        gem(d, x, y, r-2, STEEL[0])
        d.point((x, y), BRASS[5])
    save(folder / "Pinion", edge(plume), 2)
    # Hanging eclipse reliquary. Split hems leave a slit of negative space.
    shroud, d = canvas(67, 86)
    for j in range(3):
        x, y = 2+j*9, 54+j*14
        d.polygon([(x, 6), (33, 1), (33, 37), (x+7, y-6), (x, y),
                   (x+4, y-15), (x+5, 25)], STEEL[0], INK)
        d.polygon([(x+3, 10), (x+17, 26), (x+3, y-5), (x+7, 24)], STEEL[1])
        d.line([(x, y), (x+5, y-21), (x+5, 19), (x+1, 8)], BRASS[2], 2)
        d.line([(x+3, y-9), (x+9, y-23), (x+9, 35)], BRASS[4])
        d.line([(x+3, 9), (x+12, 22), (x+5, 45)], STEEL[3])
        gem(d, x+5, y-15, 4, BRASS[3], BRASS[0])
        d.line((x+5, y-16, x+5, y-13), BRASS[5])
    shroud.paste(ImageOps.mirror(shroud.crop((0, 0, 33, 86))), (34, 0))
    for y, r in ((22, 15), (34, 12), (44, 8), (53, 5)):
        gem(d, 33, y, r, BRASS[2], INK)
        gem(d, 33, y, r-2, STEEL[1], BRASS[4])
        gem(d, 33, y, r//3, BRASS[5], BRASS[1])
    save(folder / "Shroud", edge(shroud), 2)



def firmament(folder):
    """Fixed-seed dust filaments with an open centre for gameplay."""
    h, w = 576, 1280
    y, x = np.mgrid[:h, :w].astype(np.float32)
    x, y = (x-w/2)/h, (y-h*.43)/h
    rng = np.random.default_rng(9076)

    def noise(u, v, frequency):
        table = rng.random((256, 256), dtype=np.float32)
        i, j = np.floor(u*frequency).astype(int), np.floor(v*frequency).astype(int)
        a, b = u*frequency-i, v*frequency-j
        a, b = a*a*(3-2*a), b*b*(3-2*b)
        l = table[j % 256, i % 256]*(1-a)+table[j % 256, (i+1) % 256]*a
        r = table[(j+1) % 256, i % 256]*(1-a)+table[(j+1) % 256, (i+1) % 256]*a
        return l*(1-b)+r*b-.5

    radius = np.hypot(x, y)
    angle = .76*radius+.15*noise(x, y, 4)
    u = x*np.cos(angle)-y*np.sin(angle)
    v = y*np.cos(angle)+x*np.sin(angle)
    v += .27*noise(u, v, 3)+.093*noise(u, v, 12)+.018*noise(u, v, 38)
    dust = sum(noise(u, v*1.6, 8*2**i)*.68**i for i in range(6))
    ridge = np.exp(-abs(v+.14*np.sin(u*6)-.12)/.12)
    strand = np.exp(-abs(v-.14*np.cos(5*u)+.25)/.052)
    glowband = (.17+ridge+.6*strand)*np.maximum(0, .56+dust)**1.9
    density = np.clip(.5+dust, 0, 1)
    sky = np.zeros((h, w, 3), dtype=np.float32)+[8, 8, 24]
    sky += (density*(ridge+strand+.3))[..., None]*[17, 18, 37]
    sky += glowband[..., None]*[85, 43, 104]
    sky += ((.5+.5*np.sin(5*x))*glowband)[..., None]*[-49, 25, 16]
    sky *= (.66+.34*np.minimum(1, radius*2.7))[..., None]
    for _ in range(3400):
        i, j = int(rng.integers(10, w-10)), int(rng.integers(10, h-10))
        hot = rng.random()**6
        tint = np.array([.78, .85, 1]) if rng.random() < .7 else np.array([1, .72, .52])
        sky[j, i] += (19+133*hot)*tint
        if hot > .78:
            for k in range(1, 8):
                spark = tint*(hot**6*66/(k*k))
                sky[j, i+k] += spark
                sky[j, i-k] += spark
                sky[j+k, i] += spark
                sky[j-k, i] += spark
    save(folder / "Firmament", glow(sky))

    y, x = (np.mgrid[:96, :96]+.5)/48-1
    r = np.hypot(x, y)
    halo = np.clip(1-r, 0, 1)**2 * (1+.45*np.exp(-r*12))
    save(folder / "Radiance", glow(np.repeat((halo*255)[..., None], 3, axis=2)))


def vanes(folder):
    """Small hinged blades form the outer fan, with stepped gold inlay."""
    im, d = canvas(84, 31)
    d.polygon([(1, 20), (17, 6), (50, 9), (67, 6), (82, 1), (70, 13),
               (47, 21), (55, 14), (26, 26), (31, 20), (10, 29)], STEEL[0], INK)
    for i in range(8):
        x = 7+8*i
        y = 9+round(2*math.cos(i*1.45))
        d.polygon([(x, y+5), (x+13, y), (x+2, y+9), (x-4, y+10)], STEEL[1+i%3], INK)
        d.line([(x-2, y+8), (x+3, y+7), (x+11, y+1)], BRASS[2])
    d.line([(3, 18), (18, 7), (50, 10), (68, 7), (81, 2)], BRASS[3], 2)
    d.line([(5, 17), (18, 6), (49, 9), (65, 7), (80, 2)], BRASS[5])
    d.line([(15, 15), (30, 11), (46, 11), (62, 9)], STEEL[4])
    for i in range(4):
        gem(d, 18+12*i, 9+int(i > 1), 3, BRASS[4], BRASS[0])
    gem(d, 11, 17, 7, BRASS[3], INK)
    gem(d, 11, 17, 5, STEEL[1], BRASS[5])
    gem(d, 11, 17, 3, ICE, INK)
    save(folder / "Vane", edge(im), 2)


def bosses():
    folder = RP / "Boss"
    firmament(folder)
    vanes(folder)
    save(folder / "PantheonBoss", sentinel(0), 2)
    regalia(folder)
    eye, d = canvas(21, 15)
    d.polygon([(1, 7), (6, 3), (14, 3), (19, 7), (10, 12)], BRASS[2], INK)
    gem(d, 10, 7, 6, BRASS[4], EMBER[2])
    d.line((10, 4, 10, 10), INK, 3)
    d.point((9, 5), "white")
    save(folder / "Eye", edge(eye), 2)
    head, d = canvas(20)
    for k in (-1, 1):
        cx = 9 if k < 0 else 10
        d.polygon([(cx, 16), (cx+8*k, 3), (cx+7*k, 12), (cx+3*k, 16)], EMBER[1])
        d.line([(cx+8*k, 3), (cx+6*k, 10), (cx+4*k, 13)], BRASS[3], 2)
    gem(d, 9, 6, 5, BRASS[3], BRASS[1])
    disk(d, 9, 10, 6, STEEL[0], BRASS[2])
    d.polygon([(4, 10), (9, 7), (14, 10), (9, 13)], BRASS[4])
    d.line((9, 8, 9, 12), EMBER[1], 3)
    d.line((9, 9, 9, 11), INK)
    d.point((8, 9), BRASS[5])
    gem(d, 9, 16, 2, EMBER[3], BRASS[1])
    save(folder / "Head", edge(head), 2)
    ring, d = canvas(240)
    for radius in (117, 114, 94):
        disk(d, 120, 120, radius, None, "#dcdcdc")
    for n in range(24):
        t = math.tau*n/24

        def point(r, v=0):
            return round(120+r*math.cos(t+v)), round(120+r*math.sin(t+v))
        d.line([point(115, -.124), point(94, -.124)], "white", 2)
        d.line([point(97), point(104, -.058), point(111), point(104, .058), point(97)], "white", 2)
        d.line([point(100, .07*(1 if n % 2 else -1)), point(109, -.07)], "white", 2)
        if n % 3 == 0:
            gem(d, *point(116), 3, "white", "#bcbcbc")
    save(folder / "RuneRing", ring)
    im, d = canvas(15, 11)
    d.polygon([(1, 5), (8, 1), (13, 5), (8, 9)], EMBER[2], INK)
    d.polygon([(3, 5), (8, 2), (12, 5), (8, 8)], BRASS[3])
    d.polygon([(5, 5), (8, 3), (11, 5), (8, 7)], "white")
    save(folder / "EclipseBolt", edge(im), 2)


# Seven-pixel pictograms for the thirteen seals. Each fits the same cabochon.
SEALS = (
    ("Calamitas", EMBER, "081c1c3e7f3e1c"),     # heart of fire
    ("Vassal", BRASS, "413e1c081c3e41"),       # hourglass
    ("Deity", TIDE, "08081c7f1c0808"),         # north star
    ("Exo", BRASS, "060c183e0c1830"),          # lightning
    ("Primordial", TIDE, "000e11207f001c"),    # wave
    ("Mutant", TIDE, "1c3e7f553e2a00"),        # skull
    ("Lux", ASTRAL, "00492a3e3e001c"),         # crown
    ("Nebuleus", ASTRAL, "0e18303030180e"),    # crescent
    ("Son", BRASS, "082a1c771c2a08"),          # sun
    ("Cecitior", EMBER, "003e415d413e00"),     # eye
    ("Ocram", ASTRAL, "41633e141c0800"),       # horns
    ("Pyrogen", EMBER, "0818123b3f3614"),      # flame
    ("Void", STEEL, "1c22494941221c"),         # singularity
)


def seal(n):
    im, d = canvas(18)
    _, colors, rows = SEALS[n]
    for x in (4, 10):
        d.polygon([(x, 11), (x+3, 11), (x+3, 16), (x+1, 15), (x, 16)], colors[1])
        d.line((x, 13, x, 15), colors[3])
    disk(d, 8, 7, 6, BRASS[1])
    d.arc((2, 1, 14, 13), 132, 300, BRASS[3])
    disk(d, 8, 7, 5, STEEL[0], colors[2])
    for j, bits in enumerate(bytes.fromhex(rows)):
        for i in range(7):
            if bits & (64 >> i):
                d.point((5+i, 4+j), colors[4 if j < 3 else 3])
    for x in (2, 14):
        gem(d, x, 7, 1, BONE, GOLD)
    d.line((6, 1, 8, 1), BRASS[5])
    return edge(im)


def monument(gold, wall=False):
    im, d = canvas(24, 24 if wall else 32)
    metal = BRASS if gold else TIDE
    if wall:
        disk(d, 11, 11, 10, BRASS[0], BRASS[1], 2)
        d.arc((1, 1, 21, 21), 158, 304, BRASS[3])
        disk(d, 11, 11, 8, STEEL[0], INK)
        for x in (5, 17):
            for y in (5, 17):
                d.point((x, y), BRASS[4])
    if not wall:
        # A floating bust, with six empty pixels reserved for the pedestal.
        for side in (-1, 1):
            cx = 11 if side == -1 else 12
            for y, length in ((4, 10), (10, 10), (15, 8)):
                tip = cx+length*side
                d.polygon([(cx, y+7), (tip, y), (tip-side, y+5), (cx+3*side, y+9)], metal[1], INK)
                d.line([(tip, y), (tip-3*side, y+5), (cx, y+7)], metal[3])
                d.line((tip-side, y+2, tip-2*side, y+3), metal[5])
            d.line([(cx+5*side, 2), (cx+3*side, 6), (cx, 8)], metal[3], 2)
        gem(d, 11, 5, 4, metal[3], metal[0])
        disk(d, 11, 13, 7, metal[2], INK)
        disk(d, 11, 13, 5, INK, metal[4])
        d.arc((5, 7, 17, 19), 155, 286, metal[5])
        d.polygon([(7, 13), (11, 10), (15, 13), (11, 16)], metal[3])
        d.line((11, 12, 11, 14), INK)
        d.point((10, 12), metal[5])
        gem(d, 11, 21, 3, metal[3], metal[0])
        d.rectangle((3, 29, 20, 30), metal[1])
        d.rectangle((5, 27, 18, 28), metal[2])
        d.line((5, 27, 18, 27), metal[4])
        d.line((3, 29, 19, 29), metal[3])
        gem(d, 11, 28, 2, metal[4], metal[0])
        return edge(im)
    for side in (-1, 1):
        cx = 11 if side < 0 else 12
        def at(x, y):
            return cx+side*x, y
        d.polygon([at(0, 19), at(8, 6), at(10, 3), at(9, 12), at(5, 17)], metal[1])
        d.line([at(10, 3), at(8, 11), at(4, 16)], metal[3], 2)
        d.line([at(10, 3), at(7, 9)], metal[4])
    gem(d, 11, 6, 5, metal[3], metal[1])
    disk(d, 11, 12, 6, metal[0], metal[2], 2)
    disk(d, 11, 12, 4, INK, metal[4])
    d.polygon([(7, 12), (11, 10), (15, 12), (11, 14)], metal[3])
    d.line((11, 11, 11, 13), INK)
    d.point((9, 12), metal[5])
    return edge(im)


def tile(im, path):
    padded, _ = canvas(54, 18*(im.height//8))
    for j in range(0, im.height, 8):
        for i in range(0, 24, 8):
            part = im.crop((i, j, i+8, j+8)).resize((16, 16), NEAREST)
            padded.paste(part, (i//8*18, j//8*18))
    save(path, padded)


def items():
    folder = RP / "Items"
    for i, (name, _, _) in enumerate(SEALS):
        save(folder / (name+"Seal"), seal(i), 2)

    im, d = canvas(22)
    for x, y in ((4, 4), (16, 4), (4, 16), (16, 16)):
        gem(d, x, y, 3, EMBER[2], EMBER[0])
    for x, y in ((10, 4), (10, 16), (4, 10), (16, 10)):
        gem(d, x, y, 3, BRASS[4], BRASS[2])
    disk(d, 10, 10, 7, EMBER[1], BRASS[2])
    disk(d, 10, 10, 5, STEEL[0], BRASS[4])
    d.arc((5, 5, 15, 15), 28, 152, EMBER[2])
    d.line((2, 13, 18, 7), EMBER[3])
    flare(d, 6, 7, 2, BONE)
    save(folder / "PantheonEclipseCore", edge(im), 2)

    im, d = canvas(22)
    d.polygon([(4, 2), (10, 4), (16, 2), (14, 7), (19, 13), (18, 17), (14, 19),
               (5, 19), (2, 16), (3, 11), (7, 7)], ASTRAL[0])
    d.polygon([(5, 3), (10, 4), (14, 3), (13, 6), (7, 6)], ASTRAL[2])
    d.line([(8, 8), (5, 13), (5, 16), (13, 17)], ASTRAL[1], 3)
    d.line([(8, 8), (5, 12), (4, 15)], ASTRAL[3])
    d.line((7, 7, 14, 6), BRASS[3], 2)
    d.line([(14, 7), (17, 9), (17, 12)], BRASS[2])
    disk(d, 11, 13, 4, EMBER[0], BRASS[2])
    disk(d, 11, 13, 2, INK, BRASS[4])
    save(folder / "PantheonBag", edge(im), 2)

    im, d = canvas(22)
    d.polygon([(13, 1), (8, 7), (6, 5), (4, 13), (7, 17), (11, 19), (16, 16),
               (18, 6), (14, 9), (12, 6)], ASTRAL[1])
    d.polygon([(11, 5), (8, 11), (6, 9), (7, 15), (11, 18), (15, 14), (15, 10),
               (12, 12)], TIDE[2])
    gem(d, 11, 13, 4, TIDE[4], TIDE[3])
    d.line((11, 11, 11, 15), TIDE[5])
    flare(d, 4, 6, 2, BRASS[4])
    d.point((16, 3), ASTRAL[3])
    save(folder / "SoulOfTheInfernalPantheon", edge(im), 2)

    im, d = canvas(36)
    # Twisted dark shaft with brass ferrules, ivory edge, crescent and a captive sun.
    d.line((3, 32, 24, 11), BRASS[0], 5)
    d.line((3, 31, 23, 11), STEEL[3], 3)
    d.line((3, 30, 22, 11), BRASS[5])
    for i in (5, 9, 13, 17):
        d.line((i-2, 33-i, i, 36-i), BRASS[1], 2)
        d.line((i-2, 32-i, i, 35-i), BRASS[3])
    gem(d, 4, 31, 3, EMBER[2], BRASS[0])
    d.polygon([(10, 8), (17, 11), (24, 19), (27, 26), (18, 21), (14, 18)], BRASS[1], INK)
    d.line([(11, 9), (15, 17), (19, 20), (26, 25)], BRASS[3], 2)
    d.line([(10, 8), (16, 15), (26, 24)], BRASS[4])
    disk(d, 23, 11, 9, EMBER[1], INK)
    disk(d, 23, 11, 8, BRASS[3])
    disk(d, 25, 9, 7, INK)
    d.arc((16, 4, 30, 18), 42, 212, BRASS[5], 2)
    gem(d, 25, 9, 5, EMBER[2], EMBER[0])
    flare(d, 25, 9, 3, BONE)
    gem(d, 16, 19, 4, EMBER[2], BRASS[0])
    gem(d, 16, 19, 2, BRASS[4], EMBER[1])
    flare(d, 32, 3, 2, BRASS[5])
    save(folder / "EclipseScepter", edge(im), 2)
    crescent, d = canvas(18, 26)
    d.polygon([(2, 1), (12, 6), (16, 12), (13, 19), (2, 24), (8, 17), (9, 12), (7, 7)], EMBER[1], INK)
    d.line([(3, 2), (12, 8), (14, 12), (12, 17), (3, 23)], EMBER[3], 2)
    d.line([(5, 4), (11, 9), (12, 13), (10, 17), (5, 21)], BRASS[5])
    gem(d, 9, 12, 4, BRASS[4], EMBER[2])
    save(RP / "Boss" / "SolarCrescent", edge(crescent), 2)

    im, d = canvas(22)
    d.rectangle((3, 2, 18, 19), BRASS[0])
    d.rectangle((5, 16, 17, 18), BRASS[3])
    d.line((6, 17, 16, 17), BRASS[4])
    d.rectangle((3, 2, 18, 15), STEEL[1], BRASS[1])
    d.rectangle((4, 3, 6, 17), EMBER[1])
    d.line((4, 3, 4, 16), EMBER[2])
    for y in (4, 13):
        d.line((3, y, 6, y), BRASS[3])
        d.line((15, y, 18, y), BRASS[3])
    d.line((12, 17, 12, 20), EMBER[2], 2)
    gem(d, 12, 8, 5, BRASS[2], BRASS[1])
    disk(d, 12, 8, 3, INK, BRASS[4])
    d.point((10, 6), BRASS[5])
    save(folder / "PantheonCodex", edge(im), 2)
    for name, im in [("Relic", monument(True)), ("Trophy", monument(False, True))]:
        save(folder / ("Pantheon"+name), im, 2)
        tile(im, RP / "Tiles" / (name+"Tile"))
    tile(monument(False), LIGHT / "ColoredRelic")


def ui_art():
    for icon in ("SafeBoot", "WorldSize", "Report", "Checklist", "Converter"):
        im, d = canvas(24)
        if icon == "SafeBoot":
            d.polygon([(2, 4), (11, 1), (21, 4), (19, 15), (11, 21), (4, 15)], BRASS[2])
            d.line([(2, 4), (11, 1), (21, 4)], BRASS[4], 2)
            d.polygon([(4, 6), (11, 4), (19, 6), (17, 14), (11, 19), (6, 14)], TIDE[0])
            d.polygon([(5, 6), (11, 4), (11, 18), (6, 14)], TIDE[1])
            d.line((11, 6, 11, 12), BRASS[4], 3)
            d.rectangle((10, 14, 12, 16), BRASS[4])
        elif icon == "WorldSize":
            disk(d, 10, 10, 9, TIDE[1], STEEL[0])
            d.arc((2, 2, 18, 18), 103, 302, TIDE[3], 2)
            d.polygon([(4, 6), (9, 3), (14, 5), (10, 10), (6, 10)], "#8bd572")
            d.line([(7, 9), (9, 12), (8, 15)], "#4aaf89", 2)
            d.polygon([(8, 21), (15, 7), (22, 21)], BRASS[3], INK)
            d.line((15, 12, 15, 16), INK, 2)
            d.line((15, 18, 15, 19), INK, 2)
        elif icon == "Report":
            d.rectangle((3, 2, 16, 20), BRASS[1])
            d.rectangle((4, 3, 15, 18), BRASS[4])
            d.line((4, 18, 15, 18), BRASS[2])
            for y in (6, 9, 12):
                d.line((6, y, 12 if y != 9 else 10, y), BRASS[1])
            d.polygon([(8, 15), (15, 15), (15, 10), (22, 16), (15, 22), (15, 18), (8, 18)], TIDE[3], INK)
            d.line((10, 16, 18, 16), TIDE[4])
        elif icon == "Checklist":
            d.line([(6, 5), (2, 5), (3, 10), (10, 13), (20, 10), (21, 5), (16, 5)], BRASS[2], 2)
            d.rectangle((10, 12, 13, 18), BRASS[2])
            d.rectangle((6, 18, 17, 20), BRASS[1])
            d.line((6, 18, 17, 18), BRASS[4])
            d.polygon([(5, 2), (18, 2), (16, 12), (11, 15), (7, 12)], BRASS[2], BRASS[0])
            d.line((5, 3, 18, 3), BRASS[4], 2)
            d.line([(8, 8), (11, 11), (15, 6)], INK, 2)
        elif icon == "Converter":
            for y, k, ramp in ((7, 1, TIDE), (16, -1, BRASS)):
                x = 12+4*k
                d.rectangle((4, y-2, 19, y+1), ramp[2])
                d.line((4, y-2, 19, y-2), ramp[4])
                d.polygon([(x, y-6), (x+5*k, y), (x, y+5)], ramp[3])
                d.line((x, y-6, x+5*k, y), ramp[4])
        save((OC if icon in ("SafeBoot", "WorldSize", "Report") else RP) / "UI" / icon, edge(im), 2)
    strip, _ = canvas(16, 48)
    for n in range(3):
        part, d = canvas(16)
        d.rectangle((1, 8, 14, 15), METAL, INK)
        d.rectangle((2, 9, 13, 14), "#783749", GOLD)
        d.rectangle((1, 5-n*2, 14, 9-n*2), METAL, GOLD)
        d.line((2, 6-n*2, 13, 6-n*2), BONE)
        if n:
            d.rectangle((2, 10-n*2, 13, 9), INK, GOLD)
        for x in (3, 12):
            d.line((x, 7-n*2, x, 14), "#c47c4c")
        gem(d, 7, 10, 3, ICE)
        strip.paste(part, (0, n*16))
    save(OC / "SafetyChest", strip, 2)


def badge(d, index, ramp):
    # A dusk landscape shared by the four modules. Keep a distinct silhouette at 40px.
    d.rectangle((0, 0, 39, 39), INK)
    for y, shade in ((2, STEEL[0]), (14, ramp[0]), (23, ramp[1]), (28, ramp[2])):
        d.rectangle((2, y, 37, 37), shade)
    for x, y in ((7, 9), (24, 5), (30, 12), (33, 7), (15, 6), (4, 17), (8, 21)):
        d.point((x, y), ramp[4])
    d.polygon([(2, 26), (5, 23), (10, 28), (15, 26), (24, 31), (31, 26), (34, 28),
               (37, 22), (37, 37), (2, 37)], STEEL[0])
    for x, y in ((2, 24), (5, 28), (8, 31), (32, 29), (36, 25)):
        for t in (0, 3, 5):
            d.polygon([(x, y+t), (max(2, x-2), y+t+4), (min(37, x+2), y+t+4)], INK)
    d.polygon([(2, 32), (9, 33), (17, 36), (30, 34), (37, 30), (37, 38), (2, 38)], INK)
    if index == 0:
        # A partial eclipse behind two long asymmetric tongues of fire.
        disk(d, 19, 20, 12, EMBER[2], EMBER[1])
        disk(d, 19, 20, 10, EMBER[4])
        disk(d, 21, 19, 9, INK)
        d.arc((12, 10, 30, 28), 82, 214, BONE)
        for x, y, k in ((9, 6, 1), (31, 10, -1)):
            def at(a, b):
                return x+a*k, y+b
            d.polygon([at(0, 0), at(2, 7), at(6, 10), at(5, 16), at(10, 23),
                       at(2, 19), at(-3, 10), at(0, 12), at(-1, 6)], EMBER[1], INK)
            d.line([at(0, 4), at(2, 12), at(2, 15), at(8, 22)], EMBER[3], 2)
            d.line([at(3, 12), at(5, 17), at(8, 21)], BRASS[4])
        d.polygon([(13, 20), (20, 17), (26, 19), (20, 22)], GOLD)
        d.line((20, 18, 20, 21), INK)
        flare(d, 14, 11, 2, BONE)
        gem(d, 20, 31, 4, EMBER[2], INK)
        d.line((20, 30, 20, 32), BRASS[4])
    elif index == 1:
        # Steel spanner laid diagonally over a recessed cog.
        for a in range(0, 360, 45):
            co, si = math.cos(math.radians(a)), math.sin(math.radians(a))
            d.polygon([(round(19+co*u-si*v), round(19+si*u+co*v))
                       for u, v in ((10, -3), (14, -2), (14, 2), (10, 3))], TIDE[3], INK)
        disk(d, 19, 19, 12, TIDE[2], INK)
        d.arc((8, 8, 30, 30), 155, 310, TIDE[4], 2)
        disk(d, 19, 19, 8, TIDE[0], INK)
        d.arc((11, 11, 27, 27), 10, 120, TIDE[3])
        d.line((11, 29, 25, 15), INK, 7)
        d.line((11, 29, 25, 15), BRASS[1], 5)
        d.line((10, 28, 24, 14), BRASS[3], 3)
        d.line((10, 27, 23, 14), BRASS[5])
        disk(d, 10, 29, 4, BRASS[3], INK)
        disk(d, 10, 29, 1, BRASS[0])
        d.polygon([(20, 16), (20, 11), (23, 8), (28, 7), (24, 12), (27, 15),
                   (32, 11), (31, 17), (28, 20), (23, 20)], BRASS[2], INK)
        d.line([(21, 15), (21, 11), (25, 9), (23, 12), (26, 16), (30, 14)], BRASS[4])
    elif index == 2:
        # The far arc is eclipsed. The near arc crosses the dark disk.
        disk(d, 19, 19, 12, BRASS[0], INK)
        d.arc((8, 8, 30, 30), 154, 335, BRASS[4], 2)
        disk(d, 19, 19, 9, INK)
        d.line([(3, 26), (10, 22), (23, 19), (36, 13), (31, 18), (17, 23), (3, 26)], EMBER[2], 2)
        d.line([(3, 25), (16, 22), (29, 17), (36, 13)], BRASS[5])
        d.arc((10, 10, 28, 28), 11, 119, EMBER[4])
        flare(d, 11, 12, 3, BRASS[5])
        flare(d, 32, 7, 1, TIDE[4])
    else:
        # Bent pages, book clasp and a hand-lettered Cyrillic Ya.
        d.rectangle((9, 7, 30, 32), ASTRAL[0], INK)
        d.rectangle((11, 25, 28, 30), BRASS[4], BRASS[1])
        d.line((12, 29, 26, 29), BRASS[2])
        d.rectangle((8, 6, 30, 27), ASTRAL[1], INK)
        d.rectangle((9, 7, 12, 28), ASTRAL[0])
        d.line([(10, 25), (10, 8), (28, 8)], ASTRAL[3])
        for y in (10, 22):
            d.rectangle((8, y, 13, y+2), BRASS[2], BRASS[0])
            d.line((9, y, 12, y), BRASS[4])
        d.line([(16, 23), (20, 18), (25, 18), (25, 12), (18, 12),
                (16, 14), (16, 16), (18, 18), (21, 18)], BRASS[4], 2)
        d.line((25, 12, 25, 23), BRASS[4], 2)
        d.polygon([(21, 28), (25, 28), (25, 35), (23, 33), (21, 35)], EMBER[2])
        d.line((22, 28, 22, 32), EMBER[3])
        d.rectangle((28, 15, 32, 19), BRASS[3], INK)


def badges():
    for index, name in enumerate(("IEoRP", "IEoOC", "IEoL", "IEoRu")):
        ramp = (EMBER, TIDE, BRASS, ASTRAL)[index]
        im, d = canvas(40)
        badge(d, index, ramp)
        save(MODS / name / "icon", im, 2)
        # 6 logical pixels per pixel of the small crest, with an 8px bleed.
        poster = Image.new("RGBA", (256, 256), INK)
        poster.alpha_composite(im.resize((240, 240), NEAREST), (8, 8))
        save(MODS / name / "icon_workshop", poster, 2)
        small, d = canvas(15)
        disk(d, 7, 7, 6, STEEL[0], ramp[2])
        d.arc((1, 1, 13, 13), 149, 296, ramp[4])
        if index == 0:
            gem(d, 7, 7, 5, BRASS[3], EMBER[2])
            disk(d, 7, 7, 2, INK)
        elif index == 1:
            d.line((3, 11, 10, 4), BRASS[3], 2)
            d.line([(7, 3), (7, 6), (11, 7)], BRASS[4], 2)
            disk(d, 4, 10, 1, BRASS[4])
        elif index == 2:
            d.line((1, 9, 13, 5), BRASS[4])
            disk(d, 7, 7, 3, INK, BRASS[3])
        else:
            d.line([(4, 10), (7, 7), (9, 7), (9, 4), (5, 4), (5, 7), (7, 7)], BRASS[4])
            d.line((9, 4, 9, 10), BRASS[4])
        save(MODS / name / "icon_small", edge(small), 2)


def validate_pixel_art():
    sizes = {"icon": 80, "icon_small": 30, "icon_workshop": 512}
    for path, data in ART.items():
        if path.stem not in sizes and path.stem not in ("Logo", "Head") and path.parent.name not in ("Items", "UI"):
            continue
        im = Image.open(io.BytesIO(data)).convert("RGBA")
        size = sizes.get(path.stem)
        if size and im.size != (size, size):
            raise ValueError(f"{path}: wrong icon size {im.size}")
        base = im.resize((im.width//2, im.height//2), NEAREST)
        if base.resize(im.size, NEAREST).tobytes() != im.tobytes():
            raise ValueError(f"{path}: broken 2x2 pixel grid")
        colors = base.getcolors(32)
        if not colors or any(color[3] not in (0, 255) for _, color in colors):
            raise ValueError(f"{path}: unexpected palette or alpha")


def compile_effects(fxc):
    kits = Path(os.environ.get("ProgramFiles(x86)", "C:/Program Files (x86)")) / "Windows Kits/10/bin"
    sdk = sorted(kits.glob("*/x64/fxc.exe"))
    compiler = fxc or os.environ.get("FXC") or shutil.which("fxc") or (sdk[-1] if sdk else None)
    if not compiler:
        raise SystemExit("Set FXC to the Windows SDK fxc.exe or use --images-only.")
    with tempfile.TemporaryDirectory() as temp:
        for path in sorted(p for mod in (LIGHT, RP) for p in (mod / "Effects").glob("*.fx")):
            target = Path(temp) / (path.name+"c")
            subprocess.run([compiler, "/nologo", "/T", "fx_2_0", "/Fo", target, path.name],
                           cwd=path.parent, check=True)
            ART[path.with_suffix(".fxc")] = target.read_bytes()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="compare generated bytes without writing")
    parser.add_argument("--fxc", help="path to Windows SDK fxc.exe")
    parser.add_argument("--images-only", action="store_true", help="keep checked-in bytecode")
    args = parser.parse_args()
    space()
    obsidian()
    bosses()
    items()
    ui_art()
    badges()
    validate_pixel_art()
    if not args.images_only:
        compile_effects(args.fxc)
    changed = []
    for path, data in ART.items():
        if path.exists() and path.read_bytes() == data:
            continue
        changed.append(path.relative_to(ROOT))
        if not args.check:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(data)
    if args.check and changed:
        raise SystemExit("Stale artifacts:\n" + "\n".join(map(str, changed)))
    print(f"{len(ART)} assets, {len(changed)} changed")


if __name__ == "__main__":
    main()
