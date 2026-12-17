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
        cpSwapped = false; cpPuff = false; cpSlam = false; cpOpenFx = false; cpFrame = -1; cpRiseFx = false; cpFootFix = 0f; cpFlatLogged = false; cpThirteenSeen = false;
        Log("cast pose: " + (cpSkrolk ? "Skrolk reaches for the Liber" : "Thanquol takes his snuff") + " (spell " + B((int)action.skillData.Id) + ")");
        if (cpSkrolk) CLog(CN(owner) + " unbuckles the Liber Bubonicus from his back and reads the rot aloud.", owner);
        else CLog(CN(owner) + " snorts a pinch of raw warpstone. His eyes burn green.", owner);
    }

    // ---- from SpellCurse.Enter: the spell is released
    static void CastPoseLands(UnitController uc)
    {
        if (uc != null && uc == cpUnit && cpGo && cpRelT < 0f) cpRelT = Time.time - cpT0;
    }
    // v363: hook, UnitController.EventSpellShoot start: the game's own release, the beat of the slam
    public static void CastPoseShoot(UnitController uc)
    {
        try
        {
            if (uc == null || uc != cpUnit || !cpGo || cpRelT >= 0f) return;
            ShadeTimingRelease();   // v371
            cpRelT = Time.time - cpT0;
            if (cpRelT > 1.6f && cpRelT < 7f) cpPredRel = cpRelT;   // v365: the next wind-up is timed to this one
            Log("cast pose: the spell is released at " + cpRelT.ToString("0.00") + " s"); TestSeen("cast_release_heard");
        }
        catch { }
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
                if ((cpRelT >= 0f && t > cpRelT + 1.3f && over) || t > 8f) { cpEndT = t; Log("cast pose: Thanquol let go after " + t.ToString("0.0") + " s (" + (over ? "the game's cast is over" : "time limit") + ")"); TestSeen("cast_hold_to_end");  CpArmSenseReport(); }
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
        // v364: his eyes truly read: the head runs along each line and snaps back to the next, muttering nods, a tilt now
        // and then; on the release it jerks up at the mark
        float lineT = Mathf.Repeat((t - 0.6f) * 0.9f, 1f);
        float scan = (lineT < 0.82f ? Mathf.Lerp(-13f, 13f, lineT / 0.82f) : Mathf.Lerp(13f, -13f, CpSm((lineT - 0.82f) / 0.18f)));
        float look = read * (1f - thrust) * (1f - shut);
        float mutter = Mathf.Sin(t * 9f) * 3f + Mathf.Floor((t - 0.6f) * 0.9f) * 2.5f % 7.5f;   // nods, and down a line each pass
        float pitch = (30f + mutter) * look + 4f * reach * (1f - bring) - 14f * thrust;
        float yaw = scan * look - 25f * reach * (1f - bring) + CpYawTo(g.head, fwd, tgt, 45f) * thrust;
        CpHead(g, right, up, pitch * w, yaw * w);
        float tilt = (Mathf.Sin(t * 0.8f) * 8f * look + Mathf.Sin(t * 20f) * 4f * thrust * (1f - shut)) * w;
        CpTurn(g.neck, fwd, tilt * 0.5f); CpTurn(g.head, fwd, tilt * 0.5f);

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
    // v363: the Grey Seer's rite, timed to the game's own release (EventSpellShoot): no filler, every beat is his.
    //   the huff (0-1.0 s): paw to snout, head dips to the pinch, a violent snort throws head and chest back, a cloud of
    //     green wyrdstone dust bursts from his snout; he shudders it through, eyes igniting.
    //   the rise (1.0 s to the release): he stretches tall, hips up, chest arched, head back with jaws agape; the staff is
    //     thrust straight up at arm's length, circling and trembling harder as the power builds; the left claw clutches
    //     at the sky. The green light swells.
    //   the slam (the release): both paws drive the staff butt-first into the ground before him as he drops into a deep
    //     crouch, head snapping forward to glare at the mark; a burst of warp and dust at the staff's foot.
    //   then he rises out of it, breathing hard, back into his stance.
    static Transform cpSp1, cpSp2, cpLegL1, cpLegL2, cpLegL3, cpLegR1, cpLegR2, cpLegR3; static UnitController cpBonesFor;
    static float cpFootFix; static bool cpRiseFx; static Vector3 cpGripPos; static float cpPredRel = 4.0f; static bool cpFlatLogged, cpThirteenSeen; static int cpReachLogs;
    static void ThanquolSnuff(UnitController uc, CpRig g, float t, float w, Vector3 fwd, Vector3 right, Vector3 up, Vector3 tgt)
    {
        if (cpBonesFor != uc)
        {
            Transform root = uc.animator.transform; cpBonesFor = uc;
            cpSp1 = FindDeep(root, "rig_spine1"); cpSp2 = FindDeep(root, "rig_spine2");
            cpLegL1 = FindDeep(root, "rig_LLeg11"); cpLegL2 = FindDeep(root, "rig_LLeg12"); cpLegL3 = FindDeep(root, "rig_LLeg21");
            cpLegR1 = FindDeep(root, "rig_RLeg11"); cpLegR2 = FindDeep(root, "rig_RLeg12"); cpLegR3 = FindDeep(root, "rig_RLeg21");
        }
        Transform la = g.l[1], lf = g.l[3], lp = g.l[5], ra = g.r[1], rf = g.r[3], rp = g.r[5];
        cpGripPos = g.wr != null ? g.wr.position : rp.position;
        if (cpRelT < 0f && t > 4.2f) cpRelT = t;   // no release heard: he slams anyway
        float rel = cpRelT >= 0f ? t - cpRelT : -1f;
        float slam = rel >= 0f ? CpSm(rel / 0.13f) : 0f;              // the drive down: fast
        float rec = rel >= 0f ? CpSm((rel - 0.55f) / 0.65f) : 0f;      // rising out of the crouch
        float huffIn = CpSm(t / 0.30f), snort = Mathf.Clamp01((t - 0.38f) / 0.5f);
        float jerk = t < 0.38f ? 0f : Mathf.Exp(-(t - 0.38f) * 4.5f) * CpSm((t - 0.38f) / 0.06f);   // the kick of the snort, dying away
        float rise = CpSm((t - 0.95f) / 0.55f) * (1f - slam);
        float build = Mathf.Clamp01((t - 0.95f) / 2.5f) * (1f - slam);   // the power grows the longer he holds it
        float crouch = slam * (1f - rec);
        float huffArm = huffIn * (1f - CpSm((t - 0.75f) / 0.3f));        // the paw at his snout, then away
        Vector3 snout = (g.mouth != null ? g.mouth.position : g.head.position + fwd * 0.08f) + fwd * 0.05f - up * 0.02f;
        Vector3 nz = new Vector3(Mathf.PerlinNoise(t * 11f, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t * 11f) - 0.5f, Mathf.PerlinNoise(t * 11f, 1.9f) - 0.5f);
        float breathe = Mathf.Sin(t * 5.5f) * (0.4f + 0.6f * crouch + 0.6f * rec * (1f - CpSm((rel - 1.6f) / 1.2f)));

        // the whole body: up on his toes for the rise, deep into his haunches on the slam; the feet stay planted
        Vector3 hL = Vector3.zero, hR = Vector3.zero; Quaternion qL = Quaternion.identity, qR = Quaternion.identity;
        bool legs = cpPelvis != null && cpLegL1 != null && cpLegL2 != null && cpLegL3 != null && cpLegR1 != null && cpLegR2 != null && cpLegR3 != null;
        if (legs) { hL = cpLegL3.position; hR = cpLegR3.position; qL = cpLegL3.rotation; qR = cpLegR3.rotation; }
        if (cpPelvis != null)
        {
            float dy = (0.035f * rise - 0.15f * crouch + 0.012f * breathe) * w;
            cpPelvis.position += up * dy - fwd * 0.04f * crouch * w;
            if (legs)
            {
                TwoBoneIK(cpLegL1, cpLegL2, cpLegL3, hL, cpLegL2.position + fwd * 0.4f, 1f); cpLegL3.rotation = qL;
                TwoBoneIK(cpLegR1, cpLegR2, cpLegR3, hR, cpLegR2.position + fwd * 0.4f, 1f); cpLegR3.rotation = qR;
            }
        }
        // the spine: thrown back by the snort, arched tall in the rise, hunched hard over the slam; it heaves as he breathes
        float bend = -14f * jerk - 12f * rise + 30f * crouch + 2f * breathe;
        { float predR0 = cpRelT >= 0f ? cpRelT : cpPredRel; bend -= 12f * CpSm((t - (predR0 - 0.45f)) / 0.32f) * (1f - CpSm(Mathf.Max(0f, t - predR0) / 0.13f)) * CpSm((t - 0.95f) / 0.55f); }
        CpTurn(cpSp1, right, bend * 0.25f * w); CpTurn(cpSp2, right, bend * 0.35f * w); CpTurn(g.sp3, right, bend * 0.4f * w);
        CpTurn(g.sp3, up, (6f * rise * Mathf.Sin(t * 2.1f) + 8f * nz.x * build) * w);   // a living sway, a shudder as the power builds

        // v397: the head is posed BEFORE the arms: turned afterwards, it swung his horns through the right arm
        // the head: dips to the pinch, whips back on the snort with a shake, howls at the sky, then glares at the mark
        // v364: never still: a long shuddering head-shake after the snort, a slow sweeping gaze and rolling tilt across the
        // sky while the power builds, a snarling jolt on the slam, then heavy panting nods
        float dip = 18f * huffIn * (1f - snort);
        float shudder = t < 0.38f ? 0f : Mathf.Exp(-(t - 0.38f) * 2.6f) * CpSm((t - 0.38f) / 0.06f);
        float shake = Mathf.Sin(t * 31f) * 15f * shudder;
        float snarl = rel >= 0f ? Mathf.Sin(rel * 28f) * 7f * Mathf.Exp(-rel * 3.5f) : 0f;
        float gazeYaw = (Mathf.Sin(t * 0.95f) * 14f + Mathf.Sin(t * 2.3f) * 4f) * rise;   // v397: less, under the staff
        float gazePitch = (Mathf.Sin(t * 1.35f) * 9f) * rise + (Mathf.PerlinNoise(t * 7f, 4.1f) - 0.5f) * 12f * build;
        float pant = Mathf.Sin(t * 6.0f) * 5f * rec * (1f - CpSm((rel - 1.8f) / 1.0f));
        float yaw = CpYawTo(g.head, fwd, tgt, 50f) * slam * (1f - rec * 0.6f) + shake + gazeYaw + snarl;
        float pitch = dip - 50f * jerk - 30f * rise + gazePitch + 18f * crouch + pant + Mathf.Sin(t * 47f) * 2.5f * build;
        CpHead(g, right, up, pitch * w, yaw * w);
        float roll = (Mathf.Sin(t * 1.1f) * 6f * rise + Mathf.Sin(t * 23f) * 6f * shudder) * w;
        CpTurn(g.neck, fwd, roll * 0.5f); CpTurn(g.head, fwd, roll * 0.5f);
        if (g.mouth != null)
        {   // jaws agape: the snort, the howl, the roar of the slam
            float open = Mathf.Max(jerk * 0.7f, Mathf.Max(rise * (0.6f + 0.4f * build), crouch));
            CpTurn(g.mouth, right, 22f * open * w);
        }

        // the right paw and the staff: up at arm's length, circling; then driven down before him, butt first
        float circ = t * 3.1f;
        Vector3 sway = (right * Mathf.Cos(circ) + fwd * Mathf.Sin(circ)) * (0.03f + 0.03f * build);
        // v366: the staff held flat overhead in both paws, across his head, sigil out to his left; pressed up in pulses
        // and trembling as the power builds; just before the release he heaves it higher and back, arched, and the slam
        // swings it upright and drives it down butt first
        float predR = cpRelT >= 0f ? cpRelT : cpPredRel;
        try { ThirteenEarly(uc, t, predR, !cpThirteenSeen); cpThirteenSeen = true; } catch (Exception e) { ShadeError(e); }   // v371
        float wind = CpSm((t - (predR - 0.45f)) / 0.32f) * (1f - slam) * rise;
        float pulse = Mathf.Repeat((t - 1.0f) * 1.5f, 1f);
        float jab = Mathf.Exp(-pulse * 7f) * CpSm(pulse / 0.05f) * rise * (1f - wind);
        // v373: the paws go OUTSIDE his horns: the right paw beyond the right horn's reach, above their tips (measured
        // from his head mesh), the staff lying across over them
        CpHornMeasure(uc, g.head, right, up);
        Vector3 high = ra.position + up * (0.50f + 0.08f * jab + 0.10f * wind) + fwd * (0.10f - 0.14f * wind) - right * 0.02f + sway * 0.5f + nz * 0.03f * build;
        if (cpHornOk)
            high = g.head.position + up * (cpHornTop + 0.05f + 0.05f * jab + 0.06f * wind) + right * (cpHornR + 0.20f)   /* v398: further out, a little lower: the arm grazed the horn, the left paw could not reach */ + fwd * (0.04f - 0.10f * wind) + sway * 0.4f + nz * 0.03f * build;
        Vector3 low = ra.position + fwd * 0.46f - up * (0.30f - cpFootFix) - right * 0.04f;
        Vector3 rpT = Vector3.Lerp(rp.position, high, rise);
        rpT = Vector3.Lerp(rpT, low, slam * (1f - rec));
        float rw = w * Mathf.Max(rise, slam * (1f - rec));
        TwoBoneIK(ra, rf, rp, rpT, rf.position + right * 0.50f - fwd * 0.10f, rw);   // v398: elbow further out, away from the horn
        Vector3 flat = (-right + up * (0.06f + 0.05f * Mathf.Sin(t * 2.3f)) + fwd * 0.04f + nz * 0.10f * build).normalized;
        Vector3 want = Vector3.Slerp(flat, (up * 0.97f + fwd * 0.06f).normalized, slam);
        Vector3 ax = CpStaffAxis(uc, g.wr != null ? g.wr.position : rp.position);
        if (ax != Vector3.zero)
            rp.rotation = Quaternion.Slerp(rp.rotation, Quaternion.FromToRotation(ax, want) * rp.rotation, rw);
        // the staff's foot lands on the ground: settle the drive on the stones (learned frame by frame)
        Vector3 foot;
        if (slam > 0.5f && rec < 0.01f && CpStaffFoot(out foot))
            cpFootFix = Mathf.Clamp(cpFootFix + (uc.transform.position.y + 0.02f - foot.y) * 0.5f, -0.35f, 0.35f);

        // the left paw: the pinch to his snout, then up on the haft overhead (toward the sigil), then both paws on the
        // staff for the slam
        // v373: locked on the haft as it really lies now (measured grip -> sigil after the paw turned it): overhead out
        // past the left horn, in the slam just below the right paw
        Vector3 gr = g.wr != null ? g.wr.position : rp.position;
        Vector3 axNow = CpStaffAxis(uc, gr); if (axNow == Vector3.zero) axNow = want;
        float span = cpHornOk ? Mathf.Clamp(cpHornR + cpHornL + 0.22f, 0.30f, 0.70f) : 0.40f;
        // v397: the furthest point of the haft his left arm can really reach: out of reach, the paw fell off the staff
        float lReach = ((la.position - lf.position).magnitude + (lf.position - lp.position).magnitude) * 0.97f;
        Vector3 lSh = la.position;
        for (float sp = span; sp > 0.12f; sp -= 0.03f) { if ((gr + axNow * sp - lSh).magnitude <= lReach) { if (sp < span - 0.01f && cpReachLogs++ < 3) Log("cast pose: Thanquol's left paw takes the haft " + (sp * 100f).ToString("0") + " cm out (" + (span * 100f).ToString("0") + " cm out of reach)"); span = sp; break; } }
        Vector3 haft = gr + axNow * span;
        Vector3 grip = gr - axNow * 0.22f;
        cpHaftA = gr; cpHaftAx = axNow;
        Vector3 lpT = Vector3.Lerp(lp.position, snout, huffArm);
        lpT = Vector3.Lerp(lpT, haft, rise);
        lpT = Vector3.Lerp(lpT, grip, slam * (1f - rec));
        float lw = w * Mathf.Max(huffArm, Mathf.Max(rise, slam * (1f - rec)));
        TwoBoneIK(la, lf, lp, lpT, lf.position - right * 0.35f - up * 0.05f, lw);
        if (!cpFlatLogged && rise > 0.9f) { cpFlatLogged = true; Log("cast pose: Thanquol holds the staff flat overhead in both paws"); TestSeen("cast_staff_flat"); }

        CpArmSense(g, rise, slam * (1f - rec));   // v373 sensors: arms clear of the horns, paws on the staff
        // effects: the cloud of the huff, sparks gathering on the rise, the burst of the slam
        if (!cpPuff && t >= 0.40f)
        {
            cpPuff = true;
            Fx("fx_spell_warp_accretion_launch_01", snout);
            WarpPuff(snout, (up * 0.7f + fwd * 0.6f).normalized, 46, 0.55f);
            if (cpSniffClip == null) cpSniffClip = MakeSniff();
            NurglePlay(cpSniffClip, snout, uc, 1.0f, UnityEngine.Random.Range(0.92f, 1.04f));
            Log("cast pose: Thanquol snorts the wyrdstone (a green cloud)"); TestSeen("cast_huff_cloud");
        }
        if (!cpRiseFx && rise > 0.9f)
        {
            cpRiseFx = true;
            Fx("fx_spell_warp_accretion_launch_01", rp.position + up * 0.9f);
            Log("cast pose: Thanquol raises the staff to the sky");
        }
        if (!cpSlam && slam > 0.85f)
        {
            cpSlam = true;
            Vector3 at = CpStaffFoot(out foot) ? foot : uc.transform.position + fwd * 0.5f;
            at.y = uc.transform.position.y + 0.05f;
            Fx("fx_skill_warp_globe_impact_01", at);
            Fx("fx_spell_warp_accretion_launch_01", at + up * 0.2f);
            WarpPuff(at, up, 60, 0.9f);
            Log("cast pose: Thanquol slams the staff down" + (cpRelT >= 0f ? " on the release (" + cpRelT.ToString("0.00") + " s)" : "")); TestSeen("cast_slam_release");
        }

        // his eyes burn, brighter as the power builds, a flare on the slam
        float glow = CpSm((t - 0.38f) / 0.2f) * (1f - rec * 0.7f);
        CpLight(g.head.position + fwd * 0.12f + up * 0.04f, new Color(0.45f, 1f, 0.2f), 0.35f * glow * w * (1.2f + 1.6f * build + 0.4f * Mathf.Sin(t * 13f) + 3.5f * slam * (1f - rec)), 1.0f + 1.2f * slam * (1f - rec));   // v396: a third as bright, shorter reach: it flooded his head
    }
    // the staff's foot in the world (the lowest end of its mesh)
    static bool CpStaffFoot(out Vector3 foot)
    {
        foot = Vector3.zero;
        SkinnedMeshRenderer sk = cpStaffR as SkinnedMeshRenderer;
        if (sk == null || sk.sharedMesh == null || sk.bones == null || sk.bones.Length == 0 || sk.bones[0] == null || sk.sharedMesh.bindposes.Length == 0) return false;
        Bounds b = sk.sharedMesh.bounds;
        Vector3 top, grip = cpGripPos;
        if (grip != Vector3.zero && CpSigilTop(out top) && (top - grip).sqrMagnitude > 0.04f)
        {   // v364: down the measured haft from the sigil, the haft's length
            foot = top - (top - grip).normalized * b.size.y; return true;
        }
        foot = (sk.bones[0].localToWorldMatrix * sk.sharedMesh.bindposes[0].inverse).MultiplyPoint(new Vector3(b.center.x, b.min.y, b.center.z));
        return true;
    }
    // a burst of green wyrdstone dust
    static void WarpPuff(Vector3 at, Vector3 dir, int n, float speed)
    {
        try
        {
            if (smokeMat == null) { GameObject tmp = new GameObject("smoke_mat_maker"); AddCenserSmoke(tmp); UnityEngine.Object.Destroy(tmp); }
            if (smokeMat == null) return;
            GameObject go = new GameObject("thanquol_wyrdstone_cloud");
            go.transform.position = at; go.transform.rotation = Quaternion.LookRotation(dir);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.startLifetime = 1.8f; ps.startSpeed = speed; ps.startSize = 0.22f;
            ps.startColor = new Color(0.45f, 0.95f, 0.30f, 0.45f); ps.gravityModifier = -0.03f;
            ps.simulationSpace = ParticleSystemSimulationSpace.World; ps.maxParticles = n; ps.emissionRate = 0f; ps.loop = false;
            try { var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.04f; } catch { }
            try { var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, 2.2f))); } catch { }
            try { var col = ps.colorOverLifetime; col.enabled = true; Gradient gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(new Color(0.6f, 1f, 0.35f), 0f), new GradientColorKey(new Color(0.35f, 0.5f, 0.3f), 1f) }, new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) }); col.color = new ParticleSystem.MinMaxGradient(gr); } catch { }
            try { var vl = ps.limitVelocityOverLifetime; vl.enabled = true; vl.dampen = 0.15f; vl.limit = new ParticleSystem.MinMaxCurve(0.05f); } catch { }
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = smokeMat;
            ps.Emit(n);
            UnityEngine.Object.Destroy(go, 3f);
        }
        catch (Exception e) { Log("wyrdstone cloud skipped: " + e.Message); }
    }

    // v337: the staff's own length in the world (mesh +y runs from the foot to the sigil)
    static Renderer cpStaffR; static UnitController cpStaffFor;
    static Vector3 CpStaffAxis(UnitController uc, Vector3 grip)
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
        Vector3 byBind = Vector3.zero;
        if (sk != null && sk.bones != null && sk.bones.Length > 0 && sk.bones[0] != null && sk.sharedMesh.bindposes.Length > 0)
            byBind = (sk.bones[0].localToWorldMatrix * sk.sharedMesh.bindposes[0].inverse).MultiplyVector(Vector3.up).normalized;
        // v364: measured, not assumed: from his grip to the sigil as it is drawn (the bind-pose axis left the staff
        // slanting sideways when it should stand straight up)
        Vector3 top;
        if (grip != Vector3.zero && CpSigilTop(out top) && (top - grip).sqrMagnitude > 0.04f)
        {
            Vector3 meas = (top - grip).normalized;
            if (!cpAxisLogged) { cpAxisLogged = true; Log("cast pose: staff axis measured grip->sigil; the bind-pose axis was " + (byBind == Vector3.zero ? "missing" : Vector3.Angle(byBind, meas).ToString("0") + " deg off")); TestSeen("cast_staff_axis"); }
            return meas;
        }
        return byBind != Vector3.zero ? byBind : cpStaffR.transform.up;
    }
    static bool cpAxisLogged;
    // ---- v373: Thanquol's horns, measured from his head mesh, and the sensors on his arms and paws
    static UnitController cpHornFor; static Vector3[] cpHornPts; static bool cpHornOk; static float cpHornR, cpHornL, cpHornTop;
    static Vector3 cpHaftA, cpHaftAx;
    static float cpSenseArmR = 9f, cpSenseArmL = 9f, cpSenseHaftRise, cpSenseHaftSlam, cpSenseGripR; static int cpSenseN;
    static void CpHornMeasure(UnitController uc, Transform head, Vector3 right, Vector3 up)
    {
        if (cpHornFor == uc) { if (cpHornOk) CpHornExtents(head, right, up); return; }
        cpHornFor = uc; cpHornOk = false; cpHornPts = null;
        try
        {
            SkinnedMeshRenderer hr = null;
            foreach (SkinnedMeshRenderer r in uc.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                if (r.sharedMesh != null && r.sharedMesh.name.StartsWith("ska_sorcerer_head_01") && r.enabled) { hr = r; break; }
            if (hr == null) { Log("cast pose sensor: Thanquol's head mesh not found, horns not measured"); return; }
            Mesh baked = new Mesh(); hr.BakeMesh(baked);
            Vector3[] v = baked.vertices; UnityEngine.Object.Destroy(baked);
            List<Vector3> pts = new List<Vector3>();
            float eye = 0.06f;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 wp = hr.transform.TransformPoint(v[i]);
                if (Vector3.Dot(wp - head.position, up) > eye) pts.Add(head.InverseTransformPoint(wp));
            }
            int step = Mathf.Max(1, pts.Count / 500);
            List<Vector3> keep = new List<Vector3>(); for (int i = 0; i < pts.Count; i += step) keep.Add(pts[i]);
            cpHornPts = keep.ToArray(); cpHornOk = cpHornPts.Length > 8;
            CpHornExtents(head, right, up);
            Log("cast pose sensor: Thanquol's horns measured from " + hr.sharedMesh.name + " (" + cpHornPts.Length + " points): reach right " + (cpHornR * 100f).ToString("0") + " cm, left " + (cpHornL * 100f).ToString("0") + " cm, tips " + (cpHornTop * 100f).ToString("0") + " cm over his head bone");
        }
        catch (Exception e) { cpHornOk = false; Log("cast pose sensor: horns not measured: " + e.Message); }
    }
    static void CpHornExtents(Transform head, Vector3 right, Vector3 up)
    {
        float r = 0f, l = 0f, top = 0f;
        foreach (Vector3 p in cpHornPts)
        {
            Vector3 d = head.TransformPoint(p) - head.position;
            r = Mathf.Max(r, Vector3.Dot(d, right)); l = Mathf.Max(l, -Vector3.Dot(d, right)); top = Mathf.Max(top, Vector3.Dot(d, up));
        }
        cpHornR = r; cpHornL = l; cpHornTop = top;
    }
    static float CpArmToHorns(Transform head, Transform a, Transform b, Transform c)
    {
        float best = 9f;
        for (int k = 0; k <= 10; k++)
        {
            Vector3 q = k <= 5 ? Vector3.Lerp(a.position, b.position, k / 5f) : Vector3.Lerp(b.position, c.position, (k - 5) / 5f);
            Vector3 ql = head.InverseTransformPoint(q);
            foreach (Vector3 p in cpHornPts) { float d = (p - ql).sqrMagnitude; if (d < best) best = d; }
        }
        return Mathf.Sqrt(best) * head.lossyScale.x;
    }
    static void CpArmSense(CpRig g, float rise, float slam)
    {
        try
        {
            if (rise > 0.6f && cpHornOk && g.head != null)
            {
                cpSenseArmR = Mathf.Min(cpSenseArmR, CpArmToHorns(g.head, g.r[1], g.r[3], g.r[5]));
                cpSenseArmL = Mathf.Min(cpSenseArmL, CpArmToHorns(g.head, g.l[1], g.l[3], g.l[5]));
            }
            if ((rise > 0.6f || slam > 0.6f) && cpHaftAx != Vector3.zero)
            {
                Vector3 lp = g.l[5].position;
                float s = Mathf.Clamp(Vector3.Dot(lp - cpHaftA, cpHaftAx), -0.6f, 1.0f);
                float off = (lp - (cpHaftA + cpHaftAx * s)).magnitude;
                if (rise > 0.6f) cpSenseHaftRise = Mathf.Max(cpSenseHaftRise, off); else cpSenseHaftSlam = Mathf.Max(cpSenseHaftSlam, off);
                cpSenseGripR = Mathf.Max(cpSenseGripR, (g.r[5].position - cpHaftA).magnitude);
                cpSenseN++;
            }
        }
        catch { }
    }
    static void CpArmSenseReport()
    {
        if (cpSenseN == 0 && cpSenseArmR > 8f) return;
        const float ARM = 0.05f, PAW = 0.08f;   // arm bones' centre must stay this far from the horn surface; paw this near the haft
        bool armsOk = cpSenseArmR >= ARM && cpSenseArmL >= ARM, pawsOk = cpSenseHaftRise <= PAW && cpSenseHaftSlam <= PAW;
        Log("cast pose sensor: arms vs horns: right " + (cpSenseArmR * 100f).ToString("0.0") + " cm, left " + (cpSenseArmL * 100f).ToString("0.0") + " cm at the closest (" + (armsOk ? "clear" : "INSIDE THE HORNS") + ", need " + (ARM * 100f).ToString("0") + ")"
            + "; left paw off the haft at most " + (cpSenseHaftRise * 100f).ToString("0.0") + " cm overhead, " + (cpSenseHaftSlam * 100f).ToString("0.0") + " cm in the slam (" + (pawsOk ? "locked" : "SLIPS") + "); right paw to grip " + (cpSenseGripR * 100f).ToString("0.0") + " cm");
        if (armsOk && cpHornOk) TestSeen("cast_arms_clear");
        if (pawsOk && cpSenseN > 0) TestSeen("cast_paws_locked");
        cpSenseArmR = cpSenseArmL = 9f; cpSenseHaftRise = cpSenseHaftSlam = cpSenseGripR = 0f; cpSenseN = 0; cpHaftAx = Vector3.zero;
    }

    static bool CpSigilTop(out Vector3 top)
    {
        top = Vector3.zero;
        MeshRenderer piece;
        if (cpStaffR != null && sigilPieces.TryGetValue(cpStaffR, out piece) && piece != null) { top = piece.bounds.center; return true; }
        return false;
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
