// v119: Gloomsting fires with the Skaven warplock pistol's own report and muzzle flash (borrowed from the game's
// ska_pistol_01 prefab), and that report gets a body; under it go
//  - the same report again, pitched well down through a low-pass (the crack becomes a deep roar), and
//  - a generated sub-bass boom: a thump sweeping 110 -> 38 Hz plus a rumbling tail.
// An Overcharged Round goes off louder and deeper still. kratch/disable_boom.txt turns it all off.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public static partial class DramatisPersonae
{
    class Boom { public Vector3 at; public float t0; public int frame, tries; public bool over, subDone; public AudioMixerGroup grp; public float vol; }
    static readonly List<Boom> booms = new List<Boom>();
    // v225: a real recoil. The shot time is taken from the shot itself; the kick snaps in within a few hundredths of a
    // second and dies away over about half a second (an Overcharged Round kicks half as hard again)
    static readonly Dictionary<int, KeyValuePair<float, bool>> kratchShot = new Dictionary<int, KeyValuePair<float, bool>>();
    static float ShotKick(UnitMenuController k)
    {
        KeyValuePair<float, bool> v;
        if (k == null || !kratchShot.TryGetValue(k.GetInstanceID(), out v)) return 0f;
        float dt = Time.time - v.Key;
        if (dt < 0f || dt > 1.5f) return 0f;
        return Mathf.Exp(-dt * 6.5f) * Mathf.Clamp01(dt * 45f) * (v.Value ? 1.5f : 1f);
    }
    // the free-standing case (no pavise to rest on): the shot rocks his upper body back before the grip lays the gun in his paws
    static void BodyKick(UnitMenuController k)
    {
        float kick = ShotKick(k); if (kick < 0.001f || k.BonesTr == null) return;
        Vector3 rt = k.transform.right; Transform b;
        if (k.BonesTr.TryGetValue(BoneId.RIG_SPINE2, out b)) b.rotation = Quaternion.AngleAxis(-7f * kick, rt) * b.rotation;
        if (k.BonesTr.TryGetValue(BoneId.RIG_SPINE3, out b)) b.rotation = Quaternion.AngleAxis(-6f * kick, rt) * b.rotation;
        if (k.BonesTr.TryGetValue(BoneId.RIG_HEAD, out b)) b.rotation = Quaternion.AngleAxis(-5f * kick, rt) * b.rotation;
    }
    // ...and the muzzle flips up and the gun drives back into his shoulder
    static void GunKickFree(UnitMenuController k)
    {
        float kick = ShotKick(k); if (kick < 0.001f || k.Equipments == null || k.unit == null) return;
        int slot = (int)k.unit.ActiveWeaponSlot; if (slot < 0 || slot >= k.Equipments.Count) return;
        ItemController ic = k.Equipments[slot]; Item w = k.unit.Items[slot];
        if (ic == null || w == null || B((int)w.Id) != KRATCH_JEZZAIL) return;
        Transform gt = ic.transform; Vector3 aim = gt.TransformDirection(Vector3.left).normalized;
        Vector3 rgt = Vector3.Cross(Vector3.up, aim).normalized; if (rgt.sqrMagnitude < 0.01f) return;
        gt.position -= aim * 0.05f * kick;
        gt.rotation = Quaternion.AngleAxis(-11f * kick, rgt) * gt.rotation;
    }
    static AudioClip boomClip, crackleClip, thunderClip;
    static int boomLogs, boomTickFrame = -1;
    static bool boomFailed;
    static readonly HashSet<AudioSource> ourBooms = new HashSet<AudioSource>();

    // hook: end of ItemController.Shoot(shooter, ...)
    public static void KratchShotBoom(ItemController ic, UnitController shooter, List<Vector3> targets, List<bool> noCols, List<Transform> parts)
    {
        if (boomFailed || ic == null || ic.Item == null || shooter == null) return;
        try
        {
            if (B((int)ic.Item.Id) != KRATCH_JEZZAIL) return;
            bool over = shooter.CurrentAction != null && B((int)shooter.CurrentAction.SkillId) == KRATCH_OVERCHARGE_SKILL;
            KratchBolt(ic, shooter, over, targets, noCols, parts);   // v135/v136
            kratchShot[shooter.GetInstanceID()] = new KeyValuePair<float, bool>(Time.time, over);   // v225: the recoil starts with the real shot
            if (HasFile(KratchDir + "disable_boom.txt")) return;
            Vector3 at = GunPoint(ic, new Vector3(0f, 1.70f, JEZ_BZ));
            if (at == Vector3.zero) at = ic.transform.position;
            AudioSource us = shooter.audioSource;
            booms.Add(new Boom { at = at, t0 = Time.time, frame = Time.frameCount, over = over, grp = us != null ? us.outputAudioMixerGroup : null, vol = us != null ? us.volume : 1f });
        }
        catch (Exception e) { boomFailed = true; Debug.LogError("[Personae] gloomsting boom: " + e); }
    }

    // called every frame from the unit update; fires each boom one frame after the shot, once the game's report is playing
    static void BoomTick()
    {
        if (booms.Count == 0 || boomTickFrame == Time.frameCount || boomFailed) return;
        boomTickFrame = Time.frameCount;
        try
        {
            for (int i = booms.Count - 1; i >= 0; i--)
            {
                Boom b = booms[i];
                if (Time.frameCount <= b.frame) continue;
                // v138: the game's report starts with its shot effect, which loads a few frames late: keep looking
                if (Fire(b) > 0 || ++b.tries >= 12) booms.RemoveAt(i);
            }
        }
        catch (Exception e) { boomFailed = true; booms.Clear(); Debug.LogError("[Personae] gloomsting boom: " + e); }
    }

    static int Fire(Boom b)
    {
        // 1. the game's report, found by where it plays, layered an octave-ish lower
        int layered = 0; string names = "";
        foreach (AudioSource a in UnityEngine.Object.FindObjectsOfType<AudioSource>())
        {
            if (a == null || ourBooms.Contains(a) || !a.isPlaying || a.clip == null || a.loop) continue;
            if (a.time > 0.35f || (a.transform.position - b.at).sqrMagnitude > 4f * 4f) continue;
            if (b.grp == null) b.grp = a.outputAudioMixerGroup;
            Layer(b, a.clip, b.over ? 0.52f : 0.62f, b.over ? 700f : 950f, a.volume * 1.0f, a.time);
            Layer(b, a.clip, b.over ? 0.72f : 0.80f, b.over ? 2200f : 3000f, a.volume * 0.8f, a.time);   // v136: a heavier crack on top
            layered++; names += " " + a.clip.name;
            if (layered >= 2) break;
        }
        // v138: none heard (it can be played one-shot, out of sight of this search): take the report straight from the
        // warplock's firing effect, and failing that a heavy blast from the game's sound bank
        if (layered == 0 && b.tries >= 11)
        {
            var clips = new List<AudioClip>();
            if (warplockFx != null) foreach (AudioSource a in warplockFx.GetComponentsInChildren<AudioSource>(true)) if (a != null && a.clip != null && !clips.Contains(a.clip)) clips.Add(a.clip);
            if (clips.Count == 0)
                foreach (string nm in new[] { "sfx_gunshot_01", "sfx_skill_hand_bomb_impact_01", "sfx_gameplay_alembic_explode_01", "sfx_skill_exploding_bag_effect_01" })
                {
                    AudioClip c = BankClip(nm); if (c != null) { clips.Add(c); break; }
                }
            foreach (AudioClip c in clips)
            {
                Layer(b, c, b.over ? 0.52f : 0.62f, b.over ? 700f : 950f, b.vol, 0f);
                Layer(b, c, b.over ? 0.72f : 0.80f, b.over ? 2200f : 3000f, b.vol * 0.8f, 0f);
                layered++; names += " " + c.name + "(direct)";
                if (layered >= 2) break;
            }
        }
        // 2. the sub-bass boom, always, once
        if (!b.subDone)
        {
            b.subDone = true;
            if (boomClip == null) boomClip = MakeBoom();
            Layer(b, boomClip, b.over ? 0.85f : 1f, 0f, b.vol * 1.0f, 0f);
            // v140: an Overcharged Round has to be heard for what it is: the triple charge tears the air with a
            // warp-discharge crackle at the gun and a thunderclap that rolls on after the report
            if (b.over)
            {
                if (crackleClip == null) crackleClip = MakeCrackle();
                if (thunderClip == null) thunderClip = MakeThunder();
                Layer(b, crackleClip, 1f, 0f, b.vol * 0.9f, 0f);
                Layer(b, thunderClip, 1f, 0f, b.vol * 1.0f, 0f);
                AudioClip z = BankClip("sfx_skill_hand_bomb_impact_01");
                if (z != null) Layer(b, z, 0.38f, 500f, b.vol, 0f);
            }
        }
        if ((layered > 0 || b.tries >= 11) && boomLogs++ < 6) Log("gloomsting boom" + (b.over ? " (overcharged)" : "") + ": sub-bass + " + layered + " report layer(s)" + names + " after " + (b.tries + 1) + " frame(s)");
        return layered;
    }

    static AudioClip BankClip(string name)
    {
        AudioClip c;
        if (nurgleClips.TryGetValue(name, out c)) return c;
        try
        {
            AssetBundleCreateRequest r;
            if (PandoraSingleton<AssetBundleLoader>.Instance.assetBundles.TryGetValue(AssetBundleId.SOUNDS.ToLowerString(), out r) && r != null && r.isDone && r.assetBundle != null)
                c = r.assetBundle.LoadAsset<AudioClip>("assets/sounds/runtime/" + name + ".ogg");
        }
        catch { }
        nurgleClips[name] = c;
        return c;
    }
    static void Layer(Boom b, AudioClip clip, float pitch, float lowpass, float vol, float skip)
    {
        GameObject go = new GameObject("kratch_boom");
        go.transform.position = b.at;
        AudioSource s = go.AddComponent<AudioSource>();
        ourBooms.Add(s);
        s.clip = clip; s.pitch = pitch; s.volume = Mathf.Clamp01(vol);
        s.outputAudioMixerGroup = b.grp;
        s.spatialBlend = 0.55f;                 // mostly felt, not placed: a gun this size is heard across the field
        s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 6f; s.maxDistance = 70f;
        s.dopplerLevel = 0f; s.priority = 40;
        if (lowpass > 0f) { AudioLowPassFilter f = go.AddComponent<AudioLowPassFilter>(); f.cutoffFrequency = lowpass; f.lowpassResonanceQ = 1.2f; }
        if (skip > 0f && skip < clip.length - 0.01f) s.time = skip;   // in step with the report already playing
        s.Play();
        float len = clip.length / Mathf.Max(0.1f, pitch) + 0.2f;
        UnityEngine.Object.Destroy(go, len);
        ourBooms.RemoveWhere(x => x == null);
    }

    // a deep cannon thump: pitch-swept sine + low-passed rumble, softly saturated
    // v140: warp discharge - a buzzing, spitting electric crackle that sweeps down over 1.4 s
    static AudioClip MakeCrackle()
    {
        const int SR = 44100; float dur = 1.4f; int n = (int)(SR * dur);
        float[] d = new float[n]; System.Random r = new System.Random(140);
        double ph = 0, hp = 0, prev = 0; float spit = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            float f = 95f + 260f * Mathf.Exp(-t / 0.25f);                         // the buzz falls as the charge bleeds off
            ph += 2 * Math.PI * f / SR;
            float saw = (float)(ph / Math.PI % 2.0) - 1f;                          // harsh sawtooth hum
            double w = r.NextDouble() * 2 - 1; hp = w - prev; prev = w;            // crisp high noise
            if (r.NextDouble() < 0.0016 * Mathf.Exp(-t / 0.6f) + 0.0003) spit = 1f;   // random sparks
            spit *= 0.9965f;
            float env = Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t / 0.55f);
            float amCrack = 0.55f + 0.45f * (float)Math.Sin(2 * Math.PI * 31 * t + Math.Sin(2 * Math.PI * 7 * t) * 3);
            float x = saw * 0.45f * env * amCrack + (float)hp * (0.35f * env + 0.9f * spit);
            d[i] = (float)Math.Tanh(x * 1.8f) * 0.85f;
        }
        for (int i = n - 2205; i < n; i++) d[i] *= (float)(n - i) / 2205f;
        AudioClip c = AudioClip.Create("gloomsting_crackle", n, 1, SR, false); c.SetData(d, 0); return c;
    }
    // v140: a thunderclap: a sharp split, then a long rolling rumble that swells and dies over 3 s
    static AudioClip MakeThunder()
    {
        const int SR = 44100; float dur = 3.2f; int n = (int)(SR * dur);
        float[] d = new float[n]; System.Random r = new System.Random(4140);
        double a = 0, b2 = 0, c2 = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            double w = r.NextDouble() * 2 - 1;
            a += (w - a) * 0.35; b2 += (w - b2) * 0.03; c2 += (b2 - c2) * 0.03;
            float split = (float)a * Mathf.Exp(-t / 0.05f) * 1.2f;
            float roll = 1f + 0.6f * (float)Math.Sin(2 * Math.PI * 1.7 * t) * (float)Math.Sin(2 * Math.PI * 0.6 * t + 1);
            float swell = Mathf.Clamp01((t - 0.05f) / 0.25f) * Mathf.Exp(-Mathf.Max(0f, t - 0.3f) / 0.9f);
            float rumble = (float)c2 * 18f * swell * roll;
            float mid = (float)b2 * 3f * swell * Mathf.Exp(-t / 0.5f);
            d[i] = (float)Math.Tanh((split + rumble + mid) * 1.6f) * 0.9f;
        }
        for (int i = n - 4410; i < n; i++) d[i] *= (float)(n - i) / 4410f;
        AudioClip c = AudioClip.Create("gloomsting_thunder", n, 1, SR, false); c.SetData(d, 0); return c;
    }

    static AudioClip MakeBoom()
    {
        const int SR = 44100; float dur = 2.6f; int n = (int)(SR * dur);   // v136: longer, with an echo off the ruins
        float[] d = new float[n];
        System.Random r = new System.Random(119);
        double ph = 0, lp = 0, lp2 = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            float f = 38f + (110f - 38f) * Mathf.Exp(-t / 0.07f);              // 110 Hz punch falling to 38 Hz
            ph += 2 * Math.PI * f / SR;
            float att = Mathf.Clamp01(t / 0.004f);
            float thump = (float)Math.Sin(ph) * att * Mathf.Exp(-t / 0.42f);
            float sub2 = (float)Math.Sin(ph * 0.5) * att * Mathf.Exp(-t / 0.6f) * 0.45f;   // an octave under it
            double w = r.NextDouble() * 2 - 1;
            lp += (w - lp) * 0.018; lp2 += (lp - lp2) * 0.025;              // ~120 Hz rumble
            float rumble = (float)lp2 * 9f * att * Mathf.Exp(-t / 0.75f);
            float crack = (float)w * Mathf.Exp(-t / 0.012f) * 0.25f;          // a little air at the front
            float body = (float)Math.Sin(ph * 2.7) * att * Mathf.Exp(-t / 0.09f) * 0.55f;   // v136: a chest-hit punch around 300 Hz
            float x = thump * 1.0f + sub2 + rumble + crack + body;
            d[i] = (float)Math.Tanh(x * 2.1f) * 0.95f;
        }
        // v136: the report rolls back off the ruins: two darker, softer echoes
        float[] e = (float[])d.Clone();
        double el = 0;
        for (int i = 0; i < n; i++) { el += (e[i] - el) * 0.06; e[i] = (float)el; }
        int d1 = (int)(SR * 0.31f), d2 = (int)(SR * 0.67f);
        for (int i = n - 1; i >= 0; i--)
        {
            float add = 0f;
            if (i >= d1) add += e[i - d1] * 0.42f;
            if (i >= d2) add += e[i - d2] * 0.22f;
            d[i] = Mathf.Clamp(d[i] + add, -1f, 1f);
        }
        for (int i = n - 2205; i < n; i++) d[i] *= (float)(n - i) / 2205f;   // clean tail
        AudioClip c = AudioClip.Create("gloomsting_boom", n, 1, SR, false);
        c.SetData(d, 0);
        return c;
    }

    // the warplock pistol's firing effect (report + flash), taken from the game's own prefab and given to Gloomsting
    static GameObject warplockFx; static bool warplockAsked; static readonly List<ItemController> warplockWaiting = new List<ItemController>();
    static void WarplockReport(ItemController ic)
    {
        if (ic == null || HasFile(KratchDir + "disable_warplock_sound.txt")) return;
        if (warplockFx != null) { ic.shootFxPrefab = warplockFx; return; }
        warplockWaiting.Add(ic);
        if (warplockAsked) return;
        warplockAsked = true;
        PandoraSingleton<AssetBundleLoader>.Instance.LoadAssetAsync<GameObject>("Assets/prefabs/equipments/", AssetBundleId.EQUIPMENTS, "ska_pistol_01.prefab", delegate(UnityEngine.Object o)
        {
            try
            {
                GameObject g = o as GameObject; ItemController pc = g != null ? g.GetComponent<ItemController>() : null;
                warplockFx = pc != null ? pc.shootFxPrefab : null;
                int k = 0;
                foreach (ItemController w in warplockWaiting) if (w != null && warplockFx != null) { w.shootFxPrefab = warplockFx; k++; }
                warplockWaiting.Clear();
                Log("gloomsting: warplock report " + (warplockFx != null ? warplockFx.name + " on " + k + " gun(s)" : "not found (keeps the rifle's)"));
            }
            catch (Exception e) { Debug.LogError("[Personae] warplock report: " + e); }
        });
    }
}
