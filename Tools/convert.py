"""Turns a downloaded model into slim game data. Run through Tools/convert.sh.
Writes ModelData/<id>/ : model.json, model.bin, colour.png, normal.png. Never changes the download."""
import sys, os, json, re, math, struct; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
import numpy as np, bmesh
from mathutils import Matrix, Quaternion
from mathutils.bvhtree import BVHTree
SRC, OUT, ID = sys.argv[sys.argv.index('--') + 1:][:3]
CFG = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'models.json')))[ID]
C = lambda k, d=None: CFG.get(k, d)
if C('src'): root = os.path.join(SRC, C('src').split('/')[0]); FILES = load(os.path.join(SRC, C('src')), root)
else: root, FILES = '', {}; bpy.ops.wm.read_factory_settings(use_empty=True)   # modelled from scratch by its prep script
sc = bpy.context.scene

def find_src(folder, end):   # another download, for prep scripts that put two together
    return next(os.path.join(r, f) for r, _, fs in os.walk(os.path.join(SRC, folder)) for f in fs if f.lower().endswith(end))
# a prep script may rebuild the scene first, for downloads that arrive without colours
if C('prep'): exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), C('prep'))).read())

# ------------------------------------------------------------------ helpers
def meshes(): return [o for o in sc.objects if o.type == 'MESH' and len(o.data.polygons)]
def only(o):
    for q in bpy.context.selected_objects: q.select_set(False)
    o.select_set(True); bpy.context.view_layer.objects.active = o
def freeze(o):
    """Applies modifiers and transform, keeps vertex groups."""
    dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg); m = o.matrix_world.copy()
    n = bpy.data.objects.new(o.name + '_f', me); sc.collection.objects.link(n)
    for g in o.vertex_groups: n.vertex_groups.new(name=g.name)
    if 'only' in o: n['only'] = o['only']
    me.transform(m)
    if m.determinant() < 0: me.flip_normals()
    return n
def decimate(o, target, weld=.0004):
    only(o); bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=weld); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(o.data); bm.free()
    if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
    n = len(o.data.polygons)
    if n > target:
        d = o.modifiers.new('d', 'DECIMATE'); d.ratio = max(target / n, .0005); d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier=d.name)
def smooth(o, deg):
    only(o); bpy.ops.object.shade_smooth_by_angle(angle=math.radians(deg), keep_sharp_edges=False)

if C('fit'): exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), C('fit'))).read())   # like prep, with the helpers above at hand

# ------------------------------------------------------------------ materials
def image_from(sock, depth=0, want=None):
    if not sock or not sock.is_linked or depth > 6: return None
    n = sock.links[0].from_node
    if n.type == 'TEX_IMAGE': return n.image
    names = ['Base Color', 'Color', 'Color1', 'Color2', 'A', 'B', 'Image', 'Normal'] if want is None else want
    for i in [n.inputs.get(k) for k in names] + list(n.inputs):
        r = image_from(i, depth + 1, want) if i else None
        if r: return r
def find_file(name): return FILES.get(name.lower())
IMG = {}
def pixels(im, size):
    """RGBA float array, top row last, resized."""
    k = (im.name, size)
    if k in IMG: return IMG[k]
    c = im.copy(); c.scale(size, size); a = np.empty(size * size * 4, np.float32); c.pixels.foreach_get(a); IMG[k] = a.reshape(size, size, 4); bpy.data.images.remove(c); return IMG[k]
