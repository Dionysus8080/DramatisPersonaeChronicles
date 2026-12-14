// v251: SPELL_VOICES, a shared registry that gives any caster's spells their own sound and a little extra light,
// layered over the game's own spell effects. Keyed by base skill id, so it works for any Persona of any volume.
// Each row: an extra cast fx, a procedural bed (crackle, chitter, thunder or toll), the game's own sounds for the cast
// and for the landing, and an extra landing fx. Missing bundle sounds are skipped and named once in the log.
// Skrolk keeps his own Nurgle voice (NurgleFx.cs). DramatisPersonae/<volume>/disable_spell_voices.txt turns this off.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    public enum VoiceBed { None, Crackle, Chitter, Thunder, Toll }
    public class SpellVoiceDef { public string vol = VOL1; public int id; public string castFx; public VoiceBed castBed; public string[] cast; public string landFx; public VoiceBed landBed; public string[] land; }

    // Vol. 1: Grey Seer Thanquol speaks in warp lightning, warpfire and the chittering of the Horned Rat's children
    public static readonly List<SpellVoiceDef> SPELL_VOICES = new List<SpellVoiceDef> {
        new SpellVoiceDef { id = 1703, castFx = "fx_spell_warp_overcharge_effect_01", castBed = VoiceBed.Crackle, cast = new[] { "sfx_spell_fireball_charge_01" },
                            landBed = VoiceBed.Crackle, land = new[] { "sfx_spell_fireball_impact_01" } },                                  // Scorch: warpfire
        new SpellVoiceDef { id = 1704, castFx = "fx_spell_warp_overcharge_effect_01", castBed = VoiceBed.Crackle, cast = new[] { "sfx_spell_burning_blood_charge_01" },
                            land = new[] { "sfx_spell_burning_blood_impact_01" } },                                                          // Flensing Ruin
        new SpellVoiceDef { id = 1705, castFx = "fx_spell_warp_accretion_charge_01", castBed = VoiceBed.Crackle, cast = new[] { "sfx_spell_ice_storm_charge_01" },
                            landBed = VoiceBed.Thunder, land = new[] { "sfx_spell_ice_storm_impact_01" } },                                  // Howling Warpgale
        new SpellVoiceDef { id = 1706, castFx = "fx_spell_gaze_of_the_horned_rat_effect_01", castBed = VoiceBed.Chitter, cast = new[] { "sfx_spell_warp_accretion_charge_01" },
                            landFx = "fx_skill_warp_wave_01", landBed = VoiceBed.Chitter, land = new[] { "sfx_skill_warp_wave_01" } },        // the Plague burst
        new SpellVoiceDef { id = 1707, castFx = "fx_spell_warp_overcharge_effect_01", castBed = VoiceBed.Toll, cast = new[] { "sfx_spell_warp_overcharge_charge_01" },
                            landBed = VoiceBed.Thunder, land = new[] { "sfx_spell_warp_overcharge_impact_01" } },                            // Crack's Call
        new SpellVoiceDef { id = 1708, castFx = "fx_spell_gaze_of_the_horned_rat_effect_02", castBed = VoiceBed.Toll, cast = new[] { "sfx_spell_of_doom_charge_01" },
                            landBed = VoiceBed.Thunder, land = new[] { "sfx_spell_of_doom_impact_01" } },                                    // the Dreaded Thirteenth
        new SpellVoiceDef { id = 1709, castBed = VoiceBed.Crackle, landBed = VoiceBed.Crackle },                                             // Skitterleap
        new SpellVoiceDef { id = 1744, castFx = "fx_spell_warp_accretion_charge_02", castBed = VoiceBed.Crackle, cast = new[] { "sfx_spell_warp_lightning_launch_01" },
                            landBed = VoiceBed.Thunder, land = new[] { "sfx_spell_warp_lightning_hit_01" } },                                // Warp Lightning Storm
        new SpellVoiceDef { id = 1745, castBed = VoiceBed.Toll, cast = new[] { "sfx_spell_wither_charge_01" }, land = new[] { "sfx_spell_wither_hit_01" } },   // Soulwither
        new SpellVoiceDef { id = 1747, castBed = VoiceBed.Chitter, cast = new[] { "sfx_spell_musk_of_courage_charge_01" } },                // Musk of the Grey Seer
        new SpellVoiceDef { id = 1749, castBed = VoiceBed.Toll, cast = new[] { "sfx_spell_sorcerers_curse_charge_01" }, land = new[] { "sfx_spell_sorcerers_curse_hit_01" } },   // Malediction
        new SpellVoiceDef { id = 1751, castBed = VoiceBed.Chitter, cast = new[] { "sfx_spell_gaze_of_the_horned_rat_charge_01" },
                            landBed = VoiceBed.Crackle, land = new[] { "sfx_spell_gaze_of_the_horned_rat_hit_01" } },                        // Eye of the Horned Rat
        new SpellVoiceDef { id = 1754, castBed = VoiceBed.Chitter, cast = new[] { "sfx_spell_bless_with_filth_launch_01" } },               // Warpfilth Anointing
        new SpellVoiceDef { id = 1757, castBed = VoiceBed.Chitter, cast = new[] { "sfx_spell_enshrouding_mist_charge_01" } },               // Shroud of the Horned Rat
        new SpellVoiceDef { id = 1760, castFx = "fx_wyrdstone_effect_launch_01", castBed = VoiceBed.Crackle, cast = new[] { "sfx_spell_warp_lightning_launch_01" },
                            landFx = "fx_wyrdstone_acid_effect_launch_01", landBed = VoiceBed.Crackle, land = new[] { "sfx_skill_warp_globe_impact_01" } },   // Warpstone Dust Cloud
    };

    static SpellVoiceDef SpellVoiceFor(int skillId)
    {
        int b = B(skillId);
        foreach (SpellVoiceDef v in SPELL_VOICES) if (v.id == b) return v;
        return null;
    }
    static bool SpellVoicesOn(SpellVoiceDef v)
    {
        return !VolMode(v.vol, "disable_spell_voices.txt");
    }

    // from OnActivate
    static void SpellVoiceCast(ActionStatus action, UnitController owner)
    {
        if (action == null || owner == null || action.skillData == null) return;
        SpellVoiceDef v = SpellVoiceFor((int)action.skillData.Id);
        if (v == null || !SpellVoicesOn(v)) return;
        Vector3 p = owner.transform.position;
        if (!string.IsNullOrEmpty(v.castFx)) Fx(v.castFx, p + Vector3.up * 0.9f);
        PlayBed(v.castBed, p + Vector3.up, owner, 0.55f);
        if (v.cast != null) for (int i = 0; i < v.cast.Length; i++) NurgleBundlePlay(v.cast[i], p + Vector3.up, owner, 0.8f, UnityEngine.Random.Range(0.94f, 1.04f), 0.15f + i * 0.25f);
    }

    // from SpellCurse.Enter: the spell has resolved
    static void SpellVoiceLands(UnitController uc)
    {
        if (uc == null || !uc.currentSpellSuccess) return;
        SpellVoiceDef v = SpellVoiceFor((int)uc.currentSpellId);
        if (v == null || !SpellVoicesOn(v)) return;
        Vector3 at = uc.currentSpellTargetPosition != Vector3.zero ? uc.currentSpellTargetPosition : uc.transform.position;
        try { if (uc.defenders != null && uc.defenders.Count > 0 && uc.defenders[0] != null && uc.defenders[0] != uc) at = uc.defenders[0].transform.position; } catch { }
        if (!string.IsNullOrEmpty(v.landFx)) Fx(v.landFx, at + Vector3.up * 0.4f);
        PlayBed(v.landBed, at + Vector3.up, uc, 0.75f);
        if (v.land != null) for (int i = 0; i < v.land.Length; i++) NurgleBundlePlay(v.land[i], at + Vector3.up, uc, 0.85f, UnityEngine.Random.Range(0.94f, 1.05f), i * 0.15f);
    }

    static AudioClip vCrackleClip, chitterClip, vThunderClip, tollClip;
    static void PlayBed(VoiceBed bed, Vector3 at, UnitController near, float vol)
    {
        AudioClip c = null;
        switch (bed)
        {
            case VoiceBed.Crackle: c = vCrackleClip ?? (vCrackleClip = MakeWarpCrackle()); break;
            case VoiceBed.Chitter: c = chitterClip ?? (chitterClip = MakeChitter()); break;
            case VoiceBed.Thunder: c = vThunderClip ?? (vThunderClip = MakeWarpThunder()); break;
            case VoiceBed.Toll: c = tollClip ?? (tollClip = MakeToll()); break;
        }
        if (bed == VoiceBed.Toll) vol = Mathf.Max(vol, 1f);   // v273: the bell carries over the battle
        if (c != null) NurglePlay(c, at, near, vol, UnityEngine.Random.Range(0.93f, 1.07f));
    }

    // warp crackle: a hum of raw warp power, broken by snapping sparks
    static AudioClip MakeWarpCrackle()
    {
        const int SR = 44100; float dur = 1.4f; int n = (int)(SR * dur);
        float[] d = new float[n]; System.Random r = new System.Random(251);
        double ph = 0, hp = 0, last = 0;
        var st = new List<float>();
        for (int i = 0; i < 70; i++) st.Add((float)r.NextDouble() * (dur - 0.05f));
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            ph += 2 * Math.PI * (98f + 6f * (float)Math.Sin(t * 31f)) / SR;
            float hum = (float)(Math.Sin(ph) + 0.6 * Math.Sin(3 * ph) + 0.35 * Math.Sin(5 * ph)) * 0.18f;
            double w = r.NextDouble() * 2 - 1; hp = w - last; last = w;   // bright, crisp noise
            float sp = 0f;
            foreach (float s0 in st) { float u = t - s0; if (u >= 0f && u < 0.012f) sp += (float)hp * Mathf.Exp(-u / 0.003f) * 1.6f; }
            float env = Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((dur - t) / 0.5f);
            d[i] = (float)Math.Tanh((hum + sp) * 1.8f * env) * 0.8f;
        }
        AudioClip c = AudioClip.Create("persona_warp_crackle", n, 1, SR, false); c.SetData(d, 0); return c;
    }

    // a swarm of chittering, squealing rats
    static AudioClip MakeChitter()
    {
        const int SR = 44100; float dur = 1.6f; int n = (int)(SR * dur);
        float[] d = new float[n]; System.Random r = new System.Random(1251);
        int N = 55; float[] t0 = new float[N], f0 = new float[N], len = new float[N], sw = new float[N], am = new float[N];
        for (int k = 0; k < N; k++) { t0[k] = (float)r.NextDouble() * (dur - 0.15f); f0[k] = 2200f + (float)r.NextDouble() * 2600f; len[k] = 0.025f + (float)r.NextDouble() * 0.07f; sw[k] = ((float)r.NextDouble() - 0.35f) * 2.5f; am[k] = 0.4f + (float)r.NextDouble() * 0.6f; }
        double lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR, x = 0f;
            for (int k = 0; k < N; k++)
            {
                float u = t - t0[k]; if (u < 0f || u > len[k]) continue;
                float f = f0[k] * (1f + sw[k] * u / len[k] * 0.3f);
                float trem = 0.5f + 0.5f * (float)Math.Sin(2 * Math.PI * 38f * u);
                x += (float)Math.Sin(2 * Math.PI * f * u) * (float)Math.Sin(Math.PI * u / len[k]) * trem * am[k];
            }
            double w = r.NextDouble() * 2 - 1; lp += (w - lp) * 0.05;   // claws scrabbling on stone
            x += (float)lp * 0.35f;
            float env = Mathf.Clamp01(t / 0.1f) * Mathf.Clamp01((dur - t) / 0.4f);
            d[i] = (float)Math.Tanh(x * 0.9f * env) * 0.75f;
        }
        AudioClip c = AudioClip.Create("persona_rat_chitter", n, 1, SR, false); c.SetData(d, 0); return c;
    }

    // a hard crack of warp thunder rolling away
    static AudioClip MakeWarpThunder()
    {
        const int SR = 44100; float dur = 2.2f; int n = (int)(SR * dur);
        float[] d = new float[n]; System.Random r = new System.Random(2251);
        double lp = 0, lp2 = 0, hp = 0, last = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            double w = r.NextDouble() * 2 - 1; hp = w - last; last = w;
            lp += (w - lp) * 0.02; lp2 += (lp - lp2) * 0.03;
            float crack = (float)hp * Mathf.Exp(-t / 0.05f) * 1.4f;
            float roll = (float)lp2 * 26f * Mathf.Exp(-t / 0.7f) * (0.7f + 0.3f * (float)Math.Sin(t * 9f + Math.Sin(t * 3.1f) * 2));
            d[i] = (float)Math.Tanh((crack + roll) * 1.3f) * 0.9f;
        }
        for (int i = n - 4410; i < n; i++) d[i] *= (float)(n - i) / 4410f;
        AudioClip c = AudioClip.Create("persona_warp_thunder", n, 1, SR, false); c.SetData(d, 0); return c;
    }

    // the Bell: one deep, cracked toll, as in the Temple of the Horned Rat.
    // v273: brighter and louder (it was too low, 92 Hz, to stand out over battle sound): 123 Hz with stronger
    // upper partials, a metal strike on the attack and a longer ring.
    static AudioClip MakeToll()
    {
        const int SR = 44100; float dur = 4.5f; int n = (int)(SR * dur);
        float[] d = new float[n];
        float[] ratio = { 0.5f, 1f, 1.19f, 1.5f, 2f, 2.51f, 2.66f, 3.01f, 4.1f, 5.4f }, amp = { 0.55f, 1f, 0.7f, 0.55f, 0.6f, 0.4f, 0.35f, 0.3f, 0.2f, 0.12f }, dec = { 3.2f, 2.4f, 1.7f, 1.4f, 1.1f, 0.8f, 0.7f, 0.55f, 0.35f, 0.25f };
        const float F = 123f;
        System.Random rnd = new System.Random(7);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR, x = 0f;
            for (int k = 0; k < ratio.Length; k++) x += (float)Math.Sin(2 * Math.PI * F * ratio[k] * t * (1f + 0.002f * k)) * amp[k] * Mathf.Exp(-t / dec[k]);
            x *= 1f + 0.25f * (float)Math.Sin(2 * Math.PI * 1.7f * t);   // the crack in the bell beats
            x += ((float)rnd.NextDouble() * 2f - 1f) * 0.9f * Mathf.Exp(-t / 0.012f);   // the hammer on the metal
            d[i] = (float)Math.Tanh(x * 0.8f * Mathf.Clamp01(t / 0.003f)) * 0.95f;
        }
        for (int i = n - 4410; i < n; i++) d[i] *= (float)(n - i) / 4410f;
        AudioClip c = AudioClip.Create("persona_bell_toll", n, 1, SR, false); c.SetData(d, 0); return c;
    }
}
