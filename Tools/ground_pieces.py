"""Heaps, drifts and grass for the roadsides, shaped by the relief of the ground scans (Map/photos/ground, see Map/ground.py): GroundData/<name>.bin, in the format of Tools/hero_body.py. StreetBaker.cs puts them along the streets.
Run: blender -b --factory-startup -P Tools/ground_pieces.py"""
import bpy, os, math, json, struct, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); D = os.path.join(HERE, '../Map/photos/ground'); OUT = os.path.join(HERE, '../GroundData'); os.makedirs(OUT, exist_ok=True); R = np.random.default_rng(8)
TILE = dict(sand=2.3, grass=2.6, gravel=1.7)   # metres to one repeat, as in WorldPass.hlsl
RELIEF = dict(sand=.022, grass=.040, gravel=.065)   # height from the lowest to the highest grain at that size
H = {}
def height(n):
    if n not in H: im = bpy.data.images.load(os.path.join(D, f'layer_{n}.png')); im.colorspace_settings.name = 'Non-Color'; w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); H[n] = a.reshape(h, w, 4)[..., 3].copy()
    return H[n]
def at(n, x, z): h = height(n); s = h.shape[0]; return h[(np.round(z / TILE[n] * s).astype(int)) % s, (np.round(x / TILE[n] * s).astype(int)) % s]
def write(name, V, F): j = json.dumps(dict(verts=len(V), width=8, subs=['A'], counts=[len(F) * 3])).encode(); j += b' ' * (-len(j) % 4); open(os.path.join(OUT, name + '.bin'), 'wb').write(struct.pack('<i', len(j)) + j + np.asarray(V, '<f4').tobytes() + np.asarray(F, '<i4').tobytes()); print('PIECE', name, len(V), len(F))
def mound(name, n, rx, rz, top, tris, seed, flat=1.5, step=.022):
    """A pile with an uneven outline that goes under the ground at its rim. y is up, z along the street."""
    r = np.random.default_rng(seed); ox, oz = r.random(2) * 3; nx, nz = int(rx * 2.4 / step), int(rz * 2.4 / step); X, Z = np.meshgrid(np.linspace(-1.2 * rx, 1.2 * rx, nx), np.linspace(-1.2 * rz, 1.2 * rz, nz)); a = np.arctan2(Z / rz, X / rx); edge = 1 + sum(r.uniform(-.13, .13) * np.sin(k * a + r.uniform(0, 6.3)) for k in range(1, 6)); q = np.hypot(X / rx, Z / rz) / edge; lump = sum(r.uniform(.04, .12) * np.sin(X * r.uniform(2, 7) / rx * 1.5 + r.uniform(0, 6)) * np.sin(Z * r.uniform(2, 7) / rz * 1.5 + r.uniform(0, 6)) for _ in range(4)); Y = top * (np.clip(1 - q * q, 0, 1) ** flat) * (1 + lump) + (at(n, X + ox, Z + oz) - .45) * RELIEF[n] * np.clip((1.15 - q) * 4, 0, 1) - .05 * np.clip((q - .85) * 5, 0, 1); keep = q < 1.12
    me = bpy.data.meshes.new('m'); idx = np.arange(nx * nz).reshape(nz, nx); quads = np.stack([idx[:-1, :-1], idx[1:, :-1], idx[1:, 1:], idx[:-1, 1:]], -1).reshape(-1, 4); quads = quads[keep.ravel()[quads].all(1)]; me.from_pydata(np.stack([X.ravel(), Y.ravel(), Z.ravel()], 1).tolist(), [], quads.tolist()); o = bpy.data.objects.new('m', me); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active = o; o.select_set(True)
    for lod, want in ((0, tris), (1, max(60, tris // 9))):
        c = o.copy(); c.data = o.data.copy(); bpy.context.scene.collection.objects.link(c); bpy.context.view_layer.objects.active = c; m = c.modifiers.new('d', 'DECIMATE'); m.ratio = min(1, want / (len(quads) * 2)); bpy.ops.object.modifier_apply(modifier='d'); q_ = c.data; q_.calc_loop_triangles(); P = np.array([v.co for v in q_.vertices]); used = np.unique(np.array([t.vertices for t in q_.loop_triangles])); mp = -np.ones(len(P), int); mp[used] = range(len(used)); F = mp[np.array([t.vertices for t in q_.loop_triangles])]; P = P[used]; fn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); bad = fn[:, 1] < 0; F[bad] = F[bad][:, ::-1]; fn[bad] *= -1; N = np.zeros_like(P); [np.add.at(N, F[:, k], fn) for k in range(3)]; N /= np.linalg.norm(N, axis=1)[:, None] + 1e-9
        write(f'{name}_{lod}', np.concatenate([P, N, (P[:, [0]] + ox) / TILE[n], (P[:, [2]] + oz) / TILE[n]], 1), F); bpy.data.objects.remove(c)
    bpy.data.objects.remove(o)
def tuft(name, blades, tall, wide, seed, weed=False):
    """Blades of grass, bent by their own weight. u picks a shade, v runs from the root to the tip."""
    r = np.random.default_rng(seed)
    for lod, n in ((0, blades), (1, max(7, blades // 4))):
        V, F = [], []
        for b in range(n):
            a = r.uniform(0, 6.283); d = np.array((math.cos(a), 0, math.sin(a))); s = np.array((-d[2], 0, d[0])); root = d * wide * r.random() ** .7 * .55 + np.array((0, -.015, 0)); L = tall * r.uniform(.45, 1.1); w = (.011 if weed else .0055) * r.uniform(.8, 1.4) * (1 if lod == 0 else 2.4); lean = r.uniform(.15, .95); u = r.random() * .9 + .05; k = len(V); segs = 3 if lod == 0 else 2; n_ = np.array((d[0] * .4, .9, d[2] * .4)); n_ /= np.linalg.norm(n_)
            for i in range(segs + 1):
                t = i / segs; p = root + d * (lean * L * t * t) + np.array((0, L * (t - .38 * lean * t * t), 0)); ww = w * (1 - t) * (1.6 if weed and .2 < t < .8 else 1) if i < segs else 0
                for sg in ((-1, 1) if i < segs else (0,)): V.append([*(p + s * ww * sg), *n_, u, t])
            for i in range(segs):
                q = k + i * 2
                if i < segs - 1: F += [(q, q + 1, q + 2), (q + 2, q + 1, q + 3)]
                else: F.append((q, q + 1, q + 2))
        write(f'{name}_{lod}', V, F)
bpy.ops.wm.read_factory_settings(use_empty=True)
mound('SandHeapA', 'sand', 1.15, 1.35, .62, 1500, 1, 1.25); mound('SandHeapB', 'sand', .8, 1.0, .40, 1000, 2, 1.3); mound('GravelHeapA', 'gravel', .95, 1.2, .52, 3200, 3, 1.2, .014); mound('GravelHeapB', 'gravel', .65, .85, .30, 2000, 4, 1.2, .012)
for i in range(3): mound(f'SandDrift{"ABC"[i]}', 'sand', (.32, .42, .5)[i], (1.1, 1.6, .9)[i], (.055, .07, .09)[i], 560, 10 + i, 1.0, .03)
mound('GravelSpillA', 'gravel', .38, .8, .055, 1300, 20, .9, .013); mound('GravelSpillB', 'gravel', .55, .5, .06, 1300, 21, .9, .013); mound('TurfA', 'grass', .34, .9, .07, 700, 30, .9, .028); mound('TurfB', 'grass', .5, .6, .09, 700, 31, .9, .028)
tuft('TuftA', 34, .20, .16, 40); tuft('TuftB', 26, .30, .13, 41); tuft('TuftC', 44, .13, .26, 42); tuft('WeedA', 22, .36, .16, 43, True)
