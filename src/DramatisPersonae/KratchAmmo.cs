// v108: Gloomsting's special rounds are ground from the warband's own warpstone.
// v109: only Warpfire Shot and Overcharged Round are counted (plain shots are free), during the battle. Back at the hideout, once the
// mission's haul is in the stash (Progressor.EndGameWarbandProgress end), the bill is paid: one wyrdstone fragment per
// shot, then shards and clusters broken down (the rest comes back as fragments), and anything still owed in gold at a
// fragment's price. The bill is shown on Kratch's experience slide (EndGameXPModule.Set end).
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    const int WYRD_FRAGMENT = 130, WYRD_SHARD = 208, WYRD_CLUSTER = 209;
    const int SHARD_FRAGMENTS = 5, CLUSTER_FRAGMENTS = 15, FRAGMENT_GOLD = 5;
    // v246: counted per shooter (any user of an AMMO skill, Mechanics.cs); one bill per shooter, on his own slide
    static readonly Dictionary<string, int> ammoShots = new Dictionary<string, int>();
    static int ammoMission;                                                             // which battle (MissionManager instance)
    static readonly Dictionary<string, string> ammoBills = new Dictionary<string, string>();   // shooter -> popup text
    static string AmmoKey(UnitSave us) { return us == null || us.stats == null ? "" : us.stats.id + "|" + (us.stats.overrideName ?? "") + "|" + (us.stats.name ?? ""); }

    // from KratchActivate: a Warpfire Shot or Overcharged Round by the player's own Kratch
    static int CountAmmo(UnitController owner)
    {
        if (owner == null || !owner.IsPlayed()) return 0;
        int m = PandoraSingleton<MissionManager>.Instance.GetInstanceID();
        if (m != ammoMission) { ammoMission = m; ammoShots.Clear(); }
        string k = AmmoKey(owner.unit.UnitSave); int n; ammoShots.TryGetValue(k, out n); ammoShots[k] = ++n;
        Log(owner.unit.Name + ": warpstone round " + n + " this battle");
        return n;
    }

    static int ChestCount(Chest c, int id)
    {
        int n = 0;
        foreach (ItemSave s in c.GetItems()) if (s != null && s.id == id) n += s.amount;
        return n;
    }
    static int ChestTake(Chest c, int id, int want)
    {
        int took = 0;
        List<ItemSave> l = new List<ItemSave>(c.GetItems());
        foreach (ItemSave s in l)
        {
            if (took >= want) break;
            if (s == null || s.id != id || s.amount <= 0) continue;
            int q = Math.Min(s.amount, want - took);
            if (c.RemoveItem(s, q)) took += q;
        }
        return took;
    }

    // Progressor.EndGameWarbandProgress end
    public static void KratchAmmoBill(MissionEndDataSave endData, Warband warband)
    {
        BattleSummary();   // v122
        try
        {
            ammoBills.Clear();
            Dictionary<string, int> counted = new Dictionary<string, int>(ammoShots); ammoShots.Clear(); ammoMission = 0;
            if (counted.Count == 0) { Log("ammo: no warpstone rounds fired this battle, nothing to pay"); return; }
            if (endData == null || endData.units == null) { Log("ammo: " + counted.Count + " shooter(s) counted but no end-of-battle units, bill skipped"); return; }
            int billed = 0;
            foreach (MissionEndUnitSave eu in endData.units)
            {
                int shots;
                if (eu == null || !eu.isPlayed || !counted.TryGetValue(AmmoKey(eu.unitSave), out shots) || shots <= 0) continue;
                ammoBills[AmmoKey(eu.unitSave)] = AmmoBill(shots); billed++;
            }
            if (billed < counted.Count) Log("ammo: " + (counted.Count - billed) + " shooter(s) counted but not found among the returning units (" + string.Join(", ", new List<string>(counted.Keys).ToArray()) + ")");
        }
        catch (Exception e) { Debug.LogError("[Personae] ammo bill failed: " + e); }
    }
    static string AmmoBill(int shots)
    {
            WarbandChest chest = PandoraSingleton<HideoutManager>.Instance.WarbandChest;
            int owed = shots;
            int had = ChestCount(chest, WYRD_FRAGMENT), hadS = ChestCount(chest, WYRD_SHARD), hadC = ChestCount(chest, WYRD_CLUSTER), hadG = chest.GetGold();
            int frags = ChestTake(chest, WYRD_FRAGMENT, owed); owed -= frags;
            int shards = 0, clusters = 0, change = 0;
            while (owed > 0 && ChestTake(chest, WYRD_SHARD, 1) == 1) { shards++; int use = Math.Min(owed, SHARD_FRAGMENTS); owed -= use; change += SHARD_FRAGMENTS - use; }
            while (owed > 0 && ChestTake(chest, WYRD_CLUSTER, 1) == 1) { clusters++; int use = Math.Min(owed, CLUSTER_FRAGMENTS); owed -= use; change += CLUSTER_FRAGMENTS - use; }
            if (change > 0) chest.AddItem((ItemId)WYRD_FRAGMENT, ItemQualityId.NORMAL, RuneMarkId.NONE, RuneMarkQualityId.NONE, AllegianceId.NONE, change, false);
            int gold = 0;
            if (owed > 0) { gold = Math.Min(owed * FRAGMENT_GOLD, chest.GetGold()); if (gold > 0) chest.RemoveGold(gold); }

            LocalizationManager loc = PandoraSingleton<LocalizationManager>.Instance;
            List<string> paid = new List<string>();
            if (frags > 0) paid.Add(loc.GetStringById("kratch_ammo_fragments", frags.ToString()));
            if (shards > 0) paid.Add(loc.GetStringById("kratch_ammo_shards", shards.ToString()));
            if (clusters > 0) paid.Add(loc.GetStringById("kratch_ammo_clusters", clusters.ToString()));
            if (change > 0) paid.Add(loc.GetStringById("kratch_ammo_change", change.ToString()));
            if (gold > 0) paid.Add(loc.GetStringById("kratch_ammo_gold", gold.ToString()));
            string body = loc.GetStringById(gold > 0 ? "kratch_ammo_desc_gold" : (paid.Count == 0 ? "kratch_ammo_desc_free" : "kratch_ammo_desc"));
            string bill = "<color=#ffcc5fff>" + loc.GetStringById("kratch_ammo_shots", shots.ToString()) + "</color>\n"
                     + (paid.Count > 0 ? string.Join("\n", paid.ToArray()) + "\n" : "") + "\n" + body;
            Log("ammo: " + shots + " shots, paid " + frags + " fragments, " + shards + " shards, " + clusters + " clusters, change " + change + ", gold " + gold
                + "; stash fragments " + had + " -> " + ChestCount(chest, WYRD_FRAGMENT) + ", shards " + hadS + " -> " + ChestCount(chest, WYRD_SHARD)
                + ", clusters " + hadC + " -> " + ChestCount(chest, WYRD_CLUSTER) + ", gold " + hadG + " -> " + chest.GetGold());
            TestSeen("kratch_bill");
            return bill;
    }

    // EndGameXPModule.Set(endUnit, unit) end: on Kratch's slide
    public static void KratchAmmoPopup(Unit unit)
    {
        try
        {
            string text;
            if (unit == null || !ammoBills.TryGetValue(AmmoKey(unit.UnitSave), out text)) return;
            ammoBills.Remove(AmmoKey(unit.UnitSave));
            ConfirmationPopupView pop = PandoraSingleton<HideoutManager>.Instance.messagePopup;
            pop.ShowLocalized(PandoraSingleton<LocalizationManager>.Instance.GetStringById("kratch_ammo_title"), text, null);
            pop.HideCancelButton();
            Log("ammo: bill shown on " + unit.Name + "'s slide"); TestSeen("kratch_bill_shown");
        }
        catch (Exception e) { Debug.LogError("[Personae] Kratch ammo popup failed: " + e); }
    }
}
