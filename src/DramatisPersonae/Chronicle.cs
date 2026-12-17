// v198: the Personae's chronicle.
//  - Scars: a Persona taken out of action still rolls an injury and walks away whole (PersonaInjury.cs). The roll is
//    now kept: the Injuries tab lists every injury he shrugged off, with a line on how it happened (who or what put
//    him down: blade, shot, spell, the Deathmaster's stab or plain mischance).
//  - Highlights: rare deeds go in the History tab: big takedowns, Shadow Stab moments, exceptional luck, many foes
//    at once, each one's own kind of moment, and milestones. At most two per Persona per battle, the rarest first.
// Storage: the unit's own history list (date, event, int), with event ids the game does not know (CHR_*). The game's
// own History tab skips unknown events, so a save stays clean if the mod is removed. Battle data is caught in the
// mission (UnitController.CheckOutOfAction, Unit.Roll, SpellCurse.Enter, Unit.AddEnchantment, the stab rolls) and
// written once the battle is over (Progressor.CalculateInjuries, through PersonaInjuries).
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

public static partial class DramatisPersonae
{
    // history event ids (outside the game's LogEvent range)
    const int CHR_SCAR = 201, CHR_TAKEDOWN = 202, CHR_STAB = 203, CHR_LUCK = 204, CHR_MULTI = 205, CHR_MOMENT = 206, CHR_MILESTONE = 207;
    // causes
    const int CA_MISCHANCE = 0, CA_BLADE = 1, CA_SHOT = 2, CA_SPELL = 3, CA_CRAFT = 4, CA_STAB = 5;
    static readonly string[] CAUSE_KEY = { "mischance", "blade", "shot", "spell", "craft", "stab" };

    // packing of the history int: sub 4 bits | foe unit id 8 | cause 3 | injury 6 | warband 5 | n 5
    static int Pack(int sub, int foe, int cause, int injury, int warband, int n)
    {
        return (sub & 15) | ((foe & 255) << 4) | ((cause & 7) << 12) | ((injury & 63) << 15) | ((warband & 31) << 21) | ((Mathf.Clamp(n, 0, 31) & 31) << 26);
    }
    static int PSub(int v) { return v & 15; }
    static int PFoe(int v) { return (v >> 4) & 255; }
    static int PCause(int v) { return (v >> 12) & 7; }
    static int PInjury(int v) { return (v >> 15) & 63; }
    static int PWarband(int v) { return (v >> 21) & 31; }
    static int PN(int v) { return (v >> 26) & 31; }

    class Cand { public int evt, data, prio; }
    class ChronBattle
    {
        public int mission;
        public bool committed, ooa;
        public int ooaCause = -1, ooaFoe, ooaFoeWarband;
        public int damageTaken, lastWound = -1, maxWound;
        public int miscasts, nearMisses, heroShots;
        public readonly HashSet<int> afflicted = new HashSet<int>();
        public readonly List<Cand> cands = new List<Cand>();
        public readonly HashSet<int> warbandsBeaten = new HashSet<int>();
        // multi-kill tracking
        public object multiAction; public int multiTurn = -99, multiCount; public float multiTime; public int multiCause;
        public int bestMulti, bestMultiCause;
    }
    static readonly Dictionary<int, ChronBattle> chron = new Dictionary<int, ChronBattle>();
    static readonly Dictionary<int, int> chronWound = new Dictionary<int, int>();   // last seen wounds per controller
    static int chronMission = int.MinValue, chronLogs;

    static void ChronGuard()
    {
        try
        {
            if (!PandoraSingleton<MissionManager>.Exists()) return;
            int id = PandoraSingleton<MissionManager>.Instance.GetInstanceID();
            if (id == chronMission) return;
            chronMission = id; chron.Clear(); chronWound.Clear(); vet.Clear(); deeds.Clear();
            Log("chronicle: new battle");
        }
        catch { }
    }
    static bool Ours(UnitController uc)
    {
        try { return uc != null && uc.unit != null && IsPersona(uc.unit) && uc.IsPlayed(); } catch { return false; }
    }
    static ChronBattle CB(Unit u)
    {
        ChronBattle b;
        int k = (int)u.Id;
        if (!chron.TryGetValue(k, out b)) { b = new ChronBattle(); b.mission = chronMission; b.maxWound = u.Wound; chron[k] = b; }
        return b;
    }
    static void AddCand(ChronBattle b, int evt, int data, int prio)
    {
        for (int i = 0; i < b.cands.Count; i++)
            if (b.cands[i].evt == evt && PSub(b.cands[i].data) == PSub(data))
            {
                if (prio > b.cands[i].prio || (prio == b.cands[i].prio && PN(data) > PN(b.cands[i].data))) { b.cands[i].data = data; b.cands[i].prio = prio; }
                return;
            }
        b.cands.Add(new Cand { evt = evt, data = data, prio = prio });
    }

