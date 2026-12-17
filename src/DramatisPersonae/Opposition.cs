// v294: matched opposition (installer option, DramatisPersonae/Core/opposition_matched.txt since v308; off by default).
// The game builds an AI warband to a rating (yours, plus the mission's difficulty) but can only spend it on as many
// units as you field, up to the ranks and gear its warband rank allows. A Persona warband rates far past that, so most
// of the rating went unspent. With matched opposition the warband is first built as the game builds it; if it falls
// short of its rating by more than OPP_SLACK, it is built again with more warriors (henchmen and the odd hero, the
// game's own picks), as many as its own average unit is worth, up to OPP_MAX_UNITS in all. Every extra warrior gets a
// spawn point (SpawnRoom.cs). The combat log names the gap at the first turn. Stage two (later): a second allied
// warband for what one warband cannot hold.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    public const int OPP_MAX_UNITS = 16;
    const float OPP_SLACK = 0.15f;   // a shortfall below 15% of the rating is the game's ordinary spread: left alone
    static bool oppBusy; static float oppBusySince;
    static readonly List<string> oppLines = new List<string>(); static int oppLineMission = int.MinValue;
    static bool OppMatched() { return CoreOn("opposition_matched.txt") || VolMode(VOL1, "opposition_matched.txt"); }   // v308: a Core option (the Skaven folder: older installs)

    // Mission.GetProcWarband stub start: our coroutine in its place, or null to let the game's run
    public static IEnumerator OppProcWarband(int rating, int warRank, int warUnitsCount, bool impressive, WarbandData warData, int heroesCount,
        int highestUnitRank, Action<WarbandSave> callback, bool usesImprovedRoster, int leadersCount)
    {
        try
        {
            if (oppBusy && Time.realtimeSinceStartup - oppBusySince > 120f) { oppBusy = false; Log("opposition: an earlier build never finished, matched opposition free again"); }
            if (oppBusy || warData == null) return null;
        }
        catch { return null; }
        List<int> legends = PersonaAIDraw(warData.Id, warRank);
        if (!OppMatched() && legends.Count == 0) return null;
        return OppRun(rating, warRank, warUnitsCount, impressive, warData, heroesCount, highestUnitRank, callback, usesImprovedRoster, leadersCount, legends);
    }

    static int OppRating(WarbandSave s)
    {
        try { return s == null ? 0 : new WarbandMenuController(s).Warband.GetRating(); }
        catch (Exception e) { Debug.LogError("[Personae] opposition rating: " + e); return 0; }
    }

    static IEnumerator OppRun(int rating, int warRank, int units, bool impressive, WarbandData warData, int heroes,
        int highest, Action<WarbandSave> callback, bool improved, int leaders, List<int> legends)
    {
        bool matched = OppMatched();
        List<string> legendNames = new List<string>();
        oppBusy = true; oppBusySince = Time.realtimeSinceStartup;
        WarbandSave first = null, best = null;
        GameManager gm = PandoraSingleton<GameManager>.Instance;
        yield return gm.StartCoroutine(Mission.GetProcWarband(rating, warRank, units, impressive, warData, heroes, highest, s => first = s, improved, leaders));
        best = first;
        int n1 = first != null && first.units != null ? first.units.Count : units;
        int rv1 = OppRating(first);                                   // the game's own units
        PersonaAIAdd(first, legends, legendNames);                     // v294: the legends come on top, never in a slot of theirs
        int r1 = legends.Count > 0 ? OppRating(first) : rv1, extra = 0, r2 = r1;
        bool retry = matched && first != null && rv1 > 0 && r1 < rating * (1f - OPP_SLACK) && n1 < OPP_MAX_UNITS;
        if (retry)
        {
            float per = (float)rv1 / Math.Max(1, n1);
            int want = Mathf.Clamp(Mathf.CeilToInt((rating - r1) / Math.Max(1f, per)), 1, OPP_MAX_UNITS - n1);
            WarbandSave second = null;
            yield return gm.StartCoroutine(Mission.GetProcWarband(rating, warRank, n1 + want, impressive, warData, heroes, highest, s => second = s, improved, leaders));
            int n2 = second != null && second.units != null ? second.units.Count : 0;
            List<string> names2 = new List<string>();
            if (n2 > n1) PersonaAIAdd(second, legends, names2);
            int rs = OppRating(second);
            if (n2 > n1 && rs > r1) { best = second; r2 = rs; extra = n2 - n1; legendNames = names2; }
        }
        oppBusy = false;
        Log("opposition: rating " + rating + ", the game's warband " + n1 + " units rated " + rv1 + (legends.Count > 0 ? ", with " + legends.Count + " Persona(e) " + r1 : "") + (retry ? "; matched: " + (n1 + extra) + " units rated " + r2 + " (" + extra + " more, cap " + OPP_MAX_UNITS + ")" : matched ? " (close enough, kept)" : ""));
        try
        {
            oppLines.Clear();
            if (legendNames.Count > 0) oppLines.Add("Legends walk with your foes tonight: " + string.Join(", ", legendNames.ToArray()) + ".");
            if (extra > 0)
            {
                oppLines.Add("Word of your Personae has spread through the City: your foes have hired " + extra + " more blades and take the field " + (n1 + extra) + " strong.");
                TestSeen("opp_matched");
            }
            oppLineMission = -1;
        }
        catch { }
        if (callback != null) callback(best);
    }

    // turn start (FilthRegen hook): the line once, at the first turn of the battle the warband was built for
    static void OppBattleLine()
    {
        if (oppLines.Count == 0) return;
        try
        {
            if (!PandoraSingleton<MissionManager>.Exists()) return;
            int m = PandoraSingleton<MissionManager>.Instance.GetInstanceID();
            if (oppLineMission == m) return;
            if (oppLineMission != -1) { oppLines.Clear(); return; }   // a later battle: the lines belonged to an earlier one
            oppLineMission = m;
            foreach (string l in oppLines) CLog(l, new UnitController[0]);
        }
        catch { }
    }

    // v374 (developer edition): the AI Personae draw run 20000 times off the battlefield with the live odds, so its
    // rarity and bonds can be checked from the log without fighting dozens of battles
    public static void PersonaAISim()
    {
        try
        {
            System.Random rnd = new System.Random(1234);
            List<int> all = new List<int>(PERSONAE.Keys);
            int none = 0, some = 0, whole = 0, thq = 0, bothTB = 0; const int N = 20000;
            for (int n = 0; n < N; n++)
            {
                List<int> elig = new List<int>(all); List<int> got = new List<int>();
                for (int i = elig.Count - 1; i > 0; i--) { int j = rnd.Next(0, i + 1); int t = elig[i]; elig[i] = elig[j]; elig[j] = t; }
                foreach (int cls in elig)
                {
                    if (got.Contains(cls)) continue;
                    int odds = got.Count == 0 ? AI_PERSONA_FIRST : AI_PERSONA_MORE;
                    if (rnd.Next(0, 100) >= odds) break;
                    got.Add(cls);
                    int[] friends;
                    if (PERSONA_BONDS.TryGetValue(cls, out friends))
                        foreach (int f in friends) if (!got.Contains(f) && elig.Contains(f) && rnd.Next(0, 100) < AI_BOND_CHANCE) got.Add(f);
                }
                if (got.Count == 0) none++; else some++;
                if (got.Count == all.Count) whole++;
                bool t1 = got.Contains(151), b1 = got.Contains(152);
                if (t1 || b1) { thq++; if (t1 && b1) bothTB++; }
            }
            Log("persona AI sim (" + N + " rank 5+ warbands, nobody owned): " + (100f * none / N).ToString("0.0") + "% bring none (about 6 in 7 wanted), "
                + (100f * some / N).ToString("0.0") + "% bring some, 1 in " + (whole > 0 ? (N / whole).ToString() : "never") + " the whole gang (about 1 in 35 wanted); "
                + "when Thanquol or Boneripper comes, both come " + (thq > 0 ? (100f * bothTB / thq).ToString("0") : "0") + "% of the time");
            float pn = (float)none / N;
            if (pn > 0.80f && pn < 0.90f && whole > 0) TestSeen("ai_persona_rare");
            if (thq > 0 && (float)bothTB / thq > 0.6f) TestSeen("ai_persona_bond");
        }
        catch (Exception e) { Log("persona AI sim failed: " + e.Message); }
    }

    // ---- v294: AI Personae come on top of the warband the game built (see Persona.cs AI_PERSONA_FIRST)
    static List<int> PersonaAIDraw(WarbandId wid, int warRank)
    {
        List<int> got = new List<int>();
        try
        {
            if (System.IO.File.Exists(PersonaDir + TEST_ENEMY_FILE) || warRank < PERSONA_WARBAND_RANK) return got;
            HashSet<int> owned = new HashSet<int>();
            HideoutManager hm = PandoraSingleton<HideoutManager>.Instance;
            if (hm != null && hm.WarbandCtrlr != null && hm.WarbandCtrlr.Warband != null)
                foreach (Unit o in hm.WarbandCtrlr.Warband.Units) if (o != null) owned.Add((int)o.Id);
            List<int> elig = new List<int>();
            foreach (int cls in PERSONAE.Keys)
            {
                if (owned.Contains(cls) || AIMode(VolOf(cls)) == 0) continue;
                UnitData d = PandoraSingleton<DataFactory>.Instance.InitData<UnitData>(cls);
                if (d != null && d.WarbandId == wid) elig.Add(cls);
            }
            if (elig.Count == 0) return got;
            Tyche ty = PandoraSingleton<GameManager>.Instance.LocalTyche;
            for (int i = elig.Count - 1; i > 0; i--) { int j = ty.Rand(0, i + 1); int t = elig[i]; elig[i] = elig[j]; elig[j] = t; }
            string rolls = "";
            foreach (int cls in elig)
            {
                if (got.Contains(cls)) continue;
                int odds = got.Count == 0 ? AI_PERSONA_FIRST : AI_PERSONA_MORE, roll = ty.Rand(0, 100);
                rolls += (rolls.Length > 0 ? ", " : "") + PERSONAE[cls].key + " " + roll + " vs " + odds;
                if (roll >= odds) break;
                got.Add(cls);
                int[] friends;
                if (PERSONA_BONDS.TryGetValue(cls, out friends))
                    foreach (int f in friends)
                    {
                        if (got.Contains(f) || !elig.Contains(f)) continue;
                        int br = ty.Rand(0, 100);
                        rolls += ", bond " + PERSONAE[f].key + " " + br + " vs " + AI_BOND_CHANCE;
                        if (br < AI_BOND_CHANCE) { got.Add(f); TestSeen("ai_persona_bond"); }
                    }
            }
            Log("persona AI: " + elig.Count + " Personae may come to this " + wid + " warband; rolls " + rolls + ": " + got.Count + " come");
            if (got.Count > 0) TestSeen("ai_persona_rare");
        }
        catch (Exception e) { Debug.LogError("[Personae] persona AI draw failed: " + e); got.Clear(); }
        return got;
    }

    static void PersonaAIAdd(WarbandSave save, List<int> legends, List<string> names)
    {
        if (save == null || save.units == null || legends.Count == 0) return;
        try
        {
            DataFactory df = PandoraSingleton<DataFactory>.Instance;
            int rank = 0;
            foreach (UnitSave us in save.units) { try { rank = Math.Max(rank, df.InitData<UnitRankData>((int)us.rankId).Rank); } catch { } }
            List<AttributeData> attrs = df.InitData<AttributeData>();
            Tyche ty = PandoraSingleton<GameManager>.Instance.LocalTyche;
            aiGenUntil = Time.realtimeSinceStartup + 60f; aiPicked.Clear(); aiPersonaSlots = 99;
            foreach (int cls in legends)
            {
                Unit u = new Unit(new UnitSave((UnitId)cls));
                int wp = 0;   // the generator's own kit, as for any unit it draws (his gold items then take their slots)
                try { CombatStyleId ex = UnitFactory.AddCombatStyleSet(ty, ref wp, u, UnitSlotId.SET1_MAINHAND); UnitFactory.AddCombatStyleSet(ty, ref wp, u, UnitSlotId.SET2_MAINHAND, ex); } catch (Exception e) { Log("persona AI: weapons for " + PERSONAE[cls].key + " failed: " + e.Message); }
                try { UnitFactory.AddArmorStyleSet(ty, ref wp, u); } catch { }
                UnitRating ur = new UnitRating { unit = u, rating = u.GetRating() };
                ur.skillsData = UnitFactory.GetLearnableSkills(u); ur.UpdateMaxAttributes(); ur.UpdateBaseAttributes();
                int pool = 0;
                Mission.AdvanceUnit(ty, ur, rank, attrs, int.MaxValue, ref pool, true);
                save.units.Add(u.UnitSave);
                names.Add(u.Name);
                Log("persona AI: " + PERSONAE[cls].key + " joins the enemy at rank " + u.Rank + " (the warband's best: " + rank + ")");
            }
        }
        catch (Exception e) { Debug.LogError("[Personae] persona AI add failed: " + e); }
    }
}
