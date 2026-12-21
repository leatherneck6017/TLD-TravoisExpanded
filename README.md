# Travois Expanded

[![Total Downloads](https://img.shields.io/github/downloads/leatherneck6017/TLD-TravoisExpanded/total.svg?label=total%20downloads)](https://github.com/leatherneck6017/TLD-TravoisExpanded/releases)
[![Latest Downloads](https://img.shields.io/github/downloads/leatherneck6017/TLD-TravoisExpanded/latest/total.svg?label=latest%20downloads)](https://github.com/leatherneck6017/TLD-TravoisExpanded/releases/latest)

<img width="960" height="540" alt="Travois Expanded" src="imgs/TravoisExpanded-thumbnail.jpg" />

> **Disclaimer:** Every attempt has been made to make sure the mod handles terrain appropriately when placing the travois after a haul or lower. Terrain around rope climbs can be tricky, especially on steep slopes, so if the travois won't place on steep terrain, try raising `MAXIMUM SLOPE ANGLE` (or Universal Tweaks' slope setting if you use Universal Tweaks). If you still run into a spot where the travois lands poorly or won't place, please report the location with `DEBUG LOG` turned on.

Travois Expanded makes the travois a lot more useful. You can haul it up or lower it down a rope climb instead of taking the long way around, tow it while crouched, and repair it from your inventory when it wears down.

Hauling isn't free. You never climb with the travois on your back, but it drains your stamina the same way climbing does, and a heavier travois drains it faster.

## Features

- TIE ROPE on a dropped travois at the bottom of a rope climb. It uses a spare rope from your pack.
- Climb up as usual, then HAUL UP from the rope anchor at the top (or press the haul key). Once it's up, the rope goes back in your pack with a little wear.
- LOWER on a dropped travois at the top of a rope climb. It also needs a spare rope, which stays tied until you pick the travois up at the bottom.
- Stamina drains like it does when you're climbing the rope, scaled by how heavy the travois and everything in it is compared to what you can carry. Even an empty travois takes half of climbing effort, and one as heavy as your carry capacity takes one and a half times it. While you haul, the rope grip meter (the ring with the hand icon in the lower right) shows how much stamina you have left. You also build up fatigue like you do on the rope, and game time passes.
- Run out of stamina and the haul pauses instead of failing. Canceling pauses it too. The travois stays where it started, and RESUME picks up from where you stopped, so you only pay for the part that's left.
- While a haul is paused and you're still at the top of that rope, you're holding the weight, so stamina comes back slower than usual. Walk away, finish or untie and it's back to normal.
- Picking up or carrying a tied travois unties it and gives the rope back, and any paused progress is reset. UNTIE in the travois menu does the same.
- Tied ropes and paused hauls are saved with your game.
- Crouch towing: you can move while crouched and towing a travois. If you're crouched when you pick it up, you stand up for the pickup animation, then crouch again once you're towing. Crouched towing is slower than a normal crouch walk, 50% of it by default.
- Repair: once an empty travois is in your inventory, you can repair it with the normal inventory repair. It takes 1 cured deer hide, 1 cured maple sapling and any knife or hatchet, and you don't need a workbench.

## How to use it

Going up:

1. Drop the travois near the bottom of a deployed rope climb.
2. Open the travois menu and choose TIE ROPE.
3. Climb the rope.
4. At the top, use the rope anchor and choose HAUL UP, or press the haul key (N by default).

Going down:

1. Drop the travois near the top of a deployed rope climb.
2. Open the travois menu and choose LOWER.
3. Climb down and pick the travois up. That unties it and the rope goes back in your pack.

## Settings

Open OPTIONS > MOD SETTINGS > TRAVOIS EXPANDED. Settings are saved in `Mods/TravoisExpanded/TravoisExpanded.json`.

### Haul

- ENABLED (default on): turns the mod on or off without uninstalling it.
- HAUL KEY (default N): starts or resumes the haul at the top of a rope, and ties or lowers a travois you're standing next to. The travois menu and the rope anchor offer the same actions.
- ROPE REACH (default 5 M): how close the travois has to be to the end of the rope, and how close you have to be to the top to haul.
- STAMINA USE (default 100%): scales how much stamina hauling takes. At 100%, hauling takes half of climbing's stamina plus the travois weight as a share of your carry capacity, so a travois as heavy as you can carry costs one and a half times climbing.
- LOWERING EFFORT (default 60%): how much lowering costs compared to hauling up.
- HAUL SPEED (default 50%): how fast the travois moves compared to your rested climbing speed. Slower takes longer, so it costs more stamina.
- GAME MINUTES PER METER (default 1): how much game time passes for each meter of rope.
- PAUSED RECOVERY (default 50%): how fast stamina comes back while you're holding a paused haul at the top.
- ROPE WEAR (default 2%): how much condition the haul rope loses each time it hauls or lowers a travois all the way.

### Crouch

- ALLOW CROUCH TOWING (default on): lets you move while crouched and towing a travois. If you're crouched when you pick it up, you stand up for the pickup animation and crouch again once you're towing.
- CROUCH TOW SPEED (default 50%): how fast you move while crouched and towing a travois, as a percent of your normal crouch walking speed. You can set it from 25% to 100%.

### Repair

- ALLOW REPAIR (default on): lets you repair a travois from your inventory with 1 cured deer hide, 1 cured maple sapling and any knife or hatchet.
- REPAIR CONDITION (default 25%): how much condition one travois repair restores.
- REPAIR TIME (default 30 MIN): how many game minutes one travois repair takes.

### Terrain

- MAXIMUM SLOPE ANGLE (default 35°): the steepest slope the travois can climb, go down and land on. 35° is the game's default, and you can raise it up to 75°. Raising it can help when a travois won't land on steep terrain around a rope climb. If Universal Tweaks is installed, this setting is hidden automatically and Travois Expanded uses Universal Tweaks' slope setting instead.

### Other

- DEBUG LOG (default off): writes what the mod is doing to the MelonLoader log. Turn this on if something doesn't work, and include `MelonLoader/Latest.log` when you report it.

## Requirements

- The Long Dark (tested on v2.61)
- Tales from the Far Territory DLC (required for the travois)
- MelonLoader v0.7.2
- [ModSettings](https://github.com/DigitalzombieTLD/ModSettings)

## Installation

<details><summary>Instructions</summary>

1. Download `TravoisExpanded.dll` from the [releases page](https://github.com/leatherneck6017/TLD-TravoisExpanded/releases).
2. Drop `TravoisExpanded.dll` directly into your game's `Mods` folder (for example, `E:\SteamLibrary\steamapps\common\TheLongDark\Mods`). The mod creates its `Mods/TravoisExpanded` folder for its settings and data the first time it runs, so it looks like this:

   ```
   TheLongDark
   └── Mods
       ├── TravoisExpanded.dll
       └── TravoisExpanded
           ├── TravoisExpanded.json
           └── saves
   ```

3. Make sure ModSettings is installed too.
4. Launch the game and set your options under OPTIONS > MOD SETTINGS > TRAVOIS EXPANDED.

</details>

## Crouch towing

The game lets you crouch while you're towing a travois, but it freezes your movement while you're crouched, and picking up the travois makes you stand up. With ALLOW CROUCH TOWING on, you can move while crouched and towing. If you're crouched when you pick the travois up, you stand up for the pickup animation, the same as when you pick it up standing, and then crouch again once you're towing. That avoids the camera dipping into the ground. Crouched towing moves at the CROUCH TOW SPEED percent of your normal crouch walking speed. It's on by default, and you can turn it off in OPTIONS > MOD SETTINGS > TRAVOIS EXPANDED.

## Repairing

The game doesn't let you repair a travois. With ALLOW REPAIR on, an empty travois in your inventory can be repaired like other gear: open your inventory, select the travois and choose REPAIR. Each repair takes 1 cured deer hide, 1 cured maple sapling and any knife or hatchet, and you can do it anywhere, without a workbench. REPAIR CONDITION sets how much condition each repair restores, and REPAIR TIME sets how long it takes. When you drop the travois again, it keeps the condition you repaired.

## Good to know

- It only works on rope climbs with a rope deployed. The rope you haul with is a second one, separate from the one you climb.
- The travois has to land on a spot the game would let you drop it. If there's no room at the far end, the haul won't start and you'll see NO ROOM TO LAND THE TRAVOIS. If the landing spot doesn't work out when the haul finishes, the travois falls back to the tested spot. If that fails too, it doesn't move, stays at 99%, and shows NO ROOM TO LAND THE TRAVOIS HERE, so you can RESUME and try again.
- There's no rope drawn between you and the travois yet. It just shows up at the other end when the haul's done.
- Haul data is saved next to your saves in `Mods/TravoisExpanded/saves/`, and it's only written when the game saves. If you quit without saving, a haul you did after your last save is forgotten along with everything else.

## Credits

- Hinterland Studio for creating this amazing game
- DigitalzombieTLD for [ModSettings](https://github.com/DigitalzombieTLD/ModSettings)
- The TLD Modding Discord for feedback and guidance

## Building from Source

<details><summary>Instructions</summary>

1. Clone or open the project in Visual Studio / .NET SDK targeting `net6.0`.
2. Update `TLDPath` in `src/TravoisExpanded/TravoisExpanded.csproj` to point to your The Long Dark installation directory (currently set to `E:\SteamLibrary\steamapps\common\TheLongDark`).
3. Build the project so references from `$(TLDPath)\MelonLoader\net6\*.dll`, `$(TLDPath)\MelonLoader\Il2CppAssemblies\*.dll` and `$(TLDPath)\Mods\ModSettings.dll` resolve.
4. On a successful build, `BuildActions.targets` copies `TravoisExpanded.dll` into `Mods\` automatically.

</details>

## Issues

If you run into any, please report them on the [GitHub Issues](https://github.com/leatherneck6017/TLD-TravoisExpanded/issues) page or contact me directly on the [TLD Modding Discord](https://discord.gg/tldmodding) (@leatherneck6017).

## AI Disclaimer

AI tools were used during development for research and troubleshooting. All code was reviewed and tested in-game.

## License

This project is open source and available under the [MIT License](LICENSE.txt).
