"""Seamless ground layers from what Map/ground_scans.py saw: Map/photos/ground/layer_<name>.png (colour, and in alpha how high each grain lies) and layer_<name>_n.png (normals). StreetBaker.cs takes them into the game.
Run: blender -b --factory-startup -P Map/ground.py"""
import bpy, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); D = os.path.join(HERE, 'photos/ground'); N = 2048; R = np.random.default_rng(5)
st = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1)); lum = lambda a: a[..., 0] * .3 + a[..., 1] * .59 + a[..., 2] * .11
def load(f): im = bpy.data.images.load(os.path.join(D, f)); im.colorspace_settings.name = 'Non-Color'; w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(h, w, 4)[::-1].copy()
def save(name, a):
    h, w = a.shape[:2]; im = bpy.data.images.new('o', w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'; b = np.ones((h, w, 4), np.float32); b[..., :a.shape[2]] = np.clip(a, 0, 1)[::-1]; im.pixels.foreach_set(b.ravel()); im.filepath_raw = os.path.join(D, name + '.png'); im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)
def scaled(a, n):   # to n x n, evenly
    y = (np.arange(n) + .5) * a.shape[0] / n - .5; x = (np.arange(n) + .5) * a.shape[1] / n - .5; y0, x0 = np.clip(np.floor(y).astype(int), 0, a.shape[0] - 2), np.clip(np.floor(x).astype(int), 0, a.shape[1] - 2); fy, fx = np.clip(y - y0, 0, 1)[:, None, None], np.clip(x - x0, 0, 1)[None, :, None]; a = a if a.ndim == 3 else a[..., None]
    return ((a[y0][:, x0] * (1 - fx) + a[y0][:, x0 + 1] * fx) * (1 - fy) + (a[y0 + 1][:, x0] * (1 - fx) + a[y0 + 1][:, x0 + 1] * fx) * fy).astype(np.float32)
def noise(n, beta=1.6): f = np.hypot(np.fft.fftfreq(n)[:, None] * n, np.fft.fftfreq(n)[None] * n); f[0, 0] = 1; a = np.fft.ifft2(np.fft.fft2(R.standard_normal((n, n))) * f ** -beta).real; a -= a.min(); return a / a.max()
def low(a, r):   # soft, going round the edges
    f = np.fft.rfft2(a); y = np.fft.fftfreq(a.shape[0])[:, None]; x = np.fft.rfftfreq(a.shape[1])[None]; return np.fft.irfft2(f * np.exp(-2 * (np.pi * r) ** 2 * (x * x + y * y)), a.shape)
def close(a, w):   # last column rounds the overlap: one edge lies over the other along a ragged line
    for ax in (0, 1):
        a = np.swapaxes(a, 0, 1) if ax else a; n = a.shape[0]; m = n - w; k = np.linspace(0, 1, w)[:, None]; rag = noise(2048)[:w, :a.shape[1]] if a.shape[1] <= 2048 else np.tile(noise(2048), (1, 2))[:w, :a.shape[1]]; t = st(-.10, .10, k - .5 + (rag - .5) * .55 * np.sin(np.pi * k) + (a[:w, :, 3] - a[m:, :, 3]) * .35 * np.sin(np.pi * k))[..., None]; a = np.concatenate([a[m:] * (1 - t) + a[:w] * t, a[w:m]], 0); a = np.swapaxes(a, 0, 1) if ax else a
    return a
# part of the photo that is used, colour the light of the city was set up for, contrast, how much of the photo's own colour is taken out, how strong the relief is, size of one tile in metres
SET = dict(sand=((.03, .03, .94), (136, 118, 97), .74, .16, 1.0), grass=((.05, .03, .84), (96, 97, 60), .92, .26, .8), gravel=((.03, .05, .92), (122, 112, 98), .95, .15, 1.0), concrete=((.02, .02, .96), (112, 108, 101), .95, .1, 1.0), slabs=((.104, .10, .80), (152, 146, 136), .85, .2, 1.0))
for name, ((x0, y0, s), mean, con, grey, bump) in SET.items():
    c = load(name + '_colour.png'); h = np.load(os.path.join(D, name + '_height.npy')); hh = np.where(np.isnan(h), np.nanmedian(h), h); n = c.shape[0]; m = hh.shape[0]; per = name == 'slabs'; w = .09 if per else .2; full = s / (1 - w) if per else s; a0, b0 = (x0 - (full - s) / 2, y0 - (full - s) / 2) if per else (x0, y0)
    cut = lambda q, k: q[int(b0 * k):int((b0 + full) * k), int(a0 * k):int((a0 + full) * k)]; size = int(N / (1 - w)); C = scaled(cut(c, n)[..., :3], size); H = scaled(cut(hh, m), size)[..., 0]; H = H - H.mean(); a = close(np.concatenate([C, (H / (3 * H.std() + 1e-6))[..., None]], 2), size - N)[:N, :N]; C, H = a[..., :3], a[..., 3] * 3 * scaled(cut(hh, m), 512).std()
    if name == 'concrete':   # part of this photo is out of focus: the grain of the sharp part goes over it
        l = lum(C); hf = l - low(l, 5); e = np.sqrt(np.maximum(low(hf * hf, 45), 1e-9)); top = np.percentile(e, 80); y0_, x0_ = np.unravel_index(low(e, 120).argmax(), e.shape); g = np.roll(hf, (N // 2 - y0_, N // 2 - x0_), (0, 1))[N // 2 - 256:N // 2 + 256, N // 2 - 256:N // 2 + 256]; k = np.minimum(1, np.minimum(np.arange(512), 511 - np.arange(512)) / 90.)[:, None]; g = g * k * k.T; T_ = np.zeros((N, N)); W_ = np.zeros((N, N))
        for iy in range(-1, 10):
            for ix in range(-1, 10):
                p_ = np.rot90(g, int(R.integers(4))); w_ = np.minimum(k * k.T, 1); yy = (np.arange(512) + iy * 256 + int(R.integers(-30, 30))) % N; xx = (np.arange(512) + ix * 256 + int(R.integers(-30, 30))) % N; T_[np.ix_(yy, xx)] += p_; W_[np.ix_(yy, xx)] += w_ * w_
        T_ /= np.sqrt(np.maximum(W_, .2)); C = C * (1 + (T_ / l.mean() * 1.05 * np.clip(1.15 - e / top, 0, 1))[..., None]); H = H + low(T_, 1.5) * np.clip(1.15 - e / top, 0, 1) * .12
    # even out large light and dark parts, or the repeat shows
    l = lum(C); big = low(l, N * .16); C = C * (1 + (l.mean() / np.maximum(big, .02) - 1) * (.75 if not per else .5))[..., None]; l = lum(C)[..., None]; C = C * (1 - grey) + l * grey; mc = C.reshape(-1, 3).mean(0); C = np.clip(np.array(mean) / 255 * (1 + (C / mc - 1) * con), 0, 1); H = H - low(H, N * .12)
    l = lum(C); px = s * 15 / N if False else None; step = (dict(sand=9.4, grass=11.6, gravel=6.4, concrete=15.6, slabs=15.6)[name] * s) / N; f = H + (low(l, 1.2) - low(l, 9)) * step * (5 if name != 'gravel' else 2); gx = (np.roll(f, -1, 1) - np.roll(f, 1, 1)) / (2 * step) * bump; gy = (np.roll(f, -1, 0) - np.roll(f, 1, 0)) / (2 * step) * bump; q = np.sqrt(gx * gx + gy * gy + 1); nr = np.stack([.5 - .5 * gx / q, .5 + .5 * gy / q, .5 + .5 / q], 2)
    a, b = np.percentile(H, 2), np.percentile(H, 98); save('layer_' + name, np.concatenate([C, np.clip((H - a) / (b - a), 0, 1)[..., None]], 2)); save(f'layer_{name}_n', nr); print('LAYER', name, 'relief', round(float(b - a), 3), 'slope', round(float(np.degrees(np.arctan(np.hypot(gx, gy)).mean())), 1))
