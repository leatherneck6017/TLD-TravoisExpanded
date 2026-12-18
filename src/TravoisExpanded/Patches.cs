using System;
using HarmonyLib;
using Il2Cpp;
using Il2CppTLD.Gear;
using Il2CppTLD.BigCarry;
using MelonLoader;

namespace TravoisExpanded
{
    internal static class Patches
    {
        // Adds the haul actions to the travois menu (the same one that offers CARRY and PICK UP).
        [HarmonyPatch(typeof(TravoisBigCarryItem), nameof(TravoisBigCarryItem.BuildActionPickerData))]
        private static class TravoisMenu
        {
            private static void Postfix(TravoisBigCarryItem __instance)
            {
                try
                {
                    var data = __instance.m_ActionPickerData;
                    if (data == null) return;
                    var choices = Haul.ForTravois(__instance);
                    if (choices.Count == 0) return;

                    // The game runs a lone entry straight away and only opens the picker for two or more, so its
                    // CARRY and PICK UP entries were never drawn and are built with an empty icon and label.
                    // Now that the picker will open, give them the real ones.
                    for (int i = 0; i < data.Count; i++)
                    {
                        ActionPickerItemData item = data[i];
                        if (item == null || !string.IsNullOrEmpty(item.m_LocID)) continue;
                        if (__instance.m_CarryPickerData != null && item.Pointer == __instance.m_CarryPickerData.Pointer)
                        {
                            item.m_SpriteName = BorrowedIcons.CarryName;
                            item.m_LocID = "GAMEPLAY_Carry";
                        }
                        else if (__instance.m_PickupPickerData != null && item.Pointer == __instance.m_PickupPickerData.Pointer)
                        {
                            item.m_SpriteName = Haul.RopeIcon;
                            item.m_LocID = "GAMEPLAY_PickUp";
                        }
                    }

                    foreach (Haul.Choice c in choices)
                    {
                        Action run = c.Run;
                        data.Add(new ActionPickerItemData(c.Icon, c.Key, run));
                    }
                }
                catch (Exception e)
                {
                    MelonLogger.Error("Couldn't add the haul actions to the travois menu: " + e);
                }
            }
        }

        // At the top, the rope anchor offers the haul alongside TAKE ROPE when a travois is tied below.
        [HarmonyPatch(typeof(RopeAnchorPoint), nameof(RopeAnchorPoint.PerformInteraction))]
        private static class AnchorMenu
        {
            internal static bool passThrough;

            private static bool Prefix(RopeAnchorPoint __instance)
            {
                if (passThrough || !TravoisExpandedMod.Enabled) return true;
                // some anchors show Deploy even though their rope is there, so the flag alone doesn't decide
                bool deployed = __instance.m_RopeDeployed && __instance.m_Rope != null;
                try
                {
                    RopeClimb climb = deployed ? Ropes.ForAnchor(__instance) : Ropes.NearAnchorTop(__instance);
                    Haul.Choice haul = Haul.ForRopeTop(climb);
                    if (haul == null) return true;
                    if (!deployed)
                        TravoisExpandedMod.Debug($"Anchor {__instance.name} is flagged as having no rope, using {climb.Rope.name} for the haul");
                    Haul.Choice cancel = Haul.CancelForRopeTop(climb);

                    var picker = InterfaceManager.GetPanel<Panel_ActionPicker>();
                    if (picker == null) return true;
                    RopeAnchorPoint anchor = __instance;
                    Action run = haul.Run;
                    Action take = () =>
                    {
                        passThrough = true;
                        try { anchor.PerformInteraction(); }
                        finally { passThrough = false; }
                    };
                    var items = new Il2CppSystem.Collections.Generic.List<ActionPickerItemData>();
                    items.Add(new ActionPickerItemData(haul.Icon, haul.Key, run));
                    if (cancel != null)
                    {
                        Action cancelRun = cancel.Run;
                        items.Add(new ActionPickerItemData(cancel.Icon, cancel.Key, cancelRun));
                    }
                    // taking goes through the game, which would deploy a rope here instead when it thinks none is deployed
                    if (deployed)
                        items.Add(new ActionPickerItemData(BorrowedIcons.RopeName, "TRAVOISEXPANDED_TAKE", take));
                    picker.ShowActionPicker(__instance.gameObject, items.Cast<Il2CppSystem.Collections.Generic.IEnumerable<ActionPickerItemData>>());
                    return false;
                }
                catch (Exception e)
                {
                    MelonLogger.Error("Couldn't show the haul action at the rope anchor: " + e);
                    return true;
                }
            }
        }

