"""Ground, plaster and clouds from photo scans in photos/scans (run after textures.py: Tools/scans.sh). Writes over asphalt, lane, footpath, dirt, ballast, grain and clouds in textures/ and export/textures."""
import bpy, os, sys, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); P = os.path.join(HERE, 'photos/scans'); OUT = [os.path.join(HERE, d) for d in ('textures', 'export/textures')]; N = 2048; R = np.random.default_rng(11)
def load(n, w=N, h=N):
    im = bpy.data.images.load(os.path.join(P, n)); im.colorspace_settings.name = 'Non-Color'; im.scale(w, h) if tuple(im.size) != (w, h) else None; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(h, w, 4)[::-1, :, :3].copy()
def save(name, a, q=93):
    h, w = a.shape[:2]; im = bpy.data.images.new('o', w, h, alpha=False, float_buffer=False); im.colorspace_settings.name = 'Non-Color'; b = np.ones((h, w, 4), np.float32); b[..., :3] = np.clip(a, 0, 1)[::-1]; im.pixels.foreach_set(b.ravel()); s = bpy.context.scene; s.render.image_settings.file_format = 'JPEG'; s.render.image_settings.quality = q; s.view_settings.view_transform = 'Raw'
    for o in OUT: im.filepath_raw = f'{o}/{name}.jpg'; im.file_format = 'JPEG'; im.save(filepath=f'{o}/{name}.jpg', quality=q)
    bpy.data.images.remove(im)
lum = lambda a: a[..., 0] * .3 + a[..., 1] * .59 + a[..., 2] * .11
st = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
def noise(n, beta=1.7): f = np.hypot(np.fft.fftfreq(n)[:, None] * n, np.fft.fftfreq(n)[None] * n); f[0, 0] = 1; a = np.fft.ifft2(np.fft.fft2(R.standard_normal((n, n))) * f ** -beta).real; a -= a.min(); return a / a.max()
def toned(a, mean, contrast=1., grey=.0):
    """The photo with the average colour that the city's light was set up for."""
    l = lum(a)[..., None]; a = a * (1 - grey) + l * grey; m = a.reshape(-1, 3).mean(0); t = np.array(mean) / 255; return np.clip(t * (1 + (a / m - 1) * contrast), 0, 1)
def ground(name, scan, mean, contrast=1., grey=0., ao=.6, bump=1.):
    c = toned(load(scan + '_Diffuse.jpg'), mean, contrast, grey)
    if os.path.exists(f'{P}/{scan}_AO.jpg'): c *= 1 - ao * (1 - load(scan + '_AO.jpg')[..., :1])
    n = load(scan + '_nor_gl.jpg'); n[..., :2] = .5 + (n[..., :2] - .5) * bump; save(name, c); save(name + '_normal', n, 95); print('ground', name, scan)
ground('asphalt', 'asphalt_02', (99, 97, 94), .92, .5, .4, 1.15); ground('lane', 'concrete_floor_damaged_01', (131, 124, 113), .85, .35, .5, 1.2); ground('footpath', 'concrete_pavers', (143, 134, 121), .9, .25, .9, 1.25); ground('dirt', 'dirt', (127, 108, 86), .9, .1, .6, 1.2); ground('ballast', 'gravel_stones', (112, 100, 88), .9, .4, .8, 1.3)
# plaster (red), concrete (green) and leaks (blue): brightness round one half, laid over every wall by the game
def even(a, k): l = lum(a); f = np.fft.rfft2(l); y = np.fft.fftfreq(l.shape[0])[:, None] * l.shape[0]; x = np.fft.rfftfreq(l.shape[1])[None] * l.shape[1]; f *= 1 - .75 * np.exp(-(x * x + y * y) / 18.); f[0, 0] = 0; d = np.fft.irfft2(f, l.shape); return np.clip(.5 + d / l.mean() * k, 0, 1)
old = bpy.data.images.load(OUT[0] + '/grain.jpg'); old.scale(N, N); b = np.empty(N * N * 4, np.float32); old.pixels.foreach_get(b); leak = b.reshape(N, N, 4)[::-1, :, 2]
save('grain', np.stack([even(load('grey_plaster_02_Diffuse.jpg'), 1.0), even(load('concrete_wall_007_Diffuse.jpg'), 1.25), leak], -1)); save('grain_normal', load('grey_plaster_02_nor_gl.jpg'), 95)
# clouds: red how much cloud, green how bright, blue soft noise for the monsoon ceiling
f = open(P + '/sky_kloofendal.hdr', 'rb')
while f.readline().strip(): pass
h = f.readline().split(); H, W = int(h[1]), int(h[3]); half = H // 2; px = np.empty((half, W, 4), np.uint8); d = f.read(); i = 0
for y in range(half):
    i += 4
    for c in range(4):
        x = 0
        while x < W:
            n = d[i]; i += 1
            if n > 128: px[y, x:x + n - 128, c] = d[i]; i += 1; x += n - 128
            else: px[y, x:x + n, c] = np.frombuffer(d, np.uint8, n, i); i += n; x += n
