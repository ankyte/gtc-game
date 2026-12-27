"""Where every Ghee Town poster, shop board and district plate stands. The pictures are in Assets/Textures/Environment/GheeTownPosters.
A placement is a kit name 'P_<file>_<mode><variant>'; its scale is the width in metres, so pictures are never stretched. Modes:
flat = paper on a wall, board = framed board, blade = sticks out from a shop front, two sides, post = on a pole, gantry = big board on legs, roof = frame on a roof."""
import json, math, os, random
import numpy as np
WIDE = {'raju_denting_painting', 'baba_cutting_chai', 'ghapla_electronics', 'sheru_tyre_puncture', 'chacha_paan_palace', 'jugaad_medical', 'laxmi_kirana_store', 'dedh_shana_auto_parts', 'sharma_xerox_cyber', 'djp_dhol_janata_party', 'kadak_thunder_soda_billboard'}
SHOPS = dict(raju_denting_painting='bhidu_naka', baba_cutting_chai='bhidu_naka', ghapla_electronics='ghapla_bazaar', sheru_tyre_puncture='puncture_tekdi', chacha_paan_palace='maamu_naka', jugaad_medical='meter_down_chowk', laxmi_kirana_store='bhasad_pada', dedh_shana_auto_parts='dedh_shana_naka', sharma_xerox_cyber='setting_naka')
BLADES = dict(hero_gents_parlour='fukat_naka', shetty_vada_pav='dabba_junction', masterji_tailors='chirkut_gully', raapchik_juice_centre='raapchik_seaface')
# citywide papers: base weight, then how much stronger in which districts
WEIGHT = dict(game_baj_gaya=(.75, dict(jhol_gully=6, bhidu_naka=4, ghapla_bazaar=2, hafta_bazaar=3, kagaz_dikha_flyover=2)), fielding_set=(.6, dict(peti_bunder=9, khatara_bunder=4, ghee_bunder=5, supari_gully=4, kalti_gully=3, locha_pada=5, kagaz_dikha_flyover=5)),
              djd_desh_jugaad_dal=(1.1, dict(bhidu_naka=5, lafda_naka=3, fukat_naka=3, dabba_junction=2)), heavy_driver_driving_school=(.9, dict(jhol_gully=5, no_entry_gully=2, setting_naka=3)), djp_dhol_janata_party=(.3, dict(rada_chowk=7, bheja_fry_chowk=7, challan_chowk=7)))
