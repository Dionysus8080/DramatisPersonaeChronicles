// Dramatis Personae Chronicles - installer core (no UI, so it can be tested anywhere).
// v209: the mod is built AROUND MMM, never into it. The installer writes only:
//   <game>\mordheim_Data\StreamingAssets\DramatisPersonae\...   everything of ours (data, our boot, our helper)
//   <game>\winhttp.dll (or version.dll) + <game>\doorstop_config.ini   Unity Doorstop, which hands the game our
//        patched copy of its own Assembly-CSharp.dll (made at boot from the original, which is only read)
// No file of MMM's or of the base game is created, changed or deleted. Older versions (<= v208) wrote into MMM's
// folders: on the first v209 install their backup is put back and their leftovers (ours, by name) are removed.
// Release folder:  <installer>.exe   data\game_files\mordheim_Data\StreamingAssets\DramatisPersonae\...   data\doorstop\x86|x64\winhttp.dll
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

public enum PersonaMode { Off = 0, Lite = 1, Power = 2 }

public class InstallOptions
{
    public PersonaMode Player = PersonaMode.Power;   // Off (vanilla warband), Lite or Power
    public PersonaMode AI = PersonaMode.Off;         // Off, Lite or Power
    public bool Matched;                             // v294: matched opposition (more enemy warriors for a warband that outgrows them)
    public bool Core = true;                         // v309: the Core itself (required with Personae; optional, recommended, without)
    public bool Deeds = true;                        // v308 Core: the chronicle of deeds for every warrior
    public bool Variety = true;                      // v308 Core: melee variety for every warrior
    public bool TestEnemies;                         // testing: every AI warband led by enemy Personae
    public bool TestBattle;                          // v253 testing: free actions, durable foes brought close (developer edition)
    public bool Dev;                                 // v230: the developer edition's install (menu badge reads DEV)
    public HashSet<string> Switches = new HashSet<string>();   // v230: feature switches (paths inside our folder)
}

