using System;
using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace TravoisHaul
{
    // Borrows icons the game draws elsewhere for the travois and rope anchor pickers:
    // the HUD's travois-towing icon for CARRY, and the rope icon from the deploy/take rope popup for UNTIE and TAKE ROPE.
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

        // The popup that shows while deploying or taking a rope has its own rope icon, set on its sprite.
        private static AccelTimePopup RopePopup()
        {
            if (!InterfaceManager.TryGetPanel<Panel_HUD>(out Panel_HUD hud) || hud == null) return null;
            return hud.m_AccelTimePopup;
        }

        private static readonly Borrowed Rope = new Borrowed
        {
            Label = "rope",
            Fallback = "ico_dismantle",
            SourceSprite = () =>
            {
                AccelTimePopup popup = RopePopup();
                return popup != null ? popup.m_Sprite_Action : null;
            },
            SourceName = () =>
            {
                AccelTimePopup popup = RopePopup();
                if (popup == null) return null;
                if (!string.IsNullOrEmpty(popup.m_IconNameTakingRope)) return popup.m_IconNameTakingRope;
                return popup.m_IconNameDeployingRope;
            },
        };

        internal static string CarryName => Name(Carry);
        internal static string RopeName => Name(Rope);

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
                TravoisHaulMod.Debug($"Borrowed {b.Label} icon: sprite '{name}', atlas '{(b.Atlas != null ? b.Atlas.name : "none")}', source color {color}");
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
                    else if (Rope.Sprite != null && (d.m_LocID == "TRAVOISHAUL_UNTIE" || d.m_LocID == "TRAVOISHAUL_TAKE") && d.m_SpriteName == Rope.Sprite) b = Rope;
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
                    TravoisHaulMod.Debug($"{b.Label} icon '{b.Sprite}': {path}, color set to ({pickerColor.r:0.00}, {pickerColor.g:0.00}, {pickerColor.b:0.00}), picker atlas '{(pickerAtlas != null ? pickerAtlas.name : "unknown")}', source atlas '{(b.Atlas != null ? b.Atlas.name : "none")}'");
                }
            }
        }
    }
}
