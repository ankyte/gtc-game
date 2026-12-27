"""Readers for two formats Blender no longer opens itself: Collada (.dae) and 3D Studio (.3ds)."""
import bpy, math, struct, os
import xml.etree.ElementTree as ET
from mathutils import Matrix, Vector
def _mat(name, col, img=None, alpha=1.):
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; b = t.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (*[max(0, c) ** 2.2 for c in col[:3]], 1); b.inputs['Alpha'].default_value = alpha; b.inputs['Roughness'].default_value = .6
    if img: n = t.nodes.new('ShaderNodeTexImage'); n.image = img; t.links.new(n.outputs[0], b.inputs['Base Color'])
    return m
def _image(path, root):
    b = os.path.basename(path.replace('\\', '/').replace('%20', ' ')).lower()
    for r, _, fs in os.walk(root):
        for f in fs:
            if f.lower() == b or f.lower().rsplit('.', 1)[0] == b.rsplit('.', 1)[0]: return bpy.data.images.load(os.path.join(r, f), check_existing=True)
    print('MISSING', b)
def _mesh(name, V, F, U, MI, mats, M):
    me = bpy.data.meshes.new(name); me.from_pydata(V, [], F)
    if U: u = me.uv_layers.new(name='UVMap'); u.uv.foreach_set('vector', [c for f in U for p in f for c in p])
    for m in mats: me.materials.append(m)
    if MI and len(me.polygons) == len(MI): me.polygons.foreach_set('material_index', MI)
    me.validate(); me.update(); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); o.matrix_world = M; return o
