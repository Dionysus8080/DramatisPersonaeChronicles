using System;
using System.Collections.Generic;
using UnityEngine;

// v145: the Dramatis Personae get their old-world profiles. Tabletop value x5 (a human hero's WS 4 = the game's 20,
// a rat ogre's S 5 = the game's 25). Where the profile beats what a Persona had, both the stat and its maximum rise
// by the same amount: an innate gift, not bought with points, so the gap a player can still fill with points
// (and therefore every skill-point total) stays exactly as it was. The gift scales with the Persona's tier.
public static partial class DramatisPersonae
{
    // order: Str, Tough, Agi, Ld, Int, Alert, WS, BS, Acc  (deltas = tier-4 target minus the v144 tier-4 maximum)
    static readonly AttributeId[] PROF_STAT = { AttributeId.STRENGTH, AttributeId.TOUGHNESS, AttributeId.AGILITY, AttributeId.LEADERSHIP,
        AttributeId.INTELLIGENCE, AttributeId.ALERTNESS, AttributeId.WEAPON_SKILL, AttributeId.BALLISTIC_SKILL, AttributeId.ACCURACY };
    static readonly AttributeId[] PROF_MAX = { AttributeId.STRENGTH_MAX, AttributeId.TOUGHNESS_MAX, AttributeId.AGILITY_MAX, AttributeId.LEADERSHIP_MAX,
        AttributeId.INTELLIGENCE_MAX, AttributeId.ALERTNESS_MAX, AttributeId.WEAPON_SKILL_MAX, AttributeId.BALLISTIC_SKILL_MAX, AttributeId.ACCURACY_MAX };
    // v150: every Persona reaches the top of every characteristic at the height of his legend (Power Fantasy, level 10).
    // PROF_CAP is that top. Below tier 4 the maximum climbs towards it with the tier and the points a player has left to
    // spend keep their room; at tier 4 the characteristic is filled to the top.
    static readonly Dictionary<int, int[]> PROF_CAP = new Dictionary<int, int[]>
    {
        //                         Str Tgh Agi  Ld Int Alr  WS  BS Acc
        { CLASS_SNIKCH,     new[] { 25, 25, 50, 40, 25, 50, 40, 30, 35 } },
        { CLASS_THANQUOL,   new[] { 20, 20, 20, 40, 50, 25, 20, 20, 20 } },   // v242: Agi 20 (Kratch's): a scholar, not a duellist   // v193: Agi 30 (tabletop I6)   // v168: Int 50, the clear first mind of the warband at every tier
        { CLASS_BONERIPPER, new[] { 35, 35, 25, 25, 25, 25, 25, 25, 25 } },
        { CLASS_SKROLK,     new[] { 20, 25, 30, 35, 35, 30, 30, 20, 25 } },   // v193: T 25, WS 30 (tabletop T5, WS6)
        { CLASS_KRATCH,     new[] { 20, 20, 20, 25, 20, 20, 20, 30, 25 } },
    };
    // v310: characteristics a Persona has LESS of than his frame. Boneripper is a rat ogre's corpse driven by Thanquol's
    // will: duller than any living rat ogre (Int 3, a rat ogre's own is 5) and with less presence (Ld 18). He keeps every
    // tier at this level. What the lost Intelligence would have given him against spells and stuns stays his
    // (Moulder's Masterwork). Order as PROF_CAP; 0 = not lowered.
    static readonly Dictionary<int, int[]> PROF_LOWER = new Dictionary<int, int[]>
    {
        //                         Str Tgh Agi  Ld Int Alr  WS  BS Acc
        { CLASS_BONERIPPER, new[] {  0,  0,  0, -1, -2,  0,  0,  0,  0 } },   // -1 = CODE dull_ld, -2 = CODE dull_int
    };
    const int INT_INDEX = 4;
    static bool Lowered(Unit u, int i, out int lo)
    {
        int[] l; lo = 0;
        if (u == null || !PROF_LOWER.TryGetValue(B((int)u.Id), out l) || l[i] == 0) return false;
        lo = l[i] == -1 ? CODE["dull_ld"].lo : l[i] == -2 ? CODE["dull_int"].lo : l[i]; return true;
    }
    static bool profileLogged;
    static readonly Dictionary<Unit, int[]> oldTops = new Dictionary<Unit, int[]>();

