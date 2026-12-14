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
                        if (c != null) { ms[i] = c; changed = true; mats++; }
                    }
                    if (changed) smr.sharedMaterials = ms;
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
            if (cur.name == "ska_staff_01_thanquol") return true;
            if (cur.name != "ska_staff_01") return false;
            Mesh m;
            if (!sigilMesh.TryGetValue(cur, out m))
            {
                m = AugmentMeshAt(cur, ThanquolLookDir, "ska_staff_01.aug");
                if (m != null) { m.name = "ska_staff_01_thanquol"; Log("Thanquol sigil staff: " + cur.vertexCount + " -> " + m.vertexCount + " verts"); }
                sigilMesh[cur] = m;
            }
            if (m == null) return false;
            if (smr != null) smr.sharedMesh = m; else mf.sharedMesh = m;
            try { TestSeen("th_sigil"); } catch { }
            return true;
        }
        catch (Exception e) { sigilFailed = true; Debug.LogError("[Personae] Thanquol sigil failed: " + e); return false; }
    }
}