    static int CauseOf(UnitController killer)
    {
        try
        {
            if (killer == null || killer.unit == null) return CA_MISCHANCE;
            if (IsStab(killer)) return CA_STAB;
            ActionStatus a = killer.CurrentAction;
            if (a == null || a.skillData == null) return CA_MISCHANCE;
            if (a.skillData.SpellTypeId != SpellTypeId.NONE) return CA_SPELL;
            UnitActionId id = a.ActionId;
            if (id == UnitActionId.SHOOT || id == UnitActionId.AIM || id == UnitActionId.OVERWATCH) return CA_SHOT;
            if (id == UnitActionId.MELEE_ATTACK || id == UnitActionId.CHARGE || id == UnitActionId.AMBUSH) return CA_BLADE;
            return CA_CRAFT;
        }
        catch { return CA_MISCHANCE; }
    }
    static bool BigFoe(Unit v)
    {
        UnitTypeId t = v.GetUnitTypeId();
        return IsLegend(v) || t == UnitTypeId.LEADER || t == UnitTypeId.IMPRESSIVE || t == UnitTypeId.MONSTER || t == UnitTypeId.DRAMATIS;
    }
    static bool HeroFoe(Unit v)
    {
        UnitTypeId t = v.GetUnitTypeId();
        return BigFoe(v) || t == UnitTypeId.HERO_1 || t == UnitTypeId.HERO_2 || t == UnitTypeId.HERO_3;
    }

    // UnitController.CheckOutOfAction start (after every wound, before the game decides he is down)
    public static void ChronDamage(UnitController victim, UnitController killer)
    {
        try
        {
            if (victim == null || victim.unit == null) return;
            TestStands(victim);   // v375: "Your side stands" catches the killing blow itself
            ChronGuard();
            Unit v = victim.unit;
            int key = victim.GetInstanceID(), prev, cur = v.CurrentWound;
            if (Ours(victim))
            {
                ChronBattle vb = CB(v);
                if (!chronWound.TryGetValue(key, out prev)) prev = v.Wound;
                if (prev > cur) vb.damageTaken += prev - cur;
            }
            chronWound[key] = cur;
            if (killer != null && killer != victim) VetEngage(killer, victim, CauseOf(killer));   // v301: vanilla heroes vs Personae
            if (cur <= 0 && v.Status != UnitStateId.OUT_OF_ACTION) { VetDown(victim, killer); DeedDown(victim, killer); }
            if (cur > 0 || v.Status == UnitStateId.OUT_OF_ACTION) return;
            int cause = CauseOf(killer);
            // one of ours goes down
            if (Ours(victim))
            {
                ChronBattle vb = CB(v);
                vb.ooa = true; vb.ooaCause = cause;
                vb.ooaFoe = killer != null && killer.unit != null && killer != victim ? (int)killer.unit.Id : 0;
                vb.ooaFoeWarband = killer != null && killer.unit != null ? (int)killer.unit.WarbandId : 0;
                Log("chronicle: " + v.Name + " out of action (" + CAUSE_KEY[cause] + ", foe " + vb.ooaFoe + ")");
            }
            // one of ours takes someone down
            if (killer == null || killer == victim || !Ours(killer) || victim.IsPlayed()) return;
            Unit k = killer.unit;
            ChronBattle b = CB(k);
            int foe = (int)v.Id, wb = (int)v.WarbandId;
            // big takedowns: 0 a leader, 1 a monster or brute, 2 a legend
            if (BigFoe(v))
            {
                UnitTypeId t = v.GetUnitTypeId();
                int sub = IsLegend(v) || t == UnitTypeId.DRAMATIS ? 2 : (t == UnitTypeId.LEADER ? 0 : 1);
                AddCand(b, CHR_TAKEDOWN, Pack(sub, foe, cause, 0, wb, 0), 60 + sub * 10);
                CLog(CN(k) + "'s deed will be remembered: " + CN(v) + " brought down.", killer, victim);
            }
            // Shadow Stab: 0 a leader, brute or legend killed with it
            if (cause == CA_STAB && BigFoe(v)) AddCand(b, CHR_STAB, Pack(0, foe, cause, 0, wb, 0), 75);
            // first of a warband
            if (wb > 0) b.warbandsBeaten.Add(wb | (foe << 8));
            // Kratch: a long shot on a hero or better
            if (cause == CA_SHOT && IsKratch(k) && HeroFoe(v))
            {
                b.heroShots++;
                float d = Vector3.Distance(killer.transform.position, victim.transform.position);
                if (d >= CODE["chron_long_shot"].lo) { AddCand(b, CHR_MOMENT, Pack(0, foe, cause, 0, wb, Mathf.RoundToInt(d)), 55); CLog(CN(k) + " drops " + CN(v) + " at " + Mathf.RoundToInt(d) + " paces. A shot for the engineers' ledgers.", killer, victim); }
            }
            // many at once: the same action, the same turn, within a few seconds
            int turn = Turn(); float now = Time.realtimeSinceStartup;
            object act = killer.CurrentAction;
            if (act != null && act == b.multiAction && turn == b.multiTurn && now - b.multiTime < 8f) b.multiCount++;
            else { b.multiAction = act; b.multiTurn = turn; b.multiCount = 1; }
            b.multiTime = now;
            int need = IsThanquol(k) ? CODE["chron_multi_thanquol"].lo : CODE["chron_multi"].lo;
            if (b.multiCount >= need && b.multiCount > b.bestMulti)
            {
                b.bestMulti = b.multiCount; b.bestMultiCause = cause;
                AddCand(b, CHR_MULTI, Pack(0, 0, cause, 0, 0, b.multiCount), 50 + b.multiCount);
                CLog(CN(k) + " fells " + b.multiCount + " foes in a single stroke of slaughter.", killer);
            }
        }
        catch (Exception e) { if (chronLogs++ < 5) Log("chronicle damage: " + e.Message); }
    }

