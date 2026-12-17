// v159: the Personae texts quote their numbers live, so a change to a stat or ability can never leave a tooltip behind.
// A text carries tokens instead of numbers, and the hook at the end of LocalizationManager.GetStringById fills them
// in from the game's own data, for whichever tier copy (skill/item/enchantment) the key belongs to:
//   [[a:NAME]] / [[u:NAME]]     the key's own skill, item (at the key's quality) or enchantment attribute, signed / unsigned
//   [[ea:ID:NAME]] / [[eu:..]]  an enchantment's attribute (ID = original 17xx id; the tier copy is used automatically)
//   [[ed:ID]] [[edur:ID]]       an enchantment's damage per turn (lo-hi) / duration
//   [[w]] [[wc]]                the skill's damage / wound cost (lo-hi)
//   [[rng]] [[rad]] [[op]] [[sp]]  the skill's range, radius, Offense and Strategy Point cost; [[zdur]] its zone's duration
//   [[c:NAME]]                  a number that lives in the mod's code: the CODE table below. The code reads the same
//                               entry, so changing it here changes the rule and its text together.
// textgen/check.py runs in the build: it renders every Persona text from the database and this table and fails on any
// token it cannot fill.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

public static partial class DramatisPersonae
{
    // lo, hi (inclusive), scaled with the Persona's tier like the database tiers are
    public class TV { public int lo, hi; public bool scaled; public TV(int l, int h, bool s) { lo = l; hi = h; scaled = s; } }
    // CODE TABLE (parsed by textgen/check.py: keep one entry per line)
    public static readonly Dictionary<string, TV> CODE = new Dictionary<string, TV>
    {
        { "harness_regen", new TV(30, 40, true) },      // Moulder's Iron Harness: wounds regained each turn
        { "filth_regen", new TV(13, 17, true) },        // Warpfilth Anointing: wounds regained each turn (v250: x his arcane bonus = half of Skrolk's Fleshy Abundance per ally)
        { "children_heal", new TV(20, 30, true) },       // Skrolk's Children of Nurgle: wounds mended per spell
        { "fleshy_regen", new TV(20, 30, true) },       // Fleshy Abundance: wounds regained each turn
        { "robes_regen", new TV(10, 15, true) },        // Pestilent Robes (Rot Sustains): wounds regained each turn
        { "censer_dmg", new TV(12, 18, true) },         // Plague Censer: poison damage to each enemy near him
        { "backfire_dmg", new TV(15, 25, false) },      // Overcharged Round backfire damage
        { "backfire_chance", new TV(10, 10, false) },   // Overcharged Round backfire chance (%)
        { "stab_terror", new TV(15, 15, true) },
        { "stab_big_hp", new TV(1500, 1500, false) },     // Shadow Stab: above this many wounds a mark may keep a sliver of life
        { "stab_big_left", new TV(2, 2, false) },         // ...at most this % of his wounds per tier (most often none)
        { "stab_step_hp", new TV(500, 500, false) },      // Shadow Stab: each this many wounds more is one more tier
        { "stab_immune_hp", new TV(3000, 3000, false) },  // Shadow Stab: above this many wounds one stab never ends him (at least 1% kept)
        { "veil_sight_floor", new TV(1, 1, false) },      // stealth: every foe's least chance to spot a stealthed unit each turn (%)        // Shadow Stab: Terror test penalty (%)
        { "veil_sight_cap", new TV(10, 10, false) },
        { "persona_poison_resist", new TV(40, 40, false) }, // v224: the most a Persona's poison resistance counts against another Persona's poison (%)
        { "stealth_keep_range", new TV(50, 50, false) }, // v219: a legend searches for a veiled foe only within this % of his sight    // Shadow Veil: a legend's best chance to glimpse him (%)
        { "legend_hero_wounds", new TV(330, 330, false) },  // v193 Living Legend: one tabletop Wound = a vanilla hero's wounds at the top rank
        { "legend_w_snikch", new TV(30, 30, false) },      // tabletop Wounds x10 (Snikch 2 -> 3: as tough as Thanquol)
        { "legend_w_thanquol", new TV(30, 30, false) },
        { "legend_w_skrolk", new TV(35, 35, false) },      // 3 -> 3.5: the tankiest of the three
        { "legend_w_boneripper", new TV(50, 50, false) },  // 3 + 2: the bodyguard
        { "legend_w_kratch", new TV(20, 20, false) },
        // v202 rating: legend factor x100, from tools/rating_model.py (worth in maxed vanilla heroes x a vanilla hero's
        // rating / his own base rating at level 10, both read from the game). Worth: Snikch 8.1, Thanquol 6.3,
        // Skrolk 5.9, Boneripper 5.6 (v279 Warpfire Cestus: 5.63, factor 4.09), Kratch 3.2.
        { "rating_x_snikch", new TV(550, 550, false) },
        { "rating_x_thanquol", new TV(450, 450, false) },
        { "rating_x_skrolk", new TV(450, 450, false) },
        { "rating_x_boneripper", new TV(410, 410, false) },
        { "rating_x_kratch", new TV(275, 275, false) },
        // v198 chronicle (Persona highlights)
        { "chron_per_battle", new TV(2, 2, false) },       // highlights kept per Persona per battle, rarest first
        { "chron_vet_per_battle", new TV(2, 2, false) },
        { "chron_deeds_per_battle", new TV(2, 2, false) },   // v308: deed lines kept per warrior per battle, the greatest first
        { "chron_deed_haul", new TV(3, 3, false) },          // v308: enemies out of action in one battle for a "red day" line
        { "chron_deed_rank_gap", new TV(3, 3, false) },      // v308: ranks a felled foe must stand above him for a "giant" line   // v301: lines kept per vanilla hero per battle (one per Persona met), the greatest deed first
        { "chron_multi", new TV(3, 3, false) },            // foes out of action from one action
        { "chron_multi_thanquol", new TV(4, 4, false) },   // the same for the Grey Seer
        { "chron_long_shot", new TV(22, 22, false) },      // Kratch: a hero or better taken out from this far (m)
        { "chron_hero_shots", new TV(3, 3, false) },       // Kratch: heroes or better shot down in one battle
        { "chron_near_certain", new TV(85, 85, false) },   // a blow at this chance or more that misses one of ours
        { "chron_near_misses", new TV(3, 3, false) },      // ...this many times in a battle
        { "chron_last_breath", new TV(5, 5, false) },      // ends the battle standing on this much of his wounds (%)
        { "chron_ghost_kills", new TV(3, 3, false) },      // Snikch: untouched all battle, this many taken out
        { "chron_bulwark", new TV(60, 60, false) },        // Boneripper: share of his wounds lost while the master stays up (%)
        { "chron_plague", new TV(5, 5, false) },           // Skrolk: enemies touched by his plagues in one battle
        { "veil_sight_cap_kin", new TV(20, 20, false) },  // Shadow Calls to Shadow: a shadow-walker's best chance to glimpse him (%)
        { "bodyguard_range", new TV(8, 8, false) },
        { "bodyguard_soak", new TV(10, 10, false) },   // v394: % of a blow Boneripper shrugs off when he takes it for Thanquol
        { "dull_int", new TV(3, 3, false) },            // v310 Boneripper: Intelligence (a living rat ogre has 5)
        { "dull_ld", new TV(18, 18, false) },           // v310 Boneripper: Leadership
        { "dull_old_int", new TV(25, 25, false) },      // v310 Boneripper: the legend Intelligence whose magic/stun resistance he keeps
        { "slave_shield_range", new TV(3, 3, false) },   // v248: Slave Shield: metres to the ally who takes the blow (v394: 3, past the 2.15 m melee reach)     // Boneripper's Bodyguard: metres from Thanquol
        { "censer_range", new TV(2, 2, false) },        // Plague Censer reach (m)
        { "children_range", new TV(4, 4, false) },      // Children of Nurgle reach (m)
        { "vantage_height", new TV(2, 2, false) },      // Kratch's Vantage: metres above the target
    };
    // per-tier values (index = tier 1..4)
    public static readonly Dictionary<string, int[]> CODE_TIER = new Dictionary<string, int[]>
    {
        { "bellow_radius", new[] { 0, 5, 6, 7, 8 } },   // Bellow of the Pits reach (m)
        { "bellow_penalty", new[] { 0, 5, 10, 15, 20 } },  // Bellow of the Pits Leadership penalty (%)
        { "slave_shield_blows", new[] { 0, 1, 1, 2, 3 } },   // v393: Slave Shield: blows turned onto an ally per Thanquol turn (Boneripper included)
    };

