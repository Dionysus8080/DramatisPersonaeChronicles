// DramatisPersonae: "Shadow Veil" invisibility for Deathmaster Snikch (Mordheim + MMM 1.0.5).
// Called from hooks injected into Assembly-CSharp.dll by the patcher.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

public static partial class DramatisPersonae
{
    public const int SHADOW_ENCHANT = 1700;      // enchantment "snikch_shadow_veil"
    public const int NOT_HIDDEN_ENCHANT = 1701;  // display-only, used for the "not available" reason
    public const float FADE = 0.3f;              // _Dissolve amount while hidden (0 = solid, 1 = gone)

    static PropertyInfo pAvailable, pReason, pBlocked;
    static bool reflectionFailed;

    public const int VEIL_COOLDOWN_ENCHANT = 1709;
    // v244: stealth is a shared mechanic. Every enchantment registered here makes its bearer stealthed: hidden from foes,
    // glimpsed only by legends (VeilSight.cs), out of engagements unseen, the shared stealth marker (StealthAura.cs),
    // broken by his own attack (then the registered recovery status, if any). A character of any volume gets all of it by
    // adding his stealth status here; his flavour (status name, spotting line, class name) comes from his own texts.
    // v245: who may ever catch a glimpse of a stealthed character is the stealther's own: a master of the craft is seen
    // only by legends, a lesser one by heroes too, an amateur by anyone. Same roll for all (VeilSight.cs).
    public enum Spotters { Legends, Heroes, Anyone }
    public class StealthDef
    {
        public int recovery; public string name; public Spotters spot;
        public StealthDef(int r, string n, Spotters s) { recovery = r; name = n; spot = s; }
    }
    public static readonly Dictionary<int, StealthDef> STEALTH = new Dictionary<int, StealthDef>
    {
        { SHADOW_ENCHANT, new StealthDef(VEIL_COOLDOWN_ENCHANT, "Shadowcloak", Spotters.Legends) },   // Vol. 1: Snikch, a master
    };
    public static bool IsStealthEnch(int id) { return STEALTH.ContainsKey(B(id)); }
    // the stealth status a unit is under (its original id), 0 if none
    public static int StealthOf(Unit u)
    {
        if (u == null || u.Enchantments == null) return 0;
        foreach (Enchantment e in u.Enchantments) if (e != null && IsStealthEnch((int)e.Id)) return B((int)e.Id);
        return 0;
    }
    // Called at the start of Unit.UpdateEnchantmentsDuration: if the veil is about to run out this tick,
    // the shadows start recovering just as when an attack breaks it.
    public static void VeilExpiry(Unit u, Unit current)
    {
        try
        {
            if (u == null || u != current) return;
            List<Enchantment> en = u.Enchantments;
            if (en == null) return;
            for (int i = 0; i < en.Count; i++)
            {
                Enchantment e = en[i];
                if (e != null && IsStealthEnch((int)e.Id) && e.Duration == 1 && e.Provider == current)
                {
                    int rec = STEALTH[B((int)e.Id)].recovery;
                    if (rec > 0) u.AddEnchantment((EnchantmentId)TE(rec, u), u, false);
                    Log("veil ran out - Shadow Veil recovering");
                    CLog(CN(u) + "'s " + EnN(1700, "Shadowcloak") + " thins and fails. The shadows gather again in " + Turns(EnchDur(VEIL_COOLDOWN_ENCHANT, u) - 1) + ".", u);
                    return;
                }
            }
        }
        catch { }
    }
    public static bool IsShadowed(Unit u)
    {
        if (u == null) return false;
        if (!stHooked) StealthAuraHook();   // v208: the shared stealth marker
        return StealthOf(u) != 0;
    }

    static int TeamOf(UnitController uc)
    {
        try { WarbandController w = uc.GetWarband(); return w == null ? -1 : w.teamIdx; }
        catch { return -1; }
    }

    // true when 'target' is hidden from 'viewer' (enemy team + target in shadow)
    public static bool HiddenFrom(UnitController viewer, UnitController target)
    {
        try
        {
            if (viewer == null || target == null || viewer == target) return false;
            if (!IsShadowed(target.unit)) return false;
            if (TeamOf(viewer) == TeamOf(target)) return false;
            return !PersonaSpots(viewer, target);   // v140: another legend may catch a glimpse
        }
        catch { return false; }
    }

    // ---- hook: end of ActionStatus.SetTargets ----
    public static void FilterTargets(ActionStatus action, UnitController owner)
    {
        try
        {
            List<UnitController> t = action.Targets;
            if (t == null) return;
            for (int i = t.Count - 1; i >= 0; i--)
                if (HiddenFrom(owner, t[i])) t.RemoveAt(i);
            GoadTargets(action, owner);
            SkitterleapTargets(action, owner);   // v141
            StabSpotters(action, owner);         // v190
        }
        catch { }
    }

    // v190: a legend who has caught sight of the veiled Deathmaster this round cannot be taken by surprise: he is no
    // Shadow Stab mark until a new round (when he must spot him all over again)
    static int stabSpotLogs;
    static void StabSpotters(ActionStatus action, UnitController owner)
    {
        if (action.skillData == null || B((int)action.skillData.Id) != SHADOW_STAB_SKILL || owner == null || owner.unit == null || !IsSnikch(owner.unit)) return;
        if (!IsShadowed(owner.unit)) return;   // v239: stealth rules only while he is stealthed: out of the shadows there is nothing to spot
        List<UnitController> t = action.Targets; if (t == null) return;
        for (int i = t.Count - 1; i >= 0; i--)
        {
            UnitController m = t[i];
            if (m == null || m.unit == null || !CanSpot(m.unit, owner.unit) || HiddenFrom(m, owner)) continue;
            t.RemoveAt(i);
            if (stabSpotLogs++ < 10) Log("shadow stab: " + m.unit.Name + " has seen the Deathmaster this round: no mark");
            CLogTurn(CN(m) + " has seen the Deathmaster coming: no " + SkN(SHADOW_STAB_SKILL, "Shadow Stab") + " against him this round.", owner, m);
        }
    }

    // v141: Skitterleap can be cast while Thanquol is engaged and still reaches him and every ally, but of those locked
    // in melee only Thanquol himself can be torn out
    static void SkitterleapEngaged(ActionStatus action, UnitController owner)
    {
        if (action.Available || action.skillData == null || !TELEPORTS.ContainsKey(B((int)action.skillData.Id)) || !owner.Engaged) return;
        if (action.NotAvailableReason != ActionStatus.AvailableReason.ENGAGED || reflectionFailed) return;
        Type t = typeof(ActionStatus); BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        PropertyInfo pa = t.GetProperty("Available", f);
        if (pa != null) pa.GetSetMethod(true).Invoke(action, new object[] { true });
    }
    static int leapEngLogs;
    static void SkitterleapTargets(ActionStatus action, UnitController owner)
    {
        if (action.skillData == null || !TELEPORTS.ContainsKey(B((int)action.skillData.Id))) return;
        List<UnitController> t = action.Targets; if (t == null) return;
        for (int i = t.Count - 1; i >= 0; i--)
        {
            if (t[i] == owner || t[i] == null || !t[i].Engaged) continue;
            if (leapEngLogs++ < 6) Log("spell teleport: " + t[i].unit.Name + " is locked in melee - only the caster himself can be torn out of a fight");
            t.RemoveAt(i);
        }
    }

    // ---- hook: start of UnitController.CanChargeUnit (true = block) ----
    public static bool BlockCharge(UnitController attacker, UnitController enemy)
    {
        return HiddenFrom(attacker, enemy) || GoadBlocksCharge(attacker, enemy);
    }

    // ---- hook: end of MissionManager.GetAliveEnemies ----
    public static List<UnitController> FilterEnemies(List<UnitController> list, int warbandIdx)
    {
        try
        {
            if (list == null) return list;
            for (int i = list.Count - 1; i >= 0; i--)
                if (list[i] != null && IsShadowed(list[i].unit) && list[i].unit.warbandIdx != warbandIdx && !SpottedByCurrent(list[i], warbandIdx))
                    list.RemoveAt(i);
            GoadEnemies(list, warbandIdx);
        }
        catch { }
        return list;
    }

    // v140: the unit whose turn it is, if it is of that warband and has spotted him
    static bool SpottedByCurrent(UnitController target, int warbandIdx)
    {
        try
        {
            UnitController cur = PandoraSingleton<MissionManager>.Instance.GetCurrentUnit();
            return cur != null && cur.unit != null && cur.unit.warbandIdx == warbandIdx && PersonaSpots(cur, target);
        }
        catch { return false; }
    }

    // ---- hook: start of ActionStatus.Activate: offensive actions break the veil ----
    public static void OnActivate(ActionStatus action, UnitController owner)
    {
        BattleActionLog(action, owner);   // v122
        try { if (tests != null && action != null && action.skillData != null) TestSeen("act:" + B((int)action.skillData.Id)); } catch { }   // v253: the open test list
        try { WatchdogAction(owner); AIActionLog(action, owner); } catch { }
        try { NurgleCastStart(action, owner); } catch (Exception ex) { Debug.LogError("[Personae] nurgle cast fx: " + ex); }   // v124
        try { SpellVoiceCast(action, owner); } catch (Exception ex) { Debug.LogError("[Personae] spell voice: " + ex); }   // v251
        try { ThirteenCast(action, owner); } catch (Exception ex) { ShadeError(ex); }   // v312
        try { CastPoseStart(action, owner); } catch (Exception ex) { CastRestore(); Debug.LogError("[Personae] cast pose: " + ex); }   // v277
        try { BellowActivate(action, owner); } catch (Exception ex) { Debug.LogError("[Personae] bellow failed: " + ex); }
        try { AmmoActivate(action, owner); } catch (Exception ex) { Debug.LogError("[Personae] ammo failed: " + ex); }   // v246
        try { KratchActivate(action, owner); } catch (Exception ex) { Debug.LogError("[Personae] kratch activate failed: " + ex); }
        try { SnikchStrikes(action, owner); } catch (Exception ex) { Debug.LogError("[Personae] strikes: " + ex); }   // v140
        try { if (action != null && action.ActionId == UnitActionId.DISENGAGE && owner != null && IsShadowed(owner.unit) && action.OffensePoints == 0 && action.StrategyPoints == 0) CLog("Unseen, " + CN(owner) + " slips out of the melee. No one can hold what they cannot see.", owner); } catch { }   // v163
        try
        {
            if (owner == null || !IsShadowed(owner.unit)) return;
            SkillData sd = action.skillData;
            if (sd == null) return;
            UnitActionId a = sd.UnitActionId;
            bool offensive = sd.TargetEnemy
                || a == UnitActionId.MELEE_ATTACK || a == UnitActionId.CHARGE
                || a == UnitActionId.SHOOT || a == UnitActionId.AIM;
            if (offensive)
            {
                int st = StealthOf(owner.unit); StealthDef def = STEALTH[st];
                RemoveTiers(owner.unit, st);
                // the stealth needs time to gather again: the recovery status blocks the skill (enchantment_block_unit_action)
                if (def.recovery > 0) owner.unit.AddEnchantment((EnchantmentId)TE(def.recovery, owner.unit), owner.unit, false);
                Log("stealth broken (" + st + ")");
                CLog(CN(owner) + " strikes from the shadows and his " + EnN(st, def.name) + " falls away." + (def.recovery > 0 ? " The shadows gather again in " + Turns(EnchDur(def.recovery, owner.unit) - 1) + "." : ""), owner);
            }
        }
        catch { }
    }

    // ---- hook: end of ActionStatus.UpdateAvailable: enforce "requires enchantment" (Shadow Stab) ----
    public static void CheckRequired(ActionStatus action, UnitController owner)
    {
        try
        {
            if (owner == null) return;
            SkitterleapEngaged(action, owner);   // v141
            VeilDisengage(action, owner);        // v162
            if (!action.Available) return;
            SurgeRunning(action, owner);         // v178
            if (action.Available) NonStackRunning(action, owner);   // v224
            if (action.Available) KratchHoldFire(action, owner);    // v397
            SkillData sd = action.skillData;
            if (sd == null || !IsStealthEnch((int)sd.EnchantmentIdRequired)) return;
            if (IsShadowed(owner.unit)) return;
            if (reflectionFailed) return;
            if (pAvailable == null)
            {
                Type t = typeof(ActionStatus);
                BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                pAvailable = t.GetProperty("Available", f);
                pReason = t.GetProperty("NotAvailableReason", f);
                pBlocked = t.GetProperty("BlockedByEnchantment", f);
                if (pAvailable == null || pReason == null || pBlocked == null) { reflectionFailed = true; return; }
            }
            pAvailable.GetSetMethod(true).Invoke(action, new object[] { false });
            pReason.GetSetMethod(true).Invoke(action, new object[] { ActionStatus.AvailableReason.BLOCKED_BY_ENCHANTMENT });
            pBlocked.GetSetMethod(true).Invoke(action, new object[] { (EnchantmentId)NOT_HIDDEN_ENCHANT });
        }
        catch { reflectionFailed = true; }
    }

    // ---- hook: start of UnitController.LateUpdate: fade the model while hidden ----
    static readonly Dictionary<int, bool> faded = new Dictionary<int, bool>();
    static readonly Dictionary<int, float> nextRefresh = new Dictionary<int, float>();
    static readonly List<Renderer> rends = new List<Renderer>();
    static MaterialPropertyBlock fadeBlock, clearBlock;

