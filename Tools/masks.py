"""Makes ModelData/<person>/mask.png: which parts of a person's merged picture are skin, clothes, shoes and hair, so the game can recolour each one.
R skin, G top, B bottom, G and B together shoes, A hair. model.json gets "tones", the mean brightness of the five parts.   blender -b -P Tools/masks.py -- Kurta Saree ..."""
import bpy, json, os, sys, numpy as np
R = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'ModelData'); N = 1024
# models whose clothes need a word of explanation: one = a single garment from shoulder to foot, hem = how far down the top reaches (share of standing height), bare = bare feet or sandals
HINT = dict(Saree=dict(one=1), Kurta=dict(hem=.40, bare=1), Farmer=dict(hem=.46, bare=1), Scan=dict(bare=1, short=1), Police=dict(uniform=1, short=1), Guard=dict(uniform=1), Officer=dict(uniform=1, keep=1),
            LongKurta=dict(hem=.265, bare=1), PinkKurta=dict(hem=.36, bare=1), Neta=dict(hem=.40, bare=1), SouthKurta=dict(hem=.295, bare=1), SouthSaree=dict(one=1, bare=1), ModiA=dict(hem=.36, bare=1, keep=1), ModiB=dict(hem=.36, keep=1), Nawaz=dict(keep=1), Acp=dict(keep=1), Alex=dict(short=1), Jersey=dict(short=1), Dad=dict(short=1))
def load(i):
    m = json.load(open(f'{R}/{i}/model.json')); d = open(f'{R}/{i}/model.bin', 'rb').read(); o = 0
    for q in m['meshes']:
        v = q['verts']; P = np.frombuffer(d, np.float32, v*3, o).reshape(-1, 3); o += v*24; U = np.frombuffer(d, np.float32, v*2, o).reshape(-1, 2); o += v*8; B = np.frombuffer(d, np.int32, v*4, o).reshape(-1, 4); o += v*16; W = np.frombuffer(d, np.float32, v*4, o).reshape(-1, 4); o += v*16; T = {}
        for s, n in zip(q['subs'], q['tris']): T[s] = np.frombuffer(d, np.int32, n*3, o).reshape(-1, 3); o += n*12
        if q['name'] == 'lod0': return m, P, U, B, W, T
def raster(U, T, vals):
    """paints interpolated vertex values into the picture; returns values and coverage"""
    out = np.zeros((N, N, vals.shape[1]), np.float32); cov = np.zeros((N, N), bool); q = U*N-.5; e1, e2 = q[T[:, 1]]-q[T[:, 0]], q[T[:, 2]]-q[T[:, 0]]; dot = np.maximum(np.abs(e1).max(1), np.abs(e2).max(1)) < .6; G = {}
    for t in T[dot]: G.setdefault(tuple(np.floor(U[t[0]]*N/4).astype(int)*4), []).append(vals[t].mean(0))   # whole garments coloured from one dot
    for (x, y), v in G.items(): v = np.array(v); a = v.mean(0); a[1] = 1. if (v[:, 1]+(v[:, 2] > .9)).mean() > .35 else 0.; a[0] = np.median(v[:, 0]); s = (slice(y, y+4), slice(x, x+4)); out[s] = a; cov[s] = True
    raster.dots = len(G); raster.dot = cov.copy() if 'Body' and len(G) else np.zeros((N, N), bool)
    for t in T[~dot]:
        a, b, c = q[t]; x0, y0 = np.floor(np.minimum(np.minimum(a, b), c)-1).astype(int); x1, y1 = np.ceil(np.maximum(np.maximum(a, b), c)+1).astype(int); x0, y0, x1, y1 = max(0, x0), max(0, y0), min(N-1, x1), min(N-1, y1)
        if x1 < x0 or y1 < y0: continue
        X, Y = np.meshgrid(np.arange(x0, x1+1), np.arange(y0, y1+1)); D = (b[0]-a[0])*(c[1]-a[1])-(c[0]-a[0])*(b[1]-a[1])
        if abs(D) < 1e-9: continue
        u = ((X-a[0])*(c[1]-a[1])-(c[0]-a[0])*(Y-a[1]))/D; v = ((b[0]-a[0])*(Y-a[1])-(X-a[0])*(b[1]-a[1]))/D; e = 1.2/np.sqrt(abs(D)); k = (u > -e) & (v > -e) & (u+v < 1+e)
        if not k.any(): continue
        u, v = np.clip(u[k], 0, 1), np.clip(v[k], 0, 1); s = np.maximum(u+v, 1); u, v = u/s, v/s; out[Y[k], X[k]] = vals[t[0]]*(1-u-v)[:, None]+vals[t[1]]*u[:, None]+vals[t[2]]*v[:, None]; cov[Y[k], X[k]] = True
    return out, cov
