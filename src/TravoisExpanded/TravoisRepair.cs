using System;
using System.Collections.Generic;
using Il2Cpp;
using Il2CppTLD.Gear;
using UnityEngine;

namespace TravoisExpanded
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
                    Configure(repairable);
                }
                else if (configured.Contains(repairable.Pointer))
                {
                    Configure(repairable);
                }
                gi.m_Repairable = repairable;
            }
            catch (Exception e)
            {
                failed = true;
                MelonLoader.MelonLogger.Error("Couldn't set up travois repair: " + e);
            }
        }

        private static void Configure(Repairable repairable)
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
                            return real;
                        }
                    }
                }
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
                int removed = 0;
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

        // With no knife or hatchet, vanilla names only the first tool choice ("REQUIRES HUNTING KNIFE").
        // Say that either one works instead. Called after UpdateRepairLabels and every frame from the panel's Update.
        internal static void FixRequiredToolLabel(Panel_Inventory_Examine panel)
        {
            try
            {
                if (panel == null) return;
                GearItem gi = panel.GearItem;
                if (gi == null || SpawnRegion.GetPrefabNameFromInstanceName(gi.name) != TravoisPrefab) return;
                if (!Allowed) return;
                if (panel.m_IsGenericRepair) return;
                UILabel label = panel.m_RequiresToolLabel;
                if (label == null) return;
                string text = label.text;
                if (text == "REQUIRES KNIFE OR HATCHET") return;
                // only replace the vanilla "requires <tool>" message, not the missing materials one
                if (string.IsNullOrEmpty(text) || text.IndexOf("REQUIRES", StringComparison.OrdinalIgnoreCase) < 0
                    || text.IndexOf("KNIFE", StringComparison.OrdinalIgnoreCase) < 0) return;
                ToolsList list = panel.m_RepairToolsList;
                int owned = 0;
                if (list != null && list.m_Tools != null)
                    for (int i = 0; i < list.m_Tools.Count; i++)
                    {
                        GameObject t = list.m_Tools[i];
                        if (t != null && t.Pointer != IntPtr.Zero) owned++;
                    }
                if (owned > 0) return;
                label.text = "REQUIRES KNIFE OR HATCHET";
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Error("Couldn't change the travois required tool message: " + e);
            }
        }
    }
}
