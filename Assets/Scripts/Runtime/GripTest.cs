using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace GheeTown
{
    /// <summary>Pictures of police and gang members with each weapon, close up. -grips 9=.02,10=.08 tries other numbers without a new build.</summary>
    public partial class AutoTest
    {
        IEnumerator GripTest()
        {
            var args = Environment.GetCommandLineArgs(); int gi = Array.IndexOf(args, "-grips"); if (gi >= 0) foreach (var kv in args[gi + 1].Split(',')) { var q = kv.Split('='); HumanRig.Grips[int.Parse(q[0])] = float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture); } HumanRig.Forget();
            var g = Game.I; var p = g.player; g.day.hour = 10; g.day.Skip(1); g.traffic.target = g.crowd.target = 0; g.balance = false; var (at, dir) = Open(24); var side = Vector3.Cross(Vector3.up, dir); at += dir * 6; Clear2(at, 40); p.Teleport(at - dir * 9 + Vector3.up * .2f); g.cam.enabled = false; g.hud.gameObject.SetActive(false); yield return new WaitForSeconds(1);
            foreach (var (who, gun) in new[] { ("Police", "Pistol"), ("Guard", "Rifle"), ("Police", "Smg"), ("Gangster", "Shotgun"), ("Gangster", "Pistol"), ("Hoodie", "Smg"), ("Police", "Lathi") })
            {
                var holder = new GameObject("Holder").transform; holder.SetPositionAndRotation(at, Quaternion.LookRotation(dir)); if (Physics.Raycast(at + Vector3.up * 2, Vector3.down, out var h, 5, Layers.WorldMask)) holder.position = h.point; float t0 = Time.realtimeSinceStartup; var rig = HumanRig.Create(g.world.Person(who), holder); rig.Hold(g.world.Gun(gun)); float ms = (Time.realtimeSinceStartup - t0) * 1000; var mid = holder.position + Vector3.up * 1.28f; string id = $"A_{who}_{gun}";
                IEnumerator Look(string n, Vector3 from, float fov = 42) { yield return Snap(id + n, mid + from, mid, fov, 1); }
                yield return new WaitForSeconds(.5f); yield return Look("_a", dir * 1.5f + side * 1.1f + Vector3.up * .15f); if (gun == "Lathi") { Destroy(holder.gameObject); continue; }
                rig.aiming = true; yield return new WaitForSeconds(.5f); yield return Look("_b", dir * 1.5f + side * 1.1f + Vector3.up * .15f); yield return Look("_c", dir * .5f - side * 1.8f + Vector3.up * .1f); yield return Look("_d", dir * .4f + side * 1.8f + Vector3.up * .1f);
                rig.aiming = false; rig.speed = 4.6f; yield return new WaitForSeconds(.7f); yield return Look("_r", dir * 1.6f + side * 1.6f + Vector3.up * .1f, 58); rig.speed = 0; rig.aiming = true; yield return new WaitForSeconds(.5f);
                float off = Vector3.Angle(rig.Barrel, dir), far = (rig.Muzzle - (holder.position + Vector3.up * 1.45f)).magnitude; Check($"{who} aims the {gun} straight", off < 4, $"{off:0.0} degrees off, muzzle {rig.Muzzle.y - holder.position.y:0.00} m high, hands made in {ms:0} ms"); Destroy(holder.gameObject);
            }
            g.hud.gameObject.SetActive(true);
        }
    }
}