    static int ScaleT(int v, int tier)
    {
        float f = TIER_POWER[Mathf.Clamp(tier, 1, 4)]; if (v == 0 || f >= 1f) return v;
        int r = Math.Max(1, (int)(Math.Abs(v) * f + 0.5f)); return v > 0 ? r : -r;
    }
    // the code side: a roll over a CODE range for this unit's tier
    public static int CRand(Unit u, string name)
    {
        TV t = CODE[name];
        if (!t.scaled) return UnityEngine.Random.Range(t.lo, t.hi + 1);
        return PRand(u, t.lo, t.hi + 1);
    }
    public static int CVal(Unit u, string name) { TV t = CODE[name]; return t.scaled ? PScale(t.lo, u) : t.lo; }
    public static int CTier(Unit u, string name) { return CODE_TIER[name][PersonaTier(u)]; }

    // ---------------------------------------------------------------- the text side
    static readonly Dictionary<string, string> locFilled = new Dictionary<string, string>();
    static readonly Regex TOKEN = new Regex(@"\[\[([a-z]+)(?::([^\]]+))?\]\]");
    static Dictionary<string, AttributeId> attrByName;
    static Dictionary<string, int> skillByName, itemByName, enchByName;
    static int locFillLogs;

    static void LocMaps()
    {
        if (attrByName != null) return;
        DataFactory df = PandoraSingleton<DataFactory>.Instance;
        attrByName = new Dictionary<string, AttributeId>();
        foreach (AttributeData a in df.InitData<AttributeData>()) attrByName[a.Name.ToLowerInvariant()] = a.Id;
        skillByName = new Dictionary<string, int>();
        foreach (SkillData s in df.InitData<SkillData>())
        {
            string n = s.Name.ToLowerInvariant(); int id = (int)s.Id;
            int old; if (!skillByName.TryGetValue(n, out old) || (id >= 1700 && id <= 1799)) skillByName[n] = id;   // the original, not a tier copy
        }
        itemByName = new Dictionary<string, int>();
        foreach (ItemData i in df.InitData<ItemData>()) itemByName[i.Name.ToLowerInvariant()] = (int)i.Id;
        enchByName = new Dictionary<string, int>();
        foreach (EnchantmentData e in df.InitData<EnchantmentData>()) enchByName[e.Name.ToLowerInvariant()] = (int)e.Id;
    }

