using System;
using UnityEngine;

// v181 Long Barrel: Kratch sights down the jezzail, so he sees and shoots from its muzzle, about a metre ahead of
// his body, not from between his ears. Leaning the barrel past a parapet, a window frame or a roof edge is enough.
// The game's line-of-sight rays (to see, to target, to work out cover) all start in one place; for Kratch that start
// point is moved out along the barrel towards the target, never through a wall.
public static partial class DramatisPersonae
{
    public const float LONG_BARREL_REACH = 1.1f;
    static bool lbFailed; static int lbLogs;
    public static Vector3 KratchMuzzleSrc(UnitController uc, Vector3 raySrc, TargetData td)
    {
        if (lbFailed) return raySrc;
        try
        {
            if (uc == null || uc.unit == null || td == null || td.unitCtrlr == null) return raySrc;
            Item wpn = uc.unit.Items != null && (int)uc.unit.ActiveWeaponSlot < uc.unit.Items.Count ? uc.unit.Items[(int)uc.unit.ActiveWeaponSlot] : null;
            MuzzleDef md;
            if (wpn == null || !MUZZLES.TryGetValue(B((int)wpn.Id), out md)) return raySrc;   // v246: any user of a MUZZLES weapon
            Vector3 dir = td.unitCtrlr.transform.position - raySrc; dir.y = 0f;
            if (dir.sqrMagnitude < 0.04f) return raySrc;
            dir.Normalize();
            float reach = md.reach;
            RaycastHit h;
            if (Physics.Raycast(raySrc, dir, out h, reach + 0.15f, LayerMaskManager.rangeTargetMaskNoChar)) reach = Mathf.Max(0f, h.distance - 0.15f);
            Vector3 src = raySrc + dir * reach;
            // logged and told in the combat log only when it is the barrel that wins him the sight on his own turn
            if (reach > 0.3f && uc == PandoraSingleton<MissionManager>.Instance.GetCurrentUnit() && TeamOf(uc) != TeamOf(td.unitCtrlr))
            {
                Vector3 aim = td.unitCtrlr.transform.position + Vector3.up * 1.0f;
                bool eyeBlocked = Physics.Linecast(raySrc, aim, LayerMaskManager.rangeTargetMaskNoChar);
                bool muzzleClear = !Physics.Linecast(src, aim, LayerMaskManager.rangeTargetMaskNoChar);
                if (eyeBlocked && muzzleClear && !HiddenFrom(uc, td.unitCtrlr))
                {
                    if (lbLogs++ < 20) Log("long barrel: " + uc.unit.Name + " sights " + td.unitCtrlr.unit.Name + " past the cover from the muzzle (" + reach.ToString("0.0") + " m out)");
                    CLogTurn(CN(uc) + " leans the long barrel past the stonework and sights " + CN(td.unitCtrlr) + ": " + CF("Long Barrel") + ".", uc, td.unitCtrlr);
                }
            }
            return src;
        }
        catch (Exception e) { lbFailed = true; Debug.LogError("[Personae] long barrel: " + e); return raySrc; }
    }
}
