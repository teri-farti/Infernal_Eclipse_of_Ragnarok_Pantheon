"""Original Keeper equipment. Coordinates are Terraria's logical two-pixel grid."""
from PIL import Image, ImageDraw, ImageFilter

ink, coal, slate, lilac = "#100b20", "#2a1c40", "#514278", "#988bc9"
bronze, brass, gold, ivory = "#702c32", "#d36529", "#ffbe49", "#fff4b0"
aqua, blue, white, pink, violet = "#64fff5", "#2273ad", "#fffdf2", "#fc6185", "#ae65ff"


def blank(w, h=None):
    im = Image.new("RGBA", (w, h or w))
    return im, ImageDraw.Draw(im)


def rim(im):
    outline = Image.new("RGBA", im.size, ink)
    outline.putalpha(im.getchannel("A").filter(ImageFilter.MaxFilter(3)))
    return Image.alpha_composite(outline, im)


def jewel(d, x, y, radius, color, line=ink):
    r = radius
    d.polygon([(x-r, y), (x, y-r), (x+r, y), (x, y+r)], color, line)
    d.point((x, y-r+1), white)


def shrine(solar):
    # Half-patterns carved from a single gold ramp. The pedestal is split into
    # three 8x8 cells for placement, the upper figure remains one floating sprite.
    relief = (
        "................",
        "...............5",
        "..4...........75",
        "..65.....4...764",
        "..776....54..642",
        "..57664..5624532",
        "...4577533563256",
        ".6..356764257543",
        ".574..2465322321",
        "..57653134214666",
        "...4457624176311",
        "..53.24631364371",
        "..4763.521243561",
        "....457321134561",
        "....324652411354",
        ".....65313653111",
        ".....24215456634",
        ".......145232357",
        "........3.156324",
        "..........242.15",
        "..........2....4",
        "...............2",
        "................",
    )
    plinth = (
        "....45566777",
        ".....2334554",
        "....13543213",
        "...156721356",
        "..1476311467",
        ".14665325443",
        ".22222222222",
        "............",
    )
    sun = ("#241908", "#433008", "#685115", "#917923", "#bda137", "#d9c555", "#f7e780", "#fffec3")
    dusk = ("#171027", "#33214c", "#533571", "#8053a0", "#906fd4", "#c6a9ec", "#83e9fb", "#e7fffb")
    gilding = ("#26152b", "#4d2238", "#763544", "#bd5850", "#ee8251", "#fcc667", "#ffe893", "#fffce6")

    def carve(rows, base):
        w = len(rows[0])
        im, pen = blank(w*2, len(rows))
        for y, row in enumerate(rows):
            assert len(row) == w
            for x, cell in enumerate(row):
                if cell == ".":
                    continue
                tone = int(cell)
                inlay = x >= w-2 or (not base and x >= 9 and y <= 8)
                ramp = sun if solar else gilding if inlay else dusk
                pen.point((x, y), ramp[tone])
                # Bounce light on the shadow side of the crown and plinth.
                shade = max(1, tone - (1 if y < 9 or x < w-4 else 0))
                pen.point((2*w-1-x, y), ramp[shade])
        outline = Image.new("RGBA", im.size, (sun if solar else dusk)[0])
        outline.putalpha(im.getchannel("A").filter(ImageFilter.MaxFilter(3)))
        return Image.alpha_composite(outline, im)

    face = carve(relief, False)
    base = carve(plinth, True)
    icon, _ = blank(32, 32)
    icon.paste(face)
    icon.paste(base, (4, 24))
    sheet, _ = blank(32, 59)
    for i in range(3):
        sheet.paste(base.crop((8*i, 0, 8*i+8, 8)), (9*i, 27))
    sheet.paste(face, (0, 36))
    return icon, sheet


def orbit(d, x, y, r, tint):
    d.ellipse((x-r, y-r, x+r, y+r), coal, gold)
    d.arc((x-r+1, y-r+1, x+r-1, y+r-1), 150, 305, ivory)
    d.ellipse((x-r+2, y-r+2, x+r-2, y+r-2), ink, tint)
    jewel(d, x, y, r-2, tint)
    d.point((x, y), white)


