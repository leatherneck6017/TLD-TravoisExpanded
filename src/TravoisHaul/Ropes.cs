using System.Collections.Generic;
using System.Linq;
using Il2Cpp;
using Il2CppTLD.BigCarry;
using UnityEngine;

namespace TravoisHaul
{
    // A deployed rope climb, reduced to what hauling needs.
    internal class RopeClimb
    {
        internal Rope Rope;
        internal RopeAnchorPoint Anchor;
        internal Transform Dismount;   // where the player stands after climbing up, if the ledge has one
        internal Vector3 Top;
        internal Vector3 Bottom;
        internal Vector3 TopGround;    // ground where the player ends up at the top
        internal Vector3 BottomGround; // and at the bottom
        internal Vector3 AwayFromEdge; // flat direction from the bottom of the rope toward the top and the ledge

        internal float Length
        {
            get
            {
                float straight = Vector3.Distance(Top, Bottom);
                float spline = Rope.m_Spline != null ? Rope.m_Spline.Length : straight;
                // the spline includes slack, but never trust it past a sensible range
                return Mathf.Clamp(spline, straight, straight * 2f);
            }
        }
    }

    internal static class Ropes
    {
        private const float MaxHigher = 0.75f;   // a landing spot can't sit higher than where the player dismounts
        private const float MaxLower = 1.0f;     // or drop away below it
        private const float MinSlopeNormalY = 0.82f;

        // Ropes that aren't deployed are inactive, and FindObjectsOfType skips inactive objects.
        internal static List<RopeClimb> All()
        {
            var list = new List<RopeClimb>();
            var ledges = UnityEngine.Object.FindObjectsOfType<RopeLedge>();
            foreach (Rope rope in UnityEngine.Object.FindObjectsOfType<Rope>())
            {
                if (rope == null || rope.m_Spline == null) continue;
                Vector3 a = rope.m_Spline.GetPositionOnSpline(0f);
                Vector3 b = rope.m_Spline.GetPositionOnSpline(1f);
                var climb = new RopeClimb { Rope = rope };
                if (a.y >= b.y) { climb.Top = a; climb.Bottom = b; }
                else { climb.Top = b; climb.Bottom = a; }

                climb.Anchor = RopeAnchorPoint.LookupAnchorPointFromRope(rope);
                foreach (RopeLedge ledge in ledges)
                {
                    if (ledge == null || ledge.m_Rope == null || ledge.m_Rope.Pointer != rope.Pointer) continue;
                    if (ledge.m_DismountPoint != null) climb.Dismount = ledge.m_DismountPoint;
                    else if (ledge.m_LedgeAccess != null && ledge.m_LedgeAccess.m_ExitPoint != null) climb.Dismount = ledge.m_LedgeAccess.m_ExitPoint;
                    break;
                }

                Vector3 away = Flat(climb.Top - climb.Bottom);
                if (climb.Anchor != null)
                {
                    // the anchor sits back on the ledge, which beats guessing from the rope's lean
                    Vector3 toAnchor = Flat(climb.Anchor.transform.position - climb.Top);
                    if (toAnchor.sqrMagnitude > 0.09f) away = toAnchor;
                }
                if (away.sqrMagnitude < 0.0001f) away = Vector3.forward;
                climb.AwayFromEdge = away.normalized;

                Vector3 topRef = climb.Dismount != null ? climb.Dismount.position : climb.Top + climb.AwayFromEdge * 1.5f;
                climb.TopGround = GroundAt(topRef, climb.Top);
                climb.BottomGround = GroundAt(climb.Bottom - climb.AwayFromEdge * 1f, climb.Bottom);
                list.Add(climb);
            }
            return list;
        }

        internal static RopeClimb Nearest(List<RopeClimb> climbs, Vector3 pos, bool top, float reach)
        {
            RopeClimb best = null;
            float bestDist = reach;
            foreach (var c in climbs)
            {
                Vector3 end = top ? c.TopGround : c.BottomGround;
                float d = Vector3.Distance(Flat(pos), Flat(end));
                if (d > bestDist || Mathf.Abs(pos.y - end.y) > 4f) continue;
                best = c;
                bestDist = d;
            }
            return best;
        }

        internal static RopeClimb ByTop(List<RopeClimb> climbs, Vector3 top)
        {
            foreach (var c in climbs)
                if (Vector3.Distance(c.Top, top) < 1.5f)
                    return c;
            return null;
        }

