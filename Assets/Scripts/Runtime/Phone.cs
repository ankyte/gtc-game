using UnityEngine;

namespace GheeTown
{
    /// <summary>The player's phone: pick a song and hear it on the headphones, on foot or on a bike. A car's own radio is turned down meanwhile.</summary>
    public class Phone : MonoBehaviour
    {
        public bool open { get; private set; } public int row { get; private set; } public int song { get; private set; } = -1; public bool Playing => au.isPlaying; public bool Worn => song >= 0; public float At => au.clip ? au.time / au.clip.length : 0; public float Lift { get; private set; } AudioSource au; bool paused; HumanRig dressed;
        void Awake() { au = gameObject.AddComponent<AudioSource>(); au.spatialBlend = 0; au.priority = 0; au.playOnAwake = false; au.volume = .62f; }
        AudioClip[] Songs => Game.I.sound.Songs; public int Count => Songs.Length; public string Title(int i) => Songs[i].name.Split(" - ")[0]; public string Artist(int i) { var n = Songs[i].name.Split(" - "); return n.Length > 1 ? n[1] : ""; }
        public void Show(bool on) { if (open == on) return; open = on; if (on && song >= 0) row = song; Game.I.Sound(Synth.Blip, .35f); }
        public void Move(int d) { row = (row + d + Count + 1) % (Count + 1); Game.I.Sound(Synth.Click, .3f); }
        /// <summary>Row 0 to the last song plays it, or pauses the one that is on; the last row takes the headphones off.</summary>
        public void Choose() { if (row >= Count) { Off(); return; } if (song == row) { if (au.isPlaying) { au.Pause(); paused = true; } else { au.UnPause(); if (!au.isPlaying) au.Play(); paused = false; } return; } song = row; paused = false; au.clip = Songs[row]; au.time = 0; au.Play(); Game.I.hud.Toast($"Headphones:  {Title(row)}"); }
        public void Off() { au.Stop(); song = -1; paused = false; }

        void Update()
        {
            au.volume = .62f / .8f * Prefs.Music; var g = Game.I; var me = g.player; if (g.state == GameState.Title || !me) return; if (g.Playing) { if (GameInput.Phone && !me.down) Show(!open); if (me.down || g.shop.open || g.jobs.garageOpen) open = false; if (open) { int s = GameInput.PhoneStep; if (s != 0) Move(s); if (GameInput.PhonePick) Choose(); } }
            if (song >= 0 && !au.isPlaying && !paused && g.Playing && au.time <= 0) { row = song = (song + 1) % Count; au.clip = Songs[song]; au.Play(); }   // on to the next song
            Lift = Mathf.MoveTowards(Lift, open ? 1 : 0, Time.unscaledDeltaTime * 5); var rig = me.vehicle ? me.vehicle.Rider : me.rig; if (rig && !rig.Cans) rig.Carry(g.world.phone, g.world.headphones); if (rig) { rig.Cans.gameObject.SetActive(Worn && (me.vehicle || me.rig.Skin.enabled)); rig.calling = me.vehicle || me.aiming ? 0 : Mathf.SmoothStep(0, 1, Lift); }
        }
    }
}
