"""Turns OpenStreetMap data into a full placement plan (numpy only).
World: metres, +X east, +Y north, origin 19.0437N 72.8541E."""
import json, math, os
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
LA, LO = 19.0437, 72.8541; KX, KY = 111320*math.cos(math.radians(LA)), 110600
REGION = [(-632,257),(-292,347),(-69,521),(69,549),(250,514),(597,500),(715,444),(736,347),(597,125),(292,-278),(28,-667),(-69,-694),(-236,-597),(-430,-347),(-618,-69)]
RES, X0, SIZE = .5, -800., 3200
FREE, OUT, ROAD, WATER, RAIL, BLDG, OPEN, HOUSE, YARD = range(9)
MAJOR = {'primary', 'secondary', 'tertiary', 'trunk'}
WIDTH = dict(primary=7.6, trunk=7.6, secondary=7.0, tertiary=6.6, residential=4.8, service=3.8, living_street=3.6, pedestrian=3.2, footway=1.8, path=1.6, steps=1.6)
D_HOME, D_SHOP = 5.6, 6.0; HOME_W, SHOP_W = (3.8, 4.4, 5.2), (3.8, 5.0)
SHORE = 10.   # the sea road runs this far inside the edge
# plots kept free for the game's own buildings: name, wanted place, width, depth, narrowest road it may face
SITES = [('Station', (150, -60), 27.6, 21, 5.4), ('GunShop', (-60, 60), 7, 8.6, 4.5), ('MyHome', (40, 0), 11.5, 9.5, 4.5), ('Hospital', (90, 170), 36, 19, 5.4),
         ('Tapri', (52, -14), 6.4, 4.6, 4.5), ('Works', (-196, -498), 15, 9, 5.4), ('Garage', (78, 26), 11.2, 7, 4.5)]
RING = 'Rikama Ring Road'
# ---- the railway: two tracks between 90 Feet Road and the sea road, over the water at both ends
RAIL_K = [(-420, -1270), (-60, -728), (12, -620), (53, -551), (95, -484), (136, -418), (179, -350), (220, -279), (292, -186), (431, -8), (546, 142), (600, 218)]
STATION_AT, STATION_YAW = (439.6, 3.0), math.atan2(178, 139)    # the hall of Dabba Junction, and which way its tracks run
def resample(P, d):
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]); n = max(1, int(round(s[-1]/d))); q = np.linspace(0, s[-1], n+1); return np.stack([np.interp(q, s, P[:, k]) for k in (0, 1)], 1)
def rail_path():
    P = [np.array(p, float) for p in RAIL_K]; h = math.atan2(218-142, 600-546); R = 180; C = P[-1]+R*np.array((math.sin(h), -math.cos(h)))
    P += [C+R*np.array((-math.sin(a), math.cos(a))) for a in np.linspace(h, 0, 15)[1:]]; P.append(P[-1]+(660, 0)); P = resample(np.array(P), 2); k = np.hanning(17); k /= k.sum(); Q = P.copy()
    for a in (0, 1): Q[:, a] = np.convolve(np.pad(P[:, a], 8, 'edge'), k, 'valid')
    Q[:10], Q[-10:] = P[:10], P[-10:]; return resample(Q, 4)