public static class InstallerCore
{
    public const string Title = "Dramatis Personae Chronicles";
    public const string Volume = "Vol. 1: The Skaven";
    public const string Label = "1.0";   // v407: the public version; Version stays the build number (engine stamp compares it)
    public const string Version = "408";
    public const string OurDir = "mordheim_Data/StreamingAssets/DramatisPersonae";
    public const string InstallDir = OurDir + "/install";
    // v235: volumes. The shared engine (managed, db, localization, textures, asset_bundle, personae, install) sits at the
    // top of our folder; each volume's own files sit in a folder of its own, marked by volume.txt. An installer only ever
    // replaces or removes its own volume's folder, and never puts an older engine over a newer one another volume brought.
    public const string VolumeKey = "Skaven";
    public const string VolumeMarker = "volume.txt", EngineStamp = "engine_version.txt";
    public static List<string> OtherVolumes(string game)
    {
        string od = P(game, OurDir);
        if (!Directory.Exists(od)) return new List<string>();
        return Directory.GetDirectories(od).Where(d => File.Exists(Path.Combine(d, VolumeMarker)) && !string.Equals(Path.GetFileName(d), VolumeKey, StringComparison.OrdinalIgnoreCase))
            .Select(d => Path.GetFileName(d)).ToList();
    }
    public static int InstalledEngine(string game)
    {
        int v; string f = P(game, InstallDir + "/" + EngineStamp);
        return File.Exists(f) && int.TryParse(File.ReadAllText(f).Trim(), out v) ? v : 0;
    }
    static bool UnderDir(string rel, string dir) { return rel.StartsWith(dir + "/", StringComparison.OrdinalIgnoreCase); }
    public const string Config = "doorstop_config.ini";
    const string ConfigMark = "# Dramatis Personae Chronicles";
    public const string LegacyBackupDir = "DramatisPersonae_Backup";   // <= v208
    const string Manifest = "installed_files.txt", State = "state.txt";
    static readonly string[] ModeFiles = { "player_off.txt", "lite.txt", "ai_full.txt", "ai_lite.txt", "opposition_matched.txt", "test_enemy_personae.txt", "dev.txt", "test_battle.txt", "test_list.txt", "test_warband.sg" };
    // v246: a volume's own modes live in its own folder (Skaven/...), so each volume is set on its own and the others
    // can read it; the engine folder (personae/) keeps only the engine's (test, dev). Older installs had them all there.
    static readonly string[] VolumeModeFiles = { "player_off.txt", "lite.txt", "ai_full.txt", "ai_lite.txt", "opposition_matched.txt" };
    // v308: the Core: options that need no Persona and no volume, in DramatisPersonae/Core/ (shared by every volume)
    public const string CoreKey = "Core";
    static readonly string[] CoreModeFiles = { "opposition_matched.txt", "chronicle_deeds.txt", "melee_variety_all.txt", "core_off.txt" };
    public static string CoreModeDir(string game) { return P(game, OurDir + "/" + CoreKey); }
    // v230: the developer edition: a marker next to the installer's data. The public download does not carry it.
    public const string DevMarker = "dev_edition.txt";
    public static bool IsDevEdition(string data) { return data != null && File.Exists(Path.Combine(data, DevMarker)); }
    // v230: every feature switch the mod reads (an empty file inside our folder turns the feature off or on), for the
    // developer edition's switch list. Path inside StreamingAssets/DramatisPersonae, then what it does.
    public static readonly string[][] Switches = {
        new[] { "personae/disable_mod.txt", "Whole mod: start the game without it (nothing patched)" },
        new[] { "personae/disable_combat_log.txt", "All: no Persona lines in the combat log" },
        new[] { "personae/disable_chronicle.txt", "All: no chronicle (scars and history)" },
        new[] { "personae/disable_rating.txt", "All: no legend rating" },
        new[] { "personae/disable_menu_badge.txt", "All: no main menu badge" },
        new[] { "personae/disable_battle_dress.txt", "All: no battle dressing of Persona models" },
        new[] { "personae/disable_nocull.txt", "All: Persona materials one-sided again (no double-sided fix)" },
        new[] { "personae/disable_attack_variety.txt", "All: no melee strike variety" },
        new[] { "personae/disable_ai_watchdog.txt", "AI: no watchdog (stuck-turn guard)" },
        new[] { "personae/disable_veil_sight.txt", "Stealth: nobody can spot a stealthed character" },
        new[] { "personae/disable_stealth_aura.txt", "Stealth: no overhead glyph and shadows" },
        new[] { "personae/disable_spell_teleport.txt", "Teleport: no spell teleport for anyone" },
        new[] { "personae/disable_bulk.txt", "Looks: no extra bulk on Persona bodies" },
        new[] { "personae/disable_tail.txt", "Snikch: no tail blade" },
        new[] { "personae/disable_tail_carry.txt", "Snikch: tail blade not carried" },
        new[] { "personae/disable_tail_strike.txt", "Snikch: tail blade does not strike" },
        new[] { "personae/disable_stab_camera.txt", "Snikch: no Shadow Stab camera" },
        new[] { "personae/disable_stab_clips.txt", "Snikch: no Shadow Stab animations" },
        new[] { "personae/disable_stab_shade.txt", "Snikch: no Shadow Stab shade effect" },
        new[] { "Skaven/snikch/disable.txt", "Snikch: no blade models" },
        new[] { "Skaven/thanquol/disable.txt", "Thanquol: no staff model" },
        new[] { "Skaven/thanquol/disable_robe.txt", "Thanquol: no robe changes" },
        new[] { "Skaven/thanquol/disable_skitterleap.txt", "Thanquol: no Skitterleap" },
        new[] { "Skaven/boneripper/disable.txt", "Boneripper: no custom look" },
        new[] { "Skaven/boneripper/disable_stretch.txt", "Boneripper: torso not stretched" },
        new[] { "Skaven/boneripper/disable_bones.txt", "Boneripper: lower arms on the older tracking rig (not his real bones)" },
        new[] { "Skaven/skrolk/disable.txt", "Skrolk: no custom look or censer rod" },
        new[] { "Skaven/skrolk/disable_flies.txt", "Skrolk: no flies" },
        new[] { "personae/disable_nurgle_fx.txt", "Skrolk: no Nurgle effects" },
        new[] { "Skaven/kratch/disable_look.txt", "Kratch: no custom look" },
        new[] { "Skaven/kratch/disable_model.txt", "Kratch: no Gloomsting model" },
        new[] { "Skaven/kratch/disable_gun_sheet.txt", "Kratch: Gloomsting on the old (armour) paint" },
        new[] { "Skaven/kratch/disable_slave.txt", "Kratch: no pavise slave" },
        new[] { "Skaven/kratch/disable_rest.txt", "Kratch: never rests the gun on the pavise" },
        new[] { "Skaven/kratch/disable_pose.txt", "Kratch: no custom aim/reload pose" },
        new[] { "Skaven/kratch/disable_grip.txt", "Kratch: no custom grip" },
        new[] { "Skaven/kratch/disable_kneel.txt", "Kratch: slave does not kneel" },
        new[] { "Skaven/kratch/disable_anims.txt", "Kratch: no rifle animations" },
        new[] { "Skaven/kratch/disable_boom.txt", "Kratch: no deep gun report" },
        new[] { "Skaven/kratch/disable_warplock_sound.txt", "Kratch: no warplock sound" },
        new[] { "Skaven/kratch/disable_bolt.txt", "Kratch: no warp bolt" },
        new[] { "Skaven/kratch/disable_bolt_fx.txt", "Kratch: no warp bolt effects" },
        new[] { "Skaven/kratch/disable_muzzle_glow.txt", "Kratch: no muzzle glow" },
        new[] { "Skaven/kratch/disable_gloomsight.txt", "Kratch: no Gloomsight" },
        new[] { "Skaven/kratch/disable_battle_log.txt", "Kratch: no battle log lines" },
        new[] { "Skaven/kratch/keep_cloth.txt", "Kratch: keep cloth simulation in battle" },
        new[] { "Skaven/kratch/keep_skirt.txt", "Kratch: keep his original skirt" },
    };
    static readonly string[] ModMarkers = { "SnikchPatched", "PersonaePatched" };
    static readonly string[] ProxyNames = { "winhttp.dll", "version.dll" };
    // folders of ours an older version put straight into StreamingAssets (wholly ours)
    static readonly string[] LegacyOwnFolders = { "snikch", "kratch", "skrolk", "boneripper", "thanquol", "personae" };

