using Il2Cpp;
using Il2CppTLD.BigCarry;

namespace TravoisOverhaul
{
    // Vanilla lets you crouch while towing a travois, but TravoisMovement.ModifyMove returns no movement while
    // crouched, and BigCarrySystem.Carry stands you up when you start towing. Both checks are skipped while the
    // ALLOW CROUCH TOWING setting is on.
    internal static class CrouchTowing
    {
        private static bool inModifyMove;
        private static bool startingTravoisCarry;

        internal static bool Allowed =>
            Settings.settings != null && Settings.settings.Enabled && Settings.settings.AllowCrouchTowing;

        internal static void ModifyMovePrefix() => inModifyMove = Allowed;

        internal static void ModifyMoveFinalizer() => inModifyMove = false;

        // Makes the crouched check inside TravoisMovement.ModifyMove see the player as standing.
        internal static void PlayerIsCrouchedPostfix(ref bool __result)
        {
            if (inModifyMove) __result = false;
        }

        internal static void CarryPrefix(BigCarryItem carryItem)
        {
            startingTravoisCarry = Allowed && carryItem != null && carryItem.TryCast<TravoisBigCarryItem>() != null;
        }

        internal static void CarryFinalizer() => startingTravoisCarry = false;

        // Skips the stand-up when towing starts crouched, and reports success so the carry isn't refused.
        internal static bool EnableCrouchImmediatePrefix(bool enabled, ref bool __result)
        {
            if (!startingTravoisCarry || enabled) return true;
            __result = true;
            return false;
        }
    }
}
