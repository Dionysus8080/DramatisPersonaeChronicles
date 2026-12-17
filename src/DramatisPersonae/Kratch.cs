// Kratch Gloomsight, Clan Skryre warp-jezzail marksman (a second Globadier, keyed by name "Kratch").
// - BS / Accuracy cap 25, OP cap 11
// - Patience: Steady Aim (+20% hit, +15% crit) at the start of each turn, lost the moment he moves
// - Vantage: shooting at a target 2 m or more below him gives +15% hit, +15% crit for that shot
// - Overcharged Round: 10% backfire (15-25 damage, never lethal, jammed through his next turn)
// - every jezzail shot leaves a faint green vapour trail
// - his jezzail borrows the human handgun animations (ska_dps_* -> mer_mkt_*) while it is in his hands
// - Gloomsting's model replaces mer_rifle_01; its projectile starts at the new muzzle
// - his pavise slave: a Verminkin in red rags who follows him with the pavise and a plain dagger (v74), resting the jezzail in its groove when he stands idle
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

public static partial class DramatisPersonae
{
    public const int KRATCH_JEZZAIL = 1710, KRATCH_OVERCHARGE_SKILL = 1740, KRATCH_WARPFIRE_SKILL = 1739;
    public const int KRATCH_STEADY = 1738, KRATCH_JAMMED = 1740, KRATCH_BACKFIRE = 1742, KRATCH_VANTAGE = 1743;
    public const int KRATCH_OP_CAP = 11, KRATCH_BS_ACC_CAP = 25, KRATCH_BS_CAP = 30;   // v75: BS 30, the deadliest gun in the warband
    public const float KRATCH_MUZZLE = 1.736f;   // v79: longer barrel (was 0.93)          // mesh y of the jezzail muzzle (models.py)
    public const float STEADY_MOVE = 0.35f;
    public static float VANTAGE_HEIGHT { get { return CODE["vantage_height"].lo; } }
    public const string SLAVE_NAME = "KratchPaviseSlave";
    static string KratchDir { get { return SkavenRoot + "kratch/"; } }
    static int slaveErrors;
    static bool kratchLateFailed, kratchAnimFailed, kratchSlaveFailed, kratchGearFailed;

