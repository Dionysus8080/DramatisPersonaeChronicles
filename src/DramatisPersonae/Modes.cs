// v199: Dramatis Personae Chronicles - Vol. 1: The Skaven. Install modes and the main menu badge.
// The installer writes the mode into the volume's own folder, DramatisPersonae/Skaven/ (v246; personae/ before):
//   lite.txt     present: the player's Personae are Lite (absent: Power Fantasy)
//   player_off.txt  present: no Personae on the player's hire list (a vanilla warband)
//   ai_full.txt  AI warbands may field Power Fantasy Personae      ai_lite.txt  ... Lite Personae   (neither: no AI Personae)
// Lite: half power. The tiers stop at the second (40% from level 1, 60% from level 7, never 80/100%), common hero
// limits (no raised characteristic, Offense or Strategy caps, no Living Legend wounds), and mortal: injuries and
// death as for any hero (gold items stay theirs and are lost with them).
// Each side follows its own mode: a battle unit is the AI's when the game creates it for an AI warband
// (UnitController.FirstSyncInit), everything else (the hideout) is the player's.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

public static partial class DramatisPersonae
{
    public const string MOD_TITLE = "Dramatis Personae Chronicles";
    public const string MOD_VOLUME = "Vol. 1: The Skaven";
    public const string MOD_LABEL = "1.0.1-dev";   // v407: the public version players see; MOD_VERSION stays the build number
    public const string MOD_VERSION = "409";

    // v246: each volume keeps its own modes in its own folder (DramatisPersonae/<volume>/lite.txt, player_off.txt,
    // ai_full.txt, ai_lite.txt), written by its own installer, so volumes are set apart and each can read the others'.
    // An install older than v246 kept them in personae/: still read, as that volume's.
    public const string VOL1 = "Skaven";
    // which volume each Persona class comes from (a volume adds its own classes here)
    public static readonly Dictionary<int, string> VOLUME_OF = new Dictionary<int, string> { { 150, VOL1 }, { 151, VOL1 }, { 152, VOL1 }, { 153, VOL1 }, { 154, VOL1 } };
    static string VolOf(int classId) { string v; return VOLUME_OF.TryGetValue(B(classId), out v) ? v : VOL1; }
    static string VolOf(UnitSave us) { return us == null || us.stats == null ? VOL1 : VolOf(us.stats.id); }
    static readonly Dictionary<string, bool> volFile = new Dictionary<string, bool>();
    static bool VolMode(string vol, string file)
    {
        string k = vol + "/" + file; bool b;
        if (volFile.TryGetValue(k, out b)) return b;
        try { b = System.IO.File.Exists(DPRoot + vol + "/" + file) || System.IO.File.Exists(PersonaDir + file); } catch { b = false; }
        volFile[k] = b; return b;
    }
    // v308: the Core. Features that need no Persona and no volume (matched opposition, the chronicle of deeds for every
    // warrior, melee variety for every warrior, and the fixes: room at deployment, the AI watchdog, the interrupt guard)
    // keep their switches in DramatisPersonae/Core/, written by whichever installer sets them, so they work with every
    // Persona switched off and can later ship as their own download.
    public static string CoreDir { get { return DPRoot + "Core/"; } }
    // v309: the player turned the whole Core off (only offered with no Personae in play): no options, no fixes
    static bool CoreOff() { string k = "Core/core_off.txt"; bool b; if (!volFile.TryGetValue(k, out b)) { try { b = System.IO.File.Exists(CoreDir + "core_off.txt"); } catch { b = false; } volFile[k] = b; } return b; }
    static bool CoreOn(string file)
    {
        if (CoreOff()) return false;
        string k = "Core/" + file; bool b;
        if (volFile.TryGetValue(k, out b)) return b;
        try { b = System.IO.File.Exists(CoreDir + file); } catch { b = false; }
        volFile[k] = b; return b;
    }
    static bool PlayerLite(string vol) { return VolMode(vol, "lite.txt"); }
    static bool PlayerOff(string vol) { return VolMode(vol, "player_off.txt"); }
    static int AIMode(string vol) { return VolMode(vol, "ai_full.txt") ? 2 : VolMode(vol, "ai_lite.txt") ? 1 : 0; }
    static bool PlayerLite() { string tt = TestTier; if (tt != null) return tt.StartsWith("lite"); return PlayerLite(VOL1); }   // v254: the test tier's texts   // texts of this volume
    // the volumes installed beside the engine: every folder of ours with a volume.txt
    public static List<string> InstalledVolumes()
    {
        List<string> l = new List<string>();
        try { foreach (string d in System.IO.Directory.GetDirectories(DPRoot)) if (System.IO.File.Exists(d + "/volume.txt")) l.Add(System.IO.Path.GetFileName(d)); } catch { }
        if (!l.Contains(VOL1)) l.Insert(0, VOL1);
        return l;
    }