    // Unit.Roll end: near-certain blows that miss one of ours; the Shadow Stab turned aside
    public static bool ChronRoll(bool ok, Unit roller, int target, AttributeId attr, bool reverse, int mod)
    {
        try
        {
            if (!PandoraSingleton<MissionManager>.Exists()) return ok;
            // a miscast (SpellCurse.Enter: the curse rolls return true on a curse, the wyrdstone resist roll false)
            if ((ok && (attr == AttributeId.TZEENTCHS_CURSE_ROLL || attr == AttributeId.DIVINE_WRATH_ROLL)) || (!ok && attr == AttributeId.WYRDSTONE_RESIST_ROLL))
            {
                ChronMiscast(PandoraSingleton<MissionManager>.Instance.GetUnitController(roller));
                return ok;
            }
            if (attr == AttributeId.COMBAT_MELEE_HIT_ROLL || attr == AttributeId.COMBAT_RANGE_HIT_ROLL)   // v301: vanilla heroes vs Personae
            {
                UnitController va = PandoraSingleton<MissionManager>.Instance.GetUnitController(roller);
                if (va != null && va.defenderCtrlr != null) { ChronGuard(); VetEngage(va, va.defenderCtrlr, attr == AttributeId.COMBAT_RANGE_HIT_ROLL ? CA_SHOT : CA_BLADE); }
            }
            if (ok || reverse || (attr != AttributeId.COMBAT_MELEE_HIT_ROLL && attr != AttributeId.COMBAT_RANGE_HIT_ROLL)) return ok;
            UnitController atk = PandoraSingleton<MissionManager>.Instance.GetUnitController(roller);
            if (atk == null) return ok;
            UnitController def = atk.defenderCtrlr;
            if (def == null || def.unit == null) return ok;
            ChronGuard();
            int chance = Mathf.Min(100, Mathf.Clamp(target, 0, 100) + Mathf.Max(0, mod));
            if (IsStab(atk))
            {
                // the mark slipped the blades
                ChronStabMissed(atk, def, false);
                return ok;
            }
            if (Ours(def) && !atk.IsPlayed() && chance >= CODE["chron_near_certain"].lo)
            {
                ChronBattle b = CB(def.unit);
                b.nearMisses++;
                if (b.nearMisses == CODE["chron_near_misses"].lo) CLog("Fortune favours " + CN(def.unit) + ": another blow that could not miss goes wide.", def);
            }
        }
        catch (Exception e) { if (chronLogs++ < 5) Log("chronicle roll: " + e.Message); }
        return ok;
    }

