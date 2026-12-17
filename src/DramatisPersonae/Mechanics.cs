// v246: shared mechanic registries (MECHANICS.md table B). Each mechanic is keyed on what the character carries or
// has learned, never on who he is: any character of any volume that registers here (or simply carries the item /
// knows the skill) gets the same rules, visuals and combat-log lines, even with every Vol. 1 Persona switched off.
//   GUARDS   a skill that shields a ward standing near (Boneripper's Bodyguard of the Grey Seer)
//   REGENS   an item that mends its bearer at the start of his turn (Iron Harness, Pestilent Robes)
//   AURAS    an item that hurts every foe near its bearer at the start of his turn (Plague Censer)
//   ON_HURT  an item that gives its bearer a state when he takes melee damage (Warpstone Collar)
//   ON_HIT   a weapon that leaves a state on the foe it wounds in melee (Warpfire Cestus: a warpfire burn)
//   GOADS    a skill that forces foes who fail a Leadership test to fight the user (Bellow of the Pits), see Bellow.cs
//   SWEEPS   an item that gives a free Perception sweep each turn, foes found glow (Warp-Lens Goggles), see Gloomsight.cs
//   SWEEP_SKILLS  the same from a passive skill, quiet (Shadow-Wrapped: The Assassin's Instincts), see Gloomsight.cs
//   MUZZLES  a weapon whose user sights from its muzzle, past cover (Gloomsting's Long Barrel), see LongBarrel.cs
//   AMMO     skills whose rounds are counted and paid for from the warband's stash (Gloomsting), see KratchAmmo.cs
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    // ---------------------------------------------------------------- definitions
    public class GuardDef
    {
        public int enchant; public string rangeKey; public Func<Unit, bool> ward, bearer;
        public Func<UnitController, string> line;
    }
    public class RegenDef { public string code; public Func<Unit, int, string> line; }
    public class AuraDef { public string rangeKey, dmgKey, fx; public Func<Unit, int, string> line; }
    public class HurtDef { public int enchant; public Func<Unit, string> line; }
    public class HitDef { public int enchant; public string fx; public Func<UnitController, UnitController, string> line; }
    public class GoadDef { public int enchant; public string radiusKey, penaltyKey, name, statusName; }
    public class SweepDef { public string name, offFile; public bool kratchEye, quiet; }   // kratchEye: the beam starts at his telescope-eye (EYE_TIP); quiet: no beam, no sound (v319)
    public class MuzzleDef { public string reachKey; public float reach; }
    public class AmmoDef { public int weapon; public bool backfire; }
    public class ShieldDef { public string rangeKey; public Func<UnitController, UnitController, string> guardLine, allyLine; }

    // ---------------------------------------------------------------- the registries (skill / item -> rule)
    public static readonly Dictionary<int, GuardDef> GUARDS = new Dictionary<int, GuardDef>
    {
        { BODYGUARD_SKILL, new GuardDef { enchant = BODYGUARD_ENCHANT, rangeKey = "bodyguard_range", ward = IsThanquol, bearer = IsBoneripper,
            line = uc => CN(uc) + " looms over his master: " + EnN(BODYGUARD_ENCHANT, "Bodyguard of the Grey Seer") + "." } },
    };
    public static readonly Dictionary<int, RegenDef> REGENS = new Dictionary<int, RegenDef>
    {
        { HARNESS_ITEM, new RegenDef { code = "harness_regen",
            line = (u, n) => CN(u) + ": " + EnN(1712, "Warpstone Drip") + " from the " + ItN(HARNESS_ITEM, "Iron Harness") + " mends " + n + " wounds." } },
        { SKROLK_ROBES, new RegenDef { code = "robes_regen",
            line = (u, n) => CN(u) + ": the " + ItN(SKROLK_ROBES, "Pestilent Robes") + " feed him, " + n + " wounds mended." } },
    };
    public static readonly Dictionary<int, AuraDef> AURAS = new Dictionary<int, AuraDef>
    {
        { SKROLK_CENSER, new AuraDef { rangeKey = "censer_range", dmgKey = "censer_dmg", fx = "fx_poison_hit_01",
            line = (u, n) => CN(u) + "'s " + ItN(SKROLK_CENSER, "Plague Censer") + " belches fumes: " + n + (n == 1 ? " enemy chokes." : " enemies choke.") } },
    };
    public static readonly Dictionary<int, HurtDef> ON_HURT = new Dictionary<int, HurtDef>
    {
        { COLLAR_ITEM, new HurtDef { enchant = PAIN_FURY_ENCHANT,
            line = u => CN(u) + "'s " + ItN(COLLAR_ITEM, "Warpstone Collar") + " bites deep: " + EnN(PAIN_FURY_ENCHANT, "Pain-Fed Fury") + ", harder blows through his next turn." } },
    };
    // v279: a weapon in the active hand that leaves its state on the foe it wounds in melee (refreshed by every wound;
    // the line is written when the foe catches it, not on every refresh)
    public const int CESTUS_ITEM = 1713, CESTUS_BURN = 1765;
    public static readonly Dictionary<int, HitDef> ON_HIT = new Dictionary<int, HitDef>
    {
        { CESTUS_ITEM, new HitDef { enchant = CESTUS_BURN, fx = "fx_poison_hit_01",
            line = (a, d) => CN(a) + "'s " + ItN(CESTUS_ITEM, "Warpfire Cestus") + " leaves " + CN(d) + " burning: " + EnN(CESTUS_BURN, "Cestus Warpfire") + "." } },
    };
    public static readonly Dictionary<int, GoadDef> GOADS = new Dictionary<int, GoadDef>
    {
        { BELLOW_SKILL, new GoadDef { enchant = GOADED_ENCHANT, radiusKey = "bellow_radius", penaltyKey = "bellow_penalty", name = "Bellow of the Pits", statusName = "Goaded" } },
    };
    public static readonly Dictionary<int, SweepDef> SWEEPS = new Dictionary<int, SweepDef>
    {
        { WARP_LENS, new SweepDef { name = "Warp-Lens Goggles", offFile = "Skaven/kratch/disable_gloomsight.txt", kratchEye = true } },
    };
    // v319: the same free sweep from a passive skill (an instinct, not a lens): quiet, no beam, the foes it finds show faintly
    public const int SHADOW_WRAPPED_SKILL = 1711;
    public static readonly Dictionary<int, SweepDef> SWEEP_SKILLS = new Dictionary<int, SweepDef>
    {
        { SHADOW_WRAPPED_SKILL, new SweepDef { name = "The Assassin's Instincts", offFile = "Skaven/snikch/disable_instincts.txt", quiet = true } },
    };
    public static readonly Dictionary<int, MuzzleDef> MUZZLES = new Dictionary<int, MuzzleDef>
    {
        { KRATCH_JEZZAIL, new MuzzleDef { reach = LONG_BARREL_REACH } },
    };
    public static readonly Dictionary<int, AmmoDef> AMMO = new Dictionary<int, AmmoDef>
    {
        { KRATCH_WARPFIRE_SKILL, new AmmoDef { weapon = KRATCH_JEZZAIL } },
        { KRATCH_OVERCHARGE_SKILL, new AmmoDef { weapon = KRATCH_JEZZAIL, backfire = true } },
    };

    // v248: once a turn, the first weapon hit that would land on the skill's holder lands on an ally instead: a guard who
    // guards him and stands within the guard's own reach first (Boneripper, Bodyguard), else the nearest ally within reach
    public const int SLAVE_SHIELD_SKILL = 1764;
    public static readonly Dictionary<int, ShieldDef> SHIELDS = new Dictionary<int, ShieldDef>
    {
        { SLAVE_SHIELD_SKILL, new ShieldDef { rangeKey = "slave_shield_range",
            guardLine = (g, m) => CN(g) + " hurls himself in front of his master and takes the blow meant for " + CN(m) + ": " + SkN(SLAVE_SHIELD_SKILL, "Slave Shield") + ".",
            allyLine = (a, m) => CN(m) + " drags " + CN(a) + " into the path of the blow: " + SkN(SLAVE_SHIELD_SKILL, "Slave Shield") + "." } },
    };

    // ---------------------------------------------------------------- lookups
    static int CarriedIn<T>(Unit u, Dictionary<int, T> reg, out T def)
    {
        def = default(T);
        if (u == null || u.Items == null) return 0;
        foreach (Item it in u.Items) if (it != null && reg.TryGetValue(B((int)it.Id), out def)) return B((int)it.Id);
        return 0;
    }
    static int KnownIn<T>(Unit u, Dictionary<int, T> reg, out T def)
    {
        def = default(T);
        if (u == null || u.PassiveSkills == null) return 0;
        foreach (SkillData sd in u.PassiveSkills) if (sd != null && reg.TryGetValue(B((int)sd.Id), out def)) return B((int)sd.Id);
        return 0;
    }
    static bool IsGoadEnch(int id) { foreach (GoadDef g in GOADS.Values) if (g.enchant == B(id)) return true; return false; }
    static bool IsGuardEnch(int id) { foreach (GuardDef g in GUARDS.Values) if (g.enchant == B(id)) return true; return false; }
    public static float BODYGUARD_RANGE { get { return CODE["bodyguard_range"].lo; } }

    // ---------------------------------------------------------------- start of every unit's turn (from FilthRegen)
    public static void MechanicsTurnStart(Unit u)
    {
        try
        {
            if (u == null || !PandoraSingleton<MissionManager>.Exists() || u.Status == UnitStateId.OUT_OF_ACTION) return;
            MissionManager mm = PandoraSingleton<MissionManager>.Instance;
            UnitController uc = mm.GetUnitController(u);
            shieldUsed.Remove(u);   // v248: a shield is ready again at the start of its holder's turn
            // every item that mends (one heal per item)
            if (u.Items != null)
                foreach (Item it in u.Items)
                {
                    RegenDef rd;
                    if (it == null || !REGENS.TryGetValue(B((int)it.Id), out rd) || u.CurrentWound >= u.Wound) continue;
                    int before = u.CurrentWound;
                    u.CurrentWound = before + CRand(u, rd.code);
                    int healed = u.CurrentWound - before;
                    if (uc != null && healed > 0) uc.ComputeDirectWound(-healed, true, uc, true);
                    Log("regen (" + rd.code + ") +" + healed);
                    if (healed > 0) CLog(rd.line(u, healed), uc);
                }
            if (uc == null) return;
            // every item that hurts foes near its bearer
            if (u.Items != null)
                foreach (Item it in u.Items)
                {
                    AuraDef ad;
                    if (it == null || !AURAS.TryGetValue(B((int)it.Id), out ad)) continue;
                    float range = CODE[ad.rangeKey].lo; int hit = 0;
                    foreach (UnitController e in new List<UnitController>(mm.GetAliveEnemies(u.warbandIdx)))
                    {
                        if (e == null || e.unit == null || e.unit.Status == UnitStateId.OUT_OF_ACTION) continue;
                        if (Vector3.Distance(e.transform.position, uc.transform.position) > range) continue;
                        e.ComputeDirectWound(CRand(u, ad.dmgKey), true, uc, false);
                        if (ad.fx != null) Fx(ad.fx, e.transform.position + Vector3.up * 1.0f);
                        hit++;
                    }
                    if (hit > 0) { Log("aura (" + ad.dmgKey + "): " + hit + " foes"); CLog(ad.line(u, hit), uc); }
                }
            // guards: in reach of a living ward -> the guard state, else it lapses (v333: also checked twice a second, GuardTick)
            GuardCheck(u, uc, mm);
        }
        catch (Exception ex) { Debug.LogError("[Personae] mechanics turn start failed: " + ex); }
    }

    // v333: the guard state follows the guard as he moves, not only at the start of his turn; the bearer is known by
    // the skill or by who he is (Boneripper is always the Grey Seer's bodyguard, whatever his skill list says)
    static float guardNext; static readonly HashSet<int> guardSaid = new HashSet<int>();
    static void GuardTick()
    {
        if (Time.unscaledTime < guardNext || !PandoraSingleton<MissionManager>.Exists()) return;
        guardNext = Time.unscaledTime + 0.5f;
        MissionManager mm = PandoraSingleton<MissionManager>.Instance;
        if (mm == null || mm.allUnitsList == null) return;
        foreach (UnitController uc in new List<UnitController>(mm.allUnitsList))
            if (uc != null && uc.unit != null && uc.unit.Status != UnitStateId.OUT_OF_ACTION) GuardCheck(uc.unit, uc, mm);
    }
    static bool GuardKnows(Unit u, KeyValuePair<int, GuardDef> g)
    {
        if (g.Value.bearer != null && g.Value.bearer(u)) return true;
        if (u.PassiveSkills != null) foreach (SkillData sd in u.PassiveSkills) if (sd != null && B((int)sd.Id) == g.Key) return true;
        return false;
    }
    static GuardDef GuardOf(Unit u) { if (u == null) return null; foreach (var g in GUARDS) if (GuardKnows(u, g)) return g.Value; return null; }
    static void GuardCheck(Unit u, UnitController uc, MissionManager mm)
    {
        if (u == null || uc == null) return;
        foreach (KeyValuePair<int, GuardDef> g in GUARDS)
        {
            if (!GuardKnows(u, g)) continue;
            float range = CODE[g.Value.rangeKey].lo; bool near = false;
            foreach (UnitController o in mm.allUnitsList)
            {
                if (o == null || o == uc || o.unit == null || o.unit.Status == UnitStateId.OUT_OF_ACTION || TeamOf(o) != TeamOf(uc) || !g.Value.ward(o.unit)) continue;
                if (Vector3.Distance(o.transform.position, uc.transform.position) <= range) { near = true; break; }
            }
            if (guardSaid.Add(uc.GetInstanceID()))
            {   // v334: once a battle per guard: who he watches and how far off the nearest one is
                float nd = -1f;
                foreach (UnitController o in mm.allUnitsList)
                    if (o != null && o != uc && o.unit != null && g.Value.ward(o.unit)) { float d = Vector3.Distance(o.transform.position, uc.transform.position); if (nd < 0f || d < nd) nd = d; }
                Log("guard " + g.Key + ": " + u.Name + " watches for his ward (reach " + range + " m, nearest " + (nd < 0f ? "none on the field" : nd.ToString("0.0") + " m") + ")");
            }
            bool has = HasTier(u, g.Value.enchant);
            if (near && !has)
            {
                u.AddEnchantment((EnchantmentId)TE(g.Value.enchant, u), u, false);
                Log("guard " + g.Key + " active (ward within " + range + " m)");
                CLog(g.Value.line(uc), uc); TestSeen("guard_on");
            }
            else if (!near && has) { RemoveTiers(u, g.Value.enchant); Log("guard " + g.Key + " lapsed (no ward within " + range + " m)"); }
        }
    }

    // ---------------------------------------------------------------- shields (ComputeWound start, via StabComputeWound)
    static readonly Dictionary<Unit, int> shieldUsed = new Dictionary<Unit, int>();   // v393: blows turned aside this turn
    static bool inShield; static System.Reflection.MethodInfo miComputeWound;
    static bool ShieldRedirect(UnitController uc)
    {
        if (inShield || uc == null || uc.unit == null) return false;
        UnitController m = uc.defenderCtrlr;
        if (m == null || m.unit == null || m == uc || m.unit.Status == UnitStateId.OUT_OF_ACTION || (shieldUsed.ContainsKey(m.unit) && shieldUsed[m.unit] >= CTier(m.unit, "slave_shield_blows"))) return false;
        ShieldDef sh;
        if (KnownIn(m.unit, SHIELDS, out sh) == 0) return false;
        ActionStatus act = uc.CurrentAction;
        if (act == null || act.skillData == null || act.skillData.SpellTypeId != SpellTypeId.NONE) return false;   // weapons only, never spells
        MissionManager mm = PandoraSingleton<MissionManager>.Instance;
        UnitController pick = null; bool guard = false; float best = float.MaxValue, reach = CODE[sh.rangeKey].lo;
        foreach (UnitController o in mm.allUnitsList)
        {
            if (o == null || o == m || o == uc || o.unit == null || o.unit.Status == UnitStateId.OUT_OF_ACTION || TeamOf(o) != TeamOf(m)) continue;
            float dist = Vector3.Distance(o.transform.position, m.transform.position);
            GuardDef gd = GuardOf(o.unit); bool isGuard = gd != null && gd.ward(m.unit) && dist <= CODE[gd.rangeKey].lo;
            if (!isGuard && dist > reach) continue;
            if (guard && !isGuard) continue;
            if ((isGuard && !guard) || dist < best) { pick = o; guard = isGuard; best = dist; }
        }
        if (pick == null) { Log("shield: a hit on " + m.unit.Name + ", but no ally within " + reach + " m to take it"); return false; }
        if (miComputeWound == null) miComputeWound = typeof(UnitController).GetMethod("ComputeWound", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, Type.EmptyTypes, null);
        int usedN; shieldUsed.TryGetValue(m.unit, out usedN); shieldUsed[m.unit] = usedN + 1;
        inShield = true;
        try
        {
            pick.attackResultId = m.attackResultId;
            uc.defenderCtrlr = pick;
            // v394: a guard (Boneripper) shrugs off a share of the blow: the attacker's global damage % is lowered for this one
            // computation, so the whole roll (criticals too) comes out that much smaller, then put back
            AttributeId gAttr = AttributeId.NONE; int gOld = 0, gSoak = guard ? CVal(pick.unit, "bodyguard_soak") : 0;
            if (gSoak > 0)
            {
                gAttr = uc.unit.HasRange() ? AttributeId.GLOBAL_RANGE_DAMAGE_PERC : AttributeId.GLOBAL_MELEE_DAMAGE_PERC;
                gOld = uc.unit.GetAttribute(gAttr); uc.unit.SetAttribute(gAttr, gOld - gSoak);
            }
            int wBefore = pick.unit.CurrentWound;
            try { miComputeWound.Invoke(uc, null); }
            finally { if (gAttr != AttributeId.NONE && uc.unit.GetAttribute(gAttr) == gOld - gSoak) uc.unit.SetAttribute(gAttr, gOld); }
            if (gSoak > 0 && wBefore - pick.unit.CurrentWound > 0)
            {
                Log("shield: " + pick.unit.Name + " shrugs off " + gSoak + "% of the blow (took " + (wBefore - pick.unit.CurrentWound) + ")");
                CLog(CN(pick) + "'s scarred hide shrugs off part of the blow.", pick); TestSeen("bodyguard_soak");
            }
        }
        finally { uc.defenderCtrlr = m; inShield = false; }
        m.criticalHit = false; m.flyingLabel = string.Empty;
        Log("shield: " + pick.unit.Name + (guard ? " (guard)" : "") + " takes the hit meant for " + m.unit.Name + " (" + best.ToString("0.0") + " m), blow " + shieldUsed[m.unit] + " of " + CTier(m.unit, "slave_shield_blows") + " this turn");
        CLog(guard ? sh.guardLine(pick, m) : sh.allyLine(pick, m), m, pick);
        TestSeen("slave_shield");
        return true;
    }

    // ---------------------------------------------------------------- melee damage taken (hook 18, OnTrigger)
    static void HurtStates(UnitController uc)
    {
        Unit u = uc.unit;
        if (u == null || u.Items == null || u.Status == UnitStateId.OUT_OF_ACTION) return;
        foreach (Item it in u.Items)
        {
            HurtDef hd;
            if (it == null || !ON_HURT.TryGetValue(B((int)it.Id), out hd)) continue;
            u.AddEnchantment((EnchantmentId)TE(hd.enchant, u), u, false);
            Log("on-hurt state " + hd.enchant);
            CLog(hd.line(u), uc);
        }
    }

    // ---------------------------------------------------------------- melee damage dealt (hook 18, OnTrigger ON_MELEE_DAMAGE)
    static void HitStates(UnitController uc)
    {
        Unit u = uc.unit; UnitController d = uc.defenderCtrlr;
        if (u == null || u.Items == null || d == null || d == uc || d.unit == null || d.unit.Status == UnitStateId.OUT_OF_ACTION) return;
        Item w = null;
        try { w = u.Items[(int)u.ActiveWeaponSlot]; } catch { }
        HitDef hd;
        if (w == null || !ON_HIT.TryGetValue(B((int)w.Id), out hd)) return;
        bool had = HasTier(d.unit, hd.enchant);
        d.unit.AddEnchantment((EnchantmentId)TE(hd.enchant, u), u, false);
        Log("on-hit state " + hd.enchant + " on " + d.unit.Name + (had ? " (refreshed)" : ""));
        TestSeen("br_cestus");
        if (had) return;
        if (hd.fx != null) Fx(hd.fx, d.transform.position + Vector3.up * 1.0f);
        CLog(hd.line(uc, d), uc, d);
    }

    // ---------------------------------------------------------------- counted rounds and backfire (any shooter)
    static void AmmoActivate(ActionStatus action, UnitController owner)
    {
        if (owner == null || owner.unit == null || action == null || action.skillData == null) return;
        AmmoDef ad;
        if (!AMMO.TryGetValue(B((int)action.SkillId), out ad)) return;
        Unit u = owner.unit;
        Item w = u.Items[(int)u.ActiveWeaponSlot];
        if (w == null || B((int)w.Id) != ad.weapon || owner.defenderCtrlr == null) return;
        int n = CountAmmo(owner);
        if (!ad.backfire) return;
        int roll = PandoraSingleton<MissionManager>.Instance.NetworkTyche.Rand(0, 100);
        bool forced = TestBattle && n > 0 && n % 3 == 0;   // DEV Test battle: every 3rd round backfires, so it can be tested
        Log("backfire roll " + roll + " vs " + CODE["backfire_chance"].lo + (forced ? " (test battle: every 3rd round backfires)" : ""));
        if (forced || roll < CODE["backfire_chance"].lo)
            owner.StartCoroutine(Backfire(owner));
    }
}
