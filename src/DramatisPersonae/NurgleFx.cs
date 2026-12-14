// v124: Skrolk's Lore of Nurgle looks and sounds like Nurgle.
//  - when he starts a Nurgle spell: a swarm of fat flies drones up around him and his guts bubble (procedural sound),
//    and the game's own stench and disease-carrier effects rise off him
//  - when the spell lands: a wet, bursting squelch where it strikes, with rot and death-stench clouds
//  - the game's sound bundle is searched once for its own plague, fly and daemon sounds; any found are layered in
//    and their names logged
// snikch/disable_nurgle_fx.txt turns it off.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    static AudioClip fliesClip, squelchClip; static List<string> nurgleBundleSounds; static bool nurgleScanDone;
    static bool NurgleFxOn() { return !System.IO.File.Exists(PersonaDir + "disable_nurgle_fx.txt"); }
    static bool IsNurgleSpell(UnitController uc, int skillId)
    {
        return uc != null && uc.unit != null && IsNurgleLore(skillId);   // v245: any caster of the Lore of Nurgle
    }

    // v131: every spell its own voice. Each row: base skill id, cast aura fx, cast sounds, landing fx, landing sounds
    // (sound names in the game's own bundle, assets/sounds/runtime/<name>.ogg). The procedural fly drone is now only a
    // quiet bed under the cast, and the squelch only where flesh bursts.
    class NurgleVoice { public int id; public string castFx, castFx2, landFx2; public string[] cast; public string landFx; public string[] land; public bool flies, squelch; }
    static readonly NurgleVoice[] NURGLE_VOICES = {
        new NurgleVoice { id = 1717, castFx2 = "fx_spell_idol_of_pestilence_charge_01", landFx2 = "fx_skill_death_stench_effect_01", castFx = "fx_skill_disease_carrier_effect_normal_01", cast = new[] { "sfx_spell_poisonous_mist_charge_01", "sfx_skill_death_stench_launch_01" },
                          landFx = "fx_gameplay_poison_effect_01", land = new[] { "sfx_spell_poisonous_mist_impact_01", "sfx_trap_poison_spray_damage_01" }, flies = true },
        new NurgleVoice { id = 1718, castFx2 = "fx_spell_rotten_touch_charge_02", landFx2 = "fx_spell_touch_of_decay_effect_medium_01", castFx = "fx_skill_disease_carrier_effect_normal_02", cast = new[] { "plaguebearer_monster_charge_01", "sfx_spell_rotten_touch_charge_01" },
                          landFx = "fx_spell_rotten_touch_impact_02", land = new[] { "sfx_spell_rotten_touch_impact_01", "plaguebearer_monster_attack_heavy_02" }, squelch = true },
        new NurgleVoice { id = 1727, castFx2 = "fx_spell_stream_of_corruption_charge_01", landFx2 = "fx_spell_stream_of_corruption_impact_01", castFx = "fx_skill_disease_carrier_effect_normal_03", cast = new[] { "plaguebearer_monster_attack_heavy_01", "sfx_spell_stream_of_corruption_fly_01" },
                          landFx = "fx_skill_corrosive_acid_hit_medium_01", land = new[] { "sfx_skill_poison_globe_impact_01", "sfx_trap_poison_debuff_01" } },
        new NurgleVoice { id = 1728, castFx2 = "fx_spell_idol_of_pestilence_charge_01", landFx2 = "fx_spell_idol_of_pestilence_launch_01", castFx = "fx_spell_stench_of_nurgle_charge_01", cast = new[] { "sfx_spell_stench_of_nurgle_charge_01", "plaguebearer_monster_charge_02" },
                          landFx = "fx_skill_death_stench_effect_medium_01", land = new[] { "sfx_skill_death_stench_effect_medium_01", "sfx_trap_poison_debuff_07" }, flies = true },
        new NurgleVoice { id = 1729, castFx2 = "fx_spell_rotten_touch_charge_01", landFx2 = "fx_spell_idol_of_pestilence_launch_01", castFx = "fx_skill_disease_carrier_effect_normal_02", cast = new[] { "sfx_skill_disease_carrier_effect_normal_02", "plaguebearer_monster_dodge_02" },
                          landFx = "fx_spell_corpse_flesh_impact_01@green", land = new[] { "sfx_trap_poison_buff_01" }, squelch = true },
        new NurgleVoice { id = 1730, castFx2 = "fx_spell_veil_of_corruption_charge_01@green", landFx2 = "fx_spell_veil_of_corruption_effect_02@green", castFx = "fx_skill_disease_carrier_effect_normal_03", cast = new[] { "sfx_spell_rotten_touch_launch_01", "plaguebearer_monster_hurt_heavy_02" },
                          landFx = "fx_skill_disease_carrier_effect_normal_01", land = new[] { "sfx_trap_poison_debuff_04", "sfx_skill_disease_carrier_effect_normal_03" }, flies = true },
    };
    static NurgleVoice VoiceFor(int skillId) { int b = B(skillId); foreach (NurgleVoice v in NURGLE_VOICES) if (v.id == b) return v; return null; }

    // from OnActivate (ActionStatus.Activate start)
    static void NurgleCastStart(ActionStatus action, UnitController owner)
    {
        if (action == null || owner == null || action.skillData == null || !NurgleFxOn()) return;
        if (!IsNurgleSpell(owner, (int)action.skillData.Id)) return;
        NurgleVoice v = VoiceFor((int)action.skillData.Id);
        Vector3 p = owner.transform.position;
        Fx(v != null ? v.castFx : "fx_skill_disease_carrier_effect_normal_01", p + Vector3.up * 0.9f);
        if (v != null && !string.IsNullOrEmpty(v.castFx2)) Fx(v.castFx2, p + Vector3.up * 0.2f);   // v251: a cast you can see across the board
        // v251: the flies are always with him; the big spells bring the whole swarm
        if (fliesClip == null) fliesClip = MakeFlies();
        NurglePlay(fliesClip, p + Vector3.up * 1.0f, owner, v == null || v.flies ? 0.7f : 0.35f, UnityEngine.Random.Range(0.94f, 1.06f));
        if (v != null) for (int i = 0; i < v.cast.Length; i++) NurgleBundlePlay(v.cast[i], p + Vector3.up, owner, i == 0 ? 0.85f : 0.6f, UnityEngine.Random.Range(0.92f, 1.04f), i * 0.25f);
    }

    // from SkrolkSpellCurse (SpellCurse.Enter start): the spell has resolved
    static void NurgleSpellLands(UnitController uc)
    {
        if (uc == null || !uc.currentSpellSuccess || !NurgleFxOn() || !IsNurgleSpell(uc, (int)uc.currentSpellId)) return;
        NurgleVoice v = VoiceFor((int)uc.currentSpellId);
        var spots = new List<Vector3>();
        if (uc.defenders != null) foreach (UnitController d in uc.defenders) if (d != null && d != uc) spots.Add(d.transform.position);
        if (spots.Count == 0) spots.Add(uc.currentSpellTargetPosition != Vector3.zero ? uc.currentSpellTargetPosition : uc.transform.position);
        int n = 0;
        foreach (Vector3 s in spots)
        {
            if (n++ >= 4) break;
            Fx(v != null ? v.landFx : "fx_skill_death_stench_effect_medium_01", s + Vector3.up * 0.6f);
            if (v != null && !string.IsNullOrEmpty(v.landFx2)) Fx(v.landFx2, s + Vector3.up * 0.2f);   // v251
            if (v == null || v.squelch) { if (squelchClip == null) squelchClip = MakeSquelch(); NurglePlay(squelchClip, s + Vector3.up * 0.8f, uc, 0.8f, UnityEngine.Random.Range(0.9f, 1.08f)); }
        }
        if (v != null) for (int i = 0; i < v.land.Length; i++) NurgleBundlePlay(v.land[i], spots[0] + Vector3.up, uc, i == 0 ? 0.9f : 0.6f, UnityEngine.Random.Range(0.92f, 1.05f), i * 0.15f);
    }

    static Dictionary<string, AudioClip> nurgleClips = new Dictionary<string, AudioClip>();
    static void NurgleBundlePlay(string name, Vector3 at, UnitController near, float vol, float pitch, float delay)
    {
        try
        {
            AudioClip c;
            if (!nurgleClips.TryGetValue(name, out c))
            {
                AssetBundleCreateRequest r;
                if (PandoraSingleton<AssetBundleLoader>.Instance.assetBundles.TryGetValue(AssetBundleId.SOUNDS.ToLowerString(), out r) && r != null && r.isDone && r.assetBundle != null)
                    c = r.assetBundle.LoadAsset<AudioClip>("assets/sounds/runtime/" + name + ".ogg");
                nurgleClips[name] = c;
                if (c == null) Log("spell sound " + name + ": not in the game's bundle");
            }
            if (c == null) return;
            if (delay <= 0f) NurglePlay(c, at, near, vol, pitch);
            else if (near != null) near.StartCoroutine(NurgleLater(c, at, near, vol, pitch, delay));
        }
        catch (Exception e) { Log("nurgle sound " + name + ": " + e.Message); }
    }
    static System.Collections.IEnumerator NurgleLater(AudioClip c, Vector3 at, UnitController near, float vol, float pitch, float delay)
    {
        yield return new WaitForSeconds(delay);
        NurglePlay(c, at, near, vol, pitch);
    }

    static void NurglePlay(AudioClip clip, Vector3 at, UnitController near, float vol, float pitch)
    {
        GameObject go = new GameObject("skrolk_nurgle_sound"); go.transform.position = at;
        AudioSource s = go.AddComponent<AudioSource>();
        s.clip = clip; s.volume = vol; s.pitch = pitch;
        try { if (near != null && near.audioSource != null) s.outputAudioMixerGroup = near.audioSource.outputAudioMixerGroup; } catch { }
        s.spatialBlend = 0.8f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 4f; s.maxDistance = 45f; s.dopplerLevel = 0f; s.priority = 60;
        s.Play();
        UnityEngine.Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
    }

    // the game's own plague / fly / daemon sounds, if its sound bundle has any (0 = for the cast, 1 = for the hit)
    static void NurgleBundleLayer(Vector3 at, UnitController near, int kind)
    {
        try
        {
            if (!nurgleScanDone)
            {
                nurgleScanDone = true; nurgleBundleSounds = new List<string>();
                AssetBundleLoader l = PandoraSingleton<AssetBundleLoader>.Instance;
                AssetBundleCreateRequest req;
                if (l.assetBundles != null && l.assetBundles.TryGetValue(AssetBundleId.SOUNDS.ToLowerString(), out req) && req != null && req.isDone && req.assetBundle != null)
                {
                    string[] all = req.assetBundle.GetAllAssetNames();
                    string[] keys = { "plaguebearer", "nurgle", "plague", "fly", "flies", "buzz", "vomit", "stench", "rot", "disease", "poison", "gas" };
                    foreach (string a in all) foreach (string k in keys) if (System.IO.Path.GetFileName(a).Contains(k)) { nurgleBundleSounds.Add(a); break; }
                    Log("nurgle sounds in the game's bundle (" + all.Length + " sounds): " + (nurgleBundleSounds.Count > 0 ? string.Join(", ", nurgleBundleSounds.ToArray()) : "none"));
                }
                else Log("nurgle sounds: the sound bundle is not loaded, procedural only");
            }
            if (nurgleBundleSounds == null || nurgleBundleSounds.Count == 0) return;
            // prefer the daemon's own voice for the cast, anything wet for the hit
            string pick = null;
            string[] pref = kind == 0 ? new[] { "plaguebearer", "nurgle", "fly", "buzz" } : new[] { "vomit", "plague", "rot", "poison", "nurgle" };
            foreach (string p in pref) { pick = nurgleBundleSounds.Find(x => System.IO.Path.GetFileName(x).Contains(p)); if (pick != null) break; }
            if (pick == null) return;
            AssetBundleCreateRequest r2;
            if (!PandoraSingleton<AssetBundleLoader>.Instance.assetBundles.TryGetValue(AssetBundleId.SOUNDS.ToLowerString(), out r2) || r2.assetBundle == null) return;
            AudioClip c = r2.assetBundle.LoadAsset<AudioClip>(pick);
            if (c != null) NurglePlay(c, at + Vector3.up, near, 0.8f, 0.9f);
        }
        catch (Exception e) { Log("nurgle bundle sound: " + e.Message); }
    }

    // a drone of fat flies swelling up, with slow wet bubbling under it
    static AudioClip MakeFlies()
    {
        const int SR = 44100; float dur = 2.4f; int n = (int)(SR * dur);
        float[] d = new float[n]; System.Random r = new System.Random(124);
        int F = 16; double[] ph = new double[F], vph = new double[F]; float[] f0 = new float[F], vr = new float[F], amp = new float[F], at = new float[F];
        for (int k = 0; k < F; k++) { f0[k] = 150f + (float)r.NextDouble() * 170f; vr[k] = 5f + (float)r.NextDouble() * 9f; amp[k] = 0.5f + (float)r.NextDouble() * 0.5f; at[k] = (float)r.NextDouble() * 0.6f; }
        double lp = 0;
        // bubbles: start time, base frequency
        var bt = new List<float>(); var bf = new List<float>();
        for (int i = 0; i < 26; i++) { bt.Add((float)r.NextDouble() * (dur - 0.2f)); bf.Add(180f + (float)r.NextDouble() * 260f); }
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR, x = 0f;
            for (int k = 0; k < F; k++)
            {
                if (t < at[k]) continue;
                vph[k] += 2 * Math.PI * vr[k] / SR;
                float f = f0[k] * (1f + 0.06f * (float)Math.Sin(vph[k]) + 0.02f * (float)Math.Sin(vph[k] * 2.7));
                ph[k] += 2 * Math.PI * f / SR;
                double s = Math.Sin(ph[k]) + 0.5 * Math.Sin(2 * ph[k]) + 0.33 * Math.Sin(3 * ph[k]) + 0.2 * Math.Sin(5 * ph[k]);   // a rasping wing note
                float wob = 0.6f + 0.4f * (float)Math.Sin(vph[k] * 0.37 + k);
                x += (float)s * amp[k] * wob;
            }
            x /= F;
            lp += (x - lp) * 0.35; x = (float)lp;                                  // take the edge off
            for (int b = 0; b < bt.Count; b++)
            {
                float u = t - bt[b]; if (u < 0f || u > 0.09f) continue;
                float f = bf[b] * (1f + u * 9f);                                        // a bubble rises in pitch as it bursts
                x += (float)Math.Sin(2 * Math.PI * f * u) * Mathf.Exp(-u / 0.025f) * 0.55f;
            }
            float env = Mathf.Clamp01(t / 0.5f) * Mathf.Clamp01((dur - t) / 0.9f);
            d[i] = (float)Math.Tanh(x * 2.2f * env) * 0.85f;
        }
        AudioClip c = AudioClip.Create("skrolk_flies", n, 1, SR, false); c.SetData(d, 0); return c;
    }

    // a ripe, bursting splat: low thump, wet noise, a spray of bubbles
    static AudioClip MakeSquelch()
    {
        const int SR = 44100; float dur = 1.1f; int n = (int)(SR * dur);
        float[] d = new float[n]; System.Random r = new System.Random(4124);
        double lp = 0, lp2 = 0, ph = 0;
        var bt = new List<float>(); var bf = new List<float>();
        for (int i = 0; i < 18; i++) { bt.Add(0.02f + (float)(r.NextDouble() * r.NextDouble()) * 0.8f); bf.Add(220f + (float)r.NextDouble() * 500f); }
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            double w = r.NextDouble() * 2 - 1;
            lp += (w - lp) * 0.09; lp2 += (lp - lp2) * 0.12;                         // wet, muffled noise
            float splat = (float)lp2 * 7f * Mathf.Exp(-t / 0.10f) * Mathf.Clamp01(t / 0.003f);
            float f = 55f + 60f * Mathf.Exp(-t / 0.05f); ph += 2 * Math.PI * f / SR;
            float thump = (float)Math.Sin(ph) * Mathf.Exp(-t / 0.16f) * 0.8f;
            float x = splat + thump;
            for (int b = 0; b < bt.Count; b++)
            {
                float u = t - bt[b]; if (u < 0f || u > 0.07f) continue;
                x += (float)Math.Sin(2 * Math.PI * bf[b] * (1f + u * 12f) * u) * Mathf.Exp(-u / 0.018f) * 0.45f;
            }
            d[i] = (float)Math.Tanh(x * 1.5f) * 0.9f;
        }
        for (int i = n - 2205; i < n; i++) d[i] *= (float)(n - i) / 2205f;
        AudioClip c = AudioClip.Create("skrolk_squelch", n, 1, SR, false); c.SetData(d, 0); return c;
    }
}
