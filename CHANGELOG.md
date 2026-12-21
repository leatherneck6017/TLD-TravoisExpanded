# Changelog

All notable changes to **Travois Expanded** will be documented in this file.

## [0.9.0] - 21-Dec-26

- First release. Tie a spare rope to a dropped travois at the bottom of a rope climb, climb up, and haul it up from the rope anchor. You can also lower a travois from the top and pick it up at the bottom.
- Hauling and lowering drain stamina and add fatigue like climbing the rope does, and a heavier travois takes more effort. The rope grip meter shows how much stamina you have left while you work.
- Run out of stamina or cancel and the haul pauses. RESUME picks up where you stopped. If a haul up is paused, CANCEL at the top lowers the travois back down and leaves the rope tied.
- The travois only lands on a spot the game would let you drop it. If there's no room at the far end, the haul won't start. If the landing spot doesn't work out when the haul finishes, the travois falls back to the tested spot. If that fails too, it doesn't move, stays at 99%, and shows NO ROOM TO LAND THE TRAVOIS HERE.
- Tied ropes and paused hauls are saved with your game.
- You can now move while crouched and towing a travois. If you're crouched when you pick it up, you stand up for the pickup animation, then crouch again once you're towing. You can turn this off with ALLOW CROUCH TOWING in Mod Settings.
- Crouched towing moves at the CROUCH TOW SPEED percent of your normal crouch walking speed. It defaults to 50%, and you can set it from 25% to 100%.
- You can now repair a travois from your inventory with the normal repair option. Each repair takes 1 cured deer hide, 1 cured maple sapling and any knife or hatchet, and you don't need a workbench. ALLOW REPAIR turns it off, and REPAIR CONDITION and REPAIR TIME change how much it restores and how long it takes.
- Added MAXIMUM SLOPE ANGLE under Terrain (default 35°). It sets the steepest slope the travois can climb, go down and land on, and you can raise it up to 75° to help when a travois won't land on steep terrain around a rope climb. If Universal Tweaks is installed, this setting is hidden and Travois Expanded uses Universal Tweaks' slope setting instead.
- Settings are in OPTIONS > MOD SETTINGS > TRAVOIS EXPANDED. The haul key defaults to N.
