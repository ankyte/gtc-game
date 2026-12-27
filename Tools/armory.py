"""Prep for convert.py: the downloaded armory becomes the back room of the gun shop. Its materials arrive without pictures, so each gets the ones that carry its name."""
def grid(im, n): c = im.copy(); c.scale(n, n); a = np.empty(n * n * 4, np.float32); c.pixels.foreach_get(a); return a.reshape(n, n, 4)
def pic(name, data=False):
    p = FILES.get((name + '.png').lower())
    if not p: return None
    im = bpy.data.images.load(p, check_existing=True)
    if data: im.colorspace_settings.name = 'Non-Color'
    return im
for m in list(bpy.data.materials):
    m.use_nodes = True; t = m.node_tree; b = next(n for n in t.nodes if n.type == 'BSDF_PRINCIPLED'); col, nrm = pic(m.name + '_Base_Color'), pic(m.name + '_Normal_OpenGL', True)
    if m.name == 'Gridmat1':   # wire mesh: the holes are in a picture of their own
        op = pic('Gridmat1_Opacity', True); w, h = 1024, 1024; a = grid(col, w); a[..., 3] = grid(op, w)[..., 0]; im = bpy.data.images.new('grid', w, h, alpha=True); im.pixels.foreach_set(a.ravel()); im.pack(); col = im; m['sub'] = 'Leaf'
    if m.name not in ('Glass1', 'Gridmat1'): m['sub'] = 'Body'
    b.inputs['Transmission Weight'].default_value = 0; b.inputs['Metallic'].default_value = 0; b.inputs['Roughness'].default_value = .6
    if col: n = t.nodes.new('ShaderNodeTexImage'); n.image = col; t.links.new(n.outputs[0], b.inputs['Base Color'])
    if nrm: n = t.nodes.new('ShaderNodeTexImage'); n.image = nrm; k = t.nodes.new('ShaderNodeNormalMap'); t.links.new(n.outputs[0], k.inputs['Color']); t.links.new(k.outputs[0], b.inputs['Normal'])
for o in list(sc.objects):
    if o.type == 'MESH': o.data.materials and print('ARMORY', o.name, o.matrix_world.to_scale())
KEEP = True; exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build_kit.py')).read())
lo, hi = bounds([o for o in sc.objects if o.type == 'MESH']); mid = (lo + hi) / 2; at = lambda n, x, y: mark(n, (mid.x + x * 100, mid.y + y * 100, lo.z))
at('Enter', -.6, 2.1); at('Exit', -.6, 2.75); at('Desk', 1.3, .45); at('Dealer', 1.4, -1.6); bpy.context.view_layer.update()