def painted(im, spots):
    """A copy of a picture with writing painted over: "patch" in models.json, in shares of its width and height, counted from the top left corner.
    Eight numbers: four corners x, y in turn, filled from the paint just outside them. Seven: x0, y0, x1, y1, then the clean columns xa, xb each row takes its colour from, and the slope of the panel."""
    if im.name + ' patched' in bpy.data.images: return bpy.data.images[im.name + ' patched']
    w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(h, w, 4)[::-1].copy(); rnd = np.random.default_rng(3)
    for p in spots:
        if len(p) == 8:
            q = np.array(p).reshape(4, 2) * (w, h); mid = q.mean(0); r = max(2, w // 400); near = []
            for c in q: x, y = (c + (c - mid) / np.linalg.norm(c - mid) * r * 1.6).astype(int); near.append(np.median(a[max(0, y - r):y + r, max(0, x - r):x + r, :3].reshape(-1, 3), axis=0))
            lo, hi = np.floor(q.min(0)).astype(int), np.ceil(q.max(0)).astype(int); X, Y = np.meshgrid(np.arange(lo[0], hi[0]), np.arange(lo[1], hi[1])); U = np.stack([X, Y], -1) + .5 - q[0]; M = np.linalg.inv(np.stack([((q[1] - q[0]) + (q[2] - q[3])) / 2, ((q[3] - q[0]) + (q[2] - q[1])) / 2], 1)); st = U @ M.T; s, t = st[..., :1], st[..., 1:]; ok = ((st > -.01) & (st < 1.01)).all(-1)
            f = (near[0] * (1 - s) + near[1] * s) * (1 - t) + (near[3] * (1 - s) + near[2] * s) * t
        else:
            x0, y0, x1, y1 = [int(round(v * k)) for v, k in zip(p[:4], (w, h, w, h))]; xa, xb = int(p[4] * w), int(p[5] * w); X, Y = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1)); rows = np.stack([np.median(a[np.clip(np.arange(h) + int(round((x - (xa + xb) / 2) * p[6])), 0, h - 1), x, :3][None], axis=0) for x in range(xa, xb, 3)]).mean(0)
            f = rows[np.clip(np.round(Y - (X - (xa + xb) / 2) * p[6]).astype(int), 0, h - 1)]; ok = np.ones(X.shape, bool)
        g = rnd.normal(0, 1, (X.shape[0] // 6 + 2, X.shape[1] // 6 + 2)).repeat(6, 0).repeat(6, 1)[:X.shape[0], :X.shape[1], None] * .008; a[Y[ok], X[ok], :3] = np.clip(f + g, 0, 1)[ok]
    import tempfile; t = bpy.data.images.new('t', w, h, alpha=True); t.colorspace_settings.name = 'Non-Color'; t.pixels.foreach_set(a[::-1].ravel()); t.filepath_raw = os.path.join(tempfile.mkdtemp(), 'patched.png'); t.file_format = 'PNG'; t.save(); n = bpy.data.images.load(t.filepath_raw); n.name = im.name + ' patched'; bpy.data.images.remove(t); print('  painted over', im.name, len(spots)); return n
def lin2srgb(c): return tuple(12.92 * x if x <= .0031308 else 1.055 * x ** (1 / 2.4) - .055 for x in c)
def info(m):
    d = dict(img=None, nrm=None, col=(.6, .6, .6), metal=0, rough=.6, alpha=1, name=m.name if m else 'none')
    if not m: return d
    ov = next((v for k, v in C('mats', {}).items() if re.search(k, m.name, re.I)), {})
    b = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None) if m.node_tree else None
    if b:
        s = b.inputs['Base Color']; d['img'] = image_from(s); d['col'] = lin2srgb(s.default_value[:3]); d['metal'] = b.inputs['Metallic'].default_value; d['rough'] = b.inputs['Roughness'].default_value; d['alpha'] = b.inputs['Alpha'].default_value; d['nrm'] = image_from(b.inputs['Normal'])
        if b.inputs['Transmission Weight'].default_value > .5: d['alpha'] = .2
    elif m.node_tree: d['img'] = next((n.image for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image), None); d['col'] = lin2srgb(m.diffuse_color[:3])
    if d['img'] and not d['img'].has_data and not d['img'].size[0]: d['img'] = None
    if d['nrm'] and not d['nrm'].has_data and not d['nrm'].size[0]: d['nrm'] = None
    for k in ('img', 'nrm'):
        if ov.get(k): d[k] = bpy.data.images.load(find_file(ov[k]) or ov[k], check_existing=True)
    if ov.get('patch') and d['img']: d['img'] = painted(d['img'], ov['patch'])
    if 'col' in ov: d['col'] = ov['col']; d['img'] = None if 'img' not in ov else d['img']
    # hair cards often keep their see-through part in a picture of its own
    op = bpy.data.images.load(find_file(ov['op']) or ov['op'], check_existing=True) if ov.get('op') else image_from(b.inputs['Alpha']) if b else None
    if op and op is not d['img'] and op.size[0] and ov.get('sub') == 'Hair':
        d['op'] = op
        if not d['img']: d['img'] = op; d['flat'] = d['col']
    d['sub'] = ov.get('sub') or m.get('sub') or ('Glass' if d['alpha'] < .75 or re.search('glass|window', m.name, re.I) and not re.search('light', m.name, re.I) else 'Metal' if d['metal'] > .6 and d['rough'] < .5 and not d['img'] else 'Body')
    d['size'] = ov.get('size', C('tile', 512) if C('kind') != 'person' else 256 if re.search('eye|shoe|teeth|lash|nail|tongue|brow', m.name, re.I) else 1024); d['twosided'] = ov.get('two', False); d['tint'] = ov.get('tint') or (list(m['tint']) if m.get('tint') else None); return d

class Atlas:
    def __init__(s, size): s.n = size; s.col = np.zeros((size, size, 4), np.float32); s.col[..., :3] = .5; s.col[..., 3] = 1; s.nrm = np.zeros((size, size, 4), np.float32); s.nrm[..., :3] = (.5, .5, 1); s.nrm[..., 3] = 1; s.hasn = False; s.tiles = {}
    def build(s, infos):
        rank = lambda i: next((k for k, w in enumerate(('head|face', 'hair', 'look|outfit|top|shirt|cloth|saree|suit|slack|pant|body')) if re.search(w, i['name'], re.I)), 9); big = sorted([i for i in infos if i['img']], key=lambda i: (-i['size'], rank(i))); flat = [i for i in infos if not i['img']]
        same, once = {}, []   # two materials with one picture share its tile
        for i in big:
            k = (i['img'].name, i['nrm'].name if i['nrm'] else '') if not (i.get('flat') or i.get('op') or i.get('tint')) else i['name']
            if k in same: same[k].append(i['name'])
            else: same[k] = [i['name']]; once.append(i)
        big = once
        # shrink tiles until everything fits
        while True:
            free = [(0, 0, s.n)]; put = {}; ok = True
            for i in big + ([dict(name='#flat', size=64)] if flat else []):
                z = i['size']; c = sorted([f for f in free if f[2] >= z], key=lambda f: f[2])
                if not c: ok = False; break
                x, y, w = c[0]; free.remove(c[0])
                while w > z: w //= 2; free += [(x + w, y, w), (x, y + w, w), (x + w, y + w, w)]
                put[i['name']] = (x, y, z)
            if ok: break
            m = max(i['size'] for i in big)
            for i in reversed(big):
                if i['size'] == m: i['size'] //= 2; break
            big.sort(key=lambda i: (-i['size'], rank(i)))
        for i in big:
            x, y, z = put[i['name']]; a = pixels(i['img'], z).copy()
            if i.get('flat'): a[..., :3] = i['flat']
            if i.get('op'): q = pixels(i['op'], z); a[..., 3] = q[..., :3].mean(-1) if q[..., 3].min() > .9 else q[..., 3]
            if i.get('tint'): a[..., :3] = np.clip(a[..., :3] * np.array(i['tint'], np.float32), 0, 1)
            s.col[y:y + z, x:x + z] = a; s.tiles[i['name']] = (x, y, z)
            if i['nrm']:
                s.hasn = True; b = pixels(i['nrm'], z).copy(); b[..., 3] = 1; s.nrm[y:y + z, x:x + z] = b
        for names in same.values():
            for n in names[1:]: s.tiles[n] = s.tiles[names[0]]
        x, y, _ = put.get('#flat', (0, 0, 0))
        for k, i in enumerate(flat): u, v = x + (k % 8) * 8, y + (k // 8) * 8; s.col[v:v + 8, u:u + 8, :3] = i['col']; s.tiles[i['name']] = (u, v, 0)
    def uv(s, name, uv):
        x, y, z = s.tiles[name]
        if z == 0: return np.full_like(uv, 0) + ((x + 4) / s.n, (y + 4) / s.n)
        q = uv - np.floor(uv.reshape(-1, 3, 2).mean(1, keepdims=True).repeat(3, 1).reshape(-1, 2)); e = 1.5 / z; return (np.clip(q, e, 1 - e) * z + (x, y)) / s.n
    def save(s, a, path):
        im = bpy.data.images.new('o', s.n, s.n, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.pixels.foreach_set(a.ravel()); im.filepath_raw = path; im.file_format = 'PNG'; im.save()

# ------------------------------------------------------------------ export
def gather(o, atlas, infos):
    """Unity-space arrays per submesh from a triangulated object."""
    me = o.data; me.calc_loop_triangles(); n = len(me.loop_triangles); L = np.empty(n * 3, np.int32); me.loop_triangles.foreach_get('loops', L); Vi = np.empty(n * 3, np.int32); me.loop_triangles.foreach_get('vertices', Vi); M = np.empty(n, np.int32); me.loop_triangles.foreach_get('material_index', M)
    co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3); nn = np.empty(len(me.loops) * 3, np.float32); me.corner_normals.foreach_get('vector', nn); nn = nn.reshape(-1, 3)
    ul = me.uv_layers.get(C('uv', '')) or me.uv_layers.active; uv = np.zeros((len(me.loops), 2), np.float32)
    if ul: t = np.empty(len(me.loops) * 2, np.float32); ul.uv.foreach_get('vector', t); uv = t.reshape(-1, 2)
    P = co[Vi]; N = nn[L]; U = np.nan_to_num(uv[L]); U2 = np.zeros_like(U); subs = np.empty(n, object)
    for k in np.unique(M):
        i = infos[me.materials[k].name if k < len(me.materials) and me.materials[k] else 'none']; f = np.repeat(M == k, 3); U2[f] = atlas.uv(i['name'], U[f]); subs[M == k] = i['sub']
    P = np.stack([-P[:, 0], P[:, 2], -P[:, 1]], 1); N = np.stack([-N[:, 0], N[:, 2], -N[:, 1]], 1); W = None
    if C('kind') == 'person':
        w = np.zeros((len(me.vertices), 13), np.float32); g = {i: BONE.get(v.name) for i, v in enumerate(o.vertex_groups)}
        for v in me.vertices:
            for e in v.groups:
                for b, f in g.get(e.group) or (): w[v.index, b] += e.weight * f
        w[w.sum(1) < 1e-4, 1] = 1; W = w[Vi]
    return P, N, U2, subs, W
def write_mesh(objs, atlas, infos, f, name, centre=None):
    parts = [gather(o, atlas, infos) for o in objs]; P, N, U, S = [np.concatenate([p[k] for p in parts]) for k in range(4)]; W = np.concatenate([p[4] for p in parts]) if parts[0][4] is not None else None
    if centre is not None: P = P - np.array(centre, np.float32)
    key = np.concatenate([np.round(P, 4), np.round(N, 2), np.round(U, 4)], 1); _, idx, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); inv = inv.reshape(-1, 3)[:, [0, 2, 1]]   # mirrored axes, so the winding flips
    order = [s for s in ('Body', 'Enamel', 'Hair', 'Leaf', 'Paint', 'Roof', 'Metal', 'Glass', 'Light', 'Pane', 'Tail') if (S == s).any()]; d = dict(name=name, verts=len(idx), subs=order, tris=[int((S == s).sum()) for s in order], skinned=W is not None)
    f.write(P[idx].astype('<f4').tobytes()); f.write(N[idx].astype('<f4').tobytes()); f.write(U[idx].astype('<f4').tobytes())
    if W is not None:
        w = W[idx]; b = np.argsort(-w, 1)[:, :4]; ww = np.take_along_axis(w, b, 1); ww /= ww.sum(1, keepdims=True); f.write(b.astype('<i4').tobytes()); f.write(ww.astype('<f4').tobytes())
    for s in order: f.write(inv[S == s].astype('<i4').tobytes())
    lo, hi = P.min(0), P.max(0); d['min'] = [float(x) for x in lo]; d['max'] = [float(x) for x in hi]; return d
def finish(lods, extra, atlas_size):
    """lods: list of (name, objects, centre)."""
    used = {}
    for _, objs, _ in lods:
        for o in objs:
            for m in (list(o.data.materials) or [None]): used[m.name if m else 'none'] = m
    infos = {k: info(m) for k, m in used.items()}
    for k, c in FAR.items():
        if k in infos: infos[k].update(img=None, nrm=None, col=c, tint=None)
    for i in infos.values(): i.setdefault('sub', 'Body'); i.setdefault('size', 512)
    # textures that tile across a face cannot live in an atlas, use their average colour
    for k, i in infos.items():
        if i['img'] and i['sub'] in ('Glass', 'Metal', 'Paint', 'Roof'): i['img'] = None if i['sub'] != 'Glass' else None
        if i['img']:
            span = []
            for _, objs, _ in lods[:1]:
                for o in objs:
                    if not o.data.uv_layers: continue
                    uv = (o.data.uv_layers.get(C('uv', '')) or o.data.uv_layers.active).uv
                    for p in list(o.data.polygons)[::max(1, len(o.data.polygons) // 1500)]:
                        if (o.data.materials[p.material_index].name if o.data.materials and o.data.materials[p.material_index] else 'none') != k: continue
                        q = np.array([uv[l].vector for l in p.loop_indices]); span.append((np.floor(q.mean(0)) - q.min(0)).max()); span.append((q.max(0) - np.floor(q.mean(0))).max() - 1)
            if span and np.mean(np.array(span) > .15) > .3: a = pixels(i['img'], 64); i['col'] = tuple(float(x) for x in a[..., :3].reshape(-1, 3).mean(0)); print('  tiled, flat colour:', k); i['img'] = None
        print('  mat', k, i['sub'], 'tex' if i['img'] else [round(float(c), 2) for c in i['col']], 'nrm' if i['nrm'] else '', 'm%.1f r%.1f a%.1f' % (i['metal'], i['rough'], i['alpha']))
    at = Atlas(atlas_size); at.build(list(infos.values()))
    d = os.path.join(OUT, ID); os.makedirs(d, exist_ok=True); out = dict(id=ID, kind=C('kind'), **extra)
    out['paint'] = [float(x) for x in next((i['col'] for i in infos.values() if i['sub'] == 'Paint'), (1, 1, 1))]
    with open(d + '/model.bin', 'wb') as f: out['meshes'] = [write_mesh(o, at, infos, f, n, c) for n, o, c in lods if o]
    if C('blacken'):   # green rickshaw paint becomes Mumbai black
        c = at.col[..., :3]; mx, mn = c.max(-1), c.min(-1); g = (c.argmax(-1) != 0) & (mx - mn > .12 * mx + .015); k = np.clip((mx - mn) / (mx + 1e-4) * 4 - .4, 0, 1) * g; at.col[..., :3] = c * (1 - k[..., None]) + (c.mean(-1, keepdims=True) * .22) * k[..., None]
    at.save(at.col, d + '/colour.png'); out['normal'] = at.hasn
    if at.hasn: at.save(at.nrm, d + '/normal.png')
    elif os.path.exists(d + '/normal.png'): os.remove(d + '/normal.png')
    json.dump(out, open(d + '/model.json', 'w'), indent=1); print('OK', ID, [(m['name'], sum(m['tris']), m['subs']) for m in out['meshes']], 'size', [round(b - a, 2) for a, b in zip(out['meshes'][0]['min'], out['meshes'][0]['max'])])

# ------------------------------------------------------------------ people
H, CH, HD, UL, FL_, UR, FR_, TL, SL, TR, SR, FTL, FTR = range(13)
BONE = {}
def bone_map(arm):
    for b in arm.data.bones:
        n = b.name.split(':')[-1]; l = bool(re.search(r'Left|_L_', n)); r = None
        if re.search('Shoulder|Clavicle|Breast|Rib', n): r = [(CH, 1)]
        elif re.search('ForeArm|Forearm|Hand|Thumb|Index|Mid|Ring|Pinky|Elbow', n) and not re.search('Toe', n): r = [(FL_ if l else FR_, 1)]
        elif re.search('Arm$|Upperarm|ArmTwist|ArmRoll', n): r = [(UL if l else UR, 1)]
        elif re.search('UpLeg|Thigh', n): r = [(TL if l else TR, 1)]
        elif re.search('Foot|Toe', n): r = [(FTL if l else FTR, 1)]
        elif re.search('Leg|Calf|Knee', n): r = [(SL if l else SR, 1)]
        elif re.search('Spine2|Spine02|Spine1$', n): r = [(CH, 1)]
        elif re.search('Spine|Waist', n): r = [(H, .5), (CH, .5)]
        elif re.search('Neck', n): r = [(CH, .5), (HD, .5)] if not n.endswith('2') else [(HD, 1)]
        elif re.search('Head|Eye|Jaw|Teeth|Tongue|Facial|Lash|Hair', n): r = [(HD, 1)]
        elif re.search('Hip|Pelvis|Root', n): r = [(H, 1)]
        BONE[b.name] = r or [(H, 1)]
    if C('stiffArms'):
        for k in BONE:
            if BONE[k][0][0] in (UL, FL_, UR, FR_): BONE[k] = [(CH, 1)]
def pick(arm, *pats):
    for p in pats:
        for b in arm.pose.bones:
            if re.fullmatch(p, b.name.split(':')[-1]): return b
    raise Exception('no bone ' + str(pats))
def aim(arm, pb, child, direction):
    """Turns a bone so that the line to its child joint points along a world direction."""
    bpy.context.view_layer.update(); inv = arm.matrix_world.to_3x3().inverted(); want = (inv @ Vector(direction)).normalized(); cur = (child.head - pb.head).normalized(); q = cur.rotation_difference(want).to_matrix().to_4x4(); h = pb.head.copy()
    pb.matrix = Matrix.Translation(h) @ q @ Matrix.Translation(-h) @ pb.matrix; bpy.context.view_layer.update()
def chain(arm):
    P = lambda *a: pick(arm, *a); g = {}
    for s, k in (('Left', 'L'), ('Right', 'R')):
        g['ua' + k] = P(s + 'Arm', f'CC_Base_{k}_Upperarm'); g['fa' + k] = P(s + 'ForeArm', f'CC_Base_{k}_Forearm'); g['ha' + k] = P(s + 'Hand', f'CC_Base_{k}_Hand'); g['th' + k] = P(s + 'UpLeg', f'CC_Base_{k}_Thigh'); g['sh' + k] = P(s + 'Leg', f'CC_Base_{k}_Calf'); g['ft' + k] = P(s + 'Foot', f'CC_Base_{k}_Foot')
    g['hips'] = P('Hips', 'CC_Base_Hip'); g['chest'] = P('Spine1', 'CC_Base_Spine01'); g['neck'] = P('Neck1', 'Neck', 'CC_Base_NeckTwist02'); return g
def person():
    arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None); keep = [o for o in meshes() if not re.search(C('drop', 'Teeth|Eyelash|Cornea|Tongue|TearLine|EyeOcclusion|glass_'), o.name)]
    if C('donor'):   # a scan without a skeleton borrows one from an avatar in the same pose
        own = keep; before = set(bpy.data.objects)
        for o in own: decimate(o, C('pre', 40000))
        bpy.ops.wm.fbx_import(filepath=os.path.join(SRC, C('donor'))); new = [o for o in bpy.data.objects if o not in before]; arm = next(o for o in new if o.type == 'ARMATURE'); dm = [o for o in new if o.type == 'MESH' and re.search('AvatarBody|AvatarHead|outfit|clothing|Head|Body|shoe', o.name)]
        if arm.animation_data: arm.animation_data.action = None
        for b in arm.pose.bones: b.matrix_basis = Matrix()
        bpy.context.view_layer.update(); g = chain(arm)
        if C('armAngle'):
            a = math.radians(C('armAngle')); e = math.radians(C('elbowAngle', C('armAngle')))
            for k, s in (('L', 1), ('R', -1)): aim(arm, g['ua' + k], g['fa' + k], (s * math.sin(a), 0, -math.cos(a))); aim(arm, g['fa' + k], g['ha' + k], (s * math.sin(e), C('elbowFwd', 0), -math.cos(e)))
        jn = {k: arm.matrix_world @ b.head for k, b in g.items()}
        fd = [freeze(o) for o in dm]; lo, hi = bounds(fd); lo2, hi2 = bounds(own); k = (hi2.z - lo2.z) / (hi.z - lo.z); T = Matrix.Translation(Vector(((lo2.x + hi2.x) / 2, (lo2.y + hi2.y) / 2 + C('donorY', 0), lo2.z))) @ Matrix.Scale(k, 4) @ Matrix.Translation(Vector((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)))
        for o in fd: o.data.transform(T)
        only(fd[0]); [o.select_set(True) for o in fd]; bpy.ops.object.join(); don = fd[0]
        res = []
        for o in own:
            n = freeze(o); n.vertex_groups.clear(); m = n.modifiers.new('t', 'DATA_TRANSFER'); m.object = don; m.use_vert_data = True; m.data_types_verts = {'VGROUP_WEIGHTS'}; m.vert_mapping = 'POLYINTERP_NEAREST'
            for vg in don.vertex_groups: n.vertex_groups.new(name=vg.name)
            only(n); bpy.ops.object.modifier_apply(modifier='t'); res.append(n)
        # new skeleton at the posed joints, in the scan's space
        bpy.ops.object.mode_set(mode='OBJECT'); only(arm); bpy.ops.object.mode_set(mode='POSE'); bpy.ops.pose.armature_apply(selected=False); bpy.ops.object.mode_set(mode='OBJECT'); arm.matrix_world = T @ arm.matrix_world
        for o in res: m = o.modifiers.new('a', 'ARMATURE'); m.object = arm
        keep = res
    if arm.animation_data: arm.animation_data.action = None
    for b in arm.pose.bones: b.matrix_basis = Matrix()
    bpy.context.view_layer.update(); bone_map(arm); g = chain(arm)
    # relaxed fingers
    if not C('donor') or not C('armAngle'):
        for b in sorted([b for b in arm.pose.bones if re.search('(Index|Middle|Mid|Ring|Pinky)', b.name) and not re.search('Toe|4$|_end', b.name, re.I)], key=lambda b: len(b.parent_recursive)):
            bpy.context.view_layer.update(); s = 1 if re.search('Left|_L_', b.name) else -1; ax = (arm.matrix_world.to_3x3().inverted() @ Vector((0, 1, 0))).normalized(); h = b.head.copy(); b.matrix = Matrix.Translation(h) @ Matrix.Rotation(math.radians(17) * s, 4, ax) @ Matrix.Translation(-h) @ b.matrix
    for k, s in (('L', 1), ('R', -1)): aim(arm, g['ua' + k], g['fa' + k], (s * C('armOut', (.13, .08))[0], .02, -1)); aim(arm, g['fa' + k], g['ha' + k], (s * C('armOut', (.13, .08))[1], -.10, -1))
    if C('legs'):   # scanned in mid step: stand it straight first
        for k in ('L', 'R'): aim(arm, g['th' + k], g['sh' + k], (0, 0, -1)); aim(arm, g['sh' + k], g['ft' + k], (0, .03, -1))
    bpy.context.view_layer.update(); J = {k: arm.matrix_world @ b.head for k, b in g.items()}
    fz = [freeze(o) for o in keep]
    if C('dropmat'):
        for o in fz:
            bad = {i for i, m in enumerate(o.data.materials) if m and re.search(C('dropmat'), m.name, re.I)}
            if bad: bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index in bad], context='FACES'); bm.to_mesh(o.data); bm.free()
        fz = [o for o in fz if len(o.data.polygons)]
    if C('hide'):   # the body under the clothes would only show through them
        lo, hi = bounds(fz); zz = lambda t: lo.z + t * (hi.z - lo.z)
        for (pat, z0, z1, xm), o in [((*h, 9)[:4], o) for h in C('hide') for o in fz]:
            bad = {i for i, m in enumerate(o.data.materials) if m and re.search(pat, m.name)}
            if bad: bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index in bad and zz(z0) < f.calc_center_median().z < zz(z1) and abs(f.calc_center_median().x - J['hips'].x) < xm * (hi.z - lo.z)], context='FACES'); bm.to_mesh(o.data); bm.free()
    lo, hi = bounds(fz); s = C('height', hi.z - lo.z) / (hi.z - lo.z); cx = J['hips'].x; cy = (J['ftL'].y + J['ftR'].y) / 2 - .05; T = Matrix.Scale(s, 4) @ Matrix.Translation((-cx, -cy, -lo.z))
    for o in fz: o.data.transform(T)
    J = {k: T @ v for k, v in J.items()}; U = lambda k: [-J[k].x, J[k].z, -J[k].y]
    joints = [U(k) for k in ('hips', 'chest', 'neck', 'uaL', 'faL', 'uaR', 'faR', 'thL', 'shL', 'thR', 'shR', 'ftL', 'ftR')]
    share = C('share') or {'AvatarHead': 1.0, 'haircut': 1.1, 'Eyeball': .06, 'glasses': .16, 'AvatarBody': .55, 'outfit': 1.0, 'shoes': .35}
    def lod(name, total, res):
        os_ = []; w = [next((v for k, v in share.items() if k in o.name), 1) * min(1, len(o.data.polygons) / 3000) for o in fz]
        for o, a in zip(fz, w):
            if total < 5000 and re.search('Eyeball|glasses', o.name) and total < 3000: continue
            c = o.copy(); c.data = o.data.copy(); sc.collection.objects.link(c); decimate(c, max(24, int(total * a / sum(w))), .0002); smooth(c, 180); os_.append(c)
        return (name, os_, None)
    finish([lod('lod0', C('tris', 13000), 0), lod('lod1', 2600, 1)], dict(joints=[x for j in joints for x in j], female=C('female', False), stride=C('stride', 1.0), role=C('role', 'walker'), sits=not C('stiffArms', False)), 2048)

