"""Prep for convert.py: models the police station (Station) and the scrap dealer who sells weapons (Arms). Front is -Y."""
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build_kit.py')).read())
def plaster(name, col, seed, grime=.16):   # painted wall with rain streaks from above and a dirty foot
    n = 256; a = np.empty((n, n, 3)); a[:] = col; k = 1 - grime * .5 * smooth_noise(n, 6, seed) - grime * .35 * smooth_noise(n, 28, seed + 1); y = np.linspace(0, 1, n)[:, None]; col_ = smooth_noise(n, 40, seed + 2)[0][None, :]; k = k - grime * .9 * np.clip((y - .72) / .28, 0, 1) * col_ - grime * 1.1 * np.clip((.1 - y) / .1, 0, 1); a *= k[..., None]; return mat(name, img=picture(name, a))
if ID == 'Station':
    cream = plaster('st cream', (.90, .83, .66), 1); white = plaster('st white', (.90, .89, .85), 5, .1); blue = mat('st blue', (.07, .16, .42)); red = mat('st red', (.66, .08, .07)); dark = mat('st dark', (.07, .08, .09)); grey = plaster('st concrete', (.60, .59, .56), 9, .3); steel = mat('st steel', (.62, .64, .66), sub='Metal'); glass = mat('st glass', (.1, .12, .14), sub='Glass'); wood = mat('st wood', (.30, .17, .09)); lamp = mat('st lamp', (1, 1, 1), sub='Light'); letter = mat('st letter', (.97, .95, .88))
    W, F, B, H1, H2 = 6.6, -1.2, 5.6, 3.45, 6.7
    n = 256; yy, xx = np.mgrid[0:n, 0:n] / n; a = np.empty((n, n, 3)); a[:] = (.55, .47, .41); chk = ((xx * 16).astype(int) + (yy * 16).astype(int)) % 2; a *= (1 - .08 * chk - .2 * smooth_noise(n, 9, 3))[..., None]; e = np.minimum((xx * 16) % 1, (yy * 16) % 1); a[e < .06] *= .72; box((-8, -7.4, 0), (8, B, .09), mat('st paving', img=picture('paving', a)))
    box((-W, F, .05), (W, B, H2), cream, .02); box((-W - .04, F - .04, .05), (W + .04, B + .04, .62), blue, .01); box((-W - .035, F - .035, .62), (W + .035, B + .035, .76), red, .01)   # body with the blue and red police band
    box((-W - .28, F - .28, H1 - .12), (W + .28, B + .1, H1 + .06), white, .02); box((-W - .32, F - .32, H2 - .1), (W + .32, B + .2, H2 + .1), white, .02)
    for lo, hi in (((-W, F, H2), (W, F + .16, H2 + .85)), ((-W, B - .16, H2), (W, B, H2 + .85)), ((-W, F, H2), (-W + .16, B, H2 + .85)), ((W - .16, F, H2), (W, B, H2 + .85))): box(lo, hi, cream, .02)
    box((-W - .05, F - .05, H2 + .82), (W + .05, F + .2, H2 + .94), red, .02); box((2.6, 2.2, H2), (5.4, 5, H2 + 2.2), cream, .02); box((2.4, 2, H2 + 2.2), (5.6, 5.2, H2 + 2.36), white, .02); cyl((-4.4, 3.4, H2 + .3), (-4.4, 3.4, H2 + 1.9), .75, dark, 28, bevel=.06); cyl((-4.4, 3.4, H2), (-4.4, 3.4, H2 + .3), .6, grey, 16)
    def window(x, z, w=1.35, h=1.35, y=F, s=-1):
        box((x - w / 2 - .09, y + s * .07, z - .09), (x + w / 2 + .09, y - s * .1, z + h + .09), white, .012); box((x - w / 2, y + s * .085, z), (x + w / 2, y + s * .02, z + h), glass, 0); box((x - .03, y + s * .11, z), (x + .03, y + s * .05, z + h), wood, .004); box((x - w / 2 - .16, y + s * .42, z + h + .16), (x + w / 2 + .16, y, z + h + .24), white, .01)
        for k in range(1, 8): cyl((x - w / 2 + w * k / 8, y + s * .13, z), (x - w / 2 + w * k / 8, y + s * .13, z + h), .009, dark, 6)
        for k in (.25, .75): box((x - w / 2, y + s * .14, z + h * k - .01), (x + w / 2, y + s * .12, z + h * k + .01), dark, 0)
    for x in (-5.3, -3.2, 3.2, 5.3): window(x, 1.15); window(x, 4.4)
    window(-1.05, 4.4, 1.1); window(1.05, 4.4, 1.1)
    for y in (.4, 2.6, 4.5):
        for s in (-1, 1): box((s * (W - .02), y - .55, 4.5), (s * (W + .05), y + .55, 5.6), white, .01); box((s * (W + .02), y - .47, 4.58), (s * (W + .07), y + .47, 5.52), glass, 0)
    for x, z in ((-4.25, 3.75), (4.25, 3.75)):   # air conditioners
        box((x - .42, F - .36, z), (x + .42, F - .04, z + .56), mat('st ac', (.80, .80, .77)), .025); cyl((x - .1, F - .375, z + .28), (x - .1, F - .34, z + .28), .22, dark, 20)
    # porch with the name board
    box((-2.7, -3.9, .05), (2.7, F, .2), grey, .02); box((-2.4, -4.25, .05), (2.4, -3.9, .13), grey, .02)
    for x in (-2.35, 2.35): box((x - .19, -3.75, .2), (x + .19, -3.37, 3.25), cream, .03); box((x - .24, -3.8, .2), (x + .24, -3.32, .85), blue, .02); box((x - .235, -3.795, .85), (x + .235, -3.325, .97), red, .01)
    box((-3.0, -4.05, 3.25), (3.0, F, 3.45), white, .02); box((-3.05, -4.15, 3.4), (3.05, -3.95, 4.3), blue, .02); box((-3.05, -4.16, 4.3), (3.05, -3.94, 4.38), red, .01); box((-3.05, -4.16, 3.33), (3.05, -3.94, 3.41), red, .01)
    text('MAAMU NAKA THANA', (0, -4.16, 3.97), .355, letter); text('GHEE TOWN POLICE   ·   OPEN 24 HOURS', (0, -4.16, 3.6), .185, letter)
    box((-1.05, F - .05, .2), (1.05, F + .1, 2.65), white, .01); box((-.92, F - .065, .2), (.92, F + .05, 2.5), dark, 0)
    for s in (-1, 1): box((s * .06, F - .1, .24), (s * .88, F - .05, 2.4), wood, .015); box((s * .2, F - .12, 1.25), (s * .74, F - .09, 2.2), glass, 0); cyl((s * .13, F - .16, 1.0), (s * .13, F - .16, 1.3), .016, steel, 8)
    box((-.5, -2.6, 3.17), (.5, -2.3, 3.25), lamp, .01); box((-1.2, F - .08, 2.75), (1.2, F, 3.05), red, .01); text('HELP DESK', (0, F - .085, 2.9), .2, letter)
    for x, t in ((-4.25, 'CYBER CELL'), (4.25, 'TRAFFIC BRANCH')): box((x - .85, F - .06, 2.92), (x + .85, F, 3.2), blue, .01); text(t, (x, F - .065, 3.06), .17, letter)
    # notice board, bench, sandbags at the sentry post
    box((-3.6, F - .32, .38), (-2.95, F - .02, .46), wood, .01); box((1.5, F - .07, 1.2), (2.35, F - .02, 2.0), wood, .01); [box((1.56 + (i % 3) * .26, F - .08, 1.27 + (i // 3) * .35), (1.76 + (i % 3) * .26, F - .068, 1.55 + (i // 3) * .35), letter, 0) for i in range(6)]
    # compound wall, gate posts, barrier
    for s in (-1, 1):
        box((s * 8, -7.4, .05), (s * 7.82, 1.2, 1.5), cream, .02); box((s * 8.05, -7.45, 1.5), (s * 7.77, 1.2, 1.58), white, .01); box((s * 8, -7.4, .05), (s * 3.6, -7.22, 1.5), cream, .02); box((s * 8.05, -7.45, 1.5), (s * 3.6, -7.17, 1.58), white, .01); box((s * 8.01, -7.42, .05), (s * 3.6, -7.2, .5), blue, .01); box((s * 8.01, -7.42, .5), (s * 3.6, -7.2, .6), red, .01)
        box((s * 3.6, -7.55, .05), (s * 3.15, -7.08, 2.1), white, .03); box((s * 3.66, -7.61, 2.1), (s * 3.09, -7.02, 2.22), blue, .02); box((s * 3.5, -7.44, 2.22), (s * 3.25, -7.19, 2.48), lamp, .03)
        for i in range(9): x = s * (3.75 + i * .5); cyl((x, -7.31, 1.55), (x, -7.31, 2.05), .012, dark, 6, r2=.004)
        cyl((s * 3.6, -7.31, 1.8), (s * 7.9, -7.31, 1.8), .01, dark, 6)
    text('POLICE', (-5.8, -7.46, 1.02), .42, blue); text('NO PARKING', (5.8, -7.46, 1.02), .32, red)
    # sentry box, sandbags, flagpole, radio mast
    box((-3.0, -6.9, .05), (-1.95, -5.95, .14), grey, .01); [box(a_, b_, blue, .01) for a_, b_ in (((-3.0, -6.0, .14), (-1.95, -5.95, 2.3)), ((-3.0, -6.9, .14), (-2.95, -5.95, 2.3)), ((-2.0, -6.9, .14), (-1.95, -5.95, 1.1)))]; [box((-3.0 + i * 1.0, -6.9, .14), (-2.95 + i * 1.0, -6.85, 2.3), white, .005) for i in (0, 1)]; box((-3.15, -7.05, 2.3), (-1.8, -5.8, 2.4), red, .02)
    sand = mat('st sand', (.55, .49, .35))
    for r in range(3):
        for i in range(4 - r): x = 1.75 + i * .5 + r * .25; box((x, -6.95, .09 + r * .2), (x + .48, -6.6, .30 + r * .2), sand, .08, 3)
    cyl((6.6, -5.6, .05), (6.6, -5.6, 8.4), .045, steel, 12, r2=.03); cyl((6.6, -5.6, .05), (6.6, -5.6, .35), .35, grey, 20, bevel=.03); bm = bmesh.new(); g = [[bm.verts.new((6.64 + i * .16, -5.6 + .09 * math.sin(i * .9) * i / 9, 7.2 + j * .55)) for i in range(10)] for j in range(3)]
    for j in range(2):
        for i in range(9): bm.faces.new((g[j][i], g[j][i + 1], g[j + 1][i + 1], g[j + 1][i]))
    o = add('Flag', bm, blue); o.data.materials.append(red); [setattr(p, 'material_index', int(p.center.z > 7.75)) for p in o.data.polygons]
    for i in range(4): a_ = i * math.pi / 2; cyl((4 + .35 * math.cos(a_), 3.6 + .35 * math.sin(a_), H2 + 2.36), (4 + .06 * math.cos(a_), 3.6 + .06 * math.sin(a_), H2 + 8), .022, steel, 6)
    for z in range(6): r = .35 - .29 * z / 6; [cyl((4 + r * math.cos(i * math.pi / 2), 3.6 + r * math.sin(i * math.pi / 2), H2 + 2.6 + z * .9), (4 + r * math.cos((i + 1) * math.pi / 2), 3.6 + r * math.sin((i + 1) * math.pi / 2), H2 + 2.9 + z * .9), .012, red, 5) for i in range(4)]
    mark('Desk', (0, -3.0, .2)); mark('Release', (0, -5.4, .1)); mark('Gate', (0, -8.6, 0)); mark('Park0', (-5.6, -4.7, .1)); mark('Park1', (5.0, -4.7, .1)); mark('Guard0', (-1.5, -4.6, .1)); mark('Guard1', (2.9, -5.6, .1)); mark('Guard2', (1.45, -2.4, .2))
else:   # Arms: a corrugated scrap booth with a counter
    n = 256; x = np.arange(n) / n; a = np.empty((n, n, 3)); a[:] = (.23, .36, .37); a *= (.82 + .25 * np.sin(x * 2 * math.pi * 14))[None, :, None]; rust = np.clip(smooth_noise(n, 7, 2) * 1.6 - .75 + .35 * smooth_noise(n, 34, 8), 0, 1)[..., None]; a = a * (1 - rust) + np.array((.36, .19, .1)) * rust; tin = mat('ar tin', img=picture('tin', a)); wood = plaster('ar wood', (.42, .27, .15), 3, .4); dark = mat('ar dark', (.05, .055, .06)); board = mat('ar board', (.55, .08, .06)); letter = mat('ar letter', (.96, .83, .35)); grey = plaster('ar floor', (.5, .48, .45), 4, .3); steel = mat('ar steel', (.4, .41, .43), sub='Metal'); lamp = mat('ar lamp', (1, 1, 1), sub='Light'); crate = plaster('ar crate', (.30, .34, .19), 6, .3)
    box((-2, -1.3, 0), (2, 1.3, .14), grey, .02); box((-2, 1.22, .14), (2, 1.3, 2.6), tin); box((-2, -1.1, .14), (-1.93, 1.3, 2.6), tin); box((1.93, -1.1, .14), (2, 1.3, 2.6), tin); box((-2, -1.12, .14), (2, -1.05, 1.02), tin); box((-2.05, -1.4, 1.02), (2.05, -.7, 1.1), wood, .015); prism([(-1.95, 2.42), (-1.95, 2.48), (1.5, 2.86), (1.5, 2.8)], 4.4, tin, 0)
    box((-2.0, -1.24, 2.48), (2.0, -1.16, 3.1), board, .01); text('BHANGAAR & SONS', (0, -1.25, 2.88), .29, letter); text('SCRAP · LOCKS · "TOOLS"', (0, -1.25, 2.6), .16, letter); box((-1.9, 1.1, 1.3), (1.9, 1.22, 2.3), dark, 0)
    for i in range(5): x = -1.5 + i * .75; box((x - .28, 1.04, 1.55 + (i % 2) * .3), (x + .28, 1.1, 1.62 + (i % 2) * .3), steel, .008); box((x + .1, 1.05, 1.42 + (i % 2) * .3), (x + .17, 1.1, 1.56 + (i % 2) * .3), steel, .005); box((x - .36, 1.05, 1.5 + (i % 2) * .3), (x - .24, 1.1, 1.63 + (i % 2) * .3), wood, .005)
    for x, y, z, s in ((-2.7, -.6, 0, .62), (-2.65, .15, 0, .7), (-2.68, -.3, .62, .5), (2.6, -.4, 0, .7), (2.62, .5, 0, .6)): box((x - s / 2, y - s / 2, z), (x + s / 2, y + s / 2, z + s * .85), crate, .015); box((x - s / 2 - .01, y - s / 2 - .01, z + s * .3), (x + s / 2 + .01, y + s / 2 + .01, z + s * .4), wood, .004)
    box((-1.2, -1.0, 1.1), (-.7, -.8, 1.16), steel, .01); box((.4, -1.05, 1.1), (1.0, -.8, 1.26), crate, .01); cyl((0, -.3, 2.3), (0, -.3, 2.55), .01, dark, 6); cyl((0, -.3, 2.14), (0, -.3, 2.3), .06, lamp, 12, r2=.03); mark('Desk', (0, -2.1, 0)); mark('Dealer', (0, -.2, .14)); mark('Gate', (0, -3.2, 0))
bpy.context.view_layer.update()
