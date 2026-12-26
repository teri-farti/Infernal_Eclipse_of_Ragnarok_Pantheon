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


# Hand-lettered seven-row capitals, independent of host fonts and font hinting.
FONT = {
    "A": "0e11111f111111", "B": "1e11111e11111e", "C": "0f10101010100f",
    "D": "1e11111111111e", "E": "1f10101e10101f", "F": "1f10101e101010",
    "G": "0f10101311110f", "H": "1111111f111111", "I": "1f04040404041f",
    "J": "0702020212120c", "K": "11121418141211", "L": "1010101010101f",
    "M": "111b1515111111", "N": "11191915131311", "O": "0e11111111110e",
    "P": "1e11111e101010", "Q": "0e11111115120d", "R": "1e11111e141211",
    "S": "0f10100e01011e", "T": "1f040404040404", "U": "1111111111110e",
    "V": "111111110a0a04", "W": "1111111515150a", "X": "11110a040a1111",
    "Y": "11110a04040404", "Z": "1f01020408101f", " ": "00000000000000",
}


def letters(word, step, space, colors):
    length = (step*5 + space)*len(word) - space
    im, d = canvas(length, 7*step)
    for n, letter in enumerate(word):
        for row, bits in enumerate(bytes.fromhex(FONT[letter])):
            for col in range(5):
                if bits & (16 >> col):
                    x, y = n*(step*5+space) + col*step, row*step
                    d.rectangle((x, y, x+step-1, y+step-1), colors[row % len(colors)])
    return im


