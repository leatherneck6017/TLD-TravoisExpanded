
using System;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace TravoisHaul
{
    // Borrows the HUD's travois-towing icon for the CARRY entry of the travois picker.
    internal static class CarryIcon
    {
        internal const string Fallback = "ico_carry";

        private static string hudSprite;
        private static UIAtlas hudAtlas;

        // The name to put in the CARRY entry. Falls back to ico_carry until the HUD sprite can be read.
        internal static string Name
        {
            get
            {
                if (hudSprite != null) return hudSprite;
                try
                {
                    if (!InterfaceManager.TryGetPanel<Panel_HUD>(out Panel_HUD hud) || hud == null) return Fallback;
                    UISprite sprite = hud.m_Sprite_TravoisCarry;
                    if (sprite == null || string.IsNullOrEmpty(sprite.spriteName)) return Fallback;
                    hudSprite = sprite.spriteName;
                    hudAtlas = sprite.atlas;
                    Color c = sprite.color;
                    TravoisHaulMod.Debug($"HUD travois icon: sprite '{hudSprite}', atlas '{(hudAtlas != null ? hudAtlas.name : "none")}', color ({c.r:0.00}, {c.g:0.00}, {c.b:0.00}, {c.a:0.00})");
                    return hudSprite;
                }
                catch (Exception e)
                {
                    MelonLogger.Error("Couldn't read the HUD travois icon: " + e);
                    return Fallback;
                }
            }
        }

        // Called after the picker has drawn its buttons.
        internal static void Apply(Panel_ActionPicker picker)
        {
            if (picker == null || hudSprite == null) return;
            var items = picker.m_ActionPickerItemList;
            var data = picker.m_ActionPickerItemDataList;
            if (items == null || data == null) return;

            int count = Math.Min(items.Length, data.Count);
            // the atlas and color the picker's own icons use
            UIAtlas pickerAtlas = null;
            Color pickerColor = Color.white;
            for (int i = 0; i < count; i++)
            {
                ActionPickerItemData d = data[i];
                if (d == null || d.m_SpriteName == hudSprite || items[i] == null || items[i].m_Sprite == null) continue;
                pickerAtlas = items[i].m_Sprite.atlas;
                pickerColor = items[i].m_Sprite.color;
                break;
            }

            for (int i = 0; i < count; i++)
            {
                ActionPickerItem item = items[i];
                if (item == null || item.m_Sprite == null) continue;
                UISprite sprite = item.m_Sprite;
                ActionPickerItemData d = data[i];
                bool carry = d != null && d.m_LocID == "GAMEPLAY_Carry" && d.m_SpriteName == hudSprite;

                if (!carry)
                {
                    // buttons are reused, so undo what an earlier CARRY entry did to this one
                    if (pickerAtlas != null && sprite.atlas != null && hudAtlas != null && sprite.atlas.Pointer == hudAtlas.Pointer && pickerAtlas.Pointer != hudAtlas.Pointer)
                    {
                        sprite.atlas = pickerAtlas;
                        sprite.spriteName = d != null ? d.m_SpriteName : sprite.spriteName;
                    }
                    continue;
                }

                string path;
                UIAtlas current = sprite.atlas;
                if (hudAtlas == null)
                {
                    sprite.spriteName = Fallback;
                    path = "fallback to ico_carry (HUD icon has no atlas)";
                }
                else if (current != null && current.Pointer == hudAtlas.Pointer)
                {
                    path = "same atlas as the picker";
                }
                else if (hudAtlas.GetSprite(hudSprite) != null)
                {
                    sprite.atlas = hudAtlas;
                    sprite.spriteName = hudSprite;
                    path = "switched the button to the HUD atlas";
                }
                else
                {
                    sprite.spriteName = Fallback;
                    path = "fallback to ico_carry (HUD atlas doesn't have the sprite)";
                }
                sprite.color = pickerColor;
                TravoisHaulMod.Debug($"CARRY icon: {path}, color set to ({pickerColor.r:0.00}, {pickerColor.g:0.00}, {pickerColor.b:0.00}), picker atlas '{(pickerAtlas != null ? pickerAtlas.name : "unknown")}'");
            }
        }
    }
}
