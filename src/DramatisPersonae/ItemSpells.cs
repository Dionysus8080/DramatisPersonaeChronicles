// v172: spells that come from an item (or any other outside source) rather than from the bearer's own training.
// Standing rule: whoever casts by an item's grace sees those spells everywhere the game shows spells:
//  - in battle, they are granted at the start of every fight while the item is carried (and say so in the log);
//    without the item they lie dormant, and the log says that too;
//  - in the hideout, the Spells tab opens for anyone who holds spells or carries such an item, the granted spells
//    sit on the spell wheel (the wheel grows for them), and they leave the wheel if the item is taken off;
//  - nothing is offered for learning that the bearer could not learn before.
// A new source is one line in ITEM_SPELLS. Persona tiers apply (TID) when the bearer is a Persona.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    // v245: boundTo = the classes who need the item to cast (null: everyone). Anyone else who knows these spells innately
    // (a Nurgle-sworn sorcerer and the Lore of Nurgle) keeps them without it.
    class SpellSource { public int item; public int[] spells; public int[] boundTo; public string lore, loreName, verb = "opens"; }
    static bool Bound(SpellSource src, Unit u) { return src.boundTo == null || (u != null && Array.IndexOf(src.boundTo, (int)u.Id) >= 0); }
    // built on first use: static fields in other files (NURGLE_SPELLS) may not be set yet when this file's are
    static List<SpellSource> itemSpells;
    static List<SpellSource> ITEM_SPELLS
    {
        get
        {
            if (itemSpells == null) itemSpells = new List<SpellSource>
            {
                // Lord Skrolk's Liber Bubonicus: the Lore of Nurgle
                new SpellSource { item = SKROLK_BOOK, spells = NURGLE_SPELLS, boundTo = new[] { 153 }, lore = "the Lore of Nurgle", loreName = "Liber Bubonicus" },
            };
            return itemSpells;
        }
    }
    static int itemSpellLogs;

    static int SpellTid(Unit u, int s) { return IsPersona(u) ? TID(s, PersonaTier(u)) : s; }

    // every spell an item the unit carries grants (base ids)
    static List<int> GrantedSpells(Unit u)
    {
        List<int> r = new List<int>();
        if (u == null) return r;
        foreach (SpellSource src in ITEM_SPELLS) if (Carries(u, src.item)) r.AddRange(src.spells);
        return r;
    }
    static bool AnyItemSpells(Unit u) { return GrantedSpells(u).Count > 0; }

    // bring the live spell list in line with the items carried: add what they grant, drop what nothing grants any more
    static int SyncItemSpells(Unit u, out int dropped)
    {
        dropped = 0; int added = 0;
        if (u == null || u.Spells == null) return 0;
        foreach (SpellSource src in ITEM_SPELLS)
        {
            bool has = Carries(u, src.item);
            foreach (int s in src.spells)
            {
                if (has)
                {
                    if (u.Spells.Exists(x => x != null && B((int)x.Id) == s)) continue;
                    u.Spells.Add(PandoraSingleton<DataFactory>.Instance.InitData<SkillData>(SpellTid(u, s))); added++;
                }
                else if (Bound(src, u)) dropped += u.Spells.RemoveAll(x => x != null && B((int)x.Id) == s);
            }
        }
        return added;
    }

    // battle: start of every fight (from GrantSnikchSkills, run for each unit as it is set up)
    public static void GrantItemSpells(UnitController uc)
    {
        if (uc == null || uc.unit == null) return;
        Unit u = uc.unit;
        foreach (SpellSource src in ITEM_SPELLS)
        {
            bool has = Carries(u, src.item);
            bool owes = has || (Bound(src, u) && u.Spells.Exists(x => x != null && Array.IndexOf(src.spells, B((int)x.Id)) >= 0));
            if (!owes) continue;
            int added = 0, gone = 0;
            foreach (int s in src.spells)
            {
                if (has)
                {
                    if (u.Spells.Exists(x => x != null && B((int)x.Id) == s)) continue;
                    u.Spells.Add(PandoraSingleton<DataFactory>.Instance.InitData<SkillData>(SpellTid(u, s))); added++;
                }
                else gone += u.Spells.RemoveAll(x => x != null && B((int)x.Id) == s);
            }
            string book = ItN(src.item, src.loreName);
            if (has)
            {
                Log(src.loreName + ": " + u.Name + " - " + src.lore + " ready (" + u.Spells.Count + " spells, " + added + " added)");
                CLog(CN(u) + " " + src.verb + " the " + book + ": " + src.lore + " answers the call.", u);
            }
            else
            {
                Log(src.loreName + " not carried by " + u.Name + ": " + gone + " spells dormant this battle");
                CLog(CN(u) + " goes without the " + book + ": " + src.lore + " stays silent this battle.", u);
            }
        }
    }

    // hideout: before the spell wheel is drawn
    static void HideoutItemSpells(Unit u)
    {
        int dropped, added = SyncItemSpells(u, out dropped);
        if ((added > 0 || dropped > 0) && itemSpellLogs++ < 20) Log("item spells: " + u.Name + " +" + added + " -" + dropped);
    }

    // hook: end of SkillsShop.UnitHasSkillLine - the Spells tab opens for anyone holding spells or carrying their source
    public static bool ItemSpellLine(bool has, Unit u, SkillLineId line)
    {
        try
        {
            if (has || line != SkillLineId.SPELL || u == null) return has;
            return (u.Spells != null && u.Spells.Count > 0) || AnyItemSpells(u);
        }
        catch { return has; }
    }
}

public static partial class DramatisPersonae
{
    // v173 hook: end of Item.GetRuneIcon. Gold Persona items can never be enchanted, so they show no empty Mark
    // socket. (The game drew one for the Liber in Skrolk's item slot 6, which has no socket: the inventory wheel
    // threw an error and left stale slots on show.)
    public static Sprite PersonaRuneIcon(Sprite icon, Item it)
    {
        try { if (icon != null && it != null && it.RuneMark == null && PersonaItem((int)it.Id)) return null; } catch { }
        return icon;
    }
}
