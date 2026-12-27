"""What people do in the street that no recording was at hand for: squatting, sitting, sweeping, stirring, hammering, washing, digging, serving, drinking tea, stretching, and a game of cricket.
Every activity says where hips, chest, head, hands and feet are during its cycle; arms and legs are then solved from the joints, so that hands really reach what they work on. moves.py stores them next to the recordings.
Unity axes: x to the right, y up, z ahead, metres for a person with a leg of .80 m. The left hand is at -x."""
import json, math, os, struct, numpy as np
from hero_bones import FULL, PARENT
AT = {b: i for i, b in enumerate(FULL)}; HERE = os.path.dirname(os.path.abspath(__file__)); FPS = 30
_b = open(os.path.join(HERE, '../HeroData/Hero.bin'), 'rb').read(); _n = struct.unpack('<i', _b[:4])[0]; J = np.array(json.loads(_b[4:4 + _n])['joints']).reshape(-1, 3)   # where the joints are in the T-pose
K = .84 / (np.linalg.norm(J[AT['LeftLeg']] - J[AT['LeftUpLeg']]) + np.linalg.norm(J[AT['LeftFoot']] - J[AT['LeftLeg']])); HIP, ANKLE = J[0][1], J[AT['LeftFoot']][1]
unit = lambda v: np.asarray(v, float) / max(1e-9, np.linalg.norm(v)); TAU = 2 * math.pi
def rot(axis, deg): a = math.radians(deg); c, s = math.cos(a), math.sin(a); return np.array({'x': [[1, 0, 0], [0, c, -s], [0, s, c]], 'y': [[c, 0, s], [0, 1, 0], [-s, 0, c]], 'z': [[c, -s, 0], [s, c, 0], [0, 0, 1]]}[axis])
def euler(x=0, y=0, z=0): return rot('y', y) @ rot('x', x) @ rot('z', z)
def frame(d, b): d = unit(d); b = np.asarray(b, float); b = b - d * (b @ d); b = unit(b) if np.linalg.norm(b) > 1e-6 else unit(np.cross(d, [.3, .9, .2])); return np.stack([d, b, np.cross(d, b)], 1)
def turn(d0, b0, d1, b1): return frame(d1, b1) @ frame(d0, b0).T   # takes one direction and its side to another
def mix(a, b, t):   # between two turns
    R = np.asarray(a).T @ np.asarray(b); ang = math.acos(max(-1, min(1, (np.trace(R) - 1) / 2)))
    if ang < 1e-5: return a
    ax = unit([R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1]]); a_ = ang * t; k = np.array([[0, -ax[2], ax[1]], [ax[2], 0, -ax[0]], [-ax[1], ax[0], 0]]); return np.asarray(a) @ (np.eye(3) + math.sin(a_) * k + (1 - math.cos(a_)) * k @ k)
def limb(top, end, u0, v0, pole, bend0):
    """Two bones from top to end. Gives both turns; the joint between them points along pole. bend0: where the lower bone goes in the T-pose when the joint bends."""
    A, B = np.linalg.norm(u0), np.linalg.norm(v0); d = np.asarray(end) - top; m = min(max(np.linalg.norm(d), abs(A - B) + .03), (A + B) * .995); d = unit(d); x = (A * A + m * m - B * B) / (2 * m); p = np.asarray(pole, float); p = p - d * (p @ d); p = unit(p); mid = d * x + p * math.sqrt(max(0, A * A - x * x)); fo = d * m - mid; up = unit(mid); f = unit(fo)
    b1 = f - up * (f @ up); b2 = -(up - f * (up @ f)); return turn(u0, bend0, up, b1), turn(v0, bend0, f, b2)
class Pose:
    """One moment. hip: how far the hips are from standing; feet: ankle on the ground at (x, z), or with y; hands: a point, or None to hang."""
    def __init__(s, hip=(0, 0, 0), hips=None, chest=None, head=None, left=None, right=None, feet=((-.11, 0), (.11, 0)), pole=((-.6, -1, -.3), (.6, -1, -.3)), knees=((-.15, 0, 1), (.15, 0, 1)), toes=((-12, 0), (12, 0)), curl=(20, 20), palm=(None, None)): s.__dict__.update({k: v for k, v in locals().items() if k != 's'})
