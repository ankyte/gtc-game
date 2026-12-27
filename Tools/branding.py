"""Makes the in-game logo and the app icon from Branding/ghee-town-logo.png.

    /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P Tools/branding.py

The artwork is a black-edged logo on white. The white round it is taken away; the white letters stay,
because their black edge keeps them apart from the ground. BRAND_OUT=<folder> writes somewhere else.
"""
import os
from collections import deque

import bpy
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.environ.get("BRAND_OUT", os.path.join(ROOT, "Assets"))
WIDE = 1400   # pixels across the logo in the game


def load(path):
    img = bpy.data.images.load(path)
    w, h = img.size
    px = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    return px.reshape(h, w, 4)


def save(px, path):
    h, w = px.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    img.pixels.foreach_set(px.astype(np.float32).ravel())
    img.filepath_raw, img.file_format = path, "PNG"
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.save()


def resize(px, w, h):
    """Averages the pixels that fall together, so that edges stay clean when it gets smaller."""
    def across(a, n):
        m = a.shape[0]
        s = np.concatenate([np.zeros((1,) + a.shape[1:]), np.cumsum(a, axis=0, dtype=np.float64)])
        at = np.linspace(0, m, n + 1)
        i = np.minimum(at.astype(int), m - 1)
        v = s[i] + (at - i)[:, None, None] * a[i]
        return (v[1:] - v[:-1]) * n / m
    q = px.astype(np.float64).copy()
    q[:, :, :3] *= q[:, :, 3:]
    q = across(across(q, h).swapaxes(0, 1), w).swapaxes(0, 1)
    q[:, :, :3] /= np.maximum(q[:, :, 3:], 1e-6)
    return np.clip(q, 0, 1).astype(np.float32)


art = load(os.path.join(ROOT, "Branding", "ghee-town-logo.png"))
art[:, :, :3] = art[:, :, :3] * art[:, :, 3:] + 1 - art[:, :, 3:]   # on white, if the ground was already clear
h, w = art.shape[:2]
light = art[:, :, :3].min(axis=2)

# The ground: everything light that reaches the edge of the picture.
open_ = (light > .5).ravel().tolist()
seen = bytearray(w * h)
todo = deque(i for i in range(w * h) if (i < w or i >= w * (h - 1) or i % w in (0, w - 1)) and open_[i])
for i in todo:
    seen[i] = 1
while todo:
    i = todo.popleft()
    x = i % w
    for j in (i - w, i + w, i - 1 if x else -1, i + 1 if x < w - 1 else -1):
        if 0 <= j < w * h and open_[j] and not seen[j]:
            seen[j] = 1
            todo.append(j)
ground = np.frombuffer(bytes(seen), dtype=np.uint8).reshape(h, w).astype(bool)

# Along the ground the picture is a mix of white and the black edge: how dark it is says how solid it is.
near = ground.copy()
for _ in range(4):
    m = near.copy()
    m[1:] |= near[:-1]
    m[:-1] |= near[1:]
    m[:, 1:] |= near[:, :-1]
    m[:, :-1] |= near[:, 1:]
    near = m
edge = np.median(art[light < .12][:, :3], axis=0)
logo = art.copy()
logo[:, :, 3] = 1
solid = np.clip((.94 - light) / (.94 - float(edge.max())), 0, 1)
logo[:, :, 3][near] = solid[near]
logo[near, :3] = edge
ys, xs = np.where(logo[:, :, 3] > .5)
pad = 6
logo = logo[max(ys.min() - pad, 0):ys.max() + pad + 1, max(xs.min() - pad, 0):xs.max() + pad + 1]
print("cut out at %dx%d" % (logo.shape[1], logo.shape[0]))
game = resize(logo, WIDE, round(WIDE * logo.shape[0] / logo.shape[1])) if logo.shape[1] > WIDE else logo
save(game, os.path.join(OUT, "Resources", "Branding", "logo.png"))

# Icon: a white rounded tile with a margin, the way Mac icons are drawn.
size, margin, radius = 1024, 100, 185
y, x = np.mgrid[0:size, 0:size] + .5
half = size / 2 - margin
qx = np.maximum(np.abs(x - size / 2) - (half - radius), 0)
qy = np.maximum(np.abs(y - size / 2) - (half - radius), 0)
tile = np.ones((size, size, 4), dtype=np.float32)
tile[:, :, 3] = np.clip(radius + .5 - np.hypot(qx, qy), 0, 1)
lw = 700
lh = round(lw * logo.shape[0] / logo.shape[1])
small = resize(logo, lw, lh)
x0, y0 = (size - lw) // 2, (size - lh) // 2
a = small[:, :, 3:]
tile[y0:y0 + lh, x0:x0 + lw, :3] = small[:, :, :3] * a + tile[y0:y0 + lh, x0:x0 + lw, :3] * (1 - a)
save(tile, os.path.join(OUT, "Branding", "icon.png"))

print("BRANDING OK logo %dx%d, edge colour %s" % (game.shape[1], game.shape[0], [round(float(c) * 255) for c in edge]))
