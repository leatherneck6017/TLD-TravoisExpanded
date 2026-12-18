using System;
using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;
using Il2CppInterop.Runtime;
using Il2CppTLD.BigCarry;
using Il2CppTLD.Gameplay;
using UnityEngine;

namespace TravoisExpanded
{
    internal static class Haul
    {
        private const string RopeGear = "GEAR_Rope";
        private const float FallbackTravoisKg = 5f;
        private const float MinStaminaToStart = 0.1f; // share of max stamina
        private const float PausedAtEnd = 0.99f; // progress kept while a finished haul waits for a landing spot
        private const float KeyTopExtraReach = 2f; // the haul key reaches this much further than ROPE REACH for the rope top
        private const float KeyTravoisRange = 3f;  // and looks for a dropped travois this close to the player

        // the haul that's running right now, if any
        private static string activeGuid;
        private static HaulRecord activeRecord;
        private static TravoisBigCarryItem activeTravois;
        private static RopeClimb activeClimb;
        private static float activeStart;
        private static float activeSeconds;
        private static float activeElapsed;
        private static float activeWeightFactor;
        private static bool activeOutOfStamina;
        private static bool rechargeWasDisabled;
        private static float panelGoneTimer;
        private static float staminaAtStart;
        private static float drainedTotal;
        private static bool loggedRate;
        private static bool activeCanceling; // lowering a paused haul back down

        internal static bool Running => activeRecord != null;

        // ---------- finding things ----------

        // Travois register themselves when they start up and leave when destroyed, so nothing has to scan the scene.
        private static readonly List<TravoisBigCarryItem> knownTravois = new List<TravoisBigCarryItem>();
        private static bool travoisSeeded;

        internal static void RegisterTravois(TravoisBigCarryItem t)
        {
            if (t == null) return;
            foreach (var k in knownTravois)
                if (k != null && k.Pointer == t.Pointer) return;
            knownTravois.Add(t);
        }

        internal static void ForgetTravois(TravoisBigCarryItem t)
        {
            if (t == null) return;
            knownTravois.RemoveAll(k => k == null || k.Pointer == t.Pointer);
        }

        // once per scene, in case a travois started before the mod could see it
        internal static void SeedTravois()
        {
            knownTravois.Clear();
            foreach (TravoisBigCarryItem t in UnityEngine.Object.FindObjectsOfType<TravoisBigCarryItem>(true))
            {
                RegisterTravois(t);
                SlopeAngle.Apply(t);
            }
            travoisSeeded = true;
        }

        internal static List<TravoisBigCarryItem> PlacedTravois()
        {
            if (!travoisSeeded) SeedTravois();
            var list = new List<TravoisBigCarryItem>();
            BigCarryItem carried = BigCarrySystem.Instance != null ? BigCarrySystem.Instance.CarriedItem : null;
            knownTravois.RemoveAll(k => k == null);
            foreach (TravoisBigCarryItem t in knownTravois)
            {
                // skip travois that are switched off
                if (!t.gameObject.activeInHierarchy) continue;
                if (carried != null && carried.Pointer == t.Pointer) continue;
                list.Add(t);
            }
            return list;
        }

        internal static TravoisBigCarryItem FindTravois(string guid)
        {
            foreach (var t in PlacedTravois())
                if (t.GUID == guid) return t;
            return null;
        }

        internal static bool HasSpareRope()
        {
            Inventory inv = GameManager.GetInventoryComponent();
            return inv != null && inv.GetBestRopeItem() != null;
        }

        internal static float TravoisKg(TravoisBigCarryItem travois)
        {
            float kg = FallbackTravoisKg;
            GearItem gi = travois.m_TravoisGearItem;
            if (gi != null) kg = gi.GetItemWeightKG(false).ToQuantity(1f);
            if (travois.Container != null) kg += travois.Container.GetTotalWeightKG().ToQuantity(1f);
            return kg;
        }

        // ---------- actions ----------

