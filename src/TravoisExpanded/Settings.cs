using System;
using System.IO;
using ModSettings;
using UnityEngine;

namespace TravoisExpanded
{
    internal class HaulSettings : JsonModSettings
    {
        // keep the json next to the dll in Mods/TravoisExpanded instead of the Mods root
        public HaulSettings() : base(Path.Combine("TravoisExpanded", "TravoisExpanded")) { }

        [Section("Haul")]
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

        [Section("Crouch")]
        [Name("Allow crouch towing")]
        [Description("Lets you move while crouched and towing a travois. If you're crouched when you pick it up, you stand up for the pickup animation and crouch again once you're towing.")]
        public bool AllowCrouchTowing = true;

        [Name("Crouch tow speed")]
        [Description("How fast you move while crouched and towing a travois, as a percent of your normal crouch walking speed. Only used when ALLOW CROUCH TOWING is on.")]
        [Slider(25f, 100f, 16, NumberFormat = "{0,3:D}%")]
        public int CrouchTowSpeed = 50;

        [Section("Repair")]
        [Name("Allow repair")]
        [Description("Lets you repair a travois from your inventory with 1 cured deer hide and 1 cured maple sapling, using any knife or hatchet. You don't need a workbench.")]
        public bool AllowRepair = true;

        [Name("Repair condition")]
        [Description("How much condition one travois repair restores.")]
        [Slider(5f, 100f, 20, NumberFormat = "{0,3:D}%")]
        public int RepairCondition = 25;

        [Name("Repair time")]
        [Description("How many game minutes one travois repair takes.")]
        [Slider(5f, 240f, 48, NumberFormat = "{0,3:D} MIN")]
        public int RepairMinutes = 30;

        [Section("Terrain")]
        [Name("Maximum slope angle")]
        [Description("The steepest slope the travois can climb, go down and land on. The default is 35°, the same as the game. Raising it lets the travois handle steeper ground, such as the bottom of a steep rope climb, which can help if a travois won't land there. Hidden when Universal Tweaks is installed, since its slope setting is used instead.")]
        [Slider(35f, 75f, 41, NumberFormat = "{0:D}°")]
        public int MaximumSlopeAngle = 35;

        [Section("Other")]
        [Name("Debug log")]
        [Description("Writes what the mod is doing to the MelonLoader log: rope ends it finds, stamina rates and the travois weight.")]
        public bool Debug = false;

        protected override void OnConfirm()
        {
            SlopeAngle.ApplyToAll();
        }
    }

    internal static class Settings
    {
        internal static HaulSettings settings;

        public static void OnLoad()
        {
            string dir = Path.Combine(MelonLoader.Utils.MelonEnvironment.ModsDirectory, "TravoisExpanded");
            Directory.CreateDirectory(dir);
            try
            {
                settings = new HaulSettings();
            }
            catch (Exception e)
            {
                // an unreadable json would leave us with no settings, so start fresh
                MelonLoader.MelonLogger.Warning("Couldn't read TravoisExpanded.json, resetting to defaults: " + e.GetBaseException().Message);
                if (File.Exists(Path.Combine(dir, "TravoisExpanded.json")))
                    File.Delete(Path.Combine(dir, "TravoisExpanded.json"));
                settings = new HaulSettings();
            }
            settings.AddToModSettings("TRAVOIS EXPANDED");
        }
    }
}
