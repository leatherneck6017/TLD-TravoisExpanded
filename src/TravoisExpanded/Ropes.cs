using System;
using System.Collections.Generic;
using System.Linq;
using Il2Cpp;
using Il2CppTLD.BigCarry;
using UnityEngine;

namespace TravoisExpanded
{
    // A deployed rope climb, reduced to what hauling needs.
    internal class RopeClimb
    {
        internal Rope Rope;
        internal RopeAnchorPoint Anchor;
        internal Transform Dismount;   // where the player stands after climbing up, if the ledge has one
        internal Vector3 Top;
        internal Vector3 Bottom;
        internal Vector3 LowerEnd; // where the climb really ends: the spline end, or where the rope goes into the terrain
        internal string LowerEndNote;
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
        private const float SlopeMargin = 4f;        // degrees on top of the travois's own slope limit, for sampling noise
        private const float FallbackSlopeAngle = 35f; // vanilla's travois slope limit, used if the travois doesn't give one
        private const float MaxSlopeAngle = 80f;
        internal const float MaxHeightDiff = 4f;  // how far up or down from a rope end something can be and still count
        internal const float SameTopDistance = 1.5f; // rope tops closer than this belong to the same climb
        private const float AnchorSearchDistance = 8f; // how far from an anchor to look for its rope top

        // Scanning the scene for ropes and ledges is slow, so the ropes are found once per scene. Whether each one can
        // be used is checked on every call, which is cheap.
        private static List<RopeClimb> cached;
        private static List<RopeClimb> usable = new List<RopeClimb>();
        private static string cachedScene;
        private static RopeLedge[] cachedLedges;
        private static RopeClimbPoint[] cachedClimbPoints;
        private static string lastSummary;

        internal static void Invalidate()
        {
            cached = null;
        }

        // Called once the scene has finished loading, so the first rope anchor or travois menu doesn't pay for the scan.
        internal static void Preload()
        {
            string scene = GameManager.m_ActiveScene;
            if (cached != null && cachedScene == scene) return;
            cached = Build();
            cachedScene = scene;
            lastSummary = null;
        }

        // Some climbs have their rope switched off even though it's there and can be climbed, and the anchor's
        // deployed flag can be wrong too. So a rope also counts when one of its climb or ledge access points is on,
        // since the game turns those off while a rope isn't deployed.
        internal static List<RopeClimb> All()
        {
            string scene = GameManager.m_ActiveScene;
            if (cached == null || cachedScene != scene)
            {
                cached = Build();
                cachedScene = scene;
                lastSummary = null;
            }
            usable.Clear();
            var summary = new System.Text.StringBuilder();
            foreach (var c in cached)
            {
                if (c.Rope == null) continue;
                bool active = c.Rope.gameObject.activeInHierarchy;
                bool access = !active && AccessOn(c.Rope);
                if (active || access) usable.Add(c);
                if (Settings.settings != null && Settings.settings.Debug)
                    summary.Append($" [{c.Rope.name} at {c.Top}, active {active}, climb access on {access}, anchor deployed {(c.Anchor != null ? c.Anchor.m_RopeDeployed.ToString() : "no anchor")}, top ground {c.TopGround}, lower end {c.LowerEnd}{c.LowerEndNote}, bottom ground {c.BottomGround}, {(active || access ? "used" : "skipped")}]");
            }
            if (summary.Length > 0)
            {
                string text = $"Ropes in {scene}: {usable.Count} usable of {cached.Count}." + summary;
                if (text != lastSummary)
                {
                    lastSummary = text;
                    TravoisExpandedMod.Debug(text);
                }
            }
            return usable;
        }

        private static Transform DismountPoint(RopeLedge ledge)
        {
            if (ledge.m_DismountPoint != null) return ledge.m_DismountPoint;
            if (ledge.m_LedgeAccess != null && ledge.m_LedgeAccess.m_ExitPoint != null) return ledge.m_LedgeAccess.m_ExitPoint;
            return null;
        }

        private static Transform StandPoint(RopeLedge ledge) => DismountPoint(ledge) ?? ledge.transform;

        private static bool Same(Component a, Component b) => a != null && b != null && a.Pointer == b.Pointer;

        private static bool On(Component c) => c != null && c.gameObject.activeInHierarchy;