def dae(path, root):
    X = ET.parse(path).getroot(); ns = X.tag[:X.tag.index('}') + 1]; q = lambda e, p: e.findall('/'.join(ns + k for k in p.split('/'))); ids = {e.get('id'): e for e in X.iter() if e.get('id')}; ref = lambda s: ids.get((s or '').lstrip('#'))
    unit = X.find(f'{ns}asset/{ns}unit'); up = X.find(f'{ns}asset/{ns}up_axis'); R = Matrix.Scale(float(unit.get('meter', 1)) if unit is not None else 1, 4)
    if up is None or up.text.strip() == 'Y_UP': R = Matrix.Rotation(math.pi / 2, 4, 'X') @ R
    mats = {}
    def material(mid):
        if mid in mats: return mats[mid]
        e = ref(mid); fx = ref(e.find(f'{ns}instance_effect').get('url')) if e is not None else None; col, img, al = (.6, .6, .6), None, 1.
        if fx is not None:
            d = next(iter(fx.iter(ns + 'diffuse')), None)
            if d is not None:
                c = d.find(ns + 'color'); t = d.find(ns + 'texture')
                if c is not None: col = [float(v) for v in c.text.split()]
                if t is not None:
                    s = t.get('texture'); P = {p.get('sid'): p for p in fx.iter(ns + 'newparam')}; im = None
                    if s in P: src = next(iter(P[s].iter(ns + 'source')), None); s2 = src.text.strip() if src is not None else s; ini = next(iter(P[s2].iter(ns + 'init_from')), None) if s2 in P else None; im = ref(ini.text.strip()) if ini is not None else None
                    else: im = ref(s)
                    if im is not None: f = next(iter(im.iter(ns + 'init_from')), None); img = _image((f.text or '').strip() or ''.join(f.itertext()).strip(), root)
            tr = next(iter(fx.iter(ns + 'transparency')), None); fl = tr.find(ns + 'float') if tr is not None else None
            if fl is not None and next(iter(fx.iter(ns + 'transparent')), None) is not None: al = float(fl.text); al = 1. if al <= .001 else al
        mats[mid] = _mat(e.get('name') or mid if e is not None else mid, col, img, al); return mats[mid]
    def src(sid):
        s = ref(sid); a = s.find(ns + 'float_array'); st = int(s.find(f'{ns}technique_common/{ns}accessor').get('stride', 1)); f = [float(v) for v in (a.text or '').split()]; return [tuple(f[i:i + st]) for i in range(0, len(f), st)]
    geo = {}
    def geometry(gid):
        if gid in geo: return geo[gid]
        g = ref(gid); V, F, U, MI, syms = [], [], [], [], []
        for me in q(g, 'mesh'):
            base = len(V); vt = me.find(ns + 'vertices'); pos = next(i.get('source') for i in vt if i.get('semantic') == 'POSITION'); V += [p[:3] for p in src(pos)]
            for k in ('triangles', 'polylist', 'polygons', 'trifans', 'tristrips'):
                for p in q(me, k):
                    inp = q(p, 'input'); n = max(int(i.get('offset')) for i in inp) + 1; vo = next(int(i.get('offset')) for i in inp if i.get('semantic') == 'VERTEX'); ti = next((i for i in inp if i.get('semantic') == 'TEXCOORD'), None); T = src(ti.get('source')) if ti is not None else None; to = int(ti.get('offset')) if ti is not None else 0
                    s = p.get('material') or 'none'
                    if s not in syms: syms.append(s)
                    for pe in q(p, 'p'):
                        ix = [int(v) for v in (pe.text or '').split()]; c = [int(v) for v in p.find(ns + 'vcount').text.split()] if k == 'polylist' else [3] * (len(ix) // n // 3) if k == 'triangles' else [len(ix) // n]; at = 0
                        for m in c:
                            r = range(at, at + m); at += m; f = [base + ix[i * n + vo] for i in r]
                            if len(set(f)) < 3: continue
                            F.append(f); MI.append(syms.index(s)); U.append([T[ix[i * n + to]][:2] if T else (0, 0) for i in r])
        geo[gid] = (V, F, U, MI, syms); return geo[gid]
    def local(e):
        M = Matrix()
        for c in e:
            t = c.tag[len(ns):]
            if t not in ('matrix', 'translate', 'rotate', 'scale'): continue
            v = [float(x) for x in c.text.split()]; M = M @ (Matrix([v[0:4], v[4:8], v[8:12], v[12:16]]) if t == 'matrix' else Matrix.Translation(v) if t == 'translate' else Matrix.Rotation(math.radians(v[3]), 4, Vector(v[:3])) if t == 'rotate' else Matrix.Diagonal((*v, 1)))
        return M
    def walk(e, M, depth=0):
        M = M @ local(e); name = e.get('name') or e.get('id') or 'node'
        for c in e:
            t = c.tag[len(ns):]
            if t == 'node': walk(c, M, depth + 1)
            elif t == 'instance_node' and depth < 40 and ref(c.get('url')) is not None: walk(ref(c.get('url')), M, depth + 1)
            elif t == 'instance_geometry':
                V, F, U, MI, syms = geometry(c.get('url')); b = {i.get('symbol'): i.get('target') for i in c.iter(ns + 'instance_material')}
                if F: _mesh(name, V, F, U, MI, [material(b[s].lstrip('#')) if s in b else material(s) for s in syms], M)
    vs = ref(X.find(f'{ns}scene/{ns}instance_visual_scene').get('url'))
    for e in q(vs, 'node'): walk(e, R)
def tds(path, root):
    B = open(path, 'rb').read(); mats = {}; obs = []; nodes = {}
    def text(a): e = B.index(b'\0', a); return B[a:e].decode('latin1'), e + 1
    def chunks(a, z):
        while a + 6 <= z:
            i, n = struct.unpack_from('<HI', B, a)
            if n < 6: return
            yield i, a + 6, min(a + n, z); a += n
    def colour(a, z):
        for i, p, e in chunks(a, z):
            if i in (0x10, 0x13): return struct.unpack_from('<3f', B, p)
            if i in (0x11, 0x12): return tuple(v / 255 for v in B[p:p + 3])
        return (.6, .6, .6)
    def percent(a, z):
        for i, p, e in chunks(a, z):
            if i == 0x30: return struct.unpack_from('<H', B, p)[0] / 100
            if i == 0x31: return struct.unpack_from('<f', B, p)[0]
        return 0
    def go(a, z):
        for i, p, e in chunks(a, z):
            if i in (0x4D4D, 0x3D3D): go(p, e)
            elif i == 0xAFFF:
                m = dict(name='m', col=(.6, .6, .6), img=None, al=1.)
                for j, r, f in chunks(p, e):
                    if j == 0xA000: m['name'] = text(r)[0]
                    elif j == 0xA020: m['col'] = colour(r, f)
                    elif j == 0xA050: m['al'] = 1 - percent(r, f)
                    elif j == 0xA200:
                        for k, s, t in chunks(r, f):
                            if k == 0xA300: m['img'] = text(s)[0]
                mats[m['name']] = m
            elif i == 0x4000:
                n, s = text(p)
                for j, r, f in chunks(s, e):
                    if j != 0x4100: continue
                    o = dict(name=n, V=[], F=[], T=None, fm={}, M=None)
                    for k, u, w in chunks(r, f):
                        if k == 0x4110: c = struct.unpack_from('<H', B, u)[0]; o['V'] = [struct.unpack_from('<3f', B, u + 2 + 12 * q) for q in range(c)]
                        elif k == 0x4140: c = struct.unpack_from('<H', B, u)[0]; o['T'] = [struct.unpack_from('<2f', B, u + 2 + 8 * q) for q in range(c)]
                        elif k == 0x4160: c = struct.unpack_from('<12f', B, u); o['M'] = Matrix([[c[0], c[3], c[6], c[9]], [c[1], c[4], c[7], c[10]], [c[2], c[5], c[8], c[11]], [0, 0, 0, 1]])
                        elif k == 0x4120:
                            c = struct.unpack_from('<H', B, u)[0]; o['F'] = [struct.unpack_from('<3H', B, u + 2 + 8 * q) for q in range(c)]
                            for l, x, y in chunks(u + 2 + 8 * c, w):
                                if l == 0x4130: nm, x = text(x); d = struct.unpack_from('<H', B, x)[0]; o['fm'].update({g: nm for g in struct.unpack_from(f'<{d}H', B, x + 2)})
                    obs.append(o)
            elif i == 0xB000:
                for j, r, f in chunks(p, e):
                    if j != 0xB002: continue
                    d = dict(name='', parent=0xFFFF, piv=(0, 0, 0), pos=(0, 0, 0), rot=Matrix(), scl=(1, 1, 1), inst='')
                    def key(u, size):   # the first key of a track
                        fl = struct.unpack_from('<H', B, u + 14 + 4)[0]; return struct.unpack_from(f'<{size}f', B, u + 14 + 6 + 4 * bin(fl & 31).count('1'))
                    for k, u, w in chunks(r, f):
                        if k == 0xB030: d['id'] = struct.unpack_from('<H', B, u)[0]
                        elif k == 0xB010: d['name'], x = text(u); d['parent'] = struct.unpack_from('<H', B, x + 4)[0]
                        elif k == 0xB011: d['inst'] = text(u)[0]
                        elif k == 0xB013: d['piv'] = struct.unpack_from('<3f', B, u)
                        elif k == 0xB020 and w - u > 20: d['pos'] = key(u, 3)
                        elif k == 0xB021 and w - u > 20: a_ = key(u, 4); d['rot'] = Matrix.Rotation(-a_[0], 4, Vector(a_[1:])) if Vector(a_[1:]).length > 1e-6 else Matrix()
                        elif k == 0xB022 and w - u > 20: d['scl'] = key(u, 3)
                    nodes[d.get('id', len(nodes))] = d
    go(0, len(B)); made = {}
    def world(d, depth=0): M = Matrix.Translation(d['pos']) @ d['rot'] @ Matrix.Diagonal((*d['scl'], 1)); return world(nodes[d['parent']], depth + 1) @ M if d['parent'] in nodes and depth < 30 else M
    by = {}; [by.setdefault(d['name'], []).append(d) for d in nodes.values()]
    for o in obs:
        if not o['F']: continue
        names = sorted({o['fm'].get(i, 'none') for i in range(len(o['F']))}); ms = []
        for n in names:
            if n not in made: m = mats.get(n, dict(name=n, col=(.6, .6, .6), img=None, al=1.)); made[n] = _mat(n, m['col'], _image(m['img'], root) if m['img'] else None, m['al'])
            ms.append(made[n])
        for d in by.get(o['name'], [None]):   # where the model's scene puts this part
          X = world(d) @ Matrix.Translation(-Vector(d['piv'])) @ o['M'].inverted_safe() if d and o['M'] else Matrix()
          _mesh(o['name'], o['V'], [list(f) for f in o['F']], [[o['T'][i] for i in f] for f in o['F']] if o['T'] else None, [names.index(o['fm'].get(i, 'none')) for i in range(len(o['F']))], ms, X)
