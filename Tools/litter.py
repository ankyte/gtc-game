"""Prep for convert.py: takes a photographed heap of rubbish apart. Pieces are grown outwards from a point and stop at the creases between things, then each one is laid flat on the ground by itself, spread as litter lies in a street."""
import bpy, bmesh, math, heapq, numpy as np
from mathutils import Matrix, Vector
_o = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.polygons)); bpy.context.view_layer.update(); _me = _o.data; _me.transform(_o.matrix_world); _o.parent = None; _o.matrix_world = Matrix()
_bm = bmesh.new(); _bm.from_mesh(_me); _uv = _bm.loops.layers.uv.active; _bm.normal_update()
_h = max(v.co.z for v in _bm.verts); _low = min(v.co.z for v in _bm.verts); _K = 1.25 / (_h - _low); _seed = C('seed', 0); _r = np.random.default_rng(100 + _seed)
_img = next((n.image for m in _me.materials if m and m.node_tree for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED' and n.inputs['Base Color'].is_linked for n in [n.inputs['Base Color'].links[0].from_node] if n.type == 'TEX_IMAGE'), None) or max((i for i in bpy.data.images if i.size[0]), key=lambda i: i.size[0])
_W, _H = _img.size; _px = np.empty(_W * _H * _img.channels, np.float32); _img.pixels.foreach_get(_px); _px = _px.reshape(_H, _W, _img.channels)[:, :, :3]
def _col(f): u = f.loops[0][_uv].uv; return _px[int(u.y * _H) % _H, int(u.x * _W) % _W]
_f = [f for f in _bm.faces if f.normal.z > .25]; _f = [_f[i] for i in _r.permutation(len(_f))]; _seeds = []; _used = set(); _dark = 0
for f in _f:
    if len(_seeds) >= C('pieces', 26): break
    c = _col(f); lum = float(c @ np.array([.25, .6, .15])); p = f.calc_center_median()
    if lum < .16 and _dark > 2 or (c[2] > c[0] * 1.6 and p.z * _K > .75) or any((p - q).length * _K < .16 for _, q in _seeds): continue
    _dark += lum < .16; _seeds.append((f, p))
_out = []
for n, (f0, p0) in enumerate(_seeds):
    R = _r.uniform(.17, .34) / _K; best = {f0.index: 0.}; heap = [(0., f0.index, f0)]; got = []; n0 = f0.normal
    while heap:
        d, i, f = heapq.heappop(heap)
        if d > best[i]: continue
        got.append(f)
        for e in f.edges:
            for g in e.link_faces:
                if g is f or g.index in _used: continue
                step = (g.calc_center_median() - f.calc_center_median()).length; cv = 0 if len(e.link_faces) != 2 or e.is_convex else e.calc_face_angle(0); q = d + step * (1 + 3.5 * cv)
                if q < R and q < best.get(g.index, 9e9) and g.normal.dot(n0) > -.25: best[g.index] = q; heapq.heappush(heap, (q, g.index, g))
    if len(got) < 60: continue
    _used |= {f.index for f in got}; nn = sum((f.normal * f.calc_area() for f in got), Vector()); nn.normalize(); mid = sum((f.calc_center_median() for f in got), Vector()) / len(got); _out.append((got, nn, mid))
_b2 = bmesh.new(); _u2 = _b2.loops.layers.uv.new(); _X, _Y = C('spread', (1.5, 1.0)); _put = []
for k, (got, nn, mid) in enumerate(_out):
    for _ in range(60):   # thick in the middle, thin at the edge, seldom on top of each other
        a, q = _r.uniform(0, 2 * math.pi), min(1.15, abs(_r.normal(0, .5))); at = Vector((math.cos(a) * q * _X, math.sin(a) * q * _Y, 0))
        if all((at - w).length > .21 for w in _put): break
    _put.append(at); M = Matrix.Rotation(_r.uniform(0, 6.28), 4, 'Z') @ Matrix.Rotation(math.radians(_r.uniform(-7, 7)), 4, 'X') @ nn.rotation_difference(Vector((0, 0, 1))).to_matrix().to_4x4() @ Matrix.Scale(_K * _r.uniform(.85, 1.1), 4) @ Matrix.Translation(-mid)
    vs = {}; co = {v: M @ v.co for f in got for v in f.verts}; zs = sorted(p.z for p in co.values()); z0 = zs[int(len(zs) * .14)]; top = zs[int(len(zs) * .99)] - z0; sq = min(1, .13 / max(top, .001))
    for v, p in co.items(): z = max(0, (p.z - z0) * sq); vs[v] = _b2.verts.new((p.x + at.x, p.y + at.y, z + .006))
    for f in got:
        try: g = _b2.faces.new([vs[v] for v in f.verts])
        except ValueError: continue
        g.smooth = True
        for l, m in zip(g.loops, f.loops): l[_u2].uv = m[_uv].uv
_mats = list(_me.materials); _bm.free()
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
_n = bpy.data.meshes.new('litter'); _b2.to_mesh(_n); _b2.free(); [_n.materials.append(m) for m in _mats]; bpy.context.scene.collection.objects.link(bpy.data.objects.new('litter', _n)); print('  litter pieces', len(_out), 'faces', len(_n.polygons))