def solve(q):
    D = np.tile(np.eye(3), (len(FULL), 1, 1)); H = euler() if q.hips is None else q.hips; C = H if q.chest is None else q.chest; D[0] = H; D[1], D[2], D[3] = mix(H, C, .34), mix(H, C, .67), C; hd = C if q.head is None else q.head; D[4], D[5] = mix(C, hd, .5), hd; at = J[0] + q.hip; P = {0: at}
    def joint(i): return P[i] if i in P else P.setdefault(i, joint(PARENT[i]) + D[PARENT[i]] @ (J[i] - J[PARENT[i]]))
    for s, side in enumerate(('Left', 'Right')):
        sg = -1 if s == 0 else 1; a, l = AT[side + 'Arm'], AT[side + 'UpLeg']; goal = (q.left, q.right)[s]
        if goal is None: goal = joint(AT['Spine2']) + C @ np.array((sg * .30, -.36, .06)); hang = True
        else: hang = False
        raise_ = max(0., (np.asarray(goal) - joint(AT['Spine2']))[1] - .1); D[a - 1] = C @ rot('z', sg * (min(24, raise_ * 70) - (9 if hang else 4))); u0, v0 = J[a + 1] - J[a], J[a + 2] - J[a + 1]; D[a], D[a + 1] = limb(joint(a), np.asarray(goal, float), u0, v0, q.pole[s], (0, 0, 1)); D[a + 2] = D[a + 1] if q.palm[s] is None else turn((sg, 0, 0), (0, -1, 0), *q.palm[s]); f0 = 22 + 15 * s
        for i in range(15): D[f0 + i] = D[a + 2 if i % 3 == 0 else f0 + i - 1] @ (rot('x', q.curl[s] * .4) if i == 0 else np.eye(3) if i < 3 else rot('z', -sg * q.curl[s]))
        ft = q.feet[s]; ankle = np.array((ft[0], ANKLE + (ft[1] if len(ft) == 3 else 0), ft[-1])); ty, tx = q.toes[s]; D[l], D[l + 1] = limb(joint(l), ankle, J[l + 1] - J[l], J[l + 2] - J[l + 1], q.knees[s], (0, 0, -1)); D[l + 2] = D[l + 3] = euler(tx, ty)
    feet = [joint(AT['LeftFoot']) - (0, ANKLE, 0), joint(AT['RightFoot']) - (0, ANKLE, 0)]; return D, (at - J[0]) * K, np.array(feet) * K
S = math.sin; C_ = math.cos; w8 = lambda t, a, b: (lambda x: x * x * (3 - 2 * x))(max(0., min(1., (t - a) / (b - a)))); v = lambda *a: np.array(a, float)
lerp = lambda a, b, t: np.asarray(a, float) * (1 - t) + np.asarray(b, float) * t

# ---- close to the ground. Heels down, as everybody here sits who waits, washes or repairs something
SQ = dict(feet=((-.17, .02), (.17, .02)), toes=((-22, 0), (22, 0)), knees=((-.45, .5, 1), (.45, .5, 1)))
def squat(t): b = S(TAU * t); return Pose(hip=(0, -.735 + .004 * b, -.20), hips=euler(24), chest=euler(34 + b), head=euler(4 + 5 * S(TAU * t + 1), 16 * S(TAU * t)), left=v(-.17, .42, .36), right=v(.20, .40, .37), curl=(12, 14), pole=((-1, -.2, -.2), (1, -.2, -.2)), **SQ)
def wash(t):   # rubs cloth on a stone, both hands together, now and then into the bucket
    a = S(TAU * 6 * t); dip = w8(t, .72, .78) - w8(t, .90, .96); l, r = v(-.05, .12, .50 + .10 * a), v(.09, .13, .50 + .10 * a); d = v(.34, .24, .42); return Pose(hip=(0, -.72, -.20 + .015 * a), hips=euler(30), chest=euler(56 + 4 * a, 10 * dip), head=euler(30, 12 * dip), left=lerp(l, d + (-.08, 0, 0), dip), right=lerp(r, d, dip), curl=(45, 45), **SQ)
def repair(t):   # bent over an engine: the right hand turns a spanner, the left holds on
    a = S(TAU * 7 * t) * (1 - w8(t, .55, .6) + w8(t, .85, .9)); look = w8(t, .55, .62) - w8(t, .82, .9); return Pose(hip=(0, -.70, -.19), hips=euler(24, 6), chest=euler(34, 8), head=euler(22 - 26 * look, 6 + 40 * look), left=v(-.16, .44, .50), right=v(.12 + .05 * a, .38 + .07 * C_(TAU * 7 * t) * (1 - look), .50), curl=(40, 55), **SQ)