# ------------------------------------------------------------------ vehicles and props
def visible_faces(obs, turns=26, grid=230, votes=None):
    """Faces seen from outside with the glass treated as solid: everything else is hidden interior."""
    vs, fs, own = [], [], []
    for k, o in enumerate(obs):
        b = len(vs); vs += [v.co.copy() for v in o.data.vertices]; fs += [[b + i for i in p.vertices] for p in o.data.polygons]; own += [(k, p.index) for p in o.data.polygons]
    t = BVHTree.FromPolygons(vs, fs); lo, hi = bounds(obs); c = (lo + hi) / 2; r = (hi - lo).length / 2; seen = [set() for _ in obs]; votes = {} if votes is None else votes
    for i in range(turns):
        z = 1 - (i + .5) / turns * 1.35; a = i * 2.399963; q = math.sqrt(max(0, 1 - z * z)); d = Vector((q * math.cos(a), q * math.sin(a), z)); u = d.orthogonal().normalized(); v = d.cross(u)
        for x in range(grid):
            for y in range(grid):
                h = t.ray_cast(c + d * r * 1.5 + u * ((x + .5) / grid * 2 - 1) * r + v * ((y + .5) / grid * 2 - 1) * r, -d)
                if h[2] is not None: k, f = own[h[2]]; seen[k].add(f); side = votes.setdefault((k, f), [0, 0]); side[h[1].dot(d) < 0] += 1
    return seen
