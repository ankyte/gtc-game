import bpy, os, sys, glob
from mathutils import Vector
def load(path, root):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    e=path.lower().rsplit('.',1)[1]
    if e=='fbx':
        try: bpy.ops.wm.fbx_import(filepath=path)
        except Exception as x:
            print('NEWFBX FAIL',str(x)[:200]); bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=path)
    elif e in('glb','gltf'): bpy.ops.import_scene.gltf(filepath=path)
    elif e=='obj': bpy.ops.wm.obj_import(filepath=path)
    elif e=='blend': bpy.ops.wm.open_mainfile(filepath=path,load_ui=False,use_scripts=False)
    elif e in('dae','3ds'): import formats; (formats.dae if e=='dae' else formats.tds)(path,root)
    files={}
    for r,_,fs in os.walk(root):
        for f in fs:
            if f.lower().rsplit('.',1)[-1] in('png','jpg','jpeg','tga','bmp','tif','tiff'): files.setdefault(f.lower(),os.path.join(r,f)); files.setdefault(f.lower().rsplit('.',1)[0],os.path.join(r,f))
    for im in bpy.data.images:
        if im.source!='FILE' or im.packed_file: continue
        p=bpy.path.abspath(im.filepath)
        if os.path.exists(p) and p.startswith(root): continue
        b=os.path.basename(im.filepath.replace('\\','/')).lower(); q=files.get(b) or files.get(b.rsplit('.',1)[0])
        if q: im.filepath=q; im.reload()
        else: print('MISSING',b)
    return files
def bounds(obs):
    dg=bpy.context.evaluated_depsgraph_get(); lo=Vector((1e9,)*3); hi=-lo
    for o in obs:
        ev=o.evaluated_get(dg)
        for c in ev.bound_box:
            w=ev.matrix_world@Vector(c)
            for k in range(3): lo[k]=min(lo[k],w[k]); hi[k]=max(hi[k],w[k])
    return lo,hi
