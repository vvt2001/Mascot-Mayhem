"""Draws the menu art: pixel font, button and panel frames. No packages needed.
Run from anywhere:  python make_ui.py   (writes to godot/art/ui). The title and the logos of the factions come from art-src/logos."""
import os, struct, unicodedata, zlib

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'godot', 'art', 'ui')

# 5x7 letters plus one row for tails, as columns of bits (lowest bit on top), from space to ~
FONT = """0000000000 00005F0000 0007000700 147F147F14 242A7F2A12 2313086462 3649562050 0008070300 001C224100 0041221C00
2A1C7F1C2A 08083E0808 0080703000 0808080808 0000606000 2010080402 3E5149453E 00427F4000 7249494946 2141494D33
1814127F10 2745454539 3C4A494931 4121110907 3649494936 464949291E 0000140000 0040340000 0008142241 1414141414
0041221408 0201590906 3E415D594E 7C1211127C 7F49494936 3E41414122 7F4141413E 7F49494941 7F09090901 3E41415173
7F0808087F 00417F4100 2040413F01 7F08142241 7F40404040 7F021C027F 7F0408107F 3E4141413E 7F09090906 3E4151215E
7F09192946 2649494932 03017F0103 3F4040403F 1F2040201F 3F4038403F 6314081463 0304780403 6159494D43 007F414141
0204081020 004141417F 0402010204 4040404040 0003070800 2054547840 7F28444438 3844444428 384444287F 3854545418
00087E0902 18A4A49C78 7F08040478 00447D4000 2040403D00 7F10284400 00417F4000 7C04780478 7C08040478 3844444438
FC18242418 18242418FC 7C08040408 4854545424 04043F4424 3C4040207C 1C2040201C 3C4030403C 4428102844 4C9090907C
4464544C44 0008364100 0000770000 0041360800 0201020402""".split()
assert len(FONT) == 95


def glyph(ch):
    cols = list(bytes.fromhex(FONT[ord(ch) - 32]))
    if any(cols):
        while not cols[0]: cols.pop(0)
        while not cols[-1]: cols.pop()
    else: cols = [0, 0]
    return cols


def rgb(h, a=255): return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


def picture(w, h): return [[(0, 0, 0, 0)] * w for _ in range(h)]


