# The download has no glass in its side doors: a tinted pane just inside the frames.
import bmesh as _b
_m = next(m for m in bpy.data.materials if m.name.startswith('glass.002'))
for _s in (-1, 1):
    _x = lambda z: _s * (.835 - .308 * (z - 1.43)); _me = bpy.data.meshes.new('pane'); _p = [(.80, 1.28), (.22, 1.80), (-1.10, 1.80), (-1.30, 1.28)]
    _me.from_pydata([(_x(z), y, z) for y, z in _p], [], [(0, 1, 2, 3) if _s > 0 else (3, 2, 1, 0)]); _me.materials.append(_m); _o = bpy.data.objects.new('pane%d' % _s, _me); bpy.context.scene.collection.objects.link(_o)