    static bool ProfileOff() { try { return System.IO.File.Exists(DPRoot + "personae/disable_profiles.txt"); } catch { return false; } }
    static int profOff = -1;

    static int[] ProfCap(Unit u) { int[] c; return u != null && !LiteFor(u) && PROF_CAP.TryGetValue(B((int)u.Id), out c) ? c : null; }   // v199: none in Lite

    // FixUnitMax tail: remember the ceiling the game (and our older caps) set, then lift it to the legend's top
    static void ProfileTypeMax(Unit u, List<UnitTypeAttributeData> dst)
    {
        if (profOff < 0) profOff = ProfileOff() ? 1 : 0;
        int[] cap = ProfCap(u);
        if (profOff == 1 || dst == null) return;
        if (cap == null) { LiteLowerMax(u, dst); return; }
        if (oldTops.Count > 200) oldTops.Clear();
        int[] tops = new int[PROF_MAX.Length]; for (int i = 0; i < tops.Length; i++) tops[i] = int.MaxValue;
        var sMax = typeof(UnitTypeAttributeData).GetProperty("Max").GetSetMethod(true);
        foreach (UnitTypeAttributeData c in dst)
        {
            int i = Array.IndexOf(PROF_MAX, c.AttributeId); if (i < 0) continue;
            tops[i] = c.Max;
            if (cap[i] > c.Max) sMax.Invoke(c, new object[] { cap[i] });
            int lo; if (Lowered(u, i, out lo) && c.Max > lo) sMax.Invoke(c, new object[] { lo });   // v310
        }
        oldTops[u] = tops;
        if (!profileLogged) { profileLogged = true; Log("old-world profiles: legend caps applied (tier power " + PersonaPower(u) + ")"); }
    }

    // v328: Lite has no legend profile, but a lowered characteristic (Boneripper's dull mind) is lowered there too
    static void LiteLowerMax(Unit u, List<UnitTypeAttributeData> dst)
    {
        int lo0; if (u == null || !LiteFor(u) || !Lowered(u, INT_INDEX, out lo0)) return;
        int[] tops = new int[PROF_MAX.Length]; for (int i = 0; i < tops.Length; i++) tops[i] = int.MaxValue;
        var sMax = typeof(UnitTypeAttributeData).GetProperty("Max").GetSetMethod(true);
        foreach (UnitTypeAttributeData c in dst)
        {
            int i = Array.IndexOf(PROF_MAX, c.AttributeId); if (i < 0) continue;
            tops[i] = c.Max;
            int lo; if (Lowered(u, i, out lo) && c.Max > lo) sMax.Invoke(c, new object[] { lo });
        }
        if (oldTops.Count > 200) oldTops.Clear();
        oldTops[u] = tops;
    }
    static int LiteLowered(Unit u, AttributeId id, int num)
    {
        int i = Array.IndexOf(PROF_MAX, id); if (i < 0) i = Array.IndexOf(PROF_STAT, id);
        int lo; return i >= 0 && Lowered(u, i, out lo) ? Math.Min(num, lo) : num;
    }
    // the old reach of a maximum (raw value under the old ceiling) -> the legend's maximum at this tier
    static int LegendMax(Unit u, int i, int raw, out int curMax)
    {
        int[] cap = ProfCap(u), tops; curMax = raw;
        if (cap == null) return raw;
        if (oldTops.TryGetValue(u, out tops)) curMax = Math.Min(raw, tops[i]);
        int lo; if (Lowered(u, i, out lo)) { curMax = lo; return lo; }   // v310: the room for points is gone too
        if (cap[i] <= curMax) return curMax;
        return curMax + (int)Math.Round((cap[i] - curMax) * PersonaPower(u), MidpointRounding.AwayFromZero);
    }
    // a characteristic: the room left for points is kept below tier 4, filled at tier 4
    static int LegendStat(Unit u, int curStat, int curMax, int maxF)
    {
        curStat = Mathf.Clamp(curStat, 1, Math.Max(1, curMax));
        if (PersonaPower(u) >= 1f) return maxF;
        return curStat + (maxF - curMax);
    }