# ---- slum huts from the downloads: name, width, depth, height
HUTS = [('HutBig', 7.3, 10.3, 4.3, 1.), ('HutWood', 7.0, 3.7, 3.2, 3.), ('HutCorner', 5.5, 4.4, 3.3, 2.), ('HutRoom', 3.9, 3.4, 2.3, 2.), ('HutLong', 7.0, 3.7, 2.6, 2.), ('SlumA', 10.9, 6.0, 5.2, 1.2), ('SlumB', 4.5, 5.5, 5.2, 2.), ('SlumC', 6.3, 5.0, 3.1, 3.), ('SlumD', 4.9, 4.8, 3.6, 3.)]
# ---- forty districts: where each one should be. They snap to the nearest street
WANT = {'jhol_gully': (-20, 118), 'lafda_naka': (178, 66), 'chirkut_gully': (-140, 20), 'ghapla_bazaar': (20, 268), 'bhasad_pada': (-150, -250), 'challan_chowk': (330, 95), 'meter_down_chowk': (262, 236), 'fukat_naka': (-60, 190), 'supari_gully': (-255, 52), 'rada_chowk': (120, 452), 'dedh_shana_naka': (-155, 145), 'kalti_gully': (-330, -70), 'hafta_bazaar': (300, 372), 'locha_pada': (-225, -478), 'bheja_fry_chowk': (440, 300), 'setting_naka': (500, 185),
            'peti_bunder': (560, 470), 'khokha_hill': (-505, 262), 'ghee_bunder': (690, 432), 'kadak_khadi': (-470, -120), 'puncture_tekdi': (-60, -330), 'bantai_beach': (-150, -622), 'rokda_bunder': (420, 500), 'aukaat_hill': (-260, 330), 'sannaata_khadi': (-590, 90), 'khatara_bunder': (180, 512), 'sikka_tekdi': (-400, 160), 'raapchik_seaface': (-70, 505), 'satta_point': (-425, -330), 'jugaad_jetty': (-330, -462), 'chikna_tekdi': (20, -420), 'cutting_point': (-622, 205), 'kagaz_dikha_flyover': (-425, -250), 'no_entry_gully': (90, -190), 'tadi_paar_bridge': (-470, -245), 'phatak_crossing': (312, -160), 'rikama_ring_road': (200, -396), 'dabba_junction': (410, 30)}

