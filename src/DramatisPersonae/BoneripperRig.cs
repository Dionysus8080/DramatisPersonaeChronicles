// v278b: Boneripper's rig. His part meshes are skinned by the game's optimised skeleton (no bone transforms to hang
// things on), so the lower arms and the censers live in a skinned mesh of their own with three bones of ours:
//   LS  the lower shoulder (child of the rig object), LE the lower elbow (child of LS), UH the paw's censer.
// Each frame the arm part is baked and four marker triples in it (rigid on his chest, upper arm, forearm and paw bones;
// from <arm>.rig.aug) give those bones' poses. UH copies the paw. The lower arm copies the same side's upper arm and
// elbow, softened, a little behind (follow-through), and a guard tests its elbow, forearm and censer against his body,
// his real arm and the paw's censer: a pose that would cut into them is eased back toward the rest pose (or swung
// clear), so the arms never pass through each other. Head markers (<head_01>.rig.aug) carry the breath the same way.
// Data: StreamingAssets/boneripper/boneripper_rig_L.txt / _R.txt (arms278.py). Switch: boneripper/disable_rig.txt.
using System;
using System.Collections.Generic;
using UnityEngine;

public class BoneripperRig : MonoBehaviour
{
    public SkinnedMeshRenderer arm, lower; public Transform LS, LE, UH;
    public int armN; public Vector3 S2, E2, W0, CU; public float k = 0.8f, maxAng = 70f;
    public Vector3[] smpP; public bool[] smpF; public float[] smpR;
    public Vector3[] bodyP, bodyN;
    public string side;
    Mesh bake; Quaternion qu = Quaternion.identity, qf = Quaternion.identity; bool first = true; int frames, bad, guarded;
    Vector3[] bw, bn;
    void LateUpdate()
    {
        try { Step(); }
        catch (Exception e) { DramatisPersonae.RigFailed(this, e.Message); }
    }
    static bool Frame(Vector3[] v, int i, float inv, out Vector3 o, out Quaternion q, out float s)
    {
        o = v[i] * inv; Vector3 x = v[i + 1] - v[i], y = v[i + 2] - v[i];
        s = x.magnitude * inv / 0.1f; q = Quaternion.identity;
        if (s < 1e-4f || y.sqrMagnitude < 1e-12f) return false;
        x.Normalize(); y = (y - x * Vector3.Dot(x, y)).normalized;
        q = Quaternion.LookRotation(Vector3.Cross(x, y), y); return true;
    }
    void Step()
    {
        if (arm == null || lower == null) { Destroy(gameObject); return; }
        lower.enabled = arm.enabled;
        if (!arm.enabled) return;
        Material[] am = arm.sharedMaterials, lm = lower.sharedMaterials;
        if (am.Length > 0 && (lm.Length == 0 || lm[0] != am[0])) lower.sharedMaterials = new Material[] { am[0] };
        if (bake == null) bake = new Mesh();
        arm.BakeMesh(bake);
        Vector3[] v = bake.vertices; int mk = v.Length - 12;
        if (mk < armN) { if (++bad > 30) throw new Exception("baked arm has " + v.Length + " vertices"); return; }
        float ls = arm.transform.lossyScale.x; float inv = Mathf.Abs(ls) > 1e-4f ? 1f / ls : 1f;
        Vector3 osp, oup, ofo, oha; Quaternion rsp, rup, rfo, rha; float s0, s1, s2, s3;
        if (!Frame(v, mk, inv, out osp, out rsp, out s0) | !Frame(v, mk + 3, inv, out oup, out rup, out s1) |
            !Frame(v, mk + 6, inv, out ofo, out rfo, out s2) | !Frame(v, mk + 9, inv, out oha, out rha, out s3))
        { if (++bad > 30) throw new Exception("markers collapsed"); return; }
        float sc = s0;
        // the paw's censer: exactly on the paw
        UH.localPosition = oha; UH.localRotation = rha; UH.localScale = Vector3.one * s3;
        // the lower arm: the same side's upper arm and elbow, relative to the chest, softened
        Quaternion du = Quaternion.RotateTowards(Quaternion.identity, Quaternion.Inverse(rsp) * rup, maxAng);
        Quaternion dfo = Quaternion.RotateTowards(Quaternion.identity, Quaternion.Inverse(rup) * rfo, maxAng);
        // what the pose may not cut into: his body (rigid with the chest), his real arm (as baked), the paw's censer
        if (bw == null || bw.Length != bodyP.Length) { bw = new Vector3[bodyP.Length]; bn = new Vector3[bodyP.Length]; }
        for (int i = 0; i < bodyP.Length; i++) { bw[i] = osp + rsp * ((bodyP[i] - S2) * sc); bn[i] = rsp * bodyN[i]; }
        Vector3[] an = bake.normals;
        Vector3 cc = oha + rha * ((CU - W0) * s3); float cr = 0.27f * s3;
        Quaternion tu = Quaternion.identity, tf = Quaternion.identity; float best = float.MinValue; bool clear = false;
        for (int c = 0; c < 7 && !clear; c++)
        {
            Quaternion cu, cf;
            if (c < 5) { float f = k * (1f - c * 0.25f); cu = Quaternion.Slerp(Quaternion.identity, du, f); cf = Quaternion.Slerp(Quaternion.identity, dfo, f); }
            else if (c == 5) { cu = Quaternion.AngleAxis(side == "L" ? -22f : 22f, Vector3.forward); cf = Quaternion.identity; }   // swung outward
            else { cu = Quaternion.AngleAxis(-22f, Vector3.right); cf = Quaternion.identity; }                                    // swung forward
            float sco = Clearance(v, an, osp, rsp * cu, cf, sc, cc, cr);
            if (sco >= 0f) { tu = cu; tf = cf; clear = true; if (c > 0) guarded++; }
            else if (sco > best) { best = sco; tu = cu; tf = cf; }
        }
        if (!clear) guarded++;
        float a = first ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 12f);
        qu = Quaternion.Slerp(qu, tu, a); qf = Quaternion.Slerp(qf, tf, a); first = false;
        LS.localPosition = osp; LS.localRotation = rsp * qu; LS.localScale = Vector3.one * sc;
        LE.localPosition = E2 - S2; LE.localRotation = qf;
        if (++frames == 90) DramatisPersonae.RigRunning(this, "scale " + sc.ToString("0.000") + " (renderer " + ls.ToString("0.000") + "), guard eased " + guarded + " of 90 frames");
    }
    // the smallest margin of the lower arm's sample points against everything it must not cut into (< 0: a cut)
    float Clearance(Vector3[] v, Vector3[] an, Vector3 osp, Quaternion rls, Quaternion cf, float sc, Vector3 cc, float cr)
    {
        Vector3 le = osp + rls * ((E2 - S2) * sc); Quaternion rle = rls * cf;
        float m = float.MaxValue;
        for (int i = 0; i < smpP.Length; i++)
        {
            Vector3 p = smpF[i] ? le + rle * ((smpP[i] - E2) * sc) : osp + rls * ((smpP[i] - S2) * sc);
            float r = smpR[i] * sc;
            for (int j = 0; j < bw.Length; j++)
            {
                Vector3 d = p - bw[j]; if (d.sqrMagnitude > (r + 0.25f) * (r + 0.25f)) continue;
                m = Mathf.Min(m, Vector3.Dot(d, bn[j]) - r);
            }
            for (int j = 0; j < armN && j < an.Length; j++)
            {
                Vector3 d = p - v[j]; if (d.sqrMagnitude > (r + 0.2f) * (r + 0.2f)) continue;
                m = Mathf.Min(m, Vector3.Dot(d, an[j]) - r);
            }
            m = Mathf.Min(m, (p - cc).magnitude - r - cr);
        }
        return m;
    }
}