    public static bool IsKratch(Unit u)
    {
        if (u == null || u.UnitSave == null || u.UnitSave.stats == null) return false;
        if (B((int)u.Id) == CLASS_KRATCH) return true;   // v72: his own class
        if (B((int)u.Id) != 98) return false;   // older saves: the globadier class + his name
        string o = u.UnitSave.stats.overrideName, n = u.UnitSave.stats.name;
        return (o != null && o.IndexOf("Kratch", StringComparison.OrdinalIgnoreCase) >= 0) || (n != null && n.IndexOf("Kratch", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    // ---------------------------------------------------------------- stat caps
    static void KratchMax(Unit u)
    {
        if (fMaxList == null) fMaxList = typeof(Unit).GetField("baseAttributesDataMax", BindingFlags.NonPublic | BindingFlags.Instance);
        List<UnitTypeAttributeData> src = fMaxList.GetValue(u) as List<UnitTypeAttributeData>;
        if (src == null) return;
        src = PristineMax(u, src);   // v261
        Type t = typeof(UnitTypeAttributeData);
        MethodInfo sId = t.GetProperty("Id").GetSetMethod(true), sType = t.GetProperty("UnitTypeId").GetSetMethod(true),
                   sAttr = t.GetProperty("AttributeId").GetSetMethod(true), sMax = t.GetProperty("Max").GetSetMethod(true);
        List<UnitTypeAttributeData> dst = new List<UnitTypeAttributeData>(src.Count);
        foreach (UnitTypeAttributeData d in src)
        {
            UnitTypeAttributeData c = new UnitTypeAttributeData();
            sId.Invoke(c, new object[] { d.Id }); sType.Invoke(c, new object[] { d.UnitTypeId }); sAttr.Invoke(c, new object[] { d.AttributeId });
            bool up = d.AttributeId == AttributeId.BALLISTIC_SKILL_MAX || d.AttributeId == AttributeId.ACCURACY_MAX;
            int cap = d.AttributeId == AttributeId.BALLISTIC_SKILL_MAX ? KRATCH_BS_CAP : KRATCH_BS_ACC_CAP;
            sMax.Invoke(c, new object[] { up ? TCap(Math.Max(d.Max, cap), d.Max, u) : d.Max });   // v99: tier
            dst.Add(c);
        }
        fMaxList.SetValue(u, dst); ProfileTypeMax(u, dst); MaxBuilt(u, dst);
        Log("Kratch ballistic skill cap " + KRATCH_BS_CAP + ", accuracy cap " + KRATCH_BS_ACC_CAP + " applied");
    }

    // ---------------------------------------------------------------- Patience (Steady Aim)
    static readonly Dictionary<Unit, Vector3> steadyFrom = new Dictionary<Unit, Vector3>();
    public static void KratchTurnStart(Unit u)
    {
        if (!PandoraSingleton<MissionManager>.Exists() || u == null || u.Status == UnitStateId.OUT_OF_ACTION || !IsKratch(u)) return;
        UnitController uc = PandoraSingleton<MissionManager>.Instance.GetUnitController(u);
        if (uc == null) return;
        try { KratchStepBack(uc); } catch (Exception e) { Log("Kratch AI step back failed: " + e.Message); }   // v400: before Steady Aim takes his spot
        RemoveTiers(u, KRATCH_STEADY);
        u.AddEnchantment((EnchantmentId)TE(KRATCH_STEADY, u), u, false);
        steadyFrom[u] = uc.transform.position;
        Log("Kratch: steady aim");
        CLog(CN(u) + " settles behind the pavise: " + EnN(KRATCH_STEADY, "Steady Aim") + ".", uc);
    }
    static void SteadyCheck(UnitController uc)
    {
        Vector3 from;
        if (!steadyFrom.TryGetValue(uc.unit, out from)) return;
        Vector3 d = uc.transform.position - from; d.y *= 0.5f;
        if (d.magnitude < STEADY_MOVE) return;
        steadyFrom.Remove(uc.unit);
        RemoveTiers(uc.unit, KRATCH_STEADY);
        uc.unit.UpdateAttributes();
        Log("Kratch moved: steady aim lost");
        CLog(CN(uc) + " leaves his post and loses his " + EnN(KRATCH_STEADY, "Steady Aim") + ".", uc);
    }

    // ---------------------------------------------------------------- start of every action he takes
    public static void KratchActivate(ActionStatus action, UnitController owner)
    {
        if (owner == null || owner.unit == null || !IsKratch(owner.unit) || action == null || action.skillData == null) return;
        Unit u = owner.unit;
        UnitController target = owner.defenderCtrlr;
        Item w = u.Items[(int)u.ActiveWeaponSlot];
        bool jezzail = w != null && B((int)w.Id) == KRATCH_JEZZAIL;
        bool rangedShot = target != null && action.skillData.TargetEnemy && w != null && w.TypeData != null && w.TypeData.IsRange
                          && action.ActionId != UnitActionId.RELOAD;
        if (!rangedShot) return;
        // Vantage: from high ground
        float drop = owner.transform.position.y - target.transform.position.y;
        RemoveTiers(u, KRATCH_VANTAGE);
        if (drop >= VANTAGE_HEIGHT) { u.AddEnchantment((EnchantmentId)TE(KRATCH_VANTAGE, u), u, false); Log("Kratch: vantage (" + drop.ToString("0.0") + " m above)"); CLog(CN(owner) + " shoots down from on high: " + EnN(KRATCH_VANTAGE, "Vantage") + ".", owner); }
        else u.UpdateAttributes();
        // v246: counted rounds and the Overcharged backfire are in Mechanics.cs (AMMO), for any shooter of the weapon
    }

    static Material vapourMat;
    static IEnumerator VapourTrail(UnitController owner, UnitController target)
    {
        yield return new WaitForSeconds(0.9f);
        if (owner == null || target == null) yield break;
        ItemController ic = owner.Equipments[(int)owner.unit.ActiveWeaponSlot];
        Vector3 a = ic != null && ic.projectileStartPoint != null ? ic.projectileStartPoint.position : owner.transform.position + Vector3.up * 1.2f;
        Vector3 b = target.transform.position + Vector3.up * 1.1f;
        if (vapourMat == null)
        {
            Shader sh = Shader.Find("Particles/Additive") ?? Shader.Find("Sprites/Default");
            vapourMat = new Material(sh); vapourMat.name = "kratch_vapour";
        }
        GameObject go = new GameObject("kratch_vapour_trail");
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.material = vapourMat; lr.SetVertexCount(12); lr.useWorldSpace = true;
        Vector3[] pts = new Vector3[12];
        System.Random r = new System.Random();
        for (int i = 0; i < 12; i++) pts[i] = Vector3.Lerp(a, b, i / 11f);
        float t0 = Time.time, life = 2.6f;
        while (Time.time - t0 < life)
        {
            float k = (Time.time - t0) / life;
            for (int i = 1; i < 11; i++) pts[i] += new Vector3((float)r.NextDouble() - 0.5f, (float)r.NextDouble() * 0.6f, (float)r.NextDouble() - 0.5f) * 0.004f;   // the vapour drifts and rises
            for (int i = 0; i < 12; i++) lr.SetPosition(i, pts[i]);
            Color c = new Color(0.35f, 1f, 0.25f, 0.55f * (1 - k));
            lr.SetColors(c, c * 0.6f);
            lr.SetWidth(0.03f + 0.12f * k, 0.03f + 0.12f * k);
            yield return null;
        }
        UnityEngine.Object.Destroy(go);
    }

    static IEnumerator Backfire(UnitController owner)
    {
        yield return new WaitForSeconds(1.2f);
        if (owner == null || owner.unit == null || owner.unit.Status == UnitStateId.OUT_OF_ACTION) yield break;
        MissionManager mm = PandoraSingleton<MissionManager>.Instance;
        int dmg = Math.Min(mm.NetworkTyche.Rand(CODE["backfire_dmg"].lo, CODE["backfire_dmg"].hi + 1), owner.unit.CurrentWound - 1);
        ItemController ic = owner.Equipments[(int)owner.unit.ActiveWeaponSlot];
        Vector3 at = ic != null && ic.projectileStartPoint != null ? ic.projectileStartPoint.position : owner.transform.position + Vector3.up;
        Fx("fx_skill_warp_glob_impact_01", at);
        if (dmg > 0) owner.ComputeDirectWound(dmg, true, owner, false);
        owner.unit.AddEnchantment((EnchantmentId)TE(KRATCH_JAMMED, owner.unit), owner.unit, false);
        owner.unit.AddEnchantment((EnchantmentId)TE(KRATCH_BACKFIRE, owner.unit), owner.unit, false);
        Log("Kratch: overcharged round backfired for " + dmg + ", jezzail jammed");
        CLog(SkN(1740, "Overcharged Round") + " backfires in " + CN(owner) + "'s face" + (dmg > 0 ? " for " + dmg + " damage" : "") + ". " + EnN(KRATCH_JAMMED, "Jezzail Fouled") + ".", owner);
    }

    // ---------------------------------------------------------------- per-frame (battle and hideout)
    static readonly Dictionary<int, int> kratchFrame = new Dictionary<int, int>();
    public static void KratchLateUpdate(UnitController uc)
    {
        BoomTick();   // v119
        if (uc == null || uc.unit == null || !IsKratch(uc.unit)) return;
        if (uc.unit.Status != UnitStateId.OUT_OF_ACTION) SteadyCheck(uc);
        KratchEveryFrame(uc, true);
    }
    public static void KratchMenuLateUpdate(UnitMenuController umc)
    {
        if (umc == null || umc.unit == null || umc is UnitController || !IsKratch(umc.unit)) return;
        KratchEveryFrame(umc, false);
    }
    static void KratchEveryFrame(UnitMenuController k, bool battle)
    {
        int id = k.GetInstanceID(), f;
        if (kratchFrame.TryGetValue(id, out f) && f == Time.frameCount) return;
        kratchFrame[id] = Time.frameCount;
        if (battle) { try { SkirtCheck(k); } catch (Exception e) { Debug.LogError("[Personae] kratch skirt: " + e); } }   // v139
        if (!kratchAnimFailed) { try { RifleAnims(k); } catch (Exception e) { kratchAnimFailed = true; Debug.LogError("[Personae] kratch rifle anims failed: " + e); } }
        if (battle) { try { BodyKick(k); } catch (Exception e) { Debug.LogError("[Personae] kratch kick: " + e); } }   // v225
        if (!kratchGripFailed) { try { GripJezzail(k); } catch (Exception e) { kratchGripFailed = true; Debug.LogError("[Personae] kratch grip failed: " + e); } }
        if (!kratchSlaveFailed) { try { SlaveUpdate(k, battle); } catch (Exception e) { if (++slaveErrors >= 5) kratchSlaveFailed = true; Debug.LogError("[Personae] pavise slave failed (" + slaveErrors + "/5): " + e); } }
        bool posed = false;
        if (!kratchGripFailed && !kratchSlaveFailed) { try { posed = KratchPose(k); } catch (Exception e) { kposeFailed = true; Debug.LogError("[Personae] kratch pose failed: " + e); } }
        try { if (posed) KPoseMark(k); else { KPoseRelease(k); KHumanHeadFix(k); } } catch (Exception e) { Debug.LogError("[Personae] kratch pose release: " + e); }
        if (!posed && !kratchGripFailed && !kratchSlaveFailed) { try { RestGun(k); } catch (Exception e) { kratchGripFailed = true; Debug.LogError("[Personae] kratch rest failed: " + e); } }
        if (!posed && battle) { try { GunKickFree(k); } catch (Exception e) { Debug.LogError("[Personae] kratch gun kick: " + e); } }   // v225
        if (!roundFailed) { try { SeatRound(k); } catch (Exception e) { roundFailed = true; Debug.LogError("[Personae] kratch round failed: " + e); } }
        if (battle && !kraClothOff.Contains(id)) { try { KratchClothOff(k); } catch (Exception e) { Debug.LogError("[Personae] kratch cloth off: " + e); } kraClothOff.Add(id); }
    }

    // v131: his stance moves his bones after the cloth has simulated, so his loin cloth flapped and tore away at idle:
    // in battle his cloth follows his skinning only (as his replaced parts already do)
    static readonly HashSet<int> kraClothOff = new HashSet<int>();
    static void KratchClothOff(UnitMenuController k)
    {
        if (HasFile(KratchDir + "keep_cloth.txt")) return;
        var names = new List<string>();
        foreach (Cloth c in k.GetComponentsInChildren<Cloth>(true)) { if (c == null) continue; names.Add(c.gameObject.name); UnityEngine.Object.DestroyImmediate(c); }
        Log("kratch: cloth off in battle on " + names.Count + " part(s)" + (names.Count > 0 ? " [" + string.Join(", ", names.ToArray()) + "]" : ""));
    }

    // v120: the loaded warpstone ball sits rammed down the bore, glowing from inside the muzzle, not perched in its mouth
    static bool roundFailed; static int roundLogs;
    const float ROUND_SEAT = -0.10f;   // along the bore from the shot point (itself 4.6 cm inside the muzzle)
    // v121: the warplock ball is pistol-sized; grow it to fill the jezzail's bore (radius 0.0215 raw x 2.545 at the muzzle)
    const float JEZ_BORE = 0.0547f;
    static readonly HashSet<int> roundsFitted = new HashSet<int>();
    static void FitRound(ItemController ic, Transform c)
    {
        int id = c.GetInstanceID();
        if (roundsFitted.Contains(id)) return;
        Renderer r = c.GetComponentInChildren<MeshRenderer>();   // the ball itself, not its glow or trail
        if (r == null) r = c.GetComponentInChildren<Renderer>();
        if (r == null) return;
        roundsFitted.Add(id);
        float have = Mathf.Max(r.bounds.extents.x, r.bounds.extents.y, r.bounds.extents.z);
        Vector3 a = GunPoint(ic, new Vector3(0f, 1.6f, JEZ_BZ)), b = GunPoint(ic, new Vector3(0f, 1.6f, JEZ_BZ + JEZ_BORE));
        float bore = (b - a).magnitude;
        if (have < 1e-4f || bore < 1e-4f) return;
        float k = Mathf.Clamp(bore * 0.88f / have, 0.5f, 6f);   // a snug ball, a hair under the bore
        c.localScale = c.localScale * k;
        if (roundLogs++ < 6) Log("kratch: warpstone round " + (have * 2f).ToString("0.000") + " m -> " + (have * 2f * k).ToString("0.000") + " m (bore " + (bore * 2f).ToString("0.000") + " m)");
    }
    static void SeatRound(UnitMenuController k)
    {
        if (k.Equipments == null) return;
        foreach (ItemController ic in k.Equipments)
        {
            if (ic == null || ic.Item == null || ic.projectileStartPoint == null || B((int)ic.Item.Id) != KRATCH_JEZZAIL) continue;
            Transform sp = ic.projectileStartPoint;
            for (int i = 0; i < sp.childCount; i++)
            {
                Transform c = sp.GetChild(i);
                if (c.GetComponent<Projectile>() == null) continue;
                FitRound(ic, c);
                Vector3 want = new Vector3(0f, 0f, ROUND_SEAT);
                if ((c.localPosition - want).sqrMagnitude > 1e-6f)
                {
                    c.localPosition = want;
                    if (roundLogs++ < 3) Log("kratch: warpstone round seated down the bore (" + c.name + ")");
                }
            }
        }
    }

    // v74: the human rifle clips move the weapon bone where a man's hands would be, so on a skaven the jezzail floated
    // above his shoulder while his paws hung empty at his belly. After the animation each frame the gun is put back in
    // his paws: its grip in the right palm, its barrel laid towards the left palm (kept as animated if the paws are
    // too close or too far apart to be holding it).
    static bool kratchGripFailed;
    const float GRIP_MIN = 0.12f, GRIP_MAX = 0.95f;
    // v75: the jezzail's item bone is rig_weaponL (the DB's rifle bone), not rig_weaponR: v74 checked the wrong bone
    // and never touched the gun. Unsheathed = parented to either hand's weapon bone; sheathed = on the spine.
    static int gripLogs;
    static bool InHandBone(UnitMenuController k, Item w, Transform t)
    {
        Transform b;
        bool ok = (k.BonesTr.TryGetValue(w.BoneId, out b) && t.parent == b)
               || (k.BonesTr.TryGetValue(BoneId.RIG_WEAPONL, out b) && t.parent == b)
               || (k.BonesTr.TryGetValue(BoneId.RIG_WEAPONR, out b) && t.parent == b);
        if (gripLogs < 6) { gripLogs++; Log("jezzail grip: parent " + (t.parent != null ? t.parent.name : "none") + ", item bone " + w.BoneId + (ok ? " -> in paws" : " -> left alone")); }
        return ok;
    }
    static bool RifleClip(UnitMenuController k)
    {
        Animator an = k.animator; if (an == null) return false;
        AnimatorClipInfo[] ci = an.GetCurrentAnimatorClipInfo(0);
        float bw = 0f; bool rifle = false;
        foreach (AnimatorClipInfo c in ci) if (c.clip != null && c.weight > bw) { bw = c.weight; rifle = c.clip.name.StartsWith("mer_mkt_"); }
        return rifle;
    }
    static void GripJezzail(UnitMenuController k)
    {
        if (HasFile(KratchDir + "disable_grip.txt") || k.BonesTr == null || k.Equipments == null || k.unit == null) return;
        int slot = (int)k.unit.ActiveWeaponSlot;
        if (slot < 0 || slot >= k.Equipments.Count) return;
        ItemController ic = k.Equipments[slot];
        Item w = k.unit.Items[slot];
        if (ic == null || w == null || B((int)w.Id) != KRATCH_JEZZAIL) return;
        Transform pr, pl;
        if (!k.BonesTr.TryGetValue(BoneId.RIG_RARMPALM, out pr) || !k.BonesTr.TryGetValue(BoneId.RIG_LARMPALM, out pl)) return;
        Transform t = ic.transform;
        bool inHand = InHandBone(k, w, t);
        MuzzleGlow(ic, inHand);
        if (!inHand) return;                 // sheathed or being swapped: leave it to the game
        t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity;   // as the game unsheathes it, then correct
        Vector3 dir = t.TransformDirection(Vector3.left);  // the barrel runs along the item's -x
        Vector3 toL = pl.position - pr.position; float d = toL.magnitude;
        if (RifleClip(k))
        {
            if (d > GRIP_MIN && d < GRIP_MAX) t.rotation = Quaternion.FromToRotation(dir, toL / d) * t.rotation;
        }
        else
        {
            // v76: skaven idle/walk: the paws are not posed for a rifle, so aiming at the left paw stabbed the gun into
            // the ground and the slave. Carry it pointing ahead and a little down, a touch across the body.
            Vector3 f = Flat(k.transform.forward).normalized, rt = Flat(k.transform.right).normalized;
            Vector3 want = (f * 0.94f - rt * 0.12f + Vector3.down * 0.16f).normalized;
            t.rotation = Quaternion.FromToRotation(dir, want) * t.rotation;
        }
        RollUpright(ic, t);
        t.position += pr.position - t.position;
    }
    // v85: aligning only the barrel left the gun at whatever roll the paw had (it lay on its side, scope out sideways):
    // turn it about the barrel so the scope and the coil sit on top. Mesh space: barrel +y, up -z (jezzail.py).
    static readonly Vector3 EYE_TIP = new Vector3(-0.109f, -0.1603f, -0.1381f);   // v86: his telescope-eye tip, rig_head local (parts.py goggles)
    static readonly Vector3 EYEPIECE = new Vector3(0f, 0.19f, -0.157f);           // jezzail mesh: rear of the scope's eyecup (v96: short level scope, forward)
    const float EYE_GAP = 0.05f;   // v93: the eyecup sits a hand's breadth ahead of the goggle, peeking, not glued to it
    const float JEZ_BZ = -0.015f;                                                 // jezzail mesh: barrel axis z
    static readonly Vector3 MUZZLE_IN = new Vector3(0f, 1.62f, -0.015f), MUZZLE_OUT = new Vector3(0f, 1.75f, -0.015f);
    // a point of the jezzail mesh in the world (world = bone * bindpose * mesh); zero if the mesh frame is unknown
    static Vector3 GunPoint(ItemController ic, Vector3 meshPt)
    {
        SkinnedMeshRenderer r = ic.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (r == null || r.sharedMesh == null) return Vector3.zero;
        Transform b = r.bones != null && r.bones.Length > 0 && r.bones[0] != null ? r.bones[0] : r.transform;
        Matrix4x4 bp = r.sharedMesh.bindposes != null && r.sharedMesh.bindposes.Length > 0 ? r.sharedMesh.bindposes[0] : Matrix4x4.identity;
        return b.TransformPoint(bp.MultiplyPoint3x4(meshPt));
    }
    // v86: the warpstone charge glows in the breech: a green light down the bore and a few wisps at the muzzle
    static readonly Dictionary<int, Light> muzzleLights = new Dictionary<int, Light>();
    static bool muzzleFailed;
    static void MuzzleGlow(ItemController ic, bool on)
    {
        if (muzzleFailed || HasFile(KratchDir + "disable_muzzle_glow.txt")) return;
        try
        {
            Light l;
            if (!muzzleLights.TryGetValue(ic.GetInstanceID(), out l) || l == null)
            {
                Vector3 pin = GunPoint(ic, MUZZLE_IN), pout = GunPoint(ic, MUZZLE_OUT);
                if (pin == Vector3.zero) return;
                GameObject go = new GameObject("kratch_muzzle_glow");
                go.transform.SetParent(ic.transform, true); go.transform.position = pin;
                l = go.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(0.35f, 1f, 0.25f); l.range = 0.55f; l.intensity = 2.2f; l.shadows = LightShadows.None;
                muzzleLights[ic.GetInstanceID()] = l;
                GameObject wisp = new GameObject("kratch_muzzle_wisp");
                wisp.transform.SetParent(ic.transform, true); wisp.transform.position = pout;
                try
                {
                    AddMotes(wisp, null);
                    ParticleSystem ps = wisp.GetComponent<ParticleSystem>();
                    if (ps != null) { ps.emissionRate = 5f; ps.startSize = 0.035f; ps.startSpeed = 0.05f; ps.startLifetime = 1.2f; ps.maxParticles = 12; }
                }
                catch (Exception e) { Log("muzzle wisps skipped: " + e.Message); }
                Log("muzzle glow lit");
            }
            if (l.enabled != on) l.enabled = on;
            Transform w = l.transform.parent != null ? l.transform.parent.Find("kratch_muzzle_wisp") : null;
            if (w != null && w.gameObject.activeSelf != on) w.gameObject.SetActive(on);
        }
        catch (Exception e) { muzzleFailed = true; Log("muzzle glow failed: " + e.Message); }
    }
    static int rollLogs;
    static void RollUpright(ItemController ic, Transform t)
    {
        SkinnedMeshRenderer r = ic.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (r == null || r.sharedMesh == null) return;
        Transform b = r.bones != null && r.bones.Length > 0 && r.bones[0] != null ? r.bones[0] : r.transform;
        Matrix4x4 bp = r.sharedMesh.bindposes != null && r.sharedMesh.bindposes.Length > 0 ? r.sharedMesh.bindposes[0] : Matrix4x4.identity;   // world = bone * bindpose * mesh
        Vector3 a = b.TransformDirection(bp.MultiplyVector(Vector3.up)).normalized;
        Vector3 u = b.TransformDirection(bp.MultiplyVector(Vector3.back));
        float agree = Vector3.Dot(a, t.TransformDirection(Vector3.left).normalized);
        if (rollLogs < 3) { rollLogs++; Log("jezzail roll: mesh barrel vs item -x " + agree.ToString("0.00") + " (bone " + b.name + ")"); }
        if (agree < 0.9f) return;   // the mesh frame is not what we think: leave the roll alone
        Vector3 cu = u - a * Vector3.Dot(u, a), wu = Vector3.up - a * Vector3.Dot(Vector3.up, a);
        if (cu.sqrMagnitude < 1e-6f || wu.sqrMagnitude < 1e-4f) return;
        float ang = Mathf.Atan2(Vector3.Dot(Vector3.Cross(cu, wu), a), Vector3.Dot(cu, wu)) * Mathf.Rad2Deg;
        t.rotation = Quaternion.AngleAxis(ang, a) * t.rotation;
    }

    // ---------------------------------------------------------------- v74: resting the jezzail in the pavise groove
    static readonly Vector3 PAVISE_REST = new Vector3(0f, 1.1110f, 0f);   // v118: +4 mm: the barrel lies on the saddle, not in it   // v117: pavise 88%: groove at the height of his taller stance, board on the ground   // v85: pavise 65% (kneeling slave): the gun rests nearer level   // v81: wider groove, fatter barrel   // barrel axis in the groove, pavise-local
    const float REST_DIST = 1.40f;   // v79: the longer barrel reaches further (was 0.62): room for the slave between
    const float RELOAD_PITCH = 38f;   // v79: muzzle up this much while reloading on the pavise                                       // grip to groove along the barrel (muzzle 0.93)
    static int restLogs;
    static float Smooth(float x) { return x * x * (3f - 2f * x); }
    static bool KratchIdle(UnitMenuController k, Slave s)
    {
        Vector3 p = k.transform.position;
        float v = 0f;
        if (s.kLastSet && Time.deltaTime > 1e-4f) { Vector3 d = p - s.kLast; d.y = 0f; v = d.magnitude / Time.deltaTime; }
        s.kLast = p; s.kLastSet = true;
        s.still = v < 0.05f ? s.still + Time.deltaTime : 0f;
        if (s.still < 0.25f || k.unit == null) return false;
        Item w = k.unit.Items[(int)k.unit.ActiveWeaponSlot];
        if (w == null || B((int)w.Id) != KRATCH_JEZZAIL) return false;
        Animator an = k.animator; if (an == null) return false;
        AnimatorClipInfo[] ci = an.GetCurrentAnimatorClipInfo(0);
        string best = ""; float bw = 0f;
        foreach (AnimatorClipInfo c in ci) if (c.clip != null && c.weight > bw) { bw = c.weight; best = c.clip.name; }
        if (best != s.lastClip) { s.lastClip = best; if (restLogs++ < 40) Log("kratch clip " + best); }
        string n = best.ToLowerInvariant();
        // v78: also while aiming and firing: that is what the pavise is for. Not while reloading (the gun comes back to
        // him) or in melee.
        s.shooting = n.Contains("aiming") || n.Contains("range");
        s.reloading = n.Contains("reload");   // v79: reloading keeps the rest too, butt tipped down (see RestGun)
        return (n.Contains("idle") && !n.Contains("cqc")) || s.shooting || s.reloading;
    }
    // where the pavise must stand so its groove sits REST_DIST ahead of his right paw, a little above it
    static bool RestPavise(UnitMenuController k, Slave s)
    {
        Transform pr;
        if (k.BonesTr == null || !k.BonesTr.TryGetValue(BoneId.RIG_RARMPALM, out pr) || s.pavise == null) return false;
        Vector3 fk = Flat(k.transform.forward).normalized;
        Vector3 notch = pr.position + fk * REST_DIST; notch.y = pr.position.y + 0.03f;
        Transform hd;
        if (k.BonesTr.TryGetValue(BoneId.RIG_HEAD, out hd) && hd != null)
        {
            // v86: the gun is laid level from his telescope eye: eyepiece at the eye, groove REST_DIST ahead of the grip
            Vector3 T = (PoseOn() ? k.transform.TransformPoint(KP_EYE_MODEL) : hd.TransformPoint(EYE_TIP)) + fk * EYE_GAP;   // v96: where his stance puts the eye
            Vector3 O = T - fk * EYEPIECE.y + Vector3.up * EYEPIECE.z;        // gun origin (mesh up is -z)
            notch = O + fk * REST_DIST - Vector3.up * JEZ_BZ;
        }
        Quaternion rot = Quaternion.LookRotation(fk) * Quaternion.Euler(PAVISE_LEAN, 0f, 0f);
        Vector3 bottom = notch - rot * PAVISE_REST;
        float gy = k.transform.position.y;
        bottom.y = Mathf.Clamp(bottom.y, gy - 0.15f, gy + 0.04f);   // v117: never hangs in the air
        s.restPavise = bottom;
        return true;
    }
    static void RestGun(UnitMenuController k)
    {
        Slave s;
        if (!slaves.TryGetValue(k, out s) || s.rest <= 0.001f || s.pavise == null || s.go == null || !s.go.activeSelf) return;
        if (HasFile(KratchDir + "disable_grip.txt") || k.BonesTr == null || k.Equipments == null || k.unit == null) return;
        int slot = (int)k.unit.ActiveWeaponSlot;
        if (slot < 0 || slot >= k.Equipments.Count) return;
        ItemController ic = k.Equipments[slot]; Item w = k.unit.Items[slot];
        if (ic == null || w == null || B((int)w.Id) != KRATCH_JEZZAIL) return;
        Transform pr;
        if (!k.BonesTr.TryGetValue(BoneId.RIG_RARMPALM, out pr)) return;
        Transform t = ic.transform; if (!InHandBone(k, w, t)) return;
        Vector3 to = s.pavise.TransformPoint(PAVISE_REST) - pr.position; float d = to.magnitude;
        if (d < REST_DIST * 0.5f || d > REST_DIST * 1.6f) return;   // v85: was 0.25-0.95 m, from the short gun: the long one never rested
        Vector3 dir = t.TransformDirection(Vector3.left);
        Quaternion r0 = t.rotation; Vector3 p0 = t.position;
        Transform hd;
        if (!HasFile(KratchDir + "disable_eye_rest.txt") && k.BonesTr.TryGetValue(BoneId.RIG_HEAD, out hd) && hd != null)
        {
            // v86: eyepiece at his telescope eye, barrel lying in the groove (the paws follow as they can)
            Vector3 T = hd.TransformPoint(EYE_TIP) + Flat(k.transform.forward).normalized * EYE_GAP, N = s.pavise.TransformPoint(PAVISE_REST);
            Vector3 A = T + Vector3.up * (EYEPIECE.z - JEZ_BZ);                  // the barrel axis under the eyepiece
            Vector3 aim = (N - A).normalized;
            t.rotation = Quaternion.FromToRotation(dir, aim) * t.rotation;
            RollUpright(ic, t);
            Vector3 ep = GunPoint(ic, EYEPIECE);
            if (ep != Vector3.zero) t.position += T - ep; else t.position += pr.position - t.position;
        }
        else
        {
            t.rotation = Quaternion.FromToRotation(dir, to / d) * t.rotation;
            RollUpright(ic, t);
            t.position += pr.position - t.position;
        }
        float rw = Smooth(s.rest);
        t.rotation = Quaternion.Slerp(r0, t.rotation, rw); t.position = Vector3.Lerp(p0, t.position, rw);
        if (s.tilt > 0.001f)
        {
            // v79 reloading: the barrel stays in the groove and the gun pivots there: muzzle up, butt down to the ground
            // by his feet, where a skaven rams the charge home
            Vector3 notch = s.pavise.TransformPoint(PAVISE_REST);
            Vector3 flat = Flat(to).normalized;
            Vector3 up = (flat * Mathf.Cos(RELOAD_PITCH * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(RELOAD_PITCH * Mathf.Deg2Rad)).normalized;
            float tw = Smooth(s.tilt);
            Vector3 cur = t.TransformDirection(Vector3.left);
            Vector3 want = Vector3.Slerp(cur, up, tw);
            t.rotation = Quaternion.FromToRotation(cur, want) * t.rotation;
            RollUpright(ic, t);
            Vector3 grip = notch - want * REST_DIST;
            t.position = Vector3.Lerp(pr.position, grip, tw);
        }
    }

    public static void KratchBodyDone(UnitMenuController umc)
    {
        // the animator is rebound after the body loads: drop the cached override so it is applied afresh
        if (umc != null) animState.Remove(umc.GetInstanceID());
        if (umc != null) { try { KPoseBeforeRebind(umc); } catch (Exception e) { kposeFailed = true; Debug.LogError("[Personae] kratch pose fold failed: " + e); } }
        if (umc != null && !kratchLookFailed) DressKratch(umc);
    }

    // ---------------------------------------------------------------- v71: his own look
    // Like Skrolk's part swap: every part with a kratch/kratch_part.<part>.skm (SNKM) gets that geometry on a copy of
    // its own mesh; kratch_part.<part>.mats names a material per submesh ("=" keeps the part's own material,
    // "kratch_gear!" the shared glowing gear atlas, any other stem a plain material from <stem>_diff/_norm/_spec.png);
    // parts named in kratch_hide.txt get an empty mesh (the poison-wind belt of globes).
    static bool kratchLookFailed, firstKratchLook = true;
    static string[] kraHide = new string[0];
    static readonly Dictionary<string, Mesh> kraPart = new Dictionary<string, Mesh>();
    static readonly Dictionary<string, Mesh> kraEmpty = new Dictionary<string, Mesh>();
    static readonly Dictionary<string, Material> kraOwn = new Dictionary<string, Material>();
    static readonly Dictionary<string, Material> kraStemMat = new Dictionary<string, Material>();
    static Material KraStemMat(Material baseMat, string stem)
    {
        if (baseMat == null) return null;
        if (stem == "kratch_gear!") return GearMat(baseMat);
        Material c;
        if (kraStemMat.TryGetValue(stem, out c) && c != null) return c;
        string st = stem.TrimEnd('!');
        c = new Material(baseMat); c.name = "kratch_" + st;
        Texture2D d = KraTex(st + "_diff.png", false), nm = KraTex(st + "_norm.png", true), sp = KraTex(st + "_spec.png", false);
        if (d != null) c.SetTexture("_MainTex", d);
        if (nm != null && c.HasProperty("_BumpMap")) c.SetTexture("_BumpMap", nm);
        if (sp != null && c.HasProperty("_SpecTex")) c.SetTexture("_SpecTex", sp);
        if (c.HasProperty("_Color")) c.SetColor("_Color", Color.white);
        string sn = c.shader != null ? c.shader.name : "";
        if (sn.Contains("Emissive")) { Shader plain = Shader.Find(sn.Replace("Emissive ", "")); if (plain != null) c.shader = plain; }
        if (c.HasProperty("_Illum")) c.SetTexture("_Illum", Black());
        if (c.HasProperty("_GlowStrength")) c.SetFloat("_GlowStrength", 0f);
        kraStemMat[stem] = c; return c;
    }
    // v75: replaced parts may skin to bones their host renderer lacks (the bare head's jaw, so his mouth moves again).
    // kratch_part.<part>.xbones: one line per extra bone: <bone path hash> <16 bindpose floats, row-major>.
    // The bone is found by Unity's bone-name hash: CRC32 of its transform path (every suffix of the path is tried).
    static readonly Dictionary<string, uint[]> kraXHash = new Dictionary<string, uint[]>();
    static uint[] XBoneHashes(string pb, out Matrix4x4[] bps)
    {
        bps = null;
        // v79: off. The jaw is not on the in-game rig and the extra bone hid his whole body and head; a stale v75-v78
        // .xbones file left in an install must not bring it back
        if (bps == null) return null;
        string f = KratchDir + "kratch_part." + pb + ".xbones";
        if (!HasFile(f)) return null;
        string[] ls = System.IO.File.ReadAllText(f).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        uint[] hs = new uint[ls.Length]; bps = new Matrix4x4[ls.Length];
        for (int i = 0; i < ls.Length; i++)
        {
            string[] p = ls[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            hs[i] = uint.Parse(p[0]); Matrix4x4 mm = new Matrix4x4();
            for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) mm[r, c] = float.Parse(p[1 + r * 4 + c], System.Globalization.CultureInfo.InvariantCulture);
            bps[i] = mm;
        }
        return hs;
    }
    static void ExtraBindposes(Mesh m, Mesh host, string pb)
    {
        Matrix4x4[] x; uint[] hs = XBoneHashes(pb, out x);
        if (hs == null) return;
        Matrix4x4[] b0 = host.bindposes, b = new Matrix4x4[b0.Length + x.Length];
        for (int i = 0; i < b0.Length; i++) b[i] = b0[i];
        for (int i = 0; i < x.Length; i++) b[b0.Length + i] = x[i];
        m.bindposes = b;
    }
    static uint Crc32(string s)
    {
        uint c = 0xFFFFFFFFu;
        foreach (byte by in System.Text.Encoding.UTF8.GetBytes(s))
        {
            c ^= by;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? (c >> 1) ^ 0xEDB88320u : c >> 1;
        }
        return ~c;
    }
    static Transform FindByHash(Transform root, uint h)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            string path = t.name;
            for (Transform a = t.parent; ; a = a.parent)
            {
                if (Crc32(path) == h) return t;
                if (a == null || a == root.parent) break;
                path = a.name + "/" + path;
            }
        }
        return null;
    }
    static void ExtraBones(SkinnedMeshRenderer s, UnitMenuController umc, string pb, Mesh m)
    {
        Matrix4x4[] x; uint[] hs = XBoneHashes(pb, out x);
        if (hs == null || s.bones == null) return;
        int need = m.bindposes.Length;
        if (s.bones.Length >= need) return;
        Transform[] b0 = s.bones; Transform[] b = new Transform[need];
        for (int i = 0; i < b0.Length; i++) b[i] = b0[i];
        Transform head; umc.BonesTr.TryGetValue(BoneId.RIG_HEAD, out head);
        for (int i = 0; i < hs.Length && b0.Length + i < need; i++)
        {
            Transform t = FindByHash(umc.transform, hs[i]);
            if (t == null && head != null) foreach (Transform c in head.GetComponentsInChildren<Transform>(true)) if (c.name.ToLowerInvariant().Contains("jaw")) { t = c; break; }
            if (t == null) t = head != null ? head : b0[0];
            b[b0.Length + i] = t;
            Log("kratch part " + pb + ": extra bone " + hs[i] + " -> " + t.name);
        }
        s.bones = b;
    }
    // v111: each renderer's own game mesh, from before Kratch's parts went on (put back while the rig is de-optimized)
    static readonly Dictionary<int, Mesh> kraOrigMesh = new Dictionary<int, Mesh>();
    static void RememberOrig(SkinnedMeshRenderer s)
    {
        int id = s.GetInstanceID();
        if (s.sharedMesh != null && !s.sharedMesh.name.StartsWith("kratch_") && !kraOrigMesh.ContainsKey(id)) kraOrigMesh[id] = s.sharedMesh;
    }
    // v138: the tattered skirt hanging from his body armour is skinned to his thighs; the human marksman clips spread
    // his legs wide and pulled it out flat and stretched. Most of its thigh weight goes to the pelvis: it hangs.
    // v139: an optimized rig gives its renderers no bones to read names from (v138 found none in the hideout): the
    // skirt is reweighted once his rig is posable, from the renderer's real bones then
    static readonly HashSet<Mesh> skirtDone = new HashSet<Mesh>();
    static float skirtNext;
    static void SkirtCheck(UnitMenuController k)
    {
        if (Time.time < skirtNext || HasFile(KratchDir + "keep_skirt.txt")) return;
        skirtNext = Time.time + 1f;
        foreach (SkinnedMeshRenderer r in k.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r == null || r.sharedMesh == null || !r.sharedMesh.name.StartsWith("kratch_") || !r.sharedMesh.name.Contains("body_")) continue;
            if (skirtDone.Contains(r.sharedMesh)) continue;
            Transform[] bs = r.bones;
            if (bs == null || bs.Length == 0 || bs[0] == null) continue;   // still optimized
            skirtDone.Add(r.sharedMesh);
            try { SkirtStiffen(r.sharedMesh, r, PartBase(r.name)); } catch (Exception e) { Log("skirt stiffen failed: " + e.Message); }
        }
    }
    static void SkirtStiffen(Mesh m, SkinnedMeshRenderer s, string pb)
    {
        Transform[] bs = s.bones; if (bs == null) return;
        int pel = -1; var thigh = new HashSet<int>();
        for (int i = 0; i < bs.Length; i++)
        {
            if (bs[i] == null) continue;
            string n = bs[i].name;
            if (n == "rig_pelvis") pel = i;
            else if (n == "rig_LLeg11" || n == "rig_RLeg11" || n == "rig_LLeg12" || n == "rig_RLeg12") thigh.Add(i);
        }
        if (pel < 0 || thigh.Count == 0)
        {
            var nm = new List<string>(); foreach (Transform t in bs) if (t != null) nm.Add(t.name);
            Log("skirt " + pb + ": no pelvis/thigh bones in its rig, left alone (" + string.Join(" ", nm.ToArray()) + ")"); return;
        }
        BoneWeight[] w = m.boneWeights; int n2 = 0; const float K = 0.65f;
        for (int v = 0; v < w.Length; v++)
        {
            BoneWeight b = w[v]; float moved = 0f;
            if (thigh.Contains(b.boneIndex0) && b.weight0 > 0f) { moved += b.weight0 * K; b.weight0 *= 1f - K; }
            if (thigh.Contains(b.boneIndex1) && b.weight1 > 0f) { moved += b.weight1 * K; b.weight1 *= 1f - K; }
            if (thigh.Contains(b.boneIndex2) && b.weight2 > 0f) { moved += b.weight2 * K; b.weight2 *= 1f - K; }
            if (thigh.Contains(b.boneIndex3) && b.weight3 > 0f) { moved += b.weight3 * K; b.weight3 *= 1f - K; }
            if (moved <= 0f) continue;
            // onto the pelvis: its own slot if it has one, else the lightest slot (whose weight goes to the pelvis too)
            if (b.boneIndex0 == pel) b.weight0 += moved; else if (b.boneIndex1 == pel) b.weight1 += moved;
            else if (b.boneIndex2 == pel) b.weight2 += moved; else if (b.boneIndex3 == pel) b.weight3 += moved;
            else
            {
                float[] ws = { b.weight0, b.weight1, b.weight2, b.weight3 }; int lo = 0;
                for (int j = 1; j < 4; j++) if (ws[j] < ws[lo]) lo = j;
                float add = moved + ws[lo];
                if (lo == 0) { b.boneIndex0 = pel; b.weight0 = add; } else if (lo == 1) { b.boneIndex1 = pel; b.weight1 = add; }
                else if (lo == 2) { b.boneIndex2 = pel; b.weight2 = add; } else { b.boneIndex3 = pel; b.weight3 = add; }
            }
            w[v] = b; n2++;
        }
        m.boneWeights = w;
        Log("skirt " + pb + ": " + n2 + " vert(s) now hang mostly from the pelvis");
    }
    static void DressKratch(UnitMenuController umc)
    {
        try
        {
            if (firstKratchLook)
            {
                firstKratchLook = false;
                if (HasFile(KratchDir + "disable_look.txt")) { Log("Kratch look disabled by disable_look.txt"); kratchLookFailed = true; return; }
                if (HasFile(KratchDir + "kratch_hide.txt")) kraHide = System.IO.File.ReadAllText(KratchDir + "kratch_hide.txt").Split(new[] { '\r', '\n', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            }
            SkinnedMeshRenderer[] ss = umc.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            int parts = 0, hidden = 0; var seen = new List<string>();
            for (int i = 0; i < ss.Length; i++)
            {
                SkinnedMeshRenderer s = ss[i];
                if (s == null) continue;
                string pb = PartBase(s.name);
                try
                {
                    bool hide = false;
                    for (int h = 0; h < kraHide.Length; h++) if (pb.StartsWith(kraHide[h])) hide = true;
                    if (hide)
                    {
                        Mesh empty;
                        if (s.sharedMesh != null && !s.sharedMesh.name.StartsWith("kratch_empty"))
                        {
                            if (!kraEmpty.TryGetValue(pb, out empty) || empty == null)
                            {
                                empty = UnityEngine.Object.Instantiate(s.sharedMesh); empty.name = "kratch_empty_" + pb;
                                empty.subMeshCount = 1; empty.triangles = new int[] { 0, 0, 0 };
                                kraEmpty[pb] = empty;
                            }
                            RememberOrig(s); s.sharedMesh = empty;
                        }
                        if (s.enabled) s.enabled = false;
                        hidden++; continue;
                    }
                    string f = "kratch_part." + pb + ".skm";
                    Mesh m;
                    if (!kraPart.TryGetValue(pb, out m) || m == null)
                    {
                        if (!HasFile(KratchDir + f)) continue;
                        Mesh host = null;
                        for (int k = 0; k < ss.Length; k++)
                            if (ss[k] != null && PartBase(ss[k].name) == pb && ss[k].name.Contains("LOD0") && ss[k].sharedMesh != null && !ss[k].sharedMesh.name.StartsWith("kratch_")) host = ss[k].sharedMesh;
                        if (host == null && s.sharedMesh != null && !s.sharedMesh.name.StartsWith("kratch_")) host = s.sharedMesh;
                        if (host == null) continue;
                        Mesh data = LoadMeshAt(KratchDir, f);
                        m = OntoCopy(host, data); m.name = "kratch_" + pb;
                        ExtraBindposes(m, host, pb);
                        UnityEngine.Object.Destroy(data);
                        kraPart[pb] = m;
                        Log("kratch part " + pb + ": " + m.vertexCount + " verts, " + m.subMeshCount + " submesh(es), host " + host.name + " (" + host.bindposes.Length + " bones)");
                    }
                    Material own = s.sharedMaterial;   // the part's own (preset-coloured) material; remembered for re-dressing
                    if (own != null && own.name.StartsWith("kratch_")) kraOwn.TryGetValue(pb, out own); else if (own != null) kraOwn[pb] = own;
                    if (s.sharedMesh != m)
                    {
                        // v73: a cloth-simulated part cannot take a new mesh (PhysX fails to cook it and the part
                        // freezes or flies off): plain skinning for the replaced parts
                        Cloth cl = s.GetComponent<Cloth>();
                        if (cl != null) { UnityEngine.Object.DestroyImmediate(cl); Log("kratch part " + pb + ": cloth removed"); }   // the game re-enables disabled cloth
                        RememberOrig(s); s.sharedMesh = m;
                    }
                    ExtraBones(s, umc, pb, m);
                    string mf = KratchDir + "kratch_part." + pb + ".mats";
                    string[] stems = HasFile(mf) ? System.IO.File.ReadAllText(mf).Split(new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries) : new string[0];
                    if (stems.Length > 0 && own != null)
                    {
                        Material[] mats = new Material[m.subMeshCount];
                        for (int k = 0; k < mats.Length; k++)
                        {
                            string stem = stems[Math.Min(k, stems.Length - 1)];
                            mats[k] = stem == "=" ? own : KraStemMat(own, stem);
                        }
                        NoCull(mats); s.sharedMaterials = mats;
                    }
                    s.enabled = true;
                    parts++; if (!seen.Contains(pb)) seen.Add(pb);
                }
                catch (Exception e) { Log("Kratch part " + pb + " failed: " + e); }
            }
            Log("Kratch dressed: " + parts + " renderer(s) [" + string.Join(", ", seen.ToArray()) + "], " + hidden + " hidden");
        }
        catch (Exception e) { kratchLookFailed = true; Debug.LogError("[Personae] Kratch look failed: " + e); }
    }

    // ---------------------------------------------------------------- human handgun animations on a skaven
    // v75: the human idles (rifle on the shoulder, a man's stance) are dropped: he stands like a skaven and the gun is laid in his paws or on the pavise
    static readonly string[] DPS_CLIPS = { "aiming", "range", "reload", "runcycle", "walkcycle" };
    static Dictionary<string, AnimationClip> merClips;
    static readonly Dictionary<RuntimeAnimatorController, AnimatorOverrideController> aocByBase = new Dictionary<RuntimeAnimatorController, AnimatorOverrideController>();
    static readonly Dictionary<int, bool> animState = new Dictionary<int, bool>();
    static bool LoadMerClips()
    {
        if (merClips != null) return merClips.Count > 0;
        merClips = new Dictionary<string, AnimationClip>();
        GameObject mer = Resources.Load<GameObject>("prefabs/characters/mer_base");
        Animator an = mer != null ? mer.GetComponent<Animator>() : null;
        if (an == null || an.runtimeAnimatorController == null) { Log("mer_base animator not found: no rifle animations"); return false; }
        foreach (AnimationClip c in an.runtimeAnimatorController.animationClips)
            if (c != null && c.name.StartsWith("mer_mkt_") && !merClips.ContainsKey(c.name)) merClips[c.name] = c;
        Log("rifle animations found: " + merClips.Count);
        return merClips.Count > 0;
    }
    static void RifleAnims(UnitMenuController k)
    {
        Animator an = k.animator;
        if (an == null || k.unit == null || k.unit.Items == null) return;
        Item w = k.unit.Items[(int)k.unit.ActiveWeaponSlot];
        bool want = w != null && B((int)w.Id) == KRATCH_JEZZAIL && !HasFile(KratchDir + "disable_anims.txt");
        int id = k.GetInstanceID(); bool have;
        animState.TryGetValue(id, out have);
        RuntimeAnimatorController cur = an.runtimeAnimatorController;
        AnimatorOverrideController curAoc = cur as AnimatorOverrideController;
        bool isOurs = curAoc != null && aocByBase.ContainsValue(curAoc);
        if (want == isOurs && have == want) return;
        animState[id] = want;
        if (want && !isOurs)
        {
            if (!LoadMerClips()) { kratchAnimFailed = true; return; }
            AnimatorOverrideController aoc;
            if (!aocByBase.TryGetValue(cur, out aoc))
            {
                aoc = new AnimatorOverrideController(); aoc.name = "kratch_rifle"; aoc.runtimeAnimatorController = cur;
                int n = 0;
                foreach (string s in DPS_CLIPS)
                {
                    AnimationClip m;
                    if (!merClips.TryGetValue("mer_mkt_" + s, out m)) continue;
                    try { aoc["ska_dps_" + s] = m; n++; } catch { }
                }
                // v86: at idle he shoulders the gun and peers down the scope (the human aiming pose), barrel on the pavise
                AnimationClip aim;
                // v93: off by default: the human clip twisted his body and froze his jaw
                // v110: that comment used to swallow this if's braces, so the if guarded the cache line below: the
                // override was rebuilt and swapped in every frame, resetting the animator (no clip ever read, no stance)
                if (HasFile(KratchDir + "enable_aim_idle.txt") && merClips.TryGetValue("mer_mkt_aiming", out aim)) { try { aoc["ska_dps_idle"] = aim; n++; } catch { } }
                aocByBase[cur] = aoc;
                Log("rifle override built: " + n + " clips");
            }
            SwapController(an, aoc);
        }
        else if (!want && isOurs) SwapController(an, curAoc.runtimeAnimatorController);
    }
    static bool HasFile(string p) { return System.IO.File.Exists(p); }
    // swapping the controller resets the animator: carry parameters and the current state over
    static void SwapController(Animator an, RuntimeAnimatorController to)
    {
        AnimatorControllerParameter[] ps = an.parameters;
        object[] vals = new object[ps.Length];
        for (int i = 0; i < ps.Length; i++)
        {
            switch (ps[i].type)
            {
                case AnimatorControllerParameterType.Float: vals[i] = an.GetFloat(ps[i].nameHash); break;
                case AnimatorControllerParameterType.Int: vals[i] = an.GetInteger(ps[i].nameHash); break;
                case AnimatorControllerParameterType.Bool: vals[i] = an.GetBool(ps[i].nameHash); break;
            }
        }
        AnimatorStateInfo st = an.GetCurrentAnimatorStateInfo(0);
        an.runtimeAnimatorController = to;
        for (int i = 0; i < ps.Length; i++)
        {
            if (vals[i] == null) continue;
            switch (ps[i].type)
            {
                case AnimatorControllerParameterType.Float: an.SetFloat(ps[i].nameHash, (float)vals[i]); break;
                case AnimatorControllerParameterType.Int: an.SetInteger(ps[i].nameHash, (int)vals[i]); break;
                case AnimatorControllerParameterType.Bool: an.SetBool(ps[i].nameHash, (bool)vals[i]); break;
            }
        }
        an.Play(st.fullPathHash, 0, st.normalizedTime % 1f);
    }

    // ---------------------------------------------------------------- shared gear material
    static readonly Dictionary<string, Texture2D> kraTex = new Dictionary<string, Texture2D>();
    static Texture2D KraTex(string f, bool linear)
    {
        Texture2D t;
        if (kraTex.TryGetValue(f, out t)) return t;
        t = System.IO.File.Exists(KratchDir + f) ? LoadTexFrom(KratchDir, f, linear) : null;
        kraTex[f] = t; return t;
    }
    static readonly Dictionary<Material, Material> gearMat = new Dictionary<Material, Material>();
    static Material GearMat(Material baseMat)
    {
        Material c;
        if (baseMat == null) return null;
        if (gearMat.TryGetValue(baseMat, out c)) return c;
        c = new Material(baseMat); c.name = "kratch_gear";
        Texture2D d = KraTex("kratch_gear_diff.png", false), nm = KraTex("kratch_gear_norm.png", true), sp = KraTex("kratch_gear_spec.png", false), g = KraTex("kratch_gear_glow.png", false);
        if (d != null) c.SetTexture("_MainTex", d);
        if (nm != null && c.HasProperty("_BumpMap")) c.SetTexture("_BumpMap", nm);
        if (sp != null && c.HasProperty("_SpecTex")) c.SetTexture("_SpecTex", sp);
        if (c.HasProperty("_Color")) c.SetColor("_Color", Color.white);
        Shader em = PersonaEmissive(true);
        if (em != null) c.shader = em;
        if (c.HasProperty("_Illum")) c.SetTexture("_Illum", g != null ? g : Black());
        if (c.HasProperty("_GlowColor")) c.SetColor("_GlowColor", new Color(0.45f, 1f, 0.2f, 1f));
        if (c.HasProperty("_GlowStrength")) c.SetFloat("_GlowStrength", 1.8f);
        gearMat[baseMat] = c; return c;
    }

    // v225: Gloomsting is painted on its own sheet (same layout as the gear's): polished brass with scrollwork, blued
    // steel, a blood-lacquered stock and brighter runes, and it glows harder than his armour. Falls back to the gear's.
    static readonly Dictionary<Material, Material> jezMat = new Dictionary<Material, Material>();
    static Material JezzailMat(Material baseMat)
    {
        Material c;
        if (baseMat == null) return null;
        if (jezMat.TryGetValue(baseMat, out c)) return c;
        Texture2D d = KraTex("kratch_jezzail_diff.png", false);
        if (d == null || HasFile(KratchDir + "disable_gun_sheet.txt")) return GearMat(baseMat);
        c = new Material(GearMat(baseMat)); c.name = "kratch_jezzail";
        Texture2D nm = KraTex("kratch_jezzail_norm.png", true), sp = KraTex("kratch_jezzail_spec.png", false), g = KraTex("kratch_jezzail_glow.png", false);
        c.SetTexture("_MainTex", d);
        if (nm != null && c.HasProperty("_BumpMap")) c.SetTexture("_BumpMap", nm);
        if (sp != null && c.HasProperty("_SpecTex")) c.SetTexture("_SpecTex", sp);
        if (g != null && c.HasProperty("_Illum")) c.SetTexture("_Illum", g);
        if (c.HasProperty("_GlowStrength")) c.SetFloat("_GlowStrength", 2.6f);
        Log("Gloomsting wears its own sheet");
        jezMat[baseMat] = c; return c;
    }
    // ---------------------------------------------------------------- the jezzail model
    static Mesh jezzailData;
    static readonly Dictionary<Mesh, Mesh> jezzailFor = new Dictionary<Mesh, Mesh>();
    static void SwapJezzail(ItemController ic)
    {
        if (kratchGearFailed || HasFile(KratchDir + "disable_model.txt")) return;
        try
        {
            SkinnedMeshRenderer[] rs = ic.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            int n = 0;
            foreach (SkinnedMeshRenderer r in rs)
            {
                Mesh src = r.sharedMesh;
                if (src == null || src.name == "kratch_jezzail") continue;
                if (!src.name.StartsWith("mer_rifle")) continue;
                if (jezzailData == null) jezzailData = LoadMeshAt(KratchDir, "kratch_jezzail.mesh");
                Mesh m;
                if (!jezzailFor.TryGetValue(src, out m)) { m = OntoCopy(src, jezzailData); m.name = "kratch_jezzail"; jezzailFor[src] = m; }
                r.sharedMesh = m;
                r.localBounds = m.bounds;
                Material mat = JezzailMat(r.sharedMaterial);   // v225: Gloomsting's own sheet
                if (mat != null) r.sharedMaterial = mat;
                n++;
            }
            if (ic.projectileStartPoint != null)
            {
                Vector3 p = ic.projectileStartPoint.localPosition;
                ic.projectileStartPoint.localPosition = new Vector3(-(KRATCH_MUZZLE - 0.046f), p.y, p.z);
            }
            Log("Gloomsting model on " + n + " renderer(s)");
            WarplockReport(ic);   // v119
        }
        catch (Exception e) { kratchGearFailed = true; Debug.LogError("[Personae] jezzail model failed: " + e); }
    }

    // ---------------------------------------------------------------- the pavise slave
    class Slave
    {
        public GameObject go; public UnitMenuController umc; public bool loaded, dressed;
        public Transform pavise, hand; public Vector3 vel; public float speed; public float groundY; public Vector3 lastPos; public bool lastPosSet;
        public float rest, still, tilt, melee; public Vector3 kFwd; public Quaternion pavRot; public bool pavRotSet; public bool shooting, reloading, kneels; public Vector3 kLast, restPavise; public bool kLastSet; public string lastClip;
        public Vector3 spotS, winPos; public bool spotSSet; public float winT, winSpeed;   // v206: steadied spot, legs from net travel
        public Vector3 mLast; public bool mLastSet; public float mStill;   // v221: how long his master has stood still
        public bool noRoom, hidden; public float noRoomT; public readonly List<Renderer> offR = new List<Renderer>();   // v399: no footing anywhere near: he ducks out of sight
    }
    static readonly Dictionary<UnitMenuController, Slave> slaves = new Dictionary<UnitMenuController, Slave>();
    static readonly List<UnitMenuController> deadKeys = new List<UnitMenuController>();
    static Mesh paviseMesh, cleaverMesh;
    static readonly Vector3 SLAVE_OFFSET = new Vector3(-0.75f, 0f, 0.75f);
    const float SLAVE_SCALE = 0.85f;   // v79: a starved runt, a head shorter than his master   // front-left of Kratch, in his frame

    // v149: a slave is only hidden from his master's own update, which stops when the master's model is switched off
    // (another hero shown in the hideout). This sweep runs from whichever unit is updating and sends home any slave
    // whose master is not on show.
    static int sweepFrame = -1, sweepLogs;
    public static void SlaveSweep()
    {
        if (sweepFrame == Time.frameCount) return;
        sweepFrame = Time.frameCount;
        foreach (KeyValuePair<UnitMenuController, Slave> kv in slaves)
        {
            Slave s = kv.Value; if (s == null || s.go == null || !s.go.activeSelf) continue;
            UnitMenuController k = kv.Key;
            bool show = k != null && k.gameObject.activeInHierarchy && k.unit != null && k.unit.Status != UnitStateId.OUT_OF_ACTION && MasterVisible(k);
            if (show) continue;
            s.go.SetActive(false);
            if (sweepLogs++ < 3) Log("pavise slave sent off: his master is not on show");
        }
    }

    static int meleeLogs;
    static void SlaveUpdate(UnitMenuController k, bool battle)
    {
        if (HasFile(KratchDir + "disable_slave.txt")) { kratchSlaveFailed = true; return; }
        // drop slaves whose master is gone
        // v123: a master destroyed between scenes (hideout -> battle) is a Unity-null key that the dictionary can no longer
        // look up by itself, so rebuild the table from the live pairs instead of indexing it
        bool anyDead = false;
        foreach (KeyValuePair<UnitMenuController, Slave> kv in slaves) if (kv.Key == null) { anyDead = true; if (kv.Value != null && kv.Value.go != null) UnityEngine.Object.Destroy(kv.Value.go); }
        if (anyDead)
        {
            List<KeyValuePair<UnitMenuController, Slave>> live = new List<KeyValuePair<UnitMenuController, Slave>>();
            foreach (KeyValuePair<UnitMenuController, Slave> kv in slaves) if (kv.Key != null) live.Add(kv);
            slaves.Clear();
            foreach (KeyValuePair<UnitMenuController, Slave> kv in live) slaves[kv.Key] = kv.Value;
        }

        Slave s;
        if (!slaves.TryGetValue(k, out s))
        {
            s = new Slave(); slaves[k] = s;
            UnitSave us = new UnitSave(UnitId.VERMINKIN); us.stats.name = SLAVE_NAME;
            Unit su = new Unit(us);
            su.EquipItem(UnitSlotId.SET1_MAINHAND, ItemId.DAGGER);   // v74: a plain dagger: he carries, he does not fight
            su.EquipItem(UnitSlotId.SET1_OFFHAND, ItemId.SHIELD);
            Slave cap = s;
            k.StartCoroutine(UnitMenuController.LoadUnitPrefabAsync(su, go =>
            {
                cap.go = go; cap.umc = go.GetComponent<UnitMenuController>();
                go.name = SLAVE_NAME;
                foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                Animator a = go.GetComponent<Animator>(); if (a != null) a.applyRootMotion = false;
                go.transform.position = k.transform.TransformPoint(SLAVE_OFFSET); go.transform.rotation = k.transform.rotation;
                go.transform.localScale = Vector3.one * SLAVE_SCALE;
            }, () => { cap.loaded = true; }));
            Log("pavise slave summoned");
            return;
        }
        if (s.go == null || s.umc == null) return;
        if (s.loaded && !s.dressed) { s.dressed = true; DressSlave(s); try { SlaveKneel(s); } catch (Exception e) { Log("slave kneel failed: " + e.Message); } }

        bool show = k.gameObject.activeInHierarchy && k.unit != null && k.unit.Status != UnitStateId.OUT_OF_ACTION && MasterVisible(k);
        if (s.go.activeSelf != show) s.go.SetActive(show);
        if (!show) return;

        Transform kt = k.transform, st = s.go.transform;
        s.kFwd = Flat(kt.forward).normalized;   // v124: a planted pavise faces where Kratch faces
        Vector3 want = kt.TransformPoint(SLAVE_OFFSET);
        // v138: in melee (Kratch engaged, in his close-combat crouch) the slave no longer stands at his front-left, in
        // the fight and across his gun: he scurries back behind his master and cowers there behind the pavise
        UnitController kuc = k as UnitController;
        string kc = TopClip(k.animator);
        bool inMelee = kuc != null && (kuc.Engaged || kc.Contains("cqc") || kc.Contains("avoid") || kc.Contains("parry"));
        s.melee = Mathf.MoveTowards(s.melee, inMelee ? 1f : 0f, Time.deltaTime * 2f);
        if (s.melee > 0f) want = Vector3.Lerp(want, kt.TransformPoint(new Vector3(-0.55f, 0f, -1.15f)), Smooth(s.melee));
        if (inMelee && meleeLogs < 3) { meleeLogs++; Log("pavise slave: cowering behind Kratch in melee (" + kc + ")"); }
        // v74: when Kratch stands idle the slave steps up and plants the pavise so the jezzail rests in its groove
        bool wantRest = !HasFile(KratchDir + "disable_rest.txt") && KratchIdle(k, s) && RestPavise(k, s);
        // v180: on a roof, a ledge or a balcony the board would hang over the drop or stand in the parapet: the slave
        // keeps it then, and Kratch rests the barrel on the stonework instead (logged once per reason)
        if (wantRest && battle && !Footing(k, s, s.restPavise, "pavise")) wantRest = false;
        s.rest = Mathf.MoveTowards(s.rest, wantRest ? 1f : 0f, Time.deltaTime * (wantRest ? (s.shooting || s.reloading ? 4f : 1.5f) : 3f));
        s.tilt = Mathf.MoveTowards(s.tilt, wantRest && s.reloading ? 1f : 0f, Time.deltaTime * 3f);   // v78: snaps in fast for a shot
        if (s.rest > 0f && s.hand != null)
        {
            // v76: the pavise is planted in front of Kratch's gun; the slave crouches at its left edge, steadying it,
            // instead of standing in front of his master (where he blocked the view and the gun went through him)
            Vector3 fk = Flat(kt.forward).normalized, rk = Flat(kt.right).normalized;
            // v79: he cowers BEHIND the pavise (on Kratch's side, under the barrel), towards its left edge, well ahead of Kratch
            // v79b: square behind it, kneeling: nothing of him shows past the pavise to the enemy
            Vector3 posR = s.restPavise - rk * 0.02f - fk * 0.50f   /* v117: close in behind the bigger board again (0.65 left him far from it) */; posR.y = want.y;
            want = Vector3.Lerp(want, posR, Smooth(s.rest));
        }
        if (battle)
        {
            // keep him out of walls: stop short of anything between Kratch and his spot
            Vector3 eye = kt.position + Vector3.up * 0.8f, to = want + Vector3.up * 0.8f - eye;
            RaycastHit hit;
            // v124: the planted pavise (and the slave himself) never count as a wall: they pulled his spot back and forth
            if (s.rest < 0.5f && Physics.Raycast(eye, to.normalized, out hit, to.magnitude) && !IsUnitCollider(hit.collider)
                && (s.pavise == null || !hit.collider.transform.IsChildOf(s.pavise)) && !hit.collider.transform.IsChildOf(st))
                want = kt.position + Flat(to).normalized * Mathf.Max(0f, hit.distance - 0.35f);
            want = SafeSpot(k, s, want);
            // v399: no room anywhere near (a narrow balcony or beam): after a moment he and his board are out of sight,
            // and back the moment there is room
            s.noRoomT = s.noRoom ? s.noRoomT + Time.deltaTime : 0f;
            SlaveHidden(s, s.noRoomT > 0.4f);
            // v206: hard against a wall the spot test can flip between candidates from one frame to the next, and he
            // shuffled back and forth on the spot. The spot is steadied (a far jump is taken at once).
            if (!s.spotSSet || Flat(want - s.spotS).magnitude > 1.5f) { s.spotS = want; s.spotSSet = true; }
            else s.spotS = Vector3.Lerp(s.spotS, want, Time.deltaTime * 2.5f);
            want = s.spotS;
            want.y = Ground(want, kt.position.y);
            if (Mathf.Abs(want.y - kt.position.y) > 0.6f) want.y = kt.position.y;   // v180: never down to the street below
            Vector3 before = st.position;
            float gap = Flat(want - st.position).magnitude;
            if (gap > 4f) { st.position = want; s.vel = Vector3.zero; }
            else if (gap < 0.05f) { st.position = Vector3.Lerp(st.position, want, Time.deltaTime * 4f); s.vel = Vector3.zero; }   // settled: no creeping
            else st.position = Vector3.SmoothDamp(st.position, want, ref s.vel, (s.melee > 0f || s.mStill > 0.3f) && gap < 2.5f ? 0.15f : 0.30f);   // v222: a legless scuttle is quick
            // v124: legs follow how far he really moved this frame, with a dead zone: no more running on the spot
            // v131: measured against where he stood at the end of LAST frame (something pushed him back each frame,
            // so our own step always looked like a run), and never while he holds the planted pavise
            float moved = (gap > 4f || !s.lastPosSet) ? 0f : Flat(st.position - s.lastPos).magnitude / Mathf.Max(Time.deltaTime, 1e-4f);
            s.lastPos = st.position; s.lastPosSet = true;
            // v206: legs follow his NET travel over a quarter second: a back-and-forth jitter adds up to nothing
            if (gap > 4f) { s.winPos = st.position; s.winT = Time.time; s.winSpeed = 0f; }
            else if (Time.time - s.winT >= 0.25f) { s.winSpeed = Flat(st.position - s.winPos).magnitude / Mathf.Max(Time.time - s.winT, 1e-3f); s.winPos = st.position; s.winT = Time.time; }
            moved = Mathf.Min(moved, s.winSpeed * 1.5f);
            // v221: no running on the spot while his master stands: with Kratch still for half a second and the slave
            // near his place, he shuffles the last bit without his legs (a stand-still master never makes him run)
            Vector3 mp = kt.position;
            // v222: a hit, a stun or a turn shoves Kratch a few centimetres; that no longer counts as moving
            s.mStill = (s.mLastSet && Flat(mp - s.mLast).magnitude < 0.06f) ? s.mStill + Time.deltaTime : 0f;
            s.mLast = mp; s.mLastSet = true;
            // v222: in melee (Kratch turning to face his attacker swings the cower spot round him) or with his master
            // standing, the slave scuttles to his spot without a run cycle unless it is really far; and a slow creep
            // never plays the run either (it was the run on the spot at 7:08)
            bool settle = s.melee > 0f || s.mStill > 0.3f;
            float sp = (gap < 0.20f || moved < 0.80f || s.rest > 0.5f || (settle && gap < 2.5f)) ? 0f : moved;
            Quaternion face = sp > 0.6f ? Quaternion.LookRotation(Flat(st.position - before)) : Quaternion.LookRotation(Flat(kt.forward));
            st.rotation = Quaternion.Slerp(st.rotation, face, Time.deltaTime * 6f);
            s.speed = Mathf.Lerp(s.speed, Mathf.Clamp01(sp / 4f), Time.deltaTime * 8f);
            if (sp == 0f && s.speed < 0.06f) s.speed = 0f;
        }
        else
        {
            st.position = want; st.rotation = kt.rotation; s.speed = 0f;
        }
        s.groundY = st.position.y;
        Animator an = s.umc.animator;
        if (an != null) an.SetFloat(AnimatorIds.speed, s.speed < 0.04f ? 0f : s.speed);
        Cower(s);
        SheatheDagger(s, s.rest > 0.2f);
        PlacePavise(s);
    }
    // v79: the slave's idle stood him up taller than Kratch: he hunches over (spine bowed, head kept up, peering)
    // while standing, and folds down lowest behind the planted pavise. Applied after his animator, every frame.
    static void Cower(Slave s)
    {
        if (s.umc == null || s.umc.BonesTr == null) return;
        if (s.kneels) return;   // v79b: the kneeling clip already has him low
        float w = Mathf.Lerp(0.6f, 1f, Smooth(s.rest)) * (1f - Mathf.Clamp01(s.speed * 2.5f));
        if (w <= 0.001f) return;
        Vector3 ax = s.go.transform.right;
        Transform b;
        if (s.umc.BonesTr.TryGetValue(BoneId.RIG_SPINE2, out b) && b != null) b.rotation = Quaternion.AngleAxis(24f * w, ax) * b.rotation;
        if (s.umc.BonesTr.TryGetValue(BoneId.RIG_SPINE3, out b) && b != null) b.rotation = Quaternion.AngleAxis(22f * w, ax) * b.rotation;
        if (s.umc.BonesTr.TryGetValue(BoneId.RIG_HEAD, out b) && b != null) b.rotation = Quaternion.AngleAxis(-30f * w, ax) * b.rotation;
    }
    // v79b: when he is not walking the slave kneels low on the cobbles (the skaven search loop: crouched on his
    // knees, paws down), so he hides fully behind the planted pavise instead of standing up into the line of fire
    static readonly string[] KNEEL_CLIPS = { "ska_search_idle", "ska_kneeling_stunned" };
    static void SlaveKneel(Slave s)
    {
        if (HasFile(KratchDir + "disable_kneel.txt")) return;
        Animator an = s.umc.animator;
        if (an == null || an.runtimeAnimatorController == null) return;
        AnimationClip[] cs = an.runtimeAnimatorController.animationClips;
        AnimationClip kneel = null;
        foreach (string want in KNEEL_CLIPS) { foreach (AnimationClip c in cs) if (c != null && c.name == want) { kneel = c; break; } if (kneel != null) break; }
        if (kneel == null) { Log("slave kneel: no kneeling clip on " + an.runtimeAnimatorController.name); return; }
        AnimatorOverrideController aoc = new AnimatorOverrideController(); aoc.name = "kratch_slave_kneel"; aoc.runtimeAnimatorController = an.runtimeAnimatorController;
        var done = new List<string>();
        foreach (AnimationClip c in cs)
        {
            if (c == null || done.Contains(c.name)) continue;
            string n = c.name;
            if (!n.EndsWith("_idle") || n.Contains("cqc") || n.Contains("search")) continue;
            try { aoc[n] = kneel; done.Add(n); } catch { }
        }
        if (done.Count == 0) { Log("slave kneel: no idle clip to replace"); return; }
        SwapController(an, aoc);
        s.kneels = true;
        Log("slave kneels (" + kneel.name + ") in place of " + string.Join(", ", done.ToArray()));
    }
    // v85: kneeling behind the planted pavise his dagger stuck out through the planks: it is put away while he holds it
    static void SheatheDagger(Slave s, bool hide)
    {
        if (s.umc == null || s.umc.Equipments == null || s.hidden) return;   // v399: not while he is out of sight
        int mh = (int)UnitSlotId.SET1_MAINHAND;
        if (s.umc.Equipments.Count <= mh || s.umc.Equipments[mh] == null) return;
        foreach (Renderer r in s.umc.Equipments[mh].GetComponentsInChildren<Renderer>(true)) if (r != null && r.enabled == hide) r.enabled = !hide;
    }
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-6f ? Vector3.forward : v; }
    static bool IsUnitCollider(Collider c) { return c != null && c.GetComponentInParent<UnitMenuController>() != null; }
    // v180: is p firm floor at Kratch's own height, with nothing solid between him and it? (roofs, ledges, balconies)
    static int footLogs;
    static readonly Dictionary<string, int> footLogsBy = new Dictionary<string, int>();
    static bool Footing(UnitMenuController k, Slave s, Vector3 p, string what)
    {
        Vector3 kp = k.transform.position;
        // floor: something solid under p, no more than a step above or below his own feet
        bool floor = false;
        foreach (RaycastHit h in Physics.RaycastAll(new Vector3(p.x, kp.y + 1.0f, p.z), Vector3.down, 1.5f))
        {
            if (h.collider.isTrigger || IsUnitCollider(h.collider) || OwnKit(s, h.collider)) continue;
            if (Mathf.Abs(h.point.y - kp.y) <= 0.35f) { floor = true; break; }
        }
        // clear: no wall or parapet between his feet-and-knees and the spot
        bool clear = true;
        foreach (float hgt in new float[] { 0.35f, 0.9f })
        {
            Vector3 a = kp + Vector3.up * hgt, b = new Vector3(p.x, kp.y + hgt, p.z), d = b - a;
            if (d.sqrMagnitude < 1e-4f) continue;
            foreach (RaycastHit h in Physics.RaycastAll(a, d.normalized, d.magnitude + 0.25f))
                if (!h.collider.isTrigger && !IsUnitCollider(h.collider) && !OwnKit(s, h.collider)) { clear = false; break; }
            if (!clear) break;
        }
        // v185: where the test cannot find his own floor under Kratch himself (ladders, beams, odd colliders) it cannot be
        // trusted for the spot beside him either: the spot is taken as it is
        if (!floor && !OwnFloor(k, s)) floor = true;
        int fl; footLogsBy.TryGetValue(what, out fl); footLogsBy[what] = fl + 1;   // v398: own count per kind: the slave's lines crowded out the pavise's
        if ((!floor || !clear) && fl < 8) Log("pavise slave: no room for the " + what + " (" + (!floor ? "no floor at his height" : "wall in the way") + "), kept close");
        return floor && clear;
    }
    static bool OwnFloor(UnitMenuController k, Slave s)
    {
        Vector3 kp = k.transform.position;
        foreach (RaycastHit h in Physics.RaycastAll(kp + Vector3.up * 1.0f, Vector3.down, 1.5f))
            if (!h.collider.isTrigger && !IsUnitCollider(h.collider) && !OwnKit(s, h.collider) && Mathf.Abs(h.point.y - kp.y) <= 0.35f) return true;
        return false;
    }
    static bool OwnKit(Slave s, Collider c)
    {
        return c != null && ((s.pavise != null && c.transform.IsChildOf(s.pavise)) || (s.go != null && c.transform.IsChildOf(s.go.transform)));
    }
    // v180: walk the slave's spot back towards Kratch until it is firm footing; failing that, tuck him in behind
    static Vector3 SafeSpot(UnitMenuController k, Slave s, Vector3 want)
    {
        Vector3 kp = k.transform.position;
        s.noRoom = false;
        if (Footing(k, s, want, "slave")) return want;
        for (float f = 0.8f; f >= 0.39f; f -= 0.2f)
        {
            Vector3 p = kp + (want - kp) * f;
            if (Flat(p - kp).magnitude < 0.45f) break;
            if (Footing(k, s, p, "slave")) return p;
        }
        Vector3 fk = Flat(k.transform.forward).normalized, rk = Flat(k.transform.right).normalized;
        foreach (Vector3 o in new Vector3[] { -fk * 0.7f - rk * 0.3f, -fk * 0.7f + rk * 0.3f, -rk * 0.6f, rk * 0.6f })
            if (Footing(k, s, kp + o, "slave")) return kp + o;
        s.noRoom = true;   // v399: pressed into his master's back he stood inside him: he ducks out of sight instead
        return kp - fk * 0.5f;
    }
    static void SlaveHidden(Slave s, bool hide)
    {
        if (s.hidden == hide) return;
        s.hidden = hide;
        if (hide)
        {
            s.offR.Clear();
            List<Renderer> all = new List<Renderer>(s.go.GetComponentsInChildren<Renderer>(false));
            if (s.pavise != null && !s.pavise.IsChildOf(s.go.transform)) all.AddRange(s.pavise.GetComponentsInChildren<Renderer>(false));
            foreach (Renderer r in all) if (r != null && r.enabled && !(r is ParticleSystemRenderer)) { r.enabled = false; s.offR.Add(r); }
        }
        else { foreach (Renderer r in s.offR) if (r != null) r.enabled = true; s.offR.Clear(); }
        if (hideLogs++ < 6) Log(hide ? "pavise slave: no room anywhere near Kratch, ducks out of sight" : "pavise slave: room again, back at Kratch's side");
        if (hide) TestSeen("kratch_slave_ducks");
    }
    static int hideLogs;
    static float Ground(Vector3 p, float fallback)
    {
        RaycastHit[] hs = Physics.RaycastAll(p + Vector3.up * 1.6f, Vector3.down, 3.5f);
        float best = float.NegativeInfinity;
        foreach (RaycastHit h in hs) if (!h.collider.isTrigger && !IsUnitCollider(h.collider) && h.point.y > best) best = h.point.y;
        return float.IsNegativeInfinity(best) ? fallback : best;
    }
    // v221: the slave shows when his master shows. The game fades a unit in and out with its Dissolver (out of sight of
    // the player's warband, hidden in the hideout); the old test looked at one cached body renderer, and on the enemy
    // Kratch that was a part his dressing keeps switched off, so his slave was always sent home. Now: not dissolved,
    // and any of his body renderers drawn.
    static readonly Dictionary<int, SkinnedMeshRenderer[]> masterBodies = new Dictionary<int, SkinnedMeshRenderer[]>();
    static bool MasterVisible(UnitMenuController k)
    {
        if (k.dissolver != null && k.dissolver.Dissolved) return false;
        SkinnedMeshRenderer[] rs;
        int id = k.GetInstanceID();
        if (!masterBodies.TryGetValue(id, out rs) || rs == null || Array.Exists(rs, r => r == null))
        {
            rs = k.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            masterBodies[id] = rs;
        }
        if (rs.Length == 0) return true;
        for (int i = 0; i < rs.Length; i++) if (rs[i] != null && rs[i].enabled && rs[i].gameObject.activeInHierarchy && rs[i].sharedMesh != null) return true;
        return false;
    }

    static void DressSlave(Slave s)
    {
        UnitMenuController u = s.umc;
        int hidden = 0, tinted = 0;
        foreach (Renderer r in u.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            string n = r.name.ToLowerInvariant();
            // v74: limb parts are named <limb>_armorl_01 (the arm itself, armoured variant): hiding every "armor" took an arm off
            bool gearArmour = n.Contains("gear_") && n.Contains("armor") && !n.Contains("gear_loin") && !n.Contains("gear_belt");
            if (n.Contains("helmet") || n.Contains("gear_head") || n.Contains("shield") || gearArmour) { r.enabled = false; hidden++; Log("slave hides " + r.name); continue; }
            if (r is SkinnedMeshRenderer && (n.Contains("cloth") || n.Contains("body") || n.Contains("loin") || n.Contains("gear")))
            {
                Material[] ms = r.materials;   // instances: only the slave is dressed in rags
                foreach (Material m in ms) if (m != null && m.HasProperty("_Color")) { m.SetColor("_Color", new Color(0.95f, 0.38f, 0.32f, 1f)); tinted++; }
                r.materials = ms;
            }
        }
        int sh = (int)UnitSlotId.SET1_OFFHAND;
        // the pavise: carried upright in front of his shield hand
        Material baseMat = null;
        if (u.Equipments != null && u.Equipments.Count > sh && u.Equipments[sh] != null)
        {
            MeshRenderer r0 = u.Equipments[sh].GetComponentInChildren<MeshRenderer>(true);
            if (r0 != null) { baseMat = r0.sharedMaterial; r0.enabled = false; }
        }
        if (paviseMesh == null) paviseMesh = LoadMeshAt(KratchDir, "kratch_pavise.mesh");
        GameObject pv = new GameObject("kratch_pavise");
        pv.transform.SetParent(s.go.transform, false);
        pv.transform.localScale = Vector3.one / SLAVE_SCALE;   // the pavise keeps its size on the shrunken slave
        pv.AddComponent<MeshFilter>().sharedMesh = paviseMesh;
        MeshRenderer pr = pv.AddComponent<MeshRenderer>();
        Material pm = GearMat(baseMat);
        if (pm != null) pr.sharedMaterial = pm;
        s.pavise = pv.transform;
        Transform hand;
        if (u.BonesTr != null && (u.BonesTr.TryGetValue(BoneId.RIG_LARMPALM, out hand) || u.BonesTr.TryGetValue(BoneId.RIG_WEAPONL, out hand))) s.hand = hand;
        Log("pavise slave dressed: " + hidden + " parts hidden, " + tinted + " materials in rags");
    }
    static Mesh AlongBlade(Mesh cleaver, Mesh sword)
    {
        Bounds b = sword.bounds; Vector3 mn = b.min, mx = b.max;
        int ax = 0; float best = 0f;
        for (int i = 0; i < 3; i++) { float e = Mathf.Max(Mathf.Abs(mn[i]), Mathf.Abs(mx[i])); if (e > best) { best = e; ax = i; } }
        Vector3 dir = Vector3.zero; dir[ax] = Mathf.Abs(mx[ax]) >= Mathf.Abs(mn[ax]) ? 1f : -1f;
        float len = Mathf.Max(Mathf.Abs(mn[ax]), Mathf.Abs(mx[ax]));
        // second-longest axis carries the edge
        int ed = -1; float eb = -1f;
        for (int i = 0; i < 3; i++) if (i != ax && mx[i] - mn[i] > eb) { eb = mx[i] - mn[i]; ed = i; }
        Vector3 edge = Vector3.zero; edge[ed] = Mathf.Abs(mx[ed]) >= Mathf.Abs(mn[ed]) ? 1f : -1f;
        Quaternion q = Quaternion.LookRotation(edge, Vector3.Cross(edge, dir)) * Quaternion.Inverse(Quaternion.LookRotation(Vector3.forward, Vector3.Cross(Vector3.forward, Vector3.right)));
        float scale = Mathf.Clamp(len / 0.62f, 0.7f, 1.3f);
        Mesh m = UnityEngine.Object.Instantiate(cleaver); m.name = "kratch_cleaver";
        Vector3[] v = m.vertices, n = m.normals; Vector4[] t = m.tangents;
        for (int i = 0; i < v.Length; i++)
        {
            v[i] = q * (v[i] * scale); n[i] = q * n[i];
            Vector3 t3 = q * new Vector3(t[i].x, t[i].y, t[i].z); t[i] = new Vector4(t3.x, t3.y, t3.z, t[i].w);
        }
        m.vertices = v; m.normals = n; m.tangents = t; m.RecalculateBounds();
        Log("cleaver on sword axis " + dir + ", edge " + edge + ", scale " + scale.ToString("0.00"));
        return m;
    }
    static int paviseLogs; static float paviseLogAt;
    const float PAVISE_LEAN = 6f;   // v77: top leans a little away from him (was -8: leaning back into his hand and face)
    static void PlacePavise(Slave s)
    {
        if (s.pavise == null) return;
        Transform st = s.go.transform;
        Vector3 fwd = Flat(st.forward).normalized;
        Vector3 c = s.hand != null ? s.hand.position : st.position + Vector3.up * 0.7f - st.right * 0.2f;
        c += fwd * 0.20f;   // v77: 0.12 put the pavise inside his paw (palm bone + hand mesh + its back strap ~0.08)
        bool moving = s.speed > 0.08f;
        float bottom = c.y - 0.66f;   // v117: the bigger board, carried low                         // v74: the pavise is 80% of its old height
        bottom = Mathf.Max(bottom, s.groundY + (moving ? 0.10f : -0.08f));
        Vector3 pos = new Vector3(c.x, bottom, c.z);
        if (s.rest > 0f) pos = Vector3.Lerp(pos, s.restPavise, Smooth(s.rest));
        s.pavise.position = pos;
        // v124: planted, it faces Kratch's line of fire (not the slave's shuffling), and it always turns smoothly
        Vector3 face = fwd;
        if (s.rest > 0f && s.kFwd.sqrMagnitude > 0.5f) face = Vector3.Slerp(fwd, s.kFwd, Smooth(s.rest)).normalized;
        Quaternion wantRot = Quaternion.LookRotation(face) * Quaternion.Euler(PAVISE_LEAN, 0f, 0f);
        if (!s.pavRotSet) { s.pavRot = wantRot; s.pavRotSet = true; }
        else s.pavRot = Quaternion.RotateTowards(s.pavRot, wantRot, Time.deltaTime * (s.rest > 0.5f ? 60f : 180f));
        s.pavise.rotation = s.pavRot;
        if (paviseLogs < 8 && Time.time >= paviseLogAt)
        {
            paviseLogAt = Time.time + 4f; paviseLogs++;
            MeshRenderer mr = s.pavise.GetComponent<MeshRenderer>(); MeshFilter mf = s.pavise.GetComponent<MeshFilter>();
            Log("pavise at " + s.pavise.position + " (slave " + st.position + ", rest " + s.rest.ToString("0.00") + ", legs " + s.speed.ToString("0.00") + "), active " + s.pavise.gameObject.activeInHierarchy
                + ", renderer " + (mr != null && mr.enabled) + ", mesh " + (mf != null && mf.sharedMesh != null ? mf.sharedMesh.vertexCount.ToString() : "none")
                + ", shader " + (mr != null && mr.sharedMaterial != null ? mr.sharedMaterial.shader.name : "none"));
        }
    }
}
