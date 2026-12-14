using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

// v140: the Personae wear gold. Class and type in gold everywhere the game shows them, and a hideout description in
// three parts: the class's lore, a gold "Dramatis Personae" section (the same for every Persona, Full or Lite) and a
// gold section on the Persona's own powers.
public static partial class DramatisPersonae
{
    const string GOLD = "<color=#ffd700ff>";
    static int descLogs;
    static int liteFlag = -1;
    static bool PersonaLite()
    {
        return PlayerLite();   // v199: Modes.cs
    }
    static string Loc(string k) { return PandoraSingleton<LocalizationManager>.Instance.GetStringById(k); }
    static string Gold(string s) { return string.IsNullOrEmpty(s) || s.StartsWith(GOLD) ? s : GOLD + s + "</color>"; }

    public static void PersonaDescription(Unit u)
    {
        try
        {
            if (u == null || !PERSONAE.ContainsKey((int)u.Id)) return;
            string key = PERSONAE[(int)u.Id].key;
            u.LocalizedName = Gold(u.LocalizedName);
            u.LocalizedType = Gold(u.LocalizedType);
            string lore = u.LocalizedDescription ?? "";
            int sig = lore.IndexOf("\n\n<color=#ffcc5fff>Signature", StringComparison.Ordinal);
            if (sig > 0) lore = lore.Substring(0, sig);
            string gen = Loc(LiteFor(u) ? "persona_general_lite" : "persona_general_full");
            u.LocalizedDescription = lore   // v142: his own powers first, then what every Persona shares
                + "\n\n<b>" + GOLD + Loc("persona_powers_title_" + key) + "</color></b>\n" + Loc("persona_powers_" + key)
                + "\n\n<b>" + GOLD + Loc("persona_general_title") + "</color></b>\n" + gen;
            if (descLogs++ < 5) Log("persona description: " + key + (PersonaLite() ? " (lite)" : " (full)"));
        }
        catch (Exception e) { if (descLogs++ < 5) Debug.LogError("[Personae] persona description: " + e); }
    }

    // v144: the hideout description of a Persona. The game's box is small and shares the panel with the Perks list. For a
    // Persona the Perks list is hidden (what his perks do is told in his own description) and the text is moved into a tall
    // scroll view of our own, from where the text starts down to just above the bottom of the screen, with a copy of the
    // game's green scrollbar from the Perks list. For anyone else the text is put back exactly where the game had it.
    class DescView
    {
        public Text t; public UnitDescriptionModule m;
        public Transform par; public int sib;
        public Vector2 aMin, aMax, piv, pos, size; public VerticalWrapMode vo; public bool fit, hadFitter, leIgnore;
        public ContentSizeFitter.FitMode fv, fh;
        public GameObject vp; public RectTransform vr; public ScrollRect sr; public bool inside; public string last;
        public RectTransform slot; public float wFallback;   // v148: a marker left where the text was; the view follows it every frame
    }
    static readonly Dictionary<int, DescView> descViews = new Dictionary<int, DescView>();
    static UnitDescriptionModule[] descMods = new UnitDescriptionModule[0];
    static float descFindNext; static int descFrame = -1;
    static bool IsPersonaDesc(string s) { return s != null && s.IndexOf("<b>" + GOLD, StringComparison.Ordinal) >= 0; }

    static void PersonaDescFit()
    {
        if (descFrame == Time.frameCount) return;
        descFrame = Time.frameCount;
        if (Time.unscaledTime >= descFindNext) { descFindNext = Time.unscaledTime + 0.5f; descMods = UnityEngine.Object.FindObjectsOfType<UnitDescriptionModule>(); }
        for (int i = 0; i < descMods.Length; i++)
        {
            UnitDescriptionModule m = descMods[i];
            if (m == null || m.description == null) continue;
            DescView v;
            if (!descViews.TryGetValue(m.GetInstanceID(), out v) || v.t == null) { v = new DescView { t = m.description, m = m }; descViews[m.GetInstanceID()] = v; }
            bool shown = m.unitDescriptionGroup == null || m.unitDescriptionGroup.activeInHierarchy;
            bool persona = shown && IsPersonaDesc(v.t.text);
            if (persona && !v.inside) DescIn(v);
            else if (!persona && v.inside) DescOut(v);
            if (!v.inside) continue;
            DescPlace(v);
            if (m.perksSection != null && m.perksSection.activeSelf) m.perksSection.SetActive(false);
            if (m.listTitleGroup != null && m.listTitleGroup.activeSelf) m.listTitleGroup.SetActive(false);
            if (v.last != v.t.text) { v.last = v.t.text; Canvas.ForceUpdateCanvases(); if (v.sr != null) v.sr.verticalNormalizedPosition = 1f; }
        }
    }

