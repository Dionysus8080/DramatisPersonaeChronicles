// v278b: Boneripper's rig. His part meshes are skinned by the game's optimised skeleton (no bone transforms to hang
// things on), so the lower arms and the censers live in a skinned mesh of their own with three bones of ours:
//   LS  the lower shoulder (child of the rig object), LE the lower elbow (child of LS), UH the paw's censer.
// Each frame the arm part is baked and four marker triples in it (rigid on his chest, upper arm, forearm and paw bones;
// from <arm>.rig.aug) give those bones' poses. UH copies the paw. The lower arm copies the same side's upper arm and
// elbow, softened, a little behind (follow-through), and a guard tests its elbow, forearm and censer against his body,
// his real arm and the paw's censer: a pose that would cut into them is eased back toward the rest pose (or swung
// clear), so the arms never pass through each other. Head markers (<head_01>.rig.aug) carry the breath the same way.
// Data: StreamingAssets/boneripper/boneripper_rig_L.txt / _R.txt (arms278.py). Switch: boneripper/enable_rig.txt (v319: off by default, the lower arms are baked into his body).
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
    public bool rigid = true;   // v314: lower arms ride the chest only (sway + lag), no follow, no pose switching; boneripper/enable_arm_follow.txt = old follow
    public UnitMenuController umc;
    // v307: bone mode. Once his rig is de-optimized (real bones), the lower shoulder hangs on rig_spine2 (his chest) and
    // the paw censer on his palm, both set from the bones' bind poses: no baking, no lag, nothing floating
    public bool boneMode; Transform sp2, palm, up1, fo1; Transform[] armB; Matrix4x4 Bc, Bp, Bu, Bf; Vector3 lsP; Quaternion lsQ; Vector3 lsS;
    Vector3 uhP; Quaternion uhQ; Vector3 uhS; int boneLook; Quaternion inert = Quaternion.identity, lastChest = Quaternion.identity; bool haveChest;
    Mesh bake; Quaternion qu = Quaternion.identity, qf = Quaternion.identity; bool first = true; int frames, bad, guarded;
    readonly List<KeyValuePair<float, Quaternion[]>> hist = new List<KeyValuePair<float, Quaternion[]>>();
    Vector3[] bw, bn;
    void LateUpdate()
    {
        try
        {
            if (!boneMode && (boneLook++ % 30) == 0) TryBones();
            if (boneMode) StepBones(); else Step();
        }
        catch (Exception e) { if (boneMode) { DramatisPersonae.BrBonesFailed(this, e.Message); boneMode = false; } else DramatisPersonae.RigFailed(this, e.Message); }
    }
    void OnDestroy()
    {   // our bones may hang on his skeleton: they go with the rig
        if (LS != null && LS.parent != transform) Destroy(LS.gameObject);
        if (UH != null && UH.parent != transform) Destroy(UH.gameObject);
    }
    // back to the marker rig (the skeleton is folded again, or the bones failed): our bones home under the rig object
    public void LeaveBones()
    {
        boneMode = false; first = true; hist.Clear();
        if (LS != null) { LS.SetParent(transform, false); LS.localPosition = S2; LS.localRotation = Quaternion.identity; LS.localScale = Vector3.one; }
        if (UH != null) { UH.SetParent(transform, false); UH.localPosition = W0; UH.localRotation = Quaternion.identity; UH.localScale = Vector3.one; }
    }
    static Quaternion MatRot(Matrix4x4 m) { return Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1)); }
    static Vector3 MatScale(Matrix4x4 m) { return new Vector3(m.GetColumn(0).magnitude, m.GetColumn(1).magnitude, m.GetColumn(2).magnitude); }
    void TryBones()
    {
        if (umc == null || arm == null) return;
        if (!DramatisPersonae.BrEnsureBones(umc, !(umc is UnitController))) return;
        Transform root = umc.animator != null ? umc.animator.transform : null; if (root == null) return;
        string sd = side == "L" ? "L" : "R";
        if (!DramatisPersonae.BrBind(root, "rig_spine2", out sp2, out Bc) || !DramatisPersonae.BrBind(root, "rig_" + sd + "ArmPalm", out palm, out Bp) ||
            !DramatisPersonae.BrBind(root, "rig_" + sd + "Arm11", out up1, out Bu) || !DramatisPersonae.BrBind(root, "rig_" + sd + "Arm21", out fo1, out Bf))
        { DramatisPersonae.BrBonesFailed(this, "bones or bind poses not found"); boneLook = 1; return; }
        armB = new Transform[5];
        string[] nm = { "Arm11", "Arm12", "Arm21", "Arm22", "ArmPalm" };
        for (int i = 0; i < 5; i++) { armB[i] = DramatisPersonae.FindBone(root, "rig_" + sd + nm[i]); if (armB[i] == null) { DramatisPersonae.BrBonesFailed(this, "arm bone " + nm[i] + " missing"); return; } }
        Matrix4x4 L = Bc * Matrix4x4.TRS(S2, Quaternion.identity, Vector3.one); lsP = L.GetColumn(3); lsQ = MatRot(L); lsS = MatScale(L);
        Matrix4x4 U = Bp * Matrix4x4.TRS(W0, Quaternion.identity, Vector3.one); uhP = U.GetColumn(3); uhQ = MatRot(U); uhS = MatScale(U);
        LS.SetParent(sp2, false); LS.localPosition = lsP; LS.localRotation = lsQ; LS.localScale = lsS;
        UH.SetParent(palm, false); UH.localPosition = uhP; UH.localRotation = uhQ; UH.localScale = uhS;
        boneMode = true; first = true; frames = 0; guarded = 0; hist.Clear(); haveChest = false; inert = Quaternion.identity;
        DramatisPersonae.BrBonesOn(this);
    }
    // a bone's deformation: mesh-space rest points to world
    static Matrix4x4 Def(Transform b, Matrix4x4 B) { return b.localToWorldMatrix * B; }
    void StepBones()
    {
        if (arm == null || lower == null || sp2 == null || palm == null) { Destroy(gameObject); return; }
        lower.enabled = arm.enabled;
        if (!arm.enabled) return;
        Material[] am = arm.sharedMaterials, lm = lower.sharedMaterials;
        if (am.Length > 0 && (lm.Length == 0 || lm[0] != am[0])) lower.sharedMaterials = new Material[] { am[0] };
        Matrix4x4 Dc = Def(sp2, Bc), Du = Def(up1, Bu), Df = Def(fo1, Bf), Dp = Def(palm, Bp);
        Quaternion rc = MatRot(Dc), ru = MatRot(Du), rf = MatRot(Df);
        float sc = Dc.GetColumn(0).magnitude;
        // the paw censer rides the palm exactly (a child of it); kept in place in case the animator touched its scale
        UH.localPosition = uhP; UH.localRotation = uhQ; UH.localScale = uhS;
        // the lower arm follows the same side's upper arm and elbow, relative to his chest, softened (as before)
        Quaternion du = Quaternion.RotateTowards(Quaternion.identity, Quaternion.Inverse(rc) * ru, Mathf.Min(maxAng, 34f));
        Quaternion dfo = Quaternion.RotateTowards(Quaternion.identity, Quaternion.Inverse(ru) * rf, maxAng);
        du = Quaternion.Slerp(Quaternion.identity, du, 0.6f);
        // weight: when his chest turns fast the hanging arms lag a little and swing back (inertia), never more than 14 deg
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        if (haveChest)
        {
            Quaternion d = Quaternion.Inverse(rc) * lastChest;            // the chest's turn this frame, seen from the chest
            inert = Quaternion.Slerp(Quaternion.identity, d, 0.55f) * inert;
        }
        lastChest = rc; haveChest = true;
        inert = Quaternion.RotateTowards(Quaternion.identity, inert, 14f);
        inert = Quaternion.Slerp(inert, Quaternion.identity, 1f - Mathf.Exp(-dt * 4.5f));
        // what the pose may not cut into: his body (on the chest), his own upper arm (bone capsules), the paw's censer
        if (bw == null || bw.Length != bodyP.Length) { bw = new Vector3[bodyP.Length]; bn = new Vector3[bodyP.Length]; }
        for (int i = 0; i < bodyP.Length; i++) { bw[i] = Dc.MultiplyPoint3x4(bodyP[i]); bn[i] = Dc.MultiplyVector(bodyN[i]).normalized; }
        Vector3 cc = Dp.MultiplyPoint3x4(CU); float cr = 0.27f * sc;
        Vector3[] ab = new Vector3[5]; for (int i = 0; i < 5; i++) ab[i] = armB[i].position;
        Matrix4x4 P = sp2.localToWorldMatrix;
        Quaternion tu = Quaternion.identity, tf = Quaternion.identity; float best = float.MinValue; bool clear = false;
        if (rigid) clear = true;   // v314: the rest pose, always
        for (int c = 0; c < 11 && !clear; c++)
        {
            Quaternion cu, cf;
            if (c < 9) { float f = k * (1f - c * 0.125f); cu = Quaternion.Slerp(Quaternion.identity, du, f); cf = Quaternion.Slerp(Quaternion.identity, dfo, f); }
            else if (c == 9) { cu = Quaternion.AngleAxis(side == "L" ? -22f : 22f, Vector3.forward); cf = Quaternion.identity; }
            else { cu = Quaternion.AngleAxis(-22f, Vector3.right); cf = Quaternion.identity; }
            float sco = ClearanceB(P, inert * cu, cf, sc, ab, cc, cr);
            if (sco >= 0f) { tu = cu; tf = cf; clear = true; if (c > 0) guarded++; }
            else if (sco > best) { best = sco; tu = cu; tf = cf; }
        }
        if (!clear) guarded++;
        // alive, not mechanical: followed a beat late, the forearm later than the shoulder, a slow uneven sway of its own
        float now = Time.time;
        hist.Add(new KeyValuePair<float, Quaternion[]>(now, new[] { tu, tf }));
        while (hist.Count > 2 && hist[1].Key < now - 0.12f) hist.RemoveAt(0);
        Quaternion du2 = hist[0].Value[0], df2 = tf;
        float ph = side == "L" ? 0f : 3.7f;
        Quaternion sway = Quaternion.Euler(4f * (Mathf.PerlinNoise(now * 0.45f, ph) - 0.5f), 0f, 5f * (Mathf.PerlinNoise(ph, now * 0.38f) - 0.5f));
        float a = first ? 1f : 1f - Mathf.Exp(-dt * 7f), b = first ? 1f : 1f - Mathf.Exp(-dt * 4f);
        qu = Quaternion.Slerp(qu, du2 * sway, a); qf = Quaternion.Slerp(qf, df2, b); first = false;
        if (!rigid && ClearanceB(P, inert * qu, qf, sc, ab, cc, cr) < 0f) { qu = Quaternion.Slerp(qu, tu, 0.5f); qf = Quaternion.Slerp(qf, tf, 0.5f); }
        LS.localPosition = lsP; LS.localRotation = lsQ * inert * qu; LS.localScale = lsS;
        LE.localPosition = E2 - S2; LE.localRotation = qf;
        if (++frames == 90) DramatisPersonae.RigRunning(this, "on his real bones (chest " + sp2.name + ", palm " + palm.name + "), guard eased " + guarded + " of 90 frames");
    }
    // the smallest margin of the lower arm against his body, his upper arm (bone capsules) and the paw's censer
    float ClearanceB(Matrix4x4 P, Quaternion cu, Quaternion cf, float sc, Vector3[] ab, Vector3 cc, float cr)
    {
        Matrix4x4 Ls = P * Matrix4x4.TRS(lsP, lsQ * cu, lsS);
        Matrix4x4 Le = Ls * Matrix4x4.TRS(E2 - S2, cf, Vector3.one);
        float m = float.MaxValue;
        for (int i = 0; i < smpP.Length; i++)
        {
            Vector3 p = smpF[i] ? Le.MultiplyPoint3x4(smpP[i] - E2) : Ls.MultiplyPoint3x4(smpP[i] - S2);
            float r = smpR[i] * sc;
            for (int j = 0; j < bw.Length; j++)
            {
                Vector3 d = p - bw[j]; if (d.sqrMagnitude > (r + 0.25f * sc) * (r + 0.25f * sc)) continue;
                m = Mathf.Min(m, Vector3.Dot(d, bn[j]) - r);
            }
            for (int j = 0; j < 4; j++)
            {
                Vector3 s0 = ab[j], s1 = ab[j + 1], e = s1 - s0; float t = Mathf.Clamp01(Vector3.Dot(p - s0, e) / Mathf.Max(e.sqrMagnitude, 1e-6f));
                float ar = (j < 2 ? 0.17f : 0.14f) * sc;
                m = Mathf.Min(m, (p - (s0 + e * t)).magnitude - r - ar);
            }
            m = Mathf.Min(m, (p - cc).magnitude - r - cr);
        }
        return m;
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
        // v297: the shoulder is bolted into the flank: it turns much less than the upper arm (so its root stays seated under
        // the collar instead of swinging free); the elbow carries the motion
        Quaternion du = Quaternion.RotateTowards(Quaternion.identity, Quaternion.Inverse(rsp) * rup, Mathf.Min(maxAng, 34f));
        Quaternion dfo = Quaternion.RotateTowards(Quaternion.identity, Quaternion.Inverse(rup) * rfo, maxAng);
        du = Quaternion.Slerp(Quaternion.identity, du, 0.6f);
        // what the pose may not cut into: his body (rigid with the chest), his real arm (as baked), the paw's censer
        if (bw == null || bw.Length != bodyP.Length) { bw = new Vector3[bodyP.Length]; bn = new Vector3[bodyP.Length]; }
        for (int i = 0; i < bodyP.Length; i++) { bw[i] = osp + rsp * ((bodyP[i] - S2) * sc); bn[i] = rsp * bodyN[i]; }
        Vector3[] an = bake.normals;
        Vector3 cc = oha + rha * ((CU - W0) * s3); float cr = 0.27f * s3;
        Quaternion tu = Quaternion.identity, tf = Quaternion.identity; float best = float.MinValue; bool clear = false;
        if (rigid) clear = true;   // v314: the rest pose, always
        for (int c = 0; c < 11 && !clear; c++)
        {
            Quaternion cu, cf;
            if (c < 9) { float f = k * (1f - c * 0.125f); cu = Quaternion.Slerp(Quaternion.identity, du, f); cf = Quaternion.Slerp(Quaternion.identity, dfo, f); }   // v297: finer steps, no snapping
            else if (c == 9) { cu = Quaternion.AngleAxis(side == "L" ? -22f : 22f, Vector3.forward); cf = Quaternion.identity; }   // swung outward
            else { cu = Quaternion.AngleAxis(-22f, Vector3.right); cf = Quaternion.identity; }                                    // swung forward
            float sco = Clearance(v, an, osp, rsp * cu, cf, sc, cc, cr);
            if (sco >= 0f) { tu = cu; tf = cf; clear = true; if (c > 0) guarded++; }
            else if (sco > best) { best = sco; tu = cu; tf = cf; }
        }
        if (!clear) guarded++;
        // v297: alive, not mechanical: the pose is followed a beat late (a short history), eased softly, the forearm a touch
        // later than the shoulder, with a slow uneven sway of its own; if the eased pose would cut in, it catches up at once
        float now = Time.time;
        hist.Add(new KeyValuePair<float, Quaternion[]>(now, new[] { tu, tf }));
        while (hist.Count > 2 && hist[1].Key < now - 0.14f) hist.RemoveAt(0);
        Quaternion du2 = hist[0].Value[0], df2 = hist[0].Value[1];
        float ph = side == "L" ? 0f : 3.7f;
        Quaternion sway = Quaternion.Euler(4f * (Mathf.PerlinNoise(now * 0.45f, ph) - 0.5f), 0f, 5f * (Mathf.PerlinNoise(ph, now * 0.38f) - 0.5f));
        float a = first ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 6.5f), b = first ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 5f);
        qu = Quaternion.Slerp(qu, du2 * sway, a); qf = Quaternion.Slerp(qf, df2, b); first = false;
        if (!rigid && Clearance(v, an, osp, rsp * qu, qf, sc, cc, cr) < 0f) { qu = Quaternion.Slerp(qu, tu, 0.5f); qf = Quaternion.Slerp(qf, tf, 0.5f); }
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
    class RigJob { public SkinnedMeshRenderer smr; public Mesh full, orig; public string side; public UnitMenuController umc; }
    static readonly List<RigJob> rigPending = new List<RigJob>();
    static readonly Dictionary<SkinnedMeshRenderer, Mesh> rigFull = new Dictionary<SkinnedMeshRenderer, Mesh>();
    static bool rigOff { get { return !HasFile(BoneDir + "enable_rig.txt"); } }   // v319: the lower arms are baked into his body (rigid on his chest); the old rig is opt-in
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
        if (BrStretchOn())
        {   // v306: the paw's censer rides up with the stretched arm, as do the body points of the guard; the lower arm stays seated
            av = (Vector3[])av.Clone();
            for (int i = u0; i < a0 && i < av.Length; i++) av[i] = BrLift(av[i]);
            W0 = BrLift(W0); CU = BrLift(CU);
            for (int i = 0; i < bp.Count; i++) bp[i] = BrLift(bp[i]);
        }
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
        rig.umc = j.umc; rig.arm = j.smr; rig.lower = r2; rig.LS = LS; rig.LE = LE; rig.UH = UH; rig.side = j.side;
        rig.rigid = !HasFile(BoneDir + "enable_arm_follow.txt");   // v314
        if (rigLogs314++ < 2) Log("Boneripper lower arms: " + (rig.rigid ? "ride his chest (rest pose, sway, lag)" : "follow his upper arms (enable_arm_follow.txt)"));
        TestSeen("br_rigid");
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
            try { AddMotes(go, null); ParticleSystem ps = go.GetComponent<ParticleSystem>(); if (ps != null && !big) { ps.emissionRate = 4f; ps.startSize = 0.035f; ps.startSpeed = 0.05f; ps.startLifetime = 0.8f; ps.maxParticles = 12; } }
            catch (Exception e) { moteFailed = true; Log("motes skipped: " + e.Message); }
        }
        try { AddCenserSmoke(go); } catch (Exception e) { Log("censer smoke skipped: " + e.Message); }
    }
    // ---- v307: his real skeleton. The game ships his rig "optimized" (no bone transforms). In the hideout it is
    // de-optimized the frame after he is dressed (as Kratch's is), in battle while the battle loads (as Snikch's is),
    // never mid-turn; it is folded back before the game rebinds new body parts. A crash marker switches it off if a
    // de-optimize ever takes the game down. Off: boneripper/disable_bones.txt (the marker rig then carries the arms).
    internal static bool brBonesOff; static bool brGuardChecked;
    const string BR_GUARD_TAG = "v307";
    static readonly HashSet<int> brDeopted = new HashSet<int>();
    internal static Transform FindBone(Transform root, string n) { return FindDeep(root, n); }
    class BrHung { public Transform t, p; public string pn; public Vector3 lp, ls; public Quaternion lr; }
    static List<BrHung> BrDetach(Transform root)
    {
        var list = new List<BrHung>();
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t == null || !t.name.StartsWith("boneripper_") || t.parent == null || t.parent.name.StartsWith("boneripper_")) continue;
            list.Add(new BrHung { t = t, p = t.parent, pn = t.parent.name, lp = t.localPosition, lr = t.localRotation, ls = t.localScale });
        }
        foreach (BrHung h in list) h.t.SetParent(null, false);
        return list;
    }
    static void BrReattach(Transform root, List<BrHung> list)
    {
        foreach (BrHung h in list)
        {
            if (h.t == null) continue;
            Transform p = h.p != null ? h.p : FindDeep(root, h.pn); if (p == null) p = root;
            h.t.SetParent(p, false); h.t.localPosition = h.lp; h.t.localRotation = h.lr; h.t.localScale = h.ls;
        }
    }
    static List<KeyValuePair<SkinnedMeshRenderer, Mesh>> BrOrigOn(Transform root)
    {
        var swapped = new List<KeyValuePair<SkinnedMeshRenderer, Mesh>>();
        foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh o;
            if (r != null && r.sharedMesh != null && augOrig.TryGetValue(r.sharedMesh, out o) && o != null)
            { swapped.Add(new KeyValuePair<SkinnedMeshRenderer, Mesh>(r, r.sharedMesh)); r.sharedMesh = o; }
        }
        return swapped;
    }
    static int rigLogs314;
    internal static bool BrEnsureBones(UnitMenuController umc, bool allowNow)
    {
        if (brBonesOff || umc == null || umc.animator == null || umc.animator.avatar == null) return false;
        Transform root = umc.animator.transform;
        if (FindDeep(root, "rig_spine2") != null) return true;
        if (!allowNow) return false;
        if (HasFile(BoneDir + "disable_bones.txt")) { brBonesOff = true; Log("Boneripper bones: off by disable_bones.txt (marker rig)"); return false; }
        string guard = BoneDir + "bones_crash_guard.txt";
        if (!brGuardChecked)
        {
            brGuardChecked = true;
            string prev = null; try { if (HasFile(guard)) prev = System.IO.File.ReadAllText(guard); } catch { }
            if (prev != null && prev.Contains(BR_GUARD_TAG)) { brBonesOff = true; Log("Boneripper bones: the last de-optimize crashed the game, off (delete boneripper/bones_crash_guard.txt to retry)"); return false; }
        }
        try { System.IO.File.WriteAllText(guard, BR_GUARD_TAG + ": Boneripper's rig was being de-optimized when the game stopped.\n"); } catch { }
        var ours = BrDetach(root);
        var swapped = BrOrigOn(root);
        var hung = UnhangAll(umc, root);
        Log("Boneripper bones: de-optimizing with " + swapped.Count + " part(s) put back, " + hung.Count + " attachment(s) and " + ours.Count + " of ours off");
        AnimatorUtility.DeoptimizeTransformHierarchy(umc.animator.gameObject);
        PartsBackOn(swapped);
        HangBack(umc, root, hung);
        BrReattach(root, ours);
        try { System.IO.File.Delete(guard); } catch { }
        bool ok = FindDeep(root, "rig_spine2") != null;
        Log("Boneripper bones: rig de-optimized (" + (ok ? "ok" : "FAILED") + ")");
        if (!ok) { brBonesOff = true; return false; }
        brDeopted.Add(umc.GetInstanceID());
        try { AddBreath(umc); } catch (Exception e) { Log("Boneripper breath (bones) skipped: " + e.Message); }
        return true;
    }
    // FinishLoadingBodyParts rebinds the animator, which only binds new parts on an optimized rig: fold it back first
    static void BrBeforeRebind(UnitMenuController umc)
    {
        if (umc == null || !brDeopted.Contains(umc.GetInstanceID())) return;
        brDeopted.Remove(umc.GetInstanceID());
        Animator an = umc.animator; if (an == null) return;
        Transform root = an.transform;
        foreach (BoneripperRig r in root.GetComponentsInChildren<BoneripperRig>(true)) if (r != null) r.LeaveBones();
        var keep = new List<string>();
        if (umc.BonesTr != null) foreach (Transform t in umc.BonesTr.Values) if (t != null && !keep.Contains(t.name)) keep.Add(t.name);
        keep.Add("trigger_collision");
        var ours = BrDetach(root);
        var swapped = BrOrigOn(root);
        var hung = UnhangAll(umc, root);
        AnimatorUtility.OptimizeTransformHierarchy(an.gameObject, keep.ToArray());
        PartsBackOn(swapped);
        HangBack(umc, root, hung);
        BrReattach(root, ours);
        FixBonesTr(umc);
        Log("Boneripper bones: rig folded back for new body parts (" + keep.Count + " exposed)");
    }
    internal static bool BrBind(Transform root, string name, out Transform t, out Matrix4x4 B)
    {
        B = Matrix4x4.identity; t = FindDeep(root, name); if (t == null) return false;
        foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r == null || r.sharedMesh == null || !r.sharedMesh.name.StartsWith("ska_ogre_")) continue;
            Transform[] bs = r.bones; Matrix4x4[] bp = r.sharedMesh.bindposes;
            for (int i = 0; i < bs.Length && i < bp.Length; i++) if (bs[i] == t) { B = bp[i]; return true; }
        }
        return false;
    }
    internal static void BrBonesOn(BoneripperRig rig) { Log("Boneripper rig " + rig.side + ": lower arm on his real chest bone, paw censer on his palm"); try { TestSeen("br_bones"); } catch { } }
    internal static void BrBonesFailed(BoneripperRig rig, string why)
    {
        Log("Boneripper rig " + rig.side + ": real bones off (" + why + "), marker rig carries the arms");
        try { rig.LeaveBones(); } catch { }
        brBonesOff = true;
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