    public static void OnLateUpdate(UnitController uc)
    {
        try { FlickerWarpLights(); } catch { }
        try { TestEnsure(); } catch { }   // v253
        try { GuardTick(); } catch (Exception e) { if (opBarLogs++ < 4) Debug.LogError("[Personae] guard tick: " + e); }   // v333
        try { OpBarTick(); } catch (Exception e) { if (opBarLogs++ < 4) Debug.LogError("[Personae] op bar: " + e); }
        try { AIWatchdog(uc); } catch (Exception e) { Debug.LogError("[Personae] ai watchdog: " + e); }
        try { if (gsUnit == uc) GloomsightTick(uc); } catch (Exception e) { gsUnit = null; Debug.LogError("[Personae] gloomsight tick: " + e); }   // v246: any sweeper
        try { KratchLateUpdate(uc); } catch (Exception e) { if (!kratchLateFailed) Debug.LogError("[Personae] kratch update: " + e); kratchLateFailed = true; }
        try { StabLateUpdate(uc); } catch (Exception e) { Debug.LogError("[Personae] stab update: " + e); stabTail = null; }
        try { CastPoseLateUpdate(uc); } catch (Exception e) { Debug.LogError("[Personae] cast pose update: " + e); CastRestore(); }   // v277
        try { SkrolkFliesUpdate(uc); } catch (Exception e) { fliesFailed = true; Debug.LogError("[Personae] Skrolk flies: " + e); }
        try
        {
            if (uc == null || uc.unit == null) return;
            int id = uc.GetInstanceID();
            bool want = IsShadowed(uc.unit) && uc.unit.Status != UnitStateId.OUT_OF_ACTION;
            bool have;
            faded.TryGetValue(id, out have);
            if (!want && !have) return;
            float now = Time.time, next;
            nextRefresh.TryGetValue(id, out next);
            if (want == have && now < next) return;   // refresh twice a second (weapons swap, etc.)
            nextRefresh[id] = now + 0.5f;
            if (fadeBlock == null)
            {
                fadeBlock = new MaterialPropertyBlock();
                fadeBlock.SetFloat("_Dissolve", FADE);
                clearBlock = new MaterialPropertyBlock();
            }
            rends.Clear();
            uc.GetComponentsInChildren<Renderer>(true, rends);
            for (int i = 0; i < rends.Count; i++)
            {
                Renderer r = rends[i];
                if (r == null || r is ParticleRenderer || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                r.SetPropertyBlock(want ? fadeBlock : clearBlock);
            }
            faded[id] = want;
        }
        catch { }
    }

    // ---- hook: start of ActionStatus.GetIcon(): MMM-style custom icons ("name___icon" -> StreamingAssets/textures/icon.png) in battle too ----
    static readonly Dictionary<string, Sprite> iconCache = new Dictionary<string, Sprite>();
    public static bool HasCustomIcon(ActionStatus action)
    {
        try
        {
            if (action == null || action.LinkedItem != null || action.skillData == null) return false;
            string n = action.skillData.Name;
            return n != null && n.Contains("___") && !n.Contains("____");
        }
        catch { return false; }
    }
    public static Sprite CustomIcon(ActionStatus action)
    {
        string n = action.skillData.Name;
        Sprite s;
        if (iconCache.TryGetValue(n, out s) && s != null) return s;
        s = SkillHelper.GetIcon(action.skillData);
        iconCache[n] = s;
        return s;
    }

    // ---------------------------------------------------------------- Snikch's blades
    // When the Whirl of Weeping Blades (item 1700) spawns, swap the shared skaven sword mesh and the
    // weeping material for Snikch's own blade, and turn the green glow, sparks and trail red.
    // Files live in StreamingAssets/snikch/. Other weeping blades are untouched.
    public const int SNIKCH_BLADES = 1700;
    static Mesh bladeMesh; static Material bladeMat, trailMat;
    static Texture2D tDiff, tNorm, tSpec, tGlow, tTrail;
    static bool bladeFailed;
    static FieldInfo fTrailMat;

    static string SnikchDir { get { return SkavenRoot + "snikch/"; } }

    static Texture2D LoadTex(string name, bool linear)
    {
        Texture2D t = new Texture2D(4, 4, TextureFormat.ARGB32, true, linear);
        t.LoadImage(System.IO.File.ReadAllBytes(SnikchDir + name));
        t.name = name; t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 4;
        t.Apply(true);
        return t;
    }

    static Mesh LoadMesh(string name)
    {
        using (System.IO.BinaryReader br = new System.IO.BinaryReader(System.IO.File.OpenRead(SnikchDir + name)))
        {
            if (new string(br.ReadChars(4)) != "SNKB") throw new Exception("bad mesh file " + name);
            int nv = br.ReadInt32(), ni = br.ReadInt32();
            Vector3[] v = new Vector3[nv], n = new Vector3[nv]; Vector4[] tg = new Vector4[nv]; Vector2[] uv = new Vector2[nv]; int[] tri = new int[ni];
            for (int i = 0; i < nv; i++) v[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < nv; i++) n[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < nv; i++) tg[i] = new Vector4(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < nv; i++) uv[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < ni; i++) tri[i] = br.ReadInt32();
            Mesh m = new Mesh(); m.name = "snikch_blade";
            m.vertices = v; m.normals = n; m.tangents = tg; m.uv = uv; m.triangles = tri; m.RecalculateBounds();
            return m;
        }
    }

    static bool firstCall = true;
    static void Log(string m) { Debug.Log("[Personae] " + m); }

    // Kept tiny: the real work is in a separate method so that any load/JIT problem is caught here.
    public static void OnItemSet(ItemController ic)
    {
        if (firstCall) { firstCall = false; Log("OnItemSet hook active"); }
        if (ic == null) return;   // v212: each weapon has its own failure flag; one missing file must not strip the others
        try
        {
            if (ic.Item == null) return;
            if (!staffFailed && (B((int)ic.Item.Id) == THANQUOL_HORNED_STAFF || (B((int)ic.Item.Id) == THANQUOL_STAFF_ITEM && IsThanquol(ic.Item.owner)))) { TrySwapStaff(ic); return; }
            if (!skrolkRodFailed && B((int)ic.Item.Id) == SKROLK_ROD) { SwapSkrolkRod(ic); return; }
            if (B((int)ic.Item.Id) == KRATCH_JEZZAIL) { try { SwapJezzail(ic); } catch (Exception e) { Debug.LogError("[Personae] jezzail swap failed: " + e); } return; }
            if (B((int)ic.Item.Id) != SNIKCH_BLADES || bladeFailed) return;
            if (System.IO.File.Exists(SnikchDir + "disable.txt")) { Log("blade swap disabled by disable.txt"); bladeFailed = true; return; }
            SwapBlade(ic);
        }
        catch (Exception e) { bladeFailed = true; Debug.LogError("[Personae] blade swap failed: " + e); }
    }


    // ---------------------------------------------------------------- Boneripper's look (his alone)
    // When a unit's body parts finish loading (hideout and battle), Boneripper's Rat Ogre materials get
    // his own diffuse textures from StreamingAssets/boneripper/, glowing warp-green eyes, and warpfire
    // (light + motes) at both fists. Other Rat Ogres keep the stock look.
    static bool boneFailed, firstBone = true;
    static readonly Dictionary<string, Texture2D> boneTex = new Dictionary<string, Texture2D>();
    static string BoneDir { get { return SkavenRoot + "boneripper/"; } }
    static readonly string[] boneGeneric = { "ska_ogre_gear_loin_cloth_01", "ska_ogre_gear_loin_cloth_02", "ska_ogre_gear_loin_cloth_03", "ska_ogre_gear_head_01" };

    // v66: Thanquol's robe skirt / loin flaps are cloth-simulated with up to 20 cm of free swing, no gravity and no
    // colliders, so they drifted straight through his legs. Their swing is cut to 30% (6 cm), so they hang where his
    // legs carry them and only sway a little.
    // v73: the skirt billowed stiffly round his legs (no gravity, 60% swing): now 40% swing with gravity and some
    // damping, so it hangs; the factor is applied to the cloth's own coefficients every time (the game can reset them)
    static readonly Dictionary<int, float[]> clothOrig = new Dictionary<int, float[]>();
    const float THANQUOL_CLOTH_SWING = 0.85f, THANQUOL_CLOAK_SWING = 0.45f;
    static void TameThanquolRobe(UnitMenuController umc)
    {
        try
        {
            if (System.IO.File.Exists(ThanquolDir + "disable_robe.txt")) return;
            Cloth[] cs = umc.GetComponentsInChildren<Cloth>(true); int n = 0;
            for (int i = 0; i < cs.Length; i++)
            {
                Cloth c = cs[i];
                if (c == null) continue;
                string gn = c.gameObject.name;
                // v67: robe loosened (30% was too stiff); the cloak, which swung up to a metre and cut through his legs
                // and tail at the back, is reined in too
                float f = gn.IndexOf("loin", StringComparison.OrdinalIgnoreCase) >= 0 ? THANQUOL_CLOTH_SWING
                        : gn.IndexOf("gear_back", StringComparison.OrdinalIgnoreCase) >= 0 ? THANQUOL_CLOAK_SWING : 1f;
                if (f >= 1f) continue;
                ClothSkinningCoefficient[] k = c.coefficients;
                if (k == null || k.Length == 0) continue;
                float[] orig;
                if (!clothOrig.TryGetValue(c.GetInstanceID(), out orig) || orig.Length != k.Length)
                {
                    orig = new float[k.Length]; for (int j = 0; j < k.Length; j++) orig[j] = k[j].maxDistance;
                    clothOrig[c.GetInstanceID()] = orig;
                }
                for (int j = 0; j < k.Length; j++) k[j].maxDistance = orig[j] * f;
                c.coefficients = k;
                c.useGravity = true; if (c.damping < 0.3f) c.damping = 0.3f;
                // v75: the swing came from turning the model in the menus (world acceleration fed into the cloth): calm
                // that, and let the skirt hang further so gravity pulls it down instead of it standing out on the thighs
                c.worldAccelerationScale = 0.1f; c.worldVelocityScale = 0.1f;
                if (f == THANQUOL_CLOTH_SWING) { c.damping = 0.5f; c.bendingStiffness = 0.6f; c.stretchingStiffness = 1f; }
                n++;
            }
            if (n > 0) Log("Thanquol robe: skirt swing " + (int)(THANQUOL_CLOTH_SWING * 100) + "%, cloak swing " + (int)(THANQUOL_CLOAK_SWING * 100) + "% on " + n + " cloth part(s)");
        }
        catch (Exception e) { Log("Thanquol robe failed: " + e.Message); }
    }

    public static void OnBodyPartsDone(UnitMenuController umc)
    {
        if (boneFailed || umc == null) return;
        try
        {
            if (umc.unit != null && IsSnikch(umc.unit)) { DressSnikchTail(umc); return; }
            if (umc.unit != null && IsSkrolk(umc.unit)) { DressSkrolk(umc); return; }
            if (umc.unit != null && IsKratch(umc.unit)) { try { KratchBodyDone(umc); } catch (Exception e) { Debug.LogError("[Personae] kratch look failed: " + e); } return; }
            if (umc.unit != null && IsThanquol(umc.unit)) { TameThanquolRobe(umc); DressThanquol(umc); return; }
            if (umc.unit == null || !IsBoneripper(umc.unit)) return;
            if (firstBone)
            {
                firstBone = false;
                if (System.IO.File.Exists(BoneDir + "disable.txt")) { Log("Boneripper look disabled by disable.txt"); boneFailed = true; return; }
            }
            try { BrBeforeRebind(umc); } catch (Exception e) { brBonesOff = true; Debug.LogError("[Personae] Boneripper rig fold failed: " + e); }
            DressBoneripper(umc);
            // (v19) back engine and body shards are now skinned into the body mesh (.aug); runtime placement retired
        }
        catch (Exception e) { boneFailed = true; Debug.LogError("[Personae] Boneripper look failed: " + e); }
    }
    // ---- Snikch: third blade gripped in the tail tip (StreamingAssets/snikch/<mesh>.aug + patched leg textures) ----
    static bool snikchTailFailed = false, firstTail = true;
    static HashSet<string> snikchBad = new HashSet<string>(), snikchLogged = new HashSet<string>();
    static readonly Dictionary<string, Texture2D> snikchTex = new Dictionary<string, Texture2D>();
    static void DressSnikchTail(UnitMenuController umc)
    {
        if (snikchTailFailed) return;
        try
        {
            if (firstTail)
            {
                firstTail = false;
                if (System.IO.File.Exists(PersonaDir + "disable_tail.txt")) { Log("Snikch tail blade disabled by disable_tail.txt"); snikchTailFailed = true; return; }
            }
            int aug = 0, mats = 0, fails = 0;
            SkinnedMeshRenderer[] all = umc.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var order = new List<SkinnedMeshRenderer>();        // the tail first, so the blade never depends on the rest
            foreach (SkinnedMeshRenderer r in all) if (r != null && r.sharedMesh != null && (r.sharedMesh.name.StartsWith("ska_assassin_legr_") || r.sharedMesh.name.StartsWith("ska_assassin_legl_cloth_"))) order.Add(r);
            foreach (SkinnedMeshRenderer r in all) if (r != null && r.sharedMesh != null && !order.Contains(r)) order.Add(r);
            bool noBulk = System.IO.File.Exists(PersonaDir + "disable_bulk.txt");
            foreach (SkinnedMeshRenderer smr in order)
            {
                string mname = smr.sharedMesh.name;
                try
                {
                    Mesh cur = smr.sharedMesh, orig;
                    if (!augOrig.TryGetValue(cur, out orig) || orig == null) { if (cur.name.EndsWith("_snikch")) continue; orig = cur; }
                    bool cloth = smr.GetComponent<Cloth>() != null;   // physics cloth (cloaks): never swap its mesh, only its paint
                    bool lookAug = !cloth && cur == orig && SnikchLookOn() && System.IO.File.Exists(SnikchLookDir + orig.name + ".aug");
                    if (lookAug && !snikchBad.Contains(orig.name))
                    {
                        // v292: the new look (after the miniature) brings its own geometry for these parts
                        Mesh m = AugmentMeshAt(orig, SnikchLookDir, orig.name + ".aug");
                        if (m != null)
                        {
                            m.name = orig.name + "_snikch"; smr.sharedMesh = m; augOrig[m] = orig; aug++;
                            if (snikchLogged.Add(orig.name)) Log("Snikch look mesh " + orig.name + ": " + orig.vertexCount + " -> " + m.vertexCount + " verts");
                        }
                    }
                    else if (!cloth && cur == orig && orig.name.StartsWith("ska_assassin_") && !snikchBad.Contains(orig.name)
                        && (orig.name.StartsWith("ska_assassin_legr_") || orig.name.StartsWith("ska_assassin_legl_cloth_") || !noBulk))
                    {
                        Mesh m = AugmentMeshAt(orig, SnikchDir, orig.name + ".aug");
                        if (m != null)
                        {
                            m.name = orig.name + "_snikch"; smr.sharedMesh = m; augOrig[m] = orig; aug++;
                            if (snikchLogged.Add(orig.name)) Log("Snikch mesh " + orig.name + ": " + orig.vertexCount + " -> " + m.vertexCount + " verts");
                        }
                    }
                    Material[] ms = smr.sharedMaterials; bool changed = false;
                    if (SnikchLookPaint(orig, ms, umc)) { NoCull(ms); smr.sharedMaterials = ms; mats++; continue; }   // v292: the new look's paint
                    for (int i = 0; i < ms.Length; i++)
                    {
                        Material mt = ms[i];
                        if (mt == null || mt.mainTexture == null || mt.name.StartsWith("snikch_")) continue;
                        if (cloth) continue;
                        string tn = mt.mainTexture.name;
                        if (!tn.StartsWith("ska_assassin_legr_") && !tn.StartsWith("ska_assassin_legl_cloth_")) continue;
                        Texture2D t;
                        if (!snikchTex.TryGetValue(tn, out t) || t == null)
                        {
                            t = System.IO.File.Exists(SnikchDir + tn + ".png") ? LoadTexFrom(SnikchDir, tn + ".png", false) : null;
                            if (t != null) t.Apply(true);
                            snikchTex[tn] = t;
                        }
                        if (t == null) continue;
                        Material c = new Material(mt); c.name = "snikch_" + mt.name; c.SetTexture("_MainTex", t); ms[i] = c; changed = true; mats++;
                    }
                    if (changed) { NoCull(ms); smr.sharedMaterials = ms; }
                }
                catch (Exception e)
                {
                    fails++; snikchBad.Add(mname);
                    Debug.LogError("[Personae] mesh " + mname + " (renderer " + smr.name + ") failed, skipped from now on: " + e);
                }
            }
            Log("Snikch look + tail blade: " + aug + " mesh(es), " + mats + " material(s), " + fails + " failed" + (SnikchLookOn() ? "" : " (old look)"));
            if (aug > 0 && SnikchLookOn()) { try { TestSeen("sn_look"); } catch { } }
        }
        catch (Exception e) { snikchTailFailed = true; Debug.LogError("[Personae] tail blade failed: " + e); }
    }
    static Texture2D BoneTex(string file)
    {
        Texture2D t;
        if (boneTex.TryGetValue(file, out t) && t != null) return t;
        if (!System.IO.File.Exists(BoneDir + file)) { boneTex[file] = null; return null; }
        t = LoadTexFrom(BoneDir, file, false); t.Apply(true);
        boneTex[file] = t; return t;
    }
    static Texture2D BoneTexLin(string file)
    {
        // v278: Boneripper's own normal maps (bump), loaded linear like the game's own
        Texture2D t; string key = "lin:" + file;
        if (boneTex.TryGetValue(key, out t) && t != null) return t;
        if (!System.IO.File.Exists(BoneDir + file)) { boneTex[key] = null; return null; }
        t = LoadTexFrom(BoneDir, file, true); t.Apply(true);
        boneTex[key] = t; return t;
    }
    static string BoneFileFor(string texName)
    {
        if (System.IO.File.Exists(BoneDir + texName + ".png")) return texName + ".png";
        if (!texName.EndsWith("_diff")) return null;
        for (int i = 0; i < boneGeneric.Length; i++)
            if (texName.StartsWith(boneGeneric[i] + "_")) return boneGeneric[i] + "_diff.png";
        return null;
    }
    static void DressBoneripper(UnitMenuController umc)
    {
        Renderer[] rs = umc.GetComponentsInChildren<Renderer>(true);
        int n = 0, aug = 0;
        Shader emissive = null;
        for (int k = 0; k < rs.Length && emissive == null; k++)
        {
            Renderer r = rs[k]; if (r == null) continue;
            Material[] ms0 = r.sharedMaterials;
            for (int i = 0; i < ms0.Length; i++) if (ms0[i] != null && ms0[i].shader != null && ms0[i].HasProperty("_Illum") && ms0[i].mainTexture != null && ms0[i].mainTexture.name.StartsWith("ska_ogre_")) { emissive = ms0[i].shader; break; }
        }
        // v303: the vanilla Rat Ogre wears no emissive shader, so his glow maps (runes, shards, grille vapour, eye censers)
        // were never shown in game: borrow the game's emissive skin shader like Snikch does
        if (emissive == null) emissive = PersonaEmissive(false);
        if (emissive == null)
        {
            Material[] all = Resources.FindObjectsOfTypeAll<Material>();
            for (int i = 0; i < all.Length && emissive == null; i++)
                if (all[i] != null && all[i].shader != null && all[i].HasProperty("_Illum") && all[i].shader.name.Contains("Emissive") && !all[i].shader.name.Contains("No Cull")) emissive = all[i].shader;
        }
        if (firstBoneGlowLog) { firstBoneGlowLog = false; Log("Boneripper glow shader: " + (emissive != null ? emissive.name : "none found - no glow")); }
        bool harness = false, collar = false;
        if (umc.unit != null && umc.unit.Items != null)
            foreach (Item it in umc.unit.Items)
            {
                if (it == null) continue;
                if (B((int)it.Id) == HARNESS_ITEM) harness = true;
                if (B((int)it.Id) == COLLAR_ITEM) collar = true;
            }
        for (int k = 0; k < rs.Length; k++)
        {
            SkinnedMeshRenderer smr = rs[k] as SkinnedMeshRenderer;
            if (smr == null || smr.sharedMesh == null) continue;
            Mesh cur = smr.sharedMesh, orig;
            if (!augOrig.TryGetValue(cur, out orig) || orig == null) { if (cur.name.EndsWith("_boneripper")) continue; orig = cur; }
            try
            {
                Mesh m = orig;
                string[] files = { orig.name + ".aug", harness ? orig.name + ".harness.aug" : null, collar ? orig.name + ".collar.aug" : null, orig.name + ".lore.aug", null };   // v278: .lore.aug = the miniature's look
                string rigSide = RigSideFor(orig.name);
                if (System.IO.File.Exists(BoneDir + orig.name + ".rig.aug")) files[4] = orig.name + ".rig.aug";   // v278b: tracking markers
                Mesh full = null;
                if (rigSide != null && !rigOff)
                {   // v278b: the censers and lower arm ride the rig (BoneripperRig.cs); the arm keeps its own skin and the markers
                    Mesh mf = orig;
                    for (int f = 0; f < 4; f++) { if (files[f] == null) continue; Mesh r = AugmentMesh(mf, files[f]); if (r == null) continue; if (mf != orig) UnityEngine.Object.Destroy(mf); mf = r; }
                    full = mf; files[3] = null;
                }
                for (int f = 0; f < files.Length; f++)
                {
                    if (files[f] == null) continue;
                    Mesh r = AugmentMesh(m, files[f]);
                    if (r == null) continue;
                    if (m != orig) UnityEngine.Object.Destroy(m);
                    m = r;
                }
                // v306: his torso stretched taller (room for both pairs of arms): every part above the waist rides up smoothly
                if (BrStretchOn() && orig.bounds.max.y > brStretch[0])
                {
                    if (m == orig) { m = UnityEngine.Object.Instantiate(orig); m.name = orig.name; }
                    StretchBoneripper(m);
                    if (full != null && full != orig) StretchBoneripper(full);
                }
                if (m != cur)
                {
                    m.name = orig.name + "_boneripper"; smr.sharedMesh = m; augOrig[m] = orig;
                    if (cur != orig && augOrig.ContainsKey(cur)) augOrig.Remove(cur);
                }
                if (full != null && full != orig) { full.name = orig.name + "_boneripper"; augOrig[full] = orig; rigPending.Add(new RigJob { smr = smr, full = full, side = rigSide, orig = orig, umc = umc }); }
                if (m != orig) aug++;
            }
            catch (Exception e) { Log("augment " + orig.name + " failed: " + e.Message); }
        }
        Log("Boneripper gear: harness=" + harness + " collar=" + collar);
        for (int k = 0; k < rs.Length; k++)
        {
            Renderer r = rs[k];
            if (r == null || r is ParticleSystemRenderer || r is ParticleRenderer || r is LineRenderer || r is TrailRenderer) continue;
            Material[] ms = r.sharedMaterials; bool changed = false;
            for (int i = 0; i < ms.Length; i++)
            {
                Material m = ms[i];
                if (m == null || m.name.StartsWith("boneripper_") || m.mainTexture == null) continue;
                string tn = m.mainTexture.name;
                if (!tn.StartsWith("ska_ogre_")) continue;
                string f = BoneFileFor(tn); if (f == null) continue;
                Texture2D t = BoneTex(f); if (t == null) continue;
                Material c = new Material(m); c.name = "boneripper_" + m.name;
                c.SetTexture("_MainTex", t);
                if (f.EndsWith("_diff.png"))
                {
                    Texture2D nmT = BoneTexLin(f.Substring(0, f.Length - 9) + "_norm.png");
                    if (nmT != null && c.HasProperty("_BumpMap")) c.SetTexture("_BumpMap", nmT);
                }
                Texture2D gl = tn.EndsWith("_diff") ? BoneTex(tn.Substring(0, tn.Length - 5) + "_glow.png") : null;
                if (gl != null && emissive != null)
                {
                    if (!c.HasProperty("_Illum")) c.shader = emissive;
                    c.SetTexture("_Illum", gl);
                    if (c.HasProperty("_GlowColor")) c.SetColor("_GlowColor", new Color(0.3f, 1f, 0.2f, 1f));
                    if (c.HasProperty("_GlowStrength")) c.SetFloat("_GlowStrength", tn.StartsWith("ska_ogre_gear_head") ? 6.5f : 2.2f);   // v334: the grille vapour burns brighter
                }
                else if (tn.StartsWith("ska_ogre_head_") && c.HasProperty("_Illum"))
                {
                    Texture2D g = BoneTex("boneripper_eyes_glow.png");
                    if (g != null)
                    {
                        c.SetTexture("_Illum", g);
                        if (c.HasProperty("_GlowColor")) c.SetColor("_GlowColor", new Color(0.3f, 1f, 0.2f, 1f));
                        if (c.HasProperty("_GlowStrength")) c.SetFloat("_GlowStrength", 2.5f);
                    }
                }
                ms[i] = c; changed = true; n++;
            }
            if (changed) { NoCull(ms); r.sharedMaterials = ms; }
        }
        Log("Boneripper dressed: " + n + " material(s), " + aug + " mesh(es) with spikes/warpstone");
        int rigged = 0;
        try { rigged = StartBoneripperRigs(); } catch (Exception e) { Log("Boneripper rig skipped: " + e.Message); }
        try { if (rigged < 2) { AddFistFire(umc, "ska_ogre_handr"); AddFistFire(umc, "ska_ogre_handl"); AddLowerBrazierFire(umc); } }
        catch (Exception e) { Log("Boneripper warpfire skipped: " + e.Message); }
        try { AddBreath(umc); }
        catch (Exception e) { Log("Boneripper breath skipped: " + e.Message); }
    }

    // Appends skinned spikes / warpstone (StreamingAssets/boneripper/<mesh>.aug) to a copy of a part mesh;
    // every new vertex carries the bone weights of the spot it grows from, so it bends with his arms.
    static readonly Dictionary<string, object[]> augCache = new Dictionary<string, object[]>();
    static readonly Dictionary<Mesh, Mesh> augOrig = new Dictionary<Mesh, Mesh>();
    public const int COLLAR_ITEM = 1705;
    static Mesh AugmentMesh(Mesh src, string fname) { return AugmentMeshAt(src, BoneDir, fname); }
    static Mesh AugmentMeshAt(Mesh src, string dir, string fname)
    {
        object[] a = AugData(dir + fname);
        if (a == null) return null;
        return AugmentWith(src, a, fname);
    }
    // the parsed contents of an .aug file (cached): v, nrm, uv, bw, tri, expect, override idx/pos/nrm
    static object[] AugData(string file)
    {
        object[] a;
        if (!augCache.TryGetValue(file, out a))
        {
            a = null;
            if (System.IO.File.Exists(file))
            {
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                string[] lines = System.IO.File.ReadAllLines(file);
                string[] h = lines[0].Split(' ');
                int nv = int.Parse(h[0], ci), nt = int.Parse(h[1], ci), vi = 0, ti = 0;
                int expect = -1; var oi = new List<int>(); var ov = new List<Vector3>(); var on = new List<Vector3>();
                Vector3[] v = new Vector3[nv], nrm = new Vector3[nv]; Vector2[] uv = new Vector2[nv]; BoneWeight[] bw = new BoneWeight[nv]; int[] tri = new int[nt * 3];
                for (int i = 1; i < lines.Length; i++)
                {
                    string[] p = lines[i].Split(' ');
                    if (p[0] == "v")
                    {
                        Func<int, float> F = j => float.Parse(p[j], ci);
                        v[vi] = new Vector3(F(1), F(2), F(3)); nrm[vi] = new Vector3(F(4), F(5), F(6)); uv[vi] = new Vector2(F(7), F(8));
                        BoneWeight w = new BoneWeight();
                        w.boneIndex0 = int.Parse(p[9], ci); w.boneIndex1 = int.Parse(p[10], ci); w.boneIndex2 = int.Parse(p[11], ci); w.boneIndex3 = int.Parse(p[12], ci);
                        w.weight0 = F(13); w.weight1 = F(14); w.weight2 = F(15); w.weight3 = F(16);
                        bw[vi++] = w;
                    }
                    else if (p[0] == "t") { tri[ti++] = int.Parse(p[1], ci); tri[ti++] = int.Parse(p[2], ci); tri[ti++] = int.Parse(p[3], ci); }
                    else if (p[0] == "c") expect = int.Parse(p[1], ci);
                    else if (p[0] == "p")
                    {
                        Func<int, float> F = j => float.Parse(p[j], ci);
                        oi.Add(int.Parse(p[1], ci)); ov.Add(new Vector3(F(2), F(3), F(4))); on.Add(new Vector3(F(5), F(6), F(7)));
                    }
                }
                a = new object[] { v, nrm, uv, bw, tri, expect, oi.ToArray(), ov.ToArray(), on.ToArray() };
            }
            augCache[file] = a;
        }
        return a;
    }
    static Mesh AugmentWith(Mesh src, object[] a, string fname)
    {
        Vector3[] av = (Vector3[])a[0], an = (Vector3[])a[1]; Vector2[] auv = (Vector2[])a[2]; BoneWeight[] abw = (BoneWeight[])a[3]; int[] at = (int[])a[4];
        Mesh m = UnityEngine.Object.Instantiate(src); m.name = src.name;
        int n0 = src.vertexCount, n1 = n0 + av.Length;
        if (src.vertices == null || src.vertices.Length != n0) { Log("aug " + fname + ": vertices not readable, skipped"); return null; }
        Vector3[] V = Grow(src.vertices, av, n0), N = Grow(src.normals, an, n0);
        Vector2[] UV = Grow(src.uv, auv, n0);
        Vector4[] tg0 = src.tangents; Vector4[] TG = new Vector4[n1];
        for (int i = 0; i < n1; i++) TG[i] = i < tg0.Length ? tg0[i] : new Vector4(1, 0, 0, 1);
        // v278: real tangents for the added faces (each has its own three vertices), so bump maps light them right
        for (int i = 0; i + 2 < at.Length; i += 3)
        {
            int ia = at[i], ib = at[i + 1], ic = at[i + 2];
            if (ia >= av.Length || ib >= av.Length || ic >= av.Length || ia < 0 || ib < 0 || ic < 0) continue;
            Vector3 e1 = av[ib] - av[ia], e2 = av[ic] - av[ia]; Vector2 d1 = auv[ib] - auv[ia], d2 = auv[ic] - auv[ia];
            float r = d1.x * d2.y - d2.x * d1.y; if (Mathf.Abs(r) < 1e-12f) continue; r = 1f / r;
            Vector3 tt = (e1 * d2.y - e2 * d1.y) * r, bb = (e2 * d1.x - e1 * d2.x) * r;
            Vector3 nn = an[ia]; tt = (tt - nn * Vector3.Dot(nn, tt)).normalized;
            float w = Vector3.Dot(Vector3.Cross(nn, tt), bb) < 0f ? -1f : 1f;
            Vector4 T4 = new Vector4(tt.x, tt.y, tt.z, w);
            TG[n0 + ia] = T4; TG[n0 + ib] = T4; TG[n0 + ic] = T4;
        }
        BoneWeight[] BW = Grow(src.boneWeights, abw, n0);
        int[] T0 = src.triangles; int[] T = new int[T0.Length + at.Length];
        Array.Copy(T0, T, T0.Length);
        for (int i = 0; i < at.Length; i++) T[T0.Length + i] = at[i] + n0;
        int[] oIdx = a.Length > 6 ? (int[])a[6] : null;
        if (oIdx != null && oIdx.Length > 0)
        {
            if ((int)a[5] == n0)
            {
                Vector3[] oV = (Vector3[])a[7], oN = (Vector3[])a[8];
                for (int i = 0; i < oIdx.Length; i++) if (oIdx[i] >= 0 && oIdx[i] < n0) { V[oIdx[i]] = oV[i]; if (N.Length == n1) N[oIdx[i]] = oN[i]; }
            }
            else Log("aug " + fname + ": vertex count " + n0 + " != " + a[5] + ", overrides skipped");
        }
        m.vertices = V;
        if (N.Length == n1) m.normals = N;
        m.tangents = TG;
        if (UV.Length == n1) m.uv = UV;
        Vector2[] uv2 = src.uv2; if (uv2 != null && uv2.Length == n0) m.uv2 = Grow(uv2, new Vector2[av.Length], n0);
        Color[] col = src.colors; if (col != null && col.Length == n0) { Color[] w = new Color[av.Length]; for (int i = 0; i < w.Length; i++) w[i] = Color.white; m.colors = Grow(col, w, n0); }
        m.boneWeights = BW;
        m.triangles = T;
        m.RecalculateBounds();
        return m;
    }
    static T[] Grow<T>(T[] head, T[] tail, int n0)
    {
        if (head == null || head.Length != n0) return head ?? new T[0];
        T[] r = new T[n0 + tail.Length]; Array.Copy(head, r, n0); Array.Copy(tail, 0, r, n0, tail.Length); return r;
    }

    // Light + motes on the bone that drives the fist mesh (found from the mesh's bind poses).
    // v278: warpfire at the braziers of his lower arms (they ride his chest; their places in boneripper_lower_braziers.txt)
    static void AddLowerBrazierFire(UnitMenuController umc)
    {
        if (!System.IO.File.Exists(BoneDir + "boneripper_lower_braziers.txt") || umc.animator == null) return;
        Transform root = umc.animator.transform;
        if (root.Find("boneripper_lower_warpfire") != null) return;
        var ci = System.Globalization.CultureInfo.InvariantCulture; int k = 0;
        // v319: the lower censers are rigid on his chest bone (rig_spine3), so their fire rides that bone too
        Transform chest = null; Matrix4x4 chestBind = Matrix4x4.identity;
        foreach (SkinnedMeshRenderer s in umc.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (s == null || s.sharedMesh == null || s.bones == null) continue;
            Matrix4x4[] bp = s.sharedMesh.bindposes;
            for (int b = 0; b < s.bones.Length && b < bp.Length; b++)
                if (s.bones[b] != null && s.bones[b].name == "rig_spine3") { chest = s.bones[b]; chestBind = bp[b]; break; }
            if (chest != null) break;
        }
        if (chest != null && chest.Find("boneripper_lower_warpfire") != null) return;
        foreach (string line in System.IO.File.ReadAllLines(BoneDir + "boneripper_lower_braziers.txt"))
        {
            string[] p = line.Split(' '); if (p.Length < 3) continue;
            GameObject go = new GameObject("boneripper_lower_warpfire");
            Vector3 at = new Vector3(float.Parse(p[0], ci), float.Parse(p[1], ci), float.Parse(p[2], ci));
            if (BrStretchOn()) at = BrLift(at);
            if (chest != null) { go.transform.SetParent(chest, false); go.transform.localPosition = chestBind.MultiplyPoint3x4(at); }
            else { go.transform.SetParent(root, false); go.transform.localPosition = at; }
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(0.35f, 1f, 0.22f); l.range = 2.0f; l.intensity = 1.3f; l.shadows = LightShadows.None;
            warpLights.Add(l);
            if (!moteFailed)
            {
                try { AddMotes(go, null); ParticleSystem ps = go.GetComponent<ParticleSystem>(); if (ps != null) { ps.emissionRate = 4f; ps.startSize = 0.035f; ps.startSpeed = 0.05f; ps.startLifetime = 0.8f; ps.maxParticles = 12; } }
                catch (Exception e) { moteFailed = true; Log("motes skipped: " + e.Message); }
            }
            try { AddCenserSmoke(go); } catch (Exception e) { Log("censer smoke skipped: " + e.Message); }
            k++;
        }
        Log("Boneripper: warpfire at " + k + " lower censer(s)" + (chest != null ? ", riding his chest" : ", on his root"));
        try { if (k > 0 && chest != null) TestSeen("br_baked"); } catch { }
        try { if (k > 0) TestSeen("br_lore"); } catch { }
    }
    static void AddFistFire(UnitMenuController umc, string prefix)
    {
        SkinnedMeshRenderer[] ss = umc.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < ss.Length; i++)
        {
            SkinnedMeshRenderer s = ss[i];
            if (s == null || !s.name.StartsWith(prefix) || s.sharedMesh == null) continue;
            Transform[] bones = s.bones; Matrix4x4[] bp = s.sharedMesh.bindposes;
            if (bones == null || bones.Length == 0) { if (breathTries == 0) Log("Boneripper breath: " + s.name + " has no bones, looking at the next helm part"); continue; }   // v337
            Mesh bo; if ((bp == null || bp.Length == 0) && augOrig.TryGetValue(s.sharedMesh, out bo) && bo != null) bp = bo.bindposes;   // v334
            Vector3 c = s.sharedMesh.bounds.center;
            Transform best = null; Vector3 local = Vector3.zero; float bd = float.MaxValue;
            for (int b = 0; b < bones.Length && b < bp.Length; b++)
            {
                if (bones[b] == null) continue;
                Vector3 origin = bp[b].inverse.MultiplyPoint3x4(Vector3.zero);
                float d = (origin - c).sqrMagnitude;
                if (d < bd) { bd = d; best = bones[b]; local = bp[b].MultiplyPoint3x4(c); }
            }
            if (best == null) best = s.rootBone;
            if (best == null) return;
            if (best.Find("boneripper_warpfire") != null) return;
            GameObject go = new GameObject("boneripper_warpfire");
            go.transform.SetParent(best, false);
            go.transform.localPosition = local;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(0.35f, 1f, 0.22f); l.range = 2.4f; l.intensity = 1.5f; l.shadows = LightShadows.None;
            warpLights.Add(l);
            if (!moteFailed)
            {
                try
                {
                    AddMotes(go, null);
                    ParticleSystem ps = go.GetComponent<ParticleSystem>();
                    if (ps != null) { ps.emissionRate = 5f; ps.startSize = 0.04f; ps.startSpeed = 0.05f; ps.startLifetime = 0.8f; ps.maxParticles = 14; }
                }
                catch (Exception e) { moteFailed = true; Log("motes skipped: " + e.Message); }
            }
            try { AddCenserSmoke(go); } catch (Exception e) { Log("censer smoke skipped: " + e.Message); }
            Log("Boneripper warpfire at " + best.name + " (" + prefix + ")");
            return;
        }
    }


