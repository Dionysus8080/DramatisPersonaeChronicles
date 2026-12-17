using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

// v140: only another legend has any hope of seeing the Deathmaster in his veil. An enemy Dramatis Persona rolls once a
// turn against a fraction of his Perception: Full a tenth of it (at most 10%), Lite a third (at most 30%). If he spots
// Snikch, he can see, target and charge him for the rest of that turn. Nobody else ever can.
// v219: only from within half his sight (so a long-sighted legend such as Kratch searches further out).
public static partial class DramatisPersonae
{
    static readonly Dictionary<long, int> veilRolled = new Dictionary<long, int>();
    static readonly Dictionary<long, bool> veilSeen = new Dictionary<long, bool>();
    static int veilSightLogs;

    // v228: the hidden one is named for what he is ("the Deathmaster", "the Grey Seer", "the Gutter Runner"): his
    // class name, as the game shows it; the searcher by name. Clan Eshin's craft is Snikch's alone to claim.
    static string WhatHeIs(Unit u)
    {
        string n = null;
        try { n = u.LocalizedName; } catch { }
        if (string.IsNullOrEmpty(n)) return u.Name;
        n = System.Text.RegularExpressions.Regex.Replace(n, "<[^>]*>", "").Trim();
        return "the " + n;
    }
    static string GlimpseLine(UnitController v, UnitController t, bool seen, bool kin)
    {
        string what = WhatHeIs(t.unit);
        if (seen && kin)
        {   // v229: every shadow-walker has his own line, from his own life (persona_darkeye_<key>: {0} him, {1} what he finds)
            string line = null;
            try { line = LocOr("persona_darkeye_" + PERSONAE[(int)v.unit.Id].key); } catch { }
            if (line != null) return string.Format(line, CN(v), what);
        }
        return seen ? CN(v) + " catches a glimpse of " + what + " in his shadows!" : CN(v) + " searches the shadows, but " + what + " is gone.";
    }
    static bool PersonaSpots(UnitController viewer, UnitController target)
    {
        // v187: stealth knows stealth: a Deathmaster (or any stealthy legend) rolls to see through another's veil like
        // every legend does (it was skipped while Snikch only ever fought on one side)
        if (target != null && target.unit != null && !IsShadowed(target.unit)) return true;   // v239: nothing to spot in plain sight: no roll, no line
        if (viewer == null || target == null || viewer.unit == null || viewer == target) return false;
        bool can = CanSpot(viewer.unit, target.unit);   // v358: everyone else still gets the floor chance (veil_sight_floor)
        if (HasFile(PersonaDir + "disable_veil_sight.txt")) return false;
        float dist; if (!OosInReach(viewer, target, out dist)) return false;   // v219: only from within half his sight
        int turn = Turn();
        long key = ((long)viewer.GetInstanceID() << 32) ^ (uint)target.GetInstanceID();
        int t;
        if (veilRolled.TryGetValue(key, out t) && t == turn) return veilSeen[key];
        bool lite = LiteFor(viewer.unit);
        float per = Mathf.Max(0, viewer.unit.PerceptionRoll);
        // v188 Shadow Calls to Shadow: a shadow-walker knows the tricks of his own craft: twice the eye, twice the cap
        bool kin = IsShadowWalker(viewer.unit);
        float chance = Mathf.Min(per * (lite ? 0.33f : 0.10f) * (kin ? 2f : 1f), (lite ? 30f : CODE["veil_sight_cap"].lo) * (kin ? CODE["veil_sight_cap_kin"].lo / (float)CODE["veil_sight_cap"].lo : 1f));
        chance = can ? Mathf.Max(chance, CODE["veil_sight_floor"].lo) : CODE["veil_sight_floor"].lo;   // v358: no eye is ever wholly blind
        if (viewer != null && TestFoesSee(viewer)) { chance = 100; can = true; }   // v375: Test battle "Foes always hit": foes also see through the veil
        bool seen = UnityEngine.Random.Range(0f, 100f) < chance;
        veilRolled[key] = turn; veilSeen[key] = seen;
        if (!can) TestSeen("veil_floor_roll");
        if (can || seen) CLog(GlimpseLine(viewer, target, seen, kin), viewer, target);   // v227: worded for who looks and who hides (v358: common eyes only when they see)
        if (veilSightLogs++ < 30) Log("veil sight: " + viewer.unit.Name + (viewer.IsPlayed() ? "" : " (enemy)") + " (perception " + per + "%, " + chance.ToString("0.#") + "% chance" + (lite ? ", lite" : "") + ") " + (seen ? "SPOTS " + target.unit.Name : "sees nothing") + " on turn " + turn);
        return seen;
    }
}