    // the stab turned aside (dodged = twisted aside, else slipped the blades)
    public static void ChronStabMissed(UnitController atk, UnitController mark, bool dodged)
    {
        try
        {
            ChronGuard();
            if (atk == null || mark == null || atk.unit == null || mark.unit == null) return;
            if (Ours(atk) && !mark.IsPlayed()) AddCand(CB(atk.unit), CHR_STAB, Pack(1, (int)mark.unit.Id, CA_STAB, 0, (int)mark.unit.WarbandId, dodged ? 1 : 0), 70);
            if (Ours(mark) && !atk.IsPlayed())
            {
                AddCand(CB(mark.unit), CHR_STAB, Pack(2, (int)atk.unit.Id, CA_STAB, 0, (int)atk.unit.WarbandId, dodged ? 1 : 0), 90);
                CLog(CN(mark.unit) + " lives through a Deathmaster's stab. Few in the world can say as much.", mark, atk);
            }
        }
        catch { }
    }

    // a miscast (from ChronRoll)
    public static void ChronMiscast(UnitController uc)
    {
        try { ChronGuard(); if (Ours(uc)) CB(uc.unit).miscasts++; } catch { }
    }

    // Unit.AddEnchantment (from PersonaEnchantLog): enemies touched by Skrolk's plagues
    static void ChronAfflict(Unit target, Unit provider)
    {
        try
        {
            if (target == null || provider == null || target == provider || (int)provider.Id != CLASS_SKROLK) return;
            UnitController pc = UCOf(provider), tc = UCOf(target);
            if (!Ours(pc) || tc == null || tc.IsPlayed() || target.warbandIdx == provider.warbandIdx) return;
            ChronGuard();
            ChronBattle b = CB(provider);
            if (b.afflicted.Add(tc.GetInstanceID()) && b.afflicted.Count == CODE["chron_plague"].lo)
                CLog("The plague of " + CN(provider) + " has found " + b.afflicted.Count + " of the enemy. Grandfather Nurgle is pleased.", pc);
        }
        catch { }
    }

