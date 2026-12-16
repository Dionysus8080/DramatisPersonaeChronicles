// v301: the other side of the chronicle - ordinary heroes who meet a Persona and live to tell of it.
//  Any warrior of the player's warband who is not a Persona (leader, heroes, henchmen, monsters) and who, in a battle,
//  fought a Persona (traded blows, shots or spells with him) and is still alive after the injury rolls gets a line
//  in his History tab, one per Persona met (at most CODE chron_vet_per_battle a battle, the greatest deed first):
//    CHR_V_FELLED  he took the Persona out of action ("the unthinkable")
//    CHR_V_SCAR    the Persona took HIM out of action and he lived; also listed in his Injuries tab as a mark,
//                  naming the injury he carried away (or that he walked away whole)
//    CHR_V_STOOD   he fought the Persona and was still standing at the end
//  The texts are each Persona's own (chr_vfelled_<key>_<n>, chr_vscar_<key>_<n>, chr_vmark_<key>_<n>,
//  chr_vstood_<key>_<n>, chr_vmark_title_<key>), found by the Persona's key in PERSONAE, so a new Persona picks them
//  up by its key alone; a default set stands in, and tools/insurancecheck.py stops the build if a Persona lacks its own.
// Storage as for the Personae: the unit's own history (date, event, int) with ids the game does not know; the game's
// History tab skips them, so a save stays clean if the mod is removed.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    const int CHR_V_FELLED = 208, CHR_V_SCAR = 209, CHR_V_STOOD = 210;
    const int VS_FOUGHT = 1, VS_DOWNED_BY = 2, VS_FELLED = 3;

    class VetBattle
    {
        public readonly Dictionary<int, int> state = new Dictionary<int, int>();   // persona class -> best VS_*
        public readonly Dictionary<int, int> cause = new Dictionary<int, int>();   // persona class -> cause of the deed / of his fall
        public readonly Dictionary<int, int> wb = new Dictionary<int, int>();      // persona class -> its warband
    }
    static readonly Dictionary<string, VetBattle> vet = new Dictionary<string, VetBattle>();
    static int vetLogs;

    static string VKey(Unit u) { return u.Name + "|" + (int)u.Id + "|" + (int)u.WarbandId; }
    static bool VetHero(UnitController uc)
    {
        try
        {
            // v301: every warrior of yours who is not a Persona - henchmen too (each has his own History and Injuries)
            return uc != null && uc.unit != null && uc.IsPlayed() && !IsPersona(uc.unit);
        }
        catch { return false; }
    }
    static bool EnemyPersona(UnitController uc)
    {
        try { return uc != null && uc.unit != null && IsPersona(uc.unit) && !uc.IsPlayed(); } catch { return false; }
    }
    static void VetMark(UnitController hero, UnitController persona, int st, int cause)
    {
        VetBattle b;
        string k = VKey(hero.unit);
        if (!vet.TryGetValue(k, out b)) { b = new VetBattle(); vet[k] = b; }
        int p = (int)persona.unit.Id, old;
        b.state.TryGetValue(p, out old);
        b.wb[p] = (int)persona.unit.WarbandId;
        if (st > old)
        {
            b.state[p] = st; b.cause[p] = cause;
            if (st >= VS_DOWNED_BY && vetLogs++ < 12) Log("chronicle (vet): " + hero.unit.Name + (st == VS_FELLED ? " felled " : " downed by ") + persona.unit.Name + " (" + CAUSE_KEY[cause] + ")");
        }
    }

    // from ChronDamage (every wound) and ChronRoll (every hit roll): who fought whom
    static void VetEngage(UnitController a, UnitController b, int cause)
    {
        try
        {
            if (VetHero(a) && EnemyPersona(b)) VetMark(a, b, VS_FOUGHT, cause);
            else if (VetHero(b) && EnemyPersona(a)) VetMark(b, a, VS_FOUGHT, cause);
        }
        catch { }
    }
    static void VetDown(UnitController victim, UnitController killer)
    {
        try
        {
            if (victim == null || killer == null || victim == killer) return;
            int cause = CauseOf(killer);
            if (EnemyPersona(victim) && VetHero(killer))
            {
                VetBattle vb; int old = 0;
                if (vet.TryGetValue(VKey(killer.unit), out vb)) vb.state.TryGetValue((int)victim.unit.Id, out old);
                if (old == VS_FELLED) return;                  // already told
                VetMark(killer, victim, VS_FELLED, cause);
                CLog(CN(killer.unit) + " has done the unthinkable: " + CN(victim.unit) + " is down!", killer, victim);
                TestSeen("vet_felled");
            }
            else if (VetHero(victim) && EnemyPersona(killer)) VetMark(victim, killer, VS_DOWNED_BY, cause);
        }
        catch { }
    }

    // Progressor.CalculateInjuries end (alive = the game's verdict after the injury rolls)
    public static bool VetCommit(bool alive, int date, Unit u, MissionEndUnitSave endUnit)
    {
        try
        {
            DeedCommit(alive, date, u, endUnit);   // v308: the deeds of every warrior (Core)
            if (!alive || u == null || endUnit == null || u.Logger == null || IsPersona(u)) return alive;
            VetBattle b;
            string k = VKey(u);
            if (!vet.TryGetValue(k, out b)) return alive;
            vet.Remove(k);                                   // written once
            // the worst injury he carries away from it (none = walked away whole)
            int inj = 0;
            for (int i = 0; i < endUnit.injuries.Count; i++)
                if (endUnit.injuries[i] != null && BadInjury(endUnit.injuries[i].Id)) { inj = (int)endUnit.injuries[i].Id; break; }
            if (inj == 0 && OpenWounded(endUnit)) inj = SCAR_OPEN_WOUND;
            List<Cand> c = new List<Cand>();
            foreach (KeyValuePair<int, int> s in b.state)
            {
                int p = s.Key, cause; b.cause.TryGetValue(p, out cause);
                int w; b.wb.TryGetValue(p, out w);
                if (s.Value == VS_FELLED) c.Add(new Cand { evt = CHR_V_FELLED, data = Pack(0, p, cause, 0, w, 0), prio = 90 });
                else if (s.Value == VS_DOWNED_BY) c.Add(new Cand { evt = CHR_V_SCAR, data = Pack(inj > 0 ? 1 : 0, p, cause, inj, w, 0), prio = 70 });
                else c.Add(new Cand { evt = CHR_V_STOOD, data = Pack(0, p, cause, 0, w, 0), prio = 40 });
            }
            c.Sort((x, y) => y.prio.CompareTo(x.prio));
            int put = 0, per = CODE["chron_vet_per_battle"].lo;
            foreach (Cand x in c)
            {
                if (put >= per) break;
                u.Logger.AddHistory(date, (EventLogger.LogEvent)x.evt, x.data);
                put++;
                Log("chronicle (vet): " + u.Name + " history " + x.evt + " vs persona " + PFoe(x.data));
                TestSeen(x.evt == CHR_V_FELLED ? "vet_hist_felled" : x.evt == CHR_V_SCAR ? "vet_hist_scar" : "vet_hist_stood");
            }
        }
        catch (Exception e) { Log("chronicle (vet) commit: " + e.Message); }
        return alive;
    }

    // ---------------------------------------------------------------------------------------------------------
    // texts: the Persona's own key, from the class id stored with the entry
    static string VetKey(int persona) { PersonaDef p; return PERSONAE.TryGetValue(persona, out p) ? p.key : "default"; }
    static bool IsVetEvent(int e) { return e >= CHR_V_FELLED && e <= CHR_V_STOOD; }
    static string VetLine(Tuple<int, EventLogger.LogEvent, int> h)
    {
        int e = (int)h.Item2, d = h.Item3, seed = h.Item1 * 31 + d;
        string pk = VetKey(PFoe(d));
        switch (e)
        {
            case CHR_V_FELLED: return ChronText("vfelled", pk, seed);
            case CHR_V_STOOD: return ChronText("vstood", pk, seed);
            case CHR_V_SCAR: return ChronText("vscar", pk, seed);
        }
        return null;
    }
    static string VetMarkTitle(int persona)
    {
        LocalizationManager loc = PandoraSingleton<LocalizationManager>.Instance;
        string k = "chr_vmark_title_" + VetKey(persona);
        return loc.HasStringId(k) ? loc.GetStringById(k) : loc.GetStringById("chr_vmark_title_default");
    }
    static string VetMarkBody(Tuple<int, EventLogger.LogEvent, int> h)
    {
        int d = h.Item3;
        LocalizationManager loc = PandoraSingleton<LocalizationManager>.Instance;
        string pk = VetKey(PFoe(d));
        string body = ChronText("vmark", pk, h.Item1 * 31 + d) ?? "";
        string tail = PInjury(d) > 0 ? loc.GetStringById("chr_vmark_injury", ScarName(loc, d)) : loc.GetStringById("chr_vmark_whole");
        return ChronDate(h.Item1) + body + " " + tail;
    }

    // the vanilla hero's tabs (from ChronTab): Injuries lists his marks after the game's own entries; History gets our lines
    static void VetTab(UnitDescriptionModule m, Unit u, UnitDescriptionModuleTab tab)
    {
        List<Tuple<int, EventLogger.LogEvent, int>> hist = u.UnitSave.stats.history;
        bool any = false;
        foreach (Tuple<int, EventLogger.LogEvent, int> h in hist) if (IsVetEvent((int)h.Item2) || IsDeedEvent((int)h.Item2)) { any = true; break; }
        if (!any) return;
        LocalizationManager loc = PandoraSingleton<LocalizationManager>.Instance;
        int today = PandoraSingleton<HideoutManager>.Exists() ? PandoraSingleton<HideoutManager>.Instance.Date.CurrentDate : int.MaxValue;
        ScrollGroup list = m.listGroupInjuryHistory;
        if (tab == UnitDescriptionModuleTab.INJURIES_AND_MUTATIONS)
        {
            // rebuild as the game does (mutations, injuries but light wounds), then the marks; "no injury" only if nothing at all
            list.Setup(m.mutationItem, hideBarIfEmpty: true);
            list.ClearList();
            for (int i = 0; i < u.Mutations.Count; i++) list.AddToList(null, null).GetComponent<InjuryMutationItem>().Set(u.Mutations[i]);
            for (int i = 0; i < u.Injuries.Count; i++)
                if (u.Injuries[i].Data.Id != InjuryId.LIGHT_WOUND) list.AddToList(null, null).GetComponent<InjuryMutationItem>().Set(u.Injuries[i]);
            int marks = 0;
            for (int i = hist.Count - 1; i >= 0; i--)
            {
                if ((int)hist[i].Item2 != CHR_V_SCAR || hist[i].Item1 > today) continue;
                list.AddToList(null, null).GetComponent<InjuryMutationItem>().Set(VetMarkTitle(PFoe(hist[i].Item3)), VetMarkBody(hist[i]), "-");
                marks++;
            }
            if (list.items.Count == 0)
                list.AddToList(null, null).GetComponent<InjuryMutationItem>().Set(loc.GetStringById("injury_name_no_injury"), loc.GetStringById("injury_desc_no_injury"));
            list.RealignList(true, 0, force: true);
            if (chronTabLogs++ < 8) Log("chronicle (vet): " + u.Name + " injuries tab, " + marks + " marks");
            if (marks > 0) TestSeen("vet_tab_mark");
            return;
        }
        if (tab != UnitDescriptionModuleTab.HISTORY) return;
        int added = ChronHistoryList(m, u, hist, loc, today);
        if (chronTabLogs++ < 8) Log("chronicle (vet): " + u.Name + " history tab, " + added + " lines");
        if (added > 0) TestSeen("vet_tab_history");
    }
}
