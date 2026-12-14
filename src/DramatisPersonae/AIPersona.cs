// v177: the AI uses the Personae's own skills, and uses them with sense. Hook: AIController.CheckFilters end.
// The game's AI picks at random among the actions its filters call VALID (and only falls back to the rest when none
// is). For an AI-controlled Persona each signature skill is judged here: VALID when it is the right moment,
// EXCLUDED when it would be wasted, left to the game otherwise. Combat log: one line when an AI Persona makes the call.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

public static partial class DramatisPersonae
{
    const int AI_VEIL = 1700, AI_STAB = 1701, AI_RAMPAGE = 1713, AI_SURGE = 1714, AI_SURGE_ENCHANT = 1713, AI_FLESHY = 1729,
              AI_LEPER = 1730, AI_STENCH = 1728, AI_WARPFIRE = 1739, AI_OVERCHARGE = 1740, AI_MARK = 1741,
              AI_SCORCH = 1703, AI_FLENSING = 1704, AI_WARPGALE = 1705, AI_PLAGUE = 1706, AI_CRACK = 1707, AI_THIRTEENTH = 1708,
              AI_PLAGUE_WIND = 1717, AI_PESTILENCE = 1718, AI_STREAM = 1727, AI_WL_STORM = 1744, AI_SOULWITHER = 1745, AI_SOULWITHER_CURSE = 1746,
              AI_MUSK = 1747, AI_MALEDICTION = 1749, AI_MALEDICTION_CURSE = 1750, AI_EYE = 1751, AI_ANOINT = 1754, AI_SHROUD = 1757, AI_WARPMIST = 1760;
    static FieldInfo fAiSkillTargets;
    static bool AiUsedOnTarget(AIController ai, ActionStatus a, UnitController t)
    {
        try
        {
            if (t == null) return false;
            if (fAiSkillTargets == null) fAiSkillTargets = typeof(AIController).GetField("skillTargets", BindingFlags.Instance | BindingFlags.NonPublic);
            var d = fAiSkillTargets == null ? null : fAiSkillTargets.GetValue(ai) as Dictionary<SkillId, List<UnitController>>;
            if (d == null) return false;
            foreach (var kv in d) if (B((int)kv.Key) == B((int)a.skillData.Id) && kv.Value != null && kv.Value.Contains(t)) return true;
        }
        catch { }
        return false;
    }
    // enemies of 'me' within radius of a point (the spell's target), the veiled excepted
    static int EnemiesAround(UnitController me, UnitController centre, float radius)
    {
        if (centre == null) return 0;
        int n = 0;
        try
        {
            Vector3 p = ((Component)centre).transform.position;
            foreach (UnitController w in PandoraSingleton<MissionManager>.Instance.GetAliveEnemies(me.unit.warbandIdx))
            {
                if (w == null || w.unit == null || w.unit.Status == UnitStateId.OUT_OF_ACTION || HiddenFrom(me, w)) continue;
                if ((((Component)w).transform.position - p).magnitude <= radius) n++;
            }
        }
        catch { }
        return n;
    }
    static bool BigGame(UnitController t) { return t != null && t.unit != null && (IsLegend(t.unit) || t.unit.GetUnitTypeId() == UnitTypeId.LEADER || t.unit.CurrentWound >= 250); }
    static FieldInfo fAiUsedTurn;
    static int aiBrainLogs;
    static bool AiUsedThisTurn(AIController ai, ActionStatus a)
    {
        try
        {
            if (fAiUsedTurn == null) fAiUsedTurn = typeof(AIController).GetField("usedSkillTurn", BindingFlags.Instance | BindingFlags.NonPublic);
            var l = fAiUsedTurn == null ? null : fAiUsedTurn.GetValue(ai) as List<SkillId>;
            if (l == null) return false;
            foreach (SkillId s in l) if (B((int)s) == B((int)a.skillData.Id)) return true;
        }
        catch { }
        return false;
    }
    static int EnemiesNear(UnitController me, float radius, bool needSight)
    {
        int n = 0;
        try
        {
            Vector3 p = ((Component)me).transform.position;
            foreach (UnitController w in PandoraSingleton<MissionManager>.Instance.GetAliveEnemies(me.unit.warbandIdx))
            {
                if (w == null || w.unit == null || w.unit.Status == UnitStateId.OUT_OF_ACTION) continue;
                if ((((Component)w).transform.position - p).magnitude > radius) continue;
                if (needSight && !ClearSight(((Component)w).transform.position + Vector3.up * 1.3f, p + Vector3.up * 1.6f, w, me)) continue;
                if (HiddenFrom(me, w)) continue;
                n++;
            }
        }
        catch { }
        return n;
    }
    static float WoundRatio(Unit u) { return u == null || u.Wound <= 0 ? 1f : (float)u.CurrentWound / u.Wound; }