    // the saves the game builds AI battle units from
    static readonly HashSet<UnitSave> aiSaves = new HashSet<UnitSave>();
    static int aiSavesMission = int.MinValue;
    // UnitController.FirstSyncInit start
    public static void PersonaSideNote(UnitSave save, PlayerTypeId type)
    {
        try
        {
            if (save == null) return;
            int m = PandoraSingleton<MissionManager>.Exists() ? PandoraSingleton<MissionManager>.Instance.GetInstanceID() : 0;
            if (m != aiSavesMission) { aiSaves.Clear(); aiSavesMission = m; }
            if (type == PlayerTypeId.AI || type == PlayerTypeId.PASSIVE_AI) aiSaves.Add(save); else aiSaves.Remove(save);
        }
        catch { }
    }
    static bool AISave(UnitSave us)
    {
        if (us == null || aiSaves.Count == 0) return false;
        try { if (!PandoraSingleton<MissionManager>.Exists() || PandoraSingleton<MissionManager>.Instance.GetInstanceID() != aiSavesMission) return false; } catch { return false; }
        return aiSaves.Contains(us);
    }
    static bool LiteForSave(UnitSave us) { int tt; bool tl; if (TestTierOverride(us, out tt, out tl)) return tl; string v = VolOf(us); return AISave(us) ? AIMode(v) == 1 : PlayerLite(v); }
    // v254 (developer test battle only): a tier picked in the F9 panel for your own Personae: auto, pf1-pf4, lite1-lite2
    static string testTier; static bool testTierRead;
    public static string TestTier
    {
        get
        {
            if (!testTierRead) { testTierRead = true; try { string f = DPRoot + "test_tier.txt"; testTier = TestBattle && System.IO.File.Exists(f) ? System.IO.File.ReadAllText(f).Trim() : null; } catch { testTier = null; } }
            return testTier;
        }
    }
    public static void SetTestTier(string t)
    {
        testTier = t == "auto" ? null : t; testTierRead = true;
        try { string f = DPRoot + "test_tier.txt"; if (testTier == null) { if (System.IO.File.Exists(f)) System.IO.File.Delete(f); } else System.IO.File.WriteAllText(f, testTier); } catch { }
        Log("TEST: Persona tier set to " + (testTier ?? "auto"));
    }
    static bool TestTierOverride(UnitSave us, out int tier, out bool lite)
    {
        tier = 0; lite = false;
        string t = TestTier;
        if (us == null || string.IsNullOrEmpty(t) || AISave(us)) return false;
        if (t.StartsWith("pf") && int.TryParse(t.Substring(2), out tier) && tier >= 1 && tier <= 4) return true;
        if (t.StartsWith("lite") && int.TryParse(t.Substring(4), out tier) && tier >= 1 && tier <= 2) { lite = true; return true; }
        tier = 0; return false;
    }
    static int TierFor(UnitSave us, int rank, bool lite) { int tt; bool tl; return TestTierOverride(us, out tt, out tl) ? tt : EffTier(rank, lite); }
    public static bool LiteFor(Unit u) { return u != null && LiteForSave(u.UnitSave); }
    // the tier a Persona of this rank stands at, in his side's mode
    static int EffTier(int rank, bool lite) { int t = RankTier(rank); return lite ? (t >= 3 ? 2 : 1) : t; }