    static int TierOfId(int id) { return (id >= 2700 && id < 9800) ? id / 1000 - 1 : 4; }

    // key -> what it describes: kind 's' skill, 'i' item (quality q), 'e' enchantment
    static bool LocContext(string key, out char kind, out int id, out int q)
    {
        kind = ' '; id = 0; q = 0;
        string k = key.ToLowerInvariant();
        if (k.EndsWith("_hideout")) k = k.Substring(0, k.Length - 8);
        if (k.StartsWith("skill_desc_"))
        {
            string r = k.Substring(11);
            if (int.TryParse(r, out id)) { kind = 's'; return true; }
            if (skillByName.TryGetValue(r, out id)) { kind = 's'; return true; }
            return false;
        }
        if (k.StartsWith("item_desc_"))
        {
            string r = k.Substring(10);
            string[] quals = { "_normal", "_good", "_best" };
            for (int i = 0; i < 3; i++)
                if (r.EndsWith(quals[i]) && itemByName.TryGetValue(r.Substring(0, r.Length - quals[i].Length), out id)) { kind = 'i'; q = i + 1; return true; }
            return false;
        }
        if (k.StartsWith("enchant_desc_") && (int.TryParse(k.Substring(13), out id) || enchByName.TryGetValue(k.Substring(13), out id))) { kind = 'e'; return true; }
        return false;
    }