    public static AiFilterResultId PersonaAIFilter(AiFilterResultId ret, AIController ai, ActionStatus a)
    {
        try
        {
            if (ai == null || a == null || a.skillData == null) return ret;
            UnitController me = PandoraSingleton<MissionManager>.Instance.GetCurrentUnit();
            if (me == null || me.unit == null || me.AICtrlr != ai || !IsLegend(me.unit)) return ret;
            UnitController t = ai.targetEnemy;
            int id = B((int)a.skillData.Id);
            string why = null; AiFilterResultId r = ret;
            switch (id)
            {
                // ---- v204: no wasted turns ----
                case 630: case 631: case 632:   // a Mordheim map: the AI already knows the streets
                    r = AiFilterResultId.EXCLUDED; break;
                case 72: case 73: case 335: case 336: case 337: case 338: case 359: case 360: case 559: case 560:
                    // a stance ends the hunt: not while the scent is fresh and he has barely moved this turn
                    if (!me.Engaged && !me.HasEnemyInSight() && MovedThisTurn(me) < 2f) { r = AiFilterResultId.EXCLUDED; why = null; }
                    break;
                case AI_VEIL:   // into the shadows before the knives come out, and again as soon as they gather
                    if (IsShadowed(me.unit)) { r = AiFilterResultId.EXCLUDED; break; }
                    if (me.Engaged || EnemiesNear(me, 30f, false) > 0) { r = AiFilterResultId.VALID; why = "draws the shadows about him"; }
                    break;
                case AI_STAB:   // always, if the blades can reach: the best mark is another legend
                    r = AiFilterResultId.VALID; why = "chooses his mark";
                    break;
                case AI_RAMPAGE:    // the sweep pays off on a crowd; on one foe a plain blow does as well
                    if (me.EngagedUnits.Count >= 2 || EnemiesNear(me, 2.5f, false) >= 2) { r = AiFilterResultId.VALID; why = "rampages through the press"; }
                    break;
                case AI_SURGE:  // once, when the fight is on and there is blood to spare; never stacked on itself
                    if (HasTier(me.unit, AI_SURGE_ENCHANT) || AiUsedThisTurn(ai, a) || WoundRatio(me.unit) < 0.35f) { r = AiFilterResultId.EXCLUDED; break; }
                    if (me.Engaged || EnemiesNear(me, 12f, false) > 0) { r = AiFilterResultId.VALID; why = "lets the warpstone surge"; }
                    else r = AiFilterResultId.EXCLUDED;
                    break;
                case BELLOW_SKILL:  // only when it will goad more than the one already in front of him
                    {
                        float rad = 8f; try { rad = CODE_TIER["bellow_radius"][PersonaTier(me.unit)]; } catch { }
                        int n = EnemiesNear(me, rad, true);
                        if (n >= 2) { r = AiFilterResultId.VALID; why = "fills his lungs (" + n + " foes in earshot)"; }
                        else r = AiFilterResultId.EXCLUDED;
                    }
                    break;
                case AI_FLESHY: // never on top of itself while he is still whole enough
                    if (HasTier(me.unit, FLESHY_ENCHANT) && WoundRatio(me.unit) > 0.5f) { r = AiFilterResultId.EXCLUDED; break; }
                    if (WoundRatio(me.unit) < 0.7f) { r = AiFilterResultId.VALID; why = "calls on Grandfather Nurgle's bounty"; }
                    break;
                case AI_LEPER:
                    if (AiUsedThisTurn(ai, a)) r = AiFilterResultId.EXCLUDED;
                    else if (me.Engaged || EnemiesNear(me, 6f, false) > 0) r = AiFilterResultId.VALID;
                    break;
                case AI_STENCH:
                    if (AiUsedThisTurn(ai, a)) r = AiFilterResultId.EXCLUDED;
                    else if (EnemiesAround(me, t, 4f) >= 2) { r = AiFilterResultId.VALID; why = "lets the Stench of Nurgle roll out"; }
                    else r = AiFilterResultId.EXCLUDED;
                    break;
                case AI_MARK:   // mark the prey first, once a turn, when there is prey in sight
                    if (AiUsedThisTurn(ai, a) || !me.HasEnemyInSight()) r = AiFilterResultId.EXCLUDED;
                    else { r = AiFilterResultId.VALID; why = "marks his prey"; }
                    break;
                case AI_OVERCHARGE: // the big round is for big game
                    if (t != null && t.unit != null && (IsLegend(t.unit) || t.unit.CurrentWound >= 250)) { r = AiFilterResultId.VALID; why = "loads an overcharged round for " + t.unit.Name; }
                    else r = AiFilterResultId.EXCLUDED;
                    break;
                case AI_WARPFIRE:
                    r = AiFilterResultId.VALID;
                    break;
                // ---- v178: Thanquol ----
                case AI_THIRTEENTH: // the Council's own curse: for a crowd, or for a legend
                    if (EnemiesAround(me, t, 4f) >= 2 || BigGame(t)) { r = AiFilterResultId.VALID; why = "begins the Dreaded Thirteenth"; }
                    else r = AiFilterResultId.EXCLUDED;
                    break;
                case AI_SCORCH:
                    if (EnemiesAround(me, t, 5f) >= 2) { r = AiFilterResultId.VALID; why = "pours warpfire on a knot of foes"; }
                    break;
                case AI_PLAGUE:
                    if (AiUsedThisTurn(ai, a)) r = AiFilterResultId.EXCLUDED;
                    else if (EnemiesAround(me, t, 5f) >= 2) { r = AiFilterResultId.VALID; why = "looses a tide of rats"; }
                    else r = AiFilterResultId.EXCLUDED;
                    break;
                case AI_WARPGALE:   // blinds archers and slows a crowd; wasted on one lone swordsman
                    if (AiUsedThisTurn(ai, a)) r = AiFilterResultId.EXCLUDED;
                    else if (EnemiesAround(me, t, 6f) >= 3 || (EnemiesAround(me, t, 6f) >= 2 && t != null && t.HasRange())) { r = AiFilterResultId.VALID; why = "calls the howling warpgale"; }
                    else r = AiFilterResultId.EXCLUDED;
                    break;
                case AI_WL_STORM:   // v243: a tight burst: for two foes together, or a legend
                    if (EnemiesAround(me, t, 2f) >= 2 || BigGame(t)) { r = AiFilterResultId.VALID; why = "calls down a warp lightning storm"; }
                    break;
                case AI_SOULWITHER: // v243: one curse per victim, on the dangerous ones
                    if (t == null || t.unit == null || HasTier(t.unit, AI_SOULWITHER_CURSE) || AiUsedOnTarget(ai, a, t)) r = AiFilterResultId.EXCLUDED;
                    else if (BigGame(t) || t.Engaged) { r = AiFilterResultId.VALID; why = "withers " + t.unit.Name; }
                    break;
                // ---- v247: his own spin on the vanilla spells ----
                case AI_MUSK:       // once a turn, when the fighting is near
                    if (AiUsedThisTurn(ai, a)) r = AiFilterResultId.EXCLUDED;
                    else if (me.Engaged || EnemiesNear(me, 12f, false) > 0) { r = AiFilterResultId.VALID; why = "drenches his rats in the Grey Seer's musk"; }
                    break;
                case AI_MALEDICTION: // one per victim, on the dangerous ones
                    if (t == null || t.unit == null || HasTier(t.unit, AI_MALEDICTION_CURSE) || AiUsedOnTarget(ai, a, t)) r = AiFilterResultId.EXCLUDED;
                    else if (BigGame(t) || t.Engaged) { r = AiFilterResultId.VALID; why = "curses " + t.unit.Name; }
                    break;
                case AI_EYE:
                    if (EnemiesAround(me, t, 6f) >= 2 || BigGame(t)) { r = AiFilterResultId.VALID; why = "turns the Eye of the Horned Rat on them"; }
                    break;
                case AI_ANOINT:
                    if (AiUsedThisTurn(ai, a)) r = AiFilterResultId.EXCLUDED;
                    else if (me.Engaged || EnemiesNear(me, 10f, false) > 0) { r = AiFilterResultId.VALID; why = "anoints a champion in warpfilth"; }
                    break;
                case AI_SHROUD:
                case AI_WARPMIST:
                    if (AiUsedThisTurn(ai, a)) r = AiFilterResultId.EXCLUDED;
                    else if (EnemiesAround(me, t, 7f) >= 2) { r = AiFilterResultId.VALID; why = id == AI_SHROUD ? "raises the Shroud of the Horned Rat" : "looses a cloud of burning warpstone dust"; }
                    else r = AiFilterResultId.EXCLUDED;
                    break;
                case AI_FLENSING:
                    if (BigGame(t)) { r = AiFilterResultId.VALID; why = "flays " + t.unit.Name; }
                    break;
                case AI_CRACK:      // a stunned foe is already helpless
                    if (t != null && t.unit != null && t.unit.Status == UnitStateId.STUNNED) r = AiFilterResultId.EXCLUDED;
                    else if (BigGame(t) || (t != null && t.Engaged)) { r = AiFilterResultId.VALID; why = "splits the earth under " + t.unit.Name; }
                    break;
                // ---- v178: Skrolk ----
                case AI_PESTILENCE: // one plague per victim is enough
                    if (AiUsedOnTarget(ai, a, t)) r = AiFilterResultId.EXCLUDED;
                    else if (BigGame(t)) { r = AiFilterResultId.VALID; why = "points at " + t.unit.Name; }
                    break;
                case AI_PLAGUE_WIND:
                    if (AiUsedThisTurn(ai, a)) r = AiFilterResultId.EXCLUDED;
                    else if (EnemiesAround(me, t, 4f) >= 2) { r = AiFilterResultId.VALID; why = "calls the Plague Wind"; }
                    else r = AiFilterResultId.EXCLUDED;
                    break;
                case AI_STREAM:     // the cone is 8 m: worth it on two or more
                    if (EnemiesNear(me, 8f, false) >= 2) { r = AiFilterResultId.VALID; why = "vomits the Stream of Corruption"; }
                    break;
            }
            if (why != null && r == AiFilterResultId.VALID && aiBrainLogs++ < 60) Log("persona AI: " + me.unit.Name + " " + why);
            return r;
        }
        catch { return ret; }
    }