    public static string Rel(string root, string full) { return full.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/'); }
    static string P(string root, string rel) { return Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar)); }

    // ---- the game folder
    public static bool IsGameDir(string dir)
    {
        return !string.IsNullOrEmpty(dir) && File.Exists(P(dir, "mordheim_Data/Managed/Assembly-CSharp.dll"));
    }
    public static bool HasMMM(string dir) { return File.Exists(P(dir, "mordheim_Data/StreamingAssets/database_MMM/mordheim_MMM")); }

    // Steam: <steam>/steamapps/libraryfolders.vdf lists every library; the game sits in steamapps/common/mordheim
    public static string FindGame(IEnumerable<string> steamRoots)
    {
        var libs = new List<string>();
        foreach (string s in steamRoots)
        {
            if (string.IsNullOrEmpty(s) || !Directory.Exists(s)) continue;
            libs.Add(s);
            string vdf = P(s, "steamapps/libraryfolders.vdf");
            if (!File.Exists(vdf)) continue;
            foreach (string line in File.ReadAllLines(vdf))
            {
                string t = line.Trim();
                string[] q = t.Split('"');
                if (q.Length >= 4 && (q[1] == "path" || q[1].All(char.IsDigit)))
                {
                    string lib = q[3].Replace("\\\\", "\\");
                    if (Directory.Exists(lib)) libs.Add(lib);
                }
            }
        }
        foreach (string lib in libs.Distinct(StringComparer.OrdinalIgnoreCase))
            foreach (string name in new[] { "mordheim", "Mordheim", "Mordheim City of the Damned" })
            {
                string d = P(lib, "steamapps/common/" + name);
                if (IsGameDir(d)) return d;
            }
        return null;
    }

    // ---- what is installed now
    public static bool IsInstalled(string game) { return File.Exists(P(game, InstallDir + "/" + Manifest)) || File.Exists(P(game, LegacyBackupDir + "/" + Manifest)); }
    public static string InstalledState(string game)
    {
        string st = P(game, InstallDir + "/" + State);
        if (File.Exists(st)) return File.ReadAllText(st).Trim();
        string old = P(game, LegacyBackupDir + "/" + State);
        if (File.Exists(old)) return File.ReadAllText(old).Trim() + " (old layout, inside MMM's folders)";
        if (File.Exists(P(game, "mordheim_Data/Managed/SnikchShadow.dll")) || File.Exists(P(game, "mordheim_Data/Managed/DramatisPersonae.dll")))
            return "an older version, copied in by hand";
        return null;
    }
    static string ModeDir(string game) { return P(game, OurDir + "/personae"); }
    public static string VolumeModeDir(string game) { return P(game, OurDir + "/" + VolumeKey); }
    public static InstallOptions CurrentOptions(string game)
    {
        var o = new InstallOptions();
        string pd = ModeDir(game);
        if (!Directory.Exists(pd)) pd = P(game, "mordheim_Data/StreamingAssets/personae");   // old layout
        string vd = VolumeModeDir(game);
        Func<string, bool> vm = f => File.Exists(Path.Combine(vd, f)) || File.Exists(Path.Combine(pd, f));   // v246: the volume's own, or an older install's
        if (vm("lite.txt")) o.Player = PersonaMode.Lite;
        if (vm("player_off.txt")) o.Player = PersonaMode.Off;
        o.AI = vm("ai_full.txt") ? PersonaMode.Power : vm("ai_lite.txt") ? PersonaMode.Lite : PersonaMode.Off;
        o.Matched = vm("opposition_matched.txt");
        string cd = CoreModeDir(game);
        if (Directory.Exists(cd))
        {   // v308: the Core's own choices (an install without the Core folder keeps the defaults: deeds and variety on)
            o.Matched = o.Matched || File.Exists(Path.Combine(cd, "opposition_matched.txt"));
            o.Deeds = File.Exists(Path.Combine(cd, "chronicle_deeds.txt"));
            o.Variety = File.Exists(Path.Combine(cd, "melee_variety_all.txt"));
            o.Core = !File.Exists(Path.Combine(cd, "core_off.txt"));
            if (!o.Core) { o.Deeds = true; o.Variety = true; }   // the boxes come back ticked if the Core is turned on again
        }
        o.TestEnemies = File.Exists(Path.Combine(pd, "test_enemy_personae.txt"));
        o.Dev = File.Exists(Path.Combine(pd, "dev.txt"));
        o.TestBattle = File.Exists(Path.Combine(pd, "test_battle.txt"));
        foreach (string[] sw in Switches) if (File.Exists(P(game, OurDir + "/" + sw[0]))) o.Switches.Add(sw[0]);
        return o;
    }
    public static string Describe(InstallOptions o)
    {
        return "Player Personae: " + Name(o.Player) + ", AI Personae: " + Name(o.AI) + ", Opposition: " + (o.Matched ? "Matched" : "Vanilla") + ", Core: " + (o.Core ? "on" : "off") + ", Deeds: " + (o.Deeds ? "on" : "off") + ", Melee variety for all: " + (o.Variety ? "on" : "off") + (o.TestEnemies ? " (+ test: enemy Personae everywhere)" : "") + (o.TestBattle ? " (+ test battle)" : "") + (o.Dev ? " [developer edition" + (o.Switches.Count > 0 ? ", " + o.Switches.Count + " switch(es)" : "") + "]" : "");
    }
    public static string Name(PersonaMode m) { return m == PersonaMode.Power ? "Power Fantasy" : m == PersonaMode.Lite ? "Lite" : "Off"; }

    public static bool IsModdedDll(string path)
    {
        try
        {
            string s = Encoding.ASCII.GetString(File.ReadAllBytes(path));
            return ModMarkers.Any(m => s.Contains(m));
        }
        catch { return false; }
    }

    // ---- the game's exe: 32 or 64 bit, and which proxy name it loads for certain
    public static string FindExe(string game)
    {
        string e = P(game, "mordheim.exe");
        if (File.Exists(e)) return e;
        return Directory.GetFiles(game, "*.exe").FirstOrDefault(x => Directory.Exists(Path.Combine(game, Path.GetFileNameWithoutExtension(x) + "_Data")));
    }
    public static bool Is64(string exe)
    {
        using (var r = new BinaryReader(File.OpenRead(exe)))
        {
            r.BaseStream.Position = 0x3C; int pe = r.ReadInt32();
            r.BaseStream.Position = pe + 4; return r.ReadUInt16() == 0x8664;
        }
    }
    public static List<string> Imports(string exe)
    {
        var names = new List<string>();
        try
        {
            byte[] b = File.ReadAllBytes(exe);
            int pe = BitConverter.ToInt32(b, 0x3C), opt = pe + 24;
            bool x64 = BitConverter.ToUInt16(b, opt) == 0x20B;
            int nsec = BitConverter.ToUInt16(b, pe + 6), optSize = BitConverter.ToUInt16(b, pe + 20), sec = opt + optSize;
            uint impRva = BitConverter.ToUInt32(b, opt + (x64 ? 120 : 104));
            Func<uint, int> off = rva =>
            {
                for (int i = 0; i < nsec; i++)
                {
                    int s = sec + i * 40; uint va = BitConverter.ToUInt32(b, s + 12), sz = Math.Max(BitConverter.ToUInt32(b, s + 8), BitConverter.ToUInt32(b, s + 16)), raw = BitConverter.ToUInt32(b, s + 20);
                    if (rva >= va && rva < va + sz) return (int)(rva - va + raw);
                }
                return -1;
            };
            int d = off(impRva);
            for (int k = 0; d > 0 && k < 512; k++, d += 20)
            {
                uint nameRva = BitConverter.ToUInt32(b, d + 12); if (nameRva == 0) break;
                int n = off(nameRva); if (n < 0) break;
                int e = n; while (e < b.Length && b[e] != 0) e++;
                names.Add(Encoding.ASCII.GetString(b, n, e - n).ToLowerInvariant());
            }
        }
        catch { }
        return names;
    }
    public static string ChooseProxy(string exe)
    {
        var imp = Imports(exe);
        foreach (string n in ProxyNames) if (imp.Contains(n)) return n;
        return ProxyNames[0];
    }
    static bool OurConfig(string game) { string c = P(game, Config); return File.Exists(c) && File.ReadAllText(c).Contains(ConfigMark); }

    // every path we write or delete must be one of ours: never a file of MMM's or of the game
    static void Guard(string rel)
    {
        rel = rel.Replace('\\', '/');
        bool ok = rel.StartsWith(OurDir + "/", StringComparison.OrdinalIgnoreCase) || rel.Equals(Config, StringComparison.OrdinalIgnoreCase)
            || ProxyNames.Any(n => rel.Equals(n, StringComparison.OrdinalIgnoreCase));
        if (!ok) throw new Exception("internal error: refusing to touch " + rel + " (not a file of this mod)");
    }

    // ---- install (also used to change the options)
    public static void Install(string game, string data, InstallOptions o, Action<string> log, Action<int, int> progress) { Install(game, data, o, log, progress, null); }
    // mmmSource: MMM's own Assembly-CSharp.dll, MMM's zip or an unpacked MMM folder, used only when the game's DLL
    // still carries a hand-copied old version of this mod and no backup of MMM's file exists (see NeedsRepair)
    public static void Install(string game, string data, InstallOptions o, Action<string> log, Action<int, int> progress, string mmmSource)
    {
        if (!IsGameDir(game)) throw new Exception("This is not the Mordheim game folder (mordheim_Data\\Managed\\Assembly-CSharp.dll is missing).");
        if (!HasMMM(game)) throw new Exception("MMM (Mordheim Monster Magic, 1.0.5 or 1.0.7) was not found in this game folder. This volume is built around MMM: install MMM first (its files are never changed by this mod).");
        string payload = Path.Combine(data, "game_files");
        if (!Directory.Exists(payload)) throw new Exception("The mod files were not found next to the installer (data\\game_files). Unpack the whole download first.");
        string exe = FindExe(game);
        if (exe == null) throw new Exception("mordheim.exe was not found in the game folder.");

        // 1. an older version (<= v208) lived inside MMM's folders: put MMM's files back and clear our leftovers
        // MMM's or the game's files an old hand-copied version overwrote with no saved original: they are put back from
        // a source the user points at (MMM's zip/folder, or a restore kit); asked and checked before anything is changed
        List<string> need = NeedsRepair(game);
        Dictionary<string, byte[]> fix = null;
        if (need.Count > 0)
        {
            if (string.IsNullOrEmpty(mmmSource))
                throw new Exception("An older copy of this mod was copied in by hand before the installer existed, over " + string.Join(", ", need.Select(Path.GetFileName).ToArray())
                    + ", and the originals were never saved.\n\nRun the installer again and point it at the originals when it asks (a restore kit, MMM 1.0.5's zip or an unpacked MMM folder): it puts them back.");
            fix = LoadRepairs(mmmSource);
            var missing = need.Where(r => !fix.ContainsKey(r)).ToList();
            if (missing.Count > 0) throw new Exception(Path.GetFileName(mmmSource) + " does not hold an untouched " + string.Join(", ", missing.Select(Path.GetFileName).ToArray()) + ". Pick a restore kit, MMM 1.0.5's zip or an unpacked MMM folder.");
        }
        CleanLegacy(game, payload, log);
        if (fix != null)
        {
            if (fix.ContainsKey(RBundle) && BundleChanged(game) && !need.Contains(RBundle)) need.Add(RBundle);
            foreach (string r in need) File.WriteAllBytes(P(game, r), fix[r]);
            log("Put back from " + Path.GetFileName(mmmSource) + ": " + string.Join(", ", need.Select(Path.GetFileName).ToArray()) + ".");
        }

        // 2. another mod loader already uses Doorstop: we cannot share it
        if (File.Exists(P(game, Config)) && !OurConfig(game))
            throw new Exception("Another mod loader (BepInEx or Unity Doorstop) is already installed in this game folder (doorstop_config.ini). This mod cannot run beside it yet.");
        string ib = P(game, InstallDir);
        var installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (File.Exists(Path.Combine(ib, Manifest))) foreach (string l in File.ReadAllLines(Path.Combine(ib, Manifest))) if (l.Trim().Length > 0) installed.Add(l.Trim());
        string proxy = ChooseProxy(exe);
        foreach (string n in ProxyNames)
            if (File.Exists(P(game, n)) && !installed.Contains(n))
                throw new Exception("A " + n + " that is not ours is already in the game folder (another mod loader?). This mod cannot run beside it yet.");

        // 3. our files: a reinstall is a clean one (v218): our folder goes first, with everything the game made there
        // (patched copy, database, logs, switches), then every file is copied afresh. v235: other volumes' folders stay,
        // and so does the shared engine when another volume brought a newer one.
        string odir = P(game, OurDir), vdir = OurDir + "/" + VolumeKey;
        var others = OtherVolumes(game);
        bool keepEngine = others.Count > 0 && InstalledEngine(game) > int.Parse(Version);
        Func<string, bool> mine = rel => UnderDir(rel, OurDir) && !others.Any(v => UnderDir(rel, OurDir + "/" + v)) && (!keepEngine || UnderDir(rel, vdir));
        if (Directory.Exists(odir))
        {
            int gone = 0;
            foreach (string e in Directory.GetFileSystemEntries(odir))
            {
                if (!mine(Rel(game, e) + "/x")) continue;
                if (Directory.Exists(e)) { gone += Directory.GetFiles(e, "*", SearchOption.AllDirectories).Length; Directory.Delete(e, true); }
                else { File.Delete(e); gone++; }
            }
            installed.RemoveWhere(r => mine(r));
            log("Removed the previous copy of " + Volume + (keepEngine ? "" : " and the shared engine") + " (" + gone + " files) for a clean reinstall."
                + (others.Count > 0 ? " Left untouched: " + string.Join(", ", others.ToArray()) + "." : ""));
            if (keepEngine) log("A newer shared engine (v" + InstalledEngine(game) + ") is already installed by another volume: it is kept.");
        }
        var files = Directory.GetFiles(payload, "*", SearchOption.AllDirectories).Where(f => !keepEngine || UnderDir(Rel(payload, f), vdir)).ToArray();
        int k = 0;
        foreach (string f in files)
        {
            string rel = Rel(payload, f); Guard(rel);
            string dst = P(game, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Copy(f, dst, true);
            installed.Add(rel);
            progress(++k, files.Length + 2);
        }
        // the patched copy and our database are remade at the next start (from MMM's own files)
        if (!keepEngine)
            foreach (string g in new[] { "managed/Assembly-CSharp.dll", "managed/patched.stamp", "db/mordheim_DP", "db/built.stamp" })
            { string p = P(game, OurDir + "/" + g); if (File.Exists(p)) File.Delete(p); }
        Directory.CreateDirectory(P(game, vdir));
        File.WriteAllText(P(game, vdir + "/" + VolumeMarker), Title + " " + Volume + " v" + Label + " (build " + Version + ")\r\n");
        installed.Add(vdir + "/" + VolumeMarker);
        log("Copied " + files.Length + " files into " + OurDir.Replace('/', '\\') + ".");

        // 4. Doorstop: the matching proxy for a 32 or 64 bit game, and its settings
        bool x64 = Is64(exe);
        foreach (string n in ProxyNames) if (n != proxy && installed.Contains(n)) { File.Delete(P(game, n)); installed.Remove(n); }
        string src = Path.Combine(Path.Combine(Path.Combine(data, "doorstop"), x64 ? "x64" : "x86"), "winhttp.dll");
        if (!File.Exists(src)) throw new Exception("data\\doorstop is missing next to the installer. Unpack the whole download first.");
        Guard(proxy); File.Copy(src, P(game, proxy), true); installed.Add(proxy);
        Guard(Config);
        File.WriteAllText(P(game, Config), ConfigMark + " - written by its installer, removed by its uninstaller.\r\n"
            + "# Unity Doorstop hands the game our patched copy of its own Assembly-CSharp.dll (made at start-up from the original, which is never changed).\r\n"
            + "[General]\r\nenabled=true\r\ntarget_assembly=mordheim_Data\\StreamingAssets\\DramatisPersonae\\managed\\DPBoot.dll\r\nredirect_output_log=false\r\nboot_config_override=\r\nignore_disable_switch=false\r\n"
            + "[UnityMono]\r\ndll_search_path_override=mordheim_Data\\StreamingAssets\\DramatisPersonae\\managed\r\ndebug_enabled=false\r\ndebug_address=127.0.0.1:10000\r\ndebug_suspend=false\r\n");
        installed.Add(Config);
        progress(files.Length + 2, files.Length + 2);
        log("Loader: Unity Doorstop as " + proxy + " (" + (x64 ? "64" : "32") + "-bit game).");

        // 5. the modes
        string pd = ModeDir(game);
        Directory.CreateDirectory(pd);
        foreach (string m in ModeFiles) { string p = Path.Combine(pd, m); if (File.Exists(p)) File.Delete(p); }
        string vmd = VolumeModeDir(game);   // v246: this volume's own modes, in its own folder
        Directory.CreateDirectory(vmd);
        foreach (string m in VolumeModeFiles) { string p = Path.Combine(vmd, m); if (File.Exists(p)) File.Delete(p); }
        if (o.Player == PersonaMode.Lite) Mode(vmd, "lite.txt", installed, game);
        if (o.Player == PersonaMode.Off) Mode(vmd, "player_off.txt", installed, game);
        if (o.AI == PersonaMode.Power) Mode(vmd, "ai_full.txt", installed, game);
        if (o.AI == PersonaMode.Lite) Mode(vmd, "ai_lite.txt", installed, game);
        string cmd = CoreModeDir(game);   // v308: the Core's options in their own folder
        Directory.CreateDirectory(cmd);
        foreach (string m in CoreModeFiles) { string p = Path.Combine(cmd, m); if (File.Exists(p)) File.Delete(p); }
        if (o.Player != PersonaMode.Off || o.AI != PersonaMode.Off) o.Core = true;   // v309: Personae need the Core
        if (!o.Core) Mode(cmd, "core_off.txt", installed, game);
        else if (o.Matched) Mode(cmd, "opposition_matched.txt", installed, game);
        if (o.Core && o.Deeds) Mode(cmd, "chronicle_deeds.txt", installed, game);
        if (o.Core && o.Variety) Mode(cmd, "melee_variety_all.txt", installed, game);

        if (o.TestEnemies) Mode(pd, "test_enemy_personae.txt", installed, game);
        if (o.Dev) Mode(pd, "dev.txt", installed, game);
        if (o.Dev && o.TestBattle) Mode(pd, "test_battle.txt", installed, game);
        // v253: the open test list (developer edition only: data\test_list.txt is not in the public download)
        string tl = Path.Combine(data, "test_list.txt");
        if (o.Dev && File.Exists(tl)) { string tp = Path.Combine(pd, "test_list.txt"); File.Copy(tl, tp, true); installed.Add(Rel(game, tp)); }
        // v257: the test warband rides with Test battle; the game writes it into its last save slot itself (Steam must see it written)
        string tw = Path.Combine(data, "test_warband.sg");
        if (o.Dev && o.TestBattle && File.Exists(tw)) { string tp = Path.Combine(pd, "test_warband.sg"); File.Copy(tw, tp, true); installed.Add(Rel(game, tp)); }
        foreach (string[] sw in Switches)   // v230: developer switches (a public install never writes one)
        {
            string f = P(game, OurDir + "/" + sw[0]);
            if (File.Exists(f) && !installed.Contains(Rel(game, f))) File.Delete(f);
            if (o.Dev && o.Switches.Contains(sw[0])) { Directory.CreateDirectory(Path.GetDirectoryName(f)); Mode(Path.GetDirectoryName(f), Path.GetFileName(f), installed, game); }
        }
        Directory.CreateDirectory(ib);
        if (!keepEngine) { File.WriteAllText(Path.Combine(ib, EngineStamp), Version); installed.Add(InstallDir + "/" + EngineStamp); }
        File.WriteAllLines(Path.Combine(ib, Manifest), installed.OrderBy(x => x).ToArray());
        File.WriteAllText(Path.Combine(ib, State), Title + " " + Volume + " v" + Label + " (build " + Version + ") - " + Describe(o));
        log("Installed: " + Describe(o) + ". MMM's files were not touched.");
    }
    static void Mode(string pd, string name, HashSet<string> installed, string game)
    {
        string p = Path.Combine(pd, name);
        File.WriteAllText(p, "Written by the Dramatis Personae installer. Run the installer again to change it.\r\n");
        installed.Add(Rel(game, p));
    }

    // ---- v350: installing MMM itself, for players who do not have it yet. Only on the player's request, only when no
    // MMM is in the game folder, and only from MMM 1.0.5 or 1.0.7 exactly as its authors released it (the player
    // downloads it from MMM's own page: this installer never goes online and does not carry MMM). The game files MMM
    // replaces are first copied to <game>\MMM_vanilla_backup (kept by our uninstaller; Steam's "Verify integrity of
    // game files" also restores them).
    public const string MmmPage = "https://www.moddb.com/mods/mordheim-monster-magic/downloads";
    public const string MmmBackupDir = "MMM_vanilla_backup";
    static readonly Dictionary<string, string> MmmDllMd5 = new Dictionary<string, string> {
        { "764d6d6acf8982077b2c3988496ef40f", "1.0.7" }, { "32562c13c9e6be464cdbdc4e34da0302", "1.0.5" } };
    // rel path under mordheim_Data/ -> reader; MMM's zip may wrap mordheim_Data in a top folder
    static Dictionary<string, Func<byte[]>> MmmFiles(string source, out IDisposable keep)
    {
        var d = new Dictionary<string, Func<byte[]>>(StringComparer.OrdinalIgnoreCase); keep = null;
        Action<string, Func<byte[]>> take = (path, read) =>
        {
            string p = path.Replace('\\', '/'); int i = p.IndexOf("mordheim_Data/", StringComparison.OrdinalIgnoreCase);
            if (i < 0 || p.EndsWith("/")) return;
            string rel = "mordheim_Data/" + p.Substring(i + "mordheim_Data/".Length);
            if (!d.ContainsKey(rel)) d[rel] = read;
        };
        if (File.Exists(source) && source.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            var z = ZipFile.OpenRead(source); keep = z;
            foreach (var e in z.Entries) { var en = e; take(en.FullName, () => Read(en)); }
        }
        else if (Directory.Exists(source))
            foreach (string f in Directory.GetFiles(source, "*", SearchOption.AllDirectories)) { string ff = f; take(ff, () => File.ReadAllBytes(ff)); }
        else if (File.Exists(source))
            throw new Exception(Path.GetFileName(source) + " is not a .zip. If MMM came as another kind of archive (.7z, .rar), unpack it first and pick the unpacked folder.");
        else throw new Exception(source + " was not found.");
        return d;
    }
    // which MMM version the source holds, or null (checked against the released DLLs, so nothing else gets installed)
    public static string MmmVersionIn(string source)
    {
        IDisposable keep; var d = MmmFiles(source, out keep);
        try
        {
            Func<byte[]> dll;
            if (!d.TryGetValue(RDll, out dll) || !d.ContainsKey(RDb)) return null;
            string v; return MmmDllMd5.TryGetValue(Md5(dll()), out v) ? v : null;
        }
        finally { if (keep != null) keep.Dispose(); }
    }
    public static void InstallMmm(string game, string source, Action<string> log, Action<int, int> progress)
    {
        if (!IsGameDir(game)) throw new Exception("Pick the Mordheim game folder first.");
        if (HasMMM(game)) throw new Exception("MMM is already installed in this game folder: nothing to do.");
        IDisposable keep; var d = MmmFiles(source, out keep);
        try
        {
            Func<byte[]> dllR;
            if (!d.TryGetValue(RDll, out dllR) || !d.ContainsKey(RDb))
                throw new Exception(Path.GetFileName(source) + " does not hold MMM (no mordheim_Data with MMM's Assembly-CSharp.dll and database). Pick the zip downloaded from MMM's page, or its unpacked folder.");
            string ver; byte[] dll = dllR();
            if (!MmmDllMd5.TryGetValue(Md5(dll), out ver))
                throw new Exception(Path.GetFileName(source) + " holds an MMM this installer does not know (it installs MMM 1.0.5 or 1.0.7 exactly as released). Download 1.0.7 from MMM's page.");
            log("MMM " + ver + " found in " + Path.GetFileName(source) + " (" + d.Count + " files).");
            // 1. back up every game file MMM replaces
            string bk = Path.Combine(game, MmmBackupDir); int saved = 0;
            foreach (string rel in d.Keys)
            {
                string dst = P(game, rel);
                if (!File.Exists(dst)) continue;
                string b = P(bk, rel);
                if (File.Exists(b)) continue;   // an earlier backup keeps the first (vanilla) copy
                Directory.CreateDirectory(Path.GetDirectoryName(b)); File.Copy(dst, b); saved++;
            }
            if (saved > 0)
            {
                File.WriteAllText(Path.Combine(bk, "README.txt"), "The game's own files that MMM " + ver + " replaced, saved by the Dramatis Personae Chronicles installer before installing MMM.\r\n"
                    + "To go back to the unmodded game: uninstall the mod, then let Steam verify the game files (Library > Mordheim > Properties > Installed Files > Verify integrity of game files),\r\n"
                    + "or copy this folder's mordheim_Data over the game's and delete MMM's added folders.\r\nNote from MMM: a warband that has advanced a day under MMM cannot be moved back to the unmodded game.\r\n");
                log("Saved the " + saved + " game file(s) MMM replaces to " + MmmBackupDir + ".");
            }
            // 2. copy MMM's files in, as MMM's own readme says (unpack mordheim_Data over the game's)
            int n = 0, all = d.Count;
            foreach (var kv in d)
            {
                string dst = P(game, kv.Key); Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.WriteAllBytes(dst, kv.Key.Equals(RDll, StringComparison.OrdinalIgnoreCase) ? dll : kv.Value());
                progress(++n, all);
            }
            if (!HasMMM(game)) throw new Exception("MMM's files were copied but its database is not where the game reads it. Check the game folder.");
            log("Installed MMM " + ver + ". MMM is the work of its own authors: see its page for its readme and credits.");
        }
        finally { if (keep != null) keep.Dispose(); }
    }

    // ---- repairing MMM's DLL after a hand-copied old version (the only write ever made outside our folder, and only
    // with MMM's own, untouched file that the user points at)
    const string RDll = "mordheim_Data/Managed/Assembly-CSharp.dll", RDb = "mordheim_Data/StreamingAssets/database_MMM/mordheim_MMM",
        RBundle = "mordheim_Data/StreamingAssets/asset_bundle/ska_sorcerer.assetbundle";
    static readonly string[] Repairable = { RDll, RDb, RBundle };
    static readonly byte[] DbMark = Encoding.ASCII.GetBytes("snikch_shadow_veil");
    public static string VanillaBundleMd5 = "23f2993d8c11565d15bde0ae89691fa9";   // the base game's ska_sorcerer.assetbundle (Steam, final 2021 build)
    static string Md5(byte[] b) { using (var m = MD5.Create()) return BitConverter.ToString(m.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }
    // the file as it will be once an old backup is put back
    static string Effective(string game, string rel)
    {
        string orig = P(game, LegacyBackupDir + "/originals/" + rel);
        return File.Exists(orig) ? orig : P(game, rel);
    }
    static bool Has(byte[] b, byte[] mark)
    {
        for (int i = 0, n = b.Length - mark.Length; i <= n; i++)
        {
            if (b[i] != mark[0]) continue;
            int k = 1; while (k < mark.Length && b[i + k] == mark[k]) k++;
            if (k == mark.Length) return true;
        }
        return false;
    }
    static bool IsMmmDll(byte[] b)
    {
        return !ModMarkers.Any(m => Has(b, Encoding.ASCII.GetBytes(m))) && (Has(b, Encoding.Unicode.GetBytes("database_MMM")) || Has(b, Encoding.ASCII.GetBytes("database_MMM")));
    }
    static bool Good(string rel, byte[] b)
    {
        if (b == null) return false;
        if (rel == RDll) return IsMmmDll(b);
        if (rel == RDb) return !Has(b, DbMark);
        return Md5(b) == VanillaBundleMd5;
    }
    // files of MMM's that still hold a hand-copied old version of ours, with no saved original (they must be put back)
    public static List<string> NeedsRepair(string game)
    {
        var l = new List<string>();
        foreach (string r in new[] { RDll, RDb })
        {
            string f = Effective(game, r);
            if (!File.Exists(f)) { if (r == RDll) l.Add(r); continue; }
            if (!Good(r, File.ReadAllBytes(f))) l.Add(r);
        }
        return l;
    }
    // the game's Thanquol bundle: the mod loads its own either way, so it is only put back when the source holds it
    static bool BundleChanged(string game) { string f = Effective(game, RBundle); return File.Exists(f) && !Good(RBundle, File.ReadAllBytes(f)); }
    static string RepairKey(string path)
    {
        string p = path.Replace('\\', '/');
        foreach (string r in Repairable)
        {
            string tail = r.Substring("mordheim_Data/".Length), name = Path.GetFileName(r);
            if (p.EndsWith("/" + tail, StringComparison.OrdinalIgnoreCase) || p.Equals(tail, StringComparison.OrdinalIgnoreCase)
                || p.EndsWith("/" + name, StringComparison.OrdinalIgnoreCase) || p.Equals(name, StringComparison.OrdinalIgnoreCase)) return r;
        }
        return null;
    }
    // untouched originals found in a restore kit, MMM's zip, an unpacked folder, or a single file
    public static Dictionary<string, byte[]> LoadRepairs(string source)
    {
        var d = new Dictionary<string, byte[]>();
        Action<string, Func<byte[]>> take = (path, read) => { string r = RepairKey(path); if (r != null && !d.ContainsKey(r)) { byte[] b = read(); if (Good(r, b)) d[r] = b; } };
        if (File.Exists(source) && source.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            using (var z = ZipFile.OpenRead(source)) foreach (var e in z.Entries) { var en = e; take(en.FullName, () => Read(en)); }
        else if (File.Exists(source))
        {
            take(source, () => File.ReadAllBytes(source));
            foreach (string f in Directory.GetFiles(Path.GetDirectoryName(source))) { string ff = f; take(ff, () => File.ReadAllBytes(ff)); }
        }
        else if (Directory.Exists(source))
            foreach (string f in Directory.GetFiles(source, "*", SearchOption.AllDirectories)) { string ff = f; take(ff, () => File.ReadAllBytes(ff)); }
        else throw new Exception(source + " was not found.");
        return d;
    }
    static byte[] Read(ZipArchiveEntry e) { using (var s = e.Open()) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); } }

    // files of MMM's or the game's an old version overwrote: without a saved original they stay (still working) rather than go
    static bool NotOurs(string rel)
    {
        rel = rel.Replace('\\', '/');
        return rel.Equals("mordheim_Data/Managed/Assembly-CSharp.dll", StringComparison.OrdinalIgnoreCase) || rel.Equals("mordheim_Data/Managed/GFXhelper___.dll", StringComparison.OrdinalIgnoreCase)
            || rel.StartsWith("mordheim_Data/StreamingAssets/database_MMM/", StringComparison.OrdinalIgnoreCase) || rel.StartsWith("mordheim_Data/StreamingAssets/asset_bundle/", StringComparison.OrdinalIgnoreCase);
    }

    // ---- <= v208 lived inside MMM's folders. Its backup holds MMM's originals: they go back, our files go.
    static void CleanLegacy(string game, string payload, Action<string> log)
    {
        string bk = P(game, LegacyBackupDir), man = Path.Combine(bk, Manifest);
        int restored = 0, removed = 0;
        if (File.Exists(man))
        {
            foreach (string l in File.ReadAllLines(man))
            {
                string rel = l.Trim(); if (rel.Length == 0) continue;
                string dst = P(game, rel), b = P(bk, "originals/" + rel);
                if (File.Exists(b)) { File.Copy(b, dst, true); restored++; }
                else if (File.Exists(dst) && !NotOurs(rel)) { File.Delete(dst); removed++; }
            }
            Directory.Delete(bk, true);
        }
        // hand-copied leftovers: only files that are ours by name
        string sa = P(game, "mordheim_Data/StreamingAssets");
        foreach (string f in new[] { "mordheim_Data/Managed/DramatisPersonae.dll", "mordheim_Data/Managed/SnikchShadow.dll" })
        { string p = P(game, f); if (File.Exists(p)) { File.Delete(p); removed++; } }
        string ours = P(payload, OurDir);
        foreach (var pair in new[] { new[] { "localization", "localization_MMM" }, new[] { "textures", "textures" } })
        {
            string from = Path.Combine(ours, pair[0]);
            if (!Directory.Exists(from)) continue;
            foreach (string f in Directory.GetFiles(from))
            { string old = Path.Combine(Path.Combine(sa, pair[1]), Path.GetFileName(f)); if (File.Exists(old)) { File.Delete(old); removed++; } }
        }
        foreach (string d in LegacyOwnFolders)
        { string p = Path.Combine(sa, d); if (Directory.Exists(p)) { removed += Directory.GetFiles(p, "*", SearchOption.AllDirectories).Length; Directory.Delete(p, true); } }
        if (restored + removed > 0) log("Older version inside MMM's folders cleared: " + restored + " of MMM's own files put back, " + removed + " old files of ours removed.");
    }

    // ---- the clean save (v218): the showcase save, put into the game's first save slot on request. Mordheim keeps its saves
    // in Steam's cloud folder: <steam>/userdata/<account>/276810/remote/savegame1.sg. The save there is copied aside first.
    public const string SaveName = "savegame1.sg";
    public const string SaveFolderName = "uninjured_warband_save";   // v231: was showcase_save
    public static List<string> SaveFolders(IEnumerable<string> steamRoots)
    {
        var l = new List<string>();
        foreach (string s in steamRoots)
        {
            if (string.IsNullOrEmpty(s)) continue;
            string ud = P(s, "userdata");
            if (!Directory.Exists(ud)) continue;
            foreach (string acc in Directory.GetDirectories(ud))
            {
                string r = P(acc, "276810/remote");
                if (Directory.Exists(r) && !l.Any(x => string.Equals(Path.GetFullPath(x), Path.GetFullPath(r), StringComparison.OrdinalIgnoreCase))) l.Add(r);
            }
        }
        // the account that played last first
        return l.OrderByDescending(r => Directory.GetFiles(r).Select(f => File.GetLastWriteTimeUtc(f)).DefaultIfEmpty(DateTime.MinValue).Max()).ToList();
    }
    public static string RestoreSave(string remote, string cleanSave, string backupDir, Action<string> log)
    {
        if (!File.Exists(cleanSave)) throw new Exception("The uninjured warband save (extras\\" + SaveFolderName + "\\" + SaveName + ") is missing next to the installer. Unpack the whole download first.");
        string norm = remote.Replace('\\', '/').TrimEnd('/');
        if (!norm.EndsWith("/276810/remote", StringComparison.OrdinalIgnoreCase)) throw new Exception("internal error: refusing to write a save outside Mordheim's save folder");
        string dst = Path.Combine(remote, SaveName), kept = null;
        if (File.Exists(dst))
        {
            Directory.CreateDirectory(backupDir);
            kept = Path.Combine(backupDir, "savegame1_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".sg");
            File.Copy(dst, kept, true);
            log("Your save was copied aside first: " + kept);
        }
        File.Copy(cleanSave, dst, true);
        File.SetLastWriteTime(dst, DateTime.Now);
        log("The uninjured warband save is in slot 1 (" + dst + ").");
        return kept;
    }

    // v254 (developer edition): the test warband (every Persona of this volume, every spell and skill of theirs mastered) in the
    // game's LAST save slot, savegame17.sg (the game has 18 slots, 0-17, and fills a new campaign into the lowest free one),
    // so it never takes the place of a campaign. Whatever was in slot 17 is copied aside first.
    // ---- uninstall: everything of ours goes; nothing else was ever changed
    // v230 (developer edition): a copy of the save in slot 1, to come back to after a test battle
    public static string SnapshotSave(string remote, string snapDir, Action<string> log)
    {
        string cur = Path.Combine(remote, SaveName);
        if (!File.Exists(cur)) throw new Exception("There is no save in slot 1 to snapshot (" + cur + ").");
        Directory.CreateDirectory(snapDir);
        string to = Path.Combine(snapDir, "savegame1_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".sg");
        File.Copy(cur, to, true);
        log("Snapshot of slot 1 saved as " + to);
        return to;
    }
    public static void Uninstall(string game, Action<string> log)
    {
        string ib = P(game, InstallDir), man = Path.Combine(ib, Manifest);
        if (!File.Exists(man))
        {
            if (File.Exists(P(game, LegacyBackupDir + "/" + Manifest))) { CleanLegacy(game, Path.Combine(game, "__none__"), log); log("The older version was removed and MMM's own files put back."); return; }
            throw new Exception("Nothing to uninstall: no record of an install by this installer in this folder.");
        }
        int removed = 0;
        var others = OtherVolumes(game);
        if (others.Count > 0)
        {   // v235: other volumes still need the shared engine and the loader: only this volume's folder goes
            string vdir = OurDir + "/" + VolumeKey, vp = P(game, vdir);
            if (Directory.Exists(vp)) { removed = Directory.GetFiles(vp, "*", SearchOption.AllDirectories).Length; Directory.Delete(vp, true); }
            File.WriteAllLines(man, File.ReadAllLines(man).Where(l => l.Trim().Length > 0 && !UnderDir(l.Trim(), vdir)).ToArray());
            log("Removed " + Volume + " (" + removed + " files). The shared engine and the loader stay for " + string.Join(", ", others.ToArray()) + ".");
            return;
        }
        foreach (string l in File.ReadAllLines(man))
        {
            string rel = l.Trim(); if (rel.Length == 0) continue;
            Guard(rel);
            string p = P(game, rel); if (File.Exists(p)) { File.Delete(p); removed++; }
        }
        string od = P(game, OurDir);
        if (Directory.Exists(od)) { removed += Directory.GetFiles(od, "*", SearchOption.AllDirectories).Length; Directory.Delete(od, true); }   // with what the game made there (patched copy, database, logs)
        log("Removed the mod (" + removed + " files). MMM's files were never changed.");
    }
}