    // ---------------------------------------------------------------------------------------------------------
    // after the battle (from PersonaInjuries, Progressor.CalculateInjuries): write the scar and the highlights
    // v218: the open wounds a lost battle can leave (cost of defeat) are scars too; they have no injury id of their own
    const int SCAR_OPEN_WOUND = 60;
    static string ScarName(LocalizationManager loc, int d)
    {
        int id = PInjury(d);
        return id == SCAR_OPEN_WOUND ? loc.GetStringById("chr_injury_open_wound") : loc.GetStringById("injury_name_" + ((InjuryId)id).ToString());
    }
    static bool OpenWounded(MissionEndUnitSave endUnit)
    {
        if (endUnit == null) return false;
        if (openWoundPaid.Contains(endUnit)) return true;   // v331: refused in Power Fantasy, still a scar in his chronicle
        if (endUnit.enchantments == null) return false;
        for (int i = 0; i < endUnit.enchantments.Count; i++) if (endUnit.enchantments[i].enchantId == EnchantmentId.OPEN_WOUND) return true;
        return false;
    }
    static void ChronCommit(Unit u, MissionEndUnitSave endUnit, InjuryData rolled)
    {
        try
        {
            if (u == null || endUnit == null || u.Logger == null) return;
            int date = PandoraSingleton<HideoutManager>.Instance.Date.CurrentDate;
            int cls = (int)u.Id;
            ChronBattle b; chron.TryGetValue(cls, out b);
            if (b != null && b.committed) b = null;                     // data of an earlier battle
            if (b != null) b.committed = true;
            bool ooa = u.Status == UnitStateId.OUT_OF_ACTION;
            // the scar
            int scar = ooa && rolled != null && BadInjury(rolled.Id) ? (int)rolled.Id : ooa && OpenWounded(endUnit) ? SCAR_OPEN_WOUND : -1;
            if (scar >= 0)
            {
                int cause = b != null && b.ooa ? b.ooaCause : CA_MISCHANCE;
                int foe = b != null && b.ooa ? b.ooaFoe : 0, wb = b != null && b.ooa ? b.ooaFoeWarband : 0;
                if (foe == 0 && cause != CA_MISCHANCE) cause = CA_MISCHANCE;
                u.Logger.AddHistory(date, (EventLogger.LogEvent)CHR_SCAR, Pack(0, foe, cause, scar, wb, 0));
                Log("chronicle: scar " + (scar == SCAR_OPEN_WOUND ? "open wounds (cost of defeat)" : ((InjuryId)scar).ToString()) + " (" + CAUSE_KEY[cause] + ") for " + u.Name);
            }
            List<Cand> c = b != null ? new List<Cand>(b.cands) : new List<Cand>();
            int maxW = Mathf.Max(1, u.Wound);
            // luck: 0 on his last breath, 1 the warp bit back, 2 blows that could not miss
            if (!ooa && endUnit.currentWounds > 0 && endUnit.currentWounds * 100 <= maxW * CODE["chron_last_breath"].lo) c.Add(new Cand { evt = CHR_LUCK, data = Pack(0, 0, 0, 0, 0, 0), prio = 65 });
            if (b != null && !ooa && b.miscasts > 0) c.Add(new Cand { evt = CHR_LUCK, data = Pack(1, 0, 0, 0, 0, b.miscasts), prio = 45 });
            if (b != null && b.nearMisses >= CODE["chron_near_misses"].lo) c.Add(new Cand { evt = CHR_LUCK, data = Pack(2, 0, 0, 0, 0, b.nearMisses), prio = 55 });
            // each one's own moment
            if (b != null)
            {
                int kills = 0; try { int old = 0; u.UnitSave.stats.stats.TryGetValue(141, out old); kills = endUnit.GetAttribute(AttributeId.TOTAL_KILL) - old; } catch { }
                if (IsSnikch(u) && !ooa && b.damageTaken == 0 && kills >= CODE["chron_ghost_kills"].lo) c.Add(new Cand { evt = CHR_MOMENT, data = Pack(1, 0, 0, 0, 0, kills), prio = 58 });
                if (IsBoneripper(u) && !ooa && b.damageTaken * 100 >= b.maxWound * CODE["chron_bulwark"].lo)
                {
                    ChronBattle t; bool masterDown = chron.TryGetValue(CLASS_THANQUOL, out t) && t.mission == b.mission && t.ooa;
                    if (!masterDown) c.Add(new Cand { evt = CHR_MOMENT, data = Pack(2, 0, 0, 0, 0, 0), prio = 52 });
                }
                if ((int)u.Id == CLASS_SKROLK && b.afflicted.Count >= CODE["chron_plague"].lo) c.Add(new Cand { evt = CHR_MOMENT, data = Pack(3, 0, 0, 0, 0, b.afflicted.Count), prio = 48 });
                if (IsThanquol(u) && !ooa)
                {
                    ChronBattle br; if (chron.TryGetValue(CLASS_BONERIPPER, out br) && br.mission == b.mission && br.ooa) c.Add(new Cand { evt = CHR_MOMENT, data = Pack(4, 0, 0, 0, 0, 0), prio = 47 });
                }
                if (IsKratch(u) && b.heroShots >= CODE["chron_hero_shots"].lo) c.Add(new Cand { evt = CHR_MOMENT, data = Pack(5, 0, 0, 0, 0, b.heroShots), prio = 53 });
                // milestones: 0 the first of a warband, 1 every hundred
                HashSet<int> known = new HashSet<int>();
                foreach (Tuple<int, EventLogger.LogEvent, int> h in u.UnitSave.stats.history)
                    if ((int)h.Item2 == CHR_MILESTONE && PSub(h.Item3) == 0) known.Add(PWarband(h.Item3));
                foreach (int x in b.warbandsBeaten)
                {
                    int wb = x & 255, foe = x >> 8;
                    if (known.Contains(wb)) continue;
                    known.Add(wb);
                    c.Add(new Cand { evt = CHR_MILESTONE, data = Pack(0, foe, 0, 0, wb, 0), prio = 30 });
                }
                try
                {
                    int old = 0; u.UnitSave.stats.stats.TryGetValue(141, out old);
                    int now = endUnit.GetAttribute(AttributeId.TOTAL_KILL);
                    if (now / 100 > old / 100) c.Add(new Cand { evt = CHR_MILESTONE, data = Pack(1, 0, 0, 0, 0, Mathf.Min(31, now / 100)), prio = 62 });
                }
                catch { }
            }
            // the two rarest (the milestones of a new warband never crowd out a deed, but all of them count)
            c.Sort((x, y) => y.prio.CompareTo(x.prio));
            int put = 0, per = CODE["chron_per_battle"].lo;
            foreach (Cand x in c)
            {
                if (put >= per) break;
                u.Logger.AddHistory(date, (EventLogger.LogEvent)x.evt, x.data);
                put++;
                Log("chronicle: " + u.Name + " highlight " + x.evt + "/" + PSub(x.data) + " (prio " + x.prio + ")");
            }
        }
        catch (Exception e) { Log("chronicle commit: " + e.Message); }
    }

