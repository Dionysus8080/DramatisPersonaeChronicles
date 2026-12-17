// v99: Dramatis Personae - tiers.
// Each Persona's unique skills, spells and gold items exist in four tiers (classes/tiers.py): the original ids
// (1700-1799) are tier 4, copies at +1000/+2000/+3000 are tiers 1/2/3. A Persona's tier follows his rank:
// ranks 0-3 tier 1, 4-6 tier 2, 7-9 tier 3, 10 tier 4. The skills are learned (in the save), never innate, so a
// unit's save is brought to its tier before the unit is built (PersonaSyncSave, Unit constructor) and a live unit
// after it gains rank (PersonaSyncLive, AddXp / hiring). Everywhere the mod checks one of its ids it compares
// B(id), the original id, so every tier behaves as the one it was copied from.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    // the original id of any tier copy (identity for every other id)
    public static int B(int id)
    {
        if (id >= 2700 && id < 9800) { int r = id % 1000; if (r >= 700 && r <= 799) return 1000 + r; }
        return id;
    }
    static bool SkillTiered(int id) { return id >= 1700 && id <= 1799 && !(id >= 1732 && id <= 1736); }
    static bool EnchTiered(int id) { return id >= 1700 && id <= 1799 && !(id >= 1733 && id <= 1735); }
    static bool ItemTiered(int id) { return id >= 1700 && id <= 1799; }
    // tier 1..4 of an original id (tier 4 = the original)
    public static int TID(int baseId, int tier) { return tier >= 4 ? baseId : baseId + 1000 * tier; }
    static int RankTier(int rank) { return rank >= 10 ? 4 : rank >= 7 ? 3 : rank >= 4 ? 2 : 1; }

    class PersonaDef
    {
        public string key; public int[] skills; public int[] items; public int[] slots;
        public PersonaDef(string k, int[] s, int[] i, int[] sl) { key = k; skills = s; items = i; slots = sl; }
    }
    // class id -> signature skills/spells, gold items and the slot each lives in (UnitSlotId)
    static readonly Dictionary<int, PersonaDef> PERSONAE = new Dictionary<int, PersonaDef>
    {
        { 150, new PersonaDef("snikch", new[] { 1700, 1701, 1710, 1711 }, new[] { 1700, 1701, 1702 }, new[] { 2, 0, 1 }) },
        { 151, new PersonaDef("thanquol", new[] { 1702, 1704, 1705, 1707, 1708, 1709, 1764 }, new[] { 1703 }, new[] { 2 }) },
        { 152, new PersonaDef("boneripper", new[] { 1712, 1713, 1714, 1715, 1742 }, new[] { 1704, 1705, 1713 }, new[] { 1, 0, 2 }) },
        { 153, new PersonaDef("skrolk", new[] { 1716, 1731, 1743, 1717, 1718, 1727, 1728, 1729, 1730 }, new[] { 1706, 1707, 1708, 1709 }, new[] { 2, 6, 1, 0 }) },
        { 154, new PersonaDef("kratch", new[] { 1737, 1738, 1739, 1740, 1741 }, new[] { 1710, 1711, 1712 }, new[] { 2, 1, 0 }) },
    };
    // v242: skills a Persona may never hold. v248: empty: Thanquol's Side Step ban became his own Slave Shield (own spin).
    static readonly Dictionary<int, int[]> PERSONA_BANNED = new Dictionary<int, int[]>
    {
        { 150, new[] { 96, 97 } },       // v320: Art of Silent Death is part of Deathmaster's Art (no learning it twice)
        { 151, new[] { 1703, 1706, 116, 117 } },      // v312: Scorch and Vermintide retired (their burn and swarm live on in Warp Lightning Storm and the Dust Cloud). v392: Side Step never offered: Slave Shield is his own
    };
    static bool Banned(int cls, int skill) { int[] b; return PERSONA_BANNED.TryGetValue(cls, out b) && Array.IndexOf(b, B(skill)) >= 0; }
    static bool StripBanned(int cls, List<SkillId> l) { return l != null && l.RemoveAll(x => Banned(cls, (int)x)) > 0; }
    // v243: vanilla spells a Persona casts in his own way: learned (mastered) as the vanilla spell, they become his own
    // spell at his tier. Same spell points, so nothing is refunded or overspent.
    static readonly Dictionary<int, Dictionary<int, int>> PERSONA_OWN_SPIN = new Dictionary<int, Dictionary<int, int>>
    {
        { 151, new Dictionary<int, int> { { 508, 1744 }, { 400, 1745 },   // Warp Lightning -> Warp Lightning Storm, Wither -> Soulwither
                                          { 398, 1747 }, { 402, 1749 }, { 404, 1751 }, { 510, 1754 }, { 654, 1757 }, { 656, 1760 },   // v247: the rest
                                        } },   // v392: Slave Shield is now a signature skill (Side Step banned), no longer an own spin
    };
    static readonly Dictionary<int, int> SPIN_BASE = new Dictionary<int, int> { { 507, 508 }, { 399, 400 }, { 397, 398 }, { 401, 402 }, { 403, 404 }, { 509, 510 }, { 653, 654 }, { 655, 656 } };   // the unmastered spell
    static bool HasSpin(Unit u, int vanilla)
    {
        Dictionary<int, int> m; int own; int mst;
        if (SPIN_BASE.TryGetValue(vanilla, out mst)) vanilla = mst;
        if (u == null || u.UnitSave == null || !PERSONA_OWN_SPIN.TryGetValue((int)u.Id, out m) || !m.TryGetValue(vanilla, out own)) return false;
        foreach (List<SkillId> l in new[] { u.UnitSave.activeSkills, u.UnitSave.passiveSkills, u.UnitSave.spells })
            if (l != null && l.Exists(x => B((int)x) == own)) return true;
        return false;
    }
    // the save's skill and spell lists: learned vanilla skills and spells become his own at this tier, in the list his own
    // form belongs to (Side Step, an active skill, becomes a passive); a second copy is dropped (its points come back)
    static bool SpinSpells(int cls, UnitSave us, int tier)
    {
        Dictionary<int, int> m;
        if (us == null || !PERSONA_OWN_SPIN.TryGetValue(cls, out m)) return false;
        bool changed = false;
        List<SkillId>[] lists = { us.activeSkills, us.passiveSkills, us.spells };
        foreach (KeyValuePair<int, int> kv in m)
        {
            int want = TID(kv.Value, tier); bool found = false, inPlace = false;
            List<SkillId> dst = SaveList(us, PandoraSingleton<DataFactory>.Instance.InitData<SkillData>(want));
            foreach (List<SkillId> l in lists)
            {
                if (l == null) continue;
                for (int i = 0; i < l.Count; i++)
                {
                    int x = (int)l[i];
                    if (x != kv.Key && B(x) != kv.Value) continue;
                    if (!found && x == want && l == dst) { found = true; inPlace = true; continue; }
                    l.RemoveAt(i); i--; changed = true; found = true;
                }
            }
            if (found && !inPlace && dst != null) { dst.Add((SkillId)want); changed = true; }
        }
        return changed;
    }
    public static bool PersonaCanLearn(bool ret, Unit u, SkillData sd, ref string reason)
    {
        try
        {
            if (u != null && sd != null && Banned((int)u.Id, (int)sd.Id)) { reason = "na_skill_persona_unfit"; return false; }
            if (u != null && sd != null && HasSpin(u, (int)sd.Id)) { reason = "na_skill_persona_own_spin"; return false; }
        }
        catch { }
        return ret;
    }
    // Unit.EndLearnSkill end: a freshly learned spell takes his own form at once
    public static void PersonaLearned(Unit u)
    {
        try
        {
            Dictionary<int, int> m;
            if (u == null || u.UnitSave == null || !PERSONA_OWN_SPIN.TryGetValue((int)u.Id, out m)) return;
            bool any = false;
            foreach (int v in m.Keys)
                foreach (List<SkillId> l in new[] { u.UnitSave.activeSkills, u.UnitSave.passiveSkills, u.UnitSave.spells })
                    if (l != null && l.Contains((SkillId)v)) any = true;
            if (any) PersonaSyncLive(u);
        }
        catch (Exception e) { Debug.LogError("[Personae] own-spin after learning failed: " + e); }
    }
    public static bool IsPersona(Unit u) { return u != null && PERSONAE.ContainsKey((int)u.Id); }
    // v157 standing rule: every Dramatis Persona of every warband, present or future, is on Snikch's list (the legends
    // who may glimpse him through his veil, slip his engagement rules and strike past his Unbroken Guard). Vanilla
    // classes end at 116 and every Persona gets its own class from 150 up, so any class from 150 counts on its own,
    // with no list to keep up to date.
    public const int FIRST_PERSONA_CLASS = 150;
    public static bool IsLegend(Unit u) { return u != null && (PERSONAE.ContainsKey((int)u.Id) || (int)u.Id >= FIRST_PERSONA_CLASS); }

    // tier of a Persona (4 for anyone else, so their enchantments keep the original ids)
    public static int PersonaTier(Unit u)
    {
        try { return u != null && PERSONAE.ContainsKey((int)u.Id) ? TierFor(u.UnitSave, u.Rank, LiteFor(u)) : 4; }
        catch { return 4; }
    }
    // the tier copy of one of our enchantments that a Persona applies
    public static int TE(int id, Unit provider) { return EnchTiered(id) ? TID(id, PersonaTier(provider)) : id; }
    public static void RemoveTiers(Unit u, int id)
    {
        if (u == null) return;
        for (int t = 1; t <= 4; t++) { if (t < 4 && !EnchTiered(id)) continue; u.RemoveEnchantments((EnchantmentId)TID(id, t)); }
    }
    public static bool HasTier(Unit u, int id)
    {
        if (u == null) return false;
        for (int t = 1; t <= 4; t++) { if (t < 4 && !EnchTiered(id)) continue; if (u.HasEnchantment((EnchantmentId)TID(id, t))) return true; }
        return false;
    }

    static int SaveRank(UnitSave us)
    {
        try { return PandoraSingleton<DataFactory>.Instance.InitData<UnitRankData>((int)us.rankId).Rank; } catch { return 0; }
    }
    static List<SkillId> SaveList(UnitSave us, SkillData sd)
    {
        if (sd.SpellTypeId != SpellTypeId.NONE) return us.spells;
        return sd.Passive ? us.passiveSkills : us.activeSkills;
    }
    static int syncLogs;

    // Unit constructor start: the save carries exactly the tier's skills and gold items
    public static void PersonaSyncSave(UnitSave us)
    {
        try
        {
            PersonaDef p;
            PersonaUnitIcons();
            PersonaAIDedupe(us);
            if (us == null || us.stats == null) return;
            bool isP = PERSONAE.TryGetValue(us.stats.id, out p);
            bool lite = isP && LiteForSave(us);
            PersonaSaveGuards(us, isP, lite);
            if (!isP) return;
            int tier = TierFor(us, SaveRank(us), lite); bool changed = false;
            foreach (List<SkillId> l in new[] { us.activeSkills, us.passiveSkills, us.spells })
                if (StripBanned(us.stats.id, l)) { changed = true; Log("persona " + p.key + ": unfit skill unlearned (its points are free again)"); }
            if (SpinSpells(us.stats.id, us, tier)) { changed = true; Log("persona " + p.key + ": learned skills and spells done his own way"); }
            foreach (int s in p.skills)
            {
                int want = TID(s, tier);
                foreach (List<SkillId> l in new[] { us.activeSkills, us.passiveSkills, us.spells })
                    if (l != null && l.RemoveAll(x => B((int)x) == s && (int)x != want) > 0) changed = true;
                SkillData sd = PandoraSingleton<DataFactory>.Instance.InitData<SkillData>(want);
                List<SkillId> dst = SaveList(us, sd);
                if (dst != null && !dst.Contains((SkillId)want)) { dst.Add((SkillId)want); changed = true; }
            }
            if (us.items != null)
                for (int k = 0; k < p.items.Length; k++)
                {
                    int want = TID(p.items[k], tier), at = -1;
                    for (int i = 0; i < us.items.Count; i++) if (us.items[i] != null && B(us.items[i].id) == p.items[k]) { at = i; break; }
                    if (at >= 0) { if (us.items[at].id != want) { us.items[at].id = want; us.items[at].qualityId = (int)ItemQualityId.BEST; changed = true; } continue; }
                    int slot = p.slots[k];
                    while (us.items.Count <= slot) us.items.Add(null);
                    us.items[slot] = new ItemSave((ItemId)want, ItemQualityId.BEST); changed = true;
                }
            foreach (List<SkillId> l in new[] { us.activeSkills, us.passiveSkills, us.spells }) if (PersonaOrder(l, p)) changed = true;   // v164: his own first
            if (changed && syncLogs++ < 20) Log("persona " + p.key + ": save brought to tier " + tier);
        }
        catch (Exception e) { Debug.LogError("[Personae] persona save sync failed: " + e); }
    }

    // after rank changes (AddXp) or hiring: a live unit moves to its tier's skills and gold items
    public static void PersonaSyncLive(Unit u)
    {
        try
        {
            PersonaDef p;
            if (u == null || u.UnitSave == null || !PERSONAE.TryGetValue((int)u.Id, out p)) return;
            int tier = TierFor(u.UnitSave, u.Rank, LiteFor(u)); bool changed = false;
            foreach (List<SkillData> l in new[] { u.ActiveSkills, u.PassiveSkills })
                if (l != null && l.RemoveAll(x => x != null && Banned((int)u.Id, (int)x.Id)) > 0) changed = true;
            foreach (List<SkillId> l in new[] { u.UnitSave.activeSkills, u.UnitSave.passiveSkills }) StripBanned((int)u.Id, l);
            {   // v243: own-spin spells
                List<SkillId> before = new List<SkillId>(u.UnitSave.spells); before.AddRange(u.UnitSave.activeSkills); before.AddRange(u.UnitSave.passiveSkills);
                if (SpinSpells((int)u.Id, u.UnitSave, tier))
                {
                    List<SkillId> now = new List<SkillId>(u.UnitSave.spells); now.AddRange(u.UnitSave.activeSkills); now.AddRange(u.UnitSave.passiveSkills);
                    foreach (SkillId x in before)
                        if (!now.Contains(x)) foreach (List<SkillData> l in new[] { u.ActiveSkills, u.PassiveSkills, u.Spells }) l.RemoveAll(sd => sd != null && sd.Id == x);
                    foreach (SkillId x in now) if (!u.HasSkillOrSpell(x)) u.AddSkill(x, false);
                    changed = true; Log("persona " + p.key + ": learned skills and spells done his own way");
                }
            }
            foreach (int s in p.skills)
            {
                int want = TID(s, tier);
                foreach (List<SkillData> l in new[] { u.ActiveSkills, u.PassiveSkills, u.Spells })
                    if (l != null && l.RemoveAll(x => x != null && B((int)x.Id) == s && (int)x.Id != want) > 0) changed = true;
                foreach (List<SkillId> l in new[] { u.UnitSave.activeSkills, u.UnitSave.passiveSkills, u.UnitSave.spells })
                    if (l != null) l.RemoveAll(x => B((int)x) == s && (int)x != want);
                SkillData sd = PandoraSingleton<DataFactory>.Instance.InitData<SkillData>(want);
                List<SkillId> dst = SaveList(u.UnitSave, sd);
                if (!dst.Contains((SkillId)want))
                {
                    dst.Add((SkillId)want);
                    if (!u.HasSkillOrSpell((SkillId)want)) u.AddSkill((SkillId)want, false);
                    changed = true;
                }
            }
            for (int k = 0; k < p.items.Length; k++)
            {
                int want = TID(p.items[k], tier), slot = -1;
                for (int i = 0; i < u.Items.Count; i++) if (u.Items[i] != null && B((int)u.Items[i].Id) == p.items[k]) { slot = i; break; }
                if (slot >= 0 && (int)u.Items[slot].Id == want) continue;
                if (slot < 0) slot = p.slots[k];
                ClearSlot(u, slot);
                List<Item> off = u.EquipItem((UnitSlotId)slot, new ItemSave((ItemId)want, ItemQualityId.BEST));
                try
                {
                    if (off != null && PandoraSingleton<HideoutManager>.Exists())
                        foreach (Item it in off) if (it != null && it.Id != ItemId.NONE && !PersonaItem((int)it.Id)) PandoraSingleton<HideoutManager>.Instance.WarbandChest.AddItem(it.Save);
                }
                catch { }
                changed = true;
            }
            foreach (List<SkillId> l in new[] { u.UnitSave.activeSkills, u.UnitSave.passiveSkills, u.UnitSave.spells }) PersonaOrder(l, p);   // v164
            foreach (List<SkillData> l in new[] { u.ActiveSkills, u.PassiveSkills, u.Spells }) PersonaOrderLive(l, p);
            if (RecapIfTierChanged(u)) changed = true;   // v261: stat caps follow the tier, down as well as up
            if (changed)
            {
                u.UpdateAttributes();
                if (syncLogs++ < 20) Log("persona " + p.key + ": now tier " + tier + " (rank " + u.Rank + ")");
            }
        }
        catch (Exception e) { Debug.LogError("[Personae] persona live sync failed: " + e); }
    }
    public static Unit PersonaHired(Unit u)
    {
        PersonaSyncLive(u);
        try { if (u != null && IsPersona(u) && PersonaApplyLook(u.UnitSave)) { u.ResetBodyPart(); Log("persona " + PERSONAE[(int)u.Id].key + ": hired in his own look"); } }   // v223
        catch (Exception e) { Debug.LogError("[Personae] hire look failed: " + e); }
        return u;
    }

    // ---- recruitment: three times a hero's price, from warband rank 5 (as Impressives), never twice
    public const int PERSONA_HIRE_MULT = 3, PERSONA_WARBAND_RANK = 5;
    public static int PersonaHireCost(int cost, Unit u)
    {
        try { return IsPersona(u) && !u.UnitSave.isOutsider ? cost * PERSONA_HIRE_MULT : cost; } catch { return cost; }
    }
    public static List<UnitMenuController> PersonaFilterHire(List<UnitMenuController> list, WarbandMenuController wmc)
    {
        try
        {
            if (list == null || wmc == null || wmc.Warband == null) return list;
            Warband w = wmc.Warband;
            list.RemoveAll(x => x != null && x.unit != null && IsPersona(x.unit) && !x.unit.UnitSave.isOutsider &&
                (PlayerOff(VolOf((int)x.unit.Id)) || w.Rank < PERSONA_WARBAND_RANK || w.Units.Exists(o => o != null && o != x.unit && (int)o.Id == (int)x.unit.Id)));
        }
        catch (Exception e) { Debug.LogError("[Personae] persona hire filter failed: " + e); }
        return list;
    }

    // ---- the effects the mod's code drives scale with the tier too (classes/tiers.py uses the same numbers)
    static readonly float[] TIER_POWER = { 0f, 0.40f, 0.60f, 0.80f, 1f };
    public static float PersonaPower(Unit u) { return TIER_POWER[PersonaTier(u)]; }
    public static int PScale(int v, Unit u)
    {
        float f = PersonaPower(u); if (v == 0 || f >= 1f) return v;
        int r = Math.Max(1, (int)(Math.Abs(v) * f + 0.5f)); return v > 0 ? r : -r;
    }
    // a roll lo..hiExcl-1 whose ends scale with the Persona's tier
    public static int PRand(Unit src, int lo, int hiExcl)
    {
        int a = PScale(lo, src), b = PScale(hiExcl - 1, src);
        return PandoraSingleton<MissionManager>.Instance.NetworkTyche.Rand(a, Math.Max(a, b) + 1);
    }
    // a raised cap: from the game's own maximum up to ours with the tier
    public static int TCap(int cap, int baseMax, Unit u)
    {
        if (cap <= baseMax || LiteFor(u)) return baseMax;   // v199: Lite keeps the common limits
        return baseMax + (int)Math.Round((cap - baseMax) * PersonaPower(u), MidpointRounding.AwayFromZero);
    }

    // ---- v100: AI Personae (optional add-on: StreamingAssets/personae/ai_full.txt). An AI warband of rank 5+ may
    // draw a Persona of its own faction; never one the player has anywhere in his roster, never two of the same.
    static readonly Dictionary<int, int> PERSONA_BASE_CLASS = new Dictionary<int, int> { { 150, 7 }, { 151, 8 }, { 152, 12 }, { 153, 98 }, { 154, 98 } };
    static readonly HashSet<int> aiPicked = new HashSet<int>();
    // v294: AI Personae never take a slot the game draws for its own units: they are not in its pool at all. Once the
    // warband is built, those that come are ADDED to it (Opposition.cs, OppRun), at the rank of its best hero. Who comes:
    // the eligible ones (Skaven warband of rank 5+, AI mode on, never one you own) in a random order; the first on
    // AI_PERSONA_FIRST %, each further one on AI_PERSONA_MORE % while the one before came. Bonds (shared registry, any
    // volume may add pairs; e.g. Gotrek and Felix): when one of a bonded pair comes, the other comes too on
    // AI_BOND_CHANCE %, on top of the chain.
    public const int AI_PERSONA_FIRST = 15, AI_PERSONA_MORE = 60, AI_BOND_CHANCE = 75;
    public static readonly Dictionary<int, int[]> PERSONA_BONDS = new Dictionary<int, int[]> { { 151, new[] { 152 } }, { 152, new[] { 151 } } };
    static int aiPersonaSlots;
    static float aiGenUntil = -1f;
    static string PersonaDir { get { return DPRoot + "personae/"; } }
    public static void PersonaAIPool(List<UnitData> pool, WarbandId wid, int warRank)
    {
        try
        {
            aiPicked.Clear(); aiGenUntil = -1f; aiPersonaSlots = 0;
            if (pool != null && System.IO.File.Exists(PersonaDir + TEST_ENEMY_FILE)) { PersonaAITestPool(pool, wid); return; }
            // v294: otherwise the game's pool stays its own: AI Personae are added after the warband is built (PersonaAIDraw)
        }
        catch (Exception e) { Debug.LogError("[Personae] persona AI pool failed: " + e); }
    }
    // v175: TEST SWITCH (StreamingAssets/personae/test_enemy_personae.txt; off when the file is absent).
    // Every AI warband, of any faction and any rank, is led by an enemy Snikch, and the other Personae may fill its
    // hero slots, even the ones in the player's own roster. Meant only for testing Persona against Persona.
    public const string TEST_ENEMY_FILE = "test_enemy_personae.txt";
    static void PersonaAITestPool(List<UnitData> pool, WarbandId wid)
    {
        DataFactory df = PandoraSingleton<DataFactory>.Instance;
        UnitData snikch = df.InitData<UnitData>(CLASS_SNIKCH);
        if (snikch == null) { Log("persona AI TEST: Snikch's unit data missing, test switch ignored"); return; }
        int leaders = pool.RemoveAll(x => x != null && x.UnitTypeId == UnitTypeId.LEADER && (int)x.Id != CLASS_SNIKCH);
        int added = 0;
        foreach (int cls in PERSONAE.Keys)
        {
            if (pool.Exists(x => x != null && (int)x.Id == cls)) continue;
            UnitData d = cls == CLASS_SNIKCH ? snikch : df.InitData<UnitData>(cls);
            if (d == null) continue;
            pool.Add(d); added++;
        }
        aiGenUntil = Time.realtimeSinceStartup + 60f; aiPersonaSlots = 99;   // the test: every Persona may join
        Log("persona AI TEST (" + TEST_ENEMY_FILE + "): this " + wid + " warband is led by an enemy Snikch (" + leaders + " own leader(s) set aside); " + added + " Personae in its pool");
    }
    // v177: an AI Persona always wears his own look: the skin and parts of the Persona as he is known (the colour
    // preset each was given), never the parts and colours the enemy warband rolled for its recruits. In the
    // enemy-Personae test he is also the player's own Persona's equal: same characteristics, rank, skills and kit.
    static readonly Dictionary<int, string> PERSONA_LOOK = new Dictionary<int, string>
    {
        { 150, "skinblack|19200|HELMET=-1 HEAD=-1 BODY=0 ARMR=2 HANDR=0 ARML=2 HANDL=0 LEGR=1 LEGL=1 LLEGR=1 GEAR_HELMET=-1 GEAR_HEAD=1 GEAR_BACK=1 EARMR=-1" },
        { 151, "skingrey_pimple|19456|HELMET=-1 HEAD=-1 BODY=-1 ARMR=-1 HANDR=-1 ARML=-1 HANDL=-1 LEGR=-1 LEGL=-1 LLEGR=-1 GEAR_HEAD=0 GEAR_NECK=-1 GEAR_BACK=-1 GEAR_BELT=-1 EARMR=-1 GEAR_LOIN=-1" },
        { 152, "skinstitch|19712|HEAD=-1 BODY=-1 ARMR=-1 HANDR=-1 ARML=-1 HANDL=-1 LEGR=-1 LEGL=-1 LLEGR=-1 GEAR_HELMET=-1 GEAR_HEAD=0 GEAR_BACK=-1 EARMR=-1 GEAR_LOIN=2 GEAR_ARMR=0 GEAR_ARML=0" },
        { 153, "skinbrown_pimple|19968|HELMET=-1 HEAD=-1 BODY=-1 ARMR=0 HANDR=0 ARML=0 HANDL=0 LEGR=0 LEGL=0 LLEGR=0 GEAR_HEAD=1 GEAR_BACK=0 GEAR_BELT=0 GEAR_LOIN=0 GEAR_ARMR=-1 GEAR_ARML=-1" },
        { 154, "skinblack_pimple|20224|HELMET=-1 HEAD=-1 BODY=-1 ARMR=0 HANDR=0 ARML=0 HANDL=0 LEGR=0 LEGL=0 LLEGR=0 GEAR_HEAD=0 GEAR_BACK=0 GEAR_BELT=0 GEAR_LOIN=0 GEAR_ARMR=-1 GEAR_ARML=-1" },
    };
    // v223: the Persona's own look (skin, parts, colour preset) as a save change; false if he has none
    public static bool PersonaApplyLook(UnitSave us)
    {
        string look;
        if (us == null || us.stats == null || !PERSONA_LOOK.TryGetValue(us.stats.id, out look)) return false;
        string[] p = look.Split('|');
        int preset = int.Parse(p[1]);
        var parts = us.customParts != null ? new Dictionary<BodyPartId, KeyValuePair<int, int>>(us.customParts) : new Dictionary<BodyPartId, KeyValuePair<int, int>>();
        foreach (BodyPartId b in new List<BodyPartId>(parts.Keys)) parts[b] = new KeyValuePair<int, int>(-1, preset);   // unlisted parts: his default model
        foreach (string kv in p[2].Split(' '))
        {
            string[] a = kv.Split('=');
            try { parts[(BodyPartId)Enum.Parse(typeof(BodyPartId), a[0])] = new KeyValuePair<int, int>(int.Parse(a[1]), preset); } catch { }
        }
        us.skinColor = p[0]; us.customParts = parts;
        return true;
    }
    // hook: HideoutCustomization.SelectUnit end: a Persona's colour presets start with "his own look", which puts
    // back his skin, his parts and his colours together (listed first, so it is the one offered by default)
    static readonly System.Reflection.FieldInfo fiPresets = typeof(HideoutCustomization).GetField("presetsData", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
    const string OWN_LOOK = "_own_look";
    public static void PersonaLookPresets(HideoutCustomization hc, UnitMenuController ctrlr)
    {
        try
        {
            if (ctrlr == null || ctrlr.unit == null || !PERSONAE.ContainsKey((int)ctrlr.unit.Id) || !PERSONA_LOOK.ContainsKey((int)ctrlr.unit.Id)) return;
            var list = fiPresets.GetValue(hc) as List<ColorPresetData>;
            if (list == null || list.Exists(x => x != null && x.Name != null && x.Name.EndsWith(OWN_LOOK))) return;
            var d = new ColorPresetData();
            typeof(ColorPresetData).GetProperty("Id").GetSetMethod(true).Invoke(d, new object[] { (ColorPresetId)(int.Parse(PERSONA_LOOK[(int)ctrlr.unit.Id].Split('|')[1]) >> 8) });
            typeof(ColorPresetData).GetProperty("Name").GetSetMethod(true).Invoke(d, new object[] { "ska_" + PERSONAE[(int)ctrlr.unit.Id].key + OWN_LOOK });
            typeof(ColorPresetData).GetProperty("WarbandId").GetSetMethod(true).Invoke(d, new object[] { ctrlr.unit.WarbandId });
            list.Insert(0, d);
        }
        catch (Exception e) { Debug.LogError("[Personae] own-look preset failed: " + e); }
    }
    // hook: HideoutCustomization.OnPresetChanged start: picking "his own look" also restores his skin and parts
    // (the game then lays the colour preset over them as usual)
    public static void PersonaLookPick(HideoutCustomization hc, int index)
    {
        try
        {
            var list = fiPresets.GetValue(hc) as List<ColorPresetData>;
            if (list == null || index < 0 || index >= list.Count || list[index].Name == null || !list[index].Name.EndsWith(OWN_LOOK)) return;
            UnitMenuController c = PandoraSingleton<HideoutManager>.Instance.currentUnit;
            if (c == null || c.unit == null || !PersonaApplyLook(c.unit.UnitSave)) return;
            c.RefreshBodyParts();
            Log("persona " + PERSONAE[(int)c.unit.Id].key + ": back in his own look");
        }
        catch (Exception e) { Debug.LogError("[Personae] own-look pick failed: " + e); }
    }
    static readonly System.Reflection.MethodInfo miClone = typeof(object).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
    // hook: WarbandMenuController(WarbandSave) start
    public static void PersonaAIMirror(WarbandSave save)
    {
        try
        {
            if (save == null || save.units == null || aiGenUntil < 0f || Time.realtimeSinceStartup > aiGenUntil) return;
            bool test = System.IO.File.Exists(PersonaDir + TEST_ENEMY_FILE);
            Dictionary<int, UnitSave> mine = new Dictionary<int, UnitSave>();
            HideoutManager hm = PandoraSingleton<HideoutManager>.Instance;
            if (test && hm != null && hm.WarbandCtrlr != null && hm.WarbandCtrlr.Warband != null)
                foreach (Unit o in hm.WarbandCtrlr.Warband.Units) if (o != null && o.UnitSave != null && PERSONAE.ContainsKey((int)o.Id)) mine[(int)o.Id] = o.UnitSave;
            foreach (UnitSave us in save.units)
            {
                if (us == null || us.stats == null || !PERSONAE.ContainsKey(us.stats.id)) continue;
                int cls = us.stats.id;
                UnitSave src;
                if (mine.TryGetValue(cls, out src) && src != us)
                {
                    us.attributes = new Dictionary<AttributeId, int>(src.attributes);
                    us.xp = src.xp; us.rankId = src.rankId;
                    us.spells = new List<SkillId>(src.spells); us.activeSkills = new List<SkillId>(src.activeSkills);
                    us.passiveSkills = new List<SkillId>(src.passiveSkills); us.consumableSkills = new List<SkillId>(src.consumableSkills);
                    us.mutations = new List<MutationId>(); us.injuries = new List<InjuryId>();
                    us.items = new List<ItemSave>();
                    foreach (ItemSave it in src.items) us.items.Add(it == null ? null : (ItemSave)miClone.Invoke(it, null));
                    Log("persona AI: the enemy " + PERSONAE[cls].key + " matches yours (rank " + src.rankId + ", " + src.activeSkills.Count + " skills, " + src.items.Count + " item slots)");
                }
                // v223: always his own look as he is known, never the player's recoloured copy
                if (PersonaApplyLook(us)) Log("persona AI: the enemy " + PERSONAE[cls].key + " wears his own look");
            }
        }
        catch (Exception e) { Debug.LogError("[Personae] persona AI mirror failed: " + e); }
    }
    // Unit constructor (before the tier sync): while an AI warband is being drawn, a Persona past the warband's share
    // (test switch only), or a second copy, becomes the plain unit he was made from
    static void PersonaAIDedupe(UnitSave us)
    {
        if (aiGenUntil < 0f || us == null || us.stats == null || !string.IsNullOrEmpty(us.stats.name)) return;
        if (Time.realtimeSinceStartup > aiGenUntil) { aiGenUntil = -1f; aiPicked.Clear(); return; }
        int cls = us.stats.id, plain;
        if (!PERSONA_BASE_CLASS.TryGetValue(cls, out plain)) return;
        if (!aiPicked.Contains(cls) && aiPicked.Count < aiPersonaSlots) { aiPicked.Add(cls); Log("persona AI: " + PERSONAE[cls].key + " joins the enemy"); return; }
        bool twice = aiPicked.Contains(cls);
        us.stats.id = plain; Log("persona AI: " + (twice ? "a second " : "") + PERSONAE[cls].key + " became a plain unit" + (twice ? "" : " (Personae are rare: " + aiPicked.Count + " of " + aiPersonaSlots + " already here)"));
    }
}
