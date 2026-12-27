"""Puts the police models into Mumbai khaki and gives the officer an Indian skin tone. Changes ModelData/<person>/colour.png, run once after convert.sh.   blender -b -P Tools/uniforms.py"""
import bpy, os, numpy as np
R = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'ModelData')
def edit(i, f):
    p = f'{R}/{i}/colour.png'; keep = p.replace('colour', 'colour_before'); src = keep if os.path.exists(keep) else p; im = bpy.data.images.load(src); w, h = im.size; a = np.empty(w*h*4, np.float32); im.pixels.foreach_get(a); a = a.reshape(h, w, 4)
    if src == p: im.save(filepath=keep)
    c = a[..., :3]; mx, mn = c.max(-1), c.min(-1); d = np.maximum(mx-mn, 1e-4); hue = np.where(mx == c[..., 0], (c[..., 1]-c[..., 2])/d, 9)*60; sat = d/np.maximum(mx, .02); y = 1-(np.arange(h)[:, None]+.5)/h; x = (np.arange(w)[None]+.5)/w; f(c, hue, sat, c @ np.array((.3, .59, .11), np.float32), x, y); a[..., :3] = np.clip(c, 0, 1)
    out = bpy.data.images.new('o', w, h, alpha=True); out.pixels.foreach_set(a.ravel()); out.filepath_raw = p; out.file_format = 'PNG'; out.save(); print('DONE', i, w, h)
def soft(v, lo, hi): return np.clip((v-lo)/(hi-lo), 0, 1)
def guard(c, hue, sat, lum, x, y):   # the sheriff's orange cloth, and its yellow edges, become one khaki
    k = (hue > 25) & (hue < 50) & (sat > .32) & (lum > .12) & ~((x < .25) & (y > .24) & (y < .5)) & ~((x < .5) & (y > .5)) & ~((x > .25) & (x < .5) & (y > .24) & (y < .5)); m = np.median(lum[k & (sat > .6)]); shade = np.clip(lum/m, .45, 1.22)[..., None]; c[k] = (np.array((.655, .565, .415))*shade)[k]
def officer(c, hue, sat, lum, x, y):   # a photo scan in small patches: skin is pink and bright, the boots are the same hue but dark
    k = soft(30-hue, 0, 6)*soft(lum, .33, .45)*soft(sat, .12, .2)*(1-soft(sat, .55, .65))*(y > .245); c *= 1-k[..., None]*(1-np.array((.72, .655, .56)))
edit('Guard', guard); edit('Officer', officer)
