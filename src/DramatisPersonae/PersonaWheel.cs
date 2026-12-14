// v164: the hideout skill wheel has five slots per ring, so a Persona's sixth skill or spell was never shown (and ours,
// added last, were the ones cut: Snikch's Shadow Stab, Thanquol's and Skrolk's spells, Skrolk's passives).
//  - Personae keep their own skills and spells first in every list (PersonaOrder, from the save sync), so whatever
//    the space, the unique ones show.
//  - While a Persona is on the wheel, extra columns of slots are added outward from each ring, as many as his lists
//    need; unused extra slots are hidden. For anyone else the wheel goes back to the game's five, so ordinary heroes
//    keep the game's own skill limits (the learn check counts the wheel's slots).
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    const float WHEEL_COLUMN = 80f;
    static int wheelBaseA = -1, wheelBaseP = -1;
    static readonly List<SkillWheelSlot> wheelExtra = new List<SkillWheelSlot>();
    static int wheelLogs;

    static void WheelReset(SkillsWheelModule m)
    {
        foreach (SkillWheelSlot s in wheelExtra)
        {
            if (s == null) continue;
            m.activeSkills.Remove(s); m.passiveSkills.Remove(s);
            UnityEngine.Object.Destroy(s.gameObject);
        }
        wheelExtra.Clear();
    }
    static void WheelGrow(List<SkillWheelSlot> list, int baseN, int need, float dir)
    {
        if (baseN <= 0 || need <= baseN) return;
        int cols = (need + baseN - 1) / baseN;
        for (int c = 1; c < cols; c++)
            for (int i = 0; i < baseN; i++)
            {
                SkillWheelSlot src = list[i];
                GameObject go = UnityEngine.Object.Instantiate(src.gameObject);
                Transform t = go.transform, st = src.transform;
                t.SetParent(st.parent, false);
                t.localScale = st.localScale; t.localRotation = st.localRotation;
                t.localPosition = st.localPosition + new Vector3(dir * WHEEL_COLUMN * c, 0f, 0f);
                SkillWheelSlot ns = go.GetComponent<SkillWheelSlot>();
                list.Add(ns); wheelExtra.Add(ns);
            }
    }

    // hook: start of SkillsWheelModule.ShowSkills / ShowSpells
    public static void PersonaWheelPrep(SkillsWheelModule m, bool spells)
    {
        try
        {
            if (m == null) return;
            if (wheelBaseA < 0) { wheelBaseA = m.activeSkills.Count; wheelBaseP = m.passiveSkills.Count; }
            WheelReset(m);
            if (!PandoraSingleton<HideoutManager>.Exists() || PandoraSingleton<HideoutManager>.Instance.currentUnit == null) return;
            Unit u = PandoraSingleton<HideoutManager>.Instance.currentUnit.unit;
            if (spells) { try { HideoutItemSpells(u); } catch (Exception e) { Debug.LogError("[Personae] item spells (hideout): " + e); } }   // v172
            if (!IsPersona(u) && !(spells && AnyItemSpells(u))) return;   // v172: the wheel grows for item-granted spells too
            int needA = (spells ? u.Spells.Count : u.ActiveSkills.Count) + (u.UnitSave.skillInTrainingId != 0 ? 1 : 0);
            int needP = spells ? 0 : u.PassiveSkills.Count;
            WheelGrow(m.activeSkills, wheelBaseA, needA, -1f);   // active ring sits left: grow outward to the left
            if (!spells) WheelGrow(m.passiveSkills, wheelBaseP, needP, 1f);   // passive ring sits right
            if (wheelExtra.Count > 0 && wheelLogs++ < 10) Log("skill wheel: " + wheelExtra.Count + " extra slot(s) for " + u.Name + (spells ? " (spells)" : ""));
        }
        catch (Exception e) { Debug.LogError("[Personae] skill wheel: " + e); }
    }

    // hook: end of ShowSkills / ShowSpells: extra slots that hold nothing are hidden (no empty "learn" slots)
    public static void PersonaWheelTidy(SkillsWheelModule m, bool spells)
    {
        try
        {
            if (m == null || wheelExtra.Count == 0) return;
            Unit u = PandoraSingleton<HideoutManager>.Instance.currentUnit.unit;
            int nA = spells ? u.Spells.Count : u.ActiveSkills.Count, nP = u.PassiveSkills.Count;
            if (u.UnitSave.skillInTrainingId != 0) nA++;
            for (int i = 0; i < m.activeSkills.Count; i++) if (wheelExtra.Contains(m.activeSkills[i])) m.activeSkills[i].gameObject.SetActive(i < nA);
            for (int i = 0; i < m.passiveSkills.Count; i++) if (wheelExtra.Contains(m.passiveSkills[i])) m.passiveSkills[i].gameObject.SetActive(!spells && i < nP);
        }
        catch (Exception e) { Debug.LogError("[Personae] skill wheel tidy: " + e); }
    }

    // Personae: their own skills and spells first (save lists)
    static bool PersonaOrder(List<SkillId> l, PersonaDef p)
    {
        if (l == null || l.Count < 2) return false;
        List<SkillId> mine = new List<SkillId>(), rest = new List<SkillId>();
        foreach (SkillId s in l) (Array.IndexOf(p.skills, B((int)s)) >= 0 ? mine : rest).Add(s);   // (save: duplicates kept, they count for skill points)
        mine.AddRange(rest);
        bool same = true;
        for (int i = 0; same && i < l.Count; i++) same = l[i] == mine[i];
        if (same) return false;
        l.Clear(); l.AddRange(mine);
        return true;
    }
    // same for a live unit's lists
    static void PersonaOrderLive(List<SkillData> l, PersonaDef p)
    {
        if (l == null || l.Count < 2) return;
        List<SkillData> mine = new List<SkillData>(), rest = new List<SkillData>();
        foreach (SkillData s in l)
        {
            if (s == null) continue;
            if (mine.Exists(x => x.Id == s.Id) || rest.Exists(x => x.Id == s.Id)) continue;
            (Array.IndexOf(p.skills, B((int)s.Id)) >= 0 ? mine : rest).Add(s);
        }
        mine.AddRange(rest);
        l.Clear(); l.AddRange(mine);
    }
}
