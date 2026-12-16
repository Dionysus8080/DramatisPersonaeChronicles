// v238: room for every unit at deployment. MissionLoader.DeployInZone puts impressive units (Boneripper, rat ogres) on the
// zone's impressive spawn points first, then everyone else on the rest, and never checks there are enough of either: one
// unit too many reads past the end of a list and the mission never finishes loading. A Persona warband, and the opposition
// its rating calls for, can outnumber a small zone's points. Before any unit is placed, this makes sure there is a point
// for each: extra points are set beside the zone's own (as the game itself does for wagons), and an impressive unit with
// no impressive point left gets an ordinary one. With room enough, nothing changes.
// v294: every point the mod adds is checked: on the game's walkable navmesh (MissionManager.IsOnNavmesh), with clear
// room around it (no wall or prop within the unit's radius: 0.6 m, 1.3 m for a big unit) and apart from the other points.
// A big unit (Boneripper, rat ogres) never takes an indoor point: when the zone's own big-unit points run out it gets
// an outdoor ordinary point with room enough, else a new checked point beside an outdoor one; only when nothing on the
// map passes does the old fallback stand (logged). Roaming points (the wandering monster's: daemons and the like) are
// never taken by a warband in this hook, and the points the mod adds are never roaming, wagon or spawn points.

