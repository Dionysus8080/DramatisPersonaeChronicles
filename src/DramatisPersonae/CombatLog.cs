// v163: the Dramatis Personae speak in the battle's own combat log. Every custom mechanic (veil, stab, bodyguard,
// regeneration, censer, Skitterleap, Bellow, Steady Aim, ...) posts a line there, beside the game's own lines.
// RULE (TEXT_RULES.md): every mechanic of every Persona, old or new, posts a CLog line when it fires.
//  - Names come from the game's own localisation (skill_name_/enchant_title_/item_name_), so they follow the texts.
//  - A line about a unit shows only if the player could see that unit (or it is the player's own), so nothing
//    hidden leaks: a veiled enemy Deathmaster stays silent. Gated chances (veil sight, stab roll) are never shown.
//  - The same line is not repeated within a few seconds (some hooks run several times for one blow).
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    public const string CL_NAME = "#ffcc5fff", CL_FX = "#ff6600ff";
    static readonly Dictionary<string, float> clogSeen = new Dictionary<string, float>();
    static bool clogFailed;

    static bool CanShow(UnitController uc)
    {
        if (uc == null) return true;
        try { return uc.IsPlayed() || uc.IsImprintVisible(); } catch { return false; }
    }
    static UnitController UCOf(Unit u)
    {
        try { return u != null && PandoraSingleton<MissionManager>.Exists() ? PandoraSingleton<MissionManager>.Instance.GetUnitController(u) : null; }
        catch { return null; }
    }

    // post one line; 'about' are the units it reveals (all must be visible to the player)
    public static void CLog(string text, params UnitController[] about)
    {
        try { TestLogLine(text); } catch { }   // v253: the open test list ticks on its log lines
        if (clogFailed || string.IsNullOrEmpty(text) || HasFile(PersonaDir + "disable_combat_log.txt")) return;
        try
        {
            if (!PandoraSingleton<MissionManager>.Exists()) return;
            if (about != null) foreach (UnitController uc in about) if (!CanShow(uc)) return;
            float now = Time.realtimeSinceStartup, t;
            if (clogSeen.TryGetValue(text, out t) && now - t < 4f) return;
            clogSeen[text] = now;
            if (clogSeen.Count > 200) clogSeen.Clear();
            PandoraSingleton<NoticeManager>.Instance.SendNotice(Notices.COMBAT_LOG, text);
            Log("CLOG " + text);
        }
        catch (Exception e) { clogFailed = true; Debug.LogError("[Personae] combat log: " + e); }
    }
    // once per battle turn (for hooks that run every frame, like engagement checks)
    static readonly HashSet<string> clogTurn = new HashSet<string>();
    public static void CLogTurn(string text, params UnitController[] about)
    {
        string k = Turn() + "|" + text;
        if (clogTurn.Contains(k)) return;
        if (about != null) foreach (UnitController uc in about) if (!CanShow(uc)) return;
        if (clogTurn.Count > 400) clogTurn.Clear();
        clogTurn.Add(k);
        CLog(text, about);
    }
    public static void CLog(string text, params Unit[] about)
    {
        UnitController[] a = new UnitController[about == null ? 0 : about.Length];
        for (int i = 0; i < a.Length; i++) a[i] = UCOf(about[i]);
        CLog(text, a);
    }

    // a unit's name, gold for a Persona
    static string CN(Unit u)
    {
        if (u == null) return "?";
        return IsLegend(u) ? "<color=" + CL_NAME + ">" + RivalTag(u) + u.Name + "</color>" : u.Name;
    }
    // v176: with the enemy-Personae test switch two warriors of one name can share a field: the enemy's copy reads
    // "Rival Deathmaster Snikch" in the combat log
    static string RivalTag(Unit u)
    {
        try
        {
            if (!System.IO.File.Exists(DPRoot + "personae/" + TEST_ENEMY_FILE)) return "";
            UnitController uc = PandoraSingleton<MissionManager>.Instance.GetUnitController(u);
            return uc != null && !uc.IsPlayed() ? "Rival " : "";
        }
        catch { return ""; }
    }
    static string CN(UnitController uc) { return uc == null ? "?" : CN(uc.unit); }
    static string LocOr(string key)
    {
        try { string s = PandoraSingleton<LocalizationManager>.Instance.GetStringById(key); return string.IsNullOrEmpty(s) || s == key || s.StartsWith("++") ? null : s; }
        catch { return null; }
    }
    static string CF(string s) { return "<color=" + CL_FX + ">" + s + "</color>"; }
    // names from the game's texts (already gold for skills and items)
    static string SkN(int baseId, string fallback) { return LocOr("skill_name_" + baseId) ?? CF(fallback); }
    static string EnN(int baseId, string fallback) { string s = LocOr("enchant_title_" + baseId); return CF(s ?? fallback); }
    static string ItN(int baseId, string fallback) { return LocOr("item_name_" + baseId) ?? CF(fallback); }
    static string Turns(int n) { return n + (n == 1 ? " turn" : " turns"); }
    static int EnchDur(int baseId, Unit tierOf)
    {
        try { return PandoraSingleton<DataFactory>.Instance.InitData<EnchantmentData>(TE(baseId, tierOf)).Duration; } catch { return 0; }
    }
}
