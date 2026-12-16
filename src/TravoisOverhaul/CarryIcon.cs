using System;
using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;
using System.IO;
using UnityEngine;

namespace TravoisOverhaul
{
    // Borrows icons the game draws elsewhere for the travois and rope anchor pickers:
    // the HUD's travois-towing icon for CARRY, and a rope icon found by name in the game's atlases for UNTIE and TAKE ROPE.
    internal static class BorrowedIcons
    {
        private class Borrowed
        {
            internal string Label;
            internal string Fallback;
            internal string Sprite;
            internal UIAtlas Atlas;
            internal Func<UISprite> SourceSprite;
            internal Func<string> SourceName;
            internal bool Logged;
        }

        private static readonly Borrowed Carry = new Borrowed
        {
            Label = "CARRY",
            Fallback = "ico_carry",
            SourceSprite = () =>
            {
                if (!InterfaceManager.TryGetPanel<Panel_HUD>(out Panel_HUD hud) || hud == null) return null;
                return hud.m_Sprite_TravoisCarry;
            },
            SourceName = () =>
            {
                if (!InterfaceManager.TryGetPanel<Panel_HUD>(out Panel_HUD hud) || hud == null) return null;
                UISprite s = hud.m_Sprite_TravoisCarry;
                return s != null ? s.spriteName : null;
            },
        };

        // The popup that shows while deploying or taking a rope turned out to use the hand icon, so the rope icon is
        // looked for by name instead: the HUD climb icon if it's something else, then any atlas sprite named after a rope.
        private static AccelTimePopup RopePopup()
        {
            if (!InterfaceManager.TryGetPanel<Panel_HUD>(out Panel_HUD hud) || hud == null) return null;
            return hud.m_AccelTimePopup;
        }

        private static readonly Borrowed Rope = new Borrowed
        {
            Label = "rope",
            Fallback = "ico_dismantle",
        };

        private static bool ropeResolved;   // lookup finished, found or not

        internal static string CarryName => Name(Carry);

        // Never scans. Until the lookup has run, the picker gets the fallback for that one open.
        internal static string RopeName => Rope.Sprite ?? Rope.Fallback;

        private static string ModDir => Path.Combine(MelonLoader.Utils.MelonEnvironment.ModsDirectory, "TravoisOverhaul");
        private static string CachePath => Path.Combine(ModDir, "rope-icon-cache.txt");

        private static bool LooksLikeHand(string name, string popupName, string popupDeployName) =>
            string.IsNullOrEmpty(name)
            || name.Equals("ico_climb", StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrEmpty(popupName) && name.Equals(popupName, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrEmpty(popupDeployName) && name.Equals(popupDeployName, StringComparison.OrdinalIgnoreCase));

        // Called when a gameplay scene has loaded, and again from the mod update until it finishes.
        internal static void PrepareRopeIcon()
        {
            if (ropeResolved) return;
            try
            {
                if (!InterfaceManager.TryGetPanel<Panel_HUD>(out Panel_HUD hud) || hud == null) return; // UI not ready yet
                ResolveRopeIcon();
            }
            catch (Exception e)
            {
                ropeResolved = true;
                MelonLogger.Error("Couldn't look for a rope icon: " + e);
            }
        }

        private static void ResolveRopeIcon()
        {
            ropeResolved = true;

            string popupTake = null, popupDeploy = null;
            AccelTimePopup popup = RopePopup();
            if (popup != null)
            {
                popupTake = popup.m_IconNameTakingRope;
                popupDeploy = popup.m_IconNameDeployingRope;
            }

            List<UIAtlas> known = KnownAtlases();

            // the override file wins
            string overrideLine = ReadLine(Path.Combine(ModDir, "rope-icon.txt"));
            if (overrideLine != null)
            {
                SplitEntry(overrideLine, out string wantAtlas, out string wantSprite);
                UIAtlas found = FindSprite(known, wantAtlas, wantSprite, true);
                if (found != null)
                {
                    Use(wantSprite, found, "override file rope-icon.txt");
                    return;
                }
                MelonLogger.Msg($"[TravoisOverhaul] Override '{overrideLine}' wasn't found in any atlas");
            }

            // a cached pick from an earlier session, checked in its own atlas only
            string cached = ReadLine(CachePath);
            if (cached != null)
            {
                SplitEntry(cached, out string atlasName, out string spriteName);
                UIAtlas atlas = atlasName != null ? FindAtlas(known, atlasName) : null;
                if (atlas != null && !string.IsNullOrEmpty(spriteName) && atlas.GetSprite(spriteName) != null)
                {
                    Use(spriteName, atlas, "cache");
                    return;
                }
                if (File.Exists(CachePath)) File.Delete(CachePath);
                MelonLogger.Msg($"[TravoisOverhaul] Cached rope icon '{cached}' is no longer valid, scanning again");
            }

            FullScan(known, popupTake, popupDeploy);
        }

        private static void Use(string sprite, UIAtlas atlas, string source)
        {
            Rope.Sprite = sprite;
            Rope.Atlas = atlas;
            MelonLogger.Msg($"[TravoisOverhaul] Chosen rope icon: '{sprite}' from atlas '{(atlas != null ? atlas.name : "none")}' ({source})");
        }

        private static string ReadLine(string path)
        {
            if (!File.Exists(path)) return null;
            string line = File.ReadAllText(path).Trim();
            return line.Length > 0 ? line : null;
        }

        private static void SplitEntry(string line, out string atlas, out string sprite)
        {
            atlas = null;
            sprite = line;
            int colon = line.IndexOf(':');
            if (colon > 0)
            {
                atlas = line.Substring(0, colon).Trim();
                sprite = line.Substring(colon + 1).Trim();
            }
        }

        // Atlases already referenced by the HUD and picker sprites, no scene search needed.
        private static List<UIAtlas> KnownAtlases()
        {
            var list = new List<UIAtlas>();
            if (InterfaceManager.TryGetPanel<Panel_HUD>(out Panel_HUD hud) && hud != null)
            {
                AddAtlas(list, hud.m_Sprite_TravoisCarry);
                AddAtlas(list, hud.m_Sprite_ClimbCenter);
                AddAtlas(list, hud.m_Sprite_Encumbered);
            }
            if (InterfaceManager.TryGetPanel<Panel_ActionPicker>(out Panel_ActionPicker picker) && picker != null)
            {
                AddAtlas(list, picker.m_SpriteBG);
                var items = picker.m_ActionPickerItemList;
                if (items != null)
                    for (int i = 0; i < items.Length; i++)
                        if (items[i] != null) AddAtlas(list, items[i].m_Sprite);
            }
            return list;
        }

        private static void AddAtlas(List<UIAtlas> list, UISprite sprite)
        {
            if (sprite == null || sprite.atlas == null) return;
            UIAtlas atlas = sprite.atlas;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Pointer == atlas.Pointer) return;
            list.Add(atlas);
        }

