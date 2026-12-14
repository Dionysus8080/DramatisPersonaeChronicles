// v103: Boneripper's Bellow of the Pits (skill 1742).
// Activation (ActionStatus.Activate hook): every enemy within the tier's radius who can see him takes a Leadership
// test at the tier's penalty; those who fail are Goaded (enchantment 1744, provider Boneripper, lasting until his next
// turn). The self-applied Bellow Recovering (1745, DB) blocks the skill for his next two turns.
// A Goaded unit, while Boneripper stands and can be reached:
//  - attacks / shots / spells offer no other enemy (FilterTargets hook) when he is among the targets,
//  - may charge nobody else when it can charge him (CanChargeUnit hook),
//  - sees him as its only enemy while it is the active unit (GetAliveEnemies hook), so the AI walks to him.
// If he is out of reach for an action, that action is left alone (no frozen units).
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    public const int BELLOW_SKILL = 1742, GOADED_ENCHANT = 1744;

    // the standing Boneripper who goaded this unit, or null
    static UnitController GoadedBy(UnitController uc)
    {
        try
        {
            if (uc == null || uc.unit == null) return null;
            List<Enchantment> en = uc.unit.Enchantments;
            if (en == null) return null;
            for (int i = 0; i < en.Count; i++)
            {
                Enchantment e = en[i];
                if (e == null || !IsGoadEnch((int)e.Id) || e.Provider == null) continue;   // v246: any GOADS status
                if (e.Provider.Status == UnitStateId.OUT_OF_ACTION) return null;
                UnitController b = PandoraSingleton<MissionManager>.Instance.GetUnitController(e.Provider);
                if (b != null && b != uc && TeamOf(b) != TeamOf(uc)) return b;
            }
        }
        catch { }
        return null;
    }

    static void BellowActivate(ActionStatus action, UnitController bone)
    {
        GoadDef gd;   // v246: any GOADS skill
        if (action == null || action.skillData == null || bone == null || !GOADS.TryGetValue(B((int)action.skillData.Id), out gd)) return;
        int goadSkill = B((int)action.skillData.Id);
        MissionManager mm = PandoraSingleton<MissionManager>.Instance;
        int tier = PersonaTier(bone.unit);
        float radius = CODE_TIER[gd.radiusKey][tier]; int pen = CODE_TIER[gd.penaltyKey][tier];
        Vector3 bp = ((Component)bone).transform.position + Vector3.up * 1.6f;
        int tested = 0, goaded = 0;
        foreach (UnitController w in new List<UnitController>(mm.GetAliveEnemies(bone.unit.warbandIdx)))
        {
            if (w == null || w.unit == null || w.unit.Status == UnitStateId.OUT_OF_ACTION) continue;
            Vector3 eye = ((Component)w).transform.position + Vector3.up * 1.3f;
            if ((((Component)w).transform.position - ((Component)bone).transform.position).magnitude > radius || !ClearSight(eye, bp, w, bone)) continue;
            tested++;
            bool ok = w.unit.Roll(mm.NetworkTyche, Math.Max(0, w.unit.LeadershipRoll - pen), AttributeId.LEADERSHIP_ROLL, false, false);
            if (ok) continue;
            goaded++;
            RemoveTiers(w.unit, gd.enchant);
            w.unit.AddEnchantment((EnchantmentId)TE(gd.enchant, bone.unit), bone.unit, false);
            PandoraSingleton<NoticeManager>.Instance.SendNotice(Notices.UNIT_ATTRIBUTES_CHANGED, w.unit);
        }
        Log(gd.name + " (tier " + tier + ", " + radius + " m, -" + pen + "): " + tested + " tested, " + goaded + " goaded");
        CLog(CN(bone) + " roars the " + SkN(goadSkill, gd.name) + (tested == 0 ? ", but no foe is near enough to hear it." : ": " + goaded + " of " + tested + (tested == 1 ? " foe is " : " foes are ") + EnN(gd.enchant, gd.statusName) + "."), bone);
    }

    // FilterTargets: a goaded unit's action that can reach Boneripper offers no other enemy
    static void GoadTargets(ActionStatus action, UnitController owner)
    {
        UnitController b = GoadedBy(owner);
        if (b == null) return;
        List<UnitController> t = action.Targets;
        if (t == null || !t.Contains(b)) return;
        int myTeam = TeamOf(owner);
        for (int i = t.Count - 1; i >= 0; i--)
            if (t[i] != null && t[i] != b && t[i] != owner && TeamOf(t[i]) != myTeam) t.RemoveAt(i);
    }

    static bool inGoadCharge;
    // BlockCharge: a goaded unit charges nobody but Boneripper when it can charge him
    static bool GoadBlocksCharge(UnitController attacker, UnitController enemy)
    {
        if (inGoadCharge) return false;
        UnitController b = GoadedBy(attacker);
        if (b == null || enemy == b) return false;
        try { inGoadCharge = true; return attacker.CanChargeUnit(b, false); }
        catch { return false; }
        finally { inGoadCharge = false; }
    }

    // FilterEnemies: while a goaded unit is acting, its only enemy is Boneripper
    static void GoadEnemies(List<UnitController> list, int warbandIdx)
    {
        if (list == null || list.Count == 0) return;
        UnitController cur = PandoraSingleton<MissionManager>.Instance.GetCurrentUnit();
        if (cur == null || cur.unit == null || cur.unit.warbandIdx != warbandIdx) return;
        UnitController b = GoadedBy(cur);
        if (b == null || !list.Contains(b)) return;
        list.Clear(); list.Add(b);
    }
}
