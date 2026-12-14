using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// v140: the combat stats panel only has 10 offense-point pills; Personae can reach 11+.
// Clone the last pill so the vanilla loop draws every point.
public static partial class DramatisPersonae
{
    static float opBarNext;
    static int opBarLogs;
    static void OpBarTick()
    {
        if (Time.unscaledTime < opBarNext) return;
        opBarNext = Time.unscaledTime + 0.5f;
        var ctrls = UnityEngine.Object.FindObjectsOfType<UIUnitCombatStatsController>();
        for (int c = 0; c < ctrls.Length; c++) OpBarGrow(ctrls[c], 12);
    }

    static void OpBarGrow(UIUnitCombatStatsController ui, int want)
    {
        List<Image> l = ui.offensePoints;
        if (l == null || l.Count < 2 || l.Count >= want) return;
        Image prev = l[l.Count - 2], last = l[l.Count - 1];
        if (prev == null || last == null) return;
        Transform par = last.transform.parent;
        bool laid = par != null && par.GetComponent<LayoutGroup>() != null;
        RectTransform pr = prev.rectTransform, lr = last.rectTransform;
        Vector2 step = lr.anchoredPosition - pr.anchoredPosition;
        Vector3 wstep = lr.localPosition - pr.localPosition;
        while (l.Count < want)
        {
            Image src = l[l.Count - 1];
            GameObject go = (GameObject)UnityEngine.Object.Instantiate(src.gameObject); go.transform.SetParent(par, false);
            go.name = src.gameObject.name + "_x" + l.Count;
            go.transform.SetSiblingIndex(src.transform.GetSiblingIndex() + 1);
            Image img = go.GetComponent<Image>();
            if (!laid)
            {
                RectTransform r = img.rectTransform;
                r.anchoredPosition = src.rectTransform.anchoredPosition + step;
                if (step == Vector2.zero) r.localPosition = src.transform.localPosition + wstep;
            }
            img.enabled = false;
            l.Add(img);
        }
        if (opBarLogs++ < 4) Log("op bar: grown to " + l.Count + " pills (layout group: " + laid + ", step " + step + ")");
    }
}
