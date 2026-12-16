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
        if (m != ammoMission) { ammoMission = m; ammoShots.Clear(); AmmoLoad(AmmoBattleId(PandoraSingleton<MissionStartData>.Instance.Seed, PandoraSingleton<MissionStartData>.Instance.CurrentMission.missionSave)); }
        string k = AmmoKey(owner.unit.UnitSave); int n; ammoShots.TryGetValue(k, out n); ammoShots[k] = ++n;
        Log(owner.unit.Name + ": warpstone round " + n + " this battle");
        AmmoStore(AmmoBattleId(PandoraSingleton<MissionStartData>.Instance.Seed, PandoraSingleton<MissionStartData>.Instance.CurrentMission.missionSave));
        return n;
    }

    // v347: the count is kept on disk too, under the battle's own seed and map: a battle saved and loaded again (the
    // game restarted in between) still pays for the rounds fired before the save. Cleared once the bill is paid.
    static string AmmoFile { get { return PersonaDir + "ammo_pending.txt"; } }
    static string AmmoBattleId(int seed, MissionSave ms)
    {
        try { return seed + "|" + (ms != null ? ms.mapLayoutId + "|" + ms.mapGameplayId + "|" + ms.deployScenarioMapLayoutId + "|" + ms.mapPosition : "?"); } catch { return seed + "|?"; }
    }
    static void AmmoStore(string battle)
    {
        try
        {
            var l = new List<string> { battle };
            foreach (var kv in ammoShots) l.Add(kv.Value + "\t" + kv.Key);
            System.IO.File.WriteAllLines(AmmoFile, l.ToArray());
        }
        catch (Exception e) { Log("ammo: could not keep the count: " + e.Message); }
    }
    static void AmmoLoad(string battle, bool loose = false)
    {
        try
        {
            if (!System.IO.File.Exists(AmmoFile)) return;
            string[] l = System.IO.File.ReadAllLines(AmmoFile);
            // at the bill the map alone must match (the seed is the battle's, but read from the end data)
            bool same = l.Length > 0 && (l[0] == battle || (loose && l[0].IndexOf('|') > 0 && battle.IndexOf('|') > 0 && l[0].Substring(l[0].IndexOf('|')) == battle.Substring(battle.IndexOf('|'))));
            if (!same) { Log("ammo: a kept count from another battle dropped (" + (l.Length > 0 ? l[0] : "") + " vs " + battle + ")"); System.IO.File.Delete(AmmoFile); return; }
            int total = 0;
            for (int i = 1; i < l.Length; i++)
            {
                int tab = l[i].IndexOf('\t'); int n;
                if (tab > 0 && int.TryParse(l[i].Substring(0, tab), out n)) { string k = l[i].Substring(tab + 1); int had; ammoShots.TryGetValue(k, out had); ammoShots[k] = had + n; total += n; }
            }
            if (total > 0) { Log("ammo: " + total + " warpstone round(s) fired before this battle was saved are still on the bill"); TestSeen("kratch_ammo_reload"); }
        }
        catch (Exception e) { Log("ammo: could not read the kept count: " + e.Message); }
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
            if (ammoMission == 0 && endData != null) AmmoLoad(AmmoBattleId(endData.seed, endData.missionSave), true);   // v347: no round fired since the reload
            Dictionary<string, int> counted = new Dictionary<string, int>(ammoShots); ammoShots.Clear(); ammoMission = 0;
            try { if (System.IO.File.Exists(AmmoFile)) System.IO.File.Delete(AmmoFile); } catch { }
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

    // v368: HideoutCamp.Enter end: a bill whose slide never came (skirmish, max rank) is shown back in the camp
    public static void KratchAmmoLeftover()
    {
        try
        {
            if (ammoBills.Count == 0) return;
            string text = string.Join("\n\n", new List<string>(ammoBills.Values).ToArray()); ammoBills.Clear();
            ConfirmationPopupView pop = PandoraSingleton<HideoutManager>.Instance.messagePopup;
            pop.ShowLocalized(PandoraSingleton<LocalizationManager>.Instance.GetStringById("kratch_ammo_title"), text, null);
            pop.HideCancelButton();
            Log("ammo: bill shown in the camp (no experience slide for him)"); TestSeen("kratch_bill_shown");
        }
        catch (Exception e) { Debug.LogError("[Personae] Kratch ammo leftover popup failed: " + e); }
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
