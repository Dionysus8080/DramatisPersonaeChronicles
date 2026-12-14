// v96: Kratch's own stance, built from scratch instead of borrowed clips.
// The skaven rig is "optimized" (its bones are not real transforms), so nothing could pose it. Once Kratch rests the
// jezzail on the pavise his hierarchy is de-optimized (every bone a real transform) and, after the animator each
// frame, the whole body except the tail is set from the stance in KratchPoseData.cs (designed offline on the real
// skeleton): hunched over the gun, his telescope eye at the scope. The gun is laid from that eye into the pavise
// groove, then both arms are solved onto it (two-bone IK): right paw on the grip with a finger on the trigger, left
// paw cradling the stock. On top of the stance: breathing, a slow scan of the head, a twitching, sniffing jaw;
// the shot is a recoil of this same stance and the reload a short routine from it (butt down in the groove, paw
// from the shot bag to the breech and back). The animator keeps running underneath (its events still fire the shot).
// Switch: StreamingAssets/kratch/disable_pose.txt.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    class KPose
    {
        public Transform[] tr; public Transform root; public bool ok;
        public Vector3[] ap, fp; public Quaternion[] aq, fq; public Quaternion[] d; public Vector3[] mp; public Quaternion[] D;
        public Quaternion[] restL, lastW; public bool wrote; public float headW; public float headPitch; public bool hInit; public Quaternion avgN, avgH, smN, smH; public Quaternion[] headOff; public int headOffN; public string headClip;
        public Dictionary<string, Quaternion[]> headOffs = new Dictionary<string, Quaternion[]>(); public Dictionary<string, int> headNs = new Dictionary<string, int>();
        public float clock; public int lastLoop = -1; public float shotU = -1f; public string clip = ""; public bool loggedEvents;
    }
    static readonly Dictionary<int, KPose> kposes = new Dictionary<int, KPose>();
    static bool kposeFailed;
    static int kposeLogs;
    static bool PoseOn() { return !kposeFailed && !HasFile(KratchDir + "disable_pose.txt"); }

    static Transform FindDeep(Transform r, string n)
    {
        if (r.name == n) return r;
        for (int i = 0; i < r.childCount; i++) { Transform f = FindDeep(r.GetChild(i), n); if (f != null) return f; }
        return null;
    }
    static int Kidx(string n) { return Array.IndexOf(KP_NAME, n); }

    static List<KeyValuePair<SkinnedMeshRenderer, Mesh>> OrigMeshesOn(Transform root)
    {
        var swapped = new List<KeyValuePair<SkinnedMeshRenderer, Mesh>>();
        foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh orig;
            if (r != null && kraOrigMesh.TryGetValue(r.GetInstanceID(), out orig) && orig != null && r.sharedMesh != orig)
            { swapped.Add(new KeyValuePair<SkinnedMeshRenderer, Mesh>(r, r.sharedMesh)); r.sharedMesh = orig; }
        }
        return swapped;
    }
    static void PartsBackOn(List<KeyValuePair<SkinnedMeshRenderer, Mesh>> swapped)
    {
        foreach (var kv in swapped) if (kv.Key != null) kv.Key.sharedMesh = kv.Value;
    }
    // v112: v111 still crashed: the culprit is not his body but what hangs from his bones. Gloomsting is the human
    // hunting rifle, a skinned mesh with its own two bones (not in the skaven avatar): the de-optimize looked them up in
    // his avatar and read a null path. Everything attached under a rig bone comes off for the (de)optimize and goes back
    // on the same-named bone with the same local placement.
    class Hung { public Transform t; public string parent; public Vector3 lp, ls; public Quaternion lr; }
    static List<Hung> UnhangAll(UnitMenuController k, Transform root)
    {
        var list = new List<Hung>(); var done = new HashSet<Transform>();
        var cands = new List<Transform>();
        if (k.Equipments != null) foreach (ItemController ic in k.Equipments) if (ic != null) cands.Add(ic.transform);
        foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            // a renderer below a rig bone is an attachment: take the child of that bone
            Transform t = r.transform, a = t;
            while (a.parent != null && a.parent != root && !a.parent.name.StartsWith("rig_")) a = a.parent;
            if (a.parent != null && a.parent.name.StartsWith("rig_")) cands.Add(a);
        }
        foreach (Transform t in cands)
        {
            if (t == null || done.Contains(t) || t.parent == null || !t.IsChildOf(root)) continue;
            done.Add(t);
            list.Add(new Hung { t = t, parent = t.parent.name, lp = t.localPosition, lr = t.localRotation, ls = t.localScale });
            t.SetParent(null, true);
        }
        return list;
    }
    static void HangBack(UnitMenuController k, Transform root, List<Hung> list)
    {
        FixBonesTr(k);
        foreach (Hung h in list)
        {
            if (h.t == null) continue;
            Transform p = FindDeep(root, h.parent);
            if (p == null && k.BonesTr != null) foreach (Transform b in k.BonesTr.Values) if (b != null && b.name == h.parent) { p = b; break; }
            if (p == null) p = root;
            h.t.SetParent(p, false); h.t.localPosition = h.lp; h.t.localRotation = h.lr; h.t.localScale = h.ls;
        }
    }
    static bool kposeGuardChecked;
    const string POSE_GUARD_TAG = "v113";   // a marker left by an older version (another fix) does not switch the stance off
    static KPose KPoseFor(UnitMenuController k)
    {
        KPose p;
        int id = k.GetInstanceID();
        if (kposes.TryGetValue(id, out p) && p.ok && p.tr[0] != null) return p;
        Animator an = k.animator;
        if (an == null || an.avatar == null) return null;
        Transform root = an.transform;
        if (FindDeep(root, "rig_spine1") == null)
        {
            // v111: v110 crashed the game (native, uncatchable) inside DeoptimizeTransformHierarchy. A marker file is
            // written first and removed after: if it is still there at the next launch, that attempt killed the game
            // and the stance stays off (delete kratch/pose_crash_guard.txt to try again).
            string guard = KratchDir + "pose_crash_guard.txt";
            if (!kposeGuardChecked)
            {
                kposeGuardChecked = true;
                string prev = null; try { if (HasFile(guard)) prev = System.IO.File.ReadAllText(guard); } catch { }
                if (prev != null && prev.Contains(POSE_GUARD_TAG)) { kposeFailed = true; Log("kratch pose: the last de-optimize crashed the game, stance off (delete kratch/pose_crash_guard.txt to retry)"); return null; }
                if (prev != null) Log("kratch pose: crash marker from an older version ignored");
            }
            try { System.IO.File.WriteAllText(guard, POSE_GUARD_TAG + ": Kratch's stance was de-optimizing his rig when the game stopped.\n"); } catch { }
            // his own game meshes go back on for the de-optimize (it looks every mesh's bones up in the avatar), then his parts
            var swapped = OrigMeshesOn(root);
            var hung = UnhangAll(k, root);
            Log("kratch pose: de-optimizing with " + swapped.Count + " part(s) put back to the game's meshes, " + hung.Count + " attachment(s) off [" + string.Join(", ", hung.ConvertAll(h => h.t.name + "@" + h.parent).ToArray()) + "]");
            AnimatorUtility.DeoptimizeTransformHierarchy(an.gameObject);
            PartsBackOn(swapped);
            HangBack(k, root, hung);
            try { System.IO.File.Delete(guard); } catch { }
            Log("kratch pose: rig de-optimized (" + (FindDeep(root, "rig_spine1") != null ? "ok" : "FAILED") + ")");
        }
        p = new KPose(); p.root = root; int n = KP_NAME.Length;
        p.tr = new Transform[n]; p.ap = new Vector3[n]; p.fp = new Vector3[n]; p.aq = new Quaternion[n]; p.fq = new Quaternion[n];
        p.d = new Quaternion[n]; p.mp = new Vector3[n]; p.D = new Quaternion[n];
        int miss = 0;
        for (int i = 0; i < n; i++) { p.tr[i] = FindDeep(root, KP_NAME[i]); if (p.tr[i] == null) miss++; }
        if (miss > 0) { Log("kratch pose: " + miss + " bone(s) not found, pose off"); kposeFailed = true; return null; }
        FixBonesTr(k);
        p.restL = new Quaternion[n]; p.lastW = new Quaternion[n];
        for (int i = 0; i < n; i++) p.restL[i] = p.tr[i].localRotation;   // the animator's own pose, before any stance
        p.ok = true; kposes[id] = p;
        Log("kratch pose ready: " + n + " bones");
        return p;
    }
    // the game keeps its own table of bones (weapons, effects, the camera use it): point it at the live transforms
    static void FixBonesTr(UnitMenuController k)
    {
        if (k.BonesTr == null) return;
        var keys = new List<BoneId>(k.BonesTr.Keys); int fixedN = 0;
        foreach (BoneId b in keys)
        {
            Transform t = k.BonesTr[b];
            if (t != null) continue;
            string want = b.ToString().ToLowerInvariant();
            foreach (Transform c in k.animator.transform.GetComponentsInChildren<Transform>(true))
                if (c.name.ToLowerInvariant() == want) { k.BonesTr[b] = c; fixedN++; break; }
        }
        if (fixedN > 0) Log("kratch pose: " + fixedN + " bone link(s) repaired");
    }
    // FinishLoadingBodyParts (new body parts) rebinds the animator, which only binds new parts on an optimized rig:
    // fold the rig back first; it is de-optimized again on the next frame he rests the gun
    static void KPoseBeforeRebind(UnitMenuController k)
    {
        KPose p; int id = k.GetInstanceID();
        if (!kposes.TryGetValue(id, out p)) return;
        kposes.Remove(id);
        try
        {
            Animator an = k.animator; if (an == null) return;
            var keep = new List<string>();
            if (k.BonesTr != null) foreach (Transform t in k.BonesTr.Values) if (t != null && !keep.Contains(t.name)) keep.Add(t.name);
            keep.Add("trigger_collision");
            var swapped = OrigMeshesOn(an.transform);   // v111: same care as the de-optimize
            var hung = UnhangAll(k, an.transform);
            AnimatorUtility.OptimizeTransformHierarchy(an.gameObject, keep.ToArray());
            PartsBackOn(swapped);
            HangBack(k, an.transform, hung);
            FixBonesTr(k);
            Log("kratch pose: rig folded back for new body parts (" + keep.Count + " exposed)");
        }
        catch (Exception e) { kposeFailed = true; Log("kratch pose fold failed: " + e.Message); }
    }

    // v131: some of his clips (the borrowed rifle ones) do not key every bone: after the stance let go, his head kept
    // the stance's angle while he walked. A bone still exactly where the stance left it is not driven by the animator:
    // ease it back to his own pose.
    static void KPoseMark(UnitMenuController k)
    {
        KPose p; if (!kposes.TryGetValue(k.GetInstanceID(), out p) || !p.ok || p.restL == null) return;
        for (int i = 0; i < p.tr.Length; i++) if (p.tr[i] != null) p.lastW[i] = p.tr[i].localRotation;
        p.wrote = true;
    }
    // v134: the rifle clips are a human marksman's; on his skaven neck their head angle points his snout at the sky.
    // While one plays (and the stance is not posing him) his neck and head keep his own skaven carry.
    static int kHeadLogs;
    static void KHumanHeadFix(UnitMenuController k)
    {
        KPose p; if (!kposes.TryGetValue(k.GetInstanceID(), out p) || !p.ok || p.restL == null || k.animator == null) return;
        string c = TopClip(k.animator);
        bool human = c.StartsWith("mer_");
        p.headW = Mathf.MoveTowards(p.headW, human ? 1f : 0f, Time.deltaTime * 5f);
        if (p.headW <= 0f) { p.hInit = false; return; }
        int iN = Kidx("rig_neck1"), iH = Kidx("rig_head");
        if (iN < 0 || iH < 0 || p.tr[iN] == null || p.tr[iH] == null) return;
        Transform neck = p.tr[iN], head = p.tr[iH];
        // v140: neck and head are rebuilt in their own parents' space from his skaven rest pose. Of the marksman clip
        // only its short-term motion is kept: each bone's deviation from a slow running average of the clip (the bob of
        // the run, a glance), capped at 14 degrees, then smoothed. No world angles, no angle-axis splitting, so nothing
        // flips from frame to frame, and the head rides his chest instead of the human gunner's posture.
        Quaternion lN = neck.localRotation, lH = head.localRotation;
        float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.1f);
        if (!p.hInit) { p.avgN = lN; p.avgH = lH; p.smN = p.restL[iN]; p.smH = p.restL[iH]; p.hInit = true; }
        p.avgN = Quaternion.Slerp(p.avgN, lN, dt * 0.9f); p.avgH = Quaternion.Slerp(p.avgH, lH, dt * 0.9f);
        Quaternion wN = p.restL[iN] * Cap(Quaternion.Inverse(p.avgN) * lN, 14f);
        Quaternion wH = p.restL[iH] * Cap(Quaternion.Inverse(p.avgH) * lH, 14f);
        float sm = Mathf.Clamp01(dt * 14f);
        p.smN = Quaternion.Slerp(p.smN, wN, sm); p.smH = Quaternion.Slerp(p.smH, wH, sm);
        neck.localRotation = Quaternion.Slerp(lN, p.smN, p.headW);
        head.localRotation = Quaternion.Slerp(lH, p.smH, p.headW);
        if (human && kHeadLogs < 3) { kHeadLogs++; Log("kratch: skaven head kept over the marksman clip " + c); }
    }
    static Quaternion Cap(Quaternion q, float maxDeg)
    {
        if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);   // the short way round
        float ang = Quaternion.Angle(Quaternion.identity, q);
        return ang <= maxDeg ? q : Quaternion.Slerp(Quaternion.identity, q, maxDeg / ang);
    }
    static void KPoseRelease(UnitMenuController k)
    {
        KPose p; if (!kposes.TryGetValue(k.GetInstanceID(), out p) || !p.ok || p.restL == null || !p.wrote) return;
        bool any = false; float a = Mathf.Clamp01(Time.deltaTime * 6f);
        for (int i = 0; i < p.tr.Length; i++)
        {
            Transform t = p.tr[i]; if (t == null) continue;
            if (Quaternion.Angle(t.localRotation, p.lastW[i]) > 0.01f) continue;   // the animator moved it: leave it
            if (Quaternion.Angle(t.localRotation, p.restL[i]) < 0.05f) { t.localRotation = p.restL[i]; p.lastW[i] = t.localRotation; continue; }
            t.localRotation = Quaternion.Slerp(t.localRotation, p.restL[i], a); p.lastW[i] = t.localRotation; any = true;
        }
        if (!any) p.wrote = false;
    }

    static float Bump(float u, float a, float b, float ramp)
    {
        if (u <= a || u >= b) return 0f;
        return Smooth(Mathf.Clamp01((u - a) / ramp)) * Smooth(Mathf.Clamp01((b - u) / ramp));
    }

    // returns true when it posed him (RestGun is then skipped)
    static bool KratchPose(UnitMenuController k)
    {
        if (!PoseOn()) return false;
        Slave s;
        if (!slaves.TryGetValue(k, out s) || s.rest <= 0.001f || s.pavise == null || s.go == null || !s.go.activeSelf) return false;
        if (k.BonesTr == null || k.Equipments == null || k.unit == null) return false;
        int slot = (int)k.unit.ActiveWeaponSlot;
        if (slot < 0 || slot >= k.Equipments.Count) return false;
        ItemController ic = k.Equipments[slot]; Item wpn = k.unit.Items[slot];
        if (ic == null || wpn == null || B((int)wpn.Id) != KRATCH_JEZZAIL) return false;
        Transform gt = ic.transform; if (!InHandBone(k, wpn, gt)) return false;
        KPose p = KPoseFor(k); if (p == null) return false;
        Transform kt = k.transform; int n = KP_NAME.Length;
        float w = Smooth(s.rest);
        Vector3 g0p = gt.position; Quaternion g0q = gt.rotation;   // the gun as carried (GripJezzail)

        // what the animator is playing: shot and reload are timed from it
        Animator an = k.animator;
        AnimatorStateInfo si = an.GetCurrentAnimatorStateInfo(0);
        AnimatorClipInfo[] ci = an.GetCurrentAnimatorClipInfo(0);
        AnimationClip top = null; float bw = 0f;
        foreach (AnimatorClipInfo c in ci) if (c.clip != null && c.weight > bw) { bw = c.weight; top = c.clip; }
        string cn = top != null ? top.name : "";
        bool shoot = cn.Contains("range"), reload = cn.Contains("reload");
        float u = si.loop ? si.normalizedTime % 1f : Mathf.Clamp01(si.normalizedTime);
        if (cn != p.clip) { p.clip = cn; p.shotU = -1f; p.loggedEvents = false; }
        if (shoot && p.shotU < 0f)
        {
            p.shotU = 0.25f;
            if (top != null && top.length > 0f && top.events != null && top.events.Length > 0) p.shotU = Mathf.Clamp01(top.events[0].time / top.length);
            if (!p.loggedEvents && kposeLogs < 8)
            {
                p.loggedEvents = true; kposeLogs++;
                string ev = ""; if (top != null && top.events != null) foreach (AnimationEvent e in top.events) ev += " " + e.functionName + "@" + (top.length > 0 ? (e.time / top.length).ToString("0.00") : "?");
                Log("kratch pose: shot clip " + cn + " len " + (top != null ? top.length.ToString("0.00") : "?") + " events" + ev);
            }
        }
        float kick = 0f;
        if (shoot && u >= p.shotU) { float dt = (u - p.shotU) * (top != null ? top.length : 1f); kick = Mathf.Exp(-dt * 7f) * Mathf.Clamp01(dt * 40f); }
        kick = Mathf.Max(kick, ShotKick(k));   // v225: timed from the real shot, and the clip's own guess as a fallback
        float rl = reload ? Bump(u, 0.02f, 0.96f, 0.12f) : 0f;

        // the stance plus this frame's life: breathing, scanning, the jaw
        p.clock += Time.deltaTime; float t = p.clock;
        for (int i = 0; i < n; i++) p.d[i] = KP_DELTA[i];
        int iS2 = Kidx("rig_spine2"), iS3 = Kidx("rig_spine3"), iN = Kidx("rig_neck1"), iH = Kidx("rig_head"), iM = Kidx("rig_mouth");
        float breath = Mathf.Sin(t * 1.6f);
        if (iS2 >= 0) p.d[iS2] = p.d[iS2] * Quaternion.AngleAxis(1.2f * breath - 6f * kick, Vector3.right) * Quaternion.AngleAxis(7f * rl, Vector3.up);
        if (iS3 >= 0) p.d[iS3] = p.d[iS3] * Quaternion.AngleAxis(0.8f * Mathf.Sin(t * 1.6f + 0.5f) - 9f * kick, Vector3.right);
        float scan = (1.6f * Mathf.Sin(t * 0.37f) + 0.8f * Mathf.Sin(t * 0.91f + 1.3f)) * (1f - rl);
        if (iN >= 0) p.d[iN] = p.d[iN] * Quaternion.AngleAxis(scan, Vector3.up) * Quaternion.AngleAxis(-8f * kick - 10f * rl, Vector3.right);
        float sniff = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 2.3f)), 6f);
        if (iH >= 0) p.d[iH] = p.d[iH] * Quaternion.AngleAxis(1.5f * sniff - 6f * kick, Vector3.right);
        // v113: the jaw is no longer pinned by the stance: the animator's own mouth rides on the posed head (below), with
        // chatter, a snarl at the shot and muttering through the reload on top
        float jawX = 0f;
        if (iM >= 0)
        {
            float burst = Mathf.Repeat(t, 3.7f) < 0.6f ? 1f : 0f;
            jawX = 5f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 1.1f)), 2f) + burst * 4f * (0.5f + 0.5f * Mathf.Sin(t * 70f)) + 14f * kick + 9f * rl * (0.5f + 0.5f * Mathf.Sin(t * 6f));
        }

        // capture the animator's pose, then FK the stance in his own frame
        for (int i = 0; i < n; i++) { p.ap[i] = p.tr[i].position; p.aq[i] = p.tr[i].rotation; }
        for (int i = 0; i < n; i++)
        {
            int par = KP_PAR[i];
            if (par < 0) { p.D[i] = p.d[i]; p.mp[i] = KP_BPOS[i]; }
            else { p.D[i] = p.D[par] * p.d[i]; p.mp[i] = p.mp[par] + p.D[par] * (KP_BPOS[i] - KP_BPOS[par]); }
            p.tr[i].position = kt.TransformPoint(p.mp[i]);
            p.tr[i].rotation = kt.rotation * p.D[i] * KP_BROT[i];
        }
        if (iM >= 0 && iH >= 0)
        {
            Quaternion la = Quaternion.Inverse(p.aq[iH]) * p.aq[iM]; Vector3 lp = Quaternion.Inverse(p.aq[iH]) * (p.ap[iM] - p.ap[iH]);
            Transform M = p.tr[iM], H = p.tr[iH];
            M.rotation = H.rotation * la; M.position = H.position + H.rotation * lp;
            Vector3 hinge = kt.rotation * (p.D[iM] * Vector3.right);
            M.rotation = Quaternion.AngleAxis(jawX, hinge) * M.rotation;
        }

        // the gun: eyepiece just ahead of his telescope eye, barrel laid into the groove
        Transform hd = p.tr[iH];
        Vector3 T = hd.TransformPoint(EYE_TIP), N = s.pavise.TransformPoint(PAVISE_REST);
        Vector3 A = T + Vector3.up * (EYEPIECE.z - JEZ_BZ);
        Vector3 aim = (N - A).normalized;
        Vector3 dir = gt.TransformDirection(Vector3.left);
        gt.rotation = Quaternion.FromToRotation(dir, aim) * gt.rotation;
        RollUpright(ic, gt);
        Vector3 ep = GunPoint(ic, EYEPIECE);
        if (ep != Vector3.zero) gt.position += T + aim * EYE_GAP - ep;
        Vector3 rgt = Vector3.Cross(Vector3.up, aim).normalized;
        if (kick > 0.001f)
        {
            gt.position -= aim * 0.045f * kick;   // v225: a real kick: the gun slides back in the groove and the muzzle jumps
            gt.rotation = Quaternion.AngleAxis(-9f * kick, rgt) * gt.rotation;
        }
        if (rl > 0.001f)
        {
            // reloading: the barrel stays in the groove, the butt drops so he can reach the breech
            Quaternion tilt = Quaternion.AngleAxis(-24f * rl, rgt);
            gt.position = N + tilt * (gt.position - N); gt.rotation = tilt * gt.rotation;
        }
        Vector3 gp = gt.position; Quaternion gq = gt.rotation;

        // arms onto the gun
        // v113: the right paw wraps the stock wrist from the right, thumb over the top, the index finger laid on the
        // trigger; the left paw lies palm-up under the fore-stock, fingers curled up its right flank
        Vector3 g0 = GunPoint(ic, new Vector3(0f, 0f, JEZ_BZ));
        Vector3 gy = (GunPoint(ic, new Vector3(0f, 1f, JEZ_BZ)) - g0).normalized;
        Vector3 gdn = (GunPoint(ic, new Vector3(0f, 0f, JEZ_BZ + 1f)) - g0).normalized;
        Vector3 grt = (GunPoint(ic, new Vector3(1f, 0f, JEZ_BZ)) - g0).normalized;
        Vector3 grip = GunPoint(ic, KP_GRIP_PALM), cradle = GunPoint(ic, KP_CRADLE);
        Vector3 rTarget = grip;
        if (rl > 0.001f)
        {
            // the paw goes pouch -> breech twice, then back to the grip
            Vector3 pouch = PouchPoint(p, kt), breech = GunPoint(ic, new Vector3(0.05f, 0.02f, -0.07f));
            float ph = Mathf.Clamp01((u - 0.08f) / 0.80f) * 2f; float c = ph - Mathf.Floor(ph); if (ph >= 2f) c = 1f;
            Vector3 cyc = c < 0.45f ? Vector3.Lerp(grip, pouch, Smooth(c / 0.45f)) : Vector3.Lerp(pouch, breech, Smooth((c - 0.45f) / 0.55f));
            if (ph >= 2f) cyc = grip;
            float back = Smooth(Mathf.Clamp01((u - 0.88f) / 0.08f));
            rTarget = Vector3.Lerp(cyc, grip, back);
        }
        float onGrip = 1f - rl * (1f - Smooth(Mathf.Clamp01((u - 0.88f) / 0.08f)));
        ArmIK(p, "R", rTarget, kt.TransformPoint(KP_POLE_R));
        ArmIK(p, "L", cradle, kt.TransformPoint(KP_POLE_L));
        HandGrip(p, "R", (gdn + 0.35f * gy).normalized, -grt, onGrip, 68f, 30f, 38f);
        HandGrip(p, "L", (grt + 0.45f * gy).normalized, -gdn, 1f, 58f, 58f, 25f);

        // blend from the animator's pose by how far he has settled onto the pavise
        for (int i = 0; i < n; i++) { p.fp[i] = p.tr[i].position; p.fq[i] = p.tr[i].rotation; }
        if (w < 0.999f)
            for (int i = 0; i < n; i++) { p.tr[i].position = Vector3.Lerp(p.ap[i], p.fp[i], w); p.tr[i].rotation = Quaternion.Slerp(p.aq[i], p.fq[i], w); }
        gt.position = Vector3.Lerp(g0p, gp, w); gt.rotation = Quaternion.Slerp(g0q, gq, w);
        return true;
    }

    // v107: the mouth of the shot bag on his right hip (kratch/look/parts.py), carried by the pelvis bone the bag is skinned to
    static readonly Vector3 KP_POUCH = new Vector3(0.1705f, 0.7330f, 0.2873f);
    static Vector3 PouchPoint(KPose p, Transform kt)
    {
        int i = Kidx("rig_pelvis");
        if (i < 0) return kt.TransformPoint(KP_POUCH);
        return p.tr[i].position + p.tr[i].rotation * (Quaternion.Inverse(KP_BROT[i]) * (KP_POUCH - KP_BPOS[i]));
    }

    static void ArmIK(KPose p, string side, Vector3 target, Vector3 pole)
    {
        int a = Kidx("rig_" + side + "Arm11"), b = Kidx("rig_" + side + "Arm21"), c = Kidx("rig_" + side + "ArmPalm");
        if (a < 0 || b < 0 || c < 0) return;
        Transform S = p.tr[a], E = p.tr[b], W = p.tr[c];
        float l1 = (E.position - S.position).magnitude, l2 = (W.position - E.position).magnitude;
        Vector3 dv = target - S.position; float dist = dv.magnitude; if (dist < 1e-4f) return;
        Vector3 dirv = dv / dist; float dc = Mathf.Min(dist, (l1 + l2) * 0.999f);
        Vector3 pv = pole - S.position; pv -= dirv * Vector3.Dot(pv, dirv); if (pv.sqrMagnitude < 1e-8f) pv = Vector3.down; pv.Normalize();
        float ad = (l1 * l1 - l2 * l2 + dc * dc) / (2f * dc); float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - ad * ad));
        Vector3 ew = S.position + dirv * ad + pv * h, ww = S.position + dirv * dc;
        S.rotation = Quaternion.FromToRotation(E.position - S.position, ew - S.position) * S.rotation;
        E.rotation = Quaternion.FromToRotation(W.position - E.position, ww - E.position) * E.rotation;
    }
    // v113: turn the paw so its palm faces n with the fingers along f (w: how much), then close the fingers round
    // whatever lies against the palm: index..pinky by `curl` degrees a joint, the index alone by `trig`, the thumb by `thumb`
    static void HandGrip(KPose p, string side, Vector3 f, Vector3 n, float w, float curl, float trig, float thumb)
    {
        int ip = Kidx("rig_" + side + "ArmPalm"); if (ip < 0) return;
        Transform W = p.tr[ip];
        Vector3 fc, nc;
        if (!PawFrame(p, side, out fc, out nc)) return;
        if (w > 0.001f)
        {
            n = (n - f * Vector3.Dot(n, f)).normalized;
            Quaternion want = Quaternion.LookRotation(f, n) * Quaternion.Inverse(Quaternion.LookRotation(fc, nc));
            float ang; Vector3 axis; want.ToAngleAxis(out ang, out axis);
            if (ang > 180f) ang -= 360f;
            ang = Mathf.Clamp(ang, -125f, 125f) * w;   // no wrist ever turns all the way round
            if (axis.sqrMagnitude > 1e-8f && Mathf.Abs(ang) > 0.01f) W.rotation = Quaternion.AngleAxis(ang, axis) * W.rotation;
            if (!PawFrame(p, side, out fc, out nc)) return;
        }
        float k = 0.55f + 0.45f * w;   // off the gun the paw half opens
        foreach (string d in DIGITS)
        {
            int i1 = Kidx("rig_" + side + "ArmDigit" + d + "1"), i2 = Kidx("rig_" + side + "ArmDigit" + d + "2");
            if (i1 < 0 || i2 < 0) continue;
            float deg = (d == "1" ? thumb : d == "2" ? trig : curl) * k;
            for (int j = 0; j < 2; j++)
            {
                Transform b = p.tr[j == 0 ? i1 : i2];
                Vector3 sd = j == 0 ? p.tr[i2].position - b.position : b.position - p.tr[i1].position;
                Vector3 axis = Vector3.Cross(sd, nc); if (axis.sqrMagnitude < 1e-10f) continue;
                b.rotation = Quaternion.AngleAxis(deg * (j == 0 ? 1f : 1.2f), axis.normalized) * b.rotation;
            }
        }
    }
    // the paw's own frame from its bones: fingers forward (f), palm normal (n)
    static readonly string[] DIGITS = { "1", "2", "3", "4", "5" };
    static bool PawFrame(KPose p, string side, out Vector3 f, out Vector3 n)
    {
        f = n = Vector3.zero;
        int ip = Kidx("rig_" + side + "ArmPalm"), i2 = Kidx("rig_" + side + "ArmDigit21"), i3 = Kidx("rig_" + side + "ArmDigit31"),
            i4 = Kidx("rig_" + side + "ArmDigit41"), i5 = Kidx("rig_" + side + "ArmDigit51");
        if (ip < 0 || i2 < 0 || i3 < 0 || i4 < 0 || i5 < 0) return false;
        Vector3 w = p.tr[ip].position;
        f = (p.tr[i2].position + p.tr[i3].position + p.tr[i4].position) / 3f - w;
        Vector3 a = p.tr[i5].position - p.tr[i2].position;
        n = Vector3.Cross(f, a) * (side == "R" ? -1f : 1f);
        if (f.sqrMagnitude < 1e-10f || n.sqrMagnitude < 1e-10f) return false;
        f.Normalize(); n = (n - f * Vector3.Dot(n, f)).normalized;
        return true;
    }
    // v113: the right palm sits on the right of the stock wrist, high, so the fingers hang down round it
    static readonly Vector3 KP_GRIP_PALM = new Vector3(0.055f, -0.082f, -0.020f);
}
