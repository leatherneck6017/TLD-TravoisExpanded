using System;
using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace TravoisHaul
{
    // The cancel prompt on the progress bar sits in the corner where the stamina ring is, and hauling shows the
    // stamina ring. While our haul or lowering runs, the prompt is centered horizontally, at the same height.
    // The visible prompt is found by its "Cancel" label, because the progress bar's own legend is the hidden console one.
    internal static class CancelLegend
    {
        // extra horizontal shift from the screen center, in NGUI units (the UI is 1080 units tall on every screen)
        private const float CenterOffsetX = 0f;

        private static Transform moved;
        private static Vector3 originalLocal;
        private static Vector3 targetWorld;
        private static bool hasTarget;
        private static bool logged;
        private static bool loggedLate;
        private static bool candidatesLogged;
        private static float searchTimer;
        private static readonly List<(Behaviour Component, bool Enabled)> disabled = new List<(Behaviour, bool)>();
        private static readonly List<(UIRect Rect, UIRect.AnchorUpdate Mode)> anchorModes = new List<(UIRect, UIRect.AnchorUpdate)>();

        // Called every frame while the haul runs, and again after the legend's own LateUpdate.
        internal static void Update()
        {
            try
            {
                if (moved == null)
                {
                    // the prompt can appear a frame or two after the bar opens
                    searchTimer -= Time.unscaledDeltaTime;
                    if (searchTimer > 0f) return;
                    searchTimer = 0.25f;
                    Transform found = FindCancelPrompt();
                    if (found == null) return;
                    moved = found;
                    originalLocal = found.localPosition;
                    logged = false;
                    loggedLate = false;
                    hasTarget = false;
                    FreeFromAnchors(found);
                }

                Transform legend = moved;
                Transform parent = legend.parent;
                if (parent == null) return;

                Vector3 before = legend.position;
                if (!hasTarget)
                {
                    // the UI root is centered on screen, so its x is the horizontal center
                    UIRoot root = legend.GetComponentInParent<UIRoot>();
                    float centerX = root != null ? root.transform.position.x : 0f;
                    float scale = root != null ? root.transform.lossyScale.x : parent.lossyScale.x;
                    targetWorld = new Vector3(centerX + CenterOffsetX * scale, before.y, before.z);
                    // center the prompt itself, not its pivot, in case the pivot isn't in the middle
                    float visualX = VisualCenterX(legend);
                    targetWorld.x += before.x - visualX;
                    hasTarget = true;
                }

                Apply();

                if (!logged)
                {
                    logged = true;
                    MelonLogger.Msg($"[TravoisHaul] Cancel prompt '{Path(legend)}': world {before} -> {legend.position}, target x {targetWorld.x:0.###}, screen {Screen.width}x{Screen.height}, components: {Components(legend)}");
                }
            }
            catch (Exception e)
            {
                MelonLogger.Error("Couldn't move the cancel prompt: " + e);
            }
        }

        // After NGUI's own updates, in case something put the prompt back.
        internal static void LateUpdate()
        {
            if (moved == null || !hasTarget) return;
            try
            {
                Vector3 before = moved.position;
                Apply();
                if (!loggedLate)
                {
                    loggedLate = true;
                    MelonLogger.Msg($"[TravoisHaul] Cancel prompt after layout: world {before} -> {moved.position}");
                }
            }
            catch (Exception e)
            {
                MelonLogger.Error("Couldn't keep the cancel prompt centered: " + e);
            }
        }

        private static void Apply()
        {
            Vector3 p = moved.position;
            if (Mathf.Abs(p.x - targetWorld.x) > 0.0001f)
                moved.position = new Vector3(targetWorld.x, p.y, p.z);
        }

        internal static void Restore()
        {
            candidatesLogged = false;
            searchTimer = 0f;
            if (moved == null) return;
            try
            {
                moved.localPosition = originalLocal;
                foreach (var a in anchorModes)
                    if (a.Rect != null) a.Rect.updateAnchors = a.Mode;
                foreach (var c in disabled)
                    if (c.Component != null) c.Component.enabled = c.Enabled;
                MelonLogger.Msg($"[TravoisHaul] Cancel prompt '{moved.name}' put back at {originalLocal}");
            }
            catch (Exception e)
            {
                MelonLogger.Error("Couldn't put the cancel prompt back: " + e);
            }
            anchorModes.Clear();
            disabled.Clear();
            moved = null;
            hasTarget = false;
        }

        // Finds active labels reading "Cancel" under the progress bar and the HUD, logs them all once, and returns
        // the container of the visible one.
        private static Transform FindCancelPrompt()
        {
            string cancelText = Localization.Get("GAMEPLAY_Cancel");
            var labels = new List<UILabel>();
            var panel = InterfaceManager.GetPanel<Panel_GenericProgressBar>();
            if (panel != null && panel.IsEnabled()) CollectLabels(panel.transform, cancelText, labels);
            if (InterfaceManager.TryGetPanel<Panel_HUD>(out Panel_HUD hud) && hud != null) CollectLabels(hud.transform, cancelText, labels);

            var candidates = new List<(UILabel Label, Transform Container)>();
            foreach (UILabel label in labels)
            {
                Transform container = PromptContainer(label.transform);
                bool dup = false;
                foreach (var c in candidates)
                    if (c.Container.Pointer == container.Pointer) dup = true;
                if (!dup) candidates.Add((label, container));
            }

            Transform pick = null;
            foreach (var c in candidates)
            {
                if (!c.Container.gameObject.activeInHierarchy) continue;
                // the progress bar's own legend is the console one, which isn't shown on mouse and keyboard
                if (Path(c.Container).Contains("Console_Button_Legend")) continue;
                pick = c.Container;
                break;
            }

            if (!candidatesLogged && candidates.Count > 0)
            {
                candidatesLogged = true;
                MelonLogger.Msg($"[TravoisHaul] Cancel prompt candidates ({candidates.Count}), looking for '{cancelText}':");
                foreach (var c in candidates)
                    MelonLogger.Msg($"[TravoisHaul]   '{Path(c.Container)}' active {c.Container.gameObject.activeInHierarchy}, world {c.Container.position}, label '{c.Label.text}'{(pick != null && pick.Pointer == c.Container.Pointer ? " <- chosen" : "")}");
            }
            return pick;
        }

        private static void CollectLabels(Transform root, string cancelText, List<UILabel> into)
        {
            var labels = root.GetComponentsInChildren<UILabel>(true);
            if (labels == null) return;
            for (int i = 0; i < labels.Length; i++)
            {
                UILabel label = labels[i];
                if (label == null || string.IsNullOrEmpty(label.text)) continue;
                string text = label.text.Trim();
                if (text.Equals("Cancel", StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrEmpty(cancelText) && text.Equals(cancelText.Trim(), StringComparison.OrdinalIgnoreCase)))
                    into.Add(label);
            }
        }

        // The topmost parent that belongs to the prompt: a legend, prompt or cancel object, but never a panel or the HUD root.
        private static Transform PromptContainer(Transform label)
        {
            Transform best = label;
            for (Transform t = label; t != null; t = t.parent)
            {
                string n = t.name;
                if (t.GetComponent<UIRoot>() != null || n.StartsWith("Panel_") || n.StartsWith("Camera") || n == "Anchor" && t.parent != null && t.parent.name.StartsWith("Camera"))
                    break;
                if (n.IndexOf("Legend", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Prompt", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Cancel", StringComparison.OrdinalIgnoreCase) >= 0)
                    best = t;
            }
            return best;
        }

        // Anchors and UIAnchor would pull the prompt back to its corner, so switch them off until the haul ends.
        private static void FreeFromAnchors(Transform legend)
        {
            for (Transform t = legend; t != null; t = t.parent)
            {
                UIAnchor anchor = t.GetComponent<UIAnchor>();
                if (anchor != null && anchor.enabled)
                {
                    disabled.Add((anchor, true));
                    anchor.enabled = false;
                }
                UIRect rect = t.GetComponent<UIRect>();
                if (rect != null && rect.isAnchored && rect.updateAnchors == UIRect.AnchorUpdate.OnUpdate)
                {
                    anchorModes.Add((rect, rect.updateAnchors));
                    rect.updateAnchors = UIRect.AnchorUpdate.OnEnable;
                }
                if (t.GetComponent<UIRoot>() != null) break;
            }
        }

        private static float VisualCenterX(Transform legend)
        {
            UIWidget widget = legend.GetComponent<UIWidget>();
            if (widget == null) widget = legend.GetComponentInChildren<UIWidget>();
            if (widget != null)
            {
                Vector3[] corners = widget.worldCorners;
                if (corners != null && corners.Length >= 4) return (corners[0].x + corners[2].x) * 0.5f;
            }
            return legend.position.x;
        }

        private static string Path(Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        private static string Components(Transform legend)
        {
            var names = new List<string>();
            for (Transform t = legend; t != null; t = t.parent)
            {
                foreach (Component c in t.GetComponents<Component>())
                {
                    if (c == null) continue;
                    string n = c.GetIl2CppType().Name;
                    if (n == "UIAnchor" || n == "UITable" || n == "UIRect" || c.TryCast<UIRect>() != null || n.Contains("Anchor"))
                        names.Add(t.name + ":" + n + (c.TryCast<UIRect>() != null ? $"(anchored {c.TryCast<UIRect>().isAnchored}, {c.TryCast<UIRect>().updateAnchors})" : ""));
                }
                if (t.GetComponent<UIRoot>() != null) break;
            }
            return names.Count > 0 ? string.Join(", ", names) : "no anchors or tables";
        }
    }
}