class Plan:
    def __init__(s, L, HERE, at, road, put, chunk, kit, rnd, inreg):
        s.L, s.at, s.road, s._put, s.chunk, s.kit, s.inreg = L, at, road, put, chunk, kit, inreg; s.r = random.Random(77); s.ROAD = __import__('layout').ROAD; s.done = []; s.flat = []; s.poles = []; s.med = []; s.pend = []; s.notes = []; s.D = {d['id']: np.array(d['at']) for d in L['districts']}; s.ids = list(s.D); s.C = np.array([s.D[k] for k in s.ids]); s.plates = []
    def district(s, p): return s.ids[int(np.argmin(((s.C-np.asarray(p[:2], float))**2).sum(1)))]
    def add(s, f, mode, x, y, z, yaw, w, vary=True, d=None):
        w *= s.r.uniform(.94, 1.06) if vary else 1; v = s.r.randrange(3) if mode == 'flat' and vary else 0; s._put(f'P_{f}_{mode}{v}', float(x), float(y), yaw, float(z), round(w, 3)); s.done.append((f, mode, d or s.district((x, y)), round(float(x), 1), round(float(y), 1)))
    def solid(s, x, y, w=.16, h=2.6, yaw=0.): s.chunk(x, y).col.box(x, y, 0, w, w, h, 'grey', rot=yaw, bottom=False)
    # ---- shops with a board of their own become one storey high, so that the whole board shows
    def shops(s, houses):
        H = [list(h) for h in houses]; used = set()
        for f, d in list(SHOPS.items())+list(BLADES.items()):
            if f in ('baba_cutting_chai', 'raju_denting_painting'): continue   # the tapri and the garage are built for them
            c = s.D[d]; blade = f in BLADES
            def ok(i):
                k, x, y, a, w, dp, fl = H[i]; q = np.array((x, y)); n = np.array((math.sin(a), -math.cos(a))); return k == 'shop' and i not in used and s.at(*(q+n*(dp/2+3.2)), s.road) == 1
            O = sorted((i for i in range(len(H)) if H[i][0] == 'shop' and math.dist(H[i][1:3], c) < 130), key=lambda i: math.dist(H[i][1:3], c)); i = next((i for i in O if ok(i)), None)
            if i is None: s.notes.append(f'{f}: no street-facing shop near {d}'); print('NO SHOP', f); continue
            used.add(i); k, x, y, a, w, dp, fl = H[i]; H[i][6] = 1 if not blade else fl; ca, sa = math.cos(a), math.sin(a); L_ = lambda u, v: (x+u*ca-v*sa, y+u*sa+v*ca)
            if s.district((x, y)) != d: s.notes.append(f'{f}: nearest street-facing shop is {math.dist((x, y), c):.0f} m from the middle of {d}')
            if blade:
                for q in (-1, 1): s.pend.append((f, 'blade', *L_(q*(w/2-.12), -dp/2-.46), 3.62 if q < 0 else 3.62, a, 1.05))
                s.pend = s.pend[:-1] if s.r.random() < .5 else s.pend[:-2]+s.pend[-1:]
            else: W = w-.10; s.pend.append((f, 'board', *L_(0, -dp/2-.50), 2.66+W*.5625/2, a, W))
        return [tuple(h) for h in H]
    # ---- places noted while the street is being furnished
    def wall(s, e, yaw): n = np.array((math.sin(yaw), -math.cos(yaw))); s.flat += [(e[0]+n[0]*.135+q*math.cos(yaw), e[1]+n[1]*.135+q*math.sin(yaw), 1.52, yaw, 'wall') for q in (s.r.choice((-1.7, 0, 1.7)),)]
    def pole(s, p, ang, r, big): s.poles.append((p, ang, r))
    def median(s, p, ang, r): s.med.append((np.array(p), ang, r))
    def choose(s, x, y, gap=26, only=None):
        d = s.district((x, y)); W = {f: b*m.get(d, 1) for f, (b, m) in WEIGHT.items() if (only is None or f in only) and all(q[0] != f or math.dist(q[3:5], (x, y)) > gap for q in s.done)}
        return s.r.choices(list(W), list(W.values()))[0] if W else None
    def finish(s, BLANK, ROOFS, HOUSES, clear):
        for f, mode, x, y, z, a, w in s.pend: s.add(f, mode, x, y, z, a, w, False)
        s.flat += [(m[0], m[1], 1.62, math.atan2(o[0], -o[1]), 'blank') for m, o, l in BLANK]
        for k, x, y, a, w, dp, fl in HOUSES:   # bare end walls of house rows that look onto a lane
            for q in (-1, 1):
                n = np.array((math.cos(a), math.sin(a)))*q; p = np.array((x, y))+n*(w/2+.02)+np.array((math.sin(a), -math.cos(a)))*s.r.uniform(-.8, .8)
                if s.at(*(p+n*.7)) == s.ROAD and s.at(*(p+n*1.6)) == s.ROAD: s.flat.append((p[0], p[1], 1.62, math.atan2(n[0], -n[1]), 'side'))
            if k == 'home' and w >= 4.2:   # the strip of wall between the door and the window
                n = np.array((math.sin(a), -math.cos(a))); p = np.array((x, y))+n*(dp/2+.02)
                if s.at(*(p+n*1.3)) == s.ROAD: s.flat.append((p[0], p[1], 1.60, a, 'front'))
        print('poster walls', len(s.flat)); s.r.shuffle(s.flat); s.flat.sort(key=lambda q: s.district(q) not in ('jhol_gully', 'bhidu_naka', 'peti_bunder', 'supari_gully'))
        near = lambda x, y, d: sum(1 for q in s.done if math.dist(q[3:5], (x, y)) < d)
        hot = {'bhidu_naka': .95, 'jhol_gully': .95, 'peti_bunder': .95, 'rada_chowk': .8, 'bheja_fry_chowk': .8, 'challan_chowk': .8, 'kagaz_dikha_flyover': .8, 'locha_pada': .8, 'supari_gully': .6}
        for x, y, z, yaw, kind in s.flat:
            d = s.district((x, y))
            if s.r.random() > hot.get(d, .16 if kind == 'side' else .05 if kind == 'front' else .42) or near(x, y, 9 if d in hot else 14) > 0 or len([1 for q in s.done if q[2] == d and q[1] == 'flat']) >= (16 if d in hot else 8): continue
            f = s.choose(x, y)
            if not f: continue
            wide = f in WIDE
            if kind == 'front' and wide: continue
            w = .76 if kind == 'front' else 1.75 if wide else s.r.choice((.78, .92, 1.05)); s.add(f, 'flat', x, y, z+s.r.uniform(-.08, .12), yaw, w)
            if not wide and kind != 'front' and s.r.random() < .16: s.add(f, 'flat', x+(w+.05)*math.cos(yaw), y+(w+.05)*math.sin(yaw), z+s.r.uniform(-.08, .1), yaw, w)   # pasted twice, as bill stickers do
        for p, ang, r in s.poles:   # small boards strapped to electric poles, square to the traffic
            if s.r.random() > .30 or near(*p, 16): continue
            f = s.choose(*p, 60, ('djd_desh_jugaad_dal', 'heavy_driver_driving_school'))
            if f: d = -1 if s.r.random() < .5 else 1; s.add(f, 'board', p[0]+d*.2*math.cos(ang), p[1]+d*.2*math.sin(ang), 2.95, ang+d*math.pi/2, .62)
        last = {}
        for p, ang, r in s.med:   # boards on the divider
            if math.dist(p, last.get('p', (1e9, 0))) < 46 or near(*p, 20): continue
            f = s.choose(*p, 88, ('djd_desh_jugaad_dal', 'heavy_driver_driving_school'))
            if f: last['p'] = p; s.add(f, 'post', *p, .3, ang+math.pi/2*s.r.choice((-1, 1)), .72)
        # the municipality's no-parking plate
        n = 0
        for d, k in (('challan_chowk', 4), ('no_entry_gully', 4)):
            for q in s.kerbs(s.D[d], k, 48, clear): s.add('no_parking_municipal_sign', 'post', *q[0], 0, q[1], .5); s.solid(*q[0]); n += 1
        for name in ('Station', 'Hospital', 'MyHome'):
            t = s.L['sites'][name]; a = t['yaw']; q = t['w']/2+.6; p = (t['at'][0]+q*math.cos(a)+(t['d']/2-.2)*math.sin(a), t['at'][1]+q*math.sin(a)-(t['d']/2-.2)*math.cos(a)); s.add('no_parking_municipal_sign', 'post', *p, 0, a, .5); s.solid(*p)
        # political boards on roofs over the big junctions
        for d in ('rada_chowk', 'bheja_fry_chowk', 'challan_chowk', 'hafta_bazaar'):
            O = sorted(ROOFS, key=lambda q: math.dist(q[0], s.D[d])); k = 0
            for m, o, h, l in O[:12]:
                if math.dist(m, s.D[d]) < 95 and k < 2 and near(*m, 14) == 0: s.add('djp_dhol_janata_party', 'roof', *(m-o*.35), h, math.atan2(o[0], -o[1]), min(5.2, l*.8)); k += 1
            if not k: s.notes.append(f'djp_dhol_janata_party: no flat street-facing roof near {d}, only the arch there')
        # two plates with its name for every district
        for i, k in enumerate(s.L['districts']):
            for q in s.kerbs(np.array(k['at']), 3, 60, clear, 16): s._put(f'D_{i:02d}', *map(float, q[0]), q[1], 0., 1.); s.plates.append((k['id'], *[round(float(v), 1) for v in q[0]])); s.solid(*q[0], .14, 3)
            if not any(p[0] == k['id'] for p in s.plates): print('NO PLATE', k['id'])
    def kerbs(s, c, n, reach, clear, apart=14):
        """free spots at the kerb near a point: position and the yaw of a board that faces the traffic"""
        out = []; C = []
        for r in s.L['roads']:
            if r['w'] < 3.5: continue
            for a, b in zip(r['P'], r['P'][1:]):
                l = math.dist(a, b)
                if l < 1 or min(math.dist(a, c), math.dist(b, c)) > reach+l: continue
                t = (b-a)/l; nn = np.array((-t[1], t[0]))
                for u in np.arange(1, l, 2.5):
                    for e in (1, -1):
                        for off in (.55, .95, 1.4): C.append((math.dist(a+t*u, c), a+t*u+nn*e*(r['w']/2+off), math.atan2(t[1], t[0])+(math.pi/2 if e > 0 else -math.pi/2)))
        for d, p, yaw in sorted(C, key=lambda q: abs(q[0]-9)):
            if d < reach and s.inreg(*p) and s.at(*p, s.road) == 0 and s.at(*p) in (2, 8) and clear(*p, 1.5) and all(math.dist(p, q[0]) > apart for q in out): out.append((p, yaw))
            if len(out) == n: break
        return out
    def write(s, path):
        xy = lambda P: [dict(x=round(float(p[0]), 2), y=round(float(p[1]), 2)) for p in P]; c = {}
        for q in s.done: c.setdefault(q[2], {}); c[q[2]][q[0]] = c[q[2]].get(q[0], 0)+1
        json.dump(dict(rail=xy(s.L['rail']), crossings=[dict(x=k['at'][0], y=k['at'][1], yaw=k['yaw'], rail=k['rail'], width=k['width']) for k in s.L['crossings']], districts=[dict(id=d['id'], name=d['name'], hi=d['hi'], zone=d['zone'], x=d['at'][0], y=d['at'][1]) for d in s.L['districts']]), open(path, 'w'), ensure_ascii=False)
        json.dump(dict(total=len(s.done), per_district={k: c.get(k, {}) for k in s.ids}, notes=s.notes, plates=len(s.plates), all=s.done), open(os.path.join(os.path.dirname(path), 'posters.json'), 'w'), ensure_ascii=False, indent=0)
        print('posters', len(s.done), 'plates', len(s.plates), s.notes)