    static int SumAttr<T>(List<T> rows, Func<T, AttributeId> a, Func<T, int> m, AttributeId want, out bool found)
    {
        int s = 0; found = false;
        foreach (T r in rows) if (a(r) == want) { s += m(r); found = true; }
        return s;
    }
    static string Signed(int v) { return v > 0 ? "+" + v : v.ToString(); }
    static int EnchTierId(int baseId, int tier) { return EnchTiered(baseId) ? TID(baseId, tier) : baseId; }

    static string Fill(Match mt, char kind, int id, int q)
    {
        DataFactory df = PandoraSingleton<DataFactory>.Instance;
        string op = mt.Groups[1].Value, arg = mt.Groups[2].Value;
        int tier = TierOfId(id);
        bool f;
        switch (op)
        {
            case "a": case "u":
            {
                AttributeId at = attrByName[arg];
                int v;
                // untriggered rows add up; a bonus that only applies on given actions is quoted once
                if (kind == 's')
                {
                    var rows = df.InitData<SkillAttributeData>("fk_skill_id", id.ToString());
                    v = SumAttr(rows.FindAll(r => r.UnitActionIdTrigger == UnitActionId.NONE && r.SkillIdTrigger == SkillId.NONE), r => r.AttributeId, r => r.Modifier, at, out f);
                    if (!f) { var t = rows.Find(r => r.AttributeId == at); if (t != null) { v = t.Modifier; f = true; } }
                }
                else if (kind == 'i')
                {
                    var rows = df.InitData<ItemAttributeData>("fk_item_id", id.ToString(), "fk_item_quality_id", q.ToString());
                    v = SumAttr(rows.FindAll(r => r.UnitActionIdTrigger == UnitActionId.NONE && r.SkillIdTrigger == SkillId.NONE), r => r.AttributeId, r => r.Modifier, at, out f);
                    if (!f) { var t = rows.Find(r => r.AttributeId == at); if (t != null) { v = t.Modifier; f = true; } }
                }
                else v = SumAttr(df.InitData<EnchantmentJoinAttributeData>("fk_enchantment_id", id.ToString()), r => r.AttributeId, r => r.Modifier, at, out f);
                if (!f) throw new Exception("no " + arg);
                return op == "a" ? Signed(v) : Math.Abs(v).ToString();
            }
            case "ea": case "eu":
            {
                string[] p = arg.Split(':');
                int e = EnchTierId(int.Parse(p[0]), tier);
                int v = SumAttr(df.InitData<EnchantmentJoinAttributeData>("fk_enchantment_id", e.ToString()), r => r.AttributeId, r => r.Modifier, attrByName[p[1]], out f);
                if (!f) throw new Exception("no " + arg);
                return op == "ea" ? Signed(v) : Math.Abs(v).ToString();
            }
            case "ed": { EnchantmentData e = df.InitData<EnchantmentData>(EnchTierId(int.Parse(arg), tier)); return e.DamageMin + "-" + (e.DamageMax - 1); }
            case "edur": { EnchantmentData e = df.InitData<EnchantmentData>(EnchTierId(int.Parse(arg), tier)); return e.Duration.ToString(); }
            case "edurm": { EnchantmentData e = df.InitData<EnchantmentData>(EnchTierId(int.Parse(arg), tier)); return (e.Duration - 1).ToString(); }   // v162: turns a block lasts after the turn it lands
            case "eng": return df.InitData<SkillData>(id).NotEngaged ? ENG_NO : ENG_YES;   // v162
            case "d": { EnchantmentData e = df.InitData<EnchantmentData>(id); return e.DamageMin + "-" + (e.DamageMax - 1); }
            case "dur": { EnchantmentData e = df.InitData<EnchantmentData>(id); return e.Duration.ToString(); }
            case "w": { SkillData s = df.InitData<SkillData>(id); return s.WoundMin + "-" + s.WoundMax; }
            case "wc": { SkillData s = df.InitData<SkillData>(id); return s.WoundsCostMin + "-" + s.WoundsCostMax; }
            case "zdur": return df.InitData<ZoneAoeData>((int)df.InitData<SkillData>(id).ZoneAoeId).Duration.ToString();
            case "rng": return df.InitData<SkillData>(id).Range.ToString();
            case "rad": return df.InitData<SkillData>(id).Radius.ToString();
            case "op": return df.InitData<SkillData>(id).OffensePoints.ToString();
            case "sp": return df.InitData<SkillData>(id).StrategyPoints.ToString();
            case "c":
            {
                int[] tv;
                if (CODE_TIER.TryGetValue(arg, out tv)) return tv[tier].ToString();
                TV t = CODE[arg];
                int lo = t.scaled ? ScaleT(t.lo, tier) : t.lo, hi = t.scaled ? ScaleT(t.hi, tier) : t.hi;
                return lo == hi && t.lo == t.hi ? lo.ToString() : lo + "-" + hi;
            }
        }
        throw new Exception("unknown token " + op);
    }

