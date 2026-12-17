// v216: more melee variety for the Personae. The game gives every weapon style just two strikes (..._cqc_right_complete_01
// and _02, each with a matching failed swing) and rolls between them. Every skaven animation controller carries the
// strikes of all the skaven styles, though, so a Persona now also draws on the strikes of the styles closest to his own
// weapons (a Deathmaster's twin blades fight like fighting claws or a single blade as readily as with both; a staff
// sweeps like a halberd or thrusts like a spear). Each strike launches with one of the pool at random, never the same one
// twice running. Done with an override controller on his own controller that maps his two strike slots (and their
// failed swings) onto the chosen strike; only those slots are touched. Shadow Stab, and anyone already on another
// override controller (Kratch's rifle work), are left alone. Switch: personae/disable_attack_variety.txt.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    // the styles each style may borrow from (its own first)
    static readonly Dictionary<string, string[]> AV_FAMILY = new Dictionary<string, string[]>
    {
        { "dw",   new[] { "dw", "cl", "1hns", "1hs" } },
        { "cl",   new[] { "cl", "dw", "1hns" } },
        { "1hns", new[] { "1hns", "1hs", "cl" } },
        { "1hs",  new[] { "1hs", "1hns" } },
        { "spns", new[] { "spns", "hb", "sps" } },
        { "sps",  new[] { "sps", "spns" } },
        { "hb",   new[] { "hb", "spns", "sps" } },
    };
    // v216b: strikes kept back for a Persona's signature skill, so it never looks like an ordinary blow
    // (Snikch: the fighting-claw rakes and his own first twin-blade flurry belong to Shadow Stab)
    static readonly Dictionary<int, string[]> AV_RESERVED = new Dictionary<int, string[]>
    {
        { 150, new[] { "cl|1", "cl|2", "dw|1" } },
    };
    static string AvPrefix(AnimStyleId s)
    {
        switch (s)
        {
            case AnimStyleId.ONE_HAND_NO_SHIELD: return "1hns";
            case AnimStyleId.ONE_HAND_SHIELD: return "1hs";
            case AnimStyleId.SPEAR_NO_SHIELD: return "spns";
            case AnimStyleId.SPEAR_SHIELD: return "sps";
            case AnimStyleId.CLAW: return "cl";
            case AnimStyleId.DUAL_WIELD: return "dw";
            case AnimStyleId.HALBERD: case AnimStyleId.TWO_HANDED: case AnimStyleId.WARHAMMER: return "hb";
        }
        return null;
    }

    class AvSet { public RuntimeAnimatorController baseCtrl; public Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>(); public Dictionary<string, AnimatorOverrideController> aocs = new Dictionary<string, AnimatorOverrideController>(); public string race; }
    static readonly Dictionary<RuntimeAnimatorController, AvSet> avSets = new Dictionary<RuntimeAnimatorController, AvSet>();
    static readonly HashSet<AnimatorOverrideController> avOurs = new HashSet<AnimatorOverrideController>();
    static readonly Dictionary<int, string> avLast = new Dictionary<int, string>();
    static bool avFailed; static int avLogs; static readonly System.Random avRng = new System.Random();

    static AvSet AvFor(RuntimeAnimatorController b)
    {
        AvSet s;
        if (avSets.TryGetValue(b, out s)) return s;
        s = new AvSet(); s.baseCtrl = b;
        foreach (AnimationClip c in b.animationClips) if (c != null && !s.clips.ContainsKey(c.name)) s.clips[c.name] = c;
        avSets[b] = s;
        return s;
    }
    static string AvComplete(string race, string st, int v) { return race + st + "_cqc_right_complete_0" + v; }
    static string AvFail(string race, string st, int v) { return race + st + "_cqc_right_fail_complete_0" + v; }

    // the Persona's own controller, or null when he is on someone else's override (stab clips, Kratch's rifle)
    static RuntimeAnimatorController AvBase(Animator an)
    {
        RuntimeAnimatorController cur = an.runtimeAnimatorController;
        if (cur == null) return null;
        AnimatorOverrideController a = cur as AnimatorOverrideController;
        if (a == null) return cur;
        return avOurs.Contains(a) ? a.runtimeAnimatorController : null;
    }

    // before a Shadow Stab: back on his own controller, so the stab's own clips are laid over the real thing
    static void AvRevert(UnitController uc)
    {
        try
        {
            Animator an = uc != null ? uc.animator : null; if (an == null) return;
            AnimatorOverrideController a = an.runtimeAnimatorController as AnimatorOverrideController;
            if (a != null && avOurs.Contains(a)) SwapController(an, a.runtimeAnimatorController);
        }
        catch { }
    }

    // hook (from StabVariation, LaunchAction start): pick this strike's swing
    static void AttackVarietyLaunch(UnitController uc)
    {
        if (avFailed || uc == null || uc.unit == null || uc.seqData.action != 19) return;
        if ((int)uc.unit.Id == 154) return;   // Kratch fights on his own rifle controller
        if (!IsPersona(uc.unit) && !CoreOn("melee_variety_all.txt")) return;   // v308: every warrior, a Core option
        if (HasFile(PersonaDir + "disable_attack_variety.txt")) return;
        try
        {
            Animator an = uc.animator; if (an == null) return;
            RuntimeAnimatorController b = AvBase(an); if (b == null) return;
            string own = AvPrefix(uc.unit.currentAnimStyleId); string[] fam;
            if (own == null || !AV_FAMILY.TryGetValue(own, out fam)) return;
            AvSet s = AvFor(b);
            if (s.race == null)
            {
                foreach (string n in s.clips.Keys)
                    if (n.EndsWith("_" + own + "_cqc_right_complete_01")) { s.race = n.Substring(0, n.Length - (own + "_cqc_right_complete_01").Length); break; }
                if (s.race == null) return;
            }
            // the pool: every strike of the family that has both its swing and its failed swing on this controller
            List<string> pool = new List<string>();
            foreach (string f in fam)
                for (int v = 1; v <= 2; v++)
                    if (s.clips.ContainsKey(AvComplete(s.race, f, v)) && s.clips.ContainsKey(AvFail(s.race, f, v))) pool.Add(f + "|" + v);
            string[] res;
            if (AV_RESERVED.TryGetValue((int)uc.unit.Id, out res)) pool.RemoveAll(x => Array.IndexOf(res, x) >= 0);
            if (pool.Count < 2) return;
            string last; avLast.TryGetValue(uc.GetInstanceID(), out last);
            string pick;
            do { pick = pool[avRng.Next(pool.Count)]; } while (pick == last && pool.Count > 1);
            avLast[uc.GetInstanceID()] = pick;
            string[] pv = pick.Split('|'); string st = pv[0]; int vv = int.Parse(pv[1]);
            RuntimeAnimatorController want;
            if (st == own) { want = b; uc.seqData.attackVariation = vv - 1; }   // his own strikes: the game's controller
            else
            {
                string key = own + ">" + pick; AnimatorOverrideController a;
                if (!s.aocs.TryGetValue(key, out a))
                {
                    a = new AnimatorOverrideController(); a.name = "persona_strike_" + st + "_" + vv; a.runtimeAnimatorController = b;
                    int n = 0;
                    for (int ov = 1; ov <= 2; ov++)
                    {
                        try { a[AvComplete(s.race, own, ov)] = s.clips[AvComplete(s.race, st, vv)]; n++; } catch { }
                        try { a[AvFail(s.race, own, ov)] = s.clips[AvFail(s.race, st, vv)]; n++; } catch { }
                    }
                    if (n == 0) { Log("attack variety: no strike slots to fill on " + b.name + " (" + own + ")"); avFailed = true; return; }
                    s.aocs[key] = a; avOurs.Add(a);
                }
                want = a;
            }
            if (an.runtimeAnimatorController != want) SwapController(an, want);
            TestSeen("attack_variety");   // v374
            if (avLogs++ < 12) Log("attack variety: " + uc.unit.Name + " (" + own + ") strikes with " + AvComplete(s.race, st, vv) + " (" + pool.Count + " in his pool)");
        }
        catch (Exception e) { avFailed = true; Debug.LogError("[Personae] attack variety (switched off): " + e); }
    }
}
