// v390 (Core): the game's Unit.ClearInjuries empties a warrior's injuries but marks him as owing treatment. Paying for
// treatment then reads his last injury from the empty list and throws: the "pay for treatment" popup hangs until the tab
// changes. On entering the camp, any warrior who owes treatment but carries no injury is marked as treated (nothing to pay).
using System;
using UnityEngine;

public static partial class DramatisPersonae
{
    public static void TreatmentRepair()
    {
        try
        {
            HideoutManager hm = PandoraSingleton<HideoutManager>.Instance;
            if (hm == null || hm.WarbandCtrlr == null || hm.WarbandCtrlr.Units == null) return;
            int n = 0;
            foreach (Unit u in hm.WarbandCtrlr.Units)
            {
                if (u == null || u.UnitSave == null || u.UnitSave.injuryPaid) continue;
                if (u.UnitSave.injuries != null && u.UnitSave.injuries.Count > 0) continue;
                u.UnitSave.injuryPaid = true; u.UnitSave.injuredTime = 0; n++;
                Log("treatment repair: " + u.Name + " owed treatment with no injury: marked as treated");
            }
            if (n > 0) { TestSeen("treatment_repair"); }
        }
        catch (Exception e) { Debug.LogError("[Personae] treatment repair: " + e); }
    }
}
