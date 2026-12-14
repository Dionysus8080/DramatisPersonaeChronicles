// v258: the curse line on a spell's card names the power that answers a slip, per caster.
// Shared registry (any volume adds its own rows): skill-name prefix -> text key. Other casters keep the game's own wording.
using System;
using UnityEngine;

public static partial class DramatisPersonae
{
    public static readonly string[][] CURSE_TITLES =
    {
        new[] { VOL1, "thanquol_", "persona_curse_title_thanquol" },
        new[] { VOL1, "skrolk_",   "persona_curse_title_skrolk" },
    };

    public static void SpellCurseTitle(SpellDescModule m, SkillData d)
    {
        try
        {
            SkillCardTidy(m, d);   // v260
            if (m == null || d == null || m.curseTitle == null || HasFile(PersonaDir + "disable_curse_titles.txt")) return;
            string n = d.Name ?? "";
            foreach (string[] r in CURSE_TITLES)
                if (n.StartsWith(r[1], StringComparison.Ordinal))
                {
                    LocalizationManager loc = PandoraSingleton<LocalizationManager>.Instance;
                    if (loc.HasStringId(r[2])) m.curseTitle.text = loc.GetStringById(r[2]);
                    return;
                }
        }
        catch (Exception e) { Debug.LogError("[Personae] curse title: " + e); }
    }

    // v260: a skill card's mastery block shows the mastered version's text. For skills with no separate mastered text
    // (every Persona skill and spell) it repeated the whole card; it is hidden when it says nothing new.
    static string CardText(UnityEngine.UI.Text t) { return t == null ? "" : System.Text.RegularExpressions.Regex.Replace(t.text ?? "", "<[^>]+>|\\s+", ""); }
    // v262: a mastered skill shown as not yet learned takes its text from its unmastered form; Persona skills have none
    // ("skill_desc_none"), e.g. right after a tier change, before the sheet is reopened. The card then shows its own text.
    public static void SkillCardTidy(SkillDescModule m, SkillData d)
    {
        try
        {
            if (m != null && d != null && m.effect != null && (m.effect.text ?? "").Contains("skill_desc_none"))
                m.effect.text = SkillHelper.GetLocalizedDescription(d.Id);
            if (m == null || m.masteryGroup == null || m.masteryEffect == null || !m.masteryGroup.activeSelf) return;
            string me = CardText(m.masteryEffect);
            if (me.Length == 0) return;
            string ef = CardText(m.effect); if (me == ef || ef.Contains(me))
                m.masteryGroup.SetActive(false);
        }
        catch (Exception e) { Debug.LogError("[Personae] skill card: " + e); }
    }
}
