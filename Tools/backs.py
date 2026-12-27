"""How much of each converted vehicle shows its back to someone outside, where the game draws nothing: backs.py -- [id ...]
blender -b --factory-startup -P Tools/backs.py -- Thar Alto"""
import sys, os, json, math, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'ModelData'); ids = sys.argv[sys.argv.index('--') + 1:] or sorted(i for i in os.listdir(R) if os.path.exists(f'{R}/{i}/model.json') and json.load(open(f'{R}/{i}/model.json'))['kind'] == 'vehicle')
for id in ids:
    j = json.load(open(f'{R}/{id}/model.json')); f = open(f'{R}/{id}/model.bin', 'rb')
    for m in j['meshes']:
        n = m['verts']; P = np.frombuffer(f.read(n * 12), '<f4').reshape(n, 3); f.read(n * 20); f.read(n * 32 if m['skinned'] else 0); T = [np.frombuffer(f.read(t * 12), '<i4').reshape(-1, 3) for t in m['tris']]
        if m['name'] not in ('lod0', 'lod1'): continue
        sub = np.repeat(np.arange(len(T)), [len(t) for t in T]); F = np.concatenate(T); t = BVHTree.FromPolygons([Vector(p) for p in P.tolist()], F.tolist()); lo, hi = P.min(0), P.max(0); c = Vector((lo + hi) / 2); r = float(np.linalg.norm(hi - lo)) / 2; hit = np.zeros((len(T), 2), int); G = 90
        for i in range(14):
            z = .95 - i / 13 * 1.05; a = i * 2.399963; q = math.sqrt(1 - z * z); d = Vector((q * math.cos(a), z, q * math.sin(a))); u = d.orthogonal().normalized(); v = d.cross(u)
            for x in range(G):
                for y in range(G):
                    h = t.ray_cast(c + d * r * 1.5 + u * ((x + .5) / G * 2 - 1) * r + v * ((y + .5) / G * 2 - 1) * r, -d)
                    if h[2] is not None: hit[sub[h[2]], int(h[1].dot(d) > 0)] += 1   # the game's triangles run clockwise, so their maths is mirrored
        print('BACKS', id, m['name'], *(f'{s} {100 * a / max(a + b, 1):.1f}%' for s, (a, b) in zip(m['subs'], hit)))