    // ---------------------------------------------------------------------------------------------------------
    // texts
    static string ChronKey(Unit u) { PersonaDef p; return PERSONAE.TryGetValue((int)u.Id, out p) ? p.key : "default"; }
    // pick a variant: chr_<base>_<persona>_<n>, else chr_<base>_default_<n>; the same entry always reads the same
    static readonly HashSet<string> chronUsed = new HashSet<string>();
    static string ChronText(string bas, string pk, int seed, params string[] args)
    {
        LocalizationManager loc = PandoraSingleton<LocalizationManager>.Instance;
        foreach (string who in new[] { pk, "default" })
        {
            int n = 0;
            while (n < 6 && loc.HasStringId("chr_" + bas + "_" + who + "_" + (n + 1))) n++;
            if (n == 0) continue;
            int v = (int)(((uint)seed * 2654435761u) % (uint)n) + 1;
            // v318: within one list, a line is not used twice until every variant has been (the next unused one instead)
            int fresh = -1;
            for (int t = 0; t < n && fresh < 0; t++) { int w = (v - 1 + t) % n + 1; if (!chronUsed.Contains(bas + "_" + who + "_" + w)) fresh = w; }
            if (fresh < 0) { for (int w = 1; w <= n; w++) chronUsed.Remove(bas + "_" + who + "_" + w); fresh = v; }
            v = fresh; chronUsed.Add(bas + "_" + who + "_" + v);
            for (int i = 0; i < args.Length; i++) if (string.IsNullOrEmpty(args[i]) || args[i][0] == '#') args[i] = " " + args[i];
            string r = args.Length > 0 ? loc.GetStringById("chr_" + bas + "_" + who + "_" + v, args) : loc.GetStringById("chr_" + bas + "_" + who + "_" + v);
            return string.IsNullOrEmpty(r) ? r : char.ToUpperInvariant(r[0]) + r.Substring(1);
        }
        return null;
    }
    // v301: a line for a pair of Personae (chr_<base>_<one>_<other>_<n>); null when that pair has none (a new Persona)
    static string ChronPair(string bas, string one, string other, int seed)
    {
        LocalizationManager loc = PandoraSingleton<LocalizationManager>.Instance;
        int n = 0;
        while (n < 6 && loc.HasStringId("chr_" + bas + "_" + one + "_" + other + "_" + (n + 1))) n++;
        if (n == 0) return null;
        int v = (int)(((uint)seed * 2654435761u) % (uint)n) + 1;
        TestSeen(bas == "ppdown" ? "pp_down_line" : "pp_scar_line");
        return loc.GetStringById("chr_" + bas + "_" + one + "_" + other + "_" + v);
    }
    static string AOrAn(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        return ("AEIOUaeiou".IndexOf(s[0]) >= 0 ? "an " : "a ") + s;
    }
    static string FoeName(int foe)
    {
        if (foe <= 0) return "a nameless foe";
        LocalizationManager loc = PandoraSingleton<LocalizationManager>.Instance;
        string k = "unit_name_" + ((UnitId)foe).ToString().ToLowerInvariant();
        string n = loc.HasStringId(k) ? loc.GetStringById(k) : "warrior";
        return PERSONAE.ContainsKey(foe) || foe >= FIRST_PERSONA_CLASS ? "a rival " + n : AOrAn(n);
    }
    static string WarbandName(int wb)
    {
        LocalizationManager loc = PandoraSingleton<LocalizationManager>.Instance;
        string k = "com_wb_type_" + ((WarbandId)wb).ToString().ToLowerInvariant();
        return loc.HasStringId(k) ? loc.GetStringById(k) : "a strange warband";
    }

