using System;
using Il2Cpp;
using UnityEngine;

namespace TravoisHaul
{
    // On a rope, the stamina ring in the lower right turns into the grip meter: the same ring with the hand icon
    // (m_Sprite_ClimbCenter) in the middle. Vanilla only does that while the player is climbing, and hides the ring
    // while an overlay like the progress bar is up. While our haul, lowering or cancel-lowering runs, show the ring
    // with the hand icon and fill it from the stamina our drain uses. The ring is left to vanilla otherwise.
    internal static class GripMeter
    {
        private static bool showing;
        private static bool savedSprintCenter;
        private static bool savedClimbCenter;
        private static bool savedSpearCenter;
        private static bool saved;
        private static float logTimer;

        // Called after Panel_HUD.UpdateStaminaBar, so vanilla has already set this frame's state.
        internal static void AfterStaminaBarUpdate(Panel_HUD hud)
        {
            try
            {
                if (!Haul.Running)
                {
                    if (showing) Restore(hud);
                    return;
                }
                if (hud == null) return;

                UIWidget bar = hud.m_SprintBar;
                if (bar == null) return;
                if (!showing)
                {
                    showing = true;
                    logTimer = 0f;
                    SaveIcons(hud);
                    LogIcons(hud, "before");
                }

                if (!bar.gameObject.activeSelf) bar.gameObject.SetActive(true);
                bar.alpha = 1f;
                hud.m_SprintFadeTimeTracker = hud.m_SprintBar_SecondsBeforeFadeOut;

                float fill = ClimbFill();
                UISprite ring = hud.m_Sprite_SprintBar;
                if (ring != null) ring.fillAmount = fill;
                // the reduction and buff parts belong to sprinting, not to the grip meter
                if (hud.m_Sprite_SprintReductionBar != null) hud.m_Sprite_SprintReductionBar.fillAmount = 0f;
                if (hud.m_Sprite_SprintBuffBar != null) hud.m_Sprite_SprintBuffBar.fillAmount = 0f;

                SetActive(hud.m_Sprite_SprintCenter, false);
                SetActive(hud.m_Sprite_SpearCenter, false);
                SetActive(hud.m_Sprite_ClimbCenter, true);

                logTimer -= Time.unscaledDeltaTime;
                if (logTimer <= 0f)
                {
                    logTimer = 2f;
                    PlayerMovement pm = GameManager.GetPlayerMovementComponent();
                    TravoisHaulMod.Debug($"[TravoisHaul] Grip meter '{Path(bar.transform)}' active {bar.gameObject.activeInHierarchy}, alpha {bar.alpha:0.00}, ring fill {(ring != null ? ring.fillAmount : -1f):0.00}, target {fill:0.00}, stamina {(pm != null ? pm.CurrentStamina : -1f):0.0}/{(pm != null ? pm.CurrentMaxStamina : -1f):0.0}; " + IconStates(hud));
                }
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Error("Couldn't show the grip meter: " + e);
            }
        }

        // Same as vanilla's climbing branch of UpdateStaminaBar: stamina over max plus the max stamina modifier.
        private static float ClimbFill()
        {
            PlayerMovement pm = GameManager.GetPlayerMovementComponent();
            if (pm == null) return 0f;
            float max = pm.CurrentMaxStamina + pm.GetMaxSprintStaminaModifier();
            if (max <= 0.01f) return 0f;
            return Mathf.Clamp01(pm.CurrentStamina / max);
        }

        private static void SaveIcons(Panel_HUD hud)
        {
            savedSprintCenter = IsActive(hud.m_Sprite_SprintCenter);
            savedClimbCenter = IsActive(hud.m_Sprite_ClimbCenter);
            savedSpearCenter = IsActive(hud.m_Sprite_SpearCenter);
            saved = true;
        }

        private static void Restore(Panel_HUD hud)
        {
            showing = false;
            if (!saved || hud == null) return;
            saved = false;
            try
            {
                SetActive(hud.m_Sprite_SprintCenter, savedSprintCenter);
                SetActive(hud.m_Sprite_ClimbCenter, savedClimbCenter);
                SetActive(hud.m_Sprite_SpearCenter, savedSpearCenter);
                TravoisHaulMod.Debug("[TravoisHaul] Grip meter handed back to vanilla; " + IconStates(hud));
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Error("Couldn't restore the grip meter icons: " + e);
            }
        }

        private static void LogIcons(Panel_HUD hud, string when)
        {
            TravoisHaulMod.Debug($"[TravoisHaul] Grip meter icons {when}: " + IconStates(hud));
        }

        private static string IconStates(Panel_HUD hud)
        {
            return $"sprint center {Describe(hud.m_Sprite_SprintCenter)}, climb center {Describe(hud.m_Sprite_ClimbCenter)}, spear center {Describe(hud.m_Sprite_SpearCenter)}";
        }

        private static string Describe(UISprite s)
        {
            if (s == null) return "missing";
            return $"'{Path(s.transform)}' [{s.spriteName}] active {s.gameObject.activeSelf}";
        }

        private static bool IsActive(UISprite s) => s != null && s.gameObject.activeSelf;

        private static void SetActive(UISprite s, bool active)
        {
            if (s != null && s.gameObject.activeSelf != active) s.gameObject.SetActive(active);
        }

        private static string Path(Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }
    }
}
