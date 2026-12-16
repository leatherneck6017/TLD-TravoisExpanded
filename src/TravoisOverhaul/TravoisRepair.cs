using System;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace TravoisOverhaul
{
    // The travois gear item has no Repairable component, so the inventory never offers REPAIR for it.
    // Add one with the travois repair cost, and let the vanilla repair flow do the rest.
    internal static class TravoisRepair
    {
        private const string TravoisPrefab = "GEAR_Travois";
        private static readonly string[] MaterialNames = { "GEAR_LeatherHideDried", "GEAR_MapleSaplingDried" };
        private static readonly string[] ToolNames = { "GEAR_Knife", "GEAR_Hatchet" };

        private static readonly Dictionary<string, GameObject> templates = new Dictionary<string, GameObject>();
        private static readonly HashSet<IntPtr> ours = new HashSet<IntPtr>();
        private static bool failed;

        internal static bool Allowed =>
            Settings.settings != null && Settings.settings.Enabled && Settings.settings.AllowRepair && !failed;

        internal static void Apply(GearItem gi)
        {
            if (gi == null || Settings.settings == null) return;
            try
            {
                if (SpawnRegion.GetPrefabNameFromInstanceName(gi.name) != TravoisPrefab) return;
                Repairable repairable = gi.m_Repairable;
                if (!Allowed)
                {
                    if (repairable != null && ours.Contains(repairable.Pointer)) gi.m_Repairable = null;
                    return;
                }
                if (repairable == null)
                {
                    repairable = gi.GetComponent<Repairable>();
                    if (repairable == null)
                    {
                        repairable = gi.gameObject.AddComponent<Repairable>();
                        ours.Add(repairable.Pointer);
                        Configure(repairable, gi);
                    }
                    gi.m_Repairable = repairable;
                }
                else if (ours.Contains(repairable.Pointer))
                {
                    Configure(repairable, gi);
                }
            }
            catch (Exception e)
            {
                failed = true;
                MelonLoader.MelonLogger.Error("Couldn't set up travois repair: " + e);
            }
        }

        private static void Configure(Repairable repairable, GearItem gi)
        {
            var materials = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<GearItem>(MaterialNames.Length);
            var units = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<int>(MaterialNames.Length);
            for (int i = 0; i < MaterialNames.Length; i++)
            {
                materials[i] = Template(MaterialNames[i]).GetComponent<GearItem>();
                units[i] = 1;
            }
            var tools = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<ToolsItem>(ToolNames.Length);
            for (int i = 0; i < ToolNames.Length; i++)
            {
                tools[i] = Template(ToolNames[i]).GetComponent<ToolsItem>();
                if (tools[i] == null) throw new Exception(ToolNames[i] + " has no ToolsItem");
            }
            repairable.m_RequiredGear = materials;
            repairable.m_RequiredGearUnits = units;
            repairable.m_RepairToolChoices = tools;
            repairable.m_RequiresToolToRepair = true;
            repairable.m_ConditionIncrease = Mathf.Clamp(Settings.settings.RepairCondition, 5, 100);
            repairable.m_RepairConditionCap = 100f;
            repairable.m_DurationMinutes = Mathf.Clamp(Settings.settings.RepairMinutes, 5, 240);
            repairable.m_RepairAudio = "";
            TravoisOverhaulMod.Debug("[TravoisOverhaul] Travois repair set up on " + gi.name + ": +" + repairable.m_ConditionIncrease + "%, " + repairable.m_DurationMinutes + " min");
        }

        // Hidden copies of the material and tool prefabs, kept as the references the repair panel reads.
        private static GameObject Template(string prefab)
        {
            if (templates.TryGetValue(prefab, out GameObject go) && go != null) return go;
            GearItem item = GearItem.InstantiateGearItem(prefab);
            if (item == null) throw new Exception("Couldn't load " + prefab);
            go = item.gameObject;
            go.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(go);
            templates[prefab] = go;
            return go;
        }
    }
}
