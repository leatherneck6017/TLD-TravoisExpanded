using System;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace TravoisOverhaul
{
    // The cancel prompt on the progress bar sits in the corner where the stamina ring is, and hauling shows the
    // stamina ring. While our haul or lowering runs, the prompt is centered horizontally, at the same height.
    // The visible prompt is found by its "Cancel" label, because the progress bar's own legend is the hidden console one.
    // After the first find the container is cached, so it's moved in the same frame the bar opens or resumes.
    internal static class CancelLegend
    {
        private static Transform moved;
        private static Vector3 originalLocal;
        private static float targetX;
        private static bool hasTarget;

        // remembered across hauls, by reference and by path in case the object is recreated
        private static Transform cached;
        private static string cachedPath;

        private static readonly List<UIAnchor> disabled = new List<UIAnchor>();
        private static readonly List<UIRect> anchors = new List<UIRect>();

        // if the prompt was still on screen when the haul ended, its position goes back once it's hidden,
        // so it doesn't flash in the corner while the bar closes
        private static Transform pending;
        private static Vector3 pendingLocal;
        private static readonly List<UIAnchor> pendingDisabled = new List<UIAnchor>();
        private static readonly List<UIRect> pendingAnchors = new List<UIRect>();

        internal static bool HasPendingRestore => !ReferenceEquals(pending, null);

        // Called right after our progress bar is launched, before the frame is drawn.
        internal static void BarOpened() => Update();

        // Called every frame while the haul runs.
        internal static void Update()
        {
            try
            {
                FinishPending();
                if (moved == null && !Begin()) return;
                if (!hasTarget)
                {
                    // the UI root is centered on screen, so its x is the horizontal center.
                    // Center the prompt itself, not its pivot, in case the pivot isn't in the middle.
                    UIRoot root = moved.GetComponentInParent<UIRoot>();
                    targetX = (root != null ? root.transform.position.x : 0f) + moved.position.x - VisualCenterX(moved);
                    hasTarget = true;
                }
                Vector3 p = moved.position;
                if (Mathf.Abs(p.x - targetX) > 0.0001f) moved.position = new Vector3(targetX, p.y, p.z);
            }
            catch (Exception e) { MelonLoader.MelonLogger.Error("Couldn't move the cancel prompt: " + e); }
        }

        // Picks the prompt to move and frees it from its anchors.
        private static bool Begin()
        {
            Transform found = cached;
            if (found == null && !string.IsNullOrEmpty(cachedPath)) found = cached = FindByPath(cachedPath);
            if (found == null) found = FindCancelPrompt();
            if (found == null) return false;
            moved = found;
            if (pending != null && pending.Pointer == found.Pointer)
            {
                // the last haul hasn't put it back yet, so it's still centered: keep the saved original spot and anchors
                originalLocal = pendingLocal;
                pending = null;
                anchors.AddRange(pendingAnchors);
                disabled.AddRange(pendingDisabled);
                pendingAnchors.Clear();
                pendingDisabled.Clear();
            }
            else
            {
                FinishPending(true);
                originalLocal = found.localPosition;
                FreeFromAnchors(found);
            }
            hasTarget = false;
            return true;
        }

        // After NGUI's own updates, in case something put the prompt back.
        internal static void LateUpdate()
        {
            if (Haul.Running) Update();
            else FinishPending();
        }

        internal static void Restore()
        {
            FinishPending();
            if (moved == null) return;
            try
            {
                if (moved.gameObject.activeInHierarchy)
                {
                    // putting it back while it's still drawn would flash it in the corner, so wait until it's hidden
                    pending = moved;
                    pendingLocal = originalLocal;
                    pendingAnchors.AddRange(anchors);
                    pendingDisabled.AddRange(disabled);
                }
                else PutBack(moved, originalLocal, anchors, disabled);
            }
            catch (Exception e) { MelonLoader.MelonLogger.Error("Couldn't put the cancel prompt back: " + e); }
            anchors.Clear();
            disabled.Clear();
            moved = null;
        }

        private static void FinishPending(bool force = false)
        {
            if (pending == null) { pending = null; return; } // also forgets one destroyed in the meantime
            if (!force && (Haul.Running || pending.gameObject.activeInHierarchy)) return;
            PutBack(pending, pendingLocal, pendingAnchors, pendingDisabled);
            pendingAnchors.Clear();
            pendingDisabled.Clear();
            pending = null;
        }

        private static void PutBack(Transform legend, Vector3 local, List<UIRect> rects, List<UIAnchor> anchorsOff)
        {
            foreach (UIRect r in rects) if (r != null) r.updateAnchors = UIRect.AnchorUpdate.OnUpdate;
            foreach (UIAnchor a in anchorsOff) if (a != null) a.enabled = true;
            legend.localPosition = local;
        }

        // Finds active labels reading "Cancel" under the progress bar and the HUD, and returns the container of the visible one.
        private static Transform FindCancelPrompt()
        {
            string cancelText = Localization.Get("GAMEPLAY_Cancel");
            var labels = new List<UILabel>();
            var panel = InterfaceManager.GetPanel<Panel_GenericProgressBar>();
            if (panel != null && panel.IsEnabled()) CollectLabels(panel.transform, cancelText, labels);
            if (InterfaceManager.TryGetPanel<Panel_HUD>(out Panel_HUD hud) && hud != null) CollectLabels(hud.transform, cancelText, labels);

            foreach (UILabel label in labels)
            {
                Transform container = PromptContainer(label.transform);
                if (!container.gameObject.activeInHierarchy) continue;
                // the progress bar's own legend is the console one, which isn't shown on mouse and keyboard
                if (Path(container).Contains("Console_Button_Legend")) continue;
                cached = container;
                cachedPath = Path(container);
                return container;
            }
            return null;
        }

        private static void CollectLabels(Transform root, string cancelText, List<UILabel> into)
        {
            var labels = root.GetComponentsInChildren<UILabel>(true);
            if (labels == null) return;
            foreach (UILabel label in labels)
            {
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
                if (t.GetComponent<UIRoot>() != null || n.StartsWith("Panel_") || n.StartsWith("Camera")
                    || (n == "Anchor" && t.parent != null && t.parent.name.StartsWith("Camera"))) break;
                if (n.IndexOf("Legend", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Prompt", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Cancel", StringComparison.OrdinalIgnoreCase) >= 0) best = t;
            }
            return best;
        }

        // Anchors and UIAnchor would pull the prompt back to its corner, so switch them off until the haul ends.
        private static void FreeFromAnchors(Transform legend)
        {
            for (Transform t = legend; t != null; t = t.parent)
            {
                UIAnchor anchor = t.GetComponent<UIAnchor>();
                if (anchor != null && anchor.enabled) { disabled.Add(anchor); anchor.enabled = false; }
                UIRect rect = t.GetComponent<UIRect>();
                if (rect != null && rect.isAnchored && rect.updateAnchors == UIRect.AnchorUpdate.OnUpdate)
                {
                    anchors.Add(rect);
                    rect.updateAnchors = UIRect.AnchorUpdate.OnEnable;
                }
                if (t.GetComponent<UIRoot>() != null) break;
            }
        }

        // walks the children directly, so inactive objects are found too
        private static Transform FindByPath(string path)
        {
            string[] parts = path.Split('/');
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root == null || root.name != parts[0]) continue;
                Transform t = root.transform;
                for (int i = 1; i < parts.Length && t != null; i++) t = ChildNamed(t, parts[i]);
                if (t != null) return t;
            }
            return null;
        }

        private static Transform ChildNamed(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
                if (parent.GetChild(i) != null && parent.GetChild(i).name == name) return parent.GetChild(i);
            return null;
        }

        private static float VisualCenterX(Transform legend)
        {
            UIWidget widget = legend.GetComponent<UIWidget>();
            if (widget == null) widget = legend.GetComponentInChildren<UIWidget>();
            Vector3[] corners = widget != null ? widget.worldCorners : null;
            return corners != null && corners.Length >= 4 ? (corners[0].x + corners[2].x) * 0.5f : legend.position.x;
        }

        private static string Path(Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }
    }
}
