# Ghee Town Chronicles GTC

An open-world crime and driving game built in Unity (URP), set in **Ghee Town** — a dense coastal city of forty districts surrounded by the sea. You wake up at home in Bhidu Naka with nothing but your fists: work for Mausi, Raju and Seth, buy guns, take corners from three rival gangs, drive or steal any vehicle on the road, ride local trains, skydive with a parachute, swim in the bay, run taxi shifts and parcel deliveries, and outrun the police.

---

## Download & Play (No Unity Required)

Grab the latest standalone build from **[GitHub Releases](https://github.com/ankyte/gtc-game/releases/latest)**:

- **macOS (Apple Silicon `.app`):** [GheeTownChronicles-macOS.zip](https://github.com/ankyte/gtc-game/releases/latest/download/GheeTownChronicles-macOS.zip)
  - Unzip, then remove macOS quarantine on first launch (unsigned app):
    ```bash
    xattr -cr "Ghee Town Chronicles GTC.app"
    ```
  - Double-click `Ghee Town Chronicles GTC.app` to play.
- **Windows (64-bit `.exe`):** [GheeTownChronicles-Windows.zip](https://github.com/ankyte/gtc-game/releases/latest/download/GheeTownChronicles-Windows.zip)
  - Extract the zip folder and run `Ghee Town Chronicles GTC.exe` (keep the `_Data` folder and DLLs alongside the `.exe`).
  - If Windows SmartScreen appears, click **More info → Run anyway**.

---

## Quick Start (Clone & Play in Unity)

### Requirements
- **Unity `6000.7.1f1`** (via [Unity Hub](https://unity.com/download))

### Run in the Unity Editor
1. Clone this repository:
   ```bash
   git clone https://github.com/ankyte/gtc-game.git
   ```
2. Open **Unity Hub** → **Add** → **Add project from disk** → select the cloned `gtc-game` folder.
3. Open the project in Unity `6000.7.1f1` (first import will populate `Library/` automatically).
4. Open the scene `Assets/Scenes/GheeTown.unity`.
5. Press **Play** in the Unity Editor!

### Build a macOS App (CLI)
From the repository root on macOS (with Unity `6000.7.1f1` installed in Unity Hub):
```bash
./build.sh
open "Builds/Ghee Town Chronicles GTC.app"
```
You can also build from inside the Unity Editor via **Ghee Town → Build Mac App** (or Unity's standard **File → Build Profiles** for Windows/macOS/Linux).

### Adding Radio & Phone Music (Optional)
Copyrighted songs are intentionally excluded from this repository. To add your own music to the car radio, home stereo, and phone headphones:
- Drop `.ogg`, `.mp3`, or `.wav` files into `Assets/Resources/Audio/Radio/` named `Title - Artist.ogg`.
- Files in that folder are gitignored automatically.

---

## Controls

Press any key on the start screen, then choose **Continue** or **New game** with the arrow keys + Enter, or the mouse. Settings (sound, picture, mouse, gameplay) and Controls (every key is rebindable) are available on the home screen and pause menu.

| Key | Action |
| --- | --- |
| W A S D, mouse | Move or drive, look around |
| Shift / Space | Run / jump, or handbrake in a vehicle |
| Right mouse / left mouse | Aim / shoot, punch or swing |
| Ctrl | Dive while swimming |
| R | Reload, or unstick/flip vehicle back onto the road |
| Q, mouse wheel, 1 to 6 | Change weapon |
| E | Talk, use doors, buy guns, see a doctor, sleep, enter/exit vehicles, stop & hijack a moving vehicle |
| F | Take a parcel, open/close Raju's Garage, deploy parachute in mid-air |
| J | Start or end a taxi shift (in an auto-rickshaw or car) |
| H | Horn (traffic and pedestrians ahead make way) |
| T | Radio: next song or off |
| P | Phone (choose songs for headphones) |
| C / M | Camera distance / full city map (scroll to zoom, drag to pan, click for waypoint) |
| + / - | Zoom map or minimap |
| X | Cancel active job or mission |
| Esc | Pause menu & controls |

---

## Gameplay Highlights

- **Missions:** Eight story missions in sequence, starting with Mausi at Baba's Tapri.
- **Weapons:** Earn a cricket bat in mission one; visit **Bhangaar & Sons** west of your house for the bat, pistol, SMG, shotgun, rifle, and bulletproof vest. Pistol and SMG also fire from vehicles.
- **Vehicles & Driving:** Cars, taxis, auto-rickshaws, scooters, motorbikes, trucks, buses, and police jeeps with tyre grip simulation, suspension, handbrake drifts, dents, smoke, and fire.
- **Police & Wanted System:** 1 to 5 stars based on crimes and witnesses. Break line of sight until stars fade, or pay a fine at Maamu Naka Thana.
- **Gang Turf:** Take corners from Kaala Naag, Tin Patti Gang, and Rocket Boys across two waves to earn ₹300 every morning per corner held.
- **Street Life & City:** Living pedestrian activities, monsoon weather, full day/night cycle with filmic look, local trains with crossing gates at Dabba Junction, sea swimming, rooftop parachuting with thermals, street animals, taxi shifts, and parcel runs.

---

## Repository Layout

```text
gtc-game/
├── Assets/
│   ├── Branding/           # App icon
│   ├── Hero/               # Full-rig protagonist, backpack, parachute meshes & textures
│   ├── Resources/
│   │   ├── Audio/          # SFX, foley, ambience, engine loops (Radio/ left empty for user songs)
│   │   ├── Branding/       # Title logo
│   │   ├── Hero.asset      # Protagonist asset table
│   │   ├── HeroMoves.bytes # Full-body animation clips
│   │   ├── Moves.bytes     # NPC animation clips
│   │   └── NpcLooks.json   # Pedestrian wardrobe & appearance definitions
│   ├── Scenes/
│   │   └── GheeTown.unity  # Main playable city scene
│   ├── Scripts/
│   │   ├── Editor/         # World/hero/street/LOD/model/poster bakers & build tools
│   │   └── Runtime/        # All gameplay, AI, traffic, physics, audio, UI, and test scripts
│   ├── Settings/           # URP pipeline & quality settings
│   ├── Shaders/            # Custom HLSL/URP shaders (World, Street, Sky, Sea, Rain, Neon, Shafts, Dust)
│   ├── Textures/           # Environment posters, neon signs, vehicle plates
│   └── World/
│       ├── Materials/      # City, vehicle, character, and street materials
│       ├── Meshes/         # Chunked baked world & LOD mesh assets
│       ├── Streets/        # Surface textures & street distance map
│       ├── Textures/       # City atlas, minimap, and model textures
│       └── WorldData.asset # Road graph, districts, POIs, and world index
├── Branding/               # Source branding artwork
├── Map/                    # Procedural Blender map-generation scripts & OSM layout data
├── Packages/               # Unity Package Manager manifest & lockfile
├── ProjectSettings/        # Unity project settings (URP, Input System, layers, build scenes)
├── Tools/                  # Asset conversion, animation export, audio slicing, and branding tools
├── build.sh                # macOS CLI build & bake helper
└── playtest.sh             # Automated scripted playtest runner
```

---

## Code Map (`Assets/Scripts/Runtime`)

| Area | Files |
| --- | --- |
| Core game loop, settings, input | `Game.cs`, `Prefs.cs`, `GameInput.cs`, `Menu.cs`, `Home.cs` |
| World rendering & batching | `WorldData.cs`, `WorldRenderer.cs`, `CityBatch.cs`, `RoadGraph.cs` |
| Player & character animation | `Player.cs`, `HeroBody.cs`, `HeroArms.cs`, `HumanRig.cs`, `Moves.cs`, `Gait.cs` |
| Vehicles & physics | `Vehicle.cs`, `Tyres.cs`, `Handling.cs`, `Doors.cs`, `AutoWheel.cs`, `Solid.cs` |
| NPCs, traffic & street life | `Traffic.cs`, `Crowd.cs`, `StreetLife.cs`, `NpcLooks.cs`, `NpcArms.cs`, `Animals.cs`, `Rail.cs` |
| Missions, jobs & combat | `Story.cs`, `Jobs.cs`, `Places.cs`, `Weapons.cs`, `Fighter.cs`, `Wanted.cs`, `Slang.cs` |
| Visuals, weather, sea & skydiving | `DayNight.cs`, `Cinema.cs`, `Bazaar.cs`, `Sea.cs`, `Glide.cs` |
| Audio & UI | `Sounds.cs`, `Synth.cs`, `Phone.cs`, `Hud.cs`, `HudExtra.cs` |

---

## Automated Playtests

After building the macOS app with `./build.sh`, you can run the scripted test suite:
```bash
./playtest.sh
# Or run individual parts:
./playtest.sh core
./playtest.sh keys
```

---

## Credits & Licensing Notes

- Street layout data © OpenStreetMap contributors, under the Open Database License (ODbL). Houses, shop names, and most building heights are invented.
- Ground photo scans and tree models from Poly Haven and foley recordings from freesound.org are CC0 (public domain).
- Copyrighted radio songs have been excluded from this repository.