    // ---------------------------------------------------------------- Boneripper's warpstone & machinery
    // A few frames after his body loads (so the pose is evaluated), rays are cast at his skinned mesh from
    // offsets around the exposed spine/neck/pelvis bones; warpstone shards (iron collar, brass rivets) and a
    // brass-banded warp-engine are built where they hit and parented to the bone, so they move with him.
    static bool mechFailed;
    static readonly Dictionary<int, int> mechDue = new Dictionary<int, int>();
    struct MechSpec { public BoneId bone; public Vector3 off, dir, tilt; public bool engine; public float size;
        public MechSpec(BoneId b, float ox, float oy, float oz, float dx, float dy, float dz, bool e, float sz, float tx, float ty, float tz)
        { bone = b; off = new Vector3(ox, oy, oz); dir = new Vector3(dx, dy, dz); engine = e; size = sz; tilt = new Vector3(tx, ty, tz); } }
    static readonly MechSpec[] mechSpecs = {
        new MechSpec(BoneId.RIG_SPINE3, -0.48f, 0.16f, -1.6f, 0, 0, 1, false, 0.44f, -0.45f, 0.55f, 0),
        new MechSpec(BoneId.RIG_SPINE3, -0.34f, 0.36f, -1.6f, 0, 0, 1, false, 0.30f, -0.25f, 0.75f, 0),
        new MechSpec(BoneId.RIG_SPINE3, 0.50f, 0.12f, -1.6f, 0, 0, 1, false, 0.40f, 0.45f, 0.55f, 0),
        new MechSpec(BoneId.RIG_SPINE3, 0.36f, 0.34f, -1.6f, 0, 0, 1, false, 0.28f, 0.25f, 0.75f, 0),
        new MechSpec(BoneId.RIG_NECK1, -0.30f, 0.6f, -0.35f, 0, -1, 0, false, 0.30f, -0.4f, 0.6f, -0.3f),
        new MechSpec(BoneId.RIG_NECK1, -0.42f, 0.6f, -0.40f, 0, -1, 0, false, 0.22f, -0.6f, 0.5f, -0.2f),
        new MechSpec(BoneId.RIG_SPINE2, -0.26f, -0.30f, -1.6f, 0, 0, 1, false, 0.22f, -0.5f, 0.2f, 0),
        new MechSpec(BoneId.RIG_SPINE2, 0.24f, -0.34f, -1.6f, 0, 0, 1, false, 0.20f, 0.5f, 0.2f, 0),
        new MechSpec(BoneId.RIG_SPINE3, 0, -0.10f, -1.6f, 0, 0, 1, true, 1f, 0, 0, -1),
        new MechSpec(BoneId.RIG_PELVIS, -0.36f, 0.05f, -1.6f, 0, 0, 1, false, 0.24f, -0.6f, 0.3f, -0.2f),
        new MechSpec(BoneId.RIG_PELVIS, 0.34f, 0.02f, -1.6f, 0, 0, 1, false, 0.22f, 0.6f, 0.3f, -0.2f),
    };

    public static void OnMenuLateUpdate(UnitMenuController umc)
    {
        try { KratchMenuLateUpdate(umc); } catch (Exception e) { if (!kratchLateFailed) Debug.LogError("[Personae] kratch menu update: " + e); kratchLateFailed = true; }
        try { SkrolkFliesUpdate(umc); } catch (Exception e) { fliesFailed = true; Debug.LogError("[Personae] Skrolk flies: " + e); }
        try { PersonaDescFit(); } catch (Exception e) { if (descLogs++ < 5) Debug.LogError("[Personae] persona desc fit: " + e); }
        try { SlaveSweep(); } catch (Exception e) { if (descLogs++ < 5) Debug.LogError("[Personae] slave sweep: " + e); }
        if (mechFailed || mechDue.Count == 0 || umc == null) return;
        int id = umc.GetInstanceID(), due;
        if (!mechDue.TryGetValue(id, out due) || Time.frameCount < due) return;
        mechDue.Remove(id);
        try { BuildMech(umc); }
        catch (Exception e) { mechFailed = true; Debug.LogError("[Personae] Boneripper machinery failed: " + e); }
    }

    class MeshAcc { public List<Vector3> v = new List<Vector3>(); public List<int> t = new List<int>(); }
    static void Tri(MeshAcc m, Vector3 a, Vector3 b, Vector3 c) { int n = m.v.Count; m.v.Add(a); m.v.Add(b); m.v.Add(c); m.t.Add(n); m.t.Add(n + 1); m.t.Add(n + 2); }
    static void AddShard(MeshAcc m, Quaternion R, Vector3 p, float r, float L)
    {
        const int S = 6; Vector3[] lo = new Vector3[S], hi = new Vector3[S];
        for (int i = 0; i < S; i++)
        {
            float a = 2 * Mathf.PI * i / S, b = 2 * Mathf.PI * (i + 0.5f) / S;
            lo[i] = p + R * new Vector3(r * Mathf.Cos(a), -0.25f * L, r * Mathf.Sin(a));
            hi[i] = p + R * new Vector3(r * 0.8f * Mathf.Cos(b), 0.55f * L, r * 0.8f * Mathf.Sin(b));
        }
        Vector3 tip = p + R * new Vector3(0, L, 0), bot = p + R * new Vector3(0, -0.25f * L, 0);
        for (int i = 0; i < S; i++)
        {
            int j = (i + 1) % S;
            Tri(m, lo[i], hi[i], lo[j]); Tri(m, lo[j], hi[i], hi[j]); Tri(m, hi[i], tip, hi[j]); Tri(m, lo[j], bot, lo[i]);
        }
    }
    static void AddCyl(MeshAcc m, Quaternion R, Vector3 p, float r, float h, int S, float y0)
    {
        Vector3[] a = new Vector3[S], b = new Vector3[S];
        for (int i = 0; i < S; i++)
        {
            float ang = 2 * Mathf.PI * i / S;
            a[i] = p + R * new Vector3(r * Mathf.Cos(ang), y0, r * Mathf.Sin(ang));
            b[i] = p + R * new Vector3(r * Mathf.Cos(ang), y0 + h, r * Mathf.Sin(ang));
        }
        Vector3 c0 = p + R * new Vector3(0, y0, 0), c1 = p + R * new Vector3(0, y0 + h, 0);
        for (int i = 0; i < S; i++)
        {
            int j = (i + 1) % S;
            Tri(m, a[i], b[i], a[j]); Tri(m, a[j], b[i], b[j]); Tri(m, a[j], c0, a[i]); Tri(m, b[i], c1, b[j]);
        }
    }
    static void AddBox(MeshAcc m, Quaternion R, Vector3 p, Vector3 e)
    {
        Vector3[] c = new Vector3[8];
        for (int i = 0; i < 8; i++) c[i] = p + R * new Vector3((i & 4) != 0 ? e.x : -e.x, (i & 2) != 0 ? e.y : -e.y, (i & 1) != 0 ? e.z : -e.z);
        int[] q = { 0,1,3,2, 4,6,7,5, 0,4,5,1, 2,3,7,6, 0,2,6,4, 1,5,7,3 };
        for (int f = 0; f < 6; f++) { Tri(m, c[q[f*4]], c[q[f*4+1]], c[q[f*4+2]]); Tri(m, c[q[f*4]], c[q[f*4+2]], c[q[f*4+3]]); }
    }
    static Quaternion Up(Vector3 d) { return Quaternion.FromToRotation(Vector3.up, d.normalized); }

