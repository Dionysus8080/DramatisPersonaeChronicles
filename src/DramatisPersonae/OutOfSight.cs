using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

// v219 only a stealthed (veiled) character follows these rules; out of stealth everyone is seen as the game sees them.
//  - A legend searches for a veiled foe only within half his own sight (VeilSight.PersonaSpots), once every round, so a
//    long-sighted one such as Kratch searches further out than anybody else.
//  - What the player sees is warband-wide, as the game's own sight is: a veiled enemy shows while at least one of the
//    player's warriors has glimpsed him this round. When none has, his figure and his place on the ladder vanish again
//    ("?"): the game otherwise remembers a spotted foe for the whole battle. Only the warriors who glimpsed him may act
//    against him (HiddenFrom). Re-checked at every unit's turn start.
public static partial class DramatisPersonae
{
    static bool OosInReach(UnitController viewer, UnitController target, out float d)
    {
        d = (((Component)viewer).transform.position - ((Component)target).transform.position).magnitude;
        return d <= viewer.unit.ViewDistance * CODE["stealth_keep_range"].lo / 100f;
    }

    // ---- what the player sees: MissionManager.CheckFoWVisibility end / RefreshFoWTargetMoving end
    static FieldInfo oosSpotted;
    public static void OosFoW(UnitController viewer, MapImprint imprint)
    {
        try
        {
            if (imprint == null || viewer == null) return;
            UnitController t = imprint.UnitCtrlr;
            if (!OosApplies(t)) return;
            if (HiddenFrom(viewer, t)) imprint.RemoveViewer(viewer);
            OosLadder(t);
        }
        catch { }
    }
    public static void OosFoWTarget(UnitController t)
    {
        try
        {
            if (!OosApplies(t)) return;
            WarbandController w = PandoraSingleton<MissionManager>.Instance.GetMyWarbandCtrlr();
            if (w == null) return;
            for (int i = 0; i < w.unitCtrlrs.Count; i++)
                if (w.unitCtrlrs[i] != null && HiddenFrom(w.unitCtrlrs[i], t)) t.Imprint.RemoveViewer(w.unitCtrlrs[i]);
            OosLadder(t);
        }
        catch { }
    }
    static bool OosApplies(UnitController t)
    {
        return t != null && t.unit != null && t.Imprint != null && !t.IsPlayed() && t.unit.Status != UnitStateId.OUT_OF_ACTION
            && !t.Imprint.alwaysVisible && IsShadowed(t.unit) && !HasFile(PersonaDir + "disable_veil_sight.txt");
    }
    static void OosLadder(UnitController t)
    {
        if (t.Imprint.Viewers.Count > 0) return;
        if (oosSpotted == null) oosSpotted = typeof(UnitController).GetField("hasBeenSpotted", BindingFlags.Instance | BindingFlags.NonPublic);
        if (oosSpotted == null || !(bool)oosSpotted.GetValue(t)) return;
        oosSpotted.SetValue(t, false);
        PandoraSingleton<MissionManager>.Instance.resendLadder = true;
        Log("veil: " + t.unit.Name + " (enemy) is lost to the warband again");
        CLog(CN(t) + " melts back into the shadows. Nobody has eyes on him.", t);
    }
    static void OosTurnStart()
    {
        try
        {
            MissionManager mm = PandoraSingleton<MissionManager>.Instance;
            List<UnitController> all = mm.GetAllAliveUnits();
            for (int i = 0; i < all.Count; i++)
                if (OosApplies(all[i])) mm.RefreshFoWTargetMoving(all[i]);
        }
        catch { }
    }
}