// v141: a veiled Deathmaster slips away from a legend who has lost sight of him. Engagement is worked out in
// UnitController.CheckEngaged from MissionManager.GetAllEnemies; while it runs, an enemy Dramatis Persona that does
// not see the veiled Snikch this turn (its perception roll failed) is left out, both ways. So he walks off without a
// Disengage action, its points or its pursuit. Ordinary enemies are untouched (they never see him anyway, and his
// Shadow Stab still needs them in reach).
public static partial class DramatisPersonae
{
    static UnitController engageChecker;
    static int engageLogs;
    public static void EngageCheckBegin(UnitController uc) { engageChecker = uc; }
    public static void EngageCheckEnd() { engageChecker = null; }
    public static List<UnitController> FilterEngageEnemies(List<UnitController> list)
    {
        UnitController me = engageChecker;
        if (me == null || list == null || HasFile(PersonaDir + "disable_veil_sight.txt")) return list;
        try
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                UnitController o = list[i];
                if (o == null || o.unit == null) continue;
                bool drop = false;
                if (IsShadowed(me.unit) && CanSpot(o.unit, me.unit) && HiddenFrom(o, me)) drop = true;
                else if (IsShadowed(o.unit) && CanSpot(me.unit, o.unit) && HiddenFrom(me, o)) drop = true;
                if (!drop) continue;
                // v177: on his own turn the Deathmaster chooses his fights: he may close on an unaware legend and
                // Shadow Stab him (leaving costs him nothing, VeilDisengage, as long as that legend cannot see him)
                UnitController snk = IsShadowed(me.unit) ? me : o;
                UnitController cur = null; try { cur = PandoraSingleton<MissionManager>.Instance.GetCurrentUnit(); } catch { }
                if (cur != null && cur == snk) continue;
                list.RemoveAt(i);
                if ((me.EngagedUnits.Contains(o)) && engageLogs++ < 12) Log("veil sight: " + (IsShadowed(me.unit) ? me.unit.Name : o.unit.Name) + " slips out of " + (IsShadowed(me.unit) ? o.unit.Name : me.unit.Name) + "'s reach unseen");
                if (me.EngagedUnits.Contains(o)) { UnitController sn = IsShadowed(me.unit) ? me : o, ot = sn == me ? o : me; CLogTurn("Unseen, " + CN(sn) + " slips out of " + CN(ot) + "'s reach.", sn, ot); }
            }
        }
        catch { }
        return list;
    }
    // (his turn start already re-checks engagement in StartMove, so a failed roll frees him before he acts)
}

