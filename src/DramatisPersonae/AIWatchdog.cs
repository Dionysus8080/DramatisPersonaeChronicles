// v123: an AI turn that stalls (the v122 test battle: a hidden enemy computed its paths, then waited forever).
// Every AI unit's turn start and action is logged ("[Personae] AI ..."). If the current AI unit neither acts nor moves
// for 40 s the watchdog logs the pathfinding state, frees a stuck navmesh lock, and at 60 s ends that unit's turn.
// personae/disable_ai_watchdog.txt turns it off (logging stays).
using System;
using UnityEngine;

public static partial class DramatisPersonae
{
    static UnitController wdUnit; static float wdLastAct; static Vector3 wdPos; static int wdStage, wdEnded;
    static void WatchdogAction(UnitController owner)
    {
        if (owner == null) return;
        if (owner == wdUnit) wdLastAct = Time.realtimeSinceStartup;
    }
    // v124: the AI remembers its last target (its own and its squad's) and puts it back into its target list past the
    // Shadow Veil filter: an enemy hidden in the veil is forgotten when an AI turn starts
    static void ForgetHidden(UnitController cur)
    {
        AIController ai = cur.AICtrlr;
        if (ai.targetEnemy != null && HiddenFrom(cur, ai.targetEnemy)) { Log("AI " + cur.unit.Name + " loses sight of " + ai.targetEnemy.unit.Name + " (Shadow Veil)"); ai.targetEnemy = null; }
        if (ai.Squad != null && ai.Squad.targetEnemy != null && HiddenFrom(cur, ai.Squad.targetEnemy)) ai.Squad.targetEnemy = null;
    }
    static void AIWatchdog(UnitController uc)
    {
        if (uc == null || !PandoraSingleton<MissionManager>.Exists()) return;
        MissionManager mm = PandoraSingleton<MissionManager>.Instance;
        UnitController cur = mm.GetCurrentUnit();
        if (cur != uc) return;                       // run once per frame, from the current unit's LateUpdate
        nurgleWords = cur.unit != null && IsSkrolk(cur.unit);   // v132
        thanquolWords = cur.unit != null && IsThanquol(cur.unit);   // v259
        float now = Time.realtimeSinceStartup;
        if (cur != wdUnit)
        {
            wdUnit = cur; wdLastAct = now; wdPos = cur.transform.position; wdStage = 0;
            if (cur.AICtrlr != null) { try { ForgetHidden(cur); } catch (Exception e) { Debug.LogError("[Personae] ai forget hidden: " + e); } }
            if (cur.AICtrlr != null && cur.unit != null)
                Log("AI T" + Turn() + " " + cur.unit.Name + " (" + cur.unit.Id + ") turn start, wounds " + Wounds(cur.unit) + ", OP " + cur.unit.CurrentOffensePoints + ", SP " + cur.unit.CurrentStrategyPoints);
            return;
        }
        if (cur.AICtrlr == null) return;
        if ((cur.transform.position - wdPos).sqrMagnitude > 0.0025f) { wdPos = cur.transform.position; wdLastAct = now; wdStage = 0; return; }
        float idle = now - wdLastAct;
        if (idle < 40f) return;
        if (wdStage == 0)
        {
            wdStage = 1;
            string st = "?";
            try { st = "state " + cur.StateMachine.GetActiveStateId() + ", navUpdating " + mm.IsNavmeshUpdating + ", navLock " + mm.lockNavRefresh
                + ", astar scan " + AstarPath.active.isScanning + " queued " + AstarPath.active.IsAnyGraphUpdateQueued + " inProgress " + AstarPath.active.IsAnyGraphUpdateInProgress + " work " + AstarPath.active.IsAnyWorkItemInProgress
                + ", path " + (cur.AICtrlr.currentPath != null) + ", target " + (cur.AICtrlr.targetEnemy != null && cur.AICtrlr.targetEnemy.unit != null ? cur.AICtrlr.targetEnemy.unit.Name : "-")
                + (cur.AICtrlr.targetEnemy != null && cur.AICtrlr.targetEnemy.unit != null && IsShadowed(cur.AICtrlr.targetEnemy.unit) ? " (in Shadow Veil)" : ""); } catch (Exception e) { st += " (" + e.Message + ")"; }
            Log("AI WATCHDOG: " + cur.unit.Name + " idle " + (int)idle + " s: " + st + "; " + FlowState(mm, cur));
            if (CoreOff() || HasFile(PersonaDir + "disable_ai_watchdog.txt")) return;
            if (mm.lockNavRefresh) { mm.lockNavRefresh = false; Log("AI WATCHDOG: released a stuck navmesh lock"); }
            if (cur.AICtrlr.targetEnemy != null && cur.AICtrlr.targetEnemy.unit != null && IsShadowed(cur.AICtrlr.targetEnemy.unit))
            { ForgetHidden(cur); Log("AI WATCHDOG: dropped a target hidden in Shadow Veil"); }
            return;
        }
        if (wdStage == 1 && idle >= 60f)
        {
            wdStage = 2;
            Log("AI WATCHDOG: " + cur.unit.Name + " stuck " + (int)idle + " s: " + FlowState(mm, cur));
            if (CoreOff() || HasFile(PersonaDir + "disable_ai_watchdog.txt")) return;
            wdEnded++;
            int st = cur.StateMachine.GetActiveStateId();
            if (st == 42)
            {
                Log("AI WATCHDOG: ending its turn (" + wdEnded + " this session)");
                try { cur.SendSkill(SkillId.BASE_END_TURN); } catch (Exception e) { Debug.LogError("[Personae] watchdog end turn: " + e); }
            }
            else
            {
                // v130: the v129 test stalled with the unit already Idle (state 9) and an end-turn message that went
                // through but never handed the turn on: finish the turn directly instead of through the message queue
                Log("AI WATCHDOG: unit is in state " + st + ", not under AI control: finishing its turn directly (" + wdEnded + " this session)");
                try
                {
                    if (mm.delayedUnits != null && mm.delayedUnits.Count > 0) { Log("AI WATCHDOG: cleared " + mm.delayedUnits.Count + " unit(s) left waiting on an action"); mm.delayedUnits.Clear(); }
                    if (mm.interruptingUnit != null) { Log("AI WATCHDOG: cleared interrupting unit " + (mm.interruptingUnit.unit != null ? mm.interruptingUnit.unit.Name : "?")); mm.interruptingUnit = null; }
                    cur.StateMachine.ChangeState(39);
                }
                catch (Exception e) { Debug.LogError("[Personae] watchdog finish turn: " + e); }
            }
            wdLastAct = now - 60f;
            return;
        }
        if (wdStage == 2 && idle >= 75f)
        {
            // still the same unit's turn 15 s after ending it: hand the turn to the next unit on the initiative ladder
            wdStage = 3;
            Log("AI WATCHDOG: turn did not pass on: " + FlowState(mm, cur));
            if (CoreOff() || HasFile(PersonaDir + "disable_ai_watchdog.txt")) return;
            try
            {
                int ms = mm.StateMachine.GetActiveStateId();
                if (ms == 8) { Log("AI WATCHDOG: the mission is in its end-of-battle state, leaving it alone"); return; }
                if (ms != 5 && ms != 6) Log("AI WATCHDOG: mission flow state " + ms + " (expected 5 or 6)");
                if (cur.StateMachine.GetActiveStateId() != 9) cur.StateMachine.ChangeState(9);
                Log("AI WATCHDOG: passing the turn to the next unit");
                mm.SelectNextLadderUnit();
            }
            catch (Exception e) { Debug.LogError("[Personae] watchdog next unit: " + e); }
        }
    }
    static string FlowState(MissionManager mm, UnitController cur)
    {
        string s = "?";
        try
        {
            s = "unit state " + cur.StateMachine.GetActiveStateId() + ", mission state " + mm.StateMachine.GetActiveStateId()
              + ", turn started " + cur.TurnStarted + ", game finished " + mm.gameFinished
              + ", waiting units " + (mm.delayedUnits != null ? mm.delayedUnits.Count : -1)
              + ", interrupting " + (mm.interruptingUnit != null && mm.interruptingUnit.unit != null ? mm.interruptingUnit.unit.Name : "-")
              + ", ladder " + mm.CurrentLadderIdx + "/" + mm.InitiativeLadder.Count + ", OP " + cur.unit.CurrentOffensePoints + ", SP " + cur.unit.CurrentStrategyPoints;
        }
        catch (Exception e) { s += " (" + e.Message + ")"; }
        return s;
    }
}
public static partial class DramatisPersonae
{
    static void AIActionLog(ActionStatus action, UnitController owner)
    {
        if (owner == null || owner.AICtrlr == null || owner.unit == null || action == null || action.skillData == null) return;
        if (PKey(owner.unit) != null) return;     // personae are in the BATTLE lines already
        UnitController t = owner.defenderCtrlr;
        Log("AI T" + Turn() + " " + owner.unit.Name + " uses " + action.skillData.Name + " -> " + (t != null && t.unit != null && t != owner ? t.unit.Name : "-"));
    }
}