using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    const float SR_R = 0.6f, SR_R_BIG = 1.3f;
    static int srMask = -1;
    static int SrMask()
    {
        if (srMask == -1)
        {
            int m = 0;
            foreach (string l in new[] { "environment", "collision_wall", "props_big" }) { int i = LayerMask.NameToLayer(l); if (i >= 0) m |= 1 << i; }
            srMask = m == 0 ? Physics.DefaultRaycastLayers : m;
        }
        return srMask;
    }
    static bool SrOnNav(Vector3 p)
    {
        try { return !PandoraSingleton<MissionManager>.Exists() || PandoraSingleton<MissionManager>.Instance.IsOnNavmesh(p); }
        catch { return true; }   // no navmesh to ask: the other checks stand
    }
    // room for a unit of radius r at p (feet), and at least 'apart' from every point already in use
    static bool SrRoom(Vector3 p, float r, List<SpawnNode> taken, float apart)
    {
        if (!SrOnNav(p)) return false;
        if (Physics.CheckCapsule(p + Vector3.up * (r + 0.3f), p + Vector3.up * Mathf.Max(r + 0.3f, 1.8f), r, SrMask(), QueryTriggerInteraction.Ignore)) return false;
        foreach (SpawnNode n in taken) if (n != null && (n.transform.position - p).sqrMagnitude < apart * apart) return false;
        return true;
    }
    static bool SrIndoor(SpawnNode n)
    {
        return n.overrideStyle == SpawnNodeId.INDOOR || (n.overrideStyle != SpawnNodeId.OUTDOOR && n.IsOfType(SpawnNodeId.INDOOR));
    }
    // a new point beside src, checked; null when no spot around it passes
    static SpawnNode SrClone(SpawnNode src, float r, List<SpawnNode> taken, int idx)
    {
        for (int ring = 0; ring < 4; ring++)
            for (int k = 0; k < 10; k++)
            {
                float a = k * 0.6283f + ring * 0.31f, d = 1.6f + r + ring * 1.2f;
                Vector3 p = src.transform.position + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                RaycastHit hit;   // stand on whatever floor is there (stairs, slopes)
                if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out hit, 3.5f, LayerMaskManager.groundMask, QueryTriggerInteraction.Ignore)) p = hit.point;
                if (!SrRoom(p, r, taken, r * 2f + 0.3f)) continue;
                SpawnNode c = UnityEngine.Object.Instantiate(src);
                c.transform.SetParent(src.transform.parent, true);
                c.transform.position = p; c.transform.rotation = src.transform.rotation; c.claimed = false;
                c.types &= ~((1 << ((int)SpawnNodeId.ROAMING - 1)) | (1 << ((int)SpawnNodeId.WAGON - 1)) | (1 << ((int)SpawnNodeId.SPAWN - 1)));   // ours only: never a monster's or a wagon's
                try { PandoraSingleton<MissionStartData>.Instance.spawnNodes[idx].Add(c); } catch { }
                return c;
            }
        return null;
    }

    // hook: DeployInZone(warCtrlr, zone, nodeTypes, units, idx), once auto-deploy is decided, before any unit is placed
    public static void PersonaSpawnRoom(List<SpawnNode> nodes, List<SpawnNode> imp, List<UnitController> units, int idx)
    {
        try
        {
            if (nodes == null || imp == null || units == null || CoreOff()) return;   // v309: a Core fix
            int nImp = 0;
            for (int i = 0; i < units.Count; i++) if (units[i] != null && units[i].unit != null && units[i].unit.IsImpressive) nImp++;
            int before = nodes.Count, impBefore = imp.Count, added = 0, unchecked_ = 0;
            var originals = new List<SpawnNode>(nodes); foreach (SpawnNode n in imp) if (!originals.Contains(n)) originals.Add(n);
            if (originals.Count == 0) { Log("spawn room: a zone with no spawn point at all for " + units.Count + " unit(s), left to the game"); return; }
            var taken = new List<SpawnNode>(originals);
            // the wandering monster (daemons and the like) is placed after the warbands, on a free roaming point; with no
            // roaming point left the mission never loads. Roaming points in this zone are kept free for it: the
            // warband stands on checked points beside them instead.
            int kept = 0;
            for (int i = nodes.Count - 1; i >= 0; i--) if (nodes[i] != null && nodes[i].IsOfType(SpawnNodeId.ROAMING) && !nodes[i].claimed) { nodes.RemoveAt(i); kept++; }
            for (int i = imp.Count - 1; i >= 0; i--) if (imp[i] != null && imp[i].IsOfType(SpawnNodeId.ROAMING) && !imp[i].claimed) imp.RemoveAt(i);
            if (kept > 0) TestSeen("spawn_roaming_kept");
            // every unit needs a point in the main list (the impressive ones are taken out of it too)
            int src = 0, guard = 0;
            while (nodes.Count < units.Count && guard++ < 80)
            {
                SpawnNode from = originals[src++ % originals.Count];
                SpawnNode c = SrClone(from, SR_R, taken, idx);
                if (c == null && guard < originals.Count * 2) continue;          // try the next point of the zone first
                if (c == null)
                {   // nothing passes anywhere: the old placement, logged
                    c = UnityEngine.Object.Instantiate(from); c.transform.SetParent(from.transform.parent, true);
                    c.transform.position = from.transform.position + new Vector3(1.6f, 0f, 0f); c.claimed = false;
                    c.types &= ~((1 << ((int)SpawnNodeId.ROAMING - 1)) | (1 << ((int)SpawnNodeId.WAGON - 1)) | (1 << ((int)SpawnNodeId.SPAWN - 1)));
                    try { PandoraSingleton<MissionStartData>.Instance.spawnNodes[idx].Add(c); } catch { }
                    unchecked_++;
                }
                nodes.Add(c); taken.Add(c); added++;
            }
            // a big unit with no big-unit point left: an outdoor point with room for him, never one indoors
            int lent = 0, made = 0, forced = 0;
            for (int i = 0; imp.Count < nImp && i < nodes.Count; i++)
            {
                SpawnNode n = nodes[i];
                if (imp.Contains(n) || SrIndoor(n)) continue;
                var others = new List<SpawnNode>(taken); others.Remove(n);
                if (!SrRoom(n.transform.position, SR_R_BIG, others, 0.5f)) continue;
                imp.Add(n); lent++;
            }
            for (int i = 0; imp.Count < nImp && i < originals.Count * 2; i++)
            {
                SpawnNode from = i < originals.Count ? (impBefore > 0 ? imp[i % impBefore] : originals[i]) : originals[i % originals.Count];
                if (SrIndoor(from)) continue;
                SpawnNode c = SrClone(from, SR_R_BIG, taken, idx);
                if (c == null) continue;
                c.types |= 1 << ((int)SpawnNodeId.IMPRESSIVE - 1);
                nodes.Add(c); imp.Add(c); taken.Add(c); made++;
            }
            for (int i = 0; imp.Count < nImp && i < nodes.Count; i++)   // last resort, logged: as before v294
                if (!imp.Contains(nodes[i])) { imp.Add(nodes[i]); forced++; }
            if (added > 0 || lent > 0 || made > 0 || forced > 0 || kept > 0)
                Log("spawn room: " + (kept > 0 ? kept + " roaming point(s) kept free for a wandering monster; " : "") + units.Count + " unit(s) (" + nImp + " impressive) in a zone with " + before + " point(s) (" + impBefore + " impressive): "
                    + added + " checked point(s) set beside the zone's own" + (unchecked_ > 0 ? " (" + unchecked_ + " UNCHECKED: no spot passed)" : "")
                    + ", big units: " + lent + " outdoor point(s) lent, " + made + " new point(s) made" + (forced > 0 ? ", " + forced + " FORCED onto any point (no outdoor room found)" : ""));
            if (added > 0 || made > 0) TestSeen("spawn_checked");
        }
        catch (Exception e) { Log("spawn room: " + e.Message); }
    }
}