        internal static void Tie(TravoisBigCarryItem travois, RopeClimb climb, HaulDirection direction)
        {
            Inventory inv = GameManager.GetInventoryComponent();
            GearItem rope = inv != null ? inv.GetBestRopeItem() : null;
            if (rope == null)
            {
                Message("YOU NEED A SPARE ROPE TO TIE TO THE TRAVOIS.");
                return;
            }
            var record = new HaulRecord
            {
                Scene = GameManager.m_ActiveScene,
                Top = climb.Top,
                Direction = direction,
                Progress = 0f,
                RopeCondition = rope.GetNormalizedCondition(),
            };
            if (direction == HaulDirection.Up)
            {
                record.HasStart = true;
                record.StartPos = travois.transform.position;
                record.StartRot = travois.transform.rotation;
                HaulState.RememberBottomSpot(travois.GUID, climb.Top, record.StartPos, record.StartRot);
            }
            GameManager.GetPlayerManagerComponent().ConsumeUnitFromInventory(rope.gameObject);
            HaulState.Records[travois.GUID] = record;
            TravoisExpandedMod.Debug($"Tied {travois.GUID} ({direction}), rope at {record.RopeCondition:P0}");
            if (direction == HaulDirection.Up)
                Message("HAUL ROPE TIED. CLIMB UP AND HAUL THE TRAVOIS FROM THE TOP.");
        }

        // Picking up, carrying or untying gives the rope back and forgets any progress.
        internal static void Untie(string guid)
        {
            HaulRecord record = HaulState.Get(guid);
            if (record == null) return;
            if (activeGuid == guid) return; // never mid-haul
            HaulState.Records.Remove(guid);
            ReturnRope(record.RopeCondition);
            TravoisExpandedMod.Debug($"Untied {guid}");
            // the travois only moves once a haul or lowering is done, so a paused one is still where it started
            // at the bottom the player really is untying the rope, so only a paused lowering reads as canceled
            if (record.Paused && record.Direction == HaulDirection.Down)
                Message("LOWERING CANCELED.");
            else Message("HAUL ROPE UNTIED.");
        }

        private static void ReturnRope(float condition)
        {
            condition = Mathf.Clamp(condition, 0.01f, 1f);
            GameManager.GetPlayerManagerComponent().InstantiateItemInPlayerInventory(RopeGear, 1, condition, PlayerManager.InventoryInstantiateFlags.None);
        }

        internal static void Start(string guid, HaulRecord record, TravoisBigCarryItem travois, RopeClimb climb)
        {
            if (Running) return;
            PlayerMovement pm = GameManager.GetPlayerMovementComponent();
            if (pm.CurrentStamina < pm.CurrentMaxStamina * MinStaminaToStart)
            {
                Message("YOU'RE TOO TIRED TO HAUL. CATCH YOUR BREATH FIRST.");
                return;
            }
            bool up = record.Direction == HaulDirection.Up;
            if (!Ropes.TryFindSpot(travois, climb, up, out _, out _))
            {
                Message("NO ROOM TO LAND THE TRAVOIS");
                return;
            }

            PlayerClimbRope pcr = GameManager.GetPlayerClimbRopeComponent();
            float climbSpeed = pcr != null ? (up ? pcr.m_ClimbSpeedUpFullyRested : pcr.m_ClimbSpeedDownFullyRested) : 1f;
            if (climbSpeed <= 0.05f) climbSpeed = 1f;
            float speed = climbSpeed * Settings.settings.HaulSpeed / 100f;
            float remaining = climb.Length * (1f - record.Progress);

            activeGuid = guid;
            activeRecord = record;
            activeTravois = travois;
            activeClimb = climb;
            activeStart = record.Progress;
            activeSeconds = Mathf.Max(1f, remaining / speed);
            activeElapsed = 0f;
            activeOutOfStamina = false;
            panelGoneTimer = 0f;
            activeWeightFactor = WeightFactor(travois);

            // the bar speeds up game time, and recovery runs on game time, so it would refill stamina as fast as we drain it
            staminaAtStart = pm.CurrentStamina;
            drainedTotal = 0f;
            loggedRate = false;
            rechargeWasDisabled = pm.IsStaminaRechargeDisabled();
            pm.DisableStaminaRecharge(true);

            float minutes = remaining * Settings.settings.MinutesPerMeter;
            TravoisExpandedMod.Debug($"Starting {(up ? "haul" : "lower")}: {remaining:0.0} m left of {climb.Length:0.0} m, {activeSeconds:0.0} s, {minutes:0.0} game min, weight factor {activeWeightFactor:0.00}");

            var panel = InterfaceManager.GetPanel<Panel_GenericProgressBar>();
            string label = up ? "HAULING TRAVOIS" : "LOWERING TRAVOIS";
            panel.Launch(label, activeSeconds, minutes, 0f, "", "", true, false,
                DelegateSupport.ConvertDelegate<OnExitDelegate>(new Action<bool, bool, float>(OnBarDone)));
            CancelLegend.BarOpened();
        }