        private static bool AccessOn(Rope rope)
        {
            if (cachedClimbPoints != null)
            {
                foreach (var p in cachedClimbPoints)
                    if (p != null && Same(p.m_Rope, rope) && On(p)) return true;
            }
            if (cachedLedges != null)
            {
                foreach (var l in cachedLedges)
                {
                    if (l == null) continue;
                    bool linked = Same(l.m_Rope, rope) || (l.m_RopeAccess != null && Same(l.m_RopeAccess.m_Rope, rope));
                    if (!linked) continue;
                    if (On(l.m_RopeAccess) || On(l.m_LedgeAccess)) return true;
                }
            }
            return false;
        }

        private static List<RopeClimb> Build()
        {
            var list = new List<RopeClimb>();
            // ledges can be switched off while nobody is on the rope, so look at inactive ones too
            cachedLedges = UnityEngine.Object.FindObjectsOfType<RopeLedge>(true);
            cachedClimbPoints = UnityEngine.Object.FindObjectsOfType<RopeClimbPoint>(true);
            var ledges = cachedLedges;
            foreach (Rope rope in UnityEngine.Object.FindObjectsOfType<Rope>(true))
            {
                if (rope == null || rope.m_Spline == null) continue;
                Vector3 a = rope.m_Spline.GetPositionOnSpline(0f);
                Vector3 b = rope.m_Spline.GetPositionOnSpline(1f);
                var climb = new RopeClimb { Rope = rope };
                if (a.y >= b.y) { climb.Top = a; climb.Bottom = b; }
                else { climb.Top = b; climb.Bottom = a; }

                climb.Anchor = RopeAnchorPoint.LookupAnchorPointFromRope(rope);
                // a climb can have a ledge at the bottom too, tied to the same rope, so only use a ledge near the top
                RopeLedge match = null;
                float matchDist = 6f;
                foreach (RopeLedge ledge in ledges)
                {
                    if (ledge == null) continue;
                    Transform stand = StandPoint(ledge);
                    if (Mathf.Abs(stand.position.y - climb.Top.y) > MaxHeightDiff) continue;
                    if (ledge.m_Rope != null && ledge.m_Rope.Pointer == rope.Pointer)
                    {
                        match = ledge;
                        break;
                    }
                    // a ledge tied to the other rope object of the same climb still sits at this rope's top
                    float d = Vector3.Distance(ledge.transform.position, climb.Top);
                    if (d < matchDist) { matchDist = d; match = ledge; }
                }
                if (match != null) climb.Dismount = DismountPoint(match);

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
                climb.LowerEnd = RealLowerEnd(rope, climb, out string note);
                climb.LowerEndNote = note;
                // step back from the lower end away from the cliff
                Vector3 bottomRef = climb.LowerEnd - climb.AwayFromEdge * 1f;
                climb.BottomGround = BottomGroundAt(bottomRef, climb.LowerEnd);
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
                if (d > bestDist || Mathf.Abs(pos.y - end.y) > MaxHeightDiff) continue;
                best = c;
                bestDist = d;
            }
            return best;
        }

