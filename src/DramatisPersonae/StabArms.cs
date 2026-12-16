// v124: Shadow Stab, one blade at a time. Snikch's rig is optimized (only palms, weapons and two tail bones are
// real transforms), so on his first Shadow Stab it is de-optimized once, the same careful way as Kratch's (his own
// game meshes back on, attachments off, de-optimize, everything back). Then, after the animator each frame:
//   strike 1: the right blade drives into the victim, the left arm is held back in guard
//   strike 2: the left blade drives in, the right arm held back
//   finisher: both arm blades drive in together, then the tail blade lunges in (slow motion) for the kill
// snikch/disable_stab_arms.txt turns the arm work off (the de-optimize too).
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    static readonly string[] SA_R = { "rig_RArmCollarbone", "rig_RArm11", "rig_RArm12", "rig_RArm21", "rig_RArm22", "rig_RArmPalm" };
    static readonly string[] SA_L = { "rig_LArmCollarbone", "rig_LArm11", "rig_LArm12", "rig_LArm21", "rig_LArm22", "rig_LArmPalm" };
    class StabArmRig { public Transform[] r = new Transform[6], l = new Transform[6]; public Transform wr, wl; public Quaternion[] sr = new Quaternion[6], sl = new Quaternion[6];
        public Transform[] sp = new Transform[3]; public Quaternion[] ss = new Quaternion[3];
        public Transform[] all; public Quaternion[] allQ; public Transform pelvis; public Vector3 pelvisP;
        public Quaternion[] idleQ; public Vector3 idleP; public bool idleOk, idleCqc;
        public Quaternion idleUQ, holdUQ; public Vector3 idleUP, holdUP; }   // v344: the hips in the unit's own frame
    static readonly Dictionary<int, StabArmRig> stabRigs = new Dictionary<int, StabArmRig>();
    static UnitController saUnit; static float saT0, saEndT = -1f; static int saStrike; static bool saFinal, saSnap;
    static bool saFailed, saGuardChecked;
    const string SA_GUARD_TAG = "v124";

    static bool SnikchDeopt(UnitController uc)
    {
        Animator an = uc.animator; if (an == null || an.avatar == null) return false;
        Transform root = an.transform;
        if (FindDeep(root, "rig_RArm21") != null) return true;
        string guard = SnikchDir + "stab_crash_guard.txt";
        if (!saGuardChecked)
        {
            saGuardChecked = true;
            string prev = null; try { if (System.IO.File.Exists(guard)) prev = System.IO.File.ReadAllText(guard); } catch { }
            if (prev != null && prev.Contains(SA_GUARD_TAG)) { saFailed = true; Log("stab arms: the last de-optimize crashed the game, arm work off (delete snikch/stab_crash_guard.txt to retry)"); return false; }
        }
        try { System.IO.File.WriteAllText(guard, SA_GUARD_TAG + ": Snikch's rig was being de-optimized for Shadow Stab when the game stopped.\n"); } catch { }
        var swapped = new List<KeyValuePair<SkinnedMeshRenderer, Mesh>>();
        foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh o;
            if (r != null && r.sharedMesh != null && augOrig.TryGetValue(r.sharedMesh, out o) && o != null)
            { swapped.Add(new KeyValuePair<SkinnedMeshRenderer, Mesh>(r, r.sharedMesh)); r.sharedMesh = o; }
        }
        var hung = UnhangAll(uc, root);
        Log("stab arms: de-optimizing Snikch with " + swapped.Count + " part(s) put back, " + hung.Count + " attachment(s) off");
        AnimatorUtility.DeoptimizeTransformHierarchy(an.gameObject);
        PartsBackOn(swapped);
        HangBack(uc, root, hung);
        try { System.IO.File.Delete(guard); } catch { }
        stabBones = null;
        bool ok = FindDeep(root, "rig_RArm21") != null;
        Log("stab arms: Snikch's rig de-optimized (" + (ok ? "ok" : "FAILED") + ")");
        return ok;
    }

    static StabArmRig SaRig(UnitController uc)
    {
        StabArmRig g; int id = uc.GetInstanceID();
        if (stabRigs.TryGetValue(id, out g) && g.r[5] != null && g.l[5] != null) return g;
        Transform root = uc.animator.transform; g = new StabArmRig();
        for (int i = 0; i < 6; i++) { g.r[i] = FindDeep(root, SA_R[i]); g.l[i] = FindDeep(root, SA_L[i]); if (g.r[i] == null || g.l[i] == null) return null; }
        g.wr = FindDeep(root, "rig_weaponR"); g.wl = FindDeep(root, "rig_weaponL");
        var alls = new List<Transform>();
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("rig_") && !t.name.StartsWith("rig_tail") && !t.name.StartsWith("rig_weapon")) alls.Add(t);
        g.all = alls.ToArray(); g.allQ = new Quaternion[g.all.Length]; g.pelvis = FindDeep(root, "rig_pelvis");
        g.sp[0] = FindDeep(root, "rig_spine2"); g.sp[1] = FindDeep(root, "rig_spine3"); g.sp[2] = FindDeep(root, "rig_neck1");
        stabRigs[id] = g; return g;
    }

    // called from StabVariation (LaunchAction start) for every strike
    static void StabArmsLaunch(UnitController uc)
    {
        if (saFailed || System.IO.File.Exists(PersonaDir + "disable_stab_arms.txt")) return;
        try
        {
            if (FindDeep(uc.animator.transform, "rig_RArm21") == null) { saFailed = true; Log("stab arms: Snikch's rig was not made posable at load, arm work off"); return; }   // v127: never mid-turn
            if (SaRig(uc) == null) { saFailed = true; Log("stab arms: arm bones not found, off"); return; }
            int per = Mathf.Max(1, uc.unit.AttackPerAction);
            saUnit = uc; saT0 = Time.time; saEndT = -1f; saStrike = uc.attackUsed; saFinal = uc.attackUsed >= per - 1; saSnap = true;
            SnCloakCalm(uc, 5f);
            Log("stab arms: strike " + (saStrike + 1) + "/" + per + (saFinal ? " finisher: both blades + tail" : saStrike % 2 == 0 ? " right blade" : " left blade"));
        }
        catch (Exception e) { saFailed = true; Debug.LogError("[Personae] stab arms launch: " + e); }
    }

    // v357: the cloak's cloth physics overshot on the lunge (a sharp black shard whipped out behind him for a few frames):
    // while a stab plays its swing is cut to 30%, with extra damping; restored 1 s after the last stab move ends
    static readonly Dictionary<int, float[]> snCloakOrig = new Dictionary<int, float[]>();
    static readonly Dictionary<int, float> snCloakDamp = new Dictionary<int, float>();
    static UnitController snCloakUnit; static float snCloakUntil;
    const float SN_CLOAK_STAB_SWING = 0.30f;
    static void SnCloakCalm(UnitController uc, float seconds)
    {
        try
        {
            if (uc == null || HasFile(SnikchDir + "disable_cloak_calm.txt")) return;
            if (snCloakUnit != null && snCloakUnit != uc) SnCloakRestore();
            Cloth[] cs = uc.GetComponentsInChildren<Cloth>(true); int n = 0;
            foreach (Cloth c in cs)
            {
                if (c == null) continue;
                ClothSkinningCoefficient[] k = c.coefficients; if (k == null || k.Length == 0) continue;
                int id = c.GetInstanceID(); float[] o;
                if (!snCloakOrig.TryGetValue(id, out o) || o.Length != k.Length) { o = new float[k.Length]; for (int j = 0; j < k.Length; j++) o[j] = k[j].maxDistance; snCloakOrig[id] = o; snCloakDamp[id] = c.damping; }
                for (int j = 0; j < k.Length; j++) k[j].maxDistance = o[j] * SN_CLOAK_STAB_SWING;
                c.coefficients = k; c.damping = Mathf.Max(snCloakDamp[id], 0.6f); n++;
            }
            if (snCloakUnit == null && n > 0) { Log("Snikch's cloak calmed for the stab (" + n + " cloth part(s), swing " + (int)(SN_CLOAK_STAB_SWING * 100) + "%)"); TestSeen("stab_cloak_calm"); }
            snCloakUnit = n > 0 ? uc : null; snCloakUntil = Mathf.Max(snCloakUntil, Time.time + seconds);
        }
        catch (Exception e) { Debug.LogError("[Personae] Snikch cloak calm: " + e); }
    }
    static void SnCloakRestore()
    {
        UnitController uc = snCloakUnit; snCloakUnit = null; snCloakUntil = 0f;
        if (uc == null) return;
        try
        {
            foreach (Cloth c in uc.GetComponentsInChildren<Cloth>(true))
            {
                if (c == null) continue; int id = c.GetInstanceID(); float[] o; if (!snCloakOrig.TryGetValue(id, out o)) continue;
                ClothSkinningCoefficient[] k = c.coefficients; if (k == null || k.Length != o.Length) continue;
                for (int j = 0; j < k.Length; j++) k[j].maxDistance = o[j];
                c.coefficients = k; float d; if (snCloakDamp.TryGetValue(id, out d)) c.damping = d;
            }
            Log("Snikch's cloak free again");
        }
        catch (Exception e) { Debug.LogError("[Personae] Snikch cloak restore: " + e); }
    }

    static float SaWeight(float t, bool fin)
    {
        float up0 = 0.06f, up1 = fin ? 0.30f : 0.24f, hold = fin ? 1.10f : 0.50f, down = fin ? 1.50f : 0.80f;
        if (t < up0) return 0f;
        if (t < up1) { float u = (t - up0) / (up1 - up0); return u * u * (3 - 2 * u); }
        if (t < hold) return 1f;
        if (t < down) { float u = 1 - (t - hold) / (down - hold); return u * u * (3 - 2 * u); }
        return -1f;
    }

    // the blade tip of the weapon hanging from a weapon bone: the far end of its mesh along its longest axis
    static Vector3 BladeTip(Transform wbone, Transform palm)
    {
        Vector3 best = wbone != null ? wbone.position : palm.position; float bd = -1f;
        if (wbone == null) return best;
        foreach (MeshFilter mf in wbone.GetComponentsInChildren<MeshFilter>(false))
        {
            if (mf == null || mf.sharedMesh == null) continue;
            Bounds b = mf.sharedMesh.bounds; Vector3 e = b.extents, c = b.center;
            for (int ax = 0; ax < 3; ax++)
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 p = c; p[ax] += s * e[ax];
                    Vector3 w = mf.transform.TransformPoint(p); float d = (w - palm.position).sqrMagnitude;
                    if (d > bd) { bd = d; best = w; }
                }
        }
        return best;
    }

    static void ArmReach(Transform[] a, Transform wbone, Vector3 target, float w)
    {
        // CCD over shoulder, elbow, wrist so the blade point reaches the target
        Transform[] j = { a[1], a[3], a[5] }; float[] gain = { 0.55f, 0.7f, 0.45f };
        for (int it = 0; it < 5; it++)
            for (int k = 2; k >= 0; k--)
            {
                Vector3 tip = BladeTip(wbone, a[5]);
                Vector3 v1 = tip - j[k].position, v2 = target - j[k].position;
                if (v1.sqrMagnitude < 1e-6f || v2.sqrMagnitude < 1e-6f) continue;
                j[k].rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(v1, v2), w * gain[k]) * j[k].rotation;
            }
    }

    // v344 (rule "the whole model, always"): the hips are held in the unit's own frame, rotation and position, not only
    // relative to their parent, so the game's attack clip cannot tip, spin or shift the whole skeleton under ours
    static void SaHipsSnap(UnitController uc, StabArmRig g)
    {
        if (g.pelvis == null) return;
        if (g.idleOk) { g.holdUQ = g.idleUQ; g.holdUP = g.idleUP; }
        else { g.holdUQ = Quaternion.Inverse(uc.transform.rotation) * g.pelvis.rotation; g.holdUP = uc.transform.InverseTransformPoint(g.pelvis.position); }
        if (!saHipsLogged) { saHipsLogged = true; Log("stab arms: Snikch's hips held in his own frame (whole model)"); TestSeen("stab_hips"); }
    }
    static bool saHipsLogged;
    static void SaHipsHold(UnitController uc, StabArmRig g, float w)
    {
        if (g.pelvis == null) return;
        g.pelvis.rotation = Quaternion.Slerp(g.pelvis.rotation, uc.transform.rotation * g.holdUQ, w);
        g.pelvis.position = Vector3.Lerp(g.pelvis.position, uc.transform.TransformPoint(g.holdUP), w);
    }

    static void HoldGuard(Transform[] a, Quaternion[] snap, float w)
    {
        for (int i = 0; i < 6; i++) a[i].localRotation = Quaternion.Slerp(a[i].localRotation, snap[i], w);
    }

    // v131: the arm work is no longer laid over the game's two-blade flurry. For each strike his upper body is held in
    // the guard he had when the strike began (spine, neck, the off arm), and the striking arm is driven on its own:
    // draw back, a fast straight thrust with the blade point into the victim, a twist, and out again; the spine lunges
    // into it, turning the striking shoulder forward. The finisher drives both blades in together (throat and ribs).
    // v138: his combat-stance guard, learned from the game's own ska_dw_cqc_idle while he stands engaged. v134 copied
    // whatever pose he had when the strike began, and by then the game's clip had already raised his arm: he stood
    // frozen with the blade overhead for three seconds. Every strike now starts from, and returns to, this guard.
    static float saIdleNextLook; static bool loggedCqc;
    static void SaLearnGuard(UnitController uc)
    {
        if (uc.unit == null || !IsSnikch(uc.unit) || uc.animator == null) return;
        StabArmRig g;
        if (!stabRigs.TryGetValue(uc.GetInstanceID(), out g))
        {
            if (Time.time < saIdleNextLook) return;
            saIdleNextLook = Time.time + 1f;
            if (FindDeep(uc.animator.transform, "rig_RArm21") == null) return;
            g = SaRig(uc); if (g == null) return;
        }
        string c = TopClip(uc.animator);
        bool cqc = c == "ska_dw_cqc_idle";
        // the combat guard is best; his ordinary stance stands in until he has been seen in one
        if (uc.animator.IsInTransition(0) || !(cqc || (c == "ska_dw_idle" && !g.idleCqc))) return;
        g.idleCqc |= cqc;
        if (g.idleQ == null) g.idleQ = new Quaternion[g.all.Length];
        for (int i = 0; i < g.all.Length; i++) if (g.all[i] != null) g.idleQ[i] = g.all[i].localRotation;
        if (g.pelvis != null) { g.idleP = g.pelvis.localPosition; g.idleUQ = Quaternion.Inverse(uc.transform.rotation) * g.pelvis.rotation; g.idleUP = uc.transform.InverseTransformPoint(g.pelvis.position); }
        if (!g.idleOk || (cqc && !loggedCqc)) { g.idleOk = true; if (cqc) loggedCqc = true; Log("stab arms: learned Snikch's " + (cqc ? "combat guard" : "stance") + " (" + g.all.Length + " bones)"); }
    }

    static void StabArmsLateUpdate(UnitController uc)
    {
        if (snCloakUnit != null && Time.time > snCloakUntil && saUnit == null && zsUnit == null) SnCloakRestore();
        if (saFailed) return;
        if (saUnit == null) { SaLearnGuard(uc); return; }
        if (uc != saUnit) return;
        StabArmRig g = SaRig(uc); if (g == null) { saUnit = null; return; }
        if (saSnap)
        {
            saSnap = false;
            for (int i = 0; i < g.all.Length; i++) g.allQ[i] = g.idleOk ? g.idleQ[i] : g.all[i].localRotation;
            if (g.pelvis != null) { g.pelvisP = g.idleOk ? g.idleP : g.pelvis.localPosition; SaHipsSnap(uc, g); }
            // the guard arms and spine come from the same pose (the whole body is set to it first, below)
            var keep = new Quaternion[g.all.Length];
            for (int i = 0; i < g.all.Length; i++) { keep[i] = g.all[i].localRotation; g.all[i].localRotation = g.allQ[i]; }
            for (int i = 0; i < 6; i++) { g.sr[i] = g.r[i].localRotation; g.sl[i] = g.l[i].localRotation; }
            for (int i = 0; i < 3; i++) if (g.sp[i] != null) g.ss[i] = g.sp[i].localRotation;
            for (int i = 0; i < g.all.Length; i++) g.all[i].localRotation = keep[i];
            if (saStrike == 0) Log("stab arms: striking from " + (g.idleOk ? "his learned combat guard" : "the pose he had (no guard learned yet)"));
        }
        float t = Time.time - saT0;
        float len = saFinal ? 1.6f : 1.0f;
        // v134: hold until the game's attack clip is over (its spins and leaps no longer show), then ease out
        if (saEndT < 0f && t > len && (TopClip(uc.animator).Contains("idle") || t > 3.0f)) saEndT = t;
        if (saEndT >= 0f && t - saEndT > 0.25f) { saUnit = null; return; }
        UnitController v = uc.defenderCtrlr ?? stabVictim;
        if (v == null) return;
        // overall hold of the guard: in fast, out at the end
        float hw = Mathf.Clamp01(t / 0.08f) * (saEndT >= 0f ? Mathf.Clamp01(1f - (t - saEndT) / 0.25f) : 1f); hw = hw * hw * (3 - 2 * hw);
        // the thrust curve: 0 = guard, -0.25 = drawn back, 1 = blade in
        float th;
        float a0 = saFinal ? 0.12f : 0.08f, a1 = saFinal ? 0.30f : 0.20f, a2 = saFinal ? 0.42f : 0.30f, a3 = saFinal ? 1.05f : 0.55f, a4 = saFinal ? 1.40f : 0.85f;
        if (t < a0) th = 0f;
        else if (t < a1) { float u = (t - a0) / (a1 - a0); th = -0.25f * u * u * (3 - 2 * u); }
        else if (t < a2) { float u = (t - a1) / (a2 - a1); th = Mathf.Lerp(-0.25f, 1f, u * u); }          // accelerating straight in
        else if (t < a3) th = 1f;
        else if (t < a4) { float u = (t - a3) / (a4 - a3); th = 1f - u * u * (3 - 2 * u); }
        else th = 0f;
        Transform kt = uc.transform;
        Collider col = v.GetComponent<Collider>();
        Vector3 chest = col != null ? col.bounds.center : v.transform.position + Vector3.up * 0.8f;
        float ext = col != null ? col.bounds.extents.y : 0.8f;
        Vector3 toV = chest - kt.position; toV.y = 0f; Vector3 fwd = toV.sqrMagnitude > 1e-4f ? toV.normalized : kt.forward;
        bool right = saStrike % 2 == 0;
        // 0) v134: the whole body (legs, hips, everything but the tail) stays in the guard it had as the strike began
        for (int i = 0; i < g.all.Length; i++) if (g.all[i] != null) g.all[i].localRotation = Quaternion.Slerp(g.all[i].localRotation, g.allQ[i], hw);
        SaHipsHold(uc, g, hw);   // v344: the whole model: hips in his own frame (the game's clip cannot tip or shift him)
        // 1) hold the guard: spine, neck and both arms as they were when the strike began
        for (int i = 0; i < 3; i++) if (g.sp[i] != null) g.sp[i].localRotation = Quaternion.Slerp(g.sp[i].localRotation, g.ss[i], hw);
        HoldGuard(g.r, g.sr, hw); HoldGuard(g.l, g.sl, hw);
        // 2) the lunge: lean in and turn the striking shoulder forward
        float lunge = Mathf.Max(0f, th) * hw;
        if (g.pelvis != null) g.pelvis.position += fwd * (saFinal ? 0.22f : 0.15f) * lunge;   // a short step in
        if (g.sp[0] != null)
        {
            float yaw = saFinal ? 0f : (right ? -16f : 16f);
            g.sp[0].rotation = Quaternion.AngleAxis(yaw * lunge, Vector3.up) * Quaternion.AngleAxis((saFinal ? 16f : 11f) * lunge, Vector3.Cross(Vector3.up, fwd)) * g.sp[0].rotation;
        }
        // v138: alive in the guard while the game's clip plays out: he breathes, crouched, blades ready
        if (g.sp[0] != null && t > len * 0.8f)
        {
            float br = Mathf.Sin((t - len) * 2f * Mathf.PI * 0.7f) * 2.2f * hw;
            g.sp[0].rotation = Quaternion.AngleAxis(br, Vector3.Cross(Vector3.up, fwd)) * g.sp[0].rotation;
            if (g.sp[2] != null) g.sp[2].rotation = Quaternion.AngleAxis(-br * 0.6f, Vector3.Cross(Vector3.up, fwd)) * g.sp[2].rotation;
        }
        if (Mathf.Abs(th) < 1e-3f) return;
        // 3) the striking arm(s)
        if (saFinal)
        {
            Thrust(g.r, g.wr, chest + Vector3.up * ext * 0.35f, fwd, th, hw, true);
            Thrust(g.l, g.wl, chest - Vector3.up * ext * 0.15f, fwd, th, hw, false);
        }
        else if (right) Thrust(g.r, g.wr, chest + Vector3.up * ext * 0.1f, fwd, th, hw, true);
        else Thrust(g.l, g.wl, chest, fwd, th, hw, false);
    }

    // one blade: the paw travels from its guard spot, back, then straight at the victim so the blade point goes in
    static void Thrust(Transform[] a, Transform wbone, Vector3 aim, Vector3 fwd, float th, float w, bool rightArm)
    {
        Transform up = a[1], fore = a[3], palm = a[5];
        Vector3 guard = palm.position;                          // where the guard pose holds the paw this frame
        Vector3 tip = BladeTip(wbone, palm); float blade = Mathf.Clamp((tip - palm.position).magnitude, 0.15f, 0.9f);
        Vector3 inDir = (aim - up.position).normalized;
        Vector3 entry = aim - inDir * blade * 0.55f;            // the paw stops with the blade half in
        Vector3 target = th < 0f ? guard - fwd * 0.16f * (-th / 0.25f) : Vector3.Lerp(guard, entry, th);
        // the elbow keeps bending the way it does in his guard, out to the side and down
        Vector3 side = Vector3.Cross(Vector3.up, fwd) * (rightArm ? -1f : 1f);
        Vector3 pole = fore.position + side * 0.25f - Vector3.up * 0.2f;
        TwoBoneIK(up, fore, palm, target, pole, w);
        // the blade points at the victim as it goes in, the paw turning a little as it bites
        if (th > 0f)
        {
            Vector3 bd = BladeTip(wbone, palm) - palm.position, want = aim - palm.position;
            if (bd.sqrMagnitude > 1e-6f && want.sqrMagnitude > 1e-6f)
                palm.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(bd, want), Mathf.Clamp01(th) * w) * palm.rotation;
            if (th >= 0.999f) palm.rotation = Quaternion.AngleAxis(25f * w * (rightArm ? 1f : -1f), want.normalized) * palm.rotation;
        }
    }

    static void TwoBoneIK(Transform A, Transform B, Transform C, Vector3 T, Vector3 pole, float w)
    {
        Vector3 a = A.position, b = B.position, c = C.position;
        float la = (b - a).magnitude, lb = (c - b).magnitude; if (la < 1e-4f || lb < 1e-4f) return;
        Vector3 at = T - a; float d = Mathf.Clamp(at.magnitude, Mathf.Abs(la - lb) + 1e-3f, la + lb - 1e-3f);
        Vector3 dir = at.normalized;
        Vector3 pp = pole - a; Vector3 perp = pp - Vector3.Dot(pp, dir) * dir;
        if (perp.sqrMagnitude < 1e-6f) { perp = (b - a) - Vector3.Dot(b - a, dir) * dir; if (perp.sqrMagnitude < 1e-6f) return; }
        perp.Normalize();
        float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f), sinA = Mathf.Sqrt(1f - cosA * cosA);
        Vector3 wantB = a + dir * la * cosA + perp * la * sinA;
        A.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(b - a, wantB - a), w) * A.rotation;
        b = B.position; c = C.position;
        B.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(c - b, (a + dir * d) - b), w) * B.rotation;
    }
}
