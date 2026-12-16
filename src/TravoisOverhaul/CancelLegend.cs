using System;
using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace TravoisOverhaul
{
    // The cancel prompt on the progress bar sits in the corner where the stamina ring is, and hauling shows the
    // stamina ring. While our haul or lowering runs, the prompt is centered horizontally, at the same height.
    // The visible prompt is found by its "Cancel" label, because the progress bar's own legend is the hidden console one.
    // After the first find the container is cached, so it's moved in the same frame the bar opens or resumes.
    internal static class CancelLegend
    {
        // extra horizontal shift from the screen center, in NGUI units (the UI is 1080 units tall on every screen)
        private const float CenterOffsetX = 0f;

        // the prompt being moved during the current haul
        private static Transform moved;
        private static Vector3 originalLocal;
        private static Vector3 targetWorld;
        private static bool hasTarget;
        private static bool logged;
        private static bool loggedLate;
        private static int barFrame = -1;

        // remembered across hauls
        private static Transform cached;
        private static string cachedPath;
        private static bool candidatesLogged; // first find per session only
        private static bool cacheLogged;

        // alpha hidden as a fallback, put back with the rest
        private static readonly List<(UIRect Rect, float Alpha)> hiddenAlphas = new List<(UIRect, float)>();
        private static readonly List<(Behaviour Component, bool Enabled)> disabled = new List<(Behaviour, bool)>();
        private static readonly List<(UIRect Rect, UIRect.AnchorUpdate Mode)> anchorModes = new List<(UIRect, UIRect.AnchorUpdate)>();
        // if the prompt was still on screen when the haul ended, its position goes back once it's hidden
        private static Transform pendingRestore;
        private static Vector3 pendingLocal;
        private static readonly List<(UIRect Rect, UIRect.AnchorUpdate Mode)> pendingAnchors = new List<(UIRect, UIRect.AnchorUpdate)>();
        private static readonly List<(Behaviour Component, bool Enabled)> pendingDisabled = new List<(Behaviour, bool)>();

        // Called right after our progress bar is launched, before the frame is drawn.
        internal static bool HasPendingRestore => !ReferenceEquals(pendingRestore, null);

        internal static void BarOpened()
        {
            barFrame = Time.frameCount;
            Update();
        }

        // Called every frame while the haul runs, and again after layout.
        internal static void Update()
        {
            try
            {
                FinishPendingRestore();
                if (moved == null)
                {
                    Transform found = ResolveCached();
                    if (found == null) found = FindCancelPrompt();
                    if (found == null) return;
                    moved = found;
                    // if the last haul hasn't put it back yet, it's still centered, so keep the saved original spot
                    if (pendingRestore != null && pendingRestore.Pointer == found.Pointer)
                    {
                        originalLocal = pendingLocal;
                        pendingRestore = null;
                        // they're still switched off, so hand them to this haul to put back when it ends
                        anchorModes.AddRange(pendingAnchors);
                        disabled.AddRange(pendingDisabled);
                        pendingAnchors.Clear();
                        pendingDisabled.Clear();
                    }
                    else
                    {
                        FinishPendingRestore(true);
                        originalLocal = found.localPosition;
                    }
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

                // Fallback: if the prompt is on screen and not centered yet after its first visible frame,
                // hide it until it's centered.
                bool wasOff = Mathf.Abs(before.x - targetWorld.x) > 0.0001f;
                if (wasOff && legend.gameObject.activeInHierarchy && Time.frameCount > barFrame && hiddenAlphas.Count == 0)
                    Hide(legend);

                Apply();

                if (hiddenAlphas.Count > 0 && Mathf.Abs(legend.position.x - targetWorld.x) <= 0.0001f)
                    ShowHidden();

                if (!logged)
                {
                    logged = true;
                    MelonLogger.Msg($"[TravoisOverhaul] Cancel prompt '{Path(legend)}': world {before} -> {legend.position}, target x {targetWorld.x:0.###}, screen {Screen.width}x{Screen.height}, components: {Components(legend)}");
                }
            }
            catch (Exception e)
            {
                MelonLogger.Error("Couldn't move the cancel prompt: " + e);
            }
        }

        // After NGUI's own updates, in case something put the prompt back or enabled it later in the frame.
        internal static void LateUpdate()
        {
            if (!Haul.Running)
            {
                FinishPendingRestore();
                return;
            }
            try
            {
                Update();
                if (moved == null || !hasTarget) return;
                Vector3 before = moved.position;
                Apply();
                if (hiddenAlphas.Count > 0 && Mathf.Abs(moved.position.x - targetWorld.x) <= 0.0001f)
                    ShowHidden();
                if (!loggedLate)
                {
                    loggedLate = true;
                    MelonLogger.Msg($"[TravoisOverhaul] Cancel prompt after layout: world {before} -> {moved.position}");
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
            FinishPendingRestore();
            if (moved == null)
            {
                ShowHidden();
                return;
            }
            try
            {
                if (moved.gameObject.activeInHierarchy)
                {
                    // putting it back while it's still drawn would flash it in the corner, so wait until it's hidden
                    pendingRestore = moved;
                    pendingLocal = originalLocal;
                    // anchors go back together with the position, or they'd pull it to the corner while it's still drawn
                    pendingAnchors.AddRange(anchorModes);
                    pendingDisabled.AddRange(disabled);
                }
                else
                {
                    PutAnchorsBack();
                    moved.localPosition = originalLocal;
                    ShowHidden();
                }
                MelonLogger.Msg($"[TravoisOverhaul] Cancel prompt '{moved.name}' put back at {originalLocal}{(pendingRestore != null ? " (once it's hidden)" : "")}");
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

        private static void FinishPendingRestore(bool force = false)
        {
            if (pendingRestore == null)
            {
                // destroyed in the meantime
                if (!ReferenceEquals(pendingRestore, null)) { pendingRestore = null; ShowHidden(); }
                return;
            }
            if (Haul.Running && !force) return;
            if (!force && pendingRestore.gameObject.activeInHierarchy) return;
            foreach (var a in pendingAnchors)
                if (a.Rect != null) a.Rect.updateAnchors = a.Mode;
            foreach (var c in pendingDisabled)
                if (c.Component != null) c.Component.enabled = c.Enabled;
            pendingAnchors.Clear();
            pendingDisabled.Clear();
            pendingRestore.localPosition = pendingLocal;
            pendingRestore = null;
            ShowHidden();
        }

        private static void PutAnchorsBack()
        {
            foreach (var a in anchorModes)
                if (a.Rect != null) a.Rect.updateAnchors = a.Mode;
            foreach (var c in disabled)
                if (c.Component != null) c.Component.enabled = c.Enabled;
        }

        private static Transform ResolveCached()
        {
            if (cached != null) return cached;
            if (string.IsNullOrEmpty(cachedPath)) return null;
            Transform found = FindByPath(cachedPath);
            if (found != null)
            {
                cached = found;
                if (!cacheLogged) { cacheLogged = true; MelonLogger.Msg($"[TravoisOverhaul] Cancel prompt cache re-resolved '{cachedPath}'"); }
            }
            return found;
        }

        // walks the children directly, so inactive objects are found too
        private static Transform FindByPath(string path)
        {
            string[] parts = path.Split('/');
            var roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            if (roots == null) return null;
            for (int r = 0; r < roots.Length; r++)
            {
                if (roots[r] == null || roots[r].name != parts[0]) continue;
                Transform t = roots[r].transform;
                for (int i = 1; i < parts.Length && t != null; i++)
                    t = ChildNamed(t, parts[i]);
                if (t != null) return t;
            }
            return null;
        }

        private static Transform ChildNamed(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c != null && c.name == name) return c;
            }
            return null;
        }

        // Finds active labels reading "Cancel" under the progress bar and the HUD, logs them all on the first find
        // of the session, and returns the container of the visible one.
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
                MelonLogger.Msg($"[TravoisOverhaul] Cancel prompt candidates ({candidates.Count}), looking for '{cancelText}':");
                foreach (var c in candidates)
                    MelonLogger.Msg($"[TravoisOverhaul]   '{Path(c.Container)}' active {c.Container.gameObject.activeInHierarchy}, world {c.Container.position}, label '{c.Label.text}'{(pick != null && pick.Pointer == c.Container.Pointer ? " <- chosen" : "")}");
            }
            if (pick != null)
            {
                cached = pick;
                cachedPath = Path(pick);
            }
            return pick;
        }

        private static void Hide(Transform legend)
        {
            UIRect rect = legend.GetComponent<UIPanel>();
            if (rect == null) rect = legend.GetComponent<UIWidget>();
            if (rect == null) rect = legend.GetComponentInChildren<UIWidget>();
            if (rect == null) return;
            hiddenAlphas.Add((rect, rect.alpha));
            rect.alpha = 0f;
            MelonLogger.Msg($"[TravoisOverhaul] Cancel prompt '{legend.name}' hidden until it's centered");
        }

        private static void ShowHidden()
        {
            foreach (var h in hiddenAlphas)
                if (h.Rect != null) h.Rect.alpha = h.Alpha;
            hiddenAlphas.Clear();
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
