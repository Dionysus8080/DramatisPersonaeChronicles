// v170: Lord Skrolk's cloud of flies. Nurgle's children never leave him: a swarm of fat black flies circles his
// hunched body and hood, the closest crawling the air around his head, and now and then one darts away and back.
// Built at runtime from a hand-drawn sprite sheet (four wing frames), driven by hand every frame, so it follows
// him in the hideout and in battle and hides with his body. StreamingAssets/skrolk/disable_flies.txt switches it off.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    const int FLY_COUNT = 26;
    class FlySwarm
    {
        public GameObject go; public ParticleSystem ps; public ParticleSystemRenderer pr;
        public ParticleSystem.Particle[] p; public float[] rad, spd, hgt, ph, seed;
        public List<Renderer> body = new List<Renderer>(); public float nextBody; public int frame;
    }
    static readonly Dictionary<int, FlySwarm> swarms = new Dictionary<int, FlySwarm>();
    static Material flyMat; static bool fliesFailed, fliesChecked;

    static Material FlyMaterial()
    {
        if (flyMat != null) return flyMat;
        Shader sh = Shader.Find("Particles/Alpha Blended") ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended")
                 ?? Shader.Find("Mobile/Particles/Alpha Blended") ?? Shader.Find("Sprites/Default");
        if (sh == null) return null;
        // 2x2 sheet of 32px frames: a fat dark body with two glassy wings at four beats of the stroke
        const int F = 32, W = 64;
        Texture2D t = new Texture2D(W, W, TextureFormat.ARGB32, false);
        Color clear = new Color(0, 0, 0, 0);
        for (int y = 0; y < W; y++) for (int x = 0; x < W; x++) t.SetPixel(x, y, clear);
        float[] wingAng = { 0.35f, 0.9f, 1.35f, 0.75f };
        for (int f = 0; f < 4; f++)
        {
            int ox = (f % 2) * F, oy = (f / 2) * F;
            for (int y = 0; y < F; y++) for (int x = 0; x < F; x++)
            {
                float u = (x - 15.5f) / 15.5f, v = (y - 15.5f) / 15.5f;
                float a = 0f; Color c = clear;
                // wings: two thin ellipses swung out from the thorax
                for (int s = -1; s <= 1; s += 2)
                {
                    float ang = wingAng[f] * s, ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                    float wx = (u - 0.08f * s) * ca + (v - 0.05f) * sa, wy = -(u - 0.08f * s) * sa + (v - 0.05f) * ca;
                    float wd = (wx * wx) / (0.16f * 0.16f) + ((wy - 0.42f) * (wy - 0.42f)) / (0.42f * 0.42f);
                    if (wd < 1f) { float wa = 0.38f * (1f - wd * 0.6f); if (wa > a) { a = wa; c = new Color(0.55f, 0.6f, 0.5f, a); } }
                }
                // body: abdomen, thorax, head, nearly black with a green-bronze sheen
                float bd = (u * u) / (0.30f * 0.30f) + ((v + 0.18f) * (v + 0.18f)) / (0.46f * 0.46f);
                float hd = (u * u + (v - 0.38f) * (v - 0.38f)) / (0.2f * 0.2f);
                float b = Mathf.Min(bd, hd);
                if (b < 1f) { float e = Mathf.Clamp01((1f - b) * 4f); float sh2 = Mathf.Clamp01(0.5f - u * 0.8f + v * 0.3f) * 0.12f;
                    c = Color.Lerp(c, new Color(0.06f + sh2, 0.07f + sh2 * 1.3f, 0.03f, 1f), e); a = Mathf.Max(a, e); c.a = a; }
                t.SetPixel(ox + x, oy + y, c);
            }
        }
        t.Apply(); t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
        flyMat = new Material(sh); flyMat.name = "skrolk_flies"; flyMat.mainTexture = t;
        if (flyMat.HasProperty("_TintColor")) flyMat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));   // 2x tint: neutral
        Log("fly material: " + sh.name);
        return flyMat;
    }

    // called every LateUpdate of every unit model (hideout and battle); does work only for Skrolk
    static void SkrolkFliesUpdate(UnitMenuController umc)
    {
        if (fliesFailed || umc == null || umc.unit == null) return;
        if (!fliesChecked) { fliesChecked = true; if (System.IO.File.Exists(SkrolkDir + "disable_flies.txt")) { fliesFailed = true; Log("Skrolk flies disabled by disable_flies.txt"); return; } }
        int id = umc.GetInstanceID();
        FlySwarm s;
        if (!IsSkrolk(umc.unit)) { if (swarms.TryGetValue(id, out s)) { if (s.go != null) UnityEngine.Object.Destroy(s.go); swarms.Remove(id); } return; }
        if (umc.BonesTr == null) return;
        Transform head, spine;
        if (!umc.BonesTr.TryGetValue(BoneId.RIG_HEAD, out head) || head == null || !umc.BonesTr.TryGetValue(BoneId.RIG_SPINE2, out spine) || spine == null) return;
        if (!swarms.TryGetValue(id, out s) || s.go == null)
        {
            Material m = FlyMaterial();
            if (m == null) { fliesFailed = true; Log("no particle shader - flies skipped"); return; }
            s = new FlySwarm();
            s.go = new GameObject("skrolk_flies");
            s.go.transform.SetParent(umc.transform, false);
            s.ps = s.go.AddComponent<ParticleSystem>();
            s.ps.simulationSpace = ParticleSystemSimulationSpace.World;
            s.ps.emissionRate = 0f; s.ps.startSpeed = 0f; s.ps.startLifetime = 1000f; s.ps.gravityModifier = 0f;
            s.ps.maxParticles = FLY_COUNT; s.ps.loop = true;
            s.pr = s.go.GetComponent<ParticleSystemRenderer>();
            s.pr.sharedMaterial = m;
            s.pr.renderMode = ParticleSystemRenderMode.Billboard;
            s.pr.receiveShadows = false; s.pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            try
            {
                ParticleSystem.TextureSheetAnimationModule ts = s.ps.textureSheetAnimation;
                ts.enabled = true; ts.numTilesX = 2; ts.numTilesY = 2;
                ts.animation = ParticleSystemAnimationType.WholeSheet;
                ts.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
                ts.cycleCount = 22000;   // ~22 wingbeats a second over the 1000 s life
            }
            catch (Exception e) { Log("fly wingbeat sheet skipped: " + e.Message); }
            s.p = new ParticleSystem.Particle[FLY_COUNT];
            s.rad = new float[FLY_COUNT]; s.spd = new float[FLY_COUNT]; s.hgt = new float[FLY_COUNT]; s.ph = new float[FLY_COUNT]; s.seed = new float[FLY_COUNT];
            System.Random r = new System.Random(id);
            for (int i = 0; i < FLY_COUNT; i++)
            {
                bool close = i < 7;                                   // a knot of flies about his head and hood
                s.rad[i] = close ? 0.12f + (float)r.NextDouble() * 0.16f : 0.3f + (float)r.NextDouble() * 0.45f;
                s.spd[i] = (1.6f + (float)r.NextDouble() * 2.8f) * (r.Next(2) == 0 ? -1f : 1f);
                s.hgt[i] = close ? 1f : (float)r.NextDouble();
                s.ph[i] = (float)r.NextDouble() * 6.283f; s.seed[i] = (float)r.NextDouble() * 100f;
                s.p[i].startLifetime = 1000f; s.p[i].lifetime = 1000f - (float)r.NextDouble() * 50f;   // offset wingbeats
                s.p[i].startSize = close ? 0.026f : 0.03f + (float)r.NextDouble() * 0.012f;
                s.p[i].startColor = new Color32(255, 255, 255, 255);
                s.p[i].rotation = (float)r.NextDouble() * 360f;
                s.p[i].randomSeed = (uint)r.Next();
            }
            swarms[id] = s;
            Log("Skrolk flies: swarm of " + FLY_COUNT);
        }
        if (s.frame == Time.frameCount) return;   // battle units run both LateUpdates
        s.frame = Time.frameCount;
        // hide with his body (fog of war, cut-scenes, hideout pages that hide the model)
        float now = Time.time;
        if (now >= s.nextBody) { s.nextBody = now + 1f; s.body.Clear(); foreach (Renderer rr in umc.GetComponentsInChildren<SkinnedMeshRenderer>(false)) s.body.Add(rr); }
        bool show = false;
        for (int i = 0; i < s.body.Count && !show; i++) { Renderer rr = s.body[i]; if (rr != null && rr.enabled && rr.gameObject.activeInHierarchy) show = true; }
        UnitController uc = umc as UnitController;
        if (uc != null && uc.unit.Status == UnitStateId.OUT_OF_ACTION) show = false;
        if (s.pr.enabled != show) s.pr.enabled = show;
        if (!show) return;
        Vector3 hp = head.position, bp = spine.position;
        float t = now;
        for (int i = 0; i < FLY_COUNT; i++)
        {
            float sd = s.seed[i];
            // a wandering loop: the orbit breathes, tilts and bobs on slow noise, with a fast jitter on top
            float n1 = Mathf.PerlinNoise(sd, t * 0.45f), n2 = Mathf.PerlinNoise(sd + 31f, t * 0.6f), n3 = Mathf.PerlinNoise(sd + 57f, t * 0.3f);
            float dart = Mathf.Max(0f, Mathf.PerlinNoise(sd + 83f, t * 0.25f) - 0.68f) * 4f;     // now and then it strays
            float a = s.ph[i] + t * s.spd[i] * (0.7f + n1 * 0.6f);
            float rr2 = s.rad[i] * (0.65f + n2 * 0.7f + dart);
            Vector3 c = Vector3.Lerp(bp, hp + Vector3.up * 0.08f, s.hgt[i]);
            Vector3 pos = c + new Vector3(Mathf.Cos(a) * rr2, (n3 - 0.5f) * 0.5f + Mathf.Sin(a * 1.7f + sd) * 0.07f, Mathf.Sin(a) * rr2);
            pos += new Vector3(Mathf.PerlinNoise(sd, t * 9f) - 0.5f, Mathf.PerlinNoise(sd + 9f, t * 9f) - 0.5f, Mathf.PerlinNoise(sd + 19f, t * 9f) - 0.5f) * 0.05f;
            s.p[i].position = pos;
            s.p[i].velocity = Vector3.zero;
            s.p[i].rotation = Mathf.Atan2(Mathf.Cos(a), -Mathf.Sin(a)) * Mathf.Rad2Deg * Mathf.Sign(s.spd[i]);
        }
        s.ps.SetParticles(s.p, FLY_COUNT);
    }
}
