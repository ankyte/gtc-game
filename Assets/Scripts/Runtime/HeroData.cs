using UnityEngine;

namespace GheeTown
{
    /// <summary>The player's own body with all its bones, the backpack and the parachute. Made by HeroBaker from HeroData/.</summary>
    public class HeroData : ScriptableObject
    {
        public Mesh body, bag, canopy; public Material[] mats, bagMats, canopyMats; public Vector3[] joints;   // joints: where each of the 52 bones starts in the T-pose
        static HeroData one; public static HeroData Get => one ? one : one = Resources.Load<HeroData>("Hero");
    }
}
