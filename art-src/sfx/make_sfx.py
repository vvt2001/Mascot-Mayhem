"""Makes every sound effect of the game out of plain maths (original, no samples). Run from the project root:
    python art-src/sfx/make_sfx.py            all sounds
    python art-src/sfx/make_sfx.py rifle boom only these
Writes godot/art/sfx/*.wav, 22050 Hz mono. Needs only the standard library.
Each sound is a function below: a few tones and hisses mixed together. Change the numbers and run it again."""
import math, random, struct, sys, wave
from array import array
from pathlib import Path

OUT = Path(__file__).resolve().parent.parent.parent / 'godot/art/sfx'
RATE = 22050
TAU = math.tau


class Mix:
    """A sound being built. Times in seconds."""
    def __init__(s, seed=1): s.d = []; s.r = random.Random(seed)

    def _add(s, at, samples):
        i = int(at * RATE)
        if len(s.d) < i + len(samples): s.d.extend([0.0] * (i + len(samples) - len(s.d)))
        for k, v in enumerate(samples): s.d[i + k] += v

    def tone(s, dur, f0, f1=None, shape='sine', vol=1.0, at=0.0, attack=0.004, fall=2.0, vibrato=0.0, rate=12.0, bend=1.0, duty=0.5, cut=None):
        """A note sliding from f0 to f1 Hz. fall: how fast it dies away. bend < 1 slides early, > 1 late."""
        f1 = f1 or f0; n = int(dur * RATE); out = []; phase = 0.0; low = 0.0
        for i in range(n):
            t = i / n
            f = f0 * (f1 / f0) ** (t ** bend) * (1 + vibrato * math.sin(TAU * rate * i / RATE))
            phase = (phase + f / RATE) % 1.0
            if shape == 'sine': v = math.sin(TAU * phase)
            elif shape == 'square': v = 0.6 if phase < duty else -0.6
            elif shape == 'saw': v = 1.2 * phase - 0.6
            else: v = 4 * abs(phase - 0.5) - 1
            if cut: low += (v - low) * min(1, TAU * cut / RATE); v = low
            out.append(v * vol * min(1, i / RATE / attack) * (1 - t) ** fall)
        s._add(at, out); return s

    def hiss(s, dur, c0, c1=None, q=0.8, vol=1.0, at=0.0, attack=0.002, fall=2.0, grain=1, band=False):
        """Noise through a filter that slides from c0 to c1 Hz. grain > 1 makes it coarser and more like an old console."""
        c1 = c1 or c0; n = int(dur * RATE); out = []; low = mid = held = 0.0
        top = 0.85 * (math.sqrt(4 + 1 / q ** 2) - 1 / q)  # above this the filter blows up
        for i in range(n):
            t = i / n
            if i % grain == 0: held = s.r.uniform(-1, 1)
            f = min(top, 2 * math.sin(math.pi * min(0.24, c0 * (c1 / c0) ** t / RATE)))
            low += f * mid; high = held - low - mid / q; mid += f * high
            out.append((mid if band else low) * vol * min(1, i / RATE / attack) * (1 - t) ** fall)
        s._add(at, out); return s

    def crush(s, step=1, bits=6):
        """Fewer samples and fewer levels: the sound of pixels."""
        k = 2 ** (bits - 1); held = 0.0; top = max(1e-6, max(abs(v) for v in s.d))
        for i, v in enumerate(s.d):
            if i % step == 0: held = round(v / top * k) / k * top
            s.d[i] = held
        return s

    def drive(s, amount=2.0): s.d = [math.tanh(v * amount) for v in s.d]; return s

    def echo(s, delay=0.09, back=0.3, times=3):
        dry = list(s.d)
        for k in range(1, times + 1): s._add(delay * k, [v * back ** k for v in dry])
        return s

    def save(s, name, loud):
        """loud: highest average level over 50 ms, so that sounds sit well next to each other."""
        mean = sum(s.d) / len(s.d); d = [v - mean for v in s.d]; w = RATE // 20
        level = max(math.sqrt(sum(v * v for v in d[i:i + w]) / w) for i in range(0, max(1, len(d) - w // 2), w // 2))
        gain = loud / level; peak = max(abs(v) for v in d) * gain
        if peak > 0.95: d = [math.tanh(v * gain * 1.1) * 0.93 for v in d]
        else: d = [v * gain for v in d]
        fade = min(len(d), 160)
        for k in range(fade): d[-1 - k] *= k / fade
        with wave.open(str(OUT / f'{name}.wav'), 'wb') as f:
            f.setnchannels(1); f.setsampwidth(2); f.setframerate(RATE)
            f.writeframes(array('h', [int(max(-1, min(1, v)) * 32767) for v in d]).tobytes())


# ---- Weapons ----
def bite(m): m.hiss(.05, 2600, 900, 2, 1, band=True).tone(.07, 420, 130, 'tri', .8).hiss(.03, 3800, 2500, 2, .7, .05, band=True)
def tool(m): m.tone(.10, 1750, 1500, 'tri', .6, fall=3).tone(.08, 2630, 2500, 'sine', .4, fall=3).hiss(.03, 4000, 2000, 1, .8)
def heavy(m): m.hiss(.10, 700, 2600, 1.5, .5, attack=.05, band=True).tone(.22, 190, 52, 'sine', 1.3, .07).hiss(.14, 1500, 250, 1, 1, .07).drive(1.6)
def rifle(m):
    for k in range(2): m.hiss(.07, 4200, 700, .9, 1, k * .055, grain=2).tone(.05, 520, 110, 'square', .5, k * .055, fall=3)
    m.crush(2, 6)
def ghost_rifle(m): m.tone(.16, 2900, 700, 'saw', .6, cut=5000, bend=.6).tone(.13, 1450, 340, 'sine', .7).hiss(.04, 5000, 3000, 1, .5)
def flame(m): m.hiss(.42, 500, 1900, 1.1, 1, attack=.05, fall=1.3, grain=2).hiss(.34, 2600, 900, 1.5, .4, .03, attack=.06, fall=1.4, band=True).tone(.3, 90, 60, 'tri', .3)
def grenade(m): m.tone(.10, 330, 120, 'square', .7, fall=2.5, cut=1800).hiss(.05, 2500, 800, 1, .7).hiss(.20, 1800, 220, .9, 1, .14, grain=2).tone(.18, 150, 50, 'sine', .9, .14)
def autogun(m):
    for k in range(3): m.hiss(.05, 3500, 900, .9, 1, k * .045, grain=2).tone(.045, 380, 120, 'square', .6, k * .045, fall=3)
    m.crush(2, 6)
def rocket(m): m.hiss(.26, 700, 3000, 1.4, .8, attack=.02, fall=1.2, band=True).tone(.24, 210, 480, 'saw', .25, fall=1.2, cut=1500).hiss(.22, 1700, 200, .9, 1.2, .24, grain=2).tone(.2, 140, 45, 'sine', 1, .24)
def laser(m):
    for k in range(2): m.tone(.13, 2300, 380, 'square', .5, k * .09, fall=1.6, bend=.7, duty=.3, cut=6000).tone(.12, 1150, 190, 'saw', .4, k * .09)
    m.crush(1, 6)
def big_laser(m): m.tone(.30, 1300, 160, 'saw', .8, fall=1.4, bend=.6, vibrato=.04, rate=45, cut=4000).tone(.30, 660, 80, 'square', .5, fall=1.4, bend=.6).hiss(.16, 2600, 400, 1, .6, .10).drive(1.4)
def gem(m): m.tone(.11, 3000, 1300, 'sine', .7, fall=1.6, bend=.6).tone(.11, 3015, 1320, 'tri', .3, fall=1.6, bend=.6).tone(.18, 3150, 3100, 'sine', .22, .05, fall=3)
def spikes(m):
    for k in range(4): m.hiss(.07, 900 + 420 * k, 500, 1.3, .9, k * .045, grain=2).tone(.09, 260 + 120 * k, 620 + 180 * k, 'tri', .5, k * .045)
def feather(m): m.hiss(.16, 1500, 4200, 3, .9, attack=.03, band=True).tone(.15, 900, 1900, 'sine', .35, vibrato=.10, rate=30)
def tentacle(m):
    m.hiss(.20, 1900, 260, .9, 1.1, grain=3).tone(.22, 190, 48, 'sine', 1.2).tone(.20, 240, 620, 'saw', .45, .02, attack=.02, cut=1500, vibrato=.08, rate=24)
    for k in range(4): m.hiss(.05, 1500, 600, 1.5, .4, .20 + k * .05, grain=3)
def dig(m): m.hiss(.22, 500, 1300, 1.2, .8, attack=.05, grain=4).tone(.2, 150, 85, 'tri', .7, attack=.03)
def fireball(m): m.hiss(.32, 600, 2400, 1.3, .9, attack=.04, fall=1, band=True).tone(.30, 380, 190, 'sine', .5, attack=.02, vibrato=.10, rate=26, fall=1).hiss(.30, 2600, 260, .9, 1.2, .29, grain=2).tone(.26, 190, 46, 'sine', 1.2, .29).tone(.2, 1500, 2300, 'sine', .12, .30)
def fireball_big(m): m.hiss(.48, 380, 2000, 1.2, 1, attack=.06, fall=.9, band=True).tone(.46, 300, 120, 'sine', .7, attack=.03, vibrato=.10, rate=20, fall=1).hiss(.62, 2100, 110, .8, 1.4, .44, grain=3).tone(.52, 120, 30, 'sine', 1.5, .44).tone(.35, 1300, 2100, 'sine', .12, .46).drive(1.6)
def spore(m): m.tone(.09, 700, 1500, 'sine', .8).tone(.12, 1500, 900, 'sine', .5, .05).hiss(.10, 3000, 1500, 3, .5, .03, band=True)
def firework(m):
    m.tone(.20, 900, 2400, 'sine', .5, vibrato=.05, rate=40, fall=.8).hiss(.16, 2600, 300, .9, 1.1, .22, grain=2).tone(.2, 170, 50, 'sine', 1, .22)
    for k in range(7): m.hiss(.02, 4500, 3000, 1, .5, .32 + k * .035 + m.r.random() * .02)
def seed(m): m.tone(.07, 700, 1500, 'sine', .8, bend=.6).hiss(.06, 2600, 1400, 2, .5, .03, band=True).tone(.06, 1100, 700, 'tri', .4, .06)
def sword(m):
    for k in range(2): m.hiss(.09, 900, 4200, 2, .9, k * .12, attack=.03, band=True).tone(.13, 2350 + 420 * k, 2200 + 420 * k, 'tri', .45, k * .12 + .05, fall=2.6).tone(.09, 3720 + 500 * k, 3600 + 500 * k, 'sine', .2, k * .12 + .05, fall=3).hiss(.04, 2200, 700, 1, .8, k * .12 + .06)
def orb(m): m.tone(.24, 210, 640, 'sine', .8, attack=.03, bend=1.4, fall=.8).tone(.24, 420, 1290, 'sine', .3, attack=.03, bend=1.4, fall=.8).hiss(.20, 1700, 260, 1, .8, .22, grain=2).tone(.22, 260, 60, 'sine', 1, .22).tone(.12, 2100, 2050, 'sine', .3, .22, fall=3)
def stab(m): m.hiss(.10, 1500, 5000, 2.5, .8, attack=.03, band=True).tone(.10, 3300, 2700, 'tri', .4, .06, fall=3).hiss(.05, 1400, 500, 1, .9, .09)
def sing(m):
    for f, v in ((659, .5), (988, .4), (1319, .3)): m.tone(.30, f, f * 1.03, 'saw', v, attack=.01, vibrato=.03, rate=22, fall=1.4, cut=4000)
    for k in range(4): m.hiss(.03, 5000, 2600, 1, .7, .02 + k * .05)
def cheese(m): m.hiss(.12, 1100, 2600, 2, .6, attack=.03, band=True).tone(.10, 520, 860, 'square', .35, cut=2200).tone(.13, 330, 90, 'sine', 1, .15).hiss(.10, 1300, 400, 1, .8, .15, grain=3)
def dice(m):
    for k in range(4): m.tone(.03, 1900 - 160 * k, 1500 - 120 * k, 'tri', .8, k * .045, fall=3).hiss(.02, 4200, 2500, 1, .5, k * .045)
def comet(m): m.tone(.10, 2600, 900, 'sine', .6, bend=.6).tone(.08, 3400, 2600, 'tri', .3, .02, fall=3)
def chime(m): m.tone(.26, 1568, 1560, 'sine', .7, fall=2.2).tone(.20, 3136, 3120, 'sine', .25, fall=3).tone(.16, 280, 720, 'sine', .6, attack=.02, bend=1.3)
def sunbeam(m): m.tone(.22, 520, 1560, 'saw', .4, attack=.01, bend=.5, cut=3800, fall=1.3).tone(.22, 780, 2340, 'sine', .4, attack=.01, bend=.5, fall=1.3).hiss(.16, 2600, 500, 1, .7, .12, grain=2)
def bun(m): m.hiss(.44, 2200, 140, .8, 1.2, grain=2).tone(.36, 170, 40, 'sine', 1.2).tone(.25, 900, 1500, 'sine', .25, .02).drive(1.5)
def oven(m): m.hiss(.20, 700, 2200, 1.5, .8, attack=.05, grain=2, band=True).tone(.08, 240, 480, 'square', .5, .04, cut=1600).tone(.12, 1319, 1319, 'sine', .35, .10)

# ---- Things that break ----
def shatter(m):
    m.hiss(.7, 1500, 120, .8, 1, grain=3).tone(.5, 120, 36, 'sine', 1.1)
    for k in range(9): m.tone(.22, 1500 + m.r.random() * 2200, 1200 + m.r.random() * 1500, 'sine', .32, .04 + k * .05 + m.r.random() * .03, fall=3)
def boom(m): m.hiss(.50, 2400, 130, .8, 1.2, grain=2).tone(.42, 150, 34, 'sine', 1.3).hiss(.3, 900, 300, 1, .3, .14).drive(1.6)
def boom_big(m): m.hiss(1.1, 2000, 70, .8, 1.3, grain=3).tone(.90, 110, 26, 'sine', 1.6).drive(1.8).hiss(.7, 700, 180, 1.2, .35, .25, grain=4)
def crumble(m):
    m.hiss(.9, 1300, 90, .8, 1.2, grain=3).tone(.7, 95, 30, 'sine', 1.3)
    for k in range(9): m.hiss(.09, 1100 + m.r.random() * 1600, 400, 1.5, .55 - k * .035, .12 + k * .085 + m.r.random() * .03, grain=3)
    m.drive(1.4)
def verdict(m): m.tone(.10, 900, 300, 'square', .3).hiss(3.0, 2600, 45, .8, 1.5, .02, grain=3, fall=1.5).tone(2.6, 85, 22, 'sine', 1.8, .02, fall=1.3).drive(2.0).hiss(2.0, 420, 90, 1, .5, .7, attack=.3, grain=5)
def poof(m): m.tone(.13, 900, 1500, 'sine', .6, bend=.6).tone(.14, 1400, 420, 'sine', .7, .10).hiss(.20, 1700, 500, 1, .6, .14, attack=.02)
def poof_big(m): m.tone(.20, 420, 640, 'tri', .7, bend=.6).tone(.28, 600, 130, 'tri', .9, .16).hiss(.34, 1100, 240, 1, .8, .26, attack=.02)

# ---- Abilities ----
def burrow(m): m.hiss(.34, 1400, 300, 1.2, 1, attack=.03, grain=4, fall=1.2).tone(.26, 160, 70, 'tri', .5)
def splat(m): m.tone(.16, 300, 900, 'sine', .5, attack=.03).hiss(.26, 700, 1700, 2, .9, .22, band=True).tone(.20, 420, 90, 'sine', 1, .22, vibrato=.2, rate=18).tone(.12, 200, 420, 'sine', .5, .34)
def curse(m): m.tone(.55, 330, 165, 'saw', .4, attack=.05, vibrato=.05, rate=9, cut=1500, fall=1.4).tone(.55, 349, 175, 'saw', .4, attack=.05, vibrato=.05, rate=7, cut=1500, fall=1.4).hiss(.5, 500, 1600, 3, .5, attack=.1, band=True)
def heal(m):
    # Winding up a clockwork mascot: a ratchet that gets tighter, and a small bell
    for k in range(6): m.tone(.035, 1250 + 110 * k, 1050 + 110 * k, 'square', .40, k * .045, attack=.001, fall=2.5, cut=4500).hiss(.016, 5000, 2600, 1, .6, k * .045)
    m.tone(.20, 1319, 1319, 'sine', .45, .27, attack=.005, fall=1.8).tone(.16, 1976, 1976, 'sine', .15, .27, attack=.005, fall=2)
def cleanse(m):
    for k, f in enumerate((784, 988, 1175, 1568, 1976)): m.tone(.30, f, f, 'sine', .45, k * .055, attack=.01).tone(.2, f * 2, f * 2, 'sine', .12, k * .055)
def shield(m): m.tone(.45, 280, 840, 'tri', .7, attack=.03, fall=1.2, bend=.6).tone(.45, 420, 1260, 'sine', .5, attack=.03, fall=1.2, bend=.6, vibrato=.03, rate=16).echo(.07, .35, 2)
def zap(m):
    m.tone(.35, 1600, 90, 'saw', .7, bend=.5, vibrato=.3, rate=60, cut=5000).tone(.5, 70, 40, 'sine', 1, .05)
    for k in range(6): m.hiss(.035, 5000, 2500, 1, .8, .04 + k * .05 + m.r.random() * .02)
def cloak(m): m.tone(.40, 500, 1900, 'sine', .5, attack=.06, fall=1, vibrato=.06, rate=14).tone(.40, 755, 2860, 'sine', .3, attack=.06, fall=1).hiss(.35, 1500, 5000, 3, .25, attack=.1, band=True)
def drink(m): m.tone(.05, 1900, 1400, 'square', .4, cut=5000).hiss(.12, 3500, 5000, 2, .5, .05, band=True).tone(.12, 480, 960, 'square', .45, .13, cut=3500).tone(.16, 720, 1440, 'square', .45, .22, cut=3500)
def impound(m):   # a chain is pulled round the machine, the padlock snaps shut
    for k in range(7): m.tone(.07, 1700 + 260 * (k * 3 % 5), 1500 + 260 * (k * 3 % 5), 'tri', .35, k * .045, fall=3).hiss(.03, 5200, 2800, 1, .5, k * .045)
    m.tone(.05, 900, 500, 'square', .4, .38, cut=3000).hiss(.03, 5000, 2000, 1, .8, .38).tone(.20, 190, 90, 'tri', 1, .43).tone(.18, 2300, 2200, 'tri', .4, .43, fall=3).hiss(.06, 2600, 700, 1, .9, .43)
def flash(m): m.hiss(.03, 5000, 3000, 1, 1).tone(.35, 3200, 5200, 'sine', .35, .03, attack=.01, fall=1.5).hiss(.16, 3500, 900, 1, .6, .03)
def lock_gears(m):
    for k in range(4): m.hiss(.05, 1800, 700, 2, .8, k * .10, grain=2).tone(.06, 210 + 25 * k, 150, 'square', .5, k * .10, cut=1500)
    m.tone(.24, 130, 70, 'tri', 1, .42).hiss(.12, 1500, 400, 1, .8, .42)
def toxic(m): m.tone(.50, 1100, 1250, 'square', .35, attack=.03, fall=1.2, vibrato=.12, rate=28, duty=.2, cut=4000).tone(.5, 220, 180, 'saw', .4, attack=.03, fall=1.2, cut=1200)
def giga(m): m.tone(.50, 120, 900, 'saw', .6, attack=.2, fall=.4, bend=1.8, cut=3000).tone(.55, 1000, 70, 'saw', 1.1, .50, bend=.5, cut=3500).hiss(.80, 2400, 100, .8, 1.3, .52, grain=3).tone(.7, 100, 28, 'sine', 1.5, .52).drive(1.7)
def light(m): m.tone(.30, 660, 1320, 'sine', .6, attack=.02, fall=1.5).tone(.30, 990, 1980, 'sine', .4, .06, attack=.02, fall=1.5).echo(.10, .4, 2)
def pages(m):
    for k in range(6): m.hiss(.06, 2600 + 250 * k, 1400, 2, .8, k * .05, attack=.01, band=True)
    m.tone(.25, 900, 1500, 'sine', .3, .1, vibrato=.08, rate=18)
def bug(m): m.tone(.10, 1500, 1900, 'square', .3, duty=.2, cut=4500).tone(.12, 1900, 1300, 'square', .3, .09, duty=.2, cut=4500)
def corrupt(m): m.tone(.9, 200, 70, 'saw', .7, attack=.05, vibrato=.08, rate=6, cut=1200, fall=1.2).tone(.9, 283, 99, 'saw', .5, attack=.05, vibrato=.08, rate=5, cut=1200, fall=1.2).hiss(.8, 400, 1500, 2, .6, attack=.2, band=True)
def storm(m):
    m.hiss(2.6, 500, 260, 1, .7, attack=.15, fall=.7, grain=3)
    for k in range(22): m.hiss(.06, 5000, 1800, 1, .9 - k * .02, k * .115 + m.r.random() * .05).tone(.09, 1500 + m.r.random() * 900, 120, 'saw', .4, k * .115 + m.r.random() * .05, bend=.5, cut=4500)
def mirror(m):
    for k, f in enumerate((1568, 1568, 1568)): m.tone(.30, f, f * 1.01, 'sine', .5 - k * .12, k * .10, attack=.006).tone(.30, f * 1.26, f * 1.27, 'sine', .35 - k * .09, k * .10 + .03, attack=.006)
    m.hiss(.4, 3000, 5200, 3, .3, attack=.05, band=True)
def merge(m):
    for f, v in ((262, .7), (392, .5), (523, .5), (784, .35)): m.tone(1.3, f * .5, f, 'tri', v, attack=.25, fall=.8, bend=.6, vibrato=.01, rate=7)
    m.hiss(1.2, 700, 4500, 2, .5, attack=.4, fall=.8, band=True)
def backfire(m): m.tone(.22, 300, 2600, 'saw', .6, attack=.02, bend=1.6, fall=.5, cut=5000).hiss(.35, 3000, 220, .9, 1.2, .20, grain=2).tone(.30, 260, 50, 'sine', 1.1, .20).tone(.2, 2400, 300, 'saw', .4, .20, cut=4500)
def stare(m): m.tone(1.1, 240, 360, 'sine', .8, attack=.1, vibrato=.10, rate=5, fall=.8).tone(1.1, 361, 541, 'sine', .5, attack=.1, vibrato=.10, rate=5.6, fall=.8).hiss(.9, 500, 1400, 3, .4, attack=.3, band=True)
def lullaby(m):
    for k, f in enumerate((784, 659, 587, 494)): m.tone(.42, f, f * .98, 'sine', .55, k * .14, attack=.01, fall=1.6).tone(.3, f * 2, f * 2, 'sine', .14, k * .14, attack=.01)
    m.tone(.8, 130, 98, 'tri', .5, .1, attack=.1, vibrato=.04, rate=4)
def roll(m):
    at = 0
    for k in range(8): m.tone(.035, 1500 + 500 * (k % 3), 1100, 'tri', .8, at, fall=3).hiss(.025, 3800, 2000, 1, .6, at); at += .035 + k * .014
    m.tone(.35, 300, 150, 'square', .4, at, cut=1200).tone(.35, 212, 106, 'square', .4, at, cut=1200)
def rewind(m):
    m.tone(.9, 300, 1500, 'saw', .4, attack=.3, fall=.25, bend=1.6, vibrato=.10, rate=22, cut=2600).hiss(.9, 600, 4000, 2, .6, attack=.5, fall=.25, band=True)
    for k in range(7): m.tone(.03, 2200, 1900, 'square', .35, k * .12, cut=4500)
def recalled(m): m.tone(.35, 1800, 500, 'sine', .6, attack=.01, bend=.5).hiss(.30, 4200, 900, 1.5, .7, attack=.01, band=True).tone(.3, 784, 784, 'sine', .3, .05)
def timestop(m):
    at = 0
    for k in range(5): m.tone(.04, 1900 if k % 2 == 0 else 1400, 1300, 'square', .6, at, cut=4000, fall=3).hiss(.02, 4500, 2500, 1, .5, at); at += .07 + k * .035
    m.tone(1.0, 1100, 70, 'sine', .8, at, bend=.4, fall=1).tone(1.0, 1650, 105, 'sine', .4, at, bend=.4, fall=1).hiss(.7, 3000, 150, 1, .5, at)
def refill(m):
    for k in range(5): m.tone(.10, 700 + 140 * k, 1100 + 160 * k, 'sine', .5, k * .05, bend=.6)
    m.hiss(.3, 1800, 3600, 3, .4, attack=.05, band=True)
def warp(m): m.tone(.55, 220, 880, 'sine', .7, attack=.08, bend=.7, fall=1).tone(.55, 331, 1318, 'sine', .4, attack=.08, bend=.7, fall=1, vibrato=.03, rate=13).hiss(.5, 1200, 5000, 3, .4, attack=.12, band=True)
def mine(m): m.hiss(.06, 1800, 600, 1, .8, grain=2).tone(.07, 950, 950, 'square', .4, .10, cut=4000, fall=1).tone(.07, 950, 950, 'square', .4, .20, cut=4000, fall=1)

# ---- Voices: little cries instead of words. "order" is what they say when told to do something. ----
def voice_shade(m): m.tone(.24, 380, 560, 'sine', .9, attack=.03, vibrato=.03, rate=9, fall=1.2).tone(.24, 760, 1120, 'sine', .2, attack=.03, fall=1.2)
def voice_shade_order(m): m.tone(.12, 480, 640, 'sine', .9, attack=.015).tone(.16, 640, 520, 'sine', .9, .11, attack=.015)
def voice_pup(m):
    for k in range(2): m.tone(.09, 620 + 90 * k, 980 + 90 * k, 'saw', .8, k * .12, bend=.5, cut=2600, fall=1.3).tone(.09, 1240, 1900, 'sine', .3, k * .12, bend=.5)
def voice_pup_order(m): m.tone(.12, 700, 1150, 'saw', .8, bend=.4, cut=2800, fall=1.4).hiss(.04, 2500, 1500, 2, .3, band=True)
def voice_stone(m): m.tone(.14, 260, 420, 'sine', 1, bend=.6).tone(.16, 420, 300, 'sine', .9, .13).tone(.10, 2400, 2350, 'sine', .15, .02, fall=3)
def voice_stone_order(m): m.tone(.13, 300, 520, 'sine', 1, bend=.5).tone(.08, 2700, 2650, 'sine', .15, .02, fall=3)
def voice_bird(m):
    for k in range(3): m.tone(.07, 1700 + 200 * (k % 2), 2500 + 150 * k, 'sine', .8, k * .085, bend=.7, fall=1.3)
def voice_bird_order(m): m.tone(.07, 1900, 2700, 'sine', .8, bend=.7, fall=1.3).tone(.09, 2600, 2000, 'sine', .8, .08, fall=1.3)
def voice_book(m): m.tone(.24, 300, 250, 'tri', .8, attack=.03, vibrato=.05, rate=11, fall=1.3).hiss(.10, 3000, 1800, 2, .35, .16, attack=.02, band=True)
def voice_book_order(m): m.tone(.16, 270, 350, 'tri', .8, attack=.02, fall=1.3).hiss(.07, 3000, 1800, 2, .35, .10, attack=.02, band=True)
def voice_knight(m): m.tone(.32, 130, 105, 'saw', .9, attack=.03, vibrato=.04, rate=8, cut=900, fall=1.1).tone(.32, 262, 210, 'tri', .4, attack=.03, fall=1.1)
def voice_knight_order(m): m.tone(.11, 150, 130, 'saw', .9, attack=.01, cut=1000).tone(.18, 180, 135, 'saw', .9, .12, attack=.01, cut=1000)
def voice_otomo(m): m.tone(.10, 520, 700, 'square', .6, attack=.01, bend=.5, duty=.35, cut=2200, fall=1.1).tone(.16, 760, 600, 'square', .6, .11, attack=.01, duty=.35, cut=2200, fall=1.2)
def voice_otomo_order(m): m.tone(.07, 640, 660, 'square', .6, attack=.008, duty=.35, cut=2300, fall=1).tone(.11, 860, 900, 'square', .6, .085, attack=.008, duty=.35, cut=2300, fall=1.2)
def voice_grem(m):
    for k in range(3): m.tone(.075, 430 - 40 * k, 320 - 30 * k, 'saw', .8, k * .09, attack=.006, vibrato=.10, rate=35, cut=2000, fall=1.1)
def voice_grem_order(m): m.tone(.09, 330, 470, 'saw', .8, attack=.006, vibrato=.10, rate=35, cut=2000).tone(.10, 490, 380, 'saw', .8, .09, attack=.006, vibrato=.1, rate=35, cut=2000)
def voice_rose(m): m.tone(.15, 392, 415, 'tri', .9, attack=.02, fall=1).tone(.24, 523, 494, 'tri', .9, .14, attack=.02, vibrato=.03, rate=8, fall=1.4).tone(.24, 1046, 988, 'sine', .2, .14, attack=.02, fall=1.4)
def voice_rose_order(m): m.tone(.10, 440, 523, 'tri', .9, attack=.012, fall=1).tone(.15, 587, 554, 'tri', .9, .10, attack=.012, fall=1.4)
def voice_chattini(m):
    for k in range(2): m.tone(.10, 1050, 780, 'square', .6, k * .13, attack=.006, vibrato=.06, rate=40, duty=.25, cut=2600, fall=1.1)
def voice_chattini_order(m): m.tone(.12, 860, 1180, 'square', .6, attack=.006, vibrato=.06, rate=40, duty=.25, cut=2600, fall=1.2)
def voice_leaf(m): m.tone(.16, 620, 820, 'sine', .9, attack=.02, bend=.6, fall=1.2).tone(.16, 820, 740, 'sine', .8, .14, attack=.02, fall=1.3).tone(.2, 1640, 1480, 'sine', .15, .14, attack=.02)
def voice_leaf_order(m): m.tone(.14, 700, 1050, 'sine', .9, attack=.012, bend=.5, fall=1.3).tone(.10, 1400, 2100, 'sine', .15, attack=.012)
def voice_rat(m):
    for k in range(3): m.tone(.06, 1300 + 260 * (k % 2), 1900 + 200 * k, 'saw', .7, k * .075, attack=.004, cut=4200, fall=1.2)
def voice_rat_order(m): m.tone(.05, 1500, 2100, 'saw', .7, attack=.004, cut=4200).tone(.08, 2100, 1500, 'saw', .7, .06, attack=.004, cut=4200)
def voice_clock(m):
    for k in range(2): m.tone(.04, 1700 - 500 * k, 1500 - 450 * k, 'square', .5, k * .11, cut=3500, fall=3).hiss(.015, 4500, 2500, 1, .5, k * .11)
    m.tone(.24, 294, 262, 'tri', .9, .20, attack=.02, vibrato=.02, rate=7, fall=1.3)
def voice_clock_order(m): m.tone(.04, 1700, 1500, 'square', .5, cut=3500, fall=3).tone(.10, 294, 330, 'tri', .9, .05, attack=.01, fall=1).tone(.13, 392, 370, 'tri', .9, .14, attack=.01, fall=1.3)
def voice_note(m): m.tone(.18, 784, 784, 'tri', .8, attack=.02, fall=.9, vibrato=.012, rate=8).tone(.34, 1175, 1175, 'tri', .8, .16, attack=.02, fall=1.3, vibrato=.018, rate=7).tone(.34, 2350, 2350, 'sine', .12, .16, attack=.02)
def voice_note_order(m): m.tone(.11, 988, 988, 'tri', .8, attack=.01, fall=1).tone(.18, 1319, 1319, 'tri', .8, .10, attack=.01, fall=1.4, vibrato=.015, rate=8)
def voice_owl(m):
    for k, d in enumerate((.12, .26)): m.tone(d, 430, 380, 'sine', 1, k * .17, attack=.03, fall=.9, vibrato=.03, rate=11).tone(d, 860, 760, 'sine', .15, k * .17, attack=.03)
def voice_owl_order(m): m.tone(.18, 400, 470, 'sine', 1, attack=.02, fall=1, vibrato=.03, rate=12).tone(.18, 800, 940, 'sine', .15, attack=.02)
def voice_dog(m):
    for k in range(2): m.tone(.11, 420 + 40 * k, 620 + 60 * k, 'saw', .8, k * .15, attack=.006, bend=.4, cut=1900, fall=1.3).tone(.11, 840, 1240, 'sine', .25, k * .15, bend=.4)
def voice_dog_order(m): m.tone(.14, 460, 760, 'saw', .8, attack=.006, bend=.35, cut=2000, fall=1.4).hiss(.03, 2200, 1200, 2, .3, band=True)
def select_promise(m): m.tone(.40, 880, 880, 'sine', .7, attack=.004, fall=2.4).tone(.40, 1320, 1320, 'sine', .35, .05, attack=.004, fall=2.6).tone(.30, 440, 440, 'tri', .4, fall=2)
def select_advent(m): m.tone(.30, 196, 185, 'tri', .9, attack=.01, fall=2).tone(.40, 587, 587, 'sine', .3, .02, fall=2.5).tone(.40, 698, 698, 'sine', .25, .05, fall=2.5)
def select_justice(m): m.tone(.10, 392, 392, 'tri', .9, fall=1.5).tone(.30, 587, 587, 'tri', .8, .07, fall=2.2).hiss(.03, 3000, 1500, 1, .3)

# ---- Interface and announcements ----
def click(m): m.tone(.045, 900, 640, 'square', .6, attack=.001, fall=2.5, cut=4000).hiss(.012, 5000, 3000, 1, .3)
def hover(m): m.tone(.03, 1250, 1350, 'tri', .6, attack=.002)
def error(m): m.tone(.09, 210, 200, 'square', .6, cut=1500, fall=1).tone(.14, 160, 150, 'square', .6, .10, cut=1500, fall=1.2)
def place(m): m.hiss(.12, 1300, 260, 1, 1, grain=3).tone(.14, 170, 75, 'sine', 1.1).tone(.07, 900, 850, 'tri', .3, .05)
def built(m):
    for k, f in enumerate((523, 659, 784)): m.tone(.26, f, f, 'tri', .6, k * .08, attack=.005).tone(.2, f * 2, f * 2, 'sine', .15, k * .08)
def learned(m):
    for k, f in enumerate((587, 740, 880, 1175)): m.tone(.34, f, f, 'sine', .55, k * .075, attack=.006).tone(.3, f * 1.5, f * 1.5, 'sine', .15, k * .075)
    m.echo(.12, .3, 2)
def alarm(m):
    for k in range(2): m.tone(.15, 880, 880, 'square', .5, k * .34, attack=.006, fall=.6, cut=3200).tone(.17, 660, 660, 'square', .5, .16 + k * .34, attack=.006, fall=.8, cut=3200)
def ping(m): m.tone(.40, 1568, 1568, 'sine', .7, attack=.004, fall=2.2).tone(.40, 2352, 2352, 'sine', .3, attack=.004, fall=2.6).tone(.12, 784, 1568, 'sine', .4, bend=.5)
def siren(m):
    for k in range(3): m.tone(.55, 420, 840, 'saw', .6, k * .55, attack=.05, fall=.3, bend=.8, cut=2200)
def victory(m):
    for k, (f, at, d) in enumerate(((523, 0, .16), (659, .14, .16), (784, .28, .16), (1047, .42, .7), (784, .42, .7), (659, .42, .7))): m.tone(d, f, f, 'square', .35, at, attack=.006, fall=1.2, duty=.4, cut=3500).tone(d, f / 2, f / 2, 'tri', .3, at, fall=1.2)
def defeat(m):
    for k, (f, d) in enumerate(((440, .24), (392, .24), (349, .24), (262, .9))): m.tone(d, f, f * .985, 'square', .4, k * .22, attack=.01, fall=1.1, duty=.4, cut=2200).tone(d, f / 2, f / 2, 'tri', .4, k * .22, fall=1.1)

# New ones go here, at the end: the noise of each depends on its place in the file.
def haul(m): m.hiss(1.6, 320, 1500, 1.1, 1, attack=.25, fall=.9, grain=2).tone(1.6, 68, 130, 'saw', .4, attack=.2, fall=.9, cut=700).tone(.16, 190, 250, 'saw', .35, .45, attack=.02, cut=1100, vibrato=.12, rate=38).tone(.2, 230, 180, 'saw', .3, .72, attack=.02, cut=1100, vibrato=.12, rate=34)
def set_down(m): m.hiss(.40, 900, 140, .9, 1.1, grain=3).tone(.34, 120, 36, 'sine', 1.4).tone(.09, 640, 600, 'tri', .25, .05).tone(.08, 480, 450, 'tri', .2, .11).drive(1.4)
def surf(m): m.hiss(.26, 420, 2100, 1.2, 1, attack=.07, fall=1.1, grain=2, band=True).tone(.24, 150, 330, "sine", .6, attack=.05, fall=1.2, vibrato=.06, rate=13).hiss(.42, 2900, 520, .9, .9, .20, attack=.02, fall=1.7, grain=3).tone(.22, 240, 62, "sine", .9, .20, fall=1.6)
# The skills of the giants
def omen(m):
    for k in range(3): m.tone(.10, 330 * 1.26 ** k, 340 * 1.26 ** k, 'square', .45, k * .09, attack=.006, fall=1, cut=2400).tone(.12, 165 * 1.26 ** k, 165 * 1.26 ** k, 'tri', .5, k * .09, attack=.006, fall=1.2)
    m.tone(.22, 660, 640, 'square', .4, .27, attack=.006, fall=1.6, cut=2600, vibrato=.03, rate=18)
def bark(m):
    for k in range(2): m.tone(.20, 190, 330, 'saw', 1, k * .24, attack=.008, bend=.35, cut=1500, fall=1.1, vibrato=.10, rate=42).tone(.20, 95, 120, 'sine', .8, k * .24, attack=.01).hiss(.12, 1300, 500, 1.4, .7, k * .24, grain=2)
    m.drive(1.5).echo(.13, .3, 2)
def bubble(m):
    for k in range(4): m.tone(.09, 260 + 90 * k, 900 + 160 * k, 'sine', .8, k * .06, attack=.008, bend=1.3, fall=.9)
def bubble_pop(m): m.tone(.05, 900, 2600, 'sine', .8, bend=.5, fall=1).hiss(.10, 4200, 1500, 1.4, .9, .04, band=True).tone(.09, 1500, 500, 'sine', .5, .05).tone(.08, 700, 1300, 'sine', .3, .12)
def whirl(m): m.hiss(1.1, 300, 1500, 1.6, 1, attack=.25, fall=.7, grain=2, band=True).tone(1.1, 110, 260, 'sine', .5, attack=.2, vibrato=.22, rate=7, fall=.8).tone(1.0, 330, 560, 'sine', .2, .08, attack=.2, vibrato=.25, rate=9, fall=.8)
def gust(m): m.hiss(.62, 420, 3200, 1.8, 1, attack=.12, fall=1.1, band=True).hiss(.5, 900, 300, 1, .5, .1, attack=.1, grain=2).tone(.4, 240, 620, 'sine', .25, attack=.1, vibrato=.08, rate=14)
def bell(m):
    for k in range(3): m.tone(.50, 1046, 1040, 'sine', .7, k * .20, attack=.002, fall=2.4).tone(.42, 2790, 2780, 'sine', .3, k * .20, attack=.002, fall=3).tone(.3, 4180, 4170, 'sine', .12, k * .20, attack=.002, fall=3.2)
def wail(m): m.tone(.80, 520, 330, 'sine', .7, attack=.12, fall=.9, vibrato=.05, rate=6).tone(.80, 660, 415, 'sine', .4, .06, attack=.15, fall=.9, vibrato=.06, rate=5).hiss(.7, 1400, 700, 3, .25, attack=.15, band=True)
def crack(m):
    for k in range(5): m.hiss(.03, 3600, 1500, 1.2, 1, k * .07 + m.r.random() * .03).tone(.04, 1900 + 200 * k, 900, 'tri', .5, k * .07, fall=3)

def charge(m): m.tone(2.9, 70, 620, 'saw', .55, attack=1.2, bend=1.7, fall=.12, vibrato=.03, rate=11, cut=2200).tone(2.9, 140, 1240, 'sine', .5, attack=1.6, bend=1.7, fall=.12, vibrato=.05, rate=17).hiss(2.9, 300, 3600, 2, .45, attack=2.0, fall=.1, band=True).drive(1.3)


# How loud each group is. Fights must not drown the interface.
LOUD = {0.30: 'boom_big verdict siren victory defeat alarm', 0.24: 'bark gust whirl fireball_big fireball giga crumble boom heavy error built learned corrupt shatter bun', 0.15: 'haul', 0.13: 'hover click bite tool heal dice comet refill seed',
        0.17: 'charge rifle autogun ghost_rifle feather spore gem voice_bird voice_bird_order sword stab chime voice_rat voice_rat_order voice_note storm'}
SOUNDS = {k: v for k, v in list(globals().items()) if callable(v) and getattr(v, '__code__', None) and v.__code__.co_varnames[:1] == ('m',)}


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    loud = {n: level for level, names in LOUD.items() for n in names.split()}
    assert not set(loud) - set(SOUNDS), set(loud) - set(SOUNDS)
    for i, (name, make) in enumerate(SOUNDS.items()):
        if len(sys.argv) > 1 and name not in sys.argv[1:]: continue
        m = Mix(i + 1); make(m); m.save(name, loud.get(name, 0.20))
    print(len(SOUNDS), 'sounds')


if __name__ == '__main__': main()