        internal static RopeClimb ByTop(List<RopeClimb> climbs, Vector3 top)
        {
            foreach (var c in climbs)
                if (Vector3.Distance(c.Top, top) < SameTopDistance)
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
            TravoisExpandedMod.Debug($"Looking for a spot at the {end}: starting from {origin} ({source})");
            float minNormalY = MinNormalY(travois, end);

            // at the bottom, the spot the travois started from is fine even if it's steep, as long as everything else checks out
            if (!top && HaulState.TryGetBottomSpot(travois.GUID, climb.Top, out Vector3 startPos, out Quaternion startRot))
            {
                float side = Vector3.Distance(Flat(startPos), Flat(origin));
                if (side > MaxSideways)
                    TravoisExpandedMod.Debug($"Remembered bottom spot {startPos} is {side:0.00} m sideways from the ledge end, not used");
                else if (ValidateLanding(startPos, origin, climb, drop, player: GameManager.GetPlayerTransform(), travois: travois.transform, out string startBad, minNormalY, checkSlope: false))
                {
                    pos = startPos;
                    rot = startRot;
                    TravoisExpandedMod.Debug($"Chose {startPos} at the bottom, spot: remembered start spot");
                    return true;
                }
                else
                    TravoisExpandedMod.Debug($"Remembered bottom spot {startPos} failed the landing check: {startBad}");
            }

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
                if (hit.normal.y < minNormalY) { Reject(label, TooSteep(hit.normal.y, minNormalY)); continue; }
                // the anchor's rock is often the same collider as the ledge floor, so judge by shape: a spot on the rock
                // stands higher than the floor around it, while open floor is level with its surroundings
                if (top && climb.Anchor != null && OnRaisedSpot(hit.point, c.Dir, player, travois.transform, out string raised))
                { Reject(label, raised); continue; }

                Vector3 flatDir = Flat(c.Dir).normalized;
                Quaternion facing = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.LookRotation(flatDir, Vector3.up);
                if (!Clear(hit, facing, drop, player, travois.transform, out string blocker))
                { Reject(label, "blocked by " + blocker); continue; }

                Vector3 finalPos = hit.point;
                Quaternion finalRot = facing;
                bool moved = false;
                if (drop != null)
                {
                    if (!drop.TryFindDropPositionAndAngle(hit.point, facing, out Vector3 found, out Quaternion foundRot))
                    { Reject(label, "the game's drop test refused it"); continue; }
                    if (Mathf.Abs(found.y - origin.y) > MaxHigher + 0.5f
                        || (climb.Anchor != null && Vector3.Distance(Flat(found), Flat(anchorPos)) < 1.5f))
                    { Reject(label, $"the drop test moved it to {found}"); continue; }
                    finalPos = found;
                    finalRot = foundRot;
                    moved = (found - hit.point).sqrMagnitude > 0.0001f;
                }

                // the game's drop test can shift the spot, so check where it would really land
                string used = moved ? "drop-test" : "candidate";
                if (!ValidateLanding(finalPos, origin, climb, drop, player, travois.transform, out string bad, minNormalY))
                {
                    Reject(label, $"{used} spot {finalPos} failed the landing check: {bad}");
                    if (!moved) continue;
                    used = "candidate";
                    finalPos = hit.point;
                    finalRot = facing;
                    if (!ValidateLanding(finalPos, origin, climb, drop, player, travois.transform, out bad, minNormalY))
                    {
                        Reject(label, $"candidate spot {finalPos} failed the landing check too: {bad}");
                        continue;
                    }
                }

                pos = finalPos;
                rot = finalRot;
                TravoisExpandedMod.Debug($"Chose {finalPos} at the {end} ({label}, score {c.Score:0.00}), spot: {used}, source: {source}, surface: {hit.collider.name}");
                return true;
            }
            TravoisExpandedMod.Debug($"No valid spot at the {end} after {candidates.Count} candidates, spot: none");
            return false;
        }


        // The travois's own slope limit (the smaller of its climb and downhill limits, which other mods can change),
        // plus a small margin. Falls back to vanilla's 35 degrees.
        private static float MinNormalY(TravoisBigCarryItem travois, string end)
        {
            float climb = 0f, down = 0f;
            try
            {
                TravoisMovement m = travois.m_TravoisMovement;
                if (m != null) { climb = m.m_MaxSlopeClimbAngle; down = m.m_MaxSlopeDownhillAngle; }
            }
            catch (Exception) { }
            bool climbOk = ValidAngle(climb), downOk = ValidAngle(down);
            float limit;
            string from;
            if (climbOk && downOk) { limit = Mathf.Min(climb, down); from = $"travois climb {climb:0.#}°, downhill {down:0.#}°"; }
            else if (climbOk || downOk) { limit = climbOk ? climb : down; from = $"travois {(climbOk ? "climb" : "downhill")} {limit:0.#}°"; }
            else { limit = FallbackSlopeAngle; from = "fallback, travois gave no slope limit"; }
            float angle = Mathf.Min(limit + SlopeMargin, MaxSlopeAngle);
            TravoisExpandedMod.Debug($"Slope limit at the {end}: {angle:0.0}° ({from}, +{SlopeMargin:0.#}° margin)");
            return Mathf.Cos(angle * Mathf.Deg2Rad);
        }

        private static bool ValidAngle(float a) => !float.IsNaN(a) && a > 0f && a < 90f;

