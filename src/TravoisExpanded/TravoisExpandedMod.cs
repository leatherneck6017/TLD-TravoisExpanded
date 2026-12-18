using System;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace TravoisExpanded
{
    internal class TravoisExpandedMod : MelonMod
    {
        internal static bool Enabled => Settings.settings != null && Settings.settings.Enabled;
        internal static bool HoldingPausedHaul;

        private float holdCheckTimer;
        private bool ropeScanPending;
        private float lastSceneInitTime;

        public override void OnInitializeMelon()
        {
            Settings.OnLoad();
        }

        public override void OnLateInitializeMelon()
        {
            SlopeAngle.CheckForUniversalTweaks();
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            // back at the main menu nothing from the last game should hang around
            if (sceneName == "MainMenu") HaulState.Clear();
            // ropes and travois belong to the scene, so rebuild both lists once here instead of searching every time
            Ropes.Invalidate();
            // each additive scene reports in too, so the scan waits until no new scene has come in for a moment
            ropeScanPending = sceneName != "MainMenu";
            lastSceneInitTime = Time.realtimeSinceStartup;
            if (sceneName != "MainMenu") BorrowedIcons.PrepareRopeIcon();
            try { Haul.SeedTravois(); }
            catch (Exception e) { MelonLogger.Error("Couldn't list the travois in this scene: " + e); }
        }

        // after every LateUpdate in the frame, before drawing, so the cancel prompt is centered before it's first shown
        public override void OnLateUpdate()
        {
            if (Haul.Running || CancelLegend.HasPendingRestore) CancelLegend.LateUpdate();
            GripMeter.LateUpdate();
            CrouchTowing.LateUpdate();
        }

        public override void OnUpdate()
        {
            ScanRopesAfterLoad();
            if (Settings.settings == null || GameManager.GetPlayerManagerComponent() == null) return;
            BorrowedIcons.PrepareRopeIcon();
            Haul.Update();

            // checking distances every frame isn't needed for a recovery tweak
            holdCheckTimer -= Time.unscaledDeltaTime;
            if (holdCheckTimer <= 0f)
            {
                holdCheckTimer = 0.25f;
                // only worth checking while a haul is paused somewhere in this scene
                HoldingPausedHaul = Enabled && HaulState.HasPausedInScene() && Haul.HoldingPausedHaul();
            }

            if (!Enabled || Haul.Running) return;
            KeyCode key = Settings.settings.HaulKey;
            if (key == KeyCode.None || InterfaceManager.IsOverlayActiveImmediate()) return;
            if (!InputManager.GetKeyDown(InputManager.m_CurrentContext, key)) return;
            if (GameManager.GetPlayerManagerComponent().GetControlMode() != PlayerControlMode.Normal) return;
            Haul.KeyPressed();
        }

        // Scans once per load, after the additive scenes are in and the loading screen is gone, so the saved rope
        // state has been restored. If anything still needs the list before that, it scans on demand as before.
        private void ScanRopesAfterLoad()
        {
            if (!ropeScanPending) return;
            if (Time.realtimeSinceStartup - lastSceneInitTime < 0.5f) return;
            try
            {
                if (InterfaceManager.IsPanelLoadingEnabledOrLoading()) return;
                string scene = GameManager.m_ActiveScene;
                if (string.IsNullOrEmpty(scene) || scene == "Empty" || scene == "MainMenu" || GameManager.IsMainMenuActive()) return;
                ropeScanPending = false;
                Ropes.Preload();
            }
            catch (Exception e)
            {
                ropeScanPending = false;
                MelonLogger.Error("Couldn't scan the ropes after loading: " + e);
            }
        }

        internal static void Debug(string message)
        {
            if (Settings.settings != null && Settings.settings.Debug)
                MelonLogger.Msg(message);
        }
    }
}