        // Hauling itself takes half the effort of climbing, and the load adds to it. A travois as heavy as the player's
        // carry capacity brings it to one and a half times climbing, and an empty one is still noticeable.
        private const float BaseEffort = 0.5f;

        private static float WeightFactor(TravoisBigCarryItem travois)
        {
            float kg = TravoisKg(travois);
            float capacity = 30f;
            Encumber enc = GameManager.GetEncumberComponent();
            if (enc != null)
            {
                float c = enc.GetEffectiveCarryCapacityKG().ToQuantity(1f);
                if (c > 1f) capacity = c;
            }
            float factor = (BaseEffort + Mathf.Clamp(kg / capacity, 0f, 4f)) * Settings.settings.StaminaUse / 100f;
            TravoisExpandedMod.Debug($"Travois weighs {kg:0.0} kg, carry capacity {capacity:0.0} kg, weight factor {factor:0.00}");
            return factor;
        }

        // ---------- per frame while hauling ----------

        internal static void Update()
        {
            if (!Running)
            {
                CancelLegend.Restore();
                return;
            }
            CancelLegend.Update();
            var panel = InterfaceManager.GetPanel<Panel_GenericProgressBar>();
            if (panel == null || !panel.IsEnabled())
            {
                // the bar should always call back, but don't leave the haul hanging if it didn't
                panelGoneTimer += Time.deltaTime;
                if (panelGoneTimer > 1f) Finish(false);
                return;
            }
            if (panel.IsPaused()) return;

            // the bar speeds up game time, so count real seconds like climbing does
            float dt = Time.timeScale > 0f ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : 0f;
            activeElapsed += dt;
            DrainLikeClimbing(dt);

            PlayerMovement pm = GameManager.GetPlayerMovementComponent();
            if (pm.CurrentStamina <= 0.01f && !activeOutOfStamina)
            {
                activeOutOfStamina = true;
                panel.Cancel();
            }
        }

        // Mirrors PlayerClimbRope.UpdateStamina and UpdateFatigue, with the travois weight on top.
        private static void DrainLikeClimbing(float dt)
        {
            bool up = activeRecord.Direction == HaulDirection.Up && !activeCanceling;
            float effort = up ? 1f : Settings.settings.LoweringEffort / 100f;
            PlayerClimbRope pcr = GameManager.GetPlayerClimbRopeComponent();
            PlayerMovement movement = GameManager.GetPlayerMovementComponent();
            if (pcr == null || movement == null) return;

            EmergencyStim stim = GameManager.GetEmergencyStimComponent();
            if (stim == null || !stim.GetEmergencyStimActive())
            {
                float scale = movement.GetMaxSprintStaminaModifier() * 0.01f + 1f;
                PlayerManager pm = GameManager.GetPlayerManagerComponent();
                float buff = pm != null ? pm.m_ClimbingBuffStaminaPerSecondModifier : 1f;
                if (buff <= 0f) buff = 1f;
                scale *= buff;
                ScurvyManager scurvy = GameManager.m_ScurvyManager;
                if (scurvy != null && scurvy.m_ScurvyState == ScurvyState.Afflicted)
                    scale *= scurvy.m_StaminaDrainMultiplier;

                float perSecond = pcr.m_StaminaDrainPerSecondClimbingUp * scale * activeWeightFactor * effort;
                movement.AddSprintStamina(-perSecond * dt);
                drainedTotal += perSecond * dt;
                if (!loggedRate)
                {
                    loggedRate = true;
                    TravoisExpandedMod.Debug($"Stamina drain {perSecond:0.00}/s (climb rate {pcr.m_StaminaDrainPerSecondClimbingUp:0.00}, scale {scale:0.00}, weight factor {activeWeightFactor:0.00}, effort {effort:0.00}), fatigue {pcr.m_FatigueDrainPerSecondClimbingUp * effort:0.00}/s");
                }
            }

            Fatigue fatigue = GameManager.GetFatigueComponent();
            if (fatigue != null)
                fatigue.AddFatigue(pcr.m_FatigueDrainPerSecondClimbingUp * effort * dt, FatigueFlags.AffectedByScurvy);
        }