        private class Candidate
        {
            internal Vector3 Point;
            internal Vector3 Dir;
            internal float Radius;
            internal float Score;
        }

        // Looks for a landing spot on a ring around where the player stands at that end of the climb.
        // Surface comes from a raycast down, the spot has to be clear, and the game's own drop test has the last word.
        internal static bool TryFindSpot(TravoisBigCarryItem travois, RopeClimb climb, bool top, out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            TravoisDropSettings drop = travois.m_TravoisDropSettings;
            Vector3 origin = top ? climb.TopGround : climb.BottomGround;
            string end = top ? "top" : "bottom";
            string source = top
                ? (climb.Dismount != null ? "ledge dismount point" : "rope top plus an offset (no ledge found)")
                : "rope bottom";
            Vector3 along = climb.AwayFromEdge; // bottom to top, toward the ledge
            Vector3 anchorPos = climb.Anchor != null ? climb.Anchor.transform.position : Vector3.zero;
            TravoisHaulMod.Debug($"Looking for a spot at the {end}: starting from {origin} ({source})");

            var candidates = new List<Candidate>();
            float[] radii = { 2.25f, 3f, 3.75f, 1.75f, 4.5f };
            foreach (float r in radii)
            {
                for (int deg = 0; deg < 360; deg += 30)
                {
                    Vector3 dir = Quaternion.Euler(0f, deg, 0f) * along;
                    float dot = Vector3.Dot(dir, along);
                    float score = Mathf.Abs(r - 2.5f) * 0.4f;
                    if (top)
                    {
                        // toward the ledge edge is the wrong way, sideways is best, the anchor side is fine until it gets close
                        if (dot < 0f) score += -dot * 3f;
                        score += Mathf.Abs(dot) * 0.3f;
                    }
                    else
                    {
                        // away from the wall is best
                        if (dot > 0f) score += dot * 3f;
                    }
                    Vector3 point = origin + dir * r;
                    if (climb.Anchor != null)
                    {
                        float da = Vector3.Distance(Flat(point), Flat(anchorPos));
                        if (da < 3f) score += (3f - da) * 1.2f;
                    }
                    candidates.Add(new Candidate { Point = point, Dir = dir, Radius = r, Score = score });
                }
            }

            Transform player = GameManager.GetPlayerTransform();
            foreach (Candidate c in candidates.OrderBy(x => x.Score))
            {
                string label = $"{c.Radius:0.0} m at {Mathf.Round(Mathf.Atan2(c.Dir.x, c.Dir.z) * Mathf.Rad2Deg)} deg";

                if (climb.Anchor != null && Vector3.Distance(Flat(c.Point), Flat(anchorPos)) < 1.5f)
                { Reject(label, "too close to the anchor"); continue; }
                if (Vector3.Distance(Flat(c.Point), Flat(climb.Top)) < 1.2f || Vector3.Distance(Flat(c.Point), Flat(climb.Bottom)) < 1.2f)
                { Reject(label, "under the rope"); continue; }

                if (!Surface(c.Point, origin.y + 2.5f, 6f, player, travois.transform, climb.Anchor, out RaycastHit hit, out string why))
                { Reject(label, why); continue; }
                float dy = hit.point.y - origin.y;
                if (dy > MaxHigher) { Reject(label, $"{dy:0.00} m higher than the start"); continue; }
                if (dy < -MaxLower) { Reject(label, $"{-dy:0.00} m below the start"); continue; }
                if (hit.normal.y < MinSlopeNormalY) { Reject(label, $"too steep (normal y {hit.normal.y:0.00})"); continue; }

                Vector3 flatDir = Flat(c.Dir).normalized;
                Quaternion facing = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.LookRotation(flatDir, Vector3.up);
                if (!Clear(hit, facing, drop, player, travois.transform, out string blocker))
                { Reject(label, "blocked by " + blocker); continue; }

                Vector3 finalPos = hit.point;
                Quaternion finalRot = facing;
                if (drop != null)
                {
                    if (!drop.TryFindDropPositionAndAngle(hit.point, facing, out Vector3 found, out Quaternion foundRot))
                    { Reject(label, "the game's drop test refused it"); continue; }
                    if (Mathf.Abs(found.y - origin.y) > MaxHigher + 0.5f
                        || (climb.Anchor != null && Vector3.Distance(Flat(found), Flat(anchorPos)) < 1.5f))
                    { Reject(label, $"the drop test moved it to {found}"); continue; }
                    finalPos = found;
                    finalRot = foundRot;
                }

                pos = finalPos;
                rot = finalRot;
                TravoisHaulMod.Debug($"Chose {finalPos} at the {end} ({label}, score {c.Score:0.00}), source: {source}, surface: {hit.collider.name}");
                return true;
            }
            TravoisHaulMod.Debug($"No valid spot at the {end} after {candidates.Count} candidates");
            return false;
        }

