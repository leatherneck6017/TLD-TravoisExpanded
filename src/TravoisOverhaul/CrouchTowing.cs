using System;
using Il2Cpp;
using Il2CppTLD.BigCarry;
using UnityEngine;

namespace TravoisOverhaul
{
    // Vanilla lets you crouch while towing a travois, but TravoisMovement.ModifyMove returns no movement while
    // crouched, and BigCarrySystem.Carry stands you up when you start towing. The pickup lerp moves the camera
    // between positions recorded for a standing pickup, so the stand-up is kept and the crouch is restored once
    // the pickup lerp is done and the travois is carried.
    internal static class CrouchTowing
    {
        private const float RecrouchTimeout = 8f;
        private const float SettleTime = 0.25f;

        private static bool inModifyMove;
        private static bool recrouchPending;   // picked up while crouched, waiting for OnCarried
        private static bool waitingForLerp;    // OnCarried ran, but the pickup lerp isn't done yet
        private static float waitStarted;
        private static float lerpDoneAt = -1f;
        private static TravoisBigCarryItem pendingTravois;

        internal static bool Allowed =>
            Settings.settings != null && Settings.settings.Enabled && Settings.settings.AllowCrouchTowing;

        internal static void ModifyMovePrefix() => inModifyMove = Allowed;

        internal static void ModifyMoveFinalizer() => inModifyMove = false;

        // Makes the crouched check inside TravoisMovement.ModifyMove see the player as standing.
        internal static void PlayerIsCrouchedPostfix(ref bool __result)
        {
            if (inModifyMove) __result = false;
        }

        // Called before BigCarrySystem.Carry, which stands a crouched player up for the pickup.
        internal static void CarryPrefix(BigCarryItem carryItem)
        {
            CancelPending();
            if (!Allowed || carryItem == null) return;
            TravoisBigCarryItem travois = carryItem.TryCast<TravoisBigCarryItem>();
            if (travois == null) return;
            PlayerManager pm = GameManager.GetPlayerManagerComponent();
            if (pm == null || !pm.PlayerIsCrouched()) return;
            recrouchPending = true;
            pendingTravois = travois;
        }

        internal static void CarryPostfix()
        {
            if (!recrouchPending) return;
            // if standing up was refused (low ceiling), the pickup doesn't start and nothing gets carried
            PlayerManager pm = GameManager.GetPlayerManagerComponent();
            if (pm != null && pm.PlayerIsCrouched()) CancelPending();
        }

        internal static void OnCarriedPostfix(TravoisBigCarryItem travois, bool restoringCarry)
        {
            if (!recrouchPending) return;
            if (pendingTravois != null && travois != null && pendingTravois.Pointer != travois.Pointer) return;
            if (restoringCarry || !Allowed)
            {
                CancelPending();
                return;
            }
            try
            {
                // OnCarried runs from inside FinishPreparing, before the prepare state is cleared, and the pickup
                // animation keeps playing while controls are locked. Crouch only after both are done.
                recrouchPending = false;
                waitingForLerp = true;
                lerpDoneAt = -1f;
                waitStarted = Time.unscaledTime;
            }
            catch (Exception e)
            {
                CancelPending();
                MelonLoader.MelonLogger.Error("Couldn't check the travois pickup state: " + e);
            }
        }

        // Called from the mod's OnLateUpdate.
        internal static void LateUpdate()
        {
            if (!waitingForLerp) return;
            try
            {
                TravoisBigCarryItem travois = pendingTravois;
                if (travois == null)
                {
                    CancelPending();
                    return;
                }
                float now = Time.unscaledTime;
                float waited = now - waitStarted;
                if (waited >= RecrouchTimeout)
                {
                    Recrouch();
                    return;
                }
                if (travois.m_PrepareState != TravoisBigCarryItem.TravoisPrepareState.None) return;
                if (lerpDoneAt < 0f) lerpDoneAt = now;
                if (GameManager.m_LockControlsTimer > 0f) return;
                if (now - lerpDoneAt < SettleTime) return;
                Recrouch();
            }
            catch (Exception e)
            {
                CancelPending();
                MelonLoader.MelonLogger.Error("Couldn't wait for the travois pickup to finish: " + e);
            }
        }

        private static void Recrouch()
        {
            CancelPending();
            if (!Allowed) return;
            vp_FPSPlayer player = GameManager.GetVpFPSPlayer();
            // Snap instead of the smooth crouch: the pickup leaves the camera spring away from its rest height,
            // and the smooth crouch carries that offset down for about a second, below the ground.
            if (player != null) player.SnapToCrouch(true, vp_FPSPlayer.UnCrouchOptions.None);
        }

        // If the carry never finishes (dropped, scene change), don't crouch later.
        internal static void CancelPending()
        {
            recrouchPending = false;
            waitingForLerp = false;
            pendingTravois = null;
            lerpDoneAt = -1f;
        }

        // GetMovementSpeedModifier is the travois speed multiplier applied to movement, crouched or not.
        // Replacing it with the slider value makes crouched towing that percent of normal crouch walking speed,
        // instead of that percent of the already slower towing speed.
        internal static void SpeedModifierPostfix(ref float __result)
        {
            if (!Allowed) return;
            try
            {
                PlayerManager pm = GameManager.GetPlayerManagerComponent();
                if (pm == null || !pm.PlayerIsCrouched()) return;
                float vanilla = __result;
                __result = Mathf.Clamp(Settings.settings.CrouchTowSpeed, 25, 100) / 100f;
                LogSpeed(vanilla, __result);
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Error("Couldn't apply the crouch tow speed: " + e);
            }
        }

        private static float lastSpeedLog = -10f;

        private static void LogSpeed(float vanilla, float applied)
        {
            if (Settings.settings == null || !Settings.settings.Debug) return;
            if (Time.unscaledTime - lastSpeedLog < 2f) return;
            lastSpeedLog = Time.unscaledTime;
            TravoisOverhaulMod.Debug($"[TravoisOverhaul] Crouch tow speed: vanilla travois modifier {vanilla:0.000}, replaced with {applied:0.000} of crouch walk speed");
        }
    }
}
