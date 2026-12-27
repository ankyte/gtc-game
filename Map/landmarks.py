"""Named places that the map data does not have: flyover and toll plaza, the hanging bridge, arches, the tapri, the garage, the building site, the docks and the jetty."""
import math, numpy as np, layout, kit
def build(L, E):
    put, chunk, POST, at, road, rnd, inreg, resample, normals, placed, g = [E[k] for k in ('put', 'chunk', 'POST', 'at', 'road', 'rnd', 'inreg', 'resample', 'normals', 'placed', 'g')]; Vector = E['Vector']; wire = E['wire']; D = {d['id']: np.array(d['at']) for d in L['districts']}
    def both(x, y, z, w, d, h, c, yaw=0., solid=True, far=True, **k):
        ck = chunk(x, y); ck.b.box(x, y, z, w, d, h, c, rot=yaw, **k)
        if far: ck.lod.box(x, y, z, w, d, h, c, rot=yaw)
        if solid: ck.col.box(x, y, z, w, d, h, 'grey', rot=yaw)
    def local(o, a): ca, sa = math.cos(a), math.sin(a); return lambda u, v: (o[0]+u*ca-v*sa, o[1]+u*sa+v*ca)
    # ---------------- Kagaz-Dikha Flyover over the middle of 60 Feet Road; at Locha Pada it simply stops
    R = sorted((r for r in L['roads'] if r['name'] == '60 Feet Road' and r['oneway']), key=lambda r: -np.linalg.norm(np.diff(r['P'], axis=0), axis=1).sum())[:2]; A, B = [resample(r['P'], 2.) for r in R]
    M = []
    for p in A:
        q = B[((B-p)**2).sum(1).argmin()]
        if 5 < math.dist(p, q) < 10.5: M.append((p+q)/2)
    M = np.array(M); M = M[np.argsort((M-M[0]) @ (M[-1]-M[0]))]; k = np.ones(15)/15; M = np.stack([np.convolve(np.pad(M[:, a], 7, 'edge'), k, 'valid') for a in (0, 1)], 1); M = M[::3]; far = lambda p, n: math.dist(p, D[n])
    if far(M[0], 'kagaz_dikha_flyover') > far(M[-1], 'kagaz_dikha_flyover'): M = M[::-1]
    i0 = 8; i1 = int(np.argmin(((M-D['locha_pada'])**2).sum(1)))-2; F = M[i0:i1]; N = normals(F); T = np.stack([N[:, 1], -N[:, 0]], 1); print('flyover', len(F)*6, 'm', F[0].round(), F[-1].round())
    for i in range(len(F)-1):
        a, b = F[i], F[i+1]; c = (a+b)/2; d = b-a; yw = math.atan2(d[1], d[0]); l = float(np.linalg.norm(d))+.12; n = np.array((-math.sin(yw), math.cos(yw)))
        both(*c, 6.42, l, 8.4, .5, kit.CONC, yw); [both(*(c+n*q), 5.5, l, .95, .94, kit.CONC, yw, far=False) for q in (-2.2, 2.2)]
        for q in (-4.12, 4.12): both(*(c+n*q), 6.92, l, .22, .85, kit.CONC, yw); chunk(*c).b.box(*(c+n*q*1.03), 7.3, l, .05, .2, 'yellow' if i % 2 else 'black', rot=yw)
        if i % 4 == 1:
            both(*c, 0, 1.25, .95, 4.7, kit.CONC, yw, bottom=False); both(*c, 4.68, 1.5, 6.2, .84, kit.CONC, yw); chunk(*c).b.box(*c, .05, 1.29, .99, .55, 'yellow', rot=yw); chunk(*c).b.box(*c, .6, 1.29, .99, .55, 'black', rot=yw)
            u = np.array((math.cos(yw), math.sin(yw))); e = 1 if (i//4) % 2 else -1
            for e, f in ((1, ('fielding_set', 'game_baj_gaya', 'djd_desh_jugaad_dal')[(i//4) % 3]), (-1, ('fielding_set', 'heavy_driver_driving_school')[(i//4) % 2])): POST.add(f, 'flat', *(c+u*e*.655), 2.2, yw+e*math.pi/2, .86, d='kagaz_dikha_flyover')
            for e in (1, -1): POST.add('fielding_set', 'flat', *(c+u*e*.775+n*e*1.9), 5.1, yw+e*math.pi/2, .55, d='kagaz_dikha_flyover')
            if i % 8 == 1: [POST.add('djp_dhol_janata_party', 'board', *(c+n*q), 7.45, yw+(math.pi if q > 0 else 0), 2.6, d='kagaz_dikha_flyover') for q in (-4.35, 4.35)]
    for j, e in ((0, -1), (-1, 1)):   # both ends hang in the air behind barricades, with the steel sticking out
        p, t = F[j], T[j]*(1 if T[j] @ (F[-1]-F[0]) > 0 else -1)*e; n = np.array((-t[1], t[0])); ck = chunk(*p)
        for q in np.arange(-3.9, 4., .42):
            for z in (6.5, 6.82): a = Vector((*(p+n*q), z)); ck.b.rod(a, a+Vector((*(t*rnd.uniform(.7, 1.6)), rnd.uniform(-.25, .1))), .018, 'terra', 4)
        [put('Barricade', *(p-t*1.2+n*q), math.atan2(n[1], n[0]), 6.92) for q in (-2.7, -.9, .9, 2.7)]
        for q in (-3.4, 3.4):   # scaffold under the open end
            for o in (.4, 2.0): a = p-t*o+n*q*(.24 if abs(q) > 5 else .25); ck.b.rod((*a, 0), (*a, 5.6), .035, 'grey', 5)
    # toll plaza in front of it
    t = T[0]*(1 if T[0] @ (F[-1]-F[0]) > 0 else -1); c = F[0]-t*13; yw = math.atan2(t[1], t[0]); n = np.array((-t[1], t[0])); W = 8.1
    for q in (-W, W): both(*(c+n*q), 0, .55, .55, 5.9, 'yellow', yw, bottom=False); chunk(*c).b.box(*(c+n*q), 0, .6, .6, .9, 'black', rot=yw)
    both(*c, 5.5, .5, 2*W, .45, 'dgrey', yw); both(*c, 7.5, .3, 2*W, .2, 'dgrey', yw); [put('B_toll_flat', *(c+t*e*.3), yw+e*math.pi/2, 6.72, 9.6) for e in (1, -1)]
    both(*c, 0, 2.6, 1.3, .22, kit.CONC, yw); both(*c, .22, 1.7, 1.15, 2.2, 'white', yw, front=None); chunk(*c).b.box(*c, 1.15, 1.74, 1.19, .75, 'glass', rot=yw); chunk(*c).b.box(*c, 2.42, 2.3, 1.7, .12, 'red', rot=yw)
    for e in (-1, 1): put('Barricade', *(c+t*e*3.1), yw+math.pi/2, .02, .8); POST.add('kadak_thunder_soda_billboard', 'roof', *(c+n*e*4.2+t*.05), 7.7, yw+e*math.pi/2, 4.6)
    # ---------------- Tadi-Paar Bridge: cables over the short road that crosses the nallah
    S = min((r for r in L['roads'] if r['name'] == '60 Feet Road'), key=lambda r: min(math.dist(p, D['tadi_paar_bridge']) for p in r['P'])); P = resample(S['P'], 1.); e = int(np.argmin(((P-D['tadi_paar_bridge'])**2).sum(1))); rng_ = P[:40] if e < len(P)/2 else P[-40:]; S_ = [i for i in range(len(rng_)) if not any(road[int((rng_[i][1]+v-layout.X0)/.5), int((rng_[i][0]+u-layout.X0)/.5)] for s in (1, -1) for u, v in [tuple(np.array((-(rng_[-1]-rng_[0])[1], (rng_[-1]-rng_[0])[0]))/math.dist(rng_[0], rng_[-1])*s*(S['w']/2+1.95))])]; a, b = rng_[S_[0]], rng_[S_[-1]]; t = (b-a)/math.dist(a, b); n = np.array((-t[1], t[0])); yw = math.atan2(t[1], t[0]); l = math.dist(a, b); H = 17.; q = S['w']/2+1.75; print('bridge', a.round(), b.round(), round(l))
    for p in (a, b):
        for s in (1, -1): both(*(p+n*s*q), 0, .8, .8, H, 'orange', yw, bottom=False); chunk(*p).b.box(*(p+n*s*q), 0, 1.3, 1.3, 1.0, kit.CONC, rot=yw)
        for z in (6.6, 11.5, H-.7): both(*p, z, .55, 2*q, .6, 'orange', yw, solid=False)
    top = lambda s, u: (a+t*u+n*s*q, 2.4+(H-2.4)*(2*u/l-1)**2)
    for s in (1, -1):
        for i in range(24):
            (p0, z0), (p1, z1) = top(s, l*i/24), top(s, l*(i+1)/24); chunk(*p0).b.rod((*p0, z0), (*p1, z1), .06, 'orange', 5)
            if i % 2 == 0 and z0 > .6: chunk(*p0).b.rod((*p0, .15), (*p0, z0), .02, 'grey', 4)
        for p, o in ((a, -1), (b, 1)): chunk(*p).b.rod((*(p+n*s*q), H-.2), (*(p+n*s*q+t*o*15), 6.8), .06, 'orange', 5)
        both(*((a+b)/2+n*s*q), .1, l-1, .12, .14, 'orange', yw, far=False); both(*((a+b)/2+n*s*q), .85, l-1, .1, .1, 'orange', yw, far=False)
    [POST.add('kadak_thunder_soda_billboard', 'board', *(p+t*o*.32), 9.6, yw+o*math.pi/2, 4.8) for p, o in ((a, -1), (b, 1))]
    # ---------------- arches with the party's board over three junctions
    for k in ('rada_chowk', 'bheja_fry_chowk', 'challan_chowk'):
        best = None
        for r in L['roads']:
            if r['w'] < 4.7: continue
            Q = resample(r['P'], 2.)
            for i in range(2, len(Q)-2):
                d = math.dist(Q[i], D[k]); u = Q[i+1]-Q[i-1]; u = u/np.linalg.norm(u); m = np.array((-u[1], u[0])); w = r['w']/2+.55
                if 8 < d < 95 and (best is None or d < best[0]) and all(at(*(Q[i]+m*s*w), road) == 0 and at(*(Q[i]+m*s*w)) in (layout.ROAD, layout.FREE) for s in (1, -1)): best = (d, Q[i], u, m, w)
        if not best: POST.notes.append(f'djp_dhol_janata_party: no room for an arch at {k}'); continue
        _, p, u, m, w = best; yw = math.atan2(u[1], u[0])
        for s in (1, -1): both(*(p+m*s*w), 0, .34, .34, 5.3, 'orange', yw, bottom=False); chunk(*p).b.box(*(p+m*s*w), 0, .4, .4, .8, 'maroon', rot=yw); placed.append(p+m*s*w)
        both(*p, 5.05, .22, 2*w+.5, .3, 'orange', yw, solid=False); chunk(*p).b.box(*p, 7.55, .16, 3.9, .1, 'green', rot=yw); [POST.add('djp_dhol_janata_party', 'board', *(p+u*s*.17), 6.46, yw+s*math.pi/2, 3.7, False) for s in (1, -1)]
    # ---------------- big soda boards along the ring road, legs on the sea side
    ring = [r for r in L['roads'] if r['name'] == layout.RING]; n_ = 0; ctr = np.mean(L['sea'], 0); last = []
    for r in ring:
        Q = resample(r['P'], 3.)
        for i in range(3, len(Q)-3):
            u = Q[i+1]-Q[i]; u = u/np.linalg.norm(u); m = np.array((-u[1], u[0])); m = m if (Q[i]-ctr) @ m > 0 else -m; p = Q[i]+m*(r['w']/2+4.0)
            if any(math.dist(p, x) < 330 for x in last) or any(at(*(p+m*o+u*v), road) for o in (-2, 0, 1) for v in (-1, 1)) or not inreg(*(p+m*.6)) or any(math.dist(k['at'], p) < 40 for k in L['crossings']): continue
            last.append(p); e = 1 if n_ % 2 else -1; yaw = math.atan2(u[1], u[0])+e*math.pi/2; POST.add('kadak_thunder_soda_billboard', 'gantry', *p, 0, yaw, 6.2, False); placed.append(p); f = local(p, yaw); [POST.solid(*f(q*6.2*.3, .12), .34, 6, yaw) for q in (-1, 1)]; n_ += 1
    print('ring boards', n_)
    # ---------------- plots
    def plot(name): s = L['sites'][name]; return local(s['at'], s['yaw']), s['yaw'], s['w'], s['d']
    f, a, w, d = plot('Tapri')   # Baba's tapri at Bhidu Naka: every big plan starts here
    put('Tapri', *f(-1.2, .65), a+math.pi); POST.add('baba_cutting_chai', 'board', *f(-1.2, -.42), 3.02, a, 2.75, False); [chunk(*f(0, 0)).b.rod((*f(-1.2+q, .1), 2.2), (*f(-1.2+q, -.3), 3.4), .03, 'dgrey', 4) for q in (-1.1, 1.1)]
    put('Bench', *f(1.7, .9), a); put('Bench', *f(2.2, -.9), a+math.pi/2); put('Drums', *f(-2.9, 1.4), a, 0, .8); put('Crates', *f(.6, 1.6), a); POST.add('game_baj_gaya', 'flat', *f(-1.2+.93, .6), 1.45, a+math.pi/2, .62); ck = chunk(*f(0, 0)).b
    ck.box(*f(.35, -.6), 0, .8, .5, .85, 'dgrey', rot=a); ck.box(*f(.35, -.6), .85, .86, .56, .04, 'silver', rot=a); ck.cyl(*f(.2, -.6), .89, .13, .22, 'silver', 12, .15); ck.cyl(*f(.52, -.6), .89, .1, .16, 'brass', 12, .11); [ck.cyl(*f(.12+.08*i, -.8), .89, .028, .08, 'terra', 6, .034) for i in range(6)]
    ck.quad([(*f(-1.2-.72, -.275), .96), (*f(-1.2+.72, -.275), .96), (*f(-1.2+.72, -.275), 1.93), (*f(-1.2-.72, -.275), 1.93)], kit.GOODS, (0, .25, 1, .97)); ck.box(*f(-1.2, -.45), .9, 1.56, .4, .05, 'wood', rot=a)   # shutter up: shelves and a counter
    [ck.cyl(*f(-1.75+.19*i, -.47), .95, .065, .2, ('brass', 'terra', 'silver')[i % 3], 10, .065) for i in range(6)]
    f, a, w, d = plot('Garage')   # Raju's open-fronted garage
    both(*f(0, d/2-.35), 0, w-.6, .2, 3.4, kit.OLD[2], a, bottom=False); [both(*f(q*(w/2-.4), .1), 0, .2, d-.9, 3.4, kit.BRICK3, a, bottom=False) for q in (-1, 1)]; both(*f(0, -.1), 3.4, w-.2, d-.3, .14, kit.TIN, a); [both(*f(q, -d/2+.55), 0, .22, .22, 3.4, 'blue', a, bottom=False) for q in (-w/2+.45, 0, w/2-.45)]; both(*f(0, -d/2+.5), 2.95, w-.4, .16, .45, 'blue', a, solid=False)
    POST.add('raju_denting_painting', 'board', *f(-2.4, -d/2+.28), 4.35, a, 4.7, False); POST.add('djd_desh_jugaad_dal', 'flat', *f(w/2-.27, -.4), 1.7, a+math.pi/2, .9); put('Taxi', *f(-2.7, .5), a-math.pi/2, .02); put('Scooter', *f(1.3, 1.2), a+.6, .02); put('Motorbike', *f(2.4, .9), a+.9, .02); put('Tyres', *f(4.1, 1.7), a); put('Drums', *f(4., -.6), a, 0, .8); g([(*f(-w/2, -d/2), .028), (*f(w/2, -d/2), .028), (*f(w/2, d/2), .028), (*f(-w/2, d/2), .028)], 'footpath')
    f, a, w, d = plot('Works')   # building site of the flyover
    put('Jcb', *f(-3.6, .6), a+math.pi+.25, .02); put('Bricks', *f(1.4, 2.6), a); put('Bricks', *f(2.9, 2.7), a+1); put('Bricks', *f(4.3, 2.4), a+.4); put('Sacks', *f(5.9, 2.2), a+.3); [put('Barricade', *f(q, -d/2+.5), a) for q in (.4, 2.5, 4.6, 6.6)]; [put('Cone', *f(q, -d/2-.6), a) for q in (-6, -3, 0, 3, 6)]; ck = chunk(*f(0, 0)).b
    for i in range(14): ck.rod((*f(1+i*.09, -.6), .12), (*f(1+i*.09, 1.9), .12), .02, 'terra', 4)
    [both(*f(q, .4), 0, 1.0, 1.0, 1.0+.5*(q == 4.2), kit.CONC, a) for q in (4.2, 5.6)]; [put('B_detour_flat', *f(q, -d/2+.42), a, 1.95, 2.6) for q in (5.4,)]; [ck.rod((*f(5.4+q, -d/2+.5), 0), (*f(5.4+q, -d/2+.5), 2.5), .035, 'yellow', 6) for q in (-1, 1)]
    # ---------------- Dabba Junction: autos and food in the forecourts, a public toilet, the foot bridge
    c = np.array(layout.STATION_AT); a = layout.STATION_YAW; f = local(c, a)
    for s in (1, -1):
        yaw = a if s < 0 else a+math.pi
        for i, (n, u) in enumerate((('AutoRickshaw', -13), ('AutoRickshaw', -9.8), ('AutoRickshaw', 9.8), ('AutoRickshaw', 13), ('FruitCart', -7), ('Stall', 6.8))): v = 33.5 if i < 4 else 29.5; p = f(u, s*v); (at(*p) == layout.YARD) and put(n, *p, yaw, .03)
        for u in (-34, -20, 20, 34): POST.flat.append((*f(u, s*18.62 if s > 0 else -17.35), 1.75, yaw if s < 0 else yaw, 'station'))
    put('FootBridge', *f(80, 0), a, 0, 1.1); put('ToiletBlock', *f(25, 27.2), a+math.pi); placed.append(f(25, 27))
    # ---------------- Peti Bunder: containers on the quay. Jugaad Jetty: a timber pier. Khatara Bunder: scrap
    def quay(k): r = min(ring, key=lambda r: min(math.dist(p, D[k]) for p in resample(r['P'], 4.))); Q = resample(r['P'], 2.); i = min(max(int(((Q-D[k])**2).sum(1).argmin()), 1), len(Q)-2); u = Q[i+1]-Q[i-1]; u = u/np.linalg.norm(u); m = np.array((-u[1], u[0])); return Q[i], u, m if (Q[i]-ctr) @ m > 0 else -m, r['w']/2
    p, u, m, h = quay('peti_bunder'); yw = math.atan2(u[1], u[0])
    for i in range(-5, 6):
        for z in range(1+(i*7 % 3 > 0)+(i % 4 == 0)):
            o = p+u*(i*6.5+z*.2)+m*(h+3.7)
            if inreg(*(o+m*1.2)) and not at(*(o-m*1.3), road): both(*o, z*2.6, 6.06, 2.3, 2.58, ('blue', 'maroon', 'orange', 'green', 'teal', 'red')[(i*5+z*3) % 6], yw, bottom=False); ck = chunk(*o).b; [ck.box(*(o+u*q-m*1.17), z*2.6+.12, .12, .05, 2.3, 'dgrey', rot=yw) for q in np.arange(-2.8, 2.9, .7)]; z == 0 and i % 2 == 0 and POST.add('fielding_set', 'flat', *(o-m*1.215+u*.35), 1.5, math.atan2(-m[0], m[1]), .62); placed.append(o)
    p, u, m, h = quay('jugaad_jetty'); yw = math.atan2(m[1], m[0]); q0 = p+m*(h+8)
    for i in range(20):
        o = q0+m*(i*2.2+1.5); chunk(*o).b.box(*o, -.35+.04*(i % 3), 2.05, 3.4, .12, kit.PLANK, rot=yw+rnd.gauss(0, .02)); [chunk(*o).b.cyl(*(o+u*s*1.6), -3.4, .13, 3.9+.5*(i % 2), 'wood', 7) for s in (1, -1)] if i % 2 == 0 else None
    p, u, m, h = quay('khatara_bunder'); [put(n, *(p+u*o+m*(h+3.4)), rnd.random()*6, 0, 1.) for n, o in (('Skip', -14), ('Drums', -9), ('Tyres', -5), ('Bags', -2), ('Skip', 4), ('Drums', 9), ('Tyres', 13))]