        private static void Reject(string label, string reason) => TravoisHaulMod.Debug($"  rejected {label}: {reason}");

        // The first surface under the point that isn't the player or the travois. The anchor's rock rejects the whole candidate.
        private static bool Surface(Vector3 point, float fromY, float range, Transform player, Transform travois, RopeAnchorPoint anchor, out RaycastHit hit, out string why)
        {
            hit = default;
            why = null;
            Vector3 start = new Vector3(point.x, fromY, point.z);
            var hits = Physics.RaycastAll(start, Vector3.down, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) { why = "no ground under it"; return false; }
            var sorted = new List<RaycastHit>();
            for (int i = 0; i < hits.Length; i++) sorted.Add(hits[i]);
            foreach (RaycastHit h in sorted.OrderBy(x => x.distance))
            {
                Collider col = h.collider;
                if (col == null || IsMine(col.transform, player) || IsMine(col.transform, travois)) continue;
                if (col.GetComponentInParent<Rope>() != null) continue;
                if (InAnchor(col, anchor)) { why = "the ground there is the anchor rock"; return false; }
                hit = h;
                return true;
            }
            why = "nothing solid under it";
            return false;
        }

        private static bool Clear(RaycastHit ground, Quaternion facing, TravoisDropSettings drop, Transform player, Transform travois, out string blocker)
        {
            blocker = null;
            float width = drop != null ? drop.Width : 1f;
            float length = drop != null ? drop.Length : 2f;
            // the box floats above the ground so the ground itself doesn't count
            Vector3 center = ground.point + ground.normal * 0.65f;
            Vector3 half = new Vector3(width * 0.5f + 0.1f, 0.35f, length * 0.5f + 0.1f);
            var hits = Physics.OverlapBox(center, half, facing, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null) return true;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i];
                if (c == null || c == ground.collider) continue;
                if (IsMine(c.transform, player) || IsMine(c.transform, travois)) continue;
                if (c.GetComponentInParent<Rope>() != null) continue;
                blocker = c.name;
                return false;
            }
            return true;
        }

        private static bool IsMine(Transform t, Transform root) => root != null && (t == root || t.IsChildOf(root));

        // On the anchor object, or on something the anchor object hangs from.
        private static bool InAnchor(Collider col, RopeAnchorPoint anchor)
        {
            if (col.GetComponentInParent<RopeAnchorPoint>() != null) return true;
            if (anchor == null) return false;
            Transform at = anchor.transform;
            Transform ct = col.transform;
            if (ct == at || ct.IsChildOf(at)) return true;
            // the rock the anchor is parented to, but not whatever big root sits above that
            Transform parent = at.parent;
            return parent != null && (ct == parent || ct.IsChildOf(parent)) && parent.childCount < 12;
        }

        private static Vector3 GroundAt(Vector3 near, Vector3 fallback)
        {
            var hits = Physics.RaycastAll(near + Vector3.up * 1f, Vector3.down, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Transform player = GameManager.GetPlayerTransform();
            float bestDist = float.MaxValue;
            Vector3 best = Vector3.zero;
            bool found = false;
            if (hits != null)
            {
                for (int i = 0; i < hits.Length; i++)
                {
                    RaycastHit h = hits[i];
                    if (h.collider == null || IsMine(h.collider.transform, player) || h.collider.GetComponentInParent<Rope>() != null) continue;
                    if (h.distance < bestDist) { bestDist = h.distance; best = h.point; found = true; }
                }
            }
            if (found) return best;
            PlayerManager pm = GameManager.GetPlayerManagerComponent();
            if (pm != null && pm.GetStickToGroundPosition(near + Vector3.up * 2f, out Vector3 g)) return g;
            return fallback;
        }

        internal static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
