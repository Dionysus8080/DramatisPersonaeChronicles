// v332: ghosts only, the spell's own projectile and impact effects are gone (DB skill_fx), no extra hit flash.
// v312: the Dreaded Thirteenth calls the Council's Stormvermin. As the spell lands, beside every foe it strikes a
// Stormvermin steps out of nothing, swings its halberd once and is gone again. Only a picture: the spell's own damage
// is the blow. The shades are menu models (as Kratch's slave is), loaded as the casting starts so they are ready
// when it lands; they never join a warband, take no turn and are destroyed after the blow.
// Off: thanquol/disable_thirteen_shades.txt
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    // v312 registry: a spell that calls a shade beside every foe it strikes (base spell -> who comes, armed with what)
    public class ShadeCall { public UnitId unit; public ItemId weapon; public string name; public ShadeCall(UnitId u, ItemId w, string n) { unit = u; weapon = w; name = n; } }
    static readonly Dictionary<int, ShadeCall> SHADE_CALLS = new Dictionary<int, ShadeCall>
    {
        { 1708, new ShadeCall(UnitId.BLACK_SKAVEN, ItemId.HALBERD, "Stormvermin") },   // the Dreaded Thirteenth: the Council's Stormvermin
    };
    static ShadeCall CallOf(int spell) { ShadeCall c; return SHADE_CALLS.TryGetValue(B(spell), out c) ? c : null; }
    const int SHADES_MAX = 13;
    static readonly Vector3 SHADE_PARK = new Vector3(0f, -500f, 0f);
    static readonly List<ThirteenShade> shadePool = new List<ThirteenShade>();
    static bool shadesFailed; static int shadeLogs;

    static bool ShadesOn() { return !shadesFailed && !HasFile(ThanquolDir + "disable_thirteen_shades.txt"); }

    // OnActivate: the casting begins, load as many shades as there are foes in reach (at least one)
    static void ThirteenCast(ActionStatus action, UnitController owner)
    {
        if (action == null || owner == null || action.skillData == null || !ShadesOn()) return;
        ShadeCall call = CallOf((int)action.skillData.Id); if (call == null) return;
        shadePool.RemoveAll(s => s == null);
        int want = 1;
        try { if (owner.defenders != null) want = Mathf.Clamp(owner.defenders.Count, 1, SHADES_MAX); } catch { }
        int idle = 0; foreach (ThirteenShade s in shadePool) if (!s.busy && s.call == call) idle++;
        for (int i = idle; i < want; i++) LoadShade(owner, call);
    }

    static void LoadShade(UnitController host, ShadeCall call)
    {
        UnitSave us = new UnitSave(call.unit); us.stats.name = call.name;
        Unit su = new Unit(us);
        su.EquipItem(UnitSlotId.SET1_MAINHAND, call.weapon);
        try { su.EquipItem(UnitSlotId.ARMOR, ItemId.HEAVY_ARMOR); } catch { }
        try { su.EquipItem(UnitSlotId.HELMET, ItemId.HELMET); } catch { }
        ThirteenShade holder = null;
        host.StartCoroutine(UnitMenuController.LoadUnitPrefabAsync(su, go =>
        {
            go.name = "shade_" + call.name;
            go.transform.position = SHADE_PARK;
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            Animator a = go.GetComponent<Animator>(); if (a != null) a.applyRootMotion = false;
            holder = go.AddComponent<ThirteenShade>();
            holder.umc = go.GetComponent<UnitMenuController>(); holder.call = call;
            shadePool.Add(holder);
        }, () => { if (holder != null) { holder.loaded = true; try { AnimationClip c = ShadeClip(holder.GetComponent<Animator>()); if (c != null) shadeClipLen = c.length; } catch { } } }));   // v372: the swing's length known before the first strike
    }

    // v371: the damage lands at the release (the game's projectile hit), but SpellCurse only comes at the end of the
    // cast sequence, well after: the shades are now sent from Thanquol's cast pose, timed so each blade meets its foe
    // at the release. SpellCurse stays the fallback (cast pose off, or another caster).
    static bool thirteenEarly; public static float shadeClipLen = 1.3f; const float SHADE_APPEAR = 0.3f, SHADE_HIT_AT = 0.45f; public const float SHADE_APPEAR_PUB = SHADE_APPEAR, SHADE_HIT_AT_PUB = SHADE_HIT_AT;
    static System.Reflection.FieldInfo scSuccess;
    public static void ThirteenEarly(UnitController uc, float t, float predRel, bool fresh)
    {
        if (fresh) thirteenEarly = false;
        if (thirteenEarly || uc == null || uc.unit == null || !ShadesOn() || uc.CurrentAction == null || uc.CurrentAction.skillData == null) return;
        ShadeCall call = CallOf((int)uc.CurrentAction.skillData.Id); if (call == null) return;
        if (t < predRel - (SHADE_APPEAR + shadeClipLen * SHADE_HIT_AT)) return;
        thirteenEarly = true;
        bool ok = true;
        try
        {
            object st = uc.StateMachine.GetState(28);
            if (scSuccess == null) scSuccess = typeof(SpellCasting).GetField("spellSuccess", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (st != null && scSuccess != null) ok = (bool)scSuccess.GetValue(st);
        }
        catch { }
        if (!ok) { Log("Dreaded Thirteenth: the spell fails, no shades"); return; }
        SendShades(uc, call, true);
    }

    // SpellCurse.Enter: the spell has landed; one shade for every foe it struck (unless the cast pose sent them already)
    static void ThirteenLands(UnitController uc)
    {
        if (uc == null || uc.unit == null || !ShadesOn()) return;
        if (thirteenEarly) { thirteenEarly = false; return; }
        ShadeCall call = CallOf((int)uc.currentSpellId); if (call == null) return;
        if (!uc.currentSpellSuccess) return;
        SendShades(uc, call, false);
    }

    static void SendShades(UnitController uc, ShadeCall call, bool early)
    {
        List<UnitController> foes = new List<UnitController>();
        int team = TeamOf(uc);
        try { if (uc.defenders != null) foreach (UnitController d in uc.defenders) if (d != null && d != uc && d.unit != null && TeamOf(d) != team && !foes.Contains(d)) foes.Add(d); } catch { }
        if (foes.Count == 0) return;
        shadePool.RemoveAll(s => s == null);
        int used = 0;
        for (int i = 0; i < foes.Count && i < SHADES_MAX; i++)
        {
            ThirteenShade s = shadePool.Find(x => !x.busy && x.call == call);
            if (s == null) LoadShade(uc, call);   // arrives a moment late: Strike waits for it
            if (s == null) { ShadeLater(uc, foes[i], i); continue; }
            s.Strike(uc, foes[i], i * 0.06f); used++;
        }
        CLog(foes.Count == 1
            ? "A " + call.name + " steps out of the dark beside " + CN(foes[0]) + ", strikes once and is gone."
            : call.name + " step out of the dark beside " + foes.Count + " foes, strike once each and are gone.", uc);
        TestSeen("th_shades");
        if (shadeLogs++ < 6) Log("Dreaded Thirteenth: " + foes.Count + " shade(s) sent" + (early ? " (timed to the release)" : "") + ", " + used + " ready, " + shadePool.Count + " in the pool");
    }

    // the pool was short: the shade loading for this foe strikes as soon as it is ready
    static readonly List<KeyValuePair<UnitController, UnitController>> shadeQueue = new List<KeyValuePair<UnitController, UnitController>>();
    static void ShadeLater(UnitController caster, UnitController foe, int i) { shadeQueue.Add(new KeyValuePair<UnitController, UnitController>(caster, foe)); }
    static void ShadeReady(ThirteenShade s)
    {
        if (shadeQueue.Count == 0) return;
        KeyValuePair<UnitController, UnitController> kv = shadeQueue[0]; shadeQueue.RemoveAt(0);
        if (kv.Value != null) s.Strike(kv.Key, kv.Value, 0f);
    }


    static AnimationClip ShadeClip(Animator an)
    {
        if (an == null || an.runtimeAnimatorController == null) return null;
        string[] names = { "ska_hb_cqc_right_complete_01", "ska_hb_cqc_right_complete_02", "ska_2h_cqc_right_complete_01" };
        foreach (string n in names) foreach (AnimationClip c in an.runtimeAnimatorController.animationClips) if (c != null && c.name == n) return c;
        foreach (AnimationClip c in an.runtimeAnimatorController.animationClips) if (c != null && c.name.Contains("_hb_") && c.name.Contains("cqc_right_complete")) return c;
        foreach (AnimationClip c in an.runtimeAnimatorController.animationClips) if (c != null && c.name.Contains("cqc_right_complete") && !c.name.Contains("fail")) return c;
        return null;
    }

    // v332: the shades are ghosts of the Council's guard: pale, see-through, a cold green sheen, no shadow
    static Shader ghostShader; static bool ghostLooked;
    static void Ghostly(GameObject go)
    {
        if (!ghostLooked)
        {
            ghostLooked = true;
            foreach (string n in new[] { "Mordheim/Bumped Diffuse Specular Transparent No Cull IBL", "Legacy Shaders/Transparent/Diffuse", "Transparent/Diffuse", "Particles/Additive" })
            { ghostShader = Shader.Find(n); if (ghostShader != null) { Log("Dreaded Thirteenth: ghost shader " + n); break; } }
        }
        int n2 = 0;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            Material[] ms = r.materials;
            for (int i = 0; i < ms.Length; i++)
            {
                Material m = ms[i]; if (m == null) continue;
                Color tint = new Color(0.55f, 0.78f, 0.62f, 1f);   // v337b: own shader kept, pale grave-green tint (alpha untouched at 1)
                if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
                if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.25f, 0.45f, 0.3f, 0.5f));
                if (m.HasProperty("_GlowColor")) m.SetColor("_GlowColor", new Color(0.3f, 1f, 0.45f, 1f));
                n2++;
            }
            r.materials = ms;
        }
        if (shadeLogs++ < 12) Log("Dreaded Thirteenth: shade made ghostly (" + n2 + " material(s))");
        TestSeen("th_ghosts");
    }

    public static void GhostlyHook(GameObject go) { try { Ghostly(go); } catch (Exception e) { Log("Dreaded Thirteenth: ghost look failed: " + e.Message); } }
    // v371 sensor: how far each blade lands from the damage (the release, when the game applies the spell's damage)
    static float shadeRelAt = -100f; static readonly List<float> shadeHitAt = new List<float>();
    static void ShadeTimingRelease()
    {
        shadeRelAt = Time.time;
        foreach (float h in shadeHitAt) ShadeTimingLog(h - shadeRelAt);
        shadeHitAt.Clear();
    }
    static void ShadeTimingHit()
    {
        if (Time.time - shadeRelAt < 6f) ShadeTimingLog(Time.time - shadeRelAt);
        else { shadeHitAt.RemoveAll(h => Time.time - h > 6f); shadeHitAt.Add(Time.time); }
    }
    static void ShadeTimingLog(float d)
    {
        Log("Dreaded Thirteenth timing: a blade met its foe " + Mathf.Abs(d).ToString("0.00") + " s " + (d < 0f ? "BEFORE" : "after") + " the damage");
        TestSeen("thirteen_timing");
    }
    public static void ShadeError(Exception e) { shadesFailed = true; Debug.LogError("[Personae] thirteenth shades off: " + e); }
    public static void ShadeLog(string s) { if (shadeLogs++ < 12) Log(s); }
    public static void ShadeReadyHook(ThirteenShade s) { try { ShadeReady(s); } catch (Exception e) { ShadeError(e); } }
    public static AnimationClip ShadeClipHook(Animator an) { return ShadeClip(an); }
    public static Transform ShadeHitHook(UnitController foe, Vector3 from) { return ShadeHit(foe, from); }
    public static void ShadeFx(string n, Vector3 p) { Fx(n, p); }
    // v369: the halberd lands: a burst and blood on the foe, a heavy chop, and the foe jolts back (the game's damage
    // number is the spell's own; this is so the blow reads)
    static AudioClip shadeChopClip;
    public static Transform ShadeHit(UnitController foe, Vector3 from)
    {
        Transform sp = null;
        try
        {
            Vector3 chest = foe.transform.position + Vector3.up * 1.1f + (from - foe.transform.position).normalized * 0.2f;
            Fx("fx_skill_ripping_claws_large_hit_01", chest);
            Fx("fx_skill_warped_blood_large_01", chest);
            if (shadeChopClip == null) shadeChopClip = MakeThunk();
            NurglePlay(shadeChopClip, chest, foe, 1f, 0.8f);
            if (squelchClip == null) squelchClip = MakeSquelch();
            NurglePlay(squelchClip, chest, foe, 0.6f, 1.05f);
            sp = FindDeep(foe.transform, "rig_spine2") ?? FindDeep(foe.transform, "rig_spine1");
            Log("Dreaded Thirteenth: a halberd lands on " + foe.unit.Name);
            ShadeTimingHit();
            TestSeen("thirteen_hit");
        }
        catch (Exception e) { Log("Dreaded Thirteenth hit: " + e.Message); }
        return sp;
    }

}

