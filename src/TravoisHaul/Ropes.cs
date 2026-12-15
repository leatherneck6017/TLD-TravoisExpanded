using System.Collections.Generic;
using Il2Cpp;
using Il2CppTLD.BigCarry;
using UnityEngine;

namespace TravoisHaul
{
    // A deployed rope climb, reduced to what hauling needs.
    internal class RopeClimb
    {
        internal Rope Rope;
        internal Vector3 Top;
        internal Vector3 Bottom;
        internal Vector3 TopGround;    // where a travois goes at the top
        internal Vector3 BottomGround; // and at the bottom
        internal Vector3 AwayFromEdge; // flat direction from the top end onto the ledge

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
        // Ropes that aren't deployed are inactive, and FindObjectsOfType skips inactive objects.
        internal static List<RopeClimb> All()
        {
            var list = new List<RopeClimb>();
            foreach (Rope rope in UnityEngine.Object.FindObjectsOfType<Rope>())
            {
                if (rope == null || rope.m_Spline == null) continue;
                Vector3 a = rope.m_Spline.GetPositionOnSpline(0f);
                Vector3 b = rope.m_Spline.GetPositionOnSpline(1f);
                var climb = new RopeClimb { Rope = rope };
                if (a.y >= b.y) { climb.Top = a; climb.Bottom = b; }
                else { climb.Top = b; climb.Bottom = a; }

                Vector3 away = Flat(climb.Top - climb.Bottom);
                RopeAnchorPoint anchor = RopeAnchorPoint.LookupAnchorPointFromRope(rope);
                if (anchor != null)
                {
                    // the anchor sits back on the ledge, which beats guessing from the rope's lean
                    Vector3 toAnchor = Flat(anchor.transform.position - climb.Top);
                    if (toAnchor.sqrMagnitude > 0.09f) away = toAnchor;
                }
                if (away.sqrMagnitude < 0.0001f) away = Vector3.forward;
                climb.AwayFromEdge = away.normalized;

                climb.TopGround = Ground(climb.Top + climb.AwayFromEdge * 1.5f, climb.Top);
                climb.BottomGround = Ground(climb.Bottom - climb.AwayFromEdge * 1f, climb.Bottom);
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

        // Finds a valid spot for the travois near one end of the climb, using the game's own drop test.
        internal static bool TryFindSpot(TravoisBigCarryItem travois, RopeClimb climb, bool top, out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            TravoisDropSettings drop = travois.m_TravoisDropSettings;
            Vector3 end = top ? climb.Top : climb.Bottom;
            Vector3 dir = top ? climb.AwayFromEdge : -climb.AwayFromEdge;
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            Quaternion facing = Quaternion.LookRotation(dir, Vector3.up);
            PlayerManager pm = GameManager.GetPlayerManagerComponent();

            float[] distances = { 2f, 3f, 1.5f, 4f, 5f, 6f };
            float[] sides = { 0f, 1.5f, -1.5f, 3f, -3f };
            foreach (float d in distances)
            {
                foreach (float s in sides)
                {
                    Vector3 test = end + dir * d + right * s + Vector3.up * 2f;
                    if (!pm.GetStickToGroundPosition(test, out Vector3 ground)) continue;
                    // a spot that drops back down the cliff (or up past the ledge) isn't the right end
                    if (top && ground.y < climb.Top.y - 3f) continue;
                    if (!top && ground.y > climb.Bottom.y + 3f) continue;

                    if (drop != null)
                    {
                        if (!drop.TryFindDropPositionAndAngle(ground, facing, out Vector3 found, out Quaternion foundRot)) continue;
                        pos = found;
                        rot = foundRot;
                    }
                    else
                    {
                        pos = ground;
                        rot = facing;
                    }
                    TravoisHaulMod.Debug($"Spot at the {(top ? "top" : "bottom")}: {pos} (offset {d} m out, {s} m to the side)");
                    return true;
                }
            }
            return false;
        }

        private static Vector3 Ground(Vector3 near, Vector3 fallback)
        {
            PlayerManager pm = GameManager.GetPlayerManagerComponent();
            if (pm != null && pm.GetStickToGroundPosition(near + Vector3.up * 2f, out Vector3 g)) return g;
            return fallback;
        }

        internal static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
