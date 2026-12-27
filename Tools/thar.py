# for convert.py: the Thar came with its maker's name on both number plates; it gets a Ghee Town number instead
_old = [o for o in list(bpy.data.objects) if o.type == 'MESH' and o.name.lower().startswith('ansari')]
_ink = _old[0].data.materials[0]
for o in _old: bpy.data.objects.remove(o)
for _x, _z, _s in ((.648, .617, -1), (4.922, .567, 1)):   # front, back: just proud of the plate, reading left to right for someone looking at it
    _c = bpy.data.curves.new('plate', 'FONT'); _c.body = 'GT 01 TR 4040'; _c.size = .072; _c.resolution_u = 2; _c.align_x = _c.align_y = 'CENTER'; _c.offset = .0012
    _t = bpy.data.objects.new('plate', _c); sc.collection.objects.link(_t); bpy.context.view_layer.update()
    _m = bpy.data.meshes.new_from_object(_t.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(_t)
    _w = max(v.co.x for v in _m.vertices) - min(v.co.x for v in _m.vertices); _m.transform(Matrix.Diagonal((.40 / _w, 1, 1, 1)))
    _m.transform(Matrix(((0, 0, _s, _x), (_s, 0, 0, .984), (0, 1, 0, _z), (0, 0, 0, 1)))); _m.materials.clear(); _m.materials.append(_ink); sc.collection.objects.link(bpy.data.objects.new('plate', _m))