public class ThirteenShade : MonoBehaviour
{
    public UnitMenuController umc; public bool loaded, busy; public DramatisPersonae.ShadeCall call;
    UnitController foe; float t0 = -1f, delay; AnimationClip clip; Animator an; bool shown, gone, readySent, hit; Transform foeSp; float hitT = -1f; Vector3 hitAxis; bool useAnim, swingOn; int stateHash;
    const float APPEAR = DramatisPersonae.SHADE_APPEAR_PUB, LINGER = 0.15f, FADE = 1.2f;
    const float HIT_AT = DramatisPersonae.SHADE_HIT_AT_PUB;   // where in the halberd's swing the blade meets the foe

    // the foe jolts back from the blow and recovers (on top of whatever the game plays for him)
    void LateUpdate()
    {
        if (foeSp == null || hitT < 0f) return;
        float u = Time.time - hitT; if (u > 0.6f) { foeSp = null; return; }
        float a = 16f * Mathf.Exp(-u * 7f) * Mathf.Clamp01(u / 0.04f);
        foeSp.rotation = Quaternion.AngleAxis(a, hitAxis) * foeSp.rotation;
    }

    public void Strike(UnitController caster, UnitController target, float wait)
    {
        busy = true; foe = target; delay = wait; t0 = -1f; shown = gone = hit = useAnim = swingOn = false; hitT = -1f; foeSp = null;
        if (loaded) Begin();
    }

