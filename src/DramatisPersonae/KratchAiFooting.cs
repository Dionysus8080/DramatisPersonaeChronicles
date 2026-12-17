// v397: the AI walks toward its target and fires from the first spot that gives it a shot. For Kratch on roofs,
// beams and balconies that was often a ledge or a parapet corner where his slave had no room to plant the pavise.
// While an AI Kratch walks to shoot, the shot opens only where the pavise has floor and no wall in front of him;
// he walks on (a few metres at most, never into close enemies) and takes the shot anyway when no such spot comes.
using System;
using UnityEngine;

public static partial class DramatisPersonae
{
    static UnitController kaiMover; static int kaiFrame = -1;
    static float kaiHeldAt = -1f; static UnitController kaiHeldBy; static int kaiLogs;
    const float KAI_FRONT = 0.95f, KAI_EXTRA = 3f, KAI_CLOSE = 5f;

    public static void KratchAiStep(UnitController uc)
    {
        try { if (uc != null && uc.unit != null && IsKratch(uc.unit)) { kaiMover = uc; kaiFrame = Time.frameCount; } } catch { }
    }

    static void KratchHoldFire(ActionStatus action, UnitController owner)
    {
        if (owner != kaiMover || Time.frameCount - kaiFrame > 1 || action.skillData == null || action.SkillId != SkillId.BASE_SHOOT) return;
        if (HasFile(KratchDir + "disable_ai_footing.txt")) return;
        UnitMenuController k = owner; Slave s;
        if (!slaves.TryGetValue(k, out s) || s == null || s.go == null) return;
        float moved = MovedThisTurn(owner);
        if (kaiHeldBy != owner || moved < kaiHeldAt - 0.5f) { kaiHeldBy = owner; kaiHeldAt = -1f; }
        // no holding back with a foe close, nor past the walk he has left
        if (EnemiesNear(owner, KAI_CLOSE, false) > 0) return;
        if (owner.unit.Movement > 0 && moved > owner.unit.Movement - 0.75f) return;
        Vector3 aim = owner.AICtrlr != null && owner.AICtrlr.targetEnemy != null ? owner.AICtrlr.targetEnemy.transform.position - owner.transform.position : owner.transform.forward;
        Vector3 f = Flat(aim); if (f.sqrMagnitude < 1e-4f) return; f.Normalize();
        Vector3 spot = owner.transform.position + f * KAI_FRONT;
        if (Footing(k, s, spot, "pavise (AI step)"))
        {
            if (kaiHeldAt >= 0f && kaiLogs++ < 10) { Log("Kratch AI: firm footing for the pavise after " + (moved - kaiHeldAt).ToString("0.0") + " m more"); TestSeen("kratch_ai_footing"); }
            kaiHeldAt = -1f; return;
        }
        if (kaiHeldAt < 0f) kaiHeldAt = moved;
        if (moved - kaiHeldAt > KAI_EXTRA) { if (kaiLogs++ < 10) Log("Kratch AI: no footing within " + KAI_EXTRA + " m, shoots from here"); return; }
        BlockAction(action);
    }

    static System.Reflection.PropertyInfo kaiAvail, kaiReason;
    static void BlockAction(ActionStatus a)
    {
        System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        if (kaiAvail == null) { kaiAvail = typeof(ActionStatus).GetProperty("Available", bf); kaiReason = typeof(ActionStatus).GetProperty("NotAvailableReason", bf); }
        kaiAvail.GetSetMethod(true).Invoke(a, new object[] { false });
        kaiReason.GetSetMethod(true).Invoke(a, new object[] { ActionStatus.AvailableReason.TARGET_NOT_IN_RANGE });
    }
}

