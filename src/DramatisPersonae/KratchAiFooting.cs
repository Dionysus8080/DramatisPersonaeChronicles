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
