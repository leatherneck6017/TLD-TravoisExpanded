# Changelog

All notable changes to **Travois Haul** will be documented in this file.

## [1.0.7] - 15-Dec-26

### Changed
- Fixed the hitch the first time the travois menu opened. The rope icon is now looked up while the scene loads, and the result is saved in `Mods/TravoisHaul/rope-icon-cache.txt` so later sessions don't have to scan the atlases again.
- The haul key now defaults to N instead of H, because the game uses H to put items away. If your saved settings still have H, it's switched to N once. You can pick another key in Mod Settings.

### Added
- A paused haul can now be given up. While a haul is paused, the rope anchor at the top shows CANCEL next to RESUME. Canceling lowers the travois back down over the part already hauled, using the lowering effort and time, and if that's interrupted it still finishes the cancel. The travois ends up tied at the bottom, and HAUL UP is offered again. The rope stays on the travois until you untie it at the bottom.
- While a haul or lowering is in progress, the cancel prompt on the progress bar is centered horizontally so it no longer covers the stamina bar. It goes back to its usual spot afterward. Earlier versions moved the progress bar's console legend instead of the visible Cancel box, or moved it by the wrong amount. The mod now finds the visible Cancel box by its label. It also remembers the box after finding it the first time, so it's already centered when a haul or lowering starts or resumes instead of jumping over from the corner.
- While a haul, lowering or canceling a haul is in progress, the rope grip meter (the ring with the hand icon in the lower right) now shows how much stamina you have left, instead of the mod forcing the stamina ring to stay visible. The hand icon in the middle of the ring now shows too.
- Untying a paused lowering now says LOWERING CANCELED.
- After a travois was lowered to the bottom, the anchor at the top didn't offer HAUL UP. It now offers HAUL UP and TAKE ROPE right away, and hauling works without tying the rope again. This also applies to travois that were already lowered in an existing save.

## [1.0.6] - 15-Dec-26

### Changed
- UNTIE and TAKE ROPE no longer use the rope popup's icon, which turned out to be the hand. The mod now looks for a sprite with "rope" or "climb" in its name in the game's atlases, and uses the recycle icon if it can't find one.
- The first time a picker opens, the mod writes the sprite names it found to `Mods/TravoisHaul/sprite-candidates.txt`. To use a specific sprite, put its name in `Mods/TravoisHaul/rope-icon.txt`.

## [1.0.5] - 15-Dec-26

### Changed
- UNTIE and TAKE ROPE now use the rope icon the game shows while deploying or taking a rope, instead of the recycle icon. If that icon can't be read, they keep the old icon.

## [1.0.4] - 15-Dec-26

### Changed
- The CARRY entry in the travois menu now uses the travois icon from the HUD, drawn in the same color as the other picker icons. If that icon can't be read, it keeps the old carry icon.

## [1.0.3] - 15-Dec-26

### Fixed
- Fixed the hitches when you used the rope anchor, opened the travois menu or pressed the haul key. The mod no longer searches the whole scene for ropes and travois every time. It keeps a list for the current scene and updates it when the scene changes or a rope is deployed or taken.

## [1.0.2] - 15-Dec-26

### Fixed
- HAUL UP no longer says there's no room when there's open ground at the top. The anchor rock check was counting the whole ledge floor as the anchor, so every spot was rejected. It now only counts the anchor itself, and keeps the travois off the top of the rock by looking for spots that stand higher than the ground around them.
- Shortened the picker labels so they don't overlap: TIE ROPE, UNTIE, LOWER, HAUL UP, RESUME and TAKE ROPE.

## [1.0.1] - 15-Dec-26

### Fixed
- The travois no longer lands on the anchor rock when you haul it up. It now lands near where you step off the rope at the top, clear of the rope and anchor, and the bottom uses the same checks. If there's no room it stays put, keeps its progress and says NO ROOM TO LAND THE TRAVOIS.
- Hauling now visibly drains stamina. The stamina bar shows during the haul, and the drain follows real time and has a baseline, so an empty travois still takes effort.
- The travois menu no longer shows blank boxes. Every entry has an icon and a label, and the game's own CARRY and PICK UP entries keep theirs.

## [1.0.0] - 15-Dec-26

### Added

- First version (not released yet): tie a spare rope to a dropped travois at the bottom of a rope climb, climb up, and haul it up from the rope anchor. Or lower it from the top and pick it up at the bottom.
- Hauling drains stamina and adds fatigue like climbing the rope does, scaled by the weight of the travois and its contents.
- Running out of stamina or canceling pauses the haul. RESUME HAULING and RESUME LOWERING pick up where you stopped and only cost the part that's left.
- Stamina comes back slower while you're holding a paused haul at the top of the rope.
- Picking up or carrying a tied travois unties it, gives the rope back and resets any paused progress.
- Tied ropes and paused hauls are saved with your game.
- Settings in OPTIONS > MOD SETTINGS > TRAVOIS HAUL, saved to `Mods/TravoisHaul/TravoisHaul.json` (requires ModSettings).