        private static void OnBarDone(bool success, bool playerCancel, float progress)
        {
            if (!Running) return;
            Finish(success);
        }

        private static void Finish(bool success)
        {
            try
            {
                FinishHaul(success);
            }
            catch (Exception e)
            {
                MelonLogger.Error("The haul didn't end cleanly: " + e);
                // leave it tied and almost done rather than losing the haul
                if (activeRecord != null && !activeCanceling) activeRecord.Progress = PausedAtEnd;
            }
            finally
            {
                activeCanceling = false;
                activeRecord = null;
                activeGuid = null;
                activeTravois = null;
                activeClimb = null;
                RestorePlayerState();
            }
        }

        private static void RestorePlayerState()
        {
            try
            {
                PlayerMovement pm = GameManager.GetPlayerMovementComponent();
                if (pm != null && !rechargeWasDisabled) pm.DisableStaminaRecharge(false);
            }
            catch (Exception e)
            {
                MelonLogger.Error("Couldn't restore stamina recharge after the haul: " + e);
            }
            try { CancelLegend.Restore(); }
            catch (Exception e) { MelonLogger.Error("Couldn't restore the cancel prompt after the haul: " + e); }
        }

        private static void FinishHaul(bool success)
        {
            HaulRecord record = activeRecord;
            string guid = activeGuid;
            TravoisBigCarryItem travois = activeTravois;
            RopeClimb climb = activeClimb;
            bool outOfStamina = activeOutOfStamina;
            float done = success ? 1f : Mathf.Clamp01(activeElapsed / activeSeconds);

            PlayerMovement pm = GameManager.GetPlayerMovementComponent();
            if (pm != null && !rechargeWasDisabled) pm.DisableStaminaRecharge(false);
            if (pm != null)
                TravoisExpandedMod.Debug($"Haul ended: stamina {staminaAtStart:0.0} -> {pm.CurrentStamina:0.0} (drained {drainedTotal:0.0} over {activeElapsed:0.0} s, {(activeElapsed > 0.01f ? drainedTotal / activeElapsed : 0f):0.00}/s)");
            CancelLegend.Restore();

            if (activeCanceling)
            {
                // interrupted or not, the cancel goes through
                activeCanceling = false;
                record.Progress = 0f;
                TravoisExpandedMod.Debug($"Canceled haul of {guid}{(success ? "" : " (lowering back cut short)")}, still tied at the bottom");
                Message("HAUL CANCELED.");
                return;
            }

            bool up = record.Direction == HaulDirection.Up;
            float progress = activeStart + done * (1f - activeStart);
            if (!success || progress < 0.999f)
            {
                // the travois stays where it started, the progress waits for later
                record.Progress = Mathf.Min(progress, PausedAtEnd);
                TravoisExpandedMod.Debug($"Paused at {record.Progress:P0}{(outOfStamina ? " (out of stamina)" : "")}");
                Message(outOfStamina
                    ? "YOU'RE OUT OF STAMINA. CATCH YOUR BREATH, THEN RESUME."
                    : (up ? "HAULING PAUSED." : "LOWERING PAUSED."));
                return;
            }

            bool placed = false;
            if (travois != null)
            {
                Vector3 startPos = travois.transform.position;
                Quaternion startRot = travois.transform.rotation;
                try
                {
                    if (Ropes.TryFindSpot(travois, climb, up, out Vector3 pos, out Quaternion rot))
                    {
                        travois.SetPositionAndRotation(pos, rot);
                        travois.m_LastDroppedPosition = pos;
                        travois.m_LastDroppedRotation = rot;
                        placed = true;
                        TravoisExpandedMod.Debug($"Moved {guid} from {startPos} to {pos}");
                    }
                }
                catch (Exception e)
                {
                    MelonLogger.Error("Couldn't place the travois after the haul, leaving it where it started: " + e);
                    try
                    {
                        travois.SetPositionAndRotation(startPos, startRot);
                        travois.m_LastDroppedPosition = startPos;
                        travois.m_LastDroppedRotation = startRot;
                    }
                    catch (Exception restoreError)
                    {
                        MelonLogger.Error("Couldn't put the travois back where it started: " + restoreError);
                    }
                }
            }

            if (!placed)
            {
                // still tied and waiting, so resuming tries the landing again
                record.Progress = PausedAtEnd;
                TravoisExpandedMod.Debug($"Not moved {guid}, spot: none, kept at 99%");
                Message("NO ROOM TO LAND THE TRAVOIS HERE");
                return;
            }
            float wear = Settings.settings.RopeWear / 100f;

            if (up)
            {
                // hauled up: untie and coil the rope back up
                HaulState.Records.Remove(guid);
                ReturnRope(record.RopeCondition - wear);
                Message("TRAVOIS HAULED UP. THE ROPE IS BACK IN YOUR PACK.");
            }
            else
            {
                // lowered: the rope stays tied until the travois is picked up at the bottom
                // same state as a travois tied at the bottom for a haul that hasn't started, so the top offers HAUL UP
                record.Direction = HaulDirection.Up;
                record.Progress = 0f;
                record.RopeCondition -= wear;
                if (placed)
                {
                    record.HasStart = true;
                    record.StartPos = travois.transform.position;
                    record.StartRot = travois.transform.rotation;
                    HaulState.RememberBottomSpot(guid, climb.Top, record.StartPos, record.StartRot);
                }
                Message("TRAVOIS LOWERED. PICK IT UP AT THE BOTTOM TO UNTIE THE ROPE.");
            }
        }

