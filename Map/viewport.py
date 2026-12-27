"""Make a .blend open in colour: textured Solid view (light on memory), looking through a camera."""
import bpy
def setup(color, camera=None):
    for m in bpy.data.materials:      # Solid/Texture view shows the active image node, so make it the colour map
        if m.node_tree:
            b = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
            if b:
                if b.inputs['Base Color'].links: m.node_tree.nodes.active = b.inputs['Base Color'].links[0].from_node
                else: m.diffuse_color = b.inputs['Base Color'].default_value
    if camera: bpy.context.scene.camera = bpy.data.objects[camera]
    for s in bpy.data.screens:
        for a in s.areas:
            if a.type == 'VIEW_3D':
                p = a.spaces[0]; p.clip_end = 5000
                if s.name != 'Shading': p.shading.type = 'SOLID'; p.shading.color_type = color; p.shading.light = 'STUDIO'
                if s.name == 'Layout' and p.region_3d: p.region_3d.view_perspective = 'CAMERA'