// v157: the AI also hunts what its squad has "spotted". The game marks a unit spotted by a warband whenever that
// unit looks at one of its members (seeing means being seen), so a veiled Deathmaster who watched an enemy was
// remembered and walked up to. The squad's spotted list now drops him, unless the unit whose turn it is is a legend
// who caught a glimpse of him this turn.
public static partial class DramatisPersonae
{
    static int spottedLogs;
    public static List<UnitController> FilterSpotted(List<UnitController> list)
    {
        try
        {
            if (list == null) return list;
            UnitController cur = PandoraSingleton<MissionManager>.Instance.GetCurrentUnit();
            if (list.Count == 0) { PersonaScent(list, cur); return list; }
            for (int i = list.Count - 1; i >= 0; i--)
            {
                UnitController o = list[i];
                if (o == null || o.unit == null || !IsShadowed(o.unit)) continue;
                if (cur != null && cur.unit != null && (TeamOf(cur) == TeamOf(o) || PersonaSpots(cur, o))) continue;
                list.RemoveAt(i);
                if (spottedLogs++ < 10) Log("veil: " + (cur != null && cur.unit != null ? cur.unit.Name + (cur.IsPlayed() ? "" : " (enemy)") : "the enemy") + " has lost the Deathmaster in the shadows");
            }
        }
        catch { }
        try { if (list.Count == 0) PersonaScent(list, PandoraSingleton<MissionManager>.Instance.GetCurrentUnit()); } catch { }
        return list;
    }

    // v178: a hunting legend is never left blind. When an enemy Persona has no foe in sight (his own killing done, the
    // Deathmaster veiled), vanilla AI only takes short random patrol steps, and in a closed yard it never finds the
    // way out. Instead he follows the scent of the nearest foe he could know of (never a veiled Deathmaster) and hunts.
    static int scentLogs, scentTurn = -1; static UnitController scentUnit;
    static void PersonaScent(List<UnitController> list, UnitController cur)
    {
        if (cur == null || cur.unit == null || cur.IsPlayed() || !IsLegend(cur.unit)) return;
        UnitController best = null; float bd = float.MaxValue;
        Vector3 p = ((Component)cur).transform.position;
        foreach (UnitController w in PandoraSingleton<MissionManager>.Instance.GetAliveEnemies(cur.unit.warbandIdx))
        {
            if (w == null || w.unit == null || w.unit.Status == UnitStateId.OUT_OF_ACTION || HiddenFrom(cur, w)) continue;
            float d = (((Component)w).transform.position - p).magnitude;
            if (d < bd) { bd = d; best = w; }
        }
        if (best == null) return;
        list.Add(best);
        int turn = 0; try { turn = PandoraSingleton<MissionManager>.Instance.currentTurn; } catch { }
        if (scentUnit == cur && scentTurn == turn) return;
        scentUnit = cur; scentTurn = turn;
        if (scentLogs++ < 20) Log("persona AI: " + cur.unit.Name + " sees no foe and hunts by scent: " + best.unit.Name + " at " + bd.ToString("0") + " m");
        CLogTurn(CN(cur) + " catches the scent of " + CN(best) + " and hunts.", cur, best);
    }
}

// v158: only a legend may ever glimpse him. (A shared perception rule was considered: perception is 40 + 3 x Alertness
// + skills, and the best vanilla heroes (Augur, Sixth Sense, Greta's Boon) out-perceive every Persona, so no single
// threshold could leave common heroes at zero. They stay at zero.)
public static partial class DramatisPersonae
{
    public static bool CanGlimpse(Unit u) { return IsLegend(u); }
    // v245: may this viewer ever catch a glimpse of this stealthed unit? (the stealther's own level, Core.cs STEALTH)
    public static bool CanSpot(Unit viewer, Unit stealther)
    {
        if (viewer == null) return false;
        if (IsLegend(viewer)) return true;
        int st = StealthOf(stealther);
        Spotters lv = st != 0 ? STEALTH[st].spot : Spotters.Legends;
        if (lv == Spotters.Anyone) return true;
        if (lv == Spotters.Heroes) { UnitTypeId t = viewer.GetUnitTypeId(); return t == UnitTypeId.LEADER || t == UnitTypeId.HERO_1 || t == UnitTypeId.HERO_2 || t == UnitTypeId.HERO_3 || t == UnitTypeId.DRAMATIS; }
        return false;
    }
}