    // v178: Warpstone Surge does not stack: while it runs, using it again would only restart it and cost another
    // 50-70 wounds for nothing. It is greyed out until it has run its course (for the player and the AI alike).
    static int surgeLogs;
    static void SurgeRunning(ActionStatus action, UnitController owner)
    {
        if (action.skillData == null || B((int)action.skillData.Id) != AI_SURGE || owner == null || owner.unit == null) return;
        Enchantment run = null;
        foreach (Enchantment e in owner.unit.Enchantments) if (e != null && B((int)e.Id) == AI_SURGE_ENCHANT) { run = e; break; }
        if (run == null || reflectionFailed) return;
        if (pAvailable == null)
        {
            BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            pAvailable = typeof(ActionStatus).GetProperty("Available", f);
            pReason = typeof(ActionStatus).GetProperty("NotAvailableReason", f);
            pBlocked = typeof(ActionStatus).GetProperty("BlockedByEnchantment", f);
            if (pAvailable == null || pReason == null || pBlocked == null) { reflectionFailed = true; return; }
        }
        pAvailable.GetSetMethod(true).Invoke(action, new object[] { false });
        pReason.GetSetMethod(true).Invoke(action, new object[] { ActionStatus.AvailableReason.BLOCKED_BY_ENCHANTMENT });
        pBlocked.GetSetMethod(true).Invoke(action, new object[] { run.Id });
        if (surgeLogs++ < 4) Log("warpstone surge: greyed out while it is still running");
    }
}