def hammer(t):   # squatting, a hammer in the right hand: slow up, fast down
    x = (t * 3) % 1; up = w8(x, 0, .55) - w8(x, .60, .74); hit = max(0, 1 - abs(x - .75) * 14); return Pose(hip=(0, -.72, -.20), hips=euler(26), chest=euler(40 - 10 * up + 3 * hit), head=euler(24), left=v(-.10, .13, .47), right=lerp(v(.10, .18, .46), v(.24, .74, .30), up), curl=(35, 60), pole=((-1, -.5, -.2), (1, -.4, -.5)), **SQ)
def play(t):   # squatting children and card players: a hand goes to the ground, waits, comes back
    a = w8(t, .1, .22) - w8(t, .34, .5); b = w8(t, .6, .7) - w8(t, .76, .9); return Pose(hip=(0, -.735, -.20), hips=euler(24), chest=euler(36 + 10 * a, -8 * a + 8 * b), head=euler(20, 14 * (b - a)), left=lerp(v(-.17, .42, .34), v(-.12, .10, .55), b), right=lerp(v(.18, .42, .34), v(.10, .08, .56), a), curl=(20, 28), **SQ)
# ---- on a bench or a step, .45 m high
ST = dict(feet=((-.13, .40), (.13, .42)), toes=((-10, 0), (10, 0)), knees=((-.15, .6, 1), (.15, .6, 1))); SEAT = -(HIP - .55)
def sit(t): b = S(TAU * t); return Pose(hip=(0, SEAT + .003 * b, -.02), hips=euler(-6), chest=euler(4 + b), head=euler(4 + 3 * b, 24 * S(TAU * t + .6)), left=v(-.15, .66, .30), right=v(.16, .66, .31), curl=(14, 14), pole=((-1, -.4, -.3), (1, -.4, -.3)), **ST)
def sit_talk(t):
    a, b = S(TAU * 3 * t), S(TAU * 2 * t + 1); return Pose(hip=(0, SEAT, 0), hips=euler(0), chest=euler(12 + 3 * b, 6 * a), head=euler(2 + 5 * a, 14 + 8 * b), left=v(-.15, .68, .32), right=v(.20 + .05 * a, .90 + .10 * b, .42 + .05 * a), curl=(14, 10), pole=((-1, -.4, -.3), (1, -.6, -.4)), palm=(None, ((-.2, .35, .9), (-.7, .4, -.3))), **ST)
def sit_phone(t): b = S(TAU * t); th = S(TAU * 9 * t); return Pose(hip=(0, SEAT, .02), hips=euler(4), chest=euler(22 + b), head=euler(38 + 2 * b), left=v(-.05, .84, .37), right=v(.06, .85 + .004 * th, .36), curl=(38, 34), palm=(((.4, .4, .8), (0, .8, -.6)), ((-.4, .4, .8), (0, .8, -.6))), **ST)
# ---- on the feet
def sweep(t):   # bent low over a short broom, two strokes to a step
    a = S(TAU * 2 * t); st = .5 - .5 * C_(TAU * t); return Pose(hip=(0, -.10, -.10), hips=euler(38, 5 * a), chest=euler(62, 14 * a), head=euler(40, 6 * a), left=v(-.20, .80, .02), right=v(.12 + .26 * a, .46, .52 - .05 * a * a), feet=((-.13, .10 - .05 * st), (.14, -.12 + .05 * st)), curl=(12, 62), pole=((-1, -.2, -.6), (1, -.1, -.2)), knees=((-.1, 0, 1), (.1, 0, 1)))
def long_sweep(t):   # a municipal broom on a long stick
    a = S(TAU * 2 * t); return Pose(hip=(.02 * a, -.03, 0), hips=euler(8, 8 * a), chest=euler(16, 20 * a), head=euler(20, 8 * a), left=v(-.10 + .10 * a, 1.24, .30), right=v(.16 + .24 * a, .88, .40), feet=((-.15, .12), (.16, -.10)), curl=(60, 60))
def stir(t):   # a ladle through a big pan at the height of a stall
    a = TAU * 4 * t; turn_ = w8(t, .7, .76) - w8(t, .9, .96); return Pose(hip=(0, -.02, 0), hips=euler(4), chest=euler(14, -10 + 24 * turn_), head=euler(26 - 14 * turn_, 30 * turn_), left=v(-.28, .98, .28), right=v(.12 + .11 * C_(a), 1.10 + .02 * S(a), .44 + .09 * S(a)), curl=(28, 60), feet=((-.14, .03), (.14, -.02)))
