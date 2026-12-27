"""Prep for convert.py: gives the main character a skeleton. The download is six loose parts without one.
Joints are placed by eye on the model; each part follows them by where it sits on the body."""
import numpy as np
from mathutils import Matrix, Vector
S = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
J = dict(Hips=(0, .02, .0), Spine1=(0, .03, .2), Neck1=(0, .03, .6), Head=(0, .02, .68),
         Arm=(.185, .035, .47), ForeArm=(.325, .075, .2), Hand=(.415, .045, -.08), UpLeg=(.095, .02, -.05), Leg=(.15, .03, -.52), Foot=(.174, .07, -.92))
objs = [o for o in sc.objects if o.type == 'MESH']
for o in objs:   # he faces the other way
    o.data.transform(Matrix.Rotation(math.pi, 4, 'Z') @ o.matrix_world); o.matrix_world = Matrix(); part = o.data.materials[0].name[-3:]
    if part == '012':   # no texture came for the boots: leather, with a rubber sole
        for name in ('Boot', 'Sole'): m = bpy.data.materials.new(name); o.data.materials.append(m)
        for p in o.data.polygons: p.material_index = 2 if p.center.z < -.985 else 1
    # the download is cut open along its texture seams; join it first, or smoothing pulls the cut edges apart
    n0 = len(o.data.vertices); rim = lambda bm: sum(e.is_boundary for e in bm.edges); bm = bmesh.new(); bm.from_mesh(o.data); r0 = rim(bm); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.00005); print('  joined', part, n0, '->', len(bm.verts), 'open edges', r0, '->', rim(bm)); bm.to_mesh(o.data); bm.free()
    # one round of smoothing takes the corners off the low-poly outline
    bpy.context.view_layer.objects.active = o; m = o.modifiers.new('s', 'SUBSURF'); m.levels = m.render_levels = 1; m.boundary_smooth = 'PRESERVE_CORNERS'; m.uv_smooth = 'PRESERVE_BOUNDARIES'
    for q in bpy.context.selected_objects: q.select_set(False)
    o.select_set(True); bpy.ops.object.modifier_apply(modifier='s')

arm = bpy.data.objects.new('Rig', bpy.data.armatures.new('Rig')); sc.collection.objects.link(arm); bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); eb = arm.data.edit_bones
def bone(n, at, to, parent=None): b = eb.new(n); b.head = at; b.tail = to; b.parent = eb.get(parent) if parent else None
bone('Hips', J['Hips'], J['Spine1']); bone('Spine1', J['Spine1'], J['Neck1'], 'Hips'); bone('Neck1', J['Neck1'], J['Head'], 'Spine1'); bone('Head', J['Head'], (0, .02, .9), 'Neck1')
for side, s in (('Left', 1), ('Right', -1)):
    P = lambda k: Vector((J[k][0] * s, J[k][1], J[k][2]))
    bone(side + 'Arm', P('Arm'), P('ForeArm'), 'Spine1'); bone(side + 'ForeArm', P('ForeArm'), P('Hand'), side + 'Arm'); bone(side + 'Hand', P('Hand'), P('Hand') + Vector((0, 0, -.15)), side + 'ForeArm')
    bone(side + 'UpLeg', P('UpLeg'), P('Leg'), 'Hips'); bone(side + 'Leg', P('Leg'), P('Foot'), side + 'UpLeg'); bone(side + 'Foot', P('Foot'), P('Foot') + Vector((0, -.15, -.05)), side + 'Leg')
bpy.ops.object.mode_set(mode='OBJECT')

def weights(p, part):
    """Bone weights for points (n, 3)."""
    x, y, z = p.T; a = np.abs(x); w = {}; left = S(-.035, .035, x) if part in ('007', '008') else (x > 0) * 1.
    if part == '012': f = 1 - S(-.93, -.84, z); return {'LeftFoot': f * left, 'RightFoot': f * (1 - left), 'LeftLeg': (1 - f) * left, 'RightLeg': (1 - f) * (1 - left)}
    if part in ('010', '011'): h = S(.6, .68, z) if part == '010' else np.ones_like(z); return {'Head': h, 'Spine1': 1 - h}
    leg = 1 - S(-.17, .03, z); 
    if part == '007': k = 1 - S(-.61, -.43, z); return {'Hips': 1 - leg, 'LeftUpLeg': leg * (1 - k) * left, 'RightUpLeg': leg * (1 - k) * (1 - left), 'LeftLeg': leg * k * left, 'RightLeg': leg * k * (1 - left)}
    # shirt, chain, scarf, arms and gloves
    line = np.interp(z, [.1, .22, .29, .57], [.25, .235, .205, .17]); soft = np.interp(z, [.2, .3, .5], [.012, .035, .06]); up = S(-1, 1, (a - line) / soft); d = np.array(J['ForeArm']) - np.array(J['Arm']); L = np.linalg.norm(d); t = ((np.stack([a, y, z], 1) - np.array(J['Arm'])) @ (d / L)); f = S(-.05, .05, t - L); r = x > 0
    for side, on in (('Left', r), ('Right', ~r)): w[side + 'Arm'] = up * (1 - f) * on; w[side + 'ForeArm'] = up * f * on
    rest = 1 - up; head = S(.6, .7, z) * (part == '008') if part == '008' else 0 * z; chest = S(.0, .26, z); low = 1 - chest
    w['Head'] = rest * head; w['Spine1'] = rest * (1 - head) * chest; w['Hips'] = rest * (1 - head) * low * (1 - leg); w['LeftUpLeg'] = rest * low * leg * left; w['RightUpLeg'] = rest * low * leg * (1 - left); return w
for o in objs:
    part = o.data.materials[0].name[-3:]; p = np.array([v.co for v in o.data.vertices]); q = p.copy(); chain = np.zeros(len(p), bool)
    # small loose things, such as the pouches and the pendant, move as one piece
    up_ = list(range(len(p)))
    def find(i):
        while up_[i] != i: up_[i] = up_[up_[i]]; i = up_[i]
        return i
    for e in o.data.edges: up_[find(e.vertices[0])] = find(e.vertices[1])
    ids = np.array([find(i) for i in range(len(p))])
    if part in ('007', '008'):
        for i in np.unique(ids):
            s = ids == i; size = np.ptp(p[s], 0)
            if size.max() < .2 and s.sum() > 3: q[s] = p[s].mean(0); chain[s] = size.max() < .1 and abs(q[s][0, 0]) < .2 and q[s][0, 2] < .68; print('  rigid', part, int(s.sum()), p[s].mean(0).round(2), size.round(2))
    q[chain, 2] = np.minimum(q[chain, 2], .59)   # the neck chain lies on the chest, it does not turn with the head
    for n, v in weights(q, part).items():
        g = o.vertex_groups.new(name=n)
        for i in np.nonzero(v > .004)[0]: g.add([int(i)], float(v[i]), 'REPLACE')
    m = o.modifiers.new('a', 'ARMATURE'); m.object = arm