# Each ramp runs from a coloured shadow to a specular highlight. Keep the
# one-cell silhouettes, facets and light sources on the 2x2 inventory grid.
steel = ("#1e1937", "#2d294f", "#48476e", "#6a7299", "#93abcb", "#c5e0ee", "#f7ffff")
amber = ("#462039", "#833746", "#b95438", "#e98736", "#ffc24b", "#ffeb91", "#fffbe1")
solar = ("#521936", "#962039", "#e33936", "#ff6842", "#ffa346", "#ffe587", "#ffffd8")
aurora = ("#202048", "#234078", "#187fa1", "#22bfd1", "#55fbe7", "#baffec", "#f5ffff")
orchid = ("#2e164c", "#562369", "#8035b0", "#aa5aea", "#e694fe", "#ffbfec", "#fff0ff")
rose = ("#471a41", "#89245b", "#cb3474", "#fc6391", "#ffa8ab", "#ffdcbb", "#fff9e6")
jade = ("#113549", "#12615d", "#18a078", "#43d892", "#9dffbd", "#daffce", "#fffff2")


def shard(d, tail, ridge, tip, breadth, ramp):
    """Split a tapered metal plate on its folded spine."""
    dx, dy = tip[0] - tail[0], tip[1] - tail[1]
    k = breadth / max(1, (dx * dx + dy * dy)**.5)
    a = round(ridge[0] + dy*k), round(ridge[1] - dx*k)
    b = round(ridge[0] - dy*k), round(ridge[1] + dx*k)
    d.polygon([tail, a, tip, b], ramp[1], ink)
    d.polygon([tail, a, tip, ridge], ramp[3])
    d.line([tail, ridge, tip], ramp[5])
    d.line([a, tip], ramp[2])
    d.point(ridge, ramp[6])


def socket(d, x, y, r, light, case=amber):
    """Faceted rivet, with the brightest reflection on the upper left."""
    d.ellipse((x-r, y-r, x+r, y+r), case[0], ink)
    rect = (x-r+1, y-r+1, x+r-1, y+r-1)
    d.arc(rect, 5, 147, case[3])
    d.arc(rect, 165, 310, case[5])
    k = r-2
    d.polygon([(x, y-k), (x+k, y), (x, y+k), (x-k, y)], light[2])
    d.line([(x-k, y), (x, y-k), (x+k-1, y-1)], light[4])
    d.line((x-1, y, x+1, y), light[5])
    d.line((x, y-1, x, y+1), light[6])


def shaft(d, size, end, light):
    """Diagonal grip with recessed wrapping and a counterweight."""
    for offset, pigment in enumerate((ink, steel[4], steel[2], steel[1], ink), -2):
        d.line((3, size-4+offset, end, size-1-end+offset), pigment)
    for x in range(6, end-1, 4):
        y = size-1-x
        d.line((x-1, y-2, x+2, y+1), amber[1])
        d.line((x-1, y-1, x+1, y+1), amber[4])
        d.point((x, y), light[4])
    shard(d, (7, size-8), (4, size-5), (1, size-2), 3, amber)
    d.point((4, size-5), light[5])


def glint(d, x, y, light):
    d.line((x-1, y, x+1, y), light[4])
    d.line((x, y-2, x, y+2), light[3])
    d.point((x, y), light[6])