def blur(a, r):
    for ax in (0, 1):
        c = np.cumsum(np.concatenate([np.repeat(a.take([0], ax), r+1, ax), a, np.repeat(a.take([-1], ax), r, ax)], ax), ax); n = a.shape[ax]; a = (c.take(range(2*r+1, 2*r+1+n), ax)-c.take(range(n), ax))/(2*r+1)
    return a
def run(i):
    m, P, U, B, W, T = load(i); h = HINT.get(i, {}); H = P[:, 1].max(); im = bpy.data.images.load(f'{R}/{i}/colour.png'); im.scale(N, N) if im.size[0] != N else None; px = np.empty(N*N*4, np.float32); im.pixels.foreach_get(px); C = px.reshape(N, N, 4)[..., :3]
    J = np.array(m['joints']).reshape(-1, 3); w = np.zeros((len(P), 13), np.float32); [np.add.at(w, (np.arange(len(P)), B[:, k]), W[:, k]) for k in range(4)]
    head, hand = w[:, 2], np.zeros(len(P)); 
    for u, f in ((3, 4), (5, 6)):   # how far down the forearm: 1 at the wrist and beyond
        e = J[f]; d = np.linalg.norm(P-e, axis=1)/max(np.linalg.norm(J[f]-J[u]), .1); hand = np.maximum(hand, np.where(w[:, f] > .5, d, 0))
    arm = w[:, 3]+w[:, 4]+w[:, 5]+w[:, 6]; vals = np.stack([P[:, 1]/H, head, hand, arm, w[:, 11]+w[:, 12], P[:, 2], w[:, 7:11].sum(1), np.abs(P[:, 0])], 1).astype(np.float32)
    V, cov = raster(U, T['Body'], vals); dot = raster.dot; hv, hc = raster(U, T['Hair'], vals) if 'Hair' in T else (None, np.zeros((N, N), bool)); raster.dot = dot; y, hd, ha, ar, ft, z, leg, ax = [V[..., k] for k in range(8)]
    mx, mn = C.max(-1), C.min(-1); lum = C @ np.array((.3, .59, .11)); sat = (mx-mn)/np.maximum(mx, .02); hue = np.where(mx == C[..., 0], (C[..., 1]-C[..., 2])/np.maximum(mx-mn, .01), 9)   # 0 red, 1 yellow
    warm = (hue > -.05) & (hue < .92) & (sat > .10) & (sat < .82) & (mx > .10)
    chin = J[2][1]/H; face = cov & (hd > .6) & (y > chin+.02) & (y < .955) & (z > np.percentile(P[:, 2][w[:, 2] > .6], 60)); ref = face & warm & (lum > np.percentile(lum[face], 25)); med = np.median(C[ref], 0) if ref.sum() > 200 else np.array((.6, .42, .32)); ml = med @ np.array((.3, .59, .11)); chroma = C/np.maximum(lum, .03)[..., None]; dc = np.linalg.norm(chroma-med/ml, axis=-1)
    skinny = warm & (dc < .42) & (lum > ml*.30) & (lum < ml*2.1); strict = warm & (dc < .26) & (lum > ml*.42) & (lum < ml*1.8)
    skin = cov & ((hd > .5) & (skinny | (y > chin+.015) & (y < .93) & (lum > ml*.42) & warm) | (hd <= .5) & ((ha > .95) & skinny | (ar > .5) & (ha <= .95) & strict | (y > chin-.075) & (ax < .085) & strict | (ha > .97) & warm & (lum > ml*.3) | (y < .30) & strict | (leg > .5) & (y < .42) & strict))
    if h.get('uniform'): skin = cov & ((hd > .5) & (y < chin+.078) & (skinny | warm) | (hd <= .5) & (ha > (.08 if h.get('short') else .45)) & (skinny | (ha > .97) & warm))
    elif h.get('short'): skin |= cov & (ar > .5) & (ha > .2)
    if h.get('keep'): skin[:] = False
    big = blur(skin.astype(np.float32), 12)/np.maximum(blur(cov.astype(np.float32), 12), .05); skin &= ~((ar > .5) & (ha < .1) & (big < .62))   # printed flowers are not skin
    skin |= raster.dot & (dc < .12) & (abs(lum/ml-1) < .3)
    if h.get('one'): skin &= (y > .60) | (ha > .5)
    if not h.get('bare'): skin &= (ft < .5) | (y > .075)
    k = blur(skin.astype(np.float32), 3); skin = cov & ((k > .5) | skin & (k > .3)); hair = hc | cov & (hd > .5) & ~skin & (lum < max(.30, ml*.55)) & (y > chin-.01)
    foot = cov & (ft > .5) & (y < .075) & ~skin; cloth = cov & ~skin & ~hair & ~foot & (hd < .7); torso = cloth & (y > .62) & (y < .78); shin = cloth & (y > .10) & (y < .24)
    a = np.median(C[torso], 0) if torso.sum() > 50 else np.zeros(3); b = np.median(C[shin], 0) if shin.sum() > 50 else a; hip = J[7][1]/H
    if h.get('one'): top = cloth
    elif 'hem' in h: top = cloth & (y > h['hem'])
    elif np.linalg.norm(a-b) > .10: near = np.linalg.norm(C-a, axis=-1) < np.linalg.norm(C-b, axis=-1); s = blur((near & cloth).astype(np.float32), 5)/np.maximum(blur(cloth.astype(np.float32), 5), .01); top = cloth & ((y > hip+.06) | (y > .41) & (s > .5) | (ar > .5) & (y > .40))
    else: top = cloth & ((y > hip+.005) | (ar > .5))
    bottom = cloth & ~top
    if h.get('uniform'): top = bottom = foot = np.zeros_like(top)
    M = np.zeros((N, N, 4), np.float32); M[..., 0] = skin; M[..., 1] = top | foot; M[..., 2] = bottom | foot; M[..., 3] = hair; full = cov | hc
    for _ in range(6):   # bleed over the seams
        g = np.stack([blur(M[..., q]*full, 1) for q in range(4)], -1); f = blur(full.astype(np.float32), 1); new = ~full & (f > .01); M[new] = np.round(g[new]/f[new][:, None]); full |= new
    M = np.stack([blur(M[..., q], 1) for q in range(4)], -1); lin = np.where(lum > .04, ((lum+.055)/1.055)**2.4, lum/12.92); tone = [float(np.median(lin[r])) if r.sum() > 80 else 0. for r in (skin, top, bottom, foot, hair)]
    out = bpy.data.images.new('m', N, N, alpha=True); out.alpha_mode = 'CHANNEL_PACKED'; out.colorspace_settings.name = 'Non-Color'; out.pixels.foreach_set(M.astype(np.float32).ravel()); out.filepath_raw = f'{R}/{i}/mask.png'; out.file_format = 'PNG'; out.save()
    m['tones'] = [round(t, 4) for t in tone]; m['share'] = [round(float(r.sum()/cov.sum()), 3) for r in (skin, top, bottom, foot, hair)]; json.dump(m, open(f'{R}/{i}/model.json', 'w')); print('MASK', i, raster.dots, 'dots', 'tones', m['tones'], 'share', m['share'], 'skin', med.round(2))
for i in sys.argv[sys.argv.index('--')+1:]: run(i)
