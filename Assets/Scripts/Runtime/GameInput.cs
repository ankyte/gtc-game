using UnityEngine;
using UnityEngine.InputSystem;

namespace GheeTown
{
    /// <summary>What a key can do.</summary>
    public enum Act { Fwd, Back, Left, Right, Run, Jump, Dive, Use, Accept, Reload, Swap, Horn, Radio, Phone, Map, View, Duty, Cancel }

    /// <summary>Keyboard and mouse or gamepad. Bot fields let the automated playtest drive the game.</summary>
    public static class GameInput
    {
        public static bool Bot; public static Vector2 BotMove; public static bool BotSprint, BotUse, BotJump, BotBrake, BotAim, BotFire, BotHorn;
        static Keyboard K => Keyboard.current; static Gamepad G => Gamepad.current; static Mouse M => Mouse.current;
        // ---- which key does what: the player can move every one of them
        static readonly Key[] first = { Key.W, Key.S, Key.A, Key.D, Key.LeftShift, Key.Space, Key.LeftCtrl, Key.E, Key.F, Key.R, Key.Q, Key.H, Key.T, Key.P, Key.M, Key.C, Key.J, Key.X }; static Key[] keys; static Key[] Keys { get { if (keys == null) Load(); return keys; } }
        public static readonly (Act, string)[] Says = { (Act.Fwd, "Forward"), (Act.Back, "Back, brake"), (Act.Left, "Left"), (Act.Right, "Right"), (Act.Run, "Run, swim fast"), (Act.Jump, "Jump, handbrake"), (Act.Dive, "Dive"), (Act.Use, "Use, get in, talk"), (Act.Accept, "Parcel, garage, parachute"), (Act.Reload, "Reload, free car"), (Act.Swap, "Next weapon"), (Act.Horn, "Horn"), (Act.Radio, "Radio"), (Act.Phone, "Phone"), (Act.Map, "Map"), (Act.View, "Camera distance"), (Act.Duty, "Taxi shift"), (Act.Cancel, "Cancel a job") };
        public static void Load() { keys = (Key[])first.Clone(); for (int i = 0; i < keys.Length; i++) { int k = Prefs.Key((Act)i, (int)first[i]); if (k > 0 && System.Enum.IsDefined(typeof(Key), k)) keys[i] = (Key)k; } }
        public static void Restore() { keys = (Key[])first.Clone(); for (int i = 0; i < keys.Length; i++) Prefs.Key((Act)i, keys[i]); }
        /// <summary>Gives an action this key. If another action had it, the two change places.</summary>
        public static void Put(Act a, Key k) { int j = System.Array.IndexOf(Keys, k); if (j >= 0 && j != (int)a) { keys[j] = keys[(int)a]; Prefs.Key((Act)j, keys[j]); } keys[(int)a] = k; Prefs.Key(a, k); }
        public static Key KeyOf(Act a) => Keys[(int)a];
        public static string Name(Act a) { var k = Keys[(int)a]; string s = k switch { Key.LeftShift => "Shift", Key.RightShift => "Right Shift", Key.LeftCtrl => "Ctrl", Key.RightCtrl => "Right Ctrl", Key.LeftAlt => "Option", Key.RightAlt => "Right Option", Key.LeftCommand => "Cmd", Key.RightCommand => "Right Cmd", Key.Space => "Space", Key.UpArrow => "Up", Key.DownArrow => "Down", Key.LeftArrow => "Left", Key.RightArrow => "Right", _ => null }; if (s != null) return s; if (K != null && K[k] is { } c && !string.IsNullOrEmpty(c.displayName) && c.displayName.Length <= 12) return c.displayName.Length == 1 ? c.displayName.ToUpper() : c.displayName; return k.ToString(); }
        /// <summary>The key pressed this moment, whatever it is.</summary>
        public static bool Catch(out Key k) { k = Key.None; if (K == null || !K.anyKey.wasPressedThisFrame) return false; foreach (var c in K.allKeys) if (c != null && c.wasPressedThisFrame && c.keyCode is not (Key.None or Key.F1 or Key.CapsLock)) { k = c.keyCode; return true; } return false; }
        /// <summary>Puts the player's own keys into a line that names the usual ones.</summary>
        public static string Keyed(string s) { if (string.IsNullOrEmpty(s)) return s; if (s.StartsWith("Press E ")) return "Press " + Name(Act.Use) + s[7..]; if (s.Length > 3 && s[1] == ' ' && s[2] == ' ') foreach (var (c, a) in new[] { ('E', Act.Use), ('F', Act.Accept), ('J', Act.Duty) }) if (s[0] == c) return Name(a) + s[1..]; return s; }
        static bool Down(Act a) => K != null && K[Keys[(int)a]].wasPressedThisFrame; static bool Held(Act a) => K != null && K[Keys[(int)a]].isPressed; static bool latched;
        static bool Down(Key k) => K != null && K[k].wasPressedThisFrame; static bool Held(Key k) => K != null && K[k].isPressed;

