// v409: DEV map survey for the "City shifts" add-on (#77). Read-only: once per battle, after the map has loaded
// (navmesh scanned), it writes what the map is made of to StreamingAssets/DramatisPersonae/map_survey/:
// ids, prop slots, deploy/trap/search points, climb/jump links, walkable navmesh nodes and a 1 m height grid.
// It changes nothing in the battle. Developer edition only (dev_edition marker), and disable_map_survey.txt turns it off.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using Pathfinding;

public static partial class DramatisPersonae
{
    static MissionManager surveyedMission; static float surveyWaitUntil;

    public static void MapSurveyTick()
    {
        if (!InBattle()) { surveyedMission = null; return; }
        MissionManager mm = PandoraSingleton<MissionManager>.Instance;
        if (mm == null || mm == surveyedMission) return;
        if (!HasFile(PersonaDir + "dev.txt") || HasFile(PersonaDir + "disable_map_survey.txt")) { surveyedMission = mm; return; }
        if (AstarPath.active == null || AstarPath.active.astarData == null || AstarPath.active.isScanning) return;
        if (surveyWaitUntil == 0f) { surveyWaitUntil = Time.realtimeSinceStartup + 3f; return; }   // let the load settle
        if (Time.realtimeSinceStartup < surveyWaitUntil) return;
        surveyWaitUntil = 0f; surveyedMission = mm;
        try { MapSurvey(mm); } catch (Exception e) { Log("map survey failed: " + e.Message); }
    }

    static string V(Vector3 p) { return p.x.ToString("0.0") + "," + p.y.ToString("0.0") + "," + p.z.ToString("0.0"); }

    static void MapSurvey(MissionManager mm)
    {
        var ms = PandoraSingleton<MissionStartData>.Instance.CurrentMission.missionSave;
        string map = mm.mapData != null ? mm.mapData.Name : "unknown";
        var sb = new StringBuilder();
        sb.AppendLine("# map survey (read-only)  map=" + map + "  layout=" + ms.mapLayoutId + "  scenario_layout=" + ms.deployScenarioMapLayoutId + "  gameplay=" + ms.mapGameplayId);
        sb.AppendLine("# lines: kind | details | position (x,y,z)");

        int nProp = 0, nSpawn = 0, nTrap = 0, nSearch = 0, nZone = 0, nLink = 0;
        foreach (PropNode n in UnityEngine.Object.FindObjectsOfType<PropNode>()) { nProp++; sb.AppendLine("prop_slot | " + n.propType + (n.isIndoor ? " indoor" : "") + " | " + V(n.transform.position)); }
        foreach (SpawnNode n in UnityEngine.Object.FindObjectsOfType<SpawnNode>()) { nSpawn++; sb.AppendLine("spawn | " + n.name + " | " + V(n.transform.position)); }
        foreach (TrapNode n in UnityEngine.Object.FindObjectsOfType<TrapNode>()) { nTrap++; sb.AppendLine("trap_slot | " + n.typeId + (n.forceInactive ? " inactive" : "") + " | " + V(n.transform.position)); }
        foreach (SearchPoint n in UnityEngine.Object.FindObjectsOfType<SearchPoint>()) { nSearch++; sb.AppendLine("search | " + n.name + (n.isWyrdstone ? " wyrdstone" : "") + " | " + V(n.transform.position)); }
        foreach (ActionZone z in UnityEngine.Object.FindObjectsOfType<ActionZone>())
        {
            nZone++;
            foreach (ActionDestination d in z.destinations)
            {
                if (d == null || d.destination == null) continue;
                nLink++;
                sb.AppendLine("link | " + d.actionId + " | " + V(z.transform.position) + " -> " + V(d.destination.transform.position));
            }
        }

        // the walkable navmesh, as node centres
        int nodes = 0; Vector3 lo = new Vector3(1e9f, 1e9f, 1e9f), hi = -lo;
        var nodeLines = new StringBuilder();
        foreach (NavGraph g in AstarPath.active.astarData.graphs)
        {
            if (g == null) continue;
            g.GetNodes(delegate (GraphNode nd)
            {
                if (nd == null || !nd.Walkable) return true;
                Vector3 p = (Vector3)nd.position; nodes++;
                lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
                nodeLines.Append(p.x.ToString("0.0")).Append(',').Append(p.y.ToString("0.0")).Append(',').Append(p.z.ToString("0.0")).Append(',').Append(nd.Tag).Append('\n');
                return true;
            });
        }

        // a 1 m height grid over the navmesh bounds: the top surface a ray from above meets
        var grid = new StringBuilder();
        int gx = 0, gz = 0;
        if (nodes > 0)
        {
            float top = hi.y + 40f;
            gx = Mathf.Min(400, Mathf.CeilToInt(hi.x - lo.x) + 1); gz = Mathf.Min(400, Mathf.CeilToInt(hi.z - lo.z) + 1);
            for (int iz = 0; iz < gz; iz++)
            {
                for (int ix = 0; ix < gx; ix++)
                {
                    RaycastHit h;
                    Vector3 o = new Vector3(lo.x + ix, top, lo.z + iz);
                    if (Physics.Raycast(o, Vector3.down, out h, 200f, ~0, QueryTriggerInteraction.Ignore)) grid.Append(h.point.y.ToString("0.0"));
                    else grid.Append('_');
                    grid.Append(ix + 1 < gx ? " " : "\n");
                }
            }
        }

        sb.AppendLine("# counts: prop_slots=" + nProp + " spawns=" + nSpawn + " trap_slots=" + nTrap + " search=" + nSearch + " action_zones=" + nZone + " links=" + nLink + " walkable_nodes=" + nodes);
        sb.AppendLine("# navmesh bounds: " + V(lo) + " .. " + V(hi));
        string dir = DPRoot + "map_survey/";
        Directory.CreateDirectory(dir);
        string stem = dir + map + "_L" + ms.mapLayoutId + "_S" + ms.deployScenarioMapLayoutId;
        File.WriteAllText(stem + ".txt", sb.ToString());
        File.WriteAllText(stem + "_nodes.csv", "x,y,z,tag\n" + nodeLines.ToString());
        if (gx > 0) File.WriteAllText(stem + "_heights.txt", "# 1 m grid from " + V(lo) + ", " + gx + " x " + gz + " (x across, z down), _ = nothing below\n" + grid.ToString());
        Log("map survey: " + map + " layout " + ms.mapLayoutId + " scenario " + ms.deployScenarioMapLayoutId + ": " + nProp + " prop slots, " + nSpawn + " spawn points, " + nTrap + " trap slots, " + nSearch + " search points, " + nLink + " climb/jump links, " + nodes + " walkable nodes");
        TestSeen("key:map_survey");
    }
}
