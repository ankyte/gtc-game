"""Front crawl, which Mixamo does not have: the path of the hands through and over the water, the elbow high above it, the body rolling from side to side, three beats of the legs to an arm, and a breath to the right."""
import numpy as np, math
from hero_bones import FULL, PARENT
AT = {b: i for i, b in enumerate(FULL)}; N, FPS = 49, 30   # one full cycle in 1.6 s
def rot(axis, deg): a = math.radians(deg); c, s = math.cos(a), math.sin(a); return np.array({'x': [[1, 0, 0], [0, c, -s], [0, s, c]], 'y': [[c, 0, s], [0, 1, 0], [-s, 0, c]], 'z': [[c, -s, 0], [s, c, 0], [0, 0, 1]]}[axis])
unit = lambda v: v / max(1e-9, np.linalg.norm(v))
def spline(keys, t):   # closed curve through (time, values)
    T = [k[0] for k in keys]; V = np.array([k[1] for k in keys], float); n = len(T); i = max(j for j in range(n) if T[j] <= t) if t >= T[0] else n - 1; j = (i + 1) % n; w = (T[j] - T[i]) % 1; u = ((t - T[i]) % 1) / w
    m = lambda a: (V[(a + 1) % n] - V[(a - 1) % n]) / ((T[(a + 1) % n] - T[(a - 1) % n]) % 1); h = u * u * (3 - 2 * u); return V[i] * (1 - h) + V[j] * h + w * (m(i) * (u ** 3 - 2 * u * u + u) + m(j) * (u ** 3 - u * u))
# hand from the shoulder in shares of the arm, body upright: out to the side, up along the body, forward (down into the water); and where the elbow points
HAND = [(.00, (.02, .94, .02)), (.14, (.06, .985, .10)), (.27, (.16, .72, .52)), (.38, (.06, .22, .72)), (.49, (-.06, -.26, .62)), (.58, (.10, -.74, .28)), (.65, (.24, -.90, -.12)), (.74, (.42, -.46, -.40)), (.83, (.42, .10, -.44)), (.92, (.22, .66, -.24))]
ELBOW = [(.00, (.8, .1, -.4)), (.14, (.9, .2, -.2)), (.30, (1, .5, .1)), (.45, (1, .1, .1)), (.60, (.7, -.1, -.7)), (.72, (.5, -.1, -1)), (.84, (.6, .2, -1)), (.94, (.8, .2, -.7))]
A, B = .28, .27   # upper arm, forearm
def basis(d, b): d = unit(d); b = unit(b - d * (b @ d)); return np.stack([d, b, np.cross(d, b)], 1)
def make(fix):
    R = np.empty((N, len(FULL), 3, 3)); P = np.zeros((N, 3)); F = np.zeros((N, 2, 3)); prone = rot('x', 83)
    for i in range(N):
        t = i / (N - 1); w = 2 * math.pi * t; D = {}; roll = -math.sin(w - .55)   # the left hand enters at 0: the body lies on its left side soon after
        hips = rot('y', -16 * roll); chest = rot('y', -34 * roll) @ rot('x', -9); D['Hips'] = hips; mid = lambda k: rot('y', -(16 + 18 * k) * roll) @ rot('x', -9 * k); D['Spine'], D['Spine1'], D['Spine2'] = mid(.33), mid(.67), mid(1.)
        air = max(0, math.sin(w - .15)) ** 2; look = -34 * roll * .2 + 66 * air   # breathes under the right arm while it comes over
        D['Neck'] = rot('y', -34 * roll * .6 + look * .4) @ rot('x', -20); D['Head'] = rot('y', look) @ rot('x', -26)
        for s, side in ((-1, 'Left'), (1, 'Right')):
            u = (t + (0 if s < 0 else .5)) % 1; h = spline(HAND, u); e = spline(ELBOW, u); k = np.array([s, 1, 1]); reach = np.linalg.norm(h); h = h / max(1, reach / .985) * (A + B) * k; e = e * k; d = np.linalg.norm(h); x = (A * A + d * d - B * B) / (2 * d); hd = h / d; p = unit(e - hd * (e @ hd)); el = hd * x + p * math.sqrt(max(0, A * A - x * x)); up, fo = unit(el), unit(h - el)
            bend = fo - up * (fo @ up); bend = bend if np.linalg.norm(bend) > .05 else np.cross(np.cross(up, -p), up) - up * 0; rest = basis(np.array([s, 0, 0.]), np.array([0, 0, 1.])); U = basis(up, bend); Fo = np.stack([fo, unit(np.cross(U[:, 2], fo)), U[:, 2]], 1)
            sh = chest @ rot('z', s * 34 * max(0, up[1])); D[side + 'Shoulder'] = sh; D[side + 'Arm'] = chest @ U @ rest.T; D[side + 'ForeArm'] = chest @ Fo @ rest.T; wet = .5 - .5 * math.cos(2 * math.pi * min(1, u / .62)) if u < .62 else -.6 * math.sin((u - .62) / .38 * math.pi); D[side + 'Hand'] = D[side + 'ForeArm'] @ rot('z', -s * 14 * wet)
            q = 3 * w + (0 if s < 0 else math.pi); th = 11 * math.sin(q) + 5; kn = 12 + 11 * math.sin(q + 1.5); T = hips @ rot('x', -th) @ rot('z', s * 2); D[side + 'UpLeg'] = T; D[side + 'Leg'] = T @ rot('x', kn); D[side + 'Foot'] = D[side + 'Leg'] @ rot('x', 52 + 8 * math.sin(q + 2.2)); D[side + 'ToeBase'] = D[side + 'Foot'] @ rot('x', 10)
        for j, b in enumerate(FULL):
            if b in D: R[i, j] = prone @ D[b]
            else: s = -1 if b.startswith('Left') else 1; R[i, j] = R[i, PARENT[j]] @ (rot('y', 0) if 'Thumb' in b else rot('z', -s * 9))
        P[i] = (0, .02 * math.sin(2 * w), .02 * math.sin(2 * w + 1))
    return R, P, F, FPS, fix
