using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    // v123: in battle the game merges every body part into one atlased mesh (SkinnedMeshCombiner.MergeNoAtlas), which
    // keeps only one material per part and throws away the separate renderers our looks are applied to (Boneripper's
    // kit, Snikch's tail blade, Skrolk's sores, Kratch's goggles, Thanquol's cloth). For the Personae we skip the merge
    // and build them exactly as the hideout does: LOD0 parts only, dressed, then the game's own post-process.
    // Hooked at the start of UnitController.MissionBodyPartsLoaded: true = handled, skip the vanilla merge.
    static bool battleDressFailed;
    public static bool PersonaMissionBody(UnitController uc)
    {
        if (battleDressFailed || uc == null || uc.unit == null) return false;
        Unit u = uc.unit;
        if (!(IsSnikch(u) || IsThanquol(u) || IsBoneripper(u) || IsSkrolk(u) || IsKratch(u))) return false;
        if (HasFile(PersonaDir + "disable_battle_dress.txt")) return false;
        SkinnedMeshCombiner smc = uc.GetComponent<SkinnedMeshCombiner>();
        if (smc == null || smc.smRenderers == null) return false;
        int dropped = 0;
        try
        {
            List<SkinnedMeshRenderer> keep = new List<SkinnedMeshRenderer>();
            foreach (SkinnedMeshRenderer r in smc.smRenderers)
            {
                if (r == null) continue;
                if (r.name.Contains("_LOD") && !r.name.Contains("LOD0"))
                {
                    GameObject g = r.gameObject;
                    foreach (BodyPart bp in u.bodyParts.Values) if (bp != null && bp.relatedGO != null) bp.relatedGO.Remove(g);
                    g.SetActive(false);
                    g.transform.SetParent(null);
                    UnityEngine.Object.Destroy(g);
                    dropped++;
                }
                else keep.Add(r);
            }
            smc.smRenderers.Clear(); smc.smRenderers.AddRange(keep);
        }
        catch (Exception e) { battleDressFailed = true; Debug.LogError("[Personae] battle dress (lod) failed, using the merge: " + e); return false; }
        try { OnBodyPartsDone(uc); } catch (Exception e) { Debug.LogError("[Personae] battle dress failed: " + e); }
        // v127: Snikch's rig is made posable here, while the battle loads (as Kratch's is), never during a turn: doing it
        // mid-turn rebinds his animator out of step with the game and he could not move
        if (IsSnikch(u) && !saFailed && !(System.IO.File.Exists(PersonaDir + "disable_stab_arms.txt") && System.IO.File.Exists(PersonaDir + "disable_tail_carry.txt")))
        { try { if (!SnikchDeopt(uc)) saFailed = true; } catch (Exception e) { saFailed = true; Debug.LogError("[Personae] snikch rig: " + e); } }
        // v277: Thanquol and Skrolk for their casting poses
        if ((IsThanquol(u) || IsSkrolk(u)) && CastPoseOn(u))
        { try { CastDeopt(uc); } catch (Exception e) { cpOff.Add(CpKey(u)); Debug.LogError("[Personae] cast pose rig: " + e); } }
        // v307: Boneripper's real bones for his lower arms, made posable here too, never mid-turn
        if (IsBoneripper(u) && !brBonesOff)
        { try { BrEnsureBones(uc, true); } catch (Exception e) { brBonesOff = true; Debug.LogError("[Personae] Boneripper bones: " + e); } }
        try { if (uc.animator != null) uc.animator.Rebind(); } catch (Exception) { }
        uc.MissionInitPostProcess();
        Log("battle dress: " + u.Name + " kept " + smc.smRenderers.Count + " part(s) unmerged, dropped " + dropped + " far LOD(s)");
        return true;
    }
}
