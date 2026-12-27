"""Street trees from the scans in ../models/polyhaven, light enough for a game, and a coconut palm grown here.
Run: blender -b --factory-startup -P Tools/trees.py [-- TreeA TreeB Mango Palm]
Real sprigs of each scan are photographed on a clear ground; the crown is built from a few hundred of those pictures, placed where the scan has its leaves. Writes ModelData/<id>."""
import bpy, bmesh, os, sys, json, math, struct, tempfile, numpy as np
from mathutils import Vector, Matrix
HERE = os.path.dirname(os.path.abspath(__file__)); SRC = os.path.join(HERE, '../../models/polyhaven'); OUT = os.path.join(HERE, '../ModelData'); TMP = tempfile.mkdtemp()
TREES = dict(TreeA=dict(src='tree_small_02', tall=7.0, cards=330, size=1.32, trunk=2300, tint=(1.42, 1.42, 1.12)), TreeB=dict(src='jacaranda_tree', tall=9.0, cards=430, size=1.30, trunk=2600, tint=(1.55, 1.5, 1.2)), Mango=dict(src='island_tree_01', tall=6.6, cards=320, size=1.34, trunk=2300, tint=(1.3, 1.36, 1.1)))
def load(n):
    j = json.load(open(f'{SRC}/{n}/{n}.gltf')); b = open(f'{SRC}/{n}/{j["buffers"][0]["uri"]}', 'rb').read(); out = {}
    def acc(i): a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; t = {5126: '<f4', 5125: '<u4', 5123: '<u2'}[a['componentType']]; k = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}[a['type']]; return np.frombuffer(b, t, a['count'] * k, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, k)
    for p in j['meshes'][0]['primitives']: at = p['attributes']; nm = j['materials'][p['material']]['name']; key = 'leaves' if 'leaves' in nm else 'branches' if 'branches' in nm else 'trunk'; tex = j['materials'][p['material']]['pbrMetallicRoughness']['baseColorTexture']['index']; out[key] = (acc(at['POSITION']).astype('f4'), acc(at['TEXCOORD_0']).astype('f4'), acc(p['indices']).reshape(-1, 3).astype('i4'), f'{SRC}/{n}/' + j['images'][j['textures'][tex]['source']]['uri'])
    return out
def fresh(): bpy.ops.wm.read_factory_settings(use_empty=True); return bpy.context.scene
def mesh(name, p, uv, t, zup=True):   # glTF is y up: turn it for Blender
    q = np.stack([p[:, 0], -p[:, 2], p[:, 1]], 1) if zup else p; me = bpy.data.meshes.new(name); used, inv = np.unique(t.ravel(), return_inverse=True); me.vertices.add(len(used)); me.vertices.foreach_set('co', q[used].ravel()); n = len(t); me.loops.add(n * 3); me.loops.foreach_set('vertex_index', inv.astype('i4').ravel()); me.polygons.add(n); me.polygons.foreach_set('loop_start', np.arange(0, n * 3, 3)); me.update(calc_edges=True); ul = me.uv_layers.new(name='UVMap'); u = uv[t.ravel()].copy(); u[:, 1] = 1 - u[:, 1]; ul.data.foreach_set('uv', u.ravel()); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o
def shade(o, img, leaf, gain=1.):
    m = bpy.data.materials.new(o.name); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); N = nt.nodes.new; L = nt.links.new; tx = N('ShaderNodeTexImage'); tx.image = bpy.data.images.load(img); em = N('ShaderNodeEmission'); ao = N('ShaderNodeAmbientOcclusion'); ao.inputs['Distance'].default_value = .5; ao.samples = 4; mu = N('ShaderNodeMath'); mu.operation = 'MULTIPLY_ADD'; mu.inputs[1].default_value = .62 * gain; mu.inputs[2].default_value = .42 * gain; L(ao.outputs['AO'], mu.inputs[0]); L(tx.outputs[0], em.inputs[0]); L(mu.outputs[0], em.inputs[1]); out = N('ShaderNodeOutputMaterial')
    if leaf: tr = N('ShaderNodeBsdfTransparent'); mx = N('ShaderNodeMixShader'); L(tx.outputs[1], mx.inputs[0]); L(tr.outputs[0], mx.inputs[1]); L(em.outputs[0], mx.inputs[2]); L(mx.outputs[0], out.inputs[0])
    else: L(em.outputs[0], out.inputs[0])
    o.data.materials.append(m)
