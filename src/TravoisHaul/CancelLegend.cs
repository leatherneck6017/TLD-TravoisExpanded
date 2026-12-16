using System;
using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace TravoisHaul
{
    // The cancel prompt on the progress bar sits in the corner where the stamina bar is, and hauling shows the
    // stamina bar. While our haul or lowering runs, the prompt is centered horizontally, at the same height.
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
        private static readonly List<(Behaviour Component, bool Enabled)> disabled = new List<(Behaviour, bool)>();
        private static readonly List<(UIRect Rect, UIRect.AnchorUpdate Mode)> anchorModes = new List<(UIRect, UIRect.AnchorUpdate)>();

        // Called every frame while the haul runs, and again after the legend's own LateUpdate.
        internal static void Update()
        {
            try
            {
                Transform legend = LegendTransform();
                if (legend == null) return;
                if (moved == null || moved.Pointer != legend.Pointer)
                {
                    Restore();
                    moved = legend;
                    originalLocal = legend.localPosition;
                    logged = false;
                    loggedLate = false;
                    hasTarget = false;
                    FreeFromAnchors(legend);
                }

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

        private static Transform LegendTransform()
        {
            var panel = InterfaceManager.GetPanel<Panel_GenericProgressBar>();
            if (panel == null || !panel.IsEnabled()) return null;
            ButtonLegendContainer container = panel.m_ButtonLegendContainer;
            if (container == null) return null;
            if (container.m_ButtonLegend != null) return container.m_ButtonLegend.transform;
            if (container.m_ButtonLegendParent != null) return container.m_ButtonLegendParent.transform;
            return null;
        }
    }
}