    static string ChronLine(Unit u, Tuple<int, EventLogger.LogEvent, int> h)
    {
        int e = (int)h.Item2, d = h.Item3, sub = PSub(d), seed = h.Item1 * 31 + d;
        string pk = ChronKey(u), foe = FoeName(PFoe(d)), n = PN(d).ToString();
        switch (e)
        {
            case CHR_TAKEDOWN:
                if (sub == 2 && PERSONAE.ContainsKey(PFoe(d)))   // v301: a rival Persona brought down, in a line for that pair
                {
                    string pp = ChronPair("ppdown", pk, VetKey(PFoe(d)), seed);
                    if (pp != null) return pp;
                }
                return ChronText("takedown" + sub, pk, seed, foe, n);
            case CHR_STAB: return ChronText("stab" + sub, pk, seed, foe, n);
            case CHR_LUCK: return ChronText("luck" + sub, pk, seed, foe, n);
            case CHR_MULTI: return ChronText("multi_" + CAUSE_KEY[Mathf.Clamp(PCause(d), 0, 5)], pk, seed, foe, n) ?? ChronText("multi", pk, seed, foe, n);
            case CHR_MOMENT: return ChronText("moment" + sub, pk, seed, foe, n);
            case CHR_MILESTONE: return sub == 0 ? ChronText("first", pk, seed, WarbandName(PWarband(d)), foe) : ChronText("hundred", pk, seed, (PN(d) * 100).ToString());
            case CHR_SCAR:
            {
                LocalizationManager loc = PandoraSingleton<LocalizationManager>.Instance;
                string inj = ScarName(loc, d);
                return ChronText("scarline", pk, seed, inj);
            }
        }
        return null;
    }