// v162: no common warrior can hold what it cannot see. A veiled Deathmaster stays engaged with ordinary foes (so
// Shadow Stab can still reach them), but Disengage costs him nothing while no engaged enemy can see him, just as
// the game already lets anyone walk free of foes who cannot act. A legend who caught a glimpse of him this turn
// still holds him; one who failed is already out of the engagement (v141).
public static partial class DramatisPersonae
{
    static FieldInfo fExtraOff, fExtraStrat;
    static int disengageLogs;
    static void VeilDisengage(ActionStatus action, UnitController owner)
    {
        if (action.ActionId != UnitActionId.DISENGAGE || owner == null || !IsShadowed(owner.unit)) return;
        if (HasFile(PersonaDir + "disable_veil_sight.txt")) return;
        List<UnitController> eng = owner.EngagedUnits;
        if (eng == null || eng.Count == 0) return;
        for (int i = 0; i < eng.Count; i++)
        {
            UnitController o = eng[i];
            if (o == null || o.unit == null || !o.unit.IsAvailable()) continue;
            if (!HiddenFrom(o, owner)) return;   // someone who sees him has eyes on him (v358: anyone may, by the floor chance)
        }
        if (fExtraOff == null)
        {
            BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic;
            fExtraOff = typeof(ActionStatus).GetField("extraOffensePts", f);
            fExtraStrat = typeof(ActionStatus).GetField("extraStrategyPts", f);
            if (fExtraOff == null || fExtraStrat == null) return;
        }
        if (action.OffensePoints == 0 && action.StrategyPoints == 0 && action.Available) return;
        fExtraOff.SetValue(action, (int)fExtraOff.GetValue(action) - action.OffensePoints);
        fExtraStrat.SetValue(action, (int)fExtraStrat.GetValue(action) - action.StrategyPoints);
        if (!action.Available && action.NotAvailableReason == ActionStatus.AvailableReason.NOT_ENOUGH_POINTS && owner.CanDisengage())
        {
            if (pAvailable == null)
            {
                BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                pAvailable = typeof(ActionStatus).GetProperty("Available", f);
                pReason = typeof(ActionStatus).GetProperty("NotAvailableReason", f);
                pBlocked = typeof(ActionStatus).GetProperty("BlockedByEnchantment", f);
            }
            if (pAvailable != null && pReason != null)
            {
                pAvailable.GetSetMethod(true).Invoke(action, new object[] { true });
                pReason.GetSetMethod(true).Invoke(action, new object[] { ActionStatus.AvailableReason.NONE });
            }
        }
        if (disengageLogs++ < 8) Log("veil: unseen, the Deathmaster slips his engagement for free");
    }
}

// v188: the shadow-walkers (stealth characters). Every stealthy Persona added later goes into this list.
public static partial class DramatisPersonae
{
    // v229: the shadow-walkers, by Persona key; each must have his own persona_darkeye_<key> line (the build checks it)
    public static readonly string[] SHADOW_WALKERS = { "snikch" };
    public static bool IsShadowWalker(Unit u) { return u != null && IsPersona(u) && Array.IndexOf(SHADOW_WALKERS, PERSONAE[(int)u.Id].key) >= 0; }
}

// v203: an Overwatch or Ambush stance springs on whoever moves in its sight; it never asked whether it could see a veiled
// Deathmaster. Now the same rule as every other attack: unseen, he walks past the guns and the waiting blades.
public static partial class DramatisPersonae
{
    static int veilInterruptLogs;
    public static bool VeilInterrupt(UnitController mover, uint senderUID)
    {
        try
        {
            if (mover == null || mover.unit == null || !IsShadowed(mover.unit)) return false;
            UnitController w = PandoraSingleton<MissionManager>.Instance.GetUnitController(senderUID);
            if (w == null || !HiddenFrom(w, mover)) return false;
            if (veilInterruptLogs++ < 10) Log("veil: " + w.unit.Name + "'s stance never sees the Deathmaster pass");
            return true;
        }
        catch { return false; }
    }
}
