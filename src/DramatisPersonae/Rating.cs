// v200: a Persona's rating follows his legend. The game rates a unit by type, rank, characteristics, skills and gear,
// so a Persona rated like a strong common hero although he fights like several. The AI builds its warbands, and the
// game rates mission difficulty, from these numbers, so the rating sets how hard the opposition comes.
// Rule (for every Persona, present and future): his worth W = how many maxed vanilla heroes he equals in a fight,
// from tools/rating_model.py (Lanchester: sqrt of offence-plus-support x durability, both against a maxed vanilla
// hero). His legend factor L (rating_x_*, x100) = W x a vanilla hero's rating / his own base rating at level 10, so
// his rating reads as W heroes. His rating is the game's own rating x (1 + (L - 1) x tier power): x1 at no power,
// x L at the height of his legend (Power Fantasy, level 10). Lite stops at the Lite tiers' power.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    static readonly Dictionary<int, string> RATING_KEY = new Dictionary<int, string>
    { { CLASS_SNIKCH, "rating_x_snikch" }, { CLASS_THANQUOL, "rating_x_thanquol" }, { CLASS_BONERIPPER, "rating_x_boneripper" },
      { CLASS_SKROLK, "rating_x_skrolk" }, { CLASS_KRATCH, "rating_x_kratch" } };
    public static float LegendFactor(int cls)
    {
        string k; return RATING_KEY.TryGetValue(cls, out k) ? CODE[k].lo / 100f : 1f;
    }
    static int ratingLogs;
    // Unit.GetRating return
    public static int PersonaRating(int r, Unit u)
    {
        try
        {
            if (u == null || !IsPersona(u) || HasFile(PersonaDir + "disable_rating.txt")) return r;
            float m = 1f + (LegendFactor((int)u.Id) - 1f) * PersonaPower(u);
            int nr = Mathf.RoundToInt(r * Mathf.Max(1f, m));
            if (ratingLogs++ < 10) Log("rating: " + u.Name + " " + r + " x" + m.ToString("0.00") + " = " + nr + (LiteFor(u) ? " (lite)" : ""));
            return nr;
        }
        catch { return r; }
    }

    // v237: WarbandSlotPlacementModule.Set start. The deploy screen of a campaign mission (and of the warband screen) is
    // given no rating range, so the game's default ceiling of 9999 applies, and a warband of legends, rated as the
    // legends they are, outgrows it and can no longer launch. A lobby's own ceiling comes from its list (at most 5000) and
    // is kept: only the default goes.
    static bool capLogged;
    public static int PersonaRatingCap(int ratingMax)
    {
        if (ratingMax != 9999) return ratingMax;
        if (!capLogged) { capLogged = true; Log("deploy screen: no lobby, so no rating ceiling (the game's default 9999 lifted)"); }
        return int.MaxValue;
    }
}