        // ---------- what the player can do here ----------

        // The picker takes a localization key and a sprite name, not plain text. Keys starting with TRAVOISEXPANDED_
        // are answered by the Localization patch, the sprites are ones the game's own pickers already use.
        internal const string RopeIcon = "ico_climb";

        internal static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["TRAVOISEXPANDED_TIE"] = "TIE ROPE",
            ["TRAVOISEXPANDED_UNTIE"] = "UNTIE",
            ["TRAVOISEXPANDED_LOWER"] = "LOWER",
            ["TRAVOISEXPANDED_RESUME_LOWER"] = "RESUME",
            ["TRAVOISEXPANDED_HAUL"] = "HAUL UP",
            ["TRAVOISEXPANDED_RESUME_HAUL"] = "RESUME",
            ["TRAVOISEXPANDED_TAKE"] = "TAKE ROPE",
            ["TRAVOISEXPANDED_CANCEL"] = "CANCEL",
        };

        internal class Choice
        {
            internal string Key;
            internal string Icon = RopeIcon;
            internal Action Run;
        }

        // Actions for a dropped travois the player is interacting with.
        internal static List<Choice> ForTravois(TravoisBigCarryItem travois)
        {
            var list = new List<Choice>();
            if (!TravoisExpandedMod.Enabled || Running || travois == null) return list;
            string guid = travois.GUID;
            HaulRecord record = HaulState.Get(guid);
            float reach = Settings.settings.Reach;
            List<RopeClimb> climbs = Ropes.All();
            Vector3 at = travois.transform.position;

            if (record == null)
            {
                RopeClimb top = Ropes.Nearest(climbs, at, true, reach);
                RopeClimb bottom = Ropes.Nearest(climbs, at, false, reach);
                if (top != null)
                    list.Add(new Choice { Key = "TRAVOISEXPANDED_LOWER", Run = () => StartLowering(travois, top) });
                else if (bottom != null)
                    list.Add(new Choice { Key = "TRAVOISEXPANDED_TIE", Run = () => Tie(travois, bottom, HaulDirection.Up) });
                else
                    DebugNoRopeOption(travois, climbs, at, reach);
                return list;
            }

            if (record.Direction == HaulDirection.Down)
            {
                RopeClimb climb = Ropes.ByTop(climbs, record.Top);
                if (climb != null)
                {
                    list.Add(new Choice { Key = record.Progress > 0f ? "TRAVOISEXPANDED_RESUME_LOWER" : "TRAVOISEXPANDED_LOWER", Run = () => Start(guid, record, travois, climb) });
                }
            }
            list.Add(new Choice { Key = "TRAVOISEXPANDED_UNTIE", Icon = BorrowedIcons.RopeName, Run = () => Untie(guid) });
            if (Settings.settings != null && Settings.settings.Debug && !list.Exists(c => c.Key != "TRAVOISEXPANDED_UNTIE"))
                TravoisExpandedMod.Debug($"No LOWER for travois {guid} at {at}: it's already tied ({record.Direction}, {record.Progress:P0} done, tied for the rope top at {record.Top}), so only UNTIE is offered.");
            return list;
        }

