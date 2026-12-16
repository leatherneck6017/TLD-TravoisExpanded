using System;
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
        private static bool logged;

        // Called every frame while the haul runs, since the legend can lay itself out again.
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
                }

                Transform parent = legend.parent;
                if (parent == null) return;
                // the UI root is centered on screen, so its x is the horizontal center
                UIRoot root = legend.GetComponentInParent<UIRoot>();
                float centerX = root != null ? root.transform.position.x : 0f;

                // center the prompt itself, not its pivot, in case the pivot isn't in the middle
                float visualX = legend.position.x;
                UIWidget widget = legend.GetComponent<UIWidget>();
                if (widget == null) widget = legend.GetComponentInChildren<UIWidget>();
                if (widget != null)
                {
                    Vector3[] corners = widget.worldCorners;
                    if (corners != null && corners.Length >= 4) visualX = (corners[0].x + corners[2].x) * 0.5f;
                }

                float scale = parent.lossyScale.x;
                float offsetUnits = scale != 0f ? CenterOffsetX * scale : CenterOffsetX;
                float shift = centerX + offsetUnits - visualX;
                Vector3 local = legend.localPosition;
                float localShift = scale != 0f ? shift / scale : shift;
                if (Mathf.Abs(localShift) > 0.01f)
                    legend.localPosition = new Vector3(local.x + localShift, local.y, local.z);

                if (!logged)
                {
                    logged = true;
                    TravoisHaulMod.Debug($"Cancel prompt '{legend.name}': original local position {originalLocal}, moved to {legend.localPosition}");
                }
            }
            catch (Exception e)
            {
                MelonLogger.Error("Couldn't move the cancel prompt: " + e);
            }
        }

        internal static void Restore()
        {
            if (moved == null) return;
            try
            {
                moved.localPosition = originalLocal;
                TravoisHaulMod.Debug($"Cancel prompt '{moved.name}' put back at {originalLocal}");
            }
            catch (Exception e)
            {
                MelonLogger.Error("Couldn't put the cancel prompt back: " + e);
            }
            moved = null;
            logged = false;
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
