"""Low-poly modular assets. Every asset uses the single 'GheeTown_Atlas' material. Front faces local -Y, origin on the ground."""
import math, random
from mathutils import Matrix, Vector
PLA = [(c, 0) for c in range(8)]; DADO = [(c, 1) for c in range(8)]
BRICK, BRICK2, RUST, TIN, BLUETIN, ASB, TARP, TARP2 = [(c, 2) for c in range(8)]
DOOR1, DOOR2, WIN1, WIN2, SHUT1, SHUT2, GTIN, GOODS = [(c, 3) for c in range(8)]
CONC, CROOF, SACK, CARD, PLASTIC, WHITE, CLOTH, CLAY = [(c, 6) for c in range(8)]
PAL, FAC1, FAC2, FAC3, GREENT, ORANGET, POST, PLANK = [(c, 7) for c in range(8)]
DOOR3, DOOR4, DOOR5, DOOR6, WIN3, WIN4, WIN5, AC = [(c, 12) for c in range(8)]
SHUT3, SHUT4, SHUT5, TIN2, PANEL, MAT, CRATE, DRUM = [(c, 13) for c in range(8)]
OLD = [(c, 14) for c in range(8)]; FAC4, FAC5, FAC6, FAC7, POST2, BRICK3, BLOCK, WOOD = [(c, 15) for c in range(8)]
DOORS, WINS, SHUTS = (DOOR1, DOOR2, DOOR3, DOOR4, DOOR5, DOOR6), (WIN1, WIN2, WIN3, WIN4, WIN5), (SHUT1, SHUT2, SHUT3, SHUT4, SHUT5)
SW = dict(black=0, dgrey=1, grey=2, white=3, yellow=4, red=5, blue=6, green=7, wood=8, terra=9, leaf1=10, leaf2=11, leaf3=12, orange=13, teal=14, pink=15, glass=16, tan=17, steel=18, bark=19, silver=20, maroon=21, brass=22, sky=23)
class MB:
    def __init__(s): s.V, s.F, s.U, s.M = [], [], [], Matrix()
    def quad(s, pts, cell, uv=(0, 0, 1, 1)):
        """pts: bottom-left, bottom-right, top-right, top-left seen from outside; cell: atlas cell, swatch name or ('sign', i)"""
        e = .004; k = len(s.V); s.V += [tuple(s.M @ Vector(p)) for p in pts]; s.F.append(tuple(range(k, k+len(pts))))
        if isinstance(cell, str): i = SW[cell]; u, v = (i % 8+.5)/64, 9/16-(i//8+.5)/128; s.U += [(u, v)]*len(pts); return
        if cell[0] == 'sign': i = cell[1]; x0, w, y0, h = (i % 4)/4, .25, .75-(i//4+1)/32, 1/32; e = .02
        elif cell[0] == 'wall': i = cell[1]; x0, w, y0, h = (i % 2)/2, .5, .5-(i//2+1)/8, 1/8
        else: x0, w, y0, h = cell[0]/8, 1/8, 1-(cell[1]+1)/16, 1/16
        q = [(uv[0], uv[1]), (uv[2], uv[1]), (uv[2], uv[3]), (uv[0], uv[3])] if len(pts) == 4 else [(uv[0], uv[1]), (uv[2], uv[1]), ((uv[0]+uv[2])/2, uv[3])]
        s.U += [(x0+w*min(max(a, e), 1-e), y0+h*min(max(b, e), 1-e)) for a, b in q]
    def ngon(s, pts, sw): s.quad(pts, sw)
    def box(s, x, y, z, w, d, h, c, top=None, front=None, rot=0, fit=False, bottom=True):
        """centre x,y / base z. fit stretches the cell over each face, otherwise 4 m per cell"""
        old = s.M; s.M = s.M @ Matrix.Translation((x, y, z)) @ Matrix.Rotation(rot, 4, 'Z'); a, b = w/2, d/2
        uv = lambda p, q: (0, 0, 1, 1) if fit else (0, 0, min(p/4, 1), min(q/4, 1))
        s.quad([(-a, -b, 0), (a, -b, 0), (a, -b, h), (-a, -b, h)], front or c, (0, 0, 1, 1) if front else uv(w, h))
        s.quad([(a, -b, 0), (a, b, 0), (a, b, h), (a, -b, h)], c, uv(d, h)); s.quad([(a, b, 0), (-a, b, 0), (-a, b, h), (a, b, h)], c, uv(w, h))
        s.quad([(-a, b, 0), (-a, -b, 0), (-a, -b, h), (-a, b, h)], c, uv(d, h)); s.quad([(-a, -b, h), (a, -b, h), (a, b, h), (-a, b, h)], top or c, uv(w, d))
        if bottom: s.quad([(-a, b, 0), (a, b, 0), (a, -b, 0), (-a, -b, 0)], c, uv(w, d))
        s.M = old
    def slope(s, x0, x1, y0, z0, y1, z1, c, t=.04, under=None):
        """sheet from low front edge (y0,z0) to back edge (y1,z1)"""
        s.quad([(x0, y0, z0), (x1, y0, z0), (x1, y1, z1), (x0, y1, z1)], c, (0, 0, min((x1-x0)/4, 1), min(math.hypot(y1-y0, z1-z0)/4, 1)))
        s.quad([(x0, y1, z1-t), (x1, y1, z1-t), (x1, y0, z0-t), (x0, y0, z0-t)], under or c); s.quad([(x0, y0, z0-t), (x1, y0, z0-t), (x1, y0, z0), (x0, y0, z0)], c, (0, 0, 1, .03))
        s.quad([(x0, y1, z1-t), (x0, y0, z0-t), (x0, y0, z0), (x0, y1, z1)], c, (0, 0, 1, .03)); s.quad([(x1, y0, z0-t), (x1, y1, z1-t), (x1, y1, z1), (x1, y0, z0)], c, (0, 0, 1, .03))
    def cyl(s, x, y, z, r, h, c, n=8, r2=None, cap=None, axis='z'):
        old = s.M; s.M = s.M @ Matrix.Translation((x, y, z)) @ (Matrix() if axis == 'z' else Matrix.Rotation(math.pi/2, 4, 'X') if axis == 'y' else Matrix.Rotation(math.pi/2, 4, 'Y')); r2 = r if r2 is None else r2
        P = [(math.cos(2*math.pi*i/n), math.sin(2*math.pi*i/n)) for i in range(n)]
        for i in range(n): a, b = P[i], P[(i+1) % n]; s.quad([(a[0]*r, a[1]*r, 0), (b[0]*r, b[1]*r, 0), (b[0]*r2, b[1]*r2, h), (a[0]*r2, a[1]*r2, h)], c, (i/n, 0, (i+1)/n, min(1, h/2)))
        cap = cap or (c if isinstance(c, str) else 'dgrey')
        if r2 > .01: s.ngon([(a*r2, b*r2, h) for a, b in P], cap)
        if axis != 'z': s.ngon([(a*r, b*r, 0) for a, b in P[::-1]], cap)
        s.M = old
    def rod(s, a, b, r, c, n=4):
        a, b = Vector(a), Vector(b); d = b-a; old = s.M; s.M = s.M @ Matrix.Translation(a) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4(); s.cyl(0, 0, 0, r, d.length, c, n); s.M = old
    def prism(s, prof, y0, y1, side, cols):
        """extrude an (x,z) counter-clockwise outline along y; cols per edge"""
        s.ngon([(x, y0, z) for x, z in prof], side); s.ngon([(x, y1, z) for x, z in prof[::-1]], side)
        for i in range(len(prof)): a, b = prof[i], prof[(i+1) % len(prof)]; s.quad([(b[0], y0, b[1]), (a[0], y0, a[1]), (a[0], y1, a[1]), (b[0], y1, b[1])], cols[i % len(cols)])

FH = 3.1
def house(seed, w, d, floors, shop):
    r = random.Random(seed); m = MB(); m.sign = r.randrange(16); y0 = -d/2; a = w/2; ground = r.choice(DADO+PLA+OLD+OLD) if not shop else r.choice(PLA+OLD); side = r.choice((CONC, BRICK2, BRICK3, OLD[2], OLD[7], BRICK, BLOCK, ground, ground)); z = 0; ov = 0
    for f in range(floors):
        light = f == floors-1 and f > 0 and r.random() < .55; c = r.choice((RUST, TIN, BLUETIN, GTIN, TIN2, TIN2, PLANK, PANEL, MAT)) if light else ground if f == 0 or r.random() < .4 else r.choice(PLA+OLD+[BRICK2, BRICK3])
        sc = c if light else side; ov = 0 if f == 0 else r.choice((.15, .3)) if f == 1 else ov; y = y0-ov; h = FH if not light else 2.75
        uvh = lambda q: (0, 0, min(q/4, 1), 1 if c in DADO else h/4)
        m.quad([(-a, y, z), (a, y, z), (a, y, z+h), (-a, y, z+h)], c, uvh(w)); m.quad([(a, y, z), (a, d/2, z), (a, d/2, z+h), (a, y, z+h)], sc, uvh(4)); m.quad([(a, d/2, z), (-a, d/2, z), (-a, d/2, z+h), (a, d/2, z+h)], sc, uvh(w)); m.quad([(-a, d/2, z), (-a, y, z), (-a, y, z+h), (-a, d/2, z+h)], sc, uvh(4))
        if f: m.box(0, (y+d/2)/2-.04, z-.12, w+.02, d/2-y+.10, .14, CONC)
        if f == 0 and shop:
            op = r.random() < .65; sw = w-.5
            m.box(0, y-.03, .28, sw, .06, 2.35, 'wood', front=GOODS if op else r.choice(SHUTS), bottom=False); m.box(0, y-.28, 0, w-.1, .56, .28, CONC, bottom=False)
            if op:
                m.box(-sw*.12, y-.30, .28, sw*.7, .42, .75, r.choice((PLANK, ORANGET, GREENT, CARD, CRATE, WOOD)), bottom=False)
                for i in range(5): m.cyl(-sw*.42+i*sw*.14, y-.3, 1.03, .07, .2, r.choice(('red', 'yellow', 'white', 'orange', 'green')), 6)
                for i in range(6): k = -sw*.45+i*sw*.18; u = r.uniform(.01, .92); t = r.uniform(.30, .42); m.quad([(k-.085, y-.42, 2.5-t), (k+.085, y-.42, 2.5-t), (k+.085, y-.42, 2.5), (k-.085, y-.42, 2.5)], GOODS, (u, .845, u+.07, .985))   # strips of sachets
            m.box(0, y-.40, 2.74, w-.15, .1, min((w-.15)/4.2, 1.0), 'dgrey', front=('sign', m.sign))
            if r.random() < .5: m.box(r.choice((-1, 1))*(a-.32), y-.62, .0, .5, .45, r.uniform(.35, .9), r.choice((CRATE, CARD, SACK)), bottom=False)
            if r.random() < .75:
                k = r.choice((TARP, TARP, TARP2, BLUETIN, RUST, TIN, TIN2)); m.slope(-a+.05, a-.05, y-1.3, 2.42, y-.05, 2.74, k)
                for x in (-a+.12, a-.12): m.rod((x, y-1.25, 0), (x, y-1.25, 2.4), .025, 'wood')
        elif f == 0:
            q = r.choice((-1, 1)); x = q*(a-.7); m.box(x, y-.03, .15, 1.02, .07, 2.15, 'wood', front=r.choice(DOORS), bottom=False); m.box(x, y-.2, 0, 1.1, .4, .15, CONC, bottom=False)
            m.box(-q*(a-.95), y-.03, 1.05, 1.1, .08, 1.15, 'dgrey', front=r.choice(WINS))
            k = r.choice((TIN, RUST, ASB, TARP, TIN2)); m.slope(-a+.1, a-.1, y-.75, 2.5, y, 2.76, k)
            if r.random() < .5: m.cyl(-q*(a-.45), y-.32, 0, .27, .85, r.choice(('blue', 'sky', 'blue', 'teal')), 8, cap='dgrey')
            if r.random() < .4: m.box(-q*(a-1.1), y-.25, 0, .55, .3, .4, r.choice((SACK, CARD)))
            if r.random() < .5: m.box(x-q*.75, y-.05, 1.5, .25, .1, .35, 'grey')
        else:
            n = 2 if w > 3.5 else 1
            for i in range(n):
                x = (i-(n-1)/2)*w/2.1; m.box(x, y-.03, z+.95, 1.1, .08, 1.2, 'dgrey', front=r.choice(WINS)); m.slope(x-.7, x+.7, y-.45, z+2.26, y, z+2.4, r.choice((TIN, CONC, RUST)))
                if r.random() < .3:   # iron cage with pots and rubbish on it, the Mumbai balcony
                    gx = [x-.6+k*.24 for k in range(6)]
                    for k in gx: m.rod((k, y-.45, z+.82), (k, y-.45, z+2.15), .012, 'dgrey', 3)
                    for k in (.82, 1.5, 2.15): m.rod((x-.6, y-.45, z+k), (x+.6, y-.45, z+k), .014, 'dgrey', 3); [m.rod((x+e, y, z+k), (x+e, y-.45, z+k), .014, 'dgrey', 3) for e in (-.6, .6)]
                    m.box(x, y-.24, z+.79, 1.2, .44, .03, 'dgrey'); m.cyl(x-.3, y-.27, z+.82, .1, .2, 'terra', 6, .13, 'leaf1'); m.cyl(x-.3, y-.27, z+1.0, .05, .24, 'leaf2', 5, .16, 'leaf3'); m.box(x+.2, y-.25, z+.82, .4, .25, .25, r.choice((CARD, SACK, CLOTH)))
                elif r.random() < .22: m.box(x+(.0 if n == 1 else .2), y-.22, z+.28, .82, .34, .56, 'white', front=AC); m.rod((x+.35, y-.05, z+.3), (x+.35, y-.05, z-.9), .015, 'grey', 3)
            if r.random() < .5 and not (shop and f == 1):   # laundry line, never over the shop's board
                m.rod((-a+.2, y-.5, z+.8), (a-.2, y-.5, z+.75), .012, 'black', 3); x = -a+.3
                for q in (-a+.2, a-.2): m.rod((q, y, z+.78), (q, y-.52, z+.78), .015, 'dgrey', 3)
                while x < a-.6: cw = r.uniform(.3, .6); i = r.randrange(8)/8; ch = r.uniform(.45, .85); m.quad([(x, y-.52, z+.78-ch), (x+cw, y-.52, z+.78-ch), (x+cw, y-.5, z+.78), (x, y-.5, z+.78)], CLOTH, (i+.01, 0, i+.115, .8)); x += cw+.06
        z += h
    y = y0-ov
    if floors > 1 and not shop and r.random() < .55:   # steep steel ladder to the upper room
        x = r.choice((-1, 1))*(a-.28)
        for q in (-.2, .2): m.rod((x+q, y0-.62, 0), (x+q, y0-ov+.02, FH+.5), .025, 'blue')
        for i in range(8): t = (i+.6)/9; m.box(x, y0-.62+(.64-ov)*t, (FH+.5)*t, .4, .07, .03, 'blue')
    if r.random() < .7: q = r.choice((-1, 1)); m.rod((q*(a-.07), y-.06, .1), (q*(a-.07), y-.06, z), .04, r.choice(('grey', 'dgrey', 'white')), 5)
    # roof
    if r.random() < .68:
        k = r.choice((RUST, TIN, ASB, TIN, BLUETIN, RUST)); m.slope(-a-.08, a+.08, y-.35, z+.04, d/2+.05, z+.62, k, under='dgrey')
        for q in (-1, 1): P = [(q*a, y, z), (q*a, d/2, z), (q*a, d/2, z+.58)]; m.quad(P if q > 0 else [P[1], P[0], P[2]], TIN)
        m.quad([(a, d/2, z), (-a, d/2, z), (-a, d/2, z+.58), (a, d/2, z+.58)], TIN, (0, 0, w/4, .15)); zr = lambda yy: z+.05+.58*(yy-y+.35)/(d/2-y+.4)
        if r.random() < .55: t = r.uniform(.7, 1.3); x = r.uniform(-.4, .4); m.slope(x-t, x+t, -1.2, zr(-1.2)+.03, 1.2, zr(1.2)+.03, r.choice((TARP, TARP, TARP2)), .02)
        for _ in range(r.randrange(2, 6)): x, yy = r.uniform(-a+.3, a-.3), r.uniform(-d/2+.4, d/2-.4); m.box(x, yy, zr(yy)-.02, r.uniform(.2, .45), .16, .12, r.choice((BRICK, 'terra', PLANK, CONC)), rot=r.random()*3)
        if r.random() < .3: x, yy = r.uniform(-.8, .8), .8; m.cyl(x, yy, zr(yy), .3, .16, 'black', 10, cap='dgrey')
    else:
        m.quad([(-a, y, z), (a, y, z), (a, d/2, z), (-a, d/2, z)], CROOF)
        for x, yy, ww, dd in ((0, y+.06, w, .12), (0, d/2-.06, w, .12), (-a+.06, (y+d/2)/2, .12, d/2-y), (a-.06, (y+d/2)/2, .12, d/2-y)): m.box(x, yy, z, ww, dd, .5, side, bottom=False)
        if r.random() < .7:
            x, yy = r.uniform(-a+.8, a-.8), r.uniform(0, d/2-.8); m.box(x, yy, z, .9, .9, .3, BRICK); m.cyl(x, yy, z+.3, .52, .95, PLASTIC, 18, cap='black'); m.cyl(x, yy, z+1.25, .52, .18, 'black', 18, .2)
        if r.random() < .5:
            for q in (-a+.2, a-.2): m.rod((q, -.6, z), (q, -.6, z+1.7), .025, 'wood')
            x = -a+.35; m.rod((-a+.2, -.6, z+1.65), (a-.2, -.6, z+1.65), .01, 'black', 3)
            while x < a-.7: cw = r.uniform(.4, .8); i = r.randrange(8)/8; m.quad([(x, -.6, z+.7), (x+cw, -.6, z+.7), (x+cw, -.6, z+1.65), (x, -.6, z+1.65)], CLOTH, (i+.01, 0, i+.115, 1)); x += cw+.08
        for x in (-a+.1, a-.1):
            for i in range(2): m.rod((x+i*.05-.02, d/2-.1, z+.4), (x+i*.06-.02, d/2-.1, z+1.0), .012, 'terra', 3)     # rebar left for the next floor
    if r.random() < .4:
        x = r.uniform(-a+.5, a-.5); zz = z+.45; m.rod((x, d/2-.5, zz-.2), (x, d/2-.5, zz+.75), .02, 'grey'); old = m.M; m.M = m.M @ Matrix.Translation((x, d/2-.55, zz+.8)) @ Matrix.Rotation(-.9, 4, 'X') @ Matrix.Rotation(.5, 4, 'Y'); m.cyl(0, 0, 0, .06, .12, 'silver', 10, .36, 'silver'); m.M = old
    return m

def wheels(m, P, r, w=.12, c='black'):
    for x, y in P: m.cyl(x, y+w/2, r, r, w, c, 12, axis='y', cap='dgrey')
def props():
    A = {}; r = random.Random(5)
    def new(n): A[n] = MB(); return A[n]
    for n in ('Bins', 'Bags', 'Skip', 'Rubbish', 'Mango'): new(n).box(0, 0, 0, .5, .5, .5, 'dgrey')   # stand-ins: the game puts the downloaded models here
    for i in range(4):   # compound walls with the photographed graffiti
        m = new(f'Wall_{"ABCD"[i]}'); m.box(0, 0, 0, 5.7, .22, 2.7, (BLOCK, BRICK3, CONC, OLD[2])[i], front=('wall', i), bottom=False); m.box(0, 0, 2.7, 5.74, .30, .07, CONC); m.quad([(2.85, .115, 0), (-2.85, .115, 0), (-2.85, .115, 2.7), (2.85, .115, 2.7)], ('wall', (i+1) % 4))
        for x in (-2.8, 2.8): m.box(x, 0, 0, .3, .34, 2.85, CONC, bottom=False)
        for k in range(38): x = -2.8+k*.15; m.quad([(x-.04, -.05, 2.77), (x+.04, -.03, 2.77), (x+.02, 0, 2.77+r.uniform(.05, .13))], 'green')   # broken glass set in the top
    m = new('Bench'); m.box(0, 0, .42, 1.7, .45, .08, CONC); [m.box(x, 0, 0, .12, .4, .42, CONC, bottom=False) for x in (-.65, .65)]
    m = new('Crates')
    for x, y, z, q in ((-.4, 0, 0, .1), (.42, .05, 0, -.12), (0, .02, .42, .25), (-.35, .55, 0, .5)): m.box(x, y, z, .7, .5, .42, CRATE, rot=q, fit=True)
    m = new('Tetra')            # concrete sea defences
    for k in range(3):
        c = Vector((-1.5+k*1.5, r.uniform(-.8, .8), .2*k-.1)); e = Matrix.Rotation(r.random()*6, 3, 'Z') @ Matrix.Rotation(r.random()*6, 3, 'X')
        for d in ((1, 1, 1), (1, -1, -1), (-1, 1, -1), (-1, -1, 1)): v = e @ Vector(d).normalized()*1.15; old = m.M; m.M = Matrix.Translation(c) @ v.to_track_quat('Z', 'Y').to_matrix().to_4x4(); m.cyl(0, 0, 0, .42, 1.15, CONC, 8, .27, 'grey'); m.M = old
    m = new('SeaLamp'); m.cyl(0, 0, 0, .11, 7.2, 'dgrey', 8, .06); m.box(0, 0, 0, .34, .34, .5, CONC)
    for s in (-1, 1): m.rod((0, 0, 7.1), (0, s*1.0, 7.6), .035, 'dgrey', 5); m.box(0, s*1.25, 7.55, .2, .6, .1, 'silver')
    m = new('AutoRickshaw')     # faces +X, 2.6 m long
    m.prism([(-1.25, .3), (1.0, .3), (1.25, .55), (1.12, 1.0), (.95, 1.05), (.6, 1.05), (.35, .5), (-.1, .5), (-.35, .95), (-1.25, .95)], -.62, .62, 'black', ['dgrey', 'black', 'black', 'glass', 'black', 'black', 'dgrey', 'maroon', 'maroon', 'black'])
    m.box(-.3, 0, .32, 1.7, 1.26, .16, 'yellow'); m.prism([(-1.25, 1.5), (.75, 1.5), (.7, 1.72), (.4, 1.8), (-1.0, 1.8), (-1.25, 1.68)], -.65, .65, 'yellow', ['dgrey', 'yellow', 'yellow', 'yellow', 'yellow', 'yellow']); m.box(-1.2, 0, .95, .06, 1.24, .56, 'black')
    m.quad([(1.1, -.55, 1.02), (1.1, .55, 1.02), (.72, .52, 1.52), (.72, -.52, 1.52)], 'glass'); m.box(-.45, 0, .95, .15, 1.1, .4, 'maroon'); m.cyl(1.2, 0, .72, .1, .08, 'white', 8, axis='x')
    for y in (-.6, .6): m.rod((1.05, y, 1.0), (.72, y, 1.55), .025, 'black'); m.rod((-.3, y, .9), (-.3, y, 1.55), .025, 'black')
    wheels(m, [(1.0, 0), (-.85, .52), (-.85, -.52)], .22)
    m = new('Taxi')             # black-and-yellow Mumbai taxi
    m.prism([(-2, .35), (2, .35), (2.03, .62), (1.95, .88), (.85, .95), (-1.2, .95), (-1.98, .92), (-2.03, .6)], -.78, .78, 'black', ['dgrey', 'silver', 'black', 'black', 'black', 'black', 'black', 'silver'])
    m.prism([(-1.3, .94), (.95, .94), (.45, 1.42), (-.95, 1.42)], -.70, .70, 'glass', ['black', 'glass', 'yellow', 'glass']); m.box(-.25, 0, 1.40, 1.5, 1.36, .07, 'yellow'); m.box(-.2, 0, 1.47, .3, .6, .12, 'white')
    for y in (-.71, .71): m.box(-.2, y, .94, .08, .03, .48, 'black')
    for y in (-.55, .55): m.cyl(2.0, y, .7, .1, .05, 'white', 8, axis='x'); m.box(-2.04, y, .62, .03, .2, .14, 'red')
    wheels(m, [(x, y) for x in (-1.25, 1.25) for y in (-.68, .68)], .3, .18)
    m = new('Bus')              # red double-axle city bus
    m.box(0, 0, .4, 10, 2.5, 2.5, 'red', top='silver'); m.box(0, 0, 1.45, 9.4, 2.54, .8, 'glass'); m.box(5.0, 0, 1.3, .06, 2.2, 1.1, 'glass'); m.box(5.0, 0, 2.5, .08, 1.6, .28, 'black'); m.box(0, 0, 1.05, 10.02, 2.53, .12, 'yellow')
    for x in range(-4, 5): m.box(x, 0, 1.4, .1, 2.57, .9, 'red')
    for y in (-.9, .9): m.box(5.02, y, .7, .04, .3, .18, 'white')
    wheels(m, [(x, y) for x in (-3, 3.2) for y in (-1.1, 1.1)], .48, .3)
    m = new('Scooter'); wheels(m, [(.6, 0), (-.6, 0)], .22, .1); m.prism([(-.75, .4), (-.1, .3), (.35, .28), (.42, .32), (.55, .95), (.48, .97), (.3, .42), (-.05, .42), (-.15, .72), (-.8, .78)], -.14, .14, 'teal', ['dgrey', 'dgrey', 'dgrey', 'teal', 'teal', 'teal', 'teal', 'teal', 'black', 'teal']); m.rod((.5, -.3, 1.0), (.5, .3, 1.0), .025, 'black')
    m = new('Motorbike'); wheels(m, [(.65, 0), (-.65, 0)], .3, .09); m.box(0, 0, .35, .5, .22, .35, 'steel'); m.box(.12, 0, .7, .5, .24, .2, 'maroon'); m.box(-.4, 0, .74, .65, .22, .09, 'black'); m.rod((.65, 0, .3), (.42, 0, 1.0), .035, 'silver'); m.rod((.42, -.33, 1.02), (.42, .33, 1.02), .02, 'black')
    m = new('Handcart'); m.box(0, 0, .72, 2.1, 1.05, .07, PLANK); wheels(m, [(-.55, .5), (-.55, -.5), (.6, .5), (.6, -.5)], .3, .05, 'wood')
    for x, y, c in ((-.7, .2, SACK), (-.1, -.15, SACK), (.5, .15, CARD), (-.2, .25, CARD)): m.box(x, y, .79, .6, .45, r.uniform(.25, .5), c, rot=r.random()*.5)
    m = new('FruitCart'); m.box(0, 0, .75, 1.8, 1.1, .15, PLANK); wheels(m, [(x, y) for x in (-.6, .6) for y in (-.52, .52)], .27, .05)
    for i in range(6):
        for j in range(3): m.cyl(-.75+i*.3, -.35+j*.35, .9, .15, .14, ('orange', 'yellow', 'red', 'green', 'leaf3', 'orange')[(i+j) % 6], 6, .07)
    for x in (-.85, .85): m.rod((x, 0, .8), (x, 0, 2.1), .025, 'wood')
    m.slope(-1.05, 1.05, -.8, 2.0, 0, 2.2, TARP); m.slope(-1.05, 1.05, 0, 2.2, .8, 2.0, TARP)
    m = new('Stall'); m.box(0, .4, 0, 2.4, .9, .8, PLANK); m.slope(-1.4, 1.4, -.9, 2.05, 1.1, 2.4, TARP2)
    for x in (-1.3, 1.3): m.rod((x, -.8, 0), (x, -.8, 2.05), .03, 'wood'); m.rod((x, 1.0, 0), (x, 1.0, 2.35), .03, 'wood')
    for i in range(8): m.box(-1+i*.29, .4, .8, .22, .6, r.uniform(.1, .35), r.choice((CLOTH, CARD, 'red', 'white', 'sky', 'orange')))
    m = new('Sacks')            # recycling bales
    for x, y, z in ((-.7, 0, 0), (0, .1, 0), (.7, -.05, 0), (-.35, .05, .55), (.4, 0, .55), (0, .02, 1.08)): m.box(x, y, z, .68, .75, .55, r.choice((SACK, SACK, WHITE, CARD, TARP)), rot=r.uniform(-.15, .15), fit=True)
    def drum(x, y, z, c, r_=.29, h=.88):   # rolled ribs, a rim, a sunken lid with its two caps
        for a, b, p, q in ((0, .03, .97, 1.), (.03, .30, 1., 1.), (.30, .325, 1., 1.05), (.325, .35, 1.05, 1.), (.35, .63, 1., 1.), (.63, .655, 1., 1.05), (.655, .68, 1.05, 1.), (.68, .96, 1., 1.), (.96, .98, 1., 1.04), (.98, 1., 1.04, 1.03)): m.cyl(x, y, z+a*h, r_*p, (b-a)*h, c, 20, r_*q, cap='dgrey')
        m.cyl(x+.13, y+.08, z+h, .035, .02, 'dgrey', 8); m.cyl(x-.15, y-.05, z+h, .025, .02, 'dgrey', 8)
    m = new('Drums')
    for x, y, c in ((0, 0, 'blue'), (.62, .05, 'blue'), (.3, .55, 'sky'), (-.55, .3, 'black'), (.95, .6, 'terra')): drum(x, y, 0, c)
    drum(.3, .1, .88, 'blue')
    m = new('Garbage')
    for i in range(26): t = r.random()*6.3; q = r.random()**.6; m.box(math.cos(t)*q*1.3, math.sin(t)*q*.8, max(0, .35*(1-q)-.05), r.uniform(.12, .5), r.uniform(.1, .35), r.uniform(.06, .3), r.choice(('white', 'sky', 'black', 'tan', CARD, SACK, TARP2, 'pink', 'dgrey', 'green')), rot=r.random()*3)
    m = new('Pots')
    for i in range(5):
        for j in range(3):
            for k in range(2 if (i+j) % 2 else 1): x, y, z = i*.42-.85, j*.42-.42, k*.36; m.cyl(x, y, z, .10, .07, CLAY, 14, .165); m.cyl(x, y, z+.07, .165, .07, CLAY, 14, .20); m.cyl(x, y, z+.14, .20, .06, CLAY, 14, .18); m.cyl(x, y, z+.20, .18, .06, CLAY, 14, .11); m.cyl(x, y, z+.26, .11, .06, CLAY, 14, .14, 'dgrey')
    m = new('Kiln'); m.box(0, 0, 0, 2.6, 2.2, 1.1, BRICK, top='black'); m.box(0, -1.05, 0, .6, .2, .6, 'black'); m.cyl(.7, .5, 1.1, .3, 1.8, BRICK, 8, .22)
    for x in (-.8, -.35, .1): m.cyl(x, -.4, 1.1, .12, .3, CLAY, 8, .2, 'dgrey')
    def disc(m, x, y, z, k=3, r_=.055):   # a porcelain insulator
        for q in range(k): m.cyl(x, y, z+q*.055, r_, .02, 'maroon', 8, r_*.55); m.cyl(x, y, z+q*.055+.02, r_*.5, .035, 'maroon', 6)
    def coil(m, x, y, z, r_=.2):   # spare cable, tied in a ring
        for q in range(9): a, b = q*.698, (q+1)*.698; m.rod((x, y+r_*math.cos(a), z+r_*math.sin(a)), (x, y+r_*math.cos(b), z+r_*math.sin(b)), .028, 'black', 5)
    def pole(m, x=0, y=0, h=8.2, arms=True):
        m.box(x, y, 0, .46, .46, .12, CONC); m.cyl(x, y, .1, .15, h-.1, CONC, 10, .085); m.cyl(x, y, 1.15, .148, .34, 'yellow', 10, .144); m.cyl(x, y, 1.49, .145, .34, 'black', 10, .14)
        if arms:
            for z, l in ((7.18, 1.0), (6.42, .75)):
                m.box(x+.09, y, z, .07, 2*l, .08, 'dgrey'); [m.rod((x+.09, y+q*l*.8, z), (x+.05, y, z-.42), .014, 'dgrey', 3) for q in (-1, 1)]
                for q in (-.8, -.4, .4, .8): disc(m, x+.09, y+q*l, z+.08)
            for z in (5.6, 5.75, 5.9): m.cyl(x, y, z, .12, .05, 'dgrey', 8)
    m = new('ElectricPole'); pole(m); m.box(.0, .20, 3.6, .38, .20, .62, 'grey'); m.box(.0, .305, 3.66, .3, .015, .5, 'dgrey'); m.box(-.02, -.2, 2.2, .26, .14, .38, 'silver'); m.rod((.05, .2, 4.2), (.04, .1, 6.4), .02, 'black', 4); m.rod((-.05, .22, 4.2), (-.06, .1, 5.6), .016, 'black', 4); m.rod((0, -.2, .1), (0, -.13, 2.2), .018, 'black', 4); coil(m, .14, .02, 5.2); coil(m, .16, -.05, 4.8, .15)
    m.rod((0, 0, 7.55), (.7, 0, 7.86), .032, 'grey', 6); m.rod((.7, 0, 7.86), (1.42, 0, 7.92), .028, 'grey', 6); m.box(1.62, 0, 7.84, .56, .2, .09, 'silver')
    m = new('Transformer')      # the double pole with its oil-filled box, as on the reference photo
    for q in (-1.15, 1.15): pole(m, 0, q, 8.2, False)
    for z, l in ((7.18, 1.75), (6.42, 1.6)):
        for e in (-.12, .12): m.box(e, 0, z, .06, 2*l, .09, 'dgrey')
        for q in (-.8, -.4, .4, .8): disc(m, 0, q*l/1.0*.8, z+.09, 4, .065)
    for e in (-.16, .16): m.box(e, 0, 3.3, .1, 2.9, .12, 'dgrey')
    m.box(0, 0, 3.42, 1.05, 1.5, .06, 'dgrey'); m.box(0, 0, 3.5, .62, 1.0, .95, 'grey'); m.box(0, 0, 4.45, .7, 1.08, .05, 'dgrey'); m.cyl(.28, -.45, 4.72, .13, .9, 'grey', 10, axis='y')
    for q in range(9): [m.box(e*.39, -.44+q*.11, 3.58, .16, .025, .78, 'grey') for e in (-1, 1)]
    for q in (-.3, 0, .3): disc(m, -.12, q, 4.5, 5, .06); m.rod((-.12, q, 4.8), (0, q*2.4, 6.4), .012, 'black', 3)
    m.box(.12, 1.32, 1.3, .5, .3, .9, 'grey'); m.box(.12, 1.48, 1.36, .42, .02, .78, 'dgrey'); m.box(-.02, -1.32, 2.3, .4, .02, .3, 'red'); coil(m, .16, 1.15, 5.3, .22); coil(m, .16, -1.15, 5.0, .18); m.rod((.1, 1.3, 2.2), (.1, .5, 3.6), .025, 'black', 4)
    m = new('RailMast')         # a portal over both tracks that carries the contact wires; the tracks run along local X
    for q in (-5.35, 5.35):
        for e in (-.17, .17): m.box(0, q+e, 0, .1, .06, 8.3, 'grey', bottom=False)
        for k in range(12): z = .3+k*.66; m.rod((0, q-.17, z), (0, q+.17, z+.6), .02, 'grey', 3); m.rod((0, q+.17, z), (0, q-.17, z+.6), .02, 'grey', 3)
        m.box(0, q, 0, .7, .8, .35, CONC)
    for z in (7.75, 8.2): m.box(0, 0, z, .08, 10.7, .07, 'grey')
    for k in range(18): y = -5.1+k*.6; m.rod((0, y, 7.78), (0, y+.6, 8.22), .02, 'grey', 3)
    for q in (-2.1, 2.1): m.rod((0, q, 7.75), (0, q, 7.35), .03, 'dgrey', 5); disc(m, 0, q, 6.95, 6, .07); m.rod((0, q+.9, 7.75), (0, q+.75, 6.1), .025, 'grey', 4); m.rod((0, q+.75, 6.1), (0, q, 5.92), .02, 'grey', 4)
    m = new('Barricade')
    for z in (.45, .85, 1.2):
        for k in range(8): m.box(-.88+k*.25, 0, z, .25, .035, .2, 'red' if k % 2 else 'white')
    for q in (-.85, .85): m.box(q, 0, 0, .05, .05, 1.42, 'yellow'); m.box(q, 0, 0, .05, .7, .05, 'yellow')
    m.cyl(0, 0, 1.4, .07, .1, 'orange', 8)
    m = new('Tyres')
    for tx, ty, n_ in ((-.35, 0, 4), (.42, .12, 3), (.05, -.62, 2)):
        for k in range(n_):
            ox, oy = tx+.03*math.sin(k*2.1+tx*9), ty+.03*math.cos(k*3.3); z = k*.205; m.cyl(ox, oy, z, .27, .05, 'black', 14, .33, cap='black'); m.cyl(ox, oy, z+.05, .33, .1, 'black', 14, cap='black'); m.cyl(ox, oy, z+.15, .33, .05, 'black', 14, .27, cap='black')
        m.cyl(ox, oy, z+.2, .17, .006, 'dgrey', 12, cap='dgrey')
    m = new('Cone'); m.box(0, 0, 0, .36, .36, .04, 'black'); m.cyl(0, 0, .04, .14, .2, 'orange', 10, .105); m.cyl(0, 0, .24, .105, .14, 'white', 10, .08); m.cyl(0, 0, .38, .08, .26, 'orange', 10, .03)
    for n in ('Track', 'FootBridge', 'Divider', 'DividerEnd', 'HutBig', 'HutWood', 'HutCorner', 'HutRoom', 'HutLong', 'SlumA', 'SlumB', 'SlumC', 'SlumD', 'SatDish', 'Ladder', 'OrnateDoor', 'Bricks', 'Jcb', 'Tapri', 'Toilet', 'IceCream', 'Lumpia'): new(n).box(0, 0, 0, .5, .5, .5, 'dgrey')   # stand-ins for downloads
    m = new('Tree'); m.rod((0, 0, 0), (.2, .1, 2.8), .2, 'bark', 7); r2 = random.Random(3)
    for x, y, z in ((1.1, .4, 4.2), (-1, .7, 4.3), (.2, -1.1, 4.0), (.2, .2, 5.1)): m.rod((.2, .1, 2.6), (x, y, z), .09, 'bark', 5)
    for i in range(20):   # faceted canopy
        x, y, z, q = r2.uniform(-1.9, 1.9), r2.uniform(-1.9, 1.9), r2.uniform(3.5, 5.4), r2.uniform(.5, .95); c = ('leaf1', 'leaf2', 'leaf3')[i % 3]; m.cyl(x, y, z-.5*q, .55*q, .5*q, c, 7, q, c); m.cyl(x, y, z, q, .75*q, c, 7, .4*q, c)
    m = new('Palm'); pt = [Vector((.9*(i/7)**1.6, .12*math.sin(i), 9*i/7)) for i in range(8)]   # coconut palm: a bent ringed trunk and feathered leaves
    for i, (p, q) in enumerate(zip(pt, pt[1:])): m.cyl(p.x, p.y, p.z, .19-.012*i, .06, 'bark', 8, .17-.012*i); m.rod(p, q, .17-.011*i, 'tan' if i % 2 else 'bark', 8)
    top = pt[-1]
    for i in range(6): t = i*1.05; m.cyl(top.x+.22*math.cos(t), top.y+.22*math.sin(t), top.z-.42, .13, .24, ('leaf2', 'terra', 'leaf3')[i % 3], 6, .09, 'bark')
    for i in range(17):
        t = i*2.399; lift = (.95, .5, .05)[i % 3]; L = r.uniform(2.9, 3.6); u = Vector((math.cos(t), math.sin(t), 0)); w = Vector((-u.y, u.x, 0)); rib = [top+u*(L*k/7)+Vector((0, 0, lift*1.5*(k/7)-(1.1+(1-lift)*1.5)*(k/7)**2)) for k in range(8)]
        for p, q in zip(rib, rib[1:]): m.rod(p, q, .022, 'leaf3', 3)
        for k in range(1, 8):
            for s in (-1, 1):
                for e in (0, .5): p = rib[k-1].lerp(rib[k], .5+e*.5); ln = .85*math.sin(math.pi*min(.93, (k+e)/8.2))+.12; tip = p+w*s*ln*.82+u*ln*.45-Vector((0, 0, ln*.5)); a_, b_ = p+u*.055, p-u*.055; col = ('leaf1', 'leaf2')[(i+k) % 2]; m.quad([a_, b_, tip], col); m.quad([b_, a_, tip], col)
    m = new('Temple'); m.box(0, 0, 0, 3, 3, .5, CONC); m.box(0, .2, .5, 2.2, 2.2, 2.2, ORANGET); m.box(0, -.92, .5, .9, .06, 1.7, 'maroon'); z = 2.7
    for i in range(6): q = 2.3-i*.36; m.box(0, .2, z, q, q, .42, ('orange', 'white', 'yellow')[i % 3]); z += .42
    m.cyl(0, .2, z, .16, .5, 'brass', 8, .02); m.rod((.8, .2, 2.7), (.8, .2, 5.9), .03, 'wood'); m.quad([(.8, .2, 5.3), (1.5, .2, 5.55), (.8, .2, 5.85)], 'orange')
    m = new('Mosque'); m.box(0, 0, 0, 8, 7, 5, GREENT, top=CROOF); m.cyl(0, 0, 5, 1.9, .8, WHITE, 14)
    for i in range(5): t, u = i*math.pi/10, (i+1)*math.pi/10; m.cyl(0, 0, 5.8+1.9*math.sin(t), 1.9*math.cos(t), 1.9*(math.sin(u)-math.sin(t)), 'green', 14, max(1.9*math.cos(u), .02))
    for x in (-3.7, 3.7): m.cyl(x, -3.2, 0, .5, 10, WHITE, 10); m.cyl(x, -3.2, 10, .7, .3, 'green', 10); m.cyl(x, -3.2, 10.3, .4, 1.4, WHITE, 10); m.cyl(x, -3.2, 11.7, .5, 1.1, 'green', 10, .03)
    for x in (-2.2, 0, 2.2): m.box(x, -3.5, 0 if x == 0 else 1.2, 1.3, .1, 2.8 if x == 0 else 2, 'dgrey', front=DOOR1 if x == 0 else WIN1)
    m = new('Billboard'); m.box(0, 0, 4.5, 6, .2, 3, 'dgrey', front=('sign', 14))
    for x in (-2, 2): m.cyl(x, .2, 0, .12, 4.6, 'grey', 6)
    m = new('ToiletBlock'); m.box(0, 0, 0, 7, 4, 3, PLA[1], top=CROOF); m.box(0, 0, 3, 7.4, 4.4, .15, CONC)
    for i in range(5): m.box(-2.6+i*1.3, -2.02, .1, .8, .08, 2, 'dgrey', front=(DOOR1, DOOR2)[i % 2])
    m.cyl(-2, .5, 3.15, .7, 1.2, PLASTIC, 10, cap='black'); m.cyl(0, .5, 3.15, .7, 1.2, PLASTIC, 10, cap='black')
    return A
