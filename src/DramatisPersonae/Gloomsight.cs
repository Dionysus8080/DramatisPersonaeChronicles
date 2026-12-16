// v126: Gloomsight. At the start of each of Kratch's turns (not engaged, Warp-Lens Goggles worn) he sweeps the field
// with the lens: a free Perception roll (the 1 SP it costs is given back), the same the game gives an Augur.
// The sweep: brass lenses ratchet and the warpstone whines up, a green beam from his eye sweeps left to right and
// back while his head follows it, and every foe the roll finds within his full sight range glows green for a moment.
// kratch/disable_gloomsight.txt turns it off.
// v319: Snikch's Shadow-Wrapped carries the same free roll (SWEEP_SKILLS, The Assassin's Instincts): quiet, no beam,
// the foes found glow faintly blood-red. snikch/disable_instincts.txt turns it off.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    const int WARP_LENS = 1712;
    static int gsItem; static SweepDef gsDef; static bool gsFromSkill;
    static UnitController gsUnit; static float gsT0; static int gsSp = -1; static bool gsPulsed;
    static GameObject gsBeam; static AudioClip gsClip; static readonly List<GameObject> gsGlows = new List<GameObject>();
    const float GS_LEN = 2.4f, GS_YAW = 55f;
    static readonly Color WARP_GREEN = new Color(0.45f, 1f, 0.25f);
    static readonly Color SCENT_RED = new Color(0.75f, 0.12f, 0.10f);   // v319: what Snikch's instincts find shows as a faint blood-red

    // hook: end of UpdateEffects.Enter (turn start, after the turn-start effects)
    public static void KratchGloomsight(UnitController uc)
    {
        try
        {
            if (uc == null || uc.unit == null || uc.unit.isAI) return;
            if (uc.unit.Status == UnitStateId.OUT_OF_ACTION || uc.EngagedUnits.Count > 0) return;
            SweepDef sw; int lens = CarriedIn(uc.unit, SWEEPS, out sw);   // v246: any bearer of a SWEEPS item
            bool fromSkill = false;
            if (lens == 0) { lens = KnownIn(uc.unit, SWEEP_SKILLS, out sw); fromSkill = lens != 0; }   // v319: or a holder of a SWEEP_SKILLS passive
            if (lens == 0 || (sw.offFile != null && HasFile(DPRoot + sw.offFile))) return;
            gsItem = lens; gsDef = sw; gsFromSkill = fromSkill;
            gsSp = uc.unit.CurrentStrategyPoints;
            uc.SendSkill(SkillId.BASE_PERCEPTION);
            gsUnit = uc; gsT0 = Time.time; gsPulsed = false;
            Log("Gloomsight: " + uc.unit.Name + " sweeps the field (" + sw.name + ", free Perception, perception roll " + uc.unit.PerceptionRoll + "%)");
            if (sw.quiet) { TestSeen("sn_instincts"); return; }   // v319: an instinct: no beam, no whine
            Transform hd; Vector3 eye = uc.transform.position + Vector3.up * 1.2f;
            if (uc.BonesTr != null && uc.BonesTr.TryGetValue(BoneId.RIG_HEAD, out hd) && hd != null) eye = sw.kratchEye ? hd.TransformPoint(EYE_TIP) : hd.position;
            // v131: toned down: no launch burst, a soft whine
            if (gsClip == null) gsClip = MakeLensWhine();
            NurglePlay(gsClip, eye, uc, 0.22f, 1f);
        }
        catch (Exception e) { Debug.LogError("[Personae] gloomsight: " + e); }
    }

    // every frame for the sweeping unit (OnLateUpdate, v246: any bearer of a SWEEPS item)
    static void GloomsightTick(UnitMenuController k)
    {
        if (gsUnit == null || k != gsUnit) return;
        UnitController uc = gsUnit; float t = Time.time - gsT0;
        // the free roll: give the SP back as soon as it is spent
        if (gsSp >= 0 && t < 3f && uc.unit.CurrentStrategyPoints < gsSp)
        {
            uc.unit.SetAttribute(AttributeId.CURRENT_STRATEGY_POINTS, gsSp); gsSp = -1;
            PandoraSingleton<NoticeManager>.Instance.SendNotice(Notices.UPDATE_POINTS);
        }
        if (t > GS_LEN) { if (gsBeam != null) UnityEngine.Object.Destroy(gsBeam); gsBeam = null; if (t > GS_LEN + 1.5f) { ClearGlows(); gsUnit = null; } else FadeGlows(1f - (t - GS_LEN) / 1.5f); return; }
        float u = t / GS_LEN, env = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((GS_LEN - t) / 0.3f);
        float yaw = GS_YAW * Mathf.Sin(u * 2f * Mathf.PI);              // left, right, back to centre
        Transform hd = null;
        if (uc.BonesTr != null) uc.BonesTr.TryGetValue(BoneId.RIG_HEAD, out hd);
        Vector3 eye = hd != null ? (gsDef != null && gsDef.kratchEye ? hd.TransformPoint(EYE_TIP) : hd.position + uc.transform.forward * 0.12f) : uc.transform.position + Vector3.up * 1.2f;
        Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * Flat(uc.transform.forward).normalized;
        dir = (dir + Vector3.down * 0.08f).normalized;
        bool quiet = gsDef != null && gsDef.quiet;
        if (gsBeam == null && !quiet)
        {
            gsBeam = new GameObject("kratch_gloomsight");
            Light l = gsBeam.AddComponent<Light>(); l.type = LightType.Spot; l.color = WARP_GREEN; l.range = GsRange(uc); l.spotAngle = 16f; l.shadows = LightShadows.None;
            Light p = new GameObject("lens").AddComponent<Light>(); p.transform.SetParent(gsBeam.transform, false); p.type = LightType.Point; p.color = WARP_GREEN; p.range = 0.6f;
        }
        if (gsBeam != null) { gsBeam.transform.position = eye; gsBeam.transform.rotation = Quaternion.LookRotation(dir); }
        if (gsBeam != null) foreach (Light l in gsBeam.GetComponentsInChildren<Light>()) l.intensity = (l.type == LightType.Spot ? 1.1f : 0.7f) * env * (0.9f + 0.1f * Mathf.Sin(t * 47f));
        // half-way through, everything alive in range shows green through the lens
        if (!gsPulsed && u > 0.5f)
        {
            gsPulsed = true; int n = 0;
            // only what the roll found: a failed sweep shows nothing
            foreach (UnitController e in new List<UnitController>(uc.detectedUnits))
            {
                if (e == null || e == uc || e.unit == null || n >= 16) continue;
                if (Vector3.Distance(e.transform.position, uc.transform.position) > GsRange(uc)) continue;
                if (e.GetWarband() != null && uc.GetWarband() != null && e.GetWarband().teamIdx == uc.GetWarband().teamIdx) continue;
                GameObject g = new GameObject("gloomsight_glow"); g.transform.SetParent(e.transform, false); g.transform.localPosition = Vector3.up * 1.0f;
                Light gl = g.AddComponent<Light>(); gl.type = LightType.Point; gl.color = quiet ? SCENT_RED : WARP_GREEN; gl.range = quiet ? 1.0f : 1.4f; gl.intensity = 0f; gl.shadows = LightShadows.None;
                gsGlows.Add(g); n++;
            }
            Log("Gloomsight: " + (n > 0 ? n + " foe(s) within his " + (int)GsRange(uc) + " m sight glow through the lens" : "the lens shows nothing (roll failed or no foe in range)"));
            if (gsFromSkill)
                CLog(SkN(gsItem, "Shadow-Wrapped") + ", " + (gsDef != null ? gsDef.name : "instincts") + ": " + CN(uc) + (n > 0 ? " scents " + n + (n == 1 ? " foe" : " foes") + " in the dark." : " tastes the air and finds nothing."), uc);
            else
                CLog(CN(uc) + " sweeps the field through his " + ItN(gsItem, gsDef != null ? gsDef.name : "lens") + (n > 0 ? ": " + n + (n == 1 ? " foe glows" : " foes glow") + " green through the lens." : ", but the lens shows nothing."), uc);
        }
        if (gsPulsed) FadeGlows(Mathf.Clamp01((u - 0.5f) / 0.15f));
    }
    // his full sight range (the game's own view distance for him)
    static float GsRange(UnitController uc) { try { return Mathf.Max(10f, uc.unit.ViewDistance); } catch { return 35f; } }
    static void FadeGlows(float a)
    {
        foreach (GameObject g in gsGlows) if (g != null) { Light l = g.GetComponent<Light>(); if (l != null) l.intensity = 0.8f * Mathf.Clamp01(a) * (0.85f + 0.15f * Mathf.Sin(Time.time * 9f)); }
    }
    static void ClearGlows() { foreach (GameObject g in gsGlows) if (g != null) UnityEngine.Object.Destroy(g); gsGlows.Clear(); }

    // brass lens rings ratcheting into focus, then the warpstone in them whining up with a crackle
    static AudioClip MakeLensWhine()
    {
        const int SR = 44100; float dur = 1.1f; int n = (int)(SR * dur);
        float[] d = new float[n]; System.Random r = new System.Random(126);
        double ph = 0, ph2 = 0;
        float[] clicks = { 0.00f, 0.07f, 0.14f, 0.21f, 0.30f };
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR, x = 0f;
            foreach (float c in clicks)
            {
                float u = t - c; if (u < 0f || u > 0.03f) continue;
                x += ((float)(r.NextDouble() * 2 - 1) * 0.25f + (float)Math.Sin(2 * Math.PI * 1800 * u) * 0.25f) * Mathf.Exp(-u / 0.004f);   // a metal tick
            }
            if (t > 0.3f)
            {
                float u = t - 0.3f, f = 220f + 380f * (1f - Mathf.Exp(-u / 0.35f));
                ph += 2 * Math.PI * f / SR; ph2 += 2 * Math.PI * (f * 1.503f) / SR;
                float env = Mathf.Clamp01(u / 0.15f) * Mathf.Clamp01((dur - t) / 0.4f);
                float crackle = r.NextDouble() < 0.0015 ? (float)(r.NextDouble() * 2 - 1) * 0.8f : 0f;
                x += ((float)Math.Sin(ph) * 0.22f + (float)Math.Sin(ph2) * 0.08f) * env + crackle * env;
            }
            d[i] = (float)Math.Tanh(x * 1.1f) * 0.6f;
        }
        AudioClip a = AudioClip.Create("kratch_gloomsight", n, 1, SR, false); a.SetData(d, 0); return a;
    }
}