        // NGUI anchors and the legend update in LateUpdate, so center the cancel prompt again after that.
        [HarmonyPatch(typeof(ButtonLegend), "LateUpdate")]
        private static class LegendLateUpdate
        {
            private static void Postfix()
            {
                if (Haul.Running || CancelLegend.HasPendingRestore) CancelLegend.LateUpdate();
            }
        }

        // Keep the travois list up to date without searching the scene.
        [HarmonyPatch(typeof(TravoisBigCarryItem), "Start")]
        private static class TravoisStarted
        {
            private static void Postfix(TravoisBigCarryItem __instance)
            {
                Haul.RegisterTravois(__instance);
                SlopeAngle.Apply(__instance);
            }
        }

        // Loaded, picked up and dropped travois get the slope angle again, in case anything put the old values back.
        [HarmonyPatch(typeof(TravoisBigCarryItem), nameof(TravoisBigCarryItem.DeserializePostSceneLoad))]
        private static class TravoisLoaded
        {
            private static void Postfix(TravoisBigCarryItem __instance) => SlopeAngle.Apply(__instance);
        }

        [HarmonyPatch(typeof(TravoisBigCarryItem), nameof(TravoisBigCarryItem.OnCarried))]
        private static class TravoisCarried
        {
            private static void Postfix(TravoisBigCarryItem __instance) => SlopeAngle.Apply(__instance);
        }

        [HarmonyPatch(typeof(TravoisBigCarryItem), nameof(TravoisBigCarryItem.OnDropped))]
        private static class TravoisDropped
        {
            private static void Postfix(TravoisBigCarryItem __instance) => SlopeAngle.Apply(__instance);
        }

        [HarmonyPatch(typeof(TravoisBigCarryItem), "OnDestroy")]
        private static class TravoisDestroyed
        {
            private static void Prefix(TravoisBigCarryItem __instance) => Haul.ForgetTravois(__instance);
        }

        // The CARRY entry borrows the HUD's travois icon, which may live in another atlas or be tinted orange.
        [HarmonyPatch(typeof(Panel_ActionPicker), "EnableWithCurrentList")]
        private static class PickerIcons
        {
            private static void Postfix(Panel_ActionPicker __instance)
            {
                try { BorrowedIcons.Apply(__instance); }
                catch (Exception e) { MelonLogger.Error("Couldn't set the CARRY icon: " + e); }
            }
        }

        // The picker looks its labels up by key, so the mod's own keys have to answer here.
        [HarmonyPatch(typeof(Localization), nameof(Localization.Get), new[] { typeof(string) })]
        private static class OwnText
        {
            private static void Postfix(string key, ref string __result)
            {
                if (key != null && key.StartsWith("TRAVOISEXPANDED_") && Haul.Text.TryGetValue(key, out string text))
                    __result = text;
            }
        }

        // Vanilla hides the stamina ring whenever an overlay like the progress bar is up. While hauling, show it as the
        // rope grip meter instead.
        [HarmonyPatch(typeof(Panel_HUD), "UpdateStaminaBar")]
        private static class ShowGripMeterWhileHauling
        {
            private static void Postfix(Panel_HUD __instance)
            {
                GripMeter.AfterStaminaBarUpdate(__instance);
            }
        }

        // Carrying a tied travois unties it and gives the rope back.
        [HarmonyPatch(typeof(TravoisBigCarryItem), nameof(TravoisBigCarryItem.OnCarried))]
        private static class UntieOnCarry
        {
            private static void Postfix(TravoisBigCarryItem __instance, bool restoringCarry)
            {
                if (restoringCarry) return;
                try { Haul.Untie(__instance.GUID); }
                catch (Exception e) { MelonLogger.Error("Couldn't untie the haul rope: " + e); }
            }
        }

        // So does picking an empty one up into the pack.
        [HarmonyPatch(typeof(TravoisBigCarryItem), "PickupCallback")]
        private static class UntieOnPickup
        {
            private static void Prefix(TravoisBigCarryItem __instance)
            {
                try { Haul.Untie(__instance.GUID); }
                catch (Exception e) { MelonLogger.Error("Couldn't untie the haul rope: " + e); }
            }
        }

        // Stamina recovery lives in PlayerMovement.Update (it calls AddSprintStamina with the per-hour rate).
        // While the player is holding a paused haul, part of whatever it added is taken back.
        [HarmonyPatch(typeof(PlayerMovement), "Update")]
        private static class SlowRecovery
        {
            private static void Prefix(PlayerMovement __instance, out float __state)
            {
                __state = TravoisExpandedMod.HoldingPausedHaul ? __instance.CurrentStamina : -1f;
            }

