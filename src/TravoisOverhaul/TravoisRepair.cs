using System;
using System.Collections.Generic;
using Il2Cpp;
using Il2CppTLD.Gear;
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
                tools[i] = ToolChoice(ToolNames[i]);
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

        // Use the real tool prefab, not our hidden copy. The game adds each choice's alternate tools and only
        // skips ones that are the same object, so a copy makes the base knife or hatchet show up twice.
        private static ToolsItem ToolChoice(string prefab)
        {
            GameObject go = Template(prefab);
            ToolsItem tool = go.GetComponent<ToolsItem>();
            if (tool == null) tool = go.GetComponentInChildren<ToolsItem>(true);
            if (tool == null) throw new Exception(prefab + " has no ToolsItem");
            try
            {
                AlternateTools alt = go.GetComponent<AlternateTools>();
                if (alt == null) alt = go.GetComponentInChildren<AlternateTools>(true);
                var list = alt != null ? alt.GetAlternateTools() : null;
                if (list != null)
                {
                    var altList = list.TryCast<Il2CppSystem.Collections.Generic.List<GameObject>>();
                    int altCount = altList != null ? altList.Count : 0;
                    for (int i = 0; i < altCount; i++)
                    {
                        GameObject a = altList[i];
                        if (a == null || SpawnRegion.GetPrefabNameFromInstanceName(a.name) != prefab) continue;
                        ToolsItem real = a.GetComponent<ToolsItem>();
                        if (real == null) real = a.GetComponentInChildren<ToolsItem>(true);
                        if (real != null)
                        {
                            TravoisOverhaulMod.Debug("[TravoisOverhaul] Travois repair tool choice " + prefab + " uses the prefab " + a.name);
                            return real;
                        }
                    }
                }
                TravoisOverhaulMod.Debug("[TravoisOverhaul] Travois repair tool choice " + prefab + " has no matching prefab in its alternates, using the copy");
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Warning("Couldn't get the " + prefab + " prefab for travois repair: " + e.Message);
            }
            return tool;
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
    

        // ToolsList.RefreshTools also adds the tools of the item's Cleanable, Sharpenable and Harvest
        // components, and adds an empty "no tool" entry when one of those doesn't require a tool. The travois
        // seems to have one of them, which let the repair go ahead with no knife or hatchet. For the travois,
        // drop those empty entries whenever the repair requires a tool, so only owned knives and hatchets count.
        internal static void AfterRefreshTools(ToolsList toolsList, IRepairable repairable, GearItem gearItem)
        {
            try
            {
                if (toolsList == null || gearItem == null) return;
                if (SpawnRegion.GetPrefabNameFromInstanceName(gearItem.name) != TravoisPrefab) return;
                Apply(gearItem);
                Repairable ours = gearItem.m_Repairable;
                bool requiresTool = Allowed && ours != null && ours.m_RequiresToolToRepair;
                var tools = toolsList.m_Tools;
                if (tools == null) return;
                string before = DescribeTools(tools);
                int removed = 0;
                int duplicatesRemoved = 0;
                if (requiresTool)
                {
                    for (int i = tools.Count - 1; i >= 0; i--)
                    {
                        GameObject t = tools[i];
                        if (t == null || t.Pointer == IntPtr.Zero)
                        {
                            tools.RemoveAt(i);
                            removed++;
                        }
                    }
                    int duplicates = 0;
                    var seen = new HashSet<IntPtr>();
                    for (int i = tools.Count - 1; i >= 0; i--)
                    {
                        GameObject t = tools[i];
                        if (t == null || t.Pointer == IntPtr.Zero) continue;
                        if (!seen.Add(t.Pointer))
                        {
                            tools.RemoveAt(i);
                            duplicates++;
                        }
                    }
                    removed += duplicates;
                    if (removed > 0) RebuildToolsUI(toolsList, tools.Count);
                    duplicatesRemoved = duplicates;
                }
                if (Settings.settings != null && Settings.settings.Debug)
                {
                    // GetComponentInParent throws a verification exception in this interop build, so walk up instead
                    Panel_Inventory_Examine panel = FindPanel(toolsList.transform);
                    string mode = panel != null ? (panel.m_IsGenericRepair ? "generic" : "normal") : "unknown";
                    TravoisOverhaulMod.Debug("[TravoisOverhaul] Travois repair tools list: requires tool " + requiresTool +
                        ", entries before [" + before + "], removed " + (removed - duplicatesRemoved) + " no-tool entries, removed " + duplicatesRemoved + " duplicates, entries after [" + DescribeTools(tools) +
                        "], tools list active " + toolsList.gameObject.activeInHierarchy +
                        ", selected " + SelectedName(toolsList) + ", repair mode " + mode + ", " + DescribeComponents(gearItem) + ", player tools [" + DescribePlayerTools(ours) + "]");
                }
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Error("Couldn't fix the travois repair tool list: " + e);
            }
        }

        private static void RebuildToolsUI(ToolsList toolsList, int count)
        {
            ScrollList scroll = toolsList.m_ToolScrollList;
            if (scroll != null)
            {
                scroll.CreateList(count);
                var objects = scroll.m_ScrollObjects;
                var tools = toolsList.m_Tools;
                if (objects != null)
                {
                    for (int i = 0; i < count && i < objects.Count; i++)
                    {
                        GameObject obj = objects[i];
                        GameObject tool = tools[i];
                        if (obj == null || tool == null) continue;
                        UITexture tex = obj.GetComponent<UITexture>();
                        if (tex == null) tex = obj.GetComponentInChildren<UITexture>(true);
                        GearItem gi = tool.GetComponent<GearItem>();
                        if (tex != null && gi != null) tex.mainTexture = Utils.GetInventoryIconTexture(gi);
                    }
                }
                if (count > 0 && scroll.m_TargetIndex >= count) scroll.SetTargetIndex(0, false);
            }
            bool missing = count == 0;
            if (toolsList.m_ToolMissing != null) toolsList.m_ToolMissing.SetActive(missing);
            if (scroll != null) scroll.gameObject.SetActive(!missing);
            if (toolsList.m_Tool_ConditionSprite != null) toolsList.m_Tool_ConditionSprite.gameObject.SetActive(!missing);
            if (toolsList.m_Tool_Condition_Label != null && toolsList.m_Tool_Condition_Label.transform.parent != null)
                toolsList.m_Tool_Condition_Label.transform.parent.gameObject.SetActive(!missing);
            if (toolsList.m_Button_ToolIncrease != null) toolsList.m_Button_ToolIncrease.SetActive(!missing);
            if (toolsList.m_Button_ToolDecrease != null) toolsList.m_Button_ToolDecrease.SetActive(!missing);
            toolsList.RefreshSelectedActionTool();
        }

        private static string DescribeTools(Il2CppSystem.Collections.Generic.List<GameObject> tools)
        {
            string s = "";
            for (int i = 0; i < tools.Count; i++)
            {
                GameObject t = tools[i];
                s += (i > 0 ? ", " : "") + (t != null && t.Pointer != IntPtr.Zero ? t.name : "null (no tool)");
            }
            return s;
        }

        private static string DescribeComponents(GearItem gi)
        {
            string clean = gi.m_Cleanable != null ? "yes, requires tool " + gi.m_Cleanable.m_RequiresToolToClean : "none";
            string sharp = gi.m_Sharpenable != null ? "yes, requires tool " + gi.m_Sharpenable.m_RequiresToolToSharpen : "none";
            Sharpenable sharpComp = gi.GetComponent<Sharpenable>();
            if (gi.m_Sharpenable == null && sharpComp != null) sharp = "yes (component), requires tool " + sharpComp.m_RequiresToolToSharpen;
            string harvest = "none";
            if (gi.m_Harvest != null)
            {
                harvest = "yes, required tools " + (gi.m_Harvest.m_RequiredTools != null ? gi.m_Harvest.m_RequiredTools.Length : 0);
            }
            return "Cleanable " + clean + ", Sharpenable " + sharp + ", Harvest " + harvest;
        }

        private static string DescribePlayerTools(Repairable r)
        {
            try
            {
                Inventory inv = GameManager.GetInventoryComponent();
                if (inv == null || r == null) return "unknown";
                var filtered = r.GetFilteredRepairToolChoices();
                if (filtered == null) return "unknown";
                var found = new Il2CppSystem.Collections.Generic.List<GearItem>();
                var seen = new HashSet<string>();
                string s = "";
                for (int i = 0; i < filtered.Count; i++)
                {
                    ToolsItem t = filtered[i];
                    if (t == null) continue;
                    string name = SpawnRegion.GetPrefabNameFromInstanceName(t.name);
                    if (!seen.Add(name)) continue;
                    inv.GearInInventory(t.gameObject.name, found);
                    for (int j = 0; j < found.Count; j++)
                    {
                        GearItem g = found[j];
                        if (g == null) continue;
                        s += (s.Length > 0 ? ", " : "") + g.name + (g.IsWornOut() ? " (worn out)" : "");
                    }
                }
                return s;
            }
            catch (Exception e)
            {
                return "error " + e.Message;
            }
        }

        private static Panel_Inventory_Examine FindPanel(Transform t)
        {
            for (int i = 0; t != null && i < 12; i++, t = t.parent)
            {
                Panel_Inventory_Examine p = t.GetComponent<Panel_Inventory_Examine>();
                if (p != null) return p;
            }
            return null;
        }

        private static string SelectedName(ToolsList toolsList)
        {
            try
            {
                GameObject sel = toolsList.GetSelectedTool();
                if (sel == null || sel.Pointer == IntPtr.Zero) return "none";
                ToolsItem t = sel.GetComponent<ToolsItem>();
                return sel.name + (t != null ? " (time x" + t.m_CraftingAndRepairTimeModifier + ")" : "");
            }
            catch (Exception e) { return "error " + e.Message; }
        }

        internal static void LogRepairClick(Panel_Inventory_Examine panel)
        {
            try
            {
                if (Settings.settings == null || !Settings.settings.Debug || panel == null) return;
                GearItem gi = panel.GearItem;
                if (gi == null || SpawnRegion.GetPrefabNameFromInstanceName(gi.name) != TravoisPrefab) return;
                ToolsList list = panel.m_IsGenericRepair ? panel.m_GenericRepairToolsList : panel.m_RepairToolsList;
                int count = list != null ? list.GetToolsCount() : -1;
                string entries = list != null && list.m_Tools != null ? DescribeTools(list.m_Tools) : "";
                TravoisOverhaulMod.Debug("[TravoisOverhaul] Travois REPAIR pressed: gear repair " + panel.m_GearItemRepair +
                    ", generic " + panel.m_IsGenericRepair + ", tools " + count + " [" + entries + "], selected " +
                    (list != null ? SelectedName(list) : "none") + (count > 1 ? ", should open the tool selector" : ", starts with the only tool"));
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Error("Couldn't log the travois repair click: " + e);
            }
        }

        private static string lastLabelSkip;

        // With no knife or hatchet, vanilla names only the first tool choice ("REQUIRES HUNTING KNIFE").
        // Say that either one works instead. Called after UpdateRepairLabels and every frame from the panel's Update.
        internal static void FixRequiredToolLabel(Panel_Inventory_Examine panel, string from)
        {
            try
            {
                if (panel == null) return;
                GearItem gi = panel.GearItem;
                if (gi == null || SpawnRegion.GetPrefabNameFromInstanceName(gi.name) != TravoisPrefab) return;
                if (!Allowed) { LabelSkip(from, "repair not allowed"); return; }
                if (panel.m_IsGenericRepair) { LabelSkip(from, "generic repair"); return; }
                UILabel label = panel.m_RequiresToolLabel;
                if (label == null) { LabelSkip(from, "no label"); return; }
                string text = label.text;
                if (text == "REQUIRES KNIFE OR HATCHET") return;
                // only replace the vanilla "requires <tool>" message, not the missing materials one
                if (string.IsNullOrEmpty(text) || text.IndexOf("REQUIRES", StringComparison.OrdinalIgnoreCase) < 0
                    || text.IndexOf("KNIFE", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    LabelSkip(from, "label text '" + text + "', gear repair " + panel.m_GearItemRepair + ", label active " + label.gameObject.activeInHierarchy);
                    return;
                }
                ToolsList list = panel.m_RepairToolsList;
                int owned = 0;
                if (list != null && list.m_Tools != null)
                    for (int i = 0; i < list.m_Tools.Count; i++)
                    {
                        GameObject t = list.m_Tools[i];
                        if (t != null && t.Pointer != IntPtr.Zero) owned++;
                    }
                if (owned > 0) { LabelSkip(from, "owned tools " + owned + ", label '" + text + "'"); return; }
                label.text = "REQUIRES KNIFE OR HATCHET";
                lastLabelSkip = null;
                TravoisOverhaulMod.Debug("[TravoisOverhaul] Travois repair label (" + from + "): '" + text + "' -> '" + label.text + "'");
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Error("Couldn't change the travois required tool message: " + e);
            }
        }

        private static void LabelSkip(string from, string reason)
        {
            if (Settings.settings == null || !Settings.settings.Debug) return;
            string line = from + ": " + reason;
            if (line == lastLabelSkip) return;
            lastLabelSkip = line;
            TravoisOverhaulMod.Debug("[TravoisOverhaul] Travois repair label not changed, " + line);
        }
    }
}
