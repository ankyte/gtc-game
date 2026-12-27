"""Makes every texture of the city from the photos in photos/ (run with: blender -b --factory-startup -P textures.py).
atlas.jpg is 8 cells wide and 16 high, 512 px a cell; one cell covers 4 m of wall. Rows 8-11 hold four big graffiti walls."""
import bpy, os, math, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, 'textures'); os.makedirs(OUT, exist_ok=True)
N = 512; R = np.random.default_rng(7)
def noise(n=N, beta=1.6, sx=1, sy=1):
    f = np.sqrt((np.fft.fftfreq(n)[:, None]*n*sy)**2+(np.fft.fftfreq(n)[None]*n*sx)**2); f[0, 0] = 1
    a = np.fft.ifft2(np.fft.fft2(R.standard_normal((n, n)))*f**-beta).real; a -= a.min(); return a/a.max()
def st(a, b, x): t = np.clip((x-a)/(b-a), 0, 1); return t*t*(3-2*t)
def mix(a, b, m): m = m[..., None] if np.ndim(m) == 2 else m; return a*(1-m)+b*m
C = lambda *c: np.array(c, float)
RGB = lambda *c: np.array(c, float)/255
Y, X = np.mgrid[0:N, 0:N]/N          # Y=0 is the top of the cell; every colour here is as seen on screen (sRGB)
flat = lambda c, n=N: np.ones((n, n, 3))*np.asarray(c, float)
lum = lambda a: a[..., 0]*.3+a[..., 1]*.59+a[..., 2]*.11

# ------------------------------------------------------------------ photos
_im = {}
def raw(name):
    if name not in _im:
        p = next(q for q in (f'{HERE}/photos/{name}.png', f'{HERE}/photos/{name}.jpg') if os.path.exists(q)); im = bpy.data.images.load(p); im.colorspace_settings.name = 'Non-Color'; w, h = im.size; a = np.empty(w*h*4, np.float32); im.pixels.foreach_get(a); _im[name] = a.reshape(h, w, 4)[::-1]; bpy.data.images.remove(im)
    if name == 'rust' and 'rust!' not in _im: _im['rust!'] = 1; _im[name] = _im[name]*np.array((.74, .72, .74, 1), np.float32)
    return _im[name]
def resize(a, w, h):
    im = bpy.data.images.new('r', a.shape[1], a.shape[0], alpha=True, float_buffer=True); b = np.ones((*a.shape[:2], 4), np.float32); b[..., :a.shape[2]] = a; im.pixels.foreach_set(b.ravel()); im.scale(w, h); o = np.empty(w*h*4, np.float32); im.pixels.foreach_get(o); bpy.data.images.remove(im); return o.reshape(h, w, 4)[..., :a.shape[2]].astype(float)
def photo(name, x0=0, y0=0, x1=1, y1=1, rot=0, w=N, h=N, alpha=False):
    """A part of a photo, given in fractions from its top left corner, stretched over a cell."""
    a = raw(name); H, W = a.shape[:2]; a = a[int(y0*H):int(y1*H), int(x0*W):int(x1*W)]; a = np.rot90(a, rot) if rot else a; a = resize(np.ascontiguousarray(a), w, h); return a if alpha else a[..., :3]
def detail(a, k=1.):   # a photo as brightness around 1
    l = lum(a); return 1+(l/l.mean()-1)*k
def filled(a):   # closes the ragged holes of a scan with the colours around them
    c, m = a[..., :3]*a[..., 3:], a[..., 3].copy(); m[m < .9] = 0; c = a[..., :3]*m[..., None]; lv = [(c, m)]
    while min(lv[-1][1].shape) > 2:
        c, m = lv[-1]; h, w = m.shape[0]//2*2, m.shape[1]//2*2; f = lambda q: (q[0:h:2, 0:w:2]+q[1:h:2, 0:w:2]+q[0:h:2, 1:w:2]+q[1:h:2, 1:w:2])/4; lv.append((f(c), f(m)))
    out = lv[-1][0]/np.maximum(lv[-1][1], 1e-5)[..., None]
    for c, m in lv[-2::-1]:
        up = resize(out, m.shape[1], m.shape[0]); k = np.minimum(m, 1)[..., None]; out = np.where(m[..., None] > 1e-5, c+up*(1-k), up)
    return out
