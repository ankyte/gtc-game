"""Turns motion capture from Mixamo (../models/mixamo/*.fbx, downloaded without skin) into two files in Assets/Resources: Moves.bytes for the game's 13-bone people and HeroMoves.bytes with all 52 bones, fingers included, for the player.
Run: blender -b --factory-startup -P Tools/moves.py
Every frame keeps the turn of each bone in the room, so that it fits people of any build: for the 13 bones measured from someone who stands with arms and legs straight down, for the 52 from the T-pose. Lengths are for a leg of .84 m, like Gait.cs."""
import bpy, os, sys, struct, json, math, numpy as np
from mathutils import Matrix, Vector
HERE = os.path.dirname(os.path.abspath(__file__)); SRC = os.path.join(HERE, '../../models/mixamo'); RES = os.path.join(HERE, '../Assets/Resources')
BONES = ['Hips', 'Spine2', 'Head', 'LeftArm', 'LeftForeArm', 'RightArm', 'RightForeArm', 'LeftUpLeg', 'LeftLeg', 'RightUpLeg', 'RightLeg', 'LeftFoot', 'RightFoot']
NEXT = {'LeftArm': 'LeftForeArm', 'LeftForeArm': 'LeftHand', 'RightArm': 'RightForeArm', 'RightForeArm': 'RightHand', 'LeftUpLeg': 'LeftLeg', 'LeftLeg': 'LeftFoot', 'RightUpLeg': 'RightLeg', 'RightLeg': 'RightFoot'}
sys.path.insert(0, HERE); from hero_bones import FULL
AT = {b: i for i, b in enumerate(FULL)}
# name in the game: file, kind. once = as it is; loop = repeats, stays on the spot; step = one full stride from left heel to left heel, stays on the spot; hero = only for the player
CLIPS = json.load(open(os.path.join(HERE, 'moves.json')))
M = np.array([[-1, 0, 0], [0, 0, 1], [0, -1, 0]], float)   # Blender to Unity: they look along -Y here and along +Z there
def quat(R):   # rows of rotation matrices to x y z w
    t = np.stack([1 + R[:, 0, 0] - R[:, 1, 1] - R[:, 2, 2], 1 - R[:, 0, 0] + R[:, 1, 1] - R[:, 2, 2], 1 - R[:, 0, 0] - R[:, 1, 1] + R[:, 2, 2], 1 + R[:, 0, 0] + R[:, 1, 1] + R[:, 2, 2]], 1); k = t.argmax(1); q = np.empty((len(R), 4)); s = 2 * np.sqrt(np.maximum(t[np.arange(len(R)), k], 1e-9))
    a, b, c = R[:, 2, 1] - R[:, 1, 2], R[:, 0, 2] - R[:, 2, 0], R[:, 1, 0] - R[:, 0, 1]; d, e, f = R[:, 0, 1] + R[:, 1, 0], R[:, 0, 2] + R[:, 2, 0], R[:, 1, 2] + R[:, 2, 1]; sq = s * s / 4
    for i, row in enumerate(((sq, d, e, a), (d, sq, f, b), (e, f, sq, c), (a, b, c, sq))): m = k == i; q[m] = np.stack(row, 1)[m] / s[m, None]
    q /= np.linalg.norm(q, axis=1)[:, None]
    for i in range(1, len(q)):
        if q[i] @ q[i - 1] < 0: q[i] = -q[i]
    return q