def save(name, px):
    raw = b''.join(b'\0' + b''.join(bytes(p) for p in row) for row in px)
    def chunk(t, d): return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d))
    with open(os.path.join(OUT, name), 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', len(px[0]), len(px), 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


def font():
    w, h, x, y = 128, 64, 1, 1
    px, lines = picture(w, h), []
    for i in range(95):
        ch = chr(32 + i); g = glyph(ch)
        if x + len(g) + 1 > w: x, y = 1, y + 10
        for cx, bits in enumerate(g):
            for cy in range(8):
                if bits >> cy & 1: px[y + cy][x + cx] = (255, 255, 255, 255)
        lines.append(f'char id={32 + i} x={x} y={y} width={len(g)} height=8 xoffset=0 yoffset=1 xadvance={len(g) + 1} page=0 chnl=15')
        x += len(g) + 2
    save('pixel_font.png', px)
    with open(os.path.join(OUT, 'pixel_font.fnt'), 'w', newline='\n') as f:
        f.write('info face="Pixel" size=10 bold=0 italic=0 charset="" unicode=1 stretchH=100 smooth=0 aa=1 padding=0,0,0,0 spacing=1,1 outline=0\n'
                f'common lineHeight=10 base=8 scaleW={w} scaleH={h} pages=1 packed=0 alphaChnl=0 redChnl=4 greenChnl=4 blueChnl=4\n'
                f'page id=0 file="pixel_font.png"\nchars count=95\n' + '\n'.join(lines) + '\n')


# ---- The same letters with the marks of Vietnamese ----

VOWELS = 'aăâeêioôơuưy'
TONES = ['', '\u0301', '\u0300', '\u0309', '\u0303', '\u0323']   # none, acute, grave, hook, tilde, dot below
SHAPES = {   # rows from top to bottom
    'acute': ['.#', '#.'], 'grave': ['#.', '.#'], 'hook': ['##.', '..#', '.#.'], 'thin hook': ['##', '.#', '#.'],
    'tilde': ['.##.#', '#.##.'], 'short tilde': ['.#.#', '#.#.'], 'hat': ['.#.', '#.#'], 'bowl': ['#...#', '.###.'],
}


def viet(ch):
    """A letter as a set of (x, y) and its width. y runs from 0 for the top of a capital to 6 for the line it stands on, marks reach from -3 to 8."""
    if ch in 'đĐ':
        bits = {(x + (ch == 'Đ'), y) for x, b in enumerate(glyph('d' if ch == 'đ' else 'D')) for y in range(8) if b >> y & 1}
        return bits | ({(3, 1), (4, 1), (5, 1)} if ch == 'đ' else {(0, 3), (1, 3), (2, 3)}), 6
    parts = unicodedata.normalize('NFD', ch)
    base, marks, big = parts[0], parts[1:], parts[0].isupper()
    bits = {(x, y) for x, b in enumerate(glyph(base)) for y in range(8) if b >> y & 1}
    width = len(glyph(base))
    if not marks: return bits, width
    if base == 'i': bits.discard((1, 0))
    tone = next((n for n, m in (('acute', '\u0301'), ('grave', '\u0300'), ('hook', '\u0309'), ('tilde', '\u0303')) if m in marks), '')
    hat = 'hat' if '\u0302' in marks else 'bowl' if '\u0306' in marks else ''

    def put(shape, x, y): bits.update((x + i, y + j) for j, row in enumerate(SHAPES[shape]) for i, c in enumerate(row) if c == '#')
    def middle(shape): return max(0, (width - len(SHAPES[shape][0])) // 2)

    low = big and (tone == 'hook' or hat and tone == 'tilde' or hat == 'bowl' and tone != '')   # a capital gives up one row for these
    if low: bits = {(x, y + 1 if y < 5 else y) for x, y in bits if y != 5}
    if '\u031b' in marks:   # the horn
        y = -1 + low if big else 1
        bits |= {(width, y), (width, y + 1)}
    if '\u0323' in marks: bits.add((5, 7) if base == 'y' else (width // 2, 8))
    if tone and base in 'iI' and tone == 'tilde': tone = 'short tilde'
    if not hat:
        if tone: put(tone, middle(tone), (-3 if big else -2 if tone == 'hook' else -1))
    elif not tone: put(hat, middle(hat), -3 if big else -1)
    elif hat == 'bowl':   # inside or above the bowl
        put(hat, 0, -1)
        if tone == 'acute': put(tone, 2, -3)
        elif tone == 'grave': put(tone, 1, -3)
        elif tone == 'hook': put(tone, 1, -3)
        else: put(tone, 0, -3)
    elif tone == 'tilde': put(hat, 1, -1); put(tone, 0, -3)
    elif big: put(hat, 0, -2 if tone == 'hook' else -3); put('thin hook' if tone == 'hook' else tone, 4, -3)
    elif tone == 'hook': put(hat, 1, -1); put('thin hook', 4, -3)
    elif tone == 'acute': put(hat, 1, -1); put(tone, 3, -3)
    else: put(hat, 1, -1); put(tone, 0, -3)
    return bits, max(x for x, _ in bits) + 1


def viet_font():
    letters = [chr(32 + i) for i in range(95)] + ['đ', 'Đ'] + sorted({unicodedata.normalize('NFC', v + t) for a in VOWELS for v in (a, a.upper()) for t in TONES} - set(map(chr, range(128))))
    w, h, x, y = 256, 128, 1, 1
    px, lines = picture(w, h), []
    for ch in letters:
        bits, width = viet(ch) if ord(ch) > 127 else ({(cx, cy) for cx, b in enumerate(glyph(ch)) for cy in range(8) if b >> cy & 1}, len(glyph(ch)))
        if x + width + 1 > w: x, y = 1, y + 14
        for cx, cy in bits: px[y + cy + 3][x + cx] = (255, 255, 255, 255)
        lines.append(f'char id={ord(ch)} x={x} y={y} width={width} height=12 xoffset=0 yoffset=0 xadvance={width + 1} page=0 chnl=15')
        x += width + 2
    save('pixel_font_vi.png', px)
    with open(os.path.join(OUT, 'pixel_font_vi.fnt'), 'w', newline='\n') as f:
        f.write('info face="Pixel Vietnamese" size=10 bold=0 italic=0 charset="" unicode=1 stretchH=100 smooth=0 aa=1 padding=0,0,0,0 spacing=1,1 outline=0\n'
                f'common lineHeight=12 base=10 scaleW={w} scaleH={h} pages=1 packed=0 alphaChnl=0 redChnl=4 greenChnl=4 blueChnl=4\n'
                f'page id=0 file="pixel_font_vi.png"\nchars count={len(lines)}\n' + '\n'.join(lines) + '\n')


# ---- Frames, stretched in nine parts ----

def frame(name, size, cut, rings, fill, low=None, studs=None):
    """rings: colours from the outside in, as (upper left, lower right). cut: size of the notched corners."""
    px = picture(size, size)
    for y in range(size):
        for x in range(size):
            u, v = min(x, size - 1 - x), min(y, size - 1 - y)
            if u + v < cut: continue
            d = min(u, v, u + v - cut)
            if d < len(rings):
                light = x + y < size - 1 if abs(x - y) > 0 else x < size // 2
                px[y][x] = rgb(rings[d][0 if light else 1])
            else: px[y][x] = rgb(fill)
    n = len(rings)
    if low:   # the thick lower edge that makes a button stand up
        for y in range(size - n - 2, size - n):
            for x in range(n, size - n):
                if px[y][x] == rgb(fill): px[y][x] = rgb(low)
    if studs:
        for cx, cy in ((4, 4), (size - 7, 4), (4, size - 7), (size - 7, size - 7)):
            for dy in range(3):
                for dx in range(3): px[cy + dy][cx + dx] = rgb('150f2b' if (dx + dy) % 4 == 0 and dx != 1 or dx == 2 and dy == 0 or dx == 0 and dy == 2 else studs)
            px[cy][cx + 1] = rgb('ffffff')
    save(name + '.png', px)


def frames():
    ink = ('150f2b', '150f2b')
    frame('button', 16, 2, [ink, ('8d80e0', '51459c')], '40377f', '2f285f')
    frame('button_on', 16, 2, [ink, ('fff2ad', 'e0912f')], '6a5bc7', '4c4098')
    frame('button_down', 16, 2, [ink, ('4a3f8f', '7d70cf')], '2f285f')
    frame('panel', 24, 3, [ink, ('8d80e0', '51459c'), ('3a3270', '3a3270'), ink], '1f1a3a', None, 'ffcf5a')
    frame('panel_advent', 24, 3, [ink, ('b79bff', '6a4bc4'), ('432f86', '432f86'), ink], '1f1838', None, 'd9c6ff')
    frame('panel_justice', 24, 3, [ink, ('ffb08a', 'c2453f'), ('7a2838', '7a2838'), ink], '2c1626', None, 'ffd95e')
    frame('panel_promise', 24, 3, [ink, ('ffe28a', 'd29a3a'), ('1f5f70', '1f5f70'), ink], '12293a', None, '8ff0ee')
    frame('key', 12, 1, [ink, ('ffffff', 'a9a3cf')], 'dcd8f2', 'a9a3cf')


# ---- The console at the bottom of a match, one look per faction ----

INK = rgb('150f2b')
LOOKS = {
    'advent': dict(light='b9a8f0', stone=('7468ac', '8d80c8', '5f5494'), joint='40376a', rim=('b9c4dc', '6a7290'), screen='100b20', glow='1b1434', edge='6d4bc0',
                   slot=('2a2250', '3a3070', '1b1538'), slot_edge=('7d6cd0', '43387c'), on=('4b3f96', 'd9b8ff', '9a6cf0')),
    'justice': dict(light='ffffff', stone=('efe6d8', 'fdf8ee', 'd8cbbd'), joint='bba99c', rim=('ffe28a', 'd8902f'), screen='1e0c14', glow='30141f', edge='c9444c',
                    slot=('56202e', '74303c', '34121c'), slot_edge=('f0b860', '93522f'), on=('8a2c3a', 'fff0b0', 'ffc24a')),
    'promise': dict(light='ffffff', stone=('4a9fae', '6cbcc4', '34808f'), joint='1f5a69', rim=('ffe28a', 'cf9434'), screen='081c28', glow='0d2c3a', edge='3fc0cc',
                    slot=('124453', '1c6070', '0a2a37'), slot_edge=('5fc0c8', '257082'), on=('1f7a8a', 'e0fffb', '6fe6ea')),
}


def block(name, look):
    """Border of a console block: 8 pixels of masonry, 14 on top with a crest. The middle 24x16 repeats."""
    w, h, top = 40, 38, 6
    px = picture(w, h)
    for y in range(top, h):
        for x in range(w):
            u, v = min(x, w - 1 - x), min(y - top, h - 1 - y)
            d = min(u, v)
            if u + v < 1: continue
            row = (y - top) // 4
            joint = (y - top) % 4 == 3 or (x + row % 2 * 4) % 8 == 7
            if d == 0: c = INK
            elif d == 1: c = rgb(look['rim'][0 if y - top < 3 or x < 3 else 1])
            elif d < 6: c = rgb(look['joint'] if joint else look['stone'][(x * 5 // 8 + row * 3) % 7 % 3])
            elif d == 6: c = rgb(look['rim'][1 if y - top < h // 2 and v == 6 or x < 8 else 0])
            else: c = rgb(look['screen'])
            px[y][x] = c
    # Crest, repeated every 8 pixels: iron spikes, gold beads on a red ledge, or crystals of hope on a gold one
    for x in range(w):
        k = x % 8
        if name == 'advent':
            tall = {3: 6, 4: 6, 2: 3, 5: 3, 1: 1, 6: 1}.get(k, 0)
            for i in range(tall): px[top - 1 - i][x] = INK if k in (1, 6) or i == tall - 1 else rgb(look['rim'][0 if k in (2, 3) else 1])
        elif name == 'promise':
            tall = {3: 6, 4: 6, 2: 5, 5: 5, 1: 3, 6: 3, 0: 2, 7: 2}[k]
            for i in range(tall):
                gem = {2: '3f9fe8', 3: '9fe0ff' if i < 3 else 'e8fbff', 4: 'ffffff' if i > 2 else 'ffc4e2', 5: 'f069b4'}.get(k)
                px[top - 1 - i][x] = INK if i == tall - 1 or k in (1, 6) and i > 0 else rgb('ffe28a' if k < 4 else 'cf9434') if i == 0 else rgb(gem or '1f5a69')
        else:
            for y, c in ((top - 1, rgb('a82a3c')), (top - 2, rgb('e5484d')), (top - 3, INK)): px[y][x] = c
            if k in (2, 3, 4, 5):
                px[top - 3][x] = rgb('ffd95e' if k < 4 else 'd8902f')
                if k in (3, 4): px[top - 4][x] = rgb('fff2b0' if k == 3 else 'f0b840'); px[top - 5][x] = INK
                else: px[top - 4][x] = INK
    save(f'{name}_block.png', px)


def console():
    for name, look in LOOKS.items():
        block(name, look)
        frame(f'{name}_screen', 16, 1, [(look['edge'], look['edge']), ('0a0614', '0a0614')], look['screen'])
        a, b, c = look['slot']
        frame(f'{name}_slot', 16, 1, [('0a0614', '0a0614'), look['slot_edge']], a, c)
        frame(f'{name}_slot_on', 16, 1, [('0a0614', '0a0614'), look['on'][1:]], look['on'][0], a)
        frame(f'{name}_slot_down', 16, 1, [('0a0614', '0a0614'), look['on'][1:]], c)
        frame(f'{name}_slot_empty', 16, 1, [('0a0614', '0a0614'), (c, c)], look['glow'])


# Little marks in the corner of an upgrade's picture. o = outline, 1 to 3 = colours
BADGES = {
    'attack': ('f4f8ff', 'b9c4dc', 'f6c651', """
........ooo
.......o11o
......o112o
.....o112o.
.oo.o112o..
o33o112o...
.o3312o....
..o33o.....
.o3oo3o....
o3o..oo....
oo........."""),
    'armor': ('8fd0ff', '4a9cf0', 'f6c651', """
ooooooooooo
o111131222o
o111131222o
o111131222o
o333333333o
o111131222o
.o1113122o.
.o1113122o.
..o11322o..
...o132o...
....ooo...."""),
    'speed': ('eaffd8', '7be36a', '3fae4a', """
...........
.oo...oo...
o11o.o11o..
o211oo211o.
.o211oo211o
..o211oo211
.o223oo223o
o223oo223o.
o33o.o33o..
.oo...oo...
..........."""),
    'range': ('ffffff', 'ff5a5a', 'b81a38', """
...ooooo...
..o22222o..
.o2111112o.
o211222112o
o212111212o
o212131212o
o212111212o
o211222112o
.o2111112o.
..o22222o..
...ooooo..."""),
    'energy': ('fff6a8', 'ffd23a', 'e08a1a', """
......ooo..
.....o11o..
....o12o...
...o12o....
..o1222ooo.
.o1112222o.
.ooo2223o..
...o23o....
..o23o.....
..o3o......
..oo......."""),
    'sight': ('ffffff', '4a9cf0', '1c2350', """
...........
...ooooo...
.oo11111oo.
o111222111o
o112333211o
o112313211o
o112333211o
o111222111o
.oo11111oo.
...ooooo...
..........."""),
    'cargo': ('d9a066', 'b0733f', '7a4b2c', """
....ooo....
..oo...oo..
.o.......o.
ooooooooooo
o111111111o
o212121212o
o121212121o
o212121212o
.o2323232o.
.o3333333o.
..ooooooo.."""),
}


def badges():
    for name, (a, b, c, art) in BADGES.items():
        colors = {'.': (0, 0, 0, 0), 'o': INK, '1': rgb(a), '2': rgb(b), '3': rgb(c)}
        rows = art.strip('\n').split('\n')
        assert len(rows) == 11 and all(len(r) == 11 for r in rows), name
        save(f'badge_{name}.png', [[colors[k] for k in r] for r in rows])


ALERT = """
......o......
.....o1o.....
.....o1o.....
....o111o....
....o1o1o....
...o11o11o...
...o11o11o...
..o111o111o..
..o1111111o..
.o1111o1111o.
.o111111111o.
ooooooooooooo"""


def alert():
    """Warning sign of the minimap pings. White, because the game tints it."""
    colors = {'.': (0, 0, 0, 0), 'o': INK, '1': rgb('ffffff')}
    save('alert.png', [[colors[k] for k in r] for r in ALERT.strip('\n').split('\n')])


os.makedirs(OUT, exist_ok=True)
font(); viet_font(); frames(); console(); badges(); alert()
