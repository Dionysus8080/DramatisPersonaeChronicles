using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

// v208: the shared stealth marker. Every Persona who walks unseen wears the same two signs, so a glance tells it:
//  - above the head, the stealth glyph (textures/persona_stealth.png: a hooded head with narrowed eyes), drawn by us
//    instead of the game's golden Prowl glyph the veil used to borrow;
//  - around the body, swirling shadows: dark wisps that spiral up the figure, fade, and rise again.
// IsStealthed is the single entry point: a future stealth Persona adds its own test there and gets both signs.
// Shown only while the game draws the unit (a hidden enemy stays hidden). Switch: personae/disable_stealth_aura.txt.
public static partial class DramatisPersonae
{
    public static bool IsStealthed(Unit u) { return IsShadowed(u); }

    const int SA_WISPS = 20;   // v214: 16 -> 20, a touch more presence
    class SAura
    {
        public GameObject root; public SpriteRenderer icon; public SpriteRenderer[] w = new SpriteRenderer[SA_WISPS];
        public float[] ph = new float[SA_WISPS], sp = new float[SA_WISPS], rad = new float[SA_WISPS], sz = new float[SA_WISPS], life = new float[SA_WISPS];
        public float fade, height = 1.6f, hT = -1f; public bool on;
    }
    const float SA_ICON_H = 0.45f, SA_ICON_A = 0.5f;   // v214: height in metres and opacity of the old Prowl glyph
    static readonly Dictionary<UnitController, SAura> stAuras = new Dictionary<UnitController, SAura>();
    static bool stHooked, stFailed; static int stFrame = -1; static float stScan = -1f;
    static Sprite stIcon, stWisp; static FieldInfo stVisible;

    static void StealthAuraHook()
    {
        if (stHooked || stFailed) return;
        stHooked = true; Camera.onPreCull += StealthAuraTick;
    }

