# for convert.py: takes the makers' badges and model names off a car. "badges" in models.json lists windows [side, x0, z0, x1, z1] in metres,
# side one of front, back, left, right; x is across the picture as one looks at that side. Every loose piece that lies wholly inside a window goes,
# if it is in the outermost 60 cm (or the depth given as a sixth number).
# To find the windows:  LOOK=<folder> Tools/convert.sh <downloads> Alto   draws the four sides with a line each 10 cm and converts nothing.
VIEW = dict(front=((1, 0, 0), (0, -1, 0)), back=((-1, 0, 0), (0, 1, 0)), left=((0, 1, 0), (1, 0, 0)), right=((0, -1, 0), (-1, 0, 0)))   # across the picture, towards the viewer
def islands(o, weld=.00005):
    """Loose pieces of a mesh, as lists of face numbers. Points in one place count as joined."""
    n = len(o.data.vertices); co = np.empty(n * 3, np.float32); o.data.vertices.foreach_get('co', co); co = co.reshape(-1, 3); _, w = np.unique(np.round(co / weld).astype(np.int64), axis=0, return_inverse=True); w = w.ravel(); up = list(range(w.max() + 1))
    def root(a):
        while up[a] != a: up[a] = up[up[a]]; a = up[a]
        return a
    for p in o.data.polygons:
        r = root(w[p.vertices[0]])
        for v in p.vertices[1:]: up[root(w[v])] = r
    out = {}
    for p in o.data.polygons: out.setdefault(root(w[p.vertices[0]]), []).append(p.index)
    return co, list(out.values())
def strip(obs, windows):
    lo, hi = bounds(obs); gone = [0] * len(windows)
    for o in obs:
        co, isl = islands(o); bad = []
        for fs in isl:
            q = co[sorted({v for f in fs for v in o.data.polygons[f].vertices})]
            for k, (side, x0, z0, x1, z1, *deep) in enumerate(windows):
                r, t = map(np.array, VIEW[side]); u = q @ r; d = q @ t; far = max(np.array(lo) @ t, np.array(hi) @ t)
                if u.min() >= x0 and u.max() <= x1 and q[:, 2].min() >= z0 and q[:, 2].max() <= z1 and d.max() > far - (deep or [.6])[0]: bad += fs; gone[k] += 1; break
        if bad: bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.faces[i] for i in bad], context='FACES'); bm.to_mesh(o.data); bm.free()
    if os.environ.get('ASK'):
        side, x0, z0, x1, z1 = json.loads(os.environ['ASK']); r, t = map(np.array, VIEW[side])
        for o in [o for o in obs if len(o.data.polygons)]:
            co, isl = islands(o)
            for fs in isl:
                q = co[sorted({v for f in fs for v in o.data.polygons[f].vertices})]; u = q @ r; i = (u > x0) & (u < x1) & (q[:, 2] > z0) & (q[:, 2] < z1)
                if i.any(): print('ASK', o.name, o.data.materials[o.data.polygons[fs[0]].material_index].name, 'faces', len(fs), 'x %.3f..%.3f z %.3f..%.3f' % (u.min(), u.max(), q[:, 2].min(), q[:, 2].max()), 'depth %.3f..%.3f' % ((q @ t)[i].min(), (q @ t)[i].max()), 'points inside', int(i.sum()))
    print('BADGES pieces taken off per window', gone); return [o for o in obs if len(o.data.polygons)]
def hubs(groups, wheels, r, look):
    """A plain cap over the maker's sign in the middle of every wheel: "hubs": [radius, colour]."""
    out = []
    for i, (g, w) in enumerate(zip(groups, wheels)):
        s = 1 if w['c'][0] > 0 else -1; out.append(caps(g, [['left' if s > 0 else 'right', w['c'][1] * s, w['c'][2], r, r, look]], f'wheel{i}') if g else g)
    return out
