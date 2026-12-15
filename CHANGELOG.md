# Changelog

All notable changes to **Travois Haul** will be documented in this file.

## [1.0.0] - 15-Dec-26

### Added

- First version (not released yet): tie a spare rope to a dropped travois at the bottom of a rope climb, climb up, and haul it up from the rope anchor. Or lower it from the top and pick it up at the bottom.
- Hauling drains stamina and adds fatigue like climbing the rope does, scaled by the weight of the travois and its contents.
- Running out of stamina or canceling pauses the haul. RESUME HAULING and RESUME LOWERING pick up where you stopped and only cost the part that's left.
- Stamina comes back slower while you're holding a paused haul at the top of the rope.
- Picking up or carrying a tied travois unties it, gives the rope back and resets any paused progress.
- Tied ropes and paused hauls are saved with your game.
- Settings in OPTIONS > MOD SETTINGS > TRAVOIS HAUL, saved to `Mods/TravoisHaul/TravoisHaul.json` (requires ModSettings).
