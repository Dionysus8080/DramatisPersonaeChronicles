// v276: the Scorpion Strike, Shadow Stab's finisher. The old finisher played his twin-blade flurry and bent the tail
// in on top of it with a smoothed, per-frame IK that was blended with the flurry underneath: the tail wobbled like a
// rope and nothing about his body said "killing blow". Now the whole of him is posed by hand, frame for frame, over
// the game's clip (it still runs underneath for the game's timing):
//   COIL    0.00-0.28  he sinks low, both arm blades cock back and up, the tail curls high over his head like a
//                      scorpion's sting, blade aimed at the mark (a ringing "shing" as the blades come up)
//   HOLD    0.28-0.40  a beat of trembling tension
//   STRIKE  0.40-0.47  all three blades at once: a hop forward, the spine whips in, the arm blades drive into throat
//                      and ribs and the tail comes over his shoulder point-first into the chest (a whoosh)
//   IMPACT  0.47       hit-stop (the world all but freezes for a tenth of a second), a camera jolt, blood at every
//                      blade, a wet thunk; then the deep slow motion and the terror wave, as before
//   IMPALED 0.47-0.95  the mark is lifted onto his toes by the tail
//   RIP     0.95-1.20  all three blades torn free, a spray of blood, the tail flicks it off
//   GUARD   then        he settles into his guard until the game's clip is done, and hands himself back
// The tail is placed along a curve (no IK, no smoothing, no blending with the animation while it strikes), so it moves
// as one stiff, deliberate weapon. snikch/disable_scorpion.txt brings back the old finisher.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    static UnitController zsUnit, zsVictim; static float zsT0, zsEndT; static bool zsFailed, zsSnap, zsImpact, zsRip, zsFlick, zsWhoosh, zsLogPeak;
    static Quaternion[] zsGuardQ; static Vector3 zsPelvisP; static Vector3[] zsSegOrig; static Transform[] zsSegFor;
    static float zsNatural, zsBlade; static Vector3 zsFwd;
    static Transform zsLiftT; static Vector3 zsLiftOrig; static bool zsLiftOn;
    static float zsShakeUntil, zsShakeAmp;
    static AudioClip zsShing, zsWhooshClip, zsThunk;

    const float ZS_COIL = 0.28f, ZS_HOLD = 0.40f, ZS_HIT = 0.47f, ZS_RIP0 = 0.95f, ZS_RIP1 = 1.20f;

    static bool ScorpionOn() { return !zsFailed && !saFailed && !HasFile(SnikchDir + "disable_scorpion.txt"); }

    // from StabVariation, as the finisher launches
    static void ScorpionLaunch(UnitController uc)
    {
        if (!ScorpionOn()) return;
        try
        {
            if (uc.animator == null || FindDeep(uc.animator.transform, "rig_RArm21") == null) { Log("scorpion strike: Snikch's rig is not posable, the old finisher plays"); return; }
            if (SaRig(uc) == null || TailBones(uc) == null) { Log("scorpion strike: bones not found, the old finisher plays"); return; }
            ScorpionRestore();
            zsUnit = uc; zsVictim = null; zsT0 = Time.time; zsEndT = -1f; zsSnap = true;
            zsImpact = zsRip = zsFlick = zsWhoosh = zsLogPeak = false;
            SnCloakCalm(uc, 6f);
            Log("scorpion strike: coil");
            if (zsShing == null) zsShing = MakeShing();
            NurglePlay(zsShing, uc.transform.position + Vector3.up * 1.0f, uc, 0.55f, 1f);
        }
        catch (Exception e) { zsFailed = true; zsUnit = null; Debug.LogError("[Personae] scorpion launch: " + e); }
    }

    static float ZsSm(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }

    // every frame after the animator (from StabLateUpdate). true = the scorpion has Snikch this frame
    static bool ScorpionLateUpdate(UnitController uc)
    {
        if (zsUnit == null || uc != zsUnit) return false;
        if (zsFailed) { ScorpionRestore(); zsUnit = null; return false; }
        StabArmRig g = SaRig(uc); Transform[] b = TailBones(uc);
        if (g == null || b == null) { ScorpionRestore(); zsUnit = null; return false; }
        UnitController v = zsVictim ?? uc.defenderCtrlr ?? stabVictim;
        if (v == null) { if (Time.time - zsT0 > 1f) { ScorpionRestore(); zsUnit = null; stabTail = null; } return true; }
        zsVictim = v;
        stabImpactDone = true;   // the old finisher's slow motion is ours now
        float t = Time.time - zsT0;

        if (zsSnap)
        {   // the guard he strikes from and returns to; the tail's own length
            zsSnap = false;
            zsGuardQ = new Quaternion[g.all.Length];
            for (int i = 0; i < g.all.Length; i++) zsGuardQ[i] = g.idleOk ? g.idleQ[i] : g.all[i].localRotation;
            zsPelvisP = g.pelvis != null ? (g.idleOk ? g.idleP : g.pelvis.localPosition) : Vector3.zero;
            SaHipsSnap(uc, g);   // v344
            zsSegFor = b; zsSegOrig = new Vector3[5]; zsNatural = 0f;
            for (int i = 1; i < 5; i++) { zsSegOrig[i] = b[i].localPosition; zsNatural += (b[i].position - b[i - 1].position).magnitude; }
            zsBlade = (b[4].TransformPoint(BLADE_TIP_LOCAL) - b[4].position).magnitude;
            Vector3 d = v.transform.position - uc.transform.position; d.y = 0f;
            zsFwd = d.sqrMagnitude > 1e-4f ? d.normalized : uc.transform.forward;
            {   // v333: the tail's starting pose, taken once in his own body frame: the animation underneath never moves it again
                Vector3 sd = Vector3.Cross(Vector3.up, zsFwd), B0 = b[0].position;
                Vector3 a1w = B0 + (b[2].position - B0) * 0.6f, a2w = b[3].position, a3w = b[4].position;
                zsA0 = new Vector3[3];
                Vector3[] aw = { a1w, a2w, a3w };
                for (int i = 0; i < 3; i++) { Vector3 d0 = aw[i] - B0; zsA0[i] = new Vector3(Vector3.Dot(d0, sd), Vector3.Dot(d0, Vector3.up), Vector3.Dot(d0, zsFwd)); }
                zsBaseQ = new Quaternion[5]; for (int i = 0; i < 5; i++) zsBaseQ[i] = b[i].localRotation;
            }
            Log("scorpion strike: from " + (g.idleOk ? "his combat guard" : "the pose he had") + " at " + v.unit.Name + ", tail " + zsNatural.ToString("0.00") + " m + blade " + zsBlade.ToString("0.00") + " m");
        }

        // ---- the phases
        float c = ZsSm(t / ZS_COIL);
        float sRaw = Mathf.Clamp01((t - ZS_HOLD) / (ZS_HIT - ZS_HOLD));
        float s = sRaw * sRaw * sRaw;                                   // accelerating: slow out of the coil, then a snap
        float r = ZsSm((t - ZS_RIP0) / (ZS_RIP1 - ZS_RIP0));
        if (zsEndT < 0f && t > ZS_RIP1 && (TopClip(uc.animator).Contains("idle") || t > 3.2f)) zsEndT = t;
        float hw = ZsSm(t / 0.06f) * (zsEndT >= 0f ? 1f - ZsSm((t - zsEndT) / 0.25f) : 1f);
        float tailW = hw * (1f - ZsSm((t - ZS_RIP1) / 0.30f));
        if (zsEndT >= 0f && t - zsEndT > 0.25f) { ScorpionRestore(); zsUnit = null; stabTail = null; Log("scorpion strike: back in his own stance"); return false; }

        if (!zsWhoosh && t >= ZS_HOLD) { zsWhoosh = true; if (zsWhooshClip == null) zsWhooshClip = MakeWhoosh(); NurglePlay(zsWhooshClip, uc.transform.position + Vector3.up * 1.2f, uc, 0.9f, 1f); }

        // ---- the body: his guard, sunk into the coil, launched into the strike, back out with the rip
        Vector3 up = Vector3.up, fwd = zsFwd, side = Vector3.Cross(up, fwd);
        for (int i = 0; i < g.all.Length; i++) if (g.all[i] != null) g.all[i].localRotation = Quaternion.Slerp(g.all[i].localRotation, zsGuardQ[i], hw);
        if (g.pelvis != null)
        {
            SaHipsHold(uc, g, hw);   // v344: the whole model: hips in his own frame
            float lunge = s * (1f - r);
            Vector3 off = (-up * 0.13f - fwd * 0.07f) * c * (1f - s)                  // sunk low and drawn back
                        + fwd * 0.36f * lunge                                         // the spring forward
                        + up * 0.11f * Mathf.Sin(Mathf.PI * sRaw) * (1f - r);          // ...in a hop
            g.pelvis.position += off * hw;
        }
        float spine = 14f * c * (1f - s) + 26f * s * (1f - r) - 8f * Mathf.Sin(Mathf.PI * r);
        if (g.sp[0] != null) g.sp[0].rotation = Quaternion.AngleAxis(spine * hw, side) * g.sp[0].rotation;
        if (g.sp[2] != null) g.sp[2].rotation = Quaternion.AngleAxis(-spine * 0.5f * hw, side) * g.sp[2].rotation;   // eyes stay on the mark

        // ---- where the blades go in
        Collider col = v.GetComponent<Collider>();
        Vector3 chest = col != null ? col.bounds.center : v.transform.position + up * 0.8f;
        float ext = col != null ? col.bounds.extents.y : 0.8f;
        if (col != null) { Vector3 near = col.ClosestPointOnBounds(uc.transform.position + up * 1f); chest = Vector3.Lerp(near, chest, 0.35f); }
        Vector3 throat = chest + up * ext * 0.45f, ribs = chest - up * ext * 0.05f, heart = chest + up * ext * 0.2f;

        // ---- both arm blades
        ZsArm(g.r, g.wr, throat, fwd, side, c, s, r, hw, true);
        ZsArm(g.l, g.wl, ribs, fwd, side, c, s, r, hw, false);

        // ---- the tail: a scorpion's sting, placed along a curve
        if (tailW > 0f) ZsTail(b, g, uc, heart, fwd, side, t, c, s, r, tailW);

        // ---- the beats
        if (!zsImpact && t >= ZS_HIT) { zsImpact = true; uc.StartCoroutine(ZsImpact(uc, v, b, g)); }
        if (zsImpact) ZsLift(v, t, hw);
        if (!zsRip && t >= ZS_RIP0 + 0.05f)
        {
            zsRip = true;
            Fx("fx_skill_warped_blood_large_01", heart);
            Fx("fx_skill_ripping_claws_large_hit_01", chest);
            if (squelchClip == null) squelchClip = MakeSquelch();
            NurglePlay(squelchClip, chest, uc, 0.9f, 0.85f);
            Log("scorpion strike: blades torn free");
        }
        if (!zsFlick && t >= ZS_RIP1 - 0.05f)
        {
            zsFlick = true;
            try { Fx("fx_skill_warped_blood_large_01", b[4].TransformPoint(BLADE_TIP_LOCAL)); } catch { }
        }
        return true;
    }

    // one arm blade: from the guard, cocked back and up in the coil, driven point-first into the mark, flung out on the rip
    static void ZsArm(Transform[] a, Transform wbone, Vector3 aim, Vector3 fwd, Vector3 side, float c, float s, float r, float hw, bool right)
    {
        if (hw <= 0f || a == null || a[5] == null) return;
        Transform upA = a[1], fore = a[3], palm = a[5];
        float sd = right ? 1f : -1f;
        Vector3 guard = palm.position;
        Vector3 cocked = guard - fwd * 0.24f + Vector3.up * 0.20f + side * sd * 0.10f;
        Vector3 tip = BladeTip(wbone, palm); float blade = Mathf.Clamp((tip - palm.position).magnitude, 0.15f, 0.9f);
        Vector3 inDir = (aim - upA.position).normalized;
        Vector3 driven = aim - inDir * blade * 0.5f;                         // the paw stops with half the blade in him
        Vector3 flung = guard + side * sd * 0.22f - fwd * 0.05f + Vector3.up * 0.06f;
        Vector3 p = Vector3.Lerp(guard, cocked, c);
        p = Vector3.Lerp(p, driven, s);
        p = Vector3.Lerp(p, flung, r);
        p = Vector3.Lerp(p, guard, ZsSm(r * 1.3f - 0.3f) * 0.5f);
        Vector3 pole = fore.position + side * sd * 0.30f - Vector3.up * 0.20f;  // elbows out and down
        TwoBoneIK(upA, fore, palm, p, pole, hw);
        float point = s * (1f - r) * hw;
        if (point > 0f)
        {   // point-first into him, with a twist as it bites
            Vector3 bd = BladeTip(wbone, palm) - palm.position, want = aim - palm.position;
            if (bd.sqrMagnitude > 1e-6f && want.sqrMagnitude > 1e-6f)
            {
                palm.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(bd, want), point) * palm.rotation;
                palm.rotation = Quaternion.AngleAxis(30f * point * sd, want.normalized) * palm.rotation;
            }
        }
        else if (c > 0f)
        {   // in the coil the blades point back over his shoulders, edges out
            Vector3 bd = BladeTip(wbone, palm) - palm.position, want = Vector3.up * 0.8f - fwd * 0.6f + side * sd * 0.3f;
            if (bd.sqrMagnitude > 1e-6f) palm.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(bd, want), c * (1f - s) * hw * 0.8f) * palm.rotation;
        }
    }

    static Vector3 Bez(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u)
    {
        float v = 1f - u; return v * v * v * a + 3f * v * v * u * b + 3f * v * u * u * c + u * u * u * d;
    }

    static readonly Vector3[] zsCurve = new Vector3[41]; static readonly float[] zsArc = new float[41];
    static Vector3[] zsA0; static Quaternion[] zsBaseQ;   // v333
    static readonly Quaternion[] zsAnimQ = new Quaternion[5];
    static void ZsTail(Transform[] b, StabArmRig g, UnitController uc, Vector3 heart, Vector3 fwd, Vector3 side, float t, float c, float s, float r, float w)
    {
        Vector3 up = Vector3.up;
        for (int i = 0; i < 5; i++) zsAnimQ[i] = b[i].localRotation;
        Vector3 B = b[0].position;
        Vector3 H = (g.sp[2] != null ? g.sp[2].position : uc.transform.position + up * 1.2f) + up * 0.15f;
        // the three poses of the sting, as Bezier controls from the tail's root
        Vector3 c1 = B - fwd * 0.45f + up * 0.30f, c2 = H - fwd * 0.30f + up * 0.75f + side * 0.15f, c3 = H + fwd * 0.20f + up * 0.50f + side * 0.18f;   // coiled over his head
        Vector3 over = H + up * 0.70f + fwd * 0.15f + side * 0.12f, inDir = (heart - over).normalized;
        Vector3 s1 = B - fwd * 0.25f + up * 0.55f, s2 = over, s3 = heart - inDir * zsBlade * 0.55f;                                                        // over the shoulder, point-first in
        Vector3 f1 = B - fwd * 0.30f + up * 0.40f, f2 = H + up * 0.80f + side * 0.15f - fwd * 0.10f, f3 = H + up * 0.65f + side * 0.55f + fwd * 0.10f;      // ripped out, flicked aside
        // v333: no tremble on the tail (it read as a wobble); the held breath is in his body alone
        // from where the tail was when the strike began (fixed in his body frame), into the coil
        Vector3 a1 = B + side * zsA0[0].x + up * zsA0[0].y + fwd * zsA0[0].z;
        Vector3 a2 = B + side * zsA0[1].x + up * zsA0[1].y + fwd * zsA0[1].z;
        Vector3 a3 = B + side * zsA0[2].x + up * zsA0[2].y + fwd * zsA0[2].z;
        Vector3 p1 = Vector3.Lerp(a1, c1, c), p2 = Vector3.Lerp(a2, c2, c), p3 = Vector3.Lerp(a3, c3, c);
        p1 = Vector3.Lerp(p1, s1, s); p2 = Vector3.Lerp(p2, s2, s); p3 = Vector3.Lerp(p3, s3, s);
        p1 = Vector3.Lerp(p1, f1, r); p2 = Vector3.Lerp(p2, f2, r); p3 = Vector3.Lerp(p3, f3, r);
        // sample the curve by length
        zsArc[0] = 0f; zsCurve[0] = B;
        for (int i = 1; i <= 40; i++) { zsCurve[i] = Bez(B, p1, p2, p3, i / 40f); zsArc[i] = zsArc[i - 1] + (zsCurve[i] - zsCurve[i - 1]).magnitude; }
        float len = zsArc[40];
        float k2 = Mathf.Clamp(len / Mathf.Max(0.05f, zsNatural), 0.9f, 2.4f);
        for (int i = 1; i < 5; i++) b[i].localPosition = zsSegOrig[i] * Mathf.Lerp(1f, k2, w);
        // each joint at its share of the length along the curve, each bone turned to point at the next joint
        for (int i = 0; i < 5; i++) b[i].localRotation = zsBaseQ[i];   // v333: posed from the same start every frame (no twist from the animation)
        float acc = 0f;
        for (int j = 0; j < 4; j++)
        {
            acc += zsSegOrig[j + 1].magnitude > 0f ? (b[j + 1].position - b[j].position).magnitude : 0f;
            Vector3 want = ZsAt(Mathf.Min(acc, len)) - b[j].position, cur = b[j + 1].position - b[j].position;
            if (want.sqrMagnitude > 1e-6f && cur.sqrMagnitude > 1e-6f) b[j].rotation = Quaternion.FromToRotation(cur, want) * b[j].rotation;
        }
        {   // the blade along the curve's end, point first
            Vector3 tan = (zsCurve[40] - zsCurve[37]); if (s > 0.5f && r < 0.5f) tan = heart - b[4].position;
            Vector3 ax = b[4].TransformDirection(BLADE_AXIS_LOCAL);
            if (tan.sqrMagnitude > 1e-6f) b[4].rotation = Quaternion.FromToRotation(ax, tan) * b[4].rotation;
        }
        if (w < 0.999f) for (int i = 0; i < 5; i++) b[i].localRotation = Quaternion.Slerp(zsAnimQ[i], b[i].localRotation, w);
        if (!zsLogPeak && s >= 1f)
        {
            zsLogPeak = true;
            Log("scorpion strike: sting in, blade point " + (b[4].TransformPoint(BLADE_TIP_LOCAL) - heart).magnitude.ToString("0.00") + " m from the mark's heart (tail x" + k2.ToString("0.00") + ")");
        }
    }
    static Vector3 ZsAt(float d)
    {
        for (int i = 1; i <= 40; i++)
            if (zsArc[i] >= d) { float u = (d - zsArc[i - 1]) / Mathf.Max(1e-5f, zsArc[i] - zsArc[i - 1]); return Vector3.Lerp(zsCurve[i - 1], zsCurve[i], u); }
        return zsCurve[40];
    }

    // the mark, run through, rises onto his toes on the tail and sinks back as the blades come out
    static void ZsLift(UnitController v, float t, float hw)
    {
        try
        {
            if (v == null || v.animator == null || v.animator.applyRootMotion) return;
            Transform m = v.animator.transform; if (m == v.transform) return;
            if (!zsLiftOn) { zsLiftT = m; zsLiftOrig = m.localPosition; zsLiftOn = true; }
            float lift = ZsSm((t - ZS_HIT) / 0.13f) * (1f - ZsSm((t - ZS_RIP0) / 0.15f));
            Vector3 upL = m.parent != null ? m.parent.InverseTransformDirection(Vector3.up) : Vector3.up;
            m.localPosition = zsLiftOrig + upL * 0.10f * lift * hw;
        }
        catch { }
    }

    static IEnumerator ZsImpact(UnitController snikch, UnitController victim, Transform[] b, StabArmRig g)
    {
        Vector3 vp = victim != null ? victim.transform.position : snikch.transform.position;
        // blood at every blade
        try { Fx("fx_skill_warped_blood_large_01", b[4].TransformPoint(BLADE_TIP_LOCAL)); } catch { }
        try { Fx("fx_skill_ripping_claws_large_hit_01", BladeTip(g.wr, g.r[5])); Fx("fx_skill_ripping_claws_large_hit_01", BladeTip(g.wl, g.l[5])); } catch { }
        Fx("fx_skill_warped_blood_large_01", vp + Vector3.up * 0.8f);
        Fx("fx_skill_death_stench_effect_01", vp);
        Fx("fx_skill_specific_terror_launch_01", snikch.transform.position);
        if (zsThunk == null) zsThunk = MakeThunk();
        NurglePlay(zsThunk, vp + Vector3.up * 1f, snikch, 1f, 1f);
        zsShakeUntil = Time.realtimeSinceStartup + 0.35f; zsShakeAmp = 0.07f;
        Log("scorpion strike: all three blades in " + (victim != null ? victim.unit.Name : "?"));
        float old = Time.timeScale, oldFixed = Time.fixedDeltaTime;
        if (old < 0.01f) old = 1f;
        // the hit-stop: the world all but stops on the blow
        Time.timeScale = 0.03f; Time.fixedDeltaTime = oldFixed * 0.03f;
        float end = Time.realtimeSinceStartup + 0.10f;
        while (Time.realtimeSinceStartup < end) yield return null;
        // then the deep slow motion of the killing
        if (Mathf.Abs(Time.timeScale - 0.03f) < 0.001f) { Time.timeScale = 0.2f; Time.fixedDeltaTime = oldFixed * 0.2f; }
        end = Time.realtimeSinceStartup + 1.1f;
        while (Time.realtimeSinceStartup < end) yield return null;
        if (Mathf.Abs(Time.timeScale - 0.2f) < 0.001f) Time.timeScale = old;
        Time.fixedDeltaTime = oldFixed;
        try { TerrorWave(snikch, victim); } catch (Exception e) { Debug.LogError("[Personae] terror wave: " + e); }
    }

    // the camera jolt on the blow (added by the stab camera after it frames the two of them)
    static Vector3 ZsShake()
    {
        float left = zsShakeUntil - Time.realtimeSinceStartup;
        if (left <= 0f) return Vector3.zero;
        float k = zsShakeAmp * (left / 0.35f), tt = Time.realtimeSinceStartup * 60f;
        return new Vector3(Mathf.Sin(tt * 1.3f), Mathf.Sin(tt * 1.7f + 1f) * 0.7f, Mathf.Sin(tt * 1.1f + 2f)) * k;
    }

    static void ScorpionRestore()
    {
        if (zsSegFor != null && zsSegOrig != null) for (int i = 1; i < 5; i++) if (zsSegFor[i] != null) zsSegFor[i].localPosition = zsSegOrig[i];
        zsSegFor = null;
        if (zsLiftOn && zsLiftT != null) zsLiftT.localPosition = zsLiftOrig;
        zsLiftOn = false; zsLiftT = null;
    }

    // ---- sounds, made here (no sound of the game's is quite right for any of them)
    const int ZSR = 44100;
    static AudioClip ZsClip(string name, float[] d) { AudioClip c = AudioClip.Create(name, d.Length, 1, ZSR, false); c.SetData(d, 0); return c; }
    // two blades coming up: a bright metallic ring, two strikes a hair apart
    static AudioClip MakeShing()
    {
        int n = (int)(ZSR * 0.9f); float[] d = new float[n]; var rnd = new System.Random(31);
        float[] fr = { 2210f, 3380f, 4720f, 6150f, 7930f }; float[] am = { 0.55f, 0.42f, 0.30f, 0.2f, 0.12f };
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / ZSR, x = 0f;
            for (int h = 0; h < fr.Length; h++)
            {
                x += am[h] * Mathf.Sin(2f * Mathf.PI * fr[h] * t) * Mathf.Exp(-t / (0.32f - h * 0.04f));
                float t2 = t - 0.045f; if (t2 > 0f) x += am[h] * 0.8f * Mathf.Sin(2f * Mathf.PI * fr[h] * 1.013f * t2) * Mathf.Exp(-t2 / (0.30f - h * 0.04f));
            }
            float scrape = (float)(rnd.NextDouble() * 2 - 1) * Mathf.Exp(-t / 0.03f) * 0.5f;
            d[i] = (float)Math.Tanh((x + scrape) * 0.9f) * 0.8f;
        }
        return ZsClip("snikch_shing", d);
    }
    // the tail cutting the air: band-passed noise sweeping up, then away
    static AudioClip MakeWhoosh()
    {
        int n = (int)(ZSR * 0.35f); float[] d = new float[n]; var rnd = new System.Random(57);
        double lp = 0, hp = 0, prev = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / ZSR, u = t / 0.35f;
            float env = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.6f)) * (u < 0.25f ? u / 0.25f : 1f);
            double a = 0.04 + 0.30 * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.2f));   // brighter at the peak of the swing
            double w = rnd.NextDouble() * 2 - 1;
            lp += (w - lp) * a; hp = lp - prev; prev = lp;
            d[i] = (float)(lp * 1.6 + hp * 0.8) * env;
        }
        return ZsClip("snikch_whoosh", d);
    }
    // the blow landing: a heavy, wet thunk with a crunch in it
    static AudioClip MakeThunk()
    {
        int n = (int)(ZSR * 0.7f); float[] d = new float[n]; var rnd = new System.Random(83);
        double ph = 0, lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / ZSR;
            float f = 55f + 120f * Mathf.Exp(-t / 0.05f); ph += 2 * Math.PI * f / ZSR;
            float body = (float)Math.Sin(ph) * Mathf.Exp(-t / 0.16f);
            double w = rnd.NextDouble() * 2 - 1; lp += (w - lp) * 0.25;
            float crunch = (float)lp * Mathf.Exp(-t / 0.045f) * 1.4f * (0.6f + 0.4f * Mathf.Sin(t * 900f));
            float snap = (float)w * Mathf.Exp(-t / 0.006f) * 0.6f;
            d[i] = (float)Math.Tanh((body * 1.3f + crunch + snap) * 1.8f) * 0.95f;
        }
        return ZsClip("snikch_thunk", d);
    }
}