    static void DescIn(DescView v)
    {
        try
        {
            Text t = v.t; RectTransform tr = t.rectTransform;
            v.par = tr.parent; v.sib = tr.GetSiblingIndex();
            v.aMin = tr.anchorMin; v.aMax = tr.anchorMax; v.piv = tr.pivot; v.pos = tr.anchoredPosition; v.size = tr.sizeDelta;
            v.vo = t.verticalOverflow; v.fit = t.resizeTextForBestFit;
            LayoutElement le = t.GetComponent<LayoutElement>(); v.leIgnore = le != null && le.ignoreLayout;
            ContentSizeFitter f = t.GetComponent<ContentSizeFitter>(); v.hadFitter = f != null;
            if (f != null) { v.fv = f.verticalFit; v.fh = f.horizontalFit; }
            Vector3[] c = new Vector3[4];
            tr.GetWorldCorners(c);
            v.wFallback = c[2].x - c[1].x;
            // the marker takes the text's place in the game's layout
            GameObject sg = new GameObject("persona_desc_slot", typeof(RectTransform));
            v.slot = sg.GetComponent<RectTransform>();
            v.slot.SetParent(v.par, false); v.slot.SetSiblingIndex(v.sib);
            v.slot.anchorMin = v.aMin; v.slot.anchorMax = v.aMax; v.slot.pivot = v.piv; v.slot.anchoredPosition = v.pos; v.slot.sizeDelta = new Vector2(v.size.x, 1f);
            LayoutElement sle = sg.AddComponent<LayoutElement>(); sle.ignoreLayout = v.leIgnore; sle.minHeight = 1f; sle.preferredHeight = 1f; sle.flexibleHeight = 0f;
            if (le != null) { sle.minWidth = le.minWidth; sle.preferredWidth = le.preferredWidth; sle.flexibleWidth = le.flexibleWidth; }
            if (v.vp == null)
            {
                v.vp = new GameObject("persona_desc_scroll", typeof(RectTransform));
                v.vr = v.vp.GetComponent<RectTransform>();
                v.vr.SetParent(v.m.transform, false);
                LayoutElement nl = v.vp.AddComponent<LayoutElement>(); nl.ignoreLayout = true;
                Image hit = v.vp.AddComponent<Image>(); hit.color = new Color(0f, 0f, 0f, 0f);
                v.vp.AddComponent<RectMask2D>();
                v.sr = v.vp.AddComponent<ScrollRect>();
                v.sr.horizontal = false; v.sr.vertical = true;
                v.sr.movementType = ScrollRect.MovementType.Clamped; v.sr.scrollSensitivity = 30f; v.sr.inertia = true;
                v.sr.viewport = v.vr;
                // the game's green scrollbar, borrowed from the Perks list
                Scrollbar src = v.m.listGroup != null ? v.m.listGroup.GetComponentInChildren<Scrollbar>(true) : null;
                if (src != null)
                {
                    GameObject sb = (GameObject)UnityEngine.Object.Instantiate(src.gameObject);
                    sb.name = "persona_desc_scrollbar";
                    RectTransform sbr = sb.GetComponent<RectTransform>();
                    float sbw = Mathf.Max(8f, src.GetComponent<RectTransform>().rect.width);
                    sbr.SetParent(v.vr.parent, false);
                    LayoutElement sl = sb.GetComponent<LayoutElement>() ?? sb.AddComponent<LayoutElement>(); sl.ignoreLayout = true;
                    Scrollbar bar = sb.GetComponent<Scrollbar>();
                    bar.onValueChanged = new Scrollbar.ScrollEvent();
                    bar.direction = Scrollbar.Direction.BottomToTop;
                    v.sr.verticalScrollbar = bar;
                    v.sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
                    sbr.sizeDelta = new Vector2(sbw, sbr.sizeDelta.y);
                }
            }
            v.vp.SetActive(true);
            tr.SetParent(v.vr, false);
            tr.anchorMin = new Vector2(0f, 1f); tr.anchorMax = new Vector2(1f, 1f); tr.pivot = new Vector2(0.5f, 1f);
            tr.anchoredPosition = Vector2.zero; tr.sizeDelta = new Vector2(0f, tr.sizeDelta.y);
            if (le != null) le.ignoreLayout = true;
            t.resizeTextForBestFit = false; t.verticalOverflow = VerticalWrapMode.Overflow;
            if (f == null) f = t.gameObject.AddComponent<ContentSizeFitter>();
            f.verticalFit = ContentSizeFitter.FitMode.PreferredSize; f.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            f.enabled = true;
            v.sr.content = tr;
            v.inside = true; v.last = null;
            Log("persona description: scroll view follows the text's place" + (v.sr.verticalScrollbar != null ? ", with the game's scrollbar" : ""));
        }
        catch (Exception e) { Debug.LogError("[Personae] persona desc scroll: " + e); v.inside = false; }
    }