    static bool RayMesh(List<Vector3> tv, Vector3 o, Vector3 d, out Vector3 hit, out Vector3 nrm)
    {
        float best = float.MaxValue; hit = nrm = Vector3.zero;
        for (int i = 0; i + 2 < tv.Count; i += 3)
        {
            Vector3 v0 = tv[i], e1 = tv[i + 1] - v0, e2 = tv[i + 2] - v0, pv = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, pv); if (Mathf.Abs(det) < 1e-9f) continue;
            float inv = 1f / det; Vector3 s = o - v0; float u = Vector3.Dot(s, pv) * inv; if (u < 0 || u > 1) continue;
            Vector3 q = Vector3.Cross(s, e1); float v = Vector3.Dot(d, q) * inv; if (v < 0 || u + v > 1) continue;
            float t = Vector3.Dot(e2, q) * inv; if (t <= 0 || t >= best) continue;
            best = t; hit = o + d * t; nrm = Vector3.Cross(e1, e2).normalized;
        }
        if (best == float.MaxValue) return false;
        if (Vector3.Dot(nrm, d) > 0) nrm = -nrm;
        return true;
    }

    static Texture2D Solid(Color c, float noise, int seed)
    {
        Texture2D t = new Texture2D(32, 32, TextureFormat.ARGB32, true);
        System.Random rnd = new System.Random(seed);
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
        {
            float k = 1f + noise * ((float)rnd.NextDouble() - 0.5f);
            t.SetPixel(x, y, new Color(c.r * k, c.g * k, c.b * k, c.a));
        }
        t.Apply(true); return t;
    }
    static Material mWarp, mIron, mBrass;
    static Material MechMat(Material baseMat, Color col, float noise, bool glow, Material emiBase)
    {
        Material m = new Material(glow && emiBase != null ? emiBase : baseMat);
        m.name = "boneripper_mech";
        string tf = glow ? "mech_warp.png" : col.r > 0.5f ? "mech_brass.png" : "mech_iron.png";
        Texture2D tex = BoneTex(tf);
        if (tex != null) tex.wrapMode = TextureWrapMode.Repeat;
        m.SetTexture("_MainTex", tex != null ? tex : Solid(col, noise, col.GetHashCode()));
        if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", Solid(new Color(0.5f, 0.5f, 1f, 1f), 0, 1));
        if (m.HasProperty("_SpecTex")) m.SetTexture("_SpecTex", Solid(glow ? new Color(0.9f, 0.9f, 0.9f, 1f) : new Color(0.5f, 0.5f, 0.5f, 0.6f), 0, 2));
        if (glow && m.HasProperty("_Illum"))
        {
            m.SetTexture("_Illum", Solid(Color.white, 0, 3));
            if (m.HasProperty("_GlowColor")) m.SetColor("_GlowColor", new Color(0.3f, 1f, 0.2f, 1f));
            if (m.HasProperty("_GlowStrength")) m.SetFloat("_GlowStrength", 2.2f);
        }
        if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
        return m;
    }

    static void BuildMech(UnitMenuController umc)
    {
        if (umc.BonesTr == null) return;
        Transform root = umc.transform;
        Transform sp3, pel;
        if (!umc.BonesTr.TryGetValue(BoneId.RIG_SPINE3, out sp3) || !umc.BonesTr.TryGetValue(BoneId.RIG_PELVIS, out pel) || sp3 == null || pel == null) { Log("machinery: bones missing"); return; }
        if (sp3.Find("boneripper_mech") != null) return;   // already built for this skeleton
        // skinned triangles in root space (current pose); materials to clone from
        List<Vector3> tv = new List<Vector3>(); Material baseMat = null, emiBase = null;
        SkinnedMeshRenderer[] ss = umc.GetComponentsInChildren<SkinnedMeshRenderer>(false);
        Mesh baked = new Mesh();
        for (int k = 0; k < ss.Length; k++)
        {
            SkinnedMeshRenderer s = ss[k];
            if (s == null || s.sharedMesh == null || !s.enabled) continue;
            string n = s.name;
            if (n.Contains("_LOD") && !n.EndsWith("_LOD0")) continue;
            Material[] ms = s.sharedMaterials;
            for (int i = 0; i < ms.Length; i++)
            {
                if (ms[i] == null) continue;
                if (emiBase == null && ms[i].name.StartsWith("boneripper_") && ms[i].HasProperty("_Illum")) emiBase = ms[i];
                if (baseMat == null && ms[i].name.Contains("gear_arm")) baseMat = ms[i];
            }
            s.BakeMesh(baked);
            Vector3[] v = baked.vertices; int[] t = baked.triangles;
            Matrix4x4 toRoot = root.worldToLocalMatrix * s.transform.localToWorldMatrix;
            for (int i = 0; i < t.Length; i++) tv.Add(toRoot.MultiplyPoint3x4(v[t[i]]));
        }
        UnityEngine.Object.Destroy(baked);
        if (tv.Count == 0) { Log("machinery: no skinned triangles"); return; }
        if (baseMat == null) for (int k = 0; k < ss.Length && baseMat == null; k++) if (ss[k] != null && ss[k].sharedMaterial != null) baseMat = ss[k].sharedMaterial;
        if (mWarp == null)
        {
            mWarp = MechMat(baseMat, new Color(0.30f, 0.95f, 0.22f, 1f), 0.25f, true, emiBase);
            mIron = MechMat(baseMat, new Color(0.22f, 0.23f, 0.24f, 1f), 0.3f, false, null);
            mBrass = MechMat(baseMat, new Color(0.72f, 0.50f, 0.22f, 1f), 0.25f, false, null);
        }
        // scale from bind pose: spine3 sits 0.64 from the pelvis there
        float k_ = (root.InverseTransformPoint(sp3.position) - root.InverseTransformPoint(pel.position)).magnitude / 0.6406f;
        if (k_ < 0.2f || k_ > 5f) k_ = 1f;
        int built = 0;
        for (int si = 0; si < mechSpecs.Length; si++)
        {
            MechSpec sp = mechSpecs[si]; Transform bone;
            if (!umc.BonesTr.TryGetValue(sp.bone, out bone) || bone == null) continue;
            Vector3 b = root.InverseTransformPoint(bone.position), hit, n;
            if (!RayMesh(tv, b + sp.off * k_, sp.dir.normalized, out hit, out n)) { Log("machinery: ray " + si + " missed"); continue; }
            MeshAcc warp = new MeshAcc(), iron = new MeshAcc(), brass = new MeshAcc();
            float z = sp.size * k_;
            Vector3 coreAt = Vector3.zero;
            if (!sp.engine)
            {
                Vector3 up = (n + sp.tilt).normalized;
                AddShard(warp, Up(up), hit - up * 0.05f * k_, 0.075f * z / 0.4f, z);
                AddCyl(iron, Up(n), hit - n * 0.02f * k_, 0.11f * z / 0.4f, 0.05f * k_, 10, 0);
                Vector3 side = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, fw = Vector3.Cross(n, side);
                for (int r = 0; r < 4; r++)
                {
                    float a = r * Mathf.PI / 2;
                    AddCyl(brass, Up(n), hit + (side * Mathf.Cos(a) + fw * Mathf.Sin(a)) * 0.12f * z / 0.4f + n * 0.02f * k_, 0.018f * k_, 0.03f * k_, 6, 0);
                }
            }
            else
            {
                Quaternion R = Up(n); Vector3 x = Vector3.right; Quaternion Rc = Up(x);
                Vector3 c = hit + n * 0.2f * k_;
                AddBox(iron, R, hit + n * 0.02f * k_, new Vector3(0.36f, 0.02f, 0.26f) * k_);
                AddCyl(iron, Rc, c, 0.16f * k_, 0.72f * k_, 14, -0.36f * k_);
                float[] bands = { -0.31f, -0.13f, 0.13f, 0.31f };
                for (int i = 0; i < bands.Length; i++) AddCyl(brass, Rc, c + x * bands[i] * k_, 0.172f * k_, 0.04f * k_, 14, -0.02f * k_);
                Vector3 core = c + n * 0.19f * k_; coreAt = core;
                AddShard(warp, Up(n + new Vector3(0, 0.3f, 0)), core - n * 0.05f * k_, 0.07f * k_, 0.22f * k_);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI / 2 + Mathf.PI / 4; Vector3 o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    AddCyl(brass, Up(n + o * 0.25f), core - n * 0.04f * k_ + o * 0.08f * k_, 0.012f * k_, 0.26f * k_, 6, 0);
                }
                for (int i = -1; i <= 1; i += 2)
                {
                    float sx = 0.22f * i; Vector3 pd = new Vector3(sx * 0.6f, 1, -0.35f).normalized;
                    Vector3 base_ = c + x * sx * k_ + new Vector3(0, 0.08f, 0) * k_;
                    AddCyl(iron, Up(pd), base_, 0.05f * k_, 0.42f * k_, 10, 0);
                    AddCyl(brass, Up(pd), base_ + pd * 0.4f * k_, 0.062f * k_, 0.05f * k_, 10, 0);
                }
            }
            GameObject holder = new GameObject(si == 0 ? "boneripper_mech" : "boneripper_mech_" + si);
            holder.transform.SetParent(root, false);
            holder.layer = bone.gameObject.layer;
            MakePart(holder, warp, mWarp); MakePart(holder, iron, mIron); MakePart(holder, brass, mBrass);
            holder.transform.SetParent(bone, true);
            if (sp.engine)
            {
                GameObject lg = new GameObject("boneripper_engine_light");
                lg.transform.SetParent(root, false); lg.transform.localPosition = coreAt; lg.transform.SetParent(bone, true);
                Light l = lg.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(0.35f, 1f, 0.22f); l.range = 2.0f * k_; l.intensity = 1.3f; l.shadows = LightShadows.None;
                warpLights.Add(l);
                if (!moteFailed) { try { AddMotes(lg, null); } catch (Exception e) { moteFailed = true; Log("motes skipped: " + e.Message); } }
            }
            built++;
        }
        Log("Boneripper machinery built: " + built + "/" + mechSpecs.Length + " (scale " + k_.ToString("0.00") + ", " + (tv.Count / 3) + " tris)");
    }
    static void MakePart(GameObject holder, MeshAcc acc, Material mat)
    {
        if (acc.v.Count == 0 || mat == null) return;
        GameObject go = new GameObject(mat == mWarp ? "warpstone" : mat == mIron ? "iron" : "brass");
        go.layer = holder.layer;
        go.transform.SetParent(holder.transform, false);
        Mesh m = new Mesh(); m.name = "boneripper_" + go.name;
        m.vertices = acc.v.ToArray(); m.triangles = acc.t.ToArray();
        Vector2[] uv = new Vector2[acc.v.Count]; Vector4[] tg = new Vector4[acc.v.Count];
        float tile = 1f / (0.35f * Mathf.Max(0.2f, holder.transform.lossyScale.x > 0 ? 1f : 1f));
        for (int i = 0; i + 2 < uv.Length; i += 3)
        {
            Vector3 a0 = acc.v[i], a1 = acc.v[i + 1], a2 = acc.v[i + 2], fn = Vector3.Cross(a1 - a0, a2 - a0);
            float ax = Mathf.Abs(fn.x), ay = Mathf.Abs(fn.y), az = Mathf.Abs(fn.z);
            for (int j = 0; j < 3; j++)
            {
                Vector3 p = acc.v[i + j];
                uv[i + j] = (ax >= ay && ax >= az) ? new Vector2(p.z, p.y) * tile : (ay >= az ? new Vector2(p.x, p.z) * tile : new Vector2(p.x, p.y) * tile);
                tg[i + j] = new Vector4(1, 0, 0, 1);
            }
        }
        m.uv = uv; m.RecalculateNormals(); m.tangents = tg; m.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = m;
        MeshRenderer r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true;
    }

    // ---------------------------------------------------------------- Thanquol's staff (texture only, his alone)
    public const int THANQUOL_STAFF_ITEM = 57;   // ItemId.STAFF
    public const int THANQUOL_HORNED_STAFF = 1703; // Staff of the Horned One
    static bool staffFailed;
    static Material staffMat, sigilMat;
    static string ThanquolDir { get { return SkavenRoot + "thanquol/"; } }
    static Texture2D LoadTexFrom(string dir, string name, bool linear)
    {
        Texture2D t = new Texture2D(4, 4, TextureFormat.ARGB32, true, linear);
        t.LoadImage(System.IO.File.ReadAllBytes(dir + name));
        t.name = name; t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 4;
        return t;
    }
    static Mesh emptyMesh;
    static void TrySwapStaff(ItemController ic)
    {
        try
        {
            if (System.IO.File.Exists(ThanquolDir + "disable.txt")) { Log("staff swap disabled by disable.txt"); staffFailed = true; return; }
            Renderer[] rs = ic.GetComponentsInChildren<Renderer>(true);
            int n = 0;
            for (int i = 0; i < rs.Length; i++)
            {
                Renderer r = rs[i];
                Material m = r.sharedMaterial;
                if (m == null || m.mainTexture == null || !m.mainTexture.name.StartsWith("ska_staff_01")) continue;
                // v401: the rag that hung from the ram skull: with the skull gone it took the rune-painted staff texture and
                // swung out beside the haft in his cast (the "rune-carved hook"). It goes with the skull.
                Mesh cm0 = r is SkinnedMeshRenderer ? ((SkinnedMeshRenderer)r).sharedMesh : r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
                if (cm0 != null && cm0.name.StartsWith("ska_staff_01_cloth") && ThanquolLookOn())
                {
                    Cloth cl = r.GetComponent<Cloth>(); if (cl != null) cl.enabled = false;
                    if (emptyMesh == null)
                    {   // v403: one degenerate triangle, not an empty mesh (a zero-size vertex buffer makes d3d11 complain)
                        emptyMesh = new Mesh(); emptyMesh.name = "ska_staff_01_cloth_gone";
                        emptyMesh.vertices = new Vector3[3]; emptyMesh.triangles = new int[] { 0, 0, 0 };
                        var bw = new BoneWeight[3]; for (int q = 0; q < 3; q++) bw[q].weight0 = 1f; emptyMesh.boneWeights = bw;
                        emptyMesh.bindposes = cm0.bindposes != null && cm0.bindposes.Length > 0 ? cm0.bindposes : new Matrix4x4[] { Matrix4x4.identity };
                        emptyMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 0.01f);
                    }
                    if (r is SkinnedMeshRenderer) ((SkinnedMeshRenderer)r).sharedMesh = emptyMesh; else r.GetComponent<MeshFilter>().sharedMesh = emptyMesh;
                    Log("Thanquol staff: the rag under the old skull removed (" + cm0.name + ")"); TestSeen("th_staff_rag");
                    continue;
                }
                bool sigil = TrySigil(r);   // v280: the copper sigil of the Horned Rat in place of the ram skull
                if ((sigil ? sigilMat : staffMat) == null)
                {
                    Log("staff shader: " + (m.shader != null ? m.shader.name : "null"));
                    string dir = sigil ? ThanquolLookDir : ThanquolDir;
                    Material nm = new Material(m); nm.name = sigil ? "thanquol_sigil" : "thanquol_staff";
                    Shader em = PersonaEmissive(true);
                    if (em != null) { nm.shader = em; Log("staff uses emissive shader"); }
                    else Log("emissive shader not found - runes painted without glow");
                    nm.SetTexture("_MainTex", LoadTexFrom(dir, "thanquol_staff_diff.png", false));
                    nm.SetTexture("_BumpMap", LoadTexFrom(dir, "thanquol_staff_norm.png", true));
                    nm.SetTexture("_SpecTex", LoadTexFrom(dir, "thanquol_staff_spec.png", false));
                    if (em != null)
                    {
                        nm.SetTexture("_Illum", LoadTexFrom(dir, "thanquol_staff_glow.png", false));
                        nm.SetColor("_GlowColor", new Color(0.3f, 1f, 0.2f, 1f));
                        nm.SetFloat("_GlowStrength", 2.5f);
                    }
                    if (sigil) sigilMat = nm; else staffMat = nm;
                }
                r.sharedMaterial = sigil ? sigilMat : staffMat; n++;
                MeshRenderer piece; if (sigil && sigilPieces.TryGetValue(r, out piece) && piece != null) { piece.sharedMaterial = sigilMat; piece.enabled = r.enabled; piece.gameObject.layer = r.gameObject.layer; }
                Mesh sm = r is SkinnedMeshRenderer ? ((SkinnedMeshRenderer)r).sharedMesh : r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
                if (sm != null && sm.name.StartsWith("ska_staff_01") && !sm.name.StartsWith("ska_staff_01_cloth"))
                    AddWarpLight(r.transform, ic, sigil ? new Vector3(0f, 1.10f, 0f) : new Vector3(0.02f, 0.97f, 0.04f));
            }
            Log("Thanquol staff swapped on " + n + " renderer(s)");
        }
        catch (Exception e) { staffFailed = true; Debug.LogError("[Personae] Thanquol staff swap failed: " + e); }
    }

    // A flickering warp-green light and drifting motes at the ram skull (mesh space: the skull sits at y ~0.95).
    static readonly List<Light> warpLights = new List<Light>();
    static Material moteMat; static bool moteFailed;
    static void AddWarpLight(Transform staff, ItemController ic, Vector3 at)
    {
        try
        {
            if (staff.Find("thanquol_warplight") != null) return;
            GameObject go = new GameObject("thanquol_warplight");
            go.transform.SetParent(staff, false);
            go.transform.localPosition = at;
            // v395: no point light any more: it lit Thanquol's head too brightly. The skull's own glow and the motes stay.
            Log("warp motes anchor added (no light)");
            if (moteFailed) return;
            try { AddMotes(go, ic); } catch (Exception e) { moteFailed = true; Log("motes skipped: " + e.Message); }
        }
        catch (Exception e) { Log("warp light failed: " + e.Message); }
    }
    const float MOTE_RADIUS = 0.035f;
    static void AddMotes(GameObject go, ItemController ic)
    {
        if (moteMat == null)
        {
            Shader sh = Shader.Find("Particles/Additive");
            if (sh == null) sh = Shader.Find("Legacy Shaders/Particles/Additive");
            if (sh == null) sh = Shader.Find("Mobile/Particles/Additive");
            if (sh != null) moteMat = new Material(sh);
            else
            {
                if (fTrailMat == null) fTrailMat = typeof(WeaponTrail).GetField("_material", BindingFlags.NonPublic | BindingFlags.Instance);
                WeaponTrail[] wts = ic != null ? ic.GetComponents<WeaponTrail>() : new WeaponTrail[0];
                for (int i = 0; i < wts.Length && moteMat == null; i++) { Material m = fTrailMat.GetValue(wts[i]) as Material; if (m != null) moteMat = new Material(m); }
            }
            if (moteMat == null) { moteFailed = true; Log("no particle shader found - motes skipped"); return; }
            Texture2D dot = new Texture2D(32, 32, TextureFormat.ARGB32, false);
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            {
                float dx = (x - 15.5f) / 15.5f, dy = (y - 15.5f) / 15.5f, f = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)); f *= f;
                dot.SetPixel(x, y, new Color(f, f, f, f));
            }
            dot.Apply(); dot.wrapMode = TextureWrapMode.Clamp;
            moteMat.mainTexture = dot; moteMat.name = "thanquol_motes";
            if (moteMat.HasProperty("_TintColor")) moteMat.SetColor("_TintColor", new Color(0.3f, 1f, 0.2f, 0.6f));
            Log("mote material: " + moteMat.shader.name);
        }
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        // v310: the motes rise from the warpstone itself. Without a shape Unity emits from a 1 m wide cone, which made
        // a loose green aura around the whole model: now a small sphere at the source, slow, few and short-lived.
        ps.startLifetime = 1.0f; ps.startSpeed = 0.04f; ps.startSize = 0.04f;
        ps.startColor = new Color(0.4f, 1f, 0.3f, 0.9f); ps.gravityModifier = -0.03f;
        ps.simulationSpace = ParticleSystemSimulationSpace.World; ps.maxParticles = 24;
        ps.emissionRate = 6f;
        try { var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = MOTE_RADIUS; } catch (Exception e) { Log("mote shape skipped: " + e.Message); }
        TestSeen("motes_tight");
        ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = moteMat;
        ps.Play();
        Log("motes added");
    }
    static Material smokeMat;
    static void AddCenserSmoke(GameObject parent)
    {
        // v278: warp-tainted smoke curling up out of a censer's vent holes
        if (smokeMat == null)
        {
            Shader sh = Shader.Find("Sprites/Default");   // v337: draws in game (Skrolk's flies use it); "Alpha Blended Factor" showed nothing
            if (sh == null) sh = Shader.Find("Particles/Alpha Blended");
            if (sh == null) sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (sh == null) sh = Shader.Find("Mordheim/Alpha Blended Factor");
            // v303: the game build carries none of Unity's stock particle shaders (the breath and the censer smoke were
            // silently never made): borrow an alpha-blended particle shader from the game's own loaded materials
            if (sh == null)
            {
                Material[] all = Resources.FindObjectsOfTypeAll<Material>();
                for (int i = 0; i < all.Length && sh == null; i++)
                    if (all[i] != null && all[i].shader != null && all[i].shader.name.Contains("Alpha Blended")) sh = all[i].shader;
                for (int i = 0; i < all.Length && sh == null; i++)
                    if (all[i] != null && all[i].shader != null && all[i].shader.name.Contains("Particle")) sh = all[i].shader;
            }
            if (sh == null && moteMat != null) sh = moteMat.shader;
            if (sh == null) { Log("smoke: no particle shader found - censer smoke and breath skipped"); return; }
            Log("smoke shader: " + sh.name);
            smokeMat = new Material(sh);
            Texture2D puff = new Texture2D(64, 64, TextureFormat.ARGB32, false);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float dx = (x - 31.5f) / 31.5f, dy = (y - 31.5f) / 31.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
                float n = Mathf.PerlinNoise(x * 0.11f, y * 0.11f) * 0.6f + 0.4f;
                float f = Mathf.Clamp01(1f - r); f = f * f * n;
                puff.SetPixel(x, y, new Color(1f, 1f, 1f, f));
            }
            puff.Apply(); puff.wrapMode = TextureWrapMode.Clamp;
            smokeMat.mainTexture = puff; smokeMat.name = "boneripper_censer_smoke";
            if (smokeMat.HasProperty("_TintColor")) smokeMat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
        }
        GameObject go = new GameObject("boneripper_censer_smoke");
        go.transform.SetParent(parent.transform, false);
        go.transform.rotation = Quaternion.LookRotation(Vector3.up);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.startLifetime = 1.5f; ps.startSpeed = 0.08f; ps.startSize = 0.11f;   // v316: a thin wisp off the censer, not a plume
        ps.startColor = new Color(0.42f, 0.52f, 0.40f, 0.18f); ps.gravityModifier = -0.015f;
        ps.startRotation = UnityEngine.Random.Range(0f, 6.28f);
        ps.simulationSpace = ParticleSystemSimulationSpace.World; ps.maxParticles = 10; ps.emissionRate = 4f;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = smokeMat;
        TestSeen("smoke_small");
        ps.Play();
    }
    // v278: he breathes the hose's warp fumes and exhales them through the grille, in slow heavy breaths

    // v303: our added parts (horns, sleeves, helms, censers, bracers...) are not always wound the same way, and the game's
    // skin shaders draw one side only, so some faces went missing (see-through gaps). Every material we replace on a
    // Persona gets the game's double-sided ("No Cull") variant of its shader when there is one. Off: personae/disable_nocull.txt
    static readonly Dictionary<string, Shader> noCullFor = new Dictionary<string, Shader>();
    static bool noCullLogged;
    // v304: one glow-shader lookup for every Persona. Shader.Find only sees shaders the build keeps by name; when it
    // misses, borrow any loaded material's emissive shader (No Cull or not, as asked), so no glow map is ever dropped.
    static readonly Dictionary<string, Shader> emiCache = new Dictionary<string, Shader>();
    static Shader PersonaEmissive(bool noCull)
    {
        string want = noCull ? "Mordheim/Bumped Diffuse Specular Emissive No Cull Transparent IBL" : "Mordheim/Bumped Diffuse Specular Emissive Transparent IBL";
        Shader sh;
        if (emiCache.TryGetValue(want, out sh)) return sh;
        sh = Shader.Find(want);
        if (sh == null)
        {
            try
            {
                Shader any = null;
                foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
                {
                    if (m == null || m.shader == null || !m.HasProperty("_Illum") || !m.shader.name.Contains("Emissive")) continue;
                    if (m.shader.name.Contains("No Cull") == noCull) { sh = m.shader; break; }
                    if (any == null) any = m.shader;
                }
                if (sh == null) sh = any;
            }
            catch (Exception e) { Debug.LogError("[Personae] emissive search: " + e); }
        }
        if (sh == null && noCull) sh = PersonaEmissive(false);
        if (sh != null) emiCache[want] = sh;
        Log("glow shader (" + (noCull ? "double-sided" : "one-sided") + "): " + (sh != null ? sh.name : "NOT FOUND - glow maps skipped"));
        return sh;
    }

    static Shader NoCullOf(Shader sh)
    {
        if (sh == null || sh.name.Contains("No Cull")) return null;
        Shader res;
        if (noCullFor.TryGetValue(sh.name, out res)) return res;
        string n = sh.name; var cands = new List<string>();
        if (n.EndsWith(" IBL")) cands.Add(n.Substring(0, n.Length - 4) + " No Cull IBL");
        if (n.Contains(" Transparent")) cands.Add(n.Replace(" Transparent", " No Cull Transparent"));
        cands.Add(n + " No Cull");
        for (int i = 0; i < cands.Count && res == null; i++) res = Shader.Find(cands[i]);
        if (res == null)
        {
            Material[] all = Resources.FindObjectsOfTypeAll<Material>();
            for (int i = 0; i < all.Length && res == null; i++)
                if (all[i] != null && all[i].shader != null && cands.Contains(all[i].shader.name)) res = all[i].shader;
        }
        noCullFor[n] = res;
        Log("double-sided: " + n + " -> " + (res != null ? res.name : "no No Cull variant, left as is"));
        return res;
    }
    static void NoCull(Material[] ms)
    {
        if (ms == null) return;
        try
        {
            if (HasFile(PersonaDir + "disable_nocull.txt")) { if (!noCullLogged) { noCullLogged = true; Log("double-sided materials disabled by disable_nocull.txt"); } return; }
            for (int i = 0; i < ms.Length; i++)
            {
                Material m = ms[i]; if (m == null || m.shader == null) continue;
                if (!(m.name.StartsWith("boneripper_") || m.name.StartsWith("thanquol_") || m.name.StartsWith("snikch") || m.name.StartsWith("skrolk") || m.name.StartsWith("kratch"))) continue;
                Shader nc = NoCullOf(m.shader); if (nc == null) continue;
                m.shader = nc;
            }
        }
        catch (Exception e) { Log("double-sided skipped: " + e.Message); }
    }
    static readonly List<ParticleSystem> breathPs = new List<ParticleSystem>();
    static readonly List<int> breathBeat = new List<int>();
    static bool firstBoneGlowLog = true;
    // v306: Boneripper's stretched torso. The game's skeleton cannot be lengthened, so the bind-pose mesh is: every vertex
    // rises by dy * smoothstep(y0, y1, y), nothing at the waist, the full lift at the shoulders and above (head, harness,
    // shoulder plates). The upper arms take up the stretch above the elbow, so every joint still bends where it should.
    // Normals follow the local stretch. Data: boneripper/boneripper_stretch.txt "y0 y1 dy". Off: disable_stretch.txt
    static float[] brStretch; static bool brStretchRead;
    static bool BrStretchOn()
    {
        if (!brStretchRead)
        {
            brStretchRead = true;
            try
            {
                string f = BoneDir + "boneripper_stretch.txt";
                if (System.IO.File.Exists(f) && !HasFile(BoneDir + "disable_stretch.txt"))
                {
                    var ci = System.Globalization.CultureInfo.InvariantCulture;
                    string[] p = System.IO.File.ReadAllText(f).Trim().Split(' ');
                    float[] v = { float.Parse(p[0], ci), float.Parse(p[1], ci), float.Parse(p[2], ci) };
                    if (v[1] > v[0] && Mathf.Abs(v[2]) < 0.5f) brStretch = v;
                }
            }
            catch (Exception e) { Log("Boneripper stretch file unreadable: " + e.Message); }
            Log(brStretch != null ? "Boneripper torso stretched by " + brStretch[2].ToString("0.00") + " between " + brStretch[0].ToString("0.00") + " and " + brStretch[1].ToString("0.00") : "Boneripper torso: not stretched");
        }
        return brStretch != null;
    }
    static float BrT(float y) { float t = Mathf.Clamp01((y - brStretch[0]) / (brStretch[1] - brStretch[0])); return t; }
    static Vector3 BrLift(Vector3 p)
    {
        if (brStretch == null) return p;
        float t = BrT(p.y); p.y += brStretch[2] * t * t * (3f - 2f * t); return p;
    }
    static void StretchBoneripper(Mesh m)
    {
        Vector3[] v = m.vertices, n = m.normals; bool hn = n != null && n.Length == v.Length;
        float span = brStretch[1] - brStretch[0];
        for (int i = 0; i < v.Length; i++)
        {
            float t = BrT(v[i].y);
            if (hn && t > 0f && t < 1f) { float k = 1f + brStretch[2] * 6f * t * (1f - t) / span; Vector3 q = n[i]; q.y /= k; n[i] = q.normalized; }
            v[i] = BrLift(v[i]);
        }
        m.vertices = v; if (hn) m.normals = n; m.RecalculateBounds();
        TestSeen("br_stretch");
    }

    static int breathTries;
    static System.Collections.IEnumerator BreathAgain(UnitMenuController umc)
    {
        yield return new WaitForSeconds(1f);
        if (umc != null) { try { AddBreath(umc); } catch (Exception e) { Log("Boneripper breath skipped: " + e.Message); } }
    }
    static void AddBreath(UnitMenuController umc)
    {
        if (!System.IO.File.Exists(BoneDir + "boneripper_breath.txt")) return;
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        string[] p = System.IO.File.ReadAllText(BoneDir + "boneripper_breath.txt").Trim().Split(' ');
        if (p.Length < 6) return;
        Vector3 pt = new Vector3(float.Parse(p[0], ci), float.Parse(p[1], ci), float.Parse(p[2], ci));
        Vector3 dir = new Vector3(float.Parse(p[3], ci), float.Parse(p[4], ci), float.Parse(p[5], ci));
        SkinnedMeshRenderer[] ss = umc.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < ss.Length; i++)
        {
            SkinnedMeshRenderer s = ss[i];
            if (s == null || s.sharedMesh == null) continue;
            if (!s.name.StartsWith("ska_ogre_gear_head_01") && !s.sharedMesh.name.Contains("ska_ogre_gear_head_01")) continue;   // v297: our mesh copy may carry the name
            Transform[] bones = s.bones; Matrix4x4[] bp = s.sharedMesh.bindposes;
            if (bones == null || bones.Length == 0) { if (breathTries == 0) Log("Boneripper breath: " + s.name + " has no bones, looking at the next helm part"); continue; }   // v337
            Mesh bo; if ((bp == null || bp.Length == 0) && augOrig.TryGetValue(s.sharedMesh, out bo) && bo != null) bp = bo.bindposes;   // v334
            Transform best = null; int bi = -1; float bd = float.MaxValue;
            for (int b = 0; b < bones.Length && b < bp.Length; b++)
            {
                if (bones[b] == null) continue;
                float d = (bp[b].inverse.MultiplyPoint3x4(Vector3.zero) - pt).sqrMagnitude;
                if (d < bd) { bd = d; best = bones[b]; bi = b; }
            }
            if (best == null)
            {   // v334: in battle the helm's bones can still be unset when he is dressed: look again a moment later
                int nb = 0; if (bones != null) foreach (Transform t in bones) if (t != null) nb++;
                Log("Boneripper breath: no bone near the grille yet (" + nb + "/" + (bones != null ? bones.Length : 0) + " bones, " + (bp != null ? bp.Length : 0) + " bindposes" + (breathTries < 6 ? "), trying again" : "), given up"));
                if (breathTries++ < 2) umc.StartCoroutine(BreathAgain(umc)); else BreathOnHead(umc);   // v337: else on his head bone
                return;
            }
            if (best.Find("boneripper_breath") != null) return;
            GameObject go = new GameObject("boneripper_breath");
            go.transform.SetParent(best, false);
            go.transform.localPosition = bp[bi].MultiplyPoint3x4(pt);
            go.transform.localRotation = Quaternion.LookRotation(bp[bi].MultiplyVector(dir).normalized);
            if (!BreathEmitter(go)) return;
            breathTries = 0;
            Log("Boneripper breath at " + best.name); TestSeen("br_breath");
            return;
        }
        string names = ""; for (int i = 0; i < ss.Length; i++) if (ss[i] != null && ss[i].name.Contains("head")) names += ss[i].name + " ";
        Log("Boneripper breath: no helm renderer found (" + names.Trim() + ")");
        BreathOnHead(umc);   // v337
    }
    // v337: the breath (and the grille light) held at his snout by following his head bone: works whatever the helm's rig
    static void BreathOnHead(UnitMenuController umc)
    {
        Transform head = FindDeep(umc.transform, "rig_head");
        if (head == null) { Log("Boneripper breath: no head bone either, no breath"); return; }
        if (head.Find("boneripper_breath") != null) return;
        GameObject go = new GameObject("boneripper_breath");
        go.transform.SetParent(head, false);
        go.AddComponent<BreathFollow>().Init(head, umc.transform);
        if (BreathEmitter(go)) { breathTries = 0; Log("Boneripper breath at rig_head (following the head)"); TestSeen("br_breath"); }
    }
    static bool BreathEmitter(GameObject go)
    {
            AddCenserSmoke(go);
            Transform sm = go.transform.Find("boneripper_censer_smoke");
            if (sm == null) { Log("Boneripper breath: no smoke emitter"); return false; }
            sm.localRotation = Quaternion.identity; sm.localPosition = Vector3.zero;
            ParticleSystem ps = sm.GetComponent<ParticleSystem>();
            // v305: distinct heavy puffs. Each breath is a two-beat snort of dense warp fume shot out of the grille, which
            // billows, slows and hangs before it thins away; nothing leaks out between breaths
            ps.startLifetime = 1.8f; ps.startSpeed = 1.2f; ps.startSize = 0.13f; ps.gravityModifier = 0f;   // v333: v316's were too faint to see: clear, dense puffs (still no plume)
            ps.startColor = new Color(0.50f, 0.95f, 0.36f, 0.32f); ps.maxParticles = 300; ps.startRotation = UnityEngine.Random.Range(0f, 6.28f); ps.emissionRate = 0f;
            var sh = ps.shape; sh.angle = 24f; sh.radius = 0.06f;   // v338: wispy fanned puffs, not one solid ball
            try
            {
                var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.limit = new ParticleSystem.MinMaxCurve(0.22f); lv.dampen = 0.14f;
                var so = ps.sizeOverLifetime; so.enabled = true;
                so.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.3f, 1.4f), new Keyframe(1f, 2.4f)));
                var co = ps.colorOverLifetime; co.enabled = true;
                Gradient gr = new Gradient();
                gr.SetKeys(new[] { new GradientColorKey(new Color(0.75f, 1f, 0.55f), 0f), new GradientColorKey(new Color(0.40f, 0.70f, 0.30f), 1f) },
                           new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(0.5f, 0.45f), new GradientAlphaKey(0f, 1f) });
                co.color = new ParticleSystem.MinMaxGradient(gr);
            }
            catch (Exception e) { Log("Boneripper breath: puff shaping unavailable (" + e.Message + ")"); }
            breathPs.Add(ps); breathBeat.Add(-1);
            try
            {   // v334: the warpstone vapour behind the grille glows out through the bars
                GameObject lg = new GameObject("boneripper_grille_glow"); lg.transform.SetParent(go.transform, false);
                lg.transform.localPosition = new Vector3(0f, 0f, -0.08f);
                Light gl = lg.AddComponent<Light>(); gl.type = LightType.Point; gl.color = new Color(0.35f, 1f, 0.25f); gl.range = 0.75f; gl.intensity = 2.6f; gl.shadows = LightShadows.None;
                warpLights.Add(gl);
            }
            catch (Exception e) { Log("Boneripper grille glow skipped: " + e.Message); }
        return true;
    }
    static void FlickerWarpLights()
    {
        for (int i = breathPs.Count - 1; i >= 0; i--)
        {
            ParticleSystem bps = breathPs[i];
            if (bps == null) { breathPs.RemoveAt(i); if (i < breathBeat.Count) breathBeat.RemoveAt(i); continue; }
            // v305: a breath every 3.4 s, out in two hard beats (a snort) then still while he draws the fumes back in
            float cyc = Time.time / 3.4f + i * 0.37f; int n = Mathf.FloorToInt(cyc); float ph = cyc - n;
            int beat = ph < 0.06f ? 0 : ph < 0.16f ? -1 : ph < 0.22f ? 1 : -1;
            int key = beat < 0 ? -1 : n * 2 + beat;
            if (i < breathBeat.Count && key >= 0 && breathBeat[i] != key) { breathBeat[i] = key; bps.Emit(beat == 0 ? 22 : 14); TestSeen("br_puff"); }
        }
        if (warpLights.Count == 0) return;
        float t = Time.time;
        for (int i = warpLights.Count - 1; i >= 0; i--)
        {
            Light l = warpLights[i];
            if (l == null) { warpLights.RemoveAt(i); continue; }
            l.intensity = 1.6f * (0.75f + 0.45f * Mathf.PerlinNoise(t * 3.1f, i * 7.3f));
        }
    }

    // ---------------------------------------------------------------- v52: Lord Skrolk's look (his alone)
    // Hood with the hidden spiked crown (replaces the gas mask, every LOD), Plaguebearer-sore skin, the Rod of
    // Corruption with its smoking censer, and the Liber Bubonicus held open in his left hand (only while he carries it).
    // Files: StreamingAssets/skrolk/. disable.txt there switches all of it off.
    static string SkrolkDir { get { return SkavenRoot + "skrolk/"; } }
    static bool skrolkLookFailed, skrolkRodFailed, firstSkrolkLook = true;
    static readonly Dictionary<string, Texture2D> skrTex = new Dictionary<string, Texture2D>();
    static readonly HashSet<string> skrMissing = new HashSet<string>();
    static readonly Dictionary<Material, Material> skrSkinMat = new Dictionary<Material, Material>();
    static readonly Dictionary<string, Mesh> skrEmpty = new Dictionary<string, Mesh>();
    // A copy of an original part mesh with new geometry: Instantiate keeps the bindposes and bone-name hashes,
    // which the game's optimised (bone-less) skinning binds by; a brand-new Mesh would float free of the skeleton.
    static Mesh OntoCopy(Mesh src, Mesh data)
    {
        Mesh m = UnityEngine.Object.Instantiate(src);
        m.subMeshCount = 1; m.triangles = new int[0];
        int nv = data.vertexCount;
        bool hadUv2 = src.uv2 != null && src.uv2.Length > 0, hadCol = src.colors != null && src.colors.Length > 0;
        m.vertices = data.vertices; m.normals = data.normals; m.tangents = data.tangents; m.uv = data.uv;
        if (hadUv2) m.uv2 = data.uv;
        if (hadCol) { Color[] c = new Color[nv]; for (int i = 0; i < nv; i++) c[i] = Color.white; m.colors = c; }
        m.boneWeights = data.boneWeights;
        m.subMeshCount = data.subMeshCount;
        for (int k = 0; k < data.subMeshCount; k++) m.SetTriangles(data.GetTriangles(k), k);
        m.RecalculateBounds();
        return m;
    }
    static Material skrRodMat; static Mesh skrRodMesh; static Texture2D skrBlack;

    static Mesh LoadMeshAt(string dir, string name)
    {
        using (System.IO.BinaryReader br = new System.IO.BinaryReader(System.IO.File.OpenRead(dir + name)))
        {
            string magic = new string(br.ReadChars(4));
            if (magic != "SNKB" && magic != "SNKS" && magic != "SNK2" && magic != "SNKM") throw new Exception("bad mesh file " + name);
            int nv = br.ReadInt32(), ni = br.ReadInt32(), split = magic == "SNK2" ? br.ReadInt32() : ni;
            int[] subSizes = null;   // v71 'SNKM': any number of submeshes
            if (magic == "SNKM") { int ns = br.ReadInt32(); subSizes = new int[ns]; for (int k = 0; k < ns; k++) subSizes[k] = br.ReadInt32(); }
            if (magic == "SNK2" || magic == "SNKM") magic = "SNKS";
            Vector3[] v = new Vector3[nv], n = new Vector3[nv]; Vector4[] tg = new Vector4[nv]; Vector2[] uv = new Vector2[nv]; int[] tri = new int[ni];
            for (int i = 0; i < nv; i++) v[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < nv; i++) n[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < nv; i++) tg[i] = new Vector4(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < nv; i++) uv[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
            BoneWeight[] bw = null;
            if (magic == "SNKS")
            {
                int[] bi = new int[nv * 4]; bw = new BoneWeight[nv];
                for (int i = 0; i < nv * 4; i++) bi[i] = br.ReadInt32();
                for (int i = 0; i < nv; i++)
                {
                    BoneWeight w = new BoneWeight();
                    w.boneIndex0 = bi[i * 4]; w.boneIndex1 = bi[i * 4 + 1]; w.boneIndex2 = bi[i * 4 + 2]; w.boneIndex3 = bi[i * 4 + 3];
                    w.weight0 = br.ReadSingle(); w.weight1 = br.ReadSingle(); w.weight2 = br.ReadSingle(); w.weight3 = br.ReadSingle();
                    bw[i] = w;
                }
            }
            for (int i = 0; i < ni; i++) tri[i] = br.ReadInt32();
            Mesh m = new Mesh(); m.name = name;
            m.vertices = v; m.normals = n; m.tangents = tg; m.uv = uv; if (bw != null) m.boneWeights = bw;
            if (subSizes != null && subSizes.Length > 1)
            {
                m.subMeshCount = subSizes.Length; int o = 0;
                for (int k = 0; k < subSizes.Length; k++) { int[] t = new int[subSizes[k]]; Array.Copy(tri, o, t, 0, subSizes[k]); o += subSizes[k]; m.SetTriangles(t, k); }
            }
            else if (split < ni)
            {
                int[] t0 = new int[split], t1 = new int[ni - split];
                Array.Copy(tri, t0, split); Array.Copy(tri, split, t1, 0, ni - split);
                m.subMeshCount = 2; m.SetTriangles(t0, 0); m.SetTriangles(t1, 1);
            }
            else m.triangles = tri;
            m.RecalculateBounds();
            return m;
        }
    }
    static Texture2D SkrTex(string file, bool linear)
    {
        Texture2D t;
        if (skrTex.TryGetValue(file, out t)) return t;
        t = null;
        if (System.IO.File.Exists(SkrolkDir + file)) { t = LoadTexFrom(SkrolkDir, file, linear); t.wrapMode = TextureWrapMode.Repeat; t.Apply(true); }
        skrTex[file] = t; return t;
    }
    static Texture2D Black()
    {
        if (skrBlack == null) { skrBlack = new Texture2D(4, 4, TextureFormat.ARGB32, false); Color[] c = new Color[16]; for (int i = 0; i < 16; i++) c[i] = Color.black; skrBlack.SetPixels(c); skrBlack.Apply(); }
        return skrBlack;
    }
    static Material SkrMat(Material baseMat, string name, string stem, bool glow)
    {
        Material c = new Material(baseMat); c.name = name;
        Texture2D d = SkrTex(stem + "_diff.png", false), nm = SkrTex(stem + "_norm.png", true), sp = SkrTex(stem + "_spec.png", false);
        if (d != null) c.SetTexture("_MainTex", d);
        if (nm != null && c.HasProperty("_BumpMap")) c.SetTexture("_BumpMap", nm);
        if (sp != null && c.HasProperty("_SpecTex")) c.SetTexture("_SpecTex", sp);
        if (c.HasProperty("_Color")) c.SetColor("_Color", Color.white);
        if (glow)
        {
            Shader em = PersonaEmissive(true);
            if (em != null) c.shader = em;
            Texture2D g = SkrTex(stem + "_glow.png", false);
            if (c.HasProperty("_Illum")) c.SetTexture("_Illum", g != null ? g : Black());
            if (c.HasProperty("_GlowColor")) c.SetColor("_GlowColor", new Color(0.45f, 1f, 0.2f, 1f));
            if (c.HasProperty("_GlowStrength")) c.SetFloat("_GlowStrength", 2.2f);
        }
        else
        {
            // v60: no glow at all - the globadier's arm material glowed through our texture (its warpstone mask)
            string sn = c.shader != null ? c.shader.name : "";
            if (sn.Contains("Emissive"))
            {
                Shader plain = Shader.Find(sn.Replace("Emissive ", ""));
                if (plain != null) c.shader = plain;
            }
            if (c.HasProperty("_Illum")) c.SetTexture("_Illum", Black());
            if (c.HasProperty("_GlowColor")) c.SetColor("_GlowColor", Color.black);
            if (c.HasProperty("_GlowStrength")) c.SetFloat("_GlowStrength", 0f);
            if (c.HasProperty("_EmissionColor")) c.SetColor("_EmissionColor", Color.black);
            Log("Skrolk material " + name + ": shader " + sn + " -> " + (c.shader != null ? c.shader.name : "?"));
        }
        return c;
    }

    // v53: every body part with a StreamingAssets/skrolk/skrolk_part.<part>.skm file gets that geometry (on a copy of the
    // part's own mesh, so it stays bound to the skeleton) and the materials named in skrolk_part.<part>.mats;
    // parts listed in hide.txt are switched off; any texture with a twin in skrolk/skin/ is replaced (diseased skin).
    static readonly Dictionary<string, Mesh> skrPart = new Dictionary<string, Mesh>();
    static readonly Dictionary<string, Material> skrStemMat = new Dictionary<string, Material>();
    static string[] skrHide;
    static string PartBase(string n)
    {
        n = n.Replace("(Clone)", "");
        int i = n.LastIndexOf("_LOD");
        if (i > 0 && i + 4 < n.Length && char.IsDigit(n[i + 4])) n = n.Substring(0, i);
        return n;
    }
    static void DressSkrolk(UnitMenuController umc)
    {
        if (skrolkLookFailed) return;
        try
        {
            if (firstSkrolkLook)
            {
                firstSkrolkLook = false;
                if (System.IO.File.Exists(SkrolkDir + "disable.txt")) { Log("Skrolk look disabled by disable.txt"); skrolkLookFailed = true; return; }
                skrHide = System.IO.File.Exists(SkrolkDir + "hide.txt") ? System.IO.File.ReadAllText(SkrolkDir + "hide.txt").Split(new[] { '\r', '\n', ' ' }, StringSplitOptions.RemoveEmptyEntries) : new string[0];
            }
            SkinnedMeshRenderer[] ss = umc.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            int parts = 0, hidden = 0, skins = 0;
            var seen = new List<string>();
            for (int i = 0; i < ss.Length; i++)
            {
                SkinnedMeshRenderer s = ss[i];
                if (s == null) continue;
                string pb = PartBase(s.name);
                try
                {
                    bool hide = false;
                    for (int h = 0; h < skrHide.Length; h++) if (pb.StartsWith(skrHide[h])) hide = true;
                    if (hide)
                    {
                        // v62: switching the renderer off was not enough - the game turns it back on when it refreshes
                        // the model (his loin armour's leather plates kept reappearing). Give it a copy whose only triangle has zero area (v63: a copy with no indices at all crashed the GPU thread).
                        Mesh empty;
                        if (s.sharedMesh != null && !s.sharedMesh.name.StartsWith("skrolk_empty"))
                        {
                            if (!skrEmpty.TryGetValue(pb, out empty) || empty == null)
                            {
                                empty = UnityEngine.Object.Instantiate(s.sharedMesh); empty.name = "skrolk_empty_" + pb;
                                empty.subMeshCount = 1; empty.triangles = new int[] { 0, 0, 0 }; // one zero-area triangle: draws nothing, but an index-less submesh crashes the render thread
                                skrEmpty[pb] = empty;
                                castOrig[empty] = s.sharedMesh;   // v277
                            }
                            s.sharedMesh = empty;
                        }
                        if (s.enabled) s.enabled = false;
                        hidden++;
                        continue;
                    }
                    string f = "skrolk_part." + pb + ".skm";
                    Mesh m;
                    if (!skrPart.TryGetValue(pb, out m) || m == null)
                    {
                        if (!System.IO.File.Exists(SkrolkDir + f)) continue;
                        Mesh host = null;
                        for (int k = 0; k < ss.Length; k++)
                            if (ss[k] != null && PartBase(ss[k].name) == pb && ss[k].name.Contains("LOD0") && ss[k].sharedMesh != null && !ss[k].sharedMesh.name.StartsWith("skrolk_")) host = ss[k].sharedMesh;
                        if (host == null && s.sharedMesh != null && !s.sharedMesh.name.StartsWith("skrolk_")) host = s.sharedMesh;
                        if (host == null) continue;
                        Mesh data = LoadMeshAt(SkrolkDir, f);
                        m = OntoCopy(host, data); m.name = "skrolk_" + pb;
                        castOrig[m] = host;   // v277: the game's own mesh, for making the rig posable
                        UnityEngine.Object.Destroy(data);
                        LoadTrueBindposes(m, SkrolkDir + "skrolk_part." + pb + ".bp");
                        skrPart[pb] = m;
                        Log("part " + pb + ": " + m.vertexCount + " verts, " + m.subMeshCount + " submesh(es), host " + host.name + " (" + host.bindposes.Length + " bones)");
                    }
                    if (s.sharedMesh != m) s.sharedMesh = m;
                    string mf = SkrolkDir + "skrolk_part." + pb + ".mats";
                    string[] stems = System.IO.File.Exists(mf) ? System.IO.File.ReadAllText(mf).Split(new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries) : new string[0];
                    if (stems.Length > 0)
                    {
                        Material baseMat = s.sharedMaterial;
                        Material[] mats = new Material[m.subMeshCount];
                        for (int k = 0; k < mats.Length; k++)
                        {
                            string stem = stems[Math.Min(k, stems.Length - 1)];
                            Material c;
                            bool glow = stem.EndsWith("!");          // "stem!" = emissive (glow texture <stem>_glow.png)
                            string st = glow ? stem.Substring(0, stem.Length - 1) : stem;
                            if ((!skrStemMat.TryGetValue(stem, out c) || c == null) && baseMat != null) { c = SkrMat(baseMat, "skrolk_" + st, st, glow); skrStemMat[stem] = c; }
                            mats[k] = c;
                        }
                        if (mats[0] != null) { NoCull(mats); s.sharedMaterials = mats; }
                    }
                    s.enabled = true;
                    parts++; if (!seen.Contains(pb)) seen.Add(pb);
                }
                catch (Exception e) { Log("Skrolk part " + pb + " failed: " + e); }
            }
            // diseased skin: any remaining material whose texture has a replacement in skrolk/skin/
            var unmatched = new List<string>();
            try
            {
                Renderer[] rs = umc.GetComponentsInChildren<Renderer>(true);
                for (int k = 0; k < rs.Length; k++)
                {
                    Renderer r = rs[k];
                    if (r == null || r is ParticleSystemRenderer) continue;
                    Material[] ms = r.sharedMaterials; bool changed = false;
                    for (int i = 0; i < ms.Length; i++)
                    {
                        Material m = ms[i];
                        if (m == null || m.mainTexture == null || m.name.StartsWith("skrolk_")) continue;
                        string tn = m.mainTexture.name;
                        if (skrMissing.Contains(tn)) continue;
                        Texture2D t = SkrTex("skin/" + tn + ".png", false);
                        if (t == null) { skrMissing.Add(tn); unmatched.Add(r.name + ":" + tn); continue; }
                        Material c;
                        if (!skrSkinMat.TryGetValue(m, out c) || c == null)
                        {
                            c = new Material(m); c.name = "skrolk_" + m.name; c.SetTexture("_MainTex", t);
                            // v64: diseased skin can bring its own bumps (boils, sores) and wet gloss
                            string stemN = tn.EndsWith("_diff") ? tn.Substring(0, tn.Length - 5) : tn;
                            Texture2D tnm = SkrTex("skin/" + stemN + "_norm.png", true), tsp = SkrTex("skin/" + stemN + "_spec.png", false);
                            if (tnm != null && c.HasProperty("_BumpMap")) c.SetTexture("_BumpMap", tnm);
                            if (tsp != null && c.HasProperty("_SpecTex")) c.SetTexture("_SpecTex", tsp);
                            skrSkinMat[m] = c;
                        }
                        ms[i] = c; changed = true; skins++;
                    }
                    if (changed) { NoCull(ms); r.sharedMaterials = ms; }
                }
            }
            catch (Exception e) { Log("Skrolk skin failed: " + e); }
            if (unmatched.Count > 0) Log("Skrolk: no diseased texture for " + string.Join(", ", unmatched.ToArray()));
            Log("Skrolk dressed: " + parts + " renderer(s) [" + string.Join(", ", seen.ToArray()) + "], " + hidden + " hidden, " + skins + " diseased skin material(s)");
        }
        catch (Exception e) { skrolkLookFailed = true; Debug.LogError("[Personae] Skrolk look failed: " + e); }
    }

    // The Rod of Corruption: the club becomes his scaled staff with skull, bells and a smoking spiked censer on a chain.
    // v59: the gas tank part (which carries his skirt and book) ships with its leg bindposes collapsed onto the pelvis,
    // as it never needed them; anything skinned to the legs through it stretched. Replace them with the real ones.
    static void LoadTrueBindposes(Mesh m, string path)
    {
        try
        {
            if (!System.IO.File.Exists(path)) return;
            byte[] b = System.IO.File.ReadAllBytes(path);
            if (b.Length < 8 || b[0] != 'S' || b[1] != 'N' || b[2] != 'B' || b[3] != 'P') { Log("bad bindpose file " + path); return; }
            int n = BitConverter.ToInt32(b, 4);
            Matrix4x4[] cur = m.bindposes;
            if (n != cur.Length || b.Length != 8 + n * 64) { Log("bindposes not applied to " + m.name + ": file has " + n + ", mesh has " + cur.Length); return; }
            Matrix4x4[] bp = new Matrix4x4[n];
            for (int i = 0; i < n; i++)
                for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) bp[i][r, c] = BitConverter.ToSingle(b, 8 + i * 64 + (r * 4 + c) * 4);
            m.bindposes = bp;
            Log("true bindposes applied to " + m.name + " (" + n + " bones)");
        }
        catch (Exception e) { Log("bindposes failed for " + m.name + ": " + e.Message); }
    }

    static void SwapSkrolkRod(ItemController ic)
    {
        try
        {
            if (System.IO.File.Exists(SkrolkDir + "disable.txt")) { skrolkRodFailed = true; Log("Skrolk rod disabled by disable.txt"); return; }
            MeshFilter[] mfs = ic.GetComponentsInChildren<MeshFilter>(true);
            int n = 0;
            for (int i = 0; i < mfs.Length; i++)
            {
                MeshFilter mf = mfs[i]; MeshRenderer r = mf.GetComponent<MeshRenderer>();
                if (r == null || mf.sharedMesh == null) continue;
                string mn = mf.sharedMesh.name;
                if (!mn.StartsWith("ska_club_01") && mn != "skrolk_rod") continue;
                if (skrRodMesh == null) { skrRodMesh = LoadMeshAt(SkrolkDir, "skrolk_rod.mesh"); skrRodMesh.name = "skrolk_rod"; }
                if (skrRodMat == null && r.sharedMaterial != null) skrRodMat = SkrMat(r.sharedMaterial, "skrolk_rod", "skrolk_rod", true);
                mf.sharedMesh = skrRodMesh;
                if (skrRodMat != null) r.sharedMaterial = skrRodMat;
                AddSwingingCenser(r, ic);
                n++;
            }
            Log("Skrolk rod swapped on " + n + " renderer(s)");
        }
        catch (Exception e) { skrolkRodFailed = true; Debug.LogError("[Personae] Skrolk rod swap failed: " + e); }
    }
    // v57: the censer hangs from the hook on seven loose iron links. Points p[0] (the hook, pinned) .. p[7] (last link)
    // and p[8] (the ball's centre) are stepped by Verlet under gravity once per frame, after animation (Camera.onPreCull),
    // then held at their link lengths; the ball is heavy, so it drags the light links taut and they kink and whip behind it.
    static readonly Vector3 CENSER_PIVOT = new Vector3(-0.8611f, 0.1645f, 0f);  // hook end, rod space (v60: head tilted up 22 deg)
    const int CHAIN_LINKS = 6; const float LINK_LEN = 0.035f, BALL_LEN = 0.135f;   // rod-space lengths
    static Mesh skrCenserMesh, skrLinkMesh; static bool censerFailed, censerHooked;
    class Censer { public Transform rod, ball; public Transform[] links; public MeshRenderer rodR; public MeshRenderer[] rs; public Vector3[] p, pp; public bool init; }
    static readonly List<Censer> censers = new List<Censer>();
    static int censerFrame = -1;
    static MeshRenderer ChainPiece(string name, Mesh mesh, MeshRenderer rod)
    {
        GameObject go = new GameObject(name);
        go.layer = rod.gameObject.layer;
        go.transform.SetParent(rod.transform, false);
        go.transform.localPosition = CENSER_PIVOT; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = rod.sharedMaterial; mr.shadowCastingMode = rod.shadowCastingMode; mr.receiveShadows = rod.receiveShadows;
        mr.enabled = rod.enabled;
        return mr;
    }
    static void AddSwingingCenser(MeshRenderer rod, ItemController ic)
    {
        Transform rt = rod.transform;
        if (rt.Find("skrolk_censer") != null || rt.Find("skrolk_censer_light") != null) return;
        if (!censerFailed)
        {
            try
            {
                if (skrCenserMesh == null) { skrCenserMesh = LoadMeshAt(SkrolkDir, "skrolk_censer.mesh"); skrCenserMesh.name = "skrolk_censer"; }
                if (skrLinkMesh == null) { skrLinkMesh = LoadMeshAt(SkrolkDir, "skrolk_link.mesh"); skrLinkMesh.name = "skrolk_link"; }
                Censer c = new Censer { rod = rt, rodR = rod, links = new Transform[CHAIN_LINKS], rs = new MeshRenderer[CHAIN_LINKS + 1],
                                        p = new Vector3[CHAIN_LINKS + 2], pp = new Vector3[CHAIN_LINKS + 2] };
                for (int k = 0; k < CHAIN_LINKS; k++) { c.rs[k] = ChainPiece("skrolk_link_" + k, skrLinkMesh, rod); c.links[k] = c.rs[k].transform; }
                c.rs[CHAIN_LINKS] = ChainPiece("skrolk_censer", skrCenserMesh, rod); c.ball = c.rs[CHAIN_LINKS].transform;
                if (!censerHooked) { Camera.onPreCull += SwingCensers; censerHooked = true; }
                censers.Add(c);
                AddCenserLight(c.ball, new Vector3(BALL_LEN, 0f, 0f), ic);
                Log("Skrolk censer hung on " + CHAIN_LINKS + " loose links");
                return;
            }
            catch (Exception e) { censerFailed = true; Log("swinging censer failed, using the fixed one: " + e.Message); }
        }
        AddCenserLight(rt, new Vector3(-0.86f, -0.05f, 0f), ic);
    }
    static void Solve(Vector3[] p, int i, int j, float L, float wi, float wj)
    {
        Vector3 d = p[j] - p[i]; float m = d.magnitude;
        if (m < 1e-7f) return;
        Vector3 corr = d * ((m - L) / (m * (wi + wj)));
        p[i] += corr * wi; p[j] -= corr * wj;
    }
    static void SwingCensers(Camera cam)
    {
        if (censerFrame == Time.frameCount) return;
        censerFrame = Time.frameCount;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f || censers.Count == 0) return;
        try
        {
            float keep = Mathf.Pow(0.4f, dt);                          // air + chain friction
            Vector3 g = new Vector3(0f, -9.81f, 0f) * dt * dt;
            int last = CHAIN_LINKS + 1;
            for (int ci = censers.Count - 1; ci >= 0; ci--)
            {
                Censer c = censers[ci];
                if (c.rod == null || c.ball == null) { censers.RemoveAt(ci); continue; }
                if (!c.rod.gameObject.activeInHierarchy) { c.init = false; continue; }
                bool show = c.rodR != null && c.rodR.enabled;
                for (int k = 0; k < c.rs.Length; k++) if (c.rs[k] != null && c.rs[k].enabled != show) c.rs[k].enabled = show;   // follow the rod's show/hide
                Quaternion q = c.rod.rotation;
                float sc = c.rod.TransformVector(Vector3.right).magnitude;
                if (sc < 1e-5f) continue;
                float L = LINK_LEN * sc, LB = BALL_LEN * sc;
                Vector3 P = c.rod.TransformPoint(CENSER_PIVOT);
                Vector3[] p = c.p, pp = c.pp;
                if (!c.init || (p[last] - P).sqrMagnitude > 9f * (CHAIN_LINKS * L + LB) * (CHAIN_LINKS * L + LB))
                {
                    for (int k = 0; k <= last; k++) { p[k] = pp[k] = P + Vector3.down * (Mathf.Min(k, CHAIN_LINKS) * L + (k == last ? LB : 0f)); }
                    c.init = true;
                }
                p[0] = pp[0] = P;                                          // pinned to the hook
                for (int k = 1; k <= last; k++) { Vector3 v = (p[k] - pp[k]) * keep; pp[k] = p[k]; p[k] = p[k] + v + g; }
                for (int it = 0; it < 12; it++)
                {
                    p[0] = P;
                    Solve(p, 0, 1, L, 0f, 1f);
                    for (int k = 1; k < CHAIN_LINKS; k++) Solve(p, k, k + 1, L, 1f, 1f);
                    Solve(p, CHAIN_LINKS, last, LB, 1f, 0.12f);           // the ball weighs about eight links
                }
                for (int k = 1; k <= last; k++)                            // iron does not stretch: walk out from the hook
                {
                    Vector3 d = p[k] - p[k - 1]; float m = d.magnitude, want = k == last ? LB : L;
                    if (m > 1e-7f) p[k] = p[k - 1] + d * (want / m);
                }
                Vector3 axis = q * Vector3.right;
                for (int k = 0; k < CHAIN_LINKS; k++)                      // each link spans p[k] -> p[k+1], every other one turned a quarter
                {
                    Vector3 d = p[k + 1] - p[k]; if (d.sqrMagnitude < 1e-12f) d = Vector3.down;
                    Quaternion r = Quaternion.FromToRotation(axis, d) * q;
                    if ((k & 1) == 1) r = r * Quaternion.AngleAxis(90f, Vector3.right);
                    c.links[k].position = p[k]; c.links[k].rotation = r;
                }
                Vector3 db = p[last] - p[CHAIN_LINKS]; if (db.sqrMagnitude < 1e-12f) db = Vector3.down;
                c.ball.position = p[CHAIN_LINKS]; c.ball.rotation = Quaternion.FromToRotation(axis, db) * q;
            }
        }
        catch (Exception e) { Log("censer swing stopped: " + e.Message); censers.Clear(); }
    }
    static void AddCenserLight(Transform host, Vector3 at, ItemController ic)
    {
        if (host.Find("skrolk_censer_light") != null) return;
        GameObject go = new GameObject("skrolk_censer_light");
        go.transform.SetParent(host, false);
        go.transform.localPosition = at;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(0.55f, 1f, 0.25f); l.range = 1.8f; l.intensity = 1.3f; l.shadows = LightShadows.None;
        warpLights.Add(l);
        if (moteFailed) return;
        try { AddMotes(go, ic); } catch (Exception e) { moteFailed = true; Log("censer motes skipped: " + e.Message); }
    }

    static void SwapBlade(ItemController ic)
    {
        Log("blade swap start on " + ic.name);
        if (bladeMesh == null)
        {
            Log("loading mesh from " + SnikchDir);
            bladeMesh = LoadMesh("snikch_blade.mesh");
            Log("mesh ok: " + bladeMesh.vertexCount + " verts");
            tDiff = LoadTex("snikch_blade_diff.png", false); Log("diff ok");
            tNorm = LoadTex("snikch_blade_norm.png", true); Log("norm ok");
            tSpec = LoadTex("snikch_blade_spec.png", false); Log("spec ok");
            tGlow = LoadTex("snikch_blade_glow.png", false); Log("glow ok");
            tTrail = LoadTex("snikch_blade_trail.png", false); Log("trail tex ok");
        }
        MeshFilter[] mfs = ic.GetComponentsInChildren<MeshFilter>(true);
        Log("mesh filters: " + mfs.Length);
        for (int i = 0; i < mfs.Length; i++)
        {
            MeshFilter mf = mfs[i];
            MeshRenderer r = mf.GetComponent<MeshRenderer>();
            if (r == null || mf.sharedMesh == null || !mf.sharedMesh.name.StartsWith("ska_sword_01")) continue;
            if (bladeMat == null)
            {
                Log("material shader: " + (r.sharedMaterial != null && r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name : "null"));
                bladeMat = new Material(r.sharedMaterial); bladeMat.name = "snikch_blade";
                bladeMat.SetTexture("_MainTex", tDiff); bladeMat.SetTexture("_BumpMap", tNorm);
                bladeMat.SetTexture("_SpecTex", tSpec); bladeMat.SetTexture("_Illum", tGlow);
                bladeMat.SetColor("_GlowColor", new Color(1f, 0.06f, 0.02f, 1f));
                bladeMat.SetColor("_Color", Color.white);
                Log("material ok");
            }
            mf.sharedMesh = bladeMesh;
            r.sharedMaterial = bladeMat;
            Log("mesh swapped");
        }
        // the green vapour particles are kept: they read as the poison on the blades
        if (fTrailMat == null) fTrailMat = typeof(WeaponTrail).GetField("_material", BindingFlags.NonPublic | BindingFlags.Instance);
        WeaponTrail[] wts = ic.GetComponents<WeaponTrail>();
        for (int i = 0; i < wts.Length; i++)
        {
            Material m = fTrailMat.GetValue(wts[i]) as Material;
            if (m == null || m.mainTexture == null || !m.mainTexture.name.Contains("weeping")) continue;
            if (trailMat == null) { trailMat = new Material(m); trailMat.name = "snikch_blade_trail"; trailMat.mainTexture = tTrail; }
            fTrailMat.SetValue(wts[i], trailMat);
        }
        Log("blade swap done");
        BladeGearAudit(ic.gameObject);
    }
    // v379 sensor: everything drawn on a blade, once a battle per blade (hunting small black rectangles at the hilts)
    static int bladeAudits; static readonly HashSet<int> snAudited = new HashSet<int>();
    // v380 sensor: every renderer and light on Snikch in battle, once per Snikch: the black rectangles are not on the blades
    public static void SnikchAudit(UnitController uc)
    {
        try
        {
            if (uc == null || !snAudited.Add(uc.GetInstanceID())) return;
            int n = 0;
            foreach (Renderer r in uc.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                Material m = r.sharedMaterial; n++;
                string mesh = r is SkinnedMeshRenderer ? (((SkinnedMeshRenderer)r).sharedMesh != null ? ((SkinnedMeshRenderer)r).sharedMesh.name : "-") : r.GetComponent<MeshFilter>() != null && r.GetComponent<MeshFilter>().sharedMesh != null ? r.GetComponent<MeshFilter>().sharedMesh.name : "-";
                string col = m != null && m.HasProperty("_Color") ? " colour " + m.color.ToString("F2") : "";
                Log("snikch gear: " + r.GetType().Name + " '" + r.name + "' on " + (r.transform.parent != null ? r.transform.parent.name : "-") + ", mesh " + mesh + ", " + (m != null ? m.name + " / " + (m.shader != null ? m.shader.name : "no shader") + " / tex " + (m.mainTexture != null ? m.mainTexture.name : "NONE") + col : "NO MATERIAL") + ", size " + r.bounds.size.ToString("F2") + ", " + r.sharedMaterials.Length + " mat(s)");
            }
            foreach (Light l in uc.GetComponentsInChildren<Light>(true)) Log("snikch gear: light '" + l.name + "' on " + (l.transform.parent != null ? l.transform.parent.name : "-") + " " + l.type + (l.flare != null ? " FLARE " + l.flare.name : ""));
            Log("snikch gear: " + n + " drawn renderer(s) on " + uc.unit.Name);
            TestSeen("snikch_gear_audit");
        }
        catch (Exception e) { Log("snikch audit: " + e.Message); }
    }
    static void BladeGearAudit(GameObject go)
    {
        if (go == null || bladeAudits >= 3) return; bladeAudits++;
        try
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material m = r.sharedMaterial;
                string mesh = r is SkinnedMeshRenderer ? (((SkinnedMeshRenderer)r).sharedMesh != null ? ((SkinnedMeshRenderer)r).sharedMesh.name : "-") : r.GetComponent<MeshFilter>() != null && r.GetComponent<MeshFilter>().sharedMesh != null ? r.GetComponent<MeshFilter>().sharedMesh.name : "-";
                string extra = "";
                ParticleSystemRenderer pr = r as ParticleSystemRenderer;
                if (pr != null) extra = " particles mode " + pr.renderMode + (r.GetComponent<ParticleSystem>() != null ? " max size " + r.GetComponent<ParticleSystem>().startSize.ToString("0.###") : "");
                Log("blade gear: " + r.GetType().Name + " '" + r.name + "' mesh " + mesh + ", material " + (m != null ? m.name + " / " + (m.shader != null ? m.shader.name : "no shader") + " / tex " + (m.mainTexture != null ? m.mainTexture.name : "NONE") : "NONE")
                    + ", " + (r.enabled && r.gameObject.activeInHierarchy ? "drawn" : "hidden") + ", size " + r.bounds.size.ToString("F3") + extra);
            }
            TestSeen("blade_gear_audit");
        }
        catch (Exception e) { Log("blade gear audit: " + e.Message); }
    }

    // ---------------------------------------------------------------- Snikch's personal stat ceiling
    // The game caps every leader's stats at 20 (unit_type_attribute). Raising that table changes all leaders,
    // including AI ones, so instead only Snikch's own copy of the caps is lifted to 25.
    public const int SNIKCH_CAP = 25;
    public const int SNIKCH_WS_ACC_CAP = 30;   // Weapon Skill and Accuracy go to 30
    static FieldInfo fMaxList;
    // v72: every named hero has his own class (unit row) in the database; classes/classes.py builds them.
    public const int CLASS_SNIKCH = 150, CLASS_THANQUOL = 151, CLASS_BONERIPPER = 152, CLASS_SKROLK = 153, CLASS_KRATCH = 154;
    public static bool IsSnikch(Unit u)
    {
        if (u == null || u.UnitSave == null || u.UnitSave.stats == null) return false;
        if (B((int)u.Id) == CLASS_SNIKCH) return true;   // v72: his own class
        if (B((int)u.Id) != 7) return false;   // older saves: the borrowed class + his name
        string o = u.UnitSave.stats.overrideName, n = u.UnitSave.stats.name;
        return (o != null && o.IndexOf("Snikch", StringComparison.OrdinalIgnoreCase) >= 0) || n == "Putrus Slynker";
    }
    public const int THANQUOL_INT_CAP = 25;
    public const int BONERIPPER_T_CAP = 30;
    public const int BONERIPPER_OP_CAP = 11;
    static bool firstBoneOp = true;
    public static bool IsBoneripper(Unit u)
    {
        if (u == null || u.UnitSave == null || u.UnitSave.stats == null) return false;
        if (B((int)u.Id) == CLASS_BONERIPPER) return true;   // v72: his own class
        if (B((int)u.Id) != 12) return false;   // older saves: the borrowed class + his name
        string o = u.UnitSave.stats.overrideName, n = u.UnitSave.stats.name;
        return (n != null && n.IndexOf("Boneripper", StringComparison.OrdinalIgnoreCase) >= 0) || (o != null && o.IndexOf("Boneripper", StringComparison.OrdinalIgnoreCase) >= 0);
    }
    // v73: at warband rank 6 the roster has a leader, two hero slots and one impressive pair; Boneripper filled the
    // whole pair and pushed Kratch out of the line-up. In the hideout he now takes a single slot (as on the improved
    // roster); in missions the game's own rule is kept.
    public static bool BoneripperOneSlot(Unit u)
    {
        try { return u != null && !PandoraSingleton<MissionManager>.Exists() && IsBoneripper(u); }
        catch { return false; }
    }
    // v98: Kratch may also take a henchman slot (7-11) or the reserve, besides the hero slots the game allows
    public static bool PersonaHenchSlot(Unit u, int toIndex)
    {
        try { return u != null && toIndex >= 3 && IsKratch(u); }
        catch { return false; }
    }
    public static bool IsThanquol(Unit u)
    {
        if (u == null || u.UnitSave == null || u.UnitSave.stats == null) return false;
        if (B((int)u.Id) == CLASS_THANQUOL) return true;   // v72: his own class
        if (B((int)u.Id) != 8) return false;   // older saves: the borrowed class + his name
        string o = u.UnitSave.stats.overrideName, n = u.UnitSave.stats.name;
        return (n != null && n.IndexOf("Thanquol", StringComparison.OrdinalIgnoreCase) >= 0) || (o != null && o.IndexOf("Thanquol", StringComparison.OrdinalIgnoreCase) >= 0);
    }
    // The unit type caps OP at 9 for every hero; Thanquol's own cap rises by whatever his
    // Staff of the Horned One adds, so its Warpstone Reservoir (+2 OP) is not thrown away.
    public const int THANQUOL_OP_CAP = 11;
    static bool firstOp = true;
    public const int SNIKCH_OP_CAP = 11;
    static bool firstSnikchOp = true;
    public static int UnitMaxOp(int max, Unit u)
    {
        try
        {
            if (IsKratch(u)) return Math.Max(max, TCap(KRATCH_OP_CAP, max, u));
            if (IsSkrolk(u)) { if (firstSkrolkOp) { firstSkrolkOp = false; Log("Skrolk OP cap " + SKROLK_OP_CAP + " applied"); } return Math.Max(max, TCap(SKROLK_OP_CAP, max, u)); }
            if (IsSnikch(u))
            {
                if (firstSnikchOp) { firstSnikchOp = false; Log("Snikch OP cap " + SNIKCH_OP_CAP + " applied"); }
                return Math.Max(max, TCap(SNIKCH_OP_CAP, max, u));
            }
            if (IsBoneripper(u))
            {
                if (firstBoneOp) { firstBoneOp = false; Log("Boneripper OP cap " + BONERIPPER_OP_CAP + " applied"); }
                return Math.Max(max, TCap(BONERIPPER_OP_CAP, max, u));
            }
            if (!IsThanquol(u)) return max;
            if (firstOp) { firstOp = false; Log("Thanquol OP cap " + THANQUOL_OP_CAP + " applied"); }
            return Math.Max(max, TCap(THANQUOL_OP_CAP, max, u));
        }
        catch { return max; }
    }
    public const int BONERIPPER_SP_CAP = 9, PAIN_FURY_ENCHANT = 1715;
    static bool firstBoneSp = true;
    public static int UnitMaxSp(int max, Unit u)
    {
        try
        {
            if (!IsBoneripper(u)) return max;
            if (firstBoneSp) { firstBoneSp = false; Log("Boneripper SP cap " + BONERIPPER_SP_CAP + " applied"); }
            return Math.Max(max, TCap(BONERIPPER_SP_CAP, max, u));
        }
        catch { return max; }
    }
    // Thanquol's Warpstone Collar: taking melee damage gives Pain-Fed Fury (+20% melee damage through his next turn)
    public static void OnTrigger(UnitController uc, EnchantmentTriggerId trig)
    {
        try
        {
            if (uc == null || uc.unit == null) return;
            if (trig == EnchantmentTriggerId.ON_MELEE_DAMAGE) { HitStates(uc); return; }   // v279: ON_HIT weapons (Mechanics.cs)
            if (trig != EnchantmentTriggerId.ON_MELEE_DAMAGE_RECEIVED) return;
            HurtStates(uc);   // v246: any bearer of an ON_HURT item (Mechanics.cs)
        }
        catch (Exception ex) { Debug.LogError("[Personae] pain-fed fury failed: " + ex); }
    }
    // v261: the game builds a warrior's stat maxima once (Unit.Init). Every Persona cap is now rebuilt from the game's
    // own untouched list, so a tier change (level-up, or the test tiers) can lower the caps as well as raise them.
    static readonly Dictionary<Unit, List<UnitTypeAttributeData>[]> maxLists = new Dictionary<Unit, List<UnitTypeAttributeData>[]>();
    static readonly Dictionary<Unit, int> capTierOf = new Dictionary<Unit, int>();
    static List<UnitTypeAttributeData> PristineMax(Unit u, List<UnitTypeAttributeData> cur)
    {
        List<UnitTypeAttributeData>[] pr;
        if (maxLists.TryGetValue(u, out pr) && pr[0] == cur) return pr[1];
        if (maxLists.Count > 300) { maxLists.Clear(); capTierOf.Clear(); }
        maxLists[u] = new[] { cur, cur };
        return cur;
    }
    static void MaxBuilt(Unit u, List<UnitTypeAttributeData> dst)
    {
        List<UnitTypeAttributeData>[] pr; if (maxLists.TryGetValue(u, out pr)) pr[0] = dst;
        capTierOf[u] = CapKey(u);
    }
    static int CapKey(Unit u) { return PersonaTier(u) + (LiteFor(u) ? 10 : 0); }
    // PersonaSyncLive: the caps follow the tier the moment it changes
    static bool RecapIfTierChanged(Unit u)
    {
        int k; if (capTierOf.TryGetValue(u, out k) && k == CapKey(u)) return false;
        FixUnitMax(u); return true;
    }
    public static void FixUnitMax(Unit u)
    {
        try
        {
            if (IsKratch(u)) { KratchMax(u); return; }
            bool snikch = IsSnikch(u), thq = !snikch && IsThanquol(u), bone = !snikch && !thq && IsBoneripper(u), skr = !snikch && !thq && !bone && IsSkrolk(u);
            if (!snikch && !thq && !bone && !skr) return;
            if (fMaxList == null) fMaxList = typeof(Unit).GetField("baseAttributesDataMax", BindingFlags.NonPublic | BindingFlags.Instance);
            List<UnitTypeAttributeData> src = fMaxList.GetValue(u) as List<UnitTypeAttributeData>;
            if (src == null) return;
            src = PristineMax(u, src);   // v261
            Type t = typeof(UnitTypeAttributeData);
            MethodInfo sId = t.GetProperty("Id").GetSetMethod(true), sType = t.GetProperty("UnitTypeId").GetSetMethod(true),
                       sAttr = t.GetProperty("AttributeId").GetSetMethod(true), sMax = t.GetProperty("Max").GetSetMethod(true);
            List<UnitTypeAttributeData> dst = new List<UnitTypeAttributeData>(src.Count);
            bool lite = LiteFor(u);   // v261: Lite keeps the common limits (as Kratch's caps always did)
            for (int i = 0; i < src.Count; i++)
            {
                UnitTypeAttributeData d = src[i], c = new UnitTypeAttributeData();
                sId.Invoke(c, new object[] { d.Id }); sType.Invoke(c, new object[] { d.UnitTypeId });
                sAttr.Invoke(c, new object[] { d.AttributeId }); int mx = skr ? ((d.AttributeId == AttributeId.INTELLIGENCE_MAX || d.AttributeId == AttributeId.LEADERSHIP_MAX) ? Math.Max(d.Max, SKROLK_INT_LD_CAP) : d.Max) : snikch ? Math.Max(d.Max, (d.AttributeId == AttributeId.WEAPON_SKILL_MAX || d.AttributeId == AttributeId.ACCURACY_MAX) ? SNIKCH_WS_ACC_CAP : SNIKCH_CAP) : bone ? ((d.AttributeId == AttributeId.TOUGHNESS_MAX || d.AttributeId == AttributeId.STRENGTH_MAX) ? Math.Max(d.Max, BONERIPPER_T_CAP) : d.Max) : ((d.AttributeId == AttributeId.INTELLIGENCE_MAX || d.AttributeId == AttributeId.LEADERSHIP_MAX) ? Math.Max(d.Max, THANQUOL_INT_CAP) : d.Max);
                mx = lite ? d.Max : d.Max + (int)Math.Round((mx - d.Max) * PersonaPower(u), MidpointRounding.AwayFromZero);   // v99: tier
                sMax.Invoke(c, new object[] { mx });
                dst.Add(c);
            }
            fMaxList.SetValue(u, dst); ProfileTypeMax(u, dst); MaxBuilt(u, dst);
            Log(skr ? "Skrolk intelligence/leadership cap " + SKROLK_INT_LD_CAP + " applied" : snikch ? "personal stat cap " + SNIKCH_CAP + " (WS/Accuracy " + SNIKCH_WS_ACC_CAP + ") applied" : bone ? "Boneripper strength/toughness cap " + BONERIPPER_T_CAP + " applied" : "Thanquol intelligence/leadership cap " + THANQUOL_INT_CAP + " applied");
        }
        catch (Exception e) { Debug.LogError("[Personae] stat cap failed: " + e); }
    }

    // ---- Thanquol: custom zone ids borrow an existing cloud prefab (prefabs are loaded by enum name) ----
    public static string ZonePrefab(object zoneId)
    {
        try
        {
            int id = Convert.ToInt32(zoneId);
            if (id == 85) return "skill_poison_globe";             // v251: Thanquol's burst leaves the clan's own warp-gas, not Nurgle's mist
            if (id == 86) return "spell_poisonous_mist_mastery";   // Skrolk's Plague Wind -> great green cloud
            if (id == 87) return "spell_stench_of_nurgle";         // Skrolk's Stench of Nurgle -> the Plaguebearer's own stench
            if (id >= 88 && id <= 91) return "spell_enshrouding_mist_mastery";   // v247: Thanquol's Shroud of the Horned Rat (tiers 1-4)
            if (id >= 92 && id <= 95) return "spell_enshrouding_mist_normal";   // v251: Thanquol's Warpstone Dust Cloud (tiers 1-4), a grey dust pall
        }
        catch (Exception e) { Debug.LogError("[Personae] zone prefab map failed: " + e); }
        return EnumExtensions.ToLowerString(zoneId);
    }

    // ---- Thanquol: fx names ending in "@green" are spawned normally, then tinted warp-green ----
    public static void FxPre(ref string name, ref UnityEngine.Events.UnityAction<Prometheus.OlympusFire> cb)
    {
        try
        {
            if (name == null || !name.EndsWith("@green")) return;
            name = name.Substring(0, name.Length - 6);
            UnityEngine.Events.UnityAction<Prometheus.OlympusFire> orig = cb;
            cb = delegate (Prometheus.OlympusFire fire)
            {
                try { if (fire != null) TintGreen(fire.gameObject); } catch (Exception e) { Debug.LogError("[Personae] tint failed: " + e); }
                if (orig != null) orig(fire);
            };
        }
        catch (Exception e) { Debug.LogError("[Personae] fx hook failed: " + e); }
    }
    static Color Greenify(Color c)
    {
        float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
        float s = mx > 0f ? (mx - mn) / mx : 0f;
        s = Mathf.Max(s, 0.6f);
        // warp green, hue ~ 100 degrees: (0.45, 1, 0.2) scaled to the original brightness
        Color g = new Color(mx * (1f - s * 0.62f), mx, mx * (1f - s * 0.85f), c.a);
        return Color.Lerp(c, g, 0.85f);
    }
    static readonly string[] tintProps = { "_TintColor", "_Color", "_EmisColor", "_EmissionColor" };
    public static void TintGreen(GameObject go)
    {
        foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.startColor = Greenify(ps.startColor);
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            foreach (Material m in r.materials)
                foreach (string p in tintProps) if (m != null && m.HasProperty(p)) m.SetColor(p, Greenify(m.GetColor(p)));
        foreach (Light l in go.GetComponentsInChildren<Light>(true)) l.color = Greenify(l.color);
        if (firstTint) { firstTint = false; Log("warpgale fx tinted green: " + go.name); }
    }
    static bool firstTint = true;

    // ---- Thanquol: Bless with Filth regeneration, 15-25 per turn scaled by the caster's spell power ----
    public const int FILTH_REGEN_ENCHANT = 1707;
    public static void FilthRegen(Unit u)
    {
        BattleTurnLog(u);   // v122
        OosTurnStart();     // v219
        OppBattleLine();    // v294
        try { if (u != null && PandoraSingleton<MissionManager>.Exists()) { UnitController tc = PandoraSingleton<MissionManager>.Instance.GetUnitController(u); if (tc != null && tc.AICtrlr != null) ForgetHidden(tc); } } catch { }   // v124
        try
        {
            if (u == null || u.Enchantments == null || !PandoraSingleton<MissionManager>.Exists()) return;
            for (int i = 0; i < u.Enchantments.Count; i++)
            {
                Enchantment e = u.Enchantments[i];
                if (e == null || B((int)e.Id) != FILTH_REGEN_ENCHANT) continue;
                Unit caster = e.Provider ?? u;
                int roll = CRand(caster, "filth_regen");
                int heal = PandoraUtils.Round((roll + caster.DamageBonusSpell) * (1f + caster.DamageBonusArcMagPerc / 100f));
                int before = u.CurrentWound;
                u.CurrentWound = before + heal;
                int healed = u.CurrentWound - before;
                UnitController uc = PandoraSingleton<MissionManager>.Instance.GetUnitController(u);
                if (uc != null && healed > 0) uc.ComputeDirectWound(-healed, true, PandoraSingleton<MissionManager>.Instance.GetUnitController(caster), true);
                Log("filth regen +" + healed + " (rolled " + roll + ")");
                if (healed > 0) CLog(CN(u) + " is knitted back together by " + CN(caster) + "'s warp-filth: " + healed + " wounds mended.", u);
                break;
            }
        }
        catch (Exception ex) { Debug.LogError("[Personae] filth regen failed: " + ex); }
        MechanicsTurnStart(u);   // v246: regen items, aura items, guards (Mechanics.cs)
        SkrolkTurnStart(u);
        try { KratchTurnStart(u); } catch (Exception ex) { Debug.LogError("[Personae] kratch turn start failed: " + ex); }
    }

    // ---- Boneripper: Moulder's Iron Harness and Bodyguard of the Grey Seer: shared registries in Mechanics.cs (v246) ----
    public const int HARNESS_ITEM = 1704, BODYGUARD_SKILL = 1715, BODYGUARD_ENCHANT = 1714;

    // ======================= SHADOW STAB: the assassination (v36) =======================
    // Snikch's 3 attacks per action become one execution: right blade, left blade (feints that only
    // stagger), then the tail blade lunges in with both arm blades for the kill. Always out of action.
    public const int SHADOW_STAB_SKILL = 1701;
    public const int TERRORISED_ENCHANT = 1716;
    static UnitController stabTail, stabVictim;      // set while the tail lunge plays
    static float stabT0; static bool stabImpactDone;
    static Transform[] stabBones; static int stabBonesFor;
    static readonly Vector3 BLADE_TIP_LOCAL = new Vector3(-0.3444f, 0.7868f, -0.3168f);
    static readonly Vector3 BLADE_AXIS_LOCAL = new Vector3(-0.2674f, 0.8456f, -0.462f);
    static readonly int[] TAIL_IDX_LEGL_CLOTH = { 7, 8, 9, 10, 11 }, TAIL_IDX_LEGR_ARMORL = { 0, 1, 2, 3, 4 };

    static bool IsStab(UnitController uc)
    {
        return uc != null && uc.unit != null && uc.CurrentAction != null && uc.CurrentAction.skillData != null
            && B((int)uc.CurrentAction.skillData.Id) == SHADOW_STAB_SKILL && IsSnikch(uc.unit);
    }

    // v140: the game counts strikes per TURN (attackUsed resets only at turn start), so a second attack in the same
    // turn got a single strike. Snikch gets his full strikes on every attack he makes; Shadow Stab is one strike only:
    // all three blades at once, for the kill.
    static int strikeLogs; static bool stabMarkAware; internal static int stabDodgeState = -1;
    static void SnikchStrikes(ActionStatus action, UnitController owner)
    {
        if (owner == null || owner.unit == null || action == null || action.skillData == null || !IsSnikch(owner.unit)) return;
        UnitActionId a = action.skillData.UnitActionId;
        if (a != UnitActionId.MELEE_ATTACK && a != UnitActionId.CHARGE) return;
        int per = Mathf.Max(1, owner.unit.AttackPerAction);
        bool stab = B((int)action.skillData.Id) == SHADOW_STAB_SKILL;
        owner.attackUsed = stab ? per - 1 : 0;
        if (strikeLogs++ < 12) Log("snikch strikes: " + (stab ? "Shadow Stab, one strike with all three blades" : per + " strike(s) this attack"));
        if (stab) StabCamStart(owner);   // v185
        if (stab)
        {   // v186: did the mark see him coming? (veil already gone, or a legend who caught a glimpse of him this turn)
            UnitController mk = owner.defenderCtrlr;
            if (mk == null && action.Targets != null && action.Targets.Count > 0) mk = action.Targets[0];
            stabDodgeState = -1;
            stabMarkAware = mk != null && (!IsShadowed(owner.unit) || PersonaSpots(mk, owner));
            Log("shadow stab: the mark " + (mk != null ? mk.unit.Name : "?") + (stabMarkAware ? " saw him coming" : " never saw him"));
        }
        if (!stab && per > 1) CLog(SkN(1710, "Deathmaster's Art") + ": " + CN(owner) + "'s blades strike " + per + " times.", owner);
    }

    // hook: UnitController.ComputeWound start. true = handled (skip the game's own damage roll)
    // v269: the attack panel shows the strike's damage as a number; for Shadow Stab that line is left empty (the bar still
    // empties and the label reads ASSASSINATED)
    static System.Reflection.MethodInfo retroGet; static System.Reflection.FieldInfo retroDmg;
    static void StabHideDamage(UnitController def)
    {
        try
        {
            var bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            if (retroGet == null) retroGet = typeof(UIRetroaction).GetMethod("GetTarget", bf, null, new Type[] { typeof(UnitController) }, null);
            if (retroDmg == null) retroDmg = typeof(RetroactionInfo).GetField("damageOrEffect", bf);
            if (retroGet == null || retroDmg == null) return;
            int n = 0;
            foreach (UIRetroaction r in UnityEngine.Object.FindObjectsOfType<UIRetroaction>())
            {
                object info = retroGet.Invoke(r, new object[] { def });
                if (info != null) { retroDmg.SetValue(info, string.Empty); n++; }
            }
            if (n > 0 && stabHideLogs++ < 3) Log("shadow stab: damage number hidden on " + n + " panel(s)");
        }
        catch (Exception e) { Log("shadow stab: damage number not hidden: " + e.Message); }
    }
    static int stabHideLogs;
    public static bool StabComputeWound(UnitController uc)
    {
        try
        {
            if (!IsStab(uc)) return ShieldRedirect(uc);   // v248: a shield skill (Mechanics.cs); the assassination is never shielded
            UnitController def = uc.defenderCtrlr;
            if (def == null || def.unit == null) return false;
            int per = Mathf.Max(1, uc.unit.AttackPerAction);
            bool final = uc.attackUsed >= per - 1;
            def.unit.PreviousStatus = def.unit.Status;
            uc.attackResultId = AttackResultId.HIT; def.attackResultId = AttackResultId.HIT;
            if (!final)
            {   // a feint: it lands, staggers him, draws no blood yet
                uc.criticalHit = false; def.criticalHit = false; def.flyingLabel = string.Empty;
                uc.animator.speed = 1.45f; stabSpeedUnit = uc;
                Log("Shadow Stab strike " + (uc.attackUsed + 1) + "/" + per);
                return true;
            }
            uc.animator.speed = 1.0f;
            int num = 9999;   // v140: one massive strike, all three blades
            uc.criticalHit = true; def.criticalHit = true;
            PandoraSingleton<NoticeManager>.Instance.SendNotice(Notices.RETROACTION_TARGET_DAMAGE, def, num, true);
            StabHideDamage(def);   // v269: no number: the blades do not count wounds, they end the mark
            int hpBefore = Mathf.Max(0, def.unit.CurrentWound);
            int left = IsTestDummy(def.unit) ? 0 : StabSurvives(hpBefore);   // v358: a towering mark may cling to a sliver of life
            uc.IncrementDamageDoneStats(def.unit, hpBefore - left, true);   // the stats keep what he truly had left
            if (!IsTestDummy(def.unit)) def.unit.CurrentWound = left;
            def.lastActionWounds -= num;
            def.flyingLabel = left > 0 ? "BARELY STANDING" : "ASSASSINATED";
            uc.TriggerEnchantments(EnchantmentTriggerId.ON_DAMAGE);
            def.TriggerEnchantments(EnchantmentTriggerId.ON_DAMAGE_RECEIVED);
            uc.TriggerEnchantments(EnchantmentTriggerId.ON_MELEE_DAMAGE);
            def.TriggerEnchantments(EnchantmentTriggerId.ON_MELEE_DAMAGE_RECEIVED);
            bool dummy = IsTestDummy(def.unit);   // v268: the DEV test battle's durable foes take the whole strike and stand
            if (dummy) { def.unit.CurrentWound = def.unit.GetAttribute(AttributeId.WOUND); def.flyingLabel = "ASSASSINATED (TEST DUMMY)"; Log("TEST BATTLE: Shadow Stab on a durable foe: " + def.unit.Name + " stands"); TestSeen("key:stab_dummy"); }
            else def.unit.CurrentWound = left;   // nothing else saves him: re-set after any on-damage effects
            PandoraSingleton<NoticeManager>.Instance.SendNotice(Notices.UNIT_ATTRIBUTES_CHANGED, def.unit);
            if (!dummy && left <= 0) def.CheckOutOfAction(uc);
            PandoraSingleton<MissionManager>.Instance.MissionEndData.UpdateUnit(def);
            PandoraSingleton<MissionManager>.Instance.MissionEndData.UpdateUnit(uc);
            PandoraSingleton<NoticeManager>.Instance.SendNotice(Notices.UNIT_ATTRIBUTES_CHANGED, def.unit);
            Log("Shadow Stab: " + def.unit.Name + (left > 0 ? " survives with " + left + " of " + hpBefore + " wounds" : " assassinated (" + num + " wounds)"));
            CLog(SkN(SHADOW_STAB_SKILL, "Shadow Stab") + ": all three of " + CN(uc) + "'s blades drive home. " + CN(def) + (dummy ? " would be taken Out of Action (test dummy: stands)." : left > 0 ? " is so vast that he clings to life by a thread (" + left + " wounds left)." : " is taken Out of Action."), uc, def);
            if (dummy) StabSurvivesTest();
            // v157: the wound is worked out before the swing starts, so the tail lunge is timed from the strike's launch
            StabRestoreTail(); stabTail = uc; stabVictim = def; stabImpactDone = false; stabLogStart = false; stabLogPeak = false; stabExtra = 0f; stabLogHold = false; stabLock = false;
            stabT0 = (stabLaunchFor == uc && Time.time - stabLaunchT < 3f) ? stabLaunchT + STAB_TAIL_DELAY : Time.time + STAB_TAIL_DELAY;
            return true;
        }
        catch (Exception e) { Debug.LogError("[Personae] Shadow Stab failed, normal damage used: " + e); return false; }
    }

    // v358: Shadow Stab on a towering mark (Core: made for the boss fights of later volumes). Past stab_big_hp wounds,
    // every stab_step_hp more is one tier: tier k keeps at most k x stab_big_left % of his wounds; the chance of
    // nothing left drops 10 points a tier (60% at tier 1, never below 10%) and the roll leans less hard towards zero.
    static int StabTier(int hp) { return hp <= CODE["stab_big_hp"].lo ? 0 : 1 + (hp - CODE["stab_big_hp"].lo - 1) / CODE["stab_step_hp"].lo; }
    static int StabSurvives(int hp)
    {
        int k = StabTier(hp);
        if (k <= 0) return 0;
        float none = Mathf.Max(0.1f, 0.6f - 0.1f * (k - 1));
        float max = Mathf.Min(50f, k * CODE["stab_big_left"].lo);
        float e = Mathf.Max(1f, 3.5f - 0.5f * k);   // tier 1: u^3, tier 2: u^2.5 ... tier 5 and up: even
        bool immune = hp > CODE["stab_immune_hp"].lo;   // v359: past this no single stab can end him: he keeps at least 1%
        if (immune) none = 0f;
        float pct = UnityEngine.Random.value < none ? 0f : max * Mathf.Pow(UnityEngine.Random.value, e);
        if (immune) pct = Mathf.Max(1f, pct);
        int left = Mathf.Clamp(Mathf.FloorToInt(hp * pct / 100f), immune ? 1 : 0, hp - 1);
        Log("Shadow Stab vs a towering mark (" + hp + " wounds, tier " + k + ": up to " + max + "%, " + Mathf.RoundToInt(none * 100) + "% none): " + pct.ToString("0.00") + "% rolled, " + left + " left");
        TestSeen("stab_big_roll");
        return left;
    }
    // DEV test battle: the dummies are small, so each stab on one also rolls the first four tiers and logs them
    static void StabSurvivesTest()
    {
        string r = "";
        for (int k = 1; k <= 4; k++) { int hp = CODE["stab_big_hp"].lo + CODE["stab_step_hp"].lo * k - 250; r += (k > 1 ? ", " : "") + hp + " wounds keeps " + StabSurvives(hp); }
        Log("TEST BATTLE: Shadow Stab towering marks: " + r);
    }

    // hook: UnitMenuController.LaunchAction start: right blade, then left blade, then the finisher
    public static void StabVariation(UnitMenuController umc)
    {
        try
        {
            UnitController uc = umc as UnitController;
            if (uc == null) return;
            if (!IsStab(uc)) { AttackVarietyLaunch(uc); return; }   // v216: more strikes for every Persona
            if (uc.seqData.action != 19) return;
            AvRevert(uc);   // v216: the stab's clips go over his own controller
            bool finisher = uc.attackUsed >= Mathf.Max(1, uc.unit.AttackPerAction) - 1;
            uc.seqData.attackVariation = finisher ? 0 : uc.attackUsed % 2;   // v216b: the finisher is always his first flurry
            StabClipsLaunch(uc);   // v139
            if (uc.attackUsed >= Mathf.Max(1, uc.unit.AttackPerAction) - 1)
            {   // v157: the finisher's swing starts now; the tail drives in as the blades land
                stabLaunchFor = uc; stabLaunchT = Time.time;
                if (stabTail == uc && !stabImpactDone) stabT0 = Time.time + STAB_TAIL_DELAY;
                ScorpionLaunch(uc);   // v276: the Scorpion Strike (StabScorpion.cs)
            }
            if (System.IO.File.Exists(SnikchDir + "enable_stab_arms.txt")) StabArmsLaunch(uc);   // v124 (off since v139)
        }
        catch { }
    }

    static Transform[] TailBones(UnitController uc)
    {
        if (stabBones != null && stabBonesFor == uc.GetInstanceID() && stabBones[4] != null) return stabBones;
        // v174: the rig's own tail bones by name, as the tail carry finds them (the renderer's bone list was not reliable
        // once the rig was de-optimized); the old renderer lookup stays as a fallback
        Transform root = uc.animator != null ? uc.animator.transform : ((Component)uc).transform;
        var nb = new Transform[5]; bool ok = true;
        for (int i = 0; i < 5; i++) { nb[i] = FindDeep(root, TAIL_NAMES[i]); if (nb[i] == null) ok = false; }
        if (ok) { stabBones = nb; stabBonesFor = uc.GetInstanceID(); stabBonesSrc = "rig_tail1-5"; return nb; }
        foreach (SkinnedMeshRenderer r in uc.GetComponentsInChildren<SkinnedMeshRenderer>(false))
        {
            if (r == null || r.sharedMesh == null || !r.enabled) continue;
            string n = r.sharedMesh.name; int[] idx = null;
            if (n.StartsWith("ska_assassin_legl_cloth_01_LOD0")) idx = TAIL_IDX_LEGL_CLOTH;
            else if (n.StartsWith("ska_assassin_legr_armorl_01_LOD0")) idx = TAIL_IDX_LEGR_ARMORL;
            if (idx == null || r.bones == null || r.bones.Length <= idx[4]) continue;
            var b = new Transform[5]; for (int i = 0; i < 5; i++) b[i] = r.bones[idx[i]];
            stabBones = b; stabBonesFor = uc.GetInstanceID(); stabBonesSrc = "renderer " + n; return b;
        }
        return null;
    }
    static string stabBonesSrc = "";
    static Vector3[] stabSegOrig; static Transform[] stabSegFor;
    static bool stabLogStart, stabLogPeak;
    static void StabRestoreTail()
    {   // v174: put the stretched tail segments back to their own length
        if (stabSegOrig == null || stabSegFor == null) return;
        for (int i = 1; i < 5; i++) if (stabSegFor[i] != null) stabSegFor[i].localPosition = stabSegOrig[i];
        stabSegFor = null;
    }

    static float StabWeight(float t)
    {   // wind up 0.10s, lunge in 0.14s, hold 0.70s (v174: was 0.30s), recover 0.40s
        if (t < 0.10f) return 0f;
        if (t < 0.24f) { float u = (t - 0.10f) / 0.14f; return u * u * (3 - 2 * u); }
        if (t < 1.24f) return 1f;
        if (t < 1.64f) { float u = 1 - (t - 1.24f) / 0.40f; return u * u * (3 - 2 * u); }
        return -1f;
    }

    static UnitController stabSpeedUnit; static int noTailStrike = -1;
    static UnitController stabLaunchFor; static float stabLaunchT;
    const float STAB_TAIL_DELAY = 0.45f;   // v157: into the flurry, where the arm blades bite
    static void StabLateUpdate(UnitController uc)
    {
        if (stabSpeedUnit != null && uc == stabSpeedUnit && !IsStab(uc)) { uc.animator.speed = 1f; stabSpeedUnit = null; }   // safety
        try { StabClipsGuard(uc); } catch (Exception e) { scFailed = true; Debug.LogError("[Personae] stab clips guard: " + e); }   // v139
        try { TailCarry(uc); } catch (Exception e) { tcFailed = true; Debug.LogError("[Personae] tail carry: " + e); }   // v125
        try { StabArmsLateUpdate(uc); } catch (Exception e) { saFailed = true; Debug.LogError("[Personae] stab arms: " + e); }   // v124
        try { if (ScorpionLateUpdate(uc)) return; } catch (Exception e) { zsFailed = true; ScorpionRestore(); zsUnit = null; Debug.LogError("[Personae] scorpion strike: " + e); }   // v276
        if (stabTail == null || uc != stabTail) return;
        float t = Time.time - stabT0, w = t < 0f ? 0f : StabWeight(t);
        if (w < 0f) { StabRestoreTail(); stabTail = null; return; }
        if (!stabImpactDone && t >= 0.24f) { stabImpactDone = true; uc.StartCoroutine(StabImpact(uc, stabVictim)); }
        if (w <= 0f || stabVictim == null) return;
        if (noTailStrike < 0) noTailStrike = System.IO.File.Exists(PersonaDir + "disable_tail_strike.txt") ? 1 : 0;
        if (noTailStrike == 1) { if (!stabLogStart) { stabLogStart = true; Log("tail lunge: off (disable_tail_strike.txt)"); } return; }
        Transform[] b = TailBones(uc);
        if (b == null) { if (!stabLogStart) { stabLogStart = true; Log("tail lunge: no tail bones found, skipped"); } return; }
        // v214: steady lunge. The tail used to be re-solved every frame from wherever the flurry animation had swung it,
        // towards a point that moved as the mark reeled, with a part-strength bend and a length that kept growing when it
        // fell short: it wobbled. Now the mark's point, the tail's length and its starting pose are taken once, when the
        // lunge begins; every frame solves from that same pose with full strength, and the result is smoothed.
        if (!stabLock)
        {
            stabLock = true;
            Collider col = stabVictim.GetComponent<Collider>();
            Vector3 tg = col != null ? col.bounds.center : ((Component)stabVictim).transform.position + Vector3.up * 0.8f;
            if (col != null)
            {   // v185: the blade goes into his near side, not his middle (a rat ogre's middle is a metre inside him)
                Vector3 near = col.ClosestPointOnBounds(b[0].position);
                tg = Vector3.Lerp(near, tg, 0.25f); tg.y = Mathf.Max(tg.y, ((Component)stabVictim).transform.position.y + 0.6f);
            }
            stabTarget = tg;
            stabStartRot = new Quaternion[5]; stabSolved = new Quaternion[5];
            for (int i = 0; i < 5; i++) { stabStartRot[i] = b[i].localRotation; stabSolved[i] = b[i].localRotation; }
            if (stabSegFor != b) { stabSegFor = b; stabSegOrig = new Vector3[5]; for (int i = 1; i < 5; i++) stabSegOrig[i] = b[i].localPosition; }
            float reach0 = (b[4].TransformPoint(BLADE_TIP_LOCAL) - b[4].position).magnitude;
            for (int i = 1; i < 5; i++) reach0 += (b[i].position - b[i - 1].position).magnitude;
            // long enough to reach the mark with a little bend to spare (a Deathmaster's tail is longer than it looks)
            stabK = Mathf.Clamp((stabTarget - b[0].position).magnitude / Mathf.Max(0.05f, reach0) * 1.12f, 1f, 2.2f);
            Log("tail lunge: " + stabBonesSrc + ", blade point " + (b[4].TransformPoint(BLADE_TIP_LOCAL) - stabTarget).magnitude.ToString("0.00") + " m from " + stabVictim.unit.Name + ", tail x" + stabK.ToString("0.00"));
            stabLogStart = true;
        }
        Vector3 target = stabTarget; float k = stabK;
        for (int i = 0; i < 5; i++) stabAnim[i] = b[i].localRotation;   // this frame's animated pose, to blend in and out from
        // solve from the captured pose at full length, full strength
        for (int i = 0; i < 5; i++) b[i].localRotation = stabStartRot[i];
        for (int i = 1; i < 5; i++) b[i].localPosition = stabSegOrig[i] * k;
        for (int it = 0; it < 16; it++)
            for (int j = 3; j >= 0; j--)
            {
                Vector3 eff = b[4].TransformPoint(BLADE_TIP_LOCAL);
                Vector3 a = eff - b[j].position, c = target - b[j].position;
                if (a.sqrMagnitude < 1e-6f || c.sqrMagnitude < 1e-6f) continue;
                b[j].rotation = Quaternion.FromToRotation(a, c) * b[j].rotation;
            }
        {   // and turn the blade itself point-first into him
            Vector3 ax = b[4].TransformDirection(BLADE_AXIS_LOCAL), want = target - b[4].TransformPoint(BLADE_TIP_LOCAL - BLADE_AXIS_LOCAL * 0.6f);
            if (want.sqrMagnitude > 1e-6f) b[4].rotation = Quaternion.FromToRotation(ax, want) * b[4].rotation;
        }
        // smooth the solution over real time (the slow-motion impact must not make it jerk), then weigh it in
        float sm = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 18f);
        for (int i = 0; i < 5; i++)
        {
            stabSolved[i] = Quaternion.Slerp(stabSolved[i], b[i].localRotation, sm);
            b[i].localRotation = Quaternion.Slerp(stabAnim[i], stabSolved[i], w);
        }
        float kw = 1f + (k - 1f) * w;
        for (int i = 1; i < 5; i++) b[i].localPosition = stabSegOrig[i] * kw;
        if (!stabLogHold && stabLogPeak && t >= 1.1f && w >= 1f)
        {
            stabLogHold = true;
            Log("tail lunge: held in the mark, blade point " + (b[4].TransformPoint(BLADE_TIP_LOCAL) - target).magnitude.ToString("0.00") + " m (tail x" + k.ToString("0.00") + ")");
        }
        if (!stabLogPeak && w >= 1f)
        {
            stabLogPeak = true;
            Log("tail lunge: at full reach the blade point is " + (b[4].TransformPoint(BLADE_TIP_LOCAL) - target).magnitude.ToString("0.00") + " m from the mark (tail x" + k.ToString("0.00") + ", t " + t.ToString("0.00") + " s)");
        }
    }

    static float stabExtra, stabK; static bool stabLogHold, stabLock; static Vector3 stabTarget; static Quaternion[] stabStartRot, stabSolved, stabAnim = new Quaternion[5];
    static void Fx(string name, Vector3 pos) { try { PandoraSingleton<Prometheus.Prometheus>.Instance.SpawnFx(name, pos); } catch (Exception e) { Log("fx " + name + " failed: " + e.Message); } }

    static System.Collections.IEnumerator StabImpact(UnitController snikch, UnitController victim)
    {
        Vector3 vp = victim != null ? ((Component)victim).transform.position : ((Component)snikch).transform.position;
        Fx("fx_skill_ripping_claws_large_hit_01", vp + Vector3.up * 0.9f);
        Fx("fx_skill_warped_blood_large_01", vp + Vector3.up * 0.8f);
        Fx("fx_skill_death_stench_effect_01", vp);
        Fx("fx_skill_specific_terror_launch_01", ((Component)snikch).transform.position);
        float old = Time.timeScale, oldFixed = Time.fixedDeltaTime;
        if (old < 0.01f) old = 1f;
        Time.timeScale = 0.2f; Time.fixedDeltaTime = oldFixed * 0.2f;   // v207: deeper and longer (was 0.3 for 0.9 s)
        float end = Time.realtimeSinceStartup + 1.3f;
        while (Time.realtimeSinceStartup < end) yield return null;
        if (Mathf.Abs(Time.timeScale - 0.2f) < 0.001f) Time.timeScale = old;   // leave it alone if the game paused meanwhile
        Time.fixedDeltaTime = oldFixed;
        try { TerrorWave(snikch, victim); } catch (Exception e) { Debug.LogError("[Personae] terror wave: " + e); }
    }

    // every enemy who can see the killing must take a Terror test; failing costs -3 OP / -3 SP for a turn
    static void TerrorWave(UnitController snikch, UnitController victim)
    {
        MissionManager mm = PandoraSingleton<MissionManager>.Instance;
        if (victim == null) return;
        Vector3 vp = ((Component)victim).transform.position + Vector3.up * 0.9f;
        int tested = 0, failed = 0;
        List<UnitController> all = mm.GetAliveEnemies(snikch.unit.warbandIdx);
        foreach (UnitController w in new List<UnitController>(all))
        {
            if (w == null || w == victim || w.unit == null || w.unit.Status == UnitStateId.OUT_OF_ACTION) continue;
            if (w.unit.HasEnchantment(EnchantmentTypeId.TERROR) || HasTier(w.unit, TERRORISED_ENCHANT)) continue;   // terror-causers are immune
            Vector3 eye = ((Component)w).transform.position + Vector3.up * 1.3f;
            if ((eye - vp).magnitude > 20f || !ClearSight(eye, vp, w, victim)) continue;
            tested++;
            bool ok = w.unit.Roll(mm.NetworkTyche, Math.Max(0, w.unit.TerrorRoll - CVal(snikch.unit, "stab_terror")), AttributeId.TERROR_ROLL, false, false);
            if (ok) continue;
            failed++;
            w.unit.AddEnchantment((EnchantmentId)TE(TERRORISED_ENCHANT, snikch.unit), snikch.unit, false);
            Fx("fx_skill_specific_terror_hit_01", ((Component)w).transform.position);
            PandoraSingleton<NoticeManager>.Instance.SendNotice(Notices.UNIT_ATTRIBUTES_CHANGED, w.unit);
        }
        Log("Shadow Stab terror wave: " + tested + " saw it, " + failed + " terrorised");
        if (tested > 0) CLog(tested + (tested == 1 ? " enemy" : " enemies") + " saw the killing. " + (failed > 0 ? failed + " " + (failed == 1 ? "is" : "are") + " " + EnN(TERRORISED_ENCHANT, "Terrorised") + "." : "None break."), snikch);
    }

    static bool ClearSight(Vector3 a, Vector3 b, UnitController w, UnitController v)
    {
        Vector3 d = b - a; float len = d.magnitude;
        RaycastHit[] hits = Physics.RaycastAll(a, d / len, len, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit h in hits)
        {
            if (h.collider == null) continue;
            if (h.collider.GetComponentInParent<UnitController>() != null) continue;   // people don't block the view
            return false;
        }
        return true;
    }

    // ---- v44: unique items take no runes ----
    public static bool NoRunes(Item it)
    {
        try { int id = B((int)it.Id); return id >= 1700 && id <= UNIQUE_ITEM_LAST; } catch { return false; }
    }
    public const int UNIQUE_ITEM_LAST = 1713;   // every unique item id (1700..) - extend when adding more
    public static bool CanRune(Item it) { return !NoRunes(it); }
    public static List<RuneMark> BlockRunes(Item item, ref string reason, ref List<RuneMark> avail, ref List<RuneMark> notAvail)
    {
        if (!NoRunes(item)) return null;
        if (avail != null) avail.Clear();
        if (notAvail != null) notAvail.Clear();
        reason = "na_enchant_no_slot";
        return new List<RuneMark>();
    }

    // ---- v45: the Whirl of Weeping Blades grants mastered Web of Steel and Onslaught in battle, on top of his learned
    // skills (never written to the save). v320: Art of Silent Death lives in Deathmaster's Art (its +10 folded in).
    static readonly int[] SNIKCH_GRANTED_ACTIVE = { 65, 560 };   // web_of_steel_mstr, onslaught_mstr
    static readonly int[] SNIKCH_GRANTED_PASSIVE = { };          // v320: art_of_silent_death_mstr (97) folded into Deathmaster's Art
    public static void GrantSnikchSkills(UnitController uc)
    {
        try
        {
            GrantSkrolkRites(uc);
            if (uc == null || uc.unit == null || !IsSnikch(uc.unit)) return;
            Unit u = uc.unit;
            int added = 0;
            foreach (int id in SNIKCH_GRANTED_ACTIVE)
            {
                if (u.ActiveSkills.Exists(x => B((int)x.Id) == id)) continue;
                u.ActiveSkills.Add(PandoraSingleton<DataFactory>.Instance.InitData<SkillData>(id)); added++;
            }
            foreach (int id in SNIKCH_GRANTED_PASSIVE)
            {
                if (u.PassiveSkills.Exists(x => B((int)x.Id) == id)) continue;
                u.PassiveSkills.Add(PandoraSingleton<DataFactory>.Instance.InitData<SkillData>(id)); added++;
            }
            // a learned normal-quality copy would double up: drop it, the mastered one replaces it
            u.ActiveSkills.RemoveAll(x => B((int)x.Id) == 64 || B((int)x.Id) == 559);
            u.PassiveSkills.RemoveAll(x => B((int)x.Id) == 96 || B((int)x.Id) == 97);
            if (added > 0) { u.UpdateAttributes(); Log("Deathmaster's blades: granted " + added + " mastered skills (Web of Steel, Onslaught)"); CLog(CN(u) + ": " + ItN(1700, "Whirl of Weeping Blades") + ". Web of Steel and Onslaught, both mastered.", u); }
        }
        catch (Exception e) { Debug.LogError("[Personae] grant skills: " + e); }
    }

    // ---- v46: unique item tooltips: hide the (empty) mark block, and measure the text box ----
    static readonly HashSet<int> measuredItems = new HashSet<int>();
    public static void ItemDescDone(UIInventoryItemDescription d, Item item)
    {
        try
        {
            if (d == null || item == null || !NoRunes(item)) return;
            if (d.runeBlock != null) d.runeBlock.gameObject.SetActive(false);
            var t = d.description;
            if (t == null || !measuredItems.Add((int)item.Id * 10 + (int)item.QualityData.Id)) return;
            Canvas.ForceUpdateCanvases();
            var rt = t.rectTransform;
            var gen = t.cachedTextGenerator;
            float line = t.font != null ? t.font.lineHeight * t.fontSize / Math.Max(1, t.font.fontSize) * t.lineSpacing : 0f;
            Log("tooltip " + (int)item.Id + "/" + item.QualityData.Id + ": box " + rt.rect.width.ToString("0") + "x" + rt.rect.height.ToString("0")
                + " text needs " + t.preferredHeight.ToString("0") + " lines " + (gen != null ? gen.lineCount : -1)
                + " fontSize " + t.fontSize + " bestFit " + t.resizeTextForBestFit + " vOverflow " + t.verticalOverflow
                + " screen " + Screen.width + "x" + Screen.height + " textTopY " + rt.position.y.ToString("0")
                + " canvasScale " + (t.canvas != null ? t.canvas.scaleFactor.ToString("0.00") : "?"));
        }
        catch (Exception e) { Debug.LogError("[Personae] item desc: " + e); }
    }

    // ======================= LORD SKROLK (Clan Pestilens Plague Lord, on the Globadier) =======================
    public const int SKROLK_OP_CAP = 11, SKROLK_INT_LD_CAP = 30;
    public const int SKROLK_ROD = 1706, SKROLK_BOOK = 1707, SKROLK_ROBES = 1708, SKROLK_CENSER = 1709;
    public const int MIASMA_SKILL = 1717, CURSE_OF_ROT_SKILL = 1718, ROT_SUSTAINS_ENCHANT = 1726;
    public static float CENSER_RANGE { get { return CODE["censer_range"].lo; } }
    static bool firstSkrolkOp = true;
    public static bool IsSkrolk(Unit u)
    {
        if (u == null || u.UnitSave == null || u.UnitSave.stats == null) return false;
        if (B((int)u.Id) == CLASS_SKROLK) return true;   // v72: his own class
        if (B((int)u.Id) != 98) return false;   // older saves: the borrowed class + his name
        string o = u.UnitSave.stats.overrideName, n = u.UnitSave.stats.name;
        return (o != null && o.IndexOf("Skrolk", StringComparison.OrdinalIgnoreCase) >= 0) || (n != null && n.IndexOf("Skrolk", StringComparison.OrdinalIgnoreCase) >= 0);
    }
    static bool Carries(Unit u, int itemId)
    {
        if (u == null || u.Items == null) return false;
        foreach (Item it in u.Items) if (it != null && B((int)it.Id) == itemId) return true;
        return false;
    }
    // ---- v51: the Lore of Nurgle. The six spells live in his save (so the hideout shows them); in battle
    // the Liber Bubonicus is the key: with it he knows all six, without it they are dormant (removed for the fight).
    public static readonly int[] NURGLE_SPELLS = { 1718, 1717, 1727, 1728, 1729, 1730 };
    public const int CHILDREN_OF_NURGLE = 1731, FLESHY_ENCHANT = 1730, NURGLE_CURSE_TYPE = 99;
    // v245: lores are shared. A lore's spells, its own miscast table (spell_curse rows of that type), and per caster class
    // the item he needs to cast it (Skrolk: the Liber Bubonicus). Any other caster who knows the spells casts them
    // innately, with the lore's miscasts, fx and blessings.
    public class LoreDef { public string name, miscastLine; public int[] spells; public int miscastType; public Dictionary<int, int> itemFor; }
    static List<LoreDef> lores;
    public static List<LoreDef> LORES
    {
        get
        {
            if (lores == null) lores = new List<LoreDef>
            {
                new LoreDef { name = "the Lore of Nurgle", miscastLine = "Grandfather Nurgle answers instead", spells = NURGLE_SPELLS, miscastType = NURGLE_CURSE_TYPE, itemFor = new Dictionary<int, int> { { 153, SKROLK_BOOK } } },   // Vol. 1
            };
            return lores;
        }
    }
    public static LoreDef LoreOf(int spell) { int b = B(spell); foreach (LoreDef l in LORES) if (Array.IndexOf(l.spells, b) >= 0) return l; return null; }
    public static bool LoreReady(Unit u, LoreDef l) { int item; return u != null && l != null && (!l.itemFor.TryGetValue((int)u.Id, out item) || Carries(u, item)); }
    public static bool IsNurgleLore(int spell) { LoreDef l = LoreOf(spell); return l != null && l.miscastType == NURGLE_CURSE_TYPE; }
    public static float CHILDREN_RANGE { get { return CODE["children_range"].lo; } }
    public static void GrantSkrolkRites(UnitController uc)
    {
        try
        {
            if (uc == null || uc.unit == null) return;
            if (IsSkrolk(uc.unit)) uc.unit.ActiveSkills.RemoveAll(x => B((int)x.Id) == 1717 || B((int)x.Id) == 1718);   // v50 rites are spells now
            GrantItemSpells(uc);   // v172: every item-granted lore, for every unit (ItemSpells.cs)
        }
        catch (Exception e) { Debug.LogError("[Personae] item spells: " + e); }
    }
    // SpellCurse.Enter start: remember the caster (for PickCurse) and, after a successful Nurgle spell,
    // Children of Nurgle: Skrolk and allies within 4 m regain 8-12 wounds.
    static UnitController curseCaster;
    public static void SkrolkSpellCurse(UnitController uc)
    {
        curseCaster = uc;
        Skitterleap(uc);
        try { NurgleSpellLands(uc); } catch (Exception e) { Debug.LogError("[Personae] nurgle hit fx: " + e); }   // v124
        try { SpellVoiceLands(uc); } catch (Exception e) { Debug.LogError("[Personae] spell voice land: " + e); }   // v251
        try { ThirteenLands(uc); } catch (Exception e) { ShadeError(e); }   // v312
        try { CastPoseLands(uc); } catch { }   // v277
        try
        {
            if (uc == null || uc.unit == null || !uc.currentSpellSuccess) return;
            LoreDef lore = LoreOf((int)uc.currentSpellId);
            if (lore == null || lore.miscastType != NURGLE_CURSE_TYPE || !LoreReady(uc.unit, lore)) return;
            if (!uc.unit.PassiveSkills.Exists(x => B((int)x.Id) == CHILDREN_OF_NURGLE)) return;
            MissionManager mm = PandoraSingleton<MissionManager>.Instance;
            int healedUnits = 0;
            foreach (UnitController a in new List<UnitController>(mm.GetAliveAllies(uc.unit.warbandIdx)))
            {
                if (a == null || a.unit == null || a.unit.Status == UnitStateId.OUT_OF_ACTION) continue;
                if (a != uc && Vector3.Distance(a.transform.position, uc.transform.position) > CHILDREN_RANGE) continue;
                if (a.unit.CurrentWound >= a.unit.Wound) continue;
                int before = a.unit.CurrentWound;
                a.unit.CurrentWound = before + CRand(uc.unit, "children_heal");
                int healed = a.unit.CurrentWound - before;
                if (healed > 0) { a.ComputeDirectWound(-healed, true, uc, true); healedUnits++; }
            }
            if (healedUnits > 0) Log("Children of Nurgle: " + healedUnits + " unit(s) mended");
            if (healedUnits > 0) CLog(SkN(CHILDREN_OF_NURGLE, "Children of Nurgle") + ": " + CN(uc) + "'s blessing mends " + healedUnits + (healedUnits == 1 ? " ally" : " allies") + " nearby.", uc);
        }
        catch (Exception e) { Debug.LogError("[Personae] children of nurgle: " + e); }
    }
    // ---- v51: Thanquol's Skitterleap: after a successful cast he vanishes in warp-light and reappears at the chosen point
    public const int SKITTERLEAP_SPELL = 1709;
    public const float SKITTERLEAP_ALLY_PICK = 1.5f;
    public const int SKITTERLEAP_DEST = 1736;
    // v244: spell teleport is a shared mechanic. A registered spell, cast on open ground, moves the caster there; cast on
    // an ally (the caster counts), it seizes him and a second, hidden ground-targeted step (dest) sends him. A caster
    // locked in melee can still tear himself out; allies locked in melee cannot be seized. Each spell brings its own flavour.
    public class TeleportDef
    {
        public int dest; public string fx, name, sent, self, seize, offSwitch;
        public TeleportDef(int d, string f, string n, string sentTxt, string selfTxt, string seizeTxt, string sw)
        { dest = d; fx = f; name = n; sent = sentTxt; self = selfTxt; seize = seizeTxt; offSwitch = sw; }
    }
    public static readonly Dictionary<int, TeleportDef> TELEPORTS = new Dictionary<int, TeleportDef>
    {
        { SKITTERLEAP_SPELL, new TeleportDef(SKITTERLEAP_DEST, "fx_spell_warp_overcharge_impact_02", "Skitterleap",
            "is flung through the warp", "vanishes in a crack of warp-lightning and reappears", "the warp seizes", "Skaven/thanquol/disable_skitterleap.txt") },   // Vol. 1: Thanquol
    };
    static int TeleportOf(int skill)
    {
        int b = B(skill);
        if (TELEPORTS.ContainsKey(b)) return b;
        foreach (KeyValuePair<int, TeleportDef> kv in TELEPORTS) if (kv.Value.dest == b) return kv.Key;
        return 0;
    }
    static UnitController pendingLeap; static int pendingSpell;
    // once the first cast has finished and he is back in control, open ground targeting for the hidden destination spell
    static System.Collections.IEnumerator ChooseDestination(UnitController uc)
    {
        float t = 0f;
        while (t < 15f)
        {
            int st = uc.StateMachine.GetActiveStateId();
            if (st == 11 || st == 12) break;        // MOVE / ENGAGED: control is back
            t += Time.deltaTime; yield return null;
        }
        if (pendingLeap == null || t >= 15f) { Log("Skitterleap: destination step timed out"); pendingLeap = null; yield break; }
        try
        {
            uc.SetCurrentAction((SkillId)TELEPORTS[pendingSpell].dest);
            uc.StateMachine.ChangeState(25);            // AOE_TARGETING
            Log("Skitterleap: choose a destination");
        }
        catch (Exception e) { pendingLeap = null; Debug.LogError("[Personae] skitterleap destination: " + e); }
    }
    static bool Occupied(MissionManager mm, UnitController mover, Vector3 p)
    {
        foreach (UnitController o in mm.GetAllUnits())
        {
            if (o == null || o == mover || o.unit == null || o.unit.Status == UnitStateId.OUT_OF_ACTION) continue;
            Vector3 d = o.transform.position - p; d.y = 0f;
            if (d.magnitude < 0.9f && Mathf.Abs(o.transform.position.y - p.y) < 1.9f) return true;
        }
        return false;
    }
    // the aiming sphere rests where the aim ray meets a surface (street, roof, ledge) or hangs in the air at full range:
    // drop it onto the walkable surface just beneath, and refuse points with nothing close under them
    static bool SnapGround(ref Vector3 p)
    {
        RaycastHit h;
        if (Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out h, 2.2f, LayerMaskManager.groundMask) && h.normal.y > 0.6f)
        { p = h.point; return true; }
        return false;
    }
    static void Leap(MissionManager mm, UnitController u, Vector3 to, Quaternion rot)
    {
        u.InstantMove(to, rot);
        u.SetFixed(true);
        if (u == mm.GetCurrentUnit()) u.ValidMove();
        // v272: the game's own teleport step: melee circle and walkable ground rebuilt where the unit now stands
        // (without it the circle stayed where he had been, and nobody could engage him at his new place)
        try { u.MoveAndUpdateCircleRPC(u.uid, to, rot); } catch (Exception e) { Log("leap circle: " + e.Message); }
        try { mm.SetCombatCircles(mm.GetCurrentUnit(), null); } catch { }
        u.CheckEngaged(true);
        mm.RefreshFoWTargetMoving(u);
    }
    static void Skitterleap(UnitController uc)
    {
        try
        {
            if (uc == null || uc.unit == null || !uc.currentSpellSuccess) return;
            int sp = B((int)uc.currentSpellId), spell = TeleportOf(sp);
            if (spell == 0) return;
            TeleportDef def = TELEPORTS[spell];
            if (System.IO.File.Exists(PersonaDir + "disable_spell_teleport.txt") || (def.offSwitch != null && System.IO.File.Exists(DPRoot + def.offSwitch))) { Log("spell teleport " + spell + " switched off"); return; }
            MissionManager mm = PandoraSingleton<MissionManager>.Instance;
            Vector3 target = uc.currentSpellTargetPosition;
            if (sp == def.dest)
            {
                UnitController ally = pendingLeap; pendingLeap = null;
                if (ally == null || ally.unit == null || ally.unit.Status == UnitStateId.OUT_OF_ACTION) { Log("Skitterleap: no ally waiting"); return; }
                if (!SnapGround(ref target) || !mm.IsOnNavmesh(target) || Occupied(mm, ally, target)) { Log("Skitterleap: destination blocked at " + target + ", " + ally.unit.Name + " stays put"); return; }
                Vector3 from = ally.transform.position, dir = target - from; dir.y = 0f;
                Fx(def.fx, from + Vector3.up * 0.5f);
                Leap(mm, ally, target, dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir) : ally.transform.rotation);
                Fx(def.fx, target + Vector3.up * 0.5f);
                Log("Skitterleap: " + ally.unit.Name + " sent " + Vector3.Distance(from, target).ToString("0.0") + " m");
                CLog(SkN(spell, def.name) + ": " + CN(ally) + " " + def.sent + ", " + Vector3.Distance(from, target).ToString("0") + " m.", ally);
                return;
            }
            // first cast: an ally (or Thanquol himself) on the target point is seized; the destination is chosen next
            UnitController seized = null; float best = SKITTERLEAP_ALLY_PICK;
            UnitController picked = uc.defenderCtrlr;
            if (picked != null && picked.unit != null && picked.unit.Status != UnitStateId.OUT_OF_ACTION && picked.GetWarband() == uc.GetWarband() && (picked.transform.position - target).sqrMagnitude < 0.25f) { seized = picked; best = -1f; }
            if (seized == null) foreach (UnitController a in mm.GetAliveAllies(uc.unit.warbandIdx))
            {
                if (a == null || a.unit == null || a.unit.Status == UnitStateId.OUT_OF_ACTION) continue;   // Thanquol himself counts
                Vector3 dv = a.transform.position - target; dv.y = 0f;
                if (Mathf.Abs(a.transform.position.y - target.y) < 1.9f && dv.magnitude < best) { best = dv.magnitude; seized = a; }
            }
            if (seized != null)
            {
                if (!uc.IsPlayed()) return;
                pendingLeap = seized; pendingSpell = spell;
                Fx(def.fx, seized.transform.position + Vector3.up * 0.5f);
                uc.StartCoroutine(ChooseDestination(uc));
                Log("Skitterleap: " + seized.unit.Name + " seized, choose where to send it");
                CLog(SkN(spell, def.name) + ": " + def.seize + " " + CN(seized) + ".", seized);
                return;
            }
            Vector3 src = uc.transform.position;
            if (!SnapGround(ref target) || !mm.IsOnNavmesh(target) || Occupied(mm, uc, target)) { Log("Skitterleap: target not open ground, he stays put"); return; }
            Vector3 d2 = target - src; d2.y = 0f;
            Fx(def.fx, src + Vector3.up * 0.5f);
            Leap(mm, uc, target, d2.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d2) : uc.transform.rotation);
            Fx(def.fx, target + Vector3.up * 0.5f);
            Log("spell teleport: " + uc.unit.Name + " leapt " + Vector3.Distance(src, target).ToString("0.0") + " m");
            CLog(SkN(spell, def.name) + ": " + CN(uc) + " " + def.self + " " + Vector3.Distance(src, target).ToString("0") + " m away.", uc);
        }
        catch (Exception e) { Debug.LogError("[Personae] skitterleap: " + e); }
    }
    // replaces SpellCurseData.GetRandomRatio inside SpellCurse.Enter: Skrolk's miscasts come from Nurgle (type 99 rows)
    public static SpellCurseData PickCurse(List<SpellCurseData> datas, Tyche tyche, Dictionary<SpellCurseId, int> modifiers)
    {
        try
        {
            LoreDef lore = curseCaster != null && curseCaster.unit != null ? LoreOf((int)curseCaster.currentSpellId) : null;
            if (lore != null && lore.miscastType > 0)
            {
                List<SpellCurseData> n = PandoraSingleton<DataFactory>.Instance.InitData<SpellCurseData>("fk_spell_type_id", lore.miscastType.ToString());
                if (n != null && n.Count > 0)
                {
                    SpellCurseData d = SpellCurseData.GetRandomRatio(n, tyche, null);
                    Log(lore.name + " miscast: " + (d != null ? d.Name : "none"));
                    CLog("The spell slips from " + CN(curseCaster) + "'s grasp, and " + lore.miscastLine + ".", curseCaster);
                    return d;
                }
            }
        }
        catch (Exception e) { Debug.LogError("[Personae] nurgle curse: " + e); }
        return SpellCurseData.GetRandomRatio(datas, tyche, modifiers);
    }
    // Fleshy Abundance: 10-15 wounds at the start of each of the target's turns while it lasts
    static void FleshyRegen(Unit u)
    {
        if (u.Enchantments == null) return;
        foreach (Enchantment e in u.Enchantments)
        {
            if (e == null || B((int)e.Id) != FLESHY_ENCHANT) continue;
            MissionManager mm = PandoraSingleton<MissionManager>.Instance;
            UnitController uc = mm.GetUnitController(u);
            Unit caster = e.Provider ?? u;
            int before = u.CurrentWound;
            u.CurrentWound = before + CRand(caster, "fleshy_regen");
            int healed = u.CurrentWound - before;
            if (uc != null && healed > 0) uc.ComputeDirectWound(-healed, true, mm.GetUnitController(caster), true);
            Log("fleshy abundance +" + healed);
            if (healed > 0) CLog(CN(u) + ": " + EnN(FLESHY_ENCHANT, "Fleshy Abundance") + " swells new flesh, " + healed + " wounds mended.", uc);
            return;
        }
    }
    // Fleshy Abundance at the start of a turn (the Pestilent Robes and the Plague Censer are in Mechanics.cs since v246)
    public static void SkrolkTurnStart(Unit u)
    {
        try
        {
            if (!PandoraSingleton<MissionManager>.Exists() || u == null || u.Status == UnitStateId.OUT_OF_ACTION) return;
            FleshyRegen(u);
        }
        catch (Exception ex) { Debug.LogError("[Personae] skrolk turn start failed: " + ex); }
    }
}

// v337: keeps Boneripper's breath at his grille, out in front of his head bone, facing where he faces and a little down
public class BreathFollow : MonoBehaviour
{
    Transform head, body;
    public void Init(Transform h, Transform b) { head = h; body = b; }
    void LateUpdate()
    {
        if (head == null || body == null) return;
        Vector3 f = body.forward; f.y = 0f; if (f.sqrMagnitude < 1e-4f) f = Vector3.forward; f.Normalize();
        transform.position = head.position + f * 0.34f - Vector3.up * 0.04f;
        transform.rotation = Quaternion.LookRotation((f - Vector3.up * 0.25f).normalized);
    }
}
