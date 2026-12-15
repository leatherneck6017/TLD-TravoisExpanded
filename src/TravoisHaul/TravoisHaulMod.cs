using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace TravoisHaul
{
    internal class TravoisHaulMod : MelonMod
    {
        internal static bool Enabled => Settings.settings != null && Settings.settings.Enabled;
        internal static bool HoldingPausedHaul;

        private float holdCheckTimer;

        public override void OnInitializeMelon()
        {
            Settings.OnLoad();
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            // back at the main menu nothing from the last game should hang around
            if (sceneName == "MainMenu") HaulState.Clear();
        }

        public override void OnUpdate()
        {
            if (Settings.settings == null || GameManager.GetPlayerManagerComponent() == null) return;
            Haul.Update();

            // checking distances every frame isn't needed for a recovery tweak
            holdCheckTimer -= Time.deltaTime;
            if (holdCheckTimer <= 0f)
            {
                holdCheckTimer = 0.5f;
                HoldingPausedHaul = Haul.HoldingPausedHaul();
            }

            if (!Enabled || Haul.Running) return;
            KeyCode key = Settings.settings.HaulKey;
            if (key == KeyCode.None || InterfaceManager.IsOverlayActiveImmediate()) return;
            if (!InputManager.GetKeyDown(InputManager.m_CurrentContext, key)) return;
            if (GameManager.GetPlayerManagerComponent().GetControlMode() != PlayerControlMode.Normal) return;
            Haul.KeyPressed();
        }

        internal static void Debug(string message)
        {
            if (Settings.settings != null && Settings.settings.Debug)
                MelonLogger.Msg(message);
        }
    }
}