    // ---------------------------------------------------------------------------------------------------------
    // UnitDescriptionModule.SetTab end: the Injuries tab lists his scars; the History tab adds his highlights
    static FieldInfo udmUnit;
    static int chronTabLogs;
    public static void ChronTab(UnitDescriptionModule m, UnitDescriptionModuleTab tab)
    {
        try
        {
            if (m == null || HasFile(PersonaDir + "disable_chronicle.txt")) return;
            if (udmUnit == null) udmUnit = typeof(UnitDescriptionModule).GetField("currentUnit", BindingFlags.NonPublic | BindingFlags.Instance);
            Unit u = udmUnit != null ? udmUnit.GetValue(m) as Unit : null;
            if (u == null || u.UnitSave == null || u.UnitSave.stats == null) return;
            if (!IsPersona(u)) { VetTab(m, u, tab); return; }   // v301: a vanilla hero who met a Persona
            List<Tuple<int, EventLogger.LogEvent, int>> hist = u.UnitSave.stats.history;
            LocalizationManager loc = PandoraSingleton<LocalizationManager>.Instance;
            chronUsed.Clear();   // v318
            int today = PandoraSingleton<HideoutManager>.Exists() ? PandoraSingleton<HideoutManager>.Instance.Date.CurrentDate : int.MaxValue;
            ScrollGroup list = m.listGroupInjuryHistory;
            if (tab == UnitDescriptionModuleTab.INJURIES_AND_MUTATIONS)
            {
                list.Setup(m.mutationItem, hideBarIfEmpty: true);
                list.ClearList();
                for (int i = 0; i < u.Mutations.Count; i++) list.AddToList(null, null).GetComponent<InjuryMutationItem>().Set(u.Mutations[i]);
                int scars = 0;
                for (int i = hist.Count - 1; i >= 0; i--)
                {
                    if ((int)hist[i].Item2 != CHR_SCAR || hist[i].Item1 > today) continue;
                    int d = hist[i].Item3;
                    string inj = ScarName(loc, d);
                    string title = loc.GetStringById("chr_scar_title", inj);
                    string pk = ChronKey(u), cause = CAUSE_KEY[Mathf.Clamp(PCause(d), 0, 5)];
                    string body = PERSONAE.ContainsKey(PFoe(d)) ? ChronPair("ppscar", pk, VetKey(PFoe(d)), hist[i].Item1 * 31 + d) : null;   // v301: put down by a rival Persona
                    if (body == null) body = ChronText("scar_" + cause, pk, hist[i].Item1 * 31 + d, FoeName(PFoe(d)), inj) ?? ChronText("scar_mischance", pk, hist[i].Item1, FoeName(0), inj);
                    list.AddToList(null, null).GetComponent<InjuryMutationItem>().Set(title, ChronDate(hist[i].Item1) + body, "-");
                    scars++;
                }
                if (list.items.Count == 0)
                    list.AddToList(null, null).GetComponent<InjuryMutationItem>().Set(loc.GetStringById("injury_name_no_injury"), loc.GetStringById("injury_desc_no_injury"));
                list.RealignList(true, 0, force: true);
                if (chronTabLogs++ < 6) Log("chronicle: " + u.Name + " injuries tab, " + scars + " scars");
                return;
            }
            if (tab != UnitDescriptionModuleTab.HISTORY) return;
            bool any = false;
            foreach (Tuple<int, EventLogger.LogEvent, int> h in hist) if ((int)h.Item2 >= CHR_SCAR && (int)h.Item2 <= CHR_MILESTONE) { any = true; break; }
            if (!any) return;
            int added = ChronHistoryList(m, u, hist, loc, today);
            if (chronTabLogs++ < 6) Log("chronicle: " + u.Name + " history tab, " + added + " highlights");
        }
        catch (Exception e) { if (chronTabLogs++ < 6) Log("chronicle tab: " + e); }
    }
    // rebuild the History list as the game does, with our entries in their place (Persona highlights, vanilla heroes' lines)
    static int ChronHistoryList(UnitDescriptionModule m, Unit u, List<Tuple<int, EventLogger.LogEvent, int>> hist, LocalizationManager loc, int today)
    {
        ScrollGroup list = m.listGroupInjuryHistory;
        list.ClearList();
        MonthId month = MonthId.MAX_VALUE;
        int added = 0;
        for (int i = hist.Count - 1; i >= 0; i--)
        {
            Tuple<int, EventLogger.LogEvent, int> h = hist[i];
            if (h.Item1 > today) continue;
            int e = (int)h.Item2;
            bool ours = (e >= CHR_SCAR && e <= CHR_MILESTONE) || IsVetEvent(e) || IsDeedEvent(e);
            string text = !ours ? VanillaHistoryLine(h, loc) : IsVetEvent(e) ? VetLine(h) : IsDeedEvent(e) ? DeedLine(h) : ChronLine(u, h);
            if (string.IsNullOrEmpty(text)) continue;
            Date date = new Date(h.Item1);
            if (date.Month != month)
            {
                list.Setup(m.historyTitleItem, hideBarIfEmpty: true);
                month = date.Month;
                GameObject go = list.AddToList(null, null);
                go.GetComponentsInChildren<UnityEngine.UI.Text>(true)[0].text = month == MonthId.NONE
                    ? loc.GetStringById("calendar_holiday_" + date.Holiday.ToLowerString())
                    : loc.GetStringById("calendar_month_" + month.ToLowerString());
                list.Setup(m.historyItem, hideBarIfEmpty: true);
            }
            WarbandHistoryItem item = list.AddToList(null, null).GetComponent<WarbandHistoryItem>();
            item.date.text = date.Day == 0 ? string.Empty : date.Day.ToString();
            item.eventDesc.text = ours ? "<color=" + CL_NAME + ">" + text + "</color>" : text;
            if (ours) added++;
        }
        list.RealignList(true, 0, force: true);
        return added;
    }
    static string ChronDate(int d)
    {
        try
        {
            Date date = new Date(d);
            LocalizationManager loc = PandoraSingleton<LocalizationManager>.Instance;
            string m = date.Month == MonthId.NONE ? loc.GetStringById("calendar_holiday_" + date.Holiday.ToLowerString()) : loc.GetStringById("calendar_month_" + date.Month.ToLowerString());
            return "<i>" + (date.Day > 0 ? date.Day + " " : "") + m + ".</i> ";
        }
        catch { return ""; }
    }
    // the game's own lines (UnitDescriptionModule.SetTab, HISTORY)
    static string VanillaHistoryLine(Tuple<int, EventLogger.LogEvent, int> h, LocalizationManager loc)
    {
        switch (h.Item2)
        {
            case EventLogger.LogEvent.INJURY:
            {
                InjuryId id = (InjuryId)h.Item3;
                if (id != InjuryId.LIGHT_WOUND && id != InjuryId.FULL_RECOVERY && id != InjuryId.NEAR_DEATH && id != InjuryId.AMNESIA)
                    return loc.GetStringById("hideout_unit_history_injury", loc.GetStringById("injury_name_" + id));
                return null;
            }
            case EventLogger.LogEvent.MUTATION: return loc.GetStringById("hideout_unit_history_mutation", loc.GetStringById("mutation_name_" + (MutationId)h.Item3));
            case EventLogger.LogEvent.RANK_ACHIEVED: return loc.GetStringById("hideout_unit_history_rank_up", h.Item3.ToString());
            case EventLogger.LogEvent.HIRE: return loc.GetStringById("hideout_unit_history_hire");
            case EventLogger.LogEvent.MEMORABLE_KILL: return loc.GetStringById("hideout_unit_history_kills", h.Item3.ToString());
            case EventLogger.LogEvent.SKILL:
            case EventLogger.LogEvent.SPELL: return loc.GetStringById("hideout_unit_history_training", SkillHelper.GetLocalizedName((SkillId)h.Item3));
        }
        return null;
    }
}
