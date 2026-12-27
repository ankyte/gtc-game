"""Renders converted models from ModelData side by side: preview.py -- out.png lodname id id ..."""
import bpy, sys, os, json, math, numpy as np
from mathutils import Matrix, Vector
a = sys.argv[sys.argv.index('--') + 1:]; out, lodn, ids = a[0], a[1], a[2:]; R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'ModelData'); bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
PAR = [-1, 0, 1, 1, 3, 1, 5, 0, 7, 0, 9, 8, 10]
def rx(d): return Matrix.Rotation(math.radians(d), 4, 'X')
def load(id, lod, pose):
    d = f'{R}/{id}'; j = json.load(open(d + '/model.json')); f = open(d + '/model.bin', 'rb'); res = []
    for m in j['meshes']:
        n = m['verts']; g = lambda c, t='<f4': np.frombuffer(f.read(n * c * 4), t).reshape(n, c); P, N, U = g(3), g(3), g(2); B = W = None
        if m['skinned']: B, W = g(4, '<i4'), g(4)
        T = [np.frombuffer(f.read(t * 12), '<i4').reshape(-1, 3) for t in m['tris']]
        want = m['name'] == lod or (lod == 'lod0' and m['name'].startswith('wheel'))
        if not want: continue
        P = P.copy()
        if m['name'].startswith('wheel'): k = int(m['name'][5:]) * 5; P += np.array(j['wheels'][k:k + 3])
        if W is not None and pose:
            J = np.array(j['joints']).reshape(-1, 3); ang = {7: -28, 9: 28, 8: 12, 10: 55, 3: 26, 5: -26, 4: -25, 6: -25} if pose == 1 else {7: -84, 9: -84, 8: 80, 10: 80, 3: -42, 5: -42, 4: -38, 6: -38}; M = []
            for b in range(13): o = J[b] - (J[PAR[b]] if PAR[b] >= 0 else 0); L = Matrix.Translation(o) @ rx(ang.get(b, 0)); M.append(M[PAR[b]] @ L if PAR[b] >= 0 else L)
            M = np.array([np.array(m_ @ Matrix.Translation(-Vector(J[b]))) for b, m_ in enumerate(M)]); h = np.c_[P, np.ones(n)]; P = np.einsum('ij,ijkl,il->ik', W, M[B], h)[:, :3]
        res.append((np.stack([-P[:, 0], -P[:, 2], P[:, 1]], 1), U, T, m['subs']))
    return j, res
xo = 0; hi = 0; row = []
im = {}
for i, id in enumerate(ids):
    id, _, one = id.partition(':'); lodn = one or a[1]   # 'Cow:walk3' shows one pose
    for pose in ((0, 1, 2) if json.load(open(f'{R}/{id}/model.json'))['kind'] == 'person' else (0,)):
        j, res = load(id, lodn, pose); r_ = math.radians(float(os.environ.get('ROT', '0'))); res = [(np.stack([P[:, 0] * math.cos(r_) - P[:, 1] * math.sin(r_), P[:, 0] * math.sin(r_) + P[:, 1] * math.cos(r_), P[:, 2]], 1), U, T, s_) for P, U, T, s_ in res]; X = np.concatenate([r[0] for r in res]); w = X[:, 0].max() - X[:, 0].min(); dy = X[:, 1].max() - X[:, 1].min(); xo += max(w, dy * .8) / 2 + .12 * max(1, w * .3)
        for P, U, T, subs in res:
            me = bpy.data.meshes.new('m'); F = np.concatenate(T)[:, [0, 2, 1]]; me.from_pydata((P + [xo, 0, 0]).tolist(), [], F.tolist()); uv = me.uv_layers.new(); uv.uv.foreach_set('vector', U[F.ravel()].astype(np.float32).ravel())
            c = 0
            for s, t in zip(subs, T):
                m = bpy.data.materials.new(s); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']; b.inputs['Roughness'].default_value = .6
                if s in ('Body', 'Enamel', 'Hair', 'Leaf'):
                    n = m.node_tree.nodes.new('ShaderNodeTexImage'); n.image = im.setdefault(id, bpy.data.images.load(f'{R}/{id}/colour.png')); m.node_tree.links.new(n.outputs[0], b.inputs['Base Color'])
                    if s != 'Body': m.node_tree.links.new(n.outputs[1], b.inputs['Alpha'])
                    if s in ('Body', 'Enamel') and j['normal']: q = m.node_tree.nodes.new('ShaderNodeTexImage'); q.image = bpy.data.images.load(f'{R}/{id}/normal.png'); q.image.colorspace_settings.name = 'Non-Color'; z = m.node_tree.nodes.new('ShaderNodeNormalMap'); m.node_tree.links.new(q.outputs[0], z.inputs['Color']); m.node_tree.links.new(z.outputs[0], b.inputs['Normal'])
                else: b.inputs['Base Color'].default_value = {'Paint': (*[x ** 2.2 for x in j['paint']], 1), 'Roof': (.85, .5, .02, 1), 'Metal': (.5, .5, .5, 1), 'Glass': (.01, .012, .015, 1)}.get(s, (1, 0, 0, 1)); b.inputs['Roughness'].default_value = .15; b.inputs['Metallic'].default_value = 1 if s == 'Metal' else 0
                me.materials.append(m); [setattr(p, 'material_index', len(me.materials) - 1) for p in me.polygons[c:c + len(t)]]; c += len(t)
            for p in me.polygons: p.use_smooth = True
            if not any(s in ('Hair', 'Leaf') for s in subs) and j['kind'] != 'person': me.set_sharp_from_angle(angle=.7)
            sc.collection.objects.link(bpy.data.objects.new(id, me))
        hi = max(hi, X[:, 2].max()); xo += max(w, dy * .8) / 2
g = bpy.data.meshes.new('g'); g.from_pydata([(-50, -50, 0), (50 + xo, -50, 0), (50 + xo, 50, 0), (-50, 50, 0)], [], [(0, 1, 2, 3)]); sc.collection.objects.link(bpy.data.objects.new('g', g))
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.5, .6, .75, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .7
s = bpy.data.lights.new('s', 'SUN'); s.energy = 3; so = bpy.data.objects.new('s', s); so.rotation_euler = (.8, .2, -.5); sc.collection.objects.link(so)
c = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', c); sc.collection.objects.link(co); sc.camera = co; hi = max(hi, float(os.environ.get('HI', '0'))); c.type = 'ORTHO'; c.ortho_scale = max(xo + .1, hi * 1.2); an = math.radians(float(os.environ.get('AZ', '20'))); el = math.radians(float(os.environ.get('EL', '10'))); d = Vector((math.sin(an) * math.cos(el), -math.cos(an) * math.cos(el), math.sin(el))); t = Vector((xo / 2, 0, hi / 2)); co.location = t + d * 40; co.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'; sc.render.resolution_x = 1600; sc.render.resolution_y = int(1600 * min(1, hi * 1.25 / c.ortho_scale + .03)); sc.view_settings.view_transform = 'Standard'; sc.render.filepath = out; sc.render.image_settings.file_format = 'JPEG'; bpy.ops.render.render(write_still=True)