def contour(im):
    """Keep the one-pixel tips light against a dark background."""
    mask = im.getchannel("A")
    outer = Image.new("RGBA", im.size, "#201931")
    outer.putalpha(mask.filter(ImageFilter.MaxFilter(3)))
    for x in range(1, im.width-1):
        for y in range(1, im.height-1):
            if mask.getpixel((x, y)):
                continue
            nearby = [im.getpixel((x+dx, y+dy)) for dx, dy in ((0, -1), (-1, 0), (0, 1), (1, 0))]
            lit = max(nearby, key=lambda pixel: sum(pixel[:3]))
            if lit[3] and sum(lit[:3]) > 460:
                outer.putpixel((x, y), tuple((v*2 + a)//5 for v, a in zip(lit, (20, 12, 72))) + (255,))
            elif not any(pixel[3] for pixel in nearby):
                outer.putpixel((x, y), (0, 0, 0, 0))
    return Image.alpha_composite(outer, im)


def meridian():
    # The cutting edge is suspended over a serrated, hollow spine.
    im, d = blank(40)
    shaft(d, 40, 14, solar)
    d.polygon([(9, 25), (14, 17), (17, 18), (20, 12), (23, 12), (25, 8),
               (29, 8), (38, 1), (35, 10), (29, 18), (24, 21), (16, 29)], steel[1], ink)
    d.polygon([(13, 23), (20, 15), (22, 16), (26, 10), (30, 9), (37, 3),
               (29, 13), (26, 13), (19, 21)], steel[3])
    d.line([(14, 21), (20, 15), (23, 15), (26, 11), (30, 9), (38, 1)], steel[6])
    d.line([(15, 23), (20, 18), (23, 18), (27, 14), (30, 14)], steel[2])
    d.line([(14, 24), (20, 19), (23, 19), (26, 16), (28, 16)], solar[2])
    d.line([(14, 25), (18, 21), (21, 20)], solar[5])
    shard(d, (15, 20), (17, 16), (17, 10), 2, steel)
    shard(d, (18, 17), (22, 11), (29, 4), 2, amber)
    d.line([(18, 16), (20, 11), (24, 9)], amber[3])
    d.line([(22, 12), (25, 9), (29, 8)], solar[5])
    # A graduated flare from white-hot gold to molten rose.
    d.polygon([(38, 1), (37, 11), (34, 17), (30, 21), (23, 25), (14, 28),
               (20, 23), (29, 17), (34, 11)], solar[2], solar[1])
    d.line([(38, 1), (36, 10), (33, 16), (29, 20), (23, 24), (16, 27)], solar[4], 2)
    d.line([(38, 1), (35, 11), (32, 16), (28, 20), (23, 23)], solar[6])
    d.line([(20, 25), (27, 22), (31, 19)], solar[5])
    d.line([(17, 26), (24, 25), (29, 22)], rose[3])
    d.line([(31, 18), (36, 13), (37, 10)], amber[5])
    d.line([(25, 18), (28, 18), (32, 14)], steel[4])
    shard(d, (13, 26), (8, 24), (3, 13), 3, steel)
    shard(d, (13, 26), (11, 20), (12, 12), 3, amber)
    shard(d, (13, 26), (20, 29), (29, 27), 3, steel)
    shard(d, (12, 27), (16, 32), (23, 34), 2, amber)
    d.line([(3, 13), (5, 20), (8, 24), (12, 25)], solar[4])
    d.line([(8, 21), (8, 17), (9, 18)], steel[5])
    d.line([(10, 28), (15, 32), (20, 32)], solar[5])
    d.line([(17, 28), (23, 30), (26, 29)], rose[3])
    socket(d, 13, 26, 5, solar)
    d.line([(13, 28), (13, 25), (18, 20)], solar[6])
    glint(d, 33, 15, solar)
    return contour(im)


def parallax():
    im, d = blank(35, 48)
    # A compound recurve with an open truss between the cam and the grip.
    for top in (True, False):
        def p(x, y):
            return x, y if top else 47-y

        def rail(color, *pts):
            d.line([p(x, y) for x, y in pts], color)

        rail(aurora[1], (8, 7), (2, 23))
        rail(aurora[3], (6, 12), (3, 20))
        d.polygon([p(4, 3), p(12, 6), p(20, 7), p(24, 5), p(22, 11),
                   p(27, 14), p(23, 15), p(20, 12), p(15, 11), p(10, 12)], steel[1], ink)
        shard(d, p(17, 10), p(10, 7), p(1, 2), 3, steel)
        shard(d, p(15, 10), p(14, 6), p(11, 1), 2, aurora)
        shard(d, p(16, 10), p(22, 8), p(29, 3), 2, amber)
        shard(d, p(19, 11), p(25, 13), p(32, 12), 2, steel)
        rail(aurora[3], (2, 4), (9, 10), (13, 11), (17, 17), (16, 21))
        rail(aurora[5], (4, 5), (10, 8), (13, 8))
        rail(steel[4], (16, 7), (19, 6), (22, 6))
        rail(steel[2], (16, 12), (19, 16), (18, 19))
        rail(steel[5], (21, 12), (23, 15), (22, 18), (18, 20))
        rail(amber[3], (25, 14), (23, 19), (19, 21))
        rail(aurora[4], (24, 12), (27, 12), (31, 10))
        rail(steel[3], (13, 21), (17, 18), (20, 19), (22, 21))
        rail(aurora[4], (13, 20), (18, 18), (21, 19))
        rail(amber[5], (9, 11), (11, 14), (14, 15))
        socket(d, *p(17, 10), 3, aurora, steel)
    d.rectangle((15, 20, 19, 27), steel[2], steel[0])
    d.line((16, 20, 16, 26), amber[5])
    d.line((3, 23, 30, 23), aurora[3])
    d.line((9, 24, 27, 24), aurora[1])
    shard(d, (19, 23), (26, 23), (33, 23), 3, aurora)
    d.line([(22, 19), (26, 22), (31, 23), (26, 24), (22, 27)], amber[4])
    d.line((23, 23, 32, 23), aurora[6])
    return contour(im)


def scepter():
    # A split halo cupped by the talons of a black-gold sceptre.
    im, d = blank(39)
    shaft(d, 39, 23, solar)
    d.line([(6, 32), (11, 26), (14, 25), (22, 16)], steel[4])
    d.line([(16, 23), (20, 17), (21, 12)], amber[3], 2)
    d.arc((15, 2, 36, 23), 12, 255, amber[1], 4)
    d.arc((15, 2, 36, 23), 78, 243, amber[5])
    d.arc((17, 4, 34, 21), 19, 200, steel[3], 2)
    d.arc((19, 6, 32, 19), 66, 219, solar[4])
    shard(d, (20, 20), (14, 16), (12, 6), 3, steel)
    shard(d, (17, 12), (19, 6), (27, 1), 2, amber)
    shard(d, (20, 20), (27, 24), (35, 22), 3, steel)
    shard(d, (26, 22), (33, 18), (37, 10), 3, amber)
    shard(d, (14, 27), (15, 21), (11, 16), 2, amber)
    shard(d, (12, 26), (18, 24), (23, 28), 2, steel)
    d.line([(15, 7), (15, 11), (17, 15)], solar[3])
    d.line([(24, 21), (29, 21), (34, 17)], solar[5])
    d.line([(18, 8), (21, 5), (24, 5)], solar[3])
    d.line([(10, 11), (12, 17), (14, 19)], amber[4])
    d.line([(23, 24), (28, 26), (31, 25)], solar[3])
    d.line([(9, 28), (10, 24), (13, 21)], amber[5])
    d.line([(16, 25), (14, 28), (10, 30)], steel[4])
    socket(d, 18, 20, 4, solar, steel)
    # Suspended flare with a bright narrow slit.
    d.polygon([(27, 3), (29, 9), (34, 12), (29, 14), (26, 19), (25, 14),
               (21, 12), (25, 10)], solar[2], solar[1])
    d.line([(24, 12), (27, 10), (30, 12), (27, 14), (24, 12)], solar[4])
    d.line((27, 6, 27, 16), solar[5])
    d.line((22, 12, 32, 12), solar[5])
    d.line((27, 10, 27, 13), solar[6], 2)
    d.point([(23, 9), (24, 15), (30, 8), (32, 15)], solar[4])
    glint(d, 34, 4, amber)
    return contour(im)


def watcher():
    im, d = blank(40)
    shaft(d, 40, 23, aurora)
    d.line([(6, 32), (12, 25), (14, 25), (20, 19)], aurora[3])
    # Unequal folded wing plates make the staff readable at hotbar scale.
    for i, tip in enumerate([(6, 3), (6, 9), (8, 15), (10, 21)]):
        shard(d, (24-i, 17+i), (14-i, 11+i*3), tip, 3, steel)
        d.line([(tip[0]+1, tip[1]+1), (12, 10+i*3), (16, 12+i*3)], aurora[3])
        d.point((tip[0]+1, tip[1]+1), aurora[6])
    for i, tip in enumerate([(38, 21), (36, 27), (33, 31)]):
        shard(d, (24-i, 13+i*3), (31-i*2, 18+i*3), tip, 3, steel)
        d.line([(29-i, 17+i*3), (33-i, 21+i*3)], aurora[4])
    shard(d, (19, 15), (15, 8), (16, 1), 3, amber)
    shard(d, (19, 19), (25, 22), (27, 32), 3, amber)
    shard(d, (22, 13), (26, 7), (36, 2), 3, steel)
    d.ellipse((17, 6, 33, 22), steel[0], steel[3], 2)
    d.arc((17, 6, 33, 22), 100, 242, amber[4], 2)
    d.arc((17, 6, 33, 22), 210, 301, amber[6])
    d.arc((19, 8, 31, 20), 290, 95, aurora[2])
    d.polygon([(19, 14), (23, 10), (27, 10), (31, 14), (27, 17), (23, 17)], aurora[2])
    d.line([(20, 14), (24, 11), (27, 11), (30, 14)], aurora[5])
    d.line((22, 14, 28, 14), aurora[4], 3)
    d.line((25, 11, 25, 16), steel[0])
    d.point((24, 12), white)
    d.line([(22, 18), (25, 19), (28, 18)], aurora[3])
    d.line([(27, 7), (31, 9), (32, 12)], steel[5])
    d.line([(31, 16), (34, 17), (37, 15)], amber[4])
    d.line([(16, 12), (13, 9), (13, 5)], amber[4])
    d.line([(27, 24), (28, 29), (26, 31)], amber[5])
    d.point([(18, 10), (20, 8), (26, 6), (30, 19)], aurora[6])
    d.line([(16, 20), (21, 23), (22, 26)], steel[5])
    socket(d, 16, 23, 3, aurora)
    return contour(im)


def solace():
    # A flowering crozier. Offset curled vanes embrace a radiant green cross.
    im, d = blank(37)
    shaft(d, 37, 22, jade)
    d.line([(5, 28), (10, 26), (13, 21), (18, 19)], jade[3])
    d.line([(4, 29), (10, 27), (14, 22), (19, 21)], amber[4])
    d.arc((13, 3, 33, 23), 330, 271, jade[1], 3)
    d.arc((14, 4, 32, 22), 28, 205, jade[4])
    for tail, knee, point in [((18, 18), (11, 16), (5, 8)), ((19, 18), (14, 11), (13, 2)),
                              ((17, 20), (24, 25), (30, 26)), ((21, 19), (28, 21), (35, 19))]:
        shard(d, tail, knee, point, 3, steel)
        d.line([knee, point], jade[4])
    shard(d, (15, 19), (11, 20), (6, 17), 2, amber)
    shard(d, (14, 23), (19, 26), (20, 30), 2, amber)
    d.line([(13, 20), (19, 22), (24, 22), (29, 19)], amber[5])
    d.arc((12, 2, 36, 26), 173, 268, amber[4], 2)
    d.line([(24, 2), (28, 4), (30, 6)], amber[5])
    d.line([(14, 9), (18, 6), (26, 4), (28, 2)], jade[3])
    d.line([(18, 16), (19, 19), (24, 21), (29, 18)], jade[4])
    d.line([(29, 15), (32, 14), (34, 10), (34, 7)], amber[4])
    d.line([(12, 17), (8, 15), (8, 12)], amber[5])
    d.line([(22, 24), (25, 27), (32, 28)], jade[3])
    d.line([(10, 21), (8, 24), (4, 25)], jade[4])
    d.line([(15, 23), (12, 29), (8, 31)], jade[4])
    d.point([(19, 8), (26, 6), (29, 17), (21, 16)], jade[5])
    d.polygon([(24, 5), (26, 10), (31, 12), (26, 14), (24, 19), (22, 14),
               (17, 12), (22, 10)], jade[3], jade[1])
    d.line((24, 5, 24, 18), jade[5], 2)
    d.line((18, 12, 30, 12), jade[5], 2)
    d.line((24, 9, 24, 14), white)
    glint(d, 32, 6, jade)
    socket(d, 16, 20, 4, jade)
    return contour(im)


def eventide():
    im, d = blank(41)
    shaft(d, 41, 22, orchid)
    shard(d, (6, 34), (11, 26), (13, 18), 2, orchid)
    shard(d, (9, 31), (17, 27), (22, 30), 3, steel)
    d.line([(12, 29), (16, 23), (22, 18)], orchid[4])
    for i in range(3):
        shard(d, (17+i*2, 24), (12-i, 18-i*3), (5+i, 18-i*5), 3, steel)
        shard(d, (18, 22-i*2), (25+i*3, 27+i), (24+i*6, 34-i*2), 3, steel)
    d.arc((12, 1, 38, 27), 8, 242, orchid[2], 3)
    d.arc((12, 1, 38, 27), 145, 226, orchid[5])
    d.arc((14, 3, 36, 25), 232, 68, steel[4])
    d.ellipse((17, 5, 34, 22), ink, orchid[3], 2)
    d.arc((17, 5, 34, 22), 156, 306, orchid[6])
    d.arc((18, 6, 33, 21), 9, 193, rose[4])
    d.line([(9, 20), (16, 19), (31, 11), (39, 6)], rose[2], 3)
    d.line([(9, 20), (16, 18), (31, 11), (39, 6)], orchid[5])
    d.line([(21, 16), (29, 12)], white)
    d.line([(18, 6), (15, 14), (17, 22), (22, 24), (29, 24)], orchid[1])
    # Tilted lens, crossed by a narrow stream of glowing debris.
    d.line([(13, 17), (19, 17), (29, 12), (32, 7)], rose[4])
    d.line([(18, 19), (24, 17), (31, 12), (36, 10)], orchid[3])
    d.line([(20, 11), (22, 9), (25, 8)], orchid[2])
    d.line([(26, 19), (29, 18), (31, 15)], orchid[2])
    d.line([(9, 17), (7, 13), (7, 10)], rose[4])
    d.line([(23, 26), (25, 29), (29, 30)], orchid[4])
    d.point([(22, 12), (28, 16), (34, 13), (29, 2)], orchid[5])
    socket(d, 15, 24, 4, orchid, steel)
    for x, y in ((12, 6), (35, 19), (31, 3)):
        glint(d, x, y, orchid)
    return contour(im)


def corona():
    # Rapidly rotating sun wheel. Blades have a bright leading edge and
    # a stepped scoop with a visible gap at each trailing edge.
    im, d = blank(26)
    for _ in range(4):
        d.polygon([(3, 10), (6, 5), (11, 2), (20, 1), (16, 4), (22, 6),
                   (14, 6), (9, 9)], steel[1], steel[0])
        d.line([(3, 10), (6, 5), (11, 2), (20, 1)], solar[3])
        d.line([(6, 6), (11, 3), (17, 2)], solar[5])
        d.line([(9, 7), (13, 5), (17, 5)], steel[4])
        d.line([(10, 4), (13, 3)], white)
        shard(d, (11, 11), (8, 8), (3, 4), 2, amber)
        im = im.transpose(Image.Transpose.ROTATE_90)
        d = ImageDraw.Draw(im)
    d.ellipse((6, 6, 19, 19), steel[0], steel[2])
    d.ellipse((8, 8, 17, 17), solar[0], solar[3], 2)
    d.arc((8, 8, 17, 17), 159, 304, solar[6])
    d.line([(12, 6), (14, 11), (19, 12), (14, 14), (13, 19), (11, 14),
            (6, 13), (11, 11), (12, 6)], amber[4])
    d.rectangle((11, 11, 14, 14), solar[5])
    d.rectangle((12, 12, 13, 13), white)
    return contour(im)


def fang():
    im, d = blank(32)
    # Serrated single-edged throwing quill with a split tail.
    d.polygon([(1, 30), (5, 21), (10, 18), (12, 10), (17, 10), (21, 5),
               (30, 1), (25, 13), (21, 14), (17, 21), (12, 20)], steel[1], steel[0])
    shard(d, (5, 26), (14, 14), (30, 1), 4, steel)
    d.line([(3, 28), (11, 18), (15, 15), (21, 9), (30, 1)], orchid[4], 2)
    d.line([(9, 20), (17, 13), (20, 9)], orchid[6])
    d.line([(10, 21), (17, 18), (21, 13), (23, 12), (28, 4)], rose[3])
    for n in range(3):
        x, y = 8+5*n, 20-5*n
        shard(d, (x, y+1), (x, y-4), (x-1, y-9), 2, orchid)
        d.line([(x, y+3), (x+3, y+3), (x+7, y)], steel[4])
    shard(d, (8, 23), (5, 18), (2, 15), 2, steel)
    shard(d, (11, 22), (13, 25), (16, 26), 2, steel)
    socket(d, 9, 22, 4, rose, steel)
    d.line((2, 29, 6, 25), orchid[3])
    return contour(im)


def lyre():
    im, d = blank(32, 35)
    d.line([(5, 6), (14, 10), (25, 5)], amber[1], 3)
    d.line([(6, 5), (14, 9), (25, 4)], amber[5])
    for i, x in enumerate(range(10, 24, 3)):
        d.line((x, 9-abs(2-i), x-2, 26), rose[1], 2)
        d.line((x, 9-abs(2-i), x-2, 26), rose[3+i%3])
    for side in (-1, 1):
        def p(x, y):
            return 15 + side*x + (side == 1), y
        d.line([p(0, 29), p(10, 24), p(12, 18), p(8, 9), p(12, 3)], steel[0], 5)
        d.line([p(0, 28), p(9, 24), p(11, 18), p(8, 9), p(12, 3)], amber[3], 3)
        d.line([p(0, 27), p(8, 23), p(10, 17), p(7, 9)], amber[5])
        shard(d, p(9, 13), p(12, 8), p(10, 1), 3, steel)
        shard(d, p(10, 21), p(12, 16), p(15, 11), 2, rose)
        shard(d, p(3, 28), p(9, 26), p(15, 20), 3, steel)
        d.line([p(5, 27), p(10, 25), p(12, 22)], rose[4])
        socket(d, *p(10, 8), 3, rose)
        shard(d, p(1, 28), p(5, 30), p(10, 30), 2, amber)
    socket(d, 15, 26, 6, rose, steel)
    d.line([(12, 24), (15, 22), (18, 24)], amber[5])
    glint(d, 16, 15, rose)
    return contour(im)


def orrery():
    im, d = blank(35)
    # A skewed orbital track crossing a five-point ritual crown.
    d.ellipse((5, 5, 29, 29), None, steel[1], 4)
    d.ellipse((6, 6, 28, 28), None, amber[4])
    d.arc((8, 8, 26, 26), 165, 311, steel[5])
    d.arc((8, 8, 26, 26), 340, 125, orchid[2])
    for px, py, x, y in [(17, 1, 17, 6), (33, 12, 28, 14), (27, 31, 24, 26),
                          (7, 31, 10, 26), (1, 12, 6, 14)]:
        shard(d, (17, 17), (x, y), (px, py), 4, steel)
        socket(d, x, y, 3, orchid, steel)
        d.point((px, py), amber[5])
    d.line([(2, 26), (6, 21), (25, 9), (31, 8)], orchid[2])
    d.line([(2, 26), (10, 25), (28, 14), (31, 8)], orchid[4])
    d.line([(8, 25), (13, 23), (22, 18)], orchid[6])
    socket(d, 17, 17, 6, orchid)
    glint(d, 17, 17, aurora)
    d.line([(15, 30), (17, 33), (19, 30)], steel[4])
    return contour(im)


def weapons():
    yield "Meridian", meridian()
    yield "Parallax", parallax()
    yield "EclipseScepter", scepter()
    yield "WatcherStaff", watcher()
    yield "Solace", solace()
    yield "Eventide", eventide()
    yield "CoronaDisc", corona()
    yield "UmbraFang", fang()
    yield "AstralLyre", lyre()
    yield "EclipseOrrery", orrery()


def missiles(icons):
    for key, tint, length in [("ZenithArrow", aqua, 22), ("ShadowQuill", violet, 19),
                              ("WatcherLance", ivory, 17), ("GraceRay", "#86ffc1", 19),
                              ("SigilSpear", violet, 30)]:
        im, d = blank(length, 11)
        d.polygon([(1, 5), (length-10, 3), (length-2, 5), (length-10, 7)], tint, brass)
        d.line((2, 5, length-3, 5), white)
        if key == "ShadowQuill":
            d.line([(2, 1), (7, 4), (3, 3), (6, 6), (1, 9)], pink)
        elif key == "GraceRay":
            d.line((9, 1, 9, 9), tint, 3)
            d.line((9, 2, 9, 8), white)
        else:
            d.line([(length-13, 1), (length-9, 5), (length-13, 9)], gold)
            if key == "SigilSpear":
                d.ellipse((6, 1, 14, 9), None, tint)
                d.line([(1, 1), (5, 5), (1, 9)], ivory)
        yield key, rim(im)
    yield "ReturningCorona", icons["CoronaDisc"]
    im, d = blank(32)
    d.arc((3, 1, 30, 30), -80, 80, gold, 3)
    d.arc((-7, 1, 29, 30), -70, 70, ivory, 2)
    d.arc((-7, 2, 26, 29), -70, 70, pink)
    d.polygon([(16, 13), (31, 16), (16, 18), (23, 16)], ivory)
    yield "DaybreakArc", im
    im, d = blank(20)
    for x in (3, 7, 11):
        d.arc((x-5, 1, x+7, 18), -75, 75, pink, 2)
        d.arc((x-5, 2, x+7, 17), -56, 56, white)
    yield "Overtone", im
    im, d = blank(18)
    d.ellipse((2, 2, 15, 15), ink, violet, 2)
    d.arc((2, 2, 15, 15), 160, 310, ivory)
    d.arc((0, 5, 17, 12), -12, 168, pink)
    yield "VoidCollapse", im
    im, d = blank(24, 16)
    for i in (-1, 1):
        for j in range(3):
            d.line((11+i*5, 8+j, 11+i*(10-j), 2+4*j), gold, 2)
            d.point((11+i*(10-j), 2+4*j), ivory)
    orbit(d, 11, 8, 6, aqua)
    yield "SunWatcher", rim(im)


def armor():
    # 40x56 in-game frames. Composite torso anchors are separate from both pauldrons and hands.
    head, d = blank(20, 28)
    d.polygon([(4, 3), (9, 5), (14, 3), (15, 9), (12, 12), (6, 10)], coal, brass)
    d.line([(3, 2), (7, 5), (13, 4), (16, 1), (15, 6), (13, 7)], gold)
    d.line([(4, 6), (9, 8), (15, 7)], lilac)
    d.line([(10, 9), (14, 8)], aqua)
    d.line([(5, 7), (7, 9), (11, 11)], brass)
    d.line([(6, 6), (3, 5), (1, 3)], ivory)
    jewel(d, 11, 5, 2, pink, gold)
    head = rim(head)
    chest, d = blank(20, 28)
    d.polygon([(4, 10), (14, 10), (14, 14), (13, 16), (15, 20), (10, 18), (4, 20), (5, 15)], coal, brass)
    d.line([(6, 11), (11, 13), (14, 11)], ivory)
    d.line([(7, 13), (11, 15), (13, 13)], lilac)
    d.line([(5, 15), (10, 17), (13, 15)], gold)
    d.line([(5, 17), (9, 18), (6, 18)], lilac)
    jewel(d, 11, 13, 2, aqua, gold)
    chest = rim(chest)
    body, _ = blank(180, 112)
    for row in (0, 2):
        for col in (0, 1):
            body.paste(chest, (col*20, row*28))
            pauldron, d = blank(20, 28)
            x = 6 if col == 0 else 13
            d.polygon([(x-4, 9), (x, 10), (x+2, 12), (x, 14), (x-2, 13)], slate, gold)
            d.line((x-2, 10, x, 11), ivory)
            d.point((x, 12), violet)
            body.paste(rim(pauldron), (col*20, (row+1)*28))
    # Front and rear arms have distinct anchors. Use the same coordinates on both body types.
    for row, poses in enumerate([[(6, 17), (5, 5), (13, 6), (16, 12), (14, 16), (3, 12), (1, 12)],
                                 [(5, 5), (5, 17), (9, 16), (3, 16), (2, 15), (6, 12), (5, 12)]]):
        for col, (x, y) in enumerate(poses, start=2):
            for back in (False, True):
                arm, d = blank(20, 28)
                shoulder = 12 if back else 6
                end = 19-x if back and row == 1 else x+5 if back and x < 8 else x
                end = min(end, 17)
                d.line((shoulder, 12, end, y), slate if not back else coal, 3)
                d.line((shoulder, 11, end, y-1), brass)
                d.rectangle((end-1, y-1, end+1, y+1), coal, gold)
                d.point((end, y), aqua if not back else lilac)
                body.paste(rim(arm), (col*20, (row+2*back)*28))
    heads, _ = blank(20, 28*20)
    legs, _ = blank(20, 28*20)
    for n in range(20):
        heads.paste(head, (0, 28*n))
        feet, d = blank(20, 28)
        a, b = [(7, 23), (11, 23)], [(7, 22), (12, 21)]
        if n == 5:
            a = b
        if n >= 6:
            a = [[(6, 23), (11, 22)], [(5, 22), (12, 23)], [(6, 21), (11, 23)],
                 [(8, 21), (9, 23)], [(10, 22), (8, 23)], [(12, 23), (6, 22)], [(11, 23), (7, 23)]][(n-6)%7]
            if n >= 13:
                a = a[::-1]
        for k, (x, y) in enumerate(a):
            y += 1
            d.line((8+2*k, 16, x, y), coal, 4)
            d.line((8+2*k, 17, x, y), slate, 2)
            d.rectangle((x-1, y-3, x+1, y), slate, brass)
            d.line((x-1, y-3, x+1, y-2), gold)
            d.line((x-1, y, x+2, y), ivory)
            d.point((x, y-1), aqua)
        legs.paste(rim(feet), (0, 28*n))
    yield "ZenithVisor", head.crop((0, 0, 18, 14))
    icon = Image.alpha_composite(chest, body.crop((20, 28, 40, 56)))
    icon = Image.alpha_composite(icon, body.crop((0, 28, 20, 56)))
    yield "ZenithPlate", icon.crop((1, 8, 18, 22))
    yield "ZenithTreads", legs.crop((4, 15, 16, 26))
    yield "ZenithVisor_Head", heads
    yield "ZenithPlate_Body", body
    yield "ZenithTreads_Legs", legs


def equipment():
    icons = dict(weapons())
    for name, sprite in list(icons.items()) + list(armor()):
        yield "Items/" + name, sprite
    for name, sprite in missiles(icons):
        yield "Projectiles/" + name, sprite
    for name, tint in [("ZenithChord", pink), ("WatchersPact", aqua)]:
        im, d = blank(16)
        d.rounded_rectangle((0, 0, 15, 15), 3, slate, gold)
        if name == "ZenithChord":
            d.line([(4, 11), (4, 5), (11, 3), (11, 9)], tint, 2)
            d.ellipse((2, 10, 5, 13), ivory)
            d.ellipse((9, 8, 12, 11), ivory)
        else:
            orbit(d, 8, 8, 6, tint)
        yield "Buffs/" + name, im