def down_to(d): return np.array(Vector((0, -1, 0)).rotation_difference(Vector(d)).to_matrix())
def load(f):
    """Turn of all 52 bones from the T-pose (Unity axes), hips and both ankles, frames per second, and the turn that takes a straight-down limb to where it is in the T-pose."""
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, f + '.fbx')); a = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE'); lo, hi = (int(round(x)) for x in a.animation_data.action.frame_range)
    pre = next(b.name for b in a.data.bones if b.name.endswith('Hips'))[:-4]; W = a.matrix_world; rest = {b: (W @ a.data.bones[pre + b].matrix_local) for b in FULL if pre + b in a.data.bones}
    head = lambda b: np.array(rest[b].translation); leg = np.linalg.norm(head('LeftUpLeg') - head('LeftLeg')) + np.linalg.norm(head('LeftLeg') - head('LeftFoot')); k = .84 / leg; R0 = {b: np.array(rest[b].to_3x3().normalized()) for b in rest}
    fix = {b: down_to(M @ (head(n) - head(b))) for b, n in NEXT.items()}; n = hi - lo + 1; R = np.tile(np.eye(3), (n, len(FULL), 1, 1)); P = np.empty((n, 3)); feet = np.empty((n, 2, 3)); sc = bpy.context.scene
    from hero_bones import PARENT
    for i in range(n):
        sc.frame_set(lo + i)
        for j, b in enumerate(FULL): R[i, j] = M @ np.array((W @ a.pose.bones[pre + b].matrix).to_3x3().normalized()) @ R0[b].T @ M.T if b in rest else R[i, PARENT[j]]
        P[i] = M @ np.array(W @ a.pose.bones[pre + 'Hips'].head) * k; feet[i] = [M @ np.array(W @ a.pose.bones[pre + f + 'Foot'].head) * k for f in ('Left', 'Right')]
    P[:, 1] -= head('Hips')[2] * k; feet[..., 1] -= head('LeftFoot')[2] * k; o = P[0] * (1, 0, 1); return R, P - o, feet - o, sc.render.fps, fix
thirteen = lambda R, fix: np.stack([R[:, AT[b]] @ fix[b] if b in fix else R[:, AT[b]] for b in BONES], 1)
out, hero, blob, big = [], [], bytearray(), bytearray()
def store(name, R, P, F, fps, fix, kind, length, only):
    n = len(R); low = F[..., 1].min(1); info = dict(name=name, frames=n, fps=fps, loop=kind != 'once', step=kind == 'step', length=length)
    if not only: Q = np.stack([quat(x) for x in thirteen(R, fix).transpose(1, 0, 2, 3)], 1); out.append(dict(info, at=len(blob))); blob.extend(np.concatenate([Q.reshape(n, -1), P, low[:, None]], 1).astype('<f4').tobytes())
    Q = np.stack([quat(R[:, j]) for j in range(len(FULL))], 1); hero.append(dict(info, at=len(big))); big.extend(np.round(Q.reshape(n, -1) * 32767).astype('<i2').tobytes()); big.extend(np.concatenate([P, low[:, None]], 1).astype('<f4').tobytes())
    print(f'CLIP {name}: {n} frames, ends at {P[-1].round(2)}, hips {P[:, 1].min():.2f} to {P[:, 1].max():.2f}, lowest foot {low.min():.3f}, stride {length:.2f} m, {length * fps / max(1, n - 1):.2f} m/s')
for name, c in CLIPS.items():
    if not os.path.exists(os.path.join(SRC, c['file'] + '.fbx')): print('MISSING', name, c['file']); continue
    R, P, F, fps, fix = load(c['file']); n = len(R); kind = c.get('kind', 'once'); a, b = c.get('cut', (0, 1)); i0, i1 = int(a * (n - 1)), int(b * (n - 1)) + 1; R, P, F = R[i0:i1], P[i0:i1], F[i0:i1]; n = len(R); length = 0
    if kind == 'step':
        ahead = F[:, 0, 2] - P[:, 2]; length = float(P[-1, 2] - P[0, 2]) / c.get('strides', 1); s = int(ahead[:-1].argmax()); drift = np.linspace(0, 1, n)[:, None] * (P[-1] - P[0]) * (1, 0, 1); P = P - drift; F = F - drift[:, None]; R, P, F = [np.concatenate([x[s:-1], x[:s + 1]]) for x in (R, P, F)]; P[:, [0, 2]] -= P[:, [0, 2]].mean(0)
    elif kind == 'loop': P = P - np.linspace(0, 1, n)[:, None] * (P[-1] - P[0]) * (1, 0, 1); P[:, [0, 2]] -= P[:, [0, 2]].mean(0)
    store(name, R, P, F, fps, fix, kind, length, c.get('hero', False))
import crawl; store('Crawl', *crawl.make(fix), 'loop', 0, False)
import activities
for name in activities.ALL: R, P, F, fps, goes = activities.make(name); store(name, R, P, F, fps, fix, 'loop' if goes else 'once', 0, False)
def save(f, infos, data): j = json.dumps(dict(clips=infos)).encode(); j += b' ' * (-len(j) % 4); open(os.path.join(RES, f), 'wb').write(struct.pack('<i', len(j)) + j + data); print('MOVES', f, len(infos), 'clips', len(data) >> 10, 'KB')
save('Moves.bytes', out, blob); save('HeroMoves.bytes', hero, big)
