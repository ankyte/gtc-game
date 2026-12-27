using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GheeTown
{
    /// <summary>How Ghee Town talks. Every list is dealt like a pack of cards, so a line only comes back after all the others.</summary>
    public static class Slang
    {
        public const string Wasted = "FIELDING SET", Failed = "GAME BAJ GAYA", Busted = "THANE CHALO", Passed = "IZZAT++";
        public static readonly string[]
            Ouch = { "Arre bhai, dheere! Dahi nahi hai body mein!", "Abey, meri chai gir gayi!", "Ye rickshaw hai ki rollercoaster, bhidu?", "Shaanpatti mat kar, aaram se chala!", "Kamar ka kachumber kar diya!", "Speed breaker bhi dikhta nahi kya, boss?", "Tere ko license kaun diya re?" },
            Hello = { "Jaldi chal na bhidu, late ho raha hai", "Chal boss, gaadi bhaga, tension nahi leneka", "Meter se chalega na? Khaali-peeli jhol nahi", "Shortcut maar, traffic ki waat lagi hai", "Finally! Subah se haath hila raha hai main", "Chal na bhai, biryani thandi ho rahi hai" },
            Happy = { "Ekdum jhakaas! Chhutta rakh le", "Kya chalata hai re, full raapchik!", "Apun khush hua, bhidu", "Ek number driver, maa kasam!", "Bole toh, ekdum makkhan ride" },
            Knocked = { "Andha hai kya, saale?", "Abey, dekh ke chala na!", "Waat laga di meri!", "Footpath pe gaadi? Dimaag ka dahi mat kar!", "Tere baap ka road hai kya?" },
            Halt = { "Roko! Roko!", "Ruk na, bhidu!", "Ek minute, boss! Gaadi side mein le!", "Aye shaane, brake maar!" },
            Fight = { "Chal be, haath laga ke dikha!", "Meri gaadi? Aaj tera game baja dega apun!", "Bahut shaana banta hai kya?" },
            Gang = { "Galat gully mein ghusa hai tu, bhidu!", "Abey, ye apun ka area hai! Pakad saale ko!", "Hero ban raha hai kya? Fielding laga iski!", "Aaj iski waat lagayega apun!", "Khopdi todega, samjha kya?" },
            Finish = { "Khallas kar isko!", "Ekdum end tak chhodne ka nahi!", "Boss ko phone laga, matter bada hai!" },
            Khoon = { "Khoon! Khoon ho gaya!", "Bhaago re! Isne maar daala!", "Koi mama log ko phone lagao!", "Din dahaade khoon! Pakdo isko!", "Maine sab dekha hai, bolega main thane mein!" },
            Police = { "Aye! Haath upar! Zyada shaana mat ban!", "Bhaag kahan raha hai? Thane chal!", "Control, hero Ghee Town mein ghoom raha hai!", "Ruk ja, warna danda padega!", "Naka laga do, nikalna nahi chahiye!" },
            Street = {
                "Kya bolti public?", "Aaj paani nahi aaya, kal bhi nahi aayega. Tension nahi leneka.", "Apun ko sirf ek cutting mangta hai.", "Local mein aaj phir window seat ke liye lafda hua.", "Khaali-peeli time pass mat kar, bhidu.", "Baba ki tapri pe aaj bun maska bhi mil raha hai.", "Woh dekh, gaay phir se road ke beech mein baithi hai.",
                "Phatak band hai matlab dus minute gaye.", "Dabba Junction pe crowd dekha? Ghaam nikal gaya.", "Sharma ji ka Xerox phir se bandh. Setting Naka chal.", "Vote kisko dega? DJP dhol bajaata hai, DJD dal khilata hai.", "Kadak Thunder piya kya? Dimaag ki batti jal jaati hai.", "Raju bhai denting mein ustaad hai, painting mein kalakaar.", "Aaj Challan Chowk mat jaana, ped ke peeche mama log khade hai.",
                "Rikshaw wala bola No-Entry Gully se hi shortcut hai.", "Bhai, headphone nikaal, gaadi aa rahi hai peeche se!", "Baarish aayi toh Locha Pada mein boat chalegi.", "Itna tod-phod kaun karta hai re is area mein?", "Shetty ka vada pav, bole toh life set.", "Ek number bakchodi chal rahi hai aaj market mein.", "Kagaz dikha, paisa dikha, phir flyover dikha.", "Scooty pe triple seat? Mama pakdega, sun le." };
        static readonly Dictionary<string[], List<string>> packs = new();
        public static string Pick(string[] l) { if (!packs.TryGetValue(l, out var p)) packs[l] = p = new(); if (p.Count == 0) p.AddRange(l.OrderBy(_ => Random.value)); var s = p[^1]; p.RemoveAt(p.Count - 1); return s; }
    }
}
