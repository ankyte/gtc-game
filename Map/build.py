"""blender -b --factory-startup -P build.py -- [--save] [--export] [--shots a,b] [--samples N] [--scale PCT] [--out DIR]"""
import bpy, sys, os, math, json, time, argparse, random
T0 = time.time(); HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.dont_write_bytecode = True
import numpy as np, layout, kit
from kit import MB
from mathutils import Vector, Matrix
from mathutils.geometry import tessellate_polygon
ap = argparse.ArgumentParser(); ap.add_argument('--save', action='store_true'); ap.add_argument('--export', action='store_true'); ap.add_argument('--shard', default='0/1', help='export only part i of n, so parts can run in parallel'); ap.add_argument('--shots', default='')
ap.add_argument('--samples', type=int, default=24); ap.add_argument('--scale', type=int, default=50); ap.add_argument('--out', default=os.path.join(HERE, 'renders'))
args = ap.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
CH = 200
bpy.ops.wm.read_factory_settings(use_empty=True); scene = bpy.context.scene; scene.name = 'GheeTown'
def coll(n, p=None): c = bpy.data.collections.new(n); (p or scene.collection).children.link(c); return c
def material(name, tex, rough=.85, col=None):
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; b = next(n for n in t.nodes if n.type == 'BSDF_PRINCIPLED'); b.inputs['Roughness'].default_value = rough
    if tex:
        i = t.nodes.new('ShaderNodeTexImage'); i.image = bpy.data.images.load(os.path.join(HERE, 'textures', tex+'.jpg')); t.links.new(i.outputs[0], b.inputs['Base Color'])
        n = t.nodes.new('ShaderNodeTexImage'); n.image = bpy.data.images.load(os.path.join(HERE, 'textures', tex+'_normal.jpg')); n.image.colorspace_settings.name = 'Non-Color'
        k = t.nodes.new('ShaderNodeNormalMap'); k.inputs['Strength'].default_value = .8; t.links.new(n.outputs[0], k.inputs['Color']); t.links.new(k.outputs[0], b.inputs['Normal'])
    else: b.inputs['Base Color'].default_value = (*col, 1)
    return m
ATLAS = material('GheeTown_Atlas', 'atlas'); GM = {n: material('Ground_'+n.title(), n) for n in ('asphalt', 'lane', 'footpath', 'dirt', 'ballast')}
GM['water'] = material('Drain_Water', None, .08, (.018, .022, .014)); GM['paint'] = material('Road_Paint', None, .7, (.62, .60, .52)); GKEYS = list(GM); GROUND = [GM[k] for k in GKEYS]
def mesh(name, V, F, U, mats, mi=None):
    me = bpy.data.meshes.new(name); me.from_pydata(V, [], F); uv = me.uv_layers.new(name='UVMap'); uv.data.foreach_set('uv', np.array(U, np.float32).ravel())
    for m in mats: me.materials.append(m)
    if mi: me.polygons.foreach_set('material_index', mi)
    me.update(); return me
mk = lambda n, m: mesh(n, m.V, m.F, m.U, [ATLAS])
L = layout.build(); at, rng, G, road = L['at'], L['rng'], L['G'], L['road']; rnd = random.Random(2); print('T layout', round(time.time()-T0, 1))

# ------------------------------------------------------------- asset library
KIT = {}; VAR = {}; SIGN = {}
for w in layout.HOME_W:
    for f in (1, 2, 3):
        for k in range(5): n = f'Home_{int(w*10)}_{f}F_{chr(65+k)}'; KIT[n] = mk(n, kit.house(n, w, layout.D_HOME, f, False)); VAR.setdefault(('home', w, f), []).append(n)
for w in layout.SHOP_W:
    for f in (1, 2, 3):
        for k in range(8): n = f'Shop_{int(w*10)}_{f}F_{chr(65+k)}'; hm = kit.house(n, w, layout.D_SHOP, f, True); SIGN[n] = hm.sign; KIT[n] = mk(n, hm); VAR.setdefault(('shop', w, f), []).append(n)
for n, m in kit.props().items(): KIT[n] = mk(n, m)

# ------------------------------------------------------------- chunks
class Chunk:
    def __init__(s): s.gv, s.gf, s.gu, s.gm, s.b, s.lod, s.col, s.inst = [], [], [], [], MB(), MB(), MB(), []
CK = {}
def chunk(x, y): return CK.setdefault((int(math.floor(x/CH)), int(math.floor(y/CH))), Chunk())
def g(pts, mat, c=None, tile=4.):   # ground polygon, planar world UVs so overlaps never show
    x, y = sum(p[0] for p in pts)/len(pts), sum(p[1] for p in pts)/len(pts); c = c or chunk(x, y); k = len(c.gv); c.gv += pts; c.gf.append(tuple(range(k, k+len(pts)))); c.gu += [(p[0]/tile, (p[1]+p[2])/tile) for p in pts]; c.gm.append(GKEYS.index(mat))
def put(n, x, y, a, z=0., s=1.): chunk(x, y).inst.append((n, x, y, z, a, s))
def resample(P, d):
    out = [P[0]]
    for a, b in zip(P, P[1:]): n = max(1, int(math.ceil(math.dist(a, b)/d))); out += [a+(b-a)*(i+1)/n for i in range(n)]
    return np.array(out)
