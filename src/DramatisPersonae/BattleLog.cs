// v122: a battle trace for the five Dramatis Personae, for test battles. Every line starts "[Personae] BATTLE".
//  - each persona's turn start: wounds, OP/SP, status and every active enchantment (custom ones marked *)
//  - every action a persona takes: skill or spell, its target and the target's wounds
//  - every time a persona is the target of someone else's action
//  - a summary per persona at the end of the battle
// kratch/disable_battle_log.txt turns it off.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public static partial class DramatisPersonae
{
    class BStat { public int turns, actions, targeted, wMin = int.MaxValue, wStart = -1, wLast; public Dictionary<string, int> used = new Dictionary<string, int>(); }
    static readonly Dictionary<string, BStat> bstats = new Dictionary<string, BStat>();
    static bool blogFailed; static object blogMission;
    static bool BlogOn()
    {
        if (blogFailed) return false;
        if (HasFile(KratchDir + "disable_battle_log.txt")) return false;
        if (!PandoraSingleton<MissionManager>.Exists()) return false;
        object mm = PandoraSingleton<MissionManager>.Instance;
        if (!ReferenceEquals(mm, blogMission)) { blogMission = mm; bstats.Clear(); }
        return true;
    }
    static string PKey(Unit u)
    {
        PersonaDef p; if (u == null || !PERSONAE.TryGetValue((int)u.Id, out p)) return null;
        string side = "";
        try { UnitController uc = PandoraSingleton<MissionManager>.Instance.GetUnitController(u); if (uc != null && !uc.IsPlayed()) side = " (enemy)"; } catch { }
        return p.key + side;
    }
    static BStat BS(string key) { BStat s; if (!bstats.TryGetValue(key, out s)) { s = new BStat(); bstats[key] = s; } return s; }
    static int Turn() { try { return PandoraSingleton<MissionManager>.Instance.currentTurn; } catch { return -1; } }
    static string Wounds(Unit u) { return u.CurrentWound + "/" + u.Wound; }

    // from the turn-start hook (Unit.ApplyTurnStartEnchantments)
    static void BattleTurnLog(Unit u)
    {
        try
        {
            if (u == null || !BlogOn()) return;
            string key = PKey(u); if (key == null) return;
            BStat s = BS(key); s.turns++;
            if (s.wStart < 0) s.wStart = u.CurrentWound;
            s.wLast = u.CurrentWound; s.wMin = Math.Min(s.wMin, u.CurrentWound);
            StringBuilder sb = new StringBuilder();
            if (u.Enchantments != null)
                foreach (Enchantment e in u.Enchantments)
                {
                    if (e == null || e.Data == null) continue;
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append(B((int)e.Id) >= 1700 ? "*" : "").Append(e.Data.Name);
                    if (e.Duration > 0) sb.Append("(").Append(e.Duration).Append(")");
                }
            Log("BATTLE T" + Turn() + " " + key + " turn start: wounds " + Wounds(u) + ", OP " + u.CurrentOffensePoints + "/" + u.OffensePoints
                + ", SP " + u.CurrentStrategyPoints + "/" + u.StrategyPoints + ", " + u.Status + (sb.Length > 0 ? ", enchantments: " + sb : "")
                + "; guard: dodge " + Mathf.Clamp(u.DodgeRoll, 0, 95) + "% (raw " + u.DodgeRoll + ") x" + u.DodgeLeft + ", parry " + Mathf.Clamp(u.ParryingRoll, 0, 95) + "% x" + u.ParryLeft + ", melee resistance " + u.MeleeResistance);   // v189
        }
        catch (Exception e) { blogFailed = true; Debug.LogError("[Personae] battle log: " + e); }
    }

    // from the ActionStatus.Activate hook
    static void BattleActionLog(ActionStatus action, UnitController owner)
    {
        try
        {
            if (action == null || owner == null || owner.unit == null || action.skillData == null || !BlogOn()) return;
            UnitController tgt = owner.defenderCtrlr;
            string me = PKey(owner.unit), them = tgt != null && tgt.unit != null && tgt != owner ? PKey(tgt.unit) : null;
            if (me == null && them == null) return;
            string skill = action.skillData.Name ?? "?";
            int cut = skill.IndexOf("___"); if (cut > 0) skill = skill.Substring(0, cut);
            string what = skill + " [" + (int)action.SkillId + ", " + action.ActionId + "]";
            string tdesc = tgt != null && tgt.unit != null && tgt != owner ? tgt.unit.Name + " (" + Wounds(tgt.unit) + ")" : "-";
            if (me != null)
            {
                BStat s = BS(me); s.actions++;
                int n; s.used.TryGetValue(skill, out n); s.used[skill] = n + 1;
                Log("BATTLE T" + Turn() + " " + me + " uses " + what + " -> " + tdesc + "; own wounds " + Wounds(owner.unit) + ", OP " + owner.unit.CurrentOffensePoints + ", SP " + owner.unit.CurrentStrategyPoints + ", moved " + MovedThisTurn(owner).ToString("0.0") + " m");
            }
            if (them != null)
            {
                BS(them).targeted++;
                Log("BATTLE T" + Turn() + " " + them + " targeted by " + owner.unit.Name + " with " + what + "; wounds " + Wounds(tgt.unit));
            }
        }
        catch (Exception e) { blogFailed = true; Debug.LogError("[Personae] battle log: " + e); }
    }

    // from the end-of-battle hook (before the ammo bill)
    static void BattleSummary()
    {
        try
        {
            if (blogFailed || bstats.Count == 0) return;
            foreach (KeyValuePair<string, BStat> kv in bstats)
            {
                BStat s = kv.Value; StringBuilder sb = new StringBuilder();
                foreach (KeyValuePair<string, int> u in s.used) { if (sb.Length > 0) sb.Append(", "); sb.Append(u.Key).Append(" x").Append(u.Value); }
                Log("BATTLE summary " + kv.Key + ": " + s.turns + " turns, " + s.actions + " actions, targeted " + s.targeted + "x, wounds " + s.wStart + " at start, lowest " + (s.wMin == int.MaxValue ? -1 : s.wMin) + ", last " + s.wLast + (sb.Length > 0 ? "; used: " + sb : ""));
            }
            bstats.Clear();
        }
        catch (Exception e) { Debug.LogError("[Personae] battle summary: " + e); }
    }
}
