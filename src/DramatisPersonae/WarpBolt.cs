// v135/v136: the jezzail's discharge. The old vapour line was drawn on a fixed timer (before the shot left the barrel),
// thin and drifting, and fell short. Now, at the instant the round leaves the muzzle, a crackling bolt of warp
// lightning leaps all the way to where the round goes: a white-green core inside a green glow, re-forking a few
// times as it crackles, gone within half a second, leaving a faint green vapour hanging along its path. A brief
// flash lights the muzzle and the point of impact. On a miss the bolt goes wide past the target.
// An Overcharged Round throws a fatter, longer bolt with more forks. kratch/disable_bolt.txt turns it off.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    static Material boltMat;
    static bool boltFailed;
    static int boltLogs;

    // v136: the bolt lands where the round lands: the body part the game picked for the hit (followed as he reels),
    // or the spot the round flies past on a miss. It rides the round out of the barrel, its tip on the ball itself.
    static void KratchBolt(ItemController ic, UnitController shooter, bool over, List<Vector3> targets, List<bool> noCols, List<Transform> parts)
    {
        if (boltFailed || HasFile(KratchDir + "disable_bolt.txt")) return;
        try
        {
            if (targets == null || targets.Count == 0) return;
            Vector3 a = GunPoint(ic, MUZZLE_OUT);
            if (a == Vector3.zero) a = ic.projectileStartPoint != null ? ic.projectileStartPoint.position : shooter.transform.position + Vector3.up * 1.2f;
            Vector3 end = targets[0];
            bool miss = noCols != null && noCols.Count > 0 && noCols[0];
            Transform part = !miss && parts != null && parts.Count > 0 ? parts[0] : null;
            if (miss) end += (end - a).normalized * 2f;      // as the game flies a missed round on past
            // the round itself, just launched from the muzzle
            Projectile ball = null; float best = 2.5f;
            Vector3 sp = ic.projectileStartPoint != null ? ic.projectileStartPoint.position : a;
            foreach (Projectile pr in UnityEngine.Object.FindObjectsOfType<Projectile>())
            {
                if (pr == null || pr.transform.parent != null) continue;
                float d = (pr.transform.position - sp).magnitude;
                if (d < best) { best = d; ball = pr; }
            }
            shooter.StartCoroutine(BoltRun(a, end, part, ball, over, !miss));
            if (boltLogs++ < 6) Log("kratch: warp bolt " + (a - end).magnitude.ToString("0.0") + " m to " + (part != null ? part.name : miss ? "a miss" : "the target") + (ball != null ? ", riding the round" : "") + (over ? " (overcharged)" : ""));
        }
        catch (Exception e) { boltFailed = true; Debug.LogError("[Personae] warp bolt: " + e); }
    }

    // v139: soft textured strokes (bright core, falling off to the edges) instead of flat untextured quads
    static Material boltCoreMat, boltGlowMat;
    static Material BoltMat(bool core)
    {
        Material m = core ? boltCoreMat : boltGlowMat;
        if (m != null) return m;
        const int W = 8, H = 64;
        Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, false); t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
        {
            float v = (y + 0.5f) / H * 2f - 1f;   // -1..1 across the stroke
            float a = core ? Mathf.Exp(-v * v / 0.045f) + 0.35f * Mathf.Exp(-v * v / 0.25f) : Mathf.Exp(-v * v / 0.30f) * (1f - v * v);
            a = Mathf.Clamp01(a);
            for (int x = 0; x < W; x++) px[y * W + x] = new Color(1f, 1f, 1f, a);
        }
        t.SetPixels(px); t.Apply(false, true);
        Shader sh = Shader.Find("Particles/Additive") ?? Shader.Find("Sprites/Default");
        m = new Material(sh); m.name = core ? "kratch_bolt_core" : "kratch_bolt_glow"; m.mainTexture = t;
        if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
        if (core) boltCoreMat = m; else boltGlowMat = m;
        return m;
    }
    static LineRenderer BoltLine(Transform parent, string name, int n)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.material = BoltMat(!name.StartsWith("glow")); lr.useWorldSpace = true; lr.SetVertexCount(n);
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
        return lr;
    }

    // a jagged path from a to b: midpoint displacement, fattest in the middle, pinned at both ends
    // v139: midpoint displacement (each halving of a segment bends it by half as much again): the branching, kinked
    // look of real lightning, where v135's per-point noise gave an even zigzag
    static void Jag(Vector3[] p, Vector3 a, Vector3 b, float amp)
    {
        int n = p.Length;
        Vector3 d = b - a, u = Vector3.Cross(d, Vector3.up).normalized, v = Vector3.Cross(d, u).normalized;
        if (u == Vector3.zero) { u = Vector3.right; v = Vector3.forward; }
        for (int i = 0; i < n; i++) p[i] = a + d * (i / (float)(n - 1));
        float off = amp * 1.6f;
        for (int step = n - 1; step >= 2; step /= 2)
        {
            int half = step / 2;
            for (int i = half; i < n - 1; i += step)
            {
                Vector3 mid = (p[i - half] + p[Mathf.Min(i + half, n - 1)]) * 0.5f;
                p[i] = mid + (u * UnityEngine.Random.Range(-1f, 1f) + v * UnityEngine.Random.Range(-1f, 1f)) * off;
            }
            off *= 0.55f;
        }
        p[0] = a; p[n - 1] = b;
    }

    static IEnumerator BoltRun(Vector3 a, Vector3 end, Transform part, Projectile ball, bool over, bool hit)
    {
        if (boltMat == null)
        {
            Shader sh = Shader.Find("Particles/Additive") ?? Shader.Find("Sprites/Default");
            boltMat = new Material(sh); boltMat.name = "kratch_warp_bolt";
        }
        float dist0 = (end - a).magnitude;
        int n = dist0 < 4f ? 17 : dist0 < 12f ? 33 : 65;   // v139: 2^k+1 points for the midpoint displacement
        GameObject root = new GameObject("kratch_warp_bolt");
        LineRenderer glow = BoltLine(root.transform, "glow", n), core = BoltLine(root.transform, "core", n);
        LineRenderer strand = BoltLine(root.transform, "strand", n);   // v139: a second, fainter strand twisting about the first
        Vector3[] p2 = new Vector3[n];
        int nf = over ? 12 : 3, fn = 9;   // v140: an overcharged bolt spits arcs everywhere
        LineRenderer[] forks = new LineRenderer[nf];
        for (int i = 0; i < nf; i++) forks[i] = BoltLine(root.transform, "fork", fn);
        Vector3[] p = new Vector3[n], fp = new Vector3[fn];
        Light lm = MakeFlash(root.transform, a, over ? 6.0f : 2.4f, over ? 5f : 2.5f), li = null;
        if (!HasFile(KratchDir + "disable_bolt_fx.txt"))
        {
            Fx("fx_spell_lightning_strike_launch_01@green", a);   // v139: the game's own lightning, warp-green
            if (over) { Fx("fx_spell_warp_accretion_launch_01", a); Fx("fx_spell_lightning_strike_hit_big_01@green", a); }   // v140: the barrel all but bursts
        }
        float after = over ? 0.50f : 0.16f, fade = over ? 0.55f : 0.26f, wCore = over ? 0.20f : 0.08f, wGlow = over ? 1.05f : 0.40f;   // v140: far heavier when overcharged
        float t0 = Time.time, nextJag = 0f, prog = 0f, landT = -1f, flick = 1f;
        bool hadBall = ball != null;
        while (true)
        {
            float t = Time.time - t0;
            Vector3 b = part != null ? part.position : end;          // where it lands, following the body part
            float dist = Mathf.Max((b - a).magnitude, 0.1f);
            // the tip rides the round; with no round to ride it leaps out fast
            float np;
            if (hadBall && ball != null && ball.transform.parent == null) np = Vector3.Dot(ball.transform.position - a, (b - a) / dist) / dist;
            else if (hadBall) np = 1f;                                 // the round has struck (or is gone)
            else np = t * 60f / dist;
            prog = Mathf.Clamp01(Mathf.Max(prog, np));
            if (t > 4f) prog = 1f;
            if (landT < 0f && prog >= 0.999f)
            {
                landT = t;
                if (hit || over) li = MakeFlash(root.transform, b, over ? 6.0f : 2.0f, over ? 5f : 2.2f);
                if (!HasFile(KratchDir + "disable_bolt_fx.txt"))
                {
                    Fx((hit ? (over ? "fx_spell_lightning_strike_hit_big_01" : "fx_spell_lightning_strike_hit_normal_01") : over ? "fx_spell_lightning_strike_hit_big_01" : "fx_spell_lightning_strike_fizzle_01") + "@green", b);
                    if (over) { Fx("fx_skill_warp_globe_impact_01", b); Fx("fx_curse_aethyric_warp_impact_01", b); }   // v140: a warp blast where it lands
                }
            }
            if (landT >= 0f && t - landT > after + fade) break;
            float k = landT < 0f || t - landT < after ? 1f : 1f - (t - landT - after) / fade;
            Vector3 tip = Vector3.Lerp(a, b, prog);
            float amp = Mathf.Clamp(dist * prog * 0.012f, 0.03f, 0.22f) * (over ? 2.0f : 1f);
            if (Time.time >= nextJag)
            {
                nextJag = Time.time + 0.045f;
                Jag(p, a, tip, amp * (0.6f + 0.4f * k));
                Jag(p2, a, tip, amp * 0.8f);
                flick = UnityEngine.Random.Range(0.7f, 1f);
                for (int f = 0; f < nf; f++)
                {
                    bool show = (over ? k > 0.3f : k >= 1f) && prog > 0.2f && UnityEngine.Random.value < 0.75f;
                    forks[f].enabled = show;
                    if (!show) continue;
                    int at = UnityEngine.Random.Range(n / 5, n - n / 5);
                    Vector3 from = p[at];
                    Vector3 dir = ((b - a).normalized + UnityEngine.Random.onUnitSphere * 0.9f).normalized;
                    float len = Mathf.Min(dist * prog * 0.12f, over ? 2.6f : 1.4f) * UnityEngine.Random.Range(0.5f, 1f);
                    if (over && f % 3 == 1) { from = a; dir = UnityEngine.Random.onUnitSphere; len = UnityEngine.Random.Range(0.4f, 1.1f); }   // v140: arcs crawl over the barrel
                    else if (over && f % 3 == 2 && landT >= 0f) { from = b; dir = (UnityEngine.Random.onUnitSphere + Vector3.up * 0.3f).normalized; len = UnityEngine.Random.Range(0.8f, 2.4f); }   // and earth out where it lands
                    Jag(fp, from, from + dir * len, len * 0.18f);
                    for (int i = 0; i < fn; i++) forks[f].SetPosition(i, fp[i]);
                }
            }
            else
            {
                // between re-forks the path keeps its shape but stretches to the moving tip and body part
                Vector3 off = tip - p[n - 1];
                for (int i = 1; i < n; i++) { p[i] += off * (i / (float)(n - 1)); p2[i] += off * (i / (float)(n - 1)); }
            }
            for (int i = 0; i < n; i++) { core.SetPosition(i, p[i]); glow.SetPosition(i, p[i]); strand.SetPosition(i, p2[i]); }
            Color cc = new Color(0.85f, 1f, 0.7f, k * flick), cg = new Color(0.3f, 1f, 0.2f, 0.55f * k);
            Color cs = new Color(0.55f, 1f, 0.45f, 0.55f * k * flick);
            if (over)   // v140: white-hot core, a fiercer glow, and a second strand of unstable violet warp
            {
                cc = new Color(1f, 1f, 0.95f, k * flick); cg = new Color(0.45f, 1f, 0.25f, 0.8f * k);
                cs = new Color(0.75f, 0.35f, 1f, 0.8f * k * flick);
            }
            strand.SetColors(cs, cs * 0.7f); strand.SetWidth(wCore * 0.8f, wCore * 0.5f);
            core.SetColors(cc, cc * 0.85f); core.SetWidth(wCore * (0.5f + 0.5f * k), wCore * 0.7f * (0.5f + 0.5f * k));
            glow.SetColors(cg, cg * 0.8f); glow.SetWidth(wGlow, wGlow * 0.8f);
            Color cf = new Color(0.5f, 1f, 0.35f, 0.8f * k);
            for (int f = 0; f < nf; f++) { forks[f].SetColors(cf, new Color(cf.r, cf.g, cf.b, 0f)); forks[f].SetWidth(wCore * 0.6f, 0.005f); }
            lm.intensity = 2.5f * Mathf.Clamp01(1f - t / 0.22f);
            if (li != null) { li.transform.position = b; li.intensity = 2.2f * Mathf.Clamp01(1f - Mathf.Abs(t - landT - 0.05f) / 0.25f); }
            yield return null;
        }
        // the spent charge hangs in the air a moment as a thin green vapour along the bolt's path
        UnityEngine.Object.Destroy(lm.gameObject); if (li != null) UnityEngine.Object.Destroy(li.gameObject);
        UnityEngine.Object.Destroy(core.gameObject); UnityEngine.Object.Destroy(strand.gameObject);
        foreach (LineRenderer f in forks) UnityEngine.Object.Destroy(f.gameObject);
        Vector3 e0 = p[n - 1];
        float v0 = Time.time, life = 1.4f;
        while (Time.time - v0 < life)
        {
            float k = (Time.time - v0) / life;
            for (int i = 1; i < n - 1; i++) p[i] = Vector3.Lerp(p[i], a + (e0 - a) * (i / (float)(n - 1)), Time.deltaTime * 2f) + Vector3.up * Time.deltaTime * 0.12f;
            for (int i = 0; i < n; i++) glow.SetPosition(i, p[i]);
            Color c = new Color(0.3f, 1f, 0.2f, 0.18f * (1f - k));
            glow.SetColors(c, c * 0.7f); glow.SetWidth(0.06f + 0.18f * k, 0.06f + 0.18f * k);
            yield return null;
        }
        UnityEngine.Object.Destroy(root);
    }

    static Light MakeFlash(Transform parent, Vector3 at, float range, float inten)
    {
        GameObject go = new GameObject("kratch_bolt_flash");
        go.transform.SetParent(parent, false); go.transform.position = at;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(0.4f, 1f, 0.3f); l.range = range; l.intensity = inten; l.shadows = LightShadows.None;
        return l;
    }
}
