using UnityEngine;

namespace GheeTown
{
    /// <summary>
    /// How the player holds things. The weapon is placed first: at the shoulder and along the line of sight, across the chest, or in a hanging hand. Then the hands go where that weapon has its grip and its fore-end, and elbows and shoulders follow.
    /// </summary>
    public partial class HumanRig
    {
        static readonly Vector3 PalmR = new(.084f, -.030f, .010f), PalmL = new(-.086f, -.030f, .008f); float kickN, clubW; /// <summary>0 to 1 while a magazine is changed.</summary>
        public float reloading; public Vector3 Barrel => gun ? gun.forward : transform.forward; public void Kick(float k) => kickN = Mathf.Min(1, kickN + k); bool Armed => Gun != null && !Club;

        /// <summary>The turn of a hand whose fingers point along f and whose palm looks along n.</summary>
        static Quaternion HandTurn(int side, Vector3 f, Vector3 n) => Quaternion.LookRotation(f, n) * Quaternion.Inverse(Quaternion.LookRotation(side == 0 ? Vector3.left : Vector3.right, Vector3.down));
        /// <summary>How a weapon lies in the right hand, seen from the T-pose: a barrel goes on where the arm points, a stick comes out by the thumb.</summary>
        Quaternion InHand() { if (Club) { var d = Vector3.Slerp(new Vector3(.80f, 0, .60f), new Vector3(.18f, 0, .98f), clubW).normalized; return Quaternion.LookRotation(d, Vector3.up); } float b = (Long ? 30 : 7) * Mathf.Deg2Rad; return Quaternion.LookRotation(new Vector3(Mathf.Cos(b), 0, -Mathf.Sin(b)), new Vector3(Mathf.Sin(b), 0, Mathf.Cos(b))); }
        Vector3 Joint(int i) { var p = hAt; if (i == 0) return p; int k = 0; for (int q = i; q > 0; q = Up[q]) chain[k++] = q; for (int j = k - 1; j >= 0; j--) { int q = chain[j]; p += D[Up[q]] * (HJ[q] - HJ[Up[q]]); } return p; } static readonly int[] chain = new int[10];

        /// <summary>Brings a wrist to a point with the hand turned a certain way. The elbow points along pole; the forearm shares the twist of the hand.</summary>
        void Arm(int side, Vector3 wrist, Quaternion hand, Vector3 pole, float w)
        {
            int a = side == 0 ? ArmL : ArmR; Vector3 u0 = HJ[a + 1] - HJ[a], v0 = HJ[a + 2] - HJ[a + 1], s = Joint(a), to = wrist - s; float A1 = u0.magnitude, B1 = v0.magnitude, m = Mathf.Clamp(to.magnitude, Mathf.Abs(A1 - B1) + .03f, (A1 + B1) * .992f); to.Normalize(); float x = (A1 * A1 + m * m - B1 * B1) / (2 * m); var side_ = Vector3.ProjectOnPlane(pole, to).normalized; var elbow = to * x + side_ * Mathf.Sqrt(Mathf.Max(0, A1 * A1 - x * x)); Vector3 up = elbow.normalized, fo = (to * m - elbow).normalized;
            var bend = Vector3.ProjectOnPlane(fo, up).normalized; var bend2 = -Vector3.ProjectOnPlane(up, fo).normalized; var qu = Quaternion.LookRotation(up, bend) * Quaternion.Inverse(Quaternion.LookRotation(u0, Vector3.forward)); var qf = Quaternion.LookRotation(fo, bend2) * Quaternion.Inverse(Quaternion.LookRotation(v0, Vector3.forward));
            var rel = hand * Quaternion.Inverse(qf); var ax = new Vector3(rel.x, rel.y, rel.z); float tw = 2 * Mathf.Atan2(Vector3.Dot(ax, fo), rel.w) * Mathf.Rad2Deg; tw = Mathf.DeltaAngle(0, tw); qf = Quaternion.AngleAxis(Mathf.Clamp(tw, -150, 150) * .55f, fo) * qf; var was_ = D[a + 2]; D[a] = Quaternion.Slerp(D[a], qu, w); D[a + 1] = Quaternion.Slerp(D[a + 1], qf, w); D[a + 2] = Quaternion.Slerp(D[a + 2], hand, w); var turn = D[a + 2] * Quaternion.Inverse(was_); int f = side == 0 ? FingL : FingR; for (int i = 0; i < 15; i++) D[f + i] = turn * D[f + i];
        }