        public static Vector2 Move
        {
            get
            {
                if (Bot) return BotMove; var v = Vector2.zero;
                bool ph = PhoneUp; if (Held(Act.Fwd) || !ph && Held(Key.UpArrow)) v.y++; if (Held(Act.Back) || !ph && Held(Key.DownArrow)) v.y--; if (Held(Act.Right) || Held(Key.RightArrow)) v.x++; if (Held(Act.Left) || Held(Key.LeftArrow)) v.x--;
                if (G != null) { v += G.leftStick.ReadValue(); }
                return new Vector2(Mathf.Clamp(v.x, -1, 1), Mathf.Clamp(v.y, -1, 1));
            }
        }
        /// <summary>Drive axis: pad triggers, or W and S.</summary>
        public static float Throttle { get { if (Bot) return BotMove.y; float t = 0; bool ph = PhoneUp; if (Held(Act.Fwd) || !ph && Held(Key.UpArrow)) t++; if (Held(Act.Back) || !ph && Held(Key.DownArrow)) t--; if (G != null) t += G.rightTrigger.ReadValue() - G.leftTrigger.ReadValue(); return Mathf.Clamp(t, -1, 1); } }
        public static Vector2 Look { get { if (Bot) return Vector2.zero; var v = M != null && Cursor.lockState == CursorLockMode.Locked ? M.delta.ReadValue() * .09f : Vector2.zero; if (G != null) v += G.rightStick.ReadValue() * 150 * Time.unscaledDeltaTime; return v; } }
        public static bool Sprint { get { if (Bot) return BotSprint; bool on = Held(Act.Run) || (G != null && G.leftStickButton.isPressed); if (!Prefs.Latch) return on; if (Down(Act.Run)) latched = !latched; if (Move.sqrMagnitude < .05f) latched = false; return latched; } }
        public static bool Jump { get { if (Bot) { var j = BotJump; BotJump = false; return j; } return Down(Act.Jump) || (G != null && G.buttonSouth.wasPressedThisFrame); } } public static bool JumpHeld => Bot ? BotRise : Held(Act.Jump) || (G != null && G.buttonSouth.isPressed); public static bool Dive => Bot ? BotDive : Held(Act.Dive) || (G != null && G.buttonEast.isPressed); public static bool BotDive, BotRise, BotAccept;
        public static bool Handbrake => Bot ? BotBrake : Held(Act.Jump) || (G != null && G.buttonSouth.isPressed);
        public static bool Use { get { if (Bot) { var u = BotUse; BotUse = false; return u; } return Down(Act.Use) || (G != null && G.buttonNorth.wasPressedThisFrame); } }
        public static bool Accept => Bot && BotAccept || Down(Act.Accept) || (G != null && G.buttonWest.wasPressedThisFrame);
        public static bool Cancel => Down(Act.Cancel) || (G != null && G.dpad.down.wasPressedThisFrame);
        public static bool Horn => Bot ? BotHorn : Held(Act.Horn) || (G != null && G.leftStickButton.isPressed);
        public static bool Reset => Down(Act.Reload) || (G != null && G.dpad.up.wasPressedThisFrame);
        public static bool View => Down(Act.View) || (G != null && G.rightStickButton.wasPressedThisFrame);
        public static bool Radio => Down(Act.Radio) || (G != null && G.dpad.right.wasPressedThisFrame);
        public static bool Map => Down(Act.Map) || (G != null && G.selectButton.wasPressedThisFrame);
        public static bool Pause => Down(Key.Escape) || (G != null && G.startButton.wasPressedThisFrame);
        public static bool Confirm => Down(Key.Enter) || Down(Key.Space) || (G != null && G.buttonSouth.wasPressedThisFrame);
        public static int Digit { get { for (int i = 0; i < 6; i++) if (Down(Key.Digit1 + i)) return i + 1; return 0; } }
        /// <summary>In the menus: any key at all, one step down or up, one step to the side, and back.</summary>
        public static bool Any => K != null && K.anyKey.wasPressedThisFrame || Click || G != null && (G.buttonSouth.wasPressedThisFrame || G.startButton.wasPressedThisFrame);
        public static int MenuStep => Down(Key.DownArrow) || Down(Key.S) || G != null && (G.dpad.down.wasPressedThisFrame || G.leftStick.down.wasPressedThisFrame) ? 1 : Down(Key.UpArrow) || Down(Key.W) || G != null && (G.dpad.up.wasPressedThisFrame || G.leftStick.up.wasPressedThisFrame) ? -1 : 0;
        public static int MenuSide => Down(Key.RightArrow) || Down(Key.D) || G != null && (G.dpad.right.wasPressedThisFrame || G.leftStick.right.wasPressedThisFrame) ? 1 : Down(Key.LeftArrow) || Down(Key.A) || G != null && (G.dpad.left.wasPressedThisFrame || G.leftStick.left.wasPressedThisFrame) ? -1 : 0;
        public static int MenuTab => Down(Key.E) || Down(Key.Tab) || G != null && G.rightShoulder.wasPressedThisFrame ? 1 : Down(Key.Q) || G != null && G.leftShoulder.wasPressedThisFrame ? -1 : 0; public static bool Pressing => M != null && M.leftButton.isPressed;
        public static bool Back => Down(Key.Escape) || G != null && G.buttonEast.wasPressedThisFrame;
        public static bool Click => M != null && M.leftButton.wasPressedThisFrame; public static Vector2 Pointer => M != null ? M.position.ReadValue() : Vector2.zero;
        public static bool Aim => Bot ? BotAim : (M != null && M.rightButton.isPressed) || (G != null && !Game.I.player.vehicle && G.leftTrigger.ReadValue() > .3f);
        public static bool Fire => Bot ? BotFire : (M != null && M.leftButton.isPressed && Cursor.lockState == CursorLockMode.Locked) || (G != null && (G.rightShoulder.isPressed || (!Game.I.player.vehicle && G.rightTrigger.ReadValue() > .3f)));
        public static bool Reload => Down(Act.Reload) || (G != null && G.dpad.up.wasPressedThisFrame);
        public static int Cycle => Down(Act.Swap) || (G != null && G.leftShoulder.wasPressedThisFrame) || (!Bot && !PhoneUp && Scroll < -.1f) ? 1 : !Bot && !PhoneUp && Scroll > .1f ? -1 : 0;
        /// <summary>P takes the phone out. The arrow keys or the wheel move through the songs, Enter plays or pauses.</summary>
        public static bool Phone => Down(Act.Phone); static bool PhoneUp => Game.I && Game.I.phone && Game.I.phone.open; public static int PhoneStep => Down(Key.DownArrow) || !Bot && Scroll < -.1f ? 1 : Down(Key.UpArrow) || !Bot && Scroll > .1f ? -1 : 0; public static bool PhonePick => Down(Key.Enter) || Down(Key.NumpadEnter);
        public static bool Duty => Down(Act.Duty) || (G != null && G.dpad.left.wasPressedThisFrame);
        /// <summary>+ and - on either part of the keyboard, or the shoulder triggers while the map is open.</summary>
        public static float ZoomKey { get { float k = 0; if (Held(Key.Equals) || Held(Key.NumpadPlus)) k++; if (Held(Key.Minus) || Held(Key.NumpadMinus)) k--; if (G != null && Game.I.state == GameState.Map) k += G.rightTrigger.ReadValue() - G.leftTrigger.ReadValue(); return k; } }
        public static float Scroll => M != null ? M.scroll.ReadValue().y : 0;
    }
}
