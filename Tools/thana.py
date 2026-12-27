"""Prep for convert.py: the downloaded police station as an Indian thana. The mesh keeps its shape; its one picture is split into real materials by the cell
each face uses, the foreign flag and lettering go, and the tricolour, Marathi and English boards, bands, compound wall and gate come in. Works in the download's own units."""
KEEP = True; exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build_kit.py')).read())
BD = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Map', 'photos', 'boards')
def plaster(name, col, seed, grime=.16, n=512):
    a = np.empty((n, n, 3)); a[:] = col; k = 1 - grime * .5 * smooth_noise(n, 6, seed) - grime * .35 * smooth_noise(n, 28, seed + 1) - .05 * smooth_noise(n, 120, seed + 4); y = np.linspace(0, 1, n)[:, None]; c = smooth_noise(n, 40, seed + 2)[0][None, :]; k = k - grime * .9 * np.clip((y - .72) / .28, 0, 1) * c - grime * 1.1 * np.clip((.12 - y) / .12, 0, 1); a *= k[..., None]; return mat(name, img=picture(name, a), size=n)
def bricks(name, n=512, rows=16, cols=8):   # painted brick with white pointing, as on the first photo
    yy, xx = np.mgrid[0:n, 0:n] / n; r = (yy * rows).astype(int); u = xx * cols + (r % 2) * .5; fx, fy = u % 1, yy * rows % 1; t = np.random.default_rng(3).random((rows, cols + 2)); a = np.empty((n, n, 3)); a[:] = (.60, .20, .145); a *= (.80 + .30 * t[r, u.astype(int)] + .10 * smooth_noise(n, 90, 2) - .16 * smooth_noise(n, 7, 5))[..., None]; m = np.maximum((np.minimum(fx, 1 - fx) < .022), (np.minimum(fy, 1 - fy) < .055)); a[m] = np.array((.74, .66, .58)) * (.85 + .2 * smooth_noise(n, 60, 9))[m][:, None]; return mat(name, img=picture(name, a), size=n)
def pane(name, n=256):   # dark glass behind iron bars
    yy, xx = np.mgrid[0:n, 0:n] / n; a = np.empty((n, n, 3)); a[:] = (.075, .09, .105); a += .07 * smooth_noise(n, 5, 1)[..., None]; e = (np.minimum(xx, 1 - xx) < .03) | (np.minimum(yy, 1 - yy) < .03); a[(np.abs((xx * 12) % 1 - .5) > .43) | (np.abs((yy * 4) % 1 - .5) > .475)] = (.20, .21, .23); a[e] = (.11, .20, .42); return mat(name, img=picture(name, a), size=n)
white, brick, navy, cream, glass, slab, trim, dark, steel, red, paving = plaster('pt white', (.87, .84, .74), 1, .22), bricks('pt brick'), plaster('pt navy', (.09, .17, .42), 4, .2, 256), plaster('pt cream', (.86, .74, .47), 6, .24), pane('pt pane'), plaster('pt slab', (.50, .49, .46), 9, .4), mat('pt trim', (.82, .80, .74)), mat('pt dark', (.07, .075, .085)), mat('pt steel', (.6, .62, .64), sub='Metal'), plaster('pt red', (.62, .10, .08), 7, .2, 256), None
def cell(u, v):   # (material, u0, v0, size) of the download's picture
    if v < .5: return (white, 0, 0, .5) if u < .5 else (brick, .5, 0, .5)
    if v < .75: return (navy, 0, .5, .25) if u < .25 else (cream, .25, .5, .25) if u < .5 else (glass, .5, .5, .25) if u < .75 else (slab, .75, .5, .25)
    return (trim, 0, .75, .25) if u < .125 else (dark, .125, .75, .125) if u < .25 else (slab, .25, .75, .25) if u < .5 else (None, .5, .75, .375) if u < .875 else (steel, .875, .75, .125)