    static readonly Dictionary<long, int> curMaxCache = new Dictionary<long, int>();
    // Unit.GetBaseAttribute return value (the sheet, and whether a point may be spent)
    public static int PersonaStat(int num, Unit u, AttributeId id)
    {
        try
        {
            if (profOff == 1 || u == null) return num;
            int cls = B((int)u.Id); if (cls < CLASS_SNIKCH || cls > CLASS_KRATCH) return num;
            if (LiteFor(u)) return LiteLowered(u, id, num);   // v328
            int i = Array.IndexOf(PROF_MAX, id);
            if (i >= 0)
            {
                int cm; int mf = LegendMax(u, i, num, out cm);
                curMaxCache[((long)u.GetHashCode() << 8) | (long)i] = cm;
                return mf;
            }
            i = Array.IndexOf(PROF_STAT, id);
            if (i >= 0)
            {
                int maxF = u.GetBaseAttribute(PROF_MAX[i]);
                int cm; if (!curMaxCache.TryGetValue(((long)u.GetHashCode() << 8) | (long)i, out cm)) cm = maxF;
                if (curMaxCache.Count > 4000) curMaxCache.Clear();
                return LegendStat(u, Math.Min(num, cm), cm, maxF);
            }
        }
        catch (Exception e) { Debug.LogError("[Personae] profile stat failed: " + e); }
        return num;
    }

    // v145: blows that slip past a guard (cleave, rake, swift, wild swipe) do not slip past the Deathmaster's,
    // unless another Persona strikes them
    public static int DodgeBypassOf(Unit atk) { return TestFoeStrike(atk) ? 1000 : BypassOf(atk, true); }   // v375: Test battle "Foes always hit"
    public static int ParryBypassOf(Unit atk) { return TestFoeStrike(atk) ? 1000 : BypassOf(atk, false); }
    static int BypassOf(Unit atk, bool dodge)
    {
        int v = 0;
        try
        {
            v = dodge ? atk.DodgeBypass : atk.ParryBypass;
            if (!PandoraSingleton<MissionManager>.Exists()) return v;
            if (v <= 0 && !IsSnikch(atk)) return v;
            foreach (UnitController uc in PandoraSingleton<MissionManager>.Instance.GetAllUnits())
            {
                if (uc == null || uc.unit != atk) continue;
                // v152: the Shadow Stab comes out of nowhere: nothing to dodge, nothing to parry
                if (IsStab(uc))
                {
                    UnitController mk = uc.defenderCtrlr;
                    // v192: no parry: no one parries blades he never saw coming. The dodge is rolled as the game rolls any
                    // dodge (the mark's dodge minus 2 x the attacker's accuracy), shifted like the hit roll and without the
                    // 95% ceiling: a Deathmaster's own dodge (about 325 - 80) gets 5%, anything 240 points short of that none.
                    if (mk == null || mk.unit == null || !dodge)
                    {
                        if (stabBypassLogs++ < 4) Log("shadow stab: no parry against blades never seen");
                        return 1;
                    }
                    if (stabDodgeState < 0)
                    {
                        int want = Mathf.Clamp(mk.unit.DodgeRoll + uc.unit.DodgeDefenderModifier + STAB_DODGE_SHIFT, 0, 100);
                        if (mk.unit.DodgeLeft <= 0) want = 0;
                        int game = Mathf.Clamp(mk.unit.DodgeRoll + uc.unit.DodgeDefenderModifier, 1, Constant.GetInt(ConstantId.MAX_ROLL));
                        float p = want <= 0 ? 0f : Mathf.Min(1f, want / (float)game);
                        stabDodgeState = PandoraSingleton<MissionManager>.Instance.NetworkTyche.Rand(0, 1000) < (int)(p * 1000f) ? 1 : 0;
                        Log("shadow stab: dodge " + mk.unit.DodgeRoll + " " + uc.unit.DodgeDefenderModifier + " " + STAB_DODGE_SHIFT + " = " + want + "% (" + mk.unit.DodgeLeft + " dodge left)" + (stabDodgeState == 1 ? ", the game rolls his dodge" : ", cooked"));
                        if (want > 0) CLogTurn(CN(mk) + " is nearly as quick as the Deathmaster: a " + want + "% chance to twist aside.", uc, mk);
                        if (stabDodgeState == 1) ChronStabMissed(uc, mk, true);
                        else CLogTurn(CN(mk) + " is far too slow to twist aside.", uc, mk);
                    }
                    return stabDodgeState == 1 ? 0 : 1;
                }
                if (v <= 0 || IsLegend(atk)) return v;
                if (uc.defenderCtrlr != null && IsSnikch(uc.defenderCtrlr.unit))
                {
                    Log("the Deathmaster's guard holds: " + (dodge ? "dodge" : "parry") + " bypass refused");
                    CLog(CN(uc.defenderCtrlr) + "'s guard holds: " + CN(uc) + "'s cunning blow finds no gap.", uc, uc.defenderCtrlr);
                    return 0;
                }
                break;
            }
        }
        catch (Exception e) { Debug.LogError("[Personae] bypass guard failed: " + e); }
        return v;
    }