        void Weapon(float dt)
        {
            kickN = Mathf.MoveTowards(kickN, 0, dt * 7); float w = Mathf.SmoothStep(0, 1, aimW), busy = reloading > 0 ? Mathf.Sin(Mathf.Clamp01(reloading) * Mathf.PI) : 0; clubW = Club ? Mathf.Clamp01(swing * 5) : 0; if (Club) { if (clubW > 0) Strike(clubW); return; } float hold_ = Long ? 1 : Mathf.Max(w, Mathf.Clamp01(busy * 3)); if (hold_ <= 0) return;
            // the chest turns side-on behind a long weapon, the eyes stay on the target
            var line = Quaternion.Euler(aimPitch, 0, 0); float blade = Long ? Mathf.Lerp(10, 30, w) : 5; var chest = Quaternion.Euler(aimPitch * .42f + 4 * w, blade, 0); D[Spine2] = Quaternion.Slerp(D[Spine2], chest, Mathf.Max(w, Long ? .45f : .2f) * hold_); D[1] = Quaternion.Slerp(D[0], D[3], .33f); D[2] = Quaternion.Slerp(D[0], D[3], .67f); if (w > 0) { D[Skull] = Quaternion.Slerp(D[Skull], Quaternion.Euler(aimPitch * .85f + (Long ? 7 : 3), Long ? -2 : 0, Long ? -11 : -2), w); D[Neck] = Quaternion.Slerp(D[Spine2], D[Skull], .5f); }
            D[ShL] = D[Spine2] * Quaternion.Euler(0, Long ? 12 * w + 5 : 10 * w, 0) * Quaternion.AngleAxis(3 * w, Vector3.back); D[ShR] = D[Spine2] * Quaternion.Euler(0, Long ? -4 : -10 * w, 0) * Quaternion.AngleAxis(4 * w, Vector3.forward);
            Vector3 neck = Joint(Neck), at; Quaternion turn; var g = Gun; if (Long)
            {   // aimed: the stock in the shoulder, the sights before the eye. Carried: across the chest, muzzle down
                float pullBack = g.id == "Shotgun" ? -.045f : g.id == "Rifle" ? -.025f : 0f;
                var butt = new Vector3(g.grip.x, g.grip.y + .035f, g.mesh.bounds.min.z); var a1 = Joint(ArmR) + line * new Vector3(-.058f, .036f, .045f + pullBack) - line * butt; float bob = Mathf.Clamp01(Mathf.Abs(speed) / 4), ph = phase * Mathf.PI * 2; var r0 = Quaternion.Euler(28, -50, 6) * Quaternion.Euler(3 * bob * Mathf.Sin(ph * 2), 4 * bob * Mathf.Sin(ph), 0); var g0 = neck + D[Spine2] * new Vector3(.125f + .018f * bob * Mathf.Sin(ph), -.315f + .014f * bob * Mathf.Sin(ph * 2 + 1), .215f); var a0 = g0 - r0 * g.grip; turn = Quaternion.Slerp(r0, line, w); at = Vector3.Lerp(a0, a1, w);
            }
            else { turn = line; at = neck + line * new Vector3(.018f, .078f, .405f) - line * g.grip; if (w < 1) { var low = Quaternion.Euler(38, -14, 0); at = Vector3.Lerp(neck + new Vector3(.06f, -.19f, .29f) - low * g.grip, at, w); turn = Quaternion.Slerp(low, line, w); } }
            // the shot pushes back and up; a change of magazine tips the weapon over
            var tip = Quaternion.Euler(-16 * busy, 0, (Long ? 24 : 30) * busy); var pivot = at + turn * g.grip; turn = turn * tip * Quaternion.Euler(-(Long ? 1.6f : 5) * kickN, 0, 0); pivot += line * new Vector3(0, .004f, -.024f) * kickN + Vector3.down * (.05f * busy); at = pivot - turn * g.grip;
            var rh = turn * Quaternion.Inverse(InHand()); Arm(1, at + turn * g.grip - rh * PalmR, rh, Long ? new Vector3(.68f, -.95f, -.22f) : new Vector3(.42f, -1, -.08f), hold_);
            Quaternion lh; Vector3 lp; if (Long)
            {
                lh = turn * HandTurn(0, new Vector3(.52f, .14f, .84f).normalized, new Vector3(-.12f, 1, -.06f).normalized);
                float leftRoom = ((HJ[ArmL + 1] - HJ[ArmL]).magnitude + (HJ[ArmL + 2] - HJ[ArmL + 1]).magnitude) * .965f;
                var shL = Joint(ArmL); lp = at + turn * (g.fore + Vector3.down * .018f);
                for (float t = 0; t <= .75f; t += .075f) { var cand = at + turn * (Vector3.Lerp(g.fore, g.grip, t) + Vector3.down * .018f); if ((cand - lh * PalmL - shL).magnitude < leftRoom) { lp = cand; break; } }
            }
            else { lh = turn * HandTurn(0, new Vector3(.35f, .22f, .9f).normalized, new Vector3(.93f, .1f, -.36f).normalized); lp = at + turn * (g.grip + new Vector3(-.026f, -.022f, .022f)); }
            if (busy > 0)
            {   // hand to the belt, up with the new magazine, and back
                float r = reloading, toBelt = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.05f, .32f, r)), toMag = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.38f, .62f, r)), home = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.74f, .97f, r)); var belt = Joint(0) + D[0] * new Vector3(-.17f, .06f, .10f); var mag = at + turn * (Long ? Vector3.Lerp(g.grip, g.fore, .42f) + Vector3.down * .13f : g.grip + Vector3.down * .10f); var up = turn * HandTurn(0, new Vector3(.8f, .2f, .5f).normalized, new Vector3(.1f, 1, 0)); var home_ = lp; lp = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(home_, belt, toBelt), mag, toMag), home_, home); lh = Quaternion.Slerp(Quaternion.Slerp(lh, up, toBelt), lh, home);
            }
            Arm(0, lp - lh * PalmL, lh, Long ? new Vector3(-.5f, -1, .05f) : new Vector3(-.5f, -1, -.05f), hold_);
        }
        /// <summary>The right-hand (and optional left-hand) grip of a handlebar, from where the body starts.</summary>
        public Vector3? bars, barsL;
        /// <summary>Both hands close round the grips. If they are too far away, the back bends until they can be reached.</summary>
        void Bars(Vector3 bar)
        {
            float room = ((HJ[ArmR + 1] - HJ[ArmR]).magnitude + (HJ[ArmR + 2] - HJ[ArmR + 1]).magnitude) * .955f; Quaternion R = HandTurn(1, new Vector3(-.12f, -.22f, .97f).normalized, new Vector3(0, -.97f, -.22f).normalized), Lh = HandTurn(0, new Vector3(.12f, -.22f, .97f).normalized, new Vector3(0, -.97f, -.22f).normalized); var barL = barsL ?? new Vector3(-bar.x, bar.y, bar.z); Vector3 wr = bar - R * PalmR, wl = barL - Lh * PalmL; var s3 = D[Spine2]; var hd = D[Skull]; float extra = 0;
            for (float lean = 0; lean <= 42; lean += 2) { extra = lean; var q = Quaternion.AngleAxis(lean, Vector3.right); D[Spine2] = q * s3; D[1] = Quaternion.Slerp(D[0], D[3], .33f); D[2] = Quaternion.Slerp(D[0], D[3], .67f); D[ShL] = D[Spine2] * Quaternion.Euler(0, 9, 0) * Quaternion.AngleAxis(9, Vector3.forward); D[ShR] = D[Spine2] * Quaternion.Euler(0, -9, 0) * Quaternion.AngleAxis(-9, Vector3.forward); if (Mathf.Max((wr - Joint(ArmR)).magnitude, (wl - Joint(ArmL)).magnitude) < room) break; }
            D[Skull] = Quaternion.AngleAxis(-extra * .72f, Vector3.right) * hd; D[Neck] = Quaternion.Slerp(D[Spine2], D[Skull], .5f); Arm(1, wr, R, new Vector3(.55f, -1, -.25f), 1); Arm(0, wl, Lh, new Vector3(-.55f, -1, -.25f), 1);
        }
        static readonly Vector3 PhoneN = new Vector3(-.13f, .82f, -.56f).normalized, PhoneF = Vector3.ProjectOnPlane(new Vector3(-.22f, .5f, .84f), PhoneN).normalized;
        /// <summary>The phone lies in the palm, in front of the chest, and the eyes are on it.</summary>
        void Holding(float w) { D[Skull] = Quaternion.Slerp(D[Skull], D[Spine2] * Quaternion.Euler(27, 5, 0), w); D[Neck] = Quaternion.Slerp(D[Spine2], D[Skull], .5f); D[ShR] = Quaternion.Slerp(D[ShR], D[Spine2] * Quaternion.AngleAxis(-6, Vector3.forward), w); var turn = HandTurn(1, PhoneF, PhoneN); Arm(1, Joint(Neck) + new Vector3(.075f, -.235f, .30f) - turn * PalmR, turn, new Vector3(.5f, -1, -.2f), w); }
        void Handset() { var q = h[HandR]; var palm = q.position + q.rotation * PalmR; Vector3 n = q.rotation * Vector3.down, f = q.rotation * Vector3.right; handset.SetPositionAndRotation(palm + n * .008f + f * .045f, Quaternion.LookRotation(n, f)); }
        /// <summary>A stick in both hands: back over the shoulder, then through and down across the body, the hips and the chest leading.</summary>
        void Strike(float w)
        {
            float t = 1 - swing, back = Mathf.SmoothStep(0, 1, t / .22f), go = Mathf.SmoothStep(0, 1, (t - .22f) / .38f); float yaw = Mathf.Lerp(Mathf.Lerp(0, 42, back), -46, go); D[Spine2] = Quaternion.Slerp(D[Spine2], Quaternion.Euler(Mathf.Lerp(-4, 20, go), yaw, 0), w); D[0] = Quaternion.Slerp(D[0], Quaternion.Euler(0, yaw * .35f, 0) * D[0], w); D[1] = Quaternion.Slerp(D[0], D[3], .33f); D[2] = Quaternion.Slerp(D[0], D[3], .67f); D[Skull] = Quaternion.Slerp(D[Skull], Quaternion.Euler(6, yaw * .15f, 0), w); D[Neck] = Quaternion.Slerp(D[Spine2], D[Skull], .5f); D[ShL] = D[ShR] = D[Spine2];
            Vector3 P(Vector3 a, Vector3 b, Vector3 c) => go <= 0 ? Vector3.Lerp(a, b, back) : Vector3.Lerp(Vector3.Lerp(b, c, go), c, go * go * .3f) + Vector3.forward * (.30f * Mathf.Sin(go * Mathf.PI)); var neck = Joint(Neck); var grip = neck + P(new(.20f, -.30f, .25f), new(.24f, .06f, .02f), new(-.22f, -.42f, .24f)); var dir = go <= 0 ? Vector3.Slerp(new Vector3(.1f, .8f, .6f), new Vector3(.35f, .75f, -.55f), back) : Vector3.Slerp(Vector3.Slerp(new Vector3(.35f, .75f, -.55f), new Vector3(.12f, .22f, 1), Mathf.Clamp01(go * 2)), new Vector3(-.75f, -.45f, .5f), Mathf.Clamp01(go * 2 - 1)); var turn = Quaternion.LookRotation(dir, Vector3.Cross(dir, Vector3.right)); var rh = turn * Quaternion.Inverse(InHand());
            Arm(1, grip - rh * PalmR, rh, new Vector3(.8f, -.7f, -.3f), w); var lh = turn * HandTurn(0, new Vector3(.4f, 1, .25f).normalized, new Vector3(1, -.3f, 0).normalized); Arm(0, grip + turn * new Vector3(-.01f, 0, .11f) - lh * PalmL, lh, new Vector3(-.7f, -.9f, 0), w);
        }
        /// <summary>The weapon stays in the palm, whatever the arm does.</summary>
        void Glue() { var q = h[HandR]; var r = q.rotation * InHand(); gun.SetPositionAndRotation(q.position + q.rotation * PalmR - r * Gun.grip, r); }
    }
}