    void Begin()
    {
        t0 = Time.time + delay;
        an = GetComponent<Animator>();
        clip = DramatisPersonae.ShadeClipHook(an);
        if (clip != null) DramatisPersonae.shadeClipLen = clip.length;
        if (clip == null) DramatisPersonae.ShadeLog("Dreaded Thirteenth: no halberd strike found on the shade, it stands its ground instead");
    }

    void Update()
    {
        try
        {
            if (!loaded) return;
            if (!busy) { if (!readySent) { readySent = true; DramatisPersonae.ShadeReadyHook(this); } return; }
            if (t0 < 0f) Begin();
            float t = Time.time - t0;
            if (t < 0f) return;
            if (!shown)
            {
                shown = true;
                if (foe == null) { Retire(); return; }
                Vector3 fp = foe.transform.position;
                Vector3 dir = Quaternion.Euler(0f, UnityEngine.Random.Range(-70f, 70f), 0f) * -foe.transform.forward; dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
                dir.Normalize();
                transform.position = fp + dir * 1.05f;
                transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
                DramatisPersonae.GhostlyHook(gameObject);   // v337: made ghostly when it shows (its parts are not loaded yet when it is made)
                if (umc != null && umc.dissolver != null) { umc.dissolver.Hide(true, true); umc.dissolver.Hide(false, false); }
                DramatisPersonae.ShadeFx("fx_spell_enshrouding_mist_charge_01", transform.position + Vector3.up * 0.5f);
                // v370: the shade's rig is optimized (no bone transforms), so sampling the clip moved nothing: the swing
                // now plays through its own animator, the clip laid over the state it stands in
                if (clip != null && an != null)
                {
                    try
                    {
                        AnimatorClipInfo[] ci = an.GetCurrentAnimatorClipInfo(0);
                        AnimationClip idle = ci != null && ci.Length > 0 ? ci[0].clip : null;
                        if (idle != null)
                        {
                            stateHash = an.GetCurrentAnimatorStateInfo(0).fullPathHash;
                            AnimatorOverrideController aoc = new AnimatorOverrideController();
                            aoc.runtimeAnimatorController = an.runtimeAnimatorController;
                            aoc[idle.name] = clip;
                            an.runtimeAnimatorController = aoc; an.speed = 0f; useAnim = true;
                            DramatisPersonae.ShadeLog("Dreaded Thirteenth: the shade swings through its animator (" + clip.name + " over " + idle.name + ")");
                        }
                    }
                    catch (Exception e) { DramatisPersonae.ShadeLog("Dreaded Thirteenth: animator swing failed, sampling instead: " + e.Message); }
                    if (!useAnim) an.enabled = false;
                }
            }
            float len = clip != null ? clip.length : 1f;
            float k = !gone ? Mathf.Clamp01(t / APPEAR) : 1f - Mathf.Clamp01((t - (APPEAR + len + LINGER)) / FADE);
            // v337b: no alpha fade (the game's shaders read low alpha as unseen): the dissolver fades it
            if (useAnim)
            {
                if (!swingOn && t >= APPEAR) { swingOn = true; an.speed = 1f; an.Play(stateHash, 0, 0f); }
                if (swingOn && t >= APPEAR + len * 0.98f) an.speed = 0f;   // hold the follow-through, no second swing
            }
            else if (clip != null && t >= APPEAR && t <= APPEAR + len) clip.SampleAnimation(gameObject, Mathf.Min(t - APPEAR, len));
            if (!hit && t >= APPEAR + len * HIT_AT)
            {
                hit = true; hitT = Time.time;
                if (foe != null) { foeSp = DramatisPersonae.ShadeHitHook(foe, transform.position); hitAxis = Vector3.Cross(Vector3.up, foe.transform.position - transform.position).normalized; }
            }
            if (!gone && t >= APPEAR + len + LINGER)
            {
                gone = true;
                if (umc != null && umc.dissolver != null) umc.dissolver.Hide(true, false);
                DramatisPersonae.ShadeFx("fx_spell_enshrouding_mist_charge_01", transform.position + Vector3.up * 0.5f);
            }
            if (gone && t >= APPEAR + len + LINGER + FADE) Retire();
        }
        catch (Exception e) { DramatisPersonae.ShadeError(e); Retire(); }
    }

    // v332: the ghost fades in out of the mist and back into it
    List<Material> mats; float lastK = -1f;
    void GhostAlpha(float k)
    {
        if (Mathf.Abs(k - lastK) < 0.01f) return; lastK = k;
        if (mats == null) { mats = new List<Material>(); foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) foreach (Material m in r.materials) if (m != null && m.HasProperty("_Color")) mats.Add(m); }
        foreach (Material m in mats) { if (m == null) continue; Color c = m.GetColor("_Color"); c.a = 0.38f * k; m.SetColor("_Color", c); }
    }

    void Retire() { busy = false; Destroy(gameObject); }
}
