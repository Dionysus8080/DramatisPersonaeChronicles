using System;
using UnityEngine;

// v205: the game marks a unit that springs an Overwatch or Ambush as the "interrupting" unit, and only clears the mark
// when that unit's own flow starts again (StartMove) or a new turn begins. While the mark is set, every action of every
// other unit is unavailable. If the interrupter is taken out of action first (a Persona cuts him down in the very
// charge he tried to stop), the mark never clears: the active unit can neither act nor end his turn. Clear it then.
public static partial class DramatisPersonae
{
    static int interruptGuardLogs;
    public static void InterruptGuard()
    {
        try
        {
            if (CoreOff()) return;   // v309: a Core fix
            MissionManager mm = PandoraSingleton<MissionManager>.Instance;
            if (mm == null) return;
            UnitController iu = mm.interruptingUnit;
            if ((object)iu == null) return;
            bool gone = iu == null || iu.unit == null || iu.unit.Status == UnitStateId.OUT_OF_ACTION;
            if (!gone) return;
            mm.interruptingUnit = null;
            if (interruptGuardLogs++ < 10) Log("interrupt guard: the interrupter " + (iu != null && iu.unit != null ? iu.unit.Name : "?") + " is out of action; the flow is freed");
        }
        catch { }
    }
}