// v400: the AI never walks BACK, and does not move at all when it can already shoot: an AI Kratch left on a ledge
// shot from there turn after turn with no room for his slave. At the start of his turn he now steps back from the drop
// (2 m at most, on the walkable ground, nothing in the way) to the nearest spot where the pavise has floor and the
// long barrel still sights the same foe. The step is part of settling in: Steady Aim holds.
public static partial class DramatisPersonae
{
    static int stepLogs;
    static void KratchStepBack(UnitController uc)
    {
        if (uc == null || uc.unit == null || uc.IsPlayed() || uc.Engaged || HasFile(KratchDir + "disable_ai_footing.txt")) return;
        UnitMenuController k = uc; Slave s;
        if (!slaves.TryGetValue(k, out s) || s == null || s.go == null) return;
        Vector3 p0 = uc.transform.position; Quaternion r0 = uc.transform.rotation;
        UnitController foe = KaiSightedFoe(uc, p0, null);
        if (foe == null) return;
        Vector3 dir = Flat(foe.transform.position - p0); if (dir.sqrMagnitude < 1e-4f) return; dir.Normalize();
        if (Footing(k, s, p0 + dir * KAI_FRONT, "pavise (turn start)")) return;
        float best = float.MaxValue; Vector3 bestP = p0;
        try
        {
            for (float d = 0.5f; d <= 2.01f; d += 0.25f)
            {
                foreach (float a in new float[] { 0f, 30f, -30f, 60f, -60f })
                {
                    Vector3 p = p0 + Quaternion.AngleAxis(a, Vector3.up) * (-dir) * d;
                    if (!Footing(k, s, p, "step back")) continue;                       // floor at his height, nothing in the way
                    Vector3 c = PandoraSingleton<MissionManager>.Instance.ClampToNavMesh(p);
                    if (Flat(c - p).magnitude > 0.2f || Mathf.Abs(c.y - p0.y) > 0.35f) continue;   // walkable ground only
                    uc.transform.position = c;
                    bool ok = Footing(k, s, c + dir * KAI_FRONT, "pavise (step back)") && KaiSightedFoe(uc, c, foe) == foe;
                    uc.transform.position = p0;
                    if (ok && d < best) { best = d; bestP = c; }
                }
                if (best < float.MaxValue) break;
            }
        }
        finally { uc.transform.position = p0; uc.transform.rotation = r0; }
        if (best == float.MaxValue) { if (stepLogs++ < 6) Log("Kratch AI: no room for the pavise here and none within 2 m that keeps his sight"); return; }
        uc.SetFixed(bestP, true);
        uc.transform.rotation = Quaternion.LookRotation(dir);
        uc.startPosition = bestP;
        if (stepLogs++ < 6) Log("Kratch AI: steps back " + best.ToString("0.0") + " m from the drop, room for the pavise, still sights " + foe.unit.Name);
        TestSeen("kratch_ai_stepback");
    }
    // the nearest foe his muzzle sights from p (or, given 'only', whether it still sights that one)
    static UnitController KaiSightedFoe(UnitController uc, Vector3 p, UnitController only)
    {
        UnitController bestU = null; float bestD = float.MaxValue;
        float reach = 0f;
        try { Item w = uc.unit.Items[(int)uc.unit.ActiveWeaponSlot]; MuzzleDef md; if (w != null && MUZZLES.TryGetValue(B((int)w.Id), out md)) reach = md.reach; } catch { }
        foreach (UnitController e in PandoraSingleton<MissionManager>.Instance.GetAliveEnemies(uc.unit.warbandIdx))
        {
            if (e == null || e.unit == null || e.unit.Status == UnitStateId.OUT_OF_ACTION || (only != null && e != only)) continue;
            if (HiddenFrom(uc, e)) continue;
            Vector3 eye = p + Vector3.up * 1.5f, aim = e.transform.position + Vector3.up * 1.0f;
            Vector3 dir = Flat(aim - eye); float dist = dir.magnitude; if (dist < 0.2f) continue; dir /= dist;
            float rch = reach; RaycastHit h;
            if (rch > 0f && Physics.Raycast(eye, dir, out h, rch + 0.15f, LayerMaskManager.rangeTargetMaskNoChar)) rch = Mathf.Max(0f, h.distance - 0.15f);
            Vector3 src = eye + dir * rch;
            if (Physics.Linecast(src, aim, LayerMaskManager.rangeTargetMaskNoChar)) continue;
            if (dist < bestD) { bestD = dist; bestU = e; }
        }
        return bestU;
    }
}
