"""Cuts the public-domain recordings in ../sounds/realism into the game's single effects: doors, crashes, falls, voices, animals, weather.
Run: Tools/foley.sh. Each take starts at the moment of the sound, has the same loudness as its neighbours, and fades out."""
import sys, os, glob, subprocess, numpy as np
SRC, OUT = sys.argv[1:3]; SR = 44100
def read(p): r = subprocess.run(['ffmpeg', '-v', 'error', '-i', p, '-ac', '1', '-ar', str(SR), '-f', 'f32le', '-'], check=True, capture_output=True); return np.frombuffer(r.stdout, np.float32).copy()
def write(x, name):
    p = subprocess.Popen(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ac', '1', '-ar', str(SR), '-i', '-', '-c:a', 'pcm_s16le', f'{OUT}/{name}.wav'], stdin=subprocess.PIPE); p.communicate(x.astype('<f4').tobytes()); assert p.returncode == 0
def env(x, ms=8): n = int(SR * ms / 1000); return np.sqrt(np.convolve(x ** 2, np.ones(n) / n, 'same') + 1e-12)
def high(x, hz): f = np.fft.rfft(x); q = np.fft.rfftfreq(len(x), 1 / SR); return np.fft.irfft(f * (q ** 4 / (q ** 4 + hz ** 4)), len(x))
def onset(x, share=.12, lead=.008): e = env(x); i = int(np.argmax(e > e.max() * share)); return max(0, i - int(lead * SR))
def shape(x, secs, out=.12):
    x = x[onset(x):]; x = x[:int(secs * SR)].copy(); e = env(x, 20); last = np.nonzero(e > e.max() * .012)[0][-1]; x = x[:min(len(x), last + int(.05 * SR))]; k = min(len(x), int(out * SR)); x[-k:] *= np.linspace(1, 0, k) ** 1.5; k = SR // 700; x[:k] *= np.linspace(0, 1, k); return x
def level(x, rms):   # loudness of the loudest fifth of a second, with soft peaks
    e = env(x, 200).max(); x = x * rms / max(e, 1e-6); return np.tanh(x / .97) * .97
def loop(x, fade=.5): n = int(fade * SR); t = np.linspace(0, np.pi / 2, n); y = x[n:].copy(); y[-n:] = y[-n:] * np.cos(t) + x[:n] * np.sin(t); return y
def flat(x, win=.4): e = env(x, win * 1000); return x * e.mean() / np.maximum(e, e.mean() * .2)
F = lambda n: sorted(glob.glob(f'{SRC}/{n}_*.mp3')); one = lambda n, i: read(glob.glob(f'{SRC}/{n}_{i}.mp3')[0])
def many(src, name, secs, rms, hz=40, only=None):
    k = 0
    for p in F(src):
        if only and not any(str(i) in p for i in only): continue
        write(level(shape(high(read(p), hz), secs), rms), f'{name}{k}'); k += 1
    print(f'{name}: {k}')
many('CarHandle', 'CarHandle', .5, .10, 80); many('CarDoorOpen', 'CarDoorOpen', 1.3, .13); many('CarDoorClose', 'CarDoorClose', 1.0, .24); many('TruckDoorClose', 'TruckDoorClose', 1.6, .24)
many('CrashBig', 'CrashBig', 3.4, .30); many('Crash', 'Crash', 1.4, .25, only=(332056, 332058, 321482, 340539, 385937, 726486)); many('Glass', 'Glass', 2.4, .16, 200); many('Scrape', 'Scrape', 1.8, .15, 120)
many('BodyFall', 'BodyFall', 1.1, .20); many('Punch', 'Punch', .7, .22); many('Whoosh', 'Whoosh', .45, .12, 90); many('Cloth', 'Cloth', .8, .09, 120); many('EngineStart', 'EngineStart', 2.4, .16)
many('DoorOpen', 'DoorOpen', 1.8, .13, 60); many('DoorClose', 'DoorClose', 1.2, .22); many('ScreamMan', 'ScreamMan', 1.8, .16, 90); many('ScreamWoman', 'ScreamWoman', 1.7, .15, 120); many('Grunt', 'Grunt', .6, .17, 80); many('ScreamCrowd', 'ScreamCrowd', 1.9, .15, 120)
many('Dog', 'Dog', 2.2, .18, 100); many('Cow', 'Cow', 3, .18, 60); many('Crow', 'Crow', 2.2, .15, 200); many('Cat', 'Cat', 1.5, .13, 200); many('Thunder', 'Thunder', 11, .24, 20); many('Ricochet', 'Ricochet', 1, .13, 200); many('Reload', 'Reload', 1.4, .15, 120); many('Cash', 'Cash', 1.2, .13, 200)
many('WoodBreak', 'WoodBreak', 1.3, .22); many('Debris', 'Debris', 2.6, .15, 60); many('BikeFall', 'BikeFall', 1.7, .22); many('Handbrake', 'Handbrake', .9, .13, 90); many('Hood', 'Hood', .9, .18)
# a person struck: the blow with the weight of a fall under it
for k, (a, b) in enumerate(zip(F('Punch'), F('BodyFall'))): x, y = shape(high(read(a), 40), .6), shape(high(read(b), 30), .9); n = max(len(x), len(y)); z = np.zeros(n); z[:len(x)] += level(x, .2); z[:len(y)] += level(y, .16); write(level(z, .24), f'BodyHit{k}')
# wheels dropping into a hole: the low end of a body landing on a bonnet
x = shape(one('Hood', 467230), .5); f = np.fft.rfft(x); q = np.fft.rfftfreq(len(x), 1 / SR); low = np.fft.irfft(f / (1 + (q / 240) ** 4), len(x)); write(level(low, .24), 'Thump0'); write(level(np.interp(np.arange(0, len(low) - 1, 1.18), np.arange(len(low)), low), .22), 'Thump1')
# tyres: the steadiest stretch of a real handbrake turn, made to repeat
def steadiest(x, secs, lo, hi):
    y = high(x, lo); e = env(y, 60)[::441]; n = int(secs * 100); best = max(range(0, len(e) - n, 5), key=lambda i: e[i:i + n].mean() - 1.6 * e[i:i + n].std()); return high(x, hi)[best * 441:(best + n) * 441]
for k, i in enumerate((71737, 76804)): x = steadiest(one('Skid', i), 2.6, 500, 160); write(level(loop(flat(x), .5), .16), f'Skid{k}')
for name, src, i, a, n, hz, rms in (('RainRoof', 'RainRoof', 535870, 1, 14, 60, .13), ('FireLoop', 'Fire', 249418, 1, 12, 50, .12)): x = one(src, i)[a * SR:(a + n) * SR]; write(level(loop(high(x, hz), 1), rms), name)
# engines of their own for two-wheelers and for buses and trucks: the steadiest stretch of a real one, pulling and ticking over
def even_part(x, secs, loud): e = env(x, 90)[::441]; n = int(secs * 100); m = np.median(e); w = [(e[i:i + n].std() / e[i:i + n].mean(), i) for i in range(0, len(e) - n, 6)]; c = [q for q in w for i in (q[1],) if (e[i:i + n].mean() > m * 1.05 if loud else m * .12 < e[i:i + n].mean() < m * .95)] or w; i = min(c)[1]; print(f'  from {i / 100:.1f} s, uneven {min(c)[0]:.2f}'); return x[i * 441:(i + n) * 441]
def rms(x, v): x = x * v / np.sqrt((x ** 2).mean()); return np.tanh(x / .95) * .95
for name, src, i, secs, loud in (('BikeRun', 'Vespa', 448130, 3.4, True), ('BikeIdle', 'Vespa', 448131, 2.6, False), ('TruckRun', 'Truck', 54909, 6, True), ('TruckIdle', 'Truck', 268526, 6, False)): write(rms(loop(flat(even_part(high(one(src, i), 45), secs, loud), .5), .45), .17), name)
# the city in layers, streamed: a market in Mumbai for the lanes, birds for the early hours
def ogg(x, name): p = subprocess.Popen(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ac', '1', '-ar', str(SR), '-i', '-', '-c:a', 'libvorbis', '-q:a', '4', f'{OUT}/{name}.ogg'], stdin=subprocess.PIPE); p.communicate(x.astype('<f4').tobytes()); assert p.returncode == 0
x = one('Market', 453005); ogg(rms(loop(high(x[SR:], 70), 2.5), .12), 'Market'); x = one('Birds', 181132); ogg(rms(loop(high(x[SR:], 250), 2.5), .08), 'Birds')
# water, wind and the wing
many('Splash', 'Splash', 3.2, .24, 40); many('Gasp', 'Gasp', .9, .15, 90); many('Bubbles', 'Bubbles', 3, .12, 60); many('Gull', 'Gull', 6, .10, 300); many('Flap', 'Flap', 2.2, .16, 60)
x = high(one('Swim', 438845), 90); e = env(x, 60)[::441]; hot = [i for i in range(20, len(e) - 90) if e[i] == e[i - 20:i + 20].max() and e[i] > np.percentile(e, 82)]
for k, i in enumerate(sorted(hot, key=lambda i: -e[i])[:5]): write(level(shape(x[max(0, i - 25) * 441:(i + 75) * 441], .95, .4), .13), f'Stroke{k}')
print('Stroke:', min(5, len(hot)))
for name, src, i, a_, n, hz, r in (('Under', 'Underwater', 482116, 1, 40, 30, .14), ('Waves', 'Waves', 260263, 1, 40, 50, .11), ('WindHigh', 'Wind', 403051, 4, 40, 60, .12), ('FlapLoop', 'Flap', 406380, 2, 14, 70, .10)): x = one(src, i)[a_ * SR:(a_ + n) * SR]; ogg(rms(loop(high(x, hz), 2), r), name)
print('done')
