using System;
using Il2Cpp;
using UnityEngine;

namespace TravoisOverhaul
{
    // On a rope, the stamina ring in the lower right turns into the grip meter: the same ring with the hand icon
    // (m_Sprite_ClimbCenter, Sprite_Climb) in the middle. All three center icons stay active as GameObjects; vanilla
    // picks one by alpha. Vanilla only shows the hand while the player is climbing, and hides the ring while an
    // overlay like the progress bar is up. While our haul, lowering or cancel-lowering runs, show the ring with the
    // hand icon and fill it from the stamina our drain uses. The ring is left to vanilla otherwise.
    internal static class GripMeter
    {
        private static bool showing;
        private static float savedSprintAlpha;
        private static float savedClimbAlpha;
        private static float savedSpearAlpha;
        private static bool saved;
        private static Panel_HUD lastHud;
        private static float logTimer;

        // Called after Panel_HUD.UpdateStaminaBar, so vanilla has already set this frame's state.
        internal static void AfterStaminaBarUpdate(Panel_HUD hud)
        {
            try
            {
                if (hud != null) lastHud = hud;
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
                    TravoisOverhaulMod.Debug("[TravoisOverhaul] Grip meter icons before: " + IconStates(hud));
                }

                Apply(hud, bar);
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Error("Couldn't show the grip meter: " + e);
            }
        }

        // After everything else in the frame, in case vanilla or an animation changed the icons after the stamina bar update.
        internal static void LateUpdate()
        {
            if (!showing) return;
            try
            {
                if (!Haul.Running)
                {
                    Restore(lastHud);
                    return;
                }
                Panel_HUD hud = lastHud;
                if (hud == null || hud.m_SprintBar == null) return;
                Apply(hud, hud.m_SprintBar);
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Error("Couldn't keep the grip meter shown: " + e);
            }
        }

        private static void Apply(Panel_HUD hud, UIWidget bar)
        {
            if (!bar.gameObject.activeSelf) bar.gameObject.SetActive(true);
            bar.alpha = 1f;
            hud.m_SprintFadeTimeTracker = hud.m_SprintBar_SecondsBeforeFadeOut;

            float fill = ClimbFill();
            UISprite ring = hud.m_Sprite_SprintBar;
            if (ring != null) ring.fillAmount = fill;
            // the reduction and buff parts belong to sprinting, not to the grip meter
            if (hud.m_Sprite_SprintReductionBar != null) hud.m_Sprite_SprintReductionBar.fillAmount = 0f;
            if (hud.m_Sprite_SprintBuffBar != null) hud.m_Sprite_SprintBuffBar.fillAmount = 0f;

            // the center icons are switched by alpha, not by turning their objects off
            ShowIcon(hud.m_Sprite_ClimbCenter, true);
            ShowIcon(hud.m_Sprite_SprintCenter, false);
            ShowIcon(hud.m_Sprite_SpearCenter, false);

            logTimer -= Time.unscaledDeltaTime;
            if (logTimer <= 0f)
            {
                logTimer = 2f;
                PlayerMovement pm = GameManager.GetPlayerMovementComponent();
                TravoisOverhaulMod.Debug($"[TravoisOverhaul] Grip meter '{Path(bar.transform)}' active {bar.gameObject.activeInHierarchy}, alpha {bar.alpha:0.00}, ring fill {(ring != null ? ring.fillAmount : -1f):0.00}, target {fill:0.00}, stamina {(pm != null ? pm.CurrentStamina : -1f):0.0}/{(pm != null ? pm.CurrentMaxStamina : -1f):0.0}; " + IconStates(hud));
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
            savedSprintAlpha = Alpha(hud.m_Sprite_SprintCenter);
            savedClimbAlpha = Alpha(hud.m_Sprite_ClimbCenter);
            savedSpearAlpha = Alpha(hud.m_Sprite_SpearCenter);
            saved = true;
        }

        private static void Restore(Panel_HUD hud)
        {
            showing = false;
            if (!saved || hud == null) return;
            saved = false;
            try
            {
                // put back the alphas from before; vanilla keeps updating them from here
                if (hud.m_Sprite_SprintCenter != null) hud.m_Sprite_SprintCenter.alpha = savedSprintAlpha;
                if (hud.m_Sprite_ClimbCenter != null) hud.m_Sprite_ClimbCenter.alpha = savedClimbAlpha;
                if (hud.m_Sprite_SpearCenter != null) hud.m_Sprite_SpearCenter.alpha = savedSpearAlpha;
                TravoisOverhaulMod.Debug("[TravoisOverhaul] Grip meter handed back to vanilla; " + IconStates(hud));
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Error("Couldn't restore the grip meter icons: " + e);
            }
        }

        private static void ShowIcon(UISprite s, bool show)
        {
            if (s == null) return;
            if (!s.gameObject.activeSelf) s.gameObject.SetActive(true);
            if (!s.enabled) s.enabled = true;
            float want = show ? 1f : 0f;
            if (Mathf.Abs(s.alpha - want) > 0.001f) s.alpha = want;
        }

        private static float Alpha(UISprite s) => s != null ? s.alpha : 0f;

        private static string IconStates(Panel_HUD hud)
        {
            return $"sprint center {Describe(hud.m_Sprite_SprintCenter)}, climb center {Describe(hud.m_Sprite_ClimbCenter)}, spear center {Describe(hud.m_Sprite_SpearCenter)}";
        }

        private static string Describe(UISprite s)
        {
            if (s == null) return "missing";
            Vector3 scale = s.transform.localScale;
            return $"'{s.name}' [{s.spriteName}] active {s.gameObject.activeSelf}/{s.gameObject.activeInHierarchy}, enabled {s.enabled}, alpha {s.alpha:0.00}, color a {s.color.a:0.00}, visible {s.isVisible}, depth {s.depth}, scale {scale.x:0.00}";
        }

        private static string Path(Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }
    }
}
