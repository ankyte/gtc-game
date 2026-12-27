# Puts people whose downloads use other bone names, two people in one file, or parts tied to no bone into the shape the converter expects.
def _side(n): return 'Left' if re.search(r'_L$', n) else 'Right' if re.search(r'_R$', n) else ''
def _drop(f):
    for o in [o for o in bpy.data.objects if f(o)]: bpy.data.objects.remove(o)
if ID == 'LongKurta':   # a full production rig: keeps the rest pose, and thirteen plain bones in place of five hundred
    rig = bpy.data.objects['IndianMaleCharacter-Rig']; rig.data.pose_position = 'REST'; wanted = [bpy.data.objects[n] for n in ('IndianMale', 'Pant', 'Kurta', 'Hairs')]
    for o in wanted:
        for m in list(o.modifiers):
            if m.type == 'ARMATURE': o.modifiers.remove(m)
            elif m.type == 'SUBSURF': m.levels = 1 if o.name != 'IndianMale' else 0
    bpy.context.view_layer.update(); W = rig.matrix_world; B = rig.data.bones; at = lambda n: W @ B[n].head_local
    def plain(g):
        n = g.replace('DEF-', ''); s = _side(n)
        for pat, to in (('lowerarm|lwrm', 'ForeArm'), ('hand|thumb|index|middle|ring|pinky', 'Hand'), ('upperarm|bcs|tcs', 'Arm'), ('shld', 'Arm'), ('clavicle|breast|pct', 'Shoulder'), ('foot|toes', 'Foot'), ('calf|lwrl|lowerleg', 'Leg'), ('thigh|lgs', 'UpLeg'), ('glt', 'Hips')):
            if re.search(pat, n): return to if to == 'Hips' else s + to
        return 'Head' if n == 'head' else 'Neck' if re.search('neck|nk_', n) else 'Spine2' if re.search('spine03|bk_', n) else 'Spine1' if re.search('spine02|spn', n) else 'Spine' if re.search('spine01|abd', n) else 'Hips' if 'pelvis' in n else None
    out = []
    for o in wanted:
        n = freeze(o); nm = {g.index: (plain(g.name) if g.name.startswith('DEF-') else None) for g in n.vertex_groups}; acc = [{} for _ in n.data.vertices]
        for v in n.data.vertices:
            for e in v.groups:
                t = nm.get(e.group)
                if t: acc[v.index][t] = acc[v.index].get(t, 0) + e.weight
            if not acc[v.index]: acc[v.index]['Head' if o.name == 'Hairs' else 'Hips'] = 1
        n.vertex_groups.clear(); gs = {t: n.vertex_groups.new(name=t) for t in {t for a in acc for t in a}}
        for i, a in enumerate(acc):
            for t, w in a.items(): gs[t].add([i], w, 'REPLACE')
        n.name = o.name + '_plain'; out.append(n)
    J_ = dict(Hips='DEF-pelvis', Spine='DEF-spine01', Spine1='DEF-spine02', Spine2='DEF-spine03', Neck='DEF-neck', Head='DEF-head')
    for s, k in (('Left', '_L'), ('Right', '_R')): J_.update({s + 'Shoulder': 'DEF-clavicle' + k, s + 'Arm': 'DEF-upperarm' + k, s + 'ForeArm': 'DEF-lowerarm' + k, s + 'Hand': 'DEF-hand' + k, s + 'UpLeg': 'DEF-thigh' + k, s + 'Leg': 'DEF-calf' + k, s + 'Foot': 'DEF-foot' + k})
    pos = {k: at(v).copy() for k, v in J_.items()}; _drop(lambda o: o not in out); ad = bpy.data.armatures.new('plain'); arm_ = bpy.data.objects.new('plain', ad); sc.collection.objects.link(arm_); only(arm_); bpy.ops.object.mode_set(mode='EDIT')
    par = dict(Spine='Hips', Spine1='Spine', Spine2='Spine1', Neck='Spine2', Head='Neck'); [par.update({s + 'Shoulder': 'Spine2', s + 'Arm': s + 'Shoulder', s + 'ForeArm': s + 'Arm', s + 'Hand': s + 'ForeArm', s + 'UpLeg': 'Hips', s + 'Leg': s + 'UpLeg', s + 'Foot': s + 'Leg'}) for s in ('Left', 'Right')]
    for k, p in pos.items(): b = ad.edit_bones.new(k); b.head = p; b.tail = p + Vector((0, 0, .05))
    for k, p in par.items(): ad.edit_bones[k].parent = ad.edit_bones[p]
    bpy.ops.object.mode_set(mode='OBJECT')
    for o in out: m = o.modifiers.new('a', 'ARMATURE'); m.object = arm_
elif ID == 'PinkKurta':   # every name wrapped in Default_..._Default
    a_ = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); cut = lambda n: re.sub('^Default_|_Default$', '', n)
    for b in a_.data.bones: b.name = cut(b.name)
    for o in meshes():
        for g in o.vertex_groups: g.name = cut(g.name)
elif ID in ('SouthSaree', 'SouthKurta'):   # two women side by side in one file
    keep_ = 'Armature.001' if ID == 'SouthSaree' else 'Kannamma01'; _drop(lambda o: o.name != keep_ and not (o.parent and o.parent.name == keep_)); a_ = bpy.data.objects[keep_]
    if a_.animation_data: a_.animation_data.action = None
elif ID == 'ModiB':   # glasses and pen are loose parts
    for n, b in (('Glasses', 'mixamorig:Head'), ('Pen in pocket', 'mixamorig:Spine2')):
        o = bpy.data.objects[n]; o.vertex_groups.clear(); g = o.vertex_groups.new(name=b); g.add(list(range(len(o.data.vertices))), 1, 'REPLACE'); m = o.modifiers.new('a', 'ARMATURE'); m.object = bpy.data.objects['Modi Ji']
elif ID == 'Alex':   # the hip bone came in as the skeleton itself
    a_ = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); only(a_); bpy.ops.object.mode_set(mode='EDIT'); eb = a_.data.edit_bones; h = eb.new('Hips'); h.head = (eb['LeftUpLeg'].head + eb['RightUpLeg'].head) / 2; h.tail = eb['Spine'].head if (eb['Spine'].head - h.head).length > 1e-3 else h.head + Vector((0, .01, 0))
    for n in ('Spine', 'LeftUpLeg', 'RightUpLeg'): eb[n].use_connect = False; eb[n].parent = h
    bpy.ops.object.mode_set(mode='OBJECT')
