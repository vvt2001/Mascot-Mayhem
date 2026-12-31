"""Draws the environment pixel art (original, generated). Run from the project root:
    python art-src/make_environment_art.py
Writes godot/art/env/*.png and props.json. 16 pixels = one map cell. Needs only the standard library."""
import json, math, random, struct, zlib
from pathlib import Path

OUT = Path(__file__).resolve().parent.parent / 'godot/art/env'

def rgb(h): return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))
def ramp(s): return [rgb(c) for c in s.split()]

class Img:
    def __init__(s, w, h, fill=None): s.w, s.h = w, h; s.p = [fill] * (w * h)
    def set(s, x, y, c):
        if 0 <= x < s.w and 0 <= y < s.h: s.p[y * s.w + x] = c
    def wrap(s, x, y, c): s.p[y % s.h * s.w + x % s.w] = c
    def get(s, x, y): return s.p[y * s.w + x] if 0 <= x < s.w and 0 <= y < s.h else None
    def paste(s, o, x0, y0):
        for y in range(o.h):
            for x in range(o.w):
                if o.p[y * o.w + x]: s.set(x0 + x, y0 + y, o.p[y * o.w + x])
    def outline(s, c):
        edge = [(x, y) for y in range(s.h) for x in range(s.w) if s.get(x, y) is None
                and any(s.get(x + a, y + b) for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)))]
        for x, y in edge: s.set(x, y, c)
    def save(s, path):
        raw = b''.join(b'\0' + b''.join(bytes(p) + b'\xff' if p else b'\0\0\0\0' for p in s.p[y * s.w:(y + 1) * s.w]) for y in range(s.h))
        chunk = lambda t, d: struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d))
        path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', s.w, s.h, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))

# A leaf is a few pixels: light tip, body, dark base. '.' keeps what is below.
LEAVES = [[' 2 ', '221', ' 10'], ['22 ', '121', ' 0 '], [' 22', '121', '01 '], ['2 2', '121', ' 0 '], ['222', '110']]