            private static void Postfix(PlayerMovement __instance, float __state)
            {
                if (__state < 0f) return;
                float gained = __instance.CurrentStamina - __state;
                if (gained <= 0f) return;
                float keep = Settings.settings.PausedRecovery / 100f;
                __instance.AddSprintStamina(-gained * (1f - keep));
            }
        }

        // Haul data rides along with the game's own saves.
        [HarmonyPatch(typeof(SaveGameSystem), "SaveGlobalData")]
        private static class SaveData
        {
            private static void Postfix()
            {
                try { HaulState.Save(SaveGameSystem.GetCurrentSaveName()); }
                catch (Exception e) { MelonLogger.Error("Couldn't save the haul data: " + e); }
            }
        }

        [HarmonyPatch(typeof(SaveGameSystem), "RestoreGlobalData")]
        private static class LoadData
        {
            private static void Postfix(string name)
            {
                try { HaulState.Load(name); }
                catch (Exception e) { MelonLogger.Error("Couldn't load the haul data: " + e); }
            }
        }

        // Crouch towing: let the travois movement treat a crouched player as standing, only while it checks.
        [HarmonyPatch(typeof(TravoisMovement), nameof(TravoisMovement.ModifyMove))]
        private static class CrouchTowMovement
        {
            private static void Prefix() => CrouchTowing.ModifyMovePrefix();
            private static void Finalizer() => CrouchTowing.ModifyMoveFinalizer();
        }

        [HarmonyPatch(typeof(PlayerManager), nameof(PlayerManager.PlayerIsCrouched))]
        private static class CrouchCheck
        {
            private static void Postfix(ref bool __result) => CrouchTowing.PlayerIsCrouchedPostfix(ref __result);
        }

        // Picking up while crouched: vanilla stands the player up for the pickup lerp, and the crouch comes back
        // once the travois is carried.
        [HarmonyPatch(typeof(BigCarrySystem), nameof(BigCarrySystem.Carry))]
        private static class CrouchTowPickup
        {
            private static void Prefix(BigCarryItem carryItem) => CrouchTowing.CarryPrefix(carryItem);
            private static void Postfix() => CrouchTowing.CarryPostfix();
        }

        [HarmonyPatch(typeof(TravoisBigCarryItem), nameof(TravoisBigCarryItem.OnCarried))]
        private static class RecrouchAfterPickup
        {
            private static void Postfix(TravoisBigCarryItem __instance, bool restoringCarry) => CrouchTowing.OnCarriedPostfix(__instance, restoringCarry);
        }

        [HarmonyPatch(typeof(TravoisBigCarryItem), nameof(TravoisBigCarryItem.OnDropped))]
        private static class ClearPendingRecrouch
        {
            private static void Postfix() => CrouchTowing.CancelPending();
        }

        [HarmonyPatch(typeof(TravoisBigCarryItem), nameof(TravoisBigCarryItem.GetMovementSpeedModifier))]
        private static class CrouchTowSpeed
        {
            private static void Postfix(ref float __result) => CrouchTowing.SpeedModifierPostfix(ref __result);
        }

        [HarmonyPatch(typeof(GearItem), nameof(GearItem.CacheComponents))]
        internal static class TravoisRepairCache
        {
            private static void Postfix(GearItem __instance) => TravoisRepair.Apply(__instance);
        }

        [HarmonyPatch(typeof(ToolsList), nameof(ToolsList.RefreshTools))]
        internal static class TravoisRepairToolsList
        {
            private static void Postfix(ToolsList __instance, IRepairable repairable, GearItem gearItem) =>
                TravoisRepair.AfterRefreshTools(__instance, repairable, gearItem);
        }

        [HarmonyPatch(typeof(Panel_Inventory_Examine), "Update")]
        internal static class TravoisRepairLabelUpdate
        {
            private static void Postfix(Panel_Inventory_Examine __instance) => TravoisRepair.FixRequiredToolLabel(__instance);
        }

        [HarmonyPatch(typeof(Panel_Inventory_Examine), "UpdateRepairLabels")]
        internal static class TravoisRepairLabels
        {
            private static void Postfix(Panel_Inventory_Examine __instance) => TravoisRepair.FixRequiredToolLabel(__instance);
        }

        [HarmonyPatch(typeof(Panel_Inventory_Examine), "RefreshRepairPanel")]
        internal static class TravoisRepairRefresh
        {
            private static void Prefix(Panel_Inventory_Examine __instance)
            {
                if (__instance == null) return;
                TravoisRepair.Apply(__instance.GearItem);
            }
        }

    }
}