def face_out(obs):
    """Turns the panels that show their back to someone outside: the game does not draw backs of paint."""
    votes = {}; visible_faces(obs, votes=votes); n = 0
    for k, o in enumerate(obs):
        bad = [f for (j, f), (front, back) in votes.items() if j == k and back > front]
        if bad: bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table(); bmesh.ops.reverse_faces(bm, faces=[bm.faces[i] for i in bad]); bm.to_mesh(o.data); bm.free(); n += len(bad)
    print('OUTWARD turned', n, 'of', len(votes), 'visible faces')
def rigid():
    ms = [o for o in meshes() if o.visible_get() and not re.search(C('drop', '^$'), o.name, re.I) and (not C('only') or re.search(C('only'), o.name))]
    for a in [o for o in bpy.data.objects if o.type == 'ARMATURE']: a.data.pose_position = 'REST'
    fz = [freeze(o) for o in ms]; names = {f.name: o.name for f, o in zip(fz, ms)}
    if C('join') and len(fz) > 1:   # hundreds of tiny parts take minutes one by one
        only(fz[0]); [o.select_set(True) for o in fz]; bpy.ops.object.join(); fz = fz[:1]
    if C('dropmat'):
        for o in fz:
            bad = {i for i, m in enumerate(o.data.materials) if m and re.search(C('dropmat'), m.name, re.I)}
            if bad: bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index in bad], context='FACES'); bm.to_mesh(o.data); bm.free()
        fz = [o for o in fz if len(o.data.polygons)]
    for o in fz:   # some downloads carry corrupt points far outside the model
        far = [v.index for v in o.data.vertices if max(abs(c) for c in v.co) > C('limit', 1e5)]
        if far: bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.verts[i] for i in far], context='VERTS'); bm.to_mesh(o.data); bm.free(); o.data.update()
    bpy.context.view_layer.update(); R = Matrix.Rotation(math.radians(C('turn', 0)), 4, 'Z'); [o.data.transform(R) for o in fz]; lo, hi = bounds(fz); d = hi - lo
    s = C('length') / d.y if C('length') else C('tall') / d.z if C('tall') else C('scale', 1); T = Matrix.Scale(s, 4) @ Matrix.Translation((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)); [o.data.transform(T) for o in fz]
    marks = [dict(name=o.name[5:], at=[-p.x, p.z, -p.y]) for o in bpy.data.objects if o.type == 'EMPTY' and o.name.startswith('Mark_') for p in [T @ R @ o.matrix_world.translation]]
    if C('nowheels'): fz = [o for o in fz if not re.search(C('nowheels'), names[o.name], re.I)]
    # wheels: by object name, or cut out of a one-piece model by cylinder
    wheels = []; wo = []
    if C('wheelcut'):
        for x, y, z, r, hw in C('wheelcut'):
            parts = []
            for o in fz:
                bm = bmesh.new(); bm.from_mesh(o.data); inside = [f for f in bm.faces if all(abs(v.co.x - x) < hw and (v.co.y - y) ** 2 + (v.co.z - z) ** 2 < r * r for v in f.verts)]
                if inside:
                    c = o.copy(); c.data = o.data.copy(); sc.collection.objects.link(c); ids = {f.index for f in inside}; b2 = bmesh.new(); b2.from_mesh(c.data); b2.faces.ensure_lookup_table(); bmesh.ops.delete(b2, geom=[f for f in b2.faces if f.index not in ids], context='FACES'); b2.to_mesh(c.data); b2.free(); parts.append(c); bmesh.ops.delete(bm, geom=inside, context='FACES'); bm.to_mesh(o.data)
                bm.free()
            wheels.append(dict(c=[x, y, z], r=z)); wo.append(parts)
    elif C('wheelmat'):   # wheels merged into the body: find them by the tyre material, then cut
        v = np.array([list(p.center) for o in fz for p in o.data.polygons if o.data.materials[p.material_index] and re.search(C('wheelmat'), o.data.materials[p.material_index].name)])
        for sy in (-1, 1):
            for sx in (-1, 1):
                q = v[(v[:, 0] * sx > 0) & (v[:, 1] * sy > 0)]; a, b = q.min(0), q.max(0); c = (a + b) / 2; rad = (b[2] - a[2]) / 2 + .012; hw = (b[0] - a[0]) / 2 + .03; parts = []
                for o in fz:
                    bm = bmesh.new(); bm.from_mesh(o.data); ins = {f.index for f in bm.faces if all(abs(w.co.x - c[0]) < hw and (w.co.y - c[1]) ** 2 + (w.co.z - c[2]) ** 2 < rad * rad for w in f.verts)}
                    if ins:
                        k = o.copy(); k.data = o.data.copy(); sc.collection.objects.link(k); b2 = bmesh.new(); b2.from_mesh(k.data); bmesh.ops.delete(b2, geom=[f for f in b2.faces if f.index not in ins], context='FACES'); b2.to_mesh(k.data); b2.free(); parts.append(k); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index in ins], context='FACES'); bm.to_mesh(o.data)
                    bm.free()
                wheels.append(dict(c=[float(x) for x in c], r=float(rad - .012))); wo.append(parts)
    elif C('wheel'):
        w = [o for o in fz if re.search(C('wheel'), names[o.name], re.I)]; fz = [o for o in fz if o not in w]; grp = {}
        for o in w:
            l, h = bounds([o]); c = (l + h) / 2; k = (0 if C('two') else (1 if c.x > 0 else -1), 1 if c.y < 0 else -1); grp.setdefault(k, []).append(o)
        if C('straight'):   # front wheels that were modelled steering
            for k, g in grp.items():
                l, h = bounds(g); m = (l + h) / 2; v = np.array([list(p.co) for o in g for p in o.data.vertices]) - np.array(m); a = np.linalg.eigh(v.T @ v)[1][:, 0]; T = Matrix.Translation(m) @ Matrix.Rotation(-math.atan(a[1] / a[0]), 4, 'Z') @ Matrix.Translation(-m); [o.data.transform(T) for o in g]
        for k in sorted(grp, key=lambda k: (-k[1], k[0])):
            l, h = bounds(grp[k]); c = (l + h) / 2; wheels.append(dict(c=[c.x, c.y, c.z], r=(h.z - l.z) / 2)); wo.append(grp[k])
    if C('wheelsFrom'): wo = [[] for _ in wo]   # another car's wheels are fitted in Unity
    if C('axles'): wheels = [dict(c=[0, y, C('axleR')], r=C('axleR')) for y in C('axles')]; wo = [[], []]
    if C('lamps'):   # take the cover glass off the lamps so the real lamps show
        lo, hi = bounds(fz); hh, ll = hi.z, hi.y - lo.y; gl = {}
        for o in fz:
            idx = {i for i, m in enumerate(o.data.materials) if m and info(m)['sub'] == 'Glass'}
            if not idx: continue
            bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index in idx and (c := f.calc_center_median()).z < C('lamps') * hh and abs(c.y) > .3 * ll], context='FACES'); bm.to_mesh(o.data); bm.free()
        fz = [o for o in fz if len(o.data.polygons)]
    exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'badges.py')).read(), globals())
    if C('badges'): fz = strip(fz, C('badges'))
    if C('caps'): fz = caps(fz, C('caps'))
    if C('hubs'): wo = hubs(wo, wheels, *C('hubs'))
    if os.environ.get('LOOK'): show(fz, os.environ['LOOK']); print('OK looked at', ID); sys.exit(0)
    # clear what nobody can see
    if C('hollow'):
        seen = visible_faces(fz + [o for g in wo for o in g])
        for o, sn in zip(fz, seen):
            bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table(); keep = {bm.faces[i] for i in sn}
            for _ in range(C('grow', 2)): keep |= {g for f in keep for v in f.verts for g in v.link_faces}
            bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in keep], context='FACES'); bm.to_mesh(o.data); bm.free()
        fz = [o for o in fz if len(o.data.polygons)]
    if C('outward'): face_out(fz)
    if C('roofpaint'):   # taxi: yellow roof above this height
        for o in fz:
            idx = [i for i, m in enumerate(o.data.materials) if m and re.search(C('roofpaint')['mat'], m.name, re.I)]
            if not idx: continue
            rm = bpy.data.materials.get('TaxiRoof') or bpy.data.materials.new('TaxiRoof'); o.data.materials.append(rm)
            for p in o.data.polygons:
                if p.material_index in idx and p.center.z > C('roofpaint')['above'] : p.material_index = len(o.data.materials) - 1
    def lod(name, objs, total, sm):
        objs = [o for o in objs if o.get('only', name) == name]; ready = {o for o in objs if 'only' in o}   # pieces made for one distance come as they are
        n = sum(len(o.data.polygons) for o in objs if o not in ready) or 1; out = []
        if C('wheelsplit') and name.startswith('wheel'):   # a plain tyre next to a finely cut rim: every material gets its own fair share
            parts = []
            for o in [o for o in objs if o not in ready]:
                c = o.copy(); c.data = o.data.copy(); sc.collection.objects.link(c); only(c); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.separate(type='MATERIAL'); bpy.ops.object.mode_set(mode='OBJECT'); parts += [p for p in bpy.context.selected_objects if len(p.data.polygons)]
            q = sum(len(p.data.polygons) ** .5 for p in parts)
            for p in parts: decimate(p, max(60, int(total * len(p.data.polygons) ** .5 / q)), .0006); smooth(p, sm)
            for o in ready: c = o.copy(); c.data = o.data.copy(); sc.collection.objects.link(c); smooth(c, sm); parts.append(c)
            return name, [p for p in parts if len(p.data.polygons)], None
        for o in objs:
            c = o.copy(); c.data = o.data.copy(); sc.collection.objects.link(c); decimate(c, max(8, int(len(o.data.polygons) * total / n)) if n > total and o not in ready else 10 ** 9, C('wheelweld', C('weld', .0006)) if name.startswith('wheel') else C('weld', .0006)); smooth(c, sm)
            if len(c.data.polygons): out.append(c)
        return name, out, None
    def cards(name, objs, frac, wood):
        """A tree: keeps a share of its leaf cards, bigger ones, and simplifies the wood."""
        out = []; rnd = np.random.default_rng(4)
        for o in objs:
            for leaf in (True, False):
                c = o.copy(); c.data = o.data.copy(); sc.collection.objects.link(c); idx = {i for i, m in enumerate(c.data.materials) if m and info(m)['sub'] == 'Leaf'}; bm = bmesh.new(); bm.from_mesh(c.data)
                bmesh.ops.delete(bm, geom=[f for f in bm.faces if (f.material_index in idx) != leaf], context='FACES')
                if leaf:
                    seen = set(); bm.faces.ensure_lookup_table()
                    for f0 in list(bm.faces):
                        if f0 in seen: continue
                        isl = [f0]; seen.add(f0)
                        for f in isl:
                            for v in f.verts:
                                for g in v.link_faces:
                                    if g not in seen: seen.add(g); isl.append(g)
                        vs = {v for f in isl for v in f.verts}
                        if rnd.random() > frac:
                            for v in vs: v.tag = True
                        else:
                            m = sum((v.co for v in vs), Vector()) / len(vs); k = min(2.4, frac ** -.42)
                            for v in vs: v.co = m + (v.co - m) * k
                    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.tag], context='VERTS')
                else:   # twigs nobody would miss: only the longest branches stay
                    seen = set(); isl_ = []
                    for f0 in list(bm.faces):
                        if f0 in seen: continue
                        isl = [f0]; seen.add(f0)
                        for f in isl:
                            for v in f.verts:
                                for g in v.link_faces:
                                    if g not in seen: seen.add(g); isl.append(g)
                        P = np.array([v.co for f in isl for v in f.verts]); isl_.append((-float(np.linalg.norm(np.ptp(P, 0))), len(isl_), isl))
                    bmesh.ops.delete(bm, geom=[f for _, _, i in sorted(isl_)[max(3, wood // 14):] for f in i], context='FACES')
                bm.to_mesh(c.data); bm.free()
                if not leaf and len(c.data.polygons): decimate(c, wood, .002)
                if len(c.data.polygons): smooth(c, 60); out.append(c)
        return name, out, None
    if C('cards'): (f0, w0), (f1, w1) = C('cards'); finish([cards('lod0', fz, f0, w0), cards('lod1', fz, f1, w1)], dict(wheels=[], marks=[], wheelsFrom='', label=C('label', ID)), C('atlas', 512)); return
    a = C('smooth', 38); far = fz
    if C('cut'): fz, far = cut_tiles(fz)
    L = [lod('lod0', fz, C('tris', 15000), a)]; ws = []
    for i, (w, g) in enumerate(zip(wheels, wo)):
        c = w['c']; u = [-c[0], c[2], -c[1]]; n, o, _ = lod(f'wheel{i}', g, C('wheeltris', 1100), a); L.append((n, o, u)); ws += u + [w['r'], 1.0 if c[1] < 0 else 0.0]
    L.append(lod('lod1', far, C('tris1', 2600), a))
    finish(L, dict(wheels=ws, marks=marks, wheelsFrom=C('wheelsFrom', ''), label=C('label', ID)), C('atlas', 1024))
def cut_tiles(fz):
    """Big walls whose texture repeats: maps it afresh in metres and cuts the faces along the repeats, so that every piece fits the atlas. The far model gets plain average colours."""
    near, far = [], []
    for o in fz:
        c = o.copy(); c.data = o.data.copy(); sc.collection.objects.link(c); far.append(c)
        for i, m in enumerate(c.data.materials):
            t = next((v for k, v in C('cut').items() if m and re.search(k, m.name, re.I)), None)
            if not t: continue
            n = bpy.data.materials.get(m.name + ' far')
            if not n: n = m.copy(); n.name = m.name + ' far'; d = info(m); q = pixels(d['img'], 64)[..., :3].reshape(-1, 3).mean(0) * np.array(d['tint'] or (1, 1, 1)); FAR[n.name] = tuple(float(x) for x in q)
            c.data.materials[i] = n
        bm = bmesh.new(); bm.from_mesh(o.data); uv = bm.loops.layers.uv.active or bm.loops.layers.uv.new('UVMap')
        for i, m in enumerate(o.data.materials):
            t = next((v for k, v in C('cut').items() if m and re.search(k, m.name, re.I)), None)
            if not t: continue
            fs = lambda: [f for f in bm.faces if f.material_index == i]
            for ax in range(3):
                ff = fs()
                if not ff: break
                lo = min(v.co[ax] for f in ff for v in f.verts); hi = max(v.co[ax] for f in ff for v in f.verts); k = math.floor(lo / t) + 1; no = Vector([float(ax == j) for j in range(3)])
                while k * t < hi - .01:
                    ff = [f for f in fs() if min(v.co[ax] for v in f.verts) < k * t - .01 and max(v.co[ax] for v in f.verts) > k * t + .01]
                    if ff: bmesh.ops.bisect_plane(bm, geom=ff + list({e for f in ff for e in f.edges}) + list({v for f in ff for v in f.verts}), plane_co=no * k * t, plane_no=no)
                    k += 1
            for f in fs():
                f.normal_update(); n = f.normal; ax = max(range(3), key=lambda j: abs(n[j])); a, b = [(1, 2), (0, 2), (0, 1)][ax]
                for l in f.loops: l[uv].uv = (l.vert.co[a] / t, l.vert.co[b] / t)
        bm.to_mesh(o.data); bm.free(); near.append(o)
    return near, far
FAR = {}

# ------------------------------------------------------------------ animals: a handful of posed meshes that share one picture
def animal():
    arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None) if C('clips') else None
    ms = [o for o in meshes() if not re.search(C('drop', '^$'), o.name, re.I)]; R = Matrix.Rotation(math.radians(C('turn', 0)), 4, 'Z')
    def frame(objs, tag, lods):
        for n, os_ in lods: LODS.append((tag + n, os_, None))
    LODS = []
    if arm:   # rigged: thin out the skin first, then pose it
        def pose(k): fr = int(math.floor(k)); sc.frame_set(fr, subframe=k - fr); bpy.context.view_layer.update()
        root = arm.pose.bones[C('rootbone')]; T = None; keep = {}
        for n, t in (('', C('tris', 1200)), ('_1', C('tris1', 300))):
            keep[n] = []; tot = sum(len(o.data.polygons) for o in ms)
            for o in ms:
                c = o.copy(); c.data = o.data.copy(); sc.collection.objects.link(c); only(c); bm = bmesh.new(); bm.from_mesh(c.data); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(c.data); bm.free()
                d = c.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, t / tot / 1.9); bpy.ops.object.modifier_move_to_index(modifier='d', index=0); bpy.ops.object.modifier_apply(modifier='d'); keep[n].append(c)
        for o in ms: o.hide_render = True
        for name, clip in C('clips').items():
            for i, k in enumerate(clip['at']):
                pose(k); at = arm.matrix_world @ root.head; res = []
                for n in keep:
                    f = [freeze(o) for o in keep[n]]
                    if T is None: lo, hi = bounds(f); T = C('scale')
                    low = min(v.co.z for o in f for v in o.data.vertices)
                    for o in f: o.data.transform(R @ Matrix.Scale(T, 4) @ Matrix.Translation((-at.x, -at.y, -(low if clip.get('stand') else at.z)))); smooth(o, 180)
                    res.append((n, f))
                frame(None, f'{name}{i}', res)
    else:
        fz = [freeze(o) for o in ms]; only(fz[0]); [o.select_set(True) for o in fz]
        if len(fz) > 1: bpy.ops.object.join()
        o = fz[0]; o.data.transform(R); lo, hi = bounds([o]); d = hi - lo; s = C('tall') / d.z if C('tall') else C('span') / d.x; o.data.transform(Matrix.Scale(s, 4) @ Matrix.Translation((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)))
        lods = []
        for n, t in (('', C('tris', 2400)), ('_1', C('tris1', 500))): c = o.copy(); c.data = o.data.copy(); sc.collection.objects.link(c); decimate(c, t, .0002); lods.append((n, c))
        P0 = {n: np.array([v.co for v in c.data.vertices]) for n, c in lods}; st = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
        def put(tag, fn):
            res = []
            for n, c in lods: k = c.copy(); k.data = c.data.copy(); sc.collection.objects.link(k); k.data.vertices.foreach_set('co', fn(P0[n].copy()).astype(np.float32).ravel()); k.data.update(); smooth(k, 180); res.append((n, [k]))
            frame(None, tag, res)
        if C('wings'):   # a bird caught mid-flight: the wings beat about the shoulders
            b, amp, lift = C('wings')
            for i in range(8):
                a = 2 * math.pi * i / 8
                def flap(P): x = np.abs(P[:, 0]); w = st(b, b * 2.2, x); r = np.maximum(x - b, 0); th = math.radians(amp) * math.sin(a) + math.radians(lift) + math.radians(amp * .7) * math.sin(a - .9) * st(b, P[:, 0].max(), x); P[:, 2] += w * r * np.sin(th); P[:, 0] = np.sign(P[:, 0]) * (np.minimum(x, b) + r * np.cos(th)); return P
                put(f'fly{i}', flap)
            put('glide0', lambda P: P)
        else:
            P = P0['']; H = P[:, 2].max(); low = P[P[:, 2] < .07 * C('hip') / .5 * H]; mid = np.median(low[:, 1]); mid = (low[:, 1].min() + low[:, 1].max()) / 2; hips = C('hip') * H; F = {}; CX = {}; FQ = {}
            for fr in (0, 1):
                q = low[(low[:, 1] < mid) == bool(fr)]; F[fr] = q[:, 1].mean(); CX[fr] = (q[:, 0].min() + q[:, 0].max()) / 2
                for sd in (0, 1): k = q[(q[:, 0] > CX[fr]) == bool(sd)]; FQ[fr, sd] = k[:, 1].mean() if len(k) else F[fr]
            print('  feet front', round(float(F[1]), 3), 'back', round(float(F[0]), 3), 'tall', round(float(H), 3), 'long', round(float(np.ptp(P[:, 1])), 3)); ph = {(0, 0): 0, (1, 0): .25, (0, 1): .5, (1, 1): .75}; A = math.radians(C('swing', 17))
            def step(t, nod=0.):
                def fn(P):
                    Q = P.copy()
                    for (fr, sd), p in ph.items():
                        leg = ((P[:, 1] < mid) == bool(fr)) & ((P[:, 0] > CX[fr]) == bool(sd)); fy_ = FQ[fr, sd]; w = 1 - st(hips * .72, hips * 1.12, P[:, 2]); near_ = 1 - st(.17, .30, np.abs(P[:, 1] - fy_) / H); w = w * near_ * leg; a = 2 * math.pi * (t + p); th = A * math.sin(a); kn = math.radians(C('knee', 38)) * max(0, math.cos(a)) * (1 if fr else -1) * -1
                        kz = hips * .52; wk = (1 - st(kz * .8, kz * 1.15, P[:, 2])) * w; y, z = P[:, 1] - fy_, P[:, 2] - kz; y1, z1 = y * np.cos(kn * wk) - z * np.sin(kn * wk), y * np.sin(kn * wk) + z * np.cos(kn * wk); y2, z2 = y1, z1 + kz - hips; ya, za = y2 * np.cos(th * w) - z2 * np.sin(th * w), y2 * np.sin(th * w) + z2 * np.cos(th * w); Q[leg, 1] = (ya + fy_)[leg]; Q[leg, 2] = (za + hips)[leg]
                    hw = st(0, 1, (F[1] - .02 * H - P[:, 1]) / (.38 * H)) * st(hips * .8, hips * 1.2, P[:, 2]); th = nod * hw; py, pz = F[1], hips * 1.25; y, z = Q[:, 1] - py, Q[:, 2] - pz; Q[:, 1] = y * np.cos(th) - z * np.sin(th) + py; Q[:, 2] = y * np.sin(th) + z * np.cos(th) + pz
                    if t is not None: Q[:, 2] -= Q[:, 2].min()
                    return Q
                return fn
            if C('sit'):   # lying down with the legs folded under, as cows rest in the middle of a road
                bel = P[(P[:, 1] > F[1] + .18 * H) & (P[:, 1] < F[0] - .18 * H) & (np.abs(P[:, 0]) < .12 * H)][:, 2]; bel = np.percentile(bel, 4) if len(bel) else hips * .8; sink = .13 * H; drop = bel - .015 + sink
                def rest(nod, puff):
                    def fn(P):
                        Q = P.copy()
                        for (fr, sd), _ in ph.items():
                            leg = ((P[:, 1] < mid) == bool(fr)) & ((P[:, 0] > CX[fr]) == bool(sd)); fy_ = FQ[fr, sd]; near_ = 1 - st(.17, .30, np.abs(P[:, 1] - fy_) / H); top_ = drop + (.075 if fr else .06) * H; w = (1 - st(top_ - .07 * H, top_ + .05 * H, P[:, 2])) * near_ * leg; kz = hips * (.52 if fr else .5)
                            th = math.radians(-84 if fr else -86) * w; kn = math.radians(166 if fr else -4) * (1 - st(kz * .82, kz * 1.12, P[:, 2])) * w; y, z = P[:, 1] - fy_, P[:, 2] - kz; y1, z1 = y * np.cos(kn) - z * np.sin(kn), y * np.sin(kn) + z * np.cos(kn); z2 = z1 + kz - top_
                            ya, za = y1 * np.cos(th) - z2 * np.sin(th), y1 * np.sin(th) + z2 * np.cos(th); out_ = (1 if sd else -1) * (.05 if fr else .13) * H * w; Q[leg, 1] = (ya + fy_)[leg]; Q[leg, 2] = (za + top_)[leg]; Q[leg, 0] += out_[leg]
                        hw = st(0, 1, (F[1] - .02 * H - P[:, 1]) / (.38 * H)) * st(hips * .8, hips * 1.2, P[:, 2]); th = nod * hw; py, pz = F[1], hips * 1.25; y, z = Q[:, 1] - py, Q[:, 2] - pz; Q[:, 1] = y * np.cos(th) - z * np.sin(th) + py; Q[:, 2] = y * np.sin(th) + z * np.cos(th) + pz
                        Q[:, 2] -= drop; belly = (1 - st(.0, .34 * H, Q[:, 2])) * (np.abs(Q[:, 1] - (F[0] + F[1]) / 2) < .45 * H); Q[:, 0] *= 1 + (.13 + puff) * belly; lo_ = Q[:, 2] < .02; Q[lo_, 2] = .004 + .016 * np.exp((Q[lo_, 2] - .02) * 6); return Q
                    return fn
                for i, (n_, p_) in enumerate(((8, 0), (10.5, .03), (7, .012))): put(f'sit{i}', rest(math.radians(n_), p_))
            put('stand0', lambda P: P); [put(f'walk{i}', step(i / 8, math.radians(2.5) * math.sin(4 * math.pi * i / 8))) for i in range(8)]
            if C('graze'):
                keepA = A; g = math.radians(C('graze'))
                for i, k in enumerate((.55, 1, .93)): A = 0.; kn0 = CFG.get('knee'); CFG['knee'] = 0; put(f'eat{i}', step(0, g * k)); CFG['knee'] = kn0 or 38
                A = keepA
    finish(LODS, dict(wheels=[], marks=[], wheelsFrom='', label=C('label', ID), stride=C('stride', 1.0)), C('atlas', 1024))
{'person': person, 'animal': animal}.get(C('kind'), rigid)()
