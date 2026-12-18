using System;
using Il2CppTLD.BigCarry;
using MelonLoader;
using UnityEngine;

namespace TravoisExpanded
{
    // Applies MAXIMUM SLOPE ANGLE to each travois, unless Universal Tweaks is installed and owns that setting.
    internal static class SlopeAngle
    {
        internal static bool UniversalTweaksLoaded { get; private set; }

        // called once every mod has initialized, so Universal Tweaks is registered whichever order they loaded in
        internal static void CheckForUniversalTweaks()
        {
            try
            {
                foreach (MelonBase melon in MelonBase.RegisteredMelons)
                {
                    string name = melon?.Info?.Name ?? "";
                    string assembly = melon?.MelonAssembly?.Assembly?.GetName()?.Name ?? "";
                    if (IsUniversalTweaks(name) || IsUniversalTweaks(assembly))
                    {
                        UniversalTweaksLoaded = true;
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                MelonLogger.Warning("Couldn't check for Universal Tweaks: " + e.Message);
            }

            if (!UniversalTweaksLoaded) return;
            try { Settings.settings?.SetFieldVisible(nameof(HaulSettings.MaximumSlopeAngle), false); }
            catch (Exception e) { MelonLogger.Warning("Couldn't hide MAXIMUM SLOPE ANGLE: " + e.Message); }
            MelonLogger.Msg("Universal Tweaks detected, leaving the travois slope angle to it.");
        }

        private static bool IsUniversalTweaks(string s) =>
            s.Replace(" ", "").Equals("UniversalTweaks", StringComparison.OrdinalIgnoreCase);

        internal static void Apply(TravoisBigCarryItem travois)
        {
            if (UniversalTweaksLoaded || Settings.settings == null || travois == null) return;
            try
            {
                TravoisMovement movement = travois.m_TravoisMovement;
                if (movement == null) return;
                float angle = Mathf.Clamp(Settings.settings.MaximumSlopeAngle, 35, 75);
                movement.m_MaxSlopeClimbAngle = angle;
                movement.m_MaxSlopeDownhillAngle = angle;
            }
            catch (Exception e)
            {
                MelonLogger.Warning("Couldn't set the travois slope angle: " + e.Message);
            }
        }

        // travois already in the scene when the setting changes
        internal static void ApplyToAll()
        {
            if (UniversalTweaksLoaded) return;
            try
            {
                foreach (TravoisBigCarryItem t in UnityEngine.Object.FindObjectsOfType<TravoisBigCarryItem>(true))
                    Apply(t);
            }
            catch (Exception e)
            {
                MelonLogger.Warning("Couldn't set the slope angle on the travois in this scene: " + e.Message);
            }
        }
    }
}
