"""Prep for convert.py: the downloaded white Bolero as a Ghee Town police jeep. Its one picture is painted over through the shape of the car, so the bands and letters lie on the doors
and not in the texture's own layout. Front is -Y. Adds beacon, loudspeaker, number plates and a cover for the spare wheel."""
import subprocess, tempfile
_tools = os.path.dirname(os.path.abspath(__file__)); _png = os.path.join(tempfile.mkdtemp(), 'livery.png'); subprocess.run(['osascript', '-l', 'JavaScript', os.path.join(_tools, 'bolero.js'), _png], check=True)
def _px(im): a = np.empty(im.size[0] * im.size[1] * 4, np.float32); im.pixels.foreach_get(a); return a.reshape(im.size[1], im.size[0], 4)
SHEET = _px(bpy.data.images.load(_png)); _base = bpy.data.images.load(find_src('bolero/textures', 'basecolor.png')); TEX = _px(_base).copy(); N = TEX.shape[0]
_ao = _px(bpy.data.images.load(find_src('bolero/textures', 'occlusion_map.jpg')))[..., 0]; _k = N // _ao.shape[0]; TEX[..., :3] = np.clip(TEX[..., :3] * 1.05, 0, 1)
for o in list(bpy.data.objects):
    if o.name in ('Rim5', 'Tyre', 'BFootrest'): bpy.data.objects.remove(o)

def tris(o):
    me = o.data; me.calc_loop_triangles(); n = len(me.loop_triangles); L = np.empty(n * 3, np.int32); me.loop_triangles.foreach_get('loops', L); V = np.empty(n * 3, np.int32); me.loop_triangles.foreach_get('vertices', V); c = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', c); M = np.array(o.matrix_world); P = c.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
    u = np.empty(len(me.loops) * 2, np.float32); me.uv_layers.active.uv.foreach_get('vector', u); P = P[V].reshape(-1, 3, 3); q = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); return P, u.reshape(-1, 2)[L].reshape(-1, 3, 2), q / np.maximum(np.linalg.norm(q, axis=1, keepdims=True), 1e-9)
def paint(o, pick, to):
    """Lays part of the sheet over the faces picked. to: places on the car -> dots on the sheet."""
    P, U, Nn = tris(o); done = 0
    for i in np.nonzero(pick(P.mean(1), Nn))[0]:
        t = U[i] * N; lo = np.maximum(np.floor(t.min(0)).astype(int) - 2, 0); hi = np.minimum(np.ceil(t.max(0)).astype(int) + 2, N); d = (t[1, 0] - t[0, 0]) * (t[2, 1] - t[0, 1]) - (t[2, 0] - t[0, 0]) * (t[1, 1] - t[0, 1])
        if abs(d) < 1e-6 or (hi <= lo).any(): continue
        x, y = np.meshgrid(np.arange(lo[0], hi[0]) + .5, np.arange(lo[1], hi[1]) + .5); b = ((x - t[0, 0]) * (t[2, 1] - t[0, 1]) - (t[2, 0] - t[0, 0]) * (y - t[0, 1])) / d; c = ((t[1, 0] - t[0, 0]) * (y - t[0, 1]) - (x - t[0, 0]) * (t[1, 1] - t[0, 1])) / d; e = 1.5 * max(np.linalg.norm(t[1] - t[0]), np.linalg.norm(t[2] - t[0]), np.linalg.norm(t[2] - t[1])) / abs(d)
        m = (b > -e) & (c > -e) & (b + c < 1 + e)
        if not m.any(): continue
        b, c = b[m][:, None], c[m][:, None]; p = P[i, 0] * (1 - b - c) + P[i, 1] * b + P[i, 2] * c; sx, sy, ok = to(p); sx, sy = sx - .5, sy - .5; x0 = np.clip(np.floor(sx).astype(int), 0, SHEET.shape[1] - 2); y0 = np.clip(np.floor(sy).astype(int), 0, SHEET.shape[0] - 2); fx, fy = np.clip(sx - x0, 0, 1)[:, None], np.clip(sy - y0, 0, 1)[:, None]
        s = (SHEET[y0, x0] * (1 - fx) + SHEET[y0, x0 + 1] * fx) * (1 - fy) + (SHEET[y0 + 1, x0] * (1 - fx) + SHEET[y0 + 1, x0 + 1] * fx) * fy; a = s[:, 3:] * ok[:, None]; X, Y = (x[m] - .5).astype(int), (y[m] - .5).astype(int); TEX[Y, X, :3] = TEX[Y, X, :3] * (1 - a) + s[:, :3] * a; done += 1
    print('  painted', o.name, done, 'faces')
