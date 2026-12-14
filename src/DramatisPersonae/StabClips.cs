// v139: Shadow Stab on the game's own animations. The arm work laid over the dual-blade flurry (v124-v138) never read
// well: the flurry's spins fought it, and holding his body still made him look frozen. Now:
//   strike 1 and strike 2: the skaven single-blade strikes (ska_1hns_cqc_right_complete_01 / _02), one blade at a time
//   finisher: his full dual-blade flurry, and the tail blade lunges in for the kill as before
// Done with an override controller swapped in as the first strike launches and swapped back for the finisher (and
// whenever he is not stabbing). snikch/disable_stab_clips.txt turns it off; snikch/enable_stab_arms.txt brings back
// the old procedural arm work.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    static readonly Dictionary<RuntimeAnimatorController, AnimatorOverrideController> stabAoc = new Dictionary<RuntimeAnimatorController, AnimatorOverrideController>();
    static bool scFailed; static int scLogs;

    // v216b: Shadow Stab strikes no ordinary blow of his uses (AV_RESERVED keeps them out of his everyday pool): the two
    // fighting-claw rakes, each blade working on its own, then his own first twin-blade flurry as the finisher while the
    // tail drives in (the tail's timing is set to that flurry). Polearm strikes were tried on paper and dropped: they
    // bring both hands together on one shaft, which twin blades have not got.
    static readonly Dictionary<RuntimeAnimatorController, AnimatorOverrideController> stabFinAoc = new Dictionary<RuntimeAnimatorController, AnimatorOverrideController>();
    static bool StabOurs(AnimatorOverrideController a) { return a != null && (stabAoc.ContainsValue(a) || stabFinAoc.ContainsValue(a)); }
    static AnimationClip StabClip(RuntimeAnimatorController cur, params string[] names)
    {
        foreach (string want in names) foreach (AnimationClip c in cur.animationClips) if (c != null && c.name == want) return c;
        return null;
    }
    static RuntimeAnimatorController StabBase(Animator an)
    {
        RuntimeAnimatorController cur = an.runtimeAnimatorController;
        AnimatorOverrideController a = cur as AnimatorOverrideController;
        return StabOurs(a) ? a.runtimeAnimatorController : cur;
    }
    static AnimatorOverrideController StabAoc(Animator an)
    {
        RuntimeAnimatorController cur = StabBase(an);
        if (cur == null) return null;
        AnimatorOverrideController a;
        if (stabAoc.TryGetValue(cur, out a)) return a;
        AnimationClip s1 = StabClip(cur, "ska_cl_cqc_right_complete_01", "ska_1hns_cqc_right_complete_01", "ska_1hs_cqc_right_complete_01");
        AnimationClip s2 = StabClip(cur, "ska_cl_cqc_right_complete_02", "ska_1hns_cqc_right_complete_02") ?? s1;
        if (s1 == null) { scFailed = true; Log("stab clips: no strike to borrow on " + cur.name + ", off"); return null; }
        a = new AnimatorOverrideController(); a.name = "snikch_stab_strikes"; a.runtimeAnimatorController = cur;
        int n = 0;
        try { a["ska_dw_cqc_right_complete_01"] = s1; n++; } catch { }
        try { a["ska_dw_cqc_right_complete_02"] = s2; n++; } catch { }
        if (n == 0) { scFailed = true; Log("stab clips: his flurry clips were not found to replace, off"); return null; }
        stabAoc[cur] = a;
        AnimationClip fin = null;   // v216b: the finisher is his own flurry
        if (fin != null)
        {
            AnimatorOverrideController f = new AnimatorOverrideController(); f.name = "snikch_stab_finisher"; f.runtimeAnimatorController = cur;
            try { f["ska_dw_cqc_right_complete_01"] = fin; f["ska_dw_cqc_right_complete_02"] = fin; stabFinAoc[cur] = f; } catch { }
        }
        Log("stab clips: strikes ready (" + s1.name + ", " + s2.name + ", finisher " + (fin != null && stabFinAoc.ContainsKey(cur) ? fin.name : "his own flurry") + ")");
        return a;
    }

    // from StabVariation, as each strike launches (before the game picks the attack state)
    static void StabClipsLaunch(UnitController uc)
    {
        if (scFailed || HasFile(PersonaDir + "disable_stab_clips.txt")) return;
        try
        {
            Animator an = uc.animator; if (an == null) return;
            int per = Mathf.Max(1, uc.unit.AttackPerAction);
            bool fin = uc.attackUsed >= per - 1;
            AnimatorOverrideController a = StabAoc(an);
            RuntimeAnimatorController want = a;
            if (fin && a != null) { AnimatorOverrideController f; want = stabFinAoc.TryGetValue(a.runtimeAnimatorController, out f) ? f : a.runtimeAnimatorController; }
            if (want != null && an.runtimeAnimatorController != want) SwapController(an, want);
            if (scLogs++ < 9) Log("stab clips: strike " + (uc.attackUsed + 1) + "/" + per + (fin ? " - the finisher, then the tail" : " - a borrowed strike"));
        }
        catch (Exception e) { scFailed = true; Debug.LogError("[Personae] stab clips: " + e); }
    }

    // every frame: never left on the single-blade controller outside a Shadow Stab
    static void StabClipsGuard(UnitController uc)
    {
        if (uc == null || uc.animator == null || stabAoc.Count == 0) return;
        AnimatorOverrideController cur = uc.animator.runtimeAnimatorController as AnimatorOverrideController;
        if (!StabOurs(cur) || IsStab(uc)) return;
        SwapController(uc.animator, cur.runtimeAnimatorController);
        Log("stab clips: back on his own controller");
    }
}
