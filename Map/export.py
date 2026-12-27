"""Writes glTF 2.0 for any engine: kit/*.glb, chunks/*.gltf (shared textures), lod1/, collision/, plus JSON for placements and traffic."""
import bpy, os, json, time, shutil, glob
def run(HERE, KIT, CK, stats, graph, CH, shard=0, shards=1):
    t0 = time.time(); E = os.path.join(HERE, 'export'); win = bpy.context.window_manager.windows
    for d in ('chunks', 'lod1', 'collision', 'kit'): os.makedirs(os.path.join(E, d), exist_ok=True)
    tex = os.path.join(E, 'textures'); os.makedirs(tex, exist_ok=True)
    for f in glob.glob(os.path.join(HERE, 'textures', '*.jpg')): shutil.copy2(f, tex) if shard == 0 else None
    for im in bpy.data.images:
        b = os.path.basename(im.filepath)
        if b.endswith('.jpg') and os.path.exists(os.path.join(tex, b)): im.filepath = os.path.join(tex, b)
    main = bpy.context.scene
    def write(path, obs, zero=False, **kw):
        s = bpy.data.scenes.new('x'); old = [o.location.copy() for o in obs]
        for o in obs:
            s.collection.objects.link(o)
            if zero: o.location = (0, 0, 0)
        kw = {**dict(export_format='GLTF_SEPARATE', export_keep_originals=True), **kw}
        if bpy.context.window: bpy.context.window.scene = s
        with bpy.context.temp_override(scene=s, view_layer=s.view_layers[0]):
            bpy.ops.export_scene.gltf(filepath=path, use_active_scene=True, export_animations=False, export_yup=True, export_tangents=False, export_normals=True, **kw)
        for o, l in zip(obs, old): o.location = l
        if bpy.context.window: bpy.context.window.scene = main
        bpy.data.scenes.remove(s)
    for (i, j), c in sorted(CK.items())[shard::shards]:
        t = f'{i:+d}_{j:+d}'; write(os.path.join(E, 'chunks', f'chunk_{t}.gltf'), [o for o in c.obs if o.name.startswith(('Ground_', 'Buildings_'))])   # placed kit pieces are in placements.json
        if c.lodo:
            write(os.path.join(E, 'lod1', f'lod1_{t}.gltf'), c.lodo[:1]); write(os.path.join(E, 'collision', f'collision_{t}.glb'), c.lodo[1:], export_format='GLB', export_keep_originals=False, export_materials='NONE')
    print('T chunks exported', round(time.time()-t0, 1))
    for n in list(KIT)[shard::shards]: o = bpy.data.objects[n]; write(os.path.join(E, 'kit', n+'.gltf'), [o], True)
    if shard: print('T export', round(time.time()-t0, 1)); return
    json.dump(dict(units='metres', axes='Blender: X east, Y north, Z up. glTF files are Y-up: (x, z, -y)', origin=dict(lat=19.0437, lon=72.8541), chunk_size=CH, chunks={f'{i:+d}_{j:+d}': dict(stats[f'{i:+d}_{j:+d}'], centre=[(i+.5)*CH, (j+.5)*CH], props=[dict(asset=n, pos=[round(float(x), 2), round(float(y), 2), round(float(z), 2)], yaw=round(float(a), 4), scale=round(float(s), 3)) for n, x, y, z, a, s in c.inst]) for (i, j), c in sorted(CK.items())}), open(os.path.join(E, 'placements.json'), 'w'))
    json.dump(dict(drive_side='left', roads=graph), open(os.path.join(E, 'roads.json'), 'w'), ensure_ascii=False); print('T export', round(time.time()-t0, 1))