def panel(x, y, w, h, cx, cy, W_, H_, ax, ay, sign=1):   # a flat panel: its place on the sheet, its middle and size on the car, and which axes run right and up
    return lambda p: (x + ((p[:, ax] - cx) * sign / W_ + .5) * w, y + ((p[:, ay] - cy) / H_ + .5) * h, (abs(p[:, ax] - cx) < W_ / 2) & (abs(p[:, ay] - cy) < H_ / 2))
body, bump = bpy.data.objects['CarBody'], bpy.data.objects['Bumpers']
side = lambda s: (lambda c, n: (n[:, 0] * s > .45) & (c[:, 0] * s > .55) & (c[:, 2] > .4) & (c[:, 2] < 1.4))
paint(body, side(-1), lambda p: ((1.8 - p[:, 1]) * 600, 1536 + (p[:, 2] - .45) * 600, (p[:, 2] > .505) & (p[:, 2] < 1.11) & (p[:, 1] > -1.99) & (p[:, 1] < 1.79)))
paint(body, side(1), lambda p: ((p[:, 1] + 2) * 600, 1024 + (p[:, 2] - .45) * 600, (p[:, 2] > .505) & (p[:, 2] < 1.11) & (p[:, 1] > -1.99) & (p[:, 1] < 1.79)))
# the maker's lettering behind the back windows goes under plain paint
_c = TEX[::4, ::4, :3].reshape(-1, 3); SHEET[-40:, -40:, :3] = np.median(_c[_c.min(1) > .7], axis=0); SHEET[-40:, -40:, 3] = 1; print('  plain paint', SHEET[-1, -1])
for s_ in (-1, 1): paint(body, side(s_), lambda p: (np.full(len(p), SHEET.shape[1] - 20.), np.full(len(p), SHEET.shape[0] - 20.), (p[:, 2] > 1.10) & (p[:, 2] < 1.185) & (p[:, 1] > 1.275) & (p[:, 1] < 1.531)))
paint(body, lambda c, n: (n[:, 1] > .3) & (c[:, 2] > 1.6), panel(0, 910, 480, 100, 0, 1.776, .40, .083, 0, 2, -1))
paint(body, lambda c, n: (n[:, 2] > .6) & (c[:, 1] < -.95) & (c[:, 2] > .9), panel(520, 890, 480, 120, 0, -1.44, .60, .18, 0, 1))
paint(body, lambda c, n: (n[:, 1] < -.2) & (c[:, 2] > 1.2) & (c[:, 1] < .1), panel(1040, 910, 1080, 100, 0, 1.625, 1.50, .135, 0, 2))

# the underside does not need its big black part of the picture: that room takes the new pieces
R0, R1 = np.array((760 / 1024, 1 - 620 / 1024)), np.array((930 / 1024, 1 - 20 / 1024))
for o in [o for o in bpy.data.objects if o.type == 'MESH']:
    me = o.data; ul = me.uv_layers.active.uv; n = 0
    for f in me.polygons:
        q = np.array([ul[i].vector for i in f.loop_indices])
        if ((q.max(0) > R0) & (q.min(0) < R1)).all():
            n += 1
            for i in f.loop_indices: ul[i].vector = (.80, .30)
    if n: print('  freed', o.name, n)