def logo(folder, title, tint):
    im, d = canvas(320, 74)
    palette = [BONE, "#fffdfa", BONE, "#ffd89e", GOLD, "#ed7542", "#fcaf63"]
    if tint == ICE:
        palette = ["#fffaf0", "#fffefe", "#fffaf0", "#f6dcb7", "#ffa76d", "#ef7751", GOLD]
    word = letters("INFERNAL ECLIPSE", 3, 4, palette)
    minor = letters(title, 1, 4, [tint])
    for y in (16, 49):
        d.line((6, y, 313, y), "#8f4338")
        for x in (9, 310):
            gem(d, x, y, 4, tint)
    for x in (144, 176):
        gem(d, x, 12, 3, GOLD)
    disk(d, 160, 12, 10, INK, tint, 2)
    d.arc((149, 1, 171, 23), 185, 308, BONE, 2)
    flare(d, 169, 7, 5, BONE)
    shadow = Image.new("RGBA", word.size, "#8d3026")
    shadow.putalpha(word.getchannel("A"))
    x = (320-word.width)//2
    for y in (25, 24, 23):
        im.alpha_composite(shadow, (x, y))
    im.alpha_composite(word, (x, 21))
    im.alpha_composite(minor, ((320-minor.width)//2, 55))
    for k in (-1, 1):
        a = 160 + k*(minor.width//2 + 11)
        d.line((a, 58, a+k*32, 58), tint)
        gem(d, a, 58, 3, BONE, tint)
    save(folder / "Menu/Logo", edge(edge(im, "#361522")), 2)


def perlin(n, frequency, rng):
    # Tile the gradients, not the sampled pixels, so LinearWrap is continuous.
    y, x = np.indices((n, n), dtype=float) * frequency / n
    iy, ix = y.astype(int), x.astype(int)
    a = rng.uniform(0, math.tau, (frequency, frequency))
    x -= ix
    y -= iy

    def dot(i, j):
        angle = a[(iy+j) % frequency, (ix+i) % frequency]
        return (x-i)*np.cos(angle) + (y-j)*np.sin(angle)

    def smooth(t):
        return t*t*t*(t*(t*6-15)+10)

    u, v = smooth(x), smooth(y)
    return (dot(0, 0)*(1-u)+dot(1, 0)*u)*(1-v) + (dot(0, 1)*(1-u)+dot(1, 1)*u)*v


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


def space():
    rng = np.random.default_rng(349)
    noise = sum(perlin(512, 8 << k, rng) * .59**k for k in range(6))
    small = perlin(512, 83, rng)
    save(LIGHT / "Menu/PerlinNoise", glow(126+np.stack([noise*178, small*231, noise*112], axis=2)))
    y, x = np.mgrid[0:720, 0:1280]
    dust = np.tile(noise, (2, 3))[:720, :1280]
    bands = np.exp(-((y + x*.32 - 485 + 85*dust)/151)**2) * np.maximum(.25+dust, 0)
    sky = glow([7, 7, 19] + bands[..., None]*[49, 29, 66] +
               np.exp(-((y-370+x*.14)/320)**2)[..., None]*[10, 7, 19])
    stars(sky, 2950)
    save(LIGHT / "Menu/Starfield", sky)
    near, _ = canvas(960, 540)
    # A quiet strip beneath vanilla menu labels, with feathered edges.
    u = np.linspace(-1, 1, near.width)
    shade = np.clip((.47-np.abs(u))/.20, 0, 1)
    near.putalpha(glow(np.tile(246*shade, (near.height, 1))))
    stars(near, 139, True)
    save(LIGHT / "Menu/Stardust", near)
    y, x = np.mgrid[-270:270, -450:450] / 720
    u, v = x*.985-y*.174, y*.985+x*.174
    r = np.hypot(u, v)
    shadow = Image.new("RGBA", (900, 540), "#04030c")
    shadow.putalpha(glow(255*np.clip((.164-r)*127, 0, 1)))
    save(LIGHT / "Menu/Horizon", shadow)
    disk_r = np.hypot(u, (v-.024)*6.2)
    mask = np.clip((v-.012)*180 + (r-.16)*30, 0, 1)
    sheet = np.clip((.56-disk_r)*3.2, 0, 1)*np.clip((disk_r-.155)*52, 0, 1)*mask
    arc = np.exp(-((np.hypot(u*.8, v)-.18)*49)**2)*np.clip(-v*28, 0, 1)
    grain = .83+.17*np.sin(disk_r*480+dust[:540, :900]*6)
    heat = (sheet*grain + arc)*np.clip(1-u*1.6, .28, 1.65)
    heat += .4*np.exp(-np.abs(r-.161)*17)+np.exp(-np.abs(r-.161)*318)
    save(LIGHT / "Menu/AccretionGlow", glow(heat[..., None]*[350, 119, 43]+heat[..., None]**3*[28, 69, 64]))
    logo(LIGHT, "BLACK HOLE", ICE)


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
    logo(RP, "RAGNAROK PANTHEON", GOLD)



def sentinel(tier):
    # Draw a single engraved half and reflect it about the eye.
    im, d = canvas(65)
    a = TINTS[tier]
    b = ["#a54c32", "#952637", "#196b96", "#6447aa"][tier]
    steel = "#67557b"
    if tier == 0:
        # Split crown, swept horns and articulated pauldrons.
        d.polygon([(32, 1), (23, 16), (12, 8), (17, 26), (32, 30)], b, INK)
        d.polygon([(32, 2), (25, 16), (32, 22)], GOLD, BONE)
        d.polygon([(25, 18), (12, 13), (7, 4), (7, 18), (16, 29)], METAL, INK)
        d.line([(7, 5), (10, 17), (20, 23)], GOLD, 2)
        d.line([(10, 10), (14, 16), (21, 19)], BONE)
        for k in range(3):
            y = 22+k*8
            points = [(18+k, y), (2+k*2, y-3), (6+k*2, y+5), (16, y+13), (22, y+5)]
            d.polygon(points, METAL, INK)
            d.line(points[:3], GOLD, 2)
            d.line((6+k*2, y, 14+k, y+4), steel, 2)
            gem(d, 12+k*2, y+3, 3, FIRE)
    elif tier == 1:
        for i in range(3):
            x, y = 6+i*9, 17-i*7
            d.polygon([(24, 46), (x-3, y+17), (x+1, y+11), (x, y), (x+13, y+16),
                       (x+15, y+32)], b, INK)
            d.line([(x+2, y+6), (x+5, y+16), (x+3, y+19), (x+10, y+25)], a, 3)
            d.line([(x+3, y+9), (x+8, y+18)], GOLD, 2)
        for x, y in ((4, 16), (18, 5), (11, 48)):
            gem(d, x, y, 2, GOLD, FIRE)
    elif tier == 2:
        for i in range(4):
            y = 12+i*10
            d.polygon([(25, 33), (17, y), (2+i, y-5+i*4), (11, y+9), (23, 44)], b, INK)
            d.line([(3+i, y-4+i*4), (17, y+2), (22, 32)], a, 2)
        d.arc((4, 29, 22, 56), 45, 193, a, 3)
        d.arc((7, 36, 20, 54), 45, 208, BONE)
        gem(d, 28, 11, 8, a)
    else:
        d.polygon([(32, 2), (14, 22), (2, 32), (18, 43), (32, 62)], b, a)
        d.polygon([(32, 10), (13, 31), (32, 56)], METAL, BONE)
        d.arc((5, 2, 59, 56), 110, 233, IRIS, 3)
        for x, y in ((4, 31), (10, 12), (12, 49), (25, 15)):
            gem(d, x, y, 4, BONE, a)
    # Segmented gorget, face and cheek blades.
    for i in range(3):
        y = 49-6*i
        d.polygon([(32, y+13), (18, y-2), (25, y-6), (32, y-6)], METAL, INK)
        d.line((19, y-1, 32, y+12), b, 2)
        d.line((21, y, 32, y+10), a)
    disk(d, 32, 32, 17, METAL, INK, 2)
    disk(d, 32, 32, 15, INK, b, 3)
    d.arc((18, 18, 46, 46), 115, 267, a, 2)
    for i in range(2):
        x, y = 14+i*6, 24+i*12
        d.polygon([(x, y), (x+9, y+7), (x+6, y+20), (x+1, y+11)], steel, INK)
        d.line([(x+1, y+2), (x+4, y+10), (x+6, y+17)], a, 2)
        d.line((x+1, y+1, x+8, y+7), BONE)
    d.polygon([(32, 9), (13, 22), (25, 28), (32, 26)], METAL, INK)
    d.line([(15, 22), (24, 20), (32, 11)], a, 2)
    d.line([(16, 23), (25, 27), (32, 25)], BONE)
    d.line((22, 24, 27, 23), b, 2)
    im.paste(ImageOps.mirror(im.crop((0, 0, 32, 65))), (33, 0))
    gem(d, 32, 19, 7, b, a)
    gem(d, 32, 19, 4, BONE)
    gem(d, 32, 50, 5, a)
    disk(d, 32, 32, 8, INK)
    return edge(im)


def bosses():
    folder = RP / "Boss"
    for i, name in enumerate(["PantheonBoss", "CinderAnchor", "TideAnchor", "AstralAnchor"]):
        im = sentinel(i)
        if i:
            im = im.resize((90, 90), NEAREST)
        save(folder / name, im, 1 if i else 2)
    eye, d = canvas(38)
    d.polygon([(1, 18), (10, 12), (19, 9), (28, 12), (36, 18), (19, 29)], "#bbbbbb", INK)
    gem(d, 19, 18, 10, "white")
    d.line((19, 12, 19, 24), INK, 3)
    d.point((18, 14), "white")
    save(folder / "Eye", eye)
    head = sentinel(0)
    head.alpha_composite(eye.resize((19, 19), NEAREST), (23, 23))
    save(folder / "Head", head.resize((40, 40), NEAREST))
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
    im, d = canvas(34, 20)
    d.polygon([(1, 9), (20, 1), (32, 9), (20, 18)], FIRE, INK, 2)
    d.polygon([(7, 9), (21, 4), (29, 9), (21, 15)], GOLD)
    d.polygon([(10, 9), (21, 6), (28, 9), (21, 12)], "white")
    save(folder / "EclipseBolt", im)


def seal(n):
    im, d = canvas(18)
    color = [FIRE, GOLD, "#effffc", "#db884f", ICE, "#55cc95", "#ff75c7", IRIS,
             "#e6ce6b", "#d4ee6f", "#9277ef", "#ff844c", "#e777ff"][n]
    gem(d, 8, 8, 8, METAL, INK)
    disk(d, 8, 8, 6, INK, color)
    d.arc((2, 2, 14, 14), 189, 267, BONE)
    # Each source gets its own engraved glyph.
    d.line((8, 4, 8, 12), color)
    for i, (x, y) in enumerate([(5, 5), (11, 5), (5, 11), (11, 11)]):
        if (n+1) & (1 << i):
            d.line((x, y, 8, 8), BONE, 2)
        else:
            d.point((x, y), color)
    return edge(im)


def monument(gold, wall=False):
    im, d = canvas(24, 24 if wall else 32)
    a, b = (BONE, GOLD) if gold else (ICE, IRIS)
    if wall:
        disk(d, 11, 11, 11, "#7b4335", INK)
        disk(d, 11, 11, 9, "#361d27", "#e28c52")
        for x in (4, 18):
            for y in (5, 17):
                d.point((x, y), BONE)
    else:
        for x, y, w in [(8, 19, 8), (5, 23, 14), (3, 27, 18)]:
            d.rectangle((x, y, x+w, y+3), "#815037", INK)
            d.line((x+1, y+1, x+w-1, y+1), b, 2)
        gem(d, 12, 25, 3, a)
    for k in (-1, 1):
        d.polygon([(12, 19), (12+9*k, 4), (12+9*k, 12), (12+5*k, 18)], b, INK)
        d.line((12+8*k, 9, 12+4*k, 16), a)
    gem(d, 12, 6, 5, a, b)
    disk(d, 12, 12, 6, METAL, b, 2)
    gem(d, 12, 12, 4, a)
    d.point((12, 12), INK)
    return im


def tile(im, path):
    padded, _ = canvas(54, 18*(im.height//8))
    for j in range(0, im.height, 8):
        for i in range(0, 24, 8):
            part = im.crop((i, j, i+8, j+8)).resize((16, 16), NEAREST)
            padded.paste(part, (i//8*18, j//8*18))
    save(path, padded)


def items():
    folder = RP / "Items"
    names = ("Calamitas Vassal Deity Exo Primordial Mutant Lux Nebuleus Son Cecitior Ocram Pyrogen Void").split()
    for i, name in enumerate(names):
        save(folder / (name+"Seal"), seal(i), 2)
    for i, name in enumerate(["PantheonEclipseCore", "CinderKey", "TideKey", "AstralKey"]):
        im, d = canvas(22)
        col = TINTS[i]
        if i:
            d.line((3, 18, 14, 7), "#723849", 4)
            d.line((3, 17, 13, 7), GOLD, 2)
            for x in (4, 7):
                d.line((x, 21-x, x+2, 23-x), BONE, 2)
            gem(d, 14, 7, 6, col)
            gem(d, 14, 7, 3, INK, BONE)
        else:
            for k in range(8):
                t = k*math.pi/4
                gem(d, round(10+8*math.cos(t)), round(10+8*math.sin(t)), 2, GOLD, FIRE)
            disk(d, 10, 10, 7, METAL, BONE)
            disk(d, 10, 10, 5, INK, FIRE, 2)
            flare(d, 6, 7, 3, BONE)
        save(folder / name, edge(im), 2)
    im, d = canvas(22)
    d.polygon([(4, 3), (16, 2), (13, 6), (19, 14), (16, 19), (4, 19), (1, 14), (7, 6)], METAL, INK)
    d.line([(4, 15), (7, 9), (5, 16), (16, 16)], "#784774", 2)
    d.line((5, 6, 15, 6), GOLD, 2)
    gem(d, 10, 12, 5, FIRE, INK)
    gem(d, 10, 12, 3, INK, BONE)
    save(folder / "PantheonBag", edge(im), 2)
    im, d = canvas(22)
    d.line([(3, 3), (4, 10), (10, 18), (17, 10), (18, 3)], GOLD, 2)
    d.polygon([(10, 18), (5, 12), (9, 9), (10, 2), (16, 11)], IRIS, METAL)
    gem(d, 10, 13, 5, ICE)
    flare(d, 11, 12, 2, BONE)
    save(folder / "SoulOfTheInfernalPantheon", edge(im), 2)
    im, d = canvas(34)
    d.line((3, 30, 25, 8), METAL, 4)
    d.line((3, 30, 25, 8), GOLD, 1)
    for i in (4, 10, 15, 19):
        gem(d, i, 33-i, 3, FIRE, GOLD)
    disk(d, 24, 9, 7, METAL, GOLD, 2)
    disk(d, 24, 9, 4, INK, FIRE)
    for x, y in [(30, 3), (15, 5), (28, 18)]:
        gem(d, x, y, 2, BONE, GOLD)
    flare(d, 26, 5, 3, BONE)
    save(folder / "EclipseScepter", edge(im), 2)
    im, d = canvas(22)
    d.rectangle((3, 2, 18, 19), "#422c60", INK)
    d.rectangle((3, 2, 5, 18), "#a05549", GOLD)
    d.rectangle((7, 3, 17, 16), METAL, "#91606b")
    d.line((6, 18, 17, 18), BONE)
    d.line((15, 17, 15, 20), FIRE, 2)
    gem(d, 12, 9, 5, GOLD)
    disk(d, 12, 9, 2, INK, FIRE)
    save(folder / "PantheonCodex", edge(im), 2)
    for name, im in [("Relic", monument(True)), ("Trophy", monument(False, True))]:
        save(folder / ("Pantheon"+name), im, 2)
        tile(im, RP / "Tiles" / (name+"Tile"))
    tile(monument(False), LIGHT / "ColoredRelic")



def ui_art():
    frame, d = canvas(30)
    for i, col in ((1, "#777777"), (3, "#454545")):
        d.rectangle((i, i, 29-i, 29-i), outline=col)
    for x in (4, 25):
        for y in (4, 25):
            gem(d, x, y, 4, "#eaeaea", "#555555")
    save(OC / "UI/Frame", frame)
    for icon in ("SafeBoot", "WorldSize", "Report", "Checklist", "Converter", "Trials"):
        im, d = canvas(24)
        if icon == "SafeBoot":
            d.polygon([(2, 5), (11, 1), (21, 5), (19, 15), (11, 22), (4, 15)], METAL, GOLD, 2)
            d.line((11, 6, 11, 12), BONE, 3)
            disk(d, 11, 15, 1, GOLD)
        elif icon == "WorldSize":
            disk(d, 11, 11, 9, "#256d97", ICE)
            d.polygon([(6, 6), (11, 5), (15, 7), (9, 12), (7, 11)], "#88df9b")
            d.polygon([(8, 21), (15, 8), (22, 21)], GOLD, INK)
            d.line((15, 13, 15, 16), INK, 2)
            d.point((15, 18), INK)
        elif icon == "Report":
            d.rectangle((4, 2, 18, 21), METAL, BONE)
            for y in (6, 10, 14):
                d.line((7, y, 13, y), GOLD, 2)
            d.line((11, 16, 21, 16), ICE, 3)
            d.line([(17, 12), (21, 16), (17, 20)], ICE, 2)
        elif icon == "Checklist":
            d.polygon([(3, 3), (20, 3), (16, 12), (11, 16), (6, 12)], "#b35b37", GOLD, 2)
            d.line([(8, 8), (11, 11), (16, 5)], BONE, 2)
            d.line((11, 15, 11, 20), GOLD, 3)
            d.line((6, 20, 16, 20), GOLD, 2)
        elif icon == "Converter":
            for y, k, col in ((7, 1, ICE), (16, -1, GOLD)):
                d.line((3, y, 20, y), col, 2)
                d.line([(11+5*k, y-4), (11+9*k, y), (11+5*k, y+4)], col, 2)
        else:
            d.line((11, 3, 11, 19), BONE, 3)
            d.line([(2, 10), (4, 16), (11, 21), (18, 16), (20, 10)], ICE, 2)
            d.line((6, 8, 16, 8), GOLD, 2)
            gem(d, 11, 4, 3, GOLD)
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


def badges():
    for index, name in enumerate(("IEoRP", "IEoOC", "IEoL", "IEoRu")):
        a = TINTS[index]
        im, d = canvas(80)
        d.rounded_rectangle((1, 1, 78, 78), radius=13, fill=INK, outline=METAL, width=3)
        for r in range(36, 20, -1):
            disk(d, 40, 40, r, (int(28+(36-r)*6), 13+(36-r), 43+(36-r)*2))
        disk(d, 40, 40, 25, INK, a, 3)
        d.arc((14, 14, 66, 66), 190, 304, BONE, 2)
        for i in range(16):
            t = math.tau*i/16
            gem(d, round(40+32*math.cos(t)), round(40+32*math.sin(t)), 3 if i % 4 == 0 else 2, a, METAL)
        if index == 0:
            d.polygon([(19, 27), (32, 38), (40, 20), (48, 38), (61, 27), (53, 52), (27, 52)], GOLD, INK, 2)
            d.line((28, 54, 52, 54), BONE, 2)
            gem(d, 40, 42, 9, FIRE)
            gem(d, 40, 42, 5, METAL, BONE)
        elif index == 1:
            for i in range(8):
                t = i*math.pi/4
                gem(d, round(40+16*math.cos(t)), round(40+16*math.sin(t)), 6, a)
            disk(d, 40, 40, 16, METAL, GOLD, 3)
            d.line([(29, 40), (36, 47), (51, 32)], BONE, 5)
        elif index == 2:
            d.polygon([(3, 51), (52, 34), (77, 29), (46, 42)], FIRE)
            d.line((4, 51, 76, 29), BONE, 3)
            d.arc((22, 21, 58, 59), 164, 342, GOLD, 4)
            disk(d, 40, 40, 14, INK, GOLD)
            d.line((19, 47, 60, 35), BONE, 2)
        else:
            d.line([(29, 57), (39, 43), (32, 42), (28, 36), (30, 28), (36, 25), (50, 25), (50, 56)], BONE, 5)
            d.line((36, 43, 50, 43), IRIS, 4)
        flare(d, 20, 23, 8, BONE)
        flare(d, 60, 56, 4, a)
        save(MODS / name / "icon", im)
        save(MODS / name / "icon_small", im.resize((30, 30), Image.Resampling.LANCZOS))
        save(MODS / name / "icon_workshop", im.resize((512, 512), NEAREST))


def compile_effects(fxc):
    kits = Path(os.environ.get("ProgramFiles(x86)", "C:/Program Files (x86)")) / "Windows Kits/10/bin"
    sdk = sorted(kits.glob("*/x64/fxc.exe"))
    compiler = fxc or os.environ.get("FXC") or shutil.which("fxc") or (sdk[-1] if sdk else None)
    if not compiler:
        raise SystemExit("Set FXC to the Windows SDK fxc.exe or use --images-only.")
    with tempfile.TemporaryDirectory() as temp:
        for path in sorted((LIGHT / "Effects").glob("*.fx")):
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
