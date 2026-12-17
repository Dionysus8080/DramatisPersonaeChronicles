// v280: Thanquol after the miniature. His own head, neck and robe, all from StreamingAssets/thanquol/look/:
//   head    the ram horns give way to a black helm with a spined crest and two great horns of raw warpstone,
//           with ribbed hoses at the back (ska_sorcerer_head_01_LODn.aug, skin, glow and normal maps)
//   wrap    the black head wrap is folded away under the helm (ska_assassin_gear_helmet_01_LODn.aug)
//   neck    a copper pendant with the Horned Rat's mark over the old green gem (ska_sorcerer_gear_neck_01_LODn.aug)
//   robe    dark teal robe with a maroon cloak and loin cloth (textures by name)
//   staff   the ram skull gives way to a great copper sigil of the Horned Rat with a warpstone at the cross
//           (ska_staff_01.aug + look/thanquol_staff_*.png; see TrySwapStaff)
// Only Thanquol's own renderers are touched (OnBodyPartsDone, hideout and battle). Physics cloth keeps its mesh.
// Switch: thanquol/disable_look.txt (the old look comes back).
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    static string ThanquolLookDir { get { return ThanquolDir + "look/"; } }
    static bool thqLookFailed, thqLookChecked;
    static readonly HashSet<string> thqBad = new HashSet<string>(), thqLogged = new HashSet<string>();
    static readonly Dictionary<string, Texture2D> thqTex = new Dictionary<string, Texture2D>();
    static readonly string[] THQ_AUG = { "ska_sorcerer_head_01_", "ska_assassin_gear_helmet_01_", "ska_sorcerer_gear_neck_01_" };
    const float THQ_HEAD_GLOW = 1.0f;   // v397
    static int thqGlowLogs;
    static readonly string[] THQ_TEXPROP = { "_MainTex", "_BumpMap", "_Illum", "_SpecTex" };   // v291: spec too

    static bool ThanquolLookOn()
    {
        if (thqLookFailed) return false;
        if (!thqLookChecked)
        {
            thqLookChecked = true;
            if (System.IO.File.Exists(ThanquolDir + "disable_look.txt")) { Log("Thanquol look disabled by disable_look.txt"); thqLookFailed = true; return false; }
            if (!System.IO.Directory.Exists(ThanquolLookDir)) { Log("Thanquol look folder missing"); thqLookFailed = true; return false; }
        }
        return true;
    }

    static Texture2D ThqTex(string name, bool linear)
    {
        Texture2D t;
        if (thqTex.TryGetValue(name, out t)) return t;
        t = System.IO.File.Exists(ThanquolLookDir + name + ".png") ? LoadTexFrom(ThanquolLookDir, name + ".png", linear) : null;
        if (t != null) t.Apply(true);
        thqTex[name] = t; return t;
    }

    static void DressThanquol(UnitMenuController umc)
    {
        if (!ThanquolLookOn()) return;
        try
        {
            int aug = 0, mats = 0, fails = 0;
            SkinnedMeshRenderer[] all = umc.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (SkinnedMeshRenderer smr in all)
            {
                if (smr == null || smr.sharedMesh == null) continue;
                string mname = smr.sharedMesh.name;
                try
                {
                    Mesh cur = smr.sharedMesh, orig;
                    if (!augOrig.TryGetValue(cur, out orig) || orig == null) { if (cur.name.EndsWith("_thanquol")) continue; orig = cur; }
                    bool want = false;
                    for (int k = 0; k < THQ_AUG.Length; k++) if (orig.name.StartsWith(THQ_AUG[k])) want = true;
                    if (want && cur == orig && smr.GetComponent<Cloth>() == null && !thqBad.Contains(orig.name))
                    {
                        Mesh m = AugmentMeshAt(orig, ThanquolLookDir, orig.name + ".aug");
                        if (m != null)
                        {
                            m.name = orig.name + "_thanquol"; smr.sharedMesh = m; augOrig[m] = orig; aug++;
                            if (thqLogged.Add(orig.name)) Log("Thanquol mesh " + orig.name + ": " + orig.vertexCount + " -> " + m.vertexCount + " verts");
                        }
                    }
                    Material[] ms = smr.sharedMaterials; bool changed = false;
                    for (int i = 0; i < ms.Length; i++)
                    {
                        Material mt = ms[i];
                        if (mt == null || mt.name.StartsWith("thanquol_")) continue;
                        Material c = null;
                        for (int p = 0; p < THQ_TEXPROP.Length; p++)
                        {
                            string prop = THQ_TEXPROP[p];
                            if (!mt.HasProperty(prop)) continue;
                            Texture tx = mt.GetTexture(prop);
                            if (tx == null) continue;
                            Texture2D t = ThqTex(tx.name, prop == "_BumpMap");
                            if (t == null) continue;
                            if (c == null) { c = new Material(mt); c.name = "thanquol_" + mt.name; }
                            c.SetTexture(prop, t);
                        }
                        // v304: a head material with no glow slot would drop his warpfire glow: give it the emissive shader
                        if (c != null && !c.HasProperty("_Illum") && mt.mainTexture != null && mt.mainTexture.name.StartsWith("ska_base_head_01"))
                        {
                            Texture2D g = ThqTex("ska_base_head_01_glow", false); Shader em = g != null ? PersonaEmissive(false) : null;
                            if (em != null)
                            {
                                c.shader = em; if (c.HasProperty("_Illum")) c.SetTexture("_Illum", g);
                                // v397: the glow strength and colour were left at the shader's defaults and lit his whole head
                                float was = c.HasProperty("_GlowStrength") ? c.GetFloat("_GlowStrength") : -1f;
                                if (c.HasProperty("_GlowColor")) c.SetColor("_GlowColor", new Color(0.3f, 1f, 0.2f, 1f));
                                if (c.HasProperty("_GlowStrength")) c.SetFloat("_GlowStrength", THQ_HEAD_GLOW);
                                Log("Thanquol head: glow slot added (" + em.name + "), strength " + was.ToString("0.##") + " -> " + THQ_HEAD_GLOW);
                            }
                        }
                        // v398: his head material usually has its glow slot already: the strength is set on it too
                        if (c != null && mt.mainTexture != null && mt.mainTexture.name.StartsWith("ska_base_head_01") && c.HasProperty("_GlowStrength"))
                        {
                            float was = c.GetFloat("_GlowStrength");
                            c.SetFloat("_GlowStrength", THQ_HEAD_GLOW);
                            if (c.HasProperty("_GlowColor")) c.SetColor("_GlowColor", new Color(0.3f, 1f, 0.2f, 1f));
                            if (thqGlowLogs++ < 2) Log("Thanquol head glow: strength " + was.ToString("0.##") + " -> " + THQ_HEAD_GLOW + " (" + c.shader.name + ")");
                        }
                        if (c != null) { ms[i] = c; changed = true; mats++; }
                    }
                    if (changed) { NoCull(ms); smr.sharedMaterials = ms; }
                }
                catch (Exception e)
                {
                    fails++; thqBad.Add(mname);
                    Debug.LogError("[Personae] Thanquol mesh " + mname + " failed, skipped from now on: " + e);
                }
            }
            Log("Thanquol look: " + aug + " mesh(es), " + mats + " material(s), " + fails + " failed");
            if (aug > 0) { try { TestSeen("th_look"); } catch { } }
        }
        catch (Exception e) { thqLookFailed = true; Debug.LogError("[Personae] Thanquol look failed: " + e); }
    }

    // The staff: fold the ram skull, add the copper sigil. Returns true when the sigil is on this renderer.
    static readonly Dictionary<Mesh, Mesh> sigilMesh = new Dictionary<Mesh, Mesh>();
    static bool sigilFailed;
    static bool TrySigil(Renderer r)
    {
        if (sigilFailed || !ThanquolLookOn()) return false;
        try
        {
            SkinnedMeshRenderer smr = r as SkinnedMeshRenderer;
            MeshFilter mf = smr == null ? r.GetComponent<MeshFilter>() : null;
            Mesh cur = smr != null ? smr.sharedMesh : mf != null ? mf.sharedMesh : null;
            if (cur == null) return false;
            if (cur.name == "ska_staff_01_thanquol" || cur.name == "ska_staff_01_thanquol_haft") return true;
            if (cur.name != "ska_staff_01") return false;
            Mesh m;
            if (!sigilMesh.TryGetValue(cur, out m))
            {
                m = AugmentMeshAt(cur, ThanquolLookDir, "ska_staff_01.aug");
                if (m != null) { m.name = "ska_staff_01_thanquol"; Log("Thanquol sigil staff: " + cur.vertexCount + " -> " + m.vertexCount + " verts"); }
                sigilMesh[cur] = m;
            }
            if (m == null) return false;
            if (smr != null && smr.bones != null && smr.bones.Length >= 1 && SigilRigid(smr, cur, m)) { try { TestSeen("th_sigil"); } catch { } return true; }
            if (smr != null) smr.sharedMesh = m; else mf.sharedMesh = m;
            try { TestSeen("th_sigil"); } catch { }
            return true;
        }
        catch (Exception e) { sigilFailed = true; Debug.LogError("[Personae] Thanquol sigil failed: " + e); return false; }
    }

    // v332: on the skinned battle staff the sigil was skinned to the wrong staff bone: stretched and pulled off the
    // haft. Now the haft stays skinned (skull folded) and the sigil is one rigid piece on the bone the haft's top follows.
    static readonly Dictionary<Mesh, KeyValuePair<Mesh, Mesh>> sigilSplit = new Dictionary<Mesh, KeyValuePair<Mesh, Mesh>>();
    static readonly Dictionary<Renderer, MeshRenderer> sigilPieces = new Dictionary<Renderer, MeshRenderer>();
    static bool SigilRigid(SkinnedMeshRenderer smr, Mesh orig, Mesh aug)
    {
        try
        {
            int n0 = orig.vertexCount; Vector3[] ov = orig.vertices; BoneWeight[] ow = orig.boneWeights;
            Matrix4x4[] bp = aug.bindposes; if (bp == null || bp.Length == 0 || ow == null || ow.Length != n0) return false;
            // the bone the top of the haft (just under where the skull was) follows
            var score = new Dictionary<int, float>(); float topY = float.MinValue;
            for (int i = 0; i < n0; i++) if (ov[i].y < 0.93f && ov[i].y > topY) topY = ov[i].y;
            for (int i = 0; i < n0; i++)
            {
                if (ov[i].y < topY - 0.15f || ov[i].y > 0.93f) continue;
                BoneWeight w = ow[i]; float f;
                score.TryGetValue(w.boneIndex0, out f); score[w.boneIndex0] = f + w.weight0;
                score.TryGetValue(w.boneIndex1, out f); score[w.boneIndex1] = f + w.weight1;
            }
            int bone = 0; float best = -1f; foreach (var kv in score) if (kv.Value > best) { best = kv.Value; bone = kv.Key; }
            if (bone < 0 || bone >= smr.bones.Length || smr.bones[bone] == null || bone >= bp.Length) return false;
            KeyValuePair<Mesh, Mesh> pair;
            if (!sigilSplit.TryGetValue(aug, out pair))
            {
                Mesh haft = UnityEngine.Object.Instantiate(aug); haft.name = "ska_staff_01_thanquol_haft";
                Vector3[] av = aug.vertices, an = aug.normals; Vector4[] at = aug.tangents; Vector2[] uv = aug.uv;
                int na = av.Length; var map = new int[na]; for (int i = 0; i < na; i++) map[i] = -1;
                var pv = new List<Vector3>(); var pn = new List<Vector3>(); var pt = new List<Vector4>(); var pu = new List<Vector2>();
                Matrix4x4 m = bp[bone];
                for (int i = n0; i < na; i++)
                {
                    map[i] = pv.Count; pv.Add(m.MultiplyPoint3x4(av[i]));
                    if (an != null && an.Length == na) pn.Add(m.MultiplyVector(an[i]).normalized);
                    if (at != null && at.Length == na) { Vector3 tv = m.MultiplyVector(new Vector3(at[i].x, at[i].y, at[i].z)).normalized; pt.Add(new Vector4(tv.x, tv.y, tv.z, at[i].w)); }
                    if (uv != null && uv.Length == na) pu.Add(uv[i]);
                }
                Mesh piece = new Mesh(); piece.name = "thanquol_sigil_piece"; piece.SetVertices(pv);
                if (pn.Count == pv.Count) piece.SetNormals(pn); if (pt.Count == pv.Count) piece.SetTangents(pt); if (pu.Count == pv.Count) piece.SetUVs(0, pu);
                var all = new List<int>(); int cut = 0;
                for (int k = 0; k < aug.subMeshCount; k++)
                {
                    int[] tri = aug.GetTriangles(k); var keep = new List<int>(tri.Length);
                    for (int i = 0; i + 2 < tri.Length; i += 3)
                    {
                        if (tri[i] >= n0 && tri[i + 1] >= n0 && tri[i + 2] >= n0) { all.Add(map[tri[i]]); all.Add(map[tri[i + 1]]); all.Add(map[tri[i + 2]]); }
                        // v398: the old ram skull is cut away, not folded: folded, it stayed skinned to the swinging chain
                        // bones and swung out beside the haft in his cast (a rune-carved hook)
                        else if ((tri[i] < n0 && ov[tri[i]].y > 0.93f) || (tri[i + 1] < n0 && ov[tri[i + 1]].y > 0.93f) || (tri[i + 2] < n0 && ov[tri[i + 2]].y > 0.93f)) cut++;
                        else { keep.Add(tri[i]); keep.Add(tri[i + 1]); keep.Add(tri[i + 2]); }
                    }
                    if (keep.Count == 0) { keep.Add(0); keep.Add(0); keep.Add(0); }
                    haft.SetTriangles(keep.ToArray(), k);
                }
                if (all.Count == 0) return false;
                piece.SetTriangles(all.ToArray(), 0); piece.RecalculateBounds();
                Log("Thanquol staff: the old skull cut away (" + cut + " triangles)"); TestSeen("th_skull_cut");
                pair = new KeyValuePair<Mesh, Mesh>(haft, piece); sigilSplit[aug] = pair;
            }
            smr.sharedMesh = pair.Key;
            MeshRenderer pr;
            if (!sigilPieces.TryGetValue(smr, out pr) || pr == null)
            {
                GameObject go = new GameObject("thanquol_sigil_piece");
                go.transform.SetParent(smr.bones[bone], false);
                go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one;
                go.AddComponent<MeshFilter>().sharedMesh = pair.Value;
                pr = go.AddComponent<MeshRenderer>(); pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                go.AddComponent<SigilFollow>().staff = smr;
                sigilPieces[smr] = pr;
            }
            string bn = ""; for (int i = 0; i < smr.bones.Length; i++) bn += (i > 0 ? ", " : "") + i + ":" + (smr.bones[i] != null ? smr.bones[i].name : "null");
            Log("Thanquol sigil: rigid on staff bone " + bone + " (" + smr.bones[bone].name + "; bones " + bn + ")");
            TestSeen("sigil_rigid");
            return true;
        }
        catch (Exception e) { Debug.LogError("[Personae] Thanquol sigil split failed: " + e); return false; }
    }
}

// v332: the rigid sigil shows exactly when the staff shows, and takes the staff's fades (material) with it
public class SigilFollow : MonoBehaviour
{
    public SkinnedMeshRenderer staff; MeshRenderer me;
    void LateUpdate()
    {
        if (me == null) me = GetComponent<MeshRenderer>();
        if (staff == null) { if (me != null) me.enabled = false; return; }
        if (me == null) return;
        bool on = staff.enabled && staff.gameObject.activeInHierarchy;
        if (me.enabled != on) me.enabled = on;
        if (staff.sharedMaterial != null && me.sharedMaterial != staff.sharedMaterial) me.sharedMaterial = staff.sharedMaterial;
    }
}