s = px[..., :3] * np.ldexp(1., px[..., 3].astype(int) - 136)[..., None]; s = np.minimum(s, 6.); m = s.max(-1); sat = 1 - s.min(-1) / np.maximum(m, 1e-4)
# clear sky: as blue as it gets at each height, paler in a ring round the sun. What is much less blue than that is cloud
sy, sx = np.unravel_index(m[:, :].argmax(), m.shape); el = np.linspace(1, 0, half)[:, None]; e, z = el * np.pi / 2, np.linspace(0, 2 * np.pi, W, endpoint=False)[None]; es, zs = e[sy, 0], z[0, sx]; near = np.degrees(np.arccos(np.clip(np.sin(e) * np.sin(es) + np.cos(e) * np.cos(es) * np.cos(z - zs), -1, 1)))
row = np.quantile(sat, .80, axis=1); k = 61; row = np.convolve(np.pad(row, k // 2, mode='edge'), np.ones(k) / k, 'valid')[:, None]; base = row * (1 - .50 * np.exp(-(near / 24) ** 2) - .12 * np.exp(-(near / 55) ** 2)); cov = st(.24, .60, 1 - sat / np.maximum(base, .02)); cov *= st(0, .035, el); 
# the shaded middle of a cloud in front of the sun looks like sky: whatever cloud encloses is cloud
z4 = cov[::4, ::4] > .12; g4 = z4.copy()
for _ in range(9): g4 = g4 | np.roll(g4, 1, 0) | np.roll(g4, -1, 0) | np.roll(g4, 1, 1) | np.roll(g4, -1, 1)
sky = np.zeros_like(g4); sky[g4.shape[0] * 3 // 5] = ~g4[g4.shape[0] * 3 // 5]; sky[2] = ~g4[2]
while True:
    n = (sky | np.roll(sky, 1, 1) | np.roll(sky, -1, 1) | np.vstack([sky[1:], sky[-1:]]) | np.vstack([sky[:1], sky[:-1]])) & ~g4
    if (n == sky).all(): break
    sky = n
for _ in range(11): sky = (sky | np.roll(sky, 1, 1) | np.roll(sky, -1, 1) | np.vstack([sky[1:], sky[-1:]]) | np.vstack([sky[:1], sky[:-1]])) & ~z4   # back up to the edge of the cloud
def soft(a, r):
    for ax in (0, 1):
        for _ in range(2): k = np.concatenate([np.take(a, range(r), ax)[::-1] if ax == 0 else a[:, -r:], a, np.take(a, range(-r, 0), ax)[::-1] if ax == 0 else a[:, :r]], ax); c = np.cumsum(np.concatenate([np.zeros_like(np.take(k, [0], ax)), k], ax), ax); n = a.shape[ax]; a = (np.take(c, range(2 * r, 2 * r + n), ax) - np.take(c, range(0, n), ax)) / (2 * r)
    return a
inner = (~sky & ~z4) & (near[::4, ::4] < 27) & (el[::4] > .42)   # only the big one that hides the sun
for _ in range(3): inner = inner | np.roll(inner, 1, 0) | np.roll(inner, -1, 0) | np.roll(inner, 1, 1) | np.roll(inner, -1, 1)
hole = np.repeat(np.repeat(inner.astype(float), 4, 0), 4, 1)[:half, :W]; cov = np.maximum(cov, st(.35, .75, soft(hole, 7)) * (el > .12)); lu = lum(s); w = cov + 1e-3; mean = soft(lu * w, 90) / soft(w, 90); g = np.clip(.5 + (lu / np.maximum(mean, 1e-3) - 1) * .85, 0, 1); lo, hi = lu.min(), lu.max(); q = noise(4096)[:1024]
save('clouds', np.stack([cov, g, q[:half, :W]], -1), 95); print('clouds', cov.mean(), lo, hi)