        private static string TooSteep(float normalY, float minNormalY)
        {
            float slope = Mathf.Acos(Mathf.Clamp(normalY, -1f, 1f)) * Mathf.Rad2Deg;
            float limit = Mathf.Acos(Mathf.Clamp(minNormalY, -1f, 1f)) * Mathf.Rad2Deg;
            return $"too steep ({slope:0.0}° > limit {limit:0.0}°)";
        }

        private const float MaxSideways = 5f;
        private const float TravoisHeight = 1.5f;

        // Final say on where the travois would land: on ground, above the terrain, near the ledge end, level enough,
        // and with room for the whole travois.
        private static bool ValidateLanding(Vector3 pos, Vector3 origin, RopeClimb climb, TravoisDropSettings drop, Transform player, Transform travois, out string why, float minNormalY, bool checkSlope = true)
        {
            why = null;
            float side = Vector3.Distance(Flat(pos), Flat(origin));
            if (side > MaxSideways) { why = $"{side:0.00} m sideways from the ledge end"; return false; }
            float dy = pos.y - origin.y;
            if (dy > MaxHigher) { why = $"{dy:0.00} m higher than the ledge end"; return false; }
            if (dy < -MaxLower) { why = $"{-dy:0.00} m below the ledge end"; return false; }

            if (!Surface(pos, pos.y + 0.5f, 2f, player, travois, climb.Anchor, out RaycastHit ground, out string noGround))
            { why = "no ground below it (" + noGround + ")"; return false; }
            if (pos.y - ground.point.y > 0.5f) { why = $"floating {pos.y - ground.point.y:0.00} m above the ground"; return false; }
            if (checkSlope && ground.normal.y < minNormalY) { why = "ground " + TooSteep(ground.normal.y, minNormalY); return false; }
            if (UnderTerrain(pos, out string under)) { why = under; return false; }

            if (!ClearTall(pos, ground, Facing(ground, pos, origin), drop, player, travois, out string blocker))
            { why = "blocked by " + blocker; return false; }
            // a ceiling or overhang right above it
            var above = Physics.RaycastAll(pos + Vector3.up * 0.3f, Vector3.up, TravoisHeight, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (above != null)
            {
                foreach (RaycastHit h in above)
                {
                    Collider col = h.collider;
                    if (col == null || IsMine(col.transform, player) || IsMine(col.transform, travois)) continue;
                    if (col.GetComponentInParent<Rope>() != null) continue;
                    why = $"ceiling {h.distance + 0.3f:0.00} m above it ({col.name})";
                    return false;
                }
            }
            return true;
        }

        private static Quaternion Facing(RaycastHit ground, Vector3 pos, Vector3 origin)
        {
            Vector3 flatDir = Flat(pos - origin);
            if (flatDir.sqrMagnitude < 0.0001f) flatDir = Vector3.forward;
            return Quaternion.FromToRotation(Vector3.up, ground.normal) * Quaternion.LookRotation(flatDir.normalized, Vector3.up);
        }

        // Mirrors TravoisBigCarryItem.IsTravoisUnderTerrain, which the game runs on load and which sends a flagged
        // travois to the surface or the lost and found. Same ray, layers and TerrainCollider test, but for a candidate spot.
        private const int TerrainCheckMask = 0x100C1B41; // layers 0, 6, 8, 9, 11, 12, 18, 19, 28

        private static bool UnderTerrain(Vector3 pos, out string why)
        {
            why = null;
            var hits = Physics.RaycastAll(pos + Vector3.up * 1000f, Vector3.down, 999f, TerrainCheckMask, QueryTriggerInteraction.UseGlobal);
            if (hits == null) return false;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || col.gameObject.GetComponent<TerrainCollider>() == null) continue;
                why = $"under the terrain ({hits[i].point.y - pos.y:0.00} m of terrain above it, {col.name})";
                return true;
            }
            return false;
        }

        // Like Clear, but the box covers the travois from just above the ground up to its full height.
        private static bool ClearTall(Vector3 pos, RaycastHit ground, Quaternion facing, TravoisDropSettings drop, Transform player, Transform travois, out string blocker)
        {
            const float bottom = 0.1f;
            float top = TravoisHeight + 0.1f;
            Vector3 center = pos + Vector3.up * ((bottom + top) * 0.5f);
            return ClearBox(center, (top - bottom) * 0.5f, ground, facing, drop, player, travois, out blocker);
        }

        private static void Reject(string label, string reason) => TravoisExpandedMod.Debug($"  rejected {label}: {reason}");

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
                if (InAnchor(col, anchor)) { why = "the ground there belongs to the anchor (" + col.name + ")"; return false; }
                hit = h;
                return true;
            }
            why = "nothing solid under it";
            return false;
        }

        private static bool Clear(RaycastHit ground, Quaternion facing, TravoisDropSettings drop, Transform player, Transform travois, out string blocker)
        {
            // the box floats above the ground so the ground itself doesn't count
            Vector3 center = ground.point + ground.normal * 0.65f;
            return ClearBox(center, 0.35f, ground, facing, drop, player, travois, out blocker);
        }

        // True if nothing but the ground, the player, the travois or the rope is inside the box.
        private static bool ClearBox(Vector3 center, float halfHeight, RaycastHit ground, Quaternion facing, TravoisDropSettings drop, Transform player, Transform travois, out string blocker)
        {
            blocker = null;
            float width = drop != null ? drop.Width : 1f;
            float length = drop != null ? drop.Length : 2f;
            Vector3 half = new Vector3(width * 0.5f + 0.1f, halfHeight, length * 0.5f + 0.1f);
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

        // Only the anchor object itself and what's attached to it. The rock it's mounted on is usually the whole ledge
        // floor, so counting that rock (or anything sharing its parent) threw out every spot on open ground.
        private static bool InAnchor(Collider col, RopeAnchorPoint anchor)
        {
            if (anchor == null) return col.GetComponent<RopeAnchorPoint>() != null;
            Transform at = anchor.transform;
            Transform ct = col.transform;
            return ct == at || ct.IsChildOf(at);
        }

        private const float RaisedBy = 0.45f;

        // True when the spot sits on something that rises above the ground beside it, like the top of the anchor rock.
        private static bool OnRaisedSpot(Vector3 spot, Vector3 dir, Transform player, Transform travois, out string why)
        {
            why = null;
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3[] offsets = { dir * 1.2f, -dir * 1.2f, side * 1.2f, -side * 1.2f };
            int lower = 0, sampled = 0;
            foreach (Vector3 o in offsets)
            {
                if (!GroundHeight(spot + o, spot.y + 3f, player, travois, out float y)) continue;
                sampled++;
                if (spot.y - y > RaisedBy) lower++;
            }
            if (sampled >= 2 && lower * 2 >= sampled)
            {
                why = $"on a raised spot, {lower} of {sampled} nearby points are more than {RaisedBy:0.00} m lower";
                return true;
            }
            return false;
        }

        private static bool GroundHeight(Vector3 point, float fromY, Transform player, Transform travois, out float y)
        {
            y = 0f;
            var hits = Physics.RaycastAll(new Vector3(point.x, fromY, point.z), Vector3.down, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null) return false;
            float best = float.MinValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || IsMine(col.transform, player) || IsMine(col.transform, travois)) continue;
                if (col.GetComponentInParent<Rope>() != null) continue;
                if (hits[i].point.y > best) { best = hits[i].point.y; found = true; }
            }
            y = best;
            return found;
        }

        // The rope the player uses, found from the anchor so the ledge and anchor lookups line up with it.
        internal static RopeClimb ForAnchor(RopeAnchorPoint anchor)
        {
            if (anchor == null) return null;
            var climbs = All();
            foreach (var c in climbs)
                if (c.Anchor != null && c.Anchor.Pointer == anchor.Pointer) return c;
            foreach (var c in climbs)
            {
                if (anchor.m_Rope != null && c.Rope.Pointer == anchor.m_Rope.Pointer) return c;
                if (anchor.m_RopeShort != null && c.Rope.Pointer == anchor.m_RopeShort.Pointer) return c;
            }
            return ClosestTop(climbs, anchor.transform.position);
        }

        private static RopeClimb ClosestTop(List<RopeClimb> climbs, Vector3 p)
        {
            RopeClimb best = null;
            float bestDist = AnchorSearchDistance;
            foreach (var c in climbs)
            {
                float d = Vector3.Distance(c.Top, p);
                if (d < bestDist) { bestDist = d; best = c; }
            }
            return best;
        }

        // The usable rope whose top is closest to this anchor, if one is within a few meters.
        internal static RopeClimb NearAnchorTop(RopeAnchorPoint anchor)
        {
            if (anchor == null) return null;
            return ClosestTop(All(), anchor.transform.position);
        }

        private static Vector3 GroundAt(Vector3 near, Vector3 fallback)
        {
            if (NearestGroundHit(near + Vector3.up * 1f, 6f, Physics.DefaultRaycastLayers, null, 0f, out Vector3 best)) return best;
            PlayerManager pm = GameManager.GetPlayerManagerComponent();
            if (pm != null && pm.GetStickToGroundPosition(near + Vector3.up * 2f, out Vector3 g)) return g;
            return fallback;
        }

        // Ground at the bottom: start a little above the lower end, only look a few meters down, and don't accept
        // a surface far below the rope end or one the game would call under the terrain.
        private static Vector3 BottomGroundAt(Vector3 near, Vector3 lowerEnd)
        {
            const float maxDrop = 4f;
            int mask = Physics.DefaultRaycastLayers | TerrainCheckMask;
            if (NearestGroundHit(near + Vector3.up * 1.5f, 1.5f + maxDrop, mask, lowerEnd, maxDrop, out Vector3 best)) return best;
            PlayerManager pm = GameManager.GetPlayerManagerComponent();
            if (pm != null && pm.GetStickToGroundPosition(near + Vector3.up * 2f, out Vector3 g)
                && g.y >= lowerEnd.y - maxDrop && !UnderTerrain(g + Vector3.up * 0.05f, out _)) return g;
            return lowerEnd;
        }

        // The closest surface straight down that isn't the player or a rope. With a lower end given, it also skips
        // surfaces far below it and ones under the terrain.
        private static bool NearestGroundHit(Vector3 start, float range, int mask, Vector3? lowerEnd, float maxDrop, out Vector3 best)
        {
            var hits = Physics.RaycastAll(start, Vector3.down, range, mask, QueryTriggerInteraction.Ignore);
            Transform player = GameManager.GetPlayerTransform();
            float bestDist = float.MaxValue;
            best = Vector3.zero;
            bool found = false;
            if (hits != null)
            {
                for (int i = 0; i < hits.Length; i++)
                {
                    RaycastHit h = hits[i];
                    if (h.collider == null || IsMine(h.collider.transform, player) || h.collider.GetComponentInParent<Rope>() != null) continue;
                    if (lowerEnd != null && (h.point.y < lowerEnd.Value.y - maxDrop || UnderTerrain(h.point + Vector3.up * 0.05f, out _))) continue;
                    if (h.distance < bestDist) { bestDist = h.distance; best = h.point; found = true; }
                }
            }
            return found;
        }

        // The spline can run on past the ground the rope really ends at (into a cave or under the map), so the climb's
        // lower end is the lowest point along the spline that's still above the terrain. Walks down from the top in
        // steps of about 1 m and stops at the first point the game's own under-terrain check would flag.
        private static Vector3 RealLowerEnd(Rope rope, RopeClimb climb, out string note)
        {
            note = "";
            var spline = rope.m_Spline;
            float length = spline.Length;
            Vector3 a = spline.GetPositionOnSpline(0f);
            bool topIsZero = (a - climb.Top).sqrMagnitude < 0.0001f;
            int steps = Mathf.Clamp(Mathf.CeilToInt(length), 2, 400);
            Vector3 last = climb.Top;
            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps;
                float param = topIsZero ? t : 1f - t;
                Vector3 p = spline.GetPositionOnSpline(param);
                if (UnderTerrain(p, out string why))
                {
                    float lo = (float)(i - 1) / steps, hi = t;
                    for (int k = 0; k < 6; k++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        Vector3 m = spline.GetPositionOnSpline(topIsZero ? mid : 1f - mid);
                        if (UnderTerrain(m, out _)) hi = mid; else { lo = mid; last = m; }
                    }
                    note = $" (spline {length:0.0} m, end {climb.Bottom} is under the terrain, {why})";
                    return last;
                }
                last = p;
            }
            note = $" (spline {length:0.0} m, spline end {climb.Bottom})";
            return climb.Bottom;
        }

        internal static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