def tree(seed, colors, w=80, h=100, crown=(40, 34, 32, 27), trunk=('4a2c22', '6e4430', '94643f', 'b98a5a')):
    r = random.Random(seed); im = Img(w, h); cx, cy, rx, ry = crown
    T = ramp(' '.join(trunk)); base = h - 5
    for y in range(cy + 4, base + 1):                       # trunk with flared roots
        t = (y - cy) / (base - cy); half = 4.2 + 1.2 * (1 - t) + 7 * max(0, t - .8) ** 1.3 * 5
        for x in range(int(cx - half), int(cx + half) + 1):
            u = (x - cx) / half
            v = 2.4 - 1.7 * (u + .25) ** 2 * (1 if u > -.25 else .7) - (1.3 if (x * 7 + y // 5 * 3) % 5 == 0 else 0) - max(0, 1.2 - (y - cy - 14) / 9)
            im.set(x, y, T[max(0, min(3, round(v)))])
    for k in (-1, 1):
        for i in range(7): im.set(int(cx + k * (8 + i)), base - 2 + i // 3, T[1]); im.set(int(cx + k * (8 + i)), base - 1 + i // 3, T[0])
    blobs = [(cx, cy, rx * .72, ry * .8)]
    for i in range(11):
        a = i / 11 * math.tau + r.uniform(-.2, .2)
        blobs.append((cx + math.cos(a) * rx * .62, cy + math.sin(a) * ry * .58, rx * r.uniform(.32, .42), ry * r.uniform(.36, .46)))
    def cover(x, y): return max((1 - ((x - bx) / bw) ** 2 - ((y - by) / bh) ** 2, i) for i, (bx, by, bw, bh) in enumerate(blobs))
    C = [rgb(c) for c in colors]                            # darkest to lightest, 6 tones
    for y in range(h):
        for x in range(w):
            if cover(x, y)[0] > .04: im.set(x, y, C[0])
    spots = [(x + r.randint(-1, 1), y + r.randint(-1, 1)) for y in range(0, h, 3) for x in range(y // 3 % 2 * 2, w, 4)]
    for x, y in sorted(spots, key=lambda p: -p[1] + r.random() * 4):
        c, i = cover(x, y)
        if c <= 0: continue
        bx, by, bw, bh = blobs[i]
        light = .9 * -((y - by) / bh) - .45 * ((x - bx) / bw) + 1.0 * -((y - cy) / ry) - .35 * ((x - cx) / rx) + r.uniform(-.35, .35)
        tone = max(0, min(3, int(1.55 + light * 1.15)))
        for j, row in enumerate(r.choice(LEAVES)):
            for k, ch in enumerate(row):
                if ch != ' ': im.set(x + k - 1, y + j - 1, C[min(5, tone + int(ch))])
    return im

def bush(seed, colors, berries=None, w=34, h=26):
    r = random.Random(seed); im = Img(w, h); C = [rgb(c) for c in colors]
    blobs = [(w * .5, h * .55, w * .34, h * .42), (w * .26, h * .68, w * .22, h * .28), (w * .75, h * .68, w * .22, h * .28)]
    def cover(x, y): return max(1 - ((x - a) / c) ** 2 - ((y - b) / d) ** 2 for a, b, c, d in blobs)
    for y in range(h):
        for x in range(w):
            if cover(x, y) > .02: im.set(x, y, C[0])
    for y in range(h, -1, -3):
        for x in range(0, w, 4):
            px, py = x + r.randint(-1, 1), y + r.randint(-1, 1)
            if cover(px, py) <= .02: continue
            tone = max(0, min(3, int(3.4 - py / h * 3.6 - px / w + r.uniform(-.4, .6))))
            for j, row in enumerate(r.choice(LEAVES)):
                for k, ch in enumerate(row):
                    if ch != ' ': im.set(px + k - 1, py + j - 1, C[min(5, tone + int(ch))])
    if berries:
        for _ in range(9):
            x, y = r.randint(5, w - 6), r.randint(5, h - 7)
            if im.get(x, y): im.set(x, y, rgb(berries[1])); im.set(x + 1, y, rgb(berries[0])); im.set(x, y + 1, rgb(berries[0])); im.set(x + 1, y + 1, rgb(berries[0]))
    return im

def tuft(seed, colors, w=13, h=11):
    r = random.Random(seed); im = Img(w, h); C = [rgb(c) for c in colors]
    for i in range(8):
        x = w / 2 + (i - 3.5) * .8; lean = (i - 3.5) * .22 + r.uniform(-.1, .1); tall = r.randint(5, h - 1) - abs(i - 3.5) * .6
        for k in range(int(tall)): im.set(round(x + lean * k * k / 5), h - 1 - k, C[min(len(C) - 1, 1 + int(k / tall * (len(C) - 1)))])
    return im

FLOWER = {'daisy': [' p ', 'pcp', ' p '], 'tulip': ['p p', 'ppp', ' d '], 'bell': ['pp ', 'ppd', ' d '], 'round': ['pp', 'pd']}
def flowers(seed, shape, petal, dark, core, n=4, w=17, h=19):
    r = random.Random(seed); im = Img(w, h); G = ramp('1f7a34 35a845 7bdc55')
    pal = {'p': rgb(petal), 'd': rgb(dark), 'c': rgb(core)}
    for i in range(n):
        x = 2 + int(i * (w - 5) / max(1, n - 1)) + r.randint(-1, 1); top = 1 + (i * 2 + seed) % n * (h - 9) // max(1, n - 1) + r.randint(0, 1)
        for y in range(top + 2, h): im.set(x + 1, y, G[0 if y > h - 3 else 1])
        im.set(x, h - 3, G[2]); im.set(x + 2, h - 4, G[1])
        for j, row in enumerate(FLOWER[shape]):
            for k, ch in enumerate(row):
                if ch != ' ': im.set(x + k, top + j - 1, pal[ch])
    return im

def rock(seed, w, h, moss=True):
    r = random.Random(seed); im = Img(w, h); C = ramp('4c4a5e 6e6c84 9896ab c3c3d1 e6e6ee'); G = ramp('2c8c3c 57bd4a')
    pts = [(math.cos(a) * r.uniform(.85, 1), math.sin(a) * r.uniform(.8, 1)) for a in [i / 9 * math.tau for i in range(9)]]
    def inside(x, y):
        u, v = (x - w / 2 + .5) / (w / 2 - 1), (y - h / 2 + .5) / (h / 2 - 1); a = (math.atan2(v, u) % math.tau) / math.tau * 9
        i = int(a) % 9; f = a - int(a); m = math.hypot(*pts[i]) * (1 - f) + math.hypot(*pts[(i + 1) % 9]) * f
        return math.hypot(u, v) <= m
    for y in range(h):
        for x in range(w):
            if not inside(x, y): continue
            v = 3.6 - 2.6 * y / h - 1.5 * x / w + (.9 if (x + y * 2) % 11 < 2 else 0)
            im.set(x, y, C[max(0, min(4, int(v)))])
            if moss and y > h * .72 and r.random() < .6: im.set(x, y, G[r.randint(0, 1)])
    im.outline(rgb('35334a'))
    return im

def lily(flower):
    im = Img(20, 11); G = ramp('1c7a4a 35ad5a 74dc72')
    for y in range(11):
        for x in range(20):
            u, v = (x - 9.5) / 9, (y - 5) / 5
            if u * u + v * v <= 1 and not (u > 0 and abs(v) < u * .35): im.set(x, y, G[2 if v < -.35 else 0 if v > .6 else 1])
    if flower:
        for x, y, c in ((8, 2, 'ffd0ea'), (9, 1, 'ffffff'), (10, 2, 'ffd0ea'), (7, 3, 'ff8cc8'), (9, 3, 'ffe36b'), (8, 3, 'ffd0ea'), (10, 3, 'ffd0ea'), (11, 3, 'ff8cc8'), (9, 4, 'ff8cc8')): im.set(x, y, rgb(c))
    return im

def stump():
    im = Img(26, 20); T = ramp('4a2c22 6e4430 94643f c79a62 e9c88c')
    for y in range(20):
        for x in range(26):
            u = (x - 12.5) / 10
            if (u * u + ((y - 6) / 4.5) ** 2) <= 1: im.set(x, y, T[3 if int(math.hypot(u, (y - 6) / 4.5) * 5) % 2 else 4])
            elif y > 6 and abs(u) < 1 + max(0, y - 14) * .06: im.set(x, y, T[max(0, 2 - (x % 5 == 0) - (u > .4))])
    im.outline(rgb('2e1a18')); return im

# ---- Tiling textures (128 x 128 = 8 cells) ----

def grass(seed, tones, blades):
    r = random.Random(seed); im = Img(128, 128, None); C = ramp(tones)
    wave = lambda x, y: math.sin(x / 128 * math.tau * 2 + 1) + math.sin(y / 128 * math.tau * 3) + math.sin((x + y) / 128 * math.tau * 2 + 2)
    for y in range(128):
        for x in range(128): im.wrap(x, y, C[1])
    for _ in range(blades):
        x, y = r.randrange(128), r.randrange(128); t = max(0, min(2, int(1.2 + wave(x, y) * .12 + r.uniform(-.7, .9)))); f = r.choice((-1, 1))
        # little curved leaf, like the reference
        im.wrap(x, y, C[t + 1]); im.wrap(x + f, y - 1, C[t + 2]); im.wrap(x + 2 * f, y - 1, C[t + 2]); im.wrap(x + f, y, C[t + 1]); im.wrap(x, y + 1, C[max(0, t - 1)]); im.wrap(x + f, y + 1, C[max(0, t - 1)])
    return im

def dirt(seed):
    r = random.Random(seed); im = Img(128, 128, rgb('ab8357')); C = ramp('80593c 977049 ab8357 bd976a cfae84')
    for _ in range(420):
        x, y, n = r.randrange(128), r.randrange(128), r.randint(2, 7); c = C[r.choice((1, 1, 3))]
        for k in range(n): im.wrap(x + k, y + (k > n // 2), c)
    for _ in range(90):
        x, y = r.randrange(128), r.randrange(128)
        for a, b, c in ((0, 0, 4), (1, 0, 4), (2, 0, 3), (0, 1, 3), (1, 1, 1), (2, 1, 0), (1, 2, 0)): im.wrap(x + a, y + b, C[c])
    return im

def gloom(seed):
    """Living velvet: dark folds that flow into each other, with veins between them and a few lights."""
    r = random.Random(seed); im = Img(128, 128, None); C = ramp('2a1a4a 3a2564 4e3484 64479f 7f5fbe a384dc')
    folds = [(r.uniform(0, 128), r.uniform(0, 128), r.uniform(5.5, 9.5), r.uniform(-.5, .5)) for _ in range(95)]
    def off(a, b): return (a - b + 64) % 128 - 64
    for y in range(128):
        for x in range(128):
            wx, wy = x + 2.5 * math.sin(y / 128 * math.tau * 4), y + 2.5 * math.sin(x / 128 * math.tau * 3)
            near = sorted((math.hypot(off(wx, fx), off(wy, fy) * 1.25) / size, k) for k, (fx, fy, size, _) in enumerate(folds))[:2]
            fx, fy, size, tone = folds[near[0][1]]; gap = near[1][0] - near[0][0]
            if gap < .09: v = 0
            else:
                v = 2.1 + tone - 1.0 * off(wy, fy) / size - .5 * off(wx, fx) / size + r.uniform(-.25, .25)
                if gap < .2: v -= .9
            im.set(x, y, C[max(0, min(4, int(v)))])
    for _ in range(70):                                      # soft highlights on the folds
        x, y = r.randrange(128), r.randrange(128)
        if im.get(x, y) in (C[3], C[4]): im.wrap(x, y, C[5]); im.wrap(x + 1, y, C[5])
    for k in range(26):                                      # small crystals: blue, violet and pink
        x, y = r.randrange(128), r.randrange(128); a, b = [('7fd9ff', '3f7fd0'), ('d79bff', '8a4fd6'), ('ff9ad8', 'c24f9c')][k % 3]
        im.wrap(x, y, rgb('ffffff') if k % 4 == 0 else rgb(a)); im.wrap(x, y + 1, rgb(b)); im.wrap(x + 1, y + 1, rgb(b)); im.wrap(x + 1, y, rgb(a)); im.wrap(x, y + 2, C[0]); im.wrap(x + 1, y + 2, C[0])
    return im

def cliff(seed):
    """Stacked boulders: each pixel belongs to its nearest stone, lit from the upper left."""
    r = random.Random(seed); im = Img(128, 128, None); C = ramp('3d2a35 5f4240 86604a a87f58 c9a272 e6c896')
    stones = []
    for gy in range(8):
        for gx in range(9):
            stones.append(((gx + .5 * (gy % 2)) * 128 / 9 + r.uniform(-3, 3), gy * 16 + r.uniform(-3, 3), r.uniform(-.55, .55)))
    def off(a, b): return (a - b + 64) % 128 - 64
    for y in range(128):
        for x in range(128):
            near = sorted((abs(off(x, sx)) ** 2.4 / 6.5 ** 2.4 + abs(off(y, sy)) ** 2.4 / 8.5 ** 2.4, k) for k, (sx, sy, _) in enumerate(stones))[:2]
            sx, sy, tone = stones[near[0][1]]; gap = near[1][0] - near[0][0]
            if gap < .16: v = 0
            else:
                v = 2.7 + tone - .16 * off(y, sy) - .11 * off(x, sx) + r.uniform(-.3, .3)
                if gap < .34: v -= .8
            im.set(x, y, C[max(0, min(5, int(v)))])
    return im

GREEN = '0f4a34 17683a 23893f 3fae45 74d14b b6ee62'.split()
LIME = '1d5a2c 2f7f33 4ba53a 7ecb44 b4e75a e6fb8a'.split()
TEAL = '0d4540 12624c 1a8456 2fa862 5fcb74 a0ea96'.split()
GOLD = '8a3410 b94e12 e0721a f79a2b ffc247 ffe67e'.split()
FIRE = '7c1f22 a92f22 d4481f f16b26 ff9438 ffc661'.split()
PINK = '8c2f66 b94786 de6aa5 f592c2 ffbcdb ffe3f1'.split()

def main():
    OUT.mkdir(parents=True, exist_ok=True)
    big, wide, slim = dict(), dict(w=92, h=96, crown=(46, 34, 38, 27)), dict(w=66, h=104, crown=(33, 38, 25, 32))
    props = {'tree': [tree(1, GREEN), tree(2, GREEN, **wide), tree(3, LIME), tree(4, LIME, **slim), tree(5, TEAL, **slim), tree(6, TEAL),
                      tree(7, GOLD), tree(8, FIRE, **wide), tree(9, PINK, **wide), tree(10, PINK)],
             'bush': [bush(1, GREEN), bush(2, LIME), bush(3, TEAL, ('d42f4c', 'ff9aa8')), bush(4, GREEN, ('ff8cc8', 'ffffff')), bush(5, LIME, ('ffb52e', 'fff2a0'))],
             'tuft': [tuft(i, c) for i, c in enumerate((GREEN[2:], LIME[1:5], LIME[2:], GREEN[1:5]))],
             'flower': [flowers(1, 'daisy', 'ffffff', 'cfd8f0', 'ffcf33'), flowers(2, 'tulip', 'ff4a5e', 'b81f45', 'ffd34d'), flowers(3, 'bell', '6f8dff', '3d4fd0', 'ffffff'),
                        flowers(4, 'daisy', 'ff8fd0', 'd8509c', 'fff2a0'), flowers(5, 'tulip', 'ffc52e', 'e58a12', 'ffffff'), flowers(6, 'round', 'c77dff', '8a3fd6', 'ffffff', 5)],
             'rock': [rock(1, 26, 19), rock(2, 18, 13), rock(3, 34, 26), rock(4, 11, 8, False)],
             'stump': [stump()], 'lily': [lily(False), lily(True)]}
    atlas = Img(512, 512); x = y = row = 0; info = {}
    for kind, items in props.items():
        info[kind] = []
        for im in items:
            if x + im.w + 2 > 512: x, y, row = 0, y + row + 2, 0
            atlas.paste(im, x + 1, y + 1); info[kind].append([x + 1, y + 1, im.w, im.h]); x += im.w + 2; row = max(row, im.h)
    assert y + row <= 512
    atlas.save(OUT / 'props.png'); (OUT / 'props.json').write_text(json.dumps(info) + '\n', encoding='utf-8')
    grass(1, '23893f 2f9b42 3fab46 58bf4b 7dd154', 2600).save(OUT / 'grass.png')
    grass(2, '3a9f40 4db044 63c04a 7fd052 a3e060', 2600).save(OUT / 'grass_high.png')
    dirt(3).save(OUT / 'dirt.png'); cliff(4).save(OUT / 'cliff.png'); gloom(5).save(OUT / 'gloom.png')

if __name__ == '__main__': main()
