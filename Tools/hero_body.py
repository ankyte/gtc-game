"""The player's own body with all 52 bones, the backpack and the parachute, ready for the game: HeroData/<name>.bin and its textures. HeroBaker.cs makes Unity assets of them.
Run: blender -b --factory-startup -P Tools/hero_body.py -- <folder with hero_ch08, backpack, parachute>"""
import bpy, bmesh, shutil, os, sys, struct, json, math, numpy as np
from mathutils import Matrix, Vector
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); from hero_bones import FULL
SRC = sys.argv[-1]; OUT = os.path.join(HERE, '../HeroData'); os.makedirs(OUT, exist_ok=True); M = np.array([[-1, 0, 0], [0, 0, 1], [0, -1, 0]], float); HEIGHT = 1.78
def start(f): bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, f)); return [o for o in bpy.context.scene.objects if o.type == 'MESH']
def act(o):
    for q in bpy.context.selected_objects: q.select_set(False)
    o.select_set(True); bpy.context.view_layer.objects.active = o
def picture(img, name, size): i = img.copy(); i.scale(size, size); i.filepath_raw = os.path.join(OUT, name + '.png'); i.file_format = 'PNG'; i.save()
def write(name, objs, sub, weights=None, meta=None, turn=None):
    """One mesh with a part per material: position, normal, uv, and for a body four bones per corner."""
    dg = bpy.context.evaluated_depsgraph_get(); V, F = [], {}; seen = {}
    for o in objs:
        me = o.data; me.calc_loop_triangles(); W = np.array(o.matrix_world); W3 = np.linalg.inv(W[:3, :3]).T; uv = me.uv_layers.active.data; names = {g.index: g.name for g in o.vertex_groups}; nr = me.corner_normals; bw = {}
        if weights is not None:
            for v in me.vertices: w = sorted(((g.weight, weights[names[g.group]]) for g in v.groups if names[g.group] in weights and g.weight > .001), reverse=True)[:4]; t = sum(x for x, _ in w) or 1; bw[v.index] = [(x / t, b) for x, b in w] + [(0, 0)] * (4 - len(w)) if w else [(1, 0)] + [(0, 0)] * 3
        for t in me.loop_triangles:
            k = sub(me.materials[t.material_index].name); tri = []
            for l in t.loops:
                vi = me.loops[l].vertex_index; n = nr[l].vector; u = uv[l].uv; key = (o.name, k, vi, round(n.x, 2), round(n.y, 2), round(n.z, 2), round(u.x, 4), round(u.y, 4))
                if key not in seen:
                    p = M @ (W @ np.array([*me.vertices[vi].co, 1]))[:3]; q = M @ (W3 @ np.array(n)); q /= np.linalg.norm(q) or 1; row = [*p, *q, u.x, u.y]
                    if weights is not None: row += [x for x, _ in bw[vi]] + [float(b) for _, b in bw[vi]]
                    seen[key] = len(V); V.append(row)
                tri.append(seen[key])
            F.setdefault(k, []).append((tri[0], tri[2], tri[1]) if False else tuple(tri))
    V = np.array(V, '<f4')
    if turn: turn(V)
    # which way round Unity wants the corners: the face has to look the way its normals do
    for k, f in F.items(): f = np.array(f); a, b, c = V[f[:, 0], :3], V[f[:, 1], :3], V[f[:, 2], :3]; good = (np.cross(b - a, c - a) * V[f[:, 0], 3:6]).sum(1); f[good < 0] = f[good < 0][:, ::-1]; F[k] = f
    j = json.dumps(dict(meta or {}, verts=len(V), width=V.shape[1], subs=list(F), counts=[len(f) * 3 for f in F.values()])).encode(); j += b' ' * (-len(j) % 4)
    open(os.path.join(OUT, name + '.bin'), 'wb').write(struct.pack('<i', len(j)) + j + V.tobytes() + b''.join(f.astype('<i4').tobytes() for f in F.values())); print('OK', name, len(V), 'corners', {k: len(f) for k, f in F.items()}, V[:, :3].min(0).round(3), V[:, :3].max(0).round(3))
# ---- the body, in its T-pose
objs = start('hero_ch08/Ch08_nonPBR.fbx'); arm = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE'); arm.data.pose_position = 'REST'; bpy.context.view_layer.update(); pre = next(b.name for b in arm.data.bones if b.name.endswith('Hips'))[:-4]; at = {b: M @ np.array(arm.matrix_world @ arm.data.bones[pre + b].head_local) for b in FULL}
W = {pre + b: i for i, b in enumerate(FULL)}
for b in arm.data.bones:   # finger tips and the top of the head follow what they sit on
    q = b
    while q and q.name not in W: q = q.parent
    if q: W[b.name] = W[q.name]
