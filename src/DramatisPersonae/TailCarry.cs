// v125: Snikch carries his tail blade like a weapon with weight: while he walks or runs his tail is held close and
// steady in the carry it has at rest instead of flopping with the run cycle. His rig is made posable (as for Shadow
// Stab) the first time he stands still on his own turn; the rest carry is learned from his idle and then applied,
// smoothed, whenever he moves. snikch/disable_tail_carry.txt turns it off.
using System;
using UnityEngine;

public static partial class DramatisPersonae
{
    static readonly string[] TAIL_NAMES = { "rig_tail1", "rig_tail2", "rig_tail3", "rig_tail4", "rig_tail5" };
    static Transform[] tcBones; static Quaternion[] tcIdle = new Quaternion[5], tcOut = new Quaternion[5];
    static int tcFor, tcIdleFrames; static bool tcFailed, tcOutSet; static float tcW, tcNextLook, tcCqcUntil; static bool tcMoving; static int tcLogs;

    // v176: two Snikches on one field (the enemy-Personae test) shared this state and kept stealing it from each
    // other, so neither held his tail. Each unit now keeps its own, swapped in and out around the carry.
    class TcState { public Transform[] bones; public Quaternion[] idle = new Quaternion[5], outQ = new Quaternion[5]; public int forId, idleFrames; public bool outSet, moving; public float w, nextLook, cqcUntil; }
    static readonly System.Collections.Generic.Dictionary<int, TcState> tcStates = new System.Collections.Generic.Dictionary<int, TcState>();
    static void TailCarry(UnitController uc)
    {
        if (uc == null) return;
        int id = uc.GetInstanceID(); TcState st;
        if (!tcStates.TryGetValue(id, out st)) { st = new TcState(); tcStates[id] = st; }
        tcBones = st.bones; tcIdle = st.idle; tcOut = st.outQ; tcFor = st.forId; tcIdleFrames = st.idleFrames; tcOutSet = st.outSet;
        tcMoving = st.moving; tcW = st.w; tcNextLook = st.nextLook; tcCqcUntil = st.cqcUntil;
        try { TailCarryOne(uc); }
        finally
        {
            st.bones = tcBones; st.idle = tcIdle; st.outQ = tcOut; st.forId = tcFor; st.idleFrames = tcIdleFrames; st.outSet = tcOutSet;
            st.moving = tcMoving; st.w = tcW; st.nextLook = tcNextLook; st.cqcUntil = tcCqcUntil;
        }
    }
    static void TailCarryOne(UnitController uc)
    {
        if (tcFailed || saFailed || uc == null || uc.unit == null || !IsSnikch(uc.unit) || uc.animator == null) return;
        if (System.IO.File.Exists(PersonaDir + "disable_tail_carry.txt")) { tcFailed = true; return; }
        float speed = 0f; try { speed = uc.animator.GetFloat(AnimatorIds.speed); } catch { }
        Transform root = uc.animator.transform;
        if (tcBones == null || tcFor != uc.GetInstanceID() || tcBones[4] == null)
        {
            // v128: the rig is made posable during the battle load; until then just wait (looked for once a second)
            if (Time.time < tcNextLook) return;
            tcNextLook = Time.time + 1f;
            if (FindDeep(root, "rig_tail5") == null) return;
            tcBones = new Transform[5];
            for (int i = 0; i < 5; i++) { tcBones[i] = FindDeep(root, TAIL_NAMES[i]); if (tcBones[i] == null) { tcFailed = true; Log("tail carry: tail bones not found, off"); return; } }
            tcFor = uc.GetInstanceID(); tcIdleFrames = 0; tcOutSet = false;
            if (tcLogs++ < 12) Log("tail carry: ready (" + uc.unit.Name + ")");
            SnikchAudit(uc);   // v380 sensor
        }
        if (stabTail == uc || saUnit == uc || zsUnit == uc) { tcOutSet = false; return; }   // Shadow Stab poses the tail itself
        // v134: his speed reads ~0.07 standing still, right on the old 0.05 line: the carry flicked on and off (the tail
        // blade jumped about). Moving now needs a real walk, with hysteresis
        tcMoving = tcMoving ? speed > 0.15f : speed > 0.30f;
        bool moving = tcMoving;
        // v131: in his combat stance (engaged, the close-combat idle) the clip swings the tail blade into his own body:
        // the carry is held there too, and it is only learned from his ordinary idle
        string clip = TopClip(uc.animator);
        bool cqc = clip.Contains("cqc") || clip.Contains("parry") || (uc.Engaged && clip.Contains("idle"));
        bool cqcNow = cqc && clip.Contains("idle") || clip.Contains("parry_med");
        if (cqcNow) tcCqcUntil = Time.time + 0.6f;          // v134: blends between clips no longer flicker it
        bool cqcIdle = cqcNow || Time.time < tcCqcUntil;
        if (!moving && !cqcIdle && !uc.Engaged && speed < 0.12f)
        {   // learn the carry from his idle (slowly, so the idle's own breathing averages out)
            for (int i = 0; i < 5; i++) tcIdle[i] = tcIdleFrames == 0 ? tcBones[i].localRotation : Quaternion.Slerp(tcIdle[i], tcBones[i].localRotation, 0.04f);
            tcIdleFrames++;
        }
        if (tcIdleFrames < 15) return;
        tcW = Mathf.MoveTowards(tcW, moving || cqcIdle ? 1f : 0f, Time.deltaTime * 4f);
        if (cqcIdle && tcLogs < 6 && tcW >= 1f && !moving) { tcLogs++; Log("tail carry: tail blade held clear in the combat stance (" + clip + ")"); }
        if (tcW <= 0.001f) { tcOutSet = false; return; }
        // the base of the tail stays firm, the tip a little freer, then the result is smoothed over time
        // v138: the combat stance's clip twitches the tail fast; the 10-25% of it that still came through, at the
        // tail's length, shook the blade. Held fully now, with a slow sway of its own and heavier smoothing.
        float[] hold = { 1f, 1f, 1f, 1f, 1f };
        float sway = Mathf.Sin(Time.time * 2f * Mathf.PI * 0.35f) * 3f;
        for (int i = 0; i < 5; i++)
        {
            Quaternion want = Quaternion.Slerp(tcBones[i].localRotation, tcIdle[i], hold[i] * tcW);
            if (i >= 2) want = want * Quaternion.Euler(0f, sway * tcW * (i - 1) * 0.5f, 0f);
            if (tcOutSet) want = Quaternion.Slerp(tcOut[i], want, Mathf.Clamp01(Time.deltaTime * 6f));
            tcOut[i] = want; tcBones[i].localRotation = want;
        }
        tcOutSet = true;
        if (moving && tcLogs < 3) { tcLogs++; Log("tail carry: holding the tail blade steady while moving (speed " + speed.ToString("0.00") + ")"); }
    }
    static string TopClip(Animator an)
    {
        try
        {
            AnimatorClipInfo[] ci = an.GetCurrentAnimatorClipInfo(0); AnimationClip top = null; float bw = 0f;
            foreach (AnimatorClipInfo c in ci) if (c.clip != null && c.weight > bw) { bw = c.weight; top = c.clip; }
            return top != null ? top.name : "";
        }
        catch { return ""; }
    }
}