// the breath: three markers on his skull, baked from the head part each frame
public class BoneripperHeadRig : MonoBehaviour
{
    public SkinnedMeshRenderer head; public Transform breath; public Vector3 P, D;
    Mesh bake; int bad;
    void LateUpdate()
    {
        try
        {
            if (head == null || breath == null) { Destroy(this); return; }
            if (!head.gameObject.activeInHierarchy) return;
            if (bake == null) bake = new Mesh();
            head.BakeMesh(bake);
            Vector3[] v = bake.vertices; int mk = v.Length - 3; if (mk < 0) return;
            float ls = head.transform.lossyScale.x; float inv = Mathf.Abs(ls) > 1e-4f ? 1f / ls : 1f;
            Vector3 x = v[mk + 1] - v[mk], y = v[mk + 2] - v[mk];
            if (x.sqrMagnitude < 1e-12f) { if (++bad > 30) Destroy(this); return; }
            x.Normalize(); y = (y - x * Vector3.Dot(x, y)).normalized;
            Quaternion q = Quaternion.LookRotation(Vector3.Cross(x, y), y);
            breath.localPosition = v[mk] * inv; breath.localRotation = q * Quaternion.LookRotation(D.normalized);
        }
        catch (Exception e) { Debug.Log("[Personae] Boneripper breath rig off: " + e.Message); Destroy(this); }
    }
}