def stamp(px, py, w, h, src):   # dots counted from the lower left corner of that room
    x, y = int(R0[0] * N) + px, int(R0[1] * N) + py
    if isinstance(src, tuple) and len(src) == 3: TEX[y:y + h, x:x + w, :3] = src
    else: sx, sy, sw, sh = src; ix = np.clip((sx + (np.arange(w) + .5) / w * sw).astype(int), 0, SHEET.shape[1] - 1); iy = np.clip((sy + (np.arange(h) + .5) / h * sh).astype(int), 0, SHEET.shape[0] - 1); TEX[y:y + h, x:x + w, :3] = SHEET[iy][:, ix, :3]
    return (x + 3) / N, (y + 3) / N, (x + w - 3) / N, (y + h - 3) / N
COVER = stamp(10, 10, 640, 640, (0, 0, 640, 640)); PLATE = stamp(10, 670, 640, 160, (700, 744, 640, 160)); BADGE = stamp(10, 850, 640, 104, (0, 776, 640, 104))
SW = {k: stamp(10 + i * 90, 980, 80, 80, c) for i, (k, c) in enumerate(dict(red=(.80, .035, .02), black=(.05, .05, .055), steel=(.50, .51, .53), white=(.86, .855, .83), grey=(.62, .61, .57), gum=(.10, .10, .10)).items())}
stamp(560, 980, 90, 80, (.03, .03, .03)); TEX[int(.30 * N) - 6:int(.30 * N) + 6, int(.80 * N) - 6:int(.80 * N) + 6, :3] = (.03, .03, .03)

def add(name, vs, fs, uvs, m=None):
    me = bpy.data.meshes.new(name); me.from_pydata(vs, [], fs); ul = me.uv_layers.new(name='UVChannel_1').uv
    for f in me.polygons:
        for k, i in enumerate(f.loop_indices): ul[i].vector = uvs(f.index, k, me.vertices[me.loops[i].vertex_index].co)
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free(); return o
mid = lambda k: ((SW[k][0] + SW[k][2]) / 2, (SW[k][1] + SW[k][3]) / 2)
def lathe(name, at, axis, prof, colour, n=20, face=None):
    """prof: (radius, height along the axis, ...)."""
    ax = Vector(axis).normalized(); a = ax.orthogonal().normalized() if abs(ax.z) < .9 else Vector((1, 0, 0)); b = ax.cross(a); vs, fs = [], []
    for r, h in prof: vs += [Vector(at) + ax * h + (a * math.cos(2 * math.pi * i / n) + b * math.sin(2 * math.pi * i / n)) * r for i in range(n)]
    for j in range(len(prof) - 1): fs += [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for i in range(n)]
    fs += [tuple(range(n)), tuple(range((len(prof) - 1) * n, len(prof) * n))]; return add(name, vs, fs, face or (lambda f, k, co: mid(colour)))
def box(name, lo, hi, colour):
    v = [(x, y, z) for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])]; return add(name, v, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)], lambda f, k, co: mid(colour))
def sign(name, cx, y, cz, w, h, r, back):   # a thin plate that looks forward or back
    s = -1 if back else 1; d = .012 * (1 if back else -1); v = [(cx - s * w / 2, y, cz - h / 2), (cx + s * w / 2, y, cz - h / 2), (cx + s * w / 2, y, cz + h / 2), (cx - s * w / 2, y, cz + h / 2)]; v += [(a, y - d, c) for a, _, c in v]
    return add(name, v, [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], lambda f, k, co: ((r[0], r[1]), (r[2], r[1]), (r[2], r[3]), (r[0], r[3]))[k] if f == 0 else mid('black'))
