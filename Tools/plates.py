"""Finds where the number plates sit on every vehicle, from the heights in plates.json, and writes ModelData/plates.json for the bake.

blender -b --factory-startup -P Tools/plates.py                      writes the places
blender -b --factory-startup -P Tools/plates.py -- look <folder>     draws every front and back with a line each 10 cm, to read the heights from

plates.json: "Alto": [[x, y, width], [x, y, width, "two"]]   middle of the front and of the back plate in metres, as the vehicle's own driver sees left and right; null for none; "two" is a plate with two short lines
"""
import sys, os, json, numpy as np, bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
HERE = os.path.dirname(os.path.abspath(__file__)); R = os.path.join(HERE, '..', 'ModelData'); args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []; SHAPE = 3.9

def load(id):
    j = json.load(open(f'{R}/{id}/model.json')); f = open(f'{R}/{id}/model.bin', 'rb'); out = {}
    for m in j['meshes']:
        n = m['verts']; P = np.frombuffer(f.read(n * 12), '<f4').reshape(n, 3); f.read(n * 12); U = np.frombuffer(f.read(n * 8), '<f4').reshape(n, 2); f.read(n * 32 if m['skinned'] else 0); T = [np.frombuffer(f.read(t * 12), '<i4').reshape(-1, 3) for t in m['tris']]
        if m['name'] in ('lod0', 'lod1'): F = np.concatenate(T); out[m['name']] = (P, U, F, np.repeat(np.arange(len(T)), [len(t) for t in T]), m['subs'], BVHTree.FromPolygons([Vector(p) for p in P.tolist()], F.tolist()))
    return out
def hit(M, x, y, front):
    """The outermost point of the body at this place, looking from the front or from the back."""
    d = Vector((0, 0, -1 if front else 1)); return M[5].ray_cast(Vector((x, y, 9 if front else -9)), d)

def look(id, folder):
    M = load(id)['lod0']; P, U, F, sub, subs, _ = M; tex = next((f'{R}/{id}/{n}' for n in ('colour.png', 'colour.jpg') if os.path.exists(f'{R}/{id}/{n}')), None); px = None
    if tex: im = bpy.data.images.load(os.path.abspath(tex)); w, h = im.size; px = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(px); px = px.reshape(h, w, 4)
    s = .006; top = min(1.7, float(P[:, 1].max())); H = int(top / s); W = int(1.9 / s); img = np.full((H, W * 2 + 8, 4), .3, np.float32); img[:, :, 3] = 1
    for side in (0, 1):
        for a in range(W):
            for b in range(H):
                x = (a + .5) * s - .95; y = (b + .5) * s; h_ = hit(M, -x if side == 0 else x, y, side == 0)   # from the front the driver's left is on the right
                if h_[2] is None: c = (.75, .8, .88)
                else:
                    t = F[h_[2]]; name = subs[sub[h_[2]]]; k = .55 + .45 * abs(h_[1].z)
                    if name == 'Paint' or px is None: c = (.35 * k, .7 * k, .4 * k)
                    elif name == 'Glass': c = (.1, .1, .12)
                    else:
                        A, B, C = (Vector(P[i].tolist()) for i in t); n = (B - A).cross(C - A); q = n.length_squared or 1; u = (C - B).cross(h_[0] - B).dot(n) / q; v = (A - C).cross(h_[0] - C).dot(n) / q; uv = U[t[0]] * u + U[t[1]] * v + U[t[2]] * (1 - u - v); g = px[int(np.clip(uv[1], 0, .9999) * px.shape[0]), int(np.clip(uv[0], 0, .9999) * px.shape[1])]; c = tuple(float(i) * k for i in g[:3])
                img[b, a + side * (W + 8), :3] = c
        for i in range(1, int(top * 10) + 1): r = int(i * .1 / s); img[min(r, H - 1), side * (W + 8):side * (W + 8) + W, :3] = (1, 0, 0) if i % 5 == 0 else (1, .6, 0)
        for i in range(-9, 10): img[:, side * (W + 8) + int((i * .1 + .95) / s), :3] = (1, 0, 0) if i % 5 == 0 else (0, .5, 1)
    o = bpy.data.images.new(id, img.shape[1], H); o.pixels.foreach_set(img.ravel()); o.filepath_raw = f'{folder}/{id}.png'; o.file_format = 'PNG'; o.save(); print('LOOK', id, f'{top:.2f}', tex)

def place(id, front, x, y, w, two=None):
    """A flat plate just proud of the body at this place, leaning with it."""
    h = w / (SHAPE / 2 if two else SHAPE); s = 1 if front else -1; rows = []
    M = load(id)
    for m in M.values():
        for b in np.linspace(-.5, .5, 9):
            z = [q[0].z * s for a in np.linspace(-.5, .5, 21) for q in [hit(m, x + a * w, y + b * h, front)] if q[2] is not None]
            if z: rows.append((b * h, max(z)))
    if not rows: raise SystemExit(f'{id}: nothing of the body at {x}, {y}')
    ys, zs = np.array(rows).T; lean = float(np.clip(np.polyfit(ys, zs, 1)[0], -.35, .35)); off = float(np.max(zs - lean * ys)) + .006
    return dict(id=id, front=front, x=x, y=y, z=off * s, lean=lean * s, w=w, h=h, two=bool(two))

if args[:1] == ['look']:
    ids = args[2:] or [i for i in sorted(os.listdir(R)) if os.path.exists(f'{R}/{i}/model.json') and json.load(open(f'{R}/{i}/model.json'))['kind'] == 'vehicle']; os.makedirs(args[1], exist_ok=True); [look(i, args[1]) for i in ids]
else:
    L = [place(id, k == 0, *p) for id, two in json.load(open(f'{HERE}/plates.json')).items() for k, p in enumerate(two) if p]; json.dump(dict(plates=L), open(f'{R}/plates.json', 'w'), indent=1); print('PLATES', len(L)); [print(' ', p['id'], 'front' if p['front'] else 'back', f"z {p['z']:.3f} lean {p['lean']:.2f}") for p in L]
