// v169: skills baked into a Persona's own passives. When vanilla skills a Persona carried are folded into his unique
// skills (Skrolk: ten stat passives and Demoralize became Blessings of Corruption and part of Plague Lord), the points
// they cost stay spent: the Persona's earned skill points shrink by the baked cost, in proportion to how far up the
// ranks he is (all of it at the top). Never below what he has already spent, so no hero ends up owing points.
// Standing rule: a Persona's list stays lean; what he is, lives in his own skills.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

public static partial class DramatisPersonae
{
    // class -> skill points (at the top rank) already paid for by what his own skills now hold
    static readonly Dictionary<int, int> BAKED_SKILL_POINTS = new Dictionary<int, int>
    {
        { CLASS_SKROLK, 44 },   // Poison Expert, Avoid, Knowledge of Mordheim, Warp Resistance, Channeling, Expert and
                                // Improved Casting, Resilient, Hardy, Unstoppable, Demoralize (mastered, 4 each)
    };
    static FieldInfo fTotalSkill, fSpentSkill, fRanksData;
    static int bakedLogs;

    // hook: end of Unit.CalculateProgressionPoints
    public static void PersonaBakedPoints(Unit u)
    {
        try { PersonaBakedPointsInner(u); } catch (Exception e) { Debug.LogError("[Personae] baked points: " + e); }
        try { PersonaNoSurplus(u); } catch (Exception e) { Debug.LogError("[Personae] no surplus: " + e); }
    }
    // v312b: at the top rank a Persona's rank table pays exactly what he has learned, so nothing may be left over. If a
    // conversion ever leaves points unspent there, the surplus is folded away (and logged, with what he holds, so the
    // cause can be found). Below the top rank nothing is touched: those points are the player's to spend.
    static FieldInfo fTotalSpell, fSpentSpell; static int surplusLogs;
    static void PersonaNoSurplus(Unit u)
    {
        if (u == null || !PERSONAE.ContainsKey(B((int)u.Id)) || u.UnitSave == null) return;
        BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic;
        if (fTotalSkill == null) { fTotalSkill = typeof(Unit).GetField("totalSkillPoints", f); fSpentSkill = typeof(Unit).GetField("spentSkillPoints", f); fRanksData = typeof(Unit).GetField("ranksData", f); }
        if (fTotalSpell == null) { fTotalSpell = typeof(Unit).GetField("totalSpellPoints", f); fSpentSpell = typeof(Unit).GetField("spentSpellPoints", f); }
        if (fTotalSkill == null || fSpentSkill == null || fRanksData == null || fTotalSpell == null || fSpentSpell == null) return;
        List<UnitJoinUnitRankData> ranks = fRanksData.GetValue(u) as List<UnitJoinUnitRankData>;
        if (ranks == null || ranks.Count == 0 || u.UnitSave.rankId < ranks[ranks.Count - 1].UnitRankId) return;
        foreach (FieldInfo[] pr in new[] { new[] { fTotalSkill, fSpentSkill }, new[] { fTotalSpell, fSpentSpell } })
        {
            int total = (int)pr[0].GetValue(u), spent = (int)pr[1].GetValue(u);
            if (total <= spent) continue;
            pr[0].SetValue(u, spent);
            TestSeen("persona_surplus");
            if (surplusLogs++ < 8)
            {
                string held = string.Join(", ", u.UnitSave.activeSkills.ConvertAll(x => ((int)x).ToString()).ToArray()) + " | " +
                              string.Join(", ", u.UnitSave.passiveSkills.ConvertAll(x => ((int)x).ToString()).ToArray()) + " | " +
                              string.Join(", ", u.UnitSave.spells.ConvertAll(x => ((int)x).ToString()).ToArray());
                Log("persona surplus folded: " + u.Name + " " + (pr[0] == fTotalSkill ? "skill" : "spell") + " points " + total + " -> " + spent + " (holds " + held + ")");
            }
        }
    }
    static void PersonaBakedPointsInner(Unit u)
    {
        {
            int baked;
            if (u == null || !BAKED_SKILL_POINTS.TryGetValue(B((int)u.Id), out baked) || baked <= 0) return;
            if (fTotalSkill == null)
            {
                BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic;
                fTotalSkill = typeof(Unit).GetField("totalSkillPoints", f);
                fSpentSkill = typeof(Unit).GetField("spentSkillPoints", f);
                fRanksData = typeof(Unit).GetField("ranksData", f);
                if (fTotalSkill == null || fSpentSkill == null || fRanksData == null) { BAKED_SKILL_POINTS.Clear(); return; }
            }
            int total = (int)fTotalSkill.GetValue(u), spent = (int)fSpentSkill.GetValue(u), all = 0;
            List<UnitJoinUnitRankData> ranks = fRanksData.GetValue(u) as List<UnitJoinUnitRankData>;
            if (ranks != null) foreach (UnitJoinUnitRankData r in ranks) all += r.Skill;
            if (all <= 0 || total <= 0) return;
            int share = (int)Math.Round(baked * Math.Min(1.0, (double)total / all), MidpointRounding.AwayFromZero);
            int cut = Math.Max(0, Math.Min(share, total - spent));
            if (cut <= 0) return;
            fTotalSkill.SetValue(u, total - cut);
            if (bakedLogs++ < 6) Log("persona baked skills: " + u.Name + " skill points " + total + " -> " + (total - cut) + " (spent " + spent + ")");
        }
    }
}

public static partial class DramatisPersonae
{
    const int SPREADING_DESPAIR_ENCHANT = 423;   // the vanilla demoralizing blow, now dealt by Blessings of Corruption
    // v169 hook 55: Unit.AddEnchantment start. Baked-in mechanics come from the database, so the log line is posted here.
    public static void PersonaEnchantLog(Unit target, EnchantmentId id, Unit provider)
    {
        try
        {
            ChronAfflict(target, provider);
            if ((int)id != SPREADING_DESPAIR_ENCHANT || provider == null || target == null || provider == target) return;
            if ((int)provider.Id != CLASS_SKROLK) return;
            CLog(CN(target) + " reels from the rot of " + CN(provider) + "'s blows: Spreading Despair, " + EnN(SPREADING_DESPAIR_ENCHANT, "Demoralized") + ".", provider, target);
        }
        catch (Exception e) { Log("PersonaEnchantLog: " + e.Message); }
    }
}