def snap(path, at, size, turn, px=512):
    s = bpy.context.scene; c = bpy.data.cameras.new('c'); c.type = 'ORTHO'; c.ortho_scale = size; c.clip_end = 100; o = bpy.data.objects.new('c', c); s.collection.objects.link(o); d = Vector((math.sin(turn), -math.cos(turn), .25)).normalized(); o.location = Vector(at) + d * 30; o.rotation_euler = d.to_track_quat('Z', 'Y').to_euler(); s.camera = o; r = s.render; r.engine = 'CYCLES'; s.cycles.samples = 24; s.cycles.use_denoising = False; s.cycles.transparent_max_bounces = 24; r.film_transparent = True; s.view_settings.view_transform = 'Standard'; r.resolution_x = r.resolution_y = px; r.image_settings.file_format = 'PNG'; r.image_settings.color_mode = 'RGBA'; r.filepath = path; bpy.ops.render.render(write_still=True); bpy.data.objects.remove(o)
def pixels(path, w=None, h=None):
    im = bpy.data.images.load(path); im.colorspace_settings.name = 'Non-Color'
    if w: im.scale(w, h)
    w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(h, w, 4)
def bleed(a):   # colour runs on under the see-through parts, or the edges get a pale rim
    c, m = a[..., :3] * a[..., 3:], a[..., 3].copy(); lv = [(c, m)]
    while min(lv[-1][1].shape) > 2: c, m = lv[-1]; f = lambda q: (q[::2, ::2] + q[1::2, ::2] + q[::2, 1::2] + q[1::2, 1::2]) / 4; lv.append((f(c), f(m)))
    o = lv[-1][0] / np.maximum(lv[-1][1], 1e-4)[..., None]
    for c, m in lv[-2::-1]: up = o.repeat(2, 0).repeat(2, 1); o = np.where(m[..., None] > .02, c / np.maximum(m, 1e-4)[..., None], up)
    return np.concatenate([o, a[..., 3:]], -1)
def write(id, atlas, lods):
    d = f'{OUT}/{id}'; os.makedirs(d, exist_ok=True); h, w = atlas.shape[:2]; im = bpy.data.images.new('o', w, h, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'STRAIGHT'; im.pixels.foreach_set(np.clip(atlas, 0, 1).astype('f4').ravel()); im.filepath_raw = d + '/colour.png'; im.file_format = 'PNG'; im.save(); js = []
    with open(d + '/model.bin', 'wb') as f:
        for n, (p, nn, uv, t) in lods.items():
            for a in (p, nn, uv): f.write(np.asarray(a, '<f4').tobytes())
            f.write(np.asarray(t, '<i4').tobytes()); js.append(dict(name=n, verts=len(p), subs=['Leaf'], tris=[len(t)], skinned=False, min=[float(x) for x in p.min(0)], max=[float(x) for x in p.max(0)]))
    json.dump(dict(id=id, kind='prop', wheels=[], label=id, paint=[1., 1., 1.], meshes=js, normal=False), open(d + '/model.json', 'w'), indent=1); print('TREE', id, [(n, len(v[3])) for n, v in lods.items()], lods['lod0'][0].min(0).round(2), lods['lod0'][0].max(0).round(2))
class Bag:
    def __init__(s): s.p, s.n, s.u, s.t = [], [], [], []; s.k = 0
    def add(s, p, n, u, t): s.p.append(np.asarray(p, float)); s.n.append(np.asarray(n, float)); s.u.append(np.asarray(u, float)); s.t.append(np.asarray(t, int) + s.k); s.k += len(p)
    def out(s): return tuple(np.concatenate(q) for q in (s.p, s.n, s.u, s.t))
unity = lambda p: np.stack([-p[:, 0], p[:, 1], p[:, 2]], 1) if len(p) else p   # glTF to Unity: mirror x
def flip(t): return t[:, ::-1]
def bark(o, budget, box):
    """The trunk with fewer faces; its picture goes into a corner of the sheet."""
    bpy.context.view_layer.objects.active = o; o.select_set(True); bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0005); bm.to_mesh(o.data); bm.free(); d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, budget / len(o.data.polygons)); d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d'); bpy.ops.object.shade_smooth(); me = o.data; me.calc_loop_triangles(); L = np.empty(len(me.loop_triangles) * 3, 'i4'); me.loop_triangles.foreach_get('loops', L); V = np.empty(len(me.loops), 'i4'); me.loops.foreach_get('vertex_index', V); co = np.empty(len(me.vertices) * 3, 'f4'); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3); nn = np.empty(len(me.loops) * 3, 'f4'); me.corner_normals.foreach_get('vector', nn); nn = nn.reshape(-1, 3); uv = np.empty(len(me.loops) * 2, 'f4'); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2) % 1.0001
    B = lambda q: np.stack([q[:, 0], q[:, 2], -q[:, 1]], 1); p, n, u = B(co[V[L]]), B(nn[L]), uv[L]; x, y, w, h = box; u = np.stack([x + (.004 + u[:, 0] * .992) * w, y + (.004 + u[:, 1] * .992) * h], 1); key = np.round(np.concatenate([p * 2e3, n * 40, u * 4e3], 1)).astype('i8'); _, i, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); return p[i], n[i], u[i], inv.reshape(-1, 3)