    static int placeLogs;
    static void DescPlace(DescView v)
    {
        if (v.slot == null || v.vr == null) return;
        Vector3[] c = new Vector3[4], cc = new Vector3[4];
        v.slot.GetWorldCorners(c);
        RectTransform root = v.t.canvas != null ? v.t.canvas.rootCanvas.transform as RectTransform : null;
        if (root == null) return;
        root.GetWorldCorners(cc);
        float screenH = cc[1].y - cc[0].y;
        Vector3 top = c[1];
        float wW = c[2].x - c[1].x; if (wW < 20f) wW = v.wFallback;
        // v148: the tab row (Description / Injuries / History) is the reliable landmark: the view starts just under it
        // and spans the same width
        if (v.m.tabs != null && v.m.tabs.Count > 0)
        {
            float l = float.MaxValue, r = float.MinValue, b = float.MaxValue; Vector3[] tc = new Vector3[4];
            foreach (ToggleEffects te in v.m.tabs)
            {
                if (te == null || !te.gameObject.activeInHierarchy) continue;
                RectTransform trt = te.transform as RectTransform; if (trt == null) continue;
                trt.GetWorldCorners(tc);
                l = Mathf.Min(l, tc[0].x); r = Mathf.Max(r, tc[2].x); b = Mathf.Min(b, tc[0].y);
            }
            if (r > l + 20f && b > cc[0].y && b < cc[1].y)
            {
                float gap = screenH * 0.012f;
                top = new Vector3(l, b - gap, c[1].z);
                float sbw = 0f;
                if (v.sr.verticalScrollbar != null) sbw = (v.sr.verticalScrollbar.transform as RectTransform).rect.width * Mathf.Abs(v.vr.lossyScale.x) + 6f * Mathf.Abs(v.vr.lossyScale.x);
                wW = Mathf.Max(r - l - sbw, 40f);
            }
        }
        top.y = Mathf.Min(top.y, cc[1].y - screenH * 0.05f);                        // never above the screen
        float hW = Mathf.Max(top.y - cc[0].y - screenH * 0.04f, screenH * 0.25f);
        float sx = Mathf.Abs(v.vr.lossyScale.x) > 1e-6f ? Mathf.Abs(v.vr.lossyScale.x) : 1f, sy = Mathf.Abs(v.vr.lossyScale.y) > 1e-6f ? Mathf.Abs(v.vr.lossyScale.y) : 1f;
        v.vr.anchorMin = v.vr.anchorMax = new Vector2(0.5f, 0.5f); v.vr.pivot = new Vector2(0f, 1f);
        Vector2 sd = new Vector2(wW / sx, hW / sy);
        if ((v.vr.sizeDelta - sd).sqrMagnitude > 0.25f) v.vr.sizeDelta = sd;
        if ((v.vr.position - top).sqrMagnitude > 0.01f) v.vr.position = top;
        if (v.sr.verticalScrollbar != null)
        {
            RectTransform sbr = v.sr.verticalScrollbar.GetComponent<RectTransform>();
            if (!sbr.gameObject.activeSelf) sbr.gameObject.SetActive(true);
            sbr.anchorMin = sbr.anchorMax = new Vector2(0.5f, 0.5f); sbr.pivot = new Vector2(0f, 1f);
            sbr.sizeDelta = new Vector2(sbr.sizeDelta.x, hW / sy);
            sbr.position = top + new Vector3(wW + 6f * sx, 0f, 0f);
        }
        if (placeLogs < 3 && Time.frameCount % 30 == 0) { placeLogs++; Log("persona description: view at " + (top.y - cc[0].y).ToString("0") + " of " + screenH.ToString("0") + ", " + (wW / sx).ToString("0") + "x" + (hW / sy).ToString("0")); }
    }

    static void DescOut(DescView v)
    {
        try
        {
            Text t = v.t; RectTransform tr = t.rectTransform;
            if (v.slot != null) { UnityEngine.Object.Destroy(v.slot.gameObject); v.slot.SetParent(null, false); v.slot = null; }
            tr.SetParent(v.par, false); tr.SetSiblingIndex(v.sib);
            tr.anchorMin = v.aMin; tr.anchorMax = v.aMax; tr.pivot = v.piv; tr.anchoredPosition = v.pos; tr.sizeDelta = v.size;
            t.verticalOverflow = v.vo; t.resizeTextForBestFit = v.fit;
            LayoutElement le = t.GetComponent<LayoutElement>(); if (le != null) le.ignoreLayout = v.leIgnore;
            ContentSizeFitter f = t.GetComponent<ContentSizeFitter>();
            if (f != null) { if (v.hadFitter) { f.verticalFit = v.fv; f.horizontalFit = v.fh; } else f.enabled = false; }
            if (v.vp != null) v.vp.SetActive(false);
            if (v.sr != null && v.sr.verticalScrollbar != null) v.sr.verticalScrollbar.gameObject.SetActive(false);
            if (v.m.perksSection != null && v.m.unitDescriptionGroup != null && v.m.unitDescriptionGroup.activeInHierarchy) { v.m.perksSection.SetActive(true); if (v.m.listTitleGroup != null) v.m.listTitleGroup.SetActive(true); }
            if (v.sr != null) v.sr.content = null;
            v.inside = false;
            LayoutRebuilder.MarkLayoutForRebuild(tr);
        }
        catch (Exception e) { Debug.LogError("[Personae] persona desc restore: " + e); }
    }
}