lo_, hi_ = -.135, 1.15   # spare wheel in its hard white cover
lathe('Cover', (lo_, 0, hi_), (0, 1, 0), [(.375, 1.72), (.392, 1.76), (.392, 1.99), (.372, 2.035), (.30, 2.05)], 'white', 40, lambda f, k, co: (COVER[0] + (-(co.x - lo_) / .80 + .5) * (COVER[2] - COVER[0]), COVER[1] + ((co.z - hi_) / .80 + .5) * (COVER[3] - COVER[1])) if 120 <= f < 160 or f == 161 else mid('white'))
sign('PlateF', 0, -2.262, .60, .46, .115, PLATE, False); sign('PlateB', .0, 1.885, .545, .44, .11, PLATE, True); sign('BadgeB', .60, 1.852, .545, .42, .085, BADGE, True)
# on the roof: a bar on feet, the red beacon on its right, the loudspeaker on its left, an aerial at the back
T = 1.815; Y = -.28
box('Bar', (-.60, Y - .022, T + .035), (.60, Y + .022, T + .062), 'steel'); [box('Foot%d' % s, (s * .56 - .03, Y - .04, T - .05), (s * .56 + .03, Y + .04, T + .04), 'black') for s in (-1, 1)]
lathe('Base', (.12, Y, T + .062), (0, 0, 1), [(.092, 0), (.092, .035), (.080, .045)], 'black'); lathe('Dome', (.12, Y, T + .107), (0, 0, 1), [(.080, 0), (.080, .075), (.072, .115), (.048, .142), (.012, .150)], 'red')
lathe('Horn', (-.16, Y + .02, T + .155), (-.35, -1, .04), [(.045, -.17), (.055, -.15), (.055, -.05), (.045, -.03), (.055, .03), (.085, .10), (.125, .155), (.128, .165)], 'grey'); lathe('Throat', (-.16, Y + .02, T + .155), (-.35, -1, .04), [(.112, .1655), (.03, .1668)], 'gum'); box('Stay', (-.18, Y - .015, T + .05), (-.14, Y + .025, T + .11), 'steel')
lathe('Aerial', (.52, 1.05, T - .02), (.05, .12, 1), [(.012, 0), (.012, .05), (.004, .06), (.003, .62)], 'black', 6)

M2 = N // 2; TEX = TEX.reshape(M2, 2, M2, 2, 4).mean((1, 3)); _q = _ao[:_ao.shape[0] // M2 * M2, :_ao.shape[1] // M2 * M2]; _s = _q.shape[0] // M2
if _s >= 1: _q = _q.reshape(M2, _s, M2, _s).mean((1, 3)); _r = np.ones((M2, M2), np.float32); x_, y_ = int(R0[0] * M2) - 2, int(R0[1] * M2) - 2; _r = .45 + .55 * _q; _r[y_:, x_:int(R1[0] * M2) + 2] = 1; TEX[..., :3] *= _r[..., None]
IMGOUT = bpy.data.images.new('PoliceJeep', M2, M2, alpha=True); IMGOUT.colorspace_settings.name = 'Non-Color'; TEX[..., 3] = 1; IMGOUT.pixels.foreach_set(TEX.astype(np.float32).ravel()); IMGOUT.filepath_raw = _png.replace('livery', 'jeep'); IMGOUT.file_format = 'PNG'; IMGOUT.save(); IMGOUT = bpy.data.images.load(IMGOUT.filepath_raw)
def _mat(n):
    m = bpy.data.materials.new(n); m.use_nodes = True; t = m.node_tree.nodes.new('ShaderNodeTexImage'); t.image = IMGOUT; m.node_tree.links.new(t.outputs[0], m.node_tree.nodes['Principled BSDF'].inputs['Base Color']); return m
_paint, _rubber = _mat('Livery'), _mat('Rubber')
for o in [o for o in bpy.data.objects if o.type == 'MESH']: o.data.materials.clear(); o.data.materials.append(_rubber if re.search('^(Tyre|Rim|Flaps|Dark|footrest|Horn|Bar|Foot|Base)', o.name) else _paint)
del SHEET, _ao; bpy.context.view_layer.update()
