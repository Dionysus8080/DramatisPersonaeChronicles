// v132: Skrolk's miscasts come from Nurgle's table, but the game still named the roll after Tzeentch (the curse roll in
// the combat log, the "potential curse" warning, the spell panel's curse title). While Skrolk is the unit on the
// field (his turn in battle, or the warrior picked in the hideout) those few texts name Nurgle's Rot instead.
public static partial class DramatisPersonae
{
    public static bool nurgleWords, thanquolWords;   // v259: Thanquol's curse is the Horned Rat's
    // hook: start of both LocalizationManager.GetStringById(string ...) overloads
    public static string LocSwap(string key)
    {
        if (key == null) return key;
        string to, th;
        switch (key)
        {
            case "attribute_name_tzeentchs_curse_roll": to = "nurgle_rot_name"; th = "thanquol_curse_name"; break;
            case "skill_curse_title": to = "nurgle_rot_name"; th = "thanquol_curse_name"; break;
            case "reaction_spell_arcane": to = "nurgle_rot_potential"; th = "thanquol_curse_potential"; break;
            default: return key;
        }
        try
        {
            if (PandoraSingleton<MissionManager>.Exists()) return nurgleWords ? to : thanquolWords ? th : key;
            // v133: in the hideout, when Skrolk (v259: or Thanquol) is the warrior being looked at (his spells, his sheet)
            if (PandoraSingleton<HideoutManager>.Exists())
            {
                var cu = PandoraSingleton<HideoutManager>.Instance.currentUnit;
                if (cu != null && cu.unit != null && IsSkrolk(cu.unit)) return to;
                if (cu != null && cu.unit != null && IsThanquol(cu.unit)) return th;
            }
        }
        catch { }
        return key;
    }
}
