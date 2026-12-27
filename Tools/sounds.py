"""Cuts the recordings in ../sounds into game audio. Run through Tools/sounds.sh. Never changes the originals.
Drops the noisy first seconds of every file, evens out the volume and makes engine loops that repeat without a click."""
import sys, os, re, glob, subprocess, numpy as np
SRC, OUT = sys.argv[1:3]; HORNS = sys.argv[3:] == ['horns']; ONLY = HORNS or sys.argv[3:] == ['effects']; SONGS = sys.argv[3:] == ['songs']; SR = 44100; TRIM = 12; os.makedirs(OUT + '/Radio', exist_ok=True)
ff = lambda *a: subprocess.run(['ffmpeg', '-v', 'error', '-y', *a], check=True)
def find(p): return next(f for f in sorted(os.listdir(SRC)) if re.search(p, f, re.I))
def read(name, ch=1, start=TRIM, length=None):
    r = subprocess.run(['ffmpeg', '-v', 'error', '-ss', str(start), *(['-t', str(length)] if length else []), '-i', f'{SRC}/{name}', '-ac', str(ch), '-ar', str(SR), '-f', 'f32le', '-'], check=True, capture_output=True); return np.frombuffer(r.stdout, np.float32).reshape(-1, ch).copy()
def write(x, name, *enc):
    p = subprocess.Popen(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ac', str(x.shape[1]), '-ar', str(SR), '-i', '-', *enc, f'{OUT}/{name}'], stdin=subprocess.PIPE); p.communicate(x.astype('<f4').tobytes()); assert p.returncode == 0
def level(x, db, lim=.95): x = x * 10 ** (db / 20) / np.sqrt((x ** 2).mean()); return np.tanh(x / lim) * lim
def loop(x, fade):
    """The end fades into what comes just before the start, so the clip repeats seamlessly."""
    n = int(fade * SR); t = np.linspace(0, np.pi / 2, n)[:, None]; y = x[n:].copy(); y[-n:] = y[-n:] * np.cos(t) + x[:n] * np.sin(t); return y
def steady(x, f0, f1):
    """Straightens a slowly rising engine note: finds its pitch over time, then plays it back at one pitch."""
    n = 1 << 14; w = np.hanning(n); ts, fs = [], []; last = None
    for i in range(0, len(x) - n, n // 4):
        s = np.abs(np.fft.rfft(x[i:i + n, 0] * w, n * 4)); fr = np.fft.rfftfreq(n * 4, 1 / SR); a, b = (f0, f1) if last is None else (last * .96, last * 1.04); k = np.where((fr > a) & (fr < b))[0]; last = fr[k[s[k].argmax()]]; ts.append(i + n / 2); fs.append(last)
    f = np.polyval(np.polyfit(ts, fs, 2), np.arange(len(x))); ref = np.median(f); pos = np.cumsum(ref / f); g = np.arange(0, pos[-1]); print(f'  pitch {fs[0]:.0f} to {fs[-1]:.0f} Hz, now {ref:.0f}'); return np.interp(np.interp(g, pos, np.arange(len(x))), np.arange(len(x)), x[:, 0])[:, None]
def flat(x, win=.35):
    """Removes slow swells so a short loop does not pump."""
    n = int(win * SR) | 1; p = np.pad(x[:, 0] ** 2, n // 2, mode='reflect'); e = np.sqrt(np.convolve(p, np.ones(n) / n, 'valid') if n < 2000 else (lambda c: (c[n:] - c[:-n]) / n)(np.concatenate([[0], np.cumsum(p.astype(np.float64))]))); return x * (e.mean() / np.maximum(e, 1e-4))[:len(x), None]

# ---- single effects, from ../sounds/effects: trains, sirens, guns and footsteps
def fx(p): return 'effects/' + next(f for f in sorted(os.listdir(SRC + '/effects')) if p in f)
def peak(x, p=.92): return x * p / np.abs(x).max()
def tail(x, secs):
    k = min(int(secs * SR), len(x)); x = x.copy(); x[-k:] *= np.linspace(1, 0, k)[:, None] ** 2; k = SR // 400; x[:k] *= np.linspace(0, 1, k)[:, None]; return x
def env(x, ms=6): n = int(SR * ms / 1000); return np.sqrt(np.convolve(x[:, 0] ** 2, np.ones(n) / n, 'same'))
def pitch(x, k): return np.interp(np.arange(0, len(x) - 1, k), np.arange(len(x)), x[:, 0])[:, None]
def high(x, hz):   # takes the rumble of the room or the wind out
    f = np.fft.rfft(x[:, 0]); q = np.fft.rfftfreq(len(x), 1 / SR); return np.fft.irfft(f * (q ** 4 / (q ** 4 + hz ** 4)), len(x))[:, None]
def period(x, lo, hi):
    """The length at which a siren repeats itself, found by comparing its loudness per tone."""
    h = SR // 100; w = np.hanning(2048); S = np.array([np.abs(np.fft.rfft(x[i:i + 2048, 0] * w))[20:180] for i in range(0, len(x) - 2048, h)]); S /= S.sum(1, keepdims=True) + 1e-9; best = min(range(int(lo * 100), int(hi * 100)), key=lambda k: np.abs(S[k:] - S[:-k]).mean()); return best / 100
def steps(name, out, n, hz, longest=.42):
    """Cuts single footsteps out of a walk, the cleanest ones, all equally loud."""
    x = high(read(fx(name), 1, 0), hz); e = env(x, 12); g = int(.28 * SR); top = np.percentile(e, 99); on = []; i = 0
    while i < len(e) - g:
        if e[i] > top * .38: k = i + int(e[i:i + g // 2].argmax()); s = k
            # back to where this step begins
        else: i += 32; continue
        while s > 0 and k - s < SR * .07 and e[s] > e[k] * .16: s -= 16
        on.append((s, k)); i = k + g
    cut = []
    for j, (s, k) in enumerate(on):
        end = min(s + int(longest * SR), on[j + 1][0] - SR // 100 if j + 1 < len(on) else len(x)); y = x[max(0, s - SR // 250):end]
        if len(y) > .2 * SR: q = np.sqrt((y ** 2).mean()); floor = np.percentile(env(y), 10); cut.append((abs(np.log(e[k] / top)) + floor / q, y))
    cut.sort(key=lambda c: c[0]); print(f'  {out}: {len(on)} steps heard, {min(n, len(cut))} kept')
    for j, (_, y) in enumerate(cut[:n]): y = tail(y, .16); y = y * .11 / np.sqrt((y[:SR // 5] ** 2).mean()); write(np.tanh(y / .95) * .95, f'Step{out}{j}.wav')
def horns():
    """A car horn: toots of three kinds, and a note that holds as long as the key is down. A bhopu: one squeeze, and two."""
    x = level(high(read(fx('automobile-horn'), 1, 0), 90), -11); e = env(x, 5); on = np.nonzero(e > e.max() * .12)[0]; a = on[0]; b = np.nonzero(e > e.max() * .5)[0][-1]; print(f'  car horn from {a / SR:.2f} to {b / SR:.2f} s')
    k = int(.02 * SR); fade = np.linspace(0, 1, k)[:, None]
    def like(i, js):   # the place among js where the wave runs most like it does at i, so that one can go over into the other unheard
        u = x[i:i + k, 0]; return max(((float(u @ x[j:j + k, 0] / np.sqrt((u @ u) * (x[j:j + k, 0] @ x[j:j + k, 0]))), j) for j in js))
    def toot(secs): i = a + int(secs * SR); r, j = like(i, range(b - int(.06 * SR), b - k)); print(f'  toot, ends match {r:.2f}'); return tail(np.concatenate([x[a:i], x[i:i + k] * (1 - fade) + x[j:j + k] * fade, x[j + k:]]), .12)   # the note, then how it dies away
    quiet = np.zeros((int(.05 * SR), 1)); short = toot(.13)[:int(.2 * SR)]; short = tail(short, .05)
    write(toot(.2), 'HornCar0.wav'); write(toot((b - a) / SR - .12), 'HornCar1.wav'); write(np.concatenate([short, quiet, toot(.24)]), 'HornCar2.wav')
    # the held note: the two ends must be at the same point of the wave, or the seam would be heard
    r, i, j = max((r, i, j) for i in range(a + int(.07 * SR), a + int(.2 * SR), 101) for r, j in [like(i, range(i + int(.36 * SR), b - 2 * k, 2))])
    y = x[i + k:j + k].copy(); y[-k:] = x[j:j + k] * (1 - fade) + x[i:i + k] * fade; print(f'  held note repeats every {(j - i) / SR:.3f} s, the ends match {r:.2f}'); write(y, 'HornHold.wav')
    x = high(read(fx('digitalstore07-horn'), 1, 0), 90); x = x * .92 / np.abs(x).max(); e = env(x, 5); a = np.nonzero(e > e.max() * .03)[0][0]; h = SR // 200; q = e[::h][:int(1.4 * 200)]; k = max(range(int(.5 * 200), int(.9 * 200)), key=lambda k: np.corrcoef(q[:-k], q[k:])[0, 1]); n = int(k / 200 * SR); print(f'  bhopu from {a / SR:.2f} s, squeezed every {n / SR:.2f} s')
    write(tail(x[a:a + n], .03), 'Bhopu0.wav'); write(tail(x[a:a + 2 * n], .04), 'Bhopu1.wav')
def effects():
    horns()
    x = read(fx('railway-train'), 1, 3, 22); write(level(loop(flat(high(x, 60) + high(x, 420) * 2.2), 2), -15), 'TrainRun.wav'); x = read(fx('parodes-train'), 1, 1.12, 4.7); write(tail(peak(x), 1.2), 'TrainHorn.wav')
    x = high(read(fx('siren-sound-effect'), 1, 0), 250); w = x[int(.56 * SR):int(11 * SR)]; p = period(w, 4, 6.2); n = int(p * SR); f = int(.05 * SR); y = w[int(.2 * SR):int(.2 * SR) + n + f]; write(level(loop(flat(y), .05), -15), 'SirenWail.wav'); print('  wail', p, 's')
    w = x[int(11.2 * SR):int(18.2 * SR)]; p = period(w, .3, .7); print('  yelp', p, 's'); y = w[:int((p * 12 + .03) * SR)]; write(level(loop(flat(y), .03), -15), 'SirenYelp.wav')
    x = high(read(fx('dragon-studio'), 1, .62, 3.4), 250); p = period(x, .3, .5); print('  fast', p, 's'); y = x[:int((p * 8 + .03) * SR)]; write(level(loop(flat(y), .03), -15), 'SirenFast.wav')
    x = read(fx('gun-fire'), 1, 0); e = env(x, 4); top = e.max(); on = []; i = 0   # automatic fire: the last round of each burst rings out on its own
    while i < len(e) - SR // 20:
        if e[i] > top * .45: k = i + int(e[i:i + SR // 50].argmax()); on.append(k); i = k + int(.055 * SR)
        else: i += 16
    last = [k for k, q in zip(on, on[1:] + [10 ** 9]) if q - k > .3 * SR]; print('  rounds', len(on), 'bursts end at', [round(k / SR, 2) for k in last])
    for j, k in enumerate(last[:3]): y = x[k - int(.006 * SR):k + int(.75 * SR)]; write(tail(peak(np.tanh(y * 1.6)), .5), f'ShotRifle{j}.wav'); y = pitch(y, 1.22); write(tail(peak(np.tanh(y * 1.4)), .42), f'ShotSmg{j}.wav')
    x = read(fx('gun-shot'), 1, 0); e = env(x, 3); k = int(np.argmax(e > e.max() * .3)); x = x[max(0, k - SR // 200):]; write(tail(peak(np.tanh(pitch(x[:int(1.5 * SR)], 1.14) * 1.2)), .9), 'ShotPistol.wav'); write(tail(peak(np.tanh(pitch(x[:int(2.6 * SR)], .8) * 1.9)), 1.6), 'ShotShotgun.wav')
    write(tail(peak(level(read(fx('explosion'), 1, 0), -9), .95), .8), 'Explosion.wav')
    steps('community-walk-1-', 'Road', 8, 70); steps('leaving-walk', 'Floor', 6, 90); steps('sand-walk', 'Sand', 6, 110); steps('walk-wet', 'Wet', 6, 60)
if HORNS: horns()
elif not SONGS: effects()
if ONLY: sys.exit()

a, c, t = find('rickshaw'), find('^car'), find('^traffic')
if not SONGS:
    write(level(loop(flat(read(a, 1, 42, 14)), .8), -17), 'AutoRun.wav'); write(level(loop(flat(read(a, 1, 80.8, 5)), .6), -19), 'AutoIdle.wav')
    write(level(loop(flat(steady(read(c, 1, 26, 7), 320, 350)), .6), -17), 'CarRun.wav'); write(level(loop(flat(read(c, 1, 34.4, 2.1), .5), .35), -19), 'CarIdle.wav')
    x = read(t, 2); x = x[:len(x) - SR * 3]; print('street', len(x) / SR, 's'); write(level(loop(x, 4), -22, .7), 'Street.ogg', '-c:a', 'libvorbis', '-q:a', '4')
used = {a, c, t}; STARTS = {}   # optional per-song start offsets (seconds) keyed by 3-char prefix
NAMES = {}   # optional Latin display names keyed by 3-char prefix for non-Latin titles
for f in sorted(os.listdir(SRC)):   # everything else is a song for the radio, named "Title - Artist"
    if f in used or not re.search(r'\.(mp3|wav|ogg|m4a|flac)$', f, re.I): continue
    # The downloads end in 15 to 20 seconds of advertising. The cut goes to the quietest moment there, above all in the range of the voice, so that no word is cut in two.
    name = NAMES.get(f[:3], os.path.splitext(f)[0]); x = read(f, 2, STARTS.get(f[:3], TRIM)); T = len(x) / SR; h = SR // 20; z = x[int((T - 24) * SR):].mean(1); q = np.fft.rfft(z); fr = np.fft.rfftfreq(len(z), 1 / SR); v = np.fft.irfft(q * ((fr > 250) & (fr < 4000)), len(z)); loud = lambda y: np.convolve((y[:len(y) // h * h].reshape(-1, h) ** 2).mean(1), np.ones(7) / 7, 'same')
    e = loud(z) / (z ** 2).mean() + 2 * loud(v) / (v ** 2).mean(); i0, i1 = 3 * 20, 9 * 20; i = i0 + int(e[i0:i1].argmin()); end = T - 24 + (i + .5) / 20; print(f'song {name}: {T:.0f} s, the last {T - end:.1f} s cut off, loudness there {e[i]:.2f} of 3')
    x = x[:int(end * SR)]; k = SR // 2; x[:k] *= np.linspace(0, 1, k)[:, None]; k = int(SR * 1.5); x[-k:] *= np.linspace(1, 0, k)[:, None]; write(level(x, -17), f'Radio/{name}.ogg', '-c:a', 'libvorbis', '-q:a', '5')
