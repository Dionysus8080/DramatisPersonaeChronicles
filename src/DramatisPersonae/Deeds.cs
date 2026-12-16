// v308: the chronicle of deeds (Core: DramatisPersonae/Core/chronicle_deeds.txt, an installer option, on by default).
// Every warrior of the player's warband who is not a Persona (leader, heroes, henchmen, monsters) gets History lines
// for what the game's own History never records. Per battle, after the injury rolls, at most CODE chron_deeds_per_battle
// lines, the greatest first:
//   D_LEADER   took the enemy warband's leader out of action                      (names the foe's kind)
//   D_BEAST    brought down a monster or a towering brute (impressive or monster)  (names the foe's kind)
//   D_GIANT    took out a foe of much higher rank (CODE chron_deed_rank_gap ranks or more above him)
//   D_HAUL     took CODE chron_deed_haul or more enemies out of action in one battle
//   D_CHEAT    was taken out of action and came back without a lasting injury (the game says nothing of it)
//   D_COMEBACK took a foe out of action with a serious injury of an earlier fight still on him (once per injury)
// Persona encounters (VetChronicle.cs) stay their own kind of deed beside these. Storage as for the rest of the
// chronicle: the unit's own history with ids the game does not know (its History tab skips them; a save stays clean).
// Texts: chr_d<kind>_default_<n> (core_en.txt), {0} = the foe's kind where there is one.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    const int CHR_D_LEADER = 211, CHR_D_BEAST = 212, CHR_D_GIANT = 213, CHR_D_HAUL = 214, CHR_D_CHEAT = 215, CHR_D_COMEBACK = 216;
    static readonly string[] DEED_KIND = { "dleader", "dbeast", "dgiant", "dhaul", "dcheat", "dcomeback" };

    class DeedBattle
    {
        public int downs, downCause;
        public int leaderFoe = -1, leaderCause, beastFoe = -1, beastCause, giantFoe = -1, giantGap, giantCause;
        public bool fell;
    }
    static readonly Dictionary<string, DeedBattle> deeds = new Dictionary<string, DeedBattle>();
    static int deedLogs;

    static bool DeedsOn() { return CoreOn("chronicle_deeds.txt") && !HasFile(PersonaDir + "disable_chronicle.txt"); }
    static bool DeedHero(UnitController uc)
    {
        try { return uc != null && uc.unit != null && uc.IsPlayed() && !IsPersona(uc.unit); } catch { return false; }
    }
    static DeedBattle DB(Unit u)
    {
        DeedBattle b; string k = VKey(u);
        if (!deeds.TryGetValue(k, out b)) { b = new DeedBattle(); deeds[k] = b; }
        return b;
    }
    // a lasting injury, as the game's own History counts one (a light wound, full recovery, near death or amnesia is not)
    static bool DeedSerious(InjuryId id) { return id != InjuryId.LIGHT_WOUND && id != InjuryId.FULL_RECOVERY && id != InjuryId.NEAR_DEATH && id != InjuryId.AMNESIA; }
    static bool IsDeedEvent(int e) { return e >= CHR_D_LEADER && e <= CHR_D_COMEBACK; }

    // from ChronDamage: a unit's wounds have just run out (before the game marks him out of action)
    static void DeedDown(UnitController victim, UnitController killer)
    {
        try
        {
            if (!DeedsOn() || victim == null || victim.unit == null) return;
            if (DeedHero(victim)) DB(victim.unit).fell = true;
            if (killer == null || killer == victim || !DeedHero(killer)) return;
            bool enemy; try { enemy = !victim.IsPlayed(); } catch { enemy = false; }
            if (!enemy || IsPersona(victim.unit)) return;                   // a fallen Persona is the vet chronicle's
            Unit v = victim.unit, k = killer.unit;
            DeedBattle b = DB(k);
            int cause = CauseOf(killer), foe = (int)v.Id;
            b.downs++; b.downCause = cause;
            UnitTypeId t = v.GetUnitTypeId();
            if (t == UnitTypeId.LEADER && b.leaderFoe < 0) { b.leaderFoe = foe; b.leaderCause = cause; }
            else if ((t == UnitTypeId.IMPRESSIVE || t == UnitTypeId.MONSTER) && b.beastFoe < 0) { b.beastFoe = foe; b.beastCause = cause; }
            int gap = v.Rank - k.Rank;
            if (gap >= CODE["chron_deed_rank_gap"].lo && gap > b.giantGap) { b.giantFoe = foe; b.giantGap = gap; b.giantCause = cause; }
            if (deedLogs++ < 16) Log("chronicle (deeds): " + k.Name + " took " + v.Name + " out of action (" + t + ", rank " + v.Rank + " vs " + k.Rank + ")");
        }
        catch { }
    }

    // from VetCommit (Progressor.CalculateInjuries end), for every unit of the player's warband
    static void DeedCommit(bool alive, int date, Unit u, MissionEndUnitSave endUnit)
    {
        try
        {
            if (!alive || u == null || endUnit == null || u.Logger == null || IsPersona(u) || !DeedsOn()) return;
            DeedBattle b; string key = VKey(u);
            if (!deeds.TryGetValue(key, out b)) return;
            deeds.Remove(key);                                               // written once
            List<Cand> c = new List<Cand>();
            if (b.leaderFoe >= 0) c.Add(new Cand { evt = CHR_D_LEADER, data = Pack(0, b.leaderFoe, b.leaderCause, 0, 0, 0), prio = 90 });
            if (b.beastFoe >= 0) c.Add(new Cand { evt = CHR_D_BEAST, data = Pack(0, b.beastFoe, b.beastCause, 0, 0, 0), prio = 85 });
            if (b.giantFoe >= 0) c.Add(new Cand { evt = CHR_D_GIANT, data = Pack(0, b.giantFoe, b.giantCause, 0, 0, b.giantGap), prio = 75 });
            if (b.downs >= CODE["chron_deed_haul"].lo) c.Add(new Cand { evt = CHR_D_HAUL, data = Pack(0, 0, b.downCause, 0, 0, b.downs), prio = 70 + b.downs });
            if (b.fell)
            {
                bool hurt = OpenWounded(endUnit);
                for (int i = 0; i < endUnit.injuries.Count && !hurt; i++) if (endUnit.injuries[i] != null && DeedSerious(endUnit.injuries[i].Id)) hurt = true;
                if (!hurt) c.Add(new Cand { evt = CHR_D_CHEAT, data = Pack(0, 0, 0, 0, 0, 0), prio = 60 });
            }
            if (b.downs > 0)
            {   // the latest serious injury from an earlier day, not yet answered by a comeback line
                int injDate = -1, injId = 0, lastBack = -1;
                foreach (Tuple<int, EventLogger.LogEvent, int> h in u.UnitSave.stats.history)
                {
                    if (h.Item2 == EventLogger.LogEvent.INJURY && h.Item1 < date && DeedSerious((InjuryId)h.Item3) && h.Item1 >= injDate) { injDate = h.Item1; injId = h.Item3; }
                    if ((int)h.Item2 == CHR_D_COMEBACK && h.Item1 > lastBack) lastBack = h.Item1;
                }
                if (injDate >= 0 && injDate > lastBack && injId < 64) c.Add(new Cand { evt = CHR_D_COMEBACK, data = Pack(0, 0, b.downCause, injId, 0, 0), prio = 65 });
            }
            c.Sort((x, y) => y.prio.CompareTo(x.prio));
            int put = 0, per = CODE["chron_deeds_per_battle"].lo;
            foreach (Cand x in c)
            {
                if (put >= per) break;
                u.Logger.AddHistory(date, (EventLogger.LogEvent)x.evt, x.data);
                put++;
                Log("chronicle (deeds): " + u.Name + " history " + DEED_KIND[x.evt - CHR_D_LEADER]);
                TestSeen("deed_" + DEED_KIND[x.evt - CHR_D_LEADER]);
            }
        }
        catch (Exception e) { Log("chronicle (deeds) commit: " + e.Message); }
    }

    static string DeedLine(Tuple<int, EventLogger.LogEvent, int> h)
    {
        int e = (int)h.Item2, d = h.Item3, seed = h.Item1 * 31 + d;
        if (!IsDeedEvent(e)) return null;
        string kind = DEED_KIND[e - CHR_D_LEADER];
        LocalizationManager loc = PandoraSingleton<LocalizationManager>.Instance;
        switch (e)
        {
            case CHR_D_LEADER: case CHR_D_BEAST: case CHR_D_GIANT:
                return ChronText(kind, "default", seed, FoeKind(loc, PFoe(d)));
            case CHR_D_HAUL:
                return ChronText(kind, "default", seed, PN(d).ToString());
            case CHR_D_COMEBACK:
                return ChronText(kind, "default", seed, loc.GetStringById("injury_name_" + (InjuryId)PInjury(d)));
        }
        return ChronText(kind, "default", seed);
    }
    // the foe's kind as the game names it ("Ogre Mercenary", "Rat Ogre", ...)
    static string FoeKind(LocalizationManager loc, int id)
    {
        try { string s = loc.BuildStringAndLocalize("unit_name_", ((UnitId)id).ToString()); if (!string.IsNullOrEmpty(s) && !s.StartsWith("unit_name_")) return s; } catch { }
        return loc.GetStringById("chr_dfoe_default");
    }
}