public static partial class DramatisPersonae
{
    // v224: a skill whose whole effect is a non-stacking state on its user (Shadow Veil and the like) is greyed out
    // while that state still runs, for the player and the AI alike: using it again would only waste the points
    static readonly Dictionary<int, EnchantmentId[]> selfOnly = new Dictionary<int, EnchantmentId[]>();
    static int nonStackLogs;
    static EnchantmentId[] SelfOnlyStates(SkillData sd)
    {
        EnchantmentId[] r;
        if (selfOnly.TryGetValue((int)sd.Id, out r)) return r;
        r = new EnchantmentId[0];
        try
        {
            if ((sd.UnitActionId == UnitActionId.SKILL || sd.UnitActionId == UnitActionId.SPELL) && (sd.TargetingId == TargetingId.NONE || sd.TargetingId == TargetingId.SINGLE_TARGET))
            {
                DataFactory df = PandoraSingleton<DataFactory>.Instance;
                List<SkillEnchantmentData> rows = df.InitData<SkillEnchantmentData>("fk_skill_id", ((int)sd.Id).ToString());
                var ids = new List<EnchantmentId>(); bool ok = rows.Count > 0;
                foreach (SkillEnchantmentData row in rows)
                {
                    if (!row.Self || row.TargetSelf || row.TargetAlly || row.TargetEnemy || row.EnchantmentTriggerId != EnchantmentTriggerId.NONE) { ok = false; break; }
                    EnchantmentData ed = df.InitData<EnchantmentData>((int)row.EnchantmentId);
                    if (ed == null || ed.Stackable) { ok = false; break; }
                    if (!ids.Contains(row.EnchantmentId)) ids.Add(row.EnchantmentId);
                }
                if (ok) r = ids.ToArray();
            }
        }
        catch { r = new EnchantmentId[0]; }
        selfOnly[(int)sd.Id] = r;
        return r;
    }
    static void NonStackRunning(ActionStatus action, UnitController owner)
    {
        if (action.skillData == null || owner == null || owner.unit == null || reflectionFailed) return;
        EnchantmentId[] st = SelfOnlyStates(action.skillData);
        if (st.Length == 0) return;
        foreach (EnchantmentId id in st) if (!owner.unit.HasEnchantment(id)) return;
        if (pAvailable == null)
        {
            BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            pAvailable = typeof(ActionStatus).GetProperty("Available", f);
            pReason = typeof(ActionStatus).GetProperty("NotAvailableReason", f);
            pBlocked = typeof(ActionStatus).GetProperty("BlockedByEnchantment", f);
            if (pAvailable == null || pReason == null || pBlocked == null) { reflectionFailed = true; return; }
        }
        pAvailable.GetSetMethod(true).Invoke(action, new object[] { false });
        pReason.GetSetMethod(true).Invoke(action, new object[] { ActionStatus.AvailableReason.BLOCKED_BY_ENCHANTMENT });
        pBlocked.GetSetMethod(true).Invoke(action, new object[] { st[0] });
        if (nonStackLogs++ < 12) Log("non-stacking skill " + action.skillData.Name + " greyed out: " + st[0] + " still runs on " + owner.unit.Name);
    }
    // v204: how far a unit has come since its turn began (UnitController.startPosition, set by the game at turn start)
    public static float MovedThisTurn(UnitController uc)
    {
        try { return Vector3.Distance(((Component)uc).transform.position, uc.startPosition); } catch { return 99f; }
    }
}
