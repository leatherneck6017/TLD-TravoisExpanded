using System;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace TravoisOverhaul
{
    // The travois gear item doesn't offer REPAIR in the inventory. Give it a Repairable with the travois
    // repair cost and let the vanilla repair flow do the rest.
    internal static class TravoisRepair
    {
        private const string TravoisPrefab = "GEAR_Travois";
        private static readonly string[] MaterialNames = { "GEAR_LeatherHideDried", "GEAR_MapleSaplingDried" };
        private static readonly string[] ToolNames = { "GEAR_Knife", "GEAR_Hatchet" };

        private static readonly Dictionary<string, GameObject> templates = new Dictionary<string, GameObject>();
        private static readonly HashSet<IntPtr> configured = new HashSet<IntPtr>();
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
                if (repairable == null) repairable = gi.GetComponent<Repairable>();
                if (!Allowed)
                {
                    if (repairable != null && configured.Contains(repairable.Pointer)) gi.m_Repairable = null;
                    return;
                }
                if (repairable == null)
                {
                    repairable = gi.gameObject.AddComponent<Repairable>();
                    configured.Add(repairable.Pointer);
                }
                // a Repairable added earlier may have been cached before it was configured, so configure any
                // travois Repairable that doesn't require a tool yet
                if (!repairable.m_RequiresToolToRepair || repairable.m_RepairToolChoices == null || repairable.m_RepairToolChoices.Length == 0)
                {
                    configured.Add(repairable.Pointer);
                    Configure(repairable, gi);
                }
                else if (configured.Contains(repairable.Pointer))
                {
                    Configure(repairable, gi);
                }
                gi.m_Repairable = repairable;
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
                GameObject go = Template(ToolNames[i]);
                ToolsItem tool = go.GetComponent<ToolsItem>();
                if (tool == null) tool = go.GetComponentInChildren<ToolsItem>(true);
                if (tool == null) throw new Exception(ToolNames[i] + " has no ToolsItem");
                tools[i] = tool;
            }
            repairable.m_RequiredGear = materials;
            repairable.m_RequiredGearUnits = units;
            repairable.m_RepairToolChoices = tools;
            repairable.m_RequiresToolToRepair = true;
            // the filtered tool list is built once and cached, so drop it and let it rebuild from the new choices
            repairable.m_FilteredRepairToolChoices = null;
            repairable.m_ConditionIncrease = Mathf.Clamp(Settings.settings.RepairCondition, 5, 100);
            repairable.m_RepairConditionCap = 100f;
            repairable.m_DurationMinutes = Mathf.Clamp(Settings.settings.RepairMinutes, 5, 240);
            if (repairable.m_RepairAudio == null) repairable.m_RepairAudio = "";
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

        internal static void LogPanel(Panel_Inventory_Examine panel)
        {
            try
            {
                if (Settings.settings == null || !Settings.settings.Debug || panel == null) return;
                GearItem gi = panel.GearItem;
                if (gi == null || SpawnRegion.GetPrefabNameFromInstanceName(gi.name) != TravoisPrefab) return;
                Repairable r = gi.m_Repairable;
                if (r == null)
                {
                    TravoisOverhaulMod.Debug("[TravoisOverhaul] Travois repair panel: no Repairable on " + gi.name);
                    return;
                }
                string choices = "";
                if (r.m_RepairToolChoices != null)
                    for (int i = 0; i < r.m_RepairToolChoices.Length; i++)
                    {
                        ToolsItem t = r.m_RepairToolChoices[i];
                        choices += (i > 0 ? ", " : "") + (t != null ? t.name : "null");
                    }
                string materials = "";
                if (r.m_RequiredGear != null)
                    for (int i = 0; i < r.m_RequiredGear.Length; i++)
                    {
                        GearItem m = r.m_RequiredGear[i];
                        int units = r.m_RequiredGearUnits != null && i < r.m_RequiredGearUnits.Length ? r.m_RequiredGearUnits[i] : -1;
                        materials += (i > 0 ? ", " : "") + units + "x " + (m != null ? m.name : "null");
                    }
                int filtered = -1;
                string filteredNames = "";
                var list = r.GetFilteredRepairToolChoices();
                if (list != null)
                {
                    filtered = list.Count;
                    for (int i = 0; i < list.Count; i++)
                        filteredNames += (i > 0 ? ", " : "") + (list[i] != null ? list[i].name : "null");
                }
                TravoisOverhaulMod.Debug($"[TravoisOverhaul] Travois repair panel: {gi.name}, requires tool {r.m_RequiresToolToRepair}, tool choices [{choices}], filtered tools {filtered} [{filteredNames}], materials [{materials}], +{r.m_ConditionIncrease}%, {r.m_DurationMinutes} min");
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Error("Couldn't log the travois repair panel: " + e);
            }
        }
    }
}