    // Lite texts: the same tier texts, with the Lite steps (a second tier at level 7, no third or fourth) and common limits
    static readonly Regex LITE_SECOND = new Regex(@"(a second blade wakes at level <color=#ffcc5fff>)4(</color>)");
    static readonly Regex LITE_THIRD = new Regex(@";? ?the third blade wakes at level <color=#ffcc5fff>\d+</color>");
    static readonly Regex LITE_MAX = new Regex(@" \(maximum \d+\)");
    static string LiteText(string s)
    {
        if (s == null || !PlayerLite()) return s;
        if (s.IndexOf("blade wakes", StringComparison.Ordinal) >= 0) { s = LITE_SECOND.Replace(s, "${1}7$2"); s = LITE_THIRD.Replace(s, ""); }
        if (s.IndexOf("(maximum", StringComparison.Ordinal) >= 0) s = LITE_MAX.Replace(s, "");
        return s;
    }

    static string ModeName(int m) { return m == 2 ? "Power Fantasy" : m == 1 ? "Lite" : "Off"; }
    public static string ModeLine()
    {
        // v246: one part per installed volume (each set by its own installer)
        List<string> parts = new List<string>();
        foreach (string v in InstalledVolumes())
            parts.Add((v == VOL1 ? "" : v + " - ") + "Player Personae: " + ModeName(PlayerOff(v) ? 0 : PlayerLite(v) ? 1 : 2) + "   |   AI Personae: " + ModeName(AIMode(v))
                      + (v == VOL1 ? "   |   Opposition: " + (OppMatched() ? "Matched" : "Vanilla") : ""));   // v296: the opposition setting shown too
        return string.Join("   ||   ", parts.ToArray());
    }

    // ---- main menu badge (MainMenuStartView.StateEnter end): two small lines just above the game's version label
    static GameObject badge;
    static int badgeLogs;
    public static void PersonaMenuBadge(MainMenuStartView v)
    {
        try { TestEnsure(); } catch { }   // v253
        try { TestSaveAtMenu(); } catch { }   // v257
        try
        {
            if (v == null || v.versionLabel == null || HasFile(PersonaDir + "disable_menu_badge.txt")) return;
            if (badge != null) { badge.SetActive(true); return; }
            Text src = v.versionLabel;
            GameObject go = (GameObject)UnityEngine.Object.Instantiate(src.gameObject);
            go.transform.SetParent(src.transform.parent, false);
            go.name = "DramatisPersonaeBadge";
            LayoutElement le = go.GetComponent<LayoutElement>(); if (le == null) le = go.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            RectTransform rs = src.GetComponent<RectTransform>(), rt = go.GetComponent<RectTransform>();
            Text t = go.GetComponent<Text>();
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.alignment = src.alignment;
            float h = Mathf.Max(rs.rect.height, src.fontSize * 1.3f);
            rt.anchorMin = rs.anchorMin; rt.anchorMax = rs.anchorMax; rt.pivot = rs.pivot;
            rt.sizeDelta = rs.sizeDelta;
            // above the label when it sits in the lower half of the screen, below it otherwise
            Canvas cv = src.canvas; Camera cam = cv != null && cv.renderMode != RenderMode.ScreenSpaceOverlay ? cv.worldCamera : null;
            bool low = RectTransformUtility.WorldToScreenPoint(cam, rs.position).y < Screen.height * 0.5f;
            rt.anchoredPosition = rs.anchoredPosition + new Vector2(0f, (low ? 1f : -1f) * h * 2.1f);
            t.text = "<color=#ffd700ff>" + MOD_TITLE + " - " + MOD_VOLUME + "</color>  <color=#a0a0a0ff>v" + MOD_LABEL + (HasFile(PersonaDir + "dev.txt") ? " <color=#78e65aff>DEV</color>" : "") + "</color>\n<color=#e0d0a0ff>" + ModeLine() + "</color>";
            badge = go;
            if (badgeLogs++ < 3) Log("menu badge: v" + MOD_LABEL + " (build " + MOD_VERSION + ")" + (HasFile(PersonaDir + "dev.txt") ? " DEV" : "") + "   |   " + ModeLine());
        }
        catch (Exception e) { if (badgeLogs++ < 3) Log("menu badge failed: " + e.Message); }
    }

    // Chest.AddItem start: a Persona's gold item never lands in a chest (a fallen Lite Persona takes his with him)
    public static bool PersonaChestRefuse(ItemId id)
    {
        try { if (PersonaItem((int)id)) { Log("persona gold item kept out of the chest: " + id); return true; } } catch { }
        return false;
    }
}