def caps(obs, spots, hub=None):
    """Smooth blanks where a badge left a hole or is moulded into the body: "caps": [[side, x, z, half width, half height, colour or name of a material, squareness]]."""
    out = []
    for side, x, z, rx, rz, look, *sq in spots:
        r, t = map(Vector, VIEW[side]); up = Vector((0, 0, 1)); e = 2 / (sq or [2])[0]; vs, fs = [], []
        for o in obs:   # only what lies near this place
            b = len(vs); vs += [v.co for v in o.data.vertices]; fs += [[b + i for i in p.vertices] for p in o.data.polygons if abs(p.center @ r - x) < rx + .4 and abs(p.center.z - z) < rz + .3]
        tree = BVHTree.FromPolygons(vs, fs); far = max(v @ t for v in vs) + 1; hit = []
        for a in np.linspace(-1, 1, 13):
            for b in np.linspace(-1, 1, 13):
                if a * a + b * b > 1.02 and e == 1: continue
                h = tree.ray_cast(r * (x + a * rx) + up * (z + b * rz) + t * far, -t)
                if h[0] and (not hit or True): hit.append((a, b, h[0] @ t))
        q = np.array(hit); q = q[q[:, 2] > q[:, 2].max() - .06]; k, *_ = np.linalg.lstsq(np.c_[q[:, :2], np.ones(len(q))], q[:, 2], rcond=None); k[0] = 0 if abs(x) < .1 else k[0]; k[:2] = 0 if hub else k[:2]; top = float((q[:, 2] - q[:, :2] @ k[:2]).max())
        if isinstance(look, str): m = next(m for m in bpy.data.materials if re.search(look, m.name, re.I))
        else: m = bpy.data.materials.new('Cap'); m.use_nodes = True; b_ = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); b_.inputs['Base Color'].default_value = (*[c ** 2.2 for c in look], 1); m.diffuse_color = (*look, 1)
        for lod_, n, rings in ((hub, 18, ((1, -.012), (1, .0015), (.9, .0035))),) if hub else (('lod0', 40, ((1, -.035), (1, .002), (.93, .0045), (.6, .0065))), ('lod1', 14, ((1, -.02), (1, .003)))):
            P, F = [], []
            for s_, d in rings:
                for i in range(n): an = 2 * math.pi * i / n; c, s = math.cos(an), math.sin(an); a = math.copysign(abs(c) ** e, c) * s_; b = math.copysign(abs(s) ** e, s) * s_; P.append(r * (x + a * rx) + up * (z + b * rz) + t * (top + a * k[0] + b * k[1] + d))
            P.append(r * x + up * z + t * (top + rings[-1][1] + .0005)); j = len(rings)
            for g in range(j - 1): F += [(g * n + i, g * n + (i + 1) % n, g * n + n + (i + 1) % n, g * n + n + i) for i in range(n)]
            F += [((j - 1) * n + i, (j - 1) * n + (i + 1) % n, j * n) for i in range(n)]
            me = bpy.data.meshes.new('cap'); me.from_pydata([tuple(p) for p in P], [], F); me.materials.append(m); me.update()
            if sum((p.normal @ t for p in me.polygons), 0) < 0: me.flip_normals()
            c = bpy.data.objects.new('cap_' + lod_, me); c['only'] = lod_; sc.collection.objects.link(c); out.append(c)
    print('CAPS', len(spots)); return obs + out
def show(obs, folder):
    obs = [o for o in obs if o.get('only', 'lod0') == 'lod0']
    for o in list(sc.objects):
        if o not in obs: o.hide_render = True
    lo, hi = bounds(obs); g = bpy.data.curves.new('g', 'CURVE'); g.dimensions = '3D'; g.bevel_depth = .0006; go = bpy.data.objects.new('g', g); sc.collection.objects.link(go); gm = bpy.data.materials.new('g'); gm.diffuse_color = (1, 0, 0, 1); g.materials.append(gm)
    cam = bpy.data.cameras.new('c'); cam.type = 'ORTHO'; co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co; sc.render.engine = 'BLENDER_WORKBENCH'; sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sh.show_cavity = True; sh.cavity_type = 'BOTH'; sh.curvature_ridge_factor = 2; sh.show_object_outline = False
    sc.view_settings.view_transform = 'Standard'
    for side, (r, t) in VIEW.items():
        r, t = Vector(r), Vector(t); up = Vector((0, 0, 1)); w = max(abs(lo @ r), abs(hi @ r)); far = max(lo @ t, hi @ t); top = min(hi.z, float(os.environ.get('LOOKTOP', 1.35))); wide = 2 * w + .06; g.splines.clear()
        for k in range(-int(w * 10), int(w * 10) + 1): s = g.splines.new('POLY'); s.points.add(1); a = r * k * .1 + t * (far + .1); s.points[0].co = (*(a + up * .2), 1); s.points[1].co = (*(a + up * (.26 if k % 5 else .34)), 1)
        for k in range(2, int(top * 10) + 1): s = g.splines.new('POLY'); s.points.add(1); a = r * -w + t * (far + .1) + up * k * .1; s.points[0].co = (*a, 1); s.points[1].co = (*(a + r * (.04 if k % 5 else .1)), 1)
        sc.render.resolution_x = 1900 if side in ('front', 'back') else 2400; sc.render.resolution_y = int(sc.render.resolution_x * (top - .15) / wide); cam.ortho_scale = wide; cam.clip_end = 50
        co.matrix_world = Matrix(((r.x, 0, t.x, t.x * (far + 5)), (r.y, 0, t.y, t.y * (far + 5)), (0, 1, 0, (top + .15) / 2), (0, 0, 0, 1))); sc.render.filepath = f'{folder}/{ID}_{side}.png'; bpy.ops.render.render(write_still=True)
