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
        try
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
        catch (Exception e) { Debug.LogError("[Personae] baked points: " + e); }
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