o = next(o for o in sc.objects if o.type == 'MESH'); bpy.context.view_layer.update(); me = o.data = o.data.copy(); me.transform(o.matrix_world); o.parent = None; o.matrix_world = Matrix(); me.materials.clear(); S_ = [white, brick, navy, cream, glass, slab, trim, dark, steel]; [me.materials.append(m) for m in S_]
bm = bmesh.new(); bm.from_mesh(me); uv = bm.loops.layers.uv.active; gone = []
for f in bm.faces:
    U = [l[uv].uv.copy() for l in f.loops]; cu, cv = sum(u.x for u in U) / len(U), sum(u.y for u in U) / len(U); m, a, b, s = cell(cu, cv); c = f.calc_center_median(); flat_ = max(u.x for u in U) - min(u.x for u in U) < .004 and max(u.y for u in U) - min(u.y for u in U) < .004
    if m is None or (flat_ and c.y < .6 and c.z > 2.4 and cu < .25) or (c.y < -.28 and abs(abs(c.x) - 13.35) < .56 and 2.4 < c.z < 3.6 and cu < .25): gone.append(f); continue   # flag, letters, sheriff's stars
    f.material_index = S_.index(m)
    for l, u in zip(f.loops, U): l[uv].uv = (min(max((u.x - a) / s, .003), .997), min(max((u.y - b) / s, .003), .997))
bmesh.ops.delete(bm, geom=gone, context='FACES'); bm.to_mesh(me); bm.free(); print('THANA removed', len(gone))
def board(img, x0, x1, z0, z1, y, name=None):   # a painted sheet in a steel frame
    m = mat('bd ' + img, img=bpy.data.images.load(f'{BD}/{img}.png', check_existing=True), size=512); box((x0 - .06, y, z0 - .06), (x1 + .06, y + .09, z1 + .06), steel); bm = bmesh.new(); v = [bm.verts.new(p) for p in ((x0, y - .012, z0), (x1, y - .012, z0), (x1, y - .012, z1), (x0, y - .012, z1))]; f = bm.faces.new(v); me = bpy.data.meshes.new(img); u = bm.loops.layers.uv.new('UVMap')
    for l, q in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))): l[u].uv = q
    bm.to_mesh(me); bm.free(); me.materials.append(m); sc.collection.objects.link(bpy.data.objects.new('Board', me))
board('police_main', -4.1, 4.1, 7.93, 9.95, -1.18); board('police_cyber', -15.0, -11.7, 7.05, 7.9, -.62); board('police_traffic', 11.7, 15.0, 7.05, 7.9, -.62); board('police_help', -1.5, 1.5, 4.0, 4.0 + .75, -2.72); board('police_notice', 8.9, 10.7, .95, 2.75, .30)
def bands(x0, x1, y, side=False):   # red over blue round the foot of every Indian police station
    for z0, z1, m in ((0, .62, navy), (.62, .80, red)): box((x0, y - .035, z0), (x1, y + .05, z1), m) if not side else box((y - .035, x0, z0), (y + .035, x1, z1), m)