public static partial class DramatisPersonae
{
    class RigJob { public SkinnedMeshRenderer smr; public Mesh full, orig; public string side; }
    static readonly List<RigJob> rigPending = new List<RigJob>();
    static readonly Dictionary<SkinnedMeshRenderer, Mesh> rigFull = new Dictionary<SkinnedMeshRenderer, Mesh>();
    static bool rigOff { get { return HasFile(BoneDir + "disable_rig.txt"); } }
    static string RigSideFor(string mesh)
    {
        if (mesh == "ska_ogre_arml_cloth_01_LOD0" && System.IO.File.Exists(BoneDir + "boneripper_rig_L.txt")) return "L";
        if (mesh == "ska_ogre_armr_cloth_01_LOD0" && System.IO.File.Exists(BoneDir + "boneripper_rig_R.txt")) return "R";
        return null;
    }
    static Vector3 V3(string[] p, int i)
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        return new Vector3(float.Parse(p[i], ci), float.Parse(p[i + 1], ci), float.Parse(p[i + 2], ci));
    }
    // builds the rig for every arm dressed this pass; returns how many run
    static int StartBoneripperRigs()
    {
        int n = 0;
        foreach (RigJob j in rigPending)
        {
            try { if (StartRig(j)) n++; }
            catch (Exception e)
            {
                Log("Boneripper rig " + j.side + " failed: " + e.Message + " (the arm keeps its censers, fixed on the chest)");
                if (j.smr != null) { Transform old = j.smr.transform.Find("boneripper_rig"); if (old != null) UnityEngine.Object.Destroy(old.gameObject); j.smr.sharedMesh = j.full; }
            }
        }
        rigPending.Clear();
        try { if (n > 0) TestSeen("br_lore"); } catch { }
        return n;
    }
    static bool StartRig(RigJob j)
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        string[] lines = System.IO.File.ReadAllLines(BoneDir + "boneripper_rig_" + j.side + ".txt");
        int augnv = 0, u0 = 0, a0 = 0, a1 = 0; Vector3 S2 = Vector3.zero, E2 = Vector3.zero, W0 = Vector3.zero, CU = Vector3.zero, CL = Vector3.zero;
        float k = 0.8f, maxAng = 70f; float[] lew = null;
        var sp = new List<Vector3>(); var sf = new List<bool>(); var sr = new List<float>(); var bp = new List<Vector3>(); var bnm = new List<Vector3>();
        foreach (string ln in lines)
        {
            string[] p = ln.Trim().Split(' '); if (p.Length < 2) continue;
            switch (p[0])
            {
                case "augnv": augnv = int.Parse(p[1], ci); break;
                case "upper": u0 = int.Parse(p[1], ci); a0 = int.Parse(p[2], ci); break;
                case "lower": a1 = int.Parse(p[2], ci); break;
                case "pivots": S2 = V3(p, 1); E2 = V3(p, 4); W0 = V3(p, 7); break;
                case "fires": CU = V3(p, 1); CL = V3(p, 4); break;
                case "follow": k = float.Parse(p[1], ci); maxAng = float.Parse(p[2], ci); break;
                case "sample": sf.Add(p[1] == "f"); sp.Add(V3(p, 2)); sr.Add(float.Parse(p[5], ci)); break;
                case "body": bp.Add(V3(p, 1)); bnm.Add(V3(p, 4)); break;
                case "lew": lew = new float[p.Length - 1]; for (int i = 1; i < p.Length; i++) lew[i - 1] = float.Parse(p[i], ci); break;
            }
        }
        object[] a = AugData(BoneDir + j.orig.name + ".lore.aug");
        if (a == null) throw new Exception("no lore geometry");
        Vector3[] av = (Vector3[])a[0], an = (Vector3[])a[1]; Vector2[] auv = (Vector2[])a[2]; int[] at = (int[])a[4];
        if (av.Length != augnv || lew == null || lew.Length != a1 - a0) throw new Exception("rig data does not match the arm (" + av.Length + " vs " + augnv + ")");
        // the rig's own mesh: the paw's censer (bone 2), the lower arm and its censer (bones 0 and 1)
        int nv = a1 - u0;
        Vector3[] V = new Vector3[nv], N = new Vector3[nv]; Vector2[] UV = new Vector2[nv]; BoneWeight[] BW = new BoneWeight[nv];
        for (int i = 0; i < nv; i++)
        {
            int s = u0 + i; V[i] = av[s]; N[i] = an[s]; UV[i] = auv[s];
            BoneWeight w = new BoneWeight();
            if (s < a0) { w.boneIndex0 = 2; w.weight0 = 1f; }
            else { float f = Mathf.Clamp01(lew[s - a0]); w.boneIndex0 = 0; w.weight0 = 1f - f; w.boneIndex1 = 1; w.weight1 = f; }
            BW[i] = w;
        }
        var T = new List<int>();
        for (int i = 0; i + 2 < at.Length; i += 3)
            if (at[i] >= u0 && at[i] < a1 && at[i + 1] >= u0 && at[i + 1] < a1 && at[i + 2] >= u0 && at[i + 2] < a1)
            { T.Add(at[i] - u0); T.Add(at[i + 1] - u0); T.Add(at[i + 2] - u0); }
        Vector4[] TG = new Vector4[nv];
        for (int i = 0; i < nv; i++) TG[i] = new Vector4(1, 0, 0, 1);
        for (int i = 0; i + 2 < T.Count; i += 3)
        {
            int ia = T[i], ib = T[i + 1], ic = T[i + 2];
            Vector3 e1 = V[ib] - V[ia], e2 = V[ic] - V[ia]; Vector2 d1 = UV[ib] - UV[ia], d2 = UV[ic] - UV[ia];
            float r = d1.x * d2.y - d2.x * d1.y; if (Mathf.Abs(r) < 1e-12f) continue; r = 1f / r;
            Vector3 tt = (e1 * d2.y - e2 * d1.y) * r, bb = (e2 * d1.x - e1 * d2.x) * r;
            Vector3 nn = N[ia]; tt = (tt - nn * Vector3.Dot(nn, tt)).normalized;
            float hw = Vector3.Dot(Vector3.Cross(nn, tt), bb) < 0f ? -1f : 1f;
            Vector4 T4 = new Vector4(tt.x, tt.y, tt.z, hw); TG[ia] = T4; TG[ib] = T4; TG[ic] = T4;
        }
        Mesh m = new Mesh(); m.name = "boneripper_rig_" + j.side;
        m.vertices = V; m.normals = N; m.tangents = TG; m.uv = UV; m.boneWeights = BW; m.triangles = T.ToArray();
        m.bindposes = new Matrix4x4[] { Matrix4x4.TRS(-S2, Quaternion.identity, Vector3.one), Matrix4x4.TRS(-E2, Quaternion.identity, Vector3.one), Matrix4x4.TRS(-W0, Quaternion.identity, Vector3.one) };
        m.RecalculateBounds();
        // the rig object under the arm part, its three bones and its renderer
        Transform old = j.smr.transform.Find("boneripper_rig"); if (old != null) UnityEngine.Object.Destroy(old.gameObject);
        GameObject go = new GameObject("boneripper_rig");
        go.layer = j.smr.gameObject.layer;
        go.transform.SetParent(j.smr.transform, false);
        Transform LS = new GameObject("boneripper_lower_shoulder").transform; LS.SetParent(go.transform, false); LS.localPosition = S2;
        Transform LE = new GameObject("boneripper_lower_elbow").transform; LE.SetParent(LS, false); LE.localPosition = E2 - S2;
        Transform UH = new GameObject("boneripper_paw").transform; UH.SetParent(go.transform, false); UH.localPosition = W0;
        GameObject rgo = new GameObject("boneripper_rig_mesh"); rgo.layer = go.layer; rgo.transform.SetParent(go.transform, false);
        SkinnedMeshRenderer r2 = rgo.AddComponent<SkinnedMeshRenderer>();
        r2.sharedMesh = m; r2.bones = new Transform[] { LS, LE, UH }; r2.rootBone = LS;
        r2.updateWhenOffscreen = true;
        Material[] am = j.smr.sharedMaterials; if (am.Length > 0) r2.sharedMaterials = new Material[] { am[0] };
        r2.shadowCastingMode = j.smr.shadowCastingMode; r2.receiveShadows = j.smr.receiveShadows;
        BoneripperRig rig = go.AddComponent<BoneripperRig>();
        rig.arm = j.smr; rig.lower = r2; rig.LS = LS; rig.LE = LE; rig.UH = UH; rig.side = j.side;
        rig.armN = j.orig.vertexCount; rig.S2 = S2; rig.E2 = E2; rig.W0 = W0; rig.CU = CU; rig.k = k; rig.maxAng = maxAng;
        rig.smpP = sp.ToArray(); rig.smpF = sf.ToArray(); rig.smpR = sr.ToArray(); rig.bodyP = bp.ToArray(); rig.bodyN = bnm.ToArray();
        rigFull[j.smr] = j.full;
        // the warpfire rides the censers
        AddRigFire(UH, CU - W0, "boneripper_warpfire", true);
        AddRigFire(LE, CL - E2, "boneripper_lower_warpfire", false);
        Log("Boneripper rig " + j.side + ": " + nv + " vertices on 3 bones, " + rig.smpP.Length + " guard points, " + rig.bodyP.Length + " body points");
        return true;
    }
    static void AddRigFire(Transform t, Vector3 local, string name, bool big)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(t, false); go.transform.localPosition = local;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(0.35f, 1f, 0.22f); l.range = big ? 2.4f : 2.0f; l.intensity = 1.3f; l.shadows = LightShadows.None;
        warpLights.Add(l);
        if (!moteFailed)
        {
            try { AddMotes(go, null); ParticleSystem ps = go.GetComponent<ParticleSystem>(); if (ps != null && !big) { ps.emissionRate = 7f; ps.startSize = 0.045f; ps.startSpeed = 0.25f; ps.startLifetime = 0.9f; ps.maxParticles = 30; } }
            catch (Exception e) { moteFailed = true; Log("motes skipped: " + e.Message); }
        }
        try { AddCenserSmoke(go); } catch (Exception e) { Log("censer smoke skipped: " + e.Message); }
    }
    public static void RigFailed(BoneripperRig rig, string why)
    {
        Log("Boneripper rig " + rig.side + " off: " + why + " (the censers go back on the arm, fixed on the chest)");
        Mesh full;
        if (rig.arm != null && rigFull.TryGetValue(rig.arm, out full) && full != null) rig.arm.sharedMesh = full;
        UnityEngine.Object.Destroy(rig.gameObject);
    }
    public static void RigRunning(BoneripperRig rig, string info)
    {
        Log("Boneripper rig " + rig.side + " running: " + info);
        try { TestSeen("br_arms"); } catch { }
    }
}
