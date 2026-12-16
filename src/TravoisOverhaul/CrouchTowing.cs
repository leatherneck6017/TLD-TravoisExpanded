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
        private static float traceUntil = -1f;
        private static float nextTrace;
        private static float pickupStarted;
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
            pickupStarted = Time.unscaledTime;
            traceUntil = Time.unscaledTime + 8f;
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
                LogHeights("OnCarried, prepare state " + (travois != null ? travois.m_PrepareState.ToString() : "?"));
                // OnCarried runs from inside FinishPreparing, before the prepare state is cleared, and the pickup
                // animation keeps playing while controls are locked. Crouch only after both are done.
                recrouchPending = false;
                waitingForLerp = true;
                lerpDoneAt = -1f;
                waitStarted = Time.unscaledTime;
                traceUntil = Time.unscaledTime + 5f;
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
            Trace();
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
                    Recrouch("timed out after " + waited.ToString("0.00") + " s, prepare state " + travois.m_PrepareState + ", lock timer " + GameManager.m_LockControlsTimer.ToString("0.00"));
                    return;
                }
                if (travois.m_PrepareState != TravoisBigCarryItem.TravoisPrepareState.None) return;
                if (lerpDoneAt < 0f)
                {
                    lerpDoneAt = now;
                    LogHeights("pickup lerp done after " + waited.ToString("0.00") + " s");
                }
                if (GameManager.m_LockControlsTimer > 0f) return;
                if (now - lerpDoneAt < SettleTime) return;
                Recrouch("pickup animation done after " + waited.ToString("0.00") + " s");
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
            // Snap instead of the smooth crouch: the pickup leaves the camera spring away from its rest height,
            // and the smooth crouch carries that offset down for about a second, below the ground.
            if (player != null) player.SnapToCrouch(true, vp_FPSPlayer.UnCrouchOptions.None);
            LogHeights("after re-crouch");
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

        // Debug log of the camera height for a few seconds around a crouched pickup.
        private static void Trace()
        {
            if (traceUntil < 0f) return;
            float now = Time.unscaledTime;
            if (now > traceUntil) { traceUntil = -1f; return; }
            if (now < nextTrace) return;
            nextTrace = now + 0.1f;
            if (Settings.settings == null || !Settings.settings.Debug) return;
            try
            {
                Transform player = GameManager.GetPlayerTransform();
                vp_FPSCamera cam = GameManager.GetVpFPSCamera();
                PlayerManager pm = GameManager.GetPlayerManagerComponent();
                string state = pendingTravois != null ? pendingTravois.m_PrepareState.ToString() : "-";
                float py = player != null ? player.position.y : float.NaN;
                string camText = "no camera";
                if (cam != null)
                {
                    Vector3 w = cam.transform.position;
                    Vector3 l = cam.transform.localPosition;
                    camText = $"camera world y {w.y:0.000}, local y {l.y:0.000}, above player {w.y - py:0.000}, PositionOffset y {cam.PositionOffset.y:0.000}, m_OffsetY {cam.m_OffsetY:0.000}, spring y {cam.PositionSpring.y:0.000}";
                }
                TravoisOverhaulMod.Debug($"[TravoisOverhaul] Crouch pickup trace t {(now - pickupStarted):0.00}: crouched {(pm != null && pm.PlayerIsCrouched())}, prepare {state}, lock timer {GameManager.m_LockControlsTimer:0.00}, player y {py:0.000}, {camText}");
            }
            catch (Exception e)
            {
                traceUntil = -1f;
                MelonLoader.MelonLogger.Error("Couldn't trace the crouch pickup camera: " + e);
            }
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