    // v148: Unit.UpdateAttributes builds the real values (the ones dodge, parry and resistances are derived from)
    // from its own sums, not from GetBaseAttribute. The gift goes in right before the game clamps them to their
    // maxima, so clamping works on the shifted range exactly as GetBaseAttribute does.
    static System.Reflection.MethodInfo miAddMod;
    static bool giftLogged;
    public static void PersonaGiftAttributes(Unit u)
    {
        try
        {
            if (profOff == 1 || u == null) return;
            if (ProfCap(u) == null)
            {   // v328: Lite: only the lowered characteristics, and the resistances they would have given
                if (!LiteFor(u)) return;
                for (int i = 0; i < PROF_STAT.Length; i++)
                {
                    int lo; if (!Lowered(u, i, out lo)) continue;
                    if (u.GetAttribute(PROF_MAX[i]) > lo) u.SetAttribute(PROF_MAX[i], lo);
                    if (u.GetAttribute(PROF_STAT[i]) > lo) u.SetAttribute(PROF_STAT[i], lo);
                }
                DullKeepsResists(u);
                return;
            }
            if (miAddMod == null) miAddMod = typeof(Unit).GetMethod("AddAttributeModifier", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            for (int i = 0; i < PROF_STAT.Length; i++)
            {
                int cm, maxF = LegendMax(u, i, u.GetAttribute(PROF_MAX[i]), out cm);
                int raw = u.GetAttribute(PROF_STAT[i]), cur = Mathf.Clamp(raw, 1, Math.Max(1, cm));
                int statF = LegendStat(u, cur, cm, maxF);
                u.SetAttribute(PROF_MAX[i], maxF);
                u.SetAttribute(PROF_STAT[i], statF);
                if (statF > cur && miAddMod != null) miAddMod.Invoke(u, new object[] { AttributeMod.Type.SKILL, PROF_STAT[i], "Living Legend", statF - cur, false });
            }
            DullKeepsResists(u);
            LegendWounds(u);
            if (!giftLogged) { giftLogged = true; Log("old-world profiles: legend values set on the unit's real attributes"); }
        }
        catch (Exception e) { Debug.LogError("[Personae] profile gift failed: " + e); }
    }

    // v310: the Intelligence Boneripper lost does not cost him the magic and stun resistance it gave (1% and 2% a point):
    // he keeps what the legend's Intelligence (its old top, scaled by the tier like every top) would have given him.
    // Added to the raw values before the game derives them from Intelligence, with a line in each tooltip.
    static bool dullLogged;
    static void DullKeepsResists(Unit u)
    {
        int lo; if (!Lowered(u, INT_INDEX, out lo)) return;
        int[] tops; int top = oldTops.TryGetValue(u, out tops) ? tops[INT_INDEX] : lo;
        int legend = LiteFor(u) ? (top == int.MaxValue ? lo : top) : top >= DULL_OLD_INT ? top : top + (int)Math.Round((DULL_OLD_INT - top) * PersonaPower(u), MidpointRounding.AwayFromZero);
        int lost = legend - u.GetAttribute(AttributeId.INTELLIGENCE); if (lost <= 0) return;
        u.SetAttribute(AttributeId.MAGIC_RESISTANCE, u.GetAttribute(AttributeId.MAGIC_RESISTANCE) + lost);
        u.SetAttribute(AttributeId.STUN_RESIST_ROLL, u.GetAttribute(AttributeId.STUN_RESIST_ROLL) + lost * 2);
        if (miAddMod != null)
        {
            string why = PandoraSingleton<LocalizationManager>.Instance.GetStringById("skill_name_boneripper_moulders_masterwork"); why = System.Text.RegularExpressions.Regex.Replace(why ?? "", "<[^>]*>", "");
            if (string.IsNullOrEmpty(why) || why.StartsWith("skill_name_")) why = "Moulder's Masterwork";
            miAddMod.Invoke(u, new object[] { AttributeMod.Type.SKILL, AttributeId.MAGIC_RESISTANCE, why, lost, false });
            miAddMod.Invoke(u, new object[] { AttributeMod.Type.SKILL, AttributeId.STUN_RESIST_ROLL, why, lost * 2, false });
        }
        if (!dullLogged) { dullLogged = true; Log("Boneripper: Int " + u.GetAttribute(AttributeId.INTELLIGENCE) + ", magic resistance +" + lost + ", stun resistance +" + (lost * 2) + " kept"); }
        TestSeen("br_dull");
    }
    static int DULL_OLD_INT { get { return CODE["dull_old_int"].lo; } }   // Boneripper's legend Intelligence before v310

    // v310: Dim as the Vats is gone: Boneripper has no thoughts of his own to lose, he acts when his master's will
    // calls on him. Stupidity.Enter asks HasEnchantment(MENTAL_CONDITION_STUPIDITY) (the rat ogre's frame carries it):
    // for him the answer is no, so the test is never rolled. (Hook in PatcherLib, Stupidity.Enter.)
    static bool willLogged;
    public static bool StupidityOf(Unit u, EnchantmentTypeId id)
    {
        try
        {
            if (id == EnchantmentTypeId.MENTAL_CONDITION_STUPIDITY && IsBoneripper(u))
            {
                if (!willLogged && PandoraSingleton<MissionManager>.Exists())
                {
                    foreach (UnitController uc in PandoraSingleton<MissionManager>.Instance.GetAllUnits())
                        if (uc != null && uc.unit == u && !uc.Engaged)
                        {
                            willLogged = true;
                            CLog(CN(uc) + " has no will to lose: its master's drives it.", uc, uc);
                            break;
                        }
                }
                TestSeen("br_nostupid");
                return false;
            }
        }
        catch (Exception e) { Debug.LogError("[Personae] stupidity check failed: " + e); }
        return u.HasEnchantment(id);
    }

    // v193: Living Legend. A Persona's wounds follow his tabletop Wounds: one Wound is worth a vanilla hero's wounds at
    // the top rank (legend_hero_wounds). WOUND_NATURAL is what each frame gave him at tier 4 before v193; the bonus
    // multiplies whatever he has (rank, gear, AI difficulty), so it scales with the tier like everything else.
    // Wounds (tenths): Snikch 3 (as tough as Thanquol), Thanquol 3, Skrolk 3.5 (the tank of the casters),
    // Boneripper 5 (the bodyguard: tabletop 3 + 2), Kratch 2. Hook: inside PersonaGiftAttributes, before WOUND_PERC.
    static readonly Dictionary<int, int> WOUND_NATURAL = new Dictionary<int, int>
    { { CLASS_SNIKCH, 375 }, { CLASS_THANQUOL, 350 }, { CLASS_BONERIPPER, 1105 }, { CLASS_SKROLK, 686 }, { CLASS_KRATCH, 350 } };
    static readonly Dictionary<int, string> WOUND_KEY = new Dictionary<int, string>
    { { CLASS_SNIKCH, "legend_w_snikch" }, { CLASS_THANQUOL, "legend_w_thanquol" }, { CLASS_BONERIPPER, "legend_w_boneripper" }, { CLASS_SKROLK, "legend_w_skrolk" }, { CLASS_KRATCH, "legend_w_kratch" } };
    static int woundLogs;
    public static float LegendWoundMult(int cls)
    {
        int nat; string k;
        if (!WOUND_NATURAL.TryGetValue(cls, out nat) || !WOUND_KEY.TryGetValue(cls, out k)) return 1f;
        return Mathf.Max(1f, CODE[k].lo / 10f * CODE["legend_hero_wounds"].lo / nat);
    }
    static void LegendWounds(Unit u)
    {
        float m = LegendWoundMult(B((int)u.Id)); if (m <= 1f) return;
        int w0 = u.GetAttribute(AttributeId.WOUND); int bonus = Mathf.RoundToInt(w0 * (m - 1f)); if (bonus <= 0) return;
        u.SetAttribute(AttributeId.WOUND, w0 + bonus);
        if (miAddMod != null) miAddMod.Invoke(u, new object[] { AttributeMod.Type.SKILL, AttributeId.WOUND, "Living Legend", bonus, false });
        if (woundLogs++ < 10) Log("living legend: " + u.Name + " wounds " + w0 + " x" + m.ToString("0.00") + " = " + (w0 + bonus) + " (before wound %)");
    }

    // v152: ActionStatus.GetRoll: the Shadow Stab cannot miss (the game caps every hit roll at 95%)
    public const int STAB_LEGEND_SHIFT = -35;   // v192: the hit roll under Shadow Stab is 380, so a Deathmaster's own guard (250) is struck 95% of the time; up to 245, every time
    public const int STAB_DODGE_SHIFT = -240;   // v192: a Deathmaster's own dodge (~325, -80 from his accuracy) twists aside 5% of the time
    static int stabRollLogs, stabBypassLogs;
    public static int StabRoll(int roll, ActionStatus a, UnitController uc)
    {
        try
        {
            if (uc == null || a == null || a.skillData == null || uc.unit == null) return roll;
            if (B((int)a.skillData.Id) != SHADOW_STAB_SKILL || !IsSnikch(uc.unit)) return roll;
            UnitController def = uc.defenderCtrlr;
            if (def == null && a.Targets != null && a.Targets.Count > 0) def = a.Targets[0];
            // v190: his own hit roll against the mark's melee resistance, as for any blow, only without the game's 95%
            // ceiling: a common mark is struck every time, and only a guard nearly as fine as a Deathmaster's has a small
            // chance to turn it (each point of melee resistance past his reach is 1%). No gate, one formula for all.
            int r = roll;
            if (def != null && def.unit != null)
            {
                r = Mathf.Clamp(uc.unit.CombatMeleeHitRoll - def.unit.MeleeResistance + STAB_LEGEND_SHIFT, 1, 100);
                if (stabRollLogs < 6) Log("shadow stab: hit " + uc.unit.CombatMeleeHitRoll + " - resistance " + def.unit.MeleeResistance + " " + STAB_LEGEND_SHIFT + " = " + r + "% (no 95% ceiling)");
                if (r < 100) CLogTurn(CN(def) + "'s guard is nearly a match for the Deathmaster's: a " + (100 - r) + "% chance to slip the blades.", uc, def);
                else CLogTurn(CN(def) + " never sees the blades coming: no chance to slip them.", uc, def);
            }
            stabRollLogs++;
            return r;
        }
        catch { return roll; }
    }
}

// v177: Blade Knows Blade. A guard is read by a guard as fine as itself: of the melee resistance both fighters hold
// above 100%, 80% stops counting against the attacker. Ordinary fighters (100% or less) are untouched, a common
// blade still cannot reach the Deathmaster, and Snikch against Snikch is an even fight (180 - 250 + 120 = 50%).
// Hook: UnitController.GetMeleeHitRoll(bool) end.
public static partial class DramatisPersonae
{
    public const int DUEL_FLOOR = 100; public const float DUEL_SHARE = 0.867f; public const int SEEN_SHADOW_FLOOR = 10;   // v179: two Deathmasters (170 vs 250) now meet at 50%
    static int duelLogs;
    public static int DuelRoll(int ret, UnitController uc, bool updateModifiers)
    {
        try
        {
            if (uc == null || uc.unit == null || ret <= 0) return ret;
            if (TestFoeStrike(uc.unit)) return Constant.GetInt(ConstantId.MAX_ROLL);   // v375
            UnitController d = uc.defenderCtrlr;
            if (d == null && uc.EngagedUnits.Count > 0 && uc.CurrentAction != null && uc.CurrentAction.ActionId == UnitActionId.MELEE_ATTACK) d = uc.EngagedUnits[0];
            else if (d == null && uc.chargeTargets.Count > 0 && uc.CurrentAction != null && uc.CurrentAction.ActionId == UnitActionId.CHARGE) d = uc.chargeTargets[0];
            if (d == null || d.unit == null || d.Fleeing) return ret;
            int shared = Math.Min(uc.unit.MeleeResistance, d.unit.MeleeResistance) - DUEL_FLOOR;
            int bonus = shared > 0 ? Mathf.RoundToInt(shared * DUEL_SHARE) : 0;
            int basis = uc.unit.CombatMeleeHitRoll - d.unit.MeleeResistance;
            // v240/v245: a stealther caught by someone who can see him (he cannot be struck at all unseen) must keep to the
            // shadows and out of reach, and cannot defend himself as well as in the open: at least a slim chance
            if (IsShadowed(d.unit) && CanSpot(uc.unit, d.unit) && basis + bonus < SEEN_SHADOW_FLOOR) bonus = SEEN_SHADOW_FLOOR - basis;
            if (bonus <= 0) return ret;
            int raw = basis + bonus;
            int r = Mathf.Clamp(raw, 1, Constant.GetInt(ConstantId.MAX_ROLL));
            if (updateModifiers)
            {
                uc.CurrentRollModifiers.Add(new AttributeMod(AttributeMod.Type.SKILL, "Worthy Foe", bonus));
                TestSeen((int)d.unit.Id == 150 ? "worthy_foe_snikch" : "worthy_foe");   // v374
                if (duelLogs++ < 10) Log("blade knows blade: " + uc.unit.Name + " hit " + uc.unit.CombatMeleeHitRoll + " - " + d.unit.Name + "'s resistance " + d.unit.MeleeResistance + " + " + bonus + " = " + r + "% (was " + ret + "%)");
                CLogTurn(CN(uc) + " finds an opening in " + CN(d) + "'s guard that a lesser blade would never see.", uc, d);   // v225: discreet
            }
            return r;
        }
        catch { return ret; }
    }
}

// v224: Venom Knows Venom. Persona against Persona, poison resistance counts for at most persona_poison_resist %:
// a legend's poison is brewed for legends. The poisoner is the unit acting (a strike, a spell), or, for poison
// that works at the victim's own turn start, the Persona who laid it. Hook: Unit.Roll(Tyche, int, AttributeId, ...) start.
public static partial class DramatisPersonae
{
    static int venomLogs;
    public static int PersonaPoisonTarget(Unit u, int target, AttributeId attr)
    {
        try
        {
            if (attr != AttributeId.POISON_RESIST_ROLL || !IsPersona(u) || !PandoraSingleton<MissionManager>.Exists()) return target;
            int cap = CODE["persona_poison_resist"].lo;
            if (target <= cap) return target;
            Unit by = null;
            UnitController cur = PandoraSingleton<MissionManager>.Instance.GetCurrentUnit();
            if (cur != null && cur.unit != null && cur.unit != u) by = cur.unit;
            else
                foreach (Enchantment e in u.Enchantments)
                    if (e != null && e.Data != null && e.Data.AttributeIdDmgResistRoll == AttributeId.POISON_RESIST_ROLL && e.Provider != null && e.Provider != u && IsPersona(e.Provider)) { by = e.Provider; break; }
            if (by == null || !IsPersona(by)) return target;
            if (venomLogs++ < 12) Log("venom knows venom: " + u.Name + "'s poison resistance " + target + "% -> " + cap + "% against " + by.Name);
            CLog(CN(by) + "'s venom finds its way into " + CN(u) + "'s blood.", u, by);   // v225: discreet
            return cap;
        }
        catch { return target; }
    }
}