        private static UIAtlas FindAtlas(List<UIAtlas> known, string name)
        {
            for (int i = 0; i < known.Count; i++)
                if (known[i].name.Equals(name, StringComparison.OrdinalIgnoreCase)) return known[i];
            var all = Resources.FindObjectsOfTypeAll<UIAtlas>();
            if (all == null) return null;
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].name.Equals(name, StringComparison.OrdinalIgnoreCase)) return all[i];
            return null;
        }

        // Looks for a sprite by name in the known atlases, then in every atlas if allowed.
        private static UIAtlas FindSprite(List<UIAtlas> known, string atlasName, string spriteName, bool searchAll)
        {
            if (string.IsNullOrEmpty(spriteName)) return null;
            for (int i = 0; i < known.Count; i++)
            {
                if (atlasName != null && !known[i].name.Equals(atlasName, StringComparison.OrdinalIgnoreCase)) continue;
                if (known[i].GetSprite(spriteName) != null) return known[i];
            }
            if (!searchAll) return null;
            var all = Resources.FindObjectsOfTypeAll<UIAtlas>();
            if (all == null) return null;
            for (int i = 0; i < all.Length; i++)
            {
                UIAtlas atlas = all[i];
                if (atlas == null) continue;
                if (atlasName != null && !atlas.name.Equals(atlasName, StringComparison.OrdinalIgnoreCase)) continue;
                if (atlas.GetSprite(spriteName) != null) return atlas;
            }
            return null;
        }

        private static void FullScan(List<UIAtlas> known, string popupTake, string popupDeploy)
        {
            var report = new List<string>();
            string choice = null, source = null;
            UIAtlas choiceAtlas = null;
            try
            {
                report.Add($"Popup take rope icon: '{popupTake}', deploy rope icon: '{popupDeploy}' (both showed the hand)");

                string climbCenter = null;
                UIAtlas climbCenterAtlas = null;
                if (InterfaceManager.TryGetPanel<Panel_HUD>(out Panel_HUD hud) && hud != null && hud.m_Sprite_ClimbCenter != null)
                {
                    climbCenter = hud.m_Sprite_ClimbCenter.spriteName;
                    climbCenterAtlas = hud.m_Sprite_ClimbCenter.atlas;
                }
                report.Add($"HUD climb center icon: '{climbCenter}', atlas '{(climbCenterAtlas != null ? climbCenterAtlas.name : "none")}'");

                if (!LooksLikeHand(climbCenter, popupTake, popupDeploy) && climbCenterAtlas != null)
                {
                    choice = climbCenter;
                    choiceAtlas = climbCenterAtlas;
                    source = "HUD climb center icon";
                }

                string climbChoice = choice;
                UIAtlas climbChoiceAtlas = choiceAtlas;

                // the atlases the UI already uses first, every loaded atlas only if that finds nothing
                ScanAtlases(known, popupTake, popupDeploy, report, ref choice, ref choiceAtlas);
                // a hit that's only named after climbing isn't good enough, keep looking
                if (choice != null && choice.IndexOf("rope", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    choice = null;
                    choiceAtlas = null;
                }
                if (climbChoice != null)
                {
                    choice = climbChoice;
                    choiceAtlas = climbChoiceAtlas;
                }
                string where = "atlases used by the HUD and picker";
                if (choice == null)
                {
                    var all = Resources.FindObjectsOfTypeAll<UIAtlas>();
                    var rest = new List<UIAtlas>();
                    if (all != null)
                        for (int i = 0; i < all.Length; i++)
                            if (all[i] != null) rest.Add(all[i]);
                    ScanAtlases(rest, popupTake, popupDeploy, report, ref choice, ref choiceAtlas);
                    where = "all loaded atlases";
                }
                if (choice != null && climbChoice == null) source = "atlas scan of " + where;
                report.Insert(0, $"Travois Overhaul sprite candidates, scanned {where}. Names containing 'rope' or 'climb':");


                if (choice != null)
                {
                    Use(choice, choiceAtlas, source);
                    try
                    {
                        Directory.CreateDirectory(ModDir);
                        File.WriteAllText(CachePath, $"{(choiceAtlas != null ? choiceAtlas.name : "")}:{choice}");
                    }
                    catch (Exception e)
                    {
                        MelonLogger.Error("Couldn't write the rope icon cache: " + e);
                    }
                }
                string result = choice != null
                    ? $"Chosen rope icon: '{choice}' from atlas '{(choiceAtlas != null ? choiceAtlas.name : "none")}' ({source})"
                    : "No rope icon found, UNTIE and TAKE ROPE keep ico_dismantle";
                report.Add(result);
                report.Add("To pick another sprite, put its name (or atlas:sprite) in Mods/TravoisOverhaul/rope-icon.txt and restart the game.");
            }
            catch (Exception e)
            {
                report.Add("Sprite scan failed: " + e);
                MelonLogger.Error("Couldn't scan for a rope icon: " + e);
            }

            try
            {
                Directory.CreateDirectory(ModDir);
                File.WriteAllLines(Path.Combine(ModDir, "sprite-candidates.txt"), report);
            }
            catch (Exception e)
            {
                MelonLogger.Error("Couldn't write the sprite candidate list: " + e);
            }
        }

        // One pass over each atlas's sprites. Returns the best score and sets the best choice.
        private static int ScanAtlases(List<UIAtlas> atlases, string popupTake, string popupDeploy, List<string> report, ref string choice, ref UIAtlas choiceAtlas)
        {
            int bestScore = int.MinValue;
            var hits = new System.Text.StringBuilder();
            for (int i = 0; i < atlases.Count; i++)
            {
                UIAtlas atlas = atlases[i];
                if (atlas == null) continue;
                var list = atlas.spriteList;
                hits.Clear();
                if (list != null)
                {
                    for (int j = 0; j < list.Count; j++)
                    {
                        UISpriteData sd = list[j];
                        if (sd == null) continue;
                        string name = sd.name;
                        if (string.IsNullOrEmpty(name)) continue;
                        bool rope = name.IndexOf("rope", StringComparison.OrdinalIgnoreCase) >= 0;
                        bool climb = name.IndexOf("climb", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (!rope && !climb) continue;
                        if (hits.Length > 0) hits.Append(", ");
                        hits.Append(name);
                        if (LooksLikeHand(name, popupTake, popupDeploy)) continue;
                        int score = rope ? 100 : 10;
                        if (rope && climb) score += 20;
                        if (name.StartsWith("ico", StringComparison.OrdinalIgnoreCase)) score += 5;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            choice = name;
                            choiceAtlas = atlas;
                        }
                    }
                }
                report.Add($"{atlas.name}: {(hits.Length > 0 ? hits.ToString() : "(no rope or climb sprites)")}");
            }
            return bestScore;
        }

        // Falls back until the source can be read, then keeps the name.
        private static string Name(Borrowed b)
        {
            if (b.Sprite != null) return b.Sprite;
            try
            {
                string name = b.SourceName();
                if (string.IsNullOrEmpty(name)) return b.Fallback;
                UISprite source = b.SourceSprite();
                b.Sprite = name;
                b.Atlas = source != null ? source.atlas : null;
                string color = source != null ? $"({source.color.r:0.00}, {source.color.g:0.00}, {source.color.b:0.00}, {source.color.a:0.00})" : "unknown";
                TravoisOverhaulMod.Debug($"Borrowed {b.Label} icon: sprite '{name}', atlas '{(b.Atlas != null ? b.Atlas.name : "none")}', source color {color}");
                return name;
            }
            catch (Exception e)
            {
                MelonLogger.Error($"Couldn't read the {b.Label} icon: " + e);
                return b.Fallback;
            }
        }

        private static bool Same(UIAtlas a, UIAtlas b) => a != null && b != null && a.Pointer == b.Pointer;

        private static bool IsBorrowedAtlas(UIAtlas atlas) =>
            (Carry.Atlas != null && Same(atlas, Carry.Atlas)) || (Rope.Atlas != null && Same(atlas, Rope.Atlas));

        // Called after the picker has drawn its buttons.
        internal static void Apply(Panel_ActionPicker picker)
        {
            if (picker == null) return;
            var items = picker.m_ActionPickerItemList;
            var data = picker.m_ActionPickerItemDataList;
            if (items == null || data == null) return;

            int count = Math.Min(items.Length, data.Count);
            // the atlas and color the picker's own icons use
            UIAtlas pickerAtlas = null;
            Color pickerColor = Color.white;
            bool foundPicker = false;
            for (int i = 0; i < count; i++)
            {
                if (items[i] == null || items[i].m_Sprite == null) continue;
                UISprite s = items[i].m_Sprite;
                ActionPickerItemData sd = data[i];
                bool borrowedName = sd != null && ((Carry.Sprite != null && sd.m_SpriteName == Carry.Sprite) || (Rope.Sprite != null && sd.m_SpriteName == Rope.Sprite));
                if (s.atlas == null || borrowedName) continue;
                // a button left on a borrowed atlas by an earlier picker isn't a sample of the picker's own look
                if (IsBorrowedAtlas(s.atlas)) continue;
                pickerAtlas = s.atlas;
                pickerColor = s.color;
                foundPicker = true;
                break;
            }

            for (int i = 0; i < count; i++)
            {
                ActionPickerItem item = items[i];
                if (item == null || item.m_Sprite == null) continue;
                UISprite sprite = item.m_Sprite;
                ActionPickerItemData d = data[i];

                Borrowed b = null;
                if (d != null && d.m_SpriteName != null)
                {
                    if (Carry.Sprite != null && d.m_LocID == "GAMEPLAY_Carry" && d.m_SpriteName == Carry.Sprite) b = Carry;
                    else if (Rope.Sprite != null && (d.m_LocID == "TRAVOISOVERHAUL_UNTIE" || d.m_LocID == "TRAVOISOVERHAUL_TAKE") && d.m_SpriteName == Rope.Sprite) b = Rope;
                }

                if (b == null)
                {
                    // buttons are reused, so undo what an earlier borrowed icon did to this one
                    if (foundPicker && IsBorrowedAtlas(sprite.atlas) && !Same(sprite.atlas, pickerAtlas))
                    {
                        sprite.atlas = pickerAtlas;
                        sprite.spriteName = d != null ? d.m_SpriteName : sprite.spriteName;
                        sprite.color = pickerColor;
                    }
                    continue;
                }

                string path;
                if (b.Atlas == null)
                {
                    if (foundPicker) sprite.atlas = pickerAtlas;
                    sprite.spriteName = b.Fallback;
                    path = $"fallback to {b.Fallback} (source icon has no atlas)";
                }
                else if (Same(sprite.atlas, b.Atlas) && sprite.atlas.GetSprite(b.Sprite) != null)
                {
                    sprite.spriteName = b.Sprite;
                    path = "same atlas as the picker";
                }
                else if (b.Atlas.GetSprite(b.Sprite) != null)
                {
                    sprite.atlas = b.Atlas;
                    sprite.spriteName = b.Sprite;
                    path = "switched the button to the source atlas";
                }
                else if (foundPicker && pickerAtlas.GetSprite(b.Sprite) != null)
                {
                    sprite.atlas = pickerAtlas;
                    sprite.spriteName = b.Sprite;
                    path = "found the sprite in the picker atlas";
                }
                else
                {
                    if (foundPicker) sprite.atlas = pickerAtlas;
                    sprite.spriteName = b.Fallback;
                    path = $"fallback to {b.Fallback} (sprite not in the source or picker atlas)";
                }
                if (foundPicker) sprite.color = pickerColor;
                if (!b.Logged || path.StartsWith("fallback"))
                {
                    b.Logged = true;
                    TravoisOverhaulMod.Debug($"{b.Label} icon '{b.Sprite}': {path}, color set to ({pickerColor.r:0.00}, {pickerColor.g:0.00}, {pickerColor.b:0.00}), picker atlas '{(pickerAtlas != null ? pickerAtlas.name : "unknown")}', source atlas '{(b.Atlas != null ? b.Atlas.name : "none")}'");
                }
            }
        }
    }
}