def build(seed=11):
    rng = np.random.default_rng(seed); els = json.load(open(os.path.join(HERE, 'data/city_osm.json')))['elements']
    xy = lambda g: np.array([((p['lon']-LO)*KX, (p['lat']-LA)*KY) for p in g])
    yy, xx = np.mgrid[0:SIZE, 0:SIZE]; cx, cy = X0+(xx+.5)*RES, X0+(yy+.5)*RES
    def fill(P, G, v, only=None):
        P = np.asarray(P, float); lo = np.clip(((P.min(0)-X0)/RES).astype(int)-1, 0, SIZE); hi = np.clip(((P.max(0)-X0)/RES).astype(int)+2, 0, SIZE)
        s = np.s_[lo[1]:hi[1], lo[0]:hi[0]]; a, b = cx[s], cy[s]; m = np.zeros(a.shape, bool)
        for p, q in zip(P, np.roll(P, -1, 0)):
            if p[1] != q[1]: m ^= ((p[1] > b) != (q[1] > b)) & (a < (q[0]-p[0])*(b-p[1])/(q[1]-p[1])+p[0])
        if only is not None: m &= G[s] == only
        G[s][m] = v; return int(m.sum())
    G = np.full((SIZE, SIZE), OUT, np.uint8); fill(REGION, G, FREE)
    road = np.zeros_like(G)
    at = lambda x, y, g=G: g[min(max(int((y-X0)/RES), 0), SIZE-1), min(max(int((x-X0)/RES), 0), SIZE-1)]
    def stamp(P, r, g, v, force=False):
        k = int(math.ceil(r/RES)); oy, ox = np.mgrid[-k:k+1, -k:k+1]; m = ox**2+oy**2 <= (r/RES)**2; ox, oy = ox[m], oy[m]
        for a, b in zip(P, P[1:]):
            n = max(1, int(math.dist(a, b)/.6))
            for t in np.linspace(0, 1, n+1):
                c = ((a+(b-a)*t-X0)/RES).astype(int); i, j = c[1]+oy, c[0]+ox; q = (i >= 0) & (j >= 0) & (i < SIZE) & (j < SIZE); i, j = i[q], j[q]
                if not force: w = g[i, j] != OUT; i, j = i[w], j[w]
                g[i, j] = v
    roads, drains, blds = [], [], []
    R0 = np.array(REGION, float); ctr = R0.mean(0); ring = []
    def inset(d):   # the edge moved inwards; the outline runs clockwise
        out = []
        for i in range(len(R0)):
            a, b, c = R0[i-1], R0[i], R0[(i+1) % len(R0)]; e, f = (b-a)/np.linalg.norm(b-a), (c-b)/np.linalg.norm(c-b); n, m = np.array((e[1], -e[0])), np.array((f[1], -f[0])); k = n+m; out.append(b+k*d/max(k @ n, .3))
        return np.array(out)
    def rounded(P, cut=22, k=5):   # corners as arcs
        out = []
        for i in range(len(P)):
            a, b, c = P[i-1], P[i], P[(i+1) % len(P)]; s, e = b+(a-b)*min(.4, cut/np.linalg.norm(a-b)), b+(c-b)*min(.4, cut/np.linalg.norm(c-b)); out += [s*(1-t)**2+2*b*t*(1-t)+e*t*t for t in np.linspace(0, 1, k)]
        return np.array(out)
    SEA = rounded(inset(SHORE)); INSIDE = np.zeros_like(G); fill(SEA, INSIDE, 1)
    def clip(P):   # the parts of a road inside the sea road, with their meeting points
        parts, cur = [], []
        for a, b in zip(P, P[1:]):
            hits = []
            for i in range(len(SEA)):
                c, d = SEA[i], SEA[(i+1) % len(SEA)]; r, s = b-a, d-c; q = r[0]*s[1]-r[1]*s[0]
                if abs(q) < 1e-9: continue
                t, u = ((c-a)[0]*s[1]-(c-a)[1]*s[0])/q, ((c-a)[0]*r[1]-(c-a)[1]*r[0])/q
                if 0 <= t < 1 and 0 <= u < 1: hits.append((t, i+u, a+r*t))
            pts = [(0, None, a)]+sorted(hits, key=lambda h: h[0])+[(1, None, b)]
            for p, q in zip(pts, pts[1:]):
                m = (p[2]+q[2])/2
                if at(*m, INSIDE):
                    if not cur: cur = [p[2]]; ring.append((p[1], p[2])) if p[1] is not None else None
                    if math.dist(cur[-1], q[2]) > .05: cur.append(q[2])
                    if q[1] is not None: ring.append((q[1], q[2])); parts.append(np.array(cur)); cur = []
                elif cur: parts.append(np.array(cur)); cur = []
        if cur: parts.append(np.array(cur))
        return [p for p in parts if len(p) > 1 and np.linalg.norm(np.diff(p, axis=0), axis=1).sum() > 6]
    near = lambda P: any(at(x, y) != OUT for x, y in P)
    for e in els:
        t, P = e['tags'], xy(e['geometry'])
        if t.get('waterway') in ('drain', 'stream') and near(P) and P[:, 1].max() < 330: drains.append(P)
        elif 'highway' in t and near(P):
            c = t['highway'].replace('_link', '')
            if c in WIDTH and not ('bridge' in t and c in ('footway', 'steps', 'path')) and t.get('area') != 'yes': roads += [dict(P=q, cls=c, w=min(WIDTH[c], 5.4) if t.get('oneway') == 'yes' else WIDTH[c], name=t.get('name', ''), oneway=t.get('oneway') == 'yes') for q in clip(P)]
        elif 'building' in t and len(P) > 3 and at(*P.mean(0)) != OUT: blds.append((P[:-1], t))
        elif t.get('leisure') in ('park', 'pitch', 'playground', 'garden') or t.get('landuse') in ('cemetery', 'recreation_ground', 'grass'):
            if near(P): fill(P, G, OPEN, FREE)
    # stretches that ran along the edge are replaced by the sea road; whatever hung on them is led to it
    sa, sb = SEA, np.roll(SEA, -1, 0); sd = sb-sa; sl = (sd**2).sum(1)
    def shore(p): t = np.clip(((p-sa)*sd).sum(1)/sl, 0, 1); q = sa+sd*t[:, None]; i = int(np.argmin(((q-p)**2).sum(1))); return math.dist(q[i], p), i+t[i], q[i], sd[i]/math.sqrt(sl[i])
    new, cut = [], []
    for r in roads:
        P = [r['P'][0]]
        for a, b in zip(r['P'], r['P'][1:]): n = max(1, int(math.ceil(math.dist(a, b)/8))); P += [a+(b-a)*(i+1)/n for i in range(n)]
        d = [shore(p) for p in P]; near_ = [q[0] < 40 for q in d]; run = [i < len(P)-1 and near_[i] and near_[i+1] and abs((P[i+1]-P[i]) @ d[i][3])/max(math.dist(P[i], P[i+1]), .01) > .86 for i in range(len(P))]; i = 0; parts = []; cur = []
        while i < len(P):
            j = i
            while j < len(P) and run[j]: j += 1
            if j > i and sum(math.dist(P[k], P[k+1]) for k in range(i, j)) > 26:   # parallel for longer than a few steps
                if cur: cur.append(P[i]); parts.append(cur); cut.append(P[i])
                cur = []; cut += P[i:j+1]; i = j; continue
            cur.append(P[i]); i += 1
        if len(cur) > 1: parts.append(cur)
        whole_ = len(parts) == 1 and len(parts[0]) == len(P); new += [dict(r, P=r['P'] if whole_ else np.array(q)) for q in parts if len(q) > 1]
    cut = np.array(cut); roads = new; alive = {(round(float(p[0]), 1), round(float(p[1]), 1)) for r in roads for p in (r['P'][0], r['P'][-1])}
    for r in roads:
        for e in (0, -1):
            p = r['P'][e]; d, u, q, _ = shore(p)
            if d < 1: continue
            if d < 46 and len(cut) and ((cut-p)**2).sum(1).min() < 9: ring.append((u, q)); r['P'] = np.vstack([q[None], r['P']] if e == 0 else [r['P'], q[None]])
    ring = [q for q in ring if any(math.dist(q[1], r['P'][e]) < .1 for r in roads for e in (0, -1))]
    # the sea road: one loop that every road which used to run off the map now joins
    loop = [(float(i), p) for i, p in enumerate(SEA)]+[(i, p) for i, p in ring]; loop.sort(key=lambda q: q[0]); L_ = [loop[0][1]]
    for _, p in loop[1:]:
        if math.dist(p, L_[-1]) > .02: L_.append(p)
    L_.append(L_[0]); k = 0; n_ = 0
    while k < len(L_)-1:   # in pieces, so that no single road is kilometres long
        e = min(k+12, len(L_)-1); roads.append(dict(P=np.array(L_[k:e+1]), cls='tertiary', w=WIDTH['tertiary'], name=RING, oneway=False)); k = e
    rail = rail_path(); stamp(rail, 6.5, G, RAIL)
    for P in drains: stamp(P, 3.6, G, WATER)
    for r in roads:
        stamp(r['P'], r['w']/2+(2.25 if r['cls'] in MAJOR else .35), G, ROAD); stamp(r['P'], r['w']/2, road, 1, True)
    edge = np.vstack([R0, R0[:1]]); sea = np.zeros_like(G); stamp(edge, SHORE-WIDTH['tertiary']/2-1.6, sea, 1, True); G[(sea == 1) & ((G == FREE) | (G == OPEN))] = YARD   # the promenade
    su = np.array((math.cos(STATION_YAW), math.sin(STATION_YAW))); sn = np.array((-su[1], su[0])); sc = np.array(STATION_AT)
    def plot(c, hl, hw, v=YARD):   # a rectangle along the tracks, streets left alone
        for a in np.arange(-hl, hl+.1, .4):
            q = c+su*a; p = q[None]+sn[None]*np.arange(-hw, hw+.1, .4)[:, None]; i, j = ((p[:, 1]-X0)/RES).astype(int), ((p[:, 0]-X0)/RES).astype(int); m = (G[i, j] != ROAD) & (G[i, j] != OUT); G[i[m], j[m]] = v
    plot(sc, 54, 25); [plot(sc+sn*s*30, 17, 7.5) for s in (1, -1)]; plot(sc+su*80, 11, 20.5)
    crossings = []
    for r in roads:
        for a, b in zip(r['P'], r['P'][1:]):
            u = b-a
            for c, d in zip(rail, rail[1:]):
                if math.dist(a, c) > 400: continue
                v = d-c; q = u[0]*v[1]-u[1]*v[0]
                if abs(q) < 1e-9: continue
                t, w = ((c-a)[0]*v[1]-(c-a)[1]*v[0])/q, ((c-a)[0]*u[1]-(c-a)[1]*u[0])/q
                if 0 <= t < 1 and 0 <= w < 1 and all(math.dist(a+u*t, k['at']) > 5 for k in crossings): crossings.append(dict(at=[float(x) for x in a+u*t], yaw=math.atan2(u[1], u[0]), rail=math.atan2(v[1], v[0]), width=r['w'], road=r['name']))
    sites = {}
    def probe(x, y, a, w, dp):   # local -y looks at the road
        u, v = [q.ravel() for q in np.meshgrid(np.arange(-w/2, w/2+.1, .45), np.arange(-dp/2, dp/2+.1, .45))]; c, s = math.cos(a), math.sin(a); return ((y+u*s+v*c-X0)/RES).astype(int), ((x+u*c-v*s-X0)/RES).astype(int)
    for name, want, w, dp, wide in SITES:
        best = None
        for r in roads:
            if r['w'] < wide or r['name'] == RING: continue
            for a, b in zip(r['P'], r['P'][1:]):
                ln = math.dist(a, b); th = math.atan2(*(b-a)[::-1])
                if ln < 2 or min(math.dist(a, want), math.dist(b, want))-ln > 420: continue
                for s in np.arange(0, ln, 2.):
                    p = a+(b-a)*s/ln; d0 = math.dist(p, want)
                    if best and d0 >= best[0]: continue
                    for side in (1, -1):
                        n = th+side*math.pi/2; off = r['w']/2+(2.85 if r['cls'] in MAJOR else .95)+dp/2; c = p+off*np.array((math.cos(n), math.sin(n))); i, j = probe(*c, n-math.pi/2, w, dp)
                        if (G[i, j] == FREE).all(): best = (d0, c, n-math.pi/2, r)
        if best is None: print('NO SITE for', name); continue
        i, j = probe(*best[1], best[2], w+.8, dp+.4); q = G[i, j] != ROAD; G[i[q], j[q]] = YARD; sites[name] = dict(at=[float(v) for v in best[1]], yaw=float(best[2]), w=w, d=dp, road=best[3]['name'], width=best[3]['w']); print('site', name, [round(float(v)) for v in best[1]], best[3]['name'], best[3]['w'])
    keep = []; M_ = np.zeros_like(G)
    for P, t in blds:   # mapped footprints, dropped when they sit on a road
        c = P.mean(0)
        if at(*c) in (FREE, OPEN):
            s = np.roll(P, -1, 0); A = .5*np.sum(P[:, 0]*s[:, 1]-s[:, 0]*P[:, 1])
            if A < 0: P = P[::-1]
            A = abs(A); k = t['building']
            if A < 6: continue
            fill(P, M_, 1); lo, hi = np.clip(((P.min(0)-X0)/RES).astype(int)-1, 0, SIZE), np.clip(((P.max(0)-X0)/RES).astype(int)+2, 0, SIZE); z = np.s_[lo[1]:hi[1], lo[0]:hi[0]]; inside = M_[z] == 1; M_[z] = 0; g_ = G[z][inside]
            if ((g_ == YARD) | (g_ == RAIL)).any() or (road[z][inside] == 1).mean() > .02 or (g_ == OUT).any(): continue
            lv = t.get('building:levels', ''); f = int(lv) if lv.isdigit() else {'apartments': 7, 'industrial': 2, 'house': int(rng.integers(1, 4)), 'hospital': 5, 'school': 3, 'college': 4}.get(k, 2+(A > 60)+(A > 250))
            if A > 500 and k == 'yes': f = int(rng.integers(3, 7)) if A < 2500 else 2
            fill(P, G, BLDG); keep.append(dict(P=P, floors=min(f, 22), kind=k, area=A))
    # ---- nearest-road orientation
    seg = np.array([(*a, *b) for r in roads for a, b in zip(r['P'], r['P'][1:]) if math.dist(a, b) > 1 and r['cls'] != 'footway'])
    d = seg[:, 2:]-seg[:, :2]; L2 = (d**2).sum(1)
    def orient(p):
        t = np.clip(((p-seg[:, :2])*d).sum(1)/L2, 0, 1); i = np.argmin(((seg[:, :2]+d*t[:, None]-p)**2).sum(1)); return math.atan2(d[i, 1], d[i, 0])
    houses = []; _g = {}
    def rect(x, y, a, w, dp, y0=None):
        k = (round(w, 2), round(dp, 2), y0)
        if k not in _g:
            u = np.linspace(-w/2+.36, w/2-.36, int(w/.38)+2); v = np.linspace(-dp/2+.36 if y0 is None else y0, dp/2-.36, int(dp/.38)+2); _g[k] = [q.ravel() for q in np.meshgrid(u, v)]
        u, v = _g[k]; c, s = math.cos(a), math.sin(a); return ((y+u*s+v*c-X0)/RES).astype(int), ((x+u*c-v*s-X0)/RES).astype(int)
    def place(kind, x, y, a, w, dp, fl, pad=0.):
        """local -y is the front door"""
        i, j = rect(x, y, a, w+2*pad, dp+2*pad)
        if i.min() < 0 or j.min() < 0 or i.max() >= SIZE or j.max() >= SIZE or (G[i, j] != FREE).any(): return False
        i2, j2 = rect(x+math.sin(a)*(dp/2+.55), y-math.cos(a)*(dp/2+.55), a, w*.6, 1.0); q = G[i2, j2]
        if ((q == BLDG) | (q == HOUSE) | (q == WATER)).any(): return False
        i, j = rect(x, y, a, w, dp); G[i, j] = HOUSE; houses.append((kind, x, y, a, w, dp, fl)); return True
    # ---- districts snap to a street, and keep their distance from each other
    tab = json.load(open(os.path.join(HERE, '..', 'Tools', 'districts.json'))); street = np.vstack([resample(r['P'], 3) for r in roads if r['w'] >= 3.5]); front = lambda n: np.array(sites[n]['at'])+np.array((math.sin(sites[n]['yaw']), -math.cos(sites[n]['yaw'])))*(sites[n]['d']/2+3)
    where = dict(WANT, **{'bhidu_naka': front('MyHome'), 'maamu_naka': front('Station')}); districts = []
    for k in tab:
        w = np.array(where[k['id']], float); o = ((street-w)**2).sum(1); p = street[next((i for i in np.argsort(o) if all(math.dist(street[i], q['at']) > 62 for q in districts)), int(np.argmin(o)))]; districts.append(dict(k, at=[float(p[0]), float(p[1])]))
    # ---- slum huts along the line, and in the poorer corners
    huts = []; HP = np.array([h[4] for h in HUTS])/sum(h[4] for h in HUTS)
    def hut(p, a, h):
        i, j = probe(*p, a, h[1]+.3, h[2]+.3)
        if i.min() < 0 or j.min() < 0 or i.max() >= SIZE or j.max() >= SIZE or (G[i, j] != FREE).any(): return False
        i, j = probe(*p, a, h[1], h[2]); G[i, j] = HOUSE; huts.append((h[0], float(p[0]), float(p[1]), a, h[1], h[2], h[3])); return True
    rs = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(rail, axis=0), axis=1))]); rp = lambda s: np.array([np.interp(s, rs, rail[:, k]) for k in (0, 1)])
    for side in (1, -1):
        for lane in (0, 1):
            s = 700.
            while s < rs[-1]-700:
                h = HUTS[rng.choice(len(HUTS), p=HP)]; p, q = rp(s), rp(s+h[1]); t = (q-p)/np.linalg.norm(q-p); n = np.array((-t[1], t[0]))*side; c = (p+q)/2+n*(7.1+lane*12.2+h[2]/2+rng.uniform(0, .7))
                s += h[1]+rng.uniform(.1, 1.2) if rng.random() < (.86 if lane == 0 else .6) and hut(c, math.atan2(n[1], n[0])-math.pi/2+rng.normal(0, .05), h) else 1.5
    for d_ in districts:
        k = {'bhasad_pada': 34, 'sannaata_khadi': 22, 'kadak_khadi': 16, 'khatara_bunder': 12, 'jugaad_jetty': 14, 'peti_bunder': 6, 'puncture_tekdi': 10}.get(d_['id'], 0)
        for _ in range(900 if k else 0):
            if k == 0: break
            p = np.array(d_['at'])+rng.normal(0, 26, 2); h = HUTS[rng.choice(len(HUTS), p=HP)]; k -= hut(p, orient(p)+rng.choice((0, math.pi))+rng.normal(0, .08), h)
    # ---- street frontage: shops on busy roads, homes on lanes
    order = sorted(roads, key=lambda r: -r['w'])
    for r in order:
        busy = r['cls'] in MAJOR or 'Main' in r['name']; mot = r['w'] > 3.5
        if r['cls'] in ('primary', 'trunk'): p_shop = .75
        else: p_shop = .9 if busy else .55 if mot else .12
        for a, b in zip(r['P'], r['P'][1:]):
            ln = math.dist(a, b); th = math.atan2(*(b-a)[::-1])
            for side in (1, -1):
                s = 0.
                while s < ln:
                    shop = rng.random() < p_shop; w = float(rng.choice(SHOP_W if shop else HOME_W)); dp = D_SHOP if shop else D_HOME
                    off = r['w']/2+(2.45 if r['cls'] in MAJOR else .70)+dp/2; m = s+w/2; n = th+side*math.pi/2
                    x, y = a+(b-a)*min(m/ln, 1)+off*np.array((math.cos(n), math.sin(n)))
                    fl = int(rng.choice((1, 2, 3), p=(.12, .48, .40) if mot else (.28, .55, .17)))
                    s += w+.06 if place('shop' if shop else 'home', x, y, n-math.pi/2, w, dp, fl) else .6
    # ---- small open yards: work areas, shrines and breathing space
    yards = []
    for w, dp, cnt, zone in ((13, 12, 3, 0), (9.5, 7.5, 8, 0), (7, 6.5, 34, 0), (7.5, 6, 20, 1), (5.5, 4.5, 90, 0)):
        for _ in range(6000):
            if cnt == 0: break
            x, y = rng.uniform((-190, -640), (60, -420)) if zone else rng.uniform(-700, 700, 2)
            if at(x, y) != FREE: continue
            a = orient(np.array((x, y))); i, j = rect(x, y, a, w, dp)
            if (G[i, j] == FREE).all(): G[i, j] = YARD; yards.append((x, y, a, w, dp, zone)); cnt -= 1
    # ---- block interiors: back-to-back rows with 1.5 m gullies, one patch per seed
    pts = []; step = 46
    for gx in np.arange(-760, 760, step):
        for gy in np.arange(-760, 760, step):
            p = np.array((gx, gy))+rng.uniform(-15, 15, 2); pts.append(p)
    pts = np.array(pts); gullies = []
    for si, p in enumerate(pts):
        if at(*p) == OUT and not any(at(p[0]+q[0], p[1]+q[1]) != OUT for q in ((30, 0), (-30, 0), (0, 30), (0, -30))): continue
        th = orient(p)+rng.normal(0, .05); c, s = math.cos(th), math.sin(th); v = -44.; row = 0
        while v < 44:
            for flip in (0, 1):
                u = -46+rng.uniform(0, 3); n = 0; brk = rng.integers(5, 10)
                while u < 46:
                    w = float(rng.choice(HOME_W)); uu, vv = u+w/2, v+D_HOME*(.5+flip)+flip*.08; x, y = p[0]+uu*c-vv*s, p[1]+uu*s+vv*c
                    n += 1; u += w+.06
                    if n == brk: u += 1.5; n = 0; brk = rng.integers(5, 10)
                    if at(x, y) != FREE or rng.random() < .015 or np.argmin(((pts-(x, y))**2).sum(1)) != si: continue
                    place('home', x, y, th+math.pi*flip, w, D_HOME, int(rng.choice((1, 2, 3), p=(.38, .50, .12))))
            g = 2.9 if row % 4 == 3 else rng.uniform(1.8, 2.4); vv = v+2*D_HOME+g/2; gullies.append((p[0]-vv*s, p[1]+vv*c, th, g)); v += 2*D_HOME+g+.1; row += 1
    n0 = len(houses)
    for _ in range(26000):  # squeeze small huts into leftovers, always leaving a path round them
        x, y = rng.uniform(X0, -X0, 2)
        if at(x, y) != FREE: continue
        a = orient(np.array((x, y)))+rng.integers(4)*math.pi/2+rng.normal(0, .12); place('home', x, y, a, 3.8, D_HOME, int(rng.integers(1, 3)), .65)
    print(f'layout: {len(crossings)} rail crossings, {len(huts)} huts, {len(houses)} houses ({n0} rows, {len(houses)-n0} infill), {len(keep)} mapped buildings, {len(roads)} roads')
    return dict(G=G, road=road, roads=roads, drains=drains, rail=rail, crossings=crossings, districts=districts, huts=huts, buildings=keep, houses=houses, gullies=gullies, yards=yards, sites=sites, shore=sea, sea=SEA, edge=edge, at=at, rng=rng, orient=orient)
def picture(L, path):
    import bpy
    C = np.array([(.80,.72,.6),(1,1,1),(.25,.25,.27),(.1,.35,.6),(.45,.3,.2),(.75,.35,.3),(.4,.65,.3),(.55,.5,.75),(.9,.8,.2)]); im = np.ones((SIZE//2, SIZE//2, 4), np.float32); im[..., :3] = C[L['G'][::2, ::2]]
    i = bpy.data.images.new('l', SIZE//2, SIZE//2); i.pixels.foreach_set(im.ravel()); i.filepath_raw = path; i.file_format = 'PNG'; i.save()
if __name__ == '__main__':
    import sys, time; t = time.time(); L = build(); print('LAYOUT_SECONDS', time.time()-t); picture(L, sys.argv[-1])
