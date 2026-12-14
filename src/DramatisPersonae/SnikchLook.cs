// v292: Snikch after the miniature. Everything from StreamingAssets/snikch/look/:
//   skin    pale pink flesh on head, arms and hand; bare base arms (PERSONA_LOOK) with bronze bracers
//           carrying a ring of glowing green Eshin runes (ska_base_arml/armr_01_LODn.aug + _glow maps)
//   body    a throwing-star brooch at the cloak collar (ska_assassin_body_cloth_01_LODn.aug)
//   head    a peaked hood (ska_base_head_01 / ska_assassin_gear_helmet_01 augs)
//   tail    the tail sword after the hand blade, with bronze bands (ska_assassin_legl_cloth_01_LODn.aug)
//   cloth   black and dark red wraps, cloaks and leggings (textures by name prefix)
// Only Snikch's own renderers are touched (DressSnikchTail). Physics cloth keeps its mesh, only its paint changes.
// Switch: snikch/disable_look.txt (the old look comes back).
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    static string SnikchLookDir { get { return SnikchDir + "look/"; } }
    static bool snLookFailed, snLookChecked;
    static readonly Dictionary<string, Texture2D> snLookTex = new Dictionary<string, Texture2D>();
    static Shader snEmissive; static bool snEmissiveLooked;
    // texture-name prefix -> file base in look/
    static readonly string[][] SN_TEX = {
        new[] { "ska_base_head_injury_01_", "ska_base_head_01" },
        new[] { "ska_base_head_01_", "ska_base_head_01" },
        new[] { "ska_base_arml_01_", "ska_base_arml_01" },
        new[] { "ska_base_armr_01_", "ska_base_armr_01" },
        new[] { "ska_base_handr_01_", "ska_base_handr_01" },
        new[] { "ska_assassin_body_cloth_01_", "ska_assassin_body_cloth_01" },
        new[] { "ska_assassin_gear_back_01_", "ska_assassin_gear_back_01" },
        new[] { "ska_assassin_gear_back_02_", "ska_assassin_gear_back_02" },
        new[] { "ska_assassin_gear_helmet_01_", "ska_assassin_gear_helmet_01" },
        new[] { "ska_assassin_legl_cloth_01_", "ska_assassin_legl_cloth_01" },
        new[] { "ska_assassin_legr_cloth_01_", "ska_assassin_legr_cloth_01" },
        new[] { "ska_assassin_llegr_cloth_01_", "ska_assassin_legr_cloth_01" },
    };

    static bool SnikchLookOn()
    {
        if (snLookFailed) return false;
        if (!snLookChecked)
        {
            snLookChecked = true;
            if (System.IO.File.Exists(SnikchDir + "disable_look.txt")) { Log("Snikch look disabled by disable_look.txt"); snLookFailed = true; return false; }
            if (!System.IO.Directory.Exists(SnikchLookDir)) { Log("Snikch look folder missing"); snLookFailed = true; return false; }
        }
        return true;
    }

    static Texture2D SnLookTex(string name, bool linear)
    {
        Texture2D t;
        if (snLookTex.TryGetValue(name, out t)) return t;
        t = System.IO.File.Exists(SnikchLookDir + name + ".png") ? LoadTexFrom(SnikchLookDir, name + ".png", linear) : null;
        if (t != null) t.Apply(true);
        snLookTex[name] = t; return t;
    }

    static string SnLookBase(string tn)
    {
        if (tn == null) return null;
        for (int i = 0; i < SN_TEX.Length; i++) if (tn.StartsWith(SN_TEX[i][0])) return SN_TEX[i][1];
        return null;
    }

    static Shader SnEmissive(UnitMenuController umc)
    {
        if (snEmissive != null || snEmissiveLooked) return snEmissive;
        snEmissiveLooked = true;
        try
        {   // the head already wears the emissive version of the skin shader: borrow it
            foreach (Renderer r in umc.GetComponentsInChildren<Renderer>(true))
                foreach (Material m in r.sharedMaterials)
                    if (m != null && m.shader != null && m.HasProperty("_Illum") && m.shader.name.Contains("Emissive") && !m.shader.name.Contains("No Cull"))
                    { snEmissive = m.shader; Log("Snikch look: emissive shader " + m.shader.name); return snEmissive; }
        }
        catch (Exception e) { Debug.LogError("[Personae] Snikch emissive search: " + e); }
        snEmissive = Shader.Find("Mordheim/Bumped Diffuse Specular Emissive Transparent IBL");
        if (snEmissive == null) snEmissive = Shader.Find("Mordheim/Bumped Diffuse Specular Emissive No Cull Transparent IBL");
        Log("Snikch look: emissive shader " + (snEmissive != null ? snEmissive.name + " (Shader.Find)" : "not found - bracer runes without glow"));
        return snEmissive;
    }

    // Repaints the materials in ms in place; true if any changed.
    static bool SnikchLookPaint(Mesh orig, Material[] ms, UnitMenuController umc)
    {
        if (!SnikchLookOn()) return false;
        bool changed = false;
        for (int i = 0; i < ms.Length; i++)
        {
            Material mt = ms[i];
            if (mt == null || mt.mainTexture == null || mt.name.StartsWith("snikch_")) continue;
            string tn = mt.mainTexture.name, b = SnLookBase(tn);
            if (b == null) continue;
            Texture2D d = SnLookTex(b, false);
            if (d == null) continue;
            Material c = new Material(mt); c.name = "snikch_" + mt.name;
            c.SetTexture("_MainTex", d);
            bool injuryHead = tn.StartsWith("ska_base_head_injury_01_");
            if (!injuryHead)
            {
                Texture2D n = SnLookTex(b + "_norm", true);
                if (n != null && c.HasProperty("_BumpMap")) c.SetTexture("_BumpMap", n);
                Texture2D g = SnLookTex(b + "_glow", false);
                if (g != null)
                {
                    if (!c.HasProperty("_Illum")) { Shader em = SnEmissive(umc); if (em != null) c.shader = em; }
                    if (c.HasProperty("_Illum"))
                    {
                        c.SetTexture("_Illum", g);
                        if (c.HasProperty("_GlowColor")) c.SetColor("_GlowColor", new Color(0.3f, 1f, 0.2f, 1f));
                        if (c.HasProperty("_GlowStrength")) c.SetFloat("_GlowStrength", 2.2f);
                    }
                }
            }
            ms[i] = c; changed = true;
            if (snikchLogged.Add("tex:" + tn)) Log("Snikch look paint " + tn + " -> " + b);
        }
        return changed;
    }
}