def tree(id, c):
    g = load(c['src']); lp, lu, lt, limg = g['leaves']; rng = np.random.default_rng(5); mid = lp[lt].mean(1); tall = max(v[0][:, 1].max() for v in g.values()); K = c['tall'] / tall
    # cells with leaves in them, as many as there will be sprigs
    lo, hi = .05 * tall, .5 * tall
    for _ in range(18): s = (lo + hi) / 2; cell, inv, cnt = np.unique(np.floor(mid / s).astype(int), axis=0, return_inverse=True, return_counts=True); lo, hi = (s, hi) if (cnt > len(mid) / len(cnt) * .22).sum() > c['cards'] else (lo, s)
    inv = inv.ravel(); ok = np.nonzero(cnt > len(mid) / len(cnt) * .22)[0]; ctr = np.stack([np.bincount(inv, mid[:, a], len(cnt)) / cnt for a in range(3)], 1); print(id, 'cells', len(ok), 'of', round(s * K, 2), 'm')
    # photograph four well-filled ones, leaves with their twigs
    full = ok[np.argsort(-cnt[ok])][:60]; pick = full[rng.permutation(len(full))[:4]]; pics = []; R = s * .82
    for k, q in enumerate(pick):
        fresh(); at = ctr[q]; near = np.linalg.norm(mid - at, axis=1) < R; o = mesh('leaf', lp, lu, lt[near]); shade(o, limg, True)
        if 'branches' in g: bp, bu, bt, bi = g['branches']; b = np.linalg.norm(bp[bt].mean(1) - at, axis=1) < R; 
        if 'branches' in g and b.any(): shade(mesh('twig', bp, bu, bt[b]), bi, False)
        snap(f'{TMP}/{id}{k}.png', (at[0], -at[2], at[1]), R * 2.06, k * 1.4); pics.append(bleed(pixels(f'{TMP}/{id}{k}.png')))
    fresh(); atlas = np.zeros((1024, 2048, 4), 'f4'); atlas[..., :3] = .3; atlas[..., 3] = 1; atlas[:, :1024, :3] = pixels(g['trunk'][3], 1024, 1024)[..., :3]
    for k, a in enumerate(pics): y, x = k // 2 * 512, 1024 + k % 2 * 512; a = a.copy(); a[..., :3] = np.clip(a[..., :3] * c['tint'], 0, 1); a[..., 3] = np.clip((a[..., 3] - .12) * 1.35, 0, 1); e = np.minimum(np.minimum(np.arange(512), 511 - np.arange(512))[None], np.minimum(np.arange(512), 511 - np.arange(512))[:, None]); a[..., 3] *= e > 3; atlas[y:y + 512, x:x + 512] = a
    tp, tu, tt, _ = g['trunk']; parts = [mesh('trunk', tp, tu, tt)]; tr = bark(parts[0], c['trunk'], (0, 0, .5, 1)); fresh(); lite = bark(mesh('trunk', tp, tu, tt), c['trunk'] // 5, (0, 0, .5, 1)); heart = ctr[ok].mean(0); lods = {}
    for n, share, big, wood in (('lod0', 1, 1, tr), ('lod1', .36, 1.62, lite)):
        B = Bag(); B.add(unity(wood[0] * K), unity(wood[1]), wood[2], flip(wood[3])); use = ok if share == 1 else ok[rng.permutation(len(ok))[:int(len(ok) * share)]]
        for q in use:
            at = ctr[q]; away = (at - heart) / np.array([1, .8, 1]); away /= max(np.linalg.norm(away), 1e-4)
            for j in range(2 if share == 1 else 1):
                r = R * c['size'] * big * rng.uniform(.82, 1.12); a = rng.uniform(0, math.pi * 2); z = np.array([math.cos(a), rng.uniform(-.35, .55), math.sin(a)]); z = z + away * .5; z /= np.linalg.norm(z); x = np.cross([0, 1, 0], z); x /= np.linalg.norm(x); y = np.cross(z, x); tw = rng.uniform(-.7, .7); x, y = x * math.cos(tw) + y * math.sin(tw), y * math.cos(tw) - x * math.sin(tw); o = at + rng.normal(0, s * .16, 3); k = rng.integers(4); u0, v0 = .5 + k % 2 * .25, k // 2 * .5; f = rng.random() < .5
                bend = z * r * .22; P = [o - x * r - y * r - bend, o + x * r - y * r - bend, o + x * r + y * r - bend, o - x * r + y * r - bend, o + bend]; U = [(u0, v0), (u0 + .25, v0), (u0 + .25, v0 + .5), (u0, v0 + .5), (u0 + .125, v0 + .25)]; U = [(2 * u0 + .25 - a_, b_) if f else (a_, b_) for a_, b_ in U]
                P = np.array(P); nn = (P - heart); nn = nn / np.linalg.norm(nn, axis=1, keepdims=True) * .8 + np.array([0, .42, 0]) + z * .12; nn /= np.linalg.norm(nn, axis=1, keepdims=True); B.add(unity(P * K), unity(nn), U, flip(np.array([(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)])))
        lods[n] = B.out()
    write(id, atlas, lods)

def palm():
    """A coconut palm: a leaning ringed trunk, a crown of long feathered leaves that hang at the tips, dry ones below, and nuts."""
    fresh(); rng = np.random.default_rng(8); atlas = np.zeros((1024, 2048, 4), 'f4'); w = pixels(f'{SRC}/bark_brown_02_Diffuse.jpg', 512, 512)[..., :3]; l = w.mean(-1, keepdims=True); Y, X = np.mgrid[0:1024, 0:512] / 512.; ring = .5 + .5 * np.cos(Y * 2 * np.pi * 12 + np.sin(X * 2 * np.pi) * .5); b = np.concatenate([l, l]) * .55 + .2; c = b * np.array([.92, .86, .76]) * (.62 + .42 * ring[..., None] ** .35); atlas[:, :512, :3] = np.clip(c, 0, 1); atlas[:, :512, 3] = 1
    def frond(hh, ww, green, dry):   # one feather, stalk along x at the middle, leaflets on both sides
        a = np.zeros((hh, ww, 4), 'f4'); yy, xx = np.mgrid[0:hh, 0:ww]; a[..., :3] = np.array(green) * .7
        for k in range(150):
            t = k / 150; x0 = ww * (.10 + .88 * t); ln = hh * .485 * (math.sin(math.pi * min(1, .16 + t * .92)) ** .55); side = 1 if k % 2 else -1; sl = .55 + .7 * t + rng.normal(0, .06); n = int(ln); s = np.arange(n) / max(n, 1); x = x0 + s * ln * sl + s * s * ln * .1; y = hh / 2 + side * s * ln; wd = (1 - s) ** .55 * 7.6 * (1 - .35 * t) + .8
            if rng.random() < (.30 if dry else .07): continue
            tone = rng.uniform(.75, 1.2); col = np.array(green) * tone
            for q in range(-9, 10): ix = np.clip((x + q * .9).astype(int), 0, ww - 1); iy = np.clip(y.astype(int), 0, hh - 1); hit = abs(q * .9) < wd; edge = 1 - .35 * (abs(q * .9) / np.maximum(wd, .5)) if True else 1; a[iy[hit], ix[hit], :3] = np.clip(col * edge[hit][:, None] * (.8 + .3 * s[hit][:, None]), 0, 1); a[iy[hit], ix[hit], 3] = 1
        st = np.abs(yy - hh / 2) < 5.5 * (1 - xx / ww * .75); a[st, :3] = np.array((.46, .44, .22) if not dry else (.42, .32, .2)); a[st, 3] = 1; return bleed(a)
    atlas[512:, 512:2048 - 512] = frond(512, 1024, (.30, .42, .13), False); atlas[:512, 512:2048 - 512] = frond(512, 1024, (.42, .32, .17), True); atlas[:512, 1536:, :3] = np.array((.30, .33, .12)) * (.8 + .4 * rng.random((512, 512, 1))); atlas[:512, 1536:, 3] = 1; lods = {}
    axis = lambda t: np.array([1.35 * t ** 1.9, 8.6 * t, .35 * math.sin(t * 2.4)])
    for n, sides, rows, count, seg in (('lod0', 9, 12, 25, 9), ('lod1', 5, 4, 15, 4)):
        rng = np.random.default_rng(8); B = Bag(); P, NN, U, T = [], [], [], []
        for i in range(rows + 1):
            t = i / rows; o = axis(t); r = .155 * (1 - .42 * t) + .10 * math.exp(-t * 22)
            for k in range(sides + 1): a = k / sides * 2 * math.pi; d = np.array([math.cos(a), 0, math.sin(a)]); P.append(o + d * r); NN.append(d); U.append((k / sides * .25 * .98 + .002, (t * 4) % 1.0001 if rows < 4 else t))
            if i: b0 = (i - 1) * (sides + 1); T += [q for k in range(sides) for q in ((b0 + k, b0 + k + sides + 1, b0 + k + 1), (b0 + k + 1, b0 + k + sides + 1, b0 + k + sides + 2))]
        B.add(P, NN, U, T); top = axis(1)
        for k in range(count):
            dry = k >= count * .84; az = k * 2.39996 + rng.normal(0, .12); lift = rng.uniform(-.9, -.55) if dry else 1.25 - 1.55 * (k / count) + rng.normal(0, .08); ln = rng.uniform(2.9, 3.7) * (.8 if dry else 1); droop = rng.uniform(1.15, 1.6) if not dry else .7; p = top + np.array([0, .02 + .12 * (1 - k / count), 0]); el = lift; h = np.array([math.cos(az), 0, math.sin(az)]); sd = np.array([-math.sin(az), 0, math.cos(az)]); P, NN, U, T = [], [], [], []; v0, v1 = (.0, .5) if dry else (.5, 1.)
            for i in range(seg + 1):
                t = i / seg; d = h * math.cos(el) + np.array([0, math.sin(el), 0]); up = np.cross(sd, d); up = up if up[1] > 0 else -up; wd = .62 * (.35 + .65 * math.sin(math.pi * min(1, .15 + t * .8))); sag = .30 + .35 * t
                for s, v in ((-1, v0), (0, (v0 + v1) / 2), (1, v1)): P.append(p + sd * s * wd - (up * wd * sag if s else 0)); q = up + sd * s * .45 + np.array([0, .3, 0]); NN.append(q / np.linalg.norm(q)); U.append((.25 + (.01 + t * .98) * .5, v0 + .004 + (v - v0) * .984))
                if i: b0 = (i - 1) * 3; T += [q for j in (0, 1) for q in ((b0 + j, b0 + j + 1, b0 + j + 3), (b0 + j + 1, b0 + j + 4, b0 + j + 3))]
                p = p + d * ln / seg; el -= droop / seg * (.6 + .9 * t)
            B.add(P, NN, U, T)
        for k in range(9 if n == 'lod0' else 0):   # coconuts
            a = k * 2.4; o = top + np.array([math.cos(a) * .2, -.16 - .07 * (k % 3), math.sin(a) * .2]); P, U, T = [], [], []
            for i in range(5):
                for j in range(7): e, f = i / 4 * math.pi, j / 6 * 2 * math.pi; P.append(np.array([math.sin(e) * math.cos(f), math.cos(e) * 1.2, math.sin(e) * math.sin(f)])); U.append((.76 + j * .03, .05 + i * .1))
            for i in range(4):
                for j in range(6): q = i * 7 + j; T += [(q, q + 1, q + 7), (q + 1, q + 8, q + 7)]
            P = np.array(P); B.add(o + P * .115, P, U, T)
        lods[n] = B.out()
    write('Palm', atlas, lods)
want = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else [*TREES, 'Palm']
for i in want: palm() if i == 'Palm' else tree(i, TREES[i])