        // Debug log: why a dropped travois got neither LOWER nor TIE ROPE.
        private static void DebugNoRopeOption(TravoisBigCarryItem travois, List<RopeClimb> climbs, Vector3 at, float reach)
        {
            if (Settings.settings == null || !Settings.settings.Debug) return;
            string why = climbs.Count == 0 ? "no usable ropes in this scene" : $"not within {reach:0.#} m across and {Ropes.MaxHeightDiff:0.#} m up or down of either end of a usable rope";
            TravoisExpandedMod.Debug($"No LOWER or TIE ROPE for travois {travois.GUID} at {at}: {why}. {NearestEnds(climbs, at)}");
        }

        private static string NearestEnds(List<RopeClimb> climbs, Vector3 at)
        {
            RopeClimb best = null;
            bool bestTop = true;
            float bestDist = float.MaxValue;
            foreach (var c in climbs)
            {
                foreach (bool top in new[] { true, false })
                {
                    float d = Vector3.Distance(at, top ? c.TopGround : c.BottomGround);
                    if (d < bestDist) { bestDist = d; best = c; bestTop = top; }
                }
            }
            if (best == null) return "No rope ends to compare.";
            Vector3 end = bestTop ? best.TopGround : best.BottomGround;
            return $"Nearest rope end: {(bestTop ? "top" : "bottom")} of {best.Rope.name} at {end}, {Vector3.Distance(Ropes.Flat(at), Ropes.Flat(end)):0.0} m across, {at.y - end.y:0.0} m up or down.";
        }

        private static void StartLowering(TravoisBigCarryItem travois, RopeClimb climb)
        {
            // check the bottom before tying, so a refused lowering doesn't use up a rope
            if (!Ropes.TryFindSpot(travois, climb, false, out _, out _))
            {
                Message("NO ROOM TO LAND THE TRAVOIS");
                return;
            }
            if (!HasSpareRope())
            {
                Message("YOU NEED A SPARE ROPE TO LOWER THE TRAVOIS.");
                return;
            }
            Tie(travois, climb, HaulDirection.Down);
            HaulRecord record = HaulState.Get(travois.GUID);
            if (record != null) Start(travois.GUID, record, travois, climb);
        }

        // The haul-up action at the top, for a travois tied at the bottom of this rope.
        internal static Choice ForRopeTop(RopeClimb climb)
        {
            if (!TravoisExpandedMod.Enabled || Running || climb == null) return null;
            foreach (var kv in HaulState.InScene())
            {
                HaulRecord record = kv.Value;
                if (record.Direction != HaulDirection.Up || Vector3.Distance(record.Top, climb.Top) > Ropes.SameTopDistance) continue;
                string guid = kv.Key;
                return new Choice
                {
                    Key = record.Progress > 0f ? "TRAVOISEXPANDED_RESUME_HAUL" : "TRAVOISEXPANDED_HAUL",
                    Run = () =>
                    {
                        TravoisBigCarryItem travois = FindTravois(guid);
                        if (travois == null) { Message("THE TIED TRAVOIS ISN'T AT THE BOTTOM ANYMORE."); return; }
                        Start(guid, record, travois, climb);
                    },
                };
            }
            return null;
        }

        // CANCEL beside RESUME at the top while a haul up is paused.
        internal static Choice CancelForRopeTop(RopeClimb climb)
        {
            if (!TravoisExpandedMod.Enabled || Running || climb == null) return null;
            foreach (var kv in HaulState.InScene())
            {
                HaulRecord record = kv.Value;
                if (record.Direction != HaulDirection.Up || record.Progress <= 0f || Vector3.Distance(record.Top, climb.Top) > Ropes.SameTopDistance) continue;
                string guid = kv.Key;
                return new Choice { Key = "TRAVOISEXPANDED_CANCEL", Icon = BorrowedIcons.RopeName, Run = () => CancelHaul(guid) };
            }
            return null;
        }

