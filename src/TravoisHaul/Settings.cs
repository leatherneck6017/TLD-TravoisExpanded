using System;
using System.IO;
using ModSettings;
using UnityEngine;

namespace TravoisHaul
{
    internal class HaulSettings : JsonModSettings
    {
        // keep the json next to the dll in Mods/TravoisHaul instead of the Mods root
        public HaulSettings() : base(Path.Combine("TravoisHaul", "TravoisHaul")) { }

        [Section("Travois Haul")]
        [Name("Enabled")]
        [Description("Lets you tie a spare rope to a dropped travois and haul it up or lower it down a rope climb.")]
        public bool Enabled = true;

        [Name("Haul key")]
        [Description("Starts or resumes hauling or lowering when you're at the top of a rope climb, and ties the haul rope when you're next to a dropped travois at the bottom. The travois menu and the rope anchor offer the same actions.")]
        public KeyCode HaulKey = KeyCode.N;

        [Name("Rope reach")]
        [Description("How close the travois has to be to the end of a rope climb to tie it on or lower it, and how close you have to be to the top to haul.")]
        [Slider(2f, 10f, 17, NumberFormat = "{0:0.#} M")]
        public float Reach = 5f;

        [Section("Effort")]
        [Name("Stamina use")]
        [Description("Hauling drains stamina the same way climbing a rope does, scaled by how heavy the travois is compared to what you can carry. This scales it further. At 100%, an empty travois takes half of climbing's stamina and one as heavy as your carry capacity takes one and a half times it.")]
        [Slider(25f, 300f, 12, NumberFormat = "{0,3:D}%")]
        public int StaminaUse = 100;

        [Name("Lowering effort")]
        [Description("How much stamina and fatigue lowering costs compared to hauling up.")]
        [Slider(10f, 100f, 10, NumberFormat = "{0,3:D}%")]
        public int LoweringEffort = 60;

        [Name("Haul speed")]
        [Description("How fast the travois moves, compared to how fast you climb a rope when you're rested. Slower means it takes longer and costs more stamina.")]
        [Slider(10f, 100f, 10, NumberFormat = "{0,3:D}%")]
        public int HaulSpeed = 50;

        [Name("Game minutes per meter")]
        [Description("How much game time passes for each meter of rope you haul or lower.")]
        [Slider(0f, 5f, 21, NumberFormat = "{0:0.##}")]
        public float MinutesPerMeter = 1f;

        [Name("Paused recovery")]
        [Description("While a haul is paused and you're still at the top of that rope, you're holding the weight, so stamina comes back at this share of the normal rate. Normal recovery comes back once you walk away, finish or untie.")]
        [Slider(10f, 100f, 10, NumberFormat = "{0,3:D}%")]
        public int PausedRecovery = 50;

        [Name("Rope wear")]
        [Description("How much condition the haul rope loses each time it hauls or lowers a travois all the way.")]
        [Slider(0f, 10f, 11, NumberFormat = "{0,2:D}%")]
        public int RopeWear = 2;

        [Section("Other")]
        [Name("Debug log")]
        [Description("Writes what the mod is doing to the MelonLoader log: rope ends it finds, stamina rates and the travois weight.")]
        public bool Debug = false;
    }

    internal static class Settings
    {
        internal static HaulSettings settings;

        public static void OnLoad()
        {
            string dir = Path.Combine(MelonLoader.Utils.MelonEnvironment.ModsDirectory, "TravoisHaul");
            Directory.CreateDirectory(dir);
            try
            {
                settings = new HaulSettings();
            }
            catch (Exception e)
            {
                // an unreadable json would leave us with no settings, so start fresh
                MelonLoader.MelonLogger.Warning("Couldn't read TravoisHaul.json, resetting to defaults: " + e.GetBaseException().Message);
                if (File.Exists(Path.Combine(dir, "TravoisHaul.json")))
                    File.Delete(Path.Combine(dir, "TravoisHaul.json"));
                settings = new HaulSettings();
            }
            settings.AddToModSettings("TRAVOIS HAUL");
            MigrateHaulKey(dir);
            settings.Save();
        }

        // The haul key used to default to H, which the game uses to put items away. Saved settings keep the old H,
        // so switch it to N once. The marker file makes sure this only happens one time, so anyone who picks H
        // again afterwards keeps it.
        private static void MigrateHaulKey(string dir)
        {
            string marker = Path.Combine(dir, "haul-key-migrated.txt");
            if (File.Exists(marker)) return;
            try
            {
                if (settings.HaulKey == KeyCode.H)
                {
                    settings.HaulKey = KeyCode.N;
                    MelonLoader.MelonLogger.Msg("Haul key changed from H to N, because the game uses H to put items away. You can pick another key in Mod Settings.");
                }
                File.WriteAllText(marker, "The haul key default moved from H to N.\n");
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Warning("Couldn't update the haul key: " + e.Message);
            }
        }
    }
}