for s in (-1, 1): a, b = sorted((s * 2.95, s * 4.33)); bands(a, b, -1.02); a, b = sorted((s * 4.3, s * 11.1)); bands(a, b, .47); a, b = sorted((s * 11.05, s * 16.44)); bands(a, b, -.5); bands(-.5, 13.9, s * 16.42, True); box((min(s * 4.33, s * 2.95), -1.06, 7.80), (max(s * 4.33, s * 2.95), -1.0, 7.9), red)
box((-4.4, -1.3, 9.96), (4.4, -1.0, 10.02), red)
# tricolour on the mast that carried the other flag
n = 384; h = 256; a = np.empty((h, n, 3)); a[: h // 3] = (.075, .53, .03); a[h // 3:2 * h // 3] = (.98, .98, .96); a[2 * h // 3:] = (1, .55, .14); yy, xx = np.mgrid[0:h, 0:n]; dx, dy = xx - n / 2, yy - h / 2; r = np.hypot(dx, dy); R0 = h / 6 * .92; sp = np.abs(((np.degrees(np.arctan2(dy, dx)) + 3.75) % 15) - 3.75) * math.pi / 180 * r < 1.3; a[((np.abs(r - R0) < 2.4) | (r < 5) | (sp & (r < R0)))] = (.03, .05, .45); tri = mat('pt tricolour', img=picture('tricolour', a), size=256)
bm = bmesh.new(); u = bm.loops.layers.uv.new('UVMap'); W, H, NX = 3.0, 2.0, 16; X, Y, Z = -6.66, -3.1, 8.05
for back in (0, 1):
    g_ = [[bm.verts.new((X + W * i / NX, Y + .20 * math.sin(i * .85) * (i / NX) ** .6 + (.012 if back else 0), Z + H * j / 4 - .10 * (i / NX) ** 2)) for i in range(NX + 1)] for j in range(5)]
    for j in range(4):
        for i in range(NX):
            q = [(j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i)]; q = q[::-1] if back else q; f = bm.faces.new([g_[p][k] for p, k in q])
            for l, (p, k) in zip(f.loops, q): l[u].uv = (.004 + .992 * k / NX, .004 + .992 * p / 4)
me = bpy.data.meshes.new('Flag'); bm.to_mesh(me); bm.free(); me.materials.append(tri); sc.collection.objects.link(bpy.data.objects.new('Flag', me)); cyl((-6.7, -3.1, 10.2), (-6.7, -3.1, 10.36), .09, mat('pt brass', (.75, .55, .2)), 10)
# compound: paving, yellow wall with bands, gate posts, barricades, sentry box, sandbags
yy, xx = np.mgrid[0:512, 0:512] / 512; a = np.empty((512, 512, 3)); a[:] = (.50, .44, .39); chk = ((xx * 8).astype(int) + (yy * 8).astype(int)) % 2; a *= (1 - .07 * chk - .25 * smooth_noise(512, 9, 3) - .08 * smooth_noise(512, 80, 4))[..., None]; e = np.minimum((xx * 8) % 1, (yy * 8) % 1); a[e < .035] *= .62; paving = mat('pt paving', img=picture('paving', a), size=512)
for i in range(7):
    for j in range(4): x = -16.8 + 4.8 * i; y = -11.2 + 3 * j; box((x, y, 0), (x + 4.8, y + 3, .07), paving)
for s in (-1, 1):
    for i in range(3): a, b = sorted((s * (5.0 + i * 3.93), s * (5.0 + (i + 1) * 3.93))); box((a, -11.2, 0), (b, -10.95, 1.75), cream); box((a, -11.26, 1.75), (b, -10.9, 1.86), white); bands(a, b, -11.18)
    for j in range(3): box((s * 16.8, -11.2 + j * 3.6, 0), (s * 16.55, -7.6 + j * 3.6, 1.75), cream); box((s * 16.85, -11.2 + j * 3.6, 1.75), (s * 16.5, -7.6 + j * 3.6, 1.86), white)
    box((s * 4.35, -11.45, 0), (s * 5.05, -10.75, 3.0), red); box((s * 4.25, -11.55, 3.0), (s * 5.15, -10.65, 3.14), white, .02); cyl((s * 4.7, -11.1, 3.14), (s * 4.7, -11.1, 3.5), .16, mat('pt lamp', (1, .95, .8), sub='Light'), 12)
    for i in range(24): x = s * (5.25 + i * .48); cyl((x, -11.08, 1.86), (x, -11.08, 2.4), .016, dark, 5, r2=.004)
    x = s * 2.6; board('police_gate', x - .95, x + .95, .62, 1.10, -9.6); [box((x + k * .98 - .03, -9.9, .07), (x + k * .98 + .03, -9.25, .12), steel) for k in (-1, 1)]; [box((x + k * .98 - .03, -9.62, .1), (x + k * .98 + .03, -9.54, 1.25), red) for k in (-1, 1)]
board('police_traffic', -9.6, -6.4, .85, 1.62, -11.29)
box((5.6, -10.4, .07), (6.9, -9.2, .17), slab); [box(p, q, navy) for p, q in (((5.6, -9.27, .17), (6.9, -9.2, 2.8)), ((5.6, -10.4, .17), (5.67, -9.2, 2.8)), ((6.83, -10.4, .17), (6.9, -9.2, 1.35)))]; box((5.45, -10.6, 2.8), (7.05, -9.05, 2.92), red, .02); [cyl((x, -10.35, .17), (x, -10.35, 2.8), .035, white, 8) for x in (5.66, 6.86)]
sand = plaster('pt sand', (.52, .46, .33), 12, .3, 128)
for r in range(3):
    for i in range(4 - r): x = -7.9 + i * .62 + r * .31; box((x, -10.3, .07 + r * .24), (x + .6, -9.85, .33 + r * .24), sand, .09, 3)
# red plastic chairs outside the door, coolers, tank, wireless mast
chair = mat('pt chair', (.70, .07, .06))
for i in range(5):
    x, y = 5.0 + i * .78, -.15; box((x - .24, y - .24, .42), (x + .24, y + .24, .46), chair, .015); box((x - .24, y + .20, .46), (x + .24, y + .25, .95), chair, .02); [box((x + a * .22 - .02, y + b * .21 - .02, 0), (x + a * .22 + .02, y + b * .21 + .02, .42), chair) for a in (-1, 1) for b in (-1, 1)]; [box((x + a * .26 - .02, y - .22, .62), (x + a * .26 + .02, y + .24, .66), chair, .01) for a in (-1, 1)]
for x, z in ((-7.9, 7.35), (7.9, 7.35), (-10.0, 2.9), (10.0, 2.9)): box((x - .5, .02, z), (x + .5, .42, z + .68), mat('pt cooler', (.78, .77, .73)), .03); cyl((x - .12, 0, z + .34), (x - .12, .04, z + .34), .27, dark, 20)
tank = mat('pt tank', (.045, .045, .05))
for x in (-12.6, -10.6, 12.2): cyl((x, 9.5, 8.6), (x, 9.5, 9.0), .8, slab, 12); cyl((x, 9.5, 9.0), (x, 9.5, 10.7), .85, tank, 24, bevel=.08); cyl((x, 9.5, 10.7), (x, 9.5, 10.85), .28, tank, 14); [cyl((x, 9.5, 9.25 + k * .33), (x, 9.5, 9.31 + k * .33), .885, tank, 24) for k in range(4)]
for i in range(4): a_ = i * math.pi / 2; cyl((3 + .4 * math.cos(a_), 9 + .4 * math.sin(a_), 8.6), (3 + .07 * math.cos(a_), 9 + .07 * math.sin(a_), 17), .028, steel, 6)
for z in range(7): r = .4 - .3 * z / 7; [cyl((3 + r * math.cos(i * math.pi / 2), 9 + r * math.sin(i * math.pi / 2), 8.9 + z * 1.1), (3 + r * math.cos((i + 1) * math.pi / 2), 9 + r * math.sin((i + 1) * math.pi / 2), 9.3 + z * 1.1), .016, red, 5) for i in range(4)]
for n_, p in dict(Desk=(0, -3.7, .07), Release=(0, -7.2, .07), Gate=(0, -13, 0), Park0=(-10.8, -6.6, .07), Park1=(10.8, -6.6, .07), Guard0=(-3.7, -3.0, .07), Guard1=(3.5, -8.3, .07), Guard2=(2.4, -3.3, .07)).items(): mark(n_, p)
bpy.context.view_layer.update()
