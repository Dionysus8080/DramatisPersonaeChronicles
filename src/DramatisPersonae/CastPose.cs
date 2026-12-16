// v277: casting poses of their own, laid over the game's cast animation after the animator each frame.
//   Skrolk reads from the Liber Bubonicus: the left paw reaches over his shoulder to the book strapped on his back,
//     and the book comes off his back (only one copy on him); it is unbuckled and falls open in his paw. He hunches
//     over the pages and his head follows the lines while the pages glow sickly green. On the spell's release he
//     looks up at his mark and thrusts the open book at it. Then he shuts the book and puts it back on his back.
//   Thanquol takes a pinch of warpstone snuff: paw to snout, a sharp snort that jerks his head back, a green puff,
//     his eyes burning. Then the left claw is flung at the target and the staff goes up over his head, trembling with
//     the power. On the release he slams the staff forward and down, leaning into it.
// The rigs are made posable while the battle loads (as Snikch's and Kratch's are), with a crash marker per Persona.
// Switches: thanquol/disable_cast_pose.txt, skrolk/disable_cast_pose.txt.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    const string CP_GUARD_TAG = "v277";
    // the open book's frame in the left palm's bone space (from skrolk/look/book_cast.py)
    static readonly Vector3 CP_PAGE_N = new Vector3(0.2551f, -0.9669f, -0.0049f);
    static readonly Vector3 CP_SPINE = new Vector3(-0.9668f, -0.2552f, 0.0154f);
    static readonly Vector3 CP_CENTRE = new Vector3(-0.0685f, 0.0061f, -0.0054f);
    const int CP_FRAMES = 6;          // skrolk_book_0 (shut, as on his back) .. skrolk_book_5 (open)
    const int CP_BACK_BOOK_VERTS = 120;   // the book's own vertices in each half of the back part (the rest are straps)

    class CpRig { public Transform[] r = new Transform[6], l = new Transform[6]; public Transform neck, head, mouth, sp3, wr; }
    static readonly Dictionary<int, CpRig> cpRigs = new Dictionary<int, CpRig>();
    static readonly Dictionary<Mesh, Mesh> castOrig = new Dictionary<Mesh, Mesh>();   // Skrolk's dressed parts -> the game's
    static readonly Dictionary<string, bool> cpGuardChecked = new Dictionary<string, bool>();
    static readonly HashSet<string> cpOff = new HashSet<string>();
    static UnitController cpUnit; static bool cpSkrolk; static float cpT0, cpRelT, cpEndT; static int cpLogs;
    static GameObject cpBook; static MeshFilter cpBookMf; static int cpFrame = -1; static Mesh[] cpBookMeshes;
    static SkinnedMeshRenderer cpBack; static Mesh cpBackFull; static readonly Dictionary<Mesh, Mesh> cpNoBook = new Dictionary<Mesh, Mesh>();
    static readonly List<SkinnedMeshRenderer> cpHidden = new List<SkinnedMeshRenderer>();
    static Light cpLight; static bool cpSwapped, cpPuff, cpSlam, cpOpenFx;
    static AudioClip cpSniffClip, cpPageClip;

    static string CpKey(Unit u) { return IsSkrolk(u) ? "skrolk" : IsThanquol(u) ? "thanquol" : null; }
    static string CpDir(string key) { return key == "skrolk" ? SkrolkDir : ThanquolDir; }
    static bool CastPoseOn(Unit u)
    {
        string k = CpKey(u); if (k == null || cpOff.Contains(k)) return false;
        if (HasFile(CpDir(k) + "disable_cast_pose.txt")) { cpOff.Add(k); Log("cast pose: " + k + " off by disable_cast_pose.txt"); return false; }
        return true;
    }

    // ---- at battle load (BattleDress): made posable once, never mid-turn
    static bool CastDeopt(UnitController uc)
    {
        Animator an = uc.animator; if (an == null || an.avatar == null) return false;
        Transform root = an.transform;
        if (FindDeep(root, "rig_LArm21") != null) return true;
        string key = CpKey(uc.unit), guard = CpDir(key) + "cast_crash_guard.txt";
        if (!cpGuardChecked.ContainsKey(key))
        {
            cpGuardChecked[key] = true;
            string prev = null; try { if (HasFile(guard)) prev = System.IO.File.ReadAllText(guard); } catch { }
            if (prev != null && prev.Contains(CP_GUARD_TAG)) { cpOff.Add(key); Log("cast pose: the last de-optimize of " + key + " crashed the game, off (delete " + key + "/cast_crash_guard.txt to retry)"); return false; }
        }
        try { System.IO.File.WriteAllText(guard, CP_GUARD_TAG + ": the rig was being de-optimized for the casting pose when the game stopped.\n"); } catch { }
        var swapped = new List<KeyValuePair<SkinnedMeshRenderer, Mesh>>();
        foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh o;
            if (r == null || r.sharedMesh == null) continue;
            if ((castOrig.TryGetValue(r.sharedMesh, out o) || augOrig.TryGetValue(r.sharedMesh, out o)) && o != null)
            { swapped.Add(new KeyValuePair<SkinnedMeshRenderer, Mesh>(r, r.sharedMesh)); r.sharedMesh = o; }
        }
        var hung = UnhangAll(uc, root);
        Log("cast pose: de-optimizing " + key + " with " + swapped.Count + " part(s) put back, " + hung.Count + " attachment(s) off");
        AnimatorUtility.DeoptimizeTransformHierarchy(an.gameObject);
        PartsBackOn(swapped);
        HangBack(uc, root, hung);
        try { System.IO.File.Delete(guard); } catch { }
        bool ok = FindDeep(root, "rig_LArm21") != null;
        Log("cast pose: " + key + "'s rig de-optimized (" + (ok ? "ok" : "FAILED") + ")");
        if (!ok) cpOff.Add(key);
        return ok;
    }

    static CpRig CpRigFor(UnitController uc)
    {
        CpRig g; int id = uc.GetInstanceID();
        if (cpRigs.TryGetValue(id, out g) && g.l[5] != null && g.head != null) return g;
        Transform root = uc.animator.transform; g = new CpRig();
        for (int i = 0; i < 6; i++) { g.r[i] = FindDeep(root, SA_R[i]); g.l[i] = FindDeep(root, SA_L[i]); if (g.r[i] == null || g.l[i] == null) return null; }
        g.neck = FindDeep(root, "rig_neck1"); g.head = FindDeep(root, "rig_head"); g.mouth = FindDeep(root, "rig_mouth");
        g.sp3 = FindDeep(root, "rig_spine3"); g.wr = FindDeep(root, "rig_weaponR");
        if (g.neck == null || g.head == null || g.sp3 == null) return null;
        cpRigs[id] = g; return g;
    }

    // ---- from OnActivate: a spell is being cast
    static void CastPoseStart(ActionStatus action, UnitController owner)
    {
        if (action == null || owner == null || owner.unit == null || action.skillData == null) return;
        if (action.skillData.SpellTypeId == SpellTypeId.NONE) return;
        if (!(IsSkrolk(owner.unit) || IsThanquol(owner.unit)) || !CastPoseOn(owner.unit)) return;
        if (owner.animator == null || FindDeep(owner.animator.transform, "rig_LArm21") == null) { if (cpLogs++ < 3) Log("cast pose: rig not posable (not made so at load), skipped"); return; }
        if (CpRigFor(owner) == null) { cpOff.Add(CpKey(owner.unit)); Log("cast pose: bones not found, off"); return; }
        if (cpUnit != null) CastRestore();
        cpUnit = owner; cpSkrolk = IsSkrolk(owner.unit); cpT0 = Time.time; cpRelT = -1f; cpEndT = -1f;
        cpGo = false; cpStartClip = owner.animator != null ? TopClip(owner.animator) : "";   // v337: the clock starts when he really casts
        if (cpStartClip.Length > 0 && !cpStartClip.ToLower().Contains("idle")) cpGo = true;   // already in his casting clip: start now
        Log("cast pose: chosen during clip " + cpStartClip + (cpGo ? ", starts now" : ", waits for the cast"));
        cpStanceB.Clear(); cpStanceQ.Clear(); cpHoldB.Clear(); cpHoldQ.Clear();
        if (!cpGo) CpTakeStance(owner);   // v346: still in his idle: this is the stance he casts in
        cpSwapped = false; cpPuff = false; cpSlam = false; cpOpenFx = false; cpFrame = -1;
        Log("cast pose: " + (cpSkrolk ? "Skrolk reaches for the Liber" : "Thanquol takes his snuff") + " (spell " + B((int)action.skillData.Id) + ")");
        if (cpSkrolk) CLog(CN(owner) + " unbuckles the Liber Bubonicus from his back and reads the rot aloud.", owner);
        else CLog(CN(owner) + " snorts a pinch of raw warpstone. His eyes burn green.", owner);
    }

    // ---- from SpellCurse.Enter: the spell is released
    static void CastPoseLands(UnitController uc)
    {
        if (uc != null && uc == cpUnit && cpGo && cpRelT < 0f) cpRelT = Time.time - cpT0;
    }

    static Vector3 CpTarget(UnitController uc)
    {
        try { if (uc.defenders != null && uc.defenders.Count > 0 && uc.defenders[0] != null && uc.defenders[0] != uc) return uc.defenders[0].transform.position + Vector3.up * 0.9f; } catch { }
        if (uc.currentSpellTargetPosition != Vector3.zero) return uc.currentSpellTargetPosition + Vector3.up * 0.5f;
        return uc.transform.position + uc.transform.forward * 4f + Vector3.up * 0.9f;
    }
    static float CpSm(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }

    // ---- after the animator, every frame
    // v332: the pose is laid on top of the animator's pose. On a frame where the animator did not write the bones again
    // (or the hook ran twice), the last frame's pose was posed once more and then snapped back: the jitter.
    // So each frame starts from the animator's own pose, never from our own.
    static readonly Dictionary<Transform, Quaternion> cpAnim = new Dictionary<Transform, Quaternion>(), cpWrote = new Dictionary<Transform, Quaternion>();
    static bool cpGo; static string cpStartClip = "";
    static int cpLastFrame = -1, cpStale; static bool cpStaleLogged;
    static IEnumerable<Transform> CpBones(CpRig g)
    {
        for (int i = 0; i < 6; i++) { yield return g.r[i]; yield return g.l[i]; }
        yield return g.neck; yield return g.head; yield return g.sp3; yield return g.mouth; yield return g.wr;
    }
    // v346: every held bone is tracked (not only the arms and head): on a frame the animator skipped, a bone of ours
    // still held our own last pose, and the turns laid on it (spine, hips) doubled: the flicker
    static readonly List<Transform> cpTracked = new List<Transform>();
    static IEnumerable<Transform> CpTracked(CpRig g)
    {
        if (cpHoldB.Count == 0) return CpBones(g);
        if (cpTracked.Count == 0) { cpTracked.AddRange(cpHoldB); foreach (Transform b in CpBones(g)) if (b != null && !cpTracked.Contains(b)) cpTracked.Add(b); }
        return cpTracked;
    }
    static void CpFromAnimator(CpRig g)
    {
        foreach (Transform b in CpTracked(g))
        {
            if (b == null) continue;
            Quaternion w, a;
            if (cpWrote.TryGetValue(b, out w) && cpAnim.TryGetValue(b, out a) && Quaternion.Angle(b.localRotation, w) < 0.01f)
            { b.localRotation = a; cpStale++; }      // the animator left our pose there: start from its pose again
            else cpAnim[b] = b.localRotation;        // a fresh animator pose
        }
    }
    static void CpRemember(CpRig g)
    {
        foreach (Transform b in CpTracked(g)) if (b != null) cpWrote[b] = b.localRotation;
    }
    // v334b: his upper body is held in the pose he had when the cast began (his stance), weighted in and out with the
    // read: only our own motion shows, never the game's casting gesture underneath (it made his head wobble)
    static readonly List<Transform> cpHoldB = new List<Transform>(); static readonly List<Quaternion> cpHoldQ = new List<Quaternion>();
    static Transform cpPelvis; static Quaternion cpPelvisQ; static Vector3 cpPelvisP;
    static readonly List<Transform> cpStanceB = new List<Transform>(); static readonly List<Quaternion> cpStanceQ = new List<Quaternion>();
    static Quaternion cpStancePQ; static Vector3 cpStancePP;
    static readonly List<Transform> cpWpnB = new List<Transform>(); static readonly List<Quaternion> cpWpnQ = new List<Quaternion>(); static readonly List<Vector3> cpWpnP = new List<Vector3>();
    static void CpWholeSkeleton(UnitController uc, List<Transform> into)
    {
        into.Clear();
        foreach (Transform b in uc.animator.transform.GetComponentsInChildren<Transform>(true))
        {
            string n = b.name.ToLower();
            if (!n.StartsWith("rig_") || n.StartsWith("rig_tail") || n.StartsWith("rig_weapon") || n.Contains("staff") || n.Contains("chain")
                || n.Contains("bell") || n.Contains("link") || n.Contains("censer") || n.Contains("cloth") || n == "rig_pelvis") continue;
            bool underWeapon = false;
            for (Transform p = b.parent; p != null && p != uc.animator.transform; p = p.parent) if (p.name.ToLower().StartsWith("rig_weapon") || p.name.ToLower().StartsWith("rig_tail")) { underWeapon = true; break; }
            if (!underWeapon) into.Add(b);
        }
    }
    // v346: his stance, taken when the spell is chosen (he is still in his idle)
    static void CpTakeStance(UnitController uc)
    {
        cpStanceB.Clear(); cpStanceQ.Clear();
        try
        {
            CpWholeSkeleton(uc, cpStanceB);
            foreach (Transform b in cpStanceB) cpStanceQ.Add(b.localRotation);
            // v362: Thanquol's weapon bones too (the staff rides rig_weaponR): the game's sheathe swung it over his back
            cpWpnB.Clear(); cpWpnQ.Clear(); cpWpnP.Clear();
            if (!IsSkrolk(uc.unit))
                foreach (string wn in new[] { "rig_weaponR", "rig_weaponL" })
                { Transform wb = FindDeep(uc.animator.transform, wn); if (wb != null) { cpWpnB.Add(wb); cpWpnQ.Add(wb.localRotation); cpWpnP.Add(wb.localPosition); } }
            Transform pv = FindDeep(uc.animator.transform, "rig_pelvis");
            if (pv != null) { cpStancePQ = Quaternion.Inverse(uc.transform.rotation) * pv.rotation; cpStancePP = uc.transform.InverseTransformPoint(pv.position); }
        }
        catch (Exception e) { cpStanceB.Clear(); cpStanceQ.Clear(); Log("cast pose: stance not taken: " + e.Message); }
    }
    static void CpHold(UnitController uc, CpRig g, float w)
    {
        if (cpHoldB.Count == 0)
        {
            // v346: the whole skeleton (every rig bone but the tail and what hangs from the weapon), in the stance he had
            // when the spell was chosen (his idle), not the first frame of the game's sheathe/cast clip
            bool fromIdle = cpStanceB.Count > 0;
            if (fromIdle) { cpHoldB.AddRange(cpStanceB); cpHoldQ.AddRange(cpStanceQ); }
            else { CpWholeSkeleton(uc, cpHoldB); foreach (Transform b in cpHoldB) cpHoldQ.Add(b.localRotation); }
            cpPelvis = FindDeep(uc.animator.transform, "rig_pelvis");
            if (cpPelvis != null)
            {
                if (fromIdle) { cpPelvisQ = cpStancePQ; cpPelvisP = cpStancePP; }
                else { cpPelvisQ = Quaternion.Inverse(uc.transform.rotation) * cpPelvis.rotation; cpPelvisP = uc.transform.InverseTransformPoint(cpPelvis.position); }
            }
            cpTracked.Clear();
            Log("cast pose: " + (cpSkrolk ? "Skrolk" : "Thanquol") + " held in his stance, hips in his own frame" + (cpPelvis != null ? "" : " (no hips found)") + " (" + cpHoldB.Count + " bones, whole skeleton, stance from " + (fromIdle ? "his idle " + cpStartClip : "the cast's first frame") + ")"); TestSeen("cast_hold");
        }
        if (cpPelvis != null)
        {
            cpPelvis.rotation = Quaternion.Slerp(cpPelvis.rotation, uc.transform.rotation * cpPelvisQ, w);
            cpPelvis.position = Vector3.Lerp(cpPelvis.position, uc.transform.TransformPoint(cpPelvisP), w);
        }
        for (int i = 0; i < cpHoldB.Count; i++) if (cpHoldB[i] != null) cpHoldB[i].localRotation = Quaternion.Slerp(cpHoldB[i].localRotation, cpHoldQ[i], w);
        for (int i = 0; i < cpWpnB.Count; i++) if (cpWpnB[i] != null)
        {   // v362: the staff stays in his paw as it was in his stance (our gesture then turns the paw)
            cpWpnB[i].localRotation = Quaternion.Slerp(cpWpnB[i].localRotation, cpWpnQ[i], w);
            cpWpnB[i].localPosition = Vector3.Lerp(cpWpnB[i].localPosition, cpWpnP[i], w);
        }
    }
    // v361: hook, SpellCasting.Enter start: the cast begins here, before the game plays its sequence, so the pose holds
    // every bone from the very first frame; no vanilla casting frame is ever drawn (the clip-watching start stays as a fallback)
    public static void CastPoseGo(UnitController uc)
    {
        try
        {
            if (uc == null || uc != cpUnit || cpGo) return;
            cpGo = true; cpT0 = Time.time; cpRelT = -1f;
            Log("cast pose: takes " + (cpSkrolk ? "Skrolk" : "Thanquol") + " as the spell is cast, before the game's cast clip"); TestSeen("cast_early_start");
        }
        catch { }
    }
    // v360: the game's sheathe/cast clip was only noticed once it led the blend (TopClip), so for most of a second its
    // deep bow and the staff swung over his back showed before our pose took him. Now any layer, current or next
    // state, with a clip other than his stance clip (idle, turning or stepping aside) at even a sliver of weight starts it.
    static string CpCastClip(Animator an)
    {
        try
        {
            for (int l = 0; l < an.layerCount; l++)
            {
                foreach (AnimatorClipInfo[] set in new[] { an.GetCurrentAnimatorClipInfo(l), an.GetNextAnimatorClipInfo(l) })
                    foreach (AnimatorClipInfo c in set)
                    {
                        if (c.clip == null || c.weight < 0.02f) continue;
                        string n = c.clip.name, lo = n.ToLower();
                        if (n == cpStartClip || lo.Contains("idle") || lo.Contains("turn") || lo.Contains("walk") || lo.Contains("run") || lo.Contains("strafe")) continue;
                        return n + " (layer " + l + ", weight " + c.weight.ToString("0.00") + ")";
                    }
            }
        }
        catch { }
        return "";
    }
    static bool CastPoseLateUpdate(UnitController uc)
    {
        if (cpUnit == null || uc != cpUnit) return false;
        if (Time.frameCount == cpLastFrame) return true;   // once a frame only
        cpLastFrame = Time.frameCount;
        CpRig g = CpRigFor(uc);
        if (!cpGo)
        {   // v337: chosen is not cast: wait (while the player aims) until his casting clip begins
            string c = uc.animator != null ? CpCastClip(uc.animator) : "";   // v360: the first trace of the cast clip, not once it leads the blend
            if (c.Length > 0) { cpGo = true; cpT0 = Time.time; cpRelT = -1f; Log("cast pose: starts with his clip " + c); TestSeen("cast_early_start"); }
            else if (Time.time - cpT0 > 30f || (uc.unit != null && uc.unit.Status == UnitStateId.OUT_OF_ACTION)) { CastRestore(); return false; }
            else return false;
        }
        if (g != null) CpFromAnimator(g);
        float t = Time.time - cpT0;
        if (g == null || uc.unit == null || uc.unit.Status == UnitStateId.OUT_OF_ACTION || t > 9.5f) { CastRestore(); return false; }
        // when it ends: after the release, once the game's cast clip is over; without a release, once he is idle again
        if (cpEndT < 0f)
        {
            bool idle = uc.animator != null && TopClip(uc.animator).ToLower().Contains("idle");
            if (!cpSkrolk)
            {   // v362: the game's cast clip (sheathe, cast, unsheathe) runs about 5 s, far past our snuff and slam; letting go at
                // 2.6 s showed its deep bow and its own staff raise after ours. He now stays held in his stance until no
                // trace of the cast clip is left on any layer (8 s at most)
                bool over = idle && (uc.animator == null || CpCastClip(uc.animator).Length == 0);
                if ((cpRelT >= 0f && t > cpRelT + 0.9f && over) || t > 8f) { cpEndT = t; Log("cast pose: Thanquol let go after " + t.ToString("0.0") + " s (" + (over ? "the game's cast is over" : "time limit") + ")"); TestSeen("cast_hold_to_end"); }
            }
            else if ((cpRelT >= 0f && t > cpRelT + 0.9f && idle) || (cpRelT >= 0f && t > cpRelT + 1.6f) || (cpRelT < 0f && t > 2.0f && idle) || t > 4f) cpEndT = t;   // v337: never held up for long
        }
        float w = CpSm(t / 0.15f);
        float done = 0f;
        if (cpEndT >= 0f)
        {
            float outAt = cpEndT + (cpSkrolk ? 0.65f : 0f);
            done = CpSm((t - outAt) / 0.35f);
            if (t > outAt + 0.35f) { CastRestore(); return false; }
        }
        w *= 1f - done;
        Vector3 fwd = uc.transform.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, fwd), up = Vector3.up;
        Vector3 tgt = CpTarget(uc);
        CpHold(uc, g, w);   // v334b/v336: the game's own cast clip never plays through ours (both casters)
        if (cpSkrolk) SkrolkReads(uc, g, t, w, fwd, right, up, tgt); else ThanquolSnuff(uc, g, t, w, fwd, right, up, tgt);
        CpRemember(g);
        if (cpStale > 0 && t > 1f && !cpStaleLogged) { cpStaleLogged = true; Log("cast pose: " + cpStale + " frame bone(s) re-based on the animator pose (no jitter)"); TestSeen("cast_rebase"); }
        return true;
    }

    // rotate a bone about a world axis, weighted
    static void CpTurn(Transform b, Vector3 axis, float deg) { if (b != null && Mathf.Abs(deg) > 1e-3f) b.rotation = Quaternion.AngleAxis(deg, axis) * b.rotation; }
    static void CpHead(CpRig g, Vector3 right, Vector3 up, float pitch, float yaw)
    {
        CpTurn(g.neck, up, yaw * 0.5f); CpTurn(g.neck, right, pitch * 0.55f);
        CpTurn(g.head, up, yaw * 0.5f); CpTurn(g.head, right, pitch * 0.45f);
    }
    static float CpYawTo(Transform from, Vector3 fwd, Vector3 at, float clamp)
    {
        Vector3 d = at - from.position; d.y = 0f; if (d.sqrMagnitude < 1e-4f) return 0f;
        float a = Vector3.Angle(fwd, d) * Mathf.Sign(Vector3.Dot(Vector3.up, Vector3.Cross(fwd, d)));
        return Mathf.Clamp(a, -clamp, clamp);
    }

    // ================================================================ Skrolk
    static void SkrolkReads(UnitController uc, CpRig g, float t, float w, Vector3 fwd, Vector3 right, Vector3 up, Vector3 tgt)
    {
        Transform up1 = g.l[1], fore = g.l[3], palm = g.l[5];
        // v345: he stands up out of his hunch to read, so the book has room in front of him at arm's length
        float stand = CpSm(t / 0.40f) * (cpEndT >= 0f ? 1f - CpSm((t - cpEndT - 0.1f) / 0.4f) : 1f) * w;
        Transform sp1 = FindDeep(uc.animator.transform, "rig_spine1"), sp2 = FindDeep(uc.animator.transform, "rig_spine2");
        CpTurn(sp1, right, -12f * stand); CpTurn(sp2, right, -10f * stand); CpTurn(g.sp3, right, -6f * stand);
        Vector3 backPt = g.sp3.position - fwd * 0.17f + up * 0.12f - right * 0.06f;           // the book's top edge, over his left shoulder
        Vector3 readPt = g.neck.position + fwd * 0.36f - up * 0.36f - right * 0.06f;          // v345: chest high at arm's length, below his eyes
        Vector3 eye = g.head.position + fwd * 0.05f;
        float reach = CpSm(t / 0.30f), bring = CpSm((t - 0.32f) / 0.40f), read = CpSm((t - 0.60f) / 0.30f);
        if (cpRelT < 0f && t > 1.35f) cpRelT = t;   // v337: his release was never heard of for every spell: after the read he thrusts the book anyway
        float rel = cpRelT >= 0f ? t - cpRelT : -1f;
        float thrust = rel >= 0f ? CpSm(rel / 0.14f) * (1f - CpSm((rel - 0.55f) / 0.35f)) : 0f;
        float shut = cpEndT >= 0f ? CpSm((t - cpEndT) / 0.25f) : 0f, stow = cpEndT >= 0f ? CpSm((t - cpEndT - 0.2f) / 0.30f) : 0f;

        // the book changes hands: off his back into the paw, and back at the end (one book, never two)
        if (!cpSwapped && t >= 0.30f && cpEndT < 0f) { if (SkrolkBookOut(uc, palm)) cpSwapped = true; }
        if (cpSwapped && cpEndT >= 0f && t >= cpEndT + 0.48f) { SkrolkBookBack(); cpSwapped = false; }
        if (cpSwapped) foreach (var hr in cpHidden) if (hr != null && hr.enabled) hr.enabled = false;   // v334: kept away all through the read
        if (cpSwapped && cpBack != null && cpBackFull != null) { Mesh nb = NoBookMesh(cpBackFull); if (nb != null && cpBack.sharedMesh != nb) cpBack.sharedMesh = nb; }

        // opening: shut as it comes off his back, falling open on the way to his snout; shut again before it goes back
        if (cpSwapped)
        {
            float open = CpSm((t - 0.42f) / 0.38f) * (1f - shut);
            SkrolkBookFrame(Mathf.RoundToInt(open * (CP_FRAMES - 1)));
            if (!cpOpenFx && open > 0.9f)
            {
                cpOpenFx = true;
                if (cpPageClip == null) cpPageClip = MakePages();
                NurglePlay(cpPageClip, readPt, uc, 0.7f, UnityEngine.Random.Range(0.92f, 1.05f));
                Fx("fx_skill_death_stench_effect_01", readPt + up * 0.1f);
            }
        }

        // where the paw goes
        Vector3 hold = readPt;   // v345: the book stays open in his paw; the rod throws the spell (below)
        Vector3 p = Vector3.Lerp(palm.position, backPt, reach);
        p = Vector3.Lerp(p, hold, bring);
        p = Vector3.Lerp(p, backPt, stow);
        // the open book faces his eyes (on the thrust: the mark), its top edge away from him
        Vector3 bookAt = Vector3.Lerp(readPt, hold, 1f);
        Vector3 n = (eye - bookAt).normalized;   // v345: never turned to the mark (it flipped)
        Vector3 s = fwd * 0.85f + up * 0.35f;
        Quaternion want = Quaternion.LookRotation(n, s) * Quaternion.Inverse(Quaternion.LookRotation(CP_PAGE_N, CP_SPINE));
        float rotW = w * bring * (1f - stow);
        Vector3 off = want * Vector3.Scale(CP_CENTRE, palm.lossyScale);
        p -= off * rotW;
        Vector3 pole = stow > reach * (1f - bring) ? fore.position + up * 0.25f - right * 0.25f : fore.position - right * 0.30f - up * 0.25f;
        if (bring < 0.5f && cpEndT < 0f) pole = fore.position + up * 0.30f - right * 0.20f - fwd * 0.1f;   // elbow up and out to get over the shoulder
        TwoBoneIK(up1, fore, palm, p, pole, w);
        palm.rotation = Quaternion.Slerp(palm.rotation, want, rotW);

        // v345: the rod throws the spell: after the read his right arm drives the rod out at the mark, a burst of rot
        // at its end, and back to his side
        if (thrust > 0.001f)
        {
            Transform rUp = g.r[1], rFore = g.r[3], rPalm = g.r[5];
            Vector3 sh = rUp.position, toT = tgt - sh; toT.y *= 0.5f;
            Vector3 aimDir = toT.sqrMagnitude > 1e-4f ? toT.normalized : fwd;
            Vector3 rp = sh + aimDir * 0.50f + up * 0.12f;
            TwoBoneIK(rUp, rFore, rPalm, Vector3.Lerp(rPalm.position, rp, thrust), rFore.position + right * 0.30f - up * 0.20f, w * thrust);
            if (!cpSlam && thrust > 0.85f)
            {
                cpSlam = true;
                Fx("fx_skill_death_stench_effect_01", rPalm.position + aimDir * 0.45f + up * 0.25f);
                Log("cast pose: Skrolk throws the spell with his rod"); TestSeen("skrolk_rod_throw");
            }
        }

        // reading the pages, the head following the lines; on the release, up at the mark
        float scan = Mathf.Sin((t - 0.6f) * 1.6f) * 5f, look = read * (1f - thrust) * (1f - shut);
        float pitch = 30f * look + 4f * reach * (1f - bring) - 10f * thrust;
        float yaw = scan * look - 25f * reach * (1f - bring) + CpYawTo(g.head, fwd, tgt, 35f) * thrust;
        CpHead(g, right, up, pitch * w, yaw * w);

        // the pages glow
        float glow = cpSwapped ? CpSm((t - 0.6f) / 0.3f) * (1f - shut) : 0f;
        CpLight(cpSwapped ? palm.position + n * 0.18f + up * 0.05f : eye, new Color(0.55f, 1f, 0.25f), glow * (1.1f + 0.45f * Mathf.Sin(t * 7f) + 1.2f * thrust), 1.8f);
    }

    static Mesh[] BookMeshes()
    {
        if (cpBookMeshes != null) return cpBookMeshes;
        var ms = new Mesh[CP_FRAMES];
        for (int i = 0; i < CP_FRAMES; i++) ms[i] = LoadMeshAt(SkrolkDir, "skrolk_book_" + i + ".mesh");
        cpBookMeshes = ms; return ms;
    }
    static Material BookMat()
    {
        Material m;
        if (skrStemMat.TryGetValue("skrolk_book!", out m) && m != null) return m;   // the very material the book on his back wears
        if (cpBack != null && cpBack.sharedMaterial != null) return cpBack.sharedMaterial;
        return null;
    }
    static bool SkrolkBookOut(UnitController uc, Transform palm)
    {
        cpBack = null; cpBackFull = null; cpHidden.Clear();
        var backs = new List<SkinnedMeshRenderer>();
        foreach (SkinnedMeshRenderer r in uc.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            if (r != null && r.enabled && r.sharedMesh != null && PartBase(r.name).Contains("gear_back")) backs.Add(r);
        foreach (var r in backs) if (r.sharedMesh.name.StartsWith("skrolk_")) { cpBack = r; cpBackFull = r.sharedMesh; break; }
        Material mat = BookMat();
        if (mat == null) { Log("cast pose: no Liber material found, Skrolk reads without the book in hand"); return false; }
        Mesh[] ms = BookMeshes();
        cpBook = new GameObject("skrolk_liber_in_hand");
        cpBook.transform.SetParent(palm, false);
        cpBook.transform.localPosition = Vector3.zero; cpBook.transform.localRotation = Quaternion.identity; cpBook.transform.localScale = Vector3.one;
        cpBookMf = cpBook.AddComponent<MeshFilter>(); cpBookMf.sharedMesh = ms[0]; cpFrame = 0;
        MeshRenderer mr = cpBook.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        // v334: cutting the book out of his back part did not show in game (the book stayed on his back): the whole back
        // part is put away for the read instead, and comes back when he stows the book
        Mesh nob = cpBack != null ? NoBookMesh(cpBackFull) : null;   // v334b: the book's own submesh emptied (by its material)
        if (nob != null) cpBack.sharedMesh = nob;
        else
        {   // v332: the book must never stay on his back while it is in his paw: hide what he carries there for the read
            cpBack = null; cpBackFull = null;
            foreach (var r in backs) { r.enabled = false; cpHidden.Add(r); }
        }
        string seen = ""; foreach (var r in backs) seen += (seen.Length > 0 ? ", " : "") + r.name + "/" + r.sharedMesh.name + " (" + r.sharedMesh.vertexCount + "v)";
        Log("cast pose: the Liber comes off his back into his paw" + (nob != null ? " (book cut from " + cpBackFull.name + ")" : cpHidden.Count > 0 ? " (back gear hidden for the read: " + seen + ")" : " (nothing on his back found)"));
        if (nob != null || cpHidden.Count > 0) TestSeen("liber_off_back");
        return true;
    }
    static void SkrolkBookFrame(int f)
    {
        if (cpBookMf == null || cpBookMeshes == null) return;
        f = Mathf.Clamp(f, 0, CP_FRAMES - 1);
        if (f != cpFrame) { cpBookMf.sharedMesh = cpBookMeshes[f]; cpFrame = f; }
    }
    static void SkrolkBookBack()
    {
        if (cpBook != null) UnityEngine.Object.Destroy(cpBook);
        cpBook = null; cpBookMf = null; cpFrame = -1;
        if (cpBack != null && cpBackFull != null) cpBack.sharedMesh = cpBackFull;
        foreach (var r in cpHidden) if (r != null) r.enabled = true;
        cpHidden.Clear();
    }
    // the back part without the book: only the straps stay on him while the book is in his paw
    static Mesh NoBookMesh(Mesh full)
    {   // v334b: the back part's submeshes wear "skrolk_book!" (the book) and "robe_loin": the book's submesh is emptied
        if (full == null || cpBack == null) return null;
        Mesh nb;
        if (cpNoBook.TryGetValue(full, out nb) && nb != null) return nb;
        Material bm = BookMat(); Material[] ms = cpBack.sharedMaterials;
        int book = -1;
        for (int k = 0; k < ms.Length && k < full.subMeshCount; k++) if (ms[k] != null && (ms[k] == bm || ms[k].name.Contains("skrolk_book"))) { book = k; break; }
        if (book < 0) { Log("cast pose: no book submesh on " + full.name + " (" + ms.Length + " material(s))"); return null; }
        nb = UnityEngine.Object.Instantiate(full); nb.name = full.name + "_nobook";
        nb.SetTriangles(new int[] { 0, 0, 0 }, book);   // an empty submesh crashes the render thread
        cpNoBook[full] = nb; return nb;
    }

    // ================================================================ Thanquol
    static void ThanquolSnuff(UnitController uc, CpRig g, float t, float w, Vector3 fwd, Vector3 right, Vector3 up, Vector3 tgt)
    {
        Transform la = g.l[1], lf = g.l[3], lp = g.l[5], ra = g.r[1], rf = g.r[3], rp = g.r[5];
        Vector3 snout = (g.mouth != null ? g.mouth.position : g.head.position + fwd * 0.08f) + fwd * 0.05f - up * 0.02f;
        float toSnout = CpSm(t / 0.32f), snort = Mathf.Clamp01((t - 0.32f) / 0.30f), power = CpSm((t - 0.62f) / 0.35f);
        if (cpRelT < 0f && t > 1.05f) cpRelT = t;   // v337: the slam comes after the raise even when the game does not report the release
        float rel = cpRelT >= 0f ? t - cpRelT : -1f;
        float slam = rel >= 0f ? CpSm(rel / 0.12f) : 0f, settle = rel >= 0f ? CpSm((rel - 0.45f) / 0.5f) : 0f;
        float jerk = Mathf.Sin(Mathf.PI * Mathf.Clamp01(snort * 1.6f)) * (snort < 1f ? 1f : 0f);
        float tremble = power * (1f - slam);

        if (!cpPuff && t >= 0.36f)
        {   // the snort
            cpPuff = true;
            Fx("fx_spell_warp_accretion_launch_01", snout);
            if (cpSniffClip == null) cpSniffClip = MakeSniff();
            NurglePlay(cpSniffClip, snout, uc, 0.9f, UnityEngine.Random.Range(0.95f, 1.06f));
        }
        Vector3 nz = new Vector3(Mathf.PerlinNoise(t * 9f, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t * 9f) - 0.5f, Mathf.PerlinNoise(t * 9f, 1.9f) - 0.5f) * 0.03f * tremble;

        // left paw: snout, then the claw flung at the mark
        Vector3 claw = la.position + (tgt - la.position).normalized * 0.62f;
        Vector3 lpT = Vector3.Lerp(lp.position, snout, toSnout * (1f - power));
        lpT = Vector3.Lerp(lpT, claw + nz, power * (1f - settle));
        TwoBoneIK(la, lf, lp, lpT, lf.position - right * 0.30f - up * 0.15f, w);
        if (power > 0f)
        {   // palm out at the mark
            Vector3 d = (tgt - lp.position).normalized;
            lp.rotation = Quaternion.Slerp(lp.rotation, Quaternion.FromToRotation(lp.position - lf.position, d) * lp.rotation, power * (1f - settle) * w * 0.6f);
        }

        // right paw: the staff raised high, then slammed forward and down (v337: the staff itself is aimed, not only the paw)
        Vector3 high = g.head.position + up * 0.30f + right * 0.20f + fwd * 0.04f + nz;
        Vector3 down = ra.position + fwd * 0.48f - up * 0.10f + right * 0.06f;
        Vector3 rpT = Vector3.Lerp(rp.position, high, power);
        rpT = Vector3.Lerp(rpT, down, slam);
        float rw = w * (1f - settle);
        TwoBoneIK(ra, rf, rp, rpT, rf.position + right * 0.30f - up * 0.10f - fwd * 0.10f, rw);
        Vector3 ax = CpStaffAxis(uc);
        if (ax != Vector3.zero)
        {
            Vector3 want = Vector3.Slerp((up * 0.95f + fwd * 0.15f).normalized, (fwd * 0.75f - up * 0.65f).normalized, slam);
            float sw = rw * Mathf.Max(power, slam);
            rp.rotation = Quaternion.Slerp(rp.rotation, Quaternion.FromToRotation(ax, want) * rp.rotation, sw);
        }
        if (!cpSlam && slam > 0.85f)
        {
            cpSlam = true;
            Vector3 at = g.wr != null ? g.wr.position + up * 0.35f : rp.position + up * 0.3f;
            Fx("fx_spell_warp_accretion_launch_01", at);
            Log("cast pose: Thanquol slams the staff down");
        }

        // the head: thrown back by the snort, with a shudder; then glaring at the mark, chin up
        float yaw = CpYawTo(g.head, fwd, tgt, 35f) * power;
        float pitch = -22f * jerk + Mathf.Sin(t * 55f) * 3f * jerk - 6f * power + 10f * slam * (1f - settle);
        CpTurn(g.sp3, right, (12f * slam * (1f - settle) - 4f * power * (1f - slam)) * w);
        CpHead(g, right, up, pitch * w, yaw * w);

        // his eyes burn
        float glow = CpSm((t - 0.36f) / 0.2f) * (1f - settle * 0.7f);
        CpLight(g.head.position + fwd * 0.12f + up * 0.04f, new Color(0.45f, 1f, 0.2f), glow * w * (1.3f + 0.5f * Mathf.Sin(t * 13f) + 2.5f * slam * (1f - settle)), 1.4f);
    }

    // v337: the staff's own length in the world (mesh +y runs from the foot to the sigil)
    static Renderer cpStaffR; static UnitController cpStaffFor;
    static Vector3 CpStaffAxis(UnitController uc)
    {
        if (cpStaffFor != uc || cpStaffR == null)
        {
            cpStaffFor = uc; cpStaffR = null;
            foreach (Renderer r in uc.GetComponentsInChildren<Renderer>(false))
            {
                Mesh m = r is SkinnedMeshRenderer ? ((SkinnedMeshRenderer)r).sharedMesh : r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
                if (m != null && m.name.StartsWith("ska_staff_01") && !m.name.Contains("cloth")) { cpStaffR = r; break; }
            }
            Log("cast pose: Thanquol's staff " + (cpStaffR != null ? "found (" + cpStaffR.name + ")" : "not found, the paw moves alone"));
        }
        if (cpStaffR == null) return Vector3.zero;
        SkinnedMeshRenderer sk = cpStaffR as SkinnedMeshRenderer;
        if (sk != null && sk.bones != null && sk.bones.Length > 0 && sk.bones[0] != null && sk.sharedMesh.bindposes.Length > 0)
            return (sk.bones[0].localToWorldMatrix * sk.sharedMesh.bindposes[0].inverse).MultiplyVector(Vector3.up).normalized;
        return cpStaffR.transform.up;
    }

    static void CpLight(Vector3 at, Color c, float intensity, float range)
    {
        if (intensity <= 0.01f) { if (cpLight != null) cpLight.enabled = false; return; }
        if (cpLight == null) { GameObject go = new GameObject("persona_cast_light"); cpLight = go.AddComponent<Light>(); cpLight.type = LightType.Point; cpLight.shadows = LightShadows.None; }
        cpLight.enabled = true; cpLight.transform.position = at; cpLight.color = c; cpLight.intensity = intensity; cpLight.range = range;
    }

    // v340: the game's casting clip sheathes the weapon (EventSheathe) and casts unarmed; Thanquol (v341: and Skrolk) keeps his weapon in his paw
    // through our pose: the sheathe is skipped, and so is the matching unsheathe that follows
    static readonly HashSet<int> cpKeptStaff = new HashSet<int>();
    public static bool CastKeepsStaff(UnitController uc)
    {
        try
        {
            if (uc == null) return false;
            int id = uc.GetInstanceID();
            if (cpKeptStaff.Contains(id))
            {
                cpKeptStaff.Remove(id);
                if (!uc.Sheated) { Log("cast pose: the game's unsheathe skipped too, the staff never left his paw"); return true; }
                return false;
            }
            if (uc == cpUnit && !uc.Sheated)
            {
                cpKeptStaff.Add(id);
                Log("cast pose: the game's sheathe skipped, " + (cpSkrolk ? "Skrolk keeps his rod" : "Thanquol keeps the staff") + " in his paw"); TestSeen("cast_keep_staff");
                return true;
            }
        }
        catch (Exception e) { Log("cast keep staff: " + e.Message); }
        return false;
    }
    static void CastRestore()
    {
        try { SkrolkBookBack(); } catch { }
        try { if (cpLight != null) UnityEngine.Object.Destroy(cpLight.gameObject); } catch { }
        cpLight = null; cpBack = null; cpBackFull = null; cpSwapped = false; cpUnit = null;
        try { foreach (var kv in cpAnim) if (kv.Key != null) kv.Key.localRotation = kv.Value; } catch { }   // v332: hand the bones back as the animator left them
        cpAnim.Clear(); cpWrote.Clear(); cpStale = 0; cpStaleLogged = false;
        cpHoldB.Clear(); cpHoldQ.Clear(); cpPelvis = null; cpTracked.Clear(); cpWpnB.Clear(); cpWpnQ.Clear(); cpWpnP.Clear();
    }

    // ---- sounds
    // a sharp, wet double snort up the snout
    static AudioClip MakeSniff()
    {
        int n = (int)(ZSR * 0.55f); float[] d = new float[n]; var rnd = new System.Random(77);
        double lp = 0, prev = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / ZSR, env = 0f;
            float[] at = { 0.0f, 0.16f }; float[] len = { 0.11f, 0.26f };
            for (int k = 0; k < 2; k++) { float u = (t - at[k]) / len[k]; if (u > 0f && u < 1f) env += Mathf.Pow(u, 0.4f) * Mathf.Pow(1f - u, 1.6f) * 2.6f; }
            double a = 0.10 + 0.25 * env;
            double w = rnd.NextDouble() * 2 - 1; lp += (w - lp) * a; double hp = lp - prev; prev = lp;
            float rattle = 1f + 0.35f * Mathf.Sin(2f * Mathf.PI * 38f * t);
            d[i] = (float)(lp * 0.9 + hp * 1.4) * env * rattle * 0.8f;
        }
        return ZsClip("thanquol_sniff", d);
    }
    // old, stiff pages falling open
    static AudioClip MakePages()
    {
        int n = (int)(ZSR * 0.6f); float[] d = new float[n]; var rnd = new System.Random(91);
        double lp = 0, prev = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / ZSR;
            float env = 0f;
            for (int k = 0; k < 5; k++) { float u = (t - k * 0.07f - (float)(k * k) * 0.006f) / 0.09f; if (u > 0f && u < 1f) env += Mathf.Sin(Mathf.PI * u) * (1f - k * 0.13f); }
            double w = rnd.NextDouble() * 2 - 1; lp += (w - lp) * 0.35; double hp = lp - prev; prev = lp;
            float crack = rnd.NextDouble() < 0.004 ? 1.5f : 0f;
            d[i] = (float)(hp * 1.6 + lp * 0.4) * env * 0.55f + crack * env * 0.3f;
        }
        return ZsClip("skrolk_pages", d);
    }
}