def serve(t):   # packs something at the counter, hands it over, takes the money
    p = 1 - w8(t, .40, .48) + w8(t, .84, .92); g = w8(t, .44, .54) - w8(t, .68, .78); k = S(TAU * 8 * t) * p; return Pose(hip=(0, -.01, 0), hips=euler(3), chest=euler(8 + 8 * p, 14 * g), head=euler(24 * p - 2, 4 * k), left=lerp(v(-.12 + .04 * k, 1.03, .36), v(-.22, 1.02, .30), g), right=lerp(v(.12 - .05 * k, 1.05 + .03 * k, .37), v(.14, 1.22, .60), g), curl=(34, 36), feet=((-.14, 0), (.14, .02)))
def chai(t):   # a small glass, a sip now and then
    s = w8(t, .30, .40) - w8(t, .52, .62); b = S(TAU * t); return Pose(hip=(.02, -.012, 0), hips=euler(0, 0, 1.5), chest=euler(2 - 5 * s + b), head=euler(4 - 12 * s, 14 * b * (1 - s)), left=None, right=lerp(v(.18, 1.13, .29), v(.045, 1.50, .175), s), curl=(16, 46), feet=((-.14, .06), (.12, -.03)), pole=((-.6, -1, -.3), (.7, -1, -.1)))
def lean(t): b = S(TAU * t); return Pose(hip=(0, -.05, -.20), hips=euler(-9), chest=euler(-5 + b), head=euler(6, 20 * S(TAU * t + 2)), left=v(.10, 1.17, -.06), right=v(-.09, 1.13, -.03), feet=((-.12, .12), (.10, .42, -.24)), toes=((-10, 0), (8, 34)), knees=((-.1, 0, 1), (.2, .1, 1)), curl=(20, 20), pole=((-1, -.7, .1), (1, -.7, .1)))   # one foot up against the wall, arms crossed
def dig(t):   # a phawda: lifts it over the shoulder, chops, drags the earth back
    x = (t * 2) % 1; up = w8(x, 0, .38) - w8(x, .44, .58); pull = w8(x, .62, .92) - w8(x, .95, 1); return Pose(hip=(0, -.10 - .10 * (1 - up), -.06), hips=euler(22 + 14 * (1 - up)), chest=euler(52 - 48 * up - 8 * pull, 4), head=euler(30 - 12 * up), left=lerp(v(-.04, .62, .62 - .22 * pull), v(-.02, 1.46, .30), up), right=lerp(v(.08, .80, .40 - .20 * pull), v(.14, 1.36, .10), up), curl=(64, 64), feet=((-.16, .22), (.17, -.22)), pole=((-1, -.5, -.3), (1, -.4, -.4)))
def stretch(t):   # morning exercise by the sea: arms up, down to the toes, to the sides
    u = w8(t, .02, .12) - w8(t, .24, .36); d = w8(t, .30, .42) - w8(t, .54, .66); s = (w8(t, .66, .72) - w8(t, .94, .99)) * S(TAU * (t - .66) / .33 * 1.5); return Pose(hip=(-.04 * s, -.02 * abs(s), -.12 * d), hips=euler(48 * d - 3 * u, 0, -6 * s), chest=euler(84 * d - 8 * u, 0, -26 * s), head=euler(76 * d - 18 * u, 0, -18 * s), left=lerp(lerp(v(-.26, .86, .06), v(-.12, 1.98, .02), max(u, max(0, -s) * .9)), v(-.12, .28, .50), d), right=lerp(lerp(v(.26, .86, .06), v(.12, 1.98, .02), max(u, max(0, s) * .9)), v(.12, .28, .50), d), feet=((-.20, 0), (.20, 0)), curl=(10, 10), pole=((-1, -.1, -.4), (1, -.1, -.4)))
def pump(t):   # fills a bucket at the tap: waits, bends, looks in
    b = w8(t, .55, .65) - w8(t, .85, .95); return Pose(hip=(0, -.03 - .08 * b, -.08 * b), hips=euler(6 + 22 * b), chest=euler(8 + 40 * b), head=euler(18 + 26 * b), left=lerp(v(-.27, 1.0, .06), v(-.16, .62, .40), b), right=v(.20, .98 - .12 * b, .36 + .08 * b), curl=(18, 44), feet=((-.14, .05), (.15, -.03)))