def normals(P): t = np.gradient(P, axis=0) if len(P) > 1 else P; t /= np.linalg.norm(t, axis=1)[:, None]+1e-9; return np.stack([-t[:, 1], t[:, 0]], 1)
inreg = lambda x, y: at(x, y) != layout.OUT
# base ground, 10 m tiles clipped to the district
for x in np.arange(-760, 760, 10.):
    for y in np.arange(-760, 760, 10.):
        q = [at(x+i, y+j) for i in (1, 5, 9) for j in (1, 5, 9)]
        prom = any(at(x+i, y+j, L['shore']) for i in (1, 5, 9) for j in (1, 5, 9)); n = 1 if all(v != layout.OUT for v in q) and not prom else 5; e = 10/n      # finer tiles follow the district edge
        for i in range(n*n):
            u, v = x+(i % n)*e, y+(i//n)*e
            if n == 1 or inreg(u+e/2, v+e/2): g([(u, v, 0), (u+e, v, 0), (u+e, v+e, 0), (u, v+e, 0)], 'footpath' if prom and at(u+e/2, v+e/2, L['shore']) else 'dirt' if q.count(layout.OPEN) > 4 or q.count(layout.RAIL) > 4 else 'lane')
Z = dict(footway=.012, path=.012, steps=.012, pedestrian=.016, service=.020, living_street=.024, residential=.028, tertiary=.034, secondary=.040, trunk=.046, primary=.046)
graph = []; fp = np.zeros_like(road)
for ri, r in enumerate(L['roads']):
    P = resample(r['P'], 6); N = normals(P); h = r['w']/2; z = Z[r['cls']]+(ri % 13)*.0004; mat = 'asphalt' if r['w'] > 5 else 'lane' if r['w'] < 3 else 'footpath' if r['cls'] == 'living_street' else 'asphalt'
    graph.append(dict(name=r['name'], type=r['cls'], width=r['w'], oneway=r['oneway'], points=[[round(float(a), 2), round(float(b), 2)] for a, b in r['P']]))
    for i in range(len(P)-1):
        c = (P[i]+P[i+1])/2
        if not inreg(*c): continue
        A, B = P[i]+N[i]*h, P[i]-N[i]*h; C, D = P[i+1]-N[i+1]*h, P[i+1]+N[i+1]*h; g([(*B, z), (*C, z), (*D, z), (*A, z)], mat)
        if r['cls'] in layout.MAJOR:
            if i % 2 == 0:
                t = P[i+1]-P[i]; n = N[i]*.07; a, b = P[i]+t*.2, P[i]+t*.8; g([(*(a-n), z+.008), (*(b-n), z+.008), (*(b+n), z+.008), (*(a+n), z+.008)], 'paint')
            for s in (1, -1):   # raised footpaths with kerbs, broken at junctions
                q = [P[i]+N[i]*s*(h+.05), P[i+1]+N[i+1]*s*(h+.05), P[i+1]+N[i+1]*s*(h+1.8), P[i]+N[i]*s*(h+1.8)]
                if any(at(*p, road) for p in (q[2], q[3], (q[0]+q[2])/2)) or not inreg(*q[2]) or at(*((q[0]+q[2])/2), fp) not in (0, ri % 250+1): continue
                m = (q[0]+q[2])/2; k, l = int((m[1]-layout.X0)/.5), int((m[0]-layout.X0)/.5); fp[k-4:k+5, l-4:l+5][fp[k-4:k+5, l-4:l+5] == 0] = ri % 250+1
                if s < 0: q = [q[1], q[0], q[3], q[2]]
                T = [(*p, .16) for p in q]; g(T[::-1] if (q[1][0]-q[0][0])*(q[2][1]-q[0][1])-(q[1][1]-q[0][1])*(q[2][0]-q[0][0]) < 0 else T, 'footpath')
                for a, b in ((q[0], q[1]), (q[2], q[3])): g([(*b, 0), (*a, 0), (*a, .16), (*b, .16)], 'footpath')
    for p in (P[0], P[-1]):
        if inreg(*p): g([(p[0]+h*math.cos(k*math.pi/6), p[1]+h*math.sin(k*math.pi/6), z-.0002) for k in range(12)], mat)
for P in L['drains']:   # open nallah: dark water between concrete walls, open at road crossings
    P = resample(P, 4); N = normals(P)
    for i in range(len(P)-1):
        c = (P[i]+P[i+1])/2
        if not inreg(*c) or at(*c, road): continue
        q = [P[i]-N[i]*2.8, P[i+1]-N[i+1]*2.8, P[i+1]+N[i+1]*2.8, P[i]+N[i]*2.8]; g([(*p, .01) for p in q], 'water')
        for s in (1, -1): d = P[i+1]-P[i]; m = c+N[i]*s*2.95; chunk(*c).b.box(m[0], m[1], 0, float(np.linalg.norm(d))+.1, .3, .75, kit.CONC, rot=math.atan2(d[1], d[0]), bottom=False)
        if rnd.random() < .3: put('Rubbish', *(c+N[i]*rnd.uniform(-2, 2)), rnd.random()*6)
# ------------------------------------------------------------- the railway
RAIL = L['rail']; RN = normals(RAIL); RT = np.stack([RN[:, 1], -RN[:, 0]], 1); TRACK = 2.1
near_rail = lambda p, d: ((RAIL-np.asarray(p, float))**2).sum(1).min() < d*d
def both(c, *a, solid=True, **k):   # near, far and solid
    for m in (c.b, c.lod)+((c.col,) if solid else ()): m.box(*a, **k)
for i in range(len(RAIL)-1):
    a, b = RAIL[i], RAIL[i+1]; c = (a+b)/2; d = b-a; yw = math.atan2(d[1], d[0]); l = float(np.linalg.norm(d)); land = inreg(*c); ck = chunk(*c)
    if land and not at(*c, road): g([(*(p), .035) for p in (a-RN[i]*5.6, b-RN[i+1]*5.6, b+RN[i+1]*5.6, a+RN[i]*5.6)], 'ballast', tile=2.4)
    for s_ in (1, -1):
        put('Track', *(c+RN[i]*s_*TRACK), yw-math.pi/2, -.15, l/4.)
        for q in (-.76, .76): m = c+RN[i]*(s_*TRACK+q); ck.lod.box(m[0], m[1], .03, l, .08, .17, 'steel', rot=yw, bottom=False)
    if not land:   # a low trestle over the water
        both(ck, c[0], c[1], -.95, l+.05, 9.4, .82, kit.CONC, rot=yw, solid=False)
        for s_ in (1, -1): m = c+RN[i]*s_*4.6; ck.b.box(m[0], m[1], -.13, l+.05, .16, .95, kit.CONC, rot=yw, bottom=False)
        if i % 4 == 0:
            for s_ in (1, -1): m = c+RN[i]*s_*2.6; both(ck, m[0], m[1], -5, 1.3, 1.5, 4.1, kit.CONC, rot=yw, solid=False)
            both(ck, c[0], c[1], -1.6, 1.6, 8.6, .66, kit.CONC, rot=yw, solid=False)
masts = [i for i in range(3, len(RAIL)-1, 10) if not any(math.dist(RAIL[i], k['at']) < 6 for k in L['crossings']) and abs((RAIL[i]-np.array(layout.STATION_AT)) @ (math.cos(layout.STATION_YAW), math.sin(layout.STATION_YAW))) > 54]
for i in masts: put('RailMast', *RAIL[i], math.atan2(RT[i][1], RT[i][0]))
RAILWIRES = [(a, b) for a, b in zip(masts, masts[1:]) if b-a < 45]
for k in L['crossings']:   # timbers between the rails, a stop line and the gate posts (the arms belong to the game)
    p = np.array(k['at']); u = np.array((math.cos(k['yaw']), math.sin(k['yaw']))); v = np.array((-u[1], u[0])); w = k['width']/2; ck = chunk(*p)
    for q, d in ((-4.05, 1.2), (-2.1, 1.25), (0, 2.5), (2.1, 1.25), (4.05, 1.2)): t = np.array((math.cos(k['rail']), math.sin(k['rail']))); o = p+np.array((-t[1], t[0]))*q; ck.b.box(o[0], o[1], 0, k['width']/abs(math.sin(k['rail']-k['yaw']))+1.6, d, .085, kit.PLANK if abs(q) < 3 else 'dgrey', rot=k['rail'], bottom=False)
    if k['width'] < 3.5: continue
    for s_ in (1, -1):
        o = p+u*s_*7.6; e = v*(w-.3); f = u*.18; g([(*(o-e-f), .055), (*(o+e-f), .055), (*(o+e+f), .055), (*(o-e+f), .055)], 'paint')
        o = p+u*s_*8.2-v*s_*(w+1.1); put('B_phatak_post', *o, k['yaw']+(math.pi/2 if s_ < 0 else -math.pi/2), 0, 1.7)
for c_, (hl, hw), y_ in [(np.array(layout.STATION_AT)+np.array((-math.sin(layout.STATION_YAW), math.cos(layout.STATION_YAW)))*s_*30, (17, 7.6), layout.STATION_YAW) for s_ in (1, -1)]:   # the paved forecourts
    for x_ in np.arange(-hl+1, hl, 2):
        for z_ in np.arange(-hw+1, hw, 2):
            q = c_+np.array((x_*math.cos(y_)-z_*math.sin(y_), x_*math.sin(y_)+z_*math.cos(y_))); X_, Y_ = np.array((math.cos(y_), math.sin(y_))), np.array((-math.sin(y_), math.cos(y_)))
            if at(*q) == layout.YARD: g([(*(q-X_-Y_), .03), (*(q+X_-Y_), .03), (*(q+X_+Y_), .03), (*(q-X_+Y_), .03)], 'footpath')

# ------------------------------------------------------------- mapped buildings (real footprints, extruded)
walls = []; BLANK = []; ROOFS = []; doors = 0
facing = lambda p, o: any(at(*(p+o*q)) == layout.ROAD for q in (1.2, 2.5, 4.))
for bi, B in enumerate(L['buildings']):
    P, f, k = B['P'], B['floors'], B['kind']; cx, cy = P.mean(0); c = chunk(cx, cy); r = random.Random(bi); big = f > 3 or k in ('apartments', 'hospital'); fh = 3.15 if big else 3.05
    shed = k == 'industrial' or (B['area'] > 1500 and f < 5); f = min(f, 2) if shed else f; H = f*fh; wall = r.choice((kit.FAC1, kit.FAC2, kit.FAC3, kit.FAC4, kit.FAC5, kit.FAC6, kit.FAC7)) if big and not shed else r.choice((kit.TIN, kit.TIN2, kit.RUST, kit.BRICK2, kit.BRICK3, kit.OLD[2])) if shed else r.choice(kit.PLA+kit.DADO+kit.OLD+kit.OLD+[kit.BRICK2, kit.BRICK3]); up = wall if wall not in kit.DADO else r.choice(kit.PLA)
    tris = tessellate_polygon([[Vector((*p, 0)) for p in P]])
    for m in (c.b, c.lod, c.col):
        for t in tris:
            t = list(t); a, b, d = [P[i] for i in t]
            if (b[0]-a[0])*(d[1]-a[1])-(b[1]-a[1])*(d[0]-a[0]) < 0: t.reverse()
            m.quad([(*P[i], H) for i in t], 'grey'); n = len(m.U)
            for q, i in enumerate(t): cell = kit.TIN if shed else kit.CROOF; u, v = ((P[i][0]-P[:, 0].min())/max(np.ptp(P[:, 0]), 1)), ((P[i][1]-P[:, 1].min())/max(np.ptp(P[:, 1]), 1)); m.U[n-3+q] = ((cell[0]+.02+.96*float(u))/8, 1-(cell[1]+1-.02-.96*float(v))/16)
    for i in range(len(P)):
        a, b = P[i], P[(i+1) % len(P)]; l = math.dist(a, b)
        if l < .05: continue
        n = max(1, round(l/4)); d = (b-a)/l; o = np.array((d[1], -d[0]))
        for m in (c.lod, c.col): m.quad([(*a, 0), (*b, 0), (*b, H), (*a, H)], up)
        for j in range(n):
            p, q = a+(b-a)*j/n, a+(b-a)*(j+1)/n; s = l/n
            for e in range(f):
                c.b.quad([(*p, e*fh), (*q, e*fh), (*q, (e+1)*fh), (*p, (e+1)*fh)], wall if e == 0 else up, (0, 0, 1 if big else min(s/4, 1), 1 if big else fh/4))
                op = not big and s > 1.7 and (e or r.random() < .8) and not (shed and r.random() < .6); m = (p+q)/2
                if e == 0 and not big and s > 1.7 and not op and facing(m, o): BLANK.append((m+o*.02, o, s))
                if op and e == 0 and s > 2.9 and facing(m, o) and r.random() < .12: op = False; doors += 1; put('OrnateDoor', *(m-o*.22), math.atan2(d[1], d[0]))   # a carved teak doorway left from better days
                if op:
                    m = (p+q)/2; w = .95; g0 = e == 0; tx = r.choice(kit.DOORS[:4]+(kit.WIN1, kit.WIN4)+kit.SHUTS) if g0 else r.choice(kit.WINS); w = 1.1 if tx in kit.WINS else 1.02; w = min(2.6, s-.3) if tx in kit.SHUTS and s > 2.4 else w; z0, hh = (.1, 2.35 if tx in kit.SHUTS else 2.15) if g0 and tx not in kit.WINS else (e*fh+.95, 1.2)
                    x0, x1 = m-d*w/2+o*.04, m+d*w/2+o*.04; c.b.quad([(*x0, z0), (*x1, z0), (*x1, z0+hh), (*x0, z0+hh)], tx)
                    if not g0: y = m+o*.2; c.b.box(y[0], y[1], z0+hh+.03, w+.3, .4, .05, kit.CONC, rot=math.atan2(d[1], d[0]))
        if l > 6.2 and not any(math.dist((a+b)/2, q) < 45 for q in walls) and any(at(*((a+b)/2+o*q)) == layout.ROAD for q in (1.2, 2.5, 4.)):   # a painted wall facing the street
            m = (a+b)/2; walls.append(m); hw = min(l*.46, 3.1); x0, x1 = m-d*hw+o*.07, m+d*hw+o*.07; c.b.quad([(*x0, .05), (*x1, .05), (*x1, .05+hw*.97), (*x0, .05+hw*.97)], ('wall', len(walls) % 4))
        if l > 7 and f <= 4 and facing((a+b)/2, o): ROOFS.append(((a+b)/2, o, H+(0 if shed else .7), l))
        if not shed: m = (a+b)/2-o*.08; c.b.box(m[0], m[1], H, l, .16, .7, up, rot=math.atan2(d[1], d[0]), bottom=False)
    if not shed and B['area'] > 12:
        for _ in range(1+int(B['area'] > 120)*2):
            t = r.choice(tris); p = sum(P[i] for i in t)/3; c.b.box(p[0], p[1], H, 1, 1, .4, kit.BRICK); c.b.cyl(p[0], p[1], H+.4, .55, 1.1, kit.PLASTIC, 10, cap='black')
# ------------------------------------------------------------- houses
kumbhar = lambda x, y: -190 < x < 60 and -640 < y < -420
fronts = np.zeros_like(road); recent = []
sign_of = SIGN.get; HGT = np.zeros(G.shape, np.float32); import posters; POST = posters.Plan(L, HERE, at, road, put, chunk, kit, rnd, inreg)
HOUSES = POST.shops(L['houses'])   # single-storey shops where a painted board will stand
for kind, x, y, a, w, dp, fl in HOUSES:
    c = chunk(x, y); opts = VAR[kind, w, fl]; n = rnd.choice([o for o in opts if o not in recent and (sign_of(o) is None or sign_of(o) not in [sign_of(q) for q in recent[-3:]])] or opts); recent = (recent+[n])[-5:]; put(n, x, y, a, 0, 1.)
    for q in (.4, .9): fronts[int((y-math.cos(a)*(dp/2+q)-layout.X0)/.5), int((x+math.sin(a)*(dp/2+q)-layout.X0)/.5)] = 1
    h = fl*kit.FH; ca, sa = math.cos(a), math.sin(a); u_, v_ = [q.ravel() for q in np.meshgrid(np.arange(-w/2, w/2+.1, .45), np.arange(-dp/2, dp/2+.1, .45))]; HGT[((y+u_*sa+v_*ca-layout.X0)/.5).astype(int), ((x+u_*ca-v_*sa-layout.X0)/.5).astype(int)] = h
    if rnd.random() < .055: put('SatDish', x-sa*(dp/2-.45), y+ca*(dp/2-.45), a+rnd.gauss(0, .5), h+.42, rnd.uniform(.75, 1))
    if fl > 1 and kind == 'home' and rnd.random() < .03 and at(x+sa*(dp/2+1.), y-ca*(dp/2+1.)) == layout.ROAD: q = (w/2-.45)*rnd.choice((-1, 1)); put('Ladder', x+q*ca+sa*(dp/2+.75), y+q*sa-ca*(dp/2+.75), a)
    top = rnd.choice((kit.TIN, kit.RUST, kit.ASB, kit.TIN, kit.CROOF, kit.BLUETIN)); c.lod.box(x, y, 0, w, dp, h+.3, rnd.choice(kit.PLA), top=top, rot=a, bottom=False); c.col.box(x, y, 0, w, dp, h+.3, 'grey', rot=a, bottom=False)
for n, x, y, a, w, dp, h in L['huts']:   # tin and plank huts along the line
    c = chunk(x, y); put(n, x, y, a); [m.box(x, y, 0, w-.5, dp-.5, h*.86, rnd.choice((kit.RUST, kit.TIN, kit.PLANK, kit.TIN2)), top=kit.RUST, rot=a, bottom=False) for m in (c.lod, c.col)]
# ------------------------------------------------------------- street life
def wire(m, a, b, sag, n=6, w=.02):
    P = [a.lerp(b, i/n)-Vector((0, 0, sag*4*(i/n)*(1-i/n))) for i in range(n+1)]
    for p, q in zip(P, P[1:]): m.quad([p-Vector((0, 0, w)), q-Vector((0, 0, w)), q+Vector((0, 0, w)), p+Vector((0, 0, w))], 'black')
placed = []; CELL = {}
def clear(x, y, d=3.):   # nothing else within d metres
    while len(CELL.setdefault('n', [])) < len(placed): q = placed[len(CELL['n'])]; CELL['n'].append(1); CELL.setdefault((int(q[0]//10), int(q[1]//10)), []).append(q)
    i, j = int(x//10), int(y//10); return all((x-a)**2+(y-b)**2 > d*d for k in (-1, 0, 1) for l in (-1, 0, 1) for a, b in CELL.get((i+k, j+l), ()))
CTR = np.mean(L['sea'], 0); inward = lambda p, n: 1. if (CTR-p) @ n > 0 else -1.
GATES = [(np.array(s['at'])+np.array((math.sin(s['yaw']), -math.cos(s['yaw'])))*(s['d']/2+2), s['w']/2) for s in L['sites'].values()]
def gate(p, r): return any(math.dist(p, g_) < w_+(3 if w_ > 9 else 2) for g_, w_ in GATES)
for a_, b_ in RAILWIRES:   # contact and carrying wires, held together by droppers
    for s_ in (1, -1):
        P = [RAIL[i]+RN[i]*s_*TRACK for i in range(a_, b_+1)]; n_ = len(P)-1
        for i in range(n_):
            t0, t1 = i/n_, (i+1)/n_; za, zb = 7.1-3.6*t0*(1-t0), 7.1-3.6*t1*(1-t1); ck = chunk(*P[i]).b; ck.rod((*P[i], 5.92), (*P[i+1], 5.92), .012, 'black', 3); ck.rod((*P[i], za), (*P[i+1], zb), .011, 'black', 3); ck.rod((*P[i], 5.92), (*P[i], za), .007, 'black', 3)
npole = 0; ntr = 0; nlane = 0; seen = []; MED = {}; nmed = 0
for r in sorted(L['roads'], key=lambda r: -r['w']):
    maj = r['cls'] in layout.MAJOR; h = r['w']/2
    if r['w'] < 3.5: continue
    P = resample(r['P'], 2); N = normals(P); prev = None; T = np.gradient(P, axis=0)
    for i in range(1, len(P)-1):
        if not inreg(*P[i]): prev = None; continue
        ang = math.atan2(T[i][1], T[i][0])
        if i % 14 == 4 and (maj or r['cls'] == 'residential'):
            p = P[i]+N[i]*(h+(.45 if maj else .15))
            if not at(*p, road) and at(*p) == layout.ROAD and all(math.dist(p, q) > 14 for q in seen):
                seen.append(p); npole += 1; tr = npole % 6 == 0; ntr += tr; put('Transformer' if tr else 'ElectricPole', *p, ang-math.pi/2 if maj else ang, .16 if maj else 0); POST.pole(p, ang, r, tr)
                cur = (Vector((*p, 7.38)), Vector((*N[i], 0)) if not maj else Vector((*N[i], 0)))
                if prev and (cur[0]-prev[0]).length < 45 and r['name'] != layout.RING:
                    for o, zz in ((-.8, 0), (-.4, 0), (.4, 0), (.8, 0), (-.5, -.75), (.1, -.8), (.5, -.75)): wire(chunk(*p).b, prev[0]+Vector((T[i-14][0], T[i-14][1], 0)).normalized()*0+prev[1]*o+Vector((0, 0, zz)), cur[0]+cur[1]*o+Vector((0, 0, zz)), rnd.uniform(.3, .9), w=.013)
                for _ in range(3):   # service drops towards the houses
                    q = p+N[i]*rnd.uniform(2.6, 4.)+T[i]*rnd.uniform(-4, 4)
                    if at(*q) == layout.HOUSE: wire(chunk(*p).b, Vector((*p, 6.5)), Vector((*q, rnd.uniform(3, 5))), .3, 4, .01)
                prev = cur
        sea = r['name'] == layout.RING
        if maj and r['oneway']:   # painted kerb stones, trees and rubbish between the two carriageways
            if near_rail(P[i], 9): continue
            for s in (1, -1):
                gap = next((q*.3 for q in range(2, 15) if at(*(P[i]+N[i]*s*(h+q*.3)), road)), 0); p = P[i]+N[i]*s*(h+gap/2); key = (int(p[0]//4), int(p[1]//4))
                if gap < .6 or at(*p, road) or any(at(*(p+T[i]/np.linalg.norm(T[i])*q), road) for q in (-3.2, -1.6, 1.6, 3.2)) or any(math.dist(p, q) < 1.75 for a in (-1, 0, 1) for b in (-1, 0, 1) for q in MED.get((key[0]+a, key[1]+b), ())): continue
                MED.setdefault(key, []).append(p); nmed += 1; nd = min(1., max(.62, gap/.78)); put('Divider', *p, ang, .02, .86); chunk(*p).col.box(p[0], p[1], .02, 2.02, .42, .40, 'grey', rot=ang, bottom=False); POST.median(p, ang, r)
                if gap > 1.5 and nmed % 5 == 0 and clear(*p, 4): n = rnd.choices(('Tree', 'Mango', 'Palm'), (3, 2, 2))[0]; put(n, *p, rnd.random()*6, .02, rnd.uniform(.65, .95) if n in ('Tree', 'Mango', 'Palm') else 1); placed.append(p)
        if gate(P[i], 9) or near_rail(P[i], 9.5): continue
        for s in (1, -1):
            u = rnd.random()
            if maj:
                if i % 3 == 0 and u < (.4 if sea else .93):   # parked half on the kerb, so that two lanes stay open
                    n = rnd.choices(('AutoRickshaw', 'Taxi', 'Scooter', 'Motorbike', 'Handcart', 'FruitCart', 'Bus', 'Skip'), (6, 2.8, 6.5, 3.4, 2.6, 1 if sea else 5.5, .35, .4))[0]; lane = s*(h+(.2 if n in ('Taxi', 'Skip') else .55 if n == 'Bus' else -.12)); p = P[i]+N[i]*lane
                    if clear(*p, 9.5 if n == 'Bus' else 5.2 if n in ('Taxi', 'Skip') else 3.4) and not at(*(P[i]+N[i]*s*(h+1.1)), road): put(n, *p, ang+(0 if r['oneway'] or s > 0 else math.pi)+rnd.gauss(0, .06), .06); placed.append(p)
                if i % 3 == 1 and u > .05:
                    p = P[i]+N[i]*s*(h+1.15); n = rnd.choices(('Tree', 'Mango', 'FruitCart', 'Stall', 'Scooter', 'Motorbike', 'Sacks', 'Drums', 'Rubbish', 'Bags', 'Bins', 'Crates', 'Bricks', 'Bench'), (3.6, 2.2, 3.4, 4, 3.2, 1.8, 1.3, .9, 2.2, 2.8, 1.6, 1.3, .8, 1.))[0]
                    if sea and s*inward(P[i], N[i]) < 0: n = rnd.choice(('Palm', 'Palm', 'Bench', 'Bench', 'SeaLamp', 'Bins', 'FruitCart')); p = P[i]+N[i]*s*(h+rnd.uniform(2.2, 3.6))
                    if not at(*p, road) and (sea or at(*p) == layout.ROAD) and inreg(*p) and clear(*p, 5 if n in ('Tree', 'Mango', 'Palm') else 2.4): put(n, *p, ang+(math.pi if s > 0 else 0)*(n in ('Stall', 'FruitCart', 'Bins', 'Bench'))+(math.pi/2 if n in ('Scooter', 'Motorbike') else 0)+rnd.gauss(0, .08), 0 if sea and n in ('Palm', 'Bench', 'SeaLamp') else .16, rnd.uniform(.85, 1.2) if n in ('Tree', 'Palm', 'Mango') else 1); placed.append(p)
                if i % 3 == 2 and u > .3 and not sea:   # small stuff between the stalls
                    p = P[i]+N[i]*s*(h+rnd.uniform(-.15, 1.5)); n = rnd.choices(('Rubbish', 'Bags', 'Crates', 'Sacks', 'Pots', 'Bins'), (4, 3, 2, 1, .5, .8))[0]
                    if not at(*p, road) and at(*p) == layout.ROAD and inreg(*p) and clear(*p, 1.5): put(n, *p, ang+rnd.random()*6*(n not in ('Bins',)), .05 if n == 'Rubbish' else .16); placed.append(p)
                e = P[i]+N[i]*s*(h+2.1)
                if i % 3 == 2 and at(*(P[i]+N[i]*s*(h+4))) == layout.OPEN and not at(*e, road) and clear(*e, 5.6): put('Wall_'+'ABCD'[i//3 % 4], *e, ang+(math.pi if s > 0 else 0), 0); placed.append(e); POST.wall(e, ang+(math.pi if s > 0 else 0))
            else:
                e = P[i]+N[i]*s*(h+.5); wl = i % 3 == 1 and at(*(P[i]+N[i]*s*(h+2.5))) == layout.OPEN and not at(*e, road) and clear(*e, 5.6)
                if wl: put('Wall_'+'ABCD'[i//3 % 4], *e, ang+(math.pi if s > 0 else 0), 0); placed.append(e); POST.wall(e, ang+(math.pi if s > 0 else 0))
                elif i % 3 == 0 and u < .7 or i % 3 == 2 and u < .22:
                    n = rnd.choices(('Scooter', 'Motorbike', 'Sacks', 'Drums', 'Handcart', 'FruitCart', 'Rubbish', 'Bags', 'Bins', 'Crates', 'AutoRickshaw', 'Tree', 'Mango', 'Bricks'), (7., 4.2, 1.3, 1.2, 1.3, 1.7 if r['w'] > 3.7 else 0, 2, 2.6, .9, 1.2, 1.5 if r['w'] > 4.5 else 0, 1.5 if r['w'] > 4.5 else 0, 1.2 if r['w'] > 4.5 else 0, .5))[0]; p = P[i]+N[i]*s*(h+(.25 if n in ('Tree', 'Mango') else .02 if n in ('AutoRickshaw', 'FruitCart', 'Handcart') else .08))
                    if clear(*p, 5 if n in ('Tree', 'Mango') else 2.3) and not (n in ('Tree', 'Mango', 'FruitCart', 'AutoRickshaw') and at(*(P[i]+N[i]*s*(h+.9))) == layout.HOUSE): put(n, *p, ang+rnd.gauss(0, .12), .03, .8 if n == 'Sacks' else rnd.uniform(.8, 1.05) if n in ('Tree', 'Mango') else 1); placed.append(p)
    if not maj:   # bundles of cable slung from house to house across the lane
        for i in range(4, len(P)-3, 6):
            if rnd.random() > .74 or not inreg(*P[i]) or near_rail(P[i], 12): continue
            E = []
            for s in (1, -1):
                q = next((q for q in np.arange(h+.3, h+3.4, .3) if HGT[int((P[i][1]+N[i][1]*s*q-layout.X0)/.5), int((P[i][0]+N[i][0]*s*q-layout.X0)/.5)] > 0), None)
                if q: e = P[i]+N[i]*s*(q-.1); E.append((e, float(HGT[int((P[i][1]+N[i][1]*s*(q+.4)-layout.X0)/.5), int((P[i][0]+N[i][0]*s*(q+.4)-layout.X0)/.5)]) or 3.1))
            if len(E) < 2: continue
            nlane += 1; t_ = T[i]/max(np.linalg.norm(T[i]), 1e-6); top = min(E[0][1], E[1][1], 6.4)-.25; slant = rnd.uniform(-2.2, 2.2)
            for k in range(rnd.choice((2, 3, 4, 5))): o = rnd.uniform(-.5, .5); wire(chunk(*P[i]).b, Vector((*(E[0][0]+t_*o), top-rnd.random()*.5)), Vector((*(E[1][0]+t_*(o+slant)), top-rnd.random()*.5)), rnd.uniform(.12, .5), 5, rnd.choice((.008, .012, .02)))
print('dividers', nmed, 'transformers', ntr, 'lane cables', nlane, 'old doors', doors)
def free_rect(x, y, a, w, d):
    for u in np.linspace(-w/2, w/2, 7):
        for v in np.linspace(-d/2, d/2, 7):
            if at(x+u*math.cos(a)-v*math.sin(a), y+u*math.sin(a)+v*math.cos(a)) not in (layout.FREE, layout.OPEN): return False
    return True
# the edge of the world: a parapet, then boulders and concrete tetrapods going down into the sea
E_ = resample(L['edge'], 6); NE = normals(E_)
for i in range(len(E_)-1):
    a, b = E_[i], E_[i+1]; m = (a+b)/2
    if near_rail(m, 8.5): continue
    d = b-a; l = float(np.linalg.norm(d)); o = np.array((-d[1], d[0]))/l; o = o if (m-CTR) @ o > 0 else -o; q = m-o*.25; c = chunk(*m); g([(*w, 0) for w in ((a, b, b-o*3.2, a-o*3.2) if np.cross(b-a, -o) > 0 else (b, a, a-o*3.2, b-o*3.2))], 'footpath' if at(*(m-o*1.5), L['shore']) else 'lane', c)   # paving right up to the wall
    c.b.box(q[0], q[1], 0, l+.12, .42, .95, kit.CONC, rot=math.atan2(d[1], d[0]), bottom=False)
    A, B_ = a, b; p = [(*A, .2), (*B_, .2), (*(B_+o*9), -3.4), (*(A+o*9), -3.4)]; n = np.cross(np.subtract(p[1], p[0]), np.subtract(p[2], p[0])); c.b.quad(p if n[2] > 0 else p[::-1], kit.BLOCK, (0, 0, 1, 1))
    for k in range(2): p = a+d*rnd.random()+o*rnd.uniform(2.2, 6.5); t = float((p-m) @ o); chunk(*m).inst.append(('Tetra', p[0], p[1], .1-t*.38, rnd.random()*6, rnd.uniform(.8, 1.15)))
for _ in range(9000):
    x, y = rnd.uniform(-740, 740), rnd.uniform(-700, 560)
    if at(x, y) == layout.OPEN and clear(x, y, 5): put(rnd.choice(('Tree', 'Tree', 'Mango', 'Palm')), x, y, rnd.random()*6, 0, rnd.uniform(.8, 1.3)); placed.append((x, y))
import landmarks; landmarks.build(L, globals()); POST.finish(BLANK, ROOFS, HOUSES, clear)
count = {}
for x, y, a, w, d, zone in L['yards']:
    c, s = math.cos(a), math.sin(a)
    def yp(n, u, v, r=0., z=1.): put(n, x+u*c-v*s, y+u*s+v*c, a+r, 0, z); count[n] = count.get(n, 0)+1
    if w == 13: yp('Mosque', 0, 1)
    elif w == 9.5: yp('ToiletBlock', 0, .7)
    elif zone: yp('Kiln', -1.8, .6); yp('Pots', 1.4, 1.2); yp('Pots', 1.4, -1.2, .2)
    elif w == 7:
        if rnd.random() < .55: yp('Temple', 0, .8); yp('Scooter', 2.6, -1.5, 1.5)
        else: yp('Tree', 0, 0); yp('Handcart', 1.8, -1.6, .3); yp('Drums', -2, 1.5)
    else: yp(rnd.choice(('Sacks', 'Rubbish', 'Drums', 'Tree', 'Mango')), -1.2, .6, rnd.gauss(0, .1)); yp(rnd.choice(('Rubbish', 'Bags', 'Handcart', 'Drums', 'Sacks', 'Crates')), 1.3, -.5, rnd.gauss(0, .2))
print('T scatter', round(time.time()-T0, 1), 'poles', npole, count)

# ------------------------------------------------------------- blender objects
LIB = coll('Kit_Library'); CH_C = coll('Chunks'); LODC = coll('LOD1_and_Collision'); LIB.hide_render = LODC.hide_render = True
for i, (n, me) in enumerate(list(KIT.items())): o = bpy.data.objects.new(n, me); LIB.objects.link(o); o.location = ((i % 15)*8-60, -760-(i//15)*10, 0)
ninst = tri = 0; stats = {}
for c in CK.values():
    for q in c.inst:
        if q[0] not in KIT: KIT[q[0]] = None   # posters and plates: the game builds their boards itself
trisof = {n: sum(len(p.vertices)-2 for p in me.polygons) if me else 2 for n, me in KIT.items()}
for (i, j), c in sorted(CK.items()):
    t = f'{i:+d}_{j:+d}'; cc = coll('Chunk_'+t, CH_C); ox, oy = (i+.5)*CH, (j+.5)*CH; loc = lambda V: [(v[0]-ox, v[1]-oy, v[2]) for v in V]
    def addo(n, me, cl): o = bpy.data.objects.new(n, me); o.location = (ox, oy, 0); cl.objects.link(o); return o
    c.obs = []
    if c.gf: c.obs.append(addo('Ground_'+t, mesh('Ground_'+t, loc(c.gv), c.gf, c.gu, GROUND, c.gm), cc))
    if c.b.F: c.obs.append(addo('Buildings_'+t, mesh('Buildings_'+t, loc(c.b.V), c.b.F, c.b.U, [ATLAS]), cc))
    for k, (n, x, y, z, a, s) in enumerate(c.inst):
        if KIT[n] is None: continue
        o = bpy.data.objects.new(f'{n}.{t}.{k:04d}', KIT[n]); o.location = (x, y, z); o.rotation_euler = (0, 0, a); o.scale = (s, s, s); cc.objects.link(o); c.obs.append(o)
    c.lodo = [addo('LOD1_'+t, mesh('LOD1_'+t, loc(c.lod.V), c.lod.F, c.lod.U, [ATLAS]), LODC), addo('Collision_'+t, mesh('Collision_'+t, loc(c.col.V), c.col.F, c.col.U, []), LODC)] if c.lod.F else []
    stats[t] = dict(instances=len(c.inst), triangles=sum(trisof[q[0]] for q in c.inst)+sum(len(f)-2 for f in c.b.F+c.gf), lod1_triangles=sum(len(f)-2 for f in c.lod.F)); ninst += len(c.inst)
print('T objects', round(time.time()-T0, 1), 'instances', ninst, 'chunks', len(CK), 'tris', sum(s['triangles'] for s in stats.values()), 'max chunk', max(s['triangles'] for s in stats.values()), 'house tris', np.mean([v for k, v in trisof.items() if k[:4] in ('Home', 'Shop')]))

# ------------------------------------------------------------- light, sky, cameras
w = bpy.data.worlds.new('Mumbai_Haze'); scene.world = w; w.use_nodes = True; nt = w.node_tree; bg = next(n for n in nt.nodes if n.type == 'BACKGROUND'); tc, sp, rp = nt.nodes.new('ShaderNodeTexCoord'), nt.nodes.new('ShaderNodeSeparateXYZ'), nt.nodes.new('ShaderNodeValToRGB')
nt.links.new(tc.outputs['Generated'], sp.inputs[0]); nt.links.new(sp.outputs[2], rp.inputs[0]); nt.links.new(rp.outputs[0], bg.inputs[0]); rp.color_ramp.elements[0].color = (.72, .64, .52, 1); rp.color_ramp.elements[1].color = (.18, .34, .60, 1); rp.color_ramp.elements[1].position = .6; bg.inputs[1].default_value = .85
sun = bpy.data.lights.new('Sun', 'SUN'); sun.energy = 4.2; sun.angle = .012; sun.color = (1, .87, .70); so = bpy.data.objects.new('Sun', sun); so.rotation_euler = (math.radians(48), 0, math.radians(35)); scene.collection.objects.link(so)
def cam(n, loc, tgt, lens):
    c = bpy.data.cameras.new('Cam_'+n); c.lens = lens; c.clip_end = 5000; o = bpy.data.objects.new('Cam_'+n, c); scene.collection.objects.link(o); o.location = loc; o.rotation_euler = (Vector(tgt)-Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
def along(name, frac, side, z, lens, ahead=30, cls=None):
    rs = [r for r in L['roads'] if r['name'] == name]; P = resample(max(rs, key=lambda r: np.linalg.norm(np.diff(r['P'], axis=0), axis=1).sum())['P'], 2); N = normals(P); i = int(len(P)*frac); k = min(i+ahead//2, len(P)-1); p = P[i]+N[i]*side; return (*p, z), (*P[k], z*.9+.4)
cam('aerial', (330, -760, 330), (0, -60, 0), 30); cam('rooftops', (120, 40, 21), (40, 190, 1), 28); a, b = along('90 Feet Road', .45, 2.2, 1.7, 26); cam('street', a, b, 26); a, b = along('Ghee Town Main Road', .5, .3, 1.65, 24); cam('mainroad', a, b, 24)
best = (0, None)
for x, y, th, gw in L['gullies']:   # the longest clear walkable gully
    for s in (0, math.pi):
        for off in range(-20, 21, 4):
            X, Y = x+off*math.cos(th), y+off*math.sin(th); d = 0; walls = 0
            while d < 40 and at(X+d*math.cos(th+s), Y+d*math.sin(th+s)) == layout.FREE:
                d += .5; walls += sum(at(X+d*math.cos(th+s)-q*math.sin(th+s), Y+d*math.sin(th+s)+q*math.cos(th+s), fronts) for q in (.6, .3, -.3, -.6))
            if walls > best[0]: best = (walls, (X, Y, th+s, d))
X, Y, th, d = best[1]; cam('gully', (X, Y, 1.6), (X+10*math.cos(th), Y+10*math.sin(th), 1.75), 22); print('gully', best)
cam('junction', (640, 560, 60), (560, 400, 0), 28); P = resample(max(L['drains'], key=lambda P: sum(inreg(*q) for q in resample(P, 4))), 4); P = np.array([p for p in P if inreg(*p) and not at(*p, road)]); i = len(P)//3; cam('nallah', (*P[i], 2.6), (*P[min(i+8, len(P)-1)], 1.6), 26)
EXPO = dict(gully=2.2, mainroad=1.)
scene.camera = bpy.data.objects['Cam_street']; scene.render.engine = 'CYCLES'; scene.cycles.samples = args.samples; scene.cycles.use_denoising = True; scene.cycles.max_bounces = 5
try:
    pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'METAL'; pr.get_devices(); [setattr(d, 'use', True) for d in pr.devices]; scene.cycles.device = 'GPU'
except Exception as e: print('CPU render', e)
scene.render.use_persistent_data = True; scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = 1920, 1080, args.scale; scene.view_settings.view_transform = 'AgX'
try: scene.view_settings.look = 'AgX - Medium High Contrast'
except TypeError: pass
if args.save:
    for lc in bpy.context.view_layer.layer_collection.children: lc.exclude = lc.name == 'LOD1_and_Collision'
    import viewport; viewport.setup('TEXTURE', 'Cam_mainroad')
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, 'gheetown.blend'), relative_remap=True, compress=True); print('T saved', round(time.time()-T0, 1))
if args.export:
    json.dump(dict(sites=dict(L['sites'], RailStation=dict(at=list(layout.STATION_AT), yaw=layout.STATION_YAW-math.pi/2, w=41, d=102)), sea=[[round(float(v), 2) for v in p] for p in L['sea']], edge=[[round(float(v), 2) for v in p] for p in L['edge']]), open(os.path.join(HERE, 'export', 'sites.json'), 'w')) if args.shard.startswith('0/') and not os.makedirs(os.path.join(HERE, 'export'), exist_ok=True) else None
    if args.shard.startswith('0/'): POST.write(os.path.join(HERE, 'export', 'city.json'))
    import export; export.run(HERE, {n: m for n, m in KIT.items() if m}, CK, stats, graph, CH, *map(int, args.shard.split('/')))
for s in filter(None, args.shots.split(',')):
    t = time.time(); scene.camera = bpy.data.objects['Cam_'+s]; scene.view_settings.exposure = EXPO.get(s, .55); scene.render.filepath = os.path.join(args.out, s+'.png'); bpy.ops.render.render(write_still=True); print('T render', s, round(time.time()-t, 1))
