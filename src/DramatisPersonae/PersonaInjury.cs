// v101: Dramatis Personae never die and are never injured, and their gold items are theirs alone.
//  - Progressor.CalculateInjuries start: a Persona taken out of action still rolls, but whatever the roll he walks
//    away with a Full Recovery. A bad roll (anything worse than a light wound) is remembered and, when his injury
//    slide shows, a popup tells how he had already paid to be put back together (persona_saved_* keys).
//  - Unit.AddInjury start: any other injury (faction consequences, hiring) never lands on a Persona.
//  - Gold items are 'undroppable' in the DB (classes/tiers.py), so the game itself refuses to swap them out; tier
//    upgrades clear the slot first. Chest.GetItems never offers one to anybody, and a save of anyone else that holds
//    one loses it.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    static readonly Dictionary<MissionEndUnitSave, InjuryData> personaSaved = new Dictionary<MissionEndUnitSave, InjuryData>();

    static bool BadInjury(InjuryId id) { return id != InjuryId.FULL_RECOVERY && id != InjuryId.LIGHT_WOUND; }

    // true = handled (the caller returns 'alive')
    public static bool PersonaInjuries(Unit u, MissionEndUnitSave endUnit)
    {
        try
        {
            if (!IsPersona(u) || endUnit == null) return false;
            if (LiteFor(u)) { ChronCommit(u, endUnit, null); return false; }   // v199: a Lite Persona is mortal
            endUnit.injuries.Clear();
            if (u.Status == UnitStateId.OUT_OF_ACTION)
            {
                InjuryData rolled = null;
                try { rolled = PandoraSingleton<HideoutManager>.Instance.Progressor.RollInjury(new List<InjuryId>(), u); } catch { }
                endUnit.injuries.Add(PandoraSingleton<DataFactory>.Instance.InitData<InjuryData>((int)InjuryId.FULL_RECOVERY));
                if (rolled != null && BadInjury(rolled.Id)) personaSaved[endUnit] = rolled;
                ChronCommit(u, endUnit, rolled);
                Log("persona " + PERSONAE[(int)u.Id].key + ": out of action, rolled " + (rolled != null ? rolled.Name : "?") + " -> full recovery");
            }
            else ChronCommit(u, endUnit, null);
            return true;
        }
        catch (Exception e) { Debug.LogError("[Personae] persona injuries failed: " + e); return false; }
    }

    // v218: Progressor.CalculateCostofLosing start/end: a lost battle never strips a Persona of the gold items that are his
    // alone (they would only end up in the wagon, where nobody may take them).
    // v220: in Power Fantasy a Persona loses nothing at all, regular items included; a Lite Persona keeps only his gold items.
    static List<Item> costBefore;
    static readonly HashSet<MissionEndUnitSave> openWoundPaid = new HashSet<MissionEndUnitSave>();
    static bool costAll;
    public static void PersonaCostStart(MissionEndUnitSave endUnit)
    {
        costBefore = null;
        try
        {
            if (endUnit == null || endUnit.items == null || endUnit.unitSave == null || endUnit.unitSave.stats == null || !PERSONAE.ContainsKey(endUnit.unitSave.stats.id)) return;
            costBefore = new List<Item>(endUnit.items);
            costAll = !LiteForSave(endUnit.unitSave);
        }
        catch { }
    }
    public static void PersonaCostEnd(MissionEndUnitSave endUnit)
    {
        try
        {
            if (costBefore == null || endUnit == null || endUnit.items == null) return;
            int kept = 0;
            for (int i = 0; i < endUnit.items.Count && i < costBefore.Count; i++)
                if (costBefore[i] != null && costBefore[i].Id != 0 && (costAll || PersonaItem((int)costBefore[i].Id)) && endUnit.items[i].Id == 0) { endUnit.items[i] = costBefore[i]; kept++; }
            Log("persona " + PERSONAE[endUnit.unitSave.stats.id].key + ": cost of defeat " + endUnit.costOfLosingId + (kept > 0 ? ", kept " + kept + (costAll ? " item(s)" : " gold item(s)") : "") + (OpenWounded(endUnit) ? ", open wounds" : ""));
            // v331: in Power Fantasy the defeat costs him nothing at all: no open wounds either, and his slide reads as a
            // Fortunate Return (cost 1). The wound still counts for his chronicle (a scar line of what he paid to mend it).
            if (costAll)
            {
                bool wounded = false;
                if (endUnit.enchantments != null)
                    for (int i = endUnit.enchantments.Count - 1; i >= 0; i--)
                        if (endUnit.enchantments[i].enchantId == EnchantmentId.OPEN_WOUND) { endUnit.enchantments.RemoveAt(i); wounded = true; }
                if (wounded) { openWoundPaid.Add(endUnit); Log("persona " + PERSONAE[endUnit.unitSave.stats.id].key + ": open wounds refused (Power Fantasy)"); TestSeen("pf_no_open_wound"); }
                endUnit.costOfLosingId = 1;
            }
        }
        catch (Exception e) { Debug.LogError("[Personae] persona cost of defeat failed: " + e); }
        costBefore = null;
    }

    // v220 Unit.get_NoLootBag end: a Power Fantasy Persona taken out of action drops nothing on the field for anybody to
    // pick up; he walks off the field with all he carried
    static int lootLogs; static readonly HashSet<Unit> lootTold = new HashSet<Unit>();
    public static bool PersonaNoLootBag(bool no, Unit u)
    {
        try
        {
            if (no || u == null || !IsPersona(u) || LiteFor(u)) return no;
            if (lootLogs++ < 10) Log("persona " + PERSONAE[(int)u.Id].key + ": out of action, keeps all his gear (no loot bag)");
            if (lootTold.Add(u)) CLog(CN(u) + " falls. " + LootPaid(PERSONAE[(int)u.Id].key), u);
            return true;
        }
        catch { return no; }
    }

    // the same price that buys his healing keeps his gear: who carries it off the field, by Persona
    static string LootPaid(string key)
    {
        switch (key)
        {
            case "snikch": return "Eshin's night-runners, paid long before the fight, take his blades from the mud before anyone else can.";
            case "thanquol": return "The slaves paid to follow him drag off his staff and trinkets, and know what happens if one piece goes missing.";
            case "boneripper": return "The packmasters paid by the Council haul off the beast and every scrap of iron bolted to it.";
            case "skrolk": return "His plague-monks gather up the Liber and the censer, as they swore to long ago.";
            case "kratch": return "The Skryre contract covers the gun as well as the gunner: the Engineers' runners retrieve every piece.";
            default: return "Those paid in advance to mend him carry off every piece of his gear.";
        }
    }

    public static bool PersonaNoInjury(Unit u)
    {
        if (!IsPersona(u) || LiteFor(u)) return false;
        Log("persona " + PERSONAE[(int)u.Id].key + ": injury refused");
        return true;
    }

    // EndGameInjuryModule.Setup end
    public static void PersonaInjuryPopup(MissionEndUnitSave endUnit)
    {
        try
        {
            InjuryData inj;
            if (endUnit == null || !personaSaved.TryGetValue(endUnit, out inj)) return;
            personaSaved.Remove(endUnit);
            PersonaDef p;
            int cls = endUnit.unitSave != null && endUnit.unitSave.stats != null ? endUnit.unitSave.stats.id : 0;
            string key = PERSONAE.TryGetValue(cls, out p) ? p.key : "default";
            LocalizationManager loc = PandoraSingleton<LocalizationManager>.Instance;
            if (!loc.HasStringId("persona_saved_title_" + key)) key = "default";
            string injName = loc.GetStringById("injury_name_" + inj.Name);
            string text = "<color=#ffcc5fff>" + loc.GetStringById("persona_saved_roll", injName) + "</color>\n\n" + loc.GetStringById("persona_saved_desc_" + key);
            ConfirmationPopupView pop = PandoraSingleton<HideoutManager>.Instance.messagePopup;
            pop.ShowLocalized(loc.GetStringById("persona_saved_title_" + key), text, null);
            pop.HideCancelButton();
        }
        catch (Exception e) { Debug.LogError("[Personae] persona injury popup failed: " + e); }
    }

    static bool PersonaItem(int id) { return ItemTiered(B(id)); }

    // Chest.GetItems end: nobody is offered a Persona's gold item
    public static List<ItemSave> PersonaFilterChest(List<ItemSave> list, Unit u)
    {
        if (list != null) list.RemoveAll(s => s != null && PersonaItem(s.id));
        return list;
    }

    // from PersonaSyncSave: a Persona carries no injuries; anybody else carries no gold item of a Persona
    static void PersonaSaveGuards(UnitSave us, bool persona, bool lite)
    {
        if (persona && lite) return;   // v199: a Lite Persona carries his injuries like any hero
        if (persona)
        {
            if (us.injuries != null && us.injuries.Count > 0) { us.injuries.Clear(); Log("persona: old injuries healed"); }
            us.injuredTime = 0; us.injuryPaid = true;
            return;
        }
        if (us.items != null)
            for (int i = 0; i < us.items.Count; i++)
                if (us.items[i] != null && PersonaItem(us.items[i].id)) { us.items[i] = new ItemSave(ItemId.NONE); Log("persona item taken from a non-Persona"); }
    }

    // a gold item slot is undroppable: clear it by hand before a tier swap
    static void ClearSlot(Unit u, int slot)
    {
        if (slot < 0 || slot >= u.Items.Count || u.Items[slot] == null || u.Items[slot].Id == ItemId.NONE) return;
        Item none = new Item(ItemId.NONE);
        if (PersonaItem((int)u.Items[slot].Id)) { u.Items[slot] = none; u.UnitSave.items[slot] = none.Save; }
    }
}