sub = lambda n: {'Ch08_body': 'Skin', 'Ch08_body1': 'Cloth', 'Ch08_hair': 'Hair'}[n]
write('Hero', objs, sub, W, dict(joints=[float(x) for b in FULL for x in at[b]], bones=FULL))
mats = bpy.data.materials
def tex(m, sock):
    for l in mats[m].node_tree.links:
        if l.to_socket.name == sock and getattr(l.from_node, 'image', None): return l.from_node.image
for m, k, s in (('Ch08_body', 'Skin', 2048), ('Ch08_body1', 'Cloth', 2048), ('Ch08_hair', 'Hair', 1024)): picture(tex(m, 'Base Color'), 'Hero_' + k, s); picture(tex(m, 'Color'), 'Hero_' + k + '_n', s)
# ---- the backpack: straps to the front of the pack, where the back of a person goes
objs = start('backpack/source/Backpack-Outdoor-01.fbx'); keep = dict(main=6000, cover=3000, pouch=6000, strap=9000, bolt=900, buckle=2600, frame=2600)
for o in objs:
    k = next(x for x in keep if o.data.materials[0].name.startswith(x)); act(o); n = sum(len(p.vertices) - 2 for p in o.data.polygons); d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, keep[k] / n); bpy.ops.object.modifier_apply(modifier='d')
def face(V): V[:, [0, 2]] *= -1; V[:, [3, 5]] *= -1   # straps towards +Z, the way the wearer looks
write('Backpack', objs, lambda n: next(x for x in keep if n.startswith(x)).title(), turn=face); T = os.path.join(SRC, 'backpack/textures')
for f, k, s in (('main.009', 'Main', 1024), ('cover.005', 'Cover', 1024), ('pouch_003.004', 'Pouch', 1024), ('strap_003.017', 'Strap', 1024), ('frame_002', 'Frame', 256), ('bolt_005.001', 'Bolt', 256), ('buckle_002.002', 'Buckle', 256)):
    picture(bpy.data.images.load(f'{T}/bag5_{f}_BaseColor.png'), 'Backpack_' + k, s)
    if s > 256: picture(bpy.data.images.load(f'{T}/bag5_{f}_Normal.png'), 'Backpack_' + k + '_n', s)
# ---- the parachute: the cloth made round, the lines left as they are
o = start('parachute/source/ParachuteSimple.fbx')[0]; act(o); bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0005 / o.matrix_world.to_scale().x); seen = set(); cloth = set()
for v in bm.verts:
    if v in seen: continue
    st = [v]; c = []; seen.add(v)
    while st:
        x = st.pop(); c.append(x)
        for e in x.link_edges:
            y = e.other_vert(x)
            if y not in seen: seen.add(y); st.append(y)
    if len(c) > 40: cloth |= set(c)
print('cloth', len(cloth), 'of', len(bm.verts)); ids = [f.index for f in bm.faces if all(v in cloth for v in f.verts)]; bm.to_mesh(o.data); bm.free(); inside = set(ids); mm = bpy.data.materials.new('Cloth'); o.data.materials.append(mm)
for p in o.data.polygons: p.material_index = 1 if p.index in inside else 0; p.use_smooth = p.index in inside
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='DESELECT'); bpy.ops.object.mode_set(mode='OBJECT')
for p in o.data.polygons: p.select = p.index in inside
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.separate(type='SELECTED'); bpy.ops.object.mode_set(mode='OBJECT'); parts = [q for q in bpy.context.scene.objects if q.type == 'MESH']; c = max(parts, key=lambda q: len(q.data.polygons) if q.data.polygons[0].material_index == 1 else 0); act(c)
if c.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
m = c.modifiers.new('s', 'SUBSURF'); m.levels = 2; m.boundary_smooth = 'PRESERVE_CORNERS'; bpy.ops.object.modifier_apply(modifier='s')
write('Parachute', parts, lambda n: 'Cloth' if n == 'Cloth' else 'Line'); T = os.path.join(SRC, 'parachute/textures')
i = bpy.data.images.load(T + '/Parachute_D.png'); i.scale(1024, 512); i.filepath_raw = OUT + '/Parachute_Cloth.png'; i.file_format = 'PNG'; i.save(); shutil.copyfile(T + '/Parachute_N.png', OUT + '/Parachute_Cloth_n.png')