def seamless(a, edge=.22):
    n = a.shape[0]; w = st(1-2*edge, 1, np.abs(np.linspace(-1, 1, n)))[:, None, None]; w = w if a.ndim == 3 else w[..., 0]
    a = a*(1-w)+np.roll(a, n//2, 0)*w; w = np.swapaxes(w, 0, 1); return a*(1-w)+np.roll(a, n//2, 1)*w

GRIME, MOSS = C(.17, .15, .125), C(.15, .16, .10)
def weather(c, k=1., foot=1.):
    """Monsoon streaks from above, splashed dirt and algae at the foot, and uneven fading."""
    c = c*(.90+.2*noise(beta=1.5)[..., None]); streak = st(.55, .9, noise(beta=1.15, sx=.45, sy=9))*(1-.75*Y); c = mix(c, GRIME, np.clip(streak*.62*k, 0, .8))
    c = mix(c, c*C(.80, .76, .68), st(.35, .8, noise(beta=1.9))*.55*k); f = st(.74, 1.03, Y+.24*(noise()-.5)); c = mix(c, GRIME*1.1, f*.62*foot); return mix(c, MOSS, st(.86, 1.03, Y+.2*(noise(beta=1.4)-.5))*.55*foot)
def plaster(col, dado=None, peel=.2, k=1., seed=0):
    """Painted plaster: hand-trowelled patches from the photos, flaking to cement and brick."""
    p1, p2 = photo('conc1', rot=seed % 4), photo('plas', rot=(seed+1) % 4); l = .55*(detail(p1, .8)-1)+.9*(detail(p2, 1.3)-1); c = flat(col)*(1+l)[..., None]; h = l*2+noise(beta=1)*.25
    if dado is not None: e = Y+.004*np.sin(X*40)+.006*noise(beta=1.2); d = st(.695, .70, e); c = mix(c, flat(dado)*(1+l*1.2)[..., None], d); c = mix(c, c*.55, (np.abs(e-.6975) < .004)*.7)
    q = .62*noise(beta=1.75)+.38*(lum(p1)-lum(p1).min())/np.ptp(lum(p1)); t = np.quantile(q, 1-peel); m = st(t-.004, t+.004, q); rim = st(t-.022, t-.004, q)*(1-m)
    under = photo('conc1', rot=(seed+2) % 4)*C(1.18, 1.13, 1.05)*1.15; deep = np.quantile(q, 1-peel*.32); b = st(deep-.004, deep+.004, q); under = mix(under, brickwork(seed), b); c = mix(c, c*1.12, rim*.6); c = mix(c, under, m); h = h-m*.9-b*.6
    ck = np.abs(noise(beta=1.5)-.5); c = mix(c, c*.35, (1-st(0, .0045, ck))*.8); h -= (1-st(0, .006, ck))*.6; return weather(c, k), h
def brickwork(seed=0):   # courses of real brick: the photo's bricks, laid in our own bond so that mortar lines stay level
    rows, cols = 26, 9; r = (Y*rows*2).astype(int); r2 = (Y*rows).astype(int); u = X*cols+(r2 % 2)*.5; fx, fy = u % 1, Y*rows % 1; b = photo('brick', .52, .50, .655, .97, 1); t = np.random.default_rng(seed).random((rows+1, cols+2, 3)); i = t[r2, u.astype(int)]
    c = (RGB(150, 84, 62)*(1-i[..., :1]*.45)+RGB(176, 120, 92)*(i[..., :1]*.45))*(.72+.5*i[..., 1:2])*detail(b, .8)[..., None]*(.8+.4*noise(beta=.9)[..., None]); m = np.maximum(1-st(.03, .07, np.minimum(fx, 1-fx)), 1-st(.07, .15, np.minimum(fy, 1-fy))); return mix(c, photo('conc1')*1.25, m)
def brick(part=0, seed=1):
    c = brickwork(seed); h = lum(c)*2
    if part: q = noise(beta=1.8); m = st(.47, .485, q); p = photo('conc1', rot=1)*C(1.32, 1.26, 1.15)*1.12; c = mix(c, p, m); h = h*(1-m)+1.8*m
    return weather(c), h
def sheet(part=0, tint=(1, 1, 1), rust=.2, paint=None, k=1.):
    """Corrugated iron: photographed sheets turned so that the ribs run down, with rust from the rust photo."""
    a = photo('tin', .05, .05+.02*part, .47, .97, 1) if part < 2 else photo('tin', .54, .17, .93, .82, 1); r = photo('rust', .1, .1, .7, .7, part % 4); ribs = .5+.5*np.sin(X*30*2*math.pi); c = a*C(*tint)*(.80+.28*ribs[..., None])
    if paint is not None: c = mix(c, flat(paint)*detail(a, 1.1)[..., None]*(.78+.3*ribs[..., None]), st(.30, .36, noise(beta=1.6)+.12)*.93)
    q = noise(beta=1.5, sx=1.3, sy=.6); t = np.quantile(q, 1-rust); c = mix(c, r*(.62+.4*ribs[..., None]), st(t-.05, t+.05, q)*.88)
    for y in (.345, .67): e = Y+.004*np.sin(X*30); c = mix(c, c*.35, (np.abs(e-y) < .0035)*.9); c = mix(c, c*.72, st(.03, 0, e-y)*(e > y))
    return c*k, ribs*2.4+lum(a)
def tarp(col, patch=0):
    a = photo('tarp', .04, .04, .96, .96); c = flat(col)*detail(a, 1.0)[..., None]*(.8+.4*noise(beta=2)[..., None])
    if patch:
        for _ in range(7):
            x, y, w, h = R.random(4)*[.8, .8, .3, .3]+[0, 0, .08, .08]; q = (X > x) & (X < x+w) & (Y > y) & (Y < y+h); c[q] = c[q]*.35+C(*[(.25, .45, .68), (.68, .64, .55), (.10, .10, .11), (.66, .47, .24)][R.integers(4)])*.55
    return mix(c, C(.42, .38, .31), st(.5, .9, noise())*.4), lum(a)*5
def door(tint=(1, 1, 1), steel=0):
    c = photo('steel', .015, .01, .455, .99)*C(*tint) if steel else photo('door', .262, .33, .725, .965)*C(*tint); c = mix(c, GRIME, st(.8, 1.05, Y+.15*(noise()-.5))*.6)
    e = np.minimum(X, 1-X) < .035; c[e] *= .55; c[(Y < .02)] *= .5; return c, lum(c)*3
def window(frame, kind=0, shut=0):
    f = C(*frame); g = mix(flat((.055, .065, .07)), C(.26, .30, .32), st(.45, .85, noise(beta=2.1))*.55); g = mix(g, C(.45, .40, .33), st(.55, .95, noise(beta=1.6))*.35); c = g; h = np.zeros((N, N)); tex = detail(photo('wood', .03, .52, .20, .70), .7)[..., None]
    if kind != 2: cur = X < .27+.05*np.sin(Y*9); c[cur] = (C(.50, .27, .24)*(.62+.38*np.sin(X*150)[..., None]))[cur]
    for x in ((.5,) if kind else (.36, .68)): q = np.abs(X-x) < .018; c[q] = (f*tex)[q]; h[q] = .8
    for y in (.32,): q = np.abs(Y-y) < .015; c[q] = (f*tex)[q]; h[q] = .8
    if shut: q = X > .5; lv = (Y*18) % 1; c[q] = (f*tex*(.55+.55*lv[..., None]))[q]; h[q] = (1+lv)[q]
    if kind != 1: q = (np.abs((X*11) % 1-.5) > .465) | (np.abs((Y*4) % 1-.5) > .485); c[q] = C(.20, .17, .15); h[q] = 1.4    # iron bars
    e = np.minimum(X, 1-X) < .055; e |= np.minimum(Y, 1-Y) < .05; c[e] = (f*tex)[e]; h[e] = 1.7; s = Y > .945; c[s] = C(.55, .53, .49); c = mix(c, c*.35, st(.12, .05, Y)*(1-e)*.9); return mix(c, GRIME, st(.6, .95, noise(beta=1.4))*.4), h
def shutter(col, rust=.14):
    a = photo('steel', .48, .02, .72, .42); s = (Y*34) % 1; rib = st(0, .35, s)*(1-st(.75, 1, s)); c = flat(col)*detail(a, .9)[..., None]*(.58+.5*rib[..., None]); q = noise(beta=1.4); t = np.quantile(q, 1-rust); c = mix(c, photo('rust', .2, .2, .7, .7)*(.6+.5*rib[..., None]), st(t-.05, t+.05, q)*.85); c[Y > .955] = C(.22, .22, .22); return weather(c, .7, .7), rib*2.2
def goods():
    """The open front of a kirana shop: hanging strips of sachets over five shelves of packets, bottles, jars, tins and boxes. Drawn at twice the size."""
    n = 2*N; r = np.random.default_rng(23); c = np.ones((n, n, 3))*C(.105, .085, .07); h = np.zeros((n, n)); L = C(.86, .10, .09), C(.93, .70, .12), C(.09, .24, .55), C(.08, .42, .22), C(.92, .90, .84), C(.90, .42, .08), C(.45, .16, .42), C(.10, .50, .58), C(.80, .78, .74), C(.62, .32, .16), C(.94, .55, .62)
    pick = lambda: L[r.integers(len(L))]
    def put(x0, y0, x1, y1, a, m=None):
        x0, y0, x1, y1 = int(x0), int(y0), int(x1), int(y1)
        if x1 > n or x0 < 0 or x1-x0 < 3 or y1-y0 < 3: return None
        q = c[y0:y1, x0:x1]; m = 1 if m is None else m[..., None]; q[:] = q*(1-m)+a*m; return q
    def grid(w, t): return np.mgrid[0:t, 0:w][0]/t, np.mgrid[0:t, 0:w][1]/w     # v from the top, u from the left
    def lettering(a, u, v, y, k, ink):      # a line of print too small to read
        row = abs(v-y) < k; a[row & (np.sin(u*r.uniform(30, 60)+r.random()*9) > -.35) & (abs(u-.5) < r.uniform(.25, .4))] = ink
    def packet(w, t, k, k2, seed):
        v, u = grid(w, t); a = np.ones((t, w, 3))*k; a[(np.hypot((u-.5)*w/t*1.2, v-.42) < .24)] = k2; a[abs(v-.80) < .05] = k2*.9+.05
        if w > 45: lettering(a, u, v, .42, .05, k*.55); lettering(a, u, v, .66, .03, k2)
        else: a[(np.hypot((u-.5)*w/t*1.2, v-.42) < .13)] = k*.8
        a[v < .22] = a[v < .22]*.5+k2*.5; a *= (.80+.30*np.sin(u*3.1)+.16*np.sin(u*13+v*5+seed))[..., None]; a[(v < .045) | (v > .955)] *= .72; return np.clip(a, 0, 1)
    def tube(w, t, k, k2, cap, neck=0):
        v, u = grid(w, t); s = .38+.72*np.sin(np.clip(u*1.05, 0, 1)*3.1)**.8; a = np.ones((t, w, 3))*k; b = (v > .42) & (v < .78); a[b] = k2; lettering(a, u, v, .58, .05, k*.5); a[v < .13] = cap; a = a*s[..., None]+.30*(abs(u-.28) < .05)[..., None]; m = np.ones((t, w)); m[(v < .34) & (abs(u-.5) > .5-neck*np.clip((.34-v)/.16, 0, 1))] = 0; return np.clip(a, 0, 1), m
    def box(w, t, k, k2):
        v, u = grid(w, t); a = np.ones((t, w, 3))*k; a[(v > .22) & (v < .62) & (u > .08) & (u < .92)] = k2; lettering(a, u, v, .36, .07, k*.8); lettering(a, u, v, .52, .03, k*.6); a[(u < .035) | (v < .03)] = np.clip(k*1.25, 0, 1); a[(u > .965)] = k*.55; return a*(1-.18*v[..., None])
    shelves = [330, 500, 665, 835, 1010]; top = 176
    for s0, y1 in zip([top]+shelves[:-1], shelves):
        g = np.linspace(0, 1, y1-s0)[:, None, None]; c[s0:y1] *= .35+.75*g; x = 6; room = y1-s0-20
        while x < n-16:
            kind, k, k2, cap = r.integers(6), pick(), pick(), pick(); k = k*(.72+.28*r.random()); k2 = k2 if abs(k2-k).sum() > .5 else C(.95, .93, .88); t = int(room*r.uniform(.50, .90)); w = int({0: .62, 1: .62, 2: .34, 3: .58, 4: .5, 5: 1.15}[int(kind)]*t*r.uniform(.85, 1.15)); m = None
            for q in range(int(r.integers(2, 6))):
                jx, jt = int(r.integers(0, 4)), int(r.integers(-5, 3)); tt = max(20, t+jt); y0 = y1-12-tt
                if kind < 2: a = packet(w, tt, k, k2, q)
                elif kind == 2: a, m = tube(w, tt, k, k2, cap, .30)
                elif kind == 3: a, m = tube(w, tt, C(.72, .52, .26) if q % 2 else C(.78, .66, .42), C(.80, .68, .46), C(.75, .08, .07) if x % 3 else C(.1, .3, .6), .04); a *= (.85+.3*r.random((tt, w, 1)))      # a jar of biscuits or sweets
                elif kind == 4: a, m = tube(w, tt, k, k2, C(.72, .72, .70), 0)
                else: a = box(w, tt, k, k2)
                if x+w+jx > n-6: x = n; break
                c[max(y0-8, s0):y1-12, x+jx+w:x+jx+w+7] *= .45; put(x+jx, y0, x+jx+w, y1-12, a, m); h[y0:y1-12, x+jx:x+jx+w] = 1; x += w+jx+1
            x += int(r.integers(0, 14))
        c[y1-12:y1-8] = C(.60, .46, .31); c[y1-8:y1] = C(.36, .26, .17); h[y1-12:y1] = 1.6
        for q in range(int(r.integers(2, 5))): put(*(lambda a: (a, y1-11, a+34, y1+5))(int(r.integers(0, n-40))), C(.93, .90, .55))
    c[:12] = C(.34, .25, .17); x = 5; c[12:top] *= .55
    while x < n-40:      # the strips hang in bunches, each strip one brand
        w, k, k2, t = int(r.integers(26, 40)), pick(), pick(), int(r.integers(26, 38)); k2 = k2 if abs(k2-k).sum() > .5 else C(.95, .93, .88)
        for q in range(int(r.integers(1, 4))):
            if x+w > n-4: break
            for e in range(int(r.integers(3, 6))):
                if 12+(e+1)*t < top+40: put(x, 12+e*t, x+w-3, 12+(e+1)*t-2, packet(w-3, t-2, k, k2, q+e)*(.78+.22*r.random())); h[12+e*t:12+(e+1)*t-2, x:x+w-3] = 2
            x += w
        x += int(r.integers(2, 22))
    c = c*.84+lum(c)[..., None]*.10+C(.022, .018, .012); return resize(c, N, N)*(.86+.2*noise()[..., None]), resize(h[..., None], N, N)[..., 0]

def facade(col, glass, bal=0, seed=0):
    c, h = plaster(col, peel=.05, seed=seed); g = flat(glass)*(.6+.9*noise(beta=2)[..., None])
    for x in (.09, .57):
        q = (X > x) & (X < x+.34) & (Y > .20) & (Y < .62); c[q] = g[q]; h[q] = -1; cur = q & (X > x+.02) & (X < x+.10); c[cur] = (C(*[(.62, .52, .40), (.45, .55, .58), (.66, .38, .34)][(seed+int(x > .3)) % 3])*(.7+.3*np.sin(X*200)[..., None]))[cur]; c[q & (Y < .27)] *= .45
        e = q & ((np.abs(X-x-.17) < .008) | (X < x+.015) | (X > x+.325) | (Y < .215) | (Y > .605)); c[e] = (.62, .61, .57); h[e] = 0; q = (X > x-.03) & (X < x+.37) & (Y > .155) & (Y < .19); c[q] = (.60, .59, .55); h[q] = 1.5; q = (X > x-.03) & (X < x+.37) & (Y > .19) & (Y < .20); c[q] *= .4
        if (seed+int(x > .3)) % 3 == 0: ax = x+.10; q = (X > ax) & (X < ax+.17) & (Y > .66) & (Y < .80); a = photo('yard', .253, .765, .408, .965); jx, jy = np.clip(((X-ax)/.17*N).astype(int), 0, N-1), np.clip(((Y-.66)/.14*N).astype(int), 0, N-1); c[q] = a[jy, jx][q]; h[q] = 1.6; c = mix(c, GRIME, ((X > ax+.02) & (X < ax+.15) & (Y > .80))*(1-st(.8, 1, Y))*.6)
        if bal: q = (X > x-.03) & (X < x+.37) & (Y > .42) & (Y < .68) & ((((X*52) % 1) < .22) | (np.abs(Y-.43) < .008) | (np.abs(Y-.67) < .01)); c[q] = (.24, .22, .21); h[q] = 1
    c[Y > .97] *= .6; return c, h
def concrete(k=1., roof=0):
    a = photo('conc1', rot=roof) if not roof else photo('conc1', rot=2)*.6+photo('conc2', rot=1)*.55; c = a*C(1.16, 1.12, 1.04)*k; h = lum(a)*3
    if roof: c = mix(c, C(.21, .20, .17), st(.45, .75, noise(beta=1.9))*.7); c = mix(c, MOSS*1.4, st(.6, .85, noise(beta=1.7))*.5)
    return c*(.85+.3*noise(beta=1.4)[..., None]), h
def cloth():
    c = np.zeros((N, N, 3)); pal = [(.70, .30, .32), (.33, .48, .66), (.82, .70, .40), (.87, .85, .80), (.38, .58, .48), (.66, .44, .58), (.80, .54, .34), (.40, .34, .50)]
    for i in range(8): c[:, i*64:(i+1)*64] = pal[i]
    p = (np.sin(Y*90)*np.sin(X*220) > .75); c[p] = c[p]*.5+.35; f = noise(beta=1.8, sx=1, sy=.2); return c*(.7+.5*f[..., None]), f*4
def palette():   # 8x8 flat swatches, linear values
    P = [(.02,.02,.022),(.08,.08,.08),(.28,.28,.27),(.62,.61,.57),(.70,.46,.05),(.40,.05,.04),(.05,.15,.32),(.06,.22,.11),
         (.18,.12,.075),(.34,.18,.11),(.10,.20,.05),(.16,.29,.07),(.23,.33,.10),(.66,.27,.07),(.07,.29,.30),(.44,.24,.33),
         (.03,.035,.04),(.40,.33,.22),(.5,.5,.52),(.16,.11,.075),(.62,.62,.63),(.28,.06,.05),(.42,.35,.12),(.10,.24,.46)]
    c = np.zeros((N, N, 3)); s = lambda c: 1.055*np.array(c)**(1/2.4)-.055
    for i in range(64): c[(i//8)*64:(i//8+1)*64, (i % 8)*64:(i % 8+1)*64] = s(P[i % len(P)])
    return c, np.zeros((N, N))
def tiles(col, n=16):
    e = ((X*n % 1) < .07) | ((Y*n % 1) < .07); t = np.random.default_rng(5).random((n, n))[(Y*n).astype(int), (X*n).astype(int)]; c = flat(col)*(.86+.2*t[..., None]); c[e] = .55; return weather(c, .6), 1-e.astype(float)
def posters(seed=0):
    c, h = plaster(RGB(190, 182, 160), seed=seed); pal = [(.86, .82, .70), (.80, .40, .30), (.90, .78, .35), (.45, .60, .70), (.92, .91, .88), (.60, .70, .50)]
    for _ in range(26):
        x, y = R.integers(0, 420), R.integers(60, 400); w, t = R.integers(50, 90), R.integers(65, 110); k = C(*pal[R.integers(6)])*(.8+.2*R.random()); torn = noise()[y:y+t, x:x+w] < .72; q = c[y:y+t, x:x+w]; q[torn] = k
        for j in range(int(t/14)): r = q[6+j*13:12+j*13, 6:w-6-int(R.integers(0, 20))]; r[:] = r*.45+k*.12*(j % 2)
        if R.random() < .6: q[int(t*.2):int(t*.62), int(w*.2):int(w*.8)] *= C(*(.5+.5*R.random(3)))*.75
    return weather(c), h
def whole(a, k=1.): return weather(a, k, .5*k), lum(a)*3
def graffiti(name, box, seed=0, w=2048, h=1024):
    a = raw(name).copy(); H, W = a.shape[:2]
    if name == 'portrait':   # two rude words sprayed near the top are papered over with plain wall from further down
        x0, x1, y0, y1 = 1280, 1735, 128, 232; sx, sy = 1545, 318; m = np.minimum(np.minimum(np.arange(y1-y0), (y1-y0-1-np.arange(y1-y0)))[:, None]/14, np.minimum(np.arange(x1-x0), (x1-x0-1-np.arange(x1-x0)))[None]/18).clip(0, 1)[..., None]; a[y0:y1, x0:x1] = a[y0:y1, x0:x1]*(1-m)+a[sy:sy+y1-y0, sx:sx+x1-x0]*m; a[y0:y1, x0:x1, 3] = 1
    x0, y0, x1, y1 = box; a = filled(a[int(y0*H):int(y1*H), int(x0*W):int(x1*W)].astype(float)); a = resize(a, w, h); y, x = np.mgrid[0:h, 0:w]; y = y/h; n = resize(noise()[..., None].repeat(3, 2), w, h)[..., 0]; a = mix(a, GRIME, st(.84, 1.05, y+.16*(n-.5))*.55); a = mix(a, GRIME, (1-st(0, .07, y+.05*n))*.45); return a, lum(a)*2.2

def signs():
    """Fictional shop boards, rendered from real text (kept to letters that need no complex shaping)."""
    T = [('SHREE GANESH STORES', 'KIRANA & GENERAL'), ('GHEE TOWN LEATHER', None), ('चाय', 'CUTTING CHAI  RS 10'), ('A-1 TAILORS', None), ('पापड', 'HOME MADE PAPAD'), ('MOBILE REPAIR', 'RECHARGE & SIM'),
         ('वडापाव', 'VADA PAV CENTRE'), ('NEW LUCKY HAIR SALON', None), ('ROYAL SCRAP TRADERS', 'PLASTIC • METAL • PAPER'), ('दवाखाना', 'CLINIC'), ('KUMBHAR POTTERY', 'मटका'), ('STAR BIRYANI', 'HALAL'),
         ('SAI STEEL & HARDWARE', None), ('बाजार', 'GENERAL STORE'), ('FASHION BAGS & BELTS', 'WHOLESALE'), ('PCO  XEROX  PRINT', None)]
    K = [((.55,.02,.02),(1,.85,.1)),((.05,.03,.02),(.9,.6,.2)),((.9,.55,.02),(.35,.01,.01)),((.02,.08,.4),(1,1,1)),((.85,.8,.65),(.5,.02,.02)),((.02,.3,.15),(1,1,.9)),((.75,.12,.01),(1,1,.85)),((.3,.02,.25),(1,.9,.95)),
         ((.85,.75,.05),(.02,.05,.3)),((.9,.9,.9),(.6,.01,.01)),((.3,.09,.03),(1,.85,.65)),((.01,.22,.08),(1,.8,.1)),((.05,.2,.5),(1,.9,.1)),((.85,.3,.02),(1,1,1)),((.02,.02,.03),(.9,.75,.35)),((.9,.88,.1),(.6,.02,.02))]
    bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene
    lat = bpy.data.fonts.load('/System/Library/Fonts/Supplemental/Arial Bold.ttf'); dev = bpy.data.fonts.load('/System/Library/Fonts/Supplemental/DevanagariMT.ttc')
    def em(c):
        m = bpy.data.materials.new('e'); m.use_nodes = True; t = m.node_tree; t.nodes.clear(); e = t.nodes.new('ShaderNodeEmission'); o = t.nodes.new('ShaderNodeOutputMaterial')
        e.inputs[0].default_value = (*c, 1); t.links.new(e.outputs[0], o.inputs[0]); return m
    def rect(x, y, w, h, z, m):
        me = bpy.data.meshes.new('r'); me.from_pydata([(x-w/2, y-h/2, z), (x+w/2, y-h/2, z), (x+w/2, y+h/2, z), (x-w/2, y+h/2, z)], [], [(0, 1, 2, 3)]); me.materials.append(m); s.collection.objects.link(bpy.data.objects.new('r', me))
    def text(tx, x, y, W, H, m):
        c = bpy.data.curves.new('t', 'FONT'); c.body = tx; c.font = dev if any(ord(q) > 0x900 and ord(q) < 0x980 for q in tx) else lat
        c.materials.append(m); o = bpy.data.objects.new('t', c); s.collection.objects.link(o); bpy.context.view_layer.update()
        b = [o.bound_box[i] for i in (0, 6)]; w, h = b[1][0]-b[0][0], b[1][1]-b[0][1]; k = min(W/w, H/h); o.scale = (k, k, 1); o.location = (x-k*(b[0][0]+w/2), y-k*(b[0][1]+h/2), .1)
    for i, ((a, b), (bg, fg)) in enumerate(zip(T, K)):
        x, y = (i % 4)*4+2, 3.5-(i//4); B, F = em(bg), em(fg); rect(x, y, 4, 1, 0, F); rect(x, y, 3.88, .88, .05, B)
        if b: text(a, x, y+.14, 3.5, .44, F); text(b, x, y-.27, 3.3, .17, F)
        else: text(a, x, y, 3.5, .48, F)
    cam = bpy.data.cameras.new('c'); cam.type = 'ORTHO'; cam.ortho_scale = 16; o = bpy.data.objects.new('c', cam); s.collection.objects.link(o); o.location = (8, 2, 5); s.camera = o
    s.render.engine = 'CYCLES'; s.cycles.samples = 6; s.cycles.use_denoising = False; s.render.resolution_x, s.render.resolution_y = 4096, 1024
    s.view_settings.view_transform = 'Standard'; s.render.filepath = os.path.join(OUT, '_signs.png'); bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(s.render.filepath); a = np.empty(4096*1024*4, np.float32); im.pixels.foreach_get(a); os.remove(s.render.filepath); a = a.reshape(1024, 4096, 4)[::-1, :, :3].astype(float)
    g = np.tile(np.concatenate([noise(beta=1.3), noise(beta=1.3)], 0), (1, 8)); a = a*.80+.09; a = mix(a, C(.36, .32, .27), st(.5, .9, g)*.45); r = np.tile(noise(beta=1.5), (2, 8)); return mix(a, C(.36, .22, .14), st(.74, .9, r)*.7)   # sun-bleached, dusty and rusting

def save(name, a, h=None, scale=2.):
    def w(nm, px, q):
        im = bpy.data.images.new(nm, px.shape[1], px.shape[0]); b = np.ones((*px.shape[:2], 4), np.float32); b[..., :3] = np.clip(px[::-1], 0, 1); im.pixels.foreach_set(b.ravel()); im.filepath_raw = os.path.join(OUT, nm+'.jpg'); im.file_format = 'JPEG'; im.save(quality=q); bpy.data.images.remove(im)
    w(name, a, 91)
    if h is not None: dx = (np.roll(h, -1, 1)-np.roll(h, 1, 1))*scale; dy = (np.roll(h, -1, 0)-np.roll(h, 1, 0))*scale; n = np.stack([-dx, dy, np.ones_like(h)], -1); w(name+'_normal', n/np.linalg.norm(n, axis=-1, keepdims=True)*.5+.5, 92)

def atlas():
    S = signs(); sea, sky, pink, ochre, mint, cream, grey, terra = RGB(142, 176, 162), RGB(146, 176, 198), RGB(204, 160, 150), RGB(206, 172, 112), RGB(168, 188, 148), RGB(214, 200, 168), RGB(190, 187, 178), RGB(186, 128, 98); W = lambda n, *b, **k: photo(n, *b, **k)
    cells = {0: [plaster(c, peel=p, seed=i) for i, (c, p) in enumerate(((sea, .16), (sky, .10), (pink, .14), (ochre, .12), (mint, .18), (cream, .08), (grey, .20), (terra, .14)))],
        1: [plaster(c, RGB(*d), peel=p, seed=i+3) for i, (c, d, p) in enumerate(((sea, (120, 72, 62), .10), (sky, (72, 92, 124), .12), (pink, (124, 72, 78), .10), (cream, (86, 118, 92), .08), (mint, (74, 106, 86), .12), (grey, (92, 118, 140), .10), (RGB(200, 194, 182), (132, 126, 118), .14), (RGB(188, 172, 194), (110, 88, 122), .10)))],
        2: [brick(0), brick(1), sheet(0, rust=.62, k=.95), sheet(1, rust=.13), sheet(0, rust=.18, paint=RGB(92, 128, 164)), sheet(1, (1.05, 1.0, .92), rust=.03, k=.9), tarp(RGB(66, 112, 168)), tarp(RGB(74, 76, 80), 1)],
        3: [door(), door((.92, .72, .55)), window(RGB(110, 142, 140)), window(RGB(132, 104, 78), 0, 1), shutter(RGB(166, 170, 170)), shutter(RGB(100, 132, 158)), sheet(2, rust=.12, paint=RGB(108, 136, 110)), goods()],
        6: [concrete(), concrete(.95, 1), tarp(RGB(196, 188, 164)), whole(W('items', .635, .30, .965, .58), .6), tarp(RGB(40, 41, 44)), concrete(1.45), cloth(), whole(flat(RGB(178, 112, 78))*detail(W('conc1'), .7)[..., None], .4)],
        7: [palette(), facade(cream, RGB(52, 62, 70), seed=0), facade(RGB(172, 186, 190), RGB(50, 60, 68), 1, seed=1), facade(RGB(206, 178, 152), RGB(54, 62, 66), 1, seed=2), tiles(RGB(128, 164, 142)), tiles(RGB(206, 134, 88)), posters(), whole(W('wood', .03, .52, .42, .70), .7)],
        12: [door((.72, 1.02, .82)), door((1.05, .62, .50)), door((1, 1, 1), 1), door((.72, .86, 1.0), 1), window(RGB(206, 202, 190), 1), window(RGB(86, 112, 146)), window(RGB(150, 144, 132), 2), whole(W('yard', .253, .765, .408, .965), .2)],
        13: [shutter(RGB(120, 146, 122), .22), shutter(RGB(172, 120, 96), .2), shutter(RGB(186, 180, 160), .3), sheet(2, rust=.10), whole(W('yard', .485, .545, .995, .665), .5), whole(W('wood', .15, .735, .82, .985), .7), whole(W('yard', .515, .195, .875, .54), .5), whole(W('items', .01, .012, .325, .275), .3)],
        14: [plaster(c, d, peel=p, k=1.5, seed=i+5) for i, (c, d, p) in enumerate(((cream, None, .34), (sky, None, .36), (RGB(176, 172, 160), None, .45), (sea, None, .38), (pink, None, .34), (ochre, None, .32), (RGB(222, 214, 196), RGB(150, 92, 74), .24), (RGB(164, 166, 160), RGB(98, 100, 98), .30)))],
        15: [facade(RGB(214, 206, 188), RGB(48, 58, 64), 1, 3), facade(sea, RGB(50, 60, 66), 0, 4), facade(RGB(186, 182, 174), RGB(46, 54, 60), 1, 5), facade(pink, RGB(52, 60, 66), 0, 0), posters(3), brick(1, 4), whole(resize(filled(raw('portrait')[250:500, 1690:1940].astype(float)), N, N), .8), whole(W('wood', .36, .40, .66, .49), .5)]}
    A = np.zeros((8192, 4096, 3), np.float32); H = np.zeros((8192, 4096), np.float32)
    for r, row in cells.items():
        for c, (a, h) in enumerate(row): A[r*N:(r+1)*N, c*N:(c+1)*N] = a; H[r*N:(r+1)*N, c*N:(c+1)*N] = h-h.mean()
    A[4*N:6*N] = S
    for i, (n, b) in enumerate((('portrait', (.02, .05, .94, .86)), ('urban', (.02, .05, .985, .945)), ('concrete', (.05, .06, .95, .985)), ('mural', (.01, .03, .97, .975)))): x, y = (i % 2)*2048, 4096+(i//2)*1024; A[y:y+1024, x:x+2048], H[y:y+1024, x:x+2048] = graffiti(n, b)
    save('atlas', A, H, .9)
def ground():
    global Y, X
    n = 1024; Y, X = np.mgrid[0:n, 0:n]/n; no = lambda **k: noise(n, **k); P = lambda *a, **k: photo(*a, w=n, h=n, **k)
    def fin(nm, c, h, s=1.5): save(nm, c, h, s)
    a = seamless(P('road', .06, .10, .44, .29)); c = flat(RGB(104, 101, 96), n)*detail(a, 1.5)[..., None]; p = no(beta=1.8); t = np.quantile(p, .90); m = st(t-.004, t+.004, p); c = mix(c, flat(RGB(74, 73, 72), n)*detail(a, .8)[..., None], m*.9); c = mix(c, RGB(142, 130, 112), st(.52, .9, no(beta=1.5))*.42); ck = np.abs(no(beta=1.4)-.5); c = mix(c, c*.35, (1-st(0, .0035, ck))*.85); o = no(beta=1.9); c = mix(c, c*.62, st(.72, .82, o)*.7); fin('asphalt', c, lum(a)*5+m*.8-(1-st(0, .004, ck))*1.2)
    def slabs(nx, ny, base, off=0, gap=.004):
        r = (Y*ny).astype(int); u = X*nx+off*(r % 2); m = np.minimum(np.minimum(u % 1, 1-u % 1)/nx, np.minimum(Y*ny % 1, 1-Y*ny % 1)/ny); e = 1-st(gap*.4, gap, m); t = np.random.default_rng(9).random((ny, nx+1))[r, u.astype(int) % nx]; c = base*(.84+.3*t)[..., None]; c = mix(c, RGB(66, 60, 52), e*.8); c = mix(c, RGB(92, 84, 70), st(.45, .85, no(beta=1.7))*.5); c = mix(c, RGB(84, 88, 66), e*st(.45, .7, no(beta=1.6))*.7); return c, 1.5-e*1.5+lum(base)*2
    s = seamless(P('slabs', .03, .03, .97, .97)); q = seamless(P('conc1')); fin('lane', *slabs(6, 9, flat(RGB(140, 132, 119), n)*(.5*detail(s, .7)+.5*detail(q, .9))[..., None], .5, .005)); q2 = seamless(P('conc1', rot=1)); r = (Y*20).astype(int); fin('footpath', *slabs(10, 20, (flat(RGB(146, 136, 122), n)*(1-.0*r)[..., None])*detail(q2, .9)[..., None], .5))
    d = seamless(P('mud', .02, .10, .98, .93), .3); fin('dirt', d*C(1.02, .96, .88), lum(d)*7)
    # railway ballast: broken stone, rusty from brake dust, with rubbish trodden in
    nb = 46; rg = np.random.default_rng(5); ox, oy, tn, br = [rg.random((nb, nb)) for _ in range(4)]; cx, cy = (X*nb).astype(int), (Y*nb).astype(int); d1 = np.full((n, n), 9.); d2 = d1.copy(); who = np.zeros((n, n), int); wx = X*nb+(no(beta=1.2)-.5)*.5; wy = Y*nb+(no(beta=1.2)-.5)*.5
    for a_ in (-1, 0, 1):
        for b_ in (-1, 0, 1): i_, j_ = (cy+b_) % nb, (cx+a_) % nb; q = np.maximum(abs(wx-(cx+a_+.5+(ox[i_, j_]-.5)*.8)), abs(wy-(cy+b_+.5+(oy[i_, j_]-.5)*.8))*.9)+.35*np.hypot(wx-(cx+a_+.5+(ox[i_, j_]-.5)*.8), wy-(cy+b_+.5+(oy[i_, j_]-.5)*.8)); m = q < d1; d2 = np.where(m, d1, np.minimum(d2, q)); who = np.where(m, i_*nb+j_, who); d1 = np.where(m, q, d1)
    gap = st(.0, .26, d2-d1); tint = tn.ravel()[who][..., None]; c = (RGB(128, 118, 106)*(1-tint)+RGB(98, 82, 68)*tint)*(.62+.75*br.ravel()[who])[..., None]*detail(q2, 1.2)[..., None]; c = mix(c*.26, c, gap); c = mix(c, RGB(92, 66, 46)*.9, st(.5, .9, no(beta=1.7))*.45); fin('ballast', c, gap*4+br.ravel()[who]*1.5+lum(q2)*1.5, 2.)
    # photo grain that the game's wall shader repeats every couple of metres, brightness only: plaster, concrete, dirt and leaks in one picture
    pl, co, le = seamless(P('plas')), seamless(P('conc1')), no(beta=1.15, sx=.45, sy=9); g = lambda a, k: np.clip(.5+(detail(a, k)-1)*.9, 0, 1); save('grain', np.stack([g(pl, 3.2), g(co, 1.3), le], -1), lum(pl)*6+lum(co)*3, 1.4)
    # wear of the ground, one picture for 26 m of street, laid over every road and pavement by the game's shader: red = cracks and joints, green = dust and mud, blue = tar patches, oil and betel stains
    n2 = 2048; no2 = lambda **k: noise(n2, **k); y2, x2 = np.mgrid[0:n2, 0:n2]/n2; rg = np.random.default_rng(41); worn = no2(beta=1.7); web = np.zeros((n2, n2)); wx, wy = x2+(no2(beta=1.5)-.5)*.035, y2+(no2(beta=1.5)-.5)*.035
    for nb, t in ((34, .10), (9, .028)):
        px, py = rg.random((nb, nb)), rg.random((nb, nb)); a, b = wx*nb, wy*nb; cx, cy = np.floor(a).astype(int), np.floor(b).astype(int); d1 = np.full((n2, n2), 9.); d2 = d1.copy()
        for i_ in (-1, 0, 1):
            for j_ in (-1, 0, 1): d = np.hypot(a-(cx+i_+px[(cy+j_) % nb, (cx+i_) % nb]), b-(cy+j_+py[(cy+j_) % nb, (cx+i_) % nb])); d2 = np.where(d < d1, d1, np.minimum(d2, d)); d1 = np.minimum(d1, d)
        web = np.maximum(web, (1-st(0, t, d2-d1))*(st(.60, .74, worn) if nb > 20 else st(.50, .60, no2(beta=1.8))*.9))
    tar = np.zeros((n2, n2)); edge = (no2(beta=1.1)-.5)*.012
    for _ in range(13):
        x0, y0, w, t = rg.random(), rg.random(), *((rg.uniform(.02, .035), rg.uniform(.2, .6)) if rg.random() < .45 else (rg.uniform(.05, .13), rg.uniform(.04, .10))); w, t = (t, w) if rg.random() < .5 else (w, t); u, v = (x2+edge-x0) % 1, (y2+edge-y0) % 1; k = np.minimum(np.minimum(u, w-u), np.minimum(v, t-v)); tar = np.maximum(tar, st(0, .0012, k)*rg.uniform(.55, .95)); web = np.maximum(web, (1-st(0, .0016, abs(k)))*.8)
    for _ in range(46): x0, y0, q = rg.random(), rg.random(), rg.uniform(.004, .02); d = np.hypot((x2-x0+.5) % 1-.5, (y2-y0+.5) % 1-.5)+edge*.9; tar = np.maximum(tar, (1-st(q*.45, q, d))*rg.uniform(.25, .6))
    mud = np.clip(st(.45, .85, no2(beta=1.75))*.8+st(.55, .9, no2(beta=1.2))*.45, 0, 1); save('wear', np.stack([web, mud, tar], -1))
    # clouds: how white the sky photo is, wrapped round and faded out at the horizon and overhead
    k = photo('sky', 0, .0, 1, .5, w=2048, h=512); sat = (k.max(-1)-k.min(-1))/np.maximum(k.max(-1), .01); base = np.quantile(sat, .9, axis=1)[:, None]; u = np.linspace(0, 1, 2048)[None]; m = np.clip(1-sat/np.maximum(base, .02), 0, 1); m = m*(1-st(.46, .52, u)*(1-st(.80, .86, u)))*st(1., .93, np.linspace(0, 1, 512))[:, None]; m = st(.12, .75, m); save('clouds', np.stack([m, lum(k), noise(2048, 1.7)[:512]], -1))
def sea():   # the downloaded wave, one repeat of open water: height and normals of its swell with wind ripples on top, foam from its photo
    n = 1024; bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=os.path.join(HERE, 'photos', 'wave.fbx')); o = next(o for o in bpy.data.objects if o.type == 'MESH'); m = o.data; k = m.shape_keys.key_blocks; H = np.zeros((n, n))
    base = np.zeros(len(m.vertices)*3); k[0].data.foreach_get('co', base); base = base.reshape(-1, 3); ax = np.argsort(np.ptp(base, 0))[::-1]
    for i, q in enumerate((1, 3)):
        c = np.zeros(len(m.vertices)*3); k[q].data.foreach_get('co', c); c = c.reshape(-1, 3); up = [a for a in range(3) if a != ax[0] and a != ax[1]][0]; u, v = [(base[:, a]-base[:, a].min())/np.ptp(base[:, a]) for a in ax[:2]]; g = np.zeros((201, 201)); g[np.rint(v*200).astype(int), np.rint(u*200).astype(int)] = c[:, up]
        g = resize(np.repeat(g[..., None], 3, -1), n, n)[..., 0]; g = (g-g.mean())/max(g.std(), 1e-6); H += np.roll(seamless(np.repeat(g[..., None], 3, -1), .3)[..., 0], i*377, 0 if i else 1)*(.8 if i else 1)
    f = np.fft.fftfreq(n, 1/n); kx, ky = np.meshgrid(f, f); K = np.hypot(kx, ky); K[0, 0] = 1; wind = np.abs(kx*.8+ky*.6)/K; spec = np.exp(-(9/K)**2)*np.exp(-(K/64)**2)/K**1.75*(.25+.75*wind**2); r = np.fft.ifft2(np.fft.fft2(R.standard_normal((n, n)))*spec).real; H = np.fft.ifft2(np.fft.fft2(H)*np.exp(-(K/32)**2)).real; H = H/H.std()*.55+r/r.std()*.75
    a = seamless(photo('sea', w=n, h=n), .3); l = lum(a); F = np.fft.fft2(l); soft = np.fft.ifft2(F*np.exp(-(K/9)**2)).real; foam = np.clip(.4+(l/soft-1)*1.7, 0, 1); h = np.clip(.5+H*.16, 0, 1); save('sea', np.stack([h, foam, noise(n, 1.5)], -1), H, 5.)
if __name__ == '__main__':
    what = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else ['atlas', 'ground', 'sea']
    for w in what: globals()[w]()
    print('textures done', what)