    static Sprite SaWispSprite()
    {   // a soft, ragged smoke blob
        Texture2D t = new Texture2D(64, 64, TextureFormat.ARGB32, false); t.wrapMode = TextureWrapMode.Clamp;
        System.Random r = new System.Random(7); float[] n = new float[8]; for (int i = 0; i < 8; i++) n[i] = (float)r.NextDouble();
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
        {
            float dx = (x - 31.5f) / 32f, dy = (y - 31.5f) / 32f, d = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Atan2(dy, dx), edge = 0.75f + 0.18f * Mathf.Sin(a * 3f + n[0] * 6f) + 0.1f * Mathf.Sin(a * 5f + n[1] * 6f);
            float v = Mathf.Clamp01(1f - d / edge); v = v * v * (3f - 2f * v);
            t.SetPixel(x, y, new Color(1f, 1f, 1f, v));
        }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 64f);
    }

    static bool SaDrawn(UnitController uc)
    {
        try
        {
            if (stVisible == null) stVisible = typeof(UnitMenuController).GetField("visible", BindingFlags.NonPublic | BindingFlags.Instance);
            if (stVisible != null && !(bool)stVisible.GetValue(uc)) return false;
        }
        catch { }
        return uc.gameObject.activeInHierarchy;
    }

    static SAura SaMake(UnitController uc)
    {
        if (stIcon == null) { stIcon = LoadIcon("persona_stealth.png"); }
        if (stWisp == null) stWisp = SaWispSprite();
        SAura a = new SAura(); a.root = new GameObject("persona_stealth_aura");
        if (stIcon != null)
        {
            GameObject g = new GameObject("icon"); g.transform.SetParent(a.root.transform, false);
            a.icon = g.AddComponent<SpriteRenderer>(); a.icon.sprite = stIcon; a.icon.sortingOrder = 32000;
            g.transform.localScale = Vector3.one * SA_ICON_H / (stIcon.bounds.size.y > 0f ? stIcon.bounds.size.y : 1f);   // v214: the old Prowl glyph's size
        }
        System.Random r = new System.Random(uc.GetInstanceID());
        for (int i = 0; i < SA_WISPS; i++)
        {
            GameObject g = new GameObject("wisp"); g.transform.SetParent(a.root.transform, false);
            a.w[i] = g.AddComponent<SpriteRenderer>(); a.w[i].sprite = stWisp;
            a.ph[i] = (float)r.NextDouble() * 6.283f; a.sp[i] = 1.1f + (float)r.NextDouble() * 0.9f;
            a.rad[i] = 0.32f + (float)r.NextDouble() * 0.25f; a.sz[i] = 0.42f + (float)r.NextDouble() * 0.38f;
            a.life[i] = (float)i / SA_WISPS;   // staggered along the climb
        }
        return a;
    }

    // v214: the game's own fixed capsule height, so the hood holds still; the animated mesh (arms, tail, crouch)
    // made it jump when it was measured from that
    static float SaHeight(UnitController uc)
    {
        try { float c = uc.CapsuleHeight; if (c > 0.5f && c < 5f) return c; } catch { }
        float top = 0f; bool any = false;
        foreach (Renderer rd in uc.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (rd == null || !rd.enabled) continue;
            float h = rd.bounds.max.y - uc.transform.position.y;
            if (h > top && h < 5f) { top = h; any = true; }
        }
        return any ? Mathf.Clamp(top, 0.9f, 3.5f) : 1.6f;
    }

    static void StealthAuraTick(Camera cam)
    {
        if (stFailed) return;
        try
        {
            if (cam == null || cam != Camera.main || stFrame == Time.frameCount) return;
            stFrame = Time.frameCount;
            if (!PandoraSingleton<MissionManager>.Exists() || HasFile(PersonaDir + "disable_stealth_aura.txt"))
            { SaClear(); return; }
            MissionManager mm = PandoraSingleton<MissionManager>.Instance;
            if (Time.unscaledTime - stScan > 0.2f)
            {   // who is stealthed (cheap enough five times a second)
                stScan = Time.unscaledTime;
                List<UnitController> all = mm.GetAllUnits();
                if (all != null)
                    foreach (UnitController uc in all)
                    {
                        if (uc == null || uc.unit == null) continue;
                        bool want = IsStealthed(uc.unit) && uc.unit.Status != UnitStateId.OUT_OF_ACTION;
                        SAura a; stAuras.TryGetValue(uc, out a);
                        if (want && a == null) { a = SaMake(uc); stAuras[uc] = a; Log("stealth marker: on " + uc.unit.Name); }
                        if (a != null) { if (a.on && !want) Log("stealth marker: off " + uc.unit.Name); a.on = want; }
                    }
            }
            float dt = Time.deltaTime, t = Time.time;
            List<UnitController> dead = null;
            foreach (KeyValuePair<UnitController, SAura> kv in stAuras)
            {
                UnitController uc = kv.Key; SAura a = kv.Value;
                if (uc == null || a.root == null) { (dead ?? (dead = new List<UnitController>())).Add(uc); continue; }
                bool show = a.on && SaDrawn(uc);
                a.fade = Mathf.MoveTowards(a.fade, show ? 1f : 0f, Time.unscaledDeltaTime * (show ? 2.5f : 3f));
                if (!a.on && a.fade <= 0f) { (dead ?? (dead = new List<UnitController>())).Add(uc); continue; }
                bool vis = a.fade > 0.001f; if (a.root.activeSelf != vis) a.root.SetActive(vis);
                if (!vis) continue;
                if (a.hT < 0f) { a.hT = Time.unscaledTime; a.height = SaHeight(uc); }   // v214: measured once, then fixed
                Vector3 p = uc.transform.position; a.root.transform.position = p;
                Quaternion face = cam.transform.rotation;
                if (a.icon != null)
                {
                    a.icon.transform.position = p + Vector3.up * (a.height + 0.32f);   // v214: no bob
                    a.icon.transform.rotation = face;
                    a.icon.color = new Color(0.78f, 0.72f, 0.95f, a.fade * SA_ICON_A);   // v214: steady, as see-through as the old Prowl glyph
                }
                for (int i = 0; i < SA_WISPS; i++)
                {   // rise up the body in a spiral, swelling then thinning, and start again at the feet
                    a.life[i] += dt / (2.2f + 0.4f * Mathf.Sin(a.ph[i]));
                    if (a.life[i] >= 1f) { a.life[i] -= 1f; a.ph[i] += 2.4f; }
                    float l = a.life[i], ang = a.ph[i] + t * a.sp[i];
                    float r = a.rad[i] * (1.1f - 0.35f * l) + 0.05f * Mathf.Sin(t * 3f + i);
                    Transform tr = a.w[i].transform;
                    tr.position = p + new Vector3(Mathf.Cos(ang) * r, 0.1f + l * a.height * 0.95f, Mathf.Sin(ang) * r);
                    tr.rotation = face * Quaternion.Euler(0f, 0f, (t * 40f * a.sp[i] + i * 37f) % 360f);
                    float s = a.sz[i] * (0.6f + 0.8f * Mathf.Sin(l * Mathf.PI));
                    tr.localScale = new Vector3(s, s * 0.7f, s);
                    float al = Mathf.Sin(l * Mathf.PI); al *= al;
                    a.w[i].color = new Color(0.05f, 0.01f, 0.09f, a.fade * 0.74f * al);   // v214: 0.62 -> 0.74
                }
            }
            if (dead != null) foreach (UnitController d in dead) { SAura a; if (stAuras.TryGetValue(d, out a) && a.root != null) UnityEngine.Object.Destroy(a.root); stAuras.Remove(d); }
        }
        catch (Exception e) { stFailed = true; SaClear(); Log("stealth marker failed (switched off): " + e.Message); }
    }

    static void SaClear()
    {
        if (stAuras.Count == 0) return;
        foreach (SAura a in stAuras.Values) if (a.root != null) UnityEngine.Object.Destroy(a.root);
        stAuras.Clear();
    }
}