        // Gives up on a paused haul from the top. The rope stays tied to the travois at the bottom, so the anchor
        // offers HAUL UP again and the rope comes back only when the travois is untied at the bottom.
        internal static void CancelHaul(string guid)
        {
            HaulRecord record = HaulState.Get(guid);
            if (record == null || Running || record.Direction != HaulDirection.Up || record.Progress <= 0f) return;

            TravoisBigCarryItem travois = FindTravois(guid);
            RopeClimb climb = Ropes.ByTop(Ropes.All(), record.Top);
            if (travois == null || climb == null)
            {
                // nothing to lower back, so just reset it
                record.Progress = 0f;
                Message("HAUL CANCELED.");
                return;
            }

            // lower it back down over the part already hauled, with the lowering speed, effort and game time
            PlayerMovement pm = GameManager.GetPlayerMovementComponent();
            PlayerClimbRope pcr = GameManager.GetPlayerClimbRopeComponent();
            float climbSpeed = pcr != null ? pcr.m_ClimbSpeedDownFullyRested : 1f;
            if (climbSpeed <= 0.05f) climbSpeed = 1f;
            float speed = climbSpeed * Settings.settings.HaulSpeed / 100f;
            float distance = climb.Length * record.Progress;

            activeGuid = guid;
            activeRecord = record;
            activeTravois = travois;
            activeClimb = climb;
            activeCanceling = true;
            activeStart = 0f;
            activeSeconds = Mathf.Max(1f, distance / speed);
            activeElapsed = 0f;
            activeOutOfStamina = false;
            panelGoneTimer = 0f;
            activeWeightFactor = WeightFactor(travois);

            staminaAtStart = pm.CurrentStamina;
            drainedTotal = 0f;
            loggedRate = false;
            rechargeWasDisabled = pm.IsStaminaRechargeDisabled();
            pm.DisableStaminaRecharge(true);

            float minutes = distance * Settings.settings.MinutesPerMeter;
            TravoisExpandedMod.Debug($"Lowering canceled haul of {guid} back down: {distance:0.0} m, {activeSeconds:0.0} s, {minutes:0.0} game min");

            var panel = InterfaceManager.GetPanel<Panel_GenericProgressBar>();
            panel.Launch("LOWERING TRAVOIS", activeSeconds, minutes, 0f, "", "", true, false,
                DelegateSupport.ConvertDelegate<OnExitDelegate>(new Action<bool, bool, float>(OnBarDone)));
            CancelLegend.BarOpened();
        }

        // The haul key: whatever makes sense where the player is standing.
        internal static void KeyPressed()
        {
            if (Running) return;
            Vector3 player = GameManager.GetPlayerTransform().position;
            float reach = Settings.settings.Reach;
            List<RopeClimb> climbs = Ropes.All();

            RopeClimb top = Ropes.Nearest(climbs, player, true, reach + KeyTopExtraReach);
            if (top != null)
            {
                Choice haul = ForRopeTop(top);
                if (haul != null) { haul.Run(); return; }
            }

            // otherwise act on the closest dropped travois next to the player
            TravoisBigCarryItem nearest = null;
            float best = KeyTravoisRange;
            foreach (var t in PlacedTravois())
            {
                float d = Vector3.Distance(t.transform.position, player);
                if (d < best) { best = d; nearest = t; }
            }
            if (nearest != null)
            {
                foreach (Choice c in ForTravois(nearest))
                {
                    if (c.Key == "TRAVOISEXPANDED_UNTIE") continue; // untying stays a deliberate menu pick
                    c.Run();
                    return;
                }
            }
            Message("THERE'S NOTHING TO HAUL HERE.");
        }

        // Paused haul and the player still standing at that rope's top: they're holding the weight.
        internal static bool HoldingPausedHaul()
        {
            if (Running || !TravoisExpandedMod.Enabled) return false;
            Transform t = GameManager.GetPlayerTransform();
            if (t == null) return false;
            Vector3 player = t.position;
            float near = Settings.settings.Reach + 5f;
            foreach (var kv in HaulState.InScene())
            {
                if (!kv.Value.Paused) continue;
                if (Vector3.Distance(player, kv.Value.Top) < near) return true;
            }
            return false;
        }

        internal static void Message(string text) => HUDMessage.AddMessage(text, false, false);
    }
}