# ---- gully cricket
def bat_wait(t): a = max(0, S(TAU * 4 * t)); return Pose(hip=(0, -.13, -.03), hips=euler(18, 62), chest=euler(34, 50), head=euler(12, 4), left=v(-.02, .66, .30), right=v(.05, .56 + .05 * a, .33), feet=((-.10, .22), (.12, -.20)), toes=((52, 0), (60, 0)), knees=((.35, 0, 1), (.8, 0, .6)), curl=(62, 62))
def bat_hit(t):   # a straight drive with everything in it
    u = w8(t, .10, .34) - w8(t, .40, .54); g = w8(t, .42, .72); return Pose(hip=(0, -.12 + .04 * g, .10 * g), hips=euler(16 - 8 * g, 62 - 40 * g), chest=euler(32 - 20 * g - 10 * u, 54 - 52 * g), head=euler(10 - 6 * g, 2), left=lerp(lerp(v(-.02, .66, .30), v(.16, 1.12, -.10), u), v(-.16, 1.52, .34), g), right=lerp(lerp(v(.05, .58, .33), v(.24, 1.02, -.14), u), v(-.06, 1.60, .30), g), feet=((-.12, .22 + .28 * g), (.12, -.20)), toes=((52 - 30 * g, 0), (60, 14 * g)), knees=((.3, 0, 1), (.7, 0, .7)), curl=(64, 64), pole=((-1, -.5, .2), (1, -.5, 0)))
def bowl(t):   # over the shoulder, from three walking steps
    r = w8(t, .25, .75); a = math.radians(-60 + 330 * r); g = w8(t, .30, .62); return Pose(hip=(0, -.05 - .06 * g, .26 * g), hips=euler(6 + 10 * g, 50 * (1 - g)), chest=euler(4 + 26 * w8(t, .5, .8), 58 * (1 - g) - 20 * g), head=euler(6), left=lerp(v(-.18, 1.62, .34), v(-.26, .92, .10), w8(t, .40, .62)), right=v(.22, 1.40 + .54 * S(a + math.pi / 2 - 1.05), .06 - .54 * C_(a + math.pi / 2 - 1.05)), feet=((-.10, .10 + .42 * g), (.12, -.20 + .12 * w8(t, .7, 1))), toes=((-4, 0), (10, 26 * g)), curl=(14, 40), pole=((-1, -.4, -.2), (1, 0, -.4)))
def ready(t): b = S(TAU * 2 * t); return Pose(hip=(.03 * b, -.24 + .015 * abs(b), -.10), hips=euler(28), chest=euler(38), head=euler(6, 8 * b), left=v(-.17, .60, .30), right=v(.17, .60, .30), feet=((-.22, 0), (.22, 0)), knees=((-.3, 0, 1), (.3, 0, 1)), curl=(14, 14), pole=((-1, -.4, -.3), (1, -.4, -.3)))   # a fielder, hands on the knees
def cheer(t): a = abs(S(TAU * 3 * t)); return Pose(hip=(0, .05 * a - .03, 0), hips=euler(0), chest=euler(-4), head=euler(-10), left=v(-.26, 1.72 + .14 * a, .12), right=v(.26, 1.72 + .14 * a, .12), feet=((-.15, .05 * a, 0), (.15, .05 * a, 0)), toes=((-10, 20 * a), (10, 20 * a)), curl=(50, 50), pole=((-1, -.4, -.1), (1, -.4, -.1)))
# name in the game: what it is, seconds, whether it goes round
ALL = dict(Squat=(squat, 6, 1), Wash=(wash, 6, 1), Repair=(repair, 7, 1), Hammer=(hammer, 3.0, 1), Cards=(play, 6, 1), Sit=(sit, 7, 1), SitTalk=(sit_talk, 5, 1), SitPhone=(sit_phone, 6, 1), Sweep=(sweep, 2.4, 1), Broom=(long_sweep, 2.6, 1), Stir=(stir, 6, 1), Serve=(serve, 6, 1), Chai=(chai, 9, 1), LeanWall=(lean, 7, 1), Dig=(dig, 4.4, 1), Stretch=(stretch, 12, 1), Pump=(pump, 7, 1), BatWait=(bat_wait, 3, 1), BatHit=(bat_hit, 1.1, 0), Bowl=(bowl, 1.3, 0), Ready=(ready, 3, 1), Cheer=(cheer, 1.6, 1))
def make(name):
    f, secs, loop = ALL[name]; n = int(secs * FPS) + 1; R, P, F = [], [], []
    for i in range(n): d, p, ft = solve(f(i / (n - 1) if not loop else i / (n - 1) % 1 if i < n - 1 else 0.)); R.append(d); P.append(p); F.append(ft)
    return np.array(R), np.array(P), np.array(F), FPS, bool(loop)