    // hook: return of LocalizationManager.GetStringById2(string key, params)
    public const string ENG_NO = "Cannot be drawn while engaged.";
    public const string ENG_YES = "At the height of his art he can draw it even in the thick of melee.";
    static readonly Regex ONE_TURN = new Regex(@"(?<![\d.])1((?:</color>)?) turns\b");
    // v326: the game prints "++key" when a text's format fails, e.g. "retro_critical" ("{0} critical") handed an empty damage
    // text by a hit that takes its mark straight Out of Action (Shadow Stab): show the plain words instead
    static bool locHoleBusy;
    static string LocHole(string s, string key)
    {
        if (locHoleBusy || s == null || key == null || s != "++" + key) return s;
        try
        {
            locHoleBusy = true;
            string raw = PandoraSingleton<LocalizationManager>.Instance.GetStringById(key);
            if (raw == null || raw.StartsWith("++")) return s;
            string t = System.Text.RegularExpressions.Regex.Replace(raw, @"\{\d+\}", "").Trim();
            if (t.Length == 0) return s;
            if (locHoleLogs++ < 10) Log("text hole filled: " + key + " -> '" + t + "'");
            try { TestSeen("text_hole"); } catch { }
            return t;
        }
        catch { return s; }
        finally { locHoleBusy = false; }
    }
    static int locHoleLogs;
    public static string LocFill(string s, string key)
    {
        s = LocHole(s, key);
        s = LiteText(s);   // v199
        if (s == null || key == null || s.IndexOf("[[", StringComparison.Ordinal) < 0) return s;
        string done;
        if (locFilled.TryGetValue(key, out done)) return done;
        try
        {
            if (!PandoraSingleton<DataFactory>.Exists()) return s;
            LocMaps();
            char kind; int id, q;
            bool ctx = LocContext(key, out kind, out id, out q);
            string r = TOKEN.Replace(s, mt =>
            {
                try
                {
                    if (!ctx && mt.Groups[1].Value != "c") throw new Exception("no skill, item or enchantment for this key");
                    return Fill(mt, kind, id, q);
                }
                catch (Exception e)
                {
                    if (locFillLogs++ < 20) Log("text numbers: " + key + " " + mt.Value + " failed: " + e.Message);
                    return "?";
                }
            });
            r = ONE_TURN.Replace(r, "1$1 turn");   // v213: a live number of 1 reads "1 turn", not "1 turns"
            locFilled[key] = r;
            return r;
        }
        catch (Exception e) { if (locFillLogs++ < 20) Debug.LogError("[Personae] text numbers " + key + ": " + e); return s; }
    }
}
