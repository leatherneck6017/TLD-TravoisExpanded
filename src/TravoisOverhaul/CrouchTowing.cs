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
        private const float RecrouchTimeout = 2f;

        private static bool inModifyMove;
        private static bool recrouchPending;   // picked up while crouched, waiting for OnCarried
        private static bool waitingForLerp;    // OnCarried ran, but the pickup lerp isn't done yet
        private static float waitStarted;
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
            LogHeights("before pickup, crouched");
        }

        internal static void CarryPostfix()
        {
            if (!recrouchPending) return;
            LogHeights("after pickup started");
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
                var state = travois != null ? travois.m_PrepareState : TravoisBigCarryItem.TravoisPrepareState.None;
                LogHeights("OnCarried, prepare state " + state);
                if (state == TravoisBigCarryItem.TravoisPrepareState.None)
                {
                    Recrouch("pickup lerp done");
                    return;
                }
                // the pickup lerp is still moving the camera, so crouch once it's finished
                recrouchPending = false;
                waitingForLerp = true;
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
                bool done = travois.m_PrepareState == TravoisBigCarryItem.TravoisPrepareState.None;
                float waited = Time.unscaledTime - waitStarted;
                if (done) Recrouch("pickup lerp done after " + waited.ToString("0.00") + " s");
                else if (waited >= RecrouchTimeout) Recrouch("timed out after " + waited.ToString("0.00") + " s, prepare state " + travois.m_PrepareState);
            }
            catch (Exception e)
            {
                CancelPending();
                MelonLoader.MelonLogger.Error("Couldn't wait for the travois pickup to finish: " + e);
            }
        }

        private static void Recrouch(string why)
        {
            CancelPending();
            if (!Allowed) return;
            LogHeights("before re-crouch (" + why + ")");
            vp_FPSPlayer player = GameManager.GetVpFPSPlayer();
            if (player != null) player.EnableCrouch(true);
            LogHeights("after re-crouch");
        }

        // If the carry never finishes (dropped, scene change), don't crouch later.
        internal static void CancelPending()
        {
            recrouchPending = false;
            waitingForLerp = false;
            pendingTravois = null;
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

        private static void LogHeights(string when)
        {
            try
            {
                Transform player = GameManager.GetPlayerTransform();
                Camera cam = GameManager.GetMainCamera();
                PlayerManager pm = GameManager.GetPlayerManagerComponent();
                float playerY = player != null ? player.position.y : float.NaN;
                float camY = cam != null ? cam.transform.position.y : float.NaN;
                TravoisOverhaulMod.Debug($"[TravoisOverhaul] Crouch towing {when}: crouched {(pm != null && pm.PlayerIsCrouched())}, player y {playerY:0.000}, camera y {camY:0.000}, camera above player {camY - playerY:0.000}");
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Error("Couldn't log the crouch towing heights: " + e);
            }
        }
    }
}
